// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Debugger.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Vancat.MessageSound.Services
{
    /// <summary>
    /// 监听 Visual Studio 的调试事件、构建事件与菜单命令事件，并转发给 <see cref="MessageSoundService"/>。
    /// </summary>
    public sealed class VsEventWatcher : IDisposable, IVsUpdateSolutionEvents2, IDebugEventCallback2
    {
        private static readonly Guid StandardCmdSet = new Guid("5EFC7975-14BC-11CF-9B2B-00AA00573819");
        private static readonly Guid DebuggerCmdSet = new Guid("C9DD4A59-47FB-11D2-83E7-00C04F9902C1");

        private readonly MessageSoundService _service;
        private readonly Dictionary<(Guid, int), string> _commandIds = new Dictionary<(Guid, int), string>
        {
            { (StandardCmdSet, 295), "Debug.Start" },
            { (StandardCmdSet, 296), "Debug.Restart" },
            { (StandardCmdSet, 250), "Debug.StepOut" },
            { (StandardCmdSet, 248), "Debug.StepInto" },
            { (StandardCmdSet, 249), "Debug.StepOver" },
            { (StandardCmdSet, 43), "Edit.Undo" },
            { (StandardCmdSet, 97), "Edit.Find" },
            { (StandardCmdSet, 16), "Edit.Cut" },
            { (StandardCmdSet, 26), "Edit.Paste" },
            { (StandardCmdSet, 331), "File.SaveSelectedItems" },
            { (DebuggerCmdSet, 61476), "Debug.ApplyCodeChanges" },
        };

        private readonly Dictionary<string, string> _commandToSound = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "File.SaveSelectedItems", "save" },
            { "File.Save", "save" },
            { "Edit.Find", "find" },
            { "Edit.Undo", "undo" },
            { "Edit.Cut", "cut" },
            { "Edit.Paste", "paste" },
            { "Debug.Start", "continue" },
            { "Debug.StepOver", "stepover" },
            { "Debug.StepInto", "stepinto" },
            { "Debug.StepOut", "stepout" },
            { "Debug.ApplyCodeChanges", "apply" },
            { "Debug.Restart", "restart" },
            { "Debug.RestartDebug", "restart" },
        };

        private readonly Dictionary<Guid, string> _debugEventKeys = new Dictionary<Guid, string>
        {
            { typeof(IDebugSessionCreateEvent2).GUID, "start" },
            { typeof(IDebugSessionDestroyEvent2).GUID, "stop" },
            { typeof(IDebugBreakpointEvent2).GUID, "breakpoint" },
            { typeof(IDebugExceptionEvent2).GUID, "exception" },
            { typeof(IDebugStepCompleteEvent2).GUID, "step" },
        };

        private readonly Dictionary<(Guid, int), string> _resolvedCommandNames = new Dictionary<(Guid, int), string>();
        private readonly HashSet<(Guid, int)> _ignoredCommands = new HashSet<(Guid, int)>();

        private IVsDebugger _debugger;
        private bool _debugAdvised;
        private IVsSolutionBuildManager2 _buildManager;
        private uint _buildCookie;
        private DTE2 _dte;
        private Commands2 _commands;
        private CommandEvents _commandEvents;
        private bool _disposed;

        public VsEventWatcher(MessageSoundService service)
        {
            _service = service;
        }

        public async Task InitializeAsync(AsyncPackage package)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            if (await package.GetServiceAsync(typeof(SVsShellDebugger)) is IVsDebugger debugger)
            {
                _debugger = debugger;
                try
                {
                    debugger.AdviseDebugEventCallback(this);
                    _debugAdvised = true;
                }
                catch
                {
                }
            }

            if (await package.GetServiceAsync(typeof(SVsSolutionBuildManager)) is IVsSolutionBuildManager2 buildManager)
            {
                _buildManager = buildManager;
                try
                {
                    buildManager.AdviseUpdateSolutionEvents(this, out _buildCookie);
                }
                catch
                {
                }
            }

            if (await package.GetServiceAsync(typeof(DTE)) is DTE2 dte)
            {
                _dte = dte;
                try
                {
                    _commands = dte.Commands as Commands2;
                    _commandEvents = dte.Events.get_CommandEvents(null, 0);
                    _commandEvents.BeforeExecute += OnBeforeExecute;
                }
                catch
                {
                }
            }

            await System.Threading.Tasks.Task.CompletedTask;
        }

        // ---- 命令事件 ----

        private void OnBeforeExecute(string guidText, int id, object customIn, object customOut, ref bool cancelDefault)
        {
            try
            {
                if (string.IsNullOrEmpty(guidText) || !Guid.TryParse(guidText, out var guid))
                {
                    return;
                }

                var key = (guid, id);
                string name;
                if (!_commandIds.TryGetValue(key, out name))
                {
                    if (_ignoredCommands.Contains(key))
                    {
                        return;
                    }

                    if (!_resolvedCommandNames.TryGetValue(key, out name))
                    {
                        name = TryResolveCommandName(guid, id);
                        if (string.IsNullOrEmpty(name))
                        {
                            _ignoredCommands.Add(key);
                            return;
                        }

                        _resolvedCommandNames[key] = name;
                    }
                }

                if (_commandToSound.TryGetValue(name, out var soundKey))
                {
                    _service.NotifyEvent(soundKey);
                }
            }
            catch
            {
            }
        }

        private string TryResolveCommandName(Guid guid, int id)
        {
            try
            {
                return _commands?.Item(guid.ToString("B"), id)?.Name;
            }
            catch
            {
                return null;
            }
        }

        // ---- 调试事件 ----

        public int Event(IDebugEngine2 pEngine, IDebugProcess2 pProcess, IDebugProgram2 pProgram, IDebugThread2 pThread, IDebugEvent2 pEvent, ref Guid riidEvent, uint dwAttrib)
        {
            try
            {
                if (_debugEventKeys.TryGetValue(riidEvent, out var key))
                {
                    _service.NotifyEvent(key);
                }
            }
            catch
            {
            }
            finally
            {
                // 托管代码实现 IDebugEventCallback2 时，按官方建议释放传入的 COM 对象
                if (pEngine != null)
                {
                    Marshal.ReleaseComObject(pEngine);
                }

                if (pProcess != null)
                {
                    Marshal.ReleaseComObject(pProcess);
                }

                if (pProgram != null)
                {
                    Marshal.ReleaseComObject(pProgram);
                }

                if (pThread != null)
                {
                    Marshal.ReleaseComObject(pThread);
                }

                if (pEvent != null)
                {
                    Marshal.ReleaseComObject(pEvent);
                }
            }

            return VSConstants.S_OK;
        }

        // ---- 解决方案构建事件 ----

        public int UpdateSolution_Begin(ref int pfCancelUpdate)
        {
            _service.NotifyEvent("build.start");
            return VSConstants.S_OK;
        }

        public int UpdateSolution_Done(int fSucceeded, int fModified, int fCancelCommand)
        {
            _service.NotifyEvent(fSucceeded == 1 ? "build.onsuccess" : "build.onfail");
            return VSConstants.S_OK;
        }

        public int UpdateSolution_StartUpdate(ref int pfCancelUpdate) => 1;

        public int UpdateSolution_Cancel() => 1;

        public int OnActiveProjectCfgChange(IVsHierarchy pIVsHierarchy) => 1;

        public int UpdateProjectCfg_Begin(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, ref int pfCancel) => 1;

        public int UpdateProjectCfg_Done(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, int fSuccess, int fCancel) => 1;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                if (_debugger != null && _debugAdvised)
                {
                    _debugger.UnadviseDebugEventCallback(this);
                }
            }
            catch
            {
            }

            try
            {
                if (_buildManager != null)
                {
                    _buildManager.UnadviseUpdateSolutionEvents(_buildCookie);
                }
            }
            catch
            {
            }

            try
            {
                if (_commandEvents != null)
                {
                    _commandEvents.BeforeExecute -= OnBeforeExecute;
                }
            }
            catch
            {
            }

            _commandEvents = null;
            _commands = null;
            _dte = null;
            _debugger = null;
            _buildManager = null;
        }
    }
}

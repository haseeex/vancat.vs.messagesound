// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Vancat.MessageSound.Services;
using Vancat.MessageSound.ToolWindows;

namespace Vancat.MessageSound
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("MessageSound 语音包", "为 Visual Studio 的构建、调试与编辑事件配上语音包提示音。", "1.0.5")]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideToolWindow(typeof(VoicePanelToolWindow), Style = VsDockStyle.Tabbed, Window = ToolWindowGuids.SolutionExplorer)]
    [Guid(PackageGuidString)]
    [ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(UIContextGuids80.Debugging, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.ShellInitialized_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class MessageSoundPackage : AsyncPackage
    {
        public const string PackageGuidString = "7B2E4C1A-9D3F-4A6E-B1C8-2F5D8A0E6C31";

        private static readonly Guid CmdSet = new Guid("A4F8D2E6-1B7C-4E9A-8D3F-5C2B7A1E9D64");

        private VsEventWatcher _watcher;
        private OleMenuCommand _toggleCommand;

        internal static MessageSoundPackage Instance { get; private set; }

        internal MessageSoundService SoundService { get; private set; }

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress).ConfigureAwait(false);
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            Instance = this;

            var store = new SettingsStore();
            var library = new VoicePackLibrary(store);
            SoundService = new MessageSoundService(store, library);
            SoundService.EnabledChanged += OnEnabledChanged;

            try
            {
                SoundService.StatusBar = await GetServiceAsync(typeof(SVsStatusbar)).ConfigureAwait(false) as IVsStatusbar;
            }
            catch
            {
            }

            SoundService.Initialize();

            _watcher = new VsEventWatcher(SoundService);
            try
            {
                await _watcher.InitializeAsync(this).ConfigureAwait(false);
            }
            catch
            {
            }

            var commandService = await GetServiceAsync(typeof(IMenuCommandService)).ConfigureAwait(false) as OleMenuCommandService;
            if (commandService != null)
            {
                RegisterCommands(commandService);
            }
        }

        private void RegisterCommands(OleMenuCommandService commandService)
        {
            var openFromOtherWindows = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); OpenPanel(); },
                new CommandID(CmdSet, 0x0100));
            var openFromSubMenu = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); OpenPanel(); },
                new CommandID(CmdSet, 0x0101));

            _toggleCommand = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); SoundService.Enabled = !SoundService.Enabled; },
                new CommandID(CmdSet, 0x0102));
            _toggleCommand.Checked = SoundService.Enabled;

            var nextPack = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); SoundService.CyclePack(1); },
                new CommandID(CmdSet, 0x0103));
            var refreshPacks = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); SoundService.RefreshPacks(); },
                new CommandID(CmdSet, 0x0104));
            var openPacksFolder = new OleMenuCommand(
                (s, e) => { ThreadHelper.ThrowIfNotOnUIThread(); OpenUserPacksFolder(); },
                new CommandID(CmdSet, 0x0105));

            commandService.AddCommand(openFromOtherWindows);
            commandService.AddCommand(openFromSubMenu);
            commandService.AddCommand(_toggleCommand);
            commandService.AddCommand(nextPack);
            commandService.AddCommand(refreshPacks);
            commandService.AddCommand(openPacksFolder);
        }

        private void OnEnabledChanged(object sender, EventArgs e)
        {
            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                if (_toggleCommand != null && SoundService != null)
                {
                    _toggleCommand.Checked = SoundService.Enabled;
                }
            });
        }

        internal void OpenPanel()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var window = FindToolWindow(typeof(VoicePanelToolWindow), 0, true);
            if (window?.Frame == null)
            {
                VsShellUtilities.ShowMessageBox(
                    this,
                    "无法创建 MessageSound 语音包面板。",
                    "MessageSound",
                    OLEMSGICON.OLEMSGICON_WARNING,
                    OLEMSGBUTTON.OLEMSGBUTTON_OK,
                    OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
                return;
            }

            var frame = (IVsWindowFrame)window.Frame;
            ErrorHandler.ThrowOnFailure(frame.Show());
        }

        internal void OpenUserPacksFolder()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                SoundService?.Library.EnsureUserDirectory();
                var dir = SoundService?.Library.UserDirectory;
                if (!string.IsNullOrEmpty(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
                }
            }
            catch
            {
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (SoundService != null)
                {
                    SoundService.EnabledChanged -= OnEnabledChanged;
                }

                _watcher?.Dispose();
                _watcher = null;

                SoundService?.Dispose();
                SoundService = null;
                Instance = null;
            }

            base.Dispose(disposing);
        }
    }
}

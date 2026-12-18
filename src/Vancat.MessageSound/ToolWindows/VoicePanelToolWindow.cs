// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;
using Vancat.MessageSound.Views;

namespace Vancat.MessageSound.ToolWindows
{
    /// <summary>语音包管理面板工具窗口。</summary>
    [Guid("D6A1F3B8-4C2E-4F7A-9B5D-8E1C3A6F2B79")]
    public sealed class VoicePanelToolWindow : ToolWindowPane
    {
        private VoicePanelControl _control;

        public VoicePanelToolWindow() : base(null)
        {
            Caption = "MessageSound 语音包";
        }

        protected override void Initialize()
        {
            base.Initialize();

            var package = MessageSoundPackage.Instance;
            _control = new VoicePanelControl(package?.SoundService);
            Content = _control;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _control?.Dispose();
                _control = null;
            }

            base.Dispose(disposing);
        }
    }
}

// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Vancat.MessageSound.Services
{
    /// <summary>传递给播放引擎的元信息，供面板显示当前播放内容与进度。</summary>
    public sealed class PlaybackTag
    {
        public string EventKey { get; set; }

        public VoiceClip Clip { get; set; }

        public VoicePack Pack { get; set; }

        public bool IsPreview { get; set; }
    }

    /// <summary>语音播放与语音包状态的中枢（线程安全）。</summary>
    public sealed class MessageSoundService : IDisposable
    {
        private const int SameEventDebounceMs = 120;
        private const int StepSuppressMs = 2000;
        private const int RestartSuppressMs = 1500;

        private readonly SettingsStore _store;
        private readonly VoicePackLibrary _library;
        private readonly SoundEngine _engine = new SoundEngine();
        private readonly Random _random = new Random();
        private readonly object _sync = new object();
        private readonly Dictionary<string, DateTime> _lastPlayedUtc =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly object _playGate = new object();
        private readonly Timer _saveTimer;

        private VoicePack _activePack;
        private long _playRequestId;
        private bool _isDebugging;
        private DateTime _lastStepCommandUtc = DateTime.MinValue;
        private DateTime _lastRestartUtc = DateTime.MinValue;
        private bool _disposed;

        public MessageSoundService(SettingsStore store, VoicePackLibrary library)
        {
            _store = store;
            _library = library;
            _library.Changed += OnLibraryChanged;
            _saveTimer = new Timer(_ => _store.Save(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public event EventHandler PacksChanged;

        public event EventHandler ActivePackChanged;

        public event EventHandler EnabledChanged;

        public event EventHandler VolumeChanged;

        /// <summary>参数为事件键（string）。</summary>
        public event EventHandler<string> EventMuteChanged;

        public event EventHandler PolicyChanged;

        public SettingsStore Store => _store;

        public VoicePackLibrary Library => _library;

        public IVsStatusbar StatusBar { get; set; }

        public IReadOnlyList<VoicePack> Packs => _library.Packs;

        public VoicePack ActivePack
        {
            get
            {
                lock (_sync)
                {
                    return _activePack;
                }
            }
        }

        public bool Enabled
        {
            get
            {
                lock (_sync)
                {
                    return _store.Current.Enabled;
                }
            }

            set
            {
                lock (_sync)
                {
                    if (_store.Current.Enabled == value)
                    {
                        return;
                    }

                    _store.Current.Enabled = value;
                }

                _store.Save();
                EnabledChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double Volume
        {
            get
            {
                lock (_sync)
                {
                    return _store.Current.Volume;
                }
            }

            set
            {
                var clamped = double.IsNaN(value) ? 0 : Math.Max(0, Math.Min(1, value));
                bool changed;
                lock (_sync)
                {
                    changed = Math.Abs(_store.Current.Volume - clamped) > 0.0001;
                    _store.Current.Volume = clamped;
                }

                _engine.SetVolume((float)clamped);
                if (!changed)
                {
                    return;
                }

                ScheduleSave();
                VolumeChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>短时间内多个事件触发时的播放策略（持久化到 settings.json）。</summary>
        public PlaybackPolicy Policy
        {
            get
            {
                lock (_sync)
                {
                    return PlaybackPolicyText.Parse(_store.Current.PlaybackPolicy);
                }
            }

            set
            {
                bool changed;
                lock (_sync)
                {
                    var current = PlaybackPolicyText.Parse(_store.Current.PlaybackPolicy);
                    changed = current != value;
                    _store.Current.PlaybackPolicy = PlaybackPolicyText.ToSettingValue(value);
                }

                if (!changed)
                {
                    return;
                }

                _store.Save();
                PolicyChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>获取当前播放状态快照（当前播放内容、进度、队列长度）。</summary>
        public PlaybackSnapshot GetPlaybackSnapshot()
        {
            return _engine.GetSnapshot();
        }

        /// <summary>加载设置、扫描语音包并确定当前语音包。</summary>
        public void Initialize()
        {
            _library.Refresh();

            VoicePack active;
            lock (_sync)
            {
                _engine.SetVolume((float)_store.Current.Volume);
                active = ResolveActivePackLocked();
                _activePack = active;
                if (active != null)
                {
                    _store.Current.ActivePackFolder = active.FolderPath;
                }
            }

            _store.Save();

            if (active != null)
            {
                var pack = active;
                Task.Run(() => Preload(pack));
            }
        }

        private VoicePack ResolveActivePackLocked()
        {
            var packs = _library.Packs;
            return packs.FirstOrDefault(p => VoicePackLibrary.PathEquals(p.FolderPath, _store.Current.ActivePackFolder))
                ?? packs.FirstOrDefault(p => p.IsBuiltIn)
                ?? packs.FirstOrDefault();
        }

        private void OnLibraryChanged(object sender, EventArgs e)
        {
            PacksChanged?.Invoke(this, EventArgs.Empty);
        }

        private static bool IsEventDisabled(AppSettings settings, string key)
        {
            return settings.DisabledEvents.Any(e => string.Equals(e, key, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsEventEnabled(string key)
        {
            lock (_sync)
            {
                return !IsEventDisabled(_store.Current, key);
            }
        }

        public void SetEventEnabled(string key, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return;
            }

            bool changed;
            lock (_sync)
            {
                var list = _store.Current.DisabledEvents;
                var has = IsEventDisabled(_store.Current, key);
                changed = enabled ? has : !has;
                if (enabled)
                {
                    list.RemoveAll(e => string.Equals(e, key, StringComparison.OrdinalIgnoreCase));
                }
                else if (!has)
                {
                    list.Add(key);
                }
            }

            if (!changed)
            {
                return;
            }

            _store.Save();
            EventMuteChanged?.Invoke(this, key);
        }

        public bool SetActivePack(VoicePack pack)
        {
            if (pack == null)
            {
                return false;
            }

            VoicePack previous;
            bool changed;
            lock (_sync)
            {
                previous = _activePack;
                changed = previous == null
                    ? true
                    : !VoicePackLibrary.PathEquals(previous.FolderPath, pack.FolderPath);
                _activePack = pack;
                _store.Current.ActivePackFolder = pack.FolderPath;
            }

            _store.Save();
            Task.Run(() => Preload(pack));

            if (changed)
            {
                ActivePackChanged?.Invoke(this, EventArgs.Empty);
                ShowStatus($"MessageSound：已切换到语音包「{pack.Name}」");
            }

            return changed;
        }

        /// <summary>按方向（+1 下一个 / -1 上一个）循环切换语音包。</summary>
        public VoicePack CyclePack(int delta)
        {
            var packs = _library.Packs;
            if (packs.Count == 0)
            {
                return null;
            }

            var current = ActivePack;
            var index = -1;
            for (var i = 0; i < packs.Count; i++)
            {
                if (current != null && VoicePackLibrary.PathEquals(packs[i].FolderPath, current.FolderPath))
                {
                    index = i;
                    break;
                }
            }

            var count = packs.Count;
            var next = ((index + delta) % count + count) % count;
            var pack = packs[next];
            SetActivePack(pack);
            return pack;
        }

        /// <summary>重新扫描语音包目录，并尽量让当前语音包指向新扫描出的实例。</summary>
        public void RefreshPacks()
        {
            _library.Refresh();

            VoicePack active;
            lock (_sync)
            {
                active = ResolveActivePackLocked();
                _activePack = active;
                if (active != null)
                {
                    _store.Current.ActivePackFolder = active.FolderPath;
                }
            }

            if (active != null)
            {
                _store.Save();
                var pack = active;
                Task.Run(() => Preload(pack));
            }

            ActivePackChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>导入语音包（选择语音包目录内的任意配置文件）。</summary>
        public bool ImportPack(string configFilePath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(configFilePath))
            {
                error = "未选择配置文件";
                return false;
            }

            string folder;
            try
            {
                folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(configFilePath));
            }
            catch
            {
                error = "无效的文件路径";
                return false;
            }

            if (string.IsNullOrEmpty(folder))
            {
                error = "无效的文件路径";
                return false;
            }

            var pack = VoicePackLoader.TryLoad(folder, false, out var loadError);
            if (pack == null)
            {
                error = loadError ?? "无法识别的语音包";
                return false;
            }

            _library.RegisterExtraFolder(folder, out _);
            RefreshPacks();

            var imported = _library.Packs.FirstOrDefault(p => VoicePackLibrary.PathEquals(p.FolderPath, folder));
            if (imported != null)
            {
                SetActivePack(imported);
            }

            ShowStatus($"MessageSound：已导入语音包「{imported?.Name ?? pack.Name}」");
            return true;
        }

        // ---- 事件触发 ----

        /// <summary>由 VS 事件监听器调用：按事件键触发一次播放判定。</summary>
        public void NotifyEvent(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return;
            }

            key = key.Trim().ToLowerInvariant();
            VoicePack pack;
            VoiceClip clip;
            PlaybackPolicy policy;
            var now = DateTime.UtcNow;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                if (!ApplyStateRulesLocked(key, now))
                {
                    return;
                }

                if (!_store.Current.Enabled || IsEventDisabled(_store.Current, key))
                {
                    return;
                }

                pack = _activePack;
                if (pack == null || !pack.HasEvent(key, out var clips) || clips == null || clips.Count == 0)
                {
                    return;
                }

                if (_lastPlayedUtc.TryGetValue(key, out var last)
                    && (now - last).TotalMilliseconds < SameEventDebounceMs)
                {
                    return;
                }

                _lastPlayedUtc[key] = now;
                clip = clips.Count == 1 ? clips[0] : clips[_random.Next(clips.Count)];
                policy = PlaybackPolicyText.Parse(_store.Current.PlaybackPolicy);
            }

            PlayInternal(pack, key, clip, false, policy);
        }

        /// <summary>维护调试状态与事件去重规则；返回 false 表示本次事件不播放。</summary>
        private bool ApplyStateRulesLocked(string key, DateTime now)
        {
            switch (key)
            {
                case "start":
                    _isDebugging = true;
                    if (IsWithin(now, _lastRestartUtc, RestartSuppressMs))
                    {
                        return false;
                    }

                    break;

                case "stop":
                    _isDebugging = false;
                    if (IsWithin(now, _lastRestartUtc, RestartSuppressMs))
                    {
                        return false;
                    }

                    break;

                case "restart":
                    _lastRestartUtc = now;
                    _isDebugging = true;
                    break;

                case "breakpoint":
                case "exception":
                case "stepover":
                case "stepinto":
                case "stepout":
                case "step":
                    _isDebugging = true;
                    break;

                case "continue":
                    if (!_isDebugging)
                    {
                        return false;
                    }

                    break;
            }

            if (key == "step")
            {
                if (IsWithin(now, _lastStepCommandUtc, StepSuppressMs))
                {
                    return false;
                }
            }
            else if (key == "stepover" || key == "stepinto" || key == "stepout")
            {
                _lastStepCommandUtc = now;
            }

            return true;
        }

        private static bool IsWithin(DateTime now, DateTime mark, int milliseconds)
        {
            return mark != DateTime.MinValue && (now - mark).TotalMilliseconds < milliseconds;
        }

        /// <summary>试听：不受全局开关与事件静音影响，也不参与去重。</summary>
        public bool PlayPreview(VoicePack pack, string key, VoiceClip preferred = null)
        {
            pack = pack ?? ActivePack;
            if (pack == null || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            if (!pack.HasEvent(key, out var clips) || clips == null || clips.Count == 0)
            {
                return false;
            }

            var clip = preferred != null && clips.Contains(preferred)
                ? preferred
                : clips.Count == 1 ? clips[0] : clips[_random.Next(clips.Count)];

            PlayInternal(pack, key, clip, true, PlaybackPolicy.Interrupt);
            return true;
        }

        private void PlayInternal(VoicePack pack, string key, VoiceClip clip, bool isPreview, PlaybackPolicy policy)
        {
            if (pack == null || clip == null)
            {
                return;
            }

            var tag = new PlaybackTag
            {
                EventKey = key,
                Clip = clip,
                Pack = pack,
                IsPreview = isPreview
            };

            var requestId = Interlocked.Increment(ref _playRequestId);

            Task.Run(() =>
            {
                CachedSound sound;
                try
                {
                    sound = _engine.GetOrLoad(clip.FilePath);
                }
                catch
                {
                    return;
                }

                if (sound == null)
                {
                    return;
                }

                lock (_playGate)
                {
                    // 试听 / 中断策略只允许最新的一次请求生效，避免快速连点导致旧请求后到覆盖新请求
                    if (policy == PlaybackPolicy.Interrupt && requestId != Volatile.Read(ref _playRequestId))
                    {
                        return;
                    }

                    _engine.Play(sound, tag, policy);
                }
            });
        }

        private void Preload(VoicePack pack)
        {
            if (pack == null)
            {
                return;
            }

            foreach (var list in pack.Sounds.Values)
            {
                foreach (var clip in list)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    try
                    {
                        _engine.GetOrLoad(clip.FilePath);
                    }
                    catch
                    {
                    }
                }
            }
        }

        private void ScheduleSave()
        {
            try
            {
                _saveTimer.Change(400, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void ShowStatus(string text)
        {
            var bar = StatusBar;
            if (bar == null)
            {
                return;
            }

            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                try
                {
                    bar.SetText(text);
                }
                catch
                {
                }
            });
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            _library.Changed -= OnLibraryChanged;
            try
            {
                _saveTimer.Dispose();
            }
            catch
            {
            }

            _store.Save();
            _engine.Dispose();
        }
    }
}

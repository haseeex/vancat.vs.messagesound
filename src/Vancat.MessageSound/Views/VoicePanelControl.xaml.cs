// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.Win32;
using Vancat.MessageSound.Services;

namespace Vancat.MessageSound.Views
{
    public partial class VoicePanelControl : UserControl, IDisposable
    {
        private readonly ObservableCollection<PackItemVm> _packs = new ObservableCollection<PackItemVm>();
        private readonly ObservableCollection<EventItemVm> _debugEvents = new ObservableCollection<EventItemVm>();
        private readonly ObservableCollection<EventItemVm> _editEvents = new ObservableCollection<EventItemVm>();
        private readonly ObservableCollection<EventItemVm> _buildEvents = new ObservableCollection<EventItemVm>();
        private readonly Dictionary<string, EventItemVm> _eventMap = new Dictionary<string, EventItemVm>(StringComparer.OrdinalIgnoreCase);
        private readonly DispatcherTimer _playingTimer;

        private MessageSoundService _service;
        private VoicePack _displayedPack;
        private bool _updatingSelection;
        private bool _suppressVolume;
        private bool _subscribed;
        private bool _disposed;
        private long _lastPlaybackId;
        private string _lastPlayingKey;

        public VoicePanelControl()
        {
            InitializeComponent();

            PackList.ItemsSource = _packs;
            DebugEvents.ItemsSource = _debugEvents;
            EditEvents.ItemsSource = _editEvents;
            BuildEvents.ItemsSource = _buildEvents;

            VersionText.Text = GetVersionText();

            _playingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            _playingTimer.Tick += OnPlaybackTick;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private static string GetVersionText()
        {
            try
            {
                var version = typeof(VoicePanelControl).Assembly.GetName().Version;
                if (version != null)
                {
                    return "v" + version.Major + "." + version.Minor + "." + version.Build;
                }
            }
            catch
            {
            }

            return string.Empty;
        }

        public VoicePanelControl(MessageSoundService service) : this()
        {
            Attach(service);
        }

        public void Attach(MessageSoundService service)
        {
            _service = service;
            if (IsLoaded)
            {
                Subscribe();
            }
        }

        // ---- 订阅与主题 ----

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ApplyTheme();
            Subscribe();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed || _service == null || _disposed)
            {
                return;
            }

            _subscribed = true;
            try
            {
                VSColorTheme.ThemeChanged += OnThemeChanged;
            }
            catch
            {
            }

            _service.PacksChanged += OnServicePacksChanged;
            _service.ActivePackChanged += OnServiceActivePackChanged;
            _service.EnabledChanged += OnServiceEnabledChanged;
            _service.VolumeChanged += OnServiceVolumeChanged;
            _service.EventMuteChanged += OnServiceEventMuteChanged;
            _service.PolicyChanged += OnServicePolicyChanged;

            _suppressVolume = true;
            try
            {
                VolumeSlider.Value = Math.Round(_service.Volume * 100);
                EnabledSwitch.IsChecked = _service.Enabled;
            }
            finally
            {
                _suppressVolume = false;
            }

            UpdateVolumeText(_service.Volume * 100);
            ApplyPolicyToUi(_service.Policy);
            ReloadPacks();
            _playingTimer.Start();
            UpdatePlaybackUi();
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
            {
                return;
            }

            _subscribed = false;
            try
            {
                VSColorTheme.ThemeChanged -= OnThemeChanged;
            }
            catch
            {
            }

            if (_service != null)
            {
                _service.PacksChanged -= OnServicePacksChanged;
                _service.ActivePackChanged -= OnServiceActivePackChanged;
                _service.EnabledChanged -= OnServiceEnabledChanged;
                _service.VolumeChanged -= OnServiceVolumeChanged;
                _service.EventMuteChanged -= OnServiceEventMuteChanged;
                _service.PolicyChanged -= OnServicePolicyChanged;
            }

            _playingTimer.Stop();
        }

        private void OnThemeChanged(ThemeChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(ApplyTheme));
        }

        private void ApplyTheme()
        {
            var palette = ThemePalette.Create();
            Resources["PanelBgBrush"] = ToBrush(palette.Background);
            Resources["CardBgBrush"] = ToBrush(palette.Card);
            Resources["CardHoverBgBrush"] = ToBrush(palette.CardHover);
            Resources["LineBrush"] = ToBrush(palette.Line);
            Resources["TextBrush"] = ToBrush(palette.Foreground);
            Resources["TextDimBrush"] = ToBrush(palette.TextDim);
            Resources["TrackBrush"] = ToBrush(palette.Track);
        }

        private static SolidColorBrush ToBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // ---- 列表渲染 ----

        private void OnServicePacksChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_disposed && _service != null)
                {
                    ReloadPacks();
                }
            }));
        }

        private void OnServiceActivePackChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_disposed && _service != null)
                {
                    ReloadPacks();
                }
            }));
        }

        private void ReloadPacks()
        {
            if (_service == null)
            {
                return;
            }

            var active = _service.ActivePack;
            var previousPath = _displayedPack?.FolderPath;

            _updatingSelection = true;
            try
            {
                _packs.Clear();
                foreach (var pack in _service.Packs)
                {
                    var isActive = active != null && VoicePackLibrary.PathEquals(pack.FolderPath, active.FolderPath);
                    _packs.Add(new PackItemVm(pack, isActive, _service.Library.IsExtraFolder(pack.FolderPath)));
                }

                PackCountText.Text = _packs.Count.ToString();

                var target = _packs.FirstOrDefault(vm => active != null && VoicePackLibrary.PathEquals(vm.Pack.FolderPath, active.FolderPath))
                    ?? _packs.FirstOrDefault(vm => previousPath != null && VoicePackLibrary.PathEquals(vm.Pack.FolderPath, previousPath))
                    ?? _packs.FirstOrDefault();

                PackList.SelectedItem = target;
                _displayedPack = target?.Pack;
            }
            finally
            {
                _updatingSelection = false;
            }

            RenderDetail();
            RenderEvents();
        }

        private void RenderDetail()
        {
            var pack = _displayedPack;
            var hasPack = pack != null;
            DetailPanel.Visibility = hasPack ? Visibility.Visible : Visibility.Collapsed;
            EmptyState.Visibility = hasPack ? Visibility.Collapsed : Visibility.Visible;

            if (!hasPack)
            {
                return;
            }

            DetailAvatar.Background = AvatarHelper.CreateBrush(pack, out var initial, out var initialVisibility);
            DetailInitial.Text = initial;
            DetailInitial.Visibility = initialVisibility;
            DetailName.Text = pack.Name;
            DetailAuthor.Text = string.IsNullOrWhiteSpace(pack.Author) ? "未知作者" : "by " + pack.Author;
            DetailBadgeText.Text = pack.IsBuiltIn ? "内置" : _service.Library.IsExtraFolder(pack.FolderPath) ? "外部引用" : "用户";
            DetailDescription.Text = string.IsNullOrWhiteSpace(pack.Description) ? "（这个语音包没有填写简介）" : pack.Description;
            DetailStats.Text = $"{pack.ConfiguredEventCount} / {pack.TotalEventCount} 个事件已配置 · {pack.ClipCount} 个音频文件";
            DetailPath.Text = pack.FolderPath;
            DetailPath.ToolTip = pack.FolderPath;

            var isActive = _service.ActivePack != null && VoicePackLibrary.PathEquals(_service.ActivePack.FolderPath, pack.FolderPath);
            ApplyButton.IsEnabled = !isActive;
            ApplyButton.Content = isActive ? "✓ 当前使用中" : "使用此语音包";
            RemoveButton.Visibility = _service.Library.CanUnregister(pack) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RenderEvents()
        {
            _debugEvents.Clear();
            _editEvents.Clear();
            _buildEvents.Clear();
            _eventMap.Clear();
            _lastPlayingKey = null;

            var pack = _displayedPack;
            foreach (var group in EventCatalog.Groups)
            {
                var target = group == EventCatalog.GroupDebug
                    ? _debugEvents
                    : group == EventCatalog.GroupEdit ? _editEvents : _buildEvents;

                foreach (var info in EventCatalog.InGroup(group))
                {
                    var enabled = _service == null || _service.IsEventEnabled(info.Key);
                    var vm = new EventItemVm(info, pack, enabled);
                    target.Add(vm);
                    _eventMap[info.Key] = vm;
                }
            }
        }

        // ---- 交互 ----

        private void OnPackSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingSelection)
            {
                return;
            }

            if (PackList.SelectedItem is PackItemVm vm)
            {
                _displayedPack = vm.Pack;
                RenderDetail();
                RenderEvents();
            }
        }

        private void OnPackDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            if (PackList.SelectedItem is PackItemVm vm)
            {
                _service.SetActivePack(vm.Pack);
            }
        }

        private void OnApplyClick(object sender, RoutedEventArgs e)
        {
            if (_service == null || _displayedPack == null)
            {
                return;
            }

            _service.SetActivePack(_displayedPack);
        }

        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (_service == null || _displayedPack == null)
            {
                return;
            }

            var result = MessageBox.Show(
                $"确定移除对语音包「{_displayedPack.Name}」的引用吗？\n\n只会移除引用，不会删除磁盘上的文件。",
                "MessageSound",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.OK)
            {
                return;
            }

            _service.Library.UnregisterExtraFolder(_displayedPack.FolderPath);
            _service.RefreshPacks();
        }

        private void OnImportClick(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "选择语音包配置文件",
                Filter = "语音包配置 (*.json)|*.json|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            if (!_service.ImportPack(dialog.FileName, out var error))
            {
                MessageBox.Show("导入失败：" + error, "MessageSound", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnRefreshPacksClick(object sender, RoutedEventArgs e)
        {
            _service?.RefreshPacks();
        }

        private void OnOpenFolderClick(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            _service.Library.EnsureUserDirectory();
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _service.Library.UserDirectory + "\"")
                {
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private void OnVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            var value = Math.Max(0, Math.Min(100, VolumeSlider.Value));
            UpdateVolumeText(value);

            if (_suppressVolume || _service == null)
            {
                return;
            }

            _service.Volume = value / 100.0;
        }

        private void UpdateVolumeText(double percent)
        {
            VolumeText.Text = Math.Round(percent).ToString("0") + "%";
        }

        private void OnEnabledSwitchClick(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            _service.Enabled = EnabledSwitch.IsChecked == true;
        }

        private void OnEventToggleClick(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            if (sender is ToggleButton button && button.DataContext is EventItemVm vm)
            {
                _service.SetEventEnabled(vm.Key, button.IsChecked == true);
            }
        }

        private void OnPreviewClick(object sender, RoutedEventArgs e)
        {
            if (_service == null || _displayedPack == null)
            {
                return;
            }

            if (sender is FrameworkElement element && element.Tag is EventItemVm vm)
            {
                _service.PlayPreview(_displayedPack, vm.Key);
            }
        }

        private void OnChipClick(object sender, RoutedEventArgs e)
        {
            if (_service == null || _displayedPack == null)
            {
                return;
            }

            if (sender is FrameworkElement element && element.Tag is ClipItemVm clip)
            {
                _service.PlayPreview(_displayedPack, clip.EventKey, clip.Clip);
            }
        }

        // ---- 服务事件 ----

        private void OnServiceEnabledChanged(object sender, EventArgs e)
        {
            EnabledSwitch.IsChecked = _service != null && _service.Enabled;
        }

        private void OnServiceVolumeChanged(object sender, EventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            _suppressVolume = true;
            try
            {
                VolumeSlider.Value = Math.Round(_service.Volume * 100);
                UpdateVolumeText(_service.Volume * 100);
            }
            finally
            {
                _suppressVolume = false;
            }
        }

        private void OnServiceEventMuteChanged(object sender, string key)
        {
            if (_service == null)
            {
                return;
            }

            if (_eventMap.TryGetValue(key, out var vm))
            {
                vm.IsOn = _service.IsEventEnabled(key);
            }
        }

        // ---- 播放状态轮询（进度条 / 当前播放 / 行高亮） ----

        private void OnPlaybackTick(object sender, EventArgs e)
        {
            UpdatePlaybackUi();
        }

        private void UpdatePlaybackUi()
        {
            if (_service == null || _disposed)
            {
                return;
            }

            var snapshot = _service.GetPlaybackSnapshot();

            if (snapshot.IsPlaying && snapshot.Tag is PlaybackTag tag)
            {
                var info = EventCatalog.Find(tag.EventKey);
                var title = info?.Title ?? tag.EventKey ?? string.Empty;
                var transcript = tag.Clip?.Transcript ?? string.Empty;
                NowPlayingText.Text = (tag.IsPreview ? "试听 · " : "正在播放 · ") + title + " · " + transcript;
                NowPlayingText.ToolTip = transcript.Length > 0 ? transcript : null;

                SetProgress(snapshot.Progress);
                PlaybackTimeText.Text = FormatTime(snapshot.PositionSeconds) + " / " + FormatTime(snapshot.DurationSeconds);

                if (snapshot.PlaybackId != _lastPlaybackId)
                {
                    _lastPlaybackId = snapshot.PlaybackId;
                    if (!string.IsNullOrEmpty(transcript))
                    {
                        LastPlayedText.Text = "最近播放：" + transcript + (tag.IsPreview ? "（试听）" : string.Empty);
                    }
                }

                if (!string.Equals(_lastPlayingKey, tag.EventKey, StringComparison.OrdinalIgnoreCase))
                {
                    HighlightEvent(tag.EventKey);
                    _lastPlayingKey = tag.EventKey;
                }
            }
            else
            {
                NowPlayingText.Text = "未在播放";
                NowPlayingText.ToolTip = null;
                SetProgress(0);
                PlaybackTimeText.Text = "00:00 / 00:00";

                if (_lastPlayingKey != null)
                {
                    HighlightEvent(null);
                    _lastPlayingKey = null;
                }

                _lastPlaybackId = 0;
            }

            if (snapshot.QueuedCount > 0)
            {
                QueueBadge.Visibility = Visibility.Visible;
                QueueText.Text = "队列 " + snapshot.QueuedCount;
            }
            else
            {
                QueueBadge.Visibility = Visibility.Collapsed;
            }
        }

        private void HighlightEvent(string key)
        {
            foreach (var vm in _eventMap.Values)
            {
                vm.IsPlaying = key != null && string.Equals(vm.Key, key, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void SetProgress(double progress)
        {
            if (double.IsNaN(progress) || progress < 0)
            {
                progress = 0;
            }
            else if (progress > 1)
            {
                progress = 1;
            }

            ProgressDoneColumn.Width = new GridLength(progress, GridUnitType.Star);
            ProgressRestColumn.Width = new GridLength(1 - progress, GridUnitType.Star);
            ProgressFill.Visibility = progress > 0.0005 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0)
            {
                seconds = 0;
            }

            var total = (int)Math.Floor(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        // ---- 播放策略 ----

        private void OnPolicyClick(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                return;
            }

            if (sender is FrameworkElement element && element.Tag is string tag
                && Enum.TryParse(tag, true, out PlaybackPolicy policy))
            {
                _service.Policy = policy;
                ApplyPolicyToUi(policy);
            }
        }

        private void OnServicePolicyChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_disposed && _service != null)
                {
                    ApplyPolicyToUi(_service.Policy);
                }
            }));
        }

        private void ApplyPolicyToUi(PlaybackPolicy policy)
        {
            PolicyOverlapButton.IsChecked = policy == PlaybackPolicy.Overlap;
            PolicyQueueButton.IsChecked = policy == PlaybackPolicy.Queue;
            PolicyInterruptButton.IsChecked = policy == PlaybackPolicy.Interrupt;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Unsubscribe();
            _playingTimer.Tick -= OnPlaybackTick;
        }
    }
}

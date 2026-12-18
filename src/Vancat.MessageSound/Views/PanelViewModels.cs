// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using Vancat.MessageSound.Services;

namespace Vancat.MessageSound.Views
{
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public sealed class ClipItemVm
    {
        public ClipItemVm(VoiceClip clip, string eventKey)
        {
            Clip = clip;
            EventKey = eventKey;
        }

        public VoiceClip Clip { get; }

        public string EventKey { get; }

        public string Label => Clip.ShortLabel;

        public string FileName => Clip.FileName;

        public string ToolTipText => Clip.Transcript + "\n" + Clip.FileName;
    }

    public sealed class EventItemVm : ObservableObject
    {
        private bool _isOn;
        private bool _isPlaying;

        public EventItemVm(SoundEventInfo info, VoicePack pack, bool globallyEnabled)
        {
            Info = info;
            Key = info.Key;
            Title = info.Title;
            Glyph = info.Glyph;
            Shortcut = info.Shortcut;
            Description = info.Description;

            ShortcutVisibility = string.IsNullOrEmpty(info.Shortcut) ? Visibility.Collapsed : Visibility.Visible;
            AccentBrush = CreateBrush(info.AccentHex, 255);
            AccentSoftBrush = CreateBrush(info.AccentHex, 0x30);

            Chips = new ObservableCollection<ClipItemVm>();
            if (pack != null && pack.HasEvent(info.Key, out var clips) && clips != null)
            {
                foreach (var clip in clips)
                {
                    Chips.Add(new ClipItemVm(clip, info.Key));
                }
            }

            HasClips = Chips.Count > 0;
            HasClipsVisibility = HasClips ? Visibility.Visible : Visibility.Collapsed;
            CanToggle = HasClips;
            EmptyHint = HasClips ? string.Empty : "当前语音包未配置此事件";
            EmptyHintVisibility = HasClips ? Visibility.Collapsed : Visibility.Visible;
            _isOn = HasClips && globallyEnabled;
        }

        public SoundEventInfo Info { get; }

        public string Key { get; }

        public string Title { get; }

        public string Glyph { get; }

        public string Shortcut { get; }

        public string Description { get; }

        public Brush AccentBrush { get; }

        public Brush AccentSoftBrush { get; }

        public ObservableCollection<ClipItemVm> Chips { get; }

        public bool HasClips { get; }

        public Visibility HasClipsVisibility { get; }

        public Visibility ShortcutVisibility { get; }

        public string EmptyHint { get; }

        public Visibility EmptyHintVisibility { get; }

        public bool CanToggle { get; }

        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (_isOn != value)
                {
                    _isOn = value;
                    Raise();
                }
            }
        }

        public bool IsPlaying
        {
            get => _isPlaying;
            set
            {
                if (_isPlaying != value)
                {
                    _isPlaying = value;
                    Raise();
                }
            }
        }

        private static Brush CreateBrush(string hex, byte alpha)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
                brush.Freeze();
                return brush;
            }
            catch
            {
                var fallback = new SolidColorBrush(Color.FromArgb(alpha, 255, 95, 158));
                fallback.Freeze();
                return fallback;
            }
        }
    }

    public sealed class PackItemVm : ObservableObject
    {
        private bool _isActive;

        public PackItemVm(VoicePack pack, bool isActive, bool isExtra)
        {
            Pack = pack;
            Name = pack.Name;
            AuthorLine = string.IsNullOrWhiteSpace(pack.Author) ? "未知作者" : pack.Author;
            OriginLabel = pack.IsBuiltIn ? "内置" : isExtra ? "外部引用" : "用户";
            Summary = $"{pack.ConfiguredEventCount}/{pack.TotalEventCount} 事件 · {pack.ClipCount} 音频";
            AvatarBrush = AvatarHelper.CreateBrush(pack, out var initial, out var initialVisibility);
            Initial = initial;
            InitialVisibility = initialVisibility;
            _isActive = isActive;
        }

        public VoicePack Pack { get; }

        public string Name { get; }

        public string AuthorLine { get; }

        public string OriginLabel { get; }

        public string Summary { get; }

        public Brush AvatarBrush { get; }

        public string Initial { get; }

        public Visibility InitialVisibility { get; }

        public bool IsActive
        {
            get => _isActive;
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Raise();
                    Raise(nameof(ActiveVisibility));
                }
            }
        }

        public Visibility ActiveVisibility => _isActive ? Visibility.Visible : Visibility.Collapsed;
    }
}

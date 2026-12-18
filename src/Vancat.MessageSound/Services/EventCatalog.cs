// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Vancat.MessageSound.Services
{
    public sealed class SoundEventInfo
    {
        public SoundEventInfo(string key, string group, string title, string englishTitle, string shortcut, string glyph, string accentHex, string description)
        {
            Key = key;
            Group = group;
            Title = title;
            EnglishTitle = englishTitle;
            Shortcut = shortcut ?? string.Empty;
            Glyph = glyph;
            AccentHex = accentHex;
            Description = description ?? string.Empty;
        }

        public string Key { get; }

        public string Group { get; }

        public string Title { get; }

        public string EnglishTitle { get; }

        public string Shortcut { get; }

        public string Glyph { get; }

        public string AccentHex { get; }

        public string Description { get; }
    }

    /// <summary>Visual Studio 可播放语音的事件目录（与语音包 JSON 中的键一一对应）。</summary>
    public static class EventCatalog
    {
        public const string GroupDebug = "调试";
        public const string GroupEdit = "编辑";
        public const string GroupBuild = "构建";

        public static readonly string[] Groups = { GroupDebug, GroupEdit, GroupBuild };

        public static readonly SoundEventInfo[] All =
        {
            // ---- 调试 ----
            new SoundEventInfo("start", GroupDebug, "开始调试", "Start Debugging", "F5", "\uE768", "#FF6B9D", "调试会话启动时播放"),
            new SoundEventInfo("continue", GroupDebug, "继续执行", "Continue", "F5", "\uE72A", "#22C55E", "调试中继续运行时播放"),
            new SoundEventInfo("breakpoint", GroupDebug, "断点", "Breakpoint Hit", "F9", "\uE7C1", "#F97316", "命中或设置断点时播放"),
            new SoundEventInfo("stepover", GroupDebug, "单步跳过", "Step Over", "F10", "\uE76C", "#38BDF8", "逐过程执行（跳过方法）"),
            new SoundEventInfo("stepinto", GroupDebug, "单步进入", "Step Into", "F11", "\uE70D", "#6366F1", "逐语句进入方法内部"),
            new SoundEventInfo("stepout", GroupDebug, "单步跳出", "Step Out", "Shift+F11", "\uE70E", "#A855F7", "跳出当前方法"),
            new SoundEventInfo("step", GroupDebug, "单步完成", "Step Complete", "", "\uE769", "#14B8A6", "通用单步完成事件"),
            new SoundEventInfo("restart", GroupDebug, "重新启动", "Restart Debugging", "Ctrl+Shift+F5", "\uE72C", "#F59E0B", "重新启动调试会话时播放"),
            new SoundEventInfo("stop", GroupDebug, "停止调试", "Stop Debugging", "Shift+F5", "\uE71A", "#64748B", "调试会话结束时播放"),
            new SoundEventInfo("exception", GroupDebug, "异常", "Exception", "", "\uE7BA", "#EF4444", "调试器抛出异常时播放"),

            // ---- 编辑 ----
            new SoundEventInfo("apply", GroupEdit, "应用更改", "Apply Code Changes", "Alt+F10", "\uE945", "#10B981", "热重载应用代码更改时播放"),
            new SoundEventInfo("save", GroupEdit, "保存", "Save", "Ctrl+S", "\uE74E", "#0EA5E9", "保存文件时播放"),
            new SoundEventInfo("find", GroupEdit, "查找", "Find", "Ctrl+F", "\uE721", "#EAB308", "打开查找时播放"),
            new SoundEventInfo("undo", GroupEdit, "撤销", "Undo", "Ctrl+Z", "\uE7A7", "#F43F5E", "撤销编辑操作时播放"),
            new SoundEventInfo("cut", GroupEdit, "剪切", "Cut", "Ctrl+X", "\uE8C6", "#EC4899", "剪切选中内容时播放"),
            new SoundEventInfo("paste", GroupEdit, "粘贴", "Paste", "Ctrl+V", "\uE77F", "#8B5CF6", "粘贴内容时播放"),

            // ---- 构建 ----
            new SoundEventInfo("build.start", GroupBuild, "开始构建", "Build Started", "Ctrl+Shift+B", "\uE90F", "#FB923C", "解决方案开始构建时播放"),
            new SoundEventInfo("build.onsuccess", GroupBuild, "构建成功", "Build Succeeded", "", "\uE930", "#16A34A", "构建成功时播放"),
            new SoundEventInfo("build.onfail", GroupBuild, "构建失败", "Build Failed", "", "\uE783", "#DC2626", "构建失败时播放"),
        };

        private static readonly Dictionary<string, SoundEventInfo> Map =
            All.ToDictionary(e => e.Key, StringComparer.OrdinalIgnoreCase);

        public static SoundEventInfo Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            Map.TryGetValue(key.Trim(), out var info);
            return info;
        }

        public static IEnumerable<SoundEventInfo> InGroup(string group)
        {
            return All.Where(e => e.Group == group);
        }
    }
}

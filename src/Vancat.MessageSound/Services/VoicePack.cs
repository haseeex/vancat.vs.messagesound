// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vancat.MessageSound.Services
{
    public sealed class VoiceClip
    {
        private static readonly Regex TimestampRegex = new Regex(
            @"\d{4}-\d{1,2}-\d{1,2}-\d{1,2}-\d{1,2}-",
            RegexOptions.Compiled);

        public VoiceClip(string filePath, string eventKey, int index)
        {
            FilePath = filePath;
            EventKey = eventKey;
            Index = index;
        }

        public string FilePath { get; }

        public string EventKey { get; }

        public int Index { get; }

        public string FileName => Path.GetFileName(FilePath);

        /// <summary>从文件名（如“stepover1童真大肥鱼-2026-12-17-17-01-咦？跳过这一行～.mp3”）中提取台词文本。</summary>
        public string Transcript
        {
            get
            {
                var stem = Path.GetFileNameWithoutExtension(FilePath);
                var match = TimestampRegex.Match(stem);
                if (match.Success)
                {
                    var tail = stem.Substring(match.Index + match.Length).Trim('-', ' ');
                    if (tail.Length > 0)
                    {
                        return tail;
                    }
                }

                return stem;
            }
        }

        /// <summary>列表中显示的简短标签。</summary>
        public string ShortLabel
        {
            get
            {
                var text = Transcript;
                var ellipsis = StringInfo.GetNextTextElement("\u2026");
                var elements = StringInfo.GetTextElementEnumerator(text);
                var count = 0;
                var builder = new System.Text.StringBuilder();
                while (elements.MoveNext())
                {
                    if (count >= 14)
                    {
                        return builder.ToString() + ellipsis;
                    }

                    builder.Append(elements.GetTextElement());
                    count++;
                }

                return builder.ToString();
            }
        }
    }

    public sealed class VoicePack
    {
        public VoicePack(
            string folderPath,
            string configPath,
            string name,
            string author,
            string description,
            string avatarPath,
            bool isBuiltIn,
            Dictionary<string, List<VoiceClip>> sounds)
        {
            FolderPath = folderPath;
            ConfigPath = configPath;
            Name = name;
            Author = author ?? string.Empty;
            Description = description ?? string.Empty;
            AvatarPath = avatarPath;
            IsBuiltIn = isBuiltIn;
            Sounds = sounds ?? new Dictionary<string, List<VoiceClip>>(StringComparer.OrdinalIgnoreCase);
            ClipCount = Sounds.Values.Sum(list => list.Count);
            MissingEventCount = EventCatalog.All.Count(info =>
                !Sounds.TryGetValue(info.Key, out var clips) || clips.Count == 0);
        }

        public string FolderPath { get; }

        public string ConfigPath { get; }

        public string Name { get; }

        public string Author { get; }

        public string Description { get; }

        /// <summary>头像文件的绝对路径；未找到时为 null（界面回退为首字渐变头像）。</summary>
        public string AvatarPath { get; }

        public bool IsBuiltIn { get; }

        public IReadOnlyDictionary<string, List<VoiceClip>> Sounds { get; }

        public int ClipCount { get; }

        public int ConfiguredEventCount => EventCatalog.All.Length - MissingEventCount;

        public int MissingEventCount { get; }

        public int TotalEventCount => EventCatalog.All.Length;

        public bool HasEvent(string key, out List<VoiceClip> clips)
        {
            clips = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            return Sounds.TryGetValue(key, out clips) && clips != null && clips.Count > 0;
        }
    }
}

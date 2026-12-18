// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Vancat.MessageSound.Services
{
    /// <summary>持久化到 %LOCALAPPDATA%\Vancat\MessageSound\settings.json 的用户设置。</summary>
    public sealed class AppSettings
    {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; } = true;

        [JsonProperty("volume")]
        public double Volume { get; set; } = 0.85;

        [JsonProperty("activePackFolder")]
        public string ActivePackFolder { get; set; }

        [JsonProperty("disabledEvents")]
        public List<string> DisabledEvents { get; set; } = new List<string>();

        [JsonProperty("extraPackFolders")]
        public List<string> ExtraPackFolders { get; set; } = new List<string>();

        /// <summary>播放策略：overlap（默认，叠加）/ queue（队列）/ interrupt（中断）。</summary>
        [JsonProperty("playbackPolicy")]
        public string PlaybackPolicy { get; set; } = "overlap";
    }

    public sealed class SettingsStore
    {
        private readonly object _sync = new object();

        public string DirectoryPath { get; }

        public string FilePath { get; }

        public AppSettings Current { get; private set; }

        public SettingsStore()
        {
            DirectoryPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Vancat",
                "MessageSound");
            FilePath = Path.Combine(DirectoryPath, "settings.json");
            Current = Load();
        }

        private AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath, Encoding.UTF8);
                    var settings = JsonConvert.DeserializeObject<AppSettings>(json);
                    if (settings != null)
                    {
                        Normalize(settings);
                        return settings;
                    }
                }
            }
            catch
            {
                // 配置损坏时回退到默认值
            }

            var defaults = new AppSettings();
            Normalize(defaults);
            return defaults;
        }

        private static void Normalize(AppSettings settings)
        {
            if (settings.DisabledEvents == null)
            {
                settings.DisabledEvents = new List<string>();
            }

            if (settings.ExtraPackFolders == null)
            {
                settings.ExtraPackFolders = new List<string>();
            }

            if (!PlaybackPolicyText.IsValidSettingValue(settings.PlaybackPolicy))
            {
                settings.PlaybackPolicy = "overlap";
            }

            if (double.IsNaN(settings.Volume) || settings.Volume < 0)
            {
                settings.Volume = 0;
            }
            else if (settings.Volume > 1)
            {
                settings.Volume = 1;
            }
        }

        public void Save()
        {
            lock (_sync)
            {
                try
                {
                    Directory.CreateDirectory(DirectoryPath);
                    var json = JsonConvert.SerializeObject(Current, Formatting.Indented);
                    var temp = FilePath + ".tmp";
                    File.WriteAllText(temp, json, new UTF8Encoding(false));
                    File.Copy(temp, FilePath, true);
                    try
                    {
                        File.Delete(temp);
                    }
                    catch
                    {
                    }
                }
                catch
                {
                    // 写盘失败不影响播放
                }
            }
        }
    }
}

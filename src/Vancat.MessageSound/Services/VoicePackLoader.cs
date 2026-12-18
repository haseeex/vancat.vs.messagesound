// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Vancat.MessageSound.Services
{
    /// <summary>
    /// 语音包加载器。支持两种配置格式：
    /// 1. 清单格式（含 name / author / avatar / description / SoundsConfig）；
    /// 2. 精简格式（事件键 → 逗号分隔的文件路径）。
    /// </summary>
    public static class VoicePackLoader
    {
        private static readonly string[] AvatarExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        public static VoicePack TryLoad(string folder, bool isBuiltIn, out string error)
        {
            error = null;

            string fullFolder;
            try
            {
                fullFolder = Path.GetFullPath(folder);
            }
            catch
            {
                error = "无效的语音包目录路径";
                return null;
            }

            if (!Directory.Exists(fullFolder))
            {
                error = "语音包目录不存在";
                return null;
            }

            string[] jsonFiles;
            try
            {
                jsonFiles = Directory.GetFiles(fullFolder, "*.json", SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex)
            {
                error = "无法读取目录：" + ex.Message;
                return null;
            }

            if (jsonFiles.Length == 0)
            {
                error = "目录中没有找到语音包配置文件 (*.json)";
                return null;
            }

            // 优先寻找带 SoundsConfig 的清单配置
            JObject manifest = null;
            string configPath = null;
            foreach (var file in jsonFiles)
            {
                var obj = TryParseObject(file);
                if (obj == null)
                {
                    continue;
                }

                if (obj.GetValue("SoundsConfig", StringComparison.OrdinalIgnoreCase) != null)
                {
                    manifest = obj;
                    configPath = file;
                    break;
                }
            }

            var sounds = new Dictionary<string, List<VoiceClip>>(StringComparer.OrdinalIgnoreCase);
            var name = Path.GetFileName(fullFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var author = string.Empty;
            var description = string.Empty;
            var avatarRef = (string)null;

            if (manifest != null)
            {
                name = GetString(manifest, "name", name);
                author = GetString(manifest, "author", string.Empty);
                description = GetString(manifest, "description", string.Empty);
                avatarRef = GetString(manifest, "avatar", null);

                if (manifest.GetValue("SoundsConfig", StringComparison.OrdinalIgnoreCase) is JObject config)
                {
                    foreach (var property in config.Properties())
                    {
                        AddSoundEntry(sounds, fullFolder, property.Name, property.Value);
                    }
                }
            }
            else
            {
                // 精简格式：{ "save": "save1.mp3,save2.mp3", ... }
                JObject simple = null;
                foreach (var file in jsonFiles)
                {
                    var obj = TryParseObject(file);
                    if (obj == null)
                    {
                        continue;
                    }

                    if (obj.Properties().Any(p => EventCatalog.Find(p.Name) != null))
                    {
                        simple = obj;
                        configPath = file;
                        break;
                    }
                }

                if (simple == null)
                {
                    error = "无法识别语音包配置格式（缺少 SoundsConfig）";
                    return null;
                }

                foreach (var property in simple.Properties())
                {
                    AddSoundEntry(sounds, fullFolder, property.Name, property.Value);
                }
            }

            var avatarPath = ResolveAvatar(fullFolder, avatarRef);
            return new VoicePack(fullFolder, configPath, name, author, description, avatarPath, isBuiltIn, sounds);
        }

        private static JObject TryParseObject(string file)
        {
            try
            {
                return JObject.Parse(File.ReadAllText(file, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        private static string GetString(JObject obj, string name, string fallback)
        {
            var token = obj.GetValue(name, StringComparison.OrdinalIgnoreCase);
            if (token != null && token.Type == JTokenType.String)
            {
                var value = token.Value<string>();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return fallback;
        }

        private static void AddSoundEntry(Dictionary<string, List<VoiceClip>> sounds, string folder, string rawKey, JToken value)
        {
            var key = (rawKey ?? string.Empty).Trim().ToLowerInvariant();
            if (key.Length == 0)
            {
                return;
            }

            var info = EventCatalog.Find(key);
            if (info == null)
            {
                return;
            }

            if (!sounds.TryGetValue(info.Key, out var list))
            {
                list = new List<VoiceClip>();
                sounds[info.Key] = list;
            }

            var paths = new List<string>();
            if (value is JArray array)
            {
                foreach (var item in array)
                {
                    if (item.Type == JTokenType.String)
                    {
                        paths.AddRange(SplitPaths(item.Value<string>()));
                    }
                }
            }
            else if (value != null && value.Type == JTokenType.String)
            {
                paths.AddRange(SplitPaths(value.Value<string>()));
            }

            foreach (var relative in paths)
            {
                string full;
                try
                {
                    var normalized = relative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    full = Path.GetFullPath(Path.IsPathRooted(normalized) ? normalized : Path.Combine(folder, normalized));
                }
                catch
                {
                    continue;
                }

                if (!File.Exists(full))
                {
                    continue;
                }

                if (list.Any(c => string.Equals(c.FilePath, full, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                list.Add(new VoiceClip(full, info.Key, list.Count));
            }
        }

        private static IEnumerable<string> SplitPaths(string text)
        {
            // 只用半角逗号分隔：语音文件名里本身可能包含全角逗号“，”，不能当分隔符
            return (text ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0);
        }

        private static string ResolveAvatar(string folder, string avatarRef)
        {
            if (!string.IsNullOrWhiteSpace(avatarRef))
            {
                try
                {
                    var normalized = avatarRef.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    var full = Path.GetFullPath(Path.IsPathRooted(normalized) ? normalized : Path.Combine(folder, normalized));
                    if (File.Exists(full))
                    {
                        return full;
                    }
                }
                catch
                {
                }
            }

            // 配置未写或文件缺失时，自动寻找 avatar.*
            try
            {
                foreach (var file in Directory.GetFiles(folder, "avatar.*", SearchOption.TopDirectoryOnly))
                {
                    var extension = Path.GetExtension(file);
                    if (AvatarExtensions.Any(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase)))
                    {
                        return file;
                    }
                }
            }
            catch
            {
            }

            return null;
        }
    }
}

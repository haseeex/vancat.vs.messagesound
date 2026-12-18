// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vancat.MessageSound.Services
{
    /// <summary>管理内置 / 用户 / 外部引用三类语音包目录的发现、导入与移除。</summary>
    public sealed class VoicePackLibrary
    {
        private readonly object _sync = new object();
        private readonly List<VoicePack> _packs = new List<VoicePack>();
        private readonly SettingsStore _store;

        public VoicePackLibrary(SettingsStore store)
        {
            _store = store;

            var baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Vancat",
                "MessageSound");
            BuiltInDirectory = Path.Combine(baseDir, "BuiltInPacks");
            UserDirectory = Path.Combine(baseDir, "VoicePacks");
        }

        public string BuiltInDirectory { get; }

        public string UserDirectory { get; }

        /// <summary>扫描完成后触发（可能来自任意线程）。</summary>
        public event EventHandler Changed;

        public IReadOnlyList<VoicePack> Packs
        {
            get
            {
                lock (_sync)
                {
                    return _packs.ToList();
                }
            }
        }

        public void Refresh()
        {
            BuiltInPackExtractor.EnsureExtracted(BuiltInDirectory);

            var result = new List<VoicePack>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            AddFolderPacks(result, seen, BuiltInDirectory, true);
            AddFolderPacks(result, seen, UserDirectory, false);

            foreach (var extra in _store.Current.ExtraPackFolders.ToList())
            {
                TryAddExtra(result, seen, extra);
            }

            lock (_sync)
            {
                _packs.Clear();
                _packs.AddRange(result);
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void AddFolderPacks(List<VoicePack> result, HashSet<string> seen, string root, bool isBuiltIn)
        {
            try
            {
                if (!Directory.Exists(root))
                {
                    return;
                }

                foreach (var dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    var full = Path.GetFullPath(dir);
                    if (!seen.Add(full))
                    {
                        continue;
                    }

                    var pack = VoicePackLoader.TryLoad(full, isBuiltIn, out _);
                    if (pack != null)
                    {
                        result.Add(pack);
                    }
                }
            }
            catch
            {
            }
        }

        private void TryAddExtra(List<VoicePack> result, HashSet<string> seen, string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    return;
                }

                var full = Path.GetFullPath(path);
                if (!seen.Add(full) || !Directory.Exists(full))
                {
                    return;
                }

                var pack = VoicePackLoader.TryLoad(full, false, out _);
                if (pack != null)
                {
                    result.Add(pack);
                }
            }
            catch
            {
            }
        }

        /// <summary>把配置文件所在的语音包目录加入“外部引用”。</summary>
        public bool RegisterExtraFolder(string folder, out string error)
        {
            error = null;
            string full;
            try
            {
                full = Path.GetFullPath(folder);
            }
            catch
            {
                error = "无效的目录路径";
                return false;
            }

            var isBuiltInOrUser = IsUnderDirectory(full, BuiltInDirectory) || IsUnderDirectory(full, UserDirectory);
            if (!isBuiltInOrUser)
            {
                var list = _store.Current.ExtraPackFolders;
                if (!list.Any(p => PathEquals(p, full)))
                {
                    list.Add(full);
                    _store.Save();
                }
            }

            return true;
        }

        public bool UnregisterExtraFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return false;
            }

            var list = _store.Current.ExtraPackFolders;
            var removed = list.RemoveAll(p => PathEquals(p, folder)) > 0;
            if (removed)
            {
                _store.Save();
            }

            return removed;
        }

        public bool IsExtraFolder(string folder)
        {
            return !string.IsNullOrWhiteSpace(folder)
                && _store.Current.ExtraPackFolders.Any(p => PathEquals(p, folder));
        }

        public bool CanUnregister(VoicePack pack)
        {
            if (pack == null || pack.IsBuiltIn)
            {
                return false;
            }

            if (IsUnderDirectory(pack.FolderPath, BuiltInDirectory) || IsUnderDirectory(pack.FolderPath, UserDirectory))
            {
                return false;
            }

            return IsExtraFolder(pack.FolderPath);
        }

        public void EnsureUserDirectory()
        {
            try
            {
                Directory.CreateDirectory(UserDirectory);
            }
            catch
            {
            }
        }

        public static bool IsUnderDirectory(string path, string root)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root))
            {
                return false;
            }

            try
            {
                var fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(fullPath, fullRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                return fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool PathEquals(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            {
                return false;
            }

            try
            {
                return string.Equals(
                    Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}

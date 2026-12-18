// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Vancat.MessageSound.Services
{
    /// <summary>
    /// 内置语音包以嵌入资源（名称前缀 BuiltInPack\）形式存放在程序集内，
    /// 这里负责把它们释放到 %LOCALAPPDATA% 下的本地目录，供语音包加载器扫描。
    /// </summary>
    internal static class BuiltInPackExtractor
    {
        private const string ResourcePrefix = "BuiltInPack\\";
        private const string VersionFileName = ".builtin-version";
        private static readonly object Sync = new object();

        public static void EnsureExtracted(string targetDirectory)
        {
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                return;
            }

            var assembly = typeof(BuiltInPackExtractor).Assembly;
            var resourceNames = assembly.GetManifestResourceNames()
                .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal))
                .ToList();
            if (resourceNames.Count == 0)
            {
                return;
            }

            lock (Sync)
            {
                var version = assembly.GetName().Version?.ToString() ?? "1.0.0";
                var versionFile = Path.Combine(targetDirectory, VersionFileName);
                var upToDate = false;
                try
                {
                    upToDate = File.Exists(versionFile)
                        && string.Equals(File.ReadAllText(versionFile).Trim(), version, StringComparison.Ordinal);
                }
                catch
                {
                }

                foreach (var resourceName in resourceNames)
                {
                    var relative = resourceName.Substring(ResourcePrefix.Length);
                    var parts = relative.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 2)
                    {
                        continue;
                    }

                    string target;
                    try
                    {
                        target = Path.Combine(targetDirectory, Path.Combine(parts));
                    }
                    catch
                    {
                        continue;
                    }

                    try
                    {
                        using (var stream = assembly.GetManifestResourceStream(resourceName))
                        {
                            if (stream == null)
                            {
                                continue;
                            }

                            if (upToDate && File.Exists(target) && IsSameLength(target, stream.Length))
                            {
                                continue;
                            }

                            var parent = Path.GetDirectoryName(target);
                            if (!string.IsNullOrEmpty(parent))
                            {
                                Directory.CreateDirectory(parent);
                            }

                            var temp = target + ".tmp";
                            using (var file = File.Create(temp))
                            {
                                stream.CopyTo(file);
                            }

                            if (File.Exists(target))
                            {
                                File.Delete(target);
                            }

                            File.Move(temp, target);
                        }
                    }
                    catch
                    {
                        // 单个文件释放失败不影响其余资源
                    }
                }

                try
                {
                    Directory.CreateDirectory(targetDirectory);
                    File.WriteAllText(versionFile, version);
                }
                catch
                {
                }
            }
        }

        private static bool IsSameLength(string path, long length)
        {
            try
            {
                return new FileInfo(path).Length == length;
            }
            catch
            {
                return false;
            }
        }
    }
}

// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vancat.MessageSound.Services;

namespace Vancat.MessageSound.Views
{
    /// <summary>把语音包头像文件转为圆角画刷；没有头像时回退为首字渐变头像。</summary>
    public static class AvatarHelper
    {
        private static readonly string[][] Gradients =
        {
            new[] { "#FF6B9D", "#C084FC" },
            new[] { "#38BDF8", "#818CF8" },
            new[] { "#34D399", "#0EA5E9" },
            new[] { "#FBBF24", "#FB7185" },
            new[] { "#A78BFA", "#F472B6" },
            new[] { "#2DD4BF", "#6366F1" },
            new[] { "#F97316", "#FACC15" },
        };

        public static Brush CreateBrush(VoicePack pack, out string initial, out Visibility initialVisibility)
        {
            initial = GetInitial(pack?.Name);
            initialVisibility = Visibility.Visible;

            if (pack != null && !string.IsNullOrWhiteSpace(pack.AvatarPath) && File.Exists(pack.AvatarPath))
            {
                var image = TryLoadImage(pack.AvatarPath);
                if (image != null)
                {
                    initialVisibility = Visibility.Collapsed;
                    var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                    brush.Freeze();
                    return brush;
                }
            }

            var pair = Gradients[StableHash(pack?.Name ?? string.Empty) % Gradients.Length];
            var gradient = new LinearGradientBrush(
                ParseColor(pair[0]),
                ParseColor(pair[1]),
                new Point(0, 0),
                new Point(1, 1));
            gradient.Freeze();
            return gradient;
        }

        private static string GetInitial(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "\u266A";
            }

            var trimmed = name.Trim();
            var enumerator = StringInfo.GetTextElementEnumerator(trimmed);
            return enumerator.MoveNext() ? enumerator.GetTextElement() : "\u266A";
        }

        private static int StableHash(string text)
        {
            unchecked
            {
                var hash = 17;
                foreach (var ch in text)
                {
                    hash = hash * 31 + ch;
                }

                return hash & 0x7FFFFFFF;
            }
        }

        private static Color ParseColor(string hex)
        {
            try
            {
                return (Color)ColorConverter.ConvertFromString(hex);
            }
            catch
            {
                return Colors.HotPink;
            }
        }

        private static ImageSource TryLoadImage(string path)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.DecodePixelWidth = 160;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }
    }
}

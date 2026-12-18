// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Windows.Media;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;

namespace Vancat.MessageSound.Views
{
    /// <summary>根据当前 Visual Studio 主题派生的配色。</summary>
    public sealed class ThemePalette
    {
        public Color Background { get; private set; }

        public Color Foreground { get; private set; }

        public Color TextDim { get; private set; }

        public Color Card { get; private set; }

        public Color CardHover { get; private set; }

        public Color Line { get; private set; }

        public Color Track { get; private set; }

        public static ThemePalette Create()
        {
            var background = Color.FromRgb(30, 30, 30);
            var foreground = Color.FromRgb(230, 230, 230);

            try
            {
                background = ToMedia(VSColorTheme.GetThemedColor(EnvironmentColors.ToolWindowBackgroundColorKey), background);
                foreground = ToMedia(VSColorTheme.GetThemedColor(EnvironmentColors.ToolWindowTextColorKey), foreground);
            }
            catch
            {
                // 主题服务不可用时使用默认深色配色
            }

            return new ThemePalette
            {
                Background = background,
                Foreground = foreground,
                TextDim = Blend(background, foreground, 0.62),
                Card = Blend(background, foreground, 0.055),
                CardHover = Blend(background, foreground, 0.11),
                Line = Blend(background, foreground, 0.16),
                Track = Blend(background, foreground, 0.28)
            };
        }

        private static Color ToMedia(System.Drawing.Color color, Color fallback)
        {
            if (color.IsEmpty)
            {
                return fallback;
            }

            return Color.FromArgb(color.A, color.R, color.G, color.B);
        }

        /// <summary>从 from 向 to 按 amount 插值。</summary>
        public static Color Blend(Color from, Color to, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                255,
                (byte)Math.Round(from.R + (to.R - from.R) * amount),
                (byte)Math.Round(from.G + (to.G - from.G) * amount),
                (byte)Math.Round(from.B + (to.B - from.B) * amount));
        }
    }
}

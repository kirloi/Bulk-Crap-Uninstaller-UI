/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Drawing;
using BulkCrapUninstaller.Functions.ApplicationList;
using Microsoft.Win32;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     A fill and text colour pair, used by pills, tiles and treemap blocks.
    /// </summary>
    internal readonly struct ColorPair
    {
        public ColorPair(Color fill, Color text)
        {
            Fill = fill;
            Text = text;
        }

        public Color Fill { get; }
        public Color Text { get; }
    }

    /// <summary>
    ///     Every colour the Fluent theme uses. Values come from the "BCU UI map" design tokens;
    ///     the light set follows the Windows 11 light theme.
    /// </summary>
    internal sealed class FluentPalette
    {
        public bool IsDark { get; private init; }

        public Color Window { get; private init; }
        public Color Layer { get; private init; }
        public Color Card { get; private init; }
        public Color CardRaised { get; private init; }
        public Color Flyout { get; private init; }
        public Color Control { get; private init; }
        public Color ControlHover { get; private init; }
        public Color ControlPressed { get; private init; }
        public Color InputBack { get; private init; }
        public Color InputBottom { get; private init; }

        public Color Stroke { get; private init; }
        public Color StrokeSubtle { get; private init; }
        public Color StrokeStrong { get; private init; }

        public Color HoverFill { get; private init; }
        public Color PressedFill { get; private init; }
        public Color SelectedFill { get; private init; }

        public Color TextPrimary { get; private init; }
        public Color TextSecondary { get; private init; }
        public Color TextTertiary { get; private init; }
        public Color TextDisabled { get; private init; }
        public Color Link { get; private init; }

        public Color Accent { get; private set; }
        public Color AccentHover { get; private set; }
        public Color OnAccent { get; private init; }

        public Color Good { get; private init; }
        public Color Caution { get; private init; }
        public Color Critical { get; private init; }
        public Color Info { get; private init; }

        public ColorPair NeutralPill { get; private init; }
        public ColorPair InfoPill { get; private init; }
        public ColorPair CautionPill { get; private init; }
        public ColorPair Verified { get; private init; }
        public ColorPair Unverified { get; private init; }
        public ColorPair Invalid { get; private init; }
        public ColorPair Unregistered { get; private init; }
        public ColorPair WindowsFeature { get; private init; }
        public ColorPair StoreApp { get; private init; }
        public ColorPair NoCertificate { get; private init; }

        public Color[] TileColors { get; private init; }
        public Color TileText { get; private init; }

        /// <summary>
        ///     Category colours in the shape BCU's list and treemap code expects.
        /// </summary>
        public ApplicationListColors CategoryFills => new(Verified.Fill, Unverified.Fill, Invalid.Fill,
            Unregistered.Fill, WindowsFeature.Fill, StoreApp.Fill);

        public static FluentPalette CreateDark(ThemeAccent accent = ThemeAccent.System)
        {
            var p = new FluentPalette
            {
                IsDark = true,
                Window = Hex(0x1C1C1C),
                Layer = Hex(0x272727),
                Card = Hex(0x2D2D2D),
                CardRaised = Hex(0x323232),
                Flyout = Hex(0x2C2C2C),
                Control = Hex(0x383838),
                ControlHover = Hex(0x3F3F3F),
                ControlPressed = Hex(0x333333),
                InputBack = Hex(0x2C2C2C),
                InputBottom = Hex(0x6A6A6A),

                // White at 5, 9 and 14% over the layer colour
                StrokeSubtle = Hex(0x313131),
                Stroke = Hex(0x3A3A3A),
                StrokeStrong = Hex(0x464646),

                HoverFill = Hex(0x323232),
                PressedFill = Hex(0x2E2E2E),
                SelectedFill = Hex(0x373737),

                TextPrimary = Hex(0xFFFFFF),
                TextSecondary = Hex(0xC2C2C2),
                TextTertiary = Hex(0xA8A8A8),
                TextDisabled = Hex(0x7A7A7A),
                Link = Hex(0x9CD4FF),

                Accent = Hex(0x4CC2FF),
                AccentHover = Hex(0x47B1E8),
                OnAccent = Hex(0x0B1B26),

                Good = Hex(0x92E08A),
                Caution = Hex(0xFCE38A),
                Critical = Hex(0xFFA8B2),
                Info = Hex(0x9CD4FF),

                NeutralPill = new ColorPair(Hex(0x393939), Hex(0xD0D0D0)),
                InfoPill = new ColorPair(Hex(0x2D404A), Hex(0x9CD4FF)),
                CautionPill = new ColorPair(Hex(0x4A4429), Hex(0xFCE38A)),
                Verified = new ColorPair(Hex(0x34512F), Hex(0x92E08A)),
                Unverified = new ColorPair(Hex(0x2E3F5A), Hex(0xA9C8FF)),
                Invalid = new ColorPair(Hex(0x5A2E34), Hex(0xFFA8B2)),
                Unregistered = new ColorPair(Hex(0x45365F), Hex(0xD2BBFF)),
                WindowsFeature = new ColorPair(Hex(0x333333), Hex(0xC8C8C8)),
                StoreApp = new ColorPair(Hex(0x23485A), Hex(0x9CD4FF)),
                NoCertificate = new ColorPair(Hex(0x3A3A3A), Hex(0xD0D0D0)),

                TileColors = new[]
                {
                    Hex(0x5A4A2E), Hex(0x5E3F2A), Hex(0x3A3F4F), Hex(0x2F4C6B), Hex(0x6B3550),
                    Hex(0x6B4A2E), Hex(0x6B2E2E), Hex(0x2E4A5A), Hex(0x3D3D3D)
                },
                TileText = Hex(0xFFFFFF)
            };
            p.ApplyAccent(accent, 1);
            return p;
        }

        public static FluentPalette CreateLight(ThemeAccent accent = ThemeAccent.System)
        {
            var p = new FluentPalette
            {
                IsDark = false,
                Window = Hex(0xF3F3F3),
                Layer = Hex(0xF9F9F9),
                Card = Hex(0xFFFFFF),
                CardRaised = Hex(0xFFFFFF),
                Flyout = Hex(0xF9F9F9),
                Control = Hex(0xFBFBFB),
                ControlHover = Hex(0xF5F5F5),
                ControlPressed = Hex(0xF0F0F0),
                InputBack = Hex(0xFFFFFF),
                InputBottom = Hex(0x8A8A8A),

                StrokeSubtle = Hex(0xEDEDED),
                Stroke = Hex(0xE5E5E5),
                StrokeStrong = Hex(0xD1D1D1),

                HoverFill = Hex(0xF0F0F0),
                PressedFill = Hex(0xEBEBEB),
                SelectedFill = Hex(0xE9E9E9),

                TextPrimary = Hex(0x1B1B1B),
                TextSecondary = Hex(0x5D5D5D),
                TextTertiary = Hex(0x6B6B6B),
                TextDisabled = Hex(0xA0A0A0),
                Link = Hex(0x005FB8),

                Accent = Hex(0x005FB8),
                AccentHover = Hex(0x1A6FC2),
                OnAccent = Hex(0xFFFFFF),

                Good = Hex(0x0F7B0F),
                Caution = Hex(0x9D5D00),
                Critical = Hex(0xC42B1C),
                Info = Hex(0x005FB8),

                NeutralPill = new ColorPair(Hex(0xEDEDED), Hex(0x3D3D3D)),
                InfoPill = new ColorPair(Hex(0xE0EEFA), Hex(0x0F4C8C)),
                CautionPill = new ColorPair(Hex(0xFFF4CE), Hex(0x7A4A00)),
                Verified = new ColorPair(Hex(0xDFF6DD), Hex(0x0F5A0F)),
                Unverified = new ColorPair(Hex(0xE3ECFA), Hex(0x0F4C8C)),
                Invalid = new ColorPair(Hex(0xFDE7E9), Hex(0xA4262C)),
                Unregistered = new ColorPair(Hex(0xEFE7FB), Hex(0x5B3A9E)),
                WindowsFeature = new ColorPair(Hex(0xEDEDED), Hex(0x4D4D4D)),
                StoreApp = new ColorPair(Hex(0xDDF1F9), Hex(0x005A7A)),
                NoCertificate = new ColorPair(Hex(0xE6E6E6), Hex(0x4D4D4D)),

                TileColors = new[]
                {
                    Hex(0xF1E6CF), Hex(0xF3DCCB), Hex(0xDCE0EC), Hex(0xD3E3F3), Hex(0xF2D6E3),
                    Hex(0xF3E2CF), Hex(0xF3D3D3), Hex(0xD3E6EE), Hex(0xE4E4E4)
                },
                TileText = Hex(0x3A3A3A)
            };
            p.ApplyAccent(accent, 4);
            return p;
        }

        /// <summary>
        ///     The fixed accents come from the design: light pastels on the dark layer, darker shades of the same hue
        ///     on the light one so white text stays readable on them. System keeps the Windows accent colour.
        /// </summary>
        private void ApplyAccent(ThemeAccent choice, int systemShadeIndex)
        {
            var fixedAccent = choice switch
            {
                ThemeAccent.Blue => IsDark ? 0x4CC2FF : 0x005FB8,
                ThemeAccent.Green => IsDark ? 0x7CE0A6 : 0x0F7B3F,
                ThemeAccent.Amber => IsDark ? 0xFFB86B : 0xB85C00,
                ThemeAccent.Violet => IsDark ? 0xC7A6FF : 0x6B46C1,
                _ => -1
            };

            if (fixedAccent < 0)
            {
                ApplySystemAccent(systemShadeIndex);
                return;
            }

            Accent = Hex(fixedAccent);
            AccentHover = IsDark ? ColorTools.Blend(Accent, Color.Black, 0.1) : ColorTools.Blend(Accent, Color.White, 0.1);
        }

        /// <summary>
        ///     Follow the Windows accent colour. Windows stores 8 shades of it, from Light3 (0) to Dark3 (6);
        ///     dark mode uses Light2 and light mode uses Dark1, as Windows 11 itself does.
        /// </summary>
        private void ApplySystemAccent(int shadeIndex)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
                if (key?.GetValue("AccentPalette") is not byte[] bytes || bytes.Length < 32)
                    return;

                var offset = shadeIndex * 4;
                var accent = Color.FromArgb(bytes[offset], bytes[offset + 1], bytes[offset + 2]);

                // Guard against an unreadable shade on this palette's background
                if (ColorTools.Contrast(accent, Layer) < 3)
                    return;

                Accent = accent;
                AccentHover = IsDark ? ColorTools.Blend(accent, Color.Black, 0.1) : ColorTools.Blend(accent, Color.White, 0.1);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
            {
                Console.WriteLine(ex);
            }
        }

        public Color GetTileColor(string seed)
        {
            if (string.IsNullOrEmpty(seed)) return TileColors[^1];
            unchecked
            {
                var hash = 17;
                foreach (var c in seed) hash = hash * 31 + c;
                return TileColors[(hash & 0x7fffffff) % TileColors.Length];
            }
        }

        private static Color Hex(int rgb) => Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }

    internal static class ColorTools
    {
        public static Color Blend(Color from, Color to, double amount)
        {
            amount = Math.Clamp(amount, 0, 1);
            return Color.FromArgb(
                (int)Math.Round(from.R + (to.R - from.R) * amount),
                (int)Math.Round(from.G + (to.G - from.G) * amount),
                (int)Math.Round(from.B + (to.B - from.B) * amount));
        }

        public static double Luminance(Color c)
        {
            static double Channel(int v)
            {
                var s = v / 255d;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        public static double Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>
        ///     Keep a foreground colour readable on a background: neutral colours become the palette's text colour,
        ///     tinted ones keep their hue and get the lightness that reads on the background.
        /// </summary>
        public static Color EnsureReadable(Color fore, Color back, FluentPalette palette)
        {
            if (fore.A < 255 || Contrast(fore, back) >= 4.5)
                return fore;

            var saturation = fore.GetSaturation();
            if (saturation < 0.2f || fore.IsSystemColor)
                return palette.TextPrimary;

            var darkBack = Luminance(back) < 0.3;
            return FromHsl(fore.GetHue(), Math.Min(saturation, 0.8f), darkBack ? 0.78f : 0.32f);
        }

        public static bool IsLightNeutral(Color c)
        {
            if (c.A < 255) return false;
            var max = Math.Max(c.R, Math.Max(c.G, c.B));
            var min = Math.Min(c.R, Math.Min(c.G, c.B));
            return min >= 200 && max - min <= 16;
        }

        private static Color FromHsl(float h, float s, float l)
        {
            var c = (1 - Math.Abs(2 * l - 1)) * s;
            var x = c * (1 - Math.Abs(h / 60f % 2 - 1));
            var m = l - c / 2;
            float r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return Color.FromArgb(
                (int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }
    }
}

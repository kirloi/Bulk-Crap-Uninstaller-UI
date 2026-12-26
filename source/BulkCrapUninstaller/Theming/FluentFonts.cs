/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Fonts of the Fluent theme. Sizes are given in CSS pixels at 96 DPI, as in the design,
    ///     and converted to points so WinForms scales them with the monitor DPI.
    /// </summary>
    internal static class FluentFonts
    {
        private static readonly Dictionary<(string, float, FontStyle), Font> Cache = new();
        private static readonly Lazy<HashSet<string>> InstalledFamilies = new(() =>
        {
            using var collection = new InstalledFontCollection();
            return new HashSet<string>(collection.Families.Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
        });

        public static string TextFamily => Pick("Segoe UI Variable Text", "Segoe UI");
        public static string DisplayFamily => Pick("Segoe UI Variable Display", "Segoe UI Variable Text", "Segoe UI");
        public static string MonoFamily => Pick("Cascadia Mono", "Consolas");

        /// <summary>
        ///     Segoe Fluent Icons ships with Windows 11; Windows 10 has the same glyphs at the same
        ///     code points in Segoe MDL2 Assets.
        /// </summary>
        public static string IconFamily => Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

        public static Font Body => Get(TextFamily, 14);
        public static Font BodyStrong => Get(TextFamily, 14, FontStyle.Bold);
        public static Font Small => Get(TextFamily, 13);
        public static Font Caption => Get(TextFamily, 12);
        public static Font CaptionStrong => Get(TextFamily, 12, FontStyle.Bold);
        public static Font Section => Get(DisplayFamily, 16, FontStyle.Bold);
        public static Font PaneTitle => Get(DisplayFamily, 20, FontStyle.Bold);
        public static Font Title => Get(DisplayFamily, 28, FontStyle.Bold);
        public static Font Mono => Get(MonoFamily, 12);

        public static Font Icon(float px) => Get(IconFamily, px);

        public static Font Get(string family, float px, FontStyle style = FontStyle.Regular)
        {
            var key = (family, px, style);
            if (!Cache.TryGetValue(key, out var font))
            {
                // Semibold has no FontStyle; Bold of the Variable families reads close enough to the design's 600
                font = new Font(family, px * 0.75f, style, GraphicsUnit.Point);
                Cache[key] = font;
            }
            return font;
        }

        private static string Pick(params string[] families)
        {
            foreach (var family in families)
            {
                if (InstalledFamilies.Value.Contains(family))
                    return family;
            }
            return SystemFonts.MessageBoxFont?.FontFamily.Name ?? families[^1];
        }
    }

    /// <summary>
    ///     Glyphs of the Windows icon fonts, checked against Microsoft's Segoe Fluent Icons reference.
    /// </summary>
    internal static class FluentIcons
    {
        public const string Delete = "\uE74D";
        public const string QuietHours = "\uE708";
        public const string Repair = "\uE90F";
        public const string SelectAll = "\uE8B3";
        public const string ClearSelection = "\uE8E6";
        public const string Switch = "\uE8AB";
        public const string Location = "\uE81D";
        public const string Info = "\uE946";
        public const string More = "\uE712";
        public const string Refresh = "\uE72C";
        public const string ViewAll = "\uE8A9";
        public const string AllApps = "\uE71D";
        public const string Pc = "\uE977";
        public const string Shop = "\uE719";
        public const string Power = "\uE7E8";
        public const string Globe = "\uE774";
        public const string Component = "\uE950";
        public const string Package = "\uE7B8";
        public const string Download = "\uE896";
        public const string Equalizer = "\uE9E9";
        public const string Folder = "\uE8B7";
        public const string FolderOpen = "\uE838";
        public const string Warning = "\uE7BA";
        public const string Add = "\uE710";
        public const string CheckList = "\uE9D5";
        public const string Erase = "\uE75C";
        public const string Settings = "\uE713";
        public const string Search = "\uE721";
        public const string CheckMark = "\uE73E";
        public const string ChevronDown = "\uE70D";
        public const string ChevronUp = "\uE70E";
        public const string ChevronRight = "\uE76C";
        public const string Copy = "\uE8C8";
        public const string List = "\uEA37";
        public const string Back = "\uE72B";
        public const string Forward = "\uE72A";
        public const string Gripper = "\uE784";
        public const string Stopwatch = "\uE916";
        public const string Share = "\uE72D";
        public const string Save = "\uE74E";
        public const string Cancel = "\uE711";
        public const string ErrorBadge = "\uE783";
        public const string Help = "\uE897";
        public const string Display = "\uE7F4";
        public const string Console = "\uE756";

        public static void Draw(Graphics g, string glyph, Rectangle bounds, Color color, float px)
        {
            TextRenderer.DrawText(g, glyph, FluentFonts.Icon(px), bounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping);
        }
    }
}

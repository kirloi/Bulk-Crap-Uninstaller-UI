/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using BulkCrapUninstaller.Properties;
using SimpleTreeMap;
using UninstallTools;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Draws BCU's size map with the Fluent category colours, rounded blocks and names inside the large blocks.
    /// </summary>
    internal static class FluentTreeMapPainter
    {
        /// <summary>
        ///     Same order of precedence as BCU's GetApplicationTreemapColor, with the Fluent palette.
        /// </summary>
        public static ColorPair GetCategory(ApplicationUninstallerEntry entry, FluentPalette p)
        {
            if (entry.UninstallerKind == UninstallerType.WindowsFeature) return p.WindowsFeature;
            if (entry.UninstallerKind == UninstallerType.StoreApp) return p.StoreApp;
            if (entry.IsOrphaned) return p.Unregistered;
            if (!entry.IsValid) return p.Invalid;

            if (Settings.Default.AdvancedTestCertificates)
            {
                var certificate = entry.IsCertificateValid(true);
                if (certificate.HasValue)
                    return certificate.Value ? p.Verified : p.Unverified;
            }

            return p.NoCertificate;
        }

        public static void Paint(Control owner, Graphics g, Rectangle client, IReadOnlyList<SliceRectangle<object>> rectangles,
            ICollection<object> selected)
        {
            var p = ThemeManager.Palette;
            using (var back = new SolidBrush(p.Layer))
                g.FillRectangle(back, client);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var px = owner.DeviceDpi / 96f;

            foreach (var r in rectangles)
            {
                var bounds = r.PaintRect;
                if (bounds.IsEmpty) continue;

                var entry = r.Slice.Elements.FirstOrDefault()?.Object as ApplicationUninstallerEntry;
                var isSelected = r.Slice.Elements.Any(x => selected.Contains(x.Object));
                var colors = entry == null ? p.NoCertificate : GetCategory(entry, p);
                var fill = isSelected ? p.Accent : colors.Fill;
                var text = isSelected ? p.OnAccent : colors.Text;

                var block = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1, bounds.Height - 1);
                var radius = Math.Min(block.Width, block.Height) >= 12 * px ? 4 * px : 0;
                using (var path = FluentToolStripRenderer.RoundedRect(block, radius))
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);

                if (entry == null || block.Width < 96 * px || block.Height < 38 * px) continue;

                var pad = (int)(10 * px);
                var nameFont = FluentFonts.Get(FluentFonts.TextFamily, 13, FontStyle.Bold);
                var lineHeight = TextRenderer.MeasureText(g, "Ag", nameFont).Height;
                var textArea = new Rectangle((int)block.X + pad, (int)block.Y + (int)(8 * px), (int)block.Width - pad * 2, lineHeight);
                const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

                TextRenderer.DrawText(g, entry.DisplayName, nameFont, textArea, text, flags);
                if (block.Height >= 56 * px)
                {
                    textArea.Y += lineHeight;
                    var detail = entry.EstimatedSize + " · " + TypePillRenderer.GetShortKind(entry.UninstallerKind);
                    TextRenderer.DrawText(g, detail, FluentFonts.Caption, textArea, isSelected ? p.OnAccent : ColorTools.Blend(text, fill, 0.2), flags);
                }
            }
        }
    }
}

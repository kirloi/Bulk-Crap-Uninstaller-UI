/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using BrightIdeasSoftware;
using BulkCrapUninstaller.Properties;
using Klocman.Localising;
using UninstallTools;
using UninstallTools.Junk.Confidence;
using UninstallTools.Junk.Containers;
using UninstallTools.Uninstaller;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Default cell of the Fluent lists: BCU's normal drawing plus a hairline between rows.
    /// </summary>
    internal class FluentCellRenderer : BaseRenderer
    {
        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);

            if (IsPrimaryColumn)
            {
                // Same nudge as OLV's StandardRender, so the checkbox and icon line up with native rows
                var inner = r;
                inner.X += 3;
                inner.Width -= 1;
                DrawAlignedImageAndText(g, ApplyCellPadding(inner));
                return;
            }

            var text = GetText();
            if (string.IsNullOrEmpty(text)) return;

            var bounds = Rectangle.Inflate(r, -Px(ListView, 8), 0);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            flags |= CellHorizontalAlignment switch
            {
                HorizontalAlignment.Right => TextFormatFlags.Right,
                HorizontalAlignment.Center => TextFormatFlags.HorizontalCenter,
                _ => TextFormatFlags.Left
            };
            TextRenderer.DrawText(g, text, FluentFonts.Small, bounds, IsItemSelected ? P.TextPrimary : P.TextSecondary, flags);
        }

        protected static FluentPalette P => ThemeManager.Palette;

        protected static int Px(Control c, int designPixels) => (int)Math.Round(designPixels * c.DeviceDpi / 96f);

        /// <summary>Same test as OLV's private ColumnIsPrimary: only the first column shows the row checkbox.</summary>
        protected bool IsPrimaryColumn => Column != null && Column.Index == 0;

        protected static void DrawDivider(Graphics g, Rectangle r)
        {
            using var pen = new Pen(P.StrokeSubtle);
            g.DrawLine(pen, r.Left - 1, r.Bottom - 1, r.Right + 1, r.Bottom - 1);
        }

        /// <summary>Background without OLV's row colours: Fluent shows categories as pills instead.</summary>
        protected void DrawFluentBackground(Graphics g, Rectangle r)
        {
            if (!IsDrawBackground) return;
            var color = IsItemSelected ? P.SelectedFill : ListView.BackColor;
            using var brush = new SolidBrush(color);
            g.FillRectangle(brush, r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2);
        }

        protected static int DrawPill(Graphics g, Control owner, Rectangle cell, int x, string text, ColorPair colors)
        {
            var font = FluentFonts.Caption;
            var textSize = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            var height = Px(owner, 20);
            var width = textSize.Width + Px(owner, 16);
            if (x + width > cell.Right) return x;

            var pill = new Rectangle(x, cell.Y + (cell.Height - height) / 2, width, height);
            FluentToolStripRenderer.FillRounded(g, pill, colors.Fill, height / 2);
            TextRenderer.DrawText(g, text, font, pill, colors.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return pill.Right + Px(owner, 6);
        }
    }

    /// <summary>
    ///     Name column: checkbox, app icon (or a letter tile when there is none), name over publisher
    ///     (name alone in compact density).
    /// </summary>
    internal sealed class AppNameRenderer : FluentCellRenderer
    {
        private static readonly ConditionalWeakTable<ApplicationUninstallerEntry, Bitmap> IconCache = new();

        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);

            if (RowObject is not ApplicationUninstallerEntry entry)
            {
                base.Render(g, r);
                return;
            }

            var lv = ListView;
            var content = r;
            content.X += Px(lv, 8);
            content.Width -= Px(lv, 8);

            if (lv.CheckBoxes && IsPrimaryColumn)
            {
                var size = Px(lv, 18);
                var box = new Rectangle(content.X, content.Y + (content.Height - size) / 2, size, size);
                FluentCheckGlyph.Draw(g, lv, box, ListItem.CheckState, lv.Enabled, IsCheckboxHot);
                var used = size + Px(lv, 12);
                content.X += used;
                content.Width -= used;
            }

            var compact = ThemeManager.IsCompact;
            var tileSize = Px(lv, compact ? 24 : 32);
            var tile = new Rectangle(content.X, content.Y + (content.Height - tileSize) / 2, tileSize, tileSize);
            DrawTile(g, lv, tile, entry, Px(lv, compact ? 6 : 8), compact ? 18 : 24);

            var textLeft = tile.Right + Px(lv, 12);
            var textBounds = new Rectangle(textLeft, content.Y, Math.Max(0, content.Right - textLeft - Px(lv, 4)), content.Height);
            var name = entry.DisplayName ?? string.Empty;
            // Compact rows have a Publisher column of their own
            var publisher = compact ? null : entry.PublisherTrimmed;

            var nameFont = FluentFonts.BodyStrong;
            var subFont = FluentFonts.Caption;
            var nameHeight = TextRenderer.MeasureText(g, "Ag", nameFont).Height;
            var subHeight = string.IsNullOrEmpty(publisher) ? 0 : TextRenderer.MeasureText(g, "Ag", subFont).Height;
            var top = textBounds.Y + (textBounds.Height - nameHeight - subHeight) / 2;

            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, name, nameFont, new Rectangle(textBounds.X, top, textBounds.Width, nameHeight), P.TextPrimary, flags);
            if (subHeight > 0)
                TextRenderer.DrawText(g, publisher, subFont, new Rectangle(textBounds.X, top + nameHeight, textBounds.Width, subHeight), P.TextTertiary, flags);
        }

        /// <summary>
        ///     The checkbox sits further right than OLV's own layout, so clicks must be matched to where it is drawn.
        /// </summary>
        protected override void HandleHitTest(Graphics g, OlvListViewHitTestInfo hti, int x, int y)
        {
            var lv = ListView;
            if (lv.CheckBoxes && IsPrimaryColumn)
            {
                var content = Bounds;
                content.X += Px(lv, 8);
                var size = Px(lv, 18);
                var box = new Rectangle(content.X, AlignVertically(content, size), size, size);
                box.Inflate(Px(lv, 4), Px(lv, 4));
                if (box.Contains(x, y))
                {
                    hti.HitTestLocation = HitTestLocation.CheckBox;
                    return;
                }
            }

            hti.HitTestLocation = HitTestLocation.Text;
        }

        /// <summary>The app's icon on a soft square, or its initials on a coloured one when it has no icon.</summary>
        internal static void DrawTile(Graphics g, Control owner, Rectangle tile, ApplicationUninstallerEntry entry, int radius, int iconDesignPx)
        {
            var icon = GetIconBitmap(entry);
            if (icon != null)
            {
                FluentToolStripRenderer.FillRounded(g, tile, P.IsDark ? P.CardRaised : P.Window, radius);
                var iconSize = Px(owner, iconDesignPx);
                var iconRect = new Rectangle(tile.X + (tile.Width - iconSize) / 2, tile.Y + (tile.Height - iconSize) / 2, iconSize, iconSize);
                var oldMode = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, iconRect);
                g.InterpolationMode = oldMode;
                return;
            }

            FluentToolStripRenderer.FillRounded(g, tile, P.GetTileColor(entry.DisplayName), radius);
            var initialsFont = tile.Height >= Px(owner, 40) ? FluentFonts.Get(FluentFonts.TextFamily, 18, FontStyle.Bold) : FluentFonts.CaptionStrong;
            TextRenderer.DrawText(g, GetInitials(entry.DisplayName), initialsFont, tile, P.TileText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private static Bitmap GetIconBitmap(ApplicationUninstallerEntry entry)
        {
            if (IconCache.TryGetValue(entry, out var cached)) return cached;

            Bitmap bitmap = null;
            try
            {
                var icon = entry.GetIcon();
                if (icon != null)
                {
                    using var sized = new Icon(icon, 48, 48);
                    bitmap = sized.ToBitmap();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException or InvalidOperationException)
            {
                Console.WriteLine(ex);
            }

            // Icons load in the background after the list appears; only a found icon is kept,
            // so a row drawn early gets its icon on a later paint
            if (bitmap != null)
                IconCache.AddOrUpdate(entry, bitmap);
            return bitmap;
        }

        internal static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";

            var words = name.Split(new[] { ' ', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetter(w[0])).ToList();
            if (words.Count == 0) return name.Substring(0, 1).ToUpperInvariant();

            var first = words[0];
            // Acronyms keep their first two letters: "OBS Studio" is OB, "HP Smart" is HP
            if (first.Length >= 2 && first.Take(2).All(char.IsUpper))
                return first.Substring(0, 2);

            return words.Count > 1
                ? string.Concat(char.ToUpperInvariant(first[0]), char.ToUpperInvariant(words[1][0]))
                : char.ToUpperInvariant(first[0]).ToString();
        }
    }

    /// <summary>
    ///     Size column: the size, and under it a thin bar against the largest app in view.
    /// </summary>
    internal sealed class SizeBarRenderer : FluentCellRenderer
    {
        private readonly Func<long> _largestSizeGetter;

        public SizeBarRenderer(Func<long> largestSizeGetter)
        {
            _largestSizeGetter = largestSizeGetter;
        }

        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);

            if (RowObject is not ApplicationUninstallerEntry entry) return;

            var lv = ListView;
            var content = Rectangle.Inflate(r, -Px(lv, 8), 0);
            var text = GetText();
            var font = FluentFonts.Small;
            var textHeight = TextRenderer.MeasureText(g, "Ag", font).Height;
            var barHeight = Px(lv, 3);
            var gap = Px(lv, 6);
            var top = content.Y + (content.Height - textHeight - gap - barHeight) / 2;

            TextRenderer.DrawText(g, text, font, new Rectangle(content.X, top, content.Width, textHeight), P.TextPrimary,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            var barWidth = Math.Min(Px(lv, 72), content.Width);
            var track = new Rectangle(content.X, top + textHeight + gap, barWidth, barHeight);
            FluentToolStripRenderer.FillRounded(g, track, P.Stroke, 1);

            var largest = _largestSizeGetter();
            var size = entry.EstimatedSize.GetKbSize();
            if (largest > 0 && size > 0)
            {
                var fill = track;
                fill.Width = Math.Max(Px(lv, 2), (int)Math.Round(track.Width * Math.Min(1d, size / (double)largest)));
                FluentToolStripRenderer.FillRounded(g, fill, P.TextTertiary, 1);
            }
        }
    }

    /// <summary>
    ///     Type column: the installer kind as a short neutral pill.
    /// </summary>
    internal sealed class TypePillRenderer : FluentCellRenderer
    {
        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);
            if (RowObject is not ApplicationUninstallerEntry entry) return;

            var x = r.X + Px(ListView, 8);
            DrawPill(g, ListView, r, x, GetShortKind(entry.UninstallerKind), P.NeutralPill);
        }

        internal static string GetShortKind(UninstallerType kind)
        {
            return kind switch
            {
                UninstallerType.Msiexec => "MSI",
                UninstallerType.InnoSetup => "Inno",
                UninstallerType.Steam => "Steam",
                UninstallerType.Nsis => "NSIS",
                UninstallerType.InstallShield => "InstallShield",
                UninstallerType.SdbInst => "SdbInst",
                UninstallerType.WindowsFeature => "Feature",
                UninstallerType.WindowsUpdate => "Update",
                UninstallerType.StoreApp => "Store",
                UninstallerType.SimpleDelete => "Folder",
                UninstallerType.Chocolatey => "Chocolatey",
                UninstallerType.Oculus => "Oculus",
                UninstallerType.PowerShell => "PowerShell",
                UninstallerType.Unknown => "Unknown",
                _ => kind.ToString()
            };
        }
    }

    /// <summary>
    ///     Status column: the states BCU shows as row colours and separate columns, as pills.
    /// </summary>
    internal sealed class StatusPillRenderer : FluentCellRenderer
    {
        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);
            if (RowObject is not ApplicationUninstallerEntry entry) return;

            var x = r.X + Px(ListView, 8);
            foreach (var (text, colors) in GetStatusPills(entry, P))
                x = DrawPill(g, ListView, r, x, text, colors);
        }

        internal static IEnumerable<(string Text, ColorPair Colors)> GetStatusPills(ApplicationUninstallerEntry entry, FluentPalette p)
        {
            var settings = Settings.Default;

            if (settings.AdvancedTestCertificates)
            {
                var certificate = entry.IsCertificateValid(true);
                if (certificate == true) yield return ("Verified", p.Verified);
                else if (certificate == false) yield return ("Unverified", p.Unverified);
            }

            if (!entry.IsValid && settings.AdvancedTestInvalid) yield return ("No uninstaller", p.Invalid);
            if (entry.IsOrphaned) yield return ("Unregistered", p.Unregistered);
            if (entry.IsProtected) yield return ("Protected", p.NeutralPill);
            if (entry.HasStartups) yield return ("Autostart", p.InfoPill);
            if (entry.IsUpdate) yield return ("Update", p.NeutralPill);
        }
    }

    /// <summary>
    ///     Progress window status column: the uninstall state as a coloured pill, then any error message.
    /// </summary>
    internal sealed class UninstallStatusRenderer : FluentCellRenderer
    {
        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);
            if (RowObject is not BulkUninstallEntry entry) return;

            var x = DrawPill(g, ListView, r, r.X + Px(ListView, 8), entry.CurrentStatus.GetLocalisedName(), GetColors(entry.CurrentStatus, P));
            if (entry.CurrentError == null) return;

            var bounds = new Rectangle(x, r.Y, Math.Max(0, r.Right - x - Px(ListView, 4)), r.Height);
            TextRenderer.DrawText(g, entry.CurrentError.Message, FluentFonts.Caption, bounds, P.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        internal static ColorPair GetColors(UninstallStatus status, FluentPalette p)
        {
            return status switch
            {
                UninstallStatus.Completed => p.Verified,
                UninstallStatus.Uninstalling => p.InfoPill,
                UninstallStatus.Failed or UninstallStatus.Invalid => p.Invalid,
                UninstallStatus.Skipped or UninstallStatus.Paused => p.CautionPill,
                _ => p.NeutralPill
            };
        }
    }

    /// <summary>
    ///     Leftover window confidence column: a four-step meter and the confidence word.
    /// </summary>
    internal sealed class ConfidenceRenderer : FluentCellRenderer
    {
        public override void Render(Graphics g, Rectangle r)
        {
            DrawFluentBackground(g, r);
            DrawDivider(g, r);
            if (RowObject is not IJunkResult junk) return;

            var level = junk.Confidence?.GetConfidence() ?? ConfidenceLevel.Unknown;
            var (steps, color) = level switch
            {
                ConfidenceLevel.VeryGood => (4, P.Good),
                ConfidenceLevel.Good => (3, P.Good),
                ConfidenceLevel.Questionable => (2, P.Caution),
                ConfidenceLevel.Bad => (1, P.Critical),
                _ => (0, P.TextTertiary)
            };

            var lv = ListView;
            var barWidth = Px(lv, 4);
            var gap = Px(lv, 2);
            var x = r.X + Px(lv, 8);
            for (var i = 0; i < 4; i++)
            {
                var height = Px(lv, 6 + i * 3);
                var bar = new Rectangle(x, r.Y + (r.Height + Px(lv, 15)) / 2 - height, barWidth, height);
                FluentToolStripRenderer.FillRounded(g, bar, i < steps ? color : P.Stroke, 1);
                x += barWidth + gap;
            }

            var textBounds = new Rectangle(x + Px(lv, 8), r.Y, Math.Max(0, r.Right - x - Px(lv, 12)), r.Height);
            TextRenderer.DrawText(g, level.GetLocalisedName(), FluentFonts.Small, textBounds, P.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }
}

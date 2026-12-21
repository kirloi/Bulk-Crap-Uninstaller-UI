/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Klocman.Localising;
using Klocman.Tools;
using UninstallTools;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     What the details pane's buttons do with the app it shows. Supplied by the main window,
    ///     which owns BCU's uninstaller and list.
    /// </summary>
    internal sealed class DetailsPaneActions
    {
        public Action<ApplicationUninstallerEntry> Uninstall { get; init; }
        public Action<ApplicationUninstallerEntry> Modify { get; init; }
        public Action<Control> ShowMore { get; init; }
        public Action<ApplicationUninstallerEntry> OpenInstallFolder { get; init; }
        public Action<ApplicationUninstallerEntry> OpenInRegedit { get; init; }
        public Action<ApplicationUninstallerEntry> SearchOnline { get; init; }
        public Action<ApplicationUninstallerEntry> CopyDetails { get; init; }
    }

    /// <summary>
    ///     The pane on the right of the app list: the focused app's main facts, without opening the Properties window.
    /// </summary>
    internal sealed class FluentDetailsPane : Panel, IFluentSkinHost
    {
        private sealed class Field
        {
            public string Label;
            public string Value;
            public bool Mono;
            public Field Pair;
            public Rectangle LabelBounds;
            public Rectangle ValueBounds;
        }

        private const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl |
                                                  TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        private readonly DetailsPaneActions _actions;
        private readonly FluentButton _uninstall;
        private readonly FluentButton _modify;
        private readonly FluentButton _more;
        private readonly FluentButton[] _links;
        private readonly List<Field> _fields = new();
        private readonly ToolTip _toolTip = new();

        private ApplicationUninstallerEntry _entry;
        private Rectangle _tile, _title, _subtitle, _card;
        private readonly List<(Rectangle Bounds, string Text, ColorPair Colors)> _pills = new();

        public FluentDetailsPane(DetailsPaneActions actions)
        {
            _actions = actions;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            AutoScroll = true;
            AccessibleName = "Selected app";

            _uninstall = new FluentButton { Text = "Uninstall", ButtonStyle = FluentButtonStyle.Standard };
            _uninstall.Click += (s, e) => Run(_actions.Uninstall);
            _modify = new FluentButton { Text = "Modify", ButtonStyle = FluentButtonStyle.Standard };
            _modify.Click += (s, e) => Run(_actions.Modify);
            _more = new FluentButton { Text = "More", Glyph = FluentIcons.More, IconOnly = true, ButtonStyle = FluentButtonStyle.Standard };
            _more.Click += (s, e) => _actions.ShowMore?.Invoke(_more);
            _toolTip.SetToolTip(_more, "More actions");

            _links = new[]
            {
                CreateLink(FluentIcons.FolderOpen, "Open install folder", _actions.OpenInstallFolder),
                CreateLink(FluentIcons.List, "Open key in Registry Editor", _actions.OpenInRegedit),
                CreateLink(FluentIcons.Globe, "Search online", _actions.SearchOnline),
                CreateLink(FluentIcons.Copy, "Copy details", _actions.CopyDetails)
            };

            Controls.Add(_uninstall);
            Controls.Add(_modify);
            Controls.Add(_more);
            Controls.AddRange(_links);

            ShowEntry(null);
        }

        private FluentButton CreateLink(string glyph, string text, Action<ApplicationUninstallerEntry> action)
        {
            var link = new FluentButton { Text = text, Glyph = glyph, AlignLeft = true, DesignHeight = 32, Font = FluentFonts.Small };
            link.Click += (s, e) => Run(action);
            return link;
        }

        private void Run(Action<ApplicationUninstallerEntry> action)
        {
            if (_entry != null) action?.Invoke(_entry);
        }

        public ApplicationUninstallerEntry Entry => _entry;

        public void ShowEntry(ApplicationUninstallerEntry entry)
        {
            _entry = entry;
            _fields.Clear();

            var hasEntry = entry != null;
            foreach (Control child in Controls)
                child.Visible = hasEntry;

            if (hasEntry)
            {
                _modify.Enabled = !string.IsNullOrEmpty(entry.ModifyPath);
                _links[0].Enabled = !string.IsNullOrEmpty(entry.InstallLocation);
                _links[1].Enabled = !string.IsNullOrEmpty(entry.RegistryPath);

                var size = new Field { Label = "Size", Value = entry.EstimatedSize.GetKbSize() > 0 ? entry.EstimatedSize.ToString() : "Unknown" };
                size.Pair = new Field
                {
                    Label = "Installed",
                    Value = entry.InstallDate.Year <= 1 ? "Unknown" : entry.InstallDate.ToString("d MMM yyyy", CultureInfo.CurrentCulture)
                };
                _fields.Add(size);
                AddField("Install location", entry.InstallLocation, false);
                AddField("Uninstall command", entry.UninstallString, true);
                AddField("Quiet uninstall command", entry.QuietUninstallString, true);
                AddField("Registry key", entry.RegistryPath, true);

                var startup = new Field { Label = "Starts with Windows", Value = entry.HasStartups ? "Yes" : "No" };
                startup.Pair = new Field { Label = "System component", Value = entry.SystemComponent ? "Yes" : "No" };
                _fields.Add(startup);
            }

            AccessibleDescription = hasEntry ? entry.DisplayName : null;
            AutoScrollPosition = Point.Empty;
            LayoutContent();
            Invalidate();
        }

        private void AddField(string label, string value, bool mono)
        {
            if (string.IsNullOrEmpty(value)) return;
            _fields.Add(new Field { Label = label, Value = value, Mono = mono });
        }

        public void ApplyHostColors(FluentPalette palette)
        {
            BackColor = palette.Layer;
            ThemeManager.EnsureNativeTheme(this);
            Invalidate();
        }

        private int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutContent();
        }

        private void LayoutContent()
        {
            if (_entry == null || Width <= 0)
            {
                AutoScrollMinSize = Size.Empty;
                return;
            }

            var scroll = AutoScrollPosition;
            var left = Px(20);
            var width = Math.Max(Px(120), ClientSize.Width - Px(40));
            var y = Px(24);

            // Header: tile, name, publisher and version
            var tileSize = Px(48);
            _tile = new Rectangle(left, y, tileSize, tileSize);
            var textLeft = _tile.Right + Px(14);
            var textWidth = Math.Max(Px(40), left + width - textLeft);
            var titleHeight = TextRenderer.MeasureText("Ag", FluentFonts.PaneTitle).Height;
            var subHeight = TextRenderer.MeasureText("Ag", FluentFonts.Small).Height;
            var headerTop = y + (tileSize - titleHeight - subHeight) / 2;
            _title = new Rectangle(textLeft, headerTop, textWidth, titleHeight);
            _subtitle = new Rectangle(textLeft, headerTop + titleHeight, textWidth, subHeight);
            y = _tile.Bottom + Px(20);

            // Pills
            _pills.Clear();
            var p = ThemeManager.Palette;
            var x = left;
            var pillHeight = Px(20);
            foreach (var (text, colors) in GetPills(_entry, p))
            {
                var w = TextRenderer.MeasureText(text, FluentFonts.Caption, Size.Empty, TextFormatFlags.NoPadding).Width + Px(16);
                if (x > left && x + w > left + width)
                {
                    x = left;
                    y += pillHeight + Px(6);
                }
                _pills.Add((new Rectangle(x, y, w, pillHeight), text, colors));
                x += w + Px(6);
            }
            if (_pills.Count > 0) y += pillHeight + Px(20);

            // Buttons
            var buttonHeight = Px(36);
            var moreWidth = Px(40);
            var gap = Px(8);
            var half = (width - moreWidth - gap * 2) / 2;
            _uninstall.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, half, buttonHeight);
            _modify.Bounds = new Rectangle(left + half + gap + scroll.X, y + scroll.Y, half, buttonHeight);
            _more.Bounds = new Rectangle(left + width - moreWidth + scroll.X, y + scroll.Y, moreWidth, buttonHeight);
            y += buttonHeight + Px(20);

            // Card with the facts
            var pad = Px(16);
            var cardTop = y;
            var innerWidth = width - pad * 2;
            y += pad;
            var labelHeight = TextRenderer.MeasureText("Ag", FluentFonts.Caption).Height;
            foreach (var field in _fields)
            {
                var columnWidth = field.Pair == null ? innerWidth : (innerWidth - Px(16)) / 2;
                var rowHeight = PlaceField(field, left + pad, y, columnWidth, labelHeight);
                if (field.Pair != null)
                    rowHeight = Math.Max(rowHeight, PlaceField(field.Pair, left + pad + columnWidth + Px(16), y, columnWidth, labelHeight));
                y += rowHeight + Px(14);
            }
            y += pad - Px(14);
            _card = new Rectangle(left, cardTop, width, y - cardTop);
            y += Px(20);

            // Links
            foreach (var link in _links)
            {
                link.Bounds = new Rectangle(left - Px(12) + scroll.X, y + scroll.Y, width + Px(12), Px(32));
                y += Px(36);
            }

            AutoScrollMinSize = new Size(0, y + Px(16));
        }

        private int PlaceField(Field field, int x, int y, int width, int labelHeight)
        {
            field.LabelBounds = new Rectangle(x, y, width, labelHeight);
            var font = field.Mono ? FluentFonts.Mono : FluentFonts.Small;
            var valueHeight = TextRenderer.MeasureText(field.Value, font, new Size(width, int.MaxValue), WrapFlags).Height;
            field.ValueBounds = new Rectangle(x, y + labelHeight + Px(2), width, valueHeight);
            return labelHeight + Px(2) + valueHeight;
        }

        private static IEnumerable<(string Text, ColorPair Colors)> GetPills(ApplicationUninstallerEntry entry, FluentPalette p)
        {
            foreach (var pill in StatusPillRenderer.GetStatusPills(entry, p))
                yield return pill.Text == "Verified" ? ("Certificate verified", pill.Colors) : pill;

            yield return (entry.UninstallerKind.GetLocalisedName(), p.NeutralPill);

            if (entry.Is64Bit is MachineType.X64 or MachineType.Ia64)
                yield return ("64-bit", p.NeutralPill);
            else if (entry.Is64Bit == MachineType.X86)
                yield return ("32-bit", p.NeutralPill);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.Clear(p.Layer);

            using (var divider = new Pen(p.StrokeSubtle))
                g.DrawLine(divider, 0, 0, 0, Height);

            if (_entry == null)
            {
                var empty = new Rectangle(Px(20), Px(24), Math.Max(0, Width - Px(40)), Px(80));
                TextRenderer.DrawText(g, "Select an app to see its details here.", FluentFonts.Small, empty, p.TextTertiary,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                return;
            }

            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);

            AppNameRenderer.DrawTile(g, this, _tile, _entry, Px(12), 24);

            const TextFormatFlags line = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, _entry.DisplayName, FluentFonts.PaneTitle, _title, p.TextPrimary, line);
            var subtitle = string.Join(" · ", new[] { _entry.PublisherTrimmed, _entry.DisplayVersion }.Where(s => !string.IsNullOrEmpty(s)));
            TextRenderer.DrawText(g, subtitle, FluentFonts.Small, _subtitle, p.TextSecondary, line);

            foreach (var (bounds, text, colors) in _pills)
            {
                FluentToolStripRenderer.FillRounded(g, bounds, colors.Fill, bounds.Height / 2);
                TextRenderer.DrawText(g, text, FluentFonts.Caption, bounds, colors.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            FluentToolStripRenderer.FillRounded(g, _card, p.Card, Px(8));
            using (var border = FluentToolStripRenderer.RoundedRect(new RectangleF(_card.X, _card.Y, _card.Width - 1, _card.Height - 1), Px(8)))
            using (var pen = new Pen(p.StrokeSubtle))
                g.DrawPath(pen, border);

            foreach (var field in _fields)
            {
                DrawField(g, field, p);
                if (field.Pair != null) DrawField(g, field.Pair, p);
            }
        }

        private static void DrawField(Graphics g, Field field, FluentPalette p)
        {
            TextRenderer.DrawText(g, field.Label, FluentFonts.Caption, field.LabelBounds, p.TextTertiary,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, field.Value, field.Mono ? FluentFonts.Mono : FluentFonts.Small, field.ValueBounds, p.TextPrimary, WrapFlags);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}

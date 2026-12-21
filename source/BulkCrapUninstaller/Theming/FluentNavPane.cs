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

namespace BulkCrapUninstaller.Theming
{
    internal sealed class NavItem
    {
        public string Glyph { get; init; }
        public string Text { get; init; }

        /// <summary>A section title such as "Advanced", not clickable.</summary>
        public bool IsHeader { get; init; }

        /// <summary>Drawn at the bottom of the pane: tools and settings.</summary>
        public bool IsFooter { get; init; }

        /// <summary>A view that stays highlighted after a click. Tools open a window and don't.</summary>
        public bool IsView { get; init; } = true;

        public Action Activate { get; init; }
        public Func<bool> IsEnabled { get; init; } = () => true;
        public int? Count { get; set; }

        internal Rectangle Bounds;
    }

    /// <summary>
    ///     The navigation pane: each item runs one of BCU's existing quick filters, views or tools.
    /// </summary>
    internal sealed class FluentNavPane : Control, IFluentSkin
    {
        private readonly List<NavItem> _items = new();
        private NavItem _hover;
        private NavItem _focused;

        public FluentNavPane()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "App categories";
        }

        public NavItem Current { get; private set; }

        public event EventHandler CurrentChanged;

        public IReadOnlyList<NavItem> Items => _items;

        public void SetItems(IEnumerable<NavItem> items)
        {
            _items.Clear();
            _items.AddRange(items);
            Current ??= _items.FirstOrDefault(x => x.IsView && !x.IsHeader);
            LayoutItems();
            Invalidate();
        }

        public void SetCurrent(NavItem item)
        {
            if (Current == item) return;
            Current = item;
            Invalidate();
            CurrentChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ApplySkin(FluentPalette palette)
        {
            BackColor = palette.Window;
            Invalidate();
        }

        private int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutItems();
        }

        private void LayoutItems()
        {
            var x = Px(8);
            var width = Math.Max(0, Width - Px(16));
            var y = Px(4);

            foreach (var item in _items.Where(i => !i.IsFooter))
            {
                if (item.IsHeader)
                {
                    y += Px(14);
                    item.Bounds = new Rectangle(x, y, width, Px(24));
                    y += Px(26);
                    continue;
                }
                item.Bounds = new Rectangle(x, y, width, Px(36));
                y += Px(38);
            }

            var bottom = Height - Px(16);
            foreach (var item in _items.Where(i => i.IsFooter).Reverse())
            {
                bottom -= Px(36);
                item.Bounds = new Rectangle(x, bottom, width, Px(36));
                bottom -= Px(2);
            }
        }

        private NavItem HitTest(Point location) =>
            _items.FirstOrDefault(i => !i.IsHeader && i.Bounds.Contains(location));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = HitTest(e.Location);
            if (hit == _hover) return;
            _hover = hit;
            Cursor = hit != null && hit.IsEnabled() ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = null;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Run(HitTest(e.Location));
        }

        private void Run(NavItem item)
        {
            if (item == null || item.IsHeader || !item.IsEnabled()) return;
            _focused = item;
            if (item.IsView) SetCurrent(item);
            item.Activate?.Invoke();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            var clickable = _items.Where(i => !i.IsHeader).ToList();
            if (clickable.Count == 0) return;

            var index = clickable.IndexOf(_focused ?? Current ?? clickable[0]);
            switch (e.KeyCode)
            {
                case Keys.Down:
                    _focused = clickable[Math.Min(clickable.Count - 1, index + 1)];
                    break;
                case Keys.Up:
                    _focused = clickable[Math.Max(0, index - 1)];
                    break;
                case Keys.Enter:
                case Keys.Space:
                    Run(_focused ?? Current);
                    break;
                default:
                    base.OnKeyDown(e);
                    return;
            }

            AccessibilityNotifyClients(AccessibleEvents.Focus, -1);
            e.Handled = true;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.Clear(p.Window);

            foreach (var item in _items)
            {
                var r = item.Bounds;
                if (item.IsHeader)
                {
                    var header = new Rectangle(r.X + Px(12), r.Y, r.Width - Px(12), r.Height);
                    TextRenderer.DrawText(g, item.Text, FluentFonts.CaptionStrong, header, p.TextTertiary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    continue;
                }

                var enabled = item.IsEnabled();
                var isCurrent = item == Current;
                if (isCurrent || (item == _hover && enabled))
                    FluentToolStripRenderer.FillRounded(g, r, isCurrent ? p.SelectedFill : p.HoverFill, Px(6));

                if (isCurrent)
                {
                    var bar = new Rectangle(r.X, r.Y + (r.Height - Px(16)) / 2, Px(3), Px(16));
                    FluentToolStripRenderer.FillRounded(g, bar, p.Accent, Px(2));
                }

                if (Focused && ShowFocusCues && item == (_focused ?? Current))
                {
                    using var pen = new Pen(p.TextPrimary, 1.5f);
                    using var path = FluentToolStripRenderer.RoundedRect(Rectangle.Inflate(r, -1, -1), Px(5));
                    g.DrawPath(pen, path);
                }

                var fore = enabled ? p.TextPrimary : p.TextDisabled;
                var glyphBox = new Rectangle(r.X + Px(12), r.Y, Px(16), r.Height);
                if (!string.IsNullOrEmpty(item.Glyph))
                    FluentIcons.Draw(g, item.Glyph, glyphBox, fore, 16);

                var countText = item.Count?.ToString("N0", CultureInfo.CurrentCulture);
                var countWidth = countText == null ? 0 : TextRenderer.MeasureText(g, countText, FluentFonts.Caption).Width;
                var textLeft = glyphBox.Right + Px(12);
                var textBounds = new Rectangle(textLeft, r.Y, r.Right - textLeft - countWidth - Px(12), r.Height);
                TextRenderer.DrawText(g, item.Text, isCurrent ? FluentFonts.BodyStrong : FluentFonts.Body, textBounds, fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                if (countText != null)
                {
                    var countBounds = new Rectangle(r.Right - countWidth - Px(10), r.Y, countWidth, r.Height);
                    TextRenderer.DrawText(g, countText, FluentFonts.Caption, countBounds, p.TextTertiary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine);
                }
            }
        }
    }
}

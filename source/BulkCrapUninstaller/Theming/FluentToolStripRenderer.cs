/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Draws menus, toolbars and the status bar in the Fluent style: flat surfaces,
    ///     rounded hover highlights and palette colours. Reads the palette on every paint,
    ///     so a light or dark switch needs only a repaint.
    /// </summary>
    internal sealed class FluentToolStripRenderer : ToolStripProfessionalRenderer
    {
        public FluentToolStripRenderer() : base(new FluentColorTable())
        {
            RoundedEdges = false;
        }

        private static FluentPalette P => ThemeManager.Palette;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown { IsHandleCreated: true } flyout)
                FluentNative.SetFlyoutFrame(flyout.Handle, P.StrokeStrong);

            var back = e.ToolStrip switch
            {
                ToolStripDropDown => P.Flyout,
                StatusStrip => P.Window,
                _ => e.ToolStrip.BackColor
            };
            using var brush = new SolidBrush(back);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // Windows 11 draws the rounded border itself
            if (e.ToolStrip is not ToolStripDropDown || FluentNative.HasRoundedWindows) return;

            using var pen = new Pen(P.StrokeStrong);
            var r = new Rectangle(Point.Empty, e.ToolStrip.Size);
            r.Width -= 1;
            r.Height -= 1;
            e.Graphics.DrawRectangle(pen, r);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(P.Flyout);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            if (!item.Enabled || !(item.Selected || item.Pressed)) return;

            var bounds = new Rectangle(Point.Empty, item.Size);
            bounds.Inflate(item.IsOnDropDown ? -4 : -1, -1);
            FillRounded(e.Graphics, bounds, item.Pressed && !item.IsOnDropDown ? P.PressedFill : P.HoverFill, 4);
        }

        /// <summary>BCU's menu and toolbar icons are black; show them light on a dark menu.</summary>
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Image == null || e.ImageRectangle.IsEmpty) return;
            FluentControlPainters.DrawImage(e.Graphics, e.Image, CentreInLine(e.Item, e.ImageRectangle), e.Item.Enabled);
        }

        /// <summary>The status bar's cells have a sunken edge in Classic; here they are plain text.</summary>
        protected override void OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e)
        {
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            var bounds = new Rectangle(Point.Empty, item.Size);
            bounds.Inflate(-1, -1);

            var isChecked = item is ToolStripButton { Checked: true };
            if (item.Pressed)
                FillRounded(e.Graphics, bounds, P.PressedFill, 4);
            else if (item.Selected && item.Enabled)
                FillRounded(e.Graphics, bounds, P.HoverFill, 4);
            else if (isChecked)
                FillRounded(e.Graphics, bounds, P.SelectedFill, 4);
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) => OnRenderButtonBackground(e);

        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
        {
            OnRenderButtonBackground(e);
            if (e.Item is ToolStripSplitButton split)
                DrawArrow(new ToolStripArrowRenderEventArgs(e.Graphics, split, split.DropDownButtonBounds, P.TextSecondary, ArrowDirection.Down));
        }

        protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) => OnRenderButtonBackground(e);

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled
                ? P.TextDisabled
                : e.ToolStrip is StatusStrip || IsShortcutText(e) ? P.TextSecondary : P.TextPrimary;
            if (e.Item is ToolStripMenuItem { IsOnDropDown: true })
            {
                e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
                e.TextFormat = (e.TextFormat & ~TextFormatFlags.Bottom) | TextFormatFlags.VerticalCenter;
            }
            base.OnRenderItemText(e);
        }

        /// <summary>WinForms sets text and icons a few pixels apart once menu lines get extra height.</summary>
        private static Rectangle CentreInLine(ToolStripItem item, Rectangle r)
        {
            if (item.IsOnDropDown) r.Y = (item.Height - r.Height) / 2;
            return r;
        }

        /// <summary>The key combination at the right of a menu line comes through the same call as its name.</summary>
        private static bool IsShortcutText(ToolStripItemTextRenderEventArgs e) =>
            e.Item is ToolStripMenuItem { IsOnDropDown: true } item && e.Text != item.Text;

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item?.Enabled == false ? P.TextDisabled : P.TextSecondary;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(P.Stroke);
            var size = e.Item.Size;
            if (e.Vertical)
            {
                var x = size.Width / 2;
                e.Graphics.DrawLine(pen, x, 4, x, size.Height - 4);
            }
            else
            {
                var y = size.Height / 2;
                var left = e.Item.IsOnDropDown ? 8 : 0;
                e.Graphics.DrawLine(pen, left, y, size.Width - left, y);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = CentreInLine(e.Item, e.ImageRectangle);
            r.Inflate(2, 2);
            FillRounded(e.Graphics, r, P.SelectedFill, 4);

            // With its own image, the item shows the check as the highlighted frame drawn above
            if (e.Item.Image != null)
                return;

            FluentIcons.Draw(e.Graphics, FluentIcons.CheckMark, r, P.Accent, 12);
        }

        protected override void OnRenderGrip(ToolStripGripRenderEventArgs e)
        {
            // Fluent command bars have no grip
        }

        protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e)
        {
            // Windows 11 windows have no sizing grip
        }

        internal static void FillRounded(Graphics g, Rectangle r, Color color, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedRect(r, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
            g.SmoothingMode = oldMode;
        }

        internal static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            var d = radius * 2;
            if (radius <= 0 || d > r.Width || d > r.Height)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        ///     The professional renderer still reads a few colours straight from the table.
        /// </summary>
        private sealed class FluentColorTable : ProfessionalColorTable
        {
            public FluentColorTable()
            {
                UseSystemColors = false;
            }

            private static FluentPalette P => ThemeManager.Palette;

            public override Color ToolStripDropDownBackground => P.Flyout;
            public override Color ImageMarginGradientBegin => P.Flyout;
            public override Color ImageMarginGradientMiddle => P.Flyout;
            public override Color ImageMarginGradientEnd => P.Flyout;
            public override Color MenuBorder => P.StrokeStrong;
            public override Color MenuItemBorder => P.HoverFill;
            public override Color MenuItemSelected => P.HoverFill;
            public override Color MenuItemSelectedGradientBegin => P.HoverFill;
            public override Color MenuItemSelectedGradientEnd => P.HoverFill;
            public override Color MenuItemPressedGradientBegin => P.PressedFill;
            public override Color MenuItemPressedGradientMiddle => P.PressedFill;
            public override Color MenuItemPressedGradientEnd => P.PressedFill;
            public override Color MenuStripGradientBegin => P.Window;
            public override Color MenuStripGradientEnd => P.Window;
            public override Color ToolStripGradientBegin => P.Layer;
            public override Color ToolStripGradientMiddle => P.Layer;
            public override Color ToolStripGradientEnd => P.Layer;
            public override Color ToolStripBorder => P.Layer;
            public override Color StatusStripGradientBegin => P.Window;
            public override Color StatusStripGradientEnd => P.Window;
            public override Color SeparatorDark => P.Stroke;
            public override Color SeparatorLight => P.Stroke;
            public override Color ButtonSelectedHighlight => P.HoverFill;
            public override Color ButtonSelectedGradientBegin => P.HoverFill;
            public override Color ButtonSelectedGradientMiddle => P.HoverFill;
            public override Color ButtonSelectedGradientEnd => P.HoverFill;
            public override Color ButtonSelectedBorder => P.HoverFill;
            public override Color ButtonPressedGradientBegin => P.PressedFill;
            public override Color ButtonPressedGradientMiddle => P.PressedFill;
            public override Color ButtonPressedGradientEnd => P.PressedFill;
            public override Color ButtonPressedBorder => P.PressedFill;
            public override Color ButtonCheckedGradientBegin => P.SelectedFill;
            public override Color ButtonCheckedGradientMiddle => P.SelectedFill;
            public override Color ButtonCheckedGradientEnd => P.SelectedFill;
            public override Color CheckBackground => P.SelectedFill;
            public override Color CheckSelectedBackground => P.HoverFill;
            public override Color CheckPressedBackground => P.PressedFill;
            public override Color OverflowButtonGradientBegin => P.Layer;
            public override Color OverflowButtonGradientMiddle => P.Layer;
            public override Color OverflowButtonGradientEnd => P.Layer;
            public override Color GripDark => P.Stroke;
            public override Color GripLight => P.Stroke;
        }
    }
}

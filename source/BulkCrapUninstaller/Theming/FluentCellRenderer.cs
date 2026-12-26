/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Drawing;
using System.Windows.Forms;
using BrightIdeasSoftware;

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

            if (IsCheckColumn)
            {
                var editable = ListView.Enabled && ListItem.Enabled;
                FluentCheckGlyph.Draw(g, ListView, GetCheckCellBox(r), Column.GetCheckState(RowObject), editable, IsCheckboxHot);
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
            TextRenderer.DrawText(g, text, FluentFonts.Small, bounds, IsItemSelected ? P.TextPrimary : ListItem?.ForeColor == P.TextTertiary ? P.TextTertiary : P.TextSecondary, flags | GridText);
        }

        /// <summary>
        ///     Lists are drawn through a buffer that starts at the cell. Plain GDI text ignores that offset and
        ///     ends up outside the buffer.
        /// </summary>
        protected const TextFormatFlags GridText = TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;

        /// <summary>The Fluent check box in the spot and size OLV reserves for its own, so clicks still land.</summary>
        protected override int DrawCheckBox(Graphics g, Rectangle r)
        {
            var size = CalculateCheckBoxSize(g);
            var box = new Rectangle(r.X, AlignVertically(r, size.Height), size.Width, size.Height);
            box.Inflate(1, 1);
            FluentCheckGlyph.Draw(g, ListView, box, ListItem.CheckState, ListView.Enabled && ListItem.Enabled, IsCheckboxHot);
            return size.Width;
        }

        private bool IsCheckColumn => !IsPrimaryColumn && Column is { CheckBoxes: true };

        private Rectangle GetCheckCellBox(Rectangle cell)
        {
            var size = Px(ListView, 16);
            return new Rectangle(cell.X + (cell.Width - size) / 2, cell.Y + (cell.Height - size) / 2, size, size);
        }

        protected override void HandleHitTest(Graphics g, OlvListViewHitTestInfo hti, int x, int y)
        {
            if (!IsCheckColumn)
            {
                base.HandleHitTest(g, hti, x, y);
                return;
            }

            var box = GetCheckCellBox(Bounds);
            box.Inflate(Px(ListView, 4), Px(ListView, 4));
            hti.HitTestLocation = box.Contains(x, y) ? HitTestLocation.CheckBox : HitTestLocation.InCell;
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
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | GridText);
            return pill.Right + Px(owner, 6);
        }
    }
}

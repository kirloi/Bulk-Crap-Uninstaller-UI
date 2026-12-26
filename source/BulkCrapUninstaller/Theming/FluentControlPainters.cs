/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Fluent drawing for the standard WinForms controls BCU's windows are made of. Each painter runs in the
    ///     control's own Paint event, after WinForms drew it, so BCU's windows keep their controls, their sizes
    ///     and their code. In the Classic look every painter steps aside.
    /// </summary>
    internal static class FluentControlPainters
    {
        private static readonly ConditionalWeakTable<Control, object> Attached = new();

        private static FluentPalette P => ThemeManager.Palette;

        private static int Px(Control c, int designPixels) => (int)Math.Round(designPixels * c.DeviceDpi / 96f);

        public static void Attach(Control control)
        {
            PaintEventHandler painter = control switch
            {
                CheckBox { Appearance: Appearance.Normal } or RadioButton { Appearance: Appearance.Normal } => PaintToggle,
                ButtonBase => PaintButton,
                GroupBox => PaintGroupBox,
                Label and not LinkLabel => PaintDisabledLabel,
                PictureBox => PaintPicture,
                UpDownBase => PaintUpDown,
                _ => null
            };
            if (painter == null || Attached.TryGetValue(control, out _)) return;

            Attached.Add(control, null);
            control.Paint += (sender, args) =>
            {
                if (ThemeManager.IsFluent) painter(sender, args);
            };

            if (control is UpDownBase && control.Controls.Count > 0)
            {
                var arrows = control.Controls[0];
                arrows.Paint += (sender, args) =>
                {
                    if (ThemeManager.IsFluent) PaintUpDownArrows((Control)sender, args.Graphics);
                };
            }
        }

        /// <summary>The colour that shows behind a control with rounded corners.</summary>
        public static Color BackdropOf(Control control)
        {
            for (var parent = control.Parent; parent != null; parent = parent.Parent)
            {
                if (parent.BackColor.A == 255) return parent.BackColor;
            }
            return P.Layer;
        }

        private static bool IsHot(Control c) =>
            c.Enabled && c.IsHandleCreated && c.ClientRectangle.Contains(c.PointToClient(Cursor.Position)) && FluentNative.IsUnderCursor(c);

        private static bool ShowsFocus(Control c) => c.Focused && FluentNative.ShowsFocusCues(c);

        #region Buttons

        private static void PaintButton(object sender, PaintEventArgs e)
        {
            var button = (ButtonBase)sender;
            var g = e.Graphics;
            var accent = button.BackColor == P.Accent;
            var hot = IsHot(button);
            var pressed = hot && button.Capture && Control.MouseButtons == MouseButtons.Left;
            var isChecked = button is CheckBox { Checked: true } or RadioButton { Checked: true };

            using (var backdrop = new SolidBrush(BackdropOf(button)))
                g.FillRectangle(backdrop, button.ClientRectangle);

            Color fill, border, text;
            if (!button.Enabled)
            {
                fill = P.Control;
                border = P.StrokeSubtle;
                text = P.TextDisabled;
            }
            else if (accent)
            {
                fill = border = hot ? P.AccentHover : P.Accent;
                text = P.OnAccent;
            }
            else
            {
                fill = pressed ? P.ControlPressed : hot ? P.ControlHover : isChecked ? P.SelectedFill : P.Control;
                border = P.StrokeStrong;
                text = P.TextPrimary;
            }

            var bounds = new Rectangle(0, 0, button.Width - 1, button.Height - 1);
            DrawBox(g, bounds, Px(button, 5), fill, border);
            if (ShowsFocus(button))
                DrawFocus(g, Rectangle.Inflate(bounds, -2, -2), Px(button, 4));

            DrawImageAndText(g, button, text);
        }

        private static void DrawImageAndText(Graphics g, ButtonBase button, Color color)
        {
            var area = Rectangle.Inflate(button.ClientRectangle, -Px(button, 6), -Px(button, 2));
            var image = button.Image;
            var text = button.Text ?? string.Empty;
            var gap = image != null && text.Length > 0 ? Px(button, 6) : 0;
            var imageSize = image?.Size ?? Size.Empty;

            if (image != null && button.TextImageRelation is TextImageRelation.ImageAboveText or TextImageRelation.TextAboveImage)
            {
                var textHeight = text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, button.Font, area.Size, TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix).Height;
                var top = area.Y + Math.Max(0, (area.Height - imageSize.Height - gap - textHeight) / 2);
                DrawImage(g, image, new Rectangle(area.X + (area.Width - imageSize.Width) / 2, top, imageSize.Width, imageSize.Height), button.Enabled);
                TextRenderer.DrawText(g, text, button.Font, new Rectangle(area.X, top + imageSize.Height + gap, area.Width, textHeight), color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix);
                return;
            }

            var room = new Size(Math.Max(1, area.Width - imageSize.Width - gap), area.Height);
            var textSize = text.Length == 0 ? Size.Empty : TextRenderer.MeasureText(g, text, button.Font, room, TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix | TextFormatFlags.NoPadding);
            textSize.Width = Math.Min(textSize.Width, room.Width);
            var content = imageSize.Width + gap + textSize.Width;
            var x = button.TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft
                ? area.X
                : area.X + Math.Max(0, (area.Width - content) / 2);

            if (image != null)
            {
                DrawImage(g, image, new Rectangle(x, area.Y + (area.Height - imageSize.Height) / 2, imageSize.Width, imageSize.Height), button.Enabled);
                x += imageSize.Width + gap;
            }

            if (text.Length == 0) return;
            var textBounds = new Rectangle(x, area.Y + Math.Max(0, (area.Height - textSize.Height) / 2), Math.Max(textSize.Width, 1) + 1, Math.Min(area.Height, textSize.Height));
            TextRenderer.DrawText(g, text, button.Font, textBounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix | TextFormatFlags.NoPadding);
        }

        #endregion

        #region Check boxes and radio buttons

        private static void PaintToggle(object sender, PaintEventArgs e)
        {
            var toggle = (ButtonBase)sender;
            var check = toggle as CheckBox;
            var radio = toggle as RadioButton;
            var align = check?.CheckAlign ?? radio.CheckAlign;
            // BCU only puts the box on the left; leave anything else as WinForms drew it
            if (align is not (ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft)) return;

            var g = e.Graphics;
            var back = toggle.BackColor.A == 255 ? toggle.BackColor : BackdropOf(toggle);
            using (var brush = new SolidBrush(back))
                g.FillRectangle(brush, toggle.ClientRectangle);

            // WinForms sized the control for a 13 pixel box; 15 with a tighter gap fits the same width
            var area = Rectangle.FromLTRB(toggle.Padding.Left, toggle.Padding.Top, toggle.Width - toggle.Padding.Right, toggle.Height - toggle.Padding.Bottom);
            var size = Px(toggle, 15);
            var y = align switch
            {
                ContentAlignment.TopLeft => area.Y + 1,
                ContentAlignment.BottomLeft => area.Bottom - size - 1,
                _ => area.Y + (area.Height - size) / 2
            };
            var box = new Rectangle(area.X, y, size, size);
            var hot = IsHot(toggle);

            if (check != null)
                FluentCheckGlyph.Draw(g, toggle, box, check.CheckState, toggle.Enabled, hot);
            else
                DrawRadio(g, box, radio.Checked, toggle.Enabled, hot);

            var textBounds = Rectangle.FromLTRB(box.Right + Px(toggle, 4), area.Y, toggle.Width, area.Bottom);
            TextRenderer.DrawText(g, toggle.Text, toggle.Font, textBounds, toggle.Enabled ? toggle.ForeColor : P.TextDisabled,
                TextFormatFlags.HidePrefix | TextFormatFlags.NoPadding | VerticalFlag(toggle.TextAlign));

            if (ShowsFocus(toggle))
                DrawFocus(g, new Rectangle(textBounds.X - 2, textBounds.Y, textBounds.Width - 1 + 2, textBounds.Height - 1), Px(toggle, 3));
        }

        private static TextFormatFlags VerticalFlag(ContentAlignment align) => align switch
        {
            ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => TextFormatFlags.Top,
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
            _ => TextFormatFlags.VerticalCenter
        };

        private static void DrawRadio(Graphics g, Rectangle box, bool on, bool enabled, bool hot)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var circle = new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1);
            var filled = on && enabled;
            using (var fill = new SolidBrush(filled ? hot ? P.AccentHover : P.Accent : hot ? P.HoverFill : P.InputBack))
                g.FillEllipse(fill, circle);
            if (!filled)
            {
                using var pen = new Pen(enabled ? P.TextTertiary : P.TextDisabled);
                g.DrawEllipse(pen, circle);
            }
            if (on)
            {
                var inset = box.Width * 0.3f;
                using var dot = new SolidBrush(enabled ? P.OnAccent : P.TextDisabled);
                g.FillEllipse(dot, circle.X + inset, circle.Y + inset, circle.Width - inset * 2, circle.Height - inset * 2);
            }
            g.SmoothingMode = old;
        }

        #endregion

        #region Group boxes, labels, pictures

        /// <summary>A group is a card with its title inside, as in Windows 11 settings.</summary>
        private static void PaintGroupBox(object sender, PaintEventArgs e)
        {
            var group = (GroupBox)sender;
            var g = e.Graphics;
            using (var backdrop = new SolidBrush(BackdropOf(group)))
                g.FillRectangle(backdrop, group.ClientRectangle);

            DrawBox(g, new Rectangle(0, 0, group.Width - 1, group.Height - 1), Px(group, 7), P.Card, P.Stroke);
            if (string.IsNullOrEmpty(group.Text)) return;

            var title = new Rectangle(Px(group, 9), Px(group, 2), group.Width - Px(group, 18), group.DisplayRectangle.Top);
            TextRenderer.DrawText(g, group.Text, FluentFonts.CaptionStrong, title, group.Enabled ? P.TextPrimary : P.TextDisabled,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix | TextFormatFlags.NoPadding);
        }

        /// <summary>WinForms draws disabled text in a dark grey nobody can read on a dark window.</summary>
        private static void PaintDisabledLabel(object sender, PaintEventArgs e)
        {
            var label = (Label)sender;
            if (label.Enabled || label.Image != null || string.IsNullOrEmpty(label.Text)) return;

            using (var back = new SolidBrush(label.BackColor.A == 255 ? label.BackColor : BackdropOf(label)))
                e.Graphics.FillRectangle(back, label.ClientRectangle);
            var bounds = Rectangle.FromLTRB(label.Padding.Left, label.Padding.Top, label.Width - label.Padding.Right, label.Height - label.Padding.Bottom);
            TextRenderer.DrawText(e.Graphics, label.Text, label.Font, bounds, P.TextDisabled,
                TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix | VerticalFlag(label.TextAlign));
        }

        /// <summary>BCU's black line drawings vanish on a dark window; show them in the text colour.</summary>
        private static void PaintPicture(object sender, PaintEventArgs e)
        {
            var box = (PictureBox)sender;
            if (!P.IsDark || box.Image == null || !FluentImages.IsDarkDrawing(box.Image)) return;

            var image = box.Image;
            var area = Rectangle.FromLTRB(box.Padding.Left, box.Padding.Top, box.ClientSize.Width - box.Padding.Right, box.ClientSize.Height - box.Padding.Bottom);
            var target = new Rectangle(area.Location, image.Size);
            switch (box.SizeMode)
            {
                case PictureBoxSizeMode.StretchImage:
                    target = area;
                    break;
                case PictureBoxSizeMode.CenterImage:
                    target.Offset((area.Width - image.Width) / 2, (area.Height - image.Height) / 2);
                    break;
                case PictureBoxSizeMode.Zoom:
                    var ratio = Math.Min(area.Width / (float)image.Width, area.Height / (float)image.Height);
                    target.Size = new Size((int)(image.Width * ratio), (int)(image.Height * ratio));
                    target.Offset((area.Width - target.Width) / 2, (area.Height - target.Height) / 2);
                    break;
            }

            using (var back = new SolidBrush(box.BackColor.A == 255 ? box.BackColor : BackdropOf(box)))
                e.Graphics.FillRectangle(back, box.ClientRectangle);
            FluentImages.DrawLight(e.Graphics, image, target);
        }

        #endregion

        #region Number boxes

        private static void PaintUpDown(object sender, PaintEventArgs e)
        {
            var box = (UpDownBase)sender;
            using var pen = new Pen(P.StrokeStrong);
            e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1);
        }

        private static void PaintUpDownArrows(Control arrows, Graphics g)
        {
            using (var back = new SolidBrush(P.InputBack))
                g.FillRectangle(back, arrows.ClientRectangle);

            var half = arrows.Height / 2;
            var upper = new Rectangle(0, 0, arrows.Width, half);
            var lower = new Rectangle(0, half, arrows.Width, arrows.Height - half);
            if (IsHot(arrows))
            {
                var mouse = arrows.PointToClient(Cursor.Position);
                FluentToolStripRenderer.FillRounded(g, upper.Contains(mouse) ? upper : lower, P.HoverFill, 2);
            }

            var color = arrows.Enabled ? P.TextSecondary : P.TextDisabled;
            FluentIcons.Draw(g, FluentIcons.ChevronUp, upper, color, 8);
            FluentIcons.Draw(g, FluentIcons.ChevronDown, lower, color, 8);
        }

        #endregion

        #region Shared drawing

        internal static void DrawBox(Graphics g, Rectangle bounds, int radius, Color fill, Color border)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = FluentToolStripRenderer.RoundedRect(bounds, radius))
            {
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, path);
                using var pen = new Pen(border);
                g.DrawPath(pen, path);
            }
            g.SmoothingMode = old;
        }

        private static void DrawFocus(Graphics g, Rectangle bounds, int radius)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = FluentToolStripRenderer.RoundedRect(bounds, radius))
            using (var pen = new Pen(P.TextPrimary))
                g.DrawPath(pen, path);
            g.SmoothingMode = old;
        }

        internal static void DrawImage(Graphics g, Image image, Rectangle bounds, bool enabled)
        {
            if (!enabled)
                FluentImages.DrawFaded(g, image, bounds, P.IsDark && FluentImages.IsDarkDrawing(image));
            else if (P.IsDark && FluentImages.IsDarkDrawing(image))
                FluentImages.DrawLight(g, image, bounds);
            else
                g.DrawImage(image, bounds);
        }

        #endregion
    }

    /// <summary>
    ///     Finds BCU's black icons and draws them light, so they show on dark menus and windows.
    /// </summary>
    internal static class FluentImages
    {
        private static readonly ConditionalWeakTable<Image, object> DarkDrawings = new();

        public static bool IsDarkDrawing(Image image)
        {
            if (image == null) return false;
            if (DarkDrawings.TryGetValue(image, out var known)) return (bool)known;

            var result = Measure(image);
            DarkDrawings.AddOrUpdate(image, result);
            return result;
        }

        private static bool Measure(Image image)
        {
            try
            {
                // A small copy is enough to tell a black drawing from a colour icon
                using var sample = new Bitmap(image, Math.Min(24, image.Width), Math.Min(24, image.Height));
                int visible = 0, dark = 0;
                for (var y = 0; y < sample.Height; y++)
                {
                    for (var x = 0; x < sample.Width; x++)
                    {
                        var c = sample.GetPixel(x, y);
                        if (c.A < 96) continue;
                        visible++;
                        var max = Math.Max(c.R, Math.Max(c.G, c.B));
                        var min = Math.Min(c.R, Math.Min(c.G, c.B));
                        if (max < 110 && max - min < 30) dark++;
                    }
                }
                // A picture with no transparent pixels is a photo or a filled icon, not a line drawing
                return visible > 0 && visible < sample.Width * sample.Height && dark >= visible * 0.9;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ExternalException)
            {
                Console.WriteLine(ex);
                return false;
            }
        }

        public static void DrawLight(Graphics g, Image image, Rectangle bounds) => Draw(g, image, bounds, true, 0.9f);

        public static void DrawFaded(Graphics g, Image image, Rectangle bounds, bool light) => Draw(g, image, bounds, light, 0.35f);

        private static void Draw(Graphics g, Image image, Rectangle bounds, bool light, float opacity)
        {
            var scale = light ? -1f : 1f;
            var shift = light ? 1f : 0f;
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix(new[]
            {
                new[] { scale, 0, 0, 0, 0 },
                new[] { 0, scale, 0, 0, 0 },
                new[] { 0, 0, scale, 0, 0 },
                new[] { 0, 0, 0, opacity, 0 },
                new[] { shift, shift, shift, 0, 1 }
            }));
            g.DrawImage(image, bounds, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        }
    }
}

/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    internal enum FluentButtonStyle
    {
        /// <summary>No fill until hovered, like the command bar.</summary>
        Subtle,
        /// <summary>Control fill with a hairline border.</summary>
        Standard,
        /// <summary>Accent fill, for the one main action of a view.</summary>
        Accent,
        /// <summary>Round toggle with a check when on, for filters.</summary>
        Chip,
        /// <summary>A check box: a square that fills with the accent when on, then the text.</summary>
        CheckBox
    }

    /// <summary>
    ///     A button drawn in the Fluent style: icon glyph, text, rounded corners, hover and press states.
    ///     WinForms' own buttons can't round their corners or show a glyph next to the text.
    /// </summary>
    internal class FluentButton : Control, IFluentSkin, IButtonControl
    {
        private bool _hover;
        private bool _pressed;
        private bool _checked;
        private string _glyph;
        private FluentButtonStyle _style;

        public FluentButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable |
                     ControlStyles.StandardClick, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            Font = FluentFonts.Small;
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            Margin = new Padding(0, 0, 4, 0);
        }

        [DefaultValue(null)]
        public string Glyph
        {
            get => _glyph;
            set { _glyph = value; OnContentChanged(); }
        }

        [DefaultValue(FluentButtonStyle.Subtle)]
        public FluentButtonStyle ButtonStyle
        {
            get => _style;
            set { _style = value; OnContentChanged(); }
        }

        /// <summary>Content starts at the left edge, for link lists.</summary>
        [DefaultValue(false)]
        public bool AlignLeft { get; set; }

        /// <summary>Show only the glyph; the text becomes the tooltip and the accessible name.</summary>
        [DefaultValue(false)]
        public bool IconOnly { get; set; }

        [DefaultValue(false)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                AccessibleRole = _style is FluentButtonStyle.Chip or FluentButtonStyle.CheckBox ? AccessibleRole.CheckButton : AccessibleRole.PushButton;
                Invalidate();
            }
        }

        /// <summary>For the check box style: neither on nor off, such as a setting still set to Ask.</summary>
        [DefaultValue(false)]
        public bool Indeterminate
        {
            get => _indeterminate;
            set { _indeterminate = value; Invalidate(); }
        }

        private bool _indeterminate;

        /// <summary>Glyph size in design pixels.</summary>
        [DefaultValue(16f)]
        public float GlyphSize { get; set; } = 16f;

        /// <summary>Height in design pixels; the width follows the content unless the button is docked.</summary>
        [DefaultValue(36)]
        public int DesignHeight { get; set; } = 36;

        public DialogResult DialogResult { get; set; }

        public void NotifyDefault(bool value)
        {
        }

        public void PerformClick()
        {
            if (Enabled) OnClick(EventArgs.Empty);
        }

        public event EventHandler CheckedChanged;

        protected override void OnClick(EventArgs e)
        {
            if (_style == FluentButtonStyle.CheckBox)
            {
                Checked = _indeterminate || !Checked;
                _indeterminate = false;
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
            base.OnClick(e);
        }

        public void ApplySkin(FluentPalette palette) => Invalidate();

        protected int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        private void OnContentChanged()
        {
            AccessibleName = Text;
            if (AutoSize) Size = GetPreferredSize(Size.Empty);
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            OnContentChanged();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var height = Px(_style == FluentButtonStyle.Chip ? 32 : DesignHeight);
            var pad = Px(_style == FluentButtonStyle.Accent ? 16 : 12);
            var width = pad * 2;
            var hasGlyph = !string.IsNullOrEmpty(_glyph) || (_style == FluentButtonStyle.Chip && _checked);

            if (IconOnly)
                return new Size(Math.Max(height, Px(36)), height);

            if (_style == FluentButtonStyle.CheckBox)
                return new Size(Px(18) + Px(8) + TextRenderer.MeasureText(Text ?? string.Empty, Font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + Px(4), height);

            if (hasGlyph) width += Px((int)GlyphSize) + Px(8);
            if (!string.IsNullOrEmpty(Text))
                width += TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            else if (hasGlyph)
                width -= Px(8);

            return new Size(width, height);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Space or Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                PerformClick();
                e.Handled = true;
            }
            base.OnKeyUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_style == FluentButtonStyle.CheckBox)
            {
                PaintCheckBox(g, p);
                return;
            }

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            var radius = _style == FluentButtonStyle.Chip ? bounds.Height / 2f : Px(6);

            Color fill, border = Color.Empty, fore;
            switch (_style)
            {
                case FluentButtonStyle.Accent:
                    fill = !Enabled ? p.Control : _pressed || _hover ? p.AccentHover : p.Accent;
                    fore = Enabled ? p.OnAccent : p.TextDisabled;
                    break;
                case FluentButtonStyle.Standard:
                    fill = _pressed ? p.ControlPressed : _hover && Enabled ? p.ControlHover : _checked ? p.SelectedFill : p.Control;
                    border = _checked ? p.StrokeStrong : p.Stroke;
                    fore = Enabled ? p.TextPrimary : p.TextDisabled;
                    break;
                case FluentButtonStyle.Chip:
                    fill = _pressed ? p.PressedFill : _hover && Enabled ? p.HoverFill : _checked ? p.SelectedFill : Color.Empty;
                    border = _checked ? p.StrokeStrong : p.Stroke;
                    fore = Enabled ? p.TextPrimary : p.TextDisabled;
                    break;
                default:
                    fill = _pressed ? p.PressedFill : _hover && Enabled ? p.HoverFill : _checked ? p.SelectedFill : Color.Empty;
                    fore = Enabled ? p.TextPrimary : p.TextDisabled;
                    break;
            }

            using (var path = FluentToolStripRenderer.RoundedRect(bounds, radius))
            {
                if (!fill.IsEmpty)
                {
                    using var brush = new SolidBrush(fill);
                    g.FillPath(brush, path);
                }
                if (!border.IsEmpty)
                {
                    using var pen = new Pen(border);
                    g.DrawPath(pen, path);
                }
            }

            var glyph = _style == FluentButtonStyle.Chip && _checked ? FluentIcons.CheckMark : _glyph;
            var glyphColor = _style == FluentButtonStyle.Chip && _checked ? p.Accent : fore;
            var glyphPx = _style == FluentButtonStyle.Chip ? 12f : GlyphSize;

            if (IconOnly)
            {
                if (!string.IsNullOrEmpty(glyph))
                    FluentIcons.Draw(g, glyph, ClientRectangle, fore, glyphPx);
            }
            else
            {
                var content = GetPreferredSize(Size.Empty).Width - Px(_style == FluentButtonStyle.Accent ? 16 : 12) * 2;
                var x = AlignLeft ? Px(12) : Math.Max(Px(8), (Width - content) / 2);
                if (!string.IsNullOrEmpty(glyph))
                {
                    var glyphBox = new Rectangle(x, 0, Px((int)glyphPx), Height);
                    FluentIcons.Draw(g, glyph, glyphBox, glyphColor, glyphPx);
                    x += glyphBox.Width + Px(8);
                }

                if (!string.IsNullOrEmpty(Text))
                {
                    var textBounds = new Rectangle(x, 0, Width - x - Px(4), Height);
                    TextRenderer.DrawText(g, Text, Font, textBounds, fore,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            if (Focused && ShowFocusCues)
            {
                var focus = Rectangle.Inflate(bounds, -2, -2);
                using var path = FluentToolStripRenderer.RoundedRect(focus, Math.Max(2, radius - 2));
                using var pen = new Pen(p.TextPrimary, 1.5f);
                g.DrawPath(pen, path);
            }
        }

        private void PaintCheckBox(Graphics g, FluentPalette p)
        {
            var size = Px(18);
            var box = new Rectangle(0, (Height - size) / 2, size, size);
            var state = _indeterminate ? CheckState.Indeterminate : _checked ? CheckState.Checked : CheckState.Unchecked;
            FluentCheckGlyph.Draw(g, this, box, state, Enabled, _hover);

            var textBounds = new Rectangle(box.Right + Px(8), 0, Math.Max(0, Width - box.Right - Px(8)), Height);
            TextRenderer.DrawText(g, Text, Font, textBounds, Enabled ? p.TextPrimary : p.TextDisabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (Focused && ShowFocusCues)
            {
                using var path = FluentToolStripRenderer.RoundedRect(Rectangle.Inflate(box, 2, 2), Px(5));
                using var pen = new Pen(p.TextPrimary, 1.5f);
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>
    ///     A rounded surface for cards, the selection bar and the details pane.
    /// </summary>
    internal class FluentCard : Panel, IFluentSkinHost
    {
        public FluentCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
        }

        /// <summary>Picks the fill from the palette, so the card follows light and dark.</summary>
        public Func<FluentPalette, Color> FillGetter { get; set; } = p => p.Card;

        /// <summary>Colour behind the rounded corners.</summary>
        public Func<FluentPalette, Color> OuterGetter { get; set; } = p => p.Layer;

        public int DesignRadius { get; set; } = 8;

        public bool DrawBorder { get; set; } = true;

        public void ApplyHostColors(FluentPalette palette)
        {
            BackColor = FillGetter(palette);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            using (var outer = new SolidBrush(OuterGetter(p)))
                g.FillRectangle(outer, ClientRectangle);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var radius = DesignRadius * DeviceDpi / 96f;
            using var path = FluentToolStripRenderer.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), radius);
            using (var fill = new SolidBrush(FillGetter(p)))
                g.FillPath(fill, path);
            if (DrawBorder)
            {
                using var pen = new Pen(p.Stroke);
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>
    ///     A label whose colour is a palette role, so it follows light and dark.
    /// </summary>
    internal class FluentLabel : Label, IFluentSkin
    {
        public FluentLabel()
        {
            BackColor = Color.Transparent;
            AutoEllipsis = true;
            UseMnemonic = false;
            Font = FluentFonts.Body;
            ForeColor = ThemeManager.Palette.TextPrimary;
        }

        public Func<FluentPalette, Color> ForeGetter { get; set; } = p => p.TextPrimary;

        public void ApplySkin(FluentPalette palette)
        {
            ForeColor = ForeGetter(palette);
        }
    }

    /// <summary>
    ///     The Windows 11 check box square, shared by Fluent check boxes and the list rows.
    /// </summary>
    internal static class FluentCheckGlyph
    {
        public static void Draw(Graphics g, Control owner, Rectangle box, CheckState state, bool enabled, bool hover)
        {
            var p = ThemeManager.Palette;
            var radius = 4 * owner.DeviceDpi / 96f;
            var on = state != CheckState.Unchecked && enabled;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = FluentToolStripRenderer.RoundedRect(new RectangleF(box.X, box.Y, box.Width - 1, box.Height - 1), radius))
            {
                using var fill = new SolidBrush(on ? (hover ? p.AccentHover : p.Accent) : hover && enabled ? p.HoverFill : p.InputBack);
                g.FillPath(fill, path);
                if (!on)
                {
                    using var pen = new Pen(enabled ? p.StrokeStrong : p.TextDisabled);
                    g.DrawPath(pen, path);
                }
            }
            g.SmoothingMode = oldMode;

            var mark = enabled ? p.OnAccent : p.TextDisabled;
            if (state == CheckState.Checked)
                FluentIcons.Draw(g, FluentIcons.CheckMark, box, mark, 12);
            else if (state == CheckState.Indeterminate)
            {
                var dash = new Rectangle(box.X + box.Width / 4, box.Y + box.Height / 2 - 1, box.Width / 2, 2);
                using var brush = new SolidBrush(enabled ? mark : p.TextDisabled);
                g.FillRectangle(brush, dash);
            }
        }
    }

    /// <summary>
    ///     The numbered steps of a wizard, with the current one in the accent colour and the finished ones ticked.
    /// </summary>
    internal sealed class FluentStepBar : Control, IFluentSkin
    {
        private readonly string[] _steps;
        private int _current;

        public FluentStepBar(string[] steps)
        {
            _steps = steps;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            TabStop = false;
            AccessibleRole = AccessibleRole.ProgressBar;
        }

        public int Current
        {
            get => _current;
            set
            {
                _current = value;
                AccessibleName = value >= 0 && value < _steps.Length
                    ? string.Format(System.Globalization.CultureInfo.CurrentCulture, "Step {0} of {1}: {2}", value + 1, _steps.Length, _steps[value])
                    : null;
                Invalidate();
            }
        }

        public void ApplySkin(FluentPalette palette)
        {
            BackColor = palette.Window;
            Invalidate();
        }

        private int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var bottom = new Pen(p.StrokeSubtle))
                g.DrawLine(bottom, 0, Height - 1, Width, Height - 1);

            var count = _steps.Length;
            if (count == 0) return;

            var left = Px(20);
            var slot = (Width - left * 2) / count;
            var circle = Px(24);
            // When the names don't all fit, the current step alone keeps its name and the others are circles
            var widest = _steps.Max(step => TextRenderer.MeasureText(step, FluentFonts.BodyStrong).Width);
            var showAll = circle + Px(16) + widest <= slot;
            var named = circle + Px(16) + TextRenderer.MeasureText(_steps[Math.Clamp(_current, 0, count - 1)], FluentFonts.BodyStrong).Width;
            var bare = count > 1 ? (Width - left * 2 - named) / (count - 1) : 0;
            var y = (Height - circle) / 2;

            for (var i = 0; i < count; i++)
            {
                var x = showAll ? left + i * slot : left + i * bare + (i > _current ? named - bare : 0);
                var room = showAll ? slot : i == _current ? named : bare;
                var name = showAll || i == _current ? _steps[i] : string.Empty;
                var dot = new Rectangle(x, y, circle, circle);
                var done = i < _current;
                var current = i == _current;

                if (i + 1 < count)
                {
                    using var line = new Pen(done ? p.Accent : p.Stroke, Px(2));
                    var lineStart = x + circle + Px(8) + (name.Length == 0 ? 0 : TextRenderer.MeasureText(name, current ? FluentFonts.BodyStrong : FluentFonts.Small).Width) + Px(4);
                    var lineEnd = x + room - Px(8);
                    if (lineEnd > lineStart)
                        g.DrawLine(line, lineStart, Height / 2, lineEnd, Height / 2);
                }

                if (done || current)
                {
                    using var fill = new SolidBrush(p.Accent);
                    g.FillEllipse(fill, dot);
                }
                else
                {
                    using var pen = new Pen(p.StrokeStrong, 1.5f);
                    g.DrawEllipse(pen, Rectangle.Inflate(dot, -1, -1));
                }

                if (done)
                    FluentIcons.Draw(g, FluentIcons.CheckMark, dot, p.OnAccent, 12);
                else
                    TextRenderer.DrawText(g, (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture), FluentFonts.CaptionStrong, dot,
                        current ? p.OnAccent : p.TextSecondary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                var textBounds = new Rectangle(dot.Right + Px(8), 0, Math.Max(0, room - circle - Px(8)), Height);
                TextRenderer.DrawText(g, name, current ? FluentFonts.BodyStrong : FluentFonts.Small, textBounds,
                    current ? p.TextPrimary : done ? p.TextSecondary : p.TextTertiary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>
    ///     A thin vertical line between groups of command bar buttons.
    /// </summary>
    internal sealed class FluentSeparator : Control, IFluentSkin
    {
        public FluentSeparator()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = false;
            Margin = new Padding(0);
        }

        public void ApplySkin(FluentPalette palette) => Invalidate();

        protected override void OnPaint(PaintEventArgs e)
        {
            var scale = DeviceDpi / 96f;
            var lineHeight = (int)(20 * scale);
            var x = Width / 2;
            using var pen = new Pen(ThemeManager.Palette.Stroke);
            e.Graphics.DrawLine(pen, x, (Height - lineHeight) / 2, x, (Height + lineHeight) / 2);
        }
    }

    /// <summary>
    ///     The search box of the top bar: a text field with a search glyph, a placeholder and the Ctrl F hint.
    /// </summary>
    internal sealed class FluentSearchBox : Control, IFluentSkin
    {
        private readonly TextBox _textBox;

        public FluentSearchBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            _textBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = FluentFonts.Small,
                PlaceholderText = "Search apps, publishers or folders",
                AccessibleName = "Search apps"
            };
            ThemeManager.MarkOwned(_textBox);
            _textBox.TextChanged += (s, e) => OnTextChanged(e);
            _textBox.GotFocus += (s, e) => Invalidate();
            _textBox.LostFocus += (s, e) => Invalidate();
            _textBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    _textBox.Clear();
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode is Keys.Down or Keys.Enter)
                {
                    SubmitRequested?.Invoke(this, EventArgs.Empty);
                    e.SuppressKeyPress = true;
                }
            };
            Controls.Add(_textBox);
            Cursor = Cursors.IBeam;
        }

        /// <summary>Enter or the down arrow: move to the results.</summary>
        public event EventHandler SubmitRequested;

        public override string Text
        {
            get => _textBox?.Text ?? string.Empty;
            set { if (_textBox != null) _textBox.Text = value; }
        }

        /// <summary>Change the text without raising TextChanged, to mirror a search started elsewhere.</summary>
        public void SetTextSilently(string text, EventHandler handler)
        {
            TextChanged -= handler;
            _textBox.Text = text ?? string.Empty;
            TextChanged += handler;
        }

        public void FocusBox()
        {
            _textBox.Focus();
            _textBox.SelectAll();
        }

        private int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        public void ApplySkin(FluentPalette palette)
        {
            _textBox.BackColor = palette.InputBack;
            _textBox.ForeColor = palette.TextPrimary;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _textBox.Focus();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var left = Px(36);
            var right = Px(56);
            var height = _textBox.PreferredHeight;
            _textBox.Bounds = new Rectangle(left, (Height - height) / 2, Math.Max(0, Width - left - right), height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var outer = new SolidBrush(Parent?.BackColor ?? p.Window))
                g.FillRectangle(outer, ClientRectangle);

            var box = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = FluentToolStripRenderer.RoundedRect(box, Px(6)))
            {
                using var fill = new SolidBrush(p.InputBack);
                g.FillPath(fill, path);
                using var pen = new Pen(p.Stroke);
                g.DrawPath(pen, path);
            }

            // Windows 11 marks the focused field with an accent underline, a hairline otherwise
            var focused = _textBox.Focused;
            using (var underline = new SolidBrush(focused ? p.Accent : p.InputBottom))
                g.FillRectangle(underline, Px(4), Height - (focused ? 2 : 1), Width - Px(8), focused ? 2 : 1);

            FluentIcons.Draw(g, FluentIcons.Search, new Rectangle(Px(10), 0, Px(16), Height), p.TextTertiary, 14);

            var hint = "Ctrl F";
            var hintSize = TextRenderer.MeasureText(g, hint, FluentFonts.Caption, Size.Empty, TextFormatFlags.NoPadding);
            var hintBox = new Rectangle(Width - Px(10) - hintSize.Width - Px(10), (Height - Px(20)) / 2, hintSize.Width + Px(10), Px(20));
            using (var path = FluentToolStripRenderer.RoundedRect(hintBox, Px(4)))
            using (var pen = new Pen(p.StrokeStrong))
                g.DrawPath(pen, path);
            TextRenderer.DrawText(g, hint, FluentFonts.Caption, hintBox, p.TextTertiary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    ///     A row of colour keys that wraps onto more lines when narrow.
    /// </summary>
    internal sealed class FluentLegend : Control, IFluentSkin
    {
        private readonly List<(Func<FluentPalette, Color> Color, string Text)> _items = new();

        public FluentLegend()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            TabStop = false;
        }

        public void Add(Func<FluentPalette, Color> color, string text) => _items.Add((color, text));

        public void ApplySkin(FluentPalette palette) => Invalidate();

        private int Px(int designPixels) => (int)Math.Round(designPixels * DeviceDpi / 96f);

        private IEnumerable<(Rectangle Swatch, Rectangle Text, int Index)> Arrange(int width)
        {
            var x = 0;
            var y = Px(6);
            var line = Px(18);
            for (var i = 0; i < _items.Count; i++)
            {
                var textWidth = TextRenderer.MeasureText(_items[i].Text, FluentFonts.Caption, Size.Empty, TextFormatFlags.NoPadding).Width;
                var itemWidth = Px(10) + Px(6) + textWidth;
                if (x > 0 && x + itemWidth > width)
                {
                    x = 0;
                    y += line + Px(4);
                }
                yield return (new Rectangle(x, y + (line - Px(10)) / 2, Px(10), Px(10)),
                    new Rectangle(x + Px(16), y, textWidth + 2, line), i);
                x += itemWidth + Px(16);
            }
        }

        public int GetHeightFor(int width)
        {
            if (_items.Count == 0 || width <= 0) return 0;
            return Arrange(width).Max(x => x.Text.Bottom) + Px(2);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            var height = GetHeightFor(Width);
            if (height > 0 && height != Height) Height = height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.Palette;
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? p.Layer);
            foreach (var (swatch, text, index) in Arrange(Width))
            {
                FluentToolStripRenderer.FillRounded(g, swatch, _items[index].Color(p), Px(2));
                TextRenderer.DrawText(g, _items[index].Text, FluentFonts.Caption, text, p.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>
    ///     A container of the Fluent layout whose own colours come from the layout code, while its
    ///     children are still themed normally.
    /// </summary>
    internal interface IFluentSkinHost
    {
        void ApplyHostColors(FluentPalette palette);
    }
}

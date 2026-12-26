/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using BrightIdeasSoftware;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Base for controls that Windows itself draws and that have no Paint event: listens to the control's
    ///     window messages and paints instead. Follows the control when Windows recreates its handle, and passes
    ///     everything through in the Classic look.
    /// </summary>
    internal abstract class FluentWindowPainter : NativeWindow
    {
        private const int WmPaint = 0x000F;
        private const int WmEraseBackground = 0x0014;

        private static readonly ConditionalWeakTable<Control, FluentWindowPainter> Attached = new();

        protected FluentWindowPainter(Control owner)
        {
            Owner = owner;
            owner.HandleCreated += (sender, args) => Connect();
            owner.HandleDestroyed += (sender, args) => ReleaseHandle();
            if (owner.IsHandleCreated) Connect();
        }

        protected Control Owner { get; }

        protected static FluentPalette P => ThemeManager.Palette;

        protected int Px(int designPixels) => (int)Math.Round(designPixels * Owner.DeviceDpi / 96f);

        public static FluentWindowPainter Attach(Control control)
        {
            if (Attached.TryGetValue(control, out var painter)) return painter;

            painter = control switch
            {
                TabControl tabs => new FluentTabPainter(tabs),
                ProgressBar bar => new FluentProgressPainter(bar),
                ComboBox combo => new FluentComboPainter(combo),
                ObjectListView list => new FluentGroupHeaderPainter(list),
                TextBoxBase or ListBox => new FluentEditBorderPainter(control),
                _ => null
            };
            if (painter != null) Attached.Add(control, painter);
            return painter;
        }

        private void Connect()
        {
            if (Handle != Owner.Handle)
            {
                if (Handle != IntPtr.Zero) ReleaseHandle();
                AssignHandle(Owner.Handle);
            }
        }

        /// <summary>Draws the whole client area.</summary>
        protected abstract void Paint(Graphics g, Rectangle bounds);

        protected virtual bool PaintsItself => true;

        protected override void WndProc(ref Message m)
        {
            if (!ThemeManager.IsFluent || !PaintsItself)
            {
                base.WndProc(ref m);
                return;
            }

            switch (m.Msg)
            {
                case WmEraseBackground:
                    m.Result = (IntPtr)1;
                    return;
                case WmPaint:
                    var hdc = BeginPaint(m.HWnd, out var paint);
                    try
                    {
                        var bounds = Owner.ClientRectangle;
                        if (hdc != IntPtr.Zero && bounds.Width > 0 && bounds.Height > 0)
                        {
                            using var buffer = BufferedGraphicsManager.Current.Allocate(hdc, bounds);
                            Paint(buffer.Graphics, bounds);
                            buffer.Render(hdc);
                        }
                    }
                    finally
                    {
                        EndPaint(m.HWnd, ref paint);
                    }
                    m.Result = IntPtr.Zero;
                    return;
                default:
                    base.WndProc(ref m);
                    return;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        protected struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct
        {
            public IntPtr Hdc;
            public int Erase;
            public NativeRect Area;
            public int Restore, IncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hwnd, out PaintStruct paint);

        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hwnd, ref PaintStruct paint);

        [DllImport("user32.dll")]
        protected static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, ref NativeRect lParam);

        [DllImport("user32.dll")]
        protected static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    }

    /// <summary>
    ///     Tabs as plain text with an accent line under the open one. Can also hide the tab row, for windows that
    ///     show their pages in a navigation list instead.
    /// </summary>
    internal sealed class FluentTabPainter : FluentWindowPainter
    {
        private const int TcmAdjustRect = 0x1328;
        private readonly TabControl _tabs;

        public FluentTabPainter(TabControl tabs) : base(tabs)
        {
            _tabs = tabs;
            tabs.SelectedIndexChanged += (sender, args) =>
            {
                if (ThemeManager.IsFluent) tabs.Invalidate();
            };
        }

        public bool HideTabs { get; set; }

        protected override void WndProc(ref Message m)
        {
            // The same answer TabControlWithoutHeader gives: the page fills the whole control
            if (HideTabs && ThemeManager.IsFluent && m.Msg == TcmAdjustRect)
            {
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void Paint(Graphics g, Rectangle bounds)
        {
            var back = FluentControlPainters.BackdropOf(_tabs);
            g.Clear(back);
            if (HideTabs) return;

            for (var i = 0; i < _tabs.TabCount; i++)
            {
                var r = _tabs.GetTabRect(i);
                var selected = i == _tabs.SelectedIndex;
                if (selected)
                {
                    var width = Math.Min(r.Width - Px(8), TextRenderer.MeasureText(g, _tabs.TabPages[i].Text, FluentFonts.CaptionStrong, Size.Empty, TextFormatFlags.NoPadding).Width);
                    FluentToolStripRenderer.FillRounded(g, new Rectangle(r.X + (r.Width - width) / 2, r.Bottom - Px(3), width, Px(3)), P.Accent, 1);
                }
                TextRenderer.DrawText(g, _tabs.TabPages[i].Text, selected ? FluentFonts.CaptionStrong : FluentFonts.Caption, r,
                    !_tabs.Enabled ? P.TextDisabled : selected ? P.TextPrimary : P.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>A thin rounded track with the accent colour, as in Windows 11.</summary>
    internal sealed class FluentProgressPainter : FluentWindowPainter
    {
        private readonly ProgressBar _bar;

        public FluentProgressPainter(ProgressBar bar) : base(bar) => _bar = bar;

        protected override void Paint(Graphics g, Rectangle bounds)
        {
            g.Clear(FluentControlPainters.BackdropOf(_bar));
            var height = Math.Min(bounds.Height, Px(6));
            var track = new Rectangle(0, (bounds.Height - height) / 2, bounds.Width - 1, height);
            FluentToolStripRenderer.FillRounded(g, track, P.StrokeStrong, height / 2);

            var fill = track;
            if (_bar.Style == ProgressBarStyle.Marquee)
            {
                // Windows repaints a marquee bar on its own timer, so the clock alone moves the block
                const int cycle = 1600;
                fill.Width = track.Width / 3;
                fill.X = (int)((track.Width + fill.Width) * (Environment.TickCount64 % cycle / (double)cycle)) - fill.Width;
                g.SetClip(track);
            }
            else
            {
                var range = _bar.Maximum - _bar.Minimum;
                fill.Width = range <= 0 ? 0 : (int)(track.Width * ((_bar.Value - _bar.Minimum) / (double)range));
                if (fill.Width > 0) fill.Width = Math.Max(fill.Width, height);
            }
            FluentToolStripRenderer.FillRounded(g, fill, P.Accent, height / 2);
            g.ResetClip();
        }
    }

    /// <summary>A drop-down box with rounded corners and a chevron. The list it opens stays Windows' own.</summary>
    internal sealed class FluentComboPainter : FluentWindowPainter
    {
        private readonly ComboBox _combo;

        public FluentComboPainter(ComboBox combo) : base(combo)
        {
            _combo = combo;
            combo.MouseEnter += Repaint;
            combo.MouseLeave += Repaint;
            combo.GotFocus += Repaint;
            combo.LostFocus += Repaint;
            combo.EnabledChanged += Repaint;
            combo.SelectedIndexChanged += Repaint;
        }

        private void Repaint(object sender, EventArgs e)
        {
            if (ThemeManager.IsFluent) _combo.Invalidate();
        }

        // A box one can type in holds a text box of its own, and an owner-drawn one paints its items itself
        protected override bool PaintsItself => _combo.DropDownStyle == ComboBoxStyle.DropDownList && _combo.DrawMode == DrawMode.Normal;

        protected override void Paint(Graphics g, Rectangle bounds)
        {
            g.Clear(FluentControlPainters.BackdropOf(_combo));
            var hot = _combo.Enabled && _combo.ClientRectangle.Contains(_combo.PointToClient(Cursor.Position));
            FluentControlPainters.DrawBox(g, new Rectangle(0, 0, bounds.Width - 1, bounds.Height - 1), Px(4),
                hot ? P.ControlHover : P.InputBack, _combo.Focused ? P.Accent : P.StrokeStrong);

            var arrow = new Rectangle(bounds.Right - Px(24), 0, Px(20), bounds.Height);
            var color = _combo.Enabled ? P.TextPrimary : P.TextDisabled;
            FluentIcons.Draw(g, FluentIcons.ChevronDown, arrow, _combo.Enabled ? P.TextSecondary : P.TextDisabled, 10);

            var text = _combo.SelectedItem == null ? _combo.Text : _combo.GetItemText(_combo.SelectedItem);
            TextRenderer.DrawText(g, text, _combo.Font, Rectangle.FromLTRB(Px(6), 0, arrow.Left, bounds.Bottom), color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    ///     Group titles of a list. Windows draws them dark blue whatever the theme, which can't be read on a dark
    ///     list. Clicks and collapsing stay Windows' own.
    /// </summary>
    internal sealed class FluentGroupHeaderPainter : FluentWindowPainter
    {
        private const int WmReflectNotify = 0x2000 + 0x004E;
        private const int WmPaintMessage = 0x000F;
        private const int NmCustomDraw = -12;
        private const int CddsPrePaint = 1;
        private const int CdrfSkipDefault = 4;
        private const int LvcdiGroup = 1;
        private const int LvmGetGroupRect = 0x1000 + 98;
        private const int LvggrHeader = 1;

        private readonly ObjectListView _list;

        public FluentGroupHeaderPainter(ObjectListView list) : base(list) => _list = list;

        protected override bool PaintsItself => false;

        protected override void Paint(Graphics g, Rectangle bounds)
        {
        }

        protected override void WndProc(ref Message m)
        {
            if (ThemeManager.IsFluent && m.Msg == WmReflectNotify && TryDrawGroup(ref m)) return;
            base.WndProc(ref m);
            if (m.Msg == WmPaintMessage && ThemeManager.IsFluent && _list.View == View.Details) FillEmptyArea();
        }

        /// <summary>Windows' list themes draw column lines wherever there is no row; cover them.</summary>
        private void FillEmptyArea()
        {
            using var g = Graphics.FromHwnd(Handle);
            using var empty = new Region(_list.ClientRectangle);
            if (_list.HeaderControl != null && _list.HeaderStyle != ColumnHeaderStyle.None)
                empty.Exclude(new Rectangle(0, 0, _list.ClientSize.Width, _list.HeaderControl.ClientRectangle.Height));

            var count = _list.GetItemCount();
            if (_list.ShowGroups && _list.OLVGroups != null)
            {
                foreach (var group in _list.OLVGroups)
                {
                    var area = new NativeRect { Top = LvggrHeader };
                    if (SendMessage(Handle, LvmGetGroupRect, (IntPtr)group.GroupId, ref area) != IntPtr.Zero)
                        empty.Exclude(FullWidth(area.ToRectangle()));
                }
                for (var i = 0; i < count; i++)
                {
                    var row = _list.GetItemRect(i);
                    if (row.Bottom > 0 && row.Top < _list.ClientSize.Height) empty.Exclude(row);
                }
            }
            else if (count > 0)
            {
                var last = _list.GetItemRect(count - 1);
                empty.Exclude(new Rectangle(0, 0, last.Right, last.Bottom));
            }

            using var back = new SolidBrush(_list.BackColor);
            g.FillRegion(back, empty);
        }

        private Rectangle FullWidth(Rectangle r) => new(0, r.Y, Math.Max(r.Right, _list.ClientSize.Width), r.Height);

        private bool TryDrawGroup(ref Message m)
        {
            if (Marshal.ReadInt32(m.LParam, IntPtr.Size * 2) != NmCustomDraw) return false;

            var draw = Marshal.PtrToStructure<ListCustomDraw>(m.LParam);
            if (draw.ItemType != LvcdiGroup || draw.Stage != CddsPrePaint) return false;

            var id = (int)draw.ItemSpec;
            var group = _list.OLVGroups?.FirstOrDefault(x => x.GroupId == id);
            if (group == null) return false;

            var area = new NativeRect { Top = LvggrHeader };
            if (SendMessage(_list.Handle, LvmGetGroupRect, (IntPtr)id, ref area) == IntPtr.Zero) return false;

            var bounds = area.ToRectangle();
            bounds.X = 0;
            bounds.Width = Math.Max(area.Right, _list.ClientSize.Width);
            using (var g = Graphics.FromHdc(draw.Hdc))
            {
                using (var back = new SolidBrush(_list.BackColor))
                    g.FillRectangle(back, bounds);

                var chevron = new Rectangle(Px(6), bounds.Y, Px(16), bounds.Height);
                if (group.Collapsible)
                    FluentIcons.Draw(g, group.Collapsed ? FluentIcons.ChevronRight : FluentIcons.ChevronDown, chevron, P.TextTertiary, 9);
                var left = group.Collapsible ? chevron.Right + Px(4) : Px(8);
                TextRenderer.DrawText(g, group.Header, FluentFonts.CaptionStrong, Rectangle.FromLTRB(left, bounds.Y, bounds.Right, bounds.Bottom), P.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

                using var line = new Pen(P.StrokeSubtle);
                g.DrawLine(line, 0, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
            }

            m.Result = (IntPtr)CdrfSkipDefault;
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ListCustomDraw
        {
            public IntPtr From;
            public IntPtr IdFrom;
            public int Code;
            // Windows pads the shared notification header to a whole pointer; without this every field after it is off
            public int Padding;
            public int Stage;
            public IntPtr Hdc;
            public NativeRect Area;
            public IntPtr ItemSpec;
            public int ItemState;
            public IntPtr ItemParam;
            public int Text;
            public int TextBack;
            public int SubItem;
            public int ItemType;
        }
    }

    /// <summary>
    ///     The hairline round text boxes and plain lists, which Windows draws black: with the contents in a simple
    ///     box, as part of the frame in one with scroll bars. It takes the accent colour while the box has the focus.
    /// </summary>
    internal sealed class FluentEditBorderPainter : FluentWindowPainter
    {
        private const int WmPaint = 0x000F;
        private const int WmNcPaint = 0x0085;
        private const int WmPrintClient = 0x0318;
        private const int WmSetFocus = 0x0007;
        private const int WmKillFocus = 0x0008;

        public FluentEditBorderPainter(Control control) : base(control)
        {
        }

        protected override bool PaintsItself => false;

        protected override void Paint(Graphics g, Rectangle bounds)
        {
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg is not (WmPaint or WmNcPaint or WmPrintClient or WmSetFocus or WmKillFocus) || !ThemeManager.IsFluent) return;
            // Only a single border is one pixel wide; the text area starts right after it
            if (Owner is TextBoxBase { BorderStyle: not BorderStyle.FixedSingle } or ListBox { BorderStyle: not BorderStyle.FixedSingle }) return;

            var focused = m.Msg != WmKillFocus && Owner.Focused;
            if (m.Msg == WmPrintClient)
            {
                DrawBorder(m.WParam, focused);
                return;
            }

            var hdc = GetWindowDC(Handle);
            if (hdc == IntPtr.Zero) return;
            try
            {
                DrawBorder(hdc, focused);
            }
            finally
            {
                ReleaseDC(Handle, hdc);
            }
        }

        private void DrawBorder(IntPtr hdc, bool focused)
        {
            using var g = Graphics.FromHdc(hdc);
            using var pen = new Pen(focused ? P.Accent : P.StrokeStrong);
            // With scroll bars Windows also draws a line between them and the text
            if (Owner.ClientSize != Owner.Size)
            {
                using var inner = new Pen(P.StrokeStrong);
                g.DrawRectangle(inner, 0, 0, Owner.ClientSize.Width - 1, Owner.ClientSize.Height - 1);
            }
            g.DrawRectangle(pen, 0, 0, Owner.Width - 1, Owner.Height - 1);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    }

    /// <summary>Fills the strip right of the last column header, which Windows leaves black or white.</summary>
    internal sealed class FluentHeaderPainter : NativeWindow
    {
        private const int WmPaint = 0x000F;
        private const int HdmGetItemCount = 0x1200;
        private static readonly ConditionalWeakTable<ObjectListView, FluentHeaderPainter> Attached = new();

        private readonly ObjectListView _list;

        private FluentHeaderPainter(ObjectListView list) => _list = list;

        public static void Attach(ObjectListView list)
        {
            var handle = list.HeaderControl?.Handle ?? IntPtr.Zero;
            if (handle == IntPtr.Zero) return;

            var painter = Attached.GetValue(list, x => new FluentHeaderPainter(x));
            if (painter.Handle == handle) return;
            if (painter.Handle != IntPtr.Zero) painter.ReleaseHandle();
            painter.AssignHandle(handle);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != WmPaint || !ThemeManager.IsFluent || _list.IsDisposed) return;

            var right = 0;
            var count = (int)SendMessage(Handle, HdmGetItemCount, IntPtr.Zero, IntPtr.Zero);
            for (var i = 0; i < count; i++)
            {
                if (SendMessage(Handle, HdmGetItemCount + 7, (IntPtr)i, out var item) != IntPtr.Zero)
                    right = Math.Max(right, item.Right);
            }

            if (!GetClientRect(Handle, out var client) || right >= client.Right) return;
            using var g = Graphics.FromHwnd(Handle);
            using var back = new SolidBrush(_list.BackColor);
            g.FillRectangle(back, right, 0, client.Right - right, client.Bottom);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Edges
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, out Edges lParam);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hwnd, out Edges area);
    }
}

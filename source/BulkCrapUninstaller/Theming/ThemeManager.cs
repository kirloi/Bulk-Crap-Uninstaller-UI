/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using BrightIdeasSoftware;
using BulkCrapUninstaller.Controls;
using BulkCrapUninstaller.Properties;
using Microsoft.Win32;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     A control that paints itself from the palette. Generic theming leaves it and its children alone.
    /// </summary>
    internal interface IFluentSkin
    {
        void ApplySkin(FluentPalette palette);
    }

    /// <summary>
    ///     A window with Fluent layout additions of its own, beyond the generic recolouring.
    /// </summary>
    internal interface IFluentForm
    {
        /// <summary>Called once, before the window first paints.</summary>
        void ApplyFluentLayout();

        /// <summary>Called after every generic recolouring of the window.</summary>
        void ApplyFluentColors(FluentPalette palette);
    }

    /// <summary>
    ///     Applies the Fluent theme. Theme code reads from BCU and never the other way round:
    ///     BCU's windows only call <see cref="Initialize" /> once, the rest happens here.
    /// </summary>
    internal static class ThemeManager
    {
        private sealed class OriginalColors
        {
            public Color Back;
            public Color Fore;
        }

        private static readonly ConditionalWeakTable<Control, object> ThemedForms = new();
        private static readonly ConditionalWeakTable<Control, object> LaidOutForms = new();
        private static readonly ConditionalWeakTable<Control, object> HookedControls = new();
        private static readonly ConditionalWeakTable<Control, object> OwnedControls = new();
        private static readonly ConditionalWeakTable<Control, OriginalColors> Originals = new();
        private static readonly ConditionalWeakTable<Control, object> NativeHooked = new();

        private static bool _initialized;
        private static SynchronizationContext _uiContext;

        /// <summary>The theme this process started with. Classic and Fluent never mix in one run.</summary>
        public static ThemeMode StartupMode { get; private set; } = ThemeMode.Classic;

        public static bool IsFluent => StartupMode != ThemeMode.Classic;

        /// <summary>Row density of the app list, kept here so painting never has to read the settings.</summary>
        public static ThemeDensity Density { get; private set; } = ThemeDensity.Comfortable;

        public static bool IsCompact => Density == ThemeDensity.Compact;

        public static FluentPalette Palette { get; private set; } = FluentPalette.CreateLight();

        public static FluentToolStripRenderer Renderer { get; private set; }

        /// <summary>Raised on the UI thread after the palette changed and every open window was recoloured.</summary>
        public static event EventHandler PaletteChanged;

        /// <summary>Raised on the UI thread after the density changed, for windows that lay out their lists by it.</summary>
        public static event EventHandler DensityChanged;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            StartupMode = Settings.Default.UiTheme;
            if (!Enum.IsDefined(StartupMode))
                StartupMode = ThemeMode.Classic;

            if (!IsFluent) return;

            Density = Enum.IsDefined(Settings.Default.UiDensity) ? Settings.Default.UiDensity : ThemeDensity.Comfortable;
            _uiContext = SynchronizationContext.Current;
            Palette = ResolvePalette(StartupMode);
            Renderer = new FluentToolStripRenderer();
            ToolStripManager.Renderer = Renderer;

            FluentNative.StartFormWatcher(EnsureThemed);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            Application.ApplicationExit += (sender, args) =>
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                FluentNative.StopFormWatcher();
            };
        }

        #region Choosing a theme

        public static bool IsSystemDark()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
            {
                Console.WriteLine(ex);
                return false;
            }
        }

        private static FluentPalette ResolvePalette(ThemeMode mode)
        {
            var dark = mode == ThemeMode.Dark || (mode == ThemeMode.System && IsSystemDark());
            var accent = Enum.IsDefined(Settings.Default.UiAccent) ? Settings.Default.UiAccent : ThemeAccent.System;
            return dark ? FluentPalette.CreateDark(accent) : FluentPalette.CreateLight(accent);
        }

        /// <summary>
        ///     The Fluent look in use right now. A pending switch to Classic only takes effect after a restart,
        ///     so until then accent changes still have to follow the look that is on screen.
        /// </summary>
        private static ThemeMode ActiveFluentMode =>
            Settings.Default.UiTheme == ThemeMode.Classic ? StartupMode : Settings.Default.UiTheme;

        /// <summary>
        ///     Menu with the four looks, checked on the current one. Used under View and in the More menu.
        /// </summary>
        public static ToolStripMenuItem CreateThemeMenu(Func<IWin32Window> ownerGetter)
        {
            var menu = new ToolStripMenuItem("Theme");
            var choices = new (ThemeMode Mode, string Text)[]
            {
                (ThemeMode.Classic, "Classic"),
                (ThemeMode.System, "Fluent, follow Windows"),
                (ThemeMode.Light, "Fluent light"),
                (ThemeMode.Dark, "Fluent dark")
            };

            foreach (var choice in choices)
            {
                var item = new ToolStripMenuItem(choice.Text) { Tag = choice.Mode };
                item.Click += (sender, args) => ChangeTheme(choice.Mode, ownerGetter());
                menu.DropDownItems.Add(item);
            }

            menu.DropDownItems.Add(new ToolStripSeparator());

            var accentMenu = new ToolStripMenuItem("Accent colour");
            var accents = new (ThemeAccent Accent, string Text)[]
            {
                (ThemeAccent.System, "Follow Windows"),
                (ThemeAccent.Blue, "Blue"),
                (ThemeAccent.Green, "Green"),
                (ThemeAccent.Amber, "Amber"),
                (ThemeAccent.Violet, "Violet")
            };
            foreach (var choice in accents)
            {
                var item = new ToolStripMenuItem(choice.Text) { Tag = choice.Accent };
                item.Click += (sender, args) => ChangeAccent(choice.Accent);
                accentMenu.DropDownItems.Add(item);
            }

            var densityMenu = new ToolStripMenuItem("Density");
            var densities = new (ThemeDensity Density, string Text)[]
            {
                (ThemeDensity.Comfortable, "Comfortable"),
                (ThemeDensity.Compact, "Compact")
            };
            foreach (var choice in densities)
            {
                var item = new ToolStripMenuItem(choice.Text) { Tag = choice.Density };
                item.Click += (sender, args) => ChangeDensity(choice.Density);
                densityMenu.DropDownItems.Add(item);
            }

            menu.DropDownItems.Add(accentMenu);
            menu.DropDownItems.Add(densityMenu);

            menu.DropDownOpening += (sender, args) =>
            {
                foreach (var item in menu.DropDownItems.OfType<ToolStripMenuItem>().Where(x => x.Tag is ThemeMode))
                    item.Checked = (ThemeMode)item.Tag == Settings.Default.UiTheme;

                // Both only exist in the Fluent look; in Classic the choice is kept for when it is switched on
                accentMenu.ToolTipText = densityMenu.ToolTipText = IsFluent ? null : "Applies to the Fluent look";
                foreach (ToolStripMenuItem item in accentMenu.DropDownItems)
                    item.Checked = (ThemeAccent)item.Tag == Settings.Default.UiAccent;
                foreach (ToolStripMenuItem item in densityMenu.DropDownItems)
                    item.Checked = (ThemeDensity)item.Tag == Settings.Default.UiDensity;
            };
            return menu;
        }

        public static void ChangeAccent(ThemeAccent accent)
        {
            if (Settings.Default.UiAccent == accent) return;

            Settings.Default.UiAccent = accent;
            Settings.Default.Save();

            if (IsFluent)
                SetPalette(ResolvePalette(ActiveFluentMode));
        }

        public static void ChangeDensity(ThemeDensity density)
        {
            if (Settings.Default.UiDensity == density) return;

            Settings.Default.UiDensity = density;
            Settings.Default.Save();

            if (!IsFluent) return;
            Density = density;
            DensityChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void ChangeTheme(ThemeMode mode, IWin32Window owner)
        {
            if (Settings.Default.UiTheme == mode) return;

            Settings.Default.UiTheme = mode;
            Settings.Default.Save();

            // Light and dark swap live; leaving or entering Classic changes the layout, which needs a fresh start
            if (IsFluent && mode != ThemeMode.Classic)
            {
                SetPalette(ResolvePalette(mode));
                return;
            }

            var answer = MessageBox.Show(owner,
                "The new look applies when Bulk Crap Uninstaller starts again.\n\nRestart now?",
                "Theme", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes)
                EntryPoint.Restart();
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (Settings.Default.UiTheme != ThemeMode.System) return;
            if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
                return;

            void Update(object state)
            {
                var next = ResolvePalette(ThemeMode.System);
                if (next.IsDark != Palette.IsDark || next.Accent != Palette.Accent)
                    SetPalette(next);
            }

            if (_uiContext != null) _uiContext.Post(Update, null);
            else Update(null);
        }

        private static void SetPalette(FluentPalette palette)
        {
            Palette = palette;
            foreach (var form in Application.OpenForms.Cast<Form>().ToList())
            {
                if (!form.IsDisposed && !form.InvokeRequired)
                    ApplyToForm(form);
            }
            PaletteChanged?.Invoke(null, EventArgs.Empty);
        }

        #endregion

        #region Applying to windows

        /// <summary>
        ///     Theme a window once, the first time it activates. Called by the form watcher.
        /// </summary>
        public static void EnsureThemed(Form form)
        {
            if (!IsFluent || form.IsDisposed) return;
            if (ThemedForms.TryGetValue(form, out _)) return;
            ThemedForms.Add(form, null);
            ApplyToForm(form);
        }

        public static void ApplyToForm(Form form)
        {
            if (!IsFluent) return;
            ThemedForms.AddOrUpdate(form, null);

            var p = Palette;
            form.SuspendLayout();
            try
            {
                if (form is IFluentForm fluentForm && !LaidOutForms.TryGetValue(form, out _))
                {
                    LaidOutForms.Add(form, null);
                    fluentForm.ApplyFluentLayout();
                }

                ApplyToTree(form, p);

                if (form is IFluentForm fluent)
                    fluent.ApplyFluentColors(p);
            }
            finally
            {
                form.ResumeLayout(true);
            }

            EnsureNativeTheme(form);
            form.Invalidate(true);
        }

        /// <summary>
        ///     Leave a control to the code that created it: generic theming skips it but still visits its children.
        /// </summary>
        public static void MarkOwned(Control control)
        {
            OwnedControls.AddOrUpdate(control, null);
        }

        public static void ApplyToTree(Control control, FluentPalette p)
        {
            if (control is IFluentSkin skin)
            {
                skin.ApplySkin(p);
                return;
            }

            if (control is IFluentSkinHost host)
                host.ApplyHostColors(p);
            else if (!OwnedControls.TryGetValue(control, out _))
                StyleControl(control, p);

            if (!HookedControls.TryGetValue(control, out _))
            {
                HookedControls.Add(control, null);
                control.ControlAdded += (sender, args) =>
                {
                    if (IsFluent && args.Control != null)
                        ApplyToTree(args.Control, Palette);
                };
            }

            foreach (Control child in control.Controls)
                ApplyToTree(child, p);

            if (control.ContextMenuStrip != null)
                StyleToolStrip(control.ContextMenuStrip, p);
        }

        private static OriginalColors GetOriginals(Control c)
        {
            if (Originals.TryGetValue(c, out var originals)) return originals;

            // Empty means the colour is inherited from the parent and should stay so
            var props = TypeDescriptor.GetProperties(c);
            originals = new OriginalColors
            {
                Back = props["BackColor"]?.ShouldSerializeValue(c) == true ? c.BackColor : Color.Empty,
                Fore = props["ForeColor"]?.ShouldSerializeValue(c) == true ? c.ForeColor : Color.Empty
            };
            Originals.Add(c, originals);
            return originals;
        }

        private static void StyleControl(Control c, FluentPalette p)
        {
            var originals = GetOriginals(c);

            switch (c)
            {
                case Form form:
                    form.BackColor = p.Layer;
                    form.ForeColor = p.TextPrimary;
                    return;

                case ObjectListView olv:
                    StyleObjectListView(olv, p);
                    return;

                case ListView lv:
                    lv.BackColor = p.Card;
                    lv.ForeColor = p.TextPrimary;
                    EnsureNativeTheme(lv);
                    return;

                case TreeView tv:
                    tv.BackColor = p.Card;
                    tv.ForeColor = p.TextPrimary;
                    tv.LineColor = p.TextTertiary;
                    EnsureNativeTheme(tv);
                    return;

                case DataGridView grid:
                    StyleGrid(grid, p);
                    return;

                case PropertyGrid propertyGrid:
                    StylePropertyGrid(propertyGrid, p);
                    return;

                case TextBoxBase box:
                    box.BackColor = box.ReadOnly ? p.Card : p.InputBack;
                    box.ForeColor = p.TextPrimary;
                    if (box.BorderStyle == BorderStyle.Fixed3D)
                        box.BorderStyle = BorderStyle.FixedSingle;
                    if (box.Multiline)
                        EnsureNativeTheme(box);
                    return;

                case ComboBox combo:
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.BackColor = p.InputBack;
                    combo.ForeColor = p.TextPrimary;
                    return;

                case UpDownBase upDown:
                    upDown.BackColor = p.InputBack;
                    upDown.ForeColor = p.TextPrimary;
                    if (upDown.BorderStyle == BorderStyle.Fixed3D)
                        upDown.BorderStyle = BorderStyle.FixedSingle;
                    return;

                case ListBox list:
                    list.BackColor = p.InputBack;
                    list.ForeColor = p.TextPrimary;
                    if (list.BorderStyle == BorderStyle.Fixed3D)
                        list.BorderStyle = BorderStyle.FixedSingle;
                    EnsureNativeTheme(list);
                    return;

                case CheckBox { Appearance: Appearance.Normal } or RadioButton { Appearance: Appearance.Normal }:
                    var toggle = (ButtonBase)c;
                    // The System style ignores ForeColor
                    if (toggle.FlatStyle == FlatStyle.System)
                        toggle.FlatStyle = FlatStyle.Standard;
                    StyleSurface(c, originals, p);
                    return;

                case ButtonBase button:
                    StyleButton(button, p);
                    return;

                case LinkLabel link:
                    StyleSurface(c, originals, p);
                    link.LinkColor = p.Link;
                    link.VisitedLinkColor = p.Link;
                    link.ActiveLinkColor = p.Accent;
                    link.DisabledLinkColor = p.TextDisabled;
                    return;

                case TabControl tabs:
                    StyleTabControl(tabs, p);
                    return;

                case TabPage page:
                    page.UseVisualStyleBackColor = false;
                    page.BackColor = p.Layer;
                    page.ForeColor = p.TextPrimary;
                    return;

                case ToolStrip strip:
                    StyleToolStrip(strip, p);
                    return;

                case GroupBox group:
                    StyleSurface(c, originals, p);
                    if (originals.Fore.IsEmpty)
                        group.ForeColor = p.TextSecondary;
                    return;

                case ProgressBar:
                case PictureBox:
                case WebBrowserBase:
                    return;

                default:
                    StyleSurface(c, originals, p);
                    if (c is ScrollableControl { AutoScroll: true })
                        EnsureNativeTheme(c);
                    return;
            }
        }

        /// <summary>
        ///     Panels, labels and other plain controls: light surfaces set in the designer take the palette's
        ///     surface, inherited ones keep inheriting, and text stays readable on whatever is behind it.
        /// </summary>
        private static void StyleSurface(Control c, OriginalColors originals, FluentPalette p)
        {
            var back = originals.Back;
            if (!back.IsEmpty && back.A == 255)
            {
                if (back.ToArgb() == SystemColors.Window.ToArgb() || back.ToArgb() == Color.White.ToArgb())
                    c.BackColor = p.Card;
                else if (back.IsSystemColor || ColorTools.IsLightNeutral(back))
                    c.BackColor = c.Parent?.BackColor ?? p.Layer;
                else if (p.IsDark && ColorTools.Luminance(back) > 0.45)
                    c.BackColor = ColorTools.Blend(p.Card, back, 0.18);
                else
                    c.BackColor = back;
            }

            var fore = originals.Fore;
            if (fore.IsEmpty) return;

            if (fore.ToArgb() == SystemColors.GrayText.ToArgb())
                c.ForeColor = p.TextTertiary;
            else if (fore.IsSystemColor)
                c.ForeColor = p.TextPrimary;
            else
                c.ForeColor = ColorTools.EnsureReadable(fore, c.BackColor, p);
        }

        private static void StyleButton(ButtonBase button, FluentPalette p)
        {
            var isAccept = button is IButtonControl && button.FindForm()?.AcceptButton == button;

            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = isAccept ? p.Accent : p.Control;
            button.ForeColor = isAccept ? p.OnAccent : p.TextPrimary;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = isAccept ? p.Accent : p.StrokeStrong;
            button.FlatAppearance.MouseOverBackColor = isAccept ? p.AccentHover : p.ControlHover;
            button.FlatAppearance.MouseDownBackColor = isAccept ? p.AccentHover : p.ControlPressed;
            button.FlatAppearance.CheckedBackColor = p.SelectedFill;
        }

        /// <summary>
        ///     The one main action of a window: accent fill, dark text.
        /// </summary>
        public static void StyleAccentButton(ButtonBase button, FluentPalette p)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = p.Accent;
            button.ForeColor = p.OnAccent;
            button.FlatAppearance.BorderColor = p.Accent;
            button.FlatAppearance.MouseOverBackColor = p.AccentHover;
            button.FlatAppearance.MouseDownBackColor = p.AccentHover;
        }

        public static void StyleToolStrip(ToolStrip strip, FluentPalette p)
        {
            strip.Renderer = Renderer;
            strip.BackColor = strip switch
            {
                ToolStripDropDown => p.Flyout,
                StatusStrip => p.Window,
                MenuStrip => p.Window,
                _ => strip.Parent?.BackColor ?? p.Layer
            };
            strip.ForeColor = p.TextPrimary;

            foreach (ToolStripItem item in strip.Items)
            {
                if (item is ToolStripControlHost host)
                    ApplyToTree(host.Control, p);
            }
        }

        private static void StyleTabControl(TabControl tabs, FluentPalette p)
        {
            // BCU's wizard hides its tab headers; nothing to draw there
            if (tabs is TabControlWithoutHeader) return;

            if (!HookedControls.TryGetValue(tabs, out _))
                tabs.DrawItem += DrawTab;

            // Windows draws tab headers light whatever the colours; only owner drawing makes them dark
            tabs.DrawMode = p.IsDark ? TabDrawMode.OwnerDrawFixed : TabDrawMode.Normal;
            tabs.Invalidate();
        }

        private static void DrawTab(object sender, DrawItemEventArgs e)
        {
            if (sender is not TabControl tabs || e.Index < 0 || e.Index >= tabs.TabPages.Count) return;

            var p = Palette;
            var selected = e.Index == tabs.SelectedIndex;
            using (var back = new SolidBrush(selected ? p.Layer : p.Window))
                e.Graphics.FillRectangle(back, e.Bounds);

            if (selected)
            {
                using var accent = new SolidBrush(p.Accent);
                e.Graphics.FillRectangle(accent, e.Bounds.X + 8, e.Bounds.Bottom - 3, e.Bounds.Width - 16, 2);
            }

            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds,
                selected ? p.TextPrimary : p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        public static void StyleObjectListView(ObjectListView olv, FluentPalette p)
        {
            olv.BackColor = p.Card;
            olv.ForeColor = p.TextPrimary;
            olv.GridLines = false;
            olv.UseCustomSelectionColors = true;
            olv.SelectedBackColor = p.SelectedFill;
            olv.SelectedForeColor = p.TextPrimary;
            olv.UnfocusedSelectedBackColor = p.SelectedFill;
            olv.UnfocusedSelectedForeColor = p.TextPrimary;
            olv.HeaderUsesThemes = false;
            olv.HeaderFormatStyle = CreateHeaderStyle(p, p.Card);

            EnsureNativeTheme(olv);
            olv.Invalidate();
        }

        public static HeaderFormatStyle CreateHeaderStyle(FluentPalette p, Color back)
        {
            var style = new HeaderFormatStyle();
            style.SetFont(FluentFonts.CaptionStrong);
            style.SetForeColor(p.TextTertiary);
            style.SetBackColor(back);
            style.Hot.BackColor = p.HoverFill;
            style.Pressed.BackColor = p.PressedFill;
            foreach (var state in new[] { style.Normal, style.Hot, style.Pressed })
            {
                state.FrameColor = p.StrokeSubtle;
                state.FrameWidth = 1;
            }
            return style;
        }

        private static void StyleGrid(DataGridView grid, FluentPalette p)
        {
            grid.BackgroundColor = p.Card;
            grid.GridColor = p.StrokeSubtle;
            grid.EnableHeadersVisualStyles = false;
            grid.DefaultCellStyle.BackColor = p.Card;
            grid.DefaultCellStyle.ForeColor = p.TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = p.SelectedFill;
            grid.DefaultCellStyle.SelectionForeColor = p.TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.BackColor = p.Layer;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = p.TextTertiary;
            grid.RowHeadersDefaultCellStyle.BackColor = p.Layer;
            grid.RowHeadersDefaultCellStyle.ForeColor = p.TextTertiary;
            grid.ForeColor = p.TextPrimary;
        }

        private static void StylePropertyGrid(PropertyGrid grid, FluentPalette p)
        {
            grid.BackColor = p.Layer;
            grid.ForeColor = p.TextPrimary;
            grid.ViewBackColor = p.Card;
            grid.ViewForeColor = p.TextPrimary;
            grid.ViewBorderColor = p.Stroke;
            grid.LineColor = p.Layer;
            grid.CategoryForeColor = p.TextSecondary;
            grid.CategorySplitterColor = p.Stroke;
            grid.HelpBackColor = p.Layer;
            grid.HelpForeColor = p.TextSecondary;
            grid.HelpBorderColor = p.Stroke;
            grid.CommandsBackColor = p.Layer;
            grid.CommandsForeColor = p.TextPrimary;
            grid.CommandsBorderColor = p.Stroke;
            grid.SelectedItemWithFocusBackColor = p.SelectedFill;
            grid.SelectedItemWithFocusForeColor = p.TextPrimary;
            grid.DisabledItemForeColor = p.TextDisabled;
        }

        /// <summary>
        ///     Dark title bar, scrollbars and list headers, applied now and again whenever Windows recreates the
        ///     control's handle (changing some list options does), always with the current palette.
        /// </summary>
        public static void EnsureNativeTheme(Control control)
        {
            if (!NativeHooked.TryGetValue(control, out _))
            {
                NativeHooked.Add(control, null);
                control.HandleCreated += (sender, args) => ApplyNativeTheme((Control)sender);
            }

            if (control.IsHandleCreated)
                ApplyNativeTheme(control);
        }

        private static void ApplyNativeTheme(Control control)
        {
            if (!IsFluent) return;
            var dark = Palette.IsDark;
            switch (control)
            {
                case Form form:
                    FluentNative.SetDarkTitleBar(form, dark);
                    break;
                case ObjectListView olv:
                    // OLV sets its own window theme right after its handle is created; go after it
                    olv.BeginInvoke(new Action(() =>
                    {
                        if (olv.IsDisposed || !olv.IsHandleCreated) return;
                        FluentNative.SetDarkScrollbars(olv, Palette.IsDark);
                        FluentNative.SetDarkHeader(olv.HeaderControl.Handle, Palette.IsDark);
                    }));
                    break;
                default:
                    FluentNative.SetDarkScrollbars(control, dark);
                    break;
            }
        }

        public static void WhenHandleCreated(Control control, Action<Control> action)
        {
            if (control.IsHandleCreated)
            {
                action(control);
                return;
            }

            void Handler(object sender, EventArgs args)
            {
                control.HandleCreated -= Handler;
                action(control);
            }

            control.HandleCreated += Handler;
        }

        #endregion
    }
}

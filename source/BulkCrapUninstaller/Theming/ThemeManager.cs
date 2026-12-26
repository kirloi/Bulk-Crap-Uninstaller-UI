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
using BulkCrapUninstaller.Properties;
using Klocman.Extensions;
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

        /// <summary>
        ///     Take the additions out again when the user goes back to Classic. Only a window that can be open while
        ///     the theme changes needs it; dialogs are gone by then.
        /// </summary>
        void RemoveFluentLayout()
        {
        }
    }

    /// <summary>
    ///     Applies the Fluent theme. Theme code reads from BCU and never the other way round:
    ///     BCU's windows only call <see cref="Initialize" /> once, the rest happens here.
    /// </summary>
    internal static class ThemeManager
    {
        /// <summary>The colours a control had in BCU's design. Empty means inherited from its parent.</summary>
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
        private static readonly ConditionalWeakTable<Control, object> HookedLists = new();

        private static bool _initialized;
        private static SynchronizationContext _uiContext;

        private static ToolStripRenderer _classicRenderer;

        /// <summary>The look on screen right now.</summary>
        public static ThemeMode Mode { get; private set; } = ThemeMode.Classic;

        public static bool IsFluent => Mode != ThemeMode.Classic;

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

            _uiContext = SynchronizationContext.Current;
            _classicRenderer = ToolStripManager.Renderer;
            Renderer = new FluentToolStripRenderer();

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            Application.ApplicationExit += (sender, args) =>
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                FluentNative.StopFormWatcher();
            };

            var mode = Settings.Default.UiTheme;
            if (Enum.IsDefined(mode) && mode != ThemeMode.Classic)
                EnterFluent(mode);
        }

        private static void EnterFluent(ThemeMode mode)
        {
            Mode = mode;
            Density = Enum.IsDefined(Settings.Default.UiDensity) ? Settings.Default.UiDensity : ThemeDensity.Comfortable;
            Palette = ResolvePalette(mode);
            ToolStripManager.Renderer = Renderer;
            FluentNative.StartFormWatcher(EnsureThemed);
        }

        /// <summary>
        ///     Put every open window back to BCU's own look, in the reverse order of entering: first each
        ///     remembered value, then the layout additions, then what Windows draws.
        /// </summary>
        private static void LeaveFluent(System.Collections.Generic.IReadOnlyCollection<Form> forms)
        {
            FluentNative.StopFormWatcher();

            Mode = ThemeMode.Classic;
            ToolStripManager.Renderer = _classicRenderer;
            ThemeUndo.RestoreAll();

            foreach (var form in forms)
            {
                if (form is IFluentForm fluentForm && LaidOutForms.TryGetValue(form, out _))
                    fluentForm.RemoveFluentLayout();
            }

            foreach (var (control, _) in NativeHooked)
            {
                if (!control.IsDisposed && control.IsHandleCreated)
                    RemoveNativeTheme(control);
            }

            ThemedForms.Clear();
            LaidOutForms.Clear();
            OwnedControls.Clear();
            Originals.Clear();
        }

        /// <summary>
        ///     Change between Classic and Fluent in the running program. Painting stops while the windows are
        ///     rebuilt, so the change shows as one step.
        /// </summary>
        private static void SwitchLook(ThemeMode mode)
        {
            var forms = Application.OpenForms.Cast<Form>().Where(x => !x.IsDisposed && !x.InvokeRequired).ToList();
            var visible = forms.Where(x => x.Visible && x.IsHandleCreated).ToList();
            foreach (var form in visible) form.BeginControlUpdate();
            try
            {
                if (mode == ThemeMode.Classic)
                {
                    LeaveFluent(forms);
                }
                else
                {
                    EnterFluent(mode);
                    foreach (var form in forms) ApplyToForm(form);
                }
            }
            finally
            {
                foreach (var form in visible.Where(x => !x.IsDisposed)) FluentNative.ResumePainting(form);
            }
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
        ///     Menu with the four looks, checked on the current one.
        /// </summary>
        public static ToolStripMenuItem CreateThemeMenu()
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
                item.Click += (sender, args) => ChangeTheme(choice.Mode);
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
                SetPalette(ResolvePalette(Mode));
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

        public static void ChangeTheme(ThemeMode mode)
        {
            if (Mode == mode) return;

            Settings.Default.UiTheme = mode;
            Settings.Default.Save();

            if (IsFluent && mode != ThemeMode.Classic)
            {
                // Light and dark share one layout; only the colours change
                Mode = mode;
                SetPalette(ResolvePalette(mode));
                return;
            }

            // The click comes from a menu that is still closing, and that menu is about to change owners
            if (_uiContext != null) _uiContext.Post(_ => SwitchLook(mode), null);
            else SwitchLook(mode);
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (Mode != ThemeMode.System) return;
            if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
                return;

            void Update(object state)
            {
                if (Mode != ThemeMode.System) return;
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

                KeepTree(form);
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

        /// <summary>Every property StyleControl may set, in an order that is safe to put back.</summary>
        private static readonly string[] StyledProperties =
        {
            "FlatStyle", "BackColor", "ForeColor", "UseVisualStyleBackColor", "BorderStyle", "LineColor", "GridLines",
            "LinkColor", "VisitedLinkColor", "ActiveLinkColor", "DisabledLinkColor",
            "UseCustomSelectionColors", "SelectedBackColor", "SelectedForeColor", "UnfocusedSelectedBackColor", "UnfocusedSelectedForeColor",
            "HeaderUsesThemes", "HeaderFormatStyle", "DefaultRenderer", "RowHeight",
            "BackgroundColor", "GridColor", "EnableHeadersVisualStyles",
            "ViewBackColor", "ViewForeColor", "ViewBorderColor", "CategoryForeColor", "CategorySplitterColor",
            "HelpBackColor", "HelpForeColor", "HelpBorderColor", "CommandsBackColor", "CommandsForeColor", "CommandsBorderColor",
            "SelectedItemWithFocusBackColor", "SelectedItemWithFocusForeColor", "DisabledItemForeColor"
        };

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
            ThemeUndo.Keep(c, StyledProperties);
            return originals;
        }

        /// <summary>
        ///     Remember a whole window before colouring any of it: some BCU controls pass their colour on to the
        ///     controls inside them, which would then be remembered with a themed colour.
        /// </summary>
        private static void KeepTree(Control control)
        {
            if (control is IFluentSkin) return;
            if (control is not IFluentSkinHost && !OwnedControls.TryGetValue(control, out _))
                GetOriginals(control);
            foreach (Control child in control.Controls)
                KeepTree(child);
        }

        private static void StyleControl(Control c, FluentPalette p)
        {
            var originals = GetOriginals(c);
            FluentControlPainters.Attach(c);
            FluentWindowPainter.Attach(c);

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

                case SplitContainer { BorderStyle: not BorderStyle.None } split:
                    split.BorderStyle = BorderStyle.None;
                    StyleSurface(c, originals, p);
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

                case TabControl:
                    return;

                case TabPage page:
                    page.UseVisualStyleBackColor = false;
                    page.BackColor = p.Layer;
                    page.ForeColor = p.TextPrimary;
                    EnsureNativeTheme(page);
                    return;

                case ToolStrip strip:
                    StyleToolStrip(strip, p);
                    return;

                case GroupBox group:
                    // The painter draws the card and its title; the colours here are for what sits on it
                    group.BackColor = p.Card;
                    group.ForeColor = p.TextPrimary;
                    return;

                case PictureBox:
                    StyleSurface(c, originals, p);
                    return;

                case ProgressBar:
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

            KeepFlatAppearance(button);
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

        private static void KeepFlatAppearance(ButtonBase button) =>
            ThemeUndo.Keep(button.FlatAppearance, "BorderSize", "BorderColor", "MouseOverBackColor", "MouseDownBackColor", "CheckedBackColor");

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
            // A strip with a renderer of its own can't take RenderMode back, only that renderer
            var renderer = strip.Renderer;
            var mode = strip.RenderMode;
            ThemeUndo.Keep(strip, "Renderer", () =>
            {
                if (mode == ToolStripRenderMode.Custom) strip.Renderer = renderer;
                else strip.RenderMode = mode;
            });
            ThemeUndo.Keep(strip, "BackColor", "ForeColor", "Font");

            strip.Renderer = Renderer;
            strip.BackColor = strip switch
            {
                ToolStripDropDown => p.Flyout,
                StatusStrip => p.Window,
                MenuStrip => p.Window,
                _ => strip.Parent?.BackColor ?? p.Layer
            };
            strip.ForeColor = p.TextPrimary;

            if (strip is ToolStripDropDown or MenuStrip)
                strip.Font = FluentFonts.Small;

            foreach (ToolStripItem item in strip.Items)
            {
                if (item is ToolStripControlHost host)
                    ApplyToTree(host.Control, p);

                // Windows 11 menus have room around each line
                if (strip is ToolStripDropDownMenu && item is ToolStripMenuItem)
                {
                    ThemeUndo.Keep(item, "Padding");
                    item.Padding = new Padding(0, strip.LogicalToDeviceUnits(4), 0, strip.LogicalToDeviceUnits(4));
                }

                if (item is ToolStripDropDownItem { HasDropDownItems: true } parent)
                    StyleToolStrip(parent.DropDown, p);
            }
        }

        public static void StyleObjectListView(ObjectListView olv, FluentPalette p)
        {
            olv.BackColor = p.Card;
            olv.ForeColor = p.TextPrimary;
            olv.GridLines = false;
            olv.BorderStyle = BorderStyle.None;
            // A window with its own Fluent layout has set these already
            if (olv.OwnerDraw && olv.DefaultRenderer is not FluentCellRenderer)
            {
                olv.DefaultRenderer = new FluentCellRenderer();
                if (olv.RowHeight < 0)
                {
                    NameImages(olv.SmallImageList);
                    olv.RowHeight = olv.LogicalToDeviceUnits(30);
                }
            }
            // OLV gives check box columns a renderer of their own, on a white cell
            foreach (var column in olv.AllColumns.Where(x => x.Renderer is CheckStateRenderer))
            {
                ThemeUndo.Keep(column, "Renderer");
                column.Renderer = new FluentCellRenderer();
            }
            olv.UseCustomSelectionColors = true;
            olv.SelectedBackColor = p.SelectedFill;
            olv.SelectedForeColor = p.TextPrimary;
            olv.UnfocusedSelectedBackColor = p.SelectedFill;
            olv.UnfocusedSelectedForeColor = p.TextPrimary;
            olv.HeaderUsesThemes = false;
            olv.HeaderFormatStyle = CreateHeaderStyle(p, p.Card);

            if (!HookedLists.TryGetValue(olv, out _))
            {
                HookedLists.Add(olv, null);
                // After BCU's own handler, which sets the classic row colours
                olv.FormatRow += (sender, args) =>
                {
                    if (IsFluent) StyleRow(args.Item, Palette);
                };
            }
            if (!olv.VirtualMode)
            {
                foreach (var row in olv.Items.OfType<OLVListItem>())
                    StyleRow(row, p);
            }

            EnsureNativeTheme(olv);
            olv.Invalidate();
        }

        /// <summary>
        ///     Setting a row height makes OLV copy the list's icons by name, and it throws on one without a name.
        ///     Lists that pick icons by number never notice the names.
        /// </summary>
        private static void NameImages(ImageList images)
        {
            for (var i = 0; i < images?.Images.Count; i++)
            {
                if (string.IsNullOrEmpty(images.Images.Keys[i])) images.Images.SetKeyName(i, "image" + i);
            }
        }

        /// <summary>Row colours BCU picked for a white list, as their match in the palette.</summary>
        private static void StyleRow(OLVListItem row, FluentPalette p)
        {
            var muted = row.ForeColor.ToArgb() == SystemColors.GrayText.ToArgb() || row.ForeColor == p.TextTertiary;
            row.ForeColor = muted ? p.TextTertiary : ColorTools.EnsureReadable(row.ForeColor, p.Card, p);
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
            ThemeUndo.Keep(grid, "ColumnHeadersBorderStyle", "BorderStyle");
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.BorderStyle = BorderStyle.None;
            foreach (var bar in grid.Controls.OfType<ScrollBar>())
                EnsureNativeTheme(bar);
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
                        if (!IsFluent || olv.IsDisposed || !olv.IsHandleCreated) return;
                        FluentNative.SetDarkScrollbars(olv, Palette.IsDark);
                        FluentNative.SetDarkHeader(olv.HeaderControl.Handle, Palette.IsDark);
                        FluentHeaderPainter.Attach(olv);
                    }));
                    break;
                default:
                    FluentNative.SetDarkScrollbars(control, dark);
                    break;
            }
        }

        /// <summary>Back to the theme each control asks Windows for by itself.</summary>
        private static void RemoveNativeTheme(Control control)
        {
            switch (control)
            {
                case Form form:
                    FluentNative.SetDarkTitleBar(form, false);
                    break;
                case ObjectListView olv:
                    FluentNative.ResetTheme(olv.Handle, olv.UseExplorerTheme ? "explorer" : null);
                    FluentNative.ResetTheme(olv.HeaderControl.Handle, null);
                    break;
                default:
                    FluentNative.ResetTheme(control.Handle, control is TreeView or ListView ? "explorer" : null);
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

/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Windows.Forms;
using BulkCrapUninstaller.Functions;
using BulkCrapUninstaller.Functions.Tools;
using BulkCrapUninstaller.Properties;
using BulkCrapUninstaller.Theming;
using Klocman.Extensions;
using Klocman.Forms.Tools;
using Klocman.IO;
using Klocman.Subsystems;
using Klocman.Tools;
using UninstallTools;
using UninstallTools.Lists;

namespace BulkCrapUninstaller.Forms
{
    /// <summary>
    ///     The Fluent layout of the main window. Everything here sits on top of BCU's own controls and
    ///     handlers: the new buttons run the same commands, the chips change the same settings.
    ///     In the Classic theme only the View › Theme menu is added.
    /// </summary>
    partial class MainWindow : IFluentForm
    {
        /// <summary>
        ///     Which apps a navigation view shows, the same tests as UninstallerListConfigurator's filter
        ///     without the search text. Used only to count apps beside each view.
        /// </summary>
        private readonly record struct ViewFlags(bool Orphans, bool HideMicrosoft, bool SystemComponents, bool Protected,
            bool Updates, bool WinFeatures, bool StoreApps, bool Tweaks)
        {
            public static readonly ViewFlags ShowAll = new(true, false, true, true, true, true, true, true);

            public static ViewFlags FromSettings(Settings s) => new(s.AdvancedDisplayOrphans, s.FilterHideMicrosoft,
                s.FilterShowSystemComponents, s.FilterShowProtected, s.FilterShowUpdates, s.FilterShowWinFeatures,
                s.FilterShowStoreApps, s.FilterShowTweaks);

            public bool Test(ApplicationUninstallerEntry entry)
            {
                if (HideMicrosoft && !string.IsNullOrEmpty(entry.Publisher) && entry.Publisher.Contains("Microsoft")) return false;
                if (!StoreApps && entry.UninstallerKind == UninstallerType.StoreApp) return false;
                if (!WinFeatures && entry.UninstallerKind == UninstallerType.WindowsFeature) return false;
                if (!Orphans && entry.IsOrphaned) return false;
                if (!Protected && entry.IsProtected) return false;
                if (!SystemComponents && entry.SystemComponent) return false;
                if (!Updates && entry.IsUpdate) return false;
                if (!Tweaks && entry.IsScriptTweak) return false;
                return true;
            }
        }

        private sealed class NavView
        {
            public NavItem Item;
            public Func<ViewFlags> Flags;
            public Func<ApplicationUninstallerEntry, bool> Match;
        }

        private byte[] _classicListState;
        private ToolTip _fluentToolTip;
        private Panel _fluentTopBar;
        private FluentSearchBox _fluentSearch;
        private FluentNavPane _fluentNav;
        private readonly List<NavView> _fluentNavViews = new();
        private FluentDetailsPane _fluentDetails;
        private Panel _fluentHeader;
        private FluentLabel _fluentTitle;
        private FluentLabel _fluentSubtitle;
        private FluentButton _fluentSizeMapButton;
        private FluentButton _fluentReloadButton;
        private FlowLayoutPanel _fluentCommands;
        private FlowLayoutPanel _fluentChips;
        private FluentButton _fluentAdvancedChip;
        private Panel _fluentSelectionHost;
        private FluentCard _fluentSelectionBar;
        private FluentLabel _fluentSelectionCount;
        private FluentLabel _fluentSelectionDetails;
        private FluentButton _fluentQuietWherePossible;
        private FluentButton _fluentSelectionClear;
        private FluentButton _fluentSelectionUninstall;
        private Panel _fluentMapHeader;
        private FluentLabel _fluentMapSummary;
        private FluentLegend _fluentMapLegend;
        private ContextMenuStrip _fluentMoreMenu;
        private long _fluentLargestSize;
        private bool _fluentSelectionQueued;
        private int _fluentMapExtra;

        /// <summary>
        ///     Called once, at the end of the constructor.
        /// </summary>
        private void InitializeFluentTheme()
        {
            ThemeManager.Initialize();

            viewToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
            viewToolStripMenuItem.DropDownItems.Add(ThemeManager.CreateThemeMenu(() => this));

            if (!ThemeManager.IsFluent) return;

            // The constructor set the classic renderer; the Fluent one replaces it for every strip
            ToolStripManager.Renderer = ThemeManager.Renderer;
            ThemeManager.ApplyToForm(this);
        }

        private int Dp(int designPixels) => LogicalToDeviceUnits(designPixels);

        #region IFluentForm

        public void ApplyFluentLayout()
        {
            _classicListState = uninstallerObjectListView.SaveState();
            _fluentToolTip = new ToolTip(components);

            HideClassicChrome();

            SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();

            BuildTopBar();
            BuildNavPane();
            BuildDetailsPane();
            BuildPageHeader();
            BuildCommandBar();
            BuildChips();
            BuildSelectionBar();
            BuildSizeMap();
            SetupFluentList();
            SetupFluentHotkeys();
            AddViewOptionsMenu();

            // Docking runs from the back of the z-order to the front: bars first, the list last
            Controls.Add(_fluentTopBar);
            Controls.Add(_fluentNav);
            Controls.Add(_fluentDetails);
            Controls.Add(statusStrip1);
            Controls.SetChildIndex(splitContainer1, 0);
            Controls.SetChildIndex(_fluentDetails, 1);
            Controls.SetChildIndex(_fluentNav, 2);
            Controls.SetChildIndex(statusStrip1, 3);
            Controls.SetChildIndex(_fluentTopBar, 4);

            var page = splitContainer1.Panel2;
            page.Controls.Add(_fluentHeader);
            page.Controls.Add(_fluentCommands);
            page.Controls.Add(_fluentChips);
            page.Controls.Add(_fluentSelectionHost);
            page.Controls.SetChildIndex(splitContainerListAndMap, 0);
            page.Controls.SetChildIndex(_fluentSelectionHost, 1);
            page.Controls.SetChildIndex(_fluentChips, 2);
            page.Controls.SetChildIndex(_fluentCommands, 3);
            page.Controls.SetChildIndex(_fluentHeader, 4);
            page.Padding = new Padding(Dp(28), Dp(20), Dp(28), Dp(16));

            splitContainer1.Panel2.ResumeLayout(true);
            ResumeLayout(true);

            HookFluentEvents();
            UpdateFluentCounts();
            UpdateFluentSelection();
        }

        public void ApplyFluentColors(FluentPalette p)
        {
            BackColor = p.Window;
            _fluentTopBar.BackColor = p.Window;
            splitContainer1.BackColor = p.Layer;
            splitContainer1.Panel1.BackColor = p.Layer;
            splitContainer1.Panel2.BackColor = p.Layer;
            splitContainerListAndMap.BackColor = p.Layer;
            splitContainerListAndMap.Panel1.BackColor = p.Layer;
            splitContainerListAndMap.Panel2.BackColor = p.Layer;
            listViewPanel.BackColor = p.Layer;
            _fluentHeader.BackColor = p.Layer;
            _fluentCommands.BackColor = p.Layer;
            _fluentChips.BackColor = p.Layer;
            _fluentSelectionHost.BackColor = p.Layer;
            _fluentMapHeader.BackColor = p.Layer;

            // The app list sits straight on the page, like the design's table
            uninstallerObjectListView.BackColor = p.Layer;
            uninstallerObjectListView.HeaderFormatStyle = ThemeManager.CreateHeaderStyle(p, p.Layer);
            treeMap1.BackColor = p.Layer;
            treeMap1.Invalidate();

            statusStrip1.BackColor = p.Window;
        }

        #endregion

        #region Building the layout

        /// <summary>
        ///     The menu bar, toolbar and settings sidebar give way to the top bar, command bar and chips.
        ///     They stay in the window, hidden, because BCU still reads and updates them.
        /// </summary>
        private void HideClassicChrome()
        {
            KeepHidden(menuStrip);
            KeepHidden(toolStrip);
            KeepHidden(settingsSidebarPanel);

            foreach (var item in new ToolStripItem[]
                     {
                         displayToolbarToolStripMenuItem, displaySettingsToolStripMenuItem, useSystemThemeToolStripMenuItem,
                         showColorLegendToolStripMenuItem, searchToolStripMenuItem
                     })
                item.Available = false;

            // The size map legend takes the floating legend's place
            _setMan.Selected.Settings.UninstallerListShowLegend = false;
        }

        private static void KeepHidden(Control control)
        {
            control.Visible = false;
            control.VisibleChanged += (sender, args) =>
            {
                if (control.Visible) control.Visible = false;
            };
        }

        private void BuildTopBar()
        {
            _fluentTopBar = new Panel { Dock = DockStyle.Top, Height = Dp(48) };

            var appName = new FluentLabel
            {
                Text = "Bulk Crap Uninstaller",
                Font = FluentFonts.Caption,
                ForeGetter = p => p.TextSecondary,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _fluentSearch = new FluentSearchBox { Height = Dp(32) };
            _fluentSearch.TextChanged += OnFluentSearchChanged;
            _fluentSearch.SubmitRequested += (sender, args) =>
            {
                if (uninstallerObjectListView.GetItemCount() == 0) return;
                uninstallerObjectListView.Focus();
                if (uninstallerObjectListView.SelectedIndices.Count == 0)
                    uninstallerObjectListView.SelectedIndex = 0;
            };

            _fluentTopBar.Controls.Add(appName);
            _fluentTopBar.Controls.Add(_fluentSearch);
            _fluentTopBar.Layout += (sender, args) =>
            {
                var width = Math.Min(Dp(480), Math.Max(Dp(200), _fluentTopBar.Width - Dp(480)));
                var left = Math.Max(Dp(240), (_fluentTopBar.Width - width) / 2);
                _fluentSearch.Bounds = new Rectangle(left, (_fluentTopBar.Height - Dp(32)) / 2, width, Dp(32));
                appName.Bounds = new Rectangle(Dp(16), 0, Math.Max(0, left - Dp(32)), _fluentTopBar.Height);
            };
        }

        private void OnFluentSearchChanged(object sender, EventArgs e)
        {
            var text = _fluentSearch.Text;
            filterEditor1.Search(string.IsNullOrWhiteSpace(text) ? null : text, ComparisonMethod.Any);
        }

        private void BuildNavPane()
        {
            _fluentNav = new FluentNavPane { Dock = DockStyle.Left, Width = Dp(232) };

            bool SimpleFiltering() => !IsAdvancedFilteringEnabled;
            ViewFlags Current() => ViewFlags.FromSettings(_setMan.Selected.Settings);

            NavItem View(string glyph, string text, EventHandler handler, Func<ViewFlags> flags,
                Func<ApplicationUninstallerEntry, bool> match, Func<bool> isEnabled = null)
            {
                var item = new NavItem
                {
                    Glyph = glyph,
                    Text = text,
                    IsEnabled = isEnabled ?? (() => true),
                    Activate = () =>
                    {
                        handler(this, EventArgs.Empty);
                        // The quick filters replace the search, so the box must not keep old text
                        _fluentSearch.SetTextSilently(string.Empty, OnFluentSearchChanged);
                        _fluentTitle.Text = text;
                    }
                };
                _fluentNavViews.Add(new NavView { Item = item, Flags = flags, Match = match });
                return item;
            }

            static bool Any(ApplicationUninstallerEntry x) => true;

            var defaults = new ViewFlags(true, true, false, false, false, false, true, true);
            var basic = new ViewFlags(false, true, false, false, false, false, true, false);
            var system = new ViewFlags(false, false, true, false, false, true, true, true);

            _fluentNav.SetItems(new[]
            {
                View(FluentIcons.AllApps, "All apps", advancedApplicationsToolStripMenuItem_Click, () => defaults, Any),
                View(FluentIcons.Package, "Basic apps", basicApplicationsToolStripMenuItem_Click, () => basic, Any),
                View(FluentIcons.Shop, "Store apps", viewWindowsStoreAppsToolStripMenuItem_Click,
                    () => Current() with { StoreApps = true }, x => x.UninstallerKind == UninstallerType.StoreApp, SimpleFiltering),
                View(FluentIcons.Power, "Starts with Windows", automaticallyStartedToolStripMenuItem_Click, () => ViewFlags.ShowAll, x => x.HasStartups),
                View(FluentIcons.Globe, "Web browsers", onlyWebBrowsersToolStripMenuItem_Click, () => ViewFlags.ShowAll, x => x.IsWebBrowser),
                new NavItem { IsHeader = true, Text = "Advanced" },
                View(FluentIcons.Component, "System components", systemComponentsToolStripMenuItem_Click, () => system, x => x.SystemComponent),
                View(FluentIcons.Pc, "Windows features", viewWindowsFeaturesToolStripMenuItem_Click,
                    () => Current() with { WinFeatures = true }, x => x.UninstallerKind == UninstallerType.WindowsFeature,
                    () => SimpleFiltering() && DismTools.DismIsAvailable),
                View(FluentIcons.Download, "Updates", viewUpdatesToolStripMenuItem_Click,
                    () => Current() with { Updates = true }, x => x.IsUpdate, SimpleFiltering),
                View(FluentIcons.Equalizer, "Tweaks", viewTweaksToolStripMenuItem_Click, () => ViewFlags.ShowAll, x => x.IsScriptTweak),
                View(FluentIcons.Warning, "Unregistered", viewUnregisteredToolStripMenuItem_Click,
                    () => ViewFlags.ShowAll, x => x.IsOrphaned, SimpleFiltering),
                View(FluentIcons.Erase, "Missing uninstaller", viewInvalidToolStripMenuItem_Click,
                    () => ViewFlags.ShowAll, x => !x.IsValid, SimpleFiltering),
                View(FluentIcons.ViewAll, "Everything", everythingToolStripMenuItem_Click, () => ViewFlags.ShowAll, Any),
                new NavItem
                {
                    IsFooter = true, IsView = false, Glyph = FluentIcons.Stopwatch, Text = "Startup manager",
                    Activate = () => openStartupManagerToolStripMenuItem.PerformClick()
                },
                new NavItem
                {
                    IsFooter = true, IsView = false, Glyph = FluentIcons.FolderOpen, Text = "Clean up Program Files",
                    Activate = () => cleanUpProgramFilesToolStripMenuItem.PerformClick()
                },
                new NavItem
                {
                    IsFooter = true, IsView = false, Glyph = FluentIcons.Settings, Text = "Settings",
                    Activate = () => settingsToolStripMenuItem_Click(this, EventArgs.Empty)
                }
            });
        }

        private void UpdateFluentCounts()
        {
            if (_fluentNav == null || _listView.CheckIsAppDisposed()) return;

            var all = _listView.AllUninstallers.ToList();
            foreach (var view in _fluentNavViews)
            {
                var flags = view.Flags();
                view.Item.Count = all.Count == 0 ? null : all.Count(x => view.Match(x) && flags.Test(x));
            }
            _fluentNav.Invalidate();
        }

        private void BuildDetailsPane()
        {
            _fluentDetails = new FluentDetailsPane(new DetailsPaneActions
            {
                Uninstall = entry => _appUninstaller.RunUninstall(new[] { entry }, _listView.AllUninstallers, false),
                Modify = entry => _appUninstaller.Modify(new[] { entry }),
                ShowMore = anchor => uninstallListContextMenuStrip.Show(anchor, new Point(0, anchor.Height + Dp(2))),
                OpenInstallFolder = entry =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(entry.InstallLocation) { UseShellExecute = true });
                    }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException)
                    {
                        MessageBoxes.OpenDirectoryError(ex);
                    }
                },
                OpenInRegedit = entry =>
                {
                    if (!entry.RegKeyStillExists()) return;
                    try
                    {
                        RegistryTools.OpenRegKeyInRegedit(entry.RegistryPath);
                    }
                    catch (System.IO.IOException ex)
                    {
                        PremadeDialogs.GenericError(ex);
                    }
                },
                SearchOnline = entry => OnlineSearchTools.SearchGoogle(new[] { entry }),
                CopyDetails = entry => ImportExport.CopyFullInformationToClipboard(new[] { entry })
            })
            {
                Dock = DockStyle.Right,
                Width = Dp(300)
            };
        }

        private FluentButton ProxyButton(ToolStripItem source, string glyph, string text = null, bool iconOnly = false)
        {
            var label = text ?? FluentMenus.StripMnemonic(source.Text);
            var button = new FluentButton
            {
                Glyph = glyph,
                Text = label,
                IconOnly = iconOnly,
                Enabled = source.Enabled,
                AutoSize = true
            };
            source.EnabledChanged += (sender, args) => button.Enabled = source.Enabled;
            button.Click += (sender, args) => source.PerformClick();
            _fluentToolTip.SetToolTip(button, iconOnly ? label : string.IsNullOrEmpty(source.ToolTipText) ? null : source.ToolTipText);
            return button;
        }

        private void BuildPageHeader()
        {
            _fluentHeader = new Panel { Dock = DockStyle.Top, Height = Dp(56 + 12) };

            _fluentTitle = new FluentLabel { Text = "All apps", Font = FluentFonts.Title, AutoSize = false };
            _fluentSubtitle = new FluentLabel { Font = FluentFonts.Small, ForeGetter = p => p.TextSecondary, AutoSize = false };

            _fluentSizeMapButton = new FluentButton
            {
                Text = "Size map",
                Glyph = FluentIcons.ViewAll,
                ButtonStyle = FluentButtonStyle.Standard,
                AutoSize = true
            };
            _fluentSizeMapButton.Click += (sender, args) =>
                _setMan.Selected.Settings.ShowTreeMap = !_setMan.Selected.Settings.ShowTreeMap;
            _setMan.Selected.Subscribe((sender, args) => _fluentSizeMapButton.Checked = args.NewValue, x => x.ShowTreeMap, this);

            _fluentReloadButton = ProxyButton(toolStripButton1, FluentIcons.Refresh);
            _fluentReloadButton.ButtonStyle = FluentButtonStyle.Standard;

            _fluentHeader.Controls.AddRange(new Control[] { _fluentTitle, _fluentSubtitle, _fluentSizeMapButton, _fluentReloadButton });
            _fluentHeader.Layout += (sender, args) =>
            {
                var right = _fluentHeader.Width;
                var buttonTop = Dp(56) - Dp(36);
                _fluentReloadButton.Size = _fluentReloadButton.GetPreferredSize(Size.Empty);
                _fluentReloadButton.Location = new Point(right - _fluentReloadButton.Width, buttonTop);
                _fluentSizeMapButton.Size = _fluentSizeMapButton.GetPreferredSize(Size.Empty);
                _fluentSizeMapButton.Location = new Point(_fluentReloadButton.Left - Dp(8) - _fluentSizeMapButton.Width, buttonTop);

                var textWidth = Math.Max(0, _fluentSizeMapButton.Left - Dp(12));
                _fluentTitle.Bounds = new Rectangle(0, 0, textWidth, Dp(38));
                _fluentSubtitle.Bounds = new Rectangle(Dp(2), Dp(38), textWidth, Dp(18));
            };
        }

        private void BuildCommandBar()
        {
            _fluentCommands = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, Dp(8)),
                Margin = new Padding(0)
            };

            var more = new FluentButton { Text = "More", Glyph = FluentIcons.More, IconOnly = true, AutoSize = true };
            _fluentToolTip.SetToolTip(more, "More");
            _fluentMoreMenu = FluentMenus.CreateMirror(() => menuStrip.Items.Cast<ToolStripItem>());
            more.Click += (sender, args) => FluentMenus.ShowBelow(_fluentMoreMenu, more);

            FluentSeparator Separator() => new() { Size = new Size(Dp(17), Dp(36)) };

            _fluentCommands.Controls.AddRange(new Control[]
            {
                ProxyButton(toolStripButtonUninstall, FluentIcons.Delete),
                ProxyButton(toolStripButton2, FluentIcons.QuietHours, "Quiet uninstall"),
                ProxyButton(toolStripButtonModify, FluentIcons.Repair),
                Separator(),
                ProxyButton(toolStripButtonSelAll, FluentIcons.SelectAll, iconOnly: true),
                ProxyButton(toolStripButtonSelInv, FluentIcons.Switch, iconOnly: true),
                ProxyButton(toolStripButtonSelNone, FluentIcons.ClearSelection, iconOnly: true),
                Separator(),
                ProxyButton(toolStripButtonTarget, FluentIcons.Location, "Target an app…"),
                ProxyButton(toolStripButtonProperties, FluentIcons.Info),
                more
            });
        }

        private void BuildChips()
        {
            _fluentChips = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, Dp(12))
            };

            FluentButton Chip(string text, Expression<Func<Settings, bool>> setting)
            {
                var chip = new FluentButton
                {
                    Text = text,
                    ButtonStyle = FluentButtonStyle.Chip,
                    AutoSize = true,
                    Margin = new Padding(0, 0, Dp(8), Dp(4))
                };
                var getter = setting.Compile();
                var property = (System.Reflection.PropertyInfo)((MemberExpression)setting.Body).Member;
                chip.Click += (sender, args) =>
                    property.SetValue(_setMan.Selected.Settings, !getter(_setMan.Selected.Settings));
                _setMan.Selected.Subscribe((sender, args) => chip.Checked = args.NewValue, setting, this);
                return chip;
            }

            _fluentAdvancedChip = new FluentButton
            {
                Text = "Advanced filters",
                Glyph = FluentIcons.List,
                ButtonStyle = FluentButtonStyle.Chip,
                AutoSize = true,
                Margin = new Padding(0, 0, Dp(8), Dp(4))
            };
            _fluentAdvancedChip.Click += (sender, args) =>
            {
                if (!IsAdvancedFilteringEnabled)
                    buttonAdvFiltering_Click(this, EventArgs.Empty);
            };

            _fluentChips.Controls.AddRange(new Control[]
            {
                Chip("Hide Microsoft", x => x.FilterHideMicrosoft),
                Chip("System components", x => x.FilterShowSystemComponents),
                Chip("Protected", x => x.FilterShowProtected),
                Chip("Updates", x => x.FilterShowUpdates),
                Chip("Store apps", x => x.FilterShowStoreApps),
                _fluentAdvancedChip
            });
        }

        private void BuildSelectionBar()
        {
            _fluentSelectionHost = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = Dp(12 + 60),
                Padding = new Padding(0, Dp(12), 0, 0),
                Visible = false
            };

            _fluentSelectionBar = new FluentCard
            {
                Dock = DockStyle.Fill,
                FillGetter = p => p.CardRaised,
                OuterGetter = p => p.Layer,
                DesignRadius = 10
            };

            _fluentSelectionCount = new FluentLabel { Font = FluentFonts.BodyStrong, AutoSize = true };
            _fluentSelectionDetails = new FluentLabel { Font = FluentFonts.Small, ForeGetter = p => p.TextSecondary, AutoSize = false };
            _fluentQuietWherePossible = new FluentButton
            {
                Text = "Quiet where possible",
                ButtonStyle = FluentButtonStyle.CheckBox,
                Checked = true,
                AutoSize = true
            };
            _fluentToolTip.SetToolTip(_fluentQuietWherePossible,
                "Uninstall without the apps' own wizards when they allow it");
            _fluentSelectionClear = new FluentButton { Text = "Clear", AutoSize = true };
            _fluentSelectionClear.Click += (sender, args) => _listView.DeselectAllItems(this, EventArgs.Empty);
            _fluentSelectionUninstall = new FluentButton
            {
                Text = "Uninstall",
                Glyph = FluentIcons.Delete,
                ButtonStyle = FluentButtonStyle.Accent,
                Font = FluentFonts.BodyStrong,
                AutoSize = true
            };
            _fluentSelectionUninstall.Click += (sender, args) =>
            {
                if (_fluentQuietWherePossible.Checked) RunQuietUninstall(this, EventArgs.Empty);
                else RunLoudUninstall(this, EventArgs.Empty);
            };

            _fluentSelectionBar.Controls.AddRange(new Control[]
            {
                _fluentSelectionCount, _fluentSelectionDetails, _fluentQuietWherePossible, _fluentSelectionClear, _fluentSelectionUninstall
            });
            _fluentSelectionBar.Layout += (sender, args) =>
            {
                var bar = _fluentSelectionBar.ClientSize;
                var x = bar.Width - Dp(12);
                foreach (var control in new Control[] { _fluentSelectionUninstall, _fluentSelectionClear, _fluentQuietWherePossible })
                {
                    var size = control.GetPreferredSize(Size.Empty);
                    x -= size.Width;
                    control.Bounds = new Rectangle(x, (bar.Height - size.Height) / 2, size.Width, size.Height);
                    x -= Dp(control == _fluentQuietWherePossible ? 16 : 8);
                }

                var countSize = _fluentSelectionCount.GetPreferredSize(Size.Empty);
                _fluentSelectionCount.Bounds = new Rectangle(Dp(20), (bar.Height - countSize.Height) / 2, countSize.Width, countSize.Height);
                var detailsLeft = _fluentSelectionCount.Right + Dp(4);
                _fluentSelectionDetails.Bounds = new Rectangle(detailsLeft, (bar.Height - countSize.Height) / 2,
                    Math.Max(0, x - detailsLeft), countSize.Height);
            };

            _fluentSelectionHost.Controls.Add(_fluentSelectionBar);
        }

        private void BuildSizeMap()
        {
            var mapPanel = splitContainerListAndMap.Panel2;
            mapPanel.Padding = new Padding(0, Dp(12), 0, 0);

            _fluentMapHeader = new Panel { Dock = DockStyle.Top, Height = Dp(38) };
            var title = new FluentLabel { Text = "Size map", Font = FluentFonts.BodyStrong, AutoSize = true };
            _fluentMapSummary = new FluentLabel { Font = FluentFonts.Small, ForeGetter = p => p.TextSecondary, AutoSize = false };
            var hide = new FluentButton { Text = "Hide size map", Glyph = FluentIcons.ChevronDown, IconOnly = true, DesignHeight = 28 };
            hide.Click += (sender, args) => _setMan.Selected.Settings.ShowTreeMap = false;
            _fluentToolTip.SetToolTip(hide, "Hide size map");
            _fluentMapHeader.Controls.AddRange(new Control[] { title, _fluentMapSummary, hide });
            _fluentMapHeader.Layout += (sender, args) =>
            {
                var h = _fluentMapHeader.Height - Dp(10);
                var titleSize = title.GetPreferredSize(Size.Empty);
                title.Location = new Point(0, (h - titleSize.Height) / 2);
                hide.Size = new Size(Dp(32), Dp(28));
                hide.Location = new Point(_fluentMapHeader.Width - hide.Width, (h - hide.Height) / 2);
                _fluentMapSummary.Bounds = new Rectangle(title.Right + Dp(12), title.Top + 1,
                    Math.Max(0, hide.Left - title.Right - Dp(24)), titleSize.Height);
            };

            _fluentMapLegend = new FluentLegend { Dock = DockStyle.Bottom, Height = Dp(28) };
            _fluentMapLegend.Add(p => p.Accent, "Selected");
            _fluentMapLegend.Add(p => p.Verified.Fill, "Verified certificate");
            _fluentMapLegend.Add(p => p.Unverified.Fill, "Unverified certificate");
            _fluentMapLegend.Add(p => p.StoreApp.Fill, "Store app");
            _fluentMapLegend.Add(p => p.WindowsFeature.Fill, "Windows feature");
            _fluentMapLegend.Add(p => p.Unregistered.Fill, "Unregistered");
            _fluentMapLegend.Add(p => p.Invalid.Fill, "Missing uninstaller");
            _fluentMapLegend.Add(p => p.NoCertificate.Fill, "No certificate");

            mapPanel.Controls.Add(_fluentMapHeader);
            mapPanel.Controls.Add(_fluentMapLegend);
            mapPanel.Controls.SetChildIndex(treeMap1, 0);
            mapPanel.Controls.SetChildIndex(_fluentMapLegend, 1);
            mapPanel.Controls.SetChildIndex(_fluentMapHeader, 2);
            treeMap1.Dock = DockStyle.Fill;

            treeMap1.CustomPainter = (g, bounds, rectangles, selected) =>
                FluentTreeMapPainter.Paint(treeMap1, g, bounds, rectangles, selected);
        }

        private void SetupFluentList()
        {
            var olv = uninstallerObjectListView;
            olv.BorderStyle = BorderStyle.None;
            olv.HeaderMinimumHeight = Dp(36);
            olv.Font = FluentFonts.Small;
            olv.DefaultRenderer = new FluentCellRenderer();

            olvColumnDisplayName.Renderer = new AppNameRenderer();
            olvColumnSize.Renderer = new SizeBarRenderer(() => _fluentLargestSize);
            olvColumnUninstallerKind.Renderer = new TypePillRenderer();
            olvColumnUninstallerKind.Text = "Type";
            olvColumnIntegrity.Renderer = new StatusPillRenderer();
            olvColumnIntegrity.Text = "Status";
            olvColumnDisplayName.FillsFreeSpace = true;

            ApplyFluentDensity();
        }

        /// <summary>
        ///     Row height, columns and size map room for the chosen density. Comfortable is the design's two-line row;
        ///     compact is one line per app with the publisher in a column of its own and a taller size map.
        /// </summary>
        private void ApplyFluentDensity()
        {
            var olv = uninstallerObjectListView;
            var compact = ThemeManager.IsCompact;
            olv.RowHeight = Dp(compact ? 36 : 48);

            // The design's columns; the rest stay one right-click away in the column header menu
            var shown = compact
                ? new[]
                {
                    olvColumnDisplayName, olvColumnPublisher, olvColumnDisplayVersion, olvColumnSize,
                    olvColumnInstallDate, olvColumnUninstallerKind, olvColumnIntegrity
                }
                : new[]
                {
                    olvColumnDisplayName, olvColumnDisplayVersion, olvColumnSize, olvColumnInstallDate,
                    olvColumnUninstallerKind, olvColumnIntegrity
                };
            var widths = compact
                ? new[] { 240, 150, 90, 100, 100, 80, 170 }
                : new[] { 300, 110, 110, 110, 100, 220 };
            foreach (var column in olv.AllColumns)
            {
                var index = Array.IndexOf(shown, column);
                column.IsVisible = index >= 0 || (column == olvColumnRating && _setMan.Selected.Settings.MiscUserRatings);
                if (index >= 0)
                {
                    column.DisplayIndex = index;
                    column.Width = Dp(widths[index]);
                }
            }
            olv.RebuildColumns();
            ApplyFluentMapRoom();
        }

        /// <summary>
        ///     Compact density gives the size map 100 design pixels more. The map keeps its height when the window
        ///     is resized (Panel2 is the fixed one), so moving the splitter by the difference is enough.
        /// </summary>
        private void ApplyFluentMapRoom()
        {
            var split = splitContainerListAndMap;
            if (split.Panel2Collapsed) return;

            var extra = ThemeManager.IsCompact ? Dp(100) : 0;
            if (extra == _fluentMapExtra) return;

            var maximum = split.Height - split.SplitterWidth - split.Panel2MinSize;
            var distance = Math.Clamp(split.SplitterDistance - (extra - _fluentMapExtra), split.Panel1MinSize, Math.Max(split.Panel1MinSize, maximum));
            try
            {
                split.SplitterDistance = distance;
                _fluentMapExtra = extra;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                // Window too small for the move: the next density change or map toggle tries again
                Console.WriteLine(ex);
            }
        }

        private void SetupFluentHotkeys()
        {
            // Ctrl+F and F3 opened the sidebar's search; they now go to the search box in the top bar
            var replaced = globalHotkeys1
                .Where(h => !h.Alt && !h.Shift && ((h.KeyCode == Keys.F && h.Ctrl) || (h.KeyCode == Keys.F3 && !h.Ctrl)))
                .ToList();
            foreach (var hotkey in replaced)
                globalHotkeys1.Remove(hotkey);

            globalHotkeys1.Add(new HotkeyEntry(Keys.F, false, true, false, (sender, args) => _fluentSearch.FocusBox(), null));
            globalHotkeys1.Add(new HotkeyEntry(Keys.F3, false, false, false, (sender, args) => _fluentSearch.FocusBox(), null));
        }

        /// <summary>
        ///     The sidebar options without a chip, under More › View.
        /// </summary>
        private void AddViewOptionsMenu()
        {
            var options = new ToolStripMenuItem("View options");

            void Option(string text, Expression<Func<Settings, bool>> setting)
            {
                var item = new ToolStripMenuItem(text);
                _setMan.Selected.BindControl(item, setting, this);
                options.DropDownItems.Add(item);
            }

            Option("Show Windows features", x => x.FilterShowWinFeatures);
            Option("Show tweaks", x => x.FilterShowTweaks);
            Option("Show unregistered apps", x => x.AdvancedDisplayOrphans);
            Option("Use check boxes", x => x.UninstallerListUseCheckboxes);
            Option("Group the list", x => x.UninstallerListUseGroups);
            Option("Highlight special apps", x => x.AdvancedHighlightSpecial);
            Option("Check certificates", x => x.AdvancedTestCertificates);
            Option("Find missing uninstallers", x => x.AdvancedTestInvalid);

            viewToolStripMenuItem.DropDownItems.Insert(0, options);
            viewToolStripMenuItem.DropDownItems.Insert(1, new ToolStripSeparator());
        }

        #endregion

        #region Keeping it current

        private void HookFluentEvents()
        {
            var olv = uninstallerObjectListView;
            olv.SelectionChanged += QueueFluentSelectionUpdate;
            olv.ItemChecked += QueueFluentSelectionUpdate;
            olv.ItemsChanged += (sender, args) => UpdateFluentListSummary();
            _listView.ListRefreshIsRunningChanged += (sender, args) => this.SafeInvoke(() =>
            {
                UpdateFluentCounts();
                UpdateFluentListSummary();
            });

            advancedFilters1.CurrentListChanged += (sender, args) =>
            {
                _fluentAdvancedChip.Checked = IsAdvancedFilteringEnabled;
                _fluentNav.Invalidate();
            };

            // BCU flips every button between system and standard styles with this setting; the theme puts them back
            _setMan.Selected.Subscribe((sender, args) => ThemeManager.ApplyToForm(this), x => x.WindowUseSystemTheme, this);

            foreach (var setting in new Expression<Func<Settings, bool>>[]
                     {
                         x => x.FilterHideMicrosoft, x => x.FilterShowStoreApps, x => x.FilterShowWinFeatures,
                         x => x.FilterShowUpdates, x => x.FilterShowSystemComponents, x => x.FilterShowProtected,
                         x => x.AdvancedDisplayOrphans, x => x.FilterShowTweaks
                     })
                _setMan.Selected.Subscribe((sender, args) => UpdateFluentCounts(), setting, this);

            ThemeManager.PaletteChanged += OnFluentPaletteChanged;
            ThemeManager.DensityChanged += OnFluentDensityChanged;

            // The map may be hidden when the density changes; it takes its room once it is shown again
            _setMan.Selected.Subscribe((sender, args) =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(ApplyFluentMapRoom));
            }, x => x.ShowTreeMap, this);

            // BCU saves the list layout on close; give it back the classic one so Classic opens as it was
            FormClosing += (sender, args) =>
            {
                if (args.Cancel || _classicListState == null) return;
                try
                {
                    uninstallerObjectListView.RestoreState(_classicListState);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Runtime.Serialization.SerializationException)
                {
                    Console.WriteLine(ex);
                }
            };
            FormClosed += (sender, args) =>
            {
                ThemeManager.PaletteChanged -= OnFluentPaletteChanged;
                ThemeManager.DensityChanged -= OnFluentDensityChanged;
            };
        }

        private void OnFluentDensityChanged(object sender, EventArgs e)
        {
            ApplyFluentDensity();
            uninstallerObjectListView.Invalidate();
        }

        private void OnFluentPaletteChanged(object sender, EventArgs e)
        {
            uninstallerObjectListView.Invalidate();
            treeMap1.Invalidate();
        }

        private void QueueFluentSelectionUpdate(object sender, EventArgs e)
        {
            if (!IsHandleCreated)
            {
                UpdateFluentSelection();
                return;
            }

            // Checking all items raises one event per row; one update after the burst is enough
            if (_fluentSelectionQueued) return;
            _fluentSelectionQueued = true;
            BeginInvoke(new Action(() =>
            {
                _fluentSelectionQueued = false;
                UpdateFluentSelection();
            }));
        }

        private void UpdateFluentSelection()
        {
            if (_fluentSelectionBar == null || _listView.CheckIsAppDisposed()) return;

            var selected = _listView.SelectedUninstallers.ToList();
            var count = selected.Count;

            _fluentSelectionHost.Visible = count > 0;
            if (count > 0)
            {
                _fluentSelectionCount.Text = count == 1 ? "1 app selected" : string.Format(CultureInfo.CurrentCulture, "{0:N0} apps selected", count);
                var details = "· " + _listView.GetSelectedSize();
                var startups = selected.Count(x => x.HasStartups);
                if (startups > 0)
                    details += startups == 1 ? " · 1 starts with Windows" : string.Format(CultureInfo.CurrentCulture, " · {0} start with Windows", startups);
                _fluentSelectionDetails.Text = details;
                _fluentSelectionUninstall.Text = count == 1 ? "Uninstall 1 app" : string.Format(CultureInfo.CurrentCulture, "Uninstall {0:N0} apps", count);
                _fluentSelectionBar.PerformLayout();
            }

            _fluentDetails.ShowEntry(GetFluentDetailsEntry());
        }

        /// <summary>
        ///     The row the details pane describes: the highlighted row, or the focused one among several.
        /// </summary>
        private ApplicationUninstallerEntry GetFluentDetailsEntry()
        {
            var rows = uninstallerObjectListView.SelectedObjects.OfType<ApplicationUninstallerEntry>().ToList();
            if (rows.Count == 1) return rows[0];
            if (rows.Count > 1)
                return uninstallerObjectListView.FocusedObject is ApplicationUninstallerEntry focused && rows.Contains(focused) ? focused : rows[0];

            var checkedApps = _listView.SelectedUninstallers.Take(2).ToList();
            return checkedApps.Count == 1 ? checkedApps[0] : null;
        }

        private void UpdateFluentListSummary()
        {
            if (_fluentSubtitle == null || _listView.CheckIsAppDisposed()) return;

            var filtered = _listView.FilteredUninstallers.ToList();
            _fluentLargestSize = filtered.Count == 0 ? 0 : filtered.Max(x => x.EstimatedSize.GetKbSize());
            var size = _listView.GetFilteredSize();

            _fluentSubtitle.Text = string.Format(CultureInfo.CurrentCulture, "{0:N0} apps and components · {1}", filtered.Count, size);
            _fluentMapSummary.Text = string.Format(CultureInfo.CurrentCulture, "{0} across {1:N0} apps · click a block to select its app", size, filtered.Count);
            UpdateFluentCounts();
        }

        #endregion
    }
}

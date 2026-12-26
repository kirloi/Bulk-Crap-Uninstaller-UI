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
    ///     In the Classic theme only the View › Theme menu is added. Every change records how to undo it, so the
    ///     two looks swap while the program runs.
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
        private long _fluentLargestSize;
        private bool _fluentSelectionQueued;
        private int _fluentMapExtra;

        /// <summary>What to run, last change first, to get the classic window back.</summary>
        private readonly Stack<Action> _fluentUndo = new();

        /// <summary>Marks the Fluent layout's setting handlers, so they can be removed without touching BCU's own.</summary>
        private readonly object _fluentTag = new();

        /// <summary>
        ///     Called once, at the end of the constructor.
        /// </summary>
        private void InitializeFluentTheme()
        {
            ThemeManager.Initialize();

            viewToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
            viewToolStripMenuItem.DropDownItems.Add(ThemeManager.CreateThemeMenu());

            if (ThemeManager.IsFluent)
                ThemeManager.ApplyToForm(this);
        }

        /// <summary>Set a value and remember the one it replaces.</summary>
        private void Swap<T>(Func<T> getter, Action<T> setter, T value)
        {
            var old = getter();
            setter(value);
            _fluentUndo.Push(() => setter(old));
        }

        /// <summary>
        ///     Remember which controls a container holds and in which order. Undoing takes the Fluent ones out and
        ///     puts BCU's back in their places.
        /// </summary>
        private void KeepChildren(Control container)
        {
            var children = container.Controls.Cast<Control>().ToList();
            _fluentUndo.Push(() =>
            {
                foreach (var added in container.Controls.Cast<Control>().Except(children).ToList())
                    container.Controls.Remove(added);
                foreach (var child in children.Where(x => x.Parent != container))
                    container.Controls.Add(child);
                for (var i = 0; i < children.Count; i++)
                    container.Controls.SetChildIndex(children[i], i);
            });
        }

        private int Dp(int designPixels) => LogicalToDeviceUnits(designPixels);

        #region IFluentForm

        public void ApplyFluentLayout()
        {
            _classicListState = uninstallerObjectListView.SaveState();
            _fluentUndo.Push(RestoreClassicList);
            _fluentToolTip = new ToolTip(components);

            SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();

            foreach (var container in new[] { this, splitContainer1.Panel2, splitContainerListAndMap.Panel2, statusStrip1.Parent }.Distinct())
                KeepChildren(container);
            HideClassicChrome();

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
            // BCU may be holding the window locked while it loads, by disabling everything directly in it. The menu bar
            // is no longer there to be unlocked, so the bar it sits in takes the lock over.
            var unlocked = menuStrip.Enabled;
            foreach (var bar in new Control[] { _fluentTopBar, _fluentNav, _fluentDetails }) bar.Enabled = unlocked;
            menuStrip.Enabled = true;
            _fluentUndo.Push(() => menuStrip.Enabled = _fluentTopBar.Enabled);

            Swap(() => page.Padding, x => page.Padding = x, new Padding(Dp(28), Dp(20), Dp(28), Dp(16)));

            splitContainer1.Panel2.ResumeLayout(true);
            ResumeLayout(true);

            HookFluentEvents();
            // At start BCU sends every setting once the window loads. Switching later, ask for ours now.
            if (IsHandleCreated)
                _setMan.Selected.SendUpdates(_fluentTag);

            UpdateFluentCounts();
            UpdateFluentListSummary();
            UpdateFluentSelection();
        }

        public void RemoveFluentLayout()
        {
            var added = new Control[]
            {
                _fluentTopBar, _fluentNav, _fluentDetails, _fluentHeader, _fluentCommands, _fluentChips, _fluentSelectionHost,
                _fluentMapHeader, _fluentMapLegend
            };

            SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            _setMan.Selected.RemoveHandlers(_fluentTag);
            while (_fluentUndo.Count > 0)
                _fluentUndo.Pop()();

            foreach (var control in added) control.Dispose();
            _fluentToolTip.Dispose();
            _fluentNavViews.Clear();
            _fluentNav = null;
            _fluentSelectionBar = null;
            _fluentSubtitle = null;
            _classicListState = null;

            // The settings decide which classic bars show, as they do at start
            toolStrip.Visible = _setMan.Selected.Settings.ToolbarsShowToolbar;
            RefreshSidebarVisibility(this, EventArgs.Empty);
            splitContainer1.Panel2.ResumeLayout(true);
            ResumeLayout(true);

            // Once the theme has put the colours back: BCU's system style setting, and the row colours it gives new rows
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || ThemeManager.IsFluent) return;
                _styleController.SetStyles(_setMan.Selected.Settings.WindowUseSystemTheme);
                _listView.RefreshList();
                treeMap1.Invalidate();
            }));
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
            menuStrip.BackColor = p.Window;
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
        ///     The toolbar and settings sidebar give way to the command bar and chips. They stay in the window,
        ///     hidden, because BCU still reads and updates them. The menu bar moves into the top bar, and the
        ///     entries that show or hide the old bars now act on what took their place.
        /// </summary>
        private void HideClassicChrome()
        {
            KeepHidden(toolStrip);
            KeepHidden(settingsSidebarPanel);

            Swap(() => displaySettingsToolStripMenuItem.Text, x => displaySettingsToolStripMenuItem.Text = x, "Show &filters");
            Swap(() => useSystemThemeToolStripMenuItem.Enabled, x => useSystemThemeToolStripMenuItem.Enabled = x, false);
            Swap(() => useSystemThemeToolStripMenuItem.ToolTipText, x => useSystemThemeToolStripMenuItem.ToolTipText = x, "Only changes the Classic look");

            // The size map's legend takes the floating legend's place. An empty region hides the window and lets
            // clicks through while its setting, which Classic shares, stays as the user left it.
            var region = new Region();
            region.MakeEmpty();
            Swap(() => _listLegendWindow.Region, x => _listLegendWindow.Region = x, region);

            Swap(() => listViewPanel.BorderStyle, x => listViewPanel.BorderStyle = x, BorderStyle.None);
        }

        private void KeepHidden(Control control)
        {
            void Hide(object sender, EventArgs args)
            {
                if (control.Visible) control.Visible = false;
            }

            control.Visible = false;
            control.VisibleChanged += Hide;
            _fluentUndo.Push(() => control.VisibleChanged -= Hide);
        }

        private void BuildTopBar()
        {
            _fluentTopBar = new Panel { Dock = DockStyle.Top, Height = Dp(48) };

            // BCU's own menu bar, not a copy: its shortcuts, access keys and states keep working
            Swap(() => menuStrip.Dock, x => menuStrip.Dock = x, DockStyle.None);
            Swap(() => menuStrip.AutoSize, x => menuStrip.AutoSize = x, false);
            Swap(() => menuStrip.CanOverflow, x => menuStrip.CanOverflow = x, true);
            Swap(() => menuStrip.Padding, x => menuStrip.Padding = x, Padding.Empty);
            foreach (ToolStripItem item in menuStrip.Items)
            {
                // Entries that don't fit a narrow window move under a » button instead of being cut off
                Swap(() => item.Overflow, x => item.Overflow = x, ToolStripItemOverflow.AsNeeded);
                Swap(() => item.Padding, x => item.Padding = x, new Padding(Dp(6), Dp(6), Dp(6), Dp(6)));
            }

            _fluentSearch = new FluentSearchBox { Height = Dp(32) };
            _fluentSearch.TextChanged += OnFluentSearchChanged;
            _fluentSearch.SubmitRequested += (sender, args) =>
            {
                if (uninstallerObjectListView.GetItemCount() == 0) return;
                uninstallerObjectListView.Focus();
                if (uninstallerObjectListView.SelectedIndices.Count == 0)
                    uninstallerObjectListView.SelectedIndex = 0;
            };

            _fluentTopBar.Controls.Add(menuStrip);
            _fluentTopBar.Controls.Add(_fluentSearch);
            _fluentTopBar.Layout += (sender, args) =>
            {
                if (menuStrip.Parent != _fluentTopBar) return;

                // The menu takes what it needs and the search box the rest, in the middle when there is room
                var bar = _fluentTopBar.ClientSize;
                var wanted = menuStrip.Items.Cast<ToolStripItem>().Where(x => x.Available).Sum(x => x.GetPreferredSize(Size.Empty).Width + x.Margin.Horizontal) + Dp(4);
                var menuWidth = Math.Max(Dp(80), Math.Min(wanted, bar.Width - Dp(200 + 36)));
                var menuHeight = Dp(34);
                menuStrip.Bounds = new Rectangle(Dp(8), (bar.Height - menuHeight) / 2, menuWidth, menuHeight);

                var free = menuStrip.Right + Dp(16);
                var width = Math.Max(Dp(120), Math.Min(Dp(480), bar.Width - free - Dp(12)));
                var left = Math.Max(free, Math.Min((bar.Width - width) / 2, bar.Width - width - Dp(12)));
                _fluentSearch.Bounds = new Rectangle(left, (bar.Height - Dp(32)) / 2, width, Dp(32));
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
            void Follow(object sender, EventArgs args) => button.Enabled = source.Enabled;
            source.EnabledChanged += Follow;
            _fluentUndo.Push(() => source.EnabledChanged -= Follow);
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
            _setMan.Selected.Subscribe((sender, args) => _fluentSizeMapButton.Checked = args.NewValue, x => x.ShowTreeMap, _fluentTag);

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
                ProxyButton(toolStripButtonProperties, FluentIcons.Info)
            });
            _setMan.Selected.Subscribe((sender, args) => _fluentCommands.Visible = args.NewValue, x => x.ToolbarsShowToolbar, _fluentTag);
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
                _setMan.Selected.Subscribe((sender, args) => chip.Checked = args.NewValue, setting, _fluentTag);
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
            _fluentAdvancedChip.Checked = IsAdvancedFilteringEnabled;
            _setMan.Selected.Subscribe((sender, args) => _fluentChips.Visible = args.NewValue, x => x.ToolbarsShowSettings, _fluentTag);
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
            Swap(() => mapPanel.Padding, x => mapPanel.Padding = x, new Padding(0, Dp(12), 0, 0));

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
            Swap(() => treeMap1.Dock, x => treeMap1.Dock = x, DockStyle.Fill);
            Swap(() => treeMap1.BackColor, x => treeMap1.BackColor = x, treeMap1.BackColor);
            Swap(() => treeMap1.CustomPainter, x => treeMap1.CustomPainter = x, (g, bounds, rectangles, selected) =>
                FluentTreeMapPainter.Paint(treeMap1, g, bounds, rectangles, selected));
            _setMan.Selected.Subscribe((sender, args) => _fluentMapLegend.Visible = args.NewValue, x => x.UninstallerListShowLegend, _fluentTag);
        }

        private void SetupFluentList()
        {
            var olv = uninstallerObjectListView;
            // Before the theme changes any of these, so the values kept are BCU's
            ThemeUndo.Keep(olv, "BorderStyle", "RowHeight", "DefaultRenderer", "Font");
            Swap(() => olv.HeaderMinimumHeight, x => olv.HeaderMinimumHeight = x, Dp(36));
            olv.BorderStyle = BorderStyle.None;
            olv.Font = FluentFonts.Small;
            olv.DefaultRenderer = new FluentCellRenderer();

            void Render(BrightIdeasSoftware.OLVColumn column, BrightIdeasSoftware.IRenderer renderer, string title = null)
            {
                Swap(() => column.Renderer, x => column.Renderer = x, renderer);
                if (title != null) Swap(() => column.Text, x => column.Text = x, title);
            }

            Render(olvColumnDisplayName, new AppNameRenderer());
            Render(olvColumnSize, new SizeBarRenderer(() => _fluentLargestSize));
            Render(olvColumnUninstallerKind, new TypePillRenderer(), "Type");
            Render(olvColumnIntegrity, new StatusPillRenderer(), "Status");
            // BCU shows this column again when its certificate check ends; Fluent has the Status pills for that
            Swap(() => _certificateColumnWasEnabled, x => _certificateColumnWasEnabled = x, false);
            Swap(() => olvColumnDisplayName.FreeSpaceProportion, x => olvColumnDisplayName.FreeSpaceProportion = x, 1);
            foreach (var column in olv.AllColumns)
                Swap(() => column.IsVisible, x => column.IsVisible = x, column.IsVisible);

            ApplyFluentDensity();
        }

        /// <summary>The columns, widths and sort order the list had in Classic.</summary>
        private void RestoreClassicList()
        {
            try
            {
                uninstallerObjectListView.RestoreState(_classicListState);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Runtime.Serialization.SerializationException)
            {
                Console.WriteLine(ex);
            }

            // The layout also holds these two, which BCU's settings decide and may have changed since
            var settings = _setMan.Selected.Settings;
            olvColumnRating.IsVisible = settings.MiscUserRatings;
            uninstallerObjectListView.ShowGroups = settings.UninstallerListUseGroups;
            uninstallerObjectListView.RebuildColumns();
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
            if (!ThemeManager.IsFluent || splitContainerListAndMap.Panel2Collapsed) return;
            SetFluentMapRoom(ThemeManager.IsCompact ? Dp(100) : 0);
        }

        private void SetFluentMapRoom(int extra)
        {
            var split = splitContainerListAndMap;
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
            // Ctrl+F, F3 and the menu's Search opened the sidebar's search; they now go to the search box in the top bar
            void Search(object sender, EventArgs args) => _fluentSearch.FocusBox();
            foreach (var hotkey in globalHotkeys1
                         .Where(h => !h.Alt && !h.Shift && ((h.KeyCode == Keys.F && h.Ctrl) || (h.KeyCode == Keys.F3 && !h.Ctrl))))
                Swap(() => hotkey.EventHandler, x => hotkey.EventHandler = x, Search);

            searchToolStripMenuItem.Click += Search;
            _fluentUndo.Push(() => searchToolStripMenuItem.Click -= Search);
        }

        /// <summary>
        ///     The sidebar options without a chip, under View.
        /// </summary>
        private void AddViewOptionsMenu()
        {
            var options = new ToolStripMenuItem("View options");

            void Option(string text, Expression<Func<Settings, bool>> setting)
            {
                var item = new ToolStripMenuItem(text);
                _setMan.Selected.BindControl(item, setting, _fluentTag);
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

            var line = new ToolStripSeparator();
            viewToolStripMenuItem.DropDownItems.Insert(0, options);
            viewToolStripMenuItem.DropDownItems.Insert(1, line);
            _fluentUndo.Push(() =>
            {
                // Taking an item off its menu before disposing keeps the menu's own list right
                foreach (var item in new ToolStripItem[] { options, line })
                {
                    viewToolStripMenuItem.DropDownItems.Remove(item);
                    item.Dispose();
                }
            });
        }

        #endregion

        #region Keeping it current

        private void HookFluentEvents()
        {
            var olv = uninstallerObjectListView;
            olv.SelectionChanged += QueueFluentSelectionUpdate;
            olv.ItemChecked += QueueFluentSelectionUpdate;
            olv.ItemsChanged += OnFluentItemsChanged;
            _listView.ListRefreshIsRunningChanged += OnFluentListRefresh;
            advancedFilters1.CurrentListChanged += OnFluentFilterListChanged;
            ThemeManager.PaletteChanged += OnFluentPaletteChanged;
            ThemeManager.DensityChanged += OnFluentDensityChanged;
            FormClosing += OnFluentClosing;
            FormClosed += OnFluentClosed;
            Resize += OnFluentResize;
            OnFluentResize(this, EventArgs.Empty);
            _fluentUndo.Push(() =>
            {
                olv.SelectionChanged -= QueueFluentSelectionUpdate;
                olv.ItemChecked -= QueueFluentSelectionUpdate;
                olv.ItemsChanged -= OnFluentItemsChanged;
                _listView.ListRefreshIsRunningChanged -= OnFluentListRefresh;
                advancedFilters1.CurrentListChanged -= OnFluentFilterListChanged;
                ThemeManager.PaletteChanged -= OnFluentPaletteChanged;
                ThemeManager.DensityChanged -= OnFluentDensityChanged;
                FormClosing -= OnFluentClosing;
                FormClosed -= OnFluentClosed;
                Resize -= OnFluentResize;
                if (!splitContainerListAndMap.Panel2Collapsed) SetFluentMapRoom(0);
                _fluentMapExtra = 0;
            });

            // BCU flips every button between system and standard styles with this setting; the theme puts them back
            _setMan.Selected.Subscribe((sender, args) =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(() => ThemeManager.ApplyToForm(this)));
            }, x => x.WindowUseSystemTheme, _fluentTag);

            foreach (var setting in new Expression<Func<Settings, bool>>[]
                     {
                         x => x.FilterHideMicrosoft, x => x.FilterShowStoreApps, x => x.FilterShowWinFeatures,
                         x => x.FilterShowUpdates, x => x.FilterShowSystemComponents, x => x.FilterShowProtected,
                         x => x.AdvancedDisplayOrphans, x => x.FilterShowTweaks
                     })
                _setMan.Selected.Subscribe((sender, args) => UpdateFluentCounts(), setting, _fluentTag);

            // The map may be hidden when the density changes; it takes its room once it is shown again
            _setMan.Selected.Subscribe((sender, args) =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(ApplyFluentMapRoom));
            }, x => x.ShowTreeMap, _fluentTag);
        }

        /// <summary>In a narrow window the list needs the room more than the details do.</summary>
        private void OnFluentResize(object sender, EventArgs e)
        {
            if (WindowState != FormWindowState.Minimized) _fluentDetails.Visible = ClientSize.Width >= Dp(1000);
        }

        private void OnFluentItemsChanged(object sender, EventArgs e) => UpdateFluentListSummary();

        private void OnFluentListRefresh(object sender, EventArgs e) => this.SafeInvoke(() =>
        {
            UpdateFluentCounts();
            UpdateFluentListSummary();
        });

        private void OnFluentFilterListChanged(object sender, EventArgs e)
        {
            _fluentAdvancedChip.Checked = IsAdvancedFilteringEnabled;
            _fluentNav.Invalidate();
        }

        /// <summary>BCU saves the list layout on close; give it back the classic one so Classic opens as it was.</summary>
        private void OnFluentClosing(object sender, FormClosingEventArgs e)
        {
            if (!e.Cancel && _classicListState != null) RestoreClassicList();
        }

        private void OnFluentClosed(object sender, FormClosedEventArgs e)
        {
            ThemeManager.PaletteChanged -= OnFluentPaletteChanged;
            ThemeManager.DensityChanged -= OnFluentDensityChanged;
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

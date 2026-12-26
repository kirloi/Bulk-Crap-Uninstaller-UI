/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Linq;
using System.Windows.Forms;
using BulkCrapUninstaller.Theming;

namespace BulkCrapUninstaller.Forms
{
    /// <summary>
    ///     Fluent additions to the settings window: the pages are listed at the left, as in Windows 11 Settings,
    ///     in place of the two rows of tabs. The pages are BCU's own.
    /// </summary>
    partial class SettingsWindow : IFluentForm
    {
        private FluentNavPane _fluentNav;

        void IFluentForm.ApplyFluentLayout()
        {
            // By page and not by position, so a page BCU adds later still shows up, with the general icon
            string GlyphOf(TabPage page) => page switch
            {
                _ when page == tabPageInterface => FluentIcons.Display,
                _ when page == tabPageUninstallation => FluentIcons.Delete,
                _ when page == tabPageDetection => FluentIcons.Search,
                _ when page == tabPageExternal => FluentIcons.Console,
                _ when page == tabPageFolders => FluentIcons.Folder,
                _ when page == tabPageMisc => FluentIcons.More,
                _ => FluentIcons.Settings
            };

            var width = LogicalToDeviceUnits(200);
            _fluentNav = new FluentNavPane { Dock = DockStyle.Left, Width = width, AccessibleName = "Settings pages" };
            _fluentNav.SetItems(tabControl.TabPages.Cast<TabPage>().Select(page => new NavItem
            {
                Glyph = GlyphOf(page),
                Text = FluentMenus.StripMnemonic(page.Text),
                Activate = () => tabControl.SelectedTab = page
            }).ToList());

            void ShowCurrent(object sender, EventArgs args)
            {
                if (tabControl.SelectedIndex >= 0) _fluentNav.SetCurrent(_fluentNav.Items[tabControl.SelectedIndex]);
            }

            ShowCurrent(this, EventArgs.Empty);
            tabControl.SelectedIndexChanged += ShowCurrent;

            ((FluentTabPainter)FluentWindowPainter.Attach(tabControl)).HideTabs = true;

            Width += width;
            Left -= width / 2;
            Controls.Add(_fluentNav);
            _fluentNav.SendToBack();

            // The tab control only asks for its page area again when its size changes
            tabControl.Dock = DockStyle.None;
            tabControl.Height -= 1;
            tabControl.Dock = DockStyle.Fill;
        }

        void IFluentForm.ApplyFluentColors(FluentPalette palette)
        {
        }
    }
}

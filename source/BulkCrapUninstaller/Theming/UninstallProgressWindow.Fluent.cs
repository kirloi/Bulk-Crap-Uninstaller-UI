/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System.Windows.Forms;
using BulkCrapUninstaller.Properties;
using BulkCrapUninstaller.Theming;
using Klocman;

namespace BulkCrapUninstaller.Forms
{
    /// <summary>
    ///     Fluent additions to the uninstall progress window: status pills, taller rows, and the
    ///     "Look for leftovers" choice made up front instead of in a question after the queue.
    /// </summary>
    partial class UninstallProgressWindow : IFluentForm
    {
        private FluentButton _fluentLookForLeftovers;
        private ToolTip _fluentToolTip;

        public void ApplyFluentLayout()
        {
            olvColumnStatus.Renderer = new UninstallStatusRenderer();
            objectListView1.RowHeight = LogicalToDeviceUnits(36);
            objectListView1.DefaultRenderer = new FluentCellRenderer();
            objectListView1.GridLines = false;

            // The same setting the question after the queue reads and its "remember" box writes.
            // Ask shows as neither on nor off, and the question still comes.
            _fluentLookForLeftovers = new FluentButton
            {
                Text = "Look for leftovers",
                ButtonStyle = FluentButtonStyle.CheckBox,
                AutoSize = true,
                Margin = new Padding(3, LogicalToDeviceUnits(2), LogicalToDeviceUnits(12), 3),
                Height = LogicalToDeviceUnits(28)
            };
            ShowLeftoverChoice();
            _fluentLookForLeftovers.CheckedChanged += (sender, args) =>
                Settings.Default.MessagesRemoveJunk = _fluentLookForLeftovers.Checked ? YesNoAsk.Yes : YesNoAsk.No;

            _fluentToolTip = new ToolTip(components);
            _fluentToolTip.SetToolTip(_fluentLookForLeftovers,
                "When the queue is done, scan for files and registry keys the apps left behind");

            // The panel flows right to left, so this lands left of "Put the PC to sleep"
            flowLayoutPanel2.Controls.Add(_fluentLookForLeftovers);
        }

        private void ShowLeftoverChoice()
        {
            var choice = Settings.Default.MessagesRemoveJunk;
            _fluentLookForLeftovers.Checked = choice == YesNoAsk.Yes;
            _fluentLookForLeftovers.Indeterminate = choice == YesNoAsk.Ask;
        }

        public void ApplyFluentColors(FluentPalette palette)
        {
        }
    }
}

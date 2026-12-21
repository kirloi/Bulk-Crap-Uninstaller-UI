/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Drawing;
using System.Windows.Forms;
using BulkCrapUninstaller.Properties;
using BulkCrapUninstaller.Theming;
using Klocman;

namespace BulkCrapUninstaller.Forms
{
    /// <summary>
    ///     Fluent additions to the leftover window: a confidence meter, taller rows, and the
    ///     "Back up before deleting" choice shown before deleting instead of asked during it.
    /// </summary>
    partial class JunkRemoveWindow : IFluentForm
    {
        private FluentButton _fluentBackup;
        private ToolTip _fluentToolTip;

        void IFluentForm.ApplyFluentLayout()
        {
            olvColumnSafety.Renderer = new ConfidenceRenderer();
            objectListViewMain.RowHeight = LogicalToDeviceUnits(36);
            objectListViewMain.DefaultRenderer = new FluentCellRenderer();
            objectListViewMain.GridLines = false;

            // BackupLeftovers is the setting the delete step reads. Ask shows as neither on nor off,
            // and the question still comes when deleting registry items.
            _fluentBackup = new FluentButton
            {
                Text = "Back up before deleting",
                ButtonStyle = FluentButtonStyle.CheckBox,
                AutoSize = true,
                Height = LogicalToDeviceUnits(28)
            };
            _fluentBackup.Checked = Settings.Default.BackupLeftovers == YesNoAsk.Yes;
            _fluentBackup.Indeterminate = Settings.Default.BackupLeftovers == YesNoAsk.Ask;
            _fluentBackup.CheckedChanged += (sender, args) =>
                Settings.Default.BackupLeftovers = _fluentBackup.Checked ? YesNoAsk.Yes : YesNoAsk.No;

            _fluentToolTip = new ToolTip(components);
            _fluentToolTip.SetToolTip(_fluentBackup,
                "Save the registry items to a folder before they are deleted, so they can be restored");

            var strip = new Panel { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(36) };
            strip.Controls.Add(_fluentBackup);
            strip.Layout += (sender, args) =>
            {
                var size = _fluentBackup.GetPreferredSize(Size.Empty);
                _fluentBackup.Bounds = new Rectangle(Math.Max(0, strip.Width - size.Width - LogicalToDeviceUnits(4)),
                    (strip.Height - size.Height) / 2, size.Width, size.Height);
            };

            // Between the list and the button row, so it docks just above the buttons
            Controls.Add(strip);
            Controls.SetChildIndex(strip, Controls.GetChildIndex(panel1));
        }

        void IFluentForm.ApplyFluentColors(FluentPalette palette)
        {
            ThemeManager.StyleAccentButton(buttonAccept, palette);
        }
    }
}

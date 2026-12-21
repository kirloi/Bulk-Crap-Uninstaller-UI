/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System.Windows.Forms;
using BulkCrapUninstaller.Theming;

namespace BulkCrapUninstaller.Forms
{
    /// <summary>
    ///     Fluent additions to the uninstall wizard: a step bar in place of the "1 / 5" counter,
    ///     and the accent colour on the button that moves forward. The pages are BCU's own.
    /// </summary>
    partial class BeginUninstallTaskWizard : IFluentForm
    {
        private FluentStepBar _fluentSteps;

        void IFluentForm.ApplyFluentLayout()
        {
            _fluentSteps = new FluentStepBar(new[] { "Related apps", "Order and options", "Close running apps", "Settings", "Ready" })
            {
                Dock = DockStyle.Top,
                Height = LogicalToDeviceUnits(56)
            };

            // At the back of the z-order, so it docks first and spans the whole width
            Controls.Add(_fluentSteps);
            _fluentSteps.SendToBack();

            labelProgress.Visible = false;
            _fluentSteps.Current = tabControl1.SelectedIndex;
            tabControl1.SelectedIndexChanged += (sender, args) => _fluentSteps.Current = tabControl1.SelectedIndex;
        }

        void IFluentForm.ApplyFluentColors(FluentPalette palette)
        {
            ThemeManager.StyleAccentButton(buttonNext, palette);
            ThemeManager.StyleAccentButton(button2, palette);
        }
    }
}

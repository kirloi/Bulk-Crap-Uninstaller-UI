/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Media;
using System.Windows.Forms;
using BulkCrapUninstaller.Theming;
using Klocman.Forms.Tools;
using NativeMessageBox = System.Windows.Forms.MessageBox;

namespace BulkCrapUninstaller
{
    /// <summary>
    ///     Stands in for the WinForms class of the same name inside this project: C# looks in the enclosing
    ///     namespace before the using lines, so BCU's own MessageBox.Show calls land here without an edit to
    ///     any of its files. Classic still gets the Windows message box.
    /// </summary>
    internal static class MessageBox
    {
        public static DialogResult Show(string text) => Show(null, text, string.Empty);

        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1) =>
            Show(null, text, caption, buttons, icon, defaultButton);

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            if (!ThemeManager.IsFluent)
                return NativeMessageBox.Show(owner, text, caption, buttons, icon, defaultButton);

            using var box = new FluentMessageForm(text, caption, buttons, icon, defaultButton);
            return owner is Control { IsDisposed: true } or null ? box.ShowDialog() : box.ShowDialog(owner);
        }
    }
}

namespace BulkCrapUninstaller.Theming
{
    /// <summary>A message in the Fluent style: icon, text, and the buttons on a strip of their own.</summary>
    internal sealed class FluentMessageForm : Form, IFluentForm
    {
        private readonly FluentLabel _icon;
        private readonly Panel _strip;

        public FluentMessageForm(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowIcon = ShowInTaskbar = false;
            KeyPreview = true;
            Text = caption;

            int Dp(int px) => LogicalToDeviceUnits(px);

            var (glyph, color, sound) = Describe(icon);
            _icon = new FluentLabel
            {
                Text = glyph,
                Font = FluentFonts.Icon(28),
                ForeGetter = color,
                AutoSize = false,
                AutoEllipsis = false,
                Visible = glyph != null,
                Bounds = new Rectangle(Dp(24), Dp(24), Dp(36), Dp(36))
            };

            var left = glyph == null ? Dp(24) : Dp(72);
            var message = new FluentLabel
            {
                Text = text,
                Font = FluentFonts.Body,
                AutoSize = true,
                AutoEllipsis = false,
                MaximumSize = new Size(Dp(440), 0),
                Location = new Point(left, Dp(24)),
                AccessibleRole = AccessibleRole.StaticText
            };
            Controls.Add(_icon);
            Controls.Add(message);

            _strip = new Panel { Dock = DockStyle.Bottom, Height = Dp(64) };
            ThemeManager.MarkOwned(_strip);
            Controls.Add(_strip);

            var choices = Choices(buttons).ToList();
            var chosen = Math.Clamp((int)defaultButton >> 8, 0, choices.Count - 1);
            var created = choices.Select((choice, i) => new FluentButton
            {
                Text = FluentMenus.StripMnemonic(choice.Text),
                DialogResult = choice.Result,
                DesignHeight = 32,
                ButtonStyle = i == chosen ? FluentButtonStyle.Accent : FluentButtonStyle.Standard,
                TabIndex = i
            }).ToList();
            foreach (var button in created)
                button.Click += (sender, args) => DialogResult = ((FluentButton)sender).DialogResult;

            var buttonWidth = created.Max(x => Math.Max(Dp(96), x.GetPreferredSize(Size.Empty).Width));
            var stripWidth = created.Count * (buttonWidth + Dp(8)) + Dp(40);
            var textSize = message.GetPreferredSize(new Size(Dp(440), 0));
            ClientSize = new Size(Math.Max(Math.Max(Dp(320), stripWidth), left + textSize.Width + Dp(24)),
                Math.Max(textSize.Height, glyph == null ? 0 : Dp(36)) + Dp(48) + _strip.Height);
            if (glyph != null && textSize.Height < Dp(36))
                message.Top += (Dp(36) - textSize.Height) / 2;

            var x = ClientSize.Width - Dp(24);
            foreach (var button in Enumerable.Reverse(created))
            {
                x -= buttonWidth;
                button.Bounds = new Rectangle(x, Dp(16), buttonWidth, Dp(32));
                x -= Dp(8);
                _strip.Controls.Add(button);
            }

            AcceptButton = created[chosen];
            ActiveControl = created[chosen];
            // As in the Windows message box, Escape and the close button only work when there is a way to say no
            var escape = created.FirstOrDefault(b => b.DialogResult == DialogResult.Cancel) ?? (created.Count == 1 ? created[0] : null);
            CancelButton = escape;
            ControlBox = escape != null;

            Load += (sender, args) =>
            {
                // Without an owner on screen there is nothing to centre on
                if (Owner is not { Visible: true }) CenterToScreen();
                else CenterToParent();
            };
            Shown += (sender, args) => sound?.Play();
            KeyDown += (sender, args) =>
            {
                if (!args.Control || args.KeyCode != Keys.C || string.IsNullOrEmpty(text)) return;
                try
                {
                    Clipboard.SetText(text);
                }
                catch (System.Runtime.InteropServices.ExternalException ex)
                {
                    Console.WriteLine(ex);
                }
            };
        }

        private static (string Glyph, Func<FluentPalette, Color> Color, SystemSound Sound) Describe(MessageBoxIcon icon) => icon switch
        {
            MessageBoxIcon.Error => (FluentIcons.ErrorBadge, p => p.Critical, SystemSounds.Hand),
            MessageBoxIcon.Warning => (FluentIcons.Warning, p => p.Caution, SystemSounds.Exclamation),
            MessageBoxIcon.Question => (FluentIcons.Help, p => p.Info, SystemSounds.Question),
            MessageBoxIcon.Information => (FluentIcons.Info, p => p.Info, SystemSounds.Asterisk),
            _ => (null, p => p.TextPrimary, null)
        };

        private static IEnumerable<(string Text, DialogResult Result)> Choices(MessageBoxButtons buttons)
        {
            switch (buttons)
            {
                case MessageBoxButtons.OKCancel:
                    yield return (Buttons.ButtonOk, DialogResult.OK);
                    yield return (Buttons.ButtonCancel, DialogResult.Cancel);
                    break;
                case MessageBoxButtons.YesNo:
                    yield return (Buttons.ButtonYes, DialogResult.Yes);
                    yield return (Buttons.ButtonNo, DialogResult.No);
                    break;
                case MessageBoxButtons.YesNoCancel:
                    yield return (Buttons.ButtonYes, DialogResult.Yes);
                    yield return (Buttons.ButtonNo, DialogResult.No);
                    yield return (Buttons.ButtonCancel, DialogResult.Cancel);
                    break;
                case MessageBoxButtons.OK:
                    yield return (Buttons.ButtonOk, DialogResult.OK);
                    break;
                default:
                    // BCU uses none of the retry kinds; fail loudly if a later version starts to
                    throw new NotSupportedException("Message box buttons not covered: " + buttons);
            }
        }

        void IFluentForm.ApplyFluentLayout()
        {
        }

        void IFluentForm.ApplyFluentColors(FluentPalette palette)
        {
            _strip.BackColor = palette.Window;
        }
    }
}

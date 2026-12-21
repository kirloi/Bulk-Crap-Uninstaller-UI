/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Copies of BCU's own menus. The copies are rebuilt every time they open and each click runs the
    ///     original item, so BCU keeps deciding what is enabled, checked or visible.
    /// </summary>
    internal static class FluentMenus
    {
        private static readonly MethodInfo OnDropDownShow =
            typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        ///     A menu showing copies of <paramref name="sourceGetter" />'s items, refreshed on every opening.
        /// </summary>
        public static ContextMenuStrip CreateMirror(Func<IEnumerable<ToolStripItem>> sourceGetter)
        {
            var menu = new ContextMenuStrip();
            ThemeManager.MarkOwned(menu);
            menu.Opening += (sender, args) =>
            {
                Fill(menu.Items, sourceGetter());
                args.Cancel = menu.Items.Count == 0;
            };
            return menu;
        }

        /// <summary>
        ///     Shows a menu under a control, the way Windows 11 command bar flyouts open.
        /// </summary>
        public static void ShowBelow(ContextMenuStrip menu, Control anchor)
        {
            menu.Show(anchor, new System.Drawing.Point(0, anchor.Height + 2));
        }

        private static void Fill(ToolStripItemCollection target, IEnumerable<ToolStripItem> source)
        {
            foreach (var old in target.Cast<ToolStripItem>().ToList())
            {
                target.Remove(old);
                old.Dispose();
            }

            var lastWasSeparator = true;
            foreach (var item in source)
            {
                if (!item.Available) continue;

                if (item is ToolStripSeparator)
                {
                    if (lastWasSeparator) continue;
                    target.Add(new ToolStripSeparator());
                    lastWasSeparator = true;
                    continue;
                }

                if (item is not ToolStripMenuItem original) continue;

                target.Add(Copy(original));
                lastWasSeparator = false;
            }

            if (target.Count > 0 && target[target.Count - 1] is ToolStripSeparator trailing)
            {
                target.Remove(trailing);
                trailing.Dispose();
            }
        }

        public static ToolStripMenuItem Copy(ToolStripMenuItem original)
        {
            // BCU updates enabled and checked states in DropDownOpening; run it as if the original opened
            if (original.HasDropDownItems)
                RaiseDropDownOpening(original);

            var copy = new ToolStripMenuItem(original.Text, original.Image)
            {
                Enabled = original.Enabled,
                Checked = original.Checked,
                CheckState = original.CheckState,
                ShortcutKeyDisplayString = original.ShortcutKeyDisplayString ??
                                           (original.ShortcutKeys != Keys.None ? TypeDescriptorShortcut(original.ShortcutKeys) : null),
                ToolTipText = original.ToolTipText,
                ImageScaling = original.ImageScaling
            };

            if (original.HasDropDownItems)
            {
                // A placeholder so the arrow shows; the real items are copied when the submenu opens
                copy.DropDownItems.Add(new ToolStripMenuItem("…"));
                copy.DropDownOpening += (sender, args) =>
                {
                    RaiseDropDownOpening(original);
                    Fill(copy.DropDownItems, original.DropDownItems.Cast<ToolStripItem>().ToList());
                };
            }
            else
            {
                copy.Click += (sender, args) => original.PerformClick();
            }

            return copy;
        }

        public static void RaiseDropDownOpening(ToolStripDropDownItem item)
        {
            try
            {
                OnDropDownShow?.Invoke(item, new object[] { EventArgs.Empty });
            }
            catch (TargetInvocationException ex)
            {
                Console.WriteLine(ex.InnerException ?? ex);
            }
        }

        private static string TypeDescriptorShortcut(Keys keys)
        {
            return new KeysConverter().ConvertToString(keys);
        }

        public static string StripMnemonic(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Replace("&&", "\u0001").Replace("&", string.Empty).Replace("\u0001", "&");
        }
    }
}

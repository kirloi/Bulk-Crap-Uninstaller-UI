/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Remembers how BCU's own controls looked before the Fluent theme touched them, so switching to
    ///     Classic puts every value back without restarting. Closed windows drop out by themselves: nothing
    ///     here keeps a control alive.
    /// </summary>
    internal static class ThemeUndo
    {
        private sealed class Record
        {
            public readonly HashSet<string> Known = new();
            public readonly List<Action> Restore = new();
        }

        private static readonly ConditionalWeakTable<object, Record> Records = new();
        private static readonly List<WeakReference<object>> Order = new();

        private static Record GetRecord(object target)
        {
            if (Records.TryGetValue(target, out var record)) return record;
            record = new Record();
            Records.Add(target, record);
            // Dialogs come and go; drop the entries of the closed ones now and then
            if (Order.Count > 512 && Order.Count % 256 == 0)
                Order.RemoveAll(x => !x.TryGetTarget(out _));
            Order.Add(new WeakReference<object>(target));
            return record;
        }

        /// <summary>
        ///     Keep the current value of these properties. Only the first call per property counts, so calling it
        ///     again after a palette change never records a themed value. Values are put back in the order given.
        /// </summary>
        public static void Keep(object target, params string[] properties)
        {
            var record = GetRecord(target);
            PropertyDescriptorCollection descriptors = null;
            foreach (var name in properties)
            {
                if (!record.Known.Add(name)) continue;

                descriptors ??= TypeDescriptor.GetProperties(target);
                var property = descriptors[name];
                if (property == null) continue;

                // A colour or font that comes from the parent must go back to inheriting, not to a fixed copy
                var inherits = name is "BackColor" or "ForeColor" or "Font" && !property.ShouldSerializeValue(target);
                var value = property.GetValue(target);
                record.Restore.Add(() =>
                {
                    if (inherits) property.ResetValue(target);
                    else property.SetValue(target, value);
                });
            }
        }

        /// <summary>Keep something that is not a plain property. <paramref name="name" /> makes it run once.</summary>
        public static void Keep(object target, string name, Action restore)
        {
            var record = GetRecord(target);
            if (record.Known.Add(name))
                record.Restore.Add(restore);
        }

        public static void RestoreAll()
        {
            foreach (var reference in Order)
            {
                if (!reference.TryGetTarget(out var target) || !Records.TryGetValue(target, out var record)) continue;
                if (target is System.Windows.Forms.Control { IsDisposed: true }) continue;

                foreach (var restore in record.Restore)
                {
                    try
                    {
                        restore();
                    }
                    catch (Exception ex)
                    {
                        // One stubborn property must not leave the rest of the window half themed
                        Console.WriteLine(ex);
                    }
                }
            }

            Order.Clear();
            Records.Clear();
        }
    }
}

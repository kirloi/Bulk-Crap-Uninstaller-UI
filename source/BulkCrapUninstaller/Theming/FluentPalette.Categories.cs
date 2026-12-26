/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using BulkCrapUninstaller.Functions.ApplicationList;

namespace BulkCrapUninstaller.Theming
{
    // Apart from the rest because the helper programs share the palette but not BCU's application list
    internal sealed partial class FluentPalette
    {
        /// <summary>
        ///     Category colours in the shape BCU's list and treemap code expects.
        /// </summary>
        public ApplicationListColors CategoryFills => new(Verified.Fill, Unverified.Fill, Invalid.Fill,
            Unregistered.Fill, WindowsFeature.Fill, StoreApp.Fill);
    }
}

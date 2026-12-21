/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Accent colour of the Fluent look. System follows the Windows accent colour.
    /// </summary>
    public enum ThemeAccent
    {
        System = 0,
        Blue,
        Green,
        Amber,
        Violet
    }

    /// <summary>
    ///     How much of the app list fits on screen: Comfortable shows name over publisher on tall rows,
    ///     Compact shows one line per app, publisher in its own column, and gives the size map more room.
    /// </summary>
    public enum ThemeDensity
    {
        Comfortable = 0,
        Compact
    }
}

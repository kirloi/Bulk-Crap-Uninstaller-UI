/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

namespace BulkCrapUninstaller.Theming
{
    /// <summary>
    ///     Look of the application. Classic keeps BCU exactly as upstream draws it;
    ///     the other values use the Fluent layout with a light or dark palette.
    /// </summary>
    public enum ThemeMode
    {
        Classic = 0,
        System,
        Light,
        Dark
    }
}

/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

namespace BulkCrapUninstaller.Theming
{
    internal static class FluentMenus
    {
        /// <summary>A menu caption without the &amp; that marks its access key.</summary>
        public static string StripMnemonic(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Replace("&&", "\u0001").Replace("&", string.Empty).Replace("\u0001", "&");
        }
    }
}

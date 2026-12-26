/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using BulkCrapUninstaller.Theming;

namespace BulkCrapUninstaller.Properties
{
    /// <summary>
    ///     Stands in for BCU's settings class in the helper programs, so they can compile the same theme files.
    ///     Reads the look chosen in BCU and never writes: the settings file belongs to BCU, which has it open.
    /// </summary>
    internal sealed class Settings
    {
        public static Settings Default { get; } = Load();

        public ThemeMode UiTheme { get; set; } = ThemeMode.Classic;
        public ThemeAccent UiAccent { get; set; } = ThemeAccent.System;
        public ThemeDensity UiDensity { get; set; } = ThemeDensity.Comfortable;

        public void Save()
        {
        }

        private static Settings Load()
        {
            var settings = new Settings();
            try
            {
                // Same rule as BCU's Program.PrepareSettings: with the launcher, the file is one folder up
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                if (dir.Name.StartsWith("win-", StringComparison.Ordinal) && dir.Parent != null &&
                    File.Exists(Path.Combine(dir.Parent.FullName, "BCUninstaller.exe"))) dir = dir.Parent;

                var file = Path.Combine(dir.FullName, "BCUninstaller.settings");
                if (!File.Exists(file)) return settings;

                var root = XDocument.Load(file).Root;
                settings.UiTheme = Read(root, nameof(UiTheme), settings.UiTheme);
                settings.UiAccent = Read(root, nameof(UiAccent), settings.UiAccent);
                settings.UiDensity = Read(root, nameof(UiDensity), settings.UiDensity);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
            {
                // The look is not worth failing an uninstall for; stay Classic
                Console.WriteLine(ex);
            }
            return settings;
        }

        private static T Read<T>(XElement root, string name, T fallback) where T : struct, Enum =>
            Enum.TryParse(root?.Element(name)?.Value, out T value) && Enum.IsDefined(value) ? value : fallback;
    }
}

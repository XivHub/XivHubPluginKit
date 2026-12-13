using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>The persisted, family-wide UI settings.</summary>
    /// <remarks>Read and written by member name, so a release build that renames members must keep them.</remarks>
    [Serializable]
    public sealed class ThemeSettings
    {
        public int Version { get; set; } = 2;

        /// <summary>Off leaves ImGui's own widgets in the user's Dalamud style; the library's components still draw.</summary>
        public bool Enabled { get; set; } = true;

        public Density Density { get; set; } = Density.Comfortable;

        /// <summary>
        /// How opaque a window's background is, 0.6 to 1. Only the background: cards, tables, the sidebar's
        /// rows and popups stay opaque, so text reads the same over any scene.
        /// </summary>
        public float WindowOpacity { get; set; } = 0.94f;

        /// <summary>Palette overrides by colour name, as hex.</summary>
        public Dictionary<string, string> Palette { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Loads and saves <see cref="ThemeSettings"/> at <c>pluginConfigs/XivHub/ui.json</c>, beside the
    /// plugin config directories rather than inside one: the settings belong to the family, so a change
    /// made in one plugin reaches the others.
    /// </summary>
    public sealed class ThemeStore
    {
        public const string DirName = "XivHub";
        public const string FileName = "ui.json";

        private static readonly JsonSerializerOptions _json = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() },
        };

        private readonly Action<string, Exception?>? _warn;

        public string FilePath { get; }
        public ThemeSettings Settings { get; private set; } = new();

        public ThemeStore(string pluginConfigDirectory, Action<string, Exception?>? warn = null)
        {
            _warn = warn;
            string? parent = Path.GetDirectoryName(pluginConfigDirectory);
            FilePath = parent is null ? string.Empty : Path.Combine(parent, DirName, FileName);
            Load();
        }

        public void Load()
        {
            Settings = Read();
            Palette.SetOverrides(Settings.Palette);
        }

        public void Save()
        {
            Palette.SetOverrides(Settings.Palette);
            if (FilePath.Length == 0)
                return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Settings, _json));
            }
            catch (Exception ex)
            {
                _warn?.Invoke($"Could not write {FilePath}", ex);
            }
        }

        /// <summary>Back to every default.</summary>
        public void Reset()
        {
            Settings = new ThemeSettings();
            Save();
        }

        private ThemeSettings Read()
        {
            if (FilePath.Length == 0 || !File.Exists(FilePath))
                return new ThemeSettings();
            try
            {
                return JsonSerializer.Deserialize<ThemeSettings>(File.ReadAllText(FilePath), _json) ?? new ThemeSettings();
            }
            catch (Exception ex)
            {
                // A malformed file must not stop a plugin loading; use defaults and leave it for the user to repair
                _warn?.Invoke($"Could not read {FilePath}; using defaults", ex);
                return new ThemeSettings();
            }
        }
    }
}

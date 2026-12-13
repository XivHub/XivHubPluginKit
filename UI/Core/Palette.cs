using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Every colour the library draws, once, by name: warm near-black surfaces, a warm gold accent,
    /// four semantic colours and a focus blue. The only place a hex literal lives. A user override
    /// (set through the theme editor, shared by every XivHub plugin) replaces a default by name.
    ///
    /// Gold marks what the user can act on and what is selected; its strength ranks them, and a solid
    /// gold fill belongs to the one primary action in a window. Surfaces sit close in lightness, so
    /// <see cref="Line"/> is what separates them.
    /// </summary>
    public static class Palette
    {
        private static readonly Dictionary<string, string> _defaults = new(StringComparer.OrdinalIgnoreCase)
        {
            // Surfaces, darkest to lightest.
            { "Ground",      "#08080a" },
            { "Window",      "#0b0b0d" },
            { "Sunken",      "#101012" },
            { "Surface",     "#141416" },
            { "Raised",      "#1b1b1f" },
            { "Hover",       "#222227" },
            { "Active",      "#2a2a30" },

            // Lines.
            { "Line",        "#2a2a2f" },
            { "LineStrong",  "#3a3a40" },

            // Text. Placeholder clears 4.5:1 on Window; Faint is for disabled text only.
            { "Text",        "#f1efea" },
            { "Muted",       "#a39f97" },
            { "Placeholder", "#8a857e" },
            { "Faint",       "#75716b" },

            // Accent.
            { "Gold",        "#e8c58f" },
            { "GoldBright",  "#f3dcb6" },
            { "GoldPressed", "#cfa96f" },
            { "GoldInk",     "#17120a" },

            // Meaning.
            { "Good",        "#3ecf8e" },
            { "Warn",        "#f2a65a" },
            { "Bad",         "#f08a7b" },
            { "Info",        "#9fb7ff" },
            { "Focus",       "#9fb7ff" },
        };

        private static Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Vector4> _cache = new(StringComparer.OrdinalIgnoreCase);

        public static Vector4 Ground => Get("Ground");
        public static Vector4 Window => Get("Window");
        public static Vector4 Sunken => Get("Sunken");
        public static Vector4 Surface => Get("Surface");
        public static Vector4 Raised => Get("Raised");
        public static Vector4 Hover => Get("Hover");
        public static Vector4 Active => Get("Active");
        public static Vector4 Line => Get("Line");
        public static Vector4 LineStrong => Get("LineStrong");
        public static Vector4 Text => Get("Text");
        public static Vector4 Muted => Get("Muted");
        public static Vector4 Placeholder => Get("Placeholder");
        public static Vector4 Faint => Get("Faint");
        public static Vector4 Gold => Get("Gold");
        public static Vector4 GoldBright => Get("GoldBright");
        public static Vector4 GoldPressed => Get("GoldPressed");
        public static Vector4 GoldInk => Get("GoldInk");
        public static Vector4 Good => Get("Good");
        public static Vector4 Warn => Get("Warn");
        public static Vector4 Bad => Get("Bad");
        public static Vector4 Info => Get("Info");
        public static Vector4 Focus => Get("Focus");

        /// <summary>The colour a <see cref="Tone"/> draws in.</summary>
        public static Vector4 Of(Tone tone) => tone switch
        {
            Tone.Muted => Muted,
            Tone.Good => Good,
            Tone.Warn => Warn,
            Tone.Bad => Bad,
            Tone.Info => Info,
            Tone.Gold => Gold,
            _ => Text,
        };

        /// <summary>Every colour name, for the theme editor.</summary>
        public static IEnumerable<string> Names => _defaults.Keys;

        public static string DefaultHex(string name) => _defaults.TryGetValue(name, out var hex) ? hex : "#ff00ff";

        /// <summary>Replace the user overrides (by colour name) and drop the parsed cache.</summary>
        public static void SetOverrides(IReadOnlyDictionary<string, string>? overrides)
        {
            _overrides = overrides is null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(overrides, StringComparer.OrdinalIgnoreCase);
            _cache.Clear();
        }

        /// <summary>
        /// The colour for <paramref name="name"/>, override first. An unknown name is magenta, not an
        /// exception: a throw mid-draw takes the whole window down, and magenta is hard to miss in review.
        /// </summary>
        public static Vector4 Get(string name)
        {
            if (_cache.TryGetValue(name, out var cached))
                return cached;
            string hex = _overrides.TryGetValue(name, out var over) ? over : DefaultHex(name);
            var value = TryParseHex(hex, out var parsed) ? parsed : new Vector4(1f, 0f, 1f, 1f);
            _cache[name] = value;
            return value;
        }

        /// <summary><c>#rgb</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c>, hash optional; alpha defaults to opaque.</summary>
        public static bool TryParseHex(string? hex, out Vector4 rgba)
        {
            rgba = default;
            if (string.IsNullOrWhiteSpace(hex))
                return false;
            var s = hex.Trim().TrimStart('#');
            if (s.Length == 3)
                s = string.Concat(s[0], s[0], s[1], s[1], s[2], s[2]);
            if (s.Length != 6 && s.Length != 8)
                return false;
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint packed))
                return false;
            if (s.Length == 6)
                packed = (packed << 8) | 0xFF;
            rgba = new Vector4(((packed >> 24) & 0xFF) / 255f, ((packed >> 16) & 0xFF) / 255f,
                ((packed >> 8) & 0xFF) / 255f, (packed & 0xFF) / 255f);
            return true;
        }

        public static string ToHex(Vector4 rgba)
        {
            static int B(float f) => Math.Clamp((int)MathF.Round(f * 255f), 0, 255);
            return $"#{B(rgba.X):x2}{B(rgba.Y):x2}{B(rgba.Z):x2}{B(rgba.W):x2}";
        }
    }
}

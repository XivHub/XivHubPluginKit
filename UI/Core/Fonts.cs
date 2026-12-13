using System;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// The title faces: the game's own Jupiter serif, loaded from the client through Dalamud's font
    /// atlas, so nothing is embedded in the plugin. Titles use it only when every character is ASCII
    /// or a typographic quote or dash, the glyphs Jupiter is known to carry; any other text, and every
    /// title before the atlas has built, falls back to the body font.
    /// </summary>
    public static class Fonts
    {
        private static IFontHandle? _title;
        private static IFontHandle? _display;
        private static IFontHandle? _figure;

        /// <summary>Load the title fonts. Call once at plugin start; dispose with <see cref="Dispose"/>.</summary>
        public static void Init(IUiBuilder ui)
        {
            Dispose();
            _title = ui.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Jupiter20));
            _display = ui.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Jupiter23));
            _figure = ui.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Axis18));
        }

        public static void Dispose()
        {
            _title?.Dispose();
            _display?.Dispose();
            _figure?.Dispose();
            _title = null;
            _display = null;
            _figure = null;
        }

        /// <summary>Pushes the section-title face (Jupiter 20) when it can draw <paramref name="text"/>; dispose to pop.</summary>
        public static IDisposable? Title(string text) => Push(_title, text);

        /// <summary>Pushes the page-title face (Jupiter 23) when it can draw <paramref name="text"/>; dispose to pop.</summary>
        public static IDisposable? Display(string text) => Push(_display, text);

        /// <summary>
        /// Pushes the figure face (the game's Axis at 18) for a large number; dispose to pop. Jupiter's
        /// old-style figures sit at mixed heights and read badly as data, so stat values use this instead.
        /// </summary>
        public static IDisposable? Figure() => _figure is { Available: true } f ? f.Push() : null;

        private static IDisposable? Push(IFontHandle? handle, string text)
        {
            if (handle is null || !handle.Available || !IsLatin(text))
                return null;
            return handle.Push();
        }

        private static bool IsLatin(string text)
        {
            foreach (char c in text)
            {
                if (c is (< ' ' or > '~') and not ('–' or '—' or '‘' or '’' or '“' or '”'))
                    return false;
            }
            return true;
        }
    }
}

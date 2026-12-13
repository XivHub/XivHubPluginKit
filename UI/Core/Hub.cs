using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace XivHubPluginKit.UI;

/// <summary>
/// The XivHub UI library. One static class spread over the files under <c>UI/</c>, which a plugin
/// links with a single wildcard (<c>UI\**\*.cs</c>), so adding a file never breaks a plugin.
///
/// <list type="bullet">
/// <item><c>UI/Core</c>: palette, tokens, theme push, fonts, animation, interaction and draw primitives.</item>
/// <item><c>UI/Components</c>: the widgets, each built on <see cref="Interact"/> and the tokens.</item>
/// </list>
///
/// Design rules, component reference and the recipe for adding a component: <c>UI/STYLE-GUIDE.md</c>.
/// </summary>
public static partial class Hub
{
    /// <summary>What a coloured element means. Each tone maps to one palette colour (<see cref="Palette.Of"/>).</summary>
    public enum Tone
    {
        /// <summary>Body text.</summary>
        Default,
        /// <summary>Secondary text: captions, units, metadata.</summary>
        Muted,
        /// <summary>A realised gain: repriced, bought, cheapest.</summary>
        Good,
        /// <summary>Reversible caution: held at the floor, price rising.</summary>
        Warn,
        /// <summary>A failure that already happened.</summary>
        Bad,
        /// <summary>Inert reference: skipped, already in your bags, an id.</summary>
        Info,
        /// <summary>The accent, for a version pill or a "new" marker. Never a status.</summary>
        Gold,
    }

    private static ThemeStore? _store;

    /// <summary>The plugin's warning sink from <see cref="Init"/>, for misuse a developer should see in /xllog.</summary>
    private static Action<string, Exception?>? _warn;

    /// <summary>
    /// Wire the library to a plugin: load the shared theme settings and the title fonts. Call once in
    /// the plugin constructor, and <see cref="Dispose"/> in the plugin's Dispose.
    /// </summary>
    /// <param name="pluginConfigDirectory"><c>IDalamudPluginInterface.GetPluginConfigDirectory()</c>; only its parent is used.</param>
    /// <param name="warn">Where to report an unreadable settings file; the library never throws at the caller.</param>
    public static void Init(IUiBuilder ui, string pluginConfigDirectory, Action<string, Exception?>? warn = null)
    {
        _store = new ThemeStore(pluginConfigDirectory, warn);
        _warn = warn;
        Fonts.Init(ui);
    }

    public static void Dispose()
    {
        Fonts.Dispose();
        _store = null;
        _warn = null;
    }

    /// <summary>The shared settings, for the settings editor. Null before <see cref="Init"/>.</summary>
    public static ThemeStore? Store => _store;

    // --- scale ---------------------------------------------------------------------

    public static float Px(float v) => v * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
    public static Vector2 Px(float x, float y) => new(Px(x), Px(y));

    // --- colour maths --------------------------------------------------------------

    public static uint U32(Vector4 c) => ImGui.GetColorU32(c);
    public static Vector4 Alpha(Vector4 c, float a) => new(c.X, c.Y, c.Z, a);
    public static Vector4 Lerp(Vector4 a, Vector4 b, float t) => Vector4.Lerp(a, b, Math.Clamp(t, 0f, 1f));

    /// <summary><paramref name="tint"/> at <paramref name="alpha"/> laid over the opaque <paramref name="ground"/>.</summary>
    public static Vector4 Over(Vector4 ground, Vector4 tint, float alpha)
        => Lerp(ground, tint, alpha * tint.W) with { W = 1f };

    /// <summary>The visible part of an ImGui label: everything before <c>##</c>.</summary>
    internal static string Visible(string label)
    {
        int split = label.IndexOf("##", StringComparison.Ordinal);
        return split >= 0 ? label[..split] : label;
    }
}

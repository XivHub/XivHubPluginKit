using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    private static readonly string[] _densityNames = ["Comfortable", "Compact", "Dense"];

    /// <summary>
    /// The shared UI settings, for a plugin's settings page: the theme switch, density and palette
    /// overrides. Every XivHub plugin reads the same file, so a change here reaches all of them.
    /// </summary>
    public static void ThemeEditor()
    {
        if (_store is not { } store)
        {
            Text("The UI library is not initialised.", Tone.Bad);
            return;
        }
        var settings = store.Settings;

        bool enabled = settings.Enabled;
        if (Switch("Dress ImGui's own widgets in the XivHub theme", ref enabled))
        {
            settings.Enabled = enabled;
            store.Save();
        }
        Hint("Off leaves inputs, combos and scrollbars in your Dalamud style. Shared by every XivHub plugin.");
        ImGui.Dummy(new Vector2(0f, Space.Sm));

        Caption("Window opacity");
        float opacity = settings.WindowOpacity * 100f;
        ImGui.SetNextItemWidth(Px(220f));
        if (ImGui.SliderFloat("##opacity", ref opacity, 60f, 100f, "%.0f%%"))
            settings.WindowOpacity = opacity / 100f;
        if (ImGui.IsItemDeactivatedAfterEdit())
            store.Save();
        Hint("The window background only. Cards, tables and popups stay solid so text stays readable.");
        ImGui.Dummy(new Vector2(0f, Space.Sm));

        Caption("Density");
        int density = (int)settings.Density;
        if (Segmented("density", _densityNames, ref density))
        {
            settings.Density = (Density)density;
            store.Save();
        }
        ImGui.Dummy(new Vector2(0f, Space.Sm));

        using (var fold = Collapsible("palette", "Colours", $"{settings.Palette.Count} changed"))
        {
            if (fold.Open)
                PaletteRows(store);
        }

        ImGui.Dummy(new Vector2(0f, Space.Sm));
        bool check = LayoutCheck;
        if (Switch("Layout check", ref check))
            LayoutCheck = check;
        Hint("Outlines in red what looks wrong: a header wider than its column, a row that wobbles, a settings card "
             + "that stacked. Hover an outline for why. For developers; off again after a restart.");

        ImGui.Dummy(new Vector2(0f, Space.Sm));
        if (Danger("Reset all UI settings"))
            store.Reset();
        Tip($"Settings file: {store.FilePath}");
    }

    private static void PaletteRows(ThemeStore store)
    {
        foreach (var name in Palette.Names.ToArray())
        {
            using var id = ImRaii.PushId(name);
            var colour = Palette.Get(name);
            if (ImGui.ColorEdit4($"##c", ref colour, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaPreviewHalf))
            {
                store.Settings.Palette[name] = Palette.ToHex(colour);
                store.Save();
            }
            ImGui.SameLine(0f, Space.Sm);
            ImGui.AlignTextToFramePadding();
            Inline(name);
            if (store.Settings.Palette.ContainsKey(name))
            {
                ImGui.SameLine(0f, Space.Sm);
                if (SmallButton("Default", ButtonKind.Quiet))
                {
                    store.Settings.Palette.Remove(name);
                    store.Save();
                }
            }
        }
    }
}

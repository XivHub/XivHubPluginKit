using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// The layout check: while on, components outline in red what the lint cannot see: a header or figure
    /// wider than its column, a row whose items resize every frame (a pixel wobble), a settings card whose
    /// controls fell under their text. A developer switch on the theme editor, for this session only. Off, it
    /// costs one boolean test per component.
    /// </summary>
    public static bool LayoutCheck { get; set; }

    /// <summary>Outlines [min, max] in red over everything, with <paramref name="why"/> as its tooltip.</summary>
    internal static void Flag(Vector2 min, Vector2 max, string why)
    {
        var draw = ImGui.GetForegroundDrawList();
        var clipMin = ImGui.GetWindowPos();
        draw.PushClipRect(clipMin, clipMin + ImGui.GetWindowSize(), true);
        draw.AddRect(min, max, U32(Palette.Bad), Radius.Sm, ImDrawFlags.None, Px(2f));
        draw.PopClipRect();
        if (ImGui.IsMouseHoveringRect(min, max) && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem))
            ImGui.SetTooltip("Layout check: " + why);
    }
}

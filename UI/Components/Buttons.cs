using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>How much a button asks for attention, highest first.</summary>
    public enum ButtonKind
    {
        /// <summary>Solid gold pill: the one action a window exists for. One per window.</summary>
        Primary,
        /// <summary>Outlined pill: every other action.</summary>
        Secondary,
        /// <summary>Text only: low-stakes actions beside others (clear filters, cancel).</summary>
        Quiet,
        /// <summary>Red outline: destroys something the user made.</summary>
        Danger,
    }

    public static bool Primary(string label, bool enabled = true, float width = 0f) => Button(label, ButtonKind.Primary, enabled, width);
    public static bool Secondary(string label, bool enabled = true, float width = 0f) => Button(label, ButtonKind.Secondary, enabled, width);
    public static bool Quiet(string label, bool enabled = true, float width = 0f) => Button(label, ButtonKind.Quiet, enabled, width);
    public static bool Danger(string label, bool enabled = true, float width = 0f) => Button(label, ButtonKind.Danger, enabled, width);

    /// <summary>A 22 px button for table rows and toolbars.</summary>
    public static bool SmallButton(string label, ButtonKind kind = ButtonKind.Secondary, bool enabled = true)
        => Button(label, kind, enabled, small: true);

    /// <summary>
    /// A pill button. The label follows ImGui's <c>text##id</c> convention. A disabled button keeps its
    /// place and drops its gold, since faded gold reads as brown. True on the frame it is clicked.
    /// </summary>
    /// <param name="width">0 sizes to the label; otherwise the width in screen pixels.</param>
    public static bool Button(string label, ButtonKind kind = ButtonKind.Secondary, bool enabled = true, float width = 0f, bool small = false)
    {
        string text = Visible(label);
        var textSize = ImGui.CalcTextSize(text);
        float height = small ? MathF.Max(Px(22f), textSize.Y + Px(4f)) : ImGui.GetFrameHeight();
        float padX = small ? Px(10f) : Px(16f);
        var hit = Interact(label, new Vector2(width > 0f ? width : textSize.X + padX * 2f, height), enabled);

        var (fill, edge, ink) = ButtonColors(kind, enabled, hit.HoverT, hit.PressT);
        var draw = ImGui.GetWindowDrawList();
        float r = height / 2f;
        if (kind == ButtonKind.Primary && enabled)
            Draw.Glow(draw, hit.Min, hit.Max, r, Palette.Gold, Px(8f), hit.HoverT * (1f - hit.PressT));
        if (fill.W > 0.001f)
            draw.AddRectFilled(hit.Min, hit.Max, U32(fill), r);
        if (edge.W > 0.001f)
            draw.AddRect(hit.Min, hit.Max, U32(edge), r, ImDrawFlags.None, 1f);
        draw.AddText(hit.Min + (hit.Size - textSize) / 2f, U32(ink), text);

        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, r);
        return hit.Clicked;
    }

    /// <summary>Fill, edge and text colour of a button kind at the given hover and press amounts.</summary>
    private static (Vector4 Fill, Vector4 Edge, Vector4 Ink) ButtonColors(ButtonKind kind, bool enabled, float hover, float press)
    {
        var clear = Vector4.Zero;
        if (!enabled)
        {
            return kind switch
            {
                ButtonKind.Primary => (Palette.Raised, Palette.Line, Palette.Faint),
                ButtonKind.Quiet => (clear, clear, Palette.Faint),
                _ => (clear, Palette.Line, Palette.Faint),
            };
        }

        float active = MathF.Max(hover, press);
        return kind switch
        {
            ButtonKind.Primary => (Lerp(Lerp(Palette.Gold, Palette.GoldBright, hover), Palette.GoldPressed, press), clear, Palette.GoldInk),
            ButtonKind.Quiet => (Alpha(Palette.Text, 0.05f * hover + 0.04f * press), clear, Lerp(Palette.Muted, Palette.Text, active)),
            ButtonKind.Danger => (Alpha(Palette.Bad, 0.10f * hover + 0.08f * press), Lerp(Alpha(Palette.Bad, 0.5f), Palette.Bad, active), Palette.Bad),
            _ => (Alpha(Palette.Gold, 0.06f * hover + 0.08f * press), Lerp(Palette.LineStrong, Palette.Gold, active), Lerp(Palette.Text, Palette.GoldBright, active)),
        };
    }

    /// <summary>A round icon-only button. It always carries a tooltip, since the icon alone does not say what it does.</summary>
    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip, bool enabled = true, Tone tint = Tone.Default)
    {
        float side = ImGui.GetFrameHeight();
        var hit = Interact(id, new Vector2(side), enabled);
        if (hit.Hovered && TipWaited())
            WrappedTooltip(tooltip);

        var draw = ImGui.GetWindowDrawList();
        var colour = Palette.Of(tint);
        if (hit.HoverT > 0.01f)
            draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(colour, 0.07f * hit.HoverT)), side / 2f);
        draw.AddRect(hit.Min, hit.Max, U32(Lerp(Palette.Line, Palette.LineStrong, hit.HoverT)), side / 2f, ImDrawFlags.None, 1f);
        Draw.Icon(draw, icon, hit.Min, hit.Max, enabled ? Lerp(Palette.Muted, colour, hit.HoverT) : Palette.Faint);

        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, side / 2f);
        return hit.Clicked;
    }
}

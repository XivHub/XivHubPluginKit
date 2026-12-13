using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// A notice: a soft tint in the tone's colour with an icon and wrapped text, full width, and optionally
    /// one action at its right ("Use it", "Retry"). True when the action is clicked.
    /// </summary>
    public static bool Notice(Tone tone, string text, string? action = null)
    {
        var colour = Palette.Of(tone);
        var icon = tone switch
        {
            Tone.Bad => FontAwesomeIcon.TimesCircle,
            Tone.Warn => FontAwesomeIcon.ExclamationTriangle,
            Tone.Good => FontAwesomeIcon.CheckCircle,
            _ => FontAwesomeIcon.InfoCircle,
        };
        var pos = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        float padX = Space.Md;
        float padY = Space.Sm + Px(2f);
        float iconSlot = Px(22f);
        float actionW = action != null ? MathF.Max(Px(22f), ImGui.CalcTextSize(Visible(action)).X + Px(20f)) + Space.Sm : 0f;
        float wrap = width - padX * 2f - iconSlot - actionW;
        var textSize = ImGui.CalcTextSize(text, false, wrap);
        var size = new Vector2(width, MathF.Max(textSize.Y, action != null ? Px(22f) : 0f) + padY * 2f);

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + size, U32(Alpha(colour, 0.10f)), Radius.Lg);
        float textY = pos.Y + (size.Y - textSize.Y) / 2f;
        Draw.Icon(draw, icon, new Vector2(pos.X + padX, textY), new Vector2(pos.X + padX + Px(14f), textY + ImGui.GetTextLineHeight()), colour);
        ImGui.SetCursorScreenPos(new Vector2(pos.X + padX + iconSlot, textY));
        using (ImRaii.PushColor(ImGuiCol.Text, Lerp(colour, Palette.Text, 0.35f)))
        using (ImRaii.TextWrapPos(ImGui.GetCursorPosX() + wrap))
            ImGui.TextUnformatted(text);

        bool clicked = false;
        if (action != null)
        {
            float buttonH = MathF.Max(Px(22f), ImGui.GetTextLineHeight() + Px(4f));
            ImGui.SetCursorScreenPos(new Vector2(pos.X + width - padX - actionW + Space.Sm, pos.Y + (size.Y - buttonH) / 2f));
            clicked = SmallButton(action, tone == Tone.Bad ? ButtonKind.Danger : ButtonKind.Secondary);
        }
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(size);
        return clicked;
    }

    /// <summary>
    /// A progress bar, with an optional label at the left and a figure at the right above it. The fill is gold;
    /// a <paramref name="tone"/> other than Default colours it instead, for a bar that is a gauge with a state
    /// (a container nearly full is Warn) rather than work under way.
    /// </summary>
    public static void Progress(float fraction, string? label = null, string? figure = null, Tone tone = Tone.Default)
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (label != null || figure != null)
        {
            var line = ImGui.GetCursorScreenPos();
            ImGui.TextUnformatted(label ?? string.Empty);
            if (figure != null)
            {
                var f = ImGui.CalcTextSize(figure);
                ImGui.GetWindowDrawList().AddText(new Vector2(line.X + width - f.X, line.Y), U32(Palette.Muted), figure);
            }
        }
        var pos = ImGui.GetCursorScreenPos();
        float height = Px(6f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + new Vector2(width, height), U32(Palette.Line), height / 2f);
        float filled = width * Math.Clamp(fraction, 0f, 1f);
        if (filled >= height)
            draw.AddRectFilled(pos, pos + new Vector2(filled, height), U32(tone == Tone.Default ? Palette.Gold : Palette.Of(tone)), height / 2f);
        ImGui.Dummy(new Vector2(width, height));
    }

    /// <summary>A spinning arc for work of unknown length, then an optional muted line saying what it waits for.</summary>
    public static void Spinner(string? text = null)
    {
        float side = ImGui.GetTextLineHeight();
        var pos = ImGui.GetCursorScreenPos();
        var centre = pos + new Vector2(side / 2f);
        float r = side / 2f - Px(1.5f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircle(centre, r, U32(Palette.Line), 0, Px(2.5f));
        float a = (float)(ImGui.GetTime() * 5.0 % (Math.PI * 2));
        draw.PathArcTo(centre, r, a, a + MathF.PI * 0.6f, 12);
        draw.PathStroke(U32(Palette.Gold), ImDrawFlags.None, Px(2.5f));
        ImGui.Dummy(new Vector2(side));
        if (text != null)
        {
            ImGui.SameLine(0f, Space.Sm);
            Inline(text, Tone.Muted);
        }
    }
}

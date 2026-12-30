using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>One entry of a <see cref="Menu"/>. <see cref="Tone.Bad"/> marks a destructive entry.</summary>
    public readonly record struct MenuItem(string Label, Tone Tone = Tone.Default, bool Enabled = true, FontAwesomeIcon Icon = FontAwesomeIcon.None);

    /// <summary>
    /// An icon button that opens a short menu of actions, for the actions a row or card has beyond its
    /// main one. Returns the index of the entry chosen this frame, or -1.
    /// </summary>
    public static int Menu(string id, FontAwesomeIcon icon, string tooltip, IReadOnlyList<MenuItem> items)
    {
        string popup = "##menu" + id;
        if (IconButton(id, icon, tooltip))
            ImGui.OpenPopup(popup);
        var anchor = new Vector2(ImGui.GetItemRectMax().X, ImGui.GetItemRectMax().Y + Px(4f));

        int chosen = -1;
        ImGui.SetNextWindowPos(anchor, ImGuiCond.Appearing, new Vector2(1f, 0f));
        using (ImRaii.PushColor(ImGuiCol.PopupBg, Palette.Raised))
        using (ImRaii.PushColor(ImGuiCol.Border, Palette.LineStrong))
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(Px(4f))))
        using (ImRaii.PushStyle(ImGuiStyleVar.PopupRounding, Radius.Md + Px(2f)))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(0f, Px(1f))))
        {
            if (!ImGui.BeginPopup(popup))
                return -1;

            float width = Px(180f);
            foreach (var item in items)
                width = MathF.Max(width, ImGui.CalcTextSize(item.Label).X + Px(item.Icon == FontAwesomeIcon.None ? 24f : 48f));
            float rowH = RowHeight(28f);
            var draw = ImGui.GetWindowDrawList();
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var row = Interact($"##item{i}", new Vector2(width, rowH), item.Enabled);
                if (row.HoverT > 0.01f)
                    draw.AddRectFilled(row.Min, row.Max, U32(Alpha(item.Tone == Tone.Bad ? Palette.Bad : Palette.Text, 0.07f * row.HoverT)), Radius.Sm + Px(2f));
                var ink = !item.Enabled ? Palette.Faint : item.Tone == Tone.Default ? Palette.Text : Palette.Of(item.Tone);
                float x = row.Min.X + Px(8f);
                if (item.Icon != FontAwesomeIcon.None)
                {
                    Draw.Icon(draw, item.Icon, new Vector2(x, row.Min.Y), new Vector2(x + Px(16f), row.Max.Y), item.Enabled ? Lerp(Palette.Muted, ink, row.HoverT) : Palette.Faint);
                    x += Px(24f);
                }
                draw.AddText(new Vector2(x, row.Min.Y + (rowH - ImGui.GetTextLineHeight()) / 2f), U32(ink), item.Label);
                if (row.Focused)
                    Draw.FocusRing(row.Min, row.Max, Radius.Sm);
                if (row.Clicked)
                {
                    chosen = i;
                    ImGui.CloseCurrentPopup();
                }
            }
            ImGui.EndPopup();
        }
        return chosen;
    }

    /// <summary>
    /// Whether the <see cref="Menu"/> with this id has its list open. A menu shown only on hover (a table
    /// row's) must keep drawing while this is true, or the list closes as the pointer moves into it.
    /// </summary>
    public static bool MenuOpen(string id) => ImGui.IsPopupOpen("##menu" + id);

    private static readonly Dictionary<uint, double> _armed = new();

    /// <summary>How long an armed <see cref="Confirm"/> waits for the second click, in seconds.</summary>
    public const double ConfirmTimeout = 5.0;

    /// <summary>
    /// A button for an action that cannot be undone, asked twice in place: the first click turns it into
    /// "<paramref name="question"/> Yes / Keep", and only Yes returns true. It disarms by itself after
    /// <see cref="ConfirmTimeout"/> seconds. No modal window, so the player keeps their place.
    /// </summary>
    /// <param name="yes">The confirming button's label, for a plugin in another language.</param>
    /// <param name="keep">The other button's label.</param>
    public static bool Confirm(string label, string question, ButtonKind kind = ButtonKind.Danger,
                               string yes = "Yes", string keep = "Keep")
    {
        uint key = ImGui.GetID("##confirm" + label);
        double now = ImGui.GetTime();
        if (_armed.TryGetValue(key, out double at) && now - at > ConfirmTimeout)
            _armed.Remove(key);

        if (!_armed.ContainsKey(key))
        {
            if (Button(label, kind))
                _armed[key] = now;
            return false;
        }

        using var id = ImRaii.PushId(label);
        float frame = ImGui.GetFrameHeight();
        Place(new Vector2(ImGui.CalcTextSize(question).X + Px(160f), frame));
        ImGui.AlignTextToFramePadding();
        Inline(question, kind == ButtonKind.Danger ? Tone.Bad : Tone.Default);
        Next();
        bool confirmed = Button($"{yes}##confirmyes", kind);
        Next(Space.Xs);
        if (Quiet($"{keep}##confirmkeep") || confirmed)
            _armed.Remove(key);
        return confirmed;
    }
}

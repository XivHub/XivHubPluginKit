using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    // --- facts -----------------------------------------------------------------------

    /// <summary>
    /// A list of label and value pairs whose values line up, however long the labels: a run's state, a
    /// target's details, a connection's status. Each <see cref="FactsScope.Row"/> is one pair:
    /// <c>using (var f = Hub.Facts("run")) { f.Row("World", "Lich"); if (f.Custom("State")) Hub.Badge("Running", Hub.Tone.Good); }</c>.
    /// </summary>
    public static FactsScope Facts(string id) => new(id);

    public sealed class FactsScope : IDisposable
    {
        private readonly bool _open;

        internal FactsScope(string id)
        {
            using (ImRaii.PushStyle(ImGuiStyleVar.CellPadding, new Vector2(Space.Sm, Space.Xs)))
                _open = ImGui.BeginTable(id, 2, ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.NoPadOuterX | ImGuiTableFlags.SizingFixedFit);
            if (!_open)
                return;
            ImGui.TableSetupColumn("label", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("value", ImGuiTableColumnFlags.WidthStretch);
        }

        /// <summary>A pair with a text value in a tone.</summary>
        public void Row(string label, string value, Tone tone = Tone.Default)
        {
            if (Custom(label))
                Text(value, tone);
        }

        /// <summary>A pair whose value the caller draws next (a badge, a link, a progress bar). False when clipped.</summary>
        public bool Custom(string label)
        {
            if (!_open)
                return false;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Caption(label);
            return ImGui.TableNextColumn();
        }

        public void Dispose()
        {
            if (_open)
                ImGui.EndTable();
        }
    }

    // --- list items ------------------------------------------------------------------

    /// <summary>
    /// A row in a master list (a library, a plugin list, a queue): a title, an optional muted second
    /// line and an optional badge, full width. Hover lifts it, selection washes it gold. True when clicked.
    /// </summary>
    public static bool ListItem(string id, string title, string? subtitle = null, bool selected = false,
        FontAwesomeIcon icon = FontAwesomeIcon.None, string? badge = null, Tone badgeTone = Tone.Muted)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float height = RowHeight(subtitle != null ? 44f : 32f, subtitle != null ? 2 : 1);
        var hit = Interact(id, new Vector2(width, height));
        float selT = SelectedT(selected);

        var draw = ImGui.GetWindowDrawList();
        if (hit.HoverT * (1f - selT) > 0.01f)
            draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Text, 0.05f * hit.HoverT * (1f - selT))), Radius.Md);
        if (selT > 0.01f)
        {
            draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Gold, 0.09f * selT)), Radius.Md);
            float barH = height * 0.5f;
            float top = hit.Min.Y + (height - barH) / 2f;
            draw.AddRectFilled(new Vector2(hit.Min.X + Px(2f), top), new Vector2(hit.Min.X + Px(5f), top + barH), U32(Alpha(Palette.Gold, selT)), Px(1.5f));
        }

        float x = hit.Min.X + Space.Md;
        if (icon != FontAwesomeIcon.None)
        {
            Draw.Icon(draw, icon, new Vector2(x, hit.Min.Y), new Vector2(x + Px(18f), hit.Max.Y), Lerp(Palette.Muted, Palette.Gold, selT));
            x += Px(18f) + Space.Sm;
        }

        float right = hit.Max.X - Space.Md;
        if (badge != null)
        {
            var b = ImGui.CalcTextSize(badge);
            var bMin = new Vector2(right - b.X - Px(16f), hit.Min.Y + (height - b.Y - Px(2f)) / 2f);
            var colour = Palette.Of(badgeTone);
            draw.AddRectFilled(bMin, bMin + new Vector2(b.X + Px(16f), b.Y + Px(2f)), U32(Alpha(colour, badgeTone is Tone.Muted or Tone.Default ? 0.08f : 0.16f)), (b.Y + Px(2f)) / 2f);
            draw.AddText(bMin + new Vector2(Px(8f), Px(1f)), U32(colour), badge);
            right = bMin.X - Space.Sm;
        }

        float line = ImGui.GetTextLineHeight();
        float textTop = hit.Min.Y + (height - (subtitle != null ? line * 2f + Px(2f) : line)) / 2f;
        draw.PushClipRect(new Vector2(x, hit.Min.Y), new Vector2(right, hit.Max.Y), true);
        draw.AddText(new Vector2(x, textTop), U32(Lerp(Palette.Text, Palette.GoldBright, selT * 0.6f)), title);
        if (subtitle != null)
            draw.AddText(new Vector2(x, textTop + line + Px(2f)), U32(Palette.Muted), subtitle);
        draw.PopClipRect();

        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, Radius.Md);
        return hit.Clicked;
    }

    // --- empty state -----------------------------------------------------------------

    /// <summary>
    /// What a page shows when it has nothing yet: an icon, a title, a line on what would fill it, and an
    /// optional action to fill it. Centred in the width. True when the action is clicked.
    /// </summary>
    public static bool Empty(FontAwesomeIcon icon, string title, string text, string? action = null)
    {
        float width = ImGui.GetContentRegionAvail().X;
        var start = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(width, Space.Lg));

        float iconSide = Px(40f);
        var iconMin = new Vector2(start.X + (width - iconSide) / 2f, ImGui.GetCursorScreenPos().Y);
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircleFilled(iconMin + new Vector2(iconSide / 2f), iconSide / 2f, U32(Palette.Raised));
        Draw.Icon(draw, icon, iconMin, iconMin + new Vector2(iconSide), Palette.Muted);
        ImGui.Dummy(new Vector2(width, iconSide + Space.Sm));

        Centred(title, Palette.Text, Fonts.Title(title));
        float wrap = MathF.Min(width, Px(360f));
        var size = ImGui.CalcTextSize(text, false, wrap);
        ImGui.SetCursorScreenPos(new Vector2(start.X + (width - size.X) / 2f, ImGui.GetCursorScreenPos().Y));
        using (ImRaii.PushColor(ImGuiCol.Text, Palette.Muted))
        using (ImRaii.TextWrapPos(ImGui.GetCursorPosX() + wrap))
            ImGui.TextUnformatted(text);

        bool clicked = false;
        if (action != null)
        {
            ImGui.Dummy(new Vector2(0f, Space.Xs));
            float buttonW = ImGui.CalcTextSize(action).X + Px(32f);
            ImGui.SetCursorScreenPos(new Vector2(start.X + (width - buttonW) / 2f, ImGui.GetCursorScreenPos().Y));
            // Its own id scope: the page's toolbar usually has a button with the same label ("Refresh"), and
            // two widgets sharing an id act as one, so this one would never take a click.
            using (ImRaii.PushId(title))
                clicked = Secondary(action);
        }
        ImGui.Dummy(new Vector2(width, Space.Lg));
        return clicked;
    }

    /// <summary>One line centred in the width, in a pushed font if one is given.</summary>
    private static void Centred(string text, Vector4 colour, IDisposable? font)
    {
        using (font)
        {
            float width = ImGui.GetContentRegionAvail().X;
            float x = ImGui.GetCursorScreenPos().X;
            ImGui.SetCursorScreenPos(new Vector2(x + (width - ImGui.CalcTextSize(text).X) / 2f, ImGui.GetCursorScreenPos().Y));
            using (ImRaii.PushColor(ImGuiCol.Text, colour))
                ImGui.TextUnformatted(text);
        }
    }
}

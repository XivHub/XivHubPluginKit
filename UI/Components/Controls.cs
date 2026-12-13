using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>A pill on/off switch with its label after it. For a setting that takes effect at once. True when it changes.</summary>
    public static bool Switch(string label, ref bool value, bool enabled = true)
    {
        float frame = ImGui.GetFrameHeight();
        float height = MathF.Round(frame * 0.72f);
        Place(new Vector2(height * 1.8f + Space.Sm + ImGui.CalcTextSize(Visible(label)).X, frame));
        var start = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(start + new Vector2(0f, (frame - height) / 2f));
        var hit = Interact("##switch" + label, new Vector2(MathF.Round(height * 1.8f), height), enabled);
        float t = SelectedT(value);

        var draw = ImGui.GetWindowDrawList();
        var track = enabled
            ? Lerp(Lerp(Palette.Line, Palette.LineStrong, hit.HoverT), Lerp(Palette.Gold, Palette.GoldBright, hit.HoverT), t)
            : Lerp(Palette.Raised, Alpha(Palette.Gold, 0.25f), t);
        draw.AddRectFilled(hit.Min, hit.Max, U32(track), height / 2f);
        float knobX = hit.Min.X + height / 2f + (hit.Size.X - height) * t;
        draw.AddCircleFilled(new Vector2(knobX, hit.Min.Y + height / 2f), height / 2f - Px(2f),
            U32(enabled ? Lerp(Palette.Muted, Palette.GoldInk, t) : Palette.LineStrong));
        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, height / 2f);

        if (!Label(label, hit.Clicked, start, enabled))
            return false;
        value = !value;
        return true;
    }

    /// <summary>A checkbox with its label after it. For a choice inside a form or a table row. True when it changes.</summary>
    public static bool Checkbox(string label, ref bool value, bool enabled = true)
    {
        if (!Box(label, value, enabled, round: false))
            return false;
        value = !value;
        return true;
    }

    /// <summary>One option of a radio group. True when it is clicked while not selected; the caller selects it.</summary>
    public static bool Radio(string label, bool selected, bool enabled = true)
        => Box(label, selected, enabled, round: true) && !selected;

    /// <summary>The check box or radio circle and its label. True when either is clicked.</summary>
    private static bool Box(string label, bool on, bool enabled, bool round)
    {
        float frame = ImGui.GetFrameHeight();
        float side = MathF.Round(ImGui.GetTextLineHeight() * 0.95f);
        Place(new Vector2(side + Space.Sm + ImGui.CalcTextSize(Visible(label)).X, frame));
        var start = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(start + new Vector2(0f, (frame - side) / 2f));
        var hit = Interact("##box" + label, new Vector2(side), enabled);
        float t = SelectedT(on);

        var draw = ImGui.GetWindowDrawList();
        float r = round ? side / 2f : Radius.Sm;
        if (round)
        {
            var centre = hit.Min + new Vector2(side / 2f);
            draw.AddCircleFilled(centre, side / 2f, U32(Palette.Raised));
            draw.AddCircle(centre, side / 2f - 0.5f, U32(Lerp(Lerp(Palette.LineStrong, Palette.Gold, hit.HoverT * 0.6f), Palette.Gold, t)), 0, 1f);
            if (t > 0.01f)
                draw.AddCircleFilled(centre, side * 0.25f * t, U32(enabled ? Palette.Gold : Palette.Faint));
        }
        else
        {
            var fill = enabled ? Lerp(Palette.Raised, Palette.Gold, t) : Lerp(Palette.Raised, Alpha(Palette.Gold, 0.25f), t);
            draw.AddRectFilled(hit.Min, hit.Max, U32(fill), r);
            if (t < 0.99f)
                draw.AddRect(hit.Min, hit.Max, U32(Alpha(Lerp(Palette.LineStrong, Palette.Gold, hit.HoverT * 0.6f), 1f - t)), r, ImDrawFlags.None, 1f);
            if (t > 0.01f)
            {
                var a = hit.Min + new Vector2(side * 0.22f, side * 0.52f);
                var b = hit.Min + new Vector2(side * 0.42f, side * 0.72f);
                var c = hit.Min + new Vector2(side * 0.78f, side * 0.30f);
                var ink = U32(Alpha(Palette.GoldInk, t));
                draw.AddLine(a, b, ink, Px(2f));
                draw.AddLine(b, c, ink, Px(2f));
            }
        }
        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, r);

        return Label(label, hit.Clicked, start, enabled);
    }

    /// <summary>
    /// The label after a switch or box, clickable like the control itself, on the row that starts at
    /// <paramref name="rowStart"/>. True when the control or the label was clicked.
    /// </summary>
    private static bool Label(string label, bool controlClicked, Vector2 rowStart, bool enabled)
    {
        bool clicked = controlClicked;
        string text = Visible(label);
        if (text.Length > 0)
        {
            ImGui.SameLine(0f, Space.Sm);
            ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, rowStart.Y));
            ImGui.AlignTextToFramePadding();
            using (ImRaii.PushColor(ImGuiCol.Text, Palette.Faint, !enabled))
                ImGui.TextUnformatted(text);
            if (enabled && ImGui.IsItemHovered())
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            clicked |= enabled && ImGui.IsItemClicked();
        }
        return clicked;
    }

    /// <summary>
    /// A filter chip. Selected is a light fill with bright text, never solid gold: solid gold belongs to
    /// the window's primary action. A negative <paramref name="count"/> draws no count. True when clicked.
    /// </summary>
    public static bool Chip(string label, bool selected, int count = -1)
    {
        string text = Visible(label);
        var textSize = ImGui.CalcTextSize(text);
        float padX = Px(12f);
        float countW = count >= 0 ? Draw.CountPillWidth(count) + Space.Xs : 0f;
        float height = textSize.Y + Px(6f);
        var hit = Interact(label, new Vector2(textSize.X + countW + padX * 2f, height));
        float selT = SelectedT(selected);

        var draw = ImGui.GetWindowDrawList();
        float r = height / 2f;
        if (selT > 0.01f)
            draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Text, 0.12f * selT)), r);
        var edge = Lerp(Lerp(Palette.Line, Alpha(Palette.Gold, 0.6f), hit.HoverT), Palette.LineStrong, selT);
        draw.AddRect(hit.Min, hit.Max, U32(edge), r, ImDrawFlags.None, 1f);
        var textPos = hit.Min + new Vector2(padX, (height - textSize.Y) / 2f);
        draw.AddText(textPos, U32(Lerp(Lerp(Palette.Muted, Palette.GoldBright, hit.HoverT), Palette.Text, selT)), text);
        if (count >= 0)
            Draw.CountPill(draw, textPos + new Vector2(textSize.X + Space.Xs, 0f), count);

        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, r);
        return hit.Clicked;
    }

    /// <summary>A segmented switch between a few views. True on the frame the selection changes.</summary>
    public static bool Segmented(string id, IReadOnlyList<string> options, ref int selected)
    {
        float padX = Px(14f);
        float inner = Px(2f);
        float height = ImGui.GetTextLineHeight() + Px(8f);
        float total = inner * 2f;
        foreach (var option in options)
            total += ImGui.CalcTextSize(option).X + padX * 2f;

        Place(new Vector2(total, height + inner * 2f));
        var pos = ImGui.GetCursorScreenPos();
        var outerMax = pos + new Vector2(total, height + inner * 2f);
        float outerR = (height + inner * 2f) / 2f;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, outerMax, U32(Palette.Raised), outerR);
        draw.AddRect(pos, outerMax, U32(Palette.Line), outerR, ImDrawFlags.None, 1f);

        bool changed = false;
        using var _ = ImRaii.PushId(id);
        float x = pos.X + inner;
        for (int i = 0; i < options.Count; i++)
        {
            var textSize = ImGui.CalcTextSize(options[i]);
            ImGui.SetCursorScreenPos(new Vector2(x, pos.Y + inner));
            var hit = Interact($"##seg{i}", new Vector2(textSize.X + padX * 2f, height));
            if (hit.Clicked && selected != i)
            {
                selected = i;
                changed = true;
            }
            float selT = SelectedT(selected == i);
            if (selT > 0.01f)
                draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Line, selT)), height / 2f);
            draw.AddText(hit.Min + new Vector2(padX, (height - textSize.Y) / 2f), U32(Lerp(Lerp(Palette.Muted, Palette.Text, hit.HoverT), Palette.Text, selT)), options[i]);
            if (hit.Focused)
                Draw.FocusRing(hit.Min, hit.Max, height / 2f);
            x = hit.Max.X;
        }
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(outerMax - pos);
        return changed;
    }

    /// <summary>A pill search field with a magnifier and a gold edge while typing. True when the text changed.</summary>
    public static bool Search(string id, string hint, ref string value, float width, int maxLength = 100)
    {
        float frame = ImGui.GetFrameHeight();
        float iconSlot = Px(26f);
        Place(new Vector2(width, frame));
        var pos = ImGui.GetCursorScreenPos();

        bool changed;
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, frame / 2f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(iconSlot, ImGui.GetStyle().FramePadding.Y)))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Palette.Raised))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Palette.Raised))
        {
            ImGui.SetNextItemWidth(width);
            changed = ImGui.InputTextWithHint(id, hint, ref value, maxLength);
        }

        float focusT = Anim.ForItem(Anim.Focus, ImGui.IsItemActive());
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var draw = ImGui.GetWindowDrawList();
        if (focusT > 0.01f)
        {
            var ring = new Vector2(Px(2f));
            draw.AddRect(min, max, U32(Alpha(Palette.Gold, focusT)), frame / 2f, ImDrawFlags.None, 1f);
            draw.AddRect(min - ring, max + ring, U32(Alpha(Palette.Gold, 0.16f * focusT)), frame / 2f + ring.X, ImDrawFlags.None, Px(3f));
        }
        Draw.Icon(draw, FontAwesomeIcon.Search, pos, pos + new Vector2(iconSlot, frame), Palette.Muted);
        return changed;
    }

    /// <summary>
    /// A form label above the next ImGui field, with an optional "?" and a hint under the field. The field
    /// then fills the width: <c>Hub.Field("Floor"); ImGui.InputInt("##floor", ref floor); Hub.Hint("…");</c>
    /// </summary>
    public static void Field(string label, string? help = null)
    {
        ImGui.Dummy(new Vector2(0f, Space.Xs));
        ImGui.TextUnformatted(label);
        if (help != null)
            HelpMarker(help);
        ImGui.SetNextItemWidth(MathF.Min(ImGui.GetContentRegionAvail().X, Px(FieldWidth)));
    }

    /// <summary>
    /// A dropdown: a field showing the chosen option, and a list under it where the chosen one is gold with a
    /// check. For one choice out of more than four; for two to four, <see cref="Segmented"/> or <see cref="Radio"/>
    /// shows them all at once. True on the frame the selection changes.
    /// </summary>
    /// <param name="width">0 takes the field width (<see cref="FieldWidth"/>, or less in a narrow window).</param>
    public static bool Select(string id, IReadOnlyList<string> options, ref int selected, float width = 0f)
    {
        float frame = ImGui.GetFrameHeight();
        if (width <= 0f)
            width = MathF.Min(ImGui.GetContentRegionAvail().X, Px(FieldWidth));
        string popup = "##selectlist" + id;
        bool open = ImGui.IsPopupOpen(popup);
        var hit = Interact(id, new Vector2(width, frame));
        if (hit.Clicked)
            ImGui.OpenPopup(popup);

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(hit.Min, hit.Max, U32(Lerp(Palette.Raised, Palette.Hover, hit.HoverT)), Radius.Md);
        draw.AddRect(hit.Min, hit.Max, U32(open ? Palette.Gold : Lerp(Palette.Line, Palette.LineStrong, hit.HoverT)), Radius.Md, ImDrawFlags.None, 1f);
        float padX = Px(10f);
        float chevron = Px(12f);
        string current = selected >= 0 && selected < options.Count ? options[selected] : string.Empty;
        var textPos = hit.Min + new Vector2(padX, (frame - ImGui.GetTextLineHeight()) / 2f);
        draw.PushClipRect(hit.Min, new Vector2(hit.Max.X - padX - chevron, hit.Max.Y), true);
        draw.AddText(textPos, U32(Palette.Text), current);
        draw.PopClipRect();
        Draw.Icon(draw, open ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown,
            new Vector2(hit.Max.X - padX - chevron, hit.Min.Y), new Vector2(hit.Max.X - padX, hit.Max.Y), open ? Palette.Gold : Palette.Muted);
        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, Radius.Md);

        bool changed = false;
        ImGui.SetNextWindowPos(new Vector2(hit.Min.X, hit.Max.Y + Px(4f)));
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0f), new Vector2(width, Px(320f)));
        using (ImRaii.PushColor(ImGuiCol.PopupBg, Palette.Raised))
        using (ImRaii.PushColor(ImGuiCol.Border, Palette.LineStrong))
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(Px(4f))))
        using (ImRaii.PushStyle(ImGuiStyleVar.PopupRounding, Radius.Md + Px(2f)))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(0f, Px(1f))))
        {
            if (ImGui.BeginPopup(popup))
            {
                float rowW = ImGui.GetContentRegionAvail().X;
                float rowH = RowHeight(28f);
                var list = ImGui.GetWindowDrawList();
                for (int i = 0; i < options.Count; i++)
                {
                    var row = Interact($"##opt{i}", new Vector2(rowW, rowH));
                    bool isCurrent = i == selected;
                    if (row.HoverT > 0.01f)
                        list.AddRectFilled(row.Min, row.Max, U32(Alpha(Palette.Text, 0.06f * row.HoverT)), Radius.Sm + Px(2f));
                    var ink = isCurrent ? Palette.Gold : Palette.Text;
                    list.AddText(row.Min + new Vector2(Px(8f), (rowH - ImGui.GetTextLineHeight()) / 2f), U32(ink), options[i]);
                    if (isCurrent)
                        Draw.Icon(list, FontAwesomeIcon.Check, new Vector2(row.Max.X - Px(24f), row.Min.Y), new Vector2(row.Max.X - Px(8f), row.Max.Y), Palette.Gold);
                    if (row.Focused)
                        Draw.FocusRing(row.Min, row.Max, Radius.Sm);
                    if (row.Clicked)
                    {
                        changed = selected != i;
                        selected = i;
                        ImGui.CloseCurrentPopup();
                    }
                }
                ImGui.EndPopup();
            }
        }
        return changed;
    }

    /// <summary>The widest a form field gets, unscaled: past this a short value sits in a long empty box.</summary>
    public const float FieldWidth = 420f;

    /// <summary>
    /// A slider on a thin track with a gold grab, and its value after it. Drag or click along the track.
    /// True while the value changes.
    /// </summary>
    /// <param name="format">How the value is written, as for <c>float.ToString</c>; "0" by default.</param>
    public static bool Slider(string id, ref float value, float min, float max, string format = "0", string suffix = "")
    {
        float frame = ImGui.GetFrameHeight();
        float valueW = ImGui.CalcTextSize(max.ToString(format) + suffix).X + Space.Sm;
        float width = MathF.Min(ImGui.GetContentRegionAvail().X, Px(FieldWidth)) - valueW;
        var hit = Interact(id, new Vector2(width, frame));

        bool changed = false;
        if (hit.Held && max > min)
        {
            float grab = Px(7f);
            float t = Math.Clamp((ImGui.GetIO().MousePos.X - hit.Min.X - grab) / MathF.Max(1f, width - grab * 2f), 0f, 1f);
            float next = min + (max - min) * t;
            changed = next != value;
            value = next;
        }

        float frac = max > min ? Math.Clamp((value - min) / (max - min), 0f, 1f) : 0f;
        float r = Px(7f);
        float cy = hit.Min.Y + frame / 2f;
        float x0 = hit.Min.X + r, x1 = hit.Max.X - r;
        float gx = x0 + (x1 - x0) * frac;
        float track = Px(4f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(new Vector2(x0, cy - track / 2f), new Vector2(x1, cy + track / 2f), U32(Palette.Line), track / 2f);
        draw.AddRectFilled(new Vector2(x0, cy - track / 2f), new Vector2(gx, cy + track / 2f), U32(Palette.Gold), track / 2f);
        float ring = MathF.Max(hit.HoverT, hit.PressT);
        if (ring > 0.01f)
            draw.AddCircleFilled(new Vector2(gx, cy), r + Px(3f), U32(Alpha(Palette.Gold, 0.18f * ring)));
        draw.AddCircleFilled(new Vector2(gx, cy), r, U32(Palette.GoldBright));
        if (hit.Focused)
            Draw.FocusRing(new Vector2(gx - r, cy - r), new Vector2(gx + r, cy + r), r);

        ImGui.SameLine(0f, Space.Sm);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(value.ToString(format) + suffix);
        return changed;
    }

    /// <summary>
    /// A titled card of settings, one per row: the setting's name and what it does on the left, its control
    /// on the right, a hairline between rows. Under about 480 px each control goes under its text instead.
    /// <code>
    /// using (var s = Hub.SettingsGroup("repricing", "Repricing"))
    /// {
    ///     if (s.Row("Undercut by 1 gil", "List 1 gil under the cheapest other seller."))
    ///         Hub.Switch("##undercut", ref cfg.Undercut);
    ///     if (s.Row("Floor", "Never list below this share of the NPC price."))
    ///         Hub.Slider("##floor", ref cfg.Floor, 50f, 200f, "0", "%");
    /// }
    /// </code>
    /// </summary>
    /// <param name="controlWidth">Width of the control column, unscaled; a control should fit it.</param>
    public static SettingsScope SettingsGroup(string id, string title, float controlWidth = SettingsControlWidth) => new(id, title, controlWidth);

    /// <summary>The default control column of a <see cref="SettingsGroup"/>, unscaled.</summary>
    public const float SettingsControlWidth = 220f;

    /// <summary>The narrowest a setting's text column gets before the group stacks each control under its text.</summary>
    private const float SettingsTextMin = 260f;

    /// <summary>A settings card's padding on both sides, at the widest density.</summary>
    private const float SettingsCardChrome = 2f * 16f;

    public sealed class SettingsScope : IDisposable
    {
        private readonly IDisposable _card;
        private readonly bool _stacked;
        private readonly bool _table;
        private readonly Vector2 _start;
        private readonly float _width;
        private bool _any;

        /// <summary>The control column's width in screen pixels, for a control that takes a width.</summary>
        public float ControlWidth { get; }

        internal SettingsScope(string id, string title, float controlWidth)
        {
            _start = ImGui.GetCursorScreenPos();
            _width = ImGui.GetContentRegionAvail().X;
            _card = Card("settings" + id);
            Section(title);
            ControlWidth = Px(controlWidth);
            _stacked = ImGui.GetContentRegionAvail().X < ControlWidth + Px(SettingsTextMin);
            if (_stacked)
                return;
            using (ImRaii.PushStyle(ImGuiStyleVar.CellPadding, new Vector2(Space.Md, Space.Sm)))
                _table = ImGui.BeginTable("##settings" + id, 2, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.NoPadOuterX);
            if (!_table)
                return;
            ImGui.TableSetupColumn("text", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("control", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, ControlWidth);
        }

        /// <summary>
        /// Starts a setting whose control the caller draws: its name and description, then the cursor where the
        /// control goes. False when the row is clipped; draw the control only when true. Prefer the rows that
        /// own their control (<see cref="Switch"/>, <see cref="Slider(string, string?, ref int, int, int, string, string?)"/>,
        /// <see cref="Number"/>, <see cref="Input"/>, <see cref="Choice"/>, <see cref="Action"/>).
        /// </summary>
        /// <param name="description">One short sentence on what the setting does, shown under its name.</param>
        /// <param name="help">The rest, when there is more: the edge cases and the defaults, behind a "?" after the name.</param>
        public bool Row(string label, string? description = null, string? help = null)
        {
            CheckDescription(label, description);
            if (_stacked)
            {
                if (_any)
                    Divider();
                _any = true;
                RowText(label, description, help);
                return true;
            }
            if (!_table)
                return false;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            RowText(label, description, help);
            return ImGui.TableNextColumn();
        }

        /// <summary>An on/off setting. True on the frame it changes. Stacked, the switch stays at the right of the name.</summary>
        public bool Switch(string label, string? description, ref bool value, string? help = null, bool enabled = true)
        {
            using var id = ImRaii.PushId(label);
            if (!_stacked)
                return Row(label, description, help) && Hub.Switch("##switch", ref value, enabled);

            CheckDescription(label, description);
            if (_any)
                Divider();
            _any = true;
            var line = ImGui.GetCursorScreenPos();
            float right = line.X + ImGui.GetContentRegionAvail().X;
            RowText(label, description, help);
            var after = ImGui.GetCursorScreenPos();
            float frame = ImGui.GetFrameHeight();
            float switchW = MathF.Round(MathF.Round(frame * 0.72f) * 1.8f);
            ImGui.SetCursorScreenPos(new Vector2(right - switchW, line.Y - (frame - ImGui.GetTextLineHeight()) / 2f));
            bool changed = Hub.Switch("##switch", ref value, enabled);
            ImGui.SetCursorScreenPos(after);
            ImGui.Dummy(Vector2.Zero);
            return changed;
        }

        /// <summary>A whole number on a slider. True on the frame the rounded value changes.</summary>
        public bool Slider(string label, string? description, ref int value, int min, int max, string suffix = "", string? help = null)
        {
            using var id = ImRaii.PushId(label);
            if (!Row(label, description, help))
                return false;
            float f = value;
            if (!Hub.Slider("##slider", ref f, min, max, "0", suffix))
                return false;
            int next = Math.Clamp((int)MathF.Round(f), min, max);
            if (next == value)
                return false;
            value = next;
            return true;
        }

        /// <summary>A value on a slider, written with <paramref name="format"/>. True while it changes.</summary>
        public bool Slider(string label, string? description, ref float value, float min, float max, string format = "0", string suffix = "", string? help = null)
        {
            using var id = ImRaii.PushId(label);
            return Row(label, description, help) && Hub.Slider("##slider", ref value, min, max, format, suffix);
        }

        /// <summary>A typed whole number, clamped to [<paramref name="min"/>, <paramref name="max"/>]. True when it changes.</summary>
        public bool Number(string label, string? description, ref int value, int step = 1, int stepFast = 10,
                           int min = 0, int max = int.MaxValue, string? help = null)
        {
            using var id = ImRaii.PushId(label);
            if (!Row(label, description, help))
                return false;
            int next = value;
            ImGui.SetNextItemWidth(Width);
            if (!ImGui.InputInt("##number", ref next, step, stepFast))
                return false;
            next = Math.Clamp(next, min, max);
            if (next == value)
                return false;
            value = next;
            return true;
        }

        /// <summary>
        /// A text setting typed into <paramref name="buffer"/>. True once, when the field loses focus after an
        /// edit: save then, so a half-typed URL or key is never in use.
        /// </summary>
        public bool Input(string label, string? description, ref string buffer, int maxLength = 256, string hint = "",
                          bool password = false, string? help = null)
        {
            using var id = ImRaii.PushId(label);
            if (!Row(label, description, help))
                return false;
            ImGui.SetNextItemWidth(Width);
            ImGui.InputTextWithHint("##input", hint, ref buffer, maxLength,
                password ? ImGuiInputTextFlags.Password : ImGuiInputTextFlags.None);
            return ImGui.IsItemDeactivatedAfterEdit();
        }

        /// <summary>One of a few options: segments while four or fewer fit the control column, else a dropdown. True when it changes.</summary>
        public bool Choice(string label, string? description, IReadOnlyList<string> options, ref int selected, string? help = null)
        {
            using var id = ImRaii.PushId(label);
            if (!Row(label, description, help))
                return false;
            float segments = Px(4f) + Px(28f) * options.Count;
            foreach (var o in options)
                segments += ImGui.CalcTextSize(o).X;
            return options.Count <= 4 && segments <= Width
                ? Segmented("##choice", options, ref selected)
                : Select("##choice", options, ref selected, Width);
        }

        /// <summary>A setting that is an action (clear a list, reset a value). True when the button is clicked.</summary>
        public bool Action(string label, string? description, string button, bool enabled = true, string? help = null,
                           ButtonKind kind = ButtonKind.Secondary)
        {
            using var id = ImRaii.PushId(label);
            return Row(label, description, help) && Button(button, kind, enabled);
        }

        /// <summary>The width a control fills: the control column, or the whole card when stacked.</summary>
        private float Width => _stacked ? MathF.Min(ImGui.GetContentRegionAvail().X, Px(FieldWidth)) : ControlWidth;

        private static void RowText(string label, string? description, string? help)
        {
            ImGui.TextUnformatted(label);
            if (help != null)
                HelpMarker(help);
            if (description != null)
                Hint(description);
        }

        /// <summary>
        /// A description is one short sentence; a longer one buries the control in text. Debug builds name the
        /// setting in the log once; release builds compile the check out.
        /// </summary>
        [Conditional("DEBUG")]
        private static void CheckDescription(string label, string? description)
        {
            if (description is null || (description.Length <= DescriptionMax && description.IndexOf(". ", StringComparison.Ordinal) < 0))
                return;
            if (_longDescriptions.Add(label))
                _warn?.Invoke($"[Hub] Setting \"{label}\": its description is more than one short sentence; move the rest to help.", null);
        }

        public void Dispose()
        {
            if (_table)
                ImGui.EndTable();
            _card.Dispose();
            if (_stacked && LayoutCheck)
                Flag(_start, new Vector2(_start.X + _width, ImGui.GetCursorScreenPos().Y),
                     "this settings card stacks every control under its text: put it in a wider column (Track.Settings).");
        }
    }

    /// <summary>The longest settings description that still reads as one line under its name.</summary>
    private const int DescriptionMax = 90;

    private static readonly HashSet<string> _longDescriptions = new();

    /// <summary>The muted line under a field that says what it does.</summary>
    public static void Hint(string text) => Text(text, Tone.Muted);
}

using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    // --- tabs --------------------------------------------------------------------

    /// <summary>
    /// A row of text tabs over a hairline, the selected one underlined in gold. Draw the page for
    /// <paramref name="selected"/> after it. Counts below 0 are not drawn. True when the selection changes.
    /// </summary>
    public static bool Tabs(string id, IReadOnlyList<string> labels, ref int selected, IReadOnlyList<int>? counts = null)
    {
        var start = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        float padX = Px(12f);
        float height = ImGui.GetTextLineHeight() + Px(12f);
        var draw = ImGui.GetWindowDrawList();

        bool changed = false;
        using var _ = ImRaii.PushId(id);
        float x = start.X;
        float y = start.Y;
        for (int i = 0; i < labels.Count; i++)
        {
            var textSize = ImGui.CalcTextSize(labels[i]);
            int count = counts != null && i < counts.Count ? counts[i] : -1;
            float countW = count >= 0 ? Draw.CountPillWidth(count) + Space.Xs : 0f;
            float tabW = textSize.X + countW + padX * 2f;
            // A tab that would run past the edge starts a new row of tabs
            if (x > start.X && x + tabW > start.X + width)
            {
                draw.AddLine(new Vector2(start.X, y + height), new Vector2(start.X + width, y + height), U32(Palette.Line), 1f);
                x = start.X;
                y += height + Space.Xs;
            }
            ImGui.SetCursorScreenPos(new Vector2(x, y));
            var hit = Interact($"##tab{i}", new Vector2(tabW, height));
            if (hit.Clicked && selected != i)
            {
                selected = i;
                changed = true;
            }
            float selT = SelectedT(selected == i);
            if (hit.HoverT * (1f - selT) > 0.01f)
                draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Text, 0.05f * hit.HoverT * (1f - selT))), Radius.Sm, ImDrawFlags.RoundCornersTop);
            var textPos = hit.Min + new Vector2(padX, (height - textSize.Y) / 2f);
            draw.AddText(textPos, U32(Lerp(Lerp(Palette.Muted, Palette.Text, hit.HoverT), Palette.Text, selT)), labels[i]);
            if (count >= 0)
                Draw.CountPill(draw, textPos + new Vector2(textSize.X + Space.Xs, 0f), count);
            if (selT > 0.01f)
                draw.AddRectFilled(new Vector2(hit.Min.X, hit.Max.Y - Px(2f)), hit.Max, U32(Alpha(Palette.Gold, selT)));
            if (hit.Focused)
                Draw.FocusRing(hit.Min, hit.Max, Radius.Sm);
            x = hit.Max.X + Space.Xs;
        }

        draw.AddLine(new Vector2(start.X, y + height), new Vector2(start.X + width, y + height), U32(Palette.Line), 1f);
        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(new Vector2(width, y - start.Y + height + Space.Sm));
        return changed;
    }

    // --- shell -------------------------------------------------------------------

    /// <summary>One page in a <see cref="Shell"/> sidebar. A <paramref name="Badge"/> above 0 draws as a red count.</summary>
    public readonly record struct NavItem(FontAwesomeIcon Icon, string Label, int Badge = 0, bool Enabled = true);

    /// <summary>The plugin's name and version at the top of a <see cref="Shell"/> sidebar.</summary>
    /// <summary>
    /// What the shell's sidebar shows at its top. <paramref name="Mark"/> draws the plugin's own logo in the
    /// square at the given centre and side; left out, the shell draws the XivHub mark.
    /// </summary>
    public readonly record struct Brand(string Name, string Version, Action<ImDrawListPtr, Vector2, float>? Mark = null);

    private static readonly Dictionary<uint, float> _navBarY = new();

    /// <summary>
    /// A plugin's main window layout: a sidebar with the brand and one row per page, and the page content
    /// beside it in its own scrolling region. Below 560 px of width the sidebar eases down to an icon rail,
    /// its labels fading out, and back as the window widens.
    /// <code>
    /// using (Hub.Shell("main", brand, pages, ref page))
    ///     DrawPage(page);
    /// </code>
    /// </summary>
    /// <param name="footer">Drawn at the bottom of the sidebar, such as a settings link; null for none.</param>
    public static IDisposable Shell(string id, Brand brand, IReadOnlyList<NavItem> pages, ref int selected, Action? footer = null)
    {
        bool rail = ImGui.GetContentRegionAvail().X < Px(560f);
        float fold = Anim.Ease(ImGui.GetID("##hubrail" + id), rail ? 1f : 0f, 14f);
        float sideW = Px(188f) + (Px(56f) - Px(188f)) * fold;
        var sideMin = ImGui.GetCursorScreenPos();
        float sideH = ImGui.GetContentRegionAvail().Y;

        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(Space.Sm, Space.Md)))
        using (ImRaii.PushColor(ImGuiCol.ChildBg, Vector4.Zero))
        {
            if (ImGui.BeginChild("##hubside" + id, new Vector2(sideW, 0f), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.AlwaysUseWindowPadding))
            {
                BrandBlock(brand, fold);
                ImGui.Dummy(new Vector2(0f, Space.Sm));
                NavRows(id, pages, ref selected, fold);
                if (footer != null)
                {
                    ImGui.SetCursorPosY(MathF.Max(ImGui.GetCursorPosY(), ImGui.GetWindowHeight() - ImGui.GetFrameHeightWithSpacing() - Space.Md));
                    footer();
                }
            }
            ImGui.EndChild();
        }
        ImGui.GetWindowDrawList().AddLine(new Vector2(sideMin.X + sideW, sideMin.Y), new Vector2(sideMin.X + sideW, sideMin.Y + sideH), U32(Palette.Line), 1f);

        ImGui.SameLine(0f, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Space.Lg + Px(4f), Space.Lg));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##hubpage" + id, Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
        return new PageScope();
    }

    private sealed class PageScope : IDisposable
    {
        public void Dispose()
        {
            ImGui.EndChild();
            ImGui.PopStyleColor();
            ImGui.PopStyleVar();
        }
    }

    /// <summary>The fraction <paramref name="fold"/> runs from 0 (full sidebar) to 1 (icon rail); labels fade over its first half.</summary>
    private static float LabelAlpha(float fold) => Math.Clamp(1f - fold * 2f, 0f, 1f);

    private static void BrandBlock(Brand brand, float fold)
    {
        float mark = Px(34f);
        var pos = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        pos.X += MathF.Max(0f, (ImGui.GetContentRegionAvail().X - mark) / 2f) * fold;
        if (brand.Mark is { } own)
            own(draw, pos + new Vector2(mark / 2f), mark);
        else
            Draw.Mark(draw, pos + new Vector2(mark / 2f), mark, Palette.Window);

        float labelA = LabelAlpha(fold);
        if (labelA <= 0f)
        {
            ImGui.Dummy(new Vector2(mark));
            Tip($"{brand.Name} {brand.Version}");
            return;
        }

        ImGui.SetCursorScreenPos(pos + new Vector2(mark + Space.Sm, 0f));
        using (ImRaii.PushStyle(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * labelA))
        {
            ImGui.BeginGroup();
            using (Fonts.Title(brand.Name))
                ImGui.TextUnformatted(brand.Name);
            Pill(brand.Version, Tone.Gold);
            ImGui.EndGroup();
        }
        ImGui.SetCursorScreenPos(new Vector2(pos.X, MathF.Max(pos.Y + mark, ImGui.GetItemRectMax().Y)));
        ImGui.Dummy(Vector2.Zero);
    }

    private static void NavRows(string id, IReadOnlyList<NavItem> pages, ref int selected, float fold)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float height = RowHeight(32f);
        var draw = ImGui.GetWindowDrawList();
        float? targetY = null;
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, Px(2f)));

        for (int i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var hit = Interact($"##nav{id}{i}", new Vector2(width, height), page.Enabled);
            if (hit.Clicked)
                selected = i;
            float labelA = LabelAlpha(fold);
            if (labelA <= 0f && hit.Hovered && TipWaited())
                ImGui.SetTooltip(page.Label);
            float selT = SelectedT(selected == i);
            if (selected == i)
                targetY = hit.Min.Y - ImGui.GetWindowPos().Y;

            if (hit.HoverT * (1f - selT) > 0.01f)
                draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Text, 0.05f * hit.HoverT * (1f - selT))), Radius.Md);
            if (selT > 0.01f)
                draw.AddRectFilled(hit.Min, hit.Max, U32(Alpha(Palette.Gold, 0.09f * selT)), Radius.Md);

            var ink = page.Enabled ? Lerp(Lerp(Palette.Muted, Palette.Text, hit.HoverT), Palette.Gold, selT) : Palette.Faint;
            float iconW = Px(18f);
            float iconLeft = hit.Min.X + Space.Md;
            float iconX = iconLeft + (hit.Min.X + (width - iconW) / 2f - iconLeft) * fold;
            Draw.Icon(draw, page.Icon, new Vector2(iconX, hit.Min.Y), new Vector2(iconX + iconW, hit.Max.Y), ink);
            if (labelA > 0f)
            {
                var textSize = ImGui.CalcTextSize(page.Label);
                draw.PushClipRect(hit.Min, hit.Max, true);
                draw.AddText(new Vector2(iconX + iconW + Space.Sm, hit.Min.Y + (height - textSize.Y) / 2f), U32(Alpha(ink, ink.W * labelA)), page.Label);
                draw.PopClipRect();
            }
            if (page.Badge > 0)
            {
                string badge = page.Badge.ToString();
                var b = ImGui.CalcTextSize(badge);
                var bMax = fold > 0.5f ? new Vector2(hit.Max.X - Px(2f), hit.Min.Y + b.Y) : new Vector2(hit.Max.X - Space.Sm, hit.Min.Y + (height + b.Y) / 2f);
                var bMin = bMax - new Vector2(b.X + Px(12f), b.Y);
                draw.AddRectFilled(bMin, bMax, U32(Alpha(Palette.Bad, 0.18f)), b.Y / 2f);
                draw.AddText(bMin + new Vector2(Px(6f), 0f), U32(Palette.Bad), badge);
            }
            if (hit.Focused)
                Draw.FocusRing(hit.Min, hit.Max, Radius.Md);
        }

        // The gold bar beside the selected row glides from the last row to the new one
        if (targetY is not float y)
            return;
        uint key = ImGui.GetID("##navbar" + id);
        float shown = _navBarY.TryGetValue(key, out var last) ? last + (y - last) * Anim.Step(22f) : y;
        if (MathF.Abs(shown - y) < 0.3f)
            shown = y;
        _navBarY[key] = shown;
        var origin = ImGui.GetWindowPos();
        float barH = height * 0.5f;
        float top = origin.Y + shown + (height - barH) / 2f;
        float left = origin.X + ImGui.GetStyle().WindowPadding.X + Px(2f);
        draw.AddRectFilled(new Vector2(left, top), new Vector2(left + Px(3f), top + barH), U32(Palette.Gold), Px(1.5f));
    }
}

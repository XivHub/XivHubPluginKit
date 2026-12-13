using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Text in a tone, wrapped at the window edge. Use for every coloured sentence: an unwrapped coloured
    /// line runs off the window and cannot be read.
    /// </summary>
    public static void Text(string text, Tone tone = Tone.Default)
    {
        using var c = ImRaii.PushColor(ImGuiCol.Text, Palette.Of(tone), tone != Tone.Default);
        using var w = ImRaii.TextWrapPos(0f);
        ImGui.TextUnformatted(text);
    }

    /// <summary>A coloured fragment that does not wrap, for building a line with <c>ImGui.SameLine</c> (a figure inside a sentence).</summary>
    public static void Inline(string text, Tone tone = Tone.Default)
    {
        Place(ImGui.CalcTextSize(text));
        using var c = ImRaii.PushColor(ImGuiCol.Text, Palette.Of(tone), tone != Tone.Default);
        ImGui.TextUnformatted(text);
    }

    /// <summary>A muted label over a value or a group.</summary>
    public static void Caption(string text) => Inline(text, Tone.Muted);

    /// <summary>A status badge: a soft pill in the tone's colour with a dot. Not interactive.</summary>
    public static void Badge(string text, Tone tone, bool dot = true)
    {
        var colour = Palette.Of(tone);
        bool quiet = tone is Tone.Default or Tone.Muted;
        var textSize = ImGui.CalcTextSize(text);
        float padX = Px(9f);
        float dotW = dot ? Px(12f) : 0f;
        var size = new Vector2(textSize.X + dotW + padX * 2f, textSize.Y + Px(4f));

        Place(size);
        var pos = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + size, U32(Alpha(quiet ? Palette.Text : colour, quiet ? 0.06f : 0.14f)), size.Y / 2f);
        if (dot)
            draw.AddCircleFilled(new Vector2(pos.X + padX + Px(3f), pos.Y + size.Y / 2f), Px(3f), U32(quiet ? Palette.Faint : colour));
        draw.AddText(new Vector2(pos.X + padX + dotW, pos.Y + Px(2f)), U32(quiet ? Palette.Muted : colour), text);
        ImGui.Dummy(size);
    }

    /// <summary>
    /// A small rounded label for a version, a count or a "new" marker. <paramref name="solid"/> fills it with
    /// the tone, dark text on gold for <see cref="Tone.Gold"/>; otherwise tone text on a raised fill.
    /// </summary>
    public static void Pill(string text, Tone tone = Tone.Default, bool solid = false)
    {
        var colour = Palette.Of(tone);
        var textSize = ImGui.CalcTextSize(text);
        var size = new Vector2(textSize.X + Px(16f), textSize.Y + Px(2f));
        Place(size);
        var pos = ImGui.GetCursorScreenPos();
        var fill = solid ? colour : tone == Tone.Default ? Palette.Line : Palette.Raised;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + size, U32(fill), size.Y / 2f);
        draw.AddText(pos + new Vector2(Px(8f), Px(1f)), U32(solid ? Palette.GoldInk : colour), text);
        ImGui.Dummy(size);
    }

    /// <summary>Text that acts: Info blue, brighter on hover. For opening a page or a URL, never for an action on game state.</summary>
    public static bool Link(string label)
    {
        string text = Visible(label);
        var hit = Interact(label, ImGui.CalcTextSize(text));
        var colour = Lerp(Palette.Info, Palette.Text, hit.HoverT * 0.5f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddText(hit.Min, U32(colour), text);
        if (hit.HoverT > 0.01f)
            draw.AddLine(new Vector2(hit.Min.X, hit.Max.Y), hit.Max, U32(Alpha(colour, hit.HoverT)), 1f);
        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, Radius.Sm);
        return hit.Clicked;
    }

    /// <summary>
    /// Seconds the pointer rests on an item before its tooltip shows. Once one has shown, the next item's
    /// shows at once, so reading along a row of figures does not wait at each.
    /// </summary>
    public const float TipDelay = 1f;

    /// <summary>A tooltip that showed this recently lets the next one skip <see cref="TipDelay"/>.</summary>
    private const float TipCarryOver = 0.3f;

    private static int _tipKey;
    private static int _tipFrame = -10;
    private static double _tipSince;
    private static double _tipShownAt = double.MinValue;

    /// <summary>
    /// Shows <paramref name="text"/> as a tooltip once the previous item has been hovered for
    /// <see cref="TipDelay"/>, even when disabled. Build a text that costs anything (an interpolated string)
    /// only inside <c>if (Hub.TipDue())</c>, so it is not built on every frame nobody hovers.
    /// </summary>
    public static void Tip(string text)
    {
        if (TipDue())
            WrappedTooltip(text);
    }

    /// <summary>
    /// A tooltip whose text is an interpolated string: <c>Hub.Tip($"{n} units at {price:N0}")</c>. The text is
    /// formatted only on a frame the tooltip shows; every other frame the holes are not even evaluated, so a
    /// tooltip on every row of a table costs nothing until one is hovered. Figures format with the invariant
    /// culture, the way the game writes them.
    /// </summary>
    public static void Tip(ref TipText text)
    {
        if (text.Due)
            WrappedTooltip(text.Take());
    }

    /// <summary>
    /// True while the previous item has been hovered long enough for its tooltip. Only for a text that is not
    /// an interpolated string (a method call, a choice between two strings); <see cref="Tip(ref TipText)"/>
    /// already skips an interpolated one: <c>if (Hub.TipDue()) Hub.Tip(Describe(row));</c>.
    /// </summary>
    public static bool TipDue() => ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled) && TipWaited();

    /// <summary>
    /// The interpolated-string handler behind <see cref="Tip(ref TipText)"/> and <see cref="TableScope.Tip(ref TipText)"/>:
    /// it asks whether the tooltip is due before any hole is formatted, and formats nothing when it is not.
    /// </summary>
    [InterpolatedStringHandler]
    public ref struct TipText
    {
        private DefaultInterpolatedStringHandler _text;

        /// <summary>Whether the tooltip shows this frame; the text was built only if so.</summary>
        public bool Due { get; }

        public TipText(int literalLength, int formattedCount, out bool shouldAppend)
            : this(literalLength, formattedCount, TipDue(), out shouldAppend) { }

        public TipText(int literalLength, int formattedCount, TableScope table, out bool shouldAppend)
            : this(literalLength, formattedCount, table.TipDue(), out shouldAppend) { }

        private TipText(int literalLength, int formattedCount, bool due, out bool shouldAppend)
        {
            Due = due;
            shouldAppend = due;
            _text = due ? new DefaultInterpolatedStringHandler(literalLength, formattedCount, CultureInfo.InvariantCulture) : default;
        }

        public void AppendLiteral(string value) => _text.AppendLiteral(value);
        public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);
        public void AppendFormatted<T>(T value, string? format) => _text.AppendFormatted(value, format);
        public void AppendFormatted<T>(T value, int alignment) => _text.AppendFormatted(value, alignment);
        public void AppendFormatted<T>(T value, int alignment, string? format) => _text.AppendFormatted(value, alignment, format);
        public void AppendFormatted(string? value) => _text.AppendFormatted(value);

        internal string Take() => _text.ToStringAndClear();
    }

    /// <summary>
    /// The delay for the item just submitted and known to be hovered. Keyed by the item's rectangle, not its
    /// id: a table cell or a text has no id. A frame with no hovered item restarts the wait.
    /// </summary>
    internal static bool TipWaited()
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        int key = HashCode.Combine((int)min.X, (int)min.Y, (int)max.X, (int)max.Y);
        int frame = ImGui.GetFrameCount();
        double now = ImGui.GetTime();
        if (key != _tipKey || _tipFrame < frame - 1)
        {
            _tipKey = key;
            _tipSince = now;
        }
        _tipFrame = frame;
        bool due = now - _tipSince >= TipDelay || now - _tipShownAt < TipCarryOver;
        if (due)
            _tipShownAt = now;
        return due;
    }

    /// <summary>A "?" in a small ring after the previous item, with a tooltip that also shows on keyboard focus.</summary>
    public static void HelpMarker(string text)
    {
        // Centred on whatever came before, a plain label or a framed widget
        float prevTop = ImGui.GetItemRectMin().Y;
        float prevHeight = ImGui.GetItemRectSize().Y;
        ImGui.SameLine(0f, Space.Xs);
        float side = ImGui.GetTextLineHeight();
        ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, prevTop + (prevHeight - side) / 2f));
        var hit = Interact("##help" + text, new Vector2(side));
        bool lit = hit.Hovered || hit.Focused;

        var draw = ImGui.GetWindowDrawList();
        var centre = hit.Min + new Vector2(side / 2f);
        draw.AddCircle(centre, side / 2f - Px(1f), U32(lit ? Palette.Muted : Palette.LineStrong), 0, 1f);
        draw.AddText(centre - ImGui.CalcTextSize("?") / 2f, U32(lit ? Palette.Text : Palette.Muted), "?");
        if (lit)
            WrappedTooltip(text);
    }

    private static void WrappedTooltip(string text)
    {
        using var tip = ImRaii.Tooltip();
        using var wrap = ImRaii.TextWrapPos(ImGui.GetFontSize() * 32f);
        ImGui.TextUnformatted(text);
    }

    /// <summary>
    /// A tooltip with several lines the caller draws, each in its own tone, wrapping at the width
    /// <see cref="Tip(string)"/> wraps at. Draw its lines with <see cref="Inline"/>, which keeps that wrap width;
    /// <see cref="Text"/> wraps at the window edge, and a tooltip sizes itself to its text, so its lines would
    /// never wrap. Open it only when the tooltip is due:
    /// <c>if (t.TipDue()) using (Hub.TipBody()) { Hub.Inline(stage); Hub.Inline(warning, Hub.Tone.Warn); }</c>.
    /// </summary>
    public static IDisposable TipBody() => new TipBodyScope();

    private sealed class TipBodyScope : IDisposable
    {
        public TipBodyScope()
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 32f);
        }

        public void Dispose()
        {
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }
}

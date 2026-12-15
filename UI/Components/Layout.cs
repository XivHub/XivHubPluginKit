using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    // --- headers -----------------------------------------------------------------

    /// <summary>The page title in the display face, then an optional muted intro that wraps.</summary>
    public static void PageHeader(string title, string? intro = null)
    {
        using (Fonts.Display(title))
            ImGui.TextUnformatted(title);
        if (!string.IsNullOrEmpty(intro))
            Text(intro, Tone.Muted);
        ImGui.Dummy(new Vector2(0f, Space.Xs));
    }

    /// <summary>
    /// A section title in the title face over a hairline, with an optional action at the right
    /// ("Reset to defaults"). True on the frame the action is clicked.
    /// </summary>
    public static bool Section(string title, string? action = null)
    {
        var start = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        using (Fonts.Title(title))
            ImGui.TextUnformatted(title);
        float bottom = ImGui.GetItemRectMax().Y;

        bool clicked = false;
        if (action != null)
        {
            var size = ImGui.CalcTextSize(action);
            ImGui.SetCursorScreenPos(new Vector2(start.X + width - size.X, bottom - size.Y));
            var hit = Interact("##section" + title, size);
            ImGui.GetWindowDrawList().AddText(hit.Min, U32(Lerp(Palette.Gold, Palette.GoldBright, hit.HoverT)), action);
            if (hit.Focused)
                Draw.FocusRing(hit.Min, hit.Max, Radius.Sm);
            clicked = hit.Clicked;
        }

        float y = bottom + Space.Xs;
        ImGui.GetWindowDrawList().AddLine(new Vector2(start.X, y), new Vector2(start.X + width, y), U32(Palette.Line), 1f);
        ImGui.SetCursorScreenPos(new Vector2(start.X, y + Space.Sm));
        ImGui.Dummy(Vector2.Zero);
        return clicked;
    }

    /// <summary>A full-width hairline with a gap either side.</summary>
    public static void Divider()
    {
        ImGui.Dummy(new Vector2(0f, Space.Xs));
        var pos = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(ImGui.GetContentRegionAvail().X, 0f), U32(Palette.Line), 1f);
        ImGui.Dummy(new Vector2(0f, Space.Xs));
    }

    // --- cards -------------------------------------------------------------------

    private static readonly Dictionary<uint, float> _cardHeights = new();

    // Per open card, innermost last: the screen Y its content may reach so the card still ends at the
    // bottom of what it sits in. Read by FillHeight; inside a card ImGui's available height is only
    // the card's own height from last frame.
    private static readonly Stack<float> _cardContentBottoms = new();

    /// <summary>
    /// The height a table (or any block) at the cursor can take so the page ends at the bottom of its
    /// window, less <paramref name="below"/> for what follows it there: <c>Hub.Table(id, columns,
    /// height: Hub.FillHeight())</c>. Inside cards it measures from the space the outermost card sits
    /// in, less each card's padding, so the table grows and shrinks with the window. Never size a fill
    /// from <c>ImGui.GetContentRegionAvail().Y</c> inside a card: that is the card's height from last
    /// frame, which the table then keeps forever (<c>ui-lint.sh</c> flags it in plugins).
    /// </summary>
    /// <param name="min">The least height, unscaled; the page scrolls when the window is shorter.</param>
    /// <param name="below">Room to leave under the block, already scaled (e.g. <c>Hub.Px(90f)</c>).</param>
    public static float FillHeight(float min = 240f, float below = 0f)
    {
        float bottom = _cardContentBottoms.Count > 0
            ? _cardContentBottoms.Peek()
            : ImGui.GetCursorScreenPos().Y + ImGui.GetContentRegionAvail().Y;
        return MathF.Max(Px(min), bottom - ImGui.GetCursorScreenPos().Y - below);
    }

    /// <summary>
    /// A rounded card that sizes itself to its content: <c>using (Hub.Card("rules")) { … }</c>.
    /// </summary>
    /// <param name="raised">A soft shadow and a top highlight. Off for cards nested in cards.</param>
    /// <param name="fill">The card colour; <see cref="Palette.Surface"/> by default, <see cref="Palette.Raised"/> inside another card.</param>
    public static IDisposable Card(string id, bool raised = true, float? padding = null, Vector4? fill = null)
        => new CardScope(id, padding ?? Space.Lg, fill ?? Palette.Surface, raised, ImDrawFlags.RoundCornersAll);

    /// <remarks>
    /// A child window cannot size itself to its content, so the card opens at the height it measured last
    /// frame and paints its fill when it closes, at the height just measured. The child draws on its own
    /// list, above the parent's, so the fill lands behind the content. What follows the card shifts by the
    /// difference, so nothing visibly jumps.
    /// </remarks>
    private sealed class CardScope : IDisposable
    {
        private readonly uint _key;
        private readonly float _pad;
        private readonly bool _open;
        private readonly bool _raised;
        private readonly Vector4 _fill;
        private readonly ImDrawFlags _corners;
        private readonly Vector2 _min;
        private readonly float _width;
        private readonly float _height;

        public CardScope(string id, float pad, Vector4 fill, bool raised, ImDrawFlags corners)
        {
            _pad = pad;
            _fill = fill;
            _raised = raised;
            _corners = corners;
            string label = "###hubcard" + id;
            _key = ImGui.GetID(label);
            if (!_cardHeights.TryGetValue(_key, out _height))
                _height = Px(96f);
            _min = ImGui.GetCursorScreenPos();
            _width = ImGui.GetContentRegionAvail().X;
            float outerBottom = _cardContentBottoms.Count > 0
                ? _cardContentBottoms.Peek()
                : _min.Y + ImGui.GetContentRegionAvail().Y;
            _cardContentBottoms.Push(outerBottom - pad);

            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(pad));
            _open = ImGui.BeginChild(label, new Vector2(0f, _height), false,
                ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.AlwaysUseWindowPadding);
        }

        public void Dispose()
        {
            float height = _height;
            if (_open)
            {
                height = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + _pad;
                _cardHeights[_key] = height;
            }
            ImGui.EndChild();
            ImGui.PopStyleVar(2);
            ImGui.PopStyleColor();
            _cardContentBottoms.Pop();

            var max = _min + new Vector2(_width, height);
            float r = Radius.Lg;
            var draw = ImGui.GetWindowDrawList();
            if (_raised)
                Draw.Shadow(draw, _min, max, r);
            draw.AddRectFilled(_min, max, U32(_fill), r, _corners);
            draw.AddRect(_min, max, U32(Palette.Line), r, _corners, 1f);
            if (_raised)
                Draw.TopHighlight(draw, _min, max, r);

            float delta = height - _height;
            if (MathF.Abs(delta) > 0.5f)
            {
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + delta - ImGui.GetStyle().ItemSpacing.Y);
                ImGui.Dummy(Vector2.Zero);
            }
        }
    }

    private static readonly HashSet<uint> _openFolds = new();
    private static readonly HashSet<uint> _knownFolds = new();

    /// <summary>
    /// A card whose header folds its content away:
    /// <c>using (var fold = Hub.Collapsible("adv", "Advanced")) if (fold.Open) { … }</c>.
    /// </summary>
    /// <param name="meta">Text at the right of the header, such as "4 rules"; muted unless <paramref name="metaTone"/> says otherwise.</param>
    /// <param name="startOpen">Open the first time this fold is drawn; the player owns it from then on.</param>
    /// <param name="forceOpen">Open it this frame whatever the player last chose, for a fold the page jumps to
    /// (a link to it, a step that just became current). Pass true on one frame, not every frame, or the player
    /// can never close it.</param>
    public static Fold Collapsible(string id, string title, string? meta = null, bool startOpen = false,
                                   bool forceOpen = false, Tone metaTone = Tone.Muted)
    {
        uint key = ImGui.GetID("##hubfold" + id);
        if ((_knownFolds.Add(key) && startOpen) || forceOpen)
            _openFolds.Add(key);

        float height = RowHeight(38f);
        var hit = Interact("##hubfold" + id, new Vector2(ImGui.GetContentRegionAvail().X, height));
        if (hit.Clicked && !_openFolds.Remove(key))
            _openFolds.Add(key);
        bool open = _openFolds.Contains(key);
        float openT = SelectedT(open);

        var draw = ImGui.GetWindowDrawList();
        var corners = open ? ImDrawFlags.RoundCornersTop : ImDrawFlags.RoundCornersAll;
        var fill = Lerp(Lerp(Palette.Surface, Palette.Raised, openT), Palette.Hover, hit.HoverT * 0.6f);
        draw.AddRectFilled(hit.Min, hit.Max, U32(fill), Radius.Lg, corners);
        draw.AddRect(hit.Min, hit.Max, U32(Palette.Line), Radius.Lg, corners, 1f);
        float pad = Space.Md;
        Draw.Icon(draw, open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
            hit.Min + new Vector2(pad - Px(2f), 0f), new Vector2(hit.Min.X + pad + Px(12f), hit.Max.Y), Palette.Muted);
        var titleSize = ImGui.CalcTextSize(title);
        draw.AddText(hit.Min + new Vector2(pad + Px(20f), (height - titleSize.Y) / 2f), U32(Palette.Text), title);
        if (meta != null)
        {
            var metaSize = ImGui.CalcTextSize(meta);
            draw.AddText(new Vector2(hit.Max.X - pad - metaSize.X, hit.Min.Y + (height - metaSize.Y) / 2f), U32(Palette.Of(metaTone)), meta);
        }
        if (hit.Focused)
            Draw.FocusRing(hit.Min, hit.Max, Radius.Lg);

        if (!open)
            return new Fold(null);
        ImGui.SetCursorScreenPos(new Vector2(hit.Min.X, hit.Max.Y - 1f));
        return new Fold(new CardScope("fold" + id, Space.Md, Palette.Surface, raised: false, ImDrawFlags.RoundCornersBottom));
    }

    /// <summary>An open or closed <see cref="Collapsible"/>. Draw the content only while <see cref="Open"/>.</summary>
    public readonly struct Fold : IDisposable
    {
        private readonly IDisposable? _body;
        internal Fold(IDisposable? body) => _body = body;
        public bool Open => _body != null;
        public void Dispose() => _body?.Dispose();
    }

    /// <summary>
    /// A layout grid for tiles or fields, not data (that is <see cref="Table"/>): as many equal columns as fit
    /// at <paramref name="minCellWidth"/> unscaled pixels each, up to <paramref name="maxColumns"/>, so the
    /// cells wrap onto more rows as the window narrows. Call <see cref="GridScope.Next"/> before each cell:
    /// <c>using (var g = Hub.Grid("stats", 4)) { g.Next(); Hub.Stat(…); g.Next(); … }</c>.
    /// </summary>
    public static GridScope Grid(string id, int maxColumns, float minCellWidth = 170f)
    {
        float avail = ImGui.GetContentRegionAvail().X;
        int columns = Math.Clamp((int)(avail / Px(minCellWidth)), 1, Math.Max(1, maxColumns));
        return new GridScope(id, columns);
    }

    public readonly struct GridScope : IDisposable
    {
        public bool Open { get; }
        public int Columns { get; }
        internal GridScope(string id, int columns)
        {
            Columns = columns;
            // The id carries the column count: ImGui keeps a table's layout per id, and the count changes with the width
            Open = ImGui.BeginTable($"{id}##{columns}", columns, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.NoSavedSettings);
        }
        /// <summary>Moves to the next cell, wrapping to a new row after the last column.</summary>
        public void Next() => ImGui.TableNextColumn();
        public void Dispose()
        {
            if (Open)
                ImGui.EndTable();
        }
    }

    /// <summary>A figure tile: a caption, the value in the display face, and an optional note in a tone.</summary>
    public static void Stat(string id, string caption, string value, string? note = null, Tone noteTone = Tone.Muted)
    {
        using (Card("stat" + id, raised: false, padding: Space.Md, fill: Palette.Raised))
        {
            Caption(caption);
            using (Fonts.Figure())
                ImGui.TextUnformatted(value);
            if (note != null)
                Inline(note, noteTone);
        }
    }
}

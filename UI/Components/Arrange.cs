using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    // --- columns -------------------------------------------------------------------

    /// <summary>How a <see cref="Columns"/> region takes its width.</summary>
    public enum TrackKind
    {
        /// <summary>A share of the leftover width by weight, like a CSS <c>fr</c>.</summary>
        Fr,
        /// <summary>A fixed width in unscaled pixels.</summary>
        Fixed,
        /// <summary>As wide as its content.</summary>
        Fit,
    }

    /// <summary>One region of <see cref="Columns"/>. <see cref="Min"/> is the narrowest it may get, unscaled.</summary>
    public readonly record struct Track(TrackKind Kind, float Size, float Min)
    {
        /// <summary>A share of the leftover width, never narrower than <paramref name="min"/> unscaled pixels.</summary>
        public static Track Fr(float weight = 1f, float min = 240f) => new(TrackKind.Fr, weight, min);
        public static Track Fixed(float width) => new(TrackKind.Fixed, width, width);
        /// <summary>As wide as its content; <paramref name="min"/> is what it counts as when deciding to stack.</summary>
        public static Track Fit(float min = 120f) => new(TrackKind.Fit, 0f, min);

        /// <summary>
        /// A column for <see cref="SettingsGroup"/>s with this control width: wide enough that each setting keeps
        /// its control at the right of its text. Narrower, the columns stack instead of the rows.
        /// </summary>
        public static Track Settings(float controlWidth = SettingsControlWidth)
            => Fr(1f, controlWidth + SettingsTextMin + SettingsCardChrome);
    }

    /// <summary>
    /// Regions side by side, like CSS grid columns: <c>Hub.Columns("form", Track.Fr(2), Track.Fr(1))</c> is
    /// <c>2fr 1fr</c>. Each region is a real column: text wraps in it, and cards, tables and fields fill it.
    /// When the space is narrower than the tracks' minimums and gaps add up to, the regions stack one under
    /// another instead. Call <see cref="ColumnsScope.Next"/> before each region's content.
    /// </summary>
    public static ColumnsScope Columns(string id, params Track[] tracks) => new(id, tracks);

    public sealed class ColumnsScope : IDisposable
    {
        private readonly bool _table;
        private int _region = -1;

        /// <summary>True when the regions are stacked because the space is too narrow for them side by side.</summary>
        public bool Stacked { get; }

        internal ColumnsScope(string id, Track[] tracks)
        {
            float gap = Space.Lg;
            float needed = tracks.Sum(t => Px(t.Min)) + gap * (tracks.Length - 1);
            Stacked = tracks.Length < 2 || ImGui.GetContentRegionAvail().X < needed;
            if (Stacked)
                return;

            // CellPadding.X is half the gap on each side of an inner border; PadOuterX off keeps the outer edges flush
            using (ImRaii.PushStyle(ImGuiStyleVar.CellPadding, new Vector2(gap / 2f, 0f)))
                _table = ImGui.BeginTable(id, tracks.Length, ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.NoPadOuterX);
            if (!_table)
                return;
            foreach (var t in tracks)
            {
                switch (t.Kind)
                {
                    case TrackKind.Fr:
                        ImGui.TableSetupColumn(string.Empty, ImGuiTableColumnFlags.WidthStretch, t.Size);
                        break;
                    case TrackKind.Fixed:
                        ImGui.TableSetupColumn(string.Empty, ImGuiTableColumnFlags.WidthFixed, Px(t.Size));
                        break;
                    default:
                        ImGui.TableSetupColumn(string.Empty, ImGuiTableColumnFlags.WidthFixed);
                        break;
                }
            }
        }

        /// <summary>Starts the next region: the next column, or the next block down when stacked.</summary>
        public void Next()
        {
            _region++;
            if (_table)
                ImGui.TableNextColumn();
            else if (_region > 0)
                ImGui.Dummy(new Vector2(0f, Space.Md));
        }

        public void Dispose()
        {
            if (_table)
                ImGui.EndTable();
        }
    }

    // --- row -----------------------------------------------------------------------

    /// <summary>Where a <see cref="Row"/> puts its items along the line, as CSS <c>justify-content</c>.</summary>
    public enum Justify
    {
        Start,
        Center,
        End,
        /// <summary>First item at the start, last at the end, the rest spaced evenly between.</summary>
        Between,
    }

    private static readonly Dictionary<uint, List<Vector2>> _rowSizes = new();

    /// <summary>
    /// A flex row: items side by side, placed along the line by <paramref name="justify"/> and centred
    /// vertically on the tallest. When they do not fit they wrap onto more lines, start-aligned. Wrap each
    /// item in <see cref="RowScope.Item"/>:
    /// <code>
    /// using (var row = Hub.Row("toolbar", Hub.Justify.Between))
    /// {
    ///     using (row.Item()) Hub.Search("##q", "Filter items", ref query, Hub.Px(220f));
    ///     using (row.Item()) Hub.Primary("Buy selected");
    /// }
    /// </code>
    /// The row places items from the sizes they had last frame, so a row shown for the first time settles
    /// on its second frame.
    /// </summary>
    /// <summary>Frames in a row each row's item sizes changed, while the layout check is on.</summary>
    private static readonly Dictionary<uint, int> _unsettled = new();

    public static RowScope Row(string id, Justify justify = Justify.Start, float gap = -1f)
        => new(id, justify, gap >= 0f ? gap : Space.Sm);

    public sealed class RowScope : IDisposable
    {
        private readonly uint _key;
        private readonly List<Vector2> _last;
        private readonly List<Vector2> _now = new();
        private readonly Vector2 _start;
        private readonly float _width;
        private readonly float _gap;
        private readonly float[] _x;
        private readonly float[] _y;
        private readonly bool _fill;
        private float _bottom;
        private float _right;
        private int _index = -1;

        internal RowScope(string id, Justify justify, float gap)
        {
            uint key = ImGui.GetID("##hubrow" + id);
            _key = key;
            if (!_rowSizes.TryGetValue(key, out var last))
                _rowSizes[key] = last = new List<Vector2>();
            _last = last;
            _start = ImGui.GetCursorScreenPos();
            _width = ImGui.GetContentRegionAvail().X;
            _gap = gap;
            _fill = justify != Justify.Start;
            _bottom = _start.Y;
            _right = _start.X;
            (_x, _y) = Layout(justify);
        }

        /// <summary>Positions for every item measured last frame, relative to the row's start.</summary>
        private (float[] X, float[] Y) Layout(Justify justify)
        {
            int n = _last.Count;
            var x = new float[n];
            var y = new float[n];
            if (n == 0)
                return (x, y);

            float total = _last.Sum(s => s.X) + _gap * (n - 1);
            if (total > _width)
            {
                // Wrap: start-aligned lines, each item centred on its line's tallest
                float cx = 0f, cy = 0f, lineH = 0f;
                int lineStart = 0;
                for (int i = 0; i < n; i++)
                {
                    if (cx > 0f && cx + _last[i].X > _width)
                    {
                        CentreLine(y, lineStart, i, cy, lineH);
                        cx = 0f;
                        cy += lineH + _gap;
                        lineH = 0f;
                        lineStart = i;
                    }
                    x[i] = cx;
                    cx += _last[i].X + _gap;
                    lineH = MathF.Max(lineH, _last[i].Y);
                }
                CentreLine(y, lineStart, n, cy, lineH);
                return (x, y);
            }

            float free = _width - total;
            float offset = justify switch { Justify.Center => free / 2f, Justify.End => free, _ => 0f };
            float spread = justify == Justify.Between && n > 1 ? free / (n - 1) : 0f;
            float height = _last.Max(s => s.Y);
            float px = offset;
            for (int i = 0; i < n; i++)
            {
                x[i] = px;
                y[i] = (height - _last[i].Y) / 2f;
                px += _last[i].X + _gap + spread;
            }
            return (x, y);
        }

        private void CentreLine(float[] y, int from, int to, float top, float height)
        {
            for (int i = from; i < to; i++)
                y[i] = top + (height - _last[i].Y) / 2f;
        }

        /// <summary>Starts the next item; dispose to end it. Anything drawn inside is measured as one item.</summary>
        public IDisposable Item()
        {
            _index++;
            Vector2 at;
            if (_index < _x.Length)
                at = _start + new Vector2(_x[_index], _y[_index]);
            else
            {
                // Not measured yet (first frame, or an item added): put it after the last one
                float after = _now.Count == 0 ? 0f : _now.Sum(s => s.X) + _gap * _now.Count;
                at = _start + new Vector2(after, 0f);
            }
            // Whole pixels: ImGui truncates the cursor after each item, so an item that starts on a fraction
            // measures a pixel taller or shorter depending on that fraction. Centring on that size would move the
            // fraction again next frame, and the row would wobble by a pixel forever.
            at = new Vector2(MathF.Floor(at.X), MathF.Floor(at.Y));
            ImGui.SetCursorScreenPos(at);
            ImGui.BeginGroup();
            return new ItemScope(this);
        }

        private void EndItem()
        {
            ImGui.EndGroup();
            _now.Add(ImGui.GetItemRectSize());
            _bottom = MathF.Max(_bottom, ImGui.GetItemRectMax().Y);
            _right = MathF.Max(_right, ImGui.GetItemRectMax().X);
        }

        public void Dispose()
        {
            if (LayoutCheck)
                CheckSettled();
            _last.Clear();
            _last.AddRange(_now);
            // A justified row spans the width it distributes; a start-aligned one only its items, so it can
            // sit inside another row's item without claiming the whole line
            ImGui.SetCursorScreenPos(_start);
            ImGui.Dummy(new Vector2(_fill ? _width : _right - _start.X, _bottom - _start.Y));
        }

        /// <summary>
        /// Items whose sizes change on every frame for a second, with nothing else changing, are oscillating: a
        /// position computed from a size that depends on it (see "ImGui traps" in the style guide).
        /// </summary>
        private void CheckSettled()
        {
            bool same = _now.Count == _last.Count;
            for (int i = 0; same && i < _now.Count; i++)
                same = _now[i] == _last[i];
            int frames = same ? 0 : _unsettled.GetValueOrDefault(_key) + 1;
            _unsettled[_key] = frames;
            if (frames > 60)
                Flag(_start, new Vector2(_fill ? _start.X + _width : _right, _bottom),
                     "this row's items change size every frame: a position is being taken from a measured size off the pixel grid.");
        }

        private sealed class ItemScope(RowScope row) : IDisposable
        {
            public void Dispose() => row.EndItem();
        }
    }

    // --- scroll ----------------------------------------------------------------------

    /// <summary>
    /// A fixed-height region with its own scrollbar, like CSS <c>overflow: auto</c>, for a long list inside a
    /// page that should not grow: <c>using (Hub.Scroll("log", Hub.Px(240f))) { … }</c>. 0 fills the rest of
    /// the available height.
    /// </summary>
    public static IDisposable Scroll(string id, float height = 0f) => new ScrollScope(id, height);

    private sealed class ScrollScope : IDisposable
    {
        public ScrollScope(string id, float height)
        {
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Palette.Sunken);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Space.Sm));
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Radius.Md);
            ImGui.BeginChild("##hubscroll" + id, new Vector2(0f, height), true, ImGuiWindowFlags.AlwaysUseWindowPadding);
        }

        public void Dispose()
        {
            ImGui.EndChild();
            ImGui.PopStyleVar(2);
            ImGui.PopStyleColor();
        }
    }

    // --- stack ---------------------------------------------------------------------

    /// <summary>
    /// A vertical stack with <paramref name="gap"/> between its items (a <see cref="Space"/> step), like a
    /// CSS column with <c>gap</c>: <c>using (Hub.Stack(Hub.Space.Lg)) { … }</c>.
    /// </summary>
    public static IDisposable Stack(float gap)
        => ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
}

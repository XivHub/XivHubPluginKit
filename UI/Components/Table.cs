using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>How a table column takes its width and aligns its content.</summary>
    public enum ColumnKind
    {
        /// <summary>Shares the leftover width by weight. A table has at least one, for its name column.</summary>
        Stretch,
        /// <summary>Fits its header and content every frame; left-aligned.</summary>
        Fit,
        /// <summary>Fits like <see cref="Fit"/>, right-aligned so figures line up.</summary>
        Number,
        /// <summary>A fixed width in unscaled pixels, for a checkbox, an icon or row actions.</summary>
        Fixed,
    }

    /// <summary>
    /// One column of a <see cref="Table"/>. A column with <see cref="HideBelow"/> drops out while the table is
    /// narrower than that many unscaled pixels, so a narrow window keeps the name column readable.
    /// </summary>
    public readonly record struct Column(string Name, ColumnKind Kind = ColumnKind.Fit, float Size = 1f, bool Sortable = true, float HideBelow = 0f)
    {
        /// <summary>
        /// The order the table opens sorted by, until a header is clicked. Without one, ImGui sorts by the
        /// first sortable column, ascending. Set it on one column only.
        /// </summary>
        public SortStart StartSort { get; init; }

        public static Column Stretch(string name, float weight = 1f) => new(name, ColumnKind.Stretch, weight);
        public static Column Fit(string name) => new(name, ColumnKind.Fit);
        public static Column Number(string name) => new(name, ColumnKind.Number);
        /// <summary>A column <paramref name="width"/> unscaled pixels wide, not sortable; usually headerless.</summary>
        public static Column Fixed(float width, string name = "") => new(name, ColumnKind.Fixed, width, Sortable: false);
    }

    /// <summary>Which way a <see cref="Column.StartSort"/> column sorts when the table opens.</summary>
    public enum SortStart
    {
        None,
        Ascending,
        /// <summary>Largest first: the usual start for a money or count column.</summary>
        Descending,
    }

    /// <summary>Row heights of a <see cref="Table"/>, before density.</summary>
    public enum RowSize
    {
        /// <summary>40 px: a name and a muted second line.</summary>
        Tall,
        /// <summary>32 px: one line.</summary>
        Normal,
        /// <summary>24 px: logs and side panels.</summary>
        Compact,
    }

    /// <summary>
    /// A data table: declared columns, a header that sorts, rows that hover and select, zebra striping,
    /// figures aligned on the right, and long text that fades out at the cell edge instead of ending in
    /// "…", which the game font draws as three spaced dots.
    /// <code>
    /// using var t = Hub.Table("plan", columns, Hub.RowSize.Tall);
    /// if (!t.Open) return;
    /// if (t.SortChanged) Resort(t.SortColumn, t.SortAscending);
    /// foreach (var item in items)
    /// {
    ///     if (t.Row(item.Selected)) Toggle(item);
    ///     t.Text(item.Name, item.Note);
    ///     t.Number(item.Price.ToString("N0"));
    ///     t.Badge(item.Status, item.Tone);
    /// }
    /// </code>
    /// </summary>
    /// <param name="ground">The colour under the table, which the fades blend into: the card it sits in.</param>
    /// <param name="height">0 grows with the rows; otherwise the table scrolls inside this height under a frozen header.</param>
    public static TableScope Table(string id, IReadOnlyList<Column> columns, RowSize rows = RowSize.Normal, Vector4? ground = null, float height = 0f)
        => new(id, columns, rows, ground ?? Palette.Surface, height);

    public sealed class TableScope : IDisposable
    {
        private const float Zebra = 0.025f;
        private const float HoverWash = 0.045f;
        private const float SelectedWash = 0.08f;

        private static readonly HashSet<uint> _closedGroups = new();
        private static readonly HashSet<uint> _knownGroups = new();

        private readonly string _id;
        private readonly IReadOnlyList<Column> _columns;
        /// <summary>Declared column index to ImGui's column index, or -1 for a column hidden at this width.</summary>
        private readonly int[] _physical;
        private readonly List<int> _shown = new();
        private readonly Vector4 _ground;
        private readonly float _rowHeight;
        private Vector4 _rowGround;
        private int _stripe;
        private int _next;
        private bool _lastShown;

        public bool Open { get; }

        /// <summary>The column the rows are sorted by, as declared, or -1 for none.</summary>
        public int SortColumn { get; private set; } = -1;
        public bool SortAscending { get; private set; } = true;

        /// <summary>True on the frame the user changed the sort: sort the rows before drawing them.</summary>
        public bool SortChanged { get; private set; }

        /// <summary>Whether the row being drawn is hovered, for showing its actions only then.</summary>
        public bool RowHovered { get; private set; }

        internal TableScope(string id, IReadOnlyList<Column> columns, RowSize rows, Vector4 ground, float height)
        {
            _id = id;
            _columns = columns;
            _ground = ground;
            _rowGround = ground;
            _rowHeight = RowHeight(rows switch { RowSize.Tall => 40f, RowSize.Compact => 24f, _ => 32f }, rows == RowSize.Tall ? 2 : 1);

            // No Resizable: it draws a vertical border between columns through every row
            var flags = ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.PadOuterX
                | ImGuiTableFlags.Sortable;
            if (height > 0f)
                flags |= ImGuiTableFlags.ScrollY;

            float tableWidth = ImGui.GetContentRegionAvail().X;
            _physical = new int[columns.Count];
            for (int i = 0; i < columns.Count; i++)
            {
                bool fits = columns[i].HideBelow <= 0f || tableWidth >= Px(columns[i].HideBelow);
                _physical[i] = fits ? _shown.Count : -1;
                if (fits)
                    _shown.Add(i);
            }

            Open = ImGui.BeginTable(id, _shown.Count, flags, new Vector2(0f, height));
            if (!Open)
                return;

            foreach (int i in _shown)
            {
                var c = columns[i];
                var cf = c.Kind == ColumnKind.Stretch
                    ? ImGuiTableColumnFlags.WidthStretch
                    : ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize;
                if (!c.Sortable)
                    cf |= ImGuiTableColumnFlags.NoSort;
                else if (c.StartSort != SortStart.None)
                    cf |= ImGuiTableColumnFlags.DefaultSort
                        | (c.StartSort == SortStart.Descending ? ImGuiTableColumnFlags.PreferSortDescending : ImGuiTableColumnFlags.None);
                float size = c.Kind switch { ColumnKind.Stretch => c.Size, ColumnKind.Fixed => Px(c.Size), _ => 0f };
                ImGui.TableSetupColumn(c.Name, cf, size);
            }
            ImGui.TableSetupScrollFreeze(0, 1);
            ReadSort();
            Header();
        }

        private void ReadSort()
        {
            var specs = ImGui.TableGetSortSpecs();
            if (specs.IsNull || specs.SpecsCount == 0)
                return;
            SortColumn = _shown[specs.Specs.ColumnIndex];
            SortAscending = specs.Specs.SortDirection != ImGuiSortDirection.Descending;
            SortChanged = specs.SpecsDirty;
            specs.SpecsDirty = false;
        }

        /// <summary>
        /// ImGui's own header cells, for the sort clicks, with their labels and ImGui's arrow hidden; the label
        /// and a gold caret are drawn over them, so a number column's header aligns right like its figures and
        /// the caret sits beside the label.
        /// </summary>
        private void Header()
        {
            float height = RowHeight(30f);
            ImGui.TableNextRow(ImGuiTableRowFlags.Headers, height);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Palette.Sunken));
            float arrow = ImGui.GetFontSize();
            var draw = ImGui.GetWindowDrawList();
            for (int p = 0; p < _shown.Count; p++)
            {
                int i = _shown[p];
                ImGui.TableSetColumnIndex(p);
                var cell = ImGui.GetCursorScreenPos();
                float width = ImGui.GetContentRegionAvail().X;
                bool sorted = i == SortColumn;
                // The real name, drawn invisible: ImGui sizes a fit column to its header only from the label
                // TableHeader is given (plus room for the sort arrow). Content submitted in a header row after it
                // does not count toward the column's width, so a short figure under a long name would clip it.
                // The id push keeps unnamed columns apart without building a "name##id" string every frame.
                using (ImRaii.PushId(i))
                using (ImRaii.PushColor(ImGuiCol.Text, Vector4.Zero))
                using (ImRaii.PushColor(ImGuiCol.HeaderHovered, Alpha(Palette.Text, 0.04f)))
                using (ImRaii.PushColor(ImGuiCol.HeaderActive, Alpha(Palette.Text, 0.07f)))
                    ImGui.TableHeader(_columns[i].Name);

                var c = _columns[i];
                if (c.Name.Length == 0)
                    continue;
                var size = ImGui.CalcTextSize(c.Name);
                float caret = sorted ? arrow : 0f;
                float x = c.Kind == ColumnKind.Number ? cell.X + width - size.X - caret : cell.X;
                float y = cell.Y + (height - size.Y) / 2f - ImGui.GetStyle().CellPadding.Y;
                var ink = sorted ? Palette.Gold : Palette.Muted;
                draw.AddText(new Vector2(x, y), U32(ink), c.Name);
                if (LayoutCheck && size.X + caret > width + 0.5f)
                    Flag(cell, cell + new Vector2(width, height), $"header \"{c.Name}\" needs {size.X + caret:0} px, its column has {width:0}.");
                if (sorted)
                {
                    var caretMin = new Vector2(x + size.X + Px(2f), y);
                    Draw.Icon(draw, SortAscending ? FontAwesomeIcon.CaretUp : FontAwesomeIcon.CaretDown,
                        caretMin, caretMin + new Vector2(caret - Px(2f), size.Y), ink);
                }
            }
        }

        // --- rows ----------------------------------------------------------------

        /// <summary>
        /// Starts a data row: hover lifts it, <paramref name="selected"/> washes it gold. True when the row is
        /// clicked outside a widget of its own. Fill its cells next, left to right.
        /// </summary>
        public bool Row(bool selected = false)
        {
            float zebra = _stripe++ % 2 == 1 ? Zebra : 0f;
            ImGui.TableNextRow(ImGuiTableRowFlags.None, _rowHeight);
            if (zebra > 0f)
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Alpha(Palette.Text, zebra)));

            bool clicked = RowSelectable($"##row{ImGui.TableGetRowIndex()}", _rowHeight);

            // The wash is the row's second background layer, so it covers the whole row height;
            // the selectable's own highlight stops short of the cell padding
            _rowGround = Over(_ground, Palette.Text, zebra);
            Vector4? wash = selected ? Alpha(Palette.Gold, SelectedWash + (RowHovered ? 0.03f : 0f))
                : RowHovered ? Alpha(Palette.Text, HoverWash) : null;
            if (wash is { } w)
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, U32(w));
                _rowGround = Over(_rowGround, w, 1f);
            }
            return clicked;
        }

        /// <summary>
        /// A group heading row ("Lich  4 items") on a sunken band, its label running across the row. Clicking
        /// it folds the group; the table remembers which groups are folded, keyed by table id and label.
        /// True while the group is open: draw its rows only then. Put group figures in their columns with
        /// <see cref="At"/> after this call.
        /// </summary>
        public bool Group(string label, string? meta = null, bool startOpen = true)
        {
            uint key = ImGui.GetID($"##hubgroup{_id}{label}");
            if (_knownGroups.Add(key) && !startOpen)
                _closedGroups.Add(key);

            _stripe = 0;
            float height = RowHeight(30f);
            ImGui.TableNextRow(ImGuiTableRowFlags.None, height);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Palette.Sunken));
            if (RowSelectable($"##group{ImGui.TableGetRowIndex()}", height) && !_closedGroups.Remove(key))
                _closedGroups.Add(key);
            bool open = !_closedGroups.Contains(key);
            if (RowHovered)
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, U32(Alpha(Palette.Text, 0.04f)));
            _rowGround = Palette.Sunken;

            var pos = ImGui.GetCursorScreenPos();
            float lineH = ImGui.GetTextLineHeight();
            float y = pos.Y + (height - lineH) / 2f - ImGui.GetStyle().CellPadding.Y;
            var draw = ImGui.GetWindowDrawList();
            PushRowSpanClip(pos.X, pos.Y - height, pos.Y + height);
            Draw.Icon(draw, open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
                new Vector2(pos.X, y), new Vector2(pos.X + Px(12f), y + lineH), Palette.Muted);
            float x = pos.X + Px(18f);
            draw.AddText(new Vector2(x, y), U32(Palette.Text), label);
            if (meta != null)
                draw.AddText(new Vector2(x + ImGui.CalcTextSize(label).X + Space.Sm, y), U32(Palette.Muted), meta);
            ImGui.PopClipRect();
            _next = 1;
            return open;
        }

        /// <summary>The totals row on a sunken band; fill its cells like any row, skipping with <see cref="At"/>.</summary>
        public void Footer()
        {
            ImGui.TableNextRow(ImGuiTableRowFlags.None, _rowHeight);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Palette.Sunken));
            _rowGround = Palette.Sunken;
            _next = 0;
        }

        /// <summary>
        /// A detail row under the current one, its content running across the row. ImGui tables have no
        /// column span, so the first column's clip is widened: draw short lines and simple widgets in
        /// <paramref name="draw"/>; text that wraps still wraps at the first column.
        /// </summary>
        public void Detail(Action draw)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Palette.Sunken));
            var pos = ImGui.GetCursorScreenPos();
            PushRowSpanClip(pos.X, pos.Y - Space.Xs, float.MaxValue);
            ImGui.Indent(Space.Xl);
            ImGui.Dummy(new Vector2(0f, Space.Xs));
            draw();
            ImGui.Dummy(new Vector2(0f, Space.Xs));
            ImGui.Unindent(Space.Xl);
            ImGui.PopClipRect();
            _next = _columns.Count;
        }

        /// <summary>
        /// Widens the first cell's clip across the row, for content that spans every column (ImGui tables
        /// have no column span). The new rect is cut to the cell clip's top and bottom, which are the
        /// table body's visible rows (below a frozen header, inside a scrolling table), and to the
        /// window's sides. A wider rect pushed without that cut draws rows scrolled out of the table
        /// over the window and the game. Call right after <c>TableSetColumnIndex(0)</c>; pop with
        /// <c>ImGui.PopClipRect</c>.
        /// </summary>
        private static void PushRowSpanClip(float left, float top, float bottom)
        {
            var draw = ImGui.GetWindowDrawList();
            var cellMin = draw.GetClipRectMin();
            var cellMax = draw.GetClipRectMax();
            var windowMin = ImGui.GetWindowPos();
            var windowMax = windowMin + ImGui.GetWindowSize();
            var min = new Vector2(MathF.Max(left, windowMin.X), MathF.Max(top, cellMin.Y));
            var max = new Vector2(windowMax.X, MathF.Max(min.Y, MathF.Min(bottom, cellMax.Y)));
            ImGui.PushClipRect(min, max, false); // ui-lint: allow
        }

        /// <summary>Whether a declared column is shown at the table's current width.</summary>
        public bool Shown(int column) => column >= 0 && column < _physical.Length && _physical[column] >= 0;

        /// <summary>
        /// An invisible selectable over the whole row, so hover and clicks span every column, then the cursor
        /// back at the first cell for its content. The row's look comes from its background, not from this.
        /// </summary>
        private bool RowSelectable(string id, float height)
        {
            ImGui.TableSetColumnIndex(0);
            var start = ImGui.GetCursorPos();
            bool clicked;
            using (ImRaii.PushColor(ImGuiCol.Header, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.HeaderHovered, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.HeaderActive, Vector4.Zero))
                clicked = ImGui.Selectable(id, false, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap,
                    new Vector2(0f, height - ImGui.GetStyle().CellPadding.Y * 2f));
            RowHovered = ImGui.IsItemHovered();
            ImGui.SetCursorPos(start);
            _next = 0;
            return clicked;
        }

        // --- cells ---------------------------------------------------------------

        /// <summary>Moves to <paramref name="column"/> in the current row; the next cell call fills it.</summary>
        public void At(int column) => _next = column;

        /// <summary>Leaves the next cell empty.</summary>
        public void Skip() => _next++;

        /// <summary>A line of text in a tone, centred in the row and faded out if it does not fit.</summary>
        public void Text(string text, Tone tone = Tone.Default)
        {
            if (!NextCell(out var kind))
                return;
            float width = ImGui.GetContentRegionAvail().X;
            var pos = CentreLines(1);
            float textW = FadedText(pos, width, text, Palette.Of(tone));
            ImGui.Dummy(new Vector2(kind == ColumnKind.Stretch ? MathF.Min(textW, width) : textW, ImGui.GetTextLineHeight()));
        }

        /// <summary>A name with a muted second line under it, for <see cref="RowSize.Tall"/> rows.</summary>
        public void Text(string text, string? sub, Tone tone = Tone.Default)
        {
            if (sub == null)
            {
                Text(text, tone);
                return;
            }
            if (!NextCell(out var kind))
                return;
            float width = ImGui.GetContentRegionAvail().X;
            var pos = CentreLines(2);
            float a = FadedText(pos, width, text, Palette.Of(tone));
            float b = FadedText(pos + new Vector2(0f, ImGui.GetTextLineHeight() + Px(2f)), width, sub, Palette.Muted);
            float textW = MathF.Max(a, b);
            ImGui.Dummy(new Vector2(kind == ColumnKind.Stretch ? MathF.Min(textW, width) : textW, ImGui.GetTextLineHeight() * 2f + Px(2f)));
        }

        /// <summary>A figure, right-aligned.</summary>
        public void Number(string text, Tone tone = Tone.Default)
        {
            if (!NextCell(out _))
                return;
            float width = ImGui.GetContentRegionAvail().X;
            var size = ImGui.CalcTextSize(text);
            var pos = CentreLines(1);
            ImGui.GetWindowDrawList().AddText(new Vector2(pos.X + MathF.Max(0f, width - size.X), pos.Y), U32(Palette.Of(tone)), text);
            if (LayoutCheck && size.X > width + 0.5f)
                Flag(pos, pos + new Vector2(width, size.Y), $"figure \"{text}\" is wider than its column.");
            ImGui.Dummy(size);
        }

        /// <summary>A status badge.</summary>
        public void Badge(string text, Tone tone)
        {
            if (!NextCell(out _))
                return;
            CentreLines(1, Px(4f));
            Hub.Badge(text, tone);
        }

        /// <summary>
        /// Positions the cursor for a frame-height widget (a checkbox, a small button, an ImGui input) centred
        /// in the row. False when the cell is clipped: <c>if (t.Cell()) Hub.Checkbox("##pick" + id, ref on);</c>
        /// </summary>
        public bool Cell()
        {
            if (!NextCell(out _))
                return false;
            var pos = ImGui.GetCursorScreenPos();
            float offset = (_rowHeight - ImGui.GetFrameHeight()) / 2f - ImGui.GetStyle().CellPadding.Y;
            ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + MathF.Max(0f, offset)));
            return true;
        }

        /// <summary>
        /// A tooltip on the cell just filled. Use it instead of <see cref="Hub.Tip"/> after a cell call: a cell
        /// hidden by <see cref="Column.HideBelow"/> draws nothing, and a plain tip would land on the cell before it.
        /// </summary>
        public void Tip(string text)
        {
            if (_lastShown)
                Hub.Tip(text);
        }

        /// <summary>
        /// A tooltip on the cell just filled, from an interpolated string: <c>t.Tip($"{n} units")</c>. Formatted
        /// only on the frame it shows (<see cref="Hub.Tip(ref TipText)"/>), so every row can carry one.
        /// </summary>
        public void Tip([InterpolatedStringHandlerArgument("")] ref TipText text)
        {
            if (text.Due)
                WrappedTooltip(text.Take());
        }

        /// <summary>
        /// True while the cell just filled has been hovered long enough for its tooltip. Only for a text that
        /// is not an interpolated string: <c>if (t.TipDue()) t.Tip(Describe(row));</c>.
        /// </summary>
        public bool TipDue() => _lastShown && Hub.TipDue();

        /// <summary>Moves to the next declared column. False when it is hidden at this width or clipped: skip drawing.</summary>
        private bool NextCell(out ColumnKind kind)
        {
            int column = _next++;
            kind = column < _columns.Count ? _columns[column].Kind : ColumnKind.Fit;
            _lastShown = Shown(column) && ImGui.TableSetColumnIndex(_physical[column]);
            return _lastShown;
        }

        /// <summary>Moves the cursor down so <paramref name="lines"/> lines of text sit in the middle of the row.</summary>
        private Vector2 CentreLines(int lines, float extra = 0f)
        {
            var pos = ImGui.GetCursorScreenPos();
            float block = ImGui.GetTextLineHeight() * lines + Px(2f) * (lines - 1) + extra;
            pos.Y += MathF.Max(0f, (_rowHeight - block) / 2f - ImGui.GetStyle().CellPadding.Y);
            ImGui.SetCursorScreenPos(pos);
            return pos;
        }

        /// <summary>Draws one line, fading its end into the row if it overflows the cell. Returns its width.</summary>
        private float FadedText(Vector2 pos, float width, string text, Vector4 colour)
        {
            var draw = ImGui.GetWindowDrawList();
            float textW = ImGui.CalcTextSize(text).X;
            draw.AddText(pos, U32(colour), text);
            if (textW > width)
                Draw.FadeRight(draw, pos, new Vector2(pos.X + width, pos.Y + ImGui.GetTextLineHeight()), _rowGround, MathF.Min(Px(28f), width * 0.4f));
            return textW;
        }

        public void Dispose()
        {
            if (Open)
                ImGui.EndTable();
        }
    }
}

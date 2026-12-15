using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace XivHubPluginKit.Housing;

/// <summary>
/// A parsed read of the HousingGoods (furnishing list) addon's StringArrayData 65
/// (ffxiv-knowledge housing.md): the visible row range, the total count/cap, the active
/// filter label, and the visible rows themselves.
/// </summary>
public sealed record GoodsListSnapshot(
    int RangeStart,
    int RangeEnd,
    int Count,
    int Cap,
    string FilterLabel,
    IReadOnlyList<string> Rows)
{
    public const int ArrayIndex = 65;
    public const int RangeEntry = 150;
    public const int CountEntry = 151;
    public const int FilterEntry = 152;
    public const int FirstRowEntry = 153;
    public const int PageSize = 200;

    /// <summary>True when the visible range already spans every row (no page switch needed).</summary>
    public bool CoversAll => RangeStart <= 1 && RangeEnd >= Count;

    private static readonly Regex RangePattern = new(@"^(\d+)-(\d+)$", RegexOptions.Compiled);
    private static readonly Regex CountPattern = new(@"^(\d+)/(\d+)$", RegexOptions.Compiled);

    /// <summary>Trims and drops Private Use Area glyphs (U+E000-U+F8FF; HQ and other icons).</summary>
    public static string Normalize(string s)
    {
        var trimmed = s.Trim();
        var builder = new StringBuilder(trimmed.Length);
        foreach (var c in trimmed)
        {
            if (c is >= '' and <= '') continue;
            builder.Append(c);
        }
        return builder.ToString().Trim();
    }

    /// <summary>
    /// The 1-based list position of the row naming <paramref name="name"/>, skipping the first
    /// <paramref name="occurrence"/> such rows (the list holds one row per copy); null when there
    /// aren't that many.
    /// </summary>
    public int? RowOf(string name, int occurrence = 0)
    {
        var target = Normalize(name);
        for (var i = 0; i < Rows.Count; i++)
        {
            if (!string.Equals(Normalize(Rows[i]), target, StringComparison.Ordinal)) continue;
            if (occurrence-- == 0) return RangeStart + i;
        }
        return null;
    }

    public static GoodsListSnapshot? Parse(IReadOnlyList<string?> entries)
    {
        if (CountEntry >= entries.Count) return null;
        var countText = entries[CountEntry];
        if (countText is null) return null;
        var countMatch = CountPattern.Match(countText);
        if (!countMatch.Success) return null;
        var count = int.Parse(countMatch.Groups[1].Value);
        var cap = int.Parse(countMatch.Groups[2].Value);

        int rangeStart, rangeEnd;
        var rangeText = RangeEntry < entries.Count ? entries[RangeEntry] : null;
        if (count == 0 && string.IsNullOrEmpty(rangeText))
        {
            rangeStart = 0;
            rangeEnd = 0;
        }
        else
        {
            if (rangeText is null) return null;
            var rangeMatch = RangePattern.Match(rangeText);
            if (!rangeMatch.Success) return null;
            rangeStart = int.Parse(rangeMatch.Groups[1].Value);
            rangeEnd = int.Parse(rangeMatch.Groups[2].Value);
        }

        var filterLabel = FilterEntry < entries.Count ? entries[FilterEntry] ?? "" : "";

        var rowCount = Math.Max(0, rangeEnd - rangeStart + 1);
        if (rangeStart == 0 && rangeEnd == 0) rowCount = 0;

        var rows = new List<string>(rowCount);
        for (var i = 0; i < rowCount; i++)
        {
            var entryIndex = FirstRowEntry + i;
            if (entryIndex >= entries.Count) break;
            rows.Add(entries[entryIndex] ?? "");
        }

        return new GoodsListSnapshot(rangeStart, rangeEnd, count, cap, filterLabel, rows);
    }
}

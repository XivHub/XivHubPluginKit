using System;

namespace XivHubPluginKit.Housing;

/// <summary>Where the HousingGoods list stands after a switch to the Storeroom tab.</summary>
public enum StoreroomListState
{
    /// <summary>StringArrayData 65 doesn't parse.</summary>
    Unreadable,
    /// <summary>The range entry holds the list's loading text.</summary>
    Loading,
    /// <summary>The list's count isn't the number of filled storeroom slots.</summary>
    CountMismatch,
    Ready,
}

/// <summary>
/// Checks on StringArrayData 65 before a storeroom row is selected. The tab toggle's refresh
/// reports the Storeroom tab before the game fills the array: in a capture the array still held
/// the Placed tab's <c>270/450</c> and rows, with the list showing "Please wait...", for about
/// 470 ms after that refresh, and the storeroom's <c>52/450</c> arrived in the same frame as the
/// storeroom containers loaded (41 + 11 filled slots). A row picked from the Placed tab's rows
/// selects a different item in the real storeroom list.
/// </summary>
public static class StoreroomListCheck
{
    /// <param name="snapshot">The array parsed this frame; null when it doesn't parse.</param>
    /// <param name="rangeText">Entry 150 as read this frame.</param>
    /// <param name="waitText">The addon's loading text; null when unknown, and then only the parse
    /// and count checks apply.</param>
    /// <param name="storeroomSlotsFilled">Filled slots across the loaded interior storeroom
    /// containers this frame; null when they aren't loaded.</param>
    public static StoreroomListState Evaluate(
        GoodsListSnapshot? snapshot, string? rangeText, string? waitText, int? storeroomSlotsFilled)
    {
        if (snapshot is null) return StoreroomListState.Unreadable;

        if (!string.IsNullOrEmpty(waitText) && rangeText is not null
            && string.Equals(GoodsListSnapshot.Normalize(rangeText), GoodsListSnapshot.Normalize(waitText), StringComparison.Ordinal))
            return StoreroomListState.Loading;

        // Each storeroom slot holds one item, so the list's count equals the filled slots once
        // the list shows the storeroom.
        return storeroomSlotsFilled == snapshot.Count ? StoreroomListState.Ready : StoreroomListState.CountMismatch;
    }

    /// <summary>
    /// True when a row entry read just before the click still names <paramref name="itemName"/>,
    /// under the same normalisation the row lookup uses.
    /// </summary>
    public static bool RowMatches(string? rowText, string itemName) =>
        rowText is not null
        && string.Equals(GoodsListSnapshot.Normalize(rowText), GoodsListSnapshot.Normalize(itemName), StringComparison.Ordinal);
}

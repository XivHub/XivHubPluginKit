namespace XivHubPluginKit.Housing;

/// <summary>Why a <see cref="IGoodsRowLookup.Find"/> call has no row.</summary>
public enum GoodsRowMiss
{
    None,
    ListNotReady,
    PastFirstPage,
    NotListed,
}

/// <summary>
/// A row of the HousingGoods list: <see cref="Row"/> is the argument of the row-select callback
/// <c>HousingGoods [Int:1, UInt:&lt;row&gt;]</c>, set only when <see cref="Miss"/> is
/// <see cref="GoodsRowMiss.None"/>.
/// </summary>
public readonly record struct GoodsRowResult(int? Row, GoodsRowMiss Miss);

/// <summary>Finds an item's row in the HousingGoods list by its displayed name. Framework thread only.</summary>
public interface IGoodsRowLookup
{
    /// <param name="occurrence">How many rows with this name to pass over first.</param>
    GoodsRowResult Find(string itemName, int occurrence = 0);
}

/// <summary>
/// Looks rows up on the list's current page only, read fresh from StringArrayData 65 on every call
/// because the list re-sorts after each placement. The row is the array entry − 153, which is the
/// row-select callback's argument (ffxiv-knowledge housing.md). A page holds at most 200 rows, so
/// an item on a later page is a <see cref="GoodsRowMiss.PastFirstPage"/> miss.
/// <para>
/// An implementation that reaches later pages must add the HousingGoods page-switch callback (not
/// captured yet) and the per-page row offset: whether the callback's row counts from the top of
/// the page or of the whole list.
/// </para>
/// </summary>
public sealed class FirstPageGoodsRowLookup(GoodsList goods) : IGoodsRowLookup
{
    public GoodsRowResult Find(string itemName, int occurrence = 0)
    {
        if (goods.ReadSnapshot() is not { } snapshot) return new GoodsRowResult(null, GoodsRowMiss.ListNotReady);

        // RowOf returns the 1-based list position (RangeStart + index); the callback wants the
        // 0-based index into the rows, which starts at entry 153.
        if (snapshot.RowOf(itemName, occurrence) is { } position)
            return new GoodsRowResult(position - snapshot.RangeStart, GoodsRowMiss.None);

        return new GoodsRowResult(null, snapshot.CoversAll ? GoodsRowMiss.NotListed : GoodsRowMiss.PastFirstPage);
    }
}

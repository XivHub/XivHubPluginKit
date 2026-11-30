using System.Collections.Generic;

namespace XivHubPluginKit.Board;

/// <summary>
/// What the market board says about one item, and nothing else. No policy: the
/// caller decides what to do with an undercut opportunity, because repricing an
/// existing listing and pricing a new one want different answers.
/// <para>
/// <paramref name="Competitor"/> is the cheapest undercuttable unit price on the
/// board, 0 when nobody else is selling. <paramref name="HistoryPrice"/> is the
/// most recent sale's unit price from the history window, 0 when there is none.
/// </para>
/// <para>
/// <paramref name="OffersComplete"/> is whether the offerings side of the reply
/// actually answered: an offerings packet for this item arrived, or the board
/// signalled explicitly that it holds no listings. History arrives in its own
/// packet and often lands first, so <c>Competitor == 0</c> is ambiguous on its
/// own: it means "confirmed nobody undercuttable" when this is true, and "the
/// board never answered" when it is false. The default value is <c>false</c> on
/// purpose, so a <see cref="LivePrice"/> built without deciding this explicitly
/// reads as unanswered rather than as a false "nobody selling".
/// </para>
/// <para>
/// <paramref name="OutlierNext"/> is set when <paramref name="Competitor"/> is a
/// lone outlier (<see cref="CompetitorLadder.Cheapest"/>): the next
/// competitor price up, 0 otherwise. It is reported, not acted on.
/// </para>
/// </summary>
public readonly record struct LivePrice(uint Competitor, uint HistoryPrice, bool OffersComplete = false, uint OutlierNext = 0);

/// <summary>One ask-ladder row as the board sent it. <paramref name="Own"/> is
/// whether the listing belongs to one of the caller's own retainers.</summary>
public sealed record ObservedListing(uint UnitPrice, uint Qty, bool Hq, bool Own);

/// <summary>One sale-history row. <paramref name="Ts"/> is the purchase time in
/// unix seconds.</summary>
public sealed record ObservedSale(uint UnitPrice, uint Qty, bool Hq, long Ts);

/// <summary>
/// The full reply to one board lookup, from <c>MarketBoardListener.Observation</c>
/// (not a cref: this file is BCL-only and is linked without the listener).
/// <para>
/// <paramref name="OffersComplete"/> has the meaning it has on
/// <see cref="LivePrice"/>: an offerings packet or an explicit empty-board
/// signal arrived. When it is false, <paramref name="Listings"/> holds whatever
/// partial ladder arrived before the lookup ended (often nothing), which cannot
/// be told apart from an empty board by its contents alone; check the flag
/// before reading an empty list as "nobody selling".
/// </para>
/// <para>
/// <paramref name="Listings"/> holds every row seen, own and HQ-mismatched
/// included, up to the first 20. <paramref name="History"/> is the game's whole
/// history window for the item (at most 20 rows), not filtered by quality.
/// </para>
/// </summary>
public sealed record BoardObservation(
    bool OffersComplete, IReadOnlyList<ObservedListing> Listings, IReadOnlyList<ObservedSale> History);

/// <summary>Reductions of the competitor listings one board reply carried.</summary>
public static class CompetitorLadder
{
    /// <summary>
    /// The cheapest listing is a lone outlier when the next competitor price is
    /// at least this many times it.
    /// </summary>
    public const uint LoneOutlierRatio = 2;

    /// <summary>
    /// Given every undercuttable competitor listing as (unit price, quantity):
    /// the cheapest price, 0 with none, and in <paramref name="outlierNext"/> the
    /// next price up when the cheapest is one listing of one unit, alone at its
    /// price, with the next at least <see cref="LoneOutlierRatio"/> times it
    /// (0 otherwise). A buyer takes the cheapest, so such a unit costs one sale
    /// to wait out, while undercutting it prices every copy we list at a
    /// fraction of the rest of the board. Whether waiting it out pays depends on
    /// how fast the item sells and whether someone else lists cheap meanwhile,
    /// so callers only report it.
    /// </summary>
    public static uint Cheapest(IEnumerable<(uint Price, uint Qty)> competitors, out uint outlierNext)
    {
        outlierNext = 0;
        uint c1 = uint.MaxValue, c2 = uint.MaxValue;
        int atC1 = 0;
        uint qtyC1 = 0;
        foreach (var (price, qty) in competitors)
        {
            if (price < c1)
            {
                if (c1 != uint.MaxValue) c2 = c1;
                c1 = price; atC1 = 1; qtyC1 = qty;
            }
            else if (price == c1)
            {
                atC1++;
            }
            else if (price < c2)
            {
                c2 = price;
            }
        }
        if (c1 == uint.MaxValue) return 0;
        if (atC1 == 1 && qtyC1 == 1 && c2 != uint.MaxValue && (ulong)c2 >= (ulong)c1 * LoneOutlierRatio)
            outlierNext = c2;
        return c1;
    }
}

using System.Globalization;
using XivHubPluginKit.Board;
using XivHubPluginKit.Pinch;

namespace XivHubPluginKit.Tests;

public class PinchDecisionTests
{
    public PinchDecisionTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [Fact]
    public void UndercutsTheCheapestCompetitorByOne()
    {
        var result = new LivePrice(Competitor: 500, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)499, d.Write);
        Assert.Equal("undercutting 500", d.Why);
    }

    [Fact]
    public void FormatsTheCompetitorPriceWithThousandsSeparators()
    {
        var result = new LivePrice(Competitor: 12000, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 20000, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)11999, d.Write);
        Assert.Equal("undercutting 12,000", d.Why);
    }

    [Fact]
    public void NeverUndercutsBelowOne()
    {
        var result = new LivePrice(Competitor: 1, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 5, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)1, d.Write);
    }

    [Fact]
    public void HoldsWhenAlreadyOneUnderTheCompetitor()
    {
        var result = new LivePrice(Competitor: 601, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.Equal("already at target", d.Why);
    }

    [Fact]
    public void HoldsAndAnnouncesWhenTheBoardNeverAnswered()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 0, OffersComplete: false);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.True(d.Announce);
        Assert.Equal("board did not answer; holding current price", d.Why);
    }

    [Fact]
    public void HoldsWithoutAnnouncingWhenTheSkipFlagIsSet()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 400, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: true);

        Assert.Null(d.Write);
        Assert.False(d.Announce);
        Assert.Equal("no live competitor; left as a raise-price opportunity", d.Why);
    }

    [Fact]
    public void HoldsWhenThereIsNoCompetitorAndNoHistory()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.False(d.Announce);
        Assert.Equal("no live competitor and no sale history", d.Why);
    }

    [Fact]
    public void HoldsWhenTheLastSaleIsNotAboveTheCurrentPrice()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 400, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.Equal("already at target", d.Why);
    }

    [Fact]
    public void RaisesToTheLastSaleWhenNobodyElseIsSelling()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 800, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)800, d.Write);
        Assert.Equal("last sale; nobody else selling", d.Why);
    }

    [Fact]
    public void RaisesBackUnderACompetitorThatMovedUp()
    {
        // The cheap stock our listing undercut has sold; the board now starts at 74,089.
        var result = new LivePrice(Competitor: 74_089, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 18_089, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)74_088, d.Write);
        Assert.Equal("undercutting 74,089", d.Why);
    }

    [Fact]
    public void ALoneOutlierIsStillUndercutAndNamed()
    {
        var result = new LivePrice(Competitor: 18_090, HistoryPrice: 0, OffersComplete: true, OutlierNext: 74_089);

        var d = PinchDecision.Decide(result, curPrice: 20_000, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)18_089, d.Write);
        Assert.Equal("undercutting 18,090; lone outlier, next 74,089", d.Why);
    }

    [Fact]
    public void LeavesACopyAboveOurOwnCheaperOne()
    {
        // Another of our characters sits at 450; this copy is the next to sell
        // after it, so it takes the highest price under the competitor.
        var result = new LivePrice(Competitor: 500, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)499, d.Write);
        Assert.Equal("undercutting 500", d.Why);
    }

    [Fact]
    public void KeepsADearerCopyWhenNobodyElseIsSelling()
    {
        var result = new LivePrice(Competitor: 0, HistoryPrice: 50000, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 57000, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.Equal("already at target", d.Why);
    }

    [Fact]
    public void HoldsWhenUndercuttingWouldNetLessThanTheProfitFloor()
    {
        var result = new LivePrice(Competitor: 500, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 600, floor: 520, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.True(d.Held);
        Assert.Equal("held; undercutting 500 nets less than the 520 profit floor", d.Why);
    }

    [Fact]
    public void LeavesAListingFarAboveTheMarketAlone()
    {
        var result = new LivePrice(Competitor: 50_000, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 800_000, floor: 0, skipIfNoCompetitor: false);

        Assert.Null(d.Write);
        Assert.False(d.Held);
        Assert.StartsWith("looks like a gil transfer", d.Why);
    }

    [Fact]
    public void AGilTransferIsRepricedWhenProtectionIsOff()
    {
        var result = new LivePrice(Competitor: 50_000, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 800_000, floor: 0, skipIfNoCompetitor: false,
            protectGilTransfers: false);

        Assert.Equal((uint?)49_999, d.Write);
    }

    [Fact]
    public void TenTimesTheCompetitorIsStillRepriced()
    {
        var result = new LivePrice(Competitor: 50_000, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 500_000, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)49_999, d.Write);
    }

    [Fact]
    public void RaisesBackToTheProfitFloorWhenUnderIt()
    {
        var result = new LivePrice(Competitor: 500, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 510, floor: 520, skipIfNoCompetitor: false);

        Assert.Equal((uint?)520, d.Write);
        Assert.False(d.Held);
        Assert.Equal("was under the 520 profit floor", d.Why);
    }

    [Fact]
    public void AZeroFloorNeverBinds()
    {
        var result = new LivePrice(Competitor: 2, HistoryPrice: 0, OffersComplete: true);

        var d = PinchDecision.Decide(result, curPrice: 10, floor: 0, skipIfNoCompetitor: false);

        Assert.Equal((uint?)1, d.Write);
        Assert.Equal("undercutting 2", d.Why);
    }
}

public class CompetitorLadderTests
{
    private static (uint, uint) Read(params (uint Price, uint Qty)[] ladder)
    {
        uint cheapest = CompetitorLadder.Cheapest(ladder, out uint next);
        return (cheapest, next);
    }

    [Fact]
    public void NoCompetitorsIsZero() => Assert.Equal((0u, 0u), Read());

    [Fact]
    public void OneListingHasNoNextPrice() => Assert.Equal((18_090u, 0u), Read((18_090, 1)));

    [Fact]
    public void ALoneSingleUnitFarUnderTheNextPriceIsAnOutlier() =>
        Assert.Equal((18_090u, 74_089u), Read((74_090, 1), (18_090, 1), (74_089, 1)));

    [Fact]
    public void ExactlyTwiceIsAnOutlier() => Assert.Equal((100u, 200u), Read((100, 1), (200, 1)));

    [Fact]
    public void UnderTwiceIsNot() => Assert.Equal((100u, 0u), Read((100, 1), (199, 1)));

    [Fact]
    public void AStackIsNotAnOutlier() => Assert.Equal((100u, 0u), Read((100, 2), (500, 1)));

    [Fact]
    public void TwoListingsAtTheCheapestPriceAreNotAnOutlier() =>
        Assert.Equal((100u, 0u), Read((100, 1), (100, 1), (500, 1)));

    [Fact]
    public void TwoCheapListingsAtDifferentPricesAreNotAnOutlier() =>
        Assert.Equal((95u, 0u), Read((100, 1), (95, 1), (500, 1)));
}

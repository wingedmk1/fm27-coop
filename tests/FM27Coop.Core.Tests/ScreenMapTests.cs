using FM27Coop.Core;
using Xunit;

namespace FM27Coop.Core.Tests;

public class ScreenMapTests
{
    private readonly ScreenMap _map = ScreenMap.Default();

    [Theory]
    [InlineData("Tactics", Area.Tactics)]
    [InlineData("Transfers", Area.Transfers)]
    [InlineData("Transfer Offer - J. Smith", Area.Transfers)]
    [InlineData("Contract Offer", Area.Contracts)]
    [InlineData("Training", Area.Training)]
    [InlineData("Press Conference", Area.Media)]
    [InlineData("Squad", Area.Squad)]
    public void ResolvesCommonTitles(string title, Area expected)
    {
        Assert.Equal(expected, _map.Resolve(new[] { title }));
    }

    [Fact]
    public void FirstMatchingCandidateWins()
    {
        // Breadcrumb "Squad > Tactics": the most specific heading is passed first.
        Assert.Equal(Area.Tactics, _map.Resolve(new[] { "Tactics", "Squad" }));
    }

    [Fact]
    public void MatchesWholeWordsOnly()
    {
        Assert.Null(_map.Resolve(new[] { "Retraining notes" }));
        Assert.Null(_map.Resolve(new[] { "Squadron" }));
    }

    [Fact]
    public void UnknownOrBlankScreensResolveToNull()
    {
        Assert.Null(_map.Resolve(new[] { "", "   ", "Inbox" }));
    }

    [Fact]
    public void IsCaseInsensitive()
    {
        Assert.Equal(Area.Tactics, _map.Resolve(new[] { "TACTICS" }));
    }

    [Fact]
    public void RoundTripsThroughJson()
    {
        var json = _map.ToJson();
        Assert.Contains("\"Tactics\"", json);
        var back = ScreenMap.FromJson(json);
        Assert.Equal(_map.Rules.Count, back.Rules.Count);
        Assert.Equal(Area.Contracts, back.Resolve(new[] { "Contract Offer" }));
    }
}

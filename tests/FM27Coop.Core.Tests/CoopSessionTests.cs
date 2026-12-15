using System;
using System.Linq;
using FM27Coop.Core;
using Xunit;

namespace FM27Coop.Core.Tests;

public class CoopSessionTests
{
    private static CoopSession Trio()
    {
        var s = new CoopSession();
        s.AddManager("Adam");
        s.AddManager("Ben");
        s.AddManager("Cal");
        return s;
    }

    [Fact]
    public void FirstManagerGetsControl()
    {
        var s = Trio();
        Assert.Equal("Adam", s.Controller);
    }

    [Fact]
    public void DuplicateNamesAreRejected()
    {
        var s = Trio();
        Assert.Throws<InvalidOperationException>(() => s.AddManager("adam"));
    }

    [Fact]
    public void AssigningAnAreaMovesOwnership()
    {
        var s = Trio();
        s.Assign(Area.Transfers, "Adam");
        s.Assign(Area.Transfers, "Ben");
        Assert.Equal("Ben", s.OwnerOf(Area.Transfers)!.Name);
        Assert.DoesNotContain(Area.Transfers, s.Find("Adam")!.Areas);
    }

    [Fact]
    public void UnownedAreasAreOpenToEveryone()
    {
        var s = Trio();
        Assert.True(s.CanAct("Cal", Area.Media));
    }

    [Theory]
    [InlineData(LockMode.Off, AccessResult.Allowed)]
    [InlineData(LockMode.Warn, AccessResult.Warned)]
    [InlineData(LockMode.Block, AccessResult.Blocked)]
    public void CheckFollowsLockMode(LockMode mode, AccessResult expected)
    {
        var s = Trio();
        s.State.LockMode = mode;
        s.Assign(Area.Tactics, "Ben");
        // Adam holds control but Ben owns tactics.
        var d = s.Check(Area.Tactics);
        Assert.Equal(expected, d.Result);
        if (expected != AccessResult.Allowed) Assert.Equal("Ben", d.Owner);
    }

    [Fact]
    public void OwnerIsAlwaysAllowedAndUnknownScreensAreAllowed()
    {
        var s = Trio();
        s.State.LockMode = LockMode.Block;
        s.Assign(Area.Tactics, "Adam");
        Assert.Equal(AccessResult.Allowed, s.Check(Area.Tactics).Result);
        Assert.Equal(AccessResult.Allowed, s.Check(null).Result);
    }

    [Fact]
    public void PassToNextUsesQueueThenRotation()
    {
        var s = Trio();
        s.RequestControl("Cal");
        s.PassToNext();
        Assert.Equal("Cal", s.Controller);
        Assert.Empty(s.State.ControlQueue);
        s.PassToNext();
        Assert.Equal("Adam", s.Controller); // wraps around
    }

    [Fact]
    public void RequestingTwiceDoesNotDuplicate()
    {
        var s = Trio();
        s.RequestControl("Ben");
        s.RequestControl("Ben");
        s.RequestControl("Adam"); // already controlling
        Assert.Equal(new[] { "Ben" }, s.State.ControlQueue);
    }

    [Fact]
    public void MajorityApprovesWithTwoOfThree()
    {
        var s = Trio();
        var p = s.Propose("Adam", "Sign a left back for up to 20m", Area.Transfers);
        Assert.Equal(ProposalStatus.Open, p.Status);
        s.Vote(p.Id, "Ben", true);
        Assert.Equal(ProposalStatus.Approved, p.Status);
    }

    [Fact]
    public void MajorityRejectsWhenApprovalImpossible()
    {
        var s = Trio();
        var p = s.Propose("Adam", "Sack the assistant");
        s.Vote(p.Id, "Ben", false);
        Assert.Equal(ProposalStatus.Open, p.Status);
        s.Vote(p.Id, "Cal", false);
        Assert.Equal(ProposalStatus.Rejected, p.Status);
    }

    [Fact]
    public void UnanimousNeedsEveryone()
    {
        var s = Trio();
        s.State.VoteRule = VoteRule.Unanimous;
        var p = s.Propose("Adam", "Switch to a back three");
        s.Vote(p.Id, "Ben", true);
        Assert.Equal(ProposalStatus.Open, p.Status);
        s.Vote(p.Id, "Cal", true);
        Assert.Equal(ProposalStatus.Approved, p.Status);
    }

    [Fact]
    public void SoloManagerProposalPassesImmediately()
    {
        var s = new CoopSession();
        s.AddManager("Adam");
        var p = s.Propose("Adam", "Anything");
        Assert.Equal(ProposalStatus.Approved, p.Status);
    }

    [Fact]
    public void ClosedProposalsCannotBeVotedOn()
    {
        var s = Trio();
        var p = s.Propose("Adam", "x");
        s.Vote(p.Id, "Ben", true);
        Assert.Throws<InvalidOperationException>(() => s.Vote(p.Id, "Cal", false));
    }

    [Fact]
    public void OnlyAuthorCanWithdraw()
    {
        var s = Trio();
        var p = s.Propose("Adam", "x");
        Assert.Throws<InvalidOperationException>(() => s.Withdraw(p.Id, "Ben"));
        s.Withdraw(p.Id, "adam");
        Assert.Equal(ProposalStatus.Withdrawn, p.Status);
    }

    [Fact]
    public void RemovingManagerFixesControlQueueAndReevaluates()
    {
        var s = new CoopSession();
        s.AddManager("Adam");
        s.AddManager("Ben");
        s.AddManager("Cal");
        s.AddManager("Dan");
        // 4 managers, majority needs 3. Adam + Ben yes = 2, open.
        var p = s.Propose("Adam", "x");
        s.Vote(p.Id, "Ben", true);
        Assert.Equal(ProposalStatus.Open, p.Status);
        s.RequestControl("Dan");
        s.RemoveManager("Dan"); // now 3 managers, majority 2
        Assert.Equal(ProposalStatus.Approved, p.Status);
        Assert.Empty(s.State.ControlQueue);

        s.RemoveManager("Adam"); // controller leaves
        Assert.Equal("Ben", s.Controller);
    }

    [Fact]
    public void SessionRoundTripsThroughJson()
    {
        var s = Trio();
        s.Assign(Area.Transfers, "Ben");
        s.State.LockMode = LockMode.Block;
        s.Propose("Cal", "Sell the striker", Area.Transfers);

        var json = SessionStore.Serialize(s.State);
        var restored = new CoopSession(SessionStore.Deserialize(json));

        Assert.Equal("Ben", restored.OwnerOf(Area.Transfers)!.Name);
        Assert.Equal(LockMode.Block, restored.State.LockMode);
        Assert.Single(restored.OpenProposals);
        Assert.True(restored.OpenProposals.First().Votes.ContainsKey("cal")); // case-insensitive after load
        Assert.Contains("\"Transfers\"", json); // enums as names, readable by hand
    }

    [Fact]
    public void LogRaisesReadableLines()
    {
        var s = new CoopSession();
        string? last = null;
        s.Log += l => last = l;
        s.AddManager("Adam");
        Assert.Equal("Adam joined the club.", last);
    }
}

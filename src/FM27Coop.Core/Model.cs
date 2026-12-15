using System;
using System.Collections.Generic;

namespace FM27Coop.Core;

/// <summary>Areas of the club that can be owned by a co-manager.</summary>
public enum Area
{
    Squad,
    Tactics,
    Training,
    Transfers,
    Contracts,
    Scouting,
    Youth,
    Staff,
    Finances,
    Media,
    Match,
}

/// <summary>How strictly role ownership is enforced for whoever holds control.</summary>
public enum LockMode
{
    /// <summary>Roles are shown but never enforced.</summary>
    Off,
    /// <summary>A banner warns when the controller is outside their roles.</summary>
    Warn,
    /// <summary>The game UI is disabled until control passes to an owner.</summary>
    Block,
}

/// <summary>How many yes votes a proposal needs.</summary>
public enum VoteRule
{
    Majority,
    Unanimous,
}

public enum ProposalStatus
{
    Open,
    Approved,
    Rejected,
    Withdrawn,
}

public sealed class CoManager
{
    public string Name { get; set; } = "";
    public HashSet<Area> Areas { get; set; } = new();
}

public sealed class Proposal
{
    public int Id { get; set; }
    public string Author { get; set; } = "";
    public string Text { get; set; } = "";
    public Area? Area { get; set; }
    public DateTime CreatedUtc { get; set; }
    public ProposalStatus Status { get; set; } = ProposalStatus.Open;
    /// <summary>Voter name to vote (true = yes).</summary>
    public Dictionary<string, bool> Votes
    {
        get => _votes;
        // Re-wrap so names stay case-insensitive after loading from JSON.
        set => _votes = new Dictionary<string, bool>(value ?? new(), StringComparer.OrdinalIgnoreCase);
    }
    private Dictionary<string, bool> _votes = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Serializable snapshot of a co-op session.</summary>
public sealed class SessionState
{
    public List<CoManager> Managers { get; set; } = new();
    public string? Controller { get; set; }
    public List<string> ControlQueue { get; set; } = new();
    public LockMode LockMode { get; set; } = LockMode.Warn;
    public VoteRule VoteRule { get; set; } = VoteRule.Majority;
    public List<Proposal> Proposals { get; set; } = new();
    public int NextProposalId { get; set; } = 1;
}

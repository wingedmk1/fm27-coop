using System;
using System.Collections.Generic;
using System.Linq;

namespace FM27Coop.Core;

/// <summary>
/// Rules for a group of humans sharing one club: who owns which areas, who
/// currently holds the controls, and the proposals they vote on.
/// Pure logic with no Unity or game dependency, so it is unit tested and can be
/// shared by the host and by future networked clients.
/// </summary>
public sealed class CoopSession
{
    private readonly Func<DateTime> _clock;

    public SessionState State { get; }

    /// <summary>Raised with a human-readable line whenever something notable happens.</summary>
    public event Action<string>? Log;

    public CoopSession(SessionState? state = null, Func<DateTime>? clock = null)
    {
        State = state ?? new SessionState();
        _clock = clock ?? (() => DateTime.UtcNow);
    }

    public IReadOnlyList<CoManager> Managers => State.Managers;

    public CoManager? Find(string name) =>
        State.Managers.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    // ---------------------------------------------------------------- managers

    public CoManager AddManager(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new ArgumentException("Name is required.", nameof(name));
        if (Find(name) != null) throw new InvalidOperationException($"{name} is already in the session.");

        var m = new CoManager { Name = name };
        State.Managers.Add(m);
        State.Controller ??= m.Name;
        Emit($"{name} joined the club.");
        return m;
    }

    public void RemoveManager(string name)
    {
        var m = Require(name);
        State.Managers.Remove(m);
        State.ControlQueue.RemoveAll(n => Same(n, m.Name));
        if (Same(State.Controller, m.Name))
            State.Controller = State.Managers.FirstOrDefault()?.Name;

        // Votes from someone who left no longer count; re-evaluate open proposals.
        foreach (var p in State.Proposals.Where(p => p.Status == ProposalStatus.Open))
        {
            p.Votes.Remove(m.Name);
            Evaluate(p);
        }
        Emit($"{m.Name} left the club.");
    }

    // ------------------------------------------------------------------- roles

    /// <summary>Gives an area to a manager, taking it from anyone who owned it.</summary>
    public void Assign(Area area, string name)
    {
        var m = Require(name);
        foreach (var other in State.Managers) other.Areas.Remove(area);
        m.Areas.Add(area);
        Emit($"{m.Name} now owns {area}.");
    }

    /// <summary>Makes an area shared again (anyone may act on it).</summary>
    public void Unassign(Area area)
    {
        foreach (var m in State.Managers) m.Areas.Remove(area);
        Emit($"{area} is now shared.");
    }

    public CoManager? OwnerOf(Area area) => State.Managers.FirstOrDefault(m => m.Areas.Contains(area));

    /// <summary>True when the manager owns the area or nobody does.</summary>
    public bool CanAct(string? name, Area area)
    {
        var owner = OwnerOf(area);
        return owner == null || Same(owner.Name, name);
    }

    /// <summary>
    /// Decides what the overlay should do for the current controller on a screen
    /// that belongs to <paramref name="area"/> (null when the screen is unknown).
    /// </summary>
    public AccessDecision Check(Area? area)
    {
        if (area == null || State.LockMode == LockMode.Off || State.Controller == null)
            return AccessDecision.Allowed;
        if (CanAct(State.Controller, area.Value))
            return AccessDecision.Allowed;
        var owner = OwnerOf(area.Value)!;
        return new AccessDecision(
            State.LockMode == LockMode.Block ? AccessResult.Blocked : AccessResult.Warned,
            area, owner.Name);
    }

    // ----------------------------------------------------------------- control

    public string? Controller => State.Controller;

    /// <summary>Hands the controls to a named manager and drops them from the queue.</summary>
    public void PassControl(string name)
    {
        var m = Require(name);
        State.Controller = m.Name;
        State.ControlQueue.RemoveAll(n => Same(n, m.Name));
        Emit($"{m.Name} has the controls.");
    }

    /// <summary>Hands control to the next in the queue, or the next manager in order.</summary>
    public void PassToNext()
    {
        if (State.Managers.Count == 0) return;
        if (State.ControlQueue.Count > 0)
        {
            PassControl(State.ControlQueue[0]);
            return;
        }
        var idx = State.Managers.FindIndex(m => Same(m.Name, State.Controller));
        PassControl(State.Managers[(idx + 1) % State.Managers.Count].Name);
    }

    /// <summary>Asks for the controls; queued in order of asking.</summary>
    public void RequestControl(string name)
    {
        var m = Require(name);
        if (Same(State.Controller, m.Name) || State.ControlQueue.Any(n => Same(n, m.Name))) return;
        State.ControlQueue.Add(m.Name);
        Emit($"{m.Name} asked for the controls.");
    }

    // --------------------------------------------------------------- proposals

    public Proposal Propose(string author, string text, Area? area = null)
    {
        var m = Require(author);
        text = (text ?? "").Trim();
        if (text.Length == 0) throw new ArgumentException("Proposal text is required.", nameof(text));

        var p = new Proposal
        {
            Id = State.NextProposalId++,
            Author = m.Name,
            Text = text,
            Area = area,
            CreatedUtc = _clock(),
        };
        p.Votes[m.Name] = true; // proposing counts as a yes
        State.Proposals.Add(p);
        Emit($"#{p.Id} {m.Name} proposes: {text}");
        Evaluate(p);
        return p;
    }

    public void Vote(int proposalId, string voter, bool yes)
    {
        var m = Require(voter);
        var p = RequireProposal(proposalId);
        if (p.Status != ProposalStatus.Open)
            throw new InvalidOperationException($"#{p.Id} is already {p.Status}.");
        p.Votes[m.Name] = yes;
        Emit($"#{p.Id} {m.Name} votes {(yes ? "yes" : "no")}.");
        Evaluate(p);
    }

    public void Withdraw(int proposalId, string by)
    {
        var p = RequireProposal(proposalId);
        if (!Same(p.Author, by)) throw new InvalidOperationException("Only the author can withdraw a proposal.");
        if (p.Status != ProposalStatus.Open) return;
        p.Status = ProposalStatus.Withdrawn;
        Emit($"#{p.Id} withdrawn.");
    }

    public IEnumerable<Proposal> OpenProposals => State.Proposals.Where(p => p.Status == ProposalStatus.Open);

    /// <summary>Yes votes needed for approval given the current number of managers.</summary>
    public int YesNeeded => State.VoteRule == VoteRule.Unanimous
        ? State.Managers.Count
        : State.Managers.Count / 2 + 1;

    private void Evaluate(Proposal p)
    {
        if (p.Status != ProposalStatus.Open) return;
        int total = State.Managers.Count;
        int yes = p.Votes.Count(v => v.Value && Find(v.Key) != null);
        int no = p.Votes.Count(v => !v.Value && Find(v.Key) != null);
        int needed = YesNeeded;

        if (yes >= needed)
        {
            p.Status = ProposalStatus.Approved;
            Emit($"#{p.Id} APPROVED ({yes}/{total}): {p.Text}");
        }
        else if (total - no < needed)
        {
            p.Status = ProposalStatus.Rejected;
            Emit($"#{p.Id} rejected ({no} against): {p.Text}");
        }
    }

    // ----------------------------------------------------------------- helpers

    private CoManager Require(string name) =>
        Find(name) ?? throw new InvalidOperationException($"No co-manager called '{name}'.");

    private Proposal RequireProposal(int id) =>
        State.Proposals.FirstOrDefault(p => p.Id == id)
        ?? throw new InvalidOperationException($"No proposal #{id}.");

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private void Emit(string line) => Log?.Invoke(line);
}

public enum AccessResult { Allowed, Warned, Blocked }

public readonly record struct AccessDecision(AccessResult Result, Area? Area = null, string? Owner = null)
{
    public static readonly AccessDecision Allowed = new(AccessResult.Allowed);
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FM27Coop.Core;

/// <summary>One rule: if any keyword appears in a screen's title text, the screen belongs to Area.</summary>
public sealed class ScreenRule
{
    public Area Area { get; set; }
    public List<string> Keywords { get; set; } = new();
}

/// <summary>
/// Maps the visible text of an FM27 screen to the club area it belongs to.
/// FM27's internal screen ids are not documented, so this works from text the
/// player can see (titles, tabs, breadcrumbs). Rules live in a JSON file next to
/// the plugin so they can be tuned with the in-game UI dump (F7) after a patch
/// or for a non-English game.
/// </summary>
public sealed class ScreenMap
{
    public List<ScreenRule> Rules { get; set; } = new();

    /// <summary>
    /// Returns the area for the screen. Title candidates (headings, breadcrumbs)
    /// are checked first, in order, so the most specific heading wins. Rules are
    /// tried in file order within each candidate.
    /// </summary>
    public Area? Resolve(IEnumerable<string> titleCandidates)
    {
        foreach (var raw in titleCandidates)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var text = raw.Trim();
            foreach (var rule in Rules)
                foreach (var kw in rule.Keywords)
                    if (Matches(text, kw))
                        return rule.Area;
        }
        return null;
    }

    /// <summary>Whole-word, case-insensitive match so "Training" doesn't hit "Retraining".</summary>
    private static bool Matches(string text, string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return false;
        int i = 0;
        while ((i = text.IndexOf(keyword, i, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            bool startOk = i == 0 || !char.IsLetterOrDigit(text[i - 1]);
            int end = i + keyword.Length;
            bool endOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (startOk && endOk) return true;
            i = end;
        }
        return false;
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static ScreenMap FromJson(string json) =>
        JsonSerializer.Deserialize<ScreenMap>(json, Json) ?? new ScreenMap();

    /// <summary>
    /// Starting rules for an English FM27 game. These are best guesses from FM's
    /// usual menu names and should be checked against an F7 dump.
    /// More specific rules come first.
    /// </summary>
    public static ScreenMap Default() => new()
    {
        Rules =
        {
            R(Area.Contracts, "Contract Offer", "Contract Negotiation", "Contracts", "Renew Contract", "Release Player"),
            R(Area.Transfers, "Transfer Offer", "Make Offer", "Transfers", "Transfer Centre", "Transfer Center", "Loan Offer", "Negotiation", "Transfer Budget"),
            R(Area.Scouting, "Scouting", "Recruitment", "Recruitment Focus", "Player Search", "Shortlist", "Scout Report"),
            R(Area.Youth, "Development Centre", "Development Center", "Youth Intake", "Academy", "Loans"),
            R(Area.Tactics, "Tactics", "Team Instructions", "Player Instructions", "Set Pieces", "Opposition Instructions"),
            R(Area.Training, "Training", "Individual Training", "Medical Centre", "Medical Center"),
            R(Area.Staff, "Staff", "Responsibilities", "Coaching Staff", "Staff Search"),
            R(Area.Finances, "Finances", "Club Vision", "Facilities", "Board Requests"),
            R(Area.Media, "Press Conference", "Media", "Team Talk", "Interview", "Social Feed"),
            R(Area.Match, "Match Day", "Match Preview", "Live Match", "Match Overview"),
            R(Area.Squad, "Squad", "Selection", "Dynamics", "Squad Planner"),
        },
    };

    private static ScreenRule R(Area area, params string[] keywords) =>
        new() { Area = area, Keywords = keywords.ToList() };
}

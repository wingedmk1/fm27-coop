using System;
using System.Linq;
using FM27Coop.Core;
using UnityEngine;

namespace FM27Coop;

/// <summary>
/// The co-op overlay, drawn with IMGUI on top of FM's UI: a status bar, the lock
/// screen, and the panel (F8) with Club, Votes, Log and Settings tabs.
/// Uses plain GUI calls with explicit rects (no GUILayout, no window callbacks),
/// which are the most reliable IMGUI calls under IL2CPP.
/// </summary>
internal sealed class Overlay
{
    private enum Tab { Club, Votes, Log, Settings }

    private readonly CoopBehaviour _c;
    private Tab _tab = Tab.Club;
    private string _newName = "";
    private string _proposalText = "";
    private int _proposalAreaIdx; // 0 = none, else (Area)idx-1
    private int _logScroll;

    private Texture2D? _dark, _amber, _red, _green;
    private GUIStyle? _label, _small, _title, _center, _wrap;

    public bool PanelOpen;

    private const float PanelW = 480, PanelH = 620, Row = 26, Pad = 10;

    public Overlay(CoopBehaviour c) => _c = c;

    private CoopSession S => _c.Session;

    public void Draw()
    {
        EnsureStyles();

        if (_c.Access.Result == AccessResult.Blocked) DrawLock();
        else if (_c.Access.Result == AccessResult.Warned) DrawWarn();

        if (Plugin.Settings.ShowBar.Value) DrawBar();
        if (PanelOpen) DrawPanel();
        DrawToast();
    }

    // -------------------------------------------------------------- status bar

    private void DrawBar()
    {
        float w = 560, h = 28, x = (Screen.width - w) / 2f, y = 4;
        Fill(new Rect(x, y, w, h), _dark!);

        string who = S.Controller ?? "nobody (open the panel to add co-managers)";
        string area = _c.CurrentArea is { } a
            ? $"{a}{(S.OwnerOf(a) is { } o ? $" ({o.Name})" : " (shared)")}"
            : "unmapped screen";
        string queue = S.State.ControlQueue.Count > 0 ? $"  |  next: {string.Join(", ", S.State.ControlQueue)}" : "";
        int open = S.OpenProposals.Count();
        string votes = open > 0 ? $"  |  {open} vote{(open == 1 ? "" : "s")} open" : "";

        GUI.Label(new Rect(x + 8, y + 4, w - 150, h), $"Controls: {who}  |  {area}{queue}{votes}", _label);
        if (GUI.Button(new Rect(x + w - 140, y + 3, 64, h - 6), "Pass")) _c.PassToNext();
        if (GUI.Button(new Rect(x + w - 72, y + 3, 64, h - 6), PanelOpen ? "Close" : "Co-op")) PanelOpen = !PanelOpen;
    }

    // ------------------------------------------------------------- lock + warn

    private void DrawLock()
    {
        var d = _c.Access;
        var full = new Rect(0, 0, Screen.width, Screen.height);
        Fill(full, _dark!);

        float w = 520, h = 210, x = (Screen.width - w) / 2f, y = (Screen.height - h) / 2f;
        Fill(new Rect(x, y, w, h), _red!);
        GUI.Label(new Rect(x, y + 16, w, 34), $"{d.Area} belongs to {d.Owner}", _title);
        GUI.Label(new Rect(x + 20, y + 56, w - 40, 50),
            $"{S.Controller} has the controls but doesn't own {d.Area}. Hand over to {d.Owner}, or override once (everyone sees it in the log).",
            _wrap);

        if (GUI.Button(new Rect(x + 20, y + 120, 230, 34), $"Pass controls to {d.Owner}")) _c.PassTo(d.Owner!);
        if (GUI.Button(new Rect(x + 270, y + 120, 230, 34), "Override once")) _c.OverrideOnce();
        GUI.Label(new Rect(x, y + 168, w, 24), "Tip: switch lock mode to Warn in Co-op > Settings for a softer rule.", _center);
    }

    private void DrawWarn()
    {
        var d = _c.Access;
        float w = 560, h = 30, x = (Screen.width - w) / 2f, y = 36;
        Fill(new Rect(x, y, w, h), _amber!);
        GUI.Label(new Rect(x + 8, y + 5, w - 200, h), $"{d.Area} is {d.Owner}'s area", _label);
        if (GUI.Button(new Rect(x + w - 190, y + 3, 182, h - 6), $"Pass to {d.Owner}")) _c.PassTo(d.Owner!);
    }

    private void DrawToast()
    {
        if (_c.Toast == null || Time.unscaledTime > _c.ToastUntil) return;
        float w = 620, h = 34, x = (Screen.width - w) / 2f, y = Screen.height - h - 24;
        Fill(new Rect(x, y, w, h), _green!);
        GUI.Label(new Rect(x, y + 7, w, h), _c.Toast, _center);
    }

    // ------------------------------------------------------------------- panel

    private void DrawPanel()
    {
        float x = Screen.width - PanelW - 16, y = 40;
        var box = new Rect(x, y, PanelW, PanelH);
        Fill(box, _dark!);
        GUI.Box(box, "");

        var tabs = Enum.GetValues(typeof(Tab)).Cast<Tab>().ToArray();
        float tw = (PanelW - 2 * Pad) / tabs.Length;
        for (int i = 0; i < tabs.Length; i++)
        {
            string label = tabs[i] == Tab.Votes && S.OpenProposals.Any() ? $"Votes ({S.OpenProposals.Count()})" : tabs[i].ToString();
            if (GUI.Toggle(new Rect(x + Pad + i * tw, y + Pad, tw - 4, Row), _tab == tabs[i], label, GUI.skin.button))
                _tab = tabs[i];
        }

        var area = new Rect(x + Pad, y + Pad + Row + 8, PanelW - 2 * Pad, PanelH - 2 * Pad - Row - 8);
        switch (_tab)
        {
            case Tab.Club: DrawClub(area); break;
            case Tab.Votes: DrawVotes(area); break;
            case Tab.Log: DrawLog(area); break;
            case Tab.Settings: DrawSettings(area); break;
        }
    }

    private void DrawClub(Rect r)
    {
        float y = r.y;

        GUI.Label(new Rect(r.x, y, r.width, Row), "Co-managers (click a name to hand them the controls)", _small);
        y += Row;
        foreach (var m in S.Managers.ToList())
        {
            bool has = string.Equals(m.Name, S.Controller, StringComparison.OrdinalIgnoreCase);
            if (GUI.Button(new Rect(r.x, y, 200, Row - 2), has ? $"> {m.Name} (controls)" : m.Name)) _c.PassTo(m.Name);
            if (GUI.Button(new Rect(r.x + 206, y, 110, Row - 2), "Ask for control")) _c.Try(() => S.RequestControl(m.Name));
            if (GUI.Button(new Rect(r.x + 322, y, 70, Row - 2), "Remove")) _c.Try(() => S.RemoveManager(m.Name));
            y += Row;
        }
        _newName = GUI.TextField(new Rect(r.x, y + 2, 200, Row - 4), _newName ?? "", 24);
        if (GUI.Button(new Rect(r.x + 206, y, 110, Row - 2), "Add"))
        {
            var n = _newName;
            _c.Try(() => { S.AddManager(n); _newName = ""; });
        }
        y += Row + 10;

        GUI.Label(new Rect(r.x, y, r.width, Row), "Roles (click to cycle owner: shared > each co-manager)", _small);
        y += Row;
        var areas = Enum.GetValues(typeof(Area)).Cast<Area>().ToArray();
        float colW = r.width / 2f;
        for (int i = 0; i < areas.Length; i++)
        {
            var a = areas[i];
            float cx = r.x + (i % 2) * colW, cy = y + (i / 2) * Row;
            GUI.Label(new Rect(cx, cy + 3, 90, Row), a.ToString(), _label);
            string owner = S.OwnerOf(a)?.Name ?? "shared";
            if (GUI.Button(new Rect(cx + 92, cy, colW - 100, Row - 2), owner)) CycleOwner(a);
        }
    }

    private void CycleOwner(Area a)
    {
        if (S.Managers.Count == 0) { _c.ShowToast("Add a co-manager first."); return; }
        var owner = S.OwnerOf(a);
        int idx = owner == null ? -1 : S.Managers.ToList().IndexOf(owner);
        if (idx + 1 >= S.Managers.Count) S.Unassign(a);
        else S.Assign(a, S.Managers[idx + 1].Name);
    }

    private void DrawVotes(Rect r)
    {
        float y = r.y;
        string rule = S.State.VoteRule == VoteRule.Unanimous ? "everyone" : "a majority";
        GUI.Label(new Rect(r.x, y, r.width, Row), $"New proposal by {S.Controller ?? "?"} (needs {rule}: {S.YesNeeded} yes)", _small);
        y += Row;
        _proposalText = GUI.TextField(new Rect(r.x, y, r.width, Row - 2), _proposalText ?? "", 140);
        y += Row;

        var areas = Enum.GetValues(typeof(Area)).Cast<Area>().ToArray();
        string areaLabel = _proposalAreaIdx == 0 ? "Area: none" : $"Area: {areas[_proposalAreaIdx - 1]}";
        if (GUI.Button(new Rect(r.x, y, 160, Row - 2), areaLabel)) _proposalAreaIdx = (_proposalAreaIdx + 1) % (areas.Length + 1);
        if (GUI.Button(new Rect(r.x + r.width - 120, y, 120, Row - 2), "Propose") && S.Controller != null)
        {
            var text = _proposalText;
            Area? pa = _proposalAreaIdx == 0 ? null : areas[_proposalAreaIdx - 1];
            _c.Try(() => { S.Propose(S.Controller!, text, pa); _proposalText = ""; });
        }
        y += Row + 10;

        GUI.Label(new Rect(r.x, y, r.width, Row), "Open votes: each person clicks their own Yes or No", _small);
        y += Row;
        foreach (var p in S.OpenProposals.ToList())
        {
            if (y > r.yMax - Row * 3) break;
            GUI.Label(new Rect(r.x, y, r.width - 90, Row * 1.6f), $"#{p.Id} {p.Author}: {p.Text}" + (p.Area is { } pa ? $" [{pa}]" : ""), _wrap);
            if (string.Equals(p.Author, S.Controller, StringComparison.OrdinalIgnoreCase)
                && GUI.Button(new Rect(r.x + r.width - 84, y, 84, Row - 2), "Withdraw"))
                _c.Try(() => S.Withdraw(p.Id, p.Author));
            y += Row * 1.6f;

            float bx = r.x + 10;
            foreach (var m in S.Managers)
            {
                p.Votes.TryGetValue(m.Name, out var v);
                bool voted = p.Votes.ContainsKey(m.Name);
                string mark = voted ? (v ? "Y" : "N") : "-";
                GUI.Label(new Rect(bx, y + 3, 90, Row), $"{m.Name} [{mark}]", _label);
                if (GUI.Button(new Rect(bx + 92, y, 34, Row - 2), "Yes")) _c.Try(() => S.Vote(p.Id, m.Name, true));
                if (GUI.Button(new Rect(bx + 128, y, 34, Row - 2), "No")) _c.Try(() => S.Vote(p.Id, m.Name, false));
                bx += 172;
                if (bx + 170 > r.xMax) { bx = r.x + 10; y += Row; }
            }
            y += Row + 8;
        }

        var recent = S.State.Proposals.Where(p => p.Status != ProposalStatus.Open).Reverse().Take(4).ToList();
        if (recent.Count > 0 && y < r.yMax - Row * 2)
        {
            GUI.Label(new Rect(r.x, y, r.width, Row), "Recently decided", _small);
            y += Row;
            foreach (var p in recent)
            {
                if (y > r.yMax - Row) break;
                GUI.Label(new Rect(r.x, y, r.width, Row), $"#{p.Id} {p.Status}: {p.Text}", _label);
                y += Row;
            }
        }
    }

    private void DrawLog(Rect r)
    {
        int visible = (int)((r.height - Row) / 20f);
        var lines = _c.LogLines;
        int maxScroll = Math.Max(0, lines.Count - visible);
        _logScroll = Math.Clamp(_logScroll, 0, maxScroll);
        int start = Math.Max(0, lines.Count - visible - _logScroll);

        for (int i = 0; i < visible && start + i < lines.Count; i++)
            GUI.Label(new Rect(r.x, r.y + i * 20, r.width, 20), lines[start + i], _label);

        float by = r.yMax - Row;
        if (GUI.Button(new Rect(r.x, by, 90, Row - 2), "Older")) _logScroll = Math.Min(maxScroll, _logScroll + visible);
        if (GUI.Button(new Rect(r.x + 96, by, 90, Row - 2), "Newer")) _logScroll = Math.Max(0, _logScroll - visible);
    }

    private void DrawSettings(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, Row), "Lock mode: what happens on a screen you don't own", _small);
        y += Row;
        foreach (var mode in new[] { LockMode.Off, LockMode.Warn, LockMode.Block })
        {
            if (GUI.Toggle(new Rect(r.x + (int)mode * 120, y, 114, Row - 2), S.State.LockMode == mode, mode.ToString(), GUI.skin.button)
                && S.State.LockMode != mode)
            {
                S.State.LockMode = mode;
                _c.ShowToast($"Lock mode: {mode}");
                SaveQuietly();
            }
        }
        y += Row + 10;

        GUI.Label(new Rect(r.x, y, r.width, Row), "Votes pass with", _small);
        y += Row;
        foreach (var rule in new[] { VoteRule.Majority, VoteRule.Unanimous })
        {
            if (GUI.Toggle(new Rect(r.x + (int)rule * 120, y, 114, Row - 2), S.State.VoteRule == rule, rule.ToString(), GUI.skin.button)
                && S.State.VoteRule != rule)
            {
                S.State.VoteRule = rule;
                SaveQuietly();
            }
        }
        y += Row + 10;

        GUI.Label(new Rect(r.x, y, r.width, Row), "Screen detection", _small);
        y += Row;
        GUI.Label(new Rect(r.x, y, r.width, Row), $"This screen: {(_c.CurrentArea?.ToString() ?? "not mapped")}", _label);
        y += Row;
        if (GUI.Button(new Rect(r.x, y, 200, Row - 2), "Write UI dump (Shift+F8)")) _c.DumpUi();
        if (GUI.Button(new Rect(r.x + 206, y, 200, Row - 2), "Reload screen rules")) _c.ReloadScreens();
        y += Row;
        GUI.Label(new Rect(r.x, y, r.width, Row * 2.2f),
            "Rules live in BepInEx\\config\\FM27Coop\\screens.json. Add a keyword from the dump to the right area, then reload.", _wrap);
        y += Row * 2.4f;

        if (GUI.Button(new Rect(r.x, r.yMax - Row, 200, Row - 2), "Reset session")) _c.ResetSession();
    }

    private void SaveQuietly()
    {
        try { SessionStore.Save(Plugin.Settings.SessionPath, S.State); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Could not save session: {e.Message}"); }
    }

    // ------------------------------------------------------------------ styles

    private void EnsureStyles()
    {
        if (_label != null) return;
        _dark = Solid(new Color(0.06f, 0.07f, 0.09f, 0.88f));
        _amber = Solid(new Color(0.55f, 0.38f, 0.05f, 0.95f));
        _red = Solid(new Color(0.42f, 0.10f, 0.10f, 0.97f));
        _green = Solid(new Color(0.08f, 0.35f, 0.18f, 0.95f));

        _label = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        _label.normal.textColor = Color.white;
        _small = new GUIStyle(_label) { fontSize = 12, fontStyle = FontStyle.Bold };
        _small.normal.textColor = new Color(0.75f, 0.85f, 1f);
        _title = new GUIStyle(_label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _center = new GUIStyle(_label) { alignment = TextAnchor.UpperCenter };
        _wrap = new GUIStyle(_label) { wordWrap = true };
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    private static void Fill(Rect r, Texture2D tex) => GUI.DrawTexture(r, tex);
}

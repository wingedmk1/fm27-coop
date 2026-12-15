using System;
using System.Collections.Generic;
using System.IO;
using FM27Coop.Core;
using FM27Coop.Game;
using UnityEngine;

namespace FM27Coop;

/// <summary>
/// Runs inside the host's game: works out which club area the current screen
/// belongs to, enforces roles for whoever holds the controls, and draws the
/// co-op overlay.
/// </summary>
public sealed class CoopBehaviour : MonoBehaviour
{
    public CoopBehaviour(IntPtr ptr) : base(ptr) { }

    internal CoopSession Session { get; private set; } = null!;
    internal ScreenMap Screens { get; private set; } = null!;
    internal Area? CurrentArea { get; private set; }
    internal AccessDecision Access { get; private set; } = AccessDecision.Allowed;
    internal readonly List<string> LogLines = new();

    /// <summary>Area the controller chose to override; cleared when they leave it or control passes.</summary>
    internal Area? OverrideArea;
    private string? _overrideBy;

    internal string? Toast;
    internal float ToastUntil;

    private readonly Hotkeys _keys = new();
    private readonly UiProbe _probe = new();
    private readonly UiGate _gate = new();
    private Overlay _overlay = null!;
    private int _panelKey, _passKey;
    private float _nextProbe;
    private List<string> _lastCandidates = new();

    private void Awake()
    {
        var s = Plugin.Settings;
        _panelKey = Hotkeys.Parse(s.PanelKey.Value);
        _passKey = Hotkeys.Parse(s.PassKey.Value);

        Screens = LoadScreens(s.ScreenRulesPath);
        Session = new CoopSession(LoadSession(s.SessionPath));
        Session.Log += OnSessionLog;
        _overlay = new Overlay(this);
    }

    private void Update()
    {
        try
        {
            if (_keys.Pressed(_panelKey))
            {
                if (Hotkeys.ShiftHeld) DumpUi();
                else _overlay.PanelOpen = !_overlay.PanelOpen;
            }
            if (_keys.Pressed(_passKey)) PassToNext();

            if (Time.unscaledTime >= _nextProbe)
            {
                _nextProbe = Time.unscaledTime + Plugin.Settings.ProbeInterval.Value;
                ProbeScreen();
            }
        }
        catch (Exception e)
        {
            // Never let a probe error take the game down; log and carry on.
            Plugin.Logger.LogError(e);
            _nextProbe = Time.unscaledTime + 2f;
        }
    }

    private void OnGUI()
    {
        try { _overlay.Draw(); }
        catch (Exception e) { Plugin.Logger.LogError(e); }
    }

    private void OnDestroy() => _gate.Release();

    // ------------------------------------------------------------------ screen

    private void ProbeScreen()
    {
        _lastCandidates = _probe.TitleCandidates(Plugin.Settings.TitleFontSize.Value);
        CurrentArea = Screens.Resolve(_lastCandidates);

        if (OverrideArea != null && (CurrentArea != OverrideArea || !string.Equals(_overrideBy, Session.Controller, StringComparison.OrdinalIgnoreCase)))
            OverrideArea = null;

        Access = OverrideArea != null ? AccessDecision.Allowed : Session.Check(CurrentArea);

        if (Access.Result == AccessResult.Blocked) _gate.Block();
        else if (_gate.IsBlocking) _gate.Release();
    }

    // ----------------------------------------------------------------- actions

    internal void PassToNext()
    {
        Session.PassToNext();
        ProbeScreen();
    }

    internal void PassTo(string name)
    {
        Session.PassControl(name);
        ProbeScreen();
    }

    /// <summary>Lets the controller use a locked screen once. Logged for everyone to see.</summary>
    internal void OverrideOnce()
    {
        if (CurrentArea == null || Session.Controller == null) return;
        OverrideArea = CurrentArea;
        _overrideBy = Session.Controller;
        OnSessionLog($"{Session.Controller} overrode the {CurrentArea} lock.");
        ProbeScreen();
    }

    internal void DumpUi()
    {
        var path = Plugin.Settings.DumpPath;
        UiProbe.Dump(path, _lastCandidates);
        ShowToast($"UI dump written to {path}");
        Plugin.Logger.LogInfo($"UI dump written to {path}");
    }

    internal void ReloadScreens()
    {
        Screens = LoadScreens(Plugin.Settings.ScreenRulesPath);
        ShowToast("Screen rules reloaded.");
    }

    internal void ResetSession()
    {
        Session.Log -= OnSessionLog;
        Session = new CoopSession(new SessionState());
        Session.Log += OnSessionLog;
        OverrideArea = null;
        OnSessionLog("Session reset.");
    }

    /// <summary>Runs a session change and shows any rule error as a toast instead of throwing.</summary>
    internal void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            ShowToast(e.Message);
        }
    }

    internal void ShowToast(string text, float seconds = 5f)
    {
        Toast = text;
        ToastUntil = Time.unscaledTime + seconds;
    }

    // ---------------------------------------------------------- persistence

    private void OnSessionLog(string line)
    {
        var stamped = $"{DateTime.Now:HH:mm} {line}";
        LogLines.Add(stamped);
        if (LogLines.Count > 200) LogLines.RemoveAt(0);
        Plugin.Logger.LogInfo(line);

        if (line.Contains("APPROVED") || line.Contains("rejected") || line.Contains("has the controls") || line.Contains("overrode"))
            ShowToast(line, 6f);

        try { SessionStore.Save(Plugin.Settings.SessionPath, Session.State); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Could not save session: {e.Message}"); }
    }

    private static SessionState LoadSession(string path)
    {
        try { return SessionStore.Load(path); }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Could not read {path} ({e.Message}); starting a new session.");
            return new SessionState();
        }
    }

    private static ScreenMap LoadScreens(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                var def = ScreenMap.Default();
                File.WriteAllText(path, def.ToJson());
                return def;
            }
            return ScreenMap.FromJson(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Could not read {path} ({e.Message}); using built-in screen rules.");
            return ScreenMap.Default();
        }
    }
}

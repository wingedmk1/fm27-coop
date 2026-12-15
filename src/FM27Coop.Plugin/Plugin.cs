using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace FM27Coop;

[BepInPlugin(Guid, Name, Version)]
public sealed class Plugin : BasePlugin
{
    public const string Guid = "fm27coop.sharedclub";
    public const string Name = "FM27 Co-op";
    public const string Version = "0.1.0";

    internal static ManualLogSource Logger { get; private set; } = null!;
    internal static Settings Settings { get; private set; } = null!;

    public override void Load()
    {
        Logger = Log;
        Settings = new Settings(Config);

        // BasePlugin.AddComponent registers the injected type with IL2CPP and puts it on a
        // persistent GameObject that survives scene loads.
        AddComponent<CoopBehaviour>();
        Logger.LogInfo($"{Name} {Version} loaded. Panel: {Settings.PanelKey.Value}, pass control: {Settings.PassKey.Value}, UI dump: Shift+{Settings.PanelKey.Value}.");
    }
}

internal sealed class Settings
{
    public ConfigEntry<string> PanelKey { get; }
    public ConfigEntry<string> PassKey { get; }
    public ConfigEntry<float> TitleFontSize { get; }
    public ConfigEntry<float> ProbeInterval { get; }
    public ConfigEntry<bool> ShowBar { get; }

    public string SessionPath { get; }
    public string ScreenRulesPath { get; }
    public string DumpPath { get; }

    public Settings(ConfigFile config)
    {
        PanelKey = config.Bind("Keys", "Panel", "F8", "Opens the co-op panel. Shift+this key writes a UI dump for tuning screen rules.");
        PassKey = config.Bind("Keys", "PassControl", "F7", "Passes the controls to the next co-manager (queue first, then in order).");
        TitleFontSize = config.Bind("Screens", "TitleFontSize", 20f, "Text at or above this font size counts as a screen title when working out which area a screen belongs to.");
        ProbeInterval = config.Bind("Screens", "ProbeIntervalSeconds", 0.4f, "How often the current screen is checked.");
        ShowBar = config.Bind("Overlay", "ShowStatusBar", true, "Shows the small bar with who has control and which area the screen belongs to.");

        var dir = Path.Combine(Paths.ConfigPath, "FM27Coop");
        Directory.CreateDirectory(dir);
        SessionPath = Path.Combine(dir, "session.json");
        ScreenRulesPath = Path.Combine(dir, "screens.json");
        DumpPath = Path.Combine(dir, "ui-dump.txt");
    }
}

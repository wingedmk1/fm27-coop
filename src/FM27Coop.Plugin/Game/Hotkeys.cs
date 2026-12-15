using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FM27Coop.Game;

/// <summary>
/// Reads hotkeys with Win32 calls. FM27 uses Unity's new Input System, so the
/// legacy UnityEngine.Input API isn't reliable; other FM27 mods take the same route.
/// Keys only fire while the FM window is in front (so Parsec guests pressing keys
/// in the host's game work, but typing in Discord doesn't).
/// </summary>
internal sealed class Hotkeys
{
    private const int VK_SHIFT = 0x10;
    private readonly Dictionary<int, bool> _wasDown = new();
    private readonly uint _pid = (uint)Process.GetCurrentProcess().Id;

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    /// <summary>Turns "F8" etc. into a virtual-key code. Supports F1-F12 and single letters/digits.</summary>
    public static int Parse(string key)
    {
        key = (key ?? "").Trim().ToUpperInvariant();
        if (key.Length >= 2 && key[0] == 'F' && int.TryParse(key.AsSpan(1), out var n) && n is >= 1 and <= 12)
            return 0x70 + n - 1;
        if (key.Length == 1 && char.IsLetterOrDigit(key[0]))
            return key[0];
        throw new ArgumentException($"Unsupported hotkey '{key}'. Use F1-F12 or a single letter or digit.");
    }

    public bool GameHasFocus()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        return pid == _pid;
    }

    public static bool ShiftHeld => (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

    /// <summary>True once per press (on the frame the key goes down).</summary>
    public bool Pressed(int vk)
    {
        bool down = (GetAsyncKeyState(vk) & 0x8000) != 0;
        _wasDown.TryGetValue(vk, out var was);
        _wasDown[vk] = down;
        return down && !was && GameHasFocus();
    }
}

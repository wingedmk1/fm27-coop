using System.Collections.Generic;
using UnityEngine.UIElements;

namespace FM27Coop.Game;

/// <summary>
/// Blocks input to FM's own UI while a screen is locked, by disabling the root of
/// each UI document. The co-op overlay is drawn with IMGUI, so its buttons keep
/// working and nobody can get stuck on a locked screen.
/// Only elements this class disabled are re-enabled.
/// </summary>
internal sealed class UiGate
{
    private readonly List<VisualElement> _disabled = new();

    public bool IsBlocking => _disabled.Count > 0;

    public void Block()
    {
        foreach (var doc in UiProbe.Documents())
        {
            var root = doc.rootVisualElement;
            if (root == null || !root.enabledSelf || Contains(root)) continue;
            root.SetEnabled(false);
            _disabled.Add(root);
        }
    }

    public void Release()
    {
        foreach (var root in _disabled)
        {
            // The element may have been destroyed with its screen; ignore that.
            try { root.SetEnabled(true); } catch { }
        }
        _disabled.Clear();
    }

    private bool Contains(VisualElement ve)
    {
        foreach (var d in _disabled)
            if (d.Pointer == ve.Pointer) return true;
        return false;
    }
}

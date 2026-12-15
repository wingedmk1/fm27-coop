using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Il2CppInterop.Runtime;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FM27Coop.Game;

/// <summary>
/// Reads FM27's UI Toolkit screens. It only reads what is on screen (it never
/// touches the save or game logic), the same approach as other FM27 mods.
/// </summary>
internal sealed class UiProbe
{
    private const int MaxDepth = 64;

    public sealed record TextItem(string Text, string Name, float FontSize, int Depth);

    /// <summary>All live UI documents. FM usually has one main panel plus popups.</summary>
    public static List<UIDocument> Documents()
    {
        var found = Object.FindObjectsOfType(Il2CppType.Of<UIDocument>());
        var docs = new List<UIDocument>();
        foreach (var o in found)
        {
            var d = o.TryCast<UIDocument>();
            if (d != null && d.rootVisualElement != null) docs.Add(d);
        }
        return docs;
    }

    /// <summary>
    /// Title candidates for the current screen, most likely first: text whose element
    /// name looks like a title/header/breadcrumb, then large text by font size.
    /// </summary>
    public List<string> TitleCandidates(float minTitleFont)
    {
        var items = new List<TextItem>();
        foreach (var doc in Documents())
            Collect(doc.rootVisualElement, 0, items);

        static bool NamedLikeTitle(string n) =>
            n.Contains("title", StringComparison.OrdinalIgnoreCase)
            || n.Contains("header", StringComparison.OrdinalIgnoreCase)
            || n.Contains("breadcrumb", StringComparison.OrdinalIgnoreCase);

        return items
            .Where(i => NamedLikeTitle(i.Name) || i.FontSize >= minTitleFont)
            .OrderByDescending(i => NamedLikeTitle(i.Name))
            .ThenByDescending(i => i.FontSize)
            .Select(i => i.Text)
            .Distinct()
            .Take(12)
            .ToList();
    }

    private static void Collect(VisualElement? ve, int depth, List<TextItem> into)
    {
        if (ve == null || depth > MaxDepth || !IsShown(ve)) return;

        var te = ve.TryCast<TextElement>();
        if (te != null && !string.IsNullOrWhiteSpace(te.text))
            into.Add(new TextItem(te.text.Trim(), ve.name ?? "", ve.resolvedStyle.fontSize, depth));

        int n = ve.childCount;
        for (int i = 0; i < n; i++)
            Collect(ve.ElementAt(i), depth + 1, into);
    }

    private static bool IsShown(VisualElement ve) =>
        ve.visible
        && ve.resolvedStyle.display != DisplayStyle.None
        && ve.resolvedStyle.opacity > 0.01f;

    /// <summary>
    /// Writes every visible element (name, type, font size, text) to a file so screen
    /// rules can be tuned to the real FM27 layout.
    /// </summary>
    public static void Dump(string path, IEnumerable<string> currentCandidates)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"FM27 Co-op UI dump {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine("Title candidates (what screen rules are matched against, in order):");
        foreach (var c in currentCandidates) sb.AppendLine($"  - {c}");
        sb.AppendLine();

        int d = 0;
        foreach (var doc in Documents())
        {
            sb.AppendLine($"=== UIDocument #{d++} '{doc.name}' ===");
            DumpElement(doc.rootVisualElement, 0, sb);
        }
        File.WriteAllText(path, sb.ToString());
    }

    private static void DumpElement(VisualElement? ve, int depth, StringBuilder sb)
    {
        if (ve == null || depth > MaxDepth || !IsShown(ve)) return;
        var te = ve.TryCast<TextElement>();
        var text = te != null && !string.IsNullOrWhiteSpace(te.text) ? $" \"{te.text.Trim()}\"" : "";
        sb.Append(' ', depth * 2)
          .Append(ve.GetIl2CppType().Name)
          .Append(string.IsNullOrEmpty(ve.name) ? "" : $" #{ve.name}")
          .Append(te != null ? $" font={ve.resolvedStyle.fontSize:0}" : "")
          .AppendLine(text);
        int n = ve.childCount;
        for (int i = 0; i < n; i++)
            DumpElement(ve.ElementAt(i), depth + 1, sb);
    }
}

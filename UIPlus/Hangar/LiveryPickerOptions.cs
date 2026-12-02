using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UIPlus.Hangar;

internal enum LiveryTab { All = -1, Official, Workshop, Custom }

internal static class LiveryPickerOptions
{
    // LiveryKey.KeyType values in the stock game. Keep the display order independent of them.
    internal static LiveryTab Classify(int keyType) => keyType switch
    {
        0 => LiveryTab.Official,
        2 => LiveryTab.Workshop,
        1 => LiveryTab.Custom,
        _ => LiveryTab.All,
    };

    internal static string Title(LiveryTab tab) => tab switch
    {
        LiveryTab.Official => "OFFICIAL",
        LiveryTab.Workshop => "WORKSHOP",
        LiveryTab.Custom => "CUSTOM",
        _ => "ALL",
    };

    internal static string SearchKey(string text)
    {
        var key = new StringBuilder();
        foreach (char c in text.Normalize(NormalizationForm.FormD))
        {
            UnicodeCategory kind = char.GetUnicodeCategory(c);
            if (kind != UnicodeCategory.NonSpacingMark && kind != UnicodeCategory.SpacingCombiningMark &&
                kind != UnicodeCategory.EnclosingMark) key.Append(char.ToUpperInvariant(c));
        }
        return key.ToString();
    }

    internal static int[] Counts(IReadOnlyList<(string Key, LiveryTab Tab)> rows)
    {
        var counts = new int[3];
        foreach (var row in rows)
            if (row.Tab >= LiveryTab.Official && row.Tab <= LiveryTab.Custom) counts[(int)row.Tab]++;
        return counts;
    }

    // Result indices always refer to actual dropdown options. Section headers are presentation only.
    internal static void Filter(IReadOnlyList<(string Key, LiveryTab Tab)> rows, LiveryTab tab, string query, List<int> shown)
    {
        shown.Clear();
        int first = tab == LiveryTab.All ? (int)LiveryTab.Official : (int)tab;
        int last = tab == LiveryTab.All ? (int)LiveryTab.Custom : (int)tab;
        for (int section = first; section <= last; section++)
            for (int i = 0; i < rows.Count; i++)
                if ((int)rows[i].Tab == section && rows[i].Key.IndexOf(query, StringComparison.Ordinal) >= 0)
                    shown.Add(i);
    }

    internal static int StockIndex(IReadOnlyList<int> shown, int cursor) =>
        cursor >= 0 && cursor < shown.Count ? shown[cursor] : -1;

    internal static int Move(int current, int count, int step, bool home, bool end) =>
        count == 0 ? -1 : home ? 0 : end ? count - 1 : WeaponPickerOptions.Step(current, step, count);
}

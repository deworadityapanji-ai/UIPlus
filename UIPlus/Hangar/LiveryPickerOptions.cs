using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UIPlus.Hangar;

internal enum LiveryTab { All = -1, Official, Workshop, Custom, Favourites }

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
        LiveryTab.Favourites => "FAVOURITES",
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
    // Favourites come first under All and have their own tab; the source tabs list everything they hold.
    internal static void Filter(IReadOnlyList<(string Key, LiveryTab Tab)> rows, LiveryTab tab, string query, List<int> shown,
        ISet<int> favourites = null)
    {
        shown.Clear();
        bool all = tab == LiveryTab.All;
        if (favourites != null && (all || tab == LiveryTab.Favourites))
            for (int i = 0; i < rows.Count; i++)
                if (favourites.Contains(i) && Found(i)) shown.Add(i);
        if (tab == LiveryTab.Favourites) return;
        int first = tab == LiveryTab.All ? (int)LiveryTab.Official : (int)tab;
        int last = tab == LiveryTab.All ? (int)LiveryTab.Custom : (int)tab;
        for (int section = first; section <= last; section++)
            for (int i = 0; i < rows.Count; i++)
                if ((int)rows[i].Tab == section && Found(i) && !(all && favourites != null && favourites.Contains(i)))
                    shown.Add(i);

        bool Found(int row) => rows[row].Key.IndexOf(query, StringComparison.Ordinal) >= 0;
    }

    // One of the pool other than the current livery, or the current one when there is nothing else.
    // next(n) returns 0..n-1.
    internal static int Random(IEnumerable<int> pool, int current, Func<int, int> next)
    {
        var others = new List<int>();
        foreach (int index in pool)
            if (index != current) others.Add(index);
        return others.Count == 0 ? current : others[next(others.Count)];
    }

    // The Random button: favourites when they offer a change, otherwise every livery.
    internal static int Shuffle(ICollection<int> favourites, int count, int current, Func<int, int> next)
    {
        int pick = Random(favourites, current, next);
        if (pick != current) return pick;
        var every = new int[count];
        for (int i = 0; i < count; i++) every[i] = i;
        return Random(every, current, next);
    }

    internal static int StockIndex(IReadOnlyList<int> shown, int cursor) =>
        cursor >= 0 && cursor < shown.Count ? shown[cursor] : -1;

    internal static int Move(int current, int count, int step, bool home, bool end) =>
        count == 0 ? -1 : home ? 0 : end ? count - 1 : WeaponPickerOptions.Step(current, step, count);
}

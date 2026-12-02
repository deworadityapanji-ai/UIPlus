using System;
using System.Collections.Generic;

namespace UIPlus.Hangar;

internal enum WeaponCategory { AirToAir, AirToGround, Bombs, Guns, Other }
internal enum WeaponSection { Empty, Favourites, Standard, All }
internal enum WeaponPickerStyle { Popup, FullBrowser }

// Pure rules for the weapon picker, kept out of Unity types so they can be tested.
internal static class WeaponPickerOptions
{
    internal const float Width = 600f, MaxHeight = 620f, Row = 40f, Header = 128f, Bottom = 8f;
    internal const float SectionHeight = 24f;
    internal const WeaponPickerStyle DefaultStyle = WeaponPickerStyle.Popup;
    internal const float CardMinWidth = 155f, CardGap = 8f;

    internal static int CardColumns(float width) =>
        Math.Max(1, (int)((width + CardGap) / (CardMinWidth + CardGap)));

    internal static bool HideStockInfo(bool markersOnly, bool pickerEnabled, WeaponPickerStyle style) =>
        markersOnly && pickerEnabled && style == WeaponPickerStyle.FullBrowser;

    // Section headers take a full band; navigation only sees the rows containing cards.
    internal static List<(int Row, int Column)> CardCells(IReadOnlyList<(int Index, WeaponSection Section)> items, int columns)
    {
        var cells = new List<(int, int)>(items.Count);
        int row = 0, column = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (column != 0 && (column == columns || items[i].Section != items[i - 1].Section))
            {
                row++;
                column = 0;
            }
            cells.Add((row, column++));
        }
        return cells;
    }

    internal static int MoveCard(IReadOnlyList<(int Row, int Column)> cells, int current, int dx, int dy)
    {
        if (cells.Count == 0) return -1;
        if (current < 0) return dx < 0 || dy < 0 ? cells.Count - 1 : 0;
        var (row, column) = cells[current];
        if (dy == 0)
        {
            int next = current + dx;
            return next >= 0 && next < cells.Count && cells[next].Row == row ? next : current;
        }
        int target = Math.Max(0, Math.Min(cells[cells.Count - 1].Row, row + dy));
        if (target == row) return current;
        int best = current, distance = int.MaxValue;
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].Row != target) continue;
            int candidate = Math.Abs(cells[i].Column - column);
            if (candidate >= distance) continue;
            best = i;
            distance = candidate;
        }
        return best;
    }

    internal static WeaponCategory Category(bool hasInfo, bool missile, bool bomb, bool glideBomb, bool gun,
        bool energy, bool gunAmmo, float antiAir, float antiSurface)
    {
        if (!hasInfo) return gunAmmo ? WeaponCategory.Guns : WeaponCategory.Other;
        if (gun || energy || gunAmmo) return WeaponCategory.Guns;
        if (bomb || glideBomb) return WeaponCategory.Bombs;
        if (missile) return antiAir > antiSurface ? WeaponCategory.AirToAir : WeaponCategory.AirToGround;
        return WeaponCategory.Other;
    }

    internal static string Title(WeaponCategory category) => category switch
    {
        WeaponCategory.AirToAir => "AIR-TO-AIR",
        WeaponCategory.AirToGround => "AIR-TO-GROUND",
        WeaponCategory.Bombs => "BOMBS",
        WeaponCategory.Guns => "GUNS",
        _ => "PODS AND OTHER",
    };

    // Tab index -1 is "All". Returns which option indices are shown, in their original order.
    internal static List<int> Visible(IReadOnlyList<(string Key, WeaponCategory? Category)> options, int tab, string query)
    {
        var shown = new List<int>();
        for (int i = 0; i < options.Count; i++)
        {
            var (key, category) = options[i];
            // "Empty" (no category) is always offered first, whatever the tab or search.
            if (category == null) { shown.Add(i); continue; }
            if (tab >= 0 && (int)category.Value != tab) continue;
            if (query.Length > 0 && key.IndexOf(query, StringComparison.Ordinal) < 0) continue;
            shown.Add(i);
        }
        return shown;
    }

    // Each section is stable in stock order. The visible cursor indexes weapons, not headers.
    internal static List<(int Index, WeaponSection Section)> Sections(IReadOnlyList<int> visible,
        IReadOnlyList<(bool Empty, bool Favourite, bool Standard)> flags)
    {
        var result = new List<(int, WeaponSection)>(visible.Count);
        foreach (var section in new[] { WeaponSection.Empty, WeaponSection.Favourites, WeaponSection.Standard, WeaponSection.All })
            foreach (int i in visible)
            {
                var flag = flags[i];
                var actual = flag.Empty ? WeaponSection.Empty : flag.Favourite ? WeaponSection.Favourites :
                    flag.Standard ? WeaponSection.Standard : WeaponSection.All;
                if (actual == section) result.Add((i, section));
            }
        return result;
    }

    internal static float PanelHeight(int rows, float scale, int sections = 0) =>
        Math.Min(MaxHeight, Header + Bottom + Math.Max(3 * Row, rows * Row + sections * SectionHeight)) * scale;

    internal static int Step(int current, int delta, int count) =>
        count <= 0 ? -1 : current < 0 ? (delta > 0 ? 0 : count - 1) : Math.Max(0, Math.Min(count - 1, current + delta));
}

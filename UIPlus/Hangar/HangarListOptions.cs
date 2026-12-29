using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

namespace UIPlus.Hangar;

internal enum HangarListStyle { Vanilla, CompactGrid, SideListRank, SideListRole }
// Aircraft the current airbase cannot launch.
internal enum UnavailableAircraft { Fade, Hide }
internal enum HangarUnitKind { Aircraft, Helicopter, Ground, Sea }
// Display order of the role groups.
internal enum HangarRole { Fighter, Multirole, Attack, Bomber, ElectronicWarfare, Helicopter, Support, Ground, Sea }
internal enum HangarSearchAction { None, Clear, SelectFirst }

internal static class HangarListOptions
{
    internal const string Section = "Hangar", Key = "HangarListStyle";
    internal const HangarListStyle DefaultStyle = HangarListStyle.SideListRank;
    internal static readonly HangarListStyle[] ReleasedStyles =
        { HangarListStyle.Vanilla, HangarListStyle.CompactGrid, HangarListStyle.SideListRank };

    internal static HangarListStyle ReleasedStyle(HangarListStyle style) =>
        style == HangarListStyle.SideListRole ? HangarListStyle.SideListRank : style;
    internal const float TileHeight = 45f, Gap = 3f, Header = 30f, Bottom = 4f;
    internal const float Inset = 5f, ScrollGutter = 10f;
    // Side list, in 1080p reference pixels: docked to the left edge, from the top of the screen
    // to the top of the livery and loadout bar. Rows scroll between the header block and the footer.
    internal const float SideWidth = 380f, SideBottom = 862f, SideListTop = 128f, SideFooter = 64f;
    internal const float SideRow = 36f, SideHeader = 30f, SideGap = 0f;

    internal const float UnavailableAlpha = 0.3f, UnavailableSelectedAlpha = 0.65f;

    // An airbase that can launch nothing keeps its list: an empty panel would look broken.
    internal static bool Listed(UnavailableAircraft mode, bool available, bool anyAvailable) =>
        available || mode != UnavailableAircraft.Hide || !anyAvailable;

    internal static string AvailableCount(int available, int total) =>
        available == total ? $"{total} AVAILABLE" : $"{available} OF {total} AVAILABLE";

    // "CI-22 Cricket" under the code CI-22 reads as "Cricket"; names without the code are kept whole.
    internal static string SideName(string name, string code)
    {
        name = (name ?? "").Trim();
        code = (code ?? "").Trim();
        if (code.Length == 0 || name.Length <= code.Length ||
            !name.StartsWith(code, StringComparison.OrdinalIgnoreCase)) return name == code ? "" : name;
        return name.Substring(code.Length).TrimStart(' ', '-', '–', '—', ':');
    }

    // From the game's own AI role weights: what a fixed-wing aircraft is mainly for.
    // Unarmed or unclassified aircraft (trainers, transports, modded entries without weights) are Support.
    internal static HangarRole RoleOf(HangarUnitKind kind, float antiAir, float antiSurface, float strategic, float antiRadar = 0f)
    {
        switch (kind)
        {
            case HangarUnitKind.Helicopter: return HangarRole.Helicopter;
            case HangarUnitKind.Ground: return HangarRole.Ground;
            case HangarUnitKind.Sea: return HangarRole.Sea;
        }
        if (antiAir <= 0.01f && antiSurface <= 0.01f) return HangarRole.Support;
        if (antiRadar >= 0.9f) return HangarRole.ElectronicWarfare;
        if (antiSurface >= 0.95f || strategic >= 0.5f) return HangarRole.Bomber;
        if (antiAir > antiSurface) return HangarRole.Fighter;
        return antiSurface >= 0.7f && antiAir < 0.5f ? HangarRole.Attack : HangarRole.Multirole;
    }

    internal static string RoleTitle(HangarRole role) => role switch
    {
        HangarRole.Fighter => "FIGHTERS",
        HangarRole.Multirole => "MULTIROLE",
        HangarRole.Attack => "ATTACK",
        HangarRole.Bomber => "BOMBERS",
        HangarRole.ElectronicWarfare => "ELECTRONIC WARFARE",
        HangarRole.Helicopter => "HELICOPTERS",
        HangarRole.Support => "SUPPORT AND TRANSPORT",
        HangarRole.Ground => "GROUND VEHICLES",
        _ => "SHIPS",
    };

    internal static Dictionary<string, HangarRole> ParseRoleOverrides(string text)
    {
        var roles = new Dictionary<string, HangarRole>(StringComparer.OrdinalIgnoreCase);
        foreach (string entry in (text ?? "").Split(';'))
        {
            int at = entry.IndexOf('=');
            if (at <= 0) continue;
            string key = entry.Substring(0, at).Trim(), name = entry.Substring(at + 1).Trim();
            if (key.Length > 0 && NamedRole(name, out var role)) roles[key] = role;
        }
        return roles;
    }

    private static bool NamedRole(string name, out HangarRole role)
    {
        foreach (HangarRole value in Enum.GetValues(typeof(HangarRole)))
            if (string.Equals(name, value.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                role = value;
                return true;
            }
        role = default;
        return false;
    }

    internal static HangarRole OverrideRole(IReadOnlyDictionary<string, HangarRole> roles, string code, string name,
        HangarRole fallback) => roles.TryGetValue(code, out var role) || roles.TryGetValue(name, out role) ? role : fallback;

    internal static HashSet<int> ParseFolded(string text, bool byRole)
    {
        var groups = new HashSet<int>();
        foreach (string part in (text ?? "").Split(','))
        {
            string key = part.Trim();
            if (byRole)
            {
                if (NamedRole(key, out var role)) groups.Add((int)role);
            }
            else if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rank) && rank >= 0)
                groups.Add(rank);
        }
        return groups;
    }

    internal static string SerializeFolded(IEnumerable<int> groups, bool byRole)
    {
        var sorted = new List<int>(groups);
        sorted.Sort();
        var keys = new List<string>(sorted.Count);
        foreach (int key in sorted)
        {
            if (byRole && Enum.IsDefined(typeof(HangarRole), key)) keys.Add(((HangarRole)key).ToString());
            else if (!byRole && key >= 0) keys.Add(key.ToString(CultureInfo.InvariantCulture));
        }
        return string.Join(",", keys);
    }

    internal static bool[] VisibleRows(IReadOnlyList<int> groups, ISet<int> folded, bool searching)
    {
        var visible = new bool[groups.Count];
        for (int i = 0; i < groups.Count; i++) visible[i] = searching || !folded.Contains(groups[i]);
        return visible;
    }

    internal static (bool Visible, float HeaderTop, float RowTop)[] FoldLayout(IReadOnlyList<int> groups,
        ISet<int> folded, bool searching, float rowHeight, float headerHeight, out float height)
    {
        var visible = VisibleRows(groups, folded, searching);
        var layout = new (bool, float, float)[groups.Count];
        float y = 0f, headerTop = 0f;
        for (int i = 0; i < groups.Count; i++)
        {
            if (i == 0 || groups[i] != groups[i - 1])
            {
                headerTop = y;
                y += headerHeight;
            }
            layout[i] = (visible[i], headerTop, y);
            if (visible[i]) y += rowHeight;
        }
        height = y;
        return layout;
    }

    // Stable: aircraft keep the game's order within each rank.
    internal static List<T> ByRank<T>(IEnumerable<T> rows, Func<T, int> rank) => ByKey(rows, rank);

    internal static List<T> ByKey<T>(IEnumerable<T> rows, Func<T, int> rank)
    {
        var indexed = new List<(T Item, int Rank, int Index)>();
        foreach (T row in rows) indexed.Add((row, rank(row), indexed.Count));
        indexed.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Index.CompareTo(b.Index));
        return indexed.ConvertAll(entry => entry.Item);
    }

    internal static string SearchKey(string text)
    {
        var result = new StringBuilder();
        foreach (char c in text ?? "")
            if (!char.IsWhiteSpace(c) && c != '-' && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.DashPunctuation)
                result.Append(char.ToUpperInvariant(c));
        return result.ToString();
    }

    // Both inputs are normalised once, so filtering is independent of culture and keeps vanilla order.
    internal static bool Matches(string code, string name, string query) =>
        code.IndexOf(query, StringComparison.Ordinal) >= 0 || name.IndexOf(query, StringComparison.Ordinal) >= 0;

    internal static HangarSearchAction SearchAction(bool focused, bool escape, bool enter, int matches) =>
        !focused ? HangarSearchAction.None : escape ? HangarSearchAction.Clear :
        enter && matches > 0 ? HangarSearchAction.SelectFirst : HangarSearchAction.None;

    internal static HangarListStyle EffectiveStyle(HangarListStyle requested, bool conflictingMod, bool stockGrid) =>
        (ReleasedStyle(requested) == HangarListStyle.CompactGrid || ReleasedStyle(requested) == HangarListStyle.SideListRank)
        && !conflictingMod && stockGrid ? ReleasedStyle(requested) : HangarListStyle.Vanilla;

    internal static (int Columns, int Rows, float CellWidth, float TileHeight, float Gap,
        float ContentHeight, float PanelWidth, float PanelHeight, float Scale) Grid(float barWidth, float screenHeight, int count)
    {
        // Convert the desired reference pixels into local units before the Canvas applies its scale.
        float scale = Math.Max(0.01f, screenHeight / 1080f);
        float panelWidth = Math.Max(1f, Math.Min(barWidth, 635f * scale));
        float gap = Gap * scale, tileHeight = TileHeight * scale;
        float width = Math.Max(1f, panelWidth - (2f * Inset + ScrollGutter) * scale);
        int columns = Math.Max(1, Math.Min(14, (int)((width + gap) / ((44f + Gap) * scale))));
        int rows = count <= 0 ? 0 : 1 + (count - 1) / columns;
        float cellWidth = Math.Min(48f * scale, (width - (columns - 1) * gap) / columns);
        float contentHeight = rows == 0 ? 0f : rows * (tileHeight + gap) - gap;
        float visibleHeight = Math.Max(1, Math.Min(3, rows)) * (tileHeight + gap) - gap;
        return (columns, rows, cellWidth, tileHeight, gap, contentHeight, panelWidth,
            visibleHeight + (Header + Bottom) * scale, scale);
    }

    internal static int Move(int current, int deltaX, int deltaY, int count, int columns) =>
        count <= 0 ? -1 : current < 0 ? 0 : Neighbor(current, deltaX, deltaY, count, columns);

    internal static float WheelPosition(float current, float delta, float unitsPerNotch, float overflow) =>
        overflow <= 0f ? current : Math.Max(0f, Math.Min(1f, current + delta * unitsPerNotch / overflow));

    internal static int Neighbor(int index, int deltaX, int deltaY, int count, int columns)
    {
        if (index < 0 || index >= count || columns <= 0) return -1;
        int column = index % columns + deltaX, row = index / columns + deltaY;
        if (column < 0 || column >= columns || row < 0) return -1;
        int next = row * columns + column;
        if (next < count) return next;
        // Down into a short last row selects its last tile.
        return deltaY == 1 && row * columns < count ? count - 1 : -1;
    }
}

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace UIPlus.Voices;

// The copilot voices are WSO Yappinator by nikkorap, in the version Neutral Observer kept up to date
// (2.1.6), built into UI Plus with permission. Names are kept: voice packs are written against them.
internal enum VoiceEvent
{
    Death, Eject, engineLost, onGLOC, fireNuclear, partDetach,
    engineDamage, takeDamage, noFlares,
    RwrOnFox3, RwrOnFox2, RwrOnFox1, RwrOn, radarPingLocked, beingJammed,
    killAircraft, killShip, killGround, killMissile, killBuilding, killGeneric,
    HitMarker,
    fireFox2, fireFox3, fireAGM, fireARM, fireAGR, fireCruise, fireMissile, fireBomb, guns,
    Disembark, onSortieSuccess, Touchdown, RareClip, Spawn, radarPingNew,
    RwrOffFox3, RwrOffFox2, RwrOffFox1, RwrOff,
    Rearm, fuelLow, lowflying, highflying, GearUp, GearDown,
    FlightAssistOn, FlightAssistOff, AutohoverOn, AutohoverOff,
}

internal static class VoiceEvents
{
    private static readonly Dictionary<string, VoiceEvent> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jump"] = VoiceEvent.RareClip, ["death"] = VoiceEvent.Death, ["damage"] = VoiceEvent.takeDamage,
        ["rwr"] = VoiceEvent.RwrOn, ["kill"] = VoiceEvent.killGeneric, ["hit"] = VoiceEvent.HitMarker,
        ["nuclear"] = VoiceEvent.fireNuclear, ["bomb"] = VoiceEvent.fireBomb, ["missile"] = VoiceEvent.fireMissile,
        ["fox2"] = VoiceEvent.fireFox2, ["fox3"] = VoiceEvent.fireFox3,
        ["rwr_on"] = VoiceEvent.RwrOn, ["rwr_off"] = VoiceEvent.RwrOff,
        ["rwr_on_fox1"] = VoiceEvent.RwrOnFox1, ["rwr_on_fox2"] = VoiceEvent.RwrOnFox2, ["rwr_on_fox3"] = VoiceEvent.RwrOnFox3,
        ["rwr_off_fox1"] = VoiceEvent.RwrOffFox1, ["rwr_off_fox2"] = VoiceEvent.RwrOffFox2, ["rwr_off_fox3"] = VoiceEvent.RwrOffFox3,
    };

    // A pack without a line for the first can use one for the others.
    private static readonly Dictionary<VoiceEvent, VoiceEvent[]> Stand = new()
    {
        [VoiceEvent.fireFox2] = new[] { VoiceEvent.fireMissile }, [VoiceEvent.fireFox3] = new[] { VoiceEvent.fireMissile },
        [VoiceEvent.fireAGM] = new[] { VoiceEvent.fireMissile }, [VoiceEvent.fireARM] = new[] { VoiceEvent.fireMissile },
        [VoiceEvent.fireAGR] = new[] { VoiceEvent.fireMissile }, [VoiceEvent.fireCruise] = new[] { VoiceEvent.fireMissile },
        [VoiceEvent.RwrOnFox1] = new[] { VoiceEvent.RwrOn }, [VoiceEvent.RwrOnFox2] = new[] { VoiceEvent.RwrOn },
        [VoiceEvent.RwrOnFox3] = new[] { VoiceEvent.RwrOn },
        [VoiceEvent.RwrOffFox1] = new[] { VoiceEvent.RwrOff }, [VoiceEvent.RwrOffFox2] = new[] { VoiceEvent.RwrOff },
        [VoiceEvent.RwrOffFox3] = new[] { VoiceEvent.RwrOff },
        [VoiceEvent.engineDamage] = new[] { VoiceEvent.takeDamage },
        [VoiceEvent.killShip] = new[] { VoiceEvent.killGeneric }, [VoiceEvent.killMissile] = new[] { VoiceEvent.killGeneric },
        [VoiceEvent.killAircraft] = new[] { VoiceEvent.killGeneric },
        [VoiceEvent.killBuilding] = new[] { VoiceEvent.killGround, VoiceEvent.killGeneric },
        [VoiceEvent.killGround] = new[] { VoiceEvent.killGeneric },
    };

    static VoiceEvents()
    {
        foreach (VoiceEvent e in Enum.GetValues(typeof(VoiceEvent))) Names[e.ToString()] = e;
    }

    internal static bool TryParse(string name, out VoiceEvent e) => Names.TryGetValue(name ?? "", out e);

    internal static VoiceEvent[] StandIns(VoiceEvent e) => Stand.TryGetValue(e, out VoiceEvent[] others) ? others : Array.Empty<VoiceEvent>();

    /// <summary>The events a sound file is for, from its name without extension: "fox2_1", "hit kill_3", "RwrOn (2)".</summary>
    internal static HashSet<VoiceEvent> OfFile(string name)
    {
        var events = new HashSet<VoiceEvent>();
        if (TryParse(name, out VoiceEvent whole)) { events.Add(whole); return events; }
        // rwr_on_fox2_1: the whole name without its number, before its separate words.
        if (TryParse(Regex.Replace(name, @"[\s_\-]*(\(\d+\)|\d+)\s*$", ""), out whole)) { events.Add(whole); return events; }
        foreach (string word in Regex.Split(name, "[^A-Za-z0-9]+"))
            if (TryParse(word, out VoiceEvent e)) events.Add(e);
        return events;
    }

    /// <summary>Which lines go first when several are due; a pack's eventPriorities.txt changes them.</summary>
    internal static Dictionary<VoiceEvent, int> DefaultPriorities() => new()
    {
        [VoiceEvent.Death] = 100, [VoiceEvent.Eject] = 95, [VoiceEvent.engineLost] = 90, [VoiceEvent.onGLOC] = 88,
        [VoiceEvent.fireNuclear] = 86, [VoiceEvent.partDetach] = 82, [VoiceEvent.engineDamage] = 81, [VoiceEvent.takeDamage] = 80,
        [VoiceEvent.noFlares] = 72, [VoiceEvent.RwrOnFox3] = 70, [VoiceEvent.RwrOnFox2] = 70, [VoiceEvent.RwrOnFox1] = 70,
        [VoiceEvent.RwrOn] = 70, [VoiceEvent.radarPingLocked] = 65, [VoiceEvent.beingJammed] = 64, [VoiceEvent.killAircraft] = 63,
        [VoiceEvent.killShip] = 62, [VoiceEvent.killGround] = 61, [VoiceEvent.killMissile] = 61, [VoiceEvent.killBuilding] = 61,
        [VoiceEvent.killGeneric] = 61, [VoiceEvent.HitMarker] = 60, [VoiceEvent.fireFox2] = 55, [VoiceEvent.fireFox3] = 55,
        [VoiceEvent.fireAGM] = 55, [VoiceEvent.fireARM] = 55, [VoiceEvent.fireAGR] = 55, [VoiceEvent.fireCruise] = 55,
        [VoiceEvent.fireMissile] = 55, [VoiceEvent.fireBomb] = 55, [VoiceEvent.guns] = 54, [VoiceEvent.Disembark] = 40,
        [VoiceEvent.onSortieSuccess] = 35, [VoiceEvent.Touchdown] = 34, [VoiceEvent.RareClip] = 30, [VoiceEvent.Spawn] = 25,
        [VoiceEvent.radarPingNew] = 22, [VoiceEvent.RwrOffFox3] = 21, [VoiceEvent.RwrOffFox2] = 21, [VoiceEvent.RwrOffFox1] = 21,
        [VoiceEvent.RwrOff] = 21, [VoiceEvent.Rearm] = 20, [VoiceEvent.fuelLow] = 15, [VoiceEvent.lowflying] = 12,
        [VoiceEvent.highflying] = 12, [VoiceEvent.GearUp] = 10, [VoiceEvent.GearDown] = 10, [VoiceEvent.FlightAssistOn] = 5,
        [VoiceEvent.FlightAssistOff] = 5, [VoiceEvent.AutohoverOn] = 5, [VoiceEvent.AutohoverOff] = 5,
    };
}

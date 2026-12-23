using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UIPlus.Hangar;

// Loadout Camera by Rusty can lift the hangar preview. It draws copies of the aircraft higher up and leaves the
// real one on the ground, so anything UI Plus draws on a pylon has to move up too. That mod in turn offsets our
// markers by patching PylonMarkers.Project(Camera, Vector3, out Vector2) and reading its _aircraft field:
// keep those names.
internal static class LoadoutCameraCompat
{
    private static bool _searched;
    private static FieldInfo _height, _aircraft, _surfaces, _source, _copy;

    private static void Find()
    {
        if (_searched) return;
        _searched = true;
        Type plugin = AccessTools.TypeByName("LoadoutCamera.Plugin");
        if (plugin == null) return;
        _height = AccessTools.Field(plugin, "liftHeight");
        _aircraft = AccessTools.Field(plugin, "aircraft");
        _surfaces = AccessTools.Field(plugin, "surfaces");
        if (_height?.FieldType != typeof(float) || _aircraft == null) _height = null;
    }

    internal static float Lift(Aircraft preview)
    {
        Find();
        return _height != null && preview != null && _aircraft.GetValue(null) as Aircraft == preview
            ? (float)_height.GetValue(null) : 0f;
    }

    // While lifted, hiding a real part hides nothing: hide the copy that stands in for it.
    internal static void Copies(Aircraft preview, Dictionary<Renderer, Renderer> copies)
    {
        copies.Clear();
        if (Lift(preview) <= 0f || _surfaces?.GetValue(null) is not IList list || list.Count == 0) return;
        _source ??= AccessTools.Field(list[0].GetType(), "source");
        _copy ??= AccessTools.Field(list[0].GetType(), "copy");
        if (_source == null || _copy == null) return;
        foreach (object item in list)
            if (_source.GetValue(item) is Renderer real && real != null && _copy.GetValue(item) is Renderer copy && copy != null)
                copies[real] = copy;
    }
}

// From NO Missile Indicators by baanish, MIT licence: see THIRD-PARTY-NOTICES.md.
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UIPlus.Helpers;
using UnityEngine;
using UnityEngine.UI;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace UIPlus.Missiles;

internal enum MissileIndicatorStyle { Off, Auto, Arrows, ProjectWingman }

/// <summary>
/// Points at every incoming missile: a flashing arrow on a ring for those outside the view, or Project
/// Wingman's plates on a sphere for all of them. Only missiles the game already warns about, and only where
/// the faction's own track of them is, so nothing shows that the HUD does not know. Leaves the job to the
/// separate mod while that is installed, and to UI Plus's missile arcs while those are on screen.
/// </summary>
internal static class MissileIndicators
{
    private const string Section = "Missile Indicators";
    internal static ConfigEntry<MissileIndicatorStyle> Style;
    internal static ConfigEntry<float> RingSize;
    private static ConfigEntry<Color> _colour, _flash;

    private static readonly FieldInfo TargetArrow = AccessTools.DeclaredField(typeof(CombatHUD), "targetArrow");
    private static readonly List<Image> Arrows = new();
    private static readonly List<WingmanShape> Shapes = new();
    // Where each missile was last known: it stays there once the track is lost.
    private static readonly Dictionary<uint, GlobalPosition> Known = new();
    private static CombatHUD _hud;
    private static Image _source;
    private static WingmanSphereGraphic _sphere;
    private static bool? _separate;

    internal static void Bind(ConfigFile config)
    {
        // The first time, start from the settings of the separate mod.
        var old = new OldSettings(MissileIndicatorsCompat.Guid + ".cfg");
        bool shown = old.Get("General", "Enabled", true) && old.Get("Missile Arrows", "ShowArrows", true);
        Style = config.Bind(Section, "Style", shown ? MissileIndicatorStyle.Auto : MissileIndicatorStyle.Off,
            "Shows where incoming missiles are. Auto: Project Wingman's plates in the Wingman HUD style, arrows in the others. Hidden in player-versus-player games unless missile arcs are allowed there, and while the missile arcs of a HUD style show.");
        RingSize = config.Bind(Section, "RingSize", (float)old.Get("Missile Arrows", "RingSize", 30),
            new ConfigDescription("Distance of the indicators from the middle of the screen, in percent of its height.", new AcceptableValueRange<float>(10f, 60f)));
        _colour = config.Bind(Section, "Color", old.Get("Missile Arrows", "Color", new Color(1f, 0.25f, 0.2f, 1f)), "Colour of the indicators.");
        _flash = config.Bind(Section, "FlashColor", old.Get("Missile Arrows", "FlashColor", Color.yellow), "Colour the arrows flash to, and of the back of the plates.");
    }

    private static MissileIndicatorStyle Wanted(HudStyle hud)
    {
        // The separate mod does it, if there is one.
        _separate ??= Chainloader.PluginInfos.ContainsKey(MissileIndicatorsCompat.Guid);
        if (_separate.Value || Style.Value == MissileIndicatorStyle.Off || ArcadeHud.MissileArcsShowing
            || !Plugin.MissileArcsInPvp.Value && ArcadeHud.IsPvp()) return MissileIndicatorStyle.Off;
        return Style.Value != MissileIndicatorStyle.Auto ? Style.Value
            : hud == HudStyle.Wingman ? MissileIndicatorStyle.ProjectWingman : MissileIndicatorStyle.Arrows;
    }

    internal static void Tick(HudStyle hudStyle)
    {
        CombatHUD hud = SceneSingleton<CombatHUD>.i;
        MissileIndicatorStyle style = Wanted(hudStyle);
        if (style == MissileIndicatorStyle.Off || hud == null || !FindSource(hud)) { Reset(); return; }
        if (style != MissileIndicatorStyle.ProjectWingman && _sphere != null) { Object.Destroy(_sphere.gameObject); _sphere = null; }

        int arrows = 0, plates = 0;
        Camera camera = SceneSingleton<CameraStateManager>.i != null ? SceneSingleton<CameraStateManager>.i.mainCamera : null;
        Aircraft aircraft = hud.aircraft;
        if (_sphere != null) _sphere.Clear();
        if (aircraft != null && !aircraft.disabled && camera != null && aircraft.GetMissileWarningSystem() is MissileWarning warning)
        {
            var half = new NumericsVector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float focal = half.Y / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float ring = Screen.height * RingSize.Value / 100f;
            // The game's own flash for a missile in the notch indicator: about three times a second.
            Color flashing = Color.Lerp(_flash.Value, _colour.Value, Mathf.Sin(Time.timeSinceLevelLoad * 20f) + 0.5f);
            foreach (Missile missile in warning.knownMissiles)
            {
                if (missile == null || missile.disabled || !Position(aircraft.NetworkHQ, missile, out GlobalPosition at, out bool live)) continue;
                Vector3 local = camera.transform.InverseTransformPoint(at.ToLocalPosition());
                var view = new NumericsVector3(local.x, local.y, local.z);
                if (style == MissileIndicatorStyle.ProjectWingman)
                {
                    Shapes.Clear();
                    // The plates sit at the rim on every side: stop short of the screen's top and bottom.
                    WingmanSphere.Build(view, Mathf.Min(ring, half.Y * 0.85f), Shapes);
                    Sphere().Add(Shapes, live ? 1f : 0.5f);
                    plates++;
                    continue;
                }
                if (ScreenEdge.OnScreen(view, half, focal)) continue;
                NumericsVector2 pin = ScreenEdge.Pin(view, half, ring);
                Image arrow = Arrow(arrows++);
                arrow.transform.position = new Vector3(half.X + pin.X, half.Y + pin.Y, 0f);
                arrow.transform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(pin.Y, pin.X) * Mathf.Rad2Deg - 90f);
                Color colour = flashing;
                if (!live) colour.a *= 0.5f;   // as the game fades an outdated marker
                arrow.color = colour;
                arrow.enabled = true;
            }
        }
        if (_sphere != null)
        {
            _sphere.Red = _colour.Value;
            _sphere.Yellow = _flash.Value;
            _sphere.PixelScale = Screen.height / 1080f;
            _sphere.Redraw();
            _sphere.enabled = plates > 0;
        }
        for (int i = arrows; i < Arrows.Count; i++) Arrows[i].enabled = false;
    }

    // What the faction knows, as the game's marker shows it. Not the marker's own "outdated" flag: the 3D
    // HUD never updates it.
    private static bool Position(FactionHQ hq, Missile missile, out GlobalPosition at, out bool live)
    {
        uint id = missile.persistentID.Id;
        var track = hq != null ? hq.GetTrackingData(missile.persistentID) : null;
        live = track != null && track.Observed();
        if (live || track != null && !Known.ContainsKey(id)) Known[id] = track.GetPosition();
        return Known.TryGetValue(id, out at);
    }

    // A new scene brings a new HUD, and the old one took the arrows with it.
    private static bool FindSource(CombatHUD hud)
    {
        if (ReferenceEquals(_hud, hud) && _source != null && (Arrows.Count == 0 || Arrows[0] != null) && (_sphere is null || _sphere != null)) return true;
        Reset();
        if (TargetArrow?.GetValue(hud) is not Image source || source == null) return false;
        _hud = hud;
        _source = source;
        return true;
    }

    private static WingmanSphereGraphic Sphere()
    {
        if (_sphere != null) return _sphere;
        _sphere = new GameObject("UIPlusMissileSphere", typeof(RectTransform)).AddComponent<WingmanSphereGraphic>();
        _sphere.gameObject.layer = _source.gameObject.layer;
        _sphere.transform.SetParent(_source.transform.parent, false);
        _sphere.raycastTarget = false;
        return _sphere;
    }

    // A copy of the game's own arrow for a target outside the view.
    private static Image Arrow(int index)
    {
        if (index < Arrows.Count) return Arrows[index];
        Image arrow = Object.Instantiate(_source, _source.transform.parent);
        arrow.name = "UIPlusMissileArrow";
        arrow.raycastTarget = false;
        arrow.material = HudShadow.OwnMaterial(_source);
        // Without the target's name and anything else that was attached to it.
        foreach (Transform child in arrow.transform) Object.Destroy(child.gameObject);
        foreach (Shadow effect in arrow.GetComponents<Shadow>()) Object.Destroy(effect);
        Arrows.Add(arrow);
        return arrow;
    }

    internal static void Reset()
    {
        foreach (Image arrow in Arrows) if (arrow != null) Object.Destroy(arrow.gameObject);
        Arrows.Clear();
        if (_sphere != null) Object.Destroy(_sphere.gameObject);
        _sphere = null;
        Known.Clear();
        _hud = null;
        _source = null;
    }

    public static object AgenticState() => new
    {
        style = Style.Value.ToString(), separateMod = _separate,
        arrows = Arrows.FindAll(a => a != null && a.enabled).Count, sphere = _sphere != null && _sphere.enabled,
    };
}

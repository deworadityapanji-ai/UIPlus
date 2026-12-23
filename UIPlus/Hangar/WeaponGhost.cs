using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Rendering;

namespace UIPlus.Hangar;

// The picture of a weapon being dragged: meshes and materials only, never a live weapon. Based on Rusty's preview.
internal sealed class WeaponGhost
{
    private static readonly FieldInfo Adapters = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
    private static FieldInfo _adapterRenderer;
    private static MethodInfo _adapterMatches;

    private readonly Aircraft _preview;
    private readonly WeaponMount _weapon;
    private readonly Transform _source;
    private readonly GameObject _carried;
    private readonly Vector3 _centre;
    private readonly List<(Transform At, GameObject Copy)> _mounted = new();
    private readonly List<Renderer> _hidden = new();
    private readonly List<Mesh> _baked = new();
    private readonly Dictionary<Renderer, Renderer> _lifted = new();
    private WeaponMount _shown;
    private int _target = -1;

    private WeaponGhost(Aircraft preview, WeaponMount weapon, Hardpoint source)
    {
        _preview = preview;
        _weapon = weapon;
        _source = source.transform;
        _carried = new GameObject("UI Plus dragged weapon");
        CopyModel(source.GetSpawnedPrefab().transform, _source, _carried.transform, live: true);
        bool any = false;
        Bounds bounds = default;
        foreach (Renderer part in _carried.GetComponentsInChildren<Renderer>())
        {
            if (any) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            any = true;
        }
        _centre = bounds.center;
        Visible = any;
    }

    private bool Visible { get; }

    // Null when the weapon has no model of its own, such as an internal gun.
    internal static WeaponGhost Create(Aircraft preview, WeaponMount weapon, Hardpoint source)
    {
        var ghost = new WeaponGhost(preview, weapon, source);
        if (ghost.Visible) return ghost;
        ghost.Dispose();
        return null;
    }

    // target: the pylon to preview on, or -1 to follow the pointer.
    internal void Tick(Camera camera, Vector2 pointer, int target, WeaponMount rack, List<Hardpoint> points)
    {
        if (target != _target || rack != _shown)
        {
            Unmount();
            _target = target;
            _shown = rack;
            _carried.SetActive(target < 0);
            if (target >= 0)
            {
                LoadoutCameraCompat.Copies(_preview, _lifted);
                foreach (Hardpoint point in points) Mount(point, rack);
            }
        }
        Vector3 lift = Vector3.up * LoadoutCameraCompat.Lift(_preview);
        foreach (var (at, copy) in _mounted)
        {
            if (at == null) continue;
            copy.transform.SetPositionAndRotation(at.position + lift, at.rotation);
            copy.transform.localScale = at.lossyScale;
        }
        if (target >= 0 || _source == null) return;
        Transform carried = _carried.transform;
        carried.localScale = _source.lossyScale;
        carried.rotation = _source.rotation;
        float depth = Mathf.Max(camera.nearClipPlane + 0.5f, camera.WorldToScreenPoint(_source.position + lift).z);
        carried.position = camera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, depth)) - carried.TransformVector(_centre);
    }

    private void Mount(Hardpoint point, WeaponMount rack)
    {
        if (point?.transform == null) return;
        var copy = new GameObject("UI Plus weapon preview");
        _mounted.Add((point.transform, copy));
        if (rack == _weapon)
        {
            var same = UnityEngine.Object.Instantiate(_carried, copy.transform, false);
            same.transform.localPosition = Vector3.zero;
            same.transform.localRotation = Quaternion.identity;
            same.transform.localScale = Vector3.one;
            same.SetActive(true);
        }
        else if (rack.prefab != null)
        {
            // The game parents the prefab to the hardpoint, so keep the prefab's own offset.
            Transform prefab = rack.prefab.transform;
            var root = new GameObject("Rack").transform;
            root.SetParent(copy.transform, false);
            root.localPosition = prefab.localPosition;
            root.localRotation = prefab.localRotation;
            root.localScale = prefab.localScale;
            CopyModel(prefab, prefab, root, live: false);
        }
        GameObject current = point.GetSpawnedPrefab();
        if (current != null)
            foreach (Renderer part in current.GetComponentsInChildren<Renderer>(true)) Hide(part);
        Hide(point.Plug);
        if (Adapters?.GetValue(point) is not Array adapters) return;
        // The first adapter that takes the mount, as Hardpoint.ShowPylon picks it.
        bool found = false;
        foreach (object adapter in adapters)
        {
            if (adapter == null) continue;
            _adapterRenderer ??= AccessTools.Field(adapter.GetType(), "renderer");
            _adapterMatches ??= AccessTools.Method(adapter.GetType(), "MatchesMount");
            if (_adapterRenderer?.GetValue(adapter) is not Renderer pylon || pylon == null) continue;
            Hide(pylon);
            if (found || _adapterMatches == null ||
                !(bool)_adapterMatches.Invoke(adapter, new object[] { new Loadout.Mount(rack) })) continue;
            CopyPart(pylon, point.transform, copy.transform, live: true);
            found = true;
        }
    }

    private void CopyModel(Transform root, Transform reference, Transform parent, bool live)
    {
        var lower = new HashSet<Renderer>();
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] levels = group.GetLODs();
            for (int i = 1; i < levels.Length; i++) lower.UnionWith(levels[i].renderers);
            if (levels.Length > 0) lower.ExceptWith(levels[0].renderers);
        }
        foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
            if (part.enabled && !lower.Contains(part) && ActiveBelow(part.transform, root))
                CopyPart(part, reference, parent, live);
    }

    // A prefab is not in a scene, so activeInHierarchy says nothing about its parts.
    private static bool ActiveBelow(Transform part, Transform root)
    {
        for (; part != null && part != root; part = part.parent)
            if (!part.gameObject.activeSelf) return false;
        return true;
    }

    private void CopyPart(Renderer part, Transform reference, Transform parent, bool live)
    {
        Mesh mesh = null;
        if (part is SkinnedMeshRenderer skin && skin.sharedMesh != null)
        {
            mesh = skin.sharedMesh;
            if (live)
            {
                _baked.Add(mesh = new Mesh());
                skin.BakeMesh(mesh, true);
            }
        }
        else if (part is MeshRenderer && part.TryGetComponent(out MeshFilter filter)) mesh = filter.sharedMesh;
        if (mesh == null || mesh.subMeshCount == 0) return;
        var copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = part.gameObject.layer };
        Transform at = copy.transform;
        at.SetParent(parent, false);
        at.localPosition = reference.InverseTransformPoint(part.transform.position);
        at.localRotation = Quaternion.Inverse(reference.rotation) * part.transform.rotation;
        Vector3 size = part.transform.lossyScale, basis = reference.lossyScale;
        at.localScale = new Vector3(Divide(size.x, basis.x), Divide(size.y, basis.y), Divide(size.z, basis.z));
        copy.GetComponent<MeshFilter>().sharedMesh = mesh;
        var drawn = copy.GetComponent<MeshRenderer>();
        drawn.sharedMaterials = part.sharedMaterials;
        drawn.renderingLayerMask = part.renderingLayerMask;
        drawn.shadowCastingMode = ShadowCastingMode.Off;
        drawn.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        if (!part.HasPropertyBlock()) return;
        var block = new MaterialPropertyBlock();
        part.GetPropertyBlock(block);
        drawn.SetPropertyBlock(block);
    }

    private static float Divide(float a, float b) => b == 0f ? a : a / b;

    private void Hide(Renderer part)
    {
        if (part == null) return;
        if (_lifted.TryGetValue(part, out Renderer copy) && copy != null) part = copy;
        if (part.forceRenderingOff) return;
        part.forceRenderingOff = true;
        _hidden.Add(part);
    }

    private void Unmount()
    {
        foreach (Renderer part in _hidden)
            if (part != null) part.forceRenderingOff = false;
        _hidden.Clear();
        foreach (var (_, copy) in _mounted) Remove(copy);
        _mounted.Clear();
    }

    internal void Dispose()
    {
        Unmount();
        Remove(_carried);
        foreach (Mesh mesh in _baked) UnityEngine.Object.Destroy(mesh);
        _baked.Clear();
    }

    private static void Remove(GameObject item)
    {
        if (item == null) return;
        item.SetActive(false);
        UnityEngine.Object.Destroy(item);
    }
}

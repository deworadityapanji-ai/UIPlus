using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

internal sealed class PylonDot : MaskableGraphic
{
    private const int Segments = 24;
    private static readonly Vector2[] Circle = MakeCircle();
    private PylonState _state;
    private Color _accent;
    private bool _hot;
    private Color? _drop;

    private static Vector2[] MakeCircle()
    {
        var points = new Vector2[Segments];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * (2f * Mathf.PI / Segments);
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return points;
    }

    internal void SetAppearance(PylonState state, bool hot, Color accent, Color? drop = null)
    {
        if (_state == state && _hot == hot && _accent == accent && _drop == drop) return;
        _state = state;
        _hot = hot;
        _accent = accent;
        _drop = drop;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float unit = Mathf.Min(rect.width, rect.height) / 26f;
        Vector2 center = rect.center;
        float radius = (_hot ? 10.5f : 9f) * unit;
        Color ring = _drop ?? (_state == PylonState.Blocked ? new Color(0.80f, 0.37f, 0.36f) :
            _hot ? Color.white : _state == PylonState.Loaded ? new Color(0.78f, 0.88f, 0.84f) :
                new Color(0.62f, 0.66f, 0.69f));
        bool filled = _state == PylonState.Loaded || (_drop != null && _hot);
        Color centreColour = _drop ?? _accent;
        for (int i = 0; i < Segments; i++)
        {
            Vector2 at = Circle[i];
            mesh.AddVert(center + at * radius, ring, Vector2.zero);
            mesh.AddVert(center + at * (radius - 1.25f * unit), ring, Vector2.zero);
            int first = i * 2, next = ((i + 1) % Segments) * 2;
            mesh.AddTriangle(first, next, first + 1);
            mesh.AddTriangle(next, next + 1, first + 1);
        }
        if (filled)
        {
            int baseIndex = mesh.currentVertCount;
            mesh.AddVert(center, centreColour, Vector2.zero);
            for (int i = 0; i < Segments; i++)
                mesh.AddVert(center + Circle[i] * (3.5f * unit), centreColour, Vector2.zero);
            for (int i = 0; i < Segments; i++)
                mesh.AddTriangle(baseIndex, baseIndex + 1 + i, baseIndex + 1 + (i + 1) % Segments);
        }
        if (_state == PylonState.Blocked)
        {
            CrossStroke(new Vector2(1f, 1f));
            CrossStroke(new Vector2(1f, -1f));
        }

        void CrossStroke(Vector2 direction)
        {
            Vector2 along = direction * (3f * unit), normal = new Vector2(-direction.y, direction.x) * (0.65f * unit);
            int start = mesh.currentVertCount;
            mesh.AddVert(center - along - normal, ring, Vector2.zero);
            mesh.AddVert(center - along + normal, ring, Vector2.zero);
            mesh.AddVert(center + along + normal, ring, Vector2.zero);
            mesh.AddVert(center + along - normal, ring, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}

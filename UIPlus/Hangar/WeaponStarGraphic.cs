using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Draw both star states even when the game's current font has no star glyph.
internal sealed class WeaponStarGraphic : MaskableGraphic
{
    private bool _filled;
    internal bool Filled
    {
        set
        {
            if (_filled == value) return;
            _filled = value;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
        Vector2 centre = rect.center;
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * (0.5f + i / 5f);
            float length = radius * (i % 2 == 0 ? 1f : 0.43f);
            Vector2 vertex = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            mesh.AddVert(centre + vertex, color, Vector2.zero);
            mesh.AddVert(centre + vertex * (_filled ? 0f : 0.68f), color, Vector2.zero);
        }
        for (int i = 0; i < 20; i += 2)
        {
            int next = (i + 2) % 20;
            mesh.AddTriangle(i, next, i + 1);
            if (!_filled) mesh.AddTriangle(next, next + 1, i + 1);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

/// <summary>
/// The outline of one HUD sprite (see <see cref="HudShadow"/>). The game's drawing only adds light, so it hides
/// things by fading their colour to black: the targeting diamond near the HUD's centre, for one. Drawn normally
/// that would be a black shape, so darkness is turned into transparency here, before the outline is made.
/// </summary>
internal sealed class HudOutlineEffect : BaseMeshEffect
{
    private static readonly List<UIVertex> Source = new(), Result = new();

    internal bool Additive { get; private set; }
    internal float Opacity { get; private set; }
    private float _distance;

    internal void Set(bool additive, float opacity, float distance)
    {
        Additive = additive;
        Opacity = opacity;
        _distance = distance;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount == 0) return;
        Source.Clear();
        Result.Clear();
        mesh.GetUIVertexStream(Source);
        if (Additive)
            for (int i = 0; i < Source.Count; i++)
            {
                UIVertex vertex = Source[i];
                vertex.color = OutlineFade.FromAdditive(vertex.color);
                Source[i] = vertex;
            }
        if (Opacity > 0f)
        {
            AddCopy(_distance, _distance);
            AddCopy(_distance, -_distance);
            AddCopy(-_distance, _distance);
            AddCopy(-_distance, -_distance);
        }
        Result.AddRange(Source);
        mesh.Clear();
        mesh.AddUIVertexTriangleStream(Result);
    }

    private void AddCopy(float x, float y)
    {
        foreach (UIVertex source in Source)
        {
            UIVertex vertex = source;
            vertex.position += new Vector3(x, y, 0f);
            vertex.color = new Color32(0, 0, 0, OutlineFade.OutlineAlpha(source.color.a, Opacity));
            Result.Add(vertex);
        }
    }
}

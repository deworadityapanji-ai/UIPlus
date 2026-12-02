using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// The stock bottom row (SelectionMenu/LowRow) is a HorizontalLayoutGroup of LeftPanel (livery, presets, BACK),
// BottomPanel (weapon bar, info strip) and RightPanel (stats, FLY), each sized by its LayoutElement
// (LeftPanel: min 250, preferred 300, flexible 1). While the side list is visible, ask the stock layout for a
// LeftPanel as wide as the list and let the layout group place the rest; restore the stock values afterwards.
internal sealed class HangarBottomLayout
{
    private readonly RectTransform _row;
    private readonly LayoutElement _left;
    private readonly float _min, _preferred, _flexible;
    private float _applied = -1f;

    private HangarBottomLayout(RectTransform row, LayoutElement left)
    {
        _row = row;
        _left = left;
        _min = left.minWidth;
        _preferred = left.preferredWidth;
        _flexible = left.flexibleWidth;
    }

    internal static HangarBottomLayout Find(AircraftInventoryMenu inventory, Canvas canvas)
    {
        var menu = inventory != null ? inventory.GetComponentInParent<AircraftSelectionMenu>() : null;
        if (menu == null) return null;
        foreach (LayoutElement element in menu.GetComponentsInChildren<LayoutElement>(true))
        {
            if (element.name != "LeftPanel" || !(element.transform.parent is RectTransform row) || row.name != "LowRow")
                continue;
            if (row.GetComponent<HorizontalLayoutGroup>() == null) return null;
            return new HangarBottomLayout(row, element);
        }
        return null;
    }

    // width: the side list's width in the root canvas's units.
    internal void Tick(float width)
    {
        if (_left == null || _row == null || width <= 0f) return;
        var canvas = _row.GetComponentInParent<Canvas>()?.rootCanvas;
        float rowScale = Mathf.Abs(_row.lossyScale.x);
        if (canvas == null || rowScale < 1e-6f) return;
        float target = width * Mathf.Abs(canvas.transform.lossyScale.x) / rowScale;
        if (Mathf.Abs(target - _applied) < 0.5f) return;
        _applied = target;
        _left.minWidth = target;
        _left.preferredWidth = target;
        _left.flexibleWidth = 0f;
        LayoutRebuilder.MarkLayoutForRebuild(_row);
    }

    internal void Restore()
    {
        if (_left == null || _applied < 0f) return;
        _applied = -1f;
        _left.minWidth = _min;
        _left.preferredWidth = _preferred;
        _left.flexibleWidth = _flexible;
        if (_row != null) LayoutRebuilder.MarkLayoutForRebuild(_row);
    }
}

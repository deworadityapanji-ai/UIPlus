using System.Reflection;
using HarmonyLib;
using TMPro;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private static readonly FieldInfo TacticalAllocationReadout =
        AccessTools.Field(typeof(AllocationDisplay), "allocationReadout");
    private static TextMeshProUGUI _tacticalFunds;
    private static AllocationDisplay _tacticalAllocationDisplay;
    private static TMP_Text _tacticalNativeFunds;
    private static bool _tacticalNativeFundsWasEnabled;
    private static TMP_Text _skinnedKillPopup;

    internal static bool TacticalHudShowing =>
        TacticalBannerEnabled && (TacticalSelected ? _tactical : _builtStyle == HudElementPositions.Style.Value) && _root != null && _root.activeInHierarchy && !HudHide.Hidden;

    internal static void SuppressTacticalKillPopup(TMP_Text text)
    {
        if (!_tactical && _skinnedKillPopup != text)
        {
            RestoreSkinnedKillPopup();
            if (text.enabled) _skinnedKillPopup = text;
        }
        text.enabled = false;
    }

    private static void RestoreSkinnedKillPopup()
    {
        if (_skinnedKillPopup != null) _skinnedKillPopup.enabled = true;
        _skinnedKillPopup = null;
    }

    private static void UpdateTacticalFunds()
    {
        var display = SceneSingleton<AllocationDisplay>.i;
        if (_tacticalAllocationDisplay != display)
        {
            RestoreTacticalFunds();
            _tacticalAllocationDisplay = display;
            if (display != null)
            {
                _tacticalNativeFunds = TacticalAllocationReadout?.GetValue(display) as TMP_Text;
                _tacticalNativeFundsWasEnabled = _tacticalNativeFunds != null && _tacticalNativeFunds.enabled;
                if (_tacticalNativeFundsWasEnabled)
                    _tacticalNativeFunds.enabled = false;
            }
        }

        // AllocationDisplay owns the text and its lifetime. Draw that readout in the Tactical layout.
        bool show = _tacticalNativeFundsWasEnabled && _tacticalNativeFunds != null &&
            display != null && display.isActiveAndEnabled && _tacticalNativeFunds.gameObject.activeInHierarchy;
        if (show)
            _tacticalFunds.text = _tacticalNativeFunds.text;
        if (_tacticalFunds.gameObject.activeSelf != show)
            _tacticalFunds.gameObject.SetActive(show);
    }

    private static void RestoreTacticalFunds()
    {
        if (_tacticalNativeFundsWasEnabled && _tacticalNativeFunds != null)
            _tacticalNativeFunds.enabled = true;
        _tacticalNativeFunds = null;
        _tacticalNativeFundsWasEnabled = false;
        _tacticalAllocationDisplay = null;
        if (_tacticalFunds != null)
            _tacticalFunds.gameObject.SetActive(false);
    }
}

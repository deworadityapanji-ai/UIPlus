using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Random liveries: a favourite each time an aircraft is selected, and a button beside the stock dropdown.
internal sealed class LiveryShuffle : MonoBehaviour
{
    private static bool _reported;
    private StockLoadout _stock;
    private RectTransform _button;
    private Button _click;

    internal static void Install(LoadoutSelector selector)
    {
        if (GameManager.gameState == GameState.Editor || HangarList.NewLoadoutsInstalled() ||
            selector.GetComponent<LiveryShuffle>() != null) return;
        try
        {
            var stock = new StockLoadout(selector);
            var livery = stock.Livery;
            if (livery == null || livery.captionText == null || livery.transform.parent is not RectTransform box) return;
            var view = selector.gameObject.AddComponent<LiveryShuffle>();
            view._stock = stock;
            view.Build(box, livery.captionText);
        }
        catch (Exception error) { Report(error); }
    }

    private void Build(RectTransform box, TMP_Text font)
    {
        _button = TitleMenuLayout.Paint("UI Plus random livery", box, new Color(0.02f, 0.03f, 0.04f, 0.92f));
        _button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        TitleMenu.Place(_button, Vector2.one, Vector2.one, new Vector2(-5f, -4f), new Vector2(74f, 20f));
        var hit = _button.GetComponent<Image>();
        hit.raycastTarget = true;
        var hover = TitleMenuLayout.Paint("Hover", _button, Color.white);
        HangarUi.Stretch(hover);
        _click = _button.gameObject.AddComponent<Button>();
        _click.targetGraphic = hover.GetComponent<Image>();
        _click.navigation = new Navigation { mode = Navigation.Mode.None };
        _click.colors = new ColorBlock
        {
            normalColor = new Color(1f, 1f, 1f, 0.05f), highlightedColor = new Color(1f, 1f, 1f, 0.14f),
            pressedColor = new Color(1f, 1f, 1f, 0.22f), selectedColor = new Color(1f, 1f, 1f, 0.05f),
            disabledColor = Color.clear, colorMultiplier = 1f, fadeDuration = 0.08f,
        };
        _click.onClick.AddListener(Shuffle);
        var label = HangarUi.Label("RANDOM", _button, font, 12f, TitleMenuLayout.Bright);
        label.alignment = TextAlignmentOptions.Midline;
        HangarUi.Stretch(label.rectTransform);
    }

    private void Update()
    {
        if (_button == null) return;
        var livery = _stock.Livery;
        bool show = HangarList.LiveryRandomButton.Value && livery != null && livery.options.Count > 1;
        if (_button.gameObject.activeSelf != show) _button.gameObject.SetActive(show);
        if (!show) return;
        // The game drops a livery chosen while another is still loading, so wait for it.
        var preview = _stock.Preview;
        bool ready = livery.IsInteractable() && preview != null && !preview.GetLiveryBehaviour().IsLoading;
        if (_click.interactable != ready) _click.interactable = ready;
    }

    private void Shuffle()
    {
        try
        {
            var livery = _stock.Livery;
            if (livery == null || !_stock.TryLiveries(out var keys, out var labels) || keys.Count != livery.options.Count) return;
            livery.value = LiveryPickerOptions.Shuffle(Favourites(_stock, keys, labels), keys.Count, livery.value, Roll);
        }
        catch (Exception error) { Report(error); }
    }

    private static int Roll(int count) => UnityEngine.Random.Range(0, count);

    private static HashSet<int> Favourites(StockLoadout stock, List<string> keys, List<string> labels)
    {
        AircraftPresets group = null;
        if (PresetStore.TryGet(out PresetFile file)) file.Aircraft.TryGetValue(stock.AircraftKey, out group);
        return LoadoutPresets.FavouriteLiveries(group?.Liveries, keys, labels);
    }

    // The livery the game is about to load for a newly selected aircraft.
    private static int OnSelected(int stockChoice, LoadoutSelector selector)
    {
        try
        {
            if (!HangarList.RandomFavouriteLivery.Value || GameManager.gameState == GameState.Editor) return stockChoice;
            var stock = new StockLoadout(selector);
            if (!stock.TryLiveries(out var keys, out var labels)) return stockChoice;
            var favourites = Favourites(stock, keys, labels);
            return favourites.Count == 0 ? stockChoice : LiveryPickerOptions.Random(favourites, stockChoice, Roll);
        }
        catch (Exception error)
        {
            Report(error);
            return stockChoice;
        }
    }

    private static void Report(Exception error)
    {
        if (!_reported) Plugin.Logger.LogWarning($"Random livery unavailable. {error.Message}");
        _reported = true;
    }

    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft))]
    private static class OnAssign
    {
        private static void Postfix(LoadoutSelector __instance) => Install(__instance);
    }

    // Swap the choice before the game loads it: a second livery set while the first loads is dropped.
    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.LoadDefaults))]
    private static class OnDefaults
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo livery = AccessTools.Field(typeof(AircraftCustomization), nameof(AircraftCustomization.livery));
            MethodInfo choose = AccessTools.Method(typeof(LiveryShuffle), nameof(OnSelected));
            foreach (CodeInstruction code in instructions)
            {
                yield return code;
                if (!code.LoadsField(livery)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, choose);
            }
        }
    }
}

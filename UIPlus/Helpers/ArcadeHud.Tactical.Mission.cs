using System.Collections.Generic;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private const float TacticalObjectiveHeight = 43f;
    private static readonly List<MissionPosition.PositionResult> TacticalPositions = new();
    private static readonly List<(RectTransform Card, TextMeshProUGUI Name, TextMeshProUGUI Progress, RectTransform Fill)> TacticalObjectives = new();
    private static RectTransform _tacticalObjectiveBlock, _tacticalCounters;
    private static TextMeshProUGUI _tacticalMission, _tacticalKeys;
    private static Image _tacticalNativeMapPanel;
    private static int _tacticalObjectiveCount;
    private static readonly object TacticalObjectiveListener = new();
    private static readonly TacticalBanner TacticalEvent = new();
    private static readonly TacticalPulse TacticalKillsPulse = new(), TacticalScorePulse = new();
    private static readonly List<(PersistentID Id, float Points, float Time)> TacticalCredits = new();
    private static PersistentID _tacticalBannerTarget;
    private static MissionManager _tacticalMatch;
    private static Player _tacticalPlayer;
    private static int _tacticalKills;
    private static CanvasGroup _tacticalBannerGroup;
    private static RectTransform _tacticalBannerRect;
    private static TextMeshProUGUI _tacticalBannerTitle, _tacticalBannerDetail, _tacticalKillCount, _tacticalScore;

    private static void BuildTacticalObjectives()
    {
        _tacticalObjectiveCount = 0;
        TacticalObjectives.Clear();
        _tacticalObjectiveBlock = Rect("Objectives", _root.transform, TacticalTopLeft, TacticalTopLeft, DataBlockBase, new Vector2(300f, 44f));
        if (_tactical) _dataBlock = _tacticalObjectiveBlock;
        for (int i = 0; i < TacticalLayout.ObjectiveLimit; i++)
        {
            var card = TacticalRect("Objective", _tacticalObjectiveBlock, 0f, -i * TacticalObjectiveHeight, 300f, 39f);
            Fill(card, TacticalPanel);
            Fill(TacticalRect("FactionEdge", card, 0f, 0f, 2f, 39f), TacticalFriendly);
            var name = TacticalLabel("Name", card, 14f, 10f, -2f, 280f, 18f);
            name.richText = false;
            var status = TacticalLabel("ProgressAndRange", card, 11f, 10f, -19f, 280f, 13f);
            var track = TacticalRect("Track", card, 10f, -34f, 280f, 2f);
            Fill(track, TacticalRule);
            var fill = TacticalRect("Progress", track, 0f, 0f, 0f, 2f);
            fill.anchorMin = Vector2.zero;
            Fill(fill, TacticalFriendly);
            card.gameObject.SetActive(false);
            TacticalObjectives.Add((card, name, status, fill));
        }
        _tacticalMission = TacticalLabel("MissionTime", _tacticalObjectiveBlock, 13f, 1f, 0f, 298f, 19f);
        _tacticalKeys = TacticalLabel("KeyHints", _tacticalObjectiveBlock, 11f, 1f, -18f, 298f, 16f);
    }

    private static void RefreshTacticalObjectives(Aircraft aircraft)
    {
        DynamicMap map = SceneSingleton<DynamicMap>.i;
        FactionHQ hq = map != null ? map.HQ : null;
        _tacticalObjectiveCount = 0;
        if (hq != null && MissionManager.Runner != null && MissionPosition.TryGetActiveObjectives(hq, out var objectives) && objectives != null)
        {
            MissionPosition.GetAllPositionsResults(hq, aircraft.transform.GlobalPosition(), includeHidden: false, TacticalPositions);
            foreach (var objective in objectives)
            {
                if (!TacticalLayout.ShowObjective(objective is IObjectiveWithPosition, objective.SavedObjective.Hidden, objective.FactionHQ == hq))
                    continue;
                var card = TacticalObjectives[_tacticalObjectiveCount++];
                float range = float.PositiveInfinity;
                foreach (var position in TacticalPositions)
                    if (position.Objective == objective) range = Mathf.Min(range, position.Distance);
                card.Name.text = objective.SavedObjective.DisplayName;
                card.Progress.text = TacticalLayout.ObjectivePercent(objective.CompletePercent) +
                    (float.IsPositiveInfinity(range) ? "" : "  /  " + UnitConverter.DistanceReading(range));
                card.Fill.anchorMax = new Vector2(TacticalLayout.ObjectiveProgress(objective.CompletePercent), 1f);
                card.Fill.offsetMin = Vector2.zero;
                card.Fill.offsetMax = Vector2.zero;
                if (_tacticalObjectiveCount == TacticalObjectives.Count) break;
            }
        }
        for (int i = 0; i < TacticalObjectives.Count; i++)
            TacticalObjectives[i].Card.gameObject.SetActive(i < _tacticalObjectiveCount);

        var mission = NetworkSceneSingleton<MissionManager>.i;
        _tacticalMission.text = "MISSION  " + UnitConverter.TimeOfDay(mission != null ? mission.MissionTime / 3600f : 0f, true);
        _tacticalKeys.text = TacticalHint("Map", "MAP") + TacticalHint("Radar", "RADAR") + TacticalHint("Next Weapon", "WPN");
    }

    private static string TacticalHint(string action, string label)
    {
        string key = TacticalKey(action);
        return key.Length == 0 ? "" : $"<color=#FFC83D>[<noparse>{key}</noparse>]</color> {label}  ";
    }

    // Screen pixels to root units, from the last layout pass; the frame re-syncs to the map with it.
    private static float _tacticalMapUnit;

    // Run last before the canvases draw (after HudPresentation has put the map back): on a camera
    // switch frame the map can sit somewhere else when PlaceTacticalMission reads it, and the frame
    // would flash there for a frame.
    internal static void SyncTacticalMapFrame()
    {
        if (!_builtTacticalMap || _tacticalMapFrame == null || _tacticalMapUnit <= 0f || _root == null || !_root.activeInHierarchy) return;
        float angle = 0f;
        bool visible = _tactical ? MapScreenRect(out Rect map) : TacticalSkinnedMapRect(out map, out angle);
        if (_tacticalMapFrame.gameObject.activeSelf != visible) _tacticalMapFrame.gameObject.SetActive(visible);
        if (!visible) return;
        PlaceTacticalMapFrame(map.position * _tacticalMapUnit, map.size * _tacticalMapUnit, angle);
        if (_tactical) PlaceUnderMapFrame(_tacticalMapUnit);
    }

    // The objectives hang under the map. They follow the frame, never the map itself, so a wrong map rect
    // that the frame skips cannot move them either (they flashed to the bottom centre on slow frames).
    private static void PlaceUnderMapFrame(float unit)
    {
        Vector2 at = _tacticalMapFrame.anchoredPosition;
        PlaceTacticalObjectives(new Vector2(at.x, at.y - 1080f - 9f), Mathf.Clamp(_tacticalMapFrame.sizeDelta.x, 180f, 360f), unit);
    }

    // The map's reported rect can be wrong for a single render (the frame flashed to the screen
    // centre or the flight path, very rarely, even in level flight). A big jump is taken only once
    // the map is still there on a later frame; small moves (zoom, layout editor) apply at once.
    private static Vector2 _mapFramePendingPosition, _mapFramePendingSize;
    private static int _mapFramePendingFrame = -1;

    private static void PlaceTacticalMapFrame(Vector2 position, Vector2 size, float angle = 0f)
    {
        Vector2 currentPosition = _tacticalMapFrame.anchoredPosition, currentSize = _tacticalMapFrame.sizeDelta;
        bool fresh = currentSize.x < 1f;
        bool jump = (position - currentPosition).sqrMagnitude > 40f * 40f || (size - currentSize).sqrMagnitude > 40f * 40f;
        if (jump && !fresh)
        {
            bool samePending = (position - _mapFramePendingPosition).sqrMagnitude < 4f * 4f
                               && (size - _mapFramePendingSize).sqrMagnitude < 4f * 4f;
            if (!samePending || _mapFramePendingFrame < 0)
            {
                _mapFramePendingPosition = position; _mapFramePendingSize = size;
                _mapFramePendingFrame = Time.frameCount;
                return;
            }
            if (Time.frameCount == _mapFramePendingFrame) return;
        }
        _mapFramePendingFrame = -1;
        _tacticalMapFrame.localRotation = Quaternion.Euler(0f, 0f, angle);
        if (currentPosition != position) _tacticalMapFrame.anchoredPosition = position;
        if (currentSize != size) _tacticalMapFrame.sizeDelta = size;
    }

    private static void PlaceTacticalMission(float unit)
    {
        _tacticalMapUnit = unit;
        bool visible = MapScreenRect(out Rect map);
        _tacticalMapFrame.gameObject.SetActive(visible);
        if (visible)
        {
            PlaceTacticalMapFrame(map.position * unit, map.size * unit);
            PlaceUnderMapFrame(unit);
        }
        else PlaceTacticalObjectives(DataBlockBase, 300f, unit);
        var stockPanel = visible ? SceneSingleton<DynamicMap>.i?.hudMapAnchor?.parent?.GetComponent<Image>() : null;
        if (_tacticalNativeMapPanel != stockPanel)
        {
            RestoreTacticalMap();
            if (stockPanel != null && stockPanel.enabled)
            {
                _tacticalNativeMapPanel = stockPanel;
                stockPanel.enabled = false;
            }
        }
    }

    private static void PlaceTacticalObjectives(Vector2 position, float width, float unit)
    {
        float footer = _tacticalObjectiveCount * TacticalObjectiveHeight;
        _tacticalObjectiveBlock.sizeDelta = new Vector2(width, footer + 34f);
        for (int i = 0; i < _tacticalObjectiveCount; i++)
        {
            var card = TacticalObjectives[i];
            card.Card.sizeDelta = new Vector2(width, 39f);
            card.Name.rectTransform.sizeDelta = new Vector2(width - 20f, 18f);
            card.Progress.rectTransform.sizeDelta = new Vector2(width - 20f, 13f);
            ((RectTransform)card.Fill.parent).sizeDelta = new Vector2(width - 20f, 2f);
        }
        _tacticalMission.rectTransform.anchoredPosition = new Vector2(1f, -footer);
        _tacticalKeys.rectTransform.anchoredPosition = new Vector2(1f, -footer - 18f);
        _tacticalKeys.rectTransform.sizeDelta = new Vector2(width - 2f, 16f);
        Offset(_tacticalObjectiveBlock, _tactical ? DataBlockItem : HudElementPositions.TacticalObjectives, position, unit);
    }

    private static void RestoreTacticalMap()
    {
        if (_tacticalNativeMapPanel != null) _tacticalNativeMapPanel.enabled = true;
        _tacticalNativeMapPanel = null;
    }

    private static bool TacticalSelected => Plugin.IsActive && HudElementPositions.Style?.Value == HudStyle.Tactical;

    private static void BuildTacticalEvents()
    {
        MissionManager.onObjectiveComplete.AddListener(TacticalObjectiveListener, OnTacticalObjectiveComplete);
        TacticalKillsPulse.Reset();
        TacticalScorePulse.Reset();
        Vector2 corner = _killFeed.anchorMin;
        var placement = TacticalCounterPlacement;
        _tacticalCounters = _tactical
            ? Rect("PlayerCounters", _killFeed, corner, corner, new Vector2(0f, -124f), new Vector2(182f, 38f))
            : Rect("PlayerCounters", _root.transform, placement.Corner, placement.Corner, placement.Position, new Vector2(182f, 38f));
        var counters = _tacticalCounters;
        _tacticalKillCount = TacticalCounter(counters, "KILLS", 0f);
        _tacticalScore = TacticalCounter(counters, "SCORE", 91f);
        if (_tactical)
        {
            _tacticalFunds = TacticalLabel("Funds", counters, 13f, -44f, -41f, 221f, 22f, alignment: TextAlignmentOptions.Right);
            _tacticalFunds.color = Color.white;
            _tacticalFunds.gameObject.SetActive(false);
        }
        _tacticalBannerRect = Rect("TacticalEvent", _root.transform, Vector2.one * 0.5f, Vector2.one * 0.5f,
            new Vector2(0f, 192f), new Vector2(374f, 52f));
        Fill(TacticalRect("TitleStrip", _tacticalBannerRect, 0f, 0f, 374f, 27f), TacticalPanel);
        Fill(TacticalRect("TopRule", _tacticalBannerRect, 0f, 0f, 374f, 1f), TacticalAccent);
        _tacticalBannerGroup = _tacticalBannerRect.gameObject.AddComponent<CanvasGroup>();
        _tacticalBannerTitle = TacticalLabel("Title", _tacticalBannerRect, 20f, 4f, 0f, 366f, 27f, alignment: TextAlignmentOptions.Center);
        _tacticalBannerTitle.color = TacticalAccent;
        _tacticalBannerTitle.richText = false;
        _tacticalBannerDetail = TacticalLabel("Details", _tacticalBannerRect, 15f, 4f, -28f, 366f, 24f, alignment: TextAlignmentOptions.Center);
        _tacticalBannerDetail.richText = false;
        _tacticalBannerRect.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI TacticalCounter(RectTransform parent, string name, float x)
    {
        var tile = TacticalRect(name, parent, x, 0f, 86f, 37f);
        Fill(tile, TacticalPanel);
        Fill(TacticalRect("TopRule", tile, 0f, 0f, 86f, 1f), TacticalRule);
        TacticalLabel("Label", tile, 10f, 7f, -1f, 72f, 13f, name);
        return TacticalLabel("Value", tile, 19f, 7f, -13f, 72f, 23f);
    }

    private static void ResetTacticalPresentation()
    {
        RestoreTacticalMap();
        RestoreTacticalFunds();
        _tacticalFunds = null;
        RestoreSkinnedKillPopup();
        _tacticalFunds = _tacticalHeading = _tacticalTarget = _tacticalPlace = null;
        _tacticalCompass = _tacticalMapFrame = _tacticalObjectiveBlock = _tacticalCounters = _tacticalBannerRect = null;
        _mapFramePendingFrame = -1;
        _tacticalMapUnit = 0f;
        MissionManager.onObjectiveComplete.RemoveListener(TacticalObjectiveListener);
        TacticalEvent.Clear();
        _tacticalBannerTarget = default;
    }

    private static void SyncTacticalPlayer()
    {
        var match = NetworkSceneSingleton<MissionManager>.i;
        GameManager.GetLocalPlayer(out Player player);
        if (ReferenceEquals(match, _tacticalMatch) && ReferenceEquals(player, _tacticalPlayer)) return;
        _tacticalMatch = match;
        _tacticalPlayer = player;
        _tacticalKills = 0;
        TacticalCredits.Clear();
        TacticalEvent.Clear();
        _tacticalBannerTarget = default;
        TacticalKillsPulse.Reset();
        TacticalScorePulse.Reset();
    }

    private static void OnTacticalObjectiveComplete(Objective objective)
    {
        if (!TacticalBannerEnabled || objective == null || objective.SavedObjective.Hidden) return;
        GameManager.GetLocalHQ(out FactionHQ hq);
        if (hq == null || objective.FactionHQ != hq) return;
        SyncTacticalPlayer();
        TacticalEvent.Replace("> OBJECTIVE COMPLETE <", objective.SavedObjective.DisplayName, Time.unscaledTime);
        _tacticalBannerTarget = default;
    }

    private static void AddTacticalKill(PersistentID killer, PersistentID killed, KillType type, PersistentUnit victim, Aircraft local)
    {
        if (!Plugin.IsActive || local == null || killer != local.persistentID || killer == killed) return;
        SyncTacticalPlayer();
        if (type != KillType.Missile) _tacticalKills++;
        if (!TacticalBannerEnabled) return;
        float now = Time.unscaledTime;
        string name = string.IsNullOrEmpty(victim?.unitName) ? type.ToString() : victim.unitName;
        TacticalEvent.Replace("> TARGET DESTROYED <", name, now);
        _tacticalBannerTarget = killed;
        for (int i = TacticalCredits.Count - 1; i >= 0; i--)
        {
            var credit = TacticalCredits[i];
            if (credit.Id != killed || now - credit.Time > TacticalBanner.Duration) continue;
            TacticalEvent.Points = credit.Points;
            TacticalCredits.RemoveAt(i);
            break;
        }
    }

    internal static void AddTacticalCredit(PersistentID target, float credit, FactionHQ.RewardType action)
    {
        if (!TacticalBannerEnabled || action != FactionHQ.RewardType.Kill || !target.IsValid || credit == 0f) return;
        SyncTacticalPlayer();
        float now = Time.unscaledTime;
        if (target == _tacticalBannerTarget && TacticalEvent.Sample(now, out _, out _))
        {
            TacticalEvent.Points = credit;
            return;
        }
        if (TacticalCredits.Count == 12) TacticalCredits.RemoveAt(0);
        TacticalCredits.Add((target, credit, now));
    }

    private static void UpdateTacticalEvents()
    {
        if (_tactical || TacticalCompassVisible)
        {
            if (!_tactical)
            {
                bool barShown = _topBar != null && !ElementLooks.Get(TopBarItem).Hidden;
                _tacticalFunds.rectTransform.anchoredPosition = new Vector2(0f, barShown ? -133f : -82f);
            }
            UpdateTacticalFunds();
        }
        else if (_tacticalAllocationDisplay != null || _tacticalNativeFundsWasEnabled) RestoreTacticalFunds();
        SyncTacticalPlayer();
        float now = Time.unscaledTime;
        bool preview = HudLayoutEditor.IsOpen;
        _tacticalKillCount.text = _tacticalKills.ToString();
        TacticalKillsPulse.Observe(_tacticalKills, now);
        _tacticalKillCount.color = Color.Lerp(Color.white, TacticalAccent, TacticalKillsPulse.Strength(now));
        _tacticalScore.transform.parent.gameObject.SetActive(_tacticalPlayer != null || preview);
        if (_tacticalPlayer != null || preview)
        {
            float score = _tacticalPlayer != null ? _tacticalPlayer.PlayerScore : 0f;
            _tacticalScore.text = score.ToString("F1");
            TacticalScorePulse.Observe(score, now);
            _tacticalScore.color = Color.Lerp(Color.white, TacticalAccent, TacticalScorePulse.Strength(now));
        }

        bool show = TacticalEvent.Sample(now, out float alpha, out float slide);
        if (!_tactical && !TacticalBannerEnabled)
        {
            RestoreSkinnedKillPopup();
            TacticalEvent.Clear();
            _tacticalBannerTarget = default;
            TacticalCredits.Clear();
            show = false;
        }
        bool previewBanner = !_tactical && preview && TacticalBannerEnabled && !show;
        _tacticalBannerRect.gameObject.SetActive(show || previewBanner);
        if (previewBanner)
        {
            _tacticalBannerGroup.alpha = 1f;
            _tacticalBannerRect.anchoredPosition = TacticalBannerBase;
            _tacticalBannerTitle.text = "> TARGET DESTROYED <";
            _tacticalBannerDetail.text = "";
        }
        if (!show) return;
        _tacticalBannerRect.anchoredPosition = new Vector2(0f, 192f - slide);
        _tacticalBannerGroup.alpha = alpha;
        _tacticalBannerTitle.text = TacticalEvent.Title;
        _tacticalBannerDetail.text = TacticalEvent.Points.HasValue
            ? $"{TacticalEvent.Detail}  {TacticalEvent.Points.Value:+0.0;-0.0} PTS" : TacticalEvent.Detail;
    }
}

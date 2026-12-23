using HarmonyLib;
using TMPro;
using UnityEngine;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private static MessageFeed _messages;
    private static RectTransform _chatBox;
    private static Vector2 _chatBase;
    private static Vector3 _chatScale;
    private static Quaternion _chatRotation;
    private static TextMeshProUGUI _mutedKills;

    [HarmonyPatch(typeof(MessageFeed), nameof(MessageFeed.Update))]
    private static class ChatClock
    {
        private static void Prefix(MessageFeed __instance, ref float now) =>
            now = ElementLooks.FeedTime(ArcadeMessages.Persistent, __instance == _messages, now);
    }

    // The game puts its log in the top-left corner. While it stays on screen, start it below
    // what the style keeps there: Tactical's map, Wingman's targeting screen, Thunder's data block.
    private static float ChatDrop(HudStyle style) => style switch
    {
        HudStyle.Tactical => -400f,
        HudStyle.Wingman => -310f,
        HudStyle.Thunder => -230f,
        _ => 0f,
    };

    // Wingman's speed readout sits close to the log; a full log would touch it at the game's size.
    private static float ChatSize(HudStyle style) => style == HudStyle.Wingman ? 0.78f : 1f;

    private static void ReleaseChat()
    {
        if (_chatBox != null)
        {
            _chatBox.anchoredPosition = _chatBase;
            _chatBox.localScale = _chatScale;
            _chatBox.localRotation = _chatRotation;
        }
        _chatBox = null;
        if (_mutedKills != null) _mutedKills.enabled = true;
        _mutedKills = null;
        _messages = null;
    }

    [HarmonyPatch(typeof(MessageUI), "LateUpdate")]
    private static class ChatLayout
    {
        private static void Prefix(MessageFeed ___messageFeed, GameObject ___messageBackground,
            TextMeshProUGUI ___killFeedText)
        {
            if (!Plugin.IsActive || ___messageBackground == null)
            {
                ReleaseChat();
                return;
            }

            var box = (RectTransform)___messageBackground.transform;
            if (_chatBox != box)
            {
                ReleaseChat();
                _chatBox = box;
                _chatBase = box.anchoredPosition;
                _chatScale = box.localScale;
                _chatRotation = box.localRotation;
            }
            _messages = ___messageFeed;
            bool mute = ArcadeMessages.Persistent && UseCustomFeed && FeedMode != KillFeedMode.Off
                && !ElementLooks.Get(KillFeedItem).Hidden;
            if (mute && ___killFeedText != null && ___killFeedText.enabled)
            {
                _mutedKills = ___killFeedText;
                _mutedKills.enabled = false;
            }
            else if (!mute && _mutedKills != null)
            {
                _mutedKills.enabled = true;
                _mutedKills = null;
            }
        }

        // Sample after both feeds have trimmed and refreshed. Keep the input usable
        // even if the player hid the passive log in the layout editor.
        private static void Postfix(ChatBox ___chat)
        {
            if (_chatBox == null) return;
            const int id = HudElementPositions.ChatLog;
            var look = ElementLooks.Get(id);
            bool open = ___chat.gameObject.activeSelf;
            bool hidden = HudHide.Hidden || HudHide.GameUiHidden || PlayerSettings.cinematicMode
                || (!open && (look.Hidden || (_mutedKills != null && _messages.NoText)));
            float scale = Mathf.Abs(_chatBox.parent.lossyScale.x);
            Vector2 start = new(0f, ArcadeMessages.Persistent ? ChatDrop(HudElementPositions.Style.Value) * Screen.height / 1080f : 0f);
            _chatBox.anchoredPosition = _chatBase + (start + HudElementPositions.PixelOffset(id)) / Mathf.Max(scale, 0.001f);
            _chatBox.localScale = hidden ? Vector3.zero : _chatScale * look.Scale * (ArcadeMessages.Persistent ? ChatSize(HudElementPositions.Style.Value) : 1f);
            _chatBox.localRotation = _chatRotation * Quaternion.Euler(0f, 0f, look.Rotation);
        }
    }
}

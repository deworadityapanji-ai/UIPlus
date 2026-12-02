using System;

namespace UIPlus.Helpers;

// Mission scripts aren't standardised about naming who is talking. Recognise the two common
// forms, "[Name] text" and "Name: text" (or "Name : text"), so the subtitle can show a speaker.
internal static class MissionSpeaker
{
    private const int MaxName = 32, MaxWords = 4;

    internal static bool TrySplit(string line, out string speaker, out string body)
    {
        speaker = "";
        body = line ?? "";
        if (string.IsNullOrWhiteSpace(line)) return false;
        string text = line.Trim();

        if (text[0] == '[')
        {
            int close = text.IndexOf(']');
            if (close > 1 && Accept(text.Substring(1, close - 1), text.Substring(close + 1), out speaker, out body))
                return true;
        }

        int colon = text.IndexOf(':');
        // "12:30" or "http://" are not speakers: the colon must be followed by a space.
        if (colon > 0 && colon + 1 < text.Length && text[colon + 1] == ' '
            && Accept(text.Substring(0, colon), text.Substring(colon + 1), out speaker, out body))
            return true;

        speaker = "";
        body = text;
        return false;
    }

    private static bool Accept(string name, string rest, out string speaker, out string body)
    {
        speaker = name.Trim();
        body = rest.Trim();
        if (speaker.Length == 0 || speaker.Length > MaxName || body.Length == 0) return false;
        if (speaker.IndexOfAny(new[] { '.', '!', '?', '[', ']', ':' }) >= 0) return false;
        if (speaker.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length > MaxWords) return false;
        return true;
    }
}

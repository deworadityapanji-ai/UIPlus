using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace UIPlus.Helpers;

// Mission scripts aren't standardised about naming who is talking. Recognise the two common
// forms, "[Name] text" and "Name: text" (or "Name : text"), so the subtitle can show a speaker.
internal static class MissionSpeaker
{
    private const int MaxName = 32, MaxWords = 4;
    private static readonly Regex Tags = new(@"<[^>]+>");
    private static readonly Regex Links = new(@"</?link(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^>\s]+))?\s*>", RegexOptions.IgnoreCase);
    private static readonly Regex SpeakerLink = new(@"<link\s*=\s*(?:""(?<id>[^""]*)""|'(?<id>[^']*)'|(?<id>[^>\s]+))\s*>(?<name>.*?)</link\s*>", RegexOptions.IgnoreCase);

    internal enum Relation { Friendly, Enemy, Neutral }

    internal static string PlainName(string text) => Tags.Replace(text, "").Trim();

    // Only a link surrounding the whole speaker supplies an affiliation. Body links never do.
    internal static string Affiliation(string speaker)
    {
        foreach (Match match in SpeakerLink.Matches(speaker))
            if (PlainName(match.Groups["name"].Value) == PlainName(speaker))
                return match.Groups["id"].Value.Trim();
        return "";
    }

    internal static Relation? TaggedRelation(string affiliation, Func<string, Relation?> faction)
    {
        switch (affiliation.ToLowerInvariant())
        {
            case "friendly": return Relation.Friendly;
            case "enemy": return Relation.Enemy;
            case "neutral": return Relation.Neutral;
        }
        return affiliation.StartsWith("faction:", StringComparison.OrdinalIgnoreCase)
            ? faction(affiliation.Substring(8).Trim()) : null;
    }

    internal static string DisplayName(string speaker, bool overrideColour)
    {
        string name = Links.Replace(speaker, "");
        return overrideColour
            ? Regex.Replace(name, @"</?color(?:\s*=[^>]*)?\s*>|<#[0-9a-f]{3,8}>", "", RegexOptions.IgnoreCase)
            : name;
    }

    internal static bool HasColour(string speaker) =>
        Regex.IsMatch(speaker, @"<(?:color\s*=|#[0-9a-f]{3,8}>)", RegexOptions.IgnoreCase);

    internal static bool TrySplit(string line, out string speaker, out string body)
    {
        speaker = "";
        body = line ?? "";
        if (string.IsNullOrWhiteSpace(line)) return false;
        string text = line.Trim();
        var visible = new StringBuilder();
        var positions = new List<int>();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<')
            {
                int end = text.IndexOf('>', i);
                if (end >= 0) { i = end; continue; }
            }
            positions.Add(i);
            visible.Append(text[i]);
        }
        string plain = visible.ToString();
        int leading = plain.Length - plain.TrimStart().Length;
        if (leading > 0) { positions.RemoveRange(0, leading); plain = plain.Substring(leading); }
        if (!TrySplitPlain(plain, out string name, out _)) { body = text; return false; }
        bool bracket = plain[0] == '[';
        int delimiter = bracket ? plain.IndexOf(']') : plain.IndexOf(':');
        int after = positions[delimiter] + 1;
        // A wrapper may include the delimiter: <link="friendly">[HQ]</link> text.
        while (after < text.Length && text.Substring(after).StartsWith("</", StringComparison.Ordinal))
        {
            int end = text.IndexOf('>', after);
            if (end < 0) break;
            after = end + 1;
        }
        speaker = text.Substring(0, positions[delimiter]) + text.Substring(positions[delimiter] + 1, after - positions[delimiter] - 1);
        if (bracket) speaker = speaker.Remove(positions[0], 1);
        speaker = speaker.Trim();
        body = text.Substring(after).Trim();
        return name.Length > 0;
    }

    private static bool TrySplitPlain(string line, out string speaker, out string body)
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

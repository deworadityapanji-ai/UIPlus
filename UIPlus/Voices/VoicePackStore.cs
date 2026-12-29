using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace UIPlus.Voices;

/// <summary>
/// The voice packs that can be installed with one click. They are not part of UI Plus: each is fetched
/// from where its author published it, and only when the player clicks. The list is fixed, every file is
/// checked against a known SHA-256, and only sounds and text files are taken out of it.
/// </summary>
internal static class VoicePackStore
{
    // Neutral Observer's repository, at one exact state, so the files cannot change underneath the list.
    private const string Source = "https://raw.githubusercontent.com/SonPamungkas/NO-WSO-Yappinator/698d427128c567983f2c7bfaaf023742dc7addb2/VoicePacks/";
    private const string Page = "https://github.com/SonPamungkas/NO-WSO-Yappinator/tree/master/VoicePacks";

    internal sealed class Offer
    {
        internal string Name, Author, File, Sha256, About;
        internal int Bytes;
        /// <summary>The folders it installs, one per pack inside.</summary>
        internal string[] Folders;

        internal bool Busy;
        internal string Progress, Error;

        /// <summary>False for a format UI Plus cannot unpack: its button opens the web page instead.</summary>
        internal bool OneClick => Sha256 != null;
        internal bool Installed => Folders.All(CopilotVoices.Packs.ContainsKey);
        internal string Size => $"{Bytes / 1048576f:0.#} MB";
    }

    internal static readonly Offer[] Offers =
    {
        new() { Name = "Galaxy 2", Author = "nikkorap", File = "Galaxy2 (by Nikkorap).7z", Bytes = 13502419, About = "with subtitles",
            Sha256 = "f1462b366cb7b8122ca9c8edf1862ce21c01254de8dc9ba9412fd2152489c7ac", Folders = new[] { "Galaxy2 (by Nikkorap)" } },
        new() { Name = "Prez", Author = "nikkorap", File = "Prez (by Nikkorap).7z", Bytes = 6324694,
            Sha256 = "502c480bfeab4ff5aedb7c97c2055c07979d646f12a06b15ffba2a048c5a876f", Folders = new[] { "Prez (by Nikkorap)" } },
        new() { Name = "Eye-Tee and Prez", Author = "Neutral Observer", File = "Eye-Tee & Prez WSO (by Neutral Observer).zip", Bytes = 6397209, About = "two packs",
            Sha256 = "0a48ea5f4194655fa23416b03b38a0d7832666018b3e9d277b9855f933403430", Folders = new[] { "Eye-Tee_Driver", "Prez _Monarch" } },
        new() { Name = "Sky Eye (AWACS)", Author = "Littlesneez", File = "AWACS Sky Eye (by Littlesneez).7z", Bytes = 1898010,
            Sha256 = "63a9222fad3a03e7fd68f4b19f98b76b8cf4a60c5d831bcb399340cc66d57ee1", Folders = new[] { "AWACS Sky Eye (by Littlesneez)" } },
        new() { Name = "Pixy", Author = "Littlesneez", File = "Pixy (by Littlesneez).7z", Bytes = 5514838,
            Sha256 = "49834cfa815b3ea9275fd5507e02a8b24257069e6fb284f525f82c60542b2ab3", Folders = new[] { "Pixy (by Littlesneez)" } },
        new() { Name = "Jester", Author = "lazy1lol", File = "WSO Jester (by lazy1lol).7z", Bytes = 1721102,
            Sha256 = "f8f0e9ccdddc8cdb495616d3a7a8fe9c1adc8f82006db64f5c3028a851704e11", Folders = new[] { "WSO Jester (by lazy1lol)" } },
        new() { Name = "Highfleet 2", Author = "phoenix1509", File = "Highfleet2 (by phoenix1509).7z", Bytes = 14745879,
            Sha256 = "3efde73d0e0550d81baa7fe5039f8fb780d6273c45608240936d857273bb7ede", Folders = new[] { "Highfleet2 (by phoenix1509)" } },
        new() { Name = "Highfleet Russian", Author = "giorno0075", File = "HighfleetRu (by giorno0075).7z", Bytes = 13623276,
            Sha256 = "5299365b4c9f11536347806c7c10ee379fc72d4505d8071a4a257f70bb693a30", Folders = new[] { "HighfleetRu (by giorno0075)" } },
        new() { Name = "KlawShout", Author = "Klawifiantix", File = "KlawShout (by Klawifiantix).rar", Bytes = 7878970, About = "a .rar: unpack it yourself",
            Folders = new[] { "KlawShout (Klawifiantix) MP3" } },
    };

    /// <summary>A pack arrived; the settings page fills its lists again.</summary>
    internal static event Action Changed;

    /// <summary>The player clicked it.</summary>
    internal static async void Get(Offer offer)
    {
        if (offer.Busy || offer.Installed) return;
        if (!offer.OneClick) { Application.OpenURL(Page); return; }
        offer.Busy = true;
        offer.Error = null;
        offer.Progress = "0%";
        try
        {
            using UnityWebRequest request = UnityWebRequest.Get(Source + Uri.EscapeDataString(offer.File));
            request.redirectLimit = 0;
            UnityWebRequestAsyncOperation sending = request.SendWebRequest();
            float moved = Time.realtimeSinceStartup;
            ulong before = 0;
            while (!sending.isDone)
            {
                if (request.downloadedBytes > (ulong)offer.Bytes) { request.Abort(); throw new InvalidDataException("the file is not the expected one"); }
                if (request.downloadedBytes != before) { before = request.downloadedBytes; moved = Time.realtimeSinceStartup; }
                else if (Time.realtimeSinceStartup - moved > 30f) { request.Abort(); throw new IOException("no answer from GitHub"); }
                offer.Progress = $"{request.downloadedBytes * 100f / offer.Bytes:0}%";
                await Task.Yield();
            }
            if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
            offer.Progress = "Unpacking";
            byte[] data = request.downloadHandler.data;
            string root = VoicePacks.PlayerDirectory(BepInEx.Paths.ConfigPath);
            await Task.Run(() => Install(offer, data, root));
            CopilotVoices.RefreshPacks();
            // Someone who had no pack, or no valid choice, wants to hear this one.
            if (!CopilotVoices.Packs.ContainsKey(CopilotVoices.Pack.Value)) CopilotVoices.Pack.Value = offer.Folders[0];
            Plugin.Logger.LogInfo($"Copilot voices: installed {offer.Name} by {offer.Author} in {root}.");
        }
        catch (Exception e)
        {
            offer.Error = e.Message;
            Plugin.Logger.LogWarning($"Copilot voices: could not install {offer.Name}: {e}");
        }
        offer.Busy = false;
        Changed?.Invoke();
    }

    /// <summary>Checks the archive and unpacks it. A pack is only ever there whole: it is built aside and moved in.</summary>
    internal static void Install(Offer offer, byte[] data, string root)
    {
        using (SHA256 sha = SHA256.Create())
        {
            string hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            if (hash != offer.Sha256) throw new InvalidDataException("the file is not the expected one");
        }
        List<(string Path, byte[] Data)> files = offer.File.EndsWith(".zip") ? ReadZip(data) : SevenZip.Read(data);
        foreach (string folder in offer.Folders)
        {
            string target = Path.Combine(root, folder);
            if (Directory.Exists(target)) continue;   // the player's own copy
            string building = Path.Combine(root, ".installing-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(building);
            try
            {
                foreach (var (path, bytes) in files)
                {
                    // Exactly <folder>/<file>: nothing an archive says can lead anywhere else.
                    string[] parts = path.Split('/', '\\');
                    if (parts.Length != 2 || parts[0] != folder || !Wanted(parts[1])) continue;
                    File.WriteAllBytes(Path.Combine(building, parts[1]), bytes);
                }
                Directory.Move(building, target);
            }
            finally { if (Directory.Exists(building)) Directory.Delete(building, true); }
        }
    }

    private static bool Wanted(string name) => name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && (VoicePacks.IsSound(name) || name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));

    private static List<(string, byte[])> ReadZip(byte[] data)
    {
        var files = new List<(string, byte[])>();
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (entry.Name.Length == 0) continue;
            using Stream from = entry.Open();
            using var to = new MemoryStream();
            from.CopyTo(to);
            files.Add((entry.FullName, to.ToArray()));
        }
        return files;
    }
}

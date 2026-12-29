using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UIPlus.Helpers;
using UnityEngine;
using UnityEngine.Networking;

namespace UIPlus.Voices;

/// <summary>
/// A copilot or controller who talks while you fly: WSO Yappinator (nikkorap; kept up to date by Neutral
/// Observer), built in. Stays off while a working separate copy of the mod is installed.
/// </summary>
internal sealed class CopilotVoices : MonoBehaviour
{
    internal const string Section = "Copilot Voices";
    private const string OldConfig = "com.nikkorap.WSOYappinator.cfg";

    internal static ConfigEntry<bool> Enabled, SingleSeat, RandomPack, Subtitles;
    internal static ConfigEntry<float> Volume, Chance, Pause, MinDamage;
    internal static ConfigEntry<string> Pack, AircraftPacks;

    private static CopilotVoices _instance;

    /// <summary>The voice packs found; read again whenever a mission or the settings page opens.</summary>
    internal static SortedDictionary<string, string> Packs { get; private set; } = new();

    internal static void Bind(ConfigFile config)
    {
        // The first time, start from the settings of the separate mod.
        var old = new OldSettings(OldConfig);
        Enabled = config.Bind(Section, "Enabled", old.Get("General", "Enable Mod", true),
            "Voice lines while you fly: missile launches, warnings, kills, damage and more. Needs a voice pack.");
        Pack = config.Bind(Section, "VoicePack", old.Get("General", "Voiceline Set", ""),
            $"The voice pack to use (its folder name). Empty: the first one found. Packs are folders of sound files in {VoicePacks.RelativeDirectory}; packs installed for WSO Yappinator are found as well.");
        Volume = config.Bind(Section, "Volume", (float)Mathf.Min(100, old.Get("General", "Voiceline Volume", 100)),
            new ConfigDescription("Volume in percent, on top of the game's own sound settings.", new AcceptableValueRange<float>(0f, 100f)));
        SingleSeat = config.Bind(Section, "SingleSeat", old.Get("General", "Imaginary copilot", false),
            "Also talk in aircraft with one seat or none.");
        Subtitles = config.Bind(Section, "Subtitles", true,
            "Show the words as subtitles, for packs with a dialogue file.");
        RandomPack = config.Bind(Section, "RandomPack", old.Get("General", "Random Voicepack On Spawn", false),
            "Use a random voice pack for every sortie.");
        AircraftPacks = config.Bind(Section, "AircraftPacks", "",
            "Voice packs for single aircraft, by the game's name for them, as in: Multirole1=Galaxy, COIN=Off. The settings page sets this for the aircraft you are flying.");
        Chance = config.Bind(Section, "Chance", (float)old.Get("General", "Base Chance %", 100),
            new ConfigDescription("How often a line is spoken, in percent. Important lines are always more likely.", new AcceptableValueRange<float>(0f, 100f)));
        Pause = config.Bind(Section, "Pause", old.Get("General", "Minimum Cooldown (s)", 4f),
            new ConfigDescription("Least time in seconds between two lines of the same importance.", new AcceptableValueRange<float>(0f, 60f)));
        MinDamage = config.Bind(Section, "MinDamage", old.Get("General", "minimum damage to play voiceline", 15000f),
            "Hits weaker than this are not commented on.");
    }

    internal static void RefreshPacks() => Packs = VoicePacks.Find(Paths.ConfigPath, Paths.PluginPath);

    /// <summary>On, and no working separate copy of the mod does it already.</summary>
    internal static bool Active => Enabled.Value && YappinatorCompat.Installed != YappinatorCompat.Copy.Working;

    // ---- which pack ----

    internal const string Off = "Off";

    /// <summary>The pack chosen for one aircraft: a name, "Off", or null for the general choice.</summary>
    internal static string PackFor(string aircraft)
    {
        foreach (string pair in AircraftPacks.Value.Split(','))
        {
            int equals = pair.IndexOf('=');
            if (equals > 0 && string.Equals(pair.Substring(0, equals).Trim(), aircraft, StringComparison.OrdinalIgnoreCase))
                return pair.Substring(equals + 1).Trim();
        }
        return null;
    }

    internal static void SetPackFor(string aircraft, string pack)
    {
        var kept = AircraftPacks.Value.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0
            && !p.StartsWith(aircraft + "=", StringComparison.OrdinalIgnoreCase)).ToList();
        if (pack != null) kept.Add($"{aircraft}={pack}");
        AircraftPacks.Value = string.Join(", ", kept);
    }

    private string WantedPack()
    {
        if (Packs.Count == 0 || !Active) return null;
        string own = _aircraft != null && _aircraft.definition != null ? PackFor(_aircraft.definition.name) : null;
        if (string.Equals(own, Off, StringComparison.OrdinalIgnoreCase)) return null;
        if (own != null && Packs.ContainsKey(own)) return own;
        if (RandomPack.Value && _random != null && Packs.ContainsKey(_random)) return _random;
        return Packs.ContainsKey(Pack.Value) ? Pack.Value : Packs.Keys.First();
    }

    // ---- state ----

    private static readonly System.Random Dice = new();
    private AudioSource _source;
    private Aircraft _aircraft;
    private Action _unsubscribe;
    private MissileWarning _warning;
    private bool _inMission, _landedAtBase;
    private float _nextCheck, _ejectedAt = -100f;
    private string _random;

    private string _loaded;          // the pack in memory, or being read
    private bool _ready;
    private Coroutine _loading;
    private readonly List<(UnityWebRequest Request, string File, HashSet<VoiceEvent> Events, float Since)> _reading = new();
    private const float SlowestRead = 5f;   // seconds for one file; normally a few hundredths
    private readonly Dictionary<VoiceEvent, List<AudioClip>> _clips = new();
    private readonly Dictionary<VoiceEvent, int> _next = new();
    private readonly Dictionary<AudioClip, VoiceLine> _lines = new();
    private Dictionary<VoiceEvent, int> _priorities = VoiceEvents.DefaultPriorities();

    private float _busyUntil, _greetUntil;
    private int _currentPriority;
    private readonly Dictionary<VoiceEvent, float> _quietUntil = new();
    private readonly Dictionary<VoiceEvent, (int Fails, float NextRoll, bool Done)> _occasional = new();

    private void Awake()
    {
        _instance = this;
        RefreshPacks();
    }

    private void OnDestroy()
    {
        _inMission = false;   // no last words while the game closes
        Follow(null);
        Unload();
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        bool mission = GameManager.gameState is GameState.SinglePlayer or GameState.Multiplayer;
        if (mission != _inMission)
        {
            _inMission = mission;
            if (mission)
            {
                RefreshPacks();
                PickRandom();
            }
            else
            {
                Follow(null);
                if (_source != null) _source.Stop();
                _busyUntil = _greetUntil = 0f;
                // Not needed in the menu, and the next mission may use another pack.
                Unload();
            }
        }
        if (!mission) return;

        GameManager.GetLocalAircraft(out Aircraft aircraft);
        if (aircraft == null || aircraft.disabled) aircraft = null;
        if (!ReferenceEquals(aircraft, _aircraft)) Follow(aircraft);

        // Between aircraft the last words still have to be said: no change of pack.
        string wanted = _aircraft == null && _loaded != null && Active ? _loaded : WantedPack();
        if (wanted != _loaded) Load(wanted);
        if (_ready && _greetUntil > 0f)
        {
            if (Time.time < _greetUntil) Say(VoiceEvent.Spawn);
            _greetUntil = 0f;
        }
        if (_aircraft == null || Time.time < _nextCheck) return;
        _nextCheck = Time.time + 0.5f;
        _landedAtBase = _aircraft.IsLanded() && _aircraft.NetworkHQ != null
            && _aircraft.NetworkHQ.AnyNearAirbase(_aircraft.transform.position, out _);
        if (_warning == null) WatchMissiles();
    }

    private void PickRandom() => _random = RandomPack.Value && Packs.Count > 0 ? Packs.Keys.ElementAt(Dice.Next(Packs.Count)) : null;

    // ---- the sounds ----

    private void Load(string pack)
    {
        Unload();
        _loaded = pack;
        if (pack != null) _loading = StartCoroutine(LoadPack(pack, Packs[pack]));
    }

    private void Unload()
    {
        if (_loading != null) StopCoroutine(_loading);
        _loading = null;
        foreach (var (request, _, _, _) in _reading) { request.Abort(); request.Dispose(); }
        _reading.Clear();
        if (_source != null) { _source.Stop(); _source.clip = null; }
        foreach (AudioClip clip in _clips.Values.SelectMany(c => c).Distinct()) if (clip != null) Destroy(clip);
        _clips.Clear();
        _next.Clear();
        _lines.Clear();
        _loaded = null;
        _ready = false;
    }

    private IEnumerator LoadPack(string pack, string folder)
    {
        Dictionary<string, VoiceLine> dialogue;
        try
        {
            _priorities = VoicePacks.Priorities(folder);
            dialogue = VoicePacks.Dialogue(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Plugin.Logger.LogWarning($"Copilot voices: could not read the pack {pack}: {e.Message}");
            yield break;
        }
        float started = Time.realtimeSinceStartup;
        int count = 0;
        // Several at a time: each file takes a few frames however small it is, and a pack can have hundreds.
        var waiting = new Queue<(string File, HashSet<VoiceEvent> Events)>();
        foreach (string file in VoicePacks.Sounds(folder))
        {
            HashSet<VoiceEvent> events = VoiceEvents.OfFile(Path.GetFileNameWithoutExtension(file));
            if (events.Count > 0) waiting.Enqueue((file, events));
        }
        while (waiting.Count > 0 || _reading.Count > 0)
        {
            while (waiting.Count > 0 && _reading.Count < 12)
            {
                var (file, events) = waiting.Dequeue();
                string type = Path.GetExtension(file).ToLowerInvariant();
                UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(file),
                    type == ".wav" ? AudioType.WAV : type == ".ogg" ? AudioType.OGGVORBIS : AudioType.MPEG);
                // Packed formats stay packed in memory: a few megabytes instead of a hundred.
                ((DownloadHandlerAudioClip)request.downloadHandler).compressed = type != ".wav";
                request.SendWebRequest();
                _reading.Add((request, file, events, Time.realtimeSinceStartup));
            }
            yield return null;
            for (int i = _reading.Count - 1; i >= 0; i--)
            {
                var (request, file, events, since) = _reading[i];
                if (!request.isDone)
                {
                    // One file that never arrives must not keep the whole pack silent.
                    if (Time.realtimeSinceStartup - since < SlowestRead) continue;
                    request.Abort();
                }
                _reading.RemoveAt(i);
                if (Take(request, file, events, dialogue)) count++;
                else Plugin.Logger.LogWarning($"Copilot voices: could not read {Path.GetFileName(file)} of the pack {pack}.");
            }
        }
        foreach (List<AudioClip> clips in _clips.Values)
            for (int i = clips.Count - 1; i > 0; i--)
            {
                int other = Dice.Next(i + 1);
                (clips[i], clips[other]) = (clips[other], clips[i]);
            }
        _ready = true;
        _loading = null;
        Plugin.Logger.LogInfo($"Copilot voices: {pack} is ready ({count} lines, {_lines.Count} with subtitles, {Time.realtimeSinceStartup - started:0.0} s).");
    }

    private bool Take(UnityWebRequest request, string file, HashSet<VoiceEvent> events, Dictionary<string, VoiceLine> dialogue)
    {
        AudioClip clip = null;
        using (request)
        {
            try { if (request.result == UnityWebRequest.Result.Success) clip = DownloadHandlerAudioClip.GetContent(request); }
            catch (Exception e) { Plugin.Logger.LogDebug($"Copilot voices: {Path.GetFileName(file)}: {e.Message}"); }
        }
        if (clip == null || clip.length <= 0f) return false;
        clip.name = Path.GetFileName(file);
        if (dialogue.TryGetValue(clip.name, out VoiceLine line)) _lines[clip] = line;
        foreach (VoiceEvent e in events)
        {
            if (!_clips.TryGetValue(e, out List<AudioClip> clips)) _clips[e] = clips = new List<AudioClip>();
            clips.Add(clip);
        }
        return true;
    }

    // Every line of an event once before any is heard again.
    private AudioClip NextClip(VoiceEvent e)
    {
        if (!_clips.TryGetValue(e, out List<AudioClip> clips)) return null;
        _next.TryGetValue(e, out int index);
        _next[e] = (index + 1) % clips.Count;
        return clips[index % clips.Count];
    }

    private void Play(AudioClip clip)
    {
        if (_source == null)
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            if (SoundManager.i != null) _source.outputAudioMixerGroup = SoundManager.i.InterfaceMixer;
        }
        _source.Stop();
        _source.volume = Mathf.Clamp01(Volume.Value / 100f);
        _source.clip = clip;
        _source.Play();
        if (Subtitles.Value && _lines.TryGetValue(clip, out VoiceLine line)) ArcadeHud.QueueVoice(line.Speaker, line.Text, line.Seconds);
    }

    // ---- when to speak ----

    internal static void Trigger(VoiceEvent e, float quiet = 0.5f)
    {
        if (_instance == null) return;
        try { _instance.Say(e, quiet); }
        catch (Exception error) { Plugin.Logger.LogWarning($"Copilot voices: {e}: {error.Message}"); }
    }

    /// <summary>Something that lasts (low fuel, flying low): said once per sortie, at a moment left to chance.</summary>
    internal static void TriggerOccasional(VoiceEvent e)
    {
        CopilotVoices voices = _instance;
        if (voices == null || !voices._ready) return;
        voices._occasional.TryGetValue(e, out var state);
        if (state.Done || Time.time < state.NextRoll) return;
        if (Dice.Next(100) < Mathf.Min(5 + state.Fails * 5, 50)) state.Done = voices.Say(e);
        else
        {
            state.Fails++;
            state.NextRoll = Time.time + 5f;
        }
        voices._occasional[e] = state;
    }

    private int Priority(VoiceEvent e) => _priorities.TryGetValue(e, out int priority) ? priority : 0;

    private bool Say(VoiceEvent asked, float quiet = 0.5f)
    {
        if (!_ready || !_inMission || !Active || _aircraft is null) return false;
        if (!SingleSeat.Value && _crew < 2) return false;
        float now = Time.time;
        bool free = now >= _busyUntil;
        if (free) _currentPriority = 0;

        VoiceEvent e = asked;
        // One in a hundred of the less important lines is something else entirely.
        if (_clips.ContainsKey(VoiceEvent.RareClip) && Dice.Next(100) == 0 && Priority(asked) <= Priority(VoiceEvent.RareClip))
            e = VoiceEvent.RareClip;
        int priority = Priority(e);
        if (!free && priority <= _currentPriority) return false;
        if (Quiet(asked) || Quiet(e)) return false;
        if (free && Dice.Next(100) >= Chance.Value + priority) return false;

        // Its own lines three times as often as the general ones that can stand in for them.
        var choices = new List<VoiceEvent>();
        if (_clips.ContainsKey(e)) choices.AddRange(new[] { e, e, e });
        choices.AddRange(VoiceEvents.StandIns(e).Where(_clips.ContainsKey));
        if (choices.Count == 0) return true;   // nothing to say about it, now or later
        VoiceEvent chosen = choices[Dice.Next(choices.Count)];
        if (Quiet(chosen)) return false;
        AudioClip clip = NextClip(chosen);
        if (clip == null) return false;

        _quietUntil[asked] = _quietUntil[e] = _quietUntil[chosen] = now + quiet;
        _busyUntil = now + Mathf.Max(Pause.Value, clip.length);
        _currentPriority = Mathf.Max(priority, Priority(chosen));
        Play(clip);
        Plugin.Logger.LogDebug($"Copilot voices: {asked} → {clip.name}");
        return true;

        bool Quiet(VoiceEvent which) => _quietUntil.TryGetValue(which, out float until) && now < until;
    }

    // ---- the aircraft ----

    private int _crew;

    private void Follow(Aircraft next)
    {
        if (_unsubscribe != null)
        {
            try { _unsubscribe(); }
            catch (Exception e) { Plugin.Logger.LogDebug($"Copilot voices: {e.Message}"); }
            _unsubscribe = null;
            if (_inMission)
            {
                if (_landedAtBase) Say(VoiceEvent.Disembark);
                // Gone without being shot down: the player left the mission.
                else if (_aircraft.disabled && Time.time - _ejectedAt > 15f) Say(VoiceEvent.Death);
            }
        }
        _aircraft = next;
        _warning = null;
        _landedAtBase = false;
        _occasional.Clear();
        _quietUntil.Clear();
        if (next == null) return;

        _crew = next.pilots != null ? next.pilots.Length : 0;
        if (RandomPack.Value) PickRandom();
        _greetUntil = Time.time + 20f;   // said as soon as the pack is read
        try { _unsubscribe = Subscribe(next); }
        catch (Exception e)
        {
            _unsubscribe = null;
            Plugin.Logger.LogWarning($"Copilot voices: could not follow {next.name}: {e}");
        }
    }

    private Action Subscribe(Aircraft aircraft)
    {
        var undo = new List<Action>();
        void Damaged(UnitPart.OnApplyDamage e)
        {
            if (e.impactDamage + e.pierceDamage + e.fireDamage + e.blastDamage > MinDamage.Value) Trigger(VoiceEvent.takeDamage);
        }
        void Detached(UnitPart _) => Trigger(VoiceEvent.partDetach);
        void EngineDamaged() => Trigger(VoiceEvent.engineDamage);
        void EngineLost() => Trigger(VoiceEvent.engineLost);
        void Radar(Aircraft.OnRadarWarning e)
        {
            if (!aircraft.KnownRadarWarning(e.emitter)) Trigger(VoiceEvent.radarPingNew, 15f);
            if (e.isTarget) Trigger(VoiceEvent.radarPingLocked, 15f);
        }
        void Jammed(Unit.JamEventArgs _) => Trigger(VoiceEvent.beingJammed);
        void Ejected() { Trigger(VoiceEvent.Eject); _ejectedAt = Time.time; }
        void Touched() => Trigger(VoiceEvent.Touchdown);
        void Success(float _) { _occasional.Clear(); Trigger(VoiceEvent.onSortieSuccess); }
        void Rearmed() => Trigger(VoiceEvent.Rearm);
        void Gear(Aircraft.OnSetGear e)
        {
            if (e.gearState == LandingGear.GearState.LockedRetracted) Trigger(VoiceEvent.GearUp);
            else if (e.gearState == LandingGear.GearState.LockedExtended) Trigger(VoiceEvent.GearDown);
        }
        void Assist(Aircraft.OnFlightAssistToggle e)
        {
            // Helicopters report it the other way round.
            bool on = e.enabled != (aircraft.GetComponent("Helicopter") != null);
            Trigger(on ? VoiceEvent.FlightAssistOn : VoiceEvent.FlightAssistOff);
        }

        foreach (UnitPart part in aircraft.GetAllParts())
        {
            if (part == null) continue;
            part.onApplyDamage += Damaged;
            part.OnDetach += Detached;
            undo.Add(() => { part.onApplyDamage -= Damaged; part.OnDetach -= Detached; });
            if (!part.TryGetComponent(out IEngine engine)) continue;
            engine.OnEngineDamage += EngineDamaged;
            engine.OnEngineDisable += EngineLost;
            undo.Add(() => { engine.OnEngineDamage -= EngineDamaged; engine.OnEngineDisable -= EngineLost; });
        }
        ControlsFilter controls = aircraft.GetControlsFilter();
        if (controls != null)
        {
            void Hover() => Trigger(controls.IsAutoHoverEnabled() ? VoiceEvent.AutohoverOn : VoiceEvent.AutohoverOff);
            controls.OnSetAutoHover += Hover;
            undo.Add(() => controls.OnSetAutoHover -= Hover);
        }
        aircraft.onRadarWarning += Radar;
        aircraft.onJam += Jammed;
        aircraft.onEject += Ejected;
        aircraft.OnTouchdown += Touched;
        aircraft.onSortieSuccessful += Success;
        aircraft.onSetGear += Gear;
        aircraft.onSetFlightAssist += Assist;
        aircraft.OnRearmUnit += Rearmed;
        undo.Add(() =>
        {
            aircraft.onRadarWarning -= Radar;
            aircraft.onJam -= Jammed;
            aircraft.onEject -= Ejected;
            aircraft.OnTouchdown -= Touched;
            aircraft.onSortieSuccessful -= Success;
            aircraft.onSetGear -= Gear;
            aircraft.onSetFlightAssist -= Assist;
            aircraft.OnRearmUnit -= Rearmed;
            if (_warning != null)
            {
                _warning.onMissileWarning -= MissileWarned;
                _warning.offMissileWarning -= MissileGone;
            }
        });
        return () => { foreach (Action step in undo) step(); };
    }

    // The warning system can appear a moment after the aircraft.
    private void WatchMissiles()
    {
        _warning = _aircraft.GetMissileWarningSystem();
        if (_warning == null || _unsubscribe == null) return;
        _warning.onMissileWarning += MissileWarned;
        _warning.offMissileWarning += MissileGone;
    }

    private static void MissileWarned(MissileWarning.OnMissileWarning e) => Trigger(
        !(e.missile is Missile m && m != null) ? VoiceEvent.RwrOn
        : m.TryGetComponent<SARHSeeker>(out _) ? VoiceEvent.RwrOnFox1
        : m.TryGetComponent<IRSeeker>(out _) ? VoiceEvent.RwrOnFox2
        : m.TryGetComponent<ARHSeeker>(out _) ? VoiceEvent.RwrOnFox3 : VoiceEvent.RwrOn);

    private static void MissileGone(MissileWarning.OffMissileWarning e) => Trigger(
        !(e.missile is Missile m && m != null) ? VoiceEvent.RwrOff
        : m.TryGetComponent<SARHSeeker>(out _) ? VoiceEvent.RwrOffFox1
        : m.TryGetComponent<IRSeeker>(out _) ? VoiceEvent.RwrOffFox2
        : m.TryGetComponent<ARHSeeker>(out _) ? VoiceEvent.RwrOffFox3 : VoiceEvent.RwrOff);

    public static object AgenticState() => _instance == null ? null : new
    {
        installed = YappinatorCompat.Installed.ToString(), active = Active, pack = _instance._loaded, ready = _instance._ready,
        events = _instance._clips.Count, crew = _instance._crew, playing = _instance._source != null && _instance._source.isPlaying,
        clip = _instance._source != null && _instance._source.clip != null ? _instance._source.clip.name : null,
        packs = Packs.Count,
    };
}

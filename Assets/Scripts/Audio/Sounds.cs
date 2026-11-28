using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's sound router: Play(id) plays a cue of the bank (RunConfig's
/// SoundBankSO; a cue without a clip plays nothing) through its mixer group,
/// rotating its variants and nudging each play's pitch (SoundBankSO.pitchJitter,
/// ±4 %), and the PA chime ducks the hall's ambience under it; SetBeds sets
/// how loud each ambience bed plays (HallAmbience: FeelDirector in the office;
/// none elsewhere), fading the loops in and out. Every cue asked for is
/// announced (Fired), clip or not, so a probe can log a day's cues. One
/// persistent player (SoundPlayer) made on first use; play mode only.
/// </summary>
public static class Sounds
{
    private static SoundBankSO _bank;
    private static bool _looked;
    private static SoundPlayer _player;

    /// <summary>Raised for every cue asked for: its id and whether a clip played (the cue probe logs them).</summary>
    public static event Action<string, bool> Fired;

    /// <summary>Raised for every voice event of the one-shots: kind ("start", "end", "fade" a voice that makes room, "gap" a start refused, "drop" no free voice), cue id, the clip's seconds, the voice's number and the seconds played (the cue log of the QA rig).</summary>
    public static event Action<string, string, float, int, float> Voiced;

    internal static void RaiseVoiced(string kind, string cue, float seconds, int voice, float played) => Voiced?.Invoke(kind, cue, seconds, voice, played);

    /// <summary>The bank (RunConfig.soundBank), or null.</summary>
    public static SoundBankSO Bank
    {
        get
        {
            if (_looked)
                return _bank;
            _looked = true;
            var config = Resources.Load<RunConfigSO>(RunManager.ConfigResourcePath);
            _bank = config != null ? config.soundBank : null;
            if (_bank == null)
                Debug.LogWarning("[Sounds] RunConfig has no SoundBankSO, so the game is silent. Run Tools > Audio > Import Sound List (it creates and assigns SoundBank_Default).");
            return _bank;
        }
    }

    /// <summary>Plays one-shot <paramref name="id"/> (outside play mode, or without a clip, nothing); true when a clip played (a caller with its own stand-in plays that instead).</summary>
    public static bool Play(string id)
    {
        if (!Application.isPlaying)
            return false;
        SoundBankSO bank = Bank;
        SoundBankSO.Cue cue = bank != null ? bank.Find(id) : null;
        bool clip = cue != null && cue.clips != null && cue.clips.Length > 0 && !cue.loop;
        Fired?.Invoke(id, clip);
        if (!clip)
            return false;
        Player.PlayOnce(bank, cue);
        return true;
    }

    /// <summary>The bank's first clip of cue <paramref name="id"/>, for a source that plays it itself (the UV torch's looping hum); false without one.</summary>
    public static bool TryClip(string id, out AudioClip clip)
    {
        SoundBankSO.Cue cue = Bank != null ? Bank.Find(id) : null;
        clip = cue != null && cue.clips != null && cue.clips.Length > 0 ? cue.clips[0] : null;
        return clip != null;
    }

    /// <summary>Sets the hall's ambience beds to <paramref name="mix"/> (they fade there); null fades every bed out (the office closed).</summary>
    public static void SetBeds(AmbienceMix? mix)
    {
        if (!Application.isPlaying || (mix == null && _player == null))
            return;
        SoundBankSO bank = Bank;
        if (bank != null)
            Player.SetBeds(bank, mix);
    }

    private static SoundPlayer Player
    {
        get
        {
            if (_player != null)
                return _player;
            var host = new GameObject("Sounds") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(host);
            _player = host.AddComponent<SoundPlayer>();
            return _player;
        }
    }

    /// <summary>Forgets the bank and the player when play starts (the editor without a domain reload keeps statics).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _bank = null;
        _looked = false;
        _player = null;
    }
}

/// <summary>
/// The persistent sound player behind Sounds: a pool of 2D sources per mixer
/// group for one-shots, one looping source per ambience bed, the beds' fades
/// and the PA chime's duck. A one-shot plays on a voice of its own, so a new
/// cue never cuts another cue's tail and a pitch nudge never bends a sound
/// still playing; SfxVoices holds the rules (a cue's minimum gap, the cap of
/// sounding voices, the fade of the oldest). Its own random stream for the
/// pitch nudges (never UnityEngine.Random, so the gameplay's draws stay as they are).
/// </summary>
public sealed class SoundPlayer : MonoBehaviour
{
    /// <summary>Voices a bus keeps beyond the cap, for the ones that fade out.</summary>
    private const int Spare = 3;

    private sealed class Bus
    {
        public AudioSource[] Sources;
        public SfxVoices Book;
        public string[] Cue;
        public float[] Start, Length, Volume, FadeEnd;
    }

    private readonly Bus[] _buses = new Bus[4];
    private readonly Dictionary<string, int> _nextVariant = new Dictionary<string, int>();
    private readonly Dictionary<string, AudioSource> _beds = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, float> _bedTarget = new Dictionary<string, float>();
    private readonly System.Random _pitch = new System.Random(4021);
    private SoundBankSO _bank;
    private float _duck = 1f, _duckUntil;

    /// <summary>Plays <paramref name="cue"/>'s next variant once on a voice of its own (not within the cue's minimum gap of its last start).</summary>
    public void PlayOnce(SoundBankSO bank, SoundBankSO.Cue cue)
    {
        _bank = bank;
        int busId = (int)cue.bus;
        Bus bus = _buses[busId] ??= MakeBus(bank, cue.bus);
        float now = Time.unscaledTime;
        _nextVariant.TryGetValue(cue.id, out int variant);
        AudioClip clip = cue.clips[variant % cue.clips.Length];
        if (clip == null)
            return;
        float gap = cue.minGap > 0f ? cue.minGap : bank.minGap;
        if (!bus.Book.Allow(cue.id, now, gap))
        {
            Sounds.RaiseVoiced("gap", cue.id, clip.length, -1, 0f);
            return;
        }
        _nextVariant[cue.id] = (variant + 1) % cue.clips.Length;
        float pitch = 1f + (float)(_pitch.NextDouble() * 2.0 - 1.0) * bank.pitchJitter;
        int voice = bus.Book.Take(now, bank.voiceCap, clip.length / pitch, bank.fadeSeconds, out int stolen);
        if (stolen >= 0)
        {
            bus.FadeEnd[stolen] = now + bank.fadeSeconds;
            Sounds.RaiseVoiced("fade", bus.Cue[stolen], bus.Length[stolen], stolen, now - bus.Start[stolen]);
        }
        if (voice < 0)
        {
            Sounds.RaiseVoiced("drop", cue.id, clip.length, -1, 0f);
            return;
        }
        AudioSource source = bus.Sources[voice];
        if (bus.Cue[voice] != null && bus.FadeEnd[voice] <= 0f)
            Sounds.RaiseVoiced("end", bus.Cue[voice], bus.Length[voice], voice, now - bus.Start[voice]);
        source.Stop();
        source.clip = clip;
        source.pitch = pitch;
        bus.Volume[voice] = cue.volume * (cue.placeholder ? bank.placeholderVolume : 1f);
        source.volume = bus.Volume[voice];
        bus.Cue[voice] = cue.id;
        bus.Start[voice] = now;
        bus.Length[voice] = clip.length / pitch;
        bus.FadeEnd[voice] = 0f;
        source.Play();
        Sounds.RaiseVoiced("start", cue.id, bus.Length[voice], voice, 0f);
        if (cue.id == SoundCues.PaChime)
            _duckUntil = now + clip.length + bank.duckHold;
    }

    /// <summary>Aims each hall bed at its level in <paramref name="mix"/> (null: silence); a bed with a clip starts looping, unheard, the first time.</summary>
    public void SetBeds(SoundBankSO bank, AmbienceMix? mix)
    {
        _bank = bank;
        foreach (string id in SoundCues.HallBeds)
        {
            float level = mix?.Of(id) ?? 0f;
            _bedTarget[id] = level;
            if (level <= 0f || _beds.ContainsKey(id))
                continue;
            SoundBankSO.Cue cue = bank.Find(id);
            if (cue == null || cue.clips == null || cue.clips.Length == 0 || cue.clips[0] == null)
                continue;
            AudioSource bed = gameObject.AddComponent<AudioSource>();
            bed.clip = cue.clips[0];
            bed.loop = true;
            bed.playOnAwake = false;
            bed.spatialBlend = 0f;
            bed.volume = 0f;
            bed.outputAudioMixerGroup = bank.Group(SoundBus.Ambience);
            bed.Play();
            _beds.Add(id, bed);
        }
    }

    /// <summary>Fades the beds toward their levels, under the PA chime's duck.</summary>
    private void Update()
    {
        if (_bank == null)
            return;
        UpdateVoices();
        if (_beds.Count == 0)
            return;
        float dt = Time.unscaledDeltaTime;
        float duckTarget = Time.unscaledTime < _duckUntil ? _bank.duckLevel : 1f;
        _duck = Mathf.MoveTowards(_duck, duckTarget, dt / Mathf.Max(0.01f, _bank.duckFade));
        float step = dt / Mathf.Max(0.01f, _bank.bedFade);
        foreach (KeyValuePair<string, AudioSource> pair in _beds)
        {
            _bedTarget.TryGetValue(pair.Key, out float target);
            SoundBankSO.Cue cue = _bank.Find(pair.Key);
            float aim = target * _duck * (cue != null ? cue.volume : 1f);
            pair.Value.volume = Mathf.MoveTowards(pair.Value.volume, aim, step);
        }
    }

    /// <summary>Fades a voice that makes room, stops a voice whose sound ended and logs it (kind "end", with the seconds it played).</summary>
    private void UpdateVoices()
    {
        float now = Time.unscaledTime;
        foreach (Bus bus in _buses)
        {
            if (bus == null)
                continue;
            for (int i = 0; i < bus.Sources.Length; i++)
            {
                if (bus.Cue[i] == null)
                    continue;
                AudioSource source = bus.Sources[i];
                if (bus.FadeEnd[i] > 0f)
                {
                    float left = (bus.FadeEnd[i] - now) / Mathf.Max(0.005f, _bank.fadeSeconds);
                    source.volume = bus.Volume[i] * Mathf.Clamp01(left);
                    if (left > 0f)
                        continue;
                    source.Stop();
                    bus.Cue[i] = null;
                }
                else if (!source.isPlaying || now - bus.Start[i] > bus.Length[i] + 0.1f)
                {
                    Sounds.RaiseVoiced("end", bus.Cue[i], bus.Length[i], i, now - bus.Start[i]);
                    bus.Cue[i] = null;
                }
            }
        }
    }

    /// <summary>The one-shot voices of a bus: the cap plus the spare ones that fade.</summary>
    private Bus MakeBus(SoundBankSO bank, SoundBus id)
    {
        int n = bank.voiceCap + Spare;
        var bus = new Bus { Sources = new AudioSource[n], Book = new SfxVoices(n), Cue = new string[n], Start = new float[n], Length = new float[n], Volume = new float[n], FadeEnd = new float[n] };
        for (int i = 0; i < n; i++)
        {
            bus.Sources[i] = gameObject.AddComponent<AudioSource>();
            bus.Sources[i].playOnAwake = false;
            bus.Sources[i].spatialBlend = 0f;
            bus.Sources[i].outputAudioMixerGroup = bank.Group(id);
        }
        return bus;
    }
}

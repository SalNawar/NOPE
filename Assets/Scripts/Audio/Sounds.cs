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

    /// <summary>Raised for every voice event of the one-shots: kind ("start", "end", "gap" a start refused, "drop" no free voice), cue id, the clip's seconds, the voice's number and the seconds played (the cue log of the QA rig).</summary>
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
/// The persistent sound player behind Sounds: one pool of 2D sources for the
/// one-shots (each plays on a voice of its own, on the mixer group of its
/// bus), one looping source per ambience bed, the beds' fades and the PA
/// chime's duck. A new cue never cuts a sound still playing and a pitch
/// nudge never bends one; SfxVoices holds the rules (a cue's minimum gap, the
/// cap of sounding voices: the new cue is dropped when it is reached). Its
/// own random stream for the pitch nudges (never UnityEngine.Random, so the
/// gameplay's draws stay as they are).
/// </summary>
public sealed class SoundPlayer : MonoBehaviour
{
    /// <summary>Voices beyond the cap, for the tails of sounds that no longer count.</summary>
    private const int Spare = 3;

    private AudioSource[] _sources;
    private SfxVoices _book;
    private string[] _cue;
    private float[] _start, _length;
    private readonly Dictionary<string, int> _nextVariant = new Dictionary<string, int>();
    private readonly Dictionary<string, AudioSource> _beds = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, float> _bedTarget = new Dictionary<string, float>();
    private readonly System.Random _pitch = new System.Random(4021);
    private SoundBankSO _bank;
    private float _duck = 1f, _duckUntil;

    /// <summary>Plays <paramref name="cue"/>'s next variant once on a voice of its own: not within the cue's minimum gap of its last start, and not with the cap of voices already sounding.</summary>
    public void PlayOnce(SoundBankSO bank, SoundBankSO.Cue cue)
    {
        _bank = bank;
        if (_sources == null)
            MakeVoices(bank.voiceCap + Spare);
        float now = Time.unscaledTime;
        _nextVariant.TryGetValue(cue.id, out int variant);
        AudioClip clip = cue.clips[variant % cue.clips.Length];
        if (clip == null)
            return;
        if (!_book.Allow(cue.id, now, cue.minGap > 0f ? cue.minGap : bank.minGap))
        {
            Sounds.RaiseVoiced("gap", cue.id, clip.length, -1, 0f);
            return;
        }
        float pitch = 1f + (float)(_pitch.NextDouble() * 2.0 - 1.0) * bank.pitchJitter;
        int voice = _book.Take(now, bank.voiceCap, clip.length / pitch);
        if (voice < 0)
        {
            Sounds.RaiseVoiced("drop", cue.id, clip.length, -1, 0f);
            return;
        }
        _nextVariant[cue.id] = (variant + 1) % cue.clips.Length;
        if (_cue[voice] != null)
            Sounds.RaiseVoiced("end", _cue[voice], _length[voice], voice, now - _start[voice]);
        AudioSource source = _sources[voice];
        source.outputAudioMixerGroup = bank.Group(cue.bus);
        source.clip = clip;
        source.pitch = pitch;
        source.volume = cue.volume * (cue.placeholder ? bank.placeholderVolume : 1f);
        source.Play();
        _cue[voice] = cue.id;
        _start[voice] = now;
        _length[voice] = clip.length / pitch;
        Sounds.RaiseVoiced("start", cue.id, _length[voice], voice, 0f);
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

    /// <summary>Logs the end of each one-shot (kind "end", with the seconds it played).</summary>
    private void UpdateVoices()
    {
        if (_sources == null || AudioListener.pause) // a paused listener (window focus lost) reports every source as not playing
            return;
        float now = Time.unscaledTime;
        for (int i = 0; i < _sources.Length; i++)
        {
            if (_cue[i] == null || _sources[i].isPlaying && now - _start[i] <= _length[i] + 0.1f)
                continue;
            Sounds.RaiseVoiced("end", _cue[i], _length[i], i, now - _start[i]);
            _cue[i] = null;
        }
    }

    /// <summary>The pool of one-shot voices: <paramref name="n"/> sources (the cap plus the spare ones).</summary>
    private void MakeVoices(int n)
    {
        _sources = new AudioSource[n];
        _book = new SfxVoices(n);
        _cue = new string[n];
        _start = new float[n];
        _length = new float[n];
        for (int i = 0; i < n; i++)
        {
            _sources[i] = gameObject.AddComponent<AudioSource>();
            _sources[i].playOnAwake = false;
            _sources[i].spatialBlend = 0f;
        }
    }
}

using System.Collections.Generic;

/// <summary>
/// The play rules of the one-shot sounds, with no engine in them (SoundPlayer
/// applies them): a cue is not played again within its minimum gap; a new
/// cue takes a free voice and never a voice that still sounds; with the cap
/// of sounding voices reached, the new cue is dropped, so no sound is ever
/// cut and no more than the cap sound at once. A clip counts as sounding
/// until <see cref="SoundingShare"/> of its length: the rest is its fade
/// tail, which a new cue may overlap (it plays on a voice of its own).
/// </summary>
public sealed class SfxVoices
{
    /// <summary>The share of a clip that counts as sounding (the same 90 % that the cue log calls cut).</summary>
    public const float SoundingShare = 0.9f;

    private readonly float[] _end;
    private readonly float[] _soundingEnd;
    private readonly Dictionary<string, float> _last = new Dictionary<string, float>();

    /// <summary>A book of <paramref name="voices"/> voices (the cap plus room for the tails).</summary>
    public SfxVoices(int voices)
    {
        _end = new float[voices];
        _soundingEnd = new float[voices];
        for (int i = 0; i < voices; i++)
            _end[i] = _soundingEnd[i] = float.NegativeInfinity;
    }

    /// <summary>True when <paramref name="cue"/> may start at <paramref name="now"/>: it did not start within <paramref name="gap"/> seconds. A true answer records the start.</summary>
    public bool Allow(string cue, float now, float gap)
    {
        if (_last.TryGetValue(cue, out float last) && now - last < gap)
            return false;
        _last[cue] = now;
        return true;
    }

    /// <summary>
    /// Gives a voice to a sound of <paramref name="seconds"/> starting at <paramref name="now"/>: a voice that is not playing; -1 when
    /// <paramref name="cap"/> voices already sound or every voice plays (the sound is dropped, nothing is cut).
    /// </summary>
    public int Take(float now, int cap, float seconds)
    {
        int sounding = 0;
        for (int i = 0; i < _end.Length; i++)
            if (_soundingEnd[i] > now)
                sounding++;
        if (sounding >= cap)
            return -1;
        for (int i = 0; i < _end.Length; i++)
        {
            if (_end[i] > now)
                continue;
            _end[i] = now + seconds;
            _soundingEnd[i] = now + seconds * SoundingShare;
            return i;
        }
        return -1;
    }
}

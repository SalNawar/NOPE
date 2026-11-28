using System.Collections.Generic;

/// <summary>
/// The play rules of the one-shot sounds, with no engine in them (SoundPlayer
/// applies them): a cue is not played again within its minimum gap; a new
/// cue takes a free voice and never a voice that still sounds. With the cap
/// of sounding voices reached, a quieter voice (lower rank) that is past
/// <see cref="FadeAfter"/> of its clip ends with a short fade to make room;
/// else the new cue is dropped, unless it is the player's own hand
/// (rank <see cref="NeverDrop"/>), which always plays. A clip counts as
/// sounding until <see cref="SoundingShare"/> of its length: the rest is its
/// tail, which a new cue may overlap (it plays on a voice of its own).
/// </summary>
public sealed class SfxVoices
{
    /// <summary>The share of a clip that counts as sounding (the cue log reads the same 90 %).</summary>
    public const float SoundingShare = 0.9f;

    /// <summary>The margin in seconds (1 ms) inside which a voice at its 90 % mark counts as ended: the cue log and this book both apply it, so their counts agree.</summary>
    public const float Margin = 0.001f;

    /// <summary>The share of its clip a quieter voice must have played before a new cue may fade it out.</summary>
    public const float FadeAfter = 0.6f;

    /// <summary>The seconds of the fade that ends a voice to make room.</summary>
    public const float FadeSeconds = 0.03f;

    /// <summary>The rank of a cue the player caused by his own hand (a paper, the passport, a stamp, call next, the PA chime): never dropped.</summary>
    public const int NeverDrop = 1;

    private readonly float[] _end, _soundingEnd, _start, _length;
    private readonly int[] _rank;
    private readonly Dictionary<string, float> _last = new Dictionary<string, float>();

    /// <summary>A book of <paramref name="voices"/> voices (the cap plus room for the tails).</summary>
    public SfxVoices(int voices)
    {
        _end = new float[voices];
        _soundingEnd = new float[voices];
        _start = new float[voices];
        _length = new float[voices];
        _rank = new int[voices];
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
    /// Gives a voice to a sound of <paramref name="seconds"/> and <paramref name="rank"/> starting at <paramref name="now"/>:
    /// a voice that is not playing; -1 when the sound is dropped (<paramref name="cap"/> voices sound and no quieter one
    /// may fade, or every voice plays). <paramref name="fade"/> is the voice to fade out over <see cref="FadeSeconds"/> to
    /// make room (-1: none); it stays taken until the fade ends, so the new sound plays on another voice.
    /// </summary>
    public int Take(float now, int cap, float seconds, int rank, out int fade)
    {
        fade = -1;
        int sounding = 0;
        for (int i = 0; i < _end.Length; i++)
            if (_soundingEnd[i] - now > Margin)
                sounding++;
        if (sounding >= cap)
        {
            float far = -1f;
            for (int i = 0; i < _end.Length; i++)
            {
                float share = (now - _start[i]) / _length[i];
                if (_soundingEnd[i] - now > Margin && _rank[i] < rank && share >= FadeAfter && share > far)
                {
                    far = share;
                    fade = i;
                }
            }
            if (fade >= 0)
            {
                _soundingEnd[fade] = now;
                _end[fade] = System.Math.Min(_end[fade], now + FadeSeconds);
            }
            else if (rank < NeverDrop)
                return -1;
        }
        for (int i = 0; i < _end.Length; i++)
        {
            if (_end[i] > now)
                continue;
            _end[i] = now + seconds;
            _soundingEnd[i] = now + seconds * SoundingShare;
            _start[i] = now;
            _length[i] = seconds;
            _rank[i] = rank;
            return i;
        }
        return -1;
    }
}

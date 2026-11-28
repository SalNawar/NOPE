using System.Collections.Generic;

/// <summary>
/// The play rules of the one-shot sounds, with no engine in them (SoundPlayer
/// applies them): a cue is not played again within its minimum gap; a new cue
/// takes a free voice and never a voice that still sounds; when the cap of
/// sounding voices is reached the oldest one fades out (never a hard cut) and
/// its voice is free again when the fade ends.
/// </summary>
public sealed class SfxVoices
{
    private readonly float[] _start;
    private readonly float[] _end;
    private readonly bool[] _fading;
    private readonly Dictionary<string, float> _last = new Dictionary<string, float>();

    /// <summary>A book of <paramref name="voices"/> voices (the cap plus room for the voices that are fading).</summary>
    public SfxVoices(int voices)
    {
        _start = new float[voices];
        _end = new float[voices];
        _fading = new bool[voices];
        for (int i = 0; i < voices; i++)
            _end[i] = float.NegativeInfinity;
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
    /// Gives a voice to a sound of <paramref name="seconds"/> starting at <paramref name="now"/> (-1: all voices are busy, the sound is dropped). With <paramref name="cap"/> voices already sounding,
    /// the oldest one starts to fade (<paramref name="stolen"/> is its index, else -1) and ends <paramref name="fadeSeconds"/> later.
    /// </summary>
    public int Take(float now, int cap, float seconds, float fadeSeconds, out int stolen)
    {
        stolen = -1;
        int sounding = 0, oldest = -1;
        for (int i = 0; i < _start.Length; i++)
        {
            if (_end[i] <= now || _fading[i])
                continue;
            sounding++;
            if (oldest < 0 || _start[i] < _start[oldest])
                oldest = i;
        }
        if (sounding >= cap && oldest >= 0)
        {
            stolen = oldest;
            _fading[oldest] = true;
            _end[oldest] = now + fadeSeconds;
        }
        for (int i = 0; i < _start.Length; i++)
        {
            if (_end[i] > now)
                continue;
            _start[i] = now;
            _end[i] = now + seconds;
            _fading[i] = false;
            return i;
        }
        return -1;
    }
}

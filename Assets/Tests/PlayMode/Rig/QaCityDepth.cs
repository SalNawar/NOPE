#if UNITY_EDITOR || TIMEDESK_QA
using UnityEngine;

/// <summary>
/// city-02's QA switch (the scenario's "call" op): turns the city's depth effects (the far planes' blur, the light trails, the Justice Hall's
/// spotlights) off and on again, so one run times the city view with and without them. It only changes the loaded config in memory.
/// </summary>
public static class QaCityDepth
{
    private static float _blur, _trail, _spot;
    private static Vector2 _size;

    /// <summary>Saves the knobs and zeroes the effects.</summary>
    public static void Off()
    {
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        _blur = c.farBlur;
        _trail = c.trailAlpha;
        _spot = c.spotAlpha;
        _size = Vector2.zero;
        c.farBlur = 0f;
        c.trailAlpha = 0f;
        c.spotAlpha = 0f;
    }

    /// <summary>Saves the knobs and makes the spotlights huge and fully bright, to see where they stand (a diagnosis).</summary>
    public static void Beacon()
    {
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        _blur = c.farBlur;
        _trail = c.trailAlpha;
        _spot = c.spotAlpha;
        _size = c.spotSize;
        c.spotAlpha = 1f;
        c.spotSize = new Vector2(1500f, 400f);
    }

    /// <summary>Logs the city's smoothed CPU cost of a frame (look-city: the hall windows halve their rate while it is over budgetMs).</summary>
    public static void Cpu()
    {
        CityR17 city = Object.FindAnyObjectByType<CityR17>();
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        Debug.Log($"QA look-city: city cpu {(city != null ? city.CpuMs : -1f):0.00} ms, budget {c.budgetMs} ms, window fps knob {c.windowFps}");
    }

    /// <summary>Puts the knobs back as <see cref="Off"/> or <see cref="Beacon"/> saved them.</summary>
    public static void On()
    {
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        if (_trail <= 0f)
            return;
        c.farBlur = _blur;
        if (_size != Vector2.zero)
            c.spotSize = _size;
        c.trailAlpha = _trail;
        c.spotAlpha = _spot;
    }
}
#endif

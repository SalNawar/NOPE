using UnityEngine;

/// <summary>
/// city-02's QA switch (the scenario's "call" op): turns the city's depth effects (the far planes' blur, the light trails, the Justice Hall's
/// spotlights) off and on again, so one run times the city view with and without them. It only changes the loaded config in memory.
/// </summary>
public static class QaCityDepth
{
    private static float[] _blur;
    private static float _trail, _spot;

    /// <summary>Saves the knobs and zeroes the effects.</summary>
    public static void Off()
    {
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        _blur = (float[])c.planeBlur.Clone();
        _trail = c.trailAlpha;
        _spot = c.spotAlpha;
        c.planeBlur = new float[c.planeBlur.Length];
        c.trailAlpha = 0f;
        c.spotAlpha = 0f;
    }

    /// <summary>Puts the knobs back as <see cref="Off"/> saved them.</summary>
    public static void On()
    {
        CityR17ConfigSO c = Resources.Load<CityR17ConfigSO>(CityR17.ConfigResource);
        if (_blur == null)
            return;
        c.planeBlur = _blur;
        c.trailAlpha = _trail;
        c.spotAlpha = _spot;
    }
}

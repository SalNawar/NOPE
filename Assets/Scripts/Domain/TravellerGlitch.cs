/// <summary>
/// The traveller's time glitch and walk (Saleh 2026-11-07, "shadows and
/// glitches"; 2026-10-20, "we just need to fake it" for the portal): how long
/// the figure forms or breaks up, and the eased share of a walk. Pure; the
/// knobs are MotionKnobs.travellerGlitch*, the picture is TravellerGlitch.shader.
/// </summary>
public static class TravellerGlitch
{
    /// <summary>
    /// The seconds the glitch lasts: 0 when the strength knob is 0 (no effect at
    /// all), <paramref name="fade"/> under Reduced Motion (a plain fade), else
    /// <paramref name="glitch"/>.
    /// </summary>
    public static float Seconds(float strength, float glitch, float fade, bool still) =>
        strength <= 0f ? 0f : still ? fade : glitch;

    /// <summary>The share of an effect of <paramref name="seconds"/> that is past after <paramref name="elapsed"/> seconds: a smoothstep from 0 to 1 (1 at once for no length).</summary>
    public static float Ease(float elapsed, float seconds)
    {
        if (seconds <= 0f || elapsed >= seconds)
            return 1f;
        if (elapsed <= 0f)
            return 0f;
        float t = elapsed / seconds;
        return t * t * (3f - 2f * t);
    }

    /// <summary>How broken up the figure is (0 whole, 1 gone) after <paramref name="elapsed"/> seconds: forming runs 1 to 0, breaking up 0 to 1.</summary>
    public static float Amount(float elapsed, float seconds, bool forming)
    {
        float e = Ease(elapsed, seconds);
        return forming ? 1f - e : e;
    }

    /// <summary>The scale of a figure walking away, <paramref name="shrink"/> of its size at the end of the walk (<paramref name="e"/> is Ease, 0 to 1).</summary>
    public static float Scale(float e, float shrink) => 1f + (shrink - 1f) * e;
}

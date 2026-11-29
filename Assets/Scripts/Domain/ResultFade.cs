/// <summary>
/// How a compare result leaves by itself (Saleh 2026-10-06, twice: "remove the
/// inspect mode dash line after the result shows"): the solid line and the
/// strip's line stay for a hold, then fade out on an eased curve. Pure.
/// </summary>
public static class ResultFade
{
    /// <summary>The seconds a result stays before it fades (MotionTuningSO.resultHoldSeconds tunes it).</summary>
    public const float DefaultHold = 0.25f;

    /// <summary>The fade's length when no tuning asset is bound (the screen transitions' length).</summary>
    public const float DefaultFade = 0.25f;

    /// <summary>The opacity (1 shown, 0 gone) of a result <paramref name="age"/> seconds after it showed: 1 through <paramref name="hold"/>, then a smoothstep to 0 over <paramref name="fade"/> (no length: gone at once after the hold).</summary>
    public static float Alpha(float age, float hold, float fade)
    {
        if (age <= hold)
            return 1f;
        if (fade <= 0f || age >= hold + fade)
            return 0f;
        float t = (age - hold) / fade;
        return 1f - t * t * (3f - 2f * t);
    }
}

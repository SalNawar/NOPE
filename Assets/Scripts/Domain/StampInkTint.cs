using System;

/// <summary>The dater ink under the leading culture's accent (gameplay-progression-07): the accent's hue, kept off black, blended into the base ink by a share.</summary>
public static class StampInkTint
{
    /// <summary>How much of the accent's hue the ink takes (0 none, 1 all). The approved and denied inks stay apart at this share in every culture.</summary>
    public const float Share = 0.4f;

    /// <summary>The ink channel <paramref name="ink"/> (0 to 255) times the accent channel scaled so the accent's brightest channel is 1 (a dark accent keeps its hue, not its darkness), blended by <see cref="Share"/>; grey accents leave the ink as it is.</summary>
    public static float Channel(float ink, float accent, float accentMax)
    {
        float hue = accentMax > 0.0001f ? accent / accentMax : 1f;
        return ink * (1f - Share + Share * hue);
    }

    /// <summary>The ink colour (0 to 255 per channel) under the accent (0 to 1 per channel).</summary>
    public static (float r, float g, float b) Apply(float r, float g, float b, float ar, float ag, float ab)
    {
        float max = Math.Max(ar, Math.Max(ag, ab));
        return (Channel(r, ar, max), Channel(g, ag, max), Channel(b, ab, max));
    }
}

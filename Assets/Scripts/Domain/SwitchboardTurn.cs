using System;

/// <summary>The switchboard view's framing rules, pure: how much wall a screen's shape leaves beside the plate.</summary>
public static class SwitchboardTurn
{
    /// <summary>The wall the plate needs on each side of itself along one axis (canvas units of the plate's own space): the screen's length on that axis at the plate's fit scale, less the plate's length, halved; 0 when the plate fills that axis.</summary>
    /// <param name="canvas">The canvas length along the axis.</param>
    /// <param name="fit">The plate's scale (the smaller of the two axes' ratios).</param>
    /// <param name="plate">The plate's length along the axis.</param>
    public static float Bar(float canvas, float fit, float plate) =>
        fit > 0f ? Math.Max(0f, (canvas / fit - plate) / 2f) : 0f;
}

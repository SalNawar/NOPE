using System.Collections.Generic;

/// <summary>
/// How far a scroll's viewport edges move in so no text line is cut at them (the Lens memo's comma
/// lost its tail at the viewport edge). Heights are in one unit, y up. Pure and engine-free.
/// </summary>
public static class LineClip
{
    /// <summary>A line that crosses an edge by less than this is whole (rounding of the layout).</summary>
    public const float Tolerance = 0.5f;

    /// <summary>
    /// The inset of the top and the bottom edge: each is the distance to the far side of the line the edge cuts,
    /// or 0 when no line is cut there. <paramref name="lines"/> are (top, bottom) pairs.
    /// </summary>
    public static (float top, float bottom) Insets(IReadOnlyList<(float top, float bottom)> lines, float viewTop, float viewBottom)
    {
        float top = 0f;
        float bottom = 0f;
        foreach ((float lineTop, float lineBottom) in lines)
        {
            if (lineTop > viewTop + Tolerance && lineBottom < viewTop - Tolerance)
                top = System.Math.Max(top, viewTop - lineBottom);
            if (lineTop > viewBottom + Tolerance && lineBottom < viewBottom - Tolerance)
                bottom = System.Math.Max(bottom, lineTop - viewBottom);
        }
        return (top, bottom);
    }
}

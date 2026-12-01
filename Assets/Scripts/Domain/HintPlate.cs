using System;

/// <summary>
/// The rule of a hover hint (HoverHint): a plain hint shows only while the
/// pointer is over its control; a steady hint is a plate on its object, always
/// shown, and only grows while the pointer is over it (the PC bezel's "Back to
/// desk" plate never hides as the pointer goes to it; Saleh, 2026-11-30).
/// </summary>
public static class HintPlate
{
    /// <summary>True when the hint is shown: a steady one always, a plain one while hovered.</summary>
    public static bool Shown(bool steady, bool hovered) => steady || hovered;

    /// <summary>A steady plate's size (a multiple of its rest size) after <paramref name="dt"/> seconds: it moves toward <paramref name="hoverScale"/> while hovered, else toward 1, by <paramref name="speed"/> per second, and never past the target.</summary>
    public static float Size(float size, bool hovered, float hoverScale, float speed, float dt)
    {
        float target = hovered ? hoverScale : 1f;
        float step = Math.Max(0f, speed * dt);
        return size < target ? Math.Min(size + step, target) : Math.Max(size - step, target);
    }
}

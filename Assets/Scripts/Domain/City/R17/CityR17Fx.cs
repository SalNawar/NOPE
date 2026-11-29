using System;

/// <summary>
/// The r17 city's depth effects (city-02): the plate-px direction a vehicle moves on the screen (for its light
/// trail), and the angle of a Justice Hall spotlight at a time. Pure; tested in EditMode.
/// </summary>
public static class CityR17Fx
{
    /// <summary>
    /// The unit direction (plate px, y down) a vehicle moves along on the plate, from its camera-space position
    /// (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>, metres, z into the screen) and heading
    /// (<paramref name="fx"/>, <paramref name="fy"/>, <paramref name="fz"/>): the derivative of the pinhole projection
    /// along the heading. False when it moves along the view axis (no direction on the plate).
    /// </summary>
    public static bool ScreenDir(double x, double y, double z, double fx, double fy, double fz, out double dx, out double dy)
    {
        dx = (fx * z - x * fz) / (z * z);
        dy = -(fy * z - y * fz) / (z * z);
        double n = Math.Sqrt(dx * dx + dy * dy);
        if (n < 1e-9 || z <= 0)
            return false;
        dx /= n;
        dy /= n;
        return true;
    }

    /// <summary>
    /// A spotlight's angle (degrees from straight up, positive to the right) at <paramref name="seconds"/>: the
    /// <paramref name="rest"/> angle swung by <paramref name="sweep"/> degrees each way over <paramref name="period"/>
    /// seconds, from <paramref name="phase"/> (0..1 of a period). Held at rest under Reduced Motion.
    /// </summary>
    public static double SpotAngle(double seconds, double rest, double sweep, double period, double phase, bool reduced)
    {
        if (reduced || period <= 0)
            return rest;
        return rest + sweep * Math.Sin(2 * Math.PI * (seconds / period + phase));
    }
}

using System;
using System.Collections.Generic;

/// <summary>
/// An axis-aligned rectangle in a desk's local plane (the rectangle paper
/// centres stay in, a scanner's drop area). Negative sizes count as 0.
/// </summary>
public readonly struct DeskRect
{
    private readonly float _centreX;
    private readonly float _centreY;
    private readonly float _halfWidth;
    private readonly float _halfHeight;

    /// <summary>Creates a rectangle from its centre and size.</summary>
    public DeskRect(float centreX, float centreY, float width, float height)
    {
        _centreX = centreX;
        _centreY = centreY;
        _halfWidth = Math.Max(width, 0f) / 2f;
        _halfHeight = Math.Max(height, 0f) / 2f;
    }

    /// <summary>The centre's x.</summary>
    public float CentreX => _centreX;

    /// <summary>The centre's y.</summary>
    public float CentreY => _centreY;

    /// <summary>The width (never negative).</summary>
    public float Width => 2f * _halfWidth;

    /// <summary>The height (never negative).</summary>
    public float Height => 2f * _halfHeight;

    /// <summary>The smallest rectangle holding both (the desk's paper area and the scanner's drop area).</summary>
    public static DeskRect Union(DeskRect a, DeskRect b)
    {
        float minX = Math.Min(a._centreX - a._halfWidth, b._centreX - b._halfWidth);
        float maxX = Math.Max(a._centreX + a._halfWidth, b._centreX + b._halfWidth);
        float minY = Math.Min(a._centreY - a._halfHeight, b._centreY - b._halfHeight);
        float maxY = Math.Max(a._centreY + a._halfHeight, b._centreY + b._halfHeight);
        return new DeskRect((minX + maxX) / 2f, (minY + maxY) / 2f, maxX - minX, maxY - minY);
    }

    /// <summary>True when the point lies inside or on an edge.</summary>
    public bool Contains(float x, float y) =>
        x >= _centreX - _halfWidth && x <= _centreX + _halfWidth &&
        y >= _centreY - _halfHeight && y <= _centreY + _halfHeight;

    /// <summary>The nearest point inside the rectangle.</summary>
    public (float x, float y) Clamp(float x, float y) =>
        (Math.Min(Math.Max(x, _centreX - _halfWidth), _centreX + _halfWidth),
         Math.Min(Math.Max(y, _centreY - _halfHeight), _centreY + _halfHeight));

    /// <summary>The point at (u, v) across the rectangle, each clamped to 0..1; (0, 0) is the bottom left.</summary>
    public (float x, float y) PointAt(float u, float v) =>
        (_centreX - _halfWidth + 2f * _halfWidth * Math.Min(Math.Max(u, 0f), 1f),
         _centreY - _halfHeight + 2f * _halfHeight * Math.Min(Math.Max(v, 0f), 1f));
}

/// <summary>Where a desktop window first opens, and which open windows it covers (G3: no pile of windows with cut text).</summary>
public static class WindowPlace
{
    /// <summary>
    /// True when <paramref name="shown"/> covers at least <paramref name="share"/>
    /// of the smaller of the two windows: the other window would show only a
    /// cut strip, so it goes to the taskbar. A window that does not overlap, or
    /// only by a thin edge, stays.
    /// </summary>
    public static bool Covers(DeskRect shown, DeskRect other, float share)
    {
        float w = Math.Min(shown.CentreX + shown.Width / 2f, other.CentreX + other.Width / 2f) - Math.Max(shown.CentreX - shown.Width / 2f, other.CentreX - other.Width / 2f);
        float h = Math.Min(shown.CentreY + shown.Height / 2f, other.CentreY + other.Height / 2f) - Math.Max(shown.CentreY - shown.Height / 2f, other.CentreY - other.Height / 2f);
        float smaller = Math.Min(shown.Width * shown.Height, other.Width * other.Height);
        return w > 0f && h > 0f && smaller > 0f && w * h >= share * smaller;
    }

    /// <summary>
    /// The shift right of a window's first place (it starts centred in its
    /// layer, <paramref name="layer"/> wide): the free room right of the icon
    /// band (<paramref name="band"/> wide) takes a window that fits there
    /// centred; a wider window goes flush right, so it covers as few desktop
    /// icons as it can. Never shifts left.
    /// </summary>
    public static float FirstShift(float window, float layer, float band)
    {
        float room = layer - band - window;
        float left = band + (room >= 0f ? room / 2f : room); // the window's left edge
        float centred = (layer - window) / 2f;
        return Math.Max(0f, left - centred);
    }
}

/// <summary>Keeps a span inside a range, one axis at a time (desktop windows, overlay callouts).</summary>
public static class RectClamp
{
    /// <summary>
    /// The offset that moves the span [min, max] inside [lo, hi]: 0 when it
    /// already is inside; for a span longer than the range, the offset that
    /// aligns max with hi when <paramref name="keepMax"/> (a window's title bar
    /// stays visible), else min with lo.
    /// </summary>
    public static float Shift(float min, float max, float lo, float hi, bool keepMax)
    {
        if (max - min > hi - lo)
            return keepMax ? hi - max : lo - min;
        if (min < lo)
            return lo - min;
        if (max > hi)
            return hi - max;
        return 0f;
    }

    /// <summary>
    /// The offset that puts a desktop window inside its layer (the screen
    /// above the taskbar), both axes: 0 when it already is inside; a window
    /// taller than the layer keeps its top, the title bar, inside and one
    /// wider keeps its left edge, so the title bar can always be dragged. A
    /// window that ended off the screen comes back the shortest way.
    /// </summary>
    public static (float dx, float dy) Window(DeskRect window, DeskRect layer)
    {
        float halfW = window.Width / 2f, halfH = window.Height / 2f;
        float layerHalfW = layer.Width / 2f, layerHalfH = layer.Height / 2f;
        float dx = Shift(window.CentreX - halfW, window.CentreX + halfW, layer.CentreX - layerHalfW, layer.CentreX + layerHalfW, false);
        float dy = Shift(window.CentreY - halfH, window.CentreY + halfH, layer.CentreY - layerHalfH, layer.CentreY + layerHalfH, true);
        return (dx, dy);
    }

    /// <summary>
    /// The offset that holds a piece in motion (a window growing out of its
    /// taskbar button, its spring's overshoot) inside [lo, hi]
    /// (pc-settings-clip: the overshoot carried Settings past the glass). An
    /// edge stops at the range's edge, or at the rest's edge when the rest
    /// already passes it. A span that cannot fit keeps its max side inside (a
    /// window's title bar and close button).
    /// </summary>
    public static float Hold(float min, float max, float restMin, float restMax, float lo, float hi)
    {
        float shift = 0f;
        float floor = Math.Min(lo, restMin), ceiling = Math.Max(hi, restMax);
        if (min < floor)
            shift = floor - min;
        if (max + shift > ceiling)
            shift = ceiling - max;
        return shift;
    }

    /// <summary>Hold on both axes: <paramref name="now"/> is the piece as drawn, <paramref name="rest"/> where it settles, <paramref name="bounds"/> what holds it.</summary>
    public static (float dx, float dy) Hold(DeskRect now, DeskRect rest, DeskRect bounds)
    {
        float dx = Hold(now.CentreX - now.Width / 2f, now.CentreX + now.Width / 2f, rest.CentreX - rest.Width / 2f, rest.CentreX + rest.Width / 2f,
                        bounds.CentreX - bounds.Width / 2f, bounds.CentreX + bounds.Width / 2f);
        float dy = Hold(now.CentreY - now.Height / 2f, now.CentreY + now.Height / 2f, rest.CentreY - rest.Height / 2f, rest.CentreY + rest.Height / 2f,
                        bounds.CentreY - bounds.Height / 2f, bounds.CentreY + bounds.Height / 2f);
        return (dx, dy);
    }
}

/// <summary>
/// The z order of the papers on the desk by paper id, bottom first. Papers
/// never leave the stack one by one; the case's end clears it.
/// </summary>
public sealed class PaperStack
{
    private readonly List<int> _order = new List<int>();

    /// <summary>Puts the paper on top (re-adding moves it there).</summary>
    public void Add(int id)
    {
        _order.Remove(id);
        _order.Add(id);
    }

    /// <summary>Moves a stacked paper to the top (an absent one stays absent).</summary>
    public void BringToFront(int id)
    {
        if (_order.Remove(id))
            _order.Add(id);
    }

    /// <summary>Takes a paper out of the stack (a slip that leaves; case papers never leave one by one).</summary>
    public void Remove(int id) => _order.Remove(id);

    /// <summary>Empties the stack.</summary>
    public void Clear() => _order.Clear();

    /// <summary>The paper's place from the bottom (0), or -1 when it is not stacked.</summary>
    public int IndexOf(int id) => _order.IndexOf(id);

    /// <summary>How many are stacked.</summary>
    public int Count => _order.Count;

    /// <summary>The id at <paramref name="index"/> from the bottom.</summary>
    public int this[int index] => _order[index];
}

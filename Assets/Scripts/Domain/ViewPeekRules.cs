/// <summary>The view a peek leans toward (ViewPeekRules). Not serialized.</summary>
public enum PeekTo
{
    /// <summary>No peek: the camera rests in its view.</summary>
    None,

    /// <summary>From the desk view, up toward the office view (the traveller's face).</summary>
    Office,

    /// <summary>From the office view, down toward the desk view (the papers).</summary>
    Desk
}

/// <summary>One frame of the peek's state: the view it leans toward and how long the pointer has rested in the edge band.</summary>
public readonly struct PeekState
{
    /// <summary>The view the camera leans toward (None: it rests).</summary>
    public readonly PeekTo Target;

    /// <summary>Seconds the pointer has rested in the edge band with no peek yet.</summary>
    public readonly float Dwell;

    /// <summary>A state.</summary>
    public PeekState(PeekTo target, float dwell)
    {
        Target = target;
        Dwell = dwell;
    }
}

/// <summary>
/// The view peek (Saleh 2026-12-03: "I should be able to move the mouse to peak to a view &gt; if in inspect mode I can
/// imediatly inspect , if in normal mode I can clic to switch to that view"). The pointer rests at a screen edge that
/// leads to a neighbour view for <see cref="DwellSeconds"/>: the camera leans <see cref="Depth"/> of the way toward that
/// view over <see cref="EaseSeconds"/>. The edge map: the desk view's top edge leads to the office view (the face); the
/// office view's bottom edge leads to the desk view. The peek holds until the pointer goes back past
/// <see cref="HoldLine"/> toward the home view (a wide hysteresis, so the pointer can go onto what the peek shows). In
/// inspect mode a click acts where it lands (a pick); in normal mode a click commits the view change (Commits). No peek
/// starts while something is held or a paper is lifted to read, and such a peek holds as it is; a peek ends under a
/// newsletter, an overlay that holds the input, the PC, the wheel, the city or the switchboard. Pure; ViewPeek applies it.
/// </summary>
public static class ViewPeekRules
{
    /// <summary>The edge band: this share of the screen's height at the edge starts the dwell.</summary>
    public const float EnterBand = 0.015f;

    /// <summary>A peek holds while the pointer stays on the peek's side of this share of the screen's height from the edge.</summary>
    public const float HoldLine = 0.55f;

    /// <summary>Seconds the pointer rests in the band before the camera leans.</summary>
    public const float DwellSeconds = 0.15f;

    /// <summary>Seconds of the lean's ease, there and back: the 68 degree lean up turns at most about 7.6 degrees a frame at 30 fps (0.25 s gave 8.8 for a 44 degree lean).</summary>
    public const float EaseSeconds = 0.45f;

    /// <summary>How far the camera leans toward the peeked view (0 home, 1 the whole way): up far enough that the traveller's face shows (the painted hall reads only near the office pose); down far enough that the flat back of the painted hall leaves the frame and the papers read.</summary>
    public static float Depth(PeekTo target) => target == PeekTo.Office ? 0.85f : target == PeekTo.Desk ? 0.7f : 0f;

    /// <summary>The view the edge under the pointer leads to: <paramref name="y"/> is the pointer's height as a share of the screen (0 at the bottom); <paramref name="band"/> the share that counts as the edge.</summary>
    public static PeekTo EdgeAt(bool deskView, float y, float band)
    {
        if (deskView)
            return y >= 1f - band ? PeekTo.Office : PeekTo.None;
        return y <= band ? PeekTo.Desk : PeekTo.None;
    }

    /// <summary>True when the pointer at <paramref name="y"/> still holds a peek toward <paramref name="target"/>.</summary>
    public static bool Holds(PeekTo target, float y) => EdgeAt(target == PeekTo.Office, y, HoldLine) == target;

    /// <summary>True when no peek may be shown: a newsletter, an overlay that holds the input, the PC, the wheel, the city or the switchboard.</summary>
    public static bool Closed(ControlState s, bool inputBlocked) =>
        inputBlocked || s.Newsletter || s.PcOpen || s.WheelOpen || s.CityView || s.Switchboard;

    /// <summary>True when the peek keeps its state as it is: something is held or a paper is lifted to read.</summary>
    public static bool Busy(ControlState s) => s.Dragging || s.ReadLifted;

    /// <summary>
    /// The next state after <paramref name="dt"/> seconds with the pointer at <paramref name="y"/> (share of the
    /// screen's height, 0 at the bottom). <paramref name="deskLive"/>: the desk view may be entered now (a peek down to
    /// it needs that). <paramref name="moving"/>: the camera is still on its way between the views (no new peek).
    /// </summary>
    public static PeekState Step(PeekState now, ControlState s, bool inputBlocked, bool deskLive, bool moving, float y, float dt)
    {
        if (Closed(s, inputBlocked))
            return new PeekState(PeekTo.None, 0f);
        if (Busy(s))
            return new PeekState(now.Target, 0f);
        if (now.Target != PeekTo.None)
        {
            bool home = now.Target == PeekTo.Office ? s.DeskView : !s.DeskView;
            return home && Holds(now.Target, y) ? now : new PeekState(PeekTo.None, 0f);
        }
        PeekTo edge = EdgeAt(s.DeskView, y, EnterBand);
        if (edge == PeekTo.None || moving || (edge == PeekTo.Desk && !deskLive))
            return new PeekState(PeekTo.None, 0f);
        float dwell = now.Dwell + dt;
        return dwell >= DwellSeconds ? new PeekState(edge, 0f) : new PeekState(PeekTo.None, dwell);
    }

    /// <summary>True when a click during a peek commits the view change: in normal mode only (in inspect mode the click picks where it lands).</summary>
    public static bool Commits(PeekTo target, ControlState s) => target != PeekTo.None && !s.Inspecting;

    /// <summary>The lean's weight <paramref name="t"/> seconds into an ease from <paramref name="from"/> to <paramref name="to"/> over <paramref name="seconds"/>: a smoothstep, so it starts and ends at rest and never overshoots (a cut when <paramref name="seconds"/> is 0).</summary>
    public static float Ease(float from, float to, float t, float seconds)
    {
        if (seconds <= 0f || t >= seconds)
            return to;
        float u = t <= 0f ? 0f : t / seconds;
        return from + (to - from) * u * u * (3f - 2f * u);
    }
}

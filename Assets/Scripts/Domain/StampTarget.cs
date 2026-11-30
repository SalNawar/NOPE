using System;
using System.Collections.Generic;

/// <summary>What a dater's aim meets (StampTarget.Pick): a document on the desk, or the rulebook folder.</summary>
public enum StampTargetKind
{
    /// <summary>A paper of the case (the passport takes the verdict; any other is refused).</summary>
    Document,

    /// <summary>The rulebook folder (it never takes a stamp).</summary>
    Folder
}

/// <summary>One thing the view's ray through a dater's aim meets (StampTarget.Pick).</summary>
public readonly struct StampCandidate
{
    /// <summary>One thing met: <paramref name="distance"/> along the view's ray (nearer lies on top, as the player sees it), what it is, and <paramref name="edgeDistance"/>, how far inside its outline the ray met it (metres to its nearest edge on the desk).</summary>
    public StampCandidate(float distance, StampTargetKind kind, float edgeDistance)
    {
        Distance = distance;
        Kind = kind;
        EdgeDistance = edgeDistance;
    }

    /// <summary>How far along the view's ray it was met (nearer: on top).</summary>
    public float Distance { get; }

    /// <summary>What it is.</summary>
    public StampTargetKind Kind { get; }

    /// <summary>How far inside its outline the ray met it (metres to its nearest edge on the desk; 0 on the edge).</summary>
    public float EdgeDistance { get; }
}

/// <summary>
/// Where a dater lands (BUG-40a; Saleh 2026-10-06: "the stamp mark must land
/// exactly where the stamp is pressed"): the top-most thing the player sees
/// under its aim (the pointer's screen point, which the carried die hangs
/// straight above: the nearest along the view's ray), except that a folder's
/// edge does not swallow the stamp when a document lies under that edge (day
/// 12: the moved folder over the passport's corner refused the stamp aimed at
/// the passport). The stroke drops the die exactly onto the surface it met,
/// not to a fixed height over the desk (a stack, the folder: no sink). Pure;
/// DeskStampTray casts the ray and applies it.
/// </summary>
public static class StampTarget
{
    /// <summary>
    /// The index in <paramref name="under"/> of what the stamp lands on: the
    /// nearest along the view's ray, passing over a Folder met within
    /// <paramref name="folderEdge"/> metres of its edge when a Document lies
    /// beyond it on the ray; -1 when nothing was met (the bare desk). The
    /// list may come in any order (ties: the first listed). Allocates
    /// nothing: it runs on every pointer move while a dater is carried.
    /// </summary>
    public static int Pick(IReadOnlyList<StampCandidate> under, float folderEdge)
    {
        if (under == null)
            return -1;
        // Walk the candidates nearest first: each step takes the nearest one after the last (distance, then index).
        int last = -1;
        while (true)
        {
            int next = -1;
            for (int i = 0; i < under.Count; i++)
                if ((last < 0 || After(under, i, last)) && (next < 0 || After(under, next, i)))
                    next = i;
            if (next < 0)
                return -1;
            StampCandidate c = under[next];
            if (c.Kind != StampTargetKind.Folder || c.EdgeDistance >= folderEdge || !DocumentBeyond(under, next))
                return next;
            last = next;
        }
    }

    /// <summary>How far a stroke drops the die from <paramref name="dieHeight"/> (its foot's height over the desk, metres) so its foot stands on the surface it met at <paramref name="surfaceHeight"/>; 0 when it is there already.</summary>
    public static float StrokeDrop(float dieHeight, float surfaceHeight) => dieHeight > surfaceHeight ? dieHeight - surfaceHeight : 0f;

    /// <summary>
    /// True when a die's square footprint, centred at (<paramref name="x"/>,
    /// <paramref name="z"/>) on the desk with half-width
    /// <paramref name="half"/>, overlaps the rectangle
    /// <paramref name="minX"/>..<paramref name="maxX"/> by
    /// <paramref name="minZ"/>..<paramref name="maxZ"/> (the rack's box): a
    /// let-go there is over the rack, not the bare desk, so the dater does
    /// not stroke down through it (DeskStampTray).
    /// </summary>
    public static bool Overlaps(float x, float z, float half, float minX, float maxX, float minZ, float maxZ) =>
        x + half > minX && x - half < maxX && z + half > minZ && z - half < maxZ;

    /// <summary>
    /// How far (metres) a dater, carried or on its way back, rises to keep its
    /// foot over a thing of the rack (the rack's box or the other dater; V4,
    /// Saleh: "the stamps go into each other"): <paramref name="need"/>, the
    /// rise that puts its foot over that thing's top, in full while its
    /// footprint overlaps the thing (<paramref name="gap"/> 0: metres between
    /// them on the desk), easing to none at <paramref name="blend"/> away, so
    /// the rise never pops; 0 when the foot is already over it.
    /// </summary>
    public static float Rise(float gap, float blend, float need)
    {
        if (need <= 0f)
            return 0f;
        if (gap <= 0f)
            return need;
        return blend <= 0f ? 0f : need * Math.Max(0f, 1f - gap / blend);
    }

    /// <summary>
    /// The lowest a dater's foot goes (metres over the desk) on its way back
    /// to the rack at <paramref name="back"/> (0 to 1 of the way; its spring
    /// may pass 1): over the rack's top <paramref name="over"/> until the last
    /// <paramref name="settle"/> share of the way, then down onto its own
    /// place <paramref name="home"/> on a smoothstep, so it never cuts through
    /// the rack's front or the other dater (V4).
    /// </summary>
    public static float HomeFloor(float back, float settle, float over, float home)
    {
        float s = settle <= 0f ? (back >= 1f ? 1f : 0f) : Math.Min(1f, Math.Max(0f, (back - (1f - settle)) / settle));
        return over + (home - over) * s * s * (3f - 2f * s);
    }

    /// <summary>True when <paramref name="a"/> lies after <paramref name="b"/> along the ray (farther, or as far and listed later).</summary>
    private static bool After(IReadOnlyList<StampCandidate> under, int a, int b) =>
        under[a].Distance != under[b].Distance ? under[a].Distance > under[b].Distance : a > b;

    private static bool DocumentBeyond(IReadOnlyList<StampCandidate> under, int k)
    {
        for (int j = 0; j < under.Count; j++)
            if (under[j].Kind == StampTargetKind.Document && After(under, j, k))
                return true;
        return false;
    }
}

/// <summary>
/// The ink a dater's stroke owes the passport (BUG-40a: a re-grab mid-stroke
/// recorded the verdict with no ink): owed from the press that records the
/// verdict (StampFlow.Press), it lands exactly once, as the stroke bottoms out
/// or, if anything cuts the stroke short first, at the cut. Pure; one per
/// dater, DeskStampTray applies it.
/// </summary>
public sealed class StampInk
{
    /// <summary>True while a print is owed (the verdict is recorded, its ink not printed yet).</summary>
    public bool Owed { get; private set; }

    /// <summary>The press recorded the verdict: its print is owed.</summary>
    public void Owe() => Owed = true;

    /// <summary>The print lands now (the stroke bottomed out or was cut): true once for each owed print, false when none is owed.</summary>
    public bool Land()
    {
        if (!Owed)
            return false;
        Owed = false;
        return true;
    }
}

using System;

/// <summary>
/// Where a desk paper goes to make room for the rulebook folder (D66, rule 1;
/// the director's call of 2026-11-12): when the folder comes out of its
/// pocket onto the mat or opens, a paper whose footprint overlaps the
/// folder's footprint slides along the desk's right or left, the shorter way
/// that clears the folder and keeps the paper on the mat. With no room to
/// clear it, the paper goes as far as the mat lets it. Rectangles are centre
/// and size in the desk's frame (metres: x right, y away from the chair).
/// </summary>
public static class FolderRoom
{
    /// <summary>The most a moved paper may lie over a neighbour (a share of the smaller one's area); the rig's bound is 25 percent, this keeps 5 points of margin.</summary>
    private const float Overlap = 0.2f;

    /// <summary>
    /// The paper's new centre: unchanged when <paramref name="paper"/> does not
    /// overlap <paramref name="folder"/>; else moved along x by the shorter of
    /// the two moves that clear the folder and keep the paper inside
    /// <paramref name="mat"/>'s width; when neither fits, by the shorter move,
    /// stopped at the mat's edge (never moved back past where it lies).
    /// </summary>
    public static (float x, float y) Aside((float x, float y, float w, float h) paper, (float x, float y, float w, float h) folder, (float x, float y, float w, float h) mat) =>
        AsideAll(new[] { paper }, folder, mat)[0];

    /// <summary>
    /// The new centres of every desk paper in <paramref name="papers"/> when
    /// the folder comes out: a paper clear of the folder stays; each paper
    /// under it, from the left, goes the way a lone paper would go, but also clears the papers already beside the folder, so that it
    /// lies over none of them by more than 20 percent of the smaller one's
    /// area (the papers fan out along the desk instead of piling up at the
    /// folder's edge), and stays on the mat. It tries both sides and keeps the
    /// one with the least overlap left (the folder first), then the shorter
    /// move. Where the mat has no room the overlap stays as small as the mat
    /// allows. Moves are along x only.
    /// </summary>
    public static (float x, float y)[] AsideAll((float x, float y, float w, float h)[] papers, (float x, float y, float w, float h) folder, (float x, float y, float w, float h) mat)
    {
        int n = papers.Length;
        var at = new (float x, float y)[n];
        var moving = new System.Collections.Generic.List<int>();
        for (int i = 0; i < n; i++)
        {
            at[i] = (papers[i].x, papers[i].y);
            if (Share(papers[i], folder) > 0f)
                moving.Add(i);
        }
        moving.Sort((a, b) => papers[a].x.CompareTo(papers[b].x));
        var placed = new bool[n];
        for (int i = 0; i < n; i++)
            placed[i] = !moving.Contains(i);
        float f0 = folder.x - folder.w / 2f, f1 = folder.x + folder.w / 2f, m0 = mat.x - mat.w / 2f, m1 = mat.x + mat.w / 2f;
        foreach (int i in moving)
        {
            float w = papers[i].w;
            float best = papers[i].x, bestPenalty = float.MaxValue;
            for (int side = 1; side >= -1; side -= 2)
            {
                float x = side > 0 ? f1 + w / 2f : f0 - w / 2f;
                for (int pass = 0; pass < n + 1; pass++) // each pass clears one more neighbour in this direction
                {
                    float before = x;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || !placed[j] || Share(papers[i], x, papers[j], at[j].x) <= Overlap)
                            continue;
                        float iy = Math.Min(papers[i].y + papers[i].h / 2f, papers[j].y + papers[j].h / 2f) - Math.Max(papers[i].y - papers[i].h / 2f, papers[j].y - papers[j].h / 2f);
                        float room = Overlap * Math.Min(papers[i].w * papers[i].h, papers[j].w * papers[j].h) / iy; // the overlap along x that the share allows
                        float reach = side > 0 ? at[j].x + papers[j].w / 2f + w / 2f - room : at[j].x - papers[j].w / 2f - w / 2f + room;
                        x = side > 0 ? Math.Max(x, reach) : Math.Min(x, reach);
                    }
                    if (x == before)
                        break;
                }
                x = m1 - m0 < w ? mat.x : Math.Min(Math.Max(x, m0 + w / 2f), m1 - w / 2f);
                float penalty = Share(papers[i], x, folder, folder.x);
                for (int j = 0; j < n; j++)
                    if (j != i && placed[j])
                        penalty += Math.Max(0f, Share(papers[i], x, papers[j], at[j].x) - Overlap);
                if (penalty < bestPenalty - 1e-4f || (Math.Abs(penalty - bestPenalty) <= 1e-4f && Math.Abs(x - papers[i].x) < Math.Abs(best - papers[i].x)))
                {
                    best = x;
                    bestPenalty = penalty;
                }
            }
            at[i] = (best, papers[i].y);
            placed[i] = true;
        }
        return at;
    }

    private static float Share((float x, float y, float w, float h) a, (float x, float y, float w, float h) b) => Share(a, a.x, b, b.x);

    /// <summary>The overlap of <paramref name="a"/> (centred at ax) with <paramref name="b"/> (centred at bx) as a share of the smaller one's area.</summary>
    private static float Share((float x, float y, float w, float h) a, float ax, (float x, float y, float w, float h) b, float bx)
    {
        float ix = Math.Min(ax + a.w / 2f, bx + b.w / 2f) - Math.Max(ax - a.w / 2f, bx - b.w / 2f);
        float iy = Math.Min(a.y + a.h / 2f, b.y + b.h / 2f) - Math.Max(a.y - a.h / 2f, b.y - b.h / 2f);
        return ix <= 0f || iy <= 0f ? 0f : ix * iy / Math.Min(a.w * a.h, b.w * b.h);
    }
}

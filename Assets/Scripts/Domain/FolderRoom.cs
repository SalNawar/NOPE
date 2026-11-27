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
    /// the folder comes out: a paper clear of the folder stays; the papers
    /// under it each go to the folder's left or right (every split is tried,
    /// at most 2 to the power of the count), placed from the left, each past
    /// the folder and past the papers already beside it so that it lies over
    /// none of them by more than 20 percent of the smaller one's area, and
    /// kept on the mat. The split with the least overlap left wins (a paper's
    /// share under the folder counts half), then the shorter total move. Where
    /// the mat has no room the overlap stays as small as the mat allows. Moves
    /// are along x only.
    /// </summary>
    public static (float x, float y)[] AsideAll((float x, float y, float w, float h)[] papers, (float x, float y, float w, float h) folder, (float x, float y, float w, float h) mat)
    {
        int n = papers.Length;
        var moving = new System.Collections.Generic.List<int>();
        for (int i = 0; i < n; i++)
            if (Share(papers[i], folder) > 0f)
                moving.Add(i);
        moving.Sort((a, b) => papers[a].x.CompareTo(papers[b].x));
        var best = new (float x, float y)[n];
        float bestPenalty = float.MaxValue, bestMove = 0f;
        for (int mask = 0; mask < 1 << moving.Count; mask++)
        {
            var at = new (float x, float y)[n];
            var placed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                at[i] = (papers[i].x, papers[i].y);
                placed[i] = !moving.Contains(i);
            }
            float penalty = 0f, move = 0f;
            for (int k = 0; k < moving.Count; k++)
            {
                int i = moving[k];
                float x = Place(papers, i, (mask >> k & 1) == 0 ? 1 : -1, at, placed, folder, mat);
                penalty += FolderWeight * Share(papers[i], x, folder, folder.x);
                for (int j = 0; j < n; j++)
                    if (j != i && placed[j])
                        penalty += Math.Max(0f, Share(papers[i], x, papers[j], at[j].x) - Overlap);
                move += Math.Abs(x - papers[i].x);
                at[i] = (x, papers[i].y);
                placed[i] = true;
            }
            if (penalty < bestPenalty - 1e-4f || (Math.Abs(penalty - bestPenalty) <= 1e-4f && move < bestMove))
            {
                best = at;
                bestPenalty = penalty;
                bestMove = move;
            }
        }
        return best;
    }

    /// <summary>How much a paper's share under the folder weighs against its share over another paper (a tuck under the folder's edge costs less than a pile).</summary>
    private const float FolderWeight = 0.5f;

    /// <summary>The centre x of paper <paramref name="i"/> beside the folder on <paramref name="side"/> (1 right, -1 left): past the folder, then past each placed neighbour it lies over too much, then kept on the mat.</summary>
    private static float Place((float x, float y, float w, float h)[] papers, int i, int side, (float x, float y)[] at, bool[] placed, (float x, float y, float w, float h) folder, (float x, float y, float w, float h) mat)
    {
        float w = papers[i].w;
        float x = side > 0 ? folder.x + folder.w / 2f + w / 2f : folder.x - folder.w / 2f - w / 2f;
        for (int pass = 0; pass <= papers.Length; pass++) // each pass clears one more neighbour in this direction
        {
            float before = x;
            for (int j = 0; j < papers.Length; j++)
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
        float m0 = mat.x - mat.w / 2f, m1 = mat.x + mat.w / 2f;
        return m1 - m0 < w ? mat.x : Math.Min(Math.Max(x, m0 + w / 2f), m1 - w / 2f);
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

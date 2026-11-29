#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Rig ops of task docs-overlap-highlight (audit items documents-15 and documents-24).
/// <c>paperPairs</c>: the screen rect of the solid of every paper lying on the counter or the desk (not held,
/// not carried, not docked) and the overlap, in px, of each pair; asserts <c>docsOverlap.&lt;name&gt;</c>
/// (no pair overlaps) and writes every pair to docsoverlap.tsv. <c>paperRim</c>: puts the guide's rim on the
/// first booklet and writes, per side, how far the paper's whole
/// solid reaches past the rim's mesh (px, projected vertices; negative: the rim mesh reaches past it) to
/// docsrim.tsv; asserts <c>docsRim.&lt;name&gt;</c> (at most 3 px a side at 1080 p).
/// </summary>
public static class DocsOverlapOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("paperPairs", PairsOp);
        QaRunner.RegisterOp("paperRim", RimOp);
        QaRunner.RegisterOp("dropOnPickUp", DropOnPickUpOp);
        QaRunner.RegisterOp("paperStayed", StayedOp);
    }

    private static DeskDocument _placed;
    private static Vector3 _placedAt;

    /// <summary>
    /// <c>dropOnPickUp</c> (wave-f-rests, documents-15 rest): drags the counter paper lying on the desk onto the scanner, then, while the scan runs,
    /// drags another counter paper onto the place the scanned paper was picked up from (its pick-up place, where the scan sends it back to);
    /// asserts it lies there (<c>ejectRest.dropped</c>). <c>paperStayed</c> then asserts the player's paper did not move (D67).
    /// </summary>
    private static IEnumerator DropOnPickUpOp(QaRunner runner, QaStep step)
    {
        yield return null;
        Camera eye = QaGame.PointerCamera();
        DeskDocument scanned = null, other = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && !p.IsSliding && !p.IsDocked)
            {
                if (p.Zone == DeskZone.Desk)
                    scanned = p;
                else if (p.Zone == DeskZone.Counter && other == null)
                    other = p;
            }
        Vector2? fromScanned = scanned != null ? QaGame.ScreenPoint(scanned.gameObject) : null;
        Vector2? from = other != null ? QaGame.ScreenPoint(other.gameObject) : null;
        if (scanned == null || other == null || eye == null || from == null || fromScanned == null)
        {
            runner.Assert("ejectRest.dropped", "docs-overlap", false, "no paper on the desk or no paper on the counter", "a paper lies on the desk and another on the counter");
            yield break;
        }
        Vector2 screen = new Vector2(Screen.width, Screen.height);
        Vector3 spot = scanned.transform.position; // the scanned paper's pick-up place
        Vector3 to = eye.WorldToScreenPoint(spot);
        // A desk scan takes 0.8 s, shorter than two drags: the game clock runs slow for them, so the paper is still on the scanner at the second release.
        float clock = Time.timeScale;
        Time.timeScale = 0.25f;
        yield return runner.Input.Play(QaPaths.Drag(QaPathKind.Plain, fromScanned.Value, new Vector2(0.74f * screen.x, 0.24f * screen.y), screen));
        int waited = 0;
        while (!scanned.IsDocked && waited++ < 120)
            yield return null;
        bool docked = scanned.IsDocked;
        yield return runner.Input.Play(QaPaths.Drag(QaPathKind.Plain, from.Value, new Vector2(to.x, to.y), screen));
        _placed = other;
        _placedAt = other.transform.position;
        Vector3 placed = other.transform.position - spot;
        placed.y = 0f;
        int scanFrames = 0;
        while ((scanned.IsDocked || scanned.IsSliding) && scanFrames++ < 600)
            yield return null;
        Time.timeScale = clock;
        yield return QaGame.Frames(45);
        Rect ra = Enclose(Verts(scanned.Sheet, null), eye), rb = Enclose(Verts(other.Sheet, null), eye);
        float w = Mathf.Min(ra.xMax, rb.xMax) - Mathf.Max(ra.xMin, rb.xMin), h = Mathf.Min(ra.yMax, rb.yMax) - Mathf.Max(ra.yMin, rb.yMin);
        float overlap = w > 0f && h > 0f ? Mathf.Min(w, h) : 0f;
        Vector3 back = scanned.transform.position - spot;
        back.y = 0f;
        runner.Assert("ejectRest.dropped", "docs-overlap", docked && placed.magnitude < 0.06f,
            $"scan docked {docked} after {waited} frames; the player's paper #{other.Index} lies {placed.magnitude * 100f:0.0} cm from the pick-up place", "the scan started and the paper lies within 6 cm of the pick-up place");
        runner.Assert("ejectRest.ejectClear", "docs-overlap", docked && scanFrames < 600 && overlap <= 0.5f,
            $"the scan ran {scanFrames} frames; the ejected paper #{scanned.Index} lies {back.magnitude * 100f:0.0} cm from the pick-up place and overlaps the player's paper {overlap:0.0} px", "the ejected paper does not lie over the player's paper (documents-15)");
    }

    private static IEnumerator StayedOp(QaRunner runner, QaStep step)
    {
        yield return null;
        float moved = _placed != null ? Vector3.Distance(_placed.transform.position, _placedAt) : float.NaN;
        runner.Assert("ejectRest.playerPaperStayed", "docs-overlap", moved < 0.001f, $"the player's paper moved {moved * 1000f:0.0} mm since it was dropped", "D67: the desk never moves a paper after the release");
    }

    private static IEnumerator PairsOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "pairs" : step.name);
        Camera eye = QaGame.PointerCamera();
        var papers = new List<(DeskDocument paper, Rect rect)>();
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && (p.Zone == DeskZone.Counter || p.Zone == DeskZone.Desk) && (p.Drag == null || !p.Drag.IsDragging) && !p.IsSliding && !p.IsDocked)
                papers.Add((p, Enclose(Verts(p.Sheet, null), eye)));
        var tsv = new StringBuilder();
        float worst = 0f;
        for (int i = 0; i < papers.Count; i++)
            for (int j = i + 1; j < papers.Count; j++)
            {
                Rect a = papers[i].rect, b = papers[j].rect;
                float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                bool hit = w > 0f && h > 0f;
                worst = Mathf.Max(worst, hit ? Mathf.Min(w, h) : 0f);
                tsv.AppendLine(string.Join("\t", name, Screen.width + "x" + Screen.height, papers[i].paper.name + "#" + papers[i].paper.Index + "/" + papers[i].paper.Zone, papers[j].paper.name + "#" + papers[j].paper.Index + "/" + papers[j].paper.Zone, F(hit ? w : 0f), F(hit ? h : 0f)));
            }
        File.AppendAllText(Path.Combine(runner.OutDir, "docsoverlap.tsv"), tsv.ToString());
        runner.Assert("docsOverlap." + name, "docs-overlap", worst <= 0.5f, $"{papers.Count} papers, {papers.Count * (papers.Count - 1) / 2} pairs, worst overlap {worst:0.0} px (the smaller side of the shared rect)", "no two papers overlap in the screen");
    }

    private static IEnumerator RimOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "rim" : step.name);
        Camera eye = QaGame.PointerCamera();
        HoverHighlighter rim = Object.FindFirstObjectByType<HoverHighlighter>();
        DeskDocument target = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && p.Kind == PaperKind.Booklet)
            {
                target = p;
                break;
            }
        if (target == null || rim == null || eye == null)
        {
            runner.Assert("docsRim." + name, "docs-overlap", false, "no paper or no highlighter", "a booklet lies on the desk");
            yield break;
        }
        Renderer face = target.PaperFace;
        rim.SetGuided(face, eye, target.PaperFaceUpper);
        for (int f = 0; f < 3; f++)
            yield return null;
        var hullVerts = Verts(face.transform, face);
        if (target.PaperFaceUpper != null)
            hullVerts.AddRange(Verts(target.PaperFaceUpper.transform, target.PaperFaceUpper));
        Rect hull = Enclose(hullVerts, eye);
        // the paper's two solids: the data page (Paper) and the cover's front half (Front); the printed layers under them (Fills, Lines) show nothing past a shut cover
        var solid = new List<Vector3>();
        foreach (MeshFilter mf in target.Sheet.GetComponentsInChildren<MeshFilter>(false))
        {
            Renderer rd = mf.GetComponent<Renderer>();
            bool skip = mf.sharedMesh == null || rd == null || !rd.enabled || (mf.name != "Paper" && mf.name != "Front");
            File.AppendAllText(Path.Combine(runner.OutDir, "docsrim_parts.tsv"), string.Join(Tab, name, Screen.width + "x" + Screen.height, mf.name, skip ? "skip" : "solid", skip ? "-" : Enclose(Verts(mf.transform, rd), eye).ToString()) + System.Environment.NewLine);
            if (!skip)
                solid.AddRange(Verts(mf.transform, rd));
        }
        Rect whole = Enclose(solid, eye);
        // per side: how far the whole solid reaches past the rim's mesh (px)
        float l = hull.xMin - whole.xMin, r = whole.xMax - hull.xMax, b = hull.yMin - whole.yMin, t = whole.yMax - hull.yMax;
        float scale = Screen.height / 1080f;
        float worst = Mathf.Max(l, r, b, t) / scale;
        File.AppendAllText(Path.Combine(runner.OutDir, "docsrim.tsv"), string.Join("\t", name, Screen.width + "x" + Screen.height, face.name, F(l), F(r), F(b), F(t)) + "\n");
        runner.Assert("docsRim." + name, "docs-overlap", worst <= 3f, $"{face.name}: the solid reaches past the rim's mesh by left {l:0.0} right {r:0.0} bottom {b:0.0} top {t:0.0} px (worst {worst:0.0} px at 1080 p)", "at most 3 px a side");
    }

    /// <summary>The screen points of every vertex of the meshes under <paramref name="root"/> (only <paramref name="only"/>'s when given).</summary>
    private static List<Vector3> Verts(Transform root, Renderer only)
    {
        if (only != null && root == only.transform)
            return OwnVerts(only);
        var world = new List<Vector3>();
        var buffer = new List<Vector3>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null || !r.enabled || (only != null && r != only))
                continue;
            mf.sharedMesh.GetVertices(buffer);
            foreach (Vector3 v in buffer)
                world.Add(mf.transform.TransformPoint(v));
        }
        return world;
    }

    private static List<Vector3> OwnVerts(Renderer r)
    {
        var world = new List<Vector3>();
        if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            foreach (Vector3 v in mf.sharedMesh.vertices)
                world.Add(mf.transform.TransformPoint(v));
        return world;
    }

    private static Rect Enclose(List<Vector3> world, Camera eye)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (Vector3 w in world)
        {
            Vector3 s = eye.WorldToScreenPoint(w);
            x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
        }
        return world.Count == 0 ? default : Rect.MinMaxRect(x0, y0, x1, y1);
    }

    private static readonly string Tab = ((char)9).ToString();

    private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
}
#endif

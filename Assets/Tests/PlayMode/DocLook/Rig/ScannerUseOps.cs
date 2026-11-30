#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// use-scanner's rig op (Saleh 2026-11-30: "I saw the scanner cause visual issues when used"). <c>scannerUse</c>: for <c>f</c>
/// seconds (a scan and the lid's open time after it) every frame measures, in world metres, the paper on the scanner's bed and the
/// scan light (SweepBar, while it shows), and counts the frames the painted lid draws. Asserts <c>scannerUse.&lt;name&gt;</c>: the scan
/// light runs over the paper's printed face (DeskDocument.FaceTop) at every scanning frame (it never hides under the paper), and the
/// painted lid draws in 0 frames (scanner-lid-paper: it covered the docked paper open and sank under it shut).
/// </summary>
public static class ScannerUseOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("scannerUse", ScannerUseOp);

    private static IEnumerator ScannerUseOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "scannerUse." + (string.IsNullOrEmpty(step.name) ? "scan" : step.name);
        DeskScanner scanner = QaGame.Find<DeskScanner>();
        Transform lid = null, bar = null;
        foreach (Transform t in scanner != null ? scanner.GetComponentsInChildren<Transform>(true) : new Transform[0])
        {
            if (t.name == DeskPaintedMap.PaintedLid)
                lid = t;
            if (t.name == "SweepBar")
                bar = t;
        }
        if (scanner == null || bar == null)
        {
            runner.Assert(id, "USE-SCANNER", false, "no scanner or no scan light", string.Empty);
            yield break;
        }
        float worstBar = float.MaxValue;
        int barFrames = 0, lidDrawn = 0;
        string sample = string.Empty;
        float end = Time.unscaledTime + Mathf.Max(0.5f, step.f);
        while (Time.unscaledTime < end)
        {
            DeskDocument paper = OnBed(scanner);
            if (lid != null && Top(lid, true) > float.MinValue)
                lidDrawn++;
            if (paper != null && !paper.IsSliding)
            {
                if (sample.Length == 0)
                    sample = "renderer tops: " + Tops(paper.transform) + "; ";
                if (bar.gameObject.activeInHierarchy)
                {
                    barFrames++;
                    worstBar = Mathf.Min(worstBar, Top(bar, false) - paper.FaceTop);
                }
            }
            yield return null;
        }
        runner.Assert(id, "USE-SCANNER", barFrames > 0 && worstBar >= 0f && lidDrawn == 0,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: scan light over the paper's face by {2:0.0} mm at worst ({3} frames); painted lid drawn in {4} frames",
                Screen.width, Screen.height, barFrames > 0 ? worstBar * 1000f : float.NaN, barFrames, lidDrawn),
            sample);
    }

    /// <summary>The paper docked on the scanner's bed (within 15 cm of the bed point across the desk), or null.</summary>
    private static DeskDocument OnBed(DeskScanner scanner)
    {
        Vector3 bed = scanner.BedPoint;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.IsDocked && new Vector2(p.transform.position.x - bed.x, p.transform.position.z - bed.z).magnitude < 0.15f)
                return p;
        return null;
    }

    /// <summary>The highest world y of <paramref name="t"/>'s enabled renderers (<paramref name="max"/>: the top; else their centre).</summary>
    private static float Top(Transform t, bool max)
    {
        float y = float.MinValue;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) // an inactive root still lists its own renderers
                y = Mathf.Max(y, max ? r.bounds.max.y : r.bounds.center.y);
        return y;
    }

    /// <summary>Each enabled renderer's name and top (world y) under <paramref name="t"/>, for the run's detail.</summary>
    private static string Tops(Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            if (r.enabled)
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.0000}", r.name, r.bounds.max.y));
        return string.Join(", ", parts);
    }
}
#endif

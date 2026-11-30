#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// use-scanner's rig op (Saleh 2026-11-30: "I saw the scanner cause visual issues when used"). <c>scannerUse</c>: for <c>f</c>
/// seconds (a scan and the lid's open time after it) every frame measures, in world metres, the paper on the scanner's bed (its
/// renderers' top), the scan light (SweepBar, while it shows) and the painted lid (its turn from shut; its renderers' lowest point while
/// shut), and the lid's swing time from shut to 90 percent open. Asserts <c>scannerUse.&lt;name&gt;</c>: the scan light runs over the
/// paper's printed face (DeskDocument.FaceTop) at every scanning frame (it never hides under the paper), the scan light is never on while the lid is open over 1 degree, and the lid's first swing takes
/// at least 5 frames to 90 percent open (no pop). The paper's top against the shut lid's lowest point is detail only (the lid's frame
/// hangs below its glass, so that number does not prove a clip).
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
        float worstBar = float.MaxValue, worstLid = float.MinValue, openAngle = 0f;
        int barFrames = 0, barOverLid = 0, lidFrames = 0, swingStart = -1, swingFrames = -1, frame = 0;
        float lastAngle = lid != null ? Quaternion.Angle(Quaternion.identity, lid.localRotation) : 0f;
        string sample = string.Empty;
        float end = Time.unscaledTime + Mathf.Max(0.5f, step.f);
        while (Time.unscaledTime < end)
        {
            frame++;
            DeskDocument paper = OnBed(scanner);
            float angle = lid != null ? Quaternion.Angle(Quaternion.identity, lid.localRotation) : 0f;
            openAngle = Mathf.Max(openAngle, angle);
            if (lid != null && swingFrames < 0)
            {
                if (swingStart < 0 && lastAngle < 1f && angle >= 1f)
                    swingStart = frame - 1;
                if (swingStart >= 0 && angle >= 0.9f * MaxOpen(scanner, lid))
                    swingFrames = frame - swingStart;
            }
            lastAngle = angle;
            if (lid != null && angle > 1f && bar.gameObject.activeInHierarchy)
                barOverLid++;
            if (paper != null && !paper.IsSliding)
            {
                float top = Top(paper.transform, true);
                if (sample.Length == 0)
                    sample = "renderer tops: " + Tops(paper.transform) + "; ";
                if (bar.gameObject.activeInHierarchy)
                {
                    barFrames++;
                    float gap = Top(bar, false) - paper.FaceTop;
                    worstBar = Mathf.Min(worstBar, gap);
                }
                if (lid != null && angle < 1f)
                {
                    lidFrames++;
                    float poke = top - Bottom(lid);
                    if (poke > worstLid)
                    {
                        worstLid = poke;
                        sample += string.Format(CultureInfo.InvariantCulture, "paper {0} top {1:0.0000}, lid lowest {2:0.0000}, bed {3:0.0000}, bar {4:0.0000}", paper.Frame, top, Bottom(lid), scanner.BedPoint.y, Top(bar, false));
                    }
                }
            }
            yield return null;
        }
        bool barOk = barFrames > 0 && worstBar >= 0f;
        bool lidOk = lid == null || (swingFrames >= 5 && barOverLid == 0);
        runner.Assert(id, "USE-SCANNER", barOk && lidOk,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: scan light over the paper's face by {2:0.0} mm at worst ({3} frames); paper top over the shut lid's lowest point by {4:0.0} mm at worst ({5} frames); lid swing to 90 % in {6} frames, opened {7:0.0} deg; scan light on while the lid is open over 1 deg: {8} frames",
                Screen.width, Screen.height, barFrames > 0 ? worstBar * 1000f : float.NaN, barFrames, lidFrames > 0 ? worstLid * 1000f : float.NaN, lidFrames, swingFrames, openAngle, barOverLid),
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
            if (r.enabled && !(r is ParticleSystemRenderer))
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

    /// <summary>The lowest world y of the lid's enabled renderers.</summary>
    private static float Bottom(Transform lid)
    {
        float y = float.MaxValue;
        foreach (Renderer r in lid.GetComponentsInChildren<Renderer>(false))
            if (r.enabled)
                y = Mathf.Min(y, r.bounds.min.y);
        return y;
    }

    /// <summary>The painted lid's open angle (DeskScanner._paintedOpen), or 60 degrees.</summary>
    private static float MaxOpen(DeskScanner scanner, Transform lid)
    {
        var field = typeof(DeskScanner).GetField("_paintedOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return field != null && field.GetValue(scanner) is Quaternion open ? Mathf.Max(1f, Quaternion.Angle(Quaternion.identity, open)) : 60f;
    }
}
#endif

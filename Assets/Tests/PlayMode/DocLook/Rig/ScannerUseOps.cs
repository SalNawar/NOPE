#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// use-scanner's rig op (Saleh 2026-11-30: "I saw the scanner cause visual issues when used"). <c>scannerUse</c>: for <c>f</c>
/// seconds (a scan and the lid's open time after it) every frame measures, in world metres, the paper on the scanner's bed and the
/// scan light (SweepBar, while it shows), and counts the frames the painted lid draws. Asserts <c>scannerUse.&lt;name&gt;</c>: the scan
/// light runs over the paper's printed face (DeskDocument.FaceTop) at every scanning frame (it never hides under the paper), and the
/// painted lid draws in 0 frames (scanner-lid-paper: it covered the docked paper open and sank under it shut). On the 8th scan-light frame it takes a still (<c>_scanning_</c>).
/// </summary>
public static class ScannerUseOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("scannerUse", ScannerUseOp);
        QaRunner.RegisterOp("paperSquare", PaperSquareOp);
    }

    /// <summary>
    /// desk-interaction-09's op. <c>paperSquare</c> (<c>text</c> "scanner" or "reader", <c>f</c> seconds): the paper docked and still on that machine
    /// is measured every frame: the angle (degrees, 0 to 45) between its long edge and the machine's edge, seen from above. Asserts
    /// <c>paperSquare.&lt;text&gt;</c>: the last measure is 3 degrees or less. It takes a still (<c>_square_</c>) at the first still frame.
    /// </summary>
    private static IEnumerator PaperSquareOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "paperSquare." + step.text;
        bool reader = step.text == "reader";
        Transform machine = reader ? QaGame.Find<ChipReader>()?.transform : QaGame.Find<DeskScanner>()?.transform;
        Vector3 at = reader ? (QaGame.Find<ChipReader>()?.DockPoint(MachineDock.Pad) ?? Vector3.zero) : (QaGame.Find<DeskScanner>()?.BedPoint ?? Vector3.zero);
        float angle = float.NaN;
        bool shot = false;
        float end = Time.unscaledTime + Mathf.Max(0.5f, step.f);
        while (Time.unscaledTime < end && machine != null)
        {
            foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            {
                if (!p.IsDocked || p.IsSliding || Vector3.ProjectOnPlane(p.transform.position - at, Vector3.up).magnitude > 0.15f)
                    continue;
                Vector3 a = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up), b = Vector3.ProjectOnPlane(machine.forward, Vector3.up);
                angle = Mathf.Abs(Mathf.DeltaAngle(0f, Vector3.SignedAngle(b, a, Vector3.up))) % 90f;
                angle = Mathf.Min(angle, 90f - angle);
                if (!shot && !runner.Recorder.StillPending)
                {
                    shot = true;
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_square_{Screen.width}x{Screen.height}.png"));
                }
            }
            yield return null;
        }
        runner.Assert(id, "DESK-INTERACTION-09", angle <= 3f,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: the docked paper's long edge is {2:0.0} degrees off the {3}'s edge", Screen.width, Screen.height, angle, step.text),
            string.Empty);
    }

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
        var trace = new EjectTrace();
        float end = Time.unscaledTime + Mathf.Max(0.5f, step.f);
        while (Time.unscaledTime < end)
        {
            DeskDocument paper = OnBed(scanner);
            trace.Add(Time.unscaledTime);
            if (lid != null && Top(lid, true) > float.MinValue)
                lidDrawn++;
            if (paper != null && !paper.IsSliding)
            {
                if (sample.Length == 0)
                    sample = "renderer tops: " + Tops(paper.transform) + "; ";
                if (bar.gameObject.activeInHierarchy)
                {
                    barFrames++;
                    if (barFrames == 8 && !runner.Recorder.StillPending) // the scan light over the paper: the machine in use
                        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_scanning_{Screen.width}x{Screen.height}.png"));
                    worstBar = Mathf.Min(worstBar, Top(bar, false) - paper.FaceTop);
                }
            }
            yield return null;
        }
        runner.Assert(id, "USE-SCANNER", barFrames > 0 && worstBar >= 0f && lidDrawn == 0,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: scan light over the paper's face by {2:0.0} mm at worst ({3} frames); painted lid drawn in {4} frames",
                Screen.width, Screen.height, barFrames > 0 ? worstBar * 1000f : float.NaN, barFrames, lidDrawn),
            sample);
        trace.Assert(runner, "scannerEject." + (string.IsNullOrEmpty(step.name) ? "scan" : step.name));
    }

    /// <summary>
    /// scanner-eject's frame trace of the scanned paper's screen box (Saleh 2026-11-30, the verifiers of use-scanner and use-papers:
    /// a jump past the bed on the drop, a throw off the bed in two frames, a growth step on the mat after it lay still). It follows the
    /// first paper it sees docked; pixels are at 960 wide (the frame sequences' size). Asserts: the box's centre never passes the bed's
    /// centre by over 4 px on the way in, the carry out takes at least 0.25 s, and from the first frame the paper lies still on the mat
    /// its box is within 5 percent of its size at the op's end.
    /// </summary>
    private sealed class EjectTrace
    {
        private DeskDocument _paper;
        private readonly System.Collections.Generic.List<(float t, Rect box, bool sliding, bool docked)> _rows = new System.Collections.Generic.List<(float, Rect, bool, bool)>();

        /// <summary>Records this frame's box of the followed paper (the first docked one seen).</summary>
        public void Add(float time)
        {
            if (_paper == null)
                foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
                    if (p.IsDocked)
                        _paper = p;
            Camera eye = Camera.main;
            if (_paper == null || eye == null)
                return;
            _rows.Add((time, Box(_paper.transform, eye), _paper.IsSliding, _paper.IsDocked));
        }

        /// <summary>The screen box (960 wide pixels) of <paramref name="t"/>'s enabled renderers.</summary>
        private static Rect Box(Transform t, Camera eye)
        {
            float k = 960f / Mathf.Max(1, Screen.width);
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is ParticleSystemRenderer)
                    continue;
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 s = eye.WorldToScreenPoint(c) * k;
                    lo = Vector2.Min(lo, s);
                    hi = Vector2.Max(hi, s);
                }
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        /// <summary>Measures the three faults and asserts <paramref name="id"/>.</summary>
        public void Assert(QaRunner runner, string id)
        {
            if (_rows.Count < 3)
            {
                runner.Assert(id, "SCANNER-EJECT", false, "no docked paper followed", string.Empty);
                return;
            }
            // the way in: until the first frame it lies docked and still
            int landed = _rows.FindIndex(r => r.docked && !r.sliding);
            int outStart = landed < 0 ? -1 : _rows.FindIndex(landed, r => r.sliding);
            int outEnd = outStart < 0 ? -1 : _rows.FindIndex(outStart, r => !r.sliding);
            float overshoot = float.NaN, outSeconds = float.NaN, worstStep = 0f, worstSize = float.NaN;
            if (landed >= 0)
            {
                Vector2 bed = _rows[landed].box.center, way = bed - _rows[0].box.center;
                overshoot = 0f;
                for (int i = 0; i <= landed; i++)
                {
                    Vector2 past = _rows[i].box.center - bed;
                    overshoot = Mathf.Max(overshoot, way.magnitude > 2f ? Vector2.Dot(past, way.normalized) : past.magnitude);
                }
            }
            if (outEnd > outStart && outStart > 0)
            {
                outSeconds = _rows[outEnd].t - _rows[outStart - 1].t;
                for (int i = outStart; i <= outEnd; i++)
                    worstStep = Mathf.Max(worstStep, (_rows[i].box.center - _rows[i - 1].box.center).magnitude);
                Rect last = _rows[_rows.Count - 1].box;
                worstSize = 0f;
                for (int i = outEnd; i < _rows.Count; i++)
                    worstSize = Mathf.Max(worstSize, Mathf.Max(Mathf.Abs(_rows[i].box.width / last.width - 1f), Mathf.Abs(_rows[i].box.height / last.height - 1f)));
            }
            bool ok = overshoot <= 4f && outSeconds >= 0.25f && worstSize <= 0.05f;
            var rows = new System.Text.StringBuilder();
            foreach (var r in _rows)
                rows.AppendFormat(CultureInfo.InvariantCulture, "{0:0.000} {1:0} {2:0} {3:0}x{4:0}{5}{6}; ", r.t - _rows[0].t, r.box.center.x, r.box.center.y, r.box.width, r.box.height, r.sliding ? " s" : string.Empty, r.docked ? " d" : string.Empty);
            runner.Assert(id, "SCANNER-EJECT", ok,
                string.Format(CultureInfo.InvariantCulture, "{0}x{1} (px at 960 wide): way in ({7} frames) passes the bed by {2:0.0} px (max 4); carry out {3:0.000} s (min 0.25), worst step {4:0.0} px a frame; on the mat the box is off its end size by {5:0.0} % at worst (max 5) over {6} frames",
                    Screen.width, Screen.height, overshoot, outSeconds, worstStep, worstSize * 100f, outEnd < 0 ? 0 : _rows.Count - outEnd, landed),
                rows.ToString());
        }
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

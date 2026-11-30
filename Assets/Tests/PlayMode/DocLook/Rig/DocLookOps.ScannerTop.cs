#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// scanner-top-view's rig op (Saleh 2026-11-30: "the scanner on the right ... has visual bugs" in the desk view):
/// <c>scannerTopLook</c> lists every renderer whose screen box meets the scanner's (name, material, shader, queue, box) and takes
/// a still (the painted lid is never drawn since scanner-lid-paper, so it has no lid stills). Asserts <c>scannerTopLook.&lt;name&gt;</c> (detail only: true).
/// </summary>
public static partial class DocLookOps
{
    private static IEnumerator ScannerTopLookOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "scannerTopLook." + (string.IsNullOrEmpty(step.name) ? "look" : step.name);
        Camera cam = QaGame.PointerCamera();
        DeskScanner scanner = QaGame.Find<DeskScanner>();
        if (cam == null || scanner == null)
        {
            runner.Assert(id, "SCANNER-TOP-VIEW", false, "no camera or no scanner", string.Empty);
            yield break;
        }
        Rect box = QaGame.ScreenRect(scanner.gameObject) ?? default;
        var rows = new List<string>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || !(QaGame.ScreenRect(r.gameObject) is Rect rr) || !rr.Overlaps(box))
                continue;
            Material m = r.sharedMaterial;
            rows.Add(string.Format(CultureInfo.InvariantCulture, "{0} [{1}] mat {2} shader {3} queue {4} layer {5} box x {6:0}..{7:0} y {8:0}..{9:0} wy {10:0.0000}..{11:0.0000}",
                QaGame.Where(r.gameObject), r.GetType().Name, m != null ? m.name : "-", m != null ? m.shader.name : "-", m != null ? m.renderQueue : -1, r.gameObject.layer,
                rr.xMin, rr.xMax, rr.yMin, rr.yMax, r.bounds.min.y, r.bounds.max.y));
        }
        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        runner.Assert(id, "SCANNER-TOP-VIEW", true, string.Format(CultureInfo.InvariantCulture, "scanner box x {0:0}..{1:0} y {2:0}..{3:0}, {4} renderers", box.xMin, box.xMax, box.yMin, box.yMax, rows.Count), string.Join(" | ", rows));
    }
}
#endif

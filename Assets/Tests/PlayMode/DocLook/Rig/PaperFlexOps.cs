#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Rig op of task paper-flex (audit item documents-20, Saleh: "make documents behave like paper, not like cardboard").
/// <c>paperFlex</c>: presses the largest sheet in view (a paper of PaperKind.Sheet: not a card, not the passport) near
/// its near edge, drags it to (<c>x2</c>, <c>y2</c>) (screen shares, y from the bottom; default the middle) and holds it still, takes the still <c>&lt;name&gt;_held</c>, lets go and counts the seconds
/// (the game's unscaled clock) until it lies flat. It reads DeskDocument.Deflection, the bend DocumentCel draws on the
/// worn solid, from its nearest to its farthest corner (mm, the paper's own frame), and writes every frame to
/// paperflex.tsv. Asserts <c>paperFlex.&lt;name&gt;.held</c> (8 mm or more while held), <c>.settle</c> (flat in 0.4 s
/// or less after the release) and <c>.flat</c> (0 mm after the settle).
/// </summary>
public static class PaperFlexOps
{
    private const string Owner = "PAPER-FLEX";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("paperFlex", FlexOp);

    private static IEnumerator FlexOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = string.IsNullOrEmpty(step.name) ? "sheet" : step.name;
        string id = "paperFlex." + name;
        yield return QaGame.UntilCameraStill(10f);
        DeskDocument paper = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Kind == PaperKind.Sheet && p.Sheet != null && !p.IsDocked && !p.IsSliding && p.FaceDrawn && (paper == null || p.Size.x * p.Size.y > paper.Size.x * paper.Size.y))
                paper = p;
        Rect? box = paper != null ? QaGame.ScreenRect(paper.Sheet.gameObject) : null;
        if (box == null)
        {
            runner.Assert(id + ".held", Owner, false, "no sheet in view", "a sheet lies on the desk or the counter");
            yield break;
        }
        Rect r = box.Value;
        Vector2 press = new Vector2(r.center.x, r.yMin + r.height * 0.3f), to = new Vector2(Screen.width * (step.x2 > 0f ? step.x2 : 0.5f), Screen.height * (step.y2 > 0f ? step.y2 : 0.5f));
        DeskDraggable drag = paper.GetComponentInChildren<DeskDraggable>();
        string tsv = Path.Combine(runner.OutDir, "paperflex.tsv");
        string Row(string phase, float t) => string.Join("\t", name, Screen.width + "x" + Screen.height, paper.Frame, phase, t.ToString("0.000", CultureInfo.InvariantCulture),
                                                         (paper.Deflection * 1000f).ToString("0.00", CultureInfo.InvariantCulture), drag != null && drag.IsDragging) + System.Environment.NewLine;
        runner.Input.Set(press, false);
        yield return QaGame.Frames(2);
        runner.Input.Set(press, true);
        yield return QaGame.Frames(3);
        yield return runner.Input.MoveTo(to, 20);
        float held = 0f, clock = 0f;
        for (int i = 0; i < 20; i++)
        {
            yield return null;
            clock += Time.unscaledDeltaTime;
            held = Mathf.Max(held, paper.Deflection);
            File.AppendAllText(tsv, Row("held", clock));
        }
        bool grabbed = drag != null && drag.IsDragging;
        runner.Recorder.Still(Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(name)}_held_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        float atStill = paper.Deflection;
        runner.Input.Set(to, false);
        float settle = 0f, atRelease = -1f;
        for (int i = 0; i < 120; i++)
        {
            yield return null;
            settle += Time.unscaledDeltaTime;
            if (atRelease < 0f)
                atRelease = paper.Deflection;
            File.AppendAllText(tsv, Row("released", settle));
            if (paper.Deflection <= 0f)
                break;
        }
        yield return QaGame.Frames(30);
        float rest = paper.Deflection;
        string measured = $"sheet #{paper.Index} ({paper.Frame}, {paper.Zone}) grabbed {grabbed}: held {held * 1000f:0.0} mm, at the still {atStill * 1000f:0.0} mm, the frame after the release {atRelease * 1000f:0.0} mm, flat {settle:0.000} s after the release, {rest * 1000f:0.0} mm at rest";
        runner.Assert(id + ".held", Owner, grabbed && held >= 0.008f, measured, "a held sheet droops 8 mm or more (documents-20)");
        runner.Assert(id + ".settle", Owner, settle <= 0.4f, measured, "flat again 0.4 s or less after the release");
        runner.Assert(id + ".flat", Owner, rest <= 0f, measured, "0 mm after the settle");
    }
}
#endif

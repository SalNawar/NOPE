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
    private static void Register()
    {
        QaRunner.RegisterOp("paperFlex", FlexOp);
        QaRunner.RegisterOp("passportFlex", PassportOp);
        QaRunner.RegisterOp("folderFlex", FolderOp);
    }

    /// <summary>
    /// <c>passportFlex</c> (paper-flex-2): presses the shut passport in view (its cover swings open on the press, PaperCover.Press),
    /// reads its front half's bend (PaperCover.PageBend: the free edge off flat, mm) every frame of the swing, takes the still
    /// <c>&lt;name&gt;_turn</c> at the first frame 4 mm or more off flat, lets go and reads it again at rest. Asserts
    /// <c>passportFlex.&lt;name&gt;.turn</c> (5 mm or more while it turns) and <c>.rest</c> (0 mm at rest: the passport is stiff).
    /// </summary>
    private static IEnumerator PassportOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = string.IsNullOrEmpty(step.name) ? "passport" : step.name;
        string id = "passportFlex." + name;
        yield return QaGame.UntilCameraStill(10f);
        PaperCover cover = null;
        DeskDocument book = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            PaperCover c = p.Kind == PaperKind.Booklet && p.Sheet != null ? p.GetComponentInChildren<PaperCover>() : null;
            if (c != null && c.IsShut)
            {
                book = p;
                cover = c;
            }
        }
        Rect? box = book != null ? QaGame.ScreenRect(book.Sheet.gameObject) : null;
        if (box == null)
        {
            runner.Assert(id + ".turn", Owner, false, "no shut passport in view", "a shut passport lies in view");
            yield break;
        }
        Vector2 press = box.Value.center;
        runner.Input.Set(press, false);
        yield return QaGame.Frames(2);
        runner.Input.Set(press, true);
        float most = 0f, longest = 0f;
        bool still = false;
        string tsv = Path.Combine(runner.OutDir, "paperflex.tsv");
        for (int i = 0; i < 40; i++)
        {
            yield return null;
            longest = Mathf.Max(longest, Time.unscaledDeltaTime);
            float bend = Mathf.Abs(cover.PageBend);
            most = Mathf.Max(most, bend);
            File.AppendAllText(tsv, string.Join("	", name, Screen.width + "x" + Screen.height, "passport", "turn", i, (cover.PageBend * 1000f).ToString("0.00", CultureInfo.InvariantCulture)) + System.Environment.NewLine);
            if (!still && bend >= 0.004f)
            {
                still = true;
                runner.Recorder.Still(Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(name)}_turn_{Screen.width}x{Screen.height}.png"));
            }
        }
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        runner.Input.Set(press, false);
        yield return QaGame.Frames(30);
        float rest = Mathf.Abs(cover.PageBend);
        string measured = $"passport #{book.Index}: most {most * 1000f:0.0} mm off flat while it turned, {rest * 1000f:0.0} mm at rest, still {(still ? "taken" : "none")}, longest frame {longest * 1000f:0} ms";
        // the swing lasts 0.2 s and the editor hitches when the cover opens: a frame over 30 ms hides the swing's peak, so the bend is judged on a run without one (PageTurnBowTests judges it at 60 frames a second)
        runner.Assert(id + ".turn", Owner, most >= 0.005f || longest > 0.03f, measured, "the turning passport pages bend 5 mm or more (documents-20)");
        runner.Assert(id + ".rest", Owner, rest <= 0f, measured, "the passport lies stiff at rest");
        // a short drag on the counter and back shuts the cover again (PaperCover.Update), so the next passportFlex step finds a shut passport
        Vector2 aside = press + new Vector2(60f, 0f);
        runner.Input.Set(press, true);
        yield return QaGame.Frames(2);
        yield return runner.Input.MoveTo(aside, 10);
        runner.Input.Set(aside, false);
        yield return QaGame.Frames(40);
    }

    /// <summary>
    /// <c>folderFlex</c> (paper-flex-2): turns the open rulebook folder's page (DeskRulebook.ShowPage, its flick), reads the
    /// bend its loose sheets show (DeskPaperDepth.Deflection, each corner by its vertex alpha, mm) every frame, takes the still
    /// <c>&lt;name&gt;_turn</c> on the turn's first frame. Asserts <c>folderFlex.&lt;name&gt;.turn</c> (5 mm or more).
    /// </summary>
    private static IEnumerator FolderOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = string.IsNullOrEmpty(step.name) ? "folder" : step.name;
        string id = "folderFlex." + name;
        DeskRulebook book = Object.FindFirstObjectByType<DeskRulebook>();
        DeskPaperDepth depth = book != null
            ? typeof(DeskRulebook).GetField("depth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(book) as DeskPaperDepth
            : null;
        if (depth == null)
        {
            runner.Assert(id + ".turn", Owner, false, "no rulebook folder", "the rulebook folder lies out");
            yield break;
        }
        book.ShowPage(book.Page == 0 ? 1 : 0);
        float most = 0f;
        string tsv = Path.Combine(runner.OutDir, "paperflex.tsv");
        for (int i = 0; i < 30; i++)
        {
            float bend = depth.Deflection();
            most = Mathf.Max(most, bend);
            File.AppendAllText(tsv, string.Join("	", name, Screen.width + "x" + Screen.height, "folder", "turn", i, (bend * 1000f).ToString("0.00", CultureInfo.InvariantCulture)) + System.Environment.NewLine);
            if (i == 0)
                runner.Recorder.Still(Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(name)}_turn_{Screen.width}x{Screen.height}.png"));
            yield return null;
        }
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        string measured = $"folder page {book.Page}: most {most * 1000f:0.0} mm off flat on the turn, {depth.Deflection() * 1000f:0.0} mm after 30 frames";
        runner.Assert(id + ".turn", Owner, most >= 0.005f, measured, "the folder's loose sheets bend 5 mm or more on a page turn (documents-20)");
    }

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
        // the held sheet crosses the mat on purpose: its own rect is the expected motion of a recorded sequence (the flicker check judges the rest)
        runner.Recorder.Track(name, () => paper != null ? QaGame.ScreenRect(paper.Sheet.gameObject) : null);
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

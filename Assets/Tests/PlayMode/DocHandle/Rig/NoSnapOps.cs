#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// NO-SNAP's rig ops (audit items documents-28 and desk-interaction-44: "you
/// drop it in one place it snaps to another"). <c>lieMark</c> notes where the
/// <c>target</c> (a paper "paper:N", "Rulebook", any object) lies now, under
/// the step's <c>name</c>; <c>lieCheck</c> asserts <c>noSnap.&lt;name&gt;</c>:
/// after <c>n</c> frames (default 45) it lies at most <c>f</c> px at 1080p
/// (default 8) from its mark, both places through the pointer camera of the
/// check (so a view change between them moves neither). The measured text
/// gives the move in px and in millimetres, so a move kept by design (the
/// make-room slide of D68) shows its size with a large <c>f</c>.
/// </summary>
public static class NoSnapOps
{
    private static readonly Dictionary<string, Vector3> Marks = new Dictionary<string, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("lieMark", MarkOp);
        QaRunner.RegisterOp("lieCheck", CheckOp);
        QaRunner.RegisterOp("resultShown", ResultShownOp);
    }

    /// <summary>
    /// <c>resultShown</c> (text = "shown" or "gone", name; small-rests-2, audit desk-interaction-34): asserts <c>result.&lt;name&gt;</c>:
    /// the office compare strip (the bar and its line's alpha) and the desk's result line are all shown, or all gone (the strip hidden or
    /// transparent, the board's line cleared). The strip and the line leave 1 s (then fade) after the
    /// result shows (MotionTuningSO.resultHoldSeconds).
    /// </summary>
    private static IEnumerator ResultShownOp(QaRunner runner, QaStep step)
    {
        yield return QaGame.Frames(2);
        CompareController compare = QaGame.Find<CompareController>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        GameObject bar = compare != null ? QaGame.Field(compare, "officeBar") as GameObject : null;
        TMP_Text text = compare != null ? QaGame.Field(compare, "officeText") as TMP_Text : null;
        CanvasGroup group = bar != null ? bar.GetComponent<CanvasGroup>() : null;
        float stripAlpha = bar != null && bar.activeInHierarchy && text != null && text.text.Length > 0 ? (group != null ? group.alpha : 1f) : 0f;
        bool line = board != null && board.Line.a != null;
        int logged = board != null ? board.Log.Count : 0;
        bool wantShown = !string.Equals(step.text, "gone", StringComparison.OrdinalIgnoreCase);
        bool ok = wantShown ? stripAlpha > 0.99f && line : stripAlpha <= 0f && !line;
        runner.Assert("result." + QaRunner.Safe(step.name ?? step.text), "SMALL-RESTS", ok,
            $"{(wantShown ? "expected shown" : "expected gone")}: strip alpha {stripAlpha:0.00} ('{(text != null ? text.text : string.Empty)}'), desk line {(line ? "drawn" : "cleared")}, findings logged {logged}",
            "the strip and the desk line leave by themselves 1.25 s after the result; a finding stays in the log (the count is reported)");
    }

    private static string Key(QaStep step) => QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "thing" : step.name);

    private static IEnumerator MarkOp(QaRunner runner, QaStep step)
    {
        yield return null;
        GameObject go = QaGame.GameObjectAt(step.target);
        Marks[Key(step)] = go.transform.position;
    }

    private static IEnumerator CheckOp(QaRunner runner, QaStep step)
    {
        string name = Key(step);
        yield return QaGame.Frames(step.n > 0 ? step.n : 45);
        GameObject go = QaGame.GameObjectAt(step.target);
        Camera camera = QaGame.PointerCamera();
        if (!Marks.TryGetValue(name, out Vector3 was) || camera == null)
        {
            runner.Assert("noSnap." + name, "NO-SNAP", false, "no mark or no camera", "lieCheck needs a lieMark of the same name.");
            yield break;
        }
        Vector3 a = camera.WorldToScreenPoint(was), b = camera.WorldToScreenPoint(go.transform.position);
        float px = QaCameraMoves.To1080(((Vector2)a - (Vector2)b).magnitude, Screen.height);
        float mm = (go.transform.position - was).magnitude * 1000f;
        float limit = step.f > 0f ? step.f : 8f;
        runner.Assert("noSnap." + name, "NO-SNAP", px <= limit, $"{px:0.0} px ({mm:0} mm) from the mark (max {limit:0.#} px)", $"{go.name} at {go.transform.position} was marked at {was}");
    }
}
#endif

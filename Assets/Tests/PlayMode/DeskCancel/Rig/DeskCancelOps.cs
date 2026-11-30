#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// desk_cancel_all (audit desk-interaction-33): <c>deskCancel</c> (text = paper, stamp or match, name) holds one desk action with the left
/// button down, backs out with a right click (the left button still down) and asserts <c>cancel.&lt;text&gt;</c>: the action was held
/// before the right click and is let go, back at its rest, within 0.5 s after it. The match leg also takes the still <c>&lt;name&gt;</c>
/// while the value is held, and asserts <c>cancel.all</c> once the three legs are in (it runs last).
/// </summary>
public static class DeskCancelOps
{
    private const string Owner = "desk-interaction-33";
    private const float Within = 0.5f;
    private static bool _paper, _stamp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("deskCancel", Op);

    private static IEnumerator Op(QaRunner r, QaStep s)
    {
        string leg = (s.text ?? string.Empty).Trim().ToLowerInvariant();
        DeskStampTray tray = QaGame.Find<DeskStampTray>();
        DeskDocument paper = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (tray != null && p.isActiveAndEnabled && p.Index == tray.Passport)
                paper = p;
        Vector2? from = null, to = null;
        if (paper != null)
        {
            Vector2? at = QaGame.ScreenPoint(paper.Sheet.gameObject);
            if (leg == "stamp" && tray != null)
            {
                from = QaGame.ScreenPoint(((Clickable)QaGame.Field(tray, "approvedStamp")).gameObject);
                to = at;
            }
            else if (leg == "paper" && at is Vector2 a)
            {
                from = a;
                to = a + new Vector2(Screen.width * 0.12f, 0f);
            }
            else if (leg == "match")
            {
                // Inspect mode lifts the paper under the pointer to read; the box is pressed where the lifted paper shows it.
                if (at is Vector2 over)
                    yield return r.Input.MoveTo(over, 8);
                for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end && (float)QaGame.Field(paper, "_readNow") < 1f;)
                    yield return null;
                yield return QaGame.Frames(15);
                Transform box = System.Array.Find(paper.Sheet.GetComponentsInChildren<Transform>(false), t => t.name == "Slot_0");
                Camera cam = QaGame.PointerCamera();
                if (box != null && cam != null)
                    from = to = (Vector2)cam.WorldToScreenPoint(box.position);
            }
        }
        if (from == null || to == null)
        {
            r.Assert("cancel." + leg, Owner, false, "no " + leg + " to hold", "the passport lies on the desk");
            yield break;
        }

        if (leg == "match")
            yield return r.Input.MoveTo(to.Value, 8);
        else
            yield return r.Input.MoveTo(from.Value, 8);
        yield return QaGame.Frames(10);
        CompareController compare = QaGame.Find<CompareController>();
        Vector3 rest = paper.transform.position;
        r.Input.Set(from.Value, true);
        yield return QaGame.Frames(3);
        foreach (Vector2 point in QaPaths.Move(from.Value, to.Value, 12))
        {
            r.Input.Set(point, true);
            yield return null;
        }
        yield return QaGame.Frames(5);
        bool held = leg == "paper" ? HoldRegistry.Desk.IsHolding : leg == "stamp" ? tray.IsCarrying : compare != null && compare.Holding;
        if (leg == "match")
        {
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{QaRunner.Safe(s.name)}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
        }

        InputSystem.QueueStateEvent(r.Input.Mouse, new MouseState { position = to.Value }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
        float start = Time.unscaledTime;
        bool back = false;
        while (!back && Time.unscaledTime - start <= Within)
        {
            yield return null;
            back = leg == "paper" ? !HoldRegistry.Desk.IsHolding && (paper.transform.position - rest).magnitude < 0.003f
                : leg == "stamp" ? !tray.IsCarrying && !tray.IsMoving
                : !compare.Holding;
        }
        float took = Time.unscaledTime - start;
        r.Input.Set(to.Value, false);
        yield return QaGame.Frames(20);

        bool ok = held && back;
        r.Assert("cancel." + leg, Owner, ok, $"held before the right click {held}; back at rest {back} after {took:0.00} s", $"{leg}: limit {Within} s");
        _paper = leg == "paper" ? ok : _paper;
        _stamp = leg == "stamp" ? ok : _stamp;
        if (leg == "match")
            r.Assert("cancel.all", Owner, _paper && _stamp && ok, $"paper {_paper}, stamp {_stamp}, match {ok}", "3 of 3 actions cancel within 0.5 s");
    }
}
#endif

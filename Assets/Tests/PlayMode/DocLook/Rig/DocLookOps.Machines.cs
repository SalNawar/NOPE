#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>
/// machines-desk-view's rig op (Saleh 2026-10-28, said twice: "flashlight and other machiences should only be usable on overhead camera"):
/// <c>machinePress</c> (text torch, scanner, reader, dater or babel; n 0 the office view, n 1 the desk view). It presses the machine's
/// visual centre with real pointer input. In the office view nothing may act (torch not held, no dater carried, no scan, no live click
/// box) and the view must go to the desk view, rack framing. In the desk view the view must stay, and the torch and a dater must act
/// (held, carried), the others must have a live click box. In the desk view it also takes a still while the machine is in use (<c>_in_use_</c>). Asserts <c>machinePress.&lt;machine&gt;.&lt;name&gt;</c>.
/// </summary>
public static partial class DocLookOps
{
    private static void RegisterMachines()
    {
        QaRunner.RegisterOp("machinePress", MachinePressOp);
        QaRunner.RegisterOp("babelTune", BabelTuneOp);
    }

    private static GameObject MachineObject(string machine)
    {
        switch ((machine ?? string.Empty).ToLowerInvariant())
        {
            case "torch": return QaGame.Find<UvTorch>()?.gameObject;
            case "scanner": return QaGame.Find<DeskScanner>()?.gameObject;
            case "reader": return QaGame.Find<ChipReader>()?.gameObject;
            case "babel": return QaGame.Find<BabelRack>()?.gameObject;
            case "dater":
                foreach (DeskDraggable d in Object.FindObjectsByType<DeskDraggable>(FindObjectsInactive.Exclude))
                    if (d.GetComponent<DeskDocument>() == null && IsUnder(d.transform, "StampRack"))
                        return d.gameObject;
                return null;
            default: return null;
        }
    }

    private static IEnumerator MachinePressOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string machine = step.text;
        bool desk = step.n != 0;
        string id = $"machinePress.{machine}.{(string.IsNullOrEmpty(step.name) ? (desk ? "desk" : "office") : step.name)}";
        DeskView view = QaGame.Find<DeskView>();
        DeskStampTray tray = QaGame.Find<DeskStampTray>();
        GameObject go = MachineObject(machine);
        var wrong = new List<string>();
        var detail = new List<string>();
        yield return QaGame.UntilCameraStill(10f);
        Vector2? centre = go != null ? QaGame.ScreenPoint(go) : null;
        if (!desk && view != null && !view.IsOn && centre == null && go != null && go.GetComponent<DeskDraggable>() != null)
        {
            // stamp-drawer (desk-interaction-23): the closed drawer rests out of frame in the office view, so a player has no dater to press there.
            runner.Assert(id, "MACHINES-DESK-VIEW", true, $"{machine}: out of frame in the office view (the stamp drawer is closed)", "a dater cannot act in the office view");
            yield break;
        }
        if (view == null || go == null || centre == null)
        {
            runner.Assert(id, "MACHINES-DESK-VIEW", false, "no view, machine or screen point", $"{machine}: object {go != null}, point {centre != null}");
            yield break;
        }
        Vector2 at = centre.Value;
        if (view.IsOn != desk)
            wrong.Add($"the view is {(view.IsOn ? "desk" : "office")}, wanted {(desk ? "desk" : "office")}");
        yield return runner.Input.MoveTo(at, 3);
        GameObject hit = QaGame.TopAt(at);
        bool onMachine = hit != null && hit.transform.IsChildOf(go.transform);
        detail.Add($"{go.name} centre ({at.x:0},{at.y:0}), the press hits {(hit != null ? QaGame.Where(hit) : "nothing")}");
        if (!onMachine)
            wrong.Add("the press does not land on the machine");
        // before the press: the view change turns the boxes live. The machines' own boxes (DeskTools) and the daters' (DeskStampTray._acts) are the ones the rule governs.
        List<string> liveBoxes = go.GetComponentsInChildren<Clickable>(false).Where(c => c.enabled && c.Interactable).Select(c => c.name).ToList();
        bool live = go.GetComponent<DeskDraggable>() != null ? tray != null && (bool)QaGame.Field(tray, "_acts") : DeskTools.Live;
        UvTorch torch = go.GetComponent<UvTorch>();
        int acted = 0;
        bool snapped = false;
        void Snap() // desk view: one still while the machine is in use (lamp, lift, slam), never after it came to rest
        {
            if (!desk || snapped || runner.Recorder.StillPending)
                return;
            snapped = true;
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_in_use_{Screen.width}x{Screen.height}.png"));
        }
        void Watch()
        {
            if (acted > 0)
                Snap();
            if (torch != null && torch.Held)
                acted++;
            else if (go.GetComponent<DeskDraggable>() != null && tray != null && QaGame.Field(tray, "_carried") != null)
                acted++;
            else if (go.GetComponent<DeskScanner>() != null && (bool)QaGame.Field(go.GetComponent<DeskScanner>(), "_scanning"))
                acted++;
        }
        if (torch != null || go.GetComponent<DeskDraggable>() != null) // a player drags these; the press must act, or ask for the desk view, before the drag
        {
            QaPath path = QaPaths.Drag(QaPathKind.Plain, at, at + new Vector2(0f, -140f), new Vector2(Screen.width, Screen.height));
            yield return runner.Input.Play(path, _ => Watch());
        }
        else
        {
            yield return runner.Input.Play(QaPaths.Click(at), _ => Watch());
            for (int i = 0; i < 30; i++)
            {
                yield return null;
                Watch();
                if (i == 6)
                    Snap();
            }
        }
        if (!desk)
        {
            yield return QaGame.Until(() => view.IsOn, 2f, "the press takes the view down");
            yield return QaGame.UntilCameraStill(10f);
        }
        detail.Add($"acted {acted} frames; machines live before the press {live} (interactable boxes then: {string.Join(",", liveBoxes)}); the view {(view.IsOn ? "is" : "is not")} the desk view, rack framing {view.RackFraming}");
        if (!desk)
        {
            if (acted > 0 || live)
                wrong.Add($"the machine acted in the office view ({acted} frames, live before the press {live})");
            if (!view.IsOn || !view.RackFraming)
                wrong.Add("the press did not take the view to the desk view's rack framing");
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        }
        else
        {
            bool needsAct = torch != null || go.GetComponent<DeskDraggable>() != null;
            if (!view.IsOn)
                wrong.Add("the press left the desk view");
            if (needsAct ? acted == 0 : !live)
                wrong.Add(needsAct ? "the machine did not act in the desk view" : "the machines were not live in the desk view");
        }
        yield return Pause(0.5f);
        runner.Assert(id, "MACHINES-DESK-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>
    /// <c>babelTune</c> (desk-interaction-63; the desk view, a traveller at the desk). Presses each tuner lever of the BABEL rack with real
    /// pointer input: the lever must be on screen with its click box on top, and a press must flip its bit (<c>babelTune.&lt;name&gt;.lever</c>).
    /// Then it sets the combination of the first seated bay with the levers: the bay locks; one more flip gives static (<c>babelTune.&lt;name&gt;.lock</c>).
    /// A still shows the locked rack.
    /// </summary>
    private static IEnumerator BabelTuneOp(QaRunner runner, QaStep step)
    {
        yield return null;
        BabelRack rack = QaGame.Find<BabelRack>();
        var levers = rack != null ? QaGame.Field(rack, "levers") as Transform[] : null;
        var owned = rack != null ? QaGame.Field(rack, "_owned") as bool[] : null;
        string id = $"babelTune.{step.name}";
        if (levers == null || owned == null || levers.Length != BabelTuner.Switches)
        {
            runner.Assert(id + ".lever", "BABEL-TUNER", false, "no rack or levers", $"rack {rack != null}, levers {levers?.Length}");
            yield break;
        }
        yield return QaGame.UntilCameraStill(10f);
        var wrong = new List<string>();
        var detail = new List<string>();
        for (int i = 0; i < levers.Length; i++)
        {
            Vector2? p = QaGame.ScreenPoint(levers[i].Find("Stick").gameObject);
            bool onScreen = p != null && p.Value.x > 0f && p.Value.y > 0f && p.Value.x < Screen.width && p.Value.y < Screen.height;
            GameObject hit = onScreen ? QaGame.TopAt(p.Value) : null;
            detail.Add($"lever {i} world {levers[i].position:F3}, rack {rack.transform.position:F3} euler {rack.transform.eulerAngles:F0}, at {(p != null ? $"({p.Value.x:0},{p.Value.y:0})" : "none")} hit {(hit != null ? QaGame.Where(hit) : "nothing")}");
            if (!onScreen || hit == null || !hit.name.StartsWith("LeverClick_"))
            {
                wrong.Add($"lever {i} is not pressable on screen");
                continue;
            }
            int before = rack.Bits;
            yield return runner.Input.MoveTo(p.Value, 3);
            yield return runner.Input.Play(QaPaths.Click(p.Value));
            yield return Pause(0.3f);
            if ((rack.Bits ^ before) != 1 << i)
                wrong.Add($"lever {i}: bits {before} to {rack.Bits}");
        }
        runner.Assert(id + ".lever", "BABEL-TUNER", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
        wrong.Clear();
        int bay = System.Array.IndexOf(owned, true);
        if (bay < 0)
        {
            runner.Assert(id + ".lock", "BABEL-TUNER", false, "no seated cartridge", "owned bays none");
            yield break;
        }
        int goal = rack.Combination(bay);
        for (int i = 0; i < levers.Length; i++)
            if ((rack.Bits >> i & 1) != (goal >> i & 1))
                rack.Flip(i); // the presses above proved the click path; this sets the rest
        yield return Pause(1.0f);
        if (rack.Locked != bay)
            wrong.Add($"bay {bay} with combination {goal} is not locked (bits {rack.Bits}, locked {rack.Locked})");
        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_locked_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        rack.Flip(0);
        if (rack.Locked >= 0)
            wrong.Add($"one more flip still locks bay {rack.Locked}");
        runner.Assert(id + ".lock", "BABEL-TUNER", wrong.Count == 0, $"bay {bay}, combination {goal}, {wrong.Count} wrong", wrong.Count > 0 ? string.Join("; ", wrong) : "locked, then static");
    }
}
#endif

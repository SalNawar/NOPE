#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// The rig ops of the day_play scenarios (qa-all-days, 2026-12-01): each day played from its briefing to the next
/// day's briefing, every traveller by real input (tools/qa/gen_day_play.py writes the scenarios).
/// <list type="bullet">
/// <item><c>dayGate</c> (name; text = the phase; n; f = timeout, default 60 s, at most 120 s): waits for the phase and
/// asserts <c>dayplay.&lt;name&gt;</c>. On a timeout the step fails with the name in its note, so a soft lock reads as a
/// red step with a clear name. Phases: <c>briefing</c> (the office shows day n's briefing), <c>shift</c> (the briefing
/// closed), <c>traveller</c> (a traveller stands at the desk), <c>caseDone</c> (today's ledger holds n verdicts),
/// <c>results</c> (the shift report shows), <c>home</c> (HomeScene is loaded), <c>ending</c> (TitleScene is loaded after
/// the last day).</item>
/// <item><c>boardServe</c> (name; n = the most calls, default 3): while a call waits and a dial is free, the call is
/// patched on that dial by SWITCHBOARD's own ops (boardOpen, boardDial call and callEra, boardCells, boardMaster), then
/// Escape back to the desk. Asserts <c>dayplay.board.&lt;name&gt;</c> (every waiting call found a free dial and its
/// patch committed); a failed patch is red there and the run goes on, so one board fault never hides the rest of the
/// day.</item>
/// </list>
/// </summary>
public static class DayPlayOps
{
    private const string Owner = "qa-all-days";

    /// <summary>The longest any gate waits (seconds): the brief's 120 s.</summary>
    private const float MaxWait = 120f;

    /// <summary>Registers the ops before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("dayGate", Gate);
        QaRunner.RegisterOp("boardServe", Serve);
    }

    private static IEnumerator Gate(QaRunner r, QaStep s)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(s.name) ? s.text : s.name);
        float timeout = Mathf.Min(MaxWait, s.f > 0f ? s.f : 60f);
        Func<bool> holds = Phase(s.text, s.n);
        float end = Time.realtimeSinceStartup + timeout;
        while (!holds() && Time.realtimeSinceStartup < end)
            yield return null;
        bool pass = holds();
        string measured = $"day {QaGame.Day()}, verdicts {Verdicts()}, traveller at desk {QaGame.TravellerAtDesk()}, scene {SceneManager.GetActiveScene().name}";
        r.Assert("dayplay." + name, Owner, pass, measured, $"phase {s.text} (n {s.n}) within {timeout:0} s");
        if (!pass)
            throw new TimeoutException($"{name}: phase {s.text} (n {s.n}) did not come within {timeout:0} s ({measured})");
    }

    /// <summary>The condition of <paramref name="phase"/> (see the class summary).</summary>
    private static Func<bool> Phase(string phase, int n)
    {
        switch ((phase ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "briefing": return () => QaGame.OfficeLoaded() && QaGame.Day() == n && QaGame.BriefingShown() && !SceneTransit.Changing;
            case "shift": return () => !QaGame.BriefingShown();
            case "traveller": return QaGame.TravellerAtDesk;
            case "casedone": return () => Verdicts() >= n;
            case "results": return () => QaGame.IsShown(QaGame.Member("DayFlowUIController.resultsPanel"));
            case "home": return () => SceneManager.GetSceneByName("HomeScene").isLoaded;
            case "ending": return () => SceneManager.GetSceneByName("TitleScene").isLoaded;
            default: throw new ArgumentException($"dayGate: unknown phase '{phase}'.");
        }
    }

    /// <summary>Today's verdicts so far (the running office's ledger), -1 outside a shift.</summary>
    private static int Verdicts() => GameManager.Current != null && GameManager.Current.Ledger != null ? GameManager.Current.Ledger.verdicts.Count : -1;

    /// <summary>The longest a player waits for a dial or cells to come free (seconds): a route calibrates 20 s, then sends.</summary>
    private const float ResourceWait = 60f;

    private static IEnumerator Serve(QaRunner r, QaStep s)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "board" : s.name);
        SwitchboardView view = SwitchboardView.Current;
        Switchboard board = view != null ? view.Board : null;
        if (board == null || !SwitchboardRig.NextCall(board, out _))
        {
            r.Assert("dayplay.board." + name, Owner, true, board == null ? "no board today" : "no call waits unrouted", "nothing to patch");
            yield break;
        }
        string fault = null;
        int served = 0;
        for (int k = 0; k < (s.n > 0 ? s.n : 3) && fault == null && SwitchboardRig.NextCall(board, out _); k++)
        {
            // A player waits for a spent dial (its route sent everyone), takes its cells home and resets it; a call held by a dial waits for that dial.
            int dial = -1;
            for (float end = Time.realtimeSinceStartup + ResourceWait; dial < 0 && Time.realtimeSinceStartup < end;)
            {
                yield return Tidy(r, board, $"{name}_{k + 1}");
                dial = FreeDial(board);
                if (dial < 0)
                    yield return QaGame.Frames(30);
            }
            if (dial < 0)
            {
                fault = $"{board.WaitingTotal} call(s) wait and no dial is free after {ResourceWait:0} s";
                break;
            }
            yield return QaRunner.Guard(Patch(r, board, dial, $"{name}_{k + 1}"), e => fault = $"dial {dial}: {e.GetType().Name}: {e.Message}");
            if (fault == null && board.Modules[dial].State != SwitchModuleState.Committed && board.Modules[dial].State != SwitchModuleState.Open)
                fault = $"dial {dial} is {board.Modules[dial].State} after MASTER";
            if (fault == null)
                served++;
        }
        if (view.IsOpen)
            yield return r.Input.Tap(Key.Escape);
        yield return QaGame.Frames(10);
        r.Assert("dayplay.board." + name, Owner, fault == null, $"{served} patched ({_pulls} MASTER pull(s) for the last), {board.WaitingTotal} still waiting (routes held by a dial wait for it)", fault ?? "every waiting call not held by a dial patched on a free dial");
    }

    /// <summary>Every spent dial (open, its route sent everyone): its cells go home to the rack and its ring is reset.</summary>
    private static IEnumerator Tidy(QaRunner r, Switchboard board, string name)
    {
        for (int i = 0; i < board.Modules.Count; i++)
        {
            SwitchModule m = board.Modules[i];
            if (m.State != SwitchModuleState.Open || board.Waiting(m.Route) > 0)
                continue;
            yield return Op(r, new QaStep { op = "boardOpen" });
            for (int c = m.Cells; c > 0; c--)
                yield return Op(r, new QaStep { op = "boardCellOut", n = i, name = $"{name}_d{i}_{c}" });
            yield return Op(r, new QaStep { op = "boardDial", n = i, text = "reset", f = 0.9f, name = $"{name}_d{i}_reset" });
        }
    }

    /// <summary>The first dial in service with both cords stowed, or -1.</summary>
    private static int FreeDial(Switchboard board)
    {
        for (int i = 0; i < board.Modules.Count; i++)
            if (board.Modules[i].State == SwitchModuleState.Free)
                return i;
        return -1;
    }

    /// <summary>One call on dial <paramref name="dial"/> by SWITCHBOARD's ops, as e2e_run patches its calls.</summary>
    private static IEnumerator Patch(QaRunner r, Switchboard board, int dial, string name)
    {
        SwitchModule m = board.Modules[dial];
        yield return Op(r, new QaStep { op = "boardOpen" });
        yield return Op(r, new QaStep { op = "boardDial", n = dial, text = "call", f = 0.9f, name = name + "_place" });
        yield return Op(r, new QaStep { op = "boardDial", n = dial, text = "callEra", f = 0.9f, name = name + "_era" });
        // the cells: the rack may hold fewer than the era's bars while other routes calibrate; a player waits for them to send
        SwitchboardView view = SwitchboardView.Current;
        for (float end = Time.realtimeSinceStartup + ResourceWait; view.CellsInRack() < m.Need - m.Cells && Time.realtimeSinceStartup < end;)
        {
            yield return Tidy(r, board, name);
            yield return QaGame.Frames(30);
        }
        yield return Op(r, new QaStep { op = "boardCells", n = dial, name = name });
        // MASTER's breaker trips open when a new patch waits and its lever swings back: a player pulls it once it rests, and pulls again when it did not take
        for (int pull = 1; pull <= 3; pull++)
        {
            for (float end = Time.realtimeSinceStartup + 10f; (board.BreakerClosed || view.MasterSwing > 0.05f) && Time.realtimeSinceStartup < end;)
                yield return QaGame.Frames(5);
            yield return QaGame.Frames(10);
            _pulls = pull;
            Debug.Log($"[QA-2NDMASTER] {name} dial {dial} pull {pull}: state {m.State} need {board.Need(dial)} patched {m.Patched} powered {m.Powered} cells {m.Cells}/{m.Need} pending {board.MasterPending} breaker {board.BreakerClosed} swing {view.MasterSwing:0.00} t {Time.realtimeSinceStartup:0.00}"); // TEMP
            if (name.Contains("_t2_")) // TEMP stills of the second patch
            {
                r.Recorder.Still(System.IO.Path.Combine(r.OutDir, "stills", $"{name}_p{pull}_a_before_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
            }
            yield return Op(r, new QaStep { op = "boardMaster", f = 1f });
            if (name.Contains("_t2_")) // TEMP
            {
                r.Recorder.Still(System.IO.Path.Combine(r.OutDir, "stills", $"{name}_p{pull}_b_after_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
                yield return QaGame.Frames(60);
                r.Recorder.Still(System.IO.Path.Combine(r.OutDir, "stills", $"{name}_p{pull}_c_later_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
            }
            Debug.Log($"[QA-2NDMASTER] {name} dial {dial} after pull {pull}: state {m.State} breaker {board.BreakerClosed}"); // TEMP
            if (m.State == SwitchModuleState.Committed || m.State == SwitchModuleState.Open)
                break;
        }
    }

    /// <summary>The pulls of MASTER the last patch took (1 when the first pull locked the route in).</summary>
    private static int _pulls;

    private static IEnumerator Op(QaRunner r, QaStep s) =>
        (QaRunner.TrackOp(s.op) ?? throw new InvalidOperationException($"boardServe: the op {s.op} is not registered."))(r, s);
}
#endif

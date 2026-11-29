#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ESC-BELL's QA op (feedback desk-interaction-62: "pause = the AVAILABLE sign off; a desk bell summons the next traveller and works only
/// while the sign is on; Esc opens the PC Settings"). <c>escBellState</c> (name, text, f): asserts <c>escBell.&lt;name&gt;</c> that the game
/// is in the state <c>text</c> lists, as space-separated <c>key=0|1</c> pairs: <c>sign</c> (the AVAILABLE sign is on), <c>traveller</c> (a
/// traveller stands at the desk), <c>settings</c> (Settings shows), <c>pc</c> (the PC frame is open), <c>desk</c> (the desk view is on); and
/// <c>clock=runs|held</c>, which waits f seconds and checks the shift clock moved or did not move over them.
/// </summary>
public static class EscBellOps
{
    private const string Owner = "ESC-BELL";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!QaRunner.IsKnownOp("escBellState"))
            QaRunner.RegisterOp("escBellState", State);
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    private static float Minute() => ShiftClockDriver.Live != null ? ShiftClockDriver.Live.MinuteOfDay : float.NaN;

    private static IEnumerator State(QaRunner runner, QaStep step)
    {
        yield return QaGame.Frames(3);
        GameManager game = GameManager.Current;
        OfficeViewController view = QaGame.Find<OfficeViewController>();
        DeskView desk = QaGame.Find<DeskView>();
        var live = new Dictionary<string, bool>
        {
            ["sign"] = game != null && game.Desk.IsAvailable,
            ["traveller"] = QaGame.TravellerAtDesk(),
            ["settings"] = PauseMenu.SettingsShowing,
            ["pc"] = view != null && view.Current == OfficeView.MonitorFocus,
            ["desk"] = desk != null && desk.IsOn,
        };
        var wrong = new List<string>();
        var shown = new List<string>();
        if (string.IsNullOrWhiteSpace(step.text))
            foreach (KeyValuePair<string, bool> kv in live)
                shown.Add($"{kv.Key}={(kv.Value ? 1 : 0)}");
        foreach (string pair in (step.text ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=');
            if (kv.Length != 2)
            {
                wrong.Add($"bad pair '{pair}'");
                continue;
            }
            if (kv[0] == "clock")
            {
                float before = Minute();
                float end = Time.realtimeSinceStartup + Mathf.Max(0.5f, step.f);
                while (Time.realtimeSinceStartup < end)
                    yield return null;
                float after = Minute();
                bool moved = !Mathf.Approximately(before, after);
                shown.Add($"clock {before:0.00} -> {after:0.00}");
                if (moved != (kv[1] == "runs"))
                    wrong.Add($"clock expected {kv[1]}, moved {moved}");
                continue;
            }
            if (!live.TryGetValue(kv[0], out bool value))
            {
                wrong.Add($"unknown key '{kv[0]}'");
                continue;
            }
            shown.Add($"{kv[0]}={(value ? 1 : 0)}");
            if (value != (kv[1] == "1"))
                wrong.Add($"{kv[0]} expected {kv[1]}, is {(value ? 1 : 0)}");
        }
        runner.Assert($"escBell.{step.name}", Owner, wrong.Count == 0, string.Join(", ", shown), wrong.Count == 0 ? "as expected" : string.Join("; ", wrong));
    }
}
#endif

#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The rig ops of the go_home scenarios (fix-go-home, 2026-12-02: "go home button not working (I used cheats)").
/// <list type="bullet">
/// <item><c>goHomeClick</c> (name; f = timeout, default 10 s; text <c>ending</c>: the title is the goal, not Home):
/// presses the shift report's GO HOME with the virtual mouse only, at the button's screen point, never by a call
/// into the game. Asserts <c>gohome.&lt;name&gt;.reached</c> (the button is the top raycast hit there) and
/// <c>gohome.&lt;name&gt;.home</c> (HomeScene loaded within the timeout). The desk's state at the click goes to the
/// log and the assertions' detail. A step whose Home never came fails, so a dead button stops the run red.</item>
/// <item><c>panelCheat</c> (name = the DevCheat; n, f, text = its argument): the cheat through the cheat menu's own
/// path. The menu is opened with F9 (a key tap) when shut, the cheat is queued as its button queues it
/// (DebugPanelController.Queue) and runs in the menu's next GUI pass; a rewind's Confirm is answered yes. The menu
/// stays as the menu leaves it (open, unless the cheat opened a morning or ended the run).</item>
/// <item><c>panelShut</c>: F9 when the cheat menu is open, as a player shuts it.</item>
/// <item><c>forceStrandings</c> (n 1 on, 0 off): the menu's "Force strandings" toggle (DevCheats.SetForceStrandings).</item>
/// <item><c>timeScale</c> (f): Time.timeScale, so the shift clock reaches closing time sooner (a wait, not a cheat:
/// the game's own close runs).</item>
/// </list>
/// </summary>
public static class GoHomeOps
{
    private const string Owner = "fix-go-home";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("goHomeClick", Click);
        QaRunner.RegisterOp("panelCheat", PanelCheat);
        QaRunner.RegisterOp("panelShut", PanelShut);
        QaRunner.RegisterOp("forceStrandings", (r, s) => Once(() => DevCheats.SetForceStrandings(s.n != 0)));
        QaRunner.RegisterOp("timeScale", (r, s) => Once(() => Time.timeScale = s.f > 0f ? s.f : 1f));
    }

    private static IEnumerator Once(Action a)
    {
        a();
        yield return null;
    }

    private static IEnumerator Click(QaRunner r, QaStep s)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "gohome" : s.name);
        float timeout = s.f > 0f ? s.f : 10f;
        string goal = s.text == "ending" ? "TitleScene" : "HomeScene";
        Button button = QaGame.ButtonAt("DayFlowUIController.goHomeButton");
        for (float end = Time.realtimeSinceStartup + 10f; !(button.isActiveAndEnabled && button.IsInteractable()) && Time.realtimeSinceStartup < end;)
            yield return null;
        // the evening paper drops in: press once it rests
        for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            yield return null;

        Vector2? at = QaGame.ScreenPoint(button.gameObject);
        var hits = new List<RaycastResult>();
        if (at.HasValue && EventSystem.current != null)
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at.Value }, hits);
        GameObject top = hits.Count > 0 ? hits[0].gameObject : null;
        bool reached = top != null && top.transform.IsChildOf(button.transform);
        string hitList = string.Join(" | ", hits.Take(5).Select(h => QaGame.Where(h.gameObject)));
        string state = DeskState();
        Debug.Log($"[GoHomeOps] {name}: GO HOME at {(at.HasValue ? $"{at.Value.x:0},{at.Value.y:0}" : "off screen")}, active {button.isActiveAndEnabled}, interactable {button.IsInteractable()}; hits: {hitList}; {state}");
        r.Assert($"gohome.{name}.reached", Owner, reached, $"top hit {(top != null ? QaGame.Where(top) : "nothing")} (hits: {hitList})", state);

        bool clicked = false;
        void Mark() => clicked = true;
        button.onClick.AddListener(Mark);
        if (at.HasValue)
            yield return r.Input.Play(QaPaths.Click(at.Value));
        float start = Time.realtimeSinceStartup;
        while (!SceneManager.GetSceneByName(goal).isLoaded && Time.realtimeSinceStartup < start + timeout)
            yield return null;
        if (button != null)
            button.onClick.RemoveListener(Mark);
        bool home = SceneManager.GetSceneByName(goal).isLoaded;
        string after = $"after {Time.realtimeSinceStartup - start:0.0} s: {goal} loaded {home}, the button's click raised {clicked}, scene {SceneManager.GetActiveScene().name}; {DeskState()}";
        Debug.Log($"[GoHomeOps] {name}: {after}");
        r.Assert($"gohome.{name}.home", Owner, home, after, $"the real click on GO HOME leads to {goal} within {timeout:0} s");
        if (!home)
            throw new TimeoutException($"gohome.{name}: {goal} did not come within {timeout:0} s of the click ({after})");
    }

    /// <summary>What may hold a click at the report: the cheat menu, the input gate, a scene change, the desk's shift state.</summary>
    private static string DeskState()
    {
        var panel = QaGame.Find<DebugPanelController>();
        GameManager gm = QaGame.Find<GameManager>();
        var flow = QaGame.Find<DayFlowUIController>();
        string desk = gm == null ? "no GameManager" :
            $"current {GameManager.Current == gm}, travellerAtDesk {QaGame.Field(gm, "_travellerAtDesk")}, shiftRunning {QaGame.Field(gm, "_shiftRunning")}, closingHandled {QaGame.Field(gm, "_closingHandled")}";
        return $"cheat menu open {(panel != null ? QaGame.Field(panel, "_open") : "none")}, InputGate.Blocked {InputGate.Blocked}, SceneTransit.Changing {SceneTransit.Changing}, timeScale {Time.timeScale}, " +
               $"EventSystem {(EventSystem.current != null ? EventSystem.current.name + (EventSystem.current.isActiveAndEnabled ? "" : " (off)") : "none")}, " +
               (flow == null ? "the office is gone" : $"report shown {QaGame.IsShown(QaGame.Field(flow, "resultsPanel"))}, onGoHome set {QaGame.Field(flow, "_onGoHome") != null}") + $", {desk}";
    }

    private static IEnumerator PanelShut(QaRunner r, QaStep s)
    {
        var panel = QaGame.Find<DebugPanelController>() ?? throw new InvalidOperationException("No cheat menu.");
        if ((bool)QaGame.Field(panel, "_open"))
            yield return r.Input.Tap(Key.F9);
        yield return QaGame.Frames(5);
    }

    private static IEnumerator PanelCheat(QaRunner r, QaStep s)
    {
        var panel = QaGame.Find<DebugPanelController>() ?? throw new InvalidOperationException("No cheat menu.");
        if (!(bool)QaGame.Field(panel, "_open"))
            yield return r.Input.Tap(Key.F9);
        yield return QaGame.Frames(3);
        if (!(bool)QaGame.Field(panel, "_open"))
            throw new InvalidOperationException("F9 did not open the cheat menu.");
        var cheat = (DevCheat)Enum.Parse(typeof(DevCheat), s.name, true);
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(DebugPanelController).GetMethod("Queue", any).Invoke(panel, new object[] { cheat, s.n, s.f, string.IsNullOrEmpty(s.text) ? null : s.text });
        bool Pending(string field) => !Equals(FieldOf(QaGame.Field(panel, field), "Cheat"), DevCheat.None);
        float end = Time.realtimeSinceStartup + 5f;
        while (Pending("_click") && Time.realtimeSinceStartup < end)
            yield return null;
        if (Pending("_confirm"))
        {
            typeof(DebugPanelController).GetField("_answer", any).SetValue(panel, 1);
            while (Pending("_confirm") && Time.realtimeSinceStartup < end)
                yield return null;
        }
        if (Pending("_click") || Pending("_confirm"))
            throw new TimeoutException($"panelCheat {cheat}: the cheat menu's GUI pass did not run it within 5 s");
        yield return QaGame.Frames(5);
        Debug.Log($"[GoHomeOps] panelCheat {cheat}: {DevCheats.LastResult} (menu open {QaGame.Field(panel, "_open")})");
    }

    private static object FieldOf(object boxed, string name) => boxed.GetType().GetField(name).GetValue(boxed);
}
#endif

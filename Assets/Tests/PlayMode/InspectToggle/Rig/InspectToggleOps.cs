#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The rig op of inspect_toggle (night 2026-12-02; Saleh: "inspect mode should be a toggle I shouldnt have to keep
/// pressing it, it should be smooth for me to go to the pc or glance at the face or pull the folder"):
/// <c>inspectToggle</c> presses SPACE once and then plays a case with no further SPACE: the photo picked in the desk
/// view, TAB to the office view, the face picked (a result); back to the desk view, the destination picked, the folder
/// pulled and a rule row picked (a result); a right-click back to the office view; Valid Until picked, the PC opened and
/// closed (Q), the calendar picked (a result); the destination picked, the passport lifted and dropped, Esc (the pick
/// goes, inspect stays). After every step it asserts inspect mode is on, the INSPECT plate is lit (out of the PC) and a
/// held pick is held where one is expected; each comparison must give a result; the SPACE count of the whole op is 1.
/// Asserts <c>inspect.toggle.*</c>.
/// </summary>
public static class InspectToggleOps
{
    private const string Owner = "INSPECT-TOGGLE";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("inspectToggle", ToggleOp);
        QaRunner.RegisterOp("inspectSigns", SignsOp);
    }

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static IEnumerator StillOf(QaRunner r, string name)
    {
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{QaRunner.Safe(name)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    /// <summary>True while the INSPECT plate shows and its face is lit (not white).</summary>
    private static bool PlateLit()
    {
        Button b = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == "InspectPlate");
        if (b == null || !b.TryGetComponent(out CanvasGroup g) || g.alpha < 0.99f || !b.TryGetComponent(out Image face))
            return false;
        return face.color != Color.white;
    }

    private static string PlateWord()
    {
        Button b = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == "InspectPlate");
        Transform label = b != null ? b.transform.Find("Label") : null;
        return label != null && label.TryGetComponent(out TMPro.TMP_Text t) ? t.text : "(no label)";
    }

    private static bool FrameShown()
    {
        CanvasGroup g = UnityEngine.Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == "InspectFrame");
        return g != null && g.alpha > 0.99f && !g.blocksRaycasts;
    }

    /// <summary>The three signs of inspect mode on or off: the plate word, the magnifier pointer, the frame.</summary>
    private static IEnumerator Signs(QaRunner r, string step, bool on)
    {
        yield return QaGame.Frames(3);
        string word = PlateWord();
        bool ok = word == UiText.Get(on ? "controls.inspectTabOn" : "controls.inspectTab") && HoverHighlighter.MagnifierShown == on && FrameShown() == on;
        r.Assert("inspect.toggle.signs_" + step, Owner, ok,
                 $"{Screen.width}x{Screen.height}: plate word '{word}', magnifier {HoverHighlighter.MagnifierShown}, frame {FrameShown()}", on ? "word INSPECT ON, magnifier, frame" : "word INSPECT, arrow, no frame");
    }

    private static IEnumerator SignsOp(QaRunner r, QaStep s) => Signs(r, s.name, s.text != "off");

    private static IEnumerator Run(QaRunner r, string op, string text, string name) =>
        QaRunner.TrackOp(op)(r, new QaStep { op = op, text = text, name = name });

    private static IEnumerator ToggleOp(QaRunner r, QaStep s)
    {
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        DeskView view = QaGame.Find<DeskView>();
        OfficeViewController office = QaGame.Find<OfficeViewController>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        if (inspect == null || view == null || office == null || board == null)
        {
            r.Assert("inspect.toggle.rig", Owner, false, "no inspect mode, desk view, office view or workbench", string.Empty);
            yield break;
        }
        int spaces = 0;
        Action<string, string> count = (channel, key) =>
        {
            if (channel == "key" && key == Key.Space.ToString())
                spaces++;
        };

        // After every step: inspect on, the plate lit out of the PC, a pick held when one is expected.
        IEnumerator Check(string step, bool held, bool stillToo = true)
        {
            yield return QaGame.Frames(3);
            bool pc = office.Current == OfficeView.MonitorFocus;
            bool lit = pc || PlateLit();
            bool ok = inspect.IsOn && lit && (!held || inspect.ValueHeld);
            r.Assert("inspect.toggle." + step, Owner, ok,
                     $"inspect {(inspect.IsOn ? "on" : "OFF")}, plate {(pc ? "(PC view)" : lit ? "lit" : "NOT lit")}, pick {(inspect.ValueHeld ? "held " + board.HoldKey : "none")}, desk view {view.IsOn}, SPACE presses {spaces}",
                     held ? "inspect on, plate lit, the first pick still held" : "inspect on, plate lit");
            if (!pc)
                yield return Signs(r, step, true);
            if (stillToo)
                yield return StillOf(r, "it_" + step);
        }

        // One comparison: the log or the line moved since the mark.
        int logMark = 0, lineMark = 0;
        void Mark()
        {
            logMark = board.Log.Count;
            lineMark = board.LineVersion;
        }
        void Result(string step)
        {
            bool ok = board.LineVersion != lineMark || board.Log.Count != logMark;
            r.Assert("inspect.toggle." + step + ".result", Owner, ok,
                     $"line version {lineMark} to {board.LineVersion}, findings {logMark} to {board.Log.Count}", "the comparison gives a result");
        }

        r.Input.Pressed += count;
        try
        {
            yield return QaGame.UntilCameraStill(10f);
            r.Assert("inspect.toggle.word_off", Owner, !inspect.IsOn && PlateWord() == UiText.Get("controls.inspectTab"),
                     $"inspect {(inspect.IsOn ? "on" : "off")}, plate word '{PlateWord()}'", "the plate says INSPECT while inspect is off");
            yield return Signs(r, "off", false);
            yield return r.Input.Tap(Key.Space);
            yield return QaGame.Until(() => inspect.IsOn, 5f, "inspect mode after SPACE");
            yield return Secs(1.2f);
            yield return QaGame.UntilCameraStill(8f);
            yield return Check("on", false);
            r.Assert("inspect.toggle.word_on", Owner, PlateWord() == UiText.Get("controls.inspectTabOn"),
                     $"plate word '{PlateWord()}'", "the plate says INSPECT ON while inspect is on");

            // 1. the photo in the desk view, TAB to the office view, the face
            Mark();
            yield return Run(r, "personPick", "Photo", "it_photo");
            yield return Check("photo_held", true);
            for (int taps = 0; taps < 2 && view.IsOn; taps++)
            {
                yield return r.Input.Tap(Key.Tab);
                yield return Secs(1f);
            }
            yield return QaGame.UntilCameraStill(8f);
            yield return Check("office_view_photo_held", true);
            // the face as the second pick (personFace asserts a first pick held, so the traveller is pressed here)
            Collider zone = QaGame.Field(QaGame.Find<GuideDirector>(), "traveller") as Collider;
            Vector2? facePoint = zone != null ? QaGame.ScreenPoint(zone.gameObject) : null;
            if (facePoint.HasValue)
                yield return r.Input.Play(QaPaths.Click(facePoint.Value));
            yield return QaGame.Frames(3);
            Result("face");
            yield return Run(r, "personReadout", "face vs photo", "it_readout_photo");
            yield return Check("after_face", false);

            // 2. back to the desk view, the destination, the folder pulled, a rule row
            Mark();
            yield return Run(r, "personPick", "Destination", "it_dest");
            yield return Check("dest_held", true);
            yield return Run(r, "personRulebook", null, "it_rule");
            Result("rule");
            yield return Run(r, "personReadout", "destination vs rule", "it_readout_rule");
            yield return Check("after_rule", false);

            // 3. a right-click with nothing held: back to the office view, inspect stays
            yield return Run(r, "personRightClick", null, "it_back");
            yield return Secs(1.2f);
            yield return QaGame.UntilCameraStill(8f);
            yield return Check("right_click_back", false);

            // 4. Valid Until held, the PC opened and closed, then the calendar
            Mark();
            yield return Run(r, "personPick", "Valid Until", "it_exp");
            yield return Check("exp_held", true, false);
            yield return r.Input.Tap(Key.Q);
            yield return QaGame.Until(() => office.Current == OfficeView.MonitorFocus, 5f, "the PC after Q");
            yield return Secs(1f);
            InvestigationApp app = UnityEngine.Object.FindAnyObjectByType<InvestigationApp>(FindObjectsInactive.Include);
            yield return Check("pc_open", true);
            r.Assert("inspect.toggle.pc_lit", Owner, office.Current == OfficeView.MonitorFocus && app != null && app.Inspecting,
                     $"PC open {office.Current == OfficeView.MonitorFocus}, the PC's inspect {(app != null && app.Inspecting ? "on" : "off")}", "the PC's Inspect key lit with the desk's inspect mode on");
            yield return r.Input.Tap(Key.Q);
            yield return QaGame.Until(() => office.Current == OfficeView.OfficeFocus, 5f, "the office after Q");
            yield return Secs(1f);
            yield return QaGame.UntilCameraStill(8f);
            yield return Check("pc_closed", true);
            yield return Run(r, "personCalendar", null, "it_cal");
            Result("calendar");
            yield return Run(r, "personReadout", "valid until vs calendar", "it_readout_exp");
            yield return Check("after_calendar", false);

            // 5. the destination held, the passport lifted and dropped (a drag is no pick), then Esc
            yield return Run(r, "personPick", "Destination", "it_dest2");
            string key = board.HoldKey;
            DeskDocument paper = UnityEngine.Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude)
                .FirstOrDefault(p => p.isActiveAndEnabled && p.Sheet != null && p.Zone == DeskZone.Desk);
            Rect? sheet = paper != null ? QaGame.ScreenRect(paper.Sheet.gameObject) : null;
            if (sheet != null)
            {
                Vector2 from = new Vector2(sheet.Value.xMin + sheet.Value.width * 0.15f, sheet.Value.yMin + sheet.Value.height * 0.85f);
                Vector2 to = from + new Vector2(Screen.width * 0.05f, -Screen.height * 0.04f);
                yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, from, to, new Vector2(Screen.width, Screen.height)));
                yield return Secs(1.2f);
            }
            yield return Check("passport_moved", true);
            r.Assert("inspect.toggle.drag_no_pick", Owner, sheet != null && inspect.ValueHeld && board.HoldKey == key,
                     $"passport {(sheet != null ? "dragged" : "NOT found")}, held {key} then {board.HoldKey}", "a drag of a paper is no pick: the held pick stays the same");
            yield return r.Input.Tap(Key.Escape);
            yield return QaGame.Frames(3);
            r.Assert("inspect.toggle.esc_drops_pick", Owner, inspect.IsOn && !inspect.ValueHeld,
                     $"inspect {(inspect.IsOn ? "on" : "OFF")}, pick {(inspect.ValueHeld ? "held" : "none")}", "Esc lets go of the held pick first; inspect stays on");
            yield return StillOf(r, "it_esc");

            r.Assert("inspect.toggle.space_once", Owner, spaces == 1, $"{spaces} SPACE presses", "one SPACE press in the whole case");
        }
        finally
        {
            r.Input.Pressed -= count;
        }
    }
}
#endif

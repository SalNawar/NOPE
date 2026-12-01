#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The rig op of ux_mouse_compare (night 2026-12-01, ux-hidden-keys; Saleh: "no way for me to know that i need to press
/// space to compare"): <c>uxMouseCompare</c> plays one full compare of the passport's Valid Until against the calendar with
/// the mouse alone. The passport lies on the desk and the office view shows. The op asserts the INSPECT plate shows in the
/// office view, presses it, asserts inspect mode and the desk view are on and the plate shows in the desk view (a still),
/// picks Valid Until (personPick), presses the Back control to the office view, presses the calendar (personCalendar), reads
/// the readout (personReadout) and asserts the result: the workbench's log holds one more finding, its line advanced and the
/// run had no key press at all. Asserts <c>uxkeys.plate.office</c>, <c>uxkeys.plate.desk</c> and <c>uxkeys.compare</c>.
/// </summary>
public static class UxKeysOps
{
    private const string Owner = "UX-HIDDEN-KEYS";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("uxMouseCompare", MouseCompareOp);
    }

    /// <summary>The INSPECT plate (OfficeControls builds it under the overlay), or null.</summary>
    private static GameObject Plate()
    {
        foreach (Button b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude))
            if (b.name == "InspectPlate")
                return b.gameObject;
        return null;
    }

    /// <summary>True while the plate shows and takes a click.</summary>
    private static bool PlateShown()
    {
        GameObject go = Plate();
        return go != null && go.TryGetComponent(out CanvasGroup group) && group.alpha > 0.99f && group.blocksRaycasts;
    }

    /// <summary>The plate as the screen shows it: shown and taking clicks, wholly on the screen and at least a tenth of the screen's width and 40 px tall.</summary>
    private static bool PlateOk(out string detail)
    {
        GameObject go = Plate();
        Rect? rect = go != null ? QaGame.ScreenRect(go) : null;
        if (go == null || rect == null)
        {
            detail = "no INSPECT plate on the screen";
            return false;
        }
        Rect r = rect.Value;
        bool inside = r.xMin >= 0f && r.yMin >= 0f && r.xMax <= Screen.width && r.yMax <= Screen.height;
        bool big = r.width >= 0.1f * Screen.width && r.height >= 40f;
        // The word: the old code left the copied STAMPS tab's KeyedText on the label, so it read DESK VIEW.
        Transform label = go.transform.Find("Label");
        string word = label != null && label.TryGetComponent(out TMPro.TMP_Text t) ? t.text : "(no label)";
        bool wordOk = word == UiText.Get("controls.inspectTab");
        detail = string.Format(CultureInfo.InvariantCulture, "plate {0:0}x{1:0} px at ({2:0},{3:0}) of {4}x{5}, shown {6}, inside {7}, big enough {8}, word '{9}'",
                               r.width, r.height, r.center.x, r.center.y, Screen.width, Screen.height, PlateShown(), inside, big, word);
        return PlateShown() && inside && big && wordOk;
    }

    private static IEnumerator StillOf(QaRunner r, string name)
    {
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{QaRunner.Safe(name)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    /// <summary>Presses <paramref name="go"/> at its screen point with the virtual mouse; true when it was the object under the pointer there.</summary>
    private static IEnumerator Press(QaRunner r, GameObject go, Action<bool> reached)
    {
        Vector2? p = QaGame.ScreenPoint(go);
        GameObject top = p.HasValue ? QaGame.TopAt(p.Value) : null;
        reached(top != null && (top.transform.IsChildOf(go.transform) || go.transform.IsChildOf(top.transform)));
        if (p.HasValue)
            yield return r.Input.Play(QaPaths.Click(p.Value));
    }

    private static IEnumerator MouseCompareOp(QaRunner r, QaStep s)
    {
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        DeskView view = QaGame.Find<DeskView>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        if (inspect == null || view == null || board == null)
        {
            r.Assert("uxkeys.plate.office", Owner, false, "no inspect mode, desk view or workbench", string.Empty);
            yield break;
        }
        int keys = 0, presses = 0;
        Action<string, string> count = (channel, key) =>
        {
            if (channel == "key")
                keys++;
            else
                presses++;
        };
        r.Input.Pressed += count;
        try
        {
            yield return QaGame.UntilCameraStill(10f);
            yield return QaGame.Until(PlateShown, 5f, "the INSPECT plate to show with a traveller at the desk");
            bool officeOk = PlateOk(out string officeDetail) && !view.IsOn && !inspect.IsOn;
            r.Assert("uxkeys.plate.office", Owner, officeOk, officeDetail, $"office view {!view.IsOn}, inspect mode off {!inspect.IsOn}");
            yield return StillOf(r, "uxkeys_office_plate");

            int logBefore = board.Log.Count, lineBefore = board.LineVersion;
            bool onPlate = false;
            GameObject plate = Plate();
            if (plate != null)
                yield return Press(r, plate, v => onPlate = v);
            yield return QaGame.Until(() => inspect.IsOn && view.IsOn, 5f, "inspect mode and the desk view after a click on the INSPECT plate");
            yield return Secs(1.2f);
            yield return QaGame.UntilCameraStill(8f);
            bool deskOk = PlateOk(out string deskDetail) && view.IsOn && inspect.IsOn && onPlate;
            r.Assert("uxkeys.plate.desk", Owner, deskOk, deskDetail, $"pressed the plate {onPlate}, desk view {view.IsOn}, inspect mode on {inspect.IsOn}");
            yield return StillOf(r, "uxkeys_desk_plate_lit");

            yield return QaRunner.TrackOp("personPick")(r, new QaStep { op = "personPick", text = "Valid Until", name = "uxkeys_exp" });
            RectTransform back = view.BackControl;
            CanvasGroup backGroup = back != null ? back.GetComponent<CanvasGroup>() : null;
            yield return QaGame.Until(() => backGroup != null && backGroup.alpha > 0.99f && backGroup.blocksRaycasts, 5f, "the Back control to show");
            bool onBack = false;
            yield return Press(r, back.gameObject, v => onBack = v);
            yield return QaGame.Until(() => !view.IsOn, 5f, "the office view after a click on the Back control");
            yield return QaGame.UntilCameraStill(8f);
            yield return QaRunner.TrackOp("personCalendar")(r, new QaStep { op = "personCalendar", name = "uxkeys_cal" });
            yield return QaRunner.TrackOp("personReadout")(r, new QaStep { op = "personReadout", text = "valid until vs calendar", name = "uxkeys_expiry" });

            int logged = board.Log.Count - logBefore;
            bool ok = keys == 0 && logged >= 1 && board.LineVersion > lineBefore && onBack && presses >= 4;
            r.Assert("uxkeys.compare", Owner, ok,
                     $"{logged} finding logged, line version {lineBefore} to {board.LineVersion}, {presses} mouse presses, {keys} key presses, Back control pressed {onBack}",
                     "a full compare of the passport's Valid Until against the calendar, by the mouse alone: the plate, the value, the Back control, the calendar");
        }
        finally
        {
            r.Input.Pressed -= count;
        }
    }
}
#endif

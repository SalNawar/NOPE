#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The ops of the visible stamp rack (U3-stamps-visible, Saleh 2026-11-30: "why is it not visible by default"):
/// <c>stampSeen</c> (name; n 1 the desk view, n 0 the office view) asserts <c>stampSeen.&lt;name&gt;</c>: the view is the one asked for and, after the camera rests, each of the two daters has a
/// renderer that is on and a screen box that lies inside the screen, and the rack keeps clear of the view tab; no key is
/// pressed. <c>stampPressRack</c> (text = the dater, default Approved) presses the dater with the virtual mouse, as a
/// player does in the office view, and waits for the stamps' view.
/// </summary>
public static partial class StampRig
{
    private static IEnumerator Seen(QaRunner runner, QaStep step)
    {
        yield return QaGame.UntilCameraStill(10f);
        DeskStampTray tray = Tray();
        string id = "stampSeen." + QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "rack" : step.name);
        var wrong = new List<string>();
        var detail = new List<string>();
        var view = QaGame.Field(tray, "deskView") as DeskView;
        if (view == null || view.IsOn != (step.n != 0))
            wrong.Add($"the view is not the {(step.n != 0 ? "desk" : "office")} view");
        foreach (string which in new[] { "Approved", "Denied" })
        {
            GameObject go = Dater(tray, which).gameObject;
            bool on = go.activeInHierarchy && go.GetComponentsInChildren<Renderer>(false).Any(r => r.enabled && r.GetComponent<TMP_Text>() == null);
            Rect? box = QaGame.ScreenRect(go);
            if (!on)
                wrong.Add($"the {which} dater has no renderer on");
            if (box == null)
            {
                wrong.Add($"the {which} dater is behind the camera");
                continue;
            }
            Rect b = box.Value;
            detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} x {1:0}..{2:0}, y {3:0}..{4:0} of {5}x{6}, renderer {7}", which, b.xMin, b.xMax, b.yMin, b.yMax, Screen.width, Screen.height, on ? "on" : "off"));
            if (b.xMin < 0f || b.yMin < 0f || b.xMax > Screen.width || b.yMax > Screen.height)
                wrong.Add($"the {which} dater is not inside the screen");
            if (QaGame.Field(tray, "tab") is Button tab && QaGame.ScreenRect(tab.gameObject) is Rect t && t.Overlaps(b))
                wrong.Add($"the {which} dater overlaps the view tab");
        }
        runner.Assert(id, Owner, wrong.Count == 0, $"{Screen.width}x{Screen.height}, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    private static IEnumerator PressRack(QaRunner runner, QaStep step)
    {
        var view = QaGame.Field(Tray(), "deskView") as DeskView ?? throw new System.InvalidOperationException("stampPressRack: no DeskView.");
        Vector2 at = QaGame.ScreenPoint(Dater(Tray(), Which(step.text)).gameObject) ?? throw new System.InvalidOperationException("stampPressRack: the dater is off the screen.");
        yield return runner.Input.Play(QaPaths.Click(at));
        yield return QaGame.Until(() => view.IsOn && view.RackFraming, 5f, "the press on the rack to take the player to the stamps' view");
        yield return QaGame.UntilCameraStill(10f);
    }
}
#endif

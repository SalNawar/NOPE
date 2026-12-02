#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The rig op of view_back (night 2026-12-03; owner: "no back from switchboard and not clear how to close pc"). <c>viewBack</c> goes
/// into each full view that is not the office view (the desk view, the PC, the switchboard, the city view) and asserts, per view:
/// the BACK plate shows with its word and a key on its keycap, a pointer at its centre lands on it, its box has the size and the place
/// of the plate in the first view (so it is the same control in every view), it lies inside the screen and over none of the
/// elements that need the room (the plates, the tutorial plate, the how-to card, the MASTER panel); a real pointer click on it brings
/// the office view back. A still is taken per view. Asserts <c>viewback.&lt;view&gt;.*</c>.
/// </summary>
public static class ViewBackOps
{
    private const string Owner = "VIEW-BACK";
    private static Rect? _first;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("viewBack", Op);

    private static Button Plate(string plateName) =>
        UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).FirstOrDefault(b => b.name == plateName);

    /// <summary>The object at <paramref name="path"/>, or null when none is loaded (GameObjectAt throws).</summary>
    private static GameObject Loaded(string path)
    {
        try { return QaGame.GameObjectAt(path); }
        catch (Exception) { return null; }
    }

    private static bool Over(Rect a, Rect b) => a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;

    private static IEnumerator StillOf(QaRunner r, string name)
    {
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{QaRunner.Safe(name)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator Leg(QaRunner r, string view, string plateName, Func<IEnumerator> enter, Func<bool> isIn, Func<List<(string, Rect)>> avoid, int settle = 0)
    {
        string id = $"viewback.{view}.{Screen.width}x{Screen.height}";
        yield return enter();
        yield return QaGame.Until(isIn, 8f, "the " + view);
        yield return QaGame.UntilCameraStill(8f);
        // The plate fades in over the last third of a turn: wait for it, as a player does.
        for (float end = Time.realtimeSinceStartup + 6f; Time.realtimeSinceStartup < end && !(Plate(plateName) is Button p && p.TryGetComponent(out CanvasGroup pg) && pg.alpha > 0.99f);)
            yield return null;
        yield return QaGame.Frames(5 + settle); // the PC's power-on and the board's turn end before the still

        Button plate = Plate(plateName);
        bool shown = plate != null && plate.TryGetComponent(out CanvasGroup g) && g.alpha > 0.99f && g.blocksRaycasts;
        Rect? box = shown ? QaGame.ScreenRect(plate.gameObject) : null;
        string word = shown && plate.transform.Find("Label") is Transform l ? l.GetComponentInChildren<TMPro.TMP_Text>().text : string.Empty;
        string key = shown && plate.transform.Find("Keycap") is Transform k ? k.GetComponentInChildren<TMPro.TMP_Text>().text : string.Empty;
        r.Assert(id + ".shown", Owner, shown && box.HasValue && word == UiText.Get("controls.backTab") && key.Length > 0,
                 shown ? $"plate {plateName}, word '{word}', key '{key}'" : "no BACK plate shown", "the BACK plate shows with its word over a keycap");
        yield return StillOf(r, "viewback_" + view);
        if (!box.HasValue)
            yield break;

        Rect b = box.Value;
        _first = _first ?? b;
        Rect f = _first.Value;
        bool same = Mathf.Abs(b.width - f.width) <= 2f && Mathf.Abs(b.height - f.height) <= 2f && Mathf.Abs(b.center.x - f.center.x) <= 3f && Mathf.Abs(b.center.y - f.center.y) <= 3f;
        r.Assert(id + ".place", Owner, same,
                 string.Format(CultureInfo.InvariantCulture, "{0:0}x{1:0} at ({2:0},{3:0}); the first view's {4:0}x{5:0} at ({6:0},{7:0}); screen {8}x{9}", b.width, b.height, b.center.x, b.center.y, f.width, f.height, f.center.x, f.center.y, Screen.width, Screen.height),
                 "the same size and place as in the first view");
        bool inside = b.xMin >= 0f && b.yMin >= 0f && b.xMax <= Screen.width && b.yMax <= Screen.height;
        r.Assert(id + ".inside", Owner, inside, $"box {b}", "inside the screen");
        string hit = string.Empty;
        foreach ((string name, Rect other) in avoid())
            if (Over(b, other))
                hit += name + " ";
        r.Assert(id + ".clear", Owner, hit.Length == 0, hit.Length == 0 ? "over none of the listed elements" : "over " + hit, "over none of the plates, the tutorial plate, the how-to card or the MASTER panel");
        GameObject top = QaGame.TopAt(b.center);
        bool reached = top != null && top.transform.IsChildOf(plate.transform);
        r.Assert(id + ".reach", Owner, reached, $"under the pointer: {(top != null ? QaGame.Where(top) : "nothing")}", "the plate takes the pointer at its centre");

        yield return r.Input.Play(QaPaths.Click(b.center));
        for (float end = Time.realtimeSinceStartup + 6f; isIn() && Time.realtimeSinceStartup < end;)
            yield return null;
        bool left = !isIn();
        yield return QaGame.UntilCameraStill(8f);
        yield return QaGame.Frames(10);
        r.Assert(id + ".click", Owner, left && !isIn(), left ? "left the view" : "still in the view after the click", "a click on the plate leaves the view");
    }

    private static IEnumerator CityEnter(QaRunner r, SwitchboardView board)
    {
        yield return QaGame.Until(() => board.Hidden, 6f, "the board to finish turning away");
        yield return r.Input.Tap(Key.A);
    }

    private static IEnumerator Op(QaRunner r, QaStep s)
    {
        DeskView desk = QaGame.Find<DeskView>();
        CityView city = QaGame.Find<CityView>();
        OfficeViewController office = QaGame.Find<OfficeViewController>();
        SwitchboardView board = SwitchboardView.Current;
        if (desk == null || city == null || office == null || board == null)
        {
            r.Assert("viewback.rig", Owner, false, "no desk view, city view, office view or switchboard", string.Empty);
            yield break;
        }
        _first = null;
        List<(string, Rect)> Others()
        {
            var list = new List<(string, Rect)>();
            foreach (string path in new[] { "InspectPlate", "StampBar/Tab", "PcTab", "CityLook", "GuidePrompt/Plate" })
                if (Loaded(path) is GameObject go && QaGame.ScreenRect(go) is Rect rect)
                    list.Add((path, rect));
            return list;
        }
        List<(string, Rect)> OthersAndBoard()
        {
            List<(string, Rect)> list = Others();
            if (board.HowToText.Length > 0 && QaGame.Field(board, "_hint") is RectTransform card && QaGame.ScreenRect(card.gameObject) is Rect cardRect)
                list.Add(("how-to card", cardRect));
            BoardRect m = board.MasterPanel;
            Vector2 a = board.ScreenOf(new BoardPoint(m.X, m.Y)), c = board.ScreenOf(new BoardPoint(m.X + m.W, m.Y + m.H));
            list.Add(("MASTER panel", Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y))));
            return list;
        }

        yield return QaGame.UntilCameraStill(10f);
        yield return Leg(r, "deskview", "DeskViewBack", () => { desk.TiltIn(CameraMoveCause.ViewKey); return QaGame.Frames(1); }, () => desk.IsOn, Others);
        yield return Leg(r, "pc", "BackPlate", () => r.Input.Tap(Key.Q), () => office.Current == OfficeView.MonitorFocus, Others, 120);
        yield return Leg(r, "switchboard", "BoardBackPlate", () => r.Input.Tap(Key.S), () => board.Turned, OthersAndBoard, 30);
        yield return Leg(r, "city", "CityBack", () => CityEnter(r, board), () => city.IsOn, Others);
    }
}
#endif

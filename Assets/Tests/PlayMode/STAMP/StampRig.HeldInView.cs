#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>
/// held-in-view's rig op (2026-12-04: in the office view a paper carried with the pointer above the desk's far edge
/// followed the pointer's ray onto the desk plane up to 448 m away, shrank and vanished). <c>deskHeldInView</c> (text
/// "office" or "desk": the view the carries start in) carries the passport, one other paper and the folder, by the virtual
/// mouse, to the screen places past the desk: above the desk area's far edge, the screen's top middle, top left, left middle,
/// top right and right middle; it lets go above the far edge. Measured every frame of the carry at the frame's end:
/// <list type="bullet">
/// <item><c>heldInView.&lt;view&gt;.drawn</c>: an enabled renderer of the thing lies on the screen, in front of the eye.</item>
/// <item><c>.visible</c>: the ray from the eye to the thing's drawn centre meets no box of the booth's window frame or bars
/// first (HiddenBy).</item>
/// <item><c>.carry</c>: the held point against the pointer, within CarryPx (deskDragFeel's bound).</item>
/// <item><c>.size</c>: the drawn screen area against the area at rest before the press, within SizeLow to SizeHigh.</item>
/// <item><c>.rest</c>: after the let-go the thing rests on the mat clear of the props, or a target took it.</item>
/// </list>
/// </summary>
public static partial class StampRig
{
    // The floor: the office view sees a paper on the desk plane just past the desk area's far edge at about x0.23 of its size at rest on the mat (held-in-view red run, 3.6 m from the eye), so x0.15 is a paper still plainly seen.
    private const float SizeLow = 0.15f, SizeHigh = 3f;

    /// <summary>The thing's enabled renderers' bounds, projected: false when none is drawn or the box is behind the eye.</summary>
    private static bool ScreenBox(FeelThing t, Camera cam, out Rect box, out Bounds all)
    {
        box = default;
        bool any = false;
        all = default;
        foreach (Renderer r in t.T.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled || r is ParticleSystemRenderer)
                continue;
            if (!any)
                all = r.bounds;
            else
                all.Encapsulate(r.bounds);
            any = true;
        }
        if (!any)
            return false;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 s = cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? all.min.x : all.max.x, (i & 2) == 0 ? all.min.y : all.max.y, (i & 4) == 0 ? all.min.z : all.max.z));
            if (s.z <= cam.nearClipPlane)
                return false;
            x0 = Mathf.Min(x0, s.x);
            x1 = Mathf.Max(x1, s.x);
            y0 = Mathf.Min(y0, s.y);
            y1 = Mathf.Max(y1, s.y);
        }
        box = Rect.MinMaxRect(x0, y0, x1, y1);
        return true;
    }

    /// <summary>
    /// The booth part that hides <paramref name="at"/> from <paramref name="eye"/>: the first of the window frame's and the
    /// bars' boxes (DeskPaintedMap.BoothFrame, BoothBars; world bounds, so a gap between the bars counts as hidden) that the
    /// ray from the eye to the point enters before it; null when none does. The booth's side walls are not judged (their
    /// boxes reach from the eye's side to the back, so a box test cannot tell).
    /// </summary>
    private static string HiddenBy(Vector3 eye, Vector3 at, List<Renderer> front)
    {
        Vector3 to = at - eye;
        var ray = new Ray(eye, to);
        foreach (Renderer r in front)
            if (r != null && r.enabled && r.bounds.IntersectRay(ray, out float d) && d < to.magnitude - 0.01f)
                return r.name;
        return null;
    }

    private static IEnumerator HeldInViewOp(QaRunner runner, QaStep step)
    {
        yield return null;
        bool desk = !string.Equals(step.text, "office", System.StringComparison.OrdinalIgnoreCase);
        string id = "heldInView." + (desk ? "desk" : "office");
        DeskStampTray tray = Tray();
        DeskView view = QaGame.Find<DeskView>();
        DeskSurface surface = QaGame.Find<DeskSurface>();
        QaInput input = runner.Input;
        DeskRulebook rb = Folder();
        if (view == null || input == null || surface == null || !DeskLayout.Bound)
        {
            runner.Assert(id + ".drawn", DragFeelOwner, false, "no start", "needs the desk view, the desk surface, the virtual mouse and a bound desk");
            yield break;
        }
        if (rb != null && rb.Pocketed)
        {
            rb.TakeOut(); // RIG HELP, as deskDragFeel
            yield return QaGame.Until(() => !rb.PocketBusy, 5f, "the folder out of its pocket");
        }
        var things = new List<FeelThing>();
        foreach (DeskDocument p in Papers().Where(p => p.Zone == DeskZone.Desk && !p.IsDocked).OrderBy(p => p.Index == tray.Passport ? 0 : 1).Take(2))
            things.Add(new FeelThing { Label = p.Index == tray.Passport ? "passport" : "paper" + p.Index, Paper = p });
        if (rb != null && !rb.Pocketed)
            things.Add(new FeelThing { Label = "folder", Folder = rb });
        List<(string id, DeskRect rect)> props = FeelProps();
        DeskRect mat = DeskLayout.Mat.Rect;

        int frames = 0, undrawn = 0, hidden = 0, carryBad = 0, sizeBad = 0, restBad = 0, carries = 0;
        List<Renderer> boothFront = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                                          .Where(r => r.name == DeskPaintedMap.BoothFrame || r.name == DeskPaintedMap.BoothBars).ToList();
        float carryWorst = 0f, ratioLow = float.MaxValue, ratioHigh = 0f, farthest = 0f;
        var log = new List<string>();
        var restLog = new List<string>();

        foreach (FeelThing t in things)
        {
            if (t.Paper != null && !Papers().Contains(t.Paper))
                continue;
            yield return FeelView(runner, view, desk);
            yield return QaGame.Until(() => !things.Any(o => o.Sliding), 5f, "the things to settle");
            bool pressable = false;
            yield return Uncover(runner, tray, t, things, FramePx(QaGame.PointerCamera(), new Vector2(mat.CentreX - mat.Width / 4f, mat.CentreY + mat.Height / 4f)), v => pressable = v);
            if (!pressable)
            {
                undrawn++;
                log.Add(t.Label + ": no point of it shows on top");
                continue;
            }
            Camera cam = QaGame.PointerCamera();
            Vector2 press = FeelPress(tray, t, cam);
            yield return input.MoveTo(OnScreen(press + new Vector2(0f, -200f)), 4);
            yield return QaGame.Frames(5);
            float restArea = DrawnArea(t, cam);

            // The far edge on screen: the highest of the desk area's corners.
            float farY = surface.Corners().Select(c => cam.WorldToScreenPoint(c)).Where(s => s.z > 0f).Select(s => s.y).DefaultIfEmpty(Screen.height * 0.5f).Max();
            float w = Screen.width, h = Screen.height;
            var places = new (string name, Vector2 at)[]
            {
                ("aboveFar", OnScreen(new Vector2(w * 0.5f, farY + 40f))), ("top", new Vector2(w * 0.5f, h - 10f)), ("topLeft", new Vector2(10f, h - 10f)),
                ("left", new Vector2(10f, h * 0.5f)), ("topRight", new Vector2(w - 10f, h - 10f)), ("right", new Vector2(w - 10f, h * 0.5f)),
                ("aboveFarR", OnScreen(new Vector2(w * 0.7f, farY + 40f))),
            };

            bool watching = true;
            string place = "press";
            int thingBad = 0;
            float thingWorst = 0f, thingLow = float.MaxValue, thingHigh = 0f;
            DeskDraggable drag = t.Drag;
            Quaternion turn0 = t.T.rotation;
            string lastHeld = "never";
            runner.StartCoroutine(Watch());
            IEnumerator Watch()
            {
                var eof = new WaitForEndOfFrame();
                while (watching)
                {
                    yield return eof;
                    if (!drag.IsDragging || drag.DragCamera == null)
                        continue;
                    frames++;
                    lastHeld = place;
                    Camera c = drag.DragCamera;
                    Vector2 pointer = input.Mouse.position.ReadValue();
                    // A paper raised past the desk is turned about its held point: the grab offset turns with it.
                    Vector3 held = t.T.position - t.T.rotation * Quaternion.Inverse(turn0) * drag.GrabOffset;
                    farthest = Mathf.Max(farthest, Vector3.Distance(c.transform.position, held));
                    // On the plane the root lies at the desk and the held point at the grab height (deskDragFeel's measure); raised past the desk it is the root's own point.
                    Vector3 lifted = held + Vector3.up * (drag.GrabHeight - Vector3.Dot(held - surface.transform.position, Vector3.up));
                    Vector3 s1 = c.WorldToScreenPoint(held), s2 = c.WorldToScreenPoint(lifted);
                    float err = Mathf.Min(s1.z > 0f ? Vector2.Distance(s1, pointer) : float.MaxValue, s2.z > 0f ? Vector2.Distance(s2, pointer) : float.MaxValue);
                    bool drawn = ScreenBox(t, c, out Rect box, out Bounds shape) && box.xMax > 0f && box.xMin < Screen.width && box.yMax > 0f && box.yMin < Screen.height && box.width * box.height > 1f;
                    float ratio = restArea > 0f && drawn ? box.width * box.height / restArea : 0f;
                    string hider = drawn ? HiddenBy(c.transform.position, shape.center, boothFront) : null;
                    bool bad = false;
                    if (hider != null)
                    {
                        hidden++;
                        bad = true;
                    }
                    if (!drawn)
                    {
                        undrawn++;
                        bad = true;
                    }
                    if (err > CarryPx)
                    {
                        carryBad++;
                        bad = true;
                    }
                    if (ratio < SizeLow || ratio > SizeHigh)
                    {
                        sizeBad++;
                        bad = true;
                    }
                    if (bad && thingBad++ < 3)
                        log.Add(string.Format(CultureInfo.InvariantCulture, "{0} at {1} (pointer {2:0},{3:0}): drawn {4}, hidden by {8}, {5:0.0} px off, size x{6:0.00}, {7:0.0} m from the eye",
                                              t.Label, place, pointer.x, pointer.y, drawn, err, ratio, Vector3.Distance(c.transform.position, held), hider ?? "nothing"));
                    thingWorst = Mathf.Max(thingWorst, err < float.MaxValue ? err : 1e6f);
                    thingLow = Mathf.Min(thingLow, ratio);
                    thingHigh = Mathf.Max(thingHigh, ratio);
                }
            }

            input.Set(press, false);
            yield return QaGame.Frames(2);
            input.Set(press, true);
            yield return QaGame.Frames(3);
            bool still = t.Paper == null || t.Label == "passport";
            foreach ((string name, Vector2 at) in places)
            {
                place = "to " + name;
                yield return FixedStep(input.MoveTo(at, 12));
                place = name;
                yield return FixedStep(QaGame.Frames(3));
                if (still)
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"heldInView_{(desk ? "desk" : "office")}_{t.Label}_{name}.png"));
            }
            bool began = drag.IsDragging;
            watching = false;
            yield return null;
            input.Set(input.Position, false);
            carries++;
            if (!began)
            {
                carryBad++;
                log.Add($"{t.Label}: the carry never began or ended early (last held at {lastHeld})");
                continue;
            }
            carryWorst = Mathf.Max(carryWorst, thingWorst);
            ratioLow = Mathf.Min(ratioLow, thingLow);
            ratioHigh = Mathf.Max(ratioHigh, thingHigh);
            log.Add(string.Format(CultureInfo.InvariantCulture, "{0}: worst {1:0.0} px, size x{2:0.00} to x{3:0.00}", t.Label, thingWorst, thingLow, thingHigh));

            // ---- the let-go above the far edge: the landing rule (a glide to a legal rest, or a target) ----
            yield return QaGame.Frames(3);
            yield return QaGame.Until(() => !t.Sliding, 5f, t.Label + " to settle");
            yield return QaGame.Frames(10);
            bool took = t.Paper != null ? (!Papers().Contains(t.Paper) || t.Paper.IsDocked || t.Paper.Zone != DeskZone.Desk) : t.Folder.Pocketed;
            string where = took ? "taken by a target" : FeelFootprint(t, out DeskRect rest) ? Forbidden(rest, props) : "no footprint";
            if (!took && where != null)
                restBad++;
            restLog.Add($"{t.Label}: {where ?? "on the mat"}");
            if (still)
                runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"heldInView_{(desk ? "desk" : "office")}_{t.Label}_rest.png"));
        }

        string head = string.Format(CultureInfo.InvariantCulture, "{0} view: {1} carries, {2} frames; worst {3:0.0} px, size x{4:0.00} to x{5:0.00}, held point up to {6:0.0} m from the eye",
                                    desk ? "desk" : "office", carries, frames, carryWorst, ratioLow == float.MaxValue ? 0f : ratioLow, ratioHigh, farthest);
        string detail = string.Join("; ", log);
        runner.Assert(id + ".drawn", DragFeelOwner, carries > 0 && undrawn == 0, $"{undrawn} frames not drawn; " + head, "the held thing is drawn on the screen every frame. " + detail);
        runner.Assert(id + ".visible", DragFeelOwner, carries > 0 && hidden == 0 && (desk || boothFront.Count > 0), $"{hidden} frames hidden ({boothFront.Count} booth front parts); " + head,
                      "the ray from the eye to the held thing's centre meets no box of the booth's window frame or bars first. " + detail);
        runner.Assert(id + ".carry", DragFeelOwner, carries > 0 && carryBad == 0, $"{carryBad} frames off; " + head, $"the held point stays within {CarryPx} px of the pointer. " + detail);
        runner.Assert(id + ".size", DragFeelOwner, carries > 0 && sizeBad == 0, $"{sizeBad} frames off; " + head, $"the drawn area stays x{SizeLow} to x{SizeHigh} of its rest area. " + detail);
        runner.Assert(id + ".rest", DragFeelOwner, carries > 0 && restBad == 0, $"{restBad} of {carries} let-goes off the mat", "a let-go past the desk glides to a legal rest or a target takes it. " + string.Join("; ", restLog));
        Report(runner, $"== deskHeldInView {id}: {head} | {detail} | rest [{string.Join("; ", restLog)}]");
    }
}
#endif

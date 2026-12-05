#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>
/// desk-drag-feel's rig op (Saleh 2026-12-02: "moving things on the desk still feels slopy because it is going to places
/// unexpected there are these invisible walls an snapping that is unintended"). <c>deskDragFeel</c> (text "desk" or
/// "office": the view each drag starts in; name: a label) drags, by the virtual mouse, each case paper on the desk (the
/// passport first, at most four) and the rulebook folder (taken out of its pocket by TakeOut first: RIG HELP; the real pull
/// is folder_top_view's) along a path over a via point (the stamp rack, the counter strip, a tray, off the desk) to eight
/// drops: mid mat, two mat corners (the footprint inside), the mat's left edge (half off), on another thing, on the rack, on
/// a counter object (the bell), off the desk. Measured every frame at the end of the frame:
/// <list type="bullet">
/// <item><c>dragFeel.&lt;name&gt;.carry</c>: the held point (root minus the grab offset, at the grab height) against the
/// pointer, in px; limit CarryPx (R1: no invisible wall).</item>
/// <item><c>.rest</c>: a drop whose footprint lies wholly on the mat clear of the props rests where it was dropped: the held
/// point's rest against its release place, through the release frame's camera, in px; limit RestPx (R2: no snap).</item>
/// <item><c>.glide</c>: after the release no frame moves more than TeleportShare of the whole way, and a move off a
/// forbidden place takes GlideMin to GlideMax seconds at the 30 fps step (R4: never a teleport).</item>
/// <item><c>.forbidden</c>: every desk rest lies wholly on the mat and clear of the props (R4).</item>
/// <item><c>.hover</c>: the pointer resting on a thing for 20 frames changes its drawn screen area by less than HoverShare
/// and moves it less than 1 mm (R5).</item>
/// </list>
/// A drop a target took (a machine docked it, the counter handed it back) is logged and not judged by rest or glide.
/// </summary>
public static partial class StampRig
{
    private const string DragFeelOwner = "DESK-DRAG-FEEL";
    private const float CarryPx = 6f, RestPx = 6f, TeleportShare = 0.6f, GlideMin = 0.12f, GlideMax = 0.3f, HoverShare = 0.03f, MatTolerance = 0.002f;

    private sealed class FeelThing
    {
        public string Label;
        public DeskDocument Paper;
        public DeskRulebook Folder;
        public DeskDraggable Drag => Paper != null ? Paper.Drag : Folder.Drag;
        public Transform T => Paper != null ? Paper.transform : Folder.transform;
        public bool Sliding => Paper != null ? Paper.IsSliding : Folder.Carrying || Folder.PocketBusy;
    }

    private static readonly Vector3[] FeelCorners = new Vector3[8];

    private static bool FeelFootprint(FeelThing t, out DeskRect rect)
    {
        rect = default;
        if (!DeskLayout.Bound)
            return false;
        int n;
        if (t.Paper != null)
        {
            t.Paper.RestCorners(t.Paper.transform.position, FeelCorners);
            n = 4;
        }
        else if (t.Folder.Opened ? t.Folder.TryBoxCorners(FeelCorners, true) : t.Folder.TryFullBoxCorners(FeelCorners))
            n = 8;
        else
            return false;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            Vector2 c = DeskLayout.Frame.Local(FeelCorners[i]);
            x0 = Mathf.Min(x0, c.x);
            x1 = Mathf.Max(x1, c.x);
            y0 = Mathf.Min(y0, c.y);
            y1 = Mathf.Max(y1, c.y);
        }
        rect = new DeskRect((x0 + x1) / 2f, (y0 + y1) / 2f, x1 - x0, y1 - y0);
        return true;
    }

    private static bool Inside(DeskRect r, DeskRect area, float tol) =>
        r.CentreX - r.Width / 2f >= area.CentreX - area.Width / 2f - tol && r.CentreX + r.Width / 2f <= area.CentreX + area.Width / 2f + tol &&
        r.CentreY - r.Height / 2f >= area.CentreY - area.Height / 2f - tol && r.CentreY + r.Height / 2f <= area.CentreY + area.Height / 2f + tol;

    private static bool Overlaps(DeskRect a, DeskRect b, float tol) =>
        Mathf.Abs(a.CentreX - b.CentreX) < (a.Width + b.Width) / 2f - tol && Mathf.Abs(a.CentreY - b.CentreY) < (a.Height + b.Height) / 2f - tol;

    /// <summary>The props standing on the desk (DeskLayout.Standing), by id.</summary>
    private static List<(string id, DeskRect rect)> FeelProps()
    {
        var rects = new List<DeskRect>();
        var ids = new List<string>();
        var heights = new List<float>();
        DeskLayout.Standing(rects, ids, heights);
        return ids.Select((id, i) => (id, rects[i])).ToList();
    }

    /// <summary>The forbidden place a rest lies on: off the mat, or the id of a prop it overlaps; null when it lies on the mat clear of them.</summary>
    private static string Forbidden(DeskRect rest, List<(string id, DeskRect rect)> props)
    {
        if (!Inside(rest, DeskLayout.Mat.Rect, MatTolerance))
            return "off the mat";
        foreach ((string id, DeskRect rect) in props)
            if (Overlaps(rest, rect, MatTolerance))
                return "on " + id;
        return null;
    }

    private static Vector2 FeelScreen(Matrix4x4 vp, Vector3 world)
    {
        Vector4 c = vp * new Vector4(world.x, world.y, world.z, 1f);
        return c.w > 1e-6f ? new Vector2((c.x / c.w * 0.5f + 0.5f) * Screen.width, (c.y / c.w * 0.5f + 0.5f) * Screen.height) : new Vector2(float.NaN, float.NaN);
    }

    private static Vector2 OnScreen(Vector2 p) => new Vector2(Mathf.Clamp(p.x, 10f, Screen.width - 10f), Mathf.Clamp(p.y, 10f, Screen.height - 10f));

    private static Vector2 FramePx(Camera cam, Vector2 frame)
    {
        Vector3 s = cam.WorldToScreenPoint(DeskLayout.Frame.Point(frame));
        return new Vector2(s.x, s.y);
    }

    /// <summary>The drawn screen area of a thing (its enabled renderers' bounds, projected).</summary>
    private static float DrawnArea(FeelThing t, Camera cam)
    {
        bool any = false;
        Bounds all = default;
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
            return 0f;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3((i & 1) == 0 ? all.min.x : all.max.x, (i & 2) == 0 ? all.min.y : all.max.y, (i & 4) == 0 ? all.min.z : all.max.z);
            Vector3 s = cam.WorldToScreenPoint(c);
            x0 = Mathf.Min(x0, s.x);
            x1 = Mathf.Max(x1, s.x);
            y0 = Mathf.Min(y0, s.y);
            y1 = Mathf.Max(y1, s.y);
        }
        return (x1 - x0) * (y1 - y0);
    }

    /// <summary>Where a player presses the thing: a paper by GrabPoint, the folder at its box's middle.</summary>
    private static Vector2 FeelPress(DeskStampTray tray, FeelThing t, Camera cam)
    {
        if (t.Paper != null)
            return GrabPoint(tray, t.Paper, cam);
        FeelFootprint(t, out DeskRect r);
        return FramePx(cam, new Vector2(r.CentreX, r.CentreY));
    }

    /// <summary>Brings the view the drag starts in: the office view (TAB out), or the desk view by a click on the bare mat (the mat framing).</summary>
    private static IEnumerator FeelView(QaRunner runner, DeskView view, bool desk)
    {
        if (!desk)
        {
            yield return View(runner, new QaStep { n = 0, f = 0.5f });
            yield return QaGame.UntilCameraStill(5f);
            yield break;
        }
        if (view.IsOn)
            yield break;
        yield return QaGame.UntilCameraStill(5f);
        Camera cam = QaGame.PointerCamera();
        GameObject catcher = (QaGame.Field(view, "mat") as Component)?.gameObject;
        DeskRect mat = DeskLayout.Mat.Rect;
        for (int k = 0; k < 40; k++)
        {
            (float mx, float my) = mat.PointAt(0.15f + 0.7f * ((k * 7) % 10) / 9f, 0.1f + 0.8f * (k / 10) / 3f);
            Vector2 at = FramePx(cam, new Vector2(mx, my));
            if (catcher == null || QaGame.TopAt(at) != catcher)
                continue;
            yield return runner.Input.MoveTo(at, 3);
            yield return runner.Input.Play(QaPaths.Click(at));
            yield return QaGame.Until(() => view.IsOn, 2f, "the desk view");
            yield return QaGame.UntilCameraStill(5f);
            yield break;
        }
    }

    private static bool IsUnder(GameObject top, FeelThing t) => top != null && top.transform.IsChildOf(t.T);

    /// <summary>
    /// A thing wholly under another (a let-go glides to the nearest free mat place and may come to lie over it, D67): the press
    /// point is on it only when the raycast's top hit is its own. Else the thing on top is dragged off by real input to
    /// <paramref name="free"/>, as a player would, and true is returned when the thing is pressable after.
    /// </summary>
    private static IEnumerator Uncover(QaRunner runner, DeskStampTray tray, FeelThing t, List<FeelThing> all, Vector2 free, System.Action<bool> done)
    {
        Camera cam = QaGame.PointerCamera();
        Vector2 press = FeelPress(tray, t, cam);
        FeelThing cover = all.FirstOrDefault(o => o != t && IsUnder(QaGame.TopAt(press), o));
        if (cover != null)
        {
            Vector2 from = FeelPress(tray, cover, cam);
            runner.Input.Set(from, false);
            yield return QaGame.Frames(2);
            runner.Input.Set(from, true);
            yield return QaGame.Frames(2);
            yield return FixedStep(runner.Input.MoveTo(free, 16));
            runner.Input.Set(free, false);
            yield return QaGame.Until(() => !all.Any(o => o.Sliding), 5f, "the things to settle");
            yield return QaGame.Frames(5);
            press = FeelPress(tray, t, QaGame.PointerCamera());
        }
        done(IsUnder(QaGame.TopAt(press), t));
    }

    private static IEnumerator DragFeelOp(QaRunner runner, QaStep step)
    {
        yield return null;
        bool desk = !string.Equals(step.text, "office", System.StringComparison.OrdinalIgnoreCase);
        string id = "dragFeel." + (string.IsNullOrEmpty(step.name) ? (desk ? "desk" : "office") : step.name);
        DeskStampTray tray = Tray();
        DeskView view = QaGame.Find<DeskView>();
        QaInput input = runner.Input;
        DeskRulebook rb = Folder();
        if (view == null || input == null || !DeskLayout.Bound)
        {
            runner.Assert(id + ".carry", DragFeelOwner, false, "no start", "needs the desk view, the virtual mouse and a bound desk");
            yield break;
        }
        if (rb != null && rb.Pocketed)
        {
            rb.TakeOut(); // RIG HELP: the real pull from the pocket is folder_top_view's
            yield return QaGame.Until(() => !rb.PocketBusy, 5f, "the folder out of its pocket");
        }

        var things = new List<FeelThing>();
        foreach (DeskDocument p in Papers().Where(p => p.Zone == DeskZone.Desk && !p.IsDocked).OrderBy(p => p.Index == tray.Passport ? 0 : 1).Take(4))
            things.Add(new FeelThing { Label = p.Index == tray.Passport ? "passport" : "paper" + p.Index, Paper = p });
        if (rb != null && !rb.Pocketed)
            things.Add(new FeelThing { Label = "folder", Folder = rb });

        List<(string id, DeskRect rect)> props = FeelProps();
        DeskRect mat = DeskLayout.Mat.Rect;
        DeskRect PropOr(string want, DeskRect fallback) => props.Where(p => p.id.IndexOf(want, System.StringComparison.OrdinalIgnoreCase) >= 0).Select(p => p.rect).DefaultIfEmpty(fallback).First();
        DeskRect rack = PropOr(DeskHomeMap.StampRack, new DeskRect(mat.CentreX - mat.Width / 2f, mat.CentreY + mat.Height / 2f + 0.06f, 0.1f, 0.05f));
        DeskRect bell = PropOr(DeskHomeMap.Bell, new DeskRect(mat.CentreX + mat.Width / 3f, mat.CentreY + mat.Height / 2f + 0.08f, 0.06f, 0.06f));
        DeskRect deal = PropOr(DeskHomeMap.DealTray, new DeskRect(mat.CentreX + mat.Width / 2f + 0.12f, mat.CentreY, 0.1f, 0.1f));
        float back = DeskLayout.TryBackStep(out float stepY) ? stepY + 0.04f : mat.CentreY + mat.Height / 2f + 0.1f;
        var vias = new[]
        {
            ("rack", new Vector2(rack.CentreX, rack.CentreY)), ("counter", new Vector2(mat.CentreX, back)),
            ("tray", new Vector2(deal.CentreX, deal.CentreY)), ("offdesk", new Vector2(mat.CentreX, mat.CentreY - mat.Height / 2f - 0.4f)),
        };
        string[] drops = { "mid", "cornerNL", "cornerFR", "edgeL", "onThing", "rack", "counterObj", "offDesk" };

        int drags = 0, carryBad = 0, restBad = 0, glideBad = 0, forbidBad = 0, hoverBad = 0, taken = 0;
        float carryWorst = 0f, restWorst = 0f;
        var carryLog = new List<string>();
        var restLog = new List<string>();
        var glideLog = new List<string>();
        var forbidLog = new List<string>();
        var hoverLog = new List<string>();
        int stills = 0;

        foreach (FeelThing t in things)
        {
            // ---- hover (R5) ----
            yield return FeelView(runner, view, desk);
            yield return QaGame.Until(() => !t.Sliding, 5f, t.Label + " to settle");
            Camera hc = QaGame.PointerCamera();
            Vector2 hp = FeelPress(tray, t, hc);
            yield return input.MoveTo(OnScreen(hp + new Vector2(0f, 200f)), 4);
            yield return QaGame.Frames(10);
            float a0 = DrawnArea(t, hc);
            Vector3 p0 = t.T.position;
            yield return input.MoveTo(hp, 6);
            float aMax = a0;
            for (int i = 0; i < 20; i++)
            {
                yield return QaGame.Frames(1);
                aMax = Mathf.Max(aMax, DrawnArea(t, hc));
            }
            float grow = a0 > 0f ? aMax / a0 - 1f : 0f, hoverMove = (t.T.position - p0).magnitude;
            if (grow > HoverShare || hoverMove > 0.001f)
            {
                hoverBad++;
                hoverLog.Add(string.Format(CultureInfo.InvariantCulture, "{0}: area +{1:0.0}%, moved {2:0.0} mm", t.Label, grow * 100f, hoverMove * 1000f));
            }

            for (int d = 0; d < drops.Length; d++)
            {
                if (t.Paper != null && !Papers().Contains(t.Paper))
                    break;
                yield return FeelView(runner, view, desk);
                yield return QaGame.Until(() => !t.Sliding, 5f, t.Label + " to settle");
                if (t.Folder != null && t.Folder.Pocketed)
                    break;
                bool pressable = false;
                yield return Uncover(runner, tray, t, things, FramePx(QaGame.PointerCamera(), new Vector2(mat.CentreX - mat.Width / 4f, mat.CentreY + mat.Height / 4f)), v => pressable = v);
                if (!pressable)
                {
                    carryBad++;
                    carryLog.Add($"{t.Label}>{drops[d]}: no point of it shows on top, even with the thing over it moved off");
                    continue;
                }
                Camera cam = QaGame.PointerCamera();
                Vector2 press = FeelPress(tray, t, cam);
                if (!FeelFootprint(t, out DeskRect fp))
                    continue;
                Ray pressRay = cam.ScreenPointToRay(press);
                Vector2 pressFrame = new Vector2(fp.CentreX, fp.CentreY);
                if (new Plane(Vector3.up, DeskLayout.Frame.Point(Vector2.zero)).Raycast(pressRay, out float enter))
                    pressFrame = DeskLayout.Frame.Local(pressRay.GetPoint(enter));
                Vector2 toCentre = new Vector2(fp.CentreX, fp.CentreY) - pressFrame;
                float hw = fp.Width / 2f + 0.01f, hh = fp.Height / 2f + 0.01f;
                FeelThing other = things.FirstOrDefault(o => o != t);
                Vector2 centre;
                switch (drops[d])
                {
                    case "mid": centre = new Vector2(mat.CentreX, mat.CentreY); break;
                    case "cornerNL": centre = new Vector2(mat.CentreX - mat.Width / 2f + hw, mat.CentreY - mat.Height / 2f + hh); break;
                    case "cornerFR": centre = new Vector2(mat.CentreX + mat.Width / 2f - hw, mat.CentreY + mat.Height / 2f - hh); break;
                    case "edgeL": centre = new Vector2(mat.CentreX - mat.Width / 2f, mat.CentreY); break;
                    case "onThing":
                        centre = other != null && FeelFootprint(other, out DeskRect of) ? new Vector2(of.CentreX, of.CentreY) : new Vector2(mat.CentreX, mat.CentreY);
                        break;
                    case "rack": centre = new Vector2(rack.CentreX, rack.CentreY) + toCentre; break; // the pointer on the rack
                    case "counterObj": centre = new Vector2(bell.CentreX, bell.CentreY) + toCentre; break;
                    default: centre = new Vector2(mat.CentreX + mat.Width / 2f + 0.5f, mat.CentreY - mat.Height / 2f - 0.3f) + toCentre; break;
                }
                Vector2 target = OnScreen(FramePx(cam, centre - toCentre));
                (string viaName, Vector2 viaFrame) = vias[d % vias.Length];
                Vector2 via = OnScreen(FramePx(cam, viaFrame));

                // ---- the carry, watched at each frame's end ----
                bool watching = true, began = false;
                float worst = 0f;
                int worstFrame = 0, frames = 0;
                DeskDraggable drag = t.Drag;
                Vector3 releaseHeld = Vector3.zero, releaseRoot = Vector3.zero;
                Matrix4x4 releaseVp = Matrix4x4.identity;
                runner.StartCoroutine(WatchCarry());
                IEnumerator WatchCarry()
                {
                    var eof = new WaitForEndOfFrame();
                    while (watching)
                    {
                        yield return eof;
                        if (!drag.IsDragging || drag.DragCamera == null)
                            continue;
                        began = true;
                        frames++;
                        Camera c = drag.DragCamera;
                        Vector3 held = t.T.position - drag.GrabOffset;
                        held += Vector3.up * (drag.GrabHeight - Vector3.Dot(held - DeskLayout.Frame.Point(Vector2.zero), Vector3.up));
                        Vector3 s = c.WorldToScreenPoint(held);
                        float err = Vector2.Distance(new Vector2(s.x, s.y), input.Mouse.position.ReadValue());
                        if (err > worst)
                        {
                            worst = err;
                            worstFrame = frames;
                        }
                        releaseHeld = held;
                        releaseRoot = t.T.position;
                        releaseVp = c.projectionMatrix * c.worldToCameraMatrix;
                    }
                }
                bool still = desk && stills < 8 && drags < 2;
                input.Set(press, false);
                yield return QaGame.Frames(2);
                GameObject top = QaGame.TopAt(press);
                string state = $"drag enabled {t.Drag.enabled}, sliding {t.Sliding}, docked {(t.Paper != null && t.Paper.IsDocked)}, holding {HoldRegistry.Desk.IsHolding}";
                input.Set(press, true);
                yield return QaGame.Frames(3);
                yield return FixedStep(input.MoveTo(Vector2.Lerp(press, via, 0.5f), 10));
                if (still)
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"dragFeel_{drags}_a_carry.png"));
                yield return FixedStep(input.MoveTo(via, 10));
                if (still)
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"dragFeel_{drags}_b_via_{viaName}.png"));
                yield return FixedStep(input.MoveTo(target, 16));
                yield return FixedStep(QaGame.Frames(3));
                if (still)
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"dragFeel_{drags}_c_before_release_{drops[d]}.png"));
                watching = false;
                yield return null;
                Vector2 releasePx = FeelScreen(releaseVp, releaseHeld);
                Vector3 heldFromRoot = releaseHeld - releaseRoot;
                input.Set(target, false);

                // ---- after the release: the held point per frame, through the release frame's camera ----
                var path = new List<Vector2> { releasePx };
                int quiet = 0;
                yield return FixedStep(Track());
                IEnumerator Track()
                {
                    for (int f = 0; f < 60 && quiet < 6; f++)
                    {
                        yield return null;
                        Vector2 now = FeelScreen(releaseVp, t.T.position + heldFromRoot);
                        quiet = Vector2.Distance(now, path[path.Count - 1]) < 0.3f && !t.Sliding ? quiet + 1 : 0;
                        path.Add(now);
                    }
                }
                if (still)
                    runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"dragFeel_{drags}_d_rest_{drops[d]}.png"));
                if (still)
                    stills += 4;
                drags++;

                string tag = $"{t.Label}>{drops[d]} via {viaName}";
                if (!began)
                {
                    carryBad++;
                    carryLog.Add($"{tag}: the drag never began (the press at {press.x:0},{press.y:0} met {(top != null ? top.name : "nothing")}, the desk view {(view.IsOn ? "on" : "off")}; at the press: {state})");
                    continue;
                }
                if (worst > CarryPx)
                {
                    carryBad++;
                    carryLog.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0.0} px at frame {2} of {3}", tag, worst, worstFrame, frames));
                }
                carryWorst = Mathf.Max(carryWorst, worst);

                bool took = t.Paper != null ? (!Papers().Contains(t.Paper) || t.Paper.IsDocked || t.Paper.Zone != DeskZone.Desk) : t.Folder.Pocketed;
                if (took)
                {
                    taken++;
                    glideLog.Add(tag + ": taken by a target");
                    continue;
                }
                FeelFootprint(t, out DeskRect restRect);
                float total = Vector2.Distance(path[0], path[path.Count - 1]);
                float maxStep = 0f;
                int first = -1, last = -1;
                for (int i = 1; i < path.Count; i++)
                {
                    float stepPx = Vector2.Distance(path[i], path[i - 1]);
                    maxStep = Mathf.Max(maxStep, stepPx);
                    if (stepPx > 0.3f)
                    {
                        if (first < 0)
                            first = i;
                        last = i;
                    }
                }
                float seconds = first < 0 ? 0f : (last - first + 1) / (float)SeqRecorder.Fps;
                // R2 judged by where the footprint lay at the release (the root there), R4 by where it lies now
                DeskRect atRelease = new DeskRect(restRect.CentreX + DeskLayout.Frame.Local(releaseRoot).x - DeskLayout.Frame.Local(t.T.position).x,
                                                  restRect.CentreY + DeskLayout.Frame.Local(releaseRoot).y - DeskLayout.Frame.Local(t.T.position).y, restRect.Width, restRect.Height);
                bool valid = Forbidden(atRelease, props) == null;
                if (valid)
                {
                    restWorst = Mathf.Max(restWorst, total);
                    if (total > RestPx)
                    {
                        restBad++;
                        restLog.Add(string.Format(CultureInfo.InvariantCulture, "{0}: moved {1:0.0} px from where it was dropped on the mat", tag, total));
                    }
                }
                // A glide is timed by its frames over 0.3 px; under 6 px the spring's last frames fall below that and the time reads short (2 px read 0.10 s of a 0.25 s carry).
                else if (total > 6f && (maxStep > TeleportShare * total || seconds < GlideMin || seconds > GlideMax))
                {
                    glideBad++;
                    glideLog.Add(string.Format(CultureInfo.InvariantCulture, "{0} ({1}): {2:0} px in {3:0.00} s, largest frame step {4:0} px", tag, Forbidden(atRelease, props), total, seconds, maxStep));
                }
                string bad = Forbidden(restRect, props);
                if (bad != null)
                {
                    forbidBad++;
                    DeskRect m = DeskLayout.Mat.Rect;
                    float over = Mathf.Max(Mathf.Max(m.CentreX - m.Width / 2f - (restRect.CentreX - restRect.Width / 2f), restRect.CentreX + restRect.Width / 2f - (m.CentreX + m.Width / 2f)),
                                           Mathf.Max(m.CentreY - m.Height / 2f - (restRect.CentreY - restRect.Height / 2f), restRect.CentreY + restRect.Height / 2f - (m.CentreY + m.Height / 2f)));
                    forbidLog.Add(string.Format(CultureInfo.InvariantCulture, "{0}: rests {1} (past the mat edge by {2:0} mm; {3:0.000}x{4:0.000} m)", tag, bad, over * 1000f, restRect.Width, restRect.Height));
                }
            }
        }
        input.Set(input.Position, false);

        string view0 = desk ? "desk view" : "office view";
        string Head(int bad) => string.Format(CultureInfo.InvariantCulture, "{0}: {1} of {2} drags wrong ({3} things, {4} taken by a target)", view0, bad, drags, things.Count, taken);
        runner.Assert(id + ".carry", DragFeelOwner, drags > 0 && carryBad == 0, Head(carryBad) + string.Format(CultureInfo.InvariantCulture, ", worst {0:0.0} px", carryWorst),
                      $"R1: the held point stays under the pointer every frame, within {CarryPx} px. " + string.Join("; ", carryLog));
        runner.Assert(id + ".rest", DragFeelOwner, drags > 0 && restBad == 0, Head(restBad) + string.Format(CultureInfo.InvariantCulture, ", worst {0:0.0} px", restWorst),
                      $"R2: a drop wholly on the mat rests where it was dropped, within {RestPx} px. " + string.Join("; ", restLog));
        runner.Assert(id + ".glide", DragFeelOwner, drags > 0 && glideBad == 0, Head(glideBad),
                      $"R4: a drop off the mat glides back in {GlideMin} to {GlideMax} s, no frame step over {TeleportShare:0.0} of the way. " + string.Join("; ", glideLog));
        runner.Assert(id + ".forbidden", DragFeelOwner, drags > 0 && forbidBad == 0, Head(forbidBad), "R4: every rest lies wholly on the mat, clear of the props. " + string.Join("; ", forbidLog));
        runner.Assert(id + ".hover", DragFeelOwner, things.Count > 0 && hoverBad == 0, $"{view0}: {hoverBad} of {things.Count} things changed on hover",
                      $"R5: hover changes the drawn area under {HoverShare * 100f:0} % and moves nothing. " + string.Join("; ", hoverLog));
        Report(runner, $"== deskDragFeel {id}: carry [{string.Join("; ", carryLog)}] rest [{string.Join("; ", restLog)}] glide [{string.Join("; ", glideLog)}] forbidden [{string.Join("; ", forbidLog)}] hover [{string.Join("; ", hoverLog)}]");
    }

    /// <summary>
    /// <c>deskPressProbe</c> (text "desk" or "office"): the first press after a hover must start the carry. For the passport,
    /// another paper and the folder, three ways a player presses after the pointer rested on the thing for 20 frames:
    /// (a) press and move, (b) a 1 px move, then press and move, (c) press, hold 10 frames, then move. Asserts
    /// <c>pressProbe.&lt;view&gt;</c>: every press began the carry of the thing pressed (no other thing moved). Each press is
    /// logged with every raycast hit under it (name, distance) to stamp_report.txt.
    /// </summary>
    private static IEnumerator PressProbeOp(QaRunner runner, QaStep step)
    {
        yield return null;
        bool desk = !string.Equals(step.text, "office", System.StringComparison.OrdinalIgnoreCase);
        string id = "pressProbe." + (desk ? "desk" : "office");
        DeskStampTray tray = Tray();
        DeskView view = QaGame.Find<DeskView>();
        QaInput input = runner.Input;
        DeskRulebook rb = Folder();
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
        var all = new List<FeelThing>(things);
        var wrong = new List<string>();
        var log = new List<string>();
        foreach (FeelThing t in things)
            foreach (char how in "abc")
            {
                yield return FeelView(runner, view, desk);
                yield return QaGame.Until(() => !all.Any(o => o.Sliding), 5f, "the things to settle");
                bool pressable = false;
                yield return Uncover(runner, tray, t, all, FramePx(QaGame.PointerCamera(), DeskLayout.Mat.Rect is DeskRect m ? new Vector2(m.CentreX - m.Width / 4f, m.CentreY + m.Height / 4f) : Vector2.zero), v => pressable = v);
                Camera cam = QaGame.PointerCamera();
                Vector2 press = FeelPress(tray, t, cam);
                if (!pressable)
                {
                    wrong.Add($"{t.Label} ({how}): no point of it shows on top, even with the thing over it moved off");
                    continue;
                }
                yield return input.MoveTo(press, 6);
                yield return QaGame.Frames(20); // the pointer rests on it: a hover
                if (how == 'b')
                {
                    press += new Vector2(1f, 0f);
                    input.Set(press, false);
                    yield return QaGame.Frames(1);
                }
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                UnityEngine.EventSystems.EventSystem.current.RaycastAll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = press }, hits);
                string under = string.Join(", ", hits.Take(4).Select(h => string.Format(CultureInfo.InvariantCulture, "{0}/{1} d{2:0.0000}", h.gameObject.transform.parent != null ? h.gameObject.transform.parent.name : "-", h.gameObject.name, h.distance)));
                var before = all.ToDictionary(o => o, o => o.T.position);
                bool began = false;
                FeelThing moved = null;
                input.Set(press, true);
                yield return QaGame.Frames(how == 'c' ? 10 : 1);
                for (int k = 1; k <= 8; k++)
                {
                    input.Set(press + new Vector2(0f, 8f * k), true);
                    yield return QaGame.Frames(1);
                    began |= t.Drag.IsDragging;
                    moved ??= all.FirstOrDefault(o => o.Drag.IsDragging);
                }
                input.Set(input.Position, false);
                yield return QaGame.Frames(20);
                FeelThing shifted = all.Where(o => o != t).FirstOrDefault(o => (o.T.position - before[o]).magnitude > 0.005f);
                string line = $"{t.Label} ({how}): began {began}, dragged {(moved != null ? moved.Label : "none")}, other moved {(shifted != null ? shifted.Label : "none")}; under the press: {under}";
                log.Add(line);
                if (!began || shifted != null)
                    wrong.Add(line);
            }
        Report(runner, $"== deskPressProbe {id}: " + string.Join(" | ", log));
        runner.Assert(id, DragFeelOwner, things.Count > 0 && wrong.Count == 0, $"{(desk ? "desk" : "office")} view: {wrong.Count} of {log.Count} first presses after a hover began no carry of the thing pressed",
                      "a press that then moves starts the carry of the thing under the pointer on the first try, after a hover, by any of three press ways. " + string.Join(" | ", wrong));
    }
}
#endif

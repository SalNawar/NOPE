#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// DOC-HANDLE's rig op <c>handbackDesk</c> (fix-stamped-passport-flash, the owner's videos of 2026-12-02 01:49 and 01:52):
/// the stamped passport on the mat in the desk view, touched by plain mouse input only. <c>text</c> picks the leg:
/// <list type="bullet">
/// <item><c>hover</c>: pointer moves only (no button): onto the passport, rest, three small moves, off, back, rest, off.
/// Asserts <c>.size</c> (the drawn height stays within 3 % of rest on every frame: hover never changes a paper's size)
/// and <c>.shown</c> (no frame without the paper drawn).</item>
/// <item><c>click</c> / <c>hold</c>: a click, or a press held 0.3 s without moving: the paper lifts to read and stays
/// lifted for 40 frames (<c>.stays</c>), its drawn size never shrinks on the way up (<c>.noFlash</c>), <c>.shown</c>;
/// a second click puts it back.</item>
/// <item><c>drag</c>: one press-drag-release to <c>target</c> "counter" (the counter strip's point, as stampHandBack),
/// else the screen point (<c>x2</c>, <c>y2</c>, shares, y from the bottom). Asserts <c>.follow</c> (the held point
/// within 12 px at 1080p of the pointer on every held frame after the second), <c>.noGrow</c> (never above 105 % of
/// rest), <c>.shown</c>, and <c>.result</c>: <c>n</c> 1 the papers are handed back; <c>n</c> 0 either handed back or the
/// passport rests clear of the stamp rack.</item>
/// <item><c>drops</c> (desk-papers-land, the wide desk view): one real drag per place in <c>target</c>
/// ("name@x,y=hand|mat;...", screen shares, y from the bottom). Asserts <c>.&lt;name&gt;</c>: "hand" places (the counter
/// strip and its objects) hand back; "mat" places (the stamp rack, places neither mat nor counter) glide back wholly onto
/// the mat with no hand-back. A hand-back ends the leg.</item>
/// </list>
/// Every frame goes to handback_desk.tsv; each leg records a 30 fps sequence (seq/&lt;name&gt;) for a look.
/// </summary>
public static class HandbackDeskOps
{
    private const string Owner = "DOC-HANDLE";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("handbackDesk", Op);

    private struct Sample
    {
        public int Frame;
        public Vector2 Pointer;
        public bool Down;
        public float H, Read, HeldPx;
        public int Shown;
        public Vector2 Root;
        public bool OverCounter;
        public string State;
        /// <summary>lift-fit: the framed page on the screen (px, y up; a paper that is no open booklet: the whole sheet), the other half's cut share and its height on the screen (px, clamped to the screen), and the drawn part's height on the screen (clamped).</summary>
        public Rect Page;
        public float Cut, Other, Visible;
    }

    /// <summary>lift-fit (the owner, 2026-12-03: "too zoomed in"): the margin a lifted paper keeps under the top (a share of the screen's height) and at each side (a share of its width).</summary>
    private const float FitMargin = 0.06f, FitSide = 0.025f;

    private static IEnumerator Op(QaRunner runner, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "leg" : step.name);
        string mode = (step.text ?? "hover").Trim().ToLowerInvariant();
        string id = "handbackDesk." + name;
        DeskStampTray tray = QaGame.Find<DeskStampTray>();
        Camera cam = QaGame.PointerCamera();
        DeskDocument paper = tray != null ? UnityEngine.Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude).FirstOrDefault(p => p.Index == tray.Passport) : null;
        if (paper == null || cam == null || runner.Input == null)
        {
            runner.Assert(id + ".setup", Owner, false, "no passport, camera or virtual mouse", string.Empty);
            yield break;
        }
        float scale = 1080f / Screen.height;
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.12f);
        yield return runner.Input.MoveTo(away, 6);
        yield return QaGame.Frames(20);
        float h0 = DrawnHeight(paper, cam);
        Vector2 on = PressPoint(paper, cam);
        var samples = new List<Sample>();
        var dropped = new List<(string place, bool wantHand, bool hand, bool onMat, string note)>();
        bool handedBack = false;
        int decidedAt = -1;
        void OnDecided(DeskStamp verdict)
        {
            handedBack = true;
            decidedAt = samples.Count;
        }
        tray.Decided += OnDecided;
        GameManager game = QaGame.Find<GameManager>();
        CaseInstance inst = game != null ? game.ActiveCase : null;
        Log(runner, $"== handbackDesk {name} ({mode}) at {Screen.width}x{Screen.height}: passport {paper.Index}, rest height {h0 * scale:0.0} px@1080, press point ({on.x:0},{on.y:0}) meets {Where(QaGame.TopAt(on))}, inspect {paper.Inspecting}");

        if (mode == "drag" || mode == "drops")
            Log(runner, "   counter zone by screen height at x 0.5 and 0.83: " + ZoneRow(cam));
        runner.Recorder.CaptureWidth = SeqRecorder.DefaultWidth;
        runner.Recorder.Begin(Path.Combine(runner.OutDir, "seq", name));
        int old = Time.captureFramerate;
        PaperRealSizes knobs = null;
        float liftSeconds = 0f;
        Time.captureFramerate = SeqRecorder.Fps;
        try
        {
            IEnumerator Watch(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    yield return new WaitForEndOfFrame();
                    Sample m = Measure(paper, cam, runner.Input);
                    bool turn = samples.Count > 0 && (samples[samples.Count - 1].Shown != m.Shown || samples[samples.Count - 1].State?.Contains("alone 1") != m.State?.Contains("alone 1"));
                    if (samples.Count % 6 == 0 || turn)
                        Capture(runner, name, samples.Count, paper, turn);
                    samples.Add(m);
                    yield return null;
                }
            }
            IEnumerator MoveWatched(Vector2 to, int frames, bool down)
            {
                Vector2 from = runner.Input.Position;
                for (int i = 1; i <= frames; i++)
                {
                    runner.Input.Set(Vector2.Lerp(from, to, i / (float)frames), down);
                    yield return Watch(1);
                }
            }

            switch (mode)
            {
                case "hover":
                    yield return MoveWatched(on, 8, false);
                    yield return Watch(30);
                    for (int k = 0; k < 3; k++)
                    {
                        yield return MoveWatched(on + new Vector2(4f * (k + 1), -3f * k), 3, false);
                        yield return Watch(10);
                    }
                    yield return MoveWatched(away, 8, false);
                    yield return Watch(15);
                    yield return MoveWatched(on, 8, false);
                    yield return Watch(40);
                    yield return MoveWatched(away, 8, false);
                    yield return Watch(20);
                    break;
                case "drops":
                    // one press-drag-release per place (target "name@x,y=hand|mat;...", shares, y from the bottom); a hand-back ends the leg
                    foreach (string spec in (step.target ?? string.Empty).Split(';').Select(p => p.Trim()).Where(p => p.Length > 0))
                    {
                        string place = spec.Split('@')[0];
                        string[] xy = spec.Split('@')[1].Split('=')[0].Split(',');
                        bool wantHand = spec.EndsWith("=hand", StringComparison.OrdinalIgnoreCase);
                        Vector2 dropAt = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture) * Screen.width, float.Parse(xy[1], CultureInfo.InvariantCulture) * Screen.height);
                        Vector2 from = PressPoint(paper, cam);
                        yield return MoveWatched(from, 6, false);
                        runner.Input.Set(from, true);
                        yield return Watch(2);
                        yield return MoveWatched(dropAt, 18, true);
                        yield return Watch(3);
                        runner.Input.Set(dropAt, false);
                        string under = Where(QaGame.TopAt(dropAt));
                        yield return Watch(30);
                        bool left = handedBack || (game != null && game.ActiveCase != inst);
                        bool onMat = !left && paper != null && paper.Zone == DeskZone.Desk && OnMat(paper);
                        dropped.Add((place, wantHand, left, onMat, $"from ({from.x:0},{from.y:0}) to ({dropAt.x:0},{dropAt.y:0}) over {under}: handed back {left}, {(left ? "gone" : $"zone {paper.Zone}, wholly on the mat {onMat}")}"));
                        Log(runner, $"   drop {place}: " + dropped[dropped.Count - 1].note);
                        if (left)
                            break;
                        yield return MoveWatched(away, 6, false);
                    }
                    break;
                case "click":
                case "hold":
                    yield return MoveWatched(on, 8, false);
                    // lift-fit: the lift's pose is a function of its clock alone; a one-second clock lets the measure sample it about 20 times (at 0.18 s the editor drew it in 3 frames)
                    knobs = ((DeskConfigSO)QaGame.Field(paper, "_config")).readClose;
                    liftSeconds = knobs.seconds;
                    knobs.seconds = 1f;
                    runner.Input.Set(on, true);
                    yield return Watch(mode == "hold" ? 9 : 2);
                    runner.Input.Set(on, false);
                    yield return Watch(60);
                    knobs.seconds = liftSeconds;
                    break;
                default:
                    Vector2 to = Target(step, tray);
                    yield return MoveWatched(on, 6, false);
                    runner.Input.Set(on, true);
                    yield return Watch(2);
                    yield return MoveWatched(to, 18, true);
                    yield return Watch(3);
                    runner.Input.Set(to, false);
                    Log(runner, $"   dragged from ({on.x:0},{on.y:0}) to ({to.x:0},{to.y:0}), under the release {Where(QaGame.TopAt(to))}");
                    yield return Watch(60);
                    break;
            }
        }
        finally
        {
            if (knobs != null)
                knobs.seconds = liftSeconds;
            Time.captureFramerate = old;
            runner.Recorder.Stop();
            tray.Decided -= OnDecided;
        }
        if (game != null && game.ActiveCase != inst)
            handedBack = true;

        WriteTsv(runner, name, samples, scale);
        // after a hand-back the papers leave the desk: only the frames before it count
        List<Sample> before = decidedAt >= 0 ? samples.Take(decidedAt).ToList() : samples;
        int gone = before.Count(s => s.Shown == 0 || s.H <= 0f);
        string goneAt = string.Join(",", before.Where(s => s.Shown == 0 || s.H <= 0f).Select(s => s.Frame).Take(12));
        runner.Assert(id + ".shown", Owner, gone == 0, $"{gone} of {before.Count} frames without the passport drawn{(gone > 0 ? " (frames " + goneAt + ")" : string.Empty)}{(decidedAt >= 0 ? $", handed back at sample {decidedAt}" : string.Empty)}", "no frame, ever, in which a paper that exists is not drawn");

        switch (mode)
        {
            case "hover":
            {
                float worst = samples.Where(s => s.H > 0f).Select(s => Mathf.Abs(s.H / h0 - 1f)).DefaultIfEmpty(0f).Max();
                int big = samples.Count(s => s.H > h0 * 1.03f);
                runner.Assert(id + ".size", Owner, worst <= 0.03f, $"largest size change {worst * 100f:0.0} % of rest, {big} frames above 103 %, largest lift clock {samples.Max(s => s.Read):0.00}", "hover alone never changes the size of a paper (the owner, 2026-12-02)");
                break;
            }
            case "click":
            case "hold":
            {
                int up = samples.FindIndex(s => s.Read >= 1f);
                bool stays = up >= 0 && samples.Skip(up).All(s => s.Read >= 1f);
                runner.Assert(id + ".stays", Owner, stays, up < 0 ? $"never lifted (largest clock {samples.Max(s => s.Read):0.00})" : $"lifted at frame {up}, {samples.Skip(up).Count(s => s.Read < 1f)} later frames below it", "a plain click lifts the paper to read and it stays lifted until the next click");
                int drops = 0;
                for (int i = 1; i < samples.Count; i++)
                    if (samples[i].H < samples[i - 1].H * 0.99f && samples[i - 1].H > h0 * 1.03f)
                        drops++;
                runner.Assert(id + ".noFlash", Owner, drops == 0, $"{drops} frames where the lifted paper shrank, end height {samples[samples.Count - 1].H / h0 * 100f:0} % of rest", "the lift rises once and holds: no flash");
                FitAsserts(runner, id, paper, samples, scale);
                // put it back: a second click where the pointer is
                yield return runner.Input.Play(QaPaths.Click(runner.Input.Position));
                for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end && (float)QaGame.Field(paper, "_readNow") > 0f;)
                    yield return null;
                yield return runner.Input.MoveTo(away, 6);
                Log(runner, $"   after the second click: lift clock {(float)QaGame.Field(paper, "_readNow"):0.00}");
                break;
            }
            case "drops":
            {
                runner.Assert(id + ".places", Owner, dropped.Count > 0, $"{dropped.Count} drops: {string.Join(", ", dropped.Select(d => d.place))}", "every place of the leg was reached by a real drag");
                foreach ((string place, bool wantHand, bool hand, bool onMat, string note) in dropped)
                    runner.Assert(id + "." + place, Owner, wantHand ? hand : !hand && onMat, note,
                        wantHand ? "a stamped passport dropped on the counter strip or an object on it is handed back in one drag" : "a drop on the stamp rack or on a place that is neither mat nor counter glides back wholly onto the mat, no hand-back");
                break;
            }
            default:
            {
                // over the mat the held point stays under the pointer; over the counter strip (past the desk's drag area) it waits at the mat's far edge and the drop hands back (reported)
                List<Sample> held = samples.Where(s => s.Down && s.HeldPx > 0f).ToList();
                List<Sample> overMat = held.Where(s => !s.OverCounter).ToList();
                float worstHeld = overMat.Select(s => s.HeldPx).DefaultIfEmpty(0f).Max() * scale;
                float worstCounter = held.Where(s => s.OverCounter).Select(s => s.HeldPx).DefaultIfEmpty(0f).Max() * scale;
                runner.Assert(id + ".follow", Owner, overMat.Count > 0 && worstHeld <= 12f, $"held point at most {worstHeld:0.0} px@1080 from the pointer over {overMat.Count} held frames over the mat; over the counter strip {worstCounter:0} px ({held.Count - overMat.Count} frames)", "press and drag carries the paper under the pointer at once");
                float most = samples.Where(s => s.Down).Select(s => s.H / h0).DefaultIfEmpty(1f).Max();
                runner.Assert(id + ".noGrow", Owner, most <= 1.05f, $"largest drawn height while held {most * 100f:0} % of rest", "no jump to the reading size while carried");
                bool clearOfRack = paper != null && !Overlaps(QaGame.ScreenRect(paper.Sheet.gameObject), tray.Rack != null ? QaGame.ScreenRect(tray.Rack.gameObject) : null);
                bool ok = step.n == 1 ? handedBack : handedBack || clearOfRack;
                runner.Assert(id + ".result", Owner, ok, $"handed back {handedBack}; passport {(paper != null ? paper.Zone.ToString() : "gone")}, clear of the rack {clearOfRack}", step.n == 1 ? "a stamped passport dropped on the counter strip is handed back in one drag" : "a drop on the rack or a counter object hands back or the paper returns to the mat");
                break;
            }
        }
    }

    private static Vector2 Target(QaStep step, DeskStampTray tray)
    {
        if (string.Equals((step.target ?? string.Empty).Trim(), "counter", StringComparison.OrdinalIgnoreCase))
        {
            var desk = QaGame.Find<DeskController>();
            var counter = desk != null ? QaGame.Field(desk, "counter") as DeskCounter : null;
            Camera cam = QaGame.PointerCamera();
            if (counter != null && cam != null)
            {
                Vector3 s = cam.WorldToScreenPoint(counter.Strip.position);
                if (s.z > 0f && s.x > 0f && s.y > 0f && s.x < Screen.width && s.y < Screen.height)
                    return s;
            }
        }
        return new Vector2(step.x2 * Screen.width, step.y2 * Screen.height);
    }

    /// <summary>A point on the passport's data page (the lower half) that the pointer meets on the passport, else its middle.</summary>
    private static Vector2 PressPoint(DeskDocument paper, Camera cam)
    {
        foreach (float v in new[] { -0.25f, -0.15f, 0.25f, 0f })
        {
            Vector3 s = cam.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3(0.1f * paper.Size.x, v * paper.Size.y, 0f)));
            GameObject top = s.z > 0f ? QaGame.TopAt(s) : null;
            if (top != null && top.transform.IsChildOf(paper.transform))
                return s;
        }
        Vector3 c = cam.WorldToScreenPoint(paper.Sheet.position);
        return c;
    }

    /// <summary>The sheet's drawn height on the screen (px): its four corners as the sheet is drawn now.</summary>
    private static float DrawnHeight(DeskDocument paper, Camera cam)
    {
        if (paper == null || paper.Sheet == null)
            return 0f;
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = cam.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3(((i & 1) == 0 ? -0.5f : 0.5f) * paper.Size.x, ((i & 2) == 0 ? -0.5f : 0.5f) * paper.Size.y, 0f)));
            if (w.z <= 0f)
                return 0f;
            lo = Mathf.Min(lo, w.y);
            hi = Mathf.Max(hi, w.y);
        }
        return hi - lo;
    }

    private static Sample Measure(DeskDocument paper, Camera cam, QaInput input)
    {
        // the pointer the game read this frame (the virtual mouse's state), not the one set for the next frame
        UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
        var s = new Sample { Frame = Time.frameCount, Pointer = mouse != null ? mouse.position.ReadValue() : input.Position, Down = input.Down };
        if (paper == null)
            return s;
        s.H = DrawnHeight(paper, cam);
        // drawn this frame: an enabled renderer of the paper's solid or face that a camera rendered
        s.Shown = paper.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled && r.isVisible && r.GetComponent<TMPro.TMP_Text>() == null && r.bounds.size.sqrMagnitude > 1e-8f);
        s.Read = (float)QaGame.Field(paper, "_readNow");
        var desk = QaGame.Find<DeskController>();
        var counter = desk != null ? QaGame.Field(desk, "counter") as DeskCounter : null;
        var surface = desk != null ? QaGame.Field(desk, "surface") as DeskSurface : null;
        s.OverCounter = counter != null && surface != null && surface.TryProject(cam, s.Pointer, out Vector3 onDesk) && counter.Contains(onDesk);
        Vector3 root = cam.WorldToScreenPoint(paper.transform.position);
        s.Root = new Vector2(root.x, root.y);
        DeskDraggable drag = paper.Drag;
        if (drag != null && drag.IsDragging)
        {
            Vector3 heldPoint = paper.transform.position - drag.GrabOffset;
            Vector3 hp = cam.WorldToScreenPoint(heldPoint);
            s.HeldPx = hp.z > 0f ? Vector2.Distance(new Vector2(hp.x, hp.y), s.Pointer) : 9999f;
        }
        PageOnScreen(paper, cam, ref s);
        s.State = string.Format(CultureInfo.InvariantCulture, "over {0} pointerOn {1} pinned {2} alone {3} insp {4} hold {5} drag {6} zone {7} top {8}",
            Flag(paper, "_over"), Flag(paper, "_pointerOn"), Flag(paper, "_pinned"), Flag(paper, "_alone"), paper.Inspecting ? 1 : 0,
            HoldRegistry.Desk.IsHolding ? 1 : 0, drag != null && drag.IsDragging ? 1 : 0, paper.Zone, Where(QaGame.TopAt(input.Position)));
        return s;
    }

    /// <summary>
    /// lift-fit: the framed page's screen box (all four corners), the other half's cut share and on-screen height, and the drawn
    /// part's on-screen height. An open booklet frames the page the lift latched (_upperPage): the data page under the spine or
    /// the visa page over it; the other half is drawn less its cut (the code's _cut; code without it: _alone, all or none).
    /// </summary>
    private static void PageOnScreen(DeskDocument paper, Camera cam, ref Sample s)
    {
        if (paper.Sheet == null)
            return;
        float hh = paper.Size.y / 2f, hw = paper.Size.x / 2f;
        PaperCover cover = QaGame.Field(paper, "cover") as PaperCover;
        bool booklet = (FormFrame)QaGame.Field(paper, "_frame") == FormFrame.Booklet && cover != null && !cover.IsShut;
        float spine = booklet ? (float)typeof(DeskDocument).GetMethod("SpineY", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(paper, null) : 0f;
        bool upper = Flag(paper, "_upperPage") == 1;
        float cut = typeof(DeskDocument).GetField("_cut", BindingFlags.NonPublic | BindingFlags.Instance) is FieldInfo f ? (float)f.GetValue(paper) : Flag(paper, "_alone") == 1 ? 1f : 0f;
        Rect Box(float y0, float y1)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 w = cam.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3((i & 1) == 0 ? -hw : hw, (i & 2) == 0 ? y0 : y1, 0f)));
                x0 = Mathf.Min(x0, w.x); x1 = Mathf.Max(x1, w.x); v0 = Mathf.Min(v0, w.y); v1 = Mathf.Max(v1, w.y);
            }
            return Rect.MinMaxRect(x0, v0, x1, v1);
        }
        float OnScreen(Rect r) => Mathf.Max(0f, Mathf.Min(r.yMax, Screen.height) - Mathf.Max(r.yMin, 0f));
        s.Cut = booklet ? cut : 0f;
        s.Page = !booklet ? Box(-hh, hh) : upper ? Box(spine, hh) : Box(-hh, spine);
        Rect other = !booklet ? default : upper ? Box(-hh + (spine + hh) * cut, spine) : Box(spine, hh - (hh - spine) * cut);
        s.Other = booklet && cut < 1f ? OnScreen(other) : 0f;
        s.Visible = Mathf.Max(0f, Mathf.Min(Mathf.Max(s.Page.yMax, s.Other > 0f ? other.yMax : 0f), Screen.height) - Mathf.Max(Mathf.Min(s.Page.yMin, s.Other > 0f ? other.yMin : float.MaxValue), 0f));
    }

    /// <summary>
    /// lift-fit's asserts on a click or hold leg: <c>.fit</c> on every settled frame (the clock at 1) the framed page lies
    /// whole inside the screen with FitMargin of the screen's height at the top and each side, above the bottom band
    /// (readClose.bottomMargin) and clear of the INSPECT plate; <c>.noPop</c> in the frame the other half's cut completes its
    /// on-screen part drops by no more than the page's own move in that frame (12 px at 1080 lines at the least): no sliver vanishes alone. Reports the largest one-frame
    /// step of the drawn part's on-screen height and the frames outside the margin while lifting.
    /// </summary>
    private static void FitAsserts(QaRunner runner, string id, DeskDocument paper, List<Sample> samples, float scale)
    {
        float m = FitMargin * Screen.height, side = FitSide * Screen.width;
        float band = (float)QaGame.Field(QaGame.Field(QaGame.Field(paper, "_config"), "readClose"), "bottomMargin") * Screen.height;
        GameObject plateGo = GameObject.Find("InspectPlate");
        Rect? plate = plateGo != null && plateGo.activeInHierarchy ? QaGame.ScreenRect(plateGo) : null;
        bool Out(Rect r) => r.xMin < side - 1f || r.xMax > Screen.width - side + 1f || r.yMax > Screen.height - m + 1f || r.yMin < band - 1f || (plate != null && r.Overlaps(plate.Value));
        List<Sample> settled = samples.Where(s => s.Read >= 1f && s.Page.width > 0f).ToList();
        List<Sample> bad = settled.Where(s => Out(s.Page)).ToList();
        Rect end = settled.Count > 0 ? settled[settled.Count - 1].Page : default;
        int liftingOut = samples.Count(s => s.Read > 0f && s.Read < 1f && Out(s.Page));
        runner.Assert(id + ".fit", Owner, settled.Count > 0 && bad.Count == 0,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: settled page {2:0}x{3:0} px, gaps left {4:0}, right {5:0}, top {6:0}, above the band {7:0} px (margin top {8:0}, sides {14:0}, band {9:0}, plate {10}); {11} of {12} settled frames outside, {13} lifting frames outside",
                Screen.width, Screen.height, end.width, end.height, end.xMin, Screen.width - end.xMax, Screen.height - end.yMax, end.yMin - band, m, band, plate.HasValue ? plate.Value.ToString() : "hidden", bad.Count, settled.Count, liftingOut, side),
            "a lifted paper shows whole inside the screen with a clear margin on every side, never under the INSPECT plate (the owner, 2026-12-03: \"too zoomed in\")");
        // lift-fit 2: at most 72 % of the screen (an open passport's page: 77 % of the height, for its 20 px value bar at 1080 lines), centred in the room above the band
        bool booklet = (FormFrame)QaGame.Field(paper, "_frame") == FormFrame.Booklet;
        float capH = (booklet ? 0.77f : 0.72f) * Screen.height, capW = 0.72f * Screen.width;
        float midY = band + (Screen.height - m - band) / 2f;
        bool capped = settled.Count > 0 && settled.All(s => s.Page.height <= capH + 1f && s.Page.width <= capW + 1f
            && Mathf.Abs(s.Page.center.x - Screen.width / 2f) <= 2f && Mathf.Abs(s.Page.center.y - midY) <= 2f);
        runner.Assert(id + ".cap", Owner, capped,
            string.Format(CultureInfo.InvariantCulture, "{0}x{1}: settled page {2:0}x{3:0} px = {4:0} % of the height, {5:0} % of the width (cap {6:0} x {7:0} px); centre ({8:0},{9:0}), room centre ({10:0},{11:0})",
                Screen.width, Screen.height, end.width, end.height, end.height / Screen.height * 100f, end.width / Screen.width * 100f, capW, capH, end.center.x, end.center.y, Screen.width / 2f, midY),
            "a lifted paper fills at most 72 % of the screen and lies centred in the room above the band, so the desk stays in view (the owner: \"too zoomed in\")");
        float pop = 0f, popMotion = 0f, step = 0f;
        for (int i = 1; i < samples.Count; i++)
        {
            if (samples[i - 1].Cut < 1f && samples[i].Cut >= 1f)
            {
                Rect a = samples[i - 1].Page, b = samples[i].Page;
                pop = Mathf.Max(pop, samples[i - 1].Other - samples[i].Other);
                popMotion = Mathf.Max(Mathf.Abs(a.xMin - b.xMin), Mathf.Abs(a.yMin - b.yMin), Mathf.Abs(a.xMax - b.xMax), Mathf.Abs(a.yMax - b.yMax));
            }
            if (samples[i].Read > 0f || samples[i - 1].Read > 0f)
                step = Mathf.Max(step, Mathf.Abs(samples[i].Visible - samples[i - 1].Visible));
        }
        runner.Assert(id + ".noPop", Owner, pop * scale <= Mathf.Max(12f, popMotion * scale),
            string.Format(CultureInfo.InvariantCulture, "the other half's last on-screen part {0:0.0} px@1080 when its cut completed, the page moved {1:0.0} px@1080 in that frame; largest one-frame step of the drawn height {2:0.0} px@1080 (lift clock slowed to 1 s)", pop * scale, popMotion * scale, step * scale),
            "no one-frame jump of content: the last part of the other half to go is no larger than the page's own move in that frame (12 px at 1080 at the least)");
    }

    /// <summary>Saves this frame (end of frame, as shown) as a JPG under stills/hb_&lt;leg&gt;_&lt;n&gt;.jpg; on a turn of the shown state also lists the paper's renderers.</summary>
    private static void Capture(QaRunner runner, string leg, int n, DeskDocument paper, bool turn)
    {
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        string dir = Path.Combine(runner.OutDir, "stills");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, $"hb_{leg}_{n:000}.jpg"), shot.EncodeToJPG(70));
        UnityEngine.Object.Destroy(shot);
        if (turn && paper != null)
            foreach (Renderer r in paper.GetComponentsInChildren<Renderer>(true))
                Log(runner, string.Format(CultureInfo.InvariantCulture, "   frame {0} {1}: {2} active {3} enabled {4} visible {5} layer {6} bounds {7}", n, leg, r.name, r.gameObject.activeInHierarchy, r.enabled, r.isVisible, r.gameObject.layer, r.bounds));
    }

    /// <summary>Which screen heights (shares, y up) the desk counts as the counter (DeskCounter.Contains of the pointer's point on the desk plane), at two columns.</summary>
    private static string ZoneRow(Camera cam)
    {
        var desk = QaGame.Find<DeskController>();
        var counter = desk != null ? QaGame.Field(desk, "counter") as DeskCounter : null;
        var surface = desk != null ? QaGame.Field(desk, "surface") as DeskSurface : null;
        if (counter == null || surface == null)
            return "no counter or surface";
        var parts = new List<string>();
        foreach (float x in new[] { 0.5f, 0.83f })
            for (float y = 0.5f; y <= 0.96f; y += 0.05f)
                parts.Add(surface.TryProject(cam, new Vector2(x * Screen.width, y * Screen.height), out Vector3 w)
                    ? string.Format(CultureInfo.InvariantCulture, "({0:0.00},{1:0.00}){2}", x, y, counter.Contains(w) ? "C" : "d") : "(no)");
        return string.Join(" ", parts);
    }

    private static int Flag(object o, string field)
    {
        try
        {
            return QaGame.Field(o, field) is bool b && b ? 1 : 0;
        }
        catch (MissingFieldException)
        {
            return -1; // a field the code under test no longer has
        }
    }

    /// <summary>True when the paper's footprint lies wholly on the art mat (DeskLayout.Mat, 2 mm tolerance, as deskDragFeel).</summary>
    private static bool OnMat(DeskDocument paper)
    {
        if (!DeskLayout.Bound)
            return false;
        var corners = new Vector3[4];
        paper.RestCorners(paper.transform.position, corners);
        DeskRect m = DeskLayout.Mat.Rect;
        const float tol = 0.002f;
        foreach (Vector3 c in corners)
        {
            Vector2 p = DeskLayout.Frame.Local(c);
            if (Mathf.Abs(p.x - m.CentreX) > m.Width / 2f + tol || Mathf.Abs(p.y - m.CentreY) > m.Height / 2f + tol)
                return false;
        }
        return true;
    }

    private static bool Overlaps(Rect? a, Rect? b) => a is Rect x && b is Rect y && x.Overlaps(y);

    private static string Where(GameObject go) => go == null ? "nothing" : go.transform.parent != null ? go.transform.parent.name + "/" + go.name : go.name;

    private static void Log(QaRunner runner, string text) => File.AppendAllText(Path.Combine(runner.OutDir, "handback_desk.txt"), text + "\n");

    private static void WriteTsv(QaRunner runner, string name, List<Sample> samples, float scale)
    {
        string path = Path.Combine(runner.OutDir, "handback_desk.tsv");
        var lines = new List<string>();
        if (!File.Exists(path))
            lines.Add("leg\tframe\tmx\tmy\tdown\th_px1080\tshown\tread\theld_px1080\tpage_px\tcut\tother_px\tvisible_px\tstate");
        foreach (Sample s in samples)
            lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0}\t{3:0}\t{4}\t{5:0.0}\t{6}\t{7:0.00}\t{8:0.0}\t{9:0},{10:0}-{11:0},{12:0}\t{13:0.00}\t{14:0.0}\t{15:0.0}\t{16}", name, s.Frame, s.Pointer.x, s.Pointer.y, s.Down ? 1 : 0, s.H * scale, s.Shown, s.Read, s.HeldPx * scale,
                s.Page.xMin, s.Page.yMin, s.Page.xMax, s.Page.yMax, s.Cut, s.Other, s.Visible, s.State));
        File.AppendAllLines(path, lines);
    }
}
#endif

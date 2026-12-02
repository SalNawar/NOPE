#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The rig op of view_peek (2026-12-03, Saleh: "moving between views still annoying I should be able to move the mouse
/// to peak to a view &gt; if in inspect mode I can imediatly inspect , if in normal mode I can clic to switch to that
/// view"). Plain pointer moves and clicks only, SPACE for inspect mode. <c>viewPeek</c> (name = a label) plays five legs
/// from the office view with the passport on the desk, each recorded as a 30 fps sequence (seq/&lt;label&gt;_&lt;leg&gt;)
/// with a row per frame in view_peek.tsv (pointer, peek, lean, camera, what is under the pointer):
/// <list type="number">
/// <item>down: the pointer rests at the office view's bottom edge, then goes back up. Asserts <c>.start</c> (the peek
/// within the dwell), <c>.settle</c> (the lean at its depth, no overshoot, no reversal), <c>.smooth</c> (no frame moves
/// the camera more than a quarter of the whole lean), <c>.back</c> (back to rest, the camera on its home pose).</item>
/// <item>commit: a peek down and a click: the desk view comes (<c>.commit_desk</c>).</item>
/// <item>drag: the passport dragged to the top edge (the counter strip) and held there: no peek (<c>.drag_no_peek</c>);
/// Esc lets it go.</item>
/// <item>inspect: SPACE, the photo picked, a peek up, a click on the traveller: a result with no view change
/// (<c>.inspect_pick</c>), and the lean holds while the pointer goes onto the face (<c>.inspect_hold</c>); SPACE off.</item>
/// <item>up: a peek up in normal mode and a click: the office view comes (<c>.commit_office</c>).</item>
/// </list>
/// Asserts <c>view.peek.*</c>.
/// </summary>
public static class ViewPeekOps
{
    private const string Owner = "VIEW-PEEK";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("viewPeek", Op);

    private struct Sample
    {
        public int Frame;
        public Vector2 Pointer;
        public bool Down, DeskOn;
        public PeekTo Target;
        public float Weight;
        public Vector3 Position;
        public Quaternion Rotation;
        public string Under;
    }

    private static IEnumerator Run(QaRunner r, string op, string text, string name) =>
        QaRunner.TrackOp(op)(r, new QaStep { op = op, text = text, name = name });

    private static string Under(GameObject go) => go != null ? QaGame.Where(go) : "nothing";

    private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private static IEnumerator Op(QaRunner r, QaStep s)
    {
        string label = QaRunner.Safe(string.IsNullOrEmpty(s.name) ? $"{Screen.width}x{Screen.height}" : s.name);
        string id = "view.peek." + label;
        ViewPeek peek = QaGame.Find<ViewPeek>();
        DeskView view = QaGame.Find<DeskView>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        Collider face = QaGame.Field(QaGame.Find<GuideDirector>(), "traveller") as Collider;
        if (peek == null || view == null || inspect == null || board == null || face == null)
        {
            r.Assert(id + ".rig", Owner, false, $"peek {peek != null}, desk view {view != null}, inspect {inspect != null}, board {board != null}, traveller {face != null}", "the office with its peek");
            yield break;
        }
        float scale = 1080f / Screen.height;
        var all = new List<Sample>();
        string tsv = Path.Combine(r.OutDir, "view_peek.tsv");
        if (!File.Exists(tsv))
            File.WriteAllText(tsv, "label\tleg\tframe\tmx\tmy\tdown\tdeskView\ttarget\tweight\tcamX\tcamY\tcamZ\tpitch\tyaw\tunder\n");

        Sample Measure()
        {
            Camera cam = QaGame.PointerCamera();
            Vector2 p = r.Input.Position;
            GameObject top = QaGame.TopAt(p);
            return new Sample
            {
                Frame = Time.frameCount, Pointer = p, Down = r.Input.Down, DeskOn = view.IsOn, Target = peek.Target, Weight = peek.Weight,
                Position = cam != null ? cam.transform.position : Vector3.zero, Rotation = cam != null ? cam.transform.rotation : Quaternion.identity,
                Under = top != null ? top.name : "-"
            };
        }

        List<Sample> leg = null;
        string legName = null;
        IEnumerator Watch(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return new WaitForEndOfFrame();
                Sample m = Measure();
                leg.Add(m);
                all.Add(m);
                Vector3 e = m.Rotation.eulerAngles;
                File.AppendAllText(tsv, string.Join("\t", label, legName, m.Frame.ToString(CultureInfo.InvariantCulture), F(m.Pointer.x), F(m.Pointer.y), m.Down ? "1" : "0",
                    m.DeskOn ? "1" : "0", m.Target.ToString(), F(m.Weight), F(m.Position.x), F(m.Position.y), F(m.Position.z), F(e.x), F(e.y), m.Under) + "\n");
                yield return null;
            }
        }
        IEnumerator Move(Vector2 to, int frames, bool down)
        {
            Vector2 from = r.Input.Position;
            for (int i = 1; i <= frames; i++)
            {
                r.Input.Set(Vector2.Lerp(from, to, i / (float)frames), down);
                yield return Watch(1);
            }
        }
        IEnumerator ClickAt(Vector2 at)
        {
            yield return Move(at, 4, false);
            r.Input.Set(at, true);
            yield return Watch(2);
            r.Input.Set(at, false);
            yield return Watch(2);
        }
        void Begin(string name)
        {
            legName = name;
            leg = new List<Sample>();
            r.Recorder.CaptureWidth = SeqRecorder.DefaultWidth;
            r.Recorder.Begin(Path.Combine(r.OutDir, "seq", label + "_" + name));
        }

        // The peek's shape on one leg from the frame the pointer reached the edge: start within the dwell, settle, no overshoot or reversal, no jump.
        void Shape(string leg2, List<Sample> samples, int reached, PeekTo want)
        {
            int start = samples.FindIndex(reached, x => x.Target == want);
            float dwellFrames = ViewPeekRules.DwellSeconds * SeqRecorder.Fps;
            r.Assert($"{id}.{leg2}.start", Owner, start >= 0 && start - reached <= Mathf.CeilToInt(dwellFrames) + 1,
                     start < 0 ? "no peek" : $"peek {want} {start - reached} frames after the pointer rested at the edge", $"within the dwell ({dwellFrames:0.0} frames) plus one");
            if (start < 0)
                return;
            int end = samples.FindIndex(start, x => x.Target != want);
            if (end < 0)
                end = samples.Count;
            List<Sample> held = samples.GetRange(start, end - start);
            float top = held.Max(x => x.Weight);
            int settleAt = held.FindIndex(x => Mathf.Abs(x.Weight - ViewPeekRules.Depth) < 0.005f);
            bool monotonic = held.Zip(held.Skip(1), (a, b) => b.Weight >= a.Weight - 1e-4f).All(x => x);
            r.Assert($"{id}.{leg2}.settle", Owner, settleAt >= 0 && settleAt <= Mathf.CeilToInt(ViewPeekRules.EaseSeconds * SeqRecorder.Fps) + 2 && top <= ViewPeekRules.Depth + 1e-3f && monotonic,
                     $"at depth after {settleAt} frames, top {F(top)}, rises with no reversal {monotonic}", $"depth {ViewPeekRules.Depth} within the ease ({ViewPeekRules.EaseSeconds} s), no overshoot, no oscillation");
            // the largest one-frame camera turn and move against the whole lean
            Sample rest = samples[Mathf.Max(0, start - 1)], full = held[held.Count - 1];
            float whole = Quaternion.Angle(rest.Rotation, full.Rotation), wholeMove = (full.Position - rest.Position).magnitude;
            float stepTurn = 0f, stepMove = 0f;
            for (int i = Mathf.Max(1, start); i < end; i++)
            {
                stepTurn = Mathf.Max(stepTurn, Quaternion.Angle(samples[i - 1].Rotation, samples[i].Rotation));
                stepMove = Mathf.Max(stepMove, (samples[i].Position - samples[i - 1].Position).magnitude);
            }
            r.Assert($"{id}.{leg2}.smooth", Owner, whole > 0.5f && stepTurn <= whole * 0.25f + 0.05f && stepMove <= wholeMove * 0.25f + 1e-3f,
                     $"whole lean {whole:0.0} deg / {wholeMove:0.000} m, largest frame {stepTurn:0.00} deg / {stepMove:0.000} m", "a visible lean; no frame moves more than a quarter of it (no jump)");
        }

        // 0. the office view, inspect off, the pointer mid screen
        if (inspect.IsOn)
            yield return r.Input.Tap(Key.Space);
        for (int i = 0; i < 2 && view.IsOn; i++)
        {
            yield return r.Input.Tap(Key.Tab);
            yield return QaGame.Frames(30);
        }
        r.Input.Set(new Vector2(Screen.width * 0.5f, Screen.height * 0.6f), false);
        yield return QaGame.UntilCameraStill(8f);
        int old = Time.captureFramerate;
        try
        {
            // 1. down: rest at the bottom edge, then back up
            Begin("down");
            yield return Watch(3);
            Sample home = leg[leg.Count - 1];
            yield return Move(new Vector2(Screen.width * 0.5f, 2f), 6, false);
            int reached = leg.Count;
            yield return Watch(24);
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"vp_{label}_down_full.png"));
            yield return Watch(2);
            Shape("down", leg, reached, PeekTo.Desk);
            yield return Move(new Vector2(Screen.width * 0.5f, Screen.height * 0.75f), 6, false);
            yield return Watch(20);
            Sample back = leg[leg.Count - 1];
            float off = Quaternion.Angle(home.Rotation, back.Rotation);
            r.Assert($"{id}.down.back", Owner, back.Target == PeekTo.None && back.Weight < 1e-4f && off < 0.3f && !back.DeskOn,
                     $"peek {back.Target}, lean {F(back.Weight)}, {off:0.00} deg from home, desk view {back.DeskOn}", "the pointer back toward the centre: the camera rests on its home pose again");
            r.Recorder.Stop();

            // 2. commit: a peek down and a click in normal mode takes the desk view
            Begin("commit_desk");
            yield return Move(new Vector2(Screen.width * 0.5f, 2f), 6, false);
            yield return Watch(14);
            Vector2 low = new Vector2(Screen.width * 0.5f, Screen.height * 0.2f);
            yield return Move(low, 6, false);
            yield return Watch(2);
            string under = Under(QaGame.TopAt(low));
            yield return ClickAt(low);
            yield return Watch(40);
            r.Assert($"{id}.commit_desk", Owner, view.IsOn, $"desk view {view.IsOn}; clicked at ({low.x:0},{low.y:0}) on {under}", "a click in the peek in normal mode takes the desk view");
            r.Recorder.Stop();
            yield return QaGame.UntilCameraStill(8f);

            // 3. drag: the passport to the top edge (the counter strip), held there: no peek; Esc lets it go
            Begin("drag");
            DeskDocument paper = Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude)
                .FirstOrDefault(p => p.isActiveAndEnabled && p.Sheet != null && p.Zone == DeskZone.Desk);
            Rect? sheet = paper != null ? QaGame.ScreenRect(paper.Sheet.gameObject) : null;
            bool peeked = false;
            if (sheet != null)
            {
                Vector2 from = new Vector2(sheet.Value.center.x, sheet.Value.yMin + sheet.Value.height * 0.2f);
                yield return Move(from, 6, false);
                r.Input.Set(from, true);
                yield return Watch(3);
                yield return Move(new Vector2(from.x, Screen.height - 2f), 14, true);
                int edgeAt = leg.Count;
                yield return Watch(24);
                peeked = leg.Skip(edgeAt).Any(x => x.Target != PeekTo.None || x.Weight > 0f);
                yield return r.Input.Tap(Key.Escape);
                r.Input.Set(new Vector2(from.x, Screen.height * 0.4f), false);
                yield return Watch(20);
            }
            r.Assert($"{id}.drag_no_peek", Owner, sheet != null && !peeked && view.IsOn,
                     sheet == null ? "no passport on the desk" : $"peek while held at the top edge {peeked}, desk view {view.IsOn}", "a paper dragged to the counter strip starts no peek and flips no view");
            r.Recorder.Stop();
            yield return QaGame.Frames(20);

            // 4. inspect: the photo held, a peek up, a click on the face: a result, no view change
            yield return r.Input.Tap(Key.Space);
            yield return QaGame.Until(() => inspect.IsOn, 5f, "inspect mode after SPACE");
            yield return QaGame.UntilCameraStill(8f);
            yield return Run(r, "personPick", "Photo", "vp_photo_" + label);
            int line = board.LineVersion, log = board.Log.Count;
            bool held0 = inspect.ValueHeld;
            Begin("inspect");
            yield return Move(new Vector2(Screen.width * 0.5f, Screen.height - 2f), 8, false);
            reached = leg.Count;
            yield return Watch(20);
            Shape("inspect", leg, reached, PeekTo.Office);
            Rect? zone = QaGame.ScreenRect(face.gameObject);
            Vector2 onFace = Vector2.zero;
            bool faceShown = false;
            if (zone is Rect z)
            {
                // the part of the traveller on the screen and above the hold line
                float y0 = Mathf.Max(z.yMin, Screen.height * (1f - ViewPeekRules.HoldLine) + 20f), y1 = Mathf.Min(z.yMax, Screen.height - 4f);
                float x0 = Mathf.Max(z.xMin, 4f), x1 = Mathf.Min(z.xMax, Screen.width - 4f);
                faceShown = y1 > y0 && x1 > x0;
                onFace = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            }
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"vp_{label}_up_full.png"));
            yield return Watch(2);
            string faceUnder = faceShown ? Under(QaGame.TopAt(onFace)) : "-";
            r.Assert($"{id}.inspect_face_shown", Owner, faceShown && faceUnder.Contains(face.name),
                     $"traveller {(zone is Rect zz ? $"({zz.xMin:0},{zz.yMin:0})-({zz.xMax:0},{zz.yMax:0})" : "off the screen")}, point ({onFace.x:0},{onFace.y:0}) on {faceUnder}",
                     "the peek shows the traveller above the hold line, and the pointer can point at it");
            if (faceShown)
            {
                yield return Move(onFace, 8, false);
                yield return Watch(6);
                Sample there = leg[leg.Count - 1];
                r.Assert($"{id}.inspect_hold", Owner, there.Target == PeekTo.Office && there.Weight > ViewPeekRules.Depth - 0.01f,
                         $"pointer on the face ({onFace.x:0},{onFace.y:0}): peek {there.Target}, lean {F(there.Weight)}", "the peek holds while the pointer goes onto what it shows");
                yield return ClickAt(onFace);
                yield return Watch(10);
            }
            bool result = board.LineVersion != line || board.Log.Count != log;
            r.Assert($"{id}.inspect_pick", Owner, held0 && result && view.IsOn && inspect.IsOn,
                     $"photo held {held0}; line {line} to {board.LineVersion}, findings {log} to {board.Log.Count}; desk view {view.IsOn}, inspect {inspect.IsOn}",
                     "in inspect mode a click on the face in the peek gives a result with no view change");
            yield return Move(new Vector2(Screen.width * 0.5f, Screen.height * 0.3f), 8, false);
            yield return Watch(20);
            Sample rested = leg[leg.Count - 1];
            r.Assert($"{id}.inspect_back", Owner, rested.Target == PeekTo.None && rested.Weight < 1e-4f && rested.DeskOn,
                     $"peek {rested.Target}, lean {F(rested.Weight)}, desk view {rested.DeskOn}", "the pointer back down: the camera rests in the desk view");
            r.Recorder.Stop();
            yield return r.Input.Tap(Key.Space);
            yield return QaGame.Until(() => !inspect.IsOn, 5f, "inspect off after SPACE");
            yield return QaGame.Frames(10);

            // 5. up: a peek up in normal mode and a click takes the office view
            Begin("commit_office");
            yield return Move(new Vector2(Screen.width * 0.5f, Screen.height - 2f), 8, false);
            yield return Watch(14);
            Vector2 high = new Vector2(Screen.width * 0.5f, Screen.height * 0.8f);
            yield return Move(high, 6, false);
            string highUnder = Under(QaGame.TopAt(high));
            yield return ClickAt(high);
            yield return Watch(40);
            r.Assert($"{id}.commit_office", Owner, !view.IsOn, $"desk view {view.IsOn}; clicked at ({high.x:0},{high.y:0}) on {highUnder}", "a click in the peek up in normal mode takes the office view");
            r.Recorder.Stop();

            // no one-frame jump on any frame of the op (the view changes included)
            float worst = 0f;
            for (int i = 1; i < all.Count; i++)
                if (all[i].Frame == all[i - 1].Frame + 1)
                    worst = Mathf.Max(worst, Quaternion.Angle(all[i - 1].Rotation, all[i].Rotation));
            r.Assert($"{id}.no_jump", Owner, worst <= 8f, $"largest one-frame camera turn {worst:0.00} deg over {all.Count} frames (1080p scale {scale:0.00})", "no frame turns the camera 8 degrees or more");
        }
        finally
        {
            r.Recorder.Stop();
            Time.captureFramerate = old;
        }
    }
}
#endif

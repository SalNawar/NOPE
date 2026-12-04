#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Plays a <see cref="QaScenario"/> like a player (P0-B QA-RIG, BUG-53): the
/// virtual mouse and keyboard (QaInput) press what is on the screen where it
/// is, the recorder (SeqRecorder) captures 30 fps sequences and stills, and
/// the camera logger (CameraMoveLog) attributes every camera move. The same
/// runner plays in the editor (QaPlayHarness for the job runner, QaPlayTest
/// for UTF play tests) and in a QA player build (started from the command
/// line: -qaScenario &lt;file&gt; [-qaOut &lt;folder&gt;]). It writes, into its
/// output folder: run.json (every step, every assertion; a
/// <see cref="QaRunReport"/>), warnings.txt (every warning and error logged),
/// camera.tsv, drags.tsv, seq/&lt;name&gt;/ and stills/, then done.txt. A step
/// that throws or times out stops the run and fails it. Every run asserts a
/// clean console, a camera that moved only for tagged causes, and presses
/// that reached their targets under the pointer. A run stopped before its
/// end puts the input, frame rate, seed and hour back and writes a failed
/// run.json (done.txt "aborted").
/// </summary>
[DefaultExecutionOrder(-32000)]
public sealed class QaRunner : MonoBehaviour
{
    /// <summary>The run playing now, or null.</summary>
    public static QaRunner Active { get; private set; }

    /// <summary>Raised when a run has written its report.</summary>
    public static event Action<QaRunReport> Finished;

    /// <summary>The scenario.</summary>
    public QaScenario Scenario { get; private set; }

    /// <summary>The output folder.</summary>
    public string OutDir { get; private set; }

    /// <summary>True once the report is written.</summary>
    public bool Done { get; private set; }

    /// <summary>The report (once <see cref="Done"/>).</summary>
    public QaRunReport Report { get; private set; }

    /// <summary>The virtual input.</summary>
    public QaInput Input { get; private set; }

    /// <summary>The recorder.</summary>
    public SeqRecorder Recorder { get; private set; }

    /// <summary>The camera logger.</summary>
    public CameraMoveLog Cameras { get; private set; }

    private readonly List<QaStepResult> _steps = new List<QaStepResult>();
    private readonly List<QaAssertion> _assertions = new List<QaAssertion>();
    private bool _quitWhenDone;
    private int _errors, _warnings;
    private StreamWriter _warningLog;
    private StreamWriter _drags;
    private StreamWriter _cues;
    private int? _oldSeed;
    private bool _hourForced;
    private string _started;
    private bool _measuringGc;
    private int? _dragRestoreRate;
    private bool _cleanedUp;
    private string _expectedQuality;
    private string _startQuality;
    private int _presses;
    private int _skip;
    private string _skipReason;
    private readonly List<string> _blocked = new List<string>();
    private readonly List<string> _direct = new List<string>();

    /// <summary>The suffix of a QA player's product name (BuiltPlayerCapture builds it so): its saves, PlayerPrefs and window settings live apart from the game's, and a QA player of another name refuses to run.</summary>
    public const string QaProductSuffix = " QA";

    /// <summary>Every op a step may name (lower case; docs/pending/QA-RIG.md describes each).</summary>
    public static readonly string[] Ops =
    {
        "title", "newrun", "waitoffice", "startshift", "sign", "waittraveller", "hour", "weather", "jumpday", "cheat", "call", "button", "click",
        "drag", "key", "move", "wait", "waitscene", "res", "recstart", "recstop", "record", "still", "track", "probe", "ledgerrecord", "ledgercompare", "gc", "selftest",
        "cameracheck", "mark", "note", "quit", "waitactive", "realtime", "drop", "capw",
    };

    private static readonly Dictionary<string, Func<QaRunner, QaStep, IEnumerator>> TrackOps = new Dictionary<string, Func<QaRunner, QaStep, IEnumerator>>();

    /// <summary>
    /// Adds a track's own op (lower case; not one of <see cref="Ops"/>): its
    /// body runs as a step, with the runner's input, recorder, camera log and
    /// <see cref="Assert"/>. A track registers its ops from its own rig file
    /// (Assets/Tests/PlayMode/&lt;Track&gt;/Rig/, inside
    /// <c>#if UNITY_EDITOR || TIMEDESK_QA</c>) in a
    /// [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] method, so the ops
    /// exist in the editor and in the QA player alike.
    /// </summary>
    public static void RegisterOp(string name, Func<QaRunner, QaStep, IEnumerator> body)
    {
        string key = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (key.Length == 0 || Ops.Contains(key))
            throw new ArgumentException($"'{name}' is empty or a built-in op.");
        TrackOps[key] = body ?? throw new ArgumentNullException(nameof(body));
    }

    /// <summary>The body of a registered track op (not a built-in), or null: a track's composite op runs another track's op through it.</summary>
    public static Func<QaRunner, QaStep, IEnumerator> TrackOp(string name) =>
        TrackOps.TryGetValue((name ?? string.Empty).Trim().ToLowerInvariant(), out Func<QaRunner, QaStep, IEnumerator> body) ? body : null;

    /// <summary>True when <paramref name="op"/> is a built-in or registered op.</summary>
    public static bool IsKnownOp(string op)
    {
        string key = (op ?? string.Empty).Trim().ToLowerInvariant();
        return Ops.Contains(key) || TrackOps.ContainsKey(key);
    }

    /// <summary>The steps of <paramref name="scenario"/> whose op is unknown, as "step i: op" (empty when every op is known).</summary>
    public static List<string> UnknownOps(QaScenario scenario) =>
        scenario.steps.Select((s, i) => (s, i)).Where(p => !IsKnownOp(p.s.op))
                      .Select(p => $"step {p.i}: '{p.s.op}'").ToList();

    /// <summary>
    /// Starts <paramref name="scenario"/>, writing into <paramref name="outDir"/>;
    /// a player quits at the end when <paramref name="quitWhenDone"/>. With
    /// <paramref name="expectedQuality"/> (the editor harness: the Standalone
    /// player's level name) the run asserts <c>quality</c>: it started and
    /// ended at that level (BUG-53: QA plays at the shipping level). Refuses a
    /// scenario with an unknown op before anything runs.
    /// </summary>
    public static QaRunner Begin(QaScenario scenario, string outDir, bool quitWhenDone = false, string expectedQuality = null)
    {
        if (Active != null && !Active.Done)
            throw new InvalidOperationException("A QA run is already playing.");
        List<string> unknown = UnknownOps(scenario);
        if (unknown.Count > 0)
            throw new ArgumentException($"Scenario {scenario.name} has unknown ops: {string.Join(", ", unknown)}.");
        var go = new GameObject("QaRunner");
        DontDestroyOnLoad(go);
        QaRunner runner = go.AddComponent<QaRunner>();
        runner.Scenario = scenario;
        runner.OutDir = outDir;
        runner._quitWhenDone = quitWhenDone;
        runner._expectedQuality = expectedQuality;
        Active = runner;
        runner.StartCoroutine(runner.Run());
        return runner;
    }

#if TIMEDESK_QA && !UNITY_EDITOR
    /// <summary>
    /// A QA player build: starts the scenario named by -qaScenario (into
    /// -qaOut, else persistentDataPath/QA) and quits when it ends. It refuses
    /// (exit code 3) unless its product name ends in
    /// <see cref="QaProductSuffix"/>: a run plays New Run, saves and sets the
    /// window, so in a player named like the game it would overwrite the
    /// player's real save and settings.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void FromCommandLine()
    {
        string file = Argument("-qaScenario");
        if (file == null)
            return;
        if (!Application.productName.EndsWith(QaProductSuffix, StringComparison.Ordinal))
        {
            UnityEngine.Debug.LogError($"[QA] Refused: this player is '{Application.productName}', not a QA player (a name ending in '{QaProductSuffix}'), so a run would play over the game's own save and settings. Build it with QaJobs.BuildQaPlayer.");
            Application.Quit(3);
            return;
        }
        QaScenario scenario = QaScenario.Load(file);
        string outDir = Argument("-qaOut") ?? Path.Combine(Application.persistentDataPath, "QA", scenario.name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Begin(scenario, outDir, true);
    }

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
#endif

    private void Update() => Input?.Poll();

    /// <summary>Writes a voice event of the one-shots to cues.tsv (the sound mix's cue log, in real seconds: start, end, fade of a quieter voice that makes room, gap refusal, drop; python tools/qa/cuelog.py lists the CUT and PILE lines).</summary>
    private void OnVoice(string kind, string cue, float seconds, int voice, float played) =>
        _cues?.WriteLine(string.Join("	", Time.realtimeSinceStartup.ToString("0.0000", CultureInfo.InvariantCulture), kind, cue, seconds.ToString("0.0000", CultureInfo.InvariantCulture), voice, played.ToString("0.0000", CultureInfo.InvariantCulture)));

    private IEnumerator Run()
    {
        Directory.CreateDirectory(OutDir);
        _started = DateTime.Now.ToString("s");
        _startQuality = QualityName();
        _warningLog = new StreamWriter(Path.Combine(OutDir, "warnings.txt"));
        _drags = new StreamWriter(Path.Combine(OutDir, "drags.tsv"));
        _drags.WriteLine("name\tpath\tpressX\tpressY\tendX\tendY\tpressFrame\treleaseFrame\tscreenW\tscreenH");
        _cues = new StreamWriter(Path.Combine(OutDir, "cues.tsv"));
        _cues.WriteLine("seconds	kind	cue	clipSeconds	voice	playedSeconds");
        Sounds.Voiced += OnVoice;
        Application.logMessageReceived += OnLog;
        Application.runInBackground = true;
        Input = new QaInput();
        Recorder = gameObject.AddComponent<SeqRecorder>();
        Cameras = gameObject.AddComponent<CameraMoveLog>();
        // The rig's own logging stays out of what a GC window and a timing sequence measure.
        Cameras.QuietWhen = () => _measuringGc || Recorder != null && Recorder.Timing;
        Cameras.WriteTo(OutDir);

        for (int i = 0; i < Scenario.steps.Length; i++)
        {
            QaStep step = Scenario.steps[i];
            var result = new QaStepResult { i = i, op = step.op, ok = true };
            var watch = Stopwatch.StartNew();
            bool quit = false;
            yield return Guard(Do(step, note => result.note = note, () => quit = true), e =>
            {
                result.ok = false;
                result.note = $"{e.GetType().Name}: {e.Message}";
            });
            result.seconds = (float)watch.Elapsed.TotalSeconds;
            _steps.Add(result);
            if (!result.ok || quit)
                break;
            // A track's op asked to pass over the next steps (Skip): each is recorded as done with the reason, so the run still counts as complete.
            for (int k = 0; k < _skip && i + 1 < Scenario.steps.Length; k++)
            {
                i++;
                _steps.Add(new QaStepResult { i = i, op = Scenario.steps[i].op, ok = true, note = "skipped: " + _skipReason });
            }
            _skip = 0;
            _skipReason = null;
        }
        Finish();
    }

    /// <summary>Runs <paramref name="body"/> (nested enumerators included) and stops at the first exception, handing it to <paramref name="onError"/>.</summary>
    public static IEnumerator Guard(IEnumerator body, Action<Exception> onError)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            IEnumerator top = stack.Peek();
            bool moved;
            try
            {
                moved = top.MoveNext();
            }
            catch (Exception e)
            {
                onError(e);
                yield break;
            }
            if (!moved)
            {
                stack.Pop();
                continue;
            }
            if (top.Current is IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }
            yield return top.Current;
        }
    }

    private IEnumerator Do(QaStep s, Action<string> note, Action quit)
    {
        switch ((s.op ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "title":
                yield return QaGame.Until(() => QaGame.Find<TitleUIController>() != null && RunManager.HasInstance, Timeout(s, 60f), "the title");
                yield return ClicksFree();
                if (Scenario.seed != 0 && RunManager.Instance.Config != null)
                {
                    _oldSeed = _oldSeed ?? RunManager.Instance.Config.fixedRunSeed;
                    RunManager.Instance.Config.fixedRunSeed = Scenario.seed;
                }
                yield return QaGame.Frames(10);
                break;
            case "newrun":
            {
                TitleUIController title = QaGame.Find<TitleUIController>() ?? throw new InvalidOperationException("No title is loaded.");
                var adoptButton = (Button)QaGame.Field(title, "adoptButton");
                // Rig fault of 2026-11-28 (a flake in most runs of a session): a click that did not open the adopt panel is made again, and the last time the button's own click runs, so the run goes on; each miss is a note.
                var newRunButton = (Button)QaGame.Field(title, "newRunButton");
                for (int attempt = 0; attempt < 3 && !adoptButton.isActiveAndEnabled; attempt++)
                {
                    if (attempt < 2)
                        yield return Press(newRunButton, s, note);
                    else
                    {
                        note("newRun: two clicks did not open the adopt panel: the New Run button's click is invoked directly");
                        newRunButton.onClick.Invoke();
                    }
                    float until = Time.unscaledTime + 3f;
                    while (!adoptButton.isActiveAndEnabled && Time.unscaledTime < until)
                        yield return null;
                    if (!adoptButton.isActiveAndEnabled)
                        UnityEngine.Debug.LogWarning($"[QA] newRun: attempt {attempt + 1} left the adopt panel closed (title panel {QaGame.Field(title, "titlePanel")}, adopt panel {QaGame.Field(title, "adoptPanel")})");
                }
                yield return QaGame.Frames(5);
                ((TMP_InputField)QaGame.Field(title, "adoptNameInput")).text = string.IsNullOrEmpty(s.text) ? "Biscuit" : s.text;
                yield return Press((Button)QaGame.Field(title, "adoptButton"), s, note);
                break;
            }
            case "waitoffice":
                yield return QaGame.Until(() => RigMove() && QaGame.OfficeLoaded() && (s.n <= 0 || QaGame.Day() == s.n) && QaGame.BriefingShown(),
                    Timeout(s, 120f), s.n > 0 ? $"day {s.n}'s briefing in the office" : "the office's briefing");
                yield return ClicksFree();
                for (int i = 0; i < 30; i++)
                {
                    RigMove();
                    yield return null;
                }
                break;
            case "startshift":
                yield return Press(QaGame.ButtonAt("DayFlowUIController.startShiftButton"), s, note);
                yield return QaGame.Until(() => !QaGame.BriefingShown(), Timeout(s, 10f), "the briefing to close");
                break;
            case "sign":
            {
                var sign = (Component)QaGame.Field(QaGame.Find<GameManager>(), "readySign");
                yield return HeldStill(sign.gameObject, note);
                yield return ClickObject(sign.gameObject, s, note);
                break;
            }
            case "waittraveller":
                yield return QaGame.Until(QaGame.TravellerAtDesk, Timeout(s, 60f), "a traveller at the desk");
                break;
            case "hour":
                DevToolsState.ForcedHour = s.f < 0f ? (float?)null : s.f;
                _hourForced = true;
                yield return QaGame.Frames(5);
                break;
            case "weather":
                DevToolsState.ForcedRain = s.f < 0f ? (bool?)null : s.f > 0f;
                _hourForced = true;
                yield return QaGame.Frames(5);
                break;
            case "jumpday":
                RunManager.Instance.JumpToDay(s.n);
                yield return QaGame.Frames(5);
                break;
            case "cheat":
                DevCheats.Run((DevCheat)Enum.Parse(typeof(DevCheat), s.name, true), RunManager.Instance, s.n, s.f, s.text);
                note(DevCheats.LastResult);
                yield return QaGame.Frames(5);
                break;
            case "call":
                QaGame.Call(s.target);
                yield return QaGame.Frames(2);
                break;
            case "button":
                yield return Press(QaGame.ButtonAt(s.target), s, note);
                break;
            case "click":
                if (!string.IsNullOrEmpty(s.target))
                    yield return ClickObject(QaGame.GameObjectAt(s.target), s, note);
                else
                    yield return Input.Play(QaPaths.Click(Frac(s.x, s.y)));
                break;
            case "drag":
                yield return Drag(s, note, false);
                break;
            case "drop":
                yield return Drag(s, note, true);
                break;
            case "key":
                yield return Input.Tap((Key)Enum.Parse(typeof(Key), s.key, true), Math.Max(1, s.n));
                break;
            case "move":
                yield return Input.MoveTo(Frac(s.x, s.y), s.n > 0 ? s.n : 10);
                break;
            case "wait":
                if (s.n > 0)
                    yield return QaGame.Frames(s.n);
                else
                {
                    float end = Time.unscaledTime + s.f;
                    while (Time.unscaledTime < end)
                        yield return null;
                }
                break;
            case "waitscene":
                yield return QaGame.Until(() => SceneManager.GetSceneByName(s.name).isLoaded, Timeout(s, 60f), $"the scene {s.name}");
                yield return ClicksFree();
                yield return QaGame.Frames(10);
                break;
            case "res":
                yield return Resolution(s.w, s.h);
                break;
            case "recstart":
                // w: the frames' width (the screen's, for frames judged at full size); else the default
                Recorder.CaptureWidth = s.w > 0 ? s.w : SeqRecorder.DefaultWidth;
                Recorder.Begin(Path.Combine(OutDir, "seq", Safe(s.name)));
                break;
            case "recstop":
                Recorder.Stop();
                break;
            case "record":
            {
                Recorder.CaptureWidth = s.w > 0 ? s.w : SeqRecorder.DefaultWidth;
                Recorder.Begin(Path.Combine(OutDir, "seq", Safe(s.name)));
                int frames = Mathf.CeilToInt(Mathf.Max(0.1f, s.f) * SeqRecorder.Fps);
                yield return QaGame.Frames(frames);
                Recorder.Stop();
                break;
            }
            case "still":
                Recorder.Still(Path.Combine(OutDir, "stills", $"{Safe(s.name)}_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !Recorder.StillPending, 10f, "the still");
                break;
            case "track":
            {
                GameObject go = QaGame.GameObjectAt(s.target);
                Recorder.Track(string.IsNullOrEmpty(s.name) ? go.name : s.name, () => go != null ? QaGame.ScreenRect(go) : null);
                break;
            }
            case "probe":
                Probe(string.IsNullOrEmpty(s.name) ? $"step{_steps.Count}" : s.name);
                break;
            case "ledgerrecord":
                LedgerRecord(s.target);
                break;
            case "ledgercompare":
                LedgerCompare(Safe(s.name));
                break;
            case "gc":
                yield return Gc(s);
                break;
            case "selftest":
                yield return QaSelfTest.Run(Input, (id, pass, measured, detail) => Assert(id, "QA-RIG", pass, measured, detail));
                break;
            case "cameracheck":
                AssertCamera("camera." + Safe(s.name));
                break;
            case "waitactive":
                yield return QaGame.Until(() => QaGame.IsShown(QaGame.Member(s.target)), Timeout(s, 60f), $"{s.target} to show");
                yield return ClicksFree();
                yield return QaGame.Frames(10);
                break;
            case "realtime":
                // n = 1: the next sequences are timing ones (real frame times, no capture, nothing allocated per frame), for the hitch and frame-time measurements.
                Recorder.FixedStep = s.n == 0;
                break;
            case "capw":
                // n = the capture width of the next sequences (px; 960 by default, 1920 for full-size frames).
                Recorder.CaptureWidth = Mathf.Max(16, s.n);
                break;
            case "mark":
                QaSignals.Event("qa", s.name);
                yield return null;
                break;
            case "note":
                note(s.text);
                break;
            case "quit":
                quit();
                break;
            default:
                if (!TrackOps.TryGetValue((s.op ?? string.Empty).Trim().ToLowerInvariant(), out Func<QaRunner, QaStep, IEnumerator> body))
                    throw new ArgumentException($"Unknown op '{s.op}'.");
                yield return body(this, s);
                break;
        }
    }

    private static float Timeout(QaStep s, float fallback) => s.f > 0f ? s.f : fallback;

    private static Vector2 Frac(float x, float y) => new Vector2(x * Screen.width, y * Screen.height);

    /// <summary>
    /// Clicks <paramref name="button"/> with the virtual mouse where it shows.
    /// When something else is on top there (an overlay, BUG-68's class) it
    /// still invokes it so the run goes on, but unless the step says
    /// <see cref="QaStep.direct"/> the press is counted as blocked and the
    /// run's <c>presses</c> assertion fails (BUG-53: no handler is called
    /// directly behind the player's back).
    /// </summary>
    private IEnumerator Press(Button button, QaStep step, Action<string> note)
    {
        if (button == null)
            throw new ArgumentNullException(nameof(button));
        yield return QaGame.Until(() => button.isActiveAndEnabled && button.interactable, 10f, $"{button.name} to be clickable");
        _presses++;
        Vector2? p = QaGame.ScreenPoint(button.gameObject);
        GameObject top = p.HasValue ? QaGame.TopAt(p.Value) : null;
        if (top != null && top.transform.IsChildOf(button.transform))
        {
            yield return Input.Play(QaPaths.Click(p.Value));
            yield break;
        }
        Unreached(step, button.name, top, "invoked directly", note);
        button.onClick.Invoke();
        yield return null;
    }

    /// <summary>
    /// Waits until the scene change's shutter takes no click (FLOW's
    /// TransitFade rolls up over a loaded scene for Transit.Seconds after
    /// the scene is up: QaGame.ShutterBlocks): every op that waits for a
    /// scene (title, waitoffice, waitscene, waitactive) ends with this, so
    /// the first press on the new scene never lands on the veil's
    /// ClickBlocker (the night of 2026-10-28: every wave 2 scenario's
    /// startShift and sign presses, blocked). Bounded: a shutter still down
    /// after 20 s stops the run with that message.
    /// </summary>
    private static IEnumerator ClicksFree() =>
        QaGame.Until(() => !QaGame.ShutterBlocks(), 20f, "the scene change's shutter to be up and off (TransitFade.BlocksClicks: its ClickBlocker still takes the pointer)");

    /// <summary>Clicks <paramref name="go"/> with the virtual mouse at its screen point; when it is off screen or covered, sends the click event and counts the press as blocked as <see cref="Press"/> does.</summary>
    private IEnumerator ClickObject(GameObject go, QaStep step, Action<string> note)
    {
        _presses++;
        Vector2? p = QaGame.ScreenPoint(go);
        GameObject top = p.HasValue ? QaGame.TopAt(p.Value) : null;
        if (top != null && (top.transform.IsChildOf(go.transform) || go.transform.IsChildOf(top.transform)))
        {
            yield return Input.Play(QaPaths.Click(p.Value));
            yield break;
        }
        Unreached(step, $"{go.name} (screen point {(p.HasValue ? $"{p.Value.x:0},{p.Value.y:0}" : "off screen")}, y from the bottom)", top, "click event sent", note);
        ExecuteEvents.Execute(go, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        yield return null;
    }

    /// <summary>The frames in a row <see cref="HeldStill"/> needs with the target moved at most <see cref="StillPixels"/>.</summary>
    private const int StillFrames = 4;

    /// <summary>How far (pixels) the target may move in one frame and still count as held still.</summary>
    private const float StillPixels = 0.5f;

    /// <summary>How long (real seconds) <see cref="HeldStill"/> waits at most before it lets the press go anyway.</summary>
    private const float StillSeconds = 3f;

    /// <summary>
    /// Waits until <paramref name="go"/> holds still on the screen
    /// (<see cref="StillFrames"/> frames in a row, each moved at most
    /// <see cref="StillPixels"/>), at most <see cref="StillSeconds"/>: a press
    /// aimed while the camera moves lands where the target was, and the
    /// release, frames later, misses it, so no click is raised (a guided
    /// day's Start Shift tilts into the reading view for the rulebook's new
    /// page, GuideDirector.BeginShift; cheats_all's D7 step lost the AVAILABLE
    /// sign's click so). Notes a wait, or a target that never held still.
    /// </summary>
    private static IEnumerator HeldStill(GameObject go, Action<string> note)
    {
        Vector2? last = QaGame.ScreenPoint(go);
        int calm = 0, frames = 0;
        float end = Time.realtimeSinceStartup + StillSeconds;
        while (calm < StillFrames && Time.realtimeSinceStartup < end)
        {
            yield return null;
            frames++;
            Vector2? now = QaGame.ScreenPoint(go);
            calm = now.HasValue && last.HasValue && Vector2.Distance(now.Value, last.Value) <= StillPixels ? calm + 1 : 0;
            last = now;
        }
        if (calm < StillFrames)
            note($"{go.name} still moved on the screen after {frames} frames ({StillSeconds} s): pressed where it is now");
        else if (frames > StillFrames)
            note($"{go.name} held still after {frames - StillFrames} frame(s) of a camera move");
    }

    /// <summary>Records a press the virtual mouse could not deliver: blocked (fails <c>presses</c>) unless the step allows it with <see cref="QaStep.direct"/>.</summary>
    private void Unreached(QaStep step, string target, GameObject top, string how, Action<string> note)
    {
        string what = $"step {_steps.Count} {step.op}: {target} was not under the pointer at its screen point ({(top != null ? QaGame.Where(top) : "nothing")} was)";
        if (step.direct)
        {
            _direct.Add(what);
            note($"{what}: {how} (direct: true)");
        }
        else
        {
            _blocked.Add(what);
            note($"BLOCKED {what}: {how} so the run goes on; the presses assertion fails (set \"direct\": true only for a target meant to be reached so)");
        }
    }

    /// <summary>
    /// A drag along a P-* path from <c>target</c> (its screen point, so the
    /// grab offset is the real one) or the point (x, y), to <c>target2</c> or
    /// (x2, y2). With <paramref name="checkRest"/> (the drop op) it asserts
    /// where the dragged object comes to rest: its screen centre after
    /// <c>n</c> settle frames (default 45) may be at most <c>f</c> pixels at
    /// 1080p (default 8, D1's "8 px in the release frame") from where it was
    /// on the release frame (BUG-53's per-drop assertion; a push after the
    /// drop, like 1019a's ClearOfBlockers, fails it). With the text "root"
    /// the place measured is the dragged object's root (its transform's
    /// position) through the pointer camera, not its bounds: a thing drawn
    /// above every prop while held (HeldOnTop: the rulebook folder, a paper)
    /// turns its click box off and is drawn toward the camera, so its bounds
    /// at the release and at rest measure two different things (FOLD-01: about
    /// 30 px of "move" with no move at all). The path plays one
    /// sample per frame, so the whole drag and its settle run at the fixed
    /// 30 fps game step (Time.captureFramerate, as a recording does): the
    /// P-* speeds (QaPaths, in px per second at 30 fps) and the settle's
    /// seconds hold at any real frame rate, in the editor and the player.
    /// The drop op also measures the thing's picture (DropPicture.Of, every
    /// frame at its end; FOLD-01 round 2, the verifier's F2) and asserts
    /// <c>drop.&lt;name&gt;.jump</c>: from the last held frame to the first
    /// released one the picture moves at most 1 px at 1080p against its root,
    /// or no more than in the held frame before it (JumpPasses; FOLD-01 round
    /// 3, N1) (DOC-HANDLE: "a frame diff at the press and release frames ≤1 px"; a
    /// lift set at once dropped it 8 to 11 px), for every path but P-FAST,
    /// P-FLICK and P-OFF (released moving, they settle visibly by design) and
    /// a thing carried to its rest (the place assertions judge that move). A
    /// thing that then lies on the desk (not docked, not carried, not in its
    /// pocket) is asserted <c>drop.&lt;name&gt;.covered</c>: at most 0.5% of
    /// its face is hidden by anything else drawn opaque (DropPicture.Covered;
    /// the verifier's F1: a folder rested under a tray's rim).
    /// </summary>
    private IEnumerator Drag(QaStep s, Action<string> note, bool checkRest)
    {
        GameObject dragged = string.IsNullOrEmpty(s.target) ? null : QaGame.GameObjectAt(s.target);
        if (checkRest && dragged == null)
            throw new ArgumentException("drop needs a target: the object dragged.");
        Vector2 from = dragged == null ? Frac(s.x, s.y) : QaGame.ScreenPoint(dragged) ?? throw new InvalidOperationException($"{s.target} is not on the screen.");
        Vector2 to = string.IsNullOrEmpty(s.target2) ? Frac(s.x2, s.y2) : QaGame.ScreenPoint(QaGame.GameObjectAt(s.target2)) ?? throw new InvalidOperationException($"{s.target2} is not on the screen.");
        QaPathKind kind = ParseKind(s.path);
        QaPath path = QaPaths.Drag(kind, from, to, new Vector2(Screen.width, Screen.height));
        int pressFrame = 0, releaseFrame = 0;
        Rect? atRelease = null;
        Vector3? rootAtRelease = null;
        bool byRoot = checkRest && string.Equals((s.text ?? string.Empty).Trim(), "root", StringComparison.OrdinalIgnoreCase);
        bool fixedHere = Time.captureFramerate != SeqRecorder.Fps;
        if (fixedHere)
        {
            _dragRestoreRate = Time.captureFramerate;
            Time.captureFramerate = SeqRecorder.Fps;
        }
        // The picture against the root on every frame (at the frame's end, as it is drawn), from before the press to the settle's end.
        var pictures = new Dictionary<int, (Vector2 picture, Vector2 root)>();
        var shaking = new HashSet<int>();
        bool sampling = checkRest;
        if (sampling)
            StartCoroutine(SamplePictures(dragged, pictures, () => sampling, shaking));
        // The desk's rest trace tells a let-go on a legal place from one past the mat or over a keep-out (desk-drag-feel R2 against R4).
        bool traceWasOn = DropTrace.On;
        int traceFrom = DropTrace.Entries.Count;
        if (checkRest)
            DropTrace.On = true;
        // held-in-view (2026-12-04): what the press met (the raycast's top hit) and what was carried at the release, so a press that began no drag says why.
        string pressedTop = "-", carriedNow = "-";
        yield return Input.Play(path, i =>
        {
            // The sample queued on this frame is seen by the game on the next one.
            if (i == path.PressIndex)
            {
                pressFrame = Time.frameCount + 1;
                GameObject top = QaGame.TopAt(path.Start);
                pressedTop = top == null ? "nothing" : (top.transform.parent != null ? top.transform.parent.name + "/" : string.Empty) + top.name;
            }
            if (i == path.ReleaseIndex)
            {
                carriedNow = string.Join(",", UnityEngine.Object.FindObjectsByType<DeskDraggable>(FindObjectsSortMode.None).Where(d => d.IsDragging).Select(d => d.name).DefaultIfEmpty("nothing"));
                releaseFrame = Time.frameCount + 1;
                atRelease = dragged != null ? Measure(dragged, byRoot) : null;
                rootAtRelease = dragged != null ? dragged.transform.position : (Vector3?)null;
            }
        });
        string name = Safe(string.IsNullOrEmpty(s.name) ? "drag" : s.name);
        _drags.WriteLine(string.Join("\t", name, kind, F(path.Start.x), F(path.Start.y), F(path.End.x), F(path.End.y),
            pressFrame, releaseFrame, Screen.width, Screen.height));
        _drags.Flush();
        note($"{kind} from {F(path.Start.x)},{F(path.Start.y)} released at {F(path.End.x)},{F(path.End.y)}; the press met {pressedTop}, carried at the release: {carriedNow}");
        if (checkRest)
            yield return QaGame.Frames(s.n > 0 ? s.n : 45);
        sampling = false;
        List<DropTrace> traced = DropTrace.Entries.Skip(Mathf.Min(traceFrom, DropTrace.Entries.Count)).ToList();
        if (checkRest && !traceWasOn)
        {
            DropTrace.Entries.RemoveRange(Mathf.Min(traceFrom, DropTrace.Entries.Count), traced.Count);
            DropTrace.On = false;
        }
        if (fixedHere)
        {
            Time.captureFramerate = _dragRestoreRate ?? 0;
            _dragRestoreRate = null;
        }
        if (!checkRest)
            yield break;
        Rect? rest = Measure(dragged, byRoot);
        float limit = s.f > 0f ? s.f : 8f;
        if (byRoot && rootAtRelease != null && rest != null)
        {
            // Both places through the camera of now (DOC-HANDLE 5(a): one camera for the release and the rest), so a camera that
            // leaned meanwhile (CAM's SlideInFocus near a machine) moves neither.
            Camera camera = QaGame.PointerCamera();
            Vector3 was = camera != null ? camera.WorldToScreenPoint(rootAtRelease.Value) : Vector3.back;
            atRelease = was.z > 0f ? new Rect(was.x, was.y, 0f, 0f) : (Rect?)null;
        }
        if (atRelease == null || rest == null)
        {
            Assert($"drop.{name}", Scenario.owner, false, "not on screen", $"{dragged.name} was not on the screen at the release or at rest ({kind}).");
            yield break;
        }
        float moved = QaCameraMoves.To1080((rest.Value.center - atRelease.Value.center).magnitude, Screen.height);
        string where = $"{dragged.name} ({kind}): released with its centre at {atRelease.Value.center}, at rest at {rest.Value.center}{(byRoot ? " (its root, both through the camera of now)" : string.Empty)}";
        if (traced.Count > 0 && traced.Any(e => !e.ReleaseLegal))
            // desk-drag-feel R4 (2026-12-02): let go past the mat or over a keep-out, it glides to a legal rest; the f limit holds a legal let-go only (R2).
            Assert($"drop.{name}", Scenario.owner, traced.All(e => e.RestLegal), $"{moved:0.0} px glide from a forbidden let-go to a {(traced.All(e => e.RestLegal) ? "legal" : "FORBIDDEN")} rest",
                where + "; the desk's trace: " + string.Join("; ", traced.Select(e => $"{e.What} release {(e.ReleaseLegal ? "legal" : "forbidden")}, rest {(e.RestLegal ? "legal" : "forbidden")}")));
        else
            Assert($"drop.{name}", Scenario.owner, moved <= limit, $"{moved:0.0} px after the release (max {limit:0.#})",
                where + (traced.Count == 0 ? "; no rest traced" : "; a legal let-go rests where let go (R2)"));
        bool carried = rootAtRelease != null && dragged != null && (dragged.transform.position - rootAtRelease.Value).magnitude > 0.001f;
        AssertJump(name, kind, dragged, pictures, pressFrame, releaseFrame, note, carried, shaking);
        AssertCovered("drop." + name + ".covered", dragged, 0.005f, note);
    }

    /// <summary>True while the paper or the folder <paramref name="go"/> belongs to shakes its refusal (DeskDocument.IsShaking, DeskRulebook.IsShaking).</summary>
    private static bool IsShaking(GameObject go)
    {
        if (go == null)
            return false;
        DeskDocument paper = go.GetComponentInParent<DeskDocument>() ?? go.GetComponentInChildren<DeskDocument>();
        if (paper != null)
            return paper.IsShaking;
        DeskRulebook book = go.GetComponentInParent<DeskRulebook>() ?? go.GetComponentInChildren<DeskRulebook>();
        return book != null && book.IsShaking;
    }

    /// <summary>Records <paramref name="go"/>'s picture (DropPicture.Of) and its root's screen point at the end of every frame while <paramref name="on"/> says so.</summary>
    private static IEnumerator SamplePictures(GameObject go, Dictionary<int, (Vector2 picture, Vector2 root)> into, Func<bool> on, HashSet<int> shaking)
    {
        var end = new WaitForEndOfFrame();
        while (on())
        {
            yield return end;
            if (IsShaking(go))
                shaking.Add(Time.frameCount);
            Camera camera = QaGame.PointerCamera();
            Rect? picture = DropPicture.Of(go, camera);
            if (picture == null || camera == null || go == null)
                continue;
            Vector3 root = camera.WorldToScreenPoint(go.transform.position);
            into[Time.frameCount] = (picture.Value.center, new Vector2(root.x, root.y));
        }
    }

    /// <summary>
    /// <c>drop.&lt;name&gt;.jump</c> (see Drag): the picture's move against its
    /// root from the frame before the release to the release's frame, in px
    /// at 1080p: at most 1, or at most the held frame's step before it (the
    /// release adds no motion: a held paper can still settle from its drag
    /// tilt when the path lets go, and its picture then moves a little on
    /// every frame, held or not; FOLD-01 round 3, the round 2 verifier's N1:
    /// b08 read 1.36 px with the held frame before it moving as much, so the
    /// gate went red by chance). The press's frame, the held step, the
    /// picture's whole move from the last held frame to the settle's end and
    /// its largest step are reported. Not asserted (noted) for P-FAST,
    /// P-FLICK and P-OFF, or for a thing <paramref name="carried"/> to its
    /// rest.
    /// </summary>
    private void AssertJump(string name, QaPathKind kind, GameObject dragged, Dictionary<int, (Vector2 picture, Vector2 root)> pictures, int pressFrame, int releaseFrame, Action<string> note, bool carried, HashSet<int> shaking)
    {
        float Step(int frame) =>
            pictures.TryGetValue(frame, out var now) && pictures.TryGetValue(frame - 1, out var was)
                ? QaCameraMoves.To1080(((now.picture - now.root) - (was.picture - was.root)).magnitude, Screen.height) : float.NaN;
        float release = Step(releaseFrame), press = Step(pressFrame), heldStep = Step(releaseFrame - 1);
        float whole = float.NaN, largest = 0f;
        int last = pictures.Count > 0 ? pictures.Keys.Max() : 0;
        if (pictures.TryGetValue(releaseFrame - 1, out var held) && pictures.TryGetValue(last, out var end))
            whole = QaCameraMoves.To1080((end.picture - held.picture).magnitude, Screen.height);
        for (int f = releaseFrame; f <= last; f++)
            if (pictures.TryGetValue(f, out var a) && pictures.TryGetValue(f - 1, out var b))
                largest = Mathf.Max(largest, QaCameraMoves.To1080((a.picture - b.picture).magnitude, Screen.height));
        string measured = float.IsNaN(release)
            ? "no picture at the release"
            : FormattableString.Invariant($"{release:0.00} px at the release (max 1, or the held step before it: {heldStep:0.00} px); press {press:0.00} px; the picture moved {whole:0.0} px in all, its largest step {largest:0.0} px");
        // The steps of the frames round the release (px at 1080p, picture against root), so a red names its frame (USE-PAPERS).
        var around = new List<string>();
        for (int f = releaseFrame - 2; f <= releaseFrame + 6; f++)
            around.Add(FormattableString.Invariant($"{f - releaseFrame}:{Step(f):0.0}"));
        string detail = $"{(dragged != null ? dragged.name : "?")} ({kind}): the picture (what it draws opaque, DropPicture.Of) against its root, frames {releaseFrame - 1} to {releaseFrame}; {pictures.Count} frames measured; steps by frame from the release: {string.Join(" ", around)}; shaking frames: {(shaking.Count > 0 ? (shaking.Min() - releaseFrame) + " to " + (shaking.Max() - releaseFrame) : "none")}";
        if (kind == QaPathKind.Fast || kind == QaPathKind.Flick || kind == QaPathKind.Off)
        {
            note($"drop.{name}.jump (not asserted: {kind} is released moving): {measured}");
            return;
        }
        if (shaking.Contains(releaseFrame) || shaking.Contains(releaseFrame + 1))
        {
            // A refusal (the counter, a machine): its shake starts on the release's frame by design (DeskConfigSO.refuseShake*), the one move the release adds.
            note($"drop.{name}.jump (not asserted: the refusal's shake runs from the release, {shaking.Count} frames): {measured}");
            return;
        }
        if (carried)
        {
            // Carried to its rest (a limit's least move): its root moves on the desk's eased carry from the release's frame, and the
            // picture's place against a moving root changes with the view's perspective; the place assertions and the frames judge it.
            note($"drop.{name}.jump (not asserted: carried to its rest): {measured}");
            return;
        }
        Assert($"drop.{name}.jump", Scenario.owner, JumpPasses(release, heldStep), measured, detail);
    }

    /// <summary>
    /// The drop op's jump rule (pure, QaRigTests): the release frame's step
    /// (px at 1080p, against the root) is at most 1, or at most the held
    /// frame's step before it (<paramref name="heldStep"/>), so the release
    /// adds no motion. No step measured at the release fails.
    /// </summary>
    public static bool JumpPasses(float release, float heldStep) =>
        !float.IsNaN(release) && (release <= 1f || (!float.IsNaN(heldStep) && release <= heldStep));

    /// <summary>
    /// Asserts <paramref name="id"/>: at most <paramref name="most"/> (a share)
    /// of the face of the paper or folder <paramref name="go"/> belongs to is
    /// hidden by anything else drawn opaque (DropPicture.Covered), when it
    /// lies on the desk. A docked or carried paper, or the folder carried or
    /// in its pocket, is only noted (a machine holds it, or it has not landed).
    /// </summary>
    public void AssertCovered(string id, GameObject go, float most, Action<string> note = null)
    {
        GameObject thing = go;
        DeskDocument paper = go != null ? go.GetComponentInParent<DeskDocument>() ?? go.GetComponentInChildren<DeskDocument>() : null;
        DeskRulebook book = paper == null && go != null ? go.GetComponentInParent<DeskRulebook>() ?? go.GetComponentInChildren<DeskRulebook>() : null;
        string skip = null;
        if (paper != null)
        {
            thing = paper.gameObject;
            if (paper.IsDocked || paper.IsSliding)
                skip = paper.IsDocked ? "docked in a machine" : "still carried";
        }
        else if (book != null)
        {
            thing = book.gameObject;
            if (book.Pocketed || book.Carrying)
                skip = book.Pocketed ? "in its pocket" : "still carried";
        }
        if (skip != null)
        {
            note?.Invoke($"{id} (not asserted: {skip})");
            return;
        }
        Camera camera = QaGame.PointerCamera();
        (float? share, int points, string by, int unread) = DropPicture.Covered(thing, camera);
        Assert(id, Scenario.owner, share != null && share.Value <= most && unread == 0,
               share != null ? FormattableString.Invariant($"{share.Value * 100f:0.00}% of its face hidden (max {most * 100f:0.#}%){(unread > 0 ? $", {unread} meshes unread" : string.Empty)}") : "nothing of it shows",
               $"{(thing != null ? thing.name : "?")}: {points} points over its face; hidden by {by}");
    }

    /// <summary>Where <paramref name="go"/> is on the screen for the drop op: its bounds' screen rect, or with <paramref name="root"/> its root's screen point (a rect of no size; null behind the camera).</summary>
    private static Rect? Measure(GameObject go, bool root)
    {
        if (!root)
            return QaGame.ScreenRect(go);
        Camera camera = QaGame.PointerCamera();
        if (go == null || camera == null)
            return null;
        Vector3 s = camera.WorldToScreenPoint(go.transform.position);
        return s.z > 0f ? new Rect(s.x, s.y, 0f, 0f) : (Rect?)null;
    }

    /// <summary>A drag path's kind from its name ("Fast" or "P-FAST"; empty: Plain).</summary>
    public static QaPathKind ParseKind(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return QaPathKind.Plain;
        string n = name.Trim();
        if (n.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
            n = n.Substring(2);
        return (QaPathKind)Enum.Parse(typeof(QaPathKind), n, true);
    }

    private IEnumerator Resolution(int w, int h)
    {
#if UNITY_EDITOR
        UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "QA");
#else
        Screen.SetResolution(w, h, FullScreenMode.Windowed);
#endif
        yield return QaGame.Until(() => RigMove() && Screen.width == w && Screen.height == h, 10f, $"the screen at {w}x{h}");
        for (int i = 0; i < 15; i++)
        {
            RigMove();
            yield return null;
        }
    }

    /// <summary>Tags the camera as moving for this frame: the office's load cut and a resolution change move it by the rig's own doing, not the game's (chip_reader_states: 5 untagged frames of 90). Always true, so a wait condition can call it first.</summary>
    private static bool RigMove()
    {
        QaSignals.TagCamera(CameraMoveCause.ViewKey, 0.2f);
        return true;
    }

    /// <summary>The still-time probes: no missing script, no broken material (QA-RIG's gate), no LiberationSans glyph on screen (TEXT-LANG's).</summary>
    private void Probe(string name)
    {
        List<string> missing = QaGame.MissingScripts();
        Assert($"missingScripts.{Safe(name)}", "QA-RIG", missing.Count == 0, missing.Count.ToString(), Join(missing));
        List<string> broken = QaGame.BrokenMaterials();
        Assert($"materials.{Safe(name)}", "QA-RIG", broken.Count == 0, broken.Count.ToString(), Join(broken));
        List<string> liberation = QaGame.LiberationSansGlyphs();
        Assert($"liberationSans.{Safe(name)}", "TEXT-LANG", liberation.Count == 0, liberation.Count.ToString(), Join(liberation));
    }

    private IEnumerator Gc(QaStep s)
    {
        int frames = Mathf.Max(10, Mathf.CeilToInt((s.f > 0f ? s.f : 3f) * SeqRecorder.Fps));
        // Reserved up front, and the camera log goes quiet: the window measures the game, not the rig.
        var samples = new List<long>(frames);
        _measuringGc = true;
        using (ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        {
            // The frame the window opened on (the recorder's start, the log's reservation) is not counted.
            yield return null;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                if (gc.Valid)
                    samples.Add(gc.LastValue);
            }
        }
        _measuringGc = false;
        string id = "gc." + Safe(string.IsNullOrEmpty(s.name) ? "steady" : s.name);
        if (samples.Count == 0)
        {
            Assert(id, Scenario.owner, false, "n/a", "GC Allocated In Frame is not readable here (a release player: capture on a development build).");
            yield break;
        }
        samples.Sort();
        long median = samples[samples.Count / 2], max = samples[samples.Count - 1];
        Assert(id, Scenario.owner, max <= s.n, $"median {median} B, max {max} B over {samples.Count} frames",
            $"budget {s.n} B/frame{(Application.isEditor ? "; editor numbers include the editor's own allocations (the gate is [BP])" : string.Empty)}");
    }

    private void AssertCamera(string id)
    {
        QaCameraReport r = Cameras.Report();
        Assert(id, "CAM", r.Pass, $"untagged {r.UntaggedFrames.Count}, over cap {r.OverCap.Count}", r.Summary());
    }

    /// <summary>
    /// Asks the run to pass over the next <paramref name="steps"/> steps once
    /// the current op ends, for <paramref name="reason"/> (each is recorded
    /// as a step done, "skipped: ..."): a track's op that finds a leg not
    /// applicable on the desk in use (DeskPlanOps' deskhomeshown on the
    /// painted desk) writes its pass line and skips the leg, so the rest of
    /// the scenario is still measured. The op asserts the reason itself; the
    /// gate's check reads that line.
    /// </summary>
    public void Skip(int steps, string reason)
    {
        _skip = Math.Max(0, steps);
        _skipReason = reason;
    }

    /// <summary>The shift ledger's "Bills due tonight" and "Wallet after bills" as shown, and the wallet then (LedgerRecord).</summary>
    private int _ledgerBills = int.MinValue, _ledgerAfter, _ledgerWallet;

    /// <summary>Reads the evening ledger's bills row and wallet-after row from the text at <paramref name="target"/> (a Type.member path to its body text) and the wallet now, for <see cref="LedgerCompare"/> once Home has charged the night.</summary>
    private void LedgerRecord(string target)
    {
        string body = ((TMPro.TMP_Text)QaGame.Member(target)).text;
        _ledgerBills = LedgerRow(body, UiText.Get("results.row.bills"));
        _ledgerAfter = LedgerRow(body, UiText.Get("results.row.after"));
        _ledgerWallet = RunManager.Instance.World.money;
        string plain = System.Text.RegularExpressions.Regex.Replace(body, "<[^>]*>", string.Empty);
        int marks = System.Text.RegularExpressions.Regex.Matches(plain, @"\((\+|-)\) ").Count;
        Assert("ledger.marks", "home-night-17", marks > 0, $"change marks in the ledger: {marks}", "the shift ledger puts a (+) or (-) mark before its money lines (HomeRules.ChangeMark); not plainer than before");
    }

    /// <summary>The number that ends the line of <paramref name="body"/> that starts with <paramref name="label"/> (rich text tags dropped; the sign kept).</summary>
    private static int LedgerRow(string body, string label)
    {
        foreach (string raw in body.Split('\n'))
        {
            string line = System.Text.RegularExpressions.Regex.Replace(raw, "<[^>]*>", string.Empty).Trim();
            if (line.StartsWith(label, StringComparison.Ordinal))
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(line, @"(-?[\d,]+)$");
                if (m.Success)
                    return int.Parse(m.Groups[1].Value.Replace(",", string.Empty), System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        return int.MinValue;
    }

    /// <summary>Asserts (when a ledger was recorded) the ledger's bills and wallet-after equal what Home charged (the wallet at the shift's end minus the wallet now, after Pay).</summary>
    public void LedgerCompare(string name)
    {
        if (_ledgerBills == int.MinValue)
            return;
        int now = RunManager.Instance.World.money;
        int charged = _ledgerWallet - now;
        Assert("ledger." + name + ".bills", "home-text-2", _ledgerBills == -charged || _ledgerBills == charged, $"ledger bills {_ledgerBills}, Home charged {charged}",
               "the evening ledger projects the bills Home then charges (NightRules.ForecastBills)");
        Assert("ledger." + name + ".after", "home-text-2", _ledgerAfter == now, $"ledger wallet after {_ledgerAfter}, wallet after Home's bills {now}", "the ledger's wallet after the bills is the wallet Home leaves");
    }

    /// <summary>Records an assertion "&lt;scenario&gt;.&lt;id&gt;" for <paramref name="owner"/> (tracks' scenarios add their own through ops; code may call it during a run).</summary>
    public void Assert(string id, string owner, bool pass, string measured, string detail)
    {
        _assertions.Add(new QaAssertion { id = $"{Scenario.name}.{id}", owner = string.IsNullOrEmpty(owner) ? Scenario.owner : owner, pass = pass, measured = measured, detail = detail });
    }

    /// <summary>
    /// Records "&lt;scenario&gt;.&lt;id&gt;" as not applicable here (n/a,
    /// <see cref="QaAssertion.na"/>): a neutral line that says why
    /// (<paramref name="measured"/>, <paramref name="detail"/>), never red and
    /// never counted as a pass (GATE-12: "not applicable on the painted desk"
    /// lines passed as green).
    /// </summary>
    public void NotApplicable(string id, string owner, string measured, string detail)
    {
        _assertions.Add(new QaAssertion { id = $"{Scenario.name}.{id}", owner = string.IsNullOrEmpty(owner) ? Scenario.owner : owner, pass = true, na = true, measured = measured, detail = detail });
    }

    private void Finish()
    {
        Recorder.Stop();
        Cameras.Flush();
        Assert("console", "QA-RIG", _errors == 0, $"errors {_errors}, warnings {_warnings}", "warnings.txt lists every warning and error logged during the run");
        AssertCamera("camera");
        AssertPresses();
        if (!string.IsNullOrEmpty(_expectedQuality))
        {
            string end = QualityName();
            Assert("quality", "QA-RIG", _startQuality == _expectedQuality && end == _expectedQuality, $"started at {_startQuality}, ended at {end}",
                $"the Standalone player's level is {_expectedQuality} (BUG-53: QA plays at the shipping level; QaPlayHarness sets it for the run)");
        }
        CleanUp();
        Report = BuildReport();
        bool complete = _steps.Count == Scenario.steps.Length || _steps.Count > 0 && string.Equals(_steps[_steps.Count - 1].op, "quit", StringComparison.OrdinalIgnoreCase);
        Report.ok = complete && _steps.All(x => x.ok) && _assertions.All(a => a.pass);
        File.WriteAllText(Path.Combine(OutDir, "run.json"), JsonUtility.ToJson(Report, true));
        File.WriteAllText(Path.Combine(OutDir, "done.txt"), Report.ok ? "ok" : "failed");
        Destroy(Recorder);
        Destroy(Cameras);
        Done = true;
        Finished?.Invoke(Report);
        if (_quitWhenDone && !Application.isEditor)
            Application.Quit(Report.ok ? 0 : 1);
    }

    /// <summary>Every press was delivered by the virtual mouse to the target under it, except those a step allowed with <see cref="QaStep.direct"/>.</summary>
    private void AssertPresses() =>
        Assert("presses", "QA-RIG", _blocked.Count == 0, $"{_presses} presses, {_blocked.Count} blocked, {_direct.Count} direct by step",
            _blocked.Count > 0 ? "Not under the pointer (an overlay or the target off screen): " + Join(_blocked)
                : _direct.Count > 0 ? "Allowed direct: " + Join(_direct) : "every press reached its target under the pointer");

    /// <summary>
    /// A run that ends without <see cref="Finish"/> (its deadline, the
    /// harness's Reset, play mode left by hand, the player closed): puts back
    /// everything the run changed (the real input devices, the frame rate,
    /// the seed, the hour) and writes a failed run.json with what it did so
    /// far, done.txt "aborted".
    /// </summary>
    private void OnDestroy()
    {
        if (Done || Scenario == null)
            return;
        try
        {
            if (Cameras != null)
                Cameras.Flush();
            _steps.Add(new QaStepResult { i = _steps.Count, op = "aborted", ok = false, note = "The run was stopped before its end (its deadline, a harness reset, play mode left or the player closed)." });
            Assert("console", "QA-RIG", _errors == 0, $"errors {_errors}, warnings {_warnings}", "warnings.txt lists every warning and error logged before the stop");
            AssertPresses();
            CleanUp();
            Report = BuildReport();
            Report.ok = false;
            File.WriteAllText(Path.Combine(OutDir, "run.json"), JsonUtility.ToJson(Report, true));
            File.WriteAllText(Path.Combine(OutDir, "done.txt"), "aborted");
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NullReferenceException)
        {
        }
        finally
        {
            CleanUp();
        }
    }

    /// <summary>Puts back what the run changed (once): stops the recorder (its frame rate), a drag's frame rate, the log hook and files, the seed, the hour, and the virtual input (the real devices come back).</summary>
    private void CleanUp()
    {
        if (_cleanedUp)
            return;
        _cleanedUp = true;
        if (Recorder != null)
            Recorder.Stop();
        if (_dragRestoreRate.HasValue)
        {
            Time.captureFramerate = _dragRestoreRate.Value;
            _dragRestoreRate = null;
        }
        _measuringGc = false;
        Application.logMessageReceived -= OnLog;
        _warningLog?.Dispose();
        _drags?.Dispose();
        Sounds.Voiced -= OnVoice;
        _cues?.Dispose();
        _cues = null;
        if (_oldSeed.HasValue && RunManager.HasInstance && RunManager.Instance.Config != null)
            RunManager.Instance.Config.fixedRunSeed = _oldSeed.Value;
        if (_hourForced)
        {
            DevToolsState.ForcedHour = null;
            DevToolsState.ForcedRain = null;
        }
        Input?.Dispose();
    }

    private QaRunReport BuildReport()
    {
        return new QaRunReport
        {
            scenario = Scenario.name,
            owner = Scenario.owner,
            player = !Application.isEditor,
            unity = Application.unityVersion,
            quality = QualityName(),
            started = _started,
            finished = DateTime.Now.ToString("s"),
            errors = _errors,
            warnings = _warnings,
            // The log's lists outlive the component (OnDestroy may run after it is gone).
            camera = (object)Cameras != null ? Cameras.Report().Summary() : string.Empty,
            steps = _steps.ToArray(),
            assertions = _assertions.ToArray(),
        };
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Log)
            return;
        if (type == LogType.Warning)
            _warnings++;
        else
            _errors++;
        try
        {
            _warningLog?.WriteLine($"[{type}] {message}");
            if (type == LogType.Exception)
                _warningLog?.WriteLine(stack);
            _warningLog?.Flush();
        }
        catch (IOException)
        {
        }
    }

    private static string Join(List<string> items) => items.Count == 0 ? "none" : string.Join("; ", items.Take(20)) + (items.Count > 20 ? $"; ... {items.Count - 20} more" : string.Empty);

    private static string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    private static string QualityName() => QualitySettings.names[QualitySettings.GetQualityLevel()];

    /// <summary>A name made safe for a file or an id (letters, digits, '-' and '_').</summary>
    public static string Safe(string s) => new string((s ?? string.Empty).Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
}
#endif

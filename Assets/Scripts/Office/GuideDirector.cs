using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The desk's guide at run time (Saleh 2026-10-06: "we need to create an FTUE
/// and a help guide that gets expanded every day like Papers, Please that
/// explains the new rule, not just have it in a document, at least for the
/// first week until we teach the player to keep checking new rules"). The
/// rules are the Domain's Guide (the content library's, over the ramp); this
/// listens to the desk and shows them:
/// <list type="bullet">
/// <item>day 1's FTUE (or a replay from Settings or the F1 card): one prompt a
/// step (GuidePrompt: a line and an arrow at the real thing), each completed
/// when the player does its action (a traveller called, a paper on the desk,
/// inspect mode on, a comparison logged about its detail, the stamp bar out,
/// the passport stamped, the papers handed back); Skip ends it; an open FTUE
/// ends with the shift;</item>
/// <item>on a guided day (2 to GuideContent.guidedThroughDay) with a new page:
/// at the shift's start the rulebook opens itself on that page, the reading
/// view tilts in to show it, and the prompt names it and points where to
/// check it (Got it returns); the first traveller who
/// carries it gets the page's one-step practice;</item>
/// <item>every day: the rulebook's GUIDE holds BASICS and the pages
/// introduced so far (DeskRulebook.SetGuide); its tab wears a NEW badge while
/// a page added today is unread (from day 8 that badge is all there is).</item>
/// </list>
/// Progress is the run's (WorldState.guide), saved with the day. It never
/// blocks: the prompt takes no clicks but its buttons.
/// </summary>
public sealed class GuideDirector : MonoBehaviour
{
    [Header("Parts")]
    /// <summary>The prompt on the office overlay.</summary>
    [SerializeField] private GuidePrompt prompt;

    /// <summary>The rulebook (its GUIDE tab).</summary>
    [SerializeField] private DeskRulebook rulebook;

    /// <summary>The desk (a paper on the desk, a scan, where a paper's field lies).</summary>
    [SerializeField] private DeskController desk;

    /// <summary>Inspect mode.</summary>
    [SerializeField] private DeskInspect inspect;

    /// <summary>The stamp bar (out, the passport stamped).</summary>
    [SerializeField] private DeskStampTray stamps;

    /// <summary>The workbench (each comparison logged).</summary>
    [SerializeField] private MatchBoard board;

    /// <summary>The office view (a replay from the PC returns to the desk; the prompt shows on the PC only when it points at it).</summary>
    [SerializeField] private OfficeViewController view;

    /// <summary>The reading view: the new rule's moment tilts into it, so the rulebook's open page is read; Got it returns.</summary>
    [SerializeField] private DeskView deskView;

    /// <summary>The city view (optional): while the player looks at the city the arrow hides (what it points at is behind the panorama); the plate stays.</summary>
    [SerializeField] private CityView city;

    [Header("Where the arrows point (GuideTargets)")]
    /// <summary>The AVAILABLE sign's click box ("sign").</summary>
    [SerializeField] private Transform sign;

    /// <summary>The calendar's click box ("calendar").</summary>
    [SerializeField] private Transform calendar;

    /// <summary>The Departure Board ("board").</summary>
    [SerializeField] private Transform departureBoard;

    /// <summary>The scanner ("scanner").</summary>
    [SerializeField] private Transform scanner;

    /// <summary>The counter ("counter"): the arrow points at its strip (DeskCounter.Strip), where the papers are handed back.</summary>
    [SerializeField] private Transform counter;

    /// <summary>The traveller's hit zone ("traveller").</summary>
    [SerializeField] private Collider traveller;

    /// <summary>The grey stamp tab ("stamps").</summary>
    [SerializeField] private RectTransform stampTab;

    /// <summary>The PC's grey tab ("pc").</summary>
    [SerializeField] private RectTransform pcTab;

    /// <summary>How long the one-line check reminder, and the tutorial's last line, stay (seconds); they never block input.</summary>
    [SerializeField, Min(1f)] private float reminderSeconds = 8f;

    private enum Showing { None, Step, Done, Moment, Practice, Reminder }

    private Camera _camera;
    private Guide _guide;
    private GuideState _state;
    private int _day;
    private bool _shift;
    private int _cases;
    private float _remindUntil;
    private bool _replayed;
    private Showing _showing;
    /// <summary>A target read once (GuideTargets): its name, and for a "paper:" or "field:" one its form and detail.</summary>
    private struct Target
    {
        public string Name;
        public string Form;
        public bool Field;
        public ClueCategory Category;

        public static Target Of(string name)
        {
            var t = new Target { Name = name };
            t.Field = GuideTargets.TryField(name, out _, out t.Category);
            GuideTargets.TryForm(name, out t.Form);
            return t;
        }
    }

    /// <summary>The arrow's target (a comparison's pick: the value on the paper), and where it points once a value is held (GuideTargets.CompareEnds).</summary>
    private Target _pick, _against;

    /// <summary>The arrow's target as shown first (the probes read it).</summary>
    private string _target;

    /// <summary>TryPaper's reused list of one paper's field boxes (no allocation per frame).</summary>
    private readonly List<Bounds> _boxes = new List<Bounds>();
    private CaseInstance _case;
    private GuidePage _practice;

    /// <summary>The counter's DeskCounter, read once (OnEnable), so the arrow finds its strip without a lookup per frame.</summary>
    private DeskCounter _counter;
    private bool _inspecting, _stamped;

    /// <summary>The intercom the office binder builds on the desk ("intercom"; SetIntercom), or null.</summary>
    private Transform _intercom;

    /// <summary>What the prompt shows: "step", "done", "moment", "practice", "reminder" or "" (the probe and the audit read it).</summary>
    public string ShowingNow => _showing == Showing.None ? string.Empty : _showing.ToString().ToLowerInvariant();

    /// <summary>True while today's guide plate shows (P0-A seam; owner CONTENT, consumed by FEEDBACK: callouts yield to the guide).</summary>
    public bool IsShowing => _showing != Showing.None;

    /// <summary>The FTUE step shown (its id), or empty.</summary>
    public string StepShown => _showing == Showing.Step ? _guide?.CurrentStep(_state)?.id ?? string.Empty : string.Empty;

    /// <summary>Raised when the prompt shows or hides (the wheel note yields to a step).</summary>
    public event Action Changed;

    /// <summary>The prompt.</summary>
    public GuidePrompt Prompt => prompt;

    private void OnEnable()
    {
        if (counter != null)
            counter.TryGetComponent(out _counter);
        if (desk != null)
        {
            desk.PaperExamined += HandleExamined;
            desk.ScanFinished += HandleScan;
        }
        if (inspect != null)
            inspect.Changed += HandleInspect;
        if (stamps != null)
            stamps.Changed += HandleStamps;
        if (board != null)
            board.Logged += HandleLogged;
        if (rulebook != null)
            rulebook.GuideRead += HandleRead;
        if (prompt != null)
        {
            prompt.Skipped += Skip;
            prompt.Acknowledged += Dismiss;
        }
    }

    private void OnDisable()
    {
        if (desk != null)
        {
            desk.PaperExamined -= HandleExamined;
            desk.ScanFinished -= HandleScan;
        }
        if (inspect != null)
            inspect.Changed -= HandleInspect;
        if (stamps != null)
            stamps.Changed -= HandleStamps;
        if (board != null)
            board.Logged -= HandleLogged;
        if (rulebook != null)
            rulebook.GuideRead -= HandleRead;
        if (prompt != null)
        {
            prompt.Skipped -= Skip;
            prompt.Acknowledged -= Dismiss;
        }
    }

    /// <summary>The office camera the arrows are placed through (the office binder's).</summary>
    public void SetCamera(Camera office) => _camera = office;

    /// <summary>The intercom the office binder built on the desk (DeskFurniture): the "intercom" target.</summary>
    public void SetIntercom(Transform intercom) => _intercom = intercom;

    /// <summary>
    /// The shift starts (after the briefing; GameManager): the rulebook's
    /// GUIDE gets the day's sheets and badge; day 1 (or a replay) starts the
    /// FTUE at its first open step; a guided day opens the rulebook on its new
    /// page with the moment's prompt. An FTUE left open by an older save on a
    /// later day is closed, never shown.
    /// </summary>
    public void BeginShift(int day, GuideState state, ContentLibrarySO library)
    {
        _day = day;
        _state = state ?? new GuideState();
        _guide = library != null ? library.Guide : null;
        _shift = true;
        _cases = 0;
        _case = null;
        _practice = null;
        if (_guide == null)
            return;
        if (_replayed)
            Guide.Replay(_state);
        else if (day > 1)
            Guide.CloseShift(_state);
        RefreshGuide();
        _practice = _guide.Practice(day, _state);

        if (Guide.FtueOpen(_state))
        {
            ShowStep();
            return;
        }
        GuidePage page = _guide.MomentPage(day);
        if (page != null)
        {
            if (rulebook != null)
                rulebook.OpenGuide(page.id);
            if (deskView != null)
                deskView.TiltIn();
            Show(Showing.Moment, UiText.Get("guide.newToday"),
                 UiText.Format("guide.moment", page.title, GuideText.Keys(page.check)),
                 false, (page.point, page.point));
        }
        else
        {
            Hide();
        }
    }

    /// <summary>A traveller is at the desk (GameManager): the FTUE's call is done; a moment still up gives way; the day's practice shows when they carry its feature.</summary>
    public void CaseShown(CaseInstance inst)
    {
        _case = inst;
        _stamped = false;
        _cases++;
        if (_guide == null)
            return;
        if (_showing == Showing.Moment || _showing == Showing.Done)
            Hide();
        Record(new GuideEvent(GuideAction.Call));
        if (!Guide.FtueOpen(_state))
            ShowPractice();
        if (_showing == Showing.None && Guide.RemindsOnCase(_day, _cases, _state))
        {
            _remindUntil = Time.unscaledTime + reminderSeconds;
            Show(Showing.Reminder, UiText.Get("guide.remind"), UiText.Get("guide.remindLine"), false, (null, null));
        }
    }

    /// <summary>The traveller is decided (the papers handed back; GameManager): the FTUE's hand-back is done; a practice not done waits for the next traveller who carries it.</summary>
    public void CaseDecided()
    {
        Record(new GuideEvent(GuideAction.HandBack));
        if (_showing == Showing.Practice || _showing == Showing.Reminder)
            Hide();
        _case = null;
    }

    /// <summary>The shift ends (GameManager, before the save): an FTUE still open is over; the prompt hides.</summary>
    public void EndShift()
    {
        if (_state != null)
            Guide.CloseShift(_state);
        _shift = false;
        _replayed = false;
        _case = null;
        Hide();
    }

    /// <summary>Settings' and the F1 card's "Replay the desk tutorial": the FTUE from its first step, on any day (a traveller already at the desk counts as called); the PC closes so the desk is seen.</summary>
    public void Replay()
    {
        _replayed = true;
        if (_state == null)
            return;
        Guide.Replay(_state);
        if (view != null)
            view.FocusOffice();
        if (!_shift || _guide == null)
            return;
        if (_case != null)
            _guide.Record(_state, new GuideEvent(GuideAction.Call));
        ShowStep();
    }

    /// <summary>The prompt's Skip and the cheat menu's "Skip tutorial": an open FTUE is over (it can be replayed); the prompt goes.</summary>
    public void Skip()
    {
        if (Guide.FtueOpen(_state))
            Guide.Skip(_state);
        Hide();
        if (_case != null)
            ShowPractice();
    }

    /// <summary>The prompt's Got it: the moment (back from the reading view to the desk) or the tutorial's last line goes; a practice dismissed counts as done (it never comes back).</summary>
    private void Dismiss()
    {
        if (_showing == Showing.Moment && deskView != null)
            deskView.Return();
        if (_showing == Showing.Practice && _practice != null && _state != null && !_state.practiced.Contains(_practice.id))
            _state.practiced.Add(_practice.id);
        Hide();
    }

    // ---- What the player does ----

    private void HandleExamined(int paper)
    {
        string form = _case != null && paper >= 0 && paper < _case.documents.Count && _case.documents[paper].template != null
            ? _case.documents[paper].template.formNumber
            : string.Empty;
        Record(new GuideEvent(GuideAction.OnDesk, form: form));
    }

    private void HandleScan(int paper, ScanPass pass) => Record(new GuideEvent(GuideAction.Scan));

    private void HandleInspect()
    {
        bool on = inspect != null && inspect.IsOn;
        if (on && !_inspecting)
            Record(new GuideEvent(GuideAction.Inspect));
        _inspecting = on;
    }

    private void HandleStamps()
    {
        bool stamped = stamps != null && stamps.HasVerdict;
        if (stamped && !_stamped)
            Record(new GuideEvent(GuideAction.Stamp));
        _stamped = stamped;
    }

    private void HandleLogged(Finding finding) => Record(new GuideEvent(GuideAction.Compare, finding?.Category));

    /// <summary>A guide sheet was shown: it is read, and the badge follows.</summary>
    private void HandleRead(string pageId)
    {
        if (_state == null || _guide == null || string.IsNullOrEmpty(pageId))
            return;
        Guide.Read(_state, pageId);
        if (rulebook != null)
            rulebook.SetGuideBadge(_guide.Badge(_day, _state));
    }

    /// <summary>One thing done: the FTUE's steps it completes (then the next step, or the last line), and the practice it completes.</summary>
    private void Record(GuideEvent e)
    {
        if (_guide == null || !_shift)
            return;
        if (Guide.FtueOpen(_state))
        {
            if (_guide.Record(_state, e))
            {
                if (_state.ftueDone)
                {
                    _remindUntil = Time.unscaledTime + reminderSeconds; // the last line goes by itself: nothing of the tutorial stays on screen
                    Show(Showing.Done, UiText.Get("guide.done"), GuideText.Keys(_guide.Content.ftueDone), false, (null, null));
                }
                else
                    ShowStep();
            }
            return;
        }
        if (_showing == Showing.Practice && Guide.Practise(_state, _practice, e))
            Hide();
    }

    // ---- What shows ----

    /// <summary>The rulebook's GUIDE for the day: BASICS, then every page introduced so far (today's marked NEW), and the badge.</summary>
    private void RefreshGuide()
    {
        if (rulebook == null)
            return;
        GuideContent content = _guide.Content;
        var sheets = new List<GuideSheet>
        {
            new GuideSheet(string.Empty, content.basicsTitle, string.Join("\n", content.basics.Select(l => "• " + GuideText.Keys(l))), false)
        };
        foreach (GuidePage page in _guide.PagesOn(_day))
            sheets.Add(new GuideSheet(page.id, page.title,
                                      UiText.Format("desk.guide.body", GuideText.Keys(page.check), GuideText.Keys(page.against), GuideText.Keys(page.fault)),
                                      _guide.IsNew(_day, page)));
        rulebook.SetGuide(sheets);
        rulebook.SetGuideBadge(_guide.Badge(_day, _state));
    }

    private void ShowStep()
    {
        GuideStep step = _guide.CurrentStep(_state);
        if (step == null)
        {
            Hide();
            return;
        }
        Show(Showing.Step, UiText.Format("guide.step", _guide.StepNumber(_state), _guide.Content.ftue.Count), GuideText.Keys(step.text), true, GuideTargets.CompareEnds(step));
    }

    /// <summary>The day's practice, when the traveller at the desk carries its feature.</summary>
    private void ShowPractice()
    {
        if (_case == null || _practice == null || _state.practiced.Contains(_practice.id) || _showing != Showing.None)
            return;
        IEnumerable<string> forms = _case.documents.Where(d => d != null && d.template != null).Select(d => d.template.formNumber);
        if (Guide.Carries(_practice, forms))
            Show(Showing.Practice, UiText.Get("guide.practice"), GuideText.Keys(_practice.practice.text), false, GuideTargets.CompareEnds(_practice.practice));
    }

    private void Show(Showing what, string header, string line, bool skip, (string pick, string against) target)
    {
        _showing = what;
        SetTarget(target);
        if (prompt != null)
            prompt.Show(header, line, skip, what != Showing.Reminder);
        Changed?.Invoke();
    }

    private void Hide()
    {
        _showing = Showing.None;
        SetTarget((null, null));
        if (prompt != null)
            prompt.Hide();
        Changed?.Invoke();
    }

    /// <summary>Where the arrow points from now on (and, for a comparison, once a value is held): each target is read once here (GuideTargets), so placing the arrow every frame allocates nothing.</summary>
    private void SetTarget((string pick, string against) target)
    {
        _target = target.pick;
        _pick = Target.Of(target.pick);
        _against = target.against == target.pick ? _pick : Target.Of(target.against);
    }

    // ---- The arrow ----

    /// <summary>
    /// Places the arrow at the target this frame. The plate shows at the desk only (GuidePlateView): it hides on the PC (but for a prompt pointing at it), while the PC
    /// frame powers, while the view turns to the city or back (the black fade between), on the city and on the switchboard; an expired "done" or reminder goes.
    /// </summary>
    private void LateUpdate()
    {
        if ((_showing == Showing.Reminder || _showing == Showing.Done) && Time.unscaledTime >= _remindUntil)
            Hide();
        // Recorded only while it is the step: a look at the board earlier must not skip the steps before it.
        if (_showing == Showing.Step && SwitchboardView.Current != null && SwitchboardView.Current.IsOpen
            && _guide?.CurrentStep(_state)?.action == GuideAction.Switchboard)
            Record(new GuideEvent(GuideAction.Switchboard));
        if (prompt == null || _showing == Showing.None)
        {
            ShowRim(null);
            return;
        }
        bool pc = view != null && view.Current == OfficeView.MonitorFocus;
        SwitchboardView board = SwitchboardView.Current;
        if (!GuidePlateView.Shows(pc, PcFrame.PictureMoving, _pick.Name == "pc", city != null && city.IsOn, city == null || city.Landed, board != null && board.IsOpen))
        {
            ShowRim(null);
            prompt.Hide();
            return;
        }
        if (pc)
        {
            ShowRim(null);
            prompt.HideArrow();
            return;
        }
        // A paper lifted to read keeps the plate off its print (it moves beside it, or hides); the arrow and the rim stay on it.
        bool lifted = DeskDocument.TryReadBox(out Rect paper);
        if (_ui == null)
            _ui = FindFirstObjectByType<OfficeUIController>();
        prompt.DockStrip(deskView != null && deskView.IsOn, _ui != null && _ui.RibbonShown); // the reading view frames work below the top band: the plate is a strip in it
        prompt.KeepClearOfPaper(lifted, paper);
        if (!prompt.IsShown && !prompt.Dodged)
            prompt.Show(prompt.Header, prompt.Line, _showing == Showing.Step, _showing != Showing.Reminder);
        Target target = inspect != null && inspect.ValueHeld ? _against : _pick;
        DeskDocument onCounter = CounterPaper(target);
        ShowRim(onCounter);
        bool isUi = TryUi(target.Name, out RectTransform ui);
        Vector3 world = default;
        bool known = !isUi && !string.IsNullOrEmpty(target.Name) && _camera != null && TryWorld(target, out world);
        // The plate never lies over the AVAILABLE sign's press point, nor over the thing the arrow points at.
        prompt.KeepClear(_camera, sign != null && sign.TryGetComponent(out Collider signBox) ? signBox : null, known ? world : (Vector3?)null);
        if (string.IsNullOrEmpty(target.Name))
        {
            prompt.HideArrow();
            return;
        }
        if (isUi)
            prompt.PointAt(ui);
        else if (known)
        {
            // A thing the reading view does not show (the calendar, the board, the scanner): the way back to the office, where it is.
            Vector3 v = _camera.WorldToViewportPoint(world);
            bool onScreen = v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
            if (!onScreen && deskView != null && deskView.IsOn && deskView.BackControl != null)
                prompt.PointAt(deskView.BackControl);
            else
                prompt.PointAt(_camera, world, onCounter != null);
        }
        else
            prompt.HideArrow();
        // The arrow is an overlay: it never shows over a paper lifted to read, unless it points at that paper or the lifted rulebook.
        if (lifted && target.Form == null && target.Name != "rulebook" && target.Name != "seals")
            prompt.HideArrowOver(paper);
    }

    private OfficeUIController _ui;

    /// <summary>The paper the "paper:" target names when it lies on the counter (it shows tiny there: the arrow sits close and the paper wears the guide's rim); else null.</summary>
    private DeskDocument CounterPaper(Target target)
    {
        if (target.Form == null || target.Field || _case == null || desk == null)
            return null;
        for (int d = 0; d < _case.documents.Count; d++)
        {
            DocumentInstance doc = _case.documents[d];
            if (doc != null && doc.template != null && doc.template.formNumber == target.Form && desk.OnCounter(d))
                return desk.PaperOf(d);
        }
        return null;
    }

    /// <summary>The paper wearing the guide's rim now and the face it is drawn round (HoverHighlighter.SetGuided).</summary>
    private DeskDocument _guided;
    private Renderer _guidedFace, _guidedUpper;

    /// <summary>Puts the guide's rim on <paramref name="paper"/> (null: off), round what it draws (DeskDocument.PaperFace: a booklet opened on the counter changes it), only when that changes.</summary>
    private void ShowRim(DeskDocument paper)
    {
        Renderer face = paper != null ? paper.PaperFace : null, upper = paper != null ? paper.PaperFaceUpper : null;
        if (paper == _guided && face == _guidedFace && upper == _guidedUpper)
            return;
        _guided = paper;
        _guidedFace = face;
        _guidedUpper = upper;
        HoverHighlighter rim = FindFirstObjectByType<HoverHighlighter>();
        if (rim != null)
            rim.SetGuided(face, _camera, upper);
    }

    private bool TryUi(string target, out RectTransform ui)
    {
        ui = target switch
        {
            "stamps" => stampTab,
            "pc" => pcTab,
            _ => null
        };
        return ui != null;
    }

    /// <summary>A world target's point: a named prop, today's rules or (a held seal) its office's row in the Seal Register in the rulebook, or a paper of the traveller's (its printed fields' middle) or one field of it; a paper the traveller has not handed over yet points at the traveller (ask them for it); with nobody at the desk (the morning's moment) a paper has no arrow.</summary>
    private bool TryWorld(Target target, out Vector3 world)
    {
        world = default;
        Transform t = target.Name switch
        {
            "sign" => sign,
            "calendar" => calendar,
            "board" => departureBoard,
            "scanner" => scanner,
            "uv_torch" => desk != null && desk.Hardware != null && desk.Hardware.Torch != null ? desk.Hardware.Torch.transform : null,
            "chip_reader" => desk != null && desk.Hardware != null && desk.Hardware.Reader != null ? desk.Hardware.Reader.transform : null,
            "counter" => _counter != null ? _counter.Strip : counter,
            "stamp_rack" => stamps != null ? stamps.Rack : null,
            "intercom" => _intercom,
            _ => null
        };
        if (t != null)
        {
            world = t.position;
            return true;
        }
        if (target.Name == "switchboard")
        {
            Renderer wall = SwitchboardView.Current != null ? SwitchboardView.Current.WallBoard : null;
            world = wall != null ? wall.bounds.center : default;
            return wall != null;
        }
        if (target.Name == "rulebook" || target.Name == "seals")
        {
            bool seals = target.Name == "seals";
            return rulebook != null && rulebook.TryRulesPoint(seals, seals && inspect != null ? inspect.SealRow(_pick.Form) : 0, out world);
        }
        if (target.Form != null)
        {
            if (TryPaper(target, out world, out bool covered))
                return true;
            if (covered)
                return false; // on the desk but under other papers: no arrow over them (Saleh's playtest 2026-10-07)
        }
        if ((target.Name == "traveller" || (target.Form != null && _case != null)) && traveller != null)
        {
            world = traveller.bounds.center;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Where the traveller's paper the "paper:" or "field:" target names lies on
    /// the desk: one field's box ("field:") or the middle of all its fields'
    /// boxes, where it shows (DeskController.Shows: no other paper over it); else
    /// the first of those boxes that shows; false when it is not on the desk, or
    /// (<paramref name="covered"/>) when every box lies under other papers: the
    /// arrow never floats over a paper to point under it. Allocates nothing: the
    /// target is parsed once when it changes and the boxes list is reused.
    /// </summary>
    private bool TryPaper(Target target, out Vector3 world, out bool covered)
    {
        world = default;
        covered = false;
        string form = target.Form;
        if (_case == null || desk == null || form == null)
            return false;
        bool field = target.Field;
        ClueCategory category = target.Category;
        for (int d = 0; d < _case.documents.Count; d++)
        {
            DocumentInstance doc = _case.documents[d];
            if (doc == null || doc.template == null || doc.template.formNumber != form)
                continue;
            bool any = false;
            Bounds all = default;
            List<Bounds> boxes = _boxes;
            boxes.Clear();
            for (int f = 0; f < doc.fields.Count; f++)
            {
                if (field && doc.fields[f].category != category)
                    continue;
                if (!desk.TryFieldBounds(d, f, out Bounds box))
                    continue;
                if (!any)
                    all = box;
                else
                    all.Encapsulate(box);
                boxes.Add(box);
                any = true;
            }
            if (any)
            {
                if (desk.Shows(d, all.center, _camera))
                {
                    world = all.center;
                    return true;
                }
                foreach (Bounds box in boxes)
                    if (desk.Shows(d, box.center, _camera))
                    {
                        world = box.center;
                        return true;
                    }
                covered = true;
            }
        }
        return false;
    }
}

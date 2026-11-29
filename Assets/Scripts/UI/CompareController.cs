using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Visual-only click-to-compare (Papers, Please style). Pick one value, then
/// another, and both light up and show side by side so the player can spot a
/// mismatch themselves: no automatic verdict. A third pick starts a new
/// comparison; a value picked again clears it. One comparison serves every
/// surface (piece 10): the PC's rows (document fields, reference books,
/// Citizen Records, transcript answers) and the desk's (a held paper's rows,
/// the bubble's answer, a garment from the wheel's look menu) call
/// <see cref="Select"/> with a pick from EvidencePicks. The pair rule and MATCH
/// are ComparePair's (each side's CompareEvidence.MatchValue: a garment shows
/// its item but matches on its place's Culture value). A PC row lights by its
/// key (the PC redesign CM3: IsPicked and PicksChanged, so a value shown in
/// both panes lights in both and stays lit after a redraw); a desk row and
/// the bubble light through the ICompareHighlight they pass. On the PC the
/// workbench (MatchBoard) draws the pair: the held value, the line between
/// the two and the finding (the PC workbench spec §4); at the office the
/// readout (bottom centre, also in inspect mode) shows the held value and then
/// the pair (the verdict and the two values), and keeps it after the workbench
/// lets the pair go (Release; until the next pick or Clear: Saleh's playtest
/// 2026-11-07 and 2026-11-11, "no hud elemnt for compare").
/// </summary>
public sealed class CompareController : MonoBehaviour
{
    /// <summary>The office compare strip (piece 10; optional), shown while a value is picked; its parent, the office case HUD, shows only while the frame is closed.</summary>
    [SerializeField] private GameObject officeBar;

    /// <summary>The office strip's text: the pair on one line, in the verdict's colour.</summary>
    [SerializeField] private TMP_Text officeText;

    /// <summary>Tint applied to a picked value (a row's background, a paper's row, the bubble).</summary>
    [SerializeField] private Color highlightColor = new Color(1f, 0.92f, 0.35f, 0.7f);

    /// <summary>Compare-bar text color when the two values match.</summary>
    [SerializeField] private Color matchColor = new Color(0.05f, 0.45f, 0.12f, 1f);

    /// <summary>Compare-bar text color when the two values differ.</summary>
    [SerializeField] private Color mismatchColor = new Color(0.72f, 0.1f, 0.08f, 1f);

    /// <summary>Compare-bar text color while only one value is picked.</summary>
    [SerializeField] private Color neutralColor = new Color(0.18f, 0.15f, 0.05f, 1f);

    /// <summary>The two sides (the one pair rule).</summary>
    private readonly ComparePair _pair = new ComparePair();

    /// <summary>Where each side lit up by its own object (a desk row, the bubble; null: nowhere, or a PC row lit by its key).</summary>
    private ICompareHighlight _highlightA;
    private ICompareHighlight _highlightB;

    /// <summary>True while the strip shows a note that replaced the pair's line (a deviation logged, already documented): the desk's line does not hide it.</summary>
    private bool _stripNote;

    /// <summary>True while the strip keeps the last pair's line or note after the workbench let the pair go (Release): until the next pick or Clear.</summary>
    private bool _stripKept;

    /// <summary>When the kept line showed (UiMotion.Now) and in which frame: it fades out ResultFade's hold later, and a press in a later frame takes it away at once.</summary>
    private float _keptAt;
    private int _keptFrame;

    /// <summary>The frame the second side was picked in: a pair still standing a frame later is released here (Update), for a board that does not release it (it is inactive while the PC is shut).</summary>
    private int _pairedFrame;

    /// <summary>The strip's opacity group (made when the first line fades).</summary>
    private CanvasGroup _stripGroup;

    /// <summary>True while a paper lifted to read hides the strip (documents-27).</summary>
    private bool _stripLifted;

    /// <summary>
    /// Raised when the second side is picked, with both sides' typed evidence.
    /// The discrepancy system listens to auto-register true contradictions.
    /// </summary>
    public event Action<CompareEvidence, CompareEvidence> PairCompared;

    /// <summary>Raised whenever the picked keys change (a pick, a pair, a clear): keyed rows relight (CM3).</summary>
    public event Action PicksChanged;

    /// <summary>The theme's tint of a picked value (keyed rows read it when they light).</summary>
    public Color HighlightColor => highlightColor;

    /// <summary>The first side as picked (default before a pick; the Deviation Report keeps a proved pair's sides).</summary>
    public ComparePick SideA => _pair.A;

    /// <summary>The second side as picked (default until a pair).</summary>
    public ComparePick SideB => _pair.B;

    /// <summary>True while one value is picked and waits for the second (the workbench holds it).</summary>
    public bool Holding => _pair.HasA && !_pair.IsPaired;

    /// <summary>True while both sides are picked (the workbench lets go of them once every listener has read them).</summary>
    public bool Paired => _pair.IsPaired;

    /// <summary>The readout's smallest size (canvas px; the strip's line shrinks to this to stay on one line).</summary>
    private const float ReadoutLeast = 22f;

    private void Awake()
    {
        if (officeText != null)
        {
            // One line at any pair (the held line wrapped to two and was cut): it shrinks to fit the strip's width instead.
            officeText.textWrappingMode = TextWrappingModes.NoWrap;
            officeText.fontSizeMin = ReadoutLeast;
        }
        if (officeBar != null)
            officeBar.SetActive(false);
        Draw();
    }

    /// <summary>True while the value with <paramref name="key"/> is one of the picked sides.</summary>
    public bool IsPicked(string key) =>
        !string.IsNullOrEmpty(key) && ((_pair.HasA && _pair.A.Key == key) || (_pair.IsPaired && _pair.B.Key == key));

    /// <summary>
    /// Picks a value for comparison (EvidencePicks builds it; its shown text
    /// is the canonical value or an untranslated statement's placeholder, its
    /// evidence always canonical) and lights <paramref name="highlight"/>
    /// (optional: a PC row lights by its key) while it is picked: the same key
    /// again clears the comparison, a first pick waits, a second pairs
    /// (PairCompared), a pick after a pair starts anew.
    /// </summary>
    public void Select(ComparePick pick, ICompareHighlight highlight)
    {
        CompareStep step = _pair.Select(pick);
        if (step == CompareStep.Cleared)
        {
            ClearHighlights();
            Draw();
            PicksChanged?.Invoke();
            return;
        }

        if (step == CompareStep.Pending)
        {
            ClearHighlights();
            _highlightA = highlight;
        }
        else
        {
            _highlightB = highlight;
        }

        highlight?.Show(true, highlightColor);
        Draw();
        PicksChanged?.Invoke();

        if (step == CompareStep.Paired)
        {
            _pairedFrame = Time.frameCount;
            PairCompared?.Invoke(_pair.A.Evidence, _pair.B.Evidence);
        }
    }

    /// <summary>The present culture's compare colours (CultureThemeService at scene load; piece 6).</summary>
    public void ApplyTheme(Color match, Color mismatch, Color neutral, Color highlight)
    {
        matchColor = match;
        mismatchColor = mismatch;
        neutralColor = neutral;
        highlightColor = highlight;
    }

    /// <summary>
    /// Replaces the verdict after a discrepancy registers, so an origin-proof
    /// never reads as a friendly green MATCH: the office strip names the
    /// deviation.
    /// </summary>
    public void ShowDeviation(string summary) => WriteNote(UiText.Pc.Format("compare.deviationLogged", summary), mismatchColor);

    /// <summary>
    /// Replaces the verdict when a pair proves a category that is already in
    /// the Deviation Report, so a second proof visibly adds nothing.
    /// </summary>
    public void ShowAlreadyDocumented(string categoryLabel) => WriteNote(UiText.Pc.Format("compare.alreadyDocumented", categoryLabel), neutralColor);

    /// <summary>
    /// Shows the result of a value held against a rule or today's date
    /// (MatchBoard.Judge): <paramref name="line"/> in the look's colour, kept as
    /// a pair's line is, until the next pick or Clear.
    /// </summary>
    public void ShowResult(string line, FindingLook look)
    {
        WriteNote(line, look == FindingLook.Match ? matchColor : look == FindingLook.Differ ? mismatchColor : neutralColor);
        Keep();
        ShowStrip();
    }

    /// <summary>Marks the strip's line as kept (a result): it leaves by itself after ResultFade's hold (Update).</summary>
    private void Keep()
    {
        _stripKept = true;
        _keptAt = UiMotion.Now;
        _keptFrame = Time.frameCount;
        SetStripAlpha(1f);
    }

    /// <summary>
    /// Fades a kept line out 1 s after it showed (MotionTuningSO.resultHoldSeconds; Saleh 2026-10-06,
    /// "remove the inspect mode dash line after the result shows"), and takes it away at once when the
    /// player presses anywhere in a later frame (any other action). The logged difference stays in the Deviation Report.
    /// </summary>
    private void Update()
    {
        // Every listener has read a pair by the next frame: let it go, so its line is a kept result that fades (audit desk-interaction-34: a face against the photo stood through the stamp step).
        if (_pair.IsPaired && Time.frameCount > _pairedFrame)
            Release();
        if (DeskDocument.ReadLifted != _stripLifted)
        {
            _stripLifted = DeskDocument.ReadLifted;
            SetStripAlpha(1f); // a paper lifted to read keeps the strip off its print (documents-27)
        }
        if (!_stripKept || _pair.HasA)
            return;
        MotionTuningSO tuning = UiMotion.Tuning;
        float hold = tuning != null ? tuning.resultHoldSeconds : ResultFade.DefaultHold;
        float fade = UiMotion.Amount.Still ? 0f : (tuning != null ? tuning.transitSeconds : ResultFade.DefaultFade);
        bool pressed = Time.frameCount > _keptFrame && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        float alpha = pressed ? 0f : ResultFade.Alpha(UiMotion.Now - _keptAt, hold, fade);
        SetStripAlpha(alpha);
        if (alpha > 0f)
            return;
        _stripKept = _stripNote = false;
        Draw();
    }

    /// <summary>Sets the strip's opacity (a CanvasGroup on the bar, made on first use).</summary>
    private void SetStripAlpha(float alpha)
    {
        if (_stripLifted)
            alpha = 0f;
        if (officeBar == null || (alpha >= 1f && _stripGroup == null))
            return;
        if (_stripGroup == null && (_stripGroup = officeBar.GetComponent<CanvasGroup>()) == null)
            _stripGroup = officeBar.AddComponent<CanvasGroup>();
        _stripGroup.alpha = alpha;
    }

    /// <summary>Clears the picks, their highlights and the bars.</summary>
    public void Clear()
    {
        _pair.Clear();
        ClearHighlights();
        Draw();
        PicksChanged?.Invoke();
    }

    /// <summary>
    /// Lets a finished pair go (the workbench, once every listener read it):
    /// the picks and their highlights clear, but the office strip keeps the
    /// pair's line (the verdict and the two values; item 14: it vanished with
    /// the pair after one frame) or the note the pair wrote ("DEVIATION
    /// LOGGED", "ALREADY DOCUMENTED"; CODE-110, BUG-58a) until the next pick
    /// or Clear (the workbench clears at the case's start and end).
    /// </summary>
    public void Release()
    {
        bool keep = _pair.IsPaired || _stripNote;
        _pair.Clear();
        ClearHighlights();
        if (!keep)
        {
            Draw();
        }
        else
        {
            Keep();
            ShowStrip();
        }
        PicksChanged?.Invoke();
    }

    /// <summary>Restores both sides' highlights.</summary>
    private void ClearHighlights()
    {
        _highlightA?.Show(false, highlightColor);
        _highlightB?.Show(false, highlightColor);
        _highlightA = null;
        _highlightB = null;
    }

    /// <summary>Shows the office strip while a value is picked (the pair with MATCH or MISMATCH and the two values, the first pick waiting), unless the desk's line labels the pair; else nothing.</summary>
    private void Draw()
    {
        bool active = _pair.HasA;
        _stripNote = false;
        _stripKept = false;
        SetStripAlpha(1f);
        ShowStrip();

        if (_pair.IsPaired && !_pair.Understood)
        {
            WriteVerdict(UiText.Pc.Format("compare.pair", UiText.Pc.Get("compare.notUnderstood"), _pair.A.Label, _pair.A.Shown, _pair.B.Label, _pair.B.Shown), neutralColor);
        }
        else if (_pair.IsPaired)
        {
            bool match = _pair.Matches;
            string verdict = UiText.Pc.Get(match ? "compare.match" : "compare.mismatch");
            WriteVerdict(UiText.Pc.Format("compare.pair", verdict, _pair.A.Label, _pair.A.Shown, _pair.B.Label, _pair.B.Shown), match ? matchColor : mismatchColor);
        }
        else if (active)
        {
            WriteVerdict(UiText.Pc.Format("compare.pickAnother", _pair.A.Label, _pair.A.Shown), neutralColor);
        }
        else
        {
            WriteVerdict(string.Empty, neutralColor);
        }
    }

    /// <summary>A note in place of the pair's line (shown even while the desk's line labels the pair).</summary>
    private void WriteNote(string officeLine, Color colour)
    {
        WriteVerdict(officeLine, colour);
        _stripNote = true;
        ShowStrip();
    }

    /// <summary>The office strip shows while a value is picked, and keeps a finished pair's line.</summary>
    private void ShowStrip()
    {
        if (officeBar == null)
            return;
        bool on = _pair.HasA || _stripKept;
        if (officeBar.activeSelf != on)
            officeBar.SetActive(on);
    }

    /// <summary>Writes the office strip's line in one colour.</summary>
    private void WriteVerdict(string officeLine, Color colour)
    {
        if (officeText == null)
            return;
        officeText.color = colour;
        officeText.text = officeLine;
    }
}

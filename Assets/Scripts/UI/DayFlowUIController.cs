using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Owns the two day-flow panels in the office:
/// - Morning briefing, "The Temporal Times" (the UI kit's front page,
///   MorningPaper: the world's news, the first timeline headline as the key
///   story and the other TomorrowPackage lines as the small story, under the
///   dateline with the day and today's date; the day's bulletin naming its
///   one new paper or check, lesson 4, on the Bureau memo clipped to it,
///   BureauMemo) before the shift
/// - End-of-day results (the ShiftReport's money ledger at a glance, lesson 5) after the last case
/// All references are optional; unwired panels are skipped gracefully.
/// </summary>
public sealed class DayFlowUIController : MonoBehaviour
{
    [Header("Briefing Panel")]
    /// <summary>Root of the briefing panel.</summary>
    [SerializeField] private GameObject briefingPanel;

    /// <summary>Briefing title ("Day 3: Morning Briefing"), the dateline's left.</summary>
    [SerializeField] private TMP_Text briefingTitleText;

    /// <summary>Today's date in the agency's calendar, the dateline's centre (optional).</summary>
    [SerializeField] private TMP_Text briefingDateText;

    /// <summary>The Bureau memo clipped to the paper ("BUREAU MEMO · DESK 3"), shown on a day with a bulletin (optional).</summary>
    [SerializeField] private GameObject briefingMemo;

    /// <summary>The memo's title (BureauMemo.Title).</summary>
    [SerializeField] private TMP_Text briefingMemoTitleText;

    /// <summary>The memo's body (BureauMemo.Body).</summary>
    [SerializeField] private TMP_Text briefingMemoBodyText;

    /// <summary>The key story's headline (MorningPaper.Headline).</summary>
    [SerializeField] private TMP_Text briefingHeadlineText;

    /// <summary>The key story's deck (optional).</summary>
    [SerializeField] private TMP_Text briefingDeckText;

    /// <summary>The small story's title (optional).</summary>
    [SerializeField] private TMP_Text briefingStoryTitleText;

    /// <summary>The small story's lines (optional).</summary>
    [SerializeField] private TMP_Text briefingStoryText;

    /// <summary>Dummy type shown in the small story's place on a day without one (optional).</summary>
    [SerializeField] private GameObject briefingStoryFiller;

    /// <summary>Starts the shift.</summary>
    [SerializeField] private Button startShiftButton;

    /// <summary>The space (overlay units) kept between the small story's last line and the Bureau memo's top edge.</summary>
    [SerializeField] private float memoClearGap = 12f;

    /// <summary>How far (overlay units) the Bureau memo may drop below its home to clear a long small story; at 16:9 its foot then stays on screen.</summary>
    [SerializeField] private float memoMaxDrop = 80f;

    /// <summary>The smallest size of the small story's type, as a fraction of its built size, when the memo at its lowest still covers it (0.75: on a day whose paper seats famous premades the story runs 18 lines, and 0.85 left the memo over its last line).</summary>
    [SerializeField, Range(0.5f, 1f)] private float storyMinScale = 0.75f;

    [Header("Results Panel")]
    /// <summary>Root of the results panel.</summary>
    [SerializeField] private GameObject resultsPanel;

    /// <summary>Results title ("Day 3: Shift Report").</summary>
    [SerializeField] private TMP_Text resultsTitleText;

    /// <summary>Results body (pay breakdown, citations, departures; stability is the panel's Helix River, never a number).</summary>
    [SerializeField] private TMP_Text resultsBodyText;

    /// <summary>Leaves the office for the home phase.</summary>
    [SerializeField] private Button goHomeButton;

    /// <summary>The Bureau memo's built place (its anchored position), read on the first briefing.</summary>
    private Vector2 _memoHome;

    /// <summary>The small story's built type size (its smallest auto size; 0 until the first briefing reads it).</summary>
    private float _storySize;

    /// <summary>Pending callback for the briefing start button.</summary>
    private Action _onStartShift;

    /// <summary>Pending callback for the go-home button.</summary>
    private Action _onGoHome;

    /// <summary>True if the briefing panel is wired and can be shown.</summary>
    public bool HasBriefingPanel => briefingPanel != null && startShiftButton != null;

    /// <summary>True if the results panel is wired and can be shown.</summary>
    public bool HasResultsPanel => resultsPanel != null && goHomeButton != null;

    /// <summary>Hides both panels on scene start (they pop when told to).</summary>
    private void Awake()
    {
        if (briefingPanel != null) briefingPanel.SetActive(false);
        if (resultsPanel != null) resultsPanel.SetActive(false);

        if (startShiftButton != null)
            startShiftButton.onClick.AddListener(HandleStartShiftClicked);

        if (goHomeButton != null)
            goHomeButton.onClick.AddListener(HandleGoHomeClicked);
    }

    /// <summary>
    /// Shows the morning briefing as the paper's front page (MorningPaper):
    /// the world's first timeline headline as the key story (on a day with
    /// no news and no notes, the debt economy's line of the day, DebtNews.Line)
    /// and the world's other tomorrow package lines as the small story; the
    /// day's <paramref name="bulletin"/> (Papers Please lesson 4,
    /// DayPlanSO.Bulletin, with the new hours) on the Bureau memo, shown only
    /// on a day with one (BureauMemo).
    /// Invokes onStartShift when the player clicks Start (or immediately if unwired).
    /// </summary>
    public void ShowBriefing(WorldState world, string bulletin, Action onStartShift)
    {
        if (!HasBriefingPanel || world == null)
        {
            onStartShift?.Invoke();
            return;
        }

        _onStartShift = onStartShift;

        if (briefingTitleText != null)
            briefingTitleText.text = UiText.Format("briefing.title", world.day);

        // The front page: the world's first headline leads, then every other line in the small story
        // (the desk's own stories, days 7-15, Q9, among them); the clerk's bulletin goes on the memo.
        ContentLibrarySO library = RunManager.HasInstance ? RunManager.Instance.Library : null;
        string quiet = library != null ? DebtNews.Line(library.News.debt, world.runSeed, world.day) : null;
        // The next lines of the debt pool after the quiet headline: the lower main column's two articles, the small story of a quiet day (ui-text-14), and the deck under a headline with none (documents-08; the pool holds twelve lines, so the quiet day's headline, two articles of two lines each, five small story lines and the two deck candidates use eleven of them, so real type runs down to the memo's top and the grey side rules give way).
        string[] debt = new string[11];
        for (int k = 0; k < debt.Length && library != null; k++)
            debt[k] = DebtNews.Line(library.News.debt, world.runSeed, world.day + 1 + k);
        MorningPaper page = MorningPaper.Compose(world.tomorrow.briefingLines, world.tomorrow.newsLines, world.tomorrow.deskLines, quiet, new[] { debt[4], debt[5], debt[6], debt[9], debt[10] }, new[] { debt[7], debt[8] });
        if (briefingDateText != null)
        {
            string today = library != null ? AgencyCalendar.Today(library.Agency.firstDate, world.day) : null;
            briefingDateText.text = today != null ? today.ToUpperInvariant() : string.Empty;
        }
        BureauMemo memo = BureauMemo.Of(bulletin);
        if (briefingMemo != null)
            briefingMemo.SetActive(!memo.IsEmpty);
        if (briefingMemoTitleText != null)
            briefingMemoTitleText.text = memo.Title;
        if (briefingMemoBodyText != null)
            briefingMemoBodyText.text = memo.Body;
        if (briefingHeadlineText != null)
            briefingHeadlineText.text = page.Headline.Length > 0 ? page.Headline : UiText.Get("briefing.empty");
        if (briefingDeckText != null)
            briefingDeckText.text = page.Deck;
        if (briefingStoryTitleText != null)
            briefingStoryTitleText.text = page.StoryTitleKey != null ? UiText.Get(page.StoryTitleKey) : string.Empty;
        if (briefingStoryFiller != null)
            briefingStoryFiller.SetActive(page.StoryLines.Count == 0);

        FitPaperToScreen();
        briefingPanel.SetActive(true);
        FitStory(page.StoryLines);
        FillLead(new[] { debt[0] + " " + debt[1], debt[2] + " " + debt[3] }); // two pool lines make one article body, so real type runs where grey rules stood (ui-text-14)
        FitMain();
        ClearMemo();
        UiAppear.Of(briefingPanel, AppearStyle.Drop).Open(); // the morning paper drops in and settles like paper (the game feel)
        Sounds.Play(SoundCues.DayStart);
    }

    /// <summary>
    /// Keeps the paper at least <see cref="PaperScreenShare"/> of its 1080p size
    /// on screen (briefing-news, 2026-11-28): at 1280x1024 the canvas scales to
    /// 0.67 and the paper uses less than half of the screen's height, so its
    /// body type fell under 9 px cap. The panel's scale rises to make up; its
    /// layout in canvas units does not change.
    /// </summary>
    private void FitPaperToScreen()
    {
        if (briefingPanel == null)
            return;
        Canvas root = briefingPanel.GetComponentInParent<Canvas>(true);
        float scale = root != null ? root.rootCanvas.scaleFactor : 1f;
        float fit = scale > 0f ? Mathf.Max(1f, PaperScreenShare / scale) : 1f;
        if (Mathf.Approximately(fit, _paperFit) && briefingPanel.activeSelf)
            return; // unchanged: leave the drop-in's own scale alone
        _paperFit = fit;
        briefingPanel.transform.localScale = new Vector3(fit, fit, 1f);
    }

    private float _paperFit;

    /// <summary>Re-fits the open paper when the screen's size changes (a resized window).</summary>
    private void Update()
    {
        if (briefingPanel != null && briefingPanel.activeSelf)
            FitPaperToScreen();
    }

    /// <summary>The share of its 1080p size that the morning paper keeps on a small screen.</summary>
    private const float PaperScreenShare = 0.9f;

    /// <summary>The story's type never falls under the type scale's body floor (the scene's baked floor is lower).</summary>
    private const float StoryTypeFloor = 16f;

    /// <summary>
    /// Sets the small story's lines so that they stay readable (briefing-news,
    /// 2026-11-28): the column reaches down to the paper's foot of text, or to
    /// the top of the Bureau memo when it shows. The story keeps the lines
    /// that lead and as many of them as fit at the type scale's floor; a last
    /// line says how many it dropped ("briefing.moreStories"). The grey
    /// dummy type under the column is hidden where the text now runs, so no
    /// rule crosses a line. The panel must be active (the text is measured).
    /// </summary>
    private void FitStory(IReadOnlyList<string> lines)
    {
        if (briefingStoryText == null)
            return;
        var rect = (RectTransform)briefingStoryText.transform;
        var paper = (RectTransform)rect.parent;
        Rect page = paper.rect;
        float floor = page.yMin + StoryFoot * page.height;
        if (briefingMemo != null && briefingMemo.activeSelf)
        {
            var corners = new Vector3[4];
            ((RectTransform)briefingMemo.transform).GetWorldCorners(corners);
            foreach (Vector3 c in corners)
                floor = Mathf.Max(floor, paper.InverseTransformPoint(c).y + StoryMemoGap);
        }
        rect.anchorMin = new Vector2(rect.anchorMin.x, (floor - page.yMin) / page.height);
        rect.anchorMax = new Vector2(rect.anchorMax.x, StoryTop); // up under the heading, so no empty band lies between them (documents-08)
        rect.offsetMin = new Vector2(rect.offsetMin.x, 0f);
        rect.ForceUpdateRectTransforms();
        briefingStoryText.fontSizeMin = Mathf.Max(briefingStoryText.fontSizeMin, StoryTypeFloor);
        briefingStoryText.fontSizeMax = Mathf.Max(briefingStoryText.fontSizeMax, briefingStoryText.fontSizeMin);

        int shown = lines.Count;
        while (true)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < shown; i++)
                sb.AppendLine(UiText.Format("list.bullet", lines[i]));
            if (shown < lines.Count)
                sb.AppendLine(UiText.Format("briefing.moreStories", lines.Count - shown));
            briefingStoryText.text = sb.ToString().TrimEnd(); // no empty last line: the dummy type under the text starts at its last line
            briefingStoryText.ForceMeshUpdate();
            if (shown <= 1 || briefingStoryText.textBounds.size.y <= rect.rect.height)
                break;
            shown--;
        }

        // The side column's dummy type (the scene's "Side0_<line>" bars, 9 lines from 0.34 down to the foot) is spread from under the text to the foot, so no empty band lies between them (documents-08).
        float bottom = paper.InverseTransformPoint(rect.TransformPoint(briefingStoryText.textBounds.min)).y;
        float sideTop = lines.Count == 0 ? page.yMin + SideTop * page.height : bottom - StoryMemoGap;
        float sideFoot = floor; // the memo's top when it shows: the grey rules never peek out beside or behind it (documents-08)
        foreach (Transform bar in paper)
        {
            if (!bar.name.StartsWith("Side", StringComparison.Ordinal) || !int.TryParse(bar.name.Substring(bar.name.IndexOf('_') + 1), out int line))
                continue;
            float y = sideTop - line * Mathf.Min((sideTop - sideFoot) / SideLines, SideSpacing * page.height);
            var r = (RectTransform)bar;
            r.anchorMin = new Vector2(r.anchorMin.x, (y - page.yMin) / page.height);
            r.anchorMax = new Vector2(r.anchorMax.x, r.anchorMin.y);
            bar.gameObject.SetActive(sideTop - sideFoot >= 0.05f * page.height);
        }
    }

    /// <summary>The scene's side dummy type: its top (share of the paper's height) and its line count (OfficeSceneUIBuilder.Paper).</summary>
    private const float SideTop = 0.34f;

    /// <summary>The small story text's top (share of the paper's height; the scene builds it at 0.64, 0.02 under the heading's band).</summary>
    private const float StoryTop = 0.665f;
    private const int SideLines = 9;

    /// <summary>The widest space between two dummy lines (share of the paper's height; the scene's own is 0.023).</summary>
    private const float SideSpacing = 0.034f;

    /// <summary>
    /// Prints two short articles in the lower main column, in place of its grey
    /// dummy type (documents-08): each a copy of the story's text in one half
    /// of the column's box (0.03 to 0.64 of the paper's width, 0.09 to 0.27 of
    /// its height), so the memo (right of 0.64) never covers it; FitMain sets their size and place. Lines that are null or blank leave the dummy type as it is.
    /// </summary>
    private void FillLead(IReadOnlyList<string> articles)
    {
        if (briefingStoryText == null)
            return;
        var paper = (RectTransform)briefingStoryText.transform.parent;
        for (int i = 0; i < 2; i++)
        {
            string line = i < articles.Count ? articles[i] : null;
            Transform at = paper.Find("LeadArticle" + i);
            if (at == null && !string.IsNullOrWhiteSpace(line))
            {
                at = Instantiate(briefingStoryText, paper).transform;
                at.name = "LeadArticle" + i;
                var r = (RectTransform)at;
                float x0 = 0.03f + i * 0.31f;
                r.anchorMin = new Vector2(x0, 0.13f);
                r.anchorMax = new Vector2(x0 + 0.28f, 0.31f); // FitMain sets the height
                r.offsetMin = r.offsetMax = Vector2.zero;
            }
            if (at == null)
                continue;
            var text = at.GetComponent<TMP_Text>();
            text.text = UiText.Format("list.bullet", line ?? string.Empty);
            at.gameObject.SetActive(!string.IsNullOrWhiteSpace(line));
        }
    }

    /// <summary>The top and the foot of the main column's stack, as shares of the paper's height: under the date rule (0.74) and over the Start Shift plate.</summary>
    private const float MainTop = 0.735f, MainFoot = 0.085f;

    /// <summary>The type of the headline, the deck and the two articles grows by one factor between these limits (documents-08).</summary>
    private const float MainScaleMin = 0.75f, MainScaleMax = 1.6f, MainScaleStep = 0.02f;

    /// <summary>The widest gap the stack may keep and the least gap (shares of the paper's height).</summary>
    private const float MainGapMax = 0.01f, MainGapMin = 0.004f;

    private float _headBase, _deckBase, _artBase;

    /// <summary>
    /// Fills the main column (documents-08: day 1 had an empty band of 14.9
    /// percent of the paper): the headline, the deck, the rule and the two
    /// articles stack down from the date rule to the Start Shift plate. The
    /// text is fixed, so only the type can fill the room: it grows by the
    /// least factor at which the gaps between the blocks are under
    /// <see cref="MainGapMax"/>, and the rest of the room is shared in equal
    /// gaps. The panel must be active (the text is measured).
    /// </summary>
    private void FitMain()
    {
        if (briefingHeadlineText == null || briefingDeckText == null || briefingStoryText == null)
            return;
        var paper = (RectTransform)briefingStoryText.transform.parent;
        var articles = new List<TMP_Text>();
        for (int i = 0; i < 2; i++)
            if (paper.Find("LeadArticle" + i) is Transform t && t.gameObject.activeSelf)
                articles.Add(t.GetComponent<TMP_Text>());
        var rule = paper.Find("RuleStory") as RectTransform;
        if (articles.Count == 0 || rule == null)
            return; // no articles: the scene's own layout stands
        if (_headBase <= 0f)
        {
            _headBase = Mathf.Max(briefingHeadlineText.fontSizeMax, briefingHeadlineText.fontSize);
            _deckBase = Mathf.Max(briefingDeckText.fontSizeMax, briefingDeckText.fontSize);
            _artBase = Mathf.Max(briefingStoryText.fontSizeMax, StoryTypeFloor);
        }
        briefingHeadlineText.lineSpacing = HeadlineLeading;
        Rect page = paper.rect;
        bool deck = !string.IsNullOrWhiteSpace(briefingDeckText.text);
        float room = (MainTop - MainFoot) * page.height;
        int gaps = deck ? 4 : 3; // the gaps over the headline, under it, under the deck (the rule) and under the rule

        float Height(TMP_Text t, float size)
        {
            t.enableAutoSizing = false;
            t.fontSize = size;
            t.ForceMeshUpdate(true); // the rendered text's height: the gaps are then the gaps the eye sees
            return t.textBounds.size.y;
        }
        float Stack(float k, out float head, out float dk, out float art)
        {
            head = Height(briefingHeadlineText, _headBase * k);
            dk = deck ? Height(briefingDeckText, _deckBase * k) : 0f;
            art = 0f;
            foreach (TMP_Text a in articles)
                art = Mathf.Max(art, Height(a, Mathf.Max(StoryTypeFloor, _artBase * k)));
            return head + dk + art + 2f; // 2: the rule
        }

        float scale = MainScaleMin;
        for (float k = MainScaleMin; k <= MainScaleMax + 0.001f; k += MainScaleStep)
        {
            float used = Stack(k, out _, out _, out _);
            if (k > MainScaleMin && used > room - gaps * MainGapMin * page.height)
                break;
            scale = k;
            if (used >= room - gaps * MainGapMax * page.height)
                break;
        }

        float h = Stack(scale, out float headH, out float deckH, out float artH);
        float gap = Mathf.Clamp((room - h) / gaps, 0f, MainGapMax * page.height);
        float y = page.yMin + MainTop * page.height - gap;
        void Place(RectTransform r, float height)
        {
            r.anchorMin = new Vector2(r.anchorMin.x, (y - height - page.yMin) / page.height);
            r.anchorMax = new Vector2(r.anchorMax.x, (y - page.yMin) / page.height);
            r.offsetMin = new Vector2(r.offsetMin.x, 0f);
            r.offsetMax = new Vector2(r.offsetMax.x, 0f);
        }
        Place((RectTransform)briefingHeadlineText.transform, headH);
        y -= headH + gap - HeadlineSlack * _headBase * scale; // capitals have no descenders: the deck sits up under them
        if (deck)
        {
            Place((RectTransform)briefingDeckText.transform, deckH);
            y -= deckH + gap;
        }
        float ruleAt = (y - page.yMin) / page.height;
        rule.anchorMin = new Vector2(rule.anchorMin.x, ruleAt);
        rule.anchorMax = new Vector2(rule.anchorMax.x, ruleAt);
        y -= 2f + gap;
        foreach (TMP_Text a in articles)
            Place((RectTransform)a.transform, artH);

        // What the type cannot fill is the scene's dummy type ("Lead<column>_<line>", 9 lines in 3 columns), spread from under the articles to the foot.
        float barTop = y - artH - gap, barFoot = page.yMin + MainFoot * page.height;
        foreach (Transform bar in paper)
        {
            if (!bar.name.StartsWith("Lead", StringComparison.Ordinal) || bar.name.StartsWith("LeadArticle", StringComparison.Ordinal))
                continue;
            int line = int.Parse(bar.name.Substring(bar.name.IndexOf('_') + 1));
            var r = (RectTransform)bar;
            r.anchorMin = new Vector2(r.anchorMin.x, (barTop - (line + 0.5f) / LeadLines * (barTop - barFoot) - page.yMin) / page.height);
            r.anchorMax = new Vector2(r.anchorMax.x, r.anchorMin.y);
            bar.gameObject.SetActive(barTop - barFoot >= MainBarRoom * page.height);
        }
    }

    /// <summary>The share of a headline's type size that lies under its capitals (the space of the descenders); the deck rises into it.</summary>
    private const float HeadlineSlack = 0.2f;

    /// <summary>The headline's line spacing (TMP percent; negative is tighter): large capitals set close, as a front page does.</summary>
    private const float HeadlineLeading = -20f;

    /// <summary>The scene's lead dummy type has 9 lines; it shows when at least this share of the paper's height is left for it.</summary>
    private const int LeadLines = 9;
    private const float MainBarRoom = 0.05f;

    /// <summary>The story column's foot as a fraction of the paper's height (the column rule's foot).</summary>
    private const float StoryFoot = 0.13f;

    /// <summary>The room (canvas units) kept between the story's last line and a memo or a dummy rule.</summary>
    private const float StoryMemoGap = 8f;

    /// <summary>
    /// Shows the end-of-day report (Papers Please lesson 5): the day's desk
    /// <paramref name="hours"/> and the travellers processed out of the queue,
    /// then a money ledger read in one glance
    /// (its currency named once in its header, the amounts bare in one column)
    /// (the right calls times their pay, the free warnings, the wrong calls
    /// times their fine, the stranding fines, the Debt Relief instalment, any
    /// other money, the shift's net in bold, tonight's bills and, in bold, the
    /// wallet after them), then citations and the departures (the panel's
    /// Helix River shows the timeline: no stability number).
    /// Invokes onGoHome when the player clicks Go Home (or immediately if unwired).
    /// </summary>
    public void ShowResults(WorldState world, ShiftLedger ledger, ShiftReport report, ShiftHours hours, Action onGoHome)
    {
        if (!HasResultsPanel || world == null || ledger == null || report == null)
        {
            onGoHome?.Invoke();
            return;
        }

        _onGoHome = onGoHome;

        if (resultsTitleText != null)
            resultsTitleText.text = UiText.Format("results.title", world.day);

        if (resultsBodyText != null)
        {
            var sb = new System.Text.StringBuilder();
            string cr = UiText.Currency(UiText.WalletForm.Inline); // running text names the currency once, in its long name
            string Amount(int amount) => UiText.Format("results.amount", amount);
            void Row(string label, int amount) => sb.AppendLine(UiText.Format("results.row", "<b>" + HomeRules.ChangeMark(-amount) + "</b>" + label, Amount(amount)));

            sb.AppendLine(UiText.Format("results.hours", hours.Open, hours.Close));
            sb.AppendLine(report.Waiting > 0
                ? UiText.Format("results.processedOf", report.Processed, report.Queued, report.Waiting)
                : UiText.Format("results.processedAll", report.Processed));
            sb.AppendLine();
            sb.AppendLine(UiText.Format("results.moneyHeader", cr));
            Row(report.PayRate > 0 ? UiText.Format("results.row.pay", report.Right, report.PayRate) : UiText.Format("results.row.payTotal", report.Right), report.Pay);
            if (report.Warned > 0)
                Row(UiText.Format("results.row.warned", report.Warned), 0);
            if (report.Fined > 0)
                Row(report.PenaltyRate > 0 ? UiText.Format("results.row.fined", report.Fined, report.PenaltyRate) : UiText.Format("results.row.finedTotal", report.Fined), -report.Penalties);
            if (report.Stranded > 0)
                Row(UiText.Format(report.StrandingFines > 0 ? "results.row.strandedFined" : "results.row.stranded", report.Stranded), -report.StrandingFines);
            if (report.WaitFees > 0)
                Row(UiText.Get("results.row.waitFee"), -report.WaitFees);
            if (report.DebtOwed != Account.Unknown)
                Row(UiText.Format("results.row.instalment", report.DebtOwed), -report.Instalment);
            if (report.Other != 0)
                Row(UiText.Get("results.row.other"), report.Other);
            sb.AppendLine(UiText.Format("results.rowBold", UiText.Get("results.row.net"), Amount(report.Net)));
            Row(UiText.Get("results.row.bills"), -report.Bills);
            sb.AppendLine(UiText.Format("results.rowBold", UiText.Get("results.row.after"), report.WalletAfterBills.ToString("#,0")));
            sb.AppendLine();

            if (world.citationsToday > 0)
                sb.AppendLine(UiText.Format("results.citations", world.citationsToday));

            if (ledger.portalFaults > 0)
                sb.AppendLine(UiText.Format("results.portalFaults", ledger.portalFaults));

            if (ledger.UnprovenDenialCount > 0)
                sb.AppendLine(UiText.Format("results.unproven", ledger.UnprovenDenialCount));

            if (ledger.DetainedCount > 0)
                sb.AppendLine(UiText.Format("results.detained", ledger.DetainedCount));

            sb.AppendLine(UiText.Format("results.leisureDepartures", ledger.LeisureDepartures));
            sb.AppendLine(UiText.Format("results.debtReliefDepartures", ledger.DebtReliefDepartures, ledger.DebtPutToWork, cr));

            resultsBodyText.text = sb.ToString();
        }

        resultsPanel.SetActive(true);
        UiAppear.Of(resultsPanel, AppearStyle.Drop).Open(); // the evening paper drops in like the morning one (it came in on one frame)
    }

    /// <summary>Briefing start clicked: close and begin the shift.</summary>
    /// <summary>
    /// The briefing's layout rule (nothing on the briefing hides a line the
    /// player must read): the Bureau memo drops below the small story's last
    /// line, plus <see cref="memoClearGap"/>, at most <see cref="memoMaxDrop"/>
    /// below its home; when it still covers the story there, the story's type
    /// steps down, to <see cref="storyMinScale"/> of its built size at least.
    /// Measured in the panel's own space, so the paper's drop-in motion and
    /// the screen's aspect do not change it.
    /// </summary>
    private void ClearMemo()
    {
        if (briefingMemo == null || briefingStoryText == null)
            return;
        var memo = (RectTransform)briefingMemo.transform;
        if (_storySize <= 0f)
        {
            _memoHome = memo.anchoredPosition;
            _storySize = StorySize;
        }
        memo.anchoredPosition = _memoHome;
        StorySize = _storySize;
        if (!briefingMemo.activeSelf)
            return;

        float overlap = MemoOverlap(memo);
        if (overlap <= 0f)
            return;
        float drop = Mathf.Min(overlap, memoMaxDrop);
        memo.anchoredPosition = _memoHome - new Vector2(0f, drop);
        float floor = _storySize * storyMinScale;
        while (MemoOverlap(memo) > 0f && StorySize - 1f >= floor)
            StorySize -= 1f;
    }

    /// <summary>The small story's type size that sets its lines: its smallest auto size when it sizes itself to its column (the built story does), else its size.</summary>
    private float StorySize
    {
        get => briefingStoryText.enableAutoSizing ? briefingStoryText.fontSizeMin : briefingStoryText.fontSize;
        set
        {
            if (briefingStoryText.enableAutoSizing)
                briefingStoryText.fontSizeMin = value;
            else
                briefingStoryText.fontSize = value;
        }
    }

    /// <summary>How far (panel units) the memo's highest corner reaches above the small story's last line less the gap; 0 or less when clear.</summary>
    private float MemoOverlap(RectTransform memo)
    {
        briefingStoryText.ForceMeshUpdate(true);
        if (briefingStoryText.textInfo.characterCount == 0)
            return 0f;
        Transform space = memo.parent;
        Bounds b = briefingStoryText.textBounds;
        float textBottom = InSpace(briefingStoryText.transform, space, new Vector3(b.center.x, b.min.y, 0f)).y;
        var corners = new Vector3[4];
        memo.GetLocalCorners(corners);
        float memoTop = float.MinValue;
        foreach (Vector3 c in corners)
            memoTop = Mathf.Max(memoTop, InSpace(memo, space, c).y);
        return memoTop + memoClearGap - textBottom;
    }

    /// <summary>A point of <paramref name="t"/>'s local space in <paramref name="space"/> (an ancestor), through the local transforms only.</summary>
    private static Vector3 InSpace(Transform t, Transform space, Vector3 p)
    {
        for (; t != null && t != space; t = t.parent)
            p = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, p);
        return p;
    }

    private void HandleStartShiftClicked()
    {
        if (briefingPanel != null)
            UiAppear.Of(briefingPanel, AppearStyle.Drop).Close(); // the morning paper goes as it came (it left on one frame)

        Action cb = _onStartShift;
        _onStartShift = null;
        cb?.Invoke();
    }

    /// <summary>Go home clicked: close and hand off to the home phase.</summary>
    private void HandleGoHomeClicked()
    {
        if (resultsPanel != null)
            UiAppear.Of(resultsPanel, AppearStyle.Drop).Close(); // the evening paper goes as it came (it left on one frame)

        Action cb = _onGoHome;
        _onGoHome = null;
        cb?.Invoke();
    }
}

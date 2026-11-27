using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The office's HUD, verdict line and citation slip (the case itself is
/// shown by the investigation desk; the legacy era-pick screen is gone,
/// audit R3-011).
/// P0-A carve (docs/pending/CARVE.md): the HUD is in
/// OfficeUIController.Hud.cs. Owner: FEEDBACK.
/// </summary>
public sealed partial class OfficeUIController : MonoBehaviour
{
    [Header("Text")]
    /// <summary>Shows the result after the player decides.</summary>
    [SerializeField] private TMP_Text resultText;

    /// <summary>The verdict line's strip; shown only while the line has text (piece 6 R18).</summary>
    [SerializeField] private GameObject resultBackdrop;

    /// <summary>The verdict ribbon's face (the UI kit's: green for a right call, red for a wrong one, brass for a free warning or a notice); optional.</summary>
    [SerializeField] private Image resultRibbon;

    /// <summary>The UI kit the ribbon's faces come from; optional.</summary>
    [SerializeField] private UiKitSO kit;

    [Header("HUD (optional, null-safe)")]
    /// <summary>Shows current money.</summary>
    [SerializeField] private TMP_Text moneyText;

    /// <summary>Shows today's date and the day number in the taskbar ("14 MAR 2150 · Day 1"; the desk-first redesign: "the date should be on the PC").</summary>
    [SerializeField] private TMP_Text dayText;

    /// <summary>The desk CRT's clock plate's date ("14 MAR 2150", CrtClock; optional).</summary>
    [SerializeField] private TMP_Text crtDateText;

    [Header("Citation Slip (optional, null-safe)")]
    /// <summary>Panel shown when a citation is issued.</summary>
    [SerializeField] private GameObject citationPanel;

    /// <summary>The slip's reason line (CaseVerdict.citationReason).</summary>
    [SerializeField] private TMP_Text citationReasonText;

    /// <summary>The slip's rule and values (CaseVerdict.citationDetail).</summary>
    [SerializeField] private TMP_Text citationDetailText;

    /// <summary>The slip's warning or penalty (CaseVerdict.citationConsequence).</summary>
    [SerializeField] private TMP_Text citationConsequenceText;

    /// <summary>Button that dismisses the citation and continues the day.</summary>
    [SerializeField] private Button citationContinueButton;

    /// <summary>The slip's CITED stamp: hidden as the slip drops in, it slams on (a pop, FeelDirector.Hit at MotionKnobs.citedHit) once the slip has printed.</summary>
    [SerializeField] private GameObject citationStamp;

    /// <summary>Pending continue callback while a citation slip is open.</summary>
    private Action _onCitationDismissed;

    /// <summary>True while a citation slip waits for ACKNOWLEDGE: the traveller's bubble and the guide's plate stay away from it (OfficeCallouts, GuideDirector).</summary>
    public static bool CitationShowing { get; private set; }

    private void OnDisable() => CitationShowing = false;

    /// <summary>
    /// Updates the result label (call from GameManager after validation), on the notice ribbon.
    /// </summary>
    public void SetResultText(string text) => SetResult(text, UiKitNames.VerdictRibbon(null, false));

    /// <summary>Writes the verdict line on <paramref name="ribbon"/> (a UI kit sprite) and shows its strip only while it has text.</summary>
    private void SetResult(string text, string ribbon)
    {
        bool changed = resultText != null && resultText.text != text;
        if (resultText != null)
            resultText.text = text;
        if (kit != null)
        {
            kit.Show(resultRibbon, ribbon);
            if (resultText != null)
                resultText.color = kit.InkOn(ribbon);
        }
        if (resultBackdrop == null)
            return;
        if (!string.IsNullOrEmpty(text))
            KeepRibbonClear();
        resultBackdrop.SetActive(!string.IsNullOrEmpty(text));
        if (changed && !string.IsNullOrEmpty(text))
            UiAppear.Of(resultBackdrop, AppearStyle.Whip).Open(); // the verdict ribbon whips in (the game feel)
    }

    /// <summary>The ribbon's design width (the builder's VerdictStripSize), kept when the canvas has room: the ribbon never covers the guide's plate or the STAMPS tab (ChromeLayout.VerdictStrip).</summary>
    private const float RibbonWidth = 820f;

    /// <summary>Puts the ribbon's strip between the guide's plate and the STAMPS tab on the overlay canvas it hangs from (a canvas of any aspect; the strip's anchor stays top centre).</summary>
    private void KeepRibbonClear()
    {
        if (!(resultBackdrop.transform is RectTransform strip) || strip.GetComponentInParent<Canvas>() is not Canvas canvas || !(canvas.rootCanvas.transform is RectTransform root))
            return;
        float canvasWidth = root.rect.width, tall = strip.sizeDelta.y;
        ChromeLayout.Box box = ChromeLayout.VerdictStrip(canvasWidth, RibbonWidth, tall, -strip.anchoredPosition.y - tall / 2f);
        strip.sizeDelta = new Vector2(box.Right - box.Left, tall);
        strip.anchoredPosition = new Vector2((box.Left + box.Right) / 2f - canvasWidth / 2f, strip.anchoredPosition.y);
    }

    /// <summary>
    /// Shows a verdict: result line, plus a citation slip when issued.
    /// If the citation panel is wired, the day pauses until the player dismisses it;
    /// otherwise onContinue is invoked immediately.
    /// </summary>
    public void ShowVerdict(CaseVerdict verdict, Action onContinue)
    {
        if (verdict == null)
        {
            onContinue?.Invoke();
            return;
        }

        string credits = UiText.Currency(UiText.WalletForm.Inline);
        SetResult(verdict.correct
            ? UiText.Format("verdict.correct", verdict.payAwarded, credits)
            : verdict.moneyPenalty > 0
                ? UiText.Format("verdict.wrongPenalty", verdict.moneyPenalty, credits)
                : UiText.Get("verdict.wrong"),
            UiKitNames.VerdictRibbon(verdict.correct, verdict.wasFreeWarning));

        bool canShowSlip = verdict.citationIssued && citationPanel != null;

        if (!canShowSlip)
        {
            onContinue?.Invoke();
            return;
        }

        // Open the slip and hold the day until dismissed: it drops in and prints line by line (the game feel; the text is whole at once),
        // then its CITED stamp slams on.
        _onCitationDismissed = onContinue;
        if (citationReasonText != null)
            citationReasonText.text = verdict.citationReason;
        if (citationDetailText != null)
            citationDetailText.text = verdict.citationDetail;
        if (citationConsequenceText != null)
            citationConsequenceText.text = verdict.citationConsequence;
        citationPanel.SetActive(true);
        UiAppear.Of(citationPanel, AppearStyle.Drop).Open();
        if (citationStamp != null)
            citationStamp.SetActive(false);
        UiPrint.Print(citationDetailText, SoundCues.CitationPrint, SoundCues.CitationLand, SlamStamp);

        if (citationContinueButton != null)
        {
            CitationShowing = true;
            citationContinueButton.onClick.RemoveListener(HandleCitationDismissed);
            citationContinueButton.onClick.AddListener(HandleCitationDismissed);
        }
        else
        {
            // No button wired: leave the slip visible (next case hides it)
            // but don't block the day.
            _onCitationDismissed = null;
            onContinue?.Invoke();
        }
    }

    /// <summary>The CITED stamp slams onto the printed slip: it pops on with a hit (MotionKnobs.citedHit).</summary>
    private void SlamStamp()
    {
        if (citationStamp == null || citationPanel == null || !citationPanel.activeInHierarchy)
            return;
        citationStamp.SetActive(true);
        UiAppear.Of(citationStamp, AppearStyle.Pop).Open();
        FeelDirector.Hit(UiMotion.Knobs.citedHit);
    }

    /// <summary>
    /// Closes the citation slip and resumes the day.
    /// </summary>
    private void HandleCitationDismissed()
    {
        CitationShowing = false;
        if (citationPanel != null)
            citationPanel.SetActive(false);

        OneShot.Fire(ref _onCitationDismissed);
    }
}

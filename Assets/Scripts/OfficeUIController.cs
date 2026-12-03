using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The office's HUD and verdict line (the case itself is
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

    /// <summary>True while the verdict ribbon shows (the guide's strip narrows then).</summary>
    public bool RibbonShown => resultBackdrop != null && resultBackdrop.activeInHierarchy;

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
    /// Shows a verdict: the result line on the ribbon (a citation's slip is a desk paper: GameManager prints it).
    /// </summary>
    public void ShowVerdict(CaseVerdict verdict)
    {
        if (verdict == null)
            return;

        string credits = UiText.Currency(UiText.WalletForm.Inline);
        SetResult(verdict.correct
            ? UiText.Format("verdict.correct", verdict.payAwarded, credits)
            : verdict.moneyPenalty > 0
                ? UiText.Format("verdict.wrongPenalty", verdict.moneyPenalty, credits)
                : UiText.Get("verdict.wrong"),
            UiKitNames.VerdictRibbon(verdict.correct, verdict.wasFreeWarning));
    }
}

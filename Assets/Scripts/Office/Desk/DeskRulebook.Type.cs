using TMPro;
using UnityEngine;

/// <summary>
/// The folder's type (folder-one-font, Saleh 2026-12-02: "fonts are different sizes"): every page prints its heading at
/// one size (FolderType.Title) and its text at one size (FolderType.Body), none auto-sizes to its content. A heading
/// too long for a line wraps to a second line. The GUIDE's text flows to a further sub page when it is longer than
/// the page's ruled lines (TextMeshPro's page overflow, FolderType.GuideLines lines a page), and its lines step down the
/// sheet's painted rules, each baseline just over a rule (the RULES rows' ruled lines, taken from the rows as built).
/// </summary>
public sealed partial class DeskRulebook
{
    /// <summary>The GUIDE sub page shown (0 first) and how many the open sheet takes.</summary>
    private int _sub;
    private int _subCount = 1;

    /// <summary>How many pages the open GUIDE sheet takes (1 when it fits one).</summary>
    public int GuideSubCount => _subCount;

    /// <summary>The open GUIDE sheet's sub page shown (0 first).</summary>
    public int GuideSub => _sub;

    /// <summary>How far a baseline stands over its rule (shares of the em: the descenders stay under the rule's line, clear of the next line).</summary>
    private const float BaselineGap = 0.2f;

    /// <summary>Paper rows the PAPERS page prints at most (lines on its rules: the page has no footer).</summary>
    private const int PaperLines = 7;

    /// <summary>Takes every page's heading and text off auto size and onto the folder's two sizes (once, as the folder wakes).</summary>
    private void ApplyType()
    {
        foreach (TMP_Text head in new[] { title, papersTitle, guideTitle })
        {
            if (head == null)
                continue;
            Fix(head, FolderType.Title);
            head.textWrappingMode = TextWrappingModes.Normal;
            head.alignment = TextAlignmentOptions.Center;
            head.transform.localPosition += new Vector3(0f, 0f, FolderType.TitleRaise);
        }
        if (guideNew != null && guideNew.GetComponentInChildren<TMP_Text>(true) is TMP_Text mark)
        {
            // the NEW mark keeps its corner at the sheet's top edge, above the headings' glyphs, at one size
            Fix(mark, FolderType.Label);
            RectTransform box = mark.rectTransform;
            box.sizeDelta = new Vector2(box.sizeDelta.x, 0.007f);
            box.localPosition = new Vector3(box.localPosition.x, box.localPosition.y, sheetSize.y / 2f - 0.0035f - 0.001f);
        }
        foreach (TMP_Text text in new[] { none, papersNone, guideBody })
            if (text != null)
                Fix(text, FolderType.Body);
        foreach (Clickable row in rows)
            if (row != null && row.GetComponentInChildren<TMP_Text>(true) is TMP_Text text)
                Fix(text, FolderType.Body);
        foreach (Clickable row in paperRows)
            if (row != null && row.GetComponentInChildren<TMP_Text>(true) is TMP_Text text)
            {
                Fix(text, FolderType.Body);
                text.textWrappingMode = TextWrappingModes.Normal;
            }
        foreach (TMP_Text name in sealNames)
            if (name != null)
                Fix(name, FolderType.Body); // the SEALS page's names are its text (folder-read-lift: they printed at half the body's size)
        if (guideBody != null)
        {
            guideBody.overflowMode = TextOverflowModes.Page;
            guideBody.alignment = TextAlignmentOptions.TopLeft;
        }
    }

    /// <summary>A text at one fixed size (no auto size: its size and both limits are <paramref name="size"/>).</summary>
    private static void Fix(TMP_Text text, float size)
    {
        text.enableAutoSizing = false;
        text.fontSizeMin = size;
        text.fontSizeMax = size;
        text.fontSize = size;
    }

    /// <summary>The rule rows' ruled lines in the pages' space: the foot of row 0 and the pitch between rows (false without rows).</summary>
    private bool RuleGrid(out float foot, out float pitch)
    {
        EnsureRowHomes();
        foot = pitch = 0f;
        if (_rowHomes.Length < 2 || rows[0] == null)
            return false;
        foot = _rowHomes[0].Row.z - _rowHomes[0].BoxSize.z / 2f;
        pitch = Mathf.Abs(_rowHomes[0].Row.z - _rowHomes[1].Row.z);
        return pitch > 0f;
    }

    /// <summary>Prints the open GUIDE sheet's text on the rules (sub page <see cref="_sub"/>) and counts its pages.</summary>
    private void PrintGuideBody(string body)
    {
        if (guideBody == null)
            return;
        guideBody.fontSize = FolderType.Body;
        guideBody.text = System.Text.RegularExpressions.Regex.Replace(body ?? string.Empty, "[\r\n]{2,}", "\n"); // no blank line between the blocks: a line is a line of the page
        TmpFormText.Unbreak(guideBody, guideBody.rectTransform.sizeDelta.x, shrink: false); // only cut a word too wide, never shrunk
        if (RuleGrid(out float foot, out float pitch) && guideBody.font != null && guideBody.font.faceInfo.pointSize > 0f)
        {
            UnityEngine.TextCore.FaceInfo face = guideBody.font.faceInfo;
            float em = FolderType.Body * TmpFormText.WorldEmPerFontSize, unit = em / face.pointSize;
            float step = pitch * FolderType.GuideStep;
            guideBody.lineSpacing = (step - em * face.lineHeight / face.pointSize) / em * 100f; // a line steps half a rule (it may be a hair tight)
            float ascent = face.ascentLine * unit, lineBox = (face.ascentLine - face.descentLine) * unit;
            RectTransform rect = guideBody.rectTransform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, RuledLines.PageHeight(lineBox, step, FolderType.GuideLines));
            // line 0's baseline just over rule 0; the other lines step down one rule each
            float want = foot + BaselineGap * em;
            Vector3 at = rect.localPosition;
            rect.localPosition = new Vector3(at.x, at.y, want + ascent - rect.sizeDelta.y / 2f);
            guideBody.pageToDisplay = 1;
            guideBody.ForceMeshUpdate(true);
            if (guideBody.textInfo.lineCount > 0)
                rect.localPosition += new Vector3(0f, 0f, want - (rect.localPosition.z + guideBody.textInfo.lineInfo[0].baseline)); // as the font drew it
        }
        else
            guideBody.ForceMeshUpdate(true);
        _subCount = Mathf.Max(1, guideBody.textInfo.pageCount);
        _sub = Mathf.Clamp(_sub, 0, _subCount - 1);
        guideBody.pageToDisplay = _sub + 1;
    }

    /// <summary>Turns the open GUIDE sheet to its sub page <paramref name="sub"/> (clamped).</summary>
    public void OpenGuideSub(int sub)
    {
        _sub = Mathf.Clamp(sub, 0, _subCount - 1);
        if (guideBody != null)
            guideBody.pageToDisplay = _sub + 1;
        ShowSheet();
    }

    /// <summary>PREV (-1) or NEXT (+1) on the GUIDE: the sheet's own pages first, then the next sheet's first page (PREV: the previous sheet's last).</summary>
    private void GuideStep(int by)
    {
        int sub = _sub + by;
        if (sub >= 0 && sub < _subCount)
        {
            OpenGuideSub(sub);
            return;
        }
        int sheet = _sheet + by;
        if (sheet < 0 || sheet >= _sheets.Count)
            return;
        OpenGuide(sheet);
        if (by < 0)
            OpenGuideSub(_subCount - 1);
    }

    /// <summary>The PAPERS rows' lines on the rules: a row takes whole rules (its label wraps), and the rows under it step down by as many; a row past the page's rules is not printed.</summary>
    private void LayPapers(int count)
    {
        if (!RuleGrid(out _, out float pitch))
            return;
        float shift = 0f;
        int lines = 0;
        for (int r = 0; r < count && r < paperRows.Length; r++)
        {
            Clickable row = paperRows[r];
            if (row == null || !(row.GetComponentInChildren<TMP_Text>(true) is TMP_Text t))
                continue;
            RowHome home = _rowHomes[r];
            if (t.font != null && t.font.faceInfo.pointSize > 0f)
                t.lineSpacing = RuledLines.Spacing(pitch, t.fontSize * TmpFormText.WorldEmPerFontSize, t.font.faceInfo.lineHeight / t.font.faceInfo.pointSize);
            float extra = RuledLines.Snap(Mathf.Max(0f, t.GetPreferredValues(t.text, home.TextSize.x, 0f).y - home.TextSize.y), pitch);
            lines += 1 + Mathf.RoundToInt(extra / pitch);
            if (lines > PaperLines)
            {
                row.gameObject.SetActive(false);
                continue;
            }
            t.rectTransform.sizeDelta = new Vector2(home.TextSize.x, home.TextSize.y + extra);
            t.transform.localPosition = home.TextPosition - new Vector3(0f, 0f, extra / 2f);
            row.transform.localPosition = home.Row - new Vector3(0f, 0f, shift);
            if (row.TryGetComponent(out BoxCollider b))
            {
                b.center = home.BoxCentre - new Vector3(0f, 0f, extra / 2f);
                b.size = home.BoxSize + new Vector3(0f, 0f, extra);
            }
            shift += extra;
        }
    }
}

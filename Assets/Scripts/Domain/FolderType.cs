/// <summary>
/// The rulebook folder's type sizes (folder-one-font, Saleh 2026-12-02: "fonts are different sizes"): one title size and one
/// body size for every page of every kind (RULES, PAPERS, GUIDE) and every state and language: no page auto-sizes its text to
/// its content. A title too long for a line wraps to a second line; a body too long for a page flows to the next page.
/// TextMeshPro font sizes of a 3D text (one unit is 0.1 m of em, TmpFormText.WorldEmPerFontSize).
/// </summary>
public static class FolderType
{
    /// <summary>The heading of every page (bold).</summary>
    public const float Title = 0.11f;

    /// <summary>The text of every page: the guide's body, the rules, the papers' rows. Its line steps one painted rule.</summary>
    public const float Body = 0.10f;

    /// <summary>How many lines a guide page holds: the sheet's whole height under the heading and over the PREV / NEXT row, two lines to a painted rule (every second baseline stands on a rule, none crosses a glyph).</summary>
    public const int GuideLines = 12;

    /// <summary>The guide's line step as a share of the painted rules' pitch.</summary>
    public const float GuideStep = 0.5f;

    /// <summary>How far the headings stand over the heading band's middle as built (metres): a heading of two lines clears the first text line.</summary>
    public const float TitleRaise = 0.004f;

    /// <summary>The NEW mark's size and its place: a small label in the sheet's top right corner, over the headings' band (it never moves or shrinks a heading).</summary>
    public const float Label = 0.07f;
}

/// <summary>
/// The rulebook folder's type sizes (folder-one-font, Saleh 2026-12-02: "fonts are different sizes"): one title size and one
/// body size for every page of every kind (RULES, PAPERS, GUIDE) and every state and language: no page auto-sizes its text to
/// its content. A title too long for a line wraps to a second line; a body too long for a page flows to the next page.
/// TextMeshPro font sizes of a 3D text (one unit is 0.1 m of em, TmpFormText.WorldEmPerFontSize).
/// </summary>
public static class FolderType
{
    /// <summary>The heading of every page (bold).</summary>
    public const float Title = 0.13f;

    /// <summary>The text of every page: the guide's body, the rules, the papers' rows. Its line steps one painted rule.</summary>
    public const float Body = 0.11f;

    /// <summary>How many ruled lines a guide page holds (the painted rules under the heading, above the PREV / NEXT row).</summary>
    public const int GuideLines = 6;
}

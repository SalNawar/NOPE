using NUnit.Framework;

/// <summary>The folder's text sits on the page's painted rules: one line a rule, a page holds a whole number of lines (folder-one-font).</summary>
public class FolderTypeTests
{
    [Test]
    public void PageHeight_HoldsExactlyTheLinesAndNotOneMore()
    {
        const float box = 0.012f, pitch = 0.0245f;
        for (int lines = 1; lines <= 8; lines++)
        {
            float height = RuledLines.PageHeight(box, pitch, lines);
            Assert.GreaterOrEqual(height, box + (lines - 1) * pitch, "the last line fits");
            Assert.Less(height, box + lines * pitch, "one line more does not");
        }
    }

    [Test]
    public void Spacing_StepsOneWholePitchForALineThatFitsARule()
    {
        // the body size (em 0.011 m, a line 1.2 em) on the rules' pitch: the step is one pitch exactly
        float spacing = RuledLines.Spacing(0.0245f, FolderType.Body * 0.1f, 1.2f);
        float step = FolderType.Body * 0.1f * (1.2f + spacing / 100f);
        Assert.AreEqual(0.0245f, step, 1e-5f);
    }

    [Test]
    public void TheTitleIsLargerThanTheBody()
    {
        Assert.Greater(FolderType.Title, FolderType.Body);
    }
}

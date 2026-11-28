using NUnit.Framework;

/// <summary>The citation slip as a desk paper (D15): its words, its look, no button.</summary>
public sealed class CitationSlipTests
{
    [Test]
    public void TheSlipPrintsTheVerdictsThreeLinesInOrderUnderItsTitle()
    {
        FormSpec spec = CitationSlip.SpecOf("NOTICE", "Approved an expired paper.", "Rule 3. Valid until 2150.", "Warning only.");
        Assert.AreEqual("NOTICE", spec.title);
        Assert.AreEqual(FormBlockKind.Header, spec.blocks[0].kind);
        Assert.AreEqual("Approved an expired paper.", spec.blocks[1].text);
        Assert.AreEqual("Rule 3. Valid until 2150.", spec.blocks[2].text);
        Assert.AreEqual("Warning only.", spec.blocks[3].text);
        Assert.AreEqual(4, spec.blocks.Length, "no block beyond the title and the three lines");
        Assert.AreEqual(1, spec.PageCount);
    }

    [Test]
    public void TheSlipIsAnOffWhiteSlipWithADarkRuleNotRed()
    {
        FormLook look = CitationSlip.SpecOf("t", "a", "b", "c").look;
        Assert.AreEqual(FormFrame.TopBand, look.frame);
        Assert.IsTrue(Rgba.TryParseHex(look.accent, out Rgba rule));
        Assert.IsTrue(Rgba.TryParseHex(look.paper, out Rgba paper));
        Assert.Less(rule.R, 0.25f, "a dark rule");
        Assert.Less(rule.R - rule.G, 0.1f, "never the red banner");
        Assert.Greater(paper.R + paper.G + paper.B, 2.5f, "off-white paper");
        Assert.IsEmpty(look.Problems(0.765f));
        Assert.Greater(look.aspect, 1f, "wide and short: lifted to read it fits the screen");
    }

    [Test]
    public void AMissingLineIsAnEmptyLineNeverNull()
    {
        FormSpec spec = CitationSlip.SpecOf(null, null, null, null);
        foreach (FormBlock b in spec.blocks)
            Assert.IsNotNull(b.text);
    }
}

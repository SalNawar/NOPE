using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Every paper shows its issuing nation (audit item documents-16): the
/// nation's cover colour leans the paper's stock and section bands toward it,
/// and its emblem is the page's watermark; the ink stays readable on every
/// nation's stock.
/// </summary>
public partial class FormLayoutTests
{
    /// <summary>FormStyleSO's default colours (the agency style).</summary>
    private static FormPalette AgencyStyle() => new FormPalette
    {
        Paper = new Rgba(0.95f, 0.92f, 0.82f), Ink = new Rgba(0.1f, 0.09f, 0.08f), LabelInk = new Rgba(0.115f, 0.105f, 0.09f),
        FinePrintInk = new Rgba(0.18f, 0.165f, 0.14f), Rule = new Rgba(0.357f, 0.325f, 0.278f), BoxFill = new Rgba(0.975f, 0.955f, 0.9f),
        Band = new Rgba(0.87f, 0.84f, 0.76f), StampDash = new Rgba(0.42f, 0.39f, 0.345f), Analysis = new Rgba(0.545f, 0.18f, 0.133f),
        Backing = new Rgba(0.129f, 0.137f, 0.161f), BackingInk = new Rgba(0.851f, 0.859f, 0.878f)
    };

    [Test]
    public void PapersOfTwoNations_DifferInStockAndBand()
    {
        var look = new FormLook { frame = FormFrame.TopBand, accent = "#1C3A78" };
        FormPalette egypt = look.Palette(AgencyStyle(), "#1F4A2E"), italy = look.Palette(AgencyStyle(), "#6B1F2A");
        Assert.Greater(System.Math.Abs(egypt.Paper.R - italy.Paper.R), 1e-3f, "the stock leans to each nation");
        Assert.Greater(System.Math.Abs(egypt.Band.G - italy.Band.G), 1e-3f, "so does the band");
        Assert.AreEqual(look.Palette(AgencyStyle()).Paper.R, look.Palette(AgencyStyle(), "").Paper.R, 1e-6f, "no nation: the look's own");
    }

    [Test]
    public void EveryNationsStock_KeepsTheInksReadable()
    {
        List<(string id, string cover)> nations = ContentFixture.PassportCovers();
        Assert.GreaterOrEqual(nations.Count, 8);
        foreach ((string id, string cover) in nations)
            foreach (string paper in new[] { "", "#E4F0E2", "#F7F7F2", "#F8EFE3" })
            {
                FormPalette p = new FormLook { paper = paper, frame = FormFrame.TopBand, accent = "#0F6E7A" }.Palette(AgencyStyle(), cover);
                foreach (Rgba ink in new[] { p.Ink, p.LabelInk, p.FinePrintInk })
                    foreach (Rgba fill in new[] { p.Paper, p.BoxFill, p.Band })
                        Assert.GreaterOrEqual(Contrast.WorstRatio(ink, new[] { fill }), 4.5, $"{id} on a '{paper}' look");
                CollectionAssert.IsEmpty(FormContrast.Problems(p, new List<(string, Rgba)>(), new ContrastRules()), $"{id} on a '{paper}' look");
            }
    }

    [Test]
    public void AnyPaperWithANation_PrintsItsEmblemAsTheWatermark_Once()
    {
        FormData card = CardData();
        card.Emblem = "Crown";
        List<FormItem> marks = Of(FormLayout.Layout(Card(), card, 520f, M, new FakeMeasure()), FormItemKind.Watermark).ToList();
        Assert.AreEqual(1, marks.Count, "a card, a paper with no watermark block");
        Assert.AreEqual("Crown", marks[0].Text);
        Assert.AreEqual(0, Of(FormLayout.Layout(Card(), CardData(), 520f, M, new FakeMeasure()), FormItemKind.Watermark).Count(), "no nation, no mark");
        FormData passport = BookletData();
        passport.Emblem = "Crown";
        PlacedForm page = FormLayout.Layout(Booklet(), passport, 520f, M, new FakeMeasure());
        Assert.AreEqual(1, Of(page, FormItemKind.Watermark).Count(), "a passport shows the large mark under its page too");
        Assert.AreEqual(1, Of(page, FormItemKind.Emblem).Count(), "beside the header's small emblem");
    }
}

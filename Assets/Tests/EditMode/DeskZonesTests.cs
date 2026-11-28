using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

/// <summary>The desk's counter and reading area in numbers (Papers, Please's zones, Saleh 2026-10-06).</summary>
public class DeskZonesTests
{
    private const float Eps = 1e-5f;

    private static string Here([CallerFilePath] string here = "") => here;

    [Test]
    public void TheCounter_IsTheStripAtTheFarEdge()
    {
        Assert.IsTrue(DeskZones.OnCounter(0.3f, 0.3f, 0.14f), "the far edge");
        Assert.IsTrue(DeskZones.OnCounter(0.17f, 0.3f, 0.14f), "inside the strip");
        Assert.IsFalse(DeskZones.OnCounter(0.15f, 0.3f, 0.14f), "nearer: the desk");
        Assert.IsFalse(DeskZones.OnCounter(-0.2f, 0.3f, 0.14f));
    }

    [Test]
    public void TheCounter_AtNineCentimetres_TakesAPaperLetGoSevenCentimetresIn_NotTenCentimetresIn()
    {
        const float far = 0.4f, depth = 0.09f; // DeskConfigSO.counterDepth since counter-strip-9cm
        Assert.IsTrue(DeskZones.OnCounter(far - 0.07f, far, depth), "7 cm in, where the papers came from: handed back");
        Assert.IsFalse(DeskZones.OnCounter(far - 0.10f, far, depth), "10 cm in: not handed back");
        string config = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "Scripts", "Office", "DeskConfigSO.cs"));
        StringAssert.Contains("public float counterDepth = 0.09f;", config, "the knob's default (a ScriptableObject field)");
    }

    [Test]
    public void PapersHandedOver_LineUpAlongTheCounter_InsetFromItsFarEdge()
    {
        (float x0, float y0) = DeskZones.CounterSpot(0, 3, 0f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f);
        (float x1, float y1) = DeskZones.CounterSpot(1, 3, 0f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f);
        (float x2, _) = DeskZones.CounterSpot(2, 3, 0f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f);
        Assert.AreEqual(0.23f, y0, Eps, "the arrival line, inset from the far edge");
        Assert.AreEqual(y0, y1, Eps);
        Assert.AreEqual(-0.16f, x0, Eps);
        Assert.AreEqual(0f, x1, Eps, "centred on the middle");
        Assert.AreEqual(0.16f, x2, Eps);
        Assert.AreEqual(x0, DeskZones.CounterSpot(3, 3, 0f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f).x, Eps, "the spots are reused in turn");
        Assert.AreEqual(0f, DeskZones.CounterSpot(0, 1, 0f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f).x, Eps, "one paper: the middle");
    }

    [Test]
    public void TheRow_StaysOnTheCounter_NarrowerWhenItMust()
    {
        (float x0, _) = DeskZones.CounterSpot(0, 3, 0.45f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f);
        (float x2, _) = DeskZones.CounterSpot(2, 3, 0.45f, -0.5f, 0.5f, 0.3f, 0.07f, 0.16f);
        Assert.AreEqual(0.5f, x2, Eps, "moved back inside");
        Assert.AreEqual(0.18f, x0, Eps);
        (float n0, _) = DeskZones.CounterSpot(0, 5, 0f, -0.1f, 0.1f, 0.3f, 0.07f, 0.16f);
        (float n4, _) = DeskZones.CounterSpot(4, 5, 0f, -0.1f, 0.1f, 0.3f, 0.07f, 0.16f);
        Assert.AreEqual(-0.1f, n0, Eps, "squeezed");
        Assert.AreEqual(0.1f, n4, Eps);
    }

    [Test]
    public void FirstClear_SkipsASpotATakenPaperCovers_AndKeepsTheFirstWhenNoneIsClear()
    {
        (float, float) Spot(int k) => (k * 0.17f, 0f);
        var taken = new System.Collections.Generic.List<(float x, float y, float w, float h)> { (0f, 0f, 0.19f, 0.25f) };
        Assert.AreEqual(2, DeskZones.FirstClear(Spot, 1, 4, taken, 0.19f, 0.25f, 0.005f), "a wide sheet beside a wide sheet (0.17 apart, 0.19 wide) skips to the next spot");
        Assert.AreEqual(1, DeskZones.FirstClear(Spot, 1, 4, new System.Collections.Generic.List<(float x, float y, float w, float h)> { (0f, 0f, 0.14f, 0.2f) }, 0.15f, 0.2f, 0.005f), "narrower papers fit the next spot");
        Assert.AreEqual(1, DeskZones.FirstClear(Spot, 1, 1, taken, 0.19f, 0.25f, 0.005f), "no spot tried is clear: the first");
        Assert.AreEqual(0, DeskZones.FirstClear(Spot, 0, 4, new System.Collections.Generic.List<(float x, float y, float w, float h)>(), 0.19f, 0.25f, 0.005f), "nothing taken: the first");
    }

    [Test]
    public void Ease_IsSmoothstep_Clamped()
    {
        Assert.AreEqual(0f, DeskZones.Ease(-1f));
        Assert.AreEqual(0.5f, DeskZones.Ease(0.5f), Eps);
        Assert.AreEqual(1f, DeskZones.Ease(2f));
    }
}

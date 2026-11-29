using NUnit.Framework;

/// <summary>The dater ink under a culture's accent (StampInkTint, gameplay-progression-07).</summary>
public sealed class StampInkTintTests
{
    // The PrimaryAction fill of each culture theme (Assets/Data/World/Culture), 0 to 1.
    private static readonly float[][] Accents =
    {
        new[] { 0.071f, 0.102f, 0.169f }, new[] { 0.369f, 0.059f, 0.059f }, new[] { 0.071f, 0.204f, 0.337f },
        new[] { 0.086f, 0.086f, 0.086f }, new[] { 0.039f, 0.239f, 0.451f }, new[] { 0.055f, 0.184f, 0.267f },
        new[] { 0.290f, 0.110f, 0.075f }, new[] { 0.071f, 0.110f, 0.180f }, new[] { 0.110f, 0.149f, 0.212f },
    };

    private static float Distance((float r, float g, float b) a, (float r, float g, float b) b)
    {
        float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
        return (float)System.Math.Sqrt(dr * dr + dg * dg + db * db);
    }

    [Test]
    public void GreyAccent_LeavesTheInkAsItIs()
    {
        (float r, float g, float b) ink = StampInkTint.Apply(8, 66, 28, 0.086f, 0.086f, 0.086f);
        Assert.AreEqual(8f, ink.r, 0.01f);
        Assert.AreEqual(66f, ink.g, 0.01f);
        Assert.AreEqual(28f, ink.b, 0.01f);
    }

    [Test]
    public void ApprovedAndDenied_StayClearlyApart_UnderEveryCulture()
    {
        float plain = Distance((8, 66, 28), (100, 8, 14));
        foreach (float[] a in Accents)
        {
            float apart = Distance(StampInkTint.Apply(8, 66, 28, a[0], a[1], a[2]), StampInkTint.Apply(100, 8, 14, a[0], a[1], a[2]));
            Assert.GreaterOrEqual(apart, plain * 0.6f, "the two marks must still read as two different verdicts");
        }
    }

    [Test]
    public void ChinaRed_ShiftsTheApprovedInkOffItsPlainGreen()
    {
        (float r, float g, float b) ink = StampInkTint.Apply(8, 66, 28, 0.369f, 0.059f, 0.059f);
        Assert.Greater(ink.r / ink.g, 8f / 66f, "a red accent warms the green ink");
    }
}

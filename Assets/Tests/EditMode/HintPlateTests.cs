using NUnit.Framework;

/// <summary>The hover hint's rule (HoverHint): the PC bezel's "Back to desk" plate stays shown as the pointer goes to it, a plain hint shows only while hovered.</summary>
public class HintPlateTests
{
    [TestCase(true, false, true)]
    [TestCase(true, true, true)]
    [TestCase(false, false, false)]
    [TestCase(false, true, true)]
    public void Shown_ASteadyPlateAlways_APlainHintWhileHovered(bool steady, bool hovered, bool shown) =>
        Assert.AreEqual(shown, HintPlate.Shown(steady, hovered));

    [Test]
    public void Size_GrowsTowardTheHoverSize_ThenStops()
    {
        float size = 1f;
        for (int frame = 0; frame < 30; frame++)
        {
            float next = HintPlate.Size(size, true, 1.1f, 1.2f, 1f / 60f);
            Assert.GreaterOrEqual(next, size);
            Assert.LessOrEqual(next, 1.1f);
            size = next;
        }
        Assert.AreEqual(1.1f, size, 1e-6f);
    }

    [Test]
    public void Size_ShrinksBackToRest_NeverBelow()
    {
        float size = 1.1f;
        for (int frame = 0; frame < 30; frame++)
            size = HintPlate.Size(size, false, 1.1f, 1.2f, 1f / 60f);
        Assert.AreEqual(1f, size, 1e-6f);
    }

    [Test]
    public void Size_OneFrame_MovesByTheSpeedTimesTheFrame() =>
        Assert.AreEqual(1.02f, HintPlate.Size(1f, true, 1.1f, 1.2f, 1f / 60f), 1e-5f);
}

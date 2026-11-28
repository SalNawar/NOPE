using NUnit.Framework;

/// <summary>The traveller's glitch and walk (TravellerGlitch): its length, its eased amount, the strength-0 switch, the plain fade of Reduced Motion, the shrink.</summary>
public class TravellerGlitchTests
{
    [Test]
    public void Seconds_StrengthZeroIsNoEffect()
    {
        Assert.AreEqual(0f, TravellerGlitch.Seconds(0f, 0.4f, 0.3f, false));
        Assert.AreEqual(0f, TravellerGlitch.Seconds(0f, 0.4f, 0.3f, true));
    }

    [Test]
    public void Seconds_ReducedMotionIsThePlainFade()
    {
        Assert.AreEqual(0.4f, TravellerGlitch.Seconds(1f, 0.4f, 0.3f, false));
        Assert.AreEqual(0.3f, TravellerGlitch.Seconds(1f, 0.4f, 0.3f, true));
    }

    [Test]
    public void Amount_FormingRunsFromGoneToWhole_BreakingUpTheOtherWay()
    {
        Assert.AreEqual(1f, TravellerGlitch.Amount(0f, 0.4f, true), 1e-5f);
        Assert.AreEqual(0f, TravellerGlitch.Amount(0.4f, 0.4f, true), 1e-5f);
        Assert.AreEqual(0.5f, TravellerGlitch.Amount(0.2f, 0.4f, true), 1e-5f);
        Assert.AreEqual(0f, TravellerGlitch.Amount(0f, 0.4f, false), 1e-5f);
        Assert.AreEqual(1f, TravellerGlitch.Amount(0.4f, 0.4f, false), 1e-5f);
    }

    [Test]
    public void Amount_NoLengthIsAtTheEndAtOnce()
    {
        Assert.AreEqual(0f, TravellerGlitch.Amount(0f, 0f, true));
        Assert.AreEqual(1f, TravellerGlitch.Amount(0f, 0f, false));
    }

    [Test]
    public void Ease_IsMonotonicAndSlowAtBothEnds()
    {
        float last = -1f;
        for (int i = 0; i <= 20; i++)
        {
            float e = TravellerGlitch.Ease(i * 0.05f, 1f);
            Assert.GreaterOrEqual(e, last);
            last = e;
        }
        Assert.Less(TravellerGlitch.Ease(0.05f, 1f), 0.01f);
        Assert.Greater(TravellerGlitch.Ease(0.95f, 1f), 0.99f);
    }

    [Test]
    public void Scale_ShrinksToTheKnobAtTheEndOfTheWalk()
    {
        Assert.AreEqual(1f, TravellerGlitch.Scale(0f, 0.3f), 1e-5f);
        Assert.AreEqual(0.3f, TravellerGlitch.Scale(1f, 0.3f), 1e-5f);
    }
}

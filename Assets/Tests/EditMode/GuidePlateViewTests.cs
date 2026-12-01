using NUnit.Framework;

/// <summary>The guide's plate shows at the desk only (GuidePlateView): never over a view change, the city, the PC or the switchboard.</summary>
public class GuidePlateViewTests
{
    [Test]
    public void ThePlate_ShowsAtTheDesk() =>
        Assert.IsTrue(GuidePlateView.Shows(false, false, false, false, true, false));

    [Test]
    public void ThePlate_HidesWhileTheViewTurnsToTheCity_AndOnTheCity() =>
        Assert.IsFalse(GuidePlateView.Shows(false, false, false, true, false, false));

    [Test]
    public void ThePlate_HidesWhileTheViewTurnsBackFromTheCity() =>
        Assert.IsFalse(GuidePlateView.Shows(false, false, false, false, false, false), "the veil is still up: not at rest at the desk");

    [Test]
    public void ThePlate_HidesOnThePc_UnlessTheStepPointsAtIt()
    {
        Assert.IsFalse(GuidePlateView.Shows(true, false, false, false, true, false));
        Assert.IsTrue(GuidePlateView.Shows(true, false, true, false, true, false));
    }

    [Test]
    public void ThePlate_HidesWhileThePcFramePowersOnOrCollapses() =>
        Assert.IsFalse(GuidePlateView.Shows(false, true, false, false, true, false));

    [Test]
    public void ThePlate_HidesOnTheSwitchboard() =>
        Assert.IsFalse(GuidePlateView.Shows(false, false, false, false, true, true));
}

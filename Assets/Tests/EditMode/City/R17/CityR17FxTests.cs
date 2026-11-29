using NUnit.Framework;

/// <summary>city-02: the light trails' screen direction, the Justice Hall spotlights' sweep and the depth of the parallax.</summary>
public class CityR17FxTests
{
    [Test]
    public void ScreenDir_ACarAcrossTheView_RunsAlongTheScreen()
    {
        Assert.IsTrue(CityR17Fx.ScreenDir(0, 0, 100, 1, 0, 0, out double dx, out double dy));
        Assert.AreEqual(1, dx, 1e-9);
        Assert.AreEqual(0, dy, 1e-9);
        Assert.IsTrue(CityR17Fx.ScreenDir(0, 0, 100, -1, 0, 0, out dx, out dy));
        Assert.AreEqual(-1, dx, 1e-9, "heading left");
        Assert.IsTrue(CityR17Fx.ScreenDir(0, 0, 100, 0, 1, 0, out dx, out dy));
        Assert.AreEqual(-1, dy, 1e-9, "a climbing car moves up the plate (y down)");
    }

    [Test]
    public void ScreenDir_ADriveAlongTheViewAxis_HasNoDirection()
    {
        Assert.IsFalse(CityR17Fx.ScreenDir(0, 0, 100, 0, 0, 1, out _, out _), "straight at the camera, on the axis");
        Assert.IsTrue(CityR17Fx.ScreenDir(30, 0, 100, 0, 0, 1, out double dx, out _), "off the axis it moves outwards");
        Assert.Less(dx, 0, "a car to the right driving away closes in on the centre");
    }

    [Test]
    public void SpotAngle_SweepsAroundItsRest_AndHoldsUnderReducedMotion()
    {
        Assert.AreEqual(-14, CityR17Fx.SpotAngle(0, -14, 16, 16, 0, false), 1e-9, "starts at rest");
        Assert.AreEqual(2, CityR17Fx.SpotAngle(4, -14, 16, 16, 0, false), 1e-9, "a quarter period: the sweep's end");
        Assert.AreEqual(-30, CityR17Fx.SpotAngle(12, -14, 16, 16, 0, false), 1e-9, "three quarters: the other end");
        Assert.AreEqual(-14, CityR17Fx.SpotAngle(4, -14, 16, 16, 0, true), 1e-9, "Reduced Motion holds the rest angle");
    }

    [Test]
    public void TheLook_MovesTheNearPlanesAtLeastThreeTimesTheFarOnes()
    {
        CityR17Scene s = CityR17Fixture.Scene;
        CityR17Look look = CityR17Look.For(s);
        look.Snap(1, 0);
        double near = System.Math.Abs(look.ShiftX(s.Planes[10].Parallax));
        for (int i = 0; i <= 4; i++)
            Assert.GreaterOrEqual(near, 3 * System.Math.Abs(look.ShiftX(s.Planes[i].Parallax)), "P10 against P0" + i);
    }
}

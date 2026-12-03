using NUnit.Framework;

/// <summary>
/// The office overlay's view plates and the guide's quiet plate under the
/// painted desk (Saleh 2026-10-28: "where is all the ui?": the CITY [A],
/// PC [Q] and STAMPS [TAB] plates show again in the office view), at both
/// shipped layouts: 1920x1080 (16:9) and 1280x1024 (5:4, where the Expand
/// canvas is 1920 by 1536). The quiet plate docked in the top-right corner
/// before, over the STAMPS tab's right part (canvas x 1392 to 1503, y 16 to 64);
/// it docks top-left now, clear of every plate, and every plate lies on the
/// canvas (ChromeLayout, which Build Office UI and GuidePrompt.Quiet read).
/// </summary>
public class ChromeLayoutTests
{
    [TestCase(1920f, 1080f, 1920f, 1080f)]
    [TestCase(1280f, 1024f, 1920f, 1536f)]
    [TestCase(2560f, 1080f, 2560f, 1080f)]
    public void TheCanvas_ExpandsFromTheReference(float screenWidth, float screenHeight, float width, float height)
    {
        (float w, float h) = ChromeLayout.Canvas(screenWidth, screenHeight);
        Assert.AreEqual(width, w, 0.01f);
        Assert.AreEqual(height, h, 0.01f);
    }

    [TestCase(1920f, 1080f)]
    [TestCase(1280f, 1024f)]
    public void TheQuietGuidePlate_CoversNoViewPlate(float screenWidth, float screenHeight)
    {
        (float width, float height) = ChromeLayout.Canvas(screenWidth, screenHeight);
        ChromeLayout.Box plate = ChromeLayout.QuietPlate();
        Assert.IsTrue(plate.Inside(width, height), $"the plate {plate} on the {width}x{height} canvas");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.StampTab(width)), $"the plate {plate} over the STAMPS tab {ChromeLayout.StampTab(width)}");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.CityTab(height)), $"the plate {plate} over the CITY tab {ChromeLayout.CityTab(height)}");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.PcTab(height)), $"the plate {plate} over the PC tab {ChromeLayout.PcTab(height)}");
    }

    [TestCase(1920f, 1080f)]
    [TestCase(1280f, 1024f)]
    public void TheViewPlates_LieOnTheCanvas_ApartFromEachOther(float screenWidth, float screenHeight)
    {
        (float width, float height) = ChromeLayout.Canvas(screenWidth, screenHeight);
        ChromeLayout.Box stamps = ChromeLayout.StampTab(width), city = ChromeLayout.CityTab(height), pc = ChromeLayout.PcTab(height);
        Assert.IsTrue(stamps.Inside(width, height), $"STAMPS {stamps}");
        Assert.IsTrue(city.Inside(width, height), $"CITY {city}");
        Assert.IsTrue(pc.Inside(width, height), $"PC {pc}");
        Assert.IsFalse(city.Overlaps(pc), $"CITY {city} and PC {pc}");
        Assert.IsFalse(stamps.Overlaps(city), $"STAMPS {stamps} and CITY {city}");
    }

    [TestCase(1920f, 1080f)]
    [TestCase(1280f, 1024f)]
    [TestCase(2560f, 1080f)]
    public void TheInspectPlate_LiesInTheBottomCorner_ClearOfEveryPlateAndTheCompareReadout(float screenWidth, float screenHeight)
    {
        (float width, float height) = ChromeLayout.Canvas(screenWidth, screenHeight);
        ChromeLayout.Box plate = ChromeLayout.InspectPlate(width, height);
        Assert.IsTrue(plate.Inside(width, height), $"INSPECT {plate}");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.StampTab(width)), "INSPECT over STAMPS");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.CityTab(height)), "INSPECT over CITY");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.PcTab(height)), "INSPECT over PC");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.QuietPlate()), "INSPECT over the guide's plate");
        var readout = new ChromeLayout.Box(width / 2f - 700f, height - 84f, width / 2f + 700f, height - 12f); // the compare readout: 1400 x 72 centred, 12 up (OfficeSceneUIBuilder.CompareReadoutSize)
        Assert.IsFalse(plate.Overlaps(readout), $"INSPECT {plate} over the compare readout {readout}");
        Assert.Less(height - plate.Top, 0.09f * height + ChromeLayout.InspectPlateInset, "the plate lies in the bottom band a lifted paper keeps clear (bottomMargin 0.09)");
    }

    [TestCase(1920f, 1080f)]
    [TestCase(1280f, 1024f)]
    [TestCase(2560f, 1080f)]
    public void TheBackPlate_LiesInTheTopRightCorner_ClearOfTheStampsTabAndTheGuidePlate(float screenWidth, float screenHeight)
    {
        (float width, float height) = ChromeLayout.Canvas(screenWidth, screenHeight);
        ChromeLayout.Box plate = ChromeLayout.BackPlate(width);
        Assert.IsTrue(plate.Inside(width, height), $"BACK {plate}");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.StampTab(width)), "BACK over STAMPS");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.QuietPlate()), "BACK over the guide's plate");
    }

    [Test]
    public void ATopRightDock_WouldCoverTheStampsTab()
    {
        // The dock desk v3's round 5 used (anchored top right, the same margin and scale): the reason it moved.
        float w = ChromeLayout.GuidePlateWidth * ChromeLayout.QuietPlateScale, h = ChromeLayout.GuidePlateTall * ChromeLayout.QuietPlateScale;
        var topRight = new ChromeLayout.Box(1920f - ChromeLayout.QuietMargin - w, ChromeLayout.QuietMargin, 1920f - ChromeLayout.QuietMargin, ChromeLayout.QuietMargin + h);
        Assert.IsTrue(topRight.Overlaps(ChromeLayout.StampTab(1920f)));
    }

    [TestCase(1920f)]
    [TestCase(2560f)]
    [TestCase(3440f)]
    public void TheVerdictRibbon_CoversNeitherTheGuidePlateNorTheStampsTab(float canvasWidth)
    {
        ChromeLayout.Box ribbon = ChromeLayout.VerdictStrip(canvasWidth, 820f, 72f, 16f);
        Assert.IsFalse(ribbon.Overlaps(ChromeLayout.QuietPlate()), $"the ribbon {ribbon} over the guide plate");
        Assert.IsFalse(ribbon.Overlaps(ChromeLayout.StampTab(canvasWidth)), $"the ribbon {ribbon} over the STAMPS tab");
        Assert.Greater(ribbon.Right - ribbon.Left, 400f, "the ribbon keeps room for its line");
    }

    [Test]
    public void TheVerdictRibbon_KeepsItsFullWidthAndCentreOnAWideCanvas()
    {
        ChromeLayout.Box ribbon = ChromeLayout.VerdictStrip(3440f, 820f, 72f, 16f);
        Assert.AreEqual(820f, ribbon.Right - ribbon.Left, 0.01f);
        Assert.AreEqual(1720f, (ribbon.Left + ribbon.Right) / 2f, 0.01f);
    }

    [Test]
    public void TheGuidePlate_StaysAtTheMargin_WhenTheSignLiesFarFromIt()
    {
        var sign = new ChromeLayout.Box(800f, 640f, 1000f, 760f); // the office view: the sign low on the screen
        Assert.AreEqual(ChromeLayout.QuietMargin, ChromeLayout.PlateTop(sign, 1080f), 0.01f);
    }

    [TestCase(1080f)]
    [TestCase(1536f)]
    public void TheGuidePlate_DocksUnderTheSign_WhereTheQuietPlateWouldCoverIt(float canvasHeight)
    {
        var sign = new ChromeLayout.Box(600f, 0f, 790f, 150f); // the reading view: the sign in the top left corner
        float top = ChromeLayout.PlateTop(sign, canvasHeight);
        var plate = new ChromeLayout.Box(ChromeLayout.QuietMargin, top, ChromeLayout.QuietMargin + ChromeLayout.GuidePlateWidth, top + ChromeLayout.GuidePlateTall);
        Assert.IsFalse(plate.Overlaps(sign), $"the plate {plate} over the sign {sign}");
        Assert.IsTrue(plate.Inside(ChromeLayout.ReferenceWidth, canvasHeight), $"the plate {plate} on the canvas");
        Assert.IsFalse(plate.Overlaps(ChromeLayout.VerdictStrip(ChromeLayout.ReferenceWidth, 820f, 72f, 16f)), "the plate clears the verdict ribbon");
    }

    [TestCase(1920f, 666f, 1236f)] // the passport at 1920x1080: the plate shrinks and moves to its right
    [TestCase(1920f, 642f, 1390f)] // the TC-520: the left side is roomier
    [TestCase(1920f, 341f, 1422f)] // a ticket: 0.66 of the plate on the right
    [TestCase(1920f, 100f, 400f)] // a paper clear of the plate's place: the plate stays
    public void TheGuidePlate_ClearsALiftedPaper(float canvasWidth, float paperLeft, float paperRight)
    {
        (float left, float scale) = ChromeLayout.PlateBesideLifted(canvasWidth, paperLeft, paperRight);
        Assert.GreaterOrEqual(scale, ChromeLayout.LiftedPlateLeast);
        float right = left + ChromeLayout.GuidePlateWidth * scale;
        Assert.IsTrue(right <= paperLeft || left >= paperRight, $"the plate {left:0}-{right:0} over the paper {paperLeft:0}-{paperRight:0}");
        Assert.LessOrEqual(right, canvasWidth - ChromeLayout.QuietMargin + 0.01f);
    }

    [Test]
    public void TheGuidePlate_HidesBesideAPaperThatLeavesNoRoom()
    {
        (_, float scale) = ChromeLayout.PlateBesideLifted(1920f, 250f, 1650f);
        Assert.AreEqual(0f, scale);
    }

    [TestCase(1080f)]
    [TestCase(1536f)] // 5:4
    public void TheGuideStrip_LiesAboveTheFramedWorkAndALiftedPaper(float canvasHeight)
    {
        float bottom = ChromeLayout.GuideStripTop + ChromeLayout.GuideStripTall;
        Assert.Less(bottom, new DeskViewTuning().topBand, "under the top band the reading view frames");
        Assert.Less(bottom, 0.06f * canvasHeight, "under a lifted paper's top margin (ReadClose.marginShare)");
        Assert.IsFalse(new ChromeLayout.Box(ChromeLayout.QuietMargin, ChromeLayout.GuideStripTop, ChromeLayout.QuietMargin + ChromeLayout.GuidePlateWidth, bottom)
                           .Overlaps(ChromeLayout.BackPlate(1920f)));
    }

    [TestCase(1920f)]
    [TestCase(2400f)]
    public void TheWideGuideStrip_StopsLeftOfTheBackPlate(float canvasWidth)
    {
        float right = ChromeLayout.QuietMargin + ChromeLayout.GuideStripWidth(canvasWidth);
        Assert.LessOrEqual(right + ChromeLayout.ClearGap, ChromeLayout.BackPlate(canvasWidth).Left + 0.01f);
        Assert.Greater(right, ChromeLayout.GuidePlateWidth);
    }
}

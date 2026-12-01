using NUnit.Framework;

/// <summary>
/// The reading view's pose (piece 10 section 11, T2; the desk-first redesign,
/// item 5: an 80 degree tilt; CAM): the fallback pose sits the knob's
/// distance back from the aim point along a view pitched by the knob, the
/// pitch kept between level and straight down; what the solved pose frames
/// (the mat, the stamp rack and the intercom whole, the other side homes by
/// their inner strips, the deal tray by its strip nearest the mat: whole on
/// the plan's map, the mouth of the painted desk's slot), on the plan's map
/// and on the painted desk's measured map (PaintedDeskFixture: the prefab's
/// homes, the map in use while the painted desk shows); the top margin the overlay's
/// chrome band takes at each aspect; papers against the old reading view;
/// the blend's seconds, a cut when motion is still; the controls' fade over
/// the last third of a move (BUG-32b).
/// </summary>
public class DeskViewPoseTests
{
    private const float Eps = 1e-3f;

    private static DeskViewTuning Tuning(float pitch, float distance, float seconds = 0.5f) =>
        new DeskViewTuning { pitch = pitch, distance = distance, seconds = seconds };

    [Test]
    public void Offset_PutsTheCameraOnTheViewThroughTheAimPoint()
    {
        (float back, float up) = DeskViewPose.Offset(Tuning(45f, 1f));
        Assert.AreEqual(0.7071f, back, Eps);
        Assert.AreEqual(0.7071f, up, Eps);

        (back, up) = DeskViewPose.Offset(Tuning(80f, 0.62f));
        Assert.AreEqual(0.62f * 0.17365f, back, Eps, "80 degrees: nearly straight above");
        Assert.AreEqual(0.62f * 0.98481f, up, Eps);
        Assert.AreEqual(80f, DeskViewPose.Pitch(Tuning(80f, 1f)), Eps);
    }

    [Test]
    public void Pitch_StaysBetweenLevelAndStraightDown()
    {
        Assert.AreEqual(DeskViewPose.MaxPitch, DeskViewPose.Pitch(Tuning(120f, 1f)), Eps);
        Assert.AreEqual(0f, DeskViewPose.Pitch(Tuning(-10f, 1f)), Eps);
        (float back, float up) = DeskViewPose.Offset(Tuning(0f, 2f));
        Assert.AreEqual(2f, back, Eps, "level: straight back");
        Assert.AreEqual(0f, up, Eps);
        Assert.AreEqual(0f, DeskViewPose.Offset(Tuning(80f, -1f)).back, Eps, "a negative distance sits on the aim point");
    }

    [Test]
    public void Seconds_AreTheKnobs_ACutWhenMotionIsStill()
    {
        Assert.AreEqual(0.5f, DeskViewPose.Seconds(Tuning(80f, 1f, 0.5f), false), Eps);
        Assert.AreEqual(0f, DeskViewPose.Seconds(Tuning(80f, 1f, 0.5f), true), Eps, "Reduced Motion or a Motion intensity of 0 (MotionAmount.Still): a cut (BUG-64b)");
        Assert.AreEqual(0f, DeskViewPose.Seconds(Tuning(80f, 1f, -1f), false), Eps);
    }

    [Test]
    public void TheDefaults_AreSalehsTilt()
    {
        var t = new DeskViewTuning();
        Assert.AreEqual(90f, t.pitch, Eps, "D81, Saleh 2026-11-28: the desk view is 90 degrees on top");
        Assert.AreEqual(0.94f, t.matFill, Eps, "the mat fills 94 percent of the width (at least 1.6 times the old 57 percent)");
        Assert.Less(t.distance, 1.2f, "the fallback: closer than the old view's 1.2 m to the mat");
        Assert.AreEqual(0.5f, t.seconds, Eps);
        Assert.AreEqual(47.5f, t.fieldOfView, Eps, "the lens main's reading view rested at (50 pushed in by 2.5)");
        Assert.GreaterOrEqual(t.sideReach, 0.08f, "the desk plan's §6: at least 8 x 8 cm of each other side home");
        CollectionAssert.AreEquivalent(new[] { DeskHomeMap.StampRack, DeskHomeMap.Intercom }, t.whole, "the desk plan's §6: rack and intercom 100% in frame");
        CollectionAssert.AreEquivalent(new[] { DeskHomeMap.Scanner, DeskHomeMap.Glasses }, t.body, "desk-view-objects: the scanner and the glasses whole at their body's height");
        CollectionAssert.IsSubsetOf(new[] { DeskHomeMap.ChipReader, DeskHomeMap.Scanner, DeskHomeMap.StampRack, DeskHomeMap.Intercom,
                                            DeskHomeMap.BabelTuner, DeskHomeMap.RulebookPocket, DeskHomeMap.UvTorch, DeskHomeMap.DealTray }, t.homes);
    }

    /// <summary>True when a target within 1e-4 m of (x, y, z) is listed (computed corners: Mono's float arithmetic differs from the house runner's by an ulp).</summary>
    private static bool Has(System.Collections.Generic.List<(float x, float y, float z)> points, float x, float y, float z) =>
        points.Exists(p => System.Math.Abs(p.x - x) < 1e-4f && System.Math.Abs(p.y - y) < 1e-4f && System.Math.Abs(p.z - z) < 1e-4f);

    [Test]
    public void Targets_TheMatWhole_TheRackAndIntercomWhole_TheOtherSideHomesByTheirInnerStrip_TheTrayWhole()
    {
        var t = new DeskViewTuning();
        DeskRect mat = DeskHomeMap.Mat;
        DeskHome[] homes = DeskHomeMap.Approved();
        var points = DeskViewPose.Targets(t, mat, homes);

        Assert.Contains((-0.73f, -0.515f, 0f), points, "the mat's corner on the desk");
        Assert.Contains((0.73f, 0.515f, t.paperLift), points, "and at the papers' lift");

        DeskRect scanner = DeskHomeMap.Find(homes, DeskHomeMap.Scanner).Footprint;
        float inner = scanner.CentreX - scanner.Width / 2f;
        float right = float.MinValue, left = float.MaxValue, scannerFar = float.MinValue;
        foreach ((float x, float y, float z) p in points)
        {
            right = System.Math.Max(right, p.x);
            left = System.Math.Min(left, p.x);
            if (p.y >= scanner.CentreY - scanner.Height / 2f && p.y <= scanner.CentreY + scanner.Height / 2f && p.x > inner)
                scannerFar = System.Math.Max(scannerFar, p.x);
        }
        Assert.AreEqual(scanner.CentreX + scanner.Width / 2f, scannerFar, Eps, "the scanner shows whole (desk-view-objects: it was cut at the right screen edge)");
        DeskRect rack = DeskHomeMap.Find(homes, DeskHomeMap.StampRack).Footprint;
        Assert.IsTrue(Has(points, rack.CentreX + rack.Width / 2f, rack.CentreY + rack.Height / 2f, 0f), "the stamp rack whole: its outer edge is framed");
        // On the landed map (DESK-PLAN ffa5ce5: the scanner stands 8 cm further right, its Auto-Feed tray clear of the mat) the
        // scanner's inner 8 cm reach 6 cm past the rack's outer edge, so the frame's right is the scanner's strip (CAM's landing, 2026-10-27).
        Assert.AreEqual(System.Math.Max(rack.CentreX + rack.Width / 2f, scanner.CentreX + scanner.Width / 2f), right, Eps, "the frame's right: the rack's or the scanner's outer edge, whichever is further");
        DeskRect intercom = DeskHomeMap.Find(homes, DeskHomeMap.Intercom).Footprint;
        Assert.AreEqual(intercom.CentreX - intercom.Width / 2f, left, Eps, "the intercom whole: its outer edge is the frame's left");
        DeskRect babel = DeskHomeMap.Find(homes, DeskHomeMap.BabelTuner).Footprint;
        Assert.IsTrue(Has(points, babel.CentreX + babel.Width / 2f - t.sideReach, babel.CentreY - babel.Height / 2f, 0f), "the tuner by its inner 8 cm");
        Assert.IsFalse(points.Exists(p => System.Math.Abs(p.x - (babel.CentreX - babel.Width / 2f)) < 1e-4f), "not the tuner's outer edge");

        DeskRect tray = DeskHomeMap.Find(homes, DeskHomeMap.DealTray).Footprint;
        Assert.LessOrEqual(tray.Height, t.sideReach + 1e-4f, "the plan's deal tray is 6 cm deep: whole within the strip nearest the mat");
        Assert.IsTrue(Has(points, tray.CentreX - tray.Width / 2f, tray.CentreY + tray.Height / 2f, 0f), "the deal tray whole (at the mat's far edge, within the strip)");
    }

    [Test]
    public void Targets_OnThePaintedDesk_TheRacksOuterEdgeIsTheFramesRight_TheIntercomsTheLeft_TheTrayByItsNearStrip()
    {
        // Desk v3 (the painted desk, the default since DESK-V3 landed) stands the stamp rack's outer edge at x 1.11, 16 cm past the
        // plan's frame right (the scanner's strip at 0.95: ruling 10), and the intercom's at -1.09; its deal tray is the 60 cm slot
        // under the counter (y 0.60 to 1.20, its far 20 cm behind the counter's wall). The pose reads the map in use
        // (DeskLayoutSettings.Homes), so the rack is whole again (the night of 2026-10-28: 4 of 24 rack corners off screen).
        var t = new DeskViewTuning();
        DeskHome[] homes = PaintedDeskFixture.Map();
        var points = DeskViewPose.Targets(t, DeskHomeMap.Mat, homes);

        DeskHome rackHome = DeskHomeMap.Find(homes, DeskHomeMap.StampRack);
        DeskRect rack = rackHome.Footprint;
        DeskRect scanner = DeskHomeMap.Find(homes, DeskHomeMap.Scanner).Footprint;
        float inner = scanner.CentreX - scanner.Width / 2f;
        float right = float.MinValue, left = float.MaxValue, far = float.MinValue;
        foreach ((float x, float y, float z) p in points)
        {
            right = System.Math.Max(right, p.x);
            left = System.Math.Min(left, p.x);
            far = System.Math.Max(far, p.y);
        }
        float rackOuter = rack.CentreX + rack.Width / 2f;
        Assert.That(rackOuter, Is.EqualTo(1.11f).Within(1e-3f), "desk v3's rack: x 0.815 to 1.11");
        Assert.Greater(rackOuter, inner + t.sideReach, "the painted rack stands past the scanner's inner strip (the plan's map had it the other way)");
        Assert.AreEqual(scanner.CentreX + scanner.Width / 2f, right, Eps, "the frame's right: the painted scanner's outer edge (whole, desk-view-objects)");
        Assert.IsTrue(Has(points, rackOuter, rack.CentreY + rack.Height / 2f, rackHome.height), "the rack whole, to its measured top");
        Assert.Greater(rackHome.height, 0.2f, "the painted rack's measured height (its two steps and the daters)");
        Assert.IsTrue(Has(points, scanner.CentreX + scanner.Width / 2f, scanner.CentreY - scanner.Height / 2f, 0f), "the scanner whole");

        DeskRect intercom = DeskHomeMap.Find(homes, DeskHomeMap.Intercom).Footprint;
        Assert.AreEqual(intercom.CentreX - intercom.Width / 2f, left, Eps, "the intercom whole: its outer edge is the frame's left");
        Assert.That(left, Is.EqualTo(-1.09f).Within(1e-3f));
        DeskRect babel = DeskHomeMap.Find(homes, DeskHomeMap.BabelTuner).Footprint;
        Assert.IsTrue(Has(points, babel.CentreX + babel.Width / 2f - t.sideReach, babel.CentreY - babel.Height / 2f, 0f), "the tuner by its inner 8 cm");

        DeskRect tray = DeskHomeMap.Find(homes, DeskHomeMap.DealTray).Footprint;
        float trayNear = tray.CentreY - tray.Height / 2f, trayFar = tray.CentreY + tray.Height / 2f;
        Assert.Greater(tray.Height, 0.5f, "the painted deal tray is the slot under the counter");
        Assert.GreaterOrEqual(trayNear, DeskHomeMap.Mat.CentreY + DeskHomeMap.Mat.Height / 2f, "beyond the mat's far edge");
        Assert.IsTrue(Has(points, tray.CentreX - tray.Width / 2f, trayNear + t.sideReach, 0f), "the tray by its 8 cm strip nearest the mat (its mouth)");
        DeskRect glasses = DeskHomeMap.Find(homes, DeskHomeMap.Glasses).Footprint;
        Assert.AreEqual(System.Math.Max(trayNear + t.sideReach, glasses.CentreY + glasses.Height / 2f), far, Eps, "nothing framed past the tray's mouth or the glasses' tray (whole, desk-view-objects)");
        Assert.IsFalse(points.Exists(p => System.Math.Abs(p.y - trayFar) < 1e-4f), "not the slot's far end behind the counter's wall");
    }

    /// <summary>The strip <see cref="DeskViewPose.Strip"/> gives the footprint against the plan's mat with an 8 cm reach, each edge within 1e-5 m.</summary>
    private static void AssertStrip((float x0, float x1, float y0, float y1) expected, float x0, float x1, float y0, float y1, string why)
    {
        (float sx0, float sx1, float sy0, float sy1) = DeskViewPose.Strip(x0, x1, y0, y1, -0.73f, 0.73f, -0.515f, 0.515f, 0.08f);
        Assert.That(sx0, Is.EqualTo(expected.x0).Within(1e-5f), why + ": x0");
        Assert.That(sx1, Is.EqualTo(expected.x1).Within(1e-5f), why + ": x1");
        Assert.That(sy0, Is.EqualTo(expected.y0).Within(1e-5f), why + ": y0");
        Assert.That(sy1, Is.EqualTo(expected.y1).Within(1e-5f), why + ": y1");
    }

    [Test]
    public void Strip_IsTheEdgeNearestTheMat_OnEverySide_AndTheWholeOfAHomeOverIt()
    {
        AssertStrip((0.84f, 0.92f, -0.14f, 0.1f), 0.84f, 1.3f, -0.14f, 0.1f, "right of the mat: its left strip (desk v3's scanner)");
        AssertStrip((-0.87f, -0.79f, 0.03f, 0.18f), -1.1f, -0.79f, 0.03f, 0.18f, "left of the mat: its right strip (desk v3's tuner)");
        AssertStrip((-0.21f, 0.21f, 0.6f, 0.68f), -0.21f, 0.21f, 0.6f, 1.2f, "beyond the mat: its near strip (desk v3's deal tray, the slot's mouth)");
        AssertStrip((-0.1f, 0.1f, -0.68f, -0.6f), -0.1f, 0.1f, -0.9f, -0.6f, "before the mat: its far strip");
        AssertStrip((-0.22f, 0.22f, 0.515f, 0.575f), -0.22f, 0.22f, 0.515f, 0.575f, "the plan's tray at the mat's far edge: whole within the strip");
        AssertStrip((-0.2f, 0.2f, -0.2f, 0.2f), -0.2f, 0.2f, -0.2f, 0.2f, "over the mat: whole");
        AssertStrip((0.8f, 0.88f, 0.6f, 0.9f), 0.8f, 1.2f, 0.6f, 0.9f, "a corner home: its side strip");
    }

    [Test]
    public void TopMargin_IsTheChromeBand_AtTheCanvasRowsOfTheAspect()
    {
        var t = new DeskViewTuning();
        Assert.AreEqual(96f, t.topBand, Eps, "the case HUD's strips and the Back control (16..88 px) and a gap");
        Assert.AreEqual(1080f, DeskViewPose.CanvasRows(16f / 9f), Eps);
        Assert.AreEqual(1080f, DeskViewPose.CanvasRows(2560f / 1080f), Eps, "wider than 16:9: more columns, the same rows");
        Assert.AreEqual(1200f, DeskViewPose.CanvasRows(1.6f), Eps, "16:10: the canvas expands to 1200 rows");
        Assert.AreEqual(1536f, DeskViewPose.CanvasRows(1.25f), Eps, "5:4: 1536 rows");
        Assert.AreEqual(96f / 540f, DeskViewPose.TopMargin(t, 16f / 9f), Eps);
        Assert.AreEqual(96f / 768f, DeskViewPose.TopMargin(t, 1.25f), Eps, "the same band is a smaller share of a taller canvas");
        t.topBand = -5f;
        Assert.AreEqual(0f, DeskViewPose.TopMargin(t, 16f / 9f), Eps);
    }

    [Test]
    public void PaperShare_IsAgainstTheOldReadingView()
    {
        Assert.AreEqual(1f, DeskViewPose.PaperShare(DeskViewPose.OldDistance, DeskViewPose.OldFieldOfView), Eps, "the old view itself");
        Assert.AreEqual(0.5f, DeskViewPose.PaperShare(1.6f, 47.5f), Eps, "twice as far, half as big");
        float wider = DeskViewPose.PaperShare(0.8f, 50f);
        Assert.Less(wider, 1f, "the same distance through a wider lens shows papers smaller");
        Assert.AreEqual(0f, DeskViewPose.PaperShare(0f, 47.5f), Eps);
    }

    [Test]
    public void Targets_WithoutHomes_AreTheMatAlone()
    {
        var t = new DeskViewTuning();
        Assert.AreEqual(8, DeskViewPose.Targets(t, DeskHomeMap.Mat, null).Count);
        t.homes = new[] { "noSuchHome" };
        Assert.AreEqual(8, DeskViewPose.Targets(t, DeskHomeMap.Mat, DeskHomeMap.Approved()).Count, "an unknown id frames nothing");
    }

    [Test]
    public void ControlAlpha_StaysOutForTwoThirdsOfTheMove_ThenFadesInByItsEnd()
    {
        Assert.AreEqual(0f, DeskViewPose.ControlAlpha(0f, 0.6f), Eps, "nothing on frame 0");
        Assert.AreEqual(0f, DeskViewPose.ControlAlpha(0.399f, 0.6f), Eps, "nothing until 2/3");
        Assert.AreEqual(0.5f, DeskViewPose.ControlAlpha(0.5f, 0.6f), Eps, "half way through the last third");
        Assert.AreEqual(1f, DeskViewPose.ControlAlpha(0.6f, 0.6f), Eps, "in by the move's end");
        Assert.AreEqual(1f, DeskViewPose.ControlAlpha(9f, 0.6f), Eps);
        Assert.AreEqual(1f, DeskViewPose.ControlAlpha(0f, 0f), Eps, "a cut (Reduced Motion): at once");
    }

    private static readonly DeskRect Mat = new DeskRect(0f, 0f, 1.46f, 1.03f);

    /// <summary>The mat's width on the screen as a share of the screen's width, from the pose's distance (straight down).</summary>
    private static float MatShare(DeskViewTuning t, float aspect, (float aimX, float aimY, float distance) pose) =>
        Mat.Width / (2f * pose.distance * (float)System.Math.Tan(t.fieldOfView * System.Math.PI / 360.0) * aspect);

    [Test]
    public void MatFit_FillsTheKnobsShareOfTheWidth_AtBothScreens()
    {
        var t = new DeskViewTuning();
        foreach (float aspect in new[] { 16f / 9f, 5f / 4f })
        {
            Assert.IsTrue(DeskViewPose.MatFit(t, Mat, t.fieldOfView, aspect, out var pose));
            Assert.AreEqual(t.matFill, MatShare(t, aspect, pose), 1e-3f, "aspect " + aspect);
            Assert.GreaterOrEqual(MatShare(t, aspect, pose), 0.88f, "D81: at least 88 percent of the width");
        }
    }

    [Test]
    public void MatFit_KeepsTheLeftoverWidthOnTheRail_AndTheMatBelowTheTopBand()
    {
        var t = new DeskViewTuning();
        float aspect = 16f / 9f;
        DeskViewPose.MatFit(t, Mat, t.fieldOfView, aspect, out var pose);
        float tan = (float)System.Math.Tan(t.fieldOfView * System.Math.PI / 360.0);
        float viewW = 2f * pose.distance * tan * aspect, viewH = 2f * pose.distance * tan;
        float left = pose.aimX - viewW / 2f, right = pose.aimX + viewW / 2f;
        Assert.Less(left, -Mat.Width / 2f, "the mat's left edge is on the screen");
        Assert.Greater(right, Mat.Width / 2f, "and its right edge");
        Assert.AreEqual(t.railBias, (right - Mat.Width / 2f) / (viewW - Mat.Width), 1e-3f, "the leftover width sits by the rail");
        float band = DeskViewPose.TopMargin(t, aspect) / 2f * viewH;
        float underBand = pose.aimY + viewH / 2f - band; // the world y at the band's lower edge
        float cutFar = Mat.Height / 2f - underBand, cutNear = (pose.aimY - viewH / 2f) - -Mat.Height / 2f;
        Assert.AreEqual(cutFar, cutNear, 1e-3f, "a mat taller than the room is cut the same at both edges");
    }

    [Test]
    public void RackPitch_IsStraightDownWithinADegree_AndUnderWhatTheOldSolveRefuses()
    {
        Assert.Less(DeskViewPose.RackPitch, 90f, "LensFit.Reading refuses 90");
        Assert.GreaterOrEqual(DeskViewPose.RackPitch, 89f, "D81: within a degree of straight down");
    }

    [Test]
    public void MatFit_IsOffWithoutTheKnob_AndRefusesABadLens()
    {
        Assert.IsFalse(DeskViewPose.MatFit(new DeskViewTuning { matFill = 0f }, Mat, 47.5f, 1.7f, out _), "0 gives the old solve back");
        Assert.IsFalse(DeskViewPose.MatFit(new DeskViewTuning(), Mat, 0f, 1.7f, out _));
        Assert.IsFalse(DeskViewPose.MatFit(new DeskViewTuning(), Mat, 47.5f, 0f, out _));
    }

    [Test]
    public void PapersOpen_OnlyInTheDeskView_OrWithoutOne()
    {
        Assert.IsFalse(DeskViewRules.PapersOpen(true, false), "D82: the office view opens nothing");
        Assert.IsTrue(DeskViewRules.PapersOpen(true, true));
        Assert.IsTrue(DeskViewRules.PapersOpen(false, false), "no desk view bound: nothing can tilt");
    }

    [Test]
    public void PocketInView_AtTheLeftEdgeOrWhileTheFolderIsBusy()
    {
        Assert.IsFalse(DeskViewRules.PocketInView(false, true, false, 0.5f, 0.06f, 0.4f), "U4: the pointer mid-screen keeps the mat framing");
        Assert.IsTrue(DeskViewRules.PocketInView(false, true, false, 0.03f, 0.06f, 0.4f), "the pointer at the left edge brings the pocket");
        Assert.IsFalse(DeskViewRules.PocketInView(false, true, false, 0.2f, 0.06f, 0.4f), "past the edge it does not bring it");
        Assert.IsTrue(DeskViewRules.PocketInView(true, true, false, 0.2f, 0.06f, 0.4f), "once shown it stays while the pointer goes to the book");
        Assert.IsFalse(DeskViewRules.PocketInView(true, true, false, 0.6f, 0.06f, 0.4f), "it goes when the pointer leaves the left part");
        Assert.IsFalse(DeskViewRules.PocketInView(false, false, false, 0.01f, 0.06f, 0.4f), "no folder in the pocket: the edge brings nothing");
        Assert.IsTrue(DeskViewRules.PocketInView(false, false, true, 0.9f, 0.06f, 0.4f), "a held or moving folder shows the pocket wherever the pointer is");
    }

    [Test]
    public void SpeechWaits_OnlyForANewBubbleWhileTheCameraMoves()
    {
        Assert.AreEqual(0.5f, DeskViewRules.MoveSecondsLeft(0f, 0.5f), 1e-6f, "V7: the hand-back frame, the whole blend is left");
        Assert.AreEqual(0.2f, DeskViewRules.MoveSecondsLeft(0.3f, 0.5f), 1e-6f);
        Assert.AreEqual(0f, DeskViewRules.MoveSecondsLeft(0.6f, 0.5f), "the blend is over");
        Assert.AreEqual(0f, DeskViewRules.MoveSecondsLeft(0f, 0f), "a view that never moved");
        Assert.IsTrue(DeskViewRules.SpeechWaits(0.5f, false), "V7: no new bubble while the camera moves");
        Assert.IsFalse(DeskViewRules.SpeechWaits(0f, false), "the camera is still");
        Assert.IsFalse(DeskViewRules.SpeechWaits(0.5f, true), "a bubble already up stays as it is");
    }

    [Test]
    public void DeadPressAsksRack_NeverFromADaterThatActs()
    {
        Assert.IsTrue(DeskViewRules.DeadPressAsksRack(true, false), "the office view: a press on a dater takes the rack framing");
        Assert.IsFalse(DeskViewRules.DeadPressAsksRack(true, true), "the desk view: a press on a mid-stroke dater does not pan the mat");
        Assert.IsFalse(DeskViewRules.DeadPressAsksRack(false, false), "no case at the desk");
    }

    [Test]
    public void ResultFade_DefaultsLeaveWithinHalfASecond()
    {
        Assert.LessOrEqual(ResultFade.DefaultHold + ResultFade.DefaultFade, 1.25f, "a result's line and strip are gone 1.25 s after it shows, readable through the hold (audit desk-interaction-34)");
        Assert.AreEqual(0f, ResultFade.Alpha(1.25f, ResultFade.DefaultHold, ResultFade.DefaultFade), 1e-6f);
    }

    [Test]
    public void ResultFade_HoldsThenEasesOutAndEnds()
    {
        Assert.AreEqual(1f, ResultFade.Alpha(0f, 1.5f, 0.2f), 1e-6f);
        Assert.AreEqual(1f, ResultFade.Alpha(1.5f, 1.5f, 0.2f), 1e-6f, "the hold is the full 1.5 s");
        Assert.AreEqual(0.5f, ResultFade.Alpha(1.6f, 1.5f, 0.2f), 1e-5f, "smoothstep: half way at half the fade");
        float early = ResultFade.Alpha(1.55f, 1.5f, 0.2f);
        Assert.Less(early, 1f);
        Assert.Greater(early, 0.8f, "eased: it starts slowly");
        Assert.AreEqual(0f, ResultFade.Alpha(1.7f, 1.5f, 0.2f), 1e-6f);
        Assert.AreEqual(0f, ResultFade.Alpha(1.5001f, 1.5f, 0f), "no fade length: gone after the hold");
    }

    [Test]
    public void DatersAct_OnlyWhenLiveAndTheMachinesAreLive()
    {
        Assert.IsTrue(DeskViewRules.DatersAct(true, true), "the desk view with a paper on the desk");
        Assert.IsFalse(DeskViewRules.DatersAct(true, false), "Saleh 2026-10-28: the office view's daters do not act");
        Assert.IsFalse(DeskViewRules.DatersAct(false, true), "no case at the desk");
        Assert.IsFalse(DeskViewRules.DatersAct(false, false));
    }

    [Test]
    public void LiftedAfterClick_TogglesInTheDeskView_AndNeverInTheOffice()
    {
        Assert.IsTrue(DeskViewRules.LiftedAfterClick(false, true, false), "a click lifts");
        Assert.IsFalse(DeskViewRules.LiftedAfterClick(true, true, false), "the second click puts it back");
        Assert.IsFalse(DeskViewRules.LiftedAfterClick(false, false, false), "the office view lifts nothing");
        Assert.IsFalse(DeskViewRules.LiftedAfterClick(false, true, true), "a click that picks a value does not pin the paper");
    }

    [Test]
    public void HoverLifts_NeverWhileADeskObjectIsHeld()
    {
        Assert.IsTrue(DeskViewRules.HoverLifts(true, false, true), "inspect mode, nothing held, above the band: the paper lifts to read");
        Assert.IsFalse(DeskViewRules.HoverLifts(true, true, true), "V1: a held stamp aims at the paper at rest, so no lift under it");
        Assert.IsFalse(DeskViewRules.HoverLifts(false, false, true), "no inspect mode, no lift");
        Assert.IsFalse(DeskViewRules.HoverLifts(true, false, false), "the bottom band keeps the lift clear");
    }
}

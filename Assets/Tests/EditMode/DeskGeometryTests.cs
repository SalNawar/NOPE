using NUnit.Framework;

/// <summary>
/// The desk's geometry: the rectangle papers stay in (a 4 x 2 rectangle
/// centred on (1, -1): x -1..3, y -2..0) and its union with a scanner's
/// drop area, the window clamp and the paper stack.
/// </summary>
public class DeskGeometryTests
{
    private static readonly DeskRect Desk = new DeskRect(1f, -1f, 4f, 2f);

    // -----------------------------
    // DeskRect
    // -----------------------------

    [Test]
    public void Contains_IncludesTheEdges_AndNothingOutside()
    {
        Assert.IsTrue(Desk.Contains(1f, -1f), "centre");
        Assert.IsTrue(Desk.Contains(-1f, -2f), "bottom-left corner");
        Assert.IsTrue(Desk.Contains(3f, 0f), "top-right corner");
        Assert.IsFalse(Desk.Contains(-1.01f, -1f), "left");
        Assert.IsFalse(Desk.Contains(3.01f, -1f), "right");
        Assert.IsFalse(Desk.Contains(1f, -2.01f), "below");
        Assert.IsFalse(Desk.Contains(1f, 0.01f), "above");
    }

    [Test]
    public void Clamp_MovesEachSideIn_AndLeavesAPointInside()
    {
        Assert.AreEqual((-1f, -1f), Desk.Clamp(-5f, -1f), "left");
        Assert.AreEqual((3f, -1f), Desk.Clamp(9f, -1f), "right");
        Assert.AreEqual((1f, -2f), Desk.Clamp(1f, -7f), "below");
        Assert.AreEqual((1f, 0f), Desk.Clamp(1f, 4f), "above");
        Assert.AreEqual((3f, 0f), Desk.Clamp(8f, 8f), "a corner");
        Assert.AreEqual((0.5f, -1.5f), Desk.Clamp(0.5f, -1.5f), "inside");
    }

    [Test]
    public void PointAt_MapsZeroToOne_FromTheBottomLeft_ClampingUV()
    {
        Assert.AreEqual((-1f, -2f), Desk.PointAt(0f, 0f));
        Assert.AreEqual((3f, 0f), Desk.PointAt(1f, 1f));
        Assert.AreEqual((1f, -1f), Desk.PointAt(0.5f, 0.5f));
        Assert.AreEqual((0f, -1.5f), Desk.PointAt(0.25f, 0.25f));
        Assert.AreEqual((-1f, 0f), Desk.PointAt(-3f, 7f), "u and v are clamped to 0..1");
    }

    [Test]
    public void Union_HoldsBothRectangles_AndNothingMore()
    {
        var mat = new DeskRect(0f, -0.52f, 1.6f, 1f);
        var scanner = new DeskRect(1.1f, -0.3f, 0.4f, 0.3f);
        DeskRect both = DeskRect.Union(mat, scanner);

        Assert.AreEqual(-0.8f, both.CentreX - both.Width / 2f, 1e-5f);
        Assert.AreEqual(1.3f, both.CentreX + both.Width / 2f, 1e-5f);
        Assert.AreEqual(-1.02f, both.CentreY - both.Height / 2f, 1e-5f);
        Assert.AreEqual(-0.02f, both.CentreY + both.Height / 2f, 1e-5f);
        Assert.IsTrue(both.Contains(1.25f, -0.2f));
        Assert.IsFalse(both.Contains(1.35f, -0.2f));
    }

    [Test]
    public void Union_WithAContainedRectangle_IsTheOuterOne()
    {
        var outer = new DeskRect(1f, 2f, 4f, 2f);
        DeskRect both = DeskRect.Union(outer, new DeskRect(1.5f, 2f, 1f, 1f));
        Assert.AreEqual(new[] { 1f, 2f, 4f, 2f }, new[] { both.CentreX, both.CentreY, both.Width, both.Height });
    }

    [Test]
    public void NegativeSizes_CountAsZero()
    {
        var point = new DeskRect(2f, 3f, -4f, -1f);
        Assert.IsTrue(point.Contains(2f, 3f));
        Assert.IsFalse(point.Contains(2.5f, 3f));
        Assert.AreEqual((2f, 3f), point.Clamp(-10f, 10f));
        Assert.AreEqual((2f, 3f), point.PointAt(1f, 0f));
    }

    // -----------------------------
    // RectClamp
    // -----------------------------

    [Test]
    public void Shift_IsZeroInside_AndMovesASpanBackOnEachSide()
    {
        Assert.AreEqual(0f, RectClamp.Shift(-2f, 2f, -10f, 10f, false), "inside");
        Assert.AreEqual(0f, RectClamp.Shift(-10f, 10f, -10f, 10f, true), "exactly fitting");
        Assert.AreEqual(3f, RectClamp.Shift(-13f, -9f, -10f, 10f, false), "past the low side");
        Assert.AreEqual(-4f, RectClamp.Shift(8f, 14f, -10f, 10f, false), "past the high side");
        Assert.AreEqual(5f, RectClamp.Shift(-15f, 0f, -10f, 10f, true), "below, keepMax only matters when oversized");
        Assert.AreEqual(-2f, RectClamp.Shift(0f, 12f, -10f, 10f, true), "above");
    }

    [Test]
    public void Shift_AnOversizedSpan_AlignsItsMaxWithKeepMax_ElseItsMin()
    {
        Assert.AreEqual(5f, RectClamp.Shift(-20f, 5f, -10f, 10f, true), "keepMax: max to hi (a window's title bar stays visible)");
        Assert.AreEqual(10f, RectClamp.Shift(-20f, 5f, -10f, 10f, false), "otherwise: min to lo");
        Assert.AreEqual(-30f, RectClamp.Shift(10f, 40f, -10f, 10f, true));
        Assert.AreEqual(-20f, RectClamp.Shift(10f, 40f, -10f, 10f, false));
    }

    /// <summary>The PC's window layer: 1440 x 1020 units above the taskbar, centred on the origin.</summary>
    private static readonly DeskRect Layer = new DeskRect(0f, 0f, 1440f, 1020f);

    [Test]
    public void Hold_PastAnEdge_StopsAtTheEdge_InsideStaysPut()
    {
        // pc-settings-clip: Settings (1040 wide, rest 40 units from the glass's
        // right edge) carried 95 units right of its rest by its spring.
        Assert.AreEqual(-55f, RectClamp.Hold(-425f, 615f, -520f, 520f, -560f, 560f), "past the high side");
        Assert.AreEqual(30f, RectClamp.Hold(-590f, 450f, -520f, 520f, -560f, 560f), "past the low side (grown out of a taskbar button near it)");
        Assert.AreEqual(0f, RectClamp.Hold(-500f, 540f, -520f, 520f, -560f, 560f), "past its rest but inside");
        Assert.AreEqual(0f, RectClamp.Hold(-200f, 100f, -520f, 520f, -560f, 560f), "small, on the way in");
    }

    [Test]
    public void Hold_ARestAlreadyPastTheEdge_HoldsAtTheRest_AndTheMaxSideWins()
    {
        Assert.AreEqual(-10f, RectClamp.Hold(-500f, 590f, -520f, 580f, -560f, 560f), "the rest pokes out: no further than the rest");
        Assert.AreEqual(-12f, RectClamp.Hold(-572f, 572f, -560f, 560f, -560f, 560f), "grown on a full span: the high side (the close button, the title bar) stays on");
    }

    [Test]
    public void Hold_BothAxes_ShiftsEachOnItsOwn()
    {
        var glass = new DeskRect(0f, 0f, 1120f, 760f);
        var rest = new DeskRect(0f, 30f, 1040f, 697f);
        Assert.AreEqual((-55f, -28.5f), RectClamp.Hold(new DeskRect(95f, 60f, 1040f, 697f), rest, glass));
        Assert.AreEqual((0f, 0f), RectClamp.Hold(rest, rest, glass), "at rest");
    }

    [Test]
    public void Window_InsideTheLayer_StaysPut()
    {
        Assert.AreEqual((0f, 0f), RectClamp.Window(new DeskRect(0f, 0f, 1120f, 820f), Layer), "centred");
        Assert.AreEqual((0f, 0f), RectClamp.Window(Layer, Layer), "maximised");
    }

    [Test]
    public void Window_MaximisedButPushedUpAndRight_ComesBackOntoTheLayer()
    {
        // The playtest's Investigation window (2026-10-07): maximised, pushed
        // up and right by its open motion's offset, its title bar off screen.
        Assert.AreEqual((-312f, -540f), RectClamp.Window(new DeskRect(312f, 540f, 1440f, 1020f), Layer));
    }

    [Test]
    public void Window_PastAnyEdge_ComesBackJustInside_AndAnOversizedOneKeepsItsTitleBar()
    {
        var layer = new DeskRect(0f, 0f, 800f, 600f);
        Assert.AreEqual((-40f, 0f), RectClamp.Window(new DeskRect(240f, 0f, 400f, 300f), layer), "past the right edge");
        Assert.AreEqual((0f, -100f), RectClamp.Window(new DeskRect(0f, 250f, 400f, 300f), layer), "title bar past the top");
        Assert.AreEqual((0f, 50f), RectClamp.Window(new DeskRect(0f, -200f, 400f, 300f), layer), "past the taskbar");
        Assert.AreEqual((0f, -400f), RectClamp.Window(new DeskRect(0f, 200f, 400f, 1000f), layer), "taller: its top, the title bar, on the layer's top");
        Assert.AreEqual((100f, 0f), RectClamp.Window(new DeskRect(0f, 0f, 1000f, 300f), layer), "wider: its left edge on the layer's");
    }

    // -----------------------------
    // PaperStack
    // -----------------------------

    [Test]
    public void AddPutsOnTop_ReAddMoves_BringToFrontMoves_ClearEmpties()
    {
        var stack = new PaperStack();
        stack.Add(4);
        stack.Add(1);
        stack.Add(7);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, new[] { stack.IndexOf(4), stack.IndexOf(1), stack.IndexOf(7) });

        stack.Add(4);
        CollectionAssert.AreEqual(new[] { 2, 0, 1 }, new[] { stack.IndexOf(4), stack.IndexOf(1), stack.IndexOf(7) }, "re-adding moves it to the top");

        stack.BringToFront(1);
        CollectionAssert.AreEqual(new[] { 1, 2, 0 }, new[] { stack.IndexOf(4), stack.IndexOf(1), stack.IndexOf(7) });

        stack.BringToFront(9);
        Assert.AreEqual(-1, stack.IndexOf(9), "bringing an absent paper forward adds nothing");

        stack.Clear();
        Assert.AreEqual(-1, stack.IndexOf(4));
        Assert.AreEqual(-1, stack.IndexOf(1));
    }

    // -----------------------------
    // WindowPlace (G3: windows open clear of each other and of the icons)
    // -----------------------------

    [Test]
    public void Covers_IsTrueWhenTheShownWindowHidesAQuarterOfTheSmallerOne()
    {
        var shown = new DeskRect(0f, 0f, 1000f, 800f);
        Assert.IsTrue(WindowPlace.Covers(shown, new DeskRect(0f, 0f, 1000f, 800f), 0.25f), "the same place");
        Assert.IsTrue(WindowPlace.Covers(shown, new DeskRect(40f, -40f, 1340f, 900f), 0.25f), "a larger window peeking out round it");
        Assert.IsFalse(WindowPlace.Covers(shown, new DeskRect(1100f, 0f, 400f, 400f), 0.25f), "side by side");
        Assert.IsFalse(WindowPlace.Covers(shown, new DeskRect(580f, 0f, 200f, 800f), 0.25f), "a thin edge: 20 of 200 wide");
    }

    [Test]
    public void FirstShift_CentresAWindowRightOfTheIconBand_OrGoesFlushRight()
    {
        // The desktop: 1440 wide, the icon band 428 wide.
        Assert.AreEqual(214f, WindowPlace.FirstShift(880f, 1440f, 428f), 1e-3f, "Portals (880) fits: centred in the free 1012, left edge 494");
        Assert.AreEqual(190f, WindowPlace.FirstShift(1060f, 1440f, 428f), 1e-3f, "Mail (1060) does not fit: flush right, left edge 380");
        Assert.AreEqual(0f, WindowPlace.FirstShift(1440f, 1440f, 428f), 1e-3f, "a window as wide as the layer stays");
        Assert.AreEqual(0f, WindowPlace.FirstShift(1600f, 1440f, 428f), 1e-3f, "a wider window never shifts left");
    }
}

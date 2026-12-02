using NUnit.Framework;

/// <summary>
/// The papers' real sizes and the read-close lift (doc-read-close, Saleh
/// 2026-11-11: "A: lift to read"): the table at rest, the lift's fill of the
/// room (read-lift-size), the clamp inside the frame, and a pick that outlives a
/// settle. The arts' aspects are the templates' (FormLook.aspect); the type
/// shares are measured in the doc-legibility report (cap pixels over the
/// paper's pixel height at 1920x1080).
/// </summary>
public class ReadCloseTests
{
    /// <summary>No cap: the page frame alone (lift-fit 2 caps it in the game).</summary>
    private static readonly LiftCap NoCap = new LiftCap(1f, 1f);

    /// <summary>One paper kind for the lift: its frame, its art's aspect, and its smallest value's and label's cap height as shares of its height on the screen (0: not measured).</summary>
    private static readonly (string name, FormFrame frame, float aspect, float value, float label)[] Kinds =
    {
        ("TC-101 passport (measured lifted in the built player, 2026-11-11: 8.9 and 7.6 px on 1376 px)", FormFrame.Booklet, 0.65435f, 8.9f / 1376f, 7.6f / 1376f),
        ("TC-240 card", FormFrame.Card, 1.75055f, 6.0f / 317.0f, 2.8f / 317.0f),
        ("TC-230 ticket", FormFrame.Ticket, 1.2938f, 7.8f / 428.9f, 4.5f / 428.9f),
        ("TC-610 permit", FormFrame.Folded, 1.08368f, 5.7f / 400.4f, 0f),
        ("TC-520 contract", FormFrame.BottomBand, 0.7728f, 7.3f / 449.0f, 3.0f / 449.0f),
    };

    /// <summary>The reading view's pixels per metre at the paper (doc-legibility REPORT 3.2): 756 at 1920x1080, 509 at 1280x1024; and the brief's bars for the smallest value (read-lift-size: 16 px at 1920x1080, 13 px at 1280x1024).</summary>
    private static readonly (int w, int h, float ppm, float valueBar)[] Screens = { (1920, 1080, 756f, 16f), (1280, 1024, 509f, 13f) };

    [Test]
    public void TheSizeTable_KeepsTheRealWidthRatios_AndTheFolderIsTheLargest()
    {
        var table = new PaperRealSizes();
        float passport = table.RestWidth(FormFrame.Booklet, 0.65435f);
        Assert.AreEqual(0.125f * table.realScale, passport, 1e-5f, "the passport's art opens top to bottom: its width is 125 mm");
        (FormFrame frame, float aspect, float realWidth)[] papers =
        {
            (FormFrame.Card, 1.75055f, 86f),
            (FormFrame.Ticket, 1.2938f, 190f),
            (FormFrame.Folded, 1.08368f, 210f),
            (FormFrame.BottomBand, 0.7728f, 148f),
            (FormFrame.SideBand, 0.74991f, 148f),
        };
        // the folder grows with the papers (D66: the builder's RulebookGrowth 1.8, realScale 0.92 x 1.8): about 240 x 320 mm at realScale
        float folderW = 0.240f * table.realScale, folderH = 0.320f * table.realScale;
        foreach ((FormFrame frame, float aspect, float realWidth) in papers)
        {
            float width = table.RestWidth(frame, aspect);
            Assert.AreEqual(realWidth / 125f, width / passport, realWidth / 125f * 0.01f, $"{frame}: its width over the passport's");
            Assert.Less(width, folderW, $"{frame}: narrower than the folder");
            Assert.Less(width / aspect, folderH, $"{frame}: shorter than the folder");
        }
        Assert.Less(passport, folderW);
        Assert.Less(passport / 0.65435f, folderH);
    }

    /// <summary>read-lift-size: every kind other than the open passport (ReadClose.PageFrame) fills the room inside the margins (lift-fit: 6 % of the height at the top, 2.5 % of the width at each side) and above the band, held to its cap of the screen (lift-fit 2: 72 %, raised for the card and the ticket only as far as their bars need), on the axis that limits first, never past it; the card's and the ticket's smallest values then reach the brief's bars.</summary>
    [Test]
    public void TheLift_FillsTheRoomForEveryKind_AtBothScreens()
    {
        var table = new PaperRealSizes();
        foreach ((int w, int h, float ppm, float valueBar) in Screens)
            foreach ((string name, FormFrame frame, float aspect, float value, float label) in Kinds)
            {
                float margin = table.marginShare * h, side = table.sideShare * w;
                if (frame == FormFrame.Booklet)
                    continue;
                float heightPx = table.RestWidth(frame, aspect) / aspect * ppm, widthPx = heightPx * aspect;
                float bottom = table.bottomMargin * h, roomW = w - 2f * side, roomH = h - margin - bottom;
                LiftCap cap = table.CapOf(frame);
                float magnify = ReadClose.Cap(ReadClose.Fill(widthPx, heightPx, roomW, h - margin, bottom), widthPx, heightPx, w, h, cap);
                Assert.LessOrEqual(widthPx * magnify, roomW + 1e-2f, $"{name} at {w}x{h}: inside the side margins");
                Assert.LessOrEqual(heightPx * magnify, roomH + 1e-2f, $"{name} at {w}x{h}: under the top margin, above the band");
                // lift-fit 2 (the owner: "too zoomed in"): at most its cap of the screen, so the desk stays in view
                Assert.LessOrEqual(heightPx * magnify, cap.height * h + 1e-2f, $"{name} at {w}x{h}: under its height cap");
                Assert.LessOrEqual(widthPx * magnify, cap.width * w + 1e-2f, $"{name} at {w}x{h}: under its width cap");
                float capW = System.Math.Min(roomW, cap.width * w), capH = System.Math.Min(roomH, cap.height * h);
                Assert.IsTrue(widthPx * magnify >= capW - 1e-2f || heightPx * magnify >= capH - 1e-2f, $"{name} at {w}x{h}: fills the capped room on one axis");
                if (frame == FormFrame.Card || frame == FormFrame.Ticket)
                    Assert.GreaterOrEqual(value * heightPx * magnify, valueBar - 1e-3f, $"{name} at {w}x{h}: its smallest value");
            }
    }

    [Test]
    public void Fill_NeverShrinks_AndStopsAtTheAxisThatLimitsFirst()
    {
        Assert.AreEqual(1f, ReadClose.Fill(2000f, 100f, 1920f, 1080f, 97f), "a paper wider than the screen does not shrink");
        Assert.AreEqual(1f, ReadClose.Fill(0f, 0f, 1920f, 1080f, 97f), "no size");
        Assert.AreEqual((1080f - 97f) / 100f, ReadClose.Fill(100f, 100f, 1920f, 1080f, 97f), 1e-4f, "a square paper is held by the height");
        Assert.AreEqual(1920f / 400f, ReadClose.Fill(400f, 100f, 1920f, 1080f, 97f), 1e-4f, "a wide paper is held by the width");
        Assert.AreEqual(1.4f * 920f / 1000f, ReadClose.Fill(100f, 1000f, 1920f, 1000f, 80f, 0.4f), 1e-3f, "a tall paper may pass the room by the crop share");
    }

    [Test]
    public void Fill_OfTheWholePassport_FitsTheScreenUnderAMarginAboveTheBand()
    {
        // D74: the screen height less the margin, the band kept clear, no crop: a 158 x 241 px sheet fills the room, and its top edge stays on the screen
        const float Margin = 16f, Band = 97f;
        float m = ReadClose.Fill(158f, 241.4f, 1920f, 1080f - Margin, Band, 0f);
        Assert.AreEqual((1080f - Margin - Band) / 241.4f, m, 1e-3f);
        (float x, float y) = ReadClose.Clamp(960f, 1000f, 158f * m / 2f, 241.4f * m / 2f, 1920f, 1080f, Band);
        Assert.LessOrEqual(y + 241.4f * m / 2f, 1080f + 1e-3f, "the top edge is on the screen");
        Assert.GreaterOrEqual(y - 241.4f * m / 2f, Band - 1e-3f, "the bottom edge is above the band");
    }

    [Test]
    public void TheClamp_KeepsTheLiftedPaperInsideTheFrame_AboveTheBottomBand()
    {
        const float W = 1920f, H = 1080f, Bottom = 97f;
        foreach ((float halfW, float halfH) in new[] { (100f, 80f), (500f, 400f), (900f, 491f) })
            for (float px = -200f; px <= W + 200f; px += 97f)
                for (float py = -200f; py <= H + 200f; py += 83f)
                {
                    (float x, float y) = ReadClose.Clamp(px, py, halfW, halfH, W, H, Bottom);
                    Assert.GreaterOrEqual(x - halfW, -1e-3f);
                    Assert.LessOrEqual(x + halfW, W + 1e-3f);
                    Assert.GreaterOrEqual(y - halfH, Bottom - 1e-3f, "clear of the compare readout");
                    Assert.LessOrEqual(y + halfH, H + 1e-3f);
                }
        Assert.AreEqual((400f, 500f), ReadClose.Clamp(400f, 500f, 100f, 80f, W, H, Bottom), "inside: unmoved");
        Assert.AreEqual((W / 2f, Bottom + 600f), ReadClose.Clamp(10f, 10f, 1000f, 600f, W, H, Bottom), "too tall: on the bottom band, top cropped");
    }

    [Test]
    public void APick_SurvivesASettle_AndPairsWithAValueOnTheNextLiftedPaper()
    {
        var turn = new ReadTurn();
        var pair = new ComparePair();
        Assert.IsTrue(turn.Want(0, true), "paper 0 lifts");
        Assert.AreEqual(CompareStep.Pending, pair.Select(new ComparePick(PickKeys.Field(0, 2), "a", "x", default)));
        Assert.IsFalse(turn.Want(0, false), "paper 0 settles");
        Assert.IsTrue(turn.Want(1, true), "paper 1 lifts");
        Assert.IsTrue(pair.HasA, "the pick stays picked");
        Assert.AreEqual(PickKeys.Field(0, 2), pair.A.Key);
        Assert.AreEqual(CompareStep.Paired, pair.Select(new ComparePick(PickKeys.Field(1, 3), "b", "y", default)), "a pair across two papers");
        Assert.AreEqual(PickKeys.Field(0, 2), pair.A.Key);
    }

    [Test]
    public void OnePaperIsLiftedAtATime()
    {
        var turn = new ReadTurn();
        Assert.AreEqual(-1, turn.Lifted);
        turn.Want(4, true);
        turn.Want(7, true);
        Assert.AreEqual(7, turn.Lifted, "the next paper takes the lift");
        Assert.IsFalse(turn.Want(4, false), "the one before lets go of nothing");
        Assert.AreEqual(7, turn.Lifted);
        turn.Want(7, false);
        Assert.AreEqual(-1, turn.Lifted);
    }

    [Test]
    public void APickedPaperSettlesAndLiftsAgainOnlyAfterThePointerLeaves()
    {
        var turn = new ReadTurn();
        Assert.IsTrue(turn.Want(3, true));
        turn.Settle(3);
        Assert.AreEqual(-1, turn.Lifted, "the pick puts the paper down");
        Assert.IsFalse(turn.Want(3, true), "the pointer still on it: no new lift");
        Assert.IsTrue(turn.Want(5, true), "another paper may lift");
        turn.Leave(3);
        Assert.IsTrue(turn.Want(3, true), "left and back: it lifts again");
    }

    [Test]
    public void APickOnAPaperAtRest_DoesNotStopItsLift()
    {
        var turn = new ReadTurn();
        turn.Settle(3);
        Assert.IsTrue(turn.Want(3, true), "it was not lifted when picked: it lifts as usual");
    }

    /// <summary>The lift stays nearer than the desk front's top edge (sweep 1 of alpha_1127, lines 34 and 42: at 5:4 the front covered a lifted paper's foot): a sheet deeper than the edge is pulled in to its share, one already nearer or an edge not ahead of the eye is left alone.</summary>
    [Test]
    public void KeepFront_PullsADeepSheetInToTheEdge()
    {
        Assert.AreEqual(0.57f, ReadClose.KeepFront(0.8f, 1.5f, 2.5f, 0.95f), 1e-4f);
        Assert.AreEqual(0.4f, ReadClose.KeepFront(0.4f, 1.5f, 2.5f, 0.95f), 1e-6f);
        Assert.AreEqual(0.8f, ReadClose.KeepFront(0.8f, -1f, 2.5f, 0.95f), 1e-6f);
    }

    [Test]
    public void PageFrame_GrowsThePageUnderTheClickToFillTheHeight()
    {
        // an open passport 267 x 404 px at rest (its two pages one above the other) on a 1920 x 1080 screen, the bottom band 97 px, the margin 16 px
        (float magnify, float x, float y) = ReadClose.PageFrame(267f, 404f, false, 1920f, 1080f, 97f, 16f, 16f, NoCap);
        float room = 1080f - 97f - 16f;
        Assert.AreEqual(room / 202f, magnify, 1e-3f, "the page (half the booklet's height) fills the room");
        Assert.AreEqual(960f, x, 1e-3f);
        // the lower (data) page is centred in the room: the booklet's centre lies a quarter of its grown height above it
        Assert.AreEqual(97f + room / 2f + 404f * magnify / 4f, y, 1e-2f);
        (_, _, float upperY) = ReadClose.PageFrame(267f, 404f, true, 1920f, 1080f, 97f, 16f, 16f, NoCap);
        Assert.AreEqual(97f + room / 2f - 404f * magnify / 4f, upperY, 1e-2f, "the upper (visa) page sits in the room instead");
        Assert.Greater(202f * magnify, 0.85f * 1080f, "the page fills the screen's height");
    }

    [Test]
    public void PageFrame_StopsAtTheScreensWidth_AndNeverShrinks()
    {
        (float magnify, _, _) = ReadClose.PageFrame(900f, 300f, false, 1280f, 1024f, 92f, 16f, 16f, NoCap);
        Assert.AreEqual((1280f - 32f) / 900f, magnify, 1e-3f, "a wide booklet is held by the width");
        (magnify, _, _) = ReadClose.PageFrame(3000f, 2000f, false, 1280f, 1024f, 92f, 16f, 16f, NoCap);
        Assert.AreEqual(1f, magnify, 1e-3f, "a booklet already larger than the screen is not shrunk");
        (magnify, _, _) = ReadClose.PageFrame(0f, 0f, false, 1280f, 1024f, 92f, 16f, 16f, NoCap);
        Assert.AreEqual(1f, magnify, 1e-3f);
    }
    [Test]
    public void PageFrame_PageLiesWholeInsideTheScreenWithAMargin_AtEverySize()
    {
        foreach (bool upper in new[] { false, true })
        foreach ((float w, float h, float band) in new[] { (1920f, 1080f, 97f), (2560f, 1440f, 130f), (1280f, 1024f, 92f) })
        {
            // lift-fit (the owner, 2026-12-03: "too zoomed in"): the table's margin, 6 % of the screen's height
            float m = new PaperRealSizes().marginShare * h, side = new PaperRealSizes().sideShare * w;
            Assert.GreaterOrEqual(m, 0.06f * h - 1e-3f, "a clear margin of 6 % of the screen's height");
            Assert.GreaterOrEqual(side, 0.025f * w - 1e-3f, "a clear margin at each side");
            LiftCap cap = new PaperRealSizes().passportCap;
            (float magnify, float x, float y) = ReadClose.PageFrame(267f, 404f, upper, w, h, band, m, side, cap);
            float pageW = 267f * magnify, pageH = 404f * magnify / 2f, pageY = upper ? y + 404f * magnify / 4f : y - 404f * magnify / 4f;
            Assert.GreaterOrEqual(x - pageW / 2f, side - 1e-2f, $"{w}x{h}: left margin");
            Assert.LessOrEqual(x + pageW / 2f, w - side + 1e-2f, $"{w}x{h}: right margin");
            Assert.LessOrEqual(pageY + pageH / 2f, h - m + 1e-2f, $"{w}x{h}: top margin");
            Assert.GreaterOrEqual(pageY - pageH / 2f, band - 1e-2f, $"{w}x{h}: clear of the bottom band");
            // lift-fit 2 (the owner: "too zoomed in"): the page fills at most its cap, centred in the room
            Assert.LessOrEqual(pageH, cap.height * h + 1e-2f, $"{w}x{h}: under the height cap");
            Assert.LessOrEqual(pageW, cap.width * w + 1e-2f, $"{w}x{h}: under the width cap");
            Assert.AreEqual(band + (h - band - m) / 2f, pageY, 1e-2f, $"{w}x{h}: centred in the room");
        }
    }

    [Test]
    public void PageCut_GrowsWithTheLift_CompleteBeforeItsEnd()
    {
        Assert.AreEqual(0f, ReadClose.PageCut(0f, true, true, false), 1e-6f, "at rest: both halves");
        Assert.AreEqual(1f, ReadClose.PageCut(1f, true, true, false), 1e-6f, "settled: the framed page alone");
        Assert.AreEqual(1f, ReadClose.PageCut(ReadClose.CutLead, true, true, false), 1e-6f, "complete at the lead, before the lift ends");
        Assert.AreEqual(0f, ReadClose.PageCut(1f, false, true, false), 1e-6f, "no booklet");
        Assert.AreEqual(0f, ReadClose.PageCut(1f, true, false, false), 1e-6f, "the whole booklet lift keeps both halves");
        Assert.AreEqual(0f, ReadClose.PageCut(1f, true, true, true), 1e-6f, "a shut booklet shows its cover");
        // lift-fit: no one-frame jump: at 30 frames a second over the 0.18 s lift (a clock step of 0.185) the cut grows by at most 0.45 a frame
        float before = 0f;
        for (float t = 0.185f; t < 1.2f; t += 0.185f)
        {
            float now = ReadClose.PageCut(System.Math.Min(1f, t), true, true, false);
            Assert.GreaterOrEqual(now, before, "the cut only grows on the way up");
            Assert.LessOrEqual(now - before, 0.45f, $"a step of {now - before:0.00} at clock {t:0.00}");
            before = now;
        }
    }

    [Test]
    public void KeepPastNear_NeverPutsTheLiftInsideTheNearPlane()
    {
        // the desk view: the bars' limit asked for a ratio of 0.02 on a sheet 3 m deep, 6 cm from the eye, inside a 0.3 m near plane
        Assert.AreEqual(0.15f, ReadClose.KeepPastNear(0.02f, 0.3f, 3f, 1.5f), 1e-5f, "pushed out to 1.5 near planes");
        Assert.AreEqual(0.6f, ReadClose.KeepPastNear(0.6f, 0.3f, 3f, 1.5f), 1e-6f, "a ratio already past it stays");
        Assert.AreEqual(1f, ReadClose.KeepPastNear(0.5f, 0.3f, 0.2f, 1.5f), 1e-6f, "never past the sheet's own rest");
        Assert.AreEqual(0.02f, ReadClose.KeepPastNear(0.02f, 0.3f, 0f, 1.5f), 1e-6f, "no rest depth: unchanged");
    }

    [Test]
    public void LiftScale_GrowsTheScreenSizeEvenly()
    {
        float rest = 1f, ratio = 0.15f, magnify = 9f;
        Assert.AreEqual(rest, ReadClose.LiftScale(rest, ratio, magnify, 0f), 1e-6f, "at rest: its rest scale");
        Assert.AreEqual(ratio * magnify, ReadClose.LiftScale(rest, ratio, magnify, 1f), 1e-5f, "lifted: ratio times magnify");
        for (int i = 1; i < 10; i++)
        {
            float e = i / 10f;
            float onScreen = ReadClose.LiftScale(rest, ratio, magnify, e) / (rest + (ratio - rest) * e); // scale over depth share
            Assert.AreEqual(1f + (magnify - 1f) * e, onScreen, 1e-4f, $"the screen size at {e} lies on the straight line");
        }
    }
}

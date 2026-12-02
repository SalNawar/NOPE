using NUnit.Framework;

/// <summary>
/// The view peek (Saleh 2026-12-03: "I should be able to move the mouse to peak to a view"): the edge map, the dwell,
/// the hysteresis, the blockers, the click's meaning by mode and the ease with no overshoot.
/// </summary>
public class ViewPeekRulesTests
{
    private static readonly ControlState Office = new ControlState(travellerAtDesk: true);
    private static readonly ControlState Desk = new ControlState(travellerAtDesk: true, deskView: true);
    private static readonly PeekState Rest = new PeekState(PeekTo.None, 0f);

    private static PeekState Rested(PeekState s, ControlState c, float y, float seconds, bool deskLive = true)
    {
        for (float t = 0f; t < seconds; t += 1f / 30f)
            s = ViewPeekRules.Step(s, c, false, deskLive, false, y, 1f / 30f);
        return s;
    }

    [Test]
    public void EdgeMap_DeskTopLeadsToOffice_OfficeBottomLeadsToDesk_NoOtherEdge()
    {
        Assert.AreEqual(PeekTo.Office, ViewPeekRules.EdgeAt(true, 0.999f, ViewPeekRules.EnterBand));
        Assert.AreEqual(PeekTo.None, ViewPeekRules.EdgeAt(true, 0.001f, ViewPeekRules.EnterBand), "the desk view's bottom edge leads nowhere");
        Assert.AreEqual(PeekTo.Desk, ViewPeekRules.EdgeAt(false, 0.001f, ViewPeekRules.EnterBand));
        Assert.AreEqual(PeekTo.None, ViewPeekRules.EdgeAt(false, 0.999f, ViewPeekRules.EnterBand), "the office view's top edge leads nowhere");
        Assert.AreEqual(PeekTo.None, ViewPeekRules.EdgeAt(true, 0.97f, ViewPeekRules.EnterBand), "32 px from the top at 1080 is not the edge");
    }

    [Test]
    public void APeek_StartsOnlyAfterTheDwell()
    {
        PeekState s = Rested(Rest, Desk, 1f, ViewPeekRules.DwellSeconds - 0.05f);
        Assert.AreEqual(PeekTo.None, s.Target, "not before the dwell");
        s = Rested(s, Desk, 1f, 0.06f);
        Assert.AreEqual(PeekTo.Office, s.Target);
        Assert.AreEqual(PeekTo.Desk, Rested(Rest, Office, 0f, 0.2f).Target);
    }

    [Test]
    public void APassThroughTheBand_StartsNoPeek()
    {
        PeekState s = Rested(Rest, Desk, 1f, 0.1f);
        s = Rested(s, Desk, 0.8f, 0.05f);
        s = Rested(s, Desk, 1f, 0.1f);
        Assert.AreEqual(PeekTo.None, s.Target, "the dwell starts again each time the pointer comes back to the edge");
    }

    [Test]
    public void APeek_HoldsUntilTheHoldLine_ThenEnds_NoFlickerAtTheBorder()
    {
        PeekState s = Rested(Rest, Desk, 1f, 0.2f);
        Assert.AreEqual(PeekTo.Office, s.Target);
        foreach (float y in new[] { 0.9f, 0.7f, 0.5f, 0.46f })
        {
            s = ViewPeekRules.Step(s, Desk, false, true, false, y, 1f / 30f);
            Assert.AreEqual(PeekTo.Office, s.Target, $"the pointer at {y} goes onto what the peek shows: the peek holds");
        }
        s = ViewPeekRules.Step(s, Desk, false, true, false, 0.4f, 1f / 30f);
        Assert.AreEqual(PeekTo.None, s.Target, "back toward the home view: it ends");
        s = Rested(s, Desk, 0.46f, 1f);
        Assert.AreEqual(PeekTo.None, s.Target, "inside the hold line but off the edge: no new peek (hysteresis)");
    }

    [Test]
    public void NoPeekStarts_WhileHeldOrLifted_AndAPeekHoldsAsItIs()
    {
        var dragging = new ControlState(travellerAtDesk: true, deskView: true, dragging: true);
        var lifted = new ControlState(travellerAtDesk: true, deskView: true, readLifted: true);
        Assert.AreEqual(PeekTo.None, Rested(Rest, dragging, 1f, 1f).Target, "a drag to the counter strip flips no view");
        Assert.AreEqual(PeekTo.None, Rested(Rest, lifted, 1f, 1f).Target);
        PeekState on = new PeekState(PeekTo.Office, 0f);
        Assert.AreEqual(PeekTo.Office, ViewPeekRules.Step(on, dragging, false, true, false, 0.1f, 0.1f).Target, "no camera move under a held thing");
    }

    [Test]
    public void APeek_Ends_UnderAnyFullScreenView_OrOverlay()
    {
        PeekState on = new PeekState(PeekTo.Office, 0f);
        ControlState[] closed =
        {
            new ControlState(newsletter: true, deskView: true), new ControlState(pcOpen: true, deskView: true),
            new ControlState(wheelOpen: true, deskView: true), new ControlState(cityView: true, deskView: true),
            new ControlState(switchboard: true, deskView: true),
        };
        foreach (ControlState c in closed)
            Assert.AreEqual(PeekTo.None, ViewPeekRules.Step(on, c, false, true, false, 1f, 0.1f).Target);
        Assert.AreEqual(PeekTo.None, ViewPeekRules.Step(on, Desk, true, true, false, 1f, 0.1f).Target, "an overlay that holds the input");
    }

    [Test]
    public void NoPeek_WhileTheCameraMoves_OrDownToADeskViewThatCannotOpen()
    {
        PeekState s = Rest;
        for (int i = 0; i < 30; i++)
            s = ViewPeekRules.Step(s, Desk, false, true, true, 1f, 1f / 30f);
        Assert.AreEqual(PeekTo.None, s.Target);
        Assert.AreEqual(PeekTo.None, Rested(Rest, Office, 0f, 1f, deskLive: false).Target);
    }

    [Test]
    public void AViewChange_EndsThePeek()
    {
        PeekState on = new PeekState(PeekTo.Office, 0f);
        Assert.AreEqual(PeekTo.None, ViewPeekRules.Step(on, Office, false, true, false, 1f, 0.01f).Target, "the desk view left (TAB): the peek up ends");
    }

    [Test]
    public void AClick_CommitsInNormalMode_PicksInInspectMode()
    {
        Assert.IsTrue(ViewPeekRules.Commits(PeekTo.Office, Desk));
        Assert.IsFalse(ViewPeekRules.Commits(PeekTo.Office, new ControlState(travellerAtDesk: true, deskView: true, inspecting: true)));
        Assert.IsFalse(ViewPeekRules.Commits(PeekTo.None, Desk));
    }

    [Test]
    public void Ease_StartsAndEndsAtRest_NeverOvershoots()
    {
        float depth = ViewPeekRules.Depth(PeekTo.Office), last = 0f;
        Assert.AreEqual(0f, ViewPeekRules.Depth(PeekTo.None));
        Assert.Greater(depth, ViewPeekRules.Depth(PeekTo.Desk), "up leans further: the face shows only near the office pose");
        for (float t = 0f; t <= ViewPeekRules.EaseSeconds + 0.1f; t += 1f / 120f)
        {
            float w = ViewPeekRules.Ease(0f, depth, t, ViewPeekRules.EaseSeconds);
            Assert.GreaterOrEqual(w, last - 1e-6f, "monotonic");
            Assert.LessOrEqual(w, depth + 1e-6f, "no overshoot");
            last = w;
        }
        Assert.AreEqual(depth, last, 1e-6f);
        Assert.AreEqual(0f, ViewPeekRules.Ease(0f, 1f, 0.001f, ViewPeekRules.EaseSeconds), 0.001f, "starts at rest: no jump");
        Assert.AreEqual(0.3f, ViewPeekRules.Ease(0.5f, 0.3f, 1f, 0f), 1e-6f, "a cut when motion is still");
    }
}

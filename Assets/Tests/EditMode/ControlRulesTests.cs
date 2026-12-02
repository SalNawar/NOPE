using System;
using NUnit.Framework;

/// <summary>
/// The one input model (Saleh 2026-10-06, Papers, Please's controls): SPACE,
/// TAB and Q do the same from every desk state with nothing held; right-click
/// and Esc back out of the innermost mode, one per press, in one order
/// everywhere; while something is held a view key lets go of it first and does
/// nothing else (DOC-HANDLE, BUG-55).
/// </summary>
public class ControlRulesTests
{
    private static readonly ControlState Desk = new ControlState(travellerAtDesk: true);

    [Test]
    public void SpaceAndTab_ToggleInspectAndTheStamps_FromEveryDeskState()
    {
        // The dragging state left this list (BUG-55): TAB or Q while holding used to change the view under the held paper.
        ControlState[] states =
        {
            Desk, new ControlState(travellerAtDesk: true, deskView: true), new ControlState(travellerAtDesk: true, inspecting: true),
            new ControlState(travellerAtDesk: true, wheelOpen: true),
            new ControlState(travellerAtDesk: true, cityView: true),
            new ControlState(travellerAtDesk: true, valueHeld: true, inspecting: true, deskView: true),
            new ControlState(travellerAtDesk: true, switchboard: true),
        };
        foreach (ControlState s in states)
        {
            Assert.AreEqual(ControlAction.ToggleInspect, ControlRules.Resolve(ControlKey.Inspect, s));
            Assert.AreEqual(ControlAction.ToggleStamps, ControlRules.Resolve(ControlKey.Stamps, s));
            Assert.AreEqual(ControlAction.OpenPc, ControlRules.Resolve(ControlKey.Pc, s));
        }
    }

    [Test]
    public void WhileHolding_AViewKey_LetsGoFirst_AndDoesNothingElse()
    {
        var holding = new ControlState(travellerAtDesk: true, dragging: true, deskView: true);
        foreach (ControlKey key in new[] { ControlKey.Stamps, ControlKey.Pc, ControlKey.CityLeft, ControlKey.Help })
            Assert.AreEqual(ControlAction.CancelHold, ControlRules.Resolve(key, holding), key + ": no view change under a held thing");
        Assert.AreEqual(ControlAction.CancelHold, ControlRules.Resolve(ControlKey.CityRight, new ControlState(travellerAtDesk: true, dragging: true, cityView: true)));
        Assert.AreEqual(ControlAction.ToggleInspect, ControlRules.Resolve(ControlKey.Inspect, holding), "SPACE changes no view: it works as ever");
        Assert.AreEqual(BackOutStep.CancelDrag, ControlRules.BackOut(holding), "Esc and right-click let go first too");
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Pc, new ControlState(newsletter: true, dragging: true)), "a newsletter still takes no keys");
        foreach (ControlKey key in Enum.GetValues(typeof(ControlKey)))
            Assert.AreEqual(key != ControlKey.Inspect, ControlRules.ChangesView(key), key.ToString());
    }

    [Test]
    public void WithNoTraveller_SpaceAndTabDoNothing_ButThePcKeyWorks()
    {
        var empty = new ControlState();
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Inspect, empty));
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Stamps, empty));
        Assert.AreEqual(ControlAction.OpenPc, ControlRules.Resolve(ControlKey.Pc, empty));
    }

    [Test]
    public void OnThePc_OnlyQ_GoesBack_AndNotWhileAFieldTypesIt()
    {
        var pc = new ControlState(pcOpen: true, travellerAtDesk: true);
        Assert.AreEqual(ControlAction.ClosePc, ControlRules.Resolve(ControlKey.Pc, pc));
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Inspect, pc), "the PC keeps SPACE for its rows");
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Stamps, pc), "the PC keeps TAB for its regions");
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.CityLeft, pc));
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Pc, new ControlState(pcOpen: true, textFieldFocused: true)));
    }

    [Test]
    public void ANewsletter_TakesNoKeys_AndNoBackOut()
    {
        var news = new ControlState(newsletter: true, travellerAtDesk: true, deskView: true);
        foreach (ControlKey key in Enum.GetValues(typeof(ControlKey)))
            Assert.AreEqual(ControlAction.None, ControlRules.Resolve(key, news), key.ToString());
        Assert.AreEqual(BackOutStep.None, ControlRules.BackOut(news));
    }

    [Test]
    public void TheCityKeys_TurnAndTurnBack()
    {
        Assert.AreEqual(ControlAction.LookAtCity, ControlRules.Resolve(ControlKey.CityLeft, Desk));
        var city = new ControlState(travellerAtDesk: true, cityView: true);
        Assert.AreEqual(ControlAction.LeaveCity, ControlRules.Resolve(ControlKey.CityRight, city));
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.CityLeft, city));
        Assert.AreEqual(ControlAction.ShowKeys, ControlRules.Resolve(ControlKey.Help, Desk));
    }

    [Test]
    public void TheSwitchboard_IsTheRightWall_DOrSThere_AOrSBack()
    {
        Assert.AreEqual(ControlAction.OpenSwitchboard, ControlRules.Resolve(ControlKey.CityRight, Desk), "D looks right, at the board, as A looks left at the city");
        Assert.AreEqual(ControlAction.OpenSwitchboard, ControlRules.Resolve(ControlKey.Switchboard, Desk));
        Assert.AreEqual(ControlAction.OpenSwitchboard, ControlRules.Resolve(ControlKey.Switchboard, new ControlState()), "no traveller needed");
        var board = new ControlState(travellerAtDesk: true, switchboard: true);
        Assert.AreEqual(ControlAction.LeaveSwitchboard, ControlRules.Resolve(ControlKey.CityLeft, board));
        Assert.AreEqual(ControlAction.LeaveSwitchboard, ControlRules.Resolve(ControlKey.Switchboard, board));
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.CityRight, board));
        Assert.AreEqual(ControlAction.OpenPc, ControlRules.Resolve(ControlKey.Pc, board), "Q still goes to the PC (the board closes first)");
        Assert.AreEqual(ControlAction.None, ControlRules.Resolve(ControlKey.Switchboard, new ControlState(pcOpen: true)), "the PC keeps S for its shortcuts");
        Assert.AreEqual(ControlAction.CancelHold, ControlRules.Resolve(ControlKey.Switchboard, new ControlState(travellerAtDesk: true, dragging: true)), "not with a paper in the hand: S lets go of it first and does nothing else (BUG-55), as D does");
        Assert.AreEqual(ControlAction.CancelHold, ControlRules.Resolve(ControlKey.CityRight, new ControlState(travellerAtDesk: true, dragging: true)));
        Assert.AreEqual(BackOutStep.LeaveSwitchboard, ControlRules.BackOut(board));
        Assert.AreEqual(BackOutStep.CancelDrag, ControlRules.BackOut(new ControlState(switchboard: true, dragging: true)), "a plug in the hand goes back first");
    }

    [Test]
    public void ALiftedRead_GoesDown_BeforeTheViewChanges()
    {
        Assert.AreEqual(BackOutStep.DropRead, ControlRules.BackOut(new ControlState(deskView: true, readLifted: true)), "the lifted folder or paper goes down first; the view stays");
        Assert.AreEqual(BackOutStep.DropRead, ControlRules.BackOut(new ControlState(deskView: true, inspecting: true, readLifted: true)));
        Assert.AreEqual(BackOutStep.DropRead, ControlRules.BackOut(new ControlState(deskView: true, valueHeld: true, readLifted: true)), "a rule picked on the lifted folder stays held for the paper under it");
        Assert.AreEqual(BackOutStep.DropValue, ControlRules.BackOut(new ControlState(deskView: true, valueHeld: true)));
        Assert.AreEqual(BackOutStep.CancelDrag, ControlRules.BackOut(new ControlState(deskView: true, dragging: true, readLifted: true)));
        Assert.AreEqual(BackOutStep.LeaveDeskView, ControlRules.BackOut(new ControlState(deskView: true)));
    }

    [Test]
    public void ThePaintedBoard_TakesAClick_OnlyInThePlainOfficeView()
    {
        Assert.IsTrue(ControlRules.BoardOnTheWall(Desk));
        Assert.IsTrue(ControlRules.BoardOnTheWall(new ControlState()));
        ControlState[] covered =
        {
            new ControlState(newsletter: true), new ControlState(pcOpen: true), new ControlState(wheelOpen: true), new ControlState(inspecting: true),
            new ControlState(cityView: true), new ControlState(deskView: true), new ControlState(dragging: true), new ControlState(switchboard: true),
        };
        foreach (ControlState s in covered)
            Assert.IsFalse(ControlRules.BoardOnTheWall(s));
    }

    [Test]
    public void TheDeskObjects_TakeThePointer_OnlyWhileTheDeskIsTheView()
    {
        Assert.IsTrue(ControlRules.DeskReachable(new ControlState()));
        Assert.IsTrue(ControlRules.DeskReachable(Desk));
        Assert.IsTrue(ControlRules.DeskReachable(new ControlState(deskView: true, inspecting: true, dragging: true)));
        ControlState[] away =
        {
            new ControlState(newsletter: true), new ControlState(pcOpen: true), new ControlState(cityView: true), new ControlState(switchboard: true),
        };
        foreach (ControlState s in away)
            Assert.IsFalse(ControlRules.DeskReachable(s));
    }

    [Test]
    public void BackOut_PeelsOneModeAtATime_InnermostFirst()
    {
        var s = new ControlState(travellerAtDesk: true, dragging: true, wheelOpen: true, pcOpen: true, valueHeld: true, inspecting: true,
                                 cityView: true, deskView: true, switchboard: true);
        BackOutStep[] order =
        {
            BackOutStep.CancelDrag, BackOutStep.CloseWheel, BackOutStep.ClosePc, BackOutStep.DropValue,
            BackOutStep.LeaveSwitchboard, BackOutStep.LeaveCity, BackOutStep.LeaveDeskView, BackOutStep.LeaveInspect, BackOutStep.None
        };
        foreach (BackOutStep expected in order)
        {
            BackOutStep step = ControlRules.BackOut(s);
            Assert.AreEqual(expected, step);
            s = Without(s, step);
        }
    }

    [Test]
    public void BackOut_InMatching_LetsGoOfTheValue_ThenLeavesInspect()
    {
        Assert.AreEqual(BackOutStep.DropValue, ControlRules.BackOut(new ControlState(travellerAtDesk: true, inspecting: true, valueHeld: true)));
        Assert.AreEqual(BackOutStep.LeaveInspect, ControlRules.BackOut(new ControlState(travellerAtDesk: true, inspecting: true)));
        Assert.AreEqual(BackOutStep.None, ControlRules.BackOut(Desk));
        // a toggle (Saleh 2026-12-02): in the desk view the back-out turns to the office view and inspect mode stays on
        Assert.AreEqual(BackOutStep.LeaveDeskView, ControlRules.BackOut(new ControlState(travellerAtDesk: true, inspecting: true, deskView: true)));
    }

    [Test]
    public void TheDeskCard_PrintsTheSameKeysAsTheTabs()
    {
        var keys = new System.Collections.Generic.List<string>();
        foreach (ShortcutCardRow row in ControlRules.DeskCard)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(row.TextKey));
            Assert.IsEmpty(row.Commands, "the desk's rows are no PC commands");
            keys.Add(row.Keys);
        }
        CollectionAssert.Contains(keys, ControlRules.InspectKey);
        CollectionAssert.Contains(keys, ControlRules.StampsKey);
        CollectionAssert.Contains(keys, ControlRules.PcKey);
        CollectionAssert.Contains(keys, ControlRules.BackKeys);
    }

    /// <summary>The state once <paramref name="step"/> backed out.</summary>
    private static ControlState Without(ControlState s, BackOutStep step) => new ControlState(
        pcOpen: s.PcOpen && step != BackOutStep.ClosePc, newsletter: s.Newsletter, travellerAtDesk: s.TravellerAtDesk,
        wheelOpen: s.WheelOpen && step != BackOutStep.CloseWheel, valueHeld: s.ValueHeld && step != BackOutStep.DropValue,
        inspecting: s.Inspecting && step != BackOutStep.LeaveInspect,
        cityView: s.CityView && step != BackOutStep.LeaveCity, deskView: s.DeskView && step != BackOutStep.LeaveDeskView,
        dragging: s.Dragging && step != BackOutStep.CancelDrag, switchboard: s.Switchboard && step != BackOutStep.LeaveSwitchboard);
}

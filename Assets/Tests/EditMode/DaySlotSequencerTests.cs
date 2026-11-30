using NUnit.Framework;

public class DaySlotSequencerTests
{
    [Test]
    public void NewDay_StartsAtSlotOne_AndCanStart()
    {
        var slots = new DaySlotSequencer(3);
        Assert.AreEqual(1, slots.CurrentSlot);
        Assert.IsTrue(slots.CanStartSlot);
        Assert.IsFalse(slots.IsWaiting);
    }

    [Test]
    public void NonPositiveQueue_IsTreatedAsOneSlot()
    {
        var slots = new DaySlotSequencer(0);
        Assert.AreEqual(1, slots.TotalSlots);
    }

    [Test]
    public void ResolvingEverySlot_EndsTheQueue()
    {
        var slots = new DaySlotSequencer(2);
        for (int i = 0; i < 2; i++)
        {
            slots.BeginWaiting();
            slots.MarkResolved();
            Assert.IsFalse(slots.SlotAbandoned);
            slots.Advance();
        }
        Assert.IsFalse(slots.CanStartSlot);
        Assert.IsFalse(slots.CloseRequested);
    }

    [Test]
    public void CloseNow_WhileWaitingBehindReady_AbandonsTheSlot()
    {
        var slots = new DaySlotSequencer(5);
        slots.BeginWaiting();
        slots.CloseNow();
        Assert.IsFalse(slots.IsWaiting, "the wait is released");
        Assert.IsTrue(slots.SlotAbandoned, "slot-ended and after-case events are skipped");
        Assert.IsFalse(slots.CanStartSlot);
    }

    [Test]
    public void CloseNow_BetweenSlots_LetsTheFinishedSlotEnd_ThenStops()
    {
        var slots = new DaySlotSequencer(5);
        slots.BeginWaiting();
        slots.MarkResolved();
        slots.CloseNow(); // e.g. during after-case events
        Assert.IsFalse(slots.SlotAbandoned);
        slots.Advance();
        Assert.IsFalse(slots.CanStartSlot);
    }

    [Test]
    public void CloseNow_DuringBeforeCaseEvents_StopsBeforeTheSlotStarts()
    {
        var slots = new DaySlotSequencer(5);
        slots.CloseNow(); // nothing waiting yet
        Assert.IsTrue(slots.CloseRequested);
        Assert.IsFalse(slots.CanStartSlot);
        Assert.IsFalse(slots.SlotAbandoned);
    }

    [Test]
    public void CloseAfterCurrentSlot_KeepsTheTravellerAtTheDesk_UntilResolved()
    {
        var slots = new DaySlotSequencer(5);
        slots.BeginWaiting();
        slots.CloseAfterCurrentSlot();
        Assert.IsTrue(slots.IsWaiting, "the player finishes the current traveller");
        slots.MarkResolved();
        Assert.IsFalse(slots.SlotAbandoned);
        slots.Advance();
        Assert.IsFalse(slots.CanStartSlot);
    }

    [Test]
    public void BeginWaiting_ClearsAnEarlierAbandon()
    {
        var slots = new DaySlotSequencer(5);
        slots.BeginWaiting();
        slots.CloseNow();
        slots.BeginWaiting();
        Assert.IsFalse(slots.SlotAbandoned);
        Assert.IsTrue(slots.IsWaiting);
    }

    /// <summary>Audit R3-035: a decision that arrives with nothing waiting changes nothing.</summary>
    [Test]
    public void MarkResolved_WhileNotWaiting_IsANoOp()
    {
        var slots = new DaySlotSequencer(3);
        slots.MarkResolved();
        Assert.IsFalse(slots.IsWaiting);
        Assert.IsFalse(slots.SlotAbandoned);
        Assert.AreEqual(1, slots.CurrentSlot);
        Assert.IsTrue(slots.CanStartSlot);
    }

    /// <summary>Audit R3-035: closing between two travellers lets the ended slot advance but starts no next one.</summary>
    [Test]
    public void CloseAfterCurrentSlot_BetweenSlots_StartsNoNextSlot()
    {
        var slots = new DaySlotSequencer(5);
        slots.BeginWaiting();
        slots.MarkResolved();
        slots.Advance();
        slots.CloseAfterCurrentSlot();
        Assert.IsFalse(slots.CanStartSlot);
        Assert.IsFalse(slots.IsWaiting);
        Assert.IsFalse(slots.SlotAbandoned);
        Assert.AreEqual(2, slots.CurrentSlot);
    }

    [Test]
    public void Waiting_CountsTheTravellersBehindTheCurrentSlot()
    {
        var slots = new DaySlotSequencer(12);
        Assert.AreEqual(11, slots.Waiting);
        slots.Advance();
        Assert.AreEqual(10, slots.Waiting);
        for (int i = 0; i < 20; i++)
            slots.Advance();
        Assert.AreEqual(0, slots.Waiting);
    }

    [TestCase(11, 6, 6)]
    [TestCase(4, 6, 4)]
    [TestCase(0, 6, 0)]
    [TestCase(-3, 6, 0)]
    public void QueueFigures_FollowTheWaitingUpToTheLimit(int waiting, int limit, int expected)
    {
        Assert.AreEqual(expected, DaySlotSequencer.QueueFigures(waiting, limit));
    }
}

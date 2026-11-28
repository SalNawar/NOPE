using System;
using NUnit.Framework;

public class ShiftClockTests
{
    /// <summary>09:00-17:00 over 480 real seconds = one game minute per real second.</summary>
    private static ShiftClock NineToFive() => new ShiftClock(9 * 60, 17 * 60, 480f);

    [Test]
    public void NewClock_StartsAtOpening_AndIsNotRunning()
    {
        var clock = NineToFive();
        Assert.AreEqual(540f, clock.CurrentMinute);
        Assert.AreEqual(0f, clock.Progress01);
        Assert.IsFalse(clock.IsRunning);
        Assert.IsFalse(clock.IsClosed);
    }

    [Test]
    public void Spend_JumpsAhead_EvenPaused_AndClosesAtClosing()
    {
        var clock = NineToFive();
        clock.Spend(5f);
        Assert.AreEqual(540f, clock.CurrentMinute, "nothing before the shift starts");

        clock.Start();
        clock.Pause();
        clock.Spend(5f);
        Assert.AreEqual(545f, clock.CurrentMinute, 1e-3f, "a desk task spends time even while the clock holds");
        clock.Spend(-3f);
        Assert.AreEqual(545f, clock.CurrentMinute, 1e-3f);

        int closed = 0;
        clock.Closed += () => closed++;
        clock.Spend(1000f);
        Assert.AreEqual(1020f, clock.CurrentMinute);
        Assert.IsTrue(clock.IsClosed);
        clock.Spend(5f);
        Assert.AreEqual(1, closed);
    }

    [Test]
    public void Tick_BeforeStart_DoesNothing()
    {
        var clock = NineToFive();
        clock.Tick(60f);
        Assert.AreEqual(540f, clock.CurrentMinute);
    }

    [Test]
    public void Tick_AfterStart_AdvancesAtShiftRate()
    {
        var clock = NineToFive();
        clock.Start();
        clock.Tick(30f);
        Assert.AreEqual(570f, clock.CurrentMinute, 1e-3f);
        Assert.AreEqual(30f / 480f, clock.Progress01, 1e-4f);
    }

    [Test]
    public void ReachingClosing_ClampsAndFiresClosedOnce()
    {
        var clock = NineToFive();
        int closed = 0;
        clock.Closed += () => closed++;
        clock.Start();
        clock.Tick(1000f);
        clock.Tick(10f);
        Assert.AreEqual(1020f, clock.CurrentMinute);
        Assert.AreEqual(1f, clock.Progress01);
        Assert.IsTrue(clock.IsClosed);
        Assert.IsFalse(clock.IsRunning);
        Assert.AreEqual(1, closed);
    }

    [Test]
    public void Pause_HoldsTime_ResumeContinues()
    {
        var clock = NineToFive();
        clock.Start();
        clock.Pause();
        clock.Tick(30f);
        Assert.AreEqual(540f, clock.CurrentMinute);
        clock.Resume();
        clock.Tick(30f);
        Assert.AreEqual(570f, clock.CurrentMinute, 1e-3f);
    }

    [Test]
    public void NestedPauses_NeedMatchingResumes()
    {
        var clock = NineToFive();
        clock.Start();
        clock.Pause();
        clock.Pause();
        clock.Resume();
        clock.Tick(30f);
        Assert.IsTrue(clock.IsPaused);
        Assert.AreEqual(540f, clock.CurrentMinute);
        clock.Resume();
        clock.Tick(30f);
        Assert.AreEqual(570f, clock.CurrentMinute, 1e-3f);
    }

    [Test]
    public void Resume_WithoutPause_IsHarmless()
    {
        var clock = NineToFive();
        clock.Resume();
        clock.Start();
        clock.Tick(10f);
        Assert.IsFalse(clock.IsPaused);
        Assert.AreEqual(550f, clock.CurrentMinute, 1e-3f);
    }

    [Test]
    public void Finish_HaltsAndClosesOnce_SoAnEarlyFinishRingsTheBell()
    {
        // BUG-72: the queue ran out (or End Shift) before closing time: the clock stops where it is and closes, raising Closed once.
        var clock = NineToFive();
        int closed = 0;
        clock.Closed += () => closed++;
        clock.Start();
        clock.Tick(10f);
        clock.Finish();
        clock.Tick(1000f);
        Assert.AreEqual(550f, clock.CurrentMinute, 1e-3f, "the clock stays at the hour the shift ended");
        Assert.IsTrue(clock.IsClosed);
        Assert.IsFalse(clock.IsRunning);
        Assert.AreEqual(1, closed);

        clock.Finish();
        clock.Start();
        Assert.AreEqual(1, closed, "Closed is raised once");
        Assert.IsFalse(clock.IsRunning, "a finished clock never starts again");
    }

    [Test]
    public void Finish_BeforeTheShiftStarted_OrAfterClosing_RaisesNothing()
    {
        var never = NineToFive();
        int closed = 0;
        never.Closed += () => closed++;
        never.Finish();
        Assert.AreEqual(0, closed, "no shift ran (AVAILABLE never pressed): no bell");
        Assert.IsFalse(never.IsClosed);

        var full = NineToFive();
        full.Closed += () => closed++;
        full.Start();
        full.Tick(480f);
        Assert.AreEqual(1, closed);
        full.Finish();
        Assert.AreEqual(1, closed, "closing time already rang");
    }

    [Test]
    public void Start_AfterClosing_StaysClosed()
    {
        var clock = NineToFive();
        clock.Start();
        clock.Tick(1000f);
        clock.Start();
        Assert.IsTrue(clock.IsClosed);
        Assert.IsFalse(clock.IsRunning);
    }

    [TestCase(0f)]
    [TestCase(-5f)]
    public void NonPositiveTick_IsIgnored(float seconds)
    {
        var clock = NineToFive();
        clock.Start();
        clock.Tick(seconds);
        Assert.AreEqual(540f, clock.CurrentMinute);
    }

    [TestCase(540f, "09:00")]
    [TestCase(545.9f, "09:05")]
    [TestCase(1020f, "17:00")]
    [TestCase(0f, "00:00")]
    [TestCase(1439.5f, "23:59")]
    [TestCase(1440f, "24:00")]
    [TestCase(1500f, "01:00")]
    public void Format_IsZeroPaddedTwentyFourHour(float minute, string expected)
    {
        Assert.AreEqual(expected, ShiftClock.Format(minute));
    }

    [Test]
    public void Constructor_RejectsInvalidShifts()
    {
        Assert.Throws<ArgumentException>(() => new ShiftClock(600, 600, 60f));
        Assert.Throws<ArgumentException>(() => new ShiftClock(600, 540, 60f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftClock(540, 1020, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftClock(-1, 1020, 60f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftClock(540, 1441, 60f));
    }

    /// <summary>The clock text of a normal day (09:00 to 17:00) and a shifted day (13:00 to 21:00) at start, middle and end (sweep 2 line 10).</summary>
    [Test]
    public void ClockText_NormalAndShiftedDay_AtStartMiddleAndEnd()
    {
        foreach ((int start, int end, string a, string b, string c) in new[] { (540, 1020, "09:00", "13:00", "17:00"), (780, 1260, "13:00", "17:00", "21:00") })
        {
            var clock = new ShiftClock(start, end, 480f);
            clock.Start();
            Assert.AreEqual(a, ShiftClock.Format(clock.CurrentMinute), "start");
            clock.Tick(240f);
            Assert.AreEqual(b, ShiftClock.Format(clock.CurrentMinute), "middle");
            clock.Tick(500f);
            Assert.AreEqual(c, ShiftClock.Format(clock.CurrentMinute), "end: the clock stops on the closing hour");
            Assert.IsTrue(clock.IsClosed);
        }
    }
}

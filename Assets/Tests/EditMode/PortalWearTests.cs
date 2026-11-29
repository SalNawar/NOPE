using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Portal wear (gameplay-progression-23): the mistake chance above the limit,
/// the paid service and its day of maintenance, the Portals app's wear line,
/// and the wear surviving a save (old saves read 0).
/// </summary>
public class PortalWearTests
{
    private sealed class Draw : IRandomSource
    {
        private readonly int _value;
        public int Draws;
        public Draw(int value) => _value = value;
        public int Range(int minInclusive, int maxExclusive) { Draws++; return _value; }
        public float Value() { Draws++; return 0.5f; }
    }

    private static readonly Dictionary<string, string> Strings = new Dictionary<string, string>
    {
        { "portals.none", "-" }, { "portals.returnGate", "Return Gate" }, { "portals.state.inService", "In service" },
        { "portals.state.noRoute", "In service, no route today" }, { "portals.state.closed", "CLOSED today: {0}" },
        { "portals.state.service", "In maintenance, back tomorrow" }, { "portals.wear", " | wear {0}/{1}" },
    };

    private static string Text(string key) => Strings[key];

    private static List<PortalSpec> Hall() => new List<PortalSpec>
    {
        new PortalSpec { number = 1, name = "Front", role = PortalRole.Departures, fromDay = 1 },
        new PortalSpec { number = 2, name = "Rear left", role = PortalRole.Departures, repair = "repair_portal_02" },
    };

    private static PortalDay Day(System.Func<int, bool> servicing) =>
        PortalSchedule.Resolve(Hall(), 5, id => id == "repair_portal_02", new List<PortalRequest>
        {
            new PortalRequest(1, new PlaceRef("greece", "ancient")), new PortalRequest(2, new PlaceRef("egypt", "ancient"))
        }, p => null, null, servicing);

    [TestCase(0, 0)]
    [TestCase(40, 0)]
    [TestCase(41, 2)]
    [TestCase(50, 20)]
    [TestCase(90, 30)]
    public void MistakePercent_NothingUpToTheLimit_ThenRisesToTheCap(int wear, int expected) =>
        Assert.AreEqual(expected, PortalWear.MistakePercent(wear, 40, 2, 30));

    [Test]
    public void MistakePercent_AZeroKnobTurnsTheRuleOff()
    {
        Assert.AreEqual(0, PortalWear.MistakePercent(99, 40, 0, 30));
        Assert.AreEqual(0, PortalWear.MistakePercent(99, 40, 2, 0));
    }

    [Test]
    public void Mistake_OneDrawAgainstTheChance_NoneBelowTheLimit()
    {
        var below = new Draw(0);
        Assert.IsFalse(PortalWear.Mistake(40, 40, 2, 30, below));
        Assert.AreEqual(0, below.Draws, "a healthy portal never moves the random stream");
        Assert.IsTrue(PortalWear.Mistake(50, 40, 2, 30, new Draw(19)), "20 percent: a draw of 19 is a mistake");
        Assert.IsFalse(PortalWear.Mistake(50, 40, 2, 30, new Draw(20)), "a draw of 20 is not");
    }

    [Test]
    public void CanService_NeedsWear_NoBooking_OpenOrders_AndTheMoney()
    {
        Assert.IsTrue(PortalWear.CanService(3, false, true, 80, 80));
        Assert.IsFalse(PortalWear.CanService(0, false, true, 80, 80), "nothing to clear");
        Assert.IsFalse(PortalWear.CanService(3, true, true, 80, 80), "already booked for tomorrow");
        Assert.IsFalse(PortalWear.CanService(3, false, false, 80, 80), "orders are closed today");
        Assert.IsFalse(PortalWear.CanService(3, false, true, 79, 80), "too dear");
    }

    [Test]
    public void Servicing_IsTheBookedDayOnly()
    {
        Assert.IsTrue(PortalWear.Servicing(6, 6));
        Assert.IsFalse(PortalWear.Servicing(6, 5));
        Assert.IsFalse(PortalWear.Servicing(0, 0), "no booking is never today");
    }

    [Test]
    public void Resolve_AServicedPortalIsUnderMaintenanceForTheDay_AndNobodyLeavesThroughIt()
    {
        PortalDay day = Day(n => n == 2);
        PortalRoute two = day.Portals.Single(p => p.Number == 2);
        Assert.AreEqual(PortalState.UnderMaintenance, two.State);
        Assert.IsTrue(two.Serviced);
        Assert.IsFalse(two.Place.HasValue, "a portal under maintenance runs nothing");
        Assert.AreEqual(1, day.DepartureFor(new PlaceRef("egypt", "ancient"), false), "its route's traveller leaves by the default portal");
        Assert.AreEqual(PortalState.InService, Day(null).Portals.Single(p => p.Number == 2).State);
    }

    [Test]
    public void Wears_OnlyAPortalWithARepair_TheFrontPortalNever()
    {
        PortalDay day = Day(null);
        Assert.IsFalse(day.Portals.Single(p => p.Number == 1).Wears);
        Assert.IsTrue(day.Portals.Single(p => p.Number == 2).Wears);
    }

    [Test]
    public void AppRows_ShowTheWearOfAWearingPortal_AndTheServiceDay()
    {
        List<string[]> rows = PortalText.AppRows(Day(null), p => "Ancient", p => "Place", Text, p => "repair", n => 12, 40);
        Assert.AreEqual("In service", rows[0][4], "the Front portal does not wear");
        Assert.AreEqual("In service | wear 12/40", rows[1][4]);
        rows = PortalText.AppRows(Day(n => n == 2), p => "Ancient", p => "Place", Text, p => "repair", n => 12, 40);
        Assert.AreEqual("In maintenance, back tomorrow", rows[1][4]);
        Assert.AreEqual("In service", PortalText.AppRows(Day(null), p => "Ancient", p => "Place", Text, p => "repair")[1][4], "no wear readout without the live count");
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

/// <summary>
/// The switchboard plate's measured layout (board_layout.json, the art's own
/// measure of the finished plate) reads as the v3 board Saleh locked: 4
/// destinations of 3 period jacks, 5 POWER sockets, 5 modules (04 LOCKED and
/// 05 OUT OF SERVICE under their placards), one MASTER whose pull runs down;
/// and the cords' geometry: the sag, the hanging curve and where a dropped
/// plug seats.
/// </summary>
public class SwitchboardLayoutTests
{
    private const string LayoutPath = "Assets/Art/UI/Resources/Switchboard/board_layout.json";

    /// <summary>A file of the project, from the tests' working folder or this file's.</summary>
    private static string Repo(string relative, [CallerFilePath] string here = "") =>
        File.ReadAllText(File.Exists(relative) ? relative : Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", relative));

    /// <summary>The imported board_layout.json.</summary>
    private static SwitchboardLayout Layout() => SwitchboardLayout.Parse(Repo(LayoutPath));

    [Test]
    public void TheLayout_IsTheV3Board()
    {
        SwitchboardLayout layout = Layout();
        Assert.AreEqual(1920f, layout.Width);
        Assert.AreEqual(1080f, layout.Height);
        Assert.AreEqual(4, layout.Destinations.Count);
        Assert.AreEqual(3, layout.PeriodRows);
        Assert.IsTrue(layout.Destinations.All(d => d.Periods.Count == 3), "the uniform 4 x 3 grid");
        Assert.AreEqual(5, layout.PowerRow.Count);
        Assert.AreEqual(5, layout.Modules.Count);
        CollectionAssert.AreEqual(new[] { "01", "02", "03", "04", "05" }, layout.Modules.Select(m => m.Id).ToArray());
        CollectionAssert.AreEqual(new[] { false, false, false, true, true }, layout.Modules.Select(m => m.Placarded).ToArray());
        Assert.IsTrue(layout.Modules[3].Power.Covered && layout.Modules[4].Period.Covered, "the placards cover 04's and 05's sockets");
        Assert.IsFalse(layout.Modules[0].Place.Covered);
    }

    [Test]
    public void EveryJack_SitsOnTheBoard_AndNoTwoHitAreasOverlap()
    {
        SwitchboardLayout layout = Layout();
        var sockets = new List<BoardSocket>();
        foreach (LayoutDestination d in layout.Destinations)
        {
            sockets.Add(d.Place);
            sockets.AddRange(d.Periods.Select(p => p.Jack));
            Assert.IsTrue(d.NameText.W > 0f && d.NameText.H > 0f);
        }
        sockets.AddRange(layout.PowerRow);
        foreach (LayoutModule m in layout.Modules)
            sockets.AddRange(new[] { m.Power, m.Place, m.Period });
        foreach (BoardSocket s in sockets)
            Assert.IsTrue(layout.Board.Contains(s.Centre), s.Centre.ToString());
        for (int i = 0; i < sockets.Count; i++)
            for (int j = i + 1; j < sockets.Count; j++)
                Assert.Greater(sockets[i].Centre.DistanceTo(sockets[j].Centre), sockets[i].HitRadius + sockets[j].HitRadius - 1f,
                               $"{sockets[i].Centre} and {sockets[j].Centre}: a dropped plug seats in one only");
    }

    [Test]
    public void Master_PullsTowardTheViewer_DownTheSlot_InsideItsPanel()
    {
        const float pull = 90f;
        LayoutMaster master = Layout().Master;
        Assert.IsTrue(master.HandleRest.Contains(master.From));
        Assert.AreEqual(2, master.RodPivots.Count);
        Assert.AreEqual(2, master.RodTops.Count);
        Assert.Greater(master.RodPivotY, master.RodTopY);
        BoardPoint c = master.ArmPivot, home = master.HandleAt(1f, pull);
        Assert.AreEqual(master.From.X, master.HandleAt(0f, pull).X, 1e-3f, "at rest the handle is where the art has it");
        Assert.AreEqual(master.From.Y, master.HandleAt(0f, pull).Y, 1e-3f);
        float dx = master.From.X - c.X, dy = master.From.Y - c.Y, len = MathF.Sqrt(dx * dx + dy * dy);
        float lastY = master.From.Y, lastScale = 1f;
        for (int i = 0; i <= 20; i++)
        {
            float t = i / 20f;
            BoardPoint h = master.HandleAt(t, pull);
            Assert.AreEqual(0f, ((h.X - c.X) * dy - (h.Y - c.Y) * dx) / len, 0.5f, "the handle stays on the slot's centre line (rest to pivot)");
            Assert.GreaterOrEqual(h.Y, lastY - 1e-3f, "it only comes down the slot");
            float s = master.HandleScaleAt(t, pull);
            Assert.GreaterOrEqual(s, lastScale - 1e-5f, "it only grows as it comes near");
            BoardRect box = master.HandleBoxAt(t, pull);
            Assert.IsTrue(master.Panel.Contains(new BoardPoint(box.X, box.Y)) && master.Panel.Contains(new BoardPoint(box.X + box.W, box.Y + box.H)), $"t {t}: the handle stays in the MASTER panel");
            for (int r = 0; r < 2; r++)
                Assert.IsTrue(master.Panel.Contains(master.RodTopAt(r, t, pull)), $"t {t}: rod {r} stays in the MASTER panel");
            lastY = h.Y;
            lastScale = s;
        }
        Assert.AreEqual(c.Y, home.Y, 2f, "pulled home the handle is at the pivot");
        Assert.Greater(master.HandleScaleAt(1f, pull), 1.1f, "and bigger: it is nearer");
        Assert.Less(master.RodTopAt(0, 0.5f, pull).DistanceTo(master.RodPivots[0]), 0.8f * master.RodTopAt(0, 0f, pull).DistanceTo(master.RodPivots[0]), "the rods are shorter at mid pull");
        Assert.AreEqual(0f, master.PullOf(master.From, pull), 1e-3f);
        Assert.AreEqual(1f, master.PullOf(home, pull), 1e-3f);
        Assert.AreEqual(0.5f, master.PullOf(master.HandleAt(0.5f, pull), pull), 1e-3f);
        Assert.AreEqual(0.3f, master.PullOf(master.HandleAt(0.3f, pull).Plus(40f, 0f), pull), 0.02f, "the hand counts by its height in the slot, a little to the side or not");
        Assert.AreEqual(0f, master.PullOf(master.From.Plus(0f, -100f), pull), 1e-4f, "above rest: clamped at rest");
        Assert.Greater(master.PullOf(master.HandleAt(1.3f, pull), pull), 1.29f, "the hand may go past the pull's end (the arm stops there)");
    }

    /// <summary>The office camera at 16:9 (the art office's; DeskHomeMap.OfficeEye, BoothUnderlay.OfficeEye): a frame point (x right, y away from the chair, z over the floor) to 1920x1080 pixels, top left origin.</summary>
    private static (float x, float y) OfficeView((float x, float y, float z) p)
    {
        double pitch = 9.0 * Math.PI / 180.0, th = Math.Tan(29.0 * Math.PI / 180.0), tw = th * 16.0 / 9.0;
        double dx = p.x - 0.0, dy = p.y - -2.10, dz = p.z - 2.16;
        double depth = dy * Math.Cos(pitch) - dz * Math.Sin(pitch);
        double up = dy * Math.Sin(pitch) + dz * Math.Cos(pitch);
        return ((float)((0.5 + dx / depth / (2.0 * tw)) * 1920.0), (float)((0.5 - up / depth / (2.0 * th)) * 1080.0));
    }

    [Test]
    public void TheBoardOnTheWall_StandsWhereThePaintingDrawsIt_SeenFromTheDesk()
    {
        SwitchboardLayout layout = Layout();
        SwitchboardWall wall = SwitchboardWall.Painted;
        BoardRect board = layout.Board;
        // The painted board in the office view (render/board_mask_office.png at 1920x1080): its far edge from (1692, 392) at the top down to about (1654, 730), the frame's right edge cutting it.
        (float x, float y) farTop = OfficeView(wall.At(board, new BoardPoint(board.X, board.Y)));
        (float x, float y) farFoot = OfficeView(wall.At(board, new BoardPoint(board.X, board.Y + board.H)));
        (float x, float y) nearTop = OfficeView(wall.At(board, new BoardPoint(board.X + board.W, board.Y)));
        Assert.AreEqual(1692f, farTop.x, 20f);
        Assert.AreEqual(392f, farTop.y, 20f);
        Assert.AreEqual(1654f, farFoot.x, 20f);
        Assert.AreEqual(730f, farFoot.y, 40f);
        Assert.Greater(nearTop.x, 1920f, "the board runs on past the frame's right edge, as painted");
        // What the clerk sees of it: the first destinations' call lamps and the open modules, inside the painted board.
        foreach (BoardPoint seen in new[] { layout.Destinations[0].Lamp.Centre, layout.Destinations[1].Lamp.Centre, layout.Modules[0].Lamp.Centre, layout.Modules[1].Lamp.Centre })
        {
            (float x, float y) at = OfficeView(wall.At(board, seen));
            Assert.That(at.x, Is.InRange(1642f, 1919f), seen.ToString());
            Assert.That(at.y, Is.InRange(392f, 837f), seen.ToString());
        }
        // The board stands clear of the desk: on the wall's near side, over the back step, in front of the window's post.
        Assert.Less(wall.Face, 2.30f, "proud of the right wall");
        Assert.Greater(wall.Foot, 1.139f, "over the back step");
        Assert.Less(wall.Far, 0.99f, "in front of the window frame's plane");
        Assert.AreEqual(wall.Height / board.H, wall.MetresPerPixel(board), 1e-6f);
        Assert.AreEqual(wall.Height * board.W / board.H, wall.Length(board), 1e-5f, "the plate's own aspect");
    }

    [Test]
    public void APlugsCord_LeavesItsEndCap_DownLeftOfTheSocket()
    {
        BoardPoint tail = Layout().PlugTail;
        Assert.Less(tail.X, 0f);
        Assert.Greater(tail.Y, 0f);
    }

    [Test]
    public void TheBoardsWords_AreUiStrings_TheWordedOnesInEveryCulture()
    {
        ContentNode ui = ContentJson.Parse(Repo("Assets/Data/World/world_source.json")).Get("ui");
        var tiers = new Dictionary<string, string>();
        foreach (ContentNode e in ui.Get("strings").Items)
            tiers[e.Get("key").Text] = e.Get("tier").Text;
        foreach (string key in SwitchboardWords.All)
        {
            Assert.IsTrue(tiers.ContainsKey(key), key);
            Assert.AreEqual(key == SwitchboardWords.Bonus ? "Full" : "Flavour", tiers[key], key + ": the worded ones are translated; the bonus is a number and the wallet's word");
            if (tiers[key] != "Flavour")
                continue;
            foreach (ContentNode language in ui.Get("languages").Items)
                Assert.IsTrue(language.Get("entries").Items.Any(e => e.Get("key").Text == key), language.Get("language").Text + " translates " + key);
        }
    }

    [Test]
    public void AMissingPart_IsNamed()
    {
        var e = Assert.Throws<FormatException>(() => SwitchboardLayout.Parse("{\"image_size\": [1920, 1080]}"));
        StringAssert.Contains("board_rect", e.Message);
    }

    [Test]
    public void ACord_SagsMoreTheLongerItIs_AndLeavesEachPlugAlongItsAxis()
    {
        Assert.AreEqual(0f, SwitchCords.Sag(500f, 0f));
        Assert.AreEqual(0f, SwitchCords.Sag(0f, 60f));
        Assert.Greater(SwitchCords.Sag(600f, 40f), SwitchCords.Sag(200f, 40f));
        Assert.AreEqual(MathF.Sqrt(3f * 400f * 40f / 8f), SwitchCords.Sag(400f, 40f), 1e-3f);
        Assert.AreEqual(SwitchCords.MinReach, SwitchCords.Reach(10f, 0.3f, 120f), "a short cord still leaves along its plug");
        Assert.AreEqual(60f, SwitchCords.Reach(200f, 0.3f, 120f), 1e-4f);
        Assert.AreEqual(120f, SwitchCords.Reach(900f, 0.3f, 120f), "capped");

        var a = new BoardPoint(100f, 700f);
        var b = new BoardPoint(500f, 200f);
        var down = new BoardPoint(0f, 1f);
        BoardPoint start = SwitchCords.At(a, b, down, 50f, 30f, 0f), end = SwitchCords.At(a, b, down, 50f, 30f, 1f);
        Assert.AreEqual(a.X, start.X, 1e-3f);
        Assert.AreEqual(a.Y, start.Y, 1e-3f);
        Assert.AreEqual(b.X, end.X, 1e-3f);
        Assert.AreEqual(b.Y, end.Y, 1e-3f);
        BoardPoint middle = SwitchCords.At(a, b, new BoardPoint(0f, 0f), 0f, 40f, 0.5f);
        Assert.AreEqual(300f, middle.X, 1e-3f);
        Assert.AreEqual(450f + 30f, middle.Y, 1e-3f, "y is down: with no reach the middle hangs three quarters of the sag below the chord");
        BoardPoint leaving = SwitchCords.At(a, b, new BoardPoint(-0.6f, 0.8f), 100f, 0f, 0.05f);
        Assert.Less(leaving.X, a.X, "it leaves down-left, along the plugs' axis");
        Assert.Greater(leaving.Y, a.Y);

        var points = new List<BoardPoint>();
        SwitchCords.Sample(a, b, down, 50f, 30f, 16, points);
        Assert.AreEqual(17, points.Count);
        Assert.AreEqual(b.X, points[16].X, 1e-3f);
    }

    [Test]
    public void ADroppedPlug_SeatsInTheNearestAcceptingSocket_WithinItsHitRadius()
    {
        var sockets = new[]
        {
            new BoardSocket(new BoardPoint(100f, 100f), 22.5f, 26f, false),
            new BoardSocket(new BoardPoint(150f, 100f), 22.5f, 26f, false),
            new BoardSocket(new BoardPoint(400f, 100f), 22.5f, 26f, false),
        };
        Assert.AreEqual(1, SwitchCords.Snap(sockets, new BoardPoint(126f, 100f), _ => true), "both reach: the nearer wins");
        Assert.AreEqual(0, SwitchCords.Snap(sockets, new BoardPoint(126f, 100f), i => i != 1), "a socket that refuses is skipped");
        Assert.AreEqual(-1, SwitchCords.Snap(sockets, new BoardPoint(300f, 100f), _ => true), "too far from every socket: it goes back");
        Assert.AreEqual(-1, SwitchCords.Snap(sockets, new BoardPoint(440f, 100f), _ => true));
        Assert.AreEqual(2, SwitchCords.Snap(sockets, new BoardPoint(440f, 100f), _ => true, 1.6f), "the magnet widens the reach");
        Assert.AreEqual(-1, SwitchCords.Snap(null, new BoardPoint(0f, 0f), null));
    }

    [Test]
    public void EverySound_IsShort_AtThePlaceholdersLevel_AndTheSameEachTime()
    {
        foreach (SwitchSound sound in Enum.GetValues(typeof(SwitchSound)))
        {
            float[] samples = SwitchboardSounds.Make(sound, 22050);
            Assert.Greater(samples.Length, 0, sound.ToString());
            Assert.LessOrEqual(samples.Length, 22050 * 2, sound + " lasts under 2 s");
            Assert.AreEqual(SoundSynth.Level, samples.Max(Math.Abs), 1e-3f, sound.ToString());
            CollectionAssert.AreEqual(samples, SwitchboardSounds.Make(sound, 22050), sound + " is the same every time");
            StringAssert.StartsWith("switch_", SwitchboardSounds.CueId(sound));
        }
        Assert.AreEqual(Enum.GetValues(typeof(SwitchSound)).Length,
                        Enum.GetValues(typeof(SwitchSound)).Cast<SwitchSound>().Select(SwitchboardSounds.CueId).Distinct().Count(), "one cue id each");
    }

    [Test]
    public void TheWallBeside_ThePlate_FollowsTheScreensShape()
    {
        const float w = 1920f, h = 1080f;
        float Fit(float cw, float ch) => Math.Min(cw / w, ch / h);
        Assert.AreEqual(0f, SwitchboardTurn.Bar(1920f, Fit(1920f, 1080f), w), 0.01f, "16:9: the plate fills the width");
        Assert.AreEqual(0f, SwitchboardTurn.Bar(1080f, Fit(1920f, 1080f), h), 0.01f, "16:9: the plate fills the height");
        Assert.AreEqual(300f, SwitchboardTurn.Bar(2520f, Fit(2520f, 1080f), w), 0.01f, "21:9: 300 units of wall on each side");
        Assert.AreEqual(0f, SwitchboardTurn.Bar(1080f, Fit(2520f, 1080f), h), 0.01f, "21:9: the plate fills the height");
        Assert.AreEqual(0f, SwitchboardTurn.Bar(1920f, Fit(1920f, 1536f), w), 0.01f, "5:4 canvas (1920x1536): the plate fills the width");
        Assert.AreEqual(228f, SwitchboardTurn.Bar(1536f, Fit(1920f, 1536f), h), 0.01f, "5:4 canvas: 228 units of wall above and below");
        Assert.AreEqual(0f, SwitchboardTurn.Bar(100f, 0f, w), "no scale, no bar");
    }
}

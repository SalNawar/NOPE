using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// How the UV torch is held (FIX_PLAN TOOLS, BUG-2c; GAME_FEEL_BIBLE C3): its
/// body never covers the patch it lights, seen from the camera; the pool is
/// drawn only on the desk; the grip trails the pointer by at most 8 mm; the
/// revealed marks fluoresce in over 120 ms.
/// </summary>
public class UvTorchHoldTests
{
    /// <summary>The torch as built (uv_torch_model.py, metres): the hold's height and tilt (DeskConfigSO), the lens and the tail cap along the body from the grip, the head's radius, the cone's radius.</summary>
    private const float Height = 0.07f, Tilt = 15f, LensLength = 0.1285f, TailLength = 0.066f, BodyRadius = 0.0245f, ConeRadius = 0.075f;

    private static string Here([CallerFilePath] string here = "") => here;

    /// <summary>A default of DeskConfigSO (read from its source, as the knob the player gets).</summary>
    private static float Knob(string field)
    {
        string src = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "Scripts", "Office", "DeskConfigSO.cs"));
        Match m = Regex.Match(src, field + @" = ([\d.]+)f;");
        Assert.IsTrue(m.Success, field);
        return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>A steep pose a swing or a lift passes through (degrees below the level): the lens end lies over the patch from above.</summary>
    private const float SteepTilt = 40f;

    /// <summary>The farthest the hold may put the patch from the grip (metres): it stays by the hand.</summary>
    private const float MaxReach = 0.35f;

    /// <summary>The reading view's eye over a grip near the mat's middle (DeskViewTuning: 0.8 m from the aim at an 80-degree pitch).</summary>
    private static readonly TorchPoint ReadingEye = new TorchPoint(0f, 0.79f, -0.14f);

    /// <summary>Eyes of the reading view (the desk view; the tools act nowhere else, BoothRules.ToolsLive), the grip at the origin and the beam pointing away along +z: over the grip, behind it, ahead of it and to its side.</summary>
    private static readonly TorchPoint[] Eyes =
    {
        ReadingEye, new TorchPoint(0f, 0.79f, -0.4f), new TorchPoint(0f, 0.79f, 0.2f), new TorchPoint(0.3f, 0.79f, 0f),
    };

    /// <summary>The share of the patch <paramref name="eye"/> sees with the torch held at <paramref name="tilt"/> and <paramref name="yaw"/>, and the patch's distance from the grip.</summary>
    private static float ShareAt(TorchPoint eye, float tilt, float yaw, out float reach)
    {
        double radians = yaw * System.Math.PI / 180.0;
        float dirX = (float)System.Math.Sin(radians), dirZ = (float)System.Math.Cos(radians);
        (float x, float z) = UvCone.Ahead(0f, 0f, dirX, dirZ, Height, tilt);
        reach = (float)System.Math.Sqrt(x * x + z * z);
        var aim = new TorchPoint(x, 0f, z);
        UvTorchHold.Body(new TorchPoint(0f, Height, 0f), aim, TailLength, LensLength, out TorchPoint tail, out TorchPoint lens);
        return UvTorchHold.Unoccluded(eye, tail, lens, BodyRadius, aim, ConeRadius);
    }

    private static TorchAim HoldFor(TorchPoint eye) =>
        UvTorchHold.Hold(eye, 0f, 0f, 0f, Height, 0f, 1f, Tilt, TailLength, LensLength, BodyRadius, ConeRadius);

    [Test]
    public void Unoccluded_ABodyLyingOverThePatch_CoversIt_OneHeldAside_DoesNot()
    {
        var aim = new TorchPoint(0f, 0f, 0f);
        var eye = new TorchPoint(0f, 1f, 0f);
        Assert.Less(UvTorchHold.Unoccluded(eye, new TorchPoint(-0.05f, 0.1f, 0f), new TorchPoint(0.05f, 0.1f, 0f), 0.02f, aim, 0.075f), 0.9f,
                    "a body right across the patch, between it and the eye, hides part of it");
        Assert.AreEqual(1f, UvTorchHold.Unoccluded(eye, new TorchPoint(0.3f, 0.1f, 0f), new TorchPoint(0.2f, 0.1f, 0f), 0.02f, aim, 0.075f), 1e-6f,
                        "a body well to the side hides nothing");
    }

    [Test]
    public void TheBuiltHold_LiesAlongTheDesk_ItsLensClearsTheDesk_AndItsPatchLiesPastTheLens_FromTheReadingView()
    {
        Assert.AreEqual(Height, Knob("uvHoldHeight"), 1e-6f, "the test's hold is the config's");
        Assert.AreEqual(Tilt, Knob("uvHoldTilt"), 1e-6f, "the test's hold is the config's");
        Assert.LessOrEqual(Tilt, UvTorchHold.MaxHeldPitch, "the built hold: a tube along the desk, not standing up on the paper (G4-torch-top-view)");
        Assert.GreaterOrEqual(Height - LensLength * (float)System.Math.Sin(Tilt * System.Math.PI / 180.0), BodyRadius, "the lens end's axis stays a body radius over the desk: the tube never sinks into it");
        Assert.GreaterOrEqual(ShareAt(ReadingEye, Tilt, 0f, out float reach), UvTorchHold.UnoccludedShare, "from above, the built hold lights a patch the body does not cover");
        Assert.Greater(reach - ConeRadius, LensLength * (float)System.Math.Cos(Tilt * System.Math.PI / 180.0), "the lit patch begins past the lens end: the light falls ahead of the torch");
        TorchAim aim = HoldFor(ReadingEye);
        Assert.AreEqual(Tilt, aim.Tilt, 1e-4f, "the reading view keeps the built tilt");
        Assert.AreEqual(0f, aim.Yaw, 1e-4f, "and points straight away");
    }

    [Test]
    public void Hold_ShowsThePatchPastTheBody_FromEveryView_AndKeepsItByTheHand()
    {
        foreach (TorchPoint eye in Eyes)
        {
            TorchAim aim = HoldFor(eye);
            float share = ShareAt(eye, aim.Tilt, aim.Yaw, out float reach);
            string at = $"eye ({eye.X}, {eye.Y}, {eye.Z}): tilt {aim.Tilt}, turn {aim.Yaw}";
            Assert.GreaterOrEqual(share, UvTorchHold.UnoccludedShare, at);
            Assert.AreEqual(share, aim.Unoccluded, 1e-5f, at + ": the share it reports is the one measured");
            Assert.LessOrEqual(reach, MaxReach, at);
            Assert.GreaterOrEqual(aim.Tilt, UvCone.MinTilt, at);
            Assert.LessOrEqual(aim.Tilt, UvCone.MaxTilt, at);
            Assert.LessOrEqual(System.Math.Abs(aim.Yaw), UvTorchHold.MaxYaw, at);
        }
    }

    [Test]
    public void ASwingThroughTheBuiltHold_FromTheReadingView_GoesStraightToTheSolvedAim()
    {
        TorchAim solved = HoldFor(ReadingEye);
        var grip = new TorchPoint(0f, Height, 0f);
        (float x, float z) = UvCone.Ahead(0f, 0f, 0f, 1f, Height, SteepTilt);
        float midSwing = UvTorchHold.Shown(ReadingEye, grip, new TorchPoint(x, 0f, z), TailLength, LensLength, BodyRadius, ConeRadius);
        Assert.AreEqual(ShareAt(ReadingEye, SteepTilt, 0f, out _), midSwing, 1e-5f, "Shown is the drawn pose's share: the body held from the grip toward the lit spot");
        Assert.IsTrue(UvTorchHold.SwingCovers(midSwing, solved.Unoccluded), "a pose on the way through a steep tilt straight ahead shows the lens end over the patch: no swing through it");
        float atSolve = ShareAt(ReadingEye, solved.Tilt, solved.Yaw, out _);
        Assert.IsFalse(UvTorchHold.SwingCovers(atSolve, solved.Unoccluded), "the solved aim itself is kept");
        Assert.IsFalse(UvTorchHold.SwingCovers(0.9f, 0.9f), "an eye no aim clears (the best shows 90%): the drawn pose at that share is not forced to jump");
    }

    [Test]
    public void ALiftThatSwingsTheBodyAcrossThePatch_Covers_TheSolvedHoldDoesNot()
    {
        var eye = new TorchPoint(0f, 1f, 0f);
        var lit = new TorchPoint(0f, 0f, 0f);
        Assert.IsTrue(UvTorchHold.DrawnCovers(eye, new TorchPoint(0f, 0.1f, 0f), new TorchPoint(1f, 0f, 0f), lit, 0.05f, 0.05f, 0.02f, ConeRadius, 1f),
                      "half-way out of a cradle that lays it on its side: the body lies across the patch, so the lift goes straight to the hold");
        Assert.IsFalse(UvTorchHold.DrawnCovers(eye, new TorchPoint(0.25f, 0.1f, 0f), new TorchPoint(-1f, 0f, 0f), lit, 0.05f, 0.05f, 0.02f, ConeRadius, 1f),
                       "a body well to the side of the patch hides nothing");
        foreach (TorchPoint view in Eyes)
        {
            TorchAim solved = HoldFor(view);
            double radians = solved.Yaw * System.Math.PI / 180.0;
            (float x, float z) = UvCone.Ahead(0f, 0f, (float)System.Math.Sin(radians), (float)System.Math.Cos(radians), Height, solved.Tilt);
            var grip = new TorchPoint(0f, Height, 0f);
            float dx = x, dy = -Height, dz = z, length = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            Assert.IsFalse(UvTorchHold.DrawnCovers(view, grip, new TorchPoint(dx / length, dy / length, dz / length), new TorchPoint(x, 0f, z),
                                                   TailLength, LensLength, BodyRadius, ConeRadius, solved.Unoccluded),
                           $"the torch drawn at its solved hold is kept (eye {view.X},{view.Y},{view.Z})");
        }
    }

    [Test]
    public void Hold_KeepsTheBuiltAim_WhenTheEyeAlreadySeesThePatch()
    {
        var eyeBeside = new TorchPoint(0.9f, 0.3f, 0.15f);
        Assert.GreaterOrEqual(ShareAt(eyeBeside, Tilt, 0f, out _), UvTorchHold.TargetShare, "the eye looks at the patch from the side");
        TorchAim aim = HoldFor(eyeBeside);
        Assert.AreEqual(Tilt, aim.Tilt, 1e-4f);
        Assert.AreEqual(0f, aim.Yaw, 1e-4f);
    }

    [Test]
    public void PoolShows_OnlyOnTheDesk()
    {
        Assert.IsTrue(UvTorchHold.PoolShows(0.2f, 0.3f, 0.2f, 0.3f), "a surface hit: the cone's centre is on the desk area");
        Assert.IsFalse(UvTorchHold.PoolShows(0.2f, 0.9f, 0.2f, 0.51f), "a miss: past the desk's far edge there is nothing to light, so no pool floats there");
    }

    [Test]
    public void Follow_TrailsThePointer_ByAtMost8Millimetres()
    {
        (float x, float z) = UvTorchHold.Follow(0f, 0f, 0.3f, 0f, 1f / 60f);
        Assert.AreEqual(0.3f - UvTorchHold.MaxLag, x, 1e-5f, "a fast sweep: the grip is held 8 mm behind");
        Assert.AreEqual(0f, z, 1e-6f);
        (x, _) = UvTorchHold.Follow(0f, 0f, 0.004f, 0f, 1f / 60f);
        Assert.Greater(x, 0f, "a slow move: it eases after the pointer");
        Assert.Less(x, 0.004f);
        (x, _) = UvTorchHold.Follow(0.1f, 0f, 0.1f, 0f, 1f / 60f);
        Assert.AreEqual(0.1f, x, 1e-6f, "at rest under the pointer");
    }

    [Test]
    public void Fluoresce_RisesOver120Milliseconds_AndGoesAtOnce()
    {
        float glow = UvTorchHold.Fluoresce(0f, true, 0.06f, false);
        Assert.AreEqual(0.5f, glow, 1e-4f, "half way after 60 ms");
        glow = UvTorchHold.Fluoresce(glow, true, 0.07f, false);
        Assert.AreEqual(1f, glow, "fully lit by 120 ms");
        Assert.AreEqual(0f, UvTorchHold.Fluoresce(glow, false, 0.01f, false), "switched off: gone at once");
        Assert.AreEqual(1f, UvTorchHold.Fluoresce(0f, true, 0.001f, true), "reduced motion: at once");
    }
}

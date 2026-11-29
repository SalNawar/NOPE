using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// The documents as solid things (D82, Saleh 2026-11-28: "my dude just make
/// real 3d objects"): PaperSolid's slabs are closed and as thick as their
/// knob, the passport's two halves never pass into each other on the hinge,
/// and a thing on a shut passport rests on it by its real height.
/// </summary>
public class PaperSolidTests
{
    private static readonly Rgba White = new Rgba(1f, 1f, 1f, 0f);

    private static SolidMesh Slab(List<(float x, float y)> outline, float depth) =>
        PaperSolid.Slab(outline, depth, (x, y) => (x, y), (x, y) => White, (x, y) => (x, y), White, null, (x, y, z) => White);

    [Test]
    public void ASheet_ACard_AndAPassportsHalves_AreClosed_AndAsThickAsTheirKnob()
    {
        // DeskConfigSO's defaults (paperThickness, cardThickness, bookletThickness)
        float sheet = 0.002f, card = 0.003f, booklet = 0.012f;
        SolidMesh paper = Slab(PaperSolid.Outline(-0.1f, -0.15f, 0.1f, 0.15f, 0f, 0f), sheet);
        SolidMesh rounded = Slab(PaperSolid.Outline(-0.043f, -0.027f, 0.043f, 0.027f, 0.003f, 0.003f), card);
        (SolidMesh back, SolidMesh front) = PaperSolid.Booklet(0.125f, 0.176f, 0f, booklet / 2f, 0.003f, White, White, White, White);
        foreach ((string name, SolidMesh mesh, float knob) in new[] { ("sheet", paper, sheet), ("card", rounded, card), ("back", back, booklet / 2f), ("front", front, booklet / 2f) })
        {
            Assert.IsTrue(PaperSolid.IsClosed(mesh), $"the {name} is one closed solid");
            var box = PaperSolid.Bounds(mesh);
            Assert.GreaterOrEqual(box.max.z - box.min.z, knob - 1e-6f, $"the {name} is at least its knob thick");
        }
        Assert.GreaterOrEqual(booklet, 0.007f, "the shut passport is at least 7 mm (D82)");
    }

    [Test]
    public void AnOpenFace_IsNotClosed()
    {
        SolidMesh paper = Slab(PaperSolid.Outline(-0.1f, -0.15f, 0.1f, 0.15f, 0f, 0f), 0.001f);
        paper.Under.Clear();
        Assert.IsFalse(PaperSolid.IsClosed(paper), "a slab without its bottom has a hole");
    }

    [TestCase(0f)]
    [TestCase(45f)]
    [TestCase(90f)]
    [TestCase(135f)]
    [TestCase(180f)]
    public void ThePassportsFrontHalf_NeverPassesIntoItsBackHalf_OnTheHinge(float turn)
    {
        const float width = 0.125f, height = 0.176f, spine = 0.002f, half = 0.004f;
        (SolidMesh back, SolidMesh front) = PaperSolid.Booklet(width, height, spine, half, 0.003f, White, White, White, White);
        // the hinge turns the front from shut (0) to open (180) about the spine at the top of the back's pages
        var turned = PaperSolid.Bounds(front, turn, spine, 0f);
        Assert.LessOrEqual(PaperSolid.Overlap(turned, PaperSolid.Bounds(back)), 1e-6f, $"at {turn} degrees the halves do not pass into each other");
    }

    [Test]
    public void OpenOnTheMat_BothHalvesLieSideBySide_AtOneHeight_WithTheGutterBetween()
    {
        const float spine = 0f, half = 0.004f;
        (SolidMesh back, SolidMesh front) = PaperSolid.Booklet(0.125f, 0.176f, spine, half, 0.003f, White, White, White, White);
        var open = PaperSolid.Bounds(front, 180f, spine, 0f);
        var lying = PaperSolid.Bounds(back);
        Assert.AreEqual(lying.min.z, open.min.z, 1e-6f, "both pages' faces at one height");
        Assert.AreEqual(lying.max.z, open.max.z, 1e-6f, "both halves equally deep");
        Assert.AreEqual(lying.max.y, open.min.y, 1e-6f, "they meet at the spine: the gutter");
        Assert.AreEqual(-0.088f, lying.min.y, 1e-6f);
        Assert.AreEqual(0.088f, open.max.y, 1e-6f);
    }

    [Test]
    public void AThingOnAShutPassport_RestsOnItsFrontHalf_ByItsRealHeight()
    {
        var thickness = new List<float> { 0.004f, 0.0012f };
        float[] flat = PaperLayers.Lifts(thickness, 0.0002f);
        float[] shut = PaperLayers.Lifts(thickness, 0.0002f, new List<float> { 0.004f, 0f });
        Assert.GreaterOrEqual(shut[1] - 0.0012f, shut[0] + 0.004f, "the sheet's bottom lies over the shut passport's top");
        Assert.Greater(shut[1], flat[1], "the shut half raises what lies on it");
        Assert.AreEqual(flat[0], shut[0], 1e-7f, "the passport itself lies where it did");
    }

    [Test]
    public void ABendingSheet_RingedAndResampled_IsStillOneClosedSolid_WithCornersInsideItsFaces()
    {
        List<(float x, float y)> outline = PaperSolid.Outline(-0.13f, -0.19f, 0.13f, 0.19f, 0.002f, 0.002f);
        SolidMesh sheet = PaperSolid.Slab(outline, 0.0012f, (x, y) => (x, y), (x, y) => White, (x, y) => (x, y), White, null, (x, y, z) => White, 8, 0.015f);
        Assert.IsTrue(PaperSolid.IsClosed(sheet), "the ringed sheet is one closed solid");
        int inside = 0;
        foreach ((float x, float y, float z) p in sheet.Vertices)
            if (System.Math.Abs(p.x) < 0.06f && System.Math.Abs(p.y) > 0.08f && System.Math.Abs(p.y) < 0.15f)
                inside++;
        Assert.Greater(inside, 8, "the faces have corners between the middle and the ends, so a bow curves");
        foreach (List<(float x, float y)> edge in new[] { PaperSolid.Resample(outline, 0.015f) })
            for (int i = 0; i < edge.Count; i++)
            {
                (float ax, float ay) = edge[i];
                (float bx, float by) = edge[(i + 1) % edge.Count];
                Assert.LessOrEqual(System.Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), 0.015f + 1e-6f, "no outline edge is longer than the step");
            }
    }

    [Test]
    public void ThePassportsTurningFrontHalf_Ringed_IsStillOneClosedSolid_WithCornersBetweenHingeAndFreeEdge()
    {
        (SolidMesh back, SolidMesh front) = PaperSolid.Booklet(0.125f, 0.176f, 0f, 0.006f, 0.003f, White, White, White, White, 8, 0.015f);
        Assert.IsTrue(PaperSolid.IsClosed(front), "the ringed front half is one closed solid");
        Assert.IsTrue(PaperSolid.IsClosed(back), "the back half is unchanged and closed");
        int between = 0;
        foreach ((float x, float y, float z) p in front.Vertices)
            if (p.y < -0.02f && p.y > -0.07f && System.Math.Abs(p.x) < 0.04f)
                between++;
        Assert.Greater(between, 4, "the front half has corners between its hinge and its free edge, so the turn's bend curves (paper-flex-2)");
    }
}

using NUnit.Framework;

/// <summary>
/// D66 rule 1 (FolderRoom.Aside): a desk paper under the rulebook folder,
/// as it comes out onto the mat or opens, slides the shorter way along the
/// desk's right or left that clears the folder and stays on the mat. The
/// numbers are the day 1 desk at the 1.8 sizes: the mat 1.43 m wide, the
/// open folder 0.83 m wide, the passport 0.146 by 0.222 m.
/// </summary>
public class FolderRoomTests
{
    private const float Eps = 1e-5f;

    private static readonly (float x, float y, float w, float h) Mat = (0f, 0f, 1.43f, 0.9f);
    private static readonly (float x, float y, float w, float h) OpenFolder = (-0.1f, 0f, 0.83f, 0.42f);

    [Test]
    public void APaperOnTheFoldersRightHalfMovesRightAndClearsIt()
    {
        var passport = (x: 0.2f, y: 0.02f, w: 0.146f, h: 0.222f);
        (float x, float y) = FolderRoom.Aside(passport, OpenFolder, Mat);
        Assert.AreEqual(-0.1f + 0.415f + 0.073f, x, Eps, "its left edge on the folder's right edge");
        Assert.AreEqual(passport.y, y, Eps, "it slides along the desk's right only");
    }

    [Test]
    public void APaperLeftOfTheFoldersMiddleMovesLeftWhenThatIsShorterAndStaysOnTheMat()
    {
        var folder = (x: 0.2f, y: 0f, w: 0.6f, h: 0.42f);
        var passport = (x: -0.05f, y: 0f, w: 0.146f, h: 0.222f);
        (float x, _) = FolderRoom.Aside(passport, folder, Mat);
        Assert.AreEqual(-0.1f - 0.073f, x, Eps, "its right edge on the folder's left edge");
        Assert.GreaterOrEqual(x - 0.073f, -0.715f - Eps, "it stays on the mat");
    }

    [Test]
    public void AShorterMoveThatLeavesTheMatGivesWayToTheOtherSide()
    {
        // left of the folder's middle, but the mat's left edge is too near: it goes right
        var folder = (x: -0.4f, y: 0f, w: 0.6f, h: 0.42f);
        var passport = (x: -0.6f, y: 0f, w: 0.146f, h: 0.222f);
        (float x, _) = FolderRoom.Aside(passport, folder, Mat);
        Assert.AreEqual(-0.1f + 0.073f, x, Eps);
    }

    [Test]
    public void APaperThatDoesNotOverlapDoesNotMove()
    {
        var beside = (x: 0.5f, y: 0f, w: 0.146f, h: 0.222f);
        var behind = (x: -0.1f, y: 0.35f, w: 0.146f, h: 0.222f);
        Assert.AreEqual((0.5f, 0f), FolderRoom.Aside(beside, OpenFolder, Mat));
        Assert.AreEqual((-0.1f, 0.35f), FolderRoom.Aside(behind, OpenFolder, Mat));
    }

    [Test]
    public void WithNoRoomItStopsAtTheMatsEdge()
    {
        var narrow = (x: 0f, y: 0f, w: 0.9f, h: 0.9f);
        var folder = (x: 0f, y: 0f, w: 0.83f, h: 0.42f);
        var passport = (x: 0.1f, y: 0f, w: 0.146f, h: 0.222f);
        (float x, _) = FolderRoom.Aside(passport, folder, narrow);
        Assert.AreEqual(0.45f - 0.073f, x, Eps, "its right edge on the mat's right edge");
    }

    private static float Share((float x, float y, float w, float h) a, (float x, float y, float w, float h) b)
    {
        float ix = System.Math.Min(a.x + a.w / 2f, b.x + b.w / 2f) - System.Math.Max(a.x - a.w / 2f, b.x - b.w / 2f);
        float iy = System.Math.Min(a.y + a.h / 2f, b.y + b.h / 2f) - System.Math.Max(a.y - a.h / 2f, b.y - b.h / 2f);
        return ix <= 0f || iy <= 0f ? 0f : ix * iy / System.Math.Min(a.w * a.h, b.w * b.h);
    }

    private static void AssertFanned((float x, float y, float w, float h)[] papers, (float x, float y, float w, float h) folder)
    {
        var moved = FolderRoom.AsideAll(papers, folder, Mat);
        var rects = new (float x, float y, float w, float h)[papers.Length];
        for (int i = 0; i < papers.Length; i++)
        {
            rects[i] = (moved[i].x, moved[i].y, papers[i].w, papers[i].h);
            Assert.GreaterOrEqual(rects[i].x - rects[i].w / 2f, -0.715f - Eps, "paper " + i + " stays on the mat (left)");
            Assert.LessOrEqual(rects[i].x + rects[i].w / 2f, 0.715f + Eps, "paper " + i + " stays on the mat (right)");
            Assert.AreEqual(0f, Share(rects[i], folder), 1e-4f, "paper " + i + " is clear of the folder");
        }
        for (int i = 0; i < rects.Length; i++)
            for (int j = i + 1; j < rects.Length; j++)
                Assert.LessOrEqual(Share(rects[i], rects[j]), 0.25f, "papers " + i + " and " + j + " overlap by at most 25 percent of the smaller");
    }

    // day 12 sizes at 1.8: passport 0.146 x 0.222, ticket 0.19 x 0.25, card 0.082 x 0.046 (the card is the smallest)
    [Test]
    public void ThreePapersUnderTheFolderFanOutAndNoneLiesOverAnother()
    {
        AssertFanned(new[]
        {
            (x: 0.05f, y: 0.02f, w: 0.146f, h: 0.222f),
            (x: 0.12f, y: 0.0f, w: 0.19f, h: 0.25f),
            (x: 0.2f, y: 0.05f, w: 0.082f, h: 0.046f),
        }, OpenFolder);
    }

    [Test]
    public void FivePapersUnderTheFolderFanOutAndNoneLiesOverAnother()
    {
        // the mat has 0.6 m free beside the folder (0.2 m left, 0.4 m right); these five are 0.6 m wide together, so they fit
        AssertFanned(new[]
        {
            (x: -0.3f, y: 0.0f, w: 0.146f, h: 0.222f),
            (x: -0.1f, y: 0.03f, w: 0.146f, h: 0.222f),
            (x: 0.0f, y: -0.02f, w: 0.146f, h: 0.222f),
            (x: 0.15f, y: 0.0f, w: 0.082f, h: 0.046f),
            (x: 0.3f, y: 0.04f, w: 0.082f, h: 0.046f),
        }, OpenFolder);
    }

    [Test]
    public void WithNoRoomThePapersStayOnTheMatAndLieAsLittleOverEachOtherAsTheMatAllows()
    {
        var narrow = (x: 0f, y: 0f, w: 0.5f, h: 0.9f);
        var folder = (x: 0f, y: 0f, w: 0.3f, h: 0.42f);
        var papers = new[] { (x: 0f, y: 0f, w: 0.146f, h: 0.222f), (x: 0.05f, y: 0f, w: 0.146f, h: 0.222f), (x: -0.05f, y: 0f, w: 0.146f, h: 0.222f) };
        var moved = FolderRoom.AsideAll(papers, folder, narrow);
        for (int i = 0; i < 3; i++)
        {
            Assert.GreaterOrEqual(moved[i].x - 0.073f, -0.25f - Eps);
            Assert.LessOrEqual(moved[i].x + 0.073f, 0.25f + Eps);
        }
    }

    [Test]
    public void TheDay12DeskHasNoRoomForAllThreeSoTheyOverlapAsLittleAsTheMatAllows()
    {
        // measured in Unity (desk_full_rest): the mat 1.43 m, the open folder 0.828 m, papers 0.249, 0.317 and 0.143 m wide: 0.709 m
        // of paper for 0.6 m of free mat, so no split clears every overlap; the best split must beat the greedy pile (63 percent)
        var folder = (x: 0.0573f, y: 0.0698f, w: 0.828f, h: 0.4657f);
        var papers = new[]
        {
            (x: -0.1206f, y: 0.2515f, w: 0.249f, h: 0.320f),
            (x: 0.5417f, y: 0.2508f, w: 0.3168f, h: 0.246f),
            (x: 0.2728f, y: 0.2493f, w: 0.1428f, h: 0.0821f),
        };
        var moved = FolderRoom.AsideAll(papers, folder, Mat);
        float worst = 0f;
        for (int i = 0; i < 3; i++)
        {
            Assert.GreaterOrEqual(moved[i].x - papers[i].w / 2f, -0.715f - Eps, "on the mat");
            Assert.LessOrEqual(moved[i].x + papers[i].w / 2f, 0.715f + Eps, "on the mat");
            for (int j = i + 1; j < 3; j++)
                worst = System.Math.Max(worst, Share((moved[i].x, papers[i].y, papers[i].w, papers[i].h), (moved[j].x, papers[j].y, papers[j].w, papers[j].h)));
        }
        Assert.Less(worst, 0.4f, "the smallest overlap the mat allows");
    }
}

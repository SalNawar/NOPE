using System;
using NUnit.Framework;

/// <summary>
/// paper-flex-2 (documents-20): the passport's front half bends behind its swing by DeskConfigSO.pageTurnBow times
/// BookletFlip.Flex (PaperCover.ShowBend). At the game's 60 frames a second a full open bends it 5 mm or more at the
/// default knob (12 mm), and it lies flat again once open.
/// </summary>
public class PageTurnBowTests
{
    /// <summary>DeskConfigSO.pageTurnBow's default (metres).</summary>
    private const float PageTurnBow = 0.012f;

    [Test]
    public void AnOpeningPassport_AtSixtyFrames_BendsFiveMillimetresOrMore_ThenLiesFlat()
    {
        var flip = new BookletFlip();
        Assert.IsTrue(flip.Open());
        float most = 0f;
        for (int i = 0; i < 60; i++)
        {
            flip.Tick(1f / 60f);
            most = Math.Max(most, Math.Abs(flip.Flex) * PageTurnBow);
        }
        Assert.GreaterOrEqual(most, 0.005f, "the turning pages bend 5 mm or more at the free edge");
        Assert.AreEqual(CoverState.Open, flip.State);
        Assert.AreEqual(0f, flip.Flex, "open at rest, the passport lies stiff and flat");
    }
}

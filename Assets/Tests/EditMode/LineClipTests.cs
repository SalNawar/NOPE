using System.Collections.Generic;
using NUnit.Framework;

/// <summary>The scroll edge never cuts a text line: it moves in past the line it would cut.</summary>
public class LineClipTests
{
    private static readonly List<(float top, float bottom)> Lines = new List<(float, float)> { (100f, 88f), (88f, 76f), (76f, 64f) };

    [Test]
    public void EdgesBetweenLines_NoInset()
    {
        (float top, float bottom) = LineClip.Insets(Lines, 100f, 64f);
        Assert.AreEqual(0f, top);
        Assert.AreEqual(0f, bottom);
    }

    [Test]
    public void BottomEdgeInALine_InsetToItsTop()
    {
        (float top, float bottom) = LineClip.Insets(Lines, 100f, 70f);
        Assert.AreEqual(0f, top);
        Assert.AreEqual(6f, bottom, 0.001f);
    }

    [Test]
    public void TopEdgeInALine_InsetToItsBottom()
    {
        (float top, float bottom) = LineClip.Insets(Lines, 94f, 64f);
        Assert.AreEqual(6f, top, 0.001f);
        Assert.AreEqual(0f, bottom);
    }

    [Test]
    public void EdgeOnABaselineByLessThanTolerance_NoInset()
    {
        (float top, float bottom) = LineClip.Insets(Lines, 100f, 64.3f);
        Assert.AreEqual(0f, bottom);
    }
}

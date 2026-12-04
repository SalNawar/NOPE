using NUnit.Framework;

/// <summary>The QA rig's judge of a let-go (DropTrace; desk-drag-feel R2 and R4, 2026-12-02): a release wholly on the area and clear of keep-outs is legal and must not move; one past the area or over a keep-out may glide, to a legal rest.</summary>
public class DropTraceTests
{
    private static readonly DeskRect Area = new DeskRect(0f, 0f, 1.2f, 0.8f);

    [Test]
    public void DropTrace_JudgesTheReleaseAndTheRest()
    {
        var e = new DropTrace { Footprint = new DeskRect(0f, 0f, 0.2f, 0.3f), Area = Area, RestX = 0f, RestY = 0f };
        Assert.IsTrue(e.ReleaseLegal, "on the area, nothing in the way");
        e.KeepOut.Add(("prop", new DeskRect(0.15f, 0f, 0.2f, 0.2f), true));
        Assert.IsFalse(e.ReleaseLegal, "over a keep-out that blocks");
        e.KeepOut[0] = ("prop", new DeskRect(0.15f, 0f, 0.2f, 0.2f), false);
        Assert.IsTrue(e.ReleaseLegal, "a listed keep-out that does not block counts for nothing");
        e.Footprint = new DeskRect(0f, -0.4f, 0.2f, 0.3f);
        Assert.IsFalse(e.ReleaseLegal, "partly past the area's near edge");
        e.RestY = -0.25f;
        Assert.IsTrue(e.RestLegal, "the glide's rest lies wholly on the area");
    }
}

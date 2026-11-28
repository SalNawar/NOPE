using NUnit.Framework;

/// <summary>The one-shot play rules (SfxVoices): the per-cue gap, a free voice for every new cue, and the cap that drops a new cue instead of cutting a playing one.</summary>
public class SfxVoicesTests
{
    [Test]
    public void SameCueWithinItsGapIsRefusedAndAfterItIsAllowed()
    {
        var book = new SfxVoices(4);
        Assert.IsTrue(book.Allow("a", 1f, 0.08f));
        Assert.IsFalse(book.Allow("a", 1.05f, 0.08f));
        Assert.IsTrue(book.Allow("a", 1.09f, 0.08f));
        Assert.IsTrue(book.Allow("b", 1.09f, 0.08f), "another cue has its own gap");
    }

    [Test]
    public void ARefusedStartDoesNotMoveTheGap()
    {
        var book = new SfxVoices(4);
        book.Allow("a", 1f, 0.08f);
        book.Allow("a", 1.07f, 0.08f);
        Assert.IsTrue(book.Allow("a", 1.081f, 0.08f));
    }

    [Test]
    public void ANewCueNeverTakesAVoiceThatStillPlays()
    {
        var book = new SfxVoices(7);
        int a = book.Take(0f, 4, 1f);
        int b = book.Take(0.1f, 4, 1f);
        int c = book.Take(0.2f, 4, 1f);
        Assert.That(new[] { a, b, c }, Is.Unique);
        Assert.That(new[] { a, b, c }, Has.All.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void AtTheCapTheNewCueIsDroppedAndNothingIsCut()
    {
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Assert.GreaterOrEqual(book.Take(0.01f * i, 4, 1f), 0);
        Assert.AreEqual(-1, book.Take(0.1f, 4, 1f), "a fifth sound is dropped");
    }

    [Test]
    public void AClipPastNinetyPercentNoLongerCountsButItsVoiceStaysTakenUntilItEnds()
    {
        var book = new SfxVoices(5);
        int first = book.Take(0f, 1, 1f);
        Assert.AreEqual(-1, book.Take(0.5f, 1, 1f), "at the cap while the clip sounds");
        int second = book.Take(0.95f, 1, 1f);
        Assert.GreaterOrEqual(second, 0, "its tail does not count against the cap");
        Assert.AreNotEqual(first, second, "its voice still plays the tail");
        Assert.AreEqual(first, book.Take(1.1f, 2, 1f), "the voice is free when the clip ends");
    }

    [Test]
    public void WithNoVoiceLeftTheSoundIsDropped()
    {
        var book = new SfxVoices(2);
        book.Take(0f, 9, 5f);
        book.Take(0f, 9, 5f);
        Assert.AreEqual(-1, book.Take(0.1f, 9, 5f));
    }
}

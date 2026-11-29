using System.Collections.Generic;
using NUnit.Framework;

/// <summary>The Translation Lens's rules (Saleh 2026-10-06): the language lock and the first level come with the lens's day; the further levels are owned in order; what a hover covers; the cheats' grant.</summary>
public class TranslationLensTests
{
    private static readonly string[] Levels = { "lens_word", "lens_sentence", "lens_object" };

    /// <summary>The ramp's lens on day 11 (the three-week progression; and something else on day 1).</summary>
    private static Introductions Ramp() => new Introductions(new (int, IEnumerable<string>)[]
    {
        (1, new[] { Feature.Calendar }),
        (11, new[] { Feature.Lens, Feature.Field(ClueCategory.Employer) }),
    });

    private static System.Func<string, bool> Owning(params string[] ids) => id => System.Array.IndexOf(ids, id) >= 0;

    [Test]
    public void LanguageLocked_FromTheLensDayOn_FreeInWeekOne()
    {
        Introductions ramp = Ramp();
        Assert.IsFalse(TranslationLens.LanguageLocked(1, ramp));
        Assert.IsFalse(TranslationLens.LanguageLocked(10, ramp), "day 10: the player may still switch");
        Assert.IsTrue(TranslationLens.LanguageLocked(11, ramp), "day 11: locked");
        Assert.IsTrue(TranslationLens.LanguageLocked(21, ramp), "and stays locked");
        Assert.AreEqual(11, TranslationLens.LockDay(ramp));
    }

    [Test]
    public void LanguageLocked_Never_WhenNoDayIntroducesTheLens()
    {
        Assert.IsFalse(TranslationLens.LanguageLocked(21, Introductions.None));
        Assert.IsFalse(TranslationLens.LanguageLocked(21, null));
        Assert.AreEqual(0, TranslationLens.LockDay(Introductions.None));
    }

    [Test]
    public void Worn_GlassesOff_ReadNothing_GlassesOn_ReadTheOwnedReach()
    {
        foreach (LensReach owned in new[] { LensReach.None, LensReach.Word, LensReach.Sentence, LensReach.Object })
        {
            Assert.AreEqual(LensReach.None, TranslationLens.Worn(owned, false), $"off: {owned} reads nothing");
            Assert.AreEqual(owned, TranslationLens.Worn(owned, true), $"on: {owned} reads as owned");
        }
    }

    [Test]
    public void Reach_None_BeforeTheLensDay_EvenWithLaterLevelsBought()
    {
        Assert.AreEqual(LensReach.None, TranslationLens.Reach(10, Ramp(), Levels, Owning()));
        Assert.AreEqual(LensReach.None, TranslationLens.Reach(10, Ramp(), Levels, Owning("lens_sentence", "lens_object")),
                        "a level bought early waits for the lens itself");
    }

    [Test]
    public void Reach_Word_IssuedOnTheLensDay()
    {
        Assert.AreEqual(LensReach.Word, TranslationLens.Reach(11, Ramp(), Levels, Owning()));
        Assert.AreEqual(LensReach.Word, TranslationLens.Reach(15, Ramp(), Levels, Owning()));
    }

    [Test]
    public void Reach_GrowsWithEachLevelOwnedInOrder()
    {
        Assert.AreEqual(LensReach.Sentence, TranslationLens.Reach(11, Ramp(), Levels, Owning("lens_sentence")));
        Assert.AreEqual(LensReach.Object, TranslationLens.Reach(11, Ramp(), Levels, Owning("lens_sentence", "lens_object")));
        Assert.AreEqual(LensReach.Word, TranslationLens.Reach(11, Ramp(), Levels, Owning("lens_object")), "Object without Sentence counts for nothing yet");
    }

    [Test]
    public void Reach_OwningTheFirstLevel_WorksBeforeItsDay()
    {
        Assert.AreEqual(LensReach.Word, TranslationLens.Reach(2, Ramp(), Levels, Owning("lens_word")), "a granted lens (the cheats) reads in week 1 too");
        Assert.AreEqual(LensReach.Object, TranslationLens.Reach(2, Ramp(), Levels, Owning("lens_word", "lens_sentence", "lens_object")));
    }

    [Test]
    public void Reach_None_WithoutLevels()
    {
        Assert.AreEqual(LensReach.None, TranslationLens.Reach(12, Ramp(), new string[0], Owning()));
        Assert.AreEqual(LensReach.None, TranslationLens.Reach(12, Ramp(), null, Owning()));
    }

    [Test]
    public void Grant_AddsEachLevelUpToIt_Once()
    {
        var owned = new List<string> { "interview_protocols" };
        Assert.AreEqual(2, TranslationLens.Grant(LensReach.Sentence, owned, Levels));
        CollectionAssert.AreEqual(new[] { "interview_protocols", "lens_word", "lens_sentence" }, owned);
        Assert.AreEqual(1, TranslationLens.Grant(LensReach.Object, owned, Levels));
        Assert.AreEqual(0, TranslationLens.Grant(LensReach.Object, owned, Levels), "nothing twice");
        Assert.AreEqual(0, TranslationLens.Grant(LensReach.None, owned, Levels));
        Assert.AreEqual(LensReach.Object, TranslationLens.Reach(1, Ramp(), Levels, owned.Contains));
    }

    [Test]
    public void Covered_Word_TheHoveredWordOnly()
    {
        var covered = new List<LensWordRef>();
        TranslationLens.Covered(LensReach.Word, false, 0, 1, new[] { 3 }, covered);
        CollectionAssert.AreEqual(new[] { new LensWordRef(0, 1) }, covered);

        TranslationLens.Covered(LensReach.Word, false, 0, -1, new[] { 3 }, covered);
        Assert.IsEmpty(covered, "on the label but between words (a digit, a space): nothing");

        TranslationLens.Covered(LensReach.Word, false, -1, -1, new[] { 3 }, covered);
        Assert.IsEmpty(covered);
    }

    [Test]
    public void Covered_Sentence_EveryWordOfTheHoveredLabel()
    {
        var covered = new List<LensWordRef>();
        TranslationLens.Covered(LensReach.Sentence, false, 0, -1, new[] { 3 }, covered);
        CollectionAssert.AreEqual(new[] { new LensWordRef(0, 0), new LensWordRef(0, 1), new LensWordRef(0, 2) }, covered);

        TranslationLens.Covered(LensReach.Sentence, true, -1, -1, new[] { 3 }, covered);
        Assert.IsEmpty(covered, "over the object but no label: a sentence needs its label");
    }

    [Test]
    public void Covered_Object_EveryWordOfEveryLabel_WhereverThePointerIsOnTheObject()
    {
        var covered = new List<LensWordRef>();
        TranslationLens.Covered(LensReach.Object, true, -1, -1, new[] { 1, 2 }, covered);
        CollectionAssert.AreEqual(new[] { new LensWordRef(0, 0), new LensWordRef(1, 0), new LensWordRef(1, 1) }, covered);

        TranslationLens.Covered(LensReach.Object, false, -1, -1, new[] { 1, 2 }, covered);
        Assert.IsEmpty(covered, "off the object: nothing");

        TranslationLens.Covered(LensReach.None, true, 0, 0, new[] { 1 }, covered);
        Assert.IsEmpty(covered, "no lens");
    }

    [Test]
    public void Problems_ThreeDistinctNamedLevels()
    {
        Assert.IsEmpty(TranslationLens.Problems(new LensRules { levelIds = new List<string>(Levels) }));
        Assert.AreEqual(1, TranslationLens.Problems(new LensRules { levelIds = new List<string> { "a", "b" } }).Count);
        Assert.AreEqual(1, TranslationLens.Problems(new LensRules { levelIds = new List<string> { "a", "a", "b" } }).Count);
        Assert.AreEqual(1, TranslationLens.Problems(new LensRules { levelIds = new List<string> { "a", " ", "b" } }).Count);
        Assert.AreEqual(1, TranslationLens.Problems(null).Count);
    }

    [Test]
    public void Candidate_OnlyTextThePlayerCanSee_AndNeverThePc()
    {
        Assert.IsTrue(TranslationLens.Candidate(false, true, true, 1f), "a paper's word, drawn");
        Assert.IsFalse(TranslationLens.Candidate(true, true, true, 1f), "the PC never shows foreign text (D7): its texts are never candidates, open or closed");
        Assert.IsFalse(TranslationLens.Candidate(false, false, true, 1f), "inactive, or a desk word whose renderer is off");
        Assert.IsFalse(TranslationLens.Candidate(false, true, false, 1f), "on a canvas no camera draws (BUG-52: the closed PC's desktop through its disabled frame camera)");
        Assert.IsFalse(TranslationLens.Candidate(false, true, true, 0f), "faded out to nothing (a hidden panel's canvas group)");
        Assert.IsTrue(TranslationLens.Candidate(false, true, true, 0.2f), "fading in: seen");
    }

    [Test]
    public void RevertSpeed_EveryWordIsBackWithinTheRevertTime()
    {
        Assert.AreEqual(1f, TranslationLens.RevertSpeed(0.15f), "a short word flips back at its own pace");
        Assert.AreEqual(1f, TranslationLens.RevertSpeed(TranslationLens.RevertSeconds));
        float speed = TranslationLens.RevertSpeed(0.6f);
        Assert.AreEqual(0.6f / TranslationLens.RevertSeconds, speed, 1e-5f, "a long label plays its flip back faster");
        Assert.LessOrEqual(0.6f / speed, TranslationLens.RevertSeconds + 1e-6f);
        Assert.AreEqual(1f, TranslationLens.RevertSpeed(0f), "nothing to flip");
    }

    [Test]
    public void Feature_Lens_IsANamedKey()
    {
        Assert.IsTrue(Introductions.IsNamedKey(Feature.Lens));
        Assert.AreEqual("tool:lens", Feature.Lens);
    }
}

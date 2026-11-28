using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// The ending screen's evening edition (FLOW, BUG-56a): the ending's headline
/// and story with the pet's name put in, the closing card set apart, and the
/// pet's fate in Home's own words (never a number).
/// </summary>
public class EveningEditionTests
{
    private static PetContent Words() => new PetContent
    {
        kinds = new List<PetKindContent> { new PetKindContent { kind = PetKind.Dog, word = "dog" } },
        hunger = new List<string> { "{name} is fed.", "{name} is hungry.", "{name} is starving." },
        cold = new List<string> { "{name} is warm.", "{name} is cold." },
        boredom = new List<string> { "{name} is content.", "{name} is bored." },
        sickness = new List<string> { "{name} is healthy.", "{name} is sick." },
        paperWelfare = "ANIMAL WELFARE: inspectors are asking after a {kind} called {name} in Block C."
    };

    private static PetState Biscuit() => new PetState { kind = PetKind.Dog, name = "Biscuit" };

    [Test]
    public void Compose_PrintsTheEndingsHeadlineAndStory_WithThePetsNameIn_AndTheCardSetApart()
    {
        EveningEditionPage page = EveningEdition.Compose("The Temporal Times", "Edition of day 9", "Fired", "The End",
                                                         "You are dismissed. {name} the {kind} waits at home.", "END OF DEMO", Biscuit(), Words(), 3);
        Assert.AreEqual("The Temporal Times", page.Masthead);
        Assert.AreEqual("Edition of day 9", page.Edition);
        Assert.AreEqual("Fired", page.Headline);
        Assert.AreEqual("You are dismissed. Biscuit the dog waits at home.\n\nEND OF DEMO", page.Body);
    }

    [Test]
    public void Compose_ABlankHeadlineTakesTheFallback_AndNoCardAddsNothing()
    {
        EveningEditionPage page = EveningEdition.Compose("M", "E", "  ", "The End", "Story.", "", null, null, 3);
        Assert.AreEqual("The End", page.Headline);
        Assert.AreEqual("Story.", page.Body);
        Assert.AreEqual(string.Empty, page.PetLine, "no pet, no fate line");
    }

    [Test]
    public void PetFate_SaysEachNeedInHomesWords_AtItsLevel()
    {
        PetState pet = Biscuit();
        pet.hunger = 3;
        pet.sickness = 1;
        Assert.AreEqual("Biscuit is starving. Biscuit is warm. Biscuit is content. Biscuit is sick.", EveningEdition.PetFate(pet, Words(), 3));
        StringAssert.DoesNotContain("3", EveningEdition.PetFate(pet, Words(), 3), "never a number");
    }

    /// <summary>A taken pet has no fate line: the Welfare Office's own story tells it, and the paper's line (paperWelfare, "inspectors are asking after a dog called Biscuit") is the warning of a night at the worst, which reads as if the pet were still at home (qa-endings-saves, 2026-11-07).</summary>
    [Test]
    public void PetFate_ATakenPet_SaysNothing_TheStoryTellsIt_AndNoPetSaysNothing()
    {
        PetState pet = Biscuit();
        pet.taken = true;
        pet.hunger = 3;
        pet.welfareNights = 2;
        Assert.AreEqual(string.Empty, EveningEdition.PetFate(pet, Words(), 3), "taken: the Welfare Office's story is the fate");
        Assert.AreEqual(string.Empty, EveningEdition.PetFate(new PetState(), Words(), 3), "never adopted");
        Assert.AreEqual(string.Empty, EveningEdition.PetFate(Biscuit(), null, 3));
    }

    [Test]
    public void Compose_ATakenPet_PrintsTheWelfareStory_AndNoWarningLine()
    {
        PetState pet = Biscuit();
        pet.taken = true;
        EveningEditionPage page = EveningEdition.Compose("M", "Edition of day 4", "The Welfare Office", "The End",
                                                         "{name} the {kind} has been rehomed.", null, pet, Words(), 3);
        Assert.AreEqual("Biscuit the dog has been rehomed.", page.Body);
        Assert.AreEqual(string.Empty, page.PetLine);
    }

    /// <summary>The last day's page is filled from the run's outcomes: one item per factor with its report, two outcome sets give two pages, no em dash (the page was blank: final_1111).</summary>
    [Test]
    public void WorldItems_OnePerOutcome_TwoOutcomeSetsGiveTwoPages()
    {
        var a = new List<OutcomeLine>
        {
            new OutcomeLine("government", "Who runs 2150?", "The Directorate", "It runs by form."),
            new OutcomeLine("future", "What does 2150 run on?", "Credit", "Credit runs it."),
            new OutcomeLine("culture", "Whose culture leads?", "Japan")
        };
        var b = new List<OutcomeLine>
        {
            new OutcomeLine("government", "Who runs 2150?", "Democracy", "An assembly votes."),
            new OutcomeLine("future", "What does 2150 run on?", "Steam", "Steam runs it."),
            new OutcomeLine("culture", "Whose culture leads?", "Brazil")
        };
        Assert.AreEqual(3, EveningEdition.WorldItems(a).Count);
        EveningEditionPage pa = EveningEdition.Compose("M", "E", "H", "F", "", "END", null, null, 3, a);
        EveningEditionPage pb = EveningEdition.Compose("M", "E", "H", "F", "", "END", null, null, 3, b);
        StringAssert.Contains("The Directorate. It runs by form.", pa.Body);
        StringAssert.EndsWith("END", pa.Body);
        Assert.AreNotEqual(pa.Body, pb.Body);
        StringAssert.DoesNotContain(((char)0x2014).ToString(), pa.Body);
        Assert.AreEqual(0, EveningEdition.WorldItems(null).Count);
    }

    /// <summary>A run that ended early (fired, bankrupt, welfare) tells its own record: three items from its day, cases, citations, detentions and wallet; two runs give two pages for each ending, no em dash.</summary>
    [Test]
    public void RunItems_TwoRunsGiveTwoPages_ForEveryEarlyEnding()
    {
        System.Func<string, object[], string> format = (key, args) => key + ":" + string.Join(",", args);
        List<string> a = EveningEdition.RunItems(3, 9, 2, 1, 40, 0, true, "credits", format);
        List<string> b = EveningEdition.RunItems(7, 31, 5, 0, -120, 0, true, "credits", format);
        Assert.AreEqual(3, a.Count);
        foreach (string headline in new[] { "Fired", "A Fresh Start", "Welfare Office" })
        {
            EveningEditionPage pa = EveningEdition.Compose("M", "E", headline, "F", "Story.", "", null, null, 3, null, a);
            EveningEditionPage pb = EveningEdition.Compose("M", "E", headline, "F", "Story.", "", null, null, 3, null, b);
            Assert.AreNotEqual(pa.Body, pb.Body, headline);
            StringAssert.Contains(EveningEdition.CasesKey + ":9,2,1", pa.Body);
            StringAssert.Contains(EveningEdition.WalletKey + ":-120,credits", pb.Body);
            StringAssert.DoesNotContain(((char)0x2014).ToString(), pa.Body);
        }
        EveningEditionPage last = EveningEdition.Compose("M", "E", "H", "F", "", "END", null, null, 3, null, null);
        Assert.AreEqual("END", last.Body);
    }

    /// <summary>An ending at the shift close prints the ledger's "Wallet after bills" (fired: 58 held, 58 bills, 0); an ending after the night prints the wallet as it is, the bills already charged (welfare -89, bankrupt -105; sweep 2 line 11).</summary>
    [Test]
    public void RunItems_WalletSubtractsBillsAtTheShiftCloseOnly()
    {
        System.Func<string, object[], string> format = (key, args) => key + ":" + string.Join(",", args);
        Assert.AreEqual(EveningEdition.WalletKey + ":0,credits", EveningEdition.RunItems(4, 6, 1, 0, 58, 58, true, "credits", format)[2], "fired, at the shift close");
        Assert.AreEqual(EveningEdition.WalletKey + ":-89,credits", EveningEdition.RunItems(4, 6, 1, 0, -89, 31, false, "credits", format)[2], "welfare, after the night");
        Assert.AreEqual(EveningEdition.WalletKey + ":-105,credits", EveningEdition.RunItems(1, 2, 0, 0, -105, 30, false, "credits", format)[2], "bankrupt, after the night");
    }
}

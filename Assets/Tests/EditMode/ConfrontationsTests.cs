using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// The wording every confront test shares: the ten base prompts (one per
/// proof and statement kind), a category row for the account, and the
/// default replies (a base per outcome, a panic Explain, a forged Crack).
/// </summary>
public static class ConfrontFixture
{
    /// <summary>A sound interview.confront.</summary>
    public static ConfrontWording Wording()
    {
        var w = new ConfrontWording { informLabel = "Tell them >", entryLabel = "{category}: {value}?" };
        int n = 0;
        foreach ((DiscrepancyProof proof, EvidenceKind source) in Confrontations.Kinds)
        {
            n++;
            string first = source == EvidenceKind.DocumentField ? "Your {document} says {value}." : source == EvidenceKind.Answer ? "You told me {value}." : "You're wearing {value}.";
            string then = proof == DiscrepancyProof.CrossMismatch ? "Your {otherDocument} says {other}."
                        : proof == DiscrepancyProof.ForeignOrigin ? "That belongs to {other}."
                        : proof == DiscrepancyProof.RecordMismatch ? "Your record says {other}."
                        : "The book for {place} says {other}.";
            w.prompts.Add(new ConfrontPrompt { proof = proof, source = source, line = new LineText($"interview.confront.prompts.{n}", first), then = new LineText($"interview.confront.prompts.{n}.then", then) });
        }
        w.prompts.Add(new ConfrontPrompt
        {
            proof = DiscrepancyProof.RecordMismatch, source = EvidenceKind.DocumentField, category = "AccountStatus",
            line = new LineText("interview.confront.prompts.account", "Your {document} says {value}."), then = new LineText("interview.confront.prompts.account.then", "Your account says {other}.")
        });
        w.replies.Add(Reply("Oh! A clerical slip.", ConfrontOutcome.Explain));
        w.replies.Add(Reply("The costume desk gave me {value}.", ConfrontOutcome.Explain, reason: "panic"));
        w.replies.Add(Reply("All right. It's {other}.", ConfrontOutcome.Crack));
        w.replies.Add(Reply("Fine. I changed it.", ConfrontOutcome.Crack, reason: "forged"));
        w.replies.Add(Reply("It's {value}. I insist.", ConfrontOutcome.DoubleDown));
        return w;
    }

    /// <summary>A reply row (a default: no voice) of <paramref name="outcome"/>.</summary>
    public static VoiceLine Reply(string text, ConfrontOutcome outcome, string personality = null, string premade = null, string reason = null, string lie = null) => new VoiceLine
    {
        personality = personality ?? string.Empty,
        premade = premade ?? string.Empty,
        outcome = outcome,
        reason = reason ?? string.Empty,
        lie = lie ?? string.Empty,
        line = new LineText("reply", text)
    };
}

/// <summary>
/// Wave 5, Papers, Please lesson 3: a logged difference becomes a question
/// on the traveller wheel about exactly it, the same verb for everyone; the
/// honest explain, a liar cracks or doubles down in their personality's voice.
/// </summary>
public class ConfrontationsTests
{
    private static Discrepancy Record(string stated = "Premium", string recorded = "Economy", int paper = 0) => new Discrepancy
    {
        category = ClueCategory.AccountStatus, documentValue = stated, expectedValue = recorded,
        provedBy = DiscrepancyProof.RecordMismatch, source = EvidenceKind.DocumentField, statementDocument = paper
    };

    private static InterviewLines Lines()
    {
        var lines = new InterviewLines { backLabel = "< Back", menuCapacity = 9, confront = ConfrontFixture.Wording() };
        lines.voices.confront.Add(ConfrontFixture.Reply("Fine. {other}. Happy?", ConfrontOutcome.Crack, personality: "curt"));
        lines.voices.confront.Add(ConfrontFixture.Reply("It says {value}. Read it again.", ConfrontOutcome.DoubleDown, personality: "curt"));
        lines.voices.confront.Add(ConfrontFixture.Reply("Clerical error. Not mine.", ConfrontOutcome.Explain, personality: "curt"));
        lines.voices.confront.Add(ConfrontFixture.Reply("{value}, darling.", ConfrontOutcome.DoubleDown, premade: "ada"));
        return lines;
    }

    private static InterviewCase Case(string personality = "curt", string premade = null) => new InterviewCase
    {
        kind = TravellerKind.RichTourist,
        claimPlace = "Periclean Athens (Ancient)",
        claimedEraId = "ancient",
        documents = new[] { new CaseDocument { name = "Leisure Departure Visa" }, new CaseDocument { name = "Departure Manifest" } },
        voice = new Voice(personality, premade, 77)
    };

    [Test]
    public void IsChoiceId_IsTrueForADifferenceEntryOnly()
    {
        Assert.IsTrue(Confrontations.IsChoiceId(Confrontations.ChoiceId(ClueCategory.Destination)), "a difference's entry: its long value wraps on the wheel");
        Assert.IsFalse(Confrontations.IsChoiceId(InterviewScript.InformNodeId), "the hub's tell entry is not a difference");
        Assert.IsFalse(Confrontations.IsChoiceId(null));
    }

    [Test]
    public void EntryLabel_NoCategoryEverShowsARawKey_AValueThatIsNoTextGivesThePlainLabel()
    {
        const string plain = "The photo does not match";
        foreach (ClueCategory category in System.Enum.GetValues(typeof(ClueCategory)))
        {
            // The value as the paper prints it: a photo prints a look key (only a photo does), a missing value its placeholder, anything else a word.
            foreach ((string value, bool reads) in new[] { ("Premium", true), (category == ClueCategory.Photo ? "M/SKIN4/FACE-C/GREY" : "Premium 2", category != ClueCategory.Photo), (category + ":none", false), ("", false) })
            {
                var d = new Discrepancy { category = category, documentValue = value, expectedValue = "x", provedBy = DiscrepancyProof.ClaimMismatch, source = EvidenceKind.DocumentField, statementDocument = 0 };
                bool expected = reads && category != ClueCategory.Photo;
                DialogChoice q = InterviewScript.Confront(Lines(), Case(), d, "WORD", ConfrontOutcome.Crack, Faults.Forged, null, plain);
                Assert.AreEqual(expected, Confrontations.ValueReads(d), category + " " + value);
                Assert.AreEqual(expected ? "WORD: " + value + "?" : plain, q.Label, category + " " + value);
                Assert.IsFalse(q.Label.Contains("/") || q.Label.Contains(category + ":"), "no key path or code id in " + q.Label);
                Assert.IsFalse(q.Lines.Any(l => l.Text.Contains("/") || l.Text.Contains(category + ":")), "the desk and the traveller say no raw key either: " + string.Join(" / ", q.Lines.Select(l => l.Text)));
            }
        }
        Assert.AreEqual("WORD", Confrontations.EntryLabel(ConfrontFixture.Wording(), new Discrepancy { category = ClueCategory.Photo, documentValue = "M/SKIN4" }, Confrontations.Fills(new Discrepancy(), "WORD", null, null, null), null),
                        "no plain label given: the category word, never the key");
    }

    // ---- the outcome ----

    [Test]
    public void Outcome_TheHonestExplain_APremadeDoublesDown_OnceCrackedAlwaysCracked()
    {
        Assert.AreEqual(ConfrontOutcome.Explain, Confrontations.Outcome(ReactionIntent.Honest, false, 1f, 5, ClueCategory.Culture, true), "a costume error does not know: it explains");
        Assert.AreEqual(ConfrontOutcome.DoubleDown, Confrontations.Outcome(ReactionIntent.Lying, true, 1f, 5, ClueCategory.Currency, true), "a story beat never confesses (days 7-15 B7)");
        Assert.AreEqual(ConfrontOutcome.Crack, Confrontations.Outcome(ReactionIntent.Lying, false, 0f, 5, ClueCategory.Currency, true), "a liar who cracked once cracks again");
        Assert.AreEqual(ConfrontOutcome.Crack, Confrontations.Outcome(ReactionIntent.Lying, false, 1f, 5, ClueCategory.Currency, false));
        Assert.AreEqual(ConfrontOutcome.DoubleDown, Confrontations.Outcome(ReactionIntent.Lying, false, 0f, 5, ClueCategory.Currency, false));
    }

    [Test]
    public void Outcome_IsAValueOfTheDialogSeedAndTheCategory_NeverADraw()
    {
        int cracks = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            ConfrontOutcome a = Confrontations.Outcome(ReactionIntent.Lying, false, 0.5f, seed, ClueCategory.Currency, false);
            Assert.AreEqual(a, Confrontations.Outcome(ReactionIntent.Lying, false, 0.5f, seed, ClueCategory.Currency, false), "the same traveller answers the same");
            cracks += a == ConfrontOutcome.Crack ? 1 : 0;
        }
        Assert.That(cracks, Is.InRange(150, 250), "a confess chance of 0.5 cracks about half the liars");
        Assert.IsTrue(Enumerable.Range(0, 50).Any(s => Confrontations.Outcome(ReactionIntent.Lying, false, 0.5f, s, ClueCategory.Currency, false)
                                                    != Confrontations.Outcome(ReactionIntent.Lying, false, 0.5f, s, ClueCategory.Technology, false)), "each difference its own value");
    }

    // ---- the prompt ----

    [Test]
    public void Prompt_ByProofAndStatement_ACategoryRowFirst_ACrossProofIsPapers()
    {
        ConfrontWording w = ConfrontFixture.Wording();
        Assert.AreEqual("Your account says {other}.", Confrontations.Prompt(w.prompts, Record()).then.text, "the category's row before the base one");
        Discrepancy wage = Record();
        wage.category = ClueCategory.Wage;
        Assert.AreEqual("Your record says {other}.", Confrontations.Prompt(w.prompts, wage).then.text, "another category: the base row");
        var said = new Discrepancy { category = ClueCategory.Currency, provedBy = DiscrepancyProof.ForeignOrigin, source = EvidenceKind.Answer };
        Assert.AreEqual("You told me {value}.", Confrontations.Prompt(w.prompts, said).line.text);
        var cross = new Discrepancy { category = ClueCategory.TransponderClass, provedBy = DiscrepancyProof.CrossMismatch, source = EvidenceKind.Answer };
        Assert.AreEqual("Your {otherDocument} says {other}.", Confrontations.Prompt(w.prompts, cross).then.text, "a cross proof is two papers whatever its source says");
        Assert.IsNull(Confrontations.Prompt(new List<ConfrontPrompt>(), said));
        Assert.IsNull(Confrontations.Prompt(w.prompts, null));
    }

    [Test]
    public void Askable_EveryKind_NotAPhotoAgainstTheFace_NotNull()
    {
        foreach ((DiscrepancyProof proof, EvidenceKind source) in Confrontations.Kinds)
            Assert.IsTrue(Confrontations.Askable(new Discrepancy { category = ClueCategory.Currency, provedBy = proof, source = source }), $"{proof} · {source}");
        Assert.IsTrue(Confrontations.Askable(new Discrepancy { category = ClueCategory.TransponderClass, provedBy = DiscrepancyProof.CrossMismatch, source = EvidenceKind.Answer }),
                      "a cross proof is two papers whatever its source says");
        Assert.IsFalse(Confrontations.Askable(new Discrepancy { category = ClueCategory.Photo, provedBy = DiscrepancyProof.PersonMismatch, source = EvidenceKind.DocumentField }),
                       "a photo against the face has no question (D8)");
        Assert.IsFalse(Confrontations.Askable(null));
    }

    [Test]
    public void Problems_ASoundWording_None_AndEachRuleNamed()
    {
        CollectionAssert.IsEmpty(Confrontations.Problems(ConfrontFixture.Wording()));
        StringAssert.Contains("interview.confront is missing", Confrontations.Problems(null).Single());

        ConfrontWording w = ConfrontFixture.Wording();
        w.entryLabel = "{place}?";
        w.prompts.RemoveAll(p => p.proof == DiscrepancyProof.CrossMismatch);
        w.prompts.Add(new ConfrontPrompt { proof = DiscrepancyProof.ClaimMismatch, source = EvidenceKind.Answer, category = "Nonsense", line = new LineText("x", "You said {value} to {document}. {weird}") });
        w.prompts.Add(new ConfrontPrompt { proof = DiscrepancyProof.CrossMismatch, source = EvidenceKind.Answer, line = new LineText("y", "{value} {other}") });
        w.prompts.Add(new ConfrontPrompt { proof = DiscrepancyProof.RecordMismatch, source = EvidenceKind.DocumentField, line = new LineText("z", "{value} and {otherDocument}"), then = new LineText("z2", "{other}") });
        string problems = string.Join("\n", Confrontations.Problems(w));
        StringAssert.Contains("interview.confront.entryLabel holds {place}", problems);
        StringAssert.Contains("has no base row for CrossMismatch · DocumentField", problems);
        StringAssert.Contains("names the category 'Nonsense'", problems);
        StringAssert.Contains("must hold {other}", problems);
        StringAssert.Contains("holds the unknown token {weird}", problems);
        StringAssert.Contains("holds {document}, but a statement that was said is on no paper", problems);
        StringAssert.Contains("is for CrossMismatch · Answer, which no logged difference is", problems);
        StringAssert.Contains("holds {otherDocument}, which only a cross proof", problems);
    }

    // ---- the question on the wheel ----

    [Test]
    public void Confront_TheDeskNamesExactlyTheDifference_TheTravellerAnswersInTheirVoice()
    {
        DialogChoice q = InterviewScript.Confront(Lines(), Case(), Record(), "VISA CLASS", ConfrontOutcome.Crack, Faults.Forged, LieKind.PoorPosingAsRich);
        Assert.AreEqual("confront:AccountStatus", q.Id);
        Assert.AreEqual("VISA CLASS: Premium?", q.Label);
        Assert.AreEqual(DialogChoiceKind.Question, q.Kind);
        Assert.IsTrue(q.OneShot);
        CollectionAssert.AreEqual(new[] { "Your Leisure Departure Visa says Premium.", "Your account says Economy.", "Fine. Economy. Happy?" }, q.Lines.Select(l => l.Text).ToArray());
        CollectionAssert.AreEqual(new[] { DialogSpeaker.Desk, DialogSpeaker.Desk, DialogSpeaker.Traveller }, q.Lines.Select(l => l.Speaker).ToArray());
        Assert.IsFalse(q.Lines.Any(l => l.IsAnswer), "an answer to a question about a difference is never evidence");

        Assert.AreEqual("It says Premium. Read it again.", InterviewScript.Confront(Lines(), Case(), Record(), "VISA CLASS", ConfrontOutcome.DoubleDown, Faults.Forged, null).Lines[2].Text);
        Assert.AreEqual("Premium, darling.", InterviewScript.Confront(Lines(), Case(null, "ada"), Record(), "VISA CLASS", ConfrontOutcome.DoubleDown, Faults.Forged, null).Lines[2].Text, "a premade speaks its own row");
        Assert.AreEqual("Fine. I changed it.", InterviewScript.Confront(Lines(), Case("glum"), Record(), "VISA CLASS", ConfrontOutcome.Crack, Faults.Forged, null).Lines[2].Text,
                        "no row of their own: the default of their fault reason before the base one");
        Assert.AreEqual("The costume desk gave me top hat.", InterviewScript.Confront(Lines(), Case("glum"), new Discrepancy
        {
            category = ClueCategory.Culture, documentValue = "top hat", expectedValue = "chiton", provedBy = DiscrepancyProof.ClaimMismatch, source = EvidenceKind.Appearance
        }, "DRESS", ConfrontOutcome.Explain, CostumeErrors.FaultReason, null).Lines[2].Text, "an honest costume error explains the slip");
    }

    [Test]
    public void Confront_ACrossProofNamesBothPapers_NoPromptNoQuestion()
    {
        var cross = new Discrepancy
        {
            category = ClueCategory.TransponderClass, documentValue = "Premium", expectedValue = "Economy",
            provedBy = DiscrepancyProof.CrossMismatch, source = EvidenceKind.DocumentField, statementDocument = 0, otherDocument = 1
        };
        DialogChoice q = InterviewScript.Confront(Lines(), Case(), cross, "TRANSPONDER CLASS", ConfrontOutcome.DoubleDown, Faults.Forged, null);
        CollectionAssert.AreEqual(new[] { "Your Leisure Departure Visa says Premium.", "Your Departure Manifest says Economy." }, q.Lines.Take(2).Select(l => l.Text).ToArray());

        InterviewLines bare = Lines();
        bare.confront.prompts.Clear();
        Assert.IsNull(InterviewScript.Confront(bare, Case(), cross, "X", ConfrontOutcome.Crack, Faults.Forged, null));
    }

    [Test]
    public void Confront_ASentenceNamesThePapersInEnglish_WhileTheirLabelsAreTranslated()
    {
        // Saleh 2026-10-16: content sentences stay English, only labels translate ("Your Ταξιδιωτικό διαβατήριο πολίτη says" mixed them).
        InterviewCase c = Case();
        c.documents = new[]
        {
            new CaseDocument { name = "Θεώρηση αναχώρησης", englishName = "Leisure Departure Visa" },
            new CaseDocument { name = "Δηλωτικό αναχώρησης", englishName = "Departure Manifest" }
        };
        var cross = new Discrepancy
        {
            category = ClueCategory.TransponderClass, documentValue = "Premium", expectedValue = "Economy",
            provedBy = DiscrepancyProof.CrossMismatch, source = EvidenceKind.DocumentField, statementDocument = 0, otherDocument = 1
        };
        DialogChoice q = InterviewScript.Confront(Lines(), c, cross, "TRANSPONDER CLASS", ConfrontOutcome.DoubleDown, Faults.Forged, null);
        CollectionAssert.AreEqual(new[] { "Your Leisure Departure Visa says Premium.", "Your Departure Manifest says Economy." }, q.Lines.Take(2).Select(l => l.Text).ToArray());
        Assert.AreEqual("Θεώρηση αναχώρησης", new CaseDocument { name = "Θεώρηση αναχώρησης" }.SentenceName, "no English name: the display name");
    }

    [Test]
    public void AddConfront_TheHubOffersToTell_NewestFirst_AtMostThree_OnlyWhileADifferenceIsLeft()
    {
        InterviewLines lines = Lines();
        var graph = new DialogGraph(InterviewScript.HubNodeId);
        graph.Add(new DialogNode { Id = InterviewScript.HubNodeId });
        var runner = new DialogRunner(graph, null);
        CollectionAssert.IsEmpty(runner.Choices, "no difference logged: no entry");

        DialogChoice first = InterviewScript.Confront(lines, Case(), Record(), "VISA CLASS", ConfrontOutcome.Crack, Faults.Forged, null);
        Assert.IsTrue(InterviewScript.AddConfront(graph, lines, first, 9));
        Assert.IsFalse(InterviewScript.AddConfront(graph, lines, first, 9), "one question per difference");
        CollectionAssert.AreEqual(new[] { InterviewScript.InformNodeId }, runner.Choices.Select(c => c.Id).ToArray(), "the tell entry joins the hub with the first difference");
        Assert.AreEqual("Tell them >", runner.Choices[0].Label);

        runner.Choose(InterviewScript.InformNodeId);
        CollectionAssert.AreEqual(new[] { "back", "confront:AccountStatus" }, runner.Choices.Select(c => c.Id).ToArray());
        runner.Choose("confront:AccountStatus");
        CollectionAssert.AreEqual(new[] { "Your Leisure Departure Visa says Premium.", "Your account says Economy.", "Fine. Economy. Happy?" }, runner.Transcript.Select(l => l.Text).ToArray());
        runner.Choose("back");
        CollectionAssert.IsEmpty(runner.Choices, "every difference told: the entry is gone");

        Discrepancy Of(ClueCategory c) => new Discrepancy { category = c, documentValue = "a", expectedValue = "b", provedBy = DiscrepancyProof.ClaimMismatch, source = EvidenceKind.Answer };
        foreach (ClueCategory c in new[] { ClueCategory.Culture, ClueCategory.Technology, ClueCategory.Currency })
            Assert.IsTrue(InterviewScript.AddConfront(graph, lines, InterviewScript.Confront(lines, Case(), Of(c), "X", ConfrontOutcome.Crack, Faults.Disguised, null), 9));
        CollectionAssert.AreEqual(new[] { InterviewScript.InformNodeId }, runner.Choices.Select(c => c.Id).ToArray(), "a new difference: the entry is back");
        runner.Choose(InterviewScript.InformNodeId);
        CollectionAssert.AreEqual(new[] { "back", "confront:Currency", "confront:Technology", "confront:Culture" }, runner.Choices.Select(c => c.Id).ToArray(),
                                  "the newest first, three shown (the first, told already, left)");

        var fresh = new DialogGraph(InterviewScript.HubNodeId);
        var full = new DialogNode { Id = InterviewScript.HubNodeId };
        for (int i = 0; i < 3; i++)
            full.Choices.Add(new DialogChoice { Id = "h" + i });
        fresh.Add(full);
        Assert.IsFalse(InterviewScript.AddConfront(fresh, lines, first, 3), "a full hub (three at a capacity of 3) takes no tell entry");
        Assert.IsFalse(InterviewScript.AddConfront(null, lines, first, 9));
        Assert.IsFalse(InterviewScript.AddConfront(graph, lines, null, 9));
    }

    // ---- the voice ----

    [Test]
    public void VoicesConfront_ByOutcome_AReasonOrLieScoresFour_ElseTheDefaults()
    {
        InterviewLines lines = Lines();
        lines.voices.confront.Add(ConfrontFixture.Reply("Curt, forged and cracking.", ConfrontOutcome.Crack, personality: "curt", reason: Faults.Forged));
        lines.voices.confront.Add(ConfrontFixture.Reply("Curt, a smuggler cracking.", ConfrontOutcome.Crack, personality: "curt", lie: nameof(LieKind.Smuggling)));
        var context = new VoiceContext(TravellerKind.RichTourist, "ancient");
        var curt = new Voice("curt", null, 3);
        Assert.AreEqual("Curt, forged and cracking.", Voices.Confront(lines, curt, context, ConfrontOutcome.Crack, Faults.Forged, LieKind.PoorPosingAsRich, ClueCategory.AccountStatus).text);
        Assert.AreEqual("Curt, a smuggler cracking.", Voices.Confront(lines, curt, context, ConfrontOutcome.Crack, Faults.Smuggled, LieKind.Smuggling, ClueCategory.Currency).text);
        Assert.AreEqual("Fine. {other}. Happy?", Voices.Confront(lines, curt, context, ConfrontOutcome.Crack, Faults.Disguised, LieKind.FalseOrigin, ClueCategory.Currency).text, "another reason: the base row");
        Assert.AreEqual("Oh! A clerical slip.", Voices.Confront(lines, Voice.None, context, ConfrontOutcome.Explain, string.Empty, null, ClueCategory.Culture).text, "no voice: the defaults");
        Assert.IsNull(Voices.Confront(new InterviewLines(), curt, context, ConfrontOutcome.Crack, Faults.Forged, null, ClueCategory.Currency));
    }

    [Test]
    public void About_AFindingTheWorkbenchLogged_RaisesItsProvedDeviation_OnlyForADifference()
    {
        Discrepancy proof = Record();
        Finding Logged(FindingKind kind, Discrepancy deviation) => new Finding(kind, "a", "b", "Visa", "Premium", "Citizen record", "Economy", "Visa class", deviation);

        Assert.AreSame(proof, Confrontations.About(Logged(FindingKind.Differs, proof)), "a proof logged as evidence raises its question");
        Assert.AreSame(proof, Confrontations.About(Logged(FindingKind.Elsewhere, proof)), "a foreign-origin proof too");
        Assert.IsTrue(Logged(FindingKind.Differs, proof).Proof, "the finding reads as evidence");
        Assert.IsNull(Confrontations.About(Logged(FindingKind.Differs, null)), "a difference that proves nothing (an answer against a paper): no deviation, no question");
        Assert.IsNull(Confrontations.About(Logged(FindingKind.RuleBroken, null)), "a broken rule is the rule's to decide");
        Assert.IsNull(Confrontations.About(Logged(FindingKind.Expired, null)), "a date the calendar fails");
        Assert.IsNull(Confrontations.About(Logged(FindingKind.Match, null)), "a match");
        Assert.IsNull(Confrontations.About(null));
    }
}

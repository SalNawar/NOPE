#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Linq;

/// <summary>
/// The proof-flag op (audit item gameplay-progression-58): <c>proofFlags</c> compares, on the open Lens case screen, two papers that disagree
/// (one value a liar's tell), then a spoken answer against a paper, through the board's own pair path (CompareController.Select, then MatchBoard's
/// DiscrepancyLog.Prove and Record). It asserts <c>proofflags.&lt;name&gt;</c>: exactly one logged finding is a CROSS proof (shade Proof), and the
/// answer against a paper is a hint (shade Hint, no deviation), so the proofs logged number one.
/// </summary>
public static class ProofFlagOps
{
    private const string Owner = "gameplay-progression-58";

    /// <summary>Registers the op before the first scene loads (and on every editor domain load, so the edit-mode scenario test knows it).</summary>
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("proofFlags", Flags);

    private static ComparePick Paper(string key, ClueCategory category, string value, bool tell, int document) =>
        new ComparePick(key, "Paper " + document + " · " + category, value, CompareEvidence.FromDocumentField(new DocumentField { category = category, value = value, isAnachronism = tell }, document));

    private static IEnumerator Flags(QaRunner runner, QaStep s)
    {
        MatchBoard board = QaGame.Find<InvestigationApp>()?.Board;
        var compare = board == null ? null : QaGame.Field(board, "compare") as CompareController;
        if (compare == null)
        {
            runner.Assert("proofflags." + QaRunner.Safe(s.name), Owner, false, "no board", "the Lens case screen is not open");
            yield break;
        }
        string[] keys = { "qa.proof.a", "qa.proof.b", "qa.proof.say" };
        ComparePick paper0 = Paper(keys[0], ClueCategory.Currency, "Deben", false, 0);
        ComparePick paper1 = Paper(keys[1], ClueCategory.Currency, "Denarius", true, 1);
        var answer = new ComparePick(keys[2], "Said · Currency", "Denarius", CompareEvidence.ForAnswer(ClueCategory.Currency, "Denarius", true));
        compare.Select(paper0, null);
        compare.Select(paper1, null);
        yield return QaGame.Frames(3);
        compare.Clear();
        compare.Select(paper0, null);
        compare.Select(answer, null);
        yield return QaGame.Frames(3);
        var mine = board.Log.Items.Where(f => keys.Contains(f.KeyA)).ToList();
        int cross = mine.Count(f => f.Deviation != null && f.Deviation.provedBy == DiscrepancyProof.CrossMismatch && FindingShades.Of(f.Kind, f.Proof) == FindingShade.Proof);
        int hints = mine.Count(f => !f.Proof && FindingShades.Of(f.Kind, f.Proof) == FindingShade.Hint);
        int proofs = mine.Count(f => f.Proof);
        bool ok = cross == 1 && hints == 1 && proofs == 1;
        runner.Assert("proofflags." + QaRunner.Safe(s.name), Owner, ok, $"cross proofs {cross}, hints {hints}, proofs {proofs}",
            "two papers that disagree log one CROSS proof; a spoken answer against a paper logs a hint and no proof");
    }
}
#endif

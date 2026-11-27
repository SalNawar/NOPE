#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using UnityEngine;

/// <summary>
/// The QA op <c>setDestination</c> (paper-details, 2026-11-28): sets the printed destination of the case at the desk to
/// <c>text</c> (CaseInstance.originLabel and every Destination field of its documents), so a scenario can render the longest
/// destination name of the data. Run it after <c>sign</c>, before the traveller hands the papers over.
/// </summary>
public static class DestinationOps
{
    private const string Owner = "PAPER-DETAILS";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("setDestination", SetDestination);

    private static IEnumerator SetDestination(QaRunner runner, QaStep step)
    {
        yield return QaGame.Until(() => GameManager.Current != null && GameManager.Current.ActiveCase != null, 20f, "an active case");
        CaseInstance inst = GameManager.Current != null ? GameManager.Current.ActiveCase : null;
        if (inst == null || string.IsNullOrEmpty(step.text))
        {
            runner.Assert("setDestination", Owner, false, "no case or no text", "setDestination needs an active case and the destination in text.");
            yield break;
        }
        inst.originLabel = step.text;
        int set = 0;
        foreach (DocumentInstance d in inst.documents)
            foreach (DocumentField f in d.fields)
                if (f.category == ClueCategory.Destination)
                {
                    f.value = step.text;
                    set++;
                }
        runner.Assert("setDestination", Owner, set > 0, $"destination set to '{step.text}' ({step.text.Length} characters) on {set} field(s)", "the documents print their Destination fields' values (built when the case is made)");
    }
}
#endif

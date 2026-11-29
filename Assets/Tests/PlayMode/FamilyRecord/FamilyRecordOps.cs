#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// The scenario op of the family records (audit pc-09; the scenario family_record).
/// <c>familyRecordFind</c>: the day's registry must hold a relative's record; the op types its surname, then the traveller's
/// name (from its Relation row), into the open Registry field as <c>lensRegistry</c> does (the field's text, then Search), and
/// fails unless each lookup shows that relative's record. The surname is left in the field for the still.
/// </summary>
public static class FamilyRecordOps
{
    /// <summary>Registers the op before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("familyRecordFind", Find);

    private static IEnumerator Find(QaRunner runner, QaStep s)
    {
        RecordsView view = UnityEngine.Object.FindObjectsByType<RecordsView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault()
                           ?? throw new InvalidOperationException("No Registry is open on a side.");
        var registry = (CitizenRegistry)QaGame.Field(view, "_registry");
        CitizenRecord relative = registry.Records.FirstOrDefault(r => r.Kin.HasValue)
                                 ?? throw new InvalidOperationException("The day's registry holds no relative's record.");
        var field = (TMP_InputField)QaGame.Field(view, "searchInput");

        field.text = relative.RelativeOf; // the traveller's own name: no record of theirs, the Relation row names them
        view.Search();
        yield return QaGame.Frames(15);
        Check(view, relative, "the traveller's name '" + relative.RelativeOf + "'");

        field.text = FamilyRecords.Surname(relative.RelativeOf);
        view.Search();
        yield return QaGame.Frames(15);
        Check(view, relative, "the surname '" + field.text + "'");
        Debug.Log($"[FamilyRecordOps] '{relative.FullName}' ({relative.Kin}) is found for '{relative.RelativeOf}' by name and by surname.");
    }

    private static void Check(RecordsView view, CitizenRecord relative, string by)
    {
        if (view.Current != relative)
            throw new InvalidOperationException($"The Registry did not show the relative's record '{relative.FullName}' for {by}; it shows '{view.Current?.FullName ?? "no record"}'.");
    }
}
#endif

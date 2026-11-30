#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// documents-25 (Saleh 2026-10-19: "a line to the left side that suddenly
/// appear and a small thing tabs"): <c>folderWatch</c> text "start" begins to
/// sample the rulebook folder every frame; text "stop" ends it and asserts
/// <c>folderGlitch.sequence</c>: over every frame between the two steps (rest,
/// open, shut, hover, a language change) the set of shown tabs and tab plates
/// never changes, and each shown cover title word prints in one script and one
/// font, in the text as in the mesh TextMeshPro drew.
/// </summary>
public static partial class DocLookOps
{
    private static List<string> _folderWrong;
    private static bool _folderWatching;

    private static IEnumerator FolderWatchOp(QaRunner runner, QaStep step)
    {
        if ((step.text ?? string.Empty).Trim().ToLowerInvariant() == "start")
        {
            _folderWrong = new List<string>();
            _folderWatching = true;
            runner.StartCoroutine(FolderSample(_folderWrong));
            yield break;
        }
        yield return null;
        _folderWatching = false;
        yield return null;
        runner.Assert("folderGlitch.sequence", "DOC-LOOK", _folderWrong != null && _folderWrong.Count == 0,
                      _folderWrong == null ? "no watch" : $"{_folderWrong.Count} wrong frames",
                      _folderWrong == null ? "folderWatch stop with no folderWatch start" : string.Join("; ", _folderWrong));
    }

    private static IEnumerator FolderSample(List<string> wrong)
    {
        string first = null;
        int frame = 0;
        while (_folderWatching)
        {
            frame++;
            DeskRulebook folder = Object.FindAnyObjectByType<DeskRulebook>(FindObjectsInactive.Exclude);
            if (folder != null && wrong.Count < 12)
            {
                string shown = ShownTabs(folder);
                first ??= shown;
                if (shown != first)
                    wrong.Add($"frame {frame}: tabs and plates {shown}, first {first}");
                string mixed = MixedTitle(folder);
                if (mixed != null)
                    wrong.Add($"frame {frame}: {mixed}");
            }
            yield return null;
        }
    }

    /// <summary>One digit per tab and per plate: 1 when it shows.</summary>
    private static string ShownTabs(DeskRulebook folder)
    {
        string shown = string.Empty;
        foreach (string field in new[] { "tabs", "tabPlates" })
            foreach (Component part in (Component[])QaGame.Field(folder, field))
                shown += part != null && part.gameObject.activeInHierarchy ? "1" : "0";
        return shown;
    }

    /// <summary>What is wrong with the cover title words shown now (null: nothing).</summary>
    private static string MixedTitle(DeskRulebook folder)
    {
        FolderCover board = folder.GetComponentInChildren<FolderCover>(true);
        if (board == null)
            return null;
        foreach (TMP_Text word in (TMP_Text[])QaGame.Field(board, "words"))
        {
            if (word == null || !word.gameObject.activeInHierarchy)
                continue;
            bool latin = false, other = false;
            foreach (char c in word.text)
            {
                if (!char.IsLetter(c))
                    continue;
                if (c < 0x250)
                    latin = true;
                else
                    other = true;
            }
            if (latin && other)
                return $"title '{word.text}' mixes scripts";
            TMP_FontAsset font = null;
            for (int i = 0; i < word.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ch = word.textInfo.characterInfo[i];
                if (!ch.isVisible)
                    continue;
                font ??= ch.fontAsset;
                if (ch.fontAsset != font || (char.IsLetter(ch.character) && ch.character < 0x250 != latin))
                    return $"title '{word.text}' draws '{ch.character}' from another font or script than the rest";
            }
        }
        return null;
    }
}
#endif

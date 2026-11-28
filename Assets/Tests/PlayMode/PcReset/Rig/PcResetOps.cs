#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// The scenario op of pc-reset-helix. <c>pcExpect</c> asserts <c>pcreset.&lt;name&gt;</c> over the PC and the desk CRT.
/// The text holds words "key=value", all of which must hold: windows (the number of open PC windows, minimised ones included),
/// sides (empty: both Lens sides hold no paper), river&gt;=F (the Helix River's width or height share of the CRT glass, whichever is larger),
/// overlaps (the number of CRT bands whose box meets the river's).
/// </summary>
public static class PcResetOps
{
    private const string Owner = "pc-reset-helix";

    /// <summary>Registers the op before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("pcExpect", Expect);

    private static IEnumerator Expect(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(3);
        var manager = QaGame.Find<DesktopWindowManager>();
        var stack = manager != null ? (WindowStack)QaGame.Field(manager, "_stack") : null;
        int windows = stack != null ? stack.TaskbarOrder.Count : -1;
        InvestigationApp app = QaGame.Find<InvestigationApp>();
        var sides = app != null ? (LensSides)QaGame.Field(app, "_sides") : null;
        bool empty = sides != null && sides.Left.IsNone && sides.Right.IsNone;
        var crt = QaGame.Find<PaintedCrtReadout>();
        Vector2 share = crt != null ? crt.RiverShare : Vector2.zero;
        float river = Mathf.Max(share.x, share.y);
        int overlaps = crt != null ? Overlaps(crt) : -1;
        Rect? px = crt != null && crt.transform.Find("River") != null ? QaGame.ScreenRect(crt.transform.Find("River").gameObject) : null;
        string measured = string.Format(CultureInfo.InvariantCulture,
            "windows {0}, sides {1}, river share {2:0.00} x {3:0.00}, overlaps {4}, river on screen {5}",
            windows, empty ? "empty" : "papers", share.x, share.y, overlaps, px.HasValue ? $"{px.Value.width:0} x {px.Value.height:0} px at {px.Value.x:0},{px.Value.y:0}" : "unknown");
        var bad = new List<string>();
        foreach (string word in (s.text ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            Match m = Regex.Match(word, @"^(\w+)(>=|=)(.*)$");
            if (!m.Success)
            {
                bad.Add($"'{word}' is not key=value");
                continue;
            }
            string want = m.Groups[3].Value;
            bool atLeast = m.Groups[2].Value == ">="; // the operator is part of the check: windows>=1 must not mean windows==1
            bool ok;
            switch (m.Groups[1].Value.ToLowerInvariant())
            {
                case "windows": ok = Compare(windows, int.Parse(want, CultureInfo.InvariantCulture), atLeast); break;
                case "sides": ok = empty == (want == "empty"); break;
                case "river": ok = atLeast ? river >= float.Parse(want, CultureInfo.InvariantCulture) : Mathf.Approximately(river, float.Parse(want, CultureInfo.InvariantCulture)); break;
                case "overlaps": ok = Compare(overlaps, int.Parse(want, CultureInfo.InvariantCulture), atLeast); break;
                default: ok = false; break;
            }
            if (!ok)
                bad.Add(word);
        }
        runner.Assert("pcreset." + QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "state" : s.name), Owner, bad.Count == 0, measured,
            bad.Count == 0 ? $"every check held: {s.text}" : $"expected {s.text}; failed: {string.Join(", ", bad)}");
    }

    private static bool Compare(int value, int want, bool atLeast) => atLeast ? value >= want : value == want;

    /// <summary>How many of the CRT's other bands (status, strip, header; anchors in the same canvas) meet the river's box.</summary>
    private static int Overlaps(PaintedCrtReadout crt)
    {
        if (!(crt.transform.Find("River") is RectTransform river))
            return 0;
        var a = new Rect(river.anchorMin + Vector2.one * 1e-4f, river.anchorMax - river.anchorMin - Vector2.one * 2e-4f); // touching edges are not an overlap
        int n = 0;
        foreach (Transform child in crt.transform)
        {
            if (child == river || child.name == "Wallpaper" || !(child is RectTransform r))
                continue;
            var b = new Rect(r.anchorMin, r.anchorMax - r.anchorMin);
            if (a.Overlaps(b))
                n++;
        }
        return n;
    }
}
#endif

#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The scenario op of helix-bigger. <c>helixPlaces</c> measures every live Helix River on screen (the desk monitor's quad, the
/// desk CRT's copy, the PC tray strip, the shift report's panel, the Home HUD's slot) in pixels, and the pixels each one shares with
/// an edge pull tab (the PC, CITY and DESK VIEW tabs and the STAMPS tab). The check <c>helixbigger.&lt;name&gt;</c> passes when
/// no river shares a pixel with a tab.
/// </summary>
public static class HelixBiggerOps
{
    private const string Owner = "helix-bigger";

    /// <summary>The names of the edge pull tabs (the buttons of the office's edge overlay).</summary>
    private static readonly HashSet<string> TabNames = new HashSet<string> { "PcTab", "CityLook", "CityBack", "DeskViewBack" };

    /// <summary>Registers the op before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("helixPlaces", Places);
        QaRunner.RegisterOp("helixHomeMin", HomeMin);
    }

    /// <summary>The check <c>helixbigger.&lt;name&gt;</c> passes when the Home HUD's river (the StabilitySlot's) is at least <c>n</c> px wide on screen.</summary>
    private static IEnumerator HomeMin(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(3);
        float width = 0f;
        foreach (HelixRiverMonitor m in Object.FindObjectsByType<HelixRiverMonitor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Rect? r = m.transform.parent != null && m.transform.parent.name == "StabilitySlot" ? QaGame.ScreenRect(m.gameObject) : null;
            if (r.HasValue)
                width = Mathf.Max(width, r.Value.width);
        }
        runner.Assert("helixbigger." + QaRunner.Safe(s.name), Owner, width >= s.n, string.Format(CultureInfo.InvariantCulture, "Home HUD river {0:0} px wide, at least {1} px", width, s.n),
            width >= s.n ? "wide enough" : "too narrow");
    }

    private static IEnumerator Places(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(3);
        var tabs = new List<(string name, Rect rect)>();
        foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            bool stampTab = b.name == "Tab" && b.transform.parent != null && b.transform.parent.name == "StampBar";
            Rect? r = TabNames.Contains(b.name) || stampTab ? QaGame.ScreenRect(b.gameObject) : null;
            if (r.HasValue)
                tabs.Add((b.name, r.Value));
        }
        var text = new StringBuilder();
        float overlap = 0f;
        int rivers = 0;
        foreach (HelixRiverMonitor m in Object.FindObjectsByType<HelixRiverMonitor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Rect? r = QaGame.ScreenRect(m.gameObject);
            if (!r.HasValue)
                continue;
            rivers++;
            string place = (m.transform.parent != null ? m.transform.parent.name + "/" : string.Empty) + m.name;
            float shared = 0f;
            foreach ((string name, Rect rect) in tabs)
            {
                float w = Mathf.Min(r.Value.xMax, rect.xMax) - Mathf.Max(r.Value.xMin, rect.xMin);
                float h = Mathf.Min(r.Value.yMax, rect.yMax) - Mathf.Max(r.Value.yMin, rect.yMin);
                if (w > 0f && h > 0f)
                    shared += w * h;
            }
            overlap += shared;
            text.AppendFormat(CultureInfo.InvariantCulture, "{0} {1:0} x {2:0} px at {3:0},{4:0} (tab overlap {5:0} px2); ", place, r.Value.width, r.Value.height, r.Value.x, r.Value.y, shared);
        }
        foreach ((string name, Rect rect) in tabs)
            text.AppendFormat(CultureInfo.InvariantCulture, "tab {0} {1:0} x {2:0} at {3:0},{4:0}; ", name, rect.width, rect.height, rect.x, rect.y);
        runner.Assert("helixbigger." + QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "places" : s.name), Owner, rivers > 0 && overlap <= 0f, text.ToString(),
            rivers == 0 ? "no Helix River is on screen" : overlap <= 0f ? "no river shares a pixel with a tab" : $"rivers share {overlap:0} px2 with tabs");
    }
}
#endif

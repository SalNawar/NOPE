#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;

/// <summary>
/// folder-one-font's rig op. <c>folderPages</c> (name): turns the rulebook folder to every GUIDE sheet (and each of its
/// sub pages), every RULES sheet and the PAPERS page, with the pointer on the folder, takes a still of each and
/// measures the printed text in the folder sheet's own space. It keeps, across calls, the font size of every title and
/// body of a kind, and asserts <c>folderPages.size.&lt;kind&gt;.&lt;part&gt;</c> (one title size, one body size),
/// <c>folderPages.fit</c> (no text leaves the sheet) and <c>folderPages.rules</c> (no painted rule crosses a text line:
/// the rule is inside the glyph zone, 0.12 em to 0.6 em over the baseline). Writes folder_pages.tsv.
/// The painted rules are the RULES rows' ruled lines: the foot of row 0 and a row pitch each (the art's lines).
/// </summary>
public static class FolderPagesOps
{
    private const string Owner = "FOLDER-ONE-FONT";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("folderPages", Op);

    private static readonly Dictionary<string, HashSet<string>> Sizes = new Dictionary<string, HashSet<string>>();
    private static float _worstCross = float.MaxValue, _minXPx = float.MaxValue;
    private static int _crossed, _outside, _measured;
    private static string _firstCross = string.Empty, _firstOut = string.Empty;

    private static string F(float v) => v.ToString("0.0###", CultureInfo.InvariantCulture);

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static T Priv<T>(object o, string name) => (T)QaGame.Field(o, name);

    private static IEnumerator Op(QaRunner r, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "pages" : step.name);
        DeskRulebook rb = QaGame.Find<DeskRulebook>();
        if (rb == null)
        {
            r.Assert("folderPages.found." + name, Owner, false, "no DeskRulebook", "the folder is in the scene");
            yield break;
        }
        var tsv = new System.Text.StringBuilder();
        Transform sheet = Priv<GameObject>(rb, "rulesPage").transform.parent;
        Vector2 sheetSize = Priv<Vector2>(rb, "sheetSize");
        Clickable card = Priv<Clickable>(rb, "card");
        TMP_Text title = Priv<TMP_Text>(rb, "title"), papersTitle = Priv<TMP_Text>(rb, "papersTitle"), guideTitle = Priv<TMP_Text>(rb, "guideTitle"), guideBody = Priv<TMP_Text>(rb, "guideBody");
        Clickable[] rows = Priv<Clickable[]>(rb, "rows"), paperRows = Priv<Clickable[]>(rb, "paperRows");
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        MethodInfo ruleSheet = typeof(DeskRulebook).GetMethod("ShowRuleSheet", any);
        MethodInfo subPage = typeof(DeskRulebook).GetMethod("OpenGuideSub", any);
        PropertyInfo subCount = typeof(DeskRulebook).GetProperty("GuideSubCount", any);
        MethodInfo sitOnRule = typeof(DeskRulebook).GetMethod("SitOnRuledLine", any);

        rb.ShowPage(0);
        yield return Secs(1.5f);
        yield return QaGame.UntilCameraStill(8f);
        rb.HoverLift(1f);
        Vector2? at = QaGame.ScreenPoint(card != null ? card.gameObject : rb.gameObject);
        if (at != null)
            yield return r.Input.MoveTo(at.Value, 6);

        // the painted rules: the foot of rule row 0 and the row pitch, in the rules page's space
        float z0 = 0f, pitch = 0.0245f;
        Transform rulesPage = Priv<GameObject>(rb, "rulesPage").transform;
        Array homes = (Array)QaGame.Field(rb, "_rowHomes");
        if (homes != null && homes.Length > 1)
        {
            object h0 = homes.GetValue(0), h1 = homes.GetValue(1);
            Type ht = h0.GetType();
            Vector3 row0 = (Vector3)ht.GetField("Row").GetValue(h0), row1 = (Vector3)ht.GetField("Row").GetValue(h1), box0 = (Vector3)ht.GetField("BoxSize").GetValue(h0);
            z0 = row0.z - box0.z / 2f;
            pitch = Mathf.Abs(row0.z - row1.z);
        }
        var ruleZ = new List<float>();
        for (int j = -2; j < 9; j++)
            ruleZ.Add(sheet.InverseTransformPoint(rulesPage.TransformPoint(new Vector3(0f, 0f, z0 - j * pitch))).z);
        tsv.AppendLine($"# {name}: rule 0 at sheet z {F(ruleZ[2])}, pitch {F(pitch)}, sheet {F(sheetSize.x)} x {F(sheetSize.y)}");

        IEnumerator Measure(string kind, string label, TMP_Text head, List<TMP_Text> bodies)
        {
            yield return Secs(0.6f);
            foreach (TMP_Text t in bodies) t.ForceMeshUpdate(true);
            if (head != null) head.ForceMeshUpdate(true);
            Camera cam = QaGame.PointerCamera();
            float titleBottom = float.MaxValue, bodyTop = float.MinValue;
            void One(string part, TMP_Text t)
            {
                if (t == null || !t.gameObject.activeInHierarchy || t.textInfo.characterCount == 0)
                    return;
                string key = kind + "." + part;
                if (!Sizes.TryGetValue(key, out HashSet<string> set)) Sizes[key] = set = new HashSet<string>();
                set.Add(F(t.fontSize));
                _measured++;
                Bounds b = t.textBounds;
                foreach (Vector3 c in new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y), new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y) })
                {
                    Vector3 s = sheet.InverseTransformPoint(t.transform.TransformPoint(c));
                    if (Mathf.Abs(s.x) > sheetSize.x / 2f || Mathf.Abs(s.z) > sheetSize.y / 2f)
                    {
                        _outside++;
                        if (_firstOut.Length == 0) _firstOut = $"{label} {part}: corner ({F(s.x)}, {F(s.z)}) beyond {F(sheetSize.x / 2f)}, {F(sheetSize.y / 2f)}";
                        break;
                    }
                }
                float em = t.fontSize * 0.1f;
                if (part == "title")
                {
                    float bottom = float.MaxValue;
                    foreach (Vector3 c in new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y) })
                        bottom = Mathf.Min(bottom, sheet.InverseTransformPoint(t.transform.TransformPoint(c)).z);
                    TMP_LineInfo last = t.textInfo.lineInfo[t.textInfo.lineCount - 1]; // capitals only: the glyphs end on the last baseline
                    titleBottom = sheet.InverseTransformPoint(t.transform.TransformPoint(new Vector3(0f, last.baseline, 0f))).z;
                    if (t.textInfo.lineCount > 2) { _crossed++; if (_firstCross.Length == 0) _firstCross = $"{label} title takes {t.textInfo.lineCount} lines"; }
                    tsv.AppendLine(string.Join("\t", label, part, "SIZE " + F(t.fontSize), "autosize " + t.enableAutoSizing, "lines " + t.textInfo.lineCount, "bottom " + F(bottom), "text " + t.text.Replace("\n", "|")));
                    return; // a heading sits in its band, not on the rules
                }
                float xh = t.font != null && t.font.faceInfo.pointSize > 0f ? t.font.faceInfo.meanLine / t.font.faceInfo.pointSize * em : 0.5f * em;
                for (int i = 0; i < t.textInfo.lineCount; i++)
                {
                    TMP_LineInfo li = t.textInfo.lineInfo[i];
                    if (li.characterCount == 0 || (t.overflowMode == TextOverflowModes.Page && t.textInfo.characterInfo[li.firstCharacterIndex].pageNumber != t.pageToDisplay - 1))
                        continue;
                    Vector3 basePt = new Vector3(0f, li.baseline, 0f);
                    float zb = sheet.InverseTransformPoint(t.transform.TransformPoint(basePt)).z;
                    if (bodyTop == float.MinValue) bodyTop = zb + 0.75f * em; // the first body line's capital height
                    float lo = zb + 0.12f * em, hi = zb + 0.6f * em;
                    foreach (float rz in ruleZ)
                        if (rz > lo && rz < hi)
                        {
                            _crossed++;
                            if (_firstCross.Length == 0) _firstCross = $"{label} {part} line {i}: rule at {F(rz)} over the baseline {F(zb)} (em {F(em)})";
                        }
                    float down = float.MaxValue; // the nearest rule under the baseline
                    foreach (float rz in ruleZ) if (rz <= zb + 0.12f * em) down = Mathf.Min(down, zb - rz);
                    _worstCross = Mathf.Min(_worstCross, down);
                    float px = 0f;
                    if (cam != null)
                    {
                        px = Mathf.Abs(cam.WorldToScreenPoint(t.transform.TransformPoint(basePt)).y - cam.WorldToScreenPoint(t.transform.TransformPoint(basePt + new Vector3(0f, xh, 0f))).y);
                        if (part != "title") _minXPx = Mathf.Min(_minXPx, px);
                    }
                    tsv.AppendLine(string.Join("\t", label, part, "line" + i, "size " + F(t.fontSize), "baselineZ " + F(zb), "ruleBelow " + F(down), "xheight_px " + F(px)));
                }
                tsv.AppendLine(string.Join("\t", label, part, "SIZE " + F(t.fontSize), "autosize " + t.enableAutoSizing, "lines " + t.textInfo.lineCount, "text " + t.text.Replace("\n", "|")));
            }
            One("title", head);
            foreach (TMP_Text t in bodies) One("body", t);
            if (titleBottom != float.MaxValue && bodyTop != float.MinValue && titleBottom < bodyTop - 0.0005f)
            {
                _crossed++;
                if (_firstCross.Length == 0) _firstCross = $"{label}: the heading's foot {F(titleBottom)} is under the first text line's top {F(bodyTop)}";
            }
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"folder_{name}_{QaRunner.Safe(label)}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
        }

        // GUIDE: every sheet, every sub page
        int sheets = rb.GuideSheets.Count;
        for (int i = 0; i < sheets; i++)
        {
            rb.OpenGuide(i);
            yield return Secs(0.5f);
            int subs = subCount != null ? Mathf.Max(1, (int)subCount.GetValue(rb)) : 1;
            for (int s = 0; s < subs; s++)
            {
                if (subPage != null) subPage.Invoke(rb, new object[] { s });
                yield return Measure("guide", $"g{i + 1}of{sheets}{(subs > 1 ? "_" + (s + 1) : string.Empty)}", guideTitle, new List<TMP_Text> { guideBody });
            }
        }
        // RULES: every sheet
        rb.ShowPage(0);
        yield return Secs(0.8f);
        List<int> starts = (List<int>)QaGame.Field(rb, "_sheetStarts");
        for (int i = 0; i < starts.Count; i++)
        {
            if (ruleSheet != null) ruleSheet.Invoke(rb, new object[] { i });
            var bodies = new List<TMP_Text>();
            foreach (Clickable c in rows)
                if (c != null && c.gameObject.activeInHierarchy && c.GetComponentInChildren<TMP_Text>() is TMP_Text t)
                    bodies.Add(t);
            yield return Measure("rules", $"r{i + 1}of{starts.Count}", title, bodies);
        }
        // PAPERS: long labels, one on each row (a game call: the day's missing papers decide which rows exist)
        rb.ShowPage(1);
        yield return Secs(0.8f);
        string[] labels = { "TRANSPONDER CARD", "Stranding Waiver", "Entry Ticket", "Work Permit" };
        var paperBodies = new List<TMP_Text>();
        MethodInfo layPapers = typeof(DeskRulebook).GetMethod("LayPapers", any);
        Priv<TMP_Text>(rb, "papersNone").gameObject.SetActive(false); // ShowMissing hides it while rows show
        for (int i = 0; i < paperRows.Length && i < labels.Length; i++)
        {
            paperRows[i].gameObject.SetActive(true);
            if (sitOnRule != null) sitOnRule.Invoke(rb, new object[] { i });
            TMP_Text t = paperRows[i].GetComponentInChildren<TMP_Text>(true);
            t.text = UiText.Format("desk.rulebook.paperNotCarried", UiText.DocumentWord(labels[i]));
            paperBodies.Add(t);
        }
        layPapers?.Invoke(rb, new object[] { Mathf.Min(paperRows.Length, labels.Length) }); // as ShowMissing lays them
        paperBodies.RemoveAll(t => !t.gameObject.activeInHierarchy);
        yield return Measure("papers", "papers", papersTitle, paperBodies);
        rb.ShowPage(0);

        File.AppendAllText(Path.Combine(r.OutDir, "folder_pages.tsv"), tsv.ToString());
        foreach (var kv in Sizes)
            r.Assert("folderPages.size." + kv.Key + "." + name, Owner, kv.Value.Count == 1, $"{kv.Key}: {string.Join(", ", kv.Value)}", "one font size");
        r.Assert("folderPages.fit." + name, Owner, _outside == 0 && _measured > 0, $"{_measured} texts measured, {_outside} outside the sheet; {_firstOut}", "no text leaves the sheet");
        r.Assert("folderPages.rules." + name, Owner, _crossed == 0 && _measured > 0, $"{_crossed} text lines crossed by a painted rule; {_firstCross}; nearest rule under a baseline {F(_worstCross)} m; smallest x-height {F(_minXPx)} px at {Screen.width}x{Screen.height}", "no rule crosses a text line");
    }
}
#endif

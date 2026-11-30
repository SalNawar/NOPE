#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The scenario op of office-no-neon (audit pc-19: "Nothing in the office should have neon colors").
/// <c>neonScan</c> lists every visible renderer, sprite, UI image and light of the office whose colour is neon
/// (saturation over 0.75 with value over 0.8, or a saturated emission) with its path, material, colour and
/// screen size, into neon_&lt;name&gt;.tsv beside the stills. With text "expect=0" it asserts
/// <c>neon.&lt;name&gt;</c>: no such object over 200 px outside the hall and the city. Pixels are judged by tools/qa/neon_pixels.py.
/// </summary>
public static class NeonOps
{
    private const string Owner = "office-no-neon";
    private const float MinSat = 0.75f, MinVal = 0.8f, MinPx = 200f;
    private static readonly Regex Outside = new Regex(@"Hall|City|Megacity|Skyline|Window|Weather|Rain", RegexOptions.IgnoreCase);

    /// <summary>Registers the op before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("neonScan", Scan);
        QaRunner.RegisterOp("pcHue", PcHue);
    }

    /// <summary>
    /// Counts the pixels of the PC area with hue 160 to 260 degrees, saturation over 0.5 and value over 0.6 (blue, cyan, teal) and asserts
    /// <c>neon.pchue.&lt;name&gt;</c>: none. With text "target=screen" the area is the whole frame (the PC case screen); otherwise it is the
    /// screen rect of the desk PC model (PcRetro: screen, bezel, base strip, keyboard).
    /// </summary>
    private static IEnumerator PcHue(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(3);
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        int x0 = 0, y0 = 0, w = shot.width, h = shot.height;
        bool whole = (s.text ?? string.Empty).Contains("target=screen");
        if (!whole)
        {
            Transform pc = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).FirstOrDefault(t => t.name == "PcRetro");
            Rect? r = pc != null ? QaGame.ScreenRect(pc.gameObject) : null;
            if (r == null)
            {
                Object.Destroy(shot);
                runner.Assert("neon.pchue." + QaRunner.Safe(s.name), Owner, false, "the desk PC model PcRetro is not on screen", "no blue pixel in the PC area");
                yield break;
            }
            float sx = shot.width / (float)Screen.width, sy = shot.height / (float)Screen.height;
            x0 = Mathf.Clamp(Mathf.FloorToInt(r.Value.xMin * sx), 0, shot.width - 1);
            y0 = Mathf.Clamp(Mathf.FloorToInt(r.Value.yMin * sy), 0, shot.height - 1);
            w = Mathf.Clamp(Mathf.CeilToInt(r.Value.xMax * sx), x0 + 1, shot.width) - x0;
            h = Mathf.Clamp(Mathf.CeilToInt(r.Value.yMax * sy), y0 + 1, shot.height) - y0;
        }
        int blue = 0;
        foreach (Color c in shot.GetPixels(x0, y0, w, h))
        {
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            if (hue * 360f >= 160f && hue * 360f <= 260f && sat > 0.5f && val > 0.6f)
                blue++;
        }
        Object.Destroy(shot);
        runner.Assert("neon.pchue." + QaRunner.Safe(s.name), Owner, blue == 0, $"{blue} blue pixels of {w * h} in the PC area {w}x{h} at {Screen.width}x{Screen.height}", "no blue pixel in the PC area");
    }

    private static IEnumerator Scan(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(3);
        var rows = new List<string[]>();
        var all = new StringBuilder("path\tsprite_or_material\tw_px\th_px\tx\ty\torder\n");
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            Rect? px = QaGame.ScreenRect(r.gameObject);
            if (px == null || !(r is MeshRenderer || r is SpriteRenderer || r is SkinnedMeshRenderer))
                continue;
            var sr = r as SpriteRenderer;
            all.AppendLine($"{QaGame.Where(r.gameObject)}\t{(sr != null && sr.sprite != null ? sr.sprite.name : r.sharedMaterial != null ? r.sharedMaterial.name : "")}\t{px.Value.width:0}\t{px.Value.height:0}\t{px.Value.x:0}\t{px.Value.y:0}\t{r.sortingOrder}");
            if (sr != null)
                Add(rows, r.gameObject, "sprite", sr.sharedMaterial != null ? sr.sharedMaterial.name : "", sr.color, false, px.Value);
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null)
                    continue;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.black;
                bool emits = m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && Lum(m.GetColor("_EmissionColor")) > 0.02f;
                Add(rows, r.gameObject, "material", m.name, c, emits, px.Value);
                if (emits)
                    Add(rows, r.gameObject, "emission", m.name, m.GetColor("_EmissionColor"), true, px.Value);
            }
        }
        foreach (Graphic g in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude))
            if (g.isActiveAndEnabled && g.color.a > 0.3f && QaGame.ScreenRect(g.gameObject) is Rect gr)
                Add(rows, g.gameObject, "ui", g.material != null ? g.material.name : "", g.color, false, gr);
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (l.enabled && l.intensity > 0.01f)
                Add(rows, l.gameObject, "light", l.type.ToString(), l.color, false, new Rect(0, 0, 0, 0), true);
        var sb = new StringBuilder("kind\tpath\tmaterial\tr\tg\tb\tsat\tval\temits\tw_px\th_px\tx\ty\n");
        int neon = 0;
        foreach (string[] row in rows)
        {
            sb.AppendLine(string.Join("\t", row));
            bool hit = row[0] != "light" && row[8] == "1" && float.Parse(row[9], CultureInfo.InvariantCulture) * float.Parse(row[10], CultureInfo.InvariantCulture) > MinPx && !Outside.IsMatch(row[1]);
            if (hit)
                neon++;
        }
        File.WriteAllText(Path.Combine(runner.OutDir, $"neon_{QaRunner.Safe(s.name)}_{Screen.width}x{Screen.height}.tsv"), sb.ToString());
        File.WriteAllText(Path.Combine(runner.OutDir, $"objects_{QaRunner.Safe(s.name)}_{Screen.width}x{Screen.height}.tsv"), all.ToString());
        if ((s.text ?? string.Empty).Contains("expect=0"))
            runner.Assert("neon." + QaRunner.Safe(s.name), Owner, neon == 0, $"{neon} neon objects over {MinPx:0} px, {rows.Count} rows listed", "no neon object in the office view");
    }

    private static float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

    private static void Add(List<string[]> rows, GameObject go, string kind, string material, Color c, bool emits, Rect px, bool force = false)
    {
        Color.RGBToHSV(new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f)), out _, out float sat, out float val);
        bool neon = (sat > MinSat && val > MinVal) || Mathf.Max(c.r, c.g, c.b) > 1.05f;
        if (!neon && !emits && !force)
            return;
        var inv = CultureInfo.InvariantCulture;
        rows.Add(new[]
        {
            kind, QaGame.Where(go), material, c.r.ToString("0.00", inv), c.g.ToString("0.00", inv), c.b.ToString("0.00", inv),
            sat.ToString("0.00", inv), val.ToString("0.00", inv), neon ? "1" : "0", px.width.ToString("0", inv), px.height.ToString("0", inv),
            px.x.ToString("0", inv), px.y.ToString("0", inv),
        });
    }
}
#endif

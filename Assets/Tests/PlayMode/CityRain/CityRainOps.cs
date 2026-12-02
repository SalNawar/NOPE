#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// The city rain's op for QA-RIG scenarios (city-rain, 2026-12-02; tools/qa/scenarios/city_rain.json). <c>cityRain</c> (text "on" or
/// "off") waits until the city's rain share has faded to 1 (on) or 0 (off), 10 s at most, then asserts what the owner sees:
/// on: the streak tiles are soft and filtered (<c>rain.soft</c>), their measured width (<c>rain.width</c>), a cool colour that is
/// not pure white (<c>rain.colour</c>), the streaks on screen (<c>rain.count</c>), the spread of their lengths (<c>rain.length</c>)
/// and the weather grade inside its mild range (<c>rain.grade</c>); off: the grade is off (<c>rain.gradeoff</c>).
/// </summary>
public static class CityRainOps
{
    /// <summary>Registers the op before the first scene of a play run and, in the editor, at every domain load (QaEditorGateTests reads the scenarios' ops).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("cityRain", Check);

    /// <summary>The widest streak core allowed, output px (the director's 1 to 1.5 px at 1080p, with the half-pixel sampling's spread).</summary>
    private const float MaxWidthPx = 2.0f;

    /// <summary>The brightest colour channel a streak or splash may have (pure white is 1).</summary>
    private const float MaxChannel = 0.92f;

    /// <summary>The fewest streaks on a 1920x1080 view.</summary>
    private const int MinStreaks = 3000;

    /// <summary>The smallest spread of a layer's lengths (standard deviation over the mean).</summary>
    private const float MinLengthSpread = 0.15f;

    private static IEnumerator Check(QaRunner runner, QaStep step)
    {
        bool on = !string.Equals(step.text, "off", System.StringComparison.OrdinalIgnoreCase);
        CityR17 city = null;
        yield return QaGame.Until(() => (city = Object.FindAnyObjectByType<CityR17>()) != null && city.Stage != null
            && Mathf.Approximately(city.RainShown, on ? 1f : 0f), 10f, on ? "the rain faded in" : "the rain faded out");
        CityR17ConfigSO cfg = city.Config;
        Vector4 g = city.Stage.GradeAt(city.RainShown, out Color tint);
        string grade = string.Format(CultureInfo.InvariantCulture, "exposure {0:0.00}, saturation {1:0.00}, tint ({2:0.00}, {3:0.00}, {4:0.00}), rain {5:0.00}",
            g.x, g.y, tint.r, tint.g, tint.b, city.RainShown);
        if (!on)
        {
            runner.Assert("rain.gradeoff", "CITY", Mathf.Approximately(g.x, 1f) && Mathf.Approximately(g.y, 1f) && tint == Color.white, grade,
                "rain off: the weather grade is off (exposure, saturation and tint 1)");
            yield break;
        }

        runner.Assert("rain.grade", "CITY", g.x >= 0.80f && g.x <= 0.95f && g.y >= 0.70f && g.y <= 0.92f && tint.b >= tint.r, grade,
            "rain on: a mild grade, exposure 0.80 to 0.95, saturation 0.70 to 0.92, a cool tint (blue at least red)");

        Texture2D[] tiles = city.Stage.RainTiles;
        Texture2D splash = city.Stage.SplashTexture;
        bool soft = tiles != null && tiles.Length == cfg.rainLayers.Length && (splash == null || Soft(splash, out _));
        var sb = new System.Text.StringBuilder();
        float widest = 0f;
        for (int l = 0; tiles != null && l < tiles.Length; l++)
        {
            Texture2D t = tiles[l];
            float partShare = 0f;
            bool ok = t != null && Soft(t, out partShare);
            soft &= ok;
            float w = t != null ? MeanWidth(t) : 99f;
            widest = Mathf.Max(widest, w * Mathf.Max(0.1f, cfg.rainLayers[l].scale));
            sb.AppendFormat(CultureInfo.InvariantCulture, "layer {0}: {1}, filter {2}, soft share {3:0.00}, width {4:0.00} px; ", l, t != null ? t.width + " px" : "none",
                t != null ? t.filterMode.ToString() : "-", partShare, w);
        }
        if (splash != null)
            sb.AppendFormat("splash: filter {0}", splash.filterMode);
        runner.Assert("rain.soft", "CITY", soft, sb.ToString(),
            "every rain and splash texture is bilinear (no point filter) and soft: most lit texels are partly clear, so no streak or splash is a hard block");
        runner.Assert("rain.width", "CITY", widest <= MaxWidthPx, string.Format(CultureInfo.InvariantCulture, "widest layer core {0:0.00} output px", widest),
            $"a streak's core, measured across in its tile (tile px = output px), is at most {MaxWidthPx} px wide");

        float top = 0f;
        string colours = string.Empty;
        foreach (CityR17ConfigSO.RainLayer layer in cfg.rainLayers)
        {
            top = Mathf.Max(top, Mathf.Max(layer.color.r, Mathf.Max(layer.color.g, layer.color.b)));
            colours += $"#{ColorUtility.ToHtmlStringRGB(layer.color)} ";
        }
        top = Mathf.Max(top, Mathf.Max(cfg.splashColor.r, Mathf.Max(cfg.splashColor.g, cfg.splashColor.b)));
        runner.Assert("rain.colour", "CITY", top <= MaxChannel, $"layers {colours}splash #{ColorUtility.ToHtmlStringRGB(cfg.splashColor)}; brightest channel {top:0.00}",
            $"the streaks and splashes are a cool grey-blue, no channel above {MaxChannel} (never pure white)");

        float screen = 1920f * 1080f, perTile = 1024f * 1024f, count = 0f, spread = 99f;
        foreach (CityR17ConfigSO.RainLayer layer in cfg.rainLayers)
        {
            float s = Mathf.Max(0.1f, layer.scale);
            count += layer.streaks * screen * s * s / perTile;
            float lo = layer.length.x, hi = Mathf.Max(lo, layer.length.y);
            spread = Mathf.Min(spread, (hi - lo) / (Mathf.Sqrt(12f) * Mathf.Max(1f, (hi + lo) * 0.5f)));
        }
        runner.Assert("rain.count", "CITY", count >= MinStreaks, $"{count:0} streaks on a 1920x1080 view", $"at least {MinStreaks} streaks (many faint ones, not few bright ones)");
        runner.Assert("rain.length", "CITY", spread >= MinLengthSpread, $"smallest length spread {spread:0.00} (sd / mean)", $"each layer's lengths vary by at least {MinLengthSpread}");
    }

    /// <summary>True when the texture filters (not point) and most of its lit texels are partly clear; <paramref name="share"/> that share.</summary>
    private static bool Soft(Texture2D t, out float share)
    {
        share = 0f;
        if (t.filterMode == FilterMode.Point || !t.isReadable)
            return false;
        Color32[] px = t.GetPixels32();
        int lit = 0, part = 0;
        foreach (Color32 c in px)
            if (c.a > 8)
            {
                lit++;
                if (c.a < 200)
                    part++;
            }
        share = lit > 0 ? (float)part / lit : 0f;
        return lit > 0 && share >= 0.6f;
    }

    /// <summary>The mean width (px) of the streak cores across rows of a tile: at each row's peak (alpha 40 or more), the run of texels at half the peak or more.</summary>
    private static float MeanWidth(Texture2D t)
    {
        if (!t.isReadable)
            return 99f;
        Color32[] px = t.GetPixels32();
        int size = t.width, runs = 0;
        long sum = 0;
        for (int y = 0; y < t.height; y += 7)
            for (int x = 1; x < size - 1; x++)
            {
                byte a = px[y * size + x].a;
                if (a < 40 || a < px[y * size + x - 1].a || a <= px[y * size + x + 1].a)
                    continue;
                int half = a / 2, l = x, r = x;
                while (l > 0 && px[y * size + l - 1].a >= half)
                    l--;
                while (r < size - 1 && px[y * size + r + 1].a >= half)
                    r++;
                sum += r - l + 1;
                runs++;
            }
        return runs > 0 ? (float)sum / runs : 99f;
    }
}
#endif

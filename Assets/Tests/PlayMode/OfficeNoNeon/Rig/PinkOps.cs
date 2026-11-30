#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The scenario op of pink_object (audit other-03: "there is a pink thing here?").
/// <c>pinkScan</c> reads back the still of the same name and asserts <c>pink.&lt;name&gt;</c>: no 4-connected region of
/// <see cref="MinPx"/> pixels or more with hue 290 to 350 degrees, saturation over 0.3 and value over 0.5 (the rule of tools/qa/pink_pixels.py).
/// </summary>
public static class PinkOps
{
    private const string Owner = "other-03";
    private const int MinPx = 40;

    /// <summary>Registers the op before the first scene loads (and on every editor domain load).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("pinkscan", Scan);

    private static IEnumerator Scan(QaRunner runner, QaStep s)
    {
        yield return QaGame.Frames(2);
        string path = Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(s.name)}_{Screen.width}x{Screen.height}.png");
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        var pink = new bool[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            Color.RGBToHSV(px[i], out float hue, out float sat, out float val);
            pink[i] = hue * 360f >= 290f && hue * 360f <= 350f && sat > 0.3f && val > 0.5f;
        }
        int regions = 0, biggest = 0, total = 0;
        var stack = new Stack<int>();
        for (int i = 0; i < pink.Length; i++)
        {
            if (!pink[i])
                continue;
            int size = 0;
            pink[i] = false;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int p = stack.Pop();
                size++;
                int x = p % w;
                if (x > 0 && pink[p - 1]) { pink[p - 1] = false; stack.Push(p - 1); }
                if (x < w - 1 && pink[p + 1]) { pink[p + 1] = false; stack.Push(p + 1); }
                if (p >= w && pink[p - w]) { pink[p - w] = false; stack.Push(p - w); }
                if (p < px.Length - w && pink[p + w]) { pink[p + w] = false; stack.Push(p + w); }
            }
            total += size;
            if (size >= MinPx)
                regions++;
            biggest = Mathf.Max(biggest, size);
        }
        Object.Destroy(tex);
        runner.Assert("pink." + QaRunner.Safe(s.name), Owner, regions == 0, $"{regions} pink regions of {MinPx} px or more in {Path.GetFileName(path)} ({w}x{h}); largest {biggest} px, {total} pink px in all", "no pink object on the passport");
    }
}
#endif

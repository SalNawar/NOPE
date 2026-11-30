#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// home-night-08 rig op <c>stillDiff</c>: measures how much two stills of the run differ. Fields: <c>text</c>
/// "a,b" (two still names as the <c>still</c> step wrote them, without the size suffix), <c>name</c> the assert's
/// suffix, <c>n</c> the least share of changed pixels, in percent. A pixel changed when one colour channel moves
/// by more than 16 of 255. Asserts <c>stillDiff.&lt;name&gt;</c>.
/// </summary>
public static class StillDiffOps
{
    private const int ChannelStep = 16;

#if UNITY_EDITOR
    /// <summary>Also known in edit mode, so the scenario tests read the recipe with its op known.</summary>
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!QaRunner.IsKnownOp("stillDiff"))
            QaRunner.RegisterOp("stillDiff", Diff);
    }

    private static IEnumerator Diff(QaRunner runner, QaStep step)
    {
        string[] names = (step.text ?? string.Empty).Split(',');
        string size = $"{Screen.width}x{Screen.height}";
        Texture2D a = Load(runner, names.Length == 2 ? names[0] : null, size);
        Texture2D b = Load(runner, names.Length == 2 ? names[1] : null, size);
        float share = a != null && b != null && a.width == b.width && a.height == b.height ? Changed(a, b) : -1f;
        runner.Assert("stillDiff." + step.name, null, share >= step.n,
            share < 0f ? "stills missing or of different sizes" : string.Format(CultureInfo.InvariantCulture, "{0:0.0}% of the pixels changed (least {1}%)", share, step.n),
            $"{step.text} at {size}: the second still differs from the first");
        yield break;
    }

    private static Texture2D Load(QaRunner runner, string name, string size)
    {
        string path = name == null ? null : Path.Combine(runner.OutDir, "stills", $"{name.Trim()}_{size}.png");
        if (path == null || !File.Exists(path))
            return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        return tex.LoadImage(File.ReadAllBytes(path)) ? tex : null;
    }

    private static float Changed(Texture2D a, Texture2D b)
    {
        Color32[] pa = a.GetPixels32(), pb = b.GetPixels32();
        int changed = 0;
        for (int i = 0; i < pa.Length; i++)
            if (Mathf.Abs(pa[i].r - pb[i].r) > ChannelStep || Mathf.Abs(pa[i].g - pb[i].g) > ChannelStep || Mathf.Abs(pa[i].b - pb[i].b) > ChannelStep)
                changed++;
        return 100f * changed / pa.Length;
    }
}
#endif

#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using UnityEngine;

/// <summary>
/// city-37's QA op <c>tvshadow</c> (n = 0: measure and keep, n = 1: measure and assert; name = the screen): the mean luma (0 to 255) of the floor
/// strip beside the traveller's legs, with the contact shadow shown and switched off. Asserts <c>tv_shadow.floor</c>: at both screens the strip is at
/// least <see cref="Drop"/> darker with the shadow than without it.
/// </summary>
public static class QaTravellerShadow
{
    /// <summary>The least share the strip may lose to the shadow (15 percent).</summary>
    private const float Drop = 0.15f;

    private static float _first;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register() => QaRunner.RegisterOp("tvshadow", Measure);

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    private static IEnumerator Measure(QaRunner runner, QaStep step)
    {
        Transform found = QaGame.Find<TravellerView>().transform.Find("Contact shadow");
        SpriteRenderer shadow = found != null ? found.GetComponent<SpriteRenderer>() : null;
        if (shadow == null || !shadow.enabled)
        {
            runner.Assert("tv_shadow.floor", null, false, "no contact shadow shown", "the traveller stands with a contact shadow");
            yield break;
        }

        yield return new WaitForEndOfFrame();
        float lit = Strip(shadow);
        shadow.enabled = false;
        yield return QaGame.Frames(2);
        yield return new WaitForEndOfFrame();
        float bare = Strip(shadow);
        shadow.enabled = true;
        yield return QaGame.Frames(1);

        float ratio = bare > 0f ? lit / bare : 1f;
        if (step.n == 0)
        {
            _first = ratio;
            yield break;
        }
        runner.Assert("tv_shadow.floor", null, _first <= 1f - Drop && ratio <= 1f - Drop,
            $"strip luma with the shadow over without it: {_first:0.00} at the first screen, {ratio:0.00} at {step.name} (lit {lit:0.0}, bare {bare:0.0})",
            "the floor beside the traveller's legs is at least 15 percent darker with the contact shadow");
    }

    /// <summary>The strip's mean luma on the screen: the rows round the shadow's centre, from 0.11 to 0.21 of its width to each side (past the legs, inside its dark core).</summary>
    private static float Strip(SpriteRenderer shadow)
    {
        Camera cam = QaGame.PointerCamera();
        Transform t = shadow.transform;
        Vector3 c = cam.WorldToScreenPoint(t.position);
        float wide = Mathf.Abs(cam.WorldToScreenPoint(t.position + t.right * t.lossyScale.x * 0.5f).x - c.x) * 2f;
        float high = Mathf.Abs(cam.WorldToScreenPoint(t.position + t.up * t.lossyScale.y * 0.5f).y - c.y) * 2f;
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        float sum = 0f;
        int count = 0;
        try
        {
            Color32[] px = shot.GetPixels32();
            for (int side = -1; side <= 1; side += 2)
                for (int y = Mathf.Max(0, Mathf.RoundToInt(c.y - 0.12f * high)); y < Mathf.Min(shot.height, Mathf.RoundToInt(c.y + 0.12f * high)); y++)
                    for (int x = Mathf.RoundToInt(c.x + side * 0.21f * wide); x != Mathf.RoundToInt(c.x + side * 0.11f * wide); x -= side)
                    {
                        if (x < 0 || x >= shot.width)
                            continue;
                        Color32 p = px[y * shot.width + x];
                        sum += 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
                        count++;
                    }
        }
        finally
        {
            Object.Destroy(shot);
        }
        return count > 0 ? sum / count : 0f;
    }
}
#endif

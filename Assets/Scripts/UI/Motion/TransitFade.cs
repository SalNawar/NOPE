using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A scene change's veil (FLOW; BUG-31a, the bible's J5; Saleh 2026-11-28: "I hate
/// the shutter transition"): a plain black fade over the screen. It fades to full
/// black in the transition kit's length (SceneTransit), stays black while the
/// scene loads and settles, then fades back, eased. Under Reduced Motion it cuts
/// (black at once, clear at once). It blocks clicks while shown. Built once, at
/// runtime, by SceneTransit's runner.
/// </summary>
public sealed class TransitFade : MonoBehaviour
{
    /// <summary>The veil's overlay canvas group (its alpha is the cover).</summary>
    private CanvasGroup _group;

    /// <summary>The click blocker (a black full-screen Image): a raycast target only while the veil is shown (BlocksClicks).</summary>
    private Image _blocker;

    /// <summary>How black the screen is (0 clear, 1 full black).</summary>
    private float _cover;

    /// <summary>
    /// True while the veil takes the pointer (the QA rig waits for this to
    /// clear before its first press on a new scene): from Lower's first frame
    /// until Raise has cleared the veil and hidden it. Off, the blocker is no
    /// raycast target and the veil is inactive, so a click on the new scene is
    /// never swallowed by a veil that is not seen.
    /// </summary>
    public bool BlocksClicks => gameObject.activeInHierarchy && _blocker != null && _blocker.raycastTarget && _group != null && _group.blocksRaycasts;

    /// <summary>Builds the veil under <paramref name="parent"/> (an overlay canvas over everything at <paramref name="sortingOrder"/>), clear and off.</summary>
    public static TransitFade Build(Transform parent, int sortingOrder)
    {
        var root = new GameObject("TransitFade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster), typeof(TransitFade));
        root.transform.SetParent(parent, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        TransitFade veil = root.GetComponent<TransitFade>();
        veil.Make();
        root.SetActive(false);
        return veil;
    }

    /// <summary>Fades the screen to full black in <paramref name="seconds"/> (real time, the kit's ease; a cut under Reduced Motion), blocking clicks from its first frame.</summary>
    public IEnumerator Lower(float seconds)
    {
        gameObject.SetActive(true);
        _group.blocksRaycasts = true;
        _blocker.raycastTarget = true;
        Place(_cover);
        yield return Fade(1f, seconds);
    }

    /// <summary>Fades the black away in <paramref name="seconds"/>, then hides the veil and lets clicks through.</summary>
    public IEnumerator Raise(float seconds)
    {
        yield return Fade(0f, seconds);
        _blocker.raycastTarget = false;
        _group.blocksRaycasts = false;
        gameObject.SetActive(false);
    }

    /// <summary>Moves the cover to <paramref name="cover"/> over <paramref name="seconds"/> of real time (UiMotion.Delta), eased (TransitCurve); at once under Reduced Motion.</summary>
    private IEnumerator Fade(float cover, float seconds)
    {
        float from = _cover, elapsed = 0f;
        while (!MotionPreference.Reduced && elapsed < seconds)
        {
            yield return null;
            elapsed += UiMotion.Delta(Time.unscaledDeltaTime);
            Place(Mathf.LerpUnclamped(from, cover, TransitCurve.At(elapsed, seconds)));
        }
        Place(cover);
    }

    /// <summary>Shows the screen <paramref name="cover"/> black.</summary>
    private void Place(float cover)
    {
        _cover = cover;
        _group.alpha = cover;
    }

    /// <summary>Draws the veil: one black click blocker, clear.</summary>
    private void Make()
    {
        _group = GetComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        var go = new GameObject("ClickBlocker", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        _blocker = go.AddComponent<Image>();
        _blocker.color = Color.black;
        _blocker.raycastTarget = false; // on from Lower's first frame, off once Raise has cleared the veil
        Place(0f);
    }
}

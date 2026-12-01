#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;

/// <summary>
/// G1-speech-cut's QA op (the sweep of 2026-11-30: "Periclean Athens (Anc" in the bubble; a bubble whose tail pointed at the air).
/// <c>speechCutWatch</c>: n 1 starts a per-frame watch of the traveller's speech bubble; n 0 stops it and asserts
/// <c>speech.cut.&lt;name&gt;.words</c> (the line typed for at least 3 frames, and no frame stopped inside a word); n 2 waits until the
/// line is typed out and asserts <c>speech.cut.&lt;name&gt;.whole</c> (the label shows every character, is not truncated, and its text
/// lies inside the label's box) and <c>speech.cut.&lt;name&gt;.tail</c> (the tail's tip lies at most one tail length from the traveller's
/// face, in canvas units, so it is resolution independent). Start the watch before <c>sign</c>; check at n 2 with the wheel open.
/// </summary>
public static class SpeechCutOps
{
    private const string Owner = "G1-speech-cut";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!QaRunner.IsKnownOp("speechCutWatch"))
            QaRunner.RegisterOp("speechCutWatch", Run);
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    private sealed class State
    {
        public bool On;
        public string Name;
        public int TypingFrames, MidWordFrames;
        public string Worst = string.Empty;
    }

    private static State _state;

    private static IEnumerator Run(QaRunner runner, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "speech" : step.name);
        var wheel = QaGame.Find<TravellerWheel>();
        var bubble = (OverlayCallout)QaGame.Field(wheel, "bubble");
        string id = $"speech.cut.{name}";
        if (step.n == 1)
        {
            if (_state != null)
                _state.On = false;
            var state = new State { On = true, Name = name };
            _state = state;
            runner.StartCoroutine(Watch(state, bubble));
            yield return null;
            yield break;
        }
        if (step.n == 0)
        {
            if (_state == null || _state.Name != name)
                throw new System.InvalidOperationException($"speechCutWatch: no watch named '{name}' runs.");
            State s = _state;
            s.On = false;
            _state = null;
            yield return null;
            runner.Assert($"{id}.words", Owner, s.TypingFrames >= 3 && s.MidWordFrames == 0,
                $"{s.MidWordFrames} of {s.TypingFrames} typing frames stopped inside a word{(s.Worst.Length > 0 ? " ('" + s.Worst + "')" : string.Empty)}",
                "the bubble types a line a word at a time: no frame shows a half word");
            yield break;
        }

        yield return QaGame.Until(() => bubble.Panel.gameObject.activeInHierarchy && wheel.LineShown && !string.IsNullOrEmpty(bubble.Label.text), 20f, "the bubble's line typed out");
        yield return null;
        TMP_Text label = bubble.Label;
        label.ForceMeshUpdate();
        Rect box = label.rectTransform.rect;
        Bounds text = label.textBounds;
        bool whole = !label.isTextTruncated && label.textInfo.characterCount >= label.text.Length && text.size.y <= box.height + 0.5f && text.size.x <= box.width + 0.5f;
        runner.Assert($"{id}.whole", Owner, whole,
            $"'{label.text}': {label.textInfo.characterCount} of {label.text.Length} characters, truncated {label.isTextTruncated}, text {text.size.x.ToString("0", CultureInfo.InvariantCulture)} x {text.size.y.ToString("0", CultureInfo.InvariantCulture)} in a {box.width.ToString("0", CultureInfo.InvariantCulture)} x {box.height.ToString("0", CultureInfo.InvariantCulture)} label at {label.fontSize.ToString("0", CultureInfo.InvariantCulture)} pt",
            "the whole line shows in the bubble: every character, not truncated, inside the label's box");

        var traveller = (TravellerView)QaGame.Field(wheel, "traveller");
        RectTransform canvas = bubble.CanvasRect;
        Camera cam = bubble.Camera != null ? bubble.Camera : (Camera)QaGame.Field(wheel, "_camera");
        var tail = (RectTransform)bubble.Panel.Find("Tail");
        if (!OverlayProjection.TryToCanvas(canvas, cam, traveller.HeadTop, true, out Vector2 head) || !OverlayProjection.TryToCanvas(canvas, cam, traveller.Mouth, true, out Vector2 mouth) || tail == null)
            throw new System.InvalidOperationException("speechCutWatch: the traveller's head, mouth or the bubble's tail is not on the screen.");
        Vector3 tip = canvas.InverseTransformPoint(tail.TransformPoint(new Vector3(tail.rect.center.x, tail.rect.yMin, 0f)));
        float reach = BubbleLayout.Reach(BubbleLayout.Face(head.x, head.y, mouth.y), tip.x, tip.y);
        float tailLength = (float)QaGame.Field(wheel, "_tailLength");
        runner.Assert($"{id}.tail", Owner, reach <= tailLength,
            $"the tail's tip lies {reach.ToString("0", CultureInfo.InvariantCulture)} canvas px from the face (one tail is {tailLength.ToString("0", CultureInfo.InvariantCulture)}); wheel open {wheel.IsOpen}",
            "the bubble's tail reaches the traveller's face, also with the wheel open");
    }

    private static IEnumerator Watch(State s, OverlayCallout bubble)
    {
        TMP_Text label = bubble.Label;
        while (s.On)
        {
            yield return null;
            string text = label.text;
            int v = label.maxVisibleCharacters;
            if (!bubble.Panel.gameObject.activeInHierarchy || string.IsNullOrEmpty(text) || v <= 0 || v >= text.Length)
                continue;
            s.TypingFrames++;
            if (!char.IsWhiteSpace(text[v - 1]) && !char.IsWhiteSpace(text[v]))
            {
                s.MidWordFrames++;
                s.Worst = text.Substring(0, v);
            }
        }
    }
}
#endif

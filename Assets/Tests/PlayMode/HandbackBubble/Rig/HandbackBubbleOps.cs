#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// V7's QA op (the recording of 2026-11-30: a pale speech bubble lay over the brass plate and the bell while the camera moved back
/// from the desk view on the hand-back). <c>handbackBubbleWatch</c> (n 1 starts, n 0 stops and asserts, name = the watch): every frame
/// from the start it reads the traveller's speech bubble (its panel active, with the alpha of every CanvasGroup above it) and
/// <see cref="DeskView.MoveSecondsLeft"/>. It asserts <c>handback.bubble.&lt;name&gt;.settled</c>: the camera moved at least one frame,
/// no frame showed the bubble while it moved, and the bubble showed for at least 0.3 s once the camera had settled. It asserts
/// <c>handback.bubble.&lt;name&gt;.still</c>: over the first 10 frames the bubble showed, its centre moved at most 4 px per frame (1080p; D26:
/// laid out whole, nothing in the bubble moves). Start it before <c>stampHandBack</c>, in the desk view.
/// </summary>
public static class HandbackBubbleOps
{
    private const string Owner = "V7";
    private const int StillFrames = 10;
    private const float MinShownSeconds = 0.3f;
    private const float StepPixels1080 = 4f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!QaRunner.IsKnownOp("handbackBubbleWatch"))
            QaRunner.RegisterOp("handbackBubbleWatch", Watch);
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    private sealed class State
    {
        public bool On;
        public string Name;
        public int Frames, MovingFrames, ShownWhileMoving, ShownFrames, Sampled;
        public float ShownSeconds, MaxStep;
        public Vector2? Last;
    }

    private static State _state;

    private static IEnumerator Watch(QaRunner runner, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "handback" : step.name);
        if (step.n != 0)
        {
            if (_state != null)
                _state.On = false;
            var state = new State { On = true, Name = name };
            _state = state;
            runner.StartCoroutine(Loop(state, (RectTransform)QaGame.Field(QaGame.Field(QaGame.Find<TravellerWheel>(), "bubble"), "panel")));
            yield return null;
            yield break;
        }
        if (_state == null || _state.Name != name)
            throw new System.InvalidOperationException($"handbackBubbleWatch: no watch named '{name}' runs.");
        State s = _state;
        s.On = false;
        _state = null;
        yield return null;
        string id = $"handback.bubble.{name}";
        runner.Assert($"{id}.settled", Owner, s.MovingFrames > 0 && s.ShownWhileMoving == 0 && s.ShownSeconds >= MinShownSeconds,
            $"{s.ShownWhileMoving} of {s.MovingFrames} moving frames showed the bubble; shown {s.ShownSeconds.ToString("0.00", CultureInfo.InvariantCulture)} s in {s.Frames} frames",
            "no frame shows the speech bubble while the camera moves between the desk view and the office view, and the bubble shows once it has settled");
        float tolerance = StepPixels1080 * Screen.height / 1080f;
        runner.Assert($"{id}.still", Owner, s.Sampled >= StillFrames - 1 && s.MaxStep <= tolerance,
            $"max {s.MaxStep.ToString("0.0", CultureInfo.InvariantCulture)} px per frame over {s.Sampled} steps",
            $"the bubble's centre moves at most {tolerance.ToString("0.0", CultureInfo.InvariantCulture)} px per frame over its first {StillFrames} frames");
    }

    private static IEnumerator Loop(State s, RectTransform panel)
    {
        while (s.On)
        {
            yield return null;
            if (panel == null)
                yield break;
            s.Frames++;
            bool moving = DeskView.MoveSecondsLeft > 0f;
            bool shown = panel.gameObject.activeInHierarchy && Alpha(panel) > 0.01f;
            if (moving)
                s.MovingFrames++;
            if (!shown)
            {
                s.Last = null;
                continue;
            }
            s.ShownFrames++;
            s.ShownSeconds += Time.unscaledDeltaTime;
            if (moving)
                s.ShownWhileMoving++;
            Rect? rect = QaGame.ScreenRect(panel.gameObject);
            if (rect == null)
                continue;
            if (s.Last.HasValue && s.ShownFrames <= StillFrames + 1)
            {
                s.Sampled++;
                s.MaxStep = Mathf.Max(s.MaxStep, Vector2.Distance(s.Last.Value, rect.Value.center));
            }
            s.Last = rect.Value.center;
        }
    }

    /// <summary>The alpha the player sees on <paramref name="t"/>: every CanvasGroup above it, up to one that ignores its parents.</summary>
    private static float Alpha(Transform t)
    {
        float alpha = 1f;
        for (; t != null; t = t.parent)
            if (t.TryGetComponent(out CanvasGroup group))
            {
                alpha *= group.alpha;
                if (group.ignoreParentGroups)
                    break;
            }
        return alpha;
    }
}
#endif

#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// The QA ops of the hall queue (hall-art-13): <c>hallQueueSnap</c> (name = a tag, "a" before the verdict, "b" after)
/// records, at the screen size now, where each queue figure stands on the screen; <c>hallQueueCheck</c> asserts
/// <c>hall.queue</c> over every size recorded: 4 to 6 figures, as many as the waiting travellers call for, all on the
/// screen, and at least one figure that stands 20 px or more from where it stood in snapshot "a".
/// </summary>
public static class HallQueueRig
{
    private const float MovedPx = 20f;
    private static readonly Dictionary<string, Dictionary<int, Vector2>> Snaps = new Dictionary<string, Dictionary<int, Vector2>>();
    private static readonly Dictionary<string, (int count, int expected, int onScreen)> Counts = new Dictionary<string, (int, int, int)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("hallQueueSnap", Snap);
        QaRunner.RegisterOp("hallQueueCheck", Check);
    }

    private static IEnumerator Snap(QaRunner runner, QaStep step)
    {
        HallQueue queue = QaGame.Find<HallQueue>();
        var centres = new Dictionary<int, Vector2>();
        int onScreen = 0, count = 0;
        if (queue != null)
            foreach (Transform figure in queue.Figures)
            {
                count++;
                Rect? rect = QaGame.ScreenRect(figure.gameObject);
                if (rect == null)
                    continue;
                centres[figure.GetInstanceID()] = rect.Value.center;
                if (rect.Value.center.x >= 0f && rect.Value.center.x <= Screen.width && rect.Value.center.y >= 0f && rect.Value.center.y <= Screen.height)
                    onScreen++;
            }
        string key = $"{step.name}@{Screen.width}x{Screen.height}";
        Snaps[key] = centres;
        Counts[key] = (count, queue != null ? queue.Expected : -1, onScreen);
        yield return null;
    }

    private static IEnumerator Check(QaRunner runner, QaStep step)
    {
        bool pass = Snaps.Count > 0;
        var detail = new List<string>();
        foreach (string key in new List<string>(Snaps.Keys))
        {
            if (!key.StartsWith("b@"))
                continue;
            string size = key.Substring(2);
            (int count, int expected, int onScreen) = Counts[key];
            float moved = 0f;
            if (Snaps.TryGetValue("a@" + size, out Dictionary<int, Vector2> before))
                foreach (KeyValuePair<int, Vector2> now in Snaps[key])
                    if (before.TryGetValue(now.Key, out Vector2 was))
                        moved = Mathf.Max(moved, Vector2.Distance(was, now.Value));
            bool ok = count >= 4 && count <= 6 && count == expected && onScreen == count && moved >= MovedPx;
            pass &= ok;
            detail.Add($"{size}: {count} figures (the waiting travellers call for {expected}), {onScreen} on the screen, the most moved {moved.ToString("0.0", CultureInfo.InvariantCulture)} px");
        }
        runner.Assert("hall.queue", "HALL-QUEUE", pass && detail.Count > 0, string.Join("; ", detail), "4 to 6 queue figures, as many as the visitors waiting (limit 6), all on the screen, one moved 20 px or more after a verdict");
        yield return null;
    }
}
#endif

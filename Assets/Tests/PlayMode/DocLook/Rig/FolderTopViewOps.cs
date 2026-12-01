#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// folder-top-view's rig op (U4, Saleh 2026-11-30: "why cant i pull the folder from top view i need to exit to put it on dest").
/// <c>folderTopView</c>, from the desk view with the folder in its pocket: the painted book is off the screen in the mat framing;
/// the pointer at the left edge brings it on; a drag from the book puts the folder on the mat; a drag from the folder to the
/// pocket puts it back. The desk view must stay on for every frame of it. Asserts <c>folderTopView.book</c> (off the screen before
/// the pointer reaches for it, on it and pressable after), <c>folderTopView.out</c> (out of the pocket, its footprint on the mat,
/// shut), <c>folderTopView.in</c> (in the pocket again, the book shown) and <c>folderTopView.view</c> (on in every frame).
/// </summary>
public static class FolderTopViewOps
{
    private const string Owner = "U4-FOLDER-TOP-VIEW";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("folderTopView", FolderTopViewOp);

    private static string P(float v) => v.ToString("0", CultureInfo.InvariantCulture);

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static IEnumerator Settle(DeskRulebook rb)
    {
        yield return Secs(0.3f);
        for (float end = Time.unscaledTime + 8f; Time.unscaledTime < end && (rb.PocketBusy || rb.Carrying);)
            yield return null;
        yield return QaGame.UntilCameraStill(10f);
    }

    /// <summary>A press at <paramref name="from"/> and a drag with the button down to the point <paramref name="aim"/> gives once the folder is held (the camera pans while it is).</summary>
    private static IEnumerator Drag(QaInput input, Vector2 from, System.Func<Vector2> aim)
    {
        input.Set(from, false);
        yield return QaGame.Frames(3);
        input.Set(from, true);
        yield return QaGame.Frames(6);
        yield return input.MoveTo(from + new Vector2(0f, -30f), 4); // past the drag threshold: the folder is held
        yield return QaGame.Frames(24); // the camera pans to the wide framing while the folder is held (0.5 s)
        yield return input.MoveTo(aim(), 24);
        yield return QaGame.Frames(10);
        input.Set(input.Position, false);
        yield return QaGame.Frames(3);
    }

    private static bool Under(GameObject top, GameObject go) => top != null && go != null && (top == go || top.transform.IsChildOf(go.transform) || go.transform.IsChildOf(top.transform));

    private static IEnumerator FolderTopViewOp(QaRunner runner, QaStep step)
    {
        yield return null;
        DeskView view = QaGame.Find<DeskView>();
        DeskRulebook rb = QaGame.Find<DeskRulebook>();
        QaInput input = runner.Input;
        if (view == null || rb == null || input == null || !DeskLayout.Bound || !view.IsOn || !rb.HasPocket || !rb.Pocketed)
        {
            runner.Assert("folderTopView.book", Owner, false, "no start", $"needs the desk view on and the folder in its pocket: view {(view != null && view.IsOn)}, pocket {(rb != null && rb.HasPocket)}, in it {(rb != null && rb.Pocketed)}");
            yield break;
        }
        int frames = 0, off = 0;
        bool watching = true;
        runner.StartCoroutine(Watch());
        IEnumerator Watch()
        {
            while (watching)
            {
                frames++;
                if (!view.IsOn)
                    off++;
                yield return null;
            }
        }

        GameObject book = QaGame.GameObjectAt("Desk_RulebookFolded");
        GameObject pocket = QaGame.GameObjectAt("Desk_Pocket");
        float w = Screen.width, h = Screen.height;
        yield return QaGame.UntilCameraStill(10f);
        bool offBefore = QaGame.ScreenPoint(book) == null;

        // The pointer at the left edge: the wide framing shows the pocket.
        yield return input.MoveTo(new Vector2(0.02f * w, 0.5f * h), 12);
        yield return Settle(rb);
        Vector2? at = QaGame.ScreenPoint(book);
        bool pressable = at != null && Under(QaGame.TopAt(at.Value), book);
        runner.Assert("folderTopView.book", Owner, offBefore && pressable,
            $"before: {(offBefore ? "off the screen" : "ON the screen")}; at the left edge: {(at != null ? "at " + P(at.Value.x) + "," + P(at.Value.y) : "off the screen")}, pressable {pressable}",
            "the red book that holds the folder is off the screen in the mat framing and comes on it, pressable, when the pointer reaches the left edge");
        if (at == null)
        {
            watching = false;
            yield break;
        }

        // One drag from the book to the mat's middle.
        yield return Drag(input, at.Value, () =>
        {
            Vector3 s = QaGame.PointerCamera().WorldToScreenPoint(DeskLayout.Frame.Point(new Vector2(DeskLayout.Mat.Rect.CentreX, DeskLayout.Mat.Rect.CentreY)));
            return new Vector2(s.x, s.y);
        });
        yield return Settle(rb);
        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", "folderTopView_out.png"));
        var corners = new Vector3[8];
        bool boxed = rb.TryBoxCorners(corners);
        Vector3 c = Vector3.zero;
        foreach (Vector3 v in corners)
            c += v / 8f;
        Vector2 local = DeskLayout.Frame.Local(c);
        DeskRect mat = DeskLayout.Mat.Rect;
        bool onMat = boxed && mat.Contains(local.x, local.y);
        runner.Assert("folderTopView.out", Owner, !rb.Pocketed && onMat && rb.Shut,
            $"in the pocket {rb.Pocketed}, centre {local.x:0.00},{local.y:0.00} on the mat {onMat} (mat {mat.Width:0.00}x{mat.Height:0.00}), shut {rb.Shut}",
            "one drag from the book in the desk view takes the folder out of its pocket and lays it, shut, on the mat");

        // One drag from the folder to the pocket.
        Vector3 fs = QaGame.PointerCamera().WorldToScreenPoint(c);
        Vector2 aimed = Vector2.zero;
        yield return Drag(input, new Vector2(fs.x, fs.y), () =>
        {
            // The pocket lies where the book was shown in the wide framing, which is held while the folder is carried.
            // The pocket's own screen point is not used: read before the pan ends, it lies at the screen edge (seen in the built player).
            return aimed = at.Value;
        });
        yield return Settle(rb);
        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", "folderTopView_in.png"));
        runner.Assert("folderTopView.in", Owner, rb.Pocketed && !rb.PocketBusy,
            $"in the pocket {rb.Pocketed}, moving {rb.PocketBusy}, let go at {P(aimed.x)},{P(aimed.y)} (the book was at {P(at.Value.x)},{P(at.Value.y)})",
            "one drag from the folder to its pocket in the desk view puts it back in");

        watching = false;
        runner.Assert("folderTopView.view", Owner, off == 0 && frames > 0, $"the desk view was off in {off} of {frames} frames",
            "the desk view stays on for every frame of the take-out and the put-back");
    }
}
#endif

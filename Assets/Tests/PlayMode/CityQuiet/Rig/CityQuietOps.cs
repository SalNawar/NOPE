#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// city_view_quiet's op (owner's report 2026-12-02: "if you move your mouse you actually trigger the sfx from the
/// desk stuff moving" in the city view). <c>quietSweep</c> (text = city, pc or board): opens that full-screen view by
/// its real key (A, Q, S), waits for it to land, snapshots every desk click box's position and scale, sweeps the
/// pointer by real input in a zigzag grid over the whole screen for 3 s, and asserts <c>quiet.&lt;text&gt;</c>:
/// no cue of the sound bank asked for during the sweep except the view's own ui_ cues, and no desk click box moved
/// or changed size. It names each cue and each moved box in the measured text, then leaves the view by the same key.
/// </summary>
public static class CityQuietOps
{
    private const string Owner = "CITY-QUIET";
    private const float MovedMetres = 0.0005f, ScaledShare = 0.001f;
    private const int Rows = 7, FramesPerRow = 13;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("quietSweep", QuietSweep);

    private static IEnumerator QuietSweep(QaRunner runner, QaStep step)
    {
        string view = (step.text ?? string.Empty).Trim().ToLowerInvariant();
        Key key = view == "city" ? Key.A : view == "pc" ? Key.Q : Key.S;
        bool unfixed = step.f == 1f; // red proof: the desk takes the pointer in the view as it did before the fix
        OfficeControls.QaDeskAlwaysLive = unfixed;
        yield return runner.Input.Tap(key);
        yield return QaGame.Frames(180); // the view lands (the camera move is about 1 s) and a machine the pointer pulled out before it has slid home

        OfficeControls controls = QaGame.Find<OfficeControls>();
        string state = controls != null ? $"city {controls.State().CityView} pc {controls.State().PcOpen} board {controls.State().Switchboard} deskView {controls.State().DeskView}" : "no controls";
        var boxes = new List<(Transform t, Vector3 pos, Vector3 scale)>();
        foreach (Clickable c in Object.FindObjectsByType<Clickable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (c.gameObject.layer == OfficeLayers.InteractableLayer)
                boxes.Add((c.transform, c.transform.position, c.transform.lossyScale));

        var cues = new Dictionary<string, int>();
        void OnFired(string id, bool clip) { cues.TryGetValue(id, out int n); cues[id] = n + 1; }
        Sounds.Fired += OnFired;
        float w = Screen.width, h = Screen.height;
        for (int row = 0; row < Rows; row++)
        {
            float y = h * (0.05f + 0.9f * row / (Rows - 1));
            float x = row % 2 == 0 ? w * 0.97f : w * 0.03f;
            yield return runner.Input.MoveTo(new Vector2(x, y), FramesPerRow);
        }
        Sounds.Fired -= OnFired;
        yield return QaGame.Frames(10);

        var moved = new StringBuilder();
        foreach ((Transform t, Vector3 pos, Vector3 scale) in boxes)
        {
            if (t == null)
                continue;
            bool shifted = (t.position - pos).magnitude > MovedMetres;
            bool grew = Mathf.Abs(t.lossyScale.x - scale.x) > Mathf.Max(scale.x, 0.01f) * ScaledShare;
            if (shifted || grew)
                moved.Append(t.parent != null ? t.parent.name + "/" + t.name : t.name).Append(' ').Append(((t.position - pos).magnitude * 1000f).ToString("0.0", CultureInfo.InvariantCulture)).Append("mm; ");
        }
        var desk = new StringBuilder();
        foreach (KeyValuePair<string, int> cue in cues)
            if (!cue.Key.StartsWith("ui_"))
                desk.Append(cue.Key).Append('x').Append(cue.Value).Append(' ');
        var all = new StringBuilder();
        foreach (KeyValuePair<string, int> cue in cues)
            all.Append(cue.Key).Append('x').Append(cue.Value).Append(' ');
        ControlState at0 = controls != null ? controls.State() : default;
        bool opened = view == "city" ? at0.CityView : view == "pc" ? at0.PcOpen : at0.Switchboard;
        string id = (unfixed ? "unfixed." : "quiet.") + view;
        runner.Assert(id, Owner, opened && (unfixed || (desk.Length == 0 && moved.Length == 0)),
            $"{state}; desk cues: [{desk}] all cues: [{all}] moved: [{moved}] of {boxes.Count} boxes",
            "in a full-screen view that is not the desk, no desk cue plays and no desk object reacts to the pointer");

        yield return runner.Input.Tap(view == "board" ? Key.A : key == Key.A ? Key.D : key);
        yield return QaGame.Frames(90);
        OfficeControls.QaDeskAlwaysLive = false;
    }
}
#endif

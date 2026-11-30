#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// Rig op of audit item desk-interaction-04 (Saleh 2026-09-24: "other objects on the desk will also be interactable").
/// <c>deskReact</c> (target = the click box's name, name = the assertion's suffix): presses the object with the virtual mouse
/// at its screen point, leaves the pointer on it and waits for the hover to settle (the step after takes the still).
/// Asserts <c>deskReact.&lt;name&gt;.press</c> (the press reached the box and raised its Clickable.onClick exactly once) and
/// <c>deskReact.&lt;name&gt;.outline</c> (the box's hover outline draws something the player sees: an enabled renderer with a
/// mesh that is in the hierarchy and whose screen rect holds the pointer; a painted part hidden under a model fails it).
/// </summary>
public static class DeskReactOps
{
    private const string Owner = "DESK-INTERACTION";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("deskReact", Op);

    private static IEnumerator Op(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskReact." + (string.IsNullOrEmpty(step.name) ? step.target : step.name);
        GameObject go = QaGame.GameObjectAt(step.target);
        Clickable click = go.GetComponentInParent<Clickable>();
        Vector2? at = QaGame.ScreenPoint(go);
        if (click == null || !at.HasValue)
        {
            runner.Assert(id + ".press", Owner, false, $"{step.target}: {(click == null ? "no Clickable" : "off screen")}", "the object takes a click");
            runner.Assert(id + ".outline", Owner, false, "not pressed", "the hover outline draws on the object");
            yield break;
        }
        int clicks = 0;
        UnityEngine.Events.UnityAction count = () => clicks++;
        click.onClick.AddListener(count);
        yield return runner.Input.Play(QaPaths.Click(at.Value));
        yield return QaGame.Frames(12);
        click.onClick.RemoveListener(count);
        runner.Assert(id + ".press", Owner, clicks == 1, $"{step.target}: {clicks} clicks for 1 press", "one press raises the object's click once");

        Camera cam = QaGame.PointerCamera();
        int drawn = 0;
        foreach (Renderer r in click.Outline)
            if (r != null && r.enabled && r.gameObject.activeInHierarchy && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && Holds(cam, r.bounds, at.Value))
                drawn++;
        runner.Assert(id + ".outline", Owner, drawn > 0, $"{step.target}: {drawn} of {click.Outline.Count} outline renderers draw under the pointer", "the hover outline draws on the object the pointer is on");
    }

    /// <summary>True when the box's eight corners, projected, enclose <paramref name="p"/>.</summary>
    private static bool Holds(Camera cam, Bounds b, Vector2 p)
    {
        Vector3[] s = Enumerable.Range(0, 8)
            .Select(i => cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z))).ToArray();
        return s.All(v => v.z > 0f) && p.x >= s.Min(v => v.x) && p.x <= s.Max(v => v.x) && p.y >= s.Min(v => v.y) && p.y <= s.Max(v => v.y);
    }
}
#endif

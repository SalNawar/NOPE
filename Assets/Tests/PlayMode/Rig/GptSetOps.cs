#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// characters-05 rig op <c>gptNations</c> (scenario gpt_set_desk): at the desk it lets each traveller
/// arrive and finish forming (TravellerView's glitch), skips the premades and the nations already
/// seen (DecideCorrectly), and for each of the seven GPT nations (britain, china, germany, greece,
/// iraq, italy, japan) takes a still of the figure, asserts that every garment layer drawn is of the
/// traveller's own nation (the stand-in nation only for a nation outside LookArtSets.GptNations), asserts the
/// 80s art set draws (<c>gptset.set.&lt;nation&gt;</c>), and lifts each paper in inspect mode (DOC-LOOK's ops) for a still of the
/// passport or card photo. Fields: <c>text</c> "reset" clears the seen nations (first block);
/// <c>f</c> seconds to wait for each traveller (default 40); <c>n</c> most travellers to pass (default 24).
/// Asserts <c>gptset.&lt;nation&gt;</c>. The old gpt_set_desk shot the figure before its arrival ended
/// (the still of Victorian Britain showed an empty desk): this op waits for the figure.
/// </summary>
public static class GptSetOps
{
    private const string Owner = "GPT-SET";
    private static readonly string[] Wanted = { "britain", "china", "germany", "greece", "iraq", "italy", "japan" };
    private static readonly HashSet<string> Seen = new HashSet<string>();

#if UNITY_EDITOR
    /// <summary>Also known in edit mode, so the scenario tests read the recipe with its op known.</summary>
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterInEditor() => Register();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!QaRunner.IsKnownOp("gptNations"))
            QaRunner.RegisterOp("gptNations", Nations);
    }

    private static IEnumerator Nations(QaRunner runner, QaStep step)
    {
        if (step.text == "reset")
            Seen.Clear();
        float wait = step.f > 0f ? step.f : 40f;
        int budget = step.n > 0 ? step.n : 24;
        CaseInstance last = null;
        for (int passed = 0; passed < budget && Seen.Count < Wanted.Length; passed++)
        {
            bool arrived = false;
            yield return Wait(() => QaGame.TravellerAtDesk() && Current() != last, wait, ok => arrived = ok);
            if (!arrived)
                yield break; // the shift is over: the scenario's next block jumps to another day
            CaseInstance inst = Current();
            last = inst;
            yield return Wait(Formed, wait, ok => { });
            yield return QaGame.Frames(20);
            string nation = inst.look != null && inst.look.PremadeId == null
                ? inst.look.Parts.Where(p => p.Layer == LookLayer.Outfit).Select(p => p.Key.NationId).FirstOrDefault() : null;
            if (nation != null && System.Array.IndexOf(Wanted, nation) >= 0 && Seen.Add(nation))
                yield return Capture(runner, nation, inst);
            GameManager.Current.CheatDecideCorrectly();
            yield return Wait(() => !QaGame.TravellerAtDesk(), 20f, ok => { });
        }
    }

    private static CaseInstance Current() => QaGame.Field(QaGame.Find<InvestigationUIController>(), "_currentCase") as CaseInstance;

    /// <summary>True when the figure has finished forming out of the glitch and shows its layers.</summary>
    private static bool Formed()
    {
        TravellerView view = QaGame.Find<TravellerView>();
        return view != null && QaGame.Field(view, "_forming") == null && Drawn(view).Count >= 3;
    }

    /// <summary>The layers the figure shows now: layer, sprite name (the file the layer is drawn from).</summary>
    private static List<(LookLayer layer, string sprite)> Drawn(TravellerView view)
    {
        var list = new List<(LookLayer, string)>();
        object stack = QaGame.Field(view, "figure");
        var layers = QaGame.Field(stack, "layers") as SpriteRenderer[];
        for (int i = 0; layers != null && i < layers.Length; i++)
            if (layers[i] != null && layers[i].enabled && layers[i].sprite != null && layers[i].color.a > 0.99f)
                list.Add(((LookLayer)i, layers[i].sprite.name));
        return list;
    }

    /// <summary>Waits (real time) for <paramref name="condition"/>; tells <paramref name="done"/> whether it held within <paramref name="timeout"/> seconds (never throws).</summary>
    private static IEnumerator Wait(System.Func<bool> condition, float timeout, System.Action<bool> done)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            if (Time.realtimeSinceStartup > end)
            {
                done(false);
                yield break;
            }
            yield return null;
        }
        done(true);
    }

    private static IEnumerator Capture(QaRunner runner, string nation, CaseInstance inst)
    {
        TravellerView view = QaGame.Find<TravellerView>();
        List<(LookLayer layer, string sprite)> drawn = Drawn(view);
        LookPart outfit = inst.look.Parts.First(p => p.Layer == LookLayer.Outfit);
        bool whole = new[] { LookLayer.Body, LookLayer.Head, LookLayer.Outfit, LookLayer.Hair }.All(l => drawn.Any(d => d.layer == l));
        // the garment layers: the sprite's nation token (layer_g_nation_era...) is the traveller's own; only a nation
        // with no 80s wardrobe of its own (not in LookArtSets.GptNations) may wear the stand-in nation's
        bool ownArt = LookArtSets.GptNations.Contains(nation);
        var foreign = drawn.Where(d => d.layer != LookLayer.Body && d.layer != LookLayer.Head
            && d.sprite.Split('_').ElementAtOrDefault(2) != nation && (ownArt || d.sprite.Split('_').ElementAtOrDefault(2) != LookArtSets.StandInNation)).ToList();
        // the set the figure and the paper photos draw from: the classic set must not draw for a generated traveller
        string set = (QaGame.Field(GameManager.Current, "_characterArt") as CharacterArt)?.Set;
        runner.Assert("gptset.set." + nation, Owner, set == LookArtSets.Retro, $"{nation}: art set '{set}'", set == LookArtSets.Retro ? "the 80s (ChatGPT) set draws; the classic set does not" : "the classic set draws for a generated traveller");
        runner.Assert("gptset." + nation, Owner, whole && foreign.Count == 0,
            $"{nation} {outfit.Key.EraId} {inst.look.Gender}: {string.Join(", ", drawn.Select(d => d.sprite))}",
            whole ? (foreign.Count == 0 ? (ownArt ? "every layer drawn, every garment of the traveller's nation" : "every layer drawn, every garment of the traveller's nation or the stand-in nation") : "drawn from another nation: " + string.Join(", ", foreign.Select(d => d.sprite))) : "a body, head, outfit or hair layer is missing");
        runner.Recorder.Still(Path.Combine(runner.OutDir, "stills", $"gpt_{nation}_{Seen.Count}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");

        // each paper lifted in inspect mode, as doc-read-close does it (DOC-LOOK's ops): the photos at the lift size
        System.Exception failed = null;
        string name = "gpt_" + nation;
        var steps = new List<System.Func<IEnumerator>>
        {
            () => Call("DeskView.Toggle", 1.5f),
            () => Track(runner, "readSpread", name),
            () => Call("DeskView.Return", 1.5f),
            () => Track(runner, "deskViewOffice", name),
            () => Pause(1f),
            () => Track(runner, "readLift", name),
            () => Call("DeskView.Return", 1.5f),
        };
        foreach (System.Func<IEnumerator> make in steps)
        {
            IEnumerator it = make();
            while (true)
            {
                bool more;
                try { more = it.MoveNext(); }
                catch (System.Exception e) { failed = e; more = false; }
                if (!more)
                    break;
                yield return it.Current;
            }
            if (failed != null)
                break;
        }
        if (failed != null)
            runner.Assert("gptset." + nation + ".lift", Owner, false, failed.GetType().Name, failed.Message);
    }

    private static IEnumerator Call(string target, float seconds)
    {
        QaGame.Call(target);
        yield return Pause(seconds);
    }

    private static IEnumerator Pause(float seconds)
    {
        for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            yield return null;
    }

    private static IEnumerator Track(QaRunner runner, string op, string name)
    {
        var body = QaRunner.TrackOp(op) ?? throw new System.InvalidOperationException($"op '{op}' is not registered");
        yield return body(runner, new QaStep { op = op, name = name });
    }
}
#endif

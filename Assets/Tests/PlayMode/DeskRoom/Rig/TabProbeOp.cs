#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// The rig op <c>tabProbe</c> (task desk-rests-2, counter-rim-tab): with the counter passport at rest, hides each
/// renderer under it in turn and takes a still of each, so the renderer that draws the 1 px tab is the one whose still
/// lacks it. Writes tabprobe.tsv (the still's number, the renderer's path, its enabled state, its bounds).
/// </summary>
public static class TabProbeOp
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("tabProbe", Probe);

    private static IEnumerator Probe(QaRunner r, QaStep step)
    {
        yield return null;
        DeskDocument counter = null;
        foreach (DeskDocument d in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (d.Zone == DeskZone.Counter)
                counter = d;
        if (counter == null)
        {
            r.Assert("tabProbe", "desk-rests-2", false, "no counter paper", "a paper lies on the counter");
            yield break;
        }
        var tsv = new StringBuilder();
        Renderer[] all = counter.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i <= all.Length; i++)
        {
            Renderer hide = i < all.Length ? all[i] : null;
            if (hide != null)
                hide.enabled = false;
            yield return null;
            yield return null;
            string path = hide == null ? "none" : hide.transform.name;
            for (Transform t = hide == null ? null : hide.transform.parent; t != null && t != counter.transform.parent; t = t.parent)
                path = t.name + "/" + path;
            tsv.AppendLine(string.Join("\t", i, path, hide == null ? "-" : hide.GetType().Name, hide == null ? "-" : hide.bounds.ToString("F3")));
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"probe_{i:00}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
            if (hide != null)
                hide.enabled = true;
        }
        // the cover's front: its bend properties, then a still with the bend zeroed
        foreach (Renderer rd in all)
            if (rd.transform.name == "Front")
            {
                var mpb = new MaterialPropertyBlock();
                rd.GetPropertyBlock(mpb);
                tsv.AppendLine("front	flex " + mpb.GetVector("_Flex").ToString("F5") + " flex2 " + mpb.GetVector("_Flex2").ToString("F5") + " size " + mpb.GetVector("_FlexSize").ToString("F5") + " cutoff " + mpb.GetFloat("_Cutoff") + " scale " + rd.transform.localScale.ToString("F4") + " mesh " + rd.GetComponent<MeshFilter>().sharedMesh.bounds.ToString("F4"));
                // variants of the front, one still each
                string[] names = { "red", "whitemap", "cutoff0", "only" };
                for (int v = 0; v < names.Length; v++)
                {
                    var vb = new MaterialPropertyBlock();
                    rd.GetPropertyBlock(vb);
                    if (v == 0) vb.SetColor("_BaseColor", Color.red);
                    if (v == 1) vb.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    if (v == 2) vb.SetFloat("_Cutoff", 0f);
                    rd.SetPropertyBlock(vb);
                    if (v == 3)
                        foreach (Renderer o in all)
                            if (o != rd) o.enabled = false;
                    yield return null;
                    yield return null;
                    r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"probe_v_{names[v]}_{Screen.width}x{Screen.height}.png"));
                    yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
                    rd.SetPropertyBlock(mpb);
                    if (v == 3)
                        foreach (Renderer o in all)
                            o.enabled = true;
                }
                var zero = new MaterialPropertyBlock();
                rd.GetPropertyBlock(zero);
                zero.SetVector("_Flex", Vector4.zero);
                rd.SetPropertyBlock(zero);
                yield return null;
                yield return null;
                r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"probe_flex0_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
                rd.SetPropertyBlock(mpb);
            }
        File.WriteAllText(Path.Combine(r.OutDir, "tabprobe.tsv"), tsv.ToString());
    }
}
#endif

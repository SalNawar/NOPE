using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Audit other-03 (Saleh, 2026-10-19: "there is a pink thing here?"): pink in Unity is a
/// renderer with a missing material or an error shader. No renderer of a shipped scene or of
/// an art prefab may have an empty material slot, an unsupported shader or the error shader.
/// </summary>
public class MissingMaterialTests
{
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/TitleScene.unity", "Assets/Scenes/OfficeScene.unity", "Assets/Art/Office/AnimeHallLayers/AnimeHall.unity",
        "Assets/Scenes/OfficeGameplay.unity", "Assets/Scenes/HomeScene.unity",
    };

    private static void Scan(string where, GameObject root, List<string> faults)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            // A disabled renderer or an inactive object draws nothing (a runtime-made material, as the Helix river's, fills its slot at play).
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            // A particle or trail renderer with no slot is not drawn; only a slot that exists counts.
            Material[] slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                Material m = slots[i];
                string path = r.transform.name + "[" + i + "]";
                for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                if (m == null) faults.Add($"{where}: {path} has a null material");
                else if (m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")
                    faults.Add($"{where}: {path} material {m.name} has the shader {(m.shader == null ? "null" : m.shader.name)} (error or unsupported)");
            }
        }
    }

    [Test]
    public void NoRendererOfAShippedSceneOrArtPrefab_HasAMissingMaterialOrErrorShader()
    {
        try { Application.GetStackTraceLogType(LogType.Log); }
        catch (System.Security.SecurityException) { Assert.Ignore("Needs the Unity editor (scenes and shaders): the offline runner skips it."); }
        var faults = new List<string>();
        foreach (string path in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            foreach (GameObject root in scene.GetRootGameObjects()) Scan(path, root, faults);
            EditorSceneManager.CloseScene(scene, true);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Art" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) Scan(path, prefab, faults);
        }
        Assert.IsEmpty(faults, string.Join("\n", faults));
    }

    /// <summary>HallCityExterior finds these shaders by name at run time; a material of the AnimeHall build scene must use each, so the build cannot strip them.</summary>
    [Test]
    public void ShadersFoundByNameAtRunTime_AreKeptByTheAnimeHallScene()
    {
        try { Application.GetStackTraceLogType(LogType.Log); }
        catch (System.Security.SecurityException) { Assert.Ignore("Needs the Unity editor (asset dependencies): the offline runner skips it."); }
        var kept = new HashSet<string>(AssetDatabase.GetDependencies("Assets/Art/Office/AnimeHallLayers/AnimeHall.unity", true));
        foreach (string name in new[] { "NOPE/Hall Waiting Bay Repair", "NOPE/Hall Deep Layout" })
        {
            Shader shader = Shader.Find(name);
            Assert.IsNotNull(shader, name);
            Assert.IsTrue(kept.Contains(AssetDatabase.GetAssetPath(shader)), $"{name}: no material of AnimeHall.unity uses it, so the built player strips it");
        }
    }
}

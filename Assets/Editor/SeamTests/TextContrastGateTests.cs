using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// One gate for the text that the form and palette tests do not reach (audit ui-text-04): the kit themes' ink on
/// fill, the text of the title and Home scenes, the evening edition (the endings' page) and the AVAILABLE sign's
/// painted word on its painted face. Each pair needs 4.5:1 (3:1 for large text, by Contrast.ClassFor). The
/// scene and edition checks reuse UiContrastCheck; the sign is a texture, so its word and face are read from
/// the pixels. NeedsEditor: it opens scenes and makes Unity objects.
/// </summary>
public class TextContrastGateTests
{
    private const string ThemeFolder = "Assets/Data/World/Culture";
    private const string SignFolder = "Assets/Art/Office/DeskPainted/Textures/";

    /// <summary>The scenes whose canvases are checked (the office has its own builder check).</summary>
    private static readonly string[] Scenes = { "Assets/Scenes/TitleScene.unity", "Assets/Scenes/HomeScene.unity" };

    /// <summary>A painted word's box on a sign plate (the reading set, which the sign's material always draws: _Reading 1; the office paint is v3's pinned bytes and is not drawn): texture, plate, left, top, width, height (texture pixels, y from the top).</summary>
    private static readonly (string File, string Plate, int X, int Y, int W, int H)[] SignWords =
    {
        ("Desk_AvailableSign_Read.png", "front", 60, 84, 405, 112),
        ("Desk_AvailableSign_Read.png", "middle", 64, 376, 412, 118),
        ("Desk_AvailableSign_Read.png", "bottom", 573, 840, 402, 83),
    };

    /// <summary>Every failing pair, one line each, with its ratio and its minimum.</summary>
    public static List<string> Problems()
    {
        var rows = new List<string>();
        ThemePairs(rows);
        foreach (string scene in Scenes)
            ScenePairs(scene, rows);
        EditionPairs(rows);
        SignPairs(rows);
        return rows;
    }

    [Test, Category("NeedsEditor")]
    public void EveryTextPair_OfTheKitTitleHomeEndingsAndTheAvailableSign_MeetsItsMinimum() =>
        CollectionAssert.IsEmpty(Problems(), "failing text pairs");

    /// <summary>The same list as a log, for the build log of a run (named job).</summary>
    public static void Report()
    {
        List<string> rows = Problems();
        Debug.Log($"[ContrastGate] {rows.Count} failing pairs\n{string.Join("\n", rows)}");
    }

    private static void ThemePairs(List<string> rows)
    {
        var rules = new ContrastRules();
        foreach (string guid in AssetDatabase.FindAssets("t:ThemeSO", new[] { ThemeFolder }))
        {
            var theme = AssetDatabase.LoadAssetAtPath<ThemeSO>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (PaletteEntry e in theme.palette)
            {
                if (e == null || !e.hasFill || !e.hasInk || e.textClass == ContrastClass.None)
                    continue;
                Add(rows, $"theme {theme.cultureId} {e.role}", Contrast.WorstRatio(ToRgba(e.ink), new[] { ToRgba(e.fill) }), rules.Min(e.textClass));
            }
        }
    }

    private static void ScenePairs(string path, List<string> rows)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas)
                        rows.AddRange(CheckCanvas(canvas, Path.GetFileNameWithoutExtension(path)));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void EditionPairs(List<string> rows)
    {
        foreach (bool picture in new[] { false, true })
        {
            var host = new GameObject("ContrastEdition");
            try
            {
                var view = host.AddComponent<EveningEditionView>();
                EveningEditionPage page = EveningEdition.Compose("The Temporal Times", "Edition of day 4", "The Welfare Office", "The End",
                                                                 "While you were at the desk, an inspector let himself in.", null, null, null, 3);
                Sprite sprite = picture ? Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f) : null;
                typeof(EveningEditionView).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(view, new object[] { page, sprite, false });
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)host.transform.Find("Page")); // the check reads where each text sits
                rows.AddRange(CheckCanvas(host.GetComponent<Canvas>(), picture ? "edition with picture" : "edition"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }

    /// <summary>UiContrastCheck logs one error per failing text; the gate turns each into a row.</summary>
    private static List<string> CheckCanvas(Canvas canvas, string label)
    {
        var found = new List<string>();
        void Handler(string message, string stack, LogType type)
        {
            if (type == LogType.Error && message.StartsWith("[TimeDesk]") && message.Contains("readability check"))
                found.Add($"{label}: {message}");
        }
        Application.logMessageReceived += Handler;
        IgnoreFailingLogs(true);
        try
        {
            float scale = canvas.GetComponent<CanvasScaler>() is CanvasScaler s && s.referenceResolution.y > 0f ? 1080f / s.referenceResolution.y : 1f;
            UiContrastCheck.Check(canvas, scale, null, null);
        }
        finally
        {
            IgnoreFailingLogs(false);
            Application.logMessageReceived -= Handler;
        }
        return found;
    }

    /// <summary>A test run must not fail on the errors UiContrastCheck logs (the gate reads them); a job run has no log scope and needs none.</summary>
    private static void IgnoreFailingLogs(bool on)
    {
        try
        {
            LogAssert.ignoreFailingMessages = on;
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static void SignPairs(List<string> rows)
    {
        foreach (var group in SignWords.GroupBy(w => w.File))
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(SignFolder + group.Key)), group.Key);
                foreach (var w in group)
                {
                    (Rgba ink, Rgba face) = WordAndFace(tex, w.X, w.Y, w.W, w.H);
                    Add(rows, $"AVAILABLE sign {group.Key} {w.Plate}", Contrast.Ratio(ink, face), 4.5f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }

    /// <summary>The face is the box's median colour; the word is the mean of the 3 % of pixels that differ most in luminance from it (its core, not its soft edge).</summary>
    private static (Rgba ink, Rgba face) WordAndFace(Texture2D tex, int x, int top, int w, int h)
    {
        Color32[] px = tex.GetPixels32();
        var box = new List<Color32>(w * h);
        for (int row = top; row < top + h; row++)
            for (int col = x; col < x + w; col++)
                box.Add(px[(tex.height - 1 - row) * tex.width + col]);
        float Median(Func<Color32, float> f)
        {
            float[] v = box.Select(f).OrderBy(a => a).ToArray();
            return v[v.Length / 2];
        }
        var face = new Color32((byte)Median(c => c.r), (byte)Median(c => c.g), (byte)Median(c => c.b), 255);
        double faceLum = Contrast.RelativeLuminance(ToRgba(face));
        Color32[] core = box.OrderByDescending(c => Math.Abs(Contrast.RelativeLuminance(ToRgba(c)) - faceLum)).Take(box.Count * 3 / 100).ToArray();
        var ink = new Rgba((float)core.Average(c => c.r) / 255f, (float)core.Average(c => c.g) / 255f, (float)core.Average(c => c.b) / 255f);
        return (ink, ToRgba(face));
    }

    private static Rgba ToRgba(Color32 c) => new Rgba(c.r / 255f, c.g / 255f, c.b / 255f);

    private static Rgba ToRgba(Color c) => new Rgba(c.r, c.g, c.b, c.a);

    private static void Add(List<string> rows, string name, double ratio, float need)
    {
        if (ratio + 0.005 < need)
            rows.Add($"{name}: {ratio:0.00}:1, needs {need:0.#}:1");
    }
}

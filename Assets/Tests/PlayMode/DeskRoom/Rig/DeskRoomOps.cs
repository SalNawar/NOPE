#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// The rig op <c>deskRoom</c> (D68, task desk-full-rest). With text "track" it
/// tracks the screen rect of every case paper lying on the desk now, as
/// <c>paper&lt;Index&gt;</c>, in the running frame sequence (frames.tsv), so a
/// make-room slide is judged by its frames. Any other text names a check: it
/// reads the desk's resting things (DeskController.Resting: the papers, then
/// the folder when it is out) and asserts <c>deskRoom.&lt;name&gt;.overlap</c>
/// (no two papers lie over each other by more than 25 percent of the smaller
/// one's area) and <c>deskRoom.&lt;name&gt;.mat</c> (every paper and the folder
/// lie wholly on the mat); it writes each rect to deskroom.tsv.
/// </summary>
public static class DeskRoomOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("deskRoom", DeskRoomOp);

    private static IEnumerator DeskRoomOp(QaRunner runner, QaStep step)
    {
        yield return null;
        DeskController desk = Object.FindAnyObjectByType<DeskController>(FindObjectsInactive.Exclude);
        if (desk == null)
        {
            runner.Assert("deskRoom." + step.name, "desk-full-rest", false, "no desk", "no DeskController is loaded.");
            yield break;
        }
        if (step.text == "track")
        {
            foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            {
                DeskDocument p = paper;
                if (p.Zone == DeskZone.Desk)
                    runner.Recorder.Track("paper" + p.Index, () => QaGame.ScreenRect(p.gameObject));
            }
            yield break;
        }
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "room" : step.name);
        if (step.text == "screen")
        {
            AssertOnScreen(runner, name);
            yield break;
        }
        var rects = new List<DeskRect>();
        desk.Resting(rects);
        DeskRect mat = DeskLayout.Mat.Rect;
        bool folderOut = FindFolderOut();
        int papers = rects.Count - (folderOut ? 1 : 0);
        float worst = 0f, off = 0f, paperWidth = 0f, stitchOff = 0f;
        DeskConfigSO[] configs = Resources.FindObjectsOfTypeAll<DeskConfigSO>();
        float inset = configs.Length > 0 ? configs[0].matStitchInset : 0f;
        var tsv = new StringBuilder();
        for (int i = 0; i < rects.Count; i++)
        {
            DeskRect a = rects[i];
            off = Mathf.Max(off, mat.CentreX - mat.Width / 2f - (a.CentreX - a.Width / 2f), a.CentreX + a.Width / 2f - (mat.CentreX + mat.Width / 2f),
                            mat.CentreY - mat.Height / 2f - (a.CentreY - a.Height / 2f), a.CentreY + a.Height / 2f - (mat.CentreY + mat.Height / 2f));
            tsv.AppendLine(string.Join("\t", name, i < papers ? "paper" : "folder", F(a.CentreX), F(a.CentreY), F(a.Width), F(a.Height)));
            if (i < papers)
            {
                paperWidth += a.Width;
                stitchOff = Mathf.Max(stitchOff, mat.CentreX - mat.Width / 2f + inset - (a.CentreX - a.Width / 2f), a.CentreX + a.Width / 2f - (mat.CentreX + mat.Width / 2f - inset));
            }
            for (int j = i + 1; j < papers; j++)
                if (i < papers)
                    worst = Mathf.Max(worst, Share(a, rects[j]));
        }
        File.AppendAllText(Path.Combine(runner.OutDir, "deskroom.tsv"), tsv.ToString());
        // the mat's width beside the open folder; where the papers are wider together, no split clears them and the smallest overlap is the best (FolderRoom)
        float free = folderOut ? mat.Width - rects[rects.Count - 1].Width : mat.Width;
        bool noRoom = paperWidth > free;
        runner.Assert($"deskRoom.{name}.overlap", "desk-full-rest", worst <= 0.25f || noRoom, $"{papers} papers {paperWidth * 1000f:0} mm wide, free mat {free * 1000f:0} mm{(noRoom ? " (no room)" : string.Empty)}, worst overlap {worst * 100f:0.0} %", "no two papers over 25 % of the smaller one's area, unless the mat has no room");
        runner.Assert($"deskRoom.{name}.stitch", "desk-rests-2", name != "after" || stitchOff <= 0.002f, $"{papers} papers, farthest past the stitch line (the mat inset {inset * 1000f:0} mm) {Mathf.Max(0f, stitchOff) * 1000f:0.0} mm", "every paper inside the mat's stitch line (only the check named after, the end of the make-room slide; the others are placed by the rig)");
        runner.Assert($"deskRoom.{name}.mat", "desk-full-rest", off <= 0.002f, $"{rects.Count} things, farthest off the mat {Mathf.Max(0f, off) * 1000f:0.0} mm", "every paper and the folder wholly on the mat");
    }

    /// <summary>Text "screen" (gp-permit-edge): asserts <c>deskRoom.&lt;name&gt;.screen</c>, every paper lying on the desk wholly inside the screen (2 px of grace), as the pointer camera sees it.</summary>
    private static void AssertOnScreen(QaRunner runner, string name)
    {
        float worst = 0f;
        int papers = 0;
        string worstPaper = "none";
        foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            Rect? r = paper.Zone == DeskZone.Desk ? QaGame.ScreenRect(paper.gameObject) : null;
            if (r == null)
                continue;
            papers++;
            float past = Mathf.Max(-r.Value.xMin, r.Value.xMax - Screen.width, -r.Value.yMin, r.Value.yMax - Screen.height);
            if (past > worst)
            {
                worst = past;
                worstPaper = paper.name;
            }
        }
        runner.Assert($"deskRoom.{name}.screen", "gp-permit-edge", worst <= 2f, $"{papers} papers on the desk at {Screen.width}x{Screen.height}, farthest past the screen edge {worst:0} px ({worstPaper})", "every paper on the desk wholly inside the screen");
    }

    private static bool FindFolderOut()
    {
        DeskRulebook book = Object.FindAnyObjectByType<DeskRulebook>(FindObjectsInactive.Exclude);
        return book != null && book.isActiveAndEnabled && !book.Pocketed;
    }

    private static string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);

    private static float Share(DeskRect a, DeskRect b)
    {
        float ix = Mathf.Min(a.CentreX + a.Width / 2f, b.CentreX + b.Width / 2f) - Mathf.Max(a.CentreX - a.Width / 2f, b.CentreX - b.Width / 2f);
        float iy = Mathf.Min(a.CentreY + a.Height / 2f, b.CentreY + b.Height / 2f) - Mathf.Max(a.CentreY - a.Height / 2f, b.CentreY - b.Height / 2f);
        return ix <= 0f || iy <= 0f ? 0f : ix * iy / Mathf.Min(a.Width * a.Height, b.Width * b.Height);
    }
}
#endif

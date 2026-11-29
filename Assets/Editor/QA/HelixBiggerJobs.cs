using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// The batch job of helix-bigger: rebuilds the office UI and the Home UI from the builders in the test checkout, so a scenario
/// measures the builders' current strips. It saves the scenes in that checkout only; the director rebuilds and commits the scenes.
/// </summary>
public static class HelixBiggerJobs
{
    private const string HomeScenePath = "Assets/Scenes/HomeScene.unity";

    /// <summary>Builds the Home UI in the Home scene, then the office UI (which opens and saves its own scene).</summary>
    public static void RebuildScenes()
    {
        EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);
        HomeSceneBuilder.Build();
        EditorSceneManager.SaveOpenScenes();
        OfficeSceneUIBuilder.Build();
    }
}

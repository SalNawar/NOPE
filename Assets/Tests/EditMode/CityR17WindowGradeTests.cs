using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

/// <summary>
/// city-41: the hall windows' city carries a warm grade (CityR17ConfigSO.windowGrade) so its deep day blue
/// does not read as night beside the warm hall. Read as source; each check fails when its part is reverted.
/// </summary>
public class CityR17WindowGradeTests
{
    private static string Read(string relative, [CallerFilePath] string here = "")
    {
        string path = File.Exists(relative) ? relative : Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", relative);
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    [Test]
    public void TheGrade_ReachesTheWindowShader_FromTheConfig()
    {
        StringAssert.Contains("public Color windowGrade = new Color(1f, 0.9f, 0.75f, 0.8f);", Read("Assets/Scripts/City/R17/CityR17ConfigSO.cs"));
        StringAssert.Contains("city.SetColor(GradeId, _config.windowGrade);", Read("Assets/Scripts/City/R17/CityR17Windows.cs"));
        StringAssert.Contains("* _Grade.rgb, _Grade.a);", Read("Assets/Shaders/City/R17/CityR17Window.shader"));
    }
}

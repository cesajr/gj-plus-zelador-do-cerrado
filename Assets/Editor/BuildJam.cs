using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// menu pra gerar a build do jogo sem abrir o build settings
// sai em Builds/Jogo (a pasta Builds ta no gitignore)
public static class BuildJam
{
    [MenuItem("Tools/Jam/Gerar Build (Windows)")]
    public static void Gerar()
    {
        // usa as cenas marcadas no build settings, na ordem
        string[] cenas = EditorBuildSettings.scenes.Where(c => c.enabled).Select(c => c.path).ToArray();
        if (cenas.Length == 0)
        {
            Debug.LogError("[BuildJam] nenhuma cena marcada no build settings");
            return;
        }

        string pasta = Path.GetFullPath("Builds/Jogo");
        Directory.CreateDirectory(pasta);

        var opcoes = new BuildPlayerOptions
        {
            scenes = cenas,
            locationPathName = Path.Combine(pasta, "ZeladorDoCerrado.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var relatorio = BuildPipeline.BuildPlayer(opcoes);
        Debug.Log("[BuildJam] resultado: " + relatorio.summary.result + " em " + pasta);
        if (relatorio.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorUtility.RevealInFinder(opcoes.locationPathName);
    }
}

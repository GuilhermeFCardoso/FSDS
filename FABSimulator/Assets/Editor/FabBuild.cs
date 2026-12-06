using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Build para Windows em Build/FABSimulator. O token do Cesium vai junto: so para uso pessoal.
public static class FabBuild
{
    [MenuItem("FAB/Gerar demo para Windows")]
    public static void Windows()
    {
        string pasta = Path.GetFullPath(System.Environment.GetEnvironmentVariable("FAB_BUILD") ?? "Build/FABSimulator");
        if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        var cenas = EditorBuildSettings.scenes.Where(c => c.enabled).Select(c => c.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = cenas,
            locationPathName = Path.Combine(pasta, "FAB Simulator.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var r = report.summary;
        Debug.Log($"[FabBuild] {r.result} em {r.totalTime.TotalMinutes:0.0} min, {r.totalSize / 1048576f:0} MB, erros {r.totalErrors}");
        if (r.result != BuildResult.Succeeded) { EditorApplication.Exit(1); return; }
        string token = Path.GetFullPath("cesium-ion-token.txt");
        if (File.Exists(token)) File.Copy(token, Path.Combine(pasta, "cesium-ion-token.txt"), true);
        else Debug.LogWarning("[FabBuild] cesium-ion-token.txt ausente: o terreno nao vai carregar");
    }
}

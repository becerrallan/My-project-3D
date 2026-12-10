using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildWindowsTool
{
    [MenuItem("Tools/Exportar Juego Windows (.exe)")]
    public static void BuildWindowsMenu()
    {
        BuildWindowsInternal(showDialog: true);
    }

    public static void BuildWindowsCLI()
    {
        bool ok = BuildWindowsInternal(showDialog: false);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    private static bool BuildWindowsInternal(bool showDialog)
    {
        string buildFolder = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Windows");
        Directory.CreateDirectory(buildFolder);
        string exePath = Path.Combine(buildFolder, "PistaCarrera.exe");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Prototype 1.unity" },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[BuildWindowsTool] Build Windows exitoso en: {exePath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Build Windows Listo",
                    $"El juego se exportó correctamente en:\n{buildFolder}\n\nRecuerda comprimir TODA la carpeta 'Windows' en un .zip para subirla (el .exe necesita su carpeta _Data y las .dll).",
                    "OK");
                EditorUtility.RevealInFinder(exePath);
            }
            return true;
        }
        else
        {
            Debug.LogError($"[BuildWindowsTool] Falló el build: {report.summary.result}");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Error en Build", $"Falló la exportación: {report.summary.result}. Revisa la Console.", "OK");
            }
            return false;
        }
    }
}

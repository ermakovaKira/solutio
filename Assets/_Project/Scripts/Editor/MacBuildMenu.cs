using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// Сборка игры под macOS одним пунктом меню: «Solutio → Собрать macOS».
    /// Результат: /Users/kira/Projects/solutio_доки/Solutio_macOS/Solutio.app.
    /// Сцены берутся из Build Settings (MainMenu и BattleMap должны быть включены).
    /// Только сборка: сцены, база и настройки проекта не меняются.
    /// </summary>
    public static class MacBuildMenu
    {
        private const string OutputFolder = "/Users/kira/Projects/solutio_доки/Solutio_macOS";
        private const string AppName = "Solutio.app";

        [MenuItem("Solutio/Собрать macOS")]
        public static void BuildMac()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlaying)
            {
                Debug.LogError("[MacBuild] Дождитесь окончания компиляции и выйдите из Play Mode.");
                return;
            }

            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError("[MacBuild] В Build Settings не включено ни одной сцены.");
                return;
            }

            Directory.CreateDirectory(OutputFolder);
            string appPath = Path.Combine(OutputFolder, AppName);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = appPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };

            Debug.Log($"[MacBuild] Сборка начата: {appPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[MacBuild] Готово: {appPath} ({summary.totalSize / (1024 * 1024)} МБ, ошибок 0).");
                EditorUtility.RevealInFinder(appPath);
            }
            else
            {
                Debug.LogError($"[MacBuild] Сборка не удалась: {summary.result}, ошибок {summary.totalErrors}.");
            }
        }

        private static string[] GetEnabledScenes()
        {
            System.Collections.Generic.List<string> result = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                {
                    result.Add(scene.path);
                }
            }

            return result.ToArray();
        }
    }
}

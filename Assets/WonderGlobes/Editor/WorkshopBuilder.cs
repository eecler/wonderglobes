using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WonderGlobes.Editor
{
    public static class WorkshopBuilder
    {
        private const string workshopScenePath = "Assets/WonderGlobes/Workshop.unity";
        private const string eveningScenePath = "Assets/WonderGlobes/Evening.unity";

        [MenuItem("Wonder Globes/Open Workshop")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(workshopScenePath);
        }

        [MenuItem("Wonder Globes/Open Evening Menu")]
        public static void OpenEvening()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(eveningScenePath);
        }

        [MenuItem("Wonder Globes/Build Windows x64")]
        public static void BuildWindows()
        {
            string path = EditorUtility.SaveFilePanel("Build Wonder Globes", "", "WonderGlobes", "exe");
            if (!string.IsNullOrEmpty(path))
                Build(BuildTarget.StandaloneWindows64, path, BuildOptions.None);
        }

        public static void BuildFromCli()
        {
            string[] args = Environment.GetCommandLineArgs();
            int output = Array.IndexOf(args, "-buildOutput");
            if (output < 0 || output + 1 == args.Length)
                throw new ArgumentException("Pass an output path to unity build.");
            var path = args[output + 1];
            var target = Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase)
                ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneOSX;
            Build(target, path, Array.IndexOf(args, "-wg-development") >= 0 ? BuildOptions.Development : BuildOptions.None,
                Array.IndexOf(args, "-wg-capture-build") >= 0);
        }

        public static void ValidateScene()
        {
            var scene = SceneManager.GetSceneByPath(workshopScenePath);
            bool openedForCheck = !scene.isLoaded;
            if (openedForCheck)
                scene = EditorSceneManager.OpenScene(workshopScenePath, OpenSceneMode.Additive);

            try
            {
                WorkshopGame game = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var node in root.GetComponentsInChildren<Transform>(true))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) != 0)
                            throw new InvalidOperationException("Missing script in the workshop scene on " + node.name);
                    if (root.TryGetComponent<WorkshopGame>(out var found))
                        game = found;
                }
                if (game == null || game.catalog == null || game.eyes == null || game.dome == null ||
                    game.globe == null || game.notebook == null || game.sockets.Length != 5 || game.tray == null ||
                    game.windowView == null || game.storageView == null || game.toolsView == null || game.globeView == null ||
                    game.staging == null || game.visitor == null || game.grainMaterial == null ||
                    game.pageTitle == null || game.pageNote == null || game.pageUpdate == null)
                    throw new InvalidOperationException("The workshop is missing required scene references.");
                game.catalog.Validate(game.shelf.Length);
                Debug.Log("Wonder Globes scene and catalog references verified.");
            }
            finally
            {
                if (openedForCheck) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Build(BuildTarget target, string path, BuildOptions options, bool capture = false)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new InvalidOperationException($"Unity does not have the player module for {target}.");
            ValidateScene();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { eveningScenePath, workshopScenePath },
                target = target,
                locationPathName = path,
                options = options,
                extraScriptingDefines = capture ? new[] { "WG_CAPTURE" } : Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Wonder Globes build failed for {target} with {report.summary.totalErrors} errors.");
            Debug.Log($"Wonder Globes {target} build succeeded at {report.summary.outputPath}.");
        }
    }
}

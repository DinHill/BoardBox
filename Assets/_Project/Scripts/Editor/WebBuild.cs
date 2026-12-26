using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BaseGame.EditorTools
{
    /// <summary>
    /// The web build, the only build players get (Board Box runs in phone and desktop browsers):
    /// Tools > BaseGame > Build Web, or headless with
    /// <c>-executeMethod BaseGame.EditorTools.WebBuild.BuildFromCommandLine</c>. Applies the web player settings
    /// (content hashes and native Brotli decoding through the Board Box Worker),
    /// switches the active platform to Web and builds every enabled scene in
    /// the build list to <c>Builds/Web</c>.
    /// </summary>
    public static class WebBuild
    {
        /// <summary>Folder the web player is written to (gitignored).</summary>
        public const string OutputPath = "Builds/Web";

        /// <summary>The player version written into PlayerSettings.bundleVersion on every web build.</summary>
        public const string Version = "0.0.1";

        // Assets/WebGLTemplates/BoardBox: the page around the game, with its loading screen.
        private const string Template = "PROJECT:BoardBox";
        private const string MenuPath = "Tools/BaseGame/Build Web";

        [MenuItem(MenuPath, priority = 40)]
        private static void BuildFromMenu()
        {
            BuildReport report = Build();
            if (report != null && report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>Batch-mode entry point: exits with 1 when the build fails.</summary>
        public static void BuildFromCommandLine()
        {
            BuildReport report = Build();
            if (report == null || report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Applies the web settings without building (also run by <see cref="Build"/>).</summary>
        public static void ApplySettings()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.WebGL.template = Template;
            // The page has its own loading screen, so nothing dark shows between it and the game.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.WebGL.showDiagnostics = false;
            // The room host runs the match in its tab: keep ticking while the tab is visible but unfocused.
            // Browsers still throttle hidden tabs, which turn timers and host migration must cover.
            PlayerSettings.runInBackground = true;
        }

        /// <summary>Builds the web player. Returns the report, or null when there is nothing to build.</summary>
        public static BuildReport Build()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[BaseGame] No scenes in the build list.");
                return null;
            }

            ApplySettings();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            string size = (summary.totalSize / (1024f * 1024f)).ToString("0.0");
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"[BaseGame] Web build done in {summary.totalTime.TotalSeconds:0}s: {size} MB in {OutputPath}.");
            else
                Debug.LogError($"[BaseGame] Web build {summary.result} with {summary.totalErrors} errors.");
            return report;
        }
    }
}

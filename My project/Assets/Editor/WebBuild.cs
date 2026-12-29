using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RocketSim.EditorTools
{
    // Builds the browser version into Build/Web. Used by the menu and by publish-web.ps1.
    public static class WebBuild
    {
        private const string Folder = "Build/Web";

        [MenuItem("Raket/Web-versie bouwen")]
        private static void BuildFromMenu()
        {
            if (Build()) EditorUtility.RevealInFinder(Folder + "/index.html");
        }

        // Entry for the command line; the exit code tells whether it worked.
        public static void BuildFromCommandLine() => EditorApplication.Exit(Build() ? 0 : 1);

        private static bool Build()
        {
            PlayerSettings.WebGL.template = "PROJECT:Raket";
            // GitHub Pages cannot unpack the files, so the page does it itself.
            PlayerSettings.WebGL.decompressionFallback = true;
            // New names for changed files, so a browser never keeps an old version.
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);

            var scenes = Array.FindAll(EditorBuildSettings.scenes, scene => scene.enabled);
            var report = BuildPipeline.BuildPlayer(scenes, Folder, BuildTarget.WebGL, BuildOptions.None);
            bool ok = report.summary.result == BuildResult.Succeeded;
            if (ok) Debug.Log($"Web-versie gebouwd in {Folder}.");
            else Debug.LogError($"Web-versie bouwen is mislukt met {report.summary.totalErrors} fout(en).");
            return ok;
        }
    }
}

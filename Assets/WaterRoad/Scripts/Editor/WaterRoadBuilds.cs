using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Windows builds: a headless dedicated server and the player client, from the same project.
    /// Menu: Water Road > Build Server / Build Client. CLI: -executeMethod WaterRoad.EditorTools.WaterRoadBuilds.BuildAll
    /// Output: Builds/Server/WaterRoadServer.exe and Builds/Client/WaterRoad.exe (gitignored).
    /// </summary>
    public static class WaterRoadBuilds
    {
        public const string ServerExe = "Builds/Server/WaterRoadServer.exe";
        public const string ClientExe = "Builds/Client/WaterRoad.exe";

        [MenuItem("Water Road/Build Server")]
        public static bool BuildServer() => Build(ServerExe, StandaloneBuildSubtarget.Server);

        [MenuItem("Water Road/Build Client")]
        public static bool BuildClient() => Build(ClientExe, StandaloneBuildSubtarget.Player);

        [MenuItem("Water Road/Build Server and Client")]
        public static void BuildAll()
        {
            bool ok = BuildServer() && BuildClient();
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Test builds beside the real ones (Builds/ServerTest, Builds/ClientTest), so a test never
        /// overwrites the builds the launcher plays. Tools/test-play.ps1 -Builds Test runs them.</summary>
        public static void BuildAllTest()
        {
            bool ok = Build("Builds/ServerTest/WaterRoadServer.exe", StandaloneBuildSubtarget.Server)
                && Build("Builds/ClientTest/WaterRoad.exe", StandaloneBuildSubtarget.Player);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Only the test client: for changes the server doesn't see (a cutscene's shots).</summary>
        public static void BuildClientTest()
        {
            bool ok = Build("Builds/ClientTest/WaterRoad.exe", StandaloneBuildSubtarget.Player);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(string exe, StandaloneBuildSubtarget subtarget)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            // The valley is generated, not committed: a fresh clone builds it first.
            if (!File.Exists(WorldBuilder.ScenePath)) WorldBuilder.Build();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { WorldBuilder.ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)subtarget,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[WaterRoad] build {subtarget} {s.result}: {exe}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:F0} s");
            if (s.result == BuildResult.Succeeded) File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe), "build.txt"), Stamp());
            return s.result == BuildResult.Succeeded;
        }

        /// <summary>The commit and time of this build, for bug reports (Runtime/Dev/BugReports.cs reads it beside the exe).</summary>
        static string Stamp()
        {
            string commit = "unknown commit";
            try
            {
                var git = new System.Diagnostics.ProcessStartInfo("git", "describe --always --dirty")
                    { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Directory.GetCurrentDirectory() };
                using var p = System.Diagnostics.Process.Start(git);
                string line = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit();
                if (p.ExitCode == 0 && line.Length > 0) commit = line;
            }
            catch (System.ComponentModel.Win32Exception) { }   // no git on this machine
            return $"{commit}, built {System.DateTime.Now:yyyy-MM-dd HH:mm}";
        }
    }
}

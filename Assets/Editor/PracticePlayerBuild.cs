using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeathWish.Client.Editor
{
    public static class PracticePlayerBuild
    {
        private const string MENU_SCENE = "Assets/DeathWish/Scenes/MainMenu.unity";
        private const string MATCH_SCENE = "Assets/DeathWish/Scenes/SyncTestScene.unity";
        private const string PLAYER_NAME = "deathwish-client.exe";
        private const string OUTPUT_MARKER = ".deathwish-practice-build";

        [MenuItem("Tools/DeathWish/Build Windows Practice Client")]
        public static void BuildWindows() => BuildWindows(false);

        [MenuItem("Tools/DeathWish/Build 3v3 Playtest Player")]
        public static void BuildTeamPlaytest() => BuildWindows(true);

        private static void BuildWindows(bool teamPlaytest)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length < 2 || scenes[0] != MENU_SCENE || scenes[1] != MATCH_SCENE)
            {
                throw new BuildFailedException("Enable MainMenu first and SyncTestScene second in the build scene list.");
            }

            string output = Path.GetFullPath(GetPlayerPath(teamPlaytest));
            string target = Path.GetDirectoryName(output);
            if (string.IsNullOrEmpty(target) || Directory.GetParent(target) == null)
            {
                throw new BuildFailedException("Choose a dedicated build folder below the volume root.");
            }
            ValidateDestination(target);

            string staging = target + ".building-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(staging);
            try
            {
                string stagedPlayer = Path.Combine(staging, PLAYER_NAME);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = stagedPlayer,
                    target = BuildTarget.StandaloneWindows64,
                    extraScriptingDefines = teamPlaytest ? new[] { "DEATHWISH_TEAM_PLAYTEST" } : Array.Empty<string>(),
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(stagedPlayer))
                {
                    throw new BuildFailedException("Windows practice build did not finish: " + report.summary.result);
                }
                File.WriteAllText(Path.Combine(staging, OUTPUT_MARKER), Application.unityVersion);
                Publish(staging, target);
                Debug.Log("Built Windows practice player at " + output);
            }
            finally
            {
                RemoveTemporaryBuild(staging, target, ".building-");
            }
        }

        private static string GetPlayerPath(bool teamPlaytest)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-practicePlayerOutput");
            if (index >= 0)
            {
                if (index + 1 >= args.Length || !string.Equals(Path.GetFileName(args[index + 1]), PLAYER_NAME, StringComparison.OrdinalIgnoreCase))
                {
                    throw new BuildFailedException("-practicePlayerOutput expects the path to " + PLAYER_NAME);
                }
                return Path.GetFullPath(args[index + 1]);
            }
            string project = Path.GetDirectoryName(Application.dataPath);
            string server = Path.GetFullPath(Path.Combine(project, "..", "deathwish-server"));
            string builds = Directory.Exists(server) ? Path.Combine(server, ".local") : Path.Combine(project, "Builds");
            return Path.Combine(builds, teamPlaytest ? "team-3v3-client" : "ffa-menu-client", PLAYER_NAME);
        }

        private static void Publish(string staging, string target)
        {
            if (!Directory.Exists(target))
            {
                Directory.Move(staging, target);
                return;
            }
            ValidateDestination(target);
            // Restore the old build if the new directory cannot be published, e.g. if a player is running.
            string previous = target + ".previous-" + Guid.NewGuid().ToString("N");
            Directory.Move(target, previous);
            try
            {
                Directory.Move(staging, target);
            }
            catch
            {
                Directory.Move(previous, target);
                throw;
            }
            RemoveTemporaryBuild(previous, target, ".previous-");
        }

        private static void ValidateDestination(string target)
        {
            if (!Directory.Exists(target))
            {
                return;
            }
            if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0 ||
                (!File.Exists(Path.Combine(target, OUTPUT_MARKER)) && Directory.EnumerateFileSystemEntries(target).Any()))
            {
                throw new BuildFailedException("Select an empty or previously generated practice build directory: " + target);
            }
        }

        private static void RemoveTemporaryBuild(string directory, string target, string suffix)
        {
            string absolute = Path.GetFullPath(directory);
            string prefix = target + suffix;
            if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(absolute.Substring(prefix.Length), "N", out _))
            {
                throw new InvalidOperationException("Unexpected temporary build directory: " + absolute);
            }
            if (!Directory.Exists(absolute)) return;
            try
            {
                if ((File.GetAttributes(absolute) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("The directory is a filesystem link.");
                }
                Directory.Delete(absolute, true);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not clean up " + absolute + ". " + error.Message);
            }
        }
    }
}

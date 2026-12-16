using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RoadCombat.Editor
{
    /// <summary>
    /// iOS Xcode project export entry point (M0.03). Invoke from batchmode with
    /// -executeMethod RoadCombat.Editor.IosBuild.ExportDevelopment.
    /// Does not run xcodebuild; the parent pipeline builds the exported project.
    /// </summary>
    public static class IosBuild
    {
        private const string BuildTargetName = "iOS";

        /// <summary>Exports a clean iOS Xcode project to Builds/iOS.</summary>
        public static void ExportDevelopment()
        {
            MobileBuild.Run("iOS ExportDevelopment", ExportDevelopmentInternal);
        }

        private static void ExportDevelopmentInternal()
        {
            var outputDirectory = Path.Combine(MobileBuild.ProjectRoot, "Builds", BuildTargetName);
            MobileBuild.ValidateUnityVersion();
            MobileBuild.PrepareBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            var scenes = MobileBuild.CollectEnabledScenes();
            MobileBuild.ApplySharedBaseline();
            MobileBuild.ApplyIosBaseline();

            // Clean export: never reuse stale Xcode output across commits.
            if (Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputDirectory,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.Development,
            };

            // Team ID is local machine configuration: take it from the environment for this export
            // only, then restore the project value so no personal team ID is left in ProjectSettings.
            var teamIdVariable = MobileBuild.IosTeamIdVariable;
            var teamId = Environment.GetEnvironmentVariable(teamIdVariable);
            var previousTeamId = PlayerSettings.iOS.appleDeveloperTeamID;
            if (string.IsNullOrEmpty(teamId))
            {
                Debug.LogWarning(
                    "[RoadCombat.Build] " + teamIdVariable +
                    " is not set; keeping the existing iOS developer team ID.");
                teamId = null;
            }

            try
            {
                if (teamId != null)
                {
                    PlayerSettings.iOS.appleDeveloperTeamID = teamId;
                }

                MobileBuild.ExecutePlayerBuild(
                    BuildTargetName, "development", outputDirectory, outputDirectory, scenes, options);
            }
            finally
            {
                if (teamId != null)
                {
                    PlayerSettings.iOS.appleDeveloperTeamID = previousTeamId;
                }
            }
        }
    }
}

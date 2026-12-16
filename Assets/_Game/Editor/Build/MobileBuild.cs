using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadCombat.Editor
{
    /// <summary>
    /// Shared validation, baseline PlayerSettings and build-report helpers for the Android and iOS builds (M0.03).
    /// </summary>
    internal static class MobileBuild
    {
        internal const string RequiredUnityVersion = "6000.7.0f1";
        internal const string ApplicationId = "com.example.roadcombat";
        internal const string BundleVersion = "0.1.0";
        internal const int AndroidVersionCode = 1;
        internal const string IosBuildNumber = "1";
        internal const string IosMinimumDeploymentTarget = "16.0";
        internal const string IosTeamIdVariable = "ROADCOMBAT_IOS_TEAM_ID";

        internal static string ProjectRoot
        {
            get { return Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)); }
        }

        /// <summary>Runs a build entry point, logging failures and setting the batchmode exit code.</summary>
        internal static void Run(string buildName, Action buildAction)
        {
            try
            {
                buildAction();
                Debug.Log("[RoadCombat.Build] " + buildName + " succeeded.");
                ExitBatch(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[RoadCombat.Build] " + buildName + " failed: " + exception);
                ExitBatch(1);
            }
        }

        private static void ExitBatch(int exitCode)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }

        internal static void ValidateUnityVersion()
        {
            var actualVersion = Application.unityVersion;
            if (!string.Equals(actualVersion, RequiredUnityVersion, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Unity version mismatch: required " + RequiredUnityVersion + ", running " + actualVersion + ".");
            }
        }

        internal static void PrepareBuildTarget(BuildTargetGroup group, BuildTarget target)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                throw new InvalidOperationException(target + " build support is not installed in this Unity Editor.");
            }

            if (EditorUserBuildSettings.activeBuildTarget != target &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(group, target))
            {
                throw new InvalidOperationException("Failed to switch active build target to " + target + ".");
            }
        }

        internal static string[] CollectEnabledScenes()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes == null || scenes.Length == 0)
            {
                throw new InvalidOperationException("No scenes are configured in EditorBuildSettings.");
            }

            var enabledScenes = new List<string>();
            foreach (var scene in scenes)
            {
                if (!scene.enabled)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(scene.path))
                {
                    throw new InvalidOperationException("An enabled scene in EditorBuildSettings has an empty path.");
                }

                if (!File.Exists(Path.Combine(ProjectRoot, scene.path)))
                {
                    throw new InvalidOperationException("Enabled build scene is missing on disk: " + scene.path);
                }

                enabledScenes.Add(scene.path);
            }

            if (enabledScenes.Count == 0)
            {
                throw new InvalidOperationException("No enabled scenes in EditorBuildSettings.");
            }

            return enabledScenes.ToArray();
        }

        internal static string EnsureOutputDirectory(string platform)
        {
            var directory = Path.Combine(ProjectRoot, "Builds", platform);
            Directory.CreateDirectory(directory);
            return directory;
        }

        internal static string RequireEnvironmentVariable(string name)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException("Required environment variable is not set: " + name);
            }
            return value;
        }

        internal static void ApplySharedBaseline()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.bundleVersion = BundleVersion;

            // Both landscape directions only: auto-rotation restricted to landscape left/right.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        internal static void ApplyAndroidBaseline()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.Android.bundleVersionCode = AndroidVersionCode;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.Android,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        }

        internal static void ApplyIosBaseline()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetOSVersionString = IosMinimumDeploymentTarget;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, ApplicationId);
            PlayerSettings.iOS.buildNumber = IosBuildNumber;
            // iOS supports Metal only; leave the graphics API list at its default (Metal).
            // Setting an explicit single-entry list logs a warning in Unity 6000.7 and falls back to default anyway.
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        }

        /// <summary>
        /// Runs BuildPipeline.BuildPlayer, writes Builds/&lt;platform&gt;/build-report.json and fails on an
        /// unsuccessful report or a missing artifact.
        /// </summary>
        internal static void ExecutePlayerBuild(
            string targetName,
            string variant,
            string reportDirectory,
            string artifactPath,
            string[] scenes,
            BuildPlayerOptions options)
        {
            var report = BuildPipeline.BuildPlayer(options);
            if (report == null)
            {
                throw new InvalidOperationException(targetName + " build returned no BuildReport.");
            }

            var summary = report.summary;
            var succeeded = summary.result == BuildResult.Succeeded;

            long artifactBytes;
            string artifactSha256;
            ComputeArtifactMetrics(artifactPath, out artifactBytes, out artifactSha256);

            var metadata = new BuildReportMetadata
            {
                result = summary.result.ToString(),
                target = targetName,
                variant = variant,
                unityVersion = Application.unityVersion,
                timestampUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                gitCommit = TryGetGitCommit() ?? "unknown",
                outputPath = RelativePath(ProjectRoot, artifactPath),
                artifactType = Directory.Exists(artifactPath) ? "directory" : "file",
                artifactBytes = artifactBytes,
                artifactSha256 = artifactSha256 ?? string.Empty,
                applicationId = ApplicationId,
                bundleVersion = BundleVersion,
                scenes = string.Join(";", scenes),
                totalErrors = summary.totalErrors,
                totalWarnings = summary.totalWarnings,
                errorSummary = succeeded ? string.Empty : report.SummarizeErrors(),
            };
            File.WriteAllText(Path.Combine(reportDirectory, "build-report.json"), JsonUtility.ToJson(metadata, true));

            if (!succeeded)
            {
                throw new InvalidOperationException(
                    targetName + " build " + summary.result + ": " + report.SummarizeErrors());
            }

            if (!File.Exists(artifactPath) && !Directory.Exists(artifactPath))
            {
                throw new InvalidOperationException(
                    targetName + " build reported success but the artifact is missing: " + artifactPath);
            }
        }

        private static void ComputeArtifactMetrics(string artifactPath, out long artifactBytes, out string artifactSha256)
        {
            artifactBytes = 0;
            artifactSha256 = null;

            if (File.Exists(artifactPath))
            {
                using (var stream = File.OpenRead(artifactPath))
                using (var sha = SHA256.Create())
                {
                    artifactBytes = stream.Length;
                    artifactSha256 = ToHex(sha.ComputeHash(stream));
                }
                return;
            }

            if (!Directory.Exists(artifactPath))
            {
                return;
            }

            var files = new List<string>();
            CollectRegularFiles(artifactPath, files);
            files.Sort(StringComparer.Ordinal);

            var manifest = new StringBuilder();
            using (var sha = SHA256.Create())
            {
                foreach (var file in files)
                {
                    artifactBytes += new FileInfo(file).Length;
                    string fileHash;
                    using (var stream = File.OpenRead(file))
                    using (var fileSha = SHA256.Create())
                    {
                        fileHash = ToHex(fileSha.ComputeHash(stream));
                    }
                    manifest.Append(RelativePath(artifactPath, file)).Append(':').Append(fileHash).Append('\n');
                }

                // Directory artifact digest: SHA256 over the sorted "relativePath:fileSha256" manifest.
                artifactSha256 = ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(manifest.ToString())));
            }
        }

        private static void CollectRegularFiles(string directory, List<string> files)
        {
            foreach (var file in Directory.GetFiles(directory))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                {
                    files.Add(file);
                }
            }

            foreach (var subdirectory in Directory.GetDirectories(directory))
            {
                if ((File.GetAttributes(subdirectory) & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }
                CollectRegularFiles(subdirectory, files);
            }
        }

        private static string TryGetGitCommit()
        {
            try
            {
                var startInfo = new System.Diagnostics.ProcessStartInfo("git", "rev-parse HEAD")
                {
                    WorkingDirectory = ProjectRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                };

                using (var process = System.Diagnostics.Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return null;
                    }

                    if (!process.WaitForExit(10000))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                            // Best effort only.
                        }
                        return null;
                    }

                    var output = process.StandardOutput.ReadToEnd().Trim();
                    return process.ExitCode == 0 && output.Length > 0 ? output : null;
                }
            }
            catch
            {
                return null;
            }
        }

        private static string RelativePath(string root, string path)
        {
            var fullRoot = Path.GetFullPath(root);
            var fullPath = Path.GetFullPath(path);
            var prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullRoot
                : fullRoot + Path.DirectorySeparatorChar;

            if (string.Equals(fullPath, fullRoot, StringComparison.Ordinal))
            {
                return ".";
            }

            if (fullPath.StartsWith(prefix, StringComparison.Ordinal))
            {
                return fullPath.Substring(prefix.Length).Replace('\\', '/');
            }

            return fullPath.Replace('\\', '/');
        }

        private static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }
    }

    /// <summary>Metadata written to Builds/&lt;platform&gt;/build-report.json.</summary>
    [Serializable]
    internal sealed class BuildReportMetadata
    {
        public string result;
        public string target;
        public string variant;
        public string unityVersion;
        public string timestampUtc;
        public string gitCommit;
        public string outputPath;
        public string artifactType;
        public long artifactBytes;
        public string artifactSha256;
        public string applicationId;
        public string bundleVersion;
        public string scenes;
        public int totalErrors;
        public int totalWarnings;
        public string errorSummary;
    }
}

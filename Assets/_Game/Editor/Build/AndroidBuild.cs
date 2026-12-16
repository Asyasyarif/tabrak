using System;
using System.IO;
using UnityEditor;

namespace RoadCombat.Editor
{
    /// <summary>
    /// Android build entry points (M0.03). Invoke from batchmode with
    /// -executeMethod RoadCombat.Editor.AndroidBuild.BuildDebug or .BuildRelease.
    /// </summary>
    public static class AndroidBuild
    {
        private const string BuildTargetName = "Android";
        private const string KeystorePathVariable = "ROADCOMBAT_ANDROID_KEYSTORE_PATH";
        private const string KeystorePassVariable = "ROADCOMBAT_ANDROID_KEYSTORE_PASS";
        private const string KeyAliasVariable = "ROADCOMBAT_ANDROID_KEY_ALIAS";
        private const string KeyPassVariable = "ROADCOMBAT_ANDROID_KEY_PASS";

        /// <summary>Builds a development APK to Builds/Android/road-combat-debug.apk.</summary>
        public static void BuildDebug()
        {
            MobileBuild.Run("Android BuildDebug", BuildDebugInternal);
        }

        /// <summary>Builds a signed release AAB to Builds/Android/road-combat-release.aab.</summary>
        public static void BuildRelease()
        {
            MobileBuild.Run("Android BuildRelease", BuildReleaseInternal);
        }

        private static void BuildDebugInternal()
        {
            var outputDirectory = MobileBuild.EnsureOutputDirectory(BuildTargetName);
            MobileBuild.ValidateUnityVersion();
            MobileBuild.PrepareBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var scenes = MobileBuild.CollectEnabledScenes();
            MobileBuild.ApplySharedBaseline();
            MobileBuild.ApplyAndroidBaseline();

            var artifactPath = Path.Combine(outputDirectory, "road-combat-debug.apk");
            if (File.Exists(artifactPath))
            {
                File.Delete(artifactPath);
            }

            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = artifactPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };

            MobileBuild.ExecutePlayerBuild(
                BuildTargetName, "debug", outputDirectory, artifactPath, scenes, options);
        }

        private static void BuildReleaseInternal()
        {
            // Explicit opt-in signing; fail before touching any build state when missing. Never log values.
            var keystorePath = MobileBuild.RequireEnvironmentVariable(KeystorePathVariable);
            var keystorePass = MobileBuild.RequireEnvironmentVariable(KeystorePassVariable);
            var keyAlias = MobileBuild.RequireEnvironmentVariable(KeyAliasVariable);
            var keyPass = MobileBuild.RequireEnvironmentVariable(KeyPassVariable);
            if (!Path.IsPathRooted(keystorePath))
            {
                keystorePath = Path.Combine(MobileBuild.ProjectRoot, keystorePath);
            }
            if (!File.Exists(keystorePath))
            {
                throw new InvalidOperationException("Android keystore file not found: " + keystorePath);
            }

            var outputDirectory = MobileBuild.EnsureOutputDirectory(BuildTargetName);
            MobileBuild.ValidateUnityVersion();
            MobileBuild.PrepareBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var scenes = MobileBuild.CollectEnabledScenes();
            MobileBuild.ApplySharedBaseline();
            MobileBuild.ApplyAndroidBaseline();

            var artifactPath = Path.Combine(outputDirectory, "road-combat-release.aab");
            if (File.Exists(artifactPath))
            {
                File.Delete(artifactPath);
            }

            EditorUserBuildSettings.buildAppBundle = true;
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = artifactPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            // Restore signing fields afterwards so release secrets are not left in ProjectSettings.asset.
            var previousUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            var previousKeystoreName = PlayerSettings.Android.keystoreName;
            var previousKeystorePass = PlayerSettings.Android.keystorePass;
            var previousKeyaliasName = PlayerSettings.Android.keyaliasName;
            var previousKeyaliasPass = PlayerSettings.Android.keyaliasPass;
            try
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystorePath;
                PlayerSettings.Android.keystorePass = keystorePass;
                PlayerSettings.Android.keyaliasName = keyAlias;
                PlayerSettings.Android.keyaliasPass = keyPass;

                MobileBuild.ExecutePlayerBuild(
                    BuildTargetName, "release", outputDirectory, artifactPath, scenes, options);
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = previousUseCustomKeystore;
                PlayerSettings.Android.keystoreName = previousKeystoreName;
                PlayerSettings.Android.keystorePass = previousKeystorePass;
                PlayerSettings.Android.keyaliasName = previousKeyaliasName;
                PlayerSettings.Android.keyaliasPass = previousKeyaliasPass;
            }
        }
    }
}

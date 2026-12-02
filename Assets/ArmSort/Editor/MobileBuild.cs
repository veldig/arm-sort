using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArmSort.EditorTools
{
    // Arm Sort > Build Android (AAB) and Arm Sort > Build iOS (Xcode project).
    // Applies store-ready player settings first, so the builds are repeatable.
    static class MobileBuild
    {
        const string IconPath = "Assets/ArmSort/Icon/AppIcon.png";
        const string Version = "1.0.0";
        const int BuildNumber = 1;

        [MenuItem("Arm Sort/Apply Store Settings")]
        public static void ApplySettings()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            // App icon from the 1024 px master (store icon too).
            var imp = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Default || imp.npotScale != TextureImporterNPOTScale.None || imp.mipmapEnabled))
            {
                imp.textureType = TextureImporterType.Default;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            // Android: Google Play requires AAB, 64-bit, and target API 36 for new apps.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)24;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.bundleVersionCode = BuildNumber;
            EditorUserBuildSettings.buildAppBundle = true;

            // iOS
            PlayerSettings.iOS.buildNumber = BuildNumber.ToString();
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresFullScreen = true;

            AssetDatabase.SaveAssets();
            Debug.Log("Arm Sort store settings applied (v" + Version + ", build " + BuildNumber + ").");
        }

        [MenuItem("Arm Sort/Build Android (AAB)")]
        static void BuildAndroid()
        {
            ApplySettings();
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystorePass))
            {
                EditorUtility.DisplayDialog("Upload key needed",
                    "Open Edit > Project Settings > Player > Android > Publishing Settings, click Keystore Manager, " +
                    "create a new keystore (save it outside the project, back it up, remember the passwords), " +
                    "then run Arm Sort > Build Android (AAB) again.\n\nUnity forgets the passwords when it restarts, so re-enter them there before each build.",
                    "OK");
                SettingsService.OpenProjectSettings("Project/Player");
                return;
            }
            Build(BuildTarget.Android, "Builds/Android/ArmSort-" + Version + ".aab");
        }

        [MenuItem("Arm Sort/Build iOS (Xcode)")]
        static void BuildIOS()
        {
            ApplySettings();
            Build(BuildTarget.iOS, "Builds/iOS");
        }

        static void Build(BuildTarget target, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var scenes = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < scenes.Length; i++) scenes[i] = EditorBuildSettings.scenes[i].path;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = output, target = target, options = BuildOptions.None,
            });
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Arm Sort {target} build done: {output} ({report.summary.totalSize / 1024 / 1024} MB)");
                EditorUtility.RevealInFinder(output);
            }
            else Debug.LogError($"Arm Sort {target} build failed: {report.summary.result}");
        }
    }

#if UNITY_IOS
    // No custom encryption, so App Store Connect can skip the export compliance question.
    static class IosPlist
    {
        [UnityEditor.Callbacks.PostProcessBuild]
        static void OnPostprocess(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
        }
    }
#endif
}

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;

using UnityEngine.XR.Management;
using RealityStrike.Application;

using UnityEditor.XR.ARCore;

namespace RealityStrike.Editor
{
    public static partial class M1
    {
        const string Root = "Assets/_Game/";
        static readonly string[] Names = { "Bootstrap", Bootstrapper.Destination, "Lobby",
            "Calibration", "ARGameplay", "NetworkSandbox", "Results" };

        [MenuItem("Reality Strike/Prepare M4")]
        public static void Prepare()
        {
            if (!UnityEngine.Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PrepareAssets();
        }

        static void PrepareAssets()
        {
            PlayerSettings.bundleVersion = "0.4.1";
            PlayerSettings.Android.bundleVersionCode = 7;
            PrepareTraining(); PrepareSandbox();
            EditorBuildSettings.scenes = Names.Select(n =>
                new EditorBuildSettingsScene(Root + "Scenes/" + n + ".unity", true)).ToArray();
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path);
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                out XRGeneralSettingsPerBuildTarget settings))
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, Root + "Config/XRSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, settings, true);
            }
            Provider(settings, BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            Provider(settings, BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            var ar = ARCoreSettings.GetOrCreateSettings();
            if (!AssetDatabase.Contains(ar))
                AssetDatabase.CreateAsset(ar, Root + "Config/ARCore.asset");
            ar.requirement = ARCoreSettings.Requirement.Optional;
            ar.depth = ARCoreSettings.Requirement.Optional;
            ARCoreSettings.currentSettings = ar;
            EditorUtility.SetDirty(ar);
            AssetDatabase.SaveAssets();
            Debug.Log("M4 prepared");
        }

        static void Provider(XRGeneralSettingsPerBuildTarget settings, BuildTargetGroup group, string type)
        {
            if (!settings.HasManagerSettingsForBuildTarget(group))
                settings.CreateDefaultManagerSettingsForBuildTarget(group);
            var general = settings.SettingsForBuildTarget(group);
            general.InitManagerOnStart = false;
            var manager = settings.ManagerSettingsForBuildTarget(group);
            if (!manager.activeLoaders.Any(l => l && l.GetType().FullName == type) &&
                !XRPackageMetadataStore.AssignLoader(manager, type, group))
                throw new BuildFailedException("Cannot assign " + type);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(settings);
        }

        [MenuItem("Reality Strike/Build Android development APK")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Switch to Android in Build Profiles first.");
            if (!UnityEngine.Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepareAssets();
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            Directory.CreateDirectory("Builds/Android");
            const string apk = "Builds/Android/RealityStrike-M4-DroneRush.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.Android, locationPathName = apk,
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk))
                throw new BuildFailedException("M4 APK failed");
        }

        [MenuItem("Reality Strike/Build iOS Xcode project")]
        public static void BuildiOS()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                throw new BuildFailedException("Switch to iOS in Build Profiles first.");
            if (!UnityEngine.Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepareAssets();
            PlayerSettings.iOS.buildNumber = "7";
            if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.locationUsageDescription))
                PlayerSettings.iOS.locationUsageDescription = "Optional local GPS positioning tracks outdoor arena movement without storing location history.";
            const string iosProject = "Builds/iOS";
            Directory.CreateDirectory(iosProject);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.iOS, locationPathName = iosProject,
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded ||
                !File.Exists(Path.Combine(iosProject, "Unity-iPhone.xcodeproj/project.pbxproj")))
                throw new BuildFailedException("M4 iOS Xcode export failed");
        }
    }
}



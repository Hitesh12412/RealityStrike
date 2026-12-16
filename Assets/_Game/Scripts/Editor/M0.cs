using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using RealityStrike.Application;
using SafeArea = RealityStrike.Presentation.SafeArea;
using UnityEditor.XR.ARCore;

namespace RealityStrike.Editor
{
    public static class M0
    {
        const string Root = "Assets/_Game/";
        const string Panel = Root + "Prefabs/Launch.prefab";
        static readonly string[] Names = { "Bootstrap", Bootstrapper.Destination, "Lobby",
            "Calibration", "ARGameplay", "NetworkSandbox", "Results" };

        [MenuItem("Reality Strike/Prepare M0")]
        public static void Prepare()
        {
            if (!UnityEngine.Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PrepareAssets();
        }

        static void PrepareAssets()
        {
            if (PlayerSettings.bundleVersion == "4.0.5") PlayerSettings.bundleVersion = "0.0.1";
            foreach (string name in Names)
            {
                string path = Root + "Scenes/" + name + ".unity";
                if (File.Exists(path)) continue;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (name == Names[0] || name == Names[1])
                {
                    var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                    camera.tag = "MainCamera";
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color32(8, 17, 33, 255);
                    if (name == Names[0]) new GameObject("Bootstrap", typeof(Bootstrapper));
                    else
                    {
                        if (!File.Exists(Panel)) CreatePanel();
                        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Panel));
                    }
                }
                if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException(path);
            }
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
            Debug.Log("M0 prepared");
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

        static void CreatePanel()
        {
            var root = new GameObject("Launch", typeof(Canvas), typeof(CanvasScaler));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var area = new GameObject("Safe Area", typeof(RectTransform), typeof(SafeArea));
            area.transform.SetParent(root.transform, false);
            Label(area.transform, "R E A L I T Y    /    S T R I K E", 56, 40, Color.white);
            Label(area.transform, "M0     /     LAUNCH OK", 26, -50, new Color32(55, 242, 216, 255));
            PrefabUtility.SaveAsPrefabAsset(root, Panel);
            Object.DestroyImmediate(root);
        }

        static void Label(Transform parent, string value, int size, int y, Color color)
        {
            var text = new GameObject(value.Replace("/", "-"), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0, .5f);
            rect.anchorMax = new Vector2(1, .5f);
            rect.sizeDelta = new Vector2(-48, 100);
            rect.anchoredPosition = new Vector2(0, y);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = value;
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
            const string apk = "Builds/Android/RealityStrike-dev.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.Android, locationPathName = apk,
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk))
                throw new BuildFailedException("M0 APK failed");
        }
    }
}



using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using Unity.XR.CoreUtils;
using RealityStrike.AR;
using RealityStrike.Effects;
using RealityStrike.Gameplay;
using RealityStrike.Presentation;
using SafeArea = RealityStrike.Presentation.SafeArea;

namespace RealityStrike.Editor
{
    public static partial class M1
    {
        const string Art = Root + "Art/";
        static readonly string[] ModelsPaths = {Root + "Prefabs/Sunbeam.prefab",
            Root + "Prefabs/StrikerL.prefab", Root + "Prefabs/CometM.prefab", Root + "Prefabs/Viper2011.prefab"};
        const string Marker = Root + "Prefabs/Orbit.prefab";
        const string Shield = Root + "Prefabs/Shield.prefab";
        const string Loot = Root + "Prefabs/Loot.prefab";
        const string Rules = Root + "Config/Training.asset";
        const string MenuScene = Root + "Scenes/MainMenu.unity";
        const string GameScene = Root + "Scenes/ARGameplay.unity";

        static T Asset<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new BuildFailedException("Missing " + path);

        [MenuItem("Reality Strike/Rebuild training models")]
        public static void Models()
        {
            for (int i=0;i<ModelsPaths.Length;i++) BlasterView.CreatePrefab(ModelsPaths[i],i);
            TargetView.CreatePrefab(Marker);
            ShieldView.CreatePrefab(Shield);
            LootView.CreatePrefab(Loot);
            AssetDatabase.SaveAssets();
        }

        static void PrepareSandbox()
        {
            const string path=Root+"Scenes/NetworkSandbox.unity";
            EditorSceneManager.OpenScene(path);
            if (Object.FindAnyObjectByType<RoomScreen>()) return;
            if (!Camera.main) CreateCamera();
            var canvas=Overlay(out var safe);
            canvas.gameObject.AddComponent<RoomScreen>().Configure(
                Asset<Font>(Art+"Fonts/barlow/Barlow-SemiBold.ttf"),
                Asset<Font>(Art+"Fonts/tomorrow/Tomorrow-BlackItalic.ttf"),safe);
            Save(path);
        }

        static void PrepareTraining()
        {
            Models();
            if (!File.Exists(Rules)) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<TrainingConfig>(),Rules);
            foreach (string preset in new[] {"Mobile", "PC"})
            {
                var data = Asset<UniversalRendererData>("Assets/SourceFiles/Settings/" + preset + "_Renderer.asset");
                AddFeature<ARCommandBufferSupportRendererFeature>(data);
                AddFeature<ARBackgroundRendererFeature>(data);
            }

            // Upgrade only the original M0 placeholders. Later builds retain scene edits.
            var body = Asset<Font>(Art + "Fonts/barlow/Barlow-SemiBold.ttf");
            var display = Asset<Font>(Art + "Fonts/tomorrow/Tomorrow-BlackItalic.ttf");
            if (File.Exists(MenuScene)) EditorSceneManager.OpenScene(MenuScene);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if (!Object.FindAnyObjectByType<TrainingMenu>())
            {
                var old = GameObject.Find("Launch");
                if (old && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old) == Root + "Prefabs/Launch.prefab")
                    Object.DestroyImmediate(old);
                if (!Camera.main) CreateCamera();
                var canvas = Overlay(out var safe);
                canvas.gameObject.AddComponent<TrainingMenu>().Configure(body,display,Asset<Texture2D>(Art+"Arena.png"),safe);
                Save(MenuScene);
            }
            AssignModels(Object.FindAnyObjectByType<TrainingMenu>(),MenuScene);
            if (File.Exists(GameScene)) EditorSceneManager.OpenScene(GameScene);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var existing = Object.FindAnyObjectByType<TrainingController>();
            if (existing)
            {
                EnsureArManagers(existing);
                AssignModels(existing,GameScene);
                return;
            }
            var source = CreateSource(out var frame);
            var ui = Overlay(out var insets);
            var touch = new GameObject("Tap surface",typeof(RectTransform),typeof(Image),typeof(TrainingHud));
            var rect = (RectTransform)touch.transform;
            rect.SetParent(ui.transform,false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            touch.GetComponent<Image>().color = Color.clear;
            ui.gameObject.AddComponent<TrainingController>().Configure(source,frame,insets,
                touch.GetComponent<TrainingHud>(),body,display,Asset<TrainingConfig>(Rules),
                Asset<GameObject>(Marker).GetComponent<TargetView>());
            AssignModels(ui.GetComponent<TrainingController>(),GameScene);
            Save(GameScene);
        }

        static void AssignModels(Object owner, string path)
        {
            var serialized = new SerializedObject(owner);
            var array = serialized.FindProperty("loadout");
            array.arraySize = ModelsPaths.Length;
            for (int i=0;i<array.arraySize;i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue =
                    Asset<GameObject>(ModelsPaths[i]).GetComponent<BlasterView>();
            var shieldProp = serialized.FindProperty("shieldPrefab");
            if (shieldProp != null)
                shieldProp.objectReferenceValue = Asset<GameObject>(Shield).GetComponent<ShieldView>();
            var lootProp = serialized.FindProperty("lootPrefab");
            if (lootProp != null)
                lootProp.objectReferenceValue = Asset<GameObject>(Loot).GetComponent<LootView>();
            if (serialized.ApplyModifiedPropertiesWithoutUndo()) Save(path);
        }

        static void Save(string path)
        {
            if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),path))
                throw new BuildFailedException("Cannot save " + path);
        }

        static void AddFeature<T>(UniversalRendererData renderer) where T : ScriptableRendererFeature
        {
            if (renderer.rendererFeatures.Any(f => f is T)) return;
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(feature,renderer);
            renderer.rendererFeatures.Add(feature);
            EditorUtility.SetDirty(renderer);
        }

        static Canvas Overlay(out RectTransform safe)
        {
            new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            var root = new GameObject("Interface",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = root.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1280,720);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            safe = (RectTransform)new GameObject("Safe Area",typeof(RectTransform),typeof(SafeArea)).transform;
            safe.SetParent(root.transform,false);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.sizeDelta = Vector2.zero;
            return canvas;
        }

        static Camera CreateCamera()
        {
            var camera = new GameObject("Main Camera",typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(8,23,39,255);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 25;
            camera.allowHDR = false;
            return camera;
        }

        static TrainingCamera CreateSource(out RectTransform frame)
        {
            var sessionRoot = new GameObject("AR Session");
            var session = sessionRoot.AddComponent<ARSession>();
            session.enabled = false;
            session.attemptUpdate = true;
            sessionRoot.AddComponent<ARInputManager>().enabled = false;

            var root = new GameObject("XR Origin");
            var origin = root.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform,false);
            var view = CreateCamera();
            view.transform.SetParent(offset.transform,false);
            view.gameObject.AddComponent<AudioListener>();
            view.gameObject.AddComponent<ARCameraManager>().enabled = false;
            view.gameObject.AddComponent<ARCameraBackground>().enabled = false;
            var driver = view.gameObject.AddComponent<TrackedPoseDriver>();
            driver.enabled = false;
            var position = new InputAction("Position",binding:"<XRHMD>/centerEyePosition",expectedControlType:"Vector3");
            position.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotation = new InputAction("Rotation",binding:"<XRHMD>/centerEyeRotation",expectedControlType:"Quaternion");
            rotation.AddBinding("<HandheldARInputDevice>/deviceRotation");
            driver.positionInput = new InputActionProperty(position);
            driver.rotationInput = new InputActionProperty(rotation);
            origin.Camera = view;
            origin.CameraFloorOffsetObject = offset;
            origin.CameraYOffset = 0;
            var planes = root.AddComponent<ARPlaneManager>();
            planes.enabled = false;
            var rays = root.AddComponent<ARRaycastManager>();
            rays.enabled = false;
            var anchors = root.AddComponent<ARAnchorManager>();
            anchors.enabled = false;
            var pointClouds = root.AddComponent<ARPointCloudManager>();
            pointClouds.enabled = false;

            var feed = new GameObject("Rear view",typeof(Canvas)).GetComponent<Canvas>();
            feed.renderMode = RenderMode.WorldSpace;
            feed.worldCamera = view;
            frame = (RectTransform)feed.transform;
            frame.SetParent(view.transform,false);
            frame.localPosition = Vector3.forward * 10f;
            frame.localScale = Vector3.one * .01f;
            frame.sizeDelta = new Vector2(1280,720);
            var preview = new GameObject("Live texture",typeof(RawImage)).GetComponent<RawImage>();
            preview.transform.SetParent(frame,false);
            preview.enabled = false;
            preview.raycastTarget = false;
            var camera = root.AddComponent<TrainingCamera>();
            camera.Configure(view,session,planes,rays,preview,anchors,pointClouds);
            return camera;
        }

        static void EnsureArManagers(TrainingController controller)
        {
            var cam = Object.FindAnyObjectByType<TrainingCamera>();
            if (!cam) return;
            var go = cam.gameObject;
            var anchors = go.GetComponent<ARAnchorManager>() ?? go.AddComponent<ARAnchorManager>();
            anchors.enabled = false;
            var clouds = go.GetComponent<ARPointCloudManager>() ?? go.AddComponent<ARPointCloudManager>();
            clouds.enabled = false;
            var serialized = new SerializedObject(cam);
            serialized.FindProperty("anchors").objectReferenceValue = anchors;
            serialized.FindProperty("pointClouds").objectReferenceValue = clouds;
            if (serialized.ApplyModifiedPropertiesWithoutUndo()) Save(GameScene);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace RealityStrike.AR
{
    public enum CameraMode
    {
        Starting, PermissionDenied, Unavailable, Camera, Scanning, Tracked, TrackingLost, Editor
    }

    // Owns one source at a time. AR Foundation and WebCamTexture must never compete for the camera.
    [DefaultExecutionOrder(-100)]
    public sealed class TrainingCamera : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] ARSession session;
        [SerializeField] ARPlaneManager planes;
        [SerializeField] ARRaycastManager rays;
        [SerializeField] RawImage preview;

        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        ARInputManager input;
        TrackedPoseDriver pose;
        ARCameraManager cameraManager;
        ARCameraBackground background;
        XRManagerSettings loader;
        RearCameraPreview stream;
        Pose initialPose;
        bool cameraOnly, paused, placed, freshFrame;
        bool inBackground = false, unfocused = false;
        float frameDeadline;

        public Camera View => view;
        public CameraMode Mode { get; private set; }
        public string Status { get; private set; } = string.Empty;
        bool Suspended => paused || inBackground || unfocused;
        public bool Playable => !Suspended && (Mode == CameraMode.Tracked ||
            Mode == CameraMode.Camera || Mode == CameraMode.Editor);

        public void Configure(Camera view, ARSession session, ARPlaneManager planes,
            ARRaycastManager rays, RawImage preview)
        {
            this.view = view;
            this.session = session;
            this.planes = planes;
            this.rays = rays;
            this.preview = preview;
        }

        public void Begin() => Open(false);
        public void UseCamera() => Open(true);
        public void Retry() => Open(cameraOnly);

        void Open(bool direct)
        {
            Stop();
            cameraOnly = direct;
            paused = false;
#if UNITY_EDITOR
            SetMode(CameraMode.Editor, "Editor preview");
#else
            StartCoroutine(StartFeed());
#endif
        }

        IEnumerator StartFeed()
        {
            // Wait for Start to finish and any previous owner of the camera to release it.
            yield return null;
            SetMode(CameraMode.Starting, "Allow camera access to see your play area.");
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                var complete = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => complete = true;
                // Unity routes permanent denial here when the obsolete event is not subscribed.
                callbacks.PermissionDenied += _ => complete = true;
                callbacks.PermissionRequestDismissed += _ => complete = true;
                Permission.RequestUserPermission(Permission.Camera, callbacks);
                // Don't spend the timeout while the OS permission sheet has focus.
                float timeout = 5f;
                while (!complete && timeout > 0f)
                {
                    if (!Suspended) timeout -= Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            bool granted = Permission.HasUserAuthorizedPermission(Permission.Camera);
#elif UNITY_IOS && !UNITY_EDITOR
            yield return UnityEngine.Application.RequestUserAuthorization(UserAuthorization.WebCam);
            bool granted = UnityEngine.Application.HasUserAuthorization(UserAuthorization.WebCam);
#else
            bool granted = true;
#endif
            if (!granted)
            {
                SetMode(CameraMode.PermissionDenied, "Allow Camera in app settings, then retry.");
                yield break;
            }

            while (Suspended) yield return null;
            if (!cameraOnly)
            {
                SetMode(CameraMode.Starting, "Checking AR support and provider setup...");
                if (TryStartSession())
                {
                    // In AR Foundation 6.7 the session checks availability and installation
                    // asynchronously on enable. Wait before starting the dependent managers.
                    float remaining = 15f;
                    while (session.enabled && session.subsystem != null && !session.subsystem.running && remaining > 0f)
                    {
                        if (!Suspended) remaining -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                    while (Suspended) yield return null;
                    if (session.enabled && session.subsystem != null && session.subsystem.running && TryStartTracking())
                        yield break;
                }
                ReleaseSession();
                yield return null;
            }

            SetMode(CameraMode.Starting, cameraOnly ? "Starting rear camera..." : "AR unavailable. Starting camera mode...");
            try
            {
                stream = RearCameraPreview.Open(preview);
                stream?.SetStreaming(!Suspended);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Rear camera could not start ({e.GetType().Name}).");
                ClosePreview();
            }
            if (stream == null)
                SetMode(CameraMode.Unavailable, "Rear camera unavailable. Close other camera apps and retry.");
        }

        static bool CanTryAR()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var packages = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getPackageManager");
            return packages.Call<bool>("hasSystemFeature", "android.hardware.camera.ar");
#elif UNITY_IOS && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }

        // A missing or incompatible provider must not strand the user on the setup screen.
        bool TryStartSession()
        {
            try { return CanTryAR() && StartSession(); }
            catch (System.Exception e)
            {
                Debug.LogWarning($"AR session unavailable ({e.GetType().Name}). Using rear camera.");
                return false;
            }
        }

        bool StartSession()
        {
            input = session.GetComponent<ARInputManager>();
            pose = view.GetComponent<TrackedPoseDriver>();
            cameraManager = view.GetComponent<ARCameraManager>();
            background = view.GetComponent<ARCameraBackground>();
            initialPose = new Pose(view.transform.localPosition, view.transform.localRotation);
            loader = XRGeneralSettings.Instance?.Manager;
            if (!loader || !input || !pose || !cameraManager || !background) return false;
            if (!loader.activeLoader) loader.InitializeLoaderSync();
            if (!loader.activeLoader) return false;
            loader.StartSubsystems();
            session.enabled = true;
            return session.subsystem != null;
        }

        bool TryStartTracking()
        {
            try
            {
                StartTracking();
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"AR tracking unavailable ({e.GetType().Name}). Using rear camera.");
                return false;
            }
        }

        void StartTracking()
        {
            input.enabled = true;
            pose.enabled = true;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            planes.enabled = true;
            rays.enabled = true;
            cameraManager.requestedFacingDirection = CameraFacingDirection.World;
            cameraManager.frameReceived += OnCameraFrame;
            frameDeadline = Time.realtimeSinceStartup + 8f;
            cameraManager.enabled = true;
            background.enabled = true;
            SetMode(CameraMode.Scanning, "Point down and slowly scan a well-lit floor.");
        }

        void OnCameraFrame(ARCameraFrameEventArgs _)
        {
            freshFrame = !Suspended;
            frameDeadline = Time.realtimeSinceStartup + 2f;
        }

        void Update()
        {
            if (Suspended) return;
            if (stream != null)
            {
                stream.Update();
                if (stream.TimedOut)
                {
                    ClosePreview();
                    SetMode(CameraMode.Unavailable, "Camera interrupted. Check camera access and retry.");
                }
                else if (stream.Ready)
                    SetMode(CameraMode.Camera, cameraOnly ? "Camera training" : "AR unavailable. Camera training");
                return;
            }
            if (!loader || Mode == CameraMode.Starting) return;
            if (Time.realtimeSinceStartup > frameDeadline)
            {
                ReleaseSession();
                SetMode(CameraMode.Unavailable, "AR camera interrupted. Retry or use camera training.");
                return;
            }
            if (!freshFrame || ARSession.state != ARSessionState.SessionTracking || !background.backgroundRenderingEnabled)
            {
                if (placed) SetMode(CameraMode.TrackingLost, "Tracking lost. Slowly rescan the floor.");
                placed = false;
                return;
            }
            if (!placed && !TryGetFloor(out _))
            {
                SetMode(CameraMode.Scanning, "Point down and slowly scan a well-lit floor.");
                return;
            }
            placed = true;
            SetMode(CameraMode.Tracked, "AR tracking");
        }

        public bool TryGetFloor(out Vector3 world)
        {
            world = default;
            if (Suspended || !loader || !freshFrame || !rays.enabled || ARSession.state != ARSessionState.SessionTracking ||
                !rays.Raycast(view.pixelRect.center, hits, TrackableType.PlaneWithinPolygon)) return false;

            foreach (var hit in hits)
            {
                var plane = planes.GetPlane(hit.trackableId);
                if (!plane || plane.subsumedBy || plane.trackingState != TrackingState.Tracking ||
                    plane.alignment != PlaneAlignment.HorizontalUp || hit.pose.position.y >= view.transform.position.y)
                    continue;
                world = hit.pose.position;
                return true;
            }
            return false;
        }

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            ApplySuspension();
        }

#if !UNITY_EDITOR
        void OnApplicationPause(bool value)
        {
            inBackground = value;
            ApplySuspension();
        }

        void OnApplicationFocus(bool value)
        {
            unfocused = !value;
            ApplySuspension();
        }
#endif

        void ApplySuspension()
        {
            if (stream != null)
            {
                stream.SetStreaming(!Suspended);
                if (!Suspended && !stream.Ready) SetMode(CameraMode.Starting, "Resuming camera...");
            }
            // ARSession handles provider pause/resume. Require a fresh frame before play resumes.
            if (!loader || Mode == CameraMode.Starting) return;
            if (Suspended)
            {
                freshFrame = placed = false;
                SetMode(CameraMode.TrackingLost, "Tracking paused. Slowly rescan the floor.");
            }
            else
                frameDeadline = Time.realtimeSinceStartup + 8f;
        }

        void ClosePreview()
        {
            stream?.Close();
            stream = null;
        }

        void ReleaseSession()
        {
            if (!loader) return;
            if (background) background.enabled = false;
            if (cameraManager)
            {
                cameraManager.frameReceived -= OnCameraFrame;
                cameraManager.enabled = false;
            }
            if (rays) rays.enabled = false;
            if (planes) planes.enabled = false;
            if (pose) pose.enabled = false;
            if (input) input.enabled = false;
            if (session) session.enabled = false;
            if (loader.isInitializationComplete) loader.DeinitializeLoader();
            loader = null;
            freshFrame = placed = false;
            if (view) view.transform.SetLocalPositionAndRotation(initialPose.position, initialPose.rotation);
        }

        void SetMode(CameraMode mode, string message)
        {
            if (Mode == mode && Status == message) return;
            Mode = mode;
            Status = message;
            Debug.Log($"Training camera: {mode} / {message}");
        }

        public void Stop()
        {
            StopAllCoroutines();
            ClosePreview();
            ReleaseSession();
            Mode = CameraMode.Starting;
            Status = string.Empty;
        }

        void OnDisable() => Stop();
    }
}

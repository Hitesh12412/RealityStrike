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

    // Owns one camera source at a time. Supports full 6DoF ARCore plane + native ARAnchor world locking
    // (horizontal desks/floors AND vertical walls) with real-time stability & lighting guidance,
    // and clean fallback to RearCameraPreview on non-ARCore phones.
    [DefaultExecutionOrder(-100)]
    public sealed class TrainingCamera : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] ARSession session;
        [SerializeField] ARPlaneManager planes;
        [SerializeField] ARRaycastManager rays;
        [SerializeField] ARAnchorManager anchors;
        [SerializeField] ARPointCloudManager pointClouds;
        [SerializeField] RawImage preview;

        const float TrackingGraceSeconds = 1.4f;
        const float FrameFreshSeconds = 1.25f;

        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        readonly List<ARAnchor> ownedAnchors = new List<ARAnchor>();
        ARInputManager input;
        TrackedPoseDriver pose;
        ARCameraManager cameraManager;
        ARCameraBackground background;
        XRManagerSettings loader;
        RearCameraPreview stream;
        Pose initialPose;
        bool cameraOnly, duel, paused, placed;
        public DuelPoseFeed Poses { get; private set; }
        bool inBackground = false, unfocused = false;
        float frameDeadline;
        float lastFrameTime = -10f;
        float lastTrackingTime = -10f;
        float scanningAge;
        int lastFeaturePoints;
        Vector3 prevCamPos;
        bool hasPrevCamPos;
        float camSpeed;

        public Camera View => view;
        public CameraMode Mode { get; private set; }
        public string Status { get; private set; } = string.Empty;
        public string StabilityHint { get; private set; }
        public bool IsEnvironmentStable => string.IsNullOrEmpty(StabilityHint);
        public int FeaturePointCount => lastFeaturePoints;
        public bool Has6DoFPose => Mode == CameraMode.Tracked && view != null;
        public bool HasLiveAnchor => ownedAnchors.Exists(a => a != null);
        public float LightBrightness { get; private set; } = 1f;
        public Color LightTint { get; private set; } = Color.white;
        bool HasFreshFrame => Time.realtimeSinceStartup - lastFrameTime <= FrameFreshSeconds;
        bool Suspended => paused || inBackground || unfocused;
        public bool Playable => !Suspended && (Mode == CameraMode.Tracked ||
            Mode == CameraMode.Camera || Mode == CameraMode.Editor);

        public void Configure(Camera view, ARSession session, ARPlaneManager planes,
            ARRaycastManager rays, RawImage preview, ARAnchorManager anchors = null, ARPointCloudManager pointClouds = null)
        {
            this.view = view;
            this.session = session;
            this.planes = planes;
            this.rays = rays;
            this.preview = preview;
            this.anchors = anchors;
            this.pointClouds = pointClouds;
        }

        public void Begin() => Open(false);
        public void UseCamera() => Open(true);
        public void UseDuelCamera() => Open(true, true);
        public void Retry() => Open(cameraOnly, duel);

        public void ResetTracking()
        {
            if (cameraOnly || stream != null)
            {
                Retry();
                return;
            }
            ClearWorldAnchors();
            placed = false;
            scanningAge = 0f;
            lastTrackingTime = -10f;
            StabilityHint = null;
            if (session && session.subsystem != null)
            {
                session.Reset();
                SetMode(CameraMode.Scanning, "Tracking reset — slowly scan a clear, well-lit surface.");
            }
            else
            {
                Retry();
            }
        }

        void Open(bool direct, bool trackPlayers = false)
        {
            Stop();
            cameraOnly = direct;
            duel = trackPlayers;
            if (duel) Poses = new DuelPoseFeed();
            paused = false;
            scanningAge = 0f;
            StabilityHint = null;
            hasPrevCamPos = false;
#if UNITY_EDITOR
            SetMode(CameraMode.Editor, "Editor preview");
#else
            StartCoroutine(StartFeed());
#endif
        }

        IEnumerator StartFeed()
        {
            yield return null;
            SetMode(CameraMode.Starting, "Allow camera access to see your play area.");
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                var complete = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => complete = true;
                callbacks.PermissionDenied += _ => complete = true;
                callbacks.PermissionRequestDismissed += _ => complete = true;
                Permission.RequestUserPermission(Permission.Camera, callbacks);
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
                SetMode(CameraMode.Starting, "Checking AR room tracking...");
                if (TryStartSession())
                {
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

        public static bool SupportsARHardware => CanTryAR();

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
            // Support horizontal desks/tables/floors AND vertical walls so drones can pin near a laptop or wall!
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            planes.enabled = true;
            rays.enabled = true;
            if (anchors) anchors.enabled = true;
            if (pointClouds)
            {
                pointClouds.enabled = true;
                pointClouds.trackablesChanged.AddListener(OnPointCloudsChanged);
            }
            cameraManager.requestedFacingDirection = CameraFacingDirection.World;
            cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
            cameraManager.frameReceived += OnCameraFrame;
            frameDeadline = Time.realtimeSinceStartup + 8f;
            lastFrameTime = Time.realtimeSinceStartup;
            lastTrackingTime = -10f;
            LightBrightness = 1f;
            LightTint = Color.white;
            cameraManager.enabled = true;
            background.enabled = true;
            scanningAge = 0f;
            SetMode(CameraMode.Scanning, "Slowly scan a stable, well-lit empty desk, wall, or floor.");
        }

        void OnPointCloudsChanged(ARTrackablesChangedEventArgs<ARPointCloud> args)
        {
            int count = 0;
            foreach (var pc in pointClouds.trackables)
                if (pc && pc.positions.HasValue) count += pc.positions.Value.Length;
            lastFeaturePoints = count;
        }

        void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            if (Suspended) return;
            lastFrameTime = Time.realtimeSinceStartup;
            frameDeadline = lastFrameTime + 3.0f;
            if (args.lightEstimation.averageBrightness.HasValue)
                LightBrightness = Mathf.Lerp(LightBrightness, Mathf.Clamp(args.lightEstimation.averageBrightness.Value, .35f, 1.45f), .2f);
            if (args.lightEstimation.colorCorrection.HasValue)
                LightTint = Color.Lerp(LightTint, args.lightEstimation.colorCorrection.Value, .2f);
        }

        void Update()
        {
            if (Suspended) return;
            if (stream != null)
            {
                stream.Update();
                if (duel) stream.Track(Poses);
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

            // Track camera motion speed to warn user if moving too fast for AR stabilization
            float dt = Mathf.Max(Time.unscaledDeltaTime, .005f);
            if (view)
            {
                Vector3 pos = view.transform.position;
                if (hasPrevCamPos) camSpeed = Mathf.Lerp(camSpeed, Vector3.Distance(pos, prevCamPos) / dt, dt * 6f);
                prevCamPos = pos;
                hasPrevCamPos = true;
            }

            StabilityHint = DescribeTrackingIssue();

            bool sessionTracking = HasFreshFrame && ARSession.state == ARSessionState.SessionTracking && background.backgroundRenderingEnabled;
            if (sessionTracking)
            {
                lastTrackingTime = Time.realtimeSinceStartup;
            }
            else
            {
                // Keep placed AR anchors alive across brief tracking hiccups (e.g. fast turns)
                // so the player isn't kicked back to a modal dialog mid-firefight.
                bool withinGrace = placed && (Time.realtimeSinceStartup - lastTrackingTime) <= TrackingGraceSeconds
                    && ARSession.notTrackingReason != NotTrackingReason.InsufficientLight;
                if (withinGrace)
                {
                    if (string.IsNullOrEmpty(StabilityHint))
                        StabilityHint = "Stabilizing AR — turn smoothly.";
                    return;
                }
                string msg = StabilityHint ?? "Find a stable, well-lit empty place and rescan slowly.";
                if (placed) SetMode(CameraMode.TrackingLost, msg);
                else SetMode(CameraMode.Scanning, msg);
                return;
            }

            if (Mode == CameraMode.Scanning) scanningAge += dt;
            if (!placed && !HasLiveAnchor && !TryGetPlacementPose(out _, out _))
            {
                string msg = StabilityHint ?? (scanningAge > 3.5f
                    ? "Move to a stable, well-lit empty space with texture (desk, laptop edge, or floor)."
                    : "Slowly sweep across a clear desk, wall, or floor.");
                SetMode(CameraMode.Scanning, msg);
                return;
            }
            placed = true;
            SetMode(CameraMode.Tracked, "AR locked");
        }

        string DescribeTrackingIssue()
        {
            switch (ARSession.notTrackingReason)
            {
                case NotTrackingReason.InsufficientLight:
                    return "Low light — move to a brighter, empty place.";
                case NotTrackingReason.InsufficientFeatures:
                    return "Plain surface — point at a textured desk, object, or floor.";
                case NotTrackingReason.ExcessiveMotion:
                    return "Moving too fast — hold steady and turn slowly.";
                case NotTrackingReason.Relocalizing:
                    return "Stabilizing AR — point back toward your placed spot.";
            }
            if (camSpeed > 1.8f) return "Move slower so AR stays locked in place.";
            if (scanningAge > 4f && lastFeaturePoints > 0 && lastFeaturePoints < 12)
                return "Find a stable, well-lit empty space with visible detail.";
            return null;
        }

        public bool TryGetPlacementPose(out Pose worldPose) => TryGetPlacementPose(out worldPose, out _);

        // Works for desks/tables near a laptop, floors, vertical walls, AND feature points as fallback.
        public bool TryGetPlacementPose(out Pose worldPose, out ARPlane hitPlane)
        {
            worldPose = default;
            hitPlane = null;
            if (Suspended || !loader || !HasFreshFrame || !rays.enabled || ARSession.state != ARSessionState.SessionTracking)
                return false;

            if (rays.Raycast(view.pixelRect.center, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var hit in hits)
                {
                    var plane = planes.GetPlane(hit.trackableId);
                    if (!plane || plane.subsumedBy || plane.trackingState != TrackingState.Tracking) continue;
                    if (hit.distance < .45f || hit.distance > 7.5f) continue;
                    worldPose = hit.pose;
                    hitPlane = plane;
                    return true;
                }
            }

            if (rays.Raycast(view.pixelRect.center, hits, TrackableType.FeaturePoint))
            {
                foreach (var hit in hits)
                {
                    if (hit.distance < .65f || hit.distance > 5.5f) continue;
                    worldPose = hit.pose;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetWorldRayHit(Vector2 screenPos, out Vector3 worldPoint, out Vector3 worldNormal)
        {
            worldPoint = default;
            worldNormal = Vector3.up;
            if (Suspended || !loader || !HasFreshFrame || !rays || !rays.enabled || ARSession.state != ARSessionState.SessionTracking)
                return false;
            if (rays.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon | TrackableType.FeaturePoint))
            {
                foreach (var hit in hits)
                {
                    if (hit.distance < .35f || hit.distance > 12f) continue;
                    worldPoint = hit.pose.position;
                    worldNormal = (hit.pose.rotation * Vector3.up).normalized;
                    if (Vector3.Dot(worldNormal, view.transform.position - worldPoint) < 0f)
                        worldNormal = -worldNormal;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetFloor(out Vector3 world)
        {
            if (TryGetPlacementPose(out var pose, out _))
            {
                world = pose.position;
                return true;
            }
            world = default;
            return false;
        }

        // Creates a real native ARCore ARAnchor at the current aim hit (desk/laptop/wall/floor).
        // Keeps ARPlane cleanly encapsulated inside RealityStrike.AR.
        public bool TryLockWorldAnchor(out Transform anchorTransform, out Pose worldPose)
        {
            anchorTransform = null;
            if (!TryGetPlacementPose(out worldPose, out var plane) ||
                Vector3.Distance(view.transform.position, worldPose.position) < .45f)
                return false;
            ClearWorldAnchors();
            anchorTransform = CreateWorldAnchor(worldPose, plane);
            return anchorTransform != null;
        }

        public Transform CreateWorldAnchor(Pose worldPose) => CreateWorldAnchor(worldPose, null);

        // Creates a real native ARCore/ARKit ARAnchor so targets stay physically pinned in 6DoF space.
        public Transform CreateWorldAnchor(Pose worldPose, ARPlane plane)
        {
            ARAnchor anchor = null;
            if (anchors && anchors.enabled && anchors.subsystem != null && plane != null)
            {
                try { anchor = anchors.AttachAnchor(plane, worldPose); }
                catch (System.Exception) { anchor = null; }
            }
            if (anchor == null)
            {
                var go = new GameObject("WorldAnchor");
                go.transform.SetPositionAndRotation(worldPose.position, worldPose.rotation);
                if (anchors && anchors.enabled && anchors.subsystem != null)
                {
                    anchor = go.AddComponent<ARAnchor>();
                }
                else
                {
                    return go.transform;
                }
            }
            ownedAnchors.Add(anchor);
            return anchor.transform;
        }

        public void ClearWorldAnchors()
        {
            for (int i = 0; i < ownedAnchors.Count; i++)
            {
                if (!ownedAnchors[i]) continue;
                if (anchors && anchors.enabled && anchors.subsystem != null)
                    anchors.TryRemoveAnchor(ownedAnchors[i]);
                Destroy(ownedAnchors[i].gameObject);
            }
            ownedAnchors.Clear();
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
            if (Suspended) Poses?.Invalidate();
            if (stream != null)
            {
                stream.SetStreaming(!Suspended);
                if (!Suspended && !stream.Ready) SetMode(CameraMode.Starting, "Resuming camera...");
            }
            if (!loader || Mode == CameraMode.Starting) return;
            if (Suspended)
            {
                lastFrameTime = -10f;
                SetMode(CameraMode.TrackingLost, "Tracking paused. Point back at your stable area.");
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
            ClearWorldAnchors();
            if (background) background.enabled = false;
            if (cameraManager)
            {
                cameraManager.frameReceived -= OnCameraFrame;
                cameraManager.enabled = false;
            }
            if (pointClouds)
            {
                pointClouds.trackablesChanged.RemoveListener(OnPointCloudsChanged);
                pointClouds.enabled = false;
            }
            if (anchors) anchors.enabled = false;
            if (rays) rays.enabled = false;
            if (planes) planes.enabled = false;
            if (pose) pose.enabled = false;
            if (input) input.enabled = false;
            if (session) session.enabled = false;
            if (loader.isInitializationComplete) loader.DeinitializeLoader();
            loader = null;
            placed = false;
            lastFrameTime = -10f;
            lastTrackingTime = -10f;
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
            Poses?.Dispose();
            Poses = null;
            ClosePreview();
            ReleaseSession();
            Mode = CameraMode.Starting;
            Status = string.Empty;
            StabilityHint = null;
        }

        void OnDisable() => Stop();
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using RealityStrike.AR;
using RealityStrike.Domain;
using RealityStrike.Effects;
using RealityStrike.Gameplay;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    public sealed partial class TrainingController : MonoBehaviour
    {
        sealed class SoloDrone
        {
            public TargetView View3D;
            public Vector3 WorldAnchor; // Fixed position in player-centered world frame (meters)
            public Vector3 ArOffset;    // Offset relative to confirmed AR floor anchor
            public float Age;
            public float Lifetime;
            public float PopTimer;
            public float BobPhase;
            public bool Alive;
            public bool Destroying;
        }

        [SerializeField] TrainingCamera source;
        [SerializeField] RectTransform previewFrame, safe;
        [SerializeField] TrainingHud hud;
        [SerializeField] Font body, display;
        [SerializeField] TrainingConfig config;
        [SerializeField] BlasterView[] loadout;
        [SerializeField] TargetView drone;
        [SerializeField] ShieldView shieldPrefab;
        [SerializeField] LootView lootPrefab;

        enum Phase { Waiting, Playing, Paused, Results, Leaving }
        Phase phase;
        CameraMode? shown;
        string lastStatus;
        TrainingRound round;
        TargetView target; // Shared single drone used for multiplayer Drone Rush
        readonly List<SoloDrone> soloDrones = new();
        BlasterView blaster;
        BlasterView[] instances;
        PhoneOrientationTracker tracker;
        public int SelectedModel { get; private set; }
        public int CurrentWave { get; private set; } = 1;
        public int AliveDroneCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < soloDrones.Count; i++) if (soloDrones[i].Alive) n++;
                return n;
            }
        }

        const string FlickPref = "training.flick_reload.v1";

        Vector3 floor, side, arFwd;
        Transform arWorldAnchor;
        bool placed, multiplayer;
        int waveSequence;
        float respawn, waveRespawnDelay, shotSpread;
        Quaternion prevViewRotation;
        bool hasPrevViewRotation;
        Camera View => source.View;
        public TrainingRound Round => round;
        public bool Playing => phase == Phase.Playing && (lan || source.Playable);
        bool FlickToReload => PlayerPrefs.GetInt(FlickPref, 1) != 0;

        public Vector3 TargetScreen
        {
            get
            {
                if (multiplayer || soloDrones.Count == 0)
                    return target ? View.WorldToScreenPoint(target.transform.position) : Vector3.zero;
                SoloDrone best = null;
                float bestDist = float.MaxValue;
                var center = View.pixelRect.center;
                for (int i = 0; i < soloDrones.Count; i++)
                {
                    var d = soloDrones[i];
                    if (!d.Alive || !d.View3D) continue;
                    var sp = View.WorldToScreenPoint(d.View3D.transform.position);
                    if (sp.z <= 0f) continue;
                    float dist = Vector2.Distance(center, sp);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = d;
                    }
                }
                if (best != null) return View.WorldToScreenPoint(best.View3D.transform.position);
                for (int i = 0; i < soloDrones.Count; i++)
                    if (soloDrones[i].Alive && soloDrones[i].View3D)
                        return View.WorldToScreenPoint(soloDrones[i].View3D.transform.position);
                return Vector3.zero;
            }
        }

        public Vector3 GetSoloDroneScreen(int index)
        {
            if (index < 0 || index >= soloDrones.Count || !soloDrones[index].View3D) return Vector3.zero;
            return View.WorldToScreenPoint(soloDrones[index].View3D.transform.position);
        }

        public void TurnViewForTest(float deltaYawDeg, float deltaPitchDeg = 0f)
        {
            tracker?.AddSimulatedDelta(deltaYawDeg, deltaPitchDeg);
        }

        public void RecenterView()
        {
            if (lan && lan.State?.duel == true) { RecenterDuelTargets(); return; }
            tracker?.Recenter();
            hud?.Hint("View re-centered", Cyan, .75f);
        }

        public void RecenterGrip()
        {
            tracker?.RecenterGrip();
            if (lan && lan.State?.duel == true) RecenterDuelTargets();
            hud?.Hint("Grip re-centered", Cyan, .85f);
        }

        public void ResetTracking()
        {
            if (lan && lan.State?.duel == true)
            {
                if (source && source.Mode == CameraMode.Tracked) source.ResetTracking();
                ReleaseShield();
                return;
            }
            if (source && source.Mode == CameraMode.Tracked)
            {
                arWorldAnchor = null;
                placed = false;
                source.ResetTracking();
                WaitForFeed();
                return;
            }
            tracker?.Recenter();
            if (phase == Phase.Paused) Resume();
            hud?.Hint("Tracking reset", Cyan, .85f);
        }

        public void ToggleFlickReload()
        {
            bool next = !FlickToReload;
            PlayerPrefs.SetInt(FlickPref, next ? 1 : 0);
            PlayerPrefs.Save();
            hud?.UpdatePauseToggles(next, !TrainingMenu.Muted);
        }

        public void ToggleSoundInRound()
        {
            TrainingMenu.Muted = !TrainingMenu.Muted;
            if (blaster) blaster.Muted = TrainingMenu.Muted;
            hud?.UpdatePauseToggles(FlickToReload, !TrainingMenu.Muted);
        }

        public void Configure(TrainingCamera cameraSource, RectTransform frame, RectTransform insets,
            TrainingHud overlay, Font font, Font title, TrainingConfig settings, TargetView marker)
        {
            source = cameraSource;
            previewFrame = frame;
            safe = insets;
            hud = overlay;
            body = font;
            display = title;
            config = settings;
            drone = marker;
        }

        void EnsureTracker()
        {
            if (!tracker) tracker = gameObject.AddComponent<PhoneOrientationTracker>();
            tracker.Begin();
        }

        void Start()
        {
            EnsureTracker();
            hud.Build(safe, body, display, this);
            target = Instantiate(drone);
            target.gameObject.SetActive(false);
            instances = new BlasterView[loadout.Length];
            int preferred = Mathf.Clamp(LoadoutPanel.Selected, 0, loadout.Length - 1);
            Equip(preferred);
            SizePreview();
            if (StartMultiplayer()) return;
            Restart();
        }

        public void Swap()
        {
            if (lan)
            {
                if (!Playing || LocalSeat?.reloadEnd != 0) return;
                Equip((SelectedModel + 1) % loadout.Length);
                LoadoutPanel.Choose(SelectedModel);
                hud.Hint(blaster.Title, Cyan);
                return;
            }
            if (!Playing || round.Finished) return;
            if (round.Reloading) { hud.Hint("Finish reloading to switch", Orange); return; }
            Equip((SelectedModel + 1) % loadout.Length);
            LoadoutPanel.Choose(SelectedModel);
            hud.Hint(blaster.Title, Cyan, .85f);
            Trace("switched to " + blaster.Title);
        }

        void Equip(int index)
        {
            if (index < 0 || index >= loadout.Length) index = 0;
            if (blaster) blaster.gameObject.SetActive(false);
            SelectedModel = index;
            if (!instances[index])
            {
                instances[index] = Instantiate(loadout[index]);
                instances[index].Attach(View);
            }
            blaster = instances[index];
            blaster.Muted = TrainingMenu.Muted;
            blaster.gameObject.SetActive(true);
            blaster.Equip();
            hud.Model(blaster.Title);
            UpdateInterval();
        }

        void UpdateInterval() =>
            round?.SetShotInterval(SelectedModel == 0 ? config.Rules.ShotInterval : blaster.Interval);

        void SizePreview()
        {
            float height = 2 * previewFrame.localPosition.z * Mathf.Tan(View.fieldOfView * Mathf.Deg2Rad * .5f);
            previewFrame.sizeDelta = new Vector2(720 * View.aspect, 720);
            previewFrame.localScale = Vector3.one * (height / 720);
        }

        void ClearSoloDrones()
        {
            for (int i = 0; i < soloDrones.Count; i++)
                if (soloDrones[i].View3D) Destroy(soloDrones[i].View3D.gameObject);
            soloDrones.Clear();
            hud?.HideAllIndicators();
        }

        void Restart()
        {
            ClearSoloDrones();
            if (source) source.ClearWorldAnchors();
            arWorldAnchor = null;
            placed = false;
            round = null;
            CurrentWave = 1;
            waveSequence = 0;
            waveRespawnDelay = 0f;
            tracker?.Recenter();
            if (TrainingMenu.RequestAR) source.Begin();
            else source.UseCamera();
            WaitForFeed();
        }

        void WaitForFeed()
        {
            phase = Phase.Waiting;
            blaster.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            for (int i = 0; i < soloDrones.Count; i++)
                if (soloDrones[i].View3D) soloDrones[i].View3D.gameObject.SetActive(false);
            hud?.HideAllIndicators();
            shown = null;
            CheckFeed();
        }

        void CheckFeed()
        {
            CameraMode mode = source.Mode;
            if (mode == CameraMode.Tracked && source.HasLiveAnchor && arWorldAnchor)
                placed = true;
            else if ((mode == CameraMode.TrackingLost || mode == CameraMode.Scanning) && !source.HasLiveAnchor)
                placed = false;
            if (source.Playable && (mode != CameraMode.Tracked || placed))
            {
                BeginPlay();
                return;
            }
            if (shown == mode && lastStatus == source.Status) return;
            shown = mode;
            lastStatus = source.Status;
            switch (mode)
            {
                case CameraMode.Tracked:
                    hud.Dialog("SPOT LOCKED", "Keep the ring over a clear desk, laptop edge, or floor, then lock drones.",
                        "PLACE DRONES", Place, "USE CAMERA", UseCamera, true);
                    break;
                case CameraMode.Scanning:
                    hud.Dialog("SCAN PLAY AREA", lastStatus, null, null, "USE CAMERA", UseCamera, true);
                    break;
                case CameraMode.TrackingLost:
                    hud.Dialog("TRACKING PAUSED", lastStatus, "RESCAN", Retry, "USE CAMERA", UseCamera, true);
                    break;
                case CameraMode.PermissionDenied:
                    hud.Dialog("CAMERA ACCESS", "The rear camera displays your play area. Allow Camera in app settings, then retry.",
                        "RETRY", Retry);
                    break;
                case CameraMode.Unavailable:
                    hud.Dialog("CAMERA PAUSED", lastStatus, "RETRY", Retry, "USE CAMERA", UseCamera);
                    break;
                default:
                    hud.Dialog("GET READY", string.IsNullOrEmpty(lastStatus) ?
                        "The rear camera displays your play area. Images stay on this phone." : lastStatus, null, null);
                    break;
            }
        }

        void Place()
        {
            if (!source.TryLockWorldAnchor(out var lockedAnchor, out var pose))
            {
                hud.Dialog("SCAN PLAY AREA", "Point at a stable, well-lit empty desk, wall, or floor slightly farther away.",
                    "PLACE DRONES", Place, "USE CAMERA", UseCamera, true);
                return;
            }
            arWorldAnchor = lockedAnchor;
            floor = pose.position;
            arFwd = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
            if (arFwd.sqrMagnitude < .01f) arFwd = Vector3.forward;
            side = Vector3.ProjectOnPlane(View.transform.right, Vector3.up).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.right;
            placed = true;
            BeginPlay();
        }

        void UseCamera()
        {
            placed = false;
            source.UseCamera();
            WaitForFeed();
        }

        void Retry()
        {
            placed = false;
            source.Retry();
            WaitForFeed();
        }

        void BeginPlay()
        {
            bool fresh = round == null;
            round ??= new TrainingRound(config.Rules);
            UpdateInterval();
            phase = Phase.Playing;
            hud.SetActive(true);
            hud.SetWave(CurrentWave, true);
            hud.SetRecenterVisible(source.Mode != CameraMode.Tracked);
            blaster.gameObject.SetActive(true);
            if (fresh)
            {
                tracker?.Recenter();
                SpawnWave(CurrentWave);
            }
            else
            {
                for (int i = 0; i < soloDrones.Count; i++)
                    if (soloDrones[i].View3D && (soloDrones[i].Alive || soloDrones[i].Destroying))
                        soloDrones[i].View3D.gameObject.SetActive(true);
            }
            Render();
            hud.Hint(TrainingMenu.RequestAR && source.Mode == CameraMode.Camera ?
                "Turn your phone left/right to spot all drones!" :
                fresh ? "Turn around to find & shoot every drone!" : "Training resumed", Cyan, 3f);
            Trace(fresh ? "started" : "resumed");
        }

        // Spawns multiple world-anchored drones distributed around the player (ahead, left, right, flanks).
        // Drone 0 of every wave spawns in the front arc so the player has an immediate visible target.
        void SpawnWave(int wave)
        {
            ClearSoloDrones();
            CurrentWave = wave;
            waveSequence++;
            int count = Mathf.Clamp(2 + wave, 3, 5); // Wave 1: 3 drones, Wave 2: 4, Wave 3+: 5
            float[] wave1Angles = { 0f, -64f, 68f };
            float[] wave2Angles = { 6f, -78f, 58f, 108f };
            float[] wave3Angles = { -8f, -62f, 64f, -118f, 120f };

            float[] angles = wave == 1 ? wave1Angles : wave == 2 ? wave2Angles : wave3Angles;
            for (int i = 0; i < count; i++)
            {
                float yawDeg = i < angles.Length ? angles[i] : (i * 72f - 144f);
                if (wave > 3 && i > 0)
                    yawDeg += Mathf.Sin(wave * 1.7f + i * 2.3f) * 18f;
                float elevDeg = i == 0 ? 4f : Mathf.Lerp(-4f, 14f, (float)((i * 37 + wave * 19) % 100) / 100f);
                float dist = i == 0 ? 2.5f : 2.9f + (i % 3) * .65f;

                Vector3 worldDir = Quaternion.Euler(-elevDeg, yawDeg, 0f) * Vector3.forward;
                Vector3 anchor = worldDir * dist;

                var view3D = Instantiate(drone);
                view3D.name = $"SoloDrone_W{wave}_{i}";
                view3D.gameObject.SetActive(true);

                soloDrones.Add(new SoloDrone
                {
                    View3D = view3D,
                    WorldAnchor = anchor,
                    // Drone 0 pins right above the confirmed laptop/desk/floor spot; flank drones sit around it in world space.
                    ArOffset = i == 0
                        ? new Vector3(0f, .38f, 0f)
                        : new Vector3(anchor.x * .62f, .42f + anchor.y * .32f, anchor.z * .62f),
                    Age = 0f,
                    Lifetime = config.TargetLifetime + i * 1.6f,
                    BobPhase = i * 1.85f + wave * .9f,
                    Alive = true,
                    Destroying = false
                });
            }

            Quaternion qWorld = Quaternion.identity;
            tracker?.TryReadLook(out qWorld);
            PositionSoloDrones(qWorld, 0f);
            hud?.SetWave(CurrentWave, true);
            if (wave > 1) hud?.Hint($"WAVE {wave}   /   {count} DRONES", Cyan, 1.8f);
        }

        void PositionSoloDrones(Quaternion qWorld, float dt)
        {
            Quaternion invWorld = Quaternion.Inverse(qWorld);
            Vector3 camPos = View.transform.position;
            bool isAr = source.Mode == CameraMode.Tracked;

            for (int i = 0; i < soloDrones.Count; i++)
            {
                var d = soloDrones[i];
                if (!d.View3D) continue;
                if (!d.Alive && !d.Destroying)
                {
                    if (d.View3D.gameObject.activeSelf) d.View3D.gameObject.SetActive(false);
                    continue;
                }

                float hoverX = .04f * Mathf.Sin(d.BobPhase + Time.time * 1.15f);
                float hoverY = .065f * Mathf.Cos(d.BobPhase + Time.time * 1.55f);
                Vector3 worldPos;
                if (isAr)
                {
                    Vector3 anchorBase = arWorldAnchor ? arWorldAnchor.position : floor;
                    worldPos = anchorBase + side * (d.ArOffset.x + hoverX) + arFwd * d.ArOffset.z + Vector3.up * (d.ArOffset.y + hoverY);
                }
                else
                {
                    // Static in world space: phone rotation shifts drone smoothly across the live rear camera view!
                    Vector3 localPos = invWorld * (d.WorldAnchor + new Vector3(hoverX, hoverY, 0f));
                    worldPos = View.transform.TransformPoint(localPos);
                }

                // TargetView's glowing red eye sits on local -Z, so LookRotation away from camera faces the eye straight at the player.
                Vector3 lookDir = worldPos - camPos;
                if (lookDir.sqrMagnitude < .001f) lookDir = View.transform.forward;
                Quaternion rot = Quaternion.LookRotation(lookDir.normalized, isAr ? Vector3.up : View.transform.up);
                d.View3D.transform.SetPositionAndRotation(worldPos, rot);

                if (d.Alive)
                {
                    float frac = Mathf.Clamp01(d.Age / Mathf.Max(.1f, d.Lifetime));
                    d.View3D.SetAlert(Mathf.InverseLerp(.55f, 1f, frac));
                }
                if (d.Destroying)
                {
                    d.PopTimer -= dt;
                    if (d.PopTimer <= 0f)
                    {
                        d.Destroying = false;
                        d.View3D.gameObject.SetActive(false);
                    }
                }
            }
        }

        void Update()
        {
            if (multiplayer) { if (lan) UpdateMultiplayer(); return; }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (phase == Phase.Playing) Pause();
                else if (phase == Phase.Paused) Resume();
                else ExitToMenu();
                return;
            }
            if (phase == Phase.Waiting)
            {
                SizePreview();
                CheckFeed();
                return;
            }
            if (phase != Phase.Playing) return;
            if (!source.Playable) { WaitForFeed(); return; }
            if (source.Mode == CameraMode.Camera) SizePreview();

            if (Keyboard.current != null)
            {
                if (Keyboard.current.rKey.wasPressedThisFrame) Reload();
                if (Keyboard.current.qKey.wasPressedThisFrame) Swap();
                if (Keyboard.current.spaceKey.wasPressedThisFrame) FireCenter();
                if (Keyboard.current.eKey.wasPressedThisFrame) ToggleAim();
            }
            if (Mouse.current?.rightButton.wasPressedThisFrame == true) ToggleAim();

            Quaternion qWorld = Quaternion.identity;
            bool hasLook = tracker != null && tracker.TryReadLook(out qWorld);
            if (hasLook && FlickToReload && tracker.ConsumeFlickReload() && !round.Reloading && round.Ammo < config.Rules.MagazineSize)
                Reload();
            if (blaster)
            {
                blaster.SetEnvironmentLight(source.LightBrightness, source.LightTint);
                if (source.Mode == CameraMode.Tracked && View)
                {
                    var vr = View.transform.rotation;
                    if (hasPrevViewRotation)
                    {
                        var d = Quaternion.Inverse(prevViewRotation) * vr;
                        d.ToAngleAxis(out float ang, out var ax);
                        if (ang > 180f) ang -= 360f;
                        var w = ax * (ang / Mathf.Max(Time.deltaTime, .005f));
                        blaster.ApplyLookDelta(new Vector2(-w.y, w.x));
                    }
                    prevViewRotation = vr;
                    hasPrevViewRotation = true;
                }
                else if (hasLook)
                {
                    blaster.ApplyLookDelta(new Vector2(-tracker.AngularVelocity.x, tracker.AngularVelocity.y));
                }
            }

            shotSpread = Mathf.MoveTowards(shotSpread, 0f, Time.unscaledDeltaTime * 3.2f);
            float dt = Time.deltaTime;
            bool charging = round.Reloading;
            round.Tick(dt);
            if (charging && !round.Reloading) Trace("reload ended");
            if (round.Finished) { Finish(); return; }

            if (waveRespawnDelay > 0f)
            {
                waveRespawnDelay -= dt;
                if (waveRespawnDelay <= 0f) SpawnWave(CurrentWave + 1);
            }
            else
            {
                for (int i = 0; i < soloDrones.Count; i++)
                {
                    var d = soloDrones[i];
                    if (!d.Alive) continue;
                    d.Age += dt;
                    if (d.Age >= d.Lifetime)
                    {
                        d.Alive = false;
                        d.Destroying = true;
                        d.PopTimer = .45f;
                        d.View3D?.Pop(false);
                        round.MissTarget();
                        hud.FlashDamage();
                        hud.Hint("-" + config.Rules.MissPenalty + " HP    /    Drone attacked!", Red);
                        Trace("expired");
                        if (round.Finished) { Finish(); return; }
                    }
                }
                if (AliveDroneCount == 0 && waveRespawnDelay <= 0f)
                    waveRespawnDelay = .70f;
            }

            PositionSoloDrones(qWorld, dt);
            Render();
        }

        float Radius(Vector3 screen, Vector3 worldPos)
        {
            var rim = View.WorldToScreenPoint(worldPos + View.transform.right * .28f);
            return Mathf.Max(Mathf.Abs(rim.x - screen.x), Screen.height * .058f);
        }

        float Radius(Vector3 screen) =>
            target ? Radius(screen, target.transform.position) : Screen.height * .058f;

        void Render()
        {
            blaster.ReloadProgress = round.Reloading ? 1f - round.ReloadRemaining / config.Rules.ReloadSeconds : -1f;
            blaster.EmptyLocked = round.Ammo == 0 && !round.Reloading;
            string trackingBadge = source.Mode == CameraMode.Tracked
                ? (source.IsEnvironmentStable ? "AR LOCKED" : "AR UNSTABLE")
                : source.Mode == CameraMode.Editor ? "PREVIEW" : (tracker ? tracker.ActiveSource : "CAMERA");
            hud.Render(round, config.Rules, trackingBadge);
            hud.SetWave(CurrentWave, true);
            hud.HideAllIndicators();

            string envWarning = source.Mode == CameraMode.Tracked ? source.StabilityHint :
                (source.Mode == CameraMode.Camera && tracker != null ? tracker.SensorWarning : null);
            if (!string.IsNullOrEmpty(envWarning))
                hud.Hint(envWarning, Orange, .55f);

            var viewport = View.pixelRect;
            Vector2 center = viewport.center;
            SoloDrone focused = null;
            float focusedDist = float.MaxValue;
            float focusedRadius = 0f;
            Vector3 focusedScreen = Vector3.zero;
            bool centered = false;
            int anyOnScreen = 0;

            for (int i = 0; i < soloDrones.Count; i++)
            {
                var d = soloDrones[i];
                if (!d.Alive || !d.View3D) continue;
                var sp = View.WorldToScreenPoint(d.View3D.transform.position);
                float r = Radius(sp, d.View3D.transform.position);
                bool onScreen = sp.z > 0f && viewport.Contains(sp);
                if (onScreen) anyOnScreen++;
                hud.ShowTargetIndicator(i, sp, r, viewport, true);

                if (sp.z > 0f)
                {
                    float dist = Vector2.Distance(center, sp);
                    if (dist < focusedDist)
                    {
                        focusedDist = dist;
                        focused = d;
                        focusedRadius = r;
                        focusedScreen = sp;
                        centered = dist <= r;
                    }
                }
            }

            if (focused != null && focusedScreen.z > 0f && viewport.Contains(focusedScreen))
            {
                float frac = Mathf.Clamp01(1f - focused.Age / Mathf.Max(.1f, focused.Lifetime));
                hud.ShowTarget(focusedScreen, focusedRadius, frac, viewport);
                blaster.SetLaserDistance(Vector3.Distance(View.transform.position, focused.View3D.transform.position), centered);
            }
            else
            {
                hud.HideLifespan();
                blaster.SetLaserDistance(7f, false);
                if (AliveDroneCount > 0 && anyOnScreen == 0)
                    hud.Hint("Follow red arrows — turn your phone!", Orange, .45f);
            }
            hud.SetAimState(blaster.Aiming, shotSpread, centered);
        }

        public void ToggleAim()
        {
            if (!Playing || !blaster) return;
            blaster.Aiming = !blaster.Aiming;
            hud.SetAimState(blaster.Aiming, shotSpread, false);
        }

        bool torchOn;
        public void ToggleTorch()
        {
            torchOn = !torchOn;
            hud.SetTorchState(torchOn);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var cm = activity.Call<AndroidJavaObject>("getSystemService", "camera");
                var ids = cm.Call<string[]>("getCameraIdList");
                if (ids != null && ids.Length > 0) cm.Call("setTorchMode", ids[0], torchOn);
            }
            catch (System.Exception) { }
#endif
        }

        public void FireCenter() => Fire(View.pixelRect.center);

        public void Fire(Vector2 point)
        {
            if (!Playing) return;
            if (lan) { MultiplayerShot(point); return; }
            if (!round.TryFire())
            {
                if (round.Ammo == 0 && !round.Reloading)
                {
                    blaster.EmptyLocked = true;
                    blaster.EmptyClick();
                    hud.Hint("Tap RELOAD for magazine", Orange);
                }
                return;
            }

            // Pick closest alive visible drone within tap/reticle radius
            var viewport = View.pixelRect;
            SoloDrone hitDrone = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < soloDrones.Count; i++)
            {
                var d = soloDrones[i];
                if (!d.Alive || !d.View3D) continue;
                var sp = View.WorldToScreenPoint(d.View3D.transform.position);
                if (sp.z <= 0f || !viewport.Contains(sp)) continue;
                float r = Radius(sp, d.View3D.transform.position);
                float dist = Vector2.Distance(point, sp);
                if (dist <= r && dist < bestDist)
                {
                    bestDist = dist;
                    hitDrone = d;
                }
            }

            bool hit = hitDrone != null && round.HitTarget();
            blaster.Shot(hit, hit);
            shotSpread = Mathf.Min(1f, shotSpread + .42f);
            SpawnSoloShotVisuals(point, hit ? hitDrone : null);
            if (hit)
            {
                hitDrone.Alive = false;
                hitDrone.Destroying = true;
                hitDrone.PopTimer = .55f;
                hitDrone.View3D?.Pop(true);
                hud.FlashHit(true);
                int left = AliveDroneCount;
                hud.Hint(left == 0 ? $"+{config.Rules.PointsPerHit}   /   WAVE {CurrentWave} CLEAR!" :
                    $"+{config.Rules.PointsPerHit}   /   {left} left", Cyan, .9f);
                if (left == 0) waveRespawnDelay = .75f;
            }
            else
            {
                hud.Hint("Miss", IceText, .45f);
            }
            Trace(hit ? "hit" : "miss");
            Render();
        }

        void SpawnSoloShotVisuals(Vector2 point, SoloDrone hitDrone)
        {
            if (!blaster || !View) return;
            Vector3 muzzle = blaster.MuzzleWorldPosition;
            Ray aimRay = View.ScreenPointToRay(point);
            if (hitDrone != null && hitDrone.View3D)
            {
                Vector3 center = hitDrone.View3D.transform.position;
                float dist = Mathf.Max(.45f, Vector3.Dot(center - aimRay.origin, aimRay.direction));
                Vector3 hitPt = Vector3.Lerp(center, aimRay.GetPoint(dist), .45f);
                ImpactMarker.SpawnShotVisuals(View, muzzle, hitPt, -aimRay.direction, ImpactKind.DroneHit, true);
                return;
            }
            if (source && source.TryGetWorldRayHit(point, out var arHit, out var arNorm))
            {
                ImpactMarker.SpawnShotVisuals(View, muzzle, arHit, arNorm, ImpactKind.Surface, true);
                return;
            }
            ImpactMarker.SpawnShotVisuals(View, muzzle, aimRay.GetPoint(10f), -aimRay.direction, ImpactKind.Surface, false);
        }

        public void Reload()
        {
            if (lan)
            {
                var me = LocalSeat;
                if (Playing && me != null && !me.Out && me.reloadEnd == 0 && me.reserve > 0 && me.ammo < 30)
                {
                    lan.Play(-1);
                    blaster.Reload();
                }
                return;
            }
            if (!Playing || round.Reloading) return;
            if (!round.TryReload())
            {
                hud.Hint(round.Reserve == 0 ? "No reserve energy" : "Magazine full", IceText);
                return;
            }
            blaster.Reload();
            Trace("reload started");
        }

        public void Pause()
        {
            if (phase != Phase.Playing) return;
            if (blaster) blaster.Aiming = false;
            if (lan)
            {
                if (lan.State?.duel == true) { ReleaseShield(); return; }
                phase = Phase.Paused;
                hud.Dialog("LIVE MATCH", "Other players are still playing. The timer continues.", "RESUME", Resume);
                return;
            }
            phase = Phase.Paused;
            source.SetPaused(true);
            blaster.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            for (int i = 0; i < soloDrones.Count; i++)
                if (soloDrones[i].View3D) soloDrones[i].View3D.gameObject.SetActive(false);
            hud.HideAllIndicators();
            hud.PauseDialog("PAUSED", "Your timer is stopped. Resume when the area is clear.",
                "RESUME", Resume, "RESTART", Restart, FlickToReload, !TrainingMenu.Muted);
            Trace("paused");
        }

        public void Resume()
        {
            if (phase != Phase.Paused) return;
            if (lan) { phase = Phase.Playing; hud.SetActive(true); return; }
            source.SetPaused(false);
            WaitForFeed();
        }

        void Finish()
        {
            phase = Phase.Results;
            source.Stop();
            ClearSoloDrones();
            target.gameObject.SetActive(false);
            blaster.gameObject.SetActive(false);
            string reason = round.Health == 0 ? "Out of health" :
                round.SecondsLeft <= 0 ? "Time's up" : "Out of ammo";
            hud.Dialog("ROUND COMPLETE", $"{reason}\n{round.Score} points   /   Wave {CurrentWave}   /   {round.Health} HP left",
                "PLAY AGAIN", Restart);
            Trace("finished");
        }

        public void ExitToMenu()
        {
            if (phase == Phase.Leaving) return;
            phase = Phase.Leaving;
            ClearSoloDrones();
            if (lan) { lan.Close(); Destroy(lan.gameObject); }
            source.Stop();
            SceneManager.LoadSceneAsync("MainMenu");
        }

        void OnApplicationPause(bool paused) { if (paused) Pause(); }
        void OnApplicationFocus(bool focused) { if (!focused) Pause(); }

        void Trace(string kind)
        {
            if (Debug.isDebugBuild)
                Debug.Log($"Training {kind} | wave {CurrentWave} alive {AliveDroneCount} | score {round.Score} hp {round.Health} energy {round.Ammo}/{round.Reserve} | {blaster.Title}");
        }
    }
}

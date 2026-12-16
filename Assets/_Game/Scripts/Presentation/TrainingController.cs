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
        TargetView target;
        BlasterView blaster;
        BlasterView[] instances;
        public int SelectedModel { get; private set; }
        Vector3 floor, side;
        bool placed, multiplayer;
        int sequence;
        float age, respawn, shotSpread;
        Quaternion prevViewRotation;
        bool hasPrevViewRotation;
        Camera View => source.View;
        public TrainingRound Round => round;
        public bool Playing => phase == Phase.Playing && (lan || source.Playable);
        public Vector3 TargetScreen => View.WorldToScreenPoint(target.transform.position);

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

        void Start()
        {
            hud.Build(safe, body, display, this);
            target = Instantiate(drone);
            instances = new BlasterView[loadout.Length];
            Equip(LoadoutPanel.Selected);
            SizePreview();
            if (StartMultiplayer()) return;
            Restart();
        }

        public void Swap()
        {
            if (lan)
            {
                if (!Playing || LocalSeat?.reloadEnd!=0) return;
                Equip((SelectedModel+1)%loadout.Length);
                LoadoutPanel.Choose(SelectedModel);
                hud.Hint(blaster.Title,Cyan);
                return;
            }
            if (!Playing || round.Finished) return;
            if (round.Reloading) { hud.Hint("Finish reloading to switch",Orange); return; }
            Equip((SelectedModel + 1) % loadout.Length);
            LoadoutPanel.Choose(SelectedModel);
            hud.Hint(blaster.Title,Cyan,.85f);
            Trace("switched to " + blaster.Title);
        }

        void Equip(int index)
        {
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
            // Behind the drone and model, in camera-local space. The feed handles sensor rotation.
            float height = 2 * previewFrame.localPosition.z * Mathf.Tan(View.fieldOfView * Mathf.Deg2Rad * .5f);
            previewFrame.sizeDelta = new Vector2(720 * View.aspect,720);
            previewFrame.localScale = Vector3.one * (height / 720);
        }

        void Restart()
        {
            placed = false;
            round = null;
            sequence = 0;
            age = respawn = 0;
            if (TrainingMenu.RequestAR) source.Begin();
            else source.UseCamera();
            WaitForFeed();
        }

        void WaitForFeed()
        {
            phase = Phase.Waiting;
            blaster.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            shown = null;
            CheckFeed();
        }

        void CheckFeed()
        {
            CameraMode mode = source.Mode;
            if (mode == CameraMode.TrackingLost || mode == CameraMode.Scanning) placed = false;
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
                    hud.Dialog("FLOOR FOUND","Keep the ring on the floor, then place the drone.",
                        "PLACE DRONE",Place,"USE CAMERA",UseCamera,true);
                    break;
                case CameraMode.Scanning:
                    hud.Dialog("FIND A FLOOR",lastStatus,null,null,"USE CAMERA",UseCamera,true);
                    break;
                case CameraMode.TrackingLost:
                    hud.Dialog("TRACKING PAUSED",lastStatus,"RESCAN",Retry,"USE CAMERA",UseCamera,true);
                    break;
                case CameraMode.PermissionDenied:
                    hud.Dialog("CAMERA ACCESS","The rear camera displays your play area. Allow Camera in app settings, then retry.",
                        "RETRY",Retry);
                    break;
                case CameraMode.Unavailable:
                    hud.Dialog("CAMERA PAUSED",lastStatus,"RETRY",Retry,"USE CAMERA",UseCamera);
                    break;
                default:
                    hud.Dialog("GET READY",string.IsNullOrEmpty(lastStatus) ?
                        "The rear camera displays your play area. Images stay on this phone." : lastStatus,null,null);
                    break;
            }
        }

        void Place()
        {
            if (!source.TryGetFloor(out var point) || Vector3.Distance(View.transform.position,point) < .85f)
            {
                hud.Dialog("FIND A FLOOR","Point at a clear floor a little farther away.",
                    "PLACE DRONE",Place,"USE CAMERA",UseCamera,true);
                return;
            }
            floor = point;
            side = Vector3.ProjectOnPlane(View.transform.right,Vector3.up).normalized;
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
            blaster.gameObject.SetActive(true);
            if (respawn <= 0) ShowDrone();
            Render();
            hud.Hint(TrainingMenu.RequestAR && source.Mode == CameraMode.Camera ?
                "AR unavailable. Tap drones in camera mode." :
                fresh ? "Stay still and tap the floating drone." : "Training resumed", Cyan, 3f);
            Trace(fresh ? "started" : "resumed");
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

            if (blaster && View)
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
            shotSpread = Mathf.MoveTowards(shotSpread, 0f, Time.unscaledDeltaTime * 3.2f);

            float dt = Time.deltaTime;
            bool charging = round.Reloading;
            round.Tick(dt);
            if (charging && !round.Reloading) Trace("reload ended");
            if (round.Finished) { Finish(); return; }
            if (respawn > 0)
            {
                respawn -= dt;
                if (respawn <= 0) ShowDrone();
            }
            else
            {
                age += dt;
                if (age >= config.TargetLifetime)
                {
                    round.MissTarget();
                    RemoveDrone(false);
                    hud.Hint("-" + config.Rules.MissPenalty + " HP    /    Drone escaped", Red);
                    Trace("expired");
                    if (round.Finished) { Finish(); return; }
                }
                else PositionDrone();
            }
            Render();
        }

        void ShowDrone()
        {
            target.gameObject.SetActive(false);
            PositionDrone();
            target.gameObject.SetActive(true);
        }

        void PositionDrone()
        {
            float t = sequence * 2.4f;
            Vector3 point;
            if (source.Mode == CameraMode.Tracked)
            {
                // Stay in a small cluster over the confirmed point. No walking is required.
                point = floor + Vector3.up * (.36f + .085f * Mathf.Sin(t + age)) +
                    side * (.22f * Mathf.Sin(t) + .06f * Mathf.Sin(age * 1.3f));
            }
            else
            {
                float x = .5f + .25f * Mathf.Sin(t) + .044f * Mathf.Sin(age * 1.25f);
                float y = .56f - .108f * Mathf.Sin(1.63f * sequence) + .035f * Mathf.Sin(age);
                point = View.ViewportToWorldPoint(new Vector3(x,y,2.1f));
            }
            target.transform.SetPositionAndRotation(point,View.transform.rotation);
        }

        float Radius(Vector3 screen)
        {
            var rim = View.WorldToScreenPoint(target.transform.position + View.transform.right * .22f);
            return Mathf.Max(Mathf.Abs(rim.x - screen.x),Screen.height * .052f);
        }

        void RemoveDrone(bool hit)
        {
            target.Pop(hit);
            respawn = .43f;
            age = 0;
            sequence++;
            hud.HideLifespan();
        }

        void Render()
        {
            blaster.ReloadProgress = round.Reloading ? 1f - round.ReloadRemaining / config.Rules.ReloadSeconds : -1f;
            hud.Render(round,config.Rules,source.Mode == CameraMode.Tracked ? "AR" :
                source.Mode == CameraMode.Editor ? "PREVIEW" : "CAMERA");
            if (respawn > 0)
            {
                blaster.SetLaserDistance(7f, false);
                hud.SetAimState(blaster.Aiming, shotSpread, false);
                return;
            }
            var screen = TargetScreen;
            float r = Radius(screen);
            hud.ShowTarget(screen,r,1f - age / config.TargetLifetime,View.pixelRect);
            bool centered = screen.z > 0 && Vector2.Distance(View.pixelRect.center, screen) <= r;
            blaster.SetLaserDistance(Vector3.Distance(View.transform.position, target.transform.position), centered);
            hud.SetAimState(blaster.Aiming, shotSpread, centered);
            if (screen.z <= 0 || !View.pixelRect.Contains(screen))
                hud.Hint("Turn back toward the placed drone.", Orange,.4f);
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
                    blaster.EmptyClick();
                    hud.Hint("Tap RELOAD for energy",Orange);
                }
                return;
            }
            var screen = TargetScreen;
            bool hit = respawn <= 0 && screen.z > 0 && View.pixelRect.Contains(screen) &&
                Vector2.Distance(point,screen) <= Radius(screen) && round.HitTarget();
            blaster.Shot(hit);
            shotSpread = Mathf.Min(1f, shotSpread + .42f);
            if (hit)
            {
                RemoveDrone(true);
                hud.FlashHit();
                hud.Hint("+" + config.Rules.PointsPerHit + "    /    Drone tagged",Cyan,.8f);
            }
            else hud.Hint("Miss",IceText,.45f);
            Trace(hit ? "hit" : "miss");
            Render();
        }

        public void Reload()
        {
            if (lan)
            {
                var me=LocalSeat;
                if (Playing && me!=null && !me.Out && me.reloadEnd==0 && me.reserve>0 && me.ammo<30)
                {
                    lan.Play(-1);
                    blaster.Reload();
                }
                return;
            }
            if (!Playing || round.Reloading) return;
            if (!round.TryReload())
            {
                hud.Hint(round.Reserve == 0 ? "No reserve energy" : "Energy already full",IceText);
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
                if (lan.State?.duel==true) { ReleaseShield(); return; }
                phase=Phase.Paused;
                hud.Dialog("LIVE MATCH","Other players are still playing. The timer continues.","RESUME",Resume);
                return;
            }
            phase = Phase.Paused;
            source.SetPaused(true);
            blaster.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            hud.Dialog("PAUSED","Your timer is stopped. Resume when the area is clear.",
                "RESUME",Resume,"RESTART",Restart);
            Trace("paused");
        }

        public void Resume()
        {
            if (phase != Phase.Paused) return;
            if (lan) { phase=Phase.Playing; hud.SetActive(true); return; }
            source.SetPaused(false);
            WaitForFeed();
        }

        void Finish()
        {
            phase = Phase.Results;
            source.Stop();
            target.gameObject.SetActive(false);
            blaster.gameObject.SetActive(false);
            string reason = round.Health == 0 ? "Out of health" :
                round.SecondsLeft <= 0 ? "Time's up" : "Out of energy";
            hud.Dialog("ROUND COMPLETE",$"{reason}\n{round.Score} points    /    {round.Health} health left",
                "PLAY AGAIN",Restart);
            Trace("finished");
        }

        public void ExitToMenu()
        {
            if (phase == Phase.Leaving) return;
            phase = Phase.Leaving;
            if (lan) { lan.Close(); Destroy(lan.gameObject); }
            source.Stop();
            SceneManager.LoadSceneAsync("MainMenu");
        }

        void OnApplicationPause(bool paused) { if (paused) Pause(); }
        void OnApplicationFocus(bool focused) { if (!focused) Pause(); }

        void Trace(string kind)
        {
            if (Debug.isDebugBuild)
                Debug.Log($"Training {kind} | score {round.Score} hp {round.Health} energy {round.Ammo}/{round.Reserve} | {blaster.Title}");
        }
    }
}

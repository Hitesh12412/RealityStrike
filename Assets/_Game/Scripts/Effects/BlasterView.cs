using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RealityStrike.Effects
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BlasterView : MonoBehaviour
    {
        static readonly int FlashPosId = Shader.PropertyToID("_FlashPosVS");
        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        static readonly int FlashPowerId = Shader.PropertyToID("_FlashPower");

        [SerializeField] Transform shell = null;
        [SerializeField] Transform flash = null;
        [SerializeField] TacticalHandRig handRig = null;
        [SerializeField] Transform laser = null;
        [SerializeField] Transform laserDot = null;
        [SerializeField] Transform mag = null;
        [SerializeField] Transform bolt = null;
        [SerializeField] Transform hammer = null;
        [SerializeField] Transform trigger = null;
        [SerializeField] int style;
        [SerializeField] float interval = .2f;

        public int Style => style;
        public float Interval => interval;
        public bool IsPistol => style == 3;
        public string Title => style == 3 ? "VIPER 2011" : style == 1 ? "STRIKER L" : style == 2 ? "COMET M" : "SUNBEAM";
        public string Description => style == 3 ? "Tactical 2011 pistol   /   Crisp kick, slide lock, dual grip" :
            style == 1 ? "SCAR-L inspired   /   Quick pulse, light kick" :
            style == 2 ? "AKM inspired   /   Deep boom, heavy kick" :
            "Original   /   Laser chirp, smooth kick";

        Camera view;
        AudioSource speaker;
        AudioClip pulse;
        AudioClip chime;
        AudioClip critChime;
        AudioClip charge;
        AudioClip dryFire;
        Renderer[] litRenderers;
        MaterialPropertyBlock flashBlock;

        float shotAge = 1f;
        float equipAge;
        bool muted;
        bool showcase;
        float sway = 1f;

        // ADS & 6-DoF spring-damper recoil physics state
        bool aiming;
        float aimBlend;
        float recoilZ, recoilPitch, recoilYaw, recoilRoll, recoilX, recoilY;
        float velZ, velPitch, velYaw, velRoll, velX, velY;
        float slideZ, slideVel;
        Vector2 lookSway, lookVel;
        float laserLength = 7f;
        bool laserLocked;
        bool emptyLocked;
        Vector3 magRestPos;
        Quaternion magRestRot = Quaternion.identity;

        // Progress comes from the authoritative round, so animation can never grant ammunition.
        public float ReloadProgress { get; set; } = -1f;
        public bool EmptyLocked { get => emptyLocked; set => emptyLocked = value; }
        public bool Aiming { get => aiming; set => aiming = value; }
        public float AimBlend => aimBlend;

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                if (muted && speaker) speaker.Stop();
            }
        }

        void Awake()
        {
            speaker = GetComponent<AudioSource>();
            pulse = ArcadeSound.Shot(style);
            chime = ArcadeSound.Hit(false);
            critChime = ArcadeSound.Hit(true);
            charge = ArcadeSound.Reload(style);
            dryFire = ArcadeSound.Empty();
            litRenderers = GetComponentsInChildren<Renderer>(true);
            flashBlock = new MaterialPropertyBlock();
            if (mag)
            {
                magRestPos = mag.localPosition;
                magRestRot = mag.localRotation;
            }
        }

        void OnDestroy()
        {
            if (pulse) Destroy(pulse);
            if (chime) Destroy(chime);
            if (critChime) Destroy(critChime);
            if (charge) Destroy(charge);
            if (dryFire) Destroy(dryFire);
        }

        public void Attach(Camera camera)
        {
            showcase = false;
            view = camera;
            transform.SetParent(view.transform, false);
            transform.localRotation = Quaternion.identity;
            equipAge = 0f;
            aiming = false;
            aimBlend = 0f;
            if (handRig) handRig.SetVisible(true);
            PositionModel();
        }

        public void Showcase()
        {
            showcase = true;
            equipAge = 1f;
            aiming = false;
            aimBlend = 0f;
            if (handRig) handRig.SetVisible(false);
            if (laser) laser.gameObject.SetActive(false);
            if (laserDot) laserDot.gameObject.SetActive(false);
        }

        public void Equip()
        {
            equipAge = 0f;
            shotAge = 1f;
            ReloadProgress = -1f;
            emptyLocked = false;
            aiming = false;
            aimBlend = 0f;
            recoilX = recoilY = recoilZ = recoilPitch = recoilYaw = recoilRoll = 0f;
            velX = velY = velZ = velPitch = velYaw = velRoll = 0f;
            slideZ = slideVel = 0f;
            lookSway = lookVel = Vector2.zero;
            if (flash) flash.gameObject.SetActive(false);
            if (mag) { mag.localPosition = magRestPos; mag.localRotation = magRestRot; }
            if (bolt) bolt.localPosition = Vector3.zero;
            if (hammer) hammer.localRotation = Quaternion.Euler(-48f, 0f, 0f);
            if (trigger) trigger.localRotation = Quaternion.identity;
            if (handRig) handRig.ResetPose();
            PushFlashLight(0f);
        }

        // Feed phone turn angular velocity (yaw deg/s, pitch deg/s) for realistic weapon inertia & wrist bank.
        public void ApplyLookDelta(Vector2 angularVelocity)
        {
            if (showcase) return;
            var clamped = Vector2.ClampMagnitude(angularVelocity, 260f);
            lookVel += clamped * (IsPistol ? .00042f : .00032f);
        }

        public void SetLaserDistance(float worldMeters, bool lockedOn)
        {
            laserLength = Mathf.Clamp(worldMeters, .5f, 18f);
            laserLocked = lockedOn;
        }

        public void EmptyClick()
        {
            velPitch -= 18f;
            velZ -= .08f;
            if (handRig) handRig.OnDryFire();
            if (!Muted && speaker && speaker.isActiveAndEnabled && dryFire)
                speaker.PlayOneShot(dryFire, .65f);
        }

        public void Shot(bool hit, bool crit = false)
        {
            shotAge = 0f;
            sway = sway > 0 ? -1f : 1f;
            float power = style == 3 ? 1.24f : style == 1 ? .85f : style == 2 ? 1.52f : 1.08f;
            if (showcase) power *= .34f;
            float adsScale = Mathf.Lerp(1f, IsPistol ? .56f : .48f, aimBlend);

            // Snappy 6-DoF impulse into damped wrist/shoulder springs
            velZ -= (IsPistol ? .92f : .72f) * power * adsScale;
            velY += (IsPistol ? .30f : .14f) * power * adsScale;
            velX += sway * .06f * power * adsScale;
            velPitch -= (IsPistol ? 178f : 124f) * power * adsScale;
            velYaw += sway * (IsPistol ? 38f : 26f) * power * adsScale;
            velRoll += sway * (IsPistol ? 74f : 52f) * power * adsScale;

            // Drive decoupled articulated hand rig (trigger squeeze + wrist flexion + elastic left-hand lag)
            if (handRig) handRig.OnShot(power, aimBlend, sway);

            // Violent reciprocating slide / bolt impulse
            slideVel -= IsPistol ? 4.4f : 3.1f;

            if (Muted || !speaker || !speaker.isActiveAndEnabled) return;
            speaker.pitch = 1f + .03f * sway;
            speaker.PlayOneShot(pulse, .90f);
            if (hit) speaker.PlayOneShot(crit && critChime ? critChime : chime, crit ? .56f : .44f);
        }

        public void Reload()
        {
            aiming = false;
            if (!Muted && speaker && speaker.isActiveAndEnabled)
                speaker.PlayOneShot(charge, .82f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            bool reloading = ReloadProgress >= 0f && ReloadProgress < 1f;
            float targetAim = (aiming && !reloading && !showcase) ? 1f : 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, targetAim, dt * (IsPistol ? 9.8f : 8.5f));
            float ads = Mathf.SmoothStep(0f, 1f, aimBlend);

            if (showcase)
            {
                float sideYaw = IsPistol ? -58f : -73f;
                transform.localRotation = Quaternion.Euler(0f, sideYaw + Mathf.Sin(Time.time * .8f) * 10f, 0f);
                transform.localPosition = -(transform.localRotation * Vector3.forward) * (IsPistol ? .06f : .167f)
                    + Vector3.up * (IsPistol ? .045f : .036f);
                transform.localScale = Vector3.one * (IsPistol ? 1.18f : 1f);
            }
            else if (view) PositionModel(ads);
            else return;

            // Second-order spring-damper recoil physics
            float stiffness = style == 3 ? 245f : style == 1 ? 265f : style == 2 ? 170f : 215f;
            float damping = style == 3 ? 20f : style == 1 ? 22f : style == 2 ? 17f : 20f;
            StepSpring(ref recoilX, ref velX, stiffness * 1.1f, damping, dt);
            StepSpring(ref recoilY, ref velY, stiffness * 1.05f, damping, dt);
            StepSpring(ref recoilZ, ref velZ, stiffness, damping, dt);
            StepSpring(ref recoilPitch, ref velPitch, stiffness * 1.08f, damping * .94f, dt);
            StepSpring(ref recoilYaw, ref velYaw, stiffness * .82f, damping * .90f, dt);
            StepSpring(ref recoilRoll, ref velRoll, stiffness * .92f, damping * .92f, dt);

            // Reciprocating slide spring with empty-mag slide-lock target
            float slideLockTarget = (emptyLocked && !reloading && !showcase) ? (IsPistol ? -.074f : -.060f) : 0f;
            float slideAccel = -580f * (slideZ - slideLockTarget) - 24f * slideVel;
            slideVel += slideAccel * dt;
            slideZ = Mathf.Clamp(slideZ + slideVel * dt, IsPistol ? -.098f : -.086f, .006f);

            // Phone-turn inertia & lag
            lookVel -= (lookSway * 95f + lookVel * 13.5f) * dt;
            lookSway += lookVel * dt;
            lookSway = Vector2.ClampMagnitude(lookSway, IsPistol ? .068f : .052f);

            float recovery = style == 3 ? .17f : style == 1 ? .14f : style == 2 ? .28f : .20f;
            float t = Mathf.Clamp01(shotAge / recovery);
            float snap = (1f - t) * (1f - t) * Mathf.Cos(4.8f * t) * (style == 3 ? 1.08f : style == 1 ? .65f : style == 2 ? 1.25f : .9f);
            if (showcase) snap *= .34f;

            float equip = 1f - Mathf.SmoothStep(0f, 1f, equipAge / .32f);

            // 6-stage tactical canted reload choreography matching reference video (5.10s -> 7.10s)
            float r = reloading ? Mathf.Clamp01(ReloadProgress) : 0f;
            float cantIn = reloading ? SmoothBand(r, 0.00f, 0.16f, 0.86f, 1.00f) : 0f;
            float magDrop = 0f;
            float magCarry = 0f;
            if (reloading)
            {
                if (r >= 0.14f && r < 0.42f)
                    magDrop = Mathf.SmoothStep(0f, 1f, (r - 0.14f) / 0.28f);
                else if (r >= 0.42f && r < 0.72f)
                {
                    magDrop = 1f - Mathf.SmoothStep(0f, 1f, (r - 0.42f) / 0.30f);
                    magCarry = 1f - Mathf.SmoothStep(0.75f, 1f, (r - 0.42f) / 0.30f);
                }
            }
            float magSeatBump = reloading && r >= 0.69f && r <= 0.81f
                ? Mathf.Sin((r - 0.69f) / 0.12f * Mathf.PI) : 0f;
            float slideRack = reloading && r >= 0.81f && r <= 0.94f
                ? Mathf.Sin((r - 0.81f) / 0.13f * Mathf.PI) : 0f;

            float swayScale = Mathf.Lerp(1f, .22f, ads);
            float idleX = .0038f * Mathf.Cos(Time.time * 1.45f) * swayScale;
            float idleY = .0048f * Mathf.Sin(Time.time * 2.90f) * swayScale;

            // Hip-fire base pose vs iron-sight / optic ADS pose
            Vector3 adsPos = IsPistol ? new Vector3(0f, -.108f, -.032f) : new Vector3(0f, -.116f, -.045f);
            Vector3 hipEuler = IsPistol
                ? new Vector3(showcase ? -6f : -4.5f, showcase ? 0f : -5.5f, showcase ? 0f : -1.5f)
                : new Vector3(showcase ? -9f : -7f, showcase ? 0f : -15f, showcase ? 0f : -5f);
            Vector3 basePos = Vector3.Lerp(Vector3.zero, adsPos, ads);
            Vector3 baseEuler = Vector3.Lerp(hipEuler, Vector3.zero, ads);

            float swayOffsetX = -lookSway.x * swayScale;
            float swayOffsetY = -lookSway.y * swayScale;
            float swayTiltYaw = lookSway.x * 185f * swayScale;
            float swayTiltRoll = -lookSway.x * 310f * swayScale;
            float swayTiltPitch = lookSway.y * 145f * swayScale;

            // Pistol cants cleanly sideways/upward so slide serrations, copper barrel, magwell & left-hand mag insert are framed in view!
            float cantRoll = IsPistol ? 34f * cantIn : -38f * cantIn;
            float cantYaw = IsPistol ? -32f * cantIn : 16f * cantIn;
            float cantPitch = IsPistol ? -12f * cantIn : -16f * cantIn;
            Vector3 cantShift = IsPistol
                ? new Vector3(-.022f * cantIn, .072f * cantIn + .022f * magSeatBump, -.042f * cantIn)
                : new Vector3(-.028f * cantIn, -.045f * cantIn + .018f * magSeatBump, -.042f * slideRack);

            // Strictly animate under shell — never touch tracked Camera.main rotation.
            shell.localPosition = basePos + cantShift + new Vector3(
                recoilX + idleX + swayOffsetX,
                recoilY + idleY + swayOffsetY - .34f * equip + .014f * snap - recoilPitch * .00062f,
                recoilZ - (IsPistol ? .058f : .044f) * snap - .036f * slideRack);

            shell.localRotation = Quaternion.Euler(
                baseEuler.x + recoilPitch - (IsPistol ? 11f : 7f) * snap + cantPitch + 8f * magSeatBump - 9f * slideRack + 24f * equip + swayTiltPitch,
                baseEuler.y + recoilYaw + sway * snap * 2.2f + cantYaw + swayTiltYaw,
                baseEuler.z + recoilRoll + sway * snap * 4.2f + cantRoll + swayTiltRoll);

            // Magazine slides cleanly downward-left out of the grip & returns on reload
            if (mag)
            {
                Vector3 dropVec = IsPistol ? new Vector3(-.018f, -.29f, -.11f) : new Vector3(.012f, -.24f, -.025f);
                mag.localPosition = magRestPos + dropVec * magDrop;
                mag.localRotation = magRestRot * Quaternion.Euler(14f * magDrop, 0f, (IsPistol ? -10f : -8f) * magDrop);
            }

            // Reciprocating slide / bolt (combines shot spring blowback, empty lock, and reload rack)
            if (bolt)
            {
                float blowback = shotAge < .09f ? Mathf.Sin(shotAge / .09f * Mathf.PI) * (IsPistol ? .078f : .074f) : 0f;
                float zOffset = Mathf.Min(slideZ, -blowback) - slideRack * (IsPistol ? .086f : .082f);
                bolt.localPosition = new Vector3(0f, 0f, zOffset);
            }

            // Skeletonized copper hammer snaps back on shot/empty lock
            if (hammer)
            {
                float kickHammer = shotAge < .07f ? Mathf.Sin(shotAge / .07f * Mathf.PI) * 26f : 0f;
                float rackHammer = slideRack * 28f;
                float restAngle = emptyLocked && !reloading ? -62f : -46f;
                hammer.localRotation = Quaternion.Euler(restAngle - kickHammer - rackHammer, 0f, 0f);
            }

            // Trigger pull depression
            if (trigger)
            {
                float pull = shotAge < .08f ? Mathf.Sin(shotAge / .08f * Mathf.PI) * 22f : 0f;
                trigger.localRotation = Quaternion.Euler(pull, 0f, 0f);
            }

            // Step the separated articulated dual-hand rig (wrist, trigger finger, left-hand lag, reload mag carry & rack!)
            if (handRig)
            {
                handRig.SetVisible(!showcase);
                if (!showcase) handRig.Step(dt, ads, reloading, r, cantIn, magDrop, magCarry, slideRack, lookSway);
            }

            // Green tactical laser beam + target dot
            bool showLaser = !showcase && !reloading && equip < .15f;
            if (laser)
            {
                if (laser.gameObject.activeSelf != showLaser) laser.gameObject.SetActive(showLaser);
                if (showLaser && view)
                {
                    Vector3 localTarget = shell.InverseTransformPoint(view.transform.TransformPoint(Vector3.forward * laserLength));
                    Vector3 origin = laser.localPosition;
                    Vector3 dir = localTarget - origin;
                    float dist = Mathf.Max(.4f, dir.magnitude);
                    laser.localRotation = Quaternion.LookRotation(dir / dist, Vector3.up);
                    laser.localScale = new Vector3(laserLocked ? 1.45f : 1f, laserLocked ? 1.45f : 1f, dist);
                    if (laserDot)
                    {
                        if (!laserDot.gameObject.activeSelf) laserDot.gameObject.SetActive(true);
                        laserDot.localPosition = origin + (dir / dist) * (dist - .02f);
                        laserDot.localRotation = laser.localRotation;
                        float pulseDot = (laserLocked ? 1.42f : .85f) + .16f * Mathf.Sin(Time.time * 18f);
                        laserDot.localScale = Vector3.one * pulseDot;
                    }
                }
            }
            if (laserDot && !showLaser && laserDot.gameObject.activeSelf) laserDot.gameObject.SetActive(false);

            // Multi-lobe muzzle flash + dynamic gold/cyan flash lighting washing across both gloved hands & slide!
            float flashDur = .115f;
            bool glowing = shotAge < flashDur;
            if (flash && flash.gameObject.activeSelf != glowing) flash.gameObject.SetActive(glowing);
            if (glowing && flash)
            {
                float k = 1f - shotAge / flashDur;
                flash.localScale = Vector3.one * (k * Mathf.Lerp(IsPistol ? 1.38f : 1.22f, .86f, ads));
                flash.localRotation = Quaternion.Euler(0f, 0f, shotAge * 240f + sway * 25f);
                PushFlashLight(k * k * (showcase ? .45f : 1.85f));
            }
            else
            {
                PushFlashLight(0f);
            }

            shotAge += dt;
            equipAge += dt;
        }

        void PushFlashLight(float power)
        {
            if (litRenderers == null || flashBlock == null) return;
            Vector3 flashPosVS = new Vector3(0f, .06f, -.45f);
            if (power > .005f && flash && view)
                flashPosVS = view.worldToCameraMatrix.MultiplyPoint(flash.position);
            Color col = style == 0 ? new Color(.35f, 1f, .92f, 1f) : new Color(1f, .68f, .24f, 1f);
            flashBlock.SetVector(FlashPosId, flashPosVS);
            flashBlock.SetColor(FlashColorId, col);
            flashBlock.SetFloat(FlashPowerId, power);
            for (int i = 0; i < litRenderers.Length; i++)
            {
                if (litRenderers[i]) litRenderers[i].SetPropertyBlock(flashBlock);
            }
        }

        static float SmoothBand(float r, float a, float b, float c, float d)
        {
            if (r < a || r > d) return 0f;
            if (r < b) return Mathf.SmoothStep(0f, 1f, (r - a) / Mathf.Max(.001f, b - a));
            if (r > c) return 1f - Mathf.SmoothStep(0f, 1f, (r - c) / Mathf.Max(.001f, d - c));
            return 1f;
        }

        static void StepSpring(ref float value, ref float velocity, float stiffness, float damping, float dt)
        {
            float accel = -stiffness * value - damping * velocity;
            velocity += accel * dt;
            value += velocity * dt;
        }

        void PositionModel(float ads = 0f)
        {
            float distance = Mathf.Max(.35f, 1.45f * view.nearClipPlane);
            float vx = IsPistol ? Mathf.Lerp(.565f, .50f, ads) : Mathf.Lerp(.640f, .50f, ads);
            float vy = IsPistol ? Mathf.Lerp(.305f, .484f, ads) : Mathf.Lerp(.185f, .50f, ads);
            float zDist = IsPistol ? Mathf.Lerp(distance * .82f, distance * .64f, ads) : Mathf.Lerp(distance * .88f, distance * .58f, ads);
            var point = view.ViewportToWorldPoint(new Vector3(vx, vy, zDist));
            transform.localPosition = view.transform.InverseTransformPoint(point);
            float height = 2f * distance / Mathf.Max(.1f, Mathf.Abs(view.projectionMatrix.m11));
            float sizeBoost = IsPistol ? Mathf.Lerp(1.52f, 1.48f, ads) : Mathf.Lerp(1.42f, 1.36f, ads);
            transform.localScale = Vector3.one * (height * sizeBoost);
        }

#if UNITY_EDITOR
        public static BlasterView CreatePrefab(string assetPath, int model = 0)
        {
            string name = model == 0 ? "Sunbeam" : model == 1 ? "StrikerL" : model == 2 ? "CometM" : "Viper2011";
            var root = new GameObject(name);
            try
            {
                var view = root.AddComponent<BlasterView>();
                var audio = root.GetComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 0f;
                view.style = model;
                view.interval = model == 1 ? .13f : model == 2 ? .24f : model == 3 ? .17f : .20f;
                ArcadeShells.Build(model, root.transform, out view.shell, out _, out view.flash,
                    out view.handRig, out view.laser, out view.laserDot,
                    out view.mag, out view.bolt, out view.hammer, out view.trigger);
                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<BlasterView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RealityStrike.Effects
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BlasterView : MonoBehaviour
    {
        [SerializeField] Transform shell = null;
        [SerializeField] Transform flash = null;
        [SerializeField] Transform hand = null;
        [SerializeField] Transform laser = null;
        [SerializeField] Transform laserDot = null;
        [SerializeField] Transform mag = null;
        [SerializeField] Transform bolt = null;
        [SerializeField] int style;
        [SerializeField] float interval = .2f;

        public int Style => style;
        public float Interval => interval;
        public string Title => style == 1 ? "STRIKER L" : style == 2 ? "COMET M" : "SUNBEAM";
        public string Description => style == 1 ? "SCAR-L inspired   /   Quick pulse, light kick" :
            style == 2 ? "AKM inspired   /   Deep boom, heavy kick" : "Original   /   Laser chirp, smooth kick";

        Camera view;
        AudioSource speaker;
        AudioClip pulse;
        AudioClip chime;
        AudioClip charge;
        AudioClip dryFire;
        float shotAge = 1f;
        float equipAge;
        bool muted;
        bool showcase;
        float sway = 1f;

        // ADS & motion spring state
        bool aiming;
        float aimBlend;
        float recoilZ, recoilPitch, recoilYaw, recoilRoll;
        float velZ, velPitch, velYaw, velRoll;
        Vector2 lookSway, lookVel;
        float laserLength = 6f;
        bool laserLocked;

        // Progress comes from the round, so animation can never grant ammunition.
        public float ReloadProgress { get; set; } = -1f;
        public bool Aiming
        {
            get => aiming;
            set => aiming = value;
        }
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
            charge = ArcadeSound.Reload(style);
            dryFire = ArcadeSound.Empty();
        }

        void OnDestroy()
        {
            if (pulse) Destroy(pulse);
            if (chime) Destroy(chime);
            if (charge) Destroy(charge);
            if (dryFire) Destroy(dryFire);
        }

        public void Attach(Camera camera)
        {
            showcase = false;
            view = camera;
            transform.SetParent(view.transform, false);
            transform.localRotation = Quaternion.identity;
            equipAge = 0;
            aiming = false;
            aimBlend = 0;
            if (hand) hand.gameObject.SetActive(true);
            PositionModel();
        }

        public void Showcase()
        {
            showcase = true;
            equipAge = 1;
            aiming = false;
            aimBlend = 0;
            if (hand) hand.gameObject.SetActive(false);
            if (laser) laser.gameObject.SetActive(false);
            if (laserDot) laserDot.gameObject.SetActive(false);
        }

        public void Equip()
        {
            equipAge = 0;
            shotAge = 1;
            ReloadProgress = -1;
            aiming = false;
            aimBlend = 0;
            recoilZ = recoilPitch = recoilYaw = recoilRoll = 0;
            velZ = velPitch = velYaw = velRoll = 0;
            lookSway = lookVel = Vector2.zero;
            if (flash) flash.gameObject.SetActive(false);
            if (mag) { mag.localPosition = Vector3.zero; mag.localRotation = Quaternion.identity; }
            if (bolt) bolt.localPosition = Vector3.zero;
        }

        // Feed camera/phone turn rate (degrees/sec) for weapon inertia & sway.
        public void ApplyLookDelta(Vector2 angularVelocity)
        {
            if (showcase) return;
            var clamped = Vector2.ClampMagnitude(angularVelocity, 240f);
            lookVel += clamped * .00032f;
        }

        public void SetLaserDistance(float worldMeters, bool lockedOn)
        {
            laserLength = Mathf.Clamp(worldMeters, .5f, 18f);
            laserLocked = lockedOn;
        }

        public void EmptyClick()
        {
            velPitch -= 16f;
            if (!Muted && speaker && speaker.isActiveAndEnabled && dryFire)
                speaker.PlayOneShot(dryFire, .6f);
        }

        public void Shot(bool hit)
        {
            shotAge = 0f;
            sway = sway > 0 ? -1f : 1f;
            float power = style == 1 ? .85f : style == 2 ? 1.52f : 1.08f;
            if (showcase) power *= .34f;
            float adsScale = Mathf.Lerp(1f, .48f, aimBlend);
            // Impulse kick into damped spring
            velZ -= .72f * power * adsScale;
            velPitch -= 124f * power * adsScale;
            velYaw += sway * 26f * power * adsScale;
            velRoll += sway * 52f * power * adsScale;

            if (Muted || !speaker || !speaker.isActiveAndEnabled) return;
            speaker.pitch = 1f + .028f * sway;
            speaker.PlayOneShot(pulse, .88f);
            if (hit) speaker.PlayOneShot(chime, .42f);
        }

        public void Reload()
        {
            aiming = false;
            if (!Muted && speaker && speaker.isActiveAndEnabled)
                speaker.PlayOneShot(charge, .78f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            bool reloading = ReloadProgress >= 0f && ReloadProgress < 1f;
            float targetAim = (aiming && !reloading && !showcase) ? 1f : 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, targetAim, dt * 8.5f);
            float ads = Mathf.SmoothStep(0f, 1f, aimBlend);

            if (showcase)
            {
                transform.localRotation = Quaternion.Euler(0, -73f + Mathf.Sin(Time.time * .8f) * 10, 0);
                transform.localPosition = -(transform.localRotation * Vector3.forward) * .167f
                    + Vector3.up * .036f;
                transform.localScale = Vector3.one;
            }
            else if (view) PositionModel(ads);
            else return;

            // Spring-damper recoil recovery (snappy kickback, smooth settle)
            float stiffness = style == 1 ? 265f : style == 2 ? 170f : 215f;
            float damping = style == 1 ? 22f : style == 2 ? 17f : 20f;
            StepSpring(ref recoilZ, ref velZ, stiffness, damping, dt);
            StepSpring(ref recoilPitch, ref velPitch, stiffness * 1.05f, damping, dt);
            StepSpring(ref recoilYaw, ref velYaw, stiffness * .85f, damping * .9f, dt);
            StepSpring(ref recoilRoll, ref velRoll, stiffness * .95f, damping * .95f, dt);

            // Weapon motion sway / lag
            lookVel -= (lookSway * 95f + lookVel * 14f) * dt;
            lookSway += lookVel * dt;
            lookSway = Vector2.ClampMagnitude(lookSway, .052f);

            float recovery = style == 1 ? .14f : style == 2 ? .28f : .20f;
            float t = Mathf.Clamp01(shotAge / recovery);
            float snap = (1f - t) * (1f - t) * Mathf.Cos(4.5f * t) * (style == 1 ? .65f : style == 2 ? 1.25f : .9f);
            if (showcase) snap *= .34f;

            float equip = 1f - Mathf.SmoothStep(0f, 1f, equipAge / .32f);

            // 5-stage tactical reload curve
            float r = Mathf.Clamp01(ReloadProgress);
            float reloadCant = ReloadProgress >= 0f ? Mathf.Sin(Mathf.PI * r) : 0f;
            float magDrop = 0f;
            if (ReloadProgress >= .15f && ReloadProgress < .45f)
                magDrop = Mathf.SmoothStep(0f, 1f, (r - .15f) / .30f);
            else if (ReloadProgress >= .45f && ReloadProgress < .68f)
                magDrop = 1f - Mathf.SmoothStep(0f, 1f, (r - .45f) / .23f);
            float magSeatBump = ReloadProgress >= .65f && ReloadProgress <= .76f
                ? Mathf.Sin((r - .65f) / .11f * Mathf.PI) : 0f;
            float boltRack = ReloadProgress >= .74f && ReloadProgress <= .92f
                ? Mathf.Sin((r - .74f) / .18f * Mathf.PI) : 0f;

            float swayScale = Mathf.Lerp(1f, .20f, ads);
            float idleX = .0038f * Mathf.Cos(Time.time * 1.5f) * swayScale;
            float idleY = .0045f * Mathf.Sin(Time.time * 3.0f) * swayScale;

            // Hip-fire base pose vs ADS centered optic pose
            Vector3 adsPos = new Vector3(0f, -.116f, -.045f);
            Vector3 basePos = Vector3.Lerp(Vector3.zero, adsPos, ads);
            Vector3 baseEuler = Vector3.Lerp(
                new Vector3(showcase ? -9f : -7f, showcase ? 0f : -15f, showcase ? 0f : -5f),
                Vector3.zero, ads);

            float swayOffsetX = -lookSway.x * swayScale;
            float swayOffsetY = -lookSway.y * swayScale;
            float swayTiltYaw = lookSway.x * 165f * swayScale;
            float swayTiltRoll = -lookSway.x * 260f * swayScale;
            float swayTiltPitch = lookSway.y * 135f * swayScale;

            // All movement stays strictly under shell, never touching tracked camera rotation.
            shell.localPosition = basePos + new Vector3(
                idleX + swayOffsetX - .028f * reloadCant,
                idleY + swayOffsetY - .34f * equip - .045f * reloadCant + .018f * magSeatBump + .012f * snap - recoilPitch * .00065f,
                recoilZ - .044f * snap - .042f * boltRack);

            shell.localRotation = Quaternion.Euler(
                baseEuler.x + recoilPitch - 7f * snap - 16f * reloadCant + 7f * magSeatBump - 9f * boltRack + 23f * equip + swayTiltPitch,
                baseEuler.y + recoilYaw + sway * snap * 1.8f + 16f * reloadCant + swayTiltYaw,
                baseEuler.z + recoilRoll + sway * snap * 3.5f - 38f * reloadCant + swayTiltRoll);

            if (mag)
            {
                mag.localPosition = new Vector3(.012f * magDrop, -.24f * magDrop, -.025f * magDrop);
                mag.localRotation = Quaternion.Euler(14f * magDrop, 0f, -8f * magDrop);
            }

            if (bolt)
            {
                float blowback = shotAge < .09f ? Mathf.Sin(shotAge / .09f * Mathf.PI) * .078f : 0f;
                bolt.localPosition = new Vector3(0f, 0f, -(blowback + boltRack * .085f));
            }

            if (hand)
            {
                hand.gameObject.SetActive(!showcase);
                Vector3 handHip = Vector3.Lerp(Vector3.zero, new Vector3(.028f, -.055f, .02f), ads);
                Vector3 handMag = new Vector3(.02f, -.17f, -.14f) * magDrop;
                Vector3 handBolt = new Vector3(-.015f, .06f, -.18f - .07f * boltRack) * (boltRack > 0 ? 1f : 0f);
                hand.localPosition = handHip + handMag + handBolt;
                hand.localRotation = Quaternion.Euler(18f * magDrop - 12f * boltRack, -10f * reloadCant, 14f * reloadCant);
            }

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
                        float pulseDot = (laserLocked ? 1.38f : .85f) + .16f * Mathf.Sin(Time.time * 18f);
                        laserDot.localScale = Vector3.one * pulseDot;
                    }
                }
            }
            if (laserDot && !showLaser && laserDot.gameObject.activeSelf) laserDot.gameObject.SetActive(false);

            bool glowing = shotAge < .105f;
            if (flash && flash.gameObject.activeSelf != glowing) flash.gameObject.SetActive(glowing);
            if (glowing && flash)
            {
                flash.localScale = Vector3.one * ((1f - shotAge / .105f) * Mathf.Lerp(1.22f, .82f, ads));
                flash.localRotation = Quaternion.Euler(0, 0, shotAge * 220f);
            }
            shotAge += dt;
            equipAge += dt;
        }

        static void StepSpring(ref float value, ref float velocity, float stiffness, float damping, float dt)
        {
            float accel = -stiffness * value - damping * velocity;
            velocity += accel * dt;
            value += velocity * dt;
        }

        void PositionModel(float ads = 0f)
        {
            // Model units are fractions of screen height. Proper large foreground presence in hip-fire
            // and centered wide reflex sight in ADS.
            float distance = Mathf.Max(.35f, 1.45f * view.nearClipPlane);
            float vx = Mathf.Lerp(.640f, .50f, ads);
            float vy = Mathf.Lerp(.185f, .50f, ads);
            float zDist = Mathf.Lerp(distance * .88f, distance * .58f, ads);
            var point = view.ViewportToWorldPoint(new Vector3(vx, vy, zDist));
            transform.localPosition = view.transform.InverseTransformPoint(point);
            float height = 2f * distance / Mathf.Max(.1f, Mathf.Abs(view.projectionMatrix.m11));
            float sizeBoost = Mathf.Lerp(1.42f, 1.36f, ads);
            transform.localScale = Vector3.one * (height * sizeBoost);
        }

#if UNITY_EDITOR
        public static BlasterView CreatePrefab(string assetPath, int model = 0)
        {
            var root = new GameObject(model == 0 ? "Sunbeam" : model == 1 ? "StrikerL" : "CometM");
            try
            {
                var view = root.AddComponent<BlasterView>();
                var audio = root.GetComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 0f;
                view.style = model;
                view.interval = model == 1 ? .13f : model == 2 ? .24f : .20f;
                ArcadeShells.Build(model, root.transform, out view.shell, out _, out view.flash,
                    out view.hand, out view.laser, out view.laserDot, out view.mag, out view.bolt);
                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<BlasterView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

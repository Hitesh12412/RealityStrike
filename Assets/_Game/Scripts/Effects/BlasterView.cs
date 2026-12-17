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
        static readonly int EnvLightId = Shader.PropertyToID("_EnvLight");
        static Mesh casingMesh;
        static Material casingMat;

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
        Transform barrel;
        Vector4 envLight = new Vector4(1f, 1f, 1f, 1f);

        public Vector3 MuzzleWorldPosition => flash ? flash.position : (shell ? shell.TransformPoint(new Vector3(0f, .04f, .45f)) : transform.position);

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
        Vector2 lookSway, lookVel, turnRate;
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
            if (shell) barrel = shell.Find("ViperBarrel");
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
            litRenderers = GetComponentsInChildren<Renderer>(true);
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
            lookSway = lookVel = turnRate = Vector2.zero;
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
            turnRate = Vector2.ClampMagnitude(angularVelocity, 260f);
        }

        public void SetEnvironmentLight(float brightness, Color tint)
        {
            envLight = new Vector4(tint.r, tint.g, tint.b, Mathf.Clamp(brightness, .45f, 1.35f));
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
            if (!showcase && style != 0 && shell && view) SpawnBrassCasing();

            if (Muted || !speaker || !speaker.isActiveAndEnabled) return;
            speaker.pitch = 1f + .03f * sway;
            speaker.PlayOneShot(pulse, .90f);
            if (hit) speaker.PlayOneShot(crit && critChime ? critChime : chime, crit ? .56f : .44f);
        }

        public void Reload()
        {
            aiming = false;
            if (!Muted && speaker && speaker.isActiveAndEnabled)
            {
                speaker.pitch = 1f;
                speaker.PlayOneShot(charge, .82f);
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .10f);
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
            slideZ -= slideLockTarget;
            StepSpring(ref slideZ, ref slideVel, 620f, 32f, dt);
            slideZ = Mathf.Clamp(slideZ + slideLockTarget, IsPistol ? -.098f : -.086f, .002f);

            // Drive a damped offset from angular speed, independently of render rate.
            Vector2 swayTarget = turnRate * (IsPistol ? .000105f : .000085f);
            turnRate = Vector2.zero;
            lookSway -= swayTarget;
            StepSpring(ref lookSway.x, ref lookVel.x, 165f, 20f, dt);
            StepSpring(ref lookSway.y, ref lookVel.y, 165f, 20f, dt);
            lookSway += swayTarget;

            float recovery = style == 3 ? .17f : style == 1 ? .14f : style == 2 ? .28f : .20f;
            float t = Mathf.Clamp01(shotAge / recovery);
            float snap = (1f - t) * (1f - t) * Mathf.Cos(4.8f * t) * (style == 3 ? 1.08f : style == 1 ? .65f : style == 2 ? 1.25f : .9f);
            if (showcase) snap *= .34f;

            float equip = 1f - Mathf.SmoothStep(0f, 1f, equipAge / .32f);

            // Time the contacts against the round clock. Keep the part on a straight
            // path until clear, then let the support wrist sweep it out and back.
            float r = reloading ? Mathf.Clamp01(ReloadProgress) : 0f;
            float cantIn = SmoothBand(r, 0f, .18f, .83f, 1f);
            float magDrop = SmoothBand(r, .14f, .40f, .46f, .70f);
            float magCarry = SmoothBand(r, .40f, .46f, .51f, .70f);
            float magSeatBump = SmoothBand(r, .66f, .705f, .707f, .78f);
            float slideRack = SmoothBand(r, .81f, .885f, .888f, .94f);
            float draw = SmoothBand(r, .15f, .36f, .43f, .61f);
            float present = SmoothBand(r, .38f, .58f, .70f, .82f);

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

            // The dominant wrist raises the assembly for the handoff, with a softer
            // counter-rotation as the off hand returns. Keep camera and reticle stable.
            float cantRoll = IsPistol ? -26f * cantIn + 15f * draw - 8f * present : -43f * cantIn + 6f * draw;
            float cantYaw = IsPistol ? -38f * cantIn + 10f * draw : 20f * cantIn + 6f * present;
            float cantPitch = IsPistol ? -9f * cantIn + 6f * draw : -13f * cantIn + 4f * draw;
            Vector3 cantShift = IsPistol
                ? new Vector3(.039f * cantIn, .039f * cantIn - .042f * draw + .130f * present, .096f * cantIn + .062f * present)
                : new Vector3(-.057f * cantIn, .02f * cantIn - .032f * draw, .073f * cantIn);
            cantShift += new Vector3(0, .013f * magSeatBump, -.012f * slideRack);

            // Strictly animate under shell — never touch tracked Camera.main rotation.
            shell.localPosition = basePos + cantShift + new Vector3(
                recoilX + idleX + swayOffsetX,
                recoilY + idleY + swayOffsetY - .34f * equip + .014f * snap - recoilPitch * .00062f,
                recoilZ - (IsPistol ? .058f : .044f) * snap - .036f * slideRack);

            shell.localRotation = Quaternion.Euler(
                baseEuler.x + recoilPitch - (IsPistol ? 11f : 7f) * snap + cantPitch - 3.5f * magSeatBump + 4f * slideRack + 24f * equip + swayTiltPitch,
                baseEuler.y + recoilYaw + sway * snap * 2.2f + cantYaw + swayTiltYaw,
                baseEuler.z + recoilRoll + sway * snap * 4.2f + cantRoll + swayTiltRoll);

            // Magazine slides cleanly downward-left out of the grip & returns on reload
            if (mag)
            {
                float clear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1f, magDrop));
                Vector3 dropVec = IsPistol ? new Vector3(0f, -.234f, -.086f) : new Vector3(0f, -.24f, .021f);
                Vector3 handoff = new Vector3(-.055f - .105f * magCarry, -.048f, .024f) * clear;
                mag.localPosition = magRestPos + dropVec * magDrop + handoff;
                mag.localRotation = magRestRot * Quaternion.Euler(12f * clear, -10f * clear, -8f * clear);
            }

            // Reciprocating slide / bolt + tilting barrel on Viper 2011
            if (bolt)
            {
                float blowback = shotAge < .09f ? Mathf.Sin(shotAge / .09f * Mathf.PI) * (IsPistol ? .078f : .074f) : 0f;
                float zOffset = Mathf.Min(slideZ, -blowback) - slideRack * (IsPistol ? .086f : .082f);
                bolt.localPosition = new Vector3(0f, 0f, zOffset);
                if (barrel)
                {
                    float tilt = Mathf.Clamp(-zOffset * 48f, 0f, 4.2f);
                    barrel.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
                }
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
                if (!showcase) handRig.Step(dt, ads, reloading, r, cantIn, magDrop, magCarry, slideRack, lookSway, mag, bolt);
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
            float flashDur = .072f;
            bool glowing = shotAge < flashDur;
            if (flash && flash.gameObject.activeSelf != glowing) flash.gameObject.SetActive(glowing);
            if (glowing && flash)
            {
                float k = 1f - shotAge / flashDur;
                k *= .75f + .25f * k;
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
            flashBlock.SetVector(EnvLightId, envLight);
            for (int i = 0; i < litRenderers.Length; i++)
            {
                if (litRenderers[i]) litRenderers[i].SetPropertyBlock(flashBlock);
            }
        }

        void SpawnBrassCasing()
        {
            if (!casingMat)
            {
                var shader = Shader.Find("RealityStrike/StudioShell") ?? Shader.Find("Universal Render Pipeline/Unlit");
                casingMat = new Material(shader);
            }
            if (!casingMesh)
            {
                casingMesh = new Mesh { name = "BrassCasing" };
                float r = .0045f, l = .018f;
                Vector3[] v = {
                    new(-r,-r,-l), new(r,-r,-l), new(r,r,-l), new(-r,r,-l),
                    new(-r,-r, l), new(r,-r, l), new(r,r, l), new(-r,r, l)
                };
                int[] t = {
                    0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4,
                    1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7
                };
                var cols = new Color32[8];
                for (int i = 0; i < 8; i++) cols[i] = new Color32(218, 178, 86, 210);
                casingMesh.SetVertices(v);
                casingMesh.SetColors(cols);
                casingMesh.SetTriangles(t, 0);
                casingMesh.RecalculateNormals();
            }
            Vector3 portLocal = IsPistol ? new Vector3(.026f, .072f, .055f) : new Vector3(.036f, .034f, .085f);
            Vector3 worldPos = shell.TransformPoint(portLocal);
            var go = new GameObject("BrassCasing");
            go.transform.SetPositionAndRotation(worldPos, shell.rotation);
            float scale = transform.lossyScale.x;
            go.transform.localScale = Vector3.one * Mathf.Clamp(scale, .35f, 1.5f);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = casingMesh;
            mr.sharedMaterial = casingMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var casing = go.AddComponent<EjectedCasing>();
            Vector3 vel = view.transform.right * Random.Range(.75f, 1.25f)
                + view.transform.up * Random.Range(.85f, 1.35f)
                - view.transform.forward * Random.Range(.15f, .45f);
            casing.Launch(vel);
        }

        sealed class EjectedCasing : MonoBehaviour
        {
            Vector3 velocity;
            Vector3 spin;
            float age;

            public void Launch(Vector3 vel)
            {
                velocity = vel;
                spin = new Vector3(Random.Range(-720f, 720f), Random.Range(-720f, 720f), Random.Range(-720f, 720f));
            }

            void Update()
            {
                float dt = Time.deltaTime;
                age += dt;
                if (age >= .48f) { Destroy(gameObject); return; }
                transform.position += velocity * dt + .5f * Physics.gravity * (dt * dt);
                velocity += Physics.gravity * dt;
                transform.Rotate(spin * dt, Space.Self);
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
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity -= (stiffness * value + damping * velocity) * step;
                value += velocity * step;
            }
        }

        void PositionModel(float ads = 0f)
        {
            float distance = Mathf.Max(.35f, 1.45f * view.nearClipPlane);
            float vx = IsPistol ? Mathf.Lerp(.565f, .50f, ads) : Mathf.Lerp(.640f, .50f, ads);
            float vy = IsPistol ? Mathf.Lerp(.328f, .51f, ads) : Mathf.Lerp(.185f, .50f, ads);
            float zDist = IsPistol ? Mathf.Lerp(distance * .82f, distance * .64f, ads) : Mathf.Lerp(distance * .88f, distance * .58f, ads);
            var point = view.ViewportToWorldPoint(new Vector3(vx, vy, zDist));
            transform.localPosition = view.transform.InverseTransformPoint(point);
            float height = 2f * distance / Mathf.Max(.1f, Mathf.Abs(view.projectionMatrix.m11));
            float sizeBoost = IsPistol ? Mathf.Lerp(1.35f, 1.40f, ads) : Mathf.Lerp(1.42f, 1.36f, ads);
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

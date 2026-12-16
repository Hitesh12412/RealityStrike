using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using static RealityStrike.Effects.ShellMesh;
#endif

namespace RealityStrike.Effects
{
    public sealed class TargetView : MonoBehaviour
    {
        [SerializeField] Transform disc = null;
        [SerializeField] Transform halo = null;
        [SerializeField] Transform burst = null;
        [SerializeField] Transform[] rotors = null;

        float age;
        float popAge;
        bool popping;
        bool scored;
        float alertLevel;
        float spinDir = 1f;
        Vector3 tumbleAxis = Vector3.right;
        Vector3 burstBasePos;

        public bool IsPopping => popping;
        public void SetAlert(float level) => alertLevel = Mathf.Clamp01(level);

        void OnEnable()
        {
            age = Random.value * 4f;
            popAge = 0f;
            popping = false;
            scored = false;
            alertLevel = 0f;
            spinDir = Random.value > .5f ? 1f : -1f;
            tumbleAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(-.6f, .6f), Random.Range(-1f, 1f)).normalized;
            if (disc)
            {
                disc.localPosition = Vector3.zero;
                disc.localRotation = Quaternion.identity;
                disc.localScale = Vector3.one;
            }
            if (halo)
            {
                halo.localPosition = Vector3.zero;
                halo.localRotation = Quaternion.identity;
                halo.localScale = Vector3.one;
            }
            if (burst)
            {
                burstBasePos = Vector3.zero;
                burst.localPosition = Vector3.zero;
                burst.gameObject.SetActive(false);
            }
        }

        public void Pop(bool hit)
        {
            if (popping) return;
            popping = true;
            scored = hit;
            popAge = 0f;
            if (burst) burst.gameObject.SetActive(hit);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            // Spin all four quadcopter rotors rapidly
            if (rotors != null)
            {
                float speed = popping ? 420f : (920f + 460f * alertLevel);
                for (int i = 0; i < rotors.Length; i++)
                {
                    if (!rotors[i]) continue;
                    float dir = (i % 2 == 0 ? 1f : -1f) * spinDir;
                    rotors[i].localRotation = Quaternion.Euler(0f, age * speed * dir, 0f);
                }
            }

            if (!popping)
            {
                // Subtle realistic hover bob + slight banking sway around its fixed world anchor
                float bob = .018f * Mathf.Sin(3.2f * age);
                float tiltZ = 4.5f * Mathf.Sin(1.9f * age);
                float tiltX = 3.0f * Mathf.Cos(1.5f * age);
                if (disc)
                {
                    disc.localPosition = Vector3.up * bob;
                    disc.localRotation = Quaternion.Euler(tiltX, Mathf.Sin(age * .8f) * 8f, tiltZ);
                }
                if (halo)
                {
                    halo.localPosition = Vector3.up * bob;
                    float pulse = 1f + alertLevel * .16f * Mathf.Sin(age * 16f);
                    halo.localScale = Vector3.one * pulse;
                    halo.localRotation = Quaternion.Euler(tiltX, 0f, tiltZ);
                }
                return;
            }

            // Destroyed explosion: expanding orange shockwave ring + drone tumbles downward under gravity!
            popAge += dt;
            float t = Mathf.Clamp01(popAge / .55f);
            float fall = t * t * .95f;
            float shrink = scored ? Mathf.Lerp(1f, .25f, t) : (1f - Mathf.SmoothStep(0f, 1f, t));
            if (disc)
            {
                disc.localPosition = new Vector3(0f, -fall, 0f);
                disc.localRotation = Quaternion.AngleAxis(t * 280f, tumbleAxis);
                disc.localScale = Vector3.one * shrink;
            }
            if (halo)
            {
                halo.localPosition = new Vector3(0f, -fall, 0f);
                halo.localScale = Vector3.one * shrink;
            }
            if (scored && burst)
            {
                burst.localPosition = burstBasePos;
                burst.localRotation = Quaternion.Euler(0f, 0f, 52f * t);
                float ringScale = Mathf.Lerp(.45f, 2.35f, Mathf.Sin(Mathf.Clamp01(t * 1.45f) * Mathf.PI * .5f));
                burst.localScale = Vector3.one * ringScale;
                if (t >= .78f) burst.gameObject.SetActive(false);
            }
            if (t >= 1f)
            {
                if (burst) burst.gameObject.SetActive(false);
                if (disc) disc.localScale = Vector3.zero;
                if (halo) halo.localScale = Vector3.zero;
            }
        }

#if UNITY_EDITOR
        // Builds a detailed 3D Quadcopter Combat Drone matching reference video (dark armored body,
        // glowing red optical eye core, 4 outstretched carbon arms, motor pods, spinning rotor blades,
        // and fiery orange hit shockwave ring + sparks).
        public static TargetView CreatePrefab(string assetPath)
        {
            var root = new GameObject("Orbit");
            try
            {
                var view = root.AddComponent<TargetView>();
                var chassis = new ShellMesh();

                var gunDark = new Color32(34, 38, 46, 74);
                var carbon = new Color32(22, 24, 29, 0); // Smooth matte carbon fiber (not desert camo alpha band!)
                var armor = new Color32(62, 68, 78, 74);
                var copperAccent = new Color32(196, 122, 70, 210);
                var redEyeCore = new Color32(255, 68, 52, 255);
                var redEyeRing = new Color32(255, 22, 18, 255);
                var flashGold = new Color32(255, 198, 86, 255);
                var flashOrange = new Color32(255, 108, 32, 255);

                // Central armored fuselage
                chassis.Loft(gunDark,
                    (-.105f, .052f, -.042f, .058f),
                    (-.055f, .064f, -.054f, .084f),
                    (.055f, .064f, -.054f, .084f),
                    (.115f, .048f, -.044f, .054f));
                // Upper sensor canopy & rear fin
                chassis.Panel(armor, new Vector3(0f, .064f, .005f), new Vector3(.126f, .024f, .135f), .006f);
                chassis.Panel(carbon, new Vector3(0f, -.056f, .012f), new Vector3(.086f, .026f, .102f), .005f);
                chassis.Panel(copperAccent, new Vector3(0f, .078f, -.018f), new Vector3(.058f, .012f, .064f), .002f);
                // Side micro-thruster pods
                for (int s = -1; s <= 1; s += 2)
                {
                    chassis.Panel(armor, new Vector3(s * .094f, .008f, -.015f), new Vector3(.032f, .042f, .088f), .005f);
                    chassis.Panel(copperAccent, new Vector3(s * .108f, .008f, -.02f), new Vector3(.008f, .018f, .048f), .001f);
                }

                // 4 swept carbon arms extending to motor pods at (±0.23, ±0.03, ±0.16)
                Vector3[] pods =
                {
                    new(-.235f, .032f, .125f),
                    new(.235f, .032f, .125f),
                    new(-.220f, .022f, -.135f),
                    new(.220f, .022f, -.135f)
                };
                foreach (var pod in pods)
                {
                    Vector3 anchor = new Vector3(Mathf.Sign(pod.x) * .065f, .010f, Mathf.Sign(pod.z) * .045f);
                    chassis.TubeElliptic(carbon, new[] { anchor, Vector3.Lerp(anchor, pod, .5f), pod },
                        new[] { new Vector2(.022f, .014f), new Vector2(.018f, .012f), new Vector2(.016f, .012f) },
                        Vector3.up, 8);
                    // Brushless motor cylinder
                    var motorMesh = new Vector3(pod.x, pod.y, pod.z);
                    chassis.Panel(gunDark, motorMesh + Vector3.up * .018f, new Vector3(.048f, .042f, .048f), .010f);
                    chassis.Panel(copperAccent, motorMesh + Vector3.up * .036f, new Vector3(.040f, .010f, .040f), .006f);
                }
                view.disc = chassis.Bake(root.transform, "OrbitFace");

                // Glowing red optical eye + sensor lens bezel (faces -Z toward player!)
                var eyeMesh = new ShellMesh();
                eyeMesh.Ring(gunDark, .038f, .054f, -.126f, -.092f, .005f, 0, 360, 20);
                eyeMesh.Ring(redEyeRing, .020f, .039f, -.132f, -.116f, .002f, 0, 360, 20);
                eyeMesh.Ring(redEyeCore, 0f, .022f, -.135f, -.122f, .002f, 0, 360, 16);
                // Side status lights on front arms
                eyeMesh.Panel(redEyeRing, new Vector3(-.235f, .008f, .105f), new Vector3(.018f, .010f, .010f), .002f);
                eyeMesh.Panel(redEyeRing, new Vector3(.235f, .008f, .105f), new Vector3(.018f, .010f, .010f), .002f);
                view.halo = eyeMesh.Bake(root.transform, "OrbitHalo");

                // 4 spinning rotor blades (separate transforms so each spins around Y!) + horizontal orange shroud rings
                view.rotors = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    var rotorMesh = new ShellMesh();
                    rotorMesh.Panel(carbon, Vector3.zero, new Vector3(.215f, .005f, .022f), .0015f);
                    rotorMesh.Panel(carbon, Vector3.zero, new Vector3(.022f, .005f, .215f), .0015f);
                    var rt = rotorMesh.Bake(view.disc, "OrbitRotor" + i);
                    rt.localPosition = pods[i] + Vector3.up * .048f;
                    view.rotors[i] = rt;

                    var guardMesh = new ShellMesh();
                    guardMesh.Ring(new Color32(255, 132, 52, 255), .104f, .118f, -.005f, .005f, .0015f, 0, 360, 20);
                    var gt = guardMesh.Bake(view.disc, "OrbitGuard" + i);
                    gt.localPosition = pods[i] + Vector3.up * .048f;
                    gt.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                // Fiery orange shockwave ring + radial hit sparks (matches 12.00s frame of reference video!)
                var sparks = new ShellMesh();
                sparks.Ring(flashOrange, .145f, .185f, -.016f, .016f, .006f, 0, 360, 28);
                sparks.Ring(flashGold, .158f, .172f, -.020f, .020f, .003f, 0, 360, 24);
                sparks.Sectors(8, flashGold, .195f, .275f, -.014f, .014f, 0, 6);
                sparks.Sectors(6, flashOrange, .065f, .135f, -.024f, .024f, 22, 8);
                view.burst = sparks.Bake(root.transform, "OrbitBurst");
                view.burst.gameObject.SetActive(false);

                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<TargetView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

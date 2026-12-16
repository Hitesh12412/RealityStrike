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

                var gunDark = new Color32(26, 30, 38, 74);
                var carbon = new Color32(18, 20, 25, 0);
                var armor = new Color32(48, 54, 64, 74);
                var titanium = new Color32(84, 92, 106, 74);
                var copperAccent = new Color32(186, 112, 62, 210);
                var redEyeCore = new Color32(255, 64, 48, 255);
                var redEyeRing = new Color32(255, 22, 18, 255);
                var flashGold = new Color32(255, 206, 98, 255);
                var flashOrange = new Color32(255, 112, 34, 255);

                // Sleek angular stealth fuselage + tapered nose & tail fins
                chassis.Loft(gunDark,
                    (-.122f, .042f, -.032f, .048f),
                    (-.068f, .062f, -.050f, .082f),
                    (.055f, .064f, -.052f, .086f),
                    (.126f, .044f, -.036f, .052f));
                // Beveled carbon upper cowl + recessed titanium vents + ventral sensor pod
                chassis.Panel(armor, new Vector3(0f, .062f, .006f), new Vector3(.118f, .022f, .148f), .006f);
                chassis.Panel(carbon, new Vector3(0f, -.052f, .008f), new Vector3(.082f, .024f, .112f), .005f);
                chassis.Panel(titanium, new Vector3(0f, .074f, -.016f), new Vector3(.052f, .010f, .072f), .002f);
                chassis.Panel(copperAccent, new Vector3(0f, .079f, .012f), new Vector3(.032f, .006f, .036f), .0015f);
                // Side micro-intake nacelles
                for (int s = -1; s <= 1; s += 2)
                {
                    chassis.Panel(armor, new Vector3(s * .092f, .008f, -.010f), new Vector3(.028f, .036f, .096f), .005f);
                    chassis.Panel(titanium, new Vector3(s * .106f, .008f, -.014f), new Vector3(.006f, .016f, .052f), .001f);
                }

                // 4 slim swept carbon arms extending to brushless motor bells
                Vector3[] pods =
                {
                    new(-.255f, .034f, .132f),
                    new(.255f, .034f, .132f),
                    new(-.238f, .024f, -.142f),
                    new(.238f, .024f, -.142f)
                };
                foreach (var pod in pods)
                {
                    Vector3 anchor = new Vector3(Mathf.Sign(pod.x) * .068f, .012f, Mathf.Sign(pod.z) * .048f);
                    chassis.TubeElliptic(carbon, new[] { anchor, Vector3.Lerp(anchor, pod, .5f), pod },
                        new[] { new Vector2(.017f, .011f), new Vector2(.014f, .009f), new Vector2(.013f, .009f) },
                        Vector3.up, 8);
                    chassis.Panel(gunDark, pod + Vector3.up * .014f, new Vector3(.040f, .032f, .040f), .009f);
                    chassis.Panel(titanium, pod + Vector3.up * .030f, new Vector3(.032f, .008f, .032f), .005f);
                }
                view.disc = chassis.Bake(root.transform, "OrbitFace");

                // Glowing red central optical gimbal eye + twin micro tracking LEDs (faces -Z toward player)
                var eyeMesh = new ShellMesh();
                eyeMesh.Ring(gunDark, .034f, .052f, -.134f, -.096f, .005f, 0, 360, 24);
                eyeMesh.Ring(titanium, .042f, .050f, -.136f, -.126f, .002f, 0, 360, 24);
                eyeMesh.Ring(redEyeRing, .018f, .034f, -.138f, -.122f, .002f, 0, 360, 20);
                eyeMesh.Ring(redEyeCore, 0f, .019f, -.140f, -.126f, .002f, 0, 360, 16);
                eyeMesh.Panel(redEyeRing, new Vector3(-.255f, .010f, .118f), new Vector3(.014f, .007f, .007f), .0015f);
                eyeMesh.Panel(redEyeRing, new Vector3(.255f, .010f, .118f), new Vector3(.014f, .007f, .007f), .0015f);
                view.halo = eyeMesh.Bake(root.transform, "OrbitHalo");

                // 4 realistic swept rotor assemblies + subtle dark motion-blur prop rings (no orange toy donuts!)
                view.rotors = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    var rotorMesh = new ShellMesh();
                    rotorMesh.Panel(titanium, Vector3.zero, new Vector3(.024f, .008f, .024f), .003f);
                    rotorMesh.Panel(carbon, new Vector3(.062f, 0f, .004f), new Vector3(.122f, .003f, .017f), .001f, new Vector3(6f, 0f, 0f));
                    rotorMesh.Panel(carbon, new Vector3(-.062f, 0f, -.004f), new Vector3(.122f, .003f, .017f), .001f, new Vector3(-6f, 0f, 0f));
                    rotorMesh.Panel(armor, new Vector3(.112f, 0f, .004f), new Vector3(.022f, .003f, .015f), .001f);
                    rotorMesh.Panel(armor, new Vector3(-.112f, 0f, -.004f), new Vector3(.022f, .003f, .015f), .001f);
                    var rt = rotorMesh.Bake(view.disc, "OrbitRotor" + i);
                    rt.localPosition = pods[i] + Vector3.up * .038f;
                    view.rotors[i] = rt;

                    var guardMesh = new ShellMesh();
                    guardMesh.Ring(new Color32(58, 64, 74, 74), .118f, .126f, -.0025f, .0025f, .001f, 0, 360, 24);
                    var gt = guardMesh.Bake(view.disc, "OrbitGuard" + i);
                    gt.localPosition = pods[i] + Vector3.up * .038f;
                    gt.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                // Sharp fiery orange/gold shockwave ring + radial hit sparks
                var sparks = new ShellMesh();
                sparks.Ring(flashOrange, .145f, .185f, -.016f, .016f, .006f, 0, 360, 28);
                sparks.Ring(flashGold, .158f, .172f, -.020f, .020f, .003f, 0, 360, 24);
                sparks.Sectors(8, flashGold, .195f, .285f, -.014f, .014f, 0, 5);
                sparks.Sectors(6, flashOrange, .065f, .135f, -.024f, .024f, 22, 7);
                view.burst = sparks.Bake(root.transform, "OrbitBurst");
                view.burst.gameObject.SetActive(false);

                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<TargetView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

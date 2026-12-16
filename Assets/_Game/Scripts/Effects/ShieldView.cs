using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RealityStrike.Effects
{
    public sealed class ShieldView : MonoBehaviour
    {
        [SerializeField] Transform lattice = null;
        [SerializeField] Transform ring = null;
        [SerializeField] Transform hitFlash = null;

        float age;
        float hitAge = 1f;
        bool lockedOn;

        public void SetLocked(bool on) => lockedOn = on;

        public void PulseHit()
        {
            hitAge = 0f;
            if (hitFlash) hitFlash.gameObject.SetActive(true);
        }

        void OnEnable()
        {
            age = 0f;
            hitAge = 1f;
            if (hitFlash) hitFlash.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            hitAge += dt;

            float pulse = 1f + .035f * Mathf.Sin(age * 4.2f);
            float hitBump = hitAge < .24f ? .24f * Mathf.Sin(hitAge / .24f * Mathf.PI) : 0f;

            if (lattice)
            {
                lattice.localScale = Vector3.one * (pulse + hitBump);
                lattice.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 1.1f) * 6f);
            }
            if (ring)
            {
                ring.localScale = Vector3.one * ((lockedOn ? 1.08f : .96f) + hitBump * .9f);
                ring.localRotation = Quaternion.Euler(0f, 0f, age * (lockedOn ? 65f : 22f));
            }
            if (hitFlash)
            {
                bool active = hitAge < .22f;
                if (hitFlash.gameObject.activeSelf != active) hitFlash.gameObject.SetActive(active);
                if (active)
                {
                    float t = hitAge / .22f;
                    hitFlash.localScale = Vector3.one * (1f + .55f * t);
                    hitFlash.localRotation = Quaternion.Euler(0f, 0f, t * 48f);
                }
            }
        }

#if UNITY_EDITOR
        public static ShieldView CreatePrefab(string assetPath)
        {
            var root = new GameObject("Shield");
            try
            {
                var view = root.AddComponent<ShieldView>();
                var hexBlue = new Color32(55, 168, 255, 255);
                var hexCyan = new Color32(78, 248, 232, 255);
                var hexIce = new Color32(210, 252, 255, 255);
                var darkFrame = new Color32(16, 36, 58, 64);

                var grid = new ShellMesh();
                // Outer hexagon ring + 6 spokes + inner hexagon core
                grid.Ring(hexBlue, .205f, .222f, -.006f, .006f, .0015f, 0f, 360f, 6);
                grid.Ring(hexCyan, .135f, .148f, -.005f, .005f, .0012f, 0f, 360f, 6);
                grid.Ring(hexCyan, .058f, .070f, -.005f, .005f, .001f, 0f, 360f, 6);
                grid.Ring(hexIce, 0f, .022f, -.005f, .005f, .001f, 0f, 360f, 6);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f;
                    var dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f);
                    grid.Panel(hexBlue, dir * .135f, new Vector3(.155f, .008f, .008f), .001f, new Vector3(0, 0, a));
                }
                // Satellite mini-hexagons on the perimeter like an energy forcefield
                for (int i = 0; i < 6; i++)
                {
                    float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                    var center = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * .175f;
                    for (int s = 0; s < 6; s++)
                    {
                        float sa = s * 60f * Mathf.Deg2Rad;
                        var p = center + new Vector3(Mathf.Cos(sa), Mathf.Sin(sa), 0f) * .028f;
                        grid.Panel(hexCyan, p, new Vector3(.028f, .005f, .006f), .0008f, new Vector3(0, 0, s * 60f + 90f));
                    }
                }
                view.lattice = grid.Bake(root.transform, "ShieldLattice");

                var rim = new ShellMesh();
                rim.Sectors(3, darkFrame, .238f, .258f, -.008f, .008f, 0, 80, .002f);
                rim.Sectors(3, hexCyan, .242f, .252f, -.010f, -.005f, 0, 74, .001f);
                view.ring = rim.Bake(root.transform, "ShieldRing");

                var flash = new ShellMesh();
                flash.Ring(hexIce, .09f, .235f, -.012f, .012f, .002f, 0f, 360f, 6);
                flash.Sectors(6, hexCyan, .24f, .31f, -.010f, .010f, 0, 12, .001f);
                view.hitFlash = flash.Bake(root.transform, "ShieldHit");
                view.hitFlash.gameObject.SetActive(false);

                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<ShieldView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

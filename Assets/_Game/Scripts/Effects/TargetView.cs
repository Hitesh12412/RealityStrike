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
        float age;
        float popAge;
        bool popping;
        bool scored;

        void OnEnable()
        {
            age = popAge = 0;
            popping = false;
            if (!disc) return;
            disc.localScale = Vector3.one;
            halo.localScale = Vector3.one;
            burst.gameObject.SetActive(false);
        }

        public void Pop(bool hit)
        {
            if (popping) return;
            popping = true;
            scored = hit;
            burst.gameObject.SetActive(hit);
        }

        void Update()
        {
            age += Time.deltaTime;
            // Keep the visual center within 6 mm of the logical target center.
            disc.localPosition = halo.localPosition = Vector3.up * (.006f * Mathf.Sin(3.9f * age));
            halo.localRotation = Quaternion.Euler(0f, 0f, 43f * age);
            if (!popping) return;

            popAge += Time.deltaTime;
            float t = Mathf.Clamp01(popAge / .34f);
            float shrink = 1f - Mathf.SmoothStep(0f, 1f, t);
            disc.localScale = Vector3.one * shrink;
            halo.localScale = Vector3.one * (scored ? shrink + .58f * Mathf.Sin(t * Mathf.PI) : shrink);
            if (scored)
            {
                burst.localRotation = Quaternion.Euler(0, 0, 28f * t);
                burst.localScale = Vector3.one * (Mathf.Sin(Mathf.PI * t) * 1.24f);
            }
            if (t >= 1f)
            {
                burst.gameObject.SetActive(false);
                halo.localScale = Vector3.zero;
            }
        }

#if UNITY_EDITOR
        public static TargetView CreatePrefab(string assetPath)
        {
            var root = new GameObject("Orbit");
            try
            {
                var view = root.AddComponent<TargetView>();
                var face = new ShellMesh();
                face.Ring(Ink, 0, .166f, -.018f, .036f, .008f);
                face.Ring(Teal, .14f, .164f, -.024f, -.016f);
                face.Ring(Mint, .151f, .158f, -.027f, -.023f);
                face.Ring(Ivory, .102f, .132f, -.028f, -.016f, .003f);
                face.Sectors(4, Ink, .114f, .133f, -.03f, -.027f, 0, 9);
                face.Ring(Mango, 0, .084f, -.032f, -.017f, .007f);
                face.Ring(Ember, 0, .071f, -.035f, -.031f);
                face.Ring(Ice, 0, .032f, -.038f, -.034f);
                view.disc = face.Bake(root.transform, "OrbitFace");

                var rim = new ShellMesh();
                rim.Sectors(3, Ink, .171f, .22f, -.017f, .02f, 0, 96, .006f);
                rim.Sectors(3, Mango, .18f, .214f, -.024f, -.016f, 0, 86);
                rim.Sectors(3, Ember, .185f, .204f, -.027f, -.023f, 4, 73);
                rim.Sectors(3, Ice, .181f, .21f, -.028f, -.024f, -38, 5);
                rim.Sectors(3, Mint, .18f, .193f, -.01f, .005f, 60, 12);
                view.halo = rim.Bake(root.transform, "OrbitHalo");

                var sparks = new ShellMesh();
                sparks.Sectors(8, Mint, .20f, .279f, -.046f, -.042f, 0, 4);
                sparks.Sectors(8, Ice, .149f, .183f, -.046f, -.042f, 17, 6);
                view.burst = sparks.Bake(root.transform, "OrbitBurst");
                view.burst.gameObject.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<TargetView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

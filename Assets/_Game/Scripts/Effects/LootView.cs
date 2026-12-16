using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RealityStrike.Effects
{
    public sealed class LootView : MonoBehaviour
    {
        [SerializeField] Transform crate = null;
        [SerializeField] Transform halo = null;

        float age;

        void Update()
        {
            age += Time.deltaTime;
            if (crate)
            {
                crate.localPosition = Vector3.up * (.04f * Mathf.Sin(age * 2.6f));
                crate.localRotation = Quaternion.Euler(14f, age * 52f, 0f);
            }
            if (halo)
            {
                halo.localPosition = Vector3.up * (.04f * Mathf.Sin(age * 2.6f));
                halo.localRotation = Quaternion.Euler(78f, 0f, -age * 42f);
            }
        }

#if UNITY_EDITOR
        public static LootView CreatePrefab(string assetPath)
        {
            var root = new GameObject("Loot");
            try
            {
                var view = root.AddComponent<LootView>();
                var blue = new Color32(58, 152, 255, 255);
                var cyan = new Color32(95, 248, 255, 255);
                var dark = new Color32(18, 34, 56, 64);

                var box = new ShellMesh();
                box.Panel(dark, Vector3.zero, new Vector3(.18f, .16f, .18f), .016f);
                box.Panel(blue, Vector3.zero, new Vector3(.195f, .05f, .195f), .008f);
                box.Panel(cyan, Vector3.zero, new Vector3(.05f, .175f, .195f), .006f);
                box.Panel(cyan, Vector3.zero, new Vector3(.195f, .175f, .05f), .006f);
                view.crate = box.Bake(root.transform, "LootCrate");

                var ring = new ShellMesh();
                ring.Ring(blue, .18f, .21f, -.008f, .008f, .002f, 0f, 360f, 16);
                ring.Sectors(4, cyan, .215f, .24f, -.006f, .006f, 0f, 28f, .001f);
                view.halo = ring.Bake(root.transform, "LootHalo");

                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<LootView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

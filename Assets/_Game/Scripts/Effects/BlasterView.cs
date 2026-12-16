using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using static RealityStrike.Effects.ShellMesh;
#endif

namespace RealityStrike.Effects
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BlasterView : MonoBehaviour
    {
        [SerializeField] Transform shell = null;
        [SerializeField] Transform wheel = null;
        [SerializeField] Transform flash = null;
        Camera view;
        AudioSource speaker;
        AudioClip pulse;
        AudioClip chime;
        AudioClip charge;
        float shotAge = 1f;
        float spin;
        float equipAge;
        bool muted;

        // Progress comes from the round, so animation can never grant ammunition.
        public float ReloadProgress { get; set; } = -1f;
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
            pulse = Sweep("Pulse", .17f, 820f, 179f);
            chime = Sweep("Score", .20f, 955f, 1370f);
            charge = Sweep("Charge", .68f, 166f, 662f);
        }

        void OnDestroy()
        {
            if (pulse) Destroy(pulse);
            if (chime) Destroy(chime);
            if (charge) Destroy(charge);
        }

        public void Attach(Camera camera)
        {
            view = camera;
            transform.SetParent(view.transform, false);
            transform.localRotation = Quaternion.identity;
            equipAge = 0;
            PositionModel();
        }

        public void Shot(bool hit)
        {
            shotAge = 0f;
            if (Muted || !speaker || !speaker.isActiveAndEnabled) return;
            speaker.PlayOneShot(pulse, .38f);
            if (hit) speaker.PlayOneShot(chime, .26f);
        }

        public void Reload()
        {
            if (!Muted && speaker && speaker.isActiveAndEnabled)
                speaker.PlayOneShot(charge, .25f);
        }

        void LateUpdate()
        {
            if (!view) return;
            PositionModel();

            float kick = Mathf.Clamp01(1f - shotAge / .20f);
            kick *= kick;
            float equip = 1f - Mathf.SmoothStep(0f, 1f, equipAge / .32f);
            float reload = Mathf.Sin(Mathf.PI * Mathf.Clamp01(ReloadProgress));
            float idle = .003f * Mathf.Sin(Time.time * 2.8f);
            // All movement stays under this object, independent of the tracked pose.
            shell.localPosition = new Vector3(-.026f * reload, idle - .33f * equip - .055f * reload, -.033f * kick);
            shell.localRotation = Quaternion.Euler(-7f - 7f * kick - 9f * reload + 23f * equip,
                -16f - 11f * reload, -8f - 46f * reload);
            spin = Mathf.Repeat(spin + Time.deltaTime * (12f + 560f * reload + 475f * kick), 360f);
            wheel.localRotation = Quaternion.Euler(0, 0, spin);
            bool glowing = shotAge < .115f;
            if (flash.gameObject.activeSelf != glowing) flash.gameObject.SetActive(glowing);
            if (glowing)
            {
                flash.localScale = Vector3.one * (1f - shotAge / .115f);
                flash.localRotation = Quaternion.Euler(0, 0, shotAge * 170f);
            }
            shotAge += Time.deltaTime;
            equipAge += Time.deltaTime;
        }

        void PositionModel()
        {
            // Model units are fractions of screen height. Use the real projection even on
            // calibrated cameras with an off-center principal point or changing field of view.
            float distance = Mathf.Max(.35f, 1.45f * view.nearClipPlane);
            var point = view.ViewportToWorldPoint(new Vector3(.672f, .093f, distance));
            transform.localPosition = view.transform.InverseTransformPoint(point);
            float height = 2f * distance / Mathf.Max(.1f, Mathf.Abs(view.projectionMatrix.m11));
            transform.localScale = Vector3.one * height;
        }

        static AudioClip Sweep(string name, float duration, float from, float to)
        {
            const int rate = 22050;
            var samples = new float[Mathf.RoundToInt(rate * duration)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, Mathf.Sqrt(t)) / rate;
                float envelope = Mathf.Min(1f, i / 105f) * (1f - t) * (1f - t);
                samples[i] = envelope * (.8f * Mathf.Sin(phase) + .2f * Mathf.Sin(2f * phase));
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

#if UNITY_EDITOR
        public static BlasterView CreatePrefab(string assetPath)
        {
            var root = new GameObject("Sunbeam");
            try
            {
                var view = root.AddComponent<BlasterView>();
                var audio = root.GetComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 0f;
                view.shell = BuildShell(root.transform);

                var fins = new ShellMesh();
                fins.Sectors(5, Teal, .081f, .108f, .225f, .286f, 0, 44, .005f);
                fins.Sectors(5, Ivory, .097f, .112f, .23f, .281f, 0, 32);
                fins.Sectors(5, Mango, .102f, .115f, .238f, .264f, 0, 23);
                fins.Sectors(6, Mint, .067f, .078f, -.026f, -.021f, 0, 46);
                view.wheel = fins.Bake(view.shell, "SunbeamRotor");

                var light = new ShellMesh();
                light.Sectors(7, Mint, .055f, .128f, 0, .032f, 0, 9);
                light.Sectors(7, Ice, .10f, .143f, .022f, .034f, 24, 4);
                light.Ring(Ice, 0, .09f, 0, .098f, .028f);
                view.flash = light.Bake(view.shell, "SunbeamPulse");
                view.flash.localPosition = Vector3.forward * .446f;
                view.flash.gameObject.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<BlasterView>();
            }
            finally { DestroyImmediate(root); }
        }

        static Transform BuildShell(Transform parent)
        {
            var body = new ShellMesh();
            // Warm split casing, with luminous slits between the panels.
            body.Ring(Ink, 0, .122f, 0, .185f, .016f);
            body.Ring(Mango, .075f, .133f, -.006f, .055f, .012f);
            body.Ring(Teal, .114f, .127f, .046f, .169f);
            body.Ring(Mint, .116f, .129f, .058f, .151f);
            body.Sectors(4, Ivory, .117f, .14f, .041f, .16f, 90, 83, .009f);
            body.Sectors(4, Ink, .133f, .144f, .06f, .143f, 90, 24, .004f);
            body.Sectors(4, Mint, .138f, .145f, .073f, .13f, 90, 8);
            body.Ring(Ink, .094f, .132f, .156f, .184f, .005f);
            body.Ring(Mango, .084f, .122f, .183f, .215f, .006f);

            // Recessed energy dial on the back of the shell.
            body.Ring(Ink, 0, .099f, -.021f, .017f, .007f);
            body.Ring(Ivory, .086f, .092f, -.023f, -.020f);
            body.Ring(Teal, 0, .058f, -.028f, -.019f, .004f);
            body.Ring(Mint, 0, .041f, -.031f, -.027f);
            body.Ring(Ice, 0, .021f, -.033f, -.03f);
            body.Sectors(3, Ivory, .107f, .12f, -.008f, 0f, 90, 22);

            // Floating ring stack around the cyan center.
            body.Ring(Mint, 0, .079f, .208f, .343f, .006f);
            body.Ring(Ink, .076f, .091f, .211f, .221f);
            body.Ring(Ink, .076f, .091f, .294f, .305f);
            body.Ring(Teal, 0, .106f, .314f, .384f, .008f);
            body.Ring(Ivory, .086f, .119f, .328f, .382f, .011f);
            body.Ring(Mango, .052f, .103f, .38f, .423f, .01f);
            body.Ring(Mint, 0, .072f, .409f, .447f, .008f);
            return body.Bake(parent, "SunbeamShell");
        }
#endif
    }
}

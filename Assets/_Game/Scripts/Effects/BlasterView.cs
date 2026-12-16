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
        float shotAge = 1f;
        float equipAge;
        bool muted;
        bool showcase;
        float sway;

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
            pulse = ArcadeSound.Shot(style);
            chime = Sweep("Score", .20f, 955f, 1370f);
            charge = ArcadeSound.Reload(style);
        }

        void OnDestroy()
        {
            if (pulse) Destroy(pulse);
            if (chime) Destroy(chime);
            if (charge) Destroy(charge);
        }

        public void Attach(Camera camera)
        {
            showcase = false;
            view = camera;
            transform.SetParent(view.transform, false);
            transform.localRotation = Quaternion.identity;
            equipAge = 0;
            PositionModel();
        }

        public void Showcase()
        {
            showcase = true;
            equipAge = 1;
        }

        public void Equip()
        {
            equipAge = 0;
            shotAge = 1;
            ReloadProgress = -1;
            flash.gameObject.SetActive(false);
        }

        public void Shot(bool hit)
        {
            shotAge = 0f;
            sway = sway > 0 ? -1f : 1f;
            if (Muted || !speaker || !speaker.isActiveAndEnabled) return;
            speaker.pitch = 1f + .025f * sway;
            speaker.PlayOneShot(pulse, .82f);
            if (hit) speaker.PlayOneShot(chime, .15f);
        }

        public void Reload()
        {
            if (!Muted && speaker && speaker.isActiveAndEnabled)
                speaker.PlayOneShot(charge, .58f);
        }

        void LateUpdate()
        {
            if (showcase)
            {
                transform.localRotation = Quaternion.Euler(0,-73f+Mathf.Sin(Time.time*.8f)*10,0);
                transform.localPosition = -(transform.localRotation * Vector3.forward) * .167f
                    + Vector3.up * .036f;
            }
            else if (view) PositionModel();
            else return;

            float recovery = style == 1 ? .16f : style == 2 ? .32f : .22f;
            float t = Mathf.Clamp01(shotAge / recovery);
            float kick = (1f-t)*(1f-t)*Mathf.Cos(4.7f*t);
            float impact = kick * (style == 1 ? .72f : style == 2 ? 1.45f : 1);
            // Keep the animated tip within the short turntable viewport.
            if (showcase) impact *= .34f;
            float equip = 1f - Mathf.SmoothStep(0f, 1f, equipAge / .32f);
            float reload = Mathf.Sin(Mathf.PI * Mathf.Clamp01(ReloadProgress));
            float idle = .003f * Mathf.Sin(Time.time * 2.8f);
            // All movement stays under this object, independent of the tracked pose.
            shell.localPosition = new Vector3(-.026f * reload, idle - .33f * equip - .055f * reload + .017f*impact, -.056f * impact);
            shell.localRotation = Quaternion.Euler((showcase ? -9 : -10) - 11f * impact - 9f * reload + 23f * equip,
                (showcase ? 0 : -20) - 11f * reload + sway*impact*2, (showcase ? 0 : -8) - 46f * reload + sway*impact*4);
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
            var point = view.ViewportToWorldPoint(new Vector3(.672f, .109f, distance));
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
                view.interval = model == 1 ? .14f : model == 2 ? .26f : .20f;
                ArcadeShells.Build(model,root.transform,out view.shell,out _,out view.flash);
                return PrefabUtility.SaveAsPrefabAsset(root, assetPath).GetComponent<BlasterView>();
            }
            finally { DestroyImmediate(root); }
        }
#endif
    }
}

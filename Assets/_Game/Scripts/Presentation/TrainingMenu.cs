using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RealityStrike.Effects;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class TrainingMenu : MonoBehaviour
    {
        [SerializeField] Font body, display;
        [SerializeField] Texture2D arena;
        [SerializeField] RectTransform safe;
        [SerializeField] BlasterView[] loadout;
        internal static bool RequestAR { get; private set; }
        internal static bool Muted { get; private set; }
        bool loading;
        Text sound;
        GameObject help;

        public void Configure(Font bodyFont, Font displayFont, Texture2D background, RectTransform safeArea)
        {
            body = bodyFont;
            display = displayFont;
            arena = background;
            safe = safeArea;
        }

        void Awake()
        {
            var ui = new ScreenUI(body, display);
            var background = Fill(transform, "Arena").gameObject.AddComponent<RawImage>();
            background.transform.SetAsFirstSibling();
            background.raycastTarget = false;
            background.texture = arena;
            var fit = background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = arena.width / (float)arena.height;
            var column = Rect(safe, "Solo", new Vector2(.055f, .5f), 0, 0, 550, 650);
            column.pivot = Left;

            for (int i = 0; i < 3; i++)
            {
                var dash = Panel(column, "Stripe", Left, 13 + i * 13, 266, 8, 24, Cyan);
                dash.transform.localRotation = Quaternion.Euler(0,0,-22);
            }
            ui.Label(column, "SOLO    /    OFFLINE", Left, 189,266,260,40,22,Cyan,false,TextAnchor.MiddleLeft);
            ui.Label(column, "REALITY", Left, 271,169,550,150,110,Color.white,true,TextAnchor.MiddleLeft);
            ui.Label(column, "STRIKE", Left, 271,70,550,150,118,Orange,true,TextAnchor.MiddleLeft);
            ui.Label(column, "Tap the drones before time runs out.", Left, 265,-38,520,50,27,IceText,false,TextAnchor.MiddleLeft);

            var start = ui.Button(column, "CAMERA TRAINING", Left, 196,-124,380,78,Cyan,Ink,()=>StartRound(false),28);
            var ar = ui.Button(column, "AR TRAINING", Left, 196,-221,380,78,Plate,Color.white,()=>StartRound(true),28);
            foreach (var b in new[]{start,ar})
            {
                var label = b.GetComponentInChildren<Text>();
                label.rectTransform.anchoredPosition = new Vector2(30,0);
                label.rectTransform.sizeDelta = new Vector2(270,65);
                label.alignment = TextAnchor.MiddleLeft;
                var c = b == start ? Ink : Cyan;
                Panel(b.transform,"Lens",Left,44,0,32,32,c,0,3);
                Panel(b.transform,"Core",Left,44,0,14,14,c,0,8);
            }

            sound = ui.Button(safe,"SOUND ON",TR,-116,-57,174,62,Plate,IceText,ToggleSound,22)
                .GetComponentInChildren<Text>();
            sound.text = Muted ? "SOUND OFF" : "SOUND ON";
            if (!Object.FindAnyObjectByType<AudioListener>())
                Camera.main.gameObject.AddComponent<AudioListener>();
            ui.Button(safe,"WI-FI ROOMS",TR,-173,-145,287,72,Cyan,Ink,()=>SceneManager.LoadScene("NetworkSandbox"));
            Fill(safe,"Loadout panel").gameObject.AddComponent<LoadoutPanel>().Build(ui,safe,loadout);
            help = Fill(safe, "Instructions").gameObject;
            ui.Button(safe, "HOW TO PLAY", BR,-151,68,236,64,Plate,IceText,()=>help.SetActive(true),22);
            help.transform.SetAsLastSibling();
            Dim(help.transform);
            var card = Panel(help.transform,"Guide",Middle,0,0,800,536,Ink,24).transform;
            ui.Label(card,"HOW TO PLAY",Middle,0,190,680,86,54,Cyan,true);
            ui.Label(card, "Stay still in a clear, private area. Only the floating drones score.\n\n" +
                "Camera training overlays drones on your rear camera. AR training places them above a scanned floor on supported phones.\n\n" +
                "Tap drones or hold FIRE. Tap the model name above RELOAD to switch. Escaped drones cost health. Images stay on this device.",
                Middle,0,16,670,266,26,IceText,false,TextAnchor.MiddleLeft);
            ui.Button(card, "GOT IT", Middle,0,-185,340,70,Cyan,Ink,()=>help.SetActive(false));
            help.SetActive(false);
        }

        void ToggleSound()
        {
            Muted = !Muted;
            sound.text = Muted ? "SOUND OFF" : "SOUND ON";
        }

        public void StartRound(bool ar)
        {
            if (loading) return;
            loading = true;
            RequestAR = ar;
            SceneManager.LoadSceneAsync("ARGameplay");
        }
    }
}

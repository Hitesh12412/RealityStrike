using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RealityStrike.Effects;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    internal sealed class LoadoutPanel : MonoBehaviour
    {
        const string Key = "training.blaster.v1";
        public static int Selected => Mathf.Clamp(PlayerPrefs.GetInt(Key, 3), 0, 3);
        public static void Choose(int index)
        {
            PlayerPrefs.SetInt(Key,index);
            PlayerPrefs.Save();
        }

        BlasterView[] models;
        BlasterView sample;
        RenderTexture texture;
        Camera preview;
        Text selection, title, description, audition;
        PanelShape[] tabs;
        int current;
        float nextShot;
        Transform turntable;

        public void Build(ScreenUI ui, RectTransform safe, BlasterView[] choices)
        {
            models = choices;
            var launch = ui.Button(safe,"LOADOUT",BR,-440,68,308,64,Plate,Cyan,Open,22);
            selection = launch.GetComponentInChildren<Text>();
            selection.text = "LOADOUT   /   " + models[Selected].Title;
            transform.SetAsLastSibling();
            Dim(transform);
            var pane = Panel(transform,"Showroom",Middle,0,0,1090,602,Ink,23).transform;
            ui.Label(pane,"LOADOUT",Middle,-309,229,382,85,54,Color.white,true,TextAnchor.MiddleLeft);
            ui.Button(pane,"CANCEL",Middle,413,228,173,59,Plate,IceText,Close,21);
            tabs = new PanelShape[models.Length];
            for (int i=0;i<models.Length;i++)
            {
                int slot=i;
                float y = models.Length >= 4 ? (122 - i * 82) : (99 - i * 103);
                float h = models.Length >= 4 ? 70 : 85;
                var tab = ui.Button(pane,models[i].Title,Middle,-352,y,296,h,Plate,IceText,()=>Select(slot),26);
                tabs[i] = (PanelShape)tab.targetGraphic;
            }
            var canvas = Rect(pane,"Display",Middle,161,42,670,318);
            var surface = canvas.gameObject.AddComponent<RawImage>();
            surface.raycastTarget = false;
            texture = new RenderTexture(858,408,24,RenderTextureFormat.ARGB32);
            surface.texture = texture;
            var rig = new GameObject("Display rig").transform;
            // Detached from the screen canvas so canvas scaling never stretches the models.
            rig.position = new Vector3(90,0,0);
            turntable = rig;
            preview = new GameObject("Loadout Camera",typeof(Camera)).GetComponent<Camera>();
            preview.transform.SetParent(rig,false);
            preview.transform.localPosition = new Vector3(0,.26f,-2);
            preview.transform.LookAt(rig);
            preview.targetTexture = texture;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = new Color32(27,30,34,255);
            preview.orthographic = true;
            preview.orthographicSize = .294f;
            preview.nearClipPlane = .1f;
            preview.farClipPlane = 4;
            preview.allowHDR = false;
            title = ui.Label(pane,"",Middle,150,-144,660,54,38,Cyan,true);
            description = ui.Label(pane,"",Middle,150,-186,676,40,23,IceText);
            audition = ui.Button(pane,"TEST FIRE",Middle,-351,-220,298,74,Plate,Cyan,TestShot,25)
                .GetComponentInChildren<Text>();
            ui.Button(pane,"EQUIP",Middle,150,-246,360,65,Cyan,Ink,Equip,26);
            Close();
        }

        void Open()
        {
            gameObject.SetActive(true);
            turntable.gameObject.SetActive(true);
            Select(Selected);
        }

        void Select(int index)
        {
            if (sample) { sample.gameObject.SetActive(false); Destroy(sample.gameObject); }
            current=index;
            preview.orthographicSize = .294f;
            sample=Instantiate(models[index],turntable,false);
            sample.Showcase();
            sample.Muted=TrainingMenu.Muted;
            title.text=sample.Title;
            description.text=sample.Description;
            audition.text=sample.Muted ? "TEST FIRE  /  MUTED" : "TEST FIRE";
            nextShot=0;
            for (int i=0;i<tabs.Length;i++)
            {
                tabs[i].color = i==index ? Orange : Plate;
                tabs[i].GetComponentInChildren<Text>().color = i==index ? Ink : IceText;
            }
        }

        void TestShot()
        {
            if (Time.unscaledTime < nextShot) return;
            nextShot=Time.unscaledTime+sample.Interval;
            sample.Shot(false);
            if (Debug.isDebugBuild) Debug.Log("Loadout preview: "+sample.Title);
        }

        void Equip()
        {
            Choose(current);
            selection.text="LOADOUT   /   "+sample.Title;
            if (Debug.isDebugBuild) Debug.Log("Equipped: "+sample.Title);
            Close();
        }

        void Close()
        {
            if (sample) Destroy(sample.gameObject);
            turntable.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        void OnDestroy()
        {
            if (preview) preview.targetTexture=null;
            if (turntable) Destroy(turntable.gameObject);
            if (texture) { texture.Release(); Destroy(texture); }
        }
    }
}

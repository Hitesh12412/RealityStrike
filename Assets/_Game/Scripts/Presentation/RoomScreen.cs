using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RealityStrike.Domain;
using RealityStrike.Networking;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    public sealed class RoomScreen : MonoBehaviour
    {
        [SerializeField] Font body,display;
        [SerializeField] RectTransform safe;
        LanRoomService room;
        ScreenUI ui;
        GameObject form,lobby;
        InputField alias,ip,port,pin;
        Text notice,endpoint,phase,guide,limitLabel;
        Button ready,action;
        readonly Text[] players=new Text[4];
        readonly Button[] remove=new Button[4];
        int capacity=4;
        string invite,endpointText;
        bool hosting;
        float refresh;

        public void Configure(Font font,Font title,RectTransform area)
        {
            body=font;
            display=title;
            safe=area;
        }

        InputField Field(string label,int x,int y,int width,int max,string value,bool number=false)
        {
            ui.Label(form.transform,label,Middle,x,y+55,width,34,21,Cyan,false,TextAnchor.MiddleLeft);
            var background=Panel(form.transform,label,Middle,x,y,width,66,Ink,9);
            background.raycastTarget=true;
            var text=ui.Label(background.transform,"",Middle,0,0,width-32,55,28,Color.white,false,TextAnchor.MiddleLeft);
            text.resizeTextForBestFit=false;
            var field=background.gameObject.AddComponent<InputField>();
            field.targetGraphic=background;
            field.textComponent=text;
            field.characterLimit=max;
            if (number) field.contentType=InputField.ContentType.IntegerNumber;
            field.text=value;
            return field;
        }

        void Awake()
        {
            if (!Object.FindAnyObjectByType<AudioListener>()) Camera.main.gameObject.AddComponent<AudioListener>();
            room=gameObject.AddComponent<LanRoomService>();
            ui=new ScreenUI(body,display);
            ui.Label(safe,"WI-FI ROOMS",Middle,-232,286,660,82,55,Color.white,true,TextAnchor.MiddleLeft);
            ui.Button(safe,"BACK",Middle,472,287,178,63,Plate,IceText,Back);
            form=Panel(safe,"Direct",Middle,0,-8,1130,457,Plate,22).gameObject;
            var f=form.transform;
            Panel(f,"Divider",Middle,-59,0,2,377,Ink);
            FieldLabels(f);
            alias=Field("PLAYER NAME",-317,66,396,14,"Pilot"+Random.Range(100,1000));
            port=Field("UDP PORT",-427,-58,176,5,"7777",true);
            limitLabel=ui.Button(f,"4 PLAYERS",Middle,-214,-58,193,66,Ink,Cyan,()=>{
                capacity=capacity==4?2:capacity+1;
                limitLabel.text=capacity+" PLAYERS";
            },22).GetComponentInChildren<Text>();
            ip=Field("HOST IPv4",252,66,493,15,"");
            pin=Field("ROOM PIN",252,-58,493,6,"",true);
            pin.inputType=InputField.InputType.Password;
            ui.Button(f,"CREATE ROOM",Middle,-317,-158,396,74,Cyan,Ink,()=>Connect(true));
            ui.Button(f,"JOIN ROOM",Middle,252,-158,493,74,Orange,Ink,()=>Connect(false));
            notice=ui.Label(safe,"",Middle,0,-285,1130,75,24,IceText);
            lobby=Panel(safe,"Room",Middle,0,-7,1130,464,Plate,20).gameObject;
            var l=lobby.transform;
            endpoint=ui.Label(l,"",Middle,0,180,1040,55,29,Cyan);
            for (int i=0;i<4;i++)
            {
                int slot=i;
                float y=92-i*78;
                Panel(l,"Slot",Middle,-203,y,660,66,Ink,9);
                players[i]=ui.Label(l,"",Middle,-251,y,525,60,24,IceText,false,TextAnchor.MiddleLeft);
                remove[i]=ui.Button(l,"REMOVE",Middle,53,y,123,48,Plate,Red,()=>{
                    if (slot<room.State.seats.Length) room.Remove(room.State.seats[slot].id);
                },18);
            }
            phase=ui.Label(l,"",Middle,336,99,386,70,36,Color.white,true);
            guide=ui.Label(l,"",Middle,336,34,379,60,22,IceText);
            ready=ui.Button(l,"READY",Middle,336,-49,345,66,Cyan,Ink,ToggleReady);
            action=ui.Button(l,"START",Middle,336,-134,345,66,Orange,Ink,()=>{
                if (room.State.phase==RoomPhase.Lobby) room.Begin();
                else room.ResetLobby();
            });
            lobby.SetActive(false);
            Refresh();
        }

        void FieldLabels(Transform f)
        {
            ui.Label(f,"01    /    YOUR DETAILS",Middle,-317,178,396,46,25,Color.white,true,TextAnchor.MiddleLeft);
            ui.Label(f,"02    /    JOIN A HOST",Middle,252,178,493,46,25,Color.white,true,TextAnchor.MiddleLeft);
        }

        void Connect(bool host)
        {
            if (room.Busy) return;
            hosting=host;
            var address=host ? LanRoomService.Address() : ip.text.Trim();
            if (host && address==null) { room.Close("No private Wi-Fi address found. Connect to Wi-Fi and retry."); return; }
            if (!ushort.TryParse(port.text,out var p)) { room.Close("Enter a port from 1024 to 65535."); return; }
            invite=host ? Random.Range(100000,1000000).ToString() : pin.text;
            endpointText=address+" : "+p;
            room.Open(host,address,p,alias.text.Trim(),invite,capacity);
            Refresh();
        }

        void ToggleReady()
        {
            var seat=room.State?.seats.FirstOrDefault(s=>s.id==room.LocalId);
            if (seat!=null) room.Ready(!seat.ready);
        }

        void Back()
        {
            if (room.Busy) { room.Close(); pin.text=""; Refresh(); }
            else SceneManager.LoadScene("MainMenu");
        }

        void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame==true) Back();
            if (Time.unscaledTime<refresh) return;
            refresh=Time.unscaledTime+.12f;
            Refresh();
        }

        void Refresh()
        {
            var state=room.State;
            form.SetActive(!room.Busy);
            lobby.SetActive(state!=null);
            notice.color=room.Error==null?IceText:Red;
            if (state==null)
            {
                notice.text=room.Error ?? (room.Busy ? "Connecting to host...   /   Back to cancel" :
                    "Use the same private Wi-Fi. Create a room or enter the host address and PIN. No camera required.");
                return;
            }
            notice.text="LAN TEST    /    30 seconds    /    Back leaves the room";
            endpoint.text=endpointText+(hosting?"      PIN   "+invite:"")+"      "+state.seats.Length+" / "+state.capacity+" PLAYERS";
            bool waiting=state.phase==RoomPhase.Lobby;
            bool ended=state.phase==RoomPhase.Finished || state.phase==RoomPhase.Aborted;
            for(int i=0;i<4;i++)
            {
                var s=i<state.seats.Length ? state.seats[i] : null;
                players[i].text=s==null ? (i<state.capacity ? "Open slot" : "Closed") :
                    (s.id==0?"HOST    ":"PLAYER    ")+s.alias+(s.id==room.LocalId?"  (you)":"")+
                    (s.ready?"     READY":"     Waiting");
                players[i].color=s?.ready==true ? Cyan : IceText;
                remove[i].gameObject.SetActive(hosting && waiting && s!=null && s.id!=0);
            }
            phase.text=state.phase.ToString().ToUpperInvariant();
            guide.text=waiting ? (state.CanStart?"All players ready":"Need 2+ players, all ready") :
                ended ? (state.phase==RoomPhase.Aborted?"Player disconnected":"Timer complete") :
                Mathf.Max(0,Mathf.CeilToInt((float)(state.endTime-room.Now)))+" seconds";
            ready.gameObject.SetActive(waiting);
            ready.GetComponentInChildren<Text>().text=state.seats.Any(s=>s.id==room.LocalId && s.ready)?"UNREADY":"READY";
            action.gameObject.SetActive(hosting && (waiting || ended));
            action.interactable=ended || state.CanStart;
            action.GetComponentInChildren<Text>().text=ended?"NEW LOBBY":"START";
        }
    }
}

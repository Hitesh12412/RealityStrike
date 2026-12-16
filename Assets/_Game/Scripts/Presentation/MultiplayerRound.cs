using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RealityStrike.AR;
using RealityStrike.Domain;
using RealityStrike.Effects;
using RealityStrike.Networking;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    public sealed partial class TrainingController
    {
        LanRoomService lan;
        Seat LocalSeat => lan.State?.seats.FirstOrDefault(s=>s.id==lan.LocalId);
        Text standings;
        float nextFire;
        int visibleDrone=-1, countdown=-1;
        RoomState rendered;
        int lastPoints=-1, lastEnergy=-1;
        readonly TrainingRules onlineRules=new TrainingRules();

        bool StartMultiplayer()
        {
            lan=Object.FindObjectsByType<LanRoomService>(FindObjectsInactive.Exclude)
                .FirstOrDefault(service=>service.PlayingScene);
            if (!lan) return false;
            multiplayer=true;
            phase=Phase.Waiting;
            blaster.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            var ui=new ScreenUI(body,display);
            var bar=Panel(safe,"Live scores",Top,0,-105,616,36,new Color32(9,15,22,135),4);
            standings=ui.Label(bar.transform,"",Middle,0,0,600,32,19,IceText);
            bar.gameObject.SetActive(false);
            if (lan.State?.duel == true)
            {
                source.UseDuelCamera();
                PrepareDuel(ui);
            }
            else
            {
                source.UseCamera();
                hud.Dialog("DRONE RUSH","Tap the drone first to score 10 points.",null,null);
            }
            return true;
        }

        void UpdateMultiplayer()
        {
            if (phase==Phase.Leaving) return;
            var state=lan.State;
            if (state==null || state.phase==RoomPhase.Lobby)
            {
                phase=Phase.Leaving;
                lan.PlayingScene=false;
                source.Stop();
                SceneManager.LoadSceneAsync("NetworkSandbox");
                return;
            }
            if (state.phase==RoomPhase.Finished || state.phase==RoomPhase.Aborted)
            {
                foreach (var t in duelTargets)
                {
                    if (t.Marker) t.Marker.gameObject.SetActive(false);
                    if (t.BodyRig) t.BodyRig.gameObject.SetActive(false);
                }
                foreach (var l in duelLoot)
                {
                    if (l.Badge) l.Badge.gameObject.SetActive(false);
                    if (l.View3D) l.View3D.gameObject.SetActive(false);
                }
                if (phase!=Phase.Results) ShowResults(state);
                return;
            }
            if (state.duel && UpdateDuel(state)) return;
            if (state.phase==RoomPhase.Countdown)
            {
                int tick=Mathf.Clamp(Mathf.CeilToInt((float)(state.endTime-lan.Now)),1,3);
                if (tick!=countdown)
                {
                    countdown=tick;
                    hud.Dialog("START IN "+tick,"Tap shared drones first. Each tag earns 10 points.\nEscaped drones cost everyone 10 HP.",null,null);
                }
                return;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame==true)
            {
                if (phase==Phase.Paused) Resume(); else Pause();
                return;
            }
            if (phase==Phase.Paused) return;
            var me=LocalSeat;
            if (me==null) return;
            if (phase==Phase.Waiting)
            {
                phase=Phase.Playing;
                blaster.gameObject.SetActive(true);
                hud.SetActive(true);
                standings.transform.parent.gameObject.SetActive(true);
                hud.Hint(state.duel?"Centre a visible player or tap them to tag":"Tap the moving drone before your friends!",Cyan,2);
                Debug.Log(state.duel?"Camera Duel started":"Drone Rush started");
            }
            SizePreview();
            shotSpread=Mathf.MoveTowards(shotSpread,0,Time.unscaledDeltaTime*3.2f);
            double now=lan.Now;
            if (!state.duel && visibleDrone!=state.drone)
            {
                if (visibleDrone>=0)
                {
                    bool tagged=!string.IsNullOrEmpty(state.lastTag);
                    target.Pop(tagged);
                    if (tagged && state.lastTag==me.alias) hud.FlashHit();
                    hud.Hint(!tagged ? "Drone escaped    -10 HP" :
                        state.lastTag==me.alias ? "You scored    +10" : state.lastTag+"    +10",tagged?Cyan:Red,.85f);
                }
                visibleDrone=state.drone;
                respawn=1;
                hud.HideLifespan();
            }
            if (!state.duel && now>=state.spawn)
            {
                var point=View.ViewportToWorldPoint(new Vector3((float)state.X(now),(float)state.Y(now),2.1f));
                target.transform.SetPositionAndRotation(point,View.transform.rotation);
                if (respawn>0)
                {
                    target.gameObject.SetActive(false);
                    target.gameObject.SetActive(true);
                    respawn=0;
                }
                var screen=TargetScreen;
                float r=Radius(screen);
                hud.ShowTarget(screen,r,Mathf.Clamp01(1-(float)((now-state.spawn)/RoomState.Lifetime)),View.pixelRect);
                bool lockedOn=screen.z>0 && Vector2.Distance(View.pixelRect.center,screen)<=r;
                blaster.SetLaserDistance(2.1f,lockedOn);
                hud.SetAimState(blaster.Aiming,shotSpread,lockedOn);
            }
            if (!state.duel && (rendered!=state || lastPoints!=me.score || lastEnergy!=me.ammo || lastBoardDrone!=state.drone))
            {
                rendered=state;
                lastPoints=me.score;
                lastEnergy=me.ammo;
                lastBoardDrone=state.drone;
                standings.text=string.Join("    /    ",state.seats.OrderByDescending(s=>s.score)
                    .Select(s=>(s.id==me.id?"YOU":s.alias)+"   "+s.score));
                if (Debug.isDebugBuild) Debug.Log($"Drone Rush {state.drone} score {me.score} ammo {me.ammo} hp {me.health}");
            }
            float reload=Mathf.Clamp((float)(me.reloadEnd-now),0,1.5f);
            blaster.ReloadProgress=me.reloadEnd>0 ? 1-reload/1.5f : -1;
            blaster.EmptyLocked=me.ammo==0 && me.reloadEnd==0;
            hud.RenderValues(me.health,me.score,me.ammo,me.reserve,Mathf.Max(0,(float)(state.endTime-now)),
                me.reloadEnd>0,reload,onlineRules,source.Playable?"LIVE":"LAN");
            if (me.Out) hud.Hint("Out of play    /    Watching the match",Orange,.5f);
            if (Keyboard.current?.spaceKey.wasPressedThisFrame==true) FireCenter();
            if (Keyboard.current?.rKey.wasPressedThisFrame==true) Reload();
            if (Keyboard.current?.eKey.wasPressedThisFrame==true || Mouse.current?.rightButton.wasPressedThisFrame==true) ToggleAim();
            if (Keyboard.current?.qKey.wasPressedThisFrame==true) Swap();
            if (FlickToReload && tracker != null && tracker.ConsumeFlickReload()) Reload();
            if (blaster) blaster.SetEnvironmentLight(source.LightBrightness, source.LightTint);
        }

        int lastBoardDrone=-1;

        void MultiplayerShot(Vector2 point)
        {
            var me=LocalSeat;
            if (me==null || me.Out || me.reloadEnd>0 || respawn>0 || Time.unscaledTime<nextFire) return;
            if (me.ammo<=0)
            {
                nextFire=Time.unscaledTime+.18f;
                blaster.EmptyClick();
                hud.Hint("Tap RELOAD",Orange);
                return;
            }
            if (lan.State.duel)
            {
                if (!source.Playable) return;
                Vector2 rayPoint = blaster.Aiming ? View.pixelRect.center : point;
                bool hit = TryDuelHit(rayPoint, out ulong seatId, out var zone, out float depth);
                nextFire = Time.unscaledTime + blaster.Interval;
                blaster.Shot(hit, hit && zone.Damage >= 25);
                shotSpread = Mathf.Min(1f, shotSpread + .42f);
                if (hit)
                {
                    // The host uses its own damage table. No camera pixels or poses go over LAN.
                    lan.Play(SelectedModel, BodyHitbox.EncodeMeters(zone.CenterX),
                        BodyHitbox.EncodeMeters(zone.CenterY), seatId);
                    var ray = View.ScreenPointToRay(rayPoint);
                    ImpactMarker.SpawnShotVisuals(View, blaster.MuzzleWorldPosition, ray.GetPoint(depth),
                        -ray.direction, zone.Damage >= 25 ? ImpactKind.CritHit : ImpactKind.DroneHit, false);
                }
                else
                {
                    lan.Play(SelectedModel, 0, 0, ulong.MaxValue);
                    SpawnMultiplayerMissVisuals(rayPoint);
                }
                return;
            }
            nextFire=Time.unscaledTime+blaster.Interval;
            var p=View.ScreenToViewportPoint(point);
            var screen=TargetScreen;
            bool droneHit=respawn<=0 && screen.z>0 && View.pixelRect.Contains(screen) &&
                Vector2.Distance(point,screen)<=Radius(screen);
            lan.Play(SelectedModel,Mathf.RoundToInt(p.x*1000),Mathf.RoundToInt(p.y*1000));
            blaster.Shot(droneHit);
            if (blaster && View)
            {
                if (droneHit && target)
                    ImpactMarker.SpawnShotVisuals(View, blaster.MuzzleWorldPosition, target.transform.position, -View.transform.forward, ImpactKind.DroneHit, true);
                else
                    SpawnMultiplayerMissVisuals(point);
            }
            shotSpread=Mathf.Min(1f,shotSpread+.4f);
        }

        void SpawnMultiplayerMissVisuals(Vector2 screenPoint)
        {
            if (!blaster || !View) return;
            if (source && source.TryGetWorldRayHit(screenPoint, out var arHit, out var arNorm))
            {
                ImpactMarker.SpawnShotVisuals(View, blaster.MuzzleWorldPosition, arHit, arNorm, ImpactKind.Surface, true);
                return;
            }
            Ray aimRay = View.ScreenPointToRay(screenPoint);
            ImpactMarker.SpawnShotVisuals(View, blaster.MuzzleWorldPosition, aimRay.GetPoint(10f), -aimRay.direction, ImpactKind.Surface, false);
        }

        void ShowResults(RoomState state)
        {
            phase=Phase.Results;
            source.Stop();
            standings.transform.parent.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            blaster.Aiming=false;
            blaster.gameObject.SetActive(false);
            foreach (var t in duelTargets)
            {
                if (t.Marker) t.Marker.gameObject.SetActive(false);
                if (t.BodyRig) t.BodyRig.gameObject.SetActive(false);
            }
            foreach (var l in duelLoot)
            {
                if (l.Badge) l.Badge.gameObject.SetActive(false);
                if (l.View3D) l.View3D.gameObject.SetActive(false);
            }
            var table=state.seats.OrderByDescending(s=>s.health).ThenByDescending(s=>s.score).ToArray();
            bool aborted=state.phase==RoomPhase.Aborted;
            string title=aborted?"MATCH STOPPED":
                table.Length>1 && table[0].score==table[1].score && table[0].health==table[1].health ? "DRAW" :
                table[0].id==lan.LocalId ? "YOU WIN" : table[0].alias+" WINS";
            string ranks=aborted?"A player disconnected.":string.Join("\n",table.Select((s,i)=>
                $"{i+1}.    {s.alias}     {s.score} pts     {s.health} HP"));
            hud.Dialog(title,ranks,lan.Hosting?"REMATCH":"WAITING FOR HOST",lan.Hosting?lan.ResetLobby:null);
            Debug.Log($"LAN {state.phase} scores {string.Join("/",table.Select(s=>s.score))}");
        }
    }
}

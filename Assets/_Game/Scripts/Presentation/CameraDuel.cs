using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RealityStrike.Domain;
using RealityStrike.AR;
using RealityStrike.Effects;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    public sealed partial class TrainingController
    {
        sealed class DuelTarget
        {
            public ulong SeatId;
            public string Alias;
            public Vector3 Anchor; // Unit world-space direction (+Z forward convention via PhoneOrientationTracker)
            public float BaseDist = 3f;
            public Vector3 LockedRivalPos;
            public bool Locked;
            public int LastHealth = 100;
            public InvisibleBodyRig BodyRig; // Invisible 9-part BoxCollider human rig (ZERO visible box!)
            public RectTransform Marker;     // Subtle overhead nameplate + HP bar only (no visible circle/box!)
            public PanelShape HpFill;
            public Text Label;
        }

        sealed class DuelLoot
        {
            public int Id;
            public int Kind;
            public Vector3 Anchor;
            public float BaseDist = 2.2f;
            public LootView View3D;
            public RectTransform Badge;
            public Text DistLabel;
        }

        ArenaMotionService arenaMotion;
        bool locked;
        readonly List<DuelTarget> duelTargets = new();
        readonly List<DuelLoot> duelLoot = new();
        string alignmentStatus, lastShownPickup, lastShownZone;
        int lastHealth = 100;
        float started, nextLock, nextMoveSend;
        Vector3 localArenaPos, myStartArenaPos;
        RectTransform duelContainer;
        ScreenUI duelUi;

        void PrepareDuel(ScreenUI ui)
        {
            started = Time.unscaledTime;
            duelUi = ui;
            duelContainer = Rect(safe.parent, "Duel targets", Middle, 0, 0, 0, 0);
            duelContainer.anchorMin = Vector2.zero;
            duelContainer.anchorMax = Vector2.one;
            duelContainer.sizeDelta = Vector2.zero;

            EnsureTracker();
            arenaMotion = gameObject.AddComponent<ArenaMotionService>();
            arenaMotion.BeginTracking();
            Debug.Log("Duel input: " + tracker.ActiveSource + " (invisible body-part hitbox mode)");
        }

        void OnDestroy()
        {
            if (tracker) tracker.Stop();
            if (arenaMotion) arenaMotion.StopTracking();
            ClearDuelTargets();
            ClearDuelLoot();
            ClearSoloDrones();
        }

        void ClearDuelTargets()
        {
            foreach (var t in duelTargets)
            {
                if (t.BodyRig) Destroy(t.BodyRig.gameObject);
                if (t.Marker) Destroy(t.Marker.gameObject);
            }
            duelTargets.Clear();
        }

        void ClearDuelLoot()
        {
            foreach (var l in duelLoot)
            {
                if (l.View3D) Destroy(l.View3D.gameObject);
                if (l.Badge) Destroy(l.Badge.gameObject);
            }
            duelLoot.Clear();
        }

        void SyncDuelRoster(RoomState state)
        {
            var rivals = state.seats.Where(s => s.id != lan.LocalId).ToArray();
            if (duelTargets.Count == rivals.Length && rivals.All(r => duelTargets.Any(t => t.SeatId == r.id))) return;

            ClearDuelTargets();
            foreach (var rival in rivals)
            {
                // Minimal subtle overhead nameplate only — NO visible hitbox box or giant glowing circle!
                var marker = Rect(duelContainer, "Tag_" + rival.alias, Middle, 0, 0, 260, 56);
                var tag = Panel(marker, "Nameplate", Middle, 0, 0, 260, 48, Plate, 8);
                var label = duelUi.Label(tag.transform, rival.alias + "  100", Middle, 0, 6, 240, 28, 19, Color.white);
                var track = Panel(tag.transform, "Track", Left, 12, -14, 236, 6, new Color32(45, 65, 82, 255));
                track.rectTransform.pivot = Left;
                var hpFill = Panel(tag.transform, "HP", Left, 12, -14, 236, 6, Cyan);
                hpFill.rectTransform.pivot = Left;
                marker.gameObject.SetActive(false);

                // Invisible 9-zone BoxCollider rig matching BodyHitbox (Head/Torso/Stomach/Arms/Hands/Legs)
                var bodyRig = InvisibleBodyRig.Create(rival.id, rival.alias);
                bodyRig.gameObject.SetActive(false);

                duelTargets.Add(new DuelTarget
                {
                    SeatId = rival.id,
                    Alias = rival.alias,
                    LastHealth = rival.health,
                    Marker = marker,
                    HpFill = hpFill,
                    Label = label,
                    BodyRig = bodyRig
                });
            }
        }

        void SyncDuelLoot(RoomState state, Quaternion q)
        {
            if (state.loot == null || state.loot.Length == 0) return;
            if (duelLoot.Count != state.loot.Length)
            {
                ClearDuelLoot();
                int idx = 0;
                foreach (var item in state.loot)
                {
                    int lootId = item.id;
                    var badge = Panel(duelContainer, "Loot_" + item.id, Middle, 0, 0, 86, 86,
                        new Color32(34, 96, 185, 225), 0, 43);
                    Panel(badge.transform, "Rim", Middle, 0, 0, 82, 82, Cyan, 0, 3);
                    string icon = item.kind == 0 ? "AMMO" : "+HP";
                    duelUi.Label(badge.transform, icon, Middle, 0, 8, 72, 28, 17, Color.white, true);
                    var distLabel = duelUi.Label(badge.transform, "2 M", Middle, 0, -16, 70, 24, 16, Cyan);
                    Clickable(badge, () => lan.CollectLoot(lootId));
                    badge.gameObject.SetActive(false);

                    LootView view3D = null;
                    if (lootPrefab)
                    {
                        view3D = Instantiate(lootPrefab);
                        view3D.gameObject.SetActive(false);
                    }
                    float yawOffset = idx == 0 ? -24f : 24f;
                    duelLoot.Add(new DuelLoot
                    {
                        Id = item.id,
                        Kind = item.kind,
                        Anchor = (q * Quaternion.Euler(-5f, yawOffset, 0f)) * Vector3.forward,
                        BaseDist = 2.0f,
                        View3D = view3D,
                        Badge = badge.rectTransform,
                        DistLabel = distLabel
                    });
                    idx++;
                }
            }
        }

        bool ReadDirection(out Quaternion q)
        {
            if (!tracker) EnsureTracker();
            return tracker.TryReadLook(out q);
        }

        Vector3 RivalWorldVector(DuelTarget t, Seat me, Seat rival, out float distMeters)
        {
            if (me == null || rival == null) { distMeters = t.BaseDist; return t.Anchor * t.BaseDist; }
            Vector3 delta = new Vector3(rival.px - t.LockedRivalPos.x, rival.py - t.LockedRivalPos.y, rival.pz - t.LockedRivalPos.z)
                - (localArenaPos - myStartArenaPos);
            Vector3 fwd = new Vector3(t.Anchor.x, 0f, t.Anchor.z);
            if (fwd.sqrMagnitude < .001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 rotatedDelta = right * delta.x + Vector3.up * delta.y + fwd * delta.z;
            Vector3 vec = t.Anchor * t.BaseDist + rotatedDelta;
            distMeters = Mathf.Clamp(vec.magnitude, 1.2f, 35f);
            return vec.normalized * distMeters;
        }

        void PositionBodyRig(DuelTarget t, Quaternion qWorld, Seat me, Seat rival, bool active, out Vector3 worldCenter, out float distMeters)
        {
            Vector3 worldVec = RivalWorldVector(t, me, rival, out distMeters);
            Vector3 camLocal = Quaternion.Inverse(qWorld) * worldVec;
            worldCenter = View.transform.TransformPoint(camLocal);
            if (t.BodyRig)
            {
                t.BodyRig.gameObject.SetActive(active);
                if (active)
                {
                    Vector3 faceCam = (View.transform.position - worldCenter);
                    if (faceCam.sqrMagnitude < .001f) faceCam = -View.transform.forward;
                    // Local +Z faces away from camera so local +X matches viewer's right (L HAND on left, R HAND on right).
                    Quaternion rigRot = Quaternion.LookRotation(-faceCam.normalized, Vector3.up);
                    t.BodyRig.transform.SetPositionAndRotation(worldCenter, rigRot);
                }
            }
        }

        public void LockShield()
        {
            if (!source.Playable || !ReadDirection(out var q) || lan.State?.phase != RoomPhase.Aligning) return;
            SyncDuelRoster(lan.State);
            var me = LocalSeat;
            myStartArenaPos = me != null ? new Vector3(me.px, me.py, me.pz) : Vector3.zero;
            localArenaPos = myStartArenaPos;
            arenaMotion?.ResetOrigin();

            var next = duelTargets.FirstOrDefault(t => !t.Locked);
            if (next != null)
            {
                var rSeat = lan.State.seats.FirstOrDefault(s => s.id == next.SeatId);
                next.Anchor = q * Vector3.forward;
                next.BaseDist = 3.0f;
                next.LockedRivalPos = rSeat != null ? new Vector3(rSeat.px, rSeat.py, rSeat.pz) : Vector3.zero;
                next.Locked = true;
            }
            if (duelTargets.Count > 0 && duelTargets.All(t => t.Locked))
            {
                locked = true;
                lan.Align(true);
                nextLock = Time.unscaledTime + .5f;
                Debug.Log("Duel invisible body hitbox(es) anchored");
            }
            alignmentStatus = null;
        }

        void ReleaseShield()
        {
            locked = false;
            phase = Phase.Waiting;
            foreach (var t in duelTargets)
            {
                t.Locked = false;
                if (t.Marker) t.Marker.gameObject.SetActive(false);
                if (t.BodyRig) t.BodyRig.gameObject.SetActive(false);
            }
            foreach (var l in duelLoot)
            {
                if (l.Badge) l.Badge.gameObject.SetActive(false);
                if (l.View3D) l.View3D.gameObject.SetActive(false);
            }
            hud?.HideAllIndicators();
            standings.transform.parent.gameObject.SetActive(false);
            blaster.gameObject.SetActive(false);
            alignmentStatus = null;
            lan.Align(false);
        }

        public void RecenterDuelTargets()
        {
            if (!Playing || lan?.State?.duel != true || !ReadDirection(out var q)) return;
            myStartArenaPos = localArenaPos;
            arenaMotion?.ResetOrigin();
            int idx = 0;
            int n = duelTargets.Count;
            foreach (var t in duelTargets)
            {
                float spreadAngle = n > 1 ? (idx - (n - 1) * .5f) * 28f : 0f;
                t.Anchor = (q * Quaternion.Euler(0f, spreadAngle, 0f)) * Vector3.forward;
                t.BaseDist = 3.0f;
                var rSeat = lan.State.seats.FirstOrDefault(s => s.id == t.SeatId);
                t.LockedRivalPos = rSeat != null ? new Vector3(rSeat.px, rSeat.py, rSeat.pz) : Vector3.zero;
                idx++;
            }
            for (int i = 0; i < duelLoot.Count; i++)
            {
                duelLoot[i].Anchor = (q * Quaternion.Euler(-5f, i == 0 ? -24f : 24f, 0f)) * Vector3.forward;
                duelLoot[i].BaseDist = 2.0f;
            }
            nextFire = Time.unscaledTime + .45f;
            hud.Hint("Arena targets re-centered", Cyan, .7f);
        }

        // Exposed cleanly for PlayMode tests to aim directly at a rival's invisible body zone.
        public Vector3 GetRivalBodyPartScreen(int rivalIndex, BodyPart part)
        {
            if (rivalIndex < 0 || rivalIndex >= duelTargets.Count) return Vector3.zero;
            var rig = duelTargets[rivalIndex].BodyRig;
            if (!rig) return Vector3.zero;
            var child = rig.transform.Find("Box_" + part);
            return child ? View.WorldToScreenPoint(child.position) : Vector3.zero;
        }

        bool UpdateDuel(RoomState state)
        {
            SizePreview();
            SyncDuelRoster(state);
            var me = LocalSeat;
            if (me == null || duelTargets.Count == 0) return true;
            bool sensor = ReadDirection(out var q);
            if (sensor && blaster)
                blaster.ApplyLookDelta(new Vector2(-tracker.AngularVelocity.x, tracker.AngularVelocity.y));

            if (state.phase == RoomPhase.Aligning)
            {
                if (phase != Phase.Waiting || countdown >= 0)
                {
                    countdown = -1;
                    locked = false;
                    phase = Phase.Waiting;
                    alignmentStatus = null;
                    foreach (var t in duelTargets)
                    {
                        t.Locked = false;
                        if (t.Marker) t.Marker.gameObject.SetActive(false);
                        if (t.BodyRig) t.BodyRig.gameObject.SetActive(false);
                    }
                    hud?.HideAllIndicators();
                    standings.transform.parent.gameObject.SetActive(false);
                    blaster.gameObject.SetActive(false);
                }
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { ExitToMenu(); return true; }
                if (locked && (!sensor || !source.Playable)) ReleaseShield();
                if (locked && !me.aligned && Time.unscaledTime > nextLock)
                {
                    lan.Align(true);
                    nextLock = Time.unscaledTime + .5f;
                }
                var pending = duelTargets.FirstOrDefault(t => !t.Locked);
                int doneCount = duelTargets.Count(t => t.Locked);
                bool waiting = Time.unscaledTime - started < 6;
                string waitingRival = state.seats.FirstOrDefault(s => s.id != lan.LocalId && !s.aligned)?.alias ?? "PLAYERS";
                string status = !source.Playable ? (waiting ? "OPENING CAMERA" : "CAMERA REQUIRED") :
                    !sensor ? (waiting ? "CHECKING MOTION" : "MOTION UNAVAILABLE") :
                    pending == null ? "WAITING FOR " + waitingRival :
                    duelTargets.Count == 1 ? "LOCK " + pending.Alias :
                    $"LOCK {pending.Alias} ({doneCount + 1}/{duelTargets.Count})";

                if (alignmentStatus == status) return true;
                alignmentStatus = status;
                if (!source.Playable)
                    hud.Dialog(status, "Allow camera access to play. No frames leave the phone.", waiting ? null : "RETRY", source.UseCamera, null, null, true);
                else if (!sensor)
                    hud.Dialog(status, "Hold the phone upright in landscape. Rotation sensing is required.", null, null, null, null, true);
                else if (pending == null)
                    hud.Dialog(status, "Waiting for other player(s) to lock.", "RESET", ReleaseShield, null, null, true);
                else
                {
                    string locNote = "Aim center crosshair at " + pending.Alias + "'s chest & tap LOCK BODY.";
                    hud.Dialog(status, locNote, "SET TARGET", LockShield,
                        doneCount > 0 ? "RESET" : null, doneCount > 0 ? ReleaseShield : null, true);
                }
                return true;
            }

            if (!locked || !sensor || !source.Playable)
            {
                ReleaseShield();
                return true;
            }
            if (state.phase == RoomPhase.Countdown)
            {
                SyncDuelLoot(state, q);
                int tick = Mathf.Clamp(Mathf.CeilToInt((float)(state.endTime - lan.Now)), 1, 3);
                if (tick != countdown)
                {
                    countdown = tick;
                    hud.Dialog("DUEL IN " + tick, "Hit zones: HEAD 40 • BODY 25 • STOMACH 20 • ARM/HAND 10 • LEG 12", null, null, null, null, true);
                }
                return true;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ReleaseShield();
                return true;
            }

            SyncDuelLoot(state, q);
            if (arenaMotion != null && state.phase == RoomPhase.Running)
            {
                var stepDelta = arenaMotion.SampleStepDelta(q * Vector3.forward);
                localArenaPos += stepDelta;
                if (arenaMotion.TryGetOutdoorGpsOffset(out var gpsOffset))
                    localArenaPos = new Vector3(gpsOffset.x, localArenaPos.y, gpsOffset.y);
                if (Time.unscaledTime >= nextMoveSend)
                {
                    nextMoveSend = Time.unscaledTime + .12f;
                    lan.Move(localArenaPos);
                }
            }

            var viewport = View.pixelRect;
            var bounds = duelContainer.rect;
            float h = bounds.height;
            bool anyVisible = false;
            bool anyLockedOn = false;
            float closestLockDist = 7f;
            bool stateDirty = lastHealth != me.health || rendered == null;
            hud.HideAllIndicators();
            hud.SetWave(0, false);

            for (int i = 0; i < duelTargets.Count; i++)
            {
                var t = duelTargets[i];
                var rival = state.seats.FirstOrDefault(s => s.id == t.SeatId);
                bool alive = rival != null && rival.health > 0;
                PositionBodyRig(t, q, me, rival, alive, out var worldCenter, out float distMeters);
                if (!alive)
                {
                    if (t.Marker) t.Marker.gameObject.SetActive(false);
                    continue;
                }

                // Overhead nameplate anchored above rival's head box (+0.76m)
                Vector3 headAnchor = worldCenter + Vector3.up * .76f;
                Vector3 headScreen = View.WorldToScreenPoint(headAnchor);
                Vector3 chestScreen = View.WorldToScreenPoint(worldCenter);
                bool visible = chestScreen.z > 0f && viewport.Contains(chestScreen);
                anyVisible |= visible;

                hud.ShowTargetIndicator(i, chestScreen, Screen.height * .08f, viewport, false);

                if (t.Marker)
                {
                    t.Marker.gameObject.SetActive(visible);
                    if (visible)
                    {
                        float nx = (headScreen.x - viewport.x) / viewport.width - .5f;
                        float ny = (headScreen.y - viewport.y) / viewport.height - .5f;
                        t.Marker.anchoredPosition = new Vector2(nx * bounds.width, Mathf.Clamp(ny * h, -h * .42f, h * .42f));
                        t.Marker.localScale = Vector3.one * Mathf.Clamp(3.0f / distMeters, .72f, 1.25f);
                    }
                }

                if (rival != null)
                {
                    if (t.Label) t.Label.text = $"{rival.alias}  {rival.health} HP  •  {Mathf.RoundToInt(distMeters)} M";
                    if (t.LastHealth != rival.health || rendered == null)
                    {
                        stateDirty = true;
                        int delta = t.LastHealth - rival.health;
                        if (delta > 0 && state.lastTag == me.alias)
                        {
                            string zoneTxt = !string.IsNullOrEmpty(state.lastZone)
                                ? state.lastZone.Replace("|", "  -")
                                : $"HIT  -{delta}";
                            hud.FlashHit(rival.health == 0 || delta >= 25);
                            hud.Hint(rival.health == 0 ? $"{rival.alias} ELIMINATED!  {zoneTxt}" : $"{rival.alias}   {zoneTxt}",
                                delta >= 40 ? Orange : Cyan, .95f);
                        }
                        t.LastHealth = rival.health;
                        if (t.HpFill)
                        {
                            t.HpFill.rectTransform.sizeDelta = new Vector2(236f * rival.health / 100f, 6f);
                            t.HpFill.color = rival.health <= 30 ? Red : Cyan;
                        }
                    }
                }
            }

            // Ensure Physics transforms reflect updated invisible BoxColliders immediately for raycast accuracy!
            Physics.SyncTransforms();

            // Check if center reticle is currently inside any invisible body-part BoxCollider
            if (InvisibleBodyRig.RaycastScreen(View, viewport.center, out var aimMarker, out _, out float hitDist))
            {
                anyLockedOn = true;
                closestLockDist = hitDist;
            }

            // Render floating shared ammo/health pickups
            if (state.loot != null)
            {
                for (int i = 0; i < duelLoot.Count && i < state.loot.Length; i++)
                {
                    var item = state.loot[i];
                    var dl = duelLoot[i];
                    Vector3 camLocal = Quaternion.Inverse(q) * (dl.Anchor * dl.BaseDist);
                    Vector3 worldPos = View.transform.TransformPoint(camLocal);
                    Vector3 sp = View.WorldToScreenPoint(worldPos);
                    bool vis = item.active && sp.z > 0f && viewport.Contains(sp);
                    if (dl.Badge)
                    {
                        dl.Badge.gameObject.SetActive(vis);
                        if (vis)
                        {
                            float nx = (sp.x - viewport.x) / viewport.width - .5f;
                            float ny = (sp.y - viewport.y) / viewport.height - .5f;
                            dl.Badge.anchoredPosition = new Vector2(nx * bounds.width, ny * h);
                            if (dl.DistLabel) dl.DistLabel.text = $"{Mathf.RoundToInt(dl.BaseDist)} M";
                        }
                    }
                    if (dl.View3D)
                    {
                        dl.View3D.gameObject.SetActive(vis);
                        if (vis) dl.View3D.transform.SetPositionAndRotation(worldPos, Quaternion.identity);
                    }
                }
            }

            if (!string.IsNullOrEmpty(state.lastPickup) && state.lastPickup != lastShownPickup)
            {
                lastShownPickup = state.lastPickup;
                var parts = state.lastPickup.Split('|');
                if (parts.Length == 2 && parts[0] == me.alias)
                    hud.Hint(parts[1] == "0" ? "+1 MAGAZINE  (+30)" : "+25 HEALTH", Cyan, 1.1f);
            }

            hud.SetRecenterVisible(!me.Out);
            if (blaster)
            {
                blaster.EmptyLocked = me.ammo == 0 && me.reloadEnd == 0;
                blaster.SetLaserDistance(anyLockedOn ? closestLockDist : 7f, anyLockedOn);
                hud.SetAimState(blaster.Aiming, shotSpread, anyLockedOn);
            }
            if (me.ammo <= 5 && me.reserve == 0 && !me.Out)
                hud.Hint("NEED AMMO — Tap floating crate!", Red, .4f);
            else if (!anyVisible && !me.Out)
                hud.Hint("Follow red arrow or tap RE-CENTER", Orange, .4f);

            if (stateDirty)
            {
                int taken = lastHealth - me.health;
                if (taken > 0)
                {
                    hud.FlashDamage();
                    string attacker = string.IsNullOrEmpty(state.lastTag) ? "RIVAL" : state.lastTag;
                    string zInfo = !string.IsNullOrEmpty(state.lastZone) && state.lastHit == me.alias
                        ? $" ({state.lastZone.Replace("|", " -")})" : $" (-{taken} HP)";
                    hud.Hint($"HIT BY {attacker}{zInfo}", Red, .9f);
                }
                lastHealth = me.health;
                standings.text = string.Join("   /   ", state.seats.OrderByDescending(s => s.health)
                    .ThenByDescending(s => s.score)
                    .Select(s => $"{(s.id == me.id ? "YOU" : s.alias)}  {s.health} HP"));
                rendered = state;
            }
            return false;
        }
    }
}

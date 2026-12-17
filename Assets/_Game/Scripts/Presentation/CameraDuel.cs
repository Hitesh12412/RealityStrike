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
            public ObservedBody Match;
            public int LastHealth = 100;
            public InvisibleBodyRig BodyRig;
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

        bool locked;
        readonly List<DuelTarget> duelTargets = new();
        readonly List<DuelLoot> duelLoot = new();
        string alignmentStatus, lastShownPickup;
        int lastHealth = 100;
        float started, nextLock;
        RectTransform duelContainer;
        ScreenUI duelUi;

        void PrepareDuel(ScreenUI ui)
        {
            started = Time.unscaledTime;
            duelUi = ui;
            hud.UsePairingLabel();
            duelContainer = Rect(safe.parent, "Duel targets", Middle, 0, 0, 0, 0);
            duelContainer.anchorMin = Vector2.zero;
            duelContainer.anchorMax = Vector2.one;
            duelContainer.sizeDelta = Vector2.zero;
        }

        void OnDestroy()
        {
            if (tracker) tracker.Stop();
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
            // Room membership is fixed between start and finish. Leaving aborts the match.
            if (duelTargets.Count == state.seats.Length - 1) return;
            var rivals = state.seats.Where(s => s.id != lan.LocalId);

            ClearDuelTargets();
            foreach (var rival in rivals)
            {
                var marker = Rect(duelContainer, "Tag_" + rival.alias, Middle, 0, 0, 206, 38);
                var tag = Panel(marker, "Nameplate", Middle, 0, 0, 206, 38, new Color32(8, 15, 23, 170), 4);
                var label = duelUi.Label(tag.transform, rival.alias, Middle, 0, 4, 188, 22, 17, Color.white);
                var track = Panel(tag.transform, "Track", Left, 10, -12, 186, 4, new Color32(64, 76, 90, 210));
                track.rectTransform.pivot = Left;
                var hpFill = Panel(tag.transform, "HP", Left, 10, -12, 186, 4, Cyan);
                hpFill.rectTransform.pivot = Left;
                marker.gameObject.SetActive(false);
                var bodyRig = InvisibleBodyRig.Create(rival.id, rival.alias, transform);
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
                    var badge = Panel(duelContainer, "Loot_" + item.id, Middle, 0, 0, 76, 76,
                        new Color32(12, 26, 38, 184), 0, 38);
                    Panel(badge.transform, "Rim", Middle, 0, 0, 76, 76, IceText, 0, 2);
                    string icon = item.kind == 0 ? "AMMO" : "+HP";
                    duelUi.Label(badge.transform, icon, Middle, 0, 8, 70, 24, 15, Color.white);
                    var distLabel = duelUi.Label(badge.transform, "2 M", Middle, 0, -16, 70, 22, 14, IceText);
                    Clickable(badge, () => lan.CollectLoot(lootId));
                    badge.gameObject.SetActive(false);

                    LootView view3D = null;
                    if (lootPrefab)
                    {
                        view3D = Instantiate(lootPrefab);
                        view3D.transform.localScale *= .48f;
                        view3D.gameObject.SetActive(false);
                    }
                    float yawOffset = idx == 0 ? -24f : 24f;
                    Vector3 anchorDir = (q * Quaternion.Euler(-5f, yawOffset, 0f)) * Vector3.forward;
                    duelLoot.Add(new DuelLoot
                    {
                        Id = item.id,
                        Kind = item.kind,
                        Anchor = anchorDir,
                        BaseDist = 2.0f,
                        View3D = view3D,
                        Badge = badge.rectTransform,
                        DistLabel = distLabel
                    });
                    idx++;
                }
            }
        }

        readonly ObservedBody[] observations = { new(), new(), new(), new() };
        int lastPose = -1;
        int duelEpoch = -1;
        bool pausedDuel;
        Rect poseViewport;
        bool HasFreshPose => source.Playable && source.Poses != null && source.Poses.Fresh;

        void RefreshBodies()
        {
            var feed = source.Poses;
            if (!HasFreshPose)
            {
                foreach (var target in duelTargets) target.BodyRig.Bind(null, 0);
                lastPose = -1;
                return;
            }
            if (feed.Revision == lastPose && poseViewport == View.pixelRect) return;
            lastPose = feed.Revision;
            poseViewport = View.pixelRect;
            for (int i = 0; i < observations.Length; ++i)
                observations[i].Read(feed, i, poseViewport);

            // In a duel only one person may be in view. No guessing between people.
            if (duelTargets.Count == 1)
            {
                var body = feed.Count == 1 && observations[0].Valid ? observations[0] : null;
                duelTargets[0].BodyRig.Bind(body, feed.CapturedAt);
                return;
            }
            AssociateArenaPlayers(feed.CapturedAt);
        }

        // Require a unique match in both directions. Camera result order is arbitrary,
        // especially after players cross or re-enter the frame.
        void AssociateArenaPlayers(float time)
        {
            foreach (var t in duelTargets)
            {
                var rig = t.BodyRig;
                ObservedBody choice = null;
                float best = float.PositiveInfinity, second = float.PositiveInfinity;
                foreach (var body in observations)
                {
                    float cost = rig.MatchCost(body, time);
                    if (cost < best) { second = best; best = cost; choice = body; }
                    else if (cost < second) second = cost;
                }
                if (choice != null && second - best < .075f) choice = null;
                if (choice != null)
                {
                    foreach (var other in duelTargets)
                        if (other != t && other.BodyRig.MatchCost(choice, time) <= best + .075f)
                        {
                            choice = null;
                            break;
                        }
                }
                t.Match = choice;
            }
            foreach (var t in duelTargets) t.BodyRig.Bind(t.Match, time);
        }

        ObservedBody BodyAt(Vector2 point, out BodyPart part)
        {
            part = BodyPart.None;
            RefreshBodies();
            if (!HasFreshPose || !poseViewport.Contains(point)) return null;
            ObservedBody found = null;
            foreach (var body in observations)
            {
                var zone = body.At(point);
                if (zone == BodyPart.None) continue;
                if (found != null) { part = BodyPart.None; return null; }
                found = body;
                part = zone;
            }
            return found;
        }

        bool TryDuelHit(Vector2 point, out ulong seatId, out BodyZoneBox zone, out float depth)
        {
            seatId = ulong.MaxValue;
            zone = default;
            depth = 7f;
            if (lan.State?.phase != RoomPhase.Running || !locked || !source.Playable) return false;
            var body = BodyAt(point, out var part);
            if (body == null) return false;
            foreach (var t in duelTargets)
            {
                if (t.BodyRig.Body != body) continue;
                foreach (var rival in lan.State.seats)
                {
                    if (rival.id != t.SeatId || !rival.aligned || rival.health <= 0) continue;
                    foreach (var canonical in BodyHitbox.Zones)
                    {
                        if (canonical.Part != part) continue;
                        seatId = rival.id;
                        zone = canonical;
                        // Perspective estimate for local visual effects only.
                        depth = Mathf.Clamp(.20f * poseViewport.height * Mathf.Abs(View.projectionMatrix.m11) / body.Span, .65f, 14f);
                        return true;
                    }
                }
            }
            return false;
        }

        ObservedBody PairCandidate(out bool conflict)
        {
            conflict = false;
            var body = BodyAt(View.pixelRect.center, out _);
            if (body == null || body.Shirt == Vector3.zero) return null;
            foreach (var t in duelTargets)
            {
                if (!t.BodyRig.Paired || float.IsInfinity(t.BodyRig.MatchCost(body, source.Poses.CapturedAt))) continue;
                conflict = true;
                return null;
            }
            return body;
        }

        void PairNext()
        {
            if (lan.State?.phase != RoomPhase.Aligning || pausedDuel) return;
            var body = PairCandidate(out _);
            if (body == null) return;
            var next = duelTargets.FirstOrDefault(t => !t.BodyRig.Paired);
            next?.BodyRig.Pair(body, source.Poses.CapturedAt);
            lastPose = -1;
            alignmentStatus = null;
        }

        void ClearPairing()
        {
            locked = false;
            lastPose = -1;
            phase = Phase.Waiting;
            countdown = -1;
            foreach (var t in duelTargets)
            {
                t.BodyRig.ResetPair();
                t.Marker.gameObject.SetActive(false);
            }
            ClearDuelLoot();
            hud.HideAllIndicators();
            standings.transform.parent.gameObject.SetActive(false);
            blaster.gameObject.SetActive(false);
            alignmentStatus = null;
        }

        void ReleaseShield()
        {
            pausedDuel = true;
            ClearPairing();
            lan.Align(false);
        }

        void ResumeDuel()
        {
            pausedDuel = false;
            alignmentStatus = null;
        }

        public void RecenterDuelTargets()
        {
            if (!Playing || lan?.State?.duel != true) return;
            ClearPairing();
            lan.Align(false);
        }

#if UNITY_EDITOR
        public Vector3 GetRivalBodyPartScreen(int rivalIndex, BodyPart part)
        {
            RefreshBodies();
            if (rivalIndex < 0 || rivalIndex >= duelTargets.Count) return Vector3.zero;
            return duelTargets[rivalIndex].BodyRig.Body?.PartCenter(part) ?? Vector2.zero;
        }
#endif

        void AlignmentDialog(string title, string message, string button = null, UnityEngine.Events.UnityAction action = null,
            bool reset = false)
        {
            if (alignmentStatus == title) return;
            alignmentStatus = title;
            hud.Dialog(title, message, button, action, reset ? "RESET" : null,
                reset ? () => { ClearPairing(); lan.Align(false); } : null, true);
        }

        void AlignPlayers(Seat me)
        {
            if (pausedDuel)
            {
                AlignmentDialog("DUEL PAUSED", "Resume when everyone is ready.", "RESUME", ResumeDuel);
                return;
            }
            bool firstPair = duelTargets.Count == 1;
            if (!locked && firstPair && duelTargets[0].BodyRig.Body == null)
            {
                if (HasFreshPose && source.Poses.Count > 1)
                    AlignmentDialog("MULTIPLE PEOPLE", "Keep only your opponent in view.");
                else
                    AlignmentDialog("FIND " + duelTargets[0].Alias, "Show their shoulders and torso to start tracking.");
                return;
            }
            if (!firstPair)
            {
                var pending = duelTargets.FirstOrDefault(t => !t.BodyRig.Paired);
                if (pending != null)
                {
                    bool reset = duelTargets.Any(t => t.BodyRig.Paired);
                    if (PairCandidate(out bool conflict) != null)
                        AlignmentDialog("PAIR " + pending.Alias, "Check the person under the reticle.", "CONFIRM", PairNext, reset);
                    else if (conflict)
                        AlignmentDialog("SIMILAR SHIRT", "Use distinct shirt colours. Centre " + pending.Alias + " to continue.", null, null, reset);
                    else
                        AlignmentDialog("FIND " + pending.Alias, "Centre their torso with shoulders and hips visible.", null, null, reset);
                    return;
                }
            }
            if (!locked || (!me.aligned && Time.unscaledTime >= nextLock))
            {
                locked = true;
                lan.Align(true);
                nextLock = Time.unscaledTime + .5f;
            }
            AlignmentDialog("READY", "Waiting for the other players.", null, null, !firstPair);
        }

        bool UpdateDuel(RoomState state)
        {
            SizePreview();
            SyncDuelRoster(state);
            var me = LocalSeat;
            if (me == null || duelTargets.Count == 0) return true;
            if (duelEpoch != state.epoch)
            {
                ClearPairing();
                duelEpoch = state.epoch;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (state.phase == RoomPhase.Aligning) ExitToMenu();
                else ReleaseShield();
                return true;
            }
            if (!source.Playable || source.Poses?.Available != true)
            {
                if (locked) { ClearPairing(); lan.Align(false); }
                bool waiting = !source.Playable && Time.unscaledTime - started < 6f && source.Mode == CameraMode.Starting;
                if (waiting) AlignmentDialog("OPENING CAMERA", "Camera images stay on this phone.");
                else if (!source.Playable) AlignmentDialog("CAMERA REQUIRED", "Check camera access, then retry.", "RETRY", source.Retry);
                else AlignmentDialog("TRACKING UNAVAILABLE", "Body tracking could not start on this device.", "RETRY", source.Retry);
                return true;
            }
            RefreshBodies();
            if (state.phase == RoomPhase.Aligning)
            {
                AlignPlayers(me);
                return true;
            }
            if (!locked || pausedDuel) return true;

            if (!tracker.TryReadLook(out var q)) q = Quaternion.identity;
            if (blaster) blaster.ApplyLookDelta(new Vector2(-tracker.AngularVelocity.x, tracker.AngularVelocity.y));
            SyncDuelLoot(state, q);
            if (state.phase == RoomPhase.Countdown)
            {
                int tick = Mathf.Clamp(Mathf.CeilToInt((float)(state.endTime - lan.Now)), 1, 3);
                if (tick != countdown)
                {
                    countdown = tick;
                    hud.Dialog("DUEL IN " + tick, "Only visible players can be tagged.", null, null, null, null, true);
                }
                return true;
            }

            var viewport = View.pixelRect;
            var bounds = duelContainer.rect;
            float h = bounds.height;
            bool anyVisible = false;
            bool stateDirty = lastHealth != me.health || rendered == null;
            hud.HideAllIndicators();
            hud.SetWave(0, false);
            foreach (var t in duelTargets)
            {
                var rival = state.seats.FirstOrDefault(s => s.id == t.SeatId);
                var body = t.BodyRig.Body;
                bool visible = body != null && rival != null && rival.health > 0 && rival.aligned;
                t.Marker.gameObject.SetActive(visible);
                if (rival == null) continue;
                if (t.LastHealth != rival.health || rendered == null)
                {
                    stateDirty = true;
                    if (t.LastHealth > rival.health && state.lastTag == me.alias && state.lastHit == rival.alias)
                    {
                        hud.FlashHit(t.LastHealth - rival.health >= 25);
                        if (rival.health == 0) hud.Hint(rival.alias + " ELIMINATED", Cyan, .95f);
                        else hud.Hint($"{rival.alias}   {state.lastZone?.Replace("|", "  -")}", IceText, .6f);
                    }
                    t.LastHealth = rival.health;
                    t.Label.text = $"{rival.alias}   {rival.health} HP";
                    t.HpFill.rectTransform.sizeDelta = new Vector2(186f * rival.health / 100f, 4f);
                    t.HpFill.color = rival.health <= 30 ? Red : Cyan;
                }
                if (!visible) continue;
                anyVisible = true;
                float nx = (body.Tag.x - viewport.x) / viewport.width - .5f;
                float ny = (body.Tag.y - viewport.y) / viewport.height - .5f;
                t.Marker.anchoredPosition = new Vector2(Mathf.Clamp(nx * bounds.width, bounds.xMin + 105, bounds.xMax - 105),
                    Mathf.Clamp(ny * h, -h * .42f, h * .42f));
                t.Marker.localScale = Vector3.one * Mathf.Clamp(body.Span / viewport.height * 5f, .78f, 1f);
            }
            bool anyLockedOn = TryDuelHit(viewport.center, out _, out _, out float closestLockDist);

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
                    float distMeters = View ? Vector3.Distance(View.transform.position, worldPos) : dl.BaseDist;
                    bool vis = item.active && sp.z > 0f && viewport.Contains(sp);
                    if (dl.Badge)
                    {
                        dl.Badge.gameObject.SetActive(vis);
                        if (vis)
                        {
                            float nx = (sp.x - viewport.x) / viewport.width - .5f;
                            float ny = (sp.y - viewport.y) / viewport.height - .5f;
                            dl.Badge.anchoredPosition = new Vector2(nx * bounds.width, ny * h);
                            if (dl.DistLabel) dl.DistLabel.text = $"{Mathf.RoundToInt(distMeters)} M";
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

            hud.SetRecenterVisible(!me.Out && duelTargets.Count > 1);
            if (blaster)
            {
                blaster.EmptyLocked = me.ammo == 0 && me.reloadEnd == 0;
                blaster.SetLaserDistance(anyLockedOn ? closestLockDist : 7f, anyLockedOn);
                hud.SetAimState(blaster.Aiming, shotSpread, anyLockedOn);
            }
            if (me.ammo <= 5 && me.reserve == 0 && !me.Out)
                hud.Hint("NEED AMMO — Tap floating crate!", Red, .4f);
            else if (!anyVisible && !me.Out)
                hud.Hint(duelTargets.Count > 1 ? "Show a paired player’s torso" :
                    HasFreshPose && source.Poses.Count > 1 ? "Keep only your opponent in view" : "Looking for your opponent", IceText, .35f);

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

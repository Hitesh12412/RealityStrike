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
            public Vector3 Anchor;
            public float BaseDist = 3f;
            public Vector3 LockedRivalPos;
            public bool Locked;
            public int LastHealth = 100;
            public ShieldView Shield3D;
            public RectTransform Marker;
            public PanelShape Rim;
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

        AttitudeSensor orientation;
        UnityEngine.InputSystem.Gyroscope gyroFallback;
        ArenaMotionService arenaMotion;
        bool enabledHere, enabledGyro, locked;
        readonly List<DuelTarget> duelTargets = new();
        readonly List<DuelLoot> duelLoot = new();
        Quaternion simulatedRotation = Quaternion.identity;
        Quaternion lastSensorRotation;
        bool hasLastSensor;
        string alignmentStatus, lastShownPickup;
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

            arenaMotion = gameObject.AddComponent<ArenaMotionService>();
            arenaMotion.BeginTracking();

            orientation = InputSystem.devices.OfType<AttitudeSensor>()
                .OrderByDescending(s => s.layout.Contains("GameRotation")).FirstOrDefault();
            if (orientation != null)
            {
                enabledHere = !orientation.enabled;
                InputSystem.EnableDevice(orientation);
                orientation.samplingFrequency = 60;
            }
            else
            {
                gyroFallback = UnityEngine.InputSystem.Gyroscope.current;
                if (gyroFallback != null)
                {
                    enabledGyro = !gyroFallback.enabled;
                    InputSystem.EnableDevice(gyroFallback);
                    gyroFallback.samplingFrequency = 60;
                }
            }
            Debug.Log("Duel input: " + (orientation?.layout ?? (gyroFallback != null ? "GyroFallback" : "unavailable")));
        }

        void OnDestroy()
        {
            if (enabledHere && orientation != null && orientation.added) InputSystem.DisableDevice(orientation);
            if (enabledGyro && gyroFallback != null && gyroFallback.added) InputSystem.DisableDevice(gyroFallback);
            if (arenaMotion) arenaMotion.StopTracking();
            ClearDuelTargets();
            ClearDuelLoot();
        }

        void ClearDuelTargets()
        {
            foreach (var t in duelTargets)
            {
                if (t.Shield3D) Destroy(t.Shield3D.gameObject);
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
                var marker = Rect(duelContainer, "Shield_" + rival.alias, Middle, 0, 0, 224, 224);
                Panel(marker, "Contrast", Middle, 0, 0, 220, 220, Ink, 0, 10).RingWidth = 8;
                var rim = Panel(marker, "Ring", Middle, 0, 0, 212, 212, Orange, 0, 106);
                rim.RingWidth = 4;
                for (int i = 0; i < 4; i++)
                {
                    var tick = Panel(marker, "Mark", Middle, 0, 0, 6, 20, Color.white);
                    tick.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 90);
                    tick.rectTransform.anchoredPosition = tick.rectTransform.localRotation * Vector3.up * 105;
                }
                var tag = Panel(marker, "Nameplate", Middle, 0, 144, 286, 52, Plate, 8);
                var label = duelUi.Label(tag.transform, rival.alias + "  100", Middle, 0, 7, 266, 32, 20, Color.white);
                var track = Panel(tag.transform, "Track", Left, 13, -15, 260, 6, new Color32(45, 65, 82, 255));
                track.rectTransform.pivot = Left;
                var hpFill = Panel(tag.transform, "HP", Left, 13, -15, 260, 6, Cyan);
                hpFill.rectTransform.pivot = Left;
                marker.gameObject.SetActive(false);

                ShieldView shield3D = null;
                if (shieldPrefab)
                {
                    shield3D = Instantiate(shieldPrefab);
                    shield3D.transform.localScale = Vector3.one * 1.38f;
                    shield3D.gameObject.SetActive(false);
                }

                duelTargets.Add(new DuelTarget
                {
                    SeatId = rival.id,
                    Alias = rival.alias,
                    LastHealth = rival.health,
                    Marker = marker,
                    Rim = rim,
                    HpFill = hpFill,
                    Label = label,
                    Shield3D = shield3D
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
                        Anchor = (q * Quaternion.Euler(6f, yawOffset, 0f)) * Vector3.back,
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
            q = Quaternion.identity;
#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb != null)
            {
                float yaw = (kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0);
                float pitch = (kb.downArrowKey.isPressed ? 1 : 0) - (kb.upArrowKey.isPressed ? 1 : 0);
                if (yaw != 0 || pitch != 0)
                    simulatedRotation = Quaternion.Euler(pitch * 65f * Time.unscaledDeltaTime, yaw * 85f * Time.unscaledDeltaTime, 0) * simulatedRotation;
            }
            q = simulatedRotation;
            return true;
#else
            if (orientation != null && orientation.added && orientation.enabled &&
                orientation.lastUpdateTime >= Time.realtimeSinceStartup - 1.2)
            {
                var value = orientation.attitude.ReadValue();
                if (Quaternion.Dot(value, value) > .8f)
                {
                    q = value.normalized;
                    return true;
                }
            }
            if (gyroFallback != null && gyroFallback.added && gyroFallback.enabled)
            {
                var w = gyroFallback.angularVelocity.ReadValue() * Mathf.Rad2Deg * Time.unscaledDeltaTime;
                simulatedRotation = simulatedRotation * Quaternion.Euler(-w.x, -w.y, w.z);
                q = simulatedRotation;
                return true;
            }
            return false;
#endif
        }

        void UpdateMotionSway(Quaternion q)
        {
            if (!blaster) return;
            if (!hasLastSensor)
            {
                lastSensorRotation = q;
                hasLastSensor = true;
                return;
            }
            Quaternion delta = Quaternion.Inverse(lastSensorRotation) * q;
            lastSensorRotation = q;
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            float dt = Mathf.Max(Time.unscaledDeltaTime, .005f);
            Vector3 angularVel = axis * (angle / dt);
            blaster.ApplyLookDelta(new Vector2(-angularVel.y, angularVel.x));
        }

        // Store one direction in the phone's rotation frame. No world or camera data is sent.
        Vector2 ShieldOffset(Quaternion q, Vector3 targetDir, out Vector3 local)
        {
            local = Quaternion.Inverse(q) * targetDir.normalized;
            if (local.z >= -.05f) return new Vector2(local.x >= 0 ? 2 : -2, 0);
            return new Vector2(local.x, local.y) / (-2 * local.z * Mathf.Tan(View.fieldOfView * Mathf.Deg2Rad * .5f));
        }

        Vector3 RivalDirection(DuelTarget t, Seat me, Seat rival, out float distMeters)
        {
            if (me == null || rival == null) { distMeters = t.BaseDist; return t.Anchor; }
            Vector3 delta = new Vector3(rival.px - t.LockedRivalPos.x, rival.py - t.LockedRivalPos.y, rival.pz - t.LockedRivalPos.z)
                - (localArenaPos - myStartArenaPos);
            Vector3 fwd = new Vector3(t.Anchor.x, 0f, t.Anchor.z);
            if (fwd.sqrMagnitude < .001f) fwd = Vector3.back;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 rotatedDelta = right * delta.x + Vector3.up * delta.y + fwd * delta.z;
            Vector3 vec = t.Anchor * t.BaseDist + rotatedDelta;
            distMeters = Mathf.Clamp(vec.magnitude, 1.0f, 35f);
            return vec / Mathf.Max(.1f, vec.magnitude);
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
                next.Anchor = q * Vector3.back;
                next.BaseDist = 3.0f;
                next.LockedRivalPos = rSeat != null ? new Vector3(rSeat.px, rSeat.py, rSeat.pz) : Vector3.zero;
                next.Locked = true;
            }
            if (duelTargets.Count > 0 && duelTargets.All(t => t.Locked))
            {
                locked = true;
                lan.Align(true);
                nextLock = Time.unscaledTime + .5f;
                Debug.Log("Duel shield(s) placed");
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
                if (t.Shield3D) t.Shield3D.gameObject.SetActive(false);
            }
            foreach (var l in duelLoot)
            {
                if (l.Badge) l.Badge.gameObject.SetActive(false);
                if (l.View3D) l.View3D.gameObject.SetActive(false);
            }
            standings.transform.parent.gameObject.SetActive(false);
            blaster.gameObject.SetActive(false);
            alignmentStatus = null;
            lan.Align(false);
        }

        public void RecenterDuelShields()
        {
            if (!Playing || lan?.State?.duel != true || !ReadDirection(out var q)) return;
            var me = LocalSeat;
            myStartArenaPos = localArenaPos;
            arenaMotion?.ResetOrigin();
            int idx = 0;
            int n = duelTargets.Count;
            foreach (var t in duelTargets)
            {
                float spreadAngle = n > 1 ? (idx - (n - 1) * .5f) * 26f : 0f;
                t.Anchor = (q * Quaternion.Euler(0f, spreadAngle, 0f)) * Vector3.back;
                t.BaseDist = 3.0f;
                var rSeat = lan.State.seats.FirstOrDefault(s => s.id == t.SeatId);
                t.LockedRivalPos = rSeat != null ? new Vector3(rSeat.px, rSeat.py, rSeat.pz) : Vector3.zero;
                idx++;
            }
            for (int i = 0; i < duelLoot.Count; i++)
            {
                duelLoot[i].Anchor = (q * Quaternion.Euler(6f, i == 0 ? -24f : 24f, 0f)) * Vector3.back;
                duelLoot[i].BaseDist = 2.0f;
            }
            nextFire = Time.unscaledTime + .55f;
            hud.Hint("Arena targets re-centered", Cyan, .7f);
        }

        bool FindAimedTarget(Quaternion q, Vector2 aimOffset, out DuelTarget best, out Vector2 bestOffset)
        {
            best = null;
            bestOffset = new Vector2(2f, 2f);
            float bestDist = float.MaxValue;
            var me = LocalSeat;
            foreach (var t in duelTargets)
            {
                var seat = lan.State?.seats.FirstOrDefault(s => s.id == t.SeatId);
                if (seat == null || seat.health <= 0) continue;
                var dir = RivalDirection(t, me, seat, out _);
                var off = ShieldOffset(q, dir, out var local);
                if (local.z >= -.05f) continue;
                var rel = off - aimOffset;
                float d = rel.magnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = t;
                    bestOffset = rel;
                }
            }
            return best != null;
        }

        bool UpdateDuel(RoomState state)
        {
            SizePreview();
            SyncDuelRoster(state);
            var me = LocalSeat;
            if (me == null || duelTargets.Count == 0) return true;
            bool sensor = ReadDirection(out var q);
            if (sensor) UpdateMotionSway(q);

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
                        if (t.Shield3D) t.Shield3D.gameObject.SetActive(false);
                    }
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
                Debug.Log("Duel setup: " + (source.Playable ? (sensor ? "aligned input available" : "waiting for motion") : "waiting for camera"));
                if (!source.Playable)
                    hud.Dialog(status, "Allow camera access to play. No frames leave the phone.", waiting ? null : "RETRY", source.UseCamera, null, null, true);
                else if (!sensor)
                    hud.Dialog(status, "Hold the phone upright in landscape. Rotation sensing is required.", null, null, null, null, true);
                else if (pending == null)
                    hud.Dialog(status, "Waiting for other player(s) to lock.", "RESET", ReleaseShield, null, null, true);
                else
                {
                    string locNote = ArenaMotionService.HasLocationPermission ? "Point at " + pending.Alias + " & tap SET TARGET." :
                        "Point at " + pending.Alias + " (indoor mode).";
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
                    hud.Dialog("DUEL IN " + tick, "Aim through sight or tap targets to score. Collect floating crates for ammo/HP!", null, null, null, null, true);
                }
                return true;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ReleaseShield();
                return true;
            }

            SyncDuelLoot(state, q);
            // Update local arena displacement from StepCounter or outdoor GPS (when accurate)
            if (arenaMotion != null && state.phase == RoomPhase.Running)
            {
                var stepDelta = arenaMotion.SampleStepDelta(q * Vector3.back);
                localArenaPos += stepDelta;
                if (arenaMotion.TryGetOutdoorGpsOffset(out var gpsOffset))
                    localArenaPos = new Vector3(gpsOffset.x, localArenaPos.y, gpsOffset.y);
                if (Time.unscaledTime >= nextMoveSend)
                {
                    nextMoveSend = Time.unscaledTime + .12f;
                    lan.Move(localArenaPos);
                }
            }

            var bounds = ((RectTransform)duelContainer).rect;
            float h = bounds.height;
            bool anyVisible = false;
            bool anyLockedOn = false;
            float closestLockDist = 7f;
            bool stateDirty = lastHealth != me.health || rendered == null;

            foreach (var t in duelTargets)
            {
                var rival = state.seats.FirstOrDefault(s => s.id == t.SeatId);
                bool alive = rival != null && rival.health > 0;
                var dir = RivalDirection(t, me, rival, out float distMeters);
                var offset = ShieldOffset(q, dir, out var local);
                bool inFront = local.z < -.05f;
                bool visible = alive && inFront && Mathf.Abs(offset.x) < bounds.width / (2 * h) && Mathf.Abs(offset.y) < .5f;
                anyVisible |= visible;

                if (t.Marker)
                {
                    float distScale = Mathf.Clamp(3.0f / distMeters, .65f, 1.45f);
                    t.Marker.localScale = Vector3.one * (h / 720f * distScale);
                    t.Marker.anchoredPosition = offset * h;
                    t.Marker.gameObject.SetActive(visible);
                }

                bool onTarget = visible && offset.magnitude <= RoomRules.ShieldRadius * .001f;
                anyLockedOn |= onTarget;
                if (onTarget) closestLockDist = Mathf.Min(closestLockDist, distMeters);
                if (t.Rim) t.Rim.color = onTarget ? Cyan : Orange;

                if (t.Shield3D)
                {
                    t.Shield3D.gameObject.SetActive(visible);
                    if (visible)
                    {
                        var dirInCam = new Vector3(local.x, local.y, -local.z).normalized;
                        float visualDepth = Mathf.Clamp(distMeters, 1.6f, 8f);
                        t.Shield3D.transform.SetPositionAndRotation(
                            View.transform.TransformPoint(dirInCam * visualDepth),
                            View.transform.rotation);
                        t.Shield3D.SetLocked(onTarget);
                    }
                }

                if (rival != null)
                {
                    if (t.Label) t.Label.text = $"{rival.alias}  {rival.health} HP  •  {Mathf.RoundToInt(distMeters)} M";
                    if (t.LastHealth != rival.health || rendered == null)
                    {
                        stateDirty = true;
                        int delta = t.LastHealth - rival.health;
                        if (delta > 0)
                        {
                            t.Shield3D?.PulseHit();
                            if (state.lastTag == me.alias)
                            {
                                hud.FlashHit(rival.health == 0 || delta >= 25);
                                string tagMsg = rival.health == 0 ? $"{rival.alias} ELIMINATED!  +{delta}" :
                                    delta >= 25 ? $"CRIT {rival.alias}  +{delta}" : $"HIT {rival.alias}  +{delta}";
                                hud.Hint(tagMsg, Cyan, .75f);
                            }
                        }
                        t.LastHealth = rival.health;
                        if (t.HpFill)
                        {
                            t.HpFill.rectTransform.sizeDelta = new Vector2(260f * rival.health / 100f, 6f);
                            t.HpFill.color = rival.health <= 30 ? Red : Cyan;
                        }
                    }
                }
            }

            // Render floating shared ammo/health pickups (1M, 2M crates)
            if (state.loot != null)
            {
                for (int i = 0; i < duelLoot.Count && i < state.loot.Length; i++)
                {
                    var item = state.loot[i];
                    var dl = duelLoot[i];
                    var off = ShieldOffset(q, dl.Anchor, out var loc);
                    bool vis = item.active && loc.z < -.05f && Mathf.Abs(off.x) < bounds.width / (2 * h) && Mathf.Abs(off.y) < .48f;
                    if (dl.Badge)
                    {
                        dl.Badge.gameObject.SetActive(vis);
                        if (vis)
                        {
                            dl.Badge.localScale = Vector3.one * (h / 720f);
                            dl.Badge.anchoredPosition = off * h;
                            if (dl.DistLabel) dl.DistLabel.text = $"{Mathf.RoundToInt(dl.BaseDist)} M";
                        }
                    }
                    if (dl.View3D)
                    {
                        dl.View3D.gameObject.SetActive(vis);
                        if (vis)
                        {
                            var dirCam = new Vector3(loc.x, loc.y, -loc.z).normalized;
                            dl.View3D.transform.SetPositionAndRotation(
                                View.transform.TransformPoint(dirCam * 2.2f),
                                Quaternion.identity);
                        }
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
                blaster.SetLaserDistance(anyLockedOn ? closestLockDist : 7f, anyLockedOn);
                hud.SetAimState(blaster.Aiming, shotSpread, anyLockedOn);
            }
            if (me.ammo <= 5 && me.reserve == 0 && !me.Out)
                hud.Hint("NEED AMMO — Tap floating crate!", Red, .4f);
            else if (!anyVisible && !me.Out)
                hud.Hint("Turn back or tap RE-CENTER", Orange, .4f);

            if (stateDirty)
            {
                int taken = lastHealth - me.health;
                if (taken > 0)
                {
                    hud.FlashDamage();
                    string attacker = string.IsNullOrEmpty(state.lastTag) ? "RIVAL" : state.lastTag;
                    hud.Hint($"HIT BY {attacker}   -{taken} HP", Red, .75f);
                }
                lastHealth = me.health;
                standings.text = string.Join("   /   ", state.seats.OrderByDescending(s => s.health)
                    .ThenByDescending(s => s.score)
                    .Select(s => $"{(s.id == me.id ? "YOU" : s.alias)}  {s.health} HP"));
                rendered = state;
                Debug.Log($"Duel HP {me.health} score {me.score}");
            }
            return false;
        }
    }
}

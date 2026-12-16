using System;
using System.Collections.Generic;
using System.Linq;

namespace RealityStrike.Domain
{
    public enum RoomPhase { Lobby, Aligning, Countdown, Running, Finished, Aborted }

    [Serializable]
    public class Seat
    {
        public ulong id;
        public string alias;
        public bool ready;
        public bool aligned;
        public int health=100, ammo=30, reserve=90, score;
        public double reloadEnd;
        public float px, py, pz;
        [NonSerialized] internal double nextShot;
        [NonSerialized] internal int lastCommand;
        public bool Out => health<=0 || ammo+reserve<=0;
    }

    [Serializable]
    public class LootItem
    {
        public int id;
        public int kind; // 0 = Ammo +30, 1 = Health +25
        public float x, y, z;
        public bool active;
        [NonSerialized] internal double respawnAt;
    }

    [Serializable]
    public class RoomState
    {
        public string session;
        public int capacity, epoch;
        public bool duel;
        public RoomPhase phase;
        public double endTime;
        public int drone;
        public double spawn;
        public string lastTag;
        public string lastHit;
        public string lastZone;
        public string lastPickup;
        public const double Lifetime=5;
        public double X(double now) => .5+.236*Math.Sin(drone*2.4+(now-spawn)*1.1);
        public double Y(double now) => .5+.115*Math.Sin(drone*1.63+(now-spawn)*.81);
        public Seat[] seats = Array.Empty<Seat>();
        public LootItem[] loot = Array.Empty<LootItem>();
        public bool CanStart => phase == RoomPhase.Lobby && seats.Length >= 2 && seats.All(s => s.ready);
    }

    public sealed class RoomRules
    {
        public const string Protocol = "RS-6.0";
        public const int Duration=60;
        readonly string invite;
        double timeLeft=Duration;
        public readonly RoomState State;
        public RoomRules(string pin, int capacity, bool duel=false)
        {
            if (!ValidPin(pin) || capacity < 2 || capacity > 4) throw new ArgumentException();
            invite = pin;
            State = new RoomState { session = Guid.NewGuid().ToString("N"), capacity = capacity, duel=duel };
        }

        static bool Digit(char c) => c >= '0' && c <= '9';
        public static bool ValidPin(string s) => s?.Length == 6 && s.All(Digit);
        public static bool ValidAlias(string s) => !string.IsNullOrEmpty(s) && s.Length <= 14 &&
            s.All(c => Digit(c) || c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c == '_' || c == '-');

        public static bool LanAddress(string ip)
        {
            var octets = ip?.Split('.');
            if (octets == null || octets.Length != 4 || octets.Any(s => s.Length < 1 || s.Length > 3 ||
                s.Length > 1 && s[0]=='0' || !s.All(Digit) || !byte.TryParse(s,out _))) return false;
            int b = int.Parse(octets[1]);
            return octets[0]=="10" || octets[0]=="192" && b==168 || octets[0]=="172" && b>=16 && b<=31;
        }

        public string Admit(ulong id, string version, string alias, string pin)
        {
            if (version != Protocol) return "Different version. Install the same build.";
            if (State.phase != RoomPhase.Lobby) return "Room closed for the round.";
            if (pin != invite) return "Incorrect PIN.";
            if (!ValidAlias(alias)) return "Invalid player name.";
            if (State.seats.Length >= State.capacity) return "Room full.";
            if (State.seats.Any(s => s.id==id || string.Equals(s.alias,alias,StringComparison.OrdinalIgnoreCase)))
                return "Name already taken.";
            State.seats = State.seats.Append(new Seat {id=id,alias=alias}).ToArray();
            return null;
        }

        public bool Leave(ulong id)
        {
            if (!State.seats.Any(s => s.id==id)) return false;
            State.seats = State.seats.Where(s => s.id!=id).ToArray();
            if (State.phase == RoomPhase.Aligning || State.phase == RoomPhase.Countdown || State.phase == RoomPhase.Running)
                State.phase = RoomPhase.Aborted;
            return true;
        }

        public bool Ready(ulong sender, int epoch, bool value)
        {
            if (State.phase != RoomPhase.Lobby || epoch != State.epoch) return false;
            var seat = State.seats.FirstOrDefault(s => s.id==sender);
            if (seat==null || seat.ready==value) return false;
            seat.ready=value;
            return true;
        }

        public bool Start(double now)
        {
            if (!State.CanStart) return false;
            if (State.duel)
            {
                SeedArena();
                State.phase=RoomPhase.Aligning;
                return true;
            }
            State.phase=RoomPhase.Countdown;
            State.endTime=now+3;
            return true;
        }

        public bool Align(ulong sender,int epoch,bool aligned,double now)
        {
            if (!State.duel || State.epoch!=epoch || State.phase==RoomPhase.Lobby ||
                State.phase==RoomPhase.Finished || State.phase==RoomPhase.Aborted) return false;
            var seat=State.seats.FirstOrDefault(s=>s.id==sender && s.ready);
            if (seat==null || seat.aligned==aligned) return false;
            if (!aligned && State.phase!=RoomPhase.Aligning)
            {
                if (State.phase==RoomPhase.Running) timeLeft=Math.Max(0,State.endTime-now);
                State.epoch++;
                foreach(var s in State.seats) { s.aligned=false; s.reloadEnd=0; }
                State.phase=RoomPhase.Aligning;
                return true;
            }
            seat.aligned=aligned;
            if (State.seats.All(s=>s.aligned))
            {
                SeedArena();
                State.phase=RoomPhase.Countdown;
                State.endTime=now+3;
            }
            return true;
        }

        void SeedArena()
        {
            if (State.loot.Length > 0) return;
            for (int i = 0; i < State.seats.Length; i++)
            {
                var s = State.seats[i];
                s.px = i == 2 ? -2.8f : i == 3 ? 2.8f : 0f;
                s.py = 0f;
                s.pz = i == 0 ? 0f : i == 1 ? 3.2f : 1.6f;
            }
            State.loot = new[]
            {
                new LootItem { id = 1, kind = 0, x = -1.35f, y = -.15f, z = 1.6f, active = true },
                new LootItem { id = 2, kind = 1, x = 1.35f, y = -.15f, z = 1.6f, active = true }
            };
        }

        public bool Move(ulong sender, int epoch, float px, float py, float pz)
        {
            if (!State.duel || State.phase != RoomPhase.Running || epoch != State.epoch) return false;
            if (float.IsNaN(px) || float.IsNaN(py) || float.IsNaN(pz) ||
                Math.Abs(px) > 40f || Math.Abs(py) > 10f || Math.Abs(pz) > 40f) return false;
            var seat = State.seats.FirstOrDefault(s => s.id == sender);
            if (seat == null || seat.Out) return false;
            if (Math.Abs(seat.px - px) < .03f && Math.Abs(seat.py - py) < .03f && Math.Abs(seat.pz - pz) < .03f)
                return false;
            seat.px = px;
            seat.py = py;
            seat.pz = pz;
            return true;
        }

        public bool CollectLoot(ulong sender, int epoch, int lootId, double now)
        {
            if (!State.duel || State.phase != RoomPhase.Running || epoch != State.epoch || now >= State.endTime) return false;
            var seat = State.seats.FirstOrDefault(s => s.id == sender);
            if (seat == null || seat.Out || !seat.aligned) return false;
            var item = State.loot.FirstOrDefault(l => l.id == lootId && l.active);
            if (item == null) return false;
            if (item.kind == 0)
            {
                if (seat.reserve >= 180) return false;
                seat.reserve = Math.Min(180, seat.reserve + 30);
            }
            else
            {
                if (seat.health >= 100) return false;
                seat.health = Math.Min(100, seat.health + 25);
            }
            item.active = false;
            item.respawnAt = now + 10.0;
            State.lastPickup = $"{seat.alias}|{item.kind}";
            return true;
        }

        void NextDrone(double now,string alias)
        {
            State.drone++;
            State.spawn=now+.46;
            State.lastTag=alias;
        }

        // Duel coordinates measure the virtual shield offset from the aim point in screen-height units.
        public const int ShieldRadius=148;
        public const int CritRadius=62;
        public static bool InShield(int x,int y) =>
            (x-500L)*(x-500L)+(y-500L)*(y-500L)<=ShieldRadius*ShieldRadius;
        public static bool InCrit(int x,int y) =>
            (x-500L)*(x-500L)+(y-500L)*(y-500L)<=CritRadius*CritRadius;

        // Only the host commits scores and health. Drone Rush uses normalized tap coordinates.
        // Duel mode evaluates normalized body-frame coordinates against canonical invisible BodyHitbox zones.
        public bool Play(ulong sender,int epoch,int command,int drone,int model,int x,int y,double now,ulong target=ulong.MaxValue)
        {
            if (State.phase!=RoomPhase.Running || epoch!=State.epoch || now>=State.endTime ||
                drone!=State.drone || model < -1 || model>3 || x<0 || x>1000 || y<0 || y>1000) return false;
            var seat=State.seats.FirstOrDefault(s=>s.id==sender);
            if (seat==null || seat.Out || seat.reloadEnd>0 || command<=seat.lastCommand) return false;
            seat.lastCommand=command;
            if (model==-1)
            {
                if (seat.ammo>=30 || seat.reserve==0) return false;
                seat.reloadEnd=now+1.5;
                return true;
            }
            if (seat.ammo==0 || now<seat.nextShot || (!State.duel && (now<State.spawn || now>=State.spawn+RoomState.Lifetime))) return false;
            seat.nextShot=now+(model==1?.13:model==2?.24:model==3?.17:.2);
            seat.ammo--;
            if (State.duel)
            {
                // A missing/ambiguous camera observation is always a miss, even at screen centre.
                var rival=target==ulong.MaxValue ? null :
                    State.seats.FirstOrDefault(s=>s.id==target && s.id!=sender);
                if (seat.aligned && rival!=null && rival.aligned && rival.health>0 &&
                    BodyHitbox.EvaluateNormalized(x,y,out var zone,out int dmg,out var zoneLabel))
                {
                    rival.health=Math.Max(0,rival.health-dmg);
                    seat.score+=dmg;
                    State.lastTag=seat.alias;
                    State.lastHit=rival.alias;
                    State.lastZone=$"{zoneLabel}|{dmg}";
                    if (State.seats.Count(s=>s.health>0)<=1) State.phase=RoomPhase.Finished;
                }
                return true;
            }
            // Allow a short transit window around the shared animation, never a previous drone.
            for (int i=0;i<4;i++)
            {
                double t=Math.Max(State.spawn,now-i*.05);
                double dx=(x*.001-State.X(t))*2, dy=y*.001-State.Y(t);
                if (dx*dx+dy*dy>.099*.099) continue;
                seat.score+=10;
                NextDrone(now,seat.alias);
                break;
            }
            return true;
        }

        public bool Advance(double now)
        {
            if (State.phase==RoomPhase.Running)
            {
                bool changed=false;
                if (!State.duel && now>=State.spawn+RoomState.Lifetime && now<State.endTime)
                {
                    foreach(var s in State.seats) s.health=Math.Max(0,s.health-10);
                    NextDrone(now,null);
                    changed=true;
                }
                foreach(var s in State.seats)
                {
                    if (s.reloadEnd<=0 || s.reloadEnd>now) continue;
                    int count=Math.Min(30-s.ammo,s.reserve);
                    s.ammo+=count;
                    s.reserve-=count;
                    s.reloadEnd=0;
                    changed=true;
                }
                if (State.duel)
                {
                    foreach (var l in State.loot)
                    {
                        if (!l.active && l.respawnAt > 0 && now >= l.respawnAt)
                        {
                            l.active = true;
                            l.respawnAt = 0;
                            changed = true;
                        }
                    }
                }
                if (now<State.endTime && (!State.duel ? State.seats.Any(s=>!s.Out) :
                    State.seats.Count(s=>s.health>0)>1 && State.seats.Any(s=>!s.Out))) return changed;
                State.phase=RoomPhase.Finished;
                return true;
            }
            if (now < State.endTime) return false;
            if (State.phase==RoomPhase.Countdown)
            {
                State.phase=RoomPhase.Running;
                State.spawn=now;
                State.endTime=now+timeLeft;
            }
            else return false;
            return true;
        }

        public bool Reset()
        {
            if (State.phase!=RoomPhase.Finished && State.phase!=RoomPhase.Aborted) return false;
            State.epoch++;
            State.phase=RoomPhase.Lobby;
            timeLeft=Duration;
            State.endTime=0;
            State.spawn=State.drone=0;
            State.lastTag=null;
            State.lastHit=null;
            State.lastZone=null;
            State.lastPickup=null;
            State.loot=Array.Empty<LootItem>();
            State.seats=State.seats.Select(s=>new Seat {id=s.id,alias=s.alias}).ToArray();
            return true;
        }
    }
}

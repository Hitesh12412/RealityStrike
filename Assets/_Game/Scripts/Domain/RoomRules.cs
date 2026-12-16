using System;
using System.Collections.Generic;
using System.Linq;

namespace RealityStrike.Domain
{
    public enum RoomPhase { Lobby, Countdown, Running, Finished, Aborted }

    [Serializable]
    public class Seat
    {
        public ulong id;
        public string alias;
        public bool ready;
        public int health=100, ammo=30, reserve=90, score;
        public double reloadEnd;
        [NonSerialized] internal double nextShot;
        [NonSerialized] internal int lastCommand;
        public bool Out => health<=0 || ammo+reserve<=0;
    }

    [Serializable]
    public class RoomState
    {
        public string session;
        public int capacity, epoch;
        public RoomPhase phase;
        public double endTime;
        public int drone;
        public double spawn;
        public string lastTag;
        public const double Lifetime=5;
        public double X(double now) => .5+.236*Math.Sin(drone*2.4+(now-spawn)*1.1);
        public double Y(double now) => .5+.115*Math.Sin(drone*1.63+(now-spawn)*.81);
        public Seat[] seats = Array.Empty<Seat>();
        public bool CanStart => phase == RoomPhase.Lobby && seats.Length >= 2 && seats.All(s => s.ready);
    }

    public sealed class RoomRules
    {
        public const string Protocol = "RS-4.0";
        public const int Duration=60;
        readonly string invite;
        public readonly RoomState State;
        public RoomRules(string pin, int capacity)
        {
            if (!ValidPin(pin) || capacity < 2 || capacity > 4) throw new ArgumentException();
            invite = pin;
            State = new RoomState { session = Guid.NewGuid().ToString("N"), capacity = capacity };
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
            if (State.phase == RoomPhase.Countdown || State.phase == RoomPhase.Running)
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
            State.phase=RoomPhase.Countdown;
            State.endTime=now+3;
            return true;
        }

        void NextDrone(double now,string alias)
        {
            State.drone++;
            State.spawn=now+.46;
            State.lastTag=alias;
        }

        // Only the host receives commands. Coordinates are fractions of the screen in thousandths.
        public bool Play(ulong sender,int epoch,int command,int drone,int model,int x,int y,double now)
        {
            if (State.phase!=RoomPhase.Running || epoch!=State.epoch || now>=State.endTime ||
                drone!=State.drone || model < -1 || model>2 || x<0 || x>1000 || y<0 || y>1000) return false;
            var seat=State.seats.FirstOrDefault(s=>s.id==sender);
            if (seat==null || seat.Out || seat.reloadEnd>0 || command<=seat.lastCommand) return false;
            seat.lastCommand=command;
            if (model==-1)
            {
                if (seat.ammo>=30 || seat.reserve==0) return false;
                seat.reloadEnd=now+1.5;
                return true;
            }
            if (seat.ammo==0 || now<seat.nextShot || now<State.spawn || now>=State.spawn+RoomState.Lifetime) return false;
            seat.nextShot=now+(model==1?.14:model==2?.26:.2);
            seat.ammo--;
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
                if (now>=State.spawn+RoomState.Lifetime && now<State.endTime)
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
                if (now<State.endTime && State.seats.Any(s=>!s.Out)) return changed;
                State.phase=RoomPhase.Finished;
                return true;
            }
            if (now < State.endTime) return false;
            if (State.phase==RoomPhase.Countdown)
            {
                State.phase=RoomPhase.Running;
                State.spawn=now;
                State.endTime=now+Duration;
            }
            else return false;
            return true;
        }

        public bool Reset()
        {
            if (State.phase!=RoomPhase.Finished && State.phase!=RoomPhase.Aborted) return false;
            State.epoch++;
            State.phase=RoomPhase.Lobby;
            State.endTime=0;
            State.spawn=State.drone=0;
            State.lastTag=null;
            State.seats=State.seats.Select(s=>new Seat {id=s.id,alias=s.alias}).ToArray();
            return true;
        }
    }
}

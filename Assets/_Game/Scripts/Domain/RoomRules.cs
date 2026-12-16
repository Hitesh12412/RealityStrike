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
    }

    [Serializable]
    public class RoomState
    {
        public string session;
        public int capacity, epoch;
        public RoomPhase phase;
        public double endTime;
        public Seat[] seats = Array.Empty<Seat>();
        public bool CanStart => phase == RoomPhase.Lobby && seats.Length >= 2 && seats.All(s => s.ready);
    }

    public sealed class RoomRules
    {
        public const string Protocol = "RS-2.0";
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

        public bool Advance(double now)
        {
            if (now < State.endTime) return false;
            if (State.phase==RoomPhase.Countdown)
            {
                State.phase=RoomPhase.Running;
                State.endTime=now+30;
            }
            else if (State.phase==RoomPhase.Running) State.phase=RoomPhase.Finished;
            else return false;
            return true;
        }

        public bool Reset()
        {
            if (State.phase!=RoomPhase.Finished && State.phase!=RoomPhase.Aborted) return false;
            State.epoch++;
            State.phase=RoomPhase.Lobby;
            State.endTime=0;
            foreach (var seat in State.seats) seat.ready=false;
            return true;
        }
    }
}

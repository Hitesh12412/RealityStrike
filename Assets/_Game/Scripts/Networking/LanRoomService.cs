using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using RealityStrike.Domain;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace RealityStrike.Networking
{
    public sealed class LanRoomService : MonoBehaviour
    {
        public RoomState State { get; private set; }
        public string Error { get; private set; }
        public bool Hosting { get; private set; }
        public string HostLabel { get; private set; }
        public string HostInvite { get; private set; }
        int command;
        public bool Busy => manager != null;
        public bool PlayingScene { get; set; }
        public ulong LocalId => manager ? manager.LocalClientId : 0;
        public double Now => manager ? manager.ServerTime.Time : 0;
        NetworkManager manager;
        RoomRules rules;
        bool dirty;
        float deadline, window;
        int failures;
        string failure, boundAddress;
        readonly Dictionary<ulong,float> requests = new();

        public static string Address()
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var network = new AndroidJavaClass("java.net.NetworkInterface");
                using var interfaces = network.CallStatic<AndroidJavaObject>("getNetworkInterfaces");
                while (interfaces.Call<bool>("hasMoreElements"))
                {
                    using var item = interfaces.Call<AndroidJavaObject>("nextElement");
                    string name = item.Call<string>("getName");
                    if (!name.StartsWith("wlan") && !name.StartsWith("ap") && !name.StartsWith("swlan") &&
                        !name.StartsWith("eth") && !name.StartsWith("softap")) continue;
                    using var addresses = item.Call<AndroidJavaObject>("getInetAddresses");
                    while (addresses.Call<bool>("hasMoreElements"))
                    {
                        using var ip = addresses.Call<AndroidJavaObject>("nextElement");
                        var value = ip.Call<string>("getHostAddress");
                        if (RoomRules.LanAddress(value)) return value;
                    }
                }
#else
                foreach (var link in NetworkInterface.GetAllNetworkInterfaces().OrderByDescending(
                    i => i.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
                {
                    if (link.OperationalStatus!=OperationalStatus.Up ||
                        (link.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211 &&
                         link.NetworkInterfaceType!=NetworkInterfaceType.Ethernet) ||
                        System.Text.RegularExpressions.Regex.IsMatch(link.Description,"(?i)virtual|vpn|hyper-v|tap-|vmware")) continue;
                    foreach (var ip in link.GetIPProperties().UnicastAddresses)
                        if (RoomRules.LanAddress(ip.Address.ToString())) return ip.Address.ToString();
                }
#endif
            }
            catch (Exception) { return null; }
            return null;
        }

        public void Open(bool host,string ip,ushort port,string alias,string pin,int capacity=4,bool duel=false)
        {
            if (Busy) return;
            Error=failure=null;
            if (!RoomRules.ValidAlias(alias)) { Error="Name must use 1-14 letters, digits, - or _."; return; }
            if (!RoomRules.ValidPin(pin)) { Error="Enter the six-digit room PIN."; return; }
            if (port<1024) { Error="Choose a port from 1024 to 65535."; return; }
            if (!RoomRules.LanAddress(ip)
#if UNITY_EDITOR
                && ip!="127.0.0.1"
#endif
            ) { Error="Use a private Wi-Fi IPv4 address."; return; }

            Hosting=host;
            HostLabel=ip+" : "+port;
            HostInvite=host ? pin : null;
            command=0;
            boundAddress=host ? ip : null;
            failures=0;
            window=Time.realtimeSinceStartup;
            deadline=window+12;
            var root=new GameObject("LAN session");
            root.SetActive(false);
            manager=root.AddComponent<NetworkManager>();
            var transport=root.AddComponent<UnityTransport>();
            transport.SetConnectionData(ip,port,host ? ip : null);
            transport.DisconnectTimeoutMS=6500;
            transport.ConnectTimeoutMS=700;
            transport.MaxConnectAttempts=10;
            manager.NetworkConfig=new NetworkConfig {
                NetworkTransport=transport, EnableSceneManagement=false, ConnectionApproval=true,
                ConnectionData=Encoding.ASCII.GetBytes(RoomRules.Protocol+"|"+alias+"|"+pin)
            };
            root.SetActive(true);
            if (host)
            {
                rules=new RoomRules(pin,capacity,duel);
                manager.ConnectionApprovalCallback=Approve;
            }
            manager.OnTransportFailure+=TransportFailed;
            manager.OnClientConnectedCallback+=Connected;
            manager.OnClientDisconnectCallback+=Disconnected;
            if (!(host ? manager.StartHost() : manager.StartClient()))
            {
                Close(host ? "Cannot open room. Check Wi-Fi or change port." : "Could not connect. Check Wi-Fi.");
                return;
            }
            manager.CustomMessagingManager.OnUnnamedMessage+=Receive;
            if (host) State=rules.State;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (Time.realtimeSinceStartup-window>10) { window=Time.realtimeSinceStartup; failures=0; }
            var payload=request.Payload;
            var fields=payload!=null && payload.Length<=48 ? Encoding.ASCII.GetString(payload).Split('|') : Array.Empty<string>();
            var reason=failures>=8 ? "Too many attempts. Wait 10 seconds." : fields.Length!=3 ? "Invalid invite." :
                rules.Admit(request.ClientNetworkId,fields[0],fields[1],fields[2]);
            response.CreatePlayerObject=false;
            response.Approved=reason==null;
            response.Reason=reason ?? "";
            if (reason!=null) failures++;
        }

        void Connected(ulong id) { if (Hosting) dirty=true; }
        void TransportFailed() => failure="Connection failed. Check Wi-Fi and port.";
        void Disconnected(ulong id)
        {
            if (!manager) return;
            if (Hosting)
            {
                requests.Remove(id);
                dirty |= rules.Leave(id);
            }
            else failure=!string.IsNullOrWhiteSpace(manager.DisconnectReason) ? manager.DisconnectReason :
                State==null ? "Host unavailable. Check address, port and version." : "Host left. Session ended.";
        }

        void Send(ulong recipient,string text)
        {
            var bytes=Encoding.UTF8.GetBytes(text);
            using var writer=new FastBufferWriter(bytes.Length,Allocator.Temp);
            foreach (byte b in bytes) writer.WriteByteSafe(b);
            manager.CustomMessagingManager.SendUnnamedMessage(recipient,writer);
        }

        void Receive(ulong sender, FastBufferReader reader)
        {
            int count=reader.Length-reader.Position;
            if (count<=0 || count>(Hosting ? 128 : 2400)) return;
            if (Hosting)
            {
                if (sender==0) return;
            }
            else if (sender!=NetworkManager.ServerClientId) return;
            var bytes=new byte[count];
            for (int i=0;i<count;i++) reader.ReadByteSafe(out bytes[i]);
            var text=Encoding.UTF8.GetString(bytes);
            if (Hosting)
            {
                var fields=text.Split('|');
                if (fields.Length<3 || fields[0]!=State.session || !int.TryParse(fields[1],out int epoch)) return;
                if (fields.Length==3 && (fields[2]=="lock" || fields[2]=="release"))
                {
                    dirty |= rules.Align(sender,epoch,fields[2]=="lock",Now);
                    return;
                }
                if (requests.TryGetValue(sender,out var last) && Time.realtimeSinceStartup-last<.035f) return;
                requests[sender]=Time.realtimeSinceStartup;
                if (fields.Length==3 && (fields[2]=="1" || fields[2]=="0"))
                    dirty |= rules.Ready(sender,epoch,fields[2]=="1");
                if (fields.Length==4 && fields[2]=="l" && int.TryParse(fields[3],out int lootId))
                    dirty |= rules.CollectLoot(sender,epoch,lootId,Now);
                if (fields.Length==6 && fields[2]=="m" &&
                    float.TryParse(fields[3],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float px) &&
                    float.TryParse(fields[4],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float py) &&
                    float.TryParse(fields[5],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float pz))
                    dirty |= rules.Move(sender,epoch,px,py,pz);
                if ((fields.Length==7 || fields.Length==8) && int.TryParse(fields[2],out int seq) && int.TryParse(fields[3],out int drone) &&
                    int.TryParse(fields[4],out int model) && int.TryParse(fields[5],out int x) && int.TryParse(fields[6],out int y))
                {
                    ulong target = fields.Length==8 && ulong.TryParse(fields[7],out var parsed) ? parsed : ulong.MaxValue;
                    dirty |= rules.Play(sender,epoch,seq,drone,model,x,y,Now,target);
                }
                return;
            }
            try
            {
                var next=JsonUtility.FromJson<RoomState>(text);
                if (next?.seats==null || next.seats.Length>4 || !next.seats.Any(s => s!=null && s.id==LocalId) ||
                    next.seats.Any(s => s==null || !RoomRules.ValidAlias(s.alias))) throw new ArgumentException();
                State=next;
            }
            catch (ArgumentException) { failure="Invalid room data."; }
        }

        public void Align(bool active)
        {
            if (State==null || !State.duel) return;
            if (Hosting) dirty |= rules.Align(0,State.epoch,active,Now);
            else Send(0,State.session+"|"+State.epoch+"|"+(active?"lock":"release"));
        }

        public void Move(Vector3 pos)
        {
            if (State==null || !State.duel || State.phase!=RoomPhase.Running) return;
            if (Hosting) dirty |= rules.Move(0,State.epoch,pos.x,pos.y,pos.z);
            else Send(0,string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}|{1}|m|{2:F2}|{3:F2}|{4:F2}",State.session,State.epoch,pos.x,pos.y,pos.z));
        }

        public void CollectLoot(int lootId)
        {
            if (State==null || !State.duel || State.phase!=RoomPhase.Running) return;
            if (Hosting) dirty |= rules.CollectLoot(0,State.epoch,lootId,Now);
            else Send(0,$"{State.session}|{State.epoch}|l|{lootId}");
        }

        public void Play(int model,int x=0,int y=0,ulong target=ulong.MaxValue)
        {
            if (State==null || State.phase!=RoomPhase.Running) return;
            int seq=++command;
            if (Hosting) dirty |= rules.Play(0,State.epoch,seq,State.drone,model,x,y,Now,target);
            else Send(0,$"{State.session}|{State.epoch}|{seq}|{State.drone}|{model}|{x}|{y}|{target}");
        }

        public void Ready(bool ready)
        {
            if (State==null || State.phase!=RoomPhase.Lobby) return;
            if (Hosting) dirty |= rules.Ready(0,State.epoch,ready);
            else Send(0,State.session+"|"+State.epoch+"|"+(ready?"1":"0"));
        }

        public void Begin() { if (Hosting) dirty |= rules.Start(Now); }
        public void ResetLobby() { if (Hosting) dirty |= rules.Reset(); }
        public void Remove(ulong id)
        {
            if (Hosting && id!=0 && State.phase==RoomPhase.Lobby && State.seats.Any(s=>s.id==id))
                manager.DisconnectClient(id,"Removed by host.");
        }

        float nextCheck;
        void Update()
        {
            if (!manager) return;
            if (failure!=null) { Close(failure); return; }
            if (State==null && Time.realtimeSinceStartup>deadline) { Close("Timed out. Check Wi-Fi and host address."); return; }
            if (!Hosting) return;
            if (Time.realtimeSinceStartup>=nextCheck && boundAddress!="127.0.0.1")
            {
                nextCheck=Time.realtimeSinceStartup+3;
                if (Address()!=boundAddress) { Close("Wi-Fi changed. Create a new room."); return; }
            }
            dirty |= rules.Advance(Now);
            if (!dirty) return;
            dirty=false;
            var snapshot=JsonUtility.ToJson(State);
            if (Debug.isDebugBuild && State.phase!=RoomPhase.Lobby)
                Debug.Log($"LAN {State.phase} drone {State.drone} points {string.Join("/",State.seats.Select(s=>s.score))}");
            foreach (var seat in State.seats)
                if (seat.id!=0 && manager.ConnectedClients.ContainsKey(seat.id)) Send(seat.id,snapshot);
        }

        public void Close(string message=null)
        {
            Error=message;
            if (manager)
            {
                manager.OnClientConnectedCallback-=Connected;
                manager.OnClientDisconnectCallback-=Disconnected;
                manager.OnTransportFailure-=TransportFailed;
                if (manager.CustomMessagingManager!=null) manager.CustomMessagingManager.OnUnnamedMessage-=Receive;
                // NGO closes sockets during its late update. Keep UTP alive until then.
                var root=manager.gameObject;
                if (manager.IsListening || manager.ShutdownInProgress)
                {
                    manager.OnClientStopped+=_=> { if (root) Destroy(root); };
                    if (!manager.ShutdownInProgress) manager.Shutdown();
                }
                else Destroy(root);
            }
            manager=null;
            Hosting=dirty=PlayingScene=false;
            HostInvite=null;
            State=null;
            rules=null;
            requests.Clear();
        }

        void OnApplicationPause(bool paused) { if (paused && Busy) Close("Session closed while app was in background."); }
        void OnDestroy() => Close();
    }
}

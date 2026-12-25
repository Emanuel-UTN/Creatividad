#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

// Discovery is optional. Direct TCP connections work even when UDP is blocked.
internal sealed class CoopDiscovery : IDisposable
{
    const int Port = 27841;
    const string Prefix = "Quimera/1/";
    readonly string nonce = Guid.NewGuid().ToString("N");
    readonly byte[] buffer = new byte[96];
    readonly Dictionary<string,float> seen = new Dictionary<string,float>();
    public readonly List<string> Rooms = new List<string>();
    Socket socket;
    bool serving;
    float next;
    public bool Available => socket != null;

    static bool Private(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 ||
               b[0] == 172 && b[1] >= 16 && b[1] <= 31);
    }

    public static string[] Addresses()
    {
        var result = new List<string>();
        try {
            foreach (var net in NetworkInterface.GetAllNetworkInterfaces()) {
                if (net.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var item in net.GetIPProperties().UnicastAddresses) {
                    var ip = item.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                    var b = ip.GetAddressBytes();
                    if (Private(ip) || b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                        if (!result.Contains(ip.ToString())) result.Add(ip.ToString());
                }
            }
        } catch (NetworkInformationException) { }
          catch (NotImplementedException) { }
          catch (NotSupportedException) { }
          catch (SocketException) { }
        return result.ToArray();
    }

    public void Tick(bool host, float now)
    {
        if (serving != host) { Dispose(); serving = host; }
        try {
            if (socket == null) {
                if (now < next) return;
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Blocking = false;
                socket.EnableBroadcast = !host;
                socket.Bind(new IPEndPoint(IPAddress.Any, host ? Port : 0));
            }
            if (!host && now >= next) {
                next = now + 1.5f;
                for (int i = Rooms.Count - 1; i >= 0; --i)
                    if (now - seen[Rooms[i]] > 5f) { seen.Remove(Rooms[i]); Rooms.RemoveAt(i); }
                socket.SendTo(Encoding.ASCII.GetBytes(Prefix + "?" + nonce), new IPEndPoint(IPAddress.Broadcast,Port));
            }
            for (int i=0; i<8 && socket.Poll(0,SelectMode.SelectRead); i++) {
                EndPoint source = new IPEndPoint(IPAddress.Any,0);
                int size = socket.ReceiveFrom(buffer,ref source);
                var remote = (IPEndPoint)source;
                if (!Private(remote.Address) || size != Prefix.Length + 33) continue;
                string msg = Encoding.ASCII.GetString(buffer,0,size);
                if (host) {
                    if (!msg.StartsWith(Prefix+"?",StringComparison.Ordinal) ||
                        !Guid.TryParseExact(msg.Substring(Prefix.Length+1),"N",out _)) continue;
                    buffer[Prefix.Length] = (byte)'!';
                    socket.SendTo(buffer,0,size,SocketFlags.None,source);
                } else if (remote.Port == Port && msg == Prefix+"!"+nonce) {
                    string ip = remote.Address.ToString();
                    if (!seen.ContainsKey(ip)) {
                        if (Rooms.Count >= 12) continue;
                        Rooms.Add(ip);
                    }
                    seen[ip] = now;
                }
            }
        } catch (SocketException) { Dispose(); next = now + 4f; }
    }

    public void Dispose()
    {
        socket?.Dispose();
        socket = null;
        next = 0;
        seen.Clear();
        Rooms.Clear();
    }
}
#endif

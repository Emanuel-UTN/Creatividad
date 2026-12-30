#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public sealed class CoopWire : IDisposable
{
    const int MaxMessage = 16384;
    const int MaxQueued = 512;
    readonly ConcurrentQueue<KeyValuePair<int, string>> events = new ConcurrentQueue<KeyValuePair<int, string>>();
    readonly object gate = new object();
    readonly Dictionary<int, TcpClient> clients = new Dictionary<int, TcpClient>();
    readonly Dictionary<TcpClient,BlockingCollection<byte[]>> outbound = new Dictionary<TcpClient,BlockingCollection<byte[]>>();
    TcpListener listener;
    bool disposed;
    int queued;

    void Emit(int peer, string message)
    {
        if (Interlocked.Increment(ref queued) > MaxQueued) { Interlocked.Decrement(ref queued); Drop(peer); return; }
        events.Enqueue(new KeyValuePair<int, string>(peer, message));
    }

    // Blocking accept/read/write loops must not compete for Unity's worker pool.
    static void RunLoop(ThreadStart work)
    {
        var thread = new Thread(work) { IsBackground = true, Name = "Quimera TCP" };
        thread.Start();
    }

    public void Listen(int port)
    {
        RunLoop(() => {
            try {
                var l = new TcpListener(IPAddress.Any, port);
                lock (gate) { if (disposed || listener != null) return; listener = l; l.Start(); }
                Emit(0, "@listening");
                while (true) {
                    TcpClient c = l.AcceptTcpClient();
                    int id = 0;
                    lock (gate) {
                        if (!disposed) for (int i = 1; i <= 3; i++) if (!clients.ContainsKey(i)) { id = i; clients.Add(id, c); break; }
                    }
                    if (id == 0) { c.Close(); continue; }
                    StartPeer(id, c);
                }
            } catch (Exception e) { lock (gate) { if (disposed) return; } Emit(0, "@error " + e.Message); }
        });
    }

    readonly BlockingCollection<string> tunnelOutbound = new BlockingCollection<string>(128);
    ClientWebSocket tunnelSocket;

    public static bool TryTunnelAddress(string value, out Uri endpoint, out string key)
    {
        endpoint = null;
        key = null;
        var fields = value.Split(new[] { '|' }, 2);
        if (fields.Length != 2 || string.IsNullOrWhiteSpace(fields[1])) return false;
        if (!Uri.TryCreate(fields[0].Trim(), UriKind.Absolute, out var address)) return false;
        if (address.Scheme != "https" && address.Scheme != "wss") return false;
        endpoint = new UriBuilder(address) { Scheme = "wss", Path = "/play", Query = "", Fragment = "" }.Uri;
        key = fields[1].Trim();
        return true;
    }

    bool onlineHost;
    public void HostOnline(string domain)
    {
        onlineHost = true;
        ConnectTunnel(new Uri("wss://" + domain + "/play"), "create");
    }

    public void KeepAlive() { if (onlineHost) QueueOnline("ping"); }

    public void LockRoom()
    {
        if (onlineHost) QueueOnline("lock");
    }

    void QueueOnline(string message)
    {
        try { if (!tunnelOutbound.TryAdd(message)) tunnelSocket.Abort(); }
        catch (InvalidOperationException) { }
    }

    void ConnectTunnel(Uri endpoint, string key)
    {
        var socket = new ClientWebSocket();
        lock (gate) tunnelSocket = socket;
        Task.Run(async () =>
        {
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
                {
                    await socket.ConnectAsync(endpoint, timeout.Token);
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(key)),
                        WebSocketMessageType.Text, true, timeout.Token);
                }
                _ = Task.Run(async () =>
                {
                    try
                    {
                        // Single writer, reused only after SendAsync completes.
                        var sendBuffer = new byte[MaxMessage + 2];
                        foreach (string payload in tunnelOutbound.GetConsumingEnumerable())
                        {
                            int length = Encoding.UTF8.GetBytes(payload, 0, payload.Length, sendBuffer, 0);
                            await socket.SendAsync(new ArraySegment<byte>(sendBuffer, 0, length),
                                WebSocketMessageType.Text, true, CancellationToken.None);
                        }
                    }
                    catch (Exception) { socket.Abort(); }
                });
                var buffer = new byte[MaxMessage+2];
                int offset = 0;
                while (offset < buffer.Length)
                {
                    var result = await socket.ReceiveAsync(
                        new ArraySegment<byte>(buffer, offset, buffer.Length - offset), CancellationToken.None);
                    if (result.MessageType != WebSocketMessageType.Text) break;
                    offset += result.Count;
                    if (!result.EndOfMessage) continue;
                    string message = Encoding.UTF8.GetString(buffer, 0, offset);
                    if (!onlineHost || message.StartsWith("@")) Emit(0, message);
                    else if (message.Length > 2 && message[1] == '|' && message[0] >= '1' && message[0] <= '3')
                        Emit(message[0]-'0', message.Substring(2));
                    offset = 0;
                }
                Emit(0, onlineHost ? "@error servidor desconectado" : "@close");
            }
            catch (Exception) { Emit(0, "@error No se pudo conectar a la sala online."); }
            finally { tunnelOutbound.CompleteAdding(); socket.Dispose(); }
        });
    }

    public void Connect(string ip, int port)
    {
        if (TryTunnelAddress(ip, out var endpoint, out var key)) { ConnectTunnel(endpoint, key); return; }
        Task.Run(() => {
            TcpClient c = new TcpClient();
            try {
                var pending = c.BeginConnect(ip, port, null, null);
                if (!pending.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(10))) throw new TimeoutException("Connection timed out");
                c.EndConnect(pending);
                lock (gate) { if (disposed || clients.ContainsKey(0)) { c.Close(); return; } clients.Add(0, c); }
                StartPeer(0, c);
            } catch (Exception e) { c.Close(); lock (gate) { if (disposed) return; } Emit(0, "@error " + e.Message); }
        });
    }

    void StartPeer(int id, TcpClient c)
    {
        c.NoDelay = true;
        // A scene load can block Unity heartbeats. The lobby has its own 90 s load deadline.
        c.ReceiveTimeout = 105000;
        c.SendTimeout = 1000;
        var queue=new BlockingCollection<byte[]>(128);
        lock(gate){
            if(disposed || !clients.TryGetValue(id,out var current) || current!=c)return;
            outbound[c]=queue;
        }
        RunLoop(()=>{
            try {
                var stream=c.GetStream();
                foreach(var bytes in queue.GetConsumingEnumerable()) stream.Write(bytes,0,bytes.Length);
            } catch(Exception){ ClosePeer(id,c); }
        });
        Emit(id, "@open");
        RunLoop(() => {
            try {
                NetworkStream stream = c.GetStream();
                byte[] header = new byte[4];
                while (true) {
                    ReadExactly(stream, header, 4);
                    int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                    if (length <= 0 || length > MaxMessage) break;
                    byte[] data = new byte[length];
                    ReadExactly(stream, data, length);
                    string message = new UTF8Encoding(false, true).GetString(data);
                    if (message.StartsWith("@", StringComparison.Ordinal)) break;
                    Emit(id, message);
                }
            } catch (Exception) { }
            finally { ClosePeer(id, c); }
        });
    }

    static void ReadExactly(Stream stream, byte[] data, int count)
    {
        int offset = 0;
        while (offset < count) { int n = stream.Read(data, offset, count - offset); if (n == 0) throw new EndOfStreamException(); offset += n; }
    }

    public void Poll(Action<int, string> receiver)
    {
        KeyValuePair<int, string> item;
        // Preserve message order while spreading bursts across frames.
        for (int processed = 0; processed < 64 && events.TryDequeue(out item); processed++)
        { Interlocked.Decrement(ref queued); receiver(item.Key, item.Value); }
    }

    public void Send(int peer, string payload)
    {
        if (string.IsNullOrEmpty(payload) || payload.StartsWith("@", StringComparison.Ordinal)) return;
        int n=Encoding.UTF8.GetByteCount(payload);
        if(n>MaxMessage)return;
        if (tunnelSocket != null)
        {
            QueueOnline(onlineHost ? peer + "|" + payload : payload);
            return;
        }
        var bytes=new byte[n+4];
        bytes[2]=(byte)(n>>8);
        bytes[3]=(byte)n;
        Encoding.UTF8.GetBytes(payload,0,payload.Length,bytes,4);
        TcpClient c;
        lock(gate){
            if(!clients.TryGetValue(peer,out c) || !outbound.TryGetValue(c,out var queue))return;
            if(queue.TryAdd(bytes))return;
        }
        ClosePeer(peer,c);
    }

    public void Drop(int peer)
    {
        if (onlineHost) { QueueOnline(peer + "|@drop"); return; }
        TcpClient c;
        lock (gate) { if (!clients.TryGetValue(peer, out c)) return; }
        ClosePeer(peer, c);
    }

    void ClosePeer(int id, TcpClient c)
    {
        lock (gate) { TcpClient current; if (!clients.TryGetValue(id, out current) || current != c) return; clients.Remove(id); if(outbound.TryGetValue(c,out var queue)){outbound.Remove(c);queue.CompleteAdding();} }
        c.Close();
        Emit(id, "@close");
    }

    public void Dispose()
    {
        tunnelOutbound.CompleteAdding();
        lock (gate)
        {
            try { tunnelSocket?.Abort(); }
            catch (ObjectDisposedException) { }
        }
        TcpClient[] closing;
        lock (gate) { if (disposed) return; disposed = true; if (listener != null) listener.Stop(); closing = new TcpClient[clients.Count]; clients.Values.CopyTo(closing, 0); clients.Clear(); foreach(var queue in outbound.Values)queue.CompleteAdding();outbound.Clear(); }
        foreach (TcpClient c in closing) c.Close();
    }
}

#else
using System;
using System.Runtime.InteropServices;

public sealed class CoopWire : IDisposable {
 [DllImport("__Internal")] static extern void QConnect(string url,string secret);
 [DllImport("__Internal")] static extern IntPtr QPoll();
 [DllImport("__Internal")] static extern void QSend(string message);
 [DllImport("__Internal")] static extern void QClose();
 bool hosting;
 public void HostOnline(string domain) { hosting=true; QConnect("wss://"+domain+"/play","create"); }
 public void LockRoom() { if(hosting) QSend("lock"); }
 public void KeepAlive() { QSend("ping"); }
 public void Listen(int port) {}
 public void Connect(string value,int port) { var parts=value.Split(new[]{'|'},2); if(parts.Length!=2) return; QConnect(parts[0].Trim().TrimEnd('/')+"/play",parts[1].Trim()); }
 public void Poll(Action<int,string> receiver) { IntPtr p; for(int processed=0;processed<64 && (p=QPoll())!=IntPtr.Zero;processed++) { string s=Marshal.PtrToStringUTF8(p); Marshal.FreeHGlobal(p); if(hosting && s.Length>2 && s[1]=='|' && s[0]>='1' && s[0]<='3')
     receiver(s[0]-'0',s.Substring(2));
 else receiver(0,hosting && s=="@close" ? "@error" : s); } }
 public void Send(int peer,string message) { QSend(hosting ? peer+"|"+message : message); }
 public void Drop(int peer) { if(hosting) QSend(peer+"|@drop"); else QClose(); }
 public void Dispose() { QClose(); }
}
#endif

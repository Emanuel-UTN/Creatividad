#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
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

    public void Listen(int port)
    {
        Task.Run(() => {
            try {
                var l = new TcpListener(IPAddress.Any, port);
                lock (gate) { if (disposed || listener != null) return; listener = l; l.Start(); }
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

    public void Connect(string ip, int port)
    {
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
        c.ReceiveTimeout = 30000;
        c.SendTimeout = 1000;
        var queue=new BlockingCollection<byte[]>(128);
        lock(gate){
            if(disposed || !clients.TryGetValue(id,out var current) || current!=c)return;
            outbound[c]=queue;
        }
        Task.Run(()=>{
            try {
                var stream=c.GetStream();
                foreach(var bytes in queue.GetConsumingEnumerable()) stream.Write(bytes,0,bytes.Length);
            } catch(Exception){ ClosePeer(id,c); }
        });
        Emit(id, "@open");
        Task.Run(() => {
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
        while (events.TryDequeue(out item)) { Interlocked.Decrement(ref queued); receiver(item.Key, item.Value); }
    }

    public void Send(int peer, string payload)
    {
        if (string.IsNullOrEmpty(payload) || payload.StartsWith("@", StringComparison.Ordinal)) return;
        int n=Encoding.UTF8.GetByteCount(payload);
        if(n>MaxMessage)return;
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
 public void Listen(int port) {}
 public void Connect(string value,int port) { var parts=value.Split(new[]{'|'},2); if(parts.Length!=2) return; QConnect(parts[0].Trim().TrimEnd('/')+"/play",parts[1].Trim()); }
 public void Poll(Action<int,string> receiver) { IntPtr p; while((p=QPoll())!=IntPtr.Zero) { string s=Marshal.PtrToStringUTF8(p); Marshal.FreeHGlobal(p); receiver(0,s); } }
 public void Send(int peer,string message) { QSend(message); }
 public void Drop(int peer) { QClose(); }
 public void Dispose() { QClose(); }
}
#endif

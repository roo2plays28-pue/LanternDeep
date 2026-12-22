using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Xna.Framework;

// Host owns the world and creatures; each player moves their own character.
class Peer {
    public readonly ConcurrentQueue<byte[]> Inbox = new();
    public volatile bool Dead;
    public int Id; public Vector2 Pos;
    readonly TcpClient tcp; readonly NetworkStream stream;
    public Peer(TcpClient c) {
        tcp = c; c.NoDelay = true; c.SendTimeout = 3000; stream = c.GetStream();
        new Thread(() => {
            try {
                var r = new BinaryReader(stream);
                while (true) {
                    int n = r.ReadInt32();
                    if (n < 1 || n > 1_000_000 || Inbox.Count > 500) break;
                    var data = r.ReadBytes(n);
                    if (data.Length != n) break;
                    Inbox.Enqueue(data);
                }
            } catch { }
            Dead = true;
        }) { IsBackground = true }.Start();
    }
    public void Send(byte[] d) {
        try { stream.Write(BitConverter.GetBytes(d.Length)); stream.Write(d); }
        catch { Dead = true; }
    }
    public void Close() { Dead = true; tcp.Close(); }
}

partial class Lantern {
    const int Port = 27015; const byte Version = 1;
    enum Msg : byte { Welcome, Tiles, Me, State, Hit, Summon, Boots }
    TcpListener listener; Peer server; readonly List<Peer> peers = new(); byte[,] shadow; int nextId = 1, myId;
    bool IsClient => server != null;
    bool Online => IsClient || listener != null;

    static byte[] Pack(Msg m, Action<BinaryWriter> body) {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write((byte)m); body(w); return ms.ToArray();
    }
    static void Put(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
    static Vector2 Get(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
    void Broadcast(byte[] d) { foreach (var q in peers) q.Send(d); }

    void StartNet(string[] args) {
        if (args.Length > 0 && args[0] == "host") {
            listener = new TcpListener(IPAddress.Any, Port); listener.Start();
            shadow = (byte[,])world.T.Clone();
        } else if (args.Length > 1 && args[0] == "join") {
            var c = new TcpClient(); c.Connect(args[1], Port); server = new Peer(c);
            byte[] first; var until = DateTime.Now.AddSeconds(10);
            while (!server.Inbox.TryDequeue(out first)) {
                if (server.Dead || DateTime.Now > until) throw new IOException("The host did not answer.");
                Thread.Sleep(10);
            }
            var r = new BinaryReader(new MemoryStream(first));
            if ((Msg)r.ReadByte() != Msg.Welcome || r.ReadByte() != Version) throw new IOException("Host has a different game version.");
            myId = r.ReadInt32();
            for (int x = 0; x < World.W; x++) {
                world.Surface[x] = r.ReadInt32();
                for (int y = 0; y < World.H; y++) world.T[x, y] = r.ReadByte();
            }
            shadow = (byte[,])world.T.Clone();
            Array.Clear(inv); pick = blade = 1; armour = 0; Spawn();
        }
    }

    // Send any blocks that changed since last tick.
    void SendTiles() {
        var changed = new List<(int x, int y)>();
        for (int x = 0; x < World.W; x++)
            for (int y = 0; y < World.H; y++)
                if (world.T[x, y] != shadow[x, y]) { shadow[x, y] = world.T[x, y]; changed.Add((x, y)); }
        if (changed.Count == 0) return;
        var d = Pack(Msg.Tiles, w => { w.Write(changed.Count); foreach (var (x, y) in changed) { w.Write(x); w.Write(y); w.Write(world.T[x, y]); } });
        if (IsClient) server.Send(d); else Broadcast(d);
    }

    void NetUpdate() {
        if (!Online) return;
        SendTiles();
        if (IsClient) {
            if (server.Dead) { note = "host disconnected"; noteTime = 60; return; }
            while (server.Inbox.TryDequeue(out var d)) Handle(d, server);
            server.Send(Pack(Msg.Me, w => Put(w, p.Pos)));
            return;
        }
        while (listener.Pending()) {
            var q = new Peer(listener.AcceptTcpClient()) { Id = nextId++, Pos = p.Pos };
            if (peers.Count >= 3) { q.Close(); continue; }
            q.Send(Pack(Msg.Welcome, w => {
                w.Write(Version); w.Write(q.Id);
                for (int x = 0; x < World.W; x++) {
                    w.Write(world.Surface[x]);
                    for (int y = 0; y < World.H; y++) w.Write(world.T[x, y]);
                }
            }));
            peers.Add(q); note = "a friend joined"; noteTime = 180;
        }
        foreach (var q in peers) while (q.Inbox.TryDequeue(out var d)) Handle(d, q);
        peers.RemoveAll(q => q.Dead);
        if (clock % 3 == 0) Broadcast(Pack(Msg.State, WriteState));
    }

    void Handle(byte[] data, Peer from) {
        try {
            var r = new BinaryReader(new MemoryStream(data));
            var m = (Msg)r.ReadByte();
            if (m == Msg.Tiles) {
                for (int n = r.ReadInt32(); n > 0; n--) {
                    int x = r.ReadInt32(), y = r.ReadInt32(); byte t = r.ReadByte();
                    if (x < 0 || y < 0 || x >= World.W || y >= World.H || t > 12) continue;
                    world.T[x, y] = t;
                    if (IsClient) shadow[x, y] = t;
                }
            } else if (IsClient && m == Msg.State) ReadState(r);
            else if (IsClient && m == Msg.Boots) { inv[0] = 1; note = "colossus down  you can double jump"; noteTime = 300; }
            else if (!IsClient && m == Msg.Me) from.Pos = Get(r);
            else if (!IsClient && m == Msg.Hit) {
                var box = new Rectangle(r.ReadInt32(), r.ReadInt32(), 40, 38);
                Strike(box, Math.Clamp(r.ReadInt32(), 0, 40), from.Pos.X);
            } else if (!IsClient && m == Msg.Summon) {
                if (r.ReadBoolean()) golem ??= new Colossus(from.Pos + new Vector2(200, -80));
                else boss ??= new Body { W = 64, H = 32, Hp = 600, Pos = from.Pos + new Vector2(300, -200) };
            }
        } catch (IOException) { from.Close(); }
    }

    void Strike(Rectangle hit, int damage, float fromX) {
        foreach (var f in foes) if (hit.Intersects(f.Box)) { f.Hp -= damage; f.Vel = new(f.Pos.X > fromX ? 4 : -4, -3); f.Hurt = 20; }
        if (boss != null && hit.Intersects(boss.Box)) boss.Hp -= damage;
        if (golem != null && golem.Hurt <= 0 && hit.Intersects(golem.Box)) { golem.Hp -= damage; golem.Hurt = 15; }
        foreach (var w in worms) if (w.Hurt <= 0 && w.Touches(hit)) { w.Hp -= damage; w.Hurt = 15; }
    }

    void WriteState(BinaryWriter w) {
        w.Write(clock);
        w.Write(peers.Count + 1); w.Write(0); Put(w, p.Pos);
        foreach (var q in peers) { w.Write(q.Id); Put(w, q.Pos); }
        foreach (var list in new[] { foes, critters }) {
            w.Write(list.Count);
            foreach (var b in list) { Put(w, b.Pos); Put(w, b.Vel); }
        }
        w.Write(worms.Count);
        foreach (var worm in worms) foreach (var s in worm.Seg) Put(w, s);
        w.Write(boss != null); if (boss != null) { Put(w, boss.Pos); w.Write(boss.Hp); }
        w.Write(golem != null);
        if (golem != null) {
            Put(w, golem.Pos); w.Write(golem.Hp); w.Write(golem.Shards.Count);
            foreach (var s in golem.Shards) Put(w, s.pos);
        }
    }

    readonly Dictionary<int, Vector2> friends = new();
    void ReadState(BinaryReader r) {
        clock = r.ReadInt32(); friends.Clear();
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); var at = Get(r); if (id != myId) friends[id] = at; }
        foreach (var (list, wide, tall) in new[] { (foes, 12, 9), (critters, 12, 8) }) {
            list.Clear();
            for (int n = r.ReadInt32(); n > 0; n--) list.Add(new Body { W = wide, H = tall, Hp = 1, Pos = Get(r), Vel = Get(r) });
        }
        worms.Clear();
        for (int n = r.ReadInt32(); n > 0; n--) {
            var worm = new Worm(Vector2.Zero);
            for (int i = 0; i < worm.Seg.Length; i++) worm.Seg[i] = Get(r);
            worms.Add(worm);
        }
        boss = r.ReadBoolean() ? new Body { W = 64, H = 32, Pos = Get(r), Hp = r.ReadInt32() } : null;
        golem = null;
        if (r.ReadBoolean()) {
            golem = new Colossus(Get(r)) { Hp = r.ReadInt32() };
            for (int n = r.ReadInt32(); n > 0; n--) golem.Shards.Add((Get(r), Vector2.Zero));
        }
    }

    // Joined players check for damage on their own machine.
    void Contacts() {
        foreach (var f in foes) if (f.Box.Intersects(p.Box)) Damage(12);
        foreach (var w in worms) if (w.Touches(p.Box)) Damage(18);
        if (boss != null && boss.Box.Intersects(p.Box)) Damage(25);
        if (golem != null) {
            if (golem.Box.Intersects(p.Box)) Damage(20);
            foreach (var s in golem.Shards) if (p.Box.Contains((int)s.pos.X, (int)s.pos.Y)) Damage(20);
        }
    }

    IEnumerable<Vector2> Others() {
        if (IsClient) foreach (var v in friends.Values) yield return v;
        else foreach (var q in peers) yield return q.Pos;
    }
    Vector2 Near(Vector2 from) {
        var best = p.Pos;
        foreach (var o in Others()) if (Vector2.DistanceSquared(from, o) < Vector2.DistanceSquared(from, best)) best = o;
        return best;
    }
    Vector2 Anyone() {
        int i = rng.Next(peers.Count + 1);
        return i == peers.Count ? p.Pos : peers[i].Pos;
    }
}

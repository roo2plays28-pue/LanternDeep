using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

class Body {
    public Vector2 Pos, Vel; public int W, H, Hp; public bool Ground; public float Hurt;
    public Rectangle Box => new((int)Pos.X, (int)Pos.Y, W, H);
    bool Hits(World w) {
        for (int x = (int)Math.Floor(Pos.X / 16); x <= (int)Math.Floor((Pos.X + W - .01f) / 16); x++)
            for (int y = (int)Math.Floor(Pos.Y / 16); y <= (int)Math.Floor((Pos.Y + H - .01f) / 16); y++)
                if (w.Solid(x, y)) return true;
        return false;
    }
    public void Move(World w) {
        bool wasGround = Ground; Ground = false;
        Pos.X += Vel.X;
        if (Hits(w)) {
            Pos.Y -= 16;                                  // step up one block
            if (!wasGround || Hits(w)) { Pos.Y += 16; Pos.X -= Vel.X; Vel.X = 0; }
        }
        float dy = Vel.Y;
        while (dy != 0) {
            float s = Math.Clamp(dy, -4, 4); dy -= s; Pos.Y += s;
            if (Hits(w)) { Pos.Y -= s; Ground = s > 0; Vel.Y = 0; break; }
        }
    }
}

partial class Lantern : Game {
    readonly GraphicsDeviceManager gdm;
    SpriteBatch sb; World world; Random rng = new();
    Texture2D[] tiles; Texture2D dot, hero, cap, moth;
    Body p, boss; readonly List<Body> foes = new(), critters = new(); readonly List<Worm> worms = new(); Texture2D bun;
    readonly int[] inv = new int[8];
    int slot, jumpTicks, swing, mining = -1, progress, pick = 1, blade = 1, clock, armour;
    bool menu; string note = ""; int noteTime; SoundEffectInstance[] songs; int track; bool muted, airUsed; Colossus golem; SoundEffect sJump, sRoar; SoundEffect sDig, sHit, sHurt, sMake;
    float fallPeak; Vector2 cam; KeyboardState old;

    readonly string[] args;
    public Lantern(string[] a) {
        args = a;
        gdm = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720 };
        IsMouseVisible = true;
    }
    protected override void LoadContent() {
        sb = new SpriteBatch(GraphicsDevice);
        tiles = Art.Tiles(GraphicsDevice);
        dot = Art.Make(GraphicsDevice, "c");
        hero = Art.Make(GraphicsDevice,"..oooooo..",".oooooooo.","..ssssss..","..sskssk..","..ssssss..","...ssss...","..tttttt..",".tttttttt.",".sttttttsy",".sttttttyy","..tttttt..","..tttttt..","..kk..kk..","..kk..kk..",".kkk..kkk.");
        cap = Art.Make(GraphicsDevice,"...pppppp...",".pppcppppp..","pppppppcpppp","pppppppppppp","..cccccccc..","..cckcckcc..","..cccccccc..","...cccccc...","...cc..cc...");
        moth = Art.Make(GraphicsDevice,"m......kk......m","mmm...cccc...mmm","mmmmm.pccp.mmmmm","mmmmmmccccmmmmmm",".mmymmccccmmymm.","..mmmmccccmmmm..","...mmm.cc.mmm...","..mm...cc...mm..");
        sDig = Audio.Fx(.09, 200, 80, .7f); sHit = Audio.Fx(.12, 700, 200, .5f); sHurt = Audio.Fx(.25, 220, 70, .2f);
        sMake = Audio.Fx(.35, 440, 1320, 0); sJump = Audio.Fx(.1, 250, 500, 0); sRoar = Audio.Fx(1, 110, 45, .5f);
        bun = Art.Make(GraphicsDevice,"..c.c.......","..cpcp......","..cccc......",".ckccccccc..",".cccccccccc.","..ccccccccc.","..cccccccccc","..cc....cc..");
        songs = Audio.Songs(); songs[0].Play();
        Reset();
        if (Save.Read(world, inv, ref pick, ref blade, ref armour)) Spawn();
        StartNet(args);
    }
    protected override void OnExiting(object sender, EventArgs args) { if (!IsClient) Save.Write(world, inv, pick, blade, armour); base.OnExiting(sender, args); }
    void Reset() {
        Array.Clear(inv); pick = blade = 1; armour = 0;
        world = new World(rng); foes.Clear(); critters.Clear(); worms.Clear(); boss = null; golem = null; Spawn();
    }
    void Spawn() {
        var keep = (foes.ToArray(), critters.ToArray(), worms.ToArray(), boss, golem);
        p = new Body { W = 12, H = 30, Hp = 100, Pos = new(World.W * 8, (world.Surface[World.W / 2] - 6) * 16) };
        fallPeak = p.Pos.Y; foes.Clear(); critters.Clear(); worms.Clear(); boss = null; golem = null;
        if (Online) { foes.AddRange(keep.Item1); critters.AddRange(keep.Item2); worms.AddRange(keep.Item3); boss = keep.boss; golem = keep.golem; }
    }
    bool Night => clock % 14400 > 9000;           // 60 ticks per second
    bool Tap(KeyboardState k, Keys key) => k.IsKeyDown(key) && old.IsKeyUp(key);

    protected override void Update(GameTime time) {
        if (!IsActive && !Online) return;
        var k = IsActive ? Keyboard.GetState() : default; var m = IsActive ? Mouse.GetState() : default; clock++;
        NetUpdate();
        if (!Online && Tap(k, Keys.F5)) Reset();
        if (Tap(k, Keys.E)) menu = !menu;
        if (Tap(k, Keys.M)) muted = !muted;
        noteTime--;
        for (int i = 0; i < 6; i++) if (Tap(k, Keys.D1 + i)) slot = i;   // pick, blade, soil, stone, torch
        if (menu) {
            for (int i = 0; i < 6; i++)
                if (Tap(k, Keys.D1 + i)) slot = i;
            Keys[] craft = { Keys.Z, Keys.X, Keys.C, Keys.V };
            for (int i = 0; i < craft.Length; i++) if (Tap(k, craft[i])) Craft(i);
        }
        if (Tap(k, Keys.B) && boss == null && Night && inv[6] >= 6) { inv[6] -= 6; if (IsClient) server.Send(Pack(Msg.Summon, w => w.Write(false))); else boss = new Body { W = 64, H = 32, Hp = 600, Pos = p.Pos + new Vector2(300, -200) }; }

        int below = (int)(p.Pos.Y / 16) - world.Surface[Math.Clamp((int)(p.Pos.X / 16), 0, World.W - 1)];
        if (Tap(k, Keys.N) && golem == null && below >= 20 && inv[6] >= 15) { inv[6] -= 15; if (IsClient) server.Send(Pack(Msg.Summon, w => w.Write(true))); else golem = new Colossus(p.Pos + new Vector2(200, -80)); sRoar.Play(); }
        if (golem != null && !IsClient) {
            var prey = Near(golem.Pos);
            if (golem.Update(new Rectangle((int)prey.X, (int)prey.Y, p.W, p.H)) && prey == p.Pos) Damage(20);
            if (golem.Hp <= 0 && Online) Broadcast(Pack(Msg.Boots, w => { }));
            if (golem.Hp <= 0) { golem = null; inv[0] = 1; note = "colossus down  you can double jump"; noteTime = 300; sMake.Play(); }
            else if (Vector2.Distance(golem.Pos, Near(golem.Pos)) > 1000) golem = null;
        }
        if (!IsClient && clock % 6 == 0) world.Flow(rng, (int)(p.Pos.X / 16), (int)(p.Pos.Y / 16));
        int want = boss != null || golem != null ? 3 : below > 12 ? 2 : Night ? 1 : 0;
        if (want != track) { songs[track].Stop(); track = want; songs[track].Play(); }
        songs[track].Volume = muted ? 0 : .5f;
        bool wet = world.Get((int)(p.Pos.X / 16), (int)(p.Pos.Y / 16) + 1) == 12;

        // Movement: acceleration, friction, variable-height jump
        int dir = (k.IsKeyDown(Keys.D) ? 1 : 0) - (k.IsKeyDown(Keys.A) ? 1 : 0);
        if (dir != 0) p.Vel.X = Math.Clamp(p.Vel.X + dir * .12f, -3, 3);
        else p.Vel.X = Math.Abs(p.Vel.X) < .2f ? 0 : p.Vel.X - Math.Sign(p.Vel.X) * .2f;
        if (p.Ground) airUsed = false;
        if (Tap(k, Keys.Space)) {
            if (p.Ground || wet) { jumpTicks = wet ? 8 : 15; sJump.Play(); }
            else if (inv[0] > 0 && !airUsed) { jumpTicks = 12; airUsed = true; sJump.Play(); }
        }
        if (k.IsKeyDown(Keys.Space) && jumpTicks > 0) { p.Vel.Y = -5.01f; jumpTicks--; }
        else { jumpTicks = 0; p.Vel.Y = Math.Min(p.Vel.Y + (wet ? .15f : .4f), wet ? 2 : 10); }
        if (wet) fallPeak = p.Pos.Y;
        bool was = p.Ground; p.Move(world);
        if (p.Vel.Y == 0 && !p.Ground) jumpTicks = 0;
        if (p.Ground) { int fell = (int)((p.Pos.Y - fallPeak) / 16); if (!was && fell > 25) p.Hp -= (fell - 25) * 10; fallPeak = p.Pos.Y; }
        else fallPeak = Math.Min(fallPeak, p.Pos.Y);

        // Mouse: dig, build, attack
        var at = new Vector2(m.X, m.Y) / 2 + cam;
        int tx = (int)Math.Floor(at.X / 16), ty = (int)Math.Floor(at.Y / 16);
        bool reach = Vector2.Distance(at, p.Pos) < 96 && tx >= 0 && tx < World.W && ty >= 0 && ty < World.H;
        if (swing > 0) swing--;
        if (m.LeftButton == ButtonState.Pressed && !menu) {
            if (slot == 1 && swing == 0) {
                swing = 20; sHit.Play();
                var hit = new Rectangle((int)p.Pos.X + (at.X > p.Pos.X ? 6 : -34), (int)p.Pos.Y - 4, 40, 38);
                if (IsClient) server.Send(Pack(Msg.Hit, w => { w.Write(hit.X); w.Write(hit.Y); w.Write(15 * blade); }));
                foreach (var f in foes) if (hit.Intersects(f.Box)) { f.Hp -= 15 * blade; f.Vel = new(at.X > p.Pos.X ? 4 : -4, -3); f.Hurt = 20; }
                if (boss != null && hit.Intersects(boss.Box)) boss.Hp -= 15 * blade;
                if (golem != null && golem.Hurt <= 0 && hit.Intersects(golem.Box)) { golem.Hp -= 15 * blade; golem.Hurt = 15; }
                foreach (var w in worms) if (w.Hurt <= 0 && w.Touches(hit)) { w.Hp -= 15 * blade; w.Hurt = 15; }
            } else if (slot == 0 && reach && world.T[tx, ty] != 0 && world.T[tx, ty] != 12) {
                int id = ty * World.W + tx; if (id != mining) { mining = id; progress = 0; }
                byte t = world.T[tx, ty];
                if ((progress += pick) >= (t == 3 ? 40 : t == 6 ? 60 : 18)) { if (t == 9) OpenChest(); else inv[t == 1 || t >= 10 ? 2 : t == 5 || t == 8 ? 4 : t]++; world.T[tx, ty] = 0; mining = -1; sDig.Play(); }
            } else if (slot >= 2 && reach && world.T[tx, ty] is 0 or 12) {
                byte t = slot == 2 ? (byte)2 : slot == 3 ? (byte)3 : slot == 4 ? (byte)7 : (byte)8;
                int item = t == 8 ? 4 : t;
                bool attached = world.Get(tx - 1, ty) + world.Get(tx + 1, ty) + world.Get(tx, ty - 1) + world.Get(tx, ty + 1) > 0;
                if (inv[item] > 0 && attached && (t == 7 || !p.Box.Intersects(new Rectangle(tx * 16, ty * 16, 16, 16)))) { world.T[tx, ty] = t; inv[item]--; }
            }
        } else mining = -1;

        if (!IsClient) {
        // Enemies
        if (Night && foes.Count < 5 && rng.Next(150) == 0) {
            int x = (int)(Anyone().X / 16) + (rng.Next(2) == 0 ? -35 : 35);
            if (x > 0 && x < World.W) foes.Add(new Body { W = 12, H = 9, Hp = 30, Pos = new(x * 16, (world.Surface[x] - 4) * 16) });
        }
        // Day creatures wander; they leave at night, mushrooms leave at dawn
        if (Night) critters.Clear(); else foes.Clear();
        if (!Night && critters.Count < 5 && rng.Next(120) == 0) {
            int x = (int)(Anyone().X / 16) + (rng.Next(2) == 0 ? -30 : 30);
            if (x > 0 && x < World.W) critters.Add(new Body { W = 12, H = 8, Hp = 1, Pos = new(x * 16, (world.Surface[x] - 4) * 16) });
        }
        foreach (var c in critters) {
            if (c.Ground && rng.Next(60) == 0) c.Vel = new(rng.Next(-1, 2), -2.5f);
            else if (c.Ground) c.Vel.X *= .9f;
            c.Vel.Y = Math.Min(c.Vel.Y + .4f, 10); c.Move(world);
        }
        critters.RemoveAll(c => Vector2.Distance(c.Pos, Near(c.Pos)) > 900);

        // Worms live 30 or more blocks below the surface
        int depth = (int)(p.Pos.Y / 16) - world.Surface[Math.Clamp((int)(p.Pos.X / 16), 0, World.W - 1)];
        if (depth >= 30 && worms.Count < 2 && rng.Next(400) == 0)
            worms.Add(new Worm(p.Pos + new Vector2(rng.Next(2) == 0 ? -360 : 360, 200)));
        foreach (var w in worms) {
            w.Update(world, Near(w.Seg[0]) + new Vector2(6, 15));
            if (w.Touches(p.Box)) Damage(18);
        }
        worms.RemoveAll(w => w.Hp <= 0 || Vector2.Distance(w.Seg[0], Near(w.Seg[0])) > 1100);

        p.Hurt--;
        foreach (var f in foes) {
            f.Hurt--;
            if (f.Ground && f.Hurt <= 0) { f.Vel = new(0, 0); if (rng.Next(40) == 0) f.Vel = new(Math.Sign(Near(f.Pos).X - f.Pos.X) * 2, -6); }
            f.Vel.Y = Math.Min(f.Vel.Y + .4f, 10); f.Move(world);
            if (f.Box.Intersects(p.Box)) Damage(12);
        }
        foes.RemoveAll(f => f.Hp <= 0 || Vector2.Distance(f.Pos, Near(f.Pos)) > 1200);
        if (boss != null) {   // two phases: hover, then dive; faster below half health
            int cycle = boss.Hp < 300 ? 150 : 260;
            Vector2 target = Near(boss.Pos) + (clock % cycle > cycle - 60 ? Vector2.Zero : new Vector2((float)Math.Sin(clock / 30.0) * 160, -110));
            boss.Vel = Vector2.Lerp(boss.Vel, (target - boss.Pos - new Vector2(26, 0)) * .04f, .08f);
            boss.Pos += boss.Vel;
            if (boss.Box.Intersects(p.Box)) Damage(25);
            if (boss.Hp <= 0 || !Night) boss = null;
        }
        } else { p.Hurt--; Contacts(); }
        if (p.Hp <= 0) Spawn();
        Window.Title = $"Lanterndeep | HP {p.Hp} | [{slot + 1}] {new[] { "Pickaxe", "Blade", "Soil " + inv[2], "Stone " + inv[3], "Torch " + inv[7], "Wood " + inv[4] }[slot]} | E inventory" + (boss != null ? $" | MOTH {boss.Hp}" : "");
        old = k;
    }
    void OpenChest() {
        int ember = rng.Next(3, 8), torch = rng.Next(2, 7);
        inv[6] += ember; inv[7] += torch; p.Hp = 100;
        note = $"chest  {ember} ember  {torch} torches  healed"; noteTime = 180; sMake.Play();
    }
    bool Craft(int i) {
        bool ok = i == 0 ? inv[4] >= 1 : i == 1 ? blade < 2 && inv[6] >= 8 : i == 2 ? pick < 2 && inv[6] >= 10 : armour < 1 && inv[6] >= 12;
        if (!ok) return false;
        if (i == 0) { inv[4]--; inv[7] += 4; }
        else if (i == 1) { inv[6] -= 8; blade = 2; }
        else if (i == 2) { inv[6] -= 10; pick = 2; }
        else { inv[6] -= 12; armour = 1; }
        sMake.Play(); return true;
    }
    void Damage(int n) { if (p.Hurt > 0) return; p.Hp -= n - armour * 4; sHurt.Play(); p.Hurt = 45; p.Vel.Y = -3; }

    protected override void Draw(GameTime time) {
        cam = p.Pos - new Vector2(320, 180);
        cam = new((int)Math.Clamp(cam.X, 0, World.W * 16 - 640), (int)cam.Y);
        GraphicsDevice.Clear(Night ? new Color(27, 24, 48) : new Color(231, 154, 139));
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, Matrix.CreateScale(2));
        int x0 = (int)cam.X / 16, y0 = (int)Math.Floor(cam.Y / 16);
        const int M = 10, LW = 41 + M * 2, LH = 24 + M * 2;
        var lit = new float[LW, LH];
        for (int a = 0; a < LW; a++) for (int b = 0; b < LH; b++) {
            int x = x0 - M + a, y = y0 - M + b;
            if (world.Get(x, y) == 7) lit[a, b] = 1;
            else if (y <= world.Surface[Math.Clamp(x, 0, World.W - 1)] && !world.Solid(x, y)) lit[a, b] = Night ? .35f : 1;
        }
        lit[Math.Clamp((int)(p.Pos.X / 16) - x0 + M, 0, LW - 1), Math.Clamp((int)(p.Pos.Y / 16) - y0 + M, 0, LH - 1)] = .9f;
        void Spread(int a, int b) {
            float fade = world.Solid(x0 - M + a, y0 - M + b) ? .22f : .09f, v = lit[a, b];
            if (a > 0) v = Math.Max(v, lit[a - 1, b] - fade);
            if (b > 0) v = Math.Max(v, lit[a, b - 1] - fade);
            if (a < LW - 1) v = Math.Max(v, lit[a + 1, b] - fade);
            if (b < LH - 1) v = Math.Max(v, lit[a, b + 1] - fade);
            lit[a, b] = v;
        }
        for (int pass = 0; pass < 2; pass++) {
            for (int a = 0; a < LW; a++) for (int b = 0; b < LH; b++) Spread(a, b);
            for (int a = LW - 1; a >= 0; a--) for (int b = LH - 1; b >= 0; b--) Spread(a, b);
        }
        for (int x = x0; x <= x0 + 40; x++)
            for (int y = y0; y <= y0 + 23; y++) {
                var r = new Rectangle(x * 16 - (int)cam.X, y * 16 - (int)cam.Y, 16, 16);
                int depth = y - world.Surface[Math.Clamp(x, 0, World.W - 1)];
                if (depth > 0) sb.Draw(dot, r, new Color(43, 32, 56));
                byte id = world.Get(x, y);
                if (id == 12) sb.Draw(dot, r, new Color(60, 140, 220) * .65f);
                else if (id != 0) sb.Draw(tiles[id], r, Color.White);
                if (id != 0 || depth > 0) sb.Draw(dot, r, Color.Black * (1 - lit[x - x0 + M, y - y0 + M]));
            }
        foreach (var o in Others())
            sb.Draw(hero, o - cam + new Vector2(-4, 0), null, new Color(150, 220, 255), 0, Vector2.Zero, new Vector2(2, 2), SpriteEffects.None, 0);
        foreach (var c in critters) sb.Draw(bun, c.Pos - cam, null, Color.White, 0, Vector2.Zero, 1, c.Vel.X > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        foreach (var w in worms)
            for (int i = w.Seg.Length - 1; i >= 0; i--) {
                int size = i == 0 ? 12 : 10;
                var at = w.Seg[i] - cam;
                sb.Draw(dot, new Rectangle((int)at.X - size / 2, (int)at.Y - size / 2, size, size), w.Hurt > 0 ? Color.Red : i == 0 ? new Color(201, 95, 123) : i % 2 == 0 ? new Color(141, 107, 184) : new Color(110, 82, 150));
            }
        if (golem != null) {
            var g = golem.Pos - cam;
            var amber = golem.Hurt > 0 ? Color.Red : new Color(255, 181, 71);
            foreach (var (dx, dy, wide, tall) in new[] { (8, 0, 24, 16), (0, 16, 40, 20), (4, 36, 12, 12), (24, 36, 12, 12) })
                sb.Draw(dot, new Rectangle((int)g.X + dx, (int)g.Y + dy, wide, tall), amber);
            sb.Draw(dot, new Rectangle((int)g.X + 13, (int)g.Y + 6, 5, 4), Color.Black);
            sb.Draw(dot, new Rectangle((int)g.X + 23, (int)g.Y + 6, 5, 4), Color.Black);
            foreach (var shard in golem.Shards) sb.Draw(dot, new Rectangle((int)(shard.pos.X - cam.X) - 3, (int)(shard.pos.Y - cam.Y) - 3, 6, 6), new Color(255, 230, 138));
        }
        foreach (var f in foes) sb.Draw(cap, f.Pos - cam, Color.White);
        sb.Draw(hero, p.Pos - cam + new Vector2(-4, 0), null, p.Hurt > 0 ? Color.Red : Color.White, 0, Vector2.Zero, new Vector2(2, 2), SpriteEffects.None, 0);
        if (swing > 10) sb.Draw(dot, new Rectangle((int)(p.Pos.X - cam.X) + (Mouse.GetState().X / 2 > p.Pos.X - cam.X ? 12 : -22), (int)(p.Pos.Y - cam.Y) + 14, 22, 3), Color.White);
        if (boss != null) sb.Draw(moth, new Rectangle((int)(boss.Pos.X - cam.X), (int)(boss.Pos.Y - cam.Y), 64, 32), Color.White);
        sb.Draw(dot, new Rectangle(8, 8, Math.Max(0, p.Hp), 6), Color.Red);
        Font.Draw(sb, dot, $"hp {Math.Max(0, p.Hp)}", 8, 16, Color.White, 1);
        if (noteTime > 0) Font.Draw(sb, dot, note, 8, 46, Color.White, 2);
        string[] names = { "pickaxe", "blade", "soil " + inv[2], "stone " + inv[3], "torch " + inv[7], "wood " + inv[4] };
        for (int i = 0; i < 6; i++) {
            sb.Draw(dot, new Rectangle(8 + i * 64, 24, 60, 16), i == slot ? new Color(120, 90, 40) : new Color(40, 34, 70));
            Font.Draw(sb, dot, names[i], 10 + i * 64, 29, Color.White, 1);
        }
        if (menu) {
            sb.Draw(dot, new Rectangle(120, 60, 400, 200), new Color(27, 24, 48) * .95f);
            Font.Draw(sb, dot, $"ember ore {inv[6]}     wood {inv[4]}", 136, 74, Color.White);
            string[] recipes = { "z  4 torches   1 wood", "x  better blade   8 ember", "c  better pickaxe   10 ember", "v  ember armour   12 ember", "b  call moth at night   6 ember", "n  colossus underground 15 ember" };
            bool[] can = { inv[4] >= 1, blade < 2 && inv[6] >= 8, pick < 2 && inv[6] >= 10, armour < 1 && inv[6] >= 12, Night && inv[6] >= 6, inv[6] >= 15 };
            for (int i = 0; i < recipes.Length; i++) Font.Draw(sb, dot, recipes[i], 136, 100 + i * 24, can[i] ? Color.Gold : Color.Gray);
        }
        sb.End();
    }
    static void Main(string[] a) {
        try { using var g = new Lantern(a); g.Run(); }
        catch (Exception e) { Console.WriteLine(e.Message); Environment.Exit(1); }
    }
}

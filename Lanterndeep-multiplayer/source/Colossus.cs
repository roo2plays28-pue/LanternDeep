using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

// Second boss: hovers, throws fans of amber shards, then charges.
class Colossus {
    public Vector2 Pos, Vel; public int Hp = 900, Hurt; int t;
    public readonly List<(Vector2 pos, Vector2 vel)> Shards = new();
    public Rectangle Box => new((int)Pos.X, (int)Pos.Y, 40, 48);
    public Colossus(Vector2 at) { Pos = at; }
    public bool Update(Rectangle player) {
        t++; Hurt--;
        bool angry = Hp < 450;
        var me = Pos + new Vector2(20, 24);
        var aim = new Vector2(player.Center.X, player.Center.Y) - me;
        var dir = aim == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(aim);
        int phase = t % 300;
        if (phase < 200) Vel = Vector2.Lerp(Vel, (aim + new Vector2(0, -90)) * .02f, .05f);
        else if (phase == 220) Vel = dir * (angry ? 8 : 6);
        else if (phase < 220) Vel *= .9f;
        Pos += Vel;
        if (phase < 200 && t % (angry ? 55 : 90) == 0)
            for (int i = -2; i <= 2; i++)
                Shards.Add((me, Vector2.Transform(dir, Matrix.CreateRotationZ(i * .25f)) * 3.5f));
        bool hit = Box.Intersects(player);
        for (int i = Shards.Count - 1; i >= 0; i--) {
            var s = (pos: Shards[i].pos + Shards[i].vel, vel: Shards[i].vel);
            Shards[i] = s;
            if (player.Contains((int)s.pos.X, (int)s.pos.Y)) { hit = true; Shards.RemoveAt(i); }
            else if (Vector2.Distance(s.pos, me) > 600) Shards.RemoveAt(i);
        }
        return hit;
    }
}

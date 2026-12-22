using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

// Burrowing worm: steers while inside blocks, falls in an arc through open air.
class Worm {
    public readonly Vector2[] Seg = new Vector2[14];
    public Vector2 Vel;
    public int Hp = 80, Hurt;
    public Worm(Vector2 at) { Array.Fill(Seg, at); }
    public void Update(World w, Vector2 target) {
        Hurt--;
        if (w.Solid((int)(Seg[0].X / 16), (int)(Seg[0].Y / 16))) {
            var want = target - Seg[0];
            if (want != Vector2.Zero) Vel += Vector2.Normalize(want) * .08f;
            if (Vel.Length() > 3) Vel = Vector2.Normalize(Vel) * 3;
        } else {
            Vel.Y = Math.Min(Vel.Y + .12f, 6);
        }
        Seg[0] += Vel;
        for (int i = 1; i < Seg.Length; i++) {      // each piece trails the one ahead
            var gap = Seg[i] - Seg[i - 1];
            if (gap.Length() > 8) Seg[i] = Seg[i - 1] + Vector2.Normalize(gap) * 8;
        }
    }
    public bool Touches(Rectangle r) {
        foreach (var s in Seg)
            if (r.Intersects(new Rectangle((int)s.X - 5, (int)s.Y - 5, 10, 10))) return true;
        return false;
    }
}

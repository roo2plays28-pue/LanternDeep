using System;

class World {
    public const int W = 500, H = 200, S = 16;
    public readonly byte[,] T = new byte[W, H];   // 0 air,1 turf,2 soil,3 stone,4 trunk,5 leaf,6 ember ore,7 torch
    public readonly int[] Surface = new int[W];
    public byte Get(int x, int y) => x < 0 || x >= W || y >= H ? (byte)3 : y < 0 ? (byte)0 : T[x, y];
    public bool Solid(int x, int y) { var t = Get(x, y); return t is 1 or 2 or 3 or 6 or 8 or 10 or 11; }
    public World(Random r) {
        for (int x = 0; x < W; x++) {
            int s = Surface[x] = (int)(60 + 9 * Math.Sin(x / 31.0) + 4 * Math.Sin(x / 9.0));
            for (int y = s; y < H; y++) T[x, y] = (byte)(y == s ? 1 : y < s + 8 ? 2 : 3);
        }
        for (int x = 0; x < W; x++)                       // desert west, snowfield east
            for (int y = Surface[x]; y < Surface[x] + 10; y++)
                if (x < 140) T[x, y] = 10; else if (x > 360) T[x, y] = 11;
        Worms(r, 260, 0, 75, 90);   // caves
        Worms(r, 450, 6, 70, 10);   // ore veins
        Chests(r);
        for (int n = 0; n < 70; n++) {                    // underground pools
            int cx = r.Next(5, W - 5), cy = r.Next(90, H - 5);
            for (int x = cx - 4; x <= cx + 4; x++)
                for (int y = cy - 2; y <= cy + 2; y++)
                    if (T[x, y] == 0) T[x, y] = 12;
        }
        for (int x = 5; x < W - 5; x += r.Next(5, 11)) {
            int s = Surface[x], h = r.Next(5, 10);
            if (T[x, s] != 1 && T[x, s] != 11) continue;
            for (int i = 1; i <= h; i++) T[x, s - i] = 4;
            for (int a = -2; a <= 2; a++)
                for (int b = -2; b <= 1; b++)
                    if (Math.Abs(a) + Math.Abs(b) < 4 && T[x + a, s - h + b] == 0) T[x + a, s - h + b] = 5;
        }
    }
    public void Flow(Random r, int cx, int cy) {          // simple water
        for (int y = Math.Min(H - 2, cy + 30); y >= Math.Max(1, cy - 30); y--)
            for (int x = Math.Max(1, cx - 45); x < Math.Min(W - 1, cx + 45); x++) {
                if (T[x, y] != 12) continue;
                int d = r.Next(2) * 2 - 1;
                if (T[x, y + 1] == 0) { T[x, y + 1] = 12; T[x, y] = 0; }
                else if (T[x + d, y] == 0 && (T[x + d, y + 1] == 0 || T[x, y - 1] == 12)) { T[x + d, y] = 12; T[x, y] = 0; }
            }
    }
    void Chests(Random r) {   // loot chests on cave floors
        for (int placed = 0, tries = 0; placed < 30 && tries < 20000; tries++) {
            int x = r.Next(2, W - 2), y = r.Next(75, H - 3);
            if (T[x, y] == 0 && Solid(x, y + 1)) { T[x, y] = 9; placed++; }
        }
    }
    void Worms(Random r, int count, byte tile, int top, int length) {
        for (int i = 0; i < count; i++) {
            int x = r.Next(W), y = r.Next(top, H - 3);
            for (int j = 0; j < length; j++) {
                for (int a = 0; a < 2; a++)
                    for (int b = 0; b < 2; b++)
                        if (x + a >= 0 && x + a < W && y + b >= 0 && y + b < H && T[x + a, y + b] != 0) T[x + a, y + b] = tile;
                x += r.Next(-1, 2); y += r.Next(-1, 2);
            }
        }
    }
}

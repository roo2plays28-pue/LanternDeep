using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

// Tiny 3x5 font, so no content pipeline is needed.
static class Font {
    const string Keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    static readonly int[] Bits = {
        0x2BED,0x6BAE,0x3923,0x6B6E,0x79A7,0x79A4,0x396B,0x5BED,0x7497,0x126A,0x5BAD,0x4927,0x5FED,
        0x6B6D,0x2B6A,0x6BA4,0x2B73,0x6BAD,0x388E,0x7492,0x5B6F,0x5B6A,0x5BFD,0x5AAD,0x5A92,0x72A7,
        0x7B6F,0x2C97,0x62A7,0x628E,0x5BC9,0x798E,0x39EF,0x72A4,0x7BEF,0x7BCE };
    public static void Draw(SpriteBatch sb, Texture2D dot, string text, int x, int y, Color c, int size = 2) {
        foreach (char ch in text.ToUpperInvariant()) {
            int i = Keys.IndexOf(ch);
            if (i >= 0)
                for (int b = 0; b < 15; b++)
                    if ((Bits[i] & (1 << (14 - b))) != 0)
                        sb.Draw(dot, new Rectangle(x + b % 3 * size, y + b / 3 * size, size, size), c);
            x += 4 * size;
        }
    }
}

static class Save {
    static string File_ => Path.Combine(AppContext.BaseDirectory, "world.sav");
    public static void Write(World w, int[] inv, int pick, int blade, int armour) {
        using var b = new BinaryWriter(File.Create(File_));
        for (int x = 0; x < World.W; x++) {
            b.Write(w.Surface[x]);
            for (int y = 0; y < World.H; y++) b.Write(w.T[x, y]);
        }
        foreach (int n in inv) b.Write(n);
        b.Write(pick); b.Write(blade); b.Write(armour);
    }
    public static bool Read(World w, int[] inv, ref int pick, ref int blade, ref int armour) {
        if (!File.Exists(File_)) return false;
        try {
            using var b = new BinaryReader(File.OpenRead(File_));
            for (int x = 0; x < World.W; x++) {
                w.Surface[x] = b.ReadInt32();
                for (int y = 0; y < World.H; y++) w.T[x, y] = b.ReadByte();
            }
            for (int i = 0; i < inv.Length; i++) inv[i] = b.ReadInt32();
            pick = b.ReadInt32(); blade = b.ReadInt32(); armour = b.ReadInt32();
            return true;
        } catch (IOException) { return false; }
    }
}

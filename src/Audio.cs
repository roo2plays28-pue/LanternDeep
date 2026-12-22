using System;
using Microsoft.Xna.Framework.Audio;

// All sound is synthesised here; the tunes are original.
static class Audio {
    const int Rate = 22050;
    static readonly Random R = new(7);
    static SoundEffect Make(float[] d) {
        var b = new byte[d.Length * 2];
        for (int i = 0; i < d.Length; i++) {
            short v = (short)(Math.Clamp(d[i], -1, 1) * 30000);
            b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8);
        }
        return new SoundEffect(b, Rate, AudioChannels.Mono);
    }
    static void Add(float[] d, int start, double seconds, double from, double to, float vol, float noise = 0) {
        int n = (int)(seconds * Rate); double phase = 0; float low = 0;
        for (int i = 0; i < n && start + i < d.Length; i++) {
            double k = i / (double)n;
            phase += (from + (to - from) * k) / Rate;
            low += ((float)R.NextDouble() * 2 - 1 - low) * .35f;
            float tone = (float)(Math.Abs(phase % 1 * 4 - 2) - 1);   // soft triangle wave
            d[start + i] += (tone * (1 - noise) + low * noise * 2) * vol * (float)((1 - k) * Math.Min(1, i / 80.0));
        }
    }
    public static SoundEffect Fx(double seconds, double from, double to, float noise) {
        var d = new float[(int)(seconds * Rate)];
        Add(d, 0, seconds, from, to, .35f, noise);
        return Make(d);
    }
    // root pitch, beat length, chord offsets per bar, melody steps (-99 is a rest), drum level
    public static SoundEffectInstance Track(double root, double beat, int[] bars, int[] tune, float drums) {
        int step = (int)(beat * Rate);
        var d = new float[step * tune.Length];
        for (int i = 0; i < tune.Length; i++) {
            int bar = bars[i / 8 % bars.Length];
            if (tune[i] > -99) Add(d, i * step, beat * 1.8, root * Math.Pow(2, tune[i] / 12.0), root * Math.Pow(2, tune[i] / 12.0), .16f);
            if (i % 4 == 0) Add(d, i * step, beat * 4, root / 4 * Math.Pow(2, bar / 12.0), root / 4 * Math.Pow(2, bar / 12.0), .2f);
            Add(d, i * step, beat * 2, root / 2 * Math.Pow(2, (bar + (i % 2 == 0 ? 7 : 12)) / 12.0), root / 2 * Math.Pow(2, (bar + (i % 2 == 0 ? 7 : 12)) / 12.0), .05f);
            if (drums > 0 && i % 4 == 0) Add(d, i * step, .12, 120, 40, drums);
            if (drums > 0 && i % 2 == 1) Add(d, i * step, .05, 0, 0, drums * .3f, 1);
        }
        var song = Make(d).CreateInstance(); song.IsLooped = true; return song;
    }
    public static SoundEffectInstance[] Songs() {
        const int _ = -99;
        return new[] {
            Track(262, .22, new[]{0,5,7,0}, new[]{0,_,4,7,9,7,4,_, 5,_,9,12,14,12,9,_, 7,11,14,_,16,14,11,7, 12,_,7,4,2,4,0,_}, .12f),
            Track(220, .34, new[]{0,-4,3,-2}, new[]{12,_,_,7,_,_,3,_, 8,_,_,12,_,10,_,_, 15,_,14,_,10,_,_,_, 14,_,_,10,_,5,_,_}, 0),
            Track(196, .42, new[]{0,1,-2,0}, new[]{0,_,_,_,7,_,_,_, 8,_,_,1,_,_,_,_, 5,_,_,_,_,10,_,_, 7,_,_,_,_,_,_,_}, 0),
            Track(220, .14, new[]{0,0,-4,-2}, new[]{0,12,0,3,0,12,7,3, 0,12,0,3,8,7,3,2, -4,8,-4,0,-4,8,3,0, -2,10,-2,2,5,10,14,17}, .3f) };
    }
}

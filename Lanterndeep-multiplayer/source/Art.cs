using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

// Original pixel art, written as text so you can edit it.
static class Art {
    static readonly Dictionary<char, Color> P = new() {
        ['k']=new(27,24,48), ['o']=new(255,181,71), ['y']=new(255,230,138), ['s']=new(242,199,165),
        ['t']=new(63,167,160), ['d']=new(122,79,94), ['D']=new(96,61,78), ['g']=new(95,181,138),
        ['r']=new(86,90,125), ['R']=new(68,70,102), ['w']=new(176,122,85), ['W']=new(138,92,66),
        ['l']=new(47,127,120), ['p']=new(201,95,123), ['c']=new(232,213,196), ['m']=new(141,107,184) };
    public static Texture2D Make(GraphicsDevice gd, params string[] rows) {
        var t = new Texture2D(gd, rows[0].Length, rows.Length);
        var px = new Color[t.Width * t.Height];
        for (int y = 0; y < t.Height; y++)
            for (int x = 0; x < t.Width; x++)
                px[y * t.Width + x] = P.TryGetValue(rows[y][x], out var c) ? c : Color.Transparent;
        t.SetData(px);
        return t;
    }
    public static Texture2D[] Tiles(GraphicsDevice gd) => new[] {
        null,
        Make(gd,"gggggggg","gdggdgdg","ddddddDd","dDdddddd","ddddDddd","dddddddd","dDdddDdd","dddddddd"),
        Make(gd,"dddddddd","dDdddddd","ddddDddd","dddddddd","ddDddddD","dddddddd","dddddDdd","dDdddddd"),
        Make(gd,"rrrrrrrr","rRRrrrrr","rrrrrrRr","rrrrrrrr","rrrRRrrr","rrrrrrrr","rRrrrrRr","RRRRRRRR"),
        Make(gd,"..wWww..","..wwwW..","..wWww..","..wwww..","..Wwww..","..wwWw..","..wwww..","..wWww.."),
        Make(gd,"..llll..",".llgllll","llllllgl","lgllllll","llllglll","llllllll",".llgllll","..llll.."),
        Make(gd,"rrrrrrrr","rooRrrrr","royrrrrr","rrrrroor","rrrrroyr","rroorrrr","rroyrrrr","RRRRRRRR"),
        Make(gd,"........","...yy...","..yooy..","..yooy..","...yy...","...WW...","...WW...","...WW..."),
        Make(gd,"wwwwwwww","wwwwwwww","WWWWWWWW","wwwwwwww","wwwwwwww","WWWWWWWW","wwwwwwww","WWWWWWWW"),
        Make(gd,"........",".wwwwww.","wwwwwwww","kkkyykkk","wwwyywww","wWWWWWWw","wwwwwwww","WWWWWWWW"),
        Make(gd,"yyyyyyyy","yyycyyyy","yyyyyyoy","yoyyyyyy","yyyyyyyy","yyyycyyy","yyoyyyyy","yyyyyyyy"),
        Make(gd,"cccccccc","cccccccc","ccmccccc","cccccccc","cccccmcc","cccccccc","cmcccccc","cccccccc") };
}

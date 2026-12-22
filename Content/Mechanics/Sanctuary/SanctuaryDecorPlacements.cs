using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

internal static class SanctuaryDecorPlacements
{
    // One entry per column. Values are the actual walkable surfaces in the art.
    internal static readonly int[] West={18,19,19,20,20,21,22,22,23,24,24,25,26,27,28,29,30,31};
    internal static readonly int[] East={31,30,29,28,27,26,25,24,23,22,21,20,19,19};
    internal static bool IsStone(int x,int y)
    {
        if(y>=31)return true;
        if(x<26)return y==18;
        if(x<44)return y==West[x-26];
        if(x>=69&&x<83)return y==East[x-69];
        if(x>=83)return y==(x<94?19:x<96?20:21);
        return false;
    }
    internal static readonly List<Vector2> Lights=new();
    internal static readonly List<Vector2> CrossLights=new();
    internal readonly record struct Frame(ushort Art,ushort Stone,short U,short V);
    internal static readonly Dictionary<Point,Frame> Landings=new();
    private static ushort Id(string name)=>(ushort)ModContent.GetInstance<SanctuarySceneArt>().Mod.Find<ModTile>(name).Type;
    private static bool gateOpen;
    // x inclusive, y surface, width. Heights measured from the floating ledges in the wing sprites.
    internal static readonly (int X,int Y,int Width)[] Ledges={
        (396,199,7),(399,207,6),(396,212,6),(399,217,6),(399,221,6),(396,227,6),
        (526,214,8),(532,217,6),(527,224,6),(532,230,6),(526,237,7)
    };
    internal static bool Landing(int x,int y)
    {
        if(y==181 || (x>=463 && x<477 && (y==219||y==241)))return true;
        
        if(x>=525 && x<540 && (y==209||y==219))return true;
        int u=x-413;
        if(u>=26 && u<44 && y==188+West[u-26] && y<219)return true;
        if(u>=69 && u<83 && y==188+East[u-69] && y<219)return true;
        foreach(var ledge in Ledges)
            if(y==ledge.Y&&x>=ledge.X&&x<ledge.X+ledge.Width)return true;
        return false;
    }
    private static bool Solid(int x,int y)
    {
        if(x<413)return ((x<394||x>=406)&&(y==206||y==219))||y>=241;
        if(x>=525)return y==209||y==219||y>=241;
        if(y<188)return y==181;
        if(y<226)
        {
            if(y>219&&x>=463&&x<477)return false;
            return IsStone(x-413,y-188);
        }
        if(y>=241)return y==241||y>=257||x<451||x>=487;
        return false;
    }
    // A slope's name indicates the SOLID side. Connect each higher tile to
    // its lower neighbour. Keep level treads and both gallery ends flat.
    internal static SlopeType StairSlope(int x,int y)
    {
        int u=x-SanctuaryLayout.Nave.Left;
        int row=y-SanctuaryLayout.Nave.Top;
        if(row>=31)return SlopeType.Solid;
        int west=u-26,east=u-69;
        if(west>=0 && west+1<West.Length && row==West[west] && West[west+1]==row+1)
            return SlopeType.SlopeDownLeft;
        if(east>0 && east<East.Length && row==East[east] && East[east-1]==row+1)
            return SlopeType.SlopeDownRight;
        return SlopeType.Solid;
    }
    private static void Put(int x,int y,Frame f,bool landing,bool solid)
    {
        Tile t=Main.tile[x,y];
        t.ClearTile();
        t.TileType=landing?(ushort)Terraria.ID.TileID.Platforms:solid?f.Stone:f.Art;
        t.TileFrameX=landing?(short)0:f.U;
        t.TileFrameY=landing?(short)0:f.V;
        t.HasTile=true;
        if(landing)t.Slope=StairSlope(x,y);
    }
    private static void Stamp(string name,int x0,int y0,int width,int height,string mask)
    {
        ushort art=Id("AzureBay"+name),stone=Id("AzureBay"+name+"Stone");
        for(int v=0;v<height;v++)
        for(int u=0;u<width;u++)
        {
            if(mask.Length!=0 && mask[v*width+u]!='1')continue;
            int x=x0+u,y=y0+v;
            Frame f=new(art,stone,(short)(u*16),(short)(v*16));
            bool pass=Landing(x,y);
            if(pass)Landings.Add(new Point(x,y),f);
            Put(x,y,f,pass&&y!=181,y==181||Solid(x,y));
        }
    }
    internal static void SetGate(bool open)
    {
        if(gateOpen==open)return;
        for(int x=SanctuaryLayout.HighSanctum.Left;x<SanctuaryLayout.HighSanctum.Right;x++)
        {
            if(!Landings.TryGetValue(new Point(x,181),out var f))return;
            Put(x,181,f,open,!open);
        }
        gateOpen=open;
    }
    internal static void Build()
    {
        Lights.Clear();CrossLights.Clear();Landings.Clear();gateOpen=false;
        var r=SanctuaryLayout.Nave;
        foreach(var b in SanctuaryDecorCatalog.Bays)
            Stamp(b.Name,r.X+b.X,r.Y+b.Y,b.Width,b.Height,b.Mask);
        foreach(var b in SanctuaryArcades.Parts)
            Stamp(b.Name,b.X,b.Y,b.Width,b.Height,string.Empty);
        foreach(Point p in new Point[]{new(351,200),new(382,199),new(357,215),new(380,216),
            new(351,236),new(367,234),new(566,204),new(594,215),new(568,235),new(476,253),
            new(461,253),new(470,251),new(469,171),new(440,237),new(503,237)})
            Lights.Add(new Vector2(p.X*16,p.Y*16));
        foreach(Point p in new Point[]{new(7,14),new(21,29),new(30,16),new(38,23),new(45,25),new(69,25),new(77,23),new(80,15),new(101,25),new(105,18)})
            Lights.Add(new Vector2((r.X+p.X)*16,(r.Y+p.Y)*16));
        foreach(Point p in new Point[]{new(32,9),new(42,8),new(73,8),new(105,14)})
            CrossLights.Add(new Vector2((r.X+p.X)*16,(r.Y+p.Y)*16));
    }
}

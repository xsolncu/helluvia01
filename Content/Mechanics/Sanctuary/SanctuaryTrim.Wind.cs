#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryTrim
{
    private const float FlagTravel=4.5f, SwagTravel=2.8f;
    private const int Padding=2;
    // World pixels, aligned to the same grid as the cut-outs in the bays.
    private readonly record struct Cloth(string Sprite,int X,int Y,bool Flag);
    private static readonly Cloth[] Hangings={
        new("Dawn", 7090, 3102, true),
        new("Exaltation", 7240, 3072, true),
        new("Dusk", 7736, 3072, true),
        new("Mercy", 6988, 3294, true),
        new("Vigil", 7936, 3314, true),
        new("Library", 6838, 3094, false),
        new("Apothecary", 6890, 3314, false),
        new("Matins", 7136, 2720, true),
        new("Vespers", 7854, 2720, true),
        new("Sun", 7318, 2690, true),
        new("Moon", 7682, 2690, true),
        new("Standard", 9214, 3106, true),
        new("Steel", 9004, 3394, true),
        new("Bronze", 9184, 3394, true),
        new("Council", 8912, 3088, false),
        new("ArsenalWest", 8966, 3374, false),
        new("ArsenalEast", 9162, 3374, false),
        new("Oath", 8906, 3608, true),
        new("Valour", 9308, 3608, true),
        new("Evening", 5456, 3148, true),
        new("Morning", 5916, 3110, true),
        new("Bedside", 5622, 3106, false),
        new("Lotus", 5530, 3552, false),
        new("Lily", 6150, 3552, false),
        new("CrossWest", 7296, 3692, true),
        new("CrossEast", 7702, 3692, true),
        new("Pearl", 6902, 3688, false),
        new("Shell", 7962, 3688, false),
        new("WestKnot", 7062, 3698, false),
        new("EastKnot", 7892, 3698, false),
        new("WestLoop", 7412, 3708, false),
        new("EastLoop", 7552, 3708, false),
        new("Ribbon86", 6694, 3688, true),
        new("Ribbon1682", 8290, 3688, true),
        new("Ribbon814", 7422, 3744, true),
        new("Ribbon986", 7594, 3744, true),
    };

    // Flower clusters embedded in the masonry. Coordinates and drop lengths
    // are in tiles, ending before the next landing. Trim uses its own anchors.
    private static readonly (float X,float Y,float Fall)[] Blossoms={
        (425.1f,169.7f,8),(434.1f,168.4f,7),(505.0f,168.6f,7),(512.8f,170.0f,8),
        (433.8f,181.4f,5),
        (502.0f,181.9f,5),
        (343.6f,193.4f,9),(360.6f,193.0f,7),(375.7f,193.2f,9),
        (393.1f,192.8f,8),(398.6f,194.9f,5),(336.0f,207.0f,9),
        (365.6f,206.9f,9),(391.4f,219.6f,9),(336.6f,221.9f,11),
        (423.7f,192.2f,9),(512.9f,191.5f,9),
        (425.9f,206.0f,7),(435.8f,206.5f,8),
        (484.2f,221.9f,5),(538.8f,194.9f,9),(548.9f,196.5f,8),(594.4f,194.9f,9),
        (601.5f,210.3f,7),(536.7f,210.7f,7),(602.0f,219.8f,9),(545.8f,220.9f,10),
        (417.6f,228.6f,9),(427.7f,228.4f,8),(451.1f,229.1f,8),
        (487.6f,229.1f,9),(511.4f,228.4f,9),(520.7f,229.1f,7),
        (433.6f,242.4f,10),(505.0f,243.2f,10),(457.5f,257.4f,8),(481.9f,257.6f,8),
        (343.9f,240.4f,6),(364.6f,242.0f,6),(592.0f,242.1f,6)
    };
    private readonly Asset<Texture2D>?[] clothArt=new Asset<Texture2D>?[Hangings.Length];
    private Asset<Texture2D>? petal,leaf;

    private void LoadWind()
    {
        static Asset<Texture2D> Art(string name)=>ModContent.Request<Texture2D>(
            SanctuaryMaterialArt.AssetRoot+name,AssetRequestMode.ImmediateLoad);
        for(int i=0;i<Hangings.Length;i++)
            clothArt[i]=Art("Fabric/"+Hangings[i].Sprite);
        petal=Art("Petal");
        leaf=Art("Leaf");
    }

    private void UnloadWind()
    {
        Array.Clear(clothArt,0,clothArt.Length);
        petal=leaf=null;
    }

    private static bool OnScreen(Vector2 p,int w,int h)=>
        p.X+w>=-100 && p.X<Main.screenWidth+100 && p.Y+h>=-100 && p.Y<Main.screenHeight+100;

    private static float Breeze(Vector2 world,float time)
    {
        float phase=world.X*.0037f+world.Y*.0019f;
        return .72f*MathF.Sin(time*1.83f-phase)+.28f*MathF.Sin(time*3.1f+phase*.7f);
    }

    private void DrawCloth(SpriteBatch sb,float time,bool moving)
    {
        for(int i=0;i<Hangings.Length;i++)
        {
            var c=Hangings[i];
            var tex=clothArt[i]!.Value;
            Vector2 anchor=new(c.X,c.Y);
            if(!OnScreen(anchor-Main.screenPosition,tex.Width,tex.Height))continue;
            if(moving)Wave(sb,tex,anchor,c.Flag,time);
            else sb.Draw(tex,anchor-Main.screenPosition-new Vector2(Padding),Color.White);
        }
    }

    // Linear sampling only on moving fabric. Transparent gutters keep both
    // silhouette edges inside each quad throughout fractional translations.
    private static void Wave(SpriteBatch sb,Texture2D tex,Vector2 anchor,bool flag,float time)
    {
        Vector2 p=anchor-Main.screenPosition-new Vector2(Padding);
        if(!OnScreen(p,tex.Width,tex.Height))return;
        int length=(flag?tex.Height:tex.Width)-2*Padding;
        float amplitude=flag?Math.Min(FlagTravel,length*.029f):Math.Min(SwagTravel,length*.022f);
        float phase=time*1.52f-anchor.X*.006f-anchor.Y*.003f;
        float slow=.24f*Breeze(anchor,time*.54f);
        for(int i=0;i<length;i++)
        {
            float u=(float)i/(length-1);
            float weight=flag?u*u:MathF.Sin(MathHelper.Pi*u);
            float offset=amplitude*weight*(slow+.76f*MathF.Sin(phase-1.85f*u));
            int v=i+Padding;
            Rectangle src=flag?new Rectangle(0,v,tex.Width,1):new Rectangle(v,0,1,tex.Height);
            Vector2 shift=flag?new Vector2(offset,v):new Vector2(v,offset);
            sb.Draw(tex,p+shift,src,Color.White);
        }
    }

    private void DrawLeaves(SpriteBatch sb,float time)
    {
        foreach(var b in Blossoms)
            Shed(sb,new Vector2(b.X,b.Y)*16,b.Fall*16,time);
        foreach(var p in Pieces)
        {
            int dx=p.Name switch {
                "Ivy"=>116,"Buttress"=>20,"Post"=>28,"ShortPost"=>24,"TallPost"=>34,"Pier"=>34,_=>0
            };
            if(dx!=0)Shed(sb,new Vector2(p.X*16+dx,p.Y*16+24),108,time);
        }
    }

    // Derive a cycle per flower, independent of the camera or gameplay RNG.
    private void Shed(SpriteBatch sb,Vector2 anchor,float fall,float time)
    {
        Vector2 p=anchor-Main.screenPosition;
        if(!OnScreen(p,0,(int)fall))return;
        float seed=anchor.X*.071f+anchor.Y*.047f;
        float period=9f+2.7f*MathF.Sin(seed);
        float clock=time+period*(.5f+.5f*MathF.Sin(seed*3.13f));
        float cycle=MathF.Floor(clock/period);
        float phase=seed+cycle*2.4f;
        float u=(clock-cycle*period)/(3.6f+.66f*MathF.Sin(phase));
        if(u>=1f)return;
        bool green=MathF.Cos(phase)>.35f;
        float swing=phase+u*10f;
        float x=6f*MathF.Sin(phase)+13f*MathF.Sin(swing)*Math.Min(1f,4f*u)+u*(27f*MathF.Cos(phase)+12f*Breeze(anchor,time));
        float y=fall*u+3f*MathF.Sin(2f*swing);
        float alpha=MathHelper.Clamp(Math.Min(u*9f,(1f-u)*5f),0f,1f);
        var tex=(green?leaf:petal)!.Value;
        Vector2 scale=new(.77f,.3f+.48f*MathF.Abs(MathF.Sin(swing)));
        sb.Draw(tex,p+new Vector2(MathF.Round(x),MathF.Round(y)),null,Color.White*alpha,
            .94f*MathF.Sin(swing)+phase,new Vector2(tex.Width,tex.Height)*.5f,scale,SpriteEffects.None,0f);
    }
}

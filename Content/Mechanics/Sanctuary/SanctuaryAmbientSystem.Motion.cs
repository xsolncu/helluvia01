#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryAmbientSystem
{
    private static Asset<Texture2D>? plume;
    private static readonly Vector2 Moon=At(382.25f,197.7f);
    private static readonly Vector2 ArchiveGlobe=At(356.1f,213.8f);
    private static readonly Vector2 Orrery=At(470,170.5f);
    private static readonly Vector2 Seal=At(570.25f,239.7f);
    private static readonly Vector2 Sun=At(570.25f,228.1f);
    private static readonly Vector2 Table=At(563.2f,205.45f);
    private static readonly Vector2 Relic=At(513.4f,213.7f);
    private static readonly Vector2 Altar=At(SanctuaryLayout.Axis,212.4f);
    private static readonly Vector2[] Drifts={
        At(343,196),At(384,195),At(426,171),At(508,171),At(451,197),At(487,197),
        At(432,232),At(498,232),At(462,246),At(478,246),At(590,198)
    };
    public override void Load()
    {
        if(!Main.dedServ)
            plume=ModContent.Request<Texture2D>(SanctuaryMaterialArt.AssetRoot+"Plume",AssetRequestMode.ImmediateLoad);
    }
    public override void Unload()=>plume=null;

    private static void DrawRoomMotion(SpriteBatch sb,float t)
    {
        // A passing player displaces the motes and brings the nearest model to life.
        Orbit(sb,Moon,t,54,49,.24f,6,Azure);
        Orbit(sb,ArchiveGlobe,t,58,22,-.42f,9,Honey);
        Orbit(sb,Orrery,t,124,39,.33f,12,Honey);
        Orbit(sb,Orrery,-t*.77f,108,49,-.40f,7,Azure);
        Orbit(sb,Relic,t,36,33,0,6,Azure);
        Orbit(sb,Table,t,58,12,0,7,Honey);
        Orbit(sb,At(434.2f,200),-t,28,21,.11f,5,Azure);
        Orbit(sb,At(470,251),t,66,79,0,12,Azure);
        Orbit(sb,Sun,-t*.6f,55,49,0,7,Honey);
        if(Visible(Altar))DrawOffering(sb,t);
        if(Visible(Seal))
        {
            float near=Near(Seal,275);
            for(int i=0;i<3;i++)
            {
                float u=Unit(t*.42f+i/3f);
                Ring(sb,Seal,EffectDrawing.SoftShockwaveRing,46+284*u,0,
                    (.24f+.61f*near)*MathF.Sin(u*MathHelper.Pi),new Vector2(1,.17f));
            }
            Haze(sb,Sun,48,212,Honey,.16f+.33f*near);
            for(int i=0;i<19;i++)
            {
                float u=Unit(i*.618f+t*.21f);
                Vector2 p=Seal+new Vector2(96*MathF.Sin(i*2.39f)*(1-u),-u*186);
                Haze(sb,p,5,11,i%2==0?Azure:Honey,MathF.Sin(u*MathHelper.Pi)*(.58f+.4f*near));
            }
        }
        // A moving reflection on the blade racks, staggered rather than in unison.
        for(int i=0;i<7;i++)
        {
            Vector2 p=At(549.8f+i*1.08f,214.6f+MathF.Abs(i-3)*.23f);
            if(!Visible(p))continue;
            float f=Unit(t*.215f-i*.052f);
            if(f>.14f)continue;
            float pulse=MathF.Sin(f*MathHelper.Pi/.14f);
            p.Y+=f*120;
            Diamond(sb,p,-.24f,15,2,pulse);
            Diamond(sb,p,1.33f,10,2,pulse);
        }
        foreach(var start in Drifts)if(Visible(start,140))DrawPlume(sb,start,t);
        DrawFootfall(sb,t);
    }

    private static void Orbit(SpriteBatch sb,Vector2 origin,float t,float rx,float ry,float tilt,int count,Color c)
    {
        if(!Visible(origin,rx))return;
        float near=Near(origin,200);
        float cs=MathF.Cos(tilt),sn=MathF.Sin(tilt);
        for(int i=0;i<count;i++)
        {
            float angle=t*(.51f+.12f*(i%3))+i*2.39996f+origin.X*.033f;
            float x=rx*MathF.Cos(angle),y=ry*MathF.Sin(angle);
            Vector2 p=origin+new Vector2(x*cs-y*sn,x*sn+y*cs)*(1+near*.14f);
            float light=(.62f+.32f*MathF.Sin(i*7+t*2.3f))*(.77f+.23f*near);
            Bloom(sb,p,c,12,light*.51f);
            Haze(sb,p,4+i%3,5,c,light);
            if(i%3==0)Diamond(sb,p,MathHelper.PiOver2,11,2,light);
        }
    }

    private static void DrawOffering(SpriteBatch sb,float t)
    {
        float near=Near(Altar,224);
        // A blue edge stays legible even against the almost white flame.
        var b=EffectDrawing.SoftSharpDiamond;
        for(int i=0;i<59;i++)
        {
            float a=i*2.39996f;
            float u=Unit(.618034f*i+t*(.36f+.13f*MathF.Sin(a)));
            float range=47+28*MathF.Sin(a*4)+u*19;
            float spin=a+u*(2.5f+near*.55f);
            Vector2 p=Altar+new Vector2(MathF.Cos(spin)*range,-u*(79+29*MathF.Cos(a)) + MathF.Sin(spin)*9);
            float f=MathF.Sin(u*MathHelper.Pi);
            float rot=MathHelper.PiOver2-.6f*MathF.Sin(spin);
            sb.Draw(b,p-Main.screenPosition,null,new Color(28,139,227)*(.83f*f),rot,b.Size()*.5f,
                new Vector2((8+i%6)/(float)b.Width,4.2f/b.Height),SpriteEffects.None,0);
            Streak(sb,p,i%5==0?Honey:Pearl,rot,6+i%4,2.1f,f);
            if(i%4==0)Bloom(sb,p,Azure,14,f*.38f);
        }
        for(int i=0;i<3;i++)
        {
            float u=Unit(t*.49f+i/3f);
            Ring(sb,Altar-new Vector2(0,8+u*61),EffectDrawing.SoftShockwaveRing,45+116*u,0,
                (.31f+.46f*near)*MathF.Sin(u*MathHelper.Pi),new Vector2(1,.15f));
        }
    }

    private static void DrawPlume(SpriteBatch sb,Vector2 start,float t)
    {
        if(plume==null)return;
        float seed=start.X*.024f;
        float u=Unit(seed+t*.091f);
        float sw=MathF.Sin(seed+t*1.5f);
        Vector2 p=start+new Vector2(48*sw,116*u);
        float near=Near(p,128);
        p+=new Vector2(near*PlayerWind()*2,-near*22);
        var f=plume.Value;
        sb.Draw(f,p-Main.screenPosition,null,Color.White*(.75f*MathF.Sin(MathHelper.Pi*u)),
            sw*.75f+t*.29f,f.Size()*.5f,new Vector2(.44f,.24f+.23f*MathF.Abs(sw)),SpriteEffects.None,0);
    }

    private static void DrawFootfall(SpriteBatch sb,float t)
    {
        var player=Main.LocalPlayer;
        if(!player.active||player.dead||player.velocity.Y!=0 || MathF.Abs(player.velocity.X)<1)return;
        Vector2 feet=player.Bottom;
        if(!Air(feet-Vector2.UnitY*2))return;
        bool water=feet.X>340*16 && feet.X<396*16 && MathF.Abs(feet.Y-241*16)<4;
        for(int i=0;i<8;i++)
        {
            float u=Unit(i*.618034f+t*2.6f);
            Vector2 p=feet-new Vector2(player.velocity.X*u*6,MathF.Sin(u*MathHelper.Pi)*(4+i*1.8f));
            Haze(sb,p,5,5,water?Azure:Pearl,(1-u)*.84f);
        }
        if(water)
        {
            float u=Unit(t*2.2f);
            Ring(sb,feet-new Vector2(player.velocity.X*u*8,0),EffectDrawing.SoftShockwaveRing,
                12+66*u,0,(1-u)*.68f,new Vector2(1,.17f));
        }
    }
}

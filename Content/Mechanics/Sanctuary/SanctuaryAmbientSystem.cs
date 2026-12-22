using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryAmbientSystem : ModSystem
{
    // Tunable visual values; white core, azure edges, no violet tint.
    internal static bool Enabled=true;
    private const float ViewMargin=300f;
    private const float AltarBloom=0.11f;
    private const int MotesPerRoom=56;
    private static readonly Color Azure=EffectDrawing.AzureAmbushPalette.Default.SeraphAzure;
    private static readonly Color Pearl=EffectDrawing.AzureAmbushPalette.Default.PureWhite;
    private static readonly Color Blue=EffectDrawing.AzureAmbushPalette.Default.SanctumBlue;

    public override void PostUpdateWorld()
    {
        if(Main.dedServ||!SubworldSystem.IsActive<SanctuarySubworld>())return;
        foreach(Vector2 p in SanctuarySceneArt.LightAnchors)
            if(Visible(p)) Lighting.AddLight(p,.65f,.85f,1f);
        Vector2 altar=new(SanctuaryLayout.Axis*16,211*16);
        if(Visible(altar))Lighting.AddLight(altar,1f,1f,1f);
    }

    public override void PostDrawTiles()
    {
        if(Main.dedServ||!Enabled||!SubworldSystem.IsActive<SanctuarySubworld>())return;
        SpriteBatch sb=Main.spriteBatch;float time=Main.GlobalTimeWrappedHourly;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,Main.Rasterizer,null,Main.GameViewMatrix.TransformationMatrix);
        foreach(Rectangle shaft in SanctuaryLayout.Shafts)
        {
            float x=shaft.Center.X*16f;
            Vector2 middle=new(x,(shaft.Top+shaft.Bottom)*8f);
            if(!Visible(middle,shaft.Height*8))continue;
            if(shaft.Center.X!=SanctuaryLayout.Axis)Beam(sb,middle,shaft.Height*16,60,Azure,.32f);
            for(int k=0;k<8;k++)
            {
                float phase=(k/8f+time*.18f)%1f;
                Vector2 spark=new(x+MathF.Sin(k*3.1f+time)*22,(shaft.Bottom-phase*shaft.Height)*16);
                Bloom(sb,spark,Azure,14,.32f);
                Diamond(sb,spark,MathHelper.PiOver2,10,2,.56f);
            }
            foreach(var pair in SanctuaryDecorPlacements.Landings)
            {
                var cell=pair.Key;
                if(cell.X!=shaft.Center.X || (cell.Y!=shaft.Top && cell.Y!=219 && cell.Y!=241 && cell.Y!=207 && cell.Y!=217))continue;
                Vector2 landing=new(x,cell.Y*16);
                bool closed=cell.Y==SanctuaryLayout.Upper && Main.tile[cell.X,cell.Y].TileType!=Terraria.ID.TileID.Platforms;
                Color hue=closed?new Color(255,176,85):Azure;
                Bloom(sb,landing,hue,82,.35f);
                Ring(sb,landing,EffectDrawing.SoftShockwaveRing,102+4*MathF.Sin(time*2),0,.68f,new Vector2(1,.17f));
            }
        }
        DrawSources(sb,time);
        foreach(Vector2 joint in Joints)
        {
            if(!Visible(joint))continue;
            Bloom(sb,joint,Azure,228,.19f);
            Haze(sb,joint,78,265,Azure,.15f);
        }
        foreach(Vector2 cross in SanctuarySceneArt.CrossAnchors)
        {
            if(!Visible(cross)||!Air(cross))continue;
            Bloom(sb,cross,Azure,210,.26f);
            Bloom(sb,cross,Pearl,80,.22f);
            Beam(sb,cross,280,42,Azure,.14f);
        }
        foreach(var room in SanctuaryLayout.Rooms)
            DrawMotes(sb,room,time);
        Vector2 altar=new(SanctuaryLayout.Axis*16,211*16);
        if(Visible(altar))
        {
            float pulse=.91f+.09f*MathF.Sin(time*2.7f);
            Bloom(sb,altar,Azure,260,AltarBloom*pulse);
            Bloom(sb,altar,Pearl,85,.28f);
            Ring(sb,altar,EffectDrawing.SeraphicRuneRing,176,time*.14f,.29f,new Vector2(1,.32f));
            Ring(sb,altar,EffectDrawing.SoftShockwaveRing,118,-time*.16f,.31f,new Vector2(1,.25f));
            Diamond(sb,altar,0,82,3,.43f);
            Diamond(sb,altar,MathHelper.PiOver2,118,3,.42f);
        }
        Vector2 portal=new(SanctuaryLayout.Axis*16,251*16);
        if(Visible(portal))
        {
            Bloom(sb,portal,Azure,230,.52f);
            Ring(sb,portal,EffectDrawing.SeraphicRuneRing,174,time*.20f,.75f,new Vector2(.64f,1));
            Ring(sb,portal,EffectDrawing.SoftShockwaveRing,152,-time*.22f,.65f,new Vector2(.56f,1));
        }
        sb.End();
    }

    private static void DrawMotes(SpriteBatch sb,Rectangle room,float t)
    {
        if(!Visible(new Vector2(room.Center.X*16,room.Center.Y*16),room.Width*8))return;
        for(int i=0;i<MotesPerRoom;i++)
        {
            float u=(i*.6180339f+t*.012f)%1f;
            float v=(i*.75487766f+t*.004f)%1f;
            Vector2 p=new((room.Left+u*room.Width)*16,(room.Top+v*room.Height)*16+MathF.Sin(t+i)*12);
            if(Visible(p)&&Air(p))Bloom(sb,p,i%3==0?Azure:Pearl,4+i%3,.53f+.29f*MathF.Sin(t*1.1f+i));
        }
    }

    private static bool Air(Vector2 p)
    {
        int x=(int)(p.X/16),y=(int)(p.Y/16);
        return WorldGen.InWorld(x,y,4)&&(!Main.tile[x,y].HasTile||!Main.tileSolid[Main.tile[x,y].TileType])&&Main.tile[x,y].WallType!=0;
    }
    private static bool Visible(Vector2 p,float m=0)
    {
        Vector2 q=p-Main.screenPosition;float margin=ViewMargin+m;
        return q.X>=-margin&&q.Y>=-margin&&q.X<=Main.screenWidth+margin&&q.Y<=Main.screenHeight+margin;
    }
    private static void Bloom(SpriteBatch sb,Vector2 p,Color c,float size,float alpha)
    {
        Texture2D b=EffectDrawing.SoftBloomCircle;
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(c,alpha),0,b.Size()*.5f,size/b.Width,SpriteEffects.None,0);
    }
    private static void Beam(SpriteBatch sb,Vector2 p,float len,float width,Color c,float alpha)
    {
        Texture2D b=EffectDrawing.SoftBeamRibbon;
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(c,alpha),MathHelper.PiOver2,b.Size()*.5f,new Vector2(len/b.Width,width/b.Height),SpriteEffects.None,0);
    }
    private static void Diamond(SpriteBatch sb,Vector2 p,float rot,float len,float width,float alpha)
    {
        Texture2D b=EffectDrawing.SoftSharpDiamond;
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(Pearl,alpha),rot,b.Size()*.5f,new Vector2(len/b.Width,width/b.Height),SpriteEffects.None,0);
    }
    private static void Ring(SpriteBatch sb,Vector2 p,Texture2D b,float size,float rot,float alpha,Vector2 aspect)
    {
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(Azure,alpha),rot,b.Size()*.5f,new Vector2(size/b.Width,size/b.Height)*aspect,SpriteEffects.None,0);
    }
}

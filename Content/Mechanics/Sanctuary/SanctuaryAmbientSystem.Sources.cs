using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Sanctuary;

// All particles are client-side samples in world space. There are no projectile,
// NPC, dust-slot or shared random-number dependencies.
public sealed partial class SanctuaryAmbientSystem
{
    private static readonly Vector2[] Joints={
        At(413,201),At(525,203),At(413,214),At(525,214),At(413,232),At(525,232),
        At(SanctuaryLayout.Axis,225),At(SanctuaryLayout.Axis,186)
    };
    private static readonly Color Honey=new(255,187,78);
    private static readonly Color Ember=new(255,94,28);
    private static Vector2 At(float x,float y)=>new(x*16f,y*16f);
    private static float Unit(float a)=>a-MathF.Floor(a);
    private static void Haze(SpriteBatch sb,Vector2 p,float width,float height,Color c,float intensity)
    {
        Texture2D b=EffectDrawing.SoftBloomCircle;
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(c,intensity),0f,b.Size()*.5f,
            new Vector2(width/b.Width,height/b.Height),SpriteEffects.None,0f);
    }
    private static void DrawSources(SpriteBatch sb,float t)
    {
        // Keep the painted light inside the altar and the doorway. Only add
        // diffuse radiance and a tapered connection below the reflecting pool.
        float pulse=.95f+.05f*MathF.Sin(t*1.6f);
        Vector2 axis=At(SanctuaryLayout.Axis,205);
        if(Visible(axis,880))
        {
            Haze(sb,axis,127,1640,Blue,.11f*pulse);
            Vector2 link=At(SanctuaryLayout.Axis,225.7f);
            Haze(sb,link,48,210,Blue,.13f*pulse);
            Haze(sb,At(SanctuaryLayout.Axis,187.8f),66,181,Azure,.17f);
            Haze(sb,At(SanctuaryLayout.Axis,248),54,214,Azure,.21f);
        }
        DrawLights(sb,WarmLights,true,t);
        DrawLights(sb,ColdLights,false,t);
        DrawRoomMotion(sb,t);
        Vector2 basin=At(368.1f,237.7f);
        if(Visible(basin,240))DrawFalls(sb,basin,t);
        Vector2 forge=At(593.45f,216.5f);
        if(Visible(forge))
        {
            Sparks(sb,forge,t,27,1f);
            Sparks(sb,At(588.65f,216.75f),t,14,-1f);
        }
    }
    private static void DrawFalls(SpriteBatch sb,Vector2 pool,float t)
    {
        for(int i=0;i<42;i++)
        {
            float u=Unit(i*.618034f+t*(.92f+.18f*MathF.Cos(i*7f)));
            float x=29*MathF.Sin(41*i)+MathF.Sin(t*2+i)*3f;
            Vector2 p=pool+new Vector2(x,-222*(1-u*u));
            Streak(sb,p,i%2==0?Pearl:Azure,MathHelper.PiOver2,9+30*u,2.5f,
                MathF.Sin(u*MathHelper.Pi)*.76f);
        }
        for(int i=0;i<32;i++)
        {
            float u=Unit(t*(1.1f+.35f*MathF.Sin(i))+i*.75488f);
            float v=19+31*Unit(i*.381966f);
            float dx=(i%2==0?1:-1)*(26+i%7*9);
            Vector2 p=pool+new Vector2(dx*(.28f+u),-4*v*u*(1-u)+u*10);
            float opacity=1-u*u;
            Bloom(sb,p,Azure,11,.64f*opacity);
            Streak(sb,p,Pearl,MathF.Atan2(4*v*(2*u-1)+10,dx),7,3.8f,opacity);
        }
        for(int i=0;i<4;i++)
        {
            float u=Unit(t*.57f+i*.25f);
            Vector2 p=pool+new Vector2(MathF.Sin(i*2.1f)*58,7+i*9);
            Ring(sb,p,EffectDrawing.SoftShockwaveRing,20+96*u,0,.62f*MathF.Sin(MathHelper.Pi*u),new Vector2(1,.12f));
        }
    }
    private static void Sparks(SpriteBatch sb,Vector2 source,float t,int count,float side)
    {
        float flicker=.8f+.14f*MathF.Sin(t*13)+.06f*MathF.Sin(t*23);
        Bloom(sb,source,Honey,116,.55f*flicker);
        for(int i=0;i<count;i++)
        {
            float u=Unit(i*.618034f+t*(.92f+.4f*MathF.Cos(i*5f)));
            float dx=side*(15+59*MathF.Sin(51*i));
            float height=50+64*Unit(i*.382f);
            Vector2 p=source+new Vector2(dx*(.19f+u),-height*u+48*u*u);
            float a=MathF.Sin(MathHelper.Pi*u)*flicker;
            Color c=Color.Lerp(new Color(255,236,132),Ember,u);
            Bloom(sb,p,c,13,.63f*a);
            Streak(sb,p,c,MathF.Atan2(96*u-height,dx),13-6*u,3.5f,a);
        }
    }
    private static void Streak(SpriteBatch sb,Vector2 p,Color c,float rotation,float length,float width,float alpha)
    {
        var b=EffectDrawing.SoftSharpDiamond;
        sb.Draw(b,p-Main.screenPosition,null,EffectDrawing.Emission(c,alpha),rotation,b.Size()*.5f,
            new Vector2(length/b.Width,width/b.Height),SpriteEffects.None,0f);
    }
}

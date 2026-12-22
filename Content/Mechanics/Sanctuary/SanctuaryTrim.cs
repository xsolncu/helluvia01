using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

// Overlapping stone lips hide the join without changing the walking surface.
public sealed partial class SanctuaryTrim : ModSystem
{
    internal readonly record struct Trim(string Name,int X,int Y);
    internal static readonly Trim[] Pieces={
        new("ApseWest",430,186),new("ApseEast",477,186),new("EastTrim",540,190),
        new("Buttress",418,181),new("Buttress",519,181),
        new("Post",411,193),new("Pier",520,191),
        new("Post",411,206),new("ShortPost",521,209),
        new("TallPost",411,219),new("TallPost",520,219),
        new("Ivy",408,205),new("Ivy",515,208),
        new("Ivy",408,218),new("Ivy",515,218),
        new("Ivy",407,240),new("Ivy",515,240),
        new("Brace",406,241),new("Brace",519,241),
        new("Ivy",426,186),new("Ivy",502,186),
        new("Ivy",540,190),new("Ivy",584,190),
        new("Brace",425,220),new("Brace",502,220),
        new("SilkFall",446,220),new("SilkFall",483,220),new("Ivy",430,221),new("Ivy",498,221),
        new("Pier",449,239),new("Pier",485,239),
        new("Ivy",445,240),new("Ivy",482,240),
        new("SilkFall",436,242),new("SilkFall",491,242)
    };
    private readonly Asset<Texture2D>[] sprites=new Asset<Texture2D>[Pieces.Length];
    public override void Load()
    {
        if(Main.dedServ)return;
        LoadWind();
        for(int i=0;i<Pieces.Length;i++)
            sprites[i]=ModContent.Request<Texture2D>(SanctuaryMaterialArt.AssetRoot+Pieces[i].Name,AssetRequestMode.ImmediateLoad);
    }
    public override void Unload()
    {
        System.Array.Clear(sprites,0,sprites.Length);
        UnloadWind();
    }
    public override void PostDrawTiles()
    {
        if(Main.dedServ||!SanctuaryAccess.Active)return;
        var sb=Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,Main.Rasterizer,null,Main.GameViewMatrix.TransformationMatrix);
        bool moving=SanctuaryAmbientSystem.Enabled;
        float time=(float)(Main.GameUpdateCount%216000UL)/60f;
        DrawCloth(sb,time,moving);
        for(int i=0;i<Pieces.Length;i++)
        {
            var p=Pieces[i];
            if(p.Name!="SilkFall")continue;
            Vector2 anchor=new Vector2(p.X*16,p.Y*16);
            if(moving)Wave(sb,sprites[i].Value,anchor,false,time);
            else sb.Draw(sprites[i].Value,anchor-Main.screenPosition-new Vector2(Padding),Color.White);
        }
        sb.End();
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,Main.Rasterizer,null,Main.GameViewMatrix.TransformationMatrix);
        for(int i=0;i<Pieces.Length;i++)
        {
            var p=Pieces[i];
            Vector2 anchor=new Vector2(p.X*16,p.Y*16);
            if(p.Name!="SilkFall")
                sb.Draw(sprites[i].Value,anchor-Main.screenPosition,Color.White);
        }
        if(moving)DrawLeaves(sb,time);
        SanctuaryMaterialArt.DrawFringe(sb);
        sb.End();
    }
}

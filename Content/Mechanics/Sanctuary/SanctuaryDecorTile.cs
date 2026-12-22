using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

// Frame-important decorative blocks and matching walkable variants. Every asset has its own ModTile
// type. A frame is a 16x16 region of a prepainted transparent PNG. The actual
// tile grid stores each frame; nothing draws decorative geometry at runtime.
public abstract class SanctuaryDecorTile : ModTile
{
    protected abstract string AssetName {get;}
    protected virtual bool Solid=>false;
    public override string Texture=>SanctuaryMaterialArt.AssetRoot+AssetName;
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type]=true;
        Main.tileSolid[Type]=Solid;
        Main.tileNoAttach[Type]=true;
        Main.tileBlockLight[Type]=false;
        AddMapEntry(new Color(164,184,207));
    }
    public override bool TileFrame(int i,int j,ref bool resetFrame,ref bool noBreak)=>false;
    public override bool CanKillTile(int i,int j,ref bool blockDamaged)=>false;
    public override bool CanExplode(int i,int j)=>false;
    public override bool Slope(int i,int j)=>false;
    public override bool PreDraw(int i,int j,SpriteBatch spriteBatch)
    {
        Tile tile=Main.tile[i,j];
        SanctuaryMaterialArt.Back(i,j,spriteBatch);
        
        Texture2D texture=TextureAssets.Tile[Type].Value;
        int sx=tile.TileFrameX,sy=tile.TileFrameY;
        if(sx<0||sy<0||sx+16>texture.Width||sy+16>texture.Height)return false;
        Vector2 pos=new Vector2(i*16,j*16)-Main.screenPosition+SanctuaryMaterialArt.ScreenOffset;
        spriteBatch.Draw(texture,pos,new Rectangle(sx,sy,16,16),Color.White);
        return false;
    }
}

#nullable disable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuarySceneArt : ModSystem
{
    internal static IReadOnlyList<Vector2> LightAnchors=>SanctuaryDecorPlacements.Lights;
    internal static IReadOnlyList<Vector2> CrossAnchors=>SanctuaryDecorPlacements.CrossLights;
    private static Asset<Texture2D> threshold;
    public override void Load()
    {
        if(!Main.dedServ)
            threshold=ModContent.Request<Texture2D>(SanctuaryMaterialArt.AssetRoot+"Threshold",AssetRequestMode.ImmediateLoad);
    }
    public override void Unload()
    {
        threshold=null;
        SanctuaryDecorPlacements.Lights.Clear();
        SanctuaryDecorPlacements.CrossLights.Clear();
        SanctuaryDecorPlacements.Landings.Clear();
    }
    internal static bool DrawPlatform(int i,int j,SpriteBatch batch)
    {
        if(!SanctuaryDecorPlacements.Landings.TryGetValue(new Point(i,j),out var f))return true;
        SanctuaryMaterialArt.Back(i,j,batch);
        Vector2 p=new Vector2(i*16,j*16)-Main.screenPosition+SanctuaryMaterialArt.ScreenOffset;
        batch.Draw(TextureAssets.Tile[f.Art].Value,p,new Rectangle(f.U,f.V,16,16),Color.White);
        // A small lip belongs to the actual pass-through tile. It cannot
        // hang into the lift or cover any of the floating steps below.
        var east=SanctuaryLayout.Shafts[2];
        if(i>=east.Left && i<east.Right && (j==SanctuaryLayout.Floor || (j==east.Top && i<east.Left+4)))
            batch.Draw(threshold.Value,p,new Rectangle((i-east.Left)*16,0,16,16),Color.White);
        return false;
    }
}

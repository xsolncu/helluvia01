using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

internal static class SanctuaryWorldBuilder
{
    internal static void Build()
    {
        ushort stone=(ushort)ModContent.TileType<SanctuaryMarble>();
        ushort wall=(ushort)ModContent.WallType<SanctuaryWall>();
        for(int x=40;x<SanctuaryLayout.Width-40;x++)
        for(int y=55;y<SanctuaryLayout.Height-42;y++)
        {
            Tile t=Main.tile[x,y];t.ClearEverything();
            t.TileType=stone;t.HasTile=true;t.WallType=wall;
        }
        SanctuaryDecorPlacements.Build();
        if(SanctuaryAccess.Preview)SetUpperGates(true);
        Main.spawnTileX=SanctuaryLayout.Spawn.X;
        Main.spawnTileY=SanctuaryLayout.Spawn.Y;
    }
    internal static void SetUpperGates(bool open)=>SanctuaryDecorPlacements.SetGate(open);
}

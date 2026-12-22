using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.IO;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuarySubworld : Subworld
{
    public override int Width => SanctuaryLayout.Width;
    public override int Height => SanctuaryLayout.Height;
    public override bool ShouldSave => false;
    public override bool NoPlayerSaving => false;
    public override List<GenPass> Tasks => new() { new PassLegacy("Azure Sanctuary", Generate) };

    private static void Generate(GenerationProgress progress,GameConfiguration configuration)
    {
        progress.Message="Raising the Azure Sanctuary...";
        Main.worldSurface=SanctuaryLayout.Height-10;
        Main.rockLayer=SanctuaryLayout.Height-5;
        SanctuaryWorldBuilder.Build();
    }
    public override void OnEnter()
    {
        Player player=Main.LocalPlayer;
        if(player is {active:true})
        {
            player.position=new Vector2(SanctuaryLayout.Spawn.X*16f+8-player.width/2f,SanctuaryLayout.EntryFloor*16f-player.height);
            player.velocity=Vector2.Zero;
            player.fallStart=(int)(player.position.Y/16f);
        }
    }
}

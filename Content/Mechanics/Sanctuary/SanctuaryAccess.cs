using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.HolyMountain;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Mechanics.Tower.Subworlds;

namespace helluvia01.Content.Mechanics.Sanctuary;

internal static class SanctuaryAccess
{
    internal static bool Preview { get; private set; }
    internal static bool Active=>SubworldSystem.IsActive<SanctuarySubworld>();
    internal static bool Allowed(Player p)=>p.GetModPlayer<RighteousnessPlayer>().CanEnterSanctuary;
    internal static bool TryEnter(Player p,bool preview=false)
    {
        if(Main.netMode!=NetmodeID.SinglePlayer)
        {Main.NewText("Azure Sanctuary currently supports singleplayer only.",Color.OrangeRed);return false;}
        if(!p.active||p.dead||Active||SubworldSystem.IsActive<HolyMountainSubworld>()||SubworldSystem.IsActive<CrimsonSpireSubworld>())
        {Main.NewText("Leave the current subworld first.",Color.OrangeRed);return false;}
        if(!preview&&!Allowed(p))
        {Main.NewText("Requires Sanctified (+70) or the Azure Inquisition passage.",Color.SkyBlue);return false;}
        if(AzureAmbushSystem.IsActive||Main.invasionType!=0)
        {Main.NewText("Finish the current battle first.",Color.OrangeRed);return false;}
        foreach(NPC npc in Main.npc)
            if(npc.active&&npc.boss){Main.NewText("Finish the current battle first.",Color.OrangeRed);return false;}
        Preview=preview;
        SubworldSystem.Enter<SanctuarySubworld>();
        return true;
    }
    internal static void Exit()
    {
        if(Active&&Main.netMode==NetmodeID.SinglePlayer)SubworldSystem.Exit();
    }
}

public sealed class AzureSanctuarySigil : ModItem
{
    public override string Texture=>SanctuaryMaterialArt.AssetRoot+"Sigil";
    public override void SetDefaults()
    {
        Item.width=32;Item.height=32;Item.maxStack=1;Item.rare=ItemRarityID.LightRed;
        Item.useStyle=ItemUseStyleID.HoldUp;Item.useTime=30;Item.useAnimation=30;
        Item.consumable=false;Item.noMelee=true;
    }
    public override bool? UseItem(Player player)
    {
        if(Main.myPlayer!=player.whoAmI)return false;
        if(SanctuaryAccess.Active){SanctuaryAccess.Exit();return true;}
        return SanctuaryAccess.TryEnter(player);
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(ItemID.MarbleBlock,12).AddIngredient(ItemID.FallenStar,3)
            .AddTile(TileID.Anvils).Register();
    }
}

public sealed class SanctuaryDebugCommand : ModCommand
{
    public override string Command=>"sanctuary";
    public override CommandType Type=>CommandType.Chat;
    public override string Usage=>"/sanctuary [enter | preview | exit | status | check | light]";
    public override string Description=>"Azure Sanctuary access and visual testing.";
    public override void Action(CommandCaller caller,string input,string[] args)
    {
        if(Main.netMode!=NetmodeID.SinglePlayer){caller.Reply("Singleplayer only.",Color.OrangeRed);return;}
        string action=args.Length==0?"enter":args[0].ToLowerInvariant();
        switch(action)
        {
            case "enter": SanctuaryAccess.TryEnter(caller.Player);break;
            case "preview": SanctuaryAccess.TryEnter(caller.Player,true);break;
            case "exit": SanctuaryAccess.Exit();break;
            case "status":
                var rp=caller.Player.GetModPlayer<RighteousnessPlayer>();
                caller.Reply($"Sanctuary: {SanctuaryAccess.Active}; access: {rp.CanEnterSanctuary}; phase: {rp.Phase}; pass: {rp.HasPortalSanctuaryPass}",Color.SkyBlue);break;
            case "check": CheckWorld(caller);break;
            case "light":
                SanctuaryAmbientSystem.Enabled=!SanctuaryAmbientSystem.Enabled;
                caller.Reply($"Sanctuary glow: {SanctuaryAmbientSystem.Enabled}",Color.SkyBlue);break;
            default:caller.Reply(Usage);break;
        }
    }

    // Read the final world after vanilla framing. This command never repairs
    // tiles, opens the seal, spawns NPCs or changes player state.
    private static void CheckWorld(CommandCaller caller)
    {
        if(!SanctuaryAccess.Active){caller.Reply("Войди в святилище для проверки.");return;}
        int ramps=0,blocked=0,ledges=0;
        var nave=SanctuaryLayout.Nave;
        for(int x=nave.Left;x<nave.Right;x++)
        for(int y=nave.Top;y<SanctuaryLayout.Floor;y++)
        {
            var slope=SanctuaryDecorPlacements.StairSlope(x,y);
            if(slope==SlopeType.Solid)continue;
            Tile tile=Main.tile[x,y];
            if(tile.HasTile && tile.TileType==TileID.Platforms && tile.Slope==slope)ramps++;
        }
        foreach(var ledge in SanctuaryDecorPlacements.Ledges)
        {
            bool complete=true;
            for(int x=ledge.X;x<ledge.X+ledge.Width;x++)
            {
                Tile tile=Main.tile[x,ledge.Y];
                if(!tile.HasTile || tile.TileType!=TileID.Platforms)complete=false;
            }
            if(complete)ledges++;
        }
        foreach(var shaft in SanctuaryLayout.Shafts)
        for(int x=shaft.Left;x<shaft.Right;x++)
        for(int y=shaft.Top;y<shaft.Bottom;y++)
        {
            if(y==SanctuaryLayout.Upper && !SanctuaryAccess.Preview)continue;
            Tile tile=Main.tile[x,y];
            if(tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])blocked++;
        }
        int present=0;
        foreach(NPC npc in Main.npc)
            if(npc.active && npc.ModNPC is SanctuaryResident resident &&
                Vector2.DistanceSquared(npc.Bottom,new Vector2(resident.Home.X*16+8,resident.Home.Y*16))<4f)present++;
        bool ok=ramps==25 && ledges==SanctuaryDecorPlacements.Ledges.Length &&
            blocked==0 && present==SanctuaryLayout.Stations.Length;
        caller.Reply($"наклоны {ramps}/25, камни {ledges}/11, препятствия {blocked}, жители на местах {present}/12",
            ok?Color.LightGreen:Color.Orange);
    }
}

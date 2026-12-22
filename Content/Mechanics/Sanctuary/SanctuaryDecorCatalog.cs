namespace helluvia01.Content.Mechanics.Sanctuary;
internal static class SanctuaryDecorCatalog
{
    internal readonly record struct Bay(string Name,int X,int Y,int Width,int Height,string Mask);
    internal static readonly Bay[] Bays={
        new("WestRoof",0,0,28,8,"11111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111110000111111111111"),
        new("Vault",28,0,51,27,"100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111100000011100000000000000000000000000000000000000111000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000100000000000000000000100000000000000000000000000000100000000000000000000100000000000000000000000000000100000000000000000000100000000000"),
        new("WestBanner",29,0,6,17,"111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("WestCross",38,0,7,17,"11111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("Angel",42,0,30,24,"000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100000111111111111111111111111100111111111111111111111111111111111111111111111111111111111111111110000111111111111100011111111110000000000000000000011111001110000000000000000000011100001110000000000000000000011100001110000000000000000000011100"),
        new("EastBanner",70,0,6,17,"111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("EastRoof",79,0,33,8,"111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111100000111111111111111111111111111100000111111000001111111111111111100000111111000001111111111111111"),
        new("EastLamp",80,5,5,5,"1111111111111111111111111"),
        new("WatchLamp",91,6,5,6,"111111111111111111111111111111"),
        new("WestLamp",12,7,4,5,"11111111111111111111"),
        new("WestColonnade",0,8,28,10,"1111111000000000111111111111111111100000000000000000001111111110000000000000000000111111111000000000000000000011111111100000000000000000001111111110000000000000000000111111111000000000000000000011111111100000000000000000001011111111000000000000000000101111111100000000000000000010"),
        new("Library",7,8,9,8,"111110000111110000111110000111110000111111111111111111111111111100000000"),
        new("EastColonnade",79,8,19,11,"10000011111100000111000000000000000011110000000000000001111000000000000000111100000000001111111110000000000111111111000000000011111110000000000001111111000000000000111111100000000000000011110000000000000001111"),
        new("Gate",98,8,14,14,"1111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("StarDesk",16,9,10,6,"111111111111111111111111111111111111111111111111111111111111"),
        new("WatchRack",81,9,10,8,"00001111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("WestRail",8,15,18,3,"111111111111111111111111111111111111111111111111111111"),
        new("WestStair",27,15,19,16,"1100000011100000000110000001110000000011111111111111100001111111111111110000111111111111111000011111111111111100001111111111111111100111111111111111110011111111111111111001111111111111111111111111111111111111111111111111111111111111111111111111110111000001111111111011100000111111111101110000011111111110"),
        new("EastStair",68,15,15,16,"000000001111100000000001111100000011111111100000011111111100000011111111110000011111111110001111111111110001111111111110001111111111110111111111111110111111111111110111111111111111011111111111111011111111110000011111111110000011111111110000"),
        new("EastRail",81,17,13,2,"11111111111111111111111111"),
        new("WestChapel",0,18,27,13,"111111111111111111111110001111111111111111111111110001111111111000011111111110001111111111000000000000000001111111111000000000000000001111111111000000000000000001111111111000000000000000001111111111000000000000000001111111111000000000000000001111111111000000000000000001111111111111100000000000001111111111111100000000000001111111111111100000000000001"),
        new("Herald",23,18,3,5,"111111111111111"),
        new("WestShrineLamp",47,19,4,9,"111111111111111111111111111111111111"),
        new("EastShrineLamp",64,19,3,9,"111111111111111111111111111"),
        new("EastCross",82,19,4,7,"1111111111111111111111111111"),
        new("EastChapel",83,19,29,12,"000111111111111000000000000000001111111111110000000000000000011111111111100000000000000000111111110000000000001111110001111111100000000000011111100011111111000000000000111111000111111110000000000001111111111111111100000000000011111111111111111000000000000111111011111111110000000000001111110111111111100000000000011111101111111111000000000000111111"),
        new("WestDrape",9,20,4,8,"11111111111111111111111111111111"),
        new("Altar",51,20,13,8,"11111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("Apothecary",13,21,13,10,"1111111111000111111111100011111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("Chalice",94,22,12,9,"111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("Dais",45,27,24,4,"110000000000000000000011111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("WestGarden",30,28,5,3,"111111111111111"),
        new("EastGarden",79,28,5,3,"111111111111111"),
        new("WestFoundation",0,31,37,7,"1111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("Reflection",37,31,40,7,"1111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
        new("EastFoundation",77,31,35,7,"11111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111"),
    };
    internal static (int width,int height) Size(string name)=>name switch {
        "Bed"=>(7,5),
        "Armory"=>(7,6),
        "Counter"=>(9,4),
        "Console"=>(6,4),
        "Font"=>(6,6),
        "Portal"=>(6,10),
        "Target"=>(4,7),
        "Altar"=>(12,6),
        "Lamp"=>(2,5),
        "Planter"=>(5,3),
        _=>throw new System.ArgumentException(name)
    };
}
public sealed class AzureBayWestRoof : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRoof"; }
public sealed class AzureBayWestRoofStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRoof"; protected override bool Solid=>true; }
public sealed class AzureBayVault : SanctuaryDecorTile { protected override string AssetName=>"Bays/Vault"; }
public sealed class AzureBayVaultStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Vault"; protected override bool Solid=>true; }
public sealed class AzureBayWestBanner : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestBanner"; }
public sealed class AzureBayWestBannerStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestBanner"; protected override bool Solid=>true; }
public sealed class AzureBayWestCross : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestCross"; }
public sealed class AzureBayWestCrossStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestCross"; protected override bool Solid=>true; }
public sealed class AzureBayAngel : SanctuaryDecorTile { protected override string AssetName=>"Bays/Angel"; }
public sealed class AzureBayAngelStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Angel"; protected override bool Solid=>true; }
public sealed class AzureBayEastBanner : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastBanner"; }
public sealed class AzureBayEastBannerStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastBanner"; protected override bool Solid=>true; }
public sealed class AzureBayEastRoof : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRoof"; }
public sealed class AzureBayEastRoofStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRoof"; protected override bool Solid=>true; }
public sealed class AzureBayEastLamp : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastLamp"; }
public sealed class AzureBayEastLampStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastLamp"; protected override bool Solid=>true; }
public sealed class AzureBayWatchLamp : SanctuaryDecorTile { protected override string AssetName=>"Bays/WatchLamp"; }
public sealed class AzureBayWatchLampStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WatchLamp"; protected override bool Solid=>true; }
public sealed class AzureBayWestLamp : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestLamp"; }
public sealed class AzureBayWestLampStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestLamp"; protected override bool Solid=>true; }
public sealed class AzureBayWestColonnade : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestColonnade"; }
public sealed class AzureBayWestColonnadeStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestColonnade"; protected override bool Solid=>true; }
public sealed class AzureBayLibrary : SanctuaryDecorTile { protected override string AssetName=>"Bays/Library"; }
public sealed class AzureBayLibraryStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Library"; protected override bool Solid=>true; }
public sealed class AzureBayEastColonnade : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastColonnade"; }
public sealed class AzureBayEastColonnadeStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastColonnade"; protected override bool Solid=>true; }
public sealed class AzureBayGate : SanctuaryDecorTile { protected override string AssetName=>"Bays/Gate"; }
public sealed class AzureBayGateStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Gate"; protected override bool Solid=>true; }
public sealed class AzureBayStarDesk : SanctuaryDecorTile { protected override string AssetName=>"Bays/StarDesk"; }
public sealed class AzureBayStarDeskStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/StarDesk"; protected override bool Solid=>true; }
public sealed class AzureBayWatchRack : SanctuaryDecorTile { protected override string AssetName=>"Bays/WatchRack"; }
public sealed class AzureBayWatchRackStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WatchRack"; protected override bool Solid=>true; }
public sealed class AzureBayWestRail : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRail"; }
public sealed class AzureBayWestRailStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRail"; protected override bool Solid=>true; }
public sealed class AzureBayWestStair : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestStair"; }
public sealed class AzureBayWestStairStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestStair"; protected override bool Solid=>true; }
public sealed class AzureBayEastStair : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastStair"; }
public sealed class AzureBayEastStairStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastStair"; protected override bool Solid=>true; }
public sealed class AzureBayEastRail : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRail"; }
public sealed class AzureBayEastRailStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRail"; protected override bool Solid=>true; }
public sealed class AzureBayWestChapel : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestChapel"; }
public sealed class AzureBayWestChapelStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestChapel"; protected override bool Solid=>true; }
public sealed class AzureBayHerald : SanctuaryDecorTile { protected override string AssetName=>"Bays/Herald"; }
public sealed class AzureBayHeraldStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Herald"; protected override bool Solid=>true; }
public sealed class AzureBayWestShrineLamp : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestShrineLamp"; }
public sealed class AzureBayWestShrineLampStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestShrineLamp"; protected override bool Solid=>true; }
public sealed class AzureBayEastShrineLamp : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastShrineLamp"; }
public sealed class AzureBayEastShrineLampStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastShrineLamp"; protected override bool Solid=>true; }
public sealed class AzureBayEastCross : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastCross"; }
public sealed class AzureBayEastCrossStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastCross"; protected override bool Solid=>true; }
public sealed class AzureBayEastChapel : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastChapel"; }
public sealed class AzureBayEastChapelStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastChapel"; protected override bool Solid=>true; }
public sealed class AzureBayWestDrape : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestDrape"; }
public sealed class AzureBayWestDrapeStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestDrape"; protected override bool Solid=>true; }
public sealed class AzureBayAltar : SanctuaryDecorTile { protected override string AssetName=>"Bays/Altar"; }
public sealed class AzureBayAltarStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Altar"; protected override bool Solid=>true; }
public sealed class AzureBayApothecary : SanctuaryDecorTile { protected override string AssetName=>"Bays/Apothecary"; }
public sealed class AzureBayApothecaryStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Apothecary"; protected override bool Solid=>true; }
public sealed class AzureBayChalice : SanctuaryDecorTile { protected override string AssetName=>"Bays/Chalice"; }
public sealed class AzureBayChaliceStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Chalice"; protected override bool Solid=>true; }
public sealed class AzureBayDais : SanctuaryDecorTile { protected override string AssetName=>"Bays/Dais"; }
public sealed class AzureBayDaisStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Dais"; protected override bool Solid=>true; }
public sealed class AzureBayWestGarden : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestGarden"; }
public sealed class AzureBayWestGardenStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestGarden"; protected override bool Solid=>true; }
public sealed class AzureBayEastGarden : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastGarden"; }
public sealed class AzureBayEastGardenStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastGarden"; protected override bool Solid=>true; }
public sealed class AzureBayWestFoundation : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestFoundation"; }
public sealed class AzureBayWestFoundationStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestFoundation"; protected override bool Solid=>true; }
public sealed class AzureBayReflection : SanctuaryDecorTile { protected override string AssetName=>"Bays/Reflection"; }
public sealed class AzureBayReflectionStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Reflection"; protected override bool Solid=>true; }
public sealed class AzureBayEastFoundation : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastFoundation"; }
public sealed class AzureBayEastFoundationStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastFoundation"; protected override bool Solid=>true; }
public sealed class AzurePropBed : SanctuaryDecorTile { protected override string AssetName=>"Decor/Bed"; }
public sealed class AzurePropArmory : SanctuaryDecorTile { protected override string AssetName=>"Decor/Armory"; }
public sealed class AzurePropCounter : SanctuaryDecorTile { protected override string AssetName=>"Decor/Counter"; }
public sealed class AzurePropConsole : SanctuaryDecorTile { protected override string AssetName=>"Decor/Console"; }
public sealed class AzurePropFont : SanctuaryDecorTile { protected override string AssetName=>"Decor/Font"; }
public sealed class AzurePropPortal : SanctuaryDecorTile { protected override string AssetName=>"Decor/Portal"; }
public sealed class AzurePropTarget : SanctuaryDecorTile { protected override string AssetName=>"Decor/Target"; }
public sealed class AzurePropAltar : SanctuaryDecorTile { protected override string AssetName=>"Decor/Altar"; }
public sealed class AzurePropLamp : SanctuaryDecorTile { protected override string AssetName=>"Decor/Lamp"; }
public sealed class AzurePropPlanter : SanctuaryDecorTile { protected override string AssetName=>"Decor/Planter"; }

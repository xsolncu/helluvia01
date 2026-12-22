namespace helluvia01.Content.Mechanics.Sanctuary;
internal static class SanctuaryArcades
{
    internal readonly record struct Piece(string Name,int X,int Y,int Width,int Height);
    internal static readonly Piece[] Parts={
        new("Vesper",333,191,12,15),
        new("Canopy",345,191,17,15),
        new("Study",362,191,14,15),
        new("Moon",376,191,19,15),
        new("WestLanding",395,191,18,15),
        new("Stacks",333,206,18,13),
        new("Orrery",351,206,13,13),
        new("Scrolls",364,206,14,13),
        new("Scriptorium",378,206,17,13),
        new("WestReading",395,206,18,13),
        new("Lilies",333,219,24,22),
        new("Falls",357,219,24,22),
        new("Basin",381,219,15,22),
        new("WestCloister",396,219,17,22),
        new("WestRoots",333,241,80,5),
        new("Lookout",525,192,21,17),
        new("Strategy",546,192,27,17),
        new("Pennant",573,192,13,17),
        new("Bunks",586,192,19,17),
        new("EastLanding",525,209,17,10),
        new("Swords",542,209,17,10),
        new("Aegis",559,209,23,10),
        new("Forge",582,209,23,10),
        new("EastCloister",525,219,16,22),
        new("Dummy",541,219,19,22),
        new("TrialSeal",560,219,23,22),
        new("Lances",583,219,22,22),
        new("EastRoots",525,241,80,9),
        new("LeftSpire",413,155,30,26),
        new("SunHall",443,155,17,26),
        new("NorthStar",460,155,18,26),
        new("MoonHall",478,155,17,26),
        new("RightSpire",495,155,30,26),
        new("CrownBridge",413,181,112,7),
        new("Silk",413,226,30,15),
        new("Chimes",443,226,22,15),
        new("Meridian",465,226,8,15),
        new("Pendulum",473,226,27,15),
        new("Garland",500,226,25,15),
        new("BridgeLeft",413,241,37,16),
        new("GriffinLeft",450,241,13,16),
        new("Door",463,241,12,16),
        new("GriffinRight",475,241,13,16),
        new("BridgeRight",488,241,37,16),
        new("Keystone",413,257,112,10),
    };
}
public sealed class AzureBayVesper : SanctuaryDecorTile { protected override string AssetName=>"Bays/Vesper"; }
public sealed class AzureBayVesperStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Vesper"; protected override bool Solid=>true; }
public sealed class AzureBayCanopy : SanctuaryDecorTile { protected override string AssetName=>"Bays/Canopy"; }
public sealed class AzureBayCanopyStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Canopy"; protected override bool Solid=>true; }
public sealed class AzureBayStudy : SanctuaryDecorTile { protected override string AssetName=>"Bays/Study"; }
public sealed class AzureBayStudyStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Study"; protected override bool Solid=>true; }
public sealed class AzureBayMoon : SanctuaryDecorTile { protected override string AssetName=>"Bays/Moon"; }
public sealed class AzureBayMoonStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Moon"; protected override bool Solid=>true; }
public sealed class AzureBayWestLanding : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestLanding"; }
public sealed class AzureBayWestLandingStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestLanding"; protected override bool Solid=>true; }
public sealed class AzureBayStacks : SanctuaryDecorTile { protected override string AssetName=>"Bays/Stacks"; }
public sealed class AzureBayStacksStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Stacks"; protected override bool Solid=>true; }
public sealed class AzureBayOrrery : SanctuaryDecorTile { protected override string AssetName=>"Bays/Orrery"; }
public sealed class AzureBayOrreryStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Orrery"; protected override bool Solid=>true; }
public sealed class AzureBayScrolls : SanctuaryDecorTile { protected override string AssetName=>"Bays/Scrolls"; }
public sealed class AzureBayScrollsStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Scrolls"; protected override bool Solid=>true; }
public sealed class AzureBayScriptorium : SanctuaryDecorTile { protected override string AssetName=>"Bays/Scriptorium"; }
public sealed class AzureBayScriptoriumStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Scriptorium"; protected override bool Solid=>true; }
public sealed class AzureBayWestReading : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestReading"; }
public sealed class AzureBayWestReadingStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestReading"; protected override bool Solid=>true; }
public sealed class AzureBayLilies : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lilies"; }
public sealed class AzureBayLiliesStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lilies"; protected override bool Solid=>true; }
public sealed class AzureBayFalls : SanctuaryDecorTile { protected override string AssetName=>"Bays/Falls"; }
public sealed class AzureBayFallsStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Falls"; protected override bool Solid=>true; }
public sealed class AzureBayBasin : SanctuaryDecorTile { protected override string AssetName=>"Bays/Basin"; }
public sealed class AzureBayBasinStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Basin"; protected override bool Solid=>true; }
public sealed class AzureBayWestCloister : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestCloister"; }
public sealed class AzureBayWestCloisterStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestCloister"; protected override bool Solid=>true; }
public sealed class AzureBayWestRoots : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRoots"; }
public sealed class AzureBayWestRootsStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/WestRoots"; protected override bool Solid=>true; }
public sealed class AzureBayLookout : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lookout"; }
public sealed class AzureBayLookoutStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lookout"; protected override bool Solid=>true; }
public sealed class AzureBayStrategy : SanctuaryDecorTile { protected override string AssetName=>"Bays/Strategy"; }
public sealed class AzureBayStrategyStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Strategy"; protected override bool Solid=>true; }
public sealed class AzureBayPennant : SanctuaryDecorTile { protected override string AssetName=>"Bays/Pennant"; }
public sealed class AzureBayPennantStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Pennant"; protected override bool Solid=>true; }
public sealed class AzureBayBunks : SanctuaryDecorTile { protected override string AssetName=>"Bays/Bunks"; }
public sealed class AzureBayBunksStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Bunks"; protected override bool Solid=>true; }
public sealed class AzureBayEastLanding : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastLanding"; }
public sealed class AzureBayEastLandingStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastLanding"; protected override bool Solid=>true; }
public sealed class AzureBaySwords : SanctuaryDecorTile { protected override string AssetName=>"Bays/Swords"; }
public sealed class AzureBaySwordsStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Swords"; protected override bool Solid=>true; }
public sealed class AzureBayAegis : SanctuaryDecorTile { protected override string AssetName=>"Bays/Aegis"; }
public sealed class AzureBayAegisStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Aegis"; protected override bool Solid=>true; }
public sealed class AzureBayForge : SanctuaryDecorTile { protected override string AssetName=>"Bays/Forge"; }
public sealed class AzureBayForgeStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Forge"; protected override bool Solid=>true; }
public sealed class AzureBayEastCloister : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastCloister"; }
public sealed class AzureBayEastCloisterStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastCloister"; protected override bool Solid=>true; }
public sealed class AzureBayDummy : SanctuaryDecorTile { protected override string AssetName=>"Bays/Dummy"; }
public sealed class AzureBayDummyStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Dummy"; protected override bool Solid=>true; }
public sealed class AzureBayTrialSeal : SanctuaryDecorTile { protected override string AssetName=>"Bays/TrialSeal"; }
public sealed class AzureBayTrialSealStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/TrialSeal"; protected override bool Solid=>true; }
public sealed class AzureBayLances : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lances"; }
public sealed class AzureBayLancesStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Lances"; protected override bool Solid=>true; }
public sealed class AzureBayEastRoots : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRoots"; }
public sealed class AzureBayEastRootsStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/EastRoots"; protected override bool Solid=>true; }
public sealed class AzureBayLeftSpire : SanctuaryDecorTile { protected override string AssetName=>"Bays/LeftSpire"; }
public sealed class AzureBayLeftSpireStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/LeftSpire"; protected override bool Solid=>true; }
public sealed class AzureBaySunHall : SanctuaryDecorTile { protected override string AssetName=>"Bays/SunHall"; }
public sealed class AzureBaySunHallStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/SunHall"; protected override bool Solid=>true; }
public sealed class AzureBayNorthStar : SanctuaryDecorTile { protected override string AssetName=>"Bays/NorthStar"; }
public sealed class AzureBayNorthStarStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/NorthStar"; protected override bool Solid=>true; }
public sealed class AzureBayMoonHall : SanctuaryDecorTile { protected override string AssetName=>"Bays/MoonHall"; }
public sealed class AzureBayMoonHallStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/MoonHall"; protected override bool Solid=>true; }
public sealed class AzureBayRightSpire : SanctuaryDecorTile { protected override string AssetName=>"Bays/RightSpire"; }
public sealed class AzureBayRightSpireStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/RightSpire"; protected override bool Solid=>true; }
public sealed class AzureBayCrownBridge : SanctuaryDecorTile { protected override string AssetName=>"Bays/CrownBridge"; }
public sealed class AzureBayCrownBridgeStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/CrownBridge"; protected override bool Solid=>true; }
public sealed class AzureBaySilk : SanctuaryDecorTile { protected override string AssetName=>"Bays/Silk"; }
public sealed class AzureBaySilkStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Silk"; protected override bool Solid=>true; }
public sealed class AzureBayChimes : SanctuaryDecorTile { protected override string AssetName=>"Bays/Chimes"; }
public sealed class AzureBayChimesStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Chimes"; protected override bool Solid=>true; }
public sealed class AzureBayMeridian : SanctuaryDecorTile { protected override string AssetName=>"Bays/Meridian"; }
public sealed class AzureBayMeridianStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Meridian"; protected override bool Solid=>true; }
public sealed class AzureBayPendulum : SanctuaryDecorTile { protected override string AssetName=>"Bays/Pendulum"; }
public sealed class AzureBayPendulumStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Pendulum"; protected override bool Solid=>true; }
public sealed class AzureBayGarland : SanctuaryDecorTile { protected override string AssetName=>"Bays/Garland"; }
public sealed class AzureBayGarlandStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Garland"; protected override bool Solid=>true; }
public sealed class AzureBayBridgeLeft : SanctuaryDecorTile { protected override string AssetName=>"Bays/BridgeLeft"; }
public sealed class AzureBayBridgeLeftStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/BridgeLeft"; protected override bool Solid=>true; }
public sealed class AzureBayGriffinLeft : SanctuaryDecorTile { protected override string AssetName=>"Bays/GriffinLeft"; }
public sealed class AzureBayGriffinLeftStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/GriffinLeft"; protected override bool Solid=>true; }
public sealed class AzureBayDoor : SanctuaryDecorTile { protected override string AssetName=>"Bays/Door"; }
public sealed class AzureBayDoorStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Door"; protected override bool Solid=>true; }
public sealed class AzureBayGriffinRight : SanctuaryDecorTile { protected override string AssetName=>"Bays/GriffinRight"; }
public sealed class AzureBayGriffinRightStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/GriffinRight"; protected override bool Solid=>true; }
public sealed class AzureBayBridgeRight : SanctuaryDecorTile { protected override string AssetName=>"Bays/BridgeRight"; }
public sealed class AzureBayBridgeRightStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/BridgeRight"; protected override bool Solid=>true; }
public sealed class AzureBayKeystone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Keystone"; }
public sealed class AzureBayKeystoneStone : SanctuaryDecorTile { protected override string AssetName=>"Bays/Keystone"; protected override bool Solid=>true; }

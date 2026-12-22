using Microsoft.Xna.Framework;
namespace helluvia01.Content.Mechanics.Sanctuary;

internal static class SanctuaryLayout
{
    internal const int Width=960, Height=360, Axis=470, Floor=219, Gallery=206, Upper=181, Lower=241, EntryFloor=257;
    internal static readonly Point Spawn=new(Axis,EntryFloor-1);
    internal static readonly Rectangle Nave=new(413,188,112,38);
    internal static readonly Rectangle HighSanctum=new(413,155,112,33);
    internal static readonly Rectangle Residence=new(333,191,80,15);
    internal static readonly Rectangle Barracks=new(525,192,80,17);
    internal static readonly Rectangle Archive=new(333,206,80,13);
    internal static readonly Rectangle Armory=new(525,209,80,10);
    internal static readonly Rectangle Purification=new(333,219,80,22);
    internal static readonly Rectangle Trials=new(525,219,80,22);
    internal static readonly Rectangle LowerCorridor=new(413,226,112,15);
    internal static readonly Rectangle Entrance=new(413,241,112,26);
    internal static readonly Rectangle[] Rooms={Nave,HighSanctum,Residence,Barracks,Archive,Armory,Purification,Trials,LowerCorridor,Entrance};
    // Open light wells. Only the thresholds at each landing use one-way platforms.
    internal static readonly Rectangle[] Shafts={
        new(463,181,14,76),new(394,199,12,42),new(525,209,15,32)
    };
    internal static readonly Point[] Stations={
        new(477,257),new(381,219),new(564,219),new(352,241),new(480,181),
        new(557,241),new(459,219),new(374,206),new(570,209),
        new(431,206),new(500,207),new(431,219)
    };
}

#nullable enable
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record TemperedGaleProfile(
    float FlightTimePerStack = 0.05f,            // +5% времени полёта крыльев за стак (до +25%)
    float HorizontalAccelPerStack = 0.06f,       // +6% горизонтального ускорения крыльев за стак (до +30%)
    float VerticalAccelPerStack = 0.06f,         // +6% вертикального ускорения крыльев за стак (до +30%)
    float DamageReductionPenaltyPerStack = 0.03f,// -3% DR (endurance) за стак (до -15%)
    int DefensePenaltyPerStack = 7               // -7 защиты за стак (до -35)
);

public sealed class TemperedGalePerk : PerkDefinition
{
    public static readonly TemperedGaleProfile DefaultProfile = new();

    public override string DisplayName => "Tempered Gale";

    public override PerkRarity Rarity => PerkRarity.Profane;

    public override string FlavorQuote =>
        "Strip away the iron plates until the gale carries your weight—and every updraft answers your stride.";

    public override IReadOnlyList<string> BoonLines =>
    [
        "+5% wing flight time per stack (up to +25%).",
        "+6% horizontal and vertical wing acceleration per stack (up to +30%)."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "-3% damage reduction per stack (up to -15%).",
        "-7 defense per stack (up to -35)."
    ];

    public override int MaxStacks => 5;

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0)
            return;

        TemperedGaleProfile profile = DefaultProfile;

        if (player.wingTimeMax > 0)
            player.wingTimeMax = (int)(player.wingTimeMax * (1f + profile.FlightTimePerStack * stacks));

        player.endurance -= profile.DamageReductionPenaltyPerStack * stacks;
        player.statDefense -= profile.DefensePenaltyPerStack * stacks;
    }
}

internal sealed class TemperedGaleWingGlobalItem : GlobalItem
{
    public override void HorizontalWingSpeeds(Item item, Player player, ref float speed, ref float acceleration)
    {
        if (!player.TryGetModPlayer(out PerkPlayer perkPlayer))
            return;

        int stacks = perkPlayer.GetStacks(nameof(TemperedGalePerk));
        if (stacks <= 0)
            return;

        acceleration *= 1f + TemperedGalePerk.DefaultProfile.HorizontalAccelPerStack * stacks;
    }

    public override void VerticalWingSpeeds(
        Item item,
        Player player,
        ref float ascentWhenFalling,
        ref float ascentWhenRising,
        ref float maxCanAscendMultiplier,
        ref float maxAscentMultiplier,
        ref float constantAscend)
    {
        if (!player.TryGetModPlayer(out PerkPlayer perkPlayer))
            return;

        int stacks = perkPlayer.GetStacks(nameof(TemperedGalePerk));
        if (stacks <= 0)
            return;

        float mult = 1f + TemperedGalePerk.DefaultProfile.VerticalAccelPerStack * stacks;
        ascentWhenRising *= mult;
        ascentWhenFalling *= mult;
        constantAscend *= mult;
    }
}
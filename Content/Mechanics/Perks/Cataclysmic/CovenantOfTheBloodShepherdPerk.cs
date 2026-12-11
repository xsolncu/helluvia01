#nullable enable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Mechanics.Perks;

/// <summary>
/// Настраиваемые параметры пакта Covenant of the Blood Shepherd.
/// </summary>
public sealed record BloodShepherdProfile(
    int HarvestIntervalTicks = 360,       // Каждые 6 сек кадильница поглощает миньона
    int SeraphDurationTicks = 540,        // 9 сек жизни Кровавого Серафима
    int TetherCastTicks = 45,             // 0.75 сек тянется тёмная цепь ритуала
    float SeraphDamageBonus = 0.15f,      // +15% к урону Серафима
    int BloodCloudDurationTicks = 300,    // 5 сек живёт кровавое облако после взрыва
    int BloodCloudGraceTicks = 24,        // 0.4 сек задержки перед началом урона облака
    float BloodCloudRadiusPx = 115f,      // Радиус облака
    float BloodCloudSlowMultiplier = 0.62f, // Замедление игрока в облаке (-38% скорости)
    int BloodCloudDamagePerTick = 18,     // Базовый урон раз в 20 тиков
    int BloodCloudHitIntervalTicks = 20
);

public sealed class CovenantOfTheBloodShepherdPerk : PerkDefinition
{
    public static readonly BloodShepherdProfile DefaultProfile = new();

    public override string DisplayName => "Covenant of the Blood Shepherd";
    public override PerkRarity Rarity => PerkRarity.Cataclysmic;

    public override string FlavorQuote =>
        "«Swing the iron censer; let the flock bleed until the altar drinks its fill.»";

    public override IReadOnlyList<string> BoonLines => new[]
    {
        "Summons a bleeding censer overhead that tethers and consecrates one of your minions every 6s into a Blood Seraph for 9s.",
        "Blood Seraphs deal +15% increased damage and convert their attacks to Occult damage."
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        "When a Blood Seraph expires, it detonates into a lingering crimson miasma for 5s.",
        "Entering the blood cloud heavily slows your movement and inflicts periodic damage."
    };

    public override ScreenDistortionProfile PassiveDistortion => new(
        Desaturate: 0.08f,
        BlindspotIntensity: 0.10f
    );

    public override void UpdatePassive(Player player, int stacks)
    {
        if (stacks > 0 && player.TryGetModPlayer(out BloodShepherdPlayer bsp))
            bsp.ActiveProfile = DefaultProfile;
    }
}
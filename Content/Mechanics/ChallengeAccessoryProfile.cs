#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics;

public interface IChallengeAccessory
{
    ChallengeAccessoryProfile ChallengeProfile { get; }
}

public sealed record ChallengeAccessoryProfile(
    int FixedMaxLife = 100,
    bool ForceZeroDefense = true,
    bool ForceZeroEndurance = true,
    bool DisableDodgesAndSecondChance = true,
    bool SnappyMovementControl = true,
    float DamageBonus = 0.20f,
    float AttackSpeedBonus = 0.20f,
    int CritBonus = 20,
    float MoneyMultiplier = 20.0f,        // 2000% = x20
    int ExtraResourceRolls = 2,           // +2 доп. прокрутки лута = 300% (x3)
    float MiningSpeedMultiplier = 0.33f,  // +200% скорости копания (3x быстрее базы)
    float BuildSpeedBonus = 2.5f,         // Ускорение постройки арен и стен
    int ExtraTileReach = 5,
    bool FullAquaticMobility = true,
    bool FireAndHeatImmunity = true,
    bool NoFallDamage = true,
    bool AntiRoutineSenses = true,        // Spelunker + Dangersense + Hunter + Shine
    bool LootMagnetism = true,            // Увеличенный радиус подбора лута и монет
    bool CrowdControlImmunity = true,     // Иммунитет к отбрасыванию, паутине, заморозке и окаменению
    Color? AuraColor = null
);
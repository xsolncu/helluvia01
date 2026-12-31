#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Переиспользуемый набор модификаторов TOXYN для любых аксессуаров, сетов и артефактов мода.
/// </summary>
public sealed record ToxynModifierProfile(
    float AdditiveDamageBonus = 0f,
    float MultiplicativeDamageBonus = 1f,
    float DurationBonus = 0f,
    int BonusDefenseShred = 0,
    float BonusCritChance = 0f,
    bool EnableCrit = false,
    int BonusStacksOnApply = 0,
    float DetonationDamageBonus = 0f);

/// <summary>
/// Базовый профиль для всех аксессуаров, скейлящих дебафф TOXYN.
/// Каждый предмет наследует собственный sealed record, поэтому разные TOXYN-аксессуары
/// автоматически складываются в ToxynPlayer без дублирования от одинаковых копий.
/// </summary>
public abstract record ToxynAccessoryProfile(
    ToxynModifierProfile Toxyn,
    Color AccentColor,
    Color CoreColor) : AccessoryProfile;

/// <summary>
/// Blightglass Phial — Pre-Boss сундучный аксессуар (+10% урона TOXYN).
/// </summary>
public sealed record BlightglassPhialProfile(
    ToxynModifierProfile Toxyn,
    Color AccentColor,
    Color CoreColor) : ToxynAccessoryProfile(Toxyn, AccentColor, CoreColor)
{
    public static readonly BlightglassPhialProfile Default = new(
        Toxyn: new ToxynModifierProfile(AdditiveDamageBonus: 0.10f),
        AccentColor: new Color(148, 248, 42),
        CoreColor: new Color(235, 255, 194));
}

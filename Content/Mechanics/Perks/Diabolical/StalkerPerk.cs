#nullable enable
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record StalkerProfile(
    float ZeroMarksIncomingDamagePenalty = 0.16f, // +16% получаемого урона при 0 метках
    float DamagePerMark = 0.05f,                  // +5% мультипликативного урона за метку (до +20%)
    float MoveSpeedPerMark = 0.05f,               // +5% скорости передвижения за метку (до +20%)
    float AttackSpeedPerMark = 0.05f,             // +5% скорости атаки/стрельбы за метку (до +20%)
    float DamageReductionPerMark = 0.04f,         // +4% DR за метку (до +16%)
    int LethalMarkCount = 5,                      // Мгновенная казнь на 5-й метке
    int CombatTimeoutTicks = 300,                 // 5 сек после последнего урона, если нет активного босса
    float SpawnDistancePx = 440f,
    float TeleportSnapDistancePx = 1550f,
    float BaseMoveSpeedPx = 3.35f,
    float MaxCatchupSpeedPx = 6.90f,
    float CloseStalkSpeedPx = 2.95f,
    float SwingTriggerRangePx = 132f,            // Дистанция начала замаха (равна длине косы)
    float ScytheLengthPx = 128f,                  // Точная длина косы от рукава до острия (и радиус хитбокса)
    float ScytheBladeWidthPx = 26f,               // Толщина режущей кромки для проверки коллизии с хитбоксом игрока
    int WindupTicks = 20,
    int SwingDurationTicks = 14,
    int SwingActiveStartTick = 3,                 // Начало активных кадров хитбокса косы
    int SwingActiveEndTick = 10,                  // Конец активных кадров хитбокса косы
    int SwingCooldownTicks = 76
);

public sealed record StalkerVisualProfile(
    float TargetBodyHeightPx = 116f,              // Целевая высота спрайта entity в мире
    float LocalWarpRadiusPx = 300f,               // Радиус провала/искажения под entity в пикселях (~300px)
    Vector2 LocalWarpOffsetPx = default,          // Смещение центра воронки относительно центра entity (по умолчанию (0, 22))
    float ReverseFisheyeBase = -0.24f,            // Базовая сила обратного fisheye (отрицательная = пространство проваливается)
    float ReverseFisheyeSwingBonus = -0.14f,      // Дополнительное вдавливание при замахе и ударе
    float VortexWarpStrength = 0.48f,             // Сила спирального закручивания пространства под entity
    float VortexPowerScale = 0.24f,               // Множитель угла закрутки SpaceWarp
    float VortexChromaStrength = 0.0022f,         // Хроматический сдвиг на краю 300px воронки
    float ShadowSinkWidthPx = 138f,               // Ширина тёмного провала под подолом
    float ShadowSinkHeightPx = 62f,               // Высота тёмного провала под подолом
    float ShadowSinkOpacity = 0.80f,              // Плотность тёмного провала под подолом
    float AmbientErosion = 0.055f,                // Базовое тление рваной кромки балахона (ErosionDissolve)
    float MotionBlurOpacity = 0.30f,              // Прозрачность спрайтового MotionBlur шлейфа
    int MotionBlurTaps = 4,                       // Количество слоёв шлейфа движения
    float ChestVortexDiameterPx = 42f,            // Диаметр аккреционной воронки в грудной клетке
    float TetherMaxOpacity = 0.34f                // Максимальная прозрачность призрачной нити связи к игроку
)
{
    public Vector2 EffectiveWarpOffset => LocalWarpOffsetPx == default ? new Vector2(0f, 22f) : LocalWarpOffsetPx;
}

public sealed class StalkerPerk : PerkDefinition
{
    public static readonly StalkerProfile DefaultProfile = new();
    public static readonly StalkerVisualProfile DefaultVisualProfile = new();

    public override string DisplayName => "Stalker";

    public override PerkRarity Rarity => PerkRarity.Diabolical;

    public override string FlavorQuote =>
        "Four strokes whet the blade and harden the flesh; the fifth collects the debt in full.";

    public override IReadOnlyList<string> BoonLines =>
    [
        "While in combat, an invulnerable Pale Arbiter stalks you, swinging at melee range for 0 damage.",
        "Each strike brands you with a persistent Tally Mark until combat ends: gain +5% multiplicative damage, +5% movement speed, +5% attack speed, and +4% damage reduction per mark (up to 4 marks)."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "At 0 Tally Marks, you take 16% increased damage.",
        "Receiving a 5th Tally Mark executes you immediately, bypassing damage reduction."
    ];

    public override int MaxStacks => 1;
}
#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record ZenithMeridianProfile(
    int CooldownTicks = 390,                  // 6.5 сек перезарядки между лучами
    int TelegraphTicks = 39,                  // 0.65 сек прицельного телеграфа до схождения луча
    int ActiveDurationTicks = 120,            // 2.0 сек активного жгучего столба
    int HitIntervalTicks = 6,                 // 10 тиков урона в секунду (каждые 6 тиков)
    int DpsWindowTicks = 120,                 // Окно расчёта чистого DPS оружия (2.0 сек)
    float DpsMultiplierPerSecond = 1.35f,     // 135% DPS в секунду (270% суммарно за 2.0 сек)
    float MaxTickDamageWeaponMult = 6.5f,     // Потолок урона за 1 тик от базового урона активного оружия (защита от червей)
    int MinimumBaseTickDamage = 18,           // Минимальный базовый урон тика до скейла от оружия
    float PlayerSelfBurnMaxHpPerSecond = 0.12f, // 12% от Max Life игрока в секунду (без i-frames)
    float BeamHalfWidthPx = 38f,              // Полуширина хитбокса луча (полная ширина = 76 px)
    float TrackingLerp = 0.14f,               // Инерция следования луча по X за курсором
    int CombatTimeoutTicks = 240,             // 4.0 сек активности боя после нанесения/получения урона
    int ScorchCrackIntervalTicks = 8          // Интервал спавна выжженных трещин на поверхности под лучом
);

public sealed record ZenithMeridianVisualProfile(
    float PillarHeightPx = 1180f,             // Высота столба VolumetricRays от точки курсора вверх в зенит
    float PillarBaseWidthPx = 76f,            // Ширина основания столба VolumetricRays (совпадает с хитбоксом)
    float PillarSpreadAngle = 0.16f,          // Угол раскрытия светового конуса
    float PillarRayDensity = 18f,             // Плотность лучей в VolumetricRays.fxb
    float ImpactRadialDiameterPx = 210f,      // Диаметр RadialRays в точке удара луча
    float ZenithRadialDiameterPx = 175f,      // Диаметр RadialRays в верхней точке разрыва зенита
    float GroundSealRadiusPx = 46f,           // Радиус перспективы оккультного круга в точке удара
    float ImpactFocusWarpStrength = 0.42f,    // Сила локального искажения пространства в точке удара
    float ImpactWarpRadiusPx = 220f,          // Радиус искажения вокруг луча в пикселях
    float ActiveDesaturate = 0.34f            // Лёгкое выцветание мира во время работы орбитального луча
);

public sealed class ZenithMeridianPerk : PerkDefinition
{
    public static readonly ZenithMeridianProfile DefaultProfile = new();
    public static readonly ZenithMeridianVisualProfile DefaultVisualProfile = new();

    public override string DisplayName => "Pyre of the Zenith Meridian";

    public override PerkRarity Rarity => PerkRarity.Cataclysmic;

    public override string FlavorQuote =>
        "Draw the meridian across the firmament; the heavens will cleave all beneath it—including the hand that aims.";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Every 6.5s in combat, after a 0.65s telegraph, a zenith pillar descends and tracks your cursor horizontally for 2.0s.",
        "Strikes 10 times per second for 135% of your recent 2s weapon DPS per second (270% total, ignoring enemy defense) and sears the ground."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Touching the beam burns you for 12% of your Max Life per second without granting invulnerability frames.",
        "While active, heat distortion warps the air around the strike zone and drains color from the periphery."
    ];

    public override int MaxStacks => 1;

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0)
            return ScreenDistortionProfile.None;

        ZenithMeridianPlayer zp = player.GetModPlayer<ZenithMeridianPlayer>();
        if (zp.State != ZenithMeridianPlayer.MeridianState.Active)
            return ScreenDistortionProfile.None;

        float envelope = zp.ActiveEnvelope;
        if (envelope <= 0.01f)
            return ScreenDistortionProfile.None;

        ZenithMeridianVisualProfile visual = DefaultVisualProfile;
        return new ScreenDistortionProfile(
            Desaturate: visual.ActiveDesaturate * envelope,
            WorldWarp: 0f,
            FocusWarp: 0f,
            Fisheye: 0f,
            BlindspotIntensity: 0.14f * envelope,
            EdgeDepth: 0.12f * envelope
        );
    }
}
#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using static helluvia01.Content.Mechanics.MeleeStroke;
using helluvia01.Content.UI;
using helluvia01.Content.Graphics;
using ReLogic.Content;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Позволяет любому ModItem отдавать свой профиль в общие системы (IdleStance, Awakening, Tooltip, ScreenDistortion).
/// </summary>
public interface IHasWeaponProfile
{
    ModWeaponProfile? WeaponProfile { get; }
}

/// <summary>
/// Единый базовый профиль для любого оружия в моде (ближний бой, хлысты, стрелковое, оккультное).
/// </summary>
public abstract record ModWeaponProfile
{
    // --- Базовые параметры предмета ---
    public string? Texture { get; init; }
    public Point? ItemSize { get; init; }
    public int? Rarity { get; init; }
    public int? Value { get; init; }
    public int? Damage { get; init; }
    public int? Crit { get; init; }
    public float? Knockback { get; init; }
    public int? UseTicks { get; init; }
    public bool? AutoReuse { get; init; }
    public float? Scale { get; init; }
    public DamageClass? DamageType { get; init; }
    public SoundStyle? UseSound { get; init; }

    // --- Геометрия хвата и стойка в руках ---
    public Vector2? Grip { get; init; }
    public float? TipAngle { get; init; }
    public IdleStanceProfile? IdleStance { get; init; }
    public HipProfile? Hip { get; init; }

    // --- Свечение, шейдеры и визуальная плата ---
    public string? BladeGlowTexture { get; init; }
    public EffectDrawing.GlowStyleProfile? BladeGlowStyle { get; init; }
    public EffectDrawing.GlowStyleProfile? SpecialGlowStyle { get; init; }
    public Vector3? BladeLight { get; init; }
    public Color? SheenColor { get; init; }
    public ParticleStyle? Particles { get; init; }
    public ScreenDistortionProfile HeldDistortion { get; init; } = ScreenDistortionProfile.None;

    // --- Прогрессия, UI и общие боевые коллбэки ---
    public AwakeningProfile? Awakening { get; init; }
    public ItemChargesProfile? Charges { get; init; }
    public TooltipProfile? Tooltip { get; init; }
    public Action<Player>? Aura { get; init; }
    public Action<Vector2>? Hit { get; init; }
    public Action<Vector2>? Critical { get; init; }
    public Action<Vector2>? Defeat { get; init; }
    public bool? BroadcastHits { get; init; }
    public int? CriticalInterval { get; init; }

    /// <summary>
    /// Единая точка доступа к профилю любого предмета по его Item.type.
    /// </summary>
    internal static ModWeaponProfile? For(int type)
    {
        if (type < ItemID.Count || type >= ItemLoader.ItemCount)
            return null;

        ModItem item = ItemLoader.GetItem(type);
        if (item is IHasWeaponProfile profiled)
            return profiled.WeaponProfile;

        return null;
    }
}

/// <summary>
/// Профиль оружия ближнего боя с комбо-ударами, дугами и снарядами полумесяца.
/// </summary>
public sealed record MeleeWeaponProfile : ModWeaponProfile
{
    public float? HitBox { get; init; }
    public float? Length { get; init; }
    public IReadOnlyList<MeleeStroke?>? Combo { get; init; }
    public MeleeStroke? Alternate { get; init; }
    public int? ComboWindowTicks { get; init; }
    public IReadOnlyList<BladeArc?>? Arcs { get; init; }
    public CrescentProfile? Crescent { get; init; }
    public SoundStyle? SwingSound { get; init; }
    public string? ChargeTexture { get; init; }
    public TrailSettings? TipTrail { get; init; }
    public SwingDustProfile? SwingDust { get; init; }
    public LaunchEffectProfile? LaunchEffect { get; init; }
    public HeavySwingProfile? HeavySwing { get; init; }
    public EffectDrawing.SwingTrailProfile? SwingTrail { get; init; }
    public EffectDrawing.SilkSteelTrailProfile? SilkSteelTrail { get; init; }
    public HolyCrossLightProfile? HolyCrossLight { get; init; }

    internal int ComboCount => Combo is { Count: > 0 } ? Combo.Count : 1;
    internal MeleeStroke Primary(int index) => Combo is { Count: > 0 } ? Combo[index] ?? Basic : Basic;
    private static readonly MeleeStroke Basic = new();

    internal new static MeleeWeaponProfile? For(int type) =>
        ModWeaponProfile.For(type) as MeleeWeaponProfile;
}

/// <summary>
/// Профиль хлыстов и цепных клинков с шейдерным ленточным мешем (ScrollRibbon.fx).
/// </summary>
public sealed record WhipWeaponProfile : ModWeaponProfile
{
    public int Segments { get; init; } = 22;
    public float RangeMultiplier { get; init; } = 1.08f;
    public float ShootSpeed { get; init; } = 16f;
    public float MaxRibbonWidthPx { get; init; } = 8f;
    public Color RibbonDarkColor { get; init; } = new(10, 1, 4);
    public Color RibbonPrimaryColor { get; init; } = new(225, 18, 45);
    public Color RibbonCoreColor { get; init; } = new(255, 195, 205);
    public float RibbonScrollSpeed { get; init; } = 3.4f;
    public float RibbonTurbulence { get; init; } = 0.95f;
    public bool LightningSpine { get; init; } = true;

    // PNG-сегментация, блики по звеньям и шлейф взмаха
    public string? SegmentTexture { get; init; } = null;
    public string? SegmentGlowTexture { get; init; } = null;
    public int SegmentFrameCount { get; init; } = 5;
    public float SegmentScale { get; init; } = 1f;
    public int SegmentFlareInterval { get; init; } = 4;   // CrossFlare каждые N звеньев (0 = выкл)
    public float SegmentFlareScale { get; init; } = 0.65f;
    public bool ArterialTendrils { get; init; } = true;
    public float TipFlareScale { get; init; } = 1.35f;
    public EffectDrawing.SwingTrailProfile? SwingTrail { get; init; } = null;

    internal new static WhipWeaponProfile? For(int type) =>
        ModWeaponProfile.For(type) as WhipWeaponProfile;
}

/// <summary>
/// Базовый профиль для стрелкового/оккультного дистанционного оружия (легко расширяется под твой класс огнестрела).
/// </summary>
public interface ICustomFireWeapon
    {
        WeaponFireProfile FireProfile { get; }
    }

    public sealed record WeaponFireProfile : ModWeaponProfile
    {
        public string Identity { get; init; } = string.Empty;

        // Режим огня и боеприпасы (new сохраняет не-nullable тип для существующей баллистики)
        public new bool AutoReuse { get; init; } = false;
        public int AmmoType { get; init; } = AmmoID.None;
        public int AmmoSaveChance { get; init; } = 0;
        public int OverrideProjectileType { get; init; } = 0;

        // Баллистика
        public int ProjectileType { get; init; }
        public int PelletCount { get; init; } = 1;
        public float PelletSpreadY { get; init; } = 0f;
        public float SpreadDegrees { get; init; } = 0f;
        public float PelletSpeed { get; init; } = 12f;
        public int? CooldownTicks { get; init; } = null;

        // Геометрия и хват
        public Vector2? GripOffset { get; init; } = null;
        public Vector2 MuzzleOffset { get; init; }
        public Vector2? EjectionOffset { get; init; }
        public new float Scale { get; init; } = 1f;

        // Анимация отдачи в руках
        public int RecoilReturnTicks { get; init; } = 10;
        public float RecoilKickPixels { get; init; } = 4.2f;
        public float RecoilLiftPixels { get; init; } = 1.6f;
        public float RecoilKickAngle { get; init; } = 0.19f;

        // Звуки и камера
        public SoundStyle? FireSound { get; init; }
        public SoundStyle? ReadySound { get; init; }
        public float ScreenShakeStrength { get; init; } = 1.7f;
        public float ScreenShakeSpeed { get; init; } = 1f;
        public int ScreenShakeFrames { get; init; } = 15;

        // Вспышка выстрела (SpawnFlash)
        public Asset<Texture2D>? FlashTexture { get; init; }
        public int FlashCount { get; init; } = 1;
        public float FlashSpreadY { get; init; } = 0f;
        public float FlashScale { get; init; } = 1f;
        public float FlashStretchX { get; init; } = 2.55f;
        public float FlashStretchY { get; init; } = 0.95f;
        public float FlashCoreScale { get; init; } = 0.80f;
        public float FlashIntensity { get; init; } = 1.35f;
        public int FlashLifeTicks { get; init; } = 7;

        // Звёздный / анаморфный блик (Lens Flare)
        public bool EnableMuzzleFlare { get; init; } = true;
        public float FlareCrossLength { get; init; } = 52f;
        public float FlareForwardLength { get; init; } = 68f;
        public float FlareThickness { get; init; } = 5.5f;

        // Кольцо ударной волны (Shockwave Ring)
        public bool EnableMuzzleShockwave { get; init; } = true;
        public float ShockwaveStartRadius { get; init; } = 14f;
        public float ShockwaveExpandRadius { get; init; } = 38f;
        public float ShockwaveAspectX { get; init; } = 0.38f;
        public float ShockwaveTravelDistance { get; init; } = 30f;
        public float ShockwaveThickness { get; init; } = 3.6f;
        public int ShockwaveLifeTicks { get; init; } = 8;

        // Искры при пробитии врага (Exit Sparks)
        public bool EnableImpactSparks { get; init; } = true;
        public Color? ImpactSparkColor { get; init; } = null;
        public int ImpactSparkCount { get; init; } = 9;
        public float ImpactExitOffset { get; init; } = 14f;
        public float ImpactSparkSpread { get; init; } = 0.38f;
        public float ImpactSparkSpeedMin { get; init; } = 9.5f;
        public float ImpactSparkSpeedMax { get; init; } = 21f;
        public int ImpactSparkLifeMin { get; init; } = 9;
        public int ImpactSparkLifeMax { get; init; } = 15;
        public float ImpactSparkDrag { get; init; } = 0.91f;
        public float ImpactSparkGravity { get; init; } = 0.10f;

        // Геометрия и яркость игл
        public float ImpactSparkBaseLength { get; init; } = 8f;
        public float ImpactSparkVelocityLengthScale { get; init; } = 2.55f;
        public float ImpactSparkThickness { get; init; } = 3.2f;
        public float ImpactSparkCoreScale { get; init; } = 0.82f;
        public float ImpactSparkGlowScale { get; init; } = 2.1f;

        // Выходной росчерк в точке пробития
        public float ImpactExitFlashLength { get; init; } = 45f;
        public float ImpactExitFlashThickness { get; init; } = 4.2f;
        public float ImpactExitFlashCrossLength { get; init; } = 11f;

        // Гильзы и дым
        public Asset<Texture2D>? ShellTexture { get; init; }
        public float ShellScale { get; init; } = 0.85f;
        public Asset<Texture2D>? SmokeTexture { get; init; }
        public float SmokeForwardOffset { get; init; } = 0f;
        public int SmokeCount { get; init; } = 4;
        public float SmokeScale { get; init; } = 0.22f;
        public int SmokeLifeMin { get; init; } = 17;
        public int SmokeLifeMax { get; init; } = 28;

        // Удержание оружия в руках в покое (Idle / Walk)
        public bool AlwaysDrawInHand { get; init; } = false;
        public Asset<Texture2D>? HandTexture { get; init; } = null;
        public Vector2? HandGripOffset { get; init; } = null;
        public bool DualWieldInHand { get; init; } = false;
        public float IdleHoldAngle { get; init; } = 0.44f;
        public Vector2 IdleHandOffset { get; init; } = Vector2.Zero;
        public Asset<Texture2D>? GlowTexture { get; init; } = null;

        public Vector3 FlashLightColor { get; init; } = new(0.92f, 0.46f, 0.12f);
        public Color SparkColor { get; init; } = new(255, 165, 54, 0);

        public Action<Player, IEntitySource, Vector2, Vector2, int, int, float>? OnCustomShoot { get; init; }

        public Vector2 GetWorldPoint(Player player, Vector2 aim, Vector2 offsetPixels)
        {
            int facing = aim.X == 0f ? player.direction : Math.Sign(aim.X);
            Vector2 normal = new(-aim.Y, aim.X);
            Vector2 offset = aim * offsetPixels.X + normal * (offsetPixels.Y * facing * player.gravDir);
            return player.RotatedRelativePoint(player.MountedCenter) + offset * Scale;
        }

        internal new static WeaponFireProfile? For(int type) =>
            ModWeaponProfile.For(type) as WeaponFireProfile;
    }

// =========================================================================
// ВСПОМОГАТЕЛЬНЫЕ ПРОФИЛИ И СТРУКТУРЫ
// =========================================================================

public sealed record AwakeningProfile(
    int HitsRequired = 5,
    int DecayDelayTicks = 240,
    Color? BladeGlowColor = null,
    float BladeGlowIntensity = 1.0f,
    Color? BladeDarkColor = null,
    SoundStyle? AwakenSound = null,
    int PlayerAfterimageCount = 9,
    Color? PlayerAfterimageColor = null,
    float PlayerAfterimageOpacity = 0.45f,
    ScreenDistortionProfile AwakenedDistortion = default
);

public sealed record HeavySwingProfile(
    int AfterimageCount = 4,
    float AfterimageStep = 0.032f,
    Color? AfterimageColor = null,
    float AfterimageOpacity = 0.45f,
    bool WindupGlow = true,
    Color? WindupColor = null,
    int HitstopTicks = 3,
    float HitstopShake = 2.6f,
    ScreenDistortionProfile SwingDistortion = default,
    int ImpactFrameTicks = 0,
    float HitFisheyeStrength = 0f
);

public sealed record HipProfile(float? Scale = null, float? Angle = null, Vector2? Offset = null);

public sealed record BladeArc(
    string? Texture = null,
    Vector2? Top = null,
    Vector2? Bottom = null,
    float? Depth = null,
    float? Lag = null,
    float? Radius = null,
    float? Opacity = null,
    Color? Tint = null,
    bool Normalized = false,
    bool Emission = false
);

public sealed record ParticleStyle(
    string? Texture = null,
    Color? Tint = null,
    float? Scale = null,
    float? Lifetime = null,
    int? SlashCount = null,
    int? LaunchCount = null,
    int? DefeatCount = null,
    int? CriticalBurst = null,
    int? HitSparks = null,
    int? CriticalSparks = null,
    int? AuraInterval = null,
    string? SmallPetal = null,
    string? LargePetal = null,
    string? Flower = null,
    string? Spark = null,
    string? CriticalSprite = null,
    int? SwingCount = null,
    int? AuraCount = null,
    float? AuraRadius = null
);

public sealed record CrescentProfile(
    float? Speed = null,
    float? ForwardAcceleration = null,
    Vector2? Acceleration = null,
    int? Lifetime = null,
    float? DamageMultiplier = null,
    CrescentHitbox? Hitbox = null,
    int? Penetrate = null,
    int? HitCooldown = null,

    bool? TileCollision = null,
    bool? BloomOnHit = null,
    bool? BloomOnTile = null,
    float? BloomDamage = null,
    BloomProfile? Bloom = null,

    string? Texture = null,
    float? Opacity = null,
    string? Ribbon = null,
    string? EndParticle = null,
    int? EndParticleCount = null,
    float? EndParticleLifetime = null,
    SoundStyle? LaunchSound = null,

    float? ArcScale = null,
    float? StartScale = null,
    int? ExpandTicks = null,
    int? FadeInTicks = null,
    int? FadeOutTicks = null,

    Vector3? Light = null,
    Color? Tint = null,
    string? GlowTexture = null,
    Color? GlowTint = null,
    float? GlowIntensity = null,
    float? GlowScale = null,

    Color? TrailStartColor = null,
    Color? TrailEndColor = null,
    string? EdgeTrailTexture = null,
    Color? EdgeTrailColor = null,
    Vector2? EdgeTrailOffset = null,
    float? EdgeTrailWidth = null,
    int? EdgeTrailLength = null,
    string? EdgeSparkTexture = null,
    Color? EdgeSparkColor = null,
    Color? EdgeSparkCoreColor = null,
    float? EdgeSparkFadeInTicks = null,
    float? EdgeSparkScale = null,

    float VibrationStrength = 1.0f,
    int EdgeSparkCrownCount = 1,
    float EdgeSparkCrownSpread = 0.55f,
    float EdgeSparkSideScaleRatio = 0.76f,
    float EdgeSparkPulseAmplitude = 0.20f,
    float EdgeSparkPulseSpeed = 0.75f,

    ShockwaveProfile? Shockwave = null,
    CrescentDustProfile? FlightDust = null,
    CrescentDeathFlashProfile? DeathFlash = null,
    ImpactSlash? ImpactSlash = null,
    EffectDrawing.GlowStyleProfile? GlowStyle = null,
    CrescentHeatProfile? HeatDistortion = null
);

public readonly record struct CrescentHeatProfile(
    float Intensity = 1.8f,
    float ForwardOffset = 9f,
    float Thickness = 12f,
    float MinThickness = 22f
);

public sealed record ImpactSlash(
    string Texture,
    float Length = 145f,
    float Width = 34f,
    int Duration = 16,
    float AngleJitter = 0.45f,
    Color? DarkColor = null,
    Color? Color = null,
    Color? CoreColor = null
);

public sealed record CrescentDeathFlashProfile(
    string Texture,
    float Scale = 1.0f,
    float Opacity = 1.0f,
    int Duration = 18,
    Color? Color = null,
    Color? DarkColor = null,
    Color? CoreColor = null,
    float RotationSpeed = 0f,
    bool InheritProjectileAngle = true
);

public sealed record CrescentHitbox(
    float NoseOffset = 6f,
    float TailOffset = -13f,
    float HalfWidth = 22f,
    float Thickness = 12f,
    bool ScaleWithArc = true,
    int TileHitboxSize = 20
);

public sealed record CrescentDustProfile(
    int DustType = 5,
    int CountPerTick = 23,
    float Scale = 1.25f,
    float VelocityInherit = 0.25f,
    float SpreadSpeed = 2.4f,
    bool NoGravity = true,
    bool ReverseFlow = false
);

public sealed record ShockwaveProfile(
    string? Texture = null,
    Color? Color = null,
    float ForwardOffset = 14f,
    Vector2? Scale = null,
    float Opacity = 0.25f,
    bool Emission = true
);

public sealed record BloomProfile(
    float Radius,
    int Lifetime,
    string Texture,
    string? Spark = null,
    SoundStyle? Sound = null,
    Vector3? Light = null,
    Color? Tint = null,
    Color? GlowTint = null,
    float Scale = 1f,
    int SpikeCount = 0,
    string? SpikeTexture = null,
    string? SpikeGlowTexture = null,
    float SpikeScale = 1f,
    float SpikeSpread = 1.30f,
    bool SpikesOutward = true,
    int ImplosionTicks = 0,
    string? FlashTexture = null,
    string? RiftTexture = null,
    Color? DarkColor = null,
    int RayCount = 0,
    float ShockwaveScale = 1f
);

public enum SwingCurve
{
    Standard,
    HeavyAxe
}

public sealed record MeleeStroke(
    float? Ready = null,
    float? Drawn = null,
    float? Follow = null,
    float? Rest = null,
    float? WindupEnd = null,
    float? CutEnd = null,
    bool? ContactDamage = null,
    float? ActionTime = null,
    int? ParticleCount = null,
    IReadOnlyList<BladeArc?>? Arcs = null,
    TrailSettings? TipTrail = null,
    SwingCurve Curve = SwingCurve.Standard,
    EffectDrawing.SwingTrailProfile? SwingTrail = null,
    EffectDrawing.SilkSteelTrailProfile? SilkSteelTrail = null,
    float ReachExtend = 0f,
    float PerspectiveTilt = 0f,
    float FullSpinTurns = 0f)
{
    internal float Start => Math.Clamp(WindupEnd ?? .22f, .001f, .998f);
    internal float End => Math.Clamp(CutEnd ?? .73f, Start + .001f, .999f);

    public float AngleAt(float t)
    {
        float spinOffset = FullSpinTurns * MathHelper.TwoPi;
        float readyAngle = (Ready ?? .18f) - spinOffset;
        float drawnAngle = Drawn ?? 1.5f;
        float followAngle = Follow ?? -1.47f;
        float restAngle = Rest ?? -.65f;

        if (Curve == SwingCurve.HeavyAxe)
        {
            if (t < Start)
            {
                float u = Math.Clamp(t / Start, 0f, 1f);
                float windup = FullSpinTurns != 0f
                    ? MathHelper.SmoothStep(0f, 1f, u)
                    : 1f - MathF.Pow(1f - u, 2.6f);
                return MathHelper.Lerp(readyAngle, drawnAngle, windup);
            }
            if (t < End)
            {
                float u = Math.Clamp((t - Start) / (End - Start), 0f, 1f);
                float accel = u < 0.55f
                    ? 0.55f * MathF.Pow(u / 0.55f, 2.35f)
                    : 1f - 0.45f * MathF.Pow((1f - u) / 0.45f, 2.1f);
                return MathHelper.Lerp(drawnAngle, followAngle, accel);
            }
            else
            {
                float u = Math.Clamp((t - End) / (1f - End), 0f, 1f);
                float followThrough = 1f - MathF.Pow(1f - u, 3f);
                return MathHelper.Lerp(followAngle, restAngle, followThrough);
            }
        }

        if (t < Start)
            return MathHelper.SmoothStep(readyAngle, drawnAngle, t / Start);
        if (t < End)
            return MathHelper.SmoothStep(drawnAngle, followAngle, (t - Start) / (End - Start));
        return MathHelper.SmoothStep(followAngle, restAngle, (t - End) / (1f - End));
    }

    public sealed record SwingDustProfile(
        int PrimaryDustType,
        int? SecondaryDustType = null,
        int CountPerTick = 3,
        float Scale = 1.25f,
        float MinBladeRatio = 0.55f,
        float MaxBladeRatio = 1.05f,
        float TangentialSpeed = 4.0f,
        bool PrimaryNoGravity = true,
        bool SecondaryNoGravity = false
    );

    public sealed record LaunchEffectProfile(
        string? FlashTexture = null,
        float PunchStrength = 0f,
        int PunchFrames = 10,
        float FlashOpacity = 1f,
        float FlashScale = 0f,
        int FlashDuration = 16,
        Color? FlashColor = null,
        Color? FlashDarkColor = null,
        Color? FlashCoreColor = null,
        int? DustType = null,
        int DustCount = 14,
        float DustSpeed = 6.5f,
        float DustScale = 1.4f,
        float TipSparkOpacity = 1f,
        float TipSparkScale = 1f
    );

    public sealed record IdleStanceProfile(
        float BladeAngle = 2.15f,
        Vector2 HandOffset = default,
        float ArmAngleOffset = 0f,
        bool TwoHanded = false,
        float BreathAmplitude = 0.045f,
        float BreathSpeed = 2.6f,
        int PostComboFlourishTicks = 0,
        float FlourishSpins = 1.0f,
        bool ShowGlowInIdle = false,
        float IdleGlowIntensity = 0.45f,
        float? ArmAngle = null,
        bool PrayerLevitation = false,
        float HoverMaxSpeed = 6.2f,
        float HoverAcceleration = 0.34f,
        Vector2? PrayerCrossOffset = null,          // Смещение точки хвата (X — перед игроком, Y — по вертикали)
        float PrayerCrossAngle = MathHelper.PiOver2 // Pi/2 — вертикальный крест длинным клинком вниз
    );
}
#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed record SilkSteelShaderConfig(
    bool Enabled = true,
    Color OuterInkColor = default,
    Color MidSteelColor = default,
    Color CoreEdgeColor = default,
    float FlowSpeed = 1.25f,
    float InkTurbulence = 0.75f,
    float SilkThreadDensity = 26f,
    float EdgeSharpness = 5.5f,
    float Opacity = 0.94f
);

public sealed record DuelistGraceProfile(
    // 1. Шейдер шёлковой стали и туши
    SilkSteelShaderConfig Shader,

    // 2. Дуэльная стойка покоя и прокрут кистью после 4-го удара
    bool EnableIdleStance = true,
    float IdleBladeAngle = 2.18f,
    Vector2 IdleHandOffset = default,
    int PostComboFlourishTicks = 18,
    float FlourishSpins = 1.0f,

    // 3. Звезда на кончике лезвия перед окончанием удара в комбо
    bool EnableComboTipStar = true,
    float ComboTipStarSizePx = 38f,
    float ComboTipStarStartProgress = 0.52f,
    Color ComboTipStarColor = default,

    // 4. Серебряная искра в точке пересечения X-комбо
    bool EnableXCrossFlare = true,
    float XFlareForwardOffset = 58f,
    float XFlareMaxLengthPx = 108f,
    float XFlareThicknessPx = 11f,
    int XFlareDurationTicks = 14,
    Color XFlareDarkColor = default,
    Color XFlareGlowColor = default,
    Color XFlareCoreColor = default,

    // 5. Призрачный шаг (Ghost-Step Afterimages) на 360° и в танце
    int SpinGhostCount = 4,
    float SpinGhostOpacity = 0.36f,
    Color GhostTint = default,

    // 6. Тонкие воздушные иглы
    int WindNeedlesPerTick = 2,
    float WindNeedleLengthPx = 22f,
    float WindNeedleThicknessPx = 1.6f,
    float WindNeedleSpeed = 5.4f,

    // 7. Параметры вихря на ПКМ
    float DanceRadiusScale = 1.48f,
    float DanceForwardOffset = 34f,
    int DanceSlashInterval = 3,
    float DanceBaseTrailOpacity = 0.14f,
    int DanceHitCooldown = 4,
    float TipStreakWidthPx = 3.4f,
    float TipStreakArcRatio = 0.42f,
    float TipStreakOpacity = 0.96f,

    // 8. Вакуумный финишер при отпускании ПКМ
    bool EnableVacuumFinisher = true,
    int MinDanceTicksForFinisher = 12,
    int VacuumPullTicks = 8,
    int FinisherSlashTicks = 16,
    float FinisherDamageMultiplier = 3.6f,
    float FinisherRadius = 290f,
    float FinisherShake = 8.0f,

    // 9. Боевая механика дуэлянта (ЛКМ стаки + ПКМ метки)
    float CadenceDamageBonusPerHit = 0.05f,    // +5% урона по цели за каждый удар ЛКМ
    float CadenceDamageReductionPerHit = 0.05f,// -5% урона от цели за каждый удар ЛКМ
    int MaxCadenceStacks = 12,                 // Максимум стаков ЛКМ (10 = ±50%)
    int CadenceDurationTicks = 300,            // 5 сек без ударов сбрасывают ритм
    float MarkFinisherBonusPerTick = 0.2f,    // +20% урона финишера ПКМ за каждую метку
    float MarkDamageReductionPerTick = 0.002f, // -0.5% урона от цели за каждую метку
    int MaxVajraMarks = 333,                    // Максимум меток ПКМ (50 = +100% финишер / -25% входящего)
    int MarkDurationTicks = 360,               // 6 сек жизни меток на цели
    float MaxTotalDamageReduction = 0.70f      // Общий потолок снижения входящего урона (70%)
);

public sealed class VajraDuelistBlade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/VajraDuelistBlade/VajraDuelistBlade";

    // =========================================================================
    // ЦЕНТРАЛЬНАЯ НАСТРОЙКА ВСЕХ ЭФФЕКТОВ ГРАЦИИ, ШЕЙДЕРА И БОЕВОЙ МЕХАНИКИ
    // =========================================================================
    public static readonly DuelistGraceProfile Grace = new(
        Shader: new SilkSteelShaderConfig(
            Enabled: true,
            OuterInkColor: new Color(14, 17, 26),
            MidSteelColor: new Color(155, 188, 232),
            CoreEdgeColor: new Color(248, 252, 255),
            FlowSpeed: 1.45f,
            InkTurbulence: 0.72f,
            SilkThreadDensity: 26f,
            EdgeSharpness: 6.4f,
            Opacity: 0.62f
        ),

        EnableIdleStance: true,
        IdleBladeAngle: 2.16f,
        IdleHandOffset: new Vector2(-4f, 3f),
        PostComboFlourishTicks: 18,
        FlourishSpins: 1.0f,

        EnableComboTipStar: true,
        ComboTipStarSizePx: 40f,
        ComboTipStarStartProgress: 0.50f,
        ComboTipStarColor: new Color(210, 232, 255),

        EnableXCrossFlare: true,
        XFlareForwardOffset: 56f,
        XFlareMaxLengthPx: 112f,
        XFlareThicknessPx: 11.5f,
        XFlareDurationTicks: 14,
        XFlareDarkColor: new Color(14, 18, 28),
        XFlareGlowColor: new Color(165, 200, 245),
        XFlareCoreColor: new Color(250, 253, 255),

        SpinGhostCount: 4,
        SpinGhostOpacity: 0.36f,
        GhostTint: new Color(160, 195, 240),

        WindNeedlesPerTick: 2,
        WindNeedleLengthPx: 22f,
        WindNeedleThicknessPx: 1.6f,
        WindNeedleSpeed: 5.6f,

        DanceRadiusScale: 1.48f,
        DanceForwardOffset: 34f,
        DanceSlashInterval: 3,
        DanceBaseTrailOpacity: 0.14f,
        DanceHitCooldown: 5,
        TipStreakWidthPx: 3.4f,
        TipStreakArcRatio: 0.42f,
        TipStreakOpacity: 0.96f,

        EnableVacuumFinisher: true,
        MinDanceTicksForFinisher: 12,
        VacuumPullTicks: 8,
        FinisherSlashTicks: 16,
        FinisherDamageMultiplier: 2.6f,
        FinisherRadius: 290f,
        FinisherShake: 6.0f,

        CadenceDamageBonusPerHit: 0.05f,
        CadenceDamageReductionPerHit: 0.05f,
        MaxCadenceStacks: 12,
        CadenceDurationTicks: 300,
        MarkFinisherBonusPerTick: 0.4f,
        MarkDamageReductionPerTick: 0.002f,
        MaxVajraMarks: 333,
        MarkDurationTicks: 360,
        MaxTotalDamageReduction: 0.70f
    );

    private static readonly EffectDrawing.SwingTrailProfile SteelSwingTrail = new(
        OuterColor: new Color(18, 22, 32),
        MidColor: new Color(145, 175, 215),
        CoreColor: new Color(242, 248, 255),
        InnerRadiusRatio: 0.22f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 4.15f,
        Opacity: 0.95f
    );

    private static readonly EffectDrawing.SwingTrailProfile Spin360Trail = SteelSwingTrail with
    {
        OuterRadiusRatio = 1.25f,
        ArcLengthRadians = 6.20f
    };

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        SilkSteelTrail = new EffectDrawing.SilkSteelTrailProfile(
            OuterInkColor: new Color(14, 17, 26),
            MidSteelColor: new Color(155, 188, 232),
            CoreEdgeColor: new Color(248, 252, 255),
            InnerRadiusRatio: 0.62f,
            OuterRadiusRatio: 1.12f,
            ArcLengthRadians: 2.65f,
            FlowSpeed: 1.45f,
            InkTurbulence: 0.72f,
            SilkThreadDensity: 26f,
            EdgeSharpness: 6.4f,
            Opacity: 0.62f
        ),
        IdleStance = new(
            BladeAngle: 2.16f,
            HandOffset: new Vector2(-4f, 3f),
            TwoHanded: false,
            BreathAmplitude: 0.045f,
            PostComboFlourishTicks: 18,
            FlourishSpins: 1.0f
        ),
        Tooltip = new(
            PrimaryColor: new Color(210, 225, 245),
            DarkColor: new Color(24, 28, 40),
            HighlightColor: new Color(255, 255, 255),
            AuraColor: new Color(130, 160, 205),
            OutlineColor: new Color(12, 14, 20),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.8f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 430f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Duelist's Cadence", new Color(195, 215, 245)),
                TooltipEntry.Text("Performs a 4-strike X-cross and 360° waltz. Each consecutive hit against a foe\ngrants +5% damage dealt and -5% damage taken from it up to 12 stacks (resets when hurt)."),

                TooltipEntry.Ability("RMB (Hold) — Twin-Blade Tempest", new Color(220, 235, 255)),
                TooltipEntry.Text("Unleashes an omni-planar flurry that applies Vajra Marks on each hit (-0.2% damage\ntaken per mark). Releasing detonates all marks for +20% finisher damage per mark."),

                TooltipEntry.Quote(
                    "«Four obsidian eyes watch the arc; a second shadow answers the dance.»"
                )
            }
        ),

        Texture = AssetPath,
        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 16),
        Damage = 135,
        Crit = 14,
        Knockback = 4.8f,
        UseTicks = 17,
        AutoReuse = true,

        Grip = new Vector2(64, 192),
        TipAngle = -MathHelper.PiOver4,
        Length = 261f,
        Scale = 0.47f,

        SwingTrail = SteelSwingTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 120f,
            RadiusAt = static (t, _) => (1.8f + 9.5f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(235, 245, 255, 210), new Color(60, 80, 115, 0), t)
        },

        HeavySwing = new(
            AfterimageCount: 6,
            AfterimageStep: 0.024f,
            AfterimageColor: new Color(35, 42, 60),
            AfterimageOpacity: 0.42f,
            WindupGlow: false,
            HitstopTicks: 2,
            HitstopShake: 2.2f
        ),

        SwingSound = SoundID.Item71 with { Pitch = 0.24f, PitchVariance = 0.12f, Volume = 0.65f },
        BladeLight = new Vector3(0.55f, 0.65f, 0.80f),
        SheenColor = new Color(235, 245, 255),
        ChargeTexture = "helluvia01/Content/Assets/SolarisExecutioner/SolarisStarGlow",

        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.85f, Drawn: -2.65f, Follow: 2.15f, Rest: 1.45f,
                WindupEnd: 0.16f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.54f,
                ReachExtend: 14f
            ),
            new(
                Ready: 1.75f, Drawn: 2.60f, Follow: -2.20f, Rest: -1.45f,
                WindupEnd: 0.15f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.54f,
                ReachExtend: 14f
            ),
            new(
                Ready: -2.60f, Drawn: -3.40f, Follow: 3.40f, Rest: 2.45f,
                WindupEnd: 0.17f, CutEnd: 0.82f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.74f,
                ReachExtend: 18f,
                SwingTrail: Spin360Trail
            ),
            new(
                Ready: 2.60f, Drawn: 3.40f, Follow: -3.40f, Rest: -2.45f,
                WindupEnd: 0.17f, CutEnd: 0.82f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.74f,
                ReachExtend: 18f,
                SwingTrail: Spin360Trail
            )
        },

        ComboWindowTicks = 32
    };

    private int _lmbStrokeTracker;
    private int _lastAttackTime;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void HoldItem(Player player)
    {
        base.HoldItem(player);
        if (Grace.EnableIdleStance)
            Item.noUseGraphic = true;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<WaterfowlBladeDance>()] > 0)
            return false;

        bool isRightClick = player.altFunctionUse == 2;
        Item.channel = isRightClick;
        Item.noUseGraphic = true;

        if (isRightClick)
            return true;

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            _lmbStrokeTracker = 0;
            if (player.whoAmI == Main.myPlayer)
            {
                Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<WaterfowlBladeDance>(),
                    (int)MathF.Round(damage * 0.78f),
                    knockback * 0.65f,
                    player.whoAmI,
                    ai0: Type
                );
            }
            return false;
        }

        if ((int)Main.GameUpdateCount - _lastAttackTime > (Profile.UseTicks ?? 17) + (Profile.ComboWindowTicks ?? 32))
            _lmbStrokeTracker = 0;

        int stroke = _lmbStrokeTracker;
        _lmbStrokeTracker = (_lmbStrokeTracker + 1) % 4;
        _lastAttackTime = (int)Main.GameUpdateCount;

        Vector2 aimDir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        player.GetModPlayer<DuelistGracePlayer>().NotifyLmbStroke(stroke, aimDir, Profile.UseTicks ?? 17, Grace);

        if (stroke == 3 && Profile.IdleStance is { PostComboFlourishTicks: > 0 } stance)
            player.GetModPlayer<MeleeIdleStancePlayer>().TriggerFlourish((Profile.UseTicks ?? 17) + stance.PostComboFlourishTicks);

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }
}
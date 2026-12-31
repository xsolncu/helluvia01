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

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Sirocco Fang — Tier 1 (Post-Desert Scourge / Grand Thunder Bird) двуручный криволинейный скимитар.
/// ЛКМ: 4-ударное комбо (4-й удар — 360° вертикальный разруб). Каждое попадание ЛКМ сокращает КД зарядов ПКМ на 2 сек.
/// ПКМ (3 заряда, КД 8 сек): Быстрое сальто назад с далёким разрезом вперёд -> стойка -> резкий рывок на 300px к курсору (+250% урона).
/// </summary>
public sealed class SiroccoFang : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/SiroccoFang/SiroccoFang";
    public const string GlowAssetPath = "helluvia01/Content/Assets/SiroccoFang/SiroccoFang_Glow";

    private static readonly Color BasaltDark = new(28, 16, 8);
    private static readonly Color SandAmber = new(245, 168, 52);
    private static readonly Color OasisCyan = new(44, 232, 214);
    private static readonly Color SunCrest = new(255, 246, 215);

    private static readonly EffectDrawing.SwingTrailProfile DesertTrail = new(
        OuterColor: BasaltDark,
        MidColor: SandAmber,
        CoreColor: SunCrest,
        InnerRadiusRatio: 0.24f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 3.95f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SwingTrailProfile Vertical360Trail = DesertTrail with
    {
        MidColor = OasisCyan,
        OuterRadiusRatio = 1.32f,
        ArcLengthRadians = 6.15f,
        Opacity = 1.0f
    };

    private static readonly EffectDrawing.SilkSteelTrailProfile DesertSilkTrail = new(
        OuterInkColor: BasaltDark,
        MidSteelColor: OasisCyan,
        CoreEdgeColor: SunCrest,
        InnerRadiusRatio: 0.54f,
        OuterRadiusRatio: 1.14f,
        ArcLengthRadians: 2.75f,
        FlowSpeed: 1.75f,
        InkTurbulence: 0.85f,
        SilkThreadDensity: 24f,
        EdgeSharpness: 5.8f,
        Opacity: 0.74f
    );

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: OasisCyan,
            SecondaryColor: OasisCyan,
            Intensity: 3.10f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.52f,
            CoreOpacity: 1.55f,
            PulseSpeed: 7.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.45f, 0.85f, 0.78f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 2, silver: 20),
        Damage = 28,
        Crit = 10,
        Knockback = 5.8f,
        UseTicks = 19,
        AutoReuse = true,

        Grip = new Vector2(63f, 195f),
        TipAngle = -0.7979f,
        Length = 264f,
        Scale = 0.56f,
        HitBox = 24f,

        SwingTrail = DesertTrail,
        SilkSteelTrail = DesertSilkTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 135f,
            RadiusAt = static (t, _) => (2.0f + 10.5f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(88, 244, 224, 220), new Color(165, 92, 24, 0), t)
        },

        BladeLight = new Vector3(0.48f, 0.82f, 0.72f),
        SheenColor = OasisCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.05f, PitchVariance = 0.14f, Volume = 0.78f },

        HeavySwing = new(
            AfterimageCount: 6,
            AfterimageStep: 0.025f,
            AfterimageColor: new Color(68, 42, 16),
            AfterimageOpacity: 0.45f,
            WindupGlow: true,
            WindupColor: OasisCyan,
            HitstopTicks: 2,
            HitstopShake: 2.6f
        ),

        IdleStance = new(
            BladeAngle: 2.26f,
            HandOffset: new Vector2(-5f, 3f),
            TwoHanded: true,
            BreathAmplitude: 0.04f,
            BreathSpeed: 2.4f,
            PostComboFlourishTicks: 16,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        // 3 заряда ПКМ, 8 сек перезарядка каждого заряда (-2 сек за попадание ЛКМ!)
        Charges = new ItemChargesProfile(
            MaxCharges: 3,
            RechargeTicks: 8 * 60,
            UseCooldownTicks: 20,
            ReadyLabel: "Sirocco Vault",
            ReadyColor: OasisCyan
        ),

        VfxLayers = new IMeleeSwingLayer[]
        {
            new LiquidElementBladeLayer(
                DarkColor: BasaltDark,
                MidColor: SandAmber,
                CoreColor: SunCrest,
                WidthPx: 44f,
                LengthMultiplier: 1.22f,
                FlowSpeed: 6.0f,
                Turbulence: 1.15f,
                Heat: 0.32f
            ),
            new SwingParticleEmitterLayer(
                PrimaryStyle: EffectDrawing.SiroccoSandNeedleParticle,
                SecondaryStyle: EffectDrawing.SiroccoOasisStarParticle,
                CountPerTick: 2,
                TangentialSpeed: 6.8f
            ),
            new TipStarFlareLayer(
                SizePx: 38f,
                StartProgress: 0.48f,
                HaloColor: OasisCyan,
                CoreColor: SunCrest
            ),
            new CinematicHitPunchLayer(
                GlowColor: OasisCyan,
                CoreColor: SunCrest,
                HitSparkStyle: EffectDrawing.SiroccoOasisStarParticle,
                HitShake: 2.6f
            ),
            // -2 секунды (120 тиков) к восстановлению зарядов ПКМ за каждое попадание ЛКМ!
            new ReduceChargeCooldownOnHitLayer(ReductionTicks: 2 * 60)
        },

        ComboWindowTicks = 34,
        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.85f, Drawn: -2.55f, Follow: 1.95f, Rest: 1.30f,
                WindupEnd: 0.16f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                ReachExtend: 14f
            ),
            new(
                Ready: 1.70f, Drawn: 2.45f, Follow: -2.15f, Rest: -1.35f,
                WindupEnd: 0.16f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.56f,
                ReachExtend: 20f,
                DamageMultiplier: 1.12f
            ),
            new(
                Ready: -1.75f, Drawn: -2.40f, Follow: 2.10f, Rest: 1.40f,
                WindupEnd: 0.17f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.30f,
                ReachExtend: 22f,
                DamageMultiplier: 1.18f
            ),
            new(
                Ready: -1.35f, Drawn: -2.35f, Follow: 1.95f, Rest: 1.15f,
                WindupEnd: 0.28f, CutEnd: 0.78f, ActionTime: 0.52f,
                Curve: SwingCurve.HeavyAxe,
                FullSpinTurns: 1.0f,
                ReachExtend: 30f,
                DamageMultiplier: 1.50f,
                KnockbackMultiplier: 1.35f,
                SwingTrail: Vertical360Trail,
                OnActionCustom: static ctx =>
                {
                    if (ctx.Projectile.owner != Main.myPlayer)
                        return;

                    Vector2 aimDir = ctx.AimAngle.ToRotationVector2();
                    Projectile.NewProjectile(
                        ctx.Projectile.GetSource_FromThis(),
                        ctx.Owner.MountedCenter + aimDir * 36f,
                        aimDir * 19f,
                        ModContent.ProjectileType<SiroccoSandWave>(),
                        (int)MathF.Round(ctx.Projectile.damage * 0.95f),
                        ctx.Projectile.knockBack * 0.75f,
                        ctx.Projectile.owner,
                        ai0: 0f
                    );
                }
            )
        },

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SandAmber,
            DarkColor: new Color(46, 26, 10),
            HighlightColor: SunCrest,
            AuraColor: OasisCyan,
            OutlineColor: new Color(18, 10, 4),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.8f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 475f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Desert Scourge • Melee", SandAmber),

                TooltipEntry.Ability("LMB — Samoom Combo", SandAmber),
                TooltipEntry.Text("4-step greatsword combo. Each hit reduces RMB charge cooldown by [c/2CE8D6:2s]."),

                TooltipEntry.Ability("RMB (3 Charges • 8s) — Sirocco Vault", OasisCyan),
                TooltipEntry.Text("Backflip wave into a cursor lunge uppercut for [c/FFF6D7:+250% damage] with safe rebound on hit."),

                TooltipEntry.Quote(
                    "«Step back with the wind; return before the dust settles.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<SiroccoVaultHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);

        return base.CanUseItem(player);
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();

            if (player.whoAmI == Main.myPlayer)
            {
                Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<SiroccoVaultHoldout>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    ai0: Type
                );
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.FossilOre, 12)
            .AddIngredient(ItemID.Amber, 5);

        int stormlion = MeleeCrossMod.CalamityItem("StormlionMandible", "SeaPrism");
        int thoriumSand = MeleeCrossMod.ThoriumItem("SandstoneIngot", "Talon");
        int crossMat = stormlion > 0 ? stormlion : thoriumSand;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 6, ItemID.AntlionMandible, 6);

        r.AddTile(TileID.Anvils).Register();
    }
}

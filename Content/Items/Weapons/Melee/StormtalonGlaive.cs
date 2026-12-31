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

public sealed class StormtalonGlaive : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/StormtalonGlaive/StormtalonGlaive";
    public const string GlowAssetPath = "helluvia01/Content/Assets/StormtalonGlaive/StormtalonGlaive_Glow";

    private static readonly Color StormDark = new(14, 18, 34);
    private static readonly Color StormAmber = new(255, 192, 54);
    private static readonly Color ElectricCyan = new(92, 228, 255);
    private static readonly Color BoltWhite = new(252, 254, 244);

    private static readonly EffectDrawing.SwingTrailProfile StormSwingTrail = new(
        OuterColor: StormDark,
        MidColor: ElectricCyan,
        CoreColor: BoltWhite,
        InnerRadiusRatio: 0.30f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 3.90f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile StormSilkTrail = new(
        OuterInkColor: StormDark,
        MidSteelColor: StormAmber,
        CoreEdgeColor: BoltWhite,
        InnerRadiusRatio: 0.56f,
        OuterRadiusRatio: 1.15f,
        ArcLengthRadians: 2.75f,
        FlowSpeed: 2.0f,
        InkTurbulence: 0.78f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.4f,
        Opacity: 0.78f
    );

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricCyan,
            SecondaryColor: ElectricCyan,
            Intensity: 3.15f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.60f,
            PulseSpeed: 9.2f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.45f, 0.85f, 1.05f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 2, silver: 60),
        Damage = 31,
        Crit = 12,
        Knockback = 5.2f,
        UseTicks = 20,
        AutoReuse = true,

        Grip = new Vector2(91f, 164f),
        TipAngle = -0.7981f,
        Length = 222f,
        Scale = 0.60f,
        HitBox = 24f,

        SwingTrail = StormSwingTrail,
        SilkSteelTrail = StormSilkTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 145f,
            RadiusAt = static (t, _) => (2.0f + 10f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 224, 110, 220), new Color(30, 145, 225, 0), t)
        },

        BladeLight = new Vector3(0.48f, 0.86f, 1.10f),
        SheenColor = ElectricCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.24f, PitchVariance = 0.14f, Volume = 0.78f },

        HeavySwing = new(
            AfterimageCount: 6,
            AfterimageStep: 0.024f,
            AfterimageColor: new Color(24, 34, 66),
            AfterimageOpacity: 0.44f,
            WindupGlow: true,
            WindupColor: ElectricCyan,
            HitstopTicks: 2,
            HitstopShake: 2.4f
        ),

        IdleStance = new(
            BladeAngle: 2.12f,
            HandOffset: new Vector2(-4f, 4f),
            TwoHanded: true,
            BreathAmplitude: 0.035f,
            BreathSpeed: 2.6f,
            PostComboFlourishTicks: 16,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 4 * 60 + 30,
            UseCooldownTicks: 20,
            ReadyLabel: "Tempest Spiral",
            ReadyColor: StormAmber
        ),

        VfxLayers = new IMeleeSwingLayer[]
        {
            new VoltaicSurgeBladeLayer(
                DarkColor: StormDark,
                ArcColor: StormAmber,
                CoreColor: BoltWhite,
                WidthPx: 38f,
                Jaggedness: 0.52f,
                BoltFreq: 7.5f,
                SnapRate: 20f,
                DrawChordArc: true
            ),
            new SwingParticleEmitterLayer(
                PrimaryStyle: EffectDrawing.StormNeedleParticle,
                SecondaryStyle: EffectDrawing.StormtalonAmberNeedleParticle,
                CountPerTick: 2,
                TangentialSpeed: 7.2f
            ),
            new TipStarFlareLayer(
                SizePx: 40f,
                StartProgress: 0.46f,
                HaloColor: ElectricCyan,
                CoreColor: BoltWhite
            ),
            new CinematicHitPunchLayer(
                GlowColor: ElectricCyan,
                CoreColor: BoltWhite,
                HitSparkStyle: EffectDrawing.StormStarParticle,
                HitShake: 2.5f
            )
        },

        ComboWindowTicks = 36,
        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.55f, Drawn: -2.25f, Follow: 1.85f, Rest: 1.25f,
                WindupEnd: 0.16f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                ReachExtend: 28f
            ),
            new(
                Ready: 1.55f, Drawn: 2.35f, Follow: -2.05f, Rest: -1.30f,
                WindupEnd: 0.16f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.48f,
                ReachExtend: 34f,
                DamageMultiplier: 1.12f
            ),
            new(
                Ready: -1.85f, Drawn: -2.65f, Follow: 2.25f, Rest: 1.45f,
                WindupEnd: 0.18f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.32f,
                ReachExtend: 38f,
                DamageMultiplier: 1.22f
            ),
            new(
                Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f,
                WindupEnd: 0.2f, CutEnd: 0.8f
            )
        },

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: StormAmber,
            DarkColor: new Color(24, 30, 56),
            HighlightColor: BoltWhite,
            AuraColor: ElectricCyan,
            OutlineColor: new Color(10, 14, 28),
            WaveSpeed: 6.0f,
            BobAmplitude: 0.85f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 480f,
            ShowTitleLightning: true,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Pre-Boss / Post-Grand Thunder Bird • Melee", ElectricCyan),

                TooltipEntry.Ability("LMB — Stormtalon Combo", ElectricCyan),
                TooltipEntry.Text("4-hit glaive combo ending in an overhead spin that chains lightning to nearby enemies."),

                TooltipEntry.Ability("RMB — Tempest Waltz", StormAmber),
                TooltipEntry.Text("4-step airborne 360° spin rush toward cursor ending in a lightning uppercut."),

                TooltipEntry.Quote(
                    "«Four turns to wind the storm; one upward thrust to split the sky.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<StormtalonAerialSpinHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<StormtalonTempestDiveHoldout>()] > 0)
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
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();

            if (player.whoAmI == Main.myPlayer)
            {
                Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<StormtalonTempestDiveHoldout>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    ai0: Type
                );
            }
            return false;
        }

        if (comboPlayer.NextStroke == 3)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: 34, comboWindowTicks: 36);
                Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<StormtalonAerialSpinHoldout>(),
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
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddIngredient(ItemID.FallenStar, 6)
            .AddIngredient(ItemID.Feather, 6);

        int thunderMat = MeleeCrossMod.ThoriumItem("StormFlare", "Talon");
        int calMat = MeleeCrossMod.CalamityItem("WulfrumMetalScrap", "StormlionMandible");
        int crossMat = thunderMat > 0 ? thunderMat : calMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 6, ItemID.Topaz, 5);

        r.AddTile(TileID.Anvils).Register();
    }
}

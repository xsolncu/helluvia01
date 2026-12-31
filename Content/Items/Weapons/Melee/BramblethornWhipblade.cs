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

public sealed class BramblethornWhipblade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/BramblethornWhipblade/BramblethornWhipblade";
    public const string GlowAssetPath = "helluvia01/Content/Assets/BramblethornWhipblade/BramblethornWhipblade_Glow";

    private static readonly Color IronwoodDark = new(20, 14, 12);
    private static readonly Color EmeraldGlow = new(42, 224, 114);
    private static readonly Color ToxicLime = new(186, 255, 112);
    private static readonly Color SporeCore = new(242, 255, 214);

    private static readonly EffectDrawing.SwingTrailProfile BrambleSwingTrail = new(
        OuterColor: IronwoodDark,
        MidColor: EmeraldGlow,
        CoreColor: ToxicLime,
        InnerRadiusRatio: 0.24f,
        OuterRadiusRatio: 1.22f,
        ArcLengthRadians: 4.15f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile BrambleSilkTrail = new(
        OuterInkColor: IronwoodDark,
        MidSteelColor: EmeraldGlow,
        CoreEdgeColor: SporeCore,
        InnerRadiusRatio: 0.54f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 2.95f,
        FlowSpeed: 2.0f,
        InkTurbulence: 0.85f,
        SilkThreadDensity: 24f,
        EdgeSharpness: 6.0f,
        Opacity: 0.78f
    );

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: EmeraldGlow,
            SecondaryColor: ToxicLime,
            Intensity: 3.15f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.8f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.22f, 0.90f, 0.45f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 2, silver: 10),
        Damage = 29,
        Crit = 10,
        Knockback = 5.0f,
        UseTicks = 24, // -25% скорости атаки (18 -> 24 тика)
        AutoReuse = true,

        Grip = new Vector2(60f, 196f),
        TipAngle = -0.8000f,
        Length = 264f,
        Scale = 0.38f, // -30% размера меча (0.54f -> 0.38f)
        HitBox = 20f,

        SwingTrail = BrambleSwingTrail,
        SilkSteelTrail = BrambleSilkTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 125f,
            RadiusAt = static (t, _) => (1.8f + 8.5f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(142, 255, 118, 225), new Color(18, 68, 32, 0), t)
        },

        BladeLight = new Vector3(0.24f, 0.92f, 0.46f),
        SheenColor = ToxicLime,
        SwingSound = SoundID.Item152 with { Pitch = 0.15f, PitchVariance = 0.15f, Volume = 0.80f },

        HeavySwing = new(
            AfterimageCount: 6,
            AfterimageStep: 0.024f,
            AfterimageColor: new Color(16, 48, 24),
            AfterimageOpacity: 0.46f,
            WindupGlow: true,
            WindupColor: EmeraldGlow,
            HitstopTicks: 1,
            HitstopShake: 2.2f
        ),

        IdleStance = new(
            BladeAngle: 2.18f,
            HandOffset: new Vector2(-4f, 3f),
            TwoHanded: false,
            BreathAmplitude: 0.04f,
            BreathSpeed: 2.5f,
            PostComboFlourishTicks: 14,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        // КД ПКМ = 3 секунды!
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 3 * 60,
            UseCooldownTicks: 18,
            ReadyLabel: "Bramble Lash",
            ReadyColor: EmeraldGlow
        ),

        VfxLayers = new IMeleeSwingLayer[]
        {
            new LiquidElementBladeLayer(
                DarkColor: IronwoodDark,
                MidColor: EmeraldGlow,
                CoreColor: ToxicLime,
                WidthPx: 34f,
                LengthMultiplier: 1.24f,
                FlowSpeed: 6.4f,
                Turbulence: 1.15f,
                Heat: 0.30f
            ),
            new SwingParticleEmitterLayer(
                PrimaryStyle: EffectDrawing.BramblethornLeafShardParticle,
                SecondaryStyle: EffectDrawing.BramblethornSporeNeedleParticle,
                CountPerTick: 2,
                TangentialSpeed: 7.0f
            ),
            new TipStarFlareLayer(
                SizePx: 32f,
                StartProgress: 0.48f,
                HaloColor: ToxicLime,
                CoreColor: SporeCore
            ),
            new CinematicHitPunchLayer(
                GlowColor: EmeraldGlow,
                CoreColor: ToxicLime,
                HitSparkStyle: EffectDrawing.BramblethornLeafShardParticle,
                HitShake: 2.4f
            ),
            new ApplyToxynOnHitLayer(Stacks: 1, DurationTicks: 5 * 60, Potency: 1.0f, FinisherBonusStacks: 1)
        },

        ComboWindowTicks = 42,
        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.85f, Drawn: -2.55f, Follow: 2.05f, Rest: 1.35f,
                WindupEnd: 0.15f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                ReachExtend: 24f
            ),
            new(
                Ready: 1.75f, Drawn: 2.55f, Follow: -2.15f, Rest: -1.35f,
                WindupEnd: 0.15f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.58f,
                ReachExtend: 30f,
                DamageMultiplier: 1.10f
            ),
            new(
                Ready: -1.95f, Drawn: -2.65f, Follow: 2.25f, Rest: 1.45f,
                WindupEnd: 0.16f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.45f,
                ReachExtend: 38f,
                DamageMultiplier: 1.18f
            ),
            new(
                Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f,
                WindupEnd: 0.2f, CutEnd: 0.8f
            )
        },

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: EmeraldGlow,
            DarkColor: new Color(14, 34, 18),
            HighlightColor: ToxicLime,
            AuraColor: new Color(28, 172, 84),
            OutlineColor: new Color(8, 16, 10),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.8f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 485f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Pre-Boss (Jungle) • Melee", EmeraldGlow),

                TooltipEntry.Ability("LMB — Expanding Whipblade Combo", EmeraldGlow),
                TooltipEntry.Text("4-hit combo stacking [c/B0FF60:TOXYN] (scaling defense-shredding corrosion), ending in a thorn-needle fan."),

                TooltipEntry.Ability("RMB (3s CD) — Bramble Lash", ToxicLime),
                TooltipEntry.Text("Long-range whip lash applying [c/B0FF60:+2 TOXYN] stacks and firing piercing thorn-needles."),

                TooltipEntry.Quote(
                    "«What bends in the canopy snaps back with ironwood teeth.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BramblethornWhipSnapHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<BramblethornLongWhipHoldout>()] > 0)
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

        // ПКМ (КД 3 сек): превращает меч в длинный хлыст к курсору до 600px + залп ускоренных игл!
        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();

            if (player.whoAmI == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - player.MountedCenter;
                float targetRange = Math.Clamp(toCursor.Length(), 240f, 600f);
                Vector2 aim = toCursor.SafeNormalize(Vector2.UnitX * player.direction);

                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<BramblethornLongWhipHoldout>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    ai0: Type,
                    ai1: targetRange
                );
            }
            return false;
        }

        // 4-й удар ЛКМ (длительность 29 тиков под -25% скорости атаки)
        if (comboPlayer.NextStroke == 3)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: 29, comboWindowTicks: 42);
                Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<BramblethornWhipSnapHoldout>(),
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
            .AddIngredient(ItemID.JungleSpores, 10)
            .AddIngredient(ItemID.Stinger, 10)
            .AddIngredient(ItemID.Vine, 3);

        int thorPetal = MeleeCrossMod.ThoriumItem("Petal");
        int calMat = MeleeCrossMod.CalamityItem("WulfrumMetalScrap");
        int crossMat = thorPetal > 0 ? thorPetal : calMat;
        if (crossMat > 0)
            r.AddIngredient(crossMat, 6);

        r.AddTile(TileID.Anvils).Register();
    }
}

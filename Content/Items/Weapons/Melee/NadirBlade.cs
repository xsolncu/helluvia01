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

public sealed class NadirBlade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/NadirBlade/NadirBlade";
    public const string GlowAssetPath = "helluvia01/Content/Assets/NadirBlade/NadirBlade_Glow";

    private static readonly Color VoidObsidian = new(6, 4, 18);
    private static readonly Color DeepIndigo = new(74, 58, 255);
    private static readonly Color ElectricCyan = new(46, 216, 255);
    private static readonly Color StarWhite = new(242, 252, 255);

    private static readonly EffectDrawing.SwingTrailProfile RiftSwingTrail = new(
        OuterColor: VoidObsidian,
        MidColor: ElectricCyan,
        CoreColor: StarWhite,
        InnerRadiusRatio: 0.24f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 4.10f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SwingTrailProfile FinisherSwingTrail = RiftSwingTrail with
    {
        MidColor = DeepIndigo,
        OuterRadiusRatio = 1.32f,
        ArcLengthRadians = 6.20f,
        Opacity = 1.0f
    };

    private static readonly EffectDrawing.SilkSteelTrailProfile RiftSilkTrail = new(
        OuterInkColor: VoidObsidian,
        MidSteelColor: DeepIndigo,
        CoreEdgeColor: StarWhite,
        InnerRadiusRatio: 0.56f,
        OuterRadiusRatio: 1.14f,
        ArcLengthRadians: 2.85f,
        FlowSpeed: 1.85f,
        InkTurbulence: 0.85f,
        SilkThreadDensity: 28f,
        EdgeSharpness: 6.2f,
        Opacity: 0.78f
    );

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricCyan,
            SecondaryColor: DeepIndigo,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f, // Убираем фоновый круглый блум на игроке во время атак!
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.58f,
            CoreOpacity: 1.65f,
            PulseSpeed: 8.5f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.32f, 0.92f, 1.25f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 28),
        Damage = 265,
        Crit = 16,
        Knockback = 6.5f,
        UseTicks = 20,
        AutoReuse = true,

        Grip = new Vector2(59f, 196f),
        TipAngle = -0.7938f,
        Length = 267f,
        Scale = 0.56f,
        HitBox = 24f,

        SwingTrail = RiftSwingTrail,
        SilkSteelTrail = RiftSilkTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 145f,
            RadiusAt = static (t, _) => (2.2f + 11.5f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(140, 240, 255, 225), new Color(24, 14, 72, 0), t)
        },

        BladeLight = new Vector3(0.32f, 0.88f, 1.18f),
        SheenColor = ElectricCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.14f, PitchVariance = 0.14f, Volume = 0.80f },

        HeavySwing = new(
            AfterimageCount: 7,
            AfterimageStep: 0.024f,
            AfterimageColor: new Color(22, 16, 68),
            AfterimageOpacity: 0.48f,
            WindupGlow: true,
            WindupColor: ElectricCyan,
            HitstopTicks: 3,
            HitstopShake: 3.2f
        ),

        IdleStance = new(
            BladeAngle: 2.22f,
            HandOffset: new Vector2(-5f, 3f),
            TwoHanded: true,
            BreathAmplitude: 0.04f,
            BreathSpeed: 2.6f,
            PostComboFlourishTicks: 18,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.65f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 2,
            RechargeTicks: 6 * 60,
            UseCooldownTicks: 40,
            ReadyLabel: "Rift Barrage",
            ReadyColor: ElectricCyan
        ),

        VfxLayers = new IMeleeSwingLayer[]
        {
            new DimensionalRiftBladeLayer(
                VoidColor: VoidObsidian,
                EdgeColor: ElectricCyan,
                CoreColor: StarWhite,
                WidthPx: 44f,
                LengthMultiplier: 1.18f
            ),
            new BladeArcLightningLayer(
                DarkInk: VoidObsidian,
                GlowColor: ElectricCyan,
                CoreColor: StarWhite,
                ArcCount: 2,
                JaggednessPx: 14f,
                ThicknessPx: 4.0f
            ),
            new SwingParticleEmitterLayer(
                PrimaryStyle: EffectDrawing.NadirRiftStarParticle,
                SecondaryStyle: EffectDrawing.NadirVoidNeedleParticle,
                CountPerTick: 2,
                TangentialSpeed: 6.5f
            ),
            new TipStarFlareLayer(
                SizePx: 44f,
                StartProgress: 0.48f,
                HaloColor: ElectricCyan,
                CoreColor: StarWhite
            ),
            new CinematicHitPunchLayer(
                GlowColor: ElectricCyan,
                CoreColor: StarWhite,
                HitSparkStyle: EffectDrawing.NadirRiftStarParticle,
                HitShake: 3.0f
            ),
            new NadirMarkApplyLayer(NormalStacks: 1, FinisherStacks: 2)
        },

        ComboWindowTicks = 34,
        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.85f, Drawn: -2.55f, Follow: 1.95f, Rest: 1.35f,
                WindupEnd: 0.16f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                ReachExtend: 14f
            ),
            new(
                Ready: 1.65f, Drawn: 2.45f, Follow: -2.10f, Rest: -1.35f,
                WindupEnd: 0.16f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.58f,
                ReachExtend: 22f,
                DamageMultiplier: 1.15f
            ),
            new(
                Ready: -2.20f, Drawn: -3.00f, Follow: 2.85f, Rest: 1.95f,
                WindupEnd: 0.22f, CutEnd: 0.78f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.66f,
                FullSpinTurns: 1.0f,
                ReachExtend: 26f,
                DamageMultiplier: 1.25f
            ),
            new(
                Ready: -1.45f, Drawn: -2.45f, Follow: 2.05f, Rest: 1.25f,
                WindupEnd: 0.26f, CutEnd: 0.78f,
                Curve: SwingCurve.HeavyAxe,
                ReachExtend: 34f,
                DamageMultiplier: 1.65f,
                KnockbackMultiplier: 1.45f,
                SwingTrail: FinisherSwingTrail
            )
        },

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ElectricCyan,
            DarkColor: new Color(24, 18, 72),
            HighlightColor: StarWhite,
            AuraColor: DeepIndigo,
            OutlineColor: new Color(6, 4, 16),
            WaveSpeed: 5.8f,
            BobAmplitude: 0.9f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 460f,
            ShowTitleLightning: true,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Moon Lord • Melee", ElectricCyan),

                TooltipEntry.Ability("LMB — Horizon Severance", ElectricCyan),
                TooltipEntry.Text("4-step odachi combo stacking [c/2ED8FF:Nadir Marks] (+2 on finisher, up to 15 stacks)."),

                TooltipEntry.Ability("RMB (2 Charges) — Sky-Rift Barrage", new Color(160, 145, 255)),
                TooltipEntry.Text("Consumes all Nadir Marks on the target to unleash [c/F2FCFF:(1 + Marks)] delayed plunging rifts."),

                TooltipEntry.Quote(
                    "«Where the horizon breaks, distance ceases to forgive.»"
                )
            }
        )
    };

    private static int FindRiftBarrageTarget(Player player, Vector2 cursorWorld)
    {
        int bestMarked = -1;
        float bestMarkedDistSq = 950f * 950f;
        int bestAny = -1;
        float bestAnyDistSq = 720f * 720f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float dCursorSq = Vector2.DistanceSquared(cursorWorld, npc.Center);
            float dPlayerSq = Vector2.DistanceSquared(player.Center, npc.Center);
            if (dPlayerSq > 1100f * 1100f)
                continue;

            int marks = npc.GetGlobalNPC<NadirMarkGlobalNPC>().Marks;
            if (marks > 0 && dCursorSq < bestMarkedDistSq)
            {
                bestMarkedDistSq = dCursorSq;
                bestMarked = i;
            }
            else if (dCursorSq < bestAnyDistSq)
            {
                bestAnyDistSq = dCursorSq;
                bestAny = i;
            }
        }

        return bestMarked >= 0 ? bestMarked : bestAny;
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<NadirCollapseHoldout>()] > 0)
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
                int targetIdx = FindRiftBarrageTarget(player, Main.MouseWorld);
                int consumedMarks = targetIdx >= 0
                    ? Main.npc[targetIdx].GetGlobalNPC<NadirMarkGlobalNPC>().ConsumeMarks()
                    : 0;
                int totalRifts = 1 + consumedMarks;

                Vector2 aim = targetIdx >= 0
                    ? (Main.npc[targetIdx].Center - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction)
                    : velocity.SafeNormalize(Vector2.UnitX * player.direction);

                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<NadirCollapseHoldout>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    ai0: Type,
                    ai1: targetIdx,
                    ai2: totalRifts
                );
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 14)
            .AddIngredient(ItemID.FragmentVortex, 12)
            .AddIngredient(ItemID.FragmentNebula, 12)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class BlasphemousBlade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/BlasphemousBlade/BlasphemousBlade";

    internal static readonly EffectDrawing.SwingTrailProfile CrimsonSlashTrail = new(
        OuterColor: new Color(20, 6, 10),
        MidColor: new Color(175, 22, 38),
        CoreColor: new Color(255, 85, 105),
        InnerRadiusRatio: 0.24f,
        OuterRadiusRatio: 1.22f,
        ArcLengthRadians: 4.35f,
        Opacity: 0.96f
    );
    
    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        SilkSteelTrail = new EffectDrawing.SilkSteelTrailProfile(
            OuterInkColor: new Color(20, 6, 10),
            MidSteelColor: new Color(185, 24, 42),
            CoreEdgeColor: new Color(255, 85, 105),
            InnerRadiusRatio: 0.60f,
            OuterRadiusRatio: 1.15f,
            ArcLengthRadians: 2.85f,
            FlowSpeed: 1.65f,
            InkTurbulence: 0.85f,
            SilkThreadDensity: 24f,
            EdgeSharpness: 5.8f,
            Opacity: 0.72f
        ),
        IdleStance = new(
            BladeAngle: 2.28f,
            HandOffset: new Vector2(-6f, 4f),
            TwoHanded: true,
            BreathAmplitude: 0.05f,
            PostComboFlourishTicks: 14,
            FlourishSpins: 0.5f
        ),
        Tooltip = new(
            PrimaryColor: new Color(245, 175, 145),
            DarkColor: new Color(36, 10, 14),
            HighlightColor: new Color(255, 225, 165),
            AuraColor: new Color(195, 28, 46),
            OutlineColor: new Color(14, 4, 6),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.9f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 440f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Passive — Blood Tithe", new Color(235, 75, 85)),
                TooltipEntry.Text("Strikes siphon life from foes. Slaying an enemy detonates its corpse in a bloody\neruption, dealing 15% of the overkill damage to all nearby enemies."),

                TooltipEntry.Ability("LMB — Rite of Devouring", new Color(255, 185, 115)),
                TooltipEntry.Text("Performs a colossal 3-strike greatsword combo. Each hit grants a stack of Blasphemy\n(+4% melee speed and +3 armor penetration per stack, up to 15)."),

                TooltipEntry.Ability("RMB (Hold) — Crimson Cyclone", new Color(255, 95, 95)),
                TooltipEntry.Text("Transforms into a grounded blood vortex (disables jumping, allows horizontal movement),\nrapidly shredding nearby foes and consuming Blasphemy stacks for +30% radius and +45% DPS."),

                TooltipEntry.Quote(
                    "«We shall devour the very gods together.»"
                )
            }
        ),

        Texture = AssetPath,
        ItemSize = new Point(258, 258),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 35),
        Damage = 340,
        Crit = 18,
        Knockback = 7.5f,
        UseTicks = 24,
        AutoReuse = true,

        Grip = new Vector2(52, 206),
        TipAngle = -MathHelper.PiOver4,
        Length = 273f,
        Scale = 0.58f,

        SwingTrail = CrimsonSlashTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 150f,
            RadiusAt = static (t, _) => (2.4f + 12f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 190, 110, 220), new Color(130, 12, 24, 0), t)
        },

        HeavySwing = new(
            AfterimageCount: 7,
            AfterimageStep: 0.026f,
            AfterimageColor: new Color(75, 12, 20),
            AfterimageOpacity: 0.48f,
            WindupGlow: true,
            HitstopTicks: 3,
            HitstopShake: 3.6f
        ),

        SwingSound = SoundID.Item71 with { Pitch = -0.22f, PitchVariance = 0.1f, Volume = 0.85f },
        BladeLight = new Vector3(0.95f, 0.25f, 0.20f),
        SheenColor = new Color(255, 205, 130),
        ChargeTexture = "helluvia01/Content/Assets/SolarisExecutioner/SolarisStarGlow",

        Combo = new MeleeStroke[]
        {
            new(
                Ready: -2.05f, Drawn: -2.85f, Follow: 2.25f, Rest: 1.55f,
                WindupEnd: 0.20f, CutEnd: 0.76f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.58f,
                ReachExtend: 18f
            ),
            new(
                Ready: 1.95f, Drawn: 2.80f, Follow: -2.30f, Rest: -1.55f,
                WindupEnd: 0.18f, CutEnd: 0.76f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.58f,
                ReachExtend: 18f
            ),
            new(
                Ready: -2.85f, Drawn: -3.55f, Follow: 3.10f, Rest: 2.20f,
                WindupEnd: 0.22f, CutEnd: 0.80f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.68f,
                ReachExtend: 24f,
                SwingTrail: CrimsonSlashTrail with { OuterRadiusRatio = 1.32f, ArcLengthRadians = 5.2f }
            )
        },

        ComboWindowTicks = 38
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }
    

    public override bool AltFunctionUse(Player player) => true;

    public override void HoldItem(Player player)
    {
        Item.noUseGraphic = true;
        base.HoldItem(player);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BlasphemousCyclone>()] > 0)
            return false;

        Item.noUseGraphic = true;

        if (player.altFunctionUse == 2)
            return true;

        return base.CanUseItem(player);
    }
   

    

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI == Main.myPlayer
                && player.ownedProjectileCounts[ModContent.ProjectileType<BlasphemousCyclone>()] == 0)
            {
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<BlasphemousCyclone>(),
                    (int)MathF.Round(damage * 0.82f),
                    knockback * 0.55f,
                    player.whoAmI
                );
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }
    
}
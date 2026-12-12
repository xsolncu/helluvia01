#nullable enable
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons;

public sealed class VeinsplitterScourge : CustomWhipWeapon
{
    private const string CustomTexturePath = "helluvia01/Content/Assets/Items/Weapons/VeinsplitterScourge";

    private static WhipWeaponProfile? _scourgeProfile;
    public override WhipWeaponProfile Profile => _scourgeProfile ??= BuildProfile();

    protected override int WhipProjectileType => ModContent.ProjectileType<VeinsplitterLashProjectile>();


    private static WhipWeaponProfile BuildProfile()
    {
        float targetScale = 1f;
        Vector2 gripPixel = new(12f, 52f);

        if (!Main.dedServ && ModContent.HasAsset(CustomTexturePath))
        {
            Texture2D whipTex = ModContent.Request<Texture2D>(CustomTexturePath, AssetRequestMode.ImmediateLoad).Value;
            targetScale = 48f / whipTex.Height;
            gripPixel = new Vector2(whipTex.Width * 0.185f, whipTex.Height * 0.815f);
        }

        return new WhipWeaponProfile
        {
            Texture = ModContent.HasAsset(CustomTexturePath)
                ? CustomTexturePath
                : $"Terraria/Images/Item_{ItemID.SwordWhip}",

            DamageType = ModContent.GetInstance<OccultDamageClass>(),
            ItemSize = new Point(128, 128),
            Damage = 145,
            Crit = 12,
            Knockback = 4.5f,
            UseTicks = 26,
            AutoReuse = false,
            Rarity = ItemRarityID.Red,
            Value = Item.sellPrice(gold: 14),
            UseSound = SoundID.Item152 with { Pitch = -0.35f },

            Segments = 22,
            RangeMultiplier = 1.08f,
            ShootSpeed = 16f,
            MaxRibbonWidthPx = 7f,
            RibbonDarkColor = new Color(10, 1, 4),
            RibbonPrimaryColor = new Color(225, 18, 45),
            RibbonCoreColor = new Color(255, 195, 205),
            RibbonScrollSpeed = 3.4f,
            RibbonTurbulence = 0.95f,
            LightningSpine = true,

            SegmentTexture = "helluvia01/Content/Assets/Items/Weapons/VeinsplitterScourge_Segments",
            SegmentFrameCount = 5,
            SegmentScale = 0.21f,
            SegmentFlareInterval = 3,
            SegmentFlareScale = 1.35f,
            ArterialTendrils = true,
            TipFlareScale = 1.85f,

            BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
                ShaderKey: null,
                PrimaryColor: new Color(235, 22, 48),
                SecondaryColor: Color.Transparent,
                Intensity: 0.55f,
                Spread: 0f,
                BloomOpacity: 0f,
                PulseSpeed: 12f,
                PulseAmplitude: 0.35f,
                TightContour: true
            ),

            SwingTrail = new EffectDrawing.SwingTrailProfile(
                OuterColor: new Color(90, 6, 18),
                MidColor: new Color(215, 18, 45),
                CoreColor: new Color(255, 195, 205),
                InnerRadiusRatio: 0.74f,
                Opacity: 0.65f
            ),

            Scale = targetScale,
            Grip = gripPixel,
            TipAngle = -MathHelper.PiOver4,
            IdleStance = new MeleeStroke.IdleStanceProfile(
                BladeAngle: 2.12f,
                HandOffset: new Vector2(2f, 1f),
                BreathAmplitude: 0.035f,
                BreathSpeed: 2.4f,
                ArmAngle: -0.15f
            ),

            HeldDistortion = new ScreenDistortionProfile(
                Desaturate: 0.14f,
                FocusWarp: 0.18f,
                BlindspotIntensity: 0.12f
            )
        };
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        _ = Profile;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return player.TryGetModPlayer(out VeinsplitterPlayer vp) && vp.CanTriggerBloodRush;

        return player.ownedProjectileCounts[Item.shoot] < 1;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            if (player.TryGetModPlayer(out VeinsplitterPlayer vp))
                vp.TriggerBloodRush(damage);
            return false;
        }

        // ai0 и ai1 зарезервированы под ванильный ИИ хлыста; Type предмета передаём в ai2
        Projectile.NewProjectile(
            source,
            position,
            velocity,
            type,
            damage,
            knockback,
            player.whoAmI,
            ai0: 0f,
            ai1: 0f,
            ai2: Type
        );
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "OccultLash",
            "Lashes out with a living arterial scourge that impales foes with a blood tether"));
        tooltips.Add(new TooltipLine(Mod, "BloodRush",
            "Right-Click while tethered to tear through reality in a Blood-Rush dash, severing the vein for a guaranteed critical rupture"));
        tooltips.Add(new TooltipLine(Mod, "CovenantPrice",
            "[c/DC143C:Price:] Severing a vein costs 12 HP and tears open a blinding abyssal rift"));
    }
}
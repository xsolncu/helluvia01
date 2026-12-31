#nullable enable
using System;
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

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class GloomquartzPlayer : ModPlayer
{
    public const int EmpowerDurationTicks = 12 * 60;

    public int EmpowerTicks { get; private set; }
    public bool IsEmpowered => EmpowerTicks > 0;
    public float EmpowerRatio => Math.Clamp(EmpowerTicks / (float)EmpowerDurationTicks, 0f, 1f);

    public void ActivateEmpower()
    {
        EmpowerTicks = EmpowerDurationTicks;
    }

    public override void PostUpdate()
    {
        if (EmpowerTicks <= 0)
            return;

        EmpowerTicks--;

        if (!Main.dedServ && Player.HeldItem.type == ModContent.ItemType<GloomquartzCleaver>() && EmpowerTicks % 5 == 0)
        {
            Vector2 pos = Player.MountedCenter + new Vector2(-Player.direction * Main.rand.NextFloat(16f, 88f), Main.rand.NextFloat(-58f, -10f))
                + Main.rand.NextVector2Circular(12f, 12f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.GloomquartzShardParticle : EffectDrawing.GloomquartzNeedleParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.8f, -0.6f)),
                scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                lifetimeOverride: 15
            );
        }
    }

    public override void UpdateDead() => EmpowerTicks = 0;
    public override void OnEnterWorld() => EmpowerTicks = 0;
}

public sealed class GloomquartzEmpowerDrawLayer : PlayerDrawLayer
{
    private static readonly Color ObsidianDark = new(16, 8, 26);
    private static readonly Color DeepAmethyst = new(168, 66, 255);
    private static readonly Color NeonLilac = new(226, 139, 255);
    private static readonly Color QuartzSpec = new(250, 242, 255);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead
            && p.HeldItem.type == ModContent.ItemType<GloomquartzCleaver>()
            && p.GetModPlayer<GloomquartzPlayer>().IsEmpowered;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var gp = p.GetModPlayer<GloomquartzPlayer>();

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        const float barW = 48f;
        Vector2 leftScreen = p.Top + new Vector2(-barW * 0.5f, -18f) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(
            ribbon, leftScreen - new Vector2(2f, 0f), null, EffectDrawing.Surface(ObsidianDark, 0.88f),
            0f, ribOrig, new Vector2((barW + 4f) / ribbon.Width, 7.2f / ribbon.Height), SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            ribbon, leftScreen, null, EffectDrawing.Emission(DeepAmethyst, 0.94f),
            0f, ribOrig, new Vector2((barW * gp.EmpowerRatio) / ribbon.Width, 4.0f / ribbon.Height), SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            ribbon, leftScreen, null, EffectDrawing.Emission(QuartzSpec, 0.72f),
            0f, ribOrig, new Vector2((barW * gp.EmpowerRatio) / ribbon.Width, 1.6f / ribbon.Height), SpriteEffects.None, 0
        ));

        if (p.itemAnimation <= 0 && p.heldProj < 0)
        {
            Texture2D shard = EffectDrawing.SoftSharpDiamond;
            float pulse = 0.72f + 0.28f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
            float shoulderAngle = p.direction > 0 ? -2.56f : -0.58f;
            Vector2 bladeAnchor = p.MountedCenter + shoulderAngle.ToRotationVector2() * 76f - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(
                shard, bladeAnchor, null, EffectDrawing.Emission(NeonLilac, 0.52f * pulse),
                shoulderAngle, shard.Size() * 0.5f, new Vector2(145f / shard.Width, 22f / shard.Height), SpriteEffects.None, 0
            ));
        }
    }
}

public sealed class GloomquartzCleaver : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/GloomquartzCleaver/GloomquartzCleaver";
    public const string GlowAssetPath = "helluvia01/Content/Assets/GloomquartzCleaver/GloomquartzCleaver_Glow";

    private static readonly Color ObsidianDark = new(16, 8, 26);
    private static readonly Color DeepAmethyst = new(168, 66, 255);
    private static readonly Color NeonLilac = new(226, 139, 255);
    private static readonly Color QuartzSpec = new(250, 242, 255);

    protected override int SwingType => ModContent.ProjectileType<GloomquartzCleaverHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: DeepAmethyst,
            SecondaryColor: NeonLilac,
            Intensity: 3.25f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.65f,
            PulseSpeed: 6.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.72f, 0.30f, 1.05f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(gold: 1, silver: 80),
        Damage = 36,
        Crit = 10,
        Knockback = 9.5f,
        UseTicks = 28,
        AutoReuse = true,

        Grip = new Vector2(58f, 199f),
        TipAngle = -0.7755f,
        Length = 246f,
        Scale = 0.72f,
        HitBox = 46f,

        BladeLight = new Vector3(0.68f, 0.26f, 1.00f),
        SheenColor = NeonLilac,
        SwingSound = SoundID.Item71 with { Pitch = -0.35f, Volume = 0.90f },

        IdleStance = new(
            BladeAngle: -0.81f,
            HandOffset: new Vector2(2f, -4f),
            ArmAngle: -0.78f,
            TwoHanded: true,
            BreathAmplitude: 0.022f,
            BreathSpeed: 1.8f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.75f
        ),

        // КД ПКМ повышен на 12 сек: 15с -> 27с!
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 27 * 60,
            UseCooldownTicks: 30,
            ReadyLabel: "Amethyst Overcharge",
            ReadyColor: NeonLilac
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: DeepAmethyst,
            DarkColor: new Color(28, 12, 48),
            HighlightColor: QuartzSpec,
            AuraColor: NeonLilac,
            OutlineColor: new Color(10, 4, 18),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.75f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 485f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Pre-Boss • Melee", DeepAmethyst),

                TooltipEntry.Ability("LMB (Hold 1.5s) — Quartz Cleave", DeepAmethyst),
                TooltipEntry.Text("Heavy charged cleave (scales at 20% melee speed) that lifts you slightly upward on release."),

                TooltipEntry.Ability("RMB (3.25s Channel • 27s CD) — Amethyst Overcharge (12s)", NeonLilac),
                TooltipEntry.Text("Grants [c/FAF2FF:+50% charge speed] for 12s and unlocks a 3-step slam, lunge, and 360° spin combo."),

                TooltipEntry.Quote(
                    "«Rested across the shoulder like a broken monolith—every swing lifts the wielder off the earth.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GloomquartzCleaverHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<GloomquartzEmpowerHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);

        return true;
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
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    Vector2.UnitX * player.direction,
                    ModContent.ProjectileType<GloomquartzEmpowerHoldout>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    ai0: Type
                );
            }
            return false;
        }

        if (player.whoAmI == Main.myPlayer)
        {
            bool empowered = player.GetModPlayer<GloomquartzPlayer>().IsEmpowered;
            int comboStep = 0;

            if (empowered)
            {
                comboStep = player.GetModPlayer<MeleeComboPlayer>().AdvanceCustomCombo(
                    Type,
                    comboCount: 3,
                    durationTicks: 70,
                    comboWindowTicks: 54
                );
            }
            else
            {
                player.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            }

            Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<GloomquartzCleaverHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: empowered ? 1f : 0f,
                ai1: Type,
                ai2: comboStep
            );
        }
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.Obsidian, 14)
            .AddIngredient(ItemID.Amethyst, 10);

        int calMat = MeleeCrossMod.CalamityItem("WulfrumMetalScrap", "SeaPrism");
        int thorMat = MeleeCrossMod.ThoriumItem("Opal", "SmoothCoal");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.Gel, 25);

        r.AddTile(TileID.Anvils).Register();
    }
}

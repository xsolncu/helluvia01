#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

internal static class SanguineVesperIdleHelper
{
    public const float FrontArmOffsetRad = -0.58f;
    public const float BackArmOffsetRad = 0.72f;

    public static int GetInHandDaggerCount(Player p)
    {
        if (!p.active || p.dead || p.invis)
            return 0;

        int itemType = ModContent.ItemType<SanguineVesper>();
        if (p.HeldItem.type != itemType)
            return 0;

        var dp = p.GetModPlayer<DaggerPlayer>();
        // Подавляем idle-слой во время атак И в коротком окне между взмахами комбо (убирает отскок в обратный хват!)
        if (p.itemAnimation > 0 || p.itemTime > 0 || dp.IsRecentlyAttacking)
            return 0;

        if (p.ownedProjectileCounts[ModContent.ProjectileType<DaggerLmbSlashHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<DaggerShadowExecutionHoldout>()] > 0)
            return 0;

        int thrown = dp.CountActiveThrownDaggers(itemType);
        return Math.Clamp(2 - thrown, 0, 2);
    }
}

/// <summary>
/// Позиционирует обе руки персонажа прямо на рукоятях обоих кинжалов Sanguine Vesper в покое!
/// </summary>
public sealed class SanguineVesperIdlePosePlayer : ModPlayer
{
    public override void PostUpdate()
    {
        int count = SanguineVesperIdleHelper.GetInHandDaggerCount(Player);
        if (count <= 0)
            return;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
        Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (SanguineVesperIdleHelper.FrontArmOffsetRad + breath) * Player.direction);
        if (count >= 2)
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (SanguineVesperIdleHelper.BackArmOffsetRad - breath) * Player.direction);
    }
}

/// <summary>
/// Второй (задний) кинжал Sanguine Vesper — рисуется ЗА персонажем (BeforeParent Skin),
/// рукоятью точно в ладони задней руки, остриём вверх-назад за спину!
/// </summary>
public sealed class SanguineVesperBackIdleLayer : PlayerDrawLayer
{
    private static readonly Color BloodCrimson = new(236, 22, 54);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Skin);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && SanguineVesperIdleHelper.GetInHandDaggerCount(drawInfo.drawPlayer) >= 2;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<SanguineVesper>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SanguineVesper.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
        const float scale = 0.245f;
        const float tipAngle = -0.7800f;
        bool flip = p.direction < 0;
        Vector2 origin = new(60f, flip ? (tex.Height - 189f) : 189f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 backHandWorld = p.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (SanguineVesperIdleHelper.BackArmOffsetRad - breath) * p.direction);
        float backAngle = (p.direction > 0 ? -2.50f : -0.64f) - breath * p.direction;
        Vector2 backPos = backHandWorld - Main.screenPosition;
        float backRot = backAngle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, backPos, null, drawInfo.colorArmorBody * 0.92f, backRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, backPos, null, EffectDrawing.Emission(BloodCrimson, 1.40f), backRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Передний кинжал Sanguine Vesper — рисуется строго в ладони передней руки (под кистью ArmOverItem)!
/// </summary>
public sealed class SanguineVesperFrontIdleLayer : PlayerDrawLayer
{
    private static readonly Color BloodCrimson = new(236, 22, 54);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && SanguineVesperIdleHelper.GetInHandDaggerCount(drawInfo.drawPlayer) >= 1;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<SanguineVesper>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SanguineVesper.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
        const float scale = 0.245f;
        const float tipAngle = -0.7800f;
        bool flip = p.direction < 0;
        Vector2 origin = new(60f, flip ? (tex.Height - 189f) : 189f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 frontHandWorld = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (SanguineVesperIdleHelper.FrontArmOffsetRad + breath) * p.direction);
        float frontAngle = (p.direction > 0 ? 0.88f : MathHelper.Pi - 0.88f) + breath * p.direction;
        Vector2 frontPos = frontHandWorld - Main.screenPosition;
        float frontRot = frontAngle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, frontPos, null, drawInfo.colorArmorBody, frontRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, frontPos, null, EffectDrawing.Emission(BloodCrimson, 1.55f), frontRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Sanguine Vesper — Post-Viscount парные оккультные кинжалы 1-го уровня коррапта (AlignmentPhase.Tainted, DamageClass.Melee).
/// </summary>
public sealed class SanguineVesper : CustomDaggerWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/SanguineVesper/SanguineVesper";
    public const string GlowAssetPath = "helluvia01/Content/Assets/SanguineVesper/SanguineVesper_Glow";

    private static readonly Color AbyssBlack = new(16, 3, 9);
    private static readonly Color BloodCrimson = new(236, 22, 54);
    private static readonly Color RoseEdge = new(255, 86, 118);
    private static readonly Color PureWhite = Color.White;

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

    public override DamageClass LodgedTickDamageType => ModContent.GetInstance<OccultDamageClass>();

    public override string Texture => AssetPath;

    public override DaggerProfile Dagger { get; } = new(
        MaxActiveDaggers: 2,
        ThrowCadenceTicks: 10,
        LmbReachPx: 132f,
        LmbLongThrustReachPx: 208f,
        LmbHitWidthPx: 48f,
        LmbDiagonalTicks: 8,
        LmbForwardTicks: 8,
        LmbDiagonalTiltRad: 0.78f,
        DaggerVisualScale: 0.245f,         // -20% от 0.306f

        ThrowSpeed: 25.5f,
        ThrowGravity: 0.18f,
        RedirectSpeed: 28.0f,
        MaxTileStickTicks: 15 * 60,
        MaxNpcStickTicks: 12 * 60,

        LodgedTickInterval: 15,
        LodgedTickDamageMultiplier: 1.05f,
        LodgedMoveSpeedBonus: 0.30f,
        LodgedLifeRegenPerSec: 2,
        PentagramRadiusPx: 44f,

        ShadowFlightSpeed: 48f,
        GrazeShadowFlightSpeed: 66f,
        GrazeRadiusPx: 42f,
        ExecutionArcDegrees: 120f,
        ExecutionStandoffPx: 150f,
        ExecutionDamageMultiplier: 4.65f,
        ExecutionSlashLengthPx: 225f,
        ExecutionCooldownTicks: 8 * 60,    // 8 сек КД после казни
        GrazeCooldownTicks: 4 * 60,        // 4 сек КД (-50%) при Graze!
        GrazePostStrikeInvulnTicks: 12,

        DarkColor: AbyssBlack,
        PrimaryColor: BloodCrimson,
        CoreColor: PureWhite
    );

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BloodCrimson,
            SecondaryColor: RoseEdge,
            Intensity: 3.15f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.65f,
            PulseSpeed: 7.5f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.92f, 0.14f, 0.26f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 20),
        // Баланс Post-Viscount под сверхбыструю бурю обоими кинжалами: 32 урона × 7.5 уд/с + 15% крит = ~290-335 DPS голый!
        Damage = 32,
        Crit = 15,
        Knockback = 3.4f,
        UseTicks = 8,
        AutoReuse = true,

        Grip = new Vector2(60f, 189f),
        TipAngle = -0.7800f,
        Length = 260f,
        Scale = 0.245f, // -20% от 0.306f
        HitBox = 20f,

        BladeLight = new Vector3(0.92f, 0.14f, 0.26f),
        SheenColor = RoseEdge,
        SwingSound = SoundID.Item71 with { Pitch = 0.52f, PitchVariance = 0.14f, Volume = 0.68f },

        // Две руки рисуются через SanguineVesperBackIdleLayer + SanguineVesperFrontIdleLayer
        IdleStance = null,

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 8 * 60,
            UseCooldownTicks: 14,
            ReadyLabel: "Shadow Rite",
            ReadyColor: BloodCrimson
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BloodCrimson,
            DarkColor: new Color(24, 4, 10),
            HighlightColor: PureWhite,
            AuraColor: RoseEdge,
            OutlineColor: new Color(10, 2, 5),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.75f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Evil Boss / Viscount • Dagger • Tier 1 Corruption", RoseEdge),

                TooltipEntry.Ability("LMB — Twin Dagger Storm", BloodCrimson),
                TooltipEntry.Text("Rapid dual slashes with periodic extended piercing thrusts."),

                TooltipEntry.Ability("RMB — Dual Shadow Rite (Up to 2 Daggers)", PureWhite),
                TooltipEntry.Text("Lodges up to [c/FFFFFF:2 daggers] in enemies (dealing [c/FF8A9E:70% Occult DPS], [c/FFFFFF:+30% MS], and [c/FFFFFF:+2 HP/s]).\nPress [c/FFFFFF:LMB (8s CD)] to invulnerably dash-execute lodged targets (2 daggers on 1 foe = [c/FFFFFF:2× damage]; projectile graze cuts CD to [c/FFFFFF:4s])."),

                TooltipEntry.Quote(
                    "«Two daggers, two seals—either tear two throats or open one twice as wide.»"
                )
            }
        )
    };

    public override void AddRecipes()
    {
        int viscountMat = MeleeCrossMod.ThoriumItem("UnholyShards", "Blood");
        if (viscountMat > 0)
        {
            CreateRecipe()
                .AddIngredient(viscountMat, 12)
                .AddIngredient(ItemID.Obsidian, 8)
                .AddIngredient(ItemID.Ruby, 2)
                .AddTile(TileID.Anvils)
                .Register();
            return;
        }

        CreateRecipe()
            .AddIngredient(ItemID.DemoniteBar, 10)
            .AddIngredient(ItemID.ShadowScale, 8)
            .AddIngredient(ItemID.Obsidian, 8)
            .AddIngredient(ItemID.Ruby, 2)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.CrimtaneBar, 10)
            .AddIngredient(ItemID.TissueSample, 8)
            .AddIngredient(ItemID.Obsidian, 8)
            .AddIngredient(ItemID.Ruby, 2)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

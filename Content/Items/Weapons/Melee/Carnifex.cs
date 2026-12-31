#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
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
/// Carnifex — Post-Perforators оккультный двуручный меч 3-го уровня коррапта (AlignmentPhase.Apostate, OccultDamageClass).
/// ЛКМ: 0.6с замах -> резкий мощный вертикальный удар всегда снизу вверх -> под ближайшим к курсору врагом
///      из земли вырывается полупрозрачный чёрный теневой клинок (ShadowBladeEruption.fx) с дрожащим красным CrossFlare!
/// ПКМ: зарядка до 3.0 сек (1с = 2 удара, 2с = 4 удара, полные 3с = 9 ударов), делятся равномерно между ближайшими врагами
///      (если цель одна / босс — все 9 теневых клинков обрушиваются прямо в неё!).
/// </summary>
public sealed class Carnifex : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Carnifex/Carnifex";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Carnifex/Carnifex_Glow";

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color BloodCrimson = new(235, 22, 48);
    private static readonly Color EmberScarlet = new(255, 86, 108);
    private static readonly Color BoneWhite = new(255, 232, 236);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<CarnifexHoldout>();

    // 3-й уровень коррапта: Apostate (-94 .. -70)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was impaled from below by the shadow blades of Carnifex.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 28, 10f, 38f, BloodCrimson, AbyssVoid, 0.90f, 10, 22, 1.48f);
        ParticleSystem.SpawnBurst(EffectDrawing.CarnifexShadowWispParticle, pos, 18, 3f, 12f, 0.90f, 1.65f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.84f, 0.14f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BloodCrimson,
            SecondaryColor: EmberScarlet,
            Intensity: 3.25f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.70f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.95f, 0.12f, 0.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 80),
        Damage = 68,
        Crit = 14,
        Knockback = 8.2f,
        UseTicks = 30,
        AutoReuse = true,

        // Точная геометрия 256x256 Carnifex
        Grip = new Vector2(61f, 195f),
        TipAngle = -0.786f,
        Length = 265f,
        Scale = 0.64f,
        HitBox = 44f,

        BladeLight = new Vector3(0.95f, 0.12f, 0.22f),
        SheenColor = EmberScarlet,
        SwingSound = SoundID.Item71 with { Pitch = -0.38f, Volume = 0.92f },

        // Массивный двуручный меч лежит на плече за спиной
        IdleStance = new(
            BladeAngle: -0.82f,
            HandOffset: new Vector2(2f, -4f),
            ArmAngle: -0.78f,
            TwoHanded: true,
            BreathAmplitude: 0.022f,
            BreathSpeed: 1.8f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.75f
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BloodCrimson,
            DarkColor: new Color(18, 3, 8),
            HighlightColor: BoneWhite,
            AuraColor: EmberScarlet,
            OutlineColor: new Color(6, 1, 4),
            WaveSpeed: 4.6f,
            BobAmplitude: 0.72f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Evil Boss / Perforators • Occult • Tier 3 Corruption", EmberScarlet),

                TooltipEntry.Ability("LMB (0.6s Windup) — Rising Shadow Cleave", BloodCrimson),
                TooltipEntry.Text("Heavy vertical cleave that erupts a shadow blade beneath the enemy closest to your cursor."),

                TooltipEntry.Ability("RMB (Hold 0.7s–3.0s) — Ninefold Judgment", BoneWhite),
                TooltipEntry.Text("Charges [c/FF566C:2 shadow blades/sec], surging to [c/FFE8EC:9 blades] at 3s. Splits across nearby foes or concentrates all 9 on a lone boss."),

                TooltipEntry.Quote(
                    "«Raise the iron from the dirt, and the earth itself answers in blackened steel.»"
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
        Item.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Item.channel = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<CarnifexHoldout>()] > 0)
            return false;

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
        if (player.whoAmI != Main.myPlayer)
            return false;

        bool isRmb = player.altFunctionUse == 2;
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<CarnifexHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: isRmb ? 1f : 0f,
            ai1: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.CrimtaneBar, 14)
            .AddIngredient(ItemID.TissueSample, 10)
            .AddIngredient(ItemID.Obsidian, 14);

        int perfMat = MeleeCrossMod.CalamityItem("BloodSample", "AerialiteBar");
        if (perfMat > 0)
            r.AddIngredient(perfMat, 10);

        r.AddTile(TileID.Anvils).Register();

        // Corruption world alternative
        Recipe r2 = CreateRecipe()
            .AddIngredient(ItemID.DemoniteBar, 14)
            .AddIngredient(ItemID.ShadowScale, 10)
            .AddIngredient(ItemID.Obsidian, 14);
        int hiveMat = MeleeCrossMod.CalamityItem("RottenMatter", "AerialiteBar");
        if (hiveMat > 0)
            r2.AddIngredient(hiveMat, 10);
        r2.AddTile(TileID.Anvils).Register();
    }
}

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
/// Acheron Spire — Tier 3 (Post-Skeletron / Pre-WoF) длинное оккультное копьё 2-го уровня коррапта (AlignmentPhase.Heretic, OccultDamageClass).
/// ЛКМ: быстрые 360° горизонтальные прокрут-удары почти на весь экран (~520px) с полуплотным багрово-теневым шейдером CrimsonShadowRibbon.fx
///      и приглушёнными теневыми трейлами между игроком и режущей кромкой.
/// ПКМ: удержание до 12 сек — копьё крутится по всем осям, создавая 3D-свинги (как Mycelium Crescent, но багрово-чёрные),
///      расширяющиеся до полного экрана к 5-й секунде. Максимальное удержание (12с) даёт КД 42 сек (пропорционально при раннем отпускании).
/// </summary>
public sealed class AcheronSpire : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/AcheronSpire/AcheronSpire";
    public const string GlowAssetPath = "helluvia01/Content/Assets/AcheronSpire/AcheronSpire_Glow";

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color BloodCrimson = new(232, 20, 48);
    private static readonly Color EmberScarlet = new(255, 82, 108);
    private static readonly Color PaleRose = new(255, 224, 232);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<AcheronSpireSpinHoldout>();

    // 2-й уровень коррапта: Heretic (-69 .. -40)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was severed across every plane by the Acheron Spire.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 26, 10f, 38f, BloodCrimson, AbyssVoid, 0.90f, 10, 20, 1.45f);
        ParticleSystem.SpawnBurst(EffectDrawing.AcheronShadowSmokeParticle, pos, 16, 3f, 12f, 0.85f, 1.55f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.42f, 0.82f, 0.14f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BloodCrimson,
            SecondaryColor: EmberScarlet,
            Intensity: 3.20f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.65f,
            PulseSpeed: 7.0f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.95f, 0.12f, 0.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 5, silver: 40),
        Damage = 54,
        Crit = 14,
        Knockback = 5.4f,
        UseTicks = 17,
        AutoReuse = true,

        // Точная геометрия длинного копья 256x256
        Grip = new Vector2(91f, 164f),
        TipAngle = -0.7853f,
        Length = 224f,
        Scale = 0.78f,
        HitBox = 30f,

        BladeLight = new Vector3(0.95f, 0.12f, 0.22f),
        SheenColor = EmberScarlet,
        SwingSound = SoundID.Item71 with { Pitch = -0.18f, PitchVariance = 0.12f, Volume = 0.85f },

        IdleStance = new(
            BladeAngle: 2.08f,
            HandOffset: new Vector2(-4f, 4f),
            TwoHanded: true,
            BreathAmplitude: 0.03f,
            BreathSpeed: 2.2f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.65f
        ),

        // Максимальное КД при 12с удержании ПКМ = ровно 42 сек (при коротком удержании часть КД возвращается!)
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 42 * 60,
            UseCooldownTicks: 24,
            ReadyLabel: "Acheron Maelstrom",
            ReadyColor: BloodCrimson
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BloodCrimson,
            DarkColor: new Color(20, 3, 9),
            HighlightColor: PaleRose,
            AuraColor: EmberScarlet,
            OutlineColor: new Color(6, 1, 4),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.72f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Skeletron • Occult • Tier 2 Corruption", EmberScarlet),

                TooltipEntry.Ability("LMB — Abyssal Spear Combo", BloodCrimson),
                TooltipEntry.Text("Long-reach 4-step combo with flanking shockwaves."),

                TooltipEntry.Ability("RMB (Hold up to 12s • Up to 42s CD) — Expanding Maelstrom", PaleRose),
                TooltipEntry.Text("Continuously strikes around you, expanding to [c/FFE0E8:full-screen reach at 4s]. Cooldown scales with hold time."),

                TooltipEntry.Quote(
                    "«Reach across the room, and the shadow between your hands becomes a blade.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AcheronSpireSpinHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<AcheronSpireStormHoldout>()] > 0)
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
        if (player.whoAmI != Main.myPlayer)
            return false;

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AcheronSpireStormHoldout>(),
                damage,
                knockback * 0.85f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        var combo = player.GetModPlayer<MeleeComboPlayer>();
        int nextIdx = combo.NextStroke % 4;
        int stepDur = nextIdx switch
        {
            0 => 17, // 1. Быстрый горизонтальный 360° (~520px)
            1 => 11, // 2. Резкий сверхбыстрый вертикальный 360° (~520px)
            2 => 26, // 3. Медленный мощный выпад вперёд в виде '<' с дамажащими V-волнами
            _ => 18  // 4. Финишер: 2 сверхбыстрых диагональных удара, образующих гигантский крест X!
        };

        int step = combo.AdvanceCustomCombo(
            Type,
            comboCount: 4,
            durationTicks: stepDur,
            comboWindowTicks: 42
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<AcheronSpireSpinHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: stepDur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 14)
            .AddIngredient(ItemID.Bone, 20)
            .AddIngredient(ItemID.Obsidian, 12);

        int calMat = MeleeCrossMod.CalamityItem("PurifiedGel", "AerialiteBar");
        int thorMat = MeleeCrossMod.ThoriumItem("DarkMatter", "UnholyShards");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.Ruby, 3);

        r.AddTile(TileID.Anvils).Register();
    }
}

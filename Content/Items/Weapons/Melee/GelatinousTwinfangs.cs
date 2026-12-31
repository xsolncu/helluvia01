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
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Состояние Ebonian Gel на врагах: режет защиту на -8 на 4 сек и взрывается очищенным гелем при ударе Crimulan!
/// </summary>
public sealed class GelatinousGelMarkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public int EbonianGelTicks { get; private set; }

    public void ApplyEbonianGel(int durationTicks = 4 * 60)
    {
        EbonianGelTicks = Math.Max(EbonianGelTicks, durationTicks);
    }

    public bool TryConsumeEbonianForPurifiedBurst()
    {
        if (EbonianGelTicks <= 0)
            return false;
        EbonianGelTicks = 0;
        return true;
    }

    public override void PostAI(NPC npc)
    {
        if (EbonianGelTicks <= 0)
            return;

        EbonianGelTicks--;
        if (!Main.dedServ && EbonianGelTicks % 8 == 0)
        {
            Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            ParticleSystem.Spawn(
                EffectDrawing.GelatinousEbonianOrbParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.2f, -0.6f)),
                scaleMult: Main.rand.NextFloat(0.45f, 0.80f),
                lifetimeOverride: 13
            );
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (EbonianGelTicks > 0)
            modifiers.Defense.Flat -= 8f;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (EbonianGelTicks > 0)
            drawColor = Color.Lerp(drawColor, new Color(186, 112, 255), 0.24f);
    }
}

internal static class GelatinousIdleHelper
{
    public static bool ShouldDrawIdleTwinfangs(Player p)
    {
        if (!p.active || p.dead || p.invis)
            return false;

        if (p.HeldItem.type != ModContent.ItemType<GelatinousTwinfangs>())
            return false;

        return p.ownedProjectileCounts[ModContent.ProjectileType<GelatinousTwinfangsComboHoldout>()] == 0;
    }
}

/// <summary>
/// Задний парный клык Gelatinous Twinfangs (за персонажем).
/// </summary>
public sealed class GelatinousBackIdleLayer : PlayerDrawLayer
{
    private static readonly Color EbonianViolet = new(168, 52, 255);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Skin);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && GelatinousIdleHelper.ShouldDrawIdleTwinfangs(drawInfo.drawPlayer);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<GelatinousTwinfangs>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GelatinousTwinfangs.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.05f;
        const float scale = 0.32f;
        const float tipAngle = -0.7841f;
        bool flip = p.direction < 0;
        Vector2 origin = new(71f, flip ? (tex.Height - 185f) : 185f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float angle = (p.direction > 0 ? 2.48f : MathHelper.Pi - 2.48f) - breath * p.direction;
        Vector2 pos = p.MountedCenter + new Vector2(-p.direction * 6f, 4f) - Main.screenPosition;
        float rot = angle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * 0.92f, rot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(EbonianViolet, 1.25f), rot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Передний парный клык Gelatinous Twinfangs (в передней руке).
/// </summary>
public sealed class GelatinousFrontIdleLayer : PlayerDrawLayer
{
    private static readonly Color CrimulanRed = new(242, 34, 68);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && GelatinousIdleHelper.ShouldDrawIdleTwinfangs(drawInfo.drawPlayer);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<GelatinousTwinfangs>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GelatinousTwinfangs.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.05f;
        const float scale = 0.33f;
        const float tipAngle = -0.7841f;
        bool flip = p.direction < 0;
        Vector2 origin = new(71f, flip ? (tex.Height - 185f) : 185f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float angle = (p.direction > 0 ? 0.72f : MathHelper.Pi - 0.72f) + breath * p.direction;
        Vector2 pos = p.MountedCenter + new Vector2(p.direction * 7f, 5f) - Main.screenPosition;
        float rot = angle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(CrimulanRed, 1.30f), rot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Gelatinous Twinfangs — Tier 3 (Post-Slime God / Pre-WoF, DamageClass.Melee).
/// ЛКМ (4-шаговый парный танец):
///   1. Ebonian фиолетовый срез (вешает Ebonian Gel: -8 защиты);
///   2. Crimulan алый встречный срез (взрывает Ebonian Gel очищенным гелем на +55% доп. урона);
///   3. Одновременный перекрёстный X-разрез обоими клыками (~225px);
///   4. 360° разворот, выпускающий 2 сходящихся на курсоре гелевых клыка (фиолетовый и алый)!
/// ПКМ (2 заряда, 4.5с): бросает упругий вращающийся клык очищенного геля, рикошетящий до 5 раз
///      (меняя полярность и усиливаясь на +18% за каждый отскок; 5-й удар взрывается!).
/// </summary>
public sealed class GelatinousTwinfangs : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/GelatinousTwinfangs/GelatinousTwinfangs";
    public const string GlowAssetPath = "helluvia01/Content/Assets/GelatinousTwinfangs/GelatinousTwinfangs_Glow";

    private static readonly Color GelDark = new(18, 6, 30);
    private static readonly Color EbonianViolet = new(168, 52, 255);
    private static readonly Color CrimulanRed = new(242, 34, 68);
    private static readonly Color PurifiedCyan = new(156, 246, 255);

    protected override int SwingType => ModContent.ProjectileType<GelatinousTwinfangsComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: EbonianViolet,
            SecondaryColor: CrimulanRed,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.60f,
            PulseSpeed: 7.2f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.78f, 0.26f, 0.85f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 5, silver: 20),
        // Баланс Tier 3 (Post-Slime God / Pre-WoF): 44 урона, 15% крит, UseTicks=11 => ~370-410 DPS голый!
        Damage = 44,
        Crit = 15,
        Knockback = 4.4f,
        UseTicks = 11,
        AutoReuse = true,

        // Точная геометрия 256x256 GelatinousTwinfangs
        Grip = new Vector2(71f, 185f),
        TipAngle = -0.7841f,
        Length = 249f,
        Scale = 0.34f,
        HitBox = 26f,

        BladeLight = new Vector3(0.78f, 0.26f, 0.85f),
        SheenColor = PurifiedCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.34f, PitchVariance = 0.14f, Volume = 0.78f },

        IdleStance = null,
        Charges = new ItemChargesProfile(
            MaxCharges: 2,
            RechargeTicks: 4 * 60 + 30, // 2 заряда, 4.5 сек восстановление
            UseCooldownTicks: 14,
            ReadyLabel: "Purified Ricochet",
            ReadyColor: PurifiedCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: EbonianViolet,
            DarkColor: new Color(22, 8, 36),
            HighlightColor: PurifiedCyan,
            AuraColor: CrimulanRed,
            OutlineColor: new Color(10, 4, 18),
            WaveSpeed: 5.6f,
            BobAmplitude: 0.78f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Slime God / Pre-Wall of Flesh • Melee", EbonianViolet),

                TooltipEntry.Ability("LMB — Polarity Twinfang Combo", EbonianViolet),
                TooltipEntry.Text("[c/A834FF:Ebonian] hits shred [c/A834FF:-8 defense]; [c/F22244:Crimulan] hits detonate it for [c/F22244:+55% bonus damage]."),

                TooltipEntry.Ability("RMB (2 Charges • 4.5s) — Gel Ricochet", CrimulanRed),
                TooltipEntry.Text("Throws a fang that [c/9CF6FF:ricochets up to 5 times] (+18% damage per bounce) and detonates on the 5th hit."),

                TooltipEntry.Quote(
                    "«Split the god of slime in two, and both halves still bite toward the same throat.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GelatinousTwinfangsComboHoldout>()] > 0)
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

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter + aim * 18f,
                aim * 23f,
                ModContent.ProjectileType<GelatinousRicochetFang>(),
                damage,
                knockback * 1.15f,
                player.whoAmI,
                ai0: Type,
                ai1: player.direction
            );
            return false;
        }

        int nextIdx = comboPlayer.NextStroke % 4;
        int stepDur = nextIdx switch
        {
            0 or 1 => 11,
            2 => 13,
            _ => 14
        };

        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 4,
            durationTicks: stepDur,
            comboWindowTicks: 34
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<GelatinousTwinfangsComboHoldout>(),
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
            .AddIngredient(ItemID.Gel, 40)
            .AddIngredient(ItemID.HellstoneBar, 10);

        int purifiedGel = MeleeCrossMod.CalamityItem("PurifiedGel");
        int thorGel = MeleeCrossMod.ThoriumItem("UnstableCore", "DarkMatter");
        int crossMat = purifiedGel > 0 ? purifiedGel : thorGel;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 14, ItemID.PinkGel, 12);

        r.AddTile(TileID.Anvils).Register();
    }
}

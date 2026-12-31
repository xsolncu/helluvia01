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

internal static class MyceliumIdleHelper
{
    public static int GetInHandSickleCount(Player p)
    {
        if (!p.active || p.dead || p.invis)
            return 0;

        if (p.HeldItem.type != ModContent.ItemType<MyceliumCrescent>())
            return 0;

        if (p.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentDanceHoldout>()] > 0)
            return 0;

        int thrown = p.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentThrownSickle>()]
            + p.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentThrowerHoldout>()];
        return Math.Clamp(2 - thrown, 0, 2);
    }
}

/// <summary>
/// Второй (дальний) серп Mycelium Crescent — рисуется ЗА персонажем (BeforeParent Skin),
/// так что рукоять и серп аккуратно уходят за спину/дальнюю руку и не перекрывают грудь.
/// </summary>
public sealed class MyceliumCrescentBackIdleLayer : PlayerDrawLayer
{
    private static readonly Color SporeCyan = new(46, 212, 255);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Skin);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && MyceliumIdleHelper.GetInHandSickleCount(drawInfo.drawPlayer) >= 2;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<MyceliumCrescent>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MyceliumCrescent.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.055f;
        const float scale = 0.24f;
        const float tipAngle = -0.785f;
        bool flip = p.direction < 0;
        Vector2 origin = new(62f, flip ? (tex.Height - 196f) : 196f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        // Задний серп красиво направлен назад-вверх/назад-вниз за спиной персонажа
        float backAngle = (p.direction > 0 ? 2.52f : MathHelper.Pi - 2.52f) - breath * p.direction;
        Vector2 backPos = p.MountedCenter + new Vector2(-p.direction * 6f, 4f) - Main.screenPosition;
        float backRot = backAngle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, backPos, null, drawInfo.colorArmorBody * 0.90f, backRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, backPos, null, EffectDrawing.Emission(SporeCyan, 1.22f), backRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Передний серп Mycelium Crescent в передней руке (рисуется поверх игрока).
/// </summary>
public sealed class MyceliumCrescentDualIdleLayer : PlayerDrawLayer
{
    private static readonly Color SporeCyan = new(46, 212, 255);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && MyceliumIdleHelper.GetInHandSickleCount(drawInfo.drawPlayer) >= 1;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<MyceliumCrescent>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MyceliumCrescent.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.06f;
        const float scale = 0.24f;
        const float tipAngle = -0.785f;
        bool flip = p.direction < 0;
        Vector2 origin = new(62f, flip ? (tex.Height - 196f) : 196f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float frontAngle = (p.direction > 0 ? 0.85f : MathHelper.Pi - 0.85f) + breath * p.direction;
        Vector2 frontPos = p.MountedCenter + new Vector2(p.direction * 8f, 6f) - Main.screenPosition;
        float frontRot = frontAngle + (flip ? tipAngle : -tipAngle);

        drawInfo.DrawDataCache.Add(new DrawData(tex, frontPos, null, drawInfo.colorArmorBody, frontRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, frontPos, null, EffectDrawing.Emission(SporeCyan, 1.35f), frontRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Mycelium Crescent — Tier 2 (Post-Crabulon) парные грибные серпы.
/// ЛКМ: 6-шаговый 3D-танец одновременных парных ударов по разным осям (kill-aura мясорезка со шлейфами шире самих серпов).
/// ПКМ: последовательно кидает 1-й, затем 2-й серп с рикошетом по 3 целям и возвратом (игрок безоружен, пока не вернутся).
/// </summary>
public sealed class MyceliumCrescent : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/MyceliumCrescent/MyceliumCrescent";
    public const string GlowAssetPath = "helluvia01/Content/Assets/MyceliumCrescent/MyceliumCrescent_Glow";

    private static readonly Color DeepMycelium = new(10, 18, 44);
    private static readonly Color ElectricBlue = new(36, 168, 255);
    private static readonly Color BiolumCyan = new(62, 238, 255);
    private static readonly Color SporeWhite = new(226, 252, 255);

    protected override int SwingType => ModContent.ProjectileType<MyceliumCrescentDanceHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricBlue,
            SecondaryColor: BiolumCyan,
            Intensity: 3.10f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.60f,
            PulseSpeed: 7.2f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.22f, 0.78f, 1.15f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 3, silver: 20),
        Damage = 32,
        Crit = 12,
        Knockback = 4.2f,
        UseTicks = 13,
        AutoReuse = true,

        // Компактные парные серпы (Scale = 0.24f!), при этом аура шлейфов и хитбокс намеренно шире!
        Grip = new Vector2(62f, 196f),
        TipAngle = -0.785f,
        Length = 230f,
        Scale = 0.24f,
        HitBox = 26f,

        BladeLight = new Vector3(0.22f, 0.78f, 1.15f),
        SheenColor = BiolumCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.36f, PitchVariance = 0.14f, Volume = 0.75f },

        // Отрисовкой обоих серпов в покое управляет MyceliumCrescentDualIdleLayer (учитывает безоружность в ПКМ)
        IdleStance = null,
        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ElectricBlue,
            DarkColor: new Color(10, 20, 48),
            HighlightColor: SporeWhite,
            AuraColor: BiolumCyan,
            OutlineColor: new Color(6, 10, 26),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.78f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 485f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Crabulon • Melee", ElectricBlue),

                TooltipEntry.Ability("LMB — Dual Sickle Flurry", ElectricBlue),
                TooltipEntry.Text("Wide 6-step dual-sickle combo striking around you."),

                TooltipEntry.Ability("RMB — Twin Ricochet Throw", BiolumCyan),
                TooltipEntry.Text("Throws both sickles; each ricochets across up to [c/3EEEFF:3 enemies] before returning (disarmed until both return)."),

                TooltipEntry.Quote(
                    "«Two small hooks in hand; an entire storm of spores around the body.»"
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
        // Игрок безоружен, пока брошенные серпы не вернулись!
        if (player.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentThrownSickle>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentThrowerHoldout>()] > 0)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<MyceliumCrescentDanceHoldout>()] > 0)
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

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<MyceliumCrescentThrowerHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // 6-шаговая 3D kill-aura комбинация одновременных парных ударов
        int duration = Math.Max(9, player.itemAnimationMax);
        int step = player.GetModPlayer<MeleeComboPlayer>().AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: duration,
            comboWindowTicks: 38
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<MyceliumCrescentDanceHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: step == 5 ? duration + 6 : duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.GlowingMushroom, 25)
            .AddRecipeGroup(RecipeGroupID.IronBar, 8);

        int calFungus = MeleeCrossMod.CalamityItem("FungalSymbiote", "Mycoroot", "Mushroot");
        int thorFungus = MeleeCrossMod.ThoriumItem("GlowingMarineKelp", "SmoothCoal");
        int crossMat = calFungus > 0 ? calFungus : thorFungus;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 1, ItemID.Sapphire, 5);

        r.AddTile(TileID.Anvils).Register();
    }
}

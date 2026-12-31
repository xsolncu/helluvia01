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

/// <summary>
/// Voltaic Jellyspear — Tier 2 (Post-Queen Jellyfish / Sunken Sea) грозовое копьё с неоново-розовыми разрядами.
/// ЛКМ: 3-ударное комбо (колющий выпад -> горизонтальный 360° с разворота -> мощный обратный горизонтальный 360°),
///      где КАЖДЫЙ удар обрушивает с небес несколько розовых молний (на 360°-ударах — и влево, и вправо!).
/// ПКМ (КД 4.5с): WASD-блинк на ~200px -> анимированный мощный выпад к курсору + пробивающая розовая молния вперёд!
/// </summary>
public sealed class VoltaicJellyspear : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/VoltaicJellyspear/VoltaicJellyspear";
    public const string GlowAssetPath = "helluvia01/Content/Assets/VoltaicJellyspear/VoltaicJellyspear_Glow";

    private static readonly Color AbyssIndigo = new(18, 8, 34);
    private static readonly Color NeonPink = new(255, 62, 168);
    private static readonly Color ElectricMagenta = new(255, 114, 212);
    private static readonly Color ArcWhite = new(255, 242, 250);

    protected override int SwingType => ModContent.ProjectileType<VoltaicJellyspearComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: NeonPink,
            SecondaryColor: ElectricMagenta,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.60f,
            PulseSpeed: 8.4f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(1.05f, 0.24f, 0.72f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 3, silver: 60),
        Damage = 44,
        Crit = 12,
        Knockback = 5.8f,
        UseTicks = 20,
        AutoReuse = true,

        // Точная геометрия 256x256 VoltaicJellyspear
        Grip = new Vector2(78f, 178f),
        TipAngle = -0.7848f,
        Length = 238f,
        Scale = 0.58f,
        HitBox = 28f,

        BladeLight = new Vector3(1.05f, 0.24f, 0.72f),
        SheenColor = ElectricMagenta,
        SwingSound = SoundID.Item71 with { Pitch = 0.22f, PitchVariance = 0.14f, Volume = 0.80f },

        IdleStance = new(
            BladeAngle: 2.10f,
            HandOffset: new Vector2(-4f, 4f),
            TwoHanded: true,
            BreathAmplitude: 0.035f,
            BreathSpeed: 2.5f,
            PostComboFlourishTicks: 14,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 4 * 60 + 30, // 4.5 сек КД
            UseCooldownTicks: 18,
            ReadyLabel: "Voltaic Blink",
            ReadyColor: NeonPink
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: NeonPink,
            DarkColor: new Color(28, 10, 44),
            HighlightColor: ArcWhite,
            AuraColor: ElectricMagenta,
            OutlineColor: new Color(12, 4, 22),
            WaveSpeed: 5.8f,
            BobAmplitude: 0.82f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 490f,
            ShowTitleLightning: true,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Evil Boss / Queen Jellyfish • Melee", NeonPink),

                TooltipEntry.Ability("LMB — Skybolt Spear Combo", NeonPink),
                TooltipEntry.Text("3-step spear combo calling down lightning bolts on every strike."),

                TooltipEntry.Ability("RMB (4.5s CD) — Voltaic Blink", ElectricMagenta),
                TooltipEntry.Text("Blinks along your [c/FF72D4:WASD] direction and immediately fires a piercing lightning lance."),

                TooltipEntry.Quote(
                    "«Deep-sea voltage does not warn—it blinks, then splits the tide.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VoltaicJellyspearComboHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<VoltaicJellyspearBlinkHoldout>()] > 0)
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

            Vector2 blinkDir = EffectDrawing.ResolvePlayerWasdDirection(player, aim);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                blinkDir,
                ModContent.ProjectileType<VoltaicJellyspearBlinkHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(14, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: duration,
            comboWindowTicks: 38
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<VoltaicJellyspearComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: step == 2 ? duration + 3 : duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.Coral, 8)
            .AddIngredient(ItemID.PinkGel, 8)
            .AddIngredient(ItemID.FallenStar, 6);

        int thorMat = MeleeCrossMod.ThoriumItem("AquaiteBar", "JellyfishResonator");
        int calMat = MeleeCrossMod.CalamityItem("SeaPrism", "AerialiteBar");
        int crossMat = thorMat > 0 ? thorMat : calMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.SharkFin, 3);

        r.AddTile(TileID.Anvils).Register();
    }
}

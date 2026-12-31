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
/// Skyforged Rapier — Tier 2 (Aerialite / Sky) сверхбыстрая изящная фехтовальная рапира.
/// ЛКМ: молниеносное комбо из колющих выпадов разной высоты и длины; каждый удар вешает +1 метку (до 100),
///      увеличивающую урон рапиры по цели на +1 плоского урона за каждую метку (сбиваются при получении урона
///      от этого моба или через 2.5 сек без ударов).
/// ПКМ (2 заряда, 4с): мощный резкий дэш-выпад по WASD (+5 меток и пробивание всех врагов на линии).
/// </summary>
public sealed class SkyforgedRapier : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/SkyforgedRapier/SkyforgedRapier";
    public const string GlowAssetPath = "helluvia01/Content/Assets/SkyforgedRapier/SkyforgedRapier_Glow";

    private static readonly Color SkySteelDark = new(18, 36, 62);
    private static readonly Color SkyCyan = new(76, 226, 255);
    private static readonly Color WingGold = new(255, 214, 102);
    private static readonly Color WindWhite = new(245, 253, 255);

    protected override int SwingType => ModContent.ProjectileType<SkyforgedRapierThrustHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SkyCyan,
            SecondaryColor: WingGold,
            Intensity: 3.10f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.58f,
            CoreOpacity: 1.60f,
            PulseSpeed: 7.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.32f, 0.88f, 1.15f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 3, silver: 80),
        Damage = 24,
        Crit = 16,
        Knockback = 2.6f,
        UseTicks = 8, // Сверхбыстрая фехтовальная скорость!
        AutoReuse = true,

        // Точная геометрия 256x256 SkyforgedRapier
        Grip = new Vector2(53f, 187f),
        TipAngle = -0.7625f,
        Length = 267f,
        Scale = 0.44f,
        HitBox = 20f,

        BladeLight = new Vector3(0.32f, 0.88f, 1.15f),
        SheenColor = SkyCyan,
        SwingSound = SoundID.Item1 with { Pitch = 0.62f, PitchVariance = 0.16f, Volume = 0.62f },

        IdleStance = new(
            BladeAngle: 0.42f,
            HandOffset: new Vector2(4f, 2f),
            TwoHanded: false,
            BreathAmplitude: 0.025f,
            BreathSpeed: 2.6f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 2,
            RechargeTicks: 4 * 60, // 2 заряда, 4 сек восстановление
            UseCooldownTicks: 14,
            ReadyLabel: "Skyforged Lunge",
            ReadyColor: SkyCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SkyCyan,
            DarkColor: new Color(14, 28, 52),
            HighlightColor: WindWhite,
            AuraColor: WingGold,
            OutlineColor: new Color(8, 16, 30),
            WaveSpeed: 6.2f,
            BobAmplitude: 0.72f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Evil Boss / Aerialite • Melee", SkyCyan),

                TooltipEntry.Ability("LMB — Fencing Flurry & Marks", SkyCyan),
                TooltipEntry.Text("Rapid thrusts stacking [c/4CE2FF:Marks] ([c/FFD666:+1 flat damage/mark], up to [c/F5FDFF:100]).\nMarks reset if the target hits you or after [c/4CE2FF:2.5s] without hitting it."),

                TooltipEntry.Ability("RMB (2 Charges • 4s) — Gale Dash-Lunge", WingGold),
                TooltipEntry.Text("WASD directional dash-lunge with brief evasion for [c/F5FDFF:240% damage] and [c/4CE2FF:+5 Marks]."),

                TooltipEntry.Quote(
                    "«Untouched, the needle becomes a tempest; one slip, and the wind forgets.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<SkyforgedRapierDashHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SkyforgedRapierThrustHoldout>()] > 0)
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

            Vector2 dashDir = EffectDrawing.ResolvePlayerWasdDirection(player, aim);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                dashDir,
                ModContent.ProjectileType<SkyforgedRapierDashHoldout>(),
                damage,
                knockback * 1.45f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // Сверхбыстрое 5-ударное фехтовальное комбо разной высоты и длины!
        int duration = Math.Max(6, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: duration,
            comboWindowTicks: 28
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<SkyforgedRapierThrustHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.Feather, 8)
            .AddIngredient(ItemID.FallenStar, 6)
            .AddIngredient(ItemID.SunplateBlock, 12);

        int calAero = MeleeCrossMod.CalamityItem("AerialiteBar");
        int thorSky = MeleeCrossMod.ThoriumItem("SkywareBar", "Petal");
        int crossMat = calAero > 0 ? calAero : thorSky;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.GoldBar, 8);

        r.AddTile(TileID.Anvils).Register();
    }
}

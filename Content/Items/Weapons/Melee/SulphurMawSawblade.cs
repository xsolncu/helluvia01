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
/// Sulphur Maw Sawblade — Tier 4 (Post-Aquatic Scourge / Acid Rain, DamageClass.Melee, TOXYN).
/// Баланс Early HM: 82 урона, 12% крит, UseTicks=18 => ~680-780 DPS голый (+ разгон TOXYN)!
/// ЛКМ: 3-шаговая серия цепной пилы (2.5D горизонтальный 2-хит пропил -> кислотный апперкот с каплями ->
///      360° прокрут с веером ядовитых зубьев).
/// ПКМ (удержание до 2.2с, КД 6с): форсаж цепи — непрерывное перемалывание перед собой + серный взрыв по TOXYN при отпускании!
/// </summary>
public sealed class SulphurMawSawblade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/SulphurMawSawblade/SulphurMawSawblade";
    public const string GlowAssetPath = "helluvia01/Content/Assets/SulphurMawSawblade/SulphurMawSawblade_Glow";

    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color SulphurYellow = new(226, 255, 118);
    private static readonly Color VenomCore = new(244, 255, 214);

    protected override int SwingType => ModContent.ProjectileType<SulphurMawComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: AcidLime,
            SecondaryColor: SulphurYellow,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.65f,
            PulseSpeed: 8.0f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.48f, 1.05f, 0.24f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 8, silver: 20),
        Damage = 82,
        Crit = 12,
        Knockback = 6.8f,
        UseTicks = 18,
        AutoReuse = true,

        // Точная геометрия 256x256 SulphurMawSawblade
        Grip = new Vector2(66f, 190f),
        TipAngle = -0.7875f,
        Length = 245f,
        Scale = 0.64f,
        HitBox = 40f,

        BladeLight = new Vector3(0.48f, 1.05f, 0.24f),
        SheenColor = SulphurYellow,
        SwingSound = SoundID.Item23 with { Pitch = -0.18f, Volume = 0.80f },

        IdleStance = new(
            BladeAngle: -0.78f,
            HandOffset: new Vector2(2f, -3f),
            ArmAngle: -0.74f,
            TwoHanded: true,
            BreathAmplitude: 0.025f,
            BreathSpeed: 2.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.65f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 6 * 60,
            UseCooldownTicks: 20,
            ReadyLabel: "Sulphur Overdrive",
            ReadyColor: AcidLime
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: AcidLime,
            DarkColor: new Color(18, 28, 12),
            HighlightColor: VenomCore,
            AuraColor: SulphurYellow,
            OutlineColor: new Color(8, 14, 6),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.72f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Early Hardmode / Post-Aquatic Scourge • Melee", AcidLime),

                TooltipEntry.Ability("LMB — Chainsaw Combo", AcidLime),
                TooltipEntry.Text("3-step saw combo flinging acid projectiles that stack [c/B0FF60:TOXYN]."),

                TooltipEntry.Ability("RMB (Hold up to 2.6s • 6s CD) — Chain Overdrive", SulphurYellow),
                TooltipEntry.Text("Shreds foes forward stacking [c/B0FF60:TOXYN]; release to launch an acid crescent that [c/F4FFD6:detonates TOXYN]."),

                TooltipEntry.Quote(
                    "«Saltwater rusts iron—sulphurous acid just sharpens the teeth.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<SulphurMawComboHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SulphurMawOverdriveHoldout>()] > 0)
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
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<SulphurMawOverdriveHoldout>(),
                damage,
                knockback * 0.8f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(12, player.itemAnimationMax);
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
            ModContent.ProjectileType<SulphurMawComboHoldout>(),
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
            .AddIngredient(ItemID.CursedFlame, 14)
            .AddIngredient(ItemID.SharkFin, 4)
            .AddIngredient(ItemID.Cog, 20);

        int calSulphur = MeleeCrossMod.CalamityItem("SulphuricScale", "CorrodedFossil");
        int thorMat = MeleeCrossMod.ThoriumItem("AbyssalChitin", "BioMatter");
        int crossMat = calSulphur > 0 ? calSulphur : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.TitaniumBar, 8);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

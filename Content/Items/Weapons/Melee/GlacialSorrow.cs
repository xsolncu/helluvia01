#nullable enable
using System;
using helluvia01.Content.DamageClasses;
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
/// Управляет нарастающим ледяным лезвием (+10px/удар до +100px),
/// 4-ступенчатым акробатическим ПКМ и защитой во время ПКМ:
/// - Полная неуязвимость к урону от столкновения с врагами;
/// - Снижение урона от вражеских прожектайлов на 35%!
/// </summary>
public sealed class GlacialSorrowPlayer : ModPlayer
{
    public const float BonusPerStrikePx = 10f;
    public const float MaxIceExtensionPx = 100f;
    public const int IceDecayTicks = 150;
    public const int RmbComboWindowTicks = 140;
    public const float RmbProjectileDamageReduction = 0.35f;

    public float IceBladeExtensionPx { get; private set; }
    private int _iceDecayTimer;

    public int NextRmbStage { get; private set; } // 0..3
    private int _rmbComboWindow;
    private int _rmbActiveProtectionTicks;

    public bool IsRmbProtected => _rmbActiveProtectionTicks > 0;

    public void ExtendIceBlade()
    {
        IceBladeExtensionPx = MathF.Min(MaxIceExtensionPx, IceBladeExtensionPx + BonusPerStrikePx);
        _iceDecayTimer = IceDecayTicks;
    }

    public void KeepRmbProtectionActive(int ticks = 3)
    {
        if (ticks > _rmbActiveProtectionTicks)
            _rmbActiveProtectionTicks = ticks;
    }

    public int ConsumeRmbStage(out bool completedFullCombo)
    {
        int stage = NextRmbStage;
        if (stage >= 3)
        {
            NextRmbStage = 0;
            _rmbComboWindow = 0;
            completedFullCombo = true;
        }
        else
        {
            NextRmbStage = stage + 1;
            _rmbComboWindow = RmbComboWindowTicks;
            completedFullCombo = false;
        }
        return stage;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_rmbActiveProtectionTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_rmbActiveProtectionTicks <= 0)
            return;

        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing) && causing is Projectile hostileProj && hostileProj.hostile)
            modifiers.FinalDamage *= (1f - RmbProjectileDamageReduction);
    }

    public override void ResetEffects()
    {
        if (_rmbActiveProtectionTicks > 0)
            _rmbActiveProtectionTicks--;
    }

    public override void PostUpdate()
    {
        if (_iceDecayTimer > 0)
        {
            _iceDecayTimer--;
            if (_iceDecayTimer == 0)
                IceBladeExtensionPx = 0f;
        }

        if (_rmbComboWindow > 0)
        {
            _rmbComboWindow--;
            if (_rmbComboWindow == 0)
                NextRmbStage = 0;
        }
    }

    public override void UpdateDead()
    {
        IceBladeExtensionPx = 0f;
        _iceDecayTimer = 0;
        NextRmbStage = 0;
        _rmbComboWindow = 0;
        _rmbActiveProtectionTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

public sealed class GlacialSorrow : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/GlacialSorrow/GlacialSorrow";
    public const string GlowAssetPath = "helluvia01/Content/Assets/GlacialSorrow/GlacialSorrow_Glow";

    private static readonly Color FrostCyan = new(86, 224, 255);
    private static readonly Color IceBlue = new(148, 242, 255);
    private static readonly Color GlacialWhite = new(244, 253, 255);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<DaggerDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<GlacialSorrowSlashHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: FrostCyan,
            SecondaryColor: IceBlue,
            Intensity: 3.15f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.58f,
            CoreOpacity: 1.65f,
            PulseSpeed: 7.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.32f, 0.88f, 1.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 8, silver: 50),
        Damage = 68,
        Crit = 18,
        Knockback = 3.2f,
        UseTicks = 8,
        AutoReuse = true,

        Grip = new Vector2(67f, 188f),
        TipAngle = -0.7803f,
        Length = 258f,
        Scale = 0.28f,
        HitBox = 24f,

        BladeLight = new Vector3(0.32f, 0.88f, 1.22f),
        SheenColor = IceBlue,
        SwingSound = SoundID.Item71 with { Pitch = 0.52f, PitchVariance = 0.14f, Volume = 0.72f },

        IdleStance = new(
            BladeAngle: 0.74f,
            HandOffset: new Vector2(4f, 3f),
            TwoHanded: false,
            BreathAmplitude: 0.03f,
            BreathSpeed: 2.5f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.55f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 5 * 60,
            UseCooldownTicks: 10,
            ReadyLabel: "Glacial Acrobatics",
            ReadyColor: FrostCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: FrostCyan,
            DarkColor: new Color(12, 26, 48),
            HighlightColor: GlacialWhite,
            AuraColor: IceBlue,
            OutlineColor: new Color(6, 14, 28),
            WaveSpeed: 5.6f,
            BobAmplitude: 0.72f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 500f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Cryogen • Dagger (+20% Pen • +50% Backstab • +25% Crit)", IceBlue),

                TooltipEntry.Ability("LMB — Extending Cryo Flurry", FrostCyan),
                TooltipEntry.Text("Rapid strikes that extend blade reach with each consecutive swing."),

                TooltipEntry.Ability("RMB (4-Stage Combo • 5s CD) — Cryo Acrobatic Assault", GlacialWhite),
                TooltipEntry.Text("Grants [c/94F2FF:contact immunity] and [c/56E0FF:35% projectile DR] while firing homing icicles across 4 stages:\n1. Surge -> 2. Invulnerable phase-dash -> 3. Triple backflip volley -> 4. Freezing rift blink."),

                TooltipEntry.Quote(
                    "«Each swing freezes the air a little farther—until the dagger reaches like a spear.»"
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
        Item.DamageType = ModContent.GetInstance<DaggerDamageClass>();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GlacialSorrowAcrobatHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            var gp = player.GetModPlayer<GlacialSorrowPlayer>();
            if (gp.NextRmbStage == 0 && Profile.Charges is { } charges)
                return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);
            return true;
        }

        if (player.ownedProjectileCounts[ModContent.ProjectileType<GlacialSorrowSlashHoldout>()] > 0)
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
            var gp = player.GetModPlayer<GlacialSorrowPlayer>();
            int stage = gp.ConsumeRmbStage(out bool completedFullCombo);

            if (completedFullCombo && Profile.Charges is { } charges)
                player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges);

            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<GlacialSorrowAcrobatHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: stage,
                ai1: Type
            );
            return false;
        }

        int duration = Math.Max(6, player.itemAnimationMax);
        int step = player.GetModPlayer<MeleeComboPlayer>().AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: duration,
            comboWindowTicks: 32
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<GlacialSorrowSlashHoldout>(),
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
            .AddIngredient(ItemID.FrostCore, 2)
            .AddIngredient(ItemID.SoulofFlight, 10)
            .AddIngredient(ItemID.IceBlock, 40);

        int cryonic = MeleeCrossMod.CalamityItem("CryonicBar");
        int thorIce = MeleeCrossMod.ThoriumItem("IcyShard", "CryoBar");
        int crossMat = cryonic > 0 ? cryonic : thorIce;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.TitaniumBar, 8);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

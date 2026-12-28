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
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет поиском летящего молота Abyssal Pressure Hammer и краткой защитой от контакта
/// при телепорте к молоту по нажатию ЛКМ!
/// </summary>
public sealed class AbyssalPressureHammerPlayer : ModPlayer
{
    private int _noContactTicks;

    public void GrantNoContact(int ticks = 22) => _noContactTicks = Math.Max(_noContactTicks, ticks);

    public Projectile? FindActiveThrownHammer()
    {
        int type = ModContent.ProjectileType<AbyssalHammerThrown>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                return p;
        }
        return null;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_noContactTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ResetEffects()
    {
        if (_noContactTicks > 0)
            _noContactTicks--;
    }

    public override void UpdateDead() => _noContactTicks = 0;
    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Abyssal Pressure Hammer — Tier 5 #5 (Post-Anahita & Leviathan, OccultDamageClass, Tier 3 Corruption Apostate).
/// </summary>
public sealed class AbyssalPressureHammer : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/AbyssalPressureHammer/AbyssalPressureHammer";
    public const string GlowAssetPath = "helluvia01/Content/Assets/AbyssalPressureHammer/AbyssalPressureHammer_Glow";

    private static readonly Color AbyssCrimson = new(224, 28, 52);
    private static readonly Color AbyssNavy = new(26, 92, 232);
    private static readonly Color PressureCore = new(255, 214, 224);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<AbyssalHammerSlamHoldout>();

    // Tier 3 Corruption: Apostate!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was crushed beneath the abyssal pressure of their own hammer.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 32, 12f, 44f, AbyssCrimson, AbyssNavy, 0.90f, 10, 22, 1.52f);
        ParticleSystem.SpawnBurst(EffectDrawing.AbyssalCrimsonSoulOrbParticle, pos, 20, 4f, 16f, 0.90f, 1.70f);
        ParticleSystem.SpawnBurst(EffectDrawing.AbyssalNavySoulOrbParticle, pos, 20, 4f, 16f, 0.90f, 1.70f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: AbyssCrimson,
            SecondaryColor: AbyssNavy,
            Intensity: 2.95f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.55f,
            PulseSpeed: 5.4f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.95f, 0.22f, 0.72f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 14, silver: 80),
        Damage = 310,
        Crit = 16,
        Knockback = 10.5f,
        UseTicks = 24,
        AutoReuse = true,

        // Точная геометрия 256x256 AbyssalPressureHammer
        Grip = new Vector2(68f, 189f),
        TipAngle = -0.7999f,
        Length = 208f,
        Scale = 0.62f,
        HitBox = 44f,

        BladeLight = new Vector3(0.95f, 0.22f, 0.72f),
        SheenColor = AbyssCrimson,
        SwingSound = SoundID.Item71 with { Pitch = -0.42f, Volume = 0.95f },

        IdleStance = new(
            BladeAngle: -0.92f,
            HandOffset: new Vector2(2f, 3f),
            ArmAngle: -0.85f,
            TwoHanded: true,
            BreathAmplitude: 0.02f,
            BreathSpeed: 1.8f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.50f
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: AbyssCrimson,
            DarkColor: new Color(8, 10, 28),
            HighlightColor: PressureCore,
            AuraColor: AbyssNavy,
            OutlineColor: new Color(5, 6, 18),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.70f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 520f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Colossal Deep-Sea Warhammer — Occult • Tier 3 Corruption (Apostate)", AbyssNavy),

                TooltipEntry.Ability("LMB (Hold 2s • Release to Cancel) — Near-Fullscreen Abyssal Pressure Smash", AbyssCrimson),
                TooltipEntry.Text("Hold LMB to condense abyssal pressure for [c/FFD6E0:2s] (release early to cancel), then unleash a [c/E01C34:720px shockwave]\nacross nearly the whole screen, scattering homing [c/1A5CE8:crimson-navy abyssal souls]."),

                TooltipEntry.Ability("RMB (2s Charge) — Abyssal Boomerang Throw -> LMB Teleport Slam", PressureCore),
                TooltipEntry.Text("Charges for 2s and hurls the hammer toward your cursor ([c/E01C34:300% LMB damage]), triggering an\n[c/1A5CE8:abyssal explosion & soul burst] on every enemy hit, slowing at peak before returning."),
                TooltipEntry.Bullet("[c/FFD6E0:Snap Slam:] Press [c/E01C34:LMB while the hammer is in flight] to teleport straight to it and smash instantly!"),

                TooltipEntry.Quote(
                    "«Ten thousand fathoms compressed into a single blow—the ocean answers when it lands.»"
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
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AbyssalHammerSlamHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<AbyssalHammerThrowHoldout>()] > 0)
            return false;

        bool hasThrown = player.ownedProjectileCounts[ModContent.ProjectileType<AbyssalHammerThrown>()] > 0;

        // ПКМ нельзя нажать повторно, пока молот уже в полёте; а ЛКМ — МОЖНО (для телепорта и мгновенного удара!)
        if (player.altFunctionUse == 2 && hasThrown)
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

        var hp = player.GetModPlayer<AbyssalPressureHammerPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AbyssalHammerThrowHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // ЛКМ во время полёта молота -> ТЕЛЕПОРТ к молоту + мгновенный полноэкранный удар ЛКМ!
        Projectile? thrown = hp.FindActiveThrownHammer();
        if (thrown != null)
        {
            Vector2 startWorld = player.MountedCenter;
            Vector2 targetCenter = thrown.Center;
            Vector2 delta = targetCenter - startWorld;

            // Анти-клип телепорт к позиции молота
            MeleeMotionHelper.SafeStepMove(player, delta, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            player.velocity *= 0.25f;
            player.fallStart = (int)(player.position.Y / 16f);
            hp.GrantNoContact(24);
            thrown.Kill();

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.25f, Volume = 0.90f }, startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(startWorld, 20, 10f, 36f, AbyssNavy, AbyssCrimson, 0.89f, 8, 16, 1.32f);
                ParticleSystem.SpawnBurst(EffectDrawing.AbyssalNavySoulOrbParticle, startWorld, 12, 4f, 14f, 0.80f, 1.45f);
            }

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AbyssalHammerSlamHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: 1f, // Instant slam (0 сек задержки)!
                ai1: Type
            );
            return false;
        }

        // Обычный ЛКМ -> 2-секундная задержка + сокрушительный удар почти во весь экран!
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<AbyssalHammerSlamHoldout>(),
            damage,
            knockback * 1.35f,
            player.whoAmI,
            ai0: 0f, // Full 2s windup!
            ai1: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.ChlorophyteBar, 14)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.SharkFin, 6);

        int calMat = MeleeCrossMod.CalamityItem("DepthCells", "Lumenyl");
        int thorMat = MeleeCrossMod.ThoriumItem("AbyssalChitin", "CursedCloth");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 14, ItemID.Coral, 12);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

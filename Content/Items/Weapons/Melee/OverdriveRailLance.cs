#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет конденсатором Overdrive (0..100%) и неуязвимостью к контактному урону
/// во время Overdrive-рывка ПКМ для Overdrive Rail-Lance!
/// </summary>
public sealed class OverdriveRailLancePlayer : ModPlayer
{
    public const float ChargePerHit = 0.12f;
    public const int OverdriveDurationTicks = 6 * 60; // OVERDRIVE тратится ровно за 6 секунд!
    public const float OverdriveDrainPerTick = 1f / OverdriveDurationTicks;
    public const int DecayDelayTicks = 270;

    public float Capacitor01 { get; private set; }
    public bool IsOverdriveActive { get; private set; }
    private int _decayDelay;
    private int _noContactTicks;

    public void GrantNoContact(int ticks = 6) => _noContactTicks = Math.Max(_noContactTicks, ticks);

    public void AddCapacitorCharge(float amount = ChargePerHit)
    {
        // Пока активен 6-секундный OVERDRIVE, шкала расходуется и не перезаполняется до завершения
        if (IsOverdriveActive)
            return;

        bool wasOverdrive = IsOverdriveActive;
        Capacitor01 = Math.Clamp(Capacitor01 + amount, 0f, 1f);
        _decayDelay = DecayDelayTicks;

        if (Capacitor01 >= 0.999f)
        {
            Capacitor01 = 1f;
            IsOverdriveActive = true;
            if (!wasOverdrive && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.35f, Volume = 0.85f }, Player.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 18, 10f, 34f, new Color(64, 232, 255), Color.White, 0.89f, 8, 15, 1.25f);
                ParticleSystem.SpawnBurst(EffectDrawing.RailgunSparkShardParticle, Player.MountedCenter, 12, 4f, 15f, 0.70f, 1.30f);
                if (Player.whoAmI == Main.myPlayer)
                    CombatText.NewText(Player.Hitbox, new Color(96, 238, 255), "RAILGUN OVERDRIVE!", dramatic: true);
            }
        }
    }

    public bool TryConsumeOverdriveForDash()
    {
        if (!IsOverdriveActive)
            return false;

        Capacitor01 = 0f;
        IsOverdriveActive = false;
        _decayDelay = 0;
        return true;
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

    public override void PostUpdateEquips()
    {
        if (IsOverdriveActive && Player.HeldItem.type == ModContent.ItemType<OverdriveRailLance>())
            Player.GetAttackSpeed(DamageClass.Melee) += 0.20f;
    }

    public override void PostUpdate()
    {
        if (IsOverdriveActive)
        {
            // OVERDRIVE плавно расходуется ровно за 6 секунд (360 тиков)!
            Capacitor01 = MathF.Max(0f, Capacitor01 - OverdriveDrainPerTick);
            if (Capacitor01 <= 0.001f)
            {
                Capacitor01 = 0f;
                IsOverdriveActive = false;
                _decayDelay = 0;
            }
        }
        else if (_decayDelay > 0)
        {
            _decayDelay--;
        }
        else if (Capacitor01 > 0f)
        {
            Capacitor01 = MathF.Max(0f, Capacitor01 - 0.0040f);
        }

        if (!Main.dedServ && IsOverdriveActive && Player.active && !Player.dead
            && Player.HeldItem.type == ModContent.ItemType<OverdriveRailLance>()
            && Main.GameUpdateCount % 5 == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.RailgunArcNeedleParticle : EffectDrawing.RailgunSparkShardParticle,
                Player.MountedCenter + new Vector2(Player.direction * Main.rand.NextFloat(10f, 44f), Main.rand.NextFloat(-24f, 6f)),
                Main.rand.NextVector2Circular(3.5f, 3.5f),
                scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                lifetimeOverride: 13
            );
        }
    }

    public override void UpdateDead()
    {
        Capacitor01 = 0f;
        IsOverdriveActive = false;
        _decayDelay = 0;
        _noContactTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Индикатор конденсатора Overdrive Rail-Lance под локальным игроком.
/// </summary>
public sealed class OverdriveRailLanceGaugeOverlay : ModSystem
{
    private static readonly Color GunmetalDark = new(14, 22, 38);
    private static readonly Color ElectricCyan = new(64, 232, 255);
    private static readonly Color CoreWhite = new(240, 252, 255);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<OverdriveRailLance>())
            return;

        var lp = p.GetModPlayer<OverdriveRailLancePlayer>();
        if (lp.Capacitor01 <= 0.005f && !lp.IsOverdriveActive)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        EffectDrawing.DrawMeleeChargeBar(
            sb,
            p.Bottom + new Vector2(0f, 18f),
            lp.Capacitor01,
            widthPx: 64f,
            darkColor: GunmetalDark,
            fillColor: lp.IsOverdriveActive ? CoreWhite : ElectricCyan,
            coreColor: Color.White
        );

        if (lp.IsOverdriveActive)
        {
            Vector2 labelPos = p.Bottom + new Vector2(0f, 30f) - Main.screenPosition;
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string txt = "OVERDRIVE";
            Vector2 orig = font.MeasureString(txt) * 0.5f;
            float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Color c = Color.Lerp(ElectricCyan, Color.White, pulse * 0.65f);
            sb.DrawString(font, txt, labelPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.70f, SpriteEffects.None, 0f);
            sb.DrawString(font, txt, labelPos, c, 0f, orig, 0.70f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Overdrive Rail-Lance — Tier 5 #3 (Post-Destroyer / Mechanical, DamageClass.Melee).
/// </summary>
public sealed class OverdriveRailLance : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/OverdriveRailLance/OverdriveRailLance";
    public const string GlowAssetPath = "helluvia01/Content/Assets/OverdriveRailLance/OverdriveRailLance_Glow";
    public const int RmbManaCost = 55;

    private static readonly Color ElectricCyan = new(64, 232, 255);
    private static readonly Color DeepAzure = new(24, 118, 224);
    private static readonly Color ArcWhite = new(240, 252, 255);

    protected override int SwingType => ModContent.ProjectileType<OverdriveRailLanceThrustHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricCyan,
            SecondaryColor: DeepAzure,
            Intensity: 2.85f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.55f,
            CoreOpacity: 1.55f,
            PulseSpeed: 7.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.28f, 0.92f, 1.28f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 13, silver: 60),
        Damage = 124,
        Crit = 16,
        Knockback = 7.6f,
        UseTicks = 15,
        AutoReuse = true,

        Grip = new Vector2(51f, 204f),
        TipAngle = -0.7910f,
        Length = 266f,
        Scale = 0.58f,
        HitBox = 38f,

        BladeLight = new Vector3(0.28f, 0.92f, 1.28f),
        SheenColor = ElectricCyan,
        SwingSound = SoundID.Item94 with { Pitch = 0.25f, PitchVariance = 0.14f, Volume = 0.78f },

        // Надёжная проверенная IdleStance (копьё всегда чётко видно в покое!)
        IdleStance = new(
            BladeAngle: -0.58f,
            HandOffset: new Vector2(2f, 2f),
            ArmAngle: -0.62f,
            TwoHanded: true,
            BreathAmplitude: 0.025f,
            BreathSpeed: 2.2f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.45f
        ),

        // ПКМ: рывок к курсору, КД 1 секунда, расход 55 маны!
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 60, // 1 секунда КД!
            UseCooldownTicks: 10,
            ReadyLabel: "Rail Dash",
            ReadyColor: ElectricCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ElectricCyan,
            DarkColor: new Color(10, 20, 42),
            HighlightColor: ArcWhite,
            AuraColor: DeepAzure,
            OutlineColor: new Color(6, 12, 24),
            WaveSpeed: 5.6f,
            BobAmplitude: 0.68f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 515f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Long-Range Electromagnetic Rail Thrusts (+25 Armor Pen)", ElectricCyan),
                TooltipEntry.Text("Fires extended plasma rail-wedges (~430–645px), charging the [c/40E8FF:Overdrive Capacitor] (+12%/hit).\nAt [c/F0FCFF:Overdrive (6s duration):] +20% attack speed and LMB rail-beams pierce [c/40E8FF:past the edge of the screen]!"),

                TooltipEntry.Ability("RMB (1s CD • 55 Mana) — Supersonic Rail-Lance Cursor Dash", ArcWhite),
                TooltipEntry.Text("Launches forward in an electromagnetic dash toward your cursor.\nAt [c/F0FCFF:Overdrive:] grants [c/40E8FF:contact damage immunity] and strikes for [c/F0FCFF:1000% LMB damage] (Crit + plasma detonations)."),

                TooltipEntry.Quote(
                    "«Two titanium rails, one capacitor at redline—and the horizon splits in half.»"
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
        Item.channel = false;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OverdriveRailLanceThrustHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<OverdriveRailLanceDashHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges))
                return false;

            // Проверяем наличие 55 маны для ПКМ-рывка!
            return player.CheckMana(RmbManaCost, pay: false);
        }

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
        var lp = player.GetModPlayer<OverdriveRailLancePlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (!player.CheckMana(RmbManaCost, pay: true))
                return false;

            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            player.manaRegenDelay = (int)player.maxRegenDelay;
            comboPlayer.ResetCombo();

            bool isOverdriveDash = lp.IsOverdriveActive;
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<OverdriveRailLanceDashHoldout>(),
                damage,
                knockback * 1.6f,
                player.whoAmI,
                ai0: Type,
                ai1: isOverdriveDash ? 1f : 0f
            );
            return false;
        }

        int duration = Math.Max(9, player.itemAnimationMax);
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
            ModContent.ProjectileType<OverdriveRailLanceThrustHoldout>(),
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
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.SoulofMight, 12)
            .AddIngredient(ItemID.Wire, 30);

        int calMat = MeleeCrossMod.CalamityItem("DubiousPlating", "MysteriousCircuitry");
        int thorMat = MeleeCrossMod.ThoriumItem("StrangePlating", "LifeAlloy");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.Cog, 20);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

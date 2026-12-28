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
/// Управляет шкалой заряда цилиндра Clockwork Pilebunker:
/// - Полный заряд (100%) набирается ровно за 10 ударов (+10% за удар);
/// - При достижении 100% включается Full Charge Overdrive:
///   * ЛКМ-луч удлиняется на +50% и оружие атакует на +25% быстрее, расходуя заряд (-10% за удар);
///   * ПКМ-полёт разгоняется ещё быстрее (быстро тратя заряд), а повторный ПКМ-выстрел выпускает
///     намного более мощный и длинный луч огня + усиленный взрыв!
/// </summary>
public sealed class ClockworkPilebunkerPlayer : ModPlayer
{
    public const int HitsForFullCharge = 10;
    public const int OverdriveLmbStrikes = 15;
    public const float OverdriveDrainPerLmb = 1f / OverdriveLmbStrikes; // Заряд тратится за 15 ударов!
    public const float ChargePerHit = 1f / HitsForFullCharge; // Ровно 10 ударов = 100%!
    public const int DecayDelayTicks = 270; // 4.5 сек без ударов -> постепенный сброс давления вне Overdrive

    public float Pressure01 { get; private set; }
    public bool IsFullChargeOverdrive { get; private set; }
    private int _decayDelay;

    public bool IsOverheated => IsFullChargeOverdrive || Pressure01 >= 0.70f;

    public void OnLmbHitBuildCharge()
    {
        if (IsFullChargeOverdrive)
            return;

        Pressure01 = Math.Clamp(Pressure01 + ChargePerHit, 0f, 1f);
        _decayDelay = DecayDelayTicks;

        if (Pressure01 >= 0.999f)
        {
            Pressure01 = 1f;
            IsFullChargeOverdrive = true;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = 0.45f, Volume = 0.85f }, Player.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.65f }, Player.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 18, 9f, 32f, new Color(255, 118, 24), new Color(255, 244, 206), 0.89f, 8, 16, 1.25f);
                ParticleSystem.SpawnBurst(EffectDrawing.PilebunkerGearSparkParticle, Player.MountedCenter, 12, 4f, 14f, 0.75f, 1.35f);
                if (Player.whoAmI == Main.myPlayer)
                    CombatText.NewText(Player.Hitbox, new Color(255, 224, 128), "MAX PRESSURE OVERDRIVE!", dramatic: true);
            }
        }
    }

    public bool ConsumeOverdriveCharge(float amount)
    {
        if (!IsFullChargeOverdrive)
            return false;

        Pressure01 = MathF.Max(0f, Pressure01 - amount);
        _decayDelay = DecayDelayTicks;
        if (Pressure01 <= 0.001f)
        {
            Pressure01 = 0f;
            IsFullChargeOverdrive = false;
        }
        return true;
    }

    public void BurnJetCharge(float amount)
    {
        if (Pressure01 <= 0f)
            return;

        Pressure01 = MathF.Max(0f, Pressure01 - amount);
        if (Pressure01 <= 0.001f)
        {
            Pressure01 = 0f;
            IsFullChargeOverdrive = false;
        }
    }

    public void DrainAllOverdrive()
    {
        Pressure01 = 0f;
        IsFullChargeOverdrive = false;
        _decayDelay = 0;
    }

    public override void PostUpdateEquips()
    {
        // При полном заряде (Overdrive) оружие атакует на 25% быстрее!
        if (IsFullChargeOverdrive && Player.HeldItem.type == ModContent.ItemType<ClockworkPilebunker>())
            Player.GetAttackSpeed(DamageClass.Melee) += 0.25f;
    }

    public override void PostUpdate()
    {
        if (!IsFullChargeOverdrive)
        {
            if (_decayDelay > 0)
                _decayDelay--;
            else if (Pressure01 > 0f)
                Pressure01 = MathF.Max(0f, Pressure01 - 0.0038f);
        }

        if (!Main.dedServ && IsOverheated && Player.active && !Player.dead
            && Player.HeldItem.type == ModContent.ItemType<ClockworkPilebunker>()
            && Main.GameUpdateCount % (IsFullChargeOverdrive ? 3 : 6) == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.PilebunkerEmberNeedleParticle : EffectDrawing.PilebunkerSteamOrbParticle,
                Player.MountedCenter + new Vector2(Player.direction * 14f, -4f) + Main.rand.NextVector2Circular(7f, 7f),
                new Vector2(Player.direction * Main.rand.NextFloat(1.5f, 4.5f), Main.rand.NextFloat(-3.6f, -1.2f)),
                scaleMult: IsFullChargeOverdrive ? 1.05f : 0.72f,
                lifetimeOverride: 15
            );
        }
    }

    public override void UpdateDead()
    {
        Pressure01 = 0f;
        IsFullChargeOverdrive = false;
        _decayDelay = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Полоска заряда Clockwork Pilebunker под локальным игроком (0..10 ударов -> OVERDRIVE).
/// </summary>
public sealed class ClockworkPilebunkerGaugeOverlay : ModSystem
{
    private static readonly Color BronzeDark = new(24, 16, 12);
    private static readonly Color SteamAmber = new(255, 164, 42);
    private static readonly Color FurnaceHot = new(255, 86, 22);
    private static readonly Color GaugeCore = new(255, 244, 206);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<ClockworkPilebunker>())
            return;

        var pp = p.GetModPlayer<ClockworkPilebunkerPlayer>();
        if (pp.Pressure01 <= 0.005f && !pp.IsFullChargeOverdrive)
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
            pp.Pressure01,
            widthPx: 64f,
            darkColor: BronzeDark,
            fillColor: pp.IsFullChargeOverdrive ? FurnaceHot : SteamAmber,
            coreColor: GaugeCore
        );

        if (pp.IsFullChargeOverdrive)
        {
            Vector2 labelPos = p.Bottom + new Vector2(0f, 30f) - Main.screenPosition;
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string txt = "OVERDRIVE";
            Vector2 orig = font.MeasureString(txt) * 0.5f;
            float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Color c = Color.Lerp(FurnaceHot, GaugeCore, pulse * 0.65f);
            sb.DrawString(font, txt, labelPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.70f, SpriteEffects.None, 0f);
            sb.DrawString(font, txt, labelPos, c, 0f, orig, 0.70f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Clockwork Pilebunker — финальное 5-е оружие Тира 4 (Early HM / Steampunk, DamageClass.Melee).
/// </summary>
public sealed class ClockworkPilebunker : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/ClockworkPilebunker/ClockworkPilebunker";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ClockworkPilebunker/ClockworkPilebunker_Glow";

    private static readonly Color SteamAmber = new(255, 158, 38);
    private static readonly Color FurnaceOrange = new(255, 92, 24);
    private static readonly Color BrassGold = new(255, 236, 178);

    protected override int SwingType => ModContent.ProjectileType<ClockworkPilebunkerThrustHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SteamAmber,
            SecondaryColor: FurnaceOrange,
            Intensity: 2.65f,
            Spread: 0.38f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.45f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.05f, 0.52f, 0.16f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 8, silver: 80),
        Damage = 96,
        Crit = 14,
        Knockback = 8.4f,
        UseTicks = 17,
        AutoReuse = true,

        Grip = new Vector2(72f, 183f),
        TipAngle = -0.7932f,
        Length = 249f,
        Scale = 0.44f,
        HitBox = 36f,

        BladeLight = new Vector3(1.05f, 0.52f, 0.16f),
        SheenColor = BrassGold,
        SwingSound = SoundID.Item14 with { Pitch = 0.45f, Volume = 0.55f },

        IdleStance = new(
            BladeAngle: 0.24f,
            HandOffset: new Vector2(2f, 4f),
            TwoHanded: false,
            BreathAmplitude: 0.02f,
            BreathSpeed: 2.2f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.35f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 5 * 60 + 30, // 5.5 сек КД после реактивного полёта и выстрела ПКМ
            UseCooldownTicks: 18,
            ReadyLabel: "Furnace Jet",
            ReadyColor: SteamAmber
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SteamAmber,
            DarkColor: new Color(28, 18, 12),
            HighlightColor: BrassGold,
            AuraColor: FurnaceOrange,
            OutlineColor: new Color(12, 8, 5),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.68f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 505f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Hydraulic Piston Strikes & 10-Hit Full Charge (+20 Armor Pen)", SteamAmber),
                TooltipEntry.Text("Drives pressurized fire-steam pikes forward (~278px), building [c/FFA42A:Full Charge in 10 hits].\nAt [c/FFECAA:Full Charge Overdrive (15 strikes):] [c/FFA42A:+25% damage], [c/FFECAA:+25% attack speed], and [c/FFA42A:+65% beam length]."),

                TooltipEntry.Ability("RMB (Hold -> Release • 5.5s CD) — Furnace Jet Flight & Release Blast", FurnaceOrange),
                TooltipEntry.Text("Hold RMB to blast roaring flame from the rear and fly toward your cursor (rapidly burning charge).\n[c/FFECAA:Release RMB] to unleash a [c/FFA42A:long fire beam & blast]—massively stronger and longer at Full Charge."),

                TooltipEntry.Quote(
                    "«Ten strikes to redline the boiler—then ride the exhaust straight through the furnace.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ClockworkPilebunkerThrustHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ClockworkPilebunkerJetHoldout>()] > 0)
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
        var pbPlayer = player.GetModPlayer<ClockworkPilebunkerPlayer>();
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
                ModContent.ProjectileType<ClockworkPilebunkerJetHoldout>(),
                damage,
                knockback * 1.6f,
                player.whoAmI,
                ai0: Type,
                ai1: pbPlayer.IsFullChargeOverdrive ? 1f : 0f
            );
            return false;
        }

        // В Full Charge Overdrive заряд тратится за 15 ударов (+25% урона, +25% скорости атаки, +65% длины луча)!
        bool empoweredLmb = pbPlayer.ConsumeOverdriveCharge(ClockworkPilebunkerPlayer.OverdriveDrainPerLmb);

        int duration = Math.Max(8, player.itemAnimationMax);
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
            ModContent.ProjectileType<ClockworkPilebunkerThrustHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step + (empoweredLmb ? 10 : 0), // +10 флаг = Full Charge Overdrive (+50% длины луча!)
            ai1: Type,
            ai2: duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.TitaniumBar, 12)
            .AddIngredient(ItemID.SoulofNight, 6)
            .AddIngredient(ItemID.SoulofLight, 6)
            .AddRecipeGroup(RecipeGroupID.IronBar, 14)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.AdamantiteBar, 12)
            .AddIngredient(ItemID.SoulofNight, 6)
            .AddIngredient(ItemID.SoulofLight, 6)
            .AddRecipeGroup(RecipeGroupID.IronBar, 14)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}

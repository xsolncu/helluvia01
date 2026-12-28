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
/// Управляет системами MonolithFistGauntlets:
/// 1) Гарантирует, что заряд ПКМ перезаряжается СТРОГО когда кастеты в руках игрока (заморозка при свапе);
/// 2) Накапливает до 10 стаков импульса с каждым попаданием (+10% дальности поражения и +3% шанса крита за стак:
///    до +100% дальности и +30% крита на 10 стаках!).
/// </summary>
public sealed class MonolithHeldChargeGuardPlayer : ModPlayer
{
    public const int MaxMomentumStacks = 10;
    public const float ReachBonusPerStack = 0.10f; // +10% дальности за стак (до +100% на 10 стаках!)
    public const int CritBonusPerStack = 3;        // +3% шанса крита за стак (до +30% на 10 стаках!)
    public const int StackDecayTicks = 8 * 60;     // 8 секунд без попаданий до сброса стаков

    private bool _hasSnapshot;
    private int _frozenCharges;
    private int _frozenRechargeTimer;
    private int _frozenCooldownTimer;

    public int MomentumStacks { get; private set; }
    private int _stackDecayTimer;

    public float ReachMultiplier => 1f + MomentumStacks * ReachBonusPerStack;
    public int BonusCritChance => MomentumStacks * CritBonusPerStack;
    public float StackRatio => Math.Clamp(MomentumStacks / (float)MaxMomentumStacks, 0f, 1f);

    public void RegisterPunchHit()
    {
        bool reachedMaxNow = MomentumStacks < MaxMomentumStacks && MomentumStacks + 1 == MaxMomentumStacks;
        if (MomentumStacks < MaxMomentumStacks)
            MomentumStacks++;
        _stackDecayTimer = StackDecayTicks;

        if (reachedMaxNow && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.42f, Volume = 0.78f }, Player.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 16, 9f, 30f, new Color(46, 206, 255), new Color(236, 253, 255), 0.89f, 7, 14, 1.18f);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(96, 234, 255), "MONOLITH ×10 MAX!", dramatic: true);
        }
    }

    public override void ModifyWeaponCrit(Item item, ref float crit)
    {
        if (MomentumStacks > 0 && item.type == ModContent.ItemType<MonolithFistGauntlets>())
            crit += BonusCritChance;
    }

    public override void PostUpdate()
    {
        if (_stackDecayTimer > 0)
        {
            _stackDecayTimer--;
            if (_stackDecayTimer == 0)
                MomentumStacks = 0;
        }

        int itemType = ModContent.ItemType<MonolithFistGauntlets>();
        if (ModContent.GetModItem(itemType) is not MonolithFistGauntlets modItem || modItem.Profile.Charges is not { } cfg)
            return;

        // Ищем экземпляр в руках или инвентаре (если игрок вообще держит/имеет кастеты)
        Item? targetItem = Player.HeldItem.type == itemType ? Player.HeldItem : null;
        bool isHeld = targetItem != null && !Player.dead;

        if (!isHeld)
        {
            for (int i = 0; i < Main.InventorySlotsTotal; i++)
            {
                if (Player.inventory[i].type == itemType)
                {
                    targetItem = Player.inventory[i];
                    break;
                }
            }
        }

        if (targetItem == null)
        {
            _hasSnapshot = false;
            return;
        }

        ChargePoolState state = Player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(targetItem, cfg);
        int max = Math.Max(1, cfg.MaxCharges);

        if (isHeld)
        {
            _hasSnapshot = true;
            _frozenCharges = state.Charges;
            // Держим сохранённый таймер не выше RechargeTicks - 2 при заморозке, чтобы при свапе он не тикнул в фоне
            _frozenRechargeTimer = state.Charges < max
                ? Math.Clamp(state.RechargeTimer, 0, Math.Max(0, cfg.RechargeTicks - 2))
                : 0;
            _frozenCooldownTimer = state.CooldownTimer;
        }
        else if (_hasSnapshot)
        {
            // Оружие не в руках -> замораживаем перезарядку (отменяем тик ResetEffects)
            state.Charges = Math.Min(state.Charges, _frozenCharges);
            if (state.Charges < max)
                state.RechargeTimer = _frozenRechargeTimer;
            state.CooldownTimer = Math.Max(state.CooldownTimer, _frozenCooldownTimer);
        }
    }

    public override void UpdateDead()
    {
        _hasSnapshot = false;
        MomentumStacks = 0;
        _stackDecayTimer = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Индикатор стаков импульса Monolith Fist Gauntlets (0..10: до +100% дальности и +30% крита) под локальным игроком.
/// </summary>
public sealed class MonolithGauntletHudOverlay : ModSystem
{
    private static readonly Color GraniteSlate = new(14, 22, 42);
    private static readonly Color ElectricCyan = new(46, 206, 255);
    private static readonly Color RuneBronze = new(232, 178, 92);
    private static readonly Color CoreWhite = new(236, 253, 255);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<MonolithFistGauntlets>())
            return;

        // Во время удержания ПКМ-полёта под игроком рисуется полоска заряда полёта — не перекрываем её
        if (p.ownedProjectileCounts[ModContent.ProjectileType<MonolithThrustFlightHoldout>()] > 0)
            return;

        var mp = p.GetModPlayer<MonolithHeldChargeGuardPlayer>();
        if (mp.MomentumStacks <= 0)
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

        bool atMax = mp.MomentumStacks >= MonolithHeldChargeGuardPlayer.MaxMomentumStacks;
        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, 18f), mp.StackRatio,
            widthPx: 72f, darkColor: GraniteSlate,
            fillColor: atMax ? CoreWhite : ElectricCyan,
            coreColor: CoreWhite
        );

        int reachPct = mp.MomentumStacks * 10;
        int critPct = mp.BonusCritChance;
        string label = $"MONOLITH ×{mp.MomentumStacks} (+{reachPct}% REACH • +{critPct}% CRIT)";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 txtPos = p.Bottom + new Vector2(0f, 32f) - Main.screenPosition;
        sb.DrawString(font, label, txtPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, orig, 0.62f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, txtPos, atMax ? RuneBronze : ElectricCyan, 0f, orig, 0.62f, SpriteEffects.None, 0f);

        sb.End();
    }
}

internal static class MonolithIdleHelper
{
    public static bool ShouldDrawIdleGauntlets(Player p)
    {
        if (!p.active || p.dead || p.invis)
            return false;

        if (p.HeldItem.type != ModContent.ItemType<MonolithFistGauntlets>())
            return false;

        if (p.ownedProjectileCounts[ModContent.ProjectileType<MonolithPunchHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<MonolithThrustFlightHoldout>()] > 0)
            return false;

        return true;
    }
}

public sealed class MonolithGauntletBackIdleLayer : PlayerDrawLayer
{
    private static readonly Color GraniteCyan = new(56, 214, 255);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Skin);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && MonolithIdleHelper.ShouldDrawIdleGauntlets(drawInfo.drawPlayer);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<MonolithFistGauntlets>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MonolithFistGauntlets.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.05f;
        const float scale = 0.15f; // -25% размера (0.20f -> 0.15f)
        const float tipAngle = -0.7622f;
        bool flip = p.direction < 0;
        Vector2 origin = new(94f, flip ? (tex.Height - 159f) : 159f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float angle = (p.direction > 0 ? 0.35f : MathHelper.Pi - 0.35f) + breath * p.direction;
        Vector2 pos = p.MountedCenter + new Vector2(p.direction * 8f, 2f) - Main.screenPosition;
        float rot = angle + (flip ? tipAngle : -tipAngle);

        var mp = p.GetModPlayer<MonolithHeldChargeGuardPlayer>();
        float glowBoost = 1.30f + mp.StackRatio * 0.65f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * 0.90f, rot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(GraniteCyan, glowBoost), rot, origin, scale, fx, 0));
    }
}

public sealed class MonolithGauntletFrontIdleLayer : PlayerDrawLayer
{
    private static readonly Color GraniteCyan = new(56, 214, 255);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && MonolithIdleHelper.ShouldDrawIdleGauntlets(drawInfo.drawPlayer);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<MonolithFistGauntlets>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MonolithFistGauntlets.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.05f;
        const float scale = 0.158f; // -25% размера (0.21f -> 0.158f)
        const float tipAngle = -0.7622f;
        bool flip = p.direction < 0;
        Vector2 origin = new(94f, flip ? (tex.Height - 159f) : 159f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float angle = (p.direction > 0 ? 0.65f : MathHelper.Pi - 0.65f) - breath * p.direction;
        Vector2 pos = p.MountedCenter + new Vector2(-p.direction * 4f, 6f) - Main.screenPosition;
        float rot = angle + (flip ? tipAngle : -tipAngle);

        var mp = p.GetModPlayer<MonolithHeldChargeGuardPlayer>();
        float glowBoost = 1.45f + mp.StackRatio * 0.75f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(GraniteCyan, glowBoost), rot, origin, scale, fx, 0));
    }
}

public sealed class MonolithFistGauntlets : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/MonolithFistGauntlets/MonolithFistGauntlets";
    public const string GlowAssetPath = "helluvia01/Content/Assets/MonolithFistGauntlets/MonolithFistGauntlets_Glow";

    private static readonly Color GraniteSlate = new(16, 24, 42);
    private static readonly Color ElectricCyan = new(46, 206, 255);
    private static readonly Color RuneBronze = new(232, 178, 92);
    private static readonly Color CoreWhite = new(232, 252, 255);

    protected override int SwingType => ModContent.ProjectileType<MonolithPunchHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricCyan,
            SecondaryColor: RuneBronze,
            Intensity: 3.15f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.65f,
            PulseSpeed: 7.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.24f, 0.84f, 1.18f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 80),
        Damage = 64,
        Crit = 12,
        Knockback = 7.4f,
        UseTicks = 14,
        AutoReuse = true,

        Grip = new Vector2(94f, 159f),
        TipAngle = -0.7622f,
        Length = 192f,
        Scale = 0.165f, // -25% размера спрайта (0.22f -> 0.165f)
        HitBox = 28f,

        BladeLight = new Vector3(0.24f, 0.84f, 1.18f),
        SheenColor = ElectricCyan,
        SwingSound = SoundID.Item71 with { Pitch = -0.22f, PitchVariance = 0.14f, Volume = 0.85f },

        IdleStance = null,
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 7 * 60, // Перезаряжается ТОЛЬКО пока кастеты в руках (MonolithHeldChargeGuardPlayer)!
            UseCooldownTicks: 20,
            ReadyLabel: "Monolith Overdrive",
            ReadyColor: ElectricCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ElectricCyan,
            DarkColor: new Color(14, 22, 42),
            HighlightColor: CoreWhite,
            AuraColor: RuneBronze,
            OutlineColor: new Color(8, 12, 24),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.72f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 515f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Escalating Granite Energy Punches (Up to 10 Stacks)", ElectricCyan),
                TooltipEntry.Text("Alternates heavy left and right gauntlet punches, blasting a pressurized volumetric\n[c/2ECEFF:granite energy blade] forward (~322px base). Each hit stacks up to [c/E8FCFF:10x] (8s):\n[c/2ECEFF:+10% attack reach] and [c/E8B25C:+3% critical chance] per stack (up to [c/E8FCFF:+100% reach & +30% crit])."),

                TooltipEntry.Ability("RMB (Hold -> Release • 7s CD While Held) — Monolith Jet & Release Blast", RuneBronze),
                TooltipEntry.Text("Hold [c/E8FCFF:RMB] to fly toward your cursor on a granite energy jet (up to [c/E8FCFF:2.15s]).\n[c/2ECEFF:Release RMB] at any moment to detonate a devastating forward blast (up to [c/2ECEFF:620% Crit]) and recoil safely back!"),

                TooltipEntry.Quote(
                    "«Every knuckle carries the weight of a falling obelisk—and the recoil to prove it.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<MonolithPunchHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<MonolithThrustFlightHoldout>()] > 0)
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
                ModContent.ProjectileType<MonolithThrustFlightHoldout>(),
                damage,
                knockback * 1.85f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(10, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 2,
            durationTicks: duration,
            comboWindowTicks: 34
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<MonolithPunchHoldout>(),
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
            .AddIngredient(ItemID.Granite, 40)
            .AddIngredient(ItemID.HellstoneBar, 10)
            .AddIngredient(ItemID.FallenStar, 8);

        int thorCore = MeleeCrossMod.ThoriumItem("GraniteEnergyCore", "UnstableCore");
        int calMat = MeleeCrossMod.CalamityItem("AerialiteBar", "SeaPrism");
        int crossMat = thorCore > 0 ? thorCore : calMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.Sapphire, 5);

        r.AddTile(TileID.Anvils).Register();
    }
}

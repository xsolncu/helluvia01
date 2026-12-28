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
/// Управляет парными позами обеих коротких катан (передняя рука + задняя рука в раздельных PlayerDrawLayer)
/// и защитой на ПКМ-рывках Thornbloom Katanas (неуязвимость к контакту + -45% урона от прожектайлов)!
/// </summary>
public sealed class ThornbloomKatanasPlayer : ModPlayer
{
    public const float DashProjectileReduction = 0.45f;

    private int _dashProtectionTicks;
    private int _activePoseTicks;
    private float _toxynCdrAccumulator;

    public Vector2 FrontWorld { get; private set; }
    public float FrontRot { get; private set; }
    public bool FrontFlip { get; private set; }
    public Vector2 BackWorld { get; private set; }
    public float BackRot { get; private set; }
    public bool BackFlip { get; private set; }
    public float ActiveScale { get; private set; } = 0.35f;
    public float ActiveGlow { get; private set; } = 1.75f;

    public bool HasActivePose => _activePoseTicks > 0;

    public void KeepDashProtection(int ticks = 4) => _dashProtectionTicks = Math.Max(_dashProtectionTicks, ticks);

    public void ReportDualPose(
        Vector2 frontHandWorld, float frontRot, bool frontFlip,
        Vector2 backHandWorld, float backRot, bool backFlip,
        float scale = 0.35f, float glow = 1.75f)
    {
        _activePoseTicks = 2;
        FrontWorld = frontHandWorld;
        FrontRot = frontRot;
        FrontFlip = frontFlip;
        BackWorld = backHandWorld;
        BackRot = backRot;
        BackFlip = backFlip;
        ActiveScale = scale;
        ActiveGlow = glow;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_dashProtectionTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_dashProtectionTicks <= 0)
            return;

        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing) && causing is Projectile hostileProj && hostileProj.hostile)
            modifiers.FinalDamage *= (1f - DashProjectileReduction);
    }

    public override void ResetEffects()
    {
        if (_dashProtectionTicks > 0) _dashProtectionTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<ThornbloomKatanas>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        bool inAttack = Player.ownedProjectileCounts[ModContent.ProjectileType<ThornbloomComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ThornbloomDashHoldout>()] > 0;

        // ПКМ КД тикает быстрее, чем больше активных стаков TOXYN на врагах!
        if (holding && ModContent.GetModItem(itemType) is ThornbloomKatanas tk && tk.Profile.Charges is { } cfg)
        {
            ChargePoolState state = Player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(Player.HeldItem, cfg);
            if (state.Charges < cfg.MaxCharges)
            {
                int totalToxynStacks = 0;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || n.friendly || n.life <= 0)
                        continue;
                    if (n.TryGetGlobalNPC(out ToxynGlobalNPC tox) && tox.Stacks > 0)
                        totalToxynStacks += tox.Stacks;
                }

                if (totalToxynStacks > 0)
                {
                    // Ровно +0.8% к скорости КД за 1 стак TOXYN (+0.008 тика/кадр за стак)!
                    _toxynCdrAccumulator += MathF.Min(6.0f, totalToxynStacks * 0.008f);
                    int bonusTicks = (int)_toxynCdrAccumulator;
                    if (bonusTicks > 0)
                    {
                        _toxynCdrAccumulator -= bonusTicks;
                        ReduceChargeCooldownOnHitLayer.AdvanceChargePool(Player, Player.HeldItem, cfg, bonusTicks);
                    }
                }
            }
            else
            {
                _toxynCdrAccumulator = 0f;
            }
        }

        if (holding && !inAttack)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.45f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.58f - breath) * Player.direction);

            if (!Main.dedServ && Main.GameUpdateCount % 9 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.ThornbloomPetalFlakeParticle : EffectDrawing.ThornbloomSporeOrbParticle,
                    Player.MountedCenter + Main.rand.NextVector2Circular(18f, 14f),
                    new Vector2(Main.rand.NextFloat(-1.0f, 1.0f), Main.rand.NextFloat(-2.2f, -0.4f)),
                    scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override void UpdateDead()
    {
        _dashProtectionTicks = 0;
        _activePoseTicks = 0;
        _toxynCdrAccumulator = 0f;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Задняя (левая) короткая катана Thornbloom — рисуется перед торсом (Plantera-розовое свечение)!
/// </summary>
public sealed class ThornbloomBackHandLayer : PlayerDrawLayer
{
    private static readonly Color PlanteraMagenta = new(255, 76, 178);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ThornbloomKatanas>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var tp = p.GetModPlayer<ThornbloomKatanasPlayer>();
        Texture2D tex = TextureAssets.Item[ModContent.ItemType<ThornbloomKatanas>()].Value;
        Texture2D glow = EffectDrawing.Texture(ThornbloomKatanas.GlowAssetPath).Value;

        if (tp.HasActivePose)
        {
            Vector2 origA = new(66f, tp.BackFlip ? (tex.Height - 192f) : 192f);
            SpriteEffects fxA = tp.BackFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = tp.BackWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, Color.White * 0.94f, tp.BackRot, origA, tp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(PlanteraMagenta, tp.ActiveGlow), tp.BackRot, origA, tp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
        bool flip = p.direction < 0;
        float backArmRot = (0.58f - breath) * p.direction;
        float backBladeAng = (p.direction > 0 ? MathHelper.Pi - 0.55f : 0.55f) - breath * p.direction;
        const float tipAng = -0.7689f;
        Vector2 orig = new(66f, flip ? (tex.Height - 192f) : 192f);
        float rot = backBladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * 0.92f, rot, orig, 0.34f, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(PlanteraMagenta, 1.50f), rot, orig, 0.34f, fx, 0));
    }
}

/// <summary>
/// Передняя (правая) короткая катана Thornbloom — рисуется строго ПЕРЕД ArmOverItem (ладонь всегда поверх рукояти)!
/// </summary>
public sealed class ThornbloomFrontHandLayer : PlayerDrawLayer
{
    private static readonly Color ToxicLime = new(136, 248, 52);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ThornbloomKatanas>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var tp = p.GetModPlayer<ThornbloomKatanasPlayer>();
        Texture2D tex = TextureAssets.Item[ModContent.ItemType<ThornbloomKatanas>()].Value;
        Texture2D glow = EffectDrawing.Texture(ThornbloomKatanas.GlowAssetPath).Value;

        if (tp.HasActivePose)
        {
            Vector2 origA = new(66f, tp.FrontFlip ? (tex.Height - 192f) : 192f);
            SpriteEffects fxA = tp.FrontFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = tp.FrontWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, Color.White, tp.FrontRot, origA, tp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(ToxicLime, tp.ActiveGlow), tp.FrontRot, origA, tp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.03f;
        bool flip = p.direction < 0;
        float frontArmRot = (-0.45f + breath) * p.direction;
        float frontBladeAng = (p.direction > 0 ? 0.58f : MathHelper.Pi - 0.58f) + breath * p.direction;
        const float tipAng = -0.7689f;
        Vector2 orig = new(66f, flip ? (tex.Height - 192f) : 192f);
        float rot = frontBladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, 0.34f, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(ToxicLime, 1.55f), rot, orig, 0.34f, fx, 0));
    }
}

/// <summary>
/// Thornbloom Katanas — Tier 5 #4 (Post-Plantera, DamageClass.Melee, TOXYN, короткие парные катаны).
/// </summary>
public sealed class ThornbloomKatanas : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/ThornbloomKatanas/ThornbloomKatanas";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ThornbloomKatanas/ThornbloomKatanas_Glow";

    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    protected override int SwingType => ModContent.ProjectileType<ThornbloomComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ToxicLime,
            SecondaryColor: PlanteraMagenta,
            Intensity: 2.75f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.45f,
            PulseSpeed: 6.8f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.55f, 1.05f, 0.45f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 14, silver: 20),
        Damage = 142,
        Crit = 18,
        Knockback = 4.6f,
        UseTicks = 13,
        AutoReuse = true,

        Grip = new Vector2(66f, 192f),
        TipAngle = -0.7689f,
        Length = 255f,
        Scale = 0.35f,
        HitBox = 28f,

        BladeLight = new Vector3(0.55f, 1.05f, 0.45f),
        SheenColor = PlanteraMagenta,
        SwingSound = SoundID.Item71 with { Pitch = 0.38f, PitchVariance = 0.15f, Volume = 0.80f },

        IdleStance = null, // Парные слои ThornbloomBackHandLayer + ThornbloomFrontHandLayer!

        Charges = new ItemChargesProfile(
            MaxCharges: 3,
            RechargeTicks: 12 * 60, // 3 заряда, обычный КД 12 сек
            UseCooldownTicks: 10,
            ReadyLabel: "Thornbloom Dance",
            ReadyColor: PlanteraMagenta
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ToxicLime,
            DarkColor: new Color(14, 26, 14),
            HighlightColor: PetalCore,
            AuraColor: PlanteraMagenta,
            OutlineColor: new Color(8, 16, 8),
            WaveSpeed: 5.8f,
            BobAmplitude: 0.72f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 510f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — 5-Step Dual Short-Katana Petal Flurry (Inflicts TOXYN)", ToxicLime),
                TooltipEntry.Text("Alternating lime & Plantera-magenta twin slashes -> dual X-cross -> 360° twin whirlwind -> finisher.\nFires razor [c/FF4CB2:petal-thorns] on every slash, rapidly stacking [c/88F834:TOXYN] and detonating bloom buds."),

                TooltipEntry.Ability("RMB (Hold -> Release • 3 Charges • 12s CD) — Ascent & Twin-Blade Parting Lunge", PlanteraMagenta),
                TooltipEntry.Text("Hold RMB to rocket upward to a high point over your cursor (or directly to it if above screen mid; [c/F6FFE0:no contact dmg]).\n[c/FF4CB2:Release RMB] for a rapid twin-blade parting lunge applying [c/88F834:20 TOXYN stacks]. CD ticks +0.8% faster per active TOXYN stack!"),

                TooltipEntry.Quote(
                    "«Two short blades—one cuts the vine, the other blooms the venom.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ThornbloomDashHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ThornbloomComboHoldout>()] > 0)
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

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();
            // Вычисляем целевую точку взлёта:
            // - Если курсор ВЫШЕ середины экрана -> летим напрямую к курсору;
            // - Иначе -> взлетаем на высокую точку ровно над позицией курсора (как на схеме)!
            Vector2 startPos = player.MountedCenter;
            Vector2 cursorWorld = Main.MouseWorld;
            bool cursorAboveMid = Main.MouseScreen.Y < Main.screenHeight * 0.5f;

            Vector2 ascendGoal;
            if (cursorAboveMid)
            {
                ascendGoal = cursorWorld;
            }
            else
            {
                float highY = MathF.Min(startPos.Y, cursorWorld.Y) - 245f;
                ascendGoal = new Vector2(cursorWorld.X, highY);
            }

            Vector2 delta = ascendGoal - startPos;
            const float maxAscendPx = 600f;
            if (delta.LengthSquared() > maxAscendPx * maxAscendPx)
                ascendGoal = startPos + Vector2.Normalize(delta) * maxAscendPx;

            Projectile.NewProjectile(
                source,
                startPos,
                aim,
                ModContent.ProjectileType<ThornbloomDashHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: Type,
                ai1: ascendGoal.X,
                ai2: ascendGoal.Y
            );
            return false;
        }

        int duration = Math.Max(8, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: duration,
            comboWindowTicks: 36
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ThornbloomComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: step >= 2 ? duration + 2 : duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.ChlorophyteBar, 14)
            .AddIngredient(ItemID.JungleSpores, 14)
            .AddIngredient(ItemID.Stinger, 10);

        int calMat = MeleeCrossMod.CalamityItem("LivingShard", "PerennialBar");
        int thorMat = MeleeCrossMod.ThoriumItem("Petal", "BioMatter");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.Vine, 4);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

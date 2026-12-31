#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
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
/// Управляет системами Post-Ravager оккультной косы Bloodstone Anathema:
/// - Стаки шанса крита (+25% за удар, держатся бессрочно до прока 4x Super Crit);
/// - Разделение ПКМ по 50% HP:
///   * HP > 50%: полноэкранный 360°-удар косой (КД 6с), усиливающий крит-урон следующего Супер-Крита на +10%/враг (+35%/босс, без дублей червей);
///   * HP <= 50%: 2-зарядный Кровавый Портал-Блинк (5с КД между блинками, 20с откат заряда, -2с с отката заряда за каждый Супер-Крит)!
/// </summary>
public sealed class BloodstoneAnathemaPlayer : ModPlayer
{
    public const int CritPercentPerStack = 25;
    public const int SuperCritRechargeReduceTicks = 2 * 60;
    public const int FullScreenReapCooldownTicks = 6 * 60; // Ровно 6 секунд КД для 360°-удара при HP > 50%!

    public int SuperCritStacks { get; private set; }
    public float NextSuperCritDamageBonus { get; private set; } // +0.10f за обычного врага, +0.35f за босса (держится до след. Супер-Крита!)
    public int FullScreenReapCooldown { get; private set; }

    private int _vortexFullImmuneTicks;
    private int _leapContactImmuneTicks;
    private int _suctionFadeTicks;
    public float VortexVisibilityAlpha { get; private set; } = 1f;

    // Живая поза косы для слоя Between(Torso, ArmOverItem)
    private int _activePoseTicks;
    public Vector2 ScytheHandWorld { get; private set; }
    public float ScytheRot { get; private set; }
    public bool ScytheFlip { get; private set; }
    public float ScytheScale { get; private set; } = 0.64f;
    public float ScytheGlow { get; private set; } = 1.95f;

    public float BonusCritPercent => SuperCritStacks * (float)CritPercentPerStack;
    public bool IsBlinkThresholdActive => Player.statLife <= Player.statLifeMax2 * 0.50f;
    public bool CanUseFullScreenReap => !IsBlinkThresholdActive && FullScreenReapCooldown <= 0;
    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsHiddenInVortex => VortexVisibilityAlpha < 0.20f;

    public void AddCritStack() => SuperCritStacks++;
    public void StartFullScreenReapCooldown() => FullScreenReapCooldown = FullScreenReapCooldownTicks;

    public void AddNextSuperCritDamageBonus(float addFraction)
    {
        if (addFraction > 0f)
            NextSuperCritDamageBonus += addFraction;
    }

    public float GetCurrentSuperCritExtraMultiplier() =>
        2.0f * (1f + NextSuperCritDamageBonus); // 2x (4x база) * (1 + бонус от 360° ПКМ)!

    public void SetVortexVisibility(float alpha01, int holdTicks = 3)
    {
        VortexVisibilityAlpha = Math.Clamp(alpha01, 0f, 1f);
        _suctionFadeTicks = Math.Max(_suctionFadeTicks, holdTicks);
    }

    public void GrantVortexImmunity(int ticks = 28)
    {
        _vortexFullImmuneTicks = Math.Max(_vortexFullImmuneTicks, ticks);
        _leapContactImmuneTicks = Math.Max(_leapContactImmuneTicks, ticks);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void KeepLeapContactImmune(int ticks = 6) =>
        _leapContactImmuneTicks = Math.Max(_leapContactImmuneTicks, ticks);

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.64f, float glow = 2.05f)
    {
        _activePoseTicks = 2;
        ScytheHandWorld = handWorld;
        ScytheRot = drawRot;
        ScytheFlip = flipVertically;
        ScytheScale = scale;
        ScytheGlow = glow;
    }

    /// <summary>
    /// При проке 4x Супер-Крита:
    /// 1) Сбрасывает накопленные стаки крита и потраченный бонус урона от 360°-удара;
    /// 2) Снимает ровно 2.0с ТОЛЬКО с 20с отката заряда ПКМ (5с КД между блинками не затрагивается!).
    /// </summary>
    public void OnSuperCritTriggered(NPC target)
    {
        int bonusPct = (int)MathF.Round(NextSuperCritDamageBonus * 100f);
        SuperCritStacks = 0;
        NextSuperCritDamageBonus = 0f;

        int itemType = ModContent.ItemType<BloodstoneAnathema>();
        if (ModContent.GetModItem(itemType) is BloodstoneAnathema weapon && weapon.Profile.Charges is { } charges)
        {
            Item? held = Player.HeldItem.type == itemType ? Player.HeldItem : null;
            if (held == null)
            {
                for (int i = 0; i < Main.InventorySlotsTotal; i++)
                {
                    if (Player.inventory[i].type == itemType)
                    {
                        held = Player.inventory[i];
                        break;
                    }
                }
            }

            if (held != null)
            {
                ChargePoolState state = Player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(held, charges);
                int savedBetweenBlinkCd = state.CooldownTimer;
                ReduceChargeCooldownOnHitLayer.AdvanceChargePool(Player, held, charges, SuperCritRechargeReduceTicks);
                state.CooldownTimer = Math.Max(state.CooldownTimer, savedBetweenBlinkCd);
            }
        }

        string label = bonusPct > 0
            ? $"✦ SUPER CRIT 4× (+{bonusPct}%!) ✦"
            : "✦ SUPER CRIT 4×! (-2s CHARGE) ✦";
        SuperCritSystem.SpawnSuperCritVfx(
            Player, target,
            primaryColor: new Color(214, 18, 30),
            coreColor: new Color(255, 206, 152),
            darkColor: new Color(10, 1, 4),
            label: label
        );
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_vortexFullImmuneTicks > 0 || _leapContactImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_vortexFullImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_vortexFullImmuneTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (_suctionFadeTicks > 0 && VortexVisibilityAlpha < 0.99f)
        {
            float vis = VortexVisibilityAlpha;
            r *= MathHelper.Lerp(0.85f, 1f, vis);
            g *= vis * 0.25f;
            b *= vis * 0.30f;
            a *= vis;
        }
    }

    public override void ResetEffects()
    {
        if (FullScreenReapCooldown > 0) FullScreenReapCooldown--;
        if (_vortexFullImmuneTicks > 0) _vortexFullImmuneTicks--;
        if (_leapContactImmuneTicks > 0) _leapContactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;

        if (_suctionFadeTicks > 0)
        {
            _suctionFadeTicks--;
            if (_suctionFadeTicks == 0)
                VortexVisibilityAlpha = 1f;
        }
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<BloodstoneAnathema>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
            return;

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneAnathemaSwingHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneVortexBlinkHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneFullScreenReapHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.78f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.58f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        SuperCritStacks = 0;
        NextSuperCritDamageBonus = 0f;
        FullScreenReapCooldown = 0;
        _vortexFullImmuneTicks = 0;
        _leapContactImmuneTicks = 0;
        _suctionFadeTicks = 0;
        VortexVisibilityAlpha = 1f;
        _activePoseTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует косу Bloodstone Anathema строго в слое Between(Torso, ArmOverItem)!
/// </summary>
public sealed class BloodstoneAnathemaDrawLayer : PlayerDrawLayer
{
    private static readonly Color ArterialRed = new(218, 22, 34);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<BloodstoneAnathema>())
            return false;

        return !p.GetModPlayer<BloodstoneAnathemaPlayer>().IsHiddenInVortex;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var bp = p.GetModPlayer<BloodstoneAnathemaPlayer>();
        int itemType = ModContent.ItemType<BloodstoneAnathema>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(BloodstoneAnathema.GlowAssetPath).Value;
        float vis = bp.VortexVisibilityAlpha;

        if (bp.HasActivePose)
        {
            Vector2 origA = new(66f, bp.ScytheFlip ? (tex.Height - 179f) : 179f);
            SpriteEffects fxA = bp.ScytheFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = bp.ScytheHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody * vis, bp.ScytheRot, origA, bp.ScytheScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(ArterialRed, bp.ScytheGlow * vis), bp.ScytheRot, origA, bp.ScytheScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.025f;
        bool flip = p.direction < 0;
        float armRot = (-0.78f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.24f : -0.90f) + breath * p.direction;
        const float tipAng = -0.8818f;
        Vector2 orig = new(66f, flip ? (tex.Height - 179f) : 179f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.62f;
        float glowBoost = (1.60f + Math.Min(5, bp.SuperCritStacks) * 0.24f) * vis;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * vis, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(ArterialRed, glowBoost), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// Индикатор под локальным игроком: стаки Super Crit (>100%), бонус урона следующего Super Crit от 360°-удара,
/// КД 360°-удара (>50% HP) и активация Кровавого Блинк-Портала (<=50% HP)!
/// </summary>
public sealed class BloodstoneAnathemaHudOverlay : ModSystem
{
    private static readonly Color VoidDark = new(14, 2, 5);
    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color SuperGold = new(255, 206, 148);
    private static readonly Color MutedScarlet = new(214, 138, 144);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<BloodstoneAnathema>())
            return;

        var bp = p.GetModPlayer<BloodstoneAnathemaPlayer>();
        bool showCrit = bp.SuperCritStacks > 0 || bp.NextSuperCritDamageBonus > 0f;
        bool showReapCd = !bp.IsBlinkThresholdActive && bp.FullScreenReapCooldown > 0;
        bool showBlinkReady = bp.IsBlinkThresholdActive;
        if (!showCrit && !showReapCd && !showBlinkReady)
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

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float nextY = 18f;

        if (showCrit)
        {
            float effCrit = SuperCritSystem.GetEffectiveUncappedCritChance(p, p.HeldItem, bp.BonusCritPercent);
            float superPct = SuperCritSystem.GetSuperCritChancePercent(effCrit);
            float fill = Math.Clamp(effCrit / 200f, 0f, 1f);

            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), fill,
                widthPx: 80f, darkColor: VoidDark,
                fillColor: superPct > 0f ? SuperGold : ArterialRed,
                coreColor: SuperGold
            );
            nextY += 14f;

            int bonusPct = (int)MathF.Round(bp.NextSuperCritDamageBonus * 100f);
            string bonusTag = bonusPct > 0 ? $" • +{bonusPct}% DMG" : "";
            string label = superPct > 0f
                ? $"CRIT {effCrit:0}% (✦ {superPct:0}% SUPER{bonusTag})"
                : $"ANATHEMA ×{bp.SuperCritStacks} ({effCrit:0}% CRIT{bonusTag})";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, orig, 0.60f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, superPct > 0f || bonusPct > 0 ? SuperGold : ArterialRed, 0f, orig, 0.60f, SpriteEffects.None, 0f);
            nextY += 14f;
        }

        if (showReapCd)
        {
            string cdTxt = $"REAP 360° CD {bp.FullScreenReapCooldown / 60f:0.0}s";
            Vector2 cOrig = font.MeasureString(cdTxt) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, cdTxt, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdTxt, cPos, MutedScarlet, 0f, cOrig, 0.56f, SpriteEffects.None, 0f);
        }
        else if (showBlinkReady)
        {
            string bTxt = "✦ BLOOD VORTEX BLINK UNLOCKED (<=50% HP) ✦";
            Vector2 bOrig = font.MeasureString(bTxt) * 0.5f;
            Vector2 bPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, bTxt, bPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, bOrig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, bTxt, bPos, ArterialRed, 0f, bOrig, 0.56f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Bloodstone Anathema — Тир 7 #3 (Post-Ravager, OccultDamageClass, Corrupt Lvl 4 Anathema).
/// </summary>
public sealed class BloodstoneAnathema : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/BloodstoneAnathema/BloodstoneAnathema";
    public const string GlowAssetPath = "helluvia01/Content/Assets/BloodstoneAnathema/BloodstoneAnathema_Glow";

    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color DeepBurgundy = new(96, 8, 18);
    private static readonly Color SuperGold = new(255, 206, 148);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<BloodstoneAnathemaSwingHoldout>();

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was swallowed whole by the blood pentagram of Bloodstone Anathema.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        BloodstonePentagramAfterglowSystem.ImprintPentagram(pos, 260f, 150);
        EffectDrawing.SpawnParallaxNeedleWave(pos, 34, 12f, 48f, ArterialRed, SuperGold, 0.89f, 10, 22, 1.55f);
        ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneMawShardParticle, pos, 22, 5f, 18f, 0.90f, 1.70f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.46f, 0.88f, 0.15f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ArterialRed,
            SecondaryColor: DeepBurgundy,
            Intensity: 2.85f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.45f,
            CoreOpacity: 1.50f,
            PulseSpeed: 5.4f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(1.12f, 0.14f, 0.20f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 28, silver: 50),
        Damage = 295,
        Crit = 22,
        Knockback = 8.8f,
        UseTicks = 28,
        AutoReuse = true,

        Grip = new Vector2(66f, 179f),
        TipAngle = -0.8818f,
        Length = 204f,
        Scale = 0.64f,
        HitBox = 44f,

        BladeLight = new Vector3(1.12f, 0.14f, 0.20f),
        SheenColor = ArterialRed,
        SwingSound = SoundID.Item71 with { Pitch = -0.34f, PitchVariance = 0.10f, Volume = 0.95f },

        IdleStance = null,

        Charges = new ItemChargesProfile(
            MaxCharges: 2,
            RechargeTicks: 20 * 60,   // 20с откат заряда (доступно при <=50% HP)
            UseCooldownTicks: 5 * 60, // 5с КД между блинками
            ReadyLabel: "Blood Vortex Blink (<=50% HP)",
            ReadyColor: ArterialRed
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ArterialRed,
            DarkColor: new Color(16, 2, 5),
            HighlightColor: SuperGold,
            AuraColor: DeepBurgundy,
            OutlineColor: new Color(8, 1, 3),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.68f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 575f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Ritual Bloodstone Greatscythe — Occult • Tier 4 Corruption (Anathema)", DeepBurgundy),

                TooltipEntry.Ability("LMB — 0.4s Charge -> Twin 40%-Screen Cleaves & 4× Super Crit", ArterialRed),
                TooltipEntry.Text("Charges [c/FFCE94:0.4s] once, then unleashes a [c/D6121E:rising leap cleave] (~40% screen) followed by a\n[c/D6121E:downward cleave] with controlled forward momentum. Each hit adds [c/FFCE94:+25% Crit Chance] until a [c/FFCE94:4× Super Crit] procs!\nCrit chance above [c/FFCE94:100%] rolls [c/FFCE94:4× Super Crit], cutting [c/D6121E:2s] off RMB Blink charge recharge."),

                TooltipEntry.Ability("RMB (>50% HP • 6s CD) — Full-Screen 360° Blood Harvest", SuperGold),
                TooltipEntry.Text("Sweeps the scythe [c/D6121E:360° across the entire screen]. Boosts your next [c/FFCE94:Super Crit damage] by\n[c/FFCE94:+10% per unique enemy] ([c/D6121E:+35% per boss]; worm segments are not counted multiple times)."),

                TooltipEntry.Ability("RMB (<=50% HP • 2 Charges • 5s Blink CD • 20s Recharge) — Blood Vortex Blink", ArterialRed),
                TooltipEntry.Text("Unlocked at [c/D6121E:<=50% HP]: a swirling blood vortex pulls you in (invulnerable) and spits you out at your cursor,\nimprinting a [c/D6121E:blood pentagram] behind you and launching [c/FFCE94:5 homing blood scythes]!"),

                TooltipEntry.Quote(
                    "«Feed the pentagram once, and the crimson maw will pull you past death itself.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneVortexBlinkHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneFullScreenReapHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            var bp = player.GetModPlayer<BloodstoneAnathemaPlayer>();
            if (!bp.IsBlinkThresholdActive)
                return bp.CanUseFullScreenReap;

            if (Profile.Charges is { } charges)
                return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);
            return false;
        }

        if (player.ownedProjectileCounts[ModContent.ProjectileType<BloodstoneAnathemaSwingHoldout>()] > 0)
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
            var bp = player.GetModPlayer<BloodstoneAnathemaPlayer>();
            int swingType = ModContent.ProjectileType<BloodstoneAnathemaSwingHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == swingType)
                    p.Kill();
            }

            // 1. HP > 50%: полноэкранный 360°-удар косой (КД 6с)!
            if (!bp.IsBlinkThresholdActive)
            {
                if (!bp.CanUseFullScreenReap)
                    return false;

                bp.StartFullScreenReapCooldown();
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<BloodstoneFullScreenReapHoldout>(),
                    damage,
                    knockback * 1.15f,
                    player.whoAmI,
                    ai0: Type
                );
                return false;
            }

            // 2. HP <= 50%: 2-зарядный Кровавый Портал-Блинк!
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<BloodstoneVortexBlinkHoldout>(),
                damage,
                knockback * 1.2f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<BloodstoneAnathemaSwingHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 14)
            .AddIngredient(ItemID.FragmentSolar, 6)
            .AddIngredient(ItemID.Ectoplasm, 16);

        int calMat = MeleeCrossMod.CalamityItem("BloodstoneCore", "Bloodstone");
        int thorMat = MeleeCrossMod.ThoriumItem("BloodCell", "DeathEssence");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.LifeFruit, 3);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

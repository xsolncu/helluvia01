#nullable enable
using System;
using System.Collections.Generic;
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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет боевой стойкой, +30 брони в руках, щитовым блоком ПКМ, выносливостью GuardStaminaPool
/// (заморозка вне рук + пауза 6..12с при свапе в бою) и 0.25с окном Контр-Атаки для Profaned Sanctum Aegis!
/// </summary>
public sealed class ProfanedSanctumAegisPlayer : ModPlayer
{
    public const int HeldDefenseBonus = 30;   // +30 к броне, пока артефакт в руках!
    public const int CounterWindowTicks = 15; // 0.25 сек окно Контр-Атаки после реального заблокированного удара!

    public readonly GuardStaminaPool Stamina = new();

    public bool IsActivelyBlocking { get; private set; }
    public int CounterWindowRemaining { get; private set; }
    public int LastBlockedRawDamage { get; private set; }
    public float BlockAimAngle { get; private set; }

    public int ShieldImpactTicks { get; private set; }
    public Vector2 ShieldImpactNormOffset { get; private set; }

    private int _blockAliveTicks;
    private int _contactImmuneTicks;
    private int _contactCounterCd;
    private int _recentCombatTicks;
    private bool _wasHoldingWeapon;

    // Живые позы меча и щита (аккуратный рыцарский масштаб на персонаже!)
    private int _swordPoseTicks;
    public Vector2 SwordHandWorld { get; private set; }
    public float SwordRot { get; private set; }
    public bool SwordFlip { get; private set; }
    public float SwordScale { get; private set; } = 0.36f;
    public float SwordGlow { get; private set; } = 1.95f;

    private int _shieldPoseTicks;
    public Vector2 ShieldWorld { get; private set; }
    public float ShieldRot { get; private set; }
    public float ShieldScale { get; private set; } = 0.17f;
    public float ShieldGlow { get; private set; } = 1.80f;

    public bool CanBlockNow => !Stamina.IsGuardBroken && Stamina.CurrentStamina > 1f;
    public bool CanCounterAttack => CounterWindowRemaining > 0;
    public bool HasActiveSwordPose => _swordPoseTicks > 0;
    public bool HasActiveShieldPose => _shieldPoseTicks > 0;

    public void NotifyCombatActivity() => _recentCombatTicks = 5 * 60;

    private bool IsPlayerInCombat()
    {
        if (_recentCombatTicks > 0)
            return true;

        const float aggroRangeSq = 1350f * 1350f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.life <= 0 || n.CountsAsACritter || n.type == NPCID.TargetDummy)
                continue;
            if (n.boss || (n.damage > 0 && Vector2.DistanceSquared(Player.MountedCenter, n.Center) <= aggroRangeSq))
                return true;
        }
        return false;
    }

    public void KeepBlocking(float aimAngle)
    {
        IsActivelyBlocking = true;
        BlockAimAngle = aimAngle;
        _blockAliveTicks = 3;
    }

    public void KeepContactImmune(int ticks = 8) =>
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, ticks);

    public void ReportSwordPose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.37f, float glow = 2.15f)
    {
        _swordPoseTicks = 2;
        SwordHandWorld = handWorld;
        SwordRot = drawRot;
        SwordFlip = flipVertically;
        SwordScale = scale;
        SwordGlow = glow;
    }

    public void ReportShieldPose(Vector2 shieldWorld, float rot, float scale = 0.21f, float glow = 2.05f)
    {
        _shieldPoseTicks = 2;
        ShieldWorld = shieldWorld;
        ShieldRot = rot;
        ShieldScale = scale;
        ShieldGlow = glow;
    }

    public int ConsumeCounterWindow()
    {
        int dmg = LastBlockedRawDamage;
        CounterWindowRemaining = 0;
        LastBlockedRawDamage = 0;
        return dmg;
    }

    private Vector2 ClampToShieldSurface(Vector2 sourceWorld)
    {
        Vector2 dir = (sourceWorld - Player.MountedCenter).SafeNormalize(BlockAimAngle.ToRotationVector2());
        return Player.MountedCenter + dir * 22f;
    }

    private void TriggerBlockVisualFeedback(Vector2 sourceWorld, bool guardBroken)
    {
        Vector2 impactOnShield = ClampToShieldSurface(sourceWorld);
        ShieldImpactTicks = 16;
        Vector2 rel = impactOnShield - Player.MountedCenter;
        ShieldImpactNormOffset = rel.LengthSquared() > 2f
            ? Vector2.Normalize(rel) * 0.55f
            : new Vector2(Player.direction * 0.45f, 0f);

        if (Main.dedServ)
            return;

        if (guardBroken)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.35f, Volume = 1.0f }, impactOnShield);
            SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.45f, Volume = 0.95f }, impactOnShield);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 22, 10f, 36f, new Color(255, 118, 28), new Color(255, 244, 200), 0.89f, 8, 16, 1.28f);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(255, 105, 62), "GUARD BROKEN!", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(Player.MountedCenter, -rel.SafeNormalize(Vector2.UnitX), 7.5f, 11f, 11, 1200f));
            }
        }
        else
        {
            SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = 0.28f, Volume = 0.92f }, impactOnShield);
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.22f, Volume = 0.78f }, impactOnShield);
            EffectDrawing.SpawnParallaxNeedleWave(impactOnShield, 14, 9f, 30f, new Color(255, 202, 64), new Color(255, 250, 220), 0.89f, 6, 13, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.ProfanedHolySparkParticle, impactOnShield, 8, 4.5f, 15f, 0.75f, 1.28f);
            if (Player.whoAmI == Main.myPlayer)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(impactOnShield, -rel.SafeNormalize(Vector2.UnitX), 3.8f, 10f, 7, 900f));
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        // Полный контакт-иммун остаётся только на время активных приёмов Shield Bash и Counter-Strike;
        // при блоке ПКМ контактный урон гасится до 80% с пониженным расходом стамины внутри ModifyHurt!
        if (_contactImmuneTicks > 0)
            return false;

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        NotifyCombatActivity();

        if (!IsActivelyBlocking || !CanBlockNow)
            return;

        Vector2 hitSourceWorld = Player.MountedCenter + BlockAimAngle.ToRotationVector2() * 24f;
        bool isProjectile = modifiers.DamageSource.SourceProjectileType > 0
            || (modifiers.DamageSource.SourceProjectileLocalIndex >= 0 && modifiers.DamageSource.SourceProjectileLocalIndex < Main.maxProjectiles);
        bool isContactNpc = !isProjectile
            && modifiers.DamageSource.SourceNPCIndex >= 0
            && modifiers.DamageSource.SourceNPCIndex < Main.maxNPCs;

        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing))
        {
            hitSourceWorld = causing.Center;
            if (causing is Projectile)
            {
                isProjectile = true;
                isContactNpc = false;
            }
            else if (causing is NPC cn)
            {
                if (ShadowStepPlayer.IsProjectileLikeNPC(cn))
                {
                    isProjectile = true;
                    isContactNpc = false;
                }
                else
                {
                    isContactNpc = true;
                }
            }
        }

        if (!isProjectile && !isContactNpc)
            return;

        bool treatAsProjectile = isProjectile;
        modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
        {
            int postDefDrDmg = info.Damage;
            float reduction = treatAsProjectile
                ? Stamina.ResolveProjectileBlock(Player, postDefDrDmg, out bool guardBroken, out _)
                : Stamina.ResolveContactBlock(Player, postDefDrDmg, out guardBroken, out _);

            if (reduction > 0.001f)
            {
                info.Damage = Math.Max(1, (int)MathF.Round(postDefDrDmg * (1f - reduction)));
                CounterWindowRemaining = CounterWindowTicks;
                LastBlockedRawDamage = Math.Max(LastBlockedRawDamage, postDefDrDmg);
                TriggerBlockVisualFeedback(hitSourceWorld, guardBroken);
            }
        };
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        NotifyCombatActivity();
        if (Player.HeldItem.type == ModContent.ItemType<ProfanedSanctumAegis>() && IsActivelyBlocking)
        {
            CounterWindowRemaining = CounterWindowTicks;
            LastBlockedRawDamage = Math.Max(LastBlockedRawDamage, info.Damage);
        }
    }

    public override void PostUpdateEquips()
    {
        // +30 к броне, пока артефакт Profaned Sanctum Aegis в руках (автоматически усиливает и выносливость блока!)
        if (Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<ProfanedSanctumAegis>())
            Player.statDefense += HeldDefenseBonus;
    }

    public override void ResetEffects()
    {
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_contactCounterCd > 0) _contactCounterCd--;
        if (_recentCombatTicks > 0) _recentCombatTicks--;
        if (_swordPoseTicks > 0) _swordPoseTicks--;
        if (_shieldPoseTicks > 0) _shieldPoseTicks--;
        if (CounterWindowRemaining > 0) CounterWindowRemaining--;
        if (ShieldImpactTicks > 0) ShieldImpactTicks--;

        if (_blockAliveTicks > 0)
        {
            _blockAliveTicks--;
            if (_blockAliveTicks == 0)
                IsActivelyBlocking = false;
        }
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<ProfanedSanctumAegis>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;

        // Отслеживаем свап оружия в бою -> пауза восстановления выносливости 6.0с..12.0с (чем меньше выносливости — тем дольше пауза)!
        if (holding != _wasHoldingWeapon)
        {
            if (IsPlayerInCombat())
                Stamina.ApplyCombatSwapPause();
            _wasHoldingWeapon = holding;
        }

        // Выносливость восстанавливается ТОЛЬКО пока артефакт в руках!
        Stamina.Update(Player, isHoldingWeapon: holding, isActivelyBlocking: holding && IsActivelyBlocking);

        if (!holding)
            return;

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedSwordComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedAegisBlockHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedCounterStrikeHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.022f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.38f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (-0.28f - breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        Stamina.Reset(Player);
        IsActivelyBlocking = false;
        CounterWindowRemaining = 0;
        LastBlockedRawDamage = 0;
        ShieldImpactTicks = 0;
        _blockAliveTicks = 0;
        _contactImmuneTicks = 0;
        _recentCombatTicks = 0;
        _wasHoldingWeapon = false;
        _swordPoseTicks = 0;
        _shieldPoseTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Меч Profaned Sanctum Aegis — аккуратный рыцарский масштаб (0.35f..0.41f) строго в слое Between(Torso, ArmOverItem)!
/// </summary>
public sealed class ProfanedAegisSwordDrawLayer : PlayerDrawLayer
{
    private static readonly Color SanctumGold = new(255, 198, 58);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ProfanedSanctumAegis>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<ProfanedSanctumAegisPlayer>();
        int itemType = ModContent.ItemType<ProfanedSanctumAegis>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(ProfanedSanctumAegis.GlowAssetPath).Value;

        if (pp.HasActiveSwordPose)
        {
            Vector2 origA = new(69f, pp.SwordFlip ? (tex.Height - 185f) : 185f);
            SpriteEffects fxA = pp.SwordFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = pp.SwordHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, pp.SwordRot, origA, pp.SwordScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(SanctumGold, pp.SwordGlow), pp.SwordRot, origA, pp.SwordScale, fxA, 0));
            return;
        }

        // Спокойная благородная стойка рыцаря: меч под углом вниз-назад в руке (не торчит гигантским шестом вверх!)
        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.020f;
        bool flip = p.direction < 0;
        float armRot = (0.38f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? MathHelper.Pi - 0.58f : 0.58f) + breath * p.direction;
        const float tipAng = -0.7888f;
        Vector2 orig = new(69f, flip ? (tex.Height - 185f) : 185f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot) - Main.screenPosition;
        const float scale = 0.35f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(SanctumGold, 1.45f), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// Крылатый щит Profaned Sanctum Aegis — компактный пропорциональный размер (0.17f в покое, 0.21f..0.24f в блоке и ударе)!
/// </summary>
public sealed class ProfanedAegisShieldDrawLayer : PlayerDrawLayer
{
    private static readonly Color SanctumGold = new(255, 198, 58);
    private static readonly Color HolyCore = new(255, 250, 220);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ProfanedSanctumAegis>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<ProfanedSanctumAegisPlayer>();
        Texture2D tex = EffectDrawing.Texture(ProfanedSanctumAegis.ShieldAssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(ProfanedSanctumAegis.ShieldGlowAssetPath).Value;
        Vector2 origin = tex.Size() * 0.5f;
        SpriteEffects fx = p.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        Vector2 posWorld;
        float rot;
        float scale;
        float glowBoost;

        if (pp.HasActiveShieldPose)
        {
            posWorld = pp.ShieldWorld;
            rot = pp.ShieldRot;
            scale = pp.ShieldScale;
            glowBoost = pp.ShieldGlow;
        }
        else
        {
            float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 1.4f;
            posWorld = p.MountedCenter + new Vector2(p.direction * 15f, 9f + bob);
            rot = p.direction * 0.05f;
            scale = 0.17f;
            glowBoost = pp.Stamina.IsGuardBroken ? 0.35f : 1.35f;
        }

        Color bodyTint = pp.Stamina.IsGuardBroken ? drawInfo.colorArmorBody * 0.60f : drawInfo.colorArmorBody;
        Vector2 scr = posWorld - Main.screenPosition;
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr, null, bodyTint, rot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, scr, null, EffectDrawing.Emission(SanctumGold, glowBoost), rot, origin, scale, fx, 0));

        if (pp.CanCounterAttack)
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, scr, null, EffectDrawing.Emission(HolyCore, 1.75f), rot, origin, scale * 1.06f, fx, 0));
    }
}

/// <summary>
/// Индикатор Выносливости Блокирования, порога блока (70%..40%), паузы после свапа в бою (6..12с) и 0.25с окна Контр-Атаки!
/// </summary>
public sealed class ProfanedAegisHudOverlay : ModSystem
{
    private static readonly Color BasaltDark = new(24, 12, 8);
    private static readonly Color SanctumGold = new(255, 198, 58);
    private static readonly Color HolyCore = new(255, 250, 218);
    private static readonly Color BreakOrange = new(255, 96, 52);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Profaned Aegis Guard HUD",
            delegate
            {
                DrawGuardHud(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawGuardHud(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<ProfanedSanctumAegis>())
            return;

        var pp = p.GetModPlayer<ProfanedSanctumAegisPlayer>();
        bool showBar = pp.IsActivelyBlocking || pp.Stamina.IsGuardBroken || pp.Stamina.StaminaFraction < 0.995f || pp.CanCounterAttack;
        if (!showBar)
            return;

        sb.End();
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
        float barFill = pp.Stamina.IsGuardBroken
            ? (1f - pp.Stamina.GuardBreakTicks / (float)GuardStaminaPool.GuardBreakLockoutTicks)
            : pp.Stamina.StaminaFraction;

        Color fillCol = pp.Stamina.IsGuardBroken
            ? BreakOrange
            : (pp.CanCounterAttack ? HolyCore : SanctumGold);

        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, 22f), barFill,
            widthPx: 88f, darkColor: BasaltDark, fillColor: fillCol, coreColor: HolyCore
        );

        string txt;
        Color txtCol;
        if (pp.CanCounterAttack)
        {
            txt = "✦ COUNTER READY! [PRESS LMB] ✦";
            txtCol = HolyCore;
        }
        else if (pp.Stamina.IsGuardBroken)
        {
            txt = $"GUARD BROKEN ({pp.Stamina.GuardBreakTicks / 60f:0.0}s)";
            txtCol = BreakOrange;
        }
        else
        {
            int projDrPct = (int)MathF.Round(GuardStaminaPool.GetCurrentBlockReduction(p) * 100f);
            int contDrPct = (int)MathF.Round(GuardStaminaPool.GetCurrentContactBlockReduction(p) * 100f);
            string delayTag = "";
            if (pp.Stamina.RegenDelayTimer > 0 && !pp.IsActivelyBlocking)
            {
                delayTag = pp.Stamina.IsCombatSwapPaused
                    ? $" • SWAP PAUSE {pp.Stamina.RegenDelayTimer / 60f:0.0}s"
                    : $" • WAIT {pp.Stamina.RegenDelayTimer / 60f:0.0}s";
            }
            txt = $"GUARD {pp.Stamina.CurrentStamina:0}/{pp.Stamina.MaxStamina:0} • {projDrPct}%/{contDrPct}% DR{delayTag}";
            txtCol = pp.Stamina.IsCombatSwapPaused && pp.Stamina.RegenDelayTimer > 0 ? BreakOrange : SanctumGold;
        }

        Vector2 orig = font.MeasureString(txt) * 0.5f;
        Vector2 pos = p.Bottom + new Vector2(0f, 36f) - Main.screenPosition;
        sb.DrawString(font, txt, pos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.60f, SpriteEffects.None, 0f);
        sb.DrawString(font, txt, pos, txtCol, 0f, orig, 0.60f, SpriteEffects.None, 0f);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }
}

/// <summary>
/// Profaned Sanctum Aegis — Тир 7 #4 (Post-Profaned Guardians, DamageClass.Melee, PrimordialFlame).
/// +30 Defense в руках, 6-шаговое комбо (на 4-м шаге направленный Shield Bash), умная выносливость блока
/// (только в руках + 6..12с пауза при свапе в бою) и 0.25с Контр-Атака!
/// </summary>
public sealed class ProfanedSanctumAegis : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/ProfanedSanctumAegis/ProfanedSanctumAegis";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ProfanedSanctumAegis/ProfanedSanctumAegis_Glow";
    public const string ShieldAssetPath = "helluvia01/Content/Assets/ProfanedSanctumAegis/ProfanedSanctumAegis_Shield";
    public const string ShieldGlowAssetPath = "helluvia01/Content/Assets/ProfanedSanctumAegis/ProfanedSanctumAegis_Shield_Glow";

    private static readonly Color AmberFlame = new(246, 134, 24);
    private static readonly Color SanctumGold = new(255, 202, 64);
    private static readonly Color HolyCore = new(255, 248, 214);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<ProfanedSwordComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SanctumGold,
            SecondaryColor: AmberFlame,
            Intensity: 2.65f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.45f,
            PulseSpeed: 5.8f,
            PulseAmplitude: 0.20f,
            WorldLight: new Vector3(1.10f, 0.72f, 0.20f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 29, silver: 50),
        Damage = 278,
        Crit = 16,
        Knockback = 8.4f,
        UseTicks = 17,
        AutoReuse = true,

        Grip = new Vector2(69f, 185f),
        TipAngle = -0.7888f,
        Length = 252f,
        Scale = 0.36f,
        HitBox = 40f,

        BladeLight = new Vector3(1.10f, 0.72f, 0.20f),
        SheenColor = SanctumGold,
        SwingSound = SoundID.Item71 with { Pitch = -0.14f, PitchVariance = 0.12f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SanctumGold,
            DarkColor: new Color(26, 12, 8),
            HighlightColor: HolyCore,
            AuraColor: AmberFlame,
            OutlineColor: new Color(12, 6, 4),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.66f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 580f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Profaned Paladin Sword & Bulwark — +30 Defense While Held • Primordial Flame", AmberFlame),

                TooltipEntry.Ability("LMB — 6-Step Sacred Sword Combo & 4th-Hit Wide Shield Bash", SanctumGold),
                TooltipEntry.Text("Cycles 6 holy-fire strikes (slashes, radiant thrust, [c/FFF8D6:4th-hit 485px directional Shield Bash], cross-cleave & 360° finale).\nInflicts [c/F68618:Primordial Flame] on every hit."),

                TooltipEntry.Ability("RMB (Hold) — Aegis Bulwark Guard & 0.25s Counter-Strike", HolyCore),
                TooltipEntry.Text("Projects a curved holy ward: reduces projectile damage by [c/FFCA40:70%->40%] and contact damage by [c/FFF8D6:80%->50%] (reduced stamina cost!).\nPress [c/FFF8D6:LMB within 0.25s] of blocking a hit to unleash a massive [c/FFCA40:680px Sanctum Counter-Strike] (Crit + 25% stamina refund)!"),

                TooltipEntry.Ability("SMART GUARD STAMINA (Scales with Defense, DR & Max HP • Held-Only Regen)", AmberFlame),
                TooltipEntry.Bullet("Blocking spends stamina equal to post-armor/DR [c/FFF8D6:% Max HP] (1.0×->1.75× projectiles; [c/FFCA40:0.55×] reduced rate on contact)."),
                TooltipEntry.Bullet("Regenerates ONLY while held after a [c/FFCA40:3.0s delay] (slower while moving); swapping in combat imposes a [c/FF6034:6s–12s pause] scaling with missing stamina!"),

                TooltipEntry.Quote(
                    "«Stand unmoved in the profaned fire, and the shield itself becomes a fortress.»"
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
        Item.DamageType = DamageClass.Melee;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedCounterStrikeHoldout>()] > 0)
            return false;

        var pp = player.GetModPlayer<ProfanedSanctumAegisPlayer>();
        if (player.altFunctionUse == 2)
        {
            if (player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedAegisBlockHoldout>()] > 0)
                return false;
            return pp.CanBlockNow;
        }

        if (pp.CanCounterAttack)
            return true;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedSwordComboHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ProfanedAegisBlockHoldout>()] > 0)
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
        var pp = player.GetModPlayer<ProfanedSanctumAegisPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (!pp.CanBlockNow)
                return false;

            int comboT = ModContent.ProjectileType<ProfanedSwordComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboT)
                    p.Kill();
            }

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<ProfanedAegisBlockHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        if (pp.CanCounterAttack)
        {
            int blockedDmg = pp.ConsumeCounterWindow();
            int blockT = ModContent.ProjectileType<ProfanedAegisBlockHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == blockT)
                    p.Kill();
            }
            comboPlayer.ResetCombo();

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<ProfanedCounterStrikeHoldout>(),
                damage,
                knockback * 1.8f,
                player.whoAmI,
                ai0: Type,
                ai1: blockedDmg
            );
            return false;
        }

        int baseDur = Math.Max(11, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: baseDur,
            comboWindowTicks: 58
        );

        float tempo = step switch
        {
            0 => 0.88f,
            1 => 0.90f,
            2 => 0.96f,
            3 => 1.24f,
            4 => 0.86f,
            _ => 1.32f
        };
        int dur = Math.Max(9, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ProfanedSwordComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: dur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 14)
            .AddIngredient(ItemID.FragmentSolar, 10)
            .AddIngredient(ItemID.PaladinsShield, 1);

        int calMat = MeleeCrossMod.CalamityItem("UnholyEssence", "DivineGeode");
        int thorMat = MeleeCrossMod.ThoriumItem("SolarPebble", "CelestialFragment");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 14, ItemID.HallowedBar, 16);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

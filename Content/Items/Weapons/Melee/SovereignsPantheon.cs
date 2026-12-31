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
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Дебафф раскола брони от Люминитового Молота (-20% DEF) и World-Breaker Quake (-25% DEF).
/// </summary>
public sealed class PantheonLuminiteSunderGlobalNPC : GlobalNPC
{
    private static readonly Color LuminiteMint = new(72, 250, 178);

    public override bool InstancePerEntity => true;

    public int SunderTicksLeft { get; private set; }
    public float SunderFraction { get; private set; }

    public void ApplySunder(float fraction, int durationTicks)
    {
        SunderFraction = MathF.Max(SunderFraction, Math.Clamp(fraction, 0.05f, 0.35f));
        SunderTicksLeft = Math.Max(SunderTicksLeft, durationTicks);
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (SunderTicksLeft > 0)
            modifiers.Defense *= (1f - SunderFraction);
    }

    public override void PostAI(NPC npc)
    {
        if (SunderTicksLeft <= 0)
        {
            SunderFraction = 0f;
            return;
        }
        SunderTicksLeft--;
        if (SunderTicksLeft == 0)
            SunderFraction = 0f;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || SunderTicksLeft <= 0)
            return;

        int pct = (int)MathF.Round(SunderFraction * 100f);
        string txt = $"-{pct}% DEF";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(txt) * 0.5f;
        Vector2 pos = npc.Top - screenPos + new Vector2(0f, -18f);
        spriteBatch.DrawString(font, txt, pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.58f, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, txt, pos, LuminiteMint, 0f, orig, 0.58f, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Управляет арсеналом Sovereign's Pantheon:
/// - 5 форм оружия + 4-квадрантное колесо (без центрального круга);
/// - 5-стаковые баффы мастерства каждого оружия (4.0с, обновляются на ударах/свапах);
/// - 5 сигнатурных 3-шаговых Комбо-Маршрутов (PantheonComboRouteCatalog):
///   * На Шаге 2 оружие получает уникальную комбо-анимацию и ускорение (напр. быстрый 360° горизонтальный Молот в Crushing Tempo!);
///   * На Шаге 3 запускается уникальный Финишер и продлевает 5/5 бафф финального оружия до ПОЛНЫХ 10 СЕКУНД!
/// </summary>
public sealed class SovereignsPantheonPlayer : ModPlayer
{
    public const int RequiredStrikesBeforeSwap = 2;
    public const int MaxSwapBuffStacks = 5;
    public const int SwapBuffWindowTicks = 3 * 60;

    public PantheonWeaponForm ActiveForm { get; private set; } = PantheonWeaponForm.SolarGreatsword;
    public PantheonWeaponForm? LockedPreviousForm { get; private set; }
    public readonly PantheonMasteryTracker Mastery = new();

    // 0 = Top, 1 = Right, 2 = Bottom, 3 = Left
    public readonly PantheonWeaponForm[] WheelSlots = new PantheonWeaponForm[]
    {
        PantheonWeaponForm.VortexSpear,      // Top
        PantheonWeaponForm.NebulaDualSwords, // Right
        PantheonWeaponForm.LuminiteHammer,   // Bottom
        PantheonWeaponForm.StardustScythe    // Left
    };

    private int _crescentSwingCd;
    private int _vortexBoltCd;
    private int _judgmentLeechCd;
    private int _judgmentLeechBuffTicks;

    public int StrikesWithCurrentForm { get; private set; }
    public int SwapBuffStacks { get; private set; }
    public int SwapBuffTicksLeft { get; private set; }

    public bool IsWheelOpen { get; private set; }
    public int HoveredQuadrant { get; private set; } = -1;
    public float WheelHighlightAlpha { get; private set; }
    private int _wheelOpenAliveTicks;

    private int _contactImmuneTicks;
    private int _fullImmuneTicks;
    private int _projDrTicks;
    private float _projDrRatio;

    private int _activePoseTicks;
    public Vector2 FrontHandWorld { get; private set; }
    public float FrontRot { get; private set; }
    public bool FrontFlip { get; private set; }
    public float ActiveScale { get; private set; } = 0.62f;
    public float ActiveGlow { get; private set; } = 1.95f;
    public bool HasDualBackPose { get; private set; }
    public Vector2 BackHandWorld { get; private set; }
    public float BackRot { get; private set; }
    public bool BackFlip { get; private set; }

    public bool CanSwapNow => StrikesWithCurrentForm >= RequiredStrikesBeforeSwap;
    public bool HasActivePose => _activePoseTicks > 0;
    public float SwapBuffTimerRatio => Math.Clamp(SwapBuffTicksLeft / (float)SwapBuffWindowTicks, 0f, 1f);
    public float ReachMultiplier => Mastery.HammerReachMultiplier;

    /// <summary>Если игрок сейчас на Шаге 2 одного из 5 Комбо-Маршрутов — возвращает этот маршрут (меняет ЛКМ-анимацию и подсвечивает Финишер!).</summary>
    public PantheonComboRoute PendingComboRoute =>
        PantheonComboRouteCatalog.ResolvePendingRoute(LockedPreviousForm, ActiveForm);

    public bool IsQuadrantLocked(int quadrant)
    {
        if (quadrant < 0 || quadrant >= 4)
            return true;
        return LockedPreviousForm.HasValue && WheelSlots[quadrant] == LockedPreviousForm.Value;
    }

    public PantheonComboRoute PreviewFinisherRouteForQuadrant(int quadrant)
    {
        if (quadrant < 0 || quadrant >= 4 || IsQuadrantLocked(quadrant))
            return PantheonComboRoute.None;
        return PantheonComboRouteCatalog.ResolveCompletedRoute(LockedPreviousForm, ActiveForm, WheelSlots[quadrant]);
    }

    public void RegisterComboStrike()
    {
        if (StrikesWithCurrentForm < RequiredStrikesBeforeSwap)
        {
            StrikesWithCurrentForm++;
            if (StrikesWithCurrentForm == RequiredStrikesBeforeSwap && !Main.dedServ && Player.whoAmI == Main.myPlayer)
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.68f, Volume = 0.55f }, Player.MountedCenter);
        }
    }

    public void GrantJudgmentLeechWindow(int ticks = 10 * 60) =>
        _judgmentLeechBuffTicks = Math.Max(_judgmentLeechBuffTicks, ticks);

    public void RegisterMasteryHit(PantheonWeaponForm form, NPC target, int weaponDamage)
    {
        if (Mastery.RegisterWeaponHit(form, out bool reachedMax) && reachedMax && !Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(form);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.72f }, Player.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 14, 9f, 30f, prof.BrightColor, prof.CoreColor, 0.89f, 6, 13, 1.15f);
            if (Player.whoAmI == Main.myPlayer)
            {
                string tag = form == PantheonWeaponForm.StardustScythe
                    ? "CRESCENT 5/5 (HOMING!)"
                    : $"{prof.ShortTag} 5/5 PRIMED!";
                CombatText.NewText(Player.Hitbox, prof.BrightColor, tag, dramatic: true);
            }
        }

        if (Mastery.SolarStacks >= 3)
        {
            int pfStacks = Mastery.IsExtended10s(PantheonWeaponForm.SolarGreatsword) ? 3 : (Mastery.SolarStacks >= 5 ? 2 : 1);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, Player, pfStacks, 4 * 60, 1.15f, DamageClass.Melee);
        }

        if (Mastery.VortexStacks >= 3 && _vortexBoltCd <= 0 && Player.whoAmI == Main.myPlayer)
        {
            bool extendedVortex = Mastery.IsExtended10s(PantheonWeaponForm.VortexSpear);
            _vortexBoltCd = extendedVortex ? 8 : 15;
            int maxJumps = extendedVortex ? 3 : (Mastery.VortexStacks >= 5 ? 2 : 1);
            int boltDmg = Math.Max(1, (int)MathF.Round(weaponDamage * 0.28f * PantheonArsenalCatalog.GlobalDamageBalanceScale));
            Vector2 fromPos = target.Center;
            int prevIdx = target.whoAmI;
            int jumps = 0;

            for (int i = 0; i < Main.maxNPCs && jumps < maxJumps; i++)
            {
                if (i == prevIdx) continue;
                NPC n = Main.npc[i];
                if (!n.active || !n.CanBeChasedBy() || Vector2.DistanceSquared(fromPos, n.Center) > 400f * 400f)
                    continue;
                n.SimpleStrikeNPC(boltDmg, Player.direction, crit: Main.rand.NextBool(4), knockBack: 1.2f, damageType: DamageClass.Melee);
                if (!Main.dedServ)
                    PantheonChainArcSystem.EmitArc(fromPos, n.Center, new Color(46, 232, 248), new Color(226, 254, 255), 10);
                fromPos = n.Center;
                prevIdx = i;
                jumps++;
            }
            if (jumps == 0 && !Main.dedServ)
                PantheonChainArcSystem.EmitArc(Player.MountedCenter, target.Center, new Color(46, 232, 248), new Color(226, 254, 255), 9);
        }

        if (_judgmentLeechBuffTicks > 0 && _judgmentLeechCd <= 0 && Player.statLife < Player.statLifeMax2)
        {
            _judgmentLeechCd = 14;
            Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + 3);
            Player.HealEffect(3, broadcast: true);
        }
    }

    public void ApplyMasteryHitModifiers(ref NPC.HitModifiers modifiers)
    {
        if (Mastery.VortexStacks > 0)
        {
            modifiers.Defense *= (1f - Mastery.SpearArmorIgnoreFraction);
            modifiers.CritDamage += Mastery.SpearCritDamageBonus;
        }
    }

    public void TriggerScytheCrescentsOnSwing(IEntitySource source, Vector2 aimDir, int weaponDamage, bool isScytheItself)
    {
        if (Player.whoAmI != Main.myPlayer || _crescentSwingCd > 0)
            return;

        int scyStacks = Mastery.StardustStacks;
        int effectiveLevel = isScytheItself ? Math.Max(1, scyStacks) : scyStacks;
        if (effectiveLevel <= 0)
            return;

        bool homing = Mastery.ScytheHomingUnlocked;
        bool extendedScythe = Mastery.IsExtended10s(PantheonWeaponForm.StardustScythe);
        int count = effectiveLevel >= 5
            ? (extendedScythe ? 3 : 2)
            : (effectiveLevel >= 3 ? 2 : 1);

        int shardType = ModContent.ProjectileType<PantheonElementalShard>();
        int projKind = homing ? PantheonElementalShard.KindHomingMoonCrescent : PantheonElementalShard.KindStraightMoonCrescent;
        float dmgScale = (homing ? 0.36f : 0.28f) * PantheonArsenalCatalog.GlobalDamageBalanceScale;
        int moonDmg = Math.Max(1, (int)MathF.Round(weaponDamage * dmgScale));
        float aimAng = aimDir.ToRotation();

        for (int i = 0; i < count; i++)
        {
            float spread = count == 1 ? 0f : MathHelper.Lerp(-0.28f, 0.28f, i / (float)(count - 1));
            Projectile.NewProjectile(
                source,
                Player.MountedCenter + aimDir * 24f,
                (aimAng + spread).ToRotationVector2() * (homing ? 18.5f : 21.5f),
                shardType,
                moonDmg,
                3.0f,
                Player.whoAmI,
                ai0: projKind,
                ai1: (int)PantheonWeaponForm.StardustScythe,
                ai2: i % 2 == 0 ? 1f : -1f
            );
        }

        _crescentSwingCd = 11;
    }

    public void UpdateWheelSelection(int hoveredQuadrant)
    {
        IsWheelOpen = true;
        HoveredQuadrant = hoveredQuadrant;
        _wheelOpenAliveTicks = 3;
    }

    public void KeepSwapProtection(int contactImmuneTicks, int projDrTicks = 0, float projDrRatio = 0.50f, int fullImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
        if (projDrTicks > 0)
        {
            _projDrTicks = Math.Max(_projDrTicks, projDrTicks);
            _projDrRatio = MathF.Max(_projDrRatio, projDrRatio);
        }
    }

    public void ReportSinglePose(Vector2 frontHandWorld, float frontRot, bool frontFlip, float scale, float glow = 2.05f)
    {
        _activePoseTicks = 2;
        FrontHandWorld = frontHandWorld;
        FrontRot = frontRot;
        FrontFlip = frontFlip;
        ActiveScale = scale;
        ActiveGlow = glow;
        HasDualBackPose = false;
    }

    public void ReportDualPose(
        Vector2 frontHandWorld, float frontRot, bool frontFlip,
        Vector2 backHandWorld, float backRot, bool backFlip,
        float scale, float glow = 2.15f)
    {
        _activePoseTicks = 2;
        FrontHandWorld = frontHandWorld;
        FrontRot = frontRot;
        FrontFlip = frontFlip;
        BackHandWorld = backHandWorld;
        BackRot = backRot;
        BackFlip = backFlip;
        ActiveScale = scale;
        ActiveGlow = glow;
        HasDualBackPose = true;
    }

    /// <summary>
    /// Выполняет свап в квадрант (0..3):
    /// - Если завершён один из 5 Комбо-Маршрутов -> продлевает 5/5 бафф финального оружия до 10.0 секунд и возвращает `completedRoute`!
    /// - Если переходим на Шаг 2 одного из 5 Комбо-Маршрутов -> подсвечивает вход в комбо!
    /// </summary>
    public bool TryExecuteSwapToQuadrant(
        int quadrant,
        out PantheonWeaponForm fromForm,
        out PantheonWeaponForm toForm,
        out PantheonSwapMove move,
        out PantheonComboRoute completedRoute,
        out int totalStacksSnapshot)
    {
        fromForm = ActiveForm;
        toForm = ActiveForm;
        move = default;
        completedRoute = PantheonComboRoute.None;
        totalStacksSnapshot = 0;

        if (!CanSwapNow || quadrant < 0 || quadrant >= 4 || IsQuadrantLocked(quadrant))
            return false;

        toForm = WheelSlots[quadrant];
        if (toForm == fromForm)
            return false;

        completedRoute = PantheonComboRouteCatalog.ResolveCompletedRoute(LockedPreviousForm, fromForm, toForm);
        totalStacksSnapshot = Mastery.TotalStacks;

        WheelSlots[quadrant] = fromForm;
        ActiveForm = toForm;
        LockedPreviousForm = fromForm;
        StrikesWithCurrentForm = 0;

        // Стаки и таймеры других оружий при свапе НЕ обновляются —
        // продление до 10 секунд даётся ТОЛЬКО финальному оружию при завершении 3-шагового Комбо-Финишера!
        if (completedRoute != PantheonComboRoute.None)
        {
            Mastery.ExtendFormMasteryTo10Seconds(toForm);
            if (completedRoute == PantheonComboRoute.CelestialJudgment)
                GrantJudgmentLeechWindow(10 * 60);
        }

        SwapBuffStacks = Math.Min(MaxSwapBuffStacks, SwapBuffStacks + 1);
        SwapBuffTicksLeft = SwapBuffWindowTicks;
        move = PantheonArsenalCatalog.ResolveSwapMove(fromForm, toForm);

        Player.GetModPlayer<MeleeComboPlayer>().ResetCombo();

        if (!Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(toForm);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = completedRoute != PantheonComboRoute.None ? 0.45f : (0.18f + SwapBuffStacks * 0.06f), Volume = 0.90f }, Player.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, completedRoute != PantheonComboRoute.None ? 32 : 16, 10f, 40f, prof.BrightColor, prof.CoreColor, 0.89f, 7, 16, 1.38f);

            if (Player.whoAmI == Main.myPlayer)
            {
                if (completedRoute != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(completedRoute, out var cSpec))
                {
                    CombatText.NewText(Player.Hitbox, cSpec.AccentColor, $"✦ {cSpec.Name}! (+10s {prof.ShortTag} 5/5) ✦", dramatic: true);
                }
                else
                {
                    PantheonComboRoute enteredStep2 = PendingComboRoute;
                    if (enteredStep2 != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(enteredStep2, out var sSpec))
                        CombatText.NewText(Player.Hitbox, sSpec.AccentColor, $"{sSpec.Name} [2/3] • {sSpec.Step2AnimName}!", dramatic: false);
                    else
                        CombatText.NewText(Player.Hitbox, prof.BrightColor, $"{PantheonArsenalCatalog.GetSwapMoveName(move)} (×{SwapBuffStacks})", dramatic: false);
                }
            }
        }

        return true;
    }

    public bool TryFindQuadrantForForm(PantheonWeaponForm targetForm, out int quadrant)
    {
        for (int q = 0; q < 4; q++)
        {
            if (WheelSlots[q] == targetForm)
            {
                quadrant = q;
                return true;
            }
        }
        quadrant = -1;
        return false;
    }

    /// <summary>
    /// Мгновенный свап по настраиваемому бинду напрямую в нужную форму оружия (по тем же правилам: 2+ ЛКМ и не прошлое оружие!).
    /// </summary>
    private bool TryTriggerDirectKeybindSwap(PantheonWeaponForm targetForm)
    {
        if (targetForm == ActiveForm || !TryFindQuadrantForForm(targetForm, out int q))
            return false;

        if (!CanSwapNow || IsQuadrantLocked(q))
        {
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.45f }, Player.MountedCenter);
            return false;
        }

        // Прерываем текущий ЛКМ-взмах или открытое колесо ради мгновенного свапа по бинду!
        int comboT = ModContent.ProjectileType<PantheonComboHoldout>();
        int wheelT = ModContent.ProjectileType<PantheonWheelSelectorHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == comboT || p.type == wheelT))
                p.Kill();
        }

        if (!TryExecuteSwapToQuadrant(q, out _, out PantheonWeaponForm toForm, out PantheonSwapMove move, out PantheonComboRoute completedRoute, out int totalStacks))
            return false;

        Item held = Player.HeldItem;
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);

        if (completedRoute != PantheonComboRoute.None)
        {
            Projectile.NewProjectile(
                src,
                Player.MountedCenter,
                aim,
                ModContent.ProjectileType<PantheonComboFinisherHoldout>(),
                dmg,
                kb * 1.65f,
                Player.whoAmI,
                ai0: (int)completedRoute,
                ai1: (int)toForm,
                ai2: totalStacks
            );
        }
        else
        {
            Projectile.NewProjectile(
                src,
                Player.MountedCenter,
                aim,
                ModContent.ProjectileType<PantheonSwapAttackHoldout>(),
                dmg,
                kb * 1.45f,
                Player.whoAmI,
                ai0: (int)move,
                ai1: (int)toForm,
                ai2: totalStacks
            );
        }

        return true;
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || !Player.active || Player.dead || Player.CCed || Main.mapFullscreen || Player.mouseInterface)
            return;

        if (Player.HeldItem.type != ModContent.ItemType<SovereignsPantheon>())
            return;

        if (Player.ownedProjectileCounts[ModContent.ProjectileType<PantheonSwapAttackHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PantheonComboFinisherHoldout>()] > 0)
            return;

        for (int i = 0; i < 5; i++)
        {
            PantheonWeaponForm wf = (PantheonWeaponForm)i;
            if (PantheonKeybindsSystem.GetKeybind(wf)?.JustPressed == true)
            {
                if (TryTriggerDirectKeybindSwap(wf))
                    return;
            }
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_projDrTicks <= 0 || _projDrRatio <= 0f)
            return;

        bool isProj = modifiers.DamageSource.SourceProjectileType > 0
            || (modifiers.DamageSource.SourceProjectileLocalIndex >= 0 && modifiers.DamageSource.SourceProjectileLocalIndex < Main.maxProjectiles)
            || (modifiers.DamageSource.TryGetCausingEntity(out Entity? c) && (c is Projectile || (c is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn))));

        if (isProj)
            modifiers.FinalDamage *= (1f - Math.Clamp(_projDrRatio, 0f, 0.75f));
    }

    public override void PostUpdateEquips()
    {
        if (Player.HeldItem.type != ModContent.ItemType<SovereignsPantheon>())
            return;

        if (Mastery.SolarStacks > 0)
            Player.GetDamage(DamageClass.Melee) += Mastery.SolarDamageBonus;
        if (Mastery.NebulaStacks > 0)
        {
            Player.GetCritChance(DamageClass.Melee) += Mastery.NebulaCritChanceBonus;
            Player.GetAttackSpeed(DamageClass.Melee) += Mastery.NebulaAttackSpeedBonus;
        }

        if (SwapBuffStacks > 0)
        {
            Player.GetDamage(DamageClass.Melee) += 0.08f * SwapBuffStacks;
            Player.GetAttackSpeed(DamageClass.Melee) += 0.05f * SwapBuffStacks;
            Player.moveSpeed += 0.07f * SwapBuffStacks;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.HeldItem.type != ModContent.ItemType<SovereignsPantheon>())
            return;

        float mult = 1f + 0.07f * SwapBuffStacks;
        if (mult > 1.001f)
        {
            Player.maxRunSpeed *= mult;
            Player.accRunSpeed *= mult;
        }
    }

    public override void ResetEffects()
    {
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_projDrTicks > 0)
        {
            _projDrTicks--;
            if (_projDrTicks == 0) _projDrRatio = 0f;
        }
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_crescentSwingCd > 0) _crescentSwingCd--;
        if (_vortexBoltCd > 0) _vortexBoltCd--;
        if (_judgmentLeechCd > 0) _judgmentLeechCd--;
        if (_judgmentLeechBuffTicks > 0) _judgmentLeechBuffTicks--;

        Mastery.Tick();

        if (_wheelOpenAliveTicks > 0)
        {
            _wheelOpenAliveTicks--;
            if (_wheelOpenAliveTicks == 0)
            {
                IsWheelOpen = false;
                HoveredQuadrant = -1;
            }
        }

        if (SwapBuffTicksLeft > 0)
        {
            SwapBuffTicksLeft--;
            if (SwapBuffTicksLeft == 0)
                SwapBuffStacks = 0;
        }
    }

    public override void PostUpdate()
    {
        WheelHighlightAlpha = MathHelper.Lerp(WheelHighlightAlpha, IsWheelOpen ? 1f : 0f, 0.28f);

        int itemType = ModContent.ItemType<SovereignsPantheon>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
            return;

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<PantheonComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PantheonSwapAttackHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PantheonComboFinisherHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.025f;
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(ActiveForm);
            if (prof.IsDualWield)
            {
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.42f + breath) * Player.direction);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.56f - breath) * Player.direction);
            }
            else if (ActiveForm == PantheonWeaponForm.VortexSpear)
            {
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.28f + breath) * Player.direction);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.12f + breath) * Player.direction);
            }
            else
            {
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.80f + breath) * Player.direction);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.60f + breath) * Player.direction);
            }
        }
    }

    public override void UpdateDead()
    {
        StrikesWithCurrentForm = 0;
        SwapBuffStacks = 0;
        SwapBuffTicksLeft = 0;
        LockedPreviousForm = null;
        Mastery.Reset();
        IsWheelOpen = false;
        HoveredQuadrant = -1;
        _wheelOpenAliveTicks = 0;
        _contactImmuneTicks = 0;
        _fullImmuneTicks = 0;
        _projDrTicks = 0;
        _projDrRatio = 0f;
        _activePoseTicks = 0;
        _judgmentLeechBuffTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

public sealed class PantheonBackHandDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<SovereignsPantheon>())
            return false;

        var pp = p.GetModPlayer<SovereignsPantheonPlayer>();
        return PantheonArsenalCatalog.Get(pp.ActiveForm).IsDualWield;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<SovereignsPantheonPlayer>();
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(pp.ActiveForm);
        Texture2D tex = EffectDrawing.Texture(prof.TexturePath).Value;
        Texture2D glow = EffectDrawing.Texture(prof.GlowPath).Value;

        if (pp.HasActivePose && pp.HasDualBackPose)
        {
            Vector2 origA = new(prof.Grip.X, pp.BackFlip ? (tex.Height - prof.Grip.Y) : prof.Grip.Y);
            SpriteEffects fxA = pp.BackFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = pp.BackHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody * 0.94f, pp.BackRot, origA, pp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(prof.BrightColor, pp.ActiveGlow), pp.BackRot, origA, pp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.025f;
        bool flip = p.direction < 0;
        float backArmRot = (0.56f - breath) * p.direction;
        float bladeAng = (p.direction > 0 ? MathHelper.Pi - 0.54f : 0.54f) - breath * p.direction;
        Vector2 orig = new(prof.Grip.X, flip ? (tex.Height - prof.Grip.Y) : prof.Grip.Y);
        float rot = bladeAng + (flip ? prof.TipAngle : -prof.TipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * 0.92f, rot, orig, prof.Scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(prof.BrightColor, 1.55f + pp.SwapBuffStacks * 0.16f), rot, orig, prof.Scale, fx, 0));
    }
}

public sealed class PantheonFrontHandDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<SovereignsPantheon>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<SovereignsPantheonPlayer>();
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(pp.ActiveForm);
        Texture2D tex = EffectDrawing.Texture(prof.TexturePath).Value;
        Texture2D glow = EffectDrawing.Texture(prof.GlowPath).Value;

        if (pp.HasActivePose)
        {
            Vector2 origA = new(prof.Grip.X, pp.FrontFlip ? (tex.Height - prof.Grip.Y) : prof.Grip.Y);
            SpriteEffects fxA = pp.FrontFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = pp.FrontHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, pp.FrontRot, origA, pp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(prof.BrightColor, pp.ActiveGlow), pp.FrontRot, origA, pp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.025f;
        bool flip = p.direction < 0;
        float armRot;
        float bladeAng;
        Player.CompositeArmStretchAmount stretch;

        if (prof.IsDualWield)
        {
            armRot = (-0.42f + breath) * p.direction;
            bladeAng = (p.direction > 0 ? 0.54f : MathHelper.Pi - 0.54f) + breath * p.direction;
            stretch = Player.CompositeArmStretchAmount.ThreeQuarters;
        }
        else if (pp.ActiveForm == PantheonWeaponForm.VortexSpear)
        {
            armRot = (-0.28f + breath) * p.direction;
            bladeAng = (p.direction > 0 ? -0.35f : MathHelper.Pi + 0.35f) + breath * p.direction;
            stretch = Player.CompositeArmStretchAmount.ThreeQuarters;
        }
        else
        {
            armRot = (-0.80f + breath) * p.direction;
            bladeAng = (p.direction > 0 ? -2.26f : -0.88f) + breath * p.direction;
            stretch = Player.CompositeArmStretchAmount.Full;
        }

        Vector2 orig = new(prof.Grip.X, flip ? (tex.Height - prof.Grip.Y) : prof.Grip.Y);
        float rot = bladeAng + (flip ? prof.TipAngle : -prof.TipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(stretch, armRot) - Main.screenPosition;
        float glowBoost = 1.55f + pp.SwapBuffStacks * 0.18f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, prof.Scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(prof.BrightColor, glowBoost), rot, orig, prof.Scale, fx, 0));
    }
}

/// <summary>
/// Чистый радиальный X-индикатор (БЕЗ зелёного круга в центре!):
/// - Подсвечивает иконку Финишера, если игрок находится на Шаге 2 одного из 5 Комбо-Маршрутов;
/// - Показывает внизу 5-стаковые баффы (с таймером для 10с продлённых баффов!) и подсказку маршрута [2/3 -> SWAP TO X]!
/// </summary>
public sealed class PantheonRadialWheelOverlay : ModSystem
{
    private static readonly Rectangle PixelRect = new(0, 0, 1, 1);

    private static readonly Vector2[] QuadDirs = new Vector2[]
    {
        new(0f, -1f), // 0: Top
        new(1f, 0f),  // 1: Right
        new(0f, 1f),  // 2: Bottom
        new(-1f, 0f)  // 3: Left
    };

    private static readonly float[] QuadCenterAngles = new float[]
    {
        -MathHelper.PiOver2,
        0f,
        MathHelper.PiOver2,
        MathHelper.Pi
    };

    private static void DrawThinLine(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f)
            return;
        sb.Draw(pixel, a, PixelRect, color, d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
    }

    private static void DrawArcStroke(SpriteBatch sb, Texture2D pixel, Vector2 center, float radius, float startAng, float endAng, int segs, float thickness, Color color)
    {
        for (int i = 0; i < segs; i++)
        {
            float a0 = MathHelper.Lerp(startAng, endAng, i / (float)segs);
            float a1 = MathHelper.Lerp(startAng, endAng, (i + 1) / (float)segs);
            DrawThinLine(sb, pixel, center + a0.ToRotationVector2() * radius, center + a1.ToRotationVector2() * radius, thickness, color);
        }
    }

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
            "helluvia01: Pantheon Radial Swap Wheel",
            delegate
            {
                DrawWheel(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawWheel(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<SovereignsPantheon>())
            return;

        var pp = p.GetModPlayer<SovereignsPantheonPlayer>();
        float active01 = pp.WheelHighlightAlpha;
        float masterAlpha = MathHelper.Lerp(0.36f, 0.96f, active01);
        float iconRadius = MathHelper.Lerp(54f, 78f, active01);
        float lineInner = MathHelper.Lerp(30f, 34f, active01);
        float lineOuter = MathHelper.Lerp(72f, 112f, active01);

        Vector2 centerScreen = p.MountedCenter - Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D disc = EffectDrawing.SoftBloomCircle;
        ref readonly PantheonFormProfile activeProf = ref PantheonArsenalCatalog.Get(pp.ActiveForm);
        PantheonComboRoute pendingRoute = pp.PendingComboRoute;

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

        // 1. Тонкие X-разделители 4 секторов (БЕЗ зелёного круга в центре!)
        Color lineCol = (pp.CanSwapNow ? Color.Lerp(new Color(215, 228, 248), activeProf.BrightColor, 0.35f) : new Color(180, 192, 212))
            * MathHelper.Lerp(0.20f, 0.58f, active01);
        float lineThick = MathHelper.Lerp(1.1f, 1.9f, active01);
        for (int d = 0; d < 4; d++)
        {
            float diagAng = MathHelper.PiOver4 + d * MathHelper.PiOver2;
            Vector2 dir = diagAng.ToRotationVector2();
            DrawThinLine(sb, pixel, centerScreen + dir * lineInner, centerScreen + dir * lineOuter, lineThick, lineCol);
        }

        // 2. Подсветка выбранного сектора при удержании ПКМ
        if (active01 > 0.05f && pp.HoveredQuadrant >= 0 && pp.HoveredQuadrant < 4)
        {
            int hq = pp.HoveredQuadrant;
            bool locked = pp.IsQuadrantLocked(hq);
            ref readonly PantheonFormProfile hovProf = ref PantheonArsenalCatalog.Get(pp.WheelSlots[hq]);
            PantheonComboRoute finRoute = pp.CanSwapNow ? pp.PreviewFinisherRouteForQuadrant(hq) : PantheonComboRoute.None;

            Color arcCol = (locked || !pp.CanSwapNow)
                ? new Color(175, 72, 76) * (0.86f * active01)
                : (finRoute != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(finRoute, out var fSpec) ? fSpec.AccentColor : hovProf.BrightColor) * (0.98f * active01);

            float midA = QuadCenterAngles[hq];
            float a0 = midA - MathHelper.PiOver4 + 0.06f;
            float a1 = midA + MathHelper.PiOver4 - 0.06f;
            DrawArcStroke(sb, pixel, centerScreen, lineInner + 4f, a0, a1, 14, 3.0f, arcCol);
            DrawArcStroke(sb, pixel, centerScreen, lineInner + 12f, a0, a1, 14, 2.0f, Color.Lerp(arcCol, Color.White, 0.45f) * active01);
        }

        // 3. Четыре мини-иконки неактивных оружий в квадрантах
        for (int q = 0; q < 4; q++)
        {
            PantheonWeaponForm slotForm = pp.WheelSlots[q];
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(slotForm);
            bool hovered = pp.IsWheelOpen && pp.HoveredQuadrant == q;
            bool locked = pp.IsQuadrantLocked(q);
            PantheonComboRoute finRoute = !locked ? pp.PreviewFinisherRouteForQuadrant(q) : PantheonComboRoute.None;
            bool isFinisherSlot = finRoute != PantheonComboRoute.None;

            Vector2 slotPos = centerScreen + QuadDirs[q] * (hovered ? iconRadius + 8f : iconRadius);
            Texture2D tex = EffectDrawing.Texture(prof.TexturePath).Value;
            Texture2D glow = EffectDrawing.Texture(prof.GlowPath).Value;

            float pulse = isFinisherSlot ? (0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f)) : 0f;
            float iconScale = MathHelper.Lerp(0.130f, 0.185f, active01) * (hovered ? 1.24f : (isFinisherSlot && pp.CanSwapNow ? 1.12f : 1.0f));
            float iconAlpha = locked
                ? masterAlpha * 0.34f
                : (hovered ? 1.0f : (isFinisherSlot && pp.CanSwapNow ? MathF.Max(masterAlpha, 0.72f + 0.20f * pulse) : masterAlpha * (pp.CanSwapNow ? 0.96f : 0.68f)));

            // Ненавязчивое мягкое сияние на слоте-Финишере, когда 2/3 комбо собрано!
            if (isFinisherSlot && pp.CanSwapNow && PantheonComboRouteCatalog.TryGetSpec(finRoute, out var fs))
            {
                float haloSz = hovered ? 64f : 42f;
                sb.Draw(disc, slotPos, null, EffectDrawing.Emission(fs.AccentColor, (hovered ? 0.72f : (0.34f + 0.22f * pulse))),
                    0f, disc.Size() * 0.5f, haloSz / disc.Width, SpriteEffects.None, 0f);
            }
            else if (active01 > 0.12f)
            {
                float backSize = hovered ? 58f : 44f;
                sb.Draw(disc, slotPos, null, EffectDrawing.Surface(new Color(8, 8, 16), (hovered ? 0.60f : 0.36f) * active01),
                    0f, disc.Size() * 0.5f, backSize / disc.Width, SpriteEffects.None, 0f);
            }

            Color tint = locked ? new Color(96, 98, 112) * iconAlpha : Color.White * iconAlpha;
            sb.Draw(tex, slotPos, null, tint, 0f, tex.Size() * 0.5f, iconScale, SpriteEffects.None, 0f);
            if (!locked)
                sb.Draw(glow, slotPos, null, EffectDrawing.Emission(prof.BrightColor, (hovered ? 1.95f : (isFinisherSlot ? 1.50f : 0.90f)) * iconAlpha), 0f, glow.Size() * 0.5f, iconScale, SpriteEffects.None, 0f);

            if (locked && active01 > 0.15f)
            {
                Color lockRed = new Color(225, 68, 72) * (0.85f * active01);
                DrawThinLine(sb, pixel, slotPos + new Vector2(-12f, -12f), slotPos + new Vector2(12f, 12f), 2.2f, lockRed);
                DrawThinLine(sb, pixel, slotPos + new Vector2(12f, -12f), slotPos + new Vector2(-12f, 12f), 2.2f, lockRed);
            }

            // Показываем настроенный бинд прямо под иконкой оружия, если игрок назначил клавишу!
            string bindKey = PantheonKeybindsSystem.GetShortKeyLabel(slotForm);
            if (!string.IsNullOrEmpty(bindKey))
            {
                DynamicSpriteFont keyFont = FontAssets.MouseText.Value;
                string kbTxt = $"[{bindKey}]";
                Vector2 kOrig = keyFont.MeasureString(kbTxt) * 0.5f;
                Vector2 kPos = slotPos + new Vector2(0f, hovered ? 26f : 21f);
                float kAlpha = MathHelper.Lerp(0.42f, 0.96f, active01) * (locked ? 0.45f : 1f);
                sb.DrawString(keyFont, kbTxt, kPos + new Vector2(1.1f, 1.1f), Color.Black * kAlpha, 0f, kOrig, 0.54f, SpriteEffects.None, 0f);
                sb.DrawString(keyFont, kbTxt, kPos, (hovered ? prof.CoreColor : prof.BrightColor) * kAlpha, 0f, kOrig, 0.54f, SpriteEffects.None, 0f);
            }
        }

        // 4. Подпись выбранного Финишера / свапа при удержании ПКМ
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (active01 > 0.20f && pp.HoveredQuadrant >= 0 && pp.HoveredQuadrant < 4)
        {
            int hq = pp.HoveredQuadrant;
            string caption;
            Color capCol;
            if (!pp.CanSwapNow)
            {
                caption = $"LAND {SovereignsPantheonPlayer.RequiredStrikesBeforeSwap - pp.StrikesWithCurrentForm} MORE LMB";
                capCol = new Color(218, 188, 146);
            }
            else if (pp.IsQuadrantLocked(hq))
            {
                caption = "LOCKED (PREVIOUS WEAPON)";
                capCol = new Color(235, 92, 92);
            }
            else
            {
                PantheonWeaponForm targetForm = pp.WheelSlots[hq];
                PantheonComboRoute finRoute = pp.PreviewFinisherRouteForQuadrant(hq);
                if (finRoute != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(finRoute, out var fSpec))
                {
                    caption = $"✦ FINISHER: {fSpec.Name} (+10s {PantheonArsenalCatalog.Get(targetForm).ShortTag}) ✦";
                    capCol = fSpec.AccentColor;
                }
                else
                {
                    PantheonSwapMove move = PantheonArsenalCatalog.ResolveSwapMove(pp.ActiveForm, targetForm);
                    caption = PantheonArsenalCatalog.GetSwapMoveName(move);
                    capCol = PantheonArsenalCatalog.Get(targetForm).BrightColor;
                }
            }

            Vector2 orig = font.MeasureString(caption) * 0.5f;
            Vector2 capPos = centerScreen + new Vector2(0f, -(lineOuter + 14f));
            sb.DrawString(font, caption, capPos + new Vector2(1.4f, 1.4f), Color.Black * active01, 0f, orig, 0.74f, SpriteEffects.None, 0f);
            sb.DrawString(font, caption, capPos, capCol * active01, 0f, orig, 0.74f, SpriteEffects.None, 0f);
        }

        // 5. Компактная панель под игроком: 3с Flow + 5-стаковые баффы (с 10с таймером!) + подсказка активного маршрута [2/3]!
        float nextY = 18f;
        if (pp.SwapBuffStacks > 0)
        {
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), pp.SwapBuffTimerRatio,
                widthPx: 76f, darkColor: activeProf.DarkColor, fillColor: activeProf.BrightColor, coreColor: activeProf.CoreColor
            );
            nextY += 14f;

            string buffTxt = $"PANTHEON ×{pp.SwapBuffStacks}/5 • {pp.SwapBuffTicksLeft / 60f:0.0}s";
            Vector2 bOrig = font.MeasureString(buffTxt) * 0.5f;
            Vector2 bPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, buffTxt, bPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, bOrig, 0.60f, SpriteEffects.None, 0f);
            sb.DrawString(font, buffTxt, bPos, pp.SwapBuffStacks >= 5 ? activeProf.CoreColor : activeProf.BrightColor, 0f, bOrig, 0.60f, SpriteEffects.None, 0f);
            nextY += 14f;
        }

        if (pp.Mastery.ActiveWeaponBuffCount > 0)
        {
            const float gap = 8f;
            const float sc = 0.56f;
            float totalW = 0f;
            for (int i = 0; i < 5; i++)
            {
                PantheonWeaponForm wf = (PantheonWeaponForm)i;
                int st = pp.Mastery.GetStacks(wf);
                int tk = pp.Mastery.GetTicksLeft(wf);
                if (st <= 0 || tk <= 0) continue;
                ref readonly PantheonFormProfile fp = ref PantheonArsenalCatalog.Get(wf);
                string lbl = pp.Mastery.IsExtended10s(wf)
                    ? $"{fp.StackLabel}★ {tk / 60f:0.0}s"
                    : (wf == PantheonWeaponForm.StardustScythe && st >= 5 ? $"{fp.StackLabel} 5★" : $"{fp.StackLabel} {st}");
                totalW += font.MeasureString(lbl).X * sc + gap;
            }

            float curX = (p.Bottom.X - Main.screenPosition.X) - (totalW - gap) * 0.5f;
            float ey = p.Bottom.Y + nextY - Main.screenPosition.Y;

            for (int i = 0; i < 5; i++)
            {
                PantheonWeaponForm wf = (PantheonWeaponForm)i;
                int st = pp.Mastery.GetStacks(wf);
                int tk = pp.Mastery.GetTicksLeft(wf);
                if (st <= 0 || tk <= 0) continue;

                ref readonly PantheonFormProfile fp = ref PantheonArsenalCatalog.Get(wf);
                bool ext10 = pp.Mastery.IsExtended10s(wf);
                string lbl = ext10
                    ? $"{fp.StackLabel}★ {tk / 60f:0.0}s"
                    : (wf == PantheonWeaponForm.StardustScythe && st >= 5 ? $"{fp.StackLabel} 5★" : $"{fp.StackLabel} {st}");
                float alphaE = tk < 75 ? (0.45f + 0.55f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f)) : 1f;
                Color colE = ext10 ? fp.CoreColor : (st >= 5 ? Color.Lerp(fp.BrightColor, fp.CoreColor, 0.45f) : fp.BrightColor);

                Vector2 sz = font.MeasureString(lbl) * sc;
                Vector2 epPos = new(curX, ey - sz.Y * 0.5f);
                sb.DrawString(font, lbl, epPos + new Vector2(1.2f, 1.2f), Color.Black * alphaE, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, lbl, epPos, colE * alphaE, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                curX += sz.X + gap;
            }
            nextY += 14f;
        }

        if (pendingRoute != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(pendingRoute, out var pSpec))
        {
            string targetShort = PantheonArsenalCatalog.Get(pSpec.FinisherForm).ShortTag;
            string rTxt = $"{pSpec.Name} [2/3] -> {targetShort}";
            Vector2 rOrig = font.MeasureString(rTxt) * 0.5f;
            Vector2 rPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, rTxt, rPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, rOrig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, rTxt, rPos, pSpec.AccentColor, 0f, rOrig, 0.56f, SpriteEffects.None, 0f);
        }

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
/// Sovereign's Pantheon — Тир 7 #2 (Post-Moon Lord, DamageClass.Melee).
/// 5-форменный арсенал с 5-стаковым настаком, динамическими ЛКМ-анимациями на Шаге 2 комбо
/// и 5 уникальными Комбо-Финишерами, продлевающими бафф финального оружия до 10 секунд!
/// </summary>
public sealed class SovereignsPantheon : CustomMeleeWeapon
{
    public const string AssetPath = PantheonArsenalCatalog.AssetFolder + "SovereignsPantheon";
    public const string GlowAssetPath = PantheonArsenalCatalog.AssetFolder + "SovereignsPantheon_Glow";

    private static readonly Color SolarGold = new(255, 162, 42);
    private static readonly Color VortexCyan = new(46, 232, 248);
    private static readonly Color NebulaMagenta = new(236, 74, 255);
    private static readonly Color StarWhite = new(246, 248, 255);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<PantheonComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SolarGold,
            SecondaryColor: VortexCyan,
            Intensity: 2.85f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.0f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.95f, 0.78f, 0.42f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 32),
        Damage = 182,
        Crit = 18,
        Knockback = 8.0f,
        UseTicks = 24,
        AutoReuse = true,

        Grip = new Vector2(59f, 197f),
        TipAngle = -0.7872f,
        Length = 270f,
        Scale = 0.60f,
        HitBox = 44f,

        BladeLight = new Vector3(0.95f, 0.78f, 0.42f),
        SheenColor = SolarGold,
        SwingSound = SoundID.Item71 with { Pitch = -0.15f, PitchVariance = 0.12f, Volume = 0.90f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SolarGold,
            DarkColor: new Color(12, 10, 22),
            HighlightColor: StarWhite,
            AuraColor: VortexCyan,
            OutlineColor: new Color(6, 5, 14),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.68f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 580f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("5-Form Celestial Mastery — Per-Hit Buffs (Up to 5x • 4s Refreshing)", VortexCyan),
                TooltipEntry.Text("[c/FF941A:Solar]: +10% Dmg • [c/48FAB2:Hammer]: +15% Reach • [c/2EE8F8:Spear]: +4% Armor Ignore & +5% Crit Dmg\n[c/EC4AFF:Nebula]: +7% Crit & +10% AS • [c/5CCEFF:Scythe]: Flying Crescents (Homing at 5/5!)."),

                TooltipEntry.Ability("5 SIGNATURE 3-WEAPON COMBO ROUTES (Altered Step-2 Moves + 10s Finisher Buff!)", NebulaMagenta),
                TooltipEntry.Bullet("[c/FF941A:SOLAR TORNADO] (Spear -> Duals -> Greatsword): Split-DPS single-target melter + [c/F6F8FF:10s Solar 5/5]."),
                TooltipEntry.Bullet("[c/EC4AFF:CRUSHING TEMPO] (Scythe -> Hammer [Fast 360°] -> Duals): Invulnerable screen-wide blitz & escape + [c/F6F8FF:10s Nebula 5/5]."),
                TooltipEntry.Bullet("[c/48FAB2:WORLD-BREAKER QUAKE] (Duals -> Spear -> Hammer): ~2-screen AoE shockwave (-25% DEF) + [c/F6F8FF:10s Hammer 5/5]."),
                TooltipEntry.Bullet("[c/5CCEFF:CELESTIAL JUDGMENT] (Hammer -> Greatsword -> Scythe): 18 Homing Moons, 6 Orbiting Flame-Glint Scythes & +40 HP + [c/F6F8FF:10s Scythe 5/5]."),
                TooltipEntry.Bullet("[c/2EE8F8:TEMPEST RAIL-PIERCE] (Greatsword -> Scythe -> Spear): 0.6s charge -> +500% Fire-Wrapped Railgun & 6 Homing Scythes + [c/F6F8FF:10s Spear 5/5]."),
                TooltipEntry.Text("[c/C8D8F0:Controls:] Swap via RMB Radial Wheel OR bind dedicated hotkeys for each of the 5 weapons in Mod Controls!"),

                TooltipEntry.Quote(
                    "«Follow the celestial cadence—every weapon transforms mid-combo, and every finale rewrites the battlefield.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PantheonSwapAttackHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<PantheonComboFinisherHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<PantheonWheelSelectorHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return true;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<PantheonComboHoldout>()] > 0)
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
        var pp = player.GetModPlayer<SovereignsPantheonPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            int comboType = ModContent.ProjectileType<PantheonComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboType)
                    p.Kill();
            }

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<PantheonWheelSelectorHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(pp.ActiveForm);
        PantheonComboRoute routeStep2 = pp.PendingComboRoute;
        float routeSpeedMult = (routeStep2 != PantheonComboRoute.None && PantheonComboRouteCatalog.TryGetSpec(routeStep2, out var rSpec))
            ? rSpec.Step2SpeedFactor
            : 1.0f;

        float speedMult = MathF.Max(0.55f, player.GetAttackSpeed(DamageClass.Melee));
        int baseDur = Math.Max(6, (int)MathF.Round((prof.BaseUseTicks * routeSpeedMult) / speedMult));
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: baseDur,
            comboWindowTicks: 64
        );

        float stepTempo = routeStep2 != PantheonComboRoute.None
            ? 1.0f // На маршрутном Шаге 2 темп ритмично ровный и быстрый (напр. Молот в Crushing Tempo!)
            : (pp.ActiveForm, step) switch
            {
                (PantheonWeaponForm.SolarGreatsword, 0) => 0.94f,
                (PantheonWeaponForm.SolarGreatsword, 1) => 1.06f,
                (PantheonWeaponForm.SolarGreatsword, _) => 1.14f,

                (PantheonWeaponForm.VortexSpear, 0) => 0.90f,
                (PantheonWeaponForm.VortexSpear, 1) => 1.04f,
                (PantheonWeaponForm.VortexSpear, _) => 1.18f,

                (PantheonWeaponForm.NebulaDualSwords, 0) => 0.92f,
                (PantheonWeaponForm.NebulaDualSwords, 1) => 1.05f,
                (PantheonWeaponForm.NebulaDualSwords, _) => 1.22f,

                (PantheonWeaponForm.StardustScythe, 0) => 0.94f,
                (PantheonWeaponForm.StardustScythe, 1) => 1.00f,
                (PantheonWeaponForm.StardustScythe, _) => 1.14f,

                (PantheonWeaponForm.LuminiteHammer, 0) => 0.92f,
                (PantheonWeaponForm.LuminiteHammer, 1) => 1.04f,
                _ => 1.08f
            };
        int finalDur = Math.Max(6, (int)MathF.Round(baseDur * stepTempo));

        // Упаковываем (ActiveForm | PendingRoute << 4) в ai[1] для активации особых комбо-анимаций Шага 2!
        int packedFormAndRoute = ((int)pp.ActiveForm & 0xF) | (((int)routeStep2 & 0xF) << 4);
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<PantheonComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: packedFormAndRoute,
            ai2: finalDur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 16)
            .AddIngredient(ItemID.FragmentSolar, 8)
            .AddIngredient(ItemID.FragmentVortex, 8)
            .AddIngredient(ItemID.FragmentNebula, 8)
            .AddIngredient(ItemID.FragmentStardust, 8);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

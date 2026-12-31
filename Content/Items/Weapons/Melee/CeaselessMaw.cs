#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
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
/// Управляет всеми системами Ceaseless Maw (Тир 8 #1 · Post-Ceaseless Void · OccultDamageClass):
/// - 5 независимых ПКМ-веток (10с / 15с / 40с / 30с / 60с) через ComboBranchCooldownController;
/// - Повторная активация ПКМ №1 на прилипшей Чёрной Дыре (сбрасывается при начале любого ЛКМ!);
/// - Z-глубина и масштабирование для параболы ПКМ №2 (при нажатии <=30px до снаряда);
/// - 15-секундная Аура Уклонения (ПКМ №5): авто-телепорт от снаряда в безопасную зону + 0.2с неуязвимость + контр-атака по боссу!
/// </summary>
public sealed class CeaselessMawPlayer : ModPlayer
{
    public const int BranchHomingHole = 0;    // После 1-го удара ЛКМ: КД 10с
    public const int BranchGravityDash = 1;   // После 2-го удара ЛКМ: КД 15с (<=30px до снаряда -> Z-парабола!)
    public const int BranchFiveHoleRift = 2;  // После 3-го удара ЛКМ: КД 40с
    public const int BranchArenaHoles = 3;    // После 4-го удара ЛКМ: КД 30с
    public const int BranchEvasionAura = 4;   // После 5-го удара (Казнь): КД 60с
    public const int EvasionAuraDurationTicks = 15 * 60; // Ровно 15 секунд аура уклонения!

    public readonly ComboBranchCooldownController Branches = new(
        new int[] { 10 * 60, 15 * 60, 40 * 60, 30 * 60, 60 * 60 },
        branchWindowMaxTicks: 150 // 2.5с окно для нажатия ПКМ-ветки после удара ЛКМ
    );

    // Состояние прилипшей Чёрной Дыры от ПКМ №1 (доступно пока не начат новый ЛКМ!)
    public int ArmedHoleProjIndex { get; private set; } = -1;
    public int ArmedHoleTargetNpc { get; private set; } = -1;
    public int ArmedHoleTicksLeft { get; private set; }

    // 15-секундная Аура Уклонения (ПКМ №5)
    public int EvasionAuraTicksLeft { get; private set; }

    // Защитные окна (полная неуязвимость / контакт-иммун / DR от снарядов)
    private int _contactImmuneTicks;
    private int _fullImmuneTicks;
    private int _projDrTicks;
    private float _projDrRatio;
    private int _somersaultTicks;
    private float _somersaultAngle;

    // Синергия с любым дэшем игрока (+15% дальности, выброс туманности назад и вертикальный удар косой!)
    private int _prevDashDelay;
    private int _prevEocDash;
    private float _prevVelX;
    private int _dashSynergyCd;
    private int _dashBoostTicks;
    private int _dashBoostDir;

    // Визуал Z-глубины (Branch 1 Perfect Graze Parabola)
    private int _zDepthTicks;
    public float ZDepthAlpha { get; private set; } = 1f;

    // Afterimage косы и тени игрока
    public struct ScytheAfterimage
    {
        public bool Active;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 12;
    public readonly ScytheAfterimage[] Afterimages = new ScytheAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    // Живая поза косы для слоя Between(Torso, ArmOverItem) + вспышка лезвия и туманность при ударах/замахах!
    private int _activePoseTicks;
    public Vector2 ScytheHandWorld { get; private set; }
    public float ScytheRot { get; private set; }
    public bool ScytheFlip { get; private set; }
    public float ScytheScale { get; private set; } = 0.56f;
    public float ScytheGlow { get; private set; } = 2.15f;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeMistHoldTicks;
    public float ActiveBladeMistStrength { get; private set; }

    // Память угла выхода предыдущего шага комбо для идеально плавного перетекания вращений!
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    public bool HasActivePose => _activePoseTicks > 0;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float EffectiveBladeMistStrength => _bladeMistHoldTicks > 0 ? ActiveBladeMistStrength : 0.46f;

    public void ReportBladeMistStrength(float strength01)
    {
        _bladeMistHoldTicks = 2;
        ActiveBladeMistStrength = MathF.Max(ActiveBladeMistStrength, Math.Clamp(strength01, 0.46f, 1.15f));
    }

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 36;
    }

    /// <summary>
    /// Возвращает точную текущую позу косы (как в бою, так и в спокойном idle!).
    /// </summary>
    public void GetCurrentScythePose(out Vector2 handWorld, out float drawRot, out bool flipVertically, out float scale)
    {
        if (HasActivePose)
        {
            handWorld = ScytheHandWorld;
            drawRot = ScytheRot;
            flipVertically = ScytheFlip;
            scale = ScytheScale;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.022f;
        flipVertically = Player.direction < 0;
        float armRot = (-0.78f + breath) * Player.direction;
        float bladeAng = (Player.direction > 0 ? -2.24f : -0.90f) + breath * Player.direction;
        drawRot = bladeAng + (flipVertically ? CeaselessMaw.ScytheTipAngle : -CeaselessMaw.ScytheTipAngle);
        handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        scale = 0.54f;
    }

    private Vector2 SpriteOffsetToWorld(float localDx, float localDy)
    {
        GetCurrentScythePose(out Vector2 hand, out float drawRot, out bool flip, out float scale);
        float dx = localDx * scale;
        float dy = localDy * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    /// <summary>
    /// Пиксель-в-пиксель центр космического лезвия косы (local delta (135.6, -39.4) от Grip (88, 156)).
    /// </summary>
    public Vector2 GetBladeHeadWorld() => SpriteOffsetToWorld(135.6f, -39.4f);

    /// <summary>
    /// Пиксель-в-пиксель центр чёрной дыры в гарде косы (local delta (98.7, -108.1) от Grip (88, 156)).
    /// </summary>
    public Vector2 GetCollarCoreWorld() => SpriteOffsetToWorld(98.7f, -108.1f);

    public void TriggerBladeHitFlash(float power01 = 0.70f)
    {
        BladeHitFlashTicks = Math.Max(BladeHitFlashTicks, power01 >= 0.85f ? 14 : 10);
        BladeHitFlashPower = MathF.Max(BladeHitFlashPower, Math.Clamp(power01, 0.35f, 1.15f));

        if (Main.dedServ)
            return;

        // Выброс космических партиклов прямо с лезвия косы в момент удара!
        Vector2 bladePos = GetBladeHeadWorld();
        int cnt = power01 >= 0.85f ? 9 : 5;
        for (int k = 0; k < cnt; k++)
        {
            ParticleSystemStyle st = (k % 4) switch
            {
                0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                1 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                2 => EffectDrawing.CeaselessVoidShardParticle,
                _ => EffectDrawing.CeaselessRiftNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(4.5f, 14.5f * (0.75f + 0.45f * power01)) + Player.velocity * 0.35f;
            ParticleSystem.Spawn(st, bladePos + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.75f, 1.42f), Main.rand.Next(14, 24));
        }
    }
    public bool HasEvasionAura => EvasionAuraTicksLeft > 0;

    public bool HasArmedBlackHoleFollowup
    {
        get
        {
            if (ArmedHoleTicksLeft <= 0 || ArmedHoleProjIndex < 0 || ArmedHoleProjIndex >= Main.maxProjectiles)
                return false;
            Projectile p = Main.projectile[ArmedHoleProjIndex];
            return p.active && p.owner == Player.whoAmI && p.type == ModContent.ProjectileType<CeaselessHomingBlackHole>();
        }
    }

    public void RegisterLmbStepForBranch(int comboStep) =>
        Branches.RegisterComboBranch(Math.Clamp(comboStep, 0, 4));

    public void ArmBlackHoleFollowup(int projWhoAmI, int targetNpcIdx, int durationTicks = 210)
    {
        ArmedHoleProjIndex = projWhoAmI;
        ArmedHoleTargetNpc = targetNpcIdx;
        ArmedHoleTicksLeft = durationTicks;
    }

    public void CancelBlackHoleFollowup()
    {
        ArmedHoleProjIndex = -1;
        ArmedHoleTargetNpc = -1;
        ArmedHoleTicksLeft = 0;
    }

    public bool TryConsumeBlackHoleFollowup(out Vector2 holeWorldPos)
    {
        holeWorldPos = Player.MountedCenter;
        if (!HasArmedBlackHoleFollowup)
            return false;

        Projectile p = Main.projectile[ArmedHoleProjIndex];
        holeWorldPos = p.Center;
        p.Kill();
        CancelBlackHoleFollowup();
        return true;
    }

    public void ActivateEvasionAura()
    {
        EvasionAuraTicksLeft = EvasionAuraDurationTicks;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.42f, Volume = 0.96f }, Player.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.15f, Volume = 0.85f }, Player.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 28, 12f, 48f, new Color(178, 32, 255), new Color(248, 230, 255), 0.89f, 8, 17, 1.48f);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(255, 112, 245), "✦ VOID EVASION AURA (15s) ✦", dramatic: true);
        }
    }

    public void KeepCombatProtection(int contactImmuneTicks, int projDrTicks = 0, float projDrRatio = 0.60f, int fullImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (projDrTicks > 0)
        {
            _projDrTicks = Math.Max(_projDrTicks, projDrTicks);
            _projDrRatio = MathF.Max(_projDrRatio, projDrRatio);
        }
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
    }

    public void ReportSomersault(float fullRotRad)
    {
        _somersaultTicks = 2;
        _somersaultAngle = fullRotRad;
    }

    public void ReportZDepthAlpha(float alpha01, int holdTicks = 3)
    {
        ZDepthAlpha = Math.Clamp(alpha01, 0.08f, 1f);
        _zDepthTicks = Math.Max(_zDepthTicks, holdTicks);
    }

    public void KeepVoidAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void RecordScytheAfterimage(Vector2 handWorld, float drawRot, bool flipVertically, float scale, int maxAge = 12)
    {
        Afterimages[_afterimageCur] = new ScytheAfterimage
        {
            Active = true,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flipVertically,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.56f, float glow = 2.25f)
    {
        _activePoseTicks = 2;
        ScytheHandWorld = handWorld;
        ScytheRot = drawRot;
        ScytheFlip = flipVertically;
        ScytheScale = scale;
        ScytheGlow = glow;
    }

    /// <summary>
    /// Ищет одну из 4 Аренных Чёрных Дыр (ПКМ №4) прямо под курсором игрока для мгновенного ЛКМ-рывка!
    /// </summary>
    public bool TryFindHoveredArenaHole(Vector2 cursorWorld, out int projWhoAmI, out Vector2 holeCenter, out bool isGravOrbitHole)
    {
        projWhoAmI = -1;
        holeCenter = Vector2.Zero;
        isGravOrbitHole = false;
        int holeType = ModContent.ProjectileType<CeaselessArenaBlackHole>();
        float bestSq = 152f * 152f;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != holeType)
                continue;

            float dSq = Vector2.DistanceSquared(cursorWorld, p.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                projWhoAmI = i;
                holeCenter = p.Center;
                isGravOrbitHole = p.ai[1] > 0.5f;
            }
        }
        return projWhoAmI >= 0;
    }

    /// <summary>
    /// Срабатывание 15-секундной Ауры Уклонения при попадании вражеского снаряда:
    /// мгновенный телепорт от снаряда в безопасную зону + 0.2с неуязвимость + сокрушительная контр-атака по боссу!
    /// </summary>
    private void TriggerEvasionAuraCounter(Vector2 threatPos)
    {
        EvasionAuraTicksLeft = 0;
        Vector2 oldPos = Player.MountedCenter;
        Vector2 awayDir = (oldPos - threatPos).SafeNormalize(new Vector2(-Player.direction, -0.35f));
        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(Player, oldPos, minDist: 220f, maxDist: 380f, preferredDir: awayDir);

        Player.position = MeleeMotionHelper.ClampToWorld(safeSpot - Player.Size * 0.5f, Player.width, Player.height);
        Player.velocity = awayDir * 5.0f;
        Player.fallStart = (int)(Player.position.Y / 16f);

        // Ровно 0.20 секунды (12 тиков) полной неуязвимости!
        KeepCombatProtection(contactImmuneTicks: 14, fullImmuneTicks: 12);
        KeepVoidAfterimages(14);
        CeaselessVoidAfterglowSystem.EmitSpatialSeam(oldPos, safeSpot, widthPx: 26f, maxAge: 26);

        // Находим босса/приоритетную цель и сразу после появления наносим сокрушительную контр-атаку!
        if (Player.whoAmI == Main.myPlayer)
        {
            Item? weapon = Player.HeldItem.type == ModContent.ItemType<CeaselessMaw>() ? Player.HeldItem : null;
            int dmg = weapon != null ? Player.GetWeaponDamage(weapon) : 335;
            float kb = weapon != null ? Player.GetWeaponKnockback(weapon) : 8.5f;
            IEntitySource src = weapon != null ? Player.GetSource_ItemUse(weapon) : Player.GetSource_FromThis();

            NPC? target = CombatTargetingHelper.FindBossOrHighestHpTarget(safeSpot, 2400f);
            Vector2 strikeCenter = target != null ? target.Center : (safeSpot + (Main.MouseWorld - safeSpot).SafeNormalize(Vector2.UnitX * Player.direction) * 420f);
            int targetIdx = target != null ? target.whoAmI : -1;

            Projectile.NewProjectile(
                src,
                strikeCenter,
                (strikeCenter - safeSpot).SafeNormalize(Vector2.UnitX),
                ModContent.ProjectileType<CeaselessVoidCounterStrike>(),
                dmg,
                kb * 1.6f,
                Player.whoAmI,
                ai0: safeSpot.X,
                ai1: safeSpot.Y,
                ai2: targetIdx
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 1.0f }, safeSpot);
            SoundEngine.PlaySound(SoundID.Item104 with { Pitch = 0.10f, Volume = 0.96f }, safeSpot);
            EffectDrawing.SpawnParallaxNeedleWave(oldPos, 24, 12f, 48f, new Color(178, 32, 255), new Color(248, 230, 255), 0.89f, 8, 17, 1.48f);
            EffectDrawing.SpawnParallaxNeedleWave(safeSpot, 34, 14f, 58f, new Color(255, 62, 232), new Color(248, 230, 255), 0.89f, 9, 20, 1.62f);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(248, 230, 255), "✦ VOID EVASION COUNTER! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, safeSpot, -0.34f, 0.84f, 0.14f, Player.HeldItem, 0.94f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(safeSpot, awayDir, 9.5f, 12f, 12, 1600f));
            }
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;

        // Если это projectile-like NPC и активна Аура Уклонения — проверяем реальное пересечение хитбоксов!
        if (HasEvasionAura && ShadowStepPlayer.IsProjectileLikeNPC(npc) && npc.damage > 0 && Player.Hitbox.Intersects(npc.Hitbox))
        {
            TriggerEvasionAuraCounter(npc.Center);
            return false;
        }

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;

        // КРИТИЧНО: проверяем реальное пересечение хитбоксов, чтобы аура срабатывала ТОЛЬКО при фактическом попадании снаряда!
        if (HasEvasionAura && proj.hostile && proj.damage > 0 && Player.Hitbox.Intersects(proj.Hitbox))
        {
            TriggerEvasionAuraCounter(proj.Center);
            return false;
        }

        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;

        // Запасной перехват на случай нестандартного источника урона от снаряда (например, модифицированный лазер-босса)
        if (HasEvasionAura)
        {
            bool isProj = info.DamageSource.SourceProjectileType > 0
                || (info.DamageSource.SourceProjectileLocalIndex >= 0 && info.DamageSource.SourceProjectileLocalIndex < Main.maxProjectiles);
            Vector2 threat = Player.MountedCenter;
            if (info.DamageSource.TryGetCausingEntity(out Entity? c))
            {
                threat = c.Center;
                if (c is Projectile || (c is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn)))
                    isProj = true;
            }

            if (isProj)
            {
                TriggerEvasionAuraCounter(threat);
                return true;
            }
        }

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

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (_zDepthTicks > 0 && ZDepthAlpha < 0.99f)
        {
            float z = ZDepthAlpha;
            r *= MathHelper.Lerp(0.55f, 1f, z);
            g *= MathHelper.Lerp(0.14f, 1f, z);
            b *= MathHelper.Lerp(0.85f, 1f, z);
            a *= z;
        }
    }

    public override void ResetEffects()
    {
        Branches.Tick();

        if (ArmedHoleTicksLeft > 0)
        {
            ArmedHoleTicksLeft--;
            if (ArmedHoleTicksLeft == 0)
                CancelBlackHoleFollowup();
        }

        if (EvasionAuraTicksLeft > 0) EvasionAuraTicksLeft--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_projDrTicks > 0)
        {
            _projDrTicks--;
            if (_projDrTicks == 0) _projDrRatio = 0f;
        }
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (BladeHitFlashTicks > 0)
        {
            BladeHitFlashTicks--;
            if (BladeHitFlashTicks == 0) BladeHitFlashPower = 0f;
        }
        if (_bladeMistHoldTicks > 0)
        {
            _bladeMistHoldTicks--;
            if (_bladeMistHoldTicks == 0) ActiveBladeMistStrength = 0f;
        }
        if (LastComboExitTicks > 0)
            LastComboExitTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (_dashSynergyCd > 0) _dashSynergyCd--;
        if (_dashBoostTicks > 0) _dashBoostTicks--;
        if (_zDepthTicks > 0)
        {
            _zDepthTicks--;
            if (_zDepthTicks == 0) ZDepthAlpha = 1f;
        }
        if (_somersaultTicks > 0)
        {
            _somersaultTicks--;
            if (_somersaultTicks == 0) Player.fullRotation = 0f;
        }

        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!Afterimages[i].Active) continue;
            Afterimages[i].Age++;
            if (Afterimages[i].Age >= Afterimages[i].MaxAge)
                Afterimages[i].Active = false;
        }
    }

    public override void PostUpdate()
    {
        if (_shadowTicks > 0)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        if (_somersaultTicks > 0)
        {
            Player.fullRotationOrigin = Player.Size * 0.5f;
            Player.fullRotation = _somersaultAngle;
        }

        if (HasEvasionAura && !Main.dedServ && Main.GameUpdateCount % 4 == 0)
        {
            float a = Main.GlobalTimeWrappedHourly * 4.5f;
            Vector2 p = Player.MountedCenter + a.ToRotationVector2() * 34f;
            ParticleSystem.Spawn(
                EffectDrawing.CeaselessGravityOrbParticle, p,
                (a + MathHelper.PiOver2).ToRotationVector2() * 2.4f + Player.velocity * 0.35f,
                scaleMult: Main.rand.NextFloat(0.55f, 0.95f), lifetimeOverride: 14
            );
        }

        int itemType = ModContent.ItemType<CeaselessMaw>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;

        bool inCustomSkill = Player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessMawRmbHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessArenaHoleDashHoldout>()] > 0;

        // СИНЕРГИЯ С ЛЮБЫМ ДЭШЕМ ИГРОКА (Shield of Cthulhu, Tabi/MNG, Solar, Calamity-дэши и т.д.)!
        if (holding && !inCustomSkill && _dashSynergyCd <= 0)
        {
            bool dashStarted = (_prevDashDelay <= 0 && Player.dashDelay > 0)
                || (_prevEocDash <= 0 && Player.eocDash > 0)
                || (Player.dashType > 0 && MathF.Abs(Player.velocity.X) >= 12.0f && (MathF.Abs(Player.velocity.X) - MathF.Abs(_prevVelX)) >= 6.8f);

            if (dashStarted && MathF.Abs(Player.velocity.X) > 4.5f)
            {
                _dashSynergyCd = 20;
                int dDir = Player.velocity.X >= 0f ? 1 : -1;
                _dashBoostDir = dDir;
                _dashBoostTicks = 10;

                // 1. Дэш дальше на +15%!
                Player.velocity.X *= 1.15f;
                KeepVoidAfterimages(12);

                // 2. Выброс туманности позади игрока!
                Vector2 backDir = new(-dDir, 0f);
                CeaselessVoidAfterglowSystem.EmitCosmicEjection(Player.MountedCenter, backDir, sizePx: 275f, maxAge: 44);
                CeaselessVoidAfterglowSystem.EmitSpatialSeam(Player.MountedCenter - new Vector2(dDir * 24f, 0f), Player.MountedCenter + new Vector2(dDir * 95f, 0f), 26f, 24);

                // 3. Автоматический вертикальный удар косой во время дэша!
                if (Player.whoAmI == Main.myPlayer && Player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessDashVerticalSlash>()] == 0)
                {
                    Item held = Player.HeldItem;
                    Projectile.NewProjectile(
                        Player.GetSource_ItemUse(held),
                        Player.MountedCenter,
                        new Vector2(dDir, 0f),
                        ModContent.ProjectileType<CeaselessDashVerticalSlash>(),
                        Player.GetWeaponDamage(held),
                        Player.GetWeaponKnockback(held),
                        Player.whoAmI,
                        ai0: dDir,
                        ai1: itemType
                    );
                }
            }
        }

        // Поддерживаем +15% прирост дальности дэша на протяжении первых 10 тиков!
        if (_dashBoostTicks > 0 && holding && !inCustomSkill && MathF.Sign(Player.velocity.X) == _dashBoostDir && MathF.Abs(Player.velocity.X) > 5f)
            Player.velocity.X += _dashBoostDir * 0.24f;

        _prevDashDelay = Player.dashDelay;
        _prevEocDash = Player.eocDash;
        _prevVelX = Player.velocity.X;

        if (!holding)
            return;

        // Коса ВСЕГДА (даже в спокойном idle!) мягко светится и окутана живой космической туманностью вокруг лезвия!
        if (!Main.dedServ)
        {
            Vector2 bladeHead = GetBladeHeadWorld();
            bool activeSwinging = HasActivePose || BladeHitFlashTicks > 0;
            float lightScale = activeSwinging ? (BladeHitFlashTicks > 0 ? 1.15f : 0.92f) : 0.56f;
            Lighting.AddLight(bladeHead, new Vector3(0.90f, 0.24f, 0.84f) * lightScale);

            if (activeSwinging)
            {
                int count = BladeHitFlashTicks > 0 ? 3 : 2;
                for (int f = 0; f < count; f++)
                {
                    ParticleSystemStyle pst = ((Main.GameUpdateCount + f) % 4) switch
                    {
                        0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                        1 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                        2 => EffectDrawing.CeaselessVoidShardParticle,
                        _ => EffectDrawing.CeaselessGravityOrbParticle
                    };
                    Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f) + Player.velocity * 0.30f;
                    ParticleSystem.Spawn(
                        pst,
                        bladeHead + Main.rand.NextVector2Circular(22f, 22f),
                        vel,
                        scaleMult: Main.rand.NextFloat(0.65f, 1.28f),
                        lifetimeOverride: Main.rand.Next(13, 22)
                    );
                }
            }
            else if (Main.GameUpdateCount % 6 == 0)
            {
                // Деликатные дрейфующие звёздочки и дымка туманности вокруг лезвия в idle!
                ParticleSystemStyle idleSt = ((Main.GameUpdateCount / 6) % 3) switch
                {
                    0 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                    1 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                    _ => EffectDrawing.CeaselessGravityOrbParticle
                };
                Vector2 idleVel = new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.5f, -0.35f)) + Player.velocity * 0.22f;
                ParticleSystem.Spawn(
                    idleSt,
                    bladeHead + Main.rand.NextVector2Circular(20f, 20f),
                    idleVel,
                    scaleMult: Main.rand.NextFloat(0.45f, 0.82f),
                    lifetimeOverride: Main.rand.Next(16, 26)
                );
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessMawComboHoldout>()] > 0
            || inCustomSkill
            || Player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessDashVerticalSlash>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.022f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.78f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.58f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        Branches.Reset();
        CancelBlackHoleFollowup();
        EvasionAuraTicksLeft = 0;
        _contactImmuneTicks = 0;
        _fullImmuneTicks = 0;
        _projDrTicks = 0;
        _projDrRatio = 0f;
        _somersaultTicks = 0;
        _zDepthTicks = 0;
        ZDepthAlpha = 1f;
        _activePoseTicks = 0;
        BladeHitFlashTicks = 0;
        BladeHitFlashPower = 0f;
        _bladeMistHoldTicks = 0;
        ActiveBladeMistStrength = 0f;
        LastComboExitTicks = 0;
        _shadowTicks = 0;
        _prevDashDelay = 0;
        _prevEocDash = 0;
        _prevVelX = 0f;
        _dashSynergyCd = 0;
        _dashBoostTicks = 0;
        Array.Clear(Afterimages, 0, Afterimages.Length);
        Player.fullRotation = 0f;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует косу Ceaseless Maw строго в слое Between(Torso, ArmOverItem), плюс ультрафиолетовые afterimage косы!
/// </summary>
public sealed class CeaselessMawDrawLayer : PlayerDrawLayer
{
    private static readonly Color UltraViolet = new(178, 32, 255);
    private static readonly Color HotMagenta = new(255, 62, 232);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<CeaselessMaw>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var cp = p.GetModPlayer<CeaselessMawPlayer>();
        int itemType = ModContent.ItemType<CeaselessMaw>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(CeaselessMaw.GlowAssetPath).Value;
        float zVis = cp.ZDepthAlpha;

        // 1. Ультрафиолетовые afterimage косы
        for (int i = 0; i < CeaselessMawPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref cp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new(CeaselessMaw.ScytheGripX, ai.Flip ? (tex.Height - CeaselessMaw.ScytheGripY) : CeaselessMaw.ScytheGripY);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, new Color(138, 22, 215) * (0.58f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(HotMagenta, 1.48f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        float hitBoost = cp.BladeHitFlash01;
        Color starCyan = new(148, 232, 255);

        if (cp.HasActivePose)
        {
            Vector2 origA = new(CeaselessMaw.ScytheGripX, cp.ScytheFlip ? (tex.Height - CeaselessMaw.ScytheGripY) : CeaselessMaw.ScytheGripY);
            SpriteEffects fxA = cp.ScytheFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = cp.ScytheHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody * zVis, cp.ScytheRot, origA, cp.ScytheScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(HotMagenta, (cp.ScytheGlow + hitBoost * 1.45f) * zVis), cp.ScytheRot, origA, cp.ScytheScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(starCyan, (0.55f + hitBoost * 0.95f) * zVis), cp.ScytheRot, origA, cp.ScytheScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.022f;
        bool flip = p.direction < 0;
        float armRot = (-0.78f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.24f : -0.90f) + breath * p.direction;
        const float tipAng = CeaselessMaw.ScytheTipAngle;
        Vector2 orig = new(CeaselessMaw.ScytheGripX, flip ? (tex.Height - CeaselessMaw.ScytheGripY) : CeaselessMaw.ScytheGripY);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.54f;

        float idlePulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f);
        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * zVis, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(HotMagenta, (1.58f * idlePulse + hitBoost * 1.35f) * zVis), rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(starCyan, (0.68f * idlePulse + hitBoost * 0.85f) * zVis), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// Чистый HUD поверх оружия/игрока (ModifyInterfaceLayers):
/// показывает 5 независимых КД (`1:HOLE 10s • 2:GRAV 15s • 3:RIFT 40s • 4:ARENA 30s • 5:EVADE 60s`),
/// подсказку повторного ПКМ на Чёрной Дыре и таймер 15с Ауры Уклонения!
/// </summary>
public sealed class CeaselessMawHudOverlay : ModSystem
{
    private static readonly string[] BranchNames = new string[] { "1:HOLE", "2:GRAV", "3:RIFT", "4:ARENA", "5:EVADE" };
    private static readonly Color AbyssDark = new(10, 3, 18);
    private static readonly Color UltraViolet = new(186, 56, 255);
    private static readonly Color HotMagenta = new(255, 82, 236);
    private static readonly Color EventWhite = new(248, 230, 255);
    private static readonly Color MutedGray = new(142, 132, 156);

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
            "helluvia01: Ceaseless Maw Void HUD",
            delegate
            {
                DrawMawHud(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawMawHud(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead)
            return;

        var cp = p.GetModPlayer<CeaselessMawPlayer>();
        bool holding = p.HeldItem.type == ModContent.ItemType<CeaselessMaw>();
        bool anyCd = false;
        for (int i = 0; i < 5 && !anyCd; i++)
            if (cp.Branches.GetCooldownTicks(i) > 0) anyCd = true;

        if (!holding && !cp.HasEvasionAura)
            return;
        if (!cp.Branches.HasActiveWindow && !anyCd && !cp.HasEvasionAura && !cp.HasArmedBlackHoleFollowup)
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

        // 1. Вращающееся кольцо 15с Ауры Уклонения вокруг персонажа
        if (cp.HasEvasionAura)
        {
            float auraAlpha = Math.Clamp(cp.EvasionAuraTicksLeft / 45f, 0.25f, 1f);
            float t = Main.GlobalTimeWrappedHourly;
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                p.MountedCenter, 58f, t * 2.8f, 0.65f, 0.25f, 0f,
                HotMagenta * (0.62f * auraAlpha), additive: true
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftShockwaveRing,
                p.MountedCenter, 46f, -t * 4.2f, -0.45f, 0.72f, 0f,
                UltraViolet * (0.72f * auraAlpha), additive: true
            );
        }

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float nextY = 22f;

        if (cp.HasArmedBlackHoleFollowup)
        {
            string armTxt = $"✦ PRESS RMB -> TELEPORT & 360° SINGULARITY ({cp.ArmedHoleTicksLeft / 60f:0.0}s) ✦";
            Vector2 aOrig = font.MeasureString(armTxt) * 0.5f;
            Vector2 aPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, armTxt, aPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, aOrig, 0.60f, SpriteEffects.None, 0f);
            sb.DrawString(font, armTxt, aPos, EventWhite, 0f, aOrig, 0.60f, SpriteEffects.None, 0f);
            nextY += 15f;
        }
        else if (holding && cp.Branches.HasActiveWindow)
        {
            int activeIdx = cp.Branches.LastBranchIndex;
            bool ready = cp.Branches.IsBranchReady(activeIdx);
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), cp.Branches.WindowFraction,
                widthPx: 92f, darkColor: AbyssDark,
                fillColor: ready ? HotMagenta : MutedGray,
                coreColor: EventWhite
            );
            nextY += 14f;
        }

        if (holding && (cp.Branches.HasActiveWindow || anyCd))
        {
            const float gap = 7f;
            const float sc = 0.52f;
            string[] labels = new string[5];
            float totalW = 0f;
            for (int i = 0; i < 5; i++)
            {
                int cd = cp.Branches.GetCooldownTicks(i);
                bool active = cp.Branches.HasActiveWindow && cp.Branches.LastBranchIndex == i;
                labels[i] = cd > 0
                    ? $"{BranchNames[i]} {cd / 60f:0.0}s"
                    : (active ? $"[RMB {BranchNames[i]}]" : $"{BranchNames[i]} RDY");
                totalW += font.MeasureString(labels[i]).X * sc + gap;
            }

            float curX = (p.Bottom.X - Main.screenPosition.X) - (totalW - gap) * 0.5f;
            float cy = p.Bottom.Y + nextY - Main.screenPosition.Y;

            for (int i = 0; i < 5; i++)
            {
                int cd = cp.Branches.GetCooldownTicks(i);
                bool active = cp.Branches.HasActiveWindow && cp.Branches.LastBranchIndex == i;
                Color col = cd > 0
                    ? (active ? new Color(242, 112, 132) : MutedGray)
                    : (active ? HotMagenta : UltraViolet * 0.82f);

                Vector2 sz = font.MeasureString(labels[i]) * sc;
                Vector2 pos = new(curX, cy - sz.Y * 0.5f);
                sb.DrawString(font, labels[i], pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, labels[i], pos, col, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                curX += sz.X + gap;
            }
            nextY += 14f;
        }

        if (cp.HasEvasionAura)
        {
            string eTxt = $"✦ VOID EVASION AURA ({cp.EvasionAuraTicksLeft / 60f:0.0}s) ✦";
            Vector2 eOrig = font.MeasureString(eTxt) * 0.5f;
            Vector2 ePos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, eTxt, ePos + new Vector2(1.3f, 1.3f), Color.Black, 0f, eOrig, 0.58f, SpriteEffects.None, 0f);
            sb.DrawString(font, eTxt, ePos, HotMagenta, 0f, eOrig, 0.58f, SpriteEffects.None, 0f);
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
/// Ceaseless Maw — Тир 8 #1 (Post-Ceaseless Void, OccultDamageClass).
/// Оккультная кусаригама-коса сингулярности с 5-шаговым комбо ЛКМ и 5 уникальными ПКМ-ветками с независимыми КД!
/// </summary>
public sealed class CeaselessMaw : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/CeaselessMaw/CeaselessMaw";
    public const string GlowAssetPath = "helluvia01/Content/Assets/CeaselessMaw/CeaselessMaw_Glow";
    public const float ScytheGripX = 88f;
    public const float ScytheGripY = 156f;
    public const float ScytheTipAngle = -0.8238f;
    public static readonly Vector2 CollarCoreUv = new(0.729f, 0.187f);

    private static readonly Color UltraViolet = new(178, 32, 255);
    private static readonly Color HotMagenta = new(255, 62, 232);
    private static readonly Color EventWhite = new(248, 230, 255);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<CeaselessMawComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: HotMagenta,
            SecondaryColor: UltraViolet,
            Intensity: 2.85f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.50f,
            PulseSpeed: 5.8f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.86f, 0.20f, 1.15f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 38),
        Damage = 335,
        Crit = 20,
        Knockback = 8.4f,
        UseTicks = 17,
        AutoReuse = true,

        // Точная геометрия 256x256 CeaselessMaw V2
        Grip = new Vector2(ScytheGripX, ScytheGripY),
        TipAngle = ScytheTipAngle,
        Length = 181f,
        Scale = 0.56f,
        HitBox = 44f,

        BladeLight = new Vector3(0.86f, 0.20f, 1.15f),
        SheenColor = HotMagenta,
        SwingSound = SoundID.Item71 with { Pitch = -0.22f, PitchVariance = 0.12f, Volume = 0.94f },

        IdleStance = null, // Рисуется в CeaselessMawDrawLayer в слое Between(Torso, ArmOverItem)!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: HotMagenta,
            DarkColor: new Color(10, 3, 18),
            HighlightColor: EventWhite,
            AuraColor: UltraViolet,
            OutlineColor: new Color(5, 1, 10),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.68f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 600f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Ceaseless Void Singularity Kusarigama — Occult • Tier 8", UltraViolet),

                TooltipEntry.Ability("LMB — 5-Step Void Execution Combo (Boss / Highest-HP Priority)", HotMagenta),
                TooltipEntry.Text("Seamless pure-rotation circular scythe dance: 255° orbital down-cut -> 285° reverse arc ->\n360° twin-orbit Criss-Cross (2 hits) -> 420° celestial wheel -> [c/F8E6FF:540° Event Horizon Reap] (Crit)!"),

                TooltipEntry.Ability("RMB — 5 Combo-Branch Techniques (Independent Cooldowns!)", EventWhite),
                TooltipEntry.Bullet("[c/FF52EC:Hit 1 (10s CD):] Launches an absolute-homing Black Hole; press [c/F8E6FF:RMB again] on impact (before next LMB) for a 0.7s invulnerable teleport-explosion, half-screen 360° spin & safe warp."),
                TooltipEntry.Bullet("[c/FF52EC:Hit 2 (15s CD):] Vertical 30%-screen lunge cleave erupting nebula fog & constellations, orbiting [c/F8E6FF:2 Black Holes] per hit target (LMB dash -> blade burst -> safe >=400px return!). Perfect <=30px graze triggers Z-Parabola!"),
                TooltipEntry.Bullet("[c/FF52EC:Hit 3 (40s CD):] Horizontal -> Vertical slashes around the boss twice (contact immune & 50% proj DR) -> invulnerable teleport into boss for a [c/F8E6FF:50%-screen 3D Kill Aura & UNIVERSE COLLAPSE] -> safe >=500px warp!"),
                TooltipEntry.Bullet("[c/FF52EC:Hit 4 (30s CD):] Summons 4 non-lagging Arena Black Holes; press [c/F8E6FF:LMB at a hole] to gravity-dash into it & cleave toward the boss!"),
                TooltipEntry.Bullet("[c/FF52EC:Hit 5 (60s CD):] Grants a [c/F8E6FF:15s Void Evasion Aura]—when hit by a projectile, teleports to safety (0.2s invuln) & unleashes a devastating spatial counter on the boss!"),
                TooltipEntry.Bullet("[c/94E8FF:Void Dash Synergy:] Any player dash travels [c/F8E6FF:+15% farther], erupts a nebula plume behind you & triggers an automatic [c/FF52EC:vertical scythe cleave]!"),

                TooltipEntry.Quote(
                    "«Tear open the event horizon—every swing bends space until the void finishes the cut.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessMawRmbHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessArenaHoleDashHoldout>()] > 0)
            return false;

        var cp = player.GetModPlayer<CeaselessMawPlayer>();
        if (player.altFunctionUse == 2)
            return cp.HasArmedBlackHoleFollowup || cp.Branches.CanTriggerActiveBranch(out _);

        if (player.ownedProjectileCounts[ModContent.ProjectileType<CeaselessMawComboHoldout>()] > 0)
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
        var cp = player.GetModPlayer<CeaselessMawPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        // =====================================================================
        // ПКМ: 1) Повторный ПКМ по прилипшей Чёрной Дыре ИЛИ 2) Активная ветка (0..4)
        // =====================================================================
        if (player.altFunctionUse == 2)
        {
            int comboT = ModContent.ProjectileType<CeaselessMawComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboT)
                    p.Kill();
            }

            // 1. Повторный ПКМ для Branch 0 (если чёрная дыра коснулась босса и игрок НЕ начал ЛКМ!)
            if (cp.TryConsumeBlackHoleFollowup(out Vector2 holePos))
            {
                comboPlayer.ResetCombo();
                Projectile.NewProjectile(
                    source,
                    holePos,
                    aim,
                    ModContent.ProjectileType<CeaselessMawRmbHoldout>(),
                    damage,
                    knockback * 1.45f,
                    player.whoAmI,
                    ai0: CeaselessMawRmbHoldout.ModeBranch0Followup,
                    ai1: Type
                );
                return false;
            }

            // 2. Одна из 5 веток комбо
            if (!cp.Branches.TryConsumeActiveBranch(out int branchIdx))
                return false;

            comboPlayer.ResetCombo();

            // Ветка 4 (после 5-го удара — Казнь): мгновенно накладывает 15с Ауру Уклонения!
            if (branchIdx == CeaselessMawPlayer.BranchEvasionAura)
            {
                cp.ActivateEvasionAura();
                return false;
            }

            // Ветка 3 (после 4-го удара): призывает 4 не отстающих Аренных Чёрных Дыры!
            if (branchIdx == CeaselessMawPlayer.BranchArenaHoles)
            {
                CeaselessArenaBlackHole.SpawnFourArenaHoles(source, player, damage, knockback);
                return false;
            }

            // Ветка 1 (после 2-го удара): проверяем Perfect Dodge <= 30px до вражеского снаряда!
            int rmbMode = branchIdx;
            if (branchIdx == CeaselessMawPlayer.BranchGravityDash
                && CombatTargetingHelper.TryFindGrazingHostileProjectile(player, 30f, out _))
            {
                rmbMode = CeaselessMawRmbHoldout.ModeBranch1ZDepthParabola;
            }

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<CeaselessMawRmbHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: rmbMode,
                ai1: Type
            );
            return false;
        }

        // =====================================================================
        // ЛКМ: 1) Сбрасываем окно повторного ПКМ №1; 2) Проверяем ЛКМ по Аренной Чёрной Дыре; 3) 5-шаговое комбо!
        // =====================================================================
        cp.CancelBlackHoleFollowup();

        // Если игрок нажал ЛКМ в одну из 4 Аренных Чёрных Дыр -> мощный гравитационный рывок к ней + разрез в босса!
        if (cp.TryFindHoveredArenaHole(Main.MouseWorld, out int holeIdx, out Vector2 holeCenter, out bool isGravOrbitHole))
        {
            Main.projectile[holeIdx].Kill();
            int packedMeta = (Type & 0xFFFF) | (isGravOrbitHole ? (1 << 16) : 0);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                (holeCenter - player.MountedCenter).SafeNormalize(aim),
                ModContent.ProjectileType<CeaselessArenaHoleDashHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: holeCenter.X,
                ai1: holeCenter.Y,
                ai2: packedMeta
            );
            return false;
        }

        int baseDur = Math.Max(11, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: baseDur,
            comboWindowTicks: 64
        );

        float tempo = step switch
        {
            0 => 0.82f, // Шаг 1: плавный круговой диагональный срез 255° (~14t)
            1 => 0.84f, // Шаг 2: плавный обратный восходящий круговой срез 285° (~14t)
            2 => 0.96f, // Шаг 3: полный 360° двойной перекрёстный вихрь Criss-Cross (~16t, 2 тика)
            3 => 1.06f, // Шаг 4: скоростное наклонное колесо 420° (~18t)
            _ => 1.38f  // Шаг 5: непрерывная 540° круговая казнь Event Horizon Reap (~23t, 2 тика + крит)
        };
        int dur = Math.Max(10, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<CeaselessMawComboHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 18)
            .AddIngredient(ItemID.FragmentNebula, 12)
            .AddIngredient(ItemID.Ectoplasm, 18);

        int calPlasma = MeleeCrossMod.CalamityItem("DarkPlasma", "RuinousSoul");
        int thorMat = MeleeCrossMod.ThoriumItem("DarkMatter", "DeathEssence");
        int crossMat = calPlasma > 0 ? calPlasma : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.FragmentVortex, 10);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

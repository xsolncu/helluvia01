#nullable enable
using System;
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
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет системами технологического кинжала Plaguevector Stinger (Post-Plaguebringer Goliath):
/// 1) Проверка близости ЛЮБОГО вражеского снаряда (Projectile + снаряды-NPC IsProjectileLikeNPC) для ПКМ;
/// 2) Периодический авиаудар Plaguebringer Goliath (КД 20 сек -> 3 ракеты по 10 стаков TOXYN);
/// 3) Фазовое спасение от смертельного урона (PreKill, КД 60 сек -> уворот + 100 HP + безопасная точка + 2.5с i-frames);
/// 4) Поиск ближайшей безопасной точки без тайлов и без вражеских снарядов (для экстракции >=400px и спасения от смерти).
/// </summary>
/// <summary>
/// Запоминает, какой именно враг/босс выпустил вражеский прожектайл (через EntitySource_Parent
/// или ближайшего активного стреляющего врага/босса в момент спавна), чтобы ПКМ Plaguevector Stinger
/// бил строго в владельца запарированного снаряда!
/// </summary>
public sealed class PlagueProjectileOwnerTracker : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public int SourceNpcWhoAmI = -1;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!projectile.hostile)
            return;

        if (source is EntitySource_Parent parent && parent.Entity is NPC parentNpc
            && parentNpc.active && !parentNpc.friendly && !ShadowStepPlayer.IsProjectileLikeNPC(parentNpc))
        {
            SourceNpcWhoAmI = parentNpc.whoAmI;
            return;
        }

        // Фоллбек для кастомных снарядов без EntitySource_Parent: ближайший враг/босс к точке спавна снаряда
        int bestIdx = -1;
        float bestScore = float.MaxValue;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;

            float d = Vector2.Distance(projectile.Center, n.Center);
            if (d > 420f)
                continue;

            float score = d - (n.boss ? 180f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        SourceNpcWhoAmI = bestIdx;
    }
}

/// <summary>
/// Периодический научный скан целей вокруг игрока в радиусе 600px:
/// рисует вращающуюся зелёную голографическую скан-сетку PlagueSciScanGrid.fx поверх врага!
/// При нажатии ЛКМ по скану игрок срывается в полный слалом-рывок с бэкстабом прямо в эту цель!
/// </summary>
public sealed class PlaguevectorScanGlobalNPC : GlobalNPC
{
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color TechCyan = new(74, 248, 184);
    private static readonly Color AcidCore = new(238, 255, 208);

    public override bool InstancePerEntity => true;

    public int ScanTicksLeft { get; private set; }
    public int ScanMaxTicks { get; private set; } = 210;
    public int ScanOwnerWhoAmI { get; private set; } = -1;
    public int RescanCooldown { get; private set; }
    public float ScanSeed { get; private set; }

    public bool IsScannedFor(int ownerWhoAmI) => ScanTicksLeft > 0 && ScanOwnerWhoAmI == ownerWhoAmI;

    public void ApplyScanMark(int ownerWhoAmI, int durationTicks = 210)
    {
        ScanOwnerWhoAmI = ownerWhoAmI;
        ScanTicksLeft = durationTicks;
        ScanMaxTicks = durationTicks;
        ScanSeed = Main.rand.NextFloat(0f, 100f);
    }

    public void ConsumeScanMark(int rescanCooldownTicks = 150)
    {
        ScanTicksLeft = 0;
        ScanOwnerWhoAmI = -1;
        RescanCooldown = Math.Max(RescanCooldown, rescanCooldownTicks);
    }

    public override void PostAI(NPC npc)
    {
        if (RescanCooldown > 0)
            RescanCooldown--;

        if (ScanTicksLeft > 0)
        {
            ScanTicksLeft--;
            if (ScanTicksLeft == 0)
            {
                ScanOwnerWhoAmI = -1;
                RescanCooldown = Math.Max(RescanCooldown, 90);
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || ScanTicksLeft <= 0 || ScanOwnerWhoAmI != Main.myPlayer)
            return;

        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead || lp.HeldItem.type != ModContent.ItemType<PlaguevectorStinger>())
            return;

        float diag = Math.Clamp(MathF.Max(npc.width, npc.height) * 1.65f, 92f, 220f);
        float lifeProg = 1f - Math.Clamp(ScanTicksLeft / (float)Math.Max(1, ScanMaxTicks), 0f, 1f);
        Rectangle hoverBox = npc.Hitbox;
        hoverBox.Inflate(52, 52);
        bool hovered = hoverBox.Contains(Main.MouseWorld.ToPoint());

        // Живая научная зелёная скан-сетка прямо поверх помеченной цели!
        EffectDrawing.DrawPlagueSciScanGrid(
            spriteBatch,
            npc.Center,
            widthPx: hovered ? diag * 1.16f : diag,
            heightPx: hovered ? diag * 1.16f : diag,
            rotation: Main.GlobalTimeWrappedHourly * (hovered ? 1.1f : 0.45f),
            progress01: (lifeProg * 1.4f) % 1f,
            opacity: hovered ? 0.98f : 0.84f,
            seed: ScanSeed
        );

        string label = hovered ? "◈ LOCKED [LMB DASH] ◈" : "◈ BIO-SCAN [LMB] ◈";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 txtPos = npc.Top - screenPos + new Vector2(0f, -24f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
        Color col = hovered ? Color.Lerp(AcidCore, PlagueGreen, pulse) : Color.Lerp(TechCyan, PlagueGreen, pulse);
        float sc = hovered ? 0.82f : 0.70f;

        Color outline = new(6, 16, 10, 235);
        spriteBatch.DrawString(font, label, txtPos + new Vector2(-1.4f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, txtPos + new Vector2(1.4f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, txtPos + new Vector2(0f, -1.4f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, txtPos + new Vector2(0f, 1.4f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, txtPos, col, 0f, orig, sc, SpriteEffects.None, 0f);
    }
}

public sealed class PlaguevectorStingerPlayer : ModPlayer
{
    public const float ProximityProjectileTriggerPx = 165f;   // Радиус детекции вражеского снаряда для ПКМ!
    public const int CyberAssassinateCooldownTicks = 150;     // 2.5 сек КД ПКМ-обхода
    public const int GoliathAirstrikeCooldownTicks = 15 * 60; // 15 секунд КД авиаудара Plaguebringer Goliath (-5с)!
    public const int LethalRescueCooldownTicks = 60 * 60;     // Ровно 60 секунд КД спасения от смертельного урона!
    public const int LethalRescueHealAmount = 100;            // Восстанавливает ровно 100 HP!
    public const int LethalRescueIFramesTicks = 165;          // Повышенные i-frames: 2.75 секунды (на весь 3-шаговый телепорт + буфер)!
    public const float AutoScanRadiusPx = 600f;               // Радиус периодического научного скана вокруг игрока!
    public const int AutoScanIntervalTicks = 105;             // Каждые ~1.75с сканируем новую цель в радиусе 600px!

    public int CyberAssassinateCooldown { get; private set; }
    public int GoliathAirstrikeCooldown { get; private set; }
    public int LethalRescueCooldown { get; private set; }
    public bool HasNearbyProjectileForRmb { get; private set; }
    internal bool IsRenderingHoloAfterimage;

    private int _fullImmuneTicks;
    private int _cyberVisualTicks;
    private int _autoScanTimer;

    // 3-ступенчатый цепочечный телепорт Lethal Phase Evade!
    private int _phaseEvadeRemainingWarps;
    private int _phaseEvadeWarpTimer;
    private Vector2 _phaseEvadeDangerOrigin;
    private Vector2 _phaseEvadePrevSpot;

    public bool IsFullImmune => _fullImmuneTicks > 0;
    public bool IsCyberDashVisual => _cyberVisualTicks > 0;

    public void StartCyberAssassinateCooldown() =>
        CyberAssassinateCooldown = Math.Max(CyberAssassinateCooldown, CyberAssassinateCooldownTicks);

    public void GrantFullImmunity(int ticks, bool cyberGlow = false)
    {
        _fullImmuneTicks = Math.Max(_fullImmuneTicks, ticks);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
        if (cyberGlow)
            _cyberVisualTicks = Math.Max(_cyberVisualTicks, ticks);
    }

    /// <summary>
    /// Проверяет, есть ли возле игрока ЛЮБОЙ вражеский снаряд — учитывает и Projectile, и снаряды-NPC
    /// (WaterSphere, ChaosBall, BurningSphere, DetonatingBubble, NPCID.Sets.ProjectileNPC и т.д. — как у Shadow Step!).
    /// </summary>
    public bool DetectNearbyHostileProjectile(float radiusPx, out Vector2 nearestThreatPos) =>
        DetectNearbyHostileProjectile(radiusPx, out nearestThreatPos, out _);

    public bool DetectNearbyHostileProjectile(float radiusPx, out Vector2 nearestThreatPos, out int sourceNpcIdx)
    {
        nearestThreatPos = Player.MountedCenter;
        sourceNpcIdx = -1;
        float bestSq = float.MaxValue;
        Rectangle checkBox = Player.Hitbox;
        checkBox.Inflate((int)radiusPx, (int)radiusPx);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (!proj.active || !proj.hostile || proj.damage <= 0)
                continue;

            bool near = proj.Hitbox.Intersects(checkBox) || proj.Colliding(proj.Hitbox, checkBox);
            if (!near)
                continue;

            float dSq = Vector2.DistanceSquared(Player.MountedCenter, proj.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearestThreatPos = proj.Center;
                if (proj.TryGetGlobalProjectile(out PlagueProjectileOwnerTracker tracker)
                    && tracker.SourceNpcWhoAmI >= 0 && tracker.SourceNpcWhoAmI < Main.maxNPCs
                    && Main.npc[tracker.SourceNpcWhoAmI].active && !Main.npc[tracker.SourceNpcWhoAmI].friendly
                    && Main.npc[tracker.SourceNpcWhoAmI].life > 0)
                {
                    sourceNpcIdx = tracker.SourceNpcWhoAmI;
                }
                else
                {
                    sourceNpcIdx = -1;
                }
            }
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!ShadowStepPlayer.IsProjectileLikeNPC(npc))
                continue;

            if (!npc.Hitbox.Intersects(checkBox))
                continue;

            float dSq = Vector2.DistanceSquared(Player.MountedCenter, npc.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearestThreatPos = npc.Center;
                // Для снаряда-NPC ищем ближайшего активного врага/босса как источник
                sourceNpcIdx = FindHighestHpOrNearestShooter(npc.Center);
            }
        }

        return bestSq < float.MaxValue;
    }

    private static int FindHighestHpOrNearestShooter(Vector2 fromPos)
    {
        int bestIdx = -1;
        float bestScore = float.MinValue;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;
            float d = Vector2.Distance(fromPos, n.Center);
            if (d > 1400f)
                continue;
            float score = n.lifeMax * 0.08f + (n.boss ? 2500f : 0f) - d * 0.5f;
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    /// <summary>
    /// Проверяет, навёл ли игрок курсор на врага с активным научным сканом (для ЛКМ-рывка в скан!).
    /// </summary>
    public NPC? FindClickedScannedEnemy(Vector2 mouseWorld)
    {
        NPC? best = null;
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                continue;
            if (!n.TryGetGlobalNPC(out PlaguevectorScanGlobalNPC sc) || !sc.IsScannedFor(Player.whoAmI))
                continue;

            Rectangle clickBox = n.Hitbox;
            clickBox.Inflate(56, 56);
            if (!clickBox.Contains(mouseWorld.ToPoint()))
                continue;

            float dSq = Vector2.DistanceSquared(mouseWorld, n.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private void ExecuteSinglePhaseEvadeWarp(int stepNumber)
    {
        Vector2 prevPos = Player.MountedCenter;
        // Выбираем новую безопасную точку, отличную от предыдущей точки телепорта и вдали от опасности!
        Vector2 avoid = stepNumber == 1 ? _phaseEvadeDangerOrigin : Vector2.Lerp(_phaseEvadeDangerOrigin, _phaseEvadePrevSpot, 0.55f);
        float minD = stepNumber == 3 ? 380f : 310f;
        float maxD = stepNumber == 3 ? 620f : 520f;
        Vector2 nextSpot = FindSafeExtractionSpot(avoid, minDistFromAvoid: minD, maxDistFromAvoid: maxD, minProjectileClearance: 225f);

        // Гарантируем, что второй и третий телепорты ощутимо переносят игрока в другое место (>=220px)!
        if (Vector2.DistanceSquared(nextSpot, prevPos) < 220f * 220f)
        {
            float flipAng = (prevPos - _phaseEvadeDangerOrigin).ToRotation() + (stepNumber == 2 ? 1.55f : -1.55f);
            Vector2 altAnchor = _phaseEvadeDangerOrigin + flipAng.ToRotationVector2() * 340f;
            nextSpot = FindSafeExtractionSpot(altAnchor, minDistFromAvoid: 140f, maxDistFromAvoid: 320f, minProjectileClearance: 185f);
        }

        _phaseEvadePrevSpot = prevPos;
        MeleeMotionHelper.SafeStepMove(Player, nextSpot - Player.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        Player.velocity = new Vector2(0f, stepNumber == 3 ? -3.0f : -1.2f);
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (!Main.dedServ)
        {
            float pitch = 0.25f + stepNumber * 0.16f;
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = pitch, Volume = 0.94f }, Player.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = pitch - 0.10f, Volume = 0.88f }, prevPos);
            if (stepNumber == 3)
                SoundEngine.PlaySound(SoundID.Item178 with { Pitch = 0.22f, Volume = 0.95f }, Player.MountedCenter);

            // На исходной точке: цифровой силуэт-приманка + скан-сетка + гекс-щит!
            PlaguevectorVfxSystem.EmitAfterimage(prevPos, Player.direction, (Player.MountedCenter - prevPos).ToRotation(), opacity: 1.0f, maxAge: 34, isDecoy: true, playerWhoAmI: Player.whoAmI);
            PlaguevectorVfxSystem.EmitSciScanGrid(prevPos, widthPx: 185f, heightPx: 155f, rotation: stepNumber * 0.22f, opacity: 0.96f, maxAge: 36);
            PlaguevectorVfxSystem.EmitTeleportMatrix(prevPos, startDiam: 105f, endDiam: 315f, mode: 1f, opacity: 1.0f, maxAge: 30);

            // Кибер-луч между точками телепорта + двойной скан на новой безопасной точке!
            PlaguevectorVfxSystem.EmitCyberDashSegment(prevPos, Player.MountedCenter, widthPx: 94f, opacity: 0.98f, maxAge: 28);
            PlaguevectorVfxSystem.EmitSciScanGrid(Player.MountedCenter, widthPx: stepNumber == 3 ? 215f : 175f, heightPx: stepNumber == 3 ? 180f : 145f, rotation: -stepNumber * 0.18f, opacity: 0.98f, maxAge: 38);
            PlaguevectorVfxSystem.EmitTeleportMatrix(Player.MountedCenter, startDiam: 98f, endDiam: stepNumber == 3 ? 340f : 275f, mode: 1f, opacity: 1.0f, maxAge: 30);

            EffectDrawing.SpawnParallaxNeedleWave(prevPos, 24, 11f, 44f, new Color(118, 255, 50), new Color(235, 255, 204), 0.89f, 8, 18, 1.45f);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 22, 10f, 40f, new Color(74, 248, 184), Color.White, 0.89f, 8, 17, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueHexSparkParticle, prevPos, 18, 4.5f, 18f, 0.88f, 1.65f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueDigitalGlitchParticle, Player.MountedCenter, 18, 4.5f, 16f, 0.88f, 1.60f);

            if (Player.whoAmI == Main.myPlayer)
            {
                if (stepNumber == 1)
                {
                    CombatText.NewText(Player.Hitbox, new Color(138, 255, 92), "PHASE EVADE [1/3]! +100 HP", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(Player, prevPos, -0.36f, 0.74f, 0.16f, Player.HeldItem, 0.95f);
                }
                else if (stepNumber == 2)
                {
                    CombatText.NewText(Player.Hitbox, new Color(74, 248, 184), "PHASE SHIFT [2/3]", dramatic: false);
                }
                else
                {
                    CombatText.NewText(Player.Hitbox, new Color(235, 255, 204), "SAFE LOCK [3/3]", dramatic: true);
                }
            }
        }
    }

    /// <summary>
    /// Ищет ближайшую свободную от блоков и вражеских снарядов безопасную точку
    /// на расстоянии не менее minDistFromAvoid от avoidCenter (для экстракции >=400px и фазового спасения!).
    /// </summary>
    public Vector2 FindSafeExtractionSpot(Vector2 avoidCenter, float minDistFromAvoid, float maxDistFromAvoid, float minProjectileClearance = 190f)
    {
        Vector2 bestCenter = Player.MountedCenter;
        float bestScore = float.MinValue;
        float[] radii = new float[]
        {
            minDistFromAvoid + 20f,
            MathHelper.Lerp(minDistFromAvoid + 20f, maxDistFromAvoid, 0.35f),
            MathHelper.Lerp(minDistFromAvoid + 20f, maxDistFromAvoid, 0.70f),
            maxDistFromAvoid
        };

        int pw = Player.width;
        int ph = Player.height;

        for (int ri = 0; ri < radii.Length; ri++)
        {
            float r = radii[ri];
            const int samples = 24;
            for (int si = 0; si < samples; si++)
            {
                float ang = (si / (float)samples) * MathHelper.TwoPi;
                Vector2 candCenter = avoidCenter + ang.ToRotationVector2() * r;
                Vector2 candTopLeft = candCenter - new Vector2(pw * 0.5f, ph * 0.5f);

                // Не выходим за границы мира и не телепортируемся в твёрдые тайлы!
                if (candTopLeft.X < 640f || candTopLeft.X > Main.maxTilesX * 16f - 640f
                    || candTopLeft.Y < 640f || candTopLeft.Y > Main.maxTilesY * 16f - 640f)
                    continue;
                if (Collision.SolidCollision(candTopLeft, pw, ph))
                    continue;

                // Считаем минимальную дистанцию до всех активных вражеских снарядов (Projectile + Projectile-NPC)
                float minProjDist = 900f;
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (!p.active || !p.hostile || p.damage <= 0)
                        continue;
                    float d = Vector2.Distance(candCenter, p.Center);
                    if (d < minProjDist) minProjDist = d;
                    // Учитываем также позицию снаряда через 6 тиков (чтобы не прыгнуть прямо ему под траекторию!)
                    float dFuture = Vector2.Distance(candCenter, p.Center + p.velocity * 6f);
                    if (dFuture < minProjDist) minProjDist = dFuture;
                }
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || n.friendly || n.damage <= 0)
                        continue;
                    float d = Vector2.Distance(candCenter, n.Center);
                    if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                    {
                        if (d < minProjDist) minProjDist = d;
                    }
                    else if (d < 120f)
                    {
                        minProjDist = MathF.Min(minProjDist, d * 0.65f);
                    }
                }

                // Оцениваем кандидата: приоритет точкам без снарядов рядом + поближе к минимальной дистанции экстракции + слегка выше цели
                float distToPlayer = Vector2.Distance(Player.MountedCenter, candCenter);
                float safeBonus = minProjDist >= minProjectileClearance ? 450f : 0f;
                float heightPref = candCenter.Y <= avoidCenter.Y + 40f ? 35f : -20f;
                float score = safeBonus + MathF.Min(minProjDist, 420f) * 1.45f - distToPlayer * 0.28f - ri * 30f + heightPref;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCenter = candCenter;
                }
            }
        }

        return bestCenter;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0)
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

    /// <summary>
    /// При получении смертельного урона (КД 60 сек): эффектно фазово уворачивается от смертельного снаряда,
    /// оставляя цифровой силуэт-приманку, восстанавливает 100 HP и переносит в безопасное место с 2.5с i-frames!
    /// </summary>
    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
    {
        if (Player.HeldItem.type != ModContent.ItemType<PlaguevectorStinger>() || LethalRescueCooldown > 0)
            return true;

        LethalRescueCooldown = LethalRescueCooldownTicks; // Ровно 60 секунд КД!
        playSound = false;
        genDust = false;

        Vector2 dangerOrigin = Player.MountedCenter;
        if (damageSource.SourceProjectileLocalIndex >= 0 && damageSource.SourceProjectileLocalIndex < Main.maxProjectiles)
        {
            Projectile sp = Main.projectile[damageSource.SourceProjectileLocalIndex];
            if (sp.active)
                dangerOrigin = sp.Center;
        }
        else if (damageSource.SourceNPCIndex >= 0 && damageSource.SourceNPCIndex < Main.maxNPCs)
        {
            NPC sn = Main.npc[damageSource.SourceNPCIndex];
            if (sn.active)
                dangerOrigin = sn.Center;
        }

        // Восстанавливаем 100 HP и даём повышенные i-frames (2.75 секунды)!
        Player.statLife = Math.Min(Player.statLifeMax2, LethalRescueHealAmount);
        Player.HealEffect(LethalRescueHealAmount, broadcast: true);
        GrantFullImmunity(LethalRescueIFramesTicks, cyberGlow: true);

        // Запускаем 3-ступенчатую цепочку фазовых телепортов:
        // Скан на игроке -> Телепорт 1 (сейф + скан) -> Телепорт 2 (другой сейф + скан) -> Телепорт 3 (финальный сейф)!
        _phaseEvadeDangerOrigin = dangerOrigin;
        _phaseEvadePrevSpot = Player.MountedCenter;
        _phaseEvadeRemainingWarps = 2;
        _phaseEvadeWarpTimer = 10;
        ExecuteSinglePhaseEvadeWarp(stepNumber: 1);

        return false;
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsRenderingHoloAfterimage)
        {
            r = r * 0.14f + 0.08f;
            g = MathF.Min(1f, g * 0.85f + 0.62f);
            b = b * 0.42f + 0.24f;
            fullBright = true;
            return;
        }

        if (_cyberVisualTicks > 0)
        {
            r *= 0.35f;
            g = MathF.Min(1f, g * 1.25f + 0.35f);
            b *= 0.60f;
            fullBright = true;
        }
    }

    public override void ResetEffects()
    {
        if (CyberAssassinateCooldown > 0) CyberAssassinateCooldown--;
        if (GoliathAirstrikeCooldown > 0) GoliathAirstrikeCooldown--;
        if (LethalRescueCooldown > 0) LethalRescueCooldown--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_cyberVisualTicks > 0) _cyberVisualTicks--;
    }

    private NPC? FindNearestHostileTarget(float maxRangePx)
    {
        NPC? best = null;
        float bestSq = maxRangePx * maxRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;

            float dSq = Vector2.DistanceSquared(Player.MountedCenter, n.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    public override void PostUpdate()
    {
        int stingerType = ModContent.ItemType<PlaguevectorStinger>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == stingerType;
        if (!holding)
        {
            HasNearbyProjectileForRmb = false;
            return;
        }

        if (Player.whoAmI == Main.myPlayer)
            HasNearbyProjectileForRmb = DetectNearbyHostileProjectile(ProximityProjectileTriggerPx, out _);

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorConeHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.34f + breath) * Player.direction);
        }

        // Обработка 2-го и 3-го шага цепочки Lethal Phase Evade!
        if (_phaseEvadeRemainingWarps > 0)
        {
            GrantFullImmunity(12, cyberGlow: true);
            _phaseEvadeWarpTimer--;
            if (_phaseEvadeWarpTimer <= 0)
            {
                int stepIdx = _phaseEvadeRemainingWarps == 2 ? 2 : 3;
                _phaseEvadeRemainingWarps--;
                _phaseEvadeWarpTimer = 10;
                ExecuteSinglePhaseEvadeWarp(stepIdx);
            }
        }

        // Периодическое научное сканирование целей в радиусе 600px вокруг игрока!
        if (Player.whoAmI == Main.myPlayer)
        {
            if (_autoScanTimer > 0)
                _autoScanTimer--;

            if (_autoScanTimer <= 0)
            {
                int scannedCount = 0;
                NPC? bestCand = null;
                float bestScore = float.MinValue;
                const float radSq = AutoScanRadiusPx * AutoScanRadiusPx;

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                        continue;
                    if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                        continue;

                    if (n.TryGetGlobalNPC(out PlaguevectorScanGlobalNPC sc))
                    {
                        if (sc.IsScannedFor(Player.whoAmI))
                        {
                            scannedCount++;
                            continue;
                        }
                        if (sc.RescanCooldown > 0)
                            continue;
                    }

                    float dSq = Vector2.DistanceSquared(Player.MountedCenter, n.Center);
                    if (dSq > radSq)
                        continue;

                    float score = n.lifeMax * 0.05f + (n.boss ? 2000f : 0f) - MathF.Sqrt(dSq) * 0.6f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCand = n;
                    }
                }

                if (bestCand != null && scannedCount < 2 && bestCand.TryGetGlobalNPC(out PlaguevectorScanGlobalNPC targetScan))
                {
                    targetScan.ApplyScanMark(Player.whoAmI, durationTicks: 210);
                    _autoScanTimer = AutoScanIntervalTicks;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.72f, Volume = 0.55f }, bestCand.Center);
                }
                else
                {
                    _autoScanTimer = 25;
                }
            }
        }

        // Периодический авиаудар Plaguebringer Goliath (КД 15 секунд -> 4 ракеты!) в бою!
        if (Player.whoAmI == Main.myPlayer && GoliathAirstrikeCooldown <= 0)
        {
            NPC? target = FindNearestHostileTarget(1650f);
            if (target != null)
            {
                GoliathAirstrikeCooldown = GoliathAirstrikeCooldownTicks;
                int dir = target.Center.X >= Player.MountedCenter.X ? 1 : -1;
                Vector2 spawnPos = target.Center + new Vector2(-dir * 420f, -310f);
                int dmg = Player.GetWeaponDamage(Player.HeldItem);

                Projectile.NewProjectile(
                    Player.GetSource_ItemUse(Player.HeldItem),
                    spawnPos,
                    new Vector2(dir, 0f),
                    ModContent.ProjectileType<PlaguebringerAirstrikeDrone>(),
                    dmg,
                    5.5f,
                    Player.whoAmI,
                    ai0: target.whoAmI,
                    ai1: dir
                );
            }
        }
    }

    public override void UpdateDead()
    {
        CyberAssassinateCooldown = 0;
        _fullImmuneTicks = 0;
        _cyberVisualTicks = 0;
        _autoScanTimer = 0;
        _phaseEvadeRemainingWarps = 0;
        _phaseEvadeWarpTimer = 0;
        HasNearbyProjectileForRmb = false;
    }

    public override void OnEnterWorld()
    {
        UpdateDead();
        GoliathAirstrikeCooldown = 0;
        LethalRescueCooldown = 0;
    }
}

/// <summary>
/// Рисует Plaguevector Stinger в покое тактическим хватом строго в слое Between(Torso, ArmOverItem),
/// чтобы передняя рука персонажа всегда лежала поверх рукояти!
/// </summary>
public sealed class PlaguevectorIdleLayer : PlayerDrawLayer
{
    private static readonly Color PlagueGreen = new(118, 255, 50);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<PlaguevectorStinger>())
            return false;

        bool busy = p.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorConeHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>()] > 0;
        return !busy;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<PlaguevectorStinger>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PlaguevectorStinger.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.025f;
        bool flip = p.direction < 0;
        float armRot = (-0.34f + breath) * p.direction;
        // Боевой низкий обратный хват ассасина
        float bladeAng = (p.direction > 0 ? MathHelper.Pi - 0.28f : 0.28f) + breath * p.direction;
        const float tipAng = -0.7815f;
        Vector2 origin = new(77f, flip ? (tex.Height - 174f) : 174f);
        float drawRot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot) - Main.screenPosition;
        const float scale = 0.24f;

        var pp = p.GetModPlayer<PlaguevectorStingerPlayer>();
        float glowBoost = pp.HasNearbyProjectileForRmb && pp.CyberAssassinateCooldown <= 0 ? 2.35f : 1.55f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(PlagueGreen, glowBoost), drawRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Тактический HUD Plaguevector Stinger под локальным игроком:
/// - Вспыхивает [RMB: EVADE LOCK] когда вражеский снаряд в зоне триггера ПКМ;
/// - Показывает КД авиаудара Goliath (20с) и КД фазового спасения от смерти (60с)!
/// </summary>
public sealed class PlaguevectorHudOverlay : ModSystem
{
    private static readonly Color DarkObsidian = new(8, 18, 12);
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color AcidCore = new(235, 255, 202);
    private static readonly Color HazardYellow = new(235, 224, 64);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<PlaguevectorStinger>())
            return;

        var pp = p.GetModPlayer<PlaguevectorStingerPlayer>();
        bool showLock = pp.HasNearbyProjectileForRmb && pp.CyberAssassinateCooldown <= 0;
        if (!showLock && pp.CyberAssassinateCooldown <= 0 && pp.GoliathAirstrikeCooldown <= 0 && pp.LethalRescueCooldown <= 0)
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
        float nextY = 26f;

        if (showLock)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f);
            string txt = "◈ EVADE LOCK [RMB] ◈";
            Vector2 orig = font.MeasureString(txt) * 0.5f;
            Vector2 pos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, txt, pos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.72f, SpriteEffects.None, 0f);
            sb.DrawString(font, txt, pos, Color.Lerp(PlagueGreen, AcidCore, pulse), 0f, orig, 0.72f, SpriteEffects.None, 0f);
            nextY += 16f;
        }
        else if (pp.CyberAssassinateCooldown > 0)
        {
            float sec = pp.CyberAssassinateCooldown / 60f;
            string txt = $"CYBER BLINK {sec:0.0}s";
            Vector2 orig = font.MeasureString(txt) * 0.5f;
            Vector2 pos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, txt, pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.58f, SpriteEffects.None, 0f);
            sb.DrawString(font, txt, pos, new Color(138, 185, 130), 0f, orig, 0.58f, SpriteEffects.None, 0f);
            nextY += 14f;
        }

        if (pp.GoliathAirstrikeCooldown > 0)
        {
            float frac = 1f - Math.Clamp(pp.GoliathAirstrikeCooldown / (float)PlaguevectorStingerPlayer.GoliathAirstrikeCooldownTicks, 0f, 1f);
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), frac,
                widthPx: 66f, darkColor: DarkObsidian, fillColor: PlagueGreen, coreColor: AcidCore
            );
            nextY += 13f;
        }

        if (pp.LethalRescueCooldown > 0)
        {
            float sec = pp.LethalRescueCooldown / 60f;
            string txt = $"PHASE EVADE CD {sec:0}s";
            Vector2 orig = font.MeasureString(txt) * 0.5f;
            Vector2 pos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, txt, pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, txt, pos, HazardYellow, 0f, orig, 0.56f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Plaguevector Stinger — Тир 6 #2 (Post-Plaguebringer Goliath, DaggerDamageClass, TOXYN).
/// Технологический био-кинжал в стиле Plaguebringer Goliath.
/// </summary>
public sealed class PlaguevectorStinger : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguevectorStinger";
    public const string GlowAssetPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguevectorStinger_Glow";
    public const string DroneAssetPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguebringerGoliathDrone";
    public const string DroneGlowPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguebringerGoliathDrone_Glow";
    public const string RocketAssetPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguebringerToxicRocket";
    public const string RocketGlowPath = "helluvia01/Content/Assets/PlaguevectorStinger/PlaguebringerToxicRocket_Glow";

    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color TechCyan = new(74, 248, 184);
    private static readonly Color HazardYellow = new(235, 224, 64);
    private static readonly Color AcidCore = new(238, 255, 208);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<DaggerDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<PlaguevectorConeHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: PlagueGreen,
            SecondaryColor: TechCyan,
            Intensity: 2.85f,
            Spread: 0.38f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.52f,
            CoreOpacity: 1.55f,
            PulseSpeed: 7.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.42f, 1.05f, 0.28f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 18, silver: 50),
        Damage = 148,
        Crit = 22,
        Knockback = 4.6f,
        // UseTicks = 15 (4 удара/сек) × 5 стаков TOXYN × 5.0с индивидуального таймера = РОВНО 100 макс. стаков!
        UseTicks = 15,
        AutoReuse = true,

        // Точная геометрия 256x256 PlaguevectorStinger (Вариант 2)
        Grip = new Vector2(77f, 174f),
        TipAngle = -0.7815f,
        Length = 236f,
        Scale = 0.24f,
        HitBox = 30f,

        BladeLight = new Vector3(0.42f, 1.05f, 0.28f),
        SheenColor = PlagueGreen,
        SwingSound = SoundID.Item71 with { Pitch = 0.38f, PitchVariance = 0.12f, Volume = 0.85f },

        IdleStance = null, // Рисуется в PlaguevectorIdleLayer в слое Between(Torso, ArmOverItem)!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: PlagueGreen,
            DarkColor: new Color(8, 20, 12),
            HighlightColor: AcidCore,
            AuraColor: TechCyan,
            OutlineColor: new Color(4, 10, 6),
            WaveSpeed: 6.4f,
            BobAmplitude: 0.65f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 550f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Bio-Plasma Lunge Cones (+5 TOXYN • Tuned to 100 Max Stacks)", PlagueGreen),
                TooltipEntry.Text("Thrusts forward projecting a long-range cyber-toxic energy cone far past the blade,\napplying [c/76FF32:5 TOXYN] stacks (5s duration at 4/s -> exact [c/EEFFD0:100 steady-state stacks])."),

                TooltipEntry.Ability("RMB (or LMB on Scanned Foe) — 150px Slalom Backstab -> >=400px Safe Extraction", TechCyan),
                TooltipEntry.Text("Press [c/EEFFD0:RMB] near any projectile (targets its shooter / highest HP) or click [c/76FF32:LMB on a 600px Bio-Scan]\nto slalom around projectiles to [c/EEFFD0:150px], teleport behind for a crushing [c/76FF32:Backstab Cone (+25 TOXYN)], and extract [c/4AF8B8:>=400px]!"),

                TooltipEntry.Ability("PASSIVE — Goliath Airstrike (15s CD • 4 Missiles) & 3-Jump Lethal Phase Evade (60s CD)", HazardYellow),
                TooltipEntry.Bullet("[c/EBE040:Goliath Airstrike (15s CD):] Plaguebringer Goliath sweeps overhead firing [c/76FF32:4 homing toxic missiles] ([c/EEFFD0:10 TOXYN] each)."),
                TooltipEntry.Bullet("[c/EBE040:Lethal Phase Evade (60s CD):] On fatal damage, restores [c/76FF32:+100 HP] and chains [c/4AF8B8:3 phased scan-teleports] into safe cover with elevated i-frames!"),

                TooltipEntry.Quote(
                    "«BIO-PROTOCOL 09: Intercept trajectory. Inject payload. Zero residual trace.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>()] > 0)
            return false;

        var pp = player.GetModPlayer<PlaguevectorStingerPlayer>();
        if (player.altFunctionUse == 2)
            return pp.CyberAssassinateCooldown <= 0 && pp.DetectNearbyHostileProjectile(PlaguevectorStingerPlayer.ProximityProjectileTriggerPx, out _);

        if (player.ownedProjectileCounts[ModContent.ProjectileType<PlaguevectorConeHoldout>()] > 0)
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

        var pp = player.GetModPlayer<PlaguevectorStingerPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (pp.CyberAssassinateCooldown > 0
                || !pp.DetectNearbyHostileProjectile(PlaguevectorStingerPlayer.ProximityProjectileTriggerPx, out _, out int shooterNpcIdx))
                return false;

            int coneType = ModContent.ProjectileType<PlaguevectorConeHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == coneType)
                    p.Kill();
            }

            pp.StartCyberAssassinateCooldown();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type,
                ai1: shooterNpcIdx // Цель — владелец запарированного снаряда (или наибольшее HP, если -1)!
            );
            return false;
        }

        // ЛКМ по научному скану на цели (в радиусе 600px) -> мгновенный слалом-рывок как с ПКМ прямо в эту цель!
        NPC? scannedTarget = pp.FindClickedScannedEnemy(Main.MouseWorld);
        if (scannedTarget != null && scannedTarget.TryGetGlobalNPC(out PlaguevectorScanGlobalNPC scanData))
        {
            scanData.ConsumeScanMark(rescanCooldownTicks: 150);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                (scannedTarget.Center - player.MountedCenter).SafeNormalize(aim),
                ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type,
                ai1: scannedTarget.whoAmI
            );
            return false;
        }

        // Обычный ЛКМ: жёстко синхронизировано минимум в 15 тиков (4/с × 5 стаков × 5с = ровно 100 макс. стаков TOXYN!)
        int dur = Math.Max(15, player.itemAnimationMax);
        var combo = player.GetModPlayer<MeleeComboPlayer>();
        int step = combo.AdvanceCustomCombo(Type, comboCount: 2, durationTicks: dur, comboWindowTicks: 34);

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<PlaguevectorConeHoldout>(),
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
            .AddIngredient(ItemID.ChlorophyteBar, 12)
            .AddIngredient(ItemID.VialofVenom, 10)
            .AddIngredient(ItemID.Wire, 30);

        int calMat = MeleeCrossMod.CalamityItem("InfectedArmorPlating", "PlagueCellCanister");
        int thorMat = MeleeCrossMod.ThoriumItem("BioMatter", "CursedCloth");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.BeetleHusk, 8);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

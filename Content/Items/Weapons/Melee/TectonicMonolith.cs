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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет стойкой блокирования ПКМ (удержание), комбо-стаками блока (0..5: 40% -> 80%/90% снижения урона снарядов),
/// перегрузкой щита на 6-м снаряде (+30% урона вместо снижения + обезоруживание на 4 сек),
/// мощным отталкиванием + замедлением на 60% на 2 сек при блокировании и КД 20 сек на Tectonic Quake!
/// </summary>
public sealed class TectonicMonolithPlayer : ModPlayer
{
    public const int MaxBlockComboStacks = 5;
    public const float BaseProjectileDR = 0.40f;         // Базовое снижение урона снарядов в блоке = 40%
    public const float BonusDRPerStack = 0.10f;          // +10% снижения за каждый стак комбо блока
    public const int StackHoldDurationTicks = 14 * 60;   // Стаки держатся 14 секунд после последнего блока
    public const int BlockHitLockoutTicks = 12;          // Анти-спам, чтобы один луч не дал несколько стаков сразу
    public const int QuakeSlamCooldownTicks = 20 * 60;   // Ровно 20 секунд КД на Tectonic Quake!
    public const int GuardOverloadDisarmTicks = 4 * 60;  // 4 секунды обезоруживания при 6-м снаряде!
    public const int BlockSlowDurationTicks = 2 * 60;    // 2 секунды замедления на 60% при блокировании!

    public int BlockComboStacks { get; private set; }
    public int QuakeSlamCooldown { get; private set; }
    public int DisarmTicks { get; private set; }
    public int BlockSlowTicks { get; private set; }

    private int _stackDecayTimer;
    private int _blockActiveTicks;
    private int _blockHitLockout;
    private int _slamNoContactTicks;
    private int _pushbackGraceTicks;
    private Vector2 _pendingPushVel;
    private bool _hasPendingPush;
    private uint _lastHostileProjTick;
    private Vector2 _lastThreatPos;

    // Живая поза двуручного меча для слоя Between(Torso, ArmOverItem)
    private int _activePoseTicks;
    public Vector2 SwordHandWorld { get; private set; }
    public float SwordRot { get; private set; }
    public bool SwordFlip { get; private set; }
    public float SwordScale { get; private set; } = 0.62f;
    public float SwordGlow { get; private set; } = 1.65f;

    public bool IsBlocking => _blockActiveTicks > 0 && DisarmTicks <= 0;
    public bool IsDisarmed => DisarmTicks > 0;
    public bool IsBlockSlowed => BlockSlowTicks > 0;
    public bool CanUseQuakeSlam => QuakeSlamCooldown <= 0 && DisarmTicks <= 0;
    public bool HasActivePose => _activePoseTicks > 0 && DisarmTicks <= 0;
    public float CurrentProjectileDR => MathF.Min(0.90f, BaseProjectileDR + BlockComboStacks * BonusDRPerStack);

    public void KeepBlocking(int ticks = 3)
    {
        if (DisarmTicks <= 0)
            _blockActiveTicks = Math.Max(_blockActiveTicks, ticks);
    }

    public void GrantSlamNoContact(int ticks = 16) => _slamNoContactTicks = Math.Max(_slamNoContactTicks, ticks);
    public void StartQuakeSlamCooldown() => QuakeSlamCooldown = QuakeSlamCooldownTicks;

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.62f, float glow = 1.85f)
    {
        _activePoseTicks = 2;
        SwordHandWorld = handWorld;
        SwordRot = drawRot;
        SwordFlip = flipVertically;
        SwordScale = scale;
        SwordGlow = glow;
    }

    public int ConsumeBlockComboStacks()
    {
        int s = BlockComboStacks;
        BlockComboStacks = 0;
        _stackDecayTimer = 0;
        return s;
    }

    private int ResolvePushDirection(Vector2 threatCenter)
    {
        float dx = Player.MountedCenter.X - threatCenter.X;
        if (MathF.Abs(dx) > 4f)
            return dx >= 0f ? 1 : -1;
        return -Player.direction;
    }

    private void QueueHeavyPushback(int pushDir, float horizSpeed, float liftY)
    {
        Vector2 impulse = new(pushDir * horizSpeed, liftY);
        Player.velocity.X = impulse.X;
        Player.velocity.Y = MathF.Min(Player.velocity.Y, impulse.Y);
        _pendingPushVel = impulse;
        _hasPendingPush = true;
        _pushbackGraceTicks = 12; // 12 тиков чистого отбрасывания, прежде чем вступит в силу 60%-замедление
    }

    private void KillActiveSwordHoldouts()
    {
        int blockType = ModContent.ProjectileType<TectonicBlockHoldout>();
        int comboType = ModContent.ProjectileType<TectonicComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == blockType || p.type == comboType))
                p.Kill();
        }
    }

    /// <summary>
    /// Успешное блокирование 1..5 снаряда:
    /// +1 стак комбо блока, сильное отталкивание игрока и замедление на 60% на 2 секунды!
    /// </summary>
    private void RegisterBlockedProjectile(Vector2 threatCenter)
    {
        if (_blockHitLockout > 0)
            return;

        _blockHitLockout = BlockHitLockoutTicks;
        if (BlockComboStacks < MaxBlockComboStacks)
            BlockComboStacks++;
        _stackDecayTimer = StackHoldDurationTicks;

        // Сильное отталкивание + замедление на 60% на 2 секунды (120 тиков)!
        int pushDir = ResolvePushDirection(threatCenter);
        QueueHeavyPushback(pushDir, horizSpeed: 12.2f, liftY: -3.2f);
        BlockSlowTicks = BlockSlowDurationTicks;

        if (!Main.dedServ)
        {
            Vector2 fxPos = Player.MountedCenter + new Vector2(Player.direction * 24f, -4f);
            SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.18f + BlockComboStacks * 0.09f, Volume = 0.94f }, fxPos);
            SoundEngine.PlaySound(SoundID.Item70 with { Pitch = -0.25f + BlockComboStacks * 0.08f, Volume = 0.78f }, fxPos);
            EffectDrawing.SpawnParallaxNeedleWave(fxPos, 12 + BlockComboStacks * 3, 9f, 34f, new Color(255, 148, 28), new Color(255, 240, 174), 0.89f, 7, 15, 1.18f + BlockComboStacks * 0.08f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, fxPos, 9 + BlockComboStacks * 2, 4.0f, 14f, 0.80f, 1.42f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, fxPos, 8, 3f, 11f, 0.75f, 1.30f);

            if (Player.whoAmI == Main.myPlayer)
            {
                int drPct = (int)MathF.Round(CurrentProjectileDR * 100f);
                string txt = BlockComboStacks >= MaxBlockComboStacks
                    ? "GUARD 5/5 MAX! (NEXT = SHATTER!)"
                    : $"GUARD x{BlockComboStacks} (-{drPct}%)";
                CombatText.NewText(Player.Hitbox, BlockComboStacks >= MaxBlockComboStacks ? new Color(255, 128, 48) : new Color(255, 206, 86), txt, dramatic: BlockComboStacks >= MaxBlockComboStacks);
            }
        }
    }

    /// <summary>
    /// Перегрузка щита при попытке заблокировать 6-й снаряд (когда уже 5/5):
    /// урон увеличивается на +30% вместо снижения, стаки сгорают, игрока сильно отбрасывает и ОБЕЗОРУЖИВАЕТ на 4 сек!
    /// </summary>
    private void TriggerGuardOverloadDisarm(Vector2 threatCenter)
    {
        if (_blockHitLockout > 0)
            return;

        _blockHitLockout = BlockHitLockoutTicks;
        BlockComboStacks = 0;
        _stackDecayTimer = 0;
        _blockActiveTicks = 0;
        DisarmTicks = Math.Max(DisarmTicks, GuardOverloadDisarmTicks); // Обезоруживание на 4 сек!
        BlockSlowTicks = Math.Max(BlockSlowTicks, BlockSlowDurationTicks);
        KillActiveSwordHoldouts();

        int pushDir = ResolvePushDirection(threatCenter);
        QueueHeavyPushback(pushDir, horizSpeed: 15.0f, liftY: -4.8f);

        if (!Main.dedServ)
        {
            Vector2 fxPos = Player.MountedCenter;
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -0.25f, Volume = 1.0f }, fxPos);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.20f, Volume = 0.88f }, fxPos);
            EffectDrawing.SpawnParallaxNeedleWave(fxPos, 28, 11f, 44f, new Color(255, 68, 42), new Color(255, 224, 152), 0.89f, 9, 19, 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, fxPos, 20, 5f, 18f, 0.90f, 1.65f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, fxPos, 16, 4.5f, 16f, 0.85f, 1.50f);

            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(255, 72, 52), "GUARD SHATTERED! +30% DMG • DISARMED 4s", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    fxPos, new Vector2(pushDir, -0.3f), 8.5f, 11f, 12, 1100f
                ));
            }
        }
    }

    private void HandleBlockedImpactWithoutHurt(Vector2 threatCenter)
    {
        if (BlockComboStacks >= MaxBlockComboStacks)
            TriggerGuardOverloadDisarm(threatCenter);
        else
            RegisterBlockedProjectile(threatCenter);
    }

    /// <summary>
    /// Прямая проверка попадания снарядов в блок (для Godmode / i-frames и кастомных снарядов Calamity/Infernum).
    /// </summary>
    internal void PollDirectBlockProjectiles()
    {
        if (!IsBlocking || _blockHitLockout > 0 || Player.whoAmI != Main.myPlayer)
            return;

        Rectangle blockBox = Player.Hitbox;
        blockBox.Inflate(16, 12);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (!proj.active || !proj.hostile || proj.damage <= 0)
                continue;

            if (!proj.Hitbox.Intersects(blockBox) && !proj.Colliding(proj.Hitbox, blockBox))
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            _lastThreatPos = proj.Center;
            if (Player.creativeGodMode || Player.immune || Player.immuneTime > 0)
                HandleBlockedImpactWithoutHurt(proj.Center);
            return;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!ShadowStepPlayer.IsProjectileLikeNPC(npc) || !npc.Hitbox.Intersects(blockBox))
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            _lastThreatPos = npc.Center;
            if (Player.creativeGodMode || Player.immune || Player.immuneTime > 0)
                HandleBlockedImpactWithoutHurt(npc.Center);
            return;
        }
    }

    private bool IsProjectileDamageSource(PlayerDeathReason source, out Vector2 threatCenter)
    {
        threatCenter = _lastThreatPos != Vector2.Zero ? _lastThreatPos : (Player.MountedCenter + new Vector2(Player.direction * 40f, 0f));

        if (source.SourceProjectileLocalIndex >= 0 && source.SourceProjectileLocalIndex < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[source.SourceProjectileLocalIndex];
            if (p.active)
                threatCenter = p.Center;
            return true;
        }
        if (source.SourceProjectileType > 0)
            return true;
        if (source.SourceNPCIndex >= 0 && source.SourceNPCIndex < Main.maxNPCs
            && ShadowStepPlayer.IsProjectileLikeNPC(Main.npc[source.SourceNPCIndex]))
        {
            threatCenter = Main.npc[source.SourceNPCIndex].Center;
            return true;
        }
        if (source.TryGetCausingEntity(out Entity? causing))
        {
            if (causing is Projectile cp)
            {
                threatCenter = cp.Center;
                return true;
            }
            if (causing is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn))
            {
                threatCenter = cn.Center;
                return true;
            }
        }
        if (_lastHostileProjTick > 0u && Main.GameUpdateCount - _lastHostileProjTick <= 1u)
            return true;
        return false;
    }

    /// <summary>
    /// Во время 4-секундного обезоруживания игрок не может использовать никакое оружие!
    /// </summary>
    public override bool CanUseItem(Item item)
    {
        if (DisarmTicks > 0 && item != null && item.damage > 0)
            return false;
        return base.CanUseItem(item);
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_slamNoContactTicks > 0)
            return false;

        if (IsBlocking && ShadowStepPlayer.IsProjectileLikeNPC(npc))
        {
            _lastHostileProjTick = Main.GameUpdateCount;
            _lastThreatPos = npc.Center;
            if (Player.creativeGodMode)
                HandleBlockedImpactWithoutHurt(npc.Center);
        }
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (IsBlocking && proj != null && proj.hostile)
        {
            _lastHostileProjTick = Main.GameUpdateCount;
            _lastThreatPos = proj.Center;
            if (Player.creativeGodMode)
                HandleBlockedImpactWithoutHurt(proj.Center);
        }
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (IsBlocking && IsProjectileDamageSource(info.DamageSource, out Vector2 threatCenter))
            HandleBlockedImpactWithoutHurt(threatCenter);
        return base.FreeDodge(info);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!IsBlocking || !IsProjectileDamageSource(modifiers.DamageSource, out Vector2 threatCenter))
            return;

        // 6-Й СНАРЯД (когда уже 5/5): +30% УРОНА вместо снижения + обезоруживание на 4 секунды!
        if (BlockComboStacks >= MaxBlockComboStacks)
        {
            modifiers.FinalDamage *= 1.30f;
            modifiers.Knockback *= 1.65f;
            TriggerGuardOverloadDisarm(threatCenter);
            return;
        }

        // 1..5 СНАРЯДЫ: снижение урона на 40% + 10% за стак, сильное отталкивание и замедление на 60% на 2 сек!
        float dr = CurrentProjectileDR;
        modifiers.FinalDamage *= (1f - dr);
        modifiers.Knockback *= 1.45f;
        RegisterBlockedProjectile(threatCenter);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        // Повторно применяем отталкивание после ванильной обработки удара (чтобы щиты-аксессуары не гасили отдачу блока!)
        if (_hasPendingPush)
        {
            Player.velocity.X = _pendingPushVel.X;
            Player.velocity.Y = MathF.Min(Player.velocity.Y, _pendingPushVel.Y);
            _hasPendingPush = false;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        // 60% замедление на 2 секунды после блокирования снаряда!
        if (BlockSlowTicks > 0)
        {
            Player.maxRunSpeed *= 0.40f;
            Player.accRunSpeed *= 0.40f;
            Player.runAcceleration *= 0.42f;
            Player.moveSpeed *= 0.40f;
        }
    }

    public override void ResetEffects()
    {
        if (_blockActiveTicks > 0) _blockActiveTicks--;
        if (_blockHitLockout > 0) _blockHitLockout--;
        if (_slamNoContactTicks > 0) _slamNoContactTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_pushbackGraceTicks > 0) _pushbackGraceTicks--;
        if (QuakeSlamCooldown > 0) QuakeSlamCooldown--;
        if (DisarmTicks > 0) DisarmTicks--;
        if (BlockSlowTicks > 0) BlockSlowTicks--;

        if (_stackDecayTimer > 0)
        {
            if (!IsBlocking)
                _stackDecayTimer--;
            if (_stackDecayTimer == 0)
                BlockComboStacks = 0;
        }
    }

    public override void PostUpdate()
    {
        if (_hasPendingPush)
        {
            Player.velocity.X = _pendingPushVel.X;
            Player.velocity.Y = MathF.Min(Player.velocity.Y, _pendingPushVel.Y);
            _hasPendingPush = false;
        }

        // Замедление 60% работает также и в воздухе/полёте (после 12-тикового окна самой отдачи отталкивания!)
        if (BlockSlowTicks > 0)
        {
            if (_pushbackGraceTicks <= 0)
            {
                const float maxAirSlowX = 4.4f;
                if (MathF.Abs(Player.velocity.X) > maxAirSlowX)
                    Player.velocity.X = MathHelper.Lerp(Player.velocity.X, MathF.Sign(Player.velocity.X) * maxAirSlowX, 0.28f);
                if (Player.velocity.Y < -5.2f)
                    Player.velocity.Y = MathHelper.Lerp(Player.velocity.Y, -5.2f, 0.22f);
            }

            if (!Main.dedServ && Main.GameUpdateCount % 6 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.TectonicRockChunkParticle,
                    Player.Bottom + new Vector2(Main.rand.NextFloat(-12f, 12f), -3f),
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.6f, -0.3f)),
                    scaleMult: 0.65f,
                    lifetimeOverride: 14
                );
            }
        }

        if (DisarmTicks > 0 && !Main.dedServ && Main.GameUpdateCount % 8 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.TectonicAmberEmberParticle,
                Player.MountedCenter + Main.rand.NextVector2Circular(16f, 18f),
                new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-2.4f, -0.6f)),
                scaleMult: 0.72f,
                lifetimeOverride: 14
            );
        }

        int itemType = ModContent.ItemType<TectonicMonolith>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding || DisarmTicks > 0)
            return;

        if (IsBlocking)
            PollDirectBlockProjectiles();

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<TectonicComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<TectonicBlockHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<TectonicQuakeSlamHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 1.9f) * 0.02f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.82f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.64f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        BlockComboStacks = 0;
        QuakeSlamCooldown = 0;
        DisarmTicks = 0;
        BlockSlowTicks = 0;
        _stackDecayTimer = 0;
        _blockActiveTicks = 0;
        _blockHitLockout = 0;
        _slamNoContactTicks = 0;
        _pushbackGraceTicks = 0;
        _hasPendingPush = false;
        _activePoseTicks = 0;
        _lastHostileProjTick = 0;
        _lastThreatPos = Vector2.Zero;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует двуручный меч Tectonic Monolith строго в слое Between(Torso, ArmOverItem),
/// чтобы передняя рука персонажа всегда лежала ПОВЕРХ рукояти (и скрывает меч во время обезоруживания)!
/// </summary>
public sealed class TectonicMonolithDrawLayer : PlayerDrawLayer
{
    private static readonly Color MagmaAmber = new(255, 148, 28);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<TectonicMonolith>())
            return false;

        return !p.GetModPlayer<TectonicMonolithPlayer>().IsDisarmed;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var tp = p.GetModPlayer<TectonicMonolithPlayer>();
        int itemType = ModContent.ItemType<TectonicMonolith>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(TectonicMonolith.GlowAssetPath).Value;

        if (tp.HasActivePose)
        {
            Vector2 origA = new(65f, tp.SwordFlip ? (tex.Height - 192f) : 192f);
            SpriteEffects fxA = tp.SwordFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = tp.SwordHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, tp.SwordRot, origA, tp.SwordScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(MagmaAmber, tp.SwordGlow), tp.SwordRot, origA, tp.SwordScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 1.9f) * 0.02f;
        bool flip = p.direction < 0;
        float armRot = (-0.82f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.28f : -0.86f) + breath * p.direction;
        const float tipAng = -0.7927f;
        Vector2 orig = new(65f, flip ? (tex.Height - 192f) : 192f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.60f;
        float glowBoost = 1.45f + tp.BlockComboStacks * 0.22f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(MagmaAmber, glowBoost), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// Индикатор комбо-стаков блокирования (0..5), КД Tectonic Quake (20с) и статуса Обезоруживания (4с)!
/// </summary>
public sealed class TectonicMonolithHudOverlay : ModSystem
{
    private static readonly Color BasaltDark = new(24, 18, 14);
    private static readonly Color MagmaAmber = new(255, 148, 28);
    private static readonly Color SolarCore = new(255, 240, 174);
    private static readonly Color DangerRed = new(255, 76, 56);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead)
            return;

        var tp = p.GetModPlayer<TectonicMonolithPlayer>();
        bool holding = p.HeldItem.type == ModContent.ItemType<TectonicMonolith>();
        if (!tp.IsDisarmed && !holding)
            return;
        if (!tp.IsDisarmed && !tp.IsBlocking && tp.BlockComboStacks <= 0 && tp.QuakeSlamCooldown <= 0)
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
        float nextY = 32f;

        if (tp.IsDisarmed)
        {
            float frac = tp.DisarmTicks / (float)TectonicMonolithPlayer.GuardOverloadDisarmTicks;
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, 18f), frac,
                widthPx: 76f, darkColor: BasaltDark, fillColor: DangerRed, coreColor: SolarCore
            );

            string label = $"DISARMED {tp.DisarmTicks / 60f:0.0}s";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.72f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, DangerRed, 0f, orig, 0.72f, SpriteEffects.None, 0f);
            nextY += 16f;
        }
        else if (tp.IsBlocking || tp.BlockComboStacks > 0)
        {
            float fill = tp.BlockComboStacks / (float)TectonicMonolithPlayer.MaxBlockComboStacks;
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, 18f), fill,
                widthPx: 74f, darkColor: BasaltDark,
                fillColor: tp.BlockComboStacks >= 5 ? DangerRed : MagmaAmber,
                coreColor: SolarCore
            );

            int drPct = (int)MathF.Round(tp.CurrentProjectileDR * 100f);
            string label;
            if (tp.IsBlocking)
            {
                if (tp.BlockComboStacks >= 5)
                    label = tp.CanUseQuakeSlam ? "GUARD 5/5 MAX! [LMB: QUAKE] (6TH = BREAK!)" : "GUARD 5/5 MAX! (6TH = BREAK!)";
                else
                    label = tp.CanUseQuakeSlam ? $"GUARD {tp.BlockComboStacks}/5 (-{drPct}%) • [LMB: QUAKE]" : $"GUARD {tp.BlockComboStacks}/5 (-{drPct}%)";
            }
            else
            {
                label = tp.BlockComboStacks >= 5 ? "GUARD 5/5 MAX! (6TH = BREAK!)" : $"GUARD STACKS {tp.BlockComboStacks}/5";
            }

            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.65f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, tp.BlockComboStacks >= 5 ? DangerRed : MagmaAmber, 0f, orig, 0.65f, SpriteEffects.None, 0f);
            nextY += 15f;
        }

        if (holding && tp.QuakeSlamCooldown > 0)
        {
            if (!tp.IsDisarmed && !tp.IsBlocking && tp.BlockComboStacks <= 0)
            {
                float cdFrac = 1f - Math.Clamp(tp.QuakeSlamCooldown / (float)TectonicMonolithPlayer.QuakeSlamCooldownTicks, 0f, 1f);
                EffectDrawing.DrawMeleeChargeBar(
                    sb, p.Bottom + new Vector2(0f, 18f), cdFrac,
                    widthPx: 64f, darkColor: BasaltDark, fillColor: new Color(148, 102, 54), coreColor: MagmaAmber
                );
            }

            string cdTxt = $"QUAKE CD {tp.QuakeSlamCooldown / 60f:0.0}s";
            Vector2 orig = font.MeasureString(cdTxt) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, cdTxt, txtPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.60f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdTxt, txtPos, new Color(218, 174, 118), 0f, orig, 0.60f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Tectonic Monolith — Тир 6 #3 (Post-Golem, MeleeDamage, монументальный двуручный меч ящеров).
/// </summary>
public sealed class TectonicMonolith : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/TectonicMonolith/TectonicMonolith";
    public const string GlowAssetPath = "helluvia01/Content/Assets/TectonicMonolith/TectonicMonolith_Glow";
    public const string BoulderAssetPath = "helluvia01/Content/Assets/TectonicMonolith/TectonicBoulderDebris";
    public const string BoulderGlowPath = "helluvia01/Content/Assets/TectonicMonolith/TectonicBoulderDebris_Glow";

    private static readonly Color MagmaAmber = new(255, 148, 28);
    private static readonly Color EarthBronze = new(168, 122, 66);
    private static readonly Color SolarCore = new(255, 240, 174);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<TectonicComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: MagmaAmber,
            SecondaryColor: EarthBronze,
            Intensity: 2.65f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.50f,
            PulseSpeed: 4.8f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.05f, 0.62f, 0.16f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 18, silver: 20),
        Damage = 235,
        Crit = 16,
        Knockback = 9.5f,
        UseTicks = 20,
        AutoReuse = true,

        // Точная геометрия 256x256 TectonicMonolith (Вариант 1)
        Grip = new Vector2(65f, 192f),
        TipAngle = -0.7927f,
        Length = 261f,
        Scale = 0.62f,
        HitBox = 44f,

        BladeLight = new Vector3(1.05f, 0.62f, 0.16f),
        SheenColor = MagmaAmber,
        SwingSound = SoundID.Item71 with { Pitch = -0.34f, PitchVariance = 0.10f, Volume = 0.94f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: MagmaAmber,
            DarkColor: new Color(24, 18, 12),
            HighlightColor: SolarCore,
            AuraColor: EarthBronze,
            OutlineColor: new Color(10, 8, 6),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.66f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 555f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — 6-Step Multi-Plane 360° Greatsword Combo + 2.5D Seismic Crescents", MagmaAmber),
                TooltipEntry.Text("Cycles [c/FFF0AE:2x Horizontal 360° -> 2x Diagonal 360° -> 2x Vertical 360°], striking far past the blade\nand launching flying [c/FF941C:2.5D earthen-amber crescents] aligned to each swing's exact plane."),

                TooltipEntry.Ability("RMB (Hold) — Tectonic Guard (-40% -> -80% Proj Dmg) -> LMB Quake Slam (20s CD)", SolarCore),
                TooltipEntry.Text("Hold [c/FFF0AE:RMB] to guard: reduces projectile damage by [c/FF941C:40% + 10%/stack] (up to 5x), shoving you back and slowing [c/FF941C:60% for 2s].\nBlocking a [c/FF4C38:6th projectile at 5/5] shatters guard: deals [c/FF4C38:+30% extra damage] and [c/FF4C38:disarms you for 4s]!"),
                TooltipEntry.Bullet("[c/FFF0AE:Tectonic Quake (RMB + LMB • 20s CD):] Consumes all Guard stacks to unleash a massive earthen slam (size & damage scale directly with stacks) hurling boulders!"),

                TooltipEntry.Quote(
                    "«Carved from the temple's cornerstone—it does not parry the storm, it outlasts it.»"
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
        if (player.GetModPlayer<TectonicMonolithPlayer>().IsDisarmed)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<TectonicQuakeSlamHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<TectonicBlockHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return true;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<TectonicComboHoldout>()] > 0)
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
            int comboType = ModContent.ProjectileType<TectonicComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboType)
                    p.Kill();
            }

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<TectonicBlockHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(14, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: duration,
            comboWindowTicks: 54
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<TectonicComboHoldout>(),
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
            .AddIngredient(ItemID.BeetleHusk, 12)
            .AddIngredient(ItemID.LihzahrdBrick, 35)
            .AddIngredient(ItemID.LunarTabletFragment, 12);

        int calMat = MeleeCrossMod.CalamityItem("ScoriaBar", "CoreofCinder");
        int thorMat = MeleeCrossMod.ThoriumItem("MoltenResidue", "SolarFragment");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.Obsidian, 25);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

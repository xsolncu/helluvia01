#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class FalseProphetGraceBuff : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Regeneration;

        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
            Main.debuff[Type] = false;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            player.lifeRegen += FalseProphetsGospelPerk.RegenLifeRegenBonus;
        }
    }

    public sealed class FalseProphetsGospelPlayer : ModPlayer
    {
        private int _wardStacks;
        private int _wardTimerTicks;

        public int WardStacks => _wardStacks;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(FalseProphetsGospelPerk)) > 0;

        public override void ResetEffects()
        {
            if (_wardTimerTicks > 0)
            {
                _wardTimerTicks--;
                if (_wardTimerTicks == 0)
                    _wardStacks = 0;
            }

            if (!HasPerk)
            {
                _wardStacks = 0;
                _wardTimerTicks = 0;
            }
        }

        public override void PostUpdate()
        {
            if (!HasPerk || _wardStacks <= 0 || Main.dedServ)
                return;

            // Лёгкие орбитальные искры вокруг игрока по числу активных стаков защиты
            if (Main.GameUpdateCount % 8 == 0)
            {
                float baseAngle = Main.GlobalTimeWrappedHourly * 3.2f;
                for (int s = 0; s < _wardStacks; s++)
                {
                    float ang = baseAngle + MathHelper.TwoPi * s / _wardStacks;
                    Vector2 pos = Player.MountedCenter + ang.ToRotationVector2() * 34f;
                    ParticleSystem.Spawn(
                        ParticlePresets.CrimsonStar,
                        pos,
                        Player.velocity * 0.35f,
                        scaleMult: 0.78f,
                        lifetimeOverride: 10
                    );
                }
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (!HasPerk)
                return;

            if (!modifiers.DamageSource.TryGetCausingEntity(out Entity? causingEntity) || causingEntity is not Projectile proj)
                return;

            FalseProphetsGospelGlobalProjectile gp = proj.GetGlobalProjectile<FalseProphetsGospelGlobalProjectile>();

            if (gp.IsPhantom)
            {
                // Защита от летального 1 HP урона при поглощении фантома
                if (FalseProphetsGospelPerk.PreventLethalChipDamage && Player.statLife <= FalseProphetsGospelPerk.PhantomChipDamage)
                    Player.statLife = FalseProphetsGospelPerk.PhantomChipDamage + 1;

                // Сводим урон к 1 HP, чтобы честно сработали i-frames и все on-hit пассивки
                modifiers.FinalDamage *= 0f;
                modifiers.FinalDamage.Flat = FalseProphetsGospelPerk.PhantomChipDamage;
                modifiers.Knockback *= 0f;
                modifiers.DisableSound();
            }
            else if (_wardStacks > 0)
            {
                // Снижаем урон от настоящего снаряда на 25% за стак (до 75%)
                float dr = Math.Clamp(
                    _wardStacks * FalseProphetsGospelPerk.DamageReductionPerStack,
                    0f,
                    FalseProphetsGospelPerk.MaxTotalDamageReduction
                );
                modifiers.FinalDamage *= (1f - dr);
            }
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            if (!HasPerk)
                return;

            if (!info.DamageSource.TryGetCausingEntity(out Entity? causingEntity) || causingEntity is not Projectile proj)
                return;

            FalseProphetsGospelGlobalProjectile gp = proj.GetGlobalProjectile<FalseProphetsGospelGlobalProjectile>();

            if (gp.IsPhantom)
            {
                AbsorbPhantomProjectile(proj);
            }
            else
            {
                DetonateOnRealProjectile(proj, info, gp.OwnerBossIndex);
            }
        }

        private void AbsorbPhantomProjectile(Projectile phantom)
        {
            phantom.active = false;
            phantom.netUpdate = true;

            _wardStacks = Math.Min(FalseProphetsGospelPerk.MaxWardStacks, _wardStacks + 1);
            _wardTimerTicks = FalseProphetsGospelPerk.WardDurationTicks;
            Player.AddBuff(ModContent.BuffType<FalseProphetGraceBuff>(), FalseProphetsGospelPerk.RegenDurationTicks);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.72f }, Player.Center);
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonStar,
                    Player.MountedCenter,
                    count: 8,
                    minSpeed: 3f,
                    maxSpeed: 9f,
                    minScale: 0.85f,
                    maxScale: 1.25f
                );
            }
        }

        private void DetonateOnRealProjectile(Projectile realProj, Player.HurtInfo info, int ownerBossIndex)
        {
            int stacks = _wardStacks;
            if (FalseProphetsGospelPerk.RequireWardStackForExplosion && stacks <= 0)
                return;

            int effectiveStacks = Math.Max(1, stacks);

            if (FalseProphetsGospelPerk.ConsumeAllStacksOnExplosion)
            {
                _wardStacks = 0;
                _wardTimerTicks = 0;
            }

            // Базовый урон снаряда (до срезки нашей защитой)
            int baseProjDamage = Math.Max(1, Math.Max(info.SourceDamage, realProj.damage * 2));

            int aoeDamage = Math.Max(1, (int)MathF.Round(
                baseProjDamage
                * FalseProphetsGospelPerk.AoEDamageMultiplier
                * (FalseProphetsGospelPerk.ScaleAoEDamageByStacks ? effectiveStacks : 1)
            ));

            int bossDirectDamage = Math.Max(1, (int)MathF.Round(
                baseProjDamage
                * FalseProphetsGospelPerk.BossDirectDamageMultiplier
                * (FalseProphetsGospelPerk.ScaleBossDamageByStacks ? effectiveStacks : 1)
            ));

            if (Player.whoAmI == Main.myPlayer)
            {
                int projIdx = Projectile.NewProjectile(
                    Player.GetSource_Misc("helluvia01:FalseProphetRetribution"),
                    Player.MountedCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<FalseProphetRetributionProj>(),
                    aoeDamage,
                    8f,
                    Player.whoAmI,
                    ai0: ownerBossIndex,
                    ai1: bossDirectDamage
                );

                if (projIdx >= 0 && projIdx < Main.maxProjectiles)
                    Main.projectile[projIdx].localAI[0] = effectiveStacks;
            }

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            {
                ScreenPostProcessSystem.TriggerImpactFrame(
                    Player.MountedCenter,
                    ticks: FalseProphetsGospelPerk.ExplosionImpactFrameTicks,
                    withDesaturate: true
                );
                ScreenPostProcessSystem.TriggerFisheye(
                    Player.MountedCenter,
                    strength: FalseProphetsGospelPerk.ExplosionFisheyeStrength,
                    radius: 1.15f,
                    decay: 0.08f
                );
                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    Player.MountedCenter,
                    strength: FalseProphetsGospelPerk.ExplosionWorldWarpStrength,
                    powerScale: 0.28f,
                    maxRadius: 0.85f,
                    chroma: 0.45f,
                    rise: 0.65f,
                    fall: 0.08f
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: new Color(245, 24, 58),
                    peakAlpha: FalseProphetsGospelPerk.ExplosionFlashAlpha,
                    fadeInTicks: 1,
                    fadeOutTicks: 22,
                    worldCenter: Player.MountedCenter
                );

                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.95f }, Player.Center);
                SoundEngine.PlaySound(SoundID.NPCDeath59 with { Pitch = 0.15f, Volume = 0.85f }, Player.Center);
            }
        }
    }

    public sealed class FalseProphetsGospelBossTracker : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        public int ShotCounter;
        public int NextPhantomThreshold = FalseProphetsGospelPerk.SpawnEveryNthMin;
    }

    public sealed class FalseProphetsGospelGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        private static bool _isSpawningPhantom;

        public bool IsPhantom;
        public int OwnerBossIndex = -1;

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (_isSpawningPhantom || Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (!projectile.hostile || projectile.friendly || projectile.damage <= 0)
                return;

            if (source is not EntitySource_Parent { Entity: NPC parentNpc } || !parentNpc.active)
                return;

            // Определяем корневого босса (работает и для обычных боссов, и для сегментированных червей)
            int bossIdx = parentNpc.realLife >= 0 ? parentNpc.realLife : parentNpc.whoAmI;
            if (bossIdx < 0 || bossIdx >= Main.maxNPCs)
                return;

            NPC rootBoss = Main.npc[bossIdx];
            if (!rootBoss.active || !rootBoss.boss)
                return;

            OwnerBossIndex = bossIdx;

            // Проверяем, есть ли рядом хотя бы один игрок с активным пактом False Prophet's Gospel
            if (!AnyPlayerWithPerkNear(rootBoss.Center, 4800f))
                return;

            // Фильтр от неподвижных лучей и огромных аур
            float minSpeedSq = FalseProphetsGospelPerk.MinVelocityToClone * FalseProphetsGospelPerk.MinVelocityToClone;
            if (projectile.velocity.LengthSquared() < minSpeedSq)
                return;

            if (projectile.width > FalseProphetsGospelPerk.MaxHitboxSizeToClone
                || projectile.height > FalseProphetsGospelPerk.MaxHitboxSizeToClone)
                return;

            FalseProphetsGospelBossTracker tracker = rootBoss.GetGlobalNPC<FalseProphetsGospelBossTracker>();
            tracker.ShotCounter++;

            if (tracker.ShotCounter < tracker.NextPhantomThreshold)
                return;

            tracker.ShotCounter = 0;
            tracker.NextPhantomThreshold = Main.rand.Next(
                FalseProphetsGospelPerk.SpawnEveryNthMin,
                FalseProphetsGospelPerk.SpawnEveryNthMax + 1
            );

            SpawnPhantomDuplicate(projectile, bossIdx);
        }

        private static void SpawnPhantomDuplicate(Projectile original, int bossIdx)
        {
            float sign = Main.rand.NextBool() ? 1f : -1f;
            float angleOffset = MathHelper.ToRadians(
                Main.rand.NextFloat(FalseProphetsGospelPerk.OffsetAngleMinDeg, FalseProphetsGospelPerk.OffsetAngleMaxDeg)
            ) * sign;

            Vector2 dir = original.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 perp = dir.RotatedBy(MathHelper.PiOver2) * sign;
            float perpDist = Main.rand.NextFloat(FalseProphetsGospelPerk.OffsetPerpMinPx, FalseProphetsGospelPerk.OffsetPerpMaxPx);

            Vector2 spawnPos = original.Center + perp * perpDist;
            Vector2 spawnVel = original.velocity.RotatedBy(angleOffset) * FalseProphetsGospelPerk.PhantomSpeedMultiplier;

            _isSpawningPhantom = true;
            try
            {
                int cloneIdx = Projectile.NewProjectile(
                    new EntitySource_Misc("helluvia01:FalseProphetPhantom"),
                    spawnPos,
                    spawnVel,
                    original.type,
                    original.damage,
                    original.knockBack,
                    Main.myPlayer,
                    original.ai[0],
                    original.ai[1],
                    original.ai[2]
                );

                if (cloneIdx >= 0 && cloneIdx < Main.maxProjectiles)
                {
                    Projectile clone = Main.projectile[cloneIdx];
                    clone.scale = original.scale;
                    clone.alpha = original.alpha;
                    clone.rotation = original.rotation;
                    clone.timeLeft = original.timeLeft;

                    FalseProphetsGospelGlobalProjectile cloneGp = clone.GetGlobalProjectile<FalseProphetsGospelGlobalProjectile>();
                    cloneGp.IsPhantom = true;
                    cloneGp.OwnerBossIndex = bossIdx;

                    if (Main.netMode == NetmodeID.Server)
                        clone.netUpdate = true;
                }
            }
            finally
            {
                _isSpawningPhantom = false;
            }
        }

        private static bool AnyPlayerWithPerkNear(Vector2 pos, float maxDist)
        {
            float maxDistSq = maxDist * maxDist;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p.active && !p.dead
                    && Vector2.DistanceSquared(p.Center, pos) <= maxDistSq
                    && p.TryGetModPlayer(out FalseProphetsGospelPlayer fp)
                    && fp.HasPerk)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
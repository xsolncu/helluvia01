#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Projectiles;


namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class DiabolicalMirrorGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        private bool _processed;
        private bool _isFriendlyReflection;
        private bool _isHostileReflection;
        private float _homingStrength;
        private float _bossBonusMult;
        private float _warpOnHit;
        private float _targetSpeed;

        private const string MirrorCloneContext = "DiabolicalMirrorClone";

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (_processed)
                return;
            _processed = true;

            if (source is EntitySource_Misc { Context: MirrorCloneContext })
                return;

            // Исключаем только неподвижные лучи/взрывы нулевой скорости (0.05f вместо 1.5f, чтобы ловить разгоняющиеся слэши)
            if (projectile.velocity.LengthSquared() < 0.05f)
                return;

            if (projectile.friendly && !projectile.hostile)
            {
                TryMirrorFriendlyProjectile(projectile);
                return;
            }

            if (projectile.hostile)
            {
                TryMirrorHostileProjectile(projectile);
            }
        }
        public void MarkAsHostileMirrorClone()
        {
            _processed = true;
            _isHostileReflection = true;
        }

        private static void TryMirrorFriendlyProjectile(Projectile projectile)
        {
            if (projectile.type == ProjectileID.FallingStar
                || projectile.npcProj
                || projectile.trap
                || Main.projPet[projectile.type]
                || ProjectileID.Sets.LightPet[projectile.type])
            {
                return;
            }
            if (projectile.damage <= 0)
                return;

            int owner = projectile.owner;
            if (owner < 0 || owner >= Main.maxPlayers || !Main.player[owner].active)
                return;

            Player player = Main.player[owner];
            if (!player.TryGetModPlayer(out PerkPlayer pp) || pp.ActiveMirrorProfile is not { } cfg)
                return;

            if (IsHeldWeapon(projectile, player))
                return;

            if (owner != Main.myPlayer)
                return;

            // Строим зеркальный веер: разводим клона на +15° от оси курсора и смещаем вбок на 28 px,
            // чтобы фантом никогда не накладывался пиксель-в-пиксель на оригинал
            Vector2 aimDir = (Main.MouseWorld - player.MountedCenter).SafeNormalize(projectile.velocity.SafeNormalize(Vector2.UnitX));
            Vector2 reflectedVel = ReflectAcrossAxis(projectile.velocity, aimDir);

            // Если выстрел шёл почти вдоль оси курсора, принудительно разводим траектории на 16 градусов
            float angleDiff = MathF.Abs(MathHelper.WrapAngle(reflectedVel.ToRotation() - projectile.velocity.ToRotation()));
            if (angleDiff < 0.22f)
                reflectedVel = projectile.velocity.RotatedBy(0.28f);

            reflectedVel *= cfg.FriendlyVelocityMult;

            Vector2 sideNormal = new(-aimDir.Y, aimDir.X);
            Vector2 relPos = projectile.Center - player.MountedCenter;
            Vector2 reflectedPos = player.MountedCenter + ReflectAcrossAxis(relPos, aimDir) + sideNormal * 26f;

            int dmg = Math.Max(1, (int)MathF.Round(projectile.damage * cfg.FriendlyReflectionDamageMult));
            var cloneSource = new EntitySource_Misc(MirrorCloneContext);

            int idx = Projectile.NewProjectile(
                cloneSource,
                reflectedPos,
                reflectedVel,
                projectile.type,
                dmg,
                projectile.knockBack * 0.85f,
                owner,
                projectile.ai[0],
                projectile.ai[1],
                projectile.ai[2]
            );

            if (idx >= 0 && idx < Main.maxProjectiles)
            {
                Projectile clone = Main.projectile[idx];
                clone.rotation = reflectedVel.ToRotation();
                clone.timeLeft = Math.Max(clone.timeLeft, projectile.timeLeft);
                clone.netUpdate = true;

                var g = clone.GetGlobalProjectile<DiabolicalMirrorGlobalProjectile>();
                g._processed = true;
                g._isFriendlyReflection = true;
                g._homingStrength = cfg.FriendlyHomingStrength;
                g._bossBonusMult = cfg.BossAndAffixBonusDamageMult;
                g._warpOnHit = cfg.WarpStrengthPerHit;
                g._targetSpeed = reflectedVel.Length();
            }
        }

       private static void TryMirrorHostileProjectile(Projectile projectile)
        {
            // Не создаём порталы от самих порталов
            if (projectile.type == ModContent.ProjectileType<XaephMirrorRiftProj>())
                return;

            Player? targetPlayer = null;
            DiabolicalMirrorProfile? activeCfg = null;
            float bestDistSq = 1800f * 1800f;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                if (p.TryGetModPlayer(out PerkPlayer pp) && pp.ActiveMirrorProfile is { MirrorHostileProjectiles: true } cfg)
                {
                    float d = Vector2.DistanceSquared(p.Center, projectile.Center);
                    if (d < bestDistSq)
                    {
                        bestDistSq = d;
                        targetPlayer = p;
                        activeCfg = cfg;
                    }
                }
            }

            if (targetPlayer == null || activeCfg == null)
                return;

            if (Main.rand.NextFloat() > activeCfg.HostileMirrorChance)
                return;

            Vector2 offsetFromPlayer = projectile.Center - targetPlayer.Center;
            if (offsetFromPlayer.LengthSquared() < 420f * 420f)
                offsetFromPlayer = offsetFromPlayer.SafeNormalize(Vector2.UnitX) * 420f;

            Vector2 mirroredPos = targetPlayer.Center - offsetFromPlayer;
            Vector2 mirroredVel = -projectile.velocity * 0.90f;

            int dmg = Math.Max(1, (int)MathF.Round(projectile.damage * activeCfg.HostileMirrorDamageMult));
            var riftSource = new EntitySource_Misc(MirrorCloneContext);

            int idx = Projectile.NewProjectile(
                riftSource,
                mirroredPos,
                Vector2.Zero,
                ModContent.ProjectileType<XaephMirrorRiftProj>(),
                dmg,
                projectile.knockBack,
                projectile.owner,
                ai0: projectile.type,
                ai1: mirroredVel.ToRotation(),
                ai2: mirroredVel.Length()
            );

            if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is XaephMirrorRiftProj rift)
            {
                rift.OrigAi0 = projectile.ai[0];
                rift.OrigAi1 = projectile.ai[1];
                rift.OrigAi2 = projectile.ai[2];
                rift.OrigKnockBack = projectile.knockBack;
                rift.OrigOwner = projectile.owner;
            }
        }

        public override void PostAI(Projectile projectile)
        {
            if (_isFriendlyReflection)
            {
                // Поддерживаем скорость снаряда, чтобы кастомные слэши и фантомы не затухали раньше времени
                float currentSpeed = projectile.velocity.Length();
                if (_targetSpeed > 1f && currentSpeed > 0.1f && currentSpeed < _targetSpeed * 0.92f)
                {
                    projectile.velocity = Vector2.Normalize(projectile.velocity) * MathHelper.Lerp(currentSpeed, _targetSpeed, 0.25f);
                }

                // Мягкое донаведение без потери модуля скорости
                if (_homingStrength > 0f && projectile.velocity.LengthSquared() > 1f)
                {
                    NPC? target = FindClosestTarget(projectile.Center, 780f);
                    if (target != null)
                    {
                        float speed = projectile.velocity.Length();
                        Vector2 desiredDir = (target.Center - projectile.Center).SafeNormalize(Vector2.UnitX);
                        Vector2 newDir = Vector2.Lerp(Vector2.Normalize(projectile.velocity), desiredDir, _homingStrength).SafeNormalize(Vector2.UnitX);
                        projectile.velocity = newDir * speed;
                        projectile.rotation = projectile.velocity.ToRotation();
                    }
                }

                if (!Main.dedServ && Main.rand.NextBool(2))
                {
                    ParticleSystem.Spawn(
                        ParticlePresets.AbyssAsh,
                        projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                        -projectile.velocity * 0.12f,
                        scaleMult: 0.85f,
                        lifetimeOverride: 14
                    );
                }
            }
            else if (_isHostileReflection && !Main.dedServ && Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(projectile.Center, DustID.CrimsonTorch, Vector2.Zero, 100, default, 1.15f);
                d.noGravity = true;
            }
        }

        public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (!_isFriendlyReflection)
                return;

            if (target.boss || target.rarity > 0)
                modifiers.FinalDamage *= (1f + _bossBonusMult);
        }

        public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!_isFriendlyReflection || Main.dedServ || projectile.owner != Main.myPlayer)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: target.Center,
                strength: _warpOnHit,
                powerScale: 0.32f,
                maxRadius: 0.32f,
                rise: 0.50f,
                fall: 0.10f
            );
        }

        public override Color? GetAlpha(Projectile projectile, Color lightColor)
        {
            if (_isFriendlyReflection)
                return new Color(255, 70, 105, 175);

            if (_isHostileReflection)
                return new Color(220, 40, 80, 210);

            return null;
        }

        private static Vector2 ReflectAcrossAxis(Vector2 v, Vector2 unitAxis) =>
            2f * Vector2.Dot(v, unitAxis) * unitAxis - v;

        private static bool IsHeldWeapon(Projectile proj, Player player)
        {
            if (player.heldProj == proj.whoAmI)
                return true;

            if (proj.aiStyle is ProjAIStyleID.HeldProjectile
                or ProjAIStyleID.ShortSword
                or ProjAIStyleID.Whip
                or ProjAIStyleID.Yoyo)
            {
                return true;
            }

            // Отсекаем только удерживаемые в руках holdout/swing-прожектайлы, не трогая летящие копья и Crescent-слэши
            if (proj.ModProjectile != null)
            {
                string typeName = proj.ModProjectile.GetType().Name;
                if (typeName.Contains("Holdout", StringComparison.OrdinalIgnoreCase)
                    || typeName.Contains("Swing", StringComparison.OrdinalIgnoreCase)
                    || typeName.Contains("SlashHold", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static NPC? FindClosestTarget(Vector2 origin, float maxDist)
        {
            NPC? best = null;
            float bestSq = maxDist * maxDist;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.CanBeChasedBy())
                    continue;

                float dSq = Vector2.DistanceSquared(origin, npc.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = npc;
                }
            }

            return best;
        }
    }
}
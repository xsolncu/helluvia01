#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class CovenantOfNineLivesPlayer : ModPlayer
    {
        private int _lives = CovenantOfNineLivesPerk.MaxLives;
        private int _brokenRayMask; // Битовая маска (0..8) сломанных лучей звезды
        private int _outOfCombatTicks;
        private int _hitGraceTicks;
        private int _dotAccumTicks;
        private int _lastStandTicks;
        private float _starSpinAngle;

        // Состояние скрытых звёзд на боссе
        private bool _bossFightActive;
        private int _bossStarsSpawned;
        private int _bossStarSpawnTimer;
        private bool _hiddenStarActive;
        private Vector2 _hiddenStarWorldPos;
        private int _sonarSoundTimer;

        public int Lives => _lives;
        public int BrokenRayMask => _brokenRayMask;
        public int LastStandTicks => _lastStandTicks;
        public bool IsLastStandActive => _lives == 1 && _lastStandTicks > 0;
        public float StarSpinAngle => _starSpinAngle;

        public bool HiddenStarActive => _hiddenStarActive;
        public Vector2 HiddenStarWorldPos => _hiddenStarWorldPos;

        public int PerkStacks => Player.TryGetModPlayer(out PerkPlayer pp)
            ? pp.GetStacks(nameof(CovenantOfNineLivesPerk))
            : 0;

        public bool HasPerk => PerkStacks > 0;

        public override void OnRespawn()
        {
            RestoreFullNineLives(silent: true);
        }

        public override void ResetEffects()
        {
            if (!HasPerk)
            {
                RestoreFullNineLives(silent: true);
                return;
            }

            if (_hitGraceTicks > 0)
                _hitGraceTicks--;

            if (_lastStandTicks > 0)
                _lastStandTicks--;
        }

        public override void PostUpdateMiscEffects()
        {
            if (!HasPerk)
                return;

            // 1. Жёсткая фиксация 1 Max HP
            Player.statLifeMax2 = 1;
            if (Player.statLife > 1)
                Player.statLife = 1;

            // 2. Кривая статов: на 9-й жизни пиковые баффы, к 5-й жизни уходят в дебафф.
            // При входе в 1-ю жизнь на 9 секунд включаются полные баффы (Last Breath).
            int statTier = IsLastStandActive
                ? CovenantOfNineLivesPerk.MaxLives
                : Math.Clamp(_lives, 1, CovenantOfNineLivesPerk.MaxLives);

            float dmgBonus = CovenantOfNineLivesPerk.DamageBonusByLives[statTier];
            float critBonus = CovenantOfNineLivesPerk.CritBonusByLives[statTier];
            float spdBonus = CovenantOfNineLivesPerk.SpeedBonusByLives[statTier];

            Player.GetDamage(DamageClass.Generic) += dmgBonus;
            Player.GetCritChance(DamageClass.Generic) += critBonus;
            Player.GetAttackSpeed(DamageClass.Generic) += spdBonus;
            Player.moveSpeed += spdBonus;
            Player.maxRunSpeed *= (1f + spdBonus * 0.75f);
            Player.runAcceleration *= (1f + spdBonus * 0.75f);
        }

        public override void UpdateBadLifeRegen()
        {
            if (!HasPerk || Player.dead)
                return;

            // Защита от мгновенного тика смерти от DoT (огонь, проклятие, яд) при 1 Max HP:
            // вместо мгновенного убийства копим тики горения и снимаем 1 жизнь раз в 2.5 сек со всей визуальной сценой
            if (Player.lifeRegen < 0)
            {
                Player.lifeRegen = 0;
                Player.lifeRegenTime = 0;
                _dotAccumTicks++;
                if (_dotAccumTicks >= 150)
                {
                    _dotAccumTicks = 0;
                    LoseOneLife(Player.Center, Vector2.UnitY);
                }
            }
            else
            {
                _dotAccumTicks = Math.Max(0, _dotAccumTicks - 2);
            }
        }

        public override void PostUpdate()
        {
            if (!HasPerk || Player.dead || !Player.active)
                return;

            // Повторно страхуем 1 HP после всех аксессуаров/зелий других модов
            Player.statLifeMax2 = 1;
            if (Player.statLife > 1)
                Player.statLife = 1;

            // Скорость вращения звезды над головой ускоряется при потере жизней и в Последнем выдохе
            float urgency = 1f + (CovenantOfNineLivesPerk.MaxLives - _lives) * 0.22f + (IsLastStandActive ? 1.4f : 0f);
            _starSpinAngle += 0.022f * urgency;

            bool anyBoss = IsAnyBossActive();
            HandleBossStateTransitions(anyBoss);

            if (!anyBoss)
            {
                // 1. ВНЕ БОЯ И БЕЗ БОССА: каждые 9 секунд восстанавливаем 1 сломанный луч звезды
                if (_lives < CovenantOfNineLivesPerk.MaxLives)
                {
                    _outOfCombatTicks++;
                    if (_outOfCombatTicks >= CovenantOfNineLivesPerk.OutOfCombatRegenTicks)
                    {
                        _outOfCombatTicks = 0;
                        RestoreOneLife(fromHiddenStar: false);
                    }
                }
                else
                {
                    _outOfCombatTicks = 0;
                }
            }
            else
            {
                // 2. НА БОССЕ: спавним до 3 невидимых звёзд за экран (+200..500px) и ведём сонар
                _outOfCombatTicks = 0;
                UpdateBossHiddenStars();
            }
        }

        public override bool FreeDodge(Player.HurtInfo info)
        {
            if (!HasPerk || Player.dead)
                return false;

            if (_hitGraceTicks > 0)
                return true;

            if (_lives > 1)
            {
                Vector2 hitDir = new(info.HitDirection != 0 ? info.HitDirection : Player.direction, -0.25f);
                LoseOneLife(Player.MountedCenter, hitDir);
                return true;
            }

            // Осталась 1 последняя жизнь — удар убивает персонажа
            return false;
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
        {
            if (!HasPerk)
                return true;

            // Страховка: если какой-то источник обошёл FreeDodge при _lives > 1, тратим 1 жизнь вместо смерти
            if (_lives > 1)
            {
                Player.statLife = 1;
                LoseOneLife(Player.MountedCenter, new Vector2(hitDirection != 0 ? hitDirection : Player.direction, -0.25f));
                return false;
            }

            return true;
        }

        public void NotifyCombatActivity()
        {
            _outOfCombatTicks = 0;
        }

        private void LoseOneLife(Vector2 hitWorldPos, Vector2 hitDirection)
        {
            if (_lives <= 1)
                return;

            _lives--;
            _outOfCombatTicks = 0;
            _hitGraceTicks = CovenantOfNineLivesPerk.HurtIFrames;

            // Минимальные i-frames (22 тика)
            Player.immune = true;
            Player.immuneNoBlink = false;
            Player.immuneTime = CovenantOfNineLivesPerk.HurtIFrames;
            for (int i = 0; i < Player.hurtCooldowns.Length; i++)
                Player.hurtCooldowns[i] = CovenantOfNineLivesPerk.HurtIFrames;

            // Выбираем случайный ещё целый луч звезды (0..8) и отламываем его
            int brokenRayIndex = PickAndBreakIntactRay();

            // Зачищаем снаряды вплотную вокруг игрока, чтобы один плотный веер не снял все 9 жизней
            if (Main.myPlayer == Player.whoAmI)
            {
                float clearSq = CovenantOfNineLivesPerk.ProjectileClearRadiusOnHit * CovenantOfNineLivesPerk.ProjectileClearRadiusOnHit;
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile proj = Main.projectile[i];
                    if (proj.active && proj.hostile && !proj.friendly && proj.damage > 0
                        && Vector2.DistanceSquared(Player.Center, proj.Center) <= clearSq)
                    {
                        proj.Kill();
                    }
                }
            }

            // Вход в состояние последней жизни -> 9 секунд Последнего выдоха
            bool enteredLastStand = false;
            if (_lives == 1)
            {
                _lastStandTicks = CovenantOfNineLivesPerk.LastStandDurationTicks;
                enteredLastStand = true;
            }

            if (!Main.dedServ)
            {
                CovenantOfNineLivesVisualSystem.TriggerLifeShatterSequence(
                    Player,
                    hitWorldPos,
                    hitDirection,
                    brokenRayIndex,
                    _starSpinAngle,
                    _lives,
                    enteredLastStand
                );
            }
        }

        private void RestoreOneLife(bool fromHiddenStar)
        {
            if (_lives >= CovenantOfNineLivesPerk.MaxLives)
                return;

            _lives++;
            if (_lives > 1)
                _lastStandTicks = 0;

            int restoredRayIndex = PickAndRestoreBrokenRay();

            if (!Main.dedServ)
            {
                CovenantOfNineLivesVisualSystem.TriggerLifeRestoredEffects(
                    Player,
                    restoredRayIndex,
                    _lives,
                    fromHiddenStar
                );
            }
        }

        private void RestoreFullNineLives(bool silent)
        {
            _lives = CovenantOfNineLivesPerk.MaxLives;
            _brokenRayMask = 0;
            _outOfCombatTicks = 0;
            _hitGraceTicks = 0;
            _dotAccumTicks = 0;
            _lastStandTicks = 0;
            _hiddenStarActive = false;
            _bossStarsSpawned = 0;
            _bossStarSpawnTimer = 0;

            if (!silent && !Main.dedServ)
                CovenantOfNineLivesVisualSystem.TriggerLifeRestoredEffects(Player, -1, _lives, fromHiddenStar: false);
        }

        private int PickAndBreakIntactRay()
        {
            Span<int> intact = stackalloc int[CovenantOfNineLivesPerk.MaxLives];
            int count = 0;
            for (int i = 0; i < CovenantOfNineLivesPerk.MaxLives; i++)
            {
                if ((_brokenRayMask & (1 << i)) == 0)
                    intact[count++] = i;
            }

            if (count == 0)
                return 0;

            int chosen = intact[Main.rand.Next(count)];
            _brokenRayMask |= (1 << chosen);
            return chosen;
        }

        private int PickAndRestoreBrokenRay()
        {
            Span<int> broken = stackalloc int[CovenantOfNineLivesPerk.MaxLives];
            int count = 0;
            for (int i = 0; i < CovenantOfNineLivesPerk.MaxLives; i++)
            {
                if ((_brokenRayMask & (1 << i)) != 0)
                    broken[count++] = i;
            }

            if (count == 0)
                return -1;

            int chosen = broken[Main.rand.Next(count)];
            _brokenRayMask &= ~(1 << chosen);
            return chosen;
        }

        private static bool IsAnyBossActive()
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active && (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]))
                    return true;
            }
            return false;
        }

        private void HandleBossStateTransitions(bool anyBoss)
        {
            if (anyBoss && !_bossFightActive)
            {
                // Начало боссфайта: сбрасываем счётчик 3 звёзд на этот бой
                _bossFightActive = true;
                _bossStarsSpawned = 0;
                _bossStarSpawnTimer = 360;
                _hiddenStarActive = false;
            }
            else if (!anyBoss && _bossFightActive)
            {
                // Конец боссфайта (босс повержен или исчез)
                _bossFightActive = false;
                _hiddenStarActive = false;
                _bossStarsSpawned = 0;
            }
        }

        private void UpdateBossHiddenStars()
        {
            if (Main.myPlayer != Player.whoAmI)
                return;

            // Если звезда ещё не активна — проверяем, можно ли заспавнить новую (не больше 3 за бой и только при < 9 жизнях)
            if (!_hiddenStarActive)
            {
                if (_lives >= CovenantOfNineLivesPerk.MaxLives || _bossStarsSpawned >= CovenantOfNineLivesPerk.MaxBossStarsPerFight)
                    return;

                if (_bossStarSpawnTimer > 0)
                {
                    _bossStarSpawnTimer--;
                    return;
                }

                if (TrySpawnHiddenBossStar())
                {
                    _hiddenStarActive = true;
                    _bossStarsSpawned++;
                    _bossStarSpawnTimer = CovenantOfNineLivesPerk.BossStarRespawnDelayTicks;
                }
                else
                {
                    _bossStarSpawnTimer = 60;
                }
                return;
            }

            // Звезда активна: проверяем подбор и усиливающийся звук при приближении
            float dist = Vector2.Distance(Player.Center, _hiddenStarWorldPos);

            if (dist <= CovenantOfNineLivesPerk.BossStarPickupRadiusPx)
            {
                _hiddenStarActive = false;
                RestoreOneLife(fromHiddenStar: true);
                return;
            }

            // Если игрок улетел слишком далеко (> 2800 px), переспавним звезду ближе без траты лимита
            if (dist > 2800f)
            {
                _hiddenStarActive = false;
                _bossStarsSpawned = Math.Max(0, _bossStarsSpawned - 1);
                _bossStarSpawnTimer = 120;
                return;
            }

            if (!Main.dedServ && dist <= CovenantOfNineLivesPerk.BossStarSonarRadiusPx)
            {
                float proximity = 1f - Math.Clamp(dist / CovenantOfNineLivesPerk.BossStarSonarRadiusPx, 0f, 1f);
                // Чем ближе игрок, тем чаще (от 54 тиков до 14 тиков) и громче звучит резонанс звезды
                int interval = (int)MathHelper.Lerp(54f, 14f, proximity * proximity);

                _sonarSoundTimer++;
                if (_sonarSoundTimer >= interval)
                {
                    _sonarSoundTimer = 0;
                    SoundEngine.PlaySound(
                        SoundID.MaxMana with
                        {
                            Pitch = MathHelper.Lerp(-0.45f, 0.55f, proximity),
                            Volume = MathHelper.Lerp(0.18f, 0.85f, proximity)
                        },
                        _hiddenStarWorldPos
                    );
                }
            }
        }

        private bool TrySpawnHiddenBossStar()
        {
            float halfScreenW = Main.screenWidth * 0.5f;
            float halfScreenH = Main.screenHeight * 0.5f;

            for (int attempt = 0; attempt < 16; attempt++)
            {
                float extraOffset = Main.rand.NextFloat(
                    CovenantOfNineLivesPerk.BossStarMinOffscreenPx,
                    CovenantOfNineLivesPerk.BossStarMaxOffscreenPx
                );

                // Выбираем направление преимущественно по горизонтали/диагонали арены
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 dir = angle.ToRotationVector2();
                Vector2 offset = new(
                    dir.X * (halfScreenW + extraOffset),
                    dir.Y * (halfScreenH * 0.72f + extraOffset * 0.65f)
                );

                Vector2 candidate = Player.Center + offset;
                candidate.X = Math.Clamp(candidate.X, 640f, Main.maxTilesX * 16f - 640f);
                candidate.Y = Math.Clamp(candidate.Y, 640f, Main.maxTilesY * 16f - 640f);

                if (!Collision.SolidCollision(candidate - new Vector2(20f, 20f), 40, 40))
                {
                    _hiddenStarWorldPos = candidate;
                    _sonarSoundTimer = 0;
                    return true;
                }
            }

            return false;
        }
    }
}
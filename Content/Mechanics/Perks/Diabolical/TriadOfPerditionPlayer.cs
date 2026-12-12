#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TriadOfPerditionPlayer : ModPlayer
    {
        private int _completedRings;
        private float _activeRingProgress;
        private int _outOfCombatTicks;
        private int _cooldownTicks;
        private int _chargeHitIcdTicks;
        private int _guardGraceTicks;
        private float _flashPulse;

        public int CompletedRings => _completedRings;
        public float ActiveRingProgress => _activeRingProgress;
        public int CooldownTicks => _cooldownTicks;
        public bool IsOnCooldown => _cooldownTicks > 0;
        public float FlashPulse => _flashPulse;

        public bool IsSupernovaActive => TriadOfPerditionPerkVisualSystem.IsSupernovaActive;
        public Vector2 SupernovaEpicenter => TriadOfPerditionPerkVisualSystem.SupernovaEpicenter;
        public int SupernovaAge => TriadOfPerditionPerkVisualSystem.SupernovaAge;
        public int SupernovaMaxAge => TriadOfPerditionPerkVisualSystem.SupernovaMaxAge;
        public float SupernovaBlastRadius => TriadOfPerditionPerkVisualSystem.SupernovaBlastRadius;
        public float SupernovaPowerRatio => TriadOfPerditionPerkVisualSystem.SupernovaPowerRatio;

        public int PerkStacks => Player.TryGetModPlayer(out PerkPlayer pp)
            ? pp.GetStacks(nameof(TriadOfPerditionPerk))
            : 0;

        public bool HasPerk => PerkStacks > 0;

        public bool IsFullChargeReady =>
            HasPerk
            && _cooldownTicks <= 0
            && _completedRings >= TriadOfPerditionPerk.Tiers.Length;

        public float TotalFillRatio
        {
            get
            {
                int max = Math.Max(1, TriadOfPerditionPerk.Tiers.Length);
                return Math.Clamp((_completedRings + _activeRingProgress) / max, 0f, 1f);
            }
        }

        public override void ResetEffects()
        {
            if (!HasPerk)
            {
                _completedRings = 0;
                _activeRingProgress = 0f;
                _outOfCombatTicks = 0;
                _cooldownTicks = 0;
                _chargeHitIcdTicks = 0;
                _guardGraceTicks = 0;
                _flashPulse = 0f;
                TriadOfPerditionPerkVisualSystem.ResetSupernova();
            }
        }

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (!HasPerk || Player.dead || Player.CCed)
                return;

            if (TriadOfPerditionPerkVisualSystem.DetonateKeybind != null
                && TriadOfPerditionPerkVisualSystem.DetonateKeybind.JustPressed)
            {
                TryDetonateRings();
            }
        }

        public override void PostUpdate()
        {
            if (!HasPerk)
                return;

            int maxRings = TriadOfPerditionPerk.Tiers.Length;

            if (_cooldownTicks > 0)
                _cooldownTicks--;

            if (_chargeHitIcdTicks > 0)
                _chargeHitIcdTicks--;

            if (_guardGraceTicks > 0)
                _guardGraceTicks--;

            if (_flashPulse > 0f)
                _flashPulse = Math.Max(0f, _flashPulse - 0.055f);

            if (_completedRings < maxRings && _activeRingProgress > 0f)
            {
                _outOfCombatTicks++;
                int delayTicks = (int)(TriadOfPerditionPerk.DecayDelaySeconds * 60f);
                if (_outOfCombatTicks > delayTicks)
                {
                    _activeRingProgress = Math.Max(
                        0f,
                        _activeRingProgress - TriadOfPerditionPerk.DecayRatePerSecond / 60f
                    );
                }
            }

            if (TriadOfPerditionPerkVisualSystem.IsSupernovaActive)
                TriadOfPerditionPerkVisualSystem.StepSupernovaTimeline(Player);
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (!HasPerk)
                return;

            // Дебафф уязвимости: пока перк на перезарядке (6с / 12с / 28с), игрок получает +20% урона.
            // _guardGraceTicks защищает от двойного тика в тот же кадр, когда сработал Martyr's Ward.
            if (_cooldownTicks > 0 && _guardGraceTicks <= 0)
            {
                modifiers.FinalDamage *= TriadOfPerditionPerk.CooldownVulnerabilityMultiplier;
                return;
            }

            // При полном заряде (3/3 кольца) Martyr's Ward срезает 75% входящего урона
            if (TriadOfPerditionPerk.EnableFullChargeMartyrWard && IsFullChargeReady)
            {
                modifiers.FinalDamage *= (1f - TriadOfPerditionPerk.MartyrWardDamageReduction);
            }
        }

        public override bool FreeDodge(Player.HurtInfo info)
        {
            if (!HasPerk || !TriadOfPerditionPerk.EnableFullChargeMartyrWard || !IsFullChargeReady)
                return false;

            // Проверяем, является ли удар летальным с учётом уже применённого в ModifyHurt среза на 75%
            if (info.Damage >= Player.statLife)
            {
                ConsumeAllRingsWithCooldown(TriadOfPerditionPerk.CooldownAfterLethalSaveTicks);
                GrantExtendedInvulnerability(TriadOfPerditionPerk.LethalSaveIFrames);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 1.0f }, Player.Center);
                    CombatText.NewText(Player.Hitbox, new Color(255, 220, 95), "PERDITION DEFIED (28s CD)", dramatic: true);
                    TriadOfPerditionPerkVisualSystem.TriggerLethalSaveVisuals(Player);
                }

                return true;
            }

            return false;
        }

        public void HandlePlayerHurt(Player.HurtInfo info)
        {
            if (!HasPerk || info.Damage <= 0)
                return;

            // 1. Полный заряд (3/3): нелетальный удар поглощён на 75% -> даём неуязвимость,
            // сжигаем кольца БЕЗ принудительной детонации и уводим в КД на 12 секунд.
            if (TriadOfPerditionPerk.EnableFullChargeMartyrWard && IsFullChargeReady)
            {
                ConsumeAllRingsWithCooldown(TriadOfPerditionPerk.CooldownAfterDetonationOrGuardTicks);
                GrantExtendedInvulnerability(TriadOfPerditionPerk.MartyrWardIFrames);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.90f }, Player.Center);
                    CombatText.NewText(Player.Hitbox, new Color(255, 185, 85), "MARTYR WARD (12s CD)", dramatic: true);
                    TriadOfPerditionPerkVisualSystem.TriggerMartyrWardVisuals(Player);
                }

                return;
            }

            // 2. Неполный заряд: любой урон сбрасывает весь прогресс в 0.
            // Если уже было закрыто 2 кольца (шла зарядка 3-го круга), сбиваем кольца и вешаем КД 6 секунд.
            if (_completedRings > 0 || _activeRingProgress > 0f)
            {
                bool wasChargingThirdRing = _completedRings >= 2;
                _completedRings = 0;
                _activeRingProgress = 0f;
                _outOfCombatTicks = 0;
                _flashPulse = 0.65f;

                if (wasChargingThirdRing)
                {
                    _cooldownTicks = Math.Max(_cooldownTicks, TriadOfPerditionPerk.CooldownAfterHitOnTwoRingsTicks);
                    if (!Main.dedServ)
                    {
                        TriadOfPerditionPerkVisualSystem.TriggerRingsShatteredCooldownEffects(Player);
                        CombatText.NewText(Player.Hitbox, new Color(215, 24, 52), "RINGS SHATTERED (6s CD)", dramatic: true);
                    }
                }
                else
                {
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.25f, Volume = 0.65f }, Player.Center);
                        CombatText.NewText(Player.Hitbox, new Color(185, 32, 54), "CHARGE RESET", dramatic: false);
                    }
                }
            }
        }

        private void GrantExtendedInvulnerability(int frames)
        {
            _guardGraceTicks = 4;
            Player.immune = true;
            Player.immuneNoBlink = false;
            Player.immuneTime = Math.Max(Player.immuneTime, frames);

            for (int i = 0; i < Player.hurtCooldowns.Length; i++)
                Player.hurtCooldowns[i] = Math.Max(Player.hurtCooldowns[i], frames);
        }

        private void ConsumeAllRingsWithCooldown(int cooldownTicks)
        {
            _completedRings = 0;
            _activeRingProgress = 0f;
            _outOfCombatTicks = 0;
            _cooldownTicks = Math.Max(_cooldownTicks, cooldownTicks);
            _flashPulse = 1f;
        }

        public void RegisterDamageDealt(int damageDone, int stacks)
        {
            int maxRings = TriadOfPerditionPerk.Tiers.Length;

            _outOfCombatTicks = 0;
            if (_cooldownTicks > 0 || _completedRings >= maxRings || _chargeHitIcdTicks > 0)
                return;

            _chargeHitIcdTicks = TriadOfPerditionPerk.ChargeHitInternalCooldownTicks;

            Item held = Player.HeldItem;
            bool hasValidWeapon = held != null && !held.IsAir && held.damage > 0;

            // Реальный модифицированный урон оружия (учитывает аксессуары, броню и баффы)
            int effectiveWeaponDmg = hasValidWeapon
                ? Math.Max(1, Player.GetWeaponDamage(held))
                : 25;

            // Если оружие использует патроны/стрелы, добавляем запас на урон боеприпасов
            if (hasValidWeapon && held!.useAmmo != AmmoID.None)
                effectiveWeaponDmg += 12;

            float attackSpeed = hasValidWeapon
                ? Math.Max(0.25f, Player.GetTotalAttackSpeed(held!.DamageType))
                : 1f;

            float effectiveUseTime = hasValidWeapon
                ? Math.Clamp(held!.useTime / attackSpeed, 4f, 60f)
                : 15f;

            float attacksPerSecond = 60f / effectiveUseTime;
            float estimatedWeaponDps = effectiveWeaponDmg * attacksPerSecond;

            float threshold = Math.Max(
                TriadOfPerditionPerk.MinChargeDamagePerRing,
                estimatedWeaponDps * TriadOfPerditionPerk.BaseSecondsToChargeRing
            );

            // Бонус срабатывает только если разовый удар заметно сильнее обычного выстрела/взмаха этого оружия
            float heavyHitBaseline = effectiveWeaponDmg * TriadOfPerditionPerk.HeavyHitThresholdMultiplier;
            float singleHitBonus = 0f;
            if (damageDone > heavyHitBaseline)
            {
                float excessRatio = (damageDone - heavyHitBaseline) / Math.Max(1f, effectiveWeaponDmg);
                singleHitBonus = Math.Clamp(
                    MathF.Pow(excessRatio, TriadOfPerditionPerk.SingleHitBurstExponent)
                        * TriadOfPerditionPerk.SingleHitBurstScale,
                    0f,
                    TriadOfPerditionPerk.MaxSingleHitBurstBonus
                );
            }

            float stackMult = 1f + 0.12f * Math.Max(0, stacks - 1);
            float gain = (damageDone / threshold) * (1f + singleHitBonus) * stackMult;

            while (gain > 0f && _completedRings < maxRings)
            {
                float needed = 1f - _activeRingProgress;
                if (gain >= needed)
                {
                    gain = (gain - needed) * TriadOfPerditionPerk.OverchargeCarryRatio;
                    _completedRings++;
                    _activeRingProgress = 0f;
                    OnRingCompleted(_completedRings - 1);
                }
                else
                {
                    _activeRingProgress += gain;
                    gain = 0f;
                }
            }
        }

        private void OnRingCompleted(int tierIndex)
        {
            _flashPulse = 1f;

            // Жертва 9% текущего HP при активации каждого кольца (не смертельна, оставляет минимум 1 HP)
            if (Player.statLife > 1 && TriadOfPerditionPerk.BloodCostOnRingActivationRatio > 0f)
            {
                int bloodPrice = Math.Max(1, (int)MathF.Round(Player.statLife * TriadOfPerditionPerk.BloodCostOnRingActivationRatio));
                int actualLoss = Math.Min(Player.statLife - 1, bloodPrice);
                if (actualLoss > 0)
                {
                    Player.statLife -= actualLoss;
                    if (!Main.dedServ)
                        CombatText.NewText(Player.Hitbox, new Color(215, 20, 48), $"-{actualLoss}", dramatic: true);

                    if (Main.netMode == NetmodeID.MultiplayerClient && Main.myPlayer == Player.whoAmI)
                        NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
                }
            }

            if (Main.dedServ)
                return;

            TriadOfPerditionPerkVisualSystem.TriggerRingCompletedEffects(Player, tierIndex);
        }

        public bool TryDetonateRings()
        {
            var tiers = TriadOfPerditionPerk.Tiers;
            if (_cooldownTicks > 0 || _completedRings <= 0)
                return false;

            float effectiveRings = _completedRings + _activeRingProgress;
            float powerRatio = Math.Clamp(effectiveRings / tiers.Length, 0.35f, 1f);
            int highestTierIndex = Math.Clamp(_completedRings - 1, 0, tiers.Length - 1);
            OccultRingTier highestTier = tiers[highestTierIndex];
            bool fullThreeRings = _completedRings >= tiers.Length;

            float blastRadius = highestTier.RadiusPx * 1.45f;
            int baseWeaponDamage = Player.HeldItem != null && Player.HeldItem.damage > 0
                ? Player.GetWeaponDamage(Player.HeldItem)
                : 35;

            // Колоссальный урон, особенно при ультимативной 3-й фазе
            float mult = TriadOfPerditionPerk.DetonationDamageMultiplier
                * effectiveRings
                * (1f + 0.22f * Math.Max(0, PerkStacks - 1));

            if (fullThreeRings)
                mult *= TriadOfPerditionPerk.ThirdRingUltimateMultiplier;

            int baseBlastDamage = Math.Max(25, (int)MathF.Round(baseWeaponDamage * mult));

            // Нанесение урона по целям в радиусе взрыва с учётом сегментных боссов (Calamity / Infernum)
            if (Main.myPlayer == Player.whoAmI)
            {
                float radiusSq = blastRadius * blastRadius;
                List<NPC> targets = new();

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
                        continue;

                    if (Vector2.DistanceSquared(Player.Center, npc.Center) <= radiusSq)
                        targets.Add(npc);
                }

                // Сортируем от ближайших к эпицентру, чтобы ближайшие сегменты/цели получали полный урон
                Vector2 center = Player.Center;
                targets.Sort((a, b) =>
                    Vector2.DistanceSquared(center, a.Center).CompareTo(Vector2.DistanceSquared(center, b.Center)));

                Dictionary<int, int> groupHitCounts = new();

                for (int i = 0; i < targets.Count; i++)
                {
                    NPC npc = targets[i];
                    if (!npc.active || npc.life <= 0)
                        continue;

                    int groupKey = npc.realLife >= 0 ? npc.realLife : npc.whoAmI;
                    groupHitCounts.TryGetValue(groupKey, out int hitCount);
                    groupHitCounts[groupKey] = hitCount + 1;

                    float segmentScale = hitCount < TriadOfPerditionPerk.MaxFullDamageSegmentHits
                        ? 1.0f
                        : TriadOfPerditionPerk.ExtraSegmentFalloffMultiplier;

                    int finalHitDamage = Math.Max(1, (int)MathF.Round(baseBlastDamage * segmentScale));
                    int hitDir = npc.Center.X >= Player.Center.X ? 1 : -1;
                    bool crit = fullThreeRings || Main.rand.Next(100) < Player.GetTotalCritChance(DamageClass.Generic);

                    Player.ApplyDamageToNPC(
                        npc,
                        finalHitDamage,
                        TriadOfPerditionPerk.KnockbackForce,
                        hitDir,
                        crit: crit,
                        damageType: DamageClass.Generic,
                        damageVariation: true
                    );

                    // Пробитие 65% брони цели
                    int armorPen = (int)MathF.Round(npc.defense * TriadOfPerditionPerk.ArmorPenetrationFraction * segmentScale);
                    if (armorPen > 0 && npc.active && npc.life > 0)
                    {
                        int penBonus = Math.Max(1, armorPen / 2);
                        npc.SimpleStrikeNPC(penBonus, hitDir, crit: false, knockBack: 0f);
                    }
                }
            }

            // Запуск визуальной сцены Сверхновой (визуал в TriadOfPerditionPerkVisualSystem остаётся без изменений)
            TriadOfPerditionPerkVisualSystem.StartSupernovaDetonation(
                Player,
                Player.MountedCenter,
                blastRadius,
                powerRatio,
                fullThreeRings
            );

            // После детонации кольца сжигаются и уходят в КД на 12 секунд
            ConsumeAllRingsWithCooldown(TriadOfPerditionPerk.CooldownAfterDetonationOrGuardTicks);
            return true;
        }
    }
}
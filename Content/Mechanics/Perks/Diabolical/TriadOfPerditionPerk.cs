#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TriadOfPerditionPerk : PerkDefinition
    {
        // =====================================================================
        // НАСТРОЙКИ БАЛАНСА И ВИЗУАЛА
        // =====================================================================

        // Зарядка от нанесённого урона
        public const int MinChargeDamagePerRing = 450;
        public const float WeaponDamageChargeFactor = 26f;
        public const float OverchargeCarryRatio = 0.85f;
        public const float DecayDelaySeconds = 4.5f;
        public const float DecayRatePerSecond = 0.14f;

        // Детонация по хоткею (по умолчанию V)
        public const float MinPartialFirstRingToDetonate = 0.60f;
        public const int DetonationCooldownTicks = 240;
        public const float DetonationDamageMultiplier = 6.5f;
        public const float ThirdRingBonusMultiplier = 1.45f;
        public const float ArmorPenetrationFraction = 0.50f;
        public const float KnockbackForce = 14f;
        public const float BloodCostPerRingRatio = 0.07f;

        // Защитная реакция Martyr's Ward при полных 3/3 кольцах
        public const bool EnableFullChargeMartyrWard = true;
        public const float MartyrWardTriggerHpRatio = 0.25f;
        public const float MartyrWardDamageReduction = 0.65f;

        // Длительность кинематографичной детонации сверхновой (в тиках)
        public const int SupernovaTotalTicks = 64;
        public const float DetonateShakeStrength = 19f;
        public const int DetonateShakeFrames = 36;
        

        // Компактные, чистые концентрические кольца (165px -> 275px -> 395px)
        public static readonly OccultRingTier[] Tiers =
        {
            new(
                RadiusPx: 165f,
                DepthParallax: 0.26f, // Самый глубокий слой
                RotationSpeed: 0.42f,
                PerimeterGlyphCount: 6,
                GlyphScale: 0.68f,
                RadialRaysDiameter: 180f,
                RadialRaysIntensity: 0.34f,
                IncludePentagram: false,
                MinAlpha: 0.16f,
                MaxAlpha: 0.82f,
                DarkColor: new Color(16, 2, 6),
                PrimaryColor: new Color(220, 24, 56),
                CoreColor: new Color(255, 180, 190)
            ),
            new(
                RadiusPx: 275f,
                DepthParallax: 0.13f, // Средний слой глубины
                RotationSpeed: -0.28f,
                PerimeterGlyphCount: 8,
                GlyphScale: 0.78f,
                RadialRaysDiameter: 0f,
                RadialRaysIntensity: 0f,
                IncludePentagram: false,
                MinAlpha: 0.16f,
                MaxAlpha: 0.86f,
                DarkColor: new Color(22, 3, 8),
                PrimaryColor: new Color(242, 54, 42),
                CoreColor: new Color(255, 210, 165)
            ),
            new(
                RadiusPx: 395f,
                DepthParallax: 0.03f, // Ближе всего к плоскости камеры
                RotationSpeed: 0.18f,
                PerimeterGlyphCount: 12,
                GlyphScale: 0.88f,
                RadialRaysDiameter: 0f,
                RadialRaysIntensity: 0f,
                IncludePentagram: true,
                MinAlpha: 0.18f,
                MaxAlpha: 0.92f,
                DarkColor: new Color(28, 6, 8),
                PrimaryColor: new Color(255, 118, 42),
                CoreColor: new Color(255, 242, 205)
            )
        };

        // =====================================================================

        public override string DisplayName => "Triad of Perdition";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Dealing damage sequentially charges up to 3 concentric occult rings (165px, 275px, and 395px)",
            "Press [Detonate Occult Rings] (default V) to trigger a 3-stage supernova detonation that pierces 50% armor",
            "At 3/3 full rings, taking heavy damage triggers Martyr's Ward, shattering the outer ring to absorb 65% damage"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Charging rings distort the periphery with depth warp and subtle desaturation",
            "Detonating the rings exacts 7% of current life per ring"
        };

        public override string FlavorQuote => "\"Three choirs of ash—the first beneath your boots, the third behind your eyes.\"";

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                return ScreenDistortionProfile.None;

            float totalFill = tp.TotalFillRatio;
            if (totalFill <= 0.02f)
                return ScreenDistortionProfile.None;

            return new ScreenDistortionProfile(
                Desaturate: 0.14f * totalFill,
                FocusWarp: 0.10f * totalFill,
                BlindspotIntensity: 0.22f * totalFill,
                EdgeDepth: 0.36f * totalFill
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 38 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.42f, radius: 0.85f, decay: 0.12f);
        }

        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
        {
            if (damageDone <= 0 || target.CountsAsACritter || target.immortal)
                return;

            if (player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                tp.RegisterDamageDealt(damageDone, stacks);
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            if (player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                tp.TryTriggerMartyrWard(info);
        }
    }

    public sealed class TriadOfPerditionPlayer : ModPlayer
    {
        private struct SupernovaSequence
        {
            public bool Active;
            public Vector2 EpicenterWorld;
            public float BlastRadius;
            public float PowerRatio;
            public int Age;
            public int MaxAge;
            public int InvertPulsesLeft;
            public int NextInvertTick;
        }

        private int _completedRings;
        private float _activeRingProgress;
        private int _outOfCombatTicks;
        private int _cooldownTicks;
        private float _flashPulse;
        private SupernovaSequence _supernova;

        public int CompletedRings => _completedRings;
        public float ActiveRingProgress => _activeRingProgress;
        public int CooldownTicks => _cooldownTicks;
        public float FlashPulse => _flashPulse;

        public bool IsSupernovaActive => _supernova.Active;
        public Vector2 SupernovaEpicenter => _supernova.EpicenterWorld;
        public int SupernovaAge => _supernova.Age;
        public int SupernovaMaxAge => _supernova.MaxAge;
        public float SupernovaBlastRadius => _supernova.BlastRadius;
        public float SupernovaPowerRatio => _supernova.PowerRatio;

        public int PerkStacks => Player.TryGetModPlayer(out PerkPlayer pp)
            ? pp.GetStacks(nameof(TriadOfPerditionPerk))
            : 0;

        public bool HasPerk => PerkStacks > 0;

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
                _flashPulse = 0f;
                _supernova = default;
            }
        }

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (!HasPerk || Player.dead || Player.CCed)
                return;

            if (TriadOfPerditionSystem.DetonateKeybind != null && TriadOfPerditionSystem.DetonateKeybind.JustPressed)
                TryDetonateRings();
        }

        public override void PostUpdate()
        {
            if (!HasPerk)
                return;

            int maxRings = TriadOfPerditionPerk.Tiers.Length;

            if (_cooldownTicks > 0)
                _cooldownTicks--;

            if (_flashPulse > 0f)
                _flashPulse = Math.Max(0f, _flashPulse - 0.055f);

            if (_completedRings < maxRings && _activeRingProgress > 0f)
            {
                _outOfCombatTicks++;
                int delayTicks = (int)(TriadOfPerditionPerk.DecayDelaySeconds * 60f);
                if (_outOfCombatTicks > delayTicks)
                    _activeRingProgress = Math.Max(0f, _activeRingProgress - TriadOfPerditionPerk.DecayRatePerSecond / 60f);
            }

            if (_supernova.Active)
                StepSupernovaTimeline();
        }

        private void StepSupernovaTimeline()
        {
            _supernova.Age++;
            int age = _supernova.Age;
            float p = _supernova.PowerRatio;
            Vector2 epi = _supernova.EpicenterWorld;

            if (age >= _supernova.MaxAge)
            {
                _supernova.Active = false;
                return;
            }

            if (Main.dedServ || Main.myPlayer != Player.whoAmI)
                return;

            // =================================================================
            // 1. МОМЕНТ ВЗРЫВА (тики 1..11):
            // Буквальный ядерный Ч/Б строб + обратный фишай + edgeWarp в пол-экрана + агрессивный PixelSort
            // =================================================================
            if (age <= 11)
            {
                bool bwStrobeFlip = (age % 2) == 0;
                ScreenPostProcessSystem.TriggerNuclearBw(
                    epi,
                    strength: 1.0f,
                    contrast: 5.2f,
                    flashBoost: bwStrobeFlip ? 0.65f : 0.25f,
                    invert: false,
                    decay: 0.28f
                );

                // Обратный фишай (отрицательный strength = втягивание экрана внутрь)
                ScreenPostProcessSystem.TriggerFisheye(epi, strength: -1.35f * p, radius: 1.05f, decay: 0.14f);

                // EdgeWarp почти в пол-экрана (radius = 0.56f, высокая сила 2.35f)
                ScreenPostProcessSystem.TriggerEdgeDepth(epi, strength: 2.35f * p, radius: 0.56f, decay: 0.12f);

                // Агрессивный PixelSort как остаточная тень от вспышки
                ScreenPostProcessSystem.TriggerPixelSort(
                    epi,
                    strength: 1.0f,
                    angle: -0.42f * Player.direction + age * 0.04f,
                    threshold: 0.22f,
                    streakLength: 0.34f * p,
                    decay: 0.22f
                );
            }

            // Небольшой обычный warp под эффектами звезды/креста (тики 6..18)
            if (age >= 6 && age <= 18)
            {
                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    epi,
                    strength: 0.58f * p,
                    powerScale: 0.22f,
                    maxRadius: 0.92f,
                    chroma: 0.0035f,
                    rise: 0.55f,
                    fall: 0.10f
                );
            }

            // =================================================================
            // 2. ФИНАЛЬНАЯ ФАЗА КРЕСТА / ЗВЕЗДЫ (тик 12):
            // Инверт + гигантские RadialRays ПОД крестом + второй шейк + умеренный warp + 2-я волна Needles
            // =================================================================
            if (age == 12)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.95f }, epi);
                ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
                ScreenPostProcessSystem.TriggerFisheye(epi, strength: 0.62f * p, radius: 0.95f, decay: 0.13f);
                ScreenPostProcessSystem.TriggerEdgeDepth(epi, strength: 0.95f * p, radius: 0.72f, decay: 0.12f);

                SpawnParallaxNeedleWave(
                    epicenterWorld: epi,
                    count: (int)(64 * p),
                    minSpeed: 18f,
                    maxSpeed: 34f,
                    glowColor: new Color(255, 36, 68),
                    coreColor: Color.White,
                    drag: 0.875f,
                    minLife: 24,
                    maxLife: 40,
                    lengthScale: 1.18f
                );

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epi,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    10.5f * p,
                    7.5f,
                    16,
                    1200f,
                    nameof(TriadOfPerditionPerk) + "_Star"
                ));
            }

            // =================================================================
            // 3 & 4. РАСКРЫТАЯ ФАЗА ДЕТОНАЦИИ И ЧЁРНАЯ ДЫРА (тик 18):
            // Много белых Needles + схлопывающиеся лазеры из дыры + ударные волны + сильный warp
            // =================================================================
            if (age == 18)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 1.0f }, epi);

                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    epi,
                    strength: 1.25f * p,
                    powerScale: 0.36f,
                    maxRadius: 1.25f,
                    chroma: 0.007f,
                    rise: 0.75f,
                    fall: 0.045f
                );
                ScreenPostProcessSystem.TriggerFisheye(epi, strength: 1.20f * p, radius: 1.10f, decay: 0.08f);
                ScreenPostProcessSystem.TriggerEdgeDepth(epi, strength: 1.55f * p, radius: 0.62f, decay: 0.09f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(255, 38, 70),
                    peakAlpha: 0.55f * p,
                    fadeInTicks: 2,
                    fadeOutTicks: 26,
                    worldCenter: epi
                );

                // Большая волна ярко-белых 3D-игл (Needles)
                SpawnParallaxNeedleWave(
                    epicenterWorld: epi,
                    count: (int)(92 * p),
                    minSpeed: 22f,
                    maxSpeed: 42f,
                    glowColor: new Color(225, 235, 255),
                    coreColor: Color.White,
                    drag: 0.865f,
                    minLife: 28,
                    maxLife: 48,
                    lengthScale: 1.35f
                );

                // Небольшие лазеры из чёрной дыры, которые плавно схлопываются
                SpawnHoleCollapseLasers(
                    epicenterWorld: epi,
                    count: (int)(18 * p) + 6,
                    minLengthPx: 140f,
                    maxLengthPx: 380f * p,
                    minLife: 24,
                    maxLife: 38
                );

                int crackCount = Math.Max(1, (int)MathF.Round(3f * p));
                for (int c = 0; c < crackCount; c++)
                {
                    Vector2 crackOffset = new(Main.rand.NextFloat(-150f, 150f), 0f);
                    ScreenPostProcessSystem.AddScorchCrack(Player.Bottom + crackOffset, scale: 1.0f + 0.15f * c);
                }

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epi,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    TriadOfPerditionPerk.DetonateShakeStrength * p,
                    6.5f,
                    TriadOfPerditionPerk.DetonateShakeFrames,
                    1400f,
                    nameof(TriadOfPerditionPerk) + "_Collapse"
                ));
            }

            // =================================================================
            // 3. БЫСТРЫЙ СВИТЧ МЕЖДУ INVERT И Ч/Б ИМПАКТ-ФРЕЙМОМ В МОМЕНТ ЧЁРНОЙ ДЫРЫ (4 раза)
            // =================================================================
            if (age == 19 || age == 25 || age == 31 || age == 37)
            {
                ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
            }
            else if (age == 22 || age == 28 || age == 34 || age == 40)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    epi,
                    strength: 1.0f,
                    contrast: 5.5f,
                    flashBoost: 0.35f,
                    invert: false,
                    decay: 0.45f
                );
            }

            // =================================================================
            // 4 (финал). ПАРА РЕЗКИХ ИНВЕРТОВ НА ПОСЛЕДНИХ ТИКАХ ВЗРЫВА
            // =================================================================
            if (age == _supernova.MaxAge - 7 || age == _supernova.MaxAge - 3)
            {
                ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
            }
        }

        public void RegisterDamageDealt(int damageDone, int stacks)
        {
            int maxRings = TriadOfPerditionPerk.Tiers.Length;

            _outOfCombatTicks = 0;
            if (_cooldownTicks > 0 || _completedRings >= maxRings)
                return;

            int heldDmg = Player.HeldItem != null && Player.HeldItem.damage > 0 ? Player.HeldItem.damage : 20;
            float threshold = Math.Max(TriadOfPerditionPerk.MinChargeDamagePerRing, heldDmg * TriadOfPerditionPerk.WeaponDamageChargeFactor);
            float gain = (damageDone / threshold) * (1f + 0.15f * Math.Max(0, stacks - 1));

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
            var tiers = TriadOfPerditionPerk.Tiers;
            OccultRingTier tier = tiers[Math.Clamp(tierIndex, 0, tiers.Length - 1)];
            _flashPulse = 1f;

            if (Main.dedServ)
                return;

            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.2f + tierIndex * 0.16f, Volume = 0.72f }, Player.Center);

            if (Main.myPlayer == Player.whoAmI)
            {
                float scale = 0.75f + 0.25f * tierIndex;
                ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: 0.36f * scale, radius: 0.85f, decay: 0.12f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(tier.PrimaryColor, peakAlpha: 0.18f * scale, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: Player.MountedCenter);
            }
        }

        public bool TryDetonateRings()
        {
            var tiers = TriadOfPerditionPerk.Tiers;
            if (_cooldownTicks > 0)
                return false;

            bool hasPartialFirst = _completedRings == 0 && _activeRingProgress >= TriadOfPerditionPerk.MinPartialFirstRingToDetonate;
            if (_completedRings <= 0 && !hasPartialFirst)
                return false;

            float effectiveRings = _completedRings + _activeRingProgress;
            float powerRatio = Math.Clamp(effectiveRings / tiers.Length, 0.35f, 1f);
            int highestTierIndex = Math.Clamp(_completedRings > 0 ? _completedRings - 1 : 0, 0, tiers.Length - 1);
            OccultRingTier highestTier = tiers[highestTierIndex];
            bool fullThreeRings = _completedRings >= tiers.Length;

            // Радиус поражения остаётся широким (в 1.85 раза шире компактного визуального обода)
            float blastRadius = highestTier.RadiusPx * 1.85f * (_completedRings > 0 ? 1.0f : MathHelper.Lerp(0.75f, 1.0f, _activeRingProgress));
            int baseWeaponDamage = Player.HeldItem != null && Player.HeldItem.damage > 0
                ? Player.GetWeaponDamage(Player.HeldItem)
                : 35;

            float mult = TriadOfPerditionPerk.DetonationDamageMultiplier * effectiveRings * (1f + 0.22f * Math.Max(0, PerkStacks - 1));
            if (fullThreeRings)
                mult *= TriadOfPerditionPerk.ThirdRingBonusMultiplier;

            int blastDamage = Math.Max(15, (int)MathF.Round(baseWeaponDamage * mult));

            // Кровавая цена
            float bloodRatio = TriadOfPerditionPerk.BloodCostPerRingRatio * effectiveRings;
            if (Player.statLife > 1 && bloodRatio > 0f)
            {
                int bloodPrice = Math.Max(1, (int)MathF.Round(Player.statLife * bloodRatio));
                int actualLoss = Math.Min(Player.statLife - 1, bloodPrice);
                Player.statLife -= actualLoss;

                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, new Color(235, 32, 68), actualLoss, dramatic: true);

                if (Main.netMode == NetmodeID.MultiplayerClient && Main.myPlayer == Player.whoAmI)
                    NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
            }

            // Урон врагам в радиусе взрыва
            if (Main.myPlayer == Player.whoAmI)
            {
                float radiusSq = blastRadius * blastRadius;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
                        continue;

                    if (Vector2.DistanceSquared(Player.Center, npc.Center) > radiusSq)
                        continue;

                    int hitDir = npc.Center.X >= Player.Center.X ? 1 : -1;
                    bool crit = fullThreeRings || Main.rand.Next(100) < Player.GetTotalCritChance(DamageClass.Generic);
                    int armorPen = (int)(npc.defense * TriadOfPerditionPerk.ArmorPenetrationFraction);

                    Player.ApplyDamageToNPC(
                        npc,
                        blastDamage,
                        TriadOfPerditionPerk.KnockbackForce,
                        hitDir,
                        crit: crit,
                        damageType: DamageClass.Generic,
                        damageVariation: true
                    );

                    if (armorPen > 0 && npc.active && npc.life > 0)
                    {
                        int penBonus = Math.Max(1, armorPen / 2);
                        npc.SimpleStrikeNPC(penBonus, hitDir, crit: false, knockBack: 0f);
                    }
                }
            }

            // Старт Фазы 1 Сверхновой (тик 0): резкий Ч/Б, PixelSort, сильный EdgeDepth + 1-я волна 3D-игл
            Vector2 epicenter = Player.MountedCenter;
            _supernova = new SupernovaSequence
            {
                Active = true,
                EpicenterWorld = epicenter,
                BlastRadius = blastRadius,
                PowerRatio = powerRatio,
                Age = 0,
                MaxAge = TriadOfPerditionPerk.SupernovaTotalTicks,
                InvertPulsesLeft = fullThreeRings ? 4 : 2,
                NextInvertTick = 18
            };

            if (!Main.dedServ && Main.myPlayer == Player.whoAmI)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, epicenter);

                ScreenPostProcessSystem.TriggerNuclearBw(epicenter, strength: 1.0f, contrast: 5.2f, flashBoost: 0.70f, invert: false, decay: 0.25f);
                ScreenPostProcessSystem.TriggerFisheye(epicenter, strength: -1.45f * powerRatio, radius: 1.05f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerEdgeDepth(epicenter, strength: 2.45f * powerRatio, radius: 0.56f, decay: 0.12f);
                ScreenPostProcessSystem.TriggerPixelSort(
                    epicenter,
                    strength: 1.0f,
                    angle: -0.42f * Player.direction,
                    threshold: 0.22f,
                    streakLength: 0.35f * powerRatio,
                    decay: 0.20f
                );

                // Сильный стартовый шейк камеры
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epicenter,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    TriadOfPerditionPerk.DetonateShakeStrength * powerRatio,
                    7.5f,
                    22,
                    1400f,
                    nameof(TriadOfPerditionPerk) + "_Start"
                ));

                // 1-я волна Needles: вырывается из эпицентра и быстро тормозит
                SpawnParallaxNeedleWave(
                    epicenterWorld: epicenter,
                    count: (int)(72 * powerRatio),
                    minSpeed: 20f,
                    maxSpeed: 38f,
                    glowColor: new Color(245, 22, 56),
                    coreColor: Color.White,
                    drag: 0.87f,
                    minLife: 26,
                    maxLife: 42,
                    lengthScale: 1.05f
                );
            }

            _completedRings = 0;
            _activeRingProgress = 0f;
            _cooldownTicks = TriadOfPerditionPerk.DetonationCooldownTicks;
            _flashPulse = 1f;
            return true;
        }

        public void TryTriggerMartyrWard(Player.HurtInfo info)
        {
            if (!TriadOfPerditionPerk.EnableFullChargeMartyrWard || _completedRings < TriadOfPerditionPerk.Tiers.Length)
                return;

            if (info.Damage < Player.statLifeMax2 * TriadOfPerditionPerk.MartyrWardTriggerHpRatio)
                return;

            int refunded = (int)MathF.Round(info.Damage * TriadOfPerditionPerk.MartyrWardDamageReduction);
            if (refunded > 0)
            {
                Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + refunded);
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, new Color(255, 205, 85), $"MARTYR WARD +{refunded}", dramatic: true);
            }

            _completedRings = Math.Max(1, _completedRings - 1);
            _activeRingProgress = 0f;
            TryDetonateRings();
        }
    }

    public sealed class TriadOfPerditionSystem : ModSystem
    {
        public static ModKeybind? DetonateKeybind { get; private set; }

        public override void Load()
        {
            DetonateKeybind = KeybindLoader.RegisterKeybind(Mod, "DetonateOccultRings", "V");
        }

        public override void Unload()
        {
            DetonateKeybind = null;
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int rulerIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Ruler", StringComparison.Ordinal));
            if (rulerIndex == -1)
                rulerIndex = 0;

            layers.Insert(rulerIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Concentric Occult Sanctum",
                delegate
                {
                    if (Main.dedServ || Main.gameMenu)
                        return true;

                    // 3D-иглы Needles обновляются и рисуются всегда, пока живы на экране
                    UpdateAndDrawParallaxNeedles(Main.spriteBatch);
                    UpdateAndDrawHoleCollapseLasers(Main.spriteBatch);

                    Player player = Main.LocalPlayer;
                    if (player == null || !player.active || !player.TryGetModPlayer(out TriadOfPerditionPlayer tp) || !tp.HasPerk)
                        return true;

                    if (tp.CompletedRings > 0 || tp.ActiveRingProgress > 0.01f)
                    {
                        DrawConcentricOccultSanctum(
                            Main.spriteBatch,
                            player.MountedCenter,
                            TriadOfPerditionPerk.Tiers,
                            tp.CompletedRings,
                            tp.ActiveRingProgress,
                            tp.FlashPulse
                        );
                    }

                    if (tp.IsSupernovaActive)
                    {
                        DrawSupernovaDetonationVisuals(
                            Main.spriteBatch,
                            tp.SupernovaEpicenter,
                            tp.SupernovaAge,
                            tp.SupernovaMaxAge,
                            tp.SupernovaBlastRadius,
                            tp.SupernovaPowerRatio
                        );
                    }

                    return true;
                },
                InterfaceScaleType.Game
            ));
        }
    }
}
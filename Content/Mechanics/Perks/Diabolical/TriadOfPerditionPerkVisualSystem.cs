#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TriadOfPerditionPerkVisualSystem : ModSystem, ICinematicScenePass
    {
        public static ModKeybind? DetonateKeybind { get; private set; }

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
        private struct RingCompletionGlow
        {
            public int TierIndex;
            public int Age;
            public int MaxTicks;
        }

        private static readonly List<RingCompletionGlow> _ringGlows = new(4);

        private static SupernovaSequence _supernova;

        public static bool IsSupernovaActive => _supernova.Active;
        public static Vector2 SupernovaEpicenter => _supernova.EpicenterWorld;
        public static int SupernovaAge => _supernova.Age;
        public static int SupernovaMaxAge => _supernova.MaxAge;
        public static float SupernovaBlastRadius => _supernova.BlastRadius;
        public static float SupernovaPowerRatio => _supernova.PowerRatio;
        

        public int Priority => 45;

        public bool IsActive
        {
            get
            {
                if (Main.dedServ || Main.gameMenu)
                    return false;

                Player p = Main.LocalPlayer;
                return p != null && p.active && p.TryGetModPlayer(out TriadOfPerditionPlayer tp) && tp.IsSupernovaActive;
            }
        }

        public override void Load()
        {
            DetonateKeybind = KeybindLoader.RegisterKeybind(Mod, "DetonateOccultRings", "V");
            if (!Main.dedServ)
                ScreenPostProcessSystem.RegisterScenePass(this);
        }

        public override void Unload()
        {
            DetonateKeybind = null;
            _supernova = default;
            _ringGlows.Clear();
            if (!Main.dedServ)
                ScreenPostProcessSystem.UnregisterScenePass(this);
        }

        public static void ResetSupernova()
        {
            _supernova = default;
            _ringGlows.Clear();
        }
        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;

            for (int i = _ringGlows.Count - 1; i >= 0; i--)
            {
                RingCompletionGlow g = _ringGlows[i];
                g.Age++;
                if (g.Age >= g.MaxTicks)
                    _ringGlows.RemoveAt(i);
                else
                    _ringGlows[i] = g;
            }
        }

        public static void TriggerPreviewVisual(Player player)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 38 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.42f, radius: 0.85f, decay: 0.12f);
        }

        public static void TriggerRingCompletedEffects(Player player, int tierIndex)
        {
            if (Main.dedServ)
                return;

            var tiers = TriadOfPerditionPerk.Tiers;
            int clampedTier = Math.Clamp(tierIndex, 0, tiers.Length - 1);
            bool isUltimateThirdRing = clampedTier >= tiers.Length - 1;

            // Запускаем короткий сильный radialGlow строго на зарядившемся кольце
            _ringGlows.Add(new RingCompletionGlow
            {
                TierIndex = clampedTier,
                Age = 0,
                MaxTicks = isUltimateThirdRing ? 22 : 16
            });

            // Звук активации круга (1-й / 2-й vs ультимативный 3-й)
            if (isUltimateThirdRing)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.42f, Volume = 0.95f }, player.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.08f, Volume = 0.90f }, player.Center);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.30f, Volume = 0.80f }, player.Center);
            }
            else
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.28f + clampedTier * 0.16f, Volume = 0.78f }, player.Center);
                SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = -0.55f + clampedTier * 0.20f, Volume = 0.65f }, player.Center);
            }

            if (Main.myPlayer == player.whoAmI)
            {
                OccultRingTier tier = tiers[clampedTier];
                float scale = isUltimateThirdRing ? 1.25f : (0.78f + 0.22f * clampedTier);

                ScreenPostProcessSystem.TriggerFisheye(
                    player.MountedCenter,
                    strength: isUltimateThirdRing ? -0.55f : 0.34f * scale,
                    radius: isUltimateThirdRing ? 1.0f : 0.85f,
                    decay: 0.15f
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    tier.PrimaryColor,
                    peakAlpha: isUltimateThirdRing ? 0.28f : 0.16f * scale,
                    fadeInTicks: 1,
                    fadeOutTicks: isUltimateThirdRing ? 18 : 13,
                    worldCenter: player.MountedCenter
                );
            }
        }

        public static void TriggerRingsShatteredCooldownEffects(Player player)
        {
            if (Main.dedServ)
                return;

            _ringGlows.Clear();

            // Звук срыва кругов и ухода в КД
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.45f, Volume = 0.95f }, player.Center);
            SoundEngine.PlaySound(SoundID.NPCHit54 with { Pitch = -0.35f, Volume = 0.80f }, player.Center);

            if (Main.myPlayer == player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: -0.48f, radius: 0.85f, decay: 0.18f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(145, 10, 28),
                    peakAlpha: 0.22f,
                    fadeInTicks: 1,
                    fadeOutTicks: 14,
                    worldCenter: player.MountedCenter
                );
            }
        }

        private static void DrawRingCompletionGlows(SpriteBatch sb, Vector2 worldCenter)
        {
            if (_ringGlows.Count == 0)
                return;

            var tiers = TriadOfPerditionPerk.Tiers;
            Vector2 screenCenter = worldCenter - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            Texture2D shockRing = SoftShockwaveRing;
            Texture2D bloom = SoftBloomCircle;
            Vector2 ringOrigin = shockRing.Size() * 0.5f;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;

            for (int i = 0; i < _ringGlows.Count; i++)
            {
                RingCompletionGlow g = _ringGlows[i];
                OccultRingTier tier = tiers[Math.Clamp(g.TierIndex, 0, tiers.Length - 1)];
                bool isUltimate = g.TierIndex >= tiers.Length - 1;

                float t = g.Age / (float)g.MaxTicks;
                // Мгновенный пик в первые 2 тика и быстрый экспоненциальный спад
                float attack = Math.Clamp(g.Age / 2f, 0f, 1f);
                float decay = MathF.Pow(1f - t, 2.2f);
                float env = attack * decay;

                float ringDiam = tier.RadiusPx * 2f * MathHelper.Lerp(0.96f, 1.08f, t);

                // 1. Сильный радиальный луч radialGlow (DrawSapphireRays) в границах зарядившегося круга
                DrawSapphireRays(
                    sb,
                    screenCenter,
                    diameterPx: ringDiam * 1.18f,
                    rotation: time * (isUltimate ? 2.4f : 1.6f) + g.TierIndex,
                    outerColor: new Color(8, 0, 2),
                    innerColor: tier.PrimaryColor,
                    coreColor: isUltimate ? new Color(255, 175, 190) : tier.CoreColor,
                    intensity: (isUltimate ? 2.35f : 1.75f) * env,
                    rayDensity: isUltimate ? 2.10f : 1.65f,
                    coreRadius: 0.14f
                );

                // 2. Чёрно-бордовый ореол и жёсткий контур самого кольца
                sb.Draw(bloom, screenCenter, null, Surface(new Color(8, 0, 2), 0.72f * env),
                    0f, bloomOrigin, (ringDiam * 1.12f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shockRing, screenCenter, null, Emission(tier.PrimaryColor, 1.0f * env),
                    time * 1.5f, ringOrigin, ringDiam / shockRing.Width, SpriteEffects.None, 0f);
                sb.Draw(shockRing, screenCenter, null, Emission(tier.CoreColor, 0.85f * env * env),
                    -time * 1.5f, ringOrigin, (ringDiam * 0.985f) / shockRing.Width, SpriteEffects.None, 0f);
            }
        }

        public static void TriggerMartyrWardVisuals(Player player)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.65f, radius: 0.95f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 95, 55), peakAlpha: 0.32f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: player.MountedCenter);
        }

        public static void TriggerLethalSaveVisuals(Player player)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI)
                return;

            ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: -0.95f, radius: 1.0f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 195, 75), peakAlpha: 0.45f, fadeInTicks: 2, fadeOutTicks: 24, worldCenter: player.MountedCenter);
        }

        public static void StartSupernovaDetonation(
            Player player,
            Vector2 epicenter,
            float blastRadius,
            float powerRatio,
            bool fullThreeRings)
        {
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

            if (!Main.dedServ && Main.myPlayer == player.whoAmI)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, epicenter);

                ScreenPostProcessSystem.TriggerNuclearBw(epicenter, strength: 1.0f, contrast: 5.2f, flashBoost: 0.70f, invert: false, decay: 0.25f);
                ScreenPostProcessSystem.TriggerFisheye(epicenter, strength: -1.45f * powerRatio, radius: 1.05f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerEdgeDepth(epicenter, strength: 2.45f * powerRatio, radius: 0.56f, decay: 0.12f);
                ScreenPostProcessSystem.TriggerPixelSort(
                    epicenter,
                    strength: 1.0f,
                    angle: -0.42f * player.direction,
                    threshold: 0.22f,
                    streakLength: 0.35f * powerRatio,
                    decay: 0.20f
                );

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epicenter,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    TriadOfPerditionPerk.DetonateShakeStrength * powerRatio,
                    7.5f,
                    22,
                    1400f,
                    nameof(TriadOfPerditionPerk) + "_Start"
                ));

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
        }

        public static void StepSupernovaTimeline(Player player)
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

            if (Main.dedServ || Main.myPlayer != player.whoAmI)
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

                ScreenPostProcessSystem.TriggerFisheye(epi, strength: -1.35f * p, radius: 1.05f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerEdgeDepth(epi, strength: 2.35f * p, radius: 0.56f, decay: 0.12f);
                ScreenPostProcessSystem.TriggerPixelSort(
                    epi,
                    strength: 1.0f,
                    angle: -0.42f * player.direction + age * 0.04f,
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
            // 2. ФИНАЛЬНАЯ ФАЗА КРЕСТА / ЗВЕЗДЫ (тик 12)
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
            // 3 & 4. РАСКРЫТАЯ ФАЗА ДЕТОНАЦИИ И ЧЁРНАЯ ДЫРА (тик 18)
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
                    ScreenPostProcessSystem.AddScorchCrack(player.Bottom + crackOffset, scale: 1.0f + 0.15f * c);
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
            // 3. БЫСТРЫЙ СВИТЧ МЕЖДУ INVERT И Ч/Б ИМПАКТ-ФРЕЙМОМ В МОМЕНТ ЧЁРНОЙ ДЫРЫ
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
            // 4. РАССЕИВАНИЕ И СХЛОПЫВАНИЕ ЧЁРНОЙ ДЫРЫ (тики 45 и 52)
            // =================================================================
            if (age == 45)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    epi,
                    strength: 0.95f,
                    contrast: 4.6f,
                    flashBoost: 0.22f,
                    invert: false,
                    decay: 0.18f
                );

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epi,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    14.5f * p,
                    7.5f,
                    12,
                    1400f,
                    nameof(TriadOfPerditionPerk) + "_Dissipate_45"
                ));
            }

            if (age == 52)
            {
                ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
                ScreenPostProcessSystem.TriggerNuclearBw(
                    epi,
                    strength: 0.90f,
                    contrast: 4.5f,
                    flashBoost: 0.10f,
                    invert: false,
                    decay: 0.30f
                );
                ScreenPostProcessSystem.TriggerFisheye(
                    epi,
                    strength: -0.85f * p,
                    radius: 0.85f,
                    decay: 0.26f
                );

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epi,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    18.5f * p,
                    8.5f,
                    14,
                    1400f,
                    nameof(TriadOfPerditionPerk) + "_CollapseEnd"
                ));
            }

            if (age == _supernova.MaxAge - 7 || age == _supernova.MaxAge - 3)
            {
                ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
            }
        }

        public void DrawOverPostProcess(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active || !player.TryGetModPlayer(out TriadOfPerditionPlayer tp) || !tp.IsSupernovaActive)
                return;

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                targetTransform
            );

            UpdateAndDrawParallaxNeedles(sb);
            DrawSupernovaCrispStar(
                sb,
                tp.SupernovaEpicenter,
                tp.SupernovaAge,
                tp.SupernovaPowerRatio,
                opacity: 0.95f
            );

            sb.End();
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
                    DrawRingCompletionGlows(Main.spriteBatch, player.MountedCenter);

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
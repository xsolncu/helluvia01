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
    public sealed class CovenantOfNineLivesVisualSystem : ModSystem, ICinematicScenePass
    {
        private struct LifeShatterSequence
        {
            public bool Active;
            public Vector2 EpicenterWorld;
            public Vector2 HitDirection;
            public int Age;
            public int MaxAge;
            public int RemainingLives;
            public bool IsLastStand;
        }

        private struct FlyingStarShard
        {
            public Vector2 WorldPos;
            public Vector2 Velocity;
            public float Rotation;
            public float AngularVelocity;
            public int Age;
            public int MaxAge;
        }

        private struct AbyssSlashInstance
        {
            public Vector2 WorldPos;
            public float Angle;
            public float LengthPx;
            public int Age;
            public int MaxAge;
        }

        private struct BackgroundAbyssEye
        {
            public Vector2 WorldPos;
            public float Scale;
            public float Tilt;
            public int Age;
            public int MaxAge;
            public int BlinkTick;
        }

        private static LifeShatterSequence _shatter;
        private static readonly List<FlyingStarShard> _flyingShards = new(12);
        private static readonly List<AbyssSlashInstance> _abyssSlashes = new(6);
        private static readonly List<BackgroundAbyssEye> _backgroundEyes = new(24);
        private static readonly PeriodicScreenGlitchController _glitchController =
            new(nameof(CovenantOfNineLivesPerk) + "_PeriodicJolt");

        // Состояние сердцебиения на 1 HP (ударная волна, разгоняющая чёрный volumetricFog)
        private static int _heartbeatTimer;
        private static int _heartWaveAge = -1;
        private const int HeartWaveDurationTicks = 62;
        private static Vector2 _prevScreenPos;
        private static int _eyeSpawnTimer;

        public int Priority => 46;

        public bool IsActive => !Main.dedServ && !Main.gameMenu
            && (_shatter.Active || _abyssSlashes.Count > 0 || _flyingShards.Count > 0);

        public override void Load()
        {
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RegisterScenePass(this);
                // Рисуем мерцающие глаза строго на заднем плане — ПЕРЕД стенами, тайлами, NPC и игроком
                On_Main.DoDraw_WallsAndBlacks += DrawBackgroundEyesHook;
            }
        }

        public override void Unload()
        {
            _shatter = default;
            _flyingShards.Clear();
            _abyssSlashes.Clear();
            _backgroundEyes.Clear();
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.UnregisterScenePass(this);
                On_Main.DoDraw_WallsAndBlacks -= DrawBackgroundEyesHook;
            }
        }

        public override void OnWorldUnload()
        {
            _shatter = default;
            _flyingShards.Clear();
            _abyssSlashes.Clear();
            _backgroundEyes.Clear();
            _heartWaveAge = -1;
            _heartbeatTimer = 0;
            _glitchController.Reset();
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            if (_shatter.Active)
                StepLifeShatterTimeline();

            for (int i = _flyingShards.Count - 1; i >= 0; i--)
            {
                FlyingStarShard shard = _flyingShards[i];
                shard.Age++;
                shard.WorldPos += shard.Velocity;
                shard.Velocity.X *= 0.96f;
                shard.Velocity.Y += 0.34f;
                shard.Rotation += shard.AngularVelocity;

                if (shard.Age >= shard.MaxAge)
                    _flyingShards.RemoveAt(i);
                else
                    _flyingShards[i] = shard;
            }

            for (int i = _abyssSlashes.Count - 1; i >= 0; i--)
            {
                AbyssSlashInstance slash = _abyssSlashes[i];
                slash.Age++;
                if (slash.Age >= slash.MaxAge)
                    _abyssSlashes.RemoveAt(i);
                else
                    _abyssSlashes[i] = slash;
            }

            for (int i = _backgroundEyes.Count - 1; i >= 0; i--)
            {
                BackgroundAbyssEye eye = _backgroundEyes[i];
                eye.Age++;
                if (eye.Age >= eye.MaxAge)
                    _backgroundEyes.RemoveAt(i);
                else
                    _backgroundEyes[i] = eye;
            }

            Player player = Main.LocalPlayer;
            if (player != null && player.active && !player.dead
                && player.TryGetModPlayer(out CovenantOfNineLivesPlayer cp) && cp.HasPerk)
            {
                UpdateProgressiveShadersAndHeartbeat(player, cp);
                UpdateBackgroundEyesSpawner(player, cp);
            }
            else
            {
                _glitchController.Reset();
                _heartbeatTimer = 0;
                _heartWaveAge = -1;
            }

            _prevScreenPos = Main.screenPosition;
        }

        // =====================================================================
        // ПРОГРЕССИЯ ШЕЙДЕРОВ (GlowDarks, s_EdgeRays, PixelSort, Fisheye, MotionBlur, VolumetricFog)
        // И СЕРДЦЕБИЕНИЕ НА 1 HP
        // =====================================================================

        private static void UpdateProgressiveShadersAndHeartbeat(Player player, CovenantOfNineLivesPlayer cp)
        {
            int lives = Math.Clamp(cp.Lives, 1, CovenantOfNineLivesPerk.MaxLives);
            int lost = CovenantOfNineLivesPerk.MaxLives - lives;
            var tier = CovenantOfNineLivesPerk.VisualTiersByLives[lives];

            // 1. Вектор скорости для MotionBlur
            Vector2 cameraDelta = Main.screenPosition - _prevScreenPos;
            Vector2 totalMotion = player.velocity * 1.35f + cameraDelta * 0.65f;
            Vector2 velocityUv = new(
                MathHelper.Clamp(totalMotion.X / Math.Max(1f, Main.screenWidth), -0.07f, 0.07f),
                MathHelper.Clamp(totalMotion.Y / Math.Max(1f, Main.screenHeight), -0.07f, 0.07f)
            );
            float speedFactor = Math.Clamp(totalMotion.Length() / 14f, 0f, 1f);

            // 2. Сердцебиение на 1 HP: стуки сердца разгоняют чёрный VolumetricFog как ударная волна
            float heartFisheyeKick = 0f;
            float heartWaveRadius = 0f;
            float heartWaveGlow = 0f;

            if (lives == 1)
            {
                _heartbeatTimer++;
                if (_heartbeatTimer == 1 || _heartbeatTimer == 15)
                {
                    bool isPrimaryBeat = _heartbeatTimer == 1;
                    if (isPrimaryBeat)
                        _heartWaveAge = 0;

                    SoundEngine.PlaySound(
                        SoundID.Item119 with
                        {
                            Pitch = isPrimaryBeat ? -0.68f : -0.52f,
                            Volume = isPrimaryBeat ? 1.0f : 0.72f
                        },
                        player.Center
                    );

                    ScreenPostProcessSystem.TriggerFisheye(
                        player.MountedCenter,
                        strength: isPrimaryBeat ? -0.55f : -0.35f,
                        radius: 1.05f,
                        decay: 0.14f
                    );
                    ScreenPostProcessSystem.RequestWorldSpaceWarp(
                        player.MountedCenter,
                        strength: isPrimaryBeat ? 0.65f : 0.40f,
                        powerScale: 0.22f,
                        maxRadius: 1.15f,
                        chroma: 0.006f,
                        rise: 0.65f,
                        fall: 0.12f
                    );

                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        player.MountedCenter,
                        Main.rand.NextVector2CircularEdge(1f, 1f),
                        isPrimaryBeat ? 10.5f : 6.0f,
                        7.0f,
                        isPrimaryBeat ? 13 : 8,
                        1200f,
                        nameof(CovenantOfNineLivesPerk) + "_Heartbeat"
                    ));
                }

                if (_heartbeatTimer >= 82)
                    _heartbeatTimer = 0;

                if (_heartWaveAge >= 0)
                {
                    _heartWaveAge++;
                    float wT = _heartWaveAge / (float)HeartWaveDurationTicks;
                    if (wT >= 1f)
                    {
                        _heartWaveAge = -1;
                    }
                    else
                    {
                        float ease = 1f - MathF.Pow(1f - wT, 2.3f);
                        heartWaveRadius = MathHelper.Lerp(0.06f, 1.38f, ease);
                        heartWaveGlow = MathF.Sin(wT * MathHelper.Pi) * 1.15f;
                        heartFisheyeKick = -0.22f * (1f - wT);
                    }
                }
            }
            else
            {
                _heartbeatTimer = 0;
                _heartWaveAge = -1;
            }

            // 3. Периодический PixelSort (раз в 2с на 20 тиков) и ЧБ + CameraShake (раз в 2-5с) поверх всего
            _glitchController.Update(player.MountedCenter, tier.Glitch);

            // 4. Постоянный фоновый пакет постобработки текущего уровня жизней
            float severity = Math.Clamp((lost - 1) / 7f, 0f, 1f);
            float heavyCurve = MathF.Pow(severity, 1.35f);

            var p = new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = player.MountedCenter,
                VelocityUv = velocityUv,

                GlowDarksIntensity = tier.GlowDarksIntensity,
                GlowDarksThreshold = MathHelper.Lerp(0.22f, 0.42f, heavyCurve),
                GlowDarksRadius = MathHelper.Lerp(3.0f, 8.5f, heavyCurve),
                GlowDarksTint = new Color(18, 3, 6),

                EdgeRaysIntensity = tier.EdgeRaysIntensity,
                EdgeRaysThreshold = MathHelper.Lerp(0.18f, 0.09f, heavyCurve),
                EdgeRaysLength = MathHelper.Lerp(0.015f, 0.055f, heavyCurve),
                EdgeRaysColor = lives == 1 ? new Color(235, 28, 56) : new Color(185, 16, 42),

                ReverseFisheyeStrength = tier.ReverseFisheye + heartFisheyeKick,
                MotionBlurStrength = tier.MotionBlur * (0.25f + 0.75f * speedFactor),
                RadialBlurStrength = lost <= 2 ? 0f : MathHelper.Lerp(0.01f, 0.045f, heavyCurve) * speedFactor,

                FogDensity = tier.FogDensity,
                FogTurbulence = MathHelper.Lerp(0.55f, 1.25f, heavyCurve),
                FogClearRadius = tier.FogClearRadius,
                HeartWaveRadius = heartWaveRadius,
                HeartWaveWidth = 0.18f,
                HeartWaveGlow = heartWaveGlow,
                FogDarkColor = new Color(3, 1, 3),
                FogScatterColor = new Color(135, 14, 34)
            };

            ScreenPostProcessSystem.RequestNineLivesPostProcess(in p);
        }
        // =====================================================================
        // МЕРЦАЮЩИЕ ГЛАЗА НА ЗАДНЕМ ФОНЕ (ПОНИЖЕ ВСЕГО)
        // =====================================================================
        private static void UpdateBackgroundEyesSpawner(Player player, CovenantOfNineLivesPlayer cp)
        {
            int lost = CovenantOfNineLivesPerk.MaxLives - cp.Lives;
            if (lost < 2)
                return;

            // Чем меньше жизней, тем чаще и больше глаз появляется на заднем фоне
            int spawnInterval = Math.Max(6, 38 - lost * 4);
            int maxEyes = 4 + lost * 3;

            _eyeSpawnTimer++;
            if (_eyeSpawnTimer >= spawnInterval && _backgroundEyes.Count < maxEyes)
            {
                _eyeSpawnTimer = 0;
                Vector2 offset = new(
                    Main.rand.NextFloat(-Main.screenWidth * 0.52f, Main.screenWidth * 0.52f),
                    Main.rand.NextFloat(-Main.screenHeight * 0.48f, Main.screenHeight * 0.48f)
                );

                _backgroundEyes.Add(new BackgroundAbyssEye
                {
                    WorldPos = player.MountedCenter + offset,
                    Scale = Main.rand.NextFloat(0.65f, 1.45f) * (0.85f + lost * 0.06f),
                    Tilt = Main.rand.NextFloat(-0.32f, 0.32f),
                    Age = 0,
                    MaxAge = Main.rand.Next(36, 78),
                    BlinkTick = Main.rand.Next(14, 28)
                });
            }
        }

        private static void DrawBackgroundEyesHook(On_Main.orig_DoDraw_WallsAndBlacks orig, Main self)
        {
            // Отрисовываем глаза строго ПЕРЕД стенами и тайлами — на самом нижнем слое заднего плана
            if (!Main.dedServ && !Main.gameMenu && _backgroundEyes.Count > 0)
            {
                SpriteBatch sb = Main.spriteBatch;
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

                DrawAllBackgroundEyes(sb);

                sb.End();
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    Main.DefaultSamplerState,
                    DepthStencilState.None,
                    Main.Rasterizer,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
            }

            orig(self);
        }

        private static void DrawAllBackgroundEyes(SpriteBatch sb)
        {
            Texture2D bloom = SoftBloomCircle;
            Texture2D ray = PointedStarRay;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            Vector2 rayOrigin = ray.Size() * 0.5f;

            Color pitchBlack = new(4, 0, 1);
            Color vividCrimson = new(245, 22, 56);
            Color pureWhite = new(255, 248, 250);

            for (int i = 0; i < _backgroundEyes.Count; i++)
            {
                BackgroundAbyssEye eye = _backgroundEyes[i];
                float t = eye.Age / (float)eye.MaxAge;

                // Резкая вспышка при появлении (первые 5 тиков) и резкая вспышка при исчезновении
                float appearFlash = MathF.Exp(-eye.Age * 0.45f);
                float vanishFlash = MathF.Exp(-(eye.MaxAge - eye.Age) * 0.45f);
                float flashBoost = Math.Max(appearFlash, vanishFlash);

                float openEnv = MathF.Sin(Math.Clamp(t, 0f, 1f) * MathHelper.Pi);
                // Быстрое моргание посередине жизни глаза
                float blinkDist = Math.Abs(eye.Age - eye.BlinkTick);
                float blinkScale = blinkDist < 3 ? (blinkDist / 3f) : 1f;

                float eyeOpenY = Math.Max(0.06f, openEnv * blinkScale);
                float alpha = Math.Clamp(openEnv * 1.35f + flashBoost, 0f, 1f);
                Vector2 screenPos = eye.WorldPos - Main.screenPosition;
                float s = eye.Scale;

                // 1. Яркая вспышка glow при появлении/исчезновении
                float glowDiam = (64f + 78f * flashBoost) * s;
                sb.Draw(bloom, screenPos, null, Emission(vividCrimson, (0.45f + 0.55f * flashBoost) * alpha),
                    0f, bloomOrigin, glowDiam / bloom.Width, SpriteEffects.None, 0f);
                if (flashBoost > 0.15f)
                {
                    sb.Draw(bloom, screenPos, null, Emission(pureWhite, 0.85f * flashBoost),
                        0f, bloomOrigin, (glowDiam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);
                }

                // 2. Миндалевидная склера глаза (тёмно-багровая оболочка + яркий алый контур)
                float eyeWidth = 48f * s;
                float eyeHeight = 20f * s * eyeOpenY;
                sb.Draw(ray, screenPos, null, Surface(pitchBlack, 0.96f * alpha),
                    eye.Tilt, rayOrigin, new Vector2((eyeWidth * 1.15f) / ray.Width, (eyeHeight * 1.35f) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenPos, null, Emission(vividCrimson, 0.95f * alpha),
                    eye.Tilt, rayOrigin, new Vector2(eyeWidth / ray.Width, eyeHeight / ray.Height), SpriteEffects.None, 0f);

                // 3. Вертикальный хищный зрачок с белым бликом
                float pupilWidth = 7f * s;
                float pupilHeight = 18f * s * eyeOpenY;
                sb.Draw(ray, screenPos, null, Surface(pitchBlack, 1.0f * alpha),
                    eye.Tilt + MathHelper.PiOver2, rayOrigin, new Vector2(pupilHeight / ray.Width, pupilWidth / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, Emission(pureWhite, 0.90f * alpha * eyeOpenY),
                    0f, bloomOrigin, (5.5f * s) / bloom.Width, SpriteEffects.None, 0f);
            }
        }

        public static void TriggerPreviewVisual(Player player)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 40 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: -0.45f, radius: 0.85f, decay: 0.14f);
        }

        public static void TriggerLifeShatterSequence(
            Player player,
            Vector2 hitWorldPos,
            Vector2 hitDirection,
            int brokenRayIndex,
            float starSpinAngle,
            int remainingLives,
            bool enteredLastStand)
        {
            if (Main.dedServ)
                return;

            Vector2 dir = hitDirection.SafeNormalize(Vector2.UnitX);
            Vector2 starWorldCenter = player.Top + new Vector2(0f, -52f);

            // Физический отлом луча от центра процедурной звезды
            float rayAngle = starSpinAngle - MathHelper.PiOver2 + brokenRayIndex * (MathHelper.TwoPi / CovenantOfNineLivesPerk.MaxLives);
            Vector2 rayDir = rayAngle.ToRotationVector2();
            _flyingShards.Add(new FlyingStarShard
            {
                WorldPos = starWorldCenter + rayDir * 16f,
                Velocity = rayDir * Main.rand.NextFloat(6.5f, 11f) + dir * 4f + new Vector2(0f, -3.5f),
                Rotation = rayAngle,
                AngularVelocity = Main.rand.NextFloat(0.16f, 0.30f) * (Main.rand.NextBool() ? 1f : -1f),
                Age = 0,
                MaxAge = 48
            });

            // AbyssRiftSlash поверх игрока
            float slashAngle = dir.ToRotation() + Main.rand.NextFloat(-0.45f, 0.45f);
            _abyssSlashes.Add(new AbyssSlashInstance
            {
                WorldPos = player.MountedCenter,
                Angle = slashAngle,
                LengthPx = enteredLastStand ? 520f : 380f,
                Age = 0,
                MaxAge = 24
            });
            if (enteredLastStand)
            {
                _abyssSlashes.Add(new AbyssSlashInstance
                {
                    WorldPos = player.MountedCenter,
                    Angle = slashAngle + MathHelper.PiOver2,
                    LengthPx = 460f,
                    Age = 0,
                    MaxAge = 26
                });
            }

            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.35f, Volume = 0.95f }, player.Center);
            SoundEngine.PlaySound(SoundID.NPCHit54 with { Pitch = -0.20f, Volume = 0.90f }, player.Center);
            if (enteredLastStand)
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.45f, Volume = 1.0f }, player.Center);

            CombatText.NewText(
                player.Hitbox,
                enteredLastStand ? new Color(255, 235, 240) : new Color(235, 28, 58),
                enteredLastStand ? "LAST BREATH (9s)" : $"{remainingLives} / 9 LIVES",
                dramatic: true
            );

            if (Main.myPlayer != player.whoAmI)
                return;

            _shatter = new LifeShatterSequence
            {
                Active = true,
                EpicenterWorld = player.MountedCenter,
                HitDirection = dir,
                Age = 0,
                MaxAge = 34,
                RemainingLives = remainingLives,
                IsLastStand = enteredLastStand
            };

            ScreenPostProcessSystem.TriggerPureInvert(ticks: 2);
            ScreenPostProcessSystem.TriggerNuclearBw(
                player.MountedCenter,
                strength: 1.0f,
                contrast: 5.5f,
                flashBoost: enteredLastStand ? 0.65f : 0.38f,
                invert: false,
                decay: 0.16f
            );
            ScreenPostProcessSystem.TriggerFisheye(
                player.MountedCenter,
                strength: enteredLastStand ? -1.55f : -1.25f,
                radius: 1.05f,
                decay: 0.14f
            );
            ScreenPostProcessSystem.TriggerPixelSort(
                player.MountedCenter,
                strength: 1.0f,
                angle: dir.ToRotation(),
                threshold: 0.16f,
                streakLength: enteredLastStand ? 0.55f : 0.42f,
                decay: 0.12f
            );

            SpawnParallaxNeedleWave(
                epicenterWorld: player.MountedCenter,
                count: enteredLastStand ? 92 : 66,
                minSpeed: 18f,
                maxSpeed: 40f,
                glowColor: new Color(245, 22, 56),
                coreColor: Color.White,
                drag: 0.865f,
                minLife: 22,
                maxLife: 38,
                lengthScale: 1.22f
            );

            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                player.MountedCenter,
                Main.rand.NextVector2CircularEdge(1f, 1f),
                enteredLastStand ? 19f : 14.5f,
                7.5f,
                16,
                1200f,
                nameof(CovenantOfNineLivesPerk) + "_Shatter"
            ));
        }

        private static void StepLifeShatterTimeline()
        {
            _shatter.Age++;
            if (_shatter.Age >= _shatter.MaxAge)
            {
                _shatter.Active = false;
                return;
            }

            if (Main.dedServ)
                return;

            Player player = Main.LocalPlayer;
            if (player == null || !player.active)
                return;

            if (_shatter.Age == 5)
            {
                ScreenPostProcessSystem.TriggerFisheye(
                    player.MountedCenter,
                    strength: _shatter.IsLastStand ? 1.35f : 1.05f,
                    radius: 1.15f,
                    decay: 0.08f
                );
                ScreenPostProcessSystem.TriggerEdgeDepth(
                    player.MountedCenter,
                    strength: _shatter.IsLastStand ? 1.95f : 1.55f,
                    radius: 0.62f,
                    decay: 0.09f
                );
            }
        }

        public static void TriggerLifeRestoredEffects(Player player, int restoredRayIndex, int currentLives, bool fromHiddenStar)
        {
            if (Main.dedServ)
                return;

            SoundEngine.PlaySound(
                SoundID.Item29 with { Pitch = fromHiddenStar ? 0.35f : 0.15f, Volume = 0.85f },
                player.Center
            );

            CombatText.NewText(
                player.Hitbox,
                new Color(255, 165, 185),
                fromHiddenStar ? $"STAR RECLAIMED ({currentLives}/9)" : $"RAY RESTORED ({currentLives}/9)",
                dramatic: fromHiddenStar
            );

            if (Main.myPlayer == player.whoAmI)
            {
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(235, 32, 68),
                    peakAlpha: 0.22f,
                    fadeInTicks: 2,
                    fadeOutTicks: 16,
                    worldCenter: player.MountedCenter
                );
            }
        }
        

        public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
        {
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
            DrawFlyingStarShards(sb);

            if (_shatter.Active)
                DrawLifeShatterRadialGlow(sb);

            for (int i = 0; i < _abyssSlashes.Count; i++)
                DrawAbyssRiftSlashInstance(sb, _abyssSlashes[i]);

            sb.End();
        }

        public void DrawOverPostProcess(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
        {
            if (!_shatter.Active && _abyssSlashes.Count == 0)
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
            for (int i = 0; i < _abyssSlashes.Count; i++)
                DrawAbyssRiftSlashInstance(sb, _abyssSlashes[i]);

            sb.End();
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int rulerIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Ruler", StringComparison.Ordinal));
            if (rulerIndex == -1)
                rulerIndex = 0;

            layers.Insert(rulerIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Covenant of Nine Lives Halo",
                delegate
                {
                    if (Main.dedServ || Main.gameMenu)
                        return true;

                    Player player = Main.LocalPlayer;
                    if (player == null || !player.active || player.dead
                        || !player.TryGetModPlayer(out CovenantOfNineLivesPlayer cp) || !cp.HasPerk)
                    {
                        return true;
                    }

                    Vector2 starWorld = player.Top + new Vector2(0f, -52f + MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f) * 3.5f);
                    DrawProceduralNinePointStar(
                        Main.spriteBatch,
                        starWorld - Main.screenPosition,
                        cp.StarSpinAngle,
                        cp.BrokenRayMask,
                        scale: 1.0f,
                        isLastStand: cp.IsLastStandActive
                    );

                    if (cp.HiddenStarActive)
                        DrawHiddenBossStarAndSonar(Main.spriteBatch, player, cp.HiddenStarWorldPos);

                    return true;
                },
                InterfaceScaleType.Game
            ));
        }

        private static void DrawLifeShatterRadialGlow(SpriteBatch sb)
        {
            float t = _shatter.Age / (float)_shatter.MaxAge;
            float env = MathF.Pow(1f - t, 2.0f);
            if (env <= 0.01f)
                return;

            Vector2 screenCenter = _shatter.EpicenterWorld - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            Texture2D bloom = SoftBloomCircle;
            float glowDiam = MathHelper.Lerp(180f, _shatter.IsLastStand ? 780f : 580f, MathF.Sqrt(t));

            sb.Draw(bloom, screenCenter, null, Emission(new Color(245, 22, 56), 0.80f * env),
                0f, bloom.Size() * 0.5f, glowDiam / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(Color.White, 0.88f * env * env),
                0f, bloom.Size() * 0.5f, (glowDiam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);

            DrawSapphireRays(
                sb,
                screenCenter,
                diameterPx: glowDiam * 1.48f,
                rotation: time * 2.2f,
                outerColor: new Color(8, 0, 2),
                innerColor: new Color(245, 22, 56),
                coreColor: Color.White,
                intensity: (_shatter.IsLastStand ? 2.45f : 1.95f) * env,
                rayDensity: 1.95f,
                coreRadius: 0.12f
            );
        }

        private static void DrawAbyssRiftSlashInstance(SpriteBatch sb, AbyssSlashInstance slash)
        {
            float t = slash.Age / (float)slash.MaxAge;
            float attack = Math.Clamp(slash.Age / 2f, 0f, 1f);
            float decay = MathF.Pow(1f - t, 1.8f);
            float env = attack * decay;
            if (env <= 0.01f)
                return;

            Vector2 screenPos = slash.WorldPos - Main.screenPosition;
            Texture2D ray = PointedStarRay;
            Vector2 origin = ray.Size() * 0.5f;

            float len = slash.LengthPx * MathHelper.Lerp(0.45f, 1.15f, MathF.Sqrt(t));
            float thick = 36f * decay;

            sb.Draw(ray, screenPos, null, Emission(new Color(245, 22, 56), 0.95f * env),
                slash.Angle, origin, new Vector2((len * 1.06f) / ray.Width, (thick * 1.45f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, screenPos, null, Surface(new Color(6, 0, 2), 0.98f * env),
                slash.Angle, origin, new Vector2(len / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, screenPos, null, Emission(Color.White, 0.92f * env * env),
                slash.Angle, origin, new Vector2((len * 0.78f) / ray.Width, (thick * 0.24f) / ray.Height), SpriteEffects.None, 0f);
        }

        private static void DrawFlyingStarShards(SpriteBatch sb)
        {
            if (_flyingShards.Count == 0)
                return;

            Texture2D ray = PointedStarRay;
            Vector2 origin = ray.Size() * 0.5f;

            for (int i = 0; i < _flyingShards.Count; i++)
            {
                FlyingStarShard shard = _flyingShards[i];
                float t = shard.Age / (float)shard.MaxAge;
                float alpha = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.55f) / 0.45f, 0f, 1f));
                Vector2 screenPos = shard.WorldPos - Main.screenPosition;

                sb.Draw(ray, screenPos, null, Surface(new Color(8, 0, 2), 0.95f * alpha),
                    shard.Rotation, origin, new Vector2(44f / ray.Width, 14f / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenPos, null, Emission(new Color(245, 22, 56), 0.94f * alpha),
                    shard.Rotation, origin, new Vector2(40f / ray.Width, 10f / ray.Height), SpriteEffects.None, 0f);
            }
        }

        private static void DrawHiddenBossStarAndSonar(SpriteBatch sb, Player player, Vector2 starWorldPos)
        {
            Vector2 starScreen = starWorldPos - Main.screenPosition;
            float dist = Vector2.Distance(player.Center, starWorldPos);
            float time = Main.GlobalTimeWrappedHourly;

            if (dist <= CovenantOfNineLivesPerk.BossStarRevealRadiusPx)
            {
                float reveal = 1f - Math.Clamp(dist / CovenantOfNineLivesPerk.BossStarRevealRadiusPx, 0f, 1f);
                float pulse = 0.85f + 0.15f * MathF.Sin(time * 16f);

                Texture2D bloom = SoftBloomCircle;
                sb.Draw(bloom, starScreen, null, Emission(new Color(245, 22, 56), 0.65f * reveal * pulse),
                    0f, bloom.Size() * 0.5f, 64f / bloom.Width, SpriteEffects.None, 0f);

                DrawSharpCrossFlare(
                    screenPos: starScreen,
                    forwardRotation: time * 2.5f,
                    progress: 0.25f,
                    maxLengthPx: 52f * reveal,
                    maxThicknessPx: 10f * reveal,
                    darkColor: new Color(8, 0, 2),
                    glowColor: new Color(245, 22, 56),
                    coreColor: Color.White,
                    opacity: 0.95f * reveal,
                    crossRatio: 0.85f
                );
            }

            if (dist <= CovenantOfNineLivesPerk.BossStarSonarRadiusPx)
            {
                Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
                Vector2 toStar = starScreen - screenCenter;
                float halfW = screenCenter.X - 36f;
                float halfH = screenCenter.Y - 36f;

                if (Math.Abs(toStar.X) > halfW || Math.Abs(toStar.Y) > halfH)
                {
                    float scaleX = Math.Abs(toStar.X) > 0.01f ? halfW / Math.Abs(toStar.X) : float.MaxValue;
                    float scaleY = Math.Abs(toStar.Y) > 0.01f ? halfH / Math.Abs(toStar.Y) : float.MaxValue;
                    Vector2 edgePos = screenCenter + toStar * Math.Min(scaleX, scaleY);

                    float proximity = 1f - Math.Clamp(dist / CovenantOfNineLivesPerk.BossStarSonarRadiusPx, 0f, 1f);
                    float glintAlpha = (0.18f + 0.42f * proximity) * (0.65f + 0.35f * MathF.Sin(time * (8f + 16f * proximity)));

                    DrawSharpCrossFlare(
                        screenPos: edgePos,
                        forwardRotation: toStar.ToRotation(),
                        progress: 0.20f,
                        maxLengthPx: 28f + 18f * proximity,
                        maxThicknessPx: 6f,
                        darkColor: new Color(8, 0, 2),
                        glowColor: new Color(245, 22, 56),
                        coreColor: Color.White,
                        opacity: glintAlpha,
                        crossRatio: 0.55f
                    );
                }
            }
        }
    }
}
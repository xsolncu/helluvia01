#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class HemorrhagicTempoPlayer : ModPlayer
    {
        private float _bloodTempo;
        private int _graceTicks;
        private int _strikeCounter;
        private int _ruptureCooldownTicks;
        private float _drainAccumulator;

        private int _heartbeatTimer;
        private int _secondBeatDelayTicks;

        // Защита от мульти-прока по сегментам червей: храним тик последнего зачёта для каждого корневого NPC (realLife / whoAmI)
        private readonly Dictionary<int, uint> _entityStrikeTimestamps = new(32);

        public float BloodTempo => _bloodTempo;
        public float TempoRatio => MathHelper.Clamp(_bloodTempo / HemorrhagicTempoPerk.MaxTempo, 0f, 1f);

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(HemorrhagicTempoPerk)) > 0;

        public override void ResetEffects()
        {
            if (_graceTicks > 0) _graceTicks--;
            if (_ruptureCooldownTicks > 0) _ruptureCooldownTicks--;

            if (!HasPerk)
            {
                _bloodTempo = 0f;
                _strikeCounter = 0;
                _drainAccumulator = 0f;
                _secondBeatDelayTicks = 0;
                _entityStrikeTimestamps.Clear();
            }
        }

        public override void PostUpdateEquips()
        {
            if (!HasPerk || _bloodTempo <= 0.1f)
                return;

            float t = TempoRatio;
            Player.GetAttackSpeed(DamageClass.Generic) += HemorrhagicTempoPerk.MaxAttackSpeedBonus * t;
            Player.moveSpeed += HemorrhagicTempoPerk.MaxMoveSpeedBonus * t;
            Player.GetCritChance(DamageClass.Generic) += HemorrhagicTempoPerk.MaxCritBonus * t;
        }

        public override void PostUpdate()
        {
            if (!HasPerk)
                return;

            if (_graceTicks <= 0 && _bloodTempo > 0f)
            {
                _bloodTempo = Math.Max(0f, _bloodTempo - HemorrhagicTempoPerk.TempoDecayPerSecond / 60f);
                if (_bloodTempo <= 0.01f)
                {
                    _strikeCounter = 0;
                    _entityStrikeTimestamps.Clear();
                }
            }

            if (_bloodTempo <= 1f)
                return;

            float t = TempoRatio;

            // Кровопотеря (останавливается на 15% MaxHP)
            int minSafeHp = Math.Max(1, (int)(Player.statLifeMax2 * HemorrhagicTempoPerk.MinDrainHpRatio));
            if (Player.statLife > minSafeHp)
            {
                float drainRate = HemorrhagicTempoPerk.LifeDrainPerSecond * MathHelper.Lerp(0.45f, 1.15f, t);
                _drainAccumulator += drainRate / 60f;

                if (_drainAccumulator >= 1f)
                {
                    int hpLoss = (int)_drainAccumulator;
                    _drainAccumulator -= hpLoss;
                    Player.statLife = Math.Max(minSafeHp, Player.statLife - hpLoss);
                }
            }

            if (Main.dedServ)
                return;

            // Частые артериальные брызги при разгоне
            if (Main.rand.NextFloat() < 0.30f + 0.65f * t)
            {
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    Player.MountedCenter + Main.rand.NextVector2Circular(18f, 24f),
                    -Player.velocity * 0.25f + new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(1.2f, 4.0f)),
                    scaleMult: MathHelper.Lerp(0.80f, 1.35f, t),
                    lifetimeOverride: 16
                );
            }

            // Мягкий двойной кардио-импульс ("тук-тук") начиная с 45% Tempo
            if (_bloodTempo >= 45f && Player.whoAmI == Main.myPlayer)
            {
                float highT = MathHelper.Clamp((t - 0.45f) / 0.55f, 0f, 1f);
                int beatPeriod = (int)MathHelper.Lerp(42f, 22f, highT);

                if (_secondBeatDelayTicks > 0)
                {
                    _secondBeatDelayTicks--;
                    if (_secondBeatDelayTicks == 0)
                    {
                        float mainPulse = MathHelper.Lerp(0.20f, 0.42f, highT);
                        ScreenPostProcessSystem.TriggerEdgeDepth(Player.MountedCenter, strength: mainPulse, radius: 1.35f, decay: 0.16f);
                        ScreenPostProcessSystem.RequestSoftScreenFlash(
                            color: new Color(210, 14, 38),
                            peakAlpha: MathHelper.Lerp(0.04f, 0.13f, highT),
                            fadeInTicks: 2,
                            fadeOutTicks: 14,
                            worldCenter: Player.MountedCenter
                        );
                    }
                }

                _heartbeatTimer++;
                if (_heartbeatTimer >= beatPeriod)
                {
                    _heartbeatTimer = 0;
                    _secondBeatDelayTicks = 7;

                    float prePulse = MathHelper.Lerp(0.12f, 0.25f, highT);
                    ScreenPostProcessSystem.TriggerEdgeDepth(Player.MountedCenter, strength: prePulse, radius: 1.32f, decay: 0.20f);
                }
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!HasPerk || target.friendly || target.CountsAsACritter)
                return;

            // Защита от мульти-прока по сегментам червей
            bool isMultiSegmentWorm = target.realLife >= 0 || target.aiStyle == 6;
            int rootId = target.realLife >= 0 ? target.realLife : target.whoAmI;
            uint now = Main.GameUpdateCount;

            uint perRootCooldown = isMultiSegmentWorm ? 14u : 4u;
            if (_entityStrikeTimestamps.TryGetValue(rootId, out uint lastHitTick) && now - lastHitTick < perRootCooldown)
                return;

            _entityStrikeTimestamps[rootId] = now;
            if (_entityStrikeTimestamps.Count > 64)
                _entityStrikeTimestamps.Clear();

            RegisterBloodStrike(target, damageDone, killed: target.life <= 0, isWorm: isMultiSegmentWorm);
        }

        private void RegisterBloodStrike(NPC target, int damageDone, bool killed, bool isWorm)
        {
            _graceTicks = 135;
            float baseGain = killed ? HemorrhagicTempoPerk.TempoGainOnKill : HemorrhagicTempoPerk.TempoGainOnHit;
            if (isWorm && !killed)
                baseGain *= 0.65f;

            _bloodTempo = Math.Min(HemorrhagicTempoPerk.MaxTempo, _bloodTempo + baseGain);

            if (_bloodTempo < HemorrhagicTempoPerk.RuptureThreshold || _ruptureCooldownTicks > 0)
                return;

            _strikeCounter++;
            if (_strikeCounter >= HemorrhagicTempoPerk.HitsPerRupture)
            {
                _strikeCounter = 0;
                _ruptureCooldownTicks = 16;
                TriggerArterialRupture(target, damageDone);
            }
        }

        private void TriggerArterialRupture(NPC target, int baseHitDamage)
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            int ruptureDamage = Math.Max(1, (int)MathF.Round(baseHitDamage * HemorrhagicTempoPerk.RuptureDamageRatio));

            Projectile.NewProjectile(
                Player.GetSource_Misc("helluvia01:HemorrhagicRupture"),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<HemorrhagicRuptureProj>(),
                ruptureDamage,
                4f,
                Player.whoAmI
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = 0.25f, Volume = 0.80f }, target.Center);
                SoundEngine.PlaySound(SoundID.Item171 with { Pitch = -0.15f, Volume = 0.75f }, target.Center);
            }
        }
    }

    public sealed class HemorrhagicTempoOverlaySystem : ModSystem
    {
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int cursorIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Cursor"));
            if (cursorIndex == -1)
                cursorIndex = layers.Count;

            layers.Insert(cursorIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Hemorrhagic Tempo Arterial Haze",
                delegate
                {
                    Player player = Main.LocalPlayer;
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out HemorrhagicTempoPlayer hp)
                        && hp.BloodTempo > 20f)
                    {
                        DrawSymmetricCircularArterialGlow(Main.spriteBatch, player, hp.TempoRatio);
                    }
                    return true;
                },
                InterfaceScaleType.UI
            ));
        }

        private static void DrawSymmetricCircularArterialGlow(SpriteBatch sb, Player player, float tempoRatio)
        {
            float intensity = MathHelper.Clamp((tempoRatio - 0.20f) / 0.80f, 0f, 1f);
            float time = Main.GlobalTimeWrappedHourly;

            // Кардио-импульс ("тук-тук")
            float cycleFreq = MathHelper.Lerp(1.5f, 3.0f, intensity);
            float phase = (time * cycleFreq) % 1f;
            float beat1 = MathF.Exp(-MathF.Pow((phase - 0.12f) / 0.065f, 2f));
            float beat2 = MathF.Exp(-MathF.Pow((phase - 0.30f) / 0.085f, 2f)) * 0.65f;
            float spike = Math.Clamp(beat1 + beat2, 0f, 1.25f);

            float baseAlpha = (0.16f + 0.36f * intensity) * (0.65f + 0.65f * spike);

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 origin = bloom.Size() * 0.5f;

            float w = Main.screenWidth;
            float h = Main.screenHeight;
            Vector2 screenCenter = new(w * 0.5f, h * 0.5f);

            Color voidClot = new(10, 0, 2);
            Color deepCrimson = new(135, 8, 24);
            Color arterialBright = new(225, 16, 46);
            Color arterialCore = new(255, 48, 82);

            const int ringSamples = 52;
            float squeeze = MathHelper.Lerp(0.96f, 0.83f, intensity);
            float baseRx = w * 0.53f * squeeze;
            float baseRy = h * 0.55f * squeeze;
            float baseBand = MathF.Min(w, h) * MathHelper.Lerp(0.32f, 0.48f, intensity);

            // 3 концентрических слоя туннеля от внешнего (самого тёмного и плотного в углах) к внутреннему
            // Наружный слой (layer = 2) уходит на 1.54x радиуса и перекрывает весь периметр и углы экрана
            for (int layer = 2; layer >= 0; layer--)
            {
                float depthT = layer / 2f; // 1.0 = дальняя/внешняя стена, 0.0 = ближняя внутренняя кромка

                // Лёгкая задержка пульса между слоями усиливает ощущение 3D-туннеля при биении сердца
                float layerPhase = ((time * cycleFreq) - depthT * 0.045f + 1f) % 1f;
                float lBeat1 = MathF.Exp(-MathF.Pow((layerPhase - 0.12f) / 0.065f, 2f));
                float lBeat2 = MathF.Exp(-MathF.Pow((layerPhase - 0.30f) / 0.085f, 2f)) * 0.65f;
                float layerSpike = Math.Clamp(lBeat1 + lBeat2, 0f, 1.25f);

                float radiusMult = MathHelper.Lerp(1.00f, 1.54f, depthT) * (1f - (0.028f - depthT * 0.010f) * layerSpike);
                float rx = baseRx * radiusMult;
                float ry = baseRy * radiusMult;
                float bandSize = baseBand * MathHelper.Lerp(0.95f, 1.45f, depthT);

                // Внешние слои менее прозрачны и глубже по тону — заполняют углы и создают перспективу
                float darkOpacity = Math.Min(0.92f, baseAlpha * MathHelper.Lerp(0.36f, 0.82f, depthT));
                float glowOpacity = Math.Min(0.75f, baseAlpha * MathHelper.Lerp(0.30f, 0.46f, depthT));
                Color layerGlowCol = Color.Lerp(arterialBright, deepCrimson, depthT * 0.75f);

                for (int i = 0; i < ringSamples; i++)
                {
                    float angle = MathHelper.TwoPi * i / ringSamples;
                    Vector2 pos = screenCenter + new Vector2(MathF.Cos(angle) * rx, MathF.Sin(angle) * ry);

                    sb.Draw(
                        bloom, pos, null,
                        EffectDrawing.Surface(voidClot, darkOpacity),
                        0f, origin, (bandSize * 1.18f) / bloom.Width,
                        SpriteEffects.None, 0f
                    );

                    sb.Draw(
                        bloom, pos, null,
                        EffectDrawing.Emission(layerGlowCol, glowOpacity),
                        0f, origin, bandSize / bloom.Width,
                        SpriteEffects.None, 0f
                    );
                }
            }

            // Внутренний светящийся кант туннеля для чёткой круглой границы обзора
            float innerRx = baseRx * 0.92f * (1f - 0.028f * spike);
            float innerRy = baseRy * 0.92f * (1f - 0.028f * spike);
            float innerBand = baseBand * 0.52f;

            for (int i = 0; i < ringSamples; i++)
            {
                float angle = MathHelper.TwoPi * i / ringSamples;
                Vector2 pos = screenCenter + new Vector2(MathF.Cos(angle) * innerRx, MathF.Sin(angle) * innerRy);

                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Emission(arterialCore, Math.Min(0.58f, baseAlpha * 0.24f * (0.7f + 0.5f * spike))),
                    0f, origin, innerBand / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }

            // Пульсирующий кровавый ореол вокруг самого игрока в такт ударам сердца
            Vector2 playerUiPos = Vector2.Transform(
                player.MountedCenter - Main.screenPosition,
                Main.GameViewMatrix.ZoomMatrix
            ) / Main.UIScale;

            float auraDiam = MathHelper.Lerp(120f, 240f, intensity) * (0.88f + 0.30f * spike);
            sb.Draw(
                bloom, playerUiPos, null,
                EffectDrawing.Emission(arterialBright, (0.20f + 0.32f * spike) * intensity),
                0f, origin, auraDiam / bloom.Width,
                SpriteEffects.None, 0f
            );
        }
    }
}
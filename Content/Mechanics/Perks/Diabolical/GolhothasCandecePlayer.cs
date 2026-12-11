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

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class GolgothasCadencePlayer : ModPlayer
    {
        public readonly DiabolicalSkillCheckWheel Wheel = new();

        private int _disarmTicks;
        private int _graceAfterSuccessTicks;
        private int _lastEffectiveUseTime = 20;
        private int _crescendoStreak;
        private int _lastPerfectWaveDamage;

        public int CrescendoStreak => _crescendoStreak;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(GolgothasCadencePerk)) > 0;

        public override void ResetEffects()
        {
            if (_disarmTicks > 0) _disarmTicks--;
            if (_graceAfterSuccessTicks > 0) _graceAfterSuccessTicks--;

            if (!HasPerk)
            {
                _crescendoStreak = 0;
                if (Wheel.IsActive)
                    Wheel.Cancel();
            }
        }

        public override bool CanUseItem(Item item)
        {
            if (!HasPerk)
                return base.CanUseItem(item);

            if (item.damage <= 0 || item.healLife > 0 || item.healMana > 0 || item.buffType > 0)
                return base.CanUseItem(item);

            if (Wheel.IsActive || _disarmTicks > 0)
                return false;

            if (_graceAfterSuccessTicks <= 0 && Player.whoAmI == Main.myPlayer)
            {
                int normalDmg = GolgothasCadencePerk.CalculateWaveDamage(Player, item, isPerfect: false);
                int perfectDmg = GolgothasCadencePerk.CalculateWaveDamage(Player, item, isPerfect: true);
                int effectiveUseTime = Math.Max(2, CombinedHooks.TotalUseTime(item.useTime, Player, item));
                _lastEffectiveUseTime = effectiveUseTime;

                Wheel.Start(normalDmg, perfectDmg, item.knockBack + 4f, effectiveUseTime);

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.45f, Volume = 0.65f }, Player.Center);

                return false;
            }

            return base.CanUseItem(item);
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (!HasPerk || _crescendoStreak <= 0)
                return;

            // +5% получаемого урона за каждый стак серии Крещендо
            modifiers.FinalDamage *= 1f + _crescendoStreak * GolgothasCadencePerk.DamageTakenPerStreak;
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            if (!HasPerk || Player.whoAmI != Main.myPlayer)
                return;

            // Получение урона во время активного скилл-чека сбивает концентрацию на 6 секунд
            if (Wheel.IsActive)
            {
                Wheel.Cancel();
                BreakCadence(
                    GolgothasCadencePerk.HurtInterruptDisarmTicks,
                    "CONCENTRATION SHATTERED! (6s)"
                );
            }
        }

        public override void PostUpdate()
        {
            if (!HasPerk || Player.whoAmI != Main.myPlayer)
                return;

            if (_disarmTicks > 0)
            {
                Player.delayUseItem = true;
                if (!Main.dedServ && _disarmTicks % 6 == 0)
                {
                    ParticleSystem.Spawn(
                        ParticlePresets.AbyssAsh,
                        Player.MountedCenter + Main.rand.NextVector2Circular(22f, 28f),
                        new Vector2(0f, -1.2f),
                        scaleMult: 1.1f,
                        lifetimeOverride: 18
                    );
                }
            }

            if (!Wheel.IsActive)
                return;

            Player.delayUseItem = true;
            SkillCheckOutcome outcome = Wheel.Update();

            if (outcome == SkillCheckOutcome.Success)
            {
                OnSkillCheckSuccess(isPerfect: false);
            }
            else if (outcome == SkillCheckOutcome.Perfect)
            {
                OnSkillCheckSuccess(isPerfect: true);
            }
            else if (outcome == SkillCheckOutcome.Failed)
            {
                BreakCadence(GolgothasCadencePerk.MissDisarmTicks, "CADENCE BROKEN!");
            }
        }

        private void OnSkillCheckSuccess(bool isPerfect)
        {
            _graceAfterSuccessTicks = 8;
            _crescendoStreak = Math.Min(GolgothasCadencePerk.MaxCrescendoStreak, _crescendoStreak + 1);

            int waveDamage = isPerfect ? Wheel.PerfectWaveDamage : Wheel.NormalWaveDamage;
            _lastPerfectWaveDamage = Wheel.PerfectWaveDamage;
            float pitchStep = MathHelper.Lerp(-0.15f, 0.55f, _crescendoStreak / (float)GolgothasCadencePerk.MaxCrescendoStreak);

            if (isPerfect)
            {
                // Сброс кулдауна рывка (синергия с Cinder-Veil Step)
                Player.dashDelay = 0;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = pitchStep + (isPerfect ? 0.25f : 0f), Volume = 0.9f }, Player.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f + pitchStep * 0.5f, Volume = 0.85f }, Player.Center);

                if (isPerfect)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.95f }, Player.Center);
                    CombatText.NewText(Player.Hitbox, Color.White, $"PERFECT BEAT! x{_crescendoStreak}", dramatic: true);
                }
                else if (_crescendoStreak >= 2)
                {
                    CombatText.NewText(Player.Hitbox, new Color(255, 95, 120), $"CRESCENDO x{_crescendoStreak}");
                }

                ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: isPerfect ? 0.78f : 0.58f, radius: 1.15f, decay: 0.11f);
                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    worldCenter: Player.MountedCenter,
                    strength: isPerfect ? 2.45f : 1.95f,
                    powerScale: 0.34f,
                    maxRadius: 1.25f,
                    chroma: isPerfect ? 0.70f : 0.50f,
                    rise: 0.55f,
                    fall: 0.045f
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: isPerfect ? new Color(255, 110, 145) : new Color(235, 22, 54),
                    peakAlpha: isPerfect ? 0.36f : 0.26f,
                    fadeInTicks: 2,
                    fadeOutTicks: 20,
                    worldCenter: Player.MountedCenter
                );

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Player.MountedCenter,
                    Main.rand.NextVector2Unit(),
                    isPerfect ? 18f : 12f,
                    16f,
                    14,
                    1800f
                ));
            }

            // 1. Основная оккультная волна (ai0 = 0, ai1 = streak, ai2 = isPerfect)
            Projectile.NewProjectile(
                Player.GetSource_Misc("helluvia01:GolgothasCadence"),
                Player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<OccultShockwaveProj>(),
                waveDamage,
                Wheel.PendingKnockBack,
                Player.whoAmI,
                ai0: 0f,
                ai1: _crescendoStreak,
                ai2: isPerfect ? 1f : 0f
            );

            // 2. Направленный оккультный разрез в сторону курсора при идеальном попадании
            if (isPerfect)
            {
                Vector2 aimDir = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
                int slashDamage = Math.Max(1, (int)MathF.Round(waveDamage * GolgothasCadencePerk.PerfectSlashDamageRatio));

                Projectile.NewProjectile(
                    Player.GetSource_Misc("helluvia01:GolgothasPerfectSlash"),
                    Player.MountedCenter + aimDir * 36f,
                    aimDir * 34f,
                    ModContent.ProjectileType<OccultCadenceSlashProj>(),
                    slashDamage,
                    Wheel.PendingKnockBack * 1.25f,
                    Player.whoAmI
                );
            }
        }

        private void BreakCadence(int disarmTicks, string message)
        {
            _disarmTicks = Math.Max(_disarmTicks, disarmTicks);
            _crescendoStreak = 0;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -0.35f, Volume = 0.95f }, Player.Center);

                ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: -0.90f, radius: 1.25f, decay: 0.04f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: new Color(90, 5, 18),
                    peakAlpha: 0.45f,
                    fadeInTicks: 2,
                    fadeOutTicks: 32,
                    worldCenter: Player.MountedCenter
                );

                CombatText.NewText(Player.Hitbox, new Color(240, 45, 70), message, dramatic: true);
            }
        }

        /// <summary>
        /// Синергия с Xaeph's Mirror: по завершении первой волны выпускает вторую быструю волну
        /// и открывает ускоренный скилл-чек с широкой дугой.
        /// </summary>
        public void TriggerMirrorEchoWave(int baseWaveDamage, float knockBack)
        {
            if (!HasPerk || Player.dead || !Player.active || _disarmTicks > 0)
                return;

            if (!Player.TryGetModPlayer(out PerkPlayer pp) || pp.ActiveMirrorProfile == null)
                return;

            int echoDamage = Math.Max(1, (int)MathF.Round(baseWaveDamage * 0.65f));

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.48f, Volume = 0.8f }, Player.Center);

                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    worldCenter: Player.MountedCenter,
                    strength: 1.65f,
                    powerScale: 0.30f,
                    maxRadius: 1.15f,
                    chroma: 0.72f,
                    rise: 0.65f,
                    fall: 0.06f
                );

                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: new Color(255, 35, 95),
                    peakAlpha: 0.24f,
                    fadeInTicks: 1,
                    fadeOutTicks: 14,
                    worldCenter: Player.MountedCenter
                );
            }

            Projectile.NewProjectile(
                Player.GetSource_Misc("helluvia01:GolgothasMirrorEcho"),
                Player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<OccultShockwaveProj>(),
                echoDamage,
                knockBack * 0.8f,
                Player.whoAmI,
                ai0: 1f,
                ai1: _crescendoStreak,
                ai2: 0f
            );

            if (!Wheel.IsActive && Player.whoAmI == Main.myPlayer)
            {
                int nextNormal = Math.Max(1, (int)MathF.Round(_lastPerfectWaveDamage * (GolgothasCadencePerk.NormalWaveDpsMultiplier / GolgothasCadencePerk.PerfectWaveDpsMultiplier)));
                Wheel.Start(nextNormal, _lastPerfectWaveDamage, knockBack, _lastEffectiveUseTime, speedMultiplier: 1.18f);
            }
        }
    }

    public sealed class GolgothasCadenceWheelSystem : ModSystem
    {
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int cursorIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Cursor"));
            if (cursorIndex == -1)
                cursorIndex = layers.Count;

            layers.Insert(cursorIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Diabolical Cadence Overlays",
                delegate
                {
                    Player player = Main.LocalPlayer;

                    // 1. Сужение обзора (чёрно-багровая виньетка по краям экрана при росте серии Крещендо)
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out GolgothasCadencePlayer gp)
                        && gp.CrescendoStreak > 0)
                    {
                        DrawCrescendoVignette(Main.spriteBatch, gp.CrescendoStreak);
                    }

                    // 2. Пост-шейдерные крест-звёзды активных оккультных волн (не размазываются варпом)
                    int shockwaveType = ModContent.ProjectileType<OccultShockwaveProj>();
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile proj = Main.projectile[i];
                        if (proj.active && proj.type == shockwaveType && proj.ModProjectile is OccultShockwaveProj wave)
                        {
                            Vector2 waveScreen = Vector2.Transform(
                                proj.Center - Main.screenPosition,
                                Main.GameViewMatrix.ZoomMatrix
                            ) / Main.UIScale;

                            wave.DrawPostShaderFlare(waveScreen);
                        }
                    }

                    // 3. Колесо скилл-чека вокруг игрока
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out GolgothasCadencePlayer gpWheel)
                        && gpWheel.Wheel.IsActive)
                    {
                        Vector2 uiCenter = Vector2.Transform(
                            player.MountedCenter - Main.screenPosition,
                            Main.GameViewMatrix.ZoomMatrix
                        ) / Main.UIScale;

                        gpWheel.Wheel.Draw(Main.spriteBatch, uiCenter);
                    }

                    return true;
                },
                InterfaceScaleType.UI
            ));
        }

        private static void DrawCrescendoVignette(SpriteBatch sb, int streak)
        {
            float intensity = MathHelper.Clamp(streak / (float)GolgothasCadencePerk.MaxCrescendoStreak, 0f, 1f);
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * (6f + streak * 1.4f));
            float alpha = (0.14f + 0.42f * intensity) * pulse;

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 origin = bloom.Size() * 0.5f;
            float w = Main.screenWidth;
            float h = Main.screenHeight;

            Color edgeBlack = new(5, 0, 2);
            Color edgeCrimson = new(140, 10, 28);

            // 4 угловых и 4 бортовых мягких затемнения, сжимающих периферийный обзор
            Vector2[] anchors =
            {
                new(0f, 0f), new(w, 0f), new(0f, h), new(w, h),
                new(w * 0.5f, -h * 0.15f), new(w * 0.5f, h * 1.15f),
                new(-w * 0.15f, h * 0.5f), new(w * 1.15f, h * 0.5f)
            };

            float blobDiam = MathF.Max(w, h) * MathHelper.Lerp(0.65f, 1.08f, intensity);
            for (int i = 0; i < anchors.Length; i++)
            {
                sb.Draw(
                    bloom, anchors[i], null,
                    EffectDrawing.Surface(edgeBlack, alpha),
                    0f, origin, blobDiam / bloom.Width,
                    SpriteEffects.None, 0f
                );
                sb.Draw(
                    bloom, anchors[i], null,
                    EffectDrawing.Emission(edgeCrimson, alpha * 0.35f),
                    0f, origin, (blobDiam * 0.82f) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }
            int slashType = ModContent.ProjectileType<OccultCadenceSlashProj>();
                    float zoomScale = Main.GameViewMatrix.Zoom.X / Main.UIScale;
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile proj = Main.projectile[i];
                        if (proj.active && proj.type == slashType && proj.ModProjectile is OccultCadenceSlashProj slash)
                        {
                            Vector2 slashScreen = Vector2.Transform(
                                proj.Center - Main.screenPosition,
                                Main.GameViewMatrix.ZoomMatrix
                            ) / Main.UIScale;

                            slash.DrawPostShaderSlash(slashScreen, zoomScale);
                        }
                    }
        }
    }
}
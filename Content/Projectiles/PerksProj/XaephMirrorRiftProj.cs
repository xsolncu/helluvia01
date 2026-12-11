#nullable enable
using System;
using helluvia01.Content.Effects;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Perks;



namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class XaephMirrorRiftProj : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.ShadowBeamHostile;

        // 120 тиков = ровно 2 секунды телеграфа перед вылетом снаряда
        public const int TelegraphTicks = 120;
        private const int FlashTailTicks = 10;

        public float OrigAi0 { get; set; }
        public float OrigAi1 { get; set; }
        public float OrigAi2 { get; set; }
        public float OrigKnockBack { get; set; }
        public int OrigOwner { get; set; } = Main.myPlayer;

        private bool _fired;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
        }

        public override void SetDefaults()
        {
            Projectile.width = 24;
            Projectile.height = 24;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = TelegraphTicks + FlashTailTicks;
            Projectile.penetrate = -1;
        }

        public override bool? CanDamage() => false;

        public override void AI()
        {
            int age = (TelegraphTicks + FlashTailTicks) - Projectile.timeLeft;
            float angle = Projectile.ai[1];
            Vector2 dir = angle.ToRotationVector2();

            // 1. Фаза накопления чёрно-багряной дымки (0 .. 120 тиков = 2.0 сек)
            if (age < TelegraphTicks)
            {
                if (!Main.dedServ)
                {
                    float progress = age / (float)TelegraphTicks;

                    // Чёрно-багровая дымка вокруг точки разлома
                    if (age % 2 == 0)
                    {
                        ParticleSystemStyle riftSmoke = ParticlePresets.AbyssAsh with
                        {
                            Drag = 0.92f,
                            MainOpacity = 0.88f,
                            CoreOpacity = 0.82f
                        };

                        Vector2 offset = Main.rand.NextVector2Circular(26f * (1.15f - 0.35f * progress), 26f * (1.15f - 0.35f * progress));
                        Vector2 swirl = new Vector2(-offset.Y, offset.X) * 0.08f - offset * 0.04f;

                        ParticleSystem.Spawn(
                            riftSmoke,
                            Projectile.Center + offset,
                            swirl,
                            scaleMult: MathHelper.Lerp(1.15f, 1.75f, progress),
                            lifetimeOverride: 24
                        );
                    }

                    // Багровые искры, стягивающиеся к центру портала и показывающие вектор выстрела
                    if (age % 4 == 0)
                    {
                        Vector2 spawnOff = Main.rand.NextVector2CircularEdge(34f, 34f);
                        ParticleSystem.Spawn(
                            ParticlePresets.CrimsonStar,
                            Projectile.Center + spawnOff,
                            -spawnOff * 0.085f + dir * 1.4f,
                            scaleMult: 0.85f + 0.35f * progress,
                            lifetimeOverride: 14
                        );
                    }

                    Lighting.AddLight(Projectile.Center, new Vector3(0.65f, 0.06f, 0.14f) * (0.4f + 0.6f * progress));
                }
                return;
            }

            // 2. Момент вылета снаряда (ровно на 120-м тике)
            if (!_fired)
            {
                _fired = true;
                ReleaseMirroredProjectile(dir);
            }
        }

        private void ReleaseMirroredProjectile(Vector2 dir)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.35f, Volume = 0.55f }, Projectile.Center);

                // Короткий выброс багровых игл вдоль вектора вылета
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    Projectile.Center,
                    count: 7,
                    minSpeed: 3f,
                    maxSpeed: 9f,
                    minScale: 0.75f,
                    maxScale: 1.15f
                );
            }

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int projType = (int)Projectile.ai[0];
            float speed = Projectile.ai[2];
            Vector2 vel = dir * speed;

            var source = new EntitySource_Misc("DiabolicalMirrorClone");
            int idx = Projectile.NewProjectile(
                source,
                Projectile.Center,
                vel,
                projType,
                Projectile.damage,
                OrigKnockBack,
                OrigOwner,
                OrigAi0,
                OrigAi1,
                OrigAi2
            );

            if (idx >= 0 && idx < Main.maxProjectiles)
            {
                Projectile clone = Main.projectile[idx];
                clone.rotation = vel.ToRotation();
                clone.netUpdate = true;

                var g = clone.GetGlobalProjectile<DiabolicalMirrorGlobalProjectile>();
                g.MarkAsHostileMirrorClone();
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Main.dedServ)
                return false;

            int age = (TelegraphTicks + FlashTailTicks) - Projectile.timeLeft;
            Vector2 screenPos = Projectile.Center - Main.screenPosition;
            float angle = Projectile.ai[1];

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;

            Color pitchBlack = new(8, 0, 3);
            Color crimsonGlow = new(235, 22, 52);
            Color hotCore = new(255, 195, 210);

            if (age < TelegraphTicks)
            {
                float t = age / (float)TelegraphTicks;
                float fadeIn = MathHelper.Clamp(age / 14f, 0f, 1f);
                float pulse = 0.88f + 0.12f * MathF.Sin(age * 0.35f);

                // Тёмное ядро дымки
                float darkDiam = MathHelper.Lerp(34f, 64f, t) * pulse;
                Main.EntitySpriteDraw(
                    bloom, screenPos, null,
                    EffectDrawing.Surface(pitchBlack, 0.85f * fadeIn),
                    0f, bloom.Size() * 0.5f, darkDiam / bloom.Width,
                    SpriteEffects.None, 0f
                );

                // Багровое свечение портала
                float glowDiam = MathHelper.Lerp(44f, 82f, t) * pulse;
                Main.EntitySpriteDraw(
                    bloom, screenPos, null,
                    EffectDrawing.Emission(crimsonGlow, (0.35f + 0.45f * t) * fadeIn),
                    0f, bloom.Size() * 0.5f, glowDiam / bloom.Width,
                    SpriteEffects.None, 0f
                );

                // Тонкий прицельный луч-индикатор направления вылета (усиливается к концу 2-й секунды)
                float lineAlpha = MathF.Pow(t, 1.6f) * 0.72f;
                if (lineAlpha > 0.02f)
                {
                    float lineLen = MathHelper.Lerp(40f, 150f, t);
                    Vector2 linePos = screenPos + angle.ToRotationVector2() * (lineLen * 0.45f);
                    Main.EntitySpriteDraw(
                        diamond, linePos, null,
                        EffectDrawing.Emission(crimsonGlow, lineAlpha),
                        angle, diamond.Size() * 0.5f,
                        new Vector2(lineLen / diamond.Width, 3.2f / diamond.Height),
                        SpriteEffects.None, 0f
                    );
                }
            }
            else
            {
                // Небольшая яркая вспышка glow в момент вылета снаряда (10 тиков)
                float flashT = (age - TelegraphTicks) / (float)FlashTailTicks;
                float flashAlpha = MathF.Pow(1f - flashT, 1.5f);

                Main.EntitySpriteDraw(
                    bloom, screenPos, null,
                    EffectDrawing.Emission(crimsonGlow, 0.90f * flashAlpha),
                    0f, bloom.Size() * 0.5f, (115f * (0.7f + 0.5f * flashT)) / bloom.Width,
                    SpriteEffects.None, 0f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: screenPos,
                    forwardRotation: angle,
                    progress: flashT,
                    maxLengthPx: 110f,
                    maxThicknessPx: 14f,
                    darkColor: pitchBlack,
                    glowColor: crimsonGlow,
                    coreColor: hotCore,
                    opacity: 0.95f,
                    crossRatio: 0.45f
                );
            }

            return false;
        }
    }
}
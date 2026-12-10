#nullable enable
using System;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public enum ParticleShape : byte
{
    Needle,       // Вытянутая скоростная искра, тянущаяся по вектору полёта
    StarShard,    // 4-лучевой острый кристалл/звезда
    DiamondFlake, // Острый узкий осколок или уголёк (для пепла, осколков, лепестков)
    Orb,          // Мягкая светящаяся сфера с плотным ядром
    ShockRing     // Расширяющееся ударное микрокольцо
}

public sealed record ParticleSystemStyle
{
    public ParticleShape Shape { get; init; } = ParticleShape.Needle;
    public Color DarkColor { get; init; } = new(20, 4, 8);
    public Color MainColor { get; init; } = Color.White;
    public Color CoreColor { get; init; } = Color.White;

    public float DarkOpacity { get; init; } = 0.75f;
    public float MainOpacity { get; init; } = 0.95f;
    public float CoreOpacity { get; init; } = 0.90f;

    public float Scale { get; init; } = 1.0f;
    public float EndScaleRatio { get; init; } = 0.55f;
    public int Lifetime { get; init; } = 24;
    public float Drag { get; init; } = 0.94f;
    public float Gravity { get; init; } = 0f;

    public bool AlignToVelocity { get; init; } = true;
    public float AngularVelocity { get; init; } = 0f;
    public float StretchBySpeed { get; init; } = 4.5f;
    public bool BloomHalo { get; init; } = false;
}

public static class ParticlePresets
{
    // Багрово-чёрная линейка для Лонгина и кровавых эффектов
    public static readonly ParticleSystemStyle CrimsonNeedle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(28, 2, 7),
        MainColor = new Color(220, 18, 42),
        CoreColor = new Color(255, 195, 205),
        Lifetime = 20,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle CrimsonStar = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(26, 2, 6),
        MainColor = new Color(215, 16, 40),
        CoreColor = new Color(255, 215, 225),
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 25,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AbyssAsh = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 0, 2),
        MainColor = new Color(185, 14, 34),
        CoreColor = new Color(255, 110, 130),
        DarkOpacity = 0.96f,
        CoreOpacity = 0f, // Инвертированный стиль: чёрное ядро в багровой кромке
        AlignToVelocity = false,
        AngularVelocity = 0.10f,
        Gravity = -0.04f,
        Lifetime = 30,
        Drag = 0.95f
    };

    // Солнечная линейка (например, для SolarisExecutioner)
    public static readonly ParticleSystemStyle SolarSpark = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(38, 15, 4),
        MainColor = new Color(255, 175, 40),
        CoreColor = new Color(255, 250, 210),
        Lifetime = 22,
        Drag = 0.93f
    };
}

public sealed class ParticleSystem : ModSystem
{
    private struct ActiveParticle
    {
        public bool Active;
        public ParticleSystemStyle Style;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float AngularVelocity;
        public float ScaleMult;
        public int Age;
        public int MaxAge;
    }

    private const int MaxParticles = 1400;
    private static readonly ActiveParticle[] Pool = new ActiveParticle[MaxParticles];
    private static int _cursor;

    public override void Load()
    {
        On_Main.DrawDust += DrawParticlesAfterDust;
    }

    public override void ClearWorld() => Array.Clear(Pool, 0, Pool.Length);

    public override void Unload()
    {
        On_Main.DrawDust -= DrawParticlesAfterDust;
        Array.Clear(Pool, 0, Pool.Length);
    }

    public static void Spawn(
        ParticleSystemStyle style,
        Vector2 position,
        Vector2 velocity,
        float scaleMult = 1.0f,
        int? lifetimeOverride = null,
        float? initialRotation = null)
    {
        if (Main.dedServ)
            return;

        float rot = initialRotation
            ?? (style.AlignToVelocity && velocity.LengthSquared() > 0.001f
                ? velocity.ToRotation()
                : Main.rand.NextFloat(MathHelper.TwoPi));

        float spin = style.AngularVelocity != 0f
            ? Main.rand.NextFloat(-style.AngularVelocity, style.AngularVelocity)
            : 0f;

        ActiveParticle p = new()
        {
            Active = true,
            Style = style,
            Position = position,
            Velocity = velocity,
            Rotation = rot,
            AngularVelocity = spin,
            ScaleMult = scaleMult,
            Age = 0,
            MaxAge = Math.Max(3, lifetimeOverride ?? style.Lifetime)
        };

        for (int i = 0; i < MaxParticles; i++)
        {
            int idx = (_cursor + i) % MaxParticles;
            if (!Pool[idx].Active)
            {
                Pool[idx] = p;
                _cursor = (idx + 1) % MaxParticles;
                return;
            }
        }

        Pool[_cursor] = p;
        _cursor = (_cursor + 1) % MaxParticles;
    }

    public static void SpawnBurst(
        ParticleSystemStyle style,
        Vector2 center,
        int count,
        float minSpeed,
        float maxSpeed,
        float minScale = 0.85f,
        float maxScale = 1.25f)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < count; i++)
        {
            float angle = (MathHelper.TwoPi * i / Math.Max(1, count)) + Main.rand.NextFloat(-0.25f, 0.25f);
            Vector2 vel = angle.ToRotationVector2() * Main.rand.NextFloat(minSpeed, maxSpeed);
            Spawn(style, center, vel, Main.rand.NextFloat(minScale, maxScale));
        }
    }

    public override void PostUpdateDusts()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxParticles; i++)
        {
            ref ActiveParticle p = ref Pool[i];
            if (!p.Active)
                continue;

            p.Age++;
            if (p.Age >= p.MaxAge)
            {
                p.Active = false;
                continue;
            }

            ParticleSystemStyle s = p.Style;
            p.Position += p.Velocity;
            p.Velocity *= s.Drag;
            p.Velocity.Y += s.Gravity;

            if (s.AlignToVelocity && p.Velocity.LengthSquared() > 0.04f)
                p.Rotation = p.Velocity.ToRotation();
            else
                p.Rotation += p.AngularVelocity;
        }
    }

    private static void DrawParticlesAfterDust(On_Main.orig_DrawDust orig, Main self)
    {
        orig(self);

        if (Main.dedServ)
            return;

        // Когда ScreenPostProcessSystem активен, он сам рисует ParticleSystem.DrawAll(sb) поверх ч/б и искажений мира
        if (ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        DrawAll(sb);
        sb.End();
    }

    public static void DrawAll(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;

        Vector2 diamondOrigin = diamond.Size() * 0.5f;
        Vector2 starOrigin = star.Size() * 0.5f;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 ringOrigin = ring.Size() * 0.5f;

        for (int i = 0; i < MaxParticles; i++)
        {
            ref readonly ActiveParticle p = ref Pool[i];
            if (!p.Active)
                continue;

            Vector2 screenPos = p.Position - Main.screenPosition;
            if (screenPos.X < -220f || screenPos.X > Main.screenWidth + 220f ||
                screenPos.Y < -220f || screenPos.Y > Main.screenHeight + 220f)
                continue;

            ParticleSystemStyle s = p.Style;
            float life = p.Age / (float)p.MaxAge;
            float fade = s.Shape == ParticleShape.ShockRing
                ? (1f - life)
                : MathF.Sin(MathF.Pow(life, 0.55f) * MathHelper.Pi);
            float scale = s.Scale * p.ScaleMult * MathHelper.Lerp(1f, s.EndScaleRatio, life);

            switch (s.Shape)
            {
                case ParticleShape.Needle:
                {
                    float speed = p.Velocity.Length();
                    float len = (26f + speed * s.StretchBySpeed) * scale;
                    float thick = 3.2f * scale;

                    if (s.DarkOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Surface(s.DarkColor, s.DarkOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2((len * 1.2f) / diamond.Width, (thick * 1.6f) / diamond.Height),
                            SpriteEffects.None, 0f);
                    if (s.MainOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(s.MainColor, s.MainOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2(len / diamond.Width, thick / diamond.Height),
                            SpriteEffects.None, 0f);
                    if (s.CoreOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(s.CoreColor, s.CoreOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2((len * 0.72f) / diamond.Width, (thick * 0.35f) / diamond.Height),
                            SpriteEffects.None, 0f);
                    break;
                }

                case ParticleShape.StarShard:
                {
                    float span = 22f * scale;
                    float thick = 5.2f * scale;

                    if (s.BloomHalo)
                        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(s.MainColor, 0.38f * fade),
                            0f, bloomOrigin, (span * 0.95f) / bloom.Width, SpriteEffects.None, 0f);

                    for (int arm = 0; arm < 2; arm++)
                    {
                        float rot = p.Rotation + arm * MathHelper.PiOver2;
                        if (s.DarkOpacity > 0f)
                            sb.Draw(star, screenPos, null, EffectDrawing.Surface(s.DarkColor, s.DarkOpacity * fade),
                                rot, starOrigin, new Vector2((span * 1.15f) / star.Width, (thick * 1.4f) / star.Height),
                                SpriteEffects.None, 0f);
                        if (s.MainOpacity > 0f)
                            sb.Draw(star, screenPos, null, EffectDrawing.Emission(s.MainColor, s.MainOpacity * fade),
                                rot, starOrigin, new Vector2(span / star.Width, thick / star.Height),
                                SpriteEffects.None, 0f);
                        if (s.CoreOpacity > 0f)
                            sb.Draw(star, screenPos, null, EffectDrawing.Emission(s.CoreColor, s.CoreOpacity * fade),
                                rot, starOrigin, new Vector2((span * 0.72f) / star.Width, (thick * 0.34f) / star.Height),
                                SpriteEffects.None, 0f);
                    }
                    break;
                }

                case ParticleShape.DiamondFlake:
                {
                    float len = 16f * scale;
                    float thick = 5.5f * scale;
                    if (s.MainOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(s.MainColor, s.MainOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2((len * 1.35f) / diamond.Width, (thick * 1.35f) / diamond.Height),
                            SpriteEffects.None, 0f);
                    if (s.DarkOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Surface(s.DarkColor, s.DarkOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2(len / diamond.Width, thick / diamond.Height),
                            SpriteEffects.None, 0f);
                    if (s.CoreOpacity > 0f)
                        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(s.CoreColor, s.CoreOpacity * fade),
                            p.Rotation, diamondOrigin, new Vector2((len * 0.65f) / diamond.Width, (thick * 0.55f) / diamond.Height),
                            SpriteEffects.None, 0f);
                    break;
                }

                case ParticleShape.Orb:
                {
                    float diam = 18f * scale;
                    if (s.DarkOpacity > 0f)
                        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(s.DarkColor, s.DarkOpacity * fade),
                            0f, bloomOrigin, (diam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                    if (s.MainOpacity > 0f)
                        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(s.MainColor, s.MainOpacity * fade),
                            0f, bloomOrigin, diam / bloom.Width, SpriteEffects.None, 0f);
                    if (s.CoreOpacity > 0f)
                        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(s.CoreColor, s.CoreOpacity * fade),
                            0f, bloomOrigin, (diam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);
                    break;
                }

                case ParticleShape.ShockRing:
                {
                    float diam = MathHelper.Lerp(10f, 95f, MathF.Pow(life, 0.5f)) * s.Scale * p.ScaleMult;
                    if (s.MainOpacity > 0f)
                        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(s.MainColor, s.MainOpacity * fade),
                            p.Rotation, ringOrigin, diam / ring.Width, SpriteEffects.None, 0f);
                    if (s.CoreOpacity > 0f)
                        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(s.CoreColor, s.CoreOpacity * fade),
                            -p.Rotation, ringOrigin, (diam * 0.92f) / ring.Width, SpriteEffects.None, 0f);
                    break;
                }
            }
        }
    }
}
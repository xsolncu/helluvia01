#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? HelluviaFlagshipSlash3DShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipSlash3D");

    public static Effect? HelluviaFlagshipSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipSlashDissolve");

    public static Effect? HelluviaFlagshipDenseSmokeShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipDenseSmoke");

    public static Effect? HelluviaFlagshipContourMistShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipContourMist");

    public static Effect? HelluviaFlagshipHorizonRiftShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipHorizonRift");

    public static Effect? HelluviaFlagshipPlungePressureShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipPlungePressure");

    public static Effect? HelluviaFlagshipWhiteStarfieldShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipWhiteStarfield");

    public static Effect? HelluviaFlagshipGothicCrossShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipGothicCross");

    public static Effect? HelluviaFlagshipDimensionCutShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipDimensionCut");

    public static Effect? HelluviaFlagshipAbyssBeamShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipAbyssBeam");

    public static Effect? HelluviaFlagshipAlchemyCircleShader =>
        GetShader("helluvia01/Content/Effects/HelluviaFlagshipAlchemyCircle");

    public static readonly ParticleSystemStyle HelluviaAbyssSmokeOrb = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(3, 0, 2),
        MainColor = new Color(18, 2, 6),
        CoreColor = new Color(148, 8, 22),
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle HelluviaRubyEmber = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(14, 1, 4),
        MainColor = new Color(224, 12, 30),
        CoreColor = new Color(255, 76, 86),
        BloomHalo = false,
        Lifetime = 21,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle HelluviaObsidianShard = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(4, 0, 3),
        MainColor = new Color(168, 8, 24),
        CoreColor = new Color(255, 36, 54),
        AlignToVelocity = false,
        AngularVelocity = 0.30f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.88f
    };

    public static readonly ParticleSystemStyle HelluviaVoidNeedle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(2, 0, 2),
        MainColor = new Color(8, 1, 4),
        CoreColor = new Color(138, 8, 22),
        BloomHalo = false,
        Lifetime = 17,
        Drag = 0.88f,
        StretchBySpeed = 8.8f
    };

    public static readonly ParticleSystemStyle HelluviaScarletNeedle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(14, 1, 4),
        MainColor = new Color(228, 12, 28),
        CoreColor = new Color(255, 86, 94),
        Lifetime = 16,
        Drag = 0.87f,
        StretchBySpeed = 9.4f
    };

    public static void PlayHelluviaFlagshipSlashSound(Vector2 worldPos, float pitchShift = 0f, float volume = 0.96f, bool isHeavy = false)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Math.Clamp(-0.28f + pitchShift, -0.85f, 0.45f), Volume = volume * 0.96f }, worldPos);
        if (isHeavy)
        {
            SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = Math.Clamp(-0.34f + pitchShift * 0.5f, -0.85f, 0.35f), Volume = volume * 0.92f }, worldPos);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = Math.Clamp(-0.24f + pitchShift * 0.5f, -0.85f, 0.35f), Volume = volume * 0.88f }, worldPos);
        }
    }

    /// <summary>
    /// Выпускает плотный веер `parallaxNeedle`: ~74% глубоких УГОЛЬНО-ЧЁРНЫХ игл + ~26% ЧИСТО-АЛЫХ рубиновых игл!
    /// </summary>
    public static void SpawnHelluviaFlagshipNeedleWave(
        Vector2 originWorld,
        int count,
        float minSpeed,
        float maxSpeed,
        float lengthScale = 1.32f,
        float? coneAngle = null,
        float coneSpread = MathHelper.TwoPi)
    {
        if (Main.dedServ || count <= 0)
            return;

        int blackCount = Math.Max(2, (int)MathF.Round(count * 0.74f));
        int scarletCount = Math.Max(1, count - blackCount);

        SpawnParallaxNeedleWave(
            originWorld,
            blackCount,
            minSpeed,
            maxSpeed,
            new Color(3, 0, 2),
            new Color(48, 3, 10),
            0.88f,
            9,
            19,
            lengthScale * 1.08f,
            coneAngle: coneAngle,
            coneSpread: coneSpread
        );

        SpawnParallaxNeedleWave(
            originWorld,
            scarletCount,
            minSpeed * 1.06f,
            maxSpeed * 1.12f,
            new Color(220, 10, 26),
            new Color(255, 62, 74),
            0.87f,
            8,
            16,
            lengthScale * 0.98f,
            coneAngle: coneAngle,
            coneSpread: coneSpread
        );

        int extraCnt = Math.Max(3, count / 2);
        for (int i = 0; i < extraCnt; i++)
        {
            float ang = coneAngle.HasValue
                ? coneAngle.Value + Main.rand.NextFloat(-coneSpread * 0.5f, coneSpread * 0.5f)
                : Main.rand.NextFloat(MathHelper.TwoPi);
            float spd = Main.rand.NextFloat(minSpeed * 0.45f, maxSpeed * 0.62f);
            ParticleSystem.Spawn(
                (i % 4 == 0) ? HelluviaScarletNeedle : HelluviaVoidNeedle,
                originWorld + Main.rand.NextVector2Circular(12f, 12f),
                ang.ToRotationVector2() * spd,
                scaleMult: Main.rand.NextFloat(0.88f, 1.44f) * lengthScale,
                lifetimeOverride: Main.rand.Next(12, 20)
            );
        }
    }

    /// <summary>
    /// Втягивает чёрные и алые иглы `parallaxNeedle` со всех сторон прямо в центр меча/игрока (для 0.3с паузы Навыка 1)!
    /// </summary>
    public static void SpawnInwardHelluviaNeedles(
        Vector2 targetWorld,
        int count,
        float minRadiusPx = 68f,
        float maxRadiusPx = 185f,
        float scaleMult = 1.18f)
    {
        if (Main.dedServ || count <= 0)
            return;

        Color blkPri = new(4, 0, 3);
        Color blkRim = new(56, 4, 12);
        Color redPri = new(220, 10, 26);
        Color redCore = new(255, 72, 84);

        for (int i = 0; i < count; i++)
        {
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            float dist = Main.rand.NextFloat(minRadiusPx, maxRadiusPx);
            Vector2 spawnPos = targetWorld + ang.ToRotationVector2() * dist;
            Vector2 inDir = (targetWorld - spawnPos).SafeNormalize(Vector2.UnitX);
            int life = Main.rand.Next(7, 12);
            float spd = Math.Clamp((dist / Math.Max(4, life)) * 1.42f, 9f, 28f);
            bool isScarlet = (i % 3 == 0);

            SpawnParallaxNeedleWave(
                spawnPos, 1,
                spd * 0.92f, spd * 1.08f,
                isScarlet ? redPri : blkPri,
                isScarlet ? redCore : blkRim,
                0.92f, life, life + 1, scaleMult * Main.rand.NextFloat(0.85f, 1.22f),
                coneAngle: inDir.ToRotation(), coneSpread: 0.06f
            );
        }
    }

    public static void SpawnHelluviaFlagshipBurst(Vector2 centerWorld, int count = 18, float minSpeed = 5f, float maxSpeed = 24f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 5) switch
            {
                0 => HelluviaAbyssSmokeOrb,
                1 => HelluviaVoidNeedle,
                2 => HelluviaRubyEmber,
                3 => HelluviaObsidianShard,
                _ => HelluviaScarletNeedle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.72f, 1.48f), Main.rand.Next(13, 24));
        }
    }

    public static void DrawHelluviaSwordInWorld(
        SpriteBatch sb,
        Vector2 handWorld,
        float bladeWorldAngle,
        float scale,
        bool flipHorizontal,
        Color lightColor,
        float glowBoost = 1.0f,
        float shadowAlpha = 0.88f)
    {
        if (Main.dedServ)
            return;

        Texture2D tex = Texture(global::helluvia01.Content.Items.Weapons.Melee.HelluviaSovereignBlade.AssetPath).Value;
        Texture2D glow = Texture(global::helluvia01.Content.Items.Weapons.Melee.HelluviaSovereignBlade.GlowAssetPath).Value;

        const float rawGripX = 41f;
        const float rawGripY = 214f;
        Vector2 origin = new(flipHorizontal ? (tex.Width - rawGripX) : rawGripX, rawGripY);
        float drawRot = flipHorizontal
            ? (bladeWorldAngle + 3f * MathHelper.PiOver4)
            : (bladeWorldAngle + MathHelper.PiOver4);
        SpriteEffects fx = flipHorizontal ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 scr = handWorld - Main.screenPosition;

        if (shadowAlpha > 0.02f)
        {
            Color shCol = Surface(new Color(3, 0, 2), shadowAlpha);
            sb.Draw(tex, scr + new Vector2(2.4f, 0f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(-2.4f, 0f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(0f, 2.4f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(0f, -2.4f), null, shCol, drawRot, origin, scale, fx, 0f);
        }

        sb.Draw(tex, scr, null, lightColor, drawRot, origin, scale, fx, 0f);
        sb.Draw(glow, scr, null, Emission(new Color(224, 12, 28), 1.85f * glowBoost), drawRot, origin, scale, fx, 0f);
        sb.Draw(glow, scr, null, Emission(new Color(255, 42, 62), 0.92f * glowBoost), drawRot, origin, scale, fx, 0f);

        Vector2 rubyWorld = handWorld + bladeWorldAngle.ToRotationVector2() * (48f * scale);
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, rubyWorld - Main.screenPosition, null, Emission(new Color(240, 14, 34), 0.42f * glowBoost), 0f, bloom.Size() * 0.5f, (44f * scale) / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawHelluviaFlagshipSlash3D(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float surge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(56, 2, 10);
        Color pureScarlet = new(216, 8, 24);
        Color rubyFlash = new(255, 22, 44);
        Color rubyGlint = new(255, 88, 96);

        float finalOp = Math.Clamp(opacity * 0.92f, 0f, 1f);

        Effect? fx = HelluviaFlagshipSlash3DShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.28f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());
            fx.Parameters["uRubyGlint"]?.SetValue(rubyGlint.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, voidBlack, pureScarlet, rubyFlash, transformMatrix);
    }

    public static void DrawHelluviaFlagshipSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(56, 2, 10);
        Color pureScarlet = new(216, 8, 24);
        Color rubyFlash = new(255, 22, 44);

        float finalOp = Math.Clamp(opacity * 0.90f, 0f, 1f);

        Effect? fx = HelluviaFlagshipSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.28f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp * (1f - dissolve01), 0.4f, seed, voidBlack, pureScarlet, rubyFlash, transformMatrix);
    }

    public static void DrawHelluviaFlagshipDenseSmoke(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float progress01,
        float opacity,
        float seed,
        Vector2 flowDir = default,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(58, 2, 10);
        Color pureScarlet = new(214, 8, 24);
        Color rubyFlash = new(255, 28, 46);

        Vector2 f = flowDir.LengthSquared() > 0.001f ? Vector2.Normalize(flowDir) : new Vector2(0f, -1f);

        Effect? fx = HelluviaFlagshipDenseSmokeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uFlowDirX"]?.SetValue(f.X);
            fx.Parameters["uFlowDirY"]?.SetValue(f.Y);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        float fd = (1f - progress01) * opacity * 0.55f;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Surface(voidBlack, fd), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует аккуратный контурный чёрно-алый туман строго ПО КОНТУРУ персонажа (`HelluviaFlagshipContourMist.fx`),
    /// не заслоняя сам спрайт игрока!
    /// </summary>
    public static void DrawHelluviaFlagshipContourMist(
        SpriteBatch sb,
        Vector2 playerCenterWorld,
        float widthPx,
        float heightPx,
        float opacity,
        float seed,
        Vector2 flowDir = default,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(58, 2, 10);
        Color pureScarlet = new(216, 8, 24);
        Color rubyFlash = new(255, 28, 46);

        Vector2 f = flowDir.LengthSquared() > 0.001f ? Vector2.Normalize(flowDir) : new Vector2(0f, -1f);

        Effect? fx = HelluviaFlagshipContourMistShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uFlowDirX"]?.SetValue(f.X);
            fx.Parameters["uFlowDirY"]?.SetValue(f.Y);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());

            DrawShaderQuad(sb, fx, playerCenterWorld, 0f, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawHelluviaFlagshipDenseSmoke(sb, playerCenterWorld, widthPx * 0.85f, heightPx * 0.85f, 0f, 0.25f, opacity * 0.45f, seed, f, transformMatrix);
    }

    /// <summary>
    /// Рисует горизонтальный или наклонный пространственный разрыв затмения (`HelluviaFlagshipHorizonRift.fx`, Навык 2 & Финишер)!
    /// </summary>
    public static void DrawHelluviaFlagshipHorizonRift(
        SpriteBatch sb,
        Vector2 centerWorld,
        float widthPx,
        float heightPx,
        float rotation,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(56, 2, 10);
        Color pureScarlet = new(216, 8, 24);
        Color rubyFlash = new(255, 24, 46);

        Effect? fx = HelluviaFlagshipHorizonRiftShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawSharpCrossFlare(centerWorld - Main.screenPosition, rotation, progress01, widthPx * 0.85f, heightPx * 0.14f, voidBlack, pureScarlet, rubyFlash, opacity * (1f - progress01), 0.12f);
    }

    /// <summary>
    /// Рисует V-образный вертикальный напор пламени и контр-дыма для Навыка 3 (`HelluviaFlagshipPlungePressure.fx`):
    /// красные языки пламени поверх чёрного дыма + чёрные языки пламени поверх алого дыма, расходящиеся тем мощнее, чем ближе к острию!
    /// </summary>
    public static void DrawHelluviaFlagshipPlungePressure(
        SpriteBatch sb,
        Vector2 centerWorld,
        float widthPx,
        float heightPx,
        float intensity01,
        float opacity,
        float seed,
        float rotation = 0f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        Color voidBlack = new(3, 0, 2);
        Color deepCrimson = new(64, 3, 12);
        Color pureScarlet = new(224, 10, 26);
        Color rubyFlash = new(255, 32, 48);

        Effect? fx = HelluviaFlagshipPlungePressureShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uIntensity01"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uPureScarlet"]?.SetValue(pureScarlet.ToVector3());
            fx.Parameters["uRubyFlash"]?.SetValue(rubyFlash.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawHelluviaFlagshipDenseSmoke(sb, centerWorld, widthPx * 0.7f, heightPx * 0.8f, 0f, 0.22f, opacity, seed, new Vector2(0f, -1f), transformMatrix);
    }

    /// <summary>
    /// Рисует чисто-белый фон с 4 параллакс-слоями красных и чёрных звёзд разной глубины (`HelluviaFlagshipWhiteStarfield.fx`),
    /// строго в `PostDrawTiles` (ПОЗАДИ босса, игрока, креста, `s_rays` и всех партиклов)!
    /// </summary>
    public static void DrawHelluviaFlagshipWhiteStarfieldBackground(SpriteBatch sb, float seed, float opacity = 1.0f, bool invertToBlackBg = false)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle fullRect = new(0, 0, Main.screenWidth, Main.screenHeight);
        Rectangle srcRect = new(0, 0, pix.Width, pix.Height);

        // Во время двух BW-вспышек фон становится ЧИСТО-ЧЁРНЫМ с яркими белыми звёздами разной глубины!
        if (invertToBlackBg)
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            sb.Draw(pix, fullRect, srcRect, Color.Black * opacity);
            float tInv = Main.GlobalTimeWrappedHourly;
            for (int i = 0; i < 52; i++)
            {
                float depth = 0.25f + (i % 4) * 0.25f;
                float hx = MathF.Sin((i + 1) * 12.9898f + seed * 3.1f) * 43758.5453f;
                float hy = MathF.Sin((i + 1) * 78.233f + seed * 1.7f) * 28461.1234f;
                float u = hx - MathF.Floor(hx);
                float v = hy - MathF.Floor(hy);
                float px = ((u - (Main.screenPosition.X / 2200f) * depth) % 1f + 1f) % 1f * Main.screenWidth;
                float py = ((v - (Main.screenPosition.Y / 2200f) * depth) % 1f + 1f) % 1f * Main.screenHeight;
                float sz = (24f + depth * 68f) * (0.86f + 0.16f * MathF.Sin(tInv * (5f + depth * 4f) + i));
                float aStar = (0.42f + 0.58f * depth) * opacity;
                DrawSharpCrossFlare(new Vector2(px, py), 0f, 0.14f, sz, 2.2f + depth * 3.8f, Color.White, Color.White, Color.White, aStar, 0.96f);
            }
            sb.End();
            return;
        }

        Effect? fx = HelluviaFlagshipWhiteStarfieldShader;

        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uAspect"]?.SetValue(MathF.Max(1f, Main.screenWidth) / MathF.Max(1f, Main.screenHeight));
            fx.Parameters["uCamOffX"]?.SetValue(Main.screenPosition.X / 1600f);
            fx.Parameters["uCamOffY"]?.SetValue(Main.screenPosition.Y / 1600f);
            fx.Parameters["uSeed"]?.SetValue(seed);

            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(pix, fullRect, srcRect, Color.White);
            sb.End();
            return;
        }

        // Фоллбек (если .fxb ещё не пересобран): чисто-белый экран + 48 процедурных красных и чёрных звёзд разной глубины!
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
        sb.Draw(pix, fullRect, srcRect, new Color(252, 248, 250) * opacity);
        float t = Main.GlobalTimeWrappedHourly;
        Color vividRed = new(226, 10, 28);
        Color voidBlk = new(6, 1, 4);
        for (int i = 0; i < 48; i++)
        {
            float depth = 0.25f + (i % 4) * 0.25f;
            float hx = MathF.Sin((i + 1) * 12.9898f + seed * 3.1f) * 43758.5453f;
            float hy = MathF.Sin((i + 1) * 78.233f + seed * 1.7f) * 28461.1234f;
            float u = hx - MathF.Floor(hx);
            float v = hy - MathF.Floor(hy);
            float px = ((u - (Main.screenPosition.X / 2200f) * depth) % 1f + 1f) % 1f * Main.screenWidth;
            float py = ((v - (Main.screenPosition.Y / 2200f) * depth) % 1f + 1f) % 1f * Main.screenHeight;
            float sz = (22f + depth * 64f) * (0.85f + 0.18f * MathF.Sin(t * (5f + depth * 4f) + i));
            bool isRed = (i % 2 == 0);
            Color cMain = isRed ? vividRed : voidBlk;
            float aStar = (0.35f + 0.65f * depth) * opacity;
            DrawSharpCrossFlare(new Vector2(px, py), 0f, 0.14f, sz, 2.2f + depth * 3.6f, cMain, cMain, cMain, aStar, 0.96f);
        }
        sb.End();
    }

    /// <summary>
    /// Рисует ровный, не-пиксельный, полноценный готический крест (`HelluviaFlagshipGothicCross.fx`)
    /// с перекладиной точно в `hubWorld` (верхняя треть `v = 0.39`), алым контуром и светящимся ядром!
    /// </summary>
    public static void DrawHelluviaFlagshipGothicCross(
        SpriteBatch sb,
        Vector2 hubWorld,
        float widthPx,
        float heightPx,
        float ignite01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        // В шейдере узел креста расположен на v = 0.37 (а центр квада на v = 0.50),
        // поэтому сдвигаем центр квада вниз на +0.13 * heightPx, чтобы перекладина села РОВНО в hubWorld!
        Vector2 quadCenter = hubWorld + new Vector2(0f, heightPx * 0.13f);
        Effect? fx = HelluviaFlagshipGothicCrossShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uIgnite01"]?.SetValue(Math.Clamp(ignite01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);

            DrawShaderQuad(sb, fx, quadCenter, 0f, widthPx, heightPx, transformMatrix);
            return;
        }

        // Чёткий ровный фоллбек, если .fxb ещё не собран
        Vector2 hubScr = hubWorld - Main.screenPosition;
        Color voidBlk = new(6, 1, 3);
        Color vividRed = new(235, 12, 28);
        Color hotSc = new(255, 58, 72);
        DrawSharpCrossFlare(hubScr, 0f, 0.14f, widthPx * 0.85f, 22f * (0.6f + 0.4f * ignite01), voidBlk, vividRed, hotSc, opacity, 0.92f);
    }

    /// <summary>
    /// Рисует 2.5D-сплюснутое кольцо или вихрь напрямую на текущем `SpriteBatch` (нативно уважает `targetTransform` в `ScenePass` без сдвига!).
    /// </summary>
    public static void DrawHelluvia25DRingOrSwirl(
        SpriteBatch sb,
        Texture2D tex,
        Vector2 worldCenter,
        float radiusX,
        float radiusY,
        float rotation,
        Color tint)
    {
        if (Main.dedServ || radiusX <= 1f || radiusY <= 1f)
            return;

        Vector2 scr = worldCenter - Main.screenPosition;
        sb.Draw(
            tex,
            scr,
            null,
            tint,
            rotation,
            tex.Size() * 0.5f,
            new Vector2((radiusX * 2f) / tex.Width, (radiusY * 2f) / tex.Height),
            SpriteEffects.None,
            0f
        );
    }

    /// <summary>
    /// Сильно затемнённый обычный фон для Навыка 5 (`Dimension Sever`): оставляет родной мир/небо видимыми,
    /// но глубоко затемняет их обсидиановой завесой (строго в `PostDrawTiles`, позади Z-разрезов, босса и меча)!
    /// </summary>
    public static void DrawDimensionDarkBackground(SpriteBatch sb, float darkness01 = 0.80f)
    {
        if (Main.dedServ || darkness01 <= 0.01f)
            return;

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle fullRect = new(0, 0, Main.screenWidth, Main.screenHeight);
        Rectangle srcRect = new(0, 0, pix.Width, pix.Height);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
        sb.Draw(pix, fullRect, srcRect, new Color(4, 1, 3) * Math.Clamp(darkness01, 0f, 0.92f));
        sb.End();
    }

    /// <summary>
    /// Рисует полноценный рваный дымный пространственный порез (`HelluviaFlagshipDimensionCut.fx` · `ps_3_0`):
    /// динамически прорезает путь от `startWorld` (край влёта) до `progress01` (движущееся остриё -> край вылета)
    /// с чёрной трещиной в центре, рваной алой кромкой и вылетающей/рассеивающейся дымкой (ZERO дешёвых лазеров!).
    /// </summary>
    public static void DrawDimensionCutLine(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float bandHeightPx,
        float progress01,
        float opacity,
        float depthScale01,
        float shatter01,
        float flashBoost01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || progress01 <= 0.01f)
            return;

        Vector2 diff = endWorld - startWorld;
        float len = diff.Length();
        if (len <= 8f)
            return;

        float angle = diff.ToRotation();
        Vector2 midWorld = (startWorld + endWorld) * 0.5f;

        Effect? fx = HelluviaFlagshipDimensionCutShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uShatter01"]?.SetValue(Math.Clamp(shatter01, 0f, 1f));
            fx.Parameters["uFlash01"]?.SetValue(Math.Clamp(flashBoost01, 0f, 1f));
            fx.Parameters["uDepth01"]?.SetValue(Math.Clamp(depthScale01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);

            DrawShaderQuad(sb, fx, midWorld, angle, len, bandHeightPx, transformMatrix);
            return;
        }

        // Аккуратный фоллбек, если .fxb ещё не пересобран
        Vector2 curEnd = Vector2.Lerp(startWorld, endWorld, Math.Clamp(progress01, 0f, 1f));
        Vector2 subDiff = curEnd - startWorld;
        float subLen = subDiff.Length();
        if (subLen <= 4f) return;
        Vector2 subMidScr = ((startWorld + curEnd) * 0.5f) - Main.screenPosition;
        Texture2D ray = PointedStarRay;
        float a = opacity * (1f - shatter01);
        sb.Draw(ray, subMidScr, null, Surface(new Color(4, 0, 2), 0.92f * a), angle, ray.Size() * 0.5f, new Vector2(subLen / ray.Width, (bandHeightPx * 0.24f) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, subMidScr, null, Emission(new Color(228, 10, 28), 0.92f * a), angle, ray.Size() * 0.5f, new Vector2(subLen / ray.Width, (bandHeightPx * 0.10f) / ray.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует огромный плавный высокодетализированный чёрно-багровый лазер (`HelluviaFlagshipAbyssBeam.fx` · `ps_3_0`)!
    /// </summary>
    /// <summary>
    /// Возвращает реальные мировые границы видимого экрана с учётом ТЕКУЩЕГО зума (`Main.GameViewMatrix.Zoom`),
    /// чтобы эффекты краёв экрана в `Assault`, `Judgement Lattice` и `Sever` всегда сидели ровно по краю экрана при любом зуме!
    /// </summary>
    public static void GetVisibleWorldBounds(out Vector2 topLeft, out float width, out float height, float marginScale = 1.0f)
    {
        Vector2 z = Main.GameViewMatrix.Zoom;
        float zx = MathF.Max(0.25f, MathF.Abs(z.X));
        float zy = MathF.Max(0.25f, MathF.Abs(z.Y));
        width = (Main.screenWidth / zx) * marginScale;
        height = (Main.screenHeight / zy) * marginScale;
        Vector2 center = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        topLeft = center - new Vector2(width * 0.5f, height * 0.5f);
    }

    /// <summary>
    /// Возвращает реальные видимые мировые полуразмеры экрана с учётом зума (удобно для навыков с фиксацией камеры на `centerWorld`!).
    /// </summary>
    public static void GetVisibleWorldHalfExtents(out float halfWidth, out float halfHeight, float marginScale = 1.0f)
    {
        Vector2 z = Main.GameViewMatrix.Zoom;
        float zx = MathF.Max(0.25f, MathF.Abs(z.X));
        float zy = MathF.Max(0.25f, MathF.Abs(z.Y));
        halfWidth = (Main.screenWidth * 0.5f / zx) * marginScale;
        halfHeight = (Main.screenHeight * 0.5f / zy) * marginScale;
    }

    public static void DrawHelluviaFlagshipAbyssBeam(
        SpriteBatch sb,
        Vector2 originWorld,
        float beamAngle,
        float lengthPx,
        float widthPx,
        float widthScale01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthScale01 <= 0.02f || lengthPx <= 16f || widthPx <= 8f)
            return;

        Vector2 dir = beamAngle.ToRotationVector2();
        Vector2 centerWorld = originWorld + dir * (lengthPx * 0.5f);
        Vector2 centerScr = centerWorld - Main.screenPosition;

        // МОЩНОЕ СВЕЧЕНИЕ ПО БОКАМ ОТ ЛАЗЕРА (широкая мягкая багрово-алая аура + пульсирующее боковое сияние вдоль всего луча!)
        float glowPulse = 0.90f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 22f + seed);
        float sideGlowW = widthPx * widthScale01 * 2.18f * glowPulse;
        Texture2D bloom = SoftBloomCircle;
        Texture2D rayGlow = PointedStarRay;
        sb.Draw(bloom, centerScr, null, Emission(new Color(188, 10, 28), 0.54f * opacity), beamAngle, bloom.Size() * 0.5f, new Vector2((lengthPx * 1.08f) / bloom.Width, sideGlowW / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(rayGlow, centerScr, null, Emission(new Color(238, 18, 42), 0.62f * opacity), beamAngle, rayGlow.Size() * 0.5f, new Vector2((lengthPx * 1.04f) / rayGlow.Width, (sideGlowW * 0.72f) / rayGlow.Height), SpriteEffects.None, 0f);

        Effect? fx = HelluviaFlagshipAbyssBeamShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uWidthScale01"]?.SetValue(Math.Clamp(widthScale01, 0f, 1.35f));
            fx.Parameters["uSeed"]?.SetValue(seed);

            DrawShaderQuad(sb, fx, centerWorld, beamAngle, lengthPx, widthPx, transformMatrix);
            return;
        }

        Texture2D ray = PointedStarRay;
        Vector2 midScr = centerWorld - Main.screenPosition;
        float w = widthPx * widthScale01;
        sb.Draw(ray, midScr, null, Surface(new Color(4, 0, 2), 0.94f * opacity), beamAngle, ray.Size() * 0.5f, new Vector2(lengthPx / ray.Width, (w * 0.72f) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, midScr, null, Emission(new Color(224, 12, 30), 0.96f * opacity), beamAngle, ray.Size() * 0.5f, new Vector2(lengthPx / ray.Width, (w * 0.36f) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, midScr, null, Emission(new Color(255, 195, 200), 0.95f * opacity), beamAngle, ray.Size() * 0.5f, new Vector2(lengthPx / ray.Width, (w * 0.12f) / ray.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует мощный вращающийся алхимический круг (`HelluviaFlagshipAlchemyCircle.fx` · `ps_3_0`) в 2.5D перспективе
    /// (`widthPx` сжато перпендикулярно оси луча, `heightPx` — полный диаметр круга)!
    /// </summary>
    public static void DrawHelluviaFlagshipAlchemyCircle(
        SpriteBatch sb,
        Vector2 centerWorld,
        float widthPx,
        float heightPx,
        float rotation,
        float spinSign,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 8f || heightPx <= 8f)
            return;

        Effect? fx = HelluviaFlagshipAlchemyCircleShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSpinSign"]?.SetValue(spinSign >= 0f ? 1f : -1f);
            fx.Parameters["uSeed"]?.SetValue(seed);

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawHelluvia25DRingOrSwirl(sb, SoftShockwaveRing, centerWorld, widthPx * 0.5f, heightPx * 0.5f, rotation, Emission(new Color(230, 14, 34), 0.92f * opacity));
    }
}

/// <summary>
/// АЛО-ЧЁРНАЯ АУРА В IDLE (`HelluviaFlagshipIdleSmokeSystem` · PostDrawTiles · v100_2):
/// - Вокруг персонажа — аккуратный контурный туман строго ПО СИЛУЭТУ (`HelluviaFlagshipContourMist.fx`, `58×84px`);
/// - Вдоль всего двуручного клинка — плотный, шикарный преимущественно чёрный + алый дым (`HelluviaFlagshipDenseSmoke.fx`)!
/// </summary>
public sealed class HelluviaFlagshipIdleSmokeSystem : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.HelluviaSovereignBlade>();
        int s3Type = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill3Holdout>();
        int s5Type = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill5Holdout>();

        bool anyPlayer = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead && p.HeldItem.type == itemType)
            {
                anyPlayer = true;
                break;
            }
        }

        bool anyDepthS3 = false;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile pr = Main.projectile[i];
            if (pr.active && pr.type == s3Type
                && pr.ModProjectile is global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill3Holdout s3
                && s3.IsInDepthParabola)
            {
                anyDepthS3 = true;
                break;
            }
        }

        bool anyDepthS5 = false;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile pr = Main.projectile[i];
            if (pr.active && pr.type == s5Type
                && pr.ModProjectile is global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill5Holdout s5
                && s5.HasZDepthSlashes)
            {
                anyDepthS5 = true;
                break;
            }
        }

        bool whiteStarsActive = HelluviaFlagshipFxSystem.IsWhiteStarfieldActive;
        bool dimDarkActive = HelluviaFlagshipFxSystem.IsDimensionDarkSkyActive;
        if (!anyPlayer && !anyDepthS3 && !anyDepthS5 && !whiteStarsActive && !dimDarkActive)
            return;

        SpriteBatch sb = Main.spriteBatch;

        // -1. Фон: белый звёздный (Навык 4) или сильно затемнённый родной мир (Навык 5) — строго ЗА боссом и игроком!
        if (whiteStarsActive)
            EffectDrawing.DrawHelluviaFlagshipWhiteStarfieldBackground(sb, HelluviaFlagshipFxSystem.WhiteStarfieldSeed, 1.0f, invertToBlackBg: HelluviaFlagshipScenePass.IsBwBlackFlashActive);
        else if (dimDarkActive)
            EffectDrawing.DrawDimensionDarkBackground(sb, HelluviaFlagshipFxSystem.DimensionDarkSkyOpacity);

        if (!anyPlayer && !anyDepthS3 && !anyDepthS5)
            return;
        float time = Main.GlobalTimeWrappedHourly;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // -0.5. Пространственные разрезы на Z-глубине строго ПОЗАДИ босса (Навык 5 Dimension Sever — DMC Judgment Cut End!)
        if (anyDepthS5)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile pr = Main.projectile[i];
                if (pr.active && pr.type == s5Type
                    && pr.ModProjectile is global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill5Holdout s5
                    && s5.HasZDepthSlashes)
                {
                    s5.DrawZDepthSlashesBehindBoss(sb);
                }
            }
        }

        // 0. Вылет игрока на большой глубине Z ПОЗАДИ БОССА по огромной параболе (Навык 3 — рисуется в PostDrawTiles, строго за NPC!)
        if (anyDepthS3)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile pr = Main.projectile[i];
                if (pr.active && pr.type == s3Type
                    && pr.ModProjectile is global::helluvia01.Content.Projectiles.HelluviaFlagshipSkill3Holdout s3
                    && s3.IsInDepthParabola)
                {
                    s3.DrawDepthParabolaBehindBoss(sb);
                }
            }
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.HeldItem.type != itemType)
                continue;

            var bp = p.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.HelluviaSovereignBladePlayer>();
            if (bp.IsHiddenInDepth)
                continue;

            Vector2 flow = p.velocity.LengthSquared() > 1f
                ? Vector2.Normalize(p.velocity)
                : new Vector2(-p.direction * 0.25f, -1f);

            // 1. Сжатые сверху/снизу ненавязчивые языки дыма, исходящие из-под персонажа в разные стороны!
            EffectDrawing.DrawHelluviaFlagshipContourMist(
                sb, p.Center + new Vector2(0f, 4f),
                widthPx: 76f, heightPx: 56f,
                opacity: 0.56f, seed: i * 13.7f + 2.1f, flowDir: flow
            );

            // 2. На самом мече сохраняем шикарный плотный преимущественно чёрный + алый дым!
            if (!bp.HasActiveHoldout)
            {
                bp.GetIdleBladePose(out Vector2 handWorld, out float bladeAngle, out float scale);
                Vector2 bladeDir = bladeAngle.ToRotationVector2();
                float fullLen = 297f * scale;

                for (int k = 0; k < 4; k++)
                {
                    float frac = 0.18f + k * 0.26f;
                    Vector2 pt = handWorld + bladeDir * (fullLen * frac);
                    float szW = MathHelper.Lerp(96f, 68f, k / 3f);
                    float szH = MathHelper.Lerp(78f, 56f, k / 3f);
                    float rot = bladeAngle + (k % 2 == 0 ? 0.35f : -0.35f) + MathF.Sin(time * 2.2f + k * 1.4f) * 0.22f;

                    EffectDrawing.DrawHelluviaFlagshipDenseSmoke(
                        sb, pt, szW, szH, rot,
                        progress01: 0.18f + (k % 2) * 0.05f,
                        opacity: 0.88f,
                        seed: i * 23.1f + k * 11.7f,
                        flowDir: flow
                    );
                }
            }
        }

        sb.End();
    }
}

/// <summary>
/// Визуальная и боевая система `Helluvia Sovereign Blade` (`v100_2`):
/// - Глобальный резонанс урона (`ApplyScreenWide20PercentEcho`): при нанесении урона основной цели
///   ВСЕ остальные цели на экране получают **20% от урона основной цели** с чёрно-алым крестом-вспышкой!
/// - Быстрые dissolve-следы, плотный чёрно-алый дым, дымные чёрные 3D shockwave, ало-чёрные столбы молнии,
///   густые коридоры рывка (Навык 1) и нативные `BLACK+RED` `MaskedBw` + `PixelSort` вспышки!
/// </summary>
public sealed class HelluviaFlagshipFxSystem : ModSystem
{
    private struct DissolveSlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public float RadiusPx;
        public float CurrentAngle;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float Opacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct DenseSmokeEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float Drag;
        public Vector2 FlowDir;
        public Vector2 TargetPosWorld;
        public bool IsCondensing;
        public bool IsTimeSuspended;
        public int BurstTicksRemaining;
        public bool ReleasedBoost;
        public Vector2 ReleaseDir;
        public float StartSizePx;
        public float EndSizePx;
        public float AspectX;
        public float AspectY;
        public float Rotation;
        public float Spin;
        public float Opacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct DarkShockwaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float Drag;
        public float AxisAngle;
        public Vector2 FlowDir;
        public float StartRad;
        public float EndRad;
        public float Seed;
        public int DelayTicks;
        public int Age;
        public int MaxAge;
    }

    private struct ShadowCorridorEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct CrimsonPillarEntry
    {
        public bool Active;
        public Vector2 BaseWorld;
        public float WidthPx;
        public float HeightPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct HorizonRiftEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float WidthPx;
        public float HeightPx;
        public float Rotation;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct HitImpactEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float HitAngle;
        public float Power01;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    /// <summary>
    /// Замедленные `parallaxNeedle` вдоль траектории взлёта персонажа (Навык 4 `Shadow Assault`):
    /// сперва разлетаются от траектории, затем зависают в slow-motion во время паузы и белого фона,
    /// а после белого фона резко ускоряются (×18) и мгновенно исчезают!
    /// </summary>
    private struct TimeDilatedNeedleEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 BaseVel;
        public Vector2 CurVel;
        public float LengthPx;
        public float WidthPx;
        public bool IsScarlet;
        public int SpawnBurstTicks;
        public bool Released;
        public int Age;
        public int MaxAge;
    }

    /// <summary>
    /// Остаточные тонкие пучки и полоски плазмы после резкого отключения 5с лазера (`Depth Recast`),
    /// мерцающие, слегка расползающиеся и растворяющиеся вдоль бывшего канала луча!
    /// </summary>
    private struct BeamResidualStreakEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float Angle;
        public float LengthPx;
        public float WidthPx;
        public bool IsBundle;
        public bool IsCrimson;
        public float FlickerPhase;
        public int Age;
        public int MaxAge;
    }

    /// <summary>
    /// Анимация резкого схлопывания огромного лазера в тонкую нить (3 тика),
    /// которая затем постепенно обрывается на фрагменты и уменьшается до полного исчезновения (24 тика)!
    /// </summary>
    private struct CollapsingBeamThreadEntry
    {
        public bool Active;
        public Vector2 OriginWorld;
        public float Angle;
        public float LengthPx;
        public float FullWidthPx;
        public float Seed;
        public int Age;
        public int SnapTicks;
        public int MaxAge;
    }

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 92, 98);

    private const int SlashCap = 48;
    private const int SmokeCap = 640;
    private const int WaveCap = 128;
    private const int CorridorCap = 16;
    private const int PillarCap = 18;
    private const int RiftCap = 24;
    private const int HitCap = 72;
    private const int DilatedNeedleCap = 128;
    private const int ResidualStreakCap = 128;
    private const int CollapseThreadCap = 8;

    private static readonly DissolveSlashEntry[] _slashes = new DissolveSlashEntry[SlashCap];
    private static readonly DenseSmokeEntry[] _smokes = new DenseSmokeEntry[SmokeCap];
    private static readonly DarkShockwaveEntry[] _waves = new DarkShockwaveEntry[WaveCap];
    private static readonly ShadowCorridorEntry[] _corridors = new ShadowCorridorEntry[CorridorCap];
    private static readonly CrimsonPillarEntry[] _pillars = new CrimsonPillarEntry[PillarCap];
    private static readonly HorizonRiftEntry[] _rifts = new HorizonRiftEntry[RiftCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static readonly TimeDilatedNeedleEntry[] _dilatedNeedles = new TimeDilatedNeedleEntry[DilatedNeedleCap];
    private static readonly BeamResidualStreakEntry[] _residualStreaks = new BeamResidualStreakEntry[ResidualStreakCap];
    private static readonly CollapsingBeamThreadEntry[] _collapseThreads = new CollapsingBeamThreadEntry[CollapseThreadCap];
    private static int _slashCur, _smokeCur, _waveCur, _corridorCur, _pillarCur, _riftCur, _hitCur, _dilatedNeedleCur, _residualStreakCur, _collapseThreadCur;
    private static bool _trajectoryTimeDilationActive;

    // Все полноэкранные BLACK + RED проходы теперь централизованно управляются через HelluviaFlagshipScenePass!
    private static int _whiteStarfieldTicks;
    private static float _whiteStarfieldSeed;
    private static int _dimensionDarkSkyTicks;
    private static float _dimensionDarkSkyOpacity;
    private static bool _isApplyingScreenEcho;

    public static bool IsWhiteStarfieldActive => _whiteStarfieldTicks > 0;
    public static float WhiteStarfieldSeed => _whiteStarfieldSeed;
    public static bool IsDimensionDarkSkyActive => _dimensionDarkSkyTicks > 0 && _dimensionDarkSkyOpacity > 0.01f;
    public static float DimensionDarkSkyOpacity => _dimensionDarkSkyOpacity;

    public static void ActivateDimensionDarkSky(int durationTicks = 120, float opacity = 0.80f)
    {
        if (Main.dedServ)
            return;
        _dimensionDarkSkyTicks = Math.Max(1, durationTicks);
        _dimensionDarkSkyOpacity = Math.Clamp(opacity, 0.05f, 0.92f);
    }

    public static void DeactivateDimensionDarkSky()
    {
        _dimensionDarkSkyTicks = 0;
        _dimensionDarkSkyOpacity = 0f;
    }

    /// <summary>
    /// В момент резкого отключения огромного 5с лазера (`Depth Recast`) оставляет вдоль всего канала луча
    /// остаточные маленькие пучки плазмы, тонкие чёрно-багровые полоски и клубы рассеивающегося дыма,
    /// которые мерцают, чуть растягиваются и красиво исчезают за 12–22 тика!
    /// </summary>
    /// <summary>
    /// Запускает кинематографичное схлопывание огромного лазера: за 3 тика луч резко сжимается в тонкую нить,
    /// а затем за 24 тика эта нить постепенно обрывается на куски, истончается и полностью исчезает!
    /// </summary>
    public static void EmitBeamCollapseThread(Vector2 originWorld, float beamAngle, float lengthPx, float fullWidthPx)
    {
        if (Main.dedServ)
            return;

        _collapseThreads[_collapseThreadCur] = new CollapsingBeamThreadEntry
        {
            Active = true,
            OriginWorld = originWorld,
            Angle = beamAngle,
            LengthPx = lengthPx,
            FullWidthPx = fullWidthPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            SnapTicks = 3,
            MaxAge = 27
        };
        _collapseThreadCur = (_collapseThreadCur + 1) % CollapseThreadCap;
    }

    public static void EmitAbyssBeamResidualAftermath(Vector2 originWorld, float beamAngle, float lengthPx, float beamWidthPx)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = beamAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float visLen = MathF.Min(lengthPx, 2200f);

        // 1. 68 остаточных тонких полосок и маленьких светящихся пучков вдоль всей бывшей трассы луча!
        for (int i = 0; i < 68; i++)
        {
            float along = Main.rand.NextFloat(16f, visLen);
            float latSpread = beamWidthPx * Main.rand.NextFloat(-0.42f, 0.42f);
            bool isBundle = (i % 3 == 0);
            bool isCrimson = (i % 4 != 0);
            Vector2 pos = originWorld + dir * along + perp * latSpread;
            float latSign = latSpread >= 0f ? 1f : -1f;
            Vector2 drift = dir * Main.rand.NextFloat(2.5f, 11.5f) + perp * (latSign * Main.rand.NextFloat(0.6f, 3.2f));

            _residualStreaks[_residualStreakCur] = new BeamResidualStreakEntry
            {
                Active = true,
                PosWorld = pos,
                Vel = drift,
                Angle = beamAngle + Main.rand.NextFloat(-0.045f, 0.045f),
                LengthPx = isBundle ? Main.rand.NextFloat(110f, 260f) : Main.rand.NextFloat(180f, 440f),
                WidthPx = isBundle ? Main.rand.NextFloat(6.5f, 13.5f) : Main.rand.NextFloat(2.2f, 5.2f),
                IsBundle = isBundle,
                IsCrimson = isCrimson,
                FlickerPhase = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                Age = 0,
                MaxAge = Main.rand.Next(12, 23)
            };
            _residualStreakCur = (_residualStreakCur + 1) % ResidualStreakCap;
        }

        // 2. Разреженные клубы тёмного дыма вдоль канала, быстро уносящиеся по оси луча
        for (int k = 0; k < 10; k++)
        {
            Vector2 pt = originWorld + dir * MathHelper.Lerp(60f, MathF.Min(visLen, 1650f), k / 9f);
            EmitDenseSmokeBurst(pt, 2, 6f, 18f, 64f, 165f, 0.87f, 20, coneAngle: beamAngle, coneSpread: 0.72f);
        }
    }

    public static void ActivateWhiteStarfield(int durationTicks = 60)
    {
        if (Main.dedServ)
            return;
        _whiteStarfieldTicks = Math.Max(1, durationTicks);
        _whiteStarfieldSeed = Main.rand.NextFloat(0f, 100f);
    }

    public static void DeactivateWhiteStarfield() =>
        _whiteStarfieldTicks = 0;

    /// <summary>
    /// Включает/выключает slow-motion для плавающего тумана и `parallaxNeedle` вдоль траектории взлёта!
    /// </summary>
    public static void SetTrajectoryTimeDilation(bool active) =>
        _trajectoryTimeDilationActive = active;

    /// <summary>
    /// Оставляет плавающий ало-чёрный туман вдоль траектории взлёта персонажа (замедляется в slow-motion,
    /// а после белого фона резко ускоряется в стороны и исчезает!).
    /// </summary>
    public static void EmitTrajectoryFloatingSmoke(
        Vector2 posWorld,
        Vector2 outwardDir,
        int count = 3,
        float startSizePx = 74f,
        float endSizePx = 175f)
    {
        if (Main.dedServ || count <= 0)
            return;

        Vector2 dir = outwardDir.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < count; i++)
        {
            Vector2 d = dir.RotatedBy(Main.rand.NextFloat(-0.55f, 0.55f));
            float initSpd = Main.rand.NextFloat(5.5f, 13.5f);
            _smokes[_smokeCur] = new DenseSmokeEntry
            {
                Active = true,
                PosWorld = posWorld + Main.rand.NextVector2Circular(18f, 18f),
                Vel = d * initSpd,
                Drag = 0.88f,
                FlowDir = d,
                TargetPosWorld = Vector2.Zero,
                IsCondensing = false,
                IsTimeSuspended = true,
                ReleasedBoost = false,
                ReleaseDir = d,
                StartSizePx = startSizePx * Main.rand.NextFloat(0.80f, 1.24f),
                EndSizePx = endSizePx * Main.rand.NextFloat(0.82f, 1.32f),
                AspectX = Main.rand.NextFloat(1.22f, 1.72f),
                AspectY = Main.rand.NextFloat(0.66f, 0.98f),
                Rotation = d.ToRotation() + Main.rand.NextFloat(-0.4f, 0.4f),
                Spin = Main.rand.NextFloat(-0.035f, 0.035f),
                Opacity = Main.rand.NextFloat(0.76f, 0.92f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = 90
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    /// <summary>
    /// Спавнит замедляющиеся `parallaxNeedle` (74% чёрных + 26% алых) от траектории взлёта персонажа:
    /// на 3 тика разлетаются от линии взлёта, затем сильно замедляются (~7% скорости),
    /// а после белого фона резко ускоряются (×18) и мгновенно исчезают!
    /// </summary>
    public static void EmitTimeDilatedParallaxNeedles(
        Vector2 originWorld,
        int count,
        float minSpeed,
        float maxSpeed,
        float coneAngle,
        float coneSpread = 0.58f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float ang = coneAngle + Main.rand.NextFloat(-coneSpread, coneSpread);
            Vector2 dir = ang.ToRotationVector2();
            float spd = Main.rand.NextFloat(minSpeed, maxSpeed);
            bool isScarlet = (i % 4 == 0);

            _dilatedNeedles[_dilatedNeedleCur] = new TimeDilatedNeedleEntry
            {
                Active = true,
                PosWorld = originWorld + Main.rand.NextVector2Circular(14f, 14f),
                BaseVel = dir * spd,
                CurVel = dir * spd,
                LengthPx = Main.rand.NextFloat(58f, 138f) * (isScarlet ? 0.94f : 1.12f),
                WidthPx = Main.rand.NextFloat(2.4f, 4.6f),
                IsScarlet = isScarlet,
                SpawnBurstTicks = Main.rand.Next(2, 5),
                Released = false,
                Age = 0,
                MaxAge = 95
            };
            _dilatedNeedleCur = (_dilatedNeedleCur + 1) % DilatedNeedleCap;
        }
    }

    /// <summary>
    /// В момент взрыва Готического Креста: мощные вытянутые чёрно-алые тени РЕЗКО выскакивают
    /// во все стороны ИЗ-ПОД КРЕСТА (3 тика бешеного рывка!), затем РЕЗКО замедляются в slow-motion,
    /// а после окончания белой сцены мгновенно разлетаются и быстро развеиваются!
    /// </summary>
    public static void EmitCrossShadowEruption(Vector2 hubWorld, Vector2 crossCenterWorld)
    {
        if (Main.dedServ)
            return;

        _trajectoryTimeDilationActive = true;

        // 24 мощных радиальных языка теней, выстреливающих из-под узла креста во все 360°!
        for (int i = 0; i < 24; i++)
        {
            float ang = (i / 24f) * MathHelper.TwoPi + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = ang.ToRotationVector2();
            float burstSpd = Main.rand.NextFloat(44f, 78f);

            _smokes[_smokeCur] = new DenseSmokeEntry
            {
                Active = true,
                PosWorld = hubWorld + dir * Main.rand.NextFloat(12f, 42f),
                Vel = dir * burstSpd,
                Drag = 0.90f,
                FlowDir = dir,
                TargetPosWorld = Vector2.Zero,
                IsCondensing = false,
                IsTimeSuspended = true,
                BurstTicksRemaining = Main.rand.Next(3, 5), // 3–4 тика мощного взрывного вылета -> затем резкий стоп!
                ReleasedBoost = false,
                ReleaseDir = dir,
                StartSizePx = Main.rand.NextFloat(92f, 156f),
                EndSizePx = Main.rand.NextFloat(185f, 290f),
                AspectX = Main.rand.NextFloat(1.75f, 2.55f), // Вытянутые хищные языки теней!
                AspectY = Main.rand.NextFloat(0.42f, 0.74f),
                Rotation = ang,
                Spin = Main.rand.NextFloat(-0.018f, 0.018f),
                Opacity = Main.rand.NextFloat(0.86f, 0.98f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = 110
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }

        // Ещё 12 мощных теневых языков вторым эшелоном вокруг эпицентра взрыва и вдоль вертикального следа взлёта!
        for (int i = 0; i < 12; i++)
        {
            float ang = (i / 12f) * MathHelper.TwoPi + 0.14f + Main.rand.NextFloat(-0.14f, 0.14f);
            Vector2 outDir = ang.ToRotationVector2();
            Vector2 spawnPt = Vector2.Lerp(crossCenterWorld, hubWorld, Main.rand.NextFloat(0f, 1f)) + outDir * Main.rand.NextFloat(24f, 75f);
            float burstSpd = Main.rand.NextFloat(54f, 92f);

            _smokes[_smokeCur] = new DenseSmokeEntry
            {
                Active = true,
                PosWorld = spawnPt,
                Vel = outDir * burstSpd,
                Drag = 0.90f,
                FlowDir = outDir,
                TargetPosWorld = Vector2.Zero,
                IsCondensing = false,
                IsTimeSuspended = true,
                BurstTicksRemaining = 3,
                ReleasedBoost = false,
                ReleaseDir = outDir,
                StartSizePx = Main.rand.NextFloat(78f, 134f),
                EndSizePx = Main.rand.NextFloat(165f, 250f),
                AspectX = Main.rand.NextFloat(1.65f, 2.35f),
                AspectY = Main.rand.NextFloat(0.46f, 0.78f),
                Rotation = outDir.ToRotation(),
                Spin = Main.rand.NextFloat(-0.020f, 0.020f),
                Opacity = Main.rand.NextFloat(0.84f, 0.96f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = 110
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    /// <summary>
    /// Вызывается ровно после окончания белого фона: ВСЕ тени из-под креста, плавающий туман
    /// и ВСЕ замедленные `parallaxNeedle` резко ускоряются в стороны и быстро развеиваются!
    /// </summary>
    public static void ReleaseTimeDilationBurst()
    {
        _trajectoryTimeDilationActive = false;

        for (int i = 0; i < SmokeCap; i++)
        {
            if (!_smokes[i].Active || !_smokes[i].IsTimeSuspended)
                continue;
            _smokes[i].IsTimeSuspended = false;
            _smokes[i].BurstTicksRemaining = 0;
            _smokes[i].ReleasedBoost = true;
            _smokes[i].Vel = _smokes[i].ReleaseDir * Main.rand.NextFloat(32f, 58f);
            _smokes[i].Drag = 0.95f;
            _smokes[i].Age = 0;
            _smokes[i].MaxAge = Main.rand.Next(7, 11); // Быстро развеиваются за 7-10 тиков!
        }

        for (int i = 0; i < DilatedNeedleCap; i++)
        {
            if (!_dilatedNeedles[i].Active)
                continue;
            _dilatedNeedles[i].Released = true;
            Vector2 dir = _dilatedNeedles[i].BaseVel.SafeNormalize(Vector2.UnitX);
            float burstSpd = MathF.Max(42f, _dilatedNeedles[i].BaseVel.Length() * 2.15f);
            _dilatedNeedles[i].CurVel = dir * burstSpd;
            _dilatedNeedles[i].Age = 0;
            _dilatedNeedles[i].MaxAge = Main.rand.Next(8, 12);
        }
    }

    /// <summary>
    /// ПАССИВКА ФЛАГМАНА: при нанесении урона основной цели ВСЕ остальные враги на экране
    /// получают ровно **20% от урона основной цели** с мгновенным чёрно-алым резонансным разрезом!
    /// </summary>
    public static void ApplyScreenWide20PercentEcho(Player owner, NPC primaryTarget, int primaryDamageDone)
    {
        if (_isApplyingScreenEcho || owner == null || !owner.active || owner.whoAmI != Main.myPlayer || primaryDamageDone <= 0)
            return;

        int echoDmg = Math.Max(1, (int)MathF.Round(primaryDamageDone * 0.20f));
        Rectangle screenRect = new(
            (int)Main.screenPosition.X - 48,
            (int)Main.screenPosition.Y - 48,
            Main.screenWidth + 96,
            Main.screenHeight + 96
        );

        _isApplyingScreenEcho = true;
        try
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (primaryTarget != null && i == primaryTarget.whoAmI)
                    continue;
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                    continue;
                if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                    continue;
                if (!screenRect.Intersects(n.Hitbox))
                    continue;

                int hitDir = n.Center.X >= owner.MountedCenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(n, echoDmg, 0f, hitDir, crit: false, DamageClass.Melee);

                if (!Main.dedServ)
                {
                    Vector2 dir = (n.Center - (primaryTarget != null ? primaryTarget.Center : owner.MountedCenter)).SafeNormalize(Vector2.UnitX);
                    EmitHitImpact(n.Center, dir, power01: 0.44f, isCrit: false);
                }
            }
        }
        finally
        {
            _isApplyingScreenEcho = false;
        }
    }

    /// <summary>
    /// Запускает резкий драйвовый `BLACK + RED` строб (`2t ON · 3t OFF · 2t ON...`) через `HelluviaFlagshipScenePass`!
    /// </summary>
    public static void TriggerFinisherSilhouetteFlash(
        int ticks = 10,
        bool withPixelSort = false,
        Vector2? focusWorld = null) =>
        HelluviaFlagshipScenePass.TriggerPureBlackRed(ticks, withPixelSort, focusWorld);

    public static void TriggerBlackRedStrobe(
        int pulseCount = 2,
        bool withPixelSort = false,
        Vector2? focusWorld = null) =>
        HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount, withPixelSort, focusWorld);

    public static void EmitDissolveSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.94f,
        int maxAge = 15)
    {
        if (Main.dedServ)
            return;

        _slashes[_slashCur] = new DissolveSlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            RadiusPx = radiusPx,
            CurrentAngle = currentAngle,
            SwingDir = swingDir >= 0 ? 1 : -1,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            Opacity = opacity,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitDenseSmokeBurst(
        Vector2 centerWorld,
        int count = 10,
        float minSpeed = 7f,
        float maxSpeed = 22f,
        float startSizePx = 76f,
        float endSizePx = 205f,
        float drag = 0.87f,
        int maxAge = 30,
        float? coneAngle = null,
        float coneSpread = MathHelper.Pi)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float ang = coneAngle.HasValue
                ? coneAngle.Value + Main.rand.NextFloat(-coneSpread, coneSpread)
                : (i / (float)Math.Max(1, count)) * MathHelper.TwoPi + Main.rand.NextFloat(-0.42f, 0.42f);
            Vector2 dir = ang.ToRotationVector2();
            float spd = Main.rand.NextFloat(minSpeed, maxSpeed);

            _smokes[_smokeCur] = new DenseSmokeEntry
            {
                Active = true,
                PosWorld = centerWorld + Main.rand.NextVector2Circular(16f, 16f),
                Vel = dir * spd,
                Drag = Math.Clamp(drag, 0.78f, 0.96f),
                FlowDir = dir,
                TargetPosWorld = Vector2.Zero,
                IsCondensing = false,
                StartSizePx = startSizePx * Main.rand.NextFloat(0.78f, 1.26f),
                EndSizePx = endSizePx * Main.rand.NextFloat(0.80f, 1.36f),
                AspectX = Main.rand.NextFloat(1.18f, 1.72f),
                AspectY = Main.rand.NextFloat(0.64f, 0.98f),
                Rotation = ang + Main.rand.NextFloat(-0.42f, 0.42f),
                Spin = Main.rand.NextFloat(-0.045f, 0.045f),
                Opacity = Main.rand.NextFloat(0.84f, 0.98f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Math.Max(14, (int)(maxAge * Main.rand.NextFloat(0.78f, 1.22f)))
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    /// <summary>
    /// Как при Mist Shift у Calamity Twin Scythes: плотный ало-чёрный 3D-дым резко СГУЩАЕТСЯ ИЗВНЕ в заданную точку!
    /// </summary>
    public static void EmitCondensingDenseSmokeIntoPoint(
        Vector2 targetWorld,
        int count = 20,
        float ringRadiusPx = 205f,
        int durationTicks = 12)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.26f, 0.26f);
            float rad = ringRadiusPx * Main.rand.NextFloat(0.72f, 1.24f);
            Vector2 startPt = targetWorld + ang.ToRotationVector2() * rad;
            Vector2 inDir = (targetWorld - startPt).SafeNormalize(Vector2.UnitX);

            _smokes[_smokeCur] = new DenseSmokeEntry
            {
                Active = true,
                PosWorld = startPt,
                Vel = Vector2.Zero,
                Drag = 1f,
                FlowDir = inDir,
                TargetPosWorld = targetWorld + Main.rand.NextVector2Circular(12f, 12f),
                IsCondensing = true,
                StartSizePx = Main.rand.NextFloat(88f, 152f),
                EndSizePx = Main.rand.NextFloat(46f, 82f),
                AspectX = Main.rand.NextFloat(1.26f, 1.78f),
                AspectY = Main.rand.NextFloat(0.60f, 0.92f),
                Rotation = inDir.ToRotation(),
                Spin = Main.rand.NextFloat(-0.08f, 0.08f),
                Opacity = 0.96f,
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Math.Max(7, durationTicks)
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    /// <summary>
    /// Всплеск густых теневых лент, 3D shockwave-колец и `parallaxNeedle` вдоль ЛЮБОЙ границы экрана
    /// (левая, правая, верхняя, нижняя или диагональная точка влёта/врезания пореза)!
    /// </summary>
    public static void EmitEdgeShadowRiftBurst(Vector2 edgeWorld, Vector2 inwardDir, int count = 20, float scale = 1.0f)
    {
        if (Main.dedServ)
            return;

        float sc = Math.Clamp(scale, 0.45f, 1.25f);
        Vector2 dir = inwardDir.SafeNormalize(Vector2.UnitX);
        Vector2 edgePerp = new(-dir.Y, dir.X);
        float inAng = dir.ToRotation();

        // Плотная стена теней, расходящаяся в обе стороны ВДОЛЬ самой границы экрана + веер внутрь арены!
        int sideSmoke = Math.Max(2, (int)MathF.Round((count / 2f) * sc));
        int sideNeedles = Math.Max(4, (int)MathF.Round(16f * sc));
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 sideDir = edgePerp * s;
            Vector2 edgeOff = edgeWorld + sideDir * (68f * sc);
            EmitDenseSmokeBurst(edgeOff, sideSmoke, 11f * sc, 30f * sc, 76f * sc, 205f * sc, 0.86f, (int)(26 * sc + 4), coneAngle: sideDir.ToRotation(), coneSpread: 0.52f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(edgeOff, sideNeedles, 16f, 70f * sc, 1.44f, coneAngle: sideDir.ToRotation(), coneSpread: 0.48f);
        }

        int mainSmoke = Math.Max(4, (int)MathF.Round(count * sc));
        EmitDenseSmokeBurst(edgeWorld, mainSmoke, 16f * sc, 40f * sc, 86f * sc, 235f * sc, 0.86f, (int)(28 * sc + 4), coneAngle: inAng, coneSpread: 0.65f);
        EmitDarkShockwave(edgeWorld, dir, 18f * sc, 38f * sc, 280f * sc, maxAge: 20);
        if (sc >= 0.72f)
            EmitDarkShockwave(edgeWorld + dir * (22f * sc), dir, 22f * sc, 44f * sc, 325f * sc, maxAge: 22, delayTicks: 2);
        EffectDrawing.SpawnHelluviaFlagshipBurst(edgeWorld, Math.Max(8, (int)MathF.Round(28f * sc)), 8f, 32f * sc);
        EffectDrawing.SpawnHelluviaFlagshipNeedleWave(edgeWorld, Math.Max(10, (int)MathF.Round(38f * sc)), 18f, 88f * sc, 1.56f, coneAngle: inAng, coneSpread: 0.72f);
    }

    public static void EmitDarkShockwave(
        Vector2 posWorld,
        Vector2 moveDir,
        float speed = 13f,
        float startRad = 28f,
        float endRad = 185f,
        int maxAge = 20,
        int delayTicks = 0,
        float drag = 0.91f)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = moveDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new DarkShockwaveEntry
        {
            Active = true,
            PosWorld = posWorld,
            Vel = dir * speed,
            Drag = Math.Clamp(drag, 0.80f, 0.995f),
            AxisAngle = dir.ToRotation(),
            FlowDir = dir,
            StartRad = startRad,
            EndRad = endRad,
            Seed = Main.rand.NextFloat(0f, 100f),
            DelayTicks = Math.Max(0, delayTicks),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitShadowCorridor(Vector2 fromWorld, Vector2 toWorld, float widthPx = 38f, int maxAge = 22)
    {
        if (Main.dedServ)
            return;

        _corridors[_corridorCur] = new ShadowCorridorEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _corridorCur = (_corridorCur + 1) % CorridorCap;
    }

    public static void EmitHorizonRift(Vector2 centerWorld, float widthPx = 1280f, float heightPx = 280f, float rotation = 0f, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _rifts[_riftCur] = new HorizonRiftEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            WidthPx = widthPx,
            HeightPx = heightPx,
            Rotation = rotation,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _riftCur = (_riftCur + 1) % RiftCap;
    }

    public static void EmitCrimsonAbyssPillar(Vector2 baseWorld, float widthPx = 140f, float heightPx = 620f, int maxAge = 22)
    {
        if (Main.dedServ)
            return;

        _pillars[_pillarCur] = new CrimsonPillarEntry
        {
            Active = true,
            BaseWorld = baseWorld,
            WidthPx = widthPx,
            HeightPx = heightPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _pillarCur = (_pillarCur + 1) % PillarCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.85f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.16f : 0f), 0.35f, 1.40f);
        float dirAng = hitDir.SafeNormalize(Main.rand.NextVector2Unit()).ToRotation();

        _hits[_hitCur] = new HitImpactEntry
        {
            Active = true,
            PosWorld = hitWorld + Main.rand.NextVector2Circular(8f, 8f),
            HitAngle = dirAng,
            Power01 = pwr,
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(10f, 22f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        if (pwr >= 0.55f)
        {
            EffectDrawing.SpawnHelluviaFlagshipBurst(hitWorld, (int)MathF.Round(7f + pwr * 11f), 5f, 16f + pwr * 12f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(hitWorld, (int)MathF.Round(9f + pwr * 12f), 14f, 44f + pwr * 24f, 1.18f + pwr * 0.34f);
        }
        else
        {
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(hitWorld, 5, 10f, 30f, 0.96f);
        }
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_smokes, 0, _smokes.Length);
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_corridors, 0, _corridors.Length);
        Array.Clear(_pillars, 0, _pillars.Length);
        Array.Clear(_rifts, 0, _rifts.Length);
        Array.Clear(_hits, 0, _hits.Length);
        Array.Clear(_dilatedNeedles, 0, _dilatedNeedles.Length);
        Array.Clear(_residualStreaks, 0, _residualStreaks.Length);
        Array.Clear(_collapseThreads, 0, _collapseThreads.Length);
        _trajectoryTimeDilationActive = false;
        HelluviaFlagshipScenePass.StopBlackRed();
        _whiteStarfieldTicks = 0;
        _dimensionDarkSkyTicks = 0;
        _dimensionDarkSkyOpacity = 0f;
        _isApplyingScreenEcho = false;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_whiteStarfieldTicks > 0)
            _whiteStarfieldTicks--;
        if (_dimensionDarkSkyTicks > 0)
            _dimensionDarkSkyTicks--;



        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age >= _slashes[i].MaxAge) _slashes[i].Active = false;
        }

        for (int i = 0; i < SmokeCap; i++)
        {
            if (!_smokes[i].Active) continue;
            if (_smokes[i].IsCondensing)
            {
                _smokes[i].Age++;
                float rem = Math.Max(1f, _smokes[i].MaxAge - _smokes[i].Age + 1f);
                _smokes[i].PosWorld = Vector2.Lerp(_smokes[i].PosWorld, _smokes[i].TargetPosWorld, Math.Clamp(1.65f / rem, 0.14f, 0.66f));
                _smokes[i].Rotation += _smokes[i].Spin;
            }
            else if (_smokes[i].IsTimeSuspended && _trajectoryTimeDilationActive)
            {
                if (_smokes[i].BurstTicksRemaining > 0)
                {
                    // Мощный резкий вылет из-под креста (3–4 тика)!
                    _smokes[i].BurstTicksRemaining--;
                    _smokes[i].Age++;
                    _smokes[i].PosWorld += _smokes[i].Vel;
                    _smokes[i].Vel *= 0.78f;
                    if (_smokes[i].BurstTicksRemaining == 0)
                    {
                        // РЕЗКОЕ ЗАМЕДЛЕНИЕ (аниме стоп-кадр!): скорость мгновенно падает до 4.5%!
                        _smokes[i].Vel = _smokes[i].ReleaseDir * Main.rand.NextFloat(0.75f, 1.55f);
                    }
                    _smokes[i].Rotation += _smokes[i].Spin;
                }
                else if (_smokes[i].Age < 5)
                {
                    _smokes[i].Age++;
                    _smokes[i].PosWorld += _smokes[i].Vel * 0.65f;
                    _smokes[i].Vel *= 0.84f;
                    _smokes[i].Rotation += _smokes[i].Spin * 0.35f;
                }
                else
                {
                    // Почти замершее медленное скольжение во время белой сцены!
                    _smokes[i].PosWorld += _smokes[i].Vel * 0.24f + new Vector2(0f, -0.14f);
                    _smokes[i].Vel *= 0.97f;
                    _smokes[i].Rotation += _smokes[i].Spin * 0.16f;
                }
            }
            else
            {
                _smokes[i].Age++;
                _smokes[i].PosWorld += _smokes[i].Vel;
                _smokes[i].Vel *= _smokes[i].Drag;
                if (!_smokes[i].ReleasedBoost)
                    _smokes[i].Vel.Y -= 0.035f;
                _smokes[i].Rotation += _smokes[i].Spin;
            }
            if (_smokes[i].Age >= _smokes[i].MaxAge) _smokes[i].Active = false;
        }

        for (int i = 0; i < DilatedNeedleCap; i++)
        {
            if (!_dilatedNeedles[i].Active) continue;

            if (_dilatedNeedles[i].Released)
            {
                // После белого фона: сверхбыстрый разлёт и быстрое исчезновение!
                _dilatedNeedles[i].Age++;
                _dilatedNeedles[i].PosWorld += _dilatedNeedles[i].CurVel;
                _dilatedNeedles[i].CurVel *= 1.07f;
            }
            else if (_dilatedNeedles[i].SpawnBurstTicks > 0)
            {
                _dilatedNeedles[i].SpawnBurstTicks--;
                _dilatedNeedles[i].PosWorld += _dilatedNeedles[i].CurVel * 0.78f;
                _dilatedNeedles[i].CurVel *= 0.84f;
            }
            else if (_trajectoryTimeDilationActive)
            {
                // Почти остановлены во времени (замедленный полёт ~6% скорости!)
                _dilatedNeedles[i].CurVel = Vector2.Lerp(_dilatedNeedles[i].CurVel, _dilatedNeedles[i].BaseVel * 0.055f, 0.24f);
                _dilatedNeedles[i].PosWorld += _dilatedNeedles[i].CurVel;
            }
            else
            {
                _dilatedNeedles[i].Age += 4;
                _dilatedNeedles[i].PosWorld += _dilatedNeedles[i].BaseVel * 1.4f;
            }

            if (_dilatedNeedles[i].Age >= _dilatedNeedles[i].MaxAge)
                _dilatedNeedles[i].Active = false;
        }

        for (int i = 0; i < ResidualStreakCap; i++)
        {
            if (!_residualStreaks[i].Active) continue;
            _residualStreaks[i].Age++;
            _residualStreaks[i].PosWorld += _residualStreaks[i].Vel;
            _residualStreaks[i].Vel *= 0.92f;
            if (_residualStreaks[i].Age >= _residualStreaks[i].MaxAge)
                _residualStreaks[i].Active = false;
        }

        for (int i = 0; i < CollapseThreadCap; i++)
        {
            if (!_collapseThreads[i].Active) continue;
            _collapseThreads[i].Age++;
            if (_collapseThreads[i].Age >= _collapseThreads[i].MaxAge)
                _collapseThreads[i].Active = false;
        }

        for (int i = 0; i < WaveCap; i++)
        {
            if (!_waves[i].Active) continue;
            if (_waves[i].DelayTicks > 0)
            {
                _waves[i].DelayTicks--;
                continue;
            }
            _waves[i].Age++;
            _waves[i].PosWorld += _waves[i].Vel;
            _waves[i].Vel *= _waves[i].Drag;
            if (_waves[i].Age >= _waves[i].MaxAge) _waves[i].Active = false;
        }

        for (int i = 0; i < CorridorCap; i++)
        {
            if (!_corridors[i].Active) continue;
            _corridors[i].Age++;
            if (_corridors[i].Age >= _corridors[i].MaxAge) _corridors[i].Active = false;
        }

        for (int i = 0; i < PillarCap; i++)
        {
            if (!_pillars[i].Active) continue;
            _pillars[i].Age++;
            if (_pillars[i].Age >= _pillars[i].MaxAge) _pillars[i].Active = false;
        }

        for (int i = 0; i < RiftCap; i++)
        {
            if (!_rifts[i].Active) continue;
            _rifts[i].Age++;
            if (_rifts[i].Age >= _rifts[i].MaxAge) _rifts[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge) _hits[i].Active = false;
        }
    }

    public static bool HasAnyActiveOverlay
    {
        get
        {
            for (int i = 0; i < SlashCap; i++) if (_slashes[i].Active) return true;
            for (int i = 0; i < SmokeCap; i++) if (_smokes[i].Active) return true;
            for (int i = 0; i < WaveCap; i++) if (_waves[i].Active && _waves[i].DelayTicks <= 0) return true;
            for (int i = 0; i < CorridorCap; i++) if (_corridors[i].Active) return true;
            for (int i = 0; i < PillarCap; i++) if (_pillars[i].Active) return true;
            for (int i = 0; i < RiftCap; i++) if (_rifts[i].Active) return true;
            for (int i = 0; i < HitCap; i++) if (_hits[i].Active) return true;
            for (int i = 0; i < DilatedNeedleCap; i++) if (_dilatedNeedles[i].Active) return true;
            for (int i = 0; i < ResidualStreakCap; i++) if (_residualStreaks[i].Active) return true;
            for (int i = 0; i < CollapseThreadCap; i++) if (_collapseThreads[i].Active) return true;
            return false;
        }
    }

    /// <summary>
    /// Отрисовывает выбранные битовой маской `mask` слои пула эффектов флагмана
    /// с явной передачей `transformMatrix` (вызывается напрямую из `HelluviaFlagshipScenePass`!).
    /// </summary>
    internal static void DrawFlagshipLayers(SpriteBatch sb, Matrix transformMatrix, HelluviaSceneEffectLayer mask)
    {
        if (Main.dedServ || mask == HelluviaSceneEffectLayer.None)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        // 1. Плотный преимущественно чёрный + алый дым
        if ((mask & HelluviaSceneEffectLayer.DenseSmoke) != 0)
        {
            for (int i = 0; i < SmokeCap; i++)
            {
                ref readonly DenseSmokeEntry sm = ref _smokes[i];
                if (!sm.Active) continue;
                float p = Math.Clamp(sm.Age / (float)sm.MaxAge, 0f, 1f);
                float ease = sm.IsCondensing ? (p * p) : (1f - MathF.Pow(1f - p, 2.0f));
                float sz = sm.IsTimeSuspended
                    ? MathHelper.Lerp(sm.StartSizePx, sm.EndSizePx, Math.Clamp(sm.Age / 4f, 0.15f, 0.78f))
                    : MathHelper.Lerp(sm.StartSizePx, sm.EndSizePx, ease);
                float shaderProg = sm.IsCondensing
                    ? (0.16f + 0.24f * (1f - p))
                    : (sm.IsTimeSuspended ? 0.22f : (sm.ReleasedBoost ? (0.30f + p * 0.70f) : p));
                float op = sm.ReleasedBoost ? sm.Opacity * (1f - p) : sm.Opacity;
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(
                    sb, sm.PosWorld, sz * sm.AspectX, sz * sm.AspectY,
                    sm.Rotation, shaderProg, op, sm.Seed, sm.FlowDir, transformMatrix
                );
            }
        }

        // 2. Быстрый ало-чёрный dissolve остаточных дуг
        if ((mask & HelluviaSceneEffectLayer.DissolveSlashes) != 0)
        {
            for (int i = 0; i < SlashCap; i++)
            {
                ref readonly DissolveSlashEntry s = ref _slashes[i];
                if (!s.Active) continue;
                float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
                EffectDrawing.DrawHelluviaFlagshipSlashDissolve(
                    sb, s.PivotWorld, s.RadiusPx, s.CurrentAngle, s.SwingDir,
                    s.ArcLength, s.EllipseRot, s.ScaleY, s.Opacity, p, s.Seed, transformMatrix
                );
            }
        }

        // 3. Плотные дымные чёрные 2.5D shockwave-кольца (полностью уважают targetTransform!)
        if ((mask & HelluviaSceneEffectLayer.DarkShockwaves) != 0)
        {
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly DarkShockwaveEntry w = ref _waves[i];
                if (!w.Active || w.DelayTicks > 0) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.2f);
                float fade = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);

                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, w.PosWorld, rad * 1.95f, rad * 1.42f, w.AxisAngle, p * 0.85f, 0.94f * fade, w.Seed, w.FlowDir, transformMatrix);
                EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, ring, w.PosWorld, rad * 0.36f, rad * 1.06f, w.AxisAngle, EffectDrawing.Surface(VoidBlack, 0.98f * fade));
                EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, ring, w.PosWorld, rad * 0.32f, rad * 0.92f, w.AxisAngle, EffectDrawing.Surface(VoidBlack, 0.95f * fade));
                EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, ring, w.PosWorld, rad * 0.28f, rad * 0.84f, w.AxisAngle, EffectDrawing.Emission(PureScarlet, 0.78f * fade));
            }
        }

        // 4. Сверхгустые чёрно-алые коридоры выпада и телепорта
        if ((mask & HelluviaSceneEffectLayer.ShadowCorridors) != 0)
        {
            Vector2[] halfA = new Vector2[5];
            Vector2[] halfB = new Vector2[5];
            for (int i = 0; i < CorridorCap; i++)
            {
                ref readonly ShadowCorridorEntry c = ref _corridors[i];
                if (!c.Active) continue;
                float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
                float fade = 1f - p * p;
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f;
                    halfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                    halfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
                }
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 1.45f * fade, VoidBlack, DeepCrimson, PureScarlet, 0.94f * fade, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 1.45f * fade, VoidBlack, DeepCrimson, PureScarlet, 0.94f * fade, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 0.36f * fade, PureScarlet, RubyFlash, RubyGlint, 0.96f * fade, 0.85f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 0.36f * fade, PureScarlet, RubyFlash, RubyGlint, 0.96f * fade, 0.85f, transformMatrix: transformMatrix);
                EffectDrawing.DrawUltraHDLightning(
                    sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 32f) * 6.5f + c.Seed, thicknessPx: 2.8f * fade, maxDisplacementPx: 22f * fade,
                    opacity: 0.92f * fade, darkShadowColor: VoidBlack, primaryGlowColor: PureScarlet, coreColor: RubyGlint, spawnBranches: true
                );
            }
        }

        // 5. Чёрно-алые соборные столбы молнии
        if ((mask & HelluviaSceneEffectLayer.CrimsonPillars) != 0)
        {
            Vector2[] pts = new Vector2[6];
            for (int i = 0; i < PillarCap; i++)
            {
                ref readonly CrimsonPillarEntry pl = ref _pillars[i];
                if (!pl.Active) continue;
                float p = Math.Clamp(pl.Age / (float)pl.MaxAge, 0f, 1f);
                float env = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.35f);
                Vector2 top = pl.BaseWorld + new Vector2(0f, -pl.HeightPx);
                for (int k = 0; k < 6; k++)
                    pts[k] = Vector2.Lerp(pl.BaseWorld, top, k / 5f);

                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, 5), pl.WidthPx * env, VoidBlack, DeepCrimson, PureScarlet, 0.92f * env, 0.62f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, 5), pl.WidthPx * 0.36f * env, PureScarlet, RubyFlash, RubyGlint, 0.95f * env, 0.80f, transformMatrix: transformMatrix);
                EffectDrawing.DrawUltraHDLightning(
                    sb, pl.BaseWorld - Main.screenPosition, top - Main.screenPosition,
                    seed: MathF.Floor(time * 30f) * 6.7f + pl.Seed, thicknessPx: 3.2f * env, maxDisplacementPx: 26f * env,
                    opacity: 0.94f * env, darkShadowColor: VoidBlack, primaryGlowColor: PureScarlet, coreColor: RubyGlint, spawnBranches: true
                );
                EffectDrawing.DrawSharpCrossFlare((pl.BaseWorld + new Vector2(0f, -20f)) - Main.screenPosition, 0f, p * 0.4f, pl.WidthPx * 2.4f * env, 14f * env, VoidBlack, PureScarlet, RubyGlint, 0.95f * env, 0.42f);
            }
        }

        // 5.5. Горизонтальные и наклонные пространственные разрывы затмения (`HelluviaFlagshipHorizonRift.fx`)
        if ((mask & HelluviaSceneEffectLayer.HorizonRifts) != 0)
        {
            for (int i = 0; i < RiftCap; i++)
            {
                ref readonly HorizonRiftEntry rf = ref _rifts[i];
                if (!rf.Active) continue;
                float p = Math.Clamp(rf.Age / (float)rf.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.2f);
                float w = rf.WidthPx * (0.62f + 0.44f * ease);
                float h = rf.HeightPx * (0.72f + 0.34f * ease);
                EffectDrawing.DrawHelluviaFlagshipHorizonRift(sb, rf.CenterWorld, w, h, rf.Rotation, p, 0.98f, rf.Seed, transformMatrix);
            }
        }

        // 5.8. Замедленные `parallaxNeedle` траектории взлёта (после белого фона вытягиваются и улетают со свистом!)
        if ((mask & HelluviaSceneEffectLayer.TimeDilatedNeedles) != 0)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 bOrig = bloom.Size() * 0.5f;
            for (int i = 0; i < DilatedNeedleCap; i++)
            {
                ref readonly TimeDilatedNeedleEntry nd = ref _dilatedNeedles[i];
                if (!nd.Active) continue;

                float fade = nd.Released
                    ? MathF.Pow(1f - Math.Clamp(nd.Age / (float)nd.MaxAge, 0f, 1f), 1.25f)
                    : 1f;
                if (fade <= 0.02f) continue;

                float stretch = nd.Released ? (1.95f + 1.25f * (nd.Age / (float)nd.MaxAge)) : 1.0f;
                float len = nd.LengthPx * stretch;
                float wid = nd.WidthPx * (nd.Released ? 0.85f : 1.0f);
                float rot = nd.CurVel.LengthSquared() > 0.001f ? nd.CurVel.ToRotation() : nd.BaseVel.ToRotation();
                Vector2 scr = nd.PosWorld - Main.screenPosition;

                if (nd.IsScarlet)
                {
                    sb.Draw(bloom, scr, null, EffectDrawing.Surface(VoidBlack, 0.88f * fade), rot, bOrig, new Vector2(len * 1.08f, wid * 2.2f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(bloom, scr, null, EffectDrawing.Emission(PureScarlet, 0.96f * fade), rot, bOrig, new Vector2(len, wid * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(bloom, scr, null, EffectDrawing.Emission(RubyGlint, 0.92f * fade), rot, bOrig, new Vector2(len * 0.72f, wid * 0.58f) / bloom.Width, SpriteEffects.None, 0f);
                }
                else
                {
                    sb.Draw(bloom, scr, null, EffectDrawing.Emission(DeepCrimson, 0.62f * fade), rot, bOrig, new Vector2(len * 1.06f, wid * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(bloom, scr, null, EffectDrawing.Surface(VoidBlack, 0.98f * fade), rot, bOrig, new Vector2(len, wid * 1.30f) / bloom.Width, SpriteEffects.None, 0f);
                }
            }
        }

        // 5.9. Схлопывание лазера в тонкую рвущуюся нить + остаточные маленькие пучки и полоски (`Depth Recast`)!
        if ((mask & HelluviaSceneEffectLayer.ResidualBeamStreaks) != 0)
        {
            Texture2D ray = EffectDrawing.PointedStarRay;
            Vector2 rOrig = ray.Size() * 0.5f;

            // A) Резкое схлопывание луча в тонкую нить (3 тика) -> постепенные разрывы нити и уменьшение до 0!
            for (int i = 0; i < CollapseThreadCap; i++)
            {
                ref readonly CollapsingBeamThreadEntry th = ref _collapseThreads[i];
                if (!th.Active) continue;

                Vector2 dir = th.Angle.ToRotationVector2();
                if (th.Age < th.SnapTicks)
                {
                    // Стадия 1 (0..2 тики): резкое схлопывание огромного лазера до тончайшей нити!
                    float snapU = (th.Age + 1f) / Math.Max(1f, th.SnapTicks);
                    float wSc = MathHelper.Lerp(0.88f, 0.045f, 1f - MathF.Pow(1f - snapU, 2.4f));
                    EffectDrawing.DrawHelluviaFlagshipAbyssBeam(sb, th.OriginWorld, th.Angle, th.LengthPx, th.FullWidthPx, wSc, 0.98f, th.Seed, transformMatrix);
                }
                else
                {
                    // Стадия 2 (3..26 тики): тонкая нить постепенно обрывается на сегменты и истончается до невидимости!
                    float fU = Math.Clamp((th.Age - th.SnapTicks) / (float)Math.Max(1, th.MaxAge - th.SnapTicks), 0f, 1f);
                    float invF = 1f - fU;
                    float threadAlpha = invF * invF;
                    if (threadAlpha <= 0.015f) continue;

                    const int segCount = 16;
                    float segStep = th.LengthPx / segCount;
                    for (int s = 0; s < segCount; s++)
                    {
                        // Каждый сегмент имеет свой момент обрыва (ближе к краям и случайные разрывы рвутся быстрее!)
                        float hRaw = MathF.Sin((s + 1) * 19.37f + th.Seed * 7.13f) * 43758.5453f;
                        float h = hRaw - MathF.Floor(hRaw);
                        float breakThreshold = 0.12f + h * 0.72f;
                        float segLife = 1f - Math.Clamp((fU - breakThreshold * 0.45f) / Math.Max(0.18f, 1f - breakThreshold * 0.45f), 0f, 1f);
                        if (segLife <= 0.03f) continue;

                        float segFlicker = 0.76f + 0.28f * MathF.Sin(time * 42f + s * 2.1f + th.Seed);
                        float segA = Math.Clamp(segLife * segLife * segFlicker, 0f, 1f);
                        // Длина каждого сегмента сжимается, открывая всё более широкие разрывы в нити!
                        float segLen = segStep * MathHelper.Lerp(1.06f, 0.12f, 1f - segLife);
                        float segWid = MathHelper.Lerp(9.5f, 0.8f, fU) * (0.45f + 0.55f * segLife);
                        Vector2 segMid = th.OriginWorld + dir * ((s + 0.5f) * segStep);
                        Vector2 midScr = segMid - Main.screenPosition;

                        sb.Draw(ray, midScr, null, EffectDrawing.Surface(VoidBlack, 0.90f * segA), th.Angle, rOrig, new Vector2((segLen * 1.06f) / ray.Width, (segWid * 2.2f) / ray.Height), SpriteEffects.None, 0f);
                        sb.Draw(ray, midScr, null, EffectDrawing.Emission(PureScarlet, 0.98f * segA), th.Angle, rOrig, new Vector2(segLen / ray.Width, (segWid * 1.25f) / ray.Height), SpriteEffects.None, 0f);
                        sb.Draw(ray, midScr, null, EffectDrawing.Emission(RubyGlint, 0.96f * segA), th.Angle, rOrig, new Vector2((segLen * 0.82f) / ray.Width, (segWid * 0.45f) / ray.Height), SpriteEffects.None, 0f);
                    }
                }
            }
            for (int i = 0; i < ResidualStreakCap; i++)
            {
                ref readonly BeamResidualStreakEntry rs = ref _residualStreaks[i];
                if (!rs.Active) continue;

                float p = Math.Clamp(rs.Age / (float)rs.MaxAge, 0f, 1f);
                float flicker = 0.68f + 0.36f * MathF.Sin(time * 38f + rs.FlickerPhase);
                float fade = MathF.Pow(1f - p, 1.45f) * flicker;
                if (fade <= 0.02f) continue;

                // Полоски и пучки слегка вытягиваются и истончаются до бритвенных нитей перед исчезновением!
                float len = rs.LengthPx * (1.0f + 0.48f * p);
                float wid = MathF.Max(1.0f, rs.WidthPx * (1.0f - 0.72f * p));
                Vector2 scr = rs.PosWorld - Main.screenPosition;

                if (rs.IsCrimson)
                {
                    sb.Draw(ray, scr, null, EffectDrawing.Surface(VoidBlack, 0.86f * fade), rs.Angle, rOrig, new Vector2((len * 1.06f) / ray.Width, (wid * 2.1f) / ray.Height), SpriteEffects.None, 0f);
                    sb.Draw(ray, scr, null, EffectDrawing.Emission(PureScarlet, 0.96f * fade), rs.Angle, rOrig, new Vector2(len / ray.Width, (wid * 1.25f) / ray.Height), SpriteEffects.None, 0f);
                    if (rs.IsBundle)
                        sb.Draw(ray, scr, null, EffectDrawing.Emission(RubyGlint, 0.92f * fade), rs.Angle, rOrig, new Vector2((len * 0.68f) / ray.Width, (wid * 0.48f) / ray.Height), SpriteEffects.None, 0f);
                }
                else
                {
                    sb.Draw(ray, scr, null, EffectDrawing.Emission(DeepCrimson, 0.72f * fade), rs.Angle, rOrig, new Vector2((len * 1.04f) / ray.Width, (wid * 2.0f) / ray.Height), SpriteEffects.None, 0f);
                    sb.Draw(ray, scr, null, EffectDrawing.Surface(VoidBlack, 0.96f * fade), rs.Angle, rOrig, new Vector2(len / ray.Width, (wid * 1.20f) / ray.Height), SpriteEffects.None, 0f);
                }
            }
        }

        // 6. Глубокие чёрно-алые ударные вспышки `s_rays` + `CrossFlare`
        if ((mask & HelluviaSceneEffectLayer.HitImpacts) != 0)
        {
            for (int i = 0; i < HitCap; i++)
            {
                ref readonly HitImpactEntry h = ref _hits[i];
                if (!h.Active) continue;
                float p = Math.Clamp(h.Age / (float)h.MaxAge, 0f, 1f);
                float easeOut = 1f - MathF.Pow(1f - p, 2.4f);
                float fade = MathF.Pow(1f - p, 1.38f);
                float pwr = h.Power01;
                Vector2 scr = h.PosWorld - Main.screenPosition;
                Color pri = h.IsCrit ? RubyFlash : PureScarlet;
                Color core = h.IsCrit ? RubyGlint : RubyFlash;

                float outerRad = MathHelper.Lerp(64f, 275f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.12f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.8f + pwr * 2.2f),
                    VoidBlack, pri, core, (0.76f + 0.36f * pwr) * fade,
                    MathHelper.Lerp(1.42f, 1.76f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.14f, 0.21f, Math.Clamp(pwr, 0f, 1f))
                );
                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(86f, 325f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(7.5f, 16f, Math.Clamp(pwr, 0f, 1f)),
                    VoidBlack, pri, core,
                    opacity: (0.86f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.78f : 0.56f
                );
            }
        }
    }
}

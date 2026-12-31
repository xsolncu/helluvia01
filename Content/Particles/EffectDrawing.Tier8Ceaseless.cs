#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? CeaselessVoidSlashShader =>
        GetShader("helluvia01/Content/Effects/CeaselessVoidSlash");

    public static Effect? CeaselessVoidSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/CeaselessVoidSlashDissolve");

    public static Effect? CeaselessNebulaRiftShader =>
        GetShader("helluvia01/Content/Effects/CeaselessNebulaRift");

    public static Effect? CeaselessCosmicEjectionShader =>
        GetShader("helluvia01/Content/Effects/CeaselessCosmicEjection");

    public static Effect? CeaselessSingularityHoleShader =>
        GetShader("helluvia01/Content/Effects/CeaselessSingularityHole");

    public static Effect? CeaselessBladeNebulaShader =>
        GetShader("helluvia01/Content/Effects/CeaselessBladeNebula");

    public static readonly ParticleSystemStyle CeaselessVoidShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 4, 24),
        MainColor = new Color(192, 24, 92), // Богатый бордово-рубиновый осколок!
        CoreColor = new Color(255, 224, 244),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 28,
        Drag = 0.90f // Быстро вылетает и замедляется, растворяясь в пространстве!
    };

    public static readonly ParticleSystemStyle CeaselessCrimsonNebulaParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(18, 3, 18),
        MainColor = new Color(164, 14, 62), // Глубокий бордовый!
        CoreColor = new Color(255, 168, 214),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = false,
        Lifetime = 32,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle CeaselessRoyalBlueStarParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 10, 42),
        MainColor = new Color(86, 152, 255),
        CoreColor = new Color(230, 248, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = false,
        Lifetime = 30,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle CeaselessGravityOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(12, 3, 20),
        MainColor = new Color(242, 40, 198),
        CoreColor = new Color(255, 236, 252),
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle CeaselessRiftNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 3, 18),
        MainColor = new Color(216, 26, 118),
        CoreColor = new Color(255, 238, 252),
        Lifetime = 18,
        Drag = 0.89f,
        StretchBySpeed = 7.4f
    };

    /// <summary>
    /// Рисует объёмный туманный бордово-космический Nebula-шлейф (-15% прозрачности, переменная плотность тумана, созвездия СТРОГО внутри шлейфа)!
    /// </summary>
    public static void DrawCeaselessVoidSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float riftIntensity01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color abyssBlack = new(4, 6, 26);
        Color deepBlue = new(12, 26, 114);
        Color sapphireBlue = new(28, 58, 178);
        Color deepWine = new(96, 8, 42);
        Color burgundyGlow = new(186, 18, 76);
        Color hotMagenta = new(248, 46, 212);
        Color starCyan = new(148, 232, 255);
        Color eventWhite = new(255, 246, 255);

        Effect? fx = CeaselessVoidSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uRiftIntensity"]?.SetValue(Math.Clamp(riftIntensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBlue"]?.SetValue(deepBlue.ToVector3());
            fx.Parameters["uSapphireBlue"]?.SetValue(sapphireBlue.ToVector3());
            fx.Parameters["uDeepWine"]?.SetValue(deepWine.ToVector3());
            fx.Parameters["uBurgundyGlow"]?.SetValue(burgundyGlow.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uStarCyan"]?.SetValue(starCyan.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.78f, riftIntensity01, seed, abyssBlack, burgundyGlow, eventWhite, transformMatrix);
    }

    /// <summary>
    /// Рисует распадающийся после-шлейф (CeaselessVoidSlashDissolve.fx):
    /// разъедается дырами и разлетается в бесформенный бордово-синий туман БЕЗ белой засветки!
    /// </summary>
    public static void DrawCeaselessVoidSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float riftIntensity01,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color abyssBlack = new(4, 6, 26);
        Color deepBlue = new(12, 26, 114);
        Color sapphireBlue = new(28, 58, 178);
        Color deepWine = new(96, 8, 42);
        Color burgundyGlow = new(186, 18, 76);
        Color hotMagenta = new(248, 46, 212);
        Color starCyan = new(148, 232, 255);
        Color eventWhite = new(255, 246, 255);

        Effect? fx = CeaselessVoidSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uRiftIntensity"]?.SetValue(Math.Clamp(riftIntensity01, 0f, 1f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBlue"]?.SetValue(deepBlue.ToVector3());
            fx.Parameters["uSapphireBlue"]?.SetValue(sapphireBlue.ToVector3());
            fx.Parameters["uDeepWine"]?.SetValue(deepWine.ToVector3());
            fx.Parameters["uBurgundyGlow"]?.SetValue(burgundyGlow.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uStarCyan"]?.SetValue(starCyan.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            // 2.12f * 1.24f = 2.6288f -> точное пиксель-в-пиксель совпадение радиуса с активным шлейфом на diss=0!
            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCeaselessVoidSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), riftIntensity01, seed, transformMatrix);
    }



    /// <summary>
    /// Рисует мощный бордово-космический Nebula-разрез рывка с встроенными созвездиями и растворением тумана (CeaselessNebulaRift.fx)!
    /// </summary>
    public static void DrawCeaselessNebulaRift(
        SpriteBatch sb,
        Vector2 fromWorld,
        Vector2 toWorld,
        float widthPx,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = toWorld - fromWorld;
        float lengthPx = delta.Length();
        if (lengthPx < 12f)
            return;

        Vector2 midWorld = (fromWorld + toWorld) * 0.5f;
        float rot = delta.ToRotation();
        float paddedLen = lengthPx * 1.18f;

        Color abyssBlack = new(4, 6, 26);
        Color deepBlue = new(12, 26, 114);
        Color sapphireBlue = new(28, 58, 178);
        Color deepWine = new(96, 8, 42);
        Color burgundyGlow = new(186, 18, 76);
        Color hotMagenta = new(248, 46, 212);
        Color starCyan = new(148, 232, 255);
        Color eventWhite = new(255, 246, 255);

        Effect? fx = CeaselessNebulaRiftShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBlue"]?.SetValue(deepBlue.ToVector3());
            fx.Parameters["uSapphireBlue"]?.SetValue(sapphireBlue.ToVector3());
            fx.Parameters["uDeepWine"]?.SetValue(deepWine.ToVector3());
            fx.Parameters["uBurgundyGlow"]?.SetValue(burgundyGlow.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uStarCyan"]?.SetValue(starCyan.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            DrawShaderQuad(sb, fx, midWorld, rot, paddedLen, MathF.Max(64f, widthPx), transformMatrix);
            return;
        }

        Texture2D rib = SoftBeamRibbon;
        sb.Draw(rib, fromWorld - Main.screenPosition, null, Emission(burgundyGlow, opacity * (1f - progress01)),
            rot, new Vector2(0f, rib.Height * 0.5f), new Vector2(lengthPx / rib.Width, (widthPx * 0.28f) / rib.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует направленный взрыв-выброс космоса позади врага (CeaselessCosmicEjection.fx):
    /// будто чёрная дыра выплюнула весь космос сквозь врага — стремительный выброс, затем всё более медленное
    /// рассеивание туманного бордово-космического облака со звёздами в прозрачность!
    /// </summary>
    public static void DrawCeaselessCosmicEjection(
        SpriteBatch sb,
        Vector2 originWorld,
        float directionAngle,
        float sizePx,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || sizePx <= 20f)
            return;

        // В шейдере исток находится у левого края (-0.76, 0) и выбрасывается в +X -> смещаем центр квада вперёд по направлению удара!
        Vector2 centerWorld = originWorld + directionAngle.ToRotationVector2() * (sizePx * 0.36f);

        Color abyssBlack = new(4, 6, 26);
        Color deepBlue = new(12, 26, 114);
        Color sapphireBlue = new(28, 58, 178);
        Color deepWine = new(96, 8, 42);
        Color burgundyGlow = new(186, 18, 76);
        Color hotMagenta = new(248, 46, 212);
        Color starCyan = new(148, 232, 255);
        Color eventWhite = new(255, 246, 255);

        Effect? fx = CeaselessCosmicEjectionShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBlue"]?.SetValue(deepBlue.ToVector3());
            fx.Parameters["uSapphireBlue"]?.SetValue(sapphireBlue.ToVector3());
            fx.Parameters["uDeepWine"]?.SetValue(deepWine.ToVector3());
            fx.Parameters["uBurgundyGlow"]?.SetValue(burgundyGlow.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uStarCyan"]?.SetValue(starCyan.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, directionAngle, sizePx, sizePx * 0.92f, transformMatrix);
            return;
        }

        DrawCeaselessNebulaRift(sb, originWorld, originWorld + directionAngle.ToRotationVector2() * (sizePx * 0.72f), sizePx * 0.45f, progress01, opacity, seed, transformMatrix);
    }

    public static void DrawCeaselessSingularityHole(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float tiltAngle,
        float pulse01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color abyssBlack = new(5, 2, 16);
        Color royalBlue = new(16, 36, 148);
        Color nebulaCrimson = new(184, 16, 72);
        Color ultraViolet = new(118, 18, 224);
        Color hotMagenta = new(248, 42, 214);
        Color eventWhite = new(255, 238, 250);

        Effect? fx = CeaselessSingularityHoleShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uTiltAngle"]?.SetValue(tiltAngle);
            fx.Parameters["uPulse01"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uRoyalBlue"]?.SetValue(royalBlue.ToVector3());
            fx.Parameters["uNebulaCrimson"]?.SetValue(nebulaCrimson.ToVector3());
            fx.Parameters["uUltraViolet"]?.SetValue(ultraViolet.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, 0f, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(nebulaCrimson, opacity), 0f, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует компактную живую вихревую туманность на лезвии косы (CeaselessBladeNebula.fx)!
    /// </summary>
    public static void DrawCeaselessBladeNebula(
        SpriteBatch sb,
        Vector2 worldCenter,
        float sizePx,
        float rotation,
        float intensity01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || sizePx <= 12f)
            return;

        Color abyssBlack = new(4, 6, 26);
        Color deepBlue = new(14, 30, 128);
        Color deepWine = new(104, 10, 46);
        Color burgundyGlow = new(196, 20, 82);
        Color hotMagenta = new(250, 48, 214);
        Color starCyan = new(148, 234, 255);
        Color eventWhite = new(255, 246, 255);

        Effect? fx = CeaselessBladeNebulaShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBlue"]?.SetValue(deepBlue.ToVector3());
            fx.Parameters["uDeepWine"]?.SetValue(deepWine.ToVector3());
            fx.Parameters["uBurgundyGlow"]?.SetValue(burgundyGlow.ToVector3());
            fx.Parameters["uHotMagenta"]?.SetValue(hotMagenta.ToVector3());
            fx.Parameters["uStarCyan"]?.SetValue(starCyan.ToVector3());
            fx.Parameters["uEventWhite"]?.SetValue(eventWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, sizePx, sizePx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(burgundyGlow, opacity * 0.55f), rotation, bloom.Size() * 0.5f, sizePx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует компактную космическую туманность прямо на лезвии косы при замахах и ударах +
    /// вспышку лучей WeaponGlowRays из ядра гарды при попаданиях и тяжёлых замахах!
    /// </summary>
    public static void DrawCeaselessBladeEffects(SpriteBatch sb, Player owner, float swingStrength01 = 0.46f)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var cp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.CeaselessMawPlayer>();
        float hitFlash = cp.BladeHitFlash01;
        float strength = Math.Clamp(MathF.Max(swingStrength01, hitFlash), 0.42f, 1.15f);
        float active01 = Math.Clamp((strength - 0.46f) / 0.54f, 0f, 1f);
        float zVis = cp.ZDepthAlpha;
        if (zVis <= 0.05f)
            return;

        cp.GetCurrentScythePose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 bladeHead = cp.GetBladeHeadWorld();
        Vector2 collarCore = cp.GetCollarCoreWorld();
        float time = Main.GlobalTimeWrappedHourly;
        float idleBreath = 0.88f + 0.12f * MathF.Sin(time * 2.8f + owner.whoAmI);

        // 1. Всегда активная (и в idle, и в бою!) живая вихревая космическая туманность вокруг лезвия косы!
        float mistSize = MathHelper.Lerp(74f, 132f, active01) * idleBreath * (1f + hitFlash * 0.22f);
        DrawCeaselessBladeNebula(
            sb, bladeHead, mistSize,
            rotation: drawRot + time * (cp.HasActivePose ? 1.85f : 0.75f),
            intensity01: Math.Clamp(0.36f + active01 * 0.34f + hitFlash * 0.48f, 0f, 1f),
            opacity: Math.Clamp((0.56f + active01 * 0.28f + hitFlash * 0.22f) * zVis, 0f, 0.94f),
            seed: owner.whoAmI * 7.3f + 3.1f
        );

        // 2. Дефолтное мягкое свечение (s_rays) в ядре чёрной дыры гарды + усиление при замахах и попаданиях!
        float collarRayRad = MathHelper.Lerp(50f, 92f, active01) * idleBreath + hitFlash * 52f;
        float collarRayOp = Math.Clamp((0.36f + active01 * 0.22f + hitFlash * 0.48f) * idleBreath * zVis, 0f, 0.95f);
        DrawSapphireRays(
            sb, collarCore - Main.screenPosition,
            collarRayRad, time * (cp.HasActivePose ? 4.4f : 1.7f) + owner.whoAmI * 2.1f,
            new Color(4, 6, 26), new Color(248, 46, 212), new Color(255, 246, 255),
            collarRayOp, 1.45f + hitFlash * 0.20f, 0.16f
        );
        DrawSapphireRays(
            sb, collarCore - Main.screenPosition,
            collarRayRad * 0.64f, -time * (cp.HasActivePose ? 5.2f : 2.1f),
            new Color(4, 6, 26), new Color(148, 232, 255), new Color(255, 246, 255),
            collarRayOp * 0.72f, 1.38f, 0.15f
        );

        // 3. Мягкие лучи WeaponGlowRays из гарды вдоль лезвия (еле заметные в idle -> яркие в замахах и при ударе!)
        float rayCharge = Math.Clamp(0.24f * idleBreath + active01 * 0.42f + hitFlash * 0.65f, 0f, 1f);
        Texture2D glTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw.GlowAssetPath).Value;
        Vector2 gOrig = new(
            global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw.ScytheGripX,
            flip ? (glTex.Height - global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw.ScytheGripY) : global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw.ScytheGripY
        );
        DrawWeaponGlowRays(
            sb, glTex, handWorld, drawRot, gOrig, scale,
            flip ? SpriteEffects.FlipVertically : SpriteEffects.None,
            global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw.CollarCoreUv,
            rayCharge,
            new Color(4, 6, 26), new Color(248, 46, 212), new Color(255, 246, 255),
            padScale: 2.35f,
            rayLength: MathHelper.Lerp(0.30f, 0.56f, Math.Clamp(active01 + hitFlash * 0.5f, 0f, 1f)),
            rayDensity: 12f,
            intensity: (0.68f + active01 * 0.48f + hitFlash * 0.42f) * zVis
        );
    }

    public static void SpawnCeaselessNebulaBurst(Vector2 centerWorld, int count = 12, float minSpeed = 4f, float maxSpeed = 17f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => CeaselessCrimsonNebulaParticle,
                1 => CeaselessVoidShardParticle,
                2 => CeaselessRoyalBlueStarParticle,
                _ => CeaselessGravityOrbParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.75f, 1.45f), Main.rand.Next(18, 28));
        }
    }
}

/// <summary>
/// Хранит затухающие туманные Nebula-шлейфы, пространственные Nebula-разрезы рывков
/// и мощные направленные выбросы космоса позади поражённых ПКМ-атаками врагов!
/// </summary>
public sealed class CeaselessVoidAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public float RadiusPx;
        public float Angle;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float Rift;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct NebulaRiftEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct CosmicEjectionEntry
    {
        public bool Active;
        public Vector2 OriginWorld;
        public float DirAngle;
        public float SizePx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct GravConstellationEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public Vector2 DriftVel;
        public float Rotation;
        public float ScalePx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly Rectangle PixelRect = new(0, 0, 1, 1);
    private static readonly Vector2[] MiniConstPts = new Vector2[]
    {
        new(-0.85f, -0.35f), new(-0.22f, 0.38f), new(0.35f, -0.25f), new(0.88f, 0.42f)
    };

    private static readonly Color AbyssDark = new(4, 6, 26);
    private static readonly Color NearMagenta = new(248, 42, 214);
    private static readonly Color BurgundyGlow = new(194, 18, 76);
    private static readonly Color StarCyan = new(148, 232, 255);
    private static readonly Color StarWhite = new(255, 244, 255);

    private const int SlashCap = 48;
    private const int RiftCap = 26;
    private const int EjectCap = 36;
    private const int GravConstCap = 32;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly NebulaRiftEntry[] _rifts = new NebulaRiftEntry[RiftCap];
    private static readonly CosmicEjectionEntry[] _ejections = new CosmicEjectionEntry[EjectCap];
    private static readonly GravConstellationEntry[] _gravConsts = new GravConstellationEntry[GravConstCap];
    private static int _slashCur, _riftCur, _ejectCur, _gravConstCur;
    private static int _ejectSoundCd;

    private struct HitImpactEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float HitAngle;
        public float Power01;     // 0.40 (лёгкий удар) .. 1.05 (крит/ПКМ/финишер) — задаёт разную силу s_rays!
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int HitCap = 40;
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _hitCur;

    /// <summary>
    /// Спавнит многослойный космический ударный эффект с разной силой свечений s_rays (`DrawSapphireRays`),
    /// 3D-кольцом удара, вспышкой разреза CrossFlare и компактной туманностью прямо в точке попадания!
    /// </summary>
    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.65f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.16f : 0f), 0.35f, 1.15f);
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
            MaxAge = (int)MathF.Round(MathHelper.Lerp(13f, 24f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        // Пропорциональный выброс космических партиклов и игл прямо из точки попадания!
        int burstCnt = (int)MathF.Round(MathHelper.Lerp(6f, 18f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnCeaselessNebulaBurst(hitWorld, burstCnt, 4.5f, 12f + pwr * 11f);
        int needleCnt = (int)MathF.Round(MathHelper.Lerp(8f, 24f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, needleCnt, 10f, 32f + pwr * 22f,
            isCrit ? NearMagenta : BurgundyGlow, StarWhite,
            0.88f, 6, 15, 1.12f + pwr * 0.42f
        );
    }



    /// <summary>
    /// Долгоживущие изящные мини-созвездия afterimage для следа GRAV (4 яркие звезды + тончайшие нити, медленно тают ~2.5с)!
    /// </summary>
    public static void EmitLingeringConstellationAfterimage(Vector2 centerWorld, float scalePx = 38f, int maxAge = 150)
    {
        if (Main.dedServ)
            return;

        _gravConsts[_gravConstCur] = new GravConstellationEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            DriftVel = Main.rand.NextVector2Circular(0.45f, 0.45f),
            Rotation = Main.rand.NextFloat(0f, MathHelper.TwoPi),
            ScalePx = scalePx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(60, maxAge)
        };
        _gravConstCur = (_gravConstCur + 1) % GravConstCap;
    }

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.88f,
        float rift = 0.94f,
        int maxAge = 34,
        float? seedOverride = null)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _slashes[_slashCur] = new SlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Rift = Math.Clamp(rift, 0f, 1f),
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitSpatialSeam(Vector2 fromWorld, Vector2 toWorld, float widthPx = 155f, int maxAge = 36)
    {
        if (Main.dedServ)
            return;

        float riftWidth = MathF.Max(118f, widthPx * 4.4f);
        _rifts[_riftCur] = new NebulaRiftEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = riftWidth,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(18, maxAge)
        };
        _riftCur = (_riftCur + 1) % RiftCap;

        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        Vector2 dir = len > 4f ? (delta / len) : Vector2.UnitX;
        Vector2 perp = new(-dir.Y, dir.X);

        int dustCnt = Math.Clamp((int)(len / 30f), 10, 24);
        for (int d = 0; d < dustCnt; d++)
        {
            float frac = Main.rand.NextFloat(0.05f, 0.95f);
            float side = Main.rand.NextBool(2) ? 1f : -1f;
            Vector2 sp = Vector2.Lerp(fromWorld, toWorld, frac) + perp * (side * Main.rand.NextFloat(4f, 22f));
            Vector2 vel = perp * (side * Main.rand.NextFloat(3.5f, 11.0f)) + dir * Main.rand.NextFloat(-2.5f, 4.5f);
            ParticleSystemStyle st = (d % 4) switch
            {
                0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                1 => EffectDrawing.CeaselessVoidShardParticle,
                2 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                _ => EffectDrawing.CeaselessGravityOrbParticle
            };
            ParticleSystem.Spawn(st, sp, vel, Main.rand.NextFloat(0.75f, 1.45f), Main.rand.Next(18, 28));
        }
    }

    /// <summary>
    /// Взрыв-выброс космоса ПОЗАДИ врага в направлении удара ПКМ:
    /// будто чёрная дыра выплюнула всё своё содержимое сквозь цель — космос выбивается из врага,
    /// разлетается веером и всё медленнее рассеивается в полупрозрачный бордовый туман!
    /// </summary>
    public static void EmitCosmicEjection(Vector2 targetCenterWorld, Vector2 impactDir, float sizePx = 330f, int maxAge = 54)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = impactDir.SafeNormalize(Vector2.UnitX);
        float dirAng = dir.ToRotation();
        Vector2 backOrigin = targetCenterWorld + dir * 18f;

        _ejections[_ejectCur] = new CosmicEjectionEntry
        {
            Active = true,
            OriginWorld = backOrigin,
            DirAngle = dirAng,
            SizePx = Math.Clamp(sizePx, 190f, 520f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(32, maxAge)
        };
        _ejectCur = (_ejectCur + 1) % EjectCap;

        if (_ejectSoundCd <= 0)
        {
            _ejectSoundCd = 5;
            SoundEngine.PlaySound(SoundID.Item104 with { Pitch = -0.32f, Volume = 0.72f }, backOrigin);
        }

        // Направленный конус выбитого космоса: сильный стартовый импульс + высокое сопротивление (0.89-0.90) ->
        // звёзды и туманные хлопья быстро замедляются позади врага и плавно растворяются!
        EffectDrawing.SpawnParallaxNeedleWave(
            backOrigin, 16, 11f, 44f, BurgundyGlow, StarWhite,
            0.87f, 8, 20, 1.38f, coneAngle: dirAng, coneSpread: 1.15f
        );

        int count = sizePx >= 360f ? 20 : 14;
        for (int i = 0; i < count; i++)
        {
            float spread = Main.rand.NextFloat(-0.68f, 0.68f);
            Vector2 vDir = (dirAng + spread).ToRotationVector2();
            float spd = Main.rand.NextFloat(9.5f, 24.5f) * (sizePx / 330f);
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                1 => EffectDrawing.CeaselessVoidShardParticle,
                2 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                _ => EffectDrawing.CeaselessGravityOrbParticle
            };
            ParticleSystem.Spawn(
                st,
                backOrigin + vDir * Main.rand.NextFloat(4f, 26f),
                vDir * spd,
                scaleMult: Main.rand.NextFloat(0.82f, 1.62f),
                lifetimeOverride: Main.rand.Next(26, 42)
            );
        }
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_rifts, 0, _rifts.Length);
        Array.Clear(_ejections, 0, _ejections.Length);
        Array.Clear(_gravConsts, 0, _gravConsts.Length);
        Array.Clear(_hits, 0, _hits.Length);
        _ejectSoundCd = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_ejectSoundCd > 0)
            _ejectSoundCd--;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;

            // С разъедаемой дуги шлейфа отрываются и разлетаются хлопья туманности и звёздные искры!
            if (_slashes[i].Age <= 18 && _slashes[i].Age % 3 == 0)
            {
                ref readonly SlashEntry s = ref _slashes[i];
                for (int k = 0; k < 2; k++)
                {
                    float a = s.Angle - s.SwingDir * Main.rand.NextFloat(0.05f, s.ArcLength * 0.78f);
                    float la = a - s.EllipseRot;
                    float rad = s.RadiusPx * Main.rand.NextFloat(0.55f, 0.96f);
                    Vector2 localPt = new(MathF.Cos(la) * rad, MathF.Sin(la) * rad * s.ScaleY);
                    Vector2 pt = s.PivotWorld + localPt.RotatedBy(s.EllipseRot);
                    Vector2 outDir = (pt - s.PivotWorld).SafeNormalize(a.ToRotationVector2());
                    Vector2 tanDir = (a + s.SwingDir * MathHelper.PiOver2).ToRotationVector2();
                    Vector2 vel = outDir * Main.rand.NextFloat(2.5f, 7.5f) + tanDir * Main.rand.NextFloat(2.0f, 6.5f) + Main.rand.NextVector2Circular(1.8f, 1.8f);

                    ParticleSystemStyle pst = ((i + k + _slashes[i].Age) % 4) switch
                    {
                        0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                        1 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                        2 => EffectDrawing.CeaselessVoidShardParticle,
                        _ => EffectDrawing.CeaselessGravityOrbParticle
                    };
                    ParticleSystem.Spawn(pst, pt, vel, Main.rand.NextFloat(0.65f, 1.32f), Main.rand.Next(18, 30));
                }
            }

            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < RiftCap; i++)
        {
            if (!_rifts[i].Active) continue;
            _rifts[i].Age++;
            if (_rifts[i].Age >= _rifts[i].MaxAge)
                _rifts[i].Active = false;
        }

        for (int i = 0; i < EjectCap; i++)
        {
            if (!_ejections[i].Active) continue;
            _ejections[i].Age++;
            if (_ejections[i].Age >= _ejections[i].MaxAge)
                _ejections[i].Active = false;
        }

        for (int i = 0; i < GravConstCap; i++)
        {
            if (!_gravConsts[i].Active) continue;
            _gravConsts[i].Age++;
            _gravConsts[i].CenterWorld += _gravConsts[i].DriftVel;
            _gravConsts[i].DriftVel *= 0.985f;
            if (_gravConsts[i].Age >= _gravConsts[i].MaxAge)
                _gravConsts[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge)
                _hits[i].Active = false;
        }
    }

    public override void ModifyInterfaceLayers(System.Collections.Generic.List<Terraria.UI.GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new Terraria.UI.LegacyGameInterfaceLayer(
            "helluvia01: Ceaseless Maw Hit s_rays Impacts",
            delegate
            {
                DrawHitImpacts(Main.spriteBatch);
                return true;
            },
            Terraria.UI.InterfaceScaleType.None
        ));
    }

    private static void DrawHitImpacts(SpriteBatch sb)
    {
        int mawType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.CeaselessMaw>();
        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++)
            if (_hits[i].Active) anyHits = true;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == mawType)
                anyHolder = true;
        }

        if (!anyHits && !anyHolder)
            return;

        float time = Main.GlobalTimeWrappedHourly;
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

        // 0. Постоянное дефолтное свечение и туманность вокруг лезвия косы (работает и в idle, и в любых ударах/ПКМ!)
        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != mawType)
                    continue;
                var cp = pl.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.CeaselessMawPlayer>();
                EffectDrawing.DrawCeaselessBladeEffects(sb, pl, cp.EffectiveBladeMistStrength);
            }
        }

        for (int i = 0; i < HitCap; i++)
        {
            ref readonly HitImpactEntry h = ref _hits[i];
            if (!h.Active) continue;

            float p = Math.Clamp(h.Age / (float)h.MaxAge, 0f, 1f);
            float easeOut = 1f - MathF.Pow(1f - p, 2.4f);
            float fade = MathF.Pow(1f - p, 1.45f);
            float pwr = h.Power01;
            Vector2 scr = h.PosWorld - Main.screenPosition;

            // 1. Компактная вспышка туманности прямо в точке попадания!
            float puffSize = MathHelper.Lerp(62f, 155f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.60f, 1.30f, easeOut);
            EffectDrawing.DrawCeaselessBladeNebula(
                sb, h.PosWorld, puffSize, h.HitAngle + p * 1.1f,
                intensity01: Math.Clamp(pwr, 0f, 1f), opacity: 0.72f * fade, seed: h.Seed
            );

            // 2. Главные лучи s_rays (разная сила свечения по power01: от 85px на лёгких до 320px на критах/ПКМ!)
            float outerRayRad = MathHelper.Lerp(82f, 305f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.45f, 1.10f, easeOut);
            Color primaryRayCol = (i % 3 == 0) ? BurgundyGlow : NearMagenta;
            EffectDrawing.DrawSapphireRays(
                sb, scr, outerRayRad, h.Seed + time * (3.2f + pwr * 2.2f),
                AbyssDark, primaryRayCol, StarWhite,
                (0.72f + 0.42f * pwr) * fade,
                MathHelper.Lerp(1.35f, 1.78f, Math.Clamp(pwr, 0f, 1f)),
                MathHelper.Lerp(0.14f, 0.22f, Math.Clamp(pwr, 0f, 1f))
            );

            // 3. Внутренние ледяно-циановые встречные s_rays для средних, сильных и критических ударов!
            if (pwr >= 0.56f)
            {
                float innerRayRad = outerRayRad * 0.68f;
                EffectDrawing.DrawSapphireRays(
                    sb, scr, innerRayRad, -h.Seed * 1.3f - time * 4.8f,
                    AbyssDark, StarCyan, StarWhite,
                    (0.65f + 0.45f * (pwr - 0.4f)) * fade,
                    1.55f,
                    0.16f
                );
            }

            // 4. Наклонное 3D-кольцо ударного пробоя (двойное на критах / тяжёлых ПКМ!)
            float ringRad = MathHelper.Lerp(32f, 118f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.15f, easeOut);
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad,
                time * 6.0f + h.Seed, 0f, 1.05f, h.HitAngle,
                (h.IsCrit ? StarCyan : NearMagenta) * (0.82f * fade), additive: true
            );
            if (h.IsCrit || pwr >= 0.85f)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad * 0.78f,
                    -time * 7.2f, 0.88f, 0.35f, h.HitAngle + MathHelper.PiOver2,
                    StarWhite * (0.78f * fade), additive: true
                );
            }

            // 5. Острая вспышка разреза CrossFlare вдоль линии удара!
            float flareLen = MathHelper.Lerp(95f, 290f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.08f, easeOut);
            float flareThick = MathHelper.Lerp(7f, 17f, Math.Clamp(pwr, 0f, 1f));
            EffectDrawing.DrawSharpCrossFlare(
                scr, h.HitAngle, p, flareLen, flareThick,
                AbyssDark, h.IsCrit ? NearMagenta : BurgundyGlow, StarWhite,
                opacity: (0.82f + 0.16f * pwr) * fade,
                crossRatio: h.IsCrit ? 0.72f : 0.48f
            );
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < RiftCap && !any; i++) if (_rifts[i].Active) any = true;
        for (int i = 0; i < EjectCap && !any; i++) if (_ejections[i].Active) any = true;
        for (int i = 0; i < GravConstCap && !any; i++) if (_gravConsts[i].Active) any = true;
        if (!any)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // 1. Взрывы-выбросы космоса позади поражённых врагов (медленно рассеиваются и становятся прозрачнее!)
        for (int i = 0; i < EjectCap; i++)
        {
            ref readonly CosmicEjectionEntry e = ref _ejections[i];
            if (!e.Active) continue;
            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float stampIn = Math.Clamp(e.Age / 3f, 0f, 1f);

            EffectDrawing.DrawCeaselessCosmicEjection(
                sb, e.OriginWorld, e.DirAngle, e.SizePx, progress01: p, opacity: 0.98f * stampIn, seed: e.Seed
            );
        }

        // 2. После-шлейфы: БЕЗ масштабирования и БЕЗ линейного opacity — разъедаются дырами и разлетаются в туман через uDissolve01!
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float diss = MathF.Pow(p, 0.86f);
            float tailClean = 1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f);
            float op = s.StartOpacity * tailClean;
            if (op <= 0.01f) continue;

            EffectDrawing.DrawCeaselessVoidSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.Rift * (1f - 0.55f * p), diss, s.Seed
            );
        }

        // 3. Мощные пространственные Nebula-разрезы рывков (`CeaselessNebulaRift.fx`!)
        for (int i = 0; i < RiftCap; i++)
        {
            ref readonly NebulaRiftEntry c = ref _rifts[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float stampIn = Math.Clamp(c.Age / 3f, 0f, 1f);
            float op = stampIn * (1f - MathF.Pow(p, 1.55f));

            EffectDrawing.DrawCeaselessNebulaRift(
                sb, c.FromWorld, c.ToWorld, c.WidthPx, progress01: p, opacity: 0.96f * op, seed: c.Seed
            );

            Vector2 delta = c.ToWorld - c.FromWorld;
            float len = delta.Length();
            if (len > 150f && p < 0.72f)
            {
                float rFade = (1f - p / 0.72f);
                float rot = delta.ToRotation();
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                EffectDrawing.Draw3DGyroscopeQuad(
                    sb, EffectDrawing.SoftShockwaveRing, mid,
                    MathHelper.Lerp(26f, 118f, p), time * 6.5f + c.Seed, 0f, 1.18f, rot,
                    NearMagenta * (0.68f * rFade), additive: true
                );
            }
        }

        // 4. Долгие изящные мини-созвездия afterimage позади GRAV!
        Texture2D pix = TextureAssets.MagicPixel.Value;
        for (int i = 0; i < GravConstCap; i++)
        {
            ref readonly GravConstellationEntry gc = ref _gravConsts[i];
            if (!gc.Active) continue;
            float p = Math.Clamp(gc.Age / (float)gc.MaxAge, 0f, 1f);
            float fadeIn = Math.Clamp(gc.Age / 8f, 0f, 1f);
            float fadeOut = 1f - MathF.Pow(Math.Clamp((p - 0.40f) / 0.60f, 0f, 1f), 1.6f);
            float op = fadeIn * fadeOut * 0.90f;
            if (op <= 0.02f) continue;

            Vector2 scrC = gc.CenterWorld - Main.screenPosition;
            Vector2[] pts = new Vector2[4];
            for (int v = 0; v < 4; v++)
                pts[v] = scrC + MiniConstPts[v].RotatedBy(gc.Rotation) * (gc.ScalePx * (1f + p * 0.12f));

            for (int e = 0; e < 3; e++)
            {
                Vector2 seg = pts[e + 1] - pts[e];
                float len = seg.Length();
                if (len < 1f) continue;
                sb.Draw(pix, pts[e], PixelRect, EffectDrawing.Emission(StarCyan, 0.42f * op), seg.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, 1.15f), SpriteEffects.None, 0f);
            }
            for (int v = 0; v < 4; v++)
            {
                float tw = 0.70f + 0.30f * MathF.Sin(time * 8.5f + gc.Seed + v * 2.1f);
                EffectDrawing.DrawSharpCrossFlare(
                    pts[v], gc.Rotation * 0.2f, 0.20f, (v == 1 || v == 2 ? 22f : 16f) * tw, 2.8f,
                    AbyssDark, v % 2 == 0 ? StarCyan : NearMagenta, StarWhite, op * tw, 0.92f
                );
            }
        }

        sb.End();
    }
}

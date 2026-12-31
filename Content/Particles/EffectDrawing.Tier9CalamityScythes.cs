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
    public static Effect? CalamityScytheSlash3DShader =>
        GetShader("helluvia01/Content/Effects/CalamityScytheSlash3D");

    public static Effect? CalamityScytheSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/CalamityScytheSlashDissolve");

    public static Effect? CalamityScytheShadowVeilShader =>
        GetShader("helluvia01/Content/Effects/CalamityScytheShadowVeil");

    public static Effect? CalamityScytheVolumetricSmokeShader =>
        GetShader("helluvia01/Content/Effects/CalamityScytheVolumetricSmoke");

    public static Effect? CalamityScythePixelSortFlashShader =>
        GetShader("helluvia01/Content/Effects/CalamityScythePixelSortFlash");

    public static readonly ParticleSystemStyle CalamityVoidSmokeOrb = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 1, 3),
        MainColor = new Color(28, 4, 8),
        CoreColor = new Color(168, 16, 26),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle CalamityBloodEmber = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(14, 2, 4),
        MainColor = new Color(235, 34, 26),
        CoreColor = new Color(255, 138, 28),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle CalamityRubyShard = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(8, 1, 4),
        MainColor = new Color(192, 18, 28),
        CoreColor = new Color(255, 108, 24),
        AlignToVelocity = false,
        AngularVelocity = 0.32f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.88f
    };

    public static readonly ParticleSystemStyle CalamityBlackNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(2, 1, 3),
        MainColor = new Color(10, 2, 5),
        CoreColor = new Color(142, 14, 24),
        BloomHalo = false,
        Lifetime = 16,
        Drag = 0.88f,
        StretchBySpeed = 8.4f
    };

    public static readonly ParticleSystemStyle CalamityRazorNeedle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 2, 4),
        MainColor = new Color(238, 28, 30),
        CoreColor = new Color(255, 136, 30),
        Lifetime = 15,
        Drag = 0.87f,
        StretchBySpeed = 9.0f
    };

    public static void PlayCalamityScytheSlashSound(Vector2 worldPos, float pitchShift = 0f, float volume = 0.92f, bool isHeavy = false)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Math.Clamp(-0.18f + pitchShift, -0.8f, 0.55f), Volume = volume * 0.94f }, worldPos);
        if (isHeavy)
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = Math.Clamp(-0.22f + pitchShift * 0.5f, -0.8f, 0.4f), Volume = volume * 0.86f }, worldPos);
    }

    /// <summary>
    /// Выпускает веер угольно-чёрных и красно-оранжевых игл (в стиле ShadowStep `SpawnShadowBlackNeedleWave`!).
    /// </summary>
    /// <summary>
    /// Выпускает плотный веер `parallaxNeedle`: ~70% УГОЛЬНО-ЧЁРНЫХ игл + ~30% ОГНЕННО-ОРАНЖЕВЫХ игл!
    /// </summary>
    public static void SpawnCalamityBlackNeedleWave(
        Vector2 originWorld,
        int count,
        float minSpeed,
        float maxSpeed,
        float lengthScale = 1.28f,
        float? coneAngle = null,
        float coneSpread = MathHelper.TwoPi)
    {
        if (Main.dedServ || count <= 0)
            return;

        int blackCount = Math.Max(2, (int)MathF.Round(count * 0.72f));
        int orangeCount = Math.Max(1, count - blackCount);

        // 1. ~72% глубоких ЧЁРНЫХ параллакс-игл (чёрное тело + едва тлеющая тёмно-бордовая кромка)
        SpawnParallaxNeedleWave(
            originWorld,
            blackCount,
            minSpeed,
            maxSpeed,
            new Color(4, 1, 3),
            new Color(52, 6, 12),
            0.88f,
            8,
            18,
            lengthScale * 1.06f,
            coneAngle: coneAngle,
            coneSpread: coneSpread
        );

        // 2. ~28% ярких ОРАНЖЕВЫХ параллакс-игл для резкого контраста
        SpawnParallaxNeedleWave(
            originWorld,
            orangeCount,
            minSpeed * 1.08f,
            maxSpeed * 1.12f,
            new Color(255, 96, 16),
            new Color(255, 184, 58),
            0.87f,
            7,
            15,
            lengthScale * 0.96f,
            coneAngle: coneAngle,
            coneSpread: coneSpread
        );

        // 3. Дополнительные чёрные и оранжевые иглы-частицы (75% чёрных / 25% оранжевых)
        int extraCnt = Math.Max(3, count / 2);
        for (int i = 0; i < extraCnt; i++)
        {
            float ang = coneAngle.HasValue
                ? coneAngle.Value + Main.rand.NextFloat(-coneSpread * 0.5f, coneSpread * 0.5f)
                : Main.rand.NextFloat(MathHelper.TwoPi);
            float spd = Main.rand.NextFloat(minSpeed * 0.48f, maxSpeed * 0.62f);
            ParticleSystem.Spawn(
                (i % 4 == 0) ? CalamityRazorNeedle : CalamityBlackNeedleParticle,
                originWorld + Main.rand.NextVector2Circular(10f, 10f),
                ang.ToRotationVector2() * spd,
                scaleMult: Main.rand.NextFloat(0.88f, 1.42f) * lengthScale,
                lifetimeOverride: Main.rand.Next(11, 18)
            );
        }
    }

    /// <summary>
    /// Рисует одноручную косу (`Left` или `Right` 160×160) строго за точку хвата рукояти (`gripOrigin`),
    /// с чёрной теневой обводкой и красно-оранжевым `_Glow`, чтобы косы были чётко видны и в покое, и в атаке!
    /// </summary>
    public static void DrawCalamityScytheInWorld(
        SpriteBatch sb,
        bool isRightScythe,
        Vector2 handWorld,
        float drawRot,
        float scale,
        bool flipHorizontal,
        Color lightColor,
        float glowBoost = 1.0f,
        float shadowAlpha = 0.78f)
    {
        if (Main.dedServ)
            return;

        string basePath = isRightScythe
            ? global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythes.RightAssetPath
            : global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythes.LeftAssetPath;
        string glowPath = isRightScythe
            ? global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythes.RightGlowAssetPath
            : global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythes.LeftGlowAssetPath;

        Texture2D tex = Texture(basePath).Value;
        Texture2D glow = Texture(glowPath).Value;
        float gripX = isRightScythe ? 65f : 94f;
        if (flipHorizontal)
            gripX = tex.Width - gripX;
        Vector2 origin = new(gripX, 126f);
        SpriteEffects fx = flipHorizontal ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 scr = handWorld - Main.screenPosition;

        // 1. Чёрная теневая обводка-ореол вокруг косы (ShadowStep тень!)
        if (shadowAlpha > 0.02f)
        {
            Color shCol = Surface(new Color(4, 1, 3), shadowAlpha);
            sb.Draw(tex, scr + new Vector2(2.2f, 0f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(-2.2f, 0f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(0f, 2.2f), null, shCol, drawRot, origin, scale, fx, 0f);
            sb.Draw(tex, scr + new Vector2(0f, -2.2f), null, shCol, drawRot, origin, scale, fx, 0f);
        }

        // 2. Сам спрайт косы + красно-оранжевое свечение рун и кромки!
        sb.Draw(tex, scr, null, lightColor, drawRot, origin, scale, fx, 0f);
        sb.Draw(glow, scr, null, Emission(new Color(230, 22, 32), 1.65f * glowBoost), drawRot, origin, scale, fx, 0f);
        sb.Draw(glow, scr, null, Emission(new Color(255, 108, 22), 0.78f * glowBoost), drawRot, origin, scale, fx, 0f);
    }

    public static void DrawCalamityScytheSlash3D(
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

        Color abyssBlack = new(6, 1, 3);
        Color deepBurgundy = new(86, 5, 14);
        Color crimsonRed = new(218, 18, 26);
        Color emberOrange = new(255, 96, 18);
        Color hotAmber = new(255, 152, 34);

        // Приглушённая глубокая яркость (без белого засвета!)
        float finalOp = Math.Clamp(opacity * 0.88f, 0f, 1f);

        Effect? fx = CalamityScytheSlash3DShader;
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
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBurgundy"]?.SetValue(deepBurgundy.ToVector3());
            fx.Parameters["uCrimsonRed"]?.SetValue(crimsonRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());
            fx.Parameters["uHotAmber"]?.SetValue(hotAmber.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, abyssBlack, crimsonRed, emberOrange, transformMatrix);
    }

    public static void DrawCalamityScytheSlashDissolve(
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

        Color abyssBlack = new(6, 1, 3);
        Color deepBurgundy = new(86, 5, 14);
        Color crimsonRed = new(218, 18, 26);
        Color emberOrange = new(255, 96, 18);
        Color hotAmber = new(255, 152, 34);

        float finalOp = Math.Clamp(opacity * 0.86f, 0f, 1f);

        Effect? fx = CalamityScytheSlashDissolveShader;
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
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBurgundy"]?.SetValue(deepBurgundy.ToVector3());
            fx.Parameters["uCrimsonRed"]?.SetValue(crimsonRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());
            fx.Parameters["uHotAmber"]?.SetValue(hotAmber.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp * (1f - dissolve01), 0.4f, seed, abyssBlack, crimsonRed, emberOrange, transformMatrix);
    }

    public static void DrawCalamityScytheShadowVeil(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float dissolve01,
        float pulse01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        Color abyssBlack = new(5, 1, 3);
        Color deepBurgundy = new(82, 5, 14);
        Color crimsonRed = new(226, 22, 30);
        Color emberOrange = new(255, 108, 22);

        Effect? fx = CalamityScytheShadowVeilShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uPulse01"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBurgundy"]?.SetValue(deepBurgundy.ToVector3());
            fx.Parameters["uCrimsonRed"]?.SetValue(crimsonRed.ToVector3());
            fx.Parameters["uCoreWhite"]?.SetValue(emberOrange.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Surface(abyssBlack, opacity * 0.72f * (1f - dissolve01)), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует летящий 3D теневой конус (ориентированный носом вперёд по `dashDir`) с 3D-кольцами обтекания!
    /// </summary>
    public static void DrawCalamityScytheShadowCone(
        SpriteBatch sb,
        Vector2 worldCenter,
        Vector2 dashDir,
        float lengthPx = 195f,
        float widthPx = 104f,
        float opacity = 0.96f,
        float seed = 7.3f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 dir = dashDir.SafeNormalize(Vector2.UnitX);
        float rot = dir.ToRotation();
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Сам летящий 3D конус (`CalamityScytheShadowVeil.fx` v95_3, смещён чуть назад чтобы нос был впереди игрока!)
        Vector2 coneCenter = worldCenter - dir * (lengthPx * 0.14f);
        DrawCalamityScytheShadowVeil(sb, coneCenter, lengthPx, widthPx, rot, 0.0f, 0.90f, opacity, seed);

        // 2. Пара тёмно-оранжевых 3D-колец аэродинамического обтекания вдоль корпуса конуса!
        Color abyssBlack = new(5, 1, 3);
        Color emberOrange = new(255, 96, 18);
        Draw3DGyroscopeQuad(sb, SoftShockwaveRing, worldCenter - dir * 16f, widthPx * 0.44f, time * 11f + seed, 0f, 1.24f, rot, Surface(abyssBlack, 0.85f * opacity), additive: false);
        Draw3DGyroscopeQuad(sb, SoftShockwaveRing, worldCenter - dir * 24f, widthPx * 0.38f, -time * 13f + seed, 0f, 1.24f, rot, emberOrange * (0.68f * opacity), additive: true);
    }

    /// <summary>
    /// Рисует рваный несимметричный чёрно-бордово-оранжевый дым в стиле ShadowStep (`CalamityScytheVolumetricSmoke.fx`)!
    /// </summary>
    public static void DrawCalamityScytheVolumetricSmoke(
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

        Color abyssBlack = new(5, 1, 3);
        Color deepBurgundy = new(84, 6, 14);
        Color crimsonRed = new(212, 20, 26);
        Color emberOrange = new(255, 108, 20);

        Vector2 f = flowDir.LengthSquared() > 0.001f ? Vector2.Normalize(flowDir) : new Vector2(0f, -1f);

        Effect? fx = CalamityScytheVolumetricSmokeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uFlowDirX"]?.SetValue(f.X);
            fx.Parameters["uFlowDirY"]?.SetValue(f.Y);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssBlack"]?.SetValue(abyssBlack.ToVector3());
            fx.Parameters["uDeepBurgundy"]?.SetValue(deepBurgundy.ToVector3());
            fx.Parameters["uCrimsonRed"]?.SetValue(crimsonRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        float fd = (1f - progress01) * opacity * 0.45f;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Surface(abyssBlack, fd), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void SpawnCalamityScytheBurst(Vector2 centerWorld, int count = 16, float minSpeed = 5f, float maxSpeed = 22f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 5) switch
            {
                0 => CalamityVoidSmokeOrb,
                1 => CalamityBlackNeedleParticle,
                2 => CalamityBloodEmber,
                3 => CalamityRubyShard,
                _ => CalamityRazorNeedle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.70f, 1.44f), Main.rand.Next(12, 22));
        }
    }
}

/// <summary>
/// Живая теневая аура Дементора (чёрный + бордовый + оранжевый) вокруг кос и персонажа даже в покое (как в ShadowStep!).
/// </summary>
public sealed class CalamityScytheIdleShadowAuraSystem : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythes>();
        bool any = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead && p.HeldItem.type == itemType)
            {
                any = true;
                break;
            }
        }
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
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

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.HeldItem.type != itemType)
                continue;

            var sp = p.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.CalamityTwinScythesPlayer>();
            Vector2 flow = p.velocity.LengthSquared() > 1f
                ? Vector2.Normalize(p.velocity)
                : new Vector2(0f, -1f);

            // Мягкая тёмно-оранжевая теневая аура вокруг игрока и обеих кос в покое!
            float diam = sp.IsInShadowForm ? 168f : 112f;
            float op = sp.IsInShadowForm ? 0.94f : 0.68f;
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(
                sb, p.MountedCenter + new Vector2(0f, 4f),
                diam * 1.18f, diam * 0.88f, 0f,
                progress01: sp.IsInShadowForm ? 0.14f : 0.22f,
                opacity: op, seed: i * 11.7f + 3.1f, flowDir: flow
            );

            if (!sp.HasActiveHoldout && !sp.IsInShadowForm)
            {
                for (int h = 0; h < 2; h++)
                {
                    sp.GetScytheBladeTipWorld(h == 1, out Vector2 tipPos);
                    EffectDrawing.DrawCalamityScytheVolumetricSmoke(
                        sb, tipPos,
                        68f, 52f, time * (h == 1 ? 0.9f : -0.9f),
                        progress01: 0.24f, opacity: 0.62f,
                        seed: i * 19.3f + h * 17.7f,
                        flowDir: new Vector2(-p.direction * 0.4f, -1f)
                    );
                }
            }
        }

        sb.End();
    }
}

/// <summary>
/// Единая визуальная система Calamity Twin Scythes (v95_2):
/// - Быстрые dissolve-следы 3D ударов (`CalamityScytheSlashDissolve.fx`);
/// - Несимметричный вытянутый рваный чёрно-красно-оранжевый дым (`CalamityScytheVolumetricSmoke.fx`, ZERO кругов!);
/// - Двойная экранная вспышка `BLACK+RED` -> `RED+BLACK` с резким `Pixel-Sort` для Навыка 3;
/// - Теневые коридоры и чёрно-ало-оранжевые вспышки попаданий!
/// </summary>
public sealed class CalamityScythesFxSystem : ModSystem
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

    private struct VolumetricSmokeEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float Drag;
        public Vector2 FlowDir;
        public Vector2 TargetPosWorld;
        public bool IsCondensing;
        public float StartSizePx;
        public float EndSizePx;
        public float AspectX; // Разный aspect ratio у каждого клуба -> ZERO повторяющихся кругов!
        public float AspectY;
        public float Rotation;
        public float Spin;
        public float Opacity;
        public float Seed;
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

    /// <summary>
    /// Дымный чёрный плотный 3D shockwave, летящий назад от игрока (например, перед ударом Phantom Lunge!).
    /// </summary>
    private struct DarkSmokeShockwaveEntry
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

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color DeepBurgundy = new(86, 5, 14);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);
    private static readonly Color HotAmber = new(255, 152, 34);

    private const int SlashCap = 56;
    private const int SmokeCap = 176;
    private const int CorridorCap = 24;
    private const int DarkWaveCap = 48;
    private const int HitCap = 64;

    private static readonly DissolveSlashEntry[] _slashes = new DissolveSlashEntry[SlashCap];
    private static readonly VolumetricSmokeEntry[] _smokes = new VolumetricSmokeEntry[SmokeCap];
    private static readonly ShadowCorridorEntry[] _corridors = new ShadowCorridorEntry[CorridorCap];
    private static readonly DarkSmokeShockwaveEntry[] _darkWaves = new DarkSmokeShockwaveEntry[DarkWaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _slashCur, _smokeCur, _corridorCur, _darkWaveCur, _hitCur;

    // Две резкие masked-вспышки Навыка 3 через нативный пайплайн EffectDrawing.ApplyMaskedBwPass
    // (ScreenPostProcessSystem.RequestMaskedBw + MaskedBwParams.FullScreenSilhouette, как у MinaBoss)
    // + нативный EffectDrawing.ApplyPixelSortPass пока активны цвета!
    private static int _pixelSortFlashTicks;
    private static int _pixelSortTotalTicks;
    private static Vector2 _pixelSortFocusWorld;

    public static void TriggerBlackRedPixelSortFlashes(int totalTicks = 14, Vector2? focusWorld = null)
    {
        if (Main.dedServ)
            return;
        _pixelSortTotalTicks = Math.Max(10, totalTicks);
        _pixelSortFlashTicks = _pixelSortTotalTicks;
        _pixelSortFocusWorld = focusWorld ?? (Main.LocalPlayer is { active: true } lp ? lp.MountedCenter : Vector2.Zero);
    }

    public static void EmitDissolveSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.92f,
        int maxAge = 14)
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

    /// <summary>
    /// Выбрасывает рваные несимметричные 3D-клубы чёрно-красно-оранжевого дыма с физикой
    /// (сначала резкий рывок -> замедление -> быстрый распад, вытянутые по скорости, ZERO повторяющихся кругов!).
    /// </summary>
    public static void EmitVolumetricSmokeBurst(
        Vector2 centerWorld,
        int count = 10,
        float minSpeed = 9f,
        float maxSpeed = 24f,
        float startSizePx = 74f,
        float endSizePx = 195f,
        float drag = 0.87f,
        int maxAge = 28,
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

            _smokes[_smokeCur] = new VolumetricSmokeEntry
            {
                Active = true,
                PosWorld = centerWorld + Main.rand.NextVector2Circular(18f, 18f),
                Vel = dir * spd,
                Drag = Math.Clamp(drag, 0.78f, 0.96f),
                FlowDir = dir,
                TargetPosWorld = Vector2.Zero,
                IsCondensing = false,
                StartSizePx = startSizePx * Main.rand.NextFloat(0.75f, 1.28f),
                EndSizePx = endSizePx * Main.rand.NextFloat(0.78f, 1.38f),
                AspectX = Main.rand.NextFloat(1.18f, 1.72f),
                AspectY = Main.rand.NextFloat(0.62f, 0.96f),
                Rotation = ang + Main.rand.NextFloat(-0.45f, 0.45f),
                Spin = Main.rand.NextFloat(-0.045f, 0.045f),
                Opacity = Main.rand.NextFloat(0.78f, 0.96f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Math.Max(14, (int)(maxAge * Main.rand.NextFloat(0.76f, 1.22f)))
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    public static void EmitCondensingMistIntoPoint(Vector2 targetWorld, int count = 16, float ringRadiusPx = 195f, int durationTicks = 17)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.26f, 0.26f);
            float rad = ringRadiusPx * Main.rand.NextFloat(0.70f, 1.22f);
            Vector2 startPt = targetWorld + ang.ToRotationVector2() * rad;
            Vector2 inDir = (targetWorld - startPt).SafeNormalize(Vector2.UnitX);

            _smokes[_smokeCur] = new VolumetricSmokeEntry
            {
                Active = true,
                PosWorld = startPt,
                Vel = Vector2.Zero,
                Drag = 1f,
                FlowDir = inDir,
                TargetPosWorld = targetWorld + Main.rand.NextVector2Circular(12f, 12f),
                IsCondensing = true,
                StartSizePx = Main.rand.NextFloat(86f, 148f),
                EndSizePx = Main.rand.NextFloat(42f, 76f),
                AspectX = Main.rand.NextFloat(1.25f, 1.75f),
                AspectY = Main.rand.NextFloat(0.60f, 0.90f),
                Rotation = inDir.ToRotation(),
                Spin = Main.rand.NextFloat(-0.08f, 0.08f),
                Opacity = 0.94f,
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Math.Max(8, durationTicks)
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    /// <summary>
    /// Выпускает плотный дымный ЧЁРНЫЙ 3D shockwave, летящий вдоль `moveDir` (назад от игрока при Phantom Lunge)!
    /// </summary>
    public static void EmitDarkSmokeShockwave(
        Vector2 posWorld,
        Vector2 moveDir,
        float speed = 13.5f,
        float startRad = 26f,
        float endRad = 158f,
        int maxAge = 19,
        int delayTicks = 0)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = moveDir.SafeNormalize(Vector2.UnitX);
        _darkWaves[_darkWaveCur] = new DarkSmokeShockwaveEntry
        {
            Active = true,
            PosWorld = posWorld,
            Vel = dir * speed,
            Drag = 0.91f,
            AxisAngle = dir.ToRotation(),
            FlowDir = dir,
            StartRad = startRad,
            EndRad = endRad,
            Seed = Main.rand.NextFloat(0f, 100f),
            DelayTicks = Math.Max(0, delayTicks),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _darkWaveCur = (_darkWaveCur + 1) % DarkWaveCap;
    }

    public static void EmitShadowCorridor(Vector2 fromWorld, Vector2 toWorld, float widthPx = 24f, int maxAge = 20)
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
            MaxAge = Math.Max(10, maxAge)
        };
        _corridorCur = (_corridorCur + 1) % CorridorCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.80f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.16f : 0f), 0.45f, 1.35f);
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
            MaxAge = (int)MathF.Round(MathHelper.Lerp(11f, 20f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        EffectDrawing.SpawnCalamityScytheBurst(hitWorld, (int)MathF.Round(6f + pwr * 10f), 5f, 15f + pwr * 11f);
        EffectDrawing.SpawnCalamityBlackNeedleWave(hitWorld, (int)MathF.Round(8f + pwr * 10f), 12f, 40f + pwr * 22f, 1.15f + pwr * 0.30f);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_smokes, 0, _smokes.Length);
        Array.Clear(_corridors, 0, _corridors.Length);
        Array.Clear(_darkWaves, 0, _darkWaves.Length);
        Array.Clear(_hits, 0, _hits.Length);
        _pixelSortFlashTicks = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_pixelSortFlashTicks > 0)
        {
            int age = _pixelSortTotalTicks - _pixelSortFlashTicks;
            _pixelSortFlashTicks--;

            Player? lp = Main.LocalPlayer;
            if (lp != null && lp.active && !lp.dead)
            {
                Vector2 focus = _pixelSortFocusWorld != Vector2.Zero ? _pixelSortFocusWorld : lp.MountedCenter;
                float fxScale = WeaponScreenEffectSystem.ResolveScale(lp, lp.HeldItem, 1.0f);
                if (fxScale > 0.05f)
                {
                    int half = _pixelSortTotalTicks / 2; // 7 тиков на первую вспышку, 7 на вторую
                    Color starkBlack = new(5, 1, 3);
                    Color starkRed = new(240, 18, 40);

                    if (age < half - 1)
                    {
                        // Вспышка 1: BLACK + RED через нативный MaskedBw (FullScreenSilhouette -> ApplyMaskedBwPass)
                        float intensity = (age == half - 2 ? 0.78f : 1.0f) * Math.Clamp(fxScale, 0f, 1f);
                        ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.FullScreenSilhouette(
                            bgColor: starkBlack,
                            fgColor: starkRed,
                            intensity: intensity,
                            threshold: 0.14f,
                            contrast: 12f
                        ));

                        if (age == 0)
                        {
                            WeaponScreenEffectSystem.TriggerPixelSort(
                                lp, focus,
                                strength: 0.98f,
                                angle: -0.38f,
                                threshold: 0.10f,
                                streakLength: 0.26f,
                                decay: 0.30f,
                                item: lp.HeldItem,
                                weaponBaseScale: 1.0f
                            );
                        }
                    }
                    else if (age >= half)
                    {
                        // Вспышка 2: резкая инверсия RED + BLACK через нативный MaskedBw (FullScreenSilhouette)
                        bool isLast = (age >= _pixelSortTotalTicks - 1);
                        float intensity = (isLast ? 0.68f : 1.0f) * Math.Clamp(fxScale, 0f, 1f);
                        ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.FullScreenSilhouette(
                            bgColor: starkRed,
                            fgColor: starkBlack,
                            intensity: intensity,
                            threshold: 0.14f,
                            contrast: 12f
                        ));

                        if (age == half)
                        {
                            WeaponScreenEffectSystem.TriggerPixelSort(
                                lp, focus,
                                strength: 1.00f,
                                angle: 0.38f,
                                threshold: 0.10f,
                                streakLength: 0.28f,
                                decay: 0.30f,
                                item: lp.HeldItem,
                                weaponBaseScale: 1.0f
                            );
                        }
                    }
                    // age == half - 1: 1-тиковый чёткий разрыв между BLACK+RED и RED+BLACK
                }
            }
        }

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age >= _slashes[i].MaxAge) _slashes[i].Active = false;
        }

        for (int i = 0; i < SmokeCap; i++)
        {
            if (!_smokes[i].Active) continue;
            _smokes[i].Age++;
            if (_smokes[i].IsCondensing)
            {
                float rem = Math.Max(1f, _smokes[i].MaxAge - _smokes[i].Age + 1f);
                _smokes[i].PosWorld = Vector2.Lerp(_smokes[i].PosWorld, _smokes[i].TargetPosWorld, Math.Clamp(1.65f / rem, 0.14f, 0.65f));
            }
            else
            {
                _smokes[i].PosWorld += _smokes[i].Vel;
                _smokes[i].Vel *= _smokes[i].Drag;
            }
            _smokes[i].Rotation += _smokes[i].Spin;
            if (_smokes[i].Age >= _smokes[i].MaxAge) _smokes[i].Active = false;
        }

        for (int i = 0; i < CorridorCap; i++)
        {
            if (!_corridors[i].Active) continue;
            _corridors[i].Age++;
            if (_corridors[i].Age >= _corridors[i].MaxAge) _corridors[i].Active = false;
        }

        for (int i = 0; i < DarkWaveCap; i++)
        {
            if (!_darkWaves[i].Active) continue;
            if (_darkWaves[i].DelayTicks > 0)
            {
                _darkWaves[i].DelayTicks--;
                continue;
            }
            _darkWaves[i].Age++;
            _darkWaves[i].PosWorld += _darkWaves[i].Vel;
            _darkWaves[i].Vel *= _darkWaves[i].Drag;
            if (_darkWaves[i].Age >= _darkWaves[i].MaxAge) _darkWaves[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge) _hits[i].Active = false;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Calamity Twin Scythes Dissolve, Volumetric Smoke & PixelSort Flash",
            delegate
            {
                DrawScythesOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawScythesOverlay(SpriteBatch sb)
    {
        bool anySlash = false;
        for (int i = 0; i < SlashCap && !anySlash; i++) if (_slashes[i].Active) anySlash = true;
        bool anySmoke = false;
        for (int i = 0; i < SmokeCap && !anySmoke; i++) if (_smokes[i].Active) anySmoke = true;
        bool anyCorr = false;
        for (int i = 0; i < CorridorCap && !anyCorr; i++) if (_corridors[i].Active) anyCorr = true;
        bool anyDarkWave = false;
        for (int i = 0; i < DarkWaveCap && !anyDarkWave; i++) if (_darkWaves[i].Active && _darkWaves[i].DelayTicks <= 0) anyDarkWave = true;
        bool anyHit = false;
        for (int i = 0; i < HitCap && !anyHit; i++) if (_hits[i].Active) anyHit = true;

        if (!anySlash && !anySmoke && !anyCorr && !anyDarkWave && !anyHit)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        if (anySlash || anySmoke || anyCorr || anyDarkWave || anyHit)
        {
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

            // 1. Рваный несимметричный чёрно-красно-оранжевый дым (`CalamityScytheVolumetricSmoke.fx`)
            if (anySmoke)
            {
                for (int i = 0; i < SmokeCap; i++)
                {
                    ref readonly VolumetricSmokeEntry sm = ref _smokes[i];
                    if (!sm.Active) continue;
                    float p = Math.Clamp(sm.Age / (float)sm.MaxAge, 0f, 1f);
                    float ease = sm.IsCondensing ? (p * p) : (1f - MathF.Pow(1f - p, 2.0f));
                    float sz = MathHelper.Lerp(sm.StartSizePx, sm.EndSizePx, ease);
                    float shaderProg = sm.IsCondensing ? (0.16f + 0.24f * (1f - p)) : p;
                    EffectDrawing.DrawCalamityScytheVolumetricSmoke(
                        sb, sm.PosWorld, sz * sm.AspectX, sz * sm.AspectY,
                        sm.Rotation, shaderProg, sm.Opacity, sm.Seed, sm.FlowDir
                    );
                }
            }

            // 2. Быстро растворяющиеся чёрно-бордово-оранжевые 3D слэши (`CalamityScytheSlashDissolve.fx`)
            if (anySlash)
            {
                for (int i = 0; i < SlashCap; i++)
                {
                    ref readonly DissolveSlashEntry s = ref _slashes[i];
                    if (!s.Active) continue;
                    float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
                    EffectDrawing.DrawCalamityScytheSlashDissolve(
                        sb, s.PivotWorld, s.RadiusPx, s.CurrentAngle, s.SwingDir,
                        s.ArcLength, s.EllipseRot, s.ScaleY, s.Opacity, p, s.Seed
                    );
                }
            }

            // 2.5. Плотные дымные ЧЁРНЫЕ 3D shockwave (Phantom Lunge и рывки!)
            if (anyDarkWave)
            {
                for (int i = 0; i < DarkWaveCap; i++)
                {
                    ref readonly DarkSmokeShockwaveEntry w = ref _darkWaves[i];
                    if (!w.Active || w.DelayTicks > 0) continue;
                    float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                    float ease = 1f - MathF.Pow(1f - p, 2.2f);
                    float fade = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.35f);
                    float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);

                    // Густой рваный чёрно-оранжевый дым, несущийся прямо на ударном кольце!
                    EffectDrawing.DrawCalamityScytheVolumetricSmoke(
                        sb, w.PosWorld, rad * 1.95f, rad * 1.45f,
                        w.AxisAngle, p * 0.85f, 0.92f * fade, w.Seed, w.FlowDir
                    );
                    // Двойное плотное УГОЛЬНО-ЧЁРНОЕ 3D shockwave-кольцо + тонкая огненно-багровая кромка!
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.06f, time * 8f + w.Seed, 0f, 1.24f, w.AxisAngle, EffectDrawing.Surface(AbyssBlack, 0.96f * fade), additive: false);
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.94f, -time * 10f + w.Seed, 0f, 1.24f, w.AxisAngle, EffectDrawing.Surface(AbyssBlack, 0.94f * fade), additive: false);
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.84f, time * 12f, 0f, 1.24f, w.AxisAngle, DeepBurgundy * (0.65f * fade), additive: true);
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.02f, -time * 9f, 0f, 1.24f, w.AxisAngle, EmberOrange * (0.42f * fade), additive: true);
                }
            }

            // 3. Теневые коридоры рывков (чёрный + багровый + оранжевый)
            if (anyCorr)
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
                    EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 1.3f * fade, AbyssBlack, DeepBurgundy, CrimsonRed, 0.90f * fade, 0.72f);
                    EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 1.3f * fade, AbyssBlack, DeepBurgundy, CrimsonRed, 0.90f * fade, 0.72f);
                    EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 0.36f * fade, CrimsonRed, EmberOrange, HotAmber, 0.92f * fade, 0.78f);
                    EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 0.36f * fade, CrimsonRed, EmberOrange, HotAmber, 0.92f * fade, 0.78f);
                }
            }

            // 4. Чёрно-красно-оранжевые `CrossFlare` + `s_rays` вспышки попаданий
            if (anyHit)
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
                    Color pri = h.IsCrit ? EmberOrange : CrimsonRed;
                    Color core = h.IsCrit ? HotAmber : EmberOrange;

                    float outerRad = MathHelper.Lerp(78f, 255f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.10f, easeOut);
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad, h.Seed + time * (4.6f + pwr * 2.2f),
                        AbyssBlack, pri, core, (0.78f + 0.34f * pwr) * fade,
                        MathHelper.Lerp(1.42f, 1.72f, Math.Clamp(pwr, 0f, 1f)),
                        MathHelper.Lerp(0.14f, 0.20f, Math.Clamp(pwr, 0f, 1f))
                    );
                    EffectDrawing.DrawSharpCrossFlare(
                        scr, h.HitAngle, p,
                        MathHelper.Lerp(96f, 295f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.10f, easeOut),
                        MathHelper.Lerp(8f, 15f, Math.Clamp(pwr, 0f, 1f)),
                        AbyssBlack, pri, core,
                        opacity: (0.86f + 0.14f * pwr) * fade,
                        crossRatio: h.IsCrit ? 0.76f : 0.52f
                    );
                }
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

    }
}

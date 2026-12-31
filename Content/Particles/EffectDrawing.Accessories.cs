#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct AccessoryPalette(
        Color ObsidianShadow,
        Color PrimaryColor,
        Color CoreSpark)
    {
        public static AccessoryPalette HelluviaCrimson { get; } = new(
            ObsidianShadow: new Color(8, 2, 5),
            PrimaryColor: new Color(232, 22, 46),
            CoreSpark: new Color(255, 228, 214));

        public static AccessoryPalette AstralSapphire { get; } = new(
            ObsidianShadow: new Color(6, 12, 28),
            PrimaryColor: new Color(56, 186, 255),
            CoreSpark: new Color(240, 252, 255));

        public static AccessoryPalette ProfanedGold { get; } = new(
            ObsidianShadow: new Color(22, 10, 6),
            PrimaryColor: new Color(255, 186, 48),
            CoreSpark: new Color(255, 248, 218));
    }

    /// <summary>
    /// Рисует «полую» контурную капсульную ауру вокруг игрока (через DrawDataCache, без смены SpriteBatch),
    /// не перекрывая спрайт персонажа сплошным облаком.
    /// </summary>
    public static void AppendAccessoryHollowAura(
        ref PlayerDrawSet info,
        Vector2 screenCenter,
        float radiusX,
        float radiusY,
        AccessoryPalette palette,
        float opacity,
        float pulseSpeed = 3.4f)
    {
        float op = Math.Clamp(opacity, 0f, 1f);
        if (Main.dedServ || op <= 0.01f)
            return;

        float t = Main.GlobalTimeWrappedHourly;
        float pulse = 0.86f + 0.14f * MathF.Sin(t * pulseSpeed);
        Texture2D ring = SoftShockwaveRing;
        Vector2 orig = ring.Size() * 0.5f;

        Vector2 outerScale = new((radiusX * 2.18f) / ring.Width, (radiusY * 2.18f) / ring.Height);
        Vector2 midScale = new((radiusX * 2.04f) / ring.Width, (radiusY * 2.04f) / ring.Height);
        Vector2 coreScale = new((radiusX * 1.94f) / ring.Width, (radiusY * 1.94f) / ring.Height);

        // 1. Обсидиановая подложка контура
        info.DrawDataCache.Add(new DrawData(
            ring, screenCenter, null, Surface(palette.ObsidianShadow, 0.72f * op),
            0f, orig, outerScale, SpriteEffects.None, 0));

        // 2. Живой насыщенный основной контур
        info.DrawDataCache.Add(new DrawData(
            ring, screenCenter, null, Emission(palette.PrimaryColor, 0.62f * op * pulse),
            0f, orig, midScale, SpriteEffects.None, 0));

        // 3. Тонкий горячий сердечник по кромке
        info.DrawDataCache.Add(new DrawData(
            ring, screenCenter, null, Emission(palette.CoreSpark, 0.34f * op * pulse),
            0f, orig, coreScale, SpriteEffects.None, 0));
    }

    /// <summary>
    /// Рисует 2.5D-печать (пентаграмма / астральный / алхимический круг) под ногами или за спиной игрока.
    /// </summary>
    public static void DrawAccessoryFloorSigil(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float foreshortenY,
        float rotation,
        MagicSealStyle style,
        AccessoryPalette palette,
        float opacity)
    {
        float op = Math.Clamp(opacity, 0f, 1f);
        if (Main.dedServ || op <= 0.01f || diameterPx <= 8f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D seal = GetMagicSeal(style);
        Vector2 orig = seal.Size() * 0.5f;
        float sy = Math.Clamp(foreshortenY, 0.18f, 1f);

        Vector2 shadowScale = new((diameterPx * 1.06f) / seal.Width, (diameterPx * 1.06f * sy) / seal.Height);
        Vector2 mainScale = new(diameterPx / seal.Width, (diameterPx * sy) / seal.Height);
        Vector2 coreScale = new((diameterPx * 0.94f) / seal.Width, (diameterPx * 0.94f * sy) / seal.Height);

        sb.Draw(seal, screenCenter, null, Surface(palette.ObsidianShadow, 0.80f * op), rotation, orig, shadowScale, SpriteEffects.None, 0f);
        sb.Draw(seal, screenCenter, null, Emission(palette.PrimaryColor, 0.78f * op), rotation, orig, mainScale, SpriteEffects.None, 0f);
        sb.Draw(seal, screenCenter, null, Emission(palette.CoreSpark, 0.42f * op), -rotation * 0.5f, orig, coreScale, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Дозированный прок аксессуара: параллакс-иглы (~74% тёмных / ~26% акцентных).
    /// </summary>
    public static void SpawnAccessoryProcBurst(
        Vector2 worldCenter,
        AccessoryPalette palette,
        int totalNeedles = 18,
        float minSpeed = 9f,
        float maxSpeed = 30f,
        float lengthScale = 1.15f)
    {
        if (Main.dedServ || totalNeedles <= 0)
            return;

        int accentCount = Math.Max(2, (int)MathF.Round(totalNeedles * 0.26f));
        int darkCount = Math.Max(1, totalNeedles - accentCount);

        SpawnParallaxNeedleWave(
            worldCenter,
            darkCount,
            minSpeed,
            maxSpeed,
            palette.ObsidianShadow,
            palette.PrimaryColor,
            drag: 0.89f,
            minLife: 8,
            maxLife: 16,
            lengthScale: lengthScale);

        SpawnParallaxNeedleWave(
            worldCenter,
            accentCount,
            minSpeed * 1.1f,
            maxSpeed * 1.15f,
            palette.PrimaryColor,
            palette.CoreSpark,
            drag: 0.88f,
            minLife: 7,
            maxLife: 14,
            lengthScale: lengthScale * 0.92f);
    }

    /// <summary>
    /// Рисует компактную вспышку прока аксессуара (два встречно-вращающихся слоя s_rays + острый CrossFlare).
    /// </summary>
    public static void DrawAccessoryProcFlash(
        SpriteBatch sb,
        Vector2 worldCenter,
        float progress01,
        float maxDiameterPx,
        float rotation,
        AccessoryPalette palette,
        float opacity = 1f)
    {
        float p = Math.Clamp(progress01, 0f, 1f);
        float fade = (1f - p) * (1f - p) * Math.Clamp(opacity, 0f, 1f);
        if (Main.dedServ || fade <= 0.01f || maxDiameterPx <= 8f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float liveDiam = MathHelper.Lerp(maxDiameterPx * 0.45f, maxDiameterPx, MathF.Sqrt(p));

        DrawSapphireRays(
            sb,
            screenCenter,
            diameterPx: liveDiam,
            rotation: rotation + p * 1.4f,
            outerColor: palette.ObsidianShadow,
            innerColor: palette.PrimaryColor,
            coreColor: palette.CoreSpark,
            intensity: 0.85f * fade,
            rayDensity: 1.35f,
            coreRadius: 0.16f);

        DrawSharpCrossFlare(
            screenPos: screenCenter,
            forwardRotation: rotation,
            progress: p,
            maxLengthPx: maxDiameterPx * 0.78f,
            maxThicknessPx: 12f,
            darkColor: palette.ObsidianShadow,
            glowColor: palette.PrimaryColor,
            coreColor: palette.CoreSpark,
            opacity: 0.92f * fade,
            crossRatio: 0.72f);
    }
}

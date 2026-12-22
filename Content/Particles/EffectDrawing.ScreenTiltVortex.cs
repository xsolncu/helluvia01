#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static bool _checkedTiltVortexFx;
    private static Effect? _tiltVortexFx;

    private static bool _checkedGargantuaFx;
    private static Effect? _gargantuaFx;

    private static Effect? GetScreenTiltVortexEffect()
    {
        if (!_checkedTiltVortexFx)
        {
            _checkedTiltVortexFx = true;
            const string path = "helluvia01/Content/Effects/ScreenTiltVortex";
            if (ModContent.FileExists(path + ".fxb"))
                _tiltVortexFx = GetShader(path);
        }
        return _tiltVortexFx is { IsDisposed: false } fx ? fx : null;
    }

    private static Effect? GetGargantuaBlackHoleEffect()
    {
        if (!_checkedGargantuaFx)
        {
            _checkedGargantuaFx = true;
            const string path = "helluvia01/Content/Effects/MinaGargantuaBlackHole";
            if (ModContent.FileExists(path + ".fxb"))
                _gargantuaFx = GetShader(path);
        }
        return _gargantuaFx is { IsDisposed: false } fx ? fx : null;
    }

    /// <summary>
    /// Применяет многоразовый шейдер наклона экрана и полукруглого смерча (ScreenTiltVortex.fxb).
    /// </summary>
    public static bool ApplyScreenTiltVortexPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        float intensity,
        float tiltAngleRad,
        float arcBend,
        float swirlAngleRad,
        float zoom = 1.16f,
        float chroma = 0.25f)
    {
        if (Main.dedServ || source == null || destination == null || intensity <= 0.002f)
            return false;

        Effect? fx = GetScreenTiltVortexEffect();
        if (fx == null)
            return false;

        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1f));
        fx.Parameters["uTiltAngle"]?.SetValue(tiltAngleRad);
        fx.Parameters["uZoom"]?.SetValue(Math.Clamp(zoom, 1.0f, 1.45f));
        fx.Parameters["uArcBend"]?.SetValue(Math.Clamp(arcBend, 0f, 1f));
        fx.Parameters["uSwirlAngle"]?.SetValue(swirlAngleRad);
        fx.Parameters["uAspect"]?.SetValue(source.Width / (float)Math.Max(1, source.Height));
        fx.Parameters["uChroma"]?.SetValue(Math.Clamp(chroma, 0f, 1f));

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.Opaque,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            Matrix.Identity
        );
        sb.Draw(source, new Rectangle(0, 0, destination.Width, destination.Height), Color.White);
        sb.End();
        return true;
    }

    /// <summary>
    /// Рисует массивную релятивистскую чёрную дыру в стиле Гаргантюа (с гравитационным линзированием,
    /// пылающим оранжево-золотым аккреционным диском, проходящим ПЕРЕД чёрной сферой, и белым фотонным кольцом!).
    /// Вызывается внутри активного SpriteBatch с Matrix.Identity (возвращает его в то же состояние).
    /// </summary>
    public static void DrawGargantuaBlackHole(
        SpriteBatch sb,
        Vector2 screenCenter,
        float diameterPx,
        float diskTiltRad,
        float opacity,
        float spinSpeed = 1.0f,
        float intensity = 1.0f)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 8f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Effect? fx = GetGargantuaBlackHoleEffect();

        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(op);
            fx.Parameters["uDiskTilt"]?.SetValue(diskTiltRad);
            fx.Parameters["uSpinSpeed"]?.SetValue(spinSpeed);
            fx.Parameters["uIntensity"]?.SetValue(intensity);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            int side = Math.Max(16, (int)MathF.Ceiling(diameterPx));
            Rectangle dest = new(
                (int)MathF.Round(screenCenter.X - side * 0.5f),
                (int)MathF.Round(screenCenter.Y - side * 0.5f),
                side,
                side
            );

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(pixel, dest, Color.White);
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
            return;
        }

        // Богатый многослойный SpriteBatch-фолбэк (если MinaGargantuaBlackHole.fxb ещё не скомпилирован!)
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D swirl = SoftVortexSwirl;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 swirlOrig = swirl.Size() * 0.5f;

        Color burntCrimson = new(196, 38, 12);
        Color fieryOrange = new(255, 118, 24);
        Color solarGold = new(255, 212, 102);
        Color whiteHot = new(255, 250, 236);

        float shadowD = diameterPx * 0.275f;
        float diskW = diameterPx * 0.92f;
        float diskH = diameterPx * 0.25f;

        // 1. Тёплое внешнее сияние + гравитационно изогнутая верхняя/нижняя корона
        sb.Draw(bloom, screenCenter, null, Emission(burntCrimson, 0.45f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 1.18f / bloom.Width, diskW * 0.72f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter + new Vector2(0f, -shadowD * 0.16f).RotatedBy(diskTiltRad), null, Emission(fieryOrange, 0.78f * op),
            diskTiltRad, bloomOrig, new Vector2(shadowD * 1.65f / bloom.Width, shadowD * 1.55f / bloom.Height), SpriteEffects.None, 0f);

        // 2. Задний широкий аккреционный диск
        sb.Draw(swirl, screenCenter, null, Emission(fieryOrange, 0.85f * op),
            diskTiltRad, swirlOrig, new Vector2(diskW / swirl.Width, diskH / swirl.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(solarGold, 0.88f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 0.84f / bloom.Width, diskH * 0.72f / bloom.Height), SpriteEffects.None, 0f);

        // 3. Абсолютно чёрная сфера горизонта событий (перекрывает звёзды и задний диск!)
        sb.Draw(bloom, screenCenter, null, Surface(Color.Black, 1.0f * op),
            0f, bloomOrig, (shadowD * 1.06f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Surface(Color.Black, 1.0f * op),
            0f, bloomOrig, (shadowD * 0.94f) / bloom.Width, SpriteEffects.None, 0f);

        // 4. Бритвенно-чёткое белое фотонное кольцо
        sb.Draw(shock, screenCenter, null, Emission(fieryOrange, 0.85f * op),
            time * 0.4f, shockOrig, (shadowD * 1.24f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(whiteHot, 1.0f * op),
            -time * 0.3f, shockOrig, (shadowD * 1.14f) / shock.Width, SpriteEffects.None, 0f);

        // 5. Передний светящийся пояс аккреции, проходящий ПОВЕРХ нижней части чёрной сферы!
        Vector2 frontOffset = new Vector2(0f, shadowD * 0.24f).RotatedBy(diskTiltRad);
        sb.Draw(bloom, screenCenter + frontOffset, null, Emission(fieryOrange, 0.90f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 0.78f / bloom.Width, diskH * 0.56f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter + frontOffset, null, Emission(solarGold, 0.95f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 0.64f / bloom.Width, diskH * 0.36f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter + frontOffset, null, Emission(whiteHot, 0.92f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 0.48f / bloom.Width, diskH * 0.20f / bloom.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует настоящее гравитационное втягивание вокруг чёрной дыры Гаргантюа:
    /// спиральные потоки материи и вытягивающиеся нити звёздного света, закручивающиеся и
    /// проваливающиеся прямо под горизонт событий!
    /// Вызывается СТРОГО поверх 8-слойного бэкграунда, НО под самой дырой, лазерами, паутиной и звёздами!
    /// </summary>
    public static void DrawGargantuaSuctionField(
        SpriteBatch sb,
        Vector2 bhScreenCenter,
        float bhDiameterPx,
        float diskTiltRad,
        float opacity,
        float intensity = 1.0f)
    {
        if (Main.dedServ || opacity <= 0.01f || bhDiameterPx <= 24f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color deepEmber = new(178, 36, 14);
        Color warmAmber = new(255, 134, 38);
        Color paleGold = new(255, 224, 152);
        Color starIce = new(174, 220, 255);

        float outerWellR = bhDiameterPx * 0.86f;
        float horizonR = bhDiameterPx * 0.115f;

        // 1. Глубокая мягкая гравитационная воронка вокруг дыры
        sb.Draw(bloom, bhScreenCenter, null, Emission(deepEmber, 0.22f * intensity * op),
            diskTiltRad, bloomOrig, new Vector2((outerWellR * 2.15f) / bloom.Width, (outerWellR * 1.48f) / bloom.Height),
            SpriteEffects.None, 0f);

        // 2. 14 логарифмических спиральных рукавов втягивания материи прямо в горизонт событий!
        const int armCount = 14;
        const int segsPerArm = 10;
        const float twistRad = 2.35f;

        for (int a = 0; a < armCount; a++)
        {
            float seed = a * 17.3f + 4.1f;
            float baseAngle = a * (MathHelper.TwoPi / armCount) + diskTiltRad - time * (0.48f + 0.16f * (a % 3));
            float phaseCycle = (time * (0.46f + 0.14f * Hash01(seed)) + Hash01(seed + 5.7f)) % 1f;

            float armOuter = outerWellR * (0.78f + 0.34f * Hash01(seed + 9.2f));
            Color armCol = (a % 4 == 0) ? starIce : ((a & 1) == 0 ? warmAmber : deepEmber);

            Vector2 EvalSpiral(float u)
            {
                float r = MathHelper.Lerp(armOuter, horizonR, MathF.Pow(u, 0.78f));
                float ang = baseAngle - u * twistRad;
                Vector2 local = new(MathF.Cos(ang) * r, MathF.Sin(ang) * r * 0.76f);
                return bhScreenCenter + local.RotatedBy(diskTiltRad);
            }

            Vector2 prev = EvalSpiral(0f);
            for (int s = 1; s <= segsPerArm; s++)
            {
                float u0 = (s - 1) / (float)segsPerArm;
                float u1 = s / (float)segsPerArm;
                float uMid = 0.5f * (u0 + u1);
                Vector2 cur = EvalSpiral(u1);
                Vector2 d = cur - prev;
                float len = d.Length();

                if (len > 0.5f)
                {
                    float distToPulse = MathF.Abs(((uMid - phaseCycle + 1.5f) % 1f) - 0.5f);
                    float pulseBoost = MathF.Exp(-(distToPulse * distToPulse) / 0.032f);

                    float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp(uMid / 0.22f, 0f, 1f))
                        * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - uMid) / 0.10f, 0f, 1f));
                    float segAlpha = env * (0.14f + 0.30f * pulseBoost) * intensity * op;
                    float thick = MathHelper.Lerp(14f, 4.5f, uMid) * (0.85f + 0.45f * pulseBoost);
                    float rot = d.ToRotation();

                    sb.Draw(ribbon, prev, null, Emission(armCol, segAlpha),
                        rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, thick / ribbon.Height), SpriteEffects.None, 0f);
                    if (pulseBoost > 0.25f)
                    {
                        sb.Draw(ribbon, prev, null, Emission(paleGold, segAlpha * 0.65f * pulseBoost),
                            rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (thick * 0.34f) / ribbon.Height), SpriteEffects.None, 0f);
                    }
                }
                prev = cur;
            }
        }

        // 3. 26 втягиваемых звёздных нитей-искр, ускоряющихся и вытягивающихся при падении в дыру!
        const int moteCount = 26;
        for (int m = 0; m < moteCount; m++)
        {
            float sm = m * 31.7f + 2.3f;
            float speed = 0.38f + 0.34f * Hash01(sm + 1.1f);
            float u = (time * speed + Hash01(sm + 6.4f)) % 1f;
            float uAccel = MathF.Pow(u, 1.38f);

            float startR = outerWellR * (0.85f + 0.45f * Hash01(sm + 3.8f));
            float r = MathHelper.Lerp(startR, horizonR, uAccel);
            float ang = Hash01(sm + 9.5f) * MathHelper.TwoPi - uAccel * 2.15f;

            Vector2 localPos = new(MathF.Cos(ang) * r, MathF.Sin(ang) * r * 0.80f);
            Vector2 pos = bhScreenCenter + localPos.RotatedBy(diskTiltRad);

            float uNext = Math.Min(1f, u + 0.035f);
            float uNextAccel = MathF.Pow(uNext, 1.38f);
            float rNext = MathHelper.Lerp(startR, horizonR, uNextAccel);
            float angNext = Hash01(sm + 9.5f) * MathHelper.TwoPi - uNextAccel * 2.15f;
            Vector2 nextPos = bhScreenCenter + new Vector2(MathF.Cos(angNext) * rNext, MathF.Sin(angNext) * rNext * 0.80f).RotatedBy(diskTiltRad);
            float streakRot = (nextPos - pos).SafeNormalize(Vector2.UnitX).ToRotation();

            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp(u / 0.15f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - u) / 0.08f, 0f, 1f));
            float streakAlpha = fade * (0.45f + 0.50f * uAccel) * Math.Min(1.1f, intensity) * op;
            if (streakAlpha <= 0.02f) continue;

            float streakLen = MathHelper.Lerp(18f, 96f, uAccel) * (0.75f + 0.50f * Hash01(sm + 12.1f));
            float streakThick = MathHelper.Lerp(4.2f, 2.2f, uAccel);
            Color moteCol = (m % 3 == 0) ? starIce : ((m % 3 == 1) ? paleGold : warmAmber);

            sb.Draw(needle, pos, null, Emission(moteCol, streakAlpha * 0.85f),
                streakRot + MathHelper.Pi, needleOrig, new Vector2(streakLen / needle.Width, streakThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pos, null, Emission(Color.White, streakAlpha * 0.92f),
                streakRot, diamOrig, new Vector2((streakLen * 0.24f) / diamond.Width, (streakThick * 0.72f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}

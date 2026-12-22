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
        fx.Parameters["uZoom"]?.SetValue(Math.Clamp(zoom, 1.0f, 2.18f));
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
    /// Рисует массивную релятивистскую чёрную дыру в стиле Гаргантюа (Interstellar):
    /// плотные концентрические жемчужно-белые нити света, сжимающиеся к бритвенному фотонному кольцу,
    /// и тонкий наклонный бронзово-шампанский экваториальный диск спереди чёрной сферы!
    /// Вызывается внутри активного SpriteBatch с Matrix.Identity (возвращает его в то же состояние).
    /// </summary>
    public static void DrawGargantuaBlackHole(
        SpriteBatch sb,
        Vector2 screenCenter,
        float diameterPx,
        float diskTiltRad,
        float opacity,
        float spinSpeed = 1.0f,
        float intensity = 1.0f,
        float centerClear = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 8f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Effect? fx = GetGargantuaBlackHoleEffect();

        if (fx != null)
        {
            Texture2D outerBloom = SoftBloomCircle;
            Vector2 outerBloomOrig = outerBloom.Size() * 0.5f;
            float lumBoost = Math.Clamp(intensity, 0.55f, 1.35f);

            // 1. Широкое оптическое свечение раскалённого света ПЕРЕД самой дырой (выходит далеко за границы квада,
            //    а чёрная сфера горизонта событий в шейдере идеально перекрывает его внутри себя!)
            sb.Draw(outerBloom, screenCenter, null, Emission(new Color(255, 218, 178), 0.235f * lumBoost * op),
                diskTiltRad, outerBloomOrig,
                new Vector2((diameterPx * 2.05f) / outerBloom.Width, (diameterPx * 1.22f) / outerBloom.Height),
                SpriteEffects.None, 0f);
            sb.Draw(outerBloom, screenCenter, null, Emission(new Color(255, 242, 228), 0.27f * lumBoost * op),
                diskTiltRad, outerBloomOrig,
                new Vector2((diameterPx * 1.28f) / outerBloom.Width, (diameterPx * 1.12f) / outerBloom.Height),
                SpriteEffects.None, 0f);

            // Широкий прямоугольник (1.92x в ширину, 1.72x в высоту), чтобы массивные крылья
            // аккреционного диска раскидывались далеко по бокам без обрезки, а сфера оставалась идеально круглой!
            int drawW = Math.Max(28, (int)MathF.Ceiling(diameterPx * 1.92f));
            int drawH = Math.Max(24, (int)MathF.Ceiling(diameterPx * 1.72f));
            float quadAspect = drawW / (float)drawH;

            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(op);
            fx.Parameters["uDiskTilt"]?.SetValue(diskTiltRad);
            fx.Parameters["uSpinSpeed"]?.SetValue(spinSpeed);
            fx.Parameters["uIntensity"]?.SetValue(intensity);
            float clear = Math.Clamp(centerClear, 0f, 1f);
            fx.Parameters["uQuadAspect"]?.SetValue(quadAspect);
            fx.Parameters["uCenterClear"]?.SetValue(clear);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle dest = new(
                (int)MathF.Round(screenCenter.X - drawW * 0.5f),
                (int)MathF.Round(screenCenter.Y - drawH * 0.5f),
                drawW,
                drawH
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

            // 2. Тонкий кинематографический анаморфный блик-засвет вдоль крыльев (плавно гаснет при centerClear -> 1)
            float glareKeep = 1f - clear;
            if (glareKeep > 0.01f)
            {
                Vector2 diskGlareOffset = new Vector2(0f, diameterPx * 0.048f).RotatedBy(diskTiltRad);
                sb.Draw(outerBloom, screenCenter + diskGlareOffset, null, Emission(new Color(255, 244, 232), 0.11f * lumBoost * op * glareKeep),
                    diskTiltRad, outerBloomOrig,
                    new Vector2((diameterPx * 1.88f) / outerBloom.Width, (diameterPx * 0.20f) / outerBloom.Height),
                    SpriteEffects.None, 0f);
            }
            return;
        }

        // Фолбэк в палитре Гаргантюа (жемчужно-белый + тёплая бронза)
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D swirl = SoftVortexSwirl;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 swirlOrig = swirl.Size() * 0.5f;

        Color bronzeMist = new(168, 96, 48);
        Color champagne = new(238, 224, 212);
        Color whiteHot = new(255, 253, 250);

        float shadowD = diameterPx * 0.28f;
        float diskW = diameterPx * 0.90f;
        float diskH = diameterPx * 0.14f;

        sb.Draw(bloom, screenCenter, null, Emission(champagne, 0.32f * op),
            diskTiltRad, bloomOrig, new Vector2(diskW * 1.05f / bloom.Width, diskW * 0.62f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(swirl, screenCenter, null, Emission(champagne, 0.52f * op),
            -time * 0.35f, swirlOrig, (shadowD * 1.85f) / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Surface(Color.Black, 1.0f * op),
            0f, bloomOrig, (shadowD * 1.04f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(whiteHot, 1.0f * op),
            0f, shockOrig, (shadowD * 1.10f) / shock.Width, SpriteEffects.None, 0f);

        float fbKeep = 1f - Math.Clamp(centerClear, 0f, 1f);
        if (fbKeep > 0.01f)
        {
            Vector2 frontOffset = new Vector2(0f, shadowD * 0.22f).RotatedBy(diskTiltRad);
            sb.Draw(bloom, screenCenter + frontOffset, null, Emission(bronzeMist, 0.82f * op * fbKeep),
                diskTiltRad, bloomOrig, new Vector2(diskW * 0.78f / bloom.Width, diskH * 0.70f / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter + frontOffset, null, Emission(whiteHot, 0.85f * op * fbKeep),
                diskTiltRad, bloomOrig, new Vector2(diskW * 0.54f / bloom.Width, diskH * 0.24f / bloom.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Мягкое гравитационное втягивание вокруг Гаргантюа, построенное ЧИСТО на многослойном
    /// `SoftVortexSwirl` (никаких ломаных полос и `MagicPixel`-сегментов!).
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

        Texture2D swirl = SoftVortexSwirl;
        Vector2 swirlOrig = swirl.Size() * 0.5f;

        Color champagneMist = new(214, 198, 188);
        Color warmPearl = new(236, 228, 222);
        Color pureSilk = new(252, 250, 248);

        float lum = Math.Clamp(intensity, 0.45f, 1.20f);

        // 1. Три плавно вращающихся и сжимающихся внутрь слоя `SoftVortexSwirl` (без мутного коричневого облака!)
        const int swirlLayers = 3;
        for (int i = 0; i < swirlLayers; i++)
        {
            float cycle = (time * (0.24f + i * 0.05f) + i / (float)swirlLayers) % 1f;
            float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp(cycle / 0.25f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - cycle) / 0.22f, 0f, 1f));
            if (env <= 0.01f) continue;

            float scaleD = bhDiameterPx * MathHelper.Lerp(1.38f, 0.48f, MathF.Pow(cycle, 0.85f));
            float rot = diskTiltRad - time * (0.52f + i * 0.18f) - cycle * 1.45f + i * 2.094f;
            Color tint = i == 0 ? champagneMist : (i == 1 ? warmPearl : pureSilk);
            float alpha = (i == 0 ? 0.16f : (i == 1 ? 0.14f : 0.12f)) * env * lum * op;

            sb.Draw(swirl, bhScreenCenter, null, Emission(tint, alpha),
                rot, swirlOrig, scaleD / swirl.Width, SpriteEffects.None, 0f);
        }

        // 2. Деликатный ближний шёлковый вихрь `SoftVortexSwirl` в белой палитре Гаргантюа
        float innerW = bhDiameterPx * 1.06f;
        float innerH = bhDiameterPx * 0.84f;
        sb.Draw(swirl, bhScreenCenter, null, Emission(warmPearl, 0.16f * lum * op),
            diskTiltRad - time * 0.65f, swirlOrig, new Vector2(innerW / swirl.Width, innerH / swirl.Height), SpriteEffects.None, 0f);
        sb.Draw(swirl, bhScreenCenter, null, Emission(pureSilk, 0.11f * lum * op),
            diskTiltRad - time * 0.92f + 1.57f, swirlOrig, new Vector2((innerW * 0.82f) / swirl.Width, (innerH * 0.82f) / swirl.Height), SpriteEffects.None, 0f);
    }
}

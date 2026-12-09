#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class LonginusCinematicSystem : ModSystem
{
    private struct ScorchCrack
    {
        public Vector2 Position;
        public float Rotation;
        public float Length;
        public float Width;
        public int Age;
        public int MaxLife;
        public float Seed;
    }

    private struct CrimsonStar
    {
        public Vector2 NormalizedPos;
        public float Scale;
        public float Phase;
        public float Speed;
        public float Parallax;
    }

    private static readonly List<ScorchCrack> Cracks = new(64);
    private static readonly CrimsonStar[] Stars = new CrimsonStar[140];
    private static bool _starsInitialized;

    private static float _eclipseTarget;
    private static float _eclipseIntensity;
    private static int _impactFrameTicks;
    private static Vector2 _impactEpicenter;
    

    private static Effect? _warpShader;
    private static bool _triedLoadWarpShader;
    private static float _warpTarget;
    private static float _warpIntensity;
    private static Vector2 _warpWorldCenter;
    private static float _spearWarpTarget;
    private static float _spearWarpIntensity;
    private static Vector2 _spearWarpCenter;
    private static float _fisheyeIntensity;
    private static Vector2 _fisheyeWorldCenter;
    public static bool IsPostProcessingActive =>
        _eclipseIntensity > 0.01f || _warpIntensity > 0.01f || _spearWarpIntensity > 0.01f || _fisheyeIntensity > 0.005f;
    private static readonly BlendState InvertScreenBlend = new()
    {
        ColorSourceBlend = Blend.InverseDestinationColor,
        ColorDestinationBlend = Blend.Zero,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    public static float EclipseIntensity => _eclipseIntensity;

    public static void RequestEclipse(float strength = 1f)
    {
        _eclipseTarget = Math.Max(_eclipseTarget, strength);
    }

    public static void RequestSpaceDistortion(Vector2 worldCenter, float strength = 1f)
    {
        if (strength >= _warpTarget)
        {
            _warpWorldCenter = worldCenter;
            _warpTarget = strength;
        }
    }
    public static void RequestSpearWarp(Vector2 worldCenter, float strength = 1f)
    {
        if (strength >= _spearWarpTarget)
        {
            _spearWarpCenter = worldCenter;
            _spearWarpTarget = strength;
        }
    }
    public static void TriggerFisheye(Vector2 worldCenter, float strength = 1.0f)
    {
        _fisheyeWorldCenter = worldCenter;
        _fisheyeIntensity = Math.Max(_fisheyeIntensity, strength);
    }

    public static void TriggerImpactFrame(Vector2 epicenter, int ticks = 4)
    {
        _impactEpicenter = epicenter;
        _impactFrameTicks = Math.Max(_impactFrameTicks, ticks);
        RequestEclipse(1f);
    }

    private static void NoOpPostDraw() { }

    public override void Load()
    {
        if (!Main.dedServ)
        {
            // Гарантирует, что FilterManager.CanCapture() == true и EndCapture всегда вызывается
            Filters.Scene.OnPostDraw += NoOpPostDraw;
            On_FilterManager.EndCapture += CapturePostProcessing;
            On_Main.DrawBackground += DrawAbyssBackground;
        }
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            if (Filters.Scene != null)
                Filters.Scene.OnPostDraw -= NoOpPostDraw;

            On_FilterManager.EndCapture -= CapturePostProcessing;
            On_Main.DrawBackground -= DrawAbyssBackground;
        }

        Effect? toDispose = _warpShader;
        _warpShader = null;
        _triedLoadWarpShader = false;

        if (toDispose != null && !toDispose.IsDisposed && !Main.dedServ)
        {
            Main.QueueMainThreadAction(() =>
            {
                if (!toDispose.IsDisposed)
                    toDispose.Dispose();
            });
        }
    }

    public override void OnWorldUnload()
    {
        Cracks.Clear();
        _eclipseTarget = 0f;
        _eclipseIntensity = 0f;
        _impactFrameTicks = 0;
        _warpTarget = 0f;
        _warpIntensity = 0f;
        _spearWarpTarget = 0f;
        _spearWarpIntensity = 0f;
        _fisheyeIntensity = 0f;
    }


    private static void EnsureStarsInitialized()
    {
        if (_starsInitialized)
            return;

        _starsInitialized = true;
        for (int i = 0; i < Stars.Length; i++)
        {
            Stars[i] = new CrimsonStar
            {
                NormalizedPos = new Vector2(Hash01(i * 13.7f + 1.1f), Hash01(i * 29.3f + 4.7f)),
                Scale = 0.45f + Hash01(i * 7.1f + 9.2f) * 1.15f,
                Phase = Hash01(i * 19.9f + 3.3f) * MathHelper.TwoPi,
                Speed = 2.5f + Hash01(i * 41.3f + 8.8f) * 5.5f,
                Parallax = 0.02f + Hash01(i * 53.7f + 2.4f) * 0.06f
            };
        }
    }

    private static void DrawAbyssBackground(On_Main.orig_DrawBackground orig, Main self)
    {
        orig(self);

        if (Main.dedServ || _eclipseIntensity <= 0.01f)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float blackAlpha = Math.Clamp(_eclipseIntensity * 1.15f, 0f, 1f);
        Main.spriteBatch.Draw(
            pixel,
            new Rectangle(0, 0, Main.screenWidth + 4, Main.screenHeight + 4),
            Color.Black * blackAlpha
        );
    }

    public static void AddScorchCrack(Vector2 worldPos, float scale = 1f, int lifeTicks = 270)
    {
        if (Main.dedServ)
            return;

        if (!TrySnapToExposedSurface(worldPos, maxSearchTiles: 16, out Vector2 surfacePos, out float slopeAngle, out float maxLedgeWidth))
            return;

        float desiredLength = Main.rand.NextFloat(75f, 135f) * scale;
        float clampedLength = Math.Min(desiredLength, maxLedgeWidth);
        if (clampedLength < 28f)
            return;

        if (Cracks.Count >= 64)
            Cracks.RemoveAt(0);

        Cracks.Add(new ScorchCrack
        {
            Position = surfacePos,
            Rotation = slopeAngle + Main.rand.NextFloat(-0.05f, 0.05f),
            Length = clampedLength,
            Width = Main.rand.NextFloat(12f, 20f) * scale,
            Age = 0,
            MaxLife = lifeTicks,
            Seed = Main.rand.NextFloat(0f, 100f)
        });
    }

    private static bool TrySnapToExposedSurface(
        Vector2 originWorld,
        int maxSearchTiles,
        out Vector2 snappedWorldPos,
        out float slopeAngle,
        out float availableWidthPx)
    {
        snappedWorldPos = originWorld;
        slopeAngle = 0f;
        availableWidthPx = 0f;

        int centerX = (int)(originWorld.X / 16f);
        int startY = (int)(originWorld.Y / 16f);

        if (!WorldGen.InWorld(centerX, startY, 15))
            return false;

        int foundSurfaceY = -1;
        int bestDist = int.MaxValue;

        for (int dy = -maxSearchTiles; dy <= maxSearchTiles; dy++)
        {
            int y = startY + dy;
            if (!WorldGen.InWorld(centerX, y, 15))
                continue;

            if (IsSurfaceTile(centerX, y) && !IsSolidForCrack(centerX, y - 1))
            {
                int dist = Math.Abs(dy);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    foundSurfaceY = y;
                }
            }
        }

        if (foundSurfaceY == -1)
            return false;

        int leftSurfaceY = FindLocalColumnSurfaceY(centerX - 1, foundSurfaceY, 2);
        int rightSurfaceY = FindLocalColumnSurfaceY(centerX + 1, foundSurfaceY, 2);

        if (leftSurfaceY != -1 && rightSurfaceY != -1)
            slopeAngle = MathF.Atan2((rightSurfaceY - leftSurfaceY) * 16f, 32f);
        else if (rightSurfaceY != -1)
            slopeAngle = MathF.Atan2((rightSurfaceY - foundSurfaceY) * 16f, 16f);
        else if (leftSurfaceY != -1)
            slopeAngle = MathF.Atan2((foundSurfaceY - leftSurfaceY) * 16f, 16f);

        int leftSpan = MeasureSurfaceSpan(centerX, foundSurfaceY, -1, 5);
        int rightSpan = MeasureSurfaceSpan(centerX, foundSurfaceY, 1, 5);
        availableWidthPx = (leftSpan + rightSpan + 1) * 16f;

        float centerOffsetPx = (rightSpan - leftSpan) * 8f;
        snappedWorldPos = new Vector2(centerX * 16f + 8f + centerOffsetPx, foundSurfaceY * 16f + 1f);
        return true;
    }

    private static int FindLocalColumnSurfaceY(int tileX, int baseY, int tolerance)
    {
        for (int dy = -tolerance; dy <= tolerance; dy++)
        {
            int y = baseY + dy;
            if (WorldGen.InWorld(tileX, y, 15) && IsSurfaceTile(tileX, y) && !IsSolidForCrack(tileX, y - 1))
                return y;
        }
        return -1;
    }

    private static int MeasureSurfaceSpan(int startX, int startY, int dirX, int maxSteps)
    {
        int curY = startY;
        int steps = 0;
        for (int i = 1; i <= maxSteps; i++)
        {
            int nextY = FindLocalColumnSurfaceY(startX + dirX * i, curY, 1);
            if (nextY == -1)
                break;
            curY = nextY;
            steps++;
        }
        return steps;
    }

    private static bool IsSurfaceTile(int x, int y)
    {
        Tile t = Main.tile[x, y];
        return t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]);
    }

    private static bool IsSolidForCrack(int x, int y)
    {
        Tile t = Main.tile[x, y];
        return t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    public override void PostUpdateEverything()
    {
        if (_impactFrameTicks > 0)
            _impactFrameTicks--;

         if (_fisheyeIntensity > 0.001f)
        {
            // Сначала быстрый спад пикового удара, затем плавное возвращение экрана в норму
            _fisheyeIntensity = MathHelper.Lerp(_fisheyeIntensity, 0f, 0.055f);
            if (_fisheyeIntensity < 0.004f)
                _fisheyeIntensity = 0f;
        }

        _eclipseIntensity = MathHelper.Lerp(_eclipseIntensity, _eclipseTarget, _eclipseTarget > _eclipseIntensity ? 0.16f : 0.05f);
        _eclipseTarget = 0f;

        _warpIntensity = MathHelper.Lerp(_warpIntensity, _warpTarget, _warpTarget > _warpIntensity ? 0.48f : 0.035f);
        _warpTarget = 0f;
        
        _spearWarpIntensity = MathHelper.Lerp(_spearWarpIntensity, _spearWarpTarget, _spearWarpTarget > _spearWarpIntensity ? 0.25f : 0.14f);
        _spearWarpTarget = 0f;
       

        for (int i = Cracks.Count - 1; i >= 0; i--)
        {
            ScorchCrack c = Cracks[i];
            c.Age++;
            if (c.Age >= c.MaxLife)
            {
                Cracks.RemoveAt(i);
                continue;
            }

            if (!Main.dedServ)
            {
                float lifeT = c.Age / (float)c.MaxLife;
                float activity = 1f - lifeT;
                Vector2 tangent = c.Rotation.ToRotationVector2();
                Vector2 upNormal = new(tangent.Y, -tangent.X);

                if (Main.rand.NextFloat() < 0.35f * activity + 0.08f)
                {
                    Vector2 along = tangent * Main.rand.NextFloat(-c.Length * 0.44f, c.Length * 0.44f);
                    Vector2 smokePos = c.Position + along + upNormal * 3f;
                    Vector2 smokeVel = upNormal * Main.rand.NextFloat(0.7f, 1.9f)
                        + new Vector2(Main.windSpeedCurrent * 0.6f + Main.rand.NextFloat(-0.35f, 0.35f), 0f);

                    Dust smoke = Dust.NewDustPerfect(
                        smokePos,
                        DustID.Smoke,
                        smokeVel,
                        Alpha: 135,
                        newColor: new Color(32, 4, 10),
                        Scale: Main.rand.NextFloat(1.05f, 1.75f) * (0.65f + 0.35f * activity)
                    );
                    smoke.noGravity = true;
                }

                if (Main.rand.NextBool(4))
                {
                    Vector2 along = tangent * Main.rand.NextFloat(-c.Length * 0.46f, c.Length * 0.46f);
                    bool isElectricSpark = Main.rand.NextBool(3) && activity > 0.25f;

                    Vector2 sparkVel = isElectricSpark
                        ? (upNormal.RotatedByRandom(0.85f) * Main.rand.NextFloat(2.5f, 5.2f))
                        : (upNormal * Main.rand.NextFloat(0.8f, 2.3f) + new Vector2(Main.rand.NextFloat(-0.7f, 0.7f), 0f));

                    Dust spark = Dust.NewDustPerfect(
                        c.Position + along + upNormal * 2f,
                        isElectricSpark ? DustID.LifeDrain : DustID.CrimsonTorch,
                        sparkVel,
                        Alpha: 25,
                        Scale: isElectricSpark ? Main.rand.NextFloat(0.95f, 1.35f) : Main.rand.NextFloat(0.75f, 1.15f)
                    );
                    spark.noGravity = !isElectricSpark;
                }
            }

            Cracks[i] = c;
        }
    }

    public override void ModifyLightingBrightness(ref float scale)
    {
        if (_eclipseIntensity > 0.01f)
            scale *= MathHelper.Lerp(1f, 0.48f, _eclipseIntensity);
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_eclipseIntensity > 0.01f)
        {
            Color graveyardTileTint = new(115, 110, 118);
            tileColor = Color.Lerp(tileColor, graveyardTileTint, _eclipseIntensity * 0.75f);
            backgroundColor = Color.Lerp(backgroundColor, Color.Black, _eclipseIntensity);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        if (_eclipseIntensity <= 0.03f && Cracks.Count > 0)
            DrawScorchCracksWithTransform(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    private static void CapturePostProcessing(
        On_FilterManager.orig_EndCapture orig,
        FilterManager self,
        RenderTarget2D finalTexture,
        RenderTarget2D screenTarget1,
        RenderTarget2D screenTarget2,
        Color clearColor)
    {
        if (Main.dedServ || !IsPostProcessingActive ||
            screenTarget1 == null || screenTarget2 == null)
        {
            orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);
            return;
        }

        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        // 1. Обесцвечиваем игровой мир (screenTarget1 -> screenTarget2)
        EffectDrawing.ApplyDesaturatePass(screenTarget1, screenTarget2, _eclipseIntensity);

        // 2. ОГРОМНЫЙ ФОНОВЫЙ ВАРП: скручиваем только чёрно-белый мир ПОД эффектами копья
        // bool bgWarped = EffectDrawing.ApplySpaceWarpPass(
        //     source: screenTarget2,
        //     destination: screenTarget1,
        //     worldCenter: _warpWorldCenter,
        //     vortexPower: _warpIntensity * 0.4f,
        //     maxRadius: 0.72f,
        //     chromaStrength: 0.00f
        // );
        bool bgWarped = false;
        if (_warpIntensity > 0.01f)
        {
            bgWarped = EffectDrawing.ApplySpaceWarpPass(
                source: screenTarget2,
                destination: screenTarget1,
                worldCenter: _warpWorldCenter,
                vortexPower: _warpIntensity * 0.3f,
                maxRadius: 1.32f,
                chromaStrength: 0.00f
            );
        }
        else if (_spearWarpIntensity > 0.01f)
        {
            bgWarped = EffectDrawing.ApplySpaceWarpPass(
                source: screenTarget2,
                destination: screenTarget1,
                worldCenter: _spearWarpCenter,
                vortexPower: _spearWarpIntensity * 0.15f, // Мягкое искажение без сильного скручивания
                maxRadius: 0.34f,
                chromaStrength: 0.0f
            );
        }

        RenderTarget2D worldCanvas = bgWarped ? screenTarget1 : screenTarget2;
        RenderTarget2D coreWarpBuffer = bgWarped ? screenTarget2 : screenTarget1;

        // 3. Рисуем поверх скрученного ч/б мира чёткие цветные звёзды, трещины, копьё, молнии и взрыв
        float padX = (worldCanvas.Width - Main.screenWidth) * 0.5f;
        float padY = (worldCanvas.Height - Main.screenHeight) * 0.5f;
        Matrix targetTransform = Main.GameViewMatrix.TransformationMatrix * Matrix.CreateTranslation(padX, padY, 0f);
        Matrix screenOffset = Matrix.CreateTranslation(padX, padY, 0f);

        gd.SetRenderTarget(worldCanvas);

        if (_eclipseIntensity > 0.03f)
        {
            DrawColoredCrimsonStars(sb, screenOffset);
            DrawScorchCracksWithTransform(sb, targetTransform);
            DrawColoredLonginusProjectiles(sb, targetTransform);

            if (_impactFrameTicks > 0)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Rectangle fullScreen = new(0, 0, worldCanvas.Width, worldCanvas.Height);
                Color invertTint = _impactFrameTicks >= 3 ? Color.White : new Color(255, 75, 95);

                sb.Begin(SpriteSortMode.Immediate, InvertScreenBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                sb.Draw(pixel, fullScreen, invertTint);
                sb.End();

                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, null, targetTransform);

                Texture2D bloom = EffectDrawing.SoftBloomCircle;
                Vector2 epiScreen = _impactEpicenter - Main.screenPosition;
                sb.Draw(
                    bloom, epiScreen, null,
                    EffectDrawing.Surface(new Color(10, 0, 3), 0.96f),
                    0f, bloom.Size() * 0.5f, 340f / bloom.Width,
                    SpriteEffects.None, 0f
                );

                sb.End();
            }
        }

        // Рисуем все частицы ParticleSystem поверх скрученного мира, колец взрыва и инверсии
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, targetTransform);
        ParticleSystem.DrawAll(sb);
        sb.End();

        // 4. МАЛЕНЬКИЙ ЦЕНТРАЛЬНЫЙ ВАРП: гравитационная линза чуть шире блэкхола поверх взрыва
        
        bool coreWarped = _warpIntensity > 0.85f && EffectDrawing.ApplySpaceWarpPass(
            source: worldCanvas,
            destination: coreWarpBuffer,
            worldCenter: _warpWorldCenter,
            vortexPower: _warpIntensity * 0.65f,
            maxRadius: 0.167f,
            chromaStrength: 0.0f
        );

        RenderTarget2D outputTarget = coreWarped ? coreWarpBuffer : worldCanvas;
        RenderTarget2D fisheyeBuffer = outputTarget == screenTarget1 ? screenTarget2 : screenTarget1;

        if (_fisheyeIntensity > 0.004f && EffectDrawing.ApplyFisheyePass(
            source: outputTarget,
            destination: fisheyeBuffer,
            worldCenter: _fisheyeWorldCenter,
            strength: _fisheyeIntensity,
            radius: 1.05f))
        {
            outputTarget = fisheyeBuffer;
        }

        // 5. Выводим финальный кадр на экран
        gd.SetRenderTarget(finalTexture);
        gd.Clear(clearColor);
        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(outputTarget, Vector2.Zero, Color.White);
        sb.End();
    }

    private static void DrawColoredCrimsonStars(SpriteBatch sb, Matrix transform)
    {
        float starMasterAlpha = MathF.Pow(_eclipseIntensity, 1.3f);
        if (starMasterAlpha <= 0.02f)
            return;

        EnsureStarsInitialized();

        Texture2D flare = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 camPos = Main.screenPosition;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        for (int i = 0; i < Stars.Length; i++)
        {
            ref readonly CrimsonStar star = ref Stars[i];

            float sx = ((star.NormalizedPos.X * Main.screenWidth - camPos.X * star.Parallax) % Main.screenWidth + Main.screenWidth) % Main.screenWidth;
            float sy = ((star.NormalizedPos.Y * Main.screenHeight - camPos.Y * star.Parallax) % Main.screenHeight + Main.screenHeight) % Main.screenHeight;

            Vector2 worldPos = Main.screenPosition + new Vector2(sx, sy);
            int tileX = (int)(worldPos.X / 16f);
            int tileY = (int)(worldPos.Y / 16f);
            if (WorldGen.InWorld(tileX, tileY, 5))
            {
                Tile t = Main.tile[tileX, tileY];
                if ((t.HasUnactuatedTile && Main.tileSolid[t.TileType]) || t.WallType > 0)
                    continue;
            }

            Vector2 pos = new(sx, sy);
            float twinkle = 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(time * star.Speed + star.Phase));
            float alpha = starMasterAlpha * twinkle;
            float size = 15f * star.Scale * (0.75f + 0.35f * twinkle);

            Color crimsonStar = i % 4 == 0
                ? new Color(255, 95, 115)
                : new Color(215, 18, 42);

            sb.Draw(
                bloom, pos, null,
                EffectDrawing.Emission(crimsonStar, 0.5f * alpha),
                0f, bloom.Size() * 0.5f, (size * 1.7f) / bloom.Width,
                SpriteEffects.None, 0f
            );

            sb.Draw(
                flare, pos, null,
                EffectDrawing.Emission(crimsonStar, 0.95f * alpha),
                0f, flare.Size() * 0.5f,
                new Vector2(size / flare.Width, (size * 0.22f) / flare.Height),
                SpriteEffects.None, 0f
            );
            sb.Draw(
                flare, pos, null,
                EffectDrawing.Emission(crimsonStar, 0.95f * alpha),
                MathHelper.PiOver2, flare.Size() * 0.5f,
                new Vector2(size / flare.Width, (size * 0.22f) / flare.Height),
                SpriteEffects.None, 0f
            );

            if (star.Scale > 1.05f)
            {
                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Emission(new Color(255, 215, 225), 0.9f * alpha),
                    0f, bloom.Size() * 0.5f, (size * 0.3f) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }
        }

        sb.End();
    }

    private static void DrawScorchCracksWithTransform(SpriteBatch sb, Matrix transform)
    {
        if (Cracks.Count == 0)
            return;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, transform);

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        for (int i = 0; i < Cracks.Count; i++)
        {
            ScorchCrack c = Cracks[i];
            float lifeT = c.Age / (float)c.MaxLife;
            float fade = MathF.Pow(1f - lifeT, 1.4f);
            float pulse = 0.78f + 0.22f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f + c.Seed);
            Vector2 screenPos = c.Position - Main.screenPosition;

            sb.Draw(
                diamond, screenPos, null,
                EffectDrawing.Surface(new Color(18, 2, 5), 0.92f * fade),
                c.Rotation, diamond.Size() * 0.5f,
                new Vector2(c.Length * 1.15f / diamond.Width, (c.Width * 1.35f) / diamond.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                diamond, screenPos, null,
                EffectDrawing.Emission(new Color(215, 18, 40), 0.95f * fade * pulse),
                c.Rotation, diamond.Size() * 0.5f,
                new Vector2(c.Length / diamond.Width, c.Width / diamond.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                diamond, screenPos + new Vector2(8f, -2f), null,
                EffectDrawing.Emission(new Color(255, 125, 140), 0.85f * fade * pulse),
                c.Rotation + 0.38f, diamond.Size() * 0.5f,
                new Vector2((c.Length * 0.55f) / diamond.Width, (c.Width * 0.42f) / diamond.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                bloom, screenPos, null,
                EffectDrawing.Emission(new Color(170, 12, 30), 0.45f * fade),
                0f, bloom.Size() * 0.5f, (c.Length * 0.9f) / bloom.Width,
                SpriteEffects.None, 0f
            );

            if (lifeT < 0.88f)
                DrawCrackElectricArcs(sb, diamond, bloom, c, fade);
        }

        sb.End();
    }

    private static void DrawCrackElectricArcs(
        SpriteBatch sb,
        Texture2D diamond,
        Texture2D bloom,
        in ScorchCrack crack,
        float fade)
    {
        Vector2 tangent = crack.Rotation.ToRotationVector2();
        Vector2 upNormal = new(tangent.Y, -tangent.X);

        int stepHash = (crack.Age / 3) + (int)(crack.Seed * 17f);
        int arcCount = fade > 0.45f ? 2 : 1;

        Color darkOutline = new(28, 2, 7);
        Color bloodCrimson = new(220, 18, 42);
        Color hotCore = new(255, 200, 210);

        for (int a = 0; a < arcCount; a++)
        {
            float baseSeed = stepHash * 13.7f + a * 41.3f;
            float spanFraction = 0.36f + Hash01(baseSeed + 1.1f) * 0.34f;
            float centerShift = (Hash01(baseSeed + 2.3f) - 0.5f) * (crack.Length * (0.85f - spanFraction));

            float halfSpan = crack.Length * spanFraction * 0.5f;
            Vector2 arcStart = crack.Position + tangent * (centerShift - halfSpan);
            Vector2 arcEnd = crack.Position + tangent * (centerShift + halfSpan);

            const int segments = 5;
            Vector2 prevPt = arcStart;

            for (int s = 1; s <= segments; s++)
            {
                float t = s / (float)segments;
                Vector2 nextPt = Vector2.Lerp(arcStart, arcEnd, t);

                if (s < segments)
                {
                    float arch = MathF.Sin(t * MathHelper.Pi);
                    float lift = (4f + Hash01(baseSeed + s * 7.9f) * 14f) * arch;
                    float lateral = (Hash01(baseSeed + s * 11.3f) - 0.5f) * 6f;
                    nextPt += upNormal * lift + tangent * lateral;
                }

                Vector2 p1 = prevPt - Main.screenPosition;
                Vector2 p2 = nextPt - Main.screenPosition;
                Vector2 diff = p2 - p1;
                float segLen = diff.Length();

                if (segLen > 0.5f)
                {
                    float segRot = diff.ToRotation();
                    Vector2 mid = (p1 + p2) * 0.5f;
                    float thickness = 6.5f * fade;

                    sb.Draw(
                        diamond, mid, null,
                        EffectDrawing.Surface(darkOutline, 0.85f * fade),
                        segRot, diamond.Size() * 0.5f,
                        new Vector2((segLen * 1.25f) / diamond.Width, (thickness * 1.45f) / diamond.Height),
                        SpriteEffects.None, 0f
                    );

                    sb.Draw(
                        diamond, mid, null,
                        EffectDrawing.Emission(bloodCrimson, 0.95f * fade),
                        segRot, diamond.Size() * 0.5f,
                        new Vector2((segLen * 1.18f) / diamond.Width, thickness / diamond.Height),
                        SpriteEffects.None, 0f
                    );

                    sb.Draw(
                        diamond, mid, null,
                        EffectDrawing.Emission(hotCore, 0.95f * fade),
                        segRot, diamond.Size() * 0.5f,
                        new Vector2((segLen * 1.1f) / diamond.Width, (thickness * 0.36f) / diamond.Height),
                        SpriteEffects.None, 0f
                    );
                }

                prevPt = nextPt;
            }

            float dotSize = 14f * fade;
            sb.Draw(bloom, arcStart - Main.screenPosition, null, EffectDrawing.Emission(bloodCrimson, 0.85f * fade),
                0f, bloom.Size() * 0.5f, dotSize / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, arcEnd - Main.screenPosition, null, EffectDrawing.Emission(bloodCrimson, 0.85f * fade),
                0f, bloom.Size() * 0.5f, dotSize / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    private static void DrawColoredLonginusProjectiles(SpriteBatch sb, Matrix transform)
    {
        int holdoutType = ModContent.ProjectileType<LonginusSpearHoldout>();
        int thrownType = ModContent.ProjectileType<LonginusThrownSpear>();
        int phantomType = ModContent.ProjectileType<LonginusPhantomSpear>();
        int lightningType = ModContent.ProjectileType<CrimsonDarkLightning>();
        int riftType = ModContent.ProjectileType<LonginusSpatialRift>();
        int explosionType = ModContent.ProjectileType<LonginusCataclysmExplosion>();

        bool anyActive = false;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == holdoutType || p.type == thrownType || p.type == phantomType ||
                             p.type == lightningType || p.type == riftType || p.type == explosionType))
            {
                anyActive = true;
                break;
            }
        }

        if (!anyActive)
            return;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, transform);

        Color fullWhite = Color.White;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active)
                continue;

            if (p.type == holdoutType || p.type == thrownType || p.type == phantomType ||
                p.type == lightningType || p.type == riftType || p.type == explosionType)
            {
                p.ModProjectile?.PreDraw(ref fullWhite);
            }
        }

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        for (int i = 0; i < Main.maxDustToDraw; i++)
        {
            Dust d = Main.dust[i];
            if (!d.active)
                continue;

            if (d.type == DustID.CrimsonTorch || d.type == DustID.LifeDrain || d.type == DustID.RedTorch)
            {
                Vector2 pos = d.position - Main.screenPosition;
                float size = 18f * d.scale;
                Color c = d.type == DustID.LifeDrain ? new Color(255, 110, 130) : new Color(220, 18, 42);
                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Emission(c, 0.85f),
                    0f, bloom.Size() * 0.5f, size / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }
        }

        sb.End();
    }

    private static float Hash01(float n)
    {
        float x = MathF.Sin(n * 127.1f) * 43758.5453f;
        return x - MathF.Floor(x);
    }
   

    
}


public sealed class LonginusEclipseSceneEffect : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override bool IsSceneEffectActive(Player player) =>
        LonginusCinematicSystem.EclipseIntensity > 0.05f;

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (!isActive || Main.dedServ)
            return;

        Main.ColorOfTheSkies = Color.Black;
    }
}
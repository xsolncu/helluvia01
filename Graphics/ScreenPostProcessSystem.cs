using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.PostProcess
{
    public sealed class ScreenPostProcessSystem : ModSystem
    {
        private static ScreenDistortionProfile _pendingFrameProfile;
        private static Vector2? _pendingFocalWorldPos;
        private static float _pendingFocalWeight;

        private static ScreenDistortionProfile _active;
        private static Vector2 _focalWorldPos;
        private static bool _hasFocal;

        public static ScreenDistortionProfile ActiveProfile => _active;

        public static void Submit(in ScreenDistortionProfile profile, Vector2? focalWorldPos = null, float focalWeight = 1f)
        {
            _pendingFrameProfile = ScreenDistortionProfile.Max(_pendingFrameProfile, profile);

            if (focalWorldPos.HasValue && focalWeight >= _pendingFocalWeight)
            {
                _pendingFocalWorldPos = focalWorldPos.Value;
                _pendingFocalWeight = focalWeight;
            }
        }

        public static void TriggerImpactInvert(float strength = 1f)
        {
            Submit(new ScreenDistortionProfile(invertAmount: strength), focalWeight: 0f);
        }

        public override void Load()
        {
            if (Main.dedServ)
                return;

            On_FilterManager.EndCapture += OnEndCapture;
            On_Main.DrawBackground += OnDrawBackground;
        }

        public override void Unload()
        {
            if (Main.dedServ)
                return;

            On_FilterManager.EndCapture -= OnEndCapture;
            On_Main.DrawBackground -= OnDrawBackground;
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;

            const float rise = 0.24f;
            const float fall = 0.12f;

            _active = new ScreenDistortionProfile(
                Step(_active.Desaturate, _pendingFrameProfile.Desaturate, rise, fall),
                Step(_active.WorldWarp, _pendingFrameProfile.WorldWarp, rise, fall),
                Step(_active.FocusWarp, _pendingFrameProfile.FocusWarp, rise, fall),
                Step(_active.Fisheye, _pendingFrameProfile.Fisheye, rise, fall),
                Step(_active.InvertAmount, _pendingFrameProfile.InvertAmount, 0.90f, 0.28f),
                Step(_active.BlindspotIntensity, _pendingFrameProfile.BlindspotIntensity, rise, fall)
            );

            if (_pendingFocalWorldPos.HasValue)
            {
                _focalWorldPos = !_hasFocal
                    ? _pendingFocalWorldPos.Value
                    : Vector2.Lerp(_focalWorldPos, _pendingFocalWorldPos.Value, 0.35f);
                _hasFocal = true;
            }
            else if (_active.FocusWarp <= 0.001f)
            {
                _hasFocal = false;
            }

            _pendingFrameProfile = ScreenDistortionProfile.None;
            _pendingFocalWorldPos = null;
            _pendingFocalWeight = 0f;
        }

        private static float Step(float current, float target, float rise, float fall)
        {
            float next = MathHelper.Lerp(current, target, target > current ? rise : fall);
            return Math.Abs(next - target) < 0.001f ? target : next;
        }

        private void OnDrawBackground(On_Main.orig_DrawBackground orig, Main self)
        {
            orig(self);

            if (Main.gameMenu)
                return;

            // Фоновые слои «затмения» и слепых зон (звёзды, разломы поверхности, пепел),
            // которые работают как визуальная плата и атмосфера.
            if (_active.Desaturate > 0.001f || _active.BlindspotIntensity > 0.001f)
            {
                RunSafely(() =>
                {
                    // EffectDrawing.DrawColoredCrimsonStars(Main.spriteBatch, _active);
                    // EffectDrawing.DrawSurfaceScorchCracks(Main.spriteBatch, _active);
                });
            }
        }

        private void OnEndCapture(
            On_FilterManager.orig_EndCapture orig,
            FilterManager self,
            RenderTarget2D finalTexture,
            RenderTarget2D screenTarget1,
            RenderTarget2D screenTarget2,
            Color clearColor)
        {
            orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);

            if (Main.gameMenu || !HasAnyEffect(_active))
                return;

            RunSafely(() =>
            {
                GraphicsDevice device = Main.instance.GraphicsDevice;
                Vector2 focalScreen = _hasFocal
                    ? _focalWorldPos - Main.screenPosition
                    : Main.ScreenSize.ToVector2() * 0.5f;

                // 1. Обесцвечивание мира (GraveyardDesaturate.fxb)
                if (_active.Desaturate > 0.001f)
                {
                    // EffectDrawing.ApplyDesaturatePass(device, screenTarget1, screenTarget2, _active.Desaturate);
                }

                // 2. Скручивание пространства (LonginusSpaceWarp.fxb) — отдельно фон и фокусная точка
                if (_active.WorldWarp > 0.001f || _active.FocusWarp > 0.001f)
                {
                    // EffectDrawing.ApplySpaceWarpPass(device, screenTarget1, screenTarget2, focalScreen, _active.WorldWarp, _active.FocusWarp);
                }

                // 3. Радиальная линза (FisheyeWarp.fxb)
                if (_active.Fisheye > 0.001f)
                {
                    // EffectDrawing.ApplyFisheyePass(device, screenTarget1, screenTarget2, focalScreen, _active.Fisheye);
                }

                // 4. Цветные слои и частицы поверх искажённого/обесцвеченного кадра
                Main.spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    Main.DefaultSamplerState,
                    DepthStencilState.None,
                    Main.Rasterizer,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );

                // ParticleSystem.DrawOverPostProcess(Main.spriteBatch);
                // EffectDrawing.DrawBlindspotOverlay(Main.spriteBatch, _active.BlindspotIntensity);

                Main.spriteBatch.End();

                // 5. Impact-инверсия экрана как короткая вспышка «платы» за тяжёлый удар
                if (_active.InvertAmount > 0.001f)
                {
                    Main.spriteBatch.Begin(
                        SpriteSortMode.Immediate,
                        BlendState.Additive, // или кастомный InvertScreenBlend из EffectDrawing
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        Main.Rasterizer,
                        null,
                        Matrix.Identity
                    );

                    // EffectDrawing.DrawImpactInvert(Main.spriteBatch, _active.InvertAmount);

                    Main.spriteBatch.End();
                }

                // 6. Пост-шейдерный слой читаемости (позиция игрока / критические индикаторы)
                if (_active.BlindspotIntensity > 0.25f || _active.Desaturate > 0.4f)
                {
                    Main.spriteBatch.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        Main.Rasterizer,
                        null,
                        Main.GameViewMatrix.TransformationMatrix
                    );

                    // EffectDrawing.DrawPlayerReadabilityAnchor(Main.spriteBatch, Main.LocalPlayer);

                    Main.spriteBatch.End();
                }
            });
        }

        private static void RunSafely(Action drawAction)
        {
            GraphicsDevice device = Main.instance.GraphicsDevice;
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            BlendState previousBlend = device.BlendState;
            SamplerState previousSampler = device.SamplerStates[0];
            RasterizerState previousRasterizer = device.RasterizerState;

            try
            {
                drawAction();
            }
            finally
            {
                if (Main.spriteBatch.IsDisposed == false)
                {
                    // Если проход упал посреди Begin/End, закрываем SpriteBatch безопасно
                    try { Main.spriteBatch.End(); } catch { /* ignore if already ended */ }
                }

                device.SetRenderTargets(previousTargets);
                device.BlendState = previousBlend;
                device.SamplerStates[0] = previousSampler;
                device.RasterizerState = previousRasterizer;
            }
        }

        private static bool HasAnyEffect(in ScreenDistortionProfile p)
        {
            return p.Desaturate > 0.001f
                || p.WorldWarp > 0.001f
                || p.FocusWarp > 0.001f
                || p.Fisheye > 0.001f
                || p.InvertAmount > 0.001f
                || p.BlindspotIntensity > 0.001f;
        }
    }
}
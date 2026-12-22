#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Graphics
{
    public enum BwMaskShape : byte
    {
        Corridor = 0,
        Circle = 1,
        Box = 2,
        Ring = 3,
        HalfPlane = 4,
        FullScreen = 5,
        AngularSweep = 6
    }

    public enum BwColorMode : byte
    {
        ClassicEdgeBw = 0,
        PureSilhouette = 1
    }

    public struct MaskedBwParams
    {
        public bool Active;
        public BwMaskShape Shape;
        public Vector2 WorldCenter;
        public float Rotation;
        public Vector2 SizeWorldPx;
        public bool InvertMask;
        public float FeatherPx;
        public float Intensity;
        public float Contrast;
        public float FlashBoost;
        public BwColorMode ColorMode;
        public Color BgColor;
        public Color FgColor;

        public static MaskedBwParams Corridor(
            Vector2 pivotWorld, float angle, float safeHalfWidthPx,
            float intensity = 1f, float contrast = 7.5f, float flashBoost = 0.16f,
            bool invert = false, float featherPx = 14f) => new()
        {
            Active = true,
            Shape = BwMaskShape.Corridor,
            WorldCenter = pivotWorld,
            Rotation = angle,
            SizeWorldPx = new Vector2(safeHalfWidthPx, 0f),
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = flashBoost
        };

        public static MaskedBwParams Circle(
            Vector2 centerWorld, float radiusPx,
            float intensity = 1f, float contrast = 7.5f, float flashBoost = 0.16f,
            bool invert = false, float featherPx = 18f) => new()
        {
            Active = true,
            Shape = BwMaskShape.Circle,
            WorldCenter = centerWorld,
            Rotation = 0f,
            SizeWorldPx = new Vector2(radiusPx, radiusPx),
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = flashBoost
        };

        public static MaskedBwParams Box(
            Vector2 centerWorld, Vector2 halfSizePx, float rotation = 0f,
            float intensity = 1f, float contrast = 7.5f, float flashBoost = 0.16f,
            bool invert = false, float featherPx = 12f) => new()
        {
            Active = true,
            Shape = BwMaskShape.Box,
            WorldCenter = centerWorld,
            Rotation = rotation,
            SizeWorldPx = halfSizePx,
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = flashBoost
        };

        public static MaskedBwParams Ring(
            Vector2 centerWorld, float radiusPx, float halfThicknessPx,
            float intensity = 1f, float contrast = 7.5f, float flashBoost = 0.16f,
            bool invert = false, float featherPx = 12f) => new()
        {
            Active = true,
            Shape = BwMaskShape.Ring,
            WorldCenter = centerWorld,
            Rotation = 0f,
            SizeWorldPx = new Vector2(radiusPx, halfThicknessPx),
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = flashBoost
        };

        public static MaskedBwParams CircleSilhouette(
            Vector2 centerWorld, float radiusPx,
            Color bgColor, Color fgColor,
            bool invert = true, float intensity = 1f,
            float threshold = 0.032f, float contrast = 18f, float featherPx = 8f) => new()
        {
            Active = true,
            Shape = BwMaskShape.Circle,
            WorldCenter = centerWorld,
            Rotation = 0f,
            SizeWorldPx = new Vector2(radiusPx, radiusPx),
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = threshold,
            ColorMode = BwColorMode.PureSilhouette,
            BgColor = bgColor,
            FgColor = fgColor
        };

        public static MaskedBwParams DiagonalWipeSilhouette(
            Vector2 originWorld, float sweepAngleRad, float signedOffsetPx,
            Color bgColor, Color fgColor,
            bool invert = true, float intensity = 1f,
            float threshold = 0.032f, float contrast = 18f, float featherPx = 14f) => new()
        {
            Active = true,
            Shape = BwMaskShape.HalfPlane,
            WorldCenter = originWorld,
            Rotation = sweepAngleRad,
            SizeWorldPx = new Vector2(signedOffsetPx, 0f),
            InvertMask = invert,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = threshold,
            ColorMode = BwColorMode.PureSilhouette,
            BgColor = bgColor,
            FgColor = fgColor
        };

        public static MaskedBwParams FullScreenSilhouette(
            Color bgColor, Color fgColor,
            float intensity = 1f, float threshold = 0.032f, float contrast = 16f) => new()
        {
            Active = true,
            Shape = BwMaskShape.FullScreen,
            WorldCenter = Vector2.Zero,
            Rotation = 0f,
            SizeWorldPx = Vector2.Zero,
            InvertMask = false,
            FeatherPx = 1f,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = threshold,
            ColorMode = BwColorMode.PureSilhouette,
            BgColor = bgColor,
            FgColor = fgColor
        };

        public static MaskedBwParams AngularSweepSilhouette(
            Vector2 centerWorld, float startAngleRad, float sweptRadians, float innerClearRadiusPx,
            Color bgColor, Color fgColor,
            float intensity = 1f, float threshold = 0.018f, float contrast = 26f, float featherPx = 6f) => new()
        {
            Active = true,
            Shape = BwMaskShape.AngularSweep,
            WorldCenter = centerWorld,
            Rotation = startAngleRad,
            SizeWorldPx = new Vector2(sweptRadians, innerClearRadiusPx),
            InvertMask = true,
            FeatherPx = featherPx,
            Intensity = intensity,
            Contrast = contrast,
            FlashBoost = threshold,
            ColorMode = BwColorMode.PureSilhouette,
            BgColor = bgColor,
            FgColor = fgColor
        };
    }

    public struct VolumetricFogParams
    {
        public bool Active;
        public bool UnderMaskedBw;
        public Vector2 WorldCenter;
        public float Density;
        public float Turbulence;
        public float ClearRadius;
        public float HeartWaveRadius;
        public float HeartWaveWidth;
        public float HeartWaveGlow;
        public Color DarkColor;
        public Color ScatterColor;

        public static VolumetricFogParams Create(
            Vector2 worldCenter,
            float density,
            Color darkColor,
            Color scatterColor,
            float turbulence = 1.0f,
            float clearRadius = 0.24f,
            bool underMaskedBw = true,
            float heartWaveRadius = 0f,
            float heartWaveWidth = 0f,
            float heartWaveGlow = 0f) => new()
        {
            Active = true,
            UnderMaskedBw = underMaskedBw,
            WorldCenter = worldCenter,
            Density = density,
            Turbulence = turbulence,
            ClearRadius = clearRadius,
            HeartWaveRadius = heartWaveRadius,
            HeartWaveWidth = heartWaveWidth,
            HeartWaveGlow = heartWaveGlow,
            DarkColor = darkColor,
            ScatterColor = scatterColor
        };
    }

    public readonly record struct ScreenDistortionProfile(
        float Desaturate = 0f,
        float WorldWarp = 0f,
        float FocusWarp = 0f,
        float Fisheye = 0f,
        float BlindspotIntensity = 0f,
        float EdgeDepth = 0f)
    {
        public static readonly ScreenDistortionProfile None = default;

        public bool IsEmpty =>
            Desaturate <= 0.001f &&
            WorldWarp <= 0.001f &&
            FocusWarp <= 0.001f &&
            MathF.Abs(Fisheye) <= 0.001f &&
            BlindspotIntensity <= 0.001f &&
            EdgeDepth <= 0.001f;

        public static ScreenDistortionProfile Max(in ScreenDistortionProfile a, in ScreenDistortionProfile b) =>
            new(
                Math.Max(a.Desaturate, b.Desaturate),
                Math.Max(a.WorldWarp, b.WorldWarp),
                Math.Max(a.FocusWarp, b.FocusWarp),
                MathF.Abs(a.Fisheye) >= MathF.Abs(b.Fisheye) ? a.Fisheye : b.Fisheye,
                Math.Max(a.BlindspotIntensity, b.BlindspotIntensity),
                Math.Max(a.EdgeDepth, b.EdgeDepth)
            );

        public ScreenDistortionProfile Scale(float t)
        {
            float k = MathHelper.Clamp(t, 0f, 1f);
            return new(
                Desaturate * k,
                WorldWarp * k,
                FocusWarp * k,
                Fisheye * k,
                BlindspotIntensity * k,
                EdgeDepth * k
            );
        }

        public void SubmitTo(Vector2 focusWorldPos)
        {
            if (Desaturate > 0.001f)
                ScreenPostProcessSystem.RequestDesaturate(Desaturate, rise: 0.14f, fall: 0.06f);

            if (WorldWarp > 0.001f)
                ScreenPostProcessSystem.RequestWorldSpaceWarp(focusWorldPos, WorldWarp, powerScale: 0.22f, maxRadius: 1.15f);

            if (FocusWarp > 0.001f)
                ScreenPostProcessSystem.RequestFocusWarp(focusWorldPos, FocusWarp, powerScale: 0.16f, maxRadius: 0.36f);

            if (MathF.Abs(Fisheye) > 0.004f)
                ScreenPostProcessSystem.TriggerFisheye(focusWorldPos, Fisheye, radius: 1.0f, decay: 0.12f);

            if (EdgeDepth > 0.004f)
                ScreenPostProcessSystem.TriggerEdgeDepth(focusWorldPos, EdgeDepth, radius: 1.30f, decay: 0.14f);

            if (BlindspotIntensity > 0.001f)
                ScreenPostProcessSystem.RequestBlindspot(BlindspotIntensity);
        }
    }

    public struct NineLivesPostProcessParams
    {
        public bool Active;
        public Vector2 PlayerWorldCenter;
        public Vector2 VelocityUv;

        public float GlowDarksIntensity;
        public float GlowDarksThreshold;
        public float GlowDarksRadius;
        public Color GlowDarksTint;

        public float EdgeRaysIntensity;
        public float EdgeRaysThreshold;
        public float EdgeRaysLength;
        public Color EdgeRaysColor;

        public float PixelSortIntensity;
        public float PixelSortStreak;
        public float PixelSortThresholdLow;
        public float PixelSortThresholdHigh;
        public float PixelSortAngle;
        public float PixelSortChroma;

        public float ReverseFisheyeStrength;
        public float MotionBlurStrength;
        public float RadialBlurStrength;

        public float FogDensity;
        public float FogTurbulence;
        public float FogClearRadius;
        public float HeartWaveRadius;
        public float HeartWaveWidth;
        public float HeartWaveGlow;
        public Color FogDarkColor;
        public Color FogScatterColor;
        public Vector2 BlurClearWorldCenter;
        public float BlurClearRadius;
    }

    public interface ICinematicScenePass
    {
        int Priority { get; }
        bool IsActive { get; }

        void DrawBackgroundLayer(SpriteBatch sb) { }

        void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight) { }
    }

    public sealed class ScreenPostProcessSystem : ModSystem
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

        private static readonly List<ICinematicScenePass> ScenePasses = new();
        private static readonly List<ScorchCrack> Cracks = new(64);

        private static float _desaturateTarget;
        private static float _desaturateIntensity;
        private static float _desaturateRise = 0.16f;
        private static float _desaturateFall = 0.05f;

        private static float _worldWarpTarget;
        private static float _worldWarpIntensity;
        private static Vector2 _worldWarpCenter;
        private static float _worldWarpPowerScale = 0.30f;
        private static float _worldWarpMaxRadius = 1.32f;
        private static float _worldWarpChroma;
        private static float _worldWarpRise = 0.48f;
        private static float _worldWarpFall = 0.035f;

        private static float _focusWarpTarget;
        private static float _focusWarpIntensity;
        private static Vector2 _focusWarpCenter;
        private static float _focusWarpPowerScale = 0.15f;
        private static float _focusWarpMaxRadius = 0.34f;
        private static float _focusWarpChroma;
        private static float _focusWarpRise = 0.25f;
        private static float _focusWarpFall = 0.14f;

        private static float _coreWarpThreshold = 0.85f;
        private static float _coreWarpPowerScale = 0.65f;
        private static float _coreWarpMaxRadius = 0.167f;

        private static float _fisheyeIntensity;
        private static Vector2 _fisheyeWorldCenter;
        private static float _fisheyeRadius = 1.05f;
        private static float _fisheyeDecay = 0.055f;

        private static float _edgeDepthIntensity;
        private static Vector2 _edgeDepthWorldCenter;
        private static float _edgeDepthRadius = 1.30f;
        private static float _edgeDepthDecay = 0.14f;

        private static int _impactFrameTicks;
        private static Vector2 _impactEpicenter;
        private static bool _impactRequestedDesaturate;

        private static Color _softFlashColor = new(255, 45, 70);
        private static float _softFlashPeakAlpha;
        private static int _softFlashElapsed;
        private static int _softFlashFadeInTicks = 2;
        private static int _softFlashFadeOutTicks = 22;
        private static Vector2? _softFlashWorldCenter;

        private static float _blindspotTarget;
        private static float _blindspotIntensity;
        private static MaskedBwParams _pendingMaskedBw;
        private static MaskedBwParams _activeMaskedBw;
        private static VolumetricFogParams _pendingVolumetricFog;
        private static VolumetricFogParams _activeVolumetricFog;

        public static readonly BlendState InvertScreenBlend = new()
        {
            ColorSourceBlend = Blend.InverseDestinationColor,
            ColorDestinationBlend = Blend.Zero,
            ColorBlendFunction = BlendFunction.Add,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One,
            AlphaBlendFunction = BlendFunction.Add
        };

        private static float _pixelSortIntensity;
        private static Vector2 _pixelSortWorldCenter;
        private static float _pixelSortAngle = -0.42f;
        private static float _pixelSortThreshold = 0.26f;
        private static float _pixelSortStreak = 0.13f;
        private static float _pixelSortDecay = 0.18f;

        private static float _nuclearBwIntensity;
        private static Vector2 _nuclearBwCenter;
        private static float _nuclearBwContrast = 4.2f;
        private static float _nuclearBwFlashBoost = 0.45f;
        private static bool _nuclearBwInvert;
        private static float _nuclearBwDecay = 0.25f;

        private static int _pureInvertTicks;

        // Многоразовый шейдер наклона экрана и полукруглого торнадо (ScreenTiltVortex.fxb)
        private static float _tiltVortexTarget;
        private static float _tiltVortexIntensity;
        private static float _tiltVortexAngle;
        private static float _tiltVortexArcBend;
        private static float _tiltVortexSwirl;
        private static float _tiltVortexZoom = 1.14f;
        private static float _tiltVortexChroma = 0.20f;

        // Многоразовый шейдер пульсирующей подсветки экрана (ScreenFlicker.fxb)
        private static float _screenFlickerTarget;
        private static float _screenFlickerIntensity;
        private static float _screenFlickerFrequency = 8.0f;
        private static float _screenFlickerExposure = 0.26f;
        private static float _screenFlickerVignetteBias = 0.35f;
        private static Color _screenFlickerTint = new(226, 240, 255);

        // Многоразовый покадровый устойчивый дуотон (например, RED+BLACK -> инверсия -> BLACK+WHITE -> обычный цветокор!)
        private static float _sustainedDuotoneTarget;
        private static float _sustainedDuotoneIntensity;
        private static Color _sustainedDuotoneBg = Color.Black;
        private static Color _sustainedDuotoneFg = Color.White;
        private static float _sustainedDuotoneFloor = 0.16f;
        private static float _sustainedDuotoneCeil = 0.58f;
        private static float _sustainedDuotoneEdge = 0.42f;
        private static bool _sustainedDuotoneSnapIn;

        // Многоразовый короткий дуотон-фликер (ЧБ, Black+Red и любые другие пары через ScreenDuotone.fxb)
        private static int _bwFlickerTicks;
        private static int _bwFlickerDuration = 12;
        private static int _bwFlickerPulsePeriod = 5;
        private static float _bwFlickerThreshold = 0.15f;
        private static float _bwFlickerContrast = 22f;
        private static Color _bwFlickerBg = Color.Black;
        private static Color _bwFlickerFg = Color.White;

        private static NineLivesPostProcessParams _nineLivesTarget;
        private static NineLivesPostProcessParams _nineLivesActive;

        public static float DesaturateIntensity => _desaturateIntensity;
        public static float WorldWarpIntensity => _worldWarpIntensity;
        public static float FocusWarpIntensity => _focusWarpIntensity;
        public static float FisheyeIntensity => _fisheyeIntensity;
        public static float EdgeDepthIntensity => _edgeDepthIntensity;
        public static float BlindspotIntensity => _blindspotIntensity;
        public static float ScreenFlickerIntensity => _screenFlickerIntensity;
        public static int ImpactFrameTicks => _impactFrameTicks;
        public static Vector2 ImpactEpicenter => _impactEpicenter;

        private struct BlackFlashState
        {
            public bool Active;
            public Vector2 WorldCenter;
            public float Angle;
            public float Intensity;
            public int Age;
            public int MaxAge;
        }

        private static BlackFlashState _blackFlash;

        private const int RubyFlashTicks = 16;
        private static Vector2 _rubyOrigin;
        private static int _rubyBlurTicks;

        internal static void RubyRelease(Vector2 origin)
        {
            _rubyOrigin = origin;
            _rubyBlurTicks = 15;
            TriggerPixelSort(origin, 0.48f, 0f, 0.22f, 0.074f, 0.17f);
        }

        private static int _minaPulseTicks;
        private static bool _minaShatter;
        private static bool _minaMonochromeShatter;
        internal static void MinaImpact(bool shatter, bool monochromeShatter = false)
        {
            if (Main.dedServ || (!shatter && _minaShatter && _minaPulseTicks > 0)) return;
            _minaShatter = shatter;
            _minaMonochromeShatter = monochromeShatter;
            _minaPulseTicks = shatter ? RubyFlashTicks : 14;
        }

        public static bool IsPostProcessingActive =>
            _minaPulseTicks > 0 ||
            _bwFlickerTicks > 0 ||
            _sustainedDuotoneIntensity > 0.004f ||
            _tiltVortexIntensity > 0.004f ||
            _screenFlickerIntensity > 0.004f ||
            MinaRupture.Active ||
            _desaturateIntensity > 0.01f ||
            _worldWarpIntensity > 0.01f ||
            _focusWarpIntensity > 0.01f ||
            MathF.Abs(_fisheyeIntensity) > 0.004f ||
            _edgeDepthIntensity > 0.004f ||
            _blindspotIntensity > 0.01f ||
            _blackFlash.Active ||
            _pixelSortIntensity > 0.004f ||
            _nuclearBwIntensity > 0.004f ||
            _pureInvertTicks > 0 ||
            _nineLivesActive.Active ||
            (_activeMaskedBw.Active && _activeMaskedBw.Intensity > 0.005f) ||
            (_activeVolumetricFog.Active && _activeVolumetricFog.Density > 0.004f) ||
            HasActiveScenePass();

        #region Public API

        public static void RequestNineLivesPostProcess(in NineLivesPostProcessParams parameters)
        {
            _nineLivesTarget = parameters;
            _nineLivesTarget.Active = true;
        }

        public static void RequestScreenTiltVortex(
            float intensity,
            float tiltAngleRad = 0f,
            float arcBend = 0f,
            float swirlAngleRad = 0f,
            float zoom = 1.15f,
            float chroma = 0.22f)
        {
            float clamped = Math.Clamp(intensity, 0f, 1f);
            if (clamped >= _tiltVortexTarget)
            {
                _tiltVortexTarget = clamped;
                _tiltVortexAngle = tiltAngleRad;
                _tiltVortexArcBend = Math.Clamp(arcBend, 0f, 1f);
                _tiltVortexSwirl = swirlAngleRad;
                _tiltVortexZoom = Math.Clamp(zoom, 1.0f, 2.18f);
                _tiltVortexChroma = Math.Clamp(chroma, 0f, 1f);
            }
        }

        public static void RequestScreenFlicker(
            float intensity,
            float frequencyHz = 8.0f,
            float exposureBoost = 0.26f,
            float vignetteBias = 0.35f,
            Color? tint = null)
        {
            float clamped = Math.Clamp(intensity, 0f, 1.25f);
            if (clamped >= _screenFlickerTarget)
            {
                _screenFlickerTarget = clamped;
                _screenFlickerFrequency = Math.Max(0.5f, frequencyHz);
                _screenFlickerExposure = Math.Clamp(exposureBoost, 0f, 1.2f);
                _screenFlickerVignetteBias = Math.Clamp(vignetteBias, 0f, 1f);
                _screenFlickerTint = tint ?? new Color(226, 240, 255);
            }
        }

        /// <summary>
        /// Многоразовый покадровый запрос устойчивого дуотона (ScreenDuotone.fxb):
        /// snapIn = true даёт мгновенный резкий перескок на 1-м кадре, а после прекращения вызовов плавно уходит в обычный цветокор.
        /// </summary>
        public static void RequestSustainedDuotone(
            Color bgColor,
            Color fgColor,
            float intensity = 1f,
            float shadowFloor = 0.16f,
            float highlightCeil = 0.56f,
            float edgeAccent = 0.42f,
            bool snapIn = true)
        {
            if (Main.dedServ) return;
            float clamped = Math.Clamp(intensity, 0f, 1f);
            if (clamped >= _sustainedDuotoneTarget)
            {
                _sustainedDuotoneTarget = clamped;
                _sustainedDuotoneBg = bgColor;
                _sustainedDuotoneFg = fgColor;
                _sustainedDuotoneFloor = Math.Clamp(shadowFloor, 0.02f, 0.78f);
                _sustainedDuotoneCeil = Math.Clamp(highlightCeil, _sustainedDuotoneFloor + 0.06f, 1f);
                _sustainedDuotoneEdge = Math.Clamp(edgeAccent, 0f, 1f);
                _sustainedDuotoneSnapIn = snapIn;
            }
        }

        public static void TriggerDuotoneFlicker(
            Color bgColor,
            Color fgColor,
            int durationTicks = 12,
            int pulsePeriod = 4,
            float threshold = 0.14f,
            float contrast = 22f)
        {
            if (Main.dedServ) return;
            _bwFlickerBg = bgColor;
            _bwFlickerFg = fgColor;
            _bwFlickerDuration = Math.Max(4, durationTicks);
            _bwFlickerTicks = Math.Max(_bwFlickerTicks, _bwFlickerDuration);
            _bwFlickerPulsePeriod = Math.Clamp(pulsePeriod, 2, 8);
            _bwFlickerThreshold = Math.Clamp(threshold, 0.01f, 0.50f);
            _bwFlickerContrast = Math.Max(4f, contrast);
        }

        public static void TriggerBwFlicker(int durationTicks = 12, float threshold = 0.15f, float contrast = 22f)
        {
            TriggerDuotoneFlicker(Color.Black, Color.White, durationTicks, pulsePeriod: 5, threshold, contrast);
        }

        public static void RegisterScenePass(ICinematicScenePass pass)
        {
            if (ScenePasses.Contains(pass))
                return;

            ScenePasses.Add(pass);
            ScenePasses.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        public static void TriggerNuclearBw(
            Vector2 worldCenter,
            float strength = 1.0f,
            float contrast = 4.5f,
            float flashBoost = 0.55f,
            bool invert = false,
            float decay = 0.24f)
        {
            if (strength >= _nuclearBwIntensity)
            {
                _nuclearBwCenter = worldCenter;
                _nuclearBwIntensity = strength;
                _nuclearBwContrast = contrast;
                _nuclearBwFlashBoost = flashBoost;
                _nuclearBwInvert = invert;
                _nuclearBwDecay = decay;
            }
        }

        public static void TriggerPureInvert(int ticks = 2)
        {
            _pureInvertTicks = Math.Max(_pureInvertTicks, ticks);
        }

        public static void RequestMaskedBw(in MaskedBwParams parameters)
        {
            _pendingMaskedBw = parameters;
        }

        public static void RequestVolumetricFog(in VolumetricFogParams parameters)
        {
            if (!_pendingVolumetricFog.Active || parameters.Density >= _pendingVolumetricFog.Density)
                _pendingVolumetricFog = parameters;
        }

        public static void TriggerPixelSort(
            Vector2 worldCenter,
            float strength = 1.0f,
            float angle = -0.42f,
            float threshold = 0.26f,
            float streakLength = 0.13f,
            float decay = 0.18f)
        {
            if (strength >= _pixelSortIntensity)
            {
                _pixelSortWorldCenter = worldCenter;
                _pixelSortIntensity = strength;
                _pixelSortAngle = angle;
                _pixelSortThreshold = threshold;
                _pixelSortStreak = streakLength;
                _pixelSortDecay = decay;
            }
        }

        public static void UnregisterScenePass(ICinematicScenePass pass) => ScenePasses.Remove(pass);

        public static void RequestDesaturate(float strength = 1f, float rise = 0.16f, float fall = 0.05f)
        {
            if (strength >= _desaturateTarget)
            {
                _desaturateTarget = strength;
                _desaturateRise = rise;
                _desaturateFall = fall;
            }
        }

        public static void RequestWorldSpaceWarp(
            Vector2 worldCenter,
            float strength = 1f,
            float powerScale = 0.30f,
            float maxRadius = 1.32f,
            float chroma = 0f,
            float rise = 0.48f,
            float fall = 0.035f)
        {
            if (strength >= _worldWarpTarget)
            {
                _worldWarpCenter = worldCenter;
                _worldWarpTarget = strength;
                _worldWarpPowerScale = powerScale;
                _worldWarpMaxRadius = maxRadius;
                _worldWarpChroma = chroma;
                _worldWarpRise = rise;
                _worldWarpFall = fall;
            }
        }

        public static void RequestFocusWarp(
            Vector2 worldCenter,
            float strength = 1f,
            float powerScale = 0.15f,
            float maxRadius = 0.34f,
            float chroma = 0f,
            float rise = 0.25f,
            float fall = 0.14f)
        {
            if (strength >= _focusWarpTarget)
            {
                _focusWarpCenter = worldCenter;
                _focusWarpTarget = strength;
                _focusWarpPowerScale = powerScale;
                _focusWarpMaxRadius = maxRadius;
                _focusWarpChroma = chroma;
                _focusWarpRise = rise;
                _focusWarpFall = fall;
            }
        }

        public static void TriggerBlackFlash(
            Vector2 worldCenter,
            float angle = -0.38f,
            float intensity = 0.95f,
            int durationTicks = 18)
        {
            if (Main.dedServ)
                return;

            _blackFlash = new BlackFlashState
            {
                Active = true,
                WorldCenter = worldCenter,
                Angle = angle,
                Intensity = MathHelper.Clamp(intensity, 0.1f, 1.0f),
                Age = 0,
                MaxAge = Math.Max(6, durationTicks)
            };
        }

        public static void RequestSoftScreenFlash(
            Color color,
            float peakAlpha = 0.38f,
            int fadeInTicks = 3,
            int fadeOutTicks = 26,
            Vector2? worldCenter = null)
        {
            float currentEnv = GetSoftFlashEnvelope();
            float currentAlpha = _softFlashPeakAlpha * currentEnv;
            if (peakAlpha < currentAlpha)
                return;

            _softFlashColor = color;
            _softFlashPeakAlpha = Math.Clamp(peakAlpha, 0f, 0.85f);
            _softFlashFadeInTicks = Math.Max(1, fadeInTicks);
            _softFlashFadeOutTicks = Math.Max(2, fadeOutTicks);
            _softFlashElapsed = 0;
            _softFlashWorldCenter = worldCenter;
        }

        private static float GetSoftFlashEnvelope()
        {
            if (_softFlashPeakAlpha <= 0.001f)
                return 0f;

            if (_softFlashElapsed < _softFlashFadeInTicks)
            {
                float tIn = _softFlashElapsed / (float)_softFlashFadeInTicks;
                return MathHelper.SmoothStep(0f, 1f, tIn);
            }

            float tOut = (_softFlashElapsed - _softFlashFadeInTicks) / (float)_softFlashFadeOutTicks;
            if (tOut >= 1f)
                return 0f;

            return MathF.Pow(1f - tOut, 2.4f);
        }

        public static void ConfigureCoreSingularityWarp(float threshold = 0.85f, float powerScale = 0.65f, float maxRadius = 0.167f)
        {
            _coreWarpThreshold = threshold;
            _coreWarpPowerScale = powerScale;
            _coreWarpMaxRadius = maxRadius;
        }

        public static void TriggerFisheye(Vector2 worldCenter, float strength = 1.0f, float radius = 1.05f, float decay = 0.055f)
        {
            if (MathF.Abs(strength) >= MathF.Abs(_fisheyeIntensity))
            {
                _fisheyeWorldCenter = worldCenter;
                _fisheyeIntensity = strength;
                _fisheyeRadius = radius;
                _fisheyeDecay = decay;
            }
        }

        public static void TriggerEdgeDepth(Vector2 worldCenter, float strength = 1.0f, float radius = 1.30f, float decay = 0.14f)
        {
            if (strength >= _edgeDepthIntensity)
            {
                _edgeDepthWorldCenter = worldCenter;
                _edgeDepthIntensity = strength;
                _edgeDepthRadius = radius;
                _edgeDepthDecay = decay;
            }
        }

        public static void TriggerImpactFrame(Vector2 epicenter, int ticks = 4, bool withDesaturate = true)
        {
            _impactEpicenter = epicenter;
            _impactFrameTicks = Math.Max(_impactFrameTicks, ticks);
            if (withDesaturate)
            {
                _impactRequestedDesaturate = true;
                RequestDesaturate(1f);
            }
        }

        public static void RequestBlindspot(float strength)
        {
            _blindspotTarget = Math.Max(_blindspotTarget, MathHelper.Clamp(strength, 0f, 1f));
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

        #endregion

        #region Lifecycle & Frame Step

        private static void NoOpPostDraw() { }

        public override void Load()
        {
            if (!Main.dedServ)
            {
                Filters.Scene.OnPostDraw += NoOpPostDraw;
                On_FilterManager.EndCapture += CapturePostProcessing;
                On_Main.DrawBackground += DrawBackgroundPasses;
            }
        }

        public override void Unload()
        {
            MinaRupture.Reset();
            _minaPulseTicks = _rubyBlurTicks = _bwFlickerTicks = 0;
            _sustainedDuotoneTarget = _sustainedDuotoneIntensity = 0f;
            _tiltVortexTarget = _tiltVortexIntensity = 0f;
            _screenFlickerTarget = _screenFlickerIntensity = 0f;
            if (!Main.dedServ)
            {
                if (Filters.Scene != null)
                    Filters.Scene.OnPostDraw -= NoOpPostDraw;

                On_FilterManager.EndCapture -= CapturePostProcessing;
                On_Main.DrawBackground -= DrawBackgroundPasses;
            }

            ScenePasses.Clear();
            Cracks.Clear();
            _pendingMaskedBw = default;
            _activeMaskedBw = default;
            _pendingVolumetricFog = default;
            _activeVolumetricFog = default;
        }

        public override void OnWorldUnload()
        {
            MinaRupture.Reset();
            _minaPulseTicks = _rubyBlurTicks = _bwFlickerTicks = 0;
            _sustainedDuotoneTarget = _sustainedDuotoneIntensity = 0f;
            _tiltVortexTarget = _tiltVortexIntensity = 0f;
            _screenFlickerTarget = _screenFlickerIntensity = 0f;
            Cracks.Clear();
            _desaturateTarget = 0f;
            _desaturateIntensity = 0f;
            _worldWarpTarget = 0f;
            _worldWarpIntensity = 0f;
            _focusWarpTarget = 0f;
            _focusWarpIntensity = 0f;
            _fisheyeIntensity = 0f;
            _edgeDepthIntensity = 0f;
            _impactFrameTicks = 0;
            _impactRequestedDesaturate = false;
            _blindspotTarget = 0f;
            _blindspotIntensity = 0f;
            _pixelSortIntensity = 0f;
            _nuclearBwIntensity = 0f;
            _pureInvertTicks = 0;
            _blackFlash = default;
            _nineLivesTarget = default;
            _nineLivesActive = default;
            _pendingMaskedBw = default;
            _activeMaskedBw = default;
            _pendingVolumetricFog = default;
            _activeVolumetricFog = default;
        }

        public override void PostUpdateEverything()
        {
            if (_rubyBlurTicks > 0) _rubyBlurTicks--;
            if (_minaPulseTicks > 0) _minaPulseTicks--;
            if (_bwFlickerTicks > 0) _bwFlickerTicks--;

            _nineLivesActive = _nineLivesTarget;
            _nineLivesTarget = default;
            _activeMaskedBw = _pendingMaskedBw;
            _pendingMaskedBw = default;
            _activeVolumetricFog = _pendingVolumetricFog;
            _pendingVolumetricFog = default;

            if (_impactFrameTicks > 0)
            {
                _impactFrameTicks--;
                if (_impactFrameTicks == 0)
                    _impactRequestedDesaturate = false;
            }

            if (_pixelSortIntensity > 0.001f)
            {
                _pixelSortIntensity = MathHelper.Lerp(_pixelSortIntensity, 0f, _pixelSortDecay);
                if (_pixelSortIntensity < 0.004f)
                    _pixelSortIntensity = 0f;
            }
            else if (_impactRequestedDesaturate)
            {
                _impactRequestedDesaturate = false;
            }

            if (_pureInvertTicks > 0)
                _pureInvertTicks--;

            if (_nuclearBwIntensity > 0.001f)
            {
                _nuclearBwIntensity = MathHelper.Lerp(_nuclearBwIntensity, 0f, _nuclearBwDecay);
                if (_nuclearBwIntensity < 0.004f)
                    _nuclearBwIntensity = 0f;
            }

            if (MathF.Abs(_fisheyeIntensity) > 0.001f)
            {
                _fisheyeIntensity = MathHelper.Lerp(_fisheyeIntensity, 0f, _fisheyeDecay);
                if (MathF.Abs(_fisheyeIntensity) < 0.004f)
                    _fisheyeIntensity = 0f;
            }

            if (_edgeDepthIntensity > 0.001f)
            {
                _edgeDepthIntensity = MathHelper.Lerp(_edgeDepthIntensity, 0f, _edgeDepthDecay);
                if (_edgeDepthIntensity < 0.004f)
                    _edgeDepthIntensity = 0f;
            }

            if (_softFlashPeakAlpha > 0.001f)
            {
                _softFlashElapsed++;
                if (_softFlashElapsed >= _softFlashFadeInTicks + _softFlashFadeOutTicks)
                    _softFlashPeakAlpha = 0f;
            }

            if (_sustainedDuotoneTarget > 0.001f && _sustainedDuotoneSnapIn)
                _sustainedDuotoneIntensity = _sustainedDuotoneTarget;
            else
                _sustainedDuotoneIntensity = MathHelper.Lerp(
                    _sustainedDuotoneIntensity,
                    _sustainedDuotoneTarget,
                    _sustainedDuotoneTarget > _sustainedDuotoneIntensity ? 0.30f : 0.22f
                );
            if (_sustainedDuotoneIntensity < 0.004f && _sustainedDuotoneTarget <= 0.001f)
                _sustainedDuotoneIntensity = 0f;
            _sustainedDuotoneTarget = 0f;
            _sustainedDuotoneSnapIn = false;

            _tiltVortexIntensity = MathHelper.Lerp(
                _tiltVortexIntensity,
                _tiltVortexTarget,
                _tiltVortexTarget > _tiltVortexIntensity ? 0.22f : 0.14f
            );
            if (_tiltVortexIntensity < 0.003f && _tiltVortexTarget <= 0.001f)
                _tiltVortexIntensity = 0f;
            _tiltVortexTarget = 0f;

            _screenFlickerIntensity = MathHelper.Lerp(
                _screenFlickerIntensity,
                _screenFlickerTarget,
                _screenFlickerTarget > _screenFlickerIntensity ? 0.24f : 0.14f
            );
            if (_screenFlickerIntensity < 0.003f && _screenFlickerTarget <= 0.001f)
                _screenFlickerIntensity = 0f;
            _screenFlickerTarget = 0f;

            _desaturateIntensity = MathHelper.Lerp(
                _desaturateIntensity,
                _desaturateTarget,
                _desaturateTarget > _desaturateIntensity ? _desaturateRise : _desaturateFall
            );
            _desaturateTarget = 0f;

            _worldWarpIntensity = MathHelper.Lerp(
                _worldWarpIntensity,
                _worldWarpTarget,
                _worldWarpTarget > _worldWarpIntensity ? _worldWarpRise : _worldWarpFall
            );
            _worldWarpTarget = 0f;

            _focusWarpIntensity = MathHelper.Lerp(
                _focusWarpIntensity,
                _focusWarpTarget,
                _focusWarpTarget > _focusWarpIntensity ? _focusWarpRise : _focusWarpFall
            );
            _focusWarpTarget = 0f;

            _blindspotIntensity = MathHelper.Lerp(
                _blindspotIntensity,
                _blindspotTarget,
                _blindspotTarget > _blindspotIntensity ? 0.22f : 0.10f
            );
            _blindspotTarget = 0f;

            UpdateScorchCracks();
        }

        private static void UpdateScorchCracks()
        {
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

        #endregion

        #region Render Pipeline

        private static bool HasActiveScenePass()
        {
            for (int i = 0; i < ScenePasses.Count; i++)
            {
                if (ScenePasses[i].IsActive)
                    return true;
            }
            return false;
        }

        public override void PostDrawTiles()
        {
            if (Main.dedServ)
                return;

            if (!IsPostProcessingActive && Cracks.Count > 0)
                DrawScorchCracksWithTransform(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);

            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
            EffectDrawing.DrawActiveWhipPentagrams(Main.spriteBatch);
            Main.spriteBatch.End();
        }

        private static void DrawBackgroundPasses(On_Main.orig_DrawBackground orig, Main self)
        {
            orig(self);

            if (Main.dedServ || Main.gameMenu || ScenePasses.Count == 0)
                return;

            for (int i = 0; i < ScenePasses.Count; i++)
            {
                if (ScenePasses[i].IsActive)
                    ScenePasses[i].DrawBackgroundLayer(Main.spriteBatch);
            }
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

            MinaScenePass? mina = null;
            foreach (var scene in ScenePasses)
                if (scene is MinaScenePass activeMina && activeMina.IsActive) { mina = activeMina; break; }
            Rectangle refugeCrop = mina?.PreserveRefugeWorld(sb, screenTarget1) ?? Rectangle.Empty;
            float rubyAccentStretch = mina?.RubyAccentStretch ?? 0f;

            RenderTarget2D currentSource = screenTarget1;
            RenderTarget2D currentDest = screenTarget2;

            void SwapBuffers()
            {
                (currentSource, currentDest) = (currentDest, currentSource);
            }

            bool TryRunPass(Func<RenderTarget2D, RenderTarget2D, bool> passExecutor)
            {
                if (!passExecutor(currentSource, currentDest))
                    return false;

                SwapBuffers();
                return true;
            }

            // 1. Обесцвечивание игрового мира
            EffectDrawing.ApplyDesaturatePass(screenTarget1, screenTarget2, _desaturateIntensity);
            currentSource = screenTarget2;
            currentDest = screenTarget1;
            if (MinaRupture.Active) TryRunPass(MinaRupture.Draw);

            // 1a. Независимый VolumetricBlackFog ДО MaskedBw
            if (_activeVolumetricFog.Active && _activeVolumetricFog.UnderMaskedBw && _activeVolumetricFog.Density > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyVolumetricBlackFogPass(
                    source: src,
                    destination: dst,
                    worldCenter: _activeVolumetricFog.WorldCenter,
                    density: _activeVolumetricFog.Density,
                    turbulence: _activeVolumetricFog.Turbulence,
                    clearRadius: _activeVolumetricFog.ClearRadius,
                    heartWaveRadius: _activeVolumetricFog.HeartWaveRadius,
                    heartWaveWidth: _activeVolumetricFog.HeartWaveWidth,
                    heartWaveGlow: _activeVolumetricFog.HeartWaveGlow,
                    darkColor: _activeVolumetricFog.DarkColor,
                    scatterColor: _activeVolumetricFog.ScatterColor
                ));
            }

            // 1b. Локальный ЧБ по SDF-маске
            if (_activeMaskedBw.Active && _activeMaskedBw.Intensity > 0.005f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyMaskedBwPass(src, dst, in _activeMaskedBw));
            }

            // 2. Фоновый или фокусный SpaceWarp под цветными эффектами
            if (_worldWarpIntensity > 0.01f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplySpaceWarpPass(
                    source: src,
                    destination: dst,
                    worldCenter: _worldWarpCenter,
                    vortexPower: _worldWarpIntensity * _worldWarpPowerScale,
                    maxRadius: _worldWarpMaxRadius,
                    chromaStrength: _worldWarpChroma
                ));
            }
            else if (_focusWarpIntensity > 0.01f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplySpaceWarpPass(
                    source: src,
                    destination: dst,
                    worldCenter: _focusWarpCenter,
                    vortexPower: _focusWarpIntensity * _focusWarpPowerScale,
                    maxRadius: _focusWarpMaxRadius,
                    chromaStrength: _focusWarpChroma
                ));
            }

            // 3. Цветные слои поверх обесцвеченного/скрученного мира
            float padX = (currentSource.Width - Main.screenWidth) * 0.5f;
            float padY = (currentSource.Height - Main.screenHeight) * 0.5f;
            Matrix targetTransform = Main.GameViewMatrix.TransformationMatrix * Matrix.CreateTranslation(padX, padY, 0f);
            Matrix screenOffset = Matrix.CreateTranslation(padX, padY, 0f);

            gd.SetRenderTarget(currentSource);

            for (int i = 0; i < ScenePasses.Count; i++)
            {
                if (ScenePasses[i].IsActive)
                    ScenePasses[i].DrawColoredOverWorld(sb, targetTransform, screenOffset, currentSource.Width, currentSource.Height);
            }

            if (Cracks.Count > 0)
                DrawScorchCracksWithTransform(sb, targetTransform);

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, targetTransform);
            ParticleSystem.DrawAll(sb);
            sb.End();

            // 4. Центральная сингулярность поверх взрыва
            if (_worldWarpIntensity > _coreWarpThreshold)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplySpaceWarpPass(
                    source: src,
                    destination: dst,
                    worldCenter: _worldWarpCenter,
                    vortexPower: _worldWarpIntensity * _coreWarpPowerScale,
                    maxRadius: _coreWarpMaxRadius,
                    chromaStrength: 0.0f
                ));
            }

            // 5a. Радиальная линза / обратный фишай (FisheyeWarp.fxb)
            float effectiveFisheye = rubyAccentStretch > 0f ? 0f : _fisheyeIntensity;
            Vector2 effectiveFisheyeCenter = _fisheyeWorldCenter;
            float effectiveFisheyeRadius = _fisheyeRadius;

            if (_nineLivesActive.Active && MathF.Abs(_nineLivesActive.ReverseFisheyeStrength) > MathF.Abs(effectiveFisheye))
            {
                effectiveFisheye = _nineLivesActive.ReverseFisheyeStrength;
                effectiveFisheyeCenter = _nineLivesActive.PlayerWorldCenter;
                effectiveFisheyeRadius = 1.05f;
            }

            if (MathF.Abs(effectiveFisheye) > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyFisheyePass(
                    source: src,
                    destination: dst,
                    worldCenter: effectiveFisheyeCenter,
                    strength: effectiveFisheye,
                    radius: effectiveFisheyeRadius
                ));
            }

            // 5b. Туннельное растяжение краёв (EdgeDepthWarp.fxb)
            if (_edgeDepthIntensity > 0.004f && rubyAccentStretch <= 0f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyEdgeDepthPass(
                    source: src,
                    destination: dst,
                    worldCenter: _edgeDepthWorldCenter,
                    strength: _edgeDepthIntensity,
                    radius: _edgeDepthRadius
                ));
            }

            // 5b-2. Наклон экрана и полукруглый космический смерч (ScreenTiltVortex.fxb)
            if (_tiltVortexIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyScreenTiltVortexPass(
                    source: src,
                    destination: dst,
                    intensity: _tiltVortexIntensity,
                    tiltAngleRad: _tiltVortexAngle,
                    arcBend: _tiltVortexArcBend,
                    swirlAngleRad: _tiltVortexSwirl,
                    zoom: _tiltVortexZoom,
                    chroma: _tiltVortexChroma
                ));
            }

            // 5c. s_EdgeRays — лучи от контуров до тумана
            if (_nineLivesActive.Active && _nineLivesActive.EdgeRaysIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyEdgeRaysPass(
                    source: src,
                    destination: dst,
                    worldCenter: _nineLivesActive.PlayerWorldCenter,
                    intensity: _nineLivesActive.EdgeRaysIntensity,
                    threshold: _nineLivesActive.EdgeRaysThreshold,
                    rayLength: _nineLivesActive.EdgeRaysLength,
                    rayColor: _nineLivesActive.EdgeRaysColor
                ));
            }

            // 5d. GlowDarks — углубление теней до тумана
            if (_nineLivesActive.Active && _nineLivesActive.GlowDarksIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyGlowDarksPass(
                    source: src,
                    destination: dst,
                    intensity: _nineLivesActive.GlowDarksIntensity,
                    threshold: _nineLivesActive.GlowDarksThreshold,
                    radius: _nineLivesActive.GlowDarksRadius,
                    darkTint: _nineLivesActive.GlowDarksTint
                ));
            }

            // 5e. AAA VolumetricBlackFog поверх сцены
            if (_activeVolumetricFog.Active && !_activeVolumetricFog.UnderMaskedBw && _activeVolumetricFog.Density > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyVolumetricBlackFogPass(
                    source: src,
                    destination: dst,
                    worldCenter: _activeVolumetricFog.WorldCenter,
                    density: _activeVolumetricFog.Density,
                    turbulence: _activeVolumetricFog.Turbulence,
                    clearRadius: _activeVolumetricFog.ClearRadius,
                    heartWaveRadius: _activeVolumetricFog.HeartWaveRadius,
                    heartWaveWidth: _activeVolumetricFog.HeartWaveWidth,
                    heartWaveGlow: _activeVolumetricFog.HeartWaveGlow,
                    darkColor: _activeVolumetricFog.DarkColor,
                    scatterColor: _activeVolumetricFog.ScatterColor
                ));
            }
            else if (_nineLivesActive.Active && _nineLivesActive.FogDensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyVolumetricBlackFogPass(
                    source: src,
                    destination: dst,
                    worldCenter: _nineLivesActive.PlayerWorldCenter,
                    density: _nineLivesActive.FogDensity,
                    turbulence: _nineLivesActive.FogTurbulence,
                    clearRadius: _nineLivesActive.FogClearRadius,
                    heartWaveRadius: _nineLivesActive.HeartWaveRadius,
                    heartWaveWidth: _nineLivesActive.HeartWaveWidth,
                    heartWaveGlow: _nineLivesActive.HeartWaveGlow,
                    darkColor: _nineLivesActive.FogDarkColor,
                    scatterColor: _nineLivesActive.FogScatterColor
                ));
            }

            if (_rubyBlurTicks > 0)
            {
                float impulse = _rubyBlurTicks / 15f;
                Vector2 velocity = Main.LocalPlayer.velocity * Main.GameViewMatrix.Zoom /
                    new Vector2(Main.screenWidth, Main.screenHeight);
                TryRunPass((src, dst) => EffectDrawing.ApplyMotionBlurPass(
                    source: src, destination: dst, worldCenter: _rubyOrigin,
                    velocityUV: Vector2.Clamp(velocity, new Vector2(-0.022f), new Vector2(0.022f)),
                    motionStrength: 0.17f * impulse, radialStrength: 0.105f * impulse,
                    clearWorldCenter: _rubyOrigin, clearRadius: 0.055f));
            }
            else if (mina is not null && mina.TryGetRecallBlur(out Vector2 recallOrigin, out float recallStrength))
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyMotionBlurPass(
                    source: src, destination: dst, worldCenter: recallOrigin,
                    velocityUV: Vector2.Zero, motionStrength: 0f, radialStrength: recallStrength,
                    clearWorldCenter: recallOrigin, clearRadius: 0.055f));
            }

            // 5f. MotionBlur
            if (_nineLivesActive.Active
                && (_nineLivesActive.MotionBlurStrength > 0.004f || _nineLivesActive.RadialBlurStrength > 0.004f))
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyMotionBlurPass(
                    source: src,
                    destination: dst,
                    worldCenter: _nineLivesActive.PlayerWorldCenter,
                    velocityUV: _nineLivesActive.VelocityUv,
                    motionStrength: _nineLivesActive.MotionBlurStrength,
                    radialStrength: _nineLivesActive.RadialBlurStrength,
                    clearWorldCenter: _nineLivesActive.BlurClearRadius > 0.001f ? _nineLivesActive.BlurClearWorldCenter : null,
                    clearRadius: _nineLivesActive.BlurClearRadius
                ));
            }

            // 5g. BlackFlash
            if (_blackFlash.Active)
            {
                float progress = _blackFlash.Age / (float)_blackFlash.MaxAge;
                TryRunPass((src, dst) => EffectDrawing.ApplyBlackFlashPass(
                    source: src,
                    destination: dst,
                    worldCenter: _blackFlash.WorldCenter,
                    progress: progress,
                    intensity: _blackFlash.Intensity,
                    angle: _blackFlash.Angle
                ));
            }

            // 5h. Многоразовый оптический фликер (ScreenFlicker.fxb)
            if (_screenFlickerIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyScreenFlickerPass(
                    source: src,
                    destination: dst,
                    intensity: _screenFlickerIntensity,
                    frequencyHz: _screenFlickerFrequency,
                    exposureBoost: _screenFlickerExposure,
                    vignetteBias: _screenFlickerVignetteBias,
                    tint: _screenFlickerTint
                ));
            }

            // 6a. Виньетка слепой зоны и мягкая вспышка экрана
            if (_blindspotIntensity > 0.01f)
            {
                gd.SetRenderTarget(currentSource);
                DrawBlindspotVignette(sb, currentSource.Width, currentSource.Height);
            }

            float flashEnv = GetSoftFlashEnvelope();
            if (flashEnv > 0.001f)
            {
                float alpha = _softFlashPeakAlpha * flashEnv;
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Texture2D bloom = EffectDrawing.SoftBloomCircle;

                gd.SetRenderTarget(currentSource);
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone
                );

                sb.Draw(
                    pixel,
                    new Rectangle(0, 0, currentSource.Width, currentSource.Height),
                    EffectDrawing.Emission(_softFlashColor, alpha * 0.65f)
                );

                Vector2 canvasCenter = new(currentSource.Width * 0.5f, currentSource.Height * 0.5f);
                float maxDim = Math.Max(currentSource.Width, currentSource.Height) * 1.25f;
                sb.Draw(
                    bloom,
                    canvasCenter,
                    null,
                    EffectDrawing.Emission(_softFlashColor, alpha * 0.75f),
                    0f,
                    bloom.Size() * 0.5f,
                    maxDim / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                sb.End();
            }

            // 6b. PixelSort ПОВЕРХ всего
            float effectiveSortIntensity = _pixelSortIntensity;
            Vector2 effectiveSortCenter = _pixelSortWorldCenter;
            float effectiveSortAngle = _pixelSortAngle;
            float effectiveSortThreshold = _pixelSortThreshold;
            float effectiveSortStreak = _pixelSortStreak;

            if (_nineLivesActive.Active && _nineLivesActive.PixelSortIntensity > effectiveSortIntensity)
            {
                effectiveSortIntensity = _nineLivesActive.PixelSortIntensity;
                effectiveSortCenter = _nineLivesActive.PlayerWorldCenter;
                effectiveSortAngle = _nineLivesActive.PixelSortAngle;
                effectiveSortThreshold = _nineLivesActive.PixelSortThresholdLow;
                effectiveSortStreak = _nineLivesActive.PixelSortStreak;
            }

            if (effectiveSortIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyPixelSortPass(
                    source: src,
                    destination: dst,
                    worldCenter: effectiveSortCenter,
                    intensity: effectiveSortIntensity,
                    angle: effectiveSortAngle,
                    threshold: effectiveSortThreshold,
                    streakLength: effectiveSortStreak
                ));
            }

            // 6c. Жёсткий ЧБ ПОВЕРХ тумана и PixelSort
            if (_nuclearBwIntensity > 0.004f)
            {
                TryRunPass((src, dst) => EffectDrawing.ApplyNuclearBwPass(
                    source: src,
                    destination: dst,
                    worldCenter: _nuclearBwCenter,
                    intensity: _nuclearBwIntensity,
                    contrast: _nuclearBwContrast,
                    flashBoost: _nuclearBwFlashBoost,
                    invert: _nuclearBwInvert
                ));
            }

            if (_pureInvertTicks > 0)
            {
                gd.SetRenderTarget(currentSource);
                sb.Begin(SpriteSortMode.Immediate, InvertScreenBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, currentSource.Width, currentSource.Height), Color.White);
                sb.End();
            }

            // 6d-0. Многоразовый устойчивый дуотон (например, RED+BLACK -> инверсия -> BLACK+WHITE -> обычный цветокор!)
            if (_sustainedDuotoneIntensity > 0.004f)
            {
                if (TryRunPass((src, dst) => EffectDrawing.ApplyScreenDuotonePass(
                    src, dst, _sustainedDuotoneBg, _sustainedDuotoneFg, _sustainedDuotoneIntensity,
                    shadowFloor: _sustainedDuotoneFloor, highlightCeil: _sustainedDuotoneCeil, edgeAccent: _sustainedDuotoneEdge)))
                {
                    refugeCrop = Rectangle.Empty;
                }
            }

            // 6d. Многоразовый резкий дуотон-фликер (ЧБ, BLACK+RED и др. через чистый ScreenDuotone.fxb)
            if (_bwFlickerTicks > 0)
            {
                int age = Math.Max(0, _bwFlickerDuration - _bwFlickerTicks);
                int period = Math.Max(2, _bwFlickerPulsePeriod);
                int phase = age % period;
                float weight = period == 2
                    ? (phase == 1 ? 0.99f : 0.0f) // Ультра-быстрый 1-тиковый фликер (ЧБ / ОБЫЧНЫЙ)!
                    : period <= 4
                        ? (phase < 2 ? 0.98f : 0.0f) // Резкое 2-тиковое мигание (2 ON / 2 OFF)!
                        : phase switch
                        {
                            0 or 1 or 2 => 0.96f,
                            3 => 0.45f,
                            _ => 0.0f
                        };

                if (weight > 0.01f)
                {
                    float floor = Math.Clamp(_bwFlickerThreshold + 0.06f, 0.14f, 0.40f);
                    float ceil = Math.Clamp(floor + 0.42f, 0.52f, 0.86f);
                    if (TryRunPass((src, dst) => EffectDrawing.ApplyScreenDuotonePass(
                        src, dst, _bwFlickerBg, _bwFlickerFg, weight,
                        shadowFloor: floor, highlightCeil: ceil, edgeAccent: 0.44f)))
                    {
                        refugeCrop = Rectangle.Empty;
                    }
                }
            }

            // 6e. Дуотон-импакт Мины
            if (_minaPulseTicks > 0)
            {
                int age = (_minaShatter ? RubyFlashTicks : 14) - _minaPulseTicks;
                Color deepCrimson = new(198, 10, 34);
                Color brightCrimson = new(242, 22, 54);
                Color bg, fg;
                float weight, floor, ceil;

                if (_minaShatter)
                {
                    weight = (age % 6) switch { 0 or 1 or 2 => 0.94f, 3 => 0.48f, _ => 0f };
                    if (_minaMonochromeShatter)
                    {
                        bg = Color.Black;
                        fg = Color.White;
                        floor = 0.24f;
                        ceil = 0.68f;
                    }
                    else
                    {
                        bool invertedBeat = age / 6 == 1;
                        bg = invertedBeat ? new Color(246, 240, 244) : Color.Black;
                        fg = invertedBeat ? deepCrimson : brightCrimson;
                        floor = 0.24f;
                        ceil = 0.66f;
                    }
                }
                else
                {
                    bool hot = age < 4;
                    weight = hot ? 0.72f : (age % 5 < 3 ? 0.84f : 0.28f);
                    bg = hot ? deepCrimson : Color.Black;
                    fg = hot ? Color.White : brightCrimson;
                    floor = hot ? 0.28f : 0.24f;
                    ceil = hot ? 0.74f : 0.68f;
                }

                if (weight > 0.01f &&
                    TryRunPass((src, dst) => EffectDrawing.ApplyScreenDuotonePass(
                        src, dst, bg, fg, weight,
                        shadowFloor: floor, highlightCeil: ceil, edgeAccent: 0.36f)) &&
                    _minaMonochromeShatter)
                {
                    refugeCrop = Rectangle.Empty;
                }
            }

            if (rubyAccentStretch > 0f)
            {
                if (TryRunPass((src, dst) => EffectDrawing.ApplyScreenDuotonePass(
                    src, dst, Color.Black, Color.White, 1.0f,
                    shadowFloor: 0.20f, highlightCeil: 0.64f, edgeAccent: 0.38f)))
                {
                    refugeCrop = Rectangle.Empty;
                    TryRunPass((src, dst) => EffectDrawing.ApplyEdgeDepthPass(src, dst,
                        Main.LocalPlayer.Center, rubyAccentStretch, radius: 0.78f));
                }
            }

            // 7. Финальный вывод на экран
            gd.SetRenderTarget(finalTexture);
            gd.Clear(clearColor);
            sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            int outW = finalTexture?.Width ?? gd.PresentationParameters.BackBufferWidth;
            int outH = finalTexture?.Height ?? gd.PresentationParameters.BackBufferHeight;
            sb.Draw(currentSource, new Rectangle(0, 0, outW, outH), Color.White);
            sb.End();

            if (mina is not null)
            {
                Matrix outputScale = Matrix.CreateScale(outW / (float)currentSource.Width, outH / (float)currentSource.Height, 1f);
                Vector2 scale = new(outputScale.M11, outputScale.M22);
                mina.DrawBattleGuides(sb, refugeCrop, targetTransform * outputScale, outputScale,
                    new Vector2(padX, padY) * scale, new Vector2(Main.screenWidth, Main.screenHeight) * scale);
            }
        }

        private static void DrawBlindspotVignette(SpriteBatch sb, int canvasWidth, int canvasHeight)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 center = new(canvasWidth * 0.5f, canvasHeight * 0.5f);
            float maxDim = Math.Max(canvasWidth, canvasHeight) * 1.35f;

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);

            sb.Draw(
                pixel,
                new Rectangle(0, 0, canvasWidth, canvasHeight),
                Color.Black * (_blindspotIntensity * 0.34f)
            );

            sb.Draw(
                bloom,
                center,
                null,
                EffectDrawing.Surface(new Color(8, 0, 2), _blindspotIntensity * 0.45f),
                0f,
                bloom.Size() * 0.5f,
                maxDim / bloom.Width,
                SpriteEffects.None,
                0f
            );

            sb.End();
        }

        #endregion

        #region ScorchCracks Helpers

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

        private static float Hash01(float n)
        {
            float x = MathF.Sin(n * 127.1f) * 43758.5453f;
            return x - MathF.Floor(x);
        }

        #endregion
    }
}

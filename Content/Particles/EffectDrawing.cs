#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Perks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static helluvia01.Content.Particles.EffectDrawing.GlowPresets;

namespace helluvia01.Content.Particles;

// Both materials use a premultiplied texture in Terraria's AlphaBlend batch.
public static class EffectDrawing
{
    public static class GlowPresets
    {
        // 1. SolarisExecutioner — раскалённое золото + глубокий солнечный янтарь
        public static readonly GlowStyleProfile SolarisBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 205, 70),
            SecondaryColor: new Color(255, 110, 18),
            Intensity: 1.25f,
            Spread: 0.30f,
            BloomOpacity: 0.48f,
            HaloRadiusMult: 1.25f,
            CenterBias: 0.15f,
            PulseSpeed: 5.5f,
            PulseAmplitude: 0.12f,
            TightContour: true
        );

        public static readonly GlowStyleProfile SolarisRift = new(
            ShaderKey: "helluvia01:SolarRiftShader",
            PrimaryColor: new Color(255, 200, 56),
            SecondaryColor: new Color(255, 92, 10),
            Intensity: 1.75f,
            Spread: 0.75f
        );

        // 2. CrimsonAvenger — кровавый багрянец + тёмно-вишнёвый ореол
        public static readonly GlowStyleProfile CrimsonBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(235, 35, 55),
            SecondaryColor: new Color(130, 10, 25),
            Intensity: 1.15f,
            Spread: 0.35f,
            BloomOpacity: 0.45f,
            HaloRadiusMult: 1.20f,
            CenterBias: 0.15f,
            PulseSpeed: 4.0f,
            PulseAmplitude: 0.10f,
            TightContour: true
        );

        // 3. SakuraKatana — нежно-розовый цвет сакуры + сиреневый отблеск
        public static readonly GlowStyleProfile SakuraBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(245, 145, 220),
            SecondaryColor: new Color(175, 95, 235),
            Intensity: 1.05f,
            Spread: 0.32f,
            BloomOpacity: 0.42f,
            HaloRadiusMult: 1.15f,
            CenterBias: 0.15f,
            PulseSpeed: 3.2f,
            PulseAmplitude: 0.08f,
            TightContour: true
        );

        // 4. SolarisExecutioner — полумесяц 4-го удара и звёздные взрывы
        public static readonly GlowStyleProfile SolarisCrescent = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 195, 55),
            SecondaryColor: new Color(255, 95, 12),
            Intensity: 1.18f,
            Spread: 0.50f
        );

        // 5. Cataclysmic — огненный луч в духе Moon Lord и ядро взрыва
        public static readonly GlowStyleProfile CataclysmicBeam = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 130, 28),
            SecondaryColor: new Color(235, 35, 10),
            Intensity: 2.45f,
            Spread: 0.42f,
            BloomOpacity: 0.55f,
            HaloRadiusMult: 1.55f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.65f,
            CoreOpacity: 1.0f,
            PulseSpeed: 36f,
            PulseAmplitude: 0.28f,
            WorldLight: new Vector3(1.25f, 0.45f, 0.12f)
        );

        // 6. Chrono — бирюзовая энергия времени и пространственные разломы
        public static readonly GlowStyleProfile ChronoStasis = new(
            ShaderKey: null,
            PrimaryColor: new Color(80, 245, 225),
            SecondaryColor: new Color(25, 110, 235),
            Intensity: 1.40f,
            Spread: 0.45f,
            BloomOpacity: 0.55f,
            HaloRadiusMult: 1.50f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.72f,
            CoreOpacity: 1.0f,
            PulseSpeed: 24f,
            PulseAmplitude: 0.10f,
            WorldLight: new Vector3(0.25f, 1.05f, 0.95f)
        );

        // 7. Voidborn — глубокий ультрафиолет, пурпурная плазма и белое разрывное ядро
        public static readonly GlowStyleProfile VoidEclipse = new(
            ShaderKey: null,
            PrimaryColor: new Color(185, 75, 255),
            SecondaryColor: new Color(65, 15, 135),
            Intensity: 1.45f,
            Spread: 0.50f,
            BloomOpacity: 0.60f,
            HaloRadiusMult: 1.60f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.78f,
            CoreOpacity: 1.0f,
            PulseSpeed: 18f,
            PulseAmplitude: 0.12f,
            WorldLight: new Vector3(0.65f, 0.20f, 1.15f)
        );
        public static readonly GlowStyleProfile BloodCenser = new(
            ShaderKey: null,
            PrimaryColor: new Color(245, 28, 60),
            SecondaryColor: new Color(135, 8, 24),
            Intensity: 1.35f,
            Spread: 0.42f,
            BloomOpacity: 0.58f,
            HaloRadiusMult: 1.35f,
            CenterBias: 0.10f,
            CoreWhiteness: 0.45f,
            CoreOpacity: 0.85f,
            PulseSpeed: 9.5f,
            PulseAmplitude: 0.18f,
            WorldLight: new Vector3(1.05f, 0.12f, 0.24f),
            TightContour: true,
            BloomAnchor: new Vector2(0.5f, 0.58f) // Фокус свечения точно на резервуаре крови в центре кадила
        );
    }
    public sealed record HeatArcProfile(
        float ForwardOffset = 10f,          // Смещение фронта жара перед лезвием (в базовых пикселях до arcScale)
        float ShockwaveThickness = 11f,     // Толщина горячей воздушной кромки
        float ShockwaveIntensity = 0.55f,   // Яркость ударной волны сжатого воздуха
        int PlumeCount = 9,                 // Количество восходящих струй марева вдоль дуги
        float PlumeHeight = 28f,            // Высота подъёма струй горячего пара/марева
        float PlumeOpacity = 0.24f,         // Непрозрачность марева (низкая, чтобы выглядело как полупрозрачный пар)
        Color? HeatTint = null,             // Цвет сжатого перегретого воздуха
        Color? VaporTint = null             // Цвет марева/пара
    );

    public sealed record GlowStyleProfile(
        string? ShaderKey = null,               // null = SoftBloomCircle, иначе ключ HLSL-шейдера
        Color PrimaryColor = default,           // Основной цвет свечения
        Color SecondaryColor = default,         // Цвет внешнего мягкого ореола
        float Intensity = 1.15f,                // Общий множитель яркости
        float Spread = 0.45f,                   // Ширина контурного ореола
        float BloomOpacity = 0.40f,             // Прозрачность фонового круглого блума (0 = без фонового круга)
        float HaloRadiusMult = 1.35f,           // Диаметр фонового круглого блума относительно размера объекта
        float CenterBias = 0.45f,               // Сдвиг центра блума: 0 = геометрический центр спрайта, 1 = точка origin (рукоять)
        float CoreWhiteness = 0.38f,            // Насколько сильно ядро уходит в белый (0..1)
        float CoreOpacity = 0.92f,              // Яркость центрального ядра
        float PulseSpeed = 0f,                  // Скорость пульсации
        float PulseAmplitude = 0.12f,           // Амплитуда пульсации
        Vector3? WorldLight = null,             // Цвет динамического света Terraria (null = не светить в мир)
        bool TightContour = false,     
        Vector2? BloomAnchor = null // Нормализованная точка (0..1, 0..1) на текстуре для центра круглого блума; null = авто          // true = плотный контур без растяжения от рукояти (для пиксельного оружия)
    );

    public sealed record SwingTrailProfile(
        Color OuterColor,
        Color MidColor,
        Color CoreColor,
        float InnerRadiusRatio = 0.26f, // Шире захват вдоль клинка
        float OuterRadiusRatio = 1.04f,
        float ArcLengthRadians = 3.10f, // Более длинная дуга по умолчанию
        float Opacity = 0.95f,
        string? NoiseTexture = null
    );
    public static readonly SwingTrailProfile JudasShadowSwing = new(
        OuterColor: new Color(18, 2, 6),      // Угольно-чёрный с бордовым отливом
        MidColor: new Color(145, 12, 30),     // Глубокий тёмно-бордовый
        CoreColor: new Color(245, 38, 68),    // Острая алая кромка
        InnerRadiusRatio: 0.22f,
        OuterRadiusRatio: 1.08f,
        ArcLengthRadians: 2.85f,
        Opacity: 0.92f
    );

    public sealed record SilkSteelTrailProfile(
        Color OuterInkColor,
        Color MidSteelColor,
        Color CoreEdgeColor,
        float InnerRadiusRatio = 0.22f,
        float OuterRadiusRatio = 1.18f,
        float ArcLengthRadians = 4.1f,
        float FlowSpeed = 1.35f,
        float InkTurbulence = 0.78f,
        float SilkThreadDensity = 28f,
        float EdgeSharpness = 5.8f,
        float Opacity = 0.95f
    );
    private struct SlashBloodStreak
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Length;
        public float Thickness;
        public int Age;
        public int MaxAge;
    }
    public readonly record struct OccultSealProfile(
        float Foreshorten,
        float FlashIntensity,
        float FlashScaleMult,
        float RingThickness,
        float PentagramThickness)
    {
        public static OccultSealProfile Default => new(
            Foreshorten: 0.44f,
            FlashIntensity: 1.0f,
            FlashScaleMult: 2.3f,
            RingThickness: 3.0f,
            PentagramThickness: 3.0f
        );

        public static OccultSealProfile JudasShot => new(
            Foreshorten: 0.44f,
            FlashIntensity: 1.45f,
            FlashScaleMult: 2.8f,
            RingThickness: 3.2f,
            PentagramThickness: 3.2f
        );
    }

    /// <summary>
    /// Профиль геометрии и нестабильного света для святого меча в форме латинского креста.
    /// Все 4 окончания (клинок, обе ветви гарды и рукоять) строятся как протяжённые иглы.
    /// </summary>
    public readonly record struct HolyCrossLightProfile(
        float BladeLength = 216f,
        float GuardHalfLength = 60f,
        float PommelLength = 40f,
        float BladeThickness = 30f,
        float GuardThickness = 19f,
        float PommelThickness = 16f,
        float HubRaysDiameter = 112f,
        float TaperPower = 0.68f,
        float Instability = 0.72f,
        float PulseSpeed = 8.5f,
        Color? OuterColor = null,
        Color? InnerColor = null,
        Color? CoreColor = null,
        Color? ContrastAuraColor = null
    );

    public readonly record struct OccultRingTier(
        float RadiusPx,
        float DepthParallax,
        float RotationSpeed,
        int PerimeterGlyphCount,
        float GlyphScale,
        float RadialRaysDiameter,
        float RadialRaysIntensity,
        bool IncludePentagram,
        float MinAlpha,
        float MaxAlpha,
        Color DarkColor,
        Color PrimaryColor,
        Color CoreColor
    );
    private static readonly List<SlashBloodStreak> _slashBlood = new(160);
    private static uint _lastBloodUpdateFrame;
    private static uint _lastBloodSpawnFrame;
    private static float _prevBloodArcAngle;
    private static Vector2 _prevBloodPivot;
    private static bool _sumiInkBleedChecked;
    private static bool _silkSteelLoadFailed;
    private static bool _demonicSealShaderChecked;

    private static readonly string[] OccultGlyphPaths =
    {
        "helluvia01/Content/Assets/PerkEffects/glyph_0",
        "helluvia01/Content/Assets/PerkEffects/glyph_1",
        "helluvia01/Content/Assets/PerkEffects/glyph_2",
        "helluvia01/Content/Assets/PerkEffects/glyph_3"
    };



    private static readonly Dictionary<string, Asset<Texture2D>> textures = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Effect?> _shaders = new(StringComparer.OrdinalIgnoreCase);
    public static Effect? SpaceWarpShader => GetShader("helluvia01/Content/Effects/LonginusSpaceWarp");
    public static Effect? DesaturateShader => GetShader("helluvia01/Content/Effects/GraveyardDesaturate");
    public static Effect? UniverseCollapseShader => GetShader("helluvia01/Content/Effects/UniverseCollapse");
    public static Effect? CrimsonLightningShader => GetShader("helluvia01/Content/Effects/CrimsonLightning");
    public static Effect? AccretionVortexShader => GetShader("helluvia01/Content/Effects/AccretionVortex");
    public static Effect? CrimsonPulseBlurShader => GetShader("helluvia01/Content/Effects/CrimsonPulseBlur");
    public static Effect? ScrollRibbonShader => GetShader("helluvia01/Content/Effects/ScrollRibbon");
    public static Effect? ErosionDissolveShader => GetShader("helluvia01/Content/Effects/ErosionDissolve");
    public static Effect? AbyssWindowShader => GetShader("helluvia01/Content/Effects/AbyssWindow");
    public static Effect? VolumetricRaysShader => GetShader("helluvia01/Content/Effects/VolumetricRays");
    public static Effect? UnstableHolyLightShader => GetShader("helluvia01/Content/Effects/UnstableHolyLight");
    public static Effect? GlowDarksShader => GetShader("helluvia01/Content/Effects/GlowDarks");
    public static Effect? EdgeRaysShader => GetShader("helluvia01/Content/Effects/EdgeRays");
    public static Effect? MotionBlurShader => GetShader("helluvia01/Content/Effects/MotionBlur");
    public static Effect? VolumetricBlackFogShader => GetShader("helluvia01/Content/Effects/VolumetricBlackFog");

    private static Effect? _seraphicRiftShader;
    public static Effect? FisheyeShader => GetShader("helluvia01/Content/Effects/FisheyeWarp");
    private static Asset<Effect>? _swingTrailShader;
    private static Effect? _silkSteelShader;
    private static Effect? _sumiInkBleedShader;
    private static Effect? _demonicSealShader;


    


    
    private static Texture2D? _cursedHexSeal;
    private static Texture2D? _sumiInkBlot;
    private static Texture2D? _calligraphyEnsoRing;
    private static Texture2D? _softBloomCircle;
    private static Texture2D? _softBeamRibbon;
    private static Texture2D? _softVortexSwirl;
    private static Texture2D? _softDiamondShard;
    private static Texture2D? _softShockwaveRing;
    private static Texture2D? _softSharpDiamond;
    private static Texture2D? _seraphicRuneRing;
    private static Texture2D? _pointedStarRay;
    private static Texture2D? _demonicRuneRing;
    public static Texture2D DemonicRuneRing => _demonicRuneRing ??= CreateDemonicRuneRingTexture(512);
    public static Texture2D SumiInkBlot => _sumiInkBlot ??= CreateSumiInkBlotTexture(256);
    public static Texture2D CalligraphyEnsoRing => _calligraphyEnsoRing ??= CreateCalligraphyEnsoTexture(320);
    public static Texture2D CursedHexSeal => _cursedHexSeal ??= CreateCursedHexSealTexture(320);
    private static VertexPositionColorTexture[] _ribbonVertices = new VertexPositionColorTexture[256];



       




private static readonly VertexPositionColorTexture[] _swingVertices = new VertexPositionColorTexture[128];
private static VertexPositionColorTexture[] _silkSteelVertices = new VertexPositionColorTexture[128];


    internal static Asset<Texture2D> Texture(string path)
    {
        if (!textures.TryGetValue(path, out var asset))
        {
            asset = ModContent.Request<Texture2D>(path);
            textures.Add(path, asset);
        }
        return asset;
    }

   internal static void Clear()
{
    var toDispose = new List<IDisposable>(16);

    static void Take<T>(ref T? resource, List<IDisposable> list) where T : class, IDisposable
    {
        if (resource != null)
        {
            list.Add(resource);
            resource = null;
        }
    }

    Take(ref _softBloomCircle, toDispose);
    Take(ref _softBeamRibbon, toDispose);
    Take(ref _softVortexSwirl, toDispose);
    Take(ref _softDiamondShard, toDispose);
    Take(ref _softSharpDiamond, toDispose);
    Take(ref _seraphicRuneRing, toDispose);
    Take(ref _pointedStarRay, toDispose);
    Take(ref _softShockwaveRing, toDispose);
    Take(ref _demonicRuneRing, toDispose);
    Take(ref _sumiInkBlot, toDispose);
    Take(ref _calligraphyEnsoRing, toDispose);
    Take(ref _whipFanEffect, toDispose);
    Take(ref _seraphicRiftShader, toDispose);
    Take(ref _silkSteelShader, toDispose);
    Take(ref _sumiInkBleedShader, toDispose);
    Take(ref _sapphireRayBurst, toDispose);
    Take(ref _sapphireRingRayBurst, toDispose);
    Take(ref _blackFlashShader, toDispose); 
    Take(ref _elongatedNeedleRay, toDispose);


     
    foreach (Effect? fx in _shaders.Values)
    {
        if (fx != null)
            toDispose.Add(fx);
    }

    textures.Clear();
    _shaders.Clear();
    _slashBlood.Clear();
    _whipPentagrams.Clear();
    _parallaxNeedles.Clear();
    _holeLasers.Clear();
    _blackFlashChecked = false;

    _swingTrailShader = null;
    _angelicGlyphs = null;
    _pentagramTrueOrigin = null;
    _silkSteelLoadFailed = false;
    _sumiInkBleedChecked = false;
    

    if (toDispose.Count == 0 || Main.dedServ)
        return;

    Main.QueueMainThreadAction(() =>
    {
        for (int i = 0; i < toDispose.Count; i++)
        {
            try
            {
                if (toDispose[i] is not GraphicsResource { IsDisposed: true })
                    toDispose[i].Dispose();
            }
            catch
            {
                // Защита на случай, если GraphicsDevice уже освобождён при закрытии игры
            }
        }
    });
}

    internal static Color Surface(Color straight, float opacity) =>
        Color.FromNonPremultiplied(straight.R, straight.G, straight.B, straight.A) * Math.Clamp(opacity, 0f, 1f);

    internal static Color Emission(Color straight, float intensity)
    {
        Color color = Surface(straight, intensity);
        color.A = 0;
        return color;
    }


    /// <summary>
    /// Генерирует широкое кольцо с процедурными ангельскими рунами/глифами и радиальными метками.
    /// </summary>
    public static Texture2D SeraphicRuneRing
    {
        get
        {
            if (_seraphicRuneRing != null && !_seraphicRuneRing.IsDisposed)
                return _seraphicRuneRing;

            const int size = 512;
            _seraphicRuneRing = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            const int glyphCount = 24;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    // Строго оставляем только полосу кольца (0.66..0.98) с прозрачным центром
                    if (r < 0.66f || r > 0.98f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    // Тонкие чёткие обода кольца (только линии, без заполнения)
                    float outerRim = MathF.Exp(-MathF.Pow((r - 0.955f) / 0.008f, 2f)) * 0.95f;
                    float innerRim = MathF.Exp(-MathF.Pow((r - 0.685f) / 0.008f, 2f)) * 0.90f;

                    float angle = MathF.Atan2(dy, dx); // -Pi..Pi
                    float normAngle = (angle + MathHelper.Pi) / MathHelper.TwoPi; // 0..1

                    // Тонкие радиальные перекладины-разделители между рунами
                    float sectorFloat = normAngle * glyphCount;
                    int sectorIdx = Math.Clamp((int)sectorFloat, 0, glyphCount - 1);
                    float sectorFrac = sectorFloat - sectorIdx; // 0..1 внутри ячейки

                    float divider = 0f;
                    if (r >= 0.685f && r <= 0.955f)
                    {
                        float distToBorder = Math.Min(sectorFrac, 1f - sectorFrac);
                        divider = MathF.Exp(-MathF.Pow(distToBorder / 0.025f, 2f)) * 0.45f;
                    }

                    // Руна внутри центральной зоны ячейки (r от 0.72 до 0.92, sectorFrac от 0.18 до 0.82)
                    float runeVal = 0f;
                    if (r >= 0.725f && r <= 0.915f && sectorFrac >= 0.18f && sectorFrac <= 0.82f)
                    {
                        float u = ((sectorFrac - 0.18f) / 0.64f) * 2f - 1f; // -1..1
                        float v = ((r - 0.725f) / 0.190f) * 2f - 1f;       // -1..1

                        int pattern = (sectorIdx * 5 + 1) % 6;

                        float strokeV = MathF.Exp(-MathF.Pow(u / 0.13f, 2f)) *
                                        (MathF.Abs(v) <= 0.82f ? 1f : 0f);

                        float strokeH = MathF.Exp(-MathF.Pow(v / 0.13f, 2f)) *
                                        (MathF.Abs(u) <= 0.72f ? 1f : 0f);

                        float strokeD1 = MathF.Exp(-MathF.Pow((u - v * 0.7f) / 0.13f, 2f)) *
                                         (MathF.Abs(v) <= 0.75f && MathF.Abs(u) <= 0.75f ? 1f : 0f);

                        float strokeD2 = MathF.Exp(-MathF.Pow((u + v * 0.7f) / 0.13f, 2f)) *
                                         (MathF.Abs(v) <= 0.75f && MathF.Abs(u) <= 0.75f ? 1f : 0f);

                        float circleGlyph = MathF.Exp(-MathF.Pow((MathF.Sqrt(u * u + v * v) - 0.48f) / 0.12f, 2f));

                        runeVal = pattern switch
                        {
                            0 => Math.Max(strokeV, strokeD1),
                            1 => Math.Max(strokeV, Math.Max(strokeH, strokeD2)),
                            2 => Math.Max(circleGlyph, strokeV * 0.85f),
                            3 => Math.Max(strokeD1, strokeD2),
                            4 => Math.Max(strokeV, Math.Max(strokeD1 * 0.85f, strokeH * 0.65f)),
                            _ => Math.Max(circleGlyph, strokeD2 * 0.85f)
                        };

                        // Мягкое затухание на самом краю символа, чтобы не было резкого обрыва
                        float fadeU = 1f - MathF.Pow(Math.Abs(u), 6f);
                        float fadeV = 1f - MathF.Pow(Math.Abs(v), 6f);
                        runeVal *= Math.Clamp(fadeU * fadeV, 0f, 1f);
                    }

                    // Плавное сглаживание внешнего и внутреннего края всей текстуры кольца
                    float edgeSmooth = Math.Clamp((r - 0.66f) / 0.03f, 0f, 1f) *
                                       Math.Clamp((0.98f - r) / 0.025f, 0f, 1f);

                    float combined = Math.Max(Math.Max(outerRim, innerRim), Math.Max(divider, runeVal));
                    float alphaVal = Math.Clamp(combined * edgeSmooth, 0f, 1f);

                    byte a = (byte)Math.Clamp(alphaVal * 255f, 0f, 255f);
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }

            _seraphicRuneRing.SetData(data);
            return _seraphicRuneRing;
        }
    }

     public static Texture2D? GetOccultGlyph(int index)
        {
            if (OccultGlyphPaths.Length == 0)
                return null;

            int normalized = ((index % OccultGlyphPaths.Length) + OccultGlyphPaths.Length) % OccultGlyphPaths.Length;
            for (int attempt = 0; attempt < OccultGlyphPaths.Length; attempt++)
            {
                string path = OccultGlyphPaths[(normalized + attempt) % OccultGlyphPaths.Length];
                if (ModContent.HasAsset(path))
                    return ModContent.Request<Texture2D>(path, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            }

            return null;
        }
    

    /// <summary>
    /// Генерирует полноценный звёздообразный луч с острыми сужениями по обоим концам (по длине)
    /// и заострённым профилем по толщине (вверх/вниз относительно оси).
    /// </summary>
    public static Texture2D PointedStarRay
    {
        get
        {
            if (_pointedStarRay != null && !_pointedStarRay.IsDisposed)
                return _pointedStarRay;

            const int width = 256;
            const int height = 128;
            _pointedStarRay = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float halfW = (width - 1) * 0.5f;
            float halfH = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                // ny: -1..1 вверх/вниз от центральной оси луча
                float ny = (y - halfH) / halfH;
                float absY = MathF.Abs(ny);

                for (int x = 0; x < width; x++)
                {
                    // nx: -1..1 слева направо вдоль длины луча (0 = центр звезды, +-1 = острые концы)
                    float nx = (x - halfW) / halfW;
                    float absX = MathF.Abs(nx);

                    if (absX >= 1f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    // Сужение толщины луча к обоим концам: в центре (absX=0) ширина 1.0, к концам (absX->1) сходит в острую иглу
                    float spineEnvelope = MathF.Pow(1f - absX, 1.45f);
                    if (spineEnvelope <= 0.002f || absY >= spineEnvelope)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    // Острый звёздообразный профиль по вертикали (вогнутые грани, как у 4-конечной звезды)
                    float crossRatio = absY / spineEnvelope;
                    float crossProfile = MathF.Pow(Math.Clamp(1f - crossRatio, 0f, 1f), 1.75f);

                    // Дополнительный продольный спад к остриям, чтобы концы были тонкие и заострённые
                    float tipPinch = 1f - MathF.Pow(absX, 2.2f) * 0.55f;

                    float intensity = Math.Clamp(crossProfile * tipPinch, 0f, 1f);
                    byte a = (byte)Math.Clamp(intensity * 255f, 0f, 255f);
                    data[y * width + x] = new Color(a, a, a, a);
                }
            }

            _pointedStarRay.SetData(data);
            return _pointedStarRay;
        }
    }

    public static Texture2D SoftSharpDiamond
    {
        get
        {
            if (_softSharpDiamond != null && !_softSharpDiamond.IsDisposed)
                return _softSharpDiamond;

            const int width = 256;
            const int height = 64;
            _softSharpDiamond = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float halfW = (width - 1) * 0.5f;
            float halfH = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float ny = MathF.Abs((y - halfH) / halfH); // 0 в центре .. 1 на краю
                for (int x = 0; x < width; x++)
                {
                    float nx = MathF.Abs((x - halfW) / halfW); // 0 в центре .. 1 на острых концах

                    // Вогнутый профиль ромба (Pow 0.72) даёт длинные игольчатые углы на концах
                    float maxHalfThick = MathF.Pow(Math.Clamp(1f - nx, 0f, 1f), 0.72f);
                    if (maxHalfThick <= 0.001f || ny >= maxHalfThick)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float distFromSpine = ny / maxHalfThick;
                    float radialFade = 1f - nx * nx;
                    float alpha = MathF.Exp(-distFromSpine * distFromSpine * 3.4f) * (1f - distFromSpine) * radialFade;

                    byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                    data[y * width + x] = new Color(a, a, a, a);
                }
            }

            _softSharpDiamond.SetData(data);
            return _softSharpDiamond;
        }
    }


    public static Texture2D SoftShockwaveRing
    {
        get
        {
            if (_softShockwaveRing != null && !_softShockwaveRing.IsDisposed)
                return _softShockwaveRing;

            const int size = 256;
            _softShockwaveRing = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    if (r >= 1f || r <= 0.52f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    // Пик яркости кольца на радиусе 0.84: резкий внешний фронт и мягкий внутренний шлейф
                    float dist = r > 0.84f
                        ? (r - 0.84f) / 0.16f
                        : (0.84f - r) / 0.32f;

                    float alpha = MathF.Pow(Math.Clamp(1f - dist, 0f, 1f), 1.85f);
                    byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }

            _softShockwaveRing.SetData(data);
            return _softShockwaveRing;
        }
    }



    public static Effect? SeraphicRiftShader
    {
        get
        {
            if (Main.dedServ)
                return null;

            if (_seraphicRiftShader != null && !_seraphicRiftShader.IsDisposed)
                return _seraphicRiftShader;

            if (ModContent.FileExists("helluvia01/Content/Effects/SeraphicRiftSlash.fxb"))
            {
                byte[] bytecode = ModContent.GetFileBytes("helluvia01/Content/Effects/SeraphicRiftSlash.fxb");
                _seraphicRiftShader = new Effect(Main.instance.GraphicsDevice, bytecode);
            }

            return _seraphicRiftShader;
        }
    }

    public static void DrawWithGlow(
        Texture2D baseTex,
        Texture2D? glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 scale,
        Color baseTint,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;

        // 1. Основной непрозрачный спрайт
        Main.EntitySpriteDraw(
            baseTex, screenPos, null,
            Surface(baseTint, opacity),
            rotation, origin, scale, effects, 0f);

        if (glowTex == null || finalIntensity <= 0.01f)
            return;

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        // 2. Рендер через HLSL-шейдер (если указан в профиле и загружен)
        if (!string.IsNullOrEmpty(style.ShaderKey) &&
            Terraria.Graphics.Shaders.GameShaders.Misc.TryGetValue(style.ShaderKey, out var shader))
        {
            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            Effect fx = shader.Shader;
            fx.Parameters["uColor"]?.SetValue(style.PrimaryColor.ToVector3());
            fx.Parameters["uSecondaryColor"]?.SetValue(secondary.ToVector3());
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uIntensity"]?.SetValue(finalIntensity);
            shader.Apply();

            Main.EntitySpriteDraw(
                glowTex, screenPos, null, Color.White,
                rotation, origin, scale, effects, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return;
        }

        // 3. Универсальный многослойный блум через SoftBloomCircle
        DrawProceduralGlow(
            glowTex, screenPos, origin, rotation, scale,
            style, opacity, effects, worldPosForLight);
    }

    public static Texture2D SoftBloomCircle
    {
        get
        {
            if (_softBloomCircle != null && !_softBloomCircle.IsDisposed)
                return _softBloomCircle;

            const int size = 256;
            _softBloomCircle = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;

                    if (r2 >= 1f)
                    {
                        data[y * size + x] = Color.Transparent;
                    }
                    else
                    {
                        float falloff = MathF.Exp(-r2 * 4.8f) * (1f - r2);
                        byte a = (byte)Math.Clamp(falloff * 255f, 0f, 255f);
                        data[y * size + x] = new Color(a, a, a, a);
                    }
                }
            }

            _softBloomCircle.SetData(data);
            return _softBloomCircle;
        }
    }

    public static void DrawProceduralGlow(
        Texture2D glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 baseScale,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;
        if (finalIntensity <= 0.01f)
            return;

        if (style.WorldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(finalIntensity, 1.8f));

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        // 1. Фоновый мягкий круглый блум (честное масштабирование без жёсткого потолка)
        if (style.BloomOpacity > 0.005f && style.HaloRadiusMult > 0.05f)
        {
            Texture2D bloom = SoftBloomCircle;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            Vector2 worldSize = glowTex.Size() * baseScale;

            // При TightContour центр ореола по умолчанию ближе к середине клинка, а не к рукояти
            float effectiveBias = style.TightContour ? Math.Min(style.CenterBias, 0.25f) : style.CenterBias;
            Vector2 targetPoint = style.BloomAnchor is Vector2 anchor
                ? glowTex.Size() * anchor
                : glowTex.Size() * 0.5f;

            Vector2 centerOffset = Vector2.Lerp(targetPoint - origin, Vector2.Zero, style.CenterBias) * baseScale;
            if ((effects & SpriteEffects.FlipVertically) != 0)
                centerOffset.Y = -centerOffset.Y;
            if ((effects & SpriteEffects.FlipHorizontally) != 0)
                centerOffset.X = -centerOffset.X;

            Vector2 bloomPos = screenPos + centerOffset.RotatedBy(rotation);


            float refSize = MathF.Sqrt(worldSize.X * worldSize.Y);
            float haloDiameter = refSize * (style.HaloRadiusMult + style.Spread * 0.35f);
            Vector2 outerScale = new(haloDiameter / bloom.Width, haloDiameter / bloom.Height);

            Main.EntitySpriteDraw(
                bloom, bloomPos, null,
                Emission(secondary, style.BloomOpacity * finalIntensity),
                rotation, bloomOrigin, outerScale, SpriteEffects.None, 0f);
        }

        // 2. Контурные слои по форме Glow-маски
        // В режиме TightContour не растягиваем пиксельный спрайт от рукояти и не раздуваем его при высоком Intensity
        if (style.Spread > 0.01f)
        {
            float outerMult = style.TightContour ? 0.06f : 0.28f;
            float innerMult = style.TightContour ? 0.025f : 0.12f;
            float contourIntensity = style.TightContour ? MathF.Sqrt(finalIntensity) : finalIntensity;

            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(secondary, 0.34f * contourIntensity),
                rotation, origin, baseScale * (1f + style.Spread * outerMult), effects, 0f);

            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(style.PrimaryColor, 0.52f * contourIntensity),
                rotation, origin, baseScale * (1f + style.Spread * innerMult), effects, 0f);
        }

        // 3. Раскалённое ядро
        if (style.CoreOpacity > 0.005f)
        {
            Color coreColor = Color.Lerp(style.PrimaryColor, Color.White, Math.Clamp(style.CoreWhiteness, 0f, 1f));
            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(coreColor, style.CoreOpacity * finalIntensity),
                rotation, origin, baseScale, effects, 0f);
        }
    }

    public static void DrawGlowOnly(
        Texture2D glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 scale,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;
        if (finalIntensity <= 0.01f)
            return;

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        if (style.WorldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(finalIntensity, 1.8f));

        if (!string.IsNullOrEmpty(style.ShaderKey) &&
            Terraria.Graphics.Shaders.GameShaders.Misc.TryGetValue(style.ShaderKey, out var shader))
        {
            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            Effect fx = shader.Shader;
            fx.Parameters["uColor"]?.SetValue(style.PrimaryColor.ToVector3());
            fx.Parameters["uSecondaryColor"]?.SetValue(secondary.ToVector3());
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uIntensity"]?.SetValue(finalIntensity);
            shader.Apply();

            Main.EntitySpriteDraw(
                glowTex, screenPos, null, Color.White,
                rotation, origin, scale, effects, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return;
        }

        DrawProceduralGlow(glowTex, screenPos, origin, rotation, scale, style, opacity, effects, worldPosForLight);
    }

    public static Texture2D SoftBeamRibbon
    {
        get
        {
            if (_softBeamRibbon != null && !_softBeamRibbon.IsDisposed)
                return _softBeamRibbon;

            const int width = 16;
            const int height = 128;
            _softBeamRibbon = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float halfY = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float dy = (y - halfY) / halfY;
                float d2 = dy * dy;
                float falloff = d2 >= 1f ? 0f : MathF.Exp(-d2 * 4.5f) * (1f - d2);
                byte a = (byte)Math.Clamp(falloff * 255f, 0f, 255f);
                Color rowColor = new Color(a, a, a, a);

                for (int x = 0; x < width; x++)
                    data[y * width + x] = rowColor;
            }

            _softBeamRibbon.SetData(data);
            return _softBeamRibbon;
        }
    }


    public static Texture2D SoftDiamondShard
    {
        get
        {
            if (_softDiamondShard != null && !_softDiamondShard.IsDisposed)
                return _softDiamondShard;

            const int width = 96;
            const int height = 32;
            _softDiamondShard = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float ny = (y - (height - 1) * 0.5f) / ((height - 1) * 0.5f); // -1..1
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1); // 0 (хвост) .. 1 (остриё)
                    // Асимметричный ромб: пик ширины на 65% длины, длинный хвост и острое лезвие
                    float profile = nx < 0.65f
                        ? MathF.Pow(nx / 0.65f, 0.75f)
                        : MathF.Pow((1f - nx) / 0.35f, 0.85f);

                    if (profile <= 0.001f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float distFromSpine = MathF.Abs(ny) / profile;
                    if (distFromSpine >= 1f)
                    {
                        data[y * width + x] = Color.Transparent;
                    }
                    else
                    {
                        float alpha = MathF.Exp(-distFromSpine * distFromSpine * 3.2f) * (1f - distFromSpine * distFromSpine);
                        byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                        data[y * width + x] = new Color(a, a, a, a);
                    }
                }
            }

            _softDiamondShard.SetData(data);
            return _softDiamondShard;
        }
    }

    public static Texture2D SoftVortexSwirl
    {
        get
        {
            if (_softVortexSwirl != null && !_softVortexSwirl.IsDisposed)
                return _softVortexSwirl;

            const int size = 256;
            _softVortexSwirl = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    // Вырезаем внешний край и внутреннюю дыру (оставляем кольцо аккреции)
                    if (r >= 1f || r <= 0.16f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float angle = MathF.Atan2(dy, dx);

                    // 3 закрученных спиральных рукава: с ростом радиуса r угол закручивается на 4.2 радиана
                    float spiralPhase = angle * 3f + r * 4.2f;
                    float arm = MathF.Pow(0.5f + 0.5f * MathF.Cos(spiralPhase), 2.4f);

                    // Мягкое затухание у центра и к внешнему краю
                    float innerFade = Math.Clamp((r - 0.16f) / 0.14f, 0f, 1f);
                    float outerFade = MathF.Pow(1f - r, 1.6f);

                    float alpha = arm * innerFade * outerFade;
                    byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }

            _softVortexSwirl.SetData(data);
            return _softVortexSwirl;
        }
    }
    public static void DrawTextureGlow(
        Texture2D baseTex,
        Texture2D? glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 baseScale,
        Color baseTint,
        Color glowTint,
        float glowIntensity,
        float glowScale = 1f,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null,
        Vector3? worldLight = null)
    {
        // 1. Основной непрозрачный спрайт
        Main.EntitySpriteDraw(
            baseTex, screenPos, null,
            Surface(baseTint, opacity),
            rotation, origin, baseScale, effects, 0f);

        float totalIntensity = glowIntensity * opacity;
        if (glowTex == null || totalIntensity <= 0.01f)
            return;

        if (worldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(totalIntensity, 1.8f));

        Vector2 sizeRatio = new(
            baseTex.Width / (float)glowTex.Width,
            baseTex.Height / (float)glowTex.Height
        );
        Vector2 glowOrigin = new(
            origin.X / sizeRatio.X,
            origin.Y / sizeRatio.Y
        );
        Vector2 finalGlowScale = baseScale * sizeRatio * glowScale;

        // 2. Многопроходное аддитивное свечение (сохраняет яркость при GlowIntensity > 1.0)
        int fullPasses = Math.Min(4, (int)totalIntensity);
        float remainder = totalIntensity - (int)totalIntensity;

        for (int i = 0; i < fullPasses; i++)
        {
            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(glowTint, 1f),
                rotation, glowOrigin, finalGlowScale, effects, 0f);
        }

        if (remainder > 0.01f)
        {
            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(glowTint, remainder),
                rotation, glowOrigin, finalGlowScale, effects, 0f);
        }
    }
/// Рисует свечение строго по силуэту дуги (без круглого фонового шара),
/// вытягивая внешний жар вдоль направления полёта и акцентируя режущую кромку.
    public static void DrawArcContourGlow(
        Texture2D arcGlowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 baseScale,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;
        if (finalIntensity <= 0.01f)
            return;

        if (style.WorldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(finalIntensity, 1.8f));

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : new Color(255, 95, 12);
        Color coreColor = Color.Lerp(style.PrimaryColor, Color.White, Math.Clamp(style.CoreWhiteness, 0f, 1f));

        Vector2 forward = rotation.ToRotationVector2();
        float spreadFactor = Math.Clamp(style.Spread, 0f, 3f);

        // 1. Внешний широкий жар по форме серпа (растянут вдоль полёта и сдвинут чуть вперёд)
        Vector2 outerScale = baseScale * new Vector2(1f + 0.14f * spreadFactor, 1f + 0.06f * spreadFactor);
        Main.EntitySpriteDraw(
            arcGlowTex, screenPos + forward * (5f * spreadFactor), null,
            Emission(secondary, 0.30f * finalIntensity),
            rotation, origin, outerScale, effects, 0f);

        // 2. Средний золотой контурный ореол по дуге
        Vector2 midScale = baseScale * new Vector2(1f + 0.06f * spreadFactor, 1f + 0.025f * spreadFactor);
        Main.EntitySpriteDraw(
            arcGlowTex, screenPos + forward * (2f * spreadFactor), null,
            Emission(style.PrimaryColor, 0.54f * finalIntensity),
            rotation, origin, midScale, effects, 0f);

        // 3. Раскалённая внутренняя кромка лезвия
        if (style.CoreOpacity > 0.005f)
        {
            Main.EntitySpriteDraw(
                arcGlowTex, screenPos, null,
                Emission(coreColor, style.CoreOpacity * finalIntensity),
                rotation, origin, baseScale, effects, 0f);
        }
    }

    /// <summary>
    /// Рисует эффект экстремальной температуры прямо вдоль реальной режущей кромки дуги (по edgeSamples):
    /// вибрирующую ударную волну сжатого воздуха и поднимающиеся струи горячего марева/пара.
    /// </summary>
    public static void DrawHeatArcAlongSamples(
        Vector2 centerScreenPos,
        float rotation,
        float arcScale,
        float opacity,
        int age,
        ReadOnlySpan<Vector2> edgeSamples,
        HeatArcProfile heat)
    {
        if (edgeSamples.Length < 3 || opacity <= 0.01f || arcScale <= 0.05f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 forward = rotation.ToRotationVector2();
        Color heatColor = heat.HeatTint ?? new Color(255, 210, 120);
        Color vaporColor = heat.VaporTint ?? new Color(255, 242, 215);

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribbonOrigin = ribbon.Size() * 0.5f;

        Texture2D plumeTex = SoftDiamondShard;
        Vector2 plumeOrigin = plumeTex.Size() * 0.5f;

        // 1. Вибрирующая дуга сжатого горячего воздуха прямо перед кромкой лезвия
        for (int i = 0; i < edgeSamples.Length - 1; i++)
        {
            float t = (i + 0.5f) / (edgeSamples.Length - 1); // 0..1 от верхнего крыла до нижнего
            float edgeFalloff = MathF.Sin(t * MathHelper.Pi); // Плавное затухание на кончиках серпа
            if (edgeFalloff <= 0.05f)
                continue;

            Vector2 p0 = centerScreenPos + (edgeSamples[i] * arcScale).RotatedBy(rotation);
            Vector2 p1 = centerScreenPos + (edgeSamples[i + 1] * arcScale).RotatedBy(rotation);
            Vector2 mid = (p0 + p1) * 0.5f;
            Vector2 segVec = p1 - p0;
            float segLen = segVec.Length();
            if (segLen < 0.5f)
                continue;

            // Нормаль наружу (вперёд от режущей кромки)
            Vector2 outwardNormal = new Vector2(segVec.Y, -segVec.X) / segLen;
            if (Vector2.Dot(outwardNormal, forward) < 0f)
                outwardNormal = -outwardNormal;

            // Высокочастотная температурная дрожь воздуха
            float shimmer = MathF.Sin(time * 48f + i * 1.4f + age * 0.35f) * (1.8f * arcScale);
            float offsetDist = (heat.ForwardOffset + shimmer) * arcScale;
            Vector2 drawPos = mid + outwardNormal * offsetDist;

            float segAngle = segVec.ToRotation();
            float thickness = heat.ShockwaveThickness * arcScale * (0.5f + 0.5f * edgeFalloff);
            Vector2 segScale = new((segLen * 1.45f) / ribbon.Width, thickness / ribbon.Height);
            Main.EntitySpriteDraw(
                ribbon, drawPos, null,
                Surface(new Color(140, 55, 10), heat.ShockwaveIntensity * 0.28f * edgeFalloff * opacity),
                segAngle, ribbonOrigin, segScale * new Vector2(1.0f, 1.75f), SpriteEffects.None, 0f);
            // Мягкий тепловой ореол сжатого воздуха
            Main.EntitySpriteDraw(
                ribbon, drawPos, null,
                Emission(heatColor, heat.ShockwaveIntensity * 0.45f * edgeFalloff * opacity),
                segAngle, ribbonOrigin, segScale * new Vector2(1.0f, 1.55f), SpriteEffects.None, 0f);

            // Тонкая раскалённая воздушная нить на самом фронте
            Main.EntitySpriteDraw(
                ribbon, drawPos + outwardNormal * (1.5f * arcScale), null,
                Emission(Color.White, heat.ShockwaveIntensity * 0.65f * edgeFalloff * opacity),
                segAngle, ribbonOrigin, segScale * new Vector2(1.0f, 0.38f), SpriteEffects.None, 0f);
        }

        // 2. Поднимающиеся остроконечные струи марева / раскалённого пара перед дугой
        int count = Math.Max(1, heat.PlumeCount);
        for (int i = 0; i < count; i++)
        {
            float u = (i + 0.5f) / count; // 0..1 вдоль дуги
            float edgeFalloff = MathF.Sin(u * MathHelper.Pi);

            float sampleF = u * (edgeSamples.Length - 1);
            int idx0 = Math.Clamp((int)sampleF, 0, edgeSamples.Length - 1);
            int idx1 = Math.Clamp(idx0 + 1, 0, edgeSamples.Length - 1);
            Vector2 localPoint = Vector2.Lerp(edgeSamples[idx0], edgeSamples[idx1], sampleF - idx0) * arcScale;

            // Цикл подъёма каждой струи пара вверх
            float cycle = (time * 2.6f + i * 0.41f) % 1f;
            float riseY = cycle * heat.PlumeHeight * arcScale;
            float swayX = MathF.Sin(time * 18f + i * 2.1f + cycle * 4.5f) * (2.5f * arcScale);

            Vector2 anchor = centerScreenPos + localPoint.RotatedBy(rotation) + forward * (heat.ForwardOffset * 0.85f * arcScale);
            Vector2 plumePos = anchor + new Vector2(swayX, -riseY);

            float lifeAlpha = MathF.Sin(cycle * MathHelper.Pi) * edgeFalloff * opacity;
            float heightPx = (14f + 9f * cycle) * arcScale;
            float widthPx = (5.5f + 3.5f * cycle) * arcScale;
            float tilt = MathF.Sin(time * 14f + i) * 0.22f;

            // SoftDiamondShard ориентирован горизонтально (width = длина, height = толщина), поэтому при повороте на -PiOver2 X становится высотой, а Y — шириной
            Vector2 plumeScale = new(heightPx / plumeTex.Width, widthPx / plumeTex.Height);

            // Полупрозрачная дымка пара (Surface) + мягкий золотой тепловой блик (Emission)
            Main.EntitySpriteDraw(
                plumeTex, plumePos, null,
                Surface(vaporColor, heat.PlumeOpacity * 0.55f * lifeAlpha),
                -MathHelper.PiOver2 + tilt, plumeOrigin, plumeScale, SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                plumeTex, plumePos, null,
                Emission(heatColor, heat.PlumeOpacity * 0.85f * lifeAlpha),
                -MathHelper.PiOver2 + tilt, plumeOrigin, plumeScale * 0.72f, SpriteEffects.None, 0f);
        }
    }
    public static void DrawSwingTrail(
        Vector2 pivotWorldPos,
        float currentAngle,
        int swingDirection,
        float bladeLength,
        float perspectiveTilt,
        SwingTrailProfile profile,
        float fadeMultiplier = 1f,
        float ellipseRotation = 0f,
        float? customTiltScaleY = null)
{
    if (Main.dedServ || fadeMultiplier <= 0.01f || profile.Opacity <= 0.01f)
        return;

    _swingTrailShader ??= ModContent.Request<Effect>("helluvia01/Content/Effects/SwingTrail", AssetRequestMode.ImmediateLoad);
    if (!_swingTrailShader.IsLoaded)
        return;

    Texture2D noiseTex = profile.NoiseTexture is string path
        ? Texture(path).Value
        : Main.Assets.Request<Texture2D>("Images/Misc/Perlin", AssetRequestMode.ImmediateLoad).Value;

    const int segments = 48;
    float tiltScaleY = customTiltScaleY ?? (1f - Math.Clamp(perspectiveTilt, 0f, 0.85f) * 0.55f);
    float cosRot = ellipseRotation != 0f ? MathF.Cos(ellipseRotation) : 1f;
        float sinRot = ellipseRotation != 0f ? MathF.Sin(ellipseRotation) : 0f;

    for (int i = 0; i <= segments; i++)
    {
        float u = i / (float)segments;
        float angleOffset = (1f - u) * profile.ArcLengthRadians * swingDirection;
        float angle = currentAngle - angleOffset;
        float localAngle = angle - ellipseRotation;
        Vector2 localDir = new(MathF.Cos(localAngle), MathF.Sin(localAngle) * tiltScaleY);
        Vector2 dir = ellipseRotation != 0f
            ? new Vector2(localDir.X * cosRot - localDir.Y * sinRot, localDir.X * sinRot + localDir.Y * cosRot)
            : localDir;

        // Плавное сужение в острую точку и на хвосте (0 -> 0.78), и у самого лезвия (0.78 -> 1.0)
        float tailT = Math.Clamp(u / 0.78f, 0f, 1f);
        float headT = Math.Clamp((1f - u) / 0.22f, 0f, 1f);

        float widthTaper = MathF.Pow(MathHelper.SmoothStep(0f, 1f, tailT), 0.65f)
                        * MathF.Pow(MathHelper.SmoothStep(0f, 1f, headT), 0.55f);

        float alphaTail = MathHelper.SmoothStep(0f, 1f, Math.Clamp(u / 0.35f, 0f, 1f));
        float alphaHead = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - u) / 0.22f, 0f, 1f));
        float alphaTaper = MathF.Pow(alphaTail * alphaHead, 1.4f);

        float innerR = bladeLength * MathHelper.Lerp(profile.OuterRadiusRatio, profile.InnerRadiusRatio, widthTaper);
        float outerR = bladeLength * profile.OuterRadiusRatio;

        Vector2 innerWorld = pivotWorldPos + dir * innerR;
        Vector2 outerWorld = pivotWorldPos + dir * outerR;

        Color vColor = Color.White * alphaTaper;
        int vIdx = i * 2;
        _swingVertices[vIdx] = new VertexPositionColorTexture(
            new Vector3(innerWorld - Main.screenPosition, 0f),
            vColor,
            new Vector2(u, 0f)
        );
        _swingVertices[vIdx + 1] = new VertexPositionColorTexture(
            new Vector3(outerWorld - Main.screenPosition, 0f),
            vColor,
            new Vector2(u, 1f)
        );
    }

    GraphicsDevice gd = Main.instance.GraphicsDevice;
    Viewport vp = gd.Viewport;
    Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
    Matrix wvp = Main.GameViewMatrix.TransformationMatrix * projection;

    // Закрываем активный SpriteBatch, чтобы не сбить его шейдеры при отрисовке меча следом
    Main.spriteBatch.End();

    Effect fx = _swingTrailShader.Value;
    fx.Parameters["uWorldViewProjection"]?.SetValue(wvp);
    fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
    fx.Parameters["uOpacity"]?.SetValue(Math.Max(0f, profile.Opacity) * fadeMultiplier);
    fx.Parameters["uOuterColor"]?.SetValue(profile.OuterColor.ToVector3());
    fx.Parameters["uMidColor"]?.SetValue(profile.MidColor.ToVector3());
    fx.Parameters["uCoreColor"]?.SetValue(profile.CoreColor.ToVector3());

    gd.BlendState = BlendState.AlphaBlend;
    gd.RasterizerState = RasterizerState.CullNone;
    gd.DepthStencilState = DepthStencilState.None;

    fx.CurrentTechnique.Passes[0].Apply();
    gd.Textures[0] = noiseTex;
    gd.SamplerStates[0] = SamplerState.LinearWrap;

    gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _swingVertices, 0, segments * 2);

    gd.Textures[0] = null;
    // Возвращаем SpriteBatch в штатное состояние для отрисовки самого клинка
    Main.spriteBatch.Begin(
        SpriteSortMode.Deferred,
        BlendState.AlphaBlend,
        Main.DefaultSamplerState,
        DepthStencilState.None,
        Main.Rasterizer,
        null,
        Main.GameViewMatrix.TransformationMatrix
    );
    // Автоматический выброс крови по дуге лезвия для BlasphemousBlade (ЛКМ)
    if (profile.OuterColor == new Color(20, 6, 10) && profile.MidColor == new Color(175, 22, 38))
    {
        if (_lastBloodSpawnFrame != Main.GameUpdateCount && !Main.gamePaused)
        {
            float step = Vector2.DistanceSquared(_prevBloodPivot, pivotWorldPos) < 6400f
                ? Math.Clamp(MathF.Abs(MathHelper.WrapAngle(currentAngle - _prevBloodArcAngle)), 0.14f, 0.55f)
                : 0.28f;

            _lastBloodSpawnFrame = Main.GameUpdateCount;
            _prevBloodArcAngle = currentAngle;
            _prevBloodPivot = pivotWorldPos;

            SpawnArcBloodParticles(
                pivotWorldPos,
                currentAngle,
                swingDirection,
                bladeLength * profile.OuterRadiusRatio,
                perspectiveTilt,
                step,
                ellipseRotation
            );
        }

        UpdateAndDrawArcBloodParticles();
    }
}
public static void DrawSharpCrossFlare(
        Vector2 screenPos,
        float forwardRotation,
        float progress,
        float maxLengthPx,
        float maxThicknessPx,
        Color darkColor,
        Color glowColor,
        Color coreColor,
        float opacity = 1f,
        float crossRatio = 0.42f)
    {
        if (progress < 0f || progress >= 1f || opacity <= 0.01f)
            return;

        float stretchT = Math.Clamp(progress / 0.14f, 0f, 1f);
        float lengthEase = 1f - MathF.Pow(1f - stretchT, 3f);

        float thicknessEase = progress < 0.15f
            ? MathHelper.SmoothStep(0.35f, 1f, progress / 0.15f)
            : MathF.Pow(1f - (progress - 0.15f) / 0.85f, 1.35f);

        float alpha = MathF.Pow(1f - progress, 1.15f) * opacity;
        if (alpha <= 0.01f || thicknessEase <= 0.01f)
            return;

        Texture2D diamond = SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;
        float perpAngle = forwardRotation + MathHelper.PiOver2;

        float curLength = maxLengthPx * lengthEase;
        float curThick = maxThicknessPx * thicknessEase;
        Vector2 mainScale = new(curLength / diamond.Width, curThick / diamond.Height);

        // 1. Тёмный контрастный контур
        Main.EntitySpriteDraw(
            diamond, screenPos, null,
            Surface(darkColor, 0.85f * alpha),
            perpAngle, origin, mainScale * new Vector2(1.06f, 1.45f), SpriteEffects.None, 0f);

        // 2. Цветной энергетический ореол
        Main.EntitySpriteDraw(
            diamond, screenPos, null,
            Emission(glowColor, 0.95f * alpha),
            perpAngle, origin, mainScale * new Vector2(1.03f, 1.25f), SpriteEffects.None, 0f);

        // 3. Белое ядро
        Main.EntitySpriteDraw(
            diamond, screenPos, null,
            Emission(coreColor, 1.0f * alpha),
            perpAngle, origin, mainScale * new Vector2(0.95f, 0.55f), SpriteEffects.None, 0f);

        // 4. Поперечный луч вдоль направления движения
        if (crossRatio > 0.01f)
        {
            Vector2 crossScale = new((curLength * crossRatio) / diamond.Width, (curThick * 0.75f) / diamond.Height);
            Main.EntitySpriteDraw(
                diamond, screenPos, null,
                Emission(glowColor, 0.85f * alpha),
                forwardRotation, origin, crossScale, SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                diamond, screenPos, null,
                Emission(coreColor, 0.95f * alpha),
                forwardRotation, origin, crossScale * new Vector2(0.88f, 0.48f), SpriteEffects.None, 0f);
        }
    }
    /// <summary>
/// Рисует сдвоенный полноэкранный разрез с шейдером бегущих зубьев бензопилы
/// и центральным серафимским нимбом.
/// </summary>
public static void DrawSeraphicRiftSlash(
    Vector2 screenCenter,
    float rotation,
    float progress,
    float lengthPx,
    float thicknessPx,
    Color darkColor,
    Color primaryColor,
    Color secondaryColor,
    Color coreColor,
    float intensity = 1.0f)
{
    if (Main.dedServ)
        return;

    Effect? shader = SeraphicRiftShader;
    Texture2D canvas = SoftBeamRibbon; // Имеет полноценную UV-сетку 16x128 вместо 1x1

    if (shader != null)
    {
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uProgress"]?.SetValue(Math.Clamp(progress, 0f, 1f));
        shader.Parameters["uDualSplit"]?.SetValue(0.28f);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector4());
        shader.Parameters["uPrimaryColor"]?.SetValue(primaryColor.ToVector4());
        shader.Parameters["uSecondaryColor"]?.SetValue(secondaryColor.ToVector4());
        shader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector4());
        

        Main.spriteBatch.End();
        Main.spriteBatch.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            shader,
            Main.GameViewMatrix.TransformationMatrix
        );

        Vector2 origin = new(canvas.Width * 0.5f, canvas.Height * 0.5f);
        Vector2 scale = new(lengthPx / canvas.Width, thicknessPx / canvas.Height);
        Main.spriteBatch.Draw(canvas, screenCenter, null, Color.White, rotation, origin, scale, SpriteEffects.None, 0f);

        // Возвращаем стандартный SpriteBatch для остальных снарядов
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }
    else
    {
        // Фолбэк, если .xnb ещё не скомпилирован
        DrawSharpCrossFlare(screenCenter, rotation, progress, lengthPx, thicknessPx * 0.55f,
            darkColor, primaryColor, coreColor, opacity: 0.95f, crossRatio: 0.08f);
    }
}
public static void DrawSeraphicStarburstAndRunes(
        Vector2 screenCenter,
        float progress,
        float maxRayLengthPx,
        Color darkColor,
        Color primaryColor,
        Color secondaryColor,
        Color coreColor,
        float intensity = 1.25f,
        bool grandFinale = false)
    {
        if (Main.dedServ)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        float burstEase = 1f - MathF.Pow(1f - Math.Clamp(p / 0.25f, 0f, 1f), 3f);
        float fade = MathF.Pow(1f - p, 1.15f);
        if (fade <= 0.01f)
            return;

        float effIntensity = intensity * (grandFinale ? 1.25f : 1.0f);

        // 1. Мягкий фоновый ореол вокруг центра для объёма
        Texture2D bloom = SoftBloomCircle;
        float bloomDiam = MathHelper.Lerp(120f, grandFinale ? 560f : 390f, burstEase);
        Main.EntitySpriteDraw(
            bloom, screenCenter, null,
            Emission(primaryColor, 0.42f * fade * effIntensity),
            0f, bloom.Size() * 0.5f, bloomDiam / bloom.Width,
            SpriteEffects.None, 0f
        );

        // 2. Полноценные звёздообразные лучи (заострены по бокам и по вертикали/горизонтали)
       // 2. Ровно 4 звёздообразных луча: влево, вправо, вверх и вниз
        Texture2D starRay = PointedStarRay;
        Vector2 starOrigin = starRay.Size() * 0.5f;

        float[] cardinalAngles = { 0f, MathHelper.PiOver2 }; // Горизонталь (влево-вправо) и вертикаль (вверх-вниз)

        for (int i = 0; i < cardinalAngles.Length; i++)
        {
            bool isHorizontal = i == 0;
            float angle = cardinalAngles[i];
            float pulse = 0.92f + 0.08f * MathF.Sin(time * 16f + i * 1.5f);

            float fullSpan = maxRayLengthPx * (grandFinale ? 2.15f : 1.85f) * burstEase * pulse;
            float thickness = (isHorizontal ? 62f : 56f) * (1f - p * 0.45f) * (grandFinale ? 1.2f : 1f);

            Vector2 rayScale = new(fullSpan / starRay.Width, thickness / starRay.Height);
            Color tint = isHorizontal ? primaryColor : secondaryColor;

            // Тёмный контур под лучом для контраста
            Main.EntitySpriteDraw(
                starRay, screenCenter, null,
                Surface(darkColor, 0.48f * fade),
                angle, starOrigin, rayScale * new Vector2(1.02f, 1.32f),
                SpriteEffects.None, 0f
            );

            // Основной звёздообразный луч (идёт на заострение влево/вправо или вверх/вниз)
            Main.EntitySpriteDraw(
                starRay, screenCenter, null,
                Emission(tint, 0.95f * fade * effIntensity),
                angle, starOrigin, rayScale,
                SpriteEffects.None, 0f
            );

            // Тонкая яркая сердцевина звезды
            Main.EntitySpriteDraw(
                starRay, screenCenter, null,
                Emission(coreColor, 1.0f * fade * effIntensity),
                angle, starOrigin, rayScale * new Vector2(0.92f, 0.38f),
                SpriteEffects.None, 0f
            );
        }

        // 3. Широкое кольцо с ангельскими рунами (прозрачный центр, без сплошной заливки)
        Texture2D runeRing = SeraphicRuneRing;
        Vector2 runeOrigin = runeRing.Size() * 0.5f;
        float targetDiam = grandFinale ? 380f : 285f;
        float curDiam = MathHelper.Lerp(64f, targetDiam, burstEase);
        float runeScale = curDiam / runeRing.Width;
        float runeRot = time * 0.8f;

        // Тёмная подложка строго по контуру рун и обода
        Main.EntitySpriteDraw(
            runeRing, screenCenter, null,
            Surface(darkColor, 0.65f * fade),
            runeRot, runeOrigin, runeScale * 1.02f,
            SpriteEffects.None, 0f
        );

        // Золотое руническое кольцо
        Main.EntitySpriteDraw(
            runeRing, screenCenter, null,
            Emission(primaryColor, 1.0f * fade * effIntensity),
            runeRot, runeOrigin, runeScale,
            SpriteEffects.None, 0f
        );

        // Второе тонкое небесно-лазурное кольцо чуть шире с обратным вращением
        Main.EntitySpriteDraw(
            runeRing, screenCenter, null,
            Emission(secondaryColor, 0.72f * fade * effIntensity),
            -runeRot * 0.6f, runeOrigin, runeScale * 1.16f,
            SpriteEffects.None, 0f
        );
    }
/// <summary>
    /// Загружает и кэширует HLSL-шейдер по базовому пути (без расширения).
    /// Сначала ищет скомпилированный .fxb, затем .xnb через ModContent.
    /// </summary>
    public static Effect? GetShader(string baseAssetPath)
    {
        if (Main.dedServ)
            return null;

        if (_shaders.TryGetValue(baseAssetPath, out Effect? cached) && cached != null && !cached.IsDisposed)
            return cached;

        Effect? loaded = null;
        string fxbPath = baseAssetPath + ".fxb";

        if (ModContent.FileExists(fxbPath))
        {
            byte[] bytecode = ModContent.GetFileBytes(fxbPath);
            loaded = new Effect(Main.instance.GraphicsDevice, bytecode);
        }
        else if (ModContent.HasAsset(baseAssetPath))
        {
            loaded = ModContent.Request<Effect>(baseAssetPath, AssetRequestMode.ImmediateLoad).Value;
        }

        _shaders[baseAssetPath] = loaded;
        return loaded;
    }

    /// <summary>
    /// Применяет чёрно-белый кладбищенский цветокор из source в destination.
    /// </summary>
    public static void ApplyDesaturatePass(RenderTarget2D source, RenderTarget2D destination, float intensity)
    {
        if (Main.dedServ)
            return;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;
        Effect? shader = DesaturateShader;

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        if (intensity > 0.005f && shader != null)
        {
            shader.Parameters["uDesaturate"]?.SetValue(intensity);
            sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, shader);
        }
        else
        {
            sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
        }

        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();
    }

    /// Скручивает изображение из source в спиральную воронку вокруг worldCenter и записывает в destination.
    public static bool ApplySpaceWarpPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float vortexPower,
        float maxRadius = 0.65f,
        float chromaStrength = 0.0045f,
        float time = -1f)
    {
        if (Main.dedServ || vortexPower <= 0.005f)
            return false;

        Effect? shader = SpaceWarpShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 centerUV = new(
            (screenPos.X + padX) / Math.Max(1f, source.Width),
            (screenPos.Y + padY) / Math.Max(1f, source.Height)
        );
        Vector2 aspect = new(source.Width / (float)Math.Max(1, source.Height), 1f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(centerUV);
        shader.Parameters["uAspect"]?.SetValue(aspect);
        shader.Parameters["uTime"]?.SetValue(time >= 0f ? time : Main.GlobalTimeWrappedHourly);
        shader.Parameters["uVortexPower"]?.SetValue(vortexPower);
        shader.Parameters["uMaxRadius"]?.SetValue(maxRadius);
        shader.Parameters["uChromaStrength"]?.SetValue(chromaStrength);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    /// Рисует эффект схлопывания в сингулярность и последующего разрыва пространства (UniverseCollapse.fx).
    /// phase: 0.0..0.5 — фаза сжатия, 0.5..1.0 — фаза детонации.
    public static void DrawUniverseCollapse(
        Vector2 worldCenter,
        float diameterPx,
        float phase,
        float stageScale = 1f,
        Color? tint = null)
    {
        if (Main.dedServ || diameterPx <= 1f)
            return;

        Effect? shader = UniverseCollapseShader;
        if (shader == null)
            return;

        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uPhase"]?.SetValue(Math.Clamp(phase, 0f, 1f));
        shader.Parameters["uStageScale"]?.SetValue(stageScale);

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, shader, Main.GameViewMatrix.TransformationMatrix);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            worldCenter - Main.screenPosition,
            null,
            tint ?? Color.White,
            0f,
            pixel.Size() * 0.5f,
            new Vector2(diameterPx / pixel.Width, diameterPx / pixel.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// Рисует процедурную багровую или угольно-чёрную молнию между двумя мировыми точками (CrimsonLightning.fx).
    /// </summary>
    public static void DrawCrimsonLightning(
        Vector2 startWorldPos,
        Vector2 endWorldPos,
        float progress,
        float seed,
        float intensity = 1f,
        bool blackMode = false,
        Color? tint = null)
    {
        if (Main.dedServ)
            return;

        Vector2 delta = endWorldPos - startWorldPos;
        float length = delta.Length();
        if (length < 4f)
            return;

        Effect? shader = CrimsonLightningShader;
        if (shader == null)
            return;

        float rot = delta.ToRotation();
        float beamWidthPx = 280f * intensity;

        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uProgress"]?.SetValue(Math.Clamp(progress, 0f, 1f));
        shader.Parameters["uSeed"]?.SetValue(seed);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uBlackMode"]?.SetValue(blackMode ? 1f : 0f);

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, shader, Main.GameViewMatrix.TransformationMatrix);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            startWorldPos - Main.screenPosition,
            null,
            tint ?? Color.White,
            rot,
            new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(length / pixel.Width, beamWidthPx / pixel.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }
    private static Texture2D CreateDemonicRuneRingTexture(int size)
    {
        Color[] data = new Color[size * size];
        Vector2 center = new(size * 0.5f, size * 0.5f);
        float maxR = size * 0.48f;

        // 1. Внешнее зубчатое кольцо с агрессивными шипами и разрывами
        DrawJaggedCircle(data, size, center, maxR * 0.90f, 3.2f, spikes: 16, spikeHeight: 15f, jaggedness: 2.2f);
        DrawJaggedCircle(data, size, center, maxR * 0.80f, 2.0f, spikes: 8, spikeHeight: 7f, jaggedness: 1.4f);

        // 2. Внутренний перевёрнутый гексаграммный каркас (острые пересекающиеся хорды)
        const int starPoints = 6;
        Vector2[] vertices = new Vector2[starPoints];
        for (int i = 0; i < starPoints; i++)
        {
            float ang = MathHelper.TwoPi * i / starPoints - MathHelper.PiOver2;
            vertices[i] = center + ang.ToRotationVector2() * (maxR * 0.78f);
        }
        for (int i = 0; i < starPoints; i++)
        {
            DrawLine(data, size, vertices[i], vertices[(i + 2) % starPoints], 2.2f);
        }

        // 3. Внутреннее кольцо-печать
        DrawJaggedCircle(data, size, center, maxR * 0.50f, 2.4f, spikes: 12, spikeHeight: 8f, jaggedness: 1.5f);

        // 4. 12 грубых угловатых дьявольских глифов между внешним и внутренним кольцами
        const int runeCount = 12;
        float runeRadius = maxR * 0.65f;
        for (int r = 0; r < runeCount; r++)
        {
            float angle = MathHelper.TwoPi * r / runeCount;
            Vector2 pos = center + angle.ToRotationVector2() * runeRadius;
            DrawDemonicGlyph(data, size, pos, angle + MathHelper.PiOver2, scale: size * 0.044f, variant: r % 4);
        }

        Texture2D tex = new(Main.graphics.GraphicsDevice, size, size);
        tex.SetData(data);
        return tex;
    }

    private static void DrawJaggedCircle(
        Color[] data,
        int size,
        Vector2 center,
        float radius,
        float thickness,
        int spikes,
        float spikeHeight,
        float jaggedness)
    {
        const int steps = 420;
        Vector2 prev = Vector2.Zero;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float angle = t * MathHelper.TwoPi;

            // Треугольные шипы по окружности + мелкий грубый излом
            float spikePhase = (t * spikes) % 1f;
            float spikeWave = spikePhase < 0.5f ? (spikePhase * 2f) : (2f - spikePhase * 2f);
            float spikeOffset = MathF.Pow(spikeWave, 3.2f) * spikeHeight;
            float rough = MathF.Sin(angle * 37f) * jaggedness;

            float r = radius + spikeOffset + rough;
            Vector2 curr = center + angle.ToRotationVector2() * r;

            if (i > 0)
                DrawLine(data, size, prev, curr, thickness);

            prev = curr;
        }
    }

    private static void DrawDemonicGlyph(Color[] data, int size, Vector2 pos, float rot, float scale, int variant)
    {
        Vector2 up = new Vector2(0f, -1f).RotatedBy(rot) * scale;
        Vector2 right = new Vector2(1f, 0f).RotatedBy(rot) * scale;
        const float thick = 2.3f;

        switch (variant)
        {
            case 0: // Перевёрнутый терновый крест с рогами
                DrawLine(data, size, pos - up * 1.15f, pos + up * 1.15f, thick);
                DrawLine(data, size, pos + up * 0.35f - right * 0.85f, pos + up * 0.35f + right * 0.85f, thick);
                DrawLine(data, size, pos - up * 1.15f, pos - up * 0.65f - right * 0.55f, thick);
                DrawLine(data, size, pos - up * 1.15f, pos - up * 0.65f + right * 0.55f, thick);
                break;

            case 1: // Расколотый ромб с вертикальным остриём
                DrawLine(data, size, pos - up * 1.1f, pos + right * 0.7f, thick);
                DrawLine(data, size, pos + right * 0.7f, pos + up * 1.1f, thick);
                DrawLine(data, size, pos + up * 1.1f, pos - right * 0.7f, thick);
                DrawLine(data, size, pos - right * 0.7f, pos - up * 1.1f, thick);
                DrawLine(data, size, pos - up * 1.35f, pos + up * 1.35f, thick);
                break;

            case 2: // Клеймо Лонгина (вилка/двузубец с перекладиной)
                DrawLine(data, size, pos - up * 1.1f, pos + up * 0.2f, thick);
                DrawLine(data, size, pos + up * 0.2f, pos + up * 1.2f - right * 0.65f, thick);
                DrawLine(data, size, pos + up * 0.2f, pos + up * 1.2f + right * 0.65f, thick);
                DrawLine(data, size, pos - up * 0.45f - right * 0.75f, pos - up * 0.45f + right * 0.75f, thick);
                break;

            default: // Угловатая руна Одал / клык
                DrawLine(data, size, pos - up * 1.1f, pos - right * 0.75f, thick);
                DrawLine(data, size, pos - up * 1.1f, pos + right * 0.75f, thick);
                DrawLine(data, size, pos - right * 0.75f, pos + up * 0.45f + right * 0.75f, thick);
                DrawLine(data, size, pos + right * 0.75f, pos + up * 0.45f - right * 0.75f, thick);
                DrawLine(data, size, pos + up * 0.45f - right * 0.75f, pos + up * 1.15f - right * 0.9f, thick);
                DrawLine(data, size, pos + up * 0.45f + right * 0.75f, pos + up * 1.15f + right * 0.9f, thick);
                break;
        }
    }

    private static void DrawLine(Color[] data, int size, Vector2 a, Vector2 b, float thickness)
    {
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)(dist * 2f));
        float rSq = thickness * thickness;
        int rad = (int)MathF.Ceiling(thickness);

        for (int s = 0; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
            int cx = (int)p.X;
            int cy = (int)p.Y;

            for (int dy = -rad; dy <= rad; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= size) continue;

                for (int dx = -rad; dx <= rad; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= size) continue;

                    float dSq = dx * dx + dy * dy;
                    if (dSq <= rSq)
                    {
                        float alpha = 1f - (dSq / rSq) * 0.55f;
                        int idx = py * size + px;
                        byte aByte = (byte)Math.Clamp((int)(alpha * 255f), 0, 255);
                        if (aByte > data[idx].A)
                            data[idx] = new Color((byte)255, (byte)255, (byte)255, aByte);
                    }
                }
            }
        }
    }
    /// <summary>
    /// Применяет выпуклое искажение объектива (fisheye) вокруг worldCenter.
    /// </summary>
    public static bool ApplyFisheyePass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float strength,
        float radius = 0.95f)
    {
        if (Main.dedServ || MathF.Abs(strength) <= 0.003f)
            return false;

        Effect? shader = FisheyeShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 centerUV = new(
            (screenPos.X + padX) / Math.Max(1f, source.Width),
            (screenPos.Y + padY) / Math.Max(1f, source.Height)
        );
        Vector2 aspect = new(source.Width / (float)Math.Max(1, source.Height), 1f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(centerUV);
        shader.Parameters["uAspect"]?.SetValue(aspect);
        shader.Parameters["uStrength"]?.SetValue(strength);
        shader.Parameters["uRadius"]?.SetValue(radius);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }
    private static Effect? GetSilkSteelShader()
    {
        if (_silkSteelShader != null && !_silkSteelShader.IsDisposed)
            return _silkSteelShader;

        if (_silkSteelLoadFailed)
            return null;

        try
        {
            byte[] bytecode = ModContent.GetFileBytes("helluvia01/Content/Effects/SilkSteelTrail.fxb");
            _silkSteelShader = new Effect(Main.instance.GraphicsDevice, bytecode);
            return _silkSteelShader;
        }
        catch
        {
            _silkSteelLoadFailed = true;
            return null;
        }
    }


    public static void DrawSilkSteelTrail(
        Vector2 pivotWorldPos,
        float currentAngle,
        int swingDirection,
        float bladeLength,
        float perspectiveTilt,
        SilkSteelTrailProfile profile,
        float fadeMultiplier = 1f)
    {
        if (Main.dedServ || fadeMultiplier <= 0.01f || profile.ArcLengthRadians <= 0.04f)
            return;

        Effect? effect = GetSilkSteelShader();
        if (effect == null)
            return;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        Viewport vp = gd.Viewport;
        if (vp.Width <= 0 || vp.Height <= 0)
            return;

        const int segments = 28;
        int vertCount = (segments + 1) * 2;
        if (_silkSteelVertices.Length < vertCount)
            _silkSteelVertices = new VertexPositionColorTexture[vertCount * 2];

        float innerRadius = bladeLength * profile.InnerRadiusRatio;
        float outerRadius = bladeLength * profile.OuterRadiusRatio;
        float tiltScaleY = 1f - Math.Clamp(perspectiveTilt, 0f, 0.85f) * 0.65f;
        Vector2 screenPivot = pivotWorldPos - Main.screenPosition;

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float angle = currentAngle - swingDirection * (profile.ArcLengthRadians * u);
            float taperOuter = MathHelper.Lerp(outerRadius, MathHelper.Lerp(innerRadius, outerRadius, 0.35f), u * u);

            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle) * tiltScaleY);
            Vector2 innerScreen = screenPivot + dir * innerRadius;
            Vector2 outerScreen = screenPivot + dir * taperOuter;

            Color vCol = Color.White * fadeMultiplier;
            _silkSteelVertices[i * 2] = new VertexPositionColorTexture(new Vector3(innerScreen, 0f), vCol, new Vector2(u, 0f));
            _silkSteelVertices[i * 2 + 1] = new VertexPositionColorTexture(new Vector3(outerScreen, 0f), vCol, new Vector2(u, 1f));
        }

        Main.spriteBatch.End();

        gd.BlendState = BlendState.AlphaBlend;
        gd.DepthStencilState = DepthStencilState.None;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.SamplerStates[0] = SamplerState.LinearWrap;

        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        effect.Parameters["uTransformMatrix"]?.SetValue(transform);
        effect.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly * profile.FlowSpeed);
        effect.Parameters["uOuterColor"]?.SetValue(profile.OuterInkColor.ToVector4());
        effect.Parameters["uMidColor"]?.SetValue(profile.MidSteelColor.ToVector4());
        effect.Parameters["uCoreColor"]?.SetValue(profile.CoreEdgeColor.ToVector4());
        effect.Parameters["uInkTurbulence"]?.SetValue(profile.InkTurbulence);
        effect.Parameters["uSilkThreads"]?.SetValue(profile.SilkThreadDensity);
        effect.Parameters["uSharpness"]?.SetValue(profile.EdgeSharpness);
        effect.Parameters["uOpacity"]?.SetValue(profile.Opacity * fadeMultiplier);

        foreach (EffectPass pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _silkSteelVertices, 0, vertCount - 2);
        }

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }
     private static void SpawnArcBloodParticles(
        Vector2 pivotWorldPos,
        float currentAngle,
        int swingDirection,
        float bladeLength,
        float perspectiveTilt,
        float angularStep = 0.28f,
        float ellipseRotation = 0f)
    {
        if (Main.dedServ || _slashBlood.Count >= 150)
            return;

        float tiltScaleY = 1f - Math.Clamp(perspectiveTilt, 0f, 0.85f) * 0.55f;
        float cosRot = ellipseRotation != 0f ? MathF.Cos(ellipseRotation) : 1f;
        float sinRot = ellipseRotation != 0f ? MathF.Sin(ellipseRotation) : 0f;

        // Заполняем весь сектор, который клинок прошёл за этот тик, чтобы на высокой скорости не было разрывов
        int samples = Math.Clamp((int)MathF.Ceiling(MathF.Abs(angularStep) / 0.055f), 4, 12);

        for (int i = 0; i < samples; i++)
        {
            float backFrac = i / (float)samples;
            float sampleAngle = currentAngle - angularStep * backFrac * swingDirection;
            float localAngle = sampleAngle - ellipseRotation;

            float c = MathF.Cos(localAngle);
            float s = MathF.Sin(localAngle);

            // Единичный вектор от рукояти к точке на дуге с учётом 2.5D-сжатия и наклона эллипса
            Vector2 localRadial = new(c, s * tiltScaleY);
            Vector2 worldRadial = ellipseRotation != 0f
                ? new Vector2(localRadial.X * cosRot - localRadial.Y * sinRot, localRadial.X * sinRot + localRadial.Y * cosRot)
                : localRadial;

            // Производная по углу движения клинка — точная касательная вдоль дуги взмаха
            Vector2 localTangent = new(-s * swingDirection, c * tiltScaleY * swingDirection);
            Vector2 worldTangent = ellipseRotation != 0f
                ? new Vector2(localTangent.X * cosRot - localTangent.Y * sinRot, localTangent.X * sinRot + localTangent.Y * cosRot)
                : localTangent;

            Vector2 dirOut = worldRadial.SafeNormalize(Vector2.UnitX);
            Vector2 dirTangent = worldTangent.SafeNormalize(Vector2.UnitX);

            // Спавн строго на внешней режущей кромке дуги (88%..103% длины клинка)
            float radius = bladeLength * Main.rand.NextFloat(0.88f, 1.03f);
            Vector2 spawnPos = pivotWorldPos + worldRadial * radius;

            // Скорость: мощный срыв по касательной + лёгкий выброс наружу от дуги
            float tangentSpeed = Main.rand.NextFloat(8.5f, 15.5f);
            float outwardSpeed = Main.rand.NextFloat(2.2f, 5.8f);
            Vector2 vel = dirTangent * tangentSpeed + dirOut * outwardSpeed;

            _slashBlood.Add(new SlashBloodStreak
            {
                WorldPos = spawnPos,
                Velocity = vel,
                Length = Main.rand.NextFloat(20f, 38f),
                Thickness = Main.rand.NextFloat(2.4f, 4.4f),
                Age = 0,
                MaxAge = Main.rand.Next(11, 18)
            });

            if (i % 2 == 0)
            {
                Dust d = Dust.NewDustPerfect(
                    spawnPos,
                    DustID.Blood,
                    vel * Main.rand.NextFloat(0.65f, 0.95f),
                    0,
                    default,
                    Main.rand.NextFloat(1.25f, 1.85f)
                );
                d.noGravity = false;
            }
        }
    }
    private static void UpdateAndDrawArcBloodParticles()
    {
        if (Main.dedServ || _slashBlood.Count == 0)
            return;

        // Обновляем физику ровно один раз за игровой кадр
        if (_lastBloodUpdateFrame != Main.GameUpdateCount && !Main.gamePaused)
        {
            _lastBloodUpdateFrame = Main.GameUpdateCount;
            for (int i = _slashBlood.Count - 1; i >= 0; i--)
            {
                SlashBloodStreak b = _slashBlood[i];
                b.Age++;
                b.WorldPos += b.Velocity;
                b.Velocity *= 0.93f;
                b.Velocity.Y += 0.24f; // Лёгкая баллистическая дуга полёта крови

                if (b.Age >= b.MaxAge)
                    _slashBlood.RemoveAt(i);
                else
                    _slashBlood[i] = b;
            }
        }

        Texture2D shard = EffectDrawing.SoftDiamondShard;
        Vector2 origin = shard.Size() * 0.5f;
        Color obsidianOutline = new(20, 2, 6);
        Color arterialCrimson = new(195, 14, 34);
        Color brightScarlet = new(255, 70, 90);

        for (int i = 0; i < _slashBlood.Count; i++)
        {
            SlashBloodStreak b = _slashBlood[i];
            float t = b.Age / (float)b.MaxAge;
            float alpha = MathF.Sin(t * MathHelper.Pi);
            if (alpha <= 0.02f)
                continue;

            Vector2 screenPos = b.WorldPos - Main.screenPosition;
            float rot = b.Velocity.ToRotation();
            float stretch = 1f - t * 0.35f;
            Vector2 scale = new((b.Length * stretch) / shard.Width, (b.Thickness * (1f - t * 0.25f)) / shard.Height);

            // Тёмно-обсидиановая подложка + густая артериальная кровь + алый блик
            Main.EntitySpriteDraw(shard, screenPos, null, EffectDrawing.Surface(obsidianOutline, 0.82f * alpha), rot, origin, scale * new Vector2(1.06f, 1.38f), SpriteEffects.None, 0);
            Main.EntitySpriteDraw(shard, screenPos, null, EffectDrawing.Surface(arterialCrimson, 0.96f * alpha), rot, origin, scale, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(shard, screenPos, null, EffectDrawing.Emission(brightScarlet, 0.58f * alpha), rot, origin, scale * new Vector2(0.85f, 0.52f), SpriteEffects.None, 0);
        }
    }
    private static Texture2D CreateSumiInkBlotTexture(int size)
{
    var tex = new Texture2D(Main.instance.GraphicsDevice, size, size, false, SurfaceFormat.Color);
    var data = new Color[size * size];
    float half = size * 0.5f;

    for (int y = 0; y < size; y++)
    {
        for (int x = 0; x < size; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            float angle = MathF.Atan2(dy, dx);

            // Многочастотная деформация контура (имитация неравномерного впитывания туши в волокна бумаги)
            float wave =
                0.14f * MathF.Sin(angle * 3f + 0.7f) +
                0.09f * MathF.Cos(angle * 7f - 1.3f) +
                0.06f * MathF.Sin(angle * 13f + 2.1f) +
                0.035f * MathF.Cos(angle * 23f - 0.4f);

            // Мелкозернистый бумажный шум на кромке
            float grain = (MathF.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f);
            grain = (grain - MathF.Floor(grain) - 0.5f) * 0.055f;

            float edge = 0.68f + wave + grain;

            // Сателлитные микро-брызги вокруг основной кляксы
            float splashAngle = MathF.Round(angle * 6f) / 6f;
            float splashDist = 0.78f + 0.12f * MathF.Sin(splashAngle * 19f);
            float splashAngularDiff = MathF.Abs(angle - splashAngle);
            bool isSatellite = splashAngularDiff < 0.032f && MathF.Abs(dist - splashDist) < 0.028f;

            if (dist <= edge || isSatellite)
            {
                // Резкий, плотный край (без мыльного градиента на пол-экрана)
                float edgeFactor = isSatellite
                    ? 0.85f
                    : MathHelper.Clamp((edge - dist) / 0.055f, 0f, 1f);

                // Кодируем в RGB: R = плотность ядра туши, G = багровая капиллярная кайма у самого края
                float rim = isSatellite
                    ? 0.9f
                    : MathHelper.Clamp(1f - MathF.Abs(dist - (edge - 0.025f)) / 0.045f, 0f, 1f);

                byte inkAlpha = (byte)(edgeFactor * 255f);
                byte rimStrength = (byte)(rim * 255f);
                data[y * size + x] = new Color(inkAlpha, rimStrength, inkAlpha, inkAlpha);
            }
            else
            {
                data[y * size + x] = Color.Transparent;
            }
        }
    }

    tex.SetData(data);
    return tex;
}

private static Texture2D CreateCalligraphyEnsoTexture(int size)
{
    var tex = new Texture2D(Main.instance.GraphicsDevice, size, size, false, SurfaceFormat.Color);
    var data = new Color[size * size];
    float half = size * 0.5f;

    for (int y = 0; y < size; y++)
    {
        for (int x = 0; x < size; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            float angle = MathF.Atan2(dy, dx); // -Pi .. Pi

            // Нажим кисти: толстый в начале мазка, истончается к концу
            float strokeT = (angle + MathF.PI) / MathHelper.TwoPi;
            float brushWidth = MathHelper.Lerp(0.052f, 0.014f, MathF.Pow(strokeT, 0.8f));
            float wobble = 0.018f * MathF.Sin(angle * 5f + 0.9f) + 0.008f * MathF.Cos(angle * 11f);
            float targetR = 0.88f + wobble;

            float dRing = MathF.Abs(dist - targetR);
            if (dRing < brushWidth)
            {
                // Щетинки сухой кисти (продольные полосы вдоль окружности)
                float bristle = 0.65f + 0.35f * MathF.Sin((dist - targetR) * 260f + MathF.Sin(angle * 8f) * 3f);
                float profile = 1f - (dRing / brushWidth);
                float alpha = MathHelper.Clamp(profile * 1.4f * bristle, 0f, 1f);

                byte a = (byte)(alpha * 255f);
                data[y * size + x] = new Color(a, a, a, a);
            }
            else
            {
                data[y * size + x] = Color.Transparent;
            }
        }
    }

    tex.SetData(data);
    return tex;
}

/// <summary>
/// Рисует полноценную анимированную зону Sumi-e Ink Bleed с капиллярным растеканием
/// через HLSL-шейдер SumiInkBleed.
/// </summary>
public static void DrawSumiInkBlot(
    SpriteBatch sb,
    Vector2 screenCenter,
    float radiusPx,
    float seed,
    float spreadProgress,
    float fadeAlpha)
    {
        Effect? shader = GetSumiInkBleedShader();
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // Размер квада с запасом под капиллярные языки туши
        int quadSize = Math.Max(16, (int)(radiusPx * 2.55f));
        Rectangle destRect = new(
            (int)(screenCenter.X - quadSize * 0.5f),
            (int)(screenCenter.Y - quadSize * 0.5f),
            quadSize,
            quadSize
        );

        if (shader != null)
            {
            bool playerInInk = false;
            Vector2 playerUv = Vector2.Zero;
            Vector2 playerDrag = CovenantVisualSystem.ActiveInkPlayerDrag;

            Player lp = Main.LocalPlayer;
            if (lp != null && lp.active && CovenantVisualSystem.TryGetActiveInkPool(out Vector2 poolWorldPos, out float poolWorldRadius))
            {
                playerInInk = Vector2.DistanceSquared(lp.MountedCenter, poolWorldPos) <= poolWorldRadius * poolWorldRadius;
                // Размер квада в мире = poolWorldRadius * 2.55f, полуразмер = poolWorldRadius * 1.275f
                float quadHalfWorld = Math.Max(16f, poolWorldRadius * 1.275f);
                playerUv = (lp.MountedCenter - poolWorldPos) / quadHalfWorld;
            }

            shader.Parameters["uPlayerInside"]?.SetValue(playerInInk ? 1f : 0f);
            shader.Parameters["uPlayerUv"]?.SetValue(playerUv);
            shader.Parameters["uPlayerDrag"]?.SetValue(playerDrag);
            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uSpread"]?.SetValue(MathHelper.Clamp(spreadProgress, 0.05f, 1f));
            shader.Parameters["uFade"]?.SetValue(MathHelper.Clamp(fadeAlpha, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uInkColor"]?.SetValue(new Vector3(0.035f, 0.008f, 0.018f));
            shader.Parameters["uRimColor"]?.SetValue(new Vector3(0.78f, 0.06f, 0.16f));

            // Переключаем SpriteBatch в режим шейдера с LinearClamp, затем возвращаем стандартный UI-батчинг
            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader,
                Main.UIScaleMatrix
            );

            sb.Draw(pixel, destRect, Color.White);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.UIScaleMatrix
            );
        }
        else
        {
            // Мягкий фоллбэк до компиляции .xnb
            Texture2D bloom = SoftBloomCircle;
            sb.Draw(
                bloom,
                screenCenter,
                null,
                Surface(new Color(10, 2, 6), 0.78f * fadeAlpha),
                0f,
                bloom.Size() * 0.5f,
                (radiusPx * 2.1f) / bloom.Width,
                SpriteEffects.None,
                0f
            );
        }
    }
    private static Effect? GetSumiInkBleedShader()
    {
        if (_sumiInkBleedShader != null && !_sumiInkBleedShader.IsDisposed)
            return _sumiInkBleedShader;

        if (_sumiInkBleedChecked)
            return null;

        _sumiInkBleedChecked = true;

        try
        {
            const string fxbPath = "helluvia01/Content/Effects/SumiInkBleed.fxb";
            if (ModContent.FileExists(fxbPath))
            {
                byte[] bytecode = ModContent.GetFileBytes(fxbPath);
                _sumiInkBleedShader = new Effect(Main.graphics.GraphicsDevice, bytecode);
            }
        }
        catch (Exception ex)
        {
            ModContent.GetInstance<helluvia01>().Logger.Warn($"Failed to load SumiInkBleed.fxb: {ex.Message}");
        }

        return _sumiInkBleedShader;
    }
    private static Texture2D CreateCursedHexSealTexture(int size)
    {
        var tex = new Texture2D(Main.instance.GraphicsDevice, size, size, false, SurfaceFormat.Color);
        var data = new Color[size * size];
        float half = size * 0.5f;
        float aa = 2.0f / half; // Мягкое сглаживание кромки в 2 пикселя

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r > 1f)
                {
                    data[y * size + x] = Color.Transparent;
                    continue;
                }

                float angle = MathF.Atan2(dy, dx); // -Pi .. Pi
                float normA = (angle + MathF.PI) / MathHelper.TwoPi; // 0 .. 1

                float alpha = 0f;

                // 1. Внешнее и внутреннее несущие кольца печати
                float outerRing = 1f - MathHelper.Clamp((MathF.Abs(r - 0.80f) - 0.016f) / aa, 0f, 1f);
                float innerRing = 1f - MathHelper.Clamp((MathF.Abs(r - 0.62f) - 0.013f) / aa, 0f, 1f);
                alpha = Math.Max(alpha, Math.Max(outerRing, innerRing));

                // 2. 12 острых терновых шипов, торчащих наружу из внешнего кольца (r: 0.80 -> 0.98)
                float sector12 = (normA * 12f) % 1f;
                float spikeProfile = 1f - MathF.Abs(sector12 - 0.5f) * 2f; // 0..1 треугольный зуб
                float spikeMaxR = 0.80f + 0.18f * MathF.Pow(spikeProfile, 1.85f);
                if (r >= 0.79f && r <= spikeMaxR)
                {
                    float edgeSoft = MathHelper.Clamp((spikeMaxR - r) / aa, 0f, 1f);
                    alpha = Math.Max(alpha, edgeSoft);
                }

                // 3. Пояс перевёрнутых клиньев и шипов между кольцами (r: 0.62 .. 0.80)
                if (r > 0.62f && r < 0.80f)
                {
                    float bandT = (r - 0.62f) / 0.18f; // 0 у внутреннего кольца, 1 у внешнего
                    float sector24 = (normA * 24f) % 1f;
                    float triWave = 1f - MathF.Abs(sector24 - 0.5f) * 2f;

                    // Чередуем крупные клинья остриём внутрь и мелкие зубцы наружу
                    int cellIdx = (int)MathF.Floor(normA * 24f);
                    bool inwardWedge = (cellIdx % 2) == 0;
                    float wedgeMask = inwardWedge
                        ? (bandT - (1f - triWave * 0.92f))
                        : ((1f - bandT) - (1f - triWave * 0.78f));

                    if (wedgeMask > 0f)
                    {
                        float wedgeAlpha = MathHelper.Clamp(wedgeMask * 6f, 0f, 1f) * 0.88f;
                        alpha = Math.Max(alpha, wedgeAlpha);
                    }
                }

                byte a = (byte)(MathHelper.Clamp(alpha, 0f, 1f) * 255f);
                data[y * size + x] = new Color(a, a, a, a);
            }
        }

        tex.SetData(data);
        return tex;
    }
    private static Effect? GetDemonicSealShader()
{
    if (_demonicSealShader != null && !_demonicSealShader.IsDisposed)
        return _demonicSealShader;

    if (_demonicSealShaderChecked)
        return null;

    _demonicSealShaderChecked = true;

    try
    {
        const string fxbPath = "helluvia01/Content/Effects/DemonicRitualSeal.fxb";
        if (ModContent.FileExists(fxbPath))
            _demonicSealShader = new Effect(Main.graphics.GraphicsDevice, ModContent.GetFileBytes(fxbPath));
    }
    catch (Exception ex)
    {
        ModContent.GetInstance<helluvia01>().Logger.Warn($"Failed to load DemonicRitualSeal.fxb: {ex.Message}");
    }

    return _demonicSealShader;
}

private static Vector2? _pentagramTrueOrigin;

private static Vector2 GetPentagramTrueOrigin(Texture2D tex)
{
    if (_pentagramTrueOrigin.HasValue)
        return _pentagramTrueOrigin.Value;

    Color[] pixels = new Color[tex.Width * tex.Height];
    tex.GetData(pixels);

    int minX = tex.Width, maxX = 0;
    int minY = tex.Height, maxY = 0;

    for (int y = 0; y < tex.Height; y++)
    {
        for (int x = 0; x < tex.Width; x++)
        {
            if (pixels[y * tex.Width + x].A > 24)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
    }

    // Для правильной 5-конечной звезды (вершина строго вверх):
    // общая высота H = R * (1 + cos(36°)) = R * 1.809017, а центр описанной окружности
    // находится ровно на расстоянии R от верхней точки (minY).
    float centerX = (minX + maxX) * 0.5f;
    float radius = (maxY - minY) / 1.809017f;
    float centerY = minY + radius;

    _pentagramTrueOrigin = new Vector2(centerX, centerY);
    return _pentagramTrueOrigin.Value;
}

    /// <summary>
/// Рисует ритуальную демоническую печать на базе PNG + шейдера DemonicRitualSeal:
/// полупрозрачный центр, пульсирующее вращение, выступающие острия звезды и бегущая запись рун по кругу.
/// </summary>
    /// <summary>
/// Собирает трёхслойную демоническую печать:
/// 1. Внешний гладкий круг с готическими символами (100% opacity, чёрная заливка с багровой каймой).
/// 2. Внутренние алхимические символы (плавно проявляются от 0% до 10% opacity и обратно).
/// 3. Пятиконечная звезда с выступающими за круг остриями (вращается в обратную сторону и пульсирует).
/// </summary>
public static void DrawDemonicHexSeal(
    SpriteBatch sb,
    Vector2 screenCenter,
    float radiusPx,
    float rotation,
    float intensity,
    Color primaryColor,
    Color accentColor,
    bool blackOuterRing = true,
    bool includePentagram = false,
    Matrix? transformMatrix = null)
    {
        const string ringPath = "helluvia01/Content/Assets/Effects/DemonicSealOuterRing";
        const string starPath = "helluvia01/Content/Assets/Effects/DemonicSealPentagram";
        const string sigilsPath = "helluvia01/Content/Assets/Effects/DemonicSealSigils";

        if (!ModContent.HasAsset(ringPath))
            return;

        Texture2D ringTex = ModContent.Request<Texture2D>(ringPath).Value;
        Texture2D? starTex = includePentagram && ModContent.HasAsset(starPath)
            ? ModContent.Request<Texture2D>(starPath).Value
            : null;
        Texture2D? sigilsTex = ModContent.HasAsset(sigilsPath)
            ? ModContent.Request<Texture2D>(sigilsPath).Value
            : null;

        float time = Main.GlobalTimeWrappedHourly;

        // 1. Внешний круг: ровно по radiusPx, 100% opacity (умноженная на общую проявку кольца intensity)
        float ringScale = (radiusPx * 2.06f) / ringTex.Width;
        float ringAlpha = MathHelper.Clamp(intensity, 0f, 1f);

        // 2. Внутренние символы: плавная синусоида строго от 0% до 10% (0.00f .. 0.10f)
        float sigilWave = 0.5f + 0.5f * MathF.Sin(time * 1.35f);
        float sigilAlpha = (0.10f * sigilWave) * intensity;
        float sigilScale = (radiusPx * 1.72f) / (sigilsTex?.Width ?? 512f);
        Matrix activeMatrix = transformMatrix ?? Main.UIScaleMatrix;

        Effect? shader = GetDemonicSealShader();
        if (shader != null)
        {
            shader.Parameters["uTime"]?.SetValue(time);
            shader.Parameters["uCrimsonColor"]?.SetValue(primaryColor.ToVector3());
            shader.Parameters["uGoldColor"]?.SetValue(accentColor.ToVector3());

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader,
                activeMatrix
            );

            // Слой 1: Внутренние символы (0% -> 10% -> 0%)
            if (sigilsTex != null && sigilAlpha > 0.002f)
            {
                shader.Parameters["uAlpha"]?.SetValue(sigilAlpha);
                shader.Parameters["uBlackFill"]?.SetValue(0f);
                shader.Parameters["uScribeSpeed"]?.SetValue(0f);
                sb.Draw(sigilsTex, screenCenter, null, Color.White, rotation * 0.25f, sigilsTex.Size() * 0.5f, sigilScale, SpriteEffects.None, 0f);
            }

            // 2а. Собранная угольно-бордовая подложка без двоения
                shader.Parameters["uAlpha"]?.SetValue(ringAlpha * 0.80f);
                shader.Parameters["uBlackFill"]?.SetValue(blackOuterRing ? 1f : 0f);
                shader.Parameters["uScribeSpeed"]?.SetValue(0.24f);
                sb.Draw(ringTex, screenCenter, null, Color.White, rotation, ringTex.Size() * 0.5f, ringScale * 1.003f, SpriteEffects.None, 0f);

                // 2б. Насыщенный бордово-алый слой поверх
                shader.Parameters["uAlpha"]?.SetValue(ringAlpha * 0.68f);
                shader.Parameters["uBlackFill"]?.SetValue(0f);
                shader.Parameters["uScribeSpeed"]?.SetValue(0.24f);
                sb.Draw(ringTex, screenCenter, null, Color.White, rotation, ringTex.Size() * 0.5f, ringScale, SpriteEffects.None, 0f);

            // Слой 3 (опциональный): Звезда в противоход, если явно запрошена
            if (starTex != null)
            {
                float starPulse = 1f + 0.032f * MathF.Sin(time * 3.6f);
                Vector2 starOrigin = GetPentagramTrueOrigin(starTex);
                float starScale = (radiusPx * 1.56f * starPulse) / starTex.Width;
                float starRotation = -rotation * 0.42f;
                float starAlpha = MathHelper.Clamp(intensity * (0.62f + 0.18f * MathF.Sin(time * 3.6f)), 0f, 1f);

                shader.Parameters["uAlpha"]?.SetValue(starAlpha);
                shader.Parameters["uBlackFill"]?.SetValue(0f);
                shader.Parameters["uScribeSpeed"]?.SetValue(0f);
                sb.Draw(starTex, screenCenter, null, Color.White, starRotation, starOrigin, starScale, SpriteEffects.None, 0f);
            }

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                transformMatrix.HasValue ? Main.DefaultSamplerState : SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                activeMatrix
            );
        }
        else
        {
            // Фоллбэк без шейдера
            if (sigilsTex != null && sigilAlpha > 0.002f)
                sb.Draw(sigilsTex, screenCenter, null, Emission(primaryColor, sigilAlpha), rotation * 0.25f, sigilsTex.Size() * 0.5f, sigilScale, SpriteEffects.None, 0f);

            Color ringColor = blackOuterRing ? Surface(new Color(14, 4, 8), ringAlpha) : Emission(primaryColor, ringAlpha);
            sb.Draw(ringTex, screenCenter, null, ringColor, rotation, ringTex.Size() * 0.5f, ringScale, SpriteEffects.None, 0f);

            if (starTex != null)
            {
                float starPulse = 1f + 0.032f * MathF.Sin(time * 3.6f);
                Vector2 starOrigin = GetPentagramTrueOrigin(starTex);
                float starScale = (radiusPx * 1.56f * starPulse) / starTex.Width;
                float starRotation = -rotation * 0.42f;
                float starAlpha = MathHelper.Clamp(intensity * (0.62f + 0.18f * MathF.Sin(time * 3.6f)), 0f, 1f);
                sb.Draw(starTex, screenCenter, null, Emission(primaryColor, starAlpha), starRotation, starOrigin, starScale, SpriteEffects.None, 0f);
            }
        }
    }
    public static void DrawBlackCrimsonStar(
    SpriteBatch sb,
    Vector2 screenCenter,
    float rotation,
    float mainLengthPx,
    float crossLengthPx,
    float thicknessPx,
    float intensity,
    Color outerGlowColor,
    Color rimColor)
{
    Texture2D diamond = SoftSharpDiamond;
    Texture2D bloom = SoftBloomCircle;
    Vector2 diamondOrigin = diamond.Size() * 0.5f;
    Vector2 bloomOrigin = bloom.Size() * 0.5f;
    Color pitchBlack = new(10, 2, 4);

    float crossAngle = rotation + MathHelper.PiOver2;
    float crossThickness = thicknessPx * 0.82f;

    // 1. Мягкий центральный glow
    sb.Draw(bloom, screenCenter, null, Emission(outerGlowColor, 0.36f * intensity),
        0f, bloomOrigin, (mainLengthPx * 0.85f) / bloom.Width, SpriteEffects.None, 0f);

    // 2. Внешний багрово-алый ореол основного (радиального) луча
    sb.Draw(diamond, screenCenter, null, Emission(rimColor, 0.85f * intensity),
        rotation, diamondOrigin, new Vector2((mainLengthPx * 1.10f) / diamond.Width, (thicknessPx * 1.42f) / diamond.Height), SpriteEffects.None, 0f);

    // 3. Внешний багрово-алый ореол поперечного "крыла" (вдоль обода)
    sb.Draw(diamond, screenCenter, null, Emission(rimColor, 0.82f * intensity),
        crossAngle, diamondOrigin, new Vector2((crossLengthPx * 1.12f) / diamond.Width, (crossThickness * 1.42f) / diamond.Height), SpriteEffects.None, 0f);

    // 4. Глубоко-чёрное тело основного луча
    sb.Draw(diamond, screenCenter, null, Surface(pitchBlack, 0.96f * intensity),
        rotation, diamondOrigin, new Vector2(mainLengthPx / diamond.Width, thicknessPx / diamond.Height), SpriteEffects.None, 0f);

    // 5. Глубоко-чёрное тело поперечного "крыла"
    sb.Draw(diamond, screenCenter, null, Surface(pitchBlack, 0.95f * intensity),
        crossAngle, diamondOrigin, new Vector2(crossLengthPx / diamond.Width, crossThickness / diamond.Height), SpriteEffects.None, 0f);
}
/// <summary>
/// Рисует ангельское кольцо проверки реакции с секторной зоной попадания и серафическим крестом-указателем.
/// Принимает экранные координаты screenCenter.
/// </summary>
public static void DrawAngelicSkillCheck(
    SpriteBatch sb,
    Vector2 screenCenter,
    float progress,
    float needleAngle,
    float zoneAngle,
    float zoneArcDegrees,
    bool needleInZone)
{
    Texture2D bloom = SoftBloomCircle;
    Texture2D diamond = SoftSharpDiamond;
    Texture2D runeRing = SeraphicRuneRing;

    Vector2 bloomOrigin = bloom.Size() * 0.5f;
    Vector2 diamondOrigin = diamond.Size() * 0.5f;
    Vector2 runeOrigin = runeRing.Size() * 0.5f;

    float time = Main.GlobalTimeWrappedHourly;
    float ringR = 68f;
    float remain = 1f - MathHelper.Clamp(progress, 0f, 1f);

    Color skyBlue = new(115, 235, 255);
    Color brightCyan = new(195, 255, 255);
    Color gold = new(255, 210, 75);
    Color deepNavy = new(6, 14, 34);

    // 1. Мягкий небесный ореол на фоне
    sb.Draw(bloom, screenCenter, null, Emission(skyBlue, 0.24f),
        0f, bloomOrigin, (ringR * 2.65f) / bloom.Width, SpriteEffects.None, 0f);

    // 2. Вращающееся руническое кольцо (приглушённое, чтобы не перебивать зону успеха и стрелку)
    float runeScale = (ringR * 2.26f) / runeRing.Width;
    sb.Draw(runeRing, screenCenter, null, Surface(deepNavy, 0.78f),
        time * 0.45f, runeOrigin, runeScale * 1.03f, SpriteEffects.None, 0f);
    sb.Draw(runeRing, screenCenter, null, Emission(gold, 0.42f),
        time * 0.45f, runeOrigin, runeScale, SpriteEffects.None, 0f);

    // 3. Основной двойной обод трека + внутреннее кольцо таймера
    DrawProceduralRing(sb, diamond, screenCenter, ringR, 5.2f, Surface(deepNavy, 0.92f), 56);
    DrawProceduralRing(sb, diamond, screenCenter, ringR, 2.0f, Emission(gold, 0.65f), 56);
    DrawProceduralRing(sb, diamond, screenCenter, ringR * MathHelper.Lerp(0.42f, 0.84f, remain), 1.6f,
        Emission(Color.Lerp(new Color(255, 75, 85), skyBlue, remain), 0.72f), 40);

    // 4. Дуга зоны попадания (защита: если переданы радианы <= 2π, не переводим повторно через ToRadians)
    float totalArcRad = zoneArcDegrees <= MathHelper.TwoPi
        ? Math.Max(0.18f, zoneArcDegrees)
        : MathHelper.ToRadians(zoneArcDegrees);
    float halfArc = totalArcRad * 0.5f;

    Color zoneCoreCol = needleInZone
        ? brightCyan
        : Color.Lerp(skyBlue, gold, 0.35f);
    float zonePulse = needleInZone ? 1.0f : (0.85f + 0.15f * MathF.Sin(time * 12f));

    // Фоновое свечение за центром дуги
    Vector2 zoneMidPos = screenCenter + zoneAngle.ToRotationVector2() * ringR;
    sb.Draw(bloom, zoneMidPos, null, Emission(skyBlue, needleInZone ? 0.65f : 0.38f),
        0f, bloomOrigin, 44f / bloom.Width, SpriteEffects.None, 0f);

    const int arcSegs = 22;
    for (int s = 0; s < arcSegs; s++)
    {
        float t1 = MathHelper.Lerp(-halfArc, halfArc, s / (float)arcSegs);
        float t2 = MathHelper.Lerp(-halfArc, halfArc, (s + 1) / (float)arcSegs);
        Vector2 p1 = screenCenter + (zoneAngle + t1).ToRotationVector2() * ringR;
        Vector2 p2 = screenCenter + (zoneAngle + t2).ToRotationVector2() * ringR;

        // Тёмная контрастная подложка под дугой
        DrawProceduralSegment(sb, diamond, p1, p2, 13.5f, Surface(deepNavy, 0.96f));
        // Широкий небесно-золотой ореол дуги
        DrawProceduralSegment(sb, diamond, p1, p2, 8.8f, Emission(zoneCoreCol, 0.85f * zonePulse));
        // Яркое белоснежное ядро дуги
        DrawProceduralSegment(sb, diamond, p1, p2, 3.6f, Emission(Color.White, 0.95f * zonePulse));
    }

    // Яркие радиальные отсечки по краям зоны попадания (чтобы чётко видеть вход и выход)
    for (int edge = -1; edge <= 1; edge += 2)
    {
        float edgeAngle = zoneAngle + halfArc * edge;
        Vector2 edgeDir = edgeAngle.ToRotationVector2();
        Vector2 innerPt = screenCenter + edgeDir * (ringR - 8f);
        Vector2 outerPt = screenCenter + edgeDir * (ringR + 8f);
        DrawProceduralSegment(sb, diamond, innerPt, outerPt, 4.5f, Surface(deepNavy, 0.95f));
        DrawProceduralSegment(sb, diamond, innerPt, outerPt, 2.4f, Emission(brightCyan, 1.0f));
    }

    // 5. Серафический крест-указатель с длинным радиальным клинком
    Vector2 needleDir = needleAngle.ToRotationVector2();
    Vector2 needlePerp = new(-needleDir.Y, needleDir.X);
    Vector2 crossCenter = screenCenter + needleDir * ringR;

    Color crossGlow = needleInZone ? brightCyan : new Color(255, 225, 110);
    float innerTail = needleInZone ? 22f : 18f;
    float outerTip = needleInZone ? 16f : 13f;
    float crossSpan = needleInZone ? 26f : 22f;
    float thick = needleInZone ? 10.5f : 8.5f;

    // Вспышка за указателем
    sb.Draw(bloom, crossCenter, null, Emission(crossGlow, needleInZone ? 0.78f : 0.48f),
        0f, bloomOrigin, 46f / bloom.Width, SpriteEffects.None, 0f);

    Vector2 radialStart = crossCenter - needleDir * innerTail;
    Vector2 radialEnd = crossCenter + needleDir * outerTip;
    Vector2 perpStart = crossCenter - needlePerp * (crossSpan * 0.5f);
    Vector2 perpEnd = crossCenter + needlePerp * (crossSpan * 0.5f);

    // Контрастная тёмная обводка креста
    DrawProceduralSegment(sb, diamond, radialStart - needleDir * 2f, radialEnd + needleDir * 2f,
        thick * 1.48f, Surface(deepNavy, 0.98f));
    DrawProceduralSegment(sb, diamond, perpStart - needlePerp * 2f, perpEnd + needlePerp * 2f,
        thick * 1.25f, Surface(deepNavy, 0.98f));

    // Яркое тело креста
    DrawProceduralSegment(sb, diamond, radialStart, radialEnd,
        thick, Emission(crossGlow, 1.0f));
    DrawProceduralSegment(sb, diamond, perpStart, perpEnd,
        thick * 0.82f, Emission(crossGlow, 0.96f));

    // Белоснежное ядро креста
    DrawProceduralSegment(sb, diamond, crossCenter - needleDir * (innerTail * 0.75f), crossCenter + needleDir * (outerTip * 0.75f),
        thick * 0.40f, Color.White);
    DrawProceduralSegment(sb, diamond, crossCenter - needlePerp * (crossSpan * 0.36f), crossCenter + needlePerp * (crossSpan * 0.36f),
        thick * 0.32f, Color.White);
}

private static void DrawProceduralSegment(SpriteBatch sb, Texture2D diamond, Vector2 start, Vector2 end, float thickness, Color color)
{
    Vector2 diff = end - start;
    float len = diff.Length();
    if (len <= 0.1f)
        return;

    sb.Draw(diamond, (start + end) * 0.5f, null, color, diff.ToRotation(),
        diamond.Size() * 0.5f, new Vector2(len / diamond.Width, thickness / diamond.Height), SpriteEffects.None, 0f);
}

private static void DrawProceduralRing(SpriteBatch sb, Texture2D diamond, Vector2 center, float radius, float thickness, Color color, int segments)
{
    for (int i = 0; i < segments; i++)
    {
        float a1 = MathHelper.TwoPi * i / segments;
        float a2 = MathHelper.TwoPi * (i + 1) / segments;
        DrawProceduralSegment(sb, diamond, center + a1.ToRotationVector2() * radius, center + a2.ToRotationVector2() * radius, thickness, color);
    }
}
public static Effect? EdgeDepthShader => GetShader("helluvia01/Content/Effects/EdgeDepthWarp");

    /// <summary>
    /// Растягивает периферию экрана в перспективу вокруг worldCenter, оставляя центр нетронутым (эффект глубины/скорости).
    /// </summary>
    public static bool ApplyEdgeDepthPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float strength,
        float radius = 1.25f)
    {
        if (Main.dedServ || strength <= 0.003f)
            return false;

        Effect? shader = EdgeDepthShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 centerUV = new(
            (screenPos.X + padX) / Math.Max(1f, source.Width),
            (screenPos.Y + padY) / Math.Max(1f, source.Height)
        );
        Vector2 aspect = new(source.Width / (float)Math.Max(1, source.Height), 1f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(centerUV);
        shader.Parameters["uAspect"]?.SetValue(aspect);
        shader.Parameters["uStrength"]?.SetValue(strength);
        shader.Parameters["uRadius"]?.SetValue(radius);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }
    public static Effect? JudasTwinShader => GetShader("helluvia01/Content/Effects/JudasShadowTwin");

    /// <summary>
    /// Рисует теневую сущность с шейдером струящейся тьмы и фоновым излучением бездны.
    /// </summary>
    public static void DrawAbyssalShadowAvatar(
        SpriteBatch sb,
        Texture2D avatarTex,
        Vector2 screenCenter,
        float scale,
        float rotation,
        float veilProgress,
        float opacity,
        Color darkColor,
        Color rimColor,
        float hitFlash = 0f,
        SpriteEffects effects = SpriteEffects.None)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float manifest = 1f - MathHelper.Clamp(veilProgress, 0f, 1f);

        // 1. Фоновая аура поглощения света (чёрная дымка + багровое излучение тьмы)
        Texture2D bloom = SoftBloomCircle;
        float auraDiam = avatarTex.Width * scale * (1.42f + 0.08f * MathF.Sin(time * 6f));
        sb.Draw(
            bloom, screenCenter, null,
            Surface(darkColor, 0.85f * opacity * manifest),
            0f, bloom.Size() * 0.5f, (auraDiam * 1.15f) / bloom.Width,
            SpriteEffects.None, 0f
        );
        sb.Draw(
            bloom, screenCenter, null,
            Emission(rimColor, 0.42f * opacity * manifest),
            0f, bloom.Size() * 0.5f, auraDiam / bloom.Width,
            SpriteEffects.None, 0f
        );

        // 2. Спрайт демона-тени с шейдером
        Effect? shader = JudasTwinShader;
        // 1б. Сходящие дымные слои тьмы по контуру спрайта
        Vector2 origin = avatarTex.Size() * 0.5f;
        Vector2 drawScale = new(scale * (1f - veilProgress * 0.25f), scale * (1f + veilProgress * 0.38f));

        for (int w = 0; w < 2; w++)
        {
            float phase = time * 4.2f + w * MathHelper.Pi;
            Vector2 wispOffset = new(MathF.Cos(phase) * 3.5f, MathF.Sin(phase * 1.3f) * 3f - 2f);
            sb.Draw(
                avatarTex,
                screenCenter + wispOffset,
                null,
                Surface(darkColor, 0.34f * opacity * manifest),
                rotation + MathF.Sin(phase) * 0.04f,
                origin,
                drawScale * 1.12f,
                effects,
                0f
            );
        }


        if (shader != null)
        {
            Viewport vp = Main.graphics.GraphicsDevice.Viewport;
            Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
            Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

            shader.Parameters["uTransformMatrix"]?.SetValue(transform);
            shader.Parameters["uTime"]?.SetValue(time);
            shader.Parameters["uVeil"]?.SetValue(MathHelper.Clamp(veilProgress, 0f, 1f));
            shader.Parameters["uOpacity"]?.SetValue(opacity);
            shader.Parameters["uHitFlash"]?.SetValue(hitFlash);
            shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            shader.Parameters["uRimColor"]?.SetValue(rimColor.ToVector3());

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                shader,
                Main.GameViewMatrix.TransformationMatrix
            );

            sb.Draw(avatarTex, screenCenter, null, Color.White, rotation, origin, drawScale, effects, 0f);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }
        else
        {
            sb.Draw(avatarTex, screenCenter, null, Surface(darkColor, 0.92f * opacity * manifest),
                rotation, origin, drawScale, effects, 0f);
        }
    }
    public static void DrawUltraHDLightning(
        SpriteBatch sb,
        Vector2 startScreenPos,
        Vector2 endScreenPos,
        float seed,
        float thicknessPx,
        float maxDisplacementPx,
        float opacity,
        Color darkShadowColor,
        Color primaryGlowColor,
        Color coreColor,
        bool spawnBranches = true,
        float sagPx = 0f,
        float tetherTime = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;
        if (float.IsNaN(startScreenPos.X) || float.IsNaN(startScreenPos.Y)
        || float.IsNaN(endScreenPos.X) || float.IsNaN(endScreenPos.Y))
        return;

        Vector2 delta = endScreenPos - startScreenPos;
        float dist = delta.Length();
        if (dist < 8f)
            return;

        Vector2 dir = delta / dist;
        Vector2 perp = new(-dir.Y, dir.X);

        const int segments = 16;
        Span<Vector2> pts = stackalloc Vector2[segments + 1];
        pts[0] = startScreenPos;
        pts[segments] = endScreenPos;

        for (int i = 1; i < segments; i++)
        {
            float t = i / (float)segments;
            float envelope = MathF.Sin(t * MathHelper.Pi);

            float coarse = (Hash01(seed + i * 3.17f) - 0.5f) * 2f;
            float medium = (Hash01(seed * 1.7f + i * 7.91f) - 0.5f) * 2f;
            float fine = (Hash01(seed * 2.9f + i * 15.31f) - 0.5f) * 2f;

            float offset = (coarse * 0.58f + medium * 0.28f + fine * 0.14f) * maxDisplacementPx * envelope;

            // Если задан провис нити (sagPx > 0), молния изгибается вдоль траектории нити
            Vector2 spinePos = sagPx > 0.01f
                ? EvaluateVoidTetherPoint(startScreenPos, endScreenPos, t, tetherTime, sagPx)
                : Vector2.Lerp(startScreenPos, endScreenPos, t);

            pts[i] = spinePos + perp * offset;
        }

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        for (int i = 0; i < segments; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[i + 1];
            Vector2 seg = b - a;
            float len = seg.Length();
            if (len < 0.4f)
                continue;

            float rot = seg.ToRotation();
            Vector2 mid = (a + b) * 0.5f;
            float tMid = (i + 0.5f) / segments;
            float taper = 0.72f + 0.28f * MathF.Sin(tMid * MathHelper.Pi);
            float w = thicknessPx * taper;
            float drawLen = len * 1.28f;

            sb.Draw(diamond, mid, null, Surface(darkShadowColor, 0.88f * opacity),
                rot, diamondOrigin, new Vector2(drawLen / diamond.Width, (w * 2.35f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(primaryGlowColor, 0.96f * opacity),
                rot, diamondOrigin, new Vector2(drawLen / diamond.Width, (w * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(coreColor, 1.0f * opacity),
                rot, diamondOrigin, new Vector2((len * 1.18f) / diamond.Width, Math.Max(1.35f, w * 0.36f) / diamond.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, startScreenPos, null, Emission(primaryGlowColor, 0.65f * opacity),
            0f, bloom.Size() * 0.5f, (thicknessPx * 4.5f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, endScreenPos, null, Emission(primaryGlowColor, 0.75f * opacity),
            0f, bloom.Size() * 0.5f, (thicknessPx * 5.2f) / bloom.Width, SpriteEffects.None, 0f);

        if (!spawnBranches)
            return;

        float baseAngle = delta.ToRotation();
        for (int bIdx = 0; bIdx < 2; bIdx++)
        {
            float bSeed = seed + 41.3f * (bIdx + 1);
            int nodeIdx = Math.Clamp((int)(3 + Hash01(bSeed) * (segments - 7)), 3, segments - 4);
            Vector2 branchStart = pts[nodeIdx];

            // Острый угол отклонения (±22°..38° от оси нити), чтобы ветка шла рядом со стволом, а не в пол
            float sideSign = bIdx == 0 ? 1f : -1f;
            float branchAngle = baseAngle + sideSign * (0.38f + Hash01(bSeed + 5.4f) * 0.28f);
            float branchLen = Math.Min(dist * (0.18f + Hash01(bSeed + 8.7f) * 0.14f), 36f);
            Vector2 branchEnd = branchStart + branchAngle.ToRotationVector2() * branchLen;

            DrawUltraHDLightning(
                sb, branchStart, branchEnd, bSeed + 13.7f,
                thicknessPx * 0.52f, maxDisplacementPx * 0.35f, opacity * 0.80f,
                darkShadowColor, primaryGlowColor, coreColor,
                spawnBranches: false
            );
        }
    }

    public static void DrawUltraHDLightningCluster(
        SpriteBatch sb,
        Vector2 startScreenPos,
        Vector2 endScreenPos,
        float time,
        float opacity,
        Color darkColor,
        Color crimsonColor,
        Color coreColor,
        float sagPx = 34f)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        Vector2 delta = endScreenPos - startScreenPos;
        float dist = delta.Length();
        if (dist < 10f)
            return;

        Vector2 perp = new(-delta.Y / dist, delta.X / dist);

        float tickA = MathF.Floor(time * 20f);
        DrawUltraHDLightning(
            sb, startScreenPos, endScreenPos,
            seed: tickA * 3.71f,
            thicknessPx: 4.0f,
            maxDisplacementPx: Math.Clamp(dist * 0.20f, 12f, 32f),
            opacity: opacity,
            darkShadowColor: darkColor,
            primaryGlowColor: crimsonColor,
            coreColor: coreColor,
            spawnBranches: true,
            sagPx: sagPx,
            tetherTime: time
        );

        float strobe = MathF.Sin(time * 13.5f + 0.9f);
        if (strobe > -0.1f)
        {
            float fadeB = MathHelper.Clamp((strobe + 0.1f) / 1.1f, 0f, 1f);
            float tickB = MathF.Floor(time * 24f);
            float side = Hash01(tickB * 1.9f) > 0.5f ? 1f : -1f;

            DrawUltraHDLightning(
                sb,
                startScreenPos + perp * (side * 4f),
                endScreenPos + perp * (side * 8f),
                seed: tickB * 6.13f + 19f,
                thicknessPx: 2.6f,
                maxDisplacementPx: Math.Clamp(dist * 0.28f, 16f, 42f),
                opacity: opacity * 0.78f * fadeB,
                darkShadowColor: darkColor,
                primaryGlowColor: crimsonColor,
                coreColor: coreColor,
                spawnBranches: false,
                sagPx: sagPx * 1.12f,
                tetherTime: time + 0.15f
            );
        }
    }
    private static float Hash01(float n)
    {
        float x = MathF.Sin(n * 127.1f) * 43758.5453f;
        return x - MathF.Floor(x);
    }
    /// <summary>
    /// Вычисляет точку на провисающей и колышущейся нити тьмы (t от 0 до 1).
    /// </summary>
    public static Vector2 EvaluateVoidTetherPoint(Vector2 start, Vector2 end, float t, float time, float sagPx = 34f)
    {
        Vector2 linear = Vector2.Lerp(start, end, t);
        float arch = MathF.Sin(t * MathHelper.Pi); // 0 на концах, 1 в центре

        // Естественное гравитационное провисание вниз + живая волна по длине нити
        float gravitySag = sagPx * arch;
        float wave = MathF.Sin(t * 7.5f - time * 5.2f) * (9f * arch);

        Vector2 dir = (end - start).SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);

        return linear + new Vector2(0f, gravitySag) + perp * wave;
    }

    /// <summary>
    /// Рисует свободную, провисающую нить живой тьмы с тёмно-багровым ядром.
    /// </summary>
    public static void DrawVoidSlackTether(
        SpriteBatch sb,
        Vector2 startScreen,
        Vector2 endScreen,
        float time,
        float opacity,
        Color darkColor,
        Color crimsonColor,
        float sagPx = 34f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        const int segments = 18;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;

        Vector2 prev = EvaluateVoidTetherPoint(startScreen, endScreen, 0f, time, sagPx);
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector2 curr = EvaluateVoidTetherPoint(startScreen, endScreen, t, time, sagPx);
            Vector2 seg = curr - prev;
            float len = seg.Length();

            if (len > 0.3f)
            {
                float rot = seg.ToRotation();
                Vector2 mid = (prev + curr) * 0.5f;
                float swell = 0.75f + 0.45f * MathF.Sin(t * MathHelper.Pi);

                // Внешняя дымная оболочка нити
                sb.Draw(
                    diamond, mid, null,
                    Surface(darkColor, 0.85f * opacity),
                    rot, origin,
                    new Vector2((len * 1.35f) / diamond.Width, (11f * swell) / diamond.Height),
                    SpriteEffects.None, 0f
                );

                // Тонкая багровая жила внутри
                sb.Draw(
                    diamond, mid, null,
                    Emission(crimsonColor, 0.55f * opacity),
                    rot, origin,
                    new Vector2((len * 1.25f) / diamond.Width, (3.2f * swell) / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            prev = curr;
        }
    }

    /// <summary>
    /// Рисует парящие вокруг сущности небольшие адские глифы/руны.
    /// </summary>
    public static void DrawOrbitingHellGlyphs(
        SpriteBatch sb,
        Vector2 centerScreen,
        float radiusPx,
        float time,
        float opacity,
        Color darkColor,
        Color crimsonColor)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        Texture2D diamond = SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;
        const int glyphCount = 4;

        for (int g = 0; g < glyphCount; g++)
        {
            float orbitAngle = time * 1.35f + g * (MathHelper.TwoPi / glyphCount);
            float radialPulse = radiusPx + MathF.Sin(time * 3.2f + g * 1.7f) * 6f;

            // Слегка сплюснутая орбита для объёма
            Vector2 offset = new(
                MathF.Cos(orbitAngle) * radialPulse,
                MathF.Sin(orbitAngle) * (radialPulse * 0.78f)
            );
            Vector2 pos = centerScreen + offset;

            float glyphAlpha = opacity * (0.65f + 0.35f * MathF.Sin(time * 6f + g * 2.1f));
            float spin = -time * 2.2f + g;
            float size = 9.5f;

            // Рисуем оккультный знак из 3 пересекающихся клинков (перевёрнутый крест + диагональ)
            for (int stroke = 0; stroke < 3; stroke++)
            {
                float strokeRot = spin + stroke * (MathHelper.Pi / 3f);
                float strokeLen = stroke == 0 ? size * 1.35f : size * 0.95f;
                Vector2 strokeOffset = stroke == 1 ? new Vector2(0f, -2.5f).RotatedBy(spin) : Vector2.Zero;

                sb.Draw(
                    diamond, pos + strokeOffset, null,
                    Surface(darkColor, 0.85f * glyphAlpha),
                    strokeRot, origin,
                    new Vector2(strokeLen / diamond.Width, 3.6f / diamond.Height),
                    SpriteEffects.None, 0f
                );
                sb.Draw(
                    diamond, pos + strokeOffset, null,
                    Emission(crimsonColor, 0.95f * glyphAlpha),
                    strokeRot, origin,
                    new Vector2((strokeLen * 0.85f) / diamond.Width, 1.6f / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
    }

    /// <summary>
    /// Рисует перспективный сатанинский круг с вписанной перевёрнутой пентаграммой
    /// в точке вылета снаряда (сжатый вдоль оси выстрела для 3D-эффекта портала).
    /// </summary>
    public static void DrawOccultPentagramSeal(
        SpriteBatch sb,
        Vector2 screenCenter,
        float radiusPx,
        float aimRotation,
        float spinRotation,
        float opacity,
        Color darkColor,
        Color crimsonColor,
        Color coreColor,
        float flashProgress = 0f,
        OccultSealProfile? profile = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 2f)
            return;

        OccultSealProfile p = profile ?? OccultSealProfile.Default;
        float foreshorten = p.Foreshorten;

        Vector2 ProjectPoint(float localAngle, float r)
        {
            float a = localAngle + spinRotation;
            Vector2 local = new(MathF.Cos(a) * r * foreshorten, MathF.Sin(a) * r);
            return screenCenter + local.RotatedBy(aimRotation);
        }

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 origin = diamond.Size() * 0.5f;

        // Фоновая тень разрыва пространства, чтобы печать читалась на светлом фоне
        sb.Draw(
            bloom, screenCenter, null,
            Surface(darkColor, 0.72f * opacity),
            aimRotation, bloom.Size() * 0.5f,
            new Vector2((radiusPx * 2.1f * foreshorten) / bloom.Width, (radiusPx * 2.1f) / bloom.Height),
            SpriteEffects.None, 0f
        );

        // 1. Внешнее и внутреннее кольца печати (24 сегмента)
        const int ringSegs = 24;
        for (int ringIdx = 0; ringIdx < 2; ringIdx++)
        {
            float r = ringIdx == 0 ? radiusPx : radiusPx * 0.82f;
            float thick = ringIdx == 0 ? p.RingThickness : p.RingThickness * 0.62f;

            Vector2 prev = ProjectPoint(0f, r);
            for (int i = 1; i <= ringSegs; i++)
            {
                float ang = (i / (float)ringSegs) * MathHelper.TwoPi;
                Vector2 curr = ProjectPoint(ang, r);
                Vector2 seg = curr - prev;
                float len = seg.Length();

                if (len > 0.2f)
                {
                    float rot = seg.ToRotation();
                    Vector2 mid = (prev + curr) * 0.5f;

                    sb.Draw(diamond, mid, null, Surface(darkColor, 0.85f * opacity),
                        rot, origin, new Vector2((len * 1.25f) / diamond.Width, (thick * 2.1f) / diamond.Height),
                        SpriteEffects.None, 0f);
                    sb.Draw(diamond, mid, null, Emission(crimsonColor, 0.95f * opacity),
                        rot, origin, new Vector2((len * 1.2f) / diamond.Width, thick / diamond.Height),
                        SpriteEffects.None, 0f);
                }
                prev = curr;
            }
        }

        // 2. Вписанная 5-конечная пентаграмма (0 -> 2 -> 4 -> 1 -> 3 -> 0)
        Span<Vector2> starVerts = stackalloc Vector2[5];
        for (int v = 0; v < 5; v++)
        {
            float vAngle = v * (MathHelper.TwoPi / 5f);
            starVerts[v] = ProjectPoint(vAngle, radiusPx * 0.96f);
        }

        int[] starOrder = { 0, 2, 4, 1, 3, 0 };
        float starThick = p.PentagramThickness;
        for (int s = 0; s < 5; s++)
        {
            Vector2 a = starVerts[starOrder[s]];
            Vector2 b = starVerts[starOrder[s + 1]];
            Vector2 seg = b - a;
            float len = seg.Length();
            if (len < 0.5f)
                continue;

            float rot = seg.ToRotation();
            Vector2 mid = (a + b) * 0.5f;

            sb.Draw(diamond, mid, null, Surface(darkColor, 0.90f * opacity),
                rot, origin, new Vector2((len * 1.08f) / diamond.Width, (starThick * 2.05f) / diamond.Height),
                SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(crimsonColor, 1.0f * opacity),
                rot, origin, new Vector2((len * 1.05f) / diamond.Width, starThick / diamond.Height),
                SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(coreColor, 0.85f * opacity),
                rot, origin, new Vector2(len / diamond.Width, (starThick * 0.4f) / diamond.Height),
                SpriteEffects.None, 0f);
        }

        // 3. Вспышка прорыва портала поверх печати в момент выстрела
        float clampedFlash = MathHelper.Clamp(flashProgress, 0f, 1f);
        if (clampedFlash > 0.01f && p.FlashIntensity > 0.01f)
        {
            float fPow = clampedFlash * clampedFlash;
            float flareSize = radiusPx * p.FlashScaleMult * fPow;

            sb.Draw(
                bloom, screenCenter, null,
                Emission(crimsonColor, Math.Min(1f, 0.85f * p.FlashIntensity * fPow)),
                0f, bloom.Size() * 0.5f, (flareSize * 1.1f) / bloom.Width,
                SpriteEffects.None, 0f
            );
            DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: aimRotation,
                progress: 0.18f,
                maxLengthPx: flareSize,
                maxThicknessPx: 9f * p.FlashIntensity * fPow,
                darkColor: darkColor,
                glowColor: crimsonColor,
                coreColor: coreColor,
                opacity: Math.Min(1f, fPow * p.FlashIntensity),
                crossRatio: 0.65f
            );
        }
    }
    /// <summary>
    /// Рисует зеркальный взмах ближнего боя двойника: шейдерный SwingTrail + теневой силуэт клинка.
    /// </summary>
    public static void DrawShadowMeleeSlash(
        SpriteBatch sb,
        Texture2D? weaponTex,
        int itemType,
        int stroke,
        float handedness,
        Vector2 twinWorldPos,
        float aimRotation,
        float swingProgress,
        int swingDirection,
        float reachPx,
        Color darkColor,
        Color crimsonColor)
    {
        if (Main.dedServ || swingProgress <= 0f || swingProgress >= 1f)
            return;

        MeleeWeaponProfile? profile = itemType > 0 ? MeleeWeaponProfile.For(itemType) : null;
        float currentAngle;
        int activeSwingDir = swingDirection;
        float trailFade = 0f;
        float dynamicArc = 2.6f;
        float dynamicTilt = 0.22f;
        Vector2? grip = profile?.Grip;
        float tipAngle = profile?.TipAngle ?? -MathHelper.PiOver4;
        Vector2 scale2D = Vector2.One;

        if (profile != null && stroke >= 0)
        {
            bool isAlternate = profile.Alternate != null && stroke == profile.ComboCount;
            MeleeStroke move = isAlternate ? profile.Alternate! : profile.Primary(stroke);

            currentAngle = aimRotation + move.AngleAt(swingProgress) * handedness;

            float swept = (move.AngleAt(move.End) - move.AngleAt(move.Start)) * handedness;
            if (swept != 0f)
                activeSwingDir = Math.Sign(swept);

            float span = Math.Max(0.001f, move.End - move.Start);
            float cutT = MathHelper.Clamp((swingProgress - move.Start) / span, 0f, 1f);

            if (swingProgress >= move.Start)
            {
                float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((swingProgress - move.Start) / 0.12f, 0f, 1f));
                float fadeOut = swingProgress <= move.End
                    ? 1f
                    : 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((swingProgress - move.End) / 0.14f, 0f, 1f));
                trailFade = fadeIn * fadeOut;

                float currentSwept = MathF.Abs((move.AngleAt(Math.Min(swingProgress, move.End)) - move.AngleAt(move.Start)) * handedness);
                float maxArc = (move.SwingTrail ?? profile.SwingTrail)?.ArcLengthRadians ?? 3.4f;
                dynamicArc = Math.Min(Math.Max(0.15f, currentSwept), maxArc) * fadeOut;
            }

            float rawTilt = move.PerspectiveTilt;
            if (rawTilt > 0f)
            {
                float plane = MathF.Sin(cutT * MathHelper.Pi);
                dynamicTilt = Math.Clamp(rawTilt, 0f, 0.85f) * plane;
                scale2D = new Vector2(1f + dynamicTilt * 0.18f, 1f - dynamicTilt);
            }
        }
        else
        {
            float ease = 1f - MathF.Pow(1f - swingProgress, 2.2f);
            float halfArc = 1.95f;
            currentAngle = (aimRotation - activeSwingDir * halfArc) + activeSwingDir * (halfArc * 2f * ease);
            trailFade = MathF.Sin(swingProgress * MathHelper.Pi);
        }

        // 1. Бордово-чёрный шейдерный шлейф взмаха
        if (trailFade > 0.01f)
        {
            var trailProfile = JudasShadowSwing with { ArcLengthRadians = dynamicArc };
            DrawSwingTrail(
                pivotWorldPos: twinWorldPos,
                currentAngle: currentAngle,
                swingDirection: activeSwingDir,
                bladeLength: reachPx,
                perspectiveTilt: dynamicTilt,
                profile: trailProfile,
                fadeMultiplier: trailFade
            );
        }

        // 2. Теневой силуэт клинка с точной рукоятью, 2.5D-перспективой и траекторией комбо
        if (weaponTex != null)
        {
            Vector2 twinScreenPos = twinWorldPos - Main.screenPosition;
            bool flip = handedness < 0f;
            Vector2 origin = grip ?? new Vector2(0f, weaponTex.Height);
            if (flip)
                origin.Y = weaponTex.Height - origin.Y;

            float rot = currentAngle + ((flip ? 1f : -1f) * tipAngle);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

            float rawScale = profile?.Scale ?? Math.Clamp(reachPx / Math.Max(24f, weaponTex.Size().Length()), 0.65f, 1.50f);
            float baseScale = rawScale * 1.22f;
            Vector2 finalScale = scale2D * baseScale;
            float bladeAlpha = MathF.Sin(swingProgress * MathHelper.Pi);

            sb.Draw(weaponTex, twinScreenPos, null, Surface(darkColor, 0.92f * bladeAlpha),
                rot, origin, finalScale * 1.04f, fx, 0f);
            sb.Draw(weaponTex, twinScreenPos, null, Emission(crimsonColor, 0.58f * bladeAlpha),
                rot, origin, finalScale, fx, 0f);
        }
    }
    /// <summary>
    /// Отрисовывает физически провисающую цепь из повторяющегося спрайта звена между двумя точками экрана.
    /// Вертикально ориентированный спрайт звена автоматически поворачивается по касательной к дуге.
    /// </summary>
    public static void DrawChainTether(
        SpriteBatch sb,
        Texture2D linkTex,
        Vector2 startScreen,
        Vector2 endScreen,
        float time,
        float sagPx = 18f,
        float scale = 1f,
        float overlapRatio = 0.24f,
        Color? tintColor = null,
        Color? crimsonGlowColor = null,
        float opacity = 1f,
        int maxLinks = 96,
        bool sway = true)
    {
        if (Main.dedServ || linkTex == null || opacity <= 0.01f)
            return;

        Vector2 delta = endScreen - startScreen;
        float straightDist = delta.Length();
        if (straightDist < 4f)
            return;

        float effectiveTime = sway ? time : 0f;

        // Измеряем реальную длину провисающей кривой по 12 сегментам, чтобы звенья не растягивались на глубоких дугах
        const int measureSamples = 12;
        float curveLength = 0f;
        Vector2 prevSample = EvaluateVoidTetherPoint(startScreen, endScreen, 0f, effectiveTime, sagPx);
        for (int s = 1; s <= measureSamples; s++)
        {
            float st = s / (float)measureSamples;
            Vector2 curSample = EvaluateVoidTetherPoint(startScreen, endScreen, st, effectiveTime, sagPx);
            curveLength += Vector2.Distance(prevSample, curSample);
            prevSample = curSample;
        }

        float linkStep = Math.Max(4f, linkTex.Height * scale * (1f - Math.Clamp(overlapRatio, 0f, 0.75f)));
        int linkCount = Math.Clamp((int)MathF.Ceiling(curveLength / linkStep), 1, maxLinks);

        Vector2 origin = linkTex.Size() * 0.5f;
        Color baseTint = (tintColor ?? Color.White) * opacity;

        for (int i = 0; i < linkCount; i++)
        {
            float t = (i + 0.5f) / linkCount;
            float tPrev = Math.Max(0f, t - 0.025f);
            float tNext = Math.Min(1f, t + 0.025f);

            Vector2 pos = EvaluateVoidTetherPoint(startScreen, endScreen, t, effectiveTime, sagPx);
            Vector2 tangent = EvaluateVoidTetherPoint(startScreen, endScreen, tNext, effectiveTime, sagPx)
                - EvaluateVoidTetherPoint(startScreen, endScreen, tPrev, effectiveTime, sagPx);

            // Вертикальный спрайт звена (вдоль оси Y) выравниваем вдоль касательной кривой
            float angle = (tangent.LengthSquared() > 0.0001f ? tangent.ToRotation() : delta.ToRotation()) - MathHelper.PiOver2;
            SpriteEffects fx = (i % 2 == 1) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            if (crimsonGlowColor is Color glow)
            {
                float pulse = 0.75f + 0.25f * MathF.Sin(time * 7f + i * 0.65f);
                sb.Draw(
                    linkTex,
                    pos,
                    null,
                    Emission(glow, 0.34f * opacity * pulse),
                    angle,
                    origin,
                    scale * 1.12f,
                    fx,
                    0f
                );
            }

            sb.Draw(
                linkTex,
                pos,
                null,
                baseTint,
                angle,
                origin,
                scale,
                fx,
                0f
            );
        }
    }
    /// <summary>
    /// Возвращает двойной импульс сердцебиения (систола + диастола) в диапазоне [0..1.25].
    /// </summary>
    public static float EvaluateHeartbeatPulse(float time, float beatsPerSecond = 1.45f)
    {
        float phase = (time * beatsPerSecond) % 1f;
        if (phase < 0f) phase += 1f;

        float beat1 = MathF.Exp(-MathF.Pow((phase - 0.09f) / 0.045f, 2f));
        float beat2 = 0.65f * MathF.Exp(-MathF.Pow((phase - 0.27f) / 0.040f, 2f));
        return Math.Clamp(beat1 + beat2, 0f, 1.25f);
    }

    /// <summary>
    /// Рисует эффект всасывания: вращающийся вихрь SoftVortexSwirl + закрученные к центру рукава тьмы и крови.
    /// Переиспользуется для кадильницы, сингулярностей, боссов и ритуальных порталов.
    /// </summary>
    public static void DrawVortexSuctionArms(
        SpriteBatch sb,
        Vector2 centerScreen,
        float time,
        int armCount = 4,
        float outerRadiusPx = 42f,
        float innerRadiusPx = 5f,
        float twistRadians = 2.2f,
        float maxThicknessPx = 5.5f,
        Color? darkColor = null,
        Color? glowColor = null,
        Color? coreColor = null,
        float opacity = 0.85f)
    {
        if (Main.dedServ || opacity <= 0.01f || armCount <= 0)
            return;

        Color dark = darkColor ?? new Color(10, 0, 3);
        Color glow = glowColor ?? new Color(240, 24, 58);
        Color core = coreColor ?? new Color(255, 195, 205);

        // 1. Базовый вихрь аккреции из уже существующей текстуры SoftVortexSwirl (вращается внутрь)
        Texture2D swirl = SoftVortexSwirl;
        Vector2 swirlOrigin = swirl.Size() * 0.5f;
        float swirlDiam = outerRadiusPx * 2.15f;

        sb.Draw(swirl, centerScreen, null, Surface(dark, 0.72f * opacity),
            -time * 2.1f, swirlOrigin, (swirlDiam * 1.08f) / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, centerScreen, null, Emission(glow, 0.52f * opacity),
            -time * 2.1f, swirlOrigin, swirlDiam / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, centerScreen, null, Emission(core, 0.26f * opacity),
            -time * 3.4f + 1.1f, swirlOrigin, (swirlDiam * 0.68f) / swirl.Width, SpriteEffects.FlipHorizontally, 0f);

        // 2. Острые втягивающиеся рукава из SoftSharpDiamond поверх вихря
        Texture2D diamond = SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;
        const int segments = 10;

        for (int arm = 0; arm < armCount; arm++)
        {
            float baseAngle = (MathHelper.TwoPi * arm / armCount) - time * 1.85f;
            float armReachMult = 0.88f + 0.12f * MathF.Sin(time * 4.5f + arm * 1.9f);

            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments;
                float t1 = (s + 1) / (float)segments;
                float tMid = (t0 + t1) * 0.5f;

                float r0 = MathHelper.Lerp(outerRadiusPx * armReachMult, innerRadiusPx, t0);
                float r1 = MathHelper.Lerp(outerRadiusPx * armReachMult, innerRadiusPx, t1);

                float a0 = baseAngle + t0 * twistRadians;
                float a1 = baseAngle + t1 * twistRadians;

                Vector2 p0 = centerScreen + a0.ToRotationVector2() * r0;
                Vector2 p1 = centerScreen + a1.ToRotationVector2() * r1;
                Vector2 segDelta = p1 - p0;
                float segLen = segDelta.Length();
                if (segLen < 0.5f)
                    continue;

                float segRot = segDelta.ToRotation();
                Vector2 segPos = (p0 + p1) * 0.5f;

                float taper = MathF.Sin(MathF.Pow(tMid, 0.72f) * MathHelper.Pi);
                float thick = Math.Max(1.2f, maxThicknessPx * taper);
                float segAlpha = opacity * MathF.Sin(tMid * MathHelper.Pi);

                sb.Draw(diamond, segPos, null, Surface(dark, segAlpha * 0.85f),
                    segRot, origin, new Vector2((segLen * 1.55f) / diamond.Width, (thick * 1.5f) / diamond.Height),
                    SpriteEffects.None, 0f);
                sb.Draw(diamond, segPos, null, Emission(glow, segAlpha * 0.85f),
                    segRot, origin, new Vector2((segLen * 1.35f) / diamond.Width, thick / diamond.Height),
                    SpriteEffects.None, 0f);

                if (tMid > 0.35f)
                {
                    sb.Draw(diamond, segPos, null, Emission(core, segAlpha * 0.55f),
                        segRot, origin, new Vector2((segLen * 1.1f) / diamond.Width, (thick * 0.36f) / diamond.Height),
                        SpriteEffects.None, 0f);
                }
            }
        }
        
    }
    /// <summary>
    /// Рисует шейдерный вихрь всасывания (AccretionVortex.fx).
    /// </summary>
    public static void DrawAccretionVortex(
        Vector2 worldCenter,
        float diameterPx,
        float intensity = 1.0f,
        float suctionSpeed = 1.4f,
        Color? darkColor = null,
        Color? primaryColor = null,
        Color? coreColor = null)
    {
        if (Main.dedServ || diameterPx <= 1f || intensity <= 0.01f)
            return;

        Effect? shader = AccretionVortexShader;
        if (shader == null)
            return;

        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uSuctionSpeed"]?.SetValue(suctionSpeed);
        shader.Parameters["uDarkColor"]?.SetValue((darkColor ?? new Color(6, 0, 2)).ToVector3());
        shader.Parameters["uPrimaryColor"]?.SetValue((primaryColor ?? new Color(235, 22, 55)).ToVector3());
        shader.Parameters["uCoreColor"]?.SetValue((coreColor ?? new Color(255, 195, 205)).ToVector3());

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, shader, Main.GameViewMatrix.TransformationMatrix);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            worldCenter - Main.screenPosition,
            null,
            Color.White,
            0f,
            pixel.Size() * 0.5f,
            new Vector2(diameterPx / pixel.Width, diameterPx / pixel.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// Рисует спрайт через CrimsonPulseBlur.fx: направленный motion blur + пульсирующее свечение красной крови внутри спрайта.
    /// </summary>
    public static void DrawCrimsonPulseSprite(
        Texture2D texture,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        float scale,
        Vector2 worldVelocity,
        float pulse,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None)
    {
        if (Main.dedServ || texture == null || opacity <= 0.01f)
            return;

        Effect? shader = CrimsonPulseBlurShader;
        if (shader == null)
        {
            Main.spriteBatch.Draw(texture, screenPos, null, Color.White * opacity, rotation, origin, scale, effects, 0f);
            return;
        }

        // Переводим скорость в смещение UV с учётом поворота спрайта
        Vector2 localVel = worldVelocity.RotatedBy(-rotation);
        Vector2 blurUv = new(
            MathHelper.Clamp(localVel.X / Math.Max(24f, texture.Width * scale * 1.8f), -0.18f, 0.18f),
            MathHelper.Clamp(localVel.Y / Math.Max(24f, texture.Height * scale * 1.8f), -0.18f, 0.18f)
        );

        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uPulse"]?.SetValue(pulse);
        shader.Parameters["uOpacity"]?.SetValue(opacity);
        shader.Parameters["uBlurOffset"]?.SetValue(blurUv);
        shader.Parameters["uGlowColor"]?.SetValue(new Color(245, 25, 58).ToVector3());
        shader.Parameters["uCoreColor"]?.SetValue(new Color(255, 200, 210).ToVector3());

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, Main.Rasterizer, shader, Main.GameViewMatrix.TransformationMatrix);

        sb.Draw(texture, screenPos, null, Color.White, rotation, origin, scale, effects, 0f);

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// Переиспользует SumiInkBleed.fx для кровавых облаков с реакцией на прохождение игрока сквозь туман.
    /// </summary>
    public static void DrawBloodMiasmaZone(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float seed,
        float spreadProgress,
        float fadeAlpha)
    {
        Effect? shader = GetSumiInkBleedShader();
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 screenCenter = worldCenter - Main.screenPosition;

        int quadSize = Math.Max(16, (int)(radiusPx * 2.55f));
        Rectangle destRect = new(
            (int)(screenCenter.X - quadSize * 0.5f),
            (int)(screenCenter.Y - quadSize * 0.5f),
            quadSize,
            quadSize
        );

        if (shader != null)
        {
            bool playerInside = false;
            Vector2 playerUv = Vector2.Zero;
            Vector2 playerDrag = Vector2.Zero;

            Player lp = Main.LocalPlayer;
            if (lp != null && lp.active && !lp.dead)
            {
                playerInside = Vector2.DistanceSquared(lp.MountedCenter, worldCenter) <= radiusPx * radiusPx;
                if (playerInside)
                {
                    float quadHalfWorld = Math.Max(16f, radiusPx * 1.275f);
                    playerUv = (lp.MountedCenter - worldCenter) / quadHalfWorld;
                    playerDrag = Vector2.Clamp(lp.velocity * 0.045f, new Vector2(-0.55f), new Vector2(0.55f));
                }
            }

            shader.Parameters["uPlayerInside"]?.SetValue(playerInside ? 1f : 0f);
            shader.Parameters["uPlayerUv"]?.SetValue(playerUv);
            shader.Parameters["uPlayerDrag"]?.SetValue(playerDrag);
            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uSpread"]?.SetValue(MathHelper.Clamp(spreadProgress, 0.05f, 1f));
            shader.Parameters["uFade"]?.SetValue(MathHelper.Clamp(fadeAlpha, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uInkColor"]?.SetValue(new Vector3(0.24f, 0.012f, 0.032f)); // Густая артериальная кровь
            shader.Parameters["uRimColor"]?.SetValue(new Vector3(0.95f, 0.08f, 0.20f));  // Ярко-алая кайма

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                shader,
                Main.GameViewMatrix.TransformationMatrix
            );

            sb.Draw(pixel, destRect, Color.White);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }
    }

    /// <summary>
    /// Рисует аддитивный motion-blur шлейф любого спрайта вдоль вектора движения и углового смещения.
    /// </summary>
    public static void DrawSpriteMotionBlurTrail(
        SpriteBatch sb,
        Texture2D texture,
        Vector2 screenPos,
        Vector2 velocityOffset,
        float rotation,
        float angularDelta,
        Vector2 origin,
        float scale,
        Color glowColor,
        float opacity = 0.42f,
        int taps = 5,
        SpriteEffects effects = SpriteEffects.None)
    {
        if (Main.dedServ || texture == null || opacity <= 0.01f || taps <= 0)
            return;

        for (int i = 1; i <= taps; i++)
        {
            float t = i / (float)taps;
            float falloff = (1f - t) * (1f - t);
            Vector2 tapPos = screenPos - velocityOffset * (t * 1.75f);
            float tapRot = rotation - angularDelta * (t * 2.1f);

            sb.Draw(
                texture,
                tapPos,
                null,
                Emission(glowColor, opacity * falloff),
                tapRot,
                origin,
                scale * (1f + 0.035f * t),
                effects,
                0f
            );
        }
        
    }
    // =========================================================================
    // 1. СПЛОШНОЙ МЕШ-ЛЕНТОСТРОИТЕЛЬ (DrawCurvedRibbonMesh + ScrollRibbon.fx)
    // =========================================================================

    /// <summary>
    /// Строит бесшовную геометрическую ленту (TriangleStrip) по массиву мировых точек с шейдером течения ScrollRibbon.fx.
    /// </summary>
    public static void DrawCurvedRibbonMesh(
        ReadOnlySpan<Vector2> worldPoints,
        float maxWidthPx,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        float scrollSpeed = 1.6f,
        float turbulence = 0.85f,
        float opacity = 1.0f,
        bool taperStart = true,
        bool taperEnd = true,
        Texture2D? noiseTexture = null)
    {
        if (Main.dedServ || worldPoints.Length < 2 || opacity <= 0.01f || maxWidthPx <= 0.5f)
            return;

        Effect? shader = ScrollRibbonShader;
        if (shader == null)
            return;

        int count = worldPoints.Length;
        int vertCount = count * 2;
        if (_ribbonVertices.Length < vertCount)
            _ribbonVertices = new VertexPositionColorTexture[vertCount * 2];

        // Считаем кумулятивную длину кривой для честных UV по оси X
        float totalLength = 0f;
        for (int i = 1; i < count; i++)
            totalLength += Vector2.Distance(worldPoints[i - 1], worldPoints[i]);
        if (totalLength < 1f)
            return;

        float accumulated = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                accumulated += Vector2.Distance(worldPoints[i - 1], worldPoints[i]);

            float u = accumulated / totalLength;

            // Касательная и нормаль в точке кривой
            Vector2 prev = worldPoints[Math.Max(0, i - 1)];
            Vector2 next = worldPoints[Math.Min(count - 1, i + 1)];
            Vector2 tangent = (next - prev).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-tangent.Y, tangent.X);

            float widthMult = 1f;
            float alphaMult = 1f;

            if (taperStart)
            {
                float sT = Math.Clamp(u / 0.18f, 0f, 1f);
                widthMult *= MathF.Pow(MathHelper.SmoothStep(0f, 1f, sT), 0.65f);
                alphaMult *= MathHelper.SmoothStep(0f, 1f, sT);
            }
            if (taperEnd)
            {
                float eT = Math.Clamp((1f - u) / 0.22f, 0f, 1f);
                widthMult *= MathF.Pow(MathHelper.SmoothStep(0f, 1f, eT), 0.65f);
                alphaMult *= MathHelper.SmoothStep(0f, 1f, eT);
            }

            float halfW = maxWidthPx * 0.5f * widthMult;
            Vector2 screenCenter = worldPoints[i] - Main.screenPosition;
            Vector2 leftPos = screenCenter - normal * halfW;
            Vector2 rightPos = screenCenter + normal * halfW;

            Color vCol = Color.White * alphaMult;
            _ribbonVertices[i * 2] = new VertexPositionColorTexture(new Vector3(leftPos, 0f), vCol, new Vector2(u, 0f));
            _ribbonVertices[i * 2 + 1] = new VertexPositionColorTexture(new Vector3(rightPos, 0f), vCol, new Vector2(u, 1f));
        }

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        Viewport vp = gd.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        Texture2D tex = noiseTexture
            ?? Main.Assets.Request<Texture2D>("Images/Misc/Perlin", AssetRequestMode.ImmediateLoad).Value;

        Main.spriteBatch.End();

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uScrollSpeed"]?.SetValue(scrollSpeed);
        shader.Parameters["uTurbulence"]?.SetValue(turbulence);
        shader.Parameters["uOpacity"]?.SetValue(opacity);
        shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
        shader.Parameters["uPrimaryColor"]?.SetValue(primaryColor.ToVector3());
        shader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

        gd.BlendState = BlendState.AlphaBlend;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        shader.CurrentTechnique.Passes[0].Apply();
        gd.Textures[0] = tex;
        gd.SamplerStates[0] = SamplerState.LinearWrap;

        gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _ribbonVertices, 0, vertCount - 2);
        gd.Textures[0] = null;

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }

    // =========================================================================
    // 2. ШЕЙДЕР ЭРОЗИИ И СГОРАНИЯ СПРАЙТА (DrawErosionDissolve)
    // =========================================================================

    /// <summary>
    /// Рисует спрайт с процедурным растворением по шуму (ErosionDissolve.fx) и раскалённой кромкой на границе распада.
    /// dissolveProgress: 0.0 = целый спрайт, 1.0 = полностью растворился.
    /// </summary>
    public static void DrawErosionDissolve(
        Texture2D texture,
        Vector2 screenPos,
        Rectangle? sourceRect,
        Color baseTint,
        float rotation,
        Vector2 origin,
        Vector2 scale,
        float dissolveProgress,
        Color? edgeColor = null,
        Color? coreColor = null,
        float edgeWidth = 0.13f,
        float noiseScale = 14f,
        float seed = 1.0f,
        SpriteEffects effects = SpriteEffects.None)
    {
        if (Main.dedServ || texture == null || dissolveProgress >= 1f)
            return;

        Effect? shader = ErosionDissolveShader;
        if (shader == null || dissolveProgress <= 0.001f)
        {
            Main.spriteBatch.Draw(texture, screenPos, sourceRect, baseTint, rotation, origin, scale, effects, 0f);
            return;
        }

        Color edge = edgeColor ?? new Color(245, 28, 60);
        Color core = coreColor ?? new Color(255, 220, 225);

        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uDissolve"]?.SetValue(Math.Clamp(dissolveProgress, 0f, 1f));
        shader.Parameters["uEdgeWidth"]?.SetValue(edgeWidth);
        shader.Parameters["uNoiseScale"]?.SetValue(noiseScale);
        shader.Parameters["uSeed"]?.SetValue(seed);
        shader.Parameters["uEdgeColor"]?.SetValue(edge.ToVector3());
        shader.Parameters["uCoreColor"]?.SetValue(core.ToVector3());

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            shader,
            Main.GameViewMatrix.TransformationMatrix
        );

        sb.Draw(texture, screenPos, sourceRect, baseTint, rotation, origin, scale, effects, 0f);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }

    // =========================================================================
    // 3. КАСКАД ДИСКРЕТНЫХ ОСТАТОЧНЫХ СИЛУЭТОВ (AfterimageBuffer)
    // =========================================================================

    public sealed class AfterimageBuffer
    {
        private struct Snapshot
        {
            public bool Valid;
            public Vector2 WorldPos;
            public float Rotation;
            public Vector2 Scale;
            public SpriteEffects Effects;
            public Rectangle? SourceRect;
            public float Timestamp;
        }

        private readonly Snapshot[] _ring;
        private int _head;
        private float _lastRecordTime = -999f;

        public AfterimageBuffer(int capacity = 10)
        {
            _ring = new Snapshot[Math.Clamp(capacity, 2, 32)];
        }

        public void Clear()
        {
            Array.Clear(_ring, 0, _ring.Length);
            _head = 0;
            _lastRecordTime = -999f;
        }

        /// <summary>
        /// Записывает новый фантом с минимальным интервалом minIntervalSeconds, чтобы снимки не слипались в одну точку.
        /// </summary>
        public void Record(
            Vector2 worldPos,
            float rotation,
            Vector2 scale,
            SpriteEffects effects = SpriteEffects.None,
            Rectangle? sourceRect = null,
            float minIntervalSeconds = 0.025f)
        {
            float now = Main.GlobalTimeWrappedHourly;
            float dt = now - _lastRecordTime;
            if (dt < 0f) dt += 3600f;

            if (dt < minIntervalSeconds)
                return;

            _lastRecordTime = now;
            _ring[_head] = new Snapshot
            {
                Valid = true,
                WorldPos = worldPos,
                Rotation = rotation,
                Scale = scale,
                Effects = effects,
                SourceRect = sourceRect,
                Timestamp = now
            };
            _head = (_head + 1) % _ring.Length;
        }

        public void Draw(
            SpriteBatch sb,
            Texture2D texture,
            Vector2 origin,
            Color darkColor,
            Color primaryColor,
            Color coreColor,
            float maxAgeSeconds = 0.24f,
            float opacity = 0.85f,
            float chromaSpreadPx = 3.5f)
        {
            if (Main.dedServ || texture == null || opacity <= 0.01f)
                return;

            float now = Main.GlobalTimeWrappedHourly;

            // Рисуем от самых старых к самым свежим
            for (int offset = 0; offset < _ring.Length; offset++)
            {
                int idx = (_head + offset) % _ring.Length;
                ref readonly Snapshot s = ref _ring[idx];
                if (!s.Valid)
                    continue;

                float age = now - s.Timestamp;
                if (age < 0f) age += 3600f;
                if (age >= maxAgeSeconds)
                    continue;

                float life = 1f - (age / maxAgeSeconds);
                float alpha = life * life * opacity;
                Vector2 screenPos = s.WorldPos - Main.screenPosition;
                Vector2 shift = s.Rotation.ToRotationVector2() * (chromaSpreadPx * (1f - life));

                // 1. Тёмная обсидиановая тень фантома
                sb.Draw(texture, screenPos - shift, s.SourceRect, Surface(darkColor, alpha * 0.75f),
                    s.Rotation, origin, s.Scale * 1.03f, s.Effects, 0f);

                // 2. Основной энергетический контур со сдвигом
                sb.Draw(texture, screenPos + shift, s.SourceRect, Emission(primaryColor, alpha * 0.85f),
                    s.Rotation, origin, s.Scale, s.Effects, 0f);

                // 3. Яркий отблеск на самых свежих фантомах
                if (life > 0.55f)
                {
                    sb.Draw(texture, screenPos, s.SourceRect, Emission(coreColor, alpha * 0.45f * life),
                        s.Rotation, origin, s.Scale * 0.98f, s.Effects, 0f);
                }
            }
        }
    }

    // =========================================================================
    // 4. ПОРТАЛЬНЫЙ РАЗЛОМ С ПАРАЛЛАКС-ОКНОМ В БЕЗДНУ (DrawDimensionalTear)
    // =========================================================================

    /// <summary>
    /// Рисует рваный пространственный разрез, внутри которого видно другое измерение (AbyssWindow.fx).
    /// </summary>
    public static void DrawDimensionalTear(
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        float openProgress,
        float seed = 1.0f,
        Color? abyssColor = null,
        Color? nebulaColor = null,
        Color? rimColor = null,
        float intensity = 1.0f)
    {
        if (Main.dedServ || openProgress <= 0.01f || intensity <= 0.01f || lengthPx <= 2f)
            return;

        Effect? shader = AbyssWindowShader;
        if (shader == null)
            return;

        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uOpenProgress"]?.SetValue(Math.Clamp(openProgress, 0f, 1f));
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uSeed"]?.SetValue(seed);
        shader.Parameters["uAbyssColor"]?.SetValue((abyssColor ?? new Color(6, 1, 12)).ToVector3());
        shader.Parameters["uNebulaColor"]?.SetValue((nebulaColor ?? new Color(165, 16, 48)).ToVector3());
        shader.Parameters["uRimColor"]?.SetValue((rimColor ?? new Color(255, 45, 78)).ToVector3());

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            shader,
            Main.GameViewMatrix.TransformationMatrix
        );

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            worldCenter - Main.screenPosition,
            null,
            Color.White,
            rotation,
            pixel.Size() * 0.5f,
            new Vector2(lengthPx / pixel.Width, widthPx / pixel.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }

    // =========================================================================
    // 5. ОБЪЁМНЫЕ СВЕТОВЫЕ СТОЛБЫ / ЛУЧИ ВОЗНЕСЕНИЯ (DrawGodRayPillar)
    // =========================================================================

    /// <summary>
    /// Рисует объёмный столб или конус переливающихся световых потоков от точки worldBasePos вдоль directionAngle (по умолчанию вверх).
    /// </summary>
    public static void DrawGodRayPillar(
        Vector2 worldBasePos,
        float heightPx,
        float baseWidthPx,
        float directionAngle = -MathHelper.PiOver2,
        float spreadAngle = 0.35f,
        float rayDensity = 14f,
        Color? darkColor = null,
        Color? primaryColor = null,
        Color? coreColor = null,
        float intensity = 1.0f)
    {
        if (Main.dedServ || intensity <= 0.01f || heightPx <= 4f || baseWidthPx <= 2f)
            return;

        Effect? shader = VolumetricRaysShader;
        if (shader == null)
            return;

        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        Matrix transform = Main.GameViewMatrix.TransformationMatrix * projection;

        shader.Parameters["uTransformMatrix"]?.SetValue(transform);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uSpreadAngle"]?.SetValue(spreadAngle);
        shader.Parameters["uRayDensity"]?.SetValue(rayDensity);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uDarkColor"]?.SetValue((darkColor ?? new Color(12, 2, 5)).ToVector3());
        shader.Parameters["uPrimaryColor"]?.SetValue((primaryColor ?? new Color(240, 32, 62)).ToVector3());
        shader.Parameters["uCoreColor"]?.SetValue((coreColor ?? new Color(255, 225, 230)).ToVector3());

        // В шейдере uv.y = 1 находится снизу, а луч идёт вверх (-PiOver2), поэтому выравниваем origin в середину нижней кромки
        float drawRotation = directionAngle + MathHelper.PiOver2;
        float fullWidth = baseWidthPx * (1f + spreadAngle * 2.2f);

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            shader,
            Main.GameViewMatrix.TransformationMatrix
        );

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            worldBasePos - Main.screenPosition,
            null,
            Color.White,
            drawRotation,
            new Vector2(pixel.Width * 0.5f, pixel.Height),
            new Vector2(fullWidth / pixel.Width, heightPx / pixel.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }
    /// <summary>
    /// Многослойная отрисовка живого хлыста: шлейф взмаха по истории кривых,
    /// шейдерная аура ScrollRibbon, артериальные жилы, PNG-сегменты с GlowMask и молнии вдоль дуги.
    /// </summary>
   /// <summary>
    /// Многослойная отрисовка живого хлыста: узкий веер взмаха по внешнему краю,
    /// энергетический стержень ScrollRibbon, артериальные жилы, PNG-сегменты с деликатной пульсацией и CrossFlare.
    /// </summary>
    public static void DrawSegmentedWhip(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> currentCurve,
        Vector2[,]? historyCurves,
        int historyCount,
        int historyStride,
        string? segmentTexturePath,
        string? segmentGlowPath,
        int frameCount,
        float segmentScale,
        float progress,
        float time,
        float seed,
        float maxRibbonWidthPx,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        float scrollSpeed = 3.4f,
        float turbulence = 0.95f,
        bool drawArterialTendrils = true,
        bool drawLightningSpine = true,
        float tipFlareScale = 1.35f,
        int flareInterval = 4,
        float flareScale = 0.65f,
        GlowStyleProfile? glowStyle = null,
        SwingTrailProfile? swingTrail = null)
    {
        if (currentCurve.Length < 4)
            return;

        float swingEnvelope = MathF.Sin(Math.Clamp(progress, 0.04f, 0.96f) * MathHelper.Pi);

        // 1. Компактный веерный шлейф взмаха по внешнему краю плети (5 свежих тиков, внутренняя кромка прозрачна)
        if (historyCurves != null && historyCount >= 2)
        {
            int usedHistory = Math.Min(historyCount, 5);
            Color trailOuter = swingTrail?.OuterColor ?? darkColor;
            Color trailMid = swingTrail?.MidColor ?? primaryColor;
            Color trailCore = swingTrail?.CoreColor ?? coreColor;
            float trailOpacity = (swingTrail?.Opacity ?? 0.65f) * swingEnvelope;
            float innerRatio = Math.Clamp(swingTrail?.InnerRadiusRatio ?? 0.74f, 0.65f, 0.90f);

            DrawWhipSlashFan(
                historyCurves: historyCurves,
                historyCount: usedHistory,
                historyStride: historyStride,
                innerRatio: innerRatio,
                outerColor: trailOuter,
                midColor: trailMid,
                coreColor: trailCore,
                opacity: trailOpacity
            );
        }

        // 2. Тонкий энергетический стержень под цепью (ScrollRibbon.fx)
        if (ScrollRibbonShader != null && maxRibbonWidthPx > 0.5f)
        {
            DrawCurvedRibbonMesh(
                worldPoints: currentCurve,
                maxWidthPx: maxRibbonWidthPx * (0.35f + 0.65f * swingEnvelope),
                darkColor: darkColor,
                primaryColor: primaryColor,
                coreColor: coreColor,
                scrollSpeed: scrollSpeed,
                turbulence: turbulence,
                opacity: 0.72f,
                taperStart: true,
                taperEnd: true
            );
        }

        // 3. Тонкие артериальные нити, обвивающие цепь
        if (drawArterialTendrils)
        {
            Texture2D diamond = SoftSharpDiamond;
            for (int strand = 0; strand < 2; strand++)
            {
                float phase = strand * MathHelper.Pi + time * 16f;
                Vector2 prevWorld = currentCurve[0];

                for (int i = 1; i < currentCurve.Length; i++)
                {
                    float u = i / (float)(currentCurve.Length - 1);
                    Vector2 tangent = (currentCurve[i] - currentCurve[Math.Max(0, i - 1)]).SafeNormalize(Vector2.UnitX);
                    Vector2 normal = new(-tangent.Y, tangent.X);

                    float envelope = MathF.Sin(u * MathHelper.Pi) * swingEnvelope;
                    float wave = MathF.Sin(u * 24f - phase) * (6.5f * envelope);
                    Vector2 curWorld = currentCurve[i] + normal * wave;

                    if (i > 1)
                    {
                        Vector2 p1 = prevWorld - Main.screenPosition;
                        Vector2 p2 = curWorld - Main.screenPosition;
                        Vector2 diff = p2 - p1;
                        float len = diff.Length();
                        if (len > 0.5f)
                        {
                            float rot = diff.ToRotation();
                            Vector2 mid = (p1 + p2) * 0.5f;
                            float thick = (strand == 0 ? 2.6f : 1.7f) * (1f - u * 0.4f);

                            sb.Draw(diamond, mid, null, Emission(strand == 0 ? primaryColor : coreColor, 0.85f), rot, diamond.Size() * 0.5f,
                                new Vector2((len * 1.15f) / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
                        }
                    }

                    prevWorld = curWorld;
                }
            }
        }

        // 4. Сегменты цепи + CrossFlare каждые N звеньев + деликатная пульсация
        float snapWindow = 1f - Math.Clamp(MathF.Abs(progress - 0.50f) / 0.26f, 0f, 1f);

        if (!string.IsNullOrEmpty(segmentTexturePath) && ModContent.HasAsset(segmentTexturePath))
        {
            Texture2D tex = ModContent.Request<Texture2D>(segmentTexturePath, AssetRequestMode.ImmediateLoad).Value;
            Texture2D? glowTex = (!string.IsNullOrEmpty(segmentGlowPath) && ModContent.HasAsset(segmentGlowPath))
                ? ModContent.Request<Texture2D>(segmentGlowPath, AssetRequestMode.ImmediateLoad).Value
                : null;

            int totalFrames = Math.Max(3, frameCount);
            int frameHeight = tex.Height / totalFrames;
            float stepPx = Math.Max(8f, frameHeight * 0.78f * segmentScale);

            float totalLength = 0f;
            for (int i = 1; i < currentCurve.Length; i++)
                totalLength += Vector2.Distance(currentCurve[i - 1], currentCurve[i]);

            int linkCount = Math.Max(3, (int)(totalLength / stepPx));
            int curveIdx = 1;
            float accumDist = 0f;
            float prevDist = 0f;

            int storedLinks = Math.Min(linkCount + 1, 96);
            Span<Vector2> linkPositions = stackalloc Vector2[storedLinks];
            Span<float> linkRotations = stackalloc float[storedLinks];
            Span<float> linkScales = stackalloc float[storedLinks];
            Span<int> linkFrames = stackalloc int[storedLinks];

            for (int link = 0; link < storedLinks; link++)
            {
                float u = link / (float)linkCount;
                float targetDist = u * totalLength;
                while (curveIdx < currentCurve.Length - 1)
                {
                    float segLen = Vector2.Distance(currentCurve[curveIdx - 1], currentCurve[curveIdx]);
                    if (accumDist + segLen >= targetDist)
                        break;
                    accumDist += segLen;
                    prevDist = accumDist;
                    curveIdx++;
                }

                Vector2 a = currentCurve[curveIdx - 1];
                Vector2 b = currentCurve[curveIdx];
                float d = Vector2.Distance(a, b);
                float localT = d > 0.001f ? Math.Clamp((targetDist - prevDist) / d, 0f, 1f) : 0f;

                Vector2 worldPos = Vector2.Lerp(a, b, localT);
                Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
                float rot = link == linkCount
                    ? dir.ToRotation() + MathHelper.PiOver2
                    : dir.ToRotation() - MathHelper.PiOver2;

                int frameIndex = link == 0
                    ? 0
                    : (link == linkCount ? totalFrames - 1 : 1 + ((link - 1) % (totalFrames - 2)));

                float tipBoost = link == linkCount ? (1.18f + 0.42f * snapWindow) : MathHelper.Lerp(1.05f, 0.84f, u);
                float linkScale = segmentScale * tipBoost;

                linkPositions[link] = worldPos;
                linkRotations[link] = rot;
                linkScales[link] = linkScale;
                linkFrames[link] = frameIndex;

                Rectangle srcRect = new(0, frameIndex * frameHeight, tex.Width, frameHeight);
                Vector2 origin = new(tex.Width * 0.5f, frameHeight * 0.5f);
                Vector2 screenPos = worldPos - Main.screenPosition;
                Color light = Lighting.GetColor(worldPos.ToTileCoordinates());
                SpriteEffects fx = (link % 2 == 1 && link < linkCount) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                sb.Draw(tex, screenPos, srcRect, light, rot, origin, linkScale, fx, 0f);

                if (glowTex != null)
                {
                    float pulse = 0.65f + 0.35f * MathF.Sin(time * 16f - link * 0.65f);
                    sb.Draw(glowTex, screenPos, srcRect, Emission(Color.White, pulse), rot, origin, linkScale, fx, 0f);
                }
            }

            // Второй проход: деликатная пульсирующая подсветка без пересвета тёмной стали
            if (glowTex == null && glowStyle is { } style)
            {
                sb.End();
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.Additive,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );

                for (int link = 0; link < storedLinks; link++)
                {
                    float wave = style.PulseSpeed > 0f
                        ? MathF.Sin(time * style.PulseSpeed - link * 0.65f) * style.PulseAmplitude
                        : 0f;
                    float pulse = Math.Max(0f, 1f + wave) * style.Intensity;

                    Rectangle srcRect = new(0, linkFrames[link] * frameHeight, tex.Width, frameHeight);
                    Vector2 origin = new(tex.Width * 0.5f, frameHeight * 0.5f);
                    Vector2 screenPos = linkPositions[link] - Main.screenPosition;
                    SpriteEffects fx = (link % 2 == 1 && link < linkCount) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                    sb.Draw(
                        tex,
                        screenPos,
                        srcRect,
                        style.PrimaryColor * (0.36f * pulse),
                        linkRotations[link],
                        origin,
                        linkScales[link],
                        fx,
                        0f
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
                    Main.GameViewMatrix.TransformationMatrix
                );
            }

            // Третий проход: CrossFlare каждые flareInterval сегментов с бегущей волной блеска
            if (flareInterval > 0 && flareScale > 0.01f)
            {
                for (int link = flareInterval; link < storedLinks - 1; link += flareInterval)
                {
                    float u = link / (float)linkCount;
                    float wave = 0.55f + 0.45f * MathF.Sin(u * 10f - time * 18f);
                    float glint = wave * swingEnvelope;
                    if (glint <= 0.12f)
                        continue;

                    float perpAngle = linkRotations[link];
                    Vector2 screenPos = linkPositions[link] - Main.screenPosition;

                    DrawSharpCrossFlare(
                        screenPos: screenPos,
                        forwardRotation: perpAngle,
                        progress: 0.22f,
                        maxLengthPx: 42f * flareScale * glint,
                        maxThicknessPx: 5.2f * flareScale * glint,
                        darkColor: darkColor,
                        glowColor: primaryColor,
                        coreColor: coreColor,
                        opacity: glint * 0.92f,
                        crossRatio: 0.42f
                    );
                }
            }
        }

        // 5. Тонкие нервные разряды вдоль кривой
        if (drawLightningSpine)
        {
            float boltAlpha = 0.55f * swingEnvelope;
            if (boltAlpha > 0.05f)
            {
                const int stride = 6;
                for (int i = 0; i < currentCurve.Length - stride; i += stride)
                {
                    DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: currentCurve[i] - Main.screenPosition,
                        endScreenPos: currentCurve[Math.Min(currentCurve.Length - 1, i + stride)] - Main.screenPosition,
                        seed: seed + i * 3.1f + MathF.Floor(time * 28f) * 5.3f,
                        thicknessPx: 1.5f,
                        maxDisplacementPx: 7f * swingEnvelope,
                        opacity: boltAlpha,
                        darkShadowColor: darkColor,
                        primaryGlowColor: primaryColor,
                        coreColor: Color.White,
                        spawnBranches: false
                    );
                }
            }
        }

        // 6. Мощный сверхзвуковой CrossFlare на самом кончике в пике щелчка
        Vector2 tipScreen = currentCurve[^1] - Main.screenPosition;
        Vector2 tipDir = (currentCurve[^1] - currentCurve[^3]).SafeNormalize(Vector2.UnitX);
        float tipAngle = tipDir.ToRotation();

        if (snapWindow > 0.05f && tipFlareScale > 0f)
        {
            DrawSharpCrossFlare(
                screenPos: tipScreen,
                forwardRotation: tipAngle,
                progress: 0.15f,
                maxLengthPx: 92f * snapWindow * tipFlareScale,
                maxThicknessPx: 11f * snapWindow * tipFlareScale,
                darkColor: darkColor,
                glowColor: primaryColor,
                coreColor: Color.White,
                opacity: snapWindow,
                crossRatio: 0.62f
            );
        }
    }


    private static BasicEffect? _whipFanEffect;

    private static void DrawWhipSlashFan(
        Vector2[,] historyCurves,
        int historyCount,
        int historyStride,
        float innerRatio,
        Color outerColor,
        Color midColor,
        Color coreColor,
        float opacity)
    {
        if (opacity <= 0.01f || historyCount < 2)
            return;

        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        int tipIdx = historyStride - 1;
        int innerIdx = Math.Clamp((int)(historyStride * innerRatio), 1, tipIdx - 1);

        VertexPositionColorTexture[] verts = new VertexPositionColorTexture[historyCount * 2];

        for (int h = 0; h < historyCount; h++)
        {
            float ageT = h / (float)(historyCount - 1);
            float fade = MathF.Pow(1f - ageT, 2.1f) * opacity;

            Vector2 outerScreen = historyCurves[h, tipIdx] - Main.screenPosition;
            Vector2 innerScreen = historyCurves[h, innerIdx] - Main.screenPosition;

            Color edgeCol = ageT < 0.30f
                ? Color.Lerp(coreColor, midColor, ageT / 0.30f)
                : Color.Lerp(midColor, outerColor, (ageT - 0.30f) / 0.70f);

            verts[h * 2] = new VertexPositionColorTexture(
                new Vector3(outerScreen, 0f),
                edgeCol * (fade * 0.75f),
                new Vector2(ageT, 0f)
            );
            verts[h * 2 + 1] = new VertexPositionColorTexture(
                new Vector3(innerScreen, 0f),
                Color.Transparent,
                new Vector2(ageT, 1f)
            );
        }

        _whipFanEffect ??= new BasicEffect(gd)
        {
            VertexColorEnabled = true,
            TextureEnabled = false
        };

        Viewport vp = gd.Viewport;
        _whipFanEffect.World = Matrix.Identity;
        _whipFanEffect.View = Main.GameViewMatrix.TransformationMatrix;
        _whipFanEffect.Projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);

        gd.BlendState = BlendState.Additive;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        foreach (EffectPass pass in _whipFanEffect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, (historyCount - 1) * 2);
        }
    }
    /// <summary>
    /// Строит единый гладкий сектор взмаха между дугой кончика и средней частью хлыста по истории кадров.
    /// </summary>
private struct WhipPentagramBurst
    {
        public Vector2 WorldPos;
        public float Rotation;
        public float BaseRadius;
        public int Age;
        public int MaxAge;
    }

    private static readonly List<WhipPentagramBurst> _whipPentagrams = new(16);

    public static void SpawnWhipCrackPentagram(Vector2 worldPos, float radius = 56f, int durationTicks = 14)
    {
        if (Main.dedServ)
            return;

        _whipPentagrams.Add(new WhipPentagramBurst
        {
            WorldPos = worldPos,
            Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
            BaseRadius = radius,
            Age = 0,
            MaxAge = Math.Max(6, durationTicks)
        });
    }

    /// <summary>
    /// Вызывается один раз за кадр при отрисовке мировых эффектов (в PostDrawTiles / DrawWorldEffects).
    /// </summary>
    public static void DrawActiveWhipPentagrams(SpriteBatch sb)
    {
        if (_whipPentagrams.Count == 0)
            return;

        for (int i = _whipPentagrams.Count - 1; i >= 0; i--)
        {
            WhipPentagramBurst p = _whipPentagrams[i];
            float t = p.Age / (float)p.MaxAge;
            if (t >= 1f)
            {
                _whipPentagrams.RemoveAt(i);
                continue;
            }

            // Быстрое раскрытие в первые 25% времени и резкое затухание
            float expand = t < 0.25f
                ? MathHelper.Lerp(0.35f, 1.12f, t / 0.25f)
                : MathHelper.Lerp(1.12f, 0.92f, (t - 0.25f) / 0.75f);
            float alpha = MathF.Pow(1f - t, 1.4f);

            float radius = p.BaseRadius * expand;
            float rot = p.Rotation + t * 0.45f;
            Vector2 center = p.WorldPos - Main.screenPosition;

            Color darkRing = Surface(new Color(14, 1, 5), alpha * 0.9f);
            Color crimsonGlow = Emission(new Color(235, 22, 48), alpha);
            Color hotCore = Emission(new Color(255, 200, 210), alpha * 0.85f);

            // Внешнее кольцо печати (24 сегмента)
            const int ringSegs = 24;
            for (int s = 0; s < ringSegs; s++)
            {
                float a0 = rot + (s / (float)ringSegs) * MathHelper.TwoPi;
                float a1 = rot + ((s + 1) / (float)ringSegs) * MathHelper.TwoPi;
                Vector2 p0 = center + a0.ToRotationVector2() * radius;
                Vector2 p1 = center + a1.ToRotationVector2() * radius;

                DrawBeamSegment(sb, p0, p1, 4.5f * alpha, darkRing);
                DrawBeamSegment(sb, p0, p1, 2.2f * alpha, crimsonGlow);
            }

            // Пятиконечная звезда внутри кольца (шаг +2 через вершины пятиугольника)
            Span<Vector2> pts = stackalloc Vector2[5];
            for (int v = 0; v < 5; v++)
            {
                float angle = rot - MathHelper.PiOver2 + v * (MathHelper.TwoPi / 5f);
                pts[v] = center + angle.ToRotationVector2() * (radius * 0.96f);
            }

            for (int v = 0; v < 5; v++)
            {
                Vector2 a = pts[v];
                Vector2 b = pts[(v + 2) % 5];
                DrawBeamSegment(sb, a, b, 4.2f * alpha, darkRing);
                DrawBeamSegment(sb, a, b, 2.1f * alpha, crimsonGlow);
                DrawBeamSegment(sb, a, b, 1.0f * alpha, hotCore);
            }

            // Обновляем возраст только когда игра не на паузе
            if (!Main.gamePaused)
            {
                p.Age++;
                _whipPentagrams[i] = p;
            }
        }
    }

    private static void DrawBeamSegment(SpriteBatch sb, Vector2 p1, Vector2 p2, float thickness, Color color)
    {
        Vector2 diff = p2 - p1;
        float len = diff.Length();
        if (len <= 0.5f || thickness <= 0.05f)
            return;

        Texture2D tex = SoftSharpDiamond;
        sb.Draw(
            tex,
            (p1 + p2) * 0.5f,
            null,
            color,
            diff.ToRotation(),
            tex.Size() * 0.5f,
            new Vector2((len * 1.12f) / tex.Width, thickness / tex.Height),
            SpriteEffects.None,
            0f
        );
    }

    private static Texture2D? _sapphireRayBurst;

        public static Texture2D SapphireRayBurst
        {
            get
            {
                if (_sapphireRayBurst == null || _sapphireRayBurst.IsDisposed)
                    _sapphireRayBurst = CreateSapphireRayBurstTexture(256);
                return _sapphireRayBurst;
            }
        }

private static Texture2D CreateSapphireRayBurstTexture(int size)
        {
            Texture2D tex = new(Main.graphics.GraphicsDevice, size, size, false, SurfaceFormat.Color);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float dist = MathF.Sqrt(nx * nx + ny * ny);
                    if (dist >= 1f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float angle = MathF.Atan2(ny, nx);
                    float r1 = MathF.Sin(angle * 7f + 0.4f);
                    float r2 = MathF.Sin(angle * 13f + 1.9f);
                    float r3 = MathF.Cos(angle * 23f + 3.1f);
                    float r4 = MathF.Sin(angle * 37f + 0.8f);

                    float streakRaw = MathHelper.Clamp(0.46f + 0.24f * r1 + 0.17f * r2 + 0.11f * r3 + 0.07f * r4, 0f, 1f);
                    float sharpRays = MathF.Pow(streakRaw, 2.5f);

                    float rayReach = MathHelper.Lerp(0.60f, 1.0f, MathHelper.Clamp(0.5f + 0.35f * r1 + 0.25f * r3, 0f, 1f));
                    float radialNorm = MathHelper.Clamp(dist / rayReach, 0f, 1f);

                    float edgeFade = MathF.Pow(1f - radialNorm, 2.15f);
                    float coreGlow = MathF.Exp(-dist / 0.16f);
                    float borderMask = MathHelper.SmoothStep(1f, 0.72f, dist);

                    float intensity = MathHelper.Clamp((sharpRays * edgeFade * 0.95f + coreGlow * 0.90f) * borderMask, 0f, 1f);
                    byte v = (byte)MathF.Round(intensity * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            tex.SetData(data);
            return tex;
        }

   private static Texture2D? _sapphireRingRayBurst;

        public static Texture2D SapphireRingRayBurst
        {
            get
            {
                if (_sapphireRingRayBurst == null || _sapphireRingRayBurst.IsDisposed)
                    _sapphireRingRayBurst = CreateSapphireRingRayBurstTexture(256, innerHoleRatio: 0.44f);
                return _sapphireRingRayBurst;
            }
        }

        private static Texture2D CreateSapphireRingRayBurstTexture(int size, float innerHoleRatio)
        {
            Texture2D tex = new(Main.graphics.GraphicsDevice, size, size, false, SurfaceFormat.Color);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float dist = MathF.Sqrt(nx * nx + ny * ny);
                    if (dist <= innerHoleRatio || dist >= 1f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float angle = MathF.Atan2(ny, nx);
                    float r1 = MathF.Sin(angle * 9f + 0.3f);
                    float r2 = MathF.Sin(angle * 17f + 1.8f);
                    float r3 = MathF.Cos(angle * 29f + 2.7f);
                    float r4 = MathF.Sin(angle * 43f + 0.9f);

                    float streakRaw = MathHelper.Clamp(0.46f + 0.24f * r1 + 0.17f * r2 + 0.11f * r3 + 0.07f * r4, 0f, 1f);
                    float sharpRays = MathF.Pow(streakRaw, 2.4f);

                    float ringNorm = MathHelper.Clamp((dist - innerHoleRatio) / (1f - innerHoleRatio), 0f, 1f);
                    float rayReach = MathHelper.Lerp(0.55f, 1.0f, MathHelper.Clamp(0.5f + 0.35f * r1 + 0.25f * r3, 0f, 1f));
                    float radialNorm = MathHelper.Clamp(ringNorm / rayReach, 0f, 1f);

                    float innerMask = MathHelper.SmoothStep(innerHoleRatio, innerHoleRatio + 0.035f, dist);
                    float edgeFade = MathF.Pow(1f - radialNorm, 2.05f);
                    float rimGlow = MathF.Exp(-ringNorm / 0.14f);
                    float outerMask = MathHelper.SmoothStep(1f, 0.74f, dist);

                    float intensity = MathHelper.Clamp((sharpRays * edgeFade * 0.95f + rimGlow * 0.65f) * innerMask * outerMask, 0f, 1f);
                    byte v = (byte)MathF.Round(intensity * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// Рисует радиальные лучи в стиле Sapphire S_Rays через HLSL-шейдер RadialRays.fxb
        /// (с автоматическим фолбэком на SapphireRayBurst, если .fxb ещё не скомпилирован).
        /// </summary>
        public static void DrawSapphireRays(
            SpriteBatch sb,
            Vector2 screenPos,
            float diameterPx,
            float rotation,
            Color outerColor,
            Color innerColor,
            Color coreColor,
            float intensity = 1f,
            float rayDensity = 1f,
            float coreRadius = 0.16f)
        {
            const string shaderPath = "helluvia01/Content/Effects/RadialRays";
            if (ModContent.HasAsset(shaderPath))
            {
                Effect fx = ModContent.Request<Effect>(shaderPath, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
                fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
                fx.Parameters["uIntensity"]?.SetValue(intensity);
                fx.Parameters["uRayDensity"]?.SetValue(rayDensity);
                fx.Parameters["uCoreRadius"]?.SetValue(coreRadius);
                fx.Parameters["uOuterColor"]?.SetValue(outerColor.ToVector4());
                fx.Parameters["uInnerColor"]?.SetValue(innerColor.ToVector4());
                fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector4());

                sb.End();
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, fx, Main.GameViewMatrix.TransformationMatrix);

                Texture2D dummy = SoftBloomCircle;
                sb.Draw(dummy, screenPos, null, Color.White, rotation, dummy.Size() * 0.5f, diameterPx / dummy.Width, SpriteEffects.None, 0f);

                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                return;
            }

            Texture2D burst = SapphireRayBurst;
            Vector2 origin = burst.Size() * 0.5f;
            sb.Draw(burst, screenPos, null, Emission(outerColor, intensity * 0.85f), rotation, origin, diameterPx / burst.Width, SpriteEffects.None, 0f);
            sb.Draw(burst, screenPos, null, Emission(innerColor, intensity * 0.70f), -rotation * 0.7f, origin, (diameterPx * 0.74f) / burst.Width, SpriteEffects.None, 0f);
            sb.Draw(burst, screenPos, null, Emission(coreColor, intensity * 0.85f), rotation * 0.35f, origin, (diameterPx * 0.44f) / burst.Width, SpriteEffects.None, 0f);
        }
        private static Effect? _blackFlashShader;
        private static bool _blackFlashChecked;

        public static bool ApplyBlackFlashPass(
            RenderTarget2D source,
            RenderTarget2D destination,
            Vector2 worldCenter,
            float progress,
            float intensity,
            float angle)
        {
            if (!_blackFlashChecked)
            {
                _blackFlashChecked = true;
                const string path = "helluvia01/Content/Effects/BlackFlashImpact";
                if (ModContent.HasAsset(path))
                    _blackFlashShader = ModContent.Request<Effect>(path, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            }

            if (_blackFlashShader == null || _blackFlashShader.IsDisposed)
                return false;

            Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            Vector2 normCenter = new(
                MathHelper.Clamp(screenPos.X / Math.Max(1f, Main.screenWidth), 0.05f, 0.95f),
                MathHelper.Clamp(screenPos.Y / Math.Max(1f, Main.screenHeight), 0.05f, 0.95f)
            );

            _blackFlashShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            _blackFlashShader.Parameters["uProgress"]?.SetValue(progress);
            _blackFlashShader.Parameters["uIntensity"]?.SetValue(intensity);
            _blackFlashShader.Parameters["uAngle"]?.SetValue(angle);
            _blackFlashShader.Parameters["uCenter"]?.SetValue(normCenter);
            _blackFlashShader.Parameters["uResolution"]?.SetValue(new Vector2(Main.screenWidth, Main.screenHeight));

            GraphicsDevice gd = Main.graphics.GraphicsDevice;
            SpriteBatch sb = Main.spriteBatch;

            gd.SetRenderTarget(destination);
            gd.Clear(Color.Transparent);

            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                _blackFlashShader
            );
            sb.Draw(source, Vector2.Zero, Color.White);
            sb.End();

            return true;
        }
        private static Effect? _unstableHolyLightShader;
        private static bool _unstableHolyLightChecked;
        private static Texture2D? _elongatedNeedleRay;
        

        /// <summary>
        /// Односторонняя протяжённая световая игла (X = 0 широкое основание, X = Width острый кончик).
        /// </summary>
        /// <summary>
    /// Световой луч-цилиндр с заострённым кончиком (1 в 1 по форме референса) и ярким внутренним стержнем.
    /// </summary>
    public static Texture2D ElongatedNeedleRay
    {
        get
        {
            if (_elongatedNeedleRay != null && !_elongatedNeedleRay.IsDisposed)
                return _elongatedNeedleRay;

            const int width = 256;
            const int height = 64;
            const float taperStart = 0.72f;

            _elongatedNeedleRay = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float halfH = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float ny = (y - halfH) / halfH;
                float absY = MathF.Abs(ny);

                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    if (u <= 0f || u >= 1f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float tipT = Math.Clamp((u - taperStart) / (1f - taperStart), 0f, 1f);
                    float halfWidth = MathF.Pow(Math.Max(0f, 1f - tipT * tipT), 0.72f);
                    float basePinch = MathHelper.Lerp(0.78f, 1f, MathHelper.SmoothStep(0f, 0.045f, u));
                    halfWidth *= basePinch;

                    if (absY >= halfWidth || halfWidth <= 0.0005f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float d = absY / halfWidth;
                    float outerHalo = MathF.Pow(1f - d, 1.45f);
                    float midGlow = MathF.Pow(1f - d, 3.20f);
                    float coreLen = MathHelper.SmoothStep(0.96f, 0.82f, u) * MathHelper.SmoothStep(0.01f, 0.05f, u);
                    float coreRod = MathHelper.SmoothStep(0.42f, 0.10f, d) * coreLen;
                    float tipFade = MathHelper.SmoothStep(1f, 0.93f, u);

                    float alpha = Math.Clamp((outerHalo * 0.65f + midGlow * 0.75f + coreRod * 0.95f) * tipFade, 0f, 1f);
                    byte a = (byte)MathF.Round(alpha * 255f);
                    data[y * width + x] = new Color(a, a, a, a);
                }
            }

            _elongatedNeedleRay.SetData(data);
            return _elongatedNeedleRay;
        }
    }

        private static Texture2D CreateElongatedNeedleRayTexture(int width, int height, float taperPower)
        {
            Texture2D tex = new(Main.graphics.GraphicsDevice, width, height, false, SurfaceFormat.Color);
            Color[] data = new Color[width * height];
            float halfH = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float ny = (y - halfH) / halfH;
                float absY = MathF.Abs(ny);

                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    if (u >= 1f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float halfWidth = MathF.Pow(1f - u, taperPower);
                    if (absY >= halfWidth || halfWidth <= 0.0005f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float d = absY / halfWidth;
                    float body = MathF.Pow(1f - d, 1.85f);
                    float core = MathF.Pow(1f - d, 4.5f);
                    float tipFade = MathHelper.SmoothStep(1f, 0.92f, u);

                    float alpha = MathHelper.Clamp((body * 0.85f + core * 0.45f) * tipFade, 0f, 1f);
                    byte v = (byte)MathF.Round(alpha * 255f);
                    data[y * width + x] = new Color(v, v, v, v);
                }
            }

            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// Отрисовывает святой меч в форме латинского креста из чистого нестабильного света.
        /// gripScreenPos — точка в руке игрока (на рукояти между её остриём и перекрестием).
        /// </summary>
        public static void DrawHolyCrossLightSword(
        SpriteBatch sb,
        Vector2 gripScreenPos,
        float aimAngle,
        in HolyCrossLightProfile profile,
        float intensity = 1f,
        Matrix? transformMatrix = null)
    {
        if (intensity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix matrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color outerCol = profile.OuterColor ?? new Color(255, 172, 32);
        Color innerCol = profile.InnerColor ?? new Color(255, 226, 95);
        Color coreCol = profile.CoreColor ?? new Color(255, 250, 215);
        Color contrastCol = profile.ContrastAuraColor ?? new Color(46, 18, 4);

        // Почти нулевое изменение размера (0.8%), но очень быстрая вибрация
        float scalePulse = 0.992f + 0.008f * MathF.Sin(time * 62f);
        float instability = profile.Instability * (0.92f + 0.08f * MathF.Sin(time * 74f));

        Vector2 forward = aimAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);

        // Высокочастотная микродрожь позиции без смещения центра
        float jitterAxial = MathF.Sin(time * 83f) * 0.45f;
        float jitterPerp = MathF.Cos(time * 97f) * 0.65f;
        Vector2 tremor = forward * jitterAxial + perp * jitterPerp;

        Vector2 crossHub = gripScreenPos + forward * (profile.PommelLength * 0.58f) + tremor;

        Texture2D needleTex = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D rayBurst = SapphireRayBurst;
        Vector2 needleOrigin = new(0f, needleTex.Height * 0.5f);
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 raysOrigin = rayBurst.Size() * 0.5f;

        float bladeLen = profile.BladeLength * scalePulse;
        float bladeThick = profile.BladeThickness * scalePulse;
        float guardLen = profile.GuardHalfLength * scalePulse;
        float guardThick = profile.GuardThickness * scalePulse;
        float pommelLen = profile.PommelLength * scalePulse;
        float pommelThick = profile.PommelThickness * scalePulse;
        float hubGap = 4.5f;

        // 1. Подложка, ровный glow вдоль лезвия и ОБРАТНЫЕ ЛУЧИ НА КОНЧИКЕ (рисуются ПОД мечом!)
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, matrix);

        sb.Draw(bloom, crossHub, null, Surface(contrastCol, 0.46f * intensity),
            0f, bloomOrigin, (profile.HubRaysDiameter * 1.38f) / bloom.Width, SpriteEffects.None, 0f);

        // Равномерный мягкий glow вдоль лезвия без утолщений
        for (int g = 0; g < 4; g++)
        {
            float u = 0.18f + g * 0.21f;
            float gFlicker = 0.94f + 0.06f * MathF.Sin(time * 54f - g * 1.7f);
            Vector2 glowPos = crossHub + forward * (bladeLen * u);
            float glowDiam = (bladeThick * (2.5f - g * 0.32f)) * gFlicker;

            sb.Draw(bloom, glowPos, null, Emission(outerCol, 0.26f * intensity),
                0f, bloomOrigin, glowDiam / bloom.Width, SpriteEffects.None, 0f);
        }

        // Тёмные контурные подложки под 4 луча креста
        DrawNeedleArmFallback(sb, needleTex, needleOrigin, crossHub + forward * hubGap, aimAngle,
            Math.Max(1f, bladeLen - hubGap) * 1.03f, bladeThick * 1.46f, Surface(contrastCol, 0.46f * intensity));
        DrawNeedleArmFallback(sb, needleTex, needleOrigin, crossHub + perp * hubGap, aimAngle + MathHelper.PiOver2,
            Math.Max(1f, guardLen - hubGap) * 1.03f, guardThick * 1.46f, Surface(contrastCol, 0.44f * intensity));
        DrawNeedleArmFallback(sb, needleTex, needleOrigin, crossHub - perp * hubGap, aimAngle - MathHelper.PiOver2,
            Math.Max(1f, guardLen - hubGap) * 1.03f, guardThick * 1.46f, Surface(contrastCol, 0.44f * intensity));
        DrawNeedleArmFallback(sb, needleTex, needleOrigin, crossHub - forward * hubGap, aimAngle + MathHelper.Pi,
            Math.Max(1f, pommelLen - hubGap) * 1.03f, pommelThick * 1.46f, Surface(contrastCol, 0.44f * intensity));

        // Лучи на кончике клинка, направленные НАЗАД к гарде (основания спрятаны под лезвием)
        DrawBackwardTipSpines(sb, needleTex, needleOrigin, crossHub, forward, aimAngle,
            bladeLen, bladeThick, outerCol, innerCol, coreCol, time, intensity);

        // Пучок RadialRays только в перекрестии гарды
        float raysDiam = profile.HubRaysDiameter * scalePulse;
        sb.Draw(rayBurst, crossHub, null, Emission(outerCol, 0.80f * intensity),
            aimAngle + time * 0.45f, raysOrigin, (raysDiam * 1.10f) / rayBurst.Width, SpriteEffects.None, 0f);
        sb.Draw(rayBurst, crossHub, null, Emission(innerCol, 0.90f * intensity),
            aimAngle - time * 0.32f, raysOrigin, (raysDiam * 0.78f) / rayBurst.Width, SpriteEffects.None, 0f);
        sb.Draw(rayBurst, crossHub, null, Emission(coreCol, 0.94f * intensity),
            aimAngle, raysOrigin, (raysDiam * 0.45f) / rayBurst.Width, SpriteEffects.None, 0f);

        sb.End();

        // 2. Основные 4 луча креста ПОВЕРХ обратных лучей кончика
        Effect? holyShader = UnstableHolyLightShader;
        if (holyShader != null && !holyShader.IsDisposed)
        {
            holyShader.Parameters["uTime"]?.SetValue(time * 2.2f);
            holyShader.Parameters["uInstability"]?.SetValue(instability);
            holyShader.Parameters["uTaperPower"]?.SetValue(profile.TaperPower);
            holyShader.Parameters["uOuterColor"]?.SetValue(outerCol.ToVector4());
            holyShader.Parameters["uInnerColor"]?.SetValue(innerCol.ToVector4());
            holyShader.Parameters["uCoreColor"]?.SetValue(coreCol.ToVector4());

            DrawShaderNeedleArm(sb, holyShader, needleTex, needleOrigin, crossHub + forward * hubGap, aimAngle,
                Math.Max(1f, bladeLen - hubGap), bladeThick, 0.4f, intensity, matrix);
            DrawShaderNeedleArm(sb, holyShader, needleTex, needleOrigin, crossHub + perp * hubGap, aimAngle + MathHelper.PiOver2,
                Math.Max(1f, guardLen - hubGap), guardThick, 2.1f, intensity, matrix);
            DrawShaderNeedleArm(sb, holyShader, needleTex, needleOrigin, crossHub - perp * hubGap, aimAngle - MathHelper.PiOver2,
                Math.Max(1f, guardLen - hubGap), guardThick, 3.8f, intensity, matrix);
            DrawShaderNeedleArm(sb, holyShader, needleTex, needleOrigin, crossHub - forward * hubGap, aimAngle + MathHelper.Pi,
                Math.Max(1f, pommelLen - hubGap), pommelThick, 5.4f, intensity, matrix);
        }
        else
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);

            DrawProceduralShimmerArm(sb, needleTex, needleOrigin, crossHub + forward * hubGap, aimAngle,
                Math.Max(1f, bladeLen - hubGap), bladeThick, outerCol, innerCol, coreCol, time, 0.4f, intensity);
            DrawProceduralShimmerArm(sb, needleTex, needleOrigin, crossHub + perp * hubGap, aimAngle + MathHelper.PiOver2,
                Math.Max(1f, guardLen - hubGap), guardThick, outerCol, innerCol, coreCol, time, 2.1f, intensity);
            DrawProceduralShimmerArm(sb, needleTex, needleOrigin, crossHub - perp * hubGap, aimAngle - MathHelper.PiOver2,
                Math.Max(1f, guardLen - hubGap), guardThick, outerCol, innerCol, coreCol, time, 3.8f, intensity);
            DrawProceduralShimmerArm(sb, needleTex, needleOrigin, crossHub - forward * hubGap, aimAngle + MathHelper.Pi,
                Math.Max(1f, pommelLen - hubGap), pommelThick, outerCol, innerCol, coreCol, time, 5.4f, intensity);

            sb.End();
        }

        // 3. Быстрые микро-разряды молний вдоль нижней части клинка
        if (profile.Instability > 0.05f && intensity > 0.05f)
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);

            float fastTick = MathF.Floor(time * 36f);
            int arcCount = profile.Instability > 0.85f ? 3 : 2;

            for (int b = 0; b < arcCount; b++)
            {
                float seed = fastTick * 17.3f + b * 43.1f;
                float startU = 0.46f + Hash01(seed + 1.1f) * 0.26f;
                float endU = Math.Min(0.96f, startU + 0.20f + Hash01(seed + 2.7f) * 0.18f);

                float startHalfW = bladeThick * 0.36f * (1f - startU * 0.6f);
                float endHalfW = bladeThick * 0.32f * (1f - endU * 0.7f);

                float sideOffsetStart = startHalfW * (0.45f + Hash01(seed + 3.9f) * 0.55f);
                float sideOffsetEnd = endHalfW * (0.35f + Hash01(seed + 5.2f) * 0.65f);

                Vector2 startScreen = crossHub + forward * (bladeLen * startU) + perp * sideOffsetStart;
                Vector2 endScreen = crossHub + forward * (bladeLen * endU) + perp * sideOffsetEnd;

                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: startScreen,
                    endScreenPos: endScreen,
                    seed: seed,
                    thicknessPx: 1.35f,
                    maxDisplacementPx: 4.8f * Math.Clamp(profile.Instability, 0.4f, 1.4f),
                    opacity: 0.88f * intensity,
                    darkShadowColor: contrastCol,
                    primaryGlowColor: outerCol,
                    coreColor: coreCol,
                    spawnBranches: b == 0,
                    sagPx: 0f
                );
            }

            sb.End();
        }
    }
    private static void DrawBackwardTipSpines(
        SpriteBatch sb,
        Texture2D needleTex,
        Vector2 needleOrigin,
        Vector2 crossHub,
        Vector2 forward,
        float aimAngle,
        float bladeLen,
        float bladeThick,
        Color outerCol,
        Color innerCol,
        Color coreCol,
        float time,
        float intensity)
    {
        float backAngle = aimAngle + MathHelper.Pi;
        // Две пары тонких лучей: ближняя к острию (уже) и чуть выше (чуть шире и длиннее)
        ReadOnlySpan<(float uPos, float splayRad, float lenMul, float thickPx, float phase)> spines =
        [
            (0.92f, 0.25f, 0.17f, 4.2f, 0.0f),
            (0.87f, 0.38f, 0.22f, 4.8f, 1.9f)
        ];

        for (int i = 0; i < spines.Length; i++)
        {
            var (uPos, splayRad, lenMul, thickPx, phase) = spines[i];
            // Старт строго на центральной оси клинка — ширина луча (4-5px) меньше ширины лезвия, поэтому "опухоли" нет
            Vector2 rootPos = crossHub + forward * (bladeLen * uPos);
            float flicker = 0.85f + 0.15f * MathF.Sin(time * 52f + phase);
            float rayLen = bladeLen * lenMul * flicker;

            for (int side = -1; side <= 1; side += 2)
            {
                float rayAngle = backAngle + side * splayRad;
                sb.Draw(needleTex, rootPos, null, Emission(outerCol, 0.72f * intensity),
                    rayAngle, needleOrigin, new Vector2(rayLen / needleTex.Width, (thickPx * 1.35f) / needleTex.Height), SpriteEffects.None, 0f);
                sb.Draw(needleTex, rootPos, null, Emission(innerCol, 0.88f * intensity),
                    rayAngle, needleOrigin, new Vector2((rayLen * 0.86f) / needleTex.Width, (thickPx * 0.85f) / needleTex.Height), SpriteEffects.None, 0f);
                sb.Draw(needleTex, rootPos, null, Emission(coreCol, 0.92f * intensity),
                    rayAngle, needleOrigin, new Vector2((rayLen * 0.68f) / needleTex.Width, (thickPx * 0.36f) / needleTex.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawShaderNeedleArm(
        SpriteBatch sb,
        Effect shader,
        Texture2D needleTex,
        Vector2 origin,
        Vector2 startPos,
        float angle,
        float lengthPx,
        float thicknessPx,
        float seed,
        float intensity,
        Matrix matrix)
    {
        shader.Parameters["uSeed"]?.SetValue(seed);

        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, shader, matrix);

        sb.Draw(
            needleTex,
            startPos,
            null,
            Color.White * intensity,
            angle,
            origin,
            new Vector2(lengthPx / needleTex.Width, thicknessPx / needleTex.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
    }


        private static void DrawProceduralShimmerArm(
            SpriteBatch sb,
            Texture2D needleTex,
            Vector2 origin,
            Vector2 crossHub,
            float angle,
            float lengthPx,
            float thicknessPx,
            Color outerCol,
            Color innerCol,
            Color coreCol,
            float time,
            float seed,
            float intensity)
        {
            float shimmer1 = 0.965f + 0.035f * MathF.Sin(time * 56f + seed);
            float shimmer2 = 0.88f + 0.12f * MathF.Cos(time * 19f - seed * 1.5f);

            DrawNeedleArmFallback(sb, needleTex, origin, crossHub, angle, lengthPx * 1.04f, thicknessPx * 1.25f * shimmer1, Emission(outerCol, 0.72f * intensity));
            DrawNeedleArmFallback(sb, needleTex, origin, crossHub, angle, lengthPx, thicknessPx * 0.85f * shimmer2, Emission(innerCol, 0.90f * intensity));
            DrawNeedleArmFallback(sb, needleTex, origin, crossHub, angle, lengthPx * 0.92f, thicknessPx * 0.36f, Emission(coreCol, 0.96f * intensity));
        }

        private static void DrawNeedleArmFallback(
        SpriteBatch sb,
        Texture2D needleTex,
        Vector2 origin,
        Vector2 startPos,
        float angle,
        float lengthPx,
        float thicknessPx,
        Color color)
    {
        sb.Draw(
            needleTex,
            startPos,
            null,
            color,
            angle,
            origin,
            new Vector2(lengthPx / needleTex.Width, thicknessPx / needleTex.Height),
            SpriteEffects.None,
            0f
        );
    }
    
    
    private static Texture2D[]? _angelicGlyphs;

    public static Texture2D? GetAngelicGlyph(int index)
    {
        if (Main.dedServ)
            return null;

        if (_angelicGlyphs == null)
        {
            _angelicGlyphs = new Texture2D[4];
            for (int i = 0; i < _angelicGlyphs.Length; i++)
                _angelicGlyphs[i] = CreateAngelicGlyphTexture(64, i);
        }

        int normalized = ((index % _angelicGlyphs.Length) + _angelicGlyphs.Length) % _angelicGlyphs.Length;
        return _angelicGlyphs[normalized];
    }

    private static Texture2D CreateAngelicGlyphTexture(int size, int variant)
    {
        Texture2D tex = new(Main.instance.GraphicsDevice, size, size);
        Color[] data = new Color[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.96f)
                {
                    data[y * size + x] = Color.Transparent;
                    continue;
                }

                // Тонкий внешний нимб + внутренний серафимский крест/ромб по варианту
                float halo = MathF.Exp(-MathF.Pow((r - 0.80f) / 0.045f, 2f)) * 0.85f;
                float vSpine = MathF.Exp(-MathF.Pow(nx / 0.07f, 2f)) * (MathF.Abs(ny) <= 0.88f ? 1f : 0f);
                float hCross = MathF.Exp(-MathF.Pow((ny + 0.18f) / 0.065f, 2f)) * (MathF.Abs(nx) <= 0.58f ? 1f : 0f);
                float diamond = MathF.Exp(-MathF.Pow((MathF.Abs(nx) + MathF.Abs(ny) - 0.55f) / 0.07f, 2f));
                float diag = MathF.Exp(-MathF.Pow((MathF.Abs(nx) - MathF.Abs(ny)) / 0.07f, 2f)) * (r <= 0.62f ? 1f : 0f);

                float glyph = variant switch
                {
                    0 => Math.Max(halo, Math.Max(vSpine, hCross)),
                    1 => Math.Max(halo, Math.Max(diamond, vSpine * 0.9f)),
                    2 => Math.Max(halo, Math.Max(vSpine, Math.Max(hCross, diag * 0.8f))),
                    _ => Math.Max(halo, Math.Max(diamond, hCross))
                };

                byte a = (byte)Math.Clamp(glyph * 255f, 0f, 255f);
                data[y * size + x] = new Color(a, a, a, a);
            }
        }

        tex.SetData(data);
        return tex;
    }
    
    public static void AppendHolyCrossLightToDrawCache(
        List<DrawData> cache,
        Vector2 gripScreenPos,
        float aimAngle,
        in HolyCrossLightProfile profile,
        float intensity = 1f)
    {
        if (intensity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        Color outerCol = profile.OuterColor ?? new Color(255, 172, 32);
        Color innerCol = profile.InnerColor ?? new Color(255, 226, 95);
        Color coreCol = profile.CoreColor ?? new Color(255, 250, 215);
        Color contrastCol = profile.ContrastAuraColor ?? new Color(46, 18, 4);

        // Почти нулевая пульсация размера (0.8%), но быстрая вибрация
        float scalePulse = 0.992f + 0.008f * MathF.Sin(time * 62f);
        Vector2 forward = aimAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);

        float jitterAxial = MathF.Sin(time * 83f) * 0.45f;
        float jitterPerp = MathF.Cos(time * 97f) * 0.65f;
        Vector2 tremor = forward * jitterAxial + perp * jitterPerp;

        Vector2 crossHub = gripScreenPos + forward * (profile.PommelLength * 0.58f) + tremor;

        Texture2D needleTex = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D rayBurst = SapphireRayBurst;
        Vector2 needleOrigin = new(0f, needleTex.Height * 0.5f);
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 raysOrigin = rayBurst.Size() * 0.5f;

        float bladeLen = profile.BladeLength * scalePulse;
        float bladeThick = profile.BladeThickness * scalePulse;
        float hubGap = 4.5f;

        // 1. Контрастная подложка в перекрестии
        cache.Add(new DrawData(
            bloom, crossHub, null, Surface(contrastCol, 0.46f * intensity),
            0f, bloomOrigin, (profile.HubRaysDiameter * 1.38f) / bloom.Width, SpriteEffects.None, 0
        ));

        // 2. Ровный золотой Glow вдоль клинка без вздутий
        for (int g = 0; g < 4; g++)
        {
            float u = 0.18f + g * 0.21f;
            float gFlicker = 0.94f + 0.06f * MathF.Sin(time * 54f - g * 1.7f);
            Vector2 glowPos = crossHub + forward * (bladeLen * u);
            float glowDiam = (bladeThick * (2.5f - g * 0.32f)) * gFlicker;

            cache.Add(new DrawData(bloom, glowPos, null, Emission(outerCol, 0.26f * intensity),
                0f, bloomOrigin, glowDiam / bloom.Width, SpriteEffects.None, 0));
        }

        // 3. Обратные лучи на кончике (добавляются в кэш ДО основных лучей — рисуются ПОД мечом!)
        float backAngle = aimAngle + MathHelper.Pi;
        ReadOnlySpan<(float uPos, float splayRad, float lenMul, float thickPx, float phase)> spines =
        [
            (0.92f, 0.25f, 0.17f, 4.2f, 0.0f),
            (0.87f, 0.38f, 0.22f, 4.8f, 1.9f)
        ];

        for (int i = 0; i < spines.Length; i++)
        {
            var (uPos, splayRad, lenMul, thickPx, phase) = spines[i];
            Vector2 rootPos = crossHub + forward * (bladeLen * uPos);
            float flicker = 0.85f + 0.15f * MathF.Sin(time * 52f + phase);
            float rayLen = bladeLen * lenMul * flicker;

            for (int side = -1; side <= 1; side += 2)
            {
                float rayAngle = backAngle + side * splayRad;
                cache.Add(new DrawData(needleTex, rootPos, null, Emission(outerCol, 0.72f * intensity),
                    rayAngle, needleOrigin, new Vector2(rayLen / needleTex.Width, (thickPx * 1.35f) / needleTex.Height), SpriteEffects.None, 0));
                cache.Add(new DrawData(needleTex, rootPos, null, Emission(innerCol, 0.88f * intensity),
                    rayAngle, needleOrigin, new Vector2((rayLen * 0.86f) / needleTex.Width, (thickPx * 0.85f) / needleTex.Height), SpriteEffects.None, 0));
                cache.Add(new DrawData(needleTex, rootPos, null, Emission(coreCol, 0.92f * intensity),
                    rayAngle, needleOrigin, new Vector2((rayLen * 0.68f) / needleTex.Width, (thickPx * 0.36f) / needleTex.Height), SpriteEffects.None, 0));
            }
        }

        void AddArm(Vector2 startPos, float angle, float len, float thick, float seed)
        {
            if (len <= 1f)
                return;

            // Быстрая мелкая вибрация толщины (3.5%), без раздувания
            float shimmer1 = 0.965f + 0.035f * MathF.Sin(time * 56f + seed);
            float shimmer2 = 0.965f + 0.035f * MathF.Cos(time * 68f - seed * 1.5f);

            cache.Add(new DrawData(needleTex, startPos, null, Surface(contrastCol, 0.45f * intensity),
                angle, needleOrigin, new Vector2((len * 1.03f) / needleTex.Width, (thick * 1.46f) / needleTex.Height), SpriteEffects.None, 0));
            cache.Add(new DrawData(needleTex, startPos, null, Emission(outerCol, 0.80f * intensity),
                angle, needleOrigin, new Vector2((len * 1.03f) / needleTex.Width, (thick * 1.24f * shimmer1) / needleTex.Height), SpriteEffects.None, 0));
            cache.Add(new DrawData(needleTex, startPos, null, Emission(innerCol, 0.94f * intensity),
                angle, needleOrigin, new Vector2(len / needleTex.Width, (thick * 0.86f * shimmer2) / needleTex.Height), SpriteEffects.None, 0));
            cache.Add(new DrawData(needleTex, startPos, null, Emission(coreCol, 0.98f * intensity),
                angle, needleOrigin, new Vector2((len * 0.92f) / needleTex.Width, (thick * 0.38f) / needleTex.Height), SpriteEffects.None, 0));
        }

        // 4. Четыре луча креста (поверх обратных лучей кончика)
        AddArm(crossHub + forward * hubGap, aimAngle, bladeLen - hubGap, bladeThick, 0.4f);
        AddArm(crossHub + perp * hubGap, aimAngle + MathHelper.PiOver2, profile.GuardHalfLength * scalePulse - hubGap, profile.GuardThickness * scalePulse, 2.1f);
        AddArm(crossHub - perp * hubGap, aimAngle - MathHelper.PiOver2, profile.GuardHalfLength * scalePulse - hubGap, profile.GuardThickness * scalePulse, 3.8f);
        AddArm(crossHub - forward * hubGap, aimAngle + MathHelper.Pi, profile.PommelLength * scalePulse - hubGap, profile.PommelThickness * scalePulse, 5.4f);

        // 5. RadialRays только в перекрестии (с самого клинка убраны)
        float raysDiam = profile.HubRaysDiameter * scalePulse;
        cache.Add(new DrawData(rayBurst, crossHub, null, Emission(outerCol, 0.80f * intensity),
            aimAngle + time * 0.45f, raysOrigin, (raysDiam * 1.10f) / rayBurst.Width, SpriteEffects.None, 0));
        cache.Add(new DrawData(rayBurst, crossHub, null, Emission(innerCol, 0.90f * intensity),
            aimAngle - time * 0.32f, raysOrigin, (raysDiam * 0.78f) / rayBurst.Width, SpriteEffects.None, 0));
        cache.Add(new DrawData(rayBurst, crossHub, null, Emission(coreCol, 0.94f * intensity),
            aimAngle, raysOrigin, (raysDiam * 0.45f) / rayBurst.Width, SpriteEffects.None, 0));
    }
    public static void AppendPrayerAscensionAuraToDrawCache(
        List<DrawData> cache,
        Vector2 playerCenterScreen,
        Vector2 crossHubScreen,
        int direction,
        Color outerCol,
        Color innerCol,
        Color coreCol,
        float intensity = 1f)
    {
        if (intensity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;
        Texture2D rayBurst = SapphireRayBurst;
        Texture2D needleTex = ElongatedNeedleRay;

        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 raysOrigin = rayBurst.Size() * 0.5f;
        Vector2 needleOrigin = new(0f, needleTex.Height * 0.5f);

        // 1. Вращающийся серафимский нимб за головой и плечами персонажа
        Vector2 haloPos = playerCenterScreen + new Vector2(-2f * direction, -14f);
        float haloPulse = 0.90f + 0.10f * MathF.Sin(time * 4.2f);

        cache.Add(new DrawData(bloom, haloPos, null, Emission(outerCol, 0.34f * intensity),
            0f, bloomOrigin, (54f * haloPulse) / bloom.Width, SpriteEffects.None, 0));
        cache.Add(new DrawData(rayBurst, haloPos, null, Emission(innerCol, 0.55f * intensity),
            time * 0.65f, raysOrigin, (44f * haloPulse) / rayBurst.Width, SpriteEffects.None, 0));
        cache.Add(new DrawData(rayBurst, haloPos, null, Emission(coreCol, 0.45f * intensity),
            -time * 0.45f + MathHelper.PiOver4, raysOrigin, (28f * haloPulse) / rayBurst.Width, SpriteEffects.None, 0));

        // 2. Тонкие нити благодати от перекрестия креста к разведённым рукам
        Vector2 frontHandScreen = playerCenterScreen + new Vector2(10f * direction, -4f);
        Vector2 backHandScreen = playerCenterScreen + new Vector2(-11f * direction, -4f);

        void AddGraceTether(Vector2 handPos, float phaseOffset, float alphaMul)
        {
            Vector2 delta = handPos - crossHubScreen;
            float dist = delta.Length();
            if (dist < 8f)
                return;

            float angle = delta.ToRotation();
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * 8.5f + phaseOffset);

            cache.Add(new DrawData(needleTex, crossHubScreen, null, Emission(outerCol, 0.32f * intensity * alphaMul * shimmer),
                angle, needleOrigin, new Vector2(dist / needleTex.Width, 6.5f / needleTex.Height), SpriteEffects.None, 0));
            cache.Add(new DrawData(needleTex, crossHubScreen, null, Emission(coreCol, 0.42f * intensity * alphaMul * shimmer),
                angle, needleOrigin, new Vector2(dist / needleTex.Width, 2.2f / needleTex.Height), SpriteEffects.None, 0));
        }

        AddGraceTether(frontHandScreen, 0f, 1.0f);
        AddGraceTether(backHandScreen, 2.1f, 0.72f);
    }
    /// <summary>
    /// Рисует до 3 концентрических оккультных кругов, используя существующие слои EffectDrawing:
    /// DrawSapphireRays (RadialRays.fxb), SapphireRingRayBurst, DrawDemonicHexSeal (DemonicRitualSeal.fxb),
    /// DemonicRuneRing, GetOccultGlyph и DrawBlackCrimsonStar с учётом глубины (DepthParallax).
    /// </summary>
    public static void DrawConcentricOccultSanctum(
        SpriteBatch sb,
        Vector2 playerWorldCenter,
        ReadOnlySpan<OccultRingTier> tiers,
        int completedRings,
        float activeRingProgress,
        float flashPulse)
    {
        if (Main.dedServ || tiers.Length == 0)
            return;

        Vector2 cameraWorldCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 parallaxDelta = cameraWorldCenter - playerWorldCenter;
        float time = Main.GlobalTimeWrappedHourly;
        Matrix gameMatrix = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < tiers.Length; i++)
        {
            float fill;
            if (i < completedRings)
                fill = 1f;
            else if (i == completedRings)
                fill = Math.Clamp(activeRingProgress, 0f, 1f);
            else
                break;

            if (fill <= 0.01f)
                continue;

            OccultRingTier tier = tiers[i];
            bool isComplete = i < completedRings;

            // Глубина: 1-й (самый маленький) круг утоплен глубже всего и сильнее сдвигается при движении камеры
            Vector2 layerWorldCenter = playerWorldCenter + parallaxDelta * tier.DepthParallax;
            Vector2 screenCenter = layerWorldCenter - Main.screenPosition;

            float alpha = MathHelper.Lerp(tier.MinAlpha, tier.MaxAlpha, fill);
            if (isComplete)
                alpha = Math.Min(1f, alpha * (0.92f + 0.08f * MathF.Sin(time * 4f + i * 1.5f)) + flashPulse * 0.22f);

            float rot = time * tier.RotationSpeed + i * 0.85f;
            float currentRadius = tier.RadiusPx * (isComplete ? 1f : MathHelper.Lerp(0.88f, 1f, fill));

            // 1. Деликатные RadialRays только у самого глубокого слоя (чтобы не дублировать 3 раза)
            if (i == 0 && tier.RadialRaysIntensity > 0.01f)
            {
                DrawSapphireRays(
                    sb,
                    screenCenter,
                    diameterPx: tier.RadialRaysDiameter * (0.7f + 0.3f * fill),
                    rotation: rot * 0.5f,
                    outerColor: tier.DarkColor,
                    innerColor: tier.PrimaryColor,
                    coreColor: tier.CoreColor,
                    intensity: tier.RadialRaysIntensity * alpha,
                    rayDensity: 0.85f,
                    coreRadius: 0.14f
                );
            }

            // 2. Один чистый тонкий обод печати (blackOuterRing: false — убирает чёрную "грязь" на пол-экрана)
            DrawDemonicHexSeal(
                sb,
                screenCenter,
                currentRadius,
                rot,
                alpha * 0.78f,
                tier.PrimaryColor,
                tier.CoreColor,
                blackOuterRing: false,
                includePentagram: tier.IncludePentagram && isComplete,
                transformMatrix: gameMatrix
            );

            // 3. Аккуратные глифы по диаметру без тяжёлых подложек
            int totalGlyphs = Math.Max(1, tier.PerimeterGlyphCount);
            int visibleGlyphs = isComplete
                ? totalGlyphs
                : Math.Max(1, (int)MathF.Ceiling(totalGlyphs * fill));

            for (int g = 0; g < visibleGlyphs; g++)
            {
                float glyphFraction = g / (float)totalGlyphs;
                float glyphAppear = isComplete
                    ? 1f
                    : MathHelper.Clamp((fill - glyphFraction) * totalGlyphs, 0f, 1f);

                if (glyphAppear <= 0.03f)
                    continue;

                float angle = rot + glyphFraction * MathHelper.TwoPi;
                Vector2 glyphPos = screenCenter + angle.ToRotationVector2() * (currentRadius * 0.97f);
                float gScale = tier.GlyphScale * (0.80f + 0.20f * glyphAppear);
                float gAlpha = alpha * glyphAppear;

                Texture2D? glyphTex = GetOccultGlyph(g + i);
                if (glyphTex != null)
                {
                    sb.Draw(
                        glyphTex,
                        glyphPos,
                        null,
                        Emission(tier.PrimaryColor, 0.85f * gAlpha),
                        angle + MathHelper.PiOver2,
                        glyphTex.Size() * 0.5f,
                        gScale * 0.62f,
                        SpriteEffects.None,
                        0f
                    );
                }
                else
                {
                    DrawBlackCrimsonStar(
                        sb,
                        glyphPos,
                        angle,
                        mainLengthPx: 20f * gScale,
                        crossLengthPx: 13f * gScale,
                        thicknessPx: 2.6f * gScale,
                        intensity: gAlpha,
                        outerGlowColor: tier.PrimaryColor,
                        rimColor: tier.CoreColor
                    );
                }
            }
        }
    }
    // =========================================================================
    // PIXEL SORT PASS + 3D PARALLAX NEEDLES + SUPERNOVA & CLEAN RINGS
    // =========================================================================

    public static Effect? PixelSortShader => GetShader("helluvia01/Content/Effects/PixelSort");

    public static bool ApplyPixelSortPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float intensity,
        float angle = -0.42f,
        float threshold = 0.26f,
        float streakLength = 0.13f)
    {
        if (Main.dedServ || intensity <= 0.003f)
            return false;

        Effect? shader = PixelSortShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 centerUV = new(
            (screenPos.X + padX) / Math.Max(1f, source.Width),
            (screenPos.Y + padY) / Math.Max(1f, source.Height)
        );
        Vector2 aspect = new(source.Width / (float)Math.Max(1, source.Height), 1f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(centerUV);
        shader.Parameters["uAspect"]?.SetValue(aspect);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uThreshold"]?.SetValue(threshold);
        shader.Parameters["uStreakLength"]?.SetValue(streakLength);
        shader.Parameters["uAngle"]?.SetValue(angle);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    private struct ParallaxNeedleParticle
    {
        public Vector2 OriginWorldPos;
        public Vector2 Offset;      // Смещение в плоскости XY от точки спавна
        public Vector2 Velocity;    // Начальная высокая скорость в XY
        public float DepthZ;        // 1.0 = плоскость игрока, > 1.0 = летит в экран к камере
        public float VelocityZ;     // Скорость приближения к экрану (создаёт 3D-разлёт)
        public float Drag;          // Коэффициент быстрого торможения
        public float BaseLength;
        public float BaseThickness;
        public Color GlowColor;
        public Color CoreColor;
        public int Age;
        public int MaxAge;
    }

    private static readonly List<ParallaxNeedleParticle> _parallaxNeedles = new(320);
    private static uint _lastNeedleUpdateFrame;

    /// <summary>
    /// Спавнит волну острых игл (Needles) с быстрым стартом, резким торможением
    /// и 3D-параллаксом по глубине (ощущение полёта вбок и прямо в экран).
    /// </summary>
    public static void SpawnParallaxNeedleWave(
        Vector2 epicenterWorld,
        int count,
        float minSpeed,
        float maxSpeed,
        Color glowColor,
        Color coreColor,
        float drag = 0.875f,
        int minLife = 26,
        int maxLife = 44,
        float lengthScale = 1.0f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            if (_parallaxNeedles.Count >= 320)
                _parallaxNeedles.RemoveAt(0);

            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            float speed = Main.rand.NextFloat(minSpeed, maxSpeed);

            // Часть игл летит почти в экран (высокий VelocityZ и малая скорость в XY),
            // часть широко разлетается в стороны с разными слоями глубины
            float zRoll = Main.rand.NextFloat();
            float startZ = MathHelper.Lerp(0.65f, 1.25f, zRoll);
            float velZ = zRoll > 0.55f
                ? Main.rand.NextFloat(0.018f, 0.048f) // Вылетают на зрителя
                : Main.rand.NextFloat(-0.008f, 0.012f);

            Vector2 dir = angle.ToRotationVector2();
            float spawnOffset = Main.rand.NextFloat(6f, 26f);

            _parallaxNeedles.Add(new ParallaxNeedleParticle
            {
                OriginWorldPos = epicenterWorld,
                Offset = dir * spawnOffset,
                Velocity = dir * speed,
                DepthZ = startZ,
                VelocityZ = velZ,
                Drag = drag,
                BaseLength = Main.rand.NextFloat(36f, 84f) * lengthScale,
                BaseThickness = Main.rand.NextFloat(2.0f, 3.6f),
                GlowColor = glowColor,
                CoreColor = coreColor,
                Age = 0,
                MaxAge = Main.rand.Next(minLife, maxLife + 1)
            });
        }
    }

    public static void UpdateAndDrawParallaxNeedles(SpriteBatch sb)
    {
        if (Main.dedServ || _parallaxNeedles.Count == 0)
            return;

        bool stepPhysics = _lastNeedleUpdateFrame != Main.GameUpdateCount && !Main.gamePaused;
        if (stepPhysics)
            _lastNeedleUpdateFrame = Main.GameUpdateCount;

        Texture2D diamond = SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;
        Vector2 cameraWorldCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Color darkOutline = new(14, 2, 5);

        for (int i = _parallaxNeedles.Count - 1; i >= 0; i--)
        {
            ParallaxNeedleParticle p = _parallaxNeedles[i];

            if (stepPhysics)
            {
                p.Age++;
                if (p.Age >= p.MaxAge)
                {
                    _parallaxNeedles.RemoveAt(i);
                    continue;
                }

                // Быстрый старт -> резкое торможение (Drag ~ 0.87) -> плавное зависание
                p.Offset += p.Velocity;
                p.Velocity *= p.Drag;

                p.DepthZ = Math.Clamp(p.DepthZ + p.VelocityZ, 0.45f, 2.65f);
                p.VelocityZ *= 0.92f;

                _parallaxNeedles[i] = p;
            }

            float lifeT = p.Age / (float)p.MaxAge;
            float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeT / 0.10f, 0f, 1f));
            float fadeOut = MathF.Pow(1f - lifeT, 1.35f);
            float alpha = fadeIn * fadeOut;
            if (alpha <= 0.01f)
                continue;

            // Перспективное проекционное смещение по DepthZ:
            // иглы с DepthZ > 1.0 разъезжаются к краям экрана и увеличиваются, будто летят в камеру
            Vector2 worldPos = p.OriginWorldPos + p.Offset * p.DepthZ;
            Vector2 parallaxShift = (worldPos - cameraWorldCenter) * (p.DepthZ - 1f) * 0.55f;
            Vector2 screenPos = (worldPos + parallaxShift) - Main.screenPosition;

            // Вектор видимой скорости (учитывает и движение в XY, и перспективный разлёт на зрителя)
            Vector2 apparentVel = p.Velocity * p.DepthZ + (worldPos - cameraWorldCenter) * p.VelocityZ * 0.55f;
            float rot = apparentVel.LengthSquared() > 0.001f ? apparentVel.ToRotation() : p.Offset.ToRotation();
            float speedMag = apparentVel.Length();

            // На старте игла сильно вытянута скоростью, при замедлении сжимается в острую искру
            float speedStretch = MathHelper.Lerp(0.48f, 1.45f, Math.Clamp(speedMag / 22f, 0f, 1f));
            float len = p.BaseLength * p.DepthZ * speedStretch;
            float thick = p.BaseThickness * MathHelper.Lerp(0.75f, 1.35f, (p.DepthZ - 0.45f) / 2.2f);

            Vector2 scale = new(Math.Max(6f, len) / diamond.Width, Math.Max(1.2f, thick) / diamond.Height);

            sb.Draw(diamond, screenPos, null, Surface(darkOutline, 0.72f * alpha),
                rot, origin, scale * new Vector2(1.06f, 1.45f), SpriteEffects.None, 0f);
            sb.Draw(diamond, screenPos, null, Emission(p.GlowColor, 0.92f * alpha),
                rot, origin, scale, SpriteEffects.None, 0f);
            sb.Draw(diamond, screenPos, null, Emission(p.CoreColor, 0.96f * alpha),
                rot, origin, scale * new Vector2(0.78f, 0.36f), SpriteEffects.None, 0f);
        }
    }

   
    public static Effect? NuclearBwShader => GetShader("helluvia01/Content/Effects/NuclearBwFlash");

    public static bool ApplyNuclearBwPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float intensity,
        float contrast = 4.2f,
        float flashBoost = 0.45f,
        bool invert = false)
    {
        if (Main.dedServ || intensity <= 0.003f)
            return false;

        Effect? shader = NuclearBwShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 centerUV = new(
            (screenPos.X + padX) / Math.Max(1f, source.Width),
            (screenPos.Y + padY) / Math.Max(1f, source.Height)
        );
        Vector2 aspect = new(source.Width / (float)Math.Max(1, source.Height), 1f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(centerUV);
        shader.Parameters["uAspect"]?.SetValue(aspect);
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uContrast"]?.SetValue(contrast);
        shader.Parameters["uFlashBoost"]?.SetValue(flashBoost);
        shader.Parameters["uInvert"]?.SetValue(invert ? 1f : 0f);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    private struct HoleCollapseLaser
    {
        public Vector2 OriginWorld;
        public float Angle;
        public float AngularVel;
        public float MaxLength;
        public float StartThickness;
        public int Age;
        public int MaxAge;
    }

    private static readonly List<HoleCollapseLaser> _holeLasers = new(64);
    private static uint _lastHoleLaserFrame;

    /// <summary>
    /// Спавнит пучок тонких лазеров, вырывающихся из чёрной дыры и плавно схлопывающихся в нить.
    /// </summary>
    public static void SpawnHoleCollapseLasers(
        Vector2 epicenterWorld,
        int count,
        float minLengthPx = 150f,
        float maxLengthPx = 390f,
        int minLife = 22,
        int maxLife = 36)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            if (_holeLasers.Count >= 64)
                _holeLasers.RemoveAt(0);

            float baseAngle = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.22f, 0.22f);
            _holeLasers.Add(new HoleCollapseLaser
            {
                OriginWorld = epicenterWorld,
                Angle = baseAngle,
                AngularVel = Main.rand.NextFloat(-0.012f, 0.012f),
                MaxLength = Main.rand.NextFloat(minLengthPx, maxLengthPx),
                StartThickness = Main.rand.NextFloat(6.5f, 13.5f),
                Age = 0,
                MaxAge = Main.rand.Next(minLife, maxLife + 1)
            });
        }
    }

    public static void UpdateAndDrawHoleCollapseLasers(SpriteBatch sb)
    {
        if (Main.dedServ || _holeLasers.Count == 0)
            return;

        bool stepPhysics = _lastHoleLaserFrame != Main.GameUpdateCount && !Main.gamePaused;
        if (stepPhysics)
            _lastHoleLaserFrame = Main.GameUpdateCount;

        Texture2D needle = ElongatedNeedleRay;
        Vector2 origin = new(0f, needle.Height * 0.5f);
        Color darkRim = new(24, 2, 8);
        Color crimsonBeam = new(245, 24, 58);
        Color whiteCore = new(255, 250, 248);

        for (int i = _holeLasers.Count - 1; i >= 0; i--)
        {
            HoleCollapseLaser l = _holeLasers[i];
            if (stepPhysics)
            {
                l.Age++;
                if (l.Age >= l.MaxAge)
                {
                    _holeLasers.RemoveAt(i);
                    continue;
                }
                l.Angle += l.AngularVel;
                _holeLasers[i] = l;
            }

            float t = l.Age / (float)l.MaxAge;
            // Быстрый выброс длины в первые 18% времени и плавное схлопывание толщины в ноль
            float extendEase = 1f - MathF.Pow(1f - Math.Clamp(t / 0.18f, 0f, 1f), 3f);
            float collapseEase = MathF.Pow(Math.Clamp(1f - t, 0f, 1f), 1.45f);

            float curLen = l.MaxLength * extendEase;
            float curThick = l.StartThickness * collapseEase;
            if (curThick <= 0.15f || curLen <= 4f)
                continue;

            Vector2 screenStart = l.OriginWorld - Main.screenPosition;
            float alpha = MathF.Pow(1f - t, 0.85f);

            sb.Draw(needle, screenStart, null, Surface(darkRim, 0.72f * alpha),
                l.Angle, origin, new Vector2((curLen * 1.04f) / needle.Width, (curThick * 1.55f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, screenStart, null, Emission(crimsonBeam, 0.95f * alpha),
                l.Angle, origin, new Vector2(curLen / needle.Width, curThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, screenStart, null, Emission(whiteCore, 1.0f * alpha),
                l.Angle, origin, new Vector2((curLen * 0.92f) / needle.Width, (curThick * 0.42f) / needle.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Рисует кинематографичную детонацию сверхновой:
    /// - Мягкую фоновую glow-вспышку под всем натюрмортом;
    /// - Многократно усиленные RadialRays строго ПОД красно-белой звездой/крестом;
    /// - Вращающуюся красно-белую звезду, серию ударных волн и чёрную дыру.
    /// </summary>
    public static void DrawSupernovaDetonationVisuals(
        SpriteBatch sb,
        Vector2 epicenterWorld,
        int ageTicks,
        int totalTicks,
        float blastRadiusPx,
        float powerRatio)
    {
        if (Main.dedServ || ageTicks < 0 || ageTicks > totalTicks)
            return;

        Vector2 screenCenter = epicenterWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color darkCrimson = new(22, 2, 8);
        Color vividCrimson = new(245, 22, 56);
        Color hotCoral = new(255, 95, 85);
        Color pureWhite = new(255, 252, 250);

        Texture2D starRay = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shockRing = SoftShockwaveRing;
        Vector2 starOrigin = starRay.Size() * 0.5f;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 ringOrigin = shockRing.Size() * 0.5f;

        // 0. МЯГКАЯ ФОНОВАЯ GLOW-ВСПЫШКА ПОД ВСЕМ НАТЮРМОРТОМ (тики 0..42)
        if (ageTicks <= 42)
        {
            float gT = ageTicks / 42f;
            float gEnv = MathF.Sin(Math.Clamp(gT, 0f, 1f) * MathHelper.Pi);
            float baseGlowDiam = MathHelper.Lerp(320f, 980f * powerRatio, MathF.Sqrt(gT));

            sb.Draw(bloom, screenCenter, null, Emission(vividCrimson, 0.52f * gEnv),
                0f, bloomOrigin, (baseGlowDiam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(hotCoral, 0.44f * gEnv),
                0f, bloomOrigin, (baseGlowDiam * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(pureWhite, 0.48f * gEnv * gEnv),
                0f, bloomOrigin, (baseGlowDiam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // 1. ФИНАЛЬНАЯ ФАЗА КРЕСТА / ЗВЕЗДЫ (тики 6..26):
        // Многократно усиленные RadialRays строго ПОД крестом + красно-белая звезда
        if (ageTicks >= 6 && ageTicks <= 26)
        {
            float starT = (ageTicks - 6) / 20f;
            float growEase = 1f - MathF.Pow(1f - Math.Clamp(starT / 0.34f, 0f, 1f), 3.4f);
            float starFade = starT < 0.75f
                ? 1f
                : 1f - MathHelper.SmoothStep(0f, 1f, (starT - 0.75f) / 0.25f);

            float spinRot = starT * MathHelper.Pi * 1.15f;
            float mainSpan = MathHelper.Lerp(60f, 620f * powerRatio, growEase);
            float diagSpan = mainSpan * 0.56f;

            // 1а. СНАЧАЛА РИСУЕМ ГИГАНТСКИЕ RADIAL RAYS ПОД КРЕСТОМ (2 перекрёстных слоя ядерной реакции)
            float megaRaysDiam = MathHelper.Lerp(320f, 1280f * powerRatio, growEase);
            DrawSapphireRays(
                sb,
                screenCenter,
                diameterPx: megaRaysDiam,
                rotation: spinRot * 0.45f,
                outerColor: darkCrimson,
                innerColor: vividCrimson,
                coreColor: pureWhite,
                intensity: 1.95f * starFade * powerRatio,
                rayDensity: 1.65f,
                coreRadius: 0.14f
            );
            DrawSapphireRays(
                sb,
                screenCenter,
                diameterPx: megaRaysDiam * 0.78f,
                rotation: -spinRot * 0.85f + 0.5f,
                outerColor: vividCrimson,
                innerColor: hotCoral,
                coreColor: pureWhite,
                intensity: 1.65f * starFade * powerRatio,
                rayDensity: 2.10f,
                coreRadius: 0.10f
            );

            // 1б. ПОВЕРХ ЛУЧЕЙ — КРАСНО-БЕЛАЯ ЗВЕЗДА / КРЕСТ
            for (int k = 0; k < 2; k++)
            {
                float ang = spinRot + k * MathHelper.PiOver2;
                float thick = MathHelper.Lerp(22f, 62f, growEase) * starFade;
                Vector2 sScale = new(mainSpan / starRay.Width, thick / starRay.Height);

                sb.Draw(starRay, screenCenter, null, Surface(darkCrimson, 0.85f * starFade),
                    ang, starOrigin, sScale * new Vector2(1.04f, 1.42f), SpriteEffects.None, 0f);
                sb.Draw(starRay, screenCenter, null, Emission(vividCrimson, 1.0f * starFade),
                    ang, starOrigin, sScale, SpriteEffects.None, 0f);
                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 1.0f * starFade),
                    ang, starOrigin, sScale * new Vector2(0.90f, 0.45f), SpriteEffects.None, 0f);
            }

            for (int k = 0; k < 2; k++)
            {
                float ang = spinRot + MathHelper.PiOver4 + k * MathHelper.PiOver2;
                float thick = MathHelper.Lerp(12f, 34f, growEase) * starFade;
                Vector2 dScale = new(diagSpan / starRay.Width, thick / starRay.Height);

                sb.Draw(starRay, screenCenter, null, Emission(hotCoral, 0.92f * starFade),
                    ang, starOrigin, dScale, SpriteEffects.None, 0f);
                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 0.96f * starFade),
                    ang, starOrigin, dScale * new Vector2(0.84f, 0.38f), SpriteEffects.None, 0f);
            }
        }

        // 2. СЛЕПЯЩИЙ BLOOM В МОМЕНТ ПЕРЕХОДА В РАСКРЫТУЮ ДЕТОНАЦИЮ (тики 15..38)
        if (ageTicks >= 15 && ageTicks <= 38)
        {
            float bT = (ageTicks - 15) / 23f;
            float bEnv = MathF.Sin(bT * MathHelper.Pi);
            float bDiam = MathHelper.Lerp(200f, 820f * powerRatio, bT);

            sb.Draw(bloom, screenCenter, null, Emission(vividCrimson, 0.80f * bEnv),
                0f, bloomOrigin, (bDiam * 1.18f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(pureWhite, 0.92f * bEnv * bEnv),
                0f, bloomOrigin, (bDiam * 0.65f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // 3. РАСШИРЕННАЯ СЕРИЯ ЗВУКОВЫХ УДАРНЫХ ВОЛН (5 волн: 3 на раскрытии + 2 в фазе дыры)
        for (int w = 0; w < 5; w++)
        {
            int startTick = 16 + w * 5;
            const int waveDuration = 24;
            if (ageTicks < startTick || ageTicks > startTick + waveDuration)
                continue;

            float wT = (ageTicks - startTick) / (float)waveDuration;
            float easeOut = 1f - MathF.Pow(1f - wT, 2.3f);
            float wAlpha = MathF.Pow(1f - wT, 1.25f) * (1f - w * 0.11f);
            float diam = MathHelper.Lerp(50f, blastRadiusPx * (2.15f + w * 0.24f), easeOut);

            sb.Draw(shockRing, screenCenter, null, Surface(darkCrimson, 0.58f * wAlpha),
                time + w, ringOrigin, (diam * 1.03f) / shockRing.Width, SpriteEffects.None, 0f);
            sb.Draw(shockRing, screenCenter, null, Emission(vividCrimson, 0.88f * wAlpha),
                time + w, ringOrigin, diam / shockRing.Width, SpriteEffects.None, 0f);
            sb.Draw(shockRing, screenCenter, null, Emission(pureWhite, 0.72f * wAlpha),
                -time - w, ringOrigin, (diam * 0.96f) / shockRing.Width, SpriteEffects.None, 0f);
        }

        // 4. ЧЁРНАЯ ДЫРА В ЦЕНТРЕ (тики 18..58)
        if (ageTicks >= 18 && ageTicks <= 56)
        {
            float bhT = (ageTicks - 18) / 38f;
            float implosionT = Math.Clamp((bhT - 0.82f) / 0.18f, 0f, 1f);
            float collapseShrink = 1f - MathHelper.SmoothStep(0f, 0.88f, implosionT);

            float bhIntensity = MathF.Sin(Math.Clamp(bhT, 0f, 1f) * MathHelper.Pi);
            float collapseDiam = MathHelper.Lerp(210f, 510f * powerRatio, MathF.Sin(bhT * MathHelper.PiOver2)) * collapseShrink;

            DrawAccretionVortex(
                worldCenter: epicenterWorld,
                diameterPx: collapseDiam * 1.22f,
                intensity: 1.25f * bhIntensity,
                suctionSpeed: 2.5f,
                darkColor: new Color(4, 0, 2),
                primaryColor: vividCrimson,
                coreColor: pureWhite
            );

            float phase = MathHelper.Lerp(0.32f, 0.96f, bhT);
            DrawUniverseCollapse(
                worldCenter: epicenterWorld,
                diameterPx: collapseDiam,
                phase: phase,
                stageScale: 1.12f * powerRatio,
                tint: Color.White * bhIntensity
            );
        }
    }
    public static void DrawSupernovaCrispStar(
        SpriteBatch sb,
        Vector2 epicenterWorld,
        int ageTicks,
        float powerRatio,
        float opacity = 1f)
    {
        if (Main.dedServ || ageTicks < 6 || ageTicks > 26 || opacity <= 0.01f)
            return;

        Vector2 screenCenter = epicenterWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color pitchBlack = new(6, 0, 2);
        Color darkCrimson = new(22, 2, 8);
        Color vividCrimson = new(245, 22, 56);
        Color hotCoral = new(255, 95, 85);
        Color pureWhite = new(255, 252, 250);

        Texture2D starRay = PointedStarRay;
        Vector2 starOrigin = starRay.Size() * 0.5f;

        float starT = (ageTicks - 6) / 20f;
        float growEase = 1f - MathF.Pow(1f - Math.Clamp(starT / 0.34f, 0f, 1f), 3.4f);
        float starFade = (starT < 0.78f
            ? 1f
            : 1f - MathHelper.SmoothStep(0f, 1f, (starT - 0.78f) / 0.22f)) * opacity;

        float spinRot = starT * MathHelper.Pi * 1.15f;
        float mainSpan = MathHelper.Lerp(72f, 745f * powerRatio, growEase);
        float diagSpan = mainSpan * 0.56f;
        float blackShift = MathHelper.SmoothStep(0f, 1f, Math.Clamp((starT - 0.62f) / 0.23f, 0f, 1f));

        // Внешняя звезда (в конце чернеет с багровым контуром)
        for (int k = 0; k < 2; k++)
        {
            float ang = spinRot + k * MathHelper.PiOver2;
            float thick = MathHelper.Lerp(24f, 68f, growEase) * starFade;
            Vector2 sScale = new(mainSpan / starRay.Width, thick / starRay.Height);

            sb.Draw(starRay, screenCenter, null, Surface(darkCrimson, 0.88f * starFade),
                ang, starOrigin, sScale * new Vector2(1.04f, 1.44f), SpriteEffects.None, 0f);
            sb.Draw(starRay, screenCenter, null, Emission(vividCrimson, 1.0f * starFade),
                ang, starOrigin, sScale, SpriteEffects.None, 0f);

            if (blackShift > 0.02f)
            {
                sb.Draw(starRay, screenCenter, null, Surface(pitchBlack, 0.98f * blackShift * starFade),
                    ang, starOrigin, sScale * new Vector2(0.95f, 0.82f), SpriteEffects.None, 0f);
            }
            else
            {
                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 1.0f * starFade * (1f - blackShift)),
                    ang, starOrigin, sScale * new Vector2(0.90f, 0.45f), SpriteEffects.None, 0f);
            }
        }

        for (int k = 0; k < 2; k++)
        {
            float ang = spinRot + MathHelper.PiOver4 + k * MathHelper.PiOver2;
            float thick = MathHelper.Lerp(14f, 38f, growEase) * starFade;
            Vector2 dScale = new(diagSpan / starRay.Width, thick / starRay.Height);

            sb.Draw(starRay, screenCenter, null, Emission(hotCoral, 0.92f * starFade),
                ang, starOrigin, dScale, SpriteEffects.None, 0f);

            if (blackShift > 0.02f)
            {
                sb.Draw(starRay, screenCenter, null, Surface(pitchBlack, 0.96f * blackShift * starFade),
                    ang, starOrigin, dScale * new Vector2(0.92f, 0.78f), SpriteEffects.None, 0f);
            }
            else
            {
                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 0.96f * starFade * (1f - blackShift)),
                    ang, starOrigin, dScale * new Vector2(0.84f, 0.38f), SpriteEffects.None, 0f);
            }
        }

        // Быстро вращающаяся белая звезда в центре чёрной звезды
        if (blackShift > 0.05f)
        {
            float fastInnerRot = -spinRot * 4.4f - time * 18f;
            float innerSpan = mainSpan * 0.44f * (0.75f + 0.25f * blackShift);
            float innerThick = MathHelper.Lerp(14f, 28f, blackShift) * starFade;

            for (int k = 0; k < 2; k++)
            {
                float ang = fastInnerRot + k * MathHelper.PiOver2;
                Vector2 iScale = new(innerSpan / starRay.Width, innerThick / starRay.Height);

                sb.Draw(starRay, screenCenter, null, Emission(vividCrimson, 0.90f * blackShift * starFade),
                    ang, starOrigin, iScale * new Vector2(1.06f, 1.35f), SpriteEffects.None, 0f);
                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 1.0f * blackShift * starFade),
                    ang, starOrigin, iScale, SpriteEffects.None, 0f);
            }

            for (int k = 0; k < 2; k++)
            {
                float ang = fastInnerRot + MathHelper.PiOver4 + k * MathHelper.PiOver2;
                Vector2 iDiagScale = new((innerSpan * 0.62f) / starRay.Width, (innerThick * 0.62f) / starRay.Height);

                sb.Draw(starRay, screenCenter, null, Emission(pureWhite, 0.95f * blackShift * starFade),
                    ang, starOrigin, iDiagScale, SpriteEffects.None, 0f);
            }
        }
    }
    public static void DrawProceduralNinePointStar(
            SpriteBatch sb,
            Vector2 screenCenter,
            float spinAngle,
            int brokenRayMask,
            float scale = 1.0f,
            bool isLastStand = false)
        {
            const int pointCount = 9;
            float time = Main.GlobalTimeWrappedHourly;

            Color pitchBlack = new(5, 0, 2);
            Color darkCrimson = new(115, 8, 24);
            Color vividCrimson = new(245, 22, 56);
            Color pureWhite = new(255, 250, 252);

            Texture2D bloom = SoftBloomCircle;
            Texture2D ray = PointedStarRay;
            Texture2D ribbon = SoftBeamRibbon;
            Vector2 rayOrigin = ray.Size() * 0.5f;

            // 1. Тёмная дымчатая аура за звездой
            float auraSize = (isLastStand ? 136f : 104f) * scale;
            sb.Draw(bloom, screenCenter, null, Surface(pitchBlack, 0.78f),
                0f, bloom.Size() * 0.5f, auraSize / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(isLastStand ? pureWhite : darkCrimson, isLastStand ? 0.52f : 0.34f),
                0f, bloom.Size() * 0.5f, (auraSize * 0.72f) / bloom.Width, SpriteEffects.None, 0f);

            // Вычисляем вершины внутренних впадин и кончиков 9-конечной звезды
            Span<Vector2> outerTips = stackalloc Vector2[pointCount];
            Span<Vector2> innerValleys = stackalloc Vector2[pointCount];
            float step = MathHelper.TwoPi / pointCount;

            for (int k = 0; k < pointCount; k++)
            {
                float tipAngle = spinAngle - MathHelper.PiOver2 + k * step;
                float valleyAngle = tipAngle + step * 0.5f;
                bool broken = (brokenRayMask & (1 << k)) != 0;

                float tipDist = (broken ? 14f : (isLastStand ? 68f : 56f)) * scale;
                float valleyDist = (isLastStand ? 20f : 16f) * scale;

                outerTips[k] = screenCenter + tipAngle.ToRotationVector2() * tipDist;
                innerValleys[k] = screenCenter + valleyAngle.ToRotationVector2() * valleyDist;
            }

            // 2. Внутренний острый каркас звезды (пересекающиеся грани нонаграммы {9/4})
            for (int k = 0; k < pointCount; k++)
            {
                bool brokenA = (brokenRayMask & (1 << k)) != 0;
                int nextIdx = (k + 4) % pointCount;
                bool brokenB = (brokenRayMask & (1 << nextIdx)) != 0;
                if (brokenA || brokenB)
                    continue;

                Vector2 a = Vector2.Lerp(screenCenter, outerTips[k], 0.56f);
                Vector2 b = Vector2.Lerp(screenCenter, outerTips[nextIdx], 0.56f);
                Vector2 diff = b - a;
                float chordLen = diff.Length();
                if (chordLen > 2f)
                {
                    float chordRot = diff.ToRotation();
                    Vector2 chordMid = (a + b) * 0.5f;
                    sb.Draw(ribbon, chordMid, null, Surface(pitchBlack, 0.92f),
                        chordRot, ribbon.Size() * 0.5f, new Vector2(chordLen / ribbon.Width, (6.5f * scale) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, chordMid, null, Emission(vividCrimson, 0.72f),
                        chordRot, ribbon.Size() * 0.5f, new Vector2(chordLen / ribbon.Width, (3.2f * scale) / ribbon.Height), SpriteEffects.None, 0f);
                }
            }

            // 3. Девять широких клиновидных лучей от самого центра
            for (int k = 0; k < pointCount; k++)
            {
                bool isBroken = (brokenRayMask & (1 << k)) != 0;
                float angle = spinAngle - MathHelper.PiOver2 + k * step;
                Vector2 dir = angle.ToRotationVector2();
                float pulse = 0.94f + 0.06f * MathF.Sin(time * 9f + k * 1.3f);

                if (!isBroken)
                {
                    float bladeLen = (isLastStand ? 68f : 56f) * scale * pulse;
                    float baseThick = (isLastStand ? 22f : 18f) * scale;
                    Vector2 bladeCenter = screenCenter + dir * (bladeLen * 0.46f);

                    // Чёрный контур клинка
                    sb.Draw(ray, bladeCenter, null, Surface(pitchBlack, 0.98f),
                        angle, rayOrigin, new Vector2((bladeLen * 1.05f) / ray.Width, (baseThick * 1.38f) / ray.Height), SpriteEffects.None, 0f);
                    // Багровое тело луча
                    sb.Draw(ray, bladeCenter, null, Emission(vividCrimson, 1.0f),
                        angle, rayOrigin, new Vector2(bladeLen / ray.Width, baseThick / ray.Height), SpriteEffects.None, 0f);
                    // Острая бело-алая сердцевина
                    sb.Draw(ray, bladeCenter, null, Emission(isLastStand ? pureWhite : new Color(255, 195, 205), 0.96f),
                        angle, rayOrigin, new Vector2((bladeLen * 0.78f) / ray.Width, (baseThick * 0.34f) / ray.Height), SpriteEffects.None, 0f);
                }
                else
                {
                    // Обугленный короткий обломок у самого центра
                    float stubLen = 15f * scale;
                    float stubThick = 11f * scale;
                    Vector2 stubCenter = screenCenter + dir * (stubLen * 0.42f);

                    sb.Draw(ray, stubCenter, null, Surface(pitchBlack, 0.98f),
                        angle, rayOrigin, new Vector2(stubLen / ray.Width, stubThick / ray.Height), SpriteEffects.None, 0f);
                    sb.Draw(ray, stubCenter, null, Emission(darkCrimson, 0.42f),
                        angle, rayOrigin, new Vector2((stubLen * 0.72f) / ray.Width, (stubThick * 0.38f) / ray.Height), SpriteEffects.None, 0f);
                }
            }

            // 4. Глубокие чёрные впадины между лучами, формирующие резкий силуэт звезды
            for (int k = 0; k < pointCount; k++)
            {
                sb.Draw(bloom, innerValleys[k], null, Surface(pitchBlack, 0.92f),
                    0f, bloom.Size() * 0.5f, (12f * scale) / bloom.Width, SpriteEffects.None, 0f);
            }

            // 5. Центральное пустотное ядро с алой кромкой
            float coreDiam = (isLastStand ? 22f : 18f) * scale;
            sb.Draw(bloom, screenCenter, null, Emission(isLastStand ? pureWhite : vividCrimson, 0.95f),
                0f, bloom.Size() * 0.5f, (coreDiam * 1.28f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Surface(pitchBlack, 1.0f),
                0f, bloom.Size() * 0.5f, coreDiam / bloom.Width, SpriteEffects.None, 0f);
        }
        private static Vector2 WorldToRenderTargetUV(RenderTarget2D target, Vector2 worldCenter)
    {
        float padX = (target.Width - Main.screenWidth) * 0.5f;
        float padY = (target.Height - Main.screenHeight) * 0.5f;
        Vector2 screenPos = Vector2.Transform(worldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);

        return new Vector2(
            (screenPos.X + padX) / Math.Max(1f, target.Width),
            (screenPos.Y + padY) / Math.Max(1f, target.Height)
        );
    }

    public static bool ApplyGlowDarksPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        float intensity,
        float threshold = 0.45f,
        float radius = 8.0f,
        Color? darkTint = null)
    {
        if (Main.dedServ || intensity <= 0.003f)
            return false;

        Effect? shader = GlowDarksShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uResolution"]?.SetValue(new Vector2(source.Width, source.Height));
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uThreshold"]?.SetValue(threshold);
        shader.Parameters["uRadius"]?.SetValue(radius);
        shader.Parameters["uDarkTint"]?.SetValue((darkTint ?? new Color(18, 2, 5)).ToVector3());

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    public static bool ApplyEdgeRaysPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float intensity,
        float threshold = 0.08f,
        float rayLength = 0.08f,
        Color? rayColor = null)
    {
        if (Main.dedServ || intensity <= 0.003f)
            return false;

        Effect? shader = EdgeRaysShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uResolution"]?.SetValue(new Vector2(source.Width, source.Height));
        shader.Parameters["uCenterUV"]?.SetValue(WorldToRenderTargetUV(source, worldCenter));
        shader.Parameters["uIntensity"]?.SetValue(intensity);
        shader.Parameters["uThreshold"]?.SetValue(threshold);
        shader.Parameters["uRayLength"]?.SetValue(rayLength);
        shader.Parameters["uRayColor"]?.SetValue((rayColor ?? new Color(220, 20, 48)).ToVector3());

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    public static bool ApplyMotionBlurPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        Vector2 velocityUV,
        float motionStrength = 1.0f,
        float radialStrength = 0.0f)
    {
        if (Main.dedServ || (motionStrength <= 0.003f && radialStrength <= 0.003f))
            return false;

        Effect? shader = MotionBlurShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uCenterUV"]?.SetValue(WorldToRenderTargetUV(source, worldCenter));
        shader.Parameters["uVelocityUV"]?.SetValue(velocityUV);
        shader.Parameters["uMotionStrength"]?.SetValue(motionStrength);
        shader.Parameters["uRadialStrength"]?.SetValue(radialStrength);

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }

    public static bool ApplyVolumetricBlackFogPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Vector2 worldCenter,
        float density,
        float turbulence = 0.75f,
        float clearRadius = 0.25f,
        float heartWaveRadius = 0f,
        float heartWaveWidth = 0.11f,
        float heartWaveGlow = 0f,
        Color? darkColor = null,
        Color? scatterColor = null)
    {
        if (Main.dedServ || density <= 0.003f)
            return false;

        Effect? shader = VolumetricBlackFogShader;
        if (shader == null)
            return false;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;

        float padX = (source.Width - Main.screenWidth) * 0.5f;
        float padY = (source.Height - Main.screenHeight) * 0.5f;

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);

        shader.Parameters["uResolution"]?.SetValue(new Vector2(source.Width, source.Height));
        shader.Parameters["uScreenPos"]?.SetValue(Main.screenPosition - new Vector2(padX, padY));
        shader.Parameters["uCenterUV"]?.SetValue(WorldToRenderTargetUV(source, worldCenter));
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);

        shader.Parameters["uDensity"]?.SetValue(density);
        shader.Parameters["uTurbulence"]?.SetValue(turbulence);
        shader.Parameters["uClearRadius"]?.SetValue(clearRadius);
        shader.Parameters["uHeartWaveRadius"]?.SetValue(heartWaveRadius);
        shader.Parameters["uHeartWaveWidth"]?.SetValue(heartWaveWidth);
        shader.Parameters["uHeartWaveGlow"]?.SetValue(heartWaveGlow);
        shader.Parameters["uDarkColor"]?.SetValue((darkColor ?? new Color(3, 1, 3)).ToVector3());
        shader.Parameters["uScatterColor"]?.SetValue((scatterColor ?? new Color(135, 14, 34)).ToVector3());

        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        sb.Draw(source, Vector2.Zero, Color.White);
        sb.End();

        return true;
    }
}
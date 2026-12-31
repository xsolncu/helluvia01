#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

/// <summary>
/// Слои эффектов `Helluvia Sovereign Blade`, которые можно гибко распределять
/// в `HelluviaFlagshipScenePass` (под или поверх постпроцессинга).
/// </summary>
[Flags]
public enum HelluviaSceneEffectLayer
{
    None               = 0,
    DenseSmoke         = 1 << 0,
    DissolveSlashes    = 1 << 1,
    DarkShockwaves     = 1 << 2,
    ShadowCorridors    = 1 << 3,
    CrimsonPillars     = 1 << 4,
    HorizonRifts       = 1 << 5,
    HitImpacts         = 1 << 6,
    ActiveProjectiles  = 1 << 7,
    FinaleOverlay       = 1 << 8,
    TimeDilatedNeedles  = 1 << 9,
    ResidualBeamStreaks = 1 << 10,

    AllFx = DenseSmoke | DissolveSlashes | DarkShockwaves | ShadowCorridors | CrimsonPillars | HorizonRifts | HitImpacts | TimeDilatedNeedles | ResidualBeamStreaks,
    All   = AllFx | ActiveProjectiles | FinaleOverlay
}

/// <summary>
/// Режим тонального `BLACK + RED` прохода `HelluviaFlagshipScenePass`.
/// </summary>
public enum HelluviaBlackRedMode : byte
{
    TonalBlackRed = 0,
    TonalBlackRedSolidSky = 1
}

/// <summary>
/// Конфигурация `HelluviaFlagshipScenePass` (`v100_18` — резкий драйвовый BLACK+RED строб +2 тика длительности + зум камеры).
/// </summary>
public sealed class HelluviaFlagshipSceneConfig
{
    public HelluviaBlackRedMode Mode { get; set; } = HelluviaBlackRedMode.TonalBlackRed;

    /// <summary>Глубокий чистый чёрный тон теней.</summary>
    public Color BlackColor { get; set; } = new(2, 0, 1);

    /// <summary>Сочный ало-красный для драйвового контраста (без выедания деталей мира).</summary>
    public Color RedColor { get; set; } = new(246, 12, 34);

    /// <summary>Цвет неба (используется только если `Mode == TonalBlackRedSolidSky`).</summary>
    public Color SkyColor { get; set; } = new(4, 0, 2);

    /// <summary>Порог `TriggerDuotoneFlicker` (`ScreenDuotone.fxb`).</summary>
    public float StrobeThreshold { get; set; } = 0.15f;

    /// <summary>Длительность каждого резкого импульса `BLACK + RED` (+2 тика -> `4` тика).</summary>
    public int StrobeOnTicks { get; set; } = 4;

    /// <summary>Длительность паузы с обычным цветокором между импульсами (`3` тика).</summary>
    public int StrobeOffTicks { get; set; } = 3;

    public HelluviaSceneEffectLayer OverWorldLayers { get; set; } = HelluviaSceneEffectLayer.All;
    public HelluviaSceneEffectLayer OverPostFxLayers { get; set; } = HelluviaSceneEffectLayer.None;

    public static HelluviaFlagshipSceneConfig PureBlackRed() => new();
}

public interface IHelluviaFlagshipDeferredVisual
{
    int FlagshipDrawOrder { get; }
    HelluviaSceneEffectLayer SceneLayer { get; }
    void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform);
}

/// <summary>
/// Полноценный `ICinematicScenePass` для флагманского клинка `Helluvia Sovereign Blade` (`v100_18`):
/// - Резкий драйвовый `BLACK + RED` строб (`4t ON · 3t OFF` по умолчанию + ускоряемый режим для Навыка 5);
/// - Две резкие `BW`-вспышки (`TriggerBwBlackFlash`) для белой звёздной сцены `Shadow Assault`;
/// - Плавный/резкий кинематографичный зум камеры (`RequestCameraZoom` -> `ModifyTransformMatrix`, например зум-ин `1.36×` -> отдаление до `90%` `0.90×`!).
/// </summary>
public sealed class HelluviaFlagshipScenePass : ModSystem, ICinematicScenePass
{
    private readonly struct DeferredProjEntry
    {
        public readonly int Order;
        public readonly int ProjIndex;

        public DeferredProjEntry(int order, int projIndex)
        {
            Order = order;
            ProjIndex = projIndex;
        }
    }

    public static HelluviaFlagshipSceneConfig Config { get; set; } = HelluviaFlagshipSceneConfig.PureBlackRed();

    // Драйвовый строб-секвенсер с точным равным интервалом и мгновенным обрывом в обычный цветокор!
    private static int _strobePulsesLeft;
    private static int _strobeStepTick;
    private static int _strobeActiveOnTicks = 4;
    private static int _strobeActiveOffTicks = 3;
    private static bool _strobeOnNow;
    private static int _bwBlackFlashTicks;
    private static int _impactFrameTicks;
    private static int _whiteFlashTicks;
    private static int _whiteFlashTotal;
    private static float _whiteFlashPeakOp;
    private static bool _skyOverrideWasActiveLastFrame;
    private static uint _lastScenePassFrame;

    // Кинематографичный контроллер зума камеры (Навык 5: резкий зум-ин на меч -> отъезд до 90%!)
    private static float _cameraZoomMult = 1.0f;
    private static float _cameraZoomTarget = 1.0f;
    private static float _cameraZoomLerp = 0.24f;
    private static int _cameraZoomHoldTicks;

    public int Priority => 52;

    public static bool IsBlackRedActive => _strobePulsesLeft > 0;
    public static bool IsBwBlackFlashActive => _bwBlackFlashTicks > 0;
    public static float CurrentCameraZoomMult => _cameraZoomMult;

    public static bool IsScenePassHandlingFrame =>
        !Main.dedServ && !Main.gameMenu && (Main.GameUpdateCount - _lastScenePassFrame <= 2);

    public bool IsActive =>
        !Main.dedServ
        && !Main.gameMenu
        && (_strobePulsesLeft > 0
            || _bwBlackFlashTicks > 0
            || _impactFrameTicks > 0
            || _whiteFlashTicks > 0
            || HelluviaFlagshipFxSystem.IsWhiteStarfieldActive
            || HelluviaFlagshipFxSystem.IsDimensionDarkSkyActive
            || HelluviaFlagshipFxSystem.HasAnyActiveOverlay
            || HasAnyActiveDeferredProjectile());

    /// <summary>
    /// Запрашивает кинематографичный зум камеры (например `1.38f` резкий наезд или `0.90f` отдаление до 90%).
    /// После истечения `holdTicks` камера плавно возвращается к `1.00f`.
    /// </summary>
    public static void RequestCameraZoom(float targetZoomMult, float lerpSpeed = 0.30f, int holdTicks = 6)
    {
        if (Main.dedServ)
            return;
        _cameraZoomTarget = Math.Clamp(targetZoomMult, 0.72f, 1.65f);
        _cameraZoomLerp = Math.Clamp(lerpSpeed, 0.06f, 0.75f);
        _cameraZoomHoldTicks = Math.Max(_cameraZoomHoldTicks, Math.Max(1, holdTicks));
    }

    public static void ResetCameraZoomImmediate()
    {
        _cameraZoomMult = 1.0f;
        _cameraZoomTarget = 1.0f;
        _cameraZoomHoldTicks = 0;
    }

    /// <summary>
    /// Запускает короткий резкий `BLACK + RED` строб с равным интервалом (по умолчанию `4t ON · 3t OFF`).
    /// </summary>
    public static void TriggerBlackRedStrobe(
        int pulseCount = 2,
        bool withPixelSort = false,
        Vector2? focusWorld = null,
        int? onTicksOverride = null,
        int? offTicksOverride = null)
    {
        if (Main.dedServ)
            return;

        Player? lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        float fxScale = WeaponScreenEffectSystem.ResolveScale(lp, lp.HeldItem, 1.0f);
        if (fxScale < 0.22f)
            return;

        int pulses = Math.Clamp(pulseCount, 1, 4);
        int onT = Math.Clamp(onTicksOverride ?? Config.StrobeOnTicks, 1, 6);
        int offT = Math.Clamp(offTicksOverride ?? Config.StrobeOffTicks, 2, 6);

        _strobeActiveOnTicks = onT;
        _strobeActiveOffTicks = offT;
        if (_strobePulsesLeft <= 0)
        {
            _strobePulsesLeft = pulses;
            _strobeStepTick = 0;
        }
        else
        {
            _strobePulsesLeft = Math.Max(_strobePulsesLeft, pulses);
        }

        if (withPixelSort)
        {
            WeaponScreenEffectSystem.TriggerPixelSort(
                lp,
                focusWorld ?? lp.MountedCenter,
                strength: 0.94f,
                angle: -0.38f,
                threshold: 0.13f,
                streakLength: 0.22f,
                decay: 0.36f,
                item: lp.HeldItem,
                weaponBaseScale: 1.0f
            );
        }
    }

    public static void TriggerPureBlackRed(int durationTicks = 10, bool withPixelSort = false, Vector2? focusWorld = null)
    {
        int pulses = durationTicks <= 5 ? 1 : (durationTicks <= 11 ? 2 : 3);
        TriggerBlackRedStrobe(pulses, withPixelSort, focusWorld);
    }

    public static void TriggerBwBlackFlash(int durationTicks = 6)
    {
        if (Main.dedServ)
            return;

        Player? lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        float fxScale = WeaponScreenEffectSystem.ResolveScale(lp, lp.HeldItem, 1.0f);
        if (fxScale < 0.22f)
            return;

        _bwBlackFlashTicks = Math.Max(_bwBlackFlashTicks, Math.Clamp(durationTicks, 2, 16));
    }

    /// <summary>
    /// Короткий резкий аниме impact-frame (`2` тика: 1-й кадр контрастный ЧЁРНЫЙ+БЕЛЫЙ, 2-й кадр инверсия БЕЛЫЙ+ЧЁРНЫЙ),
    /// после чего сразу без паузы подхватывается стоящий в очереди `BLACK + RED` строб!
    /// </summary>
    public static void TriggerImpactFrame(int ticks = 2)
    {
        if (Main.dedServ)
            return;

        Player? lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        float fxScale = WeaponScreenEffectSystem.ResolveScale(lp, lp.HeldItem, 1.0f);
        if (fxScale < 0.22f)
            return;

        _impactFrameTicks = Math.Max(_impactFrameTicks, Math.Clamp(ticks, 1, 4));
    }

    /// <summary>
    /// Мощная резкая БЕЛАЯ вспышка поверх сцены (используется перед финальным взрывом `Dimension Sever` вместе с `s_rays`!).
    /// </summary>
    public static void TriggerWhiteFlashPulse(int ticks = 2, float peakOpacity = 0.84f)
    {
        if (Main.dedServ)
            return;

        Player? lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        float fxScale = WeaponScreenEffectSystem.ResolveScale(lp, lp.HeldItem, 1.0f);
        if (fxScale < 0.22f)
            return;

        int dur = Math.Clamp(ticks, 1, 5);
        _whiteFlashTotal = dur;
        _whiteFlashTicks = dur;
        _whiteFlashPeakOp = Math.Clamp(peakOpacity * fxScale, 0.15f, 0.96f);
    }

    public static void ClearWhiteFlash()
    {
        _whiteFlashTicks = 0;
        _whiteFlashTotal = 0;
        _whiteFlashPeakOp = 0f;
    }

    public static void StopBlackRed()
    {
        _strobePulsesLeft = 0;
        _strobeStepTick = 0;
        _strobeOnNow = false;
        _bwBlackFlashTicks = 0;
        _impactFrameTicks = 0;
        ClearWhiteFlash();
    }

    public static bool ShouldDeferProjectile(IHelluviaFlagshipDeferredVisual visual)
    {
        if (!IsScenePassHandlingFrame)
            return false;

        HelluviaSceneEffectLayer layer = visual.SceneLayer;
        return (Config.OverWorldLayers & layer) != 0 || (Config.OverPostFxLayers & layer) != 0;
    }

    private static bool HasAnyActiveDeferredProjectile()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.ModProjectile is IHelluviaFlagshipDeferredVisual)
                return true;
        }
        return false;
    }

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
        StopBlackRed();
        ResetCameraZoomImmediate();
        _skyOverrideWasActiveLastFrame = false;
    }

    public override void OnWorldUnload()
    {
        StopBlackRed();
        ResetCameraZoomImmediate();
        _skyOverrideWasActiveLastFrame = false;
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        bool skyOverride = _bwBlackFlashTicks > 0 || (_strobeOnNow && Config.Mode == HelluviaBlackRedMode.TonalBlackRedSolidSky);
        if (skyOverride || _skyOverrideWasActiveLastFrame)
            Main.renderNow = true;
        _skyOverrideWasActiveLastFrame = skyOverride;
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        if (MathF.Abs(_cameraZoomMult - 1.0f) > 0.0015f)
            transform.Zoom *= _cameraZoomMult;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_whiteFlashTicks > 0)
        {
            _whiteFlashTicks--;
            if (_whiteFlashTicks <= 0)
                _whiteFlashPeakOp = 0f;
        }

        // Обновление плавного/резкого кинематографичного зума камеры!
        if (_cameraZoomHoldTicks > 0)
        {
            _cameraZoomHoldTicks--;
            _cameraZoomMult = MathHelper.Lerp(_cameraZoomMult, _cameraZoomTarget, _cameraZoomLerp);
        }
        else if (MathF.Abs(_cameraZoomMult - 1.0f) > 0.002f)
        {
            _cameraZoomMult = MathHelper.Lerp(_cameraZoomMult, 1.0f, 0.14f);
            if (MathF.Abs(_cameraZoomMult - 1.0f) <= 0.002f)
                _cameraZoomMult = 1.0f;
        }

        _strobeOnNow = false;

        // ПРИОРИТЕТ 0: Короткий резкий аниме Impact Frame (2 кадра: ЧЁРНЫЙ+БЕЛЫЙ -> инверсия БЕЛЫЙ+ЧЁРНЫЙ -> сразу в BLACK+RED!)
        if (_impactFrameTicks > 0)
        {
            bool invertWhiteBg = (_impactFrameTicks == 1);
            _impactFrameTicks--;
            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                bgColor: invertWhiteBg ? Color.White : Color.Black,
                fgColor: invertWhiteBg ? Color.Black : Color.White,
                durationTicks: 4,
                pulsePeriod: 4,
                threshold: 0.20f,
                contrast: 12f
            );
            return;
        }

        if (_bwBlackFlashTicks > 0)
        {
            _bwBlackFlashTicks--;
            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                bgColor: Color.Black,
                fgColor: Color.White,
                durationTicks: 4,
                pulsePeriod: 4,
                threshold: 0.22f,
                contrast: 5.5f
            );
            return;
        }

        // Резкий драйвовый BLACK + RED строб (`4t ON · 3t OFF` по умолчанию) с мгновенным обрывом в обычный цветокор!
        if (_strobePulsesLeft > 0)
        {
            int onTicks = Math.Clamp(_strobeActiveOnTicks, 1, 6);
            int offTicks = Math.Clamp(_strobeActiveOffTicks, 2, 6);
            int cycleLen = onTicks + offTicks;

            if (_strobeStepTick < onTicks)
            {
                _strobeOnNow = true;
                ScreenPostProcessSystem.TriggerDuotoneFlicker(
                    bgColor: Config.BlackColor,
                    fgColor: Config.RedColor,
                    durationTicks: 4,
                    pulsePeriod: 4,
                    threshold: Config.StrobeThreshold,
                    contrast: 10f
                );
            }

            _strobeStepTick++;

            if (_strobePulsesLeft == 1 && _strobeStepTick >= onTicks)
            {
                _strobePulsesLeft = 0;
                _strobeStepTick = 0;
            }
            else if (_strobeStepTick >= cycleLen)
            {
                _strobeStepTick = 0;
                _strobePulsesLeft--;
            }
        }
    }

    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (_bwBlackFlashTicks > 0)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle fullCanvas = EffectDrawing.GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));
            sb.Draw(pixel, fullCanvas, Color.Black);
            return;
        }

        if (!_strobeOnNow || Config.Mode != HelluviaBlackRedMode.TonalBlackRedSolidSky)
            return;

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle rect = EffectDrawing.GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));
        sb.Draw(pix, rect, Config.SkyColor);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        _lastScenePassFrame = Main.GameUpdateCount;

        HelluviaSceneEffectLayer stageMask = Config.OverWorldLayers & ~Config.OverPostFxLayers;
        if (stageMask == HelluviaSceneEffectLayer.None)
            return;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            targetTransform
        );

        DrawLayerGroup(sb, targetTransform, stageMask);

        sb.End();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        layers.Insert(0, new LegacyGameInterfaceLayer(
            "helluvia01: HelluviaFlagshipScenePass PostFx & Fallback",
            delegate
            {
                DrawPostFxInterfaceLayer(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawPostFxInterfaceLayer(SpriteBatch sb)
    {
        bool sceneRan = IsScenePassHandlingFrame;
        HelluviaSceneEffectLayer mask = sceneRan ? Config.OverPostFxLayers : HelluviaSceneEffectLayer.AllFx;
        bool hasWhiteFlash = _whiteFlashTicks > 0 && _whiteFlashPeakOp > 0.01f;

        bool hasFx = mask != HelluviaSceneEffectLayer.None && (mask & HelluviaSceneEffectLayer.AllFx) != 0 && HelluviaFlagshipFxSystem.HasAnyActiveOverlay;
        bool hasProj = mask != HelluviaSceneEffectLayer.None && (mask & (HelluviaSceneEffectLayer.ActiveProjectiles | HelluviaSceneEffectLayer.FinaleOverlay)) != 0 && HasAnyActiveDeferredProjectile();
        if (!hasFx && !hasProj && !hasWhiteFlash)
            return;

        if (!hasFx && !hasProj)
        {
            float wfFrac = (_whiteFlashTicks) / (float)Math.Max(1, _whiteFlashTotal);
            float wfOp = _whiteFlashPeakOp * (0.42f + 0.58f * wfFrac);
            Texture2D wPix = TextureAssets.MagicPixel.Value;
            sb.Draw(wPix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Rectangle(0, 0, wPix.Width, wPix.Height), new Color(255, 248, 250) * wfOp);
            return;
        }

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            view
        );

        DrawLayerGroup(sb, view, mask);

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

        if (hasWhiteFlash)
        {
            float wfFrac = _whiteFlashTicks / (float)Math.Max(1, _whiteFlashTotal);
            float wfOp = _whiteFlashPeakOp * (0.42f + 0.58f * wfFrac);
            Texture2D wPix = TextureAssets.MagicPixel.Value;
            sb.Draw(wPix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Rectangle(0, 0, wPix.Width, wPix.Height), new Color(255, 248, 250) * wfOp);
        }
    }

    private static void DrawLayerGroup(SpriteBatch sb, Matrix targetTransform, HelluviaSceneEffectLayer mask)
    {
        HelluviaSceneEffectLayer bgFxMask = mask & (
            HelluviaSceneEffectLayer.DenseSmoke
            | HelluviaSceneEffectLayer.DissolveSlashes
            | HelluviaSceneEffectLayer.DarkShockwaves
            | HelluviaSceneEffectLayer.ShadowCorridors
            | HelluviaSceneEffectLayer.CrimsonPillars
            | HelluviaSceneEffectLayer.HorizonRifts
            | HelluviaSceneEffectLayer.TimeDilatedNeedles
            | HelluviaSceneEffectLayer.ResidualBeamStreaks
        );
        if (bgFxMask != HelluviaSceneEffectLayer.None)
            HelluviaFlagshipFxSystem.DrawFlagshipLayers(sb, targetTransform, bgFxMask);

        HelluviaSceneEffectLayer projMask = mask & (HelluviaSceneEffectLayer.ActiveProjectiles | HelluviaSceneEffectLayer.FinaleOverlay);
        if (projMask != HelluviaSceneEffectLayer.None)
        {
            Span<DeferredProjEntry> entries = stackalloc DeferredProjEntry[64];
            int count = 0;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.ModProjectile is IHelluviaFlagshipDeferredVisual vis
                    && (vis.SceneLayer & projMask) != 0
                    && count < entries.Length)
                {
                    DeferredProjEntry e = new(vis.FlagshipDrawOrder, i);
                    int j = count - 1;
                    while (j >= 0 && entries[j].Order > e.Order)
                    {
                        entries[j + 1] = entries[j];
                        j--;
                    }
                    entries[j + 1] = e;
                    count++;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (Main.projectile[entries[i].ProjIndex].ModProjectile is IHelluviaFlagshipDeferredVisual vis)
                    vis.DrawFlagshipScenePass(sb, targetTransform);
            }
        }

        if ((mask & HelluviaSceneEffectLayer.HitImpacts) != 0)
            HelluviaFlagshipFxSystem.DrawFlagshipLayers(sb, targetTransform, HelluviaSceneEffectLayer.HitImpacts);
    }
}

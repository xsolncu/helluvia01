#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public interface IMinaDeferredColoredVisual
{
    int ColoredDrawOrder { get; }
    void DrawColoredPass(SpriteBatch sb, Matrix targetTransform);
}

public sealed partial class MinaScenePass : ModSystem, ICinematicScenePass
{
    private readonly struct DeferredEntry
    {
        public readonly int Order;
        public readonly int ProjIndex;

        public DeferredEntry(int order, int projIndex)
        {
            Order = order;
            ProjIndex = projIndex;
        }
    }

    private static float _eclipseFade;
    private static float _cameraZoom = 1f;
    private static float _cameraLockBlend;
    private static Vector2 _lockedCenter;
    private static bool _hasLockedCenter;
    private static uint _lastColoredFrame;
    private bool _palmBackdropLit;
    private bool _liveSkyLastFrame;

    public int Priority => 55;
    public bool IsActive => MinaCommittedPalmPlayer.LocalEvadeCueActive || FlawlessAdvancePlayer.LocalBurstActive ||
        MinaArenaPlayer.LocalEvadeVisible || IsPhase2RushActive || IsPhase2AbyssActive || IsPhase3TransitionActive || IsPhase3VoidActive || IsPhase3DesperateActive ||
        BlackSky || VoidSky || IvorySky || IsDrawingColored || _eclipseFade > 0.01f ||
        (TryGetActiveBoss(out var boss) && (boss.IsPhase2Staggered || boss.PalmStarFlare > 0f || boss.CurrentDashTell != MinaTheWitchBoss.DashTell.None));

    public static bool IsDeferredToColoredPass =>
        IsDrawingColored && (Main.GameUpdateCount - _lastColoredFrame <= 2);

    private static bool TryGetActiveBoss([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        boss = null;
        if (Main.dedServ || Main.gameMenu)
            return false;

        int bossType = ModContent.NPCType<MinaTheWitchBoss>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MinaTheWitchBoss active)
            {
                boss = active;
                return true;
            }
        }
        return false;
    }

    public static bool IsBossFightActive => TryGetActiveBoss(out _);
    internal static bool IsPhase2RushActive => TryGetActiveBoss(out var boss) && boss.IsPhase2RushActive;
    internal static bool IsPhase2AbyssActive => TryGetActiveBoss(out var boss) && boss.IsPhase2AbyssActive;
    internal static bool IsPhase3TransitionActive => TryGetActiveBoss(out var boss) && boss.IsPhase3TransitionActive;
    internal static bool IsPhase3VoidActive => TryGetActiveBoss(out var boss) && boss.IsPhase3VoidActive;
    internal static bool IsPhase3DesperateActive => TryGetActiveBoss(out var boss) && boss.IsPhase3DesperateActive;
    internal static bool IsWhiteTunnelActive => TryGetActiveBoss(out var boss) && boss.WhiteWard is { WhiteTunnelActive: true };

    internal static bool TryGetPhase3DesperateBoss([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        if (TryGetActiveBoss(out var active) && active.IsPhase3DesperateActive)
        {
            boss = active;
            return true;
        }
        boss = null;
        return false;
    }

    internal static bool TryGetPhase3VoidBoss([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        if (TryGetActiveBoss(out var active) && active.IsPhase3VoidActive)
        {
            boss = active;
            return true;
        }
        boss = null;
        return false;
    }

    internal static bool TryGetPhase3TransitionBoss([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        if (TryGetActiveBoss(out var active) && active.IsPhase3TransitionActive)
        {
            boss = active;
            return true;
        }
        boss = null;
        return false;
    }

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.IsSceneColoredPassActive)
                return true;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.ModProjectile is IMinaDeferredColoredVisual)
                    return true;
            }
            return false;
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RegisterScenePass(this);
            On_OverlayManager.Draw += DrawLegacyRubyBackground;
        }
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_OverlayManager.Draw -= DrawLegacyRubyBackground;
            ScreenPostProcessSystem.UnregisterScenePass(this);
        }

        var rubyRay = _rubyRay;
        var irisDisc = _irisDisc;
        var rubyInk = _rubyInk;
        var refugeWorld = _refugeWorld;
        var refugeMaskBlend = _refugeMaskBlend;
        var voidRtA = _voidAbyssRtA;
        var voidRtB = _voidAbyssRtB;
        _rubyRay = null;
        _irisDisc = null;
        _rubyInk = null;
        _refugeWorld = null;
        _refugeMaskBlend = null;
        _voidAbyssRtA = null;
        _voidAbyssRtB = null;
        _voidAbyssActive = null;
        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;
        _hasLockedCenter = false;

        if (rubyRay != null || irisDisc != null || rubyInk != null || refugeWorld != null || refugeMaskBlend != null || voidRtA != null || voidRtB != null)
        {
            Main.QueueMainThreadAction(() =>
            {
                rubyRay?.Dispose();
                irisDisc?.Dispose();
                rubyInk?.Dispose();
                refugeWorld?.Dispose();
                refugeMaskBlend?.Dispose();
                voidRtA?.Dispose();
                voidRtB?.Dispose();
            });
        }
    }

    public override void OnWorldUnload()
    {
        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;
        _hasLockedCenter = false;
        _palmBackdropLit = false;
        _liveSkyLastFrame = false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool wantsEclipse = TryGetActiveBoss(out MinaTheWitchBoss? boss)
            && !boss.IsPhase2AbyssActive
            && !boss.IsPhase3TransitionActive
            && !boss.IsPhase3VoidActive
            && !boss.IsPhase3DesperateActive
            && (boss.IsVioletEclipseSkyActive || boss.RubySkyRevealed);
        float target = wantsEclipse ? 1f : 0f;
        _eclipseFade = MathHelper.Lerp(_eclipseFade, target, target > _eclipseFade ? 0.08f : 0.045f);
        if (_eclipseFade < 0.004f)
            _eclipseFade = 0f;
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        bool hasBoss = TryGetActiveBoss(out var boss);
        bool palmBackdropLit = hasBoss && boss!.PalmStarFlare > 0f;
        if (_palmBackdropLit != palmBackdropLit)
        {
            _palmBackdropLit = palmBackdropLit;
            if (Lighting.UsingNewLighting) Main.renderNow = true;
        }

        bool liveSky = hasBoss && (
            (boss!.StarsOpen && Lighting.UsingNewLighting) ||
            boss.VoidSkyActive ||
            (boss.IvorySkyActive && Lighting.UsingNewLighting) ||
            (boss.IsPhase2RushActive && Lighting.UsingNewLighting) ||
            (boss.IsPhase2AbyssActive && Lighting.UsingNewLighting) ||
            (boss.IsPhase3TransitionActive && Lighting.UsingNewLighting) ||
            (boss.IsPhase3VoidActive && Lighting.UsingNewLighting) ||
            (boss.IsPhase3DesperateActive && Lighting.UsingNewLighting)
        );
        if (liveSky || _liveSkyLastFrame)
            Main.renderNow = true;
        _liveSkyLastFrame = liveSky;

        Vector2 targetCenter = Vector2.Zero;
        bool clampPlayerOnScreen = false;
        float followLerp = 1f;
        bool hasLock = hasBoss && boss!.TryGetCameraFocusLock(out targetCenter, out clampPlayerOnScreen, out followLerp);

        if (hasLock)
        {
            if (!_hasLockedCenter || followLerp >= 0.99f)
                _lockedCenter = targetCenter;
            else
                _lockedCenter = Vector2.Lerp(_lockedCenter, targetCenter, followLerp);
            _hasLockedCenter = true;
        }

        _cameraLockBlend = hasLock
            ? Math.Min(1f, _cameraLockBlend + 0.16f)
            : Math.Max(0f, _cameraLockBlend - 0.08f);

        if (_cameraLockBlend <= 0.001f)
        {
            _hasLockedCenter = false;
            return;
        }

        Vector2 finalCenter = _lockedCenter;

        if (clampPlayerOnScreen && Main.LocalPlayer is { active: true } lp)
        {
            float effZoom = Math.Max(0.45f, Main.GameZoomTarget * _cameraZoom);
            float halfVisW = (Main.screenWidth * 0.5f) / effZoom;
            float halfVisH = (Main.screenHeight * 0.5f) / effZoom;
            float marginX = Math.Min(165f, halfVisW * 0.30f);
            float marginY = Math.Min(130f, halfVisH * 0.30f);
            float maxDx = Math.Max(0f, halfVisW - marginX);
            float maxDy = Math.Max(0f, halfVisH - marginY);

            finalCenter.X = Math.Clamp(finalCenter.X, lp.Center.X - maxDx, lp.Center.X + maxDx);
            finalCenter.Y = Math.Clamp(finalCenter.Y, lp.Center.Y - maxDy, lp.Center.Y + maxDy);
        }

        Vector2 desiredTopLeft = finalCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = _cameraLockBlend >= 0.99f
            ? desiredTopLeft
            : Vector2.Lerp(Main.screenPosition, desiredTopLeft, _cameraLockBlend);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        float desiredZoom = 1f;
        float rate = 0.14f;
        if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.TryGetDesiredZoom(out float z, out float r))
        {
            desiredZoom = z;
            rate = r;
        }

        _cameraZoom = MathHelper.Lerp(_cameraZoom, desiredZoom, rate);
        if (MathF.Abs(_cameraZoom - 1f) < 0.002f && MathF.Abs(desiredZoom - 1f) < 0.001f)
            _cameraZoom = 1f;

        if (MathF.Abs(_cameraZoom - 1f) > 0.001f)
            transform.Zoom *= _cameraZoom;
    }

    private static Texture2D? _rubyRay;

    internal static Texture2D RubyRay()
    {
        if (_rubyRay != null && !_rubyRay.IsDisposed) return _rubyRay;
        const int width = 1536, height = 128;
        var data = new Color[width * height];
        for (int x = 0; x < width; x++)
        {
            float u = x / (width - 1f);
            float envelope = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, u * 38f)) * (1f - u) * (1f - u);
            for (int y = 0; y < height; y++)
            {
                float v = (2f * y / (height - 1f) - 1f) / (0.28f + 0.72f * u);
                float soft = Math.Max(0f, 1f - v * v);
                data[x + y * width] = Color.White * (envelope * soft * soft * soft);
            }
        }
        _rubyRay = new Texture2D(Main.instance.GraphicsDevice, width, height);
        _rubyRay.SetData(data);
        return _rubyRay;
    }

    private Texture2D? _rubyInk;
    private Texture2D RubyInk() => _rubyInk is { IsDisposed: false } ? _rubyInk
        : _rubyInk = EffectDrawing.CreateMinaRubyInk(Main.instance.GraphicsDevice);

    private Texture2D? _irisDisc;
    private Texture2D IrisDisc()
    {
        if (_irisDisc != null && !_irisDisc.IsDisposed) return _irisDisc;
        const int side = 1024;
        var pixels = new Color[side * side];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float radius = new Vector2(x - 511.5f, y - 511.5f).Length() / 512f;
                float edge = Math.Clamp((1f - radius) * 30f, 0f, 1f);
                pixels[x + y * side] = Color.Black * MathHelper.SmoothStep(0f, 1f, edge);
            }
        _irisDisc = new Texture2D(Main.instance.GraphicsDevice, side, side);
        _irisDisc.SetData(pixels);
        return _irisDisc;
    }

    private static bool BlackSky => TryGetActiveBoss(out var boss) && boss.StarsOpen;
    private static bool VoidSky => TryGetActiveBoss(out var boss) && boss.VoidSkyActive;
    private static bool IvorySky => TryGetActiveBoss(out var boss) && boss.IvorySkyActive;

    internal bool TryGetRecallBlur(out Vector2 origin, out float strength)
    {
        origin = Vector2.Zero;
        strength = 0f;
        if (FindRefuge() is not { RecallBlur: > 0f } ward) return false;
        origin = ward.Core;
        strength = ward.RecallBlur;
        return true;
    }

    private static void DrawIvorySky(SpriteBatch sb, MinaAmuletWardOrbProjectile? ward)
    {
        if (ward is null) return;
        float presence = ward.WhiteSkyPresence;
        if (presence <= 0.005f) return;

        Viewport viewport = Main.instance.GraphicsDevice.Viewport;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (new Vector2(viewport.Width, viewport.Height) - size) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 center = Vector2.Transform(ward.Core - Main.screenPosition, view) + pad;

        if (!EffectDrawing.DrawMinaIvorySanctumSky(sb, viewport, size, center, presence, ward.WhiteGatherProgress))
        {
            Vector2 edge = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, view) + pad;
            float radius = (new Vector2(viewport.Width, viewport.Height) + new Vector2(Math.Abs(center.X), Math.Abs(center.Y))).Length() + 150f;
            if (!EffectDrawing.DrawMinaDeepSky(sb, center, radius, viewport, size, edge, 0.05f, ivory: true, opacity: presence))
                EffectDrawing.DrawMinaIvoryHorizonBackdrop(sb, presence);
        }

        Matrix worldToViewport = view * Matrix.CreateTranslation(pad.X, pad.Y, 0f);
        ward.DrawWhiteBackgroundLayer(sb, worldToViewport);
    }

    private static void DrawPhase2AbyssSky(SpriteBatch sb, MinaTheWitchBoss mina)
    {
        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        mina.DrawPhase2AbyssBackgroundLayer(sb, vp.Width, vp.Height);
    }

    private static void DrawPhase3TransitionSky(SpriteBatch sb, MinaTheWitchBoss mina)
    {
        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        mina.DrawPhase3TransitionBackgroundLayer(sb, vp.Width, vp.Height);
    }

    private static void DrawPhase3VoidSky(SpriteBatch sb, MinaTheWitchBoss mina)
    {
        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        mina.DrawPhase3VoidBackgroundLayer(sb, vp.Width, vp.Height);
    }

    private static void DrawPhase3DesperateSky(SpriteBatch sb, MinaTheWitchBoss mina)
    {
        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        mina.DrawPhase3DesperateBackgroundLayer(sb, vp.Width, vp.Height);
    }

    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (!TryGetActiveBoss(out var mina))
        {
            DrawEclipse();
            return;
        }
        if (mina.IsPhase3TransitionActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawPhase3TransitionSky(sb, mina);
            return;
        }
        if (mina.IsPhase3VoidActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawPhase3VoidSky(sb, mina);
            return;
        }
        if (mina.IsPhase3DesperateActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawPhase3DesperateSky(sb, mina);
            return;
        }
        if (mina.IsPhase2RushActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawOverdriveSky(sb, mina);
            return;
        }
        if (mina.IsPhase2AbyssActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawPhase2AbyssSky(sb, mina);
            return;
        }
        if (mina.IvorySkyActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawIvorySky(sb, mina.WhiteWard);
            return;
        }
        if (mina.StarsOpen)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawRubySky(sb, mina.RubyWard);
        }
        else if (mina.VoidSkyActive)
            DrawEclipse();
        else
            DrawEclipse();

        EffectDrawing.DrawMinaConstellationBackdrop(sb, mina.RubyWard?.BackgroundStars ?? 0f, mina.PalmStarFlare * 0.20f);

        void DrawEclipse()
        {
            if (_eclipseFade > 0.01f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
                EffectDrawing.DrawMinaVioletEclipseBackdrop(sb, _eclipseFade);
        }
    }

    private void DrawLegacyRubyBackground(On_OverlayManager.orig_Draw orig, OverlayManager self, SpriteBatch sb,
        RenderLayers layer, bool beginSpriteBatch)
    {
        if (!beginSpriteBatch && layer == RenderLayers.Background && ReferenceEquals(self, Overlays.Scene) &&
            !Lighting.UsingNewLighting && TryGetActiveBoss(out var mina) &&
            (mina.IsPhase3TransitionActive || mina.IsPhase3VoidActive || mina.IsPhase3DesperateActive || mina.IsPhase2RushActive || mina.IsPhase2AbyssActive || mina.IvorySkyActive || mina.StarsOpen))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            if (mina.IsPhase3TransitionActive)
                DrawPhase3TransitionSky(sb, mina);
            else if (mina.IsPhase3VoidActive)
                DrawPhase3VoidSky(sb, mina);
            else if (mina.IsPhase3DesperateActive)
                DrawPhase3DesperateSky(sb, mina);
            else if (mina.IsPhase2RushActive)
                DrawOverdriveSky(sb, mina);
            else if (mina.IsPhase2AbyssActive)
                DrawPhase2AbyssSky(sb, mina);
            else if (mina.IvorySkyActive)
                DrawIvorySky(sb, mina.WhiteWard);
            else if (mina.StarsOpen)
            {
                DrawRubySky(sb, mina.RubyWard);
                EffectDrawing.DrawMinaConstellationBackdrop(sb, mina.RubyWard?.BackgroundStars ?? 0f, mina.PalmStarFlare * 0.20f);
            }
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
        orig(self, sb, layer, beginSpriteBatch);
    }

    private static void DrawOverdriveSky(SpriteBatch sb, MinaTheWitchBoss mina)
    {
        Viewport viewport = Main.instance.GraphicsDevice.Viewport;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (new Vector2(viewport.Width, viewport.Height) - size) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        Player lp = Main.LocalPlayer;
        Vector2 centerPx = lp is { active: true }
            ? Vector2.Transform(lp.Center - Main.screenPosition, view) + pad
            : new Vector2(viewport.Width * 0.5f, viewport.Height * 0.5f);

        bool locked = false;
        int sector = lp is { active: true }
            ? mina.GetActivePhase2DisplaySector(lp.Center, out locked)
            : 0;
        float sectorAngle = MinaTheWitchBoss.SectorCenterAngle(Math.Max(0, sector));
        float sectorIntensity = mina.PalmWarningTicks > 0
            ? MathHelper.Lerp(0.72f, 1.0f, mina.PalmWarningProgress)
            : (locked ? 0.78f : 0.42f);

        EffectDrawing.DrawMinaOverdriveBackdrop(
            sb: sb,
            centerViewportPx: centerPx,
            driveProgress: mina.Phase2DriveProgress,
            opacity: mina.Phase2CompassAlpha,
            activeSectorAngle: sectorAngle,
            sectorIntensity: sectorIntensity,
            dashSurge: mina.Phase2DashSurge,
            parryFlash: mina.Phase2ParryFlash,
            viewportWidth: viewport.Width,
            viewportHeight: viewport.Height
        );
    }

    private void DrawRubySky(SpriteBatch sb, MinaAmuletWardOrbProjectile? ward)
    {
        var viewport = Main.instance.GraphicsDevice.Viewport;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 padding = (new Vector2(viewport.Width, viewport.Height) - size) * 0.5f;

        if (ward is null)
        {
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(-Main.screenWidth, -Main.screenHeight,
                3 * Main.screenWidth, 3 * Main.screenHeight), Color.Black);
            return;
        }

        if (ward.Iris > 0f)
        {
            EffectDrawing.DrawMinaVioletEclipseBackdrop(sb, 1f);
            EffectDrawing.DrawMinaVioletStarfield(sb, Matrix.Identity, 1f, beginEndBatch: false);
            if (ward.Iris >= 1f) return;
        }

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 screenP = Vector2.Transform(ward.Core - Main.screenPosition, view);
        float far = new Vector2(Math.Max(Math.Abs(screenP.X), Math.Abs(size.X - screenP.X)),
            Math.Max(Math.Abs(screenP.Y), Math.Abs(size.Y - screenP.Y))).Length();
        Vector2 p = screenP + padding;
        float radius = ward.SpaceRadius(far);

        Vector2 playerPixel = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, view) + padding;
        float stretch = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes ? 0f : ward.DeepSkyStretch;
        if (EffectDrawing.DrawMinaDeepSky(sb, p, radius, viewport, size, playerPixel, stretch))
            return;

        if (ward.Iris > 0f)
        {
            var ink = RubyInk();
            sb.Draw(ink, p, null, Color.White, 0.19f * ward.Iris * ward.Iris, ink.Size() * 0.5f,
                ward.IrisRadius(far) * 2f / (ink.Width * EffectDrawing.MinaRubyInkNominalRadius), SpriteEffects.None, 0f);
        }
        else
        {
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(-Main.screenWidth, -Main.screenHeight,
                3 * Main.screenWidth, 3 * Main.screenHeight), Color.Black);
        }
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (!BlackSky && !VoidSky && !IvorySky && !IsPhase2RushActive && !IsPhase2AbyssActive && !IsPhase3TransitionActive && !IsPhase3VoidActive && !IsPhase3DesperateActive &&
            _eclipseFade > 0.03f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
        {
            EffectDrawing.DrawMinaVioletStarfield(sb, screenOffset, _eclipseFade);
        }

        MinaAmuletWardOrbProjectile? refuge = FindRefuge();
        MinaAmuletWardOrbProjectile? blackSpectacle = null;
        MinaAmuletWardOrbProjectile? whiteSpectacle = null;
        MinaTheWitchBoss? overdriveBoss = null;
        MinaTheWitchBoss? abyssBoss = null;
        MinaTheWitchBoss? phase3TransBoss = null;
        MinaTheWitchBoss? phase3VoidBoss = null;
        MinaTheWitchBoss? phase3DespBoss = null;

        if (TryGetActiveBoss(out var activeMina))
        {
            if (activeMina.BlackWard is { BlackSpectacleVisible: true } bw) blackSpectacle = bw;
            if (activeMina.WhiteWard is { WhiteSpectacleVisible: true } ww) whiteSpectacle = ww;
            if (activeMina.IsPhase2RushActive || activeMina.IsPhase2Staggered) overdriveBoss = activeMina;
            if (activeMina.IsPhase2AbyssActive) abyssBoss = activeMina;
            if (activeMina.IsPhase3TransitionActive) phase3TransBoss = activeMina;
            if (activeMina.IsPhase3VoidActive) phase3VoidBoss = activeMina;
            if (activeMina.IsPhase3DesperateActive) phase3DespBoss = activeMina;
        }

        bool drawingColored = IsDrawingColored;
        if (!drawingColored && refuge is null && blackSpectacle is null && whiteSpectacle is null &&
            overdriveBoss is null && abyssBoss is null && phase3TransBoss is null && phase3VoidBoss is null && phase3DespBoss is null &&
            !MinaCommittedPalmPlayer.LocalEvadeCueActive && !MinaArenaPlayer.LocalEvadeVisible)
            return;

        _lastColoredFrame = Main.GameUpdateCount;

        Span<DeferredEntry> entries = stackalloc DeferredEntry[128];
        int count = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (drawingColored && p.active && p.ModProjectile is IMinaDeferredColoredVisual visual && count < entries.Length)
            {
                DeferredEntry e = new(visual.ColoredDrawOrder, i);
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

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            targetTransform
        );

        overdriveBoss?.DrawPhase2OverdriveArena(sb, targetTransform);

        int split = 0;
        while (split < count && entries[split].Order < 10)
        {
            if (Main.projectile[entries[split].ProjIndex].ModProjectile is IMinaDeferredColoredVisual bg)
                bg.DrawColoredPass(sb, targetTransform);
            split++;
        }

        for (int i = split; i < count; i++)
        {
            if (Main.projectile[entries[i].ProjIndex].ModProjectile is IMinaDeferredColoredVisual fg)
                fg.DrawColoredPass(sb, targetTransform);
        }

        refuge?.DrawRefugeSpectacle(sb, targetTransform, AccentStretch(refuge) > 0f);
        blackSpectacle?.DrawBlackSpectacle(sb, targetTransform, canvasWidth, canvasHeight, _voidAbyssActive);
        whiteSpectacle?.DrawWhiteSpectacle(sb, targetTransform);

        if (abyssBoss is not null)
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            abyssBoss.DrawPhase2AbyssForegroundLayer(sb, canvasWidth, canvasHeight);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        if (phase3TransBoss is not null)
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            phase3TransBoss.DrawPhase3TransitionForegroundLayer(sb, canvasWidth, canvasHeight);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        if (phase3VoidBoss is not null)
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            phase3VoidBoss.DrawPhase3VoidForegroundLayer(sb, canvasWidth, canvasHeight);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        if (phase3DespBoss is not null)
        {
            // 1. World-space 1-в-1 порталы запуска рывка игрока + полные PalmHit ThroughPierce-взрывы!
            phase3DespBoss.DrawPhase3DesperateWorldVfxLayer(sb, targetTransform);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            // 2. Canvas-space сапфировый компас, росчерки и счётчик `N / 5`
            phase3DespBoss.DrawPhase3DesperateForegroundLayer(sb, canvasWidth, canvasHeight);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        MinaCommittedPalmPlayer.DrawLocalEvadeCue(sb, targetTransform);
        MinaArenaPlayer.DrawLocalIvoryEvade(sb, targetTransform);

        if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.TryGetSubliminalAxiomText(out string flashText))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.Black * 0.92f);

            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 textSize = font.MeasureString(flashText);
            float scale = Math.Clamp(Main.screenWidth / 980f, 1.25f, 2.2f);
            Vector2 center = new(canvasWidth * 0.5f, canvasHeight * 0.5f);
            sb.DrawString(font, flashText, center, new Color(255, 224, 128), 0f, textSize * 0.5f, scale, SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        sb.End();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        // Самый верхний слой — ПОВЕРХ всего HUD, сердечек, хотбара, боссбара и курсора!
        layers.Add(new LegacyGameInterfaceLayer(
            "helluvia01: MinaDesperateOverHud",
            delegate
            {
                if (TryGetPhase3DesperateBoss(out var boss))
                    boss.DrawPhase3DesperateOverHudLayer(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }
}

public sealed class MinaFlightBuffPlayer : ModPlayer
{
    public override void PreUpdateMovement()
    {
        if (MinaScenePass.IsBossFightActive)
        {
            if (Player.wingTimeMax > 0)
                Player.wingTime = Player.wingTimeMax;
            if (Player.rocketTimeMax > 0)
                Player.rocketTime = Player.rocketTimeMax;
        }
    }
}

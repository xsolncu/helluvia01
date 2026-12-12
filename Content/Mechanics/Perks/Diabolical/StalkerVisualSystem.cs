#nullable enable
using System;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Graphics;

public sealed class StalkerVisualSystem : ModSystem, ICinematicScenePass
{
    private const string IdleSpritePath = "helluvia01/Content/Assets/PerkEffects/PaleArbiter";
    private const string AttackSpritePath = "helluvia01/Content/Assets/PerkEffects/PaleArbiter_Attack";
    private const string ScytheSpritePath = "helluvia01/Content/Assets/PerkEffects/PaleArbiter_Scythe";

    private readonly EffectDrawing.AfterimageBuffer _afterimages = new(10);
    private Texture2D? _proceduralArbiterTex;
    private int _trackedPlayerIndex = -1;

    public int Priority => 35;

    public bool IsActive
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            Player lp = Main.LocalPlayer;
            if (lp == null || !lp.active || lp.dead)
                return false;

            StalkerPlayer sp = lp.GetModPlayer<StalkerPlayer>();
            return sp.HasStalkerPerk && (sp.ManifestAlpha > 0.01f || sp.Marks > 0);
        }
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

        _afterimages.Clear();

        if (_proceduralArbiterTex != null)
        {
            Texture2D tex = _proceduralArbiterTex;
            _proceduralArbiterTex = null;
            Main.QueueMainThreadAction(() =>
            {
                if (!tex.IsDisposed)
                    tex.Dispose();
            });
        }
    }

    public override void OnWorldUnload()
    {
        _afterimages.Clear();
        _trackedPlayerIndex = -1;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
        {
            _afterimages.Clear();
            return;
        }

        if (_trackedPlayerIndex != lp.whoAmI)
        {
            _trackedPlayerIndex = lp.whoAmI;
            _afterimages.Clear();
        }

        StalkerPlayer sp = lp.GetModPlayer<StalkerPlayer>();
        if (!sp.HasStalkerPerk || sp.ManifestAlpha <= 0.05f)
        {
            if (sp.ManifestAlpha <= 0.01f)
                _afterimages.Clear();
            return;
        }

        Texture2D avatarTex = GetArbiterTexture(sp);
        float bodyScale = StalkerPerk.DefaultVisualProfile.TargetBodyHeightPx / Math.Max(1f, avatarTex.Height);
        float tilt = MathHelper.Clamp(sp.ArbiterVelocity.X * 0.032f, -0.22f, 0.22f);
        SpriteEffects fx = sp.ArbiterFacing < 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        _afterimages.Record(
            worldPos: sp.ArbiterWorldPos,
            rotation: tilt,
            scale: new Vector2(bodyScale),
            effects: fx,
            minIntervalSeconds: 0.035f
        );
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        StalkerPlayer sp = lp.GetModPlayer<StalkerPlayer>();
        if (!sp.HasStalkerPerk || sp.ManifestAlpha <= 0.01f)
            return;

        StalkerProfile profile = StalkerPerk.DefaultProfile;
        StalkerVisualProfile visual = StalkerPerk.DefaultVisualProfile;
        SpriteBatch sb = Main.spriteBatch;
        Texture2D avatarTex = GetArbiterTexture(sp);
        Texture2D? scytheTex = GetScytheTexture();
        float bodyScale = visual.TargetBodyHeightPx / Math.Max(1f, avatarTex.Height);
        Vector2 screenCenter = sp.ArbiterWorldPos - Main.screenPosition;
        Vector2 origin = avatarTex.Size() * 0.5f;
        float time = Main.GlobalTimeWrappedHourly;

        float tilt = MathHelper.Clamp(sp.ArbiterVelocity.X * 0.032f, -0.22f, 0.22f);
        SpriteEffects fx = sp.ArbiterFacing < 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        Color abyssDark = new(8, 1, 3);
        Color crimsonRim = new(235, 22, 52);
        Color hotCore = new(255, 215, 222);

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // 1. Локальный гравитационный провал пространства и тень строго под entity
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 underCenter = screenCenter + visual.EffectiveWarpOffset;
        float sinkPulse = 1f + 0.06f * MathF.Sin(time * 5.2f);
        if (visual.ShadowSinkOpacity > 0.01f)
        {
            sb.Draw(
                bloom,
                underCenter,
                null,
                EffectDrawing.Surface(new Color(4, 0, 2), visual.ShadowSinkOpacity * sp.ManifestAlpha),
                0f,
                bloom.Size() * 0.5f,
                new Vector2((visual.ShadowSinkWidthPx * sinkPulse) / bloom.Width, (visual.ShadowSinkHeightPx * sinkPulse) / bloom.Height),
                SpriteEffects.None,
                0f
            );
        }

        sb.Draw(
            bloom,
            screenCenter,
            null,
            EffectDrawing.Emission(crimsonRim, 0.24f * sp.ManifestAlpha),
            0f,
            bloom.Size() * 0.5f,
            (avatarTex.Width * bodyScale * 1.35f) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        // 2. Спрайтовый MotionBlur шлейф вдоль движения entity
        Vector2 velOffset = sp.ArbiterVelocity * 1.45f;
        if (visual.MotionBlurOpacity > 0.01f && visual.MotionBlurTaps > 0 && velOffset.LengthSquared() > 0.25f)
        {
            EffectDrawing.DrawSpriteMotionBlurTrail(
                sb: sb,
                texture: avatarTex,
                screenPos: screenCenter,
                velocityOffset: velOffset,
                rotation: tilt,
                angularDelta: tilt * 0.15f,
                origin: origin,
                scale: bodyScale,
                glowColor: crimsonRim,
                opacity: visual.MotionBlurOpacity * sp.ManifestAlpha,
                taps: visual.MotionBlurTaps,
                effects: fx
            );
        }

        // 3. Основной спрайт entity с шейдером ErosionDissolve
        float ambientEdgeErosion = visual.AmbientErosion + 0.022f * MathF.Sin(time * 4.5f);
        float dissolveProgress = MathHelper.Clamp((1f - sp.ManifestAlpha) + ambientEdgeErosion, 0f, 1f);
        Color bodyTint = Color.Lerp(Color.White, new Color(255, 165, 180), sp.HitFlash * 0.55f) * sp.ManifestAlpha;

        EffectDrawing.DrawErosionDissolve(
            texture: avatarTex,
            screenPos: screenCenter,
            sourceRect: null,
            baseTint: bodyTint,
            rotation: tilt,
            origin: origin,
            scale: new Vector2(bodyScale),
            dissolveProgress: dissolveProgress,
            edgeColor: crimsonRim,
            coreColor: hotCore,
            edgeWidth: 0.11f,
            noiseScale: 16f,
            seed: 3.7f,
            effects: fx
        );

        // 4. Аккреционная воронка в открытой грудной клетке
        if (visual.ChestVortexDiameterPx > 1f)
        {
            EffectDrawing.DrawAccretionVortex(
                worldCenter: sp.ArbiterWorldPos + new Vector2(0f, -6f),
                diameterPx: visual.ChestVortexDiameterPx * sp.ManifestAlpha,
                intensity: 0.95f * sp.ManifestAlpha,
                suctionSpeed: 2.3f,
                darkColor: new Color(4, 0, 2),
                primaryColor: crimsonRim,
                coreColor: hotCore
            );
        }

        // 5. Материализация тёмной косы на замахе (Windup) — точный размер по ScytheLengthPx
        Vector2 sleeveGripWorld = sp.ScytheGripWorldPos;
        if (sp.State == StalkerPlayer.ArbiterState.Windup && scytheTex != null)
        {
            float windupT = sp.WindupProgress;
            float readyAngle = sp.AimAngle - sp.SwingDirection * MathHelper.Lerp(1.15f, 1.95f, windupT);
            DrawScytheSprite(
                sb: sb,
                scytheTex: scytheTex,
                gripScreenPos: sleeveGripWorld - Main.screenPosition,
                bladeAngle: readyAngle,
                handedness: sp.ArbiterFacing,
                targetLengthPx: profile.ScytheLengthPx,
                dissolveProgress: MathHelper.Clamp(1f - windupT * 1.15f, 0.04f, 0.98f),
                opacity: 1f,
                crimsonRim: crimsonRim,
                hotCore: hotCore
            );
        }

        // 6. Удар тёмной косой (Swinging): шейдерный шлейф радиусом ScytheLengthPx + сама коса точного размера
        if (sp.State == StalkerPlayer.ArbiterState.Swinging)
        {
            float swingAlpha = MathF.Sin(sp.SwingProgress * MathHelper.Pi);
            EffectDrawing.DrawShadowMeleeSlash(
                sb: sb,
                weaponTex: null, // Спрайт косы рисуем сами ниже без 0.65x минимального клампа
                itemType: 0,
                stroke: -1,
                handedness: sp.ArbiterFacing,
                twinWorldPos: sleeveGripWorld,
                aimRotation: sp.AimAngle,
                swingProgress: sp.SwingProgress,
                swingDirection: sp.SwingDirection,
                reachPx: profile.ScytheLengthPx,
                darkColor: abyssDark,
                crimsonColor: new Color(245, 32, 62)
            );

            if (scytheTex != null && swingAlpha > 0.02f)
            {
                DrawScytheSprite(
                    sb: sb,
                    scytheTex: scytheTex,
                    gripScreenPos: sleeveGripWorld - Main.screenPosition,
                    bladeAngle: sp.CurrentScytheAngle,
                    handedness: sp.ArbiterFacing,
                    targetLengthPx: profile.ScytheLengthPx,
                    dissolveProgress: 0.04f,
                    opacity: swingAlpha,
                    crimsonRim: crimsonRim,
                    hotCore: hotCore
                );
            }
        }

        sb.End();
    }

    private static void DrawScytheSprite(
        SpriteBatch sb,
        Texture2D scytheTex,
        Vector2 gripScreenPos,
        float bladeAngle,
        float handedness,
        float targetLengthPx,
        float dissolveProgress,
        float opacity,
        Color crimsonRim,
        Color hotCore)
    {
        bool flip = handedness < 0f;
        Vector2 origin = new(0f, flip ? 0f : scytheTex.Height);
        float rot = bladeAngle + (flip ? -MathHelper.PiOver4 : MathHelper.PiOver4);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        // Диагональ текстуры от рукояти до острия строго приводится к targetLengthPx (например, 128px)
        float texDiagonal = Math.Max(16f, scytheTex.Size().Length());
        float scale = targetLengthPx / texDiagonal;

        EffectDrawing.DrawErosionDissolve(
            texture: scytheTex,
            screenPos: gripScreenPos,
            sourceRect: null,
            baseTint: Color.White * opacity,
            rotation: rot,
            origin: origin,
            scale: new Vector2(scale),
            dissolveProgress: dissolveProgress,
            edgeColor: crimsonRim,
            coreColor: hotCore,
            edgeWidth: 0.14f,
            noiseScale: 14f,
            seed: 7.2f,
            effects: fx
        );
    }

    public void DrawColoredOverWorld(
        SpriteBatch sb,
        Matrix targetTransform,
        Matrix screenOffset,
        int canvasWidth,
        int canvasHeight)
    {
        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        StalkerPlayer sp = lp.GetModPlayer<StalkerPlayer>();
        if (!sp.HasStalkerPerk)
            return;

        StalkerVisualProfile visual = StalkerPerk.DefaultVisualProfile;
        float time = Main.GlobalTimeWrappedHourly;
        Color abyssDark = new(10, 1, 4);
        Color crimsonGlow = new(240, 24, 56);
        Color hotCore = new(255, 215, 222);

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            targetTransform
        );

        if (sp.ManifestAlpha > 0.01f)
        {
            Texture2D avatarTex = GetArbiterTexture(sp);
            Vector2 arbiterScreen = sp.ArbiterWorldPos - Main.screenPosition;
            Vector2 playerScreen = lp.MountedCenter - Main.screenPosition;

            _afterimages.Draw(
                sb: sb,
                texture: avatarTex,
                origin: avatarTex.Size() * 0.5f,
                darkColor: abyssDark,
                primaryColor: crimsonGlow,
                coreColor: hotCore,
                maxAgeSeconds: 0.26f,
                opacity: 0.65f * sp.ManifestAlpha,
                chromaSpreadPx: 3.5f
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: arbiterScreen + new Vector2(0f, -6f),
                time: time,
                armCount: 4,
                outerRadiusPx: (visual.ChestVortexDiameterPx * 0.52f) * sp.ManifestAlpha,
                innerRadiusPx: 3f,
                twistRadians: 2.3f,
                maxThicknessPx: 3.6f,
                darkColor: abyssDark,
                glowColor: crimsonGlow,
                coreColor: hotCore,
                opacity: 0.85f * sp.ManifestAlpha
            );

            if (visual.TetherMaxOpacity > 0.01f)
            {
                float dist = Vector2.Distance(sp.ArbiterWorldPos, lp.MountedCenter);
                float proximity = 1f - MathHelper.Clamp((dist - 100f) / 480f, 0f, 1f);
                float tetherOpacity = Math.Min(visual.TetherMaxOpacity, (0.12f + 0.18f * proximity + sp.WindupProgress * 0.16f)) * sp.ManifestAlpha;

                EffectDrawing.DrawVoidSlackTether(
                    sb: sb,
                    startScreen: arbiterScreen + new Vector2(0f, -6f),
                    endScreen: playerScreen,
                    time: time,
                    opacity: tetherOpacity,
                    darkColor: abyssDark,
                    crimsonColor: crimsonGlow,
                    sagPx: 26f
                );
            }

            if (sp.State == StalkerPlayer.ArbiterState.Windup)
            {
                Vector2 sleeveTip = sp.ScytheGripWorldPos - Main.screenPosition;
                EffectDrawing.DrawBlackCrimsonStar(
                    sb: sb,
                    screenCenter: sleeveTip,
                    rotation: sp.AimAngle + time * 6f,
                    mainLengthPx: 34f * sp.WindupProgress,
                    crossLengthPx: 20f * sp.WindupProgress,
                    thicknessPx: 4.2f * sp.WindupProgress,
                    intensity: sp.WindupProgress,
                    outerGlowColor: crimsonGlow,
                    rimColor: hotCore
                );
            }
        }

        if (sp.Marks > 0 && sp.Marks < StalkerPerk.DefaultProfile.LethalMarkCount)
        {
            DrawPlayerMarkPentagram(sb, lp.MountedCenter - Main.screenPosition, sp.Marks, time);
            DrawOverheadRomanNumeral(sb, lp.Top - Main.screenPosition + new Vector2(0f, -24f), sp.Marks, time);
        }

        sb.End();
    }

    private static void DrawPlayerMarkPentagram(SpriteBatch sb, Vector2 playerScreenCenter, int marks, float time)
    {
        int visibleChords = Math.Clamp(marks, 1, 4);
        bool isCriticalFourth = visibleChords == 4;

        float heartbeat = isCriticalFourth ? EffectDrawing.EvaluateHeartbeatPulse(time, 1.85f) : 0f;
        float radius = 33f + heartbeat * 3.5f;
        float spin = time * (0.28f + visibleChords * 0.08f);

        Span<Vector2> verts = stackalloc Vector2[5];
        for (int i = 0; i < 5; i++)
        {
            float ang = spin - MathHelper.PiOver2 + i * (MathHelper.TwoPi / 5f);
            verts[i] = playerScreenCenter + ang.ToRotationVector2() * radius;
        }

        ReadOnlySpan<int> order = [0, 2, 4, 1, 3];
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;

        float alpha = 0.44f + visibleChords * 0.07f + heartbeat * 0.18f;
        Color darkCol = new(10, 1, 3);
        Color lineCol = isCriticalFourth ? new Color(255, 42, 72) : new Color(215, 22, 50);
        Color coreCol = isCriticalFourth ? new Color(255, 225, 230) : new Color(255, 130, 148);

        for (int c = 0; c < visibleChords; c++)
        {
            Vector2 a = verts[order[c]];
            Vector2 b = verts[order[c + 1]];

            if (isCriticalFourth)
            {
                float jitter = MathF.Sin(time * 54f + c * 2.3f) * 1.1f;
                a.X += jitter;
                b.Y -= jitter;
            }

            Vector2 diff = b - a;
            float len = diff.Length();
            if (len < 1f)
                continue;

            float rot = diff.ToRotation();
            Vector2 mid = (a + b) * 0.5f;
            float thick = isCriticalFourth ? 2.5f : 2.0f;

            sb.Draw(
                diamond, mid, null,
                EffectDrawing.Surface(darkCol, alpha * 0.90f),
                rot, origin,
                new Vector2((len * 1.08f) / diamond.Width, (thick * 2.1f) / diamond.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                diamond, mid, null,
                EffectDrawing.Emission(lineCol, alpha),
                rot, origin,
                new Vector2((len * 1.04f) / diamond.Width, thick / diamond.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                diamond, mid, null,
                EffectDrawing.Emission(coreCol, alpha * 0.80f),
                rot, origin,
                new Vector2(len / diamond.Width, (thick * 0.36f) / diamond.Height),
                SpriteEffects.None, 0f
            );
        }
    }

    private static void DrawOverheadRomanNumeral(SpriteBatch sb, Vector2 anchorScreenPos, int marks, float time)
    {
        int count = Math.Clamp(marks, 1, 4);
        bool isFourth = count == 4;
        float heartbeat = isFourth ? EffectDrawing.EvaluateHeartbeatPulse(time, 1.85f) : 0f;

        Vector2 pos = anchorScreenPos + new Vector2(
            isFourth ? MathF.Sin(time * 58f) * 1.1f : 0f,
            -heartbeat * 2.5f
        );

        Color darkOutline = new(8, 1, 3);
        Color glowCol = count switch
        {
            1 => new Color(225, 165, 65),
            2 => new Color(240, 82, 48),
            3 => new Color(245, 24, 54),
            _ => new Color(255, 36, 68)
        };
        Color coreCol = isFourth ? Color.White : new Color(255, 215, 210);

        const float h = 13f;
        const float thick = 2.4f;

        if (count <= 3)
        {
            float spacing = 6.5f;
            float startX = -((count - 1) * spacing) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                Vector2 top = pos + new Vector2(startX + i * spacing, -h * 0.5f);
                Vector2 bot = pos + new Vector2(startX + i * spacing, h * 0.5f);
                DrawNumeralStroke(sb, top, bot, thick, darkOutline, glowCol, coreCol);
            }
        }
        else
        {
            Vector2 iTop = pos + new Vector2(-6.5f, -h * 0.5f);
            Vector2 iBot = pos + new Vector2(-6.5f, h * 0.5f);
            DrawNumeralStroke(sb, iTop, iBot, thick, darkOutline, glowCol, coreCol);

            Vector2 vLeftTop = pos + new Vector2(-1.0f, -h * 0.5f);
            Vector2 vApex = pos + new Vector2(3.5f, h * 0.5f);
            Vector2 vRightTop = pos + new Vector2(8.0f, -h * 0.5f);

            DrawNumeralStroke(sb, vLeftTop, vApex, thick, darkOutline, glowCol, coreCol);
            DrawNumeralStroke(sb, vApex, vRightTop, thick, darkOutline, glowCol, coreCol);
        }
    }

    private static void DrawNumeralStroke(
        SpriteBatch sb,
        Vector2 start,
        Vector2 end,
        float thickness,
        Color darkColor,
        Color glowColor,
        Color coreColor)
    {
        Vector2 diff = end - start;
        float len = diff.Length();
        if (len < 0.5f)
            return;

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;
        Vector2 mid = (start + end) * 0.5f;
        float rot = diff.ToRotation();

        sb.Draw(
            diamond, mid, null,
            EffectDrawing.Surface(darkColor, 0.96f),
            rot, origin,
            new Vector2((len * 1.24f) / diamond.Width, (thickness * 2.15f) / diamond.Height),
            SpriteEffects.None, 0f
        );

        sb.Draw(
            diamond, mid, null,
            EffectDrawing.Emission(glowColor, 1.0f),
            rot, origin,
            new Vector2((len * 1.12f) / diamond.Width, (thickness * 1.25f) / diamond.Height),
            SpriteEffects.None, 0f
        );

        sb.Draw(
            diamond, mid, null,
            EffectDrawing.Emission(coreColor, 0.95f),
            rot, origin,
            new Vector2(len / diamond.Width, (thickness * 0.44f) / diamond.Height),
            SpriteEffects.None, 0f
        );
    }

    private Texture2D GetArbiterTexture(StalkerPlayer sp)
    {
        bool isAttacking = sp.State is StalkerPlayer.ArbiterState.Windup or StalkerPlayer.ArbiterState.Swinging;
        if (isAttacking && ModContent.HasAsset(AttackSpritePath))
            return ModContent.Request<Texture2D>(AttackSpritePath, AssetRequestMode.ImmediateLoad).Value;

        if (ModContent.HasAsset(IdleSpritePath))
            return ModContent.Request<Texture2D>(IdleSpritePath, AssetRequestMode.ImmediateLoad).Value;

        if (_proceduralArbiterTex != null && !_proceduralArbiterTex.IsDisposed)
            return _proceduralArbiterTex;

        _proceduralArbiterTex = CreateProceduralArbiterSilhouette(84, 116);
        return _proceduralArbiterTex;
    }

    private static Texture2D? GetScytheTexture()
    {
        if (ModContent.HasAsset(ScytheSpritePath))
            return ModContent.Request<Texture2D>(ScytheSpritePath, AssetRequestMode.ImmediateLoad).Value;

        return null;
    }

    private static Texture2D CreateProceduralArbiterSilhouette(int width, int height)
    {
        Texture2D tex = new(Main.instance.GraphicsDevice, width, height);
        Color[] data = new Color[width * height];
        float halfW = (width - 1) * 0.5f;

        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (x - halfW) / halfW;
                float absX = MathF.Abs(nx);

                float maxHalfW = v < 0.24f
                    ? MathHelper.Lerp(0.06f, 0.44f, MathF.Pow(v / 0.24f, 0.72f))
                    : (v < 0.36f
                        ? MathHelper.Lerp(0.44f, 0.76f, (v - 0.24f) / 0.12f)
                        : MathHelper.Lerp(0.76f, 0.34f, (v - 0.36f) / 0.64f));

                float tatter = 0.06f * MathF.Sin(nx * 18f + v * 9f);
                float bottomCut = 0.92f + 0.08f * MathF.Sin(nx * 25f);

                if (absX > maxHalfW + tatter || v > bottomCut)
                {
                    data[y * width + x] = Color.Transparent;
                    continue;
                }

                float headHole = MathF.Sqrt(MathF.Pow(nx / 0.20f, 2f) + MathF.Pow((v - 0.17f) / 0.075f, 2f));
                float chestHole = MathF.Sqrt(MathF.Pow(nx / 0.24f, 2f) + MathF.Pow((v - 0.44f) / 0.11f, 2f));
                if (headHole < 0.85f || chestHole < 0.82f)
                {
                    data[y * width + x] = Color.Transparent;
                    continue;
                }

                float edgeSoft = MathHelper.Clamp(((maxHalfW + tatter) - absX) / 0.08f, 0f, 1f)
                    * MathHelper.Clamp((bottomCut - v) / 0.06f, 0f, 1f);
                byte a = (byte)Math.Clamp(edgeSoft * 255f, 0f, 255f);
                data[y * width + x] = new Color(a, a, a, a);
            }
        }

        tex.SetData(data);
        return tex;
    }
}
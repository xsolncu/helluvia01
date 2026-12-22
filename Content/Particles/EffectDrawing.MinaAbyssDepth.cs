#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct AbyssDepthLaserSnapshot(
        Vector2 TargetWorld,
        bool IsHorizontal,
        float DepthZ,
        float SpawnDepthZ,
        float PlaneFlash01,
        float Seed,
        byte ColorKind // 0 = Crimson, 1 = Azure, 2 = Ruby-Gold
    );

    public readonly record struct AbyssConstellStarSnapshot(
        Vector2 WorldAtZ1,
        float DepthZ,
        float SpawnDepthZ,
        float PlaneFlash01,
        float Seed,
        byte ColorKind // 0 = Crimson, 1 = Azure, 2 = Gold-White
    );

    public readonly record struct AbyssConstellEdgeSnapshot(
        Vector2 WorldA,
        float DepthZA,
        Vector2 WorldB,
        float DepthZB,
        float MaxSpawnZ,
        float Seed,
        byte ColorKind,
        bool IsLongitudinal = false
    );

    public readonly record struct AbyssWeaveTetherSnapshot(
        Vector2 MinaWorld,
        Vector2 TargetWorld,
        float TargetZ,
        float Progress01,
        float Alpha,
        byte ColorKind,
        bool IsFlipBurst
    );

    public readonly record struct AbyssShootingStarSnapshot(
        Vector2 HeadWorld,
        float DepthZ,
        Vector2 Velocity,
        float Alpha,
        float SizeScale,
        float Seed,
        byte ColorKind, // 0 = Solar Gold-White, 1 = Electric Azure, 2 = Rose-Crimson, 3 = Lavender-White, 4 = Pure Tornado White
        int TrailStartIdx,
        int TrailCount,
        float TornadoCueStrength = 0f,
        float TornadoPassWorldY = 0f
    );

    public readonly record struct AbyssZAmbushSnapshot(
        bool Active,
        byte Stage,            // 1 = Vanish, 2 = BallisticCross, 3 = ClassicDash, 4 = CrossFlash, 5 = CrossDash, 6 = Recover
        float DepthZ,
        Vector2 CrossWorld,
        Vector2 VanishWorld,
        float VanishFlash01,
        float WhiteFlash01,    // 0 = deep crimson cross, 1 = blinding pure WHITE "DASH NOW!" flash
        float CrossSpinAngle,
        bool WasParried,
        float SpawnFlash01 = 0f,
        float CrossCharge01 = 0f,
        float CrossAimAngle = 0f
    );

    public readonly record struct AbyssRhythmBreakSnapshot(
        Vector2 BossWorld,
        int Charges,
        int MaxCharges,
        float Stagger01,
        float Pulse01,
        bool Active
    );

    public readonly record struct AbyssCorridorLayerSnapshot(
        Vector2 CenterWorld,
        float AngleRad,
        float HalfGapPx,
        float DepthZ,
        float SpawnDepthZ,
        float PlaneFlash01,
        float Seed,
        byte ColorKind // 0 = Pure White Corridor, 1 = Bright White Angle-Shift Lead, 2 = Blazing White 90deg Flip Lead
    );

    public readonly record struct AbyssMinaStarFormSnapshot(
        bool Active,
        Vector2 PositionWorld,
        Vector2 Velocity,
        float Intensity,
        int TrailCount
    );

    private readonly struct Phase2StarNode
    {
        public readonly Vector2 NormPos;
        public readonly float Phase;
        public readonly float TwinkleSpeed;
        public readonly float SizeScale;
        public readonly byte ColorKind; // 0 = Red, 1 = White, 2 = Azure
        public readonly int ParentIdx;

        public Phase2StarNode(Vector2 normPos, float phase, float twinkleSpeed, float sizeScale, byte colorKind, int parentIdx)
        {
            NormPos = normPos;
            Phase = phase;
            TwinkleSpeed = twinkleSpeed;
            SizeScale = sizeScale;
            ColorKind = colorKind;
            ParentIdx = parentIdx;
        }
    }

    private readonly struct Phase2GlyphNode
    {
        public readonly Vector2 NormPos;
        public readonly float Phase;
        public readonly float Scale;
        public readonly byte BaseGlyph;
        public readonly byte ColorKind;

        public Phase2GlyphNode(Vector2 normPos, float phase, float scale, byte baseGlyph, byte colorKind)
        {
            NormPos = normPos;
            Phase = phase;
            Scale = scale;
            BaseGlyph = baseGlyph;
            ColorKind = colorKind;
        }
    }

    private const int Phase2ConstellationLayerCount = 8;
    private const int Phase2StarsPerLayer = 44;
    private const int Phase2GlyphLayerCount = 4;
    private const int Phase2GlyphsPerLayer = 28;

    internal const float Phase2AbyssZMin = 0.28f;
    internal const float Phase2AbyssZMax = 3.88f;
    internal const float Phase2AbyssZSpan = Phase2AbyssZMax - Phase2AbyssZMin; // 3.60
    private const float Phase2BgFgSplitZ = 1.05f;
    private const float Phase2NearClipZ = 0.22f;

    private const int MaxDepthLaserRenderItems = 64;
    private const int MaxDepthConstellStarRenderItems = 360;
    private const int MaxDepthConstellEdgeRenderItems = 780;
    private const int MaxDepthShootingStarRenderItems = 164;
    private const int MaxDepthCorridorLayerRenderItems = 72;
    private const int DepthSortScratchCapacity =
        Phase2ConstellationLayerCount + Phase2GlyphLayerCount +
        MaxDepthLaserRenderItems + MaxDepthConstellStarRenderItems + MaxDepthConstellEdgeRenderItems +
        MaxDepthShootingStarRenderItems + MaxDepthCorridorLayerRenderItems + 24;

    private static Phase2StarNode[,]? _p2Stars;
    private static Phase2GlyphNode[,]? _p2Glyphs;
    private static readonly DepthRenderItem[] _p2DepthSortScratch = new DepthRenderItem[DepthSortScratchCapacity];

    private static void EnsurePhase2AbyssField()
    {
        if (_p2Stars != null && _p2Glyphs != null)
            return;

        var stars = new Phase2StarNode[Phase2ConstellationLayerCount, Phase2StarsPerLayer];
        var tempPos = new Vector2[Phase2StarsPerLayer];

        for (int layer = 0; layer < Phase2ConstellationLayerCount; layer++)
        {
            for (int i = 0; i < Phase2StarsPerLayer; i++)
            {
                float s = layer * 137.3f + i * 29.1f + 3.7f;
                tempPos[i] = new Vector2(Hash01(s + 1.1f), Hash01(s + 4.9f));
            }

            for (int i = 0; i < Phase2StarsPerLayer; i++)
            {
                int best = -1;
                float bestDistSq = 0.20f * 0.20f;
                for (int j = 0; j < i; j++)
                {
                    Vector2 d = tempPos[j] - tempPos[i];
                    float ds = d.LengthSquared();
                    if (ds > 0.032f * 0.032f && ds < bestDistSq)
                    {
                        bestDistSq = ds;
                        best = j;
                    }
                }

                float s = layer * 137.3f + i * 29.1f + 3.7f;
                float phase = Hash01(s + 9.3f) * MathHelper.TwoPi;
                float speed = 1.4f + Hash01(s + 13.7f) * 2.6f;
                float scale = 0.72f + Hash01(s + 17.5f) * 0.72f;

                byte colKind = ((layer * 2 + i) % 3) switch
                {
                    0 => (byte)0,
                    1 => (byte)1,
                    _ => (byte)2
                };

                stars[layer, i] = new Phase2StarNode(tempPos[i], phase, speed, scale, colKind, best);
            }
        }

        var glyphs = new Phase2GlyphNode[Phase2GlyphLayerCount, Phase2GlyphsPerLayer];
        int glyphLibCount = AbyssGlyphs.Length;
        for (int layer = 0; layer < Phase2GlyphLayerCount; layer++)
        {
            for (int i = 0; i < Phase2GlyphsPerLayer; i++)
            {
                float s = layer * 211.7f + i * 43.3f + 7.1f;
                Vector2 pos = new(Hash01(s + 2.3f), Hash01(s + 8.7f));
                float phase = Hash01(s + 14.1f) * MathHelper.TwoPi;
                float scale = 0.85f + Hash01(s + 19.9f) * 0.75f;
                byte baseGlyph = (byte)((layer * 3 + i) % glyphLibCount);
                byte colKind = ((layer + i) % 3) switch
                {
                    0 => (byte)0,
                    1 => (byte)2,
                    _ => (byte)1
                };
                glyphs[layer, i] = new Phase2GlyphNode(pos, phase, scale, baseGlyph, colKind);
            }
        }

        _p2Stars = stars;
        _p2Glyphs = glyphs;
    }

    private static Color GetPhase2PaletteColor(byte colorKind, float depthNorm01) => colorKind switch
    {
        0 => Color.Lerp(new Color(168, 14, 46), new Color(255, 32, 72), depthNorm01),
        2 => Color.Lerp(new Color(38, 128, 224), new Color(102, 226, 255), depthNorm01),
        _ => Color.Lerp(new Color(186, 198, 224), new Color(252, 252, 255), depthNorm01)
    };

    private static float WrapPhase2Depth(float z)
    {
        float shifted = (z - Phase2AbyssZMin) % Phase2AbyssZSpan;
        if (shifted < 0f) shifted += Phase2AbyssZSpan;
        return Phase2AbyssZMin + shifted;
    }

    private static float DepthVisibilityEnvelope(float z)
    {
        float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((Phase2AbyssZMax - z) / 0.72f, 0f, 1f));
        float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2AbyssZMin) / 0.36f, 0f, 1f));
        return farFade * nearFade;
    }

    private readonly record struct CorridorVectorBlurMask(
        bool Active,
        Vector2 CenterScreen,
        Vector2 PerpAxis,
        float SafeHalfPx,
        float Strength
    );

    private static CorridorVectorBlurMask ComputeCorridorVectorBlurMask(
        ReadOnlySpan<AbyssCorridorLayerSnapshot> corridorLayers,
        Vector2 centerCanvas,
        Matrix view,
        Vector2 pad)
    {
        if (corridorLayers.Length == 0)
            return default;

        int bestIdx = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < corridorLayers.Length; i++)
        {
            float z = corridorLayers[i].DepthZ;
            if (z < 0.55f) continue;
            float d = MathF.Abs(z - 1.0f);
            if (d < bestDist)
            {
                bestDist = d;
                bestIdx = i;
            }
        }
        if (bestIdx < 0)
            bestIdx = 0;

        ref readonly AbyssCorridorLayerSnapshot best = ref corridorLayers[bestIdx];
        Vector2 scCenter = ProjectWorldPoint3D(best.CenterWorld, 1.0f, centerCanvas, view, pad);
        Vector2 dir = best.AngleRad.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float safeHalf = best.HalfGapPx + 42f;
        return new CorridorVectorBlurMask(true, scCenter, perp, safeHalf, 1.0f);
    }

    private readonly struct DepthRenderItem : IComparable<DepthRenderItem>
    {
        public readonly float Z;
        public readonly byte Kind; // 0 = ConstellationLayer, 1 = GlyphLayer, 2 = ZLaser, 3 = 3DConstellEdge, 4 = 3DConstellStar
        public readonly int Index;

        public DepthRenderItem(float z, byte kind, int index)
        {
            Z = z;
            Kind = kind;
            Index = index;
        }

        // Back-to-front (убывание Z) для zero-alloc Span.Sort()
        public int CompareTo(DepthRenderItem other) => other.Z.CompareTo(Z);
    }

    /// <summary>
    /// Единый расчёт экранной позиции Гаргантюа в правом верхнем углу с глубоким параллаксом,
    /// чтобы и сама чёрная дыра, и исходящие из неё срезы стыковались пиксель-в-пиксель!
    /// </summary>
    public static Vector2 ComputePhase2GargantuaScreenPos(
        Vector2 blackHoleAnchorWorld,
        Vector2 bgDriftOffset,
        int viewportWidth,
        int viewportHeight,
        float centerBlend = 0f)
    {
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Vector2 camDelta = blackHoleAnchorWorld != Vector2.Zero ? (camCenter - blackHoleAnchorWorld) : Vector2.Zero;
        Vector2 parallaxShift = Vector2.Clamp(
            -camDelta * 0.048f + bgDriftOffset * 0.020f,
            new Vector2(-viewportWidth * 0.18f, -viewportHeight * 0.14f),
            new Vector2(viewportWidth * 0.16f, viewportHeight * 0.16f)
        );
        Vector2 cornerPos = new Vector2(viewportWidth * 0.85f, viewportHeight * 0.18f) + parallaxShift;
        if (centerBlend <= 0.001f)
            return cornerPos;

        Vector2 screenCenter = new(viewportWidth * 0.5f, viewportHeight * 0.5f);
        return Vector2.Lerp(cornerPos, screenCenter, Math.Clamp(centerBlend, 0f, 1f));
    }

    public static void DrawPhase2AbyssBackground(
        SpriteBatch sb,
        float opacity,
        float fallOffsetZ,
        float fallSpeed01,
        float spaceRollAngle,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        ReadOnlySpan<AbyssConstellStarSnapshot> constellStars,
        ReadOnlySpan<AbyssConstellEdgeSnapshot> constellEdges,
        ReadOnlySpan<AbyssShootingStarSnapshot> shootingStars,
        ReadOnlySpan<Vector3> shootingTrailBuffer,
        int viewportWidth,
        int viewportHeight,
        float forwardTwistPerZ = 0f,
        float blackHoleScale = 0f,
        float blackHoleTiltRad = -0.42f,
        float blackHoleIntensity = 0.62f,
        Vector2 blackHoleAnchorWorld = default,
        Vector2 bgDriftOffset = default,
        float tornadoIntensity = 0f,
        AbyssZAmbushSnapshot ambush = default,
        ReadOnlySpan<Vector3> ambushBallisticTrail = default,
        ReadOnlySpan<AbyssCorridorLayerSnapshot> corridorLayers = default,
        float blackHoleCenterBlend = 0f,
        float webGlint01 = 0f,
        float webSurgeBoost = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase2AbyssField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float fallBoost = Math.Clamp(fallSpeed01, 0f, 1.5f);
        float time = Main.GlobalTimeWrappedHourly;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black * op);

        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;

        // Вычисляем позицию и размер Гаргантюа в верхнем правом углу с честным глубоким параллаксом!
        bool hasBlackHole = blackHoleScale > 0.02f;
        Vector2 bhPos = Vector2.Zero;
        float bhDiam = 0f;
        if (hasBlackHole)
        {
            bhPos = ComputePhase2GargantuaScreenPos(blackHoleAnchorWorld, bgDriftOffset, viewportWidth, viewportHeight, blackHoleCenterBlend);
            float minDim = Math.Min(viewportWidth, viewportHeight);
            bhDiam = minDim * 1.12f * Math.Clamp(blackHoleScale, 0.25f, 2.25f);
        }

        if (fallBoost > 0.02f)
        {
            float maxDim = Math.Max(viewportWidth, viewportHeight);
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 6.5f);
            float webGlow = constellEdges.Length > 0 ? 1.38f : 1.0f;
            sb.Draw(bloom, vpCenter, null, Emission(new Color(54, 12, 58), 0.24f * Math.Min(1f, fallBoost) * pulse * webGlow * op),
                0f, bloom.Size() * 0.5f, (maxDim * 0.72f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, vpCenter, null, Emission(new Color(20, 74, 148), 0.19f * Math.Min(1f, fallBoost) * pulse * webGlow * op),
                0f, bloom.Size() * 0.5f, (maxDim * 0.40f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // === ПРОХОД 1 (БЭКГРАУНД): 8 слоёв созвездий + 4 слоя глифов (с реальным гравитационным втягиванием к Гаргантюа!) ===
        Span<DepthRenderItem> bgItems = _p2DepthSortScratch;
        int bgCount = 0;

        for (int l = 0; l < Phase2ConstellationLayerCount; l++)
        {
            float baseZ = Phase2AbyssZMin + 0.62f + l * (Phase2AbyssZSpan / Phase2ConstellationLayerCount);
            float z = WrapPhase2Depth(baseZ - fallOffsetZ);
            if (z > Phase2BgFgSplitZ)
                bgItems[bgCount++] = new DepthRenderItem(z, 0, l);
        }

        for (int g = 0; g < Phase2GlyphLayerCount; g++)
        {
            float baseZ = Phase2AbyssZMin + 0.84f + g * (Phase2AbyssZSpan / Phase2GlyphLayerCount);
            float z = WrapPhase2Depth(baseZ - fallOffsetZ);
            if (z > Phase2BgFgSplitZ)
                bgItems[bgCount++] = new DepthRenderItem(z, 1, g);
        }

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (vpSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        CorridorVectorBlurMask corridorBlur = ComputeCorridorVectorBlurMask(corridorLayers, vpCenter, view, pad);

        SortDepthItemsBackToFront(bgItems[..bgCount]);

        for (int i = 0; i < bgCount; i++)
        {
            ref readonly DepthRenderItem it = ref bgItems[i];
            float layerRoll = spaceRollAngle + forwardTwistPerZ * (Phase2AbyssZMax - it.Z);
            if (it.Kind == 0)
                DrawPhase2ConstellationLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, layerRoll, bgDriftOffset, bhPos, bhDiam, time, corridorBlur);
            else if (it.Kind == 1)
                DrawPhase2GlyphLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, layerRoll, bgDriftOffset, bhPos, bhDiam, time, corridorBlur);
        }

        // === ПРОХОД 2 (ПОВЕРХ БЭКГРАУНДА, СТРОГО ПОД ГАРГАНТЮА, ЛАЗЕРАМИ, ПАУТИНОЙ И ЗВЁЗДАМИ!): ===
        //     Настоящее спиральное гравитационное втягивание в чёрную дыру + сама яркая Гаргантюа поверх него!
        if (hasBlackHole)
        {
            DrawGargantuaSuctionField(
                sb: sb,
                bhScreenCenter: bhPos,
                bhDiameterPx: bhDiam,
                diskTiltRad: blackHoleTiltRad,
                opacity: op * 0.92f,
                intensity: blackHoleIntensity
            );

            float spinSpd = 0.76f + 0.42f * fallBoost + 0.48f * tornadoIntensity;
            DrawGargantuaBlackHole(
                sb: sb,
                screenCenter: bhPos,
                diameterPx: bhDiam,
                diskTiltRad: blackHoleTiltRad,
                opacity: op,
                spinSpeed: spinSpd,
                intensity: blackHoleIntensity,
                centerClear: Math.Clamp(blackHoleCenterBlend, 0f, 1f)
            );
        }

        // === ПРОХОД 3 (БОЕВЫЕ ОБЪЕКТЫ Z > 1.05): Z-лазеры, 3D-паутина и 3D-звёзды — строго ПОВЕРХ Гаргантюа! ===
        int count = 0;
        Span<DepthRenderItem> items = _p2DepthSortScratch;

        int laserCap = Math.Min(lasers.Length, MaxDepthLaserRenderItems);
        for (int i = 0; i < laserCap; i++)
        {
            if (lasers[i].DepthZ > Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(lasers[i].DepthZ, 2, i);
        }

        int edgeCap = Math.Min(constellEdges.Length, MaxDepthConstellEdgeRenderItems);
        for (int i = 0; i < edgeCap; i++)
        {
            float zMax = Math.Max(constellEdges[i].DepthZA, constellEdges[i].DepthZB);
            if (zMax > Phase2BgFgSplitZ)
            {
                float zSort = 0.5f * (Math.Max(constellEdges[i].DepthZA, Phase2BgFgSplitZ) + Math.Max(constellEdges[i].DepthZB, Phase2BgFgSplitZ));
                items[count++] = new DepthRenderItem(zSort, 3, i);
            }
        }

        int starCap = Math.Min(constellStars.Length, MaxDepthConstellStarRenderItems);
        for (int i = 0; i < starCap; i++)
        {
            if (constellStars[i].DepthZ > Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(constellStars[i].DepthZ - 0.002f, 4, i);
        }

        int shootCap = Math.Min(shootingStars.Length, MaxDepthShootingStarRenderItems);
        for (int i = 0; i < shootCap; i++)
        {
            if (shootingStars[i].DepthZ > Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(shootingStars[i].DepthZ, 6, i);
        }

        int corrCap = Math.Min(corridorLayers.Length, MaxDepthCorridorLayerRenderItems);
        for (int i = 0; i < corrCap; i++)
        {
            if (corridorLayers[i].DepthZ > Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(corridorLayers[i].DepthZ, 8, i);
        }

        // Баллистическая звезда всегда выше Гаргантюа (z > 1.05) — не теряется за чёрной дырой!
        if (ambush.Active && ambush.Stage == 2 && ambush.DepthZ > Phase2BgFgSplitZ)
            items[count++] = new DepthRenderItem(ambush.DepthZ, 7, 0);

        SortDepthItemsBackToFront(items[..count]);

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            switch (it.Kind)
            {
                case 2:
                    DrawPhase2DepthLaser(sb, in lasers[it.Index], vpCenter, vpSize, view, pad, op, time);
                    break;
                case 3:
                    DrawPhase2ConstellEdge3D(sb, in constellEdges[it.Index], vpCenter, vpSize, view, pad, op, time, isBackgroundPass: true, webGlint01: webGlint01, webSurgeBoost: webSurgeBoost);
                    break;
                case 4:
                    DrawPhase2ConstellStar3D(sb, in constellStars[it.Index], vpCenter, vpSize, view, pad, op, spaceRollAngle, time);
                    break;
                case 6:
                    DrawPhase2ShootingStar3D(sb, in shootingStars[it.Index], shootingTrailBuffer, vpCenter, vpSize, view, pad, op, time);
                    break;
                case 7:
                    DrawPhase2BallisticZCross(sb, in ambush, ambushBallisticTrail, vpCenter, vpSize, view, pad, op, time);
                    break;
                case 8:
                    DrawPhase2CorridorLaserPair(sb, in corridorLayers[it.Index], vpCenter, vpSize, view, pad, op, time);
                    break;
            }
        }
    }

    public static void DrawPhase2AbyssForeground(
        SpriteBatch sb,
        float opacity,
        float fallOffsetZ,
        float fallSpeed01,
        float spaceRollAngle,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        ReadOnlySpan<AbyssConstellStarSnapshot> constellStars,
        ReadOnlySpan<AbyssConstellEdgeSnapshot> constellEdges,
        ReadOnlySpan<AbyssShootingStarSnapshot> shootingStars,
        ReadOnlySpan<Vector3> shootingTrailBuffer,
        int canvasWidth,
        int canvasHeight,
        float forwardTwistPerZ = 0f,
        Vector2 bgDriftOffset = default,
        float tornadoIntensity = 0f,
        Vector2 blackHoleAnchorWorld = default,
        AbyssZAmbushSnapshot ambush = default,
        ReadOnlySpan<Vector3> ambushBallisticTrail = default,
        AbyssRhythmBreakSnapshot rhythm = default,
        ReadOnlySpan<AbyssCorridorLayerSnapshot> corridorLayers = default,
        AbyssMinaStarFormSnapshot minaStarForm = default,
        ReadOnlySpan<Vector2> minaStarTrail = default,
        float webGlint01 = 0f,
        float webSurgeBoost = 0f,
        ReadOnlySpan<AbyssWeaveTetherSnapshot> weaveTethers = default)
    {
        if (Main.dedServ || opacity <= 0.01f || canvasWidth <= 0 || canvasHeight <= 0)
            return;

        EnsurePhase2AbyssField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float fallBoost = Math.Clamp(fallSpeed01, 0f, 1.5f);
        float time = Main.GlobalTimeWrappedHourly;

        Span<DepthRenderItem> items = _p2DepthSortScratch;
        int count = 0;

        if (fallBoost > 0.02f)
        {
            for (int l = 0; l < Phase2ConstellationLayerCount; l++)
            {
                float baseZ = Phase2AbyssZMin + 0.62f + l * (Phase2AbyssZSpan / Phase2ConstellationLayerCount);
                float z = WrapPhase2Depth(baseZ - fallOffsetZ);
                if (z <= Phase2BgFgSplitZ)
                    items[count++] = new DepthRenderItem(z, 0, l);
            }

            for (int g = 0; g < Phase2GlyphLayerCount; g++)
            {
                float baseZ = Phase2AbyssZMin + 0.84f + g * (Phase2AbyssZSpan / Phase2GlyphLayerCount);
                float z = WrapPhase2Depth(baseZ - fallOffsetZ);
                if (z <= Phase2BgFgSplitZ)
                    items[count++] = new DepthRenderItem(z, 1, g);
            }
        }

        int laserCap = Math.Min(lasers.Length, MaxDepthLaserRenderItems);
        for (int i = 0; i < laserCap; i++)
        {
            if (lasers[i].DepthZ <= Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(lasers[i].DepthZ, 2, i);
        }

        int edgeCap = Math.Min(constellEdges.Length, MaxDepthConstellEdgeRenderItems);
        for (int i = 0; i < edgeCap; i++)
        {
            float zMin = Math.Min(constellEdges[i].DepthZA, constellEdges[i].DepthZB);
            if (zMin <= Phase2BgFgSplitZ)
            {
                float zSort = 0.5f * (Math.Min(constellEdges[i].DepthZA, Phase2BgFgSplitZ) + Math.Min(constellEdges[i].DepthZB, Phase2BgFgSplitZ));
                items[count++] = new DepthRenderItem(zSort, 3, i);
            }
        }

        int starCap = Math.Min(constellStars.Length, MaxDepthConstellStarRenderItems);
        for (int i = 0; i < starCap; i++)
        {
            if (constellStars[i].DepthZ <= Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(constellStars[i].DepthZ - 0.002f, 4, i);
        }

        int shootCap = Math.Min(shootingStars.Length, MaxDepthShootingStarRenderItems);
        for (int i = 0; i < shootCap; i++)
        {
            if (shootingStars[i].DepthZ <= Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(shootingStars[i].DepthZ, 6, i);
        }

        int corrCap = Math.Min(corridorLayers.Length, MaxDepthCorridorLayerRenderItems);
        for (int i = 0; i < corrCap; i++)
        {
            if (corridorLayers[i].DepthZ <= Phase2BgFgSplitZ)
                items[count++] = new DepthRenderItem(corridorLayers[i].DepthZ, 8, i);
        }

        bool hasDuelVfx = ambush.Active || ambush.VanishFlash01 > 0.01f || rhythm.Active || minaStarForm.Active || weaveTethers.Length > 0;
        if (count == 0 && tornadoIntensity <= 0.01f && !hasDuelVfx)
            return;

        SortDepthItemsBackToFront(items[..count]);

        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 canvasCenter = canvasSize * 0.5f;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        CorridorVectorBlurMask corridorBlurFg = ComputeCorridorVectorBlurMask(corridorLayers, canvasCenter, view, pad);

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            float layerRoll = spaceRollAngle + forwardTwistPerZ * (Phase2AbyssZMax - it.Z);
            switch (it.Kind)
            {
                case 0:
                    DrawPhase2ConstellationLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.4f), fallBoost, layerRoll, bgDriftOffset, Vector2.Zero, 0f, time, corridorBlurFg);
                    break;
                case 1:
                    DrawPhase2GlyphLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.35f), fallBoost, layerRoll, bgDriftOffset, Vector2.Zero, 0f, time, corridorBlurFg);
                    break;
                case 2:
                    DrawPhase2DepthLaser(sb, in lasers[it.Index], canvasCenter, canvasSize, view, pad, op, time);
                    break;
                case 3:
                    DrawPhase2ConstellEdge3D(sb, in constellEdges[it.Index], canvasCenter, canvasSize, view, pad, op, time, isBackgroundPass: false, webGlint01: webGlint01, webSurgeBoost: webSurgeBoost);
                    break;
                case 4:
                    DrawPhase2ConstellStar3D(sb, in constellStars[it.Index], canvasCenter, canvasSize, view, pad, op, spaceRollAngle, time);
                    break;
                case 6:
                    DrawPhase2ShootingStar3D(sb, in shootingStars[it.Index], shootingTrailBuffer, canvasCenter, canvasSize, view, pad, op, time);
                    break;
                case 8:
                    DrawPhase2CorridorLaserPair(sb, in corridorLayers[it.Index], canvasCenter, canvasSize, view, pad, op, time);
                    break;
            }
        }

        if (tornadoIntensity > 0.01f)
        {
            DrawPhase2TornadoWallStreams(sb, canvasSize, tornadoIntensity, op, time);
            if (shootCap > 0)
                DrawPhase2TornadoHeightCues(sb, shootingStars[..shootCap], canvasSize, view, pad, op, time);
        }

        if (laserCap >= 2)
            DrawPhase2LaserIntersections(sb, lasers[..laserCap], canvasCenter, canvasSize, view, pad, op, time);

        // Короткая вспышка исчезновения Мины в точке нырка
        if (ambush.VanishFlash01 > 0.01f)
            DrawPhase2AmbushVanishPop(sb, ambush.VanishWorld, ambush.VanishFlash01, canvasSize, view, pad, op);

        // Баллистическая алая звезда:
        // - На z <= 1.05 рисуем целиком на переднем плане;
        // - На z > 1.05 рисуем поверх белых лазеров контрастную алую вспышку спавна и стробоскоп-маяк,
        //   чтобы звезда НИКОГДА не растворялась на фоне 50 белых лучей!
        if (ambush.Active && ambush.Stage == 2)
        {
            if (ambush.DepthZ <= Phase2BgFgSplitZ)
                DrawPhase2BallisticZCross(sb, in ambush, ambushBallisticTrail, canvasCenter, canvasSize, view, pad, op, time);
            else
                DrawPhase2BallisticForegroundOverlay(sb, in ambush, canvasCenter, canvasSize, view, pad, op, time);
        }
        else if (ambush.Active && ambush.Stage == 4)
        {
            DrawPhase2CrossTelegraphStar(sb, in ambush, canvasSize, view, pad, op, time);
        }

        // Золотисто-белые нити-натяжители, которыми Мина-звезда в реальном времени плетёт 3D-паутину!
        if (weaveTethers.Length > 0)
            DrawPhase2WeaveTethers(sb, weaveTethers, canvasCenter, canvasSize, view, pad, op, time);

        // Превращение Мины в летающую звезду во время 3D-паутины!
        if (minaStarForm.Active)
            DrawPhase2MinaFlyingStar(sb, in minaStarForm, minaStarTrail, canvasSize, view, pad, op, time);

        if (rhythm.Active)
            DrawPhase2RhythmSigils(sb, in rhythm, canvasSize, view, pad, op, time);
    }

    private static void SortDepthItemsBackToFront(Span<DepthRenderItem> items)
    {
        if (items.Length > 1)
            items.Sort();
    }

    private static Vector2 ProjectFieldNode(
        Vector2 normPos,
        float z,
        Vector2 vpCenter,
        Vector2 vpSize,
        Vector2 camCenter,
        float spaceRollAngle,
        Vector2 bgDriftOffset,
        float time,
        float phase)
    {
        const float baseCamScale = 0.62f;
        float driftX = MathF.Sin(time * 0.22f + phase) * 0.008f;
        float driftY = MathF.Cos(time * 0.18f + phase) * 0.006f;

        float tileSpan = Math.Max(2600f, Math.Max(vpSize.X, vpSize.Y) * 3.05f);

        // bgDriftOffset плавно смещает все 8 слоёв созвездий и 4 слоя глифов в сторону падения звёзд
        // (и быстро прокручивает их налево во время 3D-торнадо сбоку — сохраняя чистый 1/z параллакс!)
        float ux = (normPos.X - (camCenter.X * baseCamScale - bgDriftOffset.X) / tileSpan + driftX) % 1f;
        if (ux < 0f) ux += 1f;
        float uy = (normPos.Y - (camCenter.Y * baseCamScale - bgDriftOffset.Y) / tileSpan + driftY) % 1f;
        if (uy < 0f) uy += 1f;

        Vector2 rel3D = new((ux - 0.5f) * tileSpan, (uy - 0.5f) * tileSpan);
        if (MathF.Abs(spaceRollAngle) > 0.0001f)
            rel3D = rel3D.RotatedBy(spaceRollAngle);

        return vpCenter + rel3D / Math.Max(0.22f, z);
    }

    /// <summary>
    /// Реальное гравитационное втягивание и закручивание фоновых звёзд/глифов вокруг чёрной дыры
    /// (действует СТРОГО на бэкграунд, не трогая лазеры, паутину, боевые звёзды и персонажа!).
    /// </summary>
    private static Vector2 WarpBgPointTowardBlackHole(Vector2 pt, Vector2 bhPos, float bhDiamPx)
    {
        if (bhDiamPx <= 24f)
            return pt;

        Vector2 delta = pt - bhPos;
        float dist = delta.Length();
        float wellRadius = bhDiamPx * 0.92f;
        if (dist >= wellRadius || dist <= 2f)
            return pt;

        float norm = 1f - dist / wellRadius;
        float pullStrength = norm * norm;
        float newDist = dist * (1f - 0.36f * pullStrength);
        float twistAngle = -0.46f * pullStrength;
        Vector2 dir = (delta / dist).RotatedBy(twistAngle);
        return bhPos + dir * newDist;
    }

    private static void DrawPhase2ConstellationLayer(
        SpriteBatch sb,
        int layerIdx,
        float z,
        Vector2 vpCenter,
        Vector2 vpSize,
        float opacity,
        float fallBoost,
        float spaceRollAngle,
        Vector2 bgDriftOffset,
        Vector2 bhPos,
        float bhDiamPx,
        float time,
        CorridorVectorBlurMask corridorBlur = default)
    {
        float env = DepthVisibilityEnvelope(z);
        if (env <= 0.01f)
            return;

        float depthNorm = Math.Clamp(1f - (z - Phase2AbyssZMin) / Phase2AbyssZSpan, 0f, 1f);
        float invZ = 1f / Math.Max(0.30f, z);
        float layerAlpha = env * MathHelper.Lerp(0.32f, 0.96f, MathF.Pow(depthNorm, 0.85f)) * opacity;
        if (layerAlpha <= 0.015f)
            return;

        var stars = _p2Stars!;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D needle = ElongatedNeedleRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        Span<Vector2> screenPos = stackalloc Vector2[Phase2StarsPerLayer];
        Span<bool> onScreen = stackalloc bool[Phase2StarsPerLayer];

        const float margin = 240f;
        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            Vector2 sc = WarpBgPointTowardBlackHole(ProjectFieldNode(n.NormPos, z, vpCenter, vpSize, camCenter, spaceRollAngle, bgDriftOffset, time, n.Phase), bhPos, bhDiamPx);
            screenPos[i] = sc;
            onScreen[i] = sc.X >= -margin && sc.X <= vpSize.X + margin && sc.Y >= -margin && sc.Y <= vpSize.Y + margin;
        }

        float maxLinkLen = 460f * Math.Clamp(invZ, 0.32f, 2.2f);
        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            int pIdx = n.ParentIdx;
            if (pIdx < 0 || (!onScreen[i] && !onScreen[pIdx]))
                continue;

            Vector2 a = screenPos[pIdx];
            Vector2 b = screenPos[i];
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 6f || len > maxLinkLen)
                continue;

            float rot = delta.ToRotation();
            float shimmer = 0.78f + 0.22f * MathF.Sin(time * 2.1f + n.Phase);
            Color lineCol = GetPhase2PaletteColor(n.ColorKind, depthNorm);
            float w = Math.Clamp(1.85f * invZ, 0.85f, 4.6f);
            float aLine = layerAlpha * shimmer;
            float outBlur = 0f;
            if (corridorBlur.Active)
            {
                Vector2 midPt = 0.5f * (a + b);
                float pDist = MathF.Abs(Vector2.Dot(midPt - corridorBlur.CenterScreen, corridorBlur.PerpAxis));
                outBlur = MathHelper.SmoothStep(0f, 1f, Math.Clamp((pDist - corridorBlur.SafeHalfPx) / 72f, 0f, 1f)) * corridorBlur.Strength;
                aLine *= MathHelper.Lerp(0.40f, 1.0f, outBlur);
            }

            // Мягкий радиальный Z-VectorBlur на рёбра созвездий СТРОГО ВНЕ коридора!
            if (outBlur > 0.08f)
            {
                for (int eb = 1; eb <= 2; eb++)
                {
                    float pull = (0.048f * eb) * outBlur;
                    Vector2 ea = Vector2.Lerp(a, vpCenter, pull);
                    Vector2 ebPt = Vector2.Lerp(b, vpCenter, pull);
                    Vector2 ed = ebPt - ea;
                    float elen = ed.Length();
                    if (elen > 4f)
                    {
                        float eAlpha = aLine * (eb == 1 ? 0.34f : 0.16f) * outBlur;
                        sb.Draw(ribbon, ea, null, Emission(lineCol, eAlpha),
                            ed.ToRotation(), ribOrig, new Vector2(elen / ribbon.Width, (w * (2.8f + eb)) / ribbon.Height), SpriteEffects.None, 0f);
                    }
                }
            }

            sb.Draw(ribbon, a, null, Emission(lineCol, 0.36f * aLine),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 3.6f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(Color.Lerp(lineCol, Color.White, 0.65f), 0.72f * aLine),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.95f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            if (!onScreen[i]) continue;
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            Vector2 sc = screenPos[i];

            float twinkle = 0.56f + 0.44f * (0.5f + 0.5f * MathF.Sin(time * n.TwinkleSpeed + n.Phase));
            float a = Math.Clamp(layerAlpha * twinkle, 0f, 1f);
            float sz = Math.Clamp(13.5f * n.SizeScale * invZ, 3.2f, 46f) * (0.86f + 0.14f * twinkle);
            Color col = GetPhase2PaletteColor(n.ColorKind, depthNorm);
            Color core = Color.Lerp(col, Color.White, 0.82f);

            sb.Draw(bloom, sc, null, Emission(col, 0.30f * a),
                0f, bloomOrig, (sz * 2.3f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(col, 0.94f * a),
                spaceRollAngle, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(col, 0.94f * a),
                spaceRollAngle + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(core, 0.98f * a),
                spaceRollAngle, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(core, 0.98f * a),
                spaceRollAngle + MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);

            float starOutBlur = 0f;
            if (corridorBlur.Active)
            {
                float pDist = MathF.Abs(Vector2.Dot(sc - corridorBlur.CenterScreen, corridorBlur.PerpAxis));
                starOutBlur = MathHelper.SmoothStep(0f, 1f, Math.Clamp((pDist - corridorBlur.SafeHalfPx) / 72f, 0f, 1f)) * corridorBlur.Strength;
            }

            if (fallBoost > 0.08f || starOutBlur > 0.08f)
            {
                Vector2 radial = sc - vpCenter;
                float rDist = radial.Length();
                if (rDist > 16f)
                {
                    float rAng = radial.ToRotation();
                    float blurMul = 1f + 0.85f * starOutBlur;
                    float streakLen = Math.Clamp((rDist * 0.21f + 24f) * Math.Max(fallBoost, starOutBlur) * invZ * blurMul, 10f, 290f);
                    float streakThick = Math.Clamp(sz * (0.24f + 0.14f * starOutBlur), 1.4f, 8.8f);
                    sb.Draw(needle, sc, null, Emission(col, Math.Clamp((0.50f * fallBoost + 0.34f * starOutBlur) * a, 0f, 1f)),
                        rAng + MathHelper.Pi, needleOrig, new Vector2(streakLen / needle.Width, streakThick / needle.Height), SpriteEffects.None, 0f);
                    if (starOutBlur > 0.15f)
                    {
                        sb.Draw(needle, sc, null, Emission(Color.White, 0.42f * starOutBlur * a),
                            rAng + MathHelper.Pi, needleOrig, new Vector2((streakLen * 0.65f) / needle.Width, (streakThick * 0.42f) / needle.Height), SpriteEffects.None, 0f);
                    }
                }
            }
        }
    }

    private static void DrawAbyssGlyphStrokes(
        SpriteBatch sb,
        Vector2 sc,
        int glyphIdx,
        float glyphScale,
        float cRot,
        float sRot,
        float strokeW,
        Color col,
        float alpha,
        float whiteCoreAlpha)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector4[] strokes = AbyssGlyphs[glyphIdx];
        for (int s = 0; s < strokes.Length; s++)
        {
            Vector4 seg = strokes[s];
            Vector2 p0 = sc + new Vector2(seg.X * cRot - seg.Y * sRot, seg.X * sRot + seg.Y * cRot) * glyphScale;
            Vector2 p1 = sc + new Vector2(seg.Z * cRot - seg.W * sRot, seg.Z * sRot + seg.W * cRot) * glyphScale;
            Vector2 d = p1 - p0;
            float len = d.Length();
            if (len < 0.5f) continue;

            float segRot = d.ToRotation();
            sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(col, 0.88f * alpha),
                segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW), SpriteEffects.None, 0f);
            if (whiteCoreAlpha > 0.01f)
            {
                sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(Color.White, whiteCoreAlpha * alpha),
                    segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW * 0.42f), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawPhase2GlyphLayer(
        SpriteBatch sb,
        int layerIdx,
        float z,
        Vector2 vpCenter,
        Vector2 vpSize,
        float opacity,
        float fallBoost,
        float spaceRollAngle,
        Vector2 bgDriftOffset,
        Vector2 bhPos,
        float bhDiamPx,
        float time,
        CorridorVectorBlurMask corridorBlur = default)
    {
        float env = DepthVisibilityEnvelope(z);
        if (env <= 0.01f)
            return;

        float depthNorm = Math.Clamp(1f - (z - Phase2AbyssZMin) / Phase2AbyssZSpan, 0f, 1f);
        float deepness = 1f - depthNorm;
        float invZ = 1f / Math.Max(0.30f, z);
        float layerAlpha = env * MathHelper.Lerp(0.34f, 0.92f, MathF.Pow(depthNorm, 0.78f)) * opacity;
        if (layerAlpha <= 0.015f)
            return;

        var glyphs = _p2Glyphs!;
        int libCount = AbyssGlyphs.Length;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float baseCharRate = MathHelper.Lerp(0.75f, 3.85f, MathF.Pow(deepness, 1.15f)) * (1f + 0.35f * fallBoost);

        const float margin = 180f;
        for (int i = 0; i < Phase2GlyphsPerLayer; i++)
        {
            ref readonly Phase2GlyphNode g = ref glyphs[layerIdx, i];
            Vector2 sc = WarpBgPointTowardBlackHole(ProjectFieldNode(g.NormPos, z, vpCenter, vpSize, camCenter, spaceRollAngle, bgDriftOffset, time, g.Phase), bhPos, bhDiamPx);
            if (sc.X < -margin || sc.X > vpSize.X + margin || sc.Y < -margin || sc.Y > vpSize.Y + margin)
                continue;

            float nodeRate = baseCharRate * (0.78f + 0.44f * Hash01(layerIdx * 31.7f + i * 17.3f));
            float clock = time * nodeRate + g.Phase * 3.7f;
            int stepIdx = (int)MathF.Floor(clock);
            float stepFrac = clock - stepIdx;

            int glyphIdx = ((g.BaseGlyph + stepIdx + (int)(Hash01(stepIdx * 13.1f + i * 7.3f) * libCount)) % libCount + libCount) % libCount;
            float flipGlint = stepFrac < 0.22f ? (1f - stepFrac / 0.22f) : 0f;

            float twinkle = 0.66f + 0.34f * MathF.Sin(time * 1.9f + g.Phase);
            float a = Math.Clamp(layerAlpha * (twinkle + 0.28f * flipGlint), 0f, 1f);
            Color baseCol = GetPhase2PaletteColor(g.ColorKind, depthNorm);
            Color col = Color.Lerp(baseCol, Color.White, flipGlint * 0.52f);

            float glyphScale = Math.Clamp(2.35f * g.Scale * invZ, 0.55f, 8.2f) * (1f + 0.09f * flipGlint);
            float rot = spaceRollAngle + MathF.Sin(time * 0.42f + g.Phase) * 0.22f;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(1.65f * invZ, 1.0f, 5.2f);

            if (depthNorm > 0.25f || flipGlint > 0.1f)
            {
                sb.Draw(bloom, sc, null, Emission(col, (0.20f + 0.16f * flipGlint) * a),
                    0f, bloomOrig, (24f * glyphScale) / bloom.Width, SpriteEffects.None, 0f);
            }

            if (corridorBlur.Active)
            {
                float pDist = MathF.Abs(Vector2.Dot(sc - corridorBlur.CenterScreen, corridorBlur.PerpAxis));
                float outBlur = MathHelper.SmoothStep(0f, 1f, Math.Clamp((pDist - corridorBlur.SafeHalfPx) / 72f, 0f, 1f)) * corridorBlur.Strength;
                a *= MathHelper.Lerp(0.36f, 1.0f, outBlur);
                if (outBlur > 0.10f)
                {
                    for (int eb = 1; eb <= 2; eb++)
                    {
                        float pull = (0.044f * eb) * outBlur;
                        Vector2 eSc = Vector2.Lerp(sc, vpCenter, pull);
                        float eScale = glyphScale * (1f - 0.09f * eb);
                        float eAlpha = a * (eb == 1 ? 0.34f : 0.16f) * outBlur;
                        DrawAbyssGlyphStrokes(sb, eSc, glyphIdx, eScale, cRot, sRot, strokeW * 1.15f, col, eAlpha, whiteCoreAlpha: 0f);
                    }
                }
            }
            DrawAbyssGlyphStrokes(sb, sc, glyphIdx, glyphScale, cRot, sRot, strokeW, col, a, whiteCoreAlpha: depthNorm > 0.35f ? (0.42f + 0.36f * flipGlint) : 0f);
        }
    }

    // =========================================================================
    // FULL-SCREEN 3D COSMIC WEB RENDERING (SMART-LOD + RACING PULSES + SLICES)
    // =========================================================================

    private static Vector2 ProjectWorldPoint3D(Vector2 worldAtZ1, float z, Vector2 canvasCenter, Matrix view, Vector2 pad)
    {
        Vector2 targetCanvas = Vector2.Transform(worldAtZ1 - Main.screenPosition, view) + pad;
        return canvasCenter + (targetCanvas - canvasCenter) / Math.Max(0.18f, z);
    }

    private static void GetConstell3DPalette(byte colorKind, out Color primary, out Color secondary, out Color accent)
    {
        if (colorKind == 1)
        {
            primary = new Color(46, 214, 255);   // Electric Azure
            secondary = new Color(148, 98, 255); // Astral Violet
            accent = new Color(204, 248, 255);   // Ice White
        }
        else if (colorKind == 2)
        {
            primary = new Color(255, 42, 92);    // Vivid Ruby
            secondary = new Color(255, 206, 108); // Solar Gold
            accent = new Color(146, 234, 255);   // Azure Glint
        }
        else
        {
            primary = new Color(255, 22, 62);    // Crimson
            secondary = new Color(255, 128, 158); // Rose Plasma
            accent = new Color(255, 224, 146);   // Gold Glint
        }
    }

    /// <summary>
    /// Рисует настоящее 3D-ребро гигантской паутины созвездий:
    /// - Адаптивный Smart-LOD по наклону Δz (2/4/6 подсегментов) позволяет держать 300+ нитей при 60 FPS;
    /// - Клипуется по ближней плоскости камеры (z = 0.22) И по границе Задний/Передний план (z = 1.05);
    /// - По глубоким Z-тросам от дальнего конца к ближнему несутся живые сгустки энергии прямо на игрока;
    /// - В точке пересечения плоскости z = 1.0 вспыхивает скользящая бело-золотая звезда-искра!
    /// </summary>
    private static void DrawPhase2ConstellEdge3D(
        SpriteBatch sb,
        in AbyssConstellEdgeSnapshot edge,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time,
        bool isBackgroundPass,
        float webGlint01 = 0f,
        float webSurgeBoost = 0f)
    {
        float origZA = edge.DepthZA;
        float origZB = edge.DepthZB;
        float zA = origZA;
        float zB = origZB;
        Vector2 wA = edge.WorldA;
        Vector2 wB = edge.WorldB;

        if (zA < Phase2NearClipZ && zB < Phase2NearClipZ)
            return;

        // Исходный параметрический диапазон [clipU0, clipU1] по необрезанному ребру
        float clipU0 = 0f;
        float clipU1 = 1f;

        if (zA < Phase2NearClipZ)
        {
            float t = (Phase2NearClipZ - zA) / Math.Max(0.0001f, zB - zA);
            wA = Vector2.Lerp(wA, wB, t);
            zA = Phase2NearClipZ;
            clipU0 = MathHelper.Lerp(clipU0, clipU1, t);
        }
        else if (zB < Phase2NearClipZ)
        {
            float t = (Phase2NearClipZ - zB) / Math.Max(0.0001f, zA - zB);
            wB = Vector2.Lerp(wB, wA, t);
            zB = Phase2NearClipZ;
            clipU1 = MathHelper.Lerp(clipU1, clipU0, t);
        }

        if (isBackgroundPass)
        {
            if (zA < Phase2BgFgSplitZ && zB < Phase2BgFgSplitZ) return;
            if (zA < Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zA) / Math.Max(0.0001f, zB - zA);
                wA = Vector2.Lerp(wA, wB, t);
                zA = Phase2BgFgSplitZ;
                clipU0 = MathHelper.Lerp(clipU0, clipU1, t);
            }
            else if (zB < Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zB) / Math.Max(0.0001f, zA - zB);
                wB = Vector2.Lerp(wB, wA, t);
                zB = Phase2BgFgSplitZ;
                clipU1 = MathHelper.Lerp(clipU1, clipU0, t);
            }
        }
        else
        {
            if (zA > Phase2BgFgSplitZ && zB > Phase2BgFgSplitZ) return;
            if (zA > Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zA) / Math.Min(-0.0001f, zB - zA);
                wA = Vector2.Lerp(wA, wB, t);
                zA = Phase2BgFgSplitZ;
                clipU0 = MathHelper.Lerp(clipU0, clipU1, t);
            }
            else if (zB > Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zB) / Math.Min(-0.0001f, zA - zB);
                wB = Vector2.Lerp(wB, wA, t);
                zB = Phase2BgFgSplitZ;
                clipU1 = MathHelper.Lerp(clipU1, clipU0, t);
            }
        }

        GetConstell3DPalette(edge.ColorKind, out Color primary, out Color secondary, out Color accent);
        Color darkInk = new(14, 2, 18);
        Color whiteAura = new(206, 224, 255);
        Color whiteMid = new(242, 248, 255);

        // === ПРОКРАСКА «БЕЛАЯ ПАУТИНА -> ЦВЕТ» БЕГУЩЕЙ ЗВЕЗДОЙ-КРАСИЛЬЩИКОМ ===
        float zPaintRef = edge.IsLongitudinal ? Math.Max(origZA, origZB) : (0.5f * (origZA + origZB));
        float paintDelay = edge.IsLongitudinal ? 0.14f : (0.20f + Hash01(edge.Seed * 3.1f) * 0.18f);
        float paintSpanZ = edge.IsLongitudinal ? 1.48f : 1.44f;
        float paintU = Math.Clamp((edge.MaxSpawnZ - zPaintRef - paintDelay) / paintSpanZ, 0f, 1f);
        bool paintFromB = edge.IsLongitudinal ? (origZB > origZA) : (((int)edge.Seed & 1) == 1);
        bool activelyPainting = paintU > 0.015f && paintU < 0.985f;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        float zSpan = MathF.Abs(zB - zA);
        int subSegs = zSpan < 0.16f ? 2 : (zSpan < 0.55f ? 4 : 6);
        if (activelyPainting && subSegs < 5)
            subSegs = 5;
        int collarSeg = (subSegs + 1) / 2;
        bool allowCollar = zSpan > 0.24f || (((int)edge.Seed & 1) == 0);

        Vector2 prevSc = ProjectWorldPoint3D(wA, zA, canvasCenter, view, pad);
        Vector2 endSc = ProjectWorldPoint3D(wB, zB, canvasCenter, view, pad);

        if (Math.Max(prevSc.X, endSc.X) < -160f || Math.Min(prevSc.X, endSc.X) > canvasSize.X + 160f ||
            Math.Max(prevSc.Y, endSc.Y) < -160f || Math.Min(prevSc.Y, endSc.Y) > canvasSize.Y + 160f)
            return;
        float maxPlanePeakOnSeg = 0f;
        Vector2 boltStart = prevSc;
        Vector2 boltEnd = prevSc;
        bool hasBoltSpan = false;

        for (int s = 1; s <= subSegs; s++)
        {
            float u0 = (s - 1) / (float)subSegs;
            float u1 = s / (float)subSegs;
            float uMid = 0.5f * (u0 + u1);

            Vector2 wCur = Vector2.Lerp(wA, wB, u1);
            float zCur = MathHelper.Lerp(zA, zB, u1);
            float zMid = MathHelper.Lerp(zA, zB, uMid);

            Vector2 curSc = ProjectWorldPoint3D(wCur, zCur, canvasCenter, view, pad);
            Vector2 delta = curSc - prevSc;
            float len = delta.Length();

            if (len > 0.5f && len < 3000f)
            {
                float minX = Math.Min(prevSc.X, curSc.X);
                float maxX = Math.Max(prevSc.X, curSc.X);
                float minY = Math.Min(prevSc.Y, curSc.Y);
                float maxY = Math.Max(prevSc.Y, curSc.Y);
                if (maxX >= -140f && minX <= canvasSize.X + 140f && maxY >= -140f && minY <= canvasSize.Y + 140f)
                {
                    float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((edge.MaxSpawnZ + 0.18f - zMid) / 0.72f, 0f, 1f));
                    float nearFade = zMid < 0.86f
                        ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((zMid - Phase2NearClipZ) / 0.62f, 0f, 1f))
                        : 1f;
                    float approach = MathHelper.SmoothStep(0.32f, 1.0f, Math.Clamp(1.18f / Math.Max(0.72f, zMid), 0f, 1f));
                    float segAlpha = spawnFade * nearFade * approach * opacity;

                    if (segAlpha > 0.015f)
                    {
                        float planeProx = Math.Clamp(1f - MathF.Abs(zMid - 1.0f) / 0.20f, 0f, 1f);
                        float planePeak = planeProx * planeProx;
                        if (planePeak > maxPlanePeakOnSeg) maxPlanePeakOnSeg = planePeak;

                        if (zMid <= 1.55f)
                        {
                            if (!hasBoltSpan) { boltStart = prevSc; hasBoltSpan = true; }
                            boltEnd = curSc;
                        }

                        float invZ = 1f / Math.Max(0.24f, zMid);
                        float glint = Math.Clamp(webGlint01, 0f, 1f);
                        float surge = Math.Clamp(webSurgeBoost, 0f, 1f);

                        float origU = MathHelper.Lerp(clipU0, clipU1, uMid);
                        float dirU = paintFromB ? (1f - origU) : origU;
                        float painted01 = paintU >= 0.995f
                            ? 1f
                            : (paintU <= 0.005f ? 0f : MathHelper.SmoothStep(0f, 1f, Math.Clamp((paintU - dirU + 0.09f) / 0.18f, 0f, 1f)));

                        float waveBoost = 0f;
                        if (edge.IsLongitudinal)
                        {
                            float waveSpeed = 1.65f + 0.85f * surge;
                            float wavePhase = (time * waveSpeed + zMid * 0.52f + edge.Seed * 0.03f) % 1f;
                            float distW = MathF.Abs(wavePhase - 0.5f) * 2f;
                            float pulseW = MathF.Exp(-distW * distW * 16f);
                            float waveGate = MathHelper.SmoothStep(0f, 1f, Math.Clamp((zMid - 0.78f) / 0.24f, 0f, 1f));
                            waveBoost = pulseW * waveGate;
                        }

                        float baseThick = edge.IsLongitudinal ? 11.8f : 17.5f;
                        float paintThickMul = MathHelper.Lerp(0.84f, 1.0f, painted01);
                        float coreW = Math.Clamp(baseThick * paintThickMul * invZ * (1f + 0.58f * planePeak + 0.42f * waveBoost + 0.28f * glint), 2.0f, 64f);
                        float auraW = coreW * MathHelper.Lerp(2.25f, 3.35f, Math.Max(planePeak, waveBoost * 0.85f));
                        float rot = delta.ToRotation();
                        float shimmer = 0.88f + 0.12f * MathF.Sin(time * (14f + 12f * planePeak) + edge.Seed + uMid * 5.2f);
                        float duotoneWake = surge > 0.20f ? MathHelper.Lerp(0.58f, 1.0f, painted01) : 1.0f;
                        float aDraw = Math.Clamp(segAlpha * duotoneWake * (shimmer + 0.34f * waveBoost + 0.30f * glint), 0f, 1f);

                        float drawLen = len + 3.0f;
                        Color paintedMid = Color.Lerp(primary, secondary, Math.Clamp(0.36f + 0.44f * planePeak + 0.45f * waveBoost, 0f, 1f));
                        Color segPrimary = Color.Lerp(whiteAura, primary, painted01);
                        Color midCol = Color.Lerp(whiteMid, paintedMid, painted01);
                        if (glint > 0.02f)
                            midCol = Color.Lerp(midCol, new Color(255, 224, 152), glint * 0.65f);
                        Color hotCore = Color.Lerp(Color.White, Color.Lerp(secondary, Color.White, MathHelper.SmoothStep(0.18f, 1.0f, approach + 0.45f * planePeak + 0.65f * waveBoost + 0.60f * glint)), painted01);

                        sb.Draw(ribbon, prevSc, null, Emission(segPrimary, (0.34f + 0.36f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, auraW / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Emission(midCol, (0.74f + 0.26f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Emission(hotCore, (0.74f + 0.26f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, (coreW * (0.28f + 0.24f * planePeak)) / ribbon.Height), SpriteEffects.None, 0f);

                        if (allowCollar && s == collarSeg && zMid <= 2.55f && zMid >= 0.44f && painted01 > 0.45f)
                        {
                            float ringDiam = coreW * 2.20f;
                            Vector2 scale25D = new((ringDiam * 0.30f) / shock.Width, ringDiam / shock.Height);
                            sb.Draw(shock, 0.5f * (prevSc + curSc), null, Emission(accent, 0.64f * aDraw * painted01),
                                rot, shockOrig, scale25D, SpriteEffects.None, 0f);
                        }
                    }
                }
            }

            prevSc = curSc;
        }

        // === ЗВЕЗДА-КРАСИЛЬЩИК: мчится вдоль белой нити и оставляет позади себя насыщенный цвет! ===
        if (activelyPainting)
        {
            float pOrigU = paintFromB ? (1f - paintU) : paintU;
            float pZ = MathHelper.Lerp(origZA, origZB, pOrigU);
            bool inThisPass = isBackgroundPass ? (pZ >= Phase2BgFgSplitZ) : (pZ < Phase2BgFgSplitZ);
            if (inThisPass && pZ > Phase2NearClipZ + 0.05f && pZ < edge.MaxSpawnZ + 0.10f)
            {
                Vector2 pWorld = Vector2.Lerp(edge.WorldA, edge.WorldB, pOrigU);
                Vector2 pSc = ProjectWorldPoint3D(pWorld, pZ, canvasCenter, view, pad);
                if (pSc.X >= -110f && pSc.X <= canvasSize.X + 110f && pSc.Y >= -110f && pSc.Y <= canvasSize.Y + 110f)
                {
                    float uStep = Math.Clamp(pOrigU + (paintFromB ? -0.05f : 0.05f), 0f, 1f);
                    Vector2 pAhead = ProjectWorldPoint3D(
                        Vector2.Lerp(edge.WorldA, edge.WorldB, uStep),
                        MathHelper.Lerp(origZA, origZB, uStep),
                        canvasCenter, view, pad);
                    float moveRot = (pAhead - pSc).SafeNormalize(Vector2.UnitX).ToRotation();

                    float envP = MathF.Sin(paintU * MathHelper.Pi);
                    float pAlpha = Math.Clamp((0.42f + 0.58f * envP) * opacity, 0f, 1f);
                    float invZP = 1f / Math.Max(0.32f, pZ);
                    float starSz = Math.Clamp((48f + 30f * envP) * invZP, 18f, 138f);
                    float spinP = time * 6.5f + edge.Seed;

                    sb.Draw(bloom, pSc, null, Emission(primary, 0.72f * pAlpha),
                        0f, bloomOrig, (starSz * 1.48f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(diamond, pSc, null, Emission(accent, 0.98f * pAlpha),
                        spinP, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pSc, null, Emission(accent, 0.98f * pAlpha),
                        spinP + MathHelper.PiOver2, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);

                    DrawSharpCrossFlare(
                        screenPos: pSc,
                        forwardRotation: moveRot,
                        progress: 0.14f,
                        maxLengthPx: starSz * 1.45f,
                        maxThicknessPx: Math.Clamp(starSz * 0.14f, 3.2f, 15f),
                        darkColor: darkInk,
                        glowColor: primary,
                        coreColor: Color.White,
                        opacity: pAlpha,
                        crossRatio: 0.68f
                    );
                }
            }
        }

        // БЕГУЩИЕ CROSS-FLARE ВСПЫШКИ ПО УЖЕ ОКРАШЕННЫМ ЛИНИЯМ ПРИ ПРИБЛИЖЕНИИ К ЭКРАНУ!
        float edgeNearestZ = Math.Min(zA, zB);
        float flareLimitZ = edge.IsLongitudinal ? 3.45f : 2.35f;
        if (edgeNearestZ <= flareLimitZ && paintU >= 0.72f)
        {
            int flareCount = edge.IsLongitudinal ? 2 : (edgeNearestZ <= 1.55f ? 2 : 1);
            float runSpeed = (edge.IsLongitudinal ? 1.72f : 1.28f) + 0.42f * Math.Clamp((flareLimitZ - edgeNearestZ) / 1.65f, 0f, 1f) + 0.35f * webSurgeBoost;

            for (int f = 0; f < flareCount; f++)
            {
                float rawU = (time * runSpeed + edge.Seed * 0.19f + f * 0.52f) % 1f;
                bool reverseDir = zSpan > 0.14f ? (zA < zB) : ((f & 1) == 1);
                float u = reverseDir ? (1f - rawU) : rawU;

                float zp = MathHelper.Lerp(zA, zB, u);
                if (zp <= Phase2NearClipZ + 0.05f || zp > flareLimitZ + 0.05f)
                    continue;

                Vector2 wp = Vector2.Lerp(wA, wB, u);
                Vector2 p0 = ProjectWorldPoint3D(wp, zp, canvasCenter, view, pad);
                if (p0.X < -90f || p0.X > canvasSize.X + 90f || p0.Y < -90f || p0.Y > canvasSize.Y + 90f)
                    continue;

                float uNext = Math.Clamp(u + (reverseDir ? -0.04f : 0.04f), 0f, 1f);
                Vector2 p1 = ProjectWorldPoint3D(Vector2.Lerp(wA, wB, uNext), MathHelper.Lerp(zA, zB, uNext), canvasCenter, view, pad);
                float runRot = (p1 - p0).SafeNormalize(Vector2.UnitX).ToRotation();

                float closeFactor = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.35f - zp) / 1.25f, 0f, 1f));
                float nearFade = zp < 0.78f
                    ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((zp - Phase2NearClipZ) / 0.52f, 0f, 1f))
                    : 1f;
                float edgeEnv = MathF.Sin(rawU * MathHelper.Pi);
                float flareAlpha = Math.Clamp(closeFactor * nearFade * (0.28f + 0.72f * edgeEnv) * opacity, 0f, 1f);
                if (flareAlpha <= 0.04f)
                    continue;

                float invZ = 1f / Math.Max(0.28f, zp);
                float flareLen = Math.Clamp((36f + 56f * closeFactor) * invZ, 18f, 165f);
                float flareThick = Math.Clamp((3.8f + 5.6f * closeFactor) * invZ, 2.2f, 17f);
                Color flareGlow = (f == 0) ? accent : Color.Lerp(primary, Color.White, 0.45f);

                sb.Draw(bloom, p0, null, Emission(primary, 0.42f * flareAlpha),
                    0f, bloomOrig, (flareLen * 0.92f) / bloom.Width, SpriteEffects.None, 0f);

                DrawSharpCrossFlare(
                    screenPos: p0,
                    forwardRotation: runRot,
                    progress: 0.15f,
                    maxLengthPx: flareLen,
                    maxThicknessPx: flareThick,
                    darkColor: darkInk,
                    glowColor: flareGlow,
                    coreColor: Color.White,
                    opacity: flareAlpha,
                    crossRatio: 0.62f
                );
            }
        }

        // Треск молнии строго на активных нитях у плоскости игрока (в Акте 3 дуотон-кульминации — ярче и с ветвлением!)
        float boltThreshold = webSurgeBoost > 0.15f ? 0.10f : 0.18f;
        if (hasBoltSpan && maxPlanePeakOnSeg > boltThreshold && Vector2.DistanceSquared(boltStart, boltEnd) > 20f * 20f)
        {
            float surgeAmp = Math.Clamp(webSurgeBoost, 0f, 1f);
            float boltOp = Math.Clamp((0.28f + 0.72f * maxPlanePeakOnSeg + 0.22f * surgeAmp) * opacity, 0f, 1f);
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: boltStart,
                endScreenPos: boltEnd,
                seed: MathF.Floor(time * (24f + 10f * surgeAmp)) * 2.9f + edge.Seed * 7.3f,
                thicknessPx: 1.5f + (2.0f + 1.2f * surgeAmp) * maxPlanePeakOnSeg,
                maxDisplacementPx: 8f + (14f + 10f * surgeAmp) * maxPlanePeakOnSeg,
                opacity: boltOp,
                darkShadowColor: darkInk,
                primaryGlowColor: surgeAmp > 0.2f ? Color.Lerp(accent, Color.White, 0.45f) : accent,
                coreColor: Color.White,
                spawnBranches: surgeAmp > 0.25f && maxPlanePeakOnSeg > 0.48f && !edge.IsLongitudinal
            );
        }

        // ТОЧКА СРЕЗА ПЛОСКОСТИ ИГРОКА (z = 1.0): скользящая ослепительная звезда-искра!
        if (!isBackgroundPass)
        {
            float dz = edge.DepthZB - edge.DepthZA;
            bool crossesPlane = (edge.DepthZA >= 1.0f && edge.DepthZB <= 1.0f) || (edge.DepthZB >= 1.0f && edge.DepthZA <= 1.0f);
            if (crossesPlane && MathF.Abs(dz) > 0.08f)
            {
                float uHit = Math.Clamp((1.0f - edge.DepthZA) / dz, 0f, 1f);
                Vector2 hitWorld = Vector2.Lerp(edge.WorldA, edge.WorldB, uHit);
                Vector2 hitSc = ProjectWorldPoint3D(hitWorld, 1.0f, canvasCenter, view, pad);
                if (hitSc.X >= -64f && hitSc.X <= canvasSize.X + 64f && hitSc.Y >= -64f && hitSc.Y <= canvasSize.Y + 64f)
                {
                    float pulse = 0.86f + 0.14f * MathF.Sin(time * 28f + edge.Seed);
                    float sz = 44f * pulse;
                    float spin = time * 3.8f + edge.Seed;

                    sb.Draw(bloom, hitSc, null, Emission(primary, 0.56f * opacity),
                        0f, bloomOrig, (sz * 1.60f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(shock, hitSc, null, Emission(accent, 0.84f * opacity),
                        spin, shockOrig, (sz * 0.90f) / shock.Width, SpriteEffects.None, 0f);
                    sb.Draw(diamond, hitSc, null, Emission(accent, 0.94f * opacity),
                        spin, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, hitSc, null, Emission(accent, 0.94f * opacity),
                        spin + MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, hitSc, null, Emission(Color.White, 1.0f * opacity),
                        0f, diamOrig, new Vector2((sz * 0.78f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, hitSc, null, Emission(Color.White, 1.0f * opacity),
                        MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.78f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
                }
            }
        }
    }

    private static void DrawPhase2ConstellStar3D(
        SpriteBatch sb,
        in AbyssConstellStarSnapshot star,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float spaceRollAngle,
        float time)
    {
        float z = star.DepthZ;
        if (z <= Phase2NearClipZ || z >= star.SpawnDepthZ + 0.08f)
            return;

        Vector2 sc = ProjectWorldPoint3D(star.WorldAtZ1, z, canvasCenter, view, pad);
        if (sc.X < -160f || sc.X > canvasSize.X + 160f || sc.Y < -160f || sc.Y > canvasSize.Y + 160f)
            return;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((star.SpawnDepthZ - z) / 0.65f, 0f, 1f));
        float nearFade = z < 0.86f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2NearClipZ) / 0.62f, 0f, 1f))
            : 1f;
        float approach = MathHelper.SmoothStep(0.32f, 1.0f, Math.Clamp(1.18f / Math.Max(0.72f, z), 0f, 1f));
        float alpha = spawnFade * nearFade * opacity;
        if (alpha <= 0.015f)
            return;

        float planeProx = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.18f, 0f, 1f);
        float planePeak = Math.Max(planeProx * planeProx, star.PlaneFlash01);

        GetConstell3DPalette(star.ColorKind, out Color targetPrimary, out Color targetSecondary, out Color targetAccent);
        float starPaint01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp((star.SpawnDepthZ - z - 0.30f) / 0.95f, 0f, 1f));
        Color primary = Color.Lerp(new Color(224, 236, 255), targetPrimary, starPaint01);
        Color secondary = Color.Lerp(Color.White, targetSecondary, starPaint01);
        Color accent = Color.Lerp(Color.White, targetAccent, starPaint01);
        float invZ = 1f / Math.Max(0.24f, z);
        float sz = Math.Clamp(54f * invZ * (1f + 0.42f * planePeak), 10f, 175f);
        float spin = spaceRollAngle + time * 1.45f + star.Seed;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        float aMain = Math.Clamp(alpha * (0.55f + 0.45f * approach), 0f, 1f);

        sb.Draw(bloom, sc, null, Emission(primary, (0.42f + 0.42f * planePeak) * aMain),
            0f, bloomOrig, (sz * 1.60f) / bloom.Width, SpriteEffects.None, 0f);

        if (z <= 2.65f)
        {
            float ringA = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.65f - z) / 1.15f, 0f, 1f)) * aMain;
            float ringD = sz * (0.95f + 0.35f * planePeak);
            sb.Draw(shock, sc, null, Emission(secondary, 0.80f * ringA),
                spin * 1.6f, shockOrig, new Vector2(ringD / shock.Width, (ringD * 0.48f) / shock.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, sc, null, Emission(accent, 0.78f * aMain),
            spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(accent, 0.78f * aMain),
            spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc, null, Emission(primary, 0.96f * aMain),
            spin, diamOrig, new Vector2((sz * 1.18f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(primary, 0.96f * aMain),
            spin + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.18f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc, null, Emission(Color.White, 1.0f * aMain),
            spin, diamOrig, new Vector2((sz * 0.74f) / diamond.Width, (sz * 0.11f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(Color.White, 1.0f * aMain),
            spin + MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.74f) / diamond.Width, (sz * 0.11f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(Color.White, (0.72f + 0.28f * planePeak) * aMain),
            0f, bloomOrig, (sz * 0.36f) / bloom.Width, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // TRIPLE-A Z-DEPTH FULL-SCREEN LASERS (BLOCK 1: 0-15 SECONDS)
    // =========================================================================

    private static void DrawPhase2DepthLaser(
        SpriteBatch sb,
        in AbyssDepthLaserSnapshot laser,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = laser.DepthZ;
        if (z <= 0.16f || z >= laser.SpawnDepthZ + 0.05f)
            return;

        Vector2 targetCanvas = Vector2.Transform(laser.TargetWorld - Main.screenPosition, view) + pad;
        Vector2 relFromCenter = targetCanvas - canvasCenter;
        Vector2 projected = canvasCenter + relFromCenter / z;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((laser.SpawnDepthZ - z) / 0.65f, 0f, 1f));
        float passOutFade = z < 0.88f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.20f) / 0.64f, 0f, 1f))
            : 1f;
        float approachIntensity = MathHelper.SmoothStep(0.30f, 1.0f, Math.Clamp(1.15f / Math.Max(0.72f, z), 0f, 1f));
        float alpha = spawnFade * passOutFade * opacity;
        if (alpha <= 0.015f)
            return;

        float planeProximity = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.17f, 0f, 1f);
        float planePeak = Math.Max(planeProximity * planeProximity, laser.PlaneFlash01);

        float invZ = 1f / Math.Max(0.24f, z);
        float coreWidth = 34f * invZ * (1f + 0.36f * planePeak);
        float auraWidth = coreWidth * MathHelper.Lerp(2.65f, 3.60f, planePeak);

        Color darkInk = new(12, 2, 18);
        Color primary, secondary, accentFringe;
        if (laser.ColorKind == 1)
        {
            primary = new Color(46, 208, 255);
            secondary = new Color(134, 92, 255);
            accentFringe = new Color(188, 246, 255);
        }
        else if (laser.ColorKind == 2)
        {
            primary = new Color(255, 28, 86);
            secondary = new Color(255, 198, 96);
            accentFringe = new Color(138, 232, 255);
        }
        else
        {
            primary = new Color(255, 18, 56);
            secondary = new Color(255, 114, 152);
            accentFringe = new Color(255, 214, 128);
        }

        Color coreCol = Color.Lerp(primary, Color.White, MathHelper.SmoothStep(0.20f, 1.0f, approachIntensity + 0.40f * planePeak));

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Vector2 start, end;
        float beamAngle, beamLen;
        if (!laser.IsHorizontal)
        {
            if (projected.X < -auraWidth - 96f || projected.X > canvasSize.X + auraWidth + 96f)
                return;
            start = new Vector2(projected.X, -64f);
            end = new Vector2(projected.X, canvasSize.Y + 64f);
            beamAngle = MathHelper.PiOver2;
            beamLen = canvasSize.Y + 128f;
        }
        else
        {
            if (projected.Y < -auraWidth - 96f || projected.Y > canvasSize.Y + auraWidth + 96f)
                return;
            start = new Vector2(-64f, projected.Y);
            end = new Vector2(canvasSize.X + 64f, projected.Y);
            beamAngle = 0f;
            beamLen = canvasSize.X + 128f;
        }

        Vector2 dir = beamAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float shimmer = 0.88f + 0.12f * MathF.Sin(time * (18f + 16f * planePeak) + laser.Seed);
        float aMain = Math.Clamp(alpha * approachIntensity * shimmer, 0f, 1f);

        sb.Draw(ribbon, start, null, Emission(primary, (0.34f + 0.42f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, auraWidth / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start + perp * (coreWidth * 0.34f), null, Emission(accentFringe, (0.26f + 0.24f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.55f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start - perp * (coreWidth * 0.34f), null, Emission(secondary, (0.26f + 0.24f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.55f) / ribbon.Height), SpriteEffects.None, 0f);

        if (z <= 3.35f)
        {
            float shaderW = Math.Clamp(coreWidth * 0.82f, 5f, 92f);
            DrawAlchemicalBeam(
                sb: sb,
                startWorld: start + Main.screenPosition,
                directionAngle: beamAngle,
                lengthPx: beamLen,
                widthPx: shaderW,
                time: time,
                seed: laser.Seed,
                darkColor: darkInk,
                primaryColor: primary,
                coreColor: Color.Lerp(secondary, Color.White, 0.55f + 0.45f * planePeak),
                opacity: Math.Clamp(aMain * 0.96f, 0f, 1f),
                scrollSpeed: 13.5f + 7.5f * planePeak,
                drawNozzleBloom: false,
                transformMatrix: Matrix.Identity
            );
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
        }

        float coreVis = MathHelper.SmoothStep(0f, 1f, Math.Clamp((3.1f - z) / 2.0f, 0f, 1f));
        if (coreVis > 0.02f)
        {
            sb.Draw(ribbon, start, null, Emission(secondary, (0.64f + 0.30f * planePeak) * coreVis * alpha),
                beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.52f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, start, null, Emission(coreCol, (0.86f + 0.14f * planePeak) * coreVis * alpha),
                beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * (0.24f + 0.24f * planePeak)) / ribbon.Height), SpriteEffects.None, 0f);
        }

        if (z <= 2.95f)
        {
            int ringCount = z > 1.8f ? 5 : 8;
            float ringAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.95f - z) / 1.4f, 0f, 1f)) * aMain;
            float ringFlow = (laser.IsHorizontal ? 760f : 680f) * (1f + 0.45f * planePeak);
            for (int r = 0; r < ringCount; r++)
            {
                float travel = ((time * ringFlow + r * (beamLen / ringCount) + laser.Seed * 37f) % beamLen);
                float u = travel / beamLen;
                float rFade = MathF.Sin(u * MathHelper.Pi) * ringAlpha;
                if (rFade <= 0.02f) continue;

                float diam = coreWidth * (1.85f + 0.55f * planePeak);
                Vector2 rPos = start + dir * travel;
                Vector2 scale25D = new((diam * 0.28f) / shock.Width, diam / shock.Height);
                Color rCol = (r & 1) == 0 ? accentFringe : secondary;

                sb.Draw(shock, rPos, null, Emission(rCol, 0.84f * rFade),
                    beamAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
                sb.Draw(shock, rPos, null, Emission(Color.White, 0.65f * rFade),
                    beamAngle, shockOrig, scale25D * 0.88f, SpriteEffects.None, 0f);
            }
        }

        if (z <= 2.65f)
        {
            float helixAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.65f - z) / 1.15f, 0f, 1f)) * aMain;
            float helixRadius = coreWidth * (0.64f + 0.24f * planePeak);
            const int segs = 22;
            float segStep = beamLen / segs;

            for (int strand = 0; strand < 2; strand++)
            {
                float phaseOff = strand * MathHelper.Pi + laser.Seed;
                Color strandCol = strand == 0 ? secondary : accentFringe;
                Vector2 prev = start;

                for (int s = 0; s <= segs; s++)
                {
                    float dist = s * segStep;
                    float phi = dist * (0.022f / Math.Max(0.45f, invZ * 0.7f)) - time * (16.5f + 8f * planePeak) + phaseOff;
                    float sinPhi = MathF.Sin(phi);
                    float depth = 0.5f + 0.5f * MathF.Cos(phi);
                    Vector2 cur = start + dir * dist + perp * (sinPhi * helixRadius);

                    if (s > 0)
                    {
                        Vector2 d = cur - prev;
                        float l = d.Length();
                        if (l > 0.5f)
                        {
                            float rot = d.ToRotation();
                            float sa = MathHelper.Lerp(0.18f, 0.88f, depth) * helixAlpha;
                            float sw = Math.Clamp(coreWidth * MathHelper.Lerp(0.10f, 0.26f, depth), 1.6f, 14f);
                            sb.Draw(ribbon, prev, null, Emission(strandCol, sa * 0.82f),
                                rot, ribOrig, new Vector2(l / ribbon.Width, sw / ribbon.Height), SpriteEffects.None, 0f);
                            if (depth > 0.55f)
                            {
                                sb.Draw(ribbon, prev, null, Emission(Color.White, sa * 0.76f),
                                    rot, ribOrig, new Vector2(l / ribbon.Width, (sw * 0.36f) / ribbon.Height), SpriteEffects.None, 0f);
                            }
                        }
                    }
                    prev = cur;
                }
            }
        }

        if (z <= 2.55f)
        {
            float boltPresence = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.55f - z) / 1.25f, 0f, 1f));
            float boltOp = Math.Clamp((0.46f * boltPresence + 0.54f * planePeak) * alpha, 0f, 1f);
            float boltThick = Math.Clamp((1.35f + 1.85f * planePeak) * Math.Min(1.6f, invZ), 1.2f, 5.2f);
            float boltDisp = Math.Clamp((9f + 18f * planePeak) * Math.Min(1.5f, invZ), 6f, 38f);

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: start,
                endScreenPos: end,
                seed: MathF.Floor(time * (22f + 10f * planePeak)) * 2.7f + laser.Seed * 11.3f,
                thicknessPx: boltThick,
                maxDisplacementPx: boltDisp,
                opacity: boltOp,
                darkShadowColor: darkInk,
                primaryGlowColor: planePeak > 0.25f ? accentFringe : primary,
                coreColor: Color.White,
                spawnBranches: planePeak > 0.30f
            );
        }

        int nodeCount = z > 2.0f ? 3 : 6;
        for (int n = 0; n < nodeCount; n++)
        {
            float u = ((n + 0.5f) / nodeCount + time * (0.48f + 0.32f * invZ) + laser.Seed * 0.13f) % 1f;
            Vector2 np = start + dir * (beamLen * u);
            float nf = MathF.Sin(u * MathHelper.Pi) * aMain;
            float nSize = Math.Clamp(26f * invZ * (1f + 0.55f * planePeak), 7f, 78f);

            sb.Draw(bloom, np, null, Emission(primary, 0.38f * nf),
                0f, bloomOrig, (nSize * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, np, null, Emission(accentFringe, 0.90f * nf),
                beamAngle, diamOrig, new Vector2((nSize * 1.55f) / diamond.Width, (nSize * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, np, null, Emission(Color.White, 0.98f * nf),
                beamAngle + MathHelper.PiOver2, diamOrig, new Vector2((nSize * 0.92f) / diamond.Width, (nSize * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        }

        float nozzleVis = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.3f - z) / 1.3f, 0f, 1f)) * alpha;
        if (nozzleVis > 0.04f)
        {
            Vector2 edgeA = !laser.IsHorizontal ? new Vector2(projected.X, 14f) : new Vector2(14f, projected.Y);
            Vector2 edgeB = !laser.IsHorizontal ? new Vector2(projected.X, canvasSize.Y - 14f) : new Vector2(canvasSize.X - 14f, projected.Y);
            float flareLen = Math.Clamp((58f + 98f * planePeak) * Math.Min(1.5f, invZ), 28f, 185f);
            float flareThick = Math.Clamp((6.5f + 10.5f * planePeak) * Math.Min(1.4f, invZ), 3.5f, 22f);

            for (int e = 0; e < 2; e++)
            {
                Vector2 ep = e == 0 ? edgeA : edgeB;
                sb.Draw(bloom, ep, null, Emission(primary, (0.45f + 0.40f * planePeak) * nozzleVis),
                    0f, bloomOrig, (flareLen * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(accentFringe, 0.92f * nozzleVis),
                    beamAngle + MathHelper.PiOver2, diamOrig, new Vector2(flareLen / diamond.Width, flareThick / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(Color.White, 0.98f * nozzleVis),
                    beamAngle + MathHelper.PiOver2, diamOrig, new Vector2((flareLen * 0.72f) / diamond.Width, (flareThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(Color.White, 0.84f * nozzleVis),
                    beamAngle, diamOrig, new Vector2((flareLen * 0.65f) / diamond.Width, (flareThick * 0.38f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        if (planePeak > 0.18f)
        {
            float sparkSpan = Math.Clamp(115f * planePeak * invZ, 44f, 195f);
            for (int k = 0; k < 4; k++)
            {
                float u = (k + 0.5f) / 4f;
                Vector2 sp = start + dir * (beamLen * u);
                sb.Draw(needle, sp, null, Emission(Color.White, 0.72f * planePeak * alpha),
                    beamAngle + MathHelper.PiOver2, needleOrig, new Vector2(sparkSpan / needle.Width, (7f * planePeak) / needle.Height), SpriteEffects.None, 0f);
                sb.Draw(needle, sp, null, Emission(Color.White, 0.72f * planePeak * alpha),
                    beamAngle - MathHelper.PiOver2, needleOrig, new Vector2(sparkSpan / needle.Width, (7f * planePeak) / needle.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawPhase2LaserIntersections(
        SpriteBatch sb,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        if (lasers.Length < 2)
            return;

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        for (int v = 0; v < lasers.Length; v++)
        {
            ref readonly AbyssDepthLaserSnapshot vl = ref lasers[v];
            if (vl.IsHorizontal || vl.DepthZ > 1.38f || vl.DepthZ < 0.42f) continue;

            float vx = canvasCenter.X + (Vector2.Transform(vl.TargetWorld - Main.screenPosition, view).X + pad.X - canvasCenter.X) / vl.DepthZ;
            if (vx < 0f || vx > canvasSize.X) continue;

            for (int h = 0; h < lasers.Length; h++)
            {
                ref readonly AbyssDepthLaserSnapshot hl = ref lasers[h];
                if (!hl.IsHorizontal || hl.DepthZ > 1.38f || hl.DepthZ < 0.42f) continue;
                if (MathF.Abs(vl.DepthZ - hl.DepthZ) > 0.36f) continue;

                float hy = canvasCenter.Y + (Vector2.Transform(hl.TargetWorld - Main.screenPosition, view).Y + pad.Y - canvasCenter.Y) / hl.DepthZ;
                if (hy < 0f || hy > canvasSize.Y) continue;

                float zMatch = 1f - MathF.Abs(vl.DepthZ - hl.DepthZ) / 0.36f;
                float a = Math.Clamp(zMatch * opacity, 0f, 1f);
                if (a <= 0.08f) continue;

                Vector2 pt = new(vx, hy);
                float sz = 44f + 38f * zMatch;
                float spin = time * 2.2f + v + h;

                sb.Draw(bloom, pt, null, Emission(new Color(188, 224, 255), 0.55f * a),
                    0f, bloomOrig, (sz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(new Color(255, 198, 128), 0.90f * a),
                    spin, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(new Color(255, 198, 128), 0.90f * a),
                    spin + MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    0f, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // PHASE 2 ATTACK 2: 5-LAYER 3D STARFALL & SIDE-VIEW CYLINDRICAL TORNADO
    // =========================================================================

    private static void GetShootingStarPalette(byte colorKind, out Color outerGlow, out Color midTrail, out Color coreCol)
    {
        switch (colorKind)
        {
            case 1: // Electric Celestial Azure
                outerGlow = new Color(46, 178, 255);
                midTrail = new Color(148, 232, 255);
                coreCol = new Color(246, 253, 255);
                break;
            case 2: // Vivid Rose-Crimson
                outerGlow = new Color(255, 42, 102);
                midTrail = new Color(255, 148, 186);
                coreCol = new Color(255, 244, 248);
                break;
            case 3: // Pure Starlight Lavender-White
                outerGlow = new Color(172, 134, 255);
                midTrail = new Color(224, 212, 255);
                coreCol = Color.White;
                break;
            case 4: // Pure Radiant White (Background / Atmospheric Depth Stars!)
                outerGlow = new Color(204, 224, 255);
                midTrail = new Color(242, 248, 255);
                coreCol = Color.White;
                break;
            case 5: // Blazing Combat Crimson (EXCLUSIVELY Damaging Player-Plane Stars!)
                outerGlow = new Color(255, 14, 46);
                midTrail = new Color(255, 68, 102);
                coreCol = new Color(255, 228, 234);
                break;
            default: // Warm Gargantua Solar Gold
                outerGlow = new Color(255, 134, 34);
                midTrail = new Color(255, 218, 124);
                coreCol = new Color(255, 252, 236);
                break;
        }
    }

    /// <summary>
    /// Полукруглые вихревые потоки боковой стенки смерча, проносящиеся СПРАВА НАЛЕВО
    /// с дугообразным изгибом (вид ИЗНУТРИ торнадо сбоку, а не сверху!).
    /// </summary>
    private static void DrawPhase2TornadoWallStreams(
        SpriteBatch sb,
        Vector2 canvasSize,
        float tornadoIntensity,
        float opacity,
        float time)
    {
        float tInt = Math.Clamp(tornadoIntensity, 0f, 1f);
        float op = Math.Clamp(opacity, 0f, 1f);
        if (tInt <= 0.01f || op <= 0.01f)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        const int streamCount = 12;
        for (int b = 0; b < streamCount; b++)
        {
            float yNorm = (b + 0.5f) / streamCount;
            float baseY = canvasSize.Y * MathHelper.Lerp(0.06f, 0.94f, yNorm);
            float speed = (0.78f + 0.34f * Hash01(b * 13.7f)) * (0.85f + 0.35f * (1f - MathF.Abs(yNorm - 0.5f) * 2f));
            float phase = (time * speed + Hash01(b * 29.1f)) % 1f;

            // Полосы улетают ВВЕРХ-ВЛЕВО с лёгким спиральным закрутом (восходящий белый вихрь!)
            float spanX = canvasSize.X + 760f;
            float headX = (canvasSize.X + 360f) - phase * spanX;
            float arcLen = MathHelper.Lerp(340f, 680f, Hash01(b * 41.3f));

            Color bandCol = (b % 2 == 0) ? new Color(240, 246, 255) : new Color(202, 222, 248);

            const int segs = 10;
            Vector2 EvalArcPt(float x)
            {
                float nx = (x / Math.Max(1f, canvasSize.X)) * 2f - 1f;
                // Восходящий наклон вверх-влево + плавный спиральный закрут вихря!
                float liftUp = (x - canvasSize.X * 0.5f) * 0.36f;
                float curlOffset = (nx * nx - 0.35f) * 84f * (yNorm < 0.5f ? -1f : 1f);
                float wave = MathF.Sin(x * 0.0052f + time * 5.2f + b * 1.7f) * 18f;
                return new Vector2(x, baseY + liftUp + curlOffset + wave);
            }

            Vector2 prev = EvalArcPt(headX);
            for (int s = 1; s <= segs; s++)
            {
                float u = s / (float)segs;
                float x = headX + u * arcLen;
                Vector2 cur = EvalArcPt(x);
                Vector2 d = cur - prev;
                float len = d.Length();
                if (len > 1f)
                {
                    float env = MathF.Sin(u * MathHelper.Pi);
                    float a = env * 0.19f * tInt * op;
                    float thick = MathHelper.Lerp(10f, 24f, Hash01(b * 7.1f)) * (0.45f + 0.55f * env);
                    float rot = d.ToRotation();
                    sb.Draw(ribbon, prev, null, Emission(bandCol, a),
                        rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, thick / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prev, null, Emission(Color.White, a * 0.38f),
                        rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, (thick * 0.24f) / ribbon.Height), SpriteEffects.None, 0f);
                }
                prev = cur;
            }
        }
    }


    /// <summary>
    /// Чистая визуальная подсказка высоты пролёта боевых белых звёзд в торнадо:
    /// пока боевая звезда выворачивает справа и летит в плоскость игрока (z -> 1.0),
    /// на её точной высоте Y прорисовывается тонкая белая траектория и острый блик-индикатор у правого края,
    /// чтобы игрок мог спокойно прочитать высоту и занять безопасный карман!
    /// </summary>
    private static void DrawPhase2TornadoHeightCues(
        SpriteBatch sb,
        ReadOnlySpan<AbyssShootingStarSnapshot> stars,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color crimsonCue = new(255, 28, 68);
        Color crimsonCore = new(255, 198, 212);

        for (int i = 0; i < stars.Length; i++)
        {
            ref readonly AbyssShootingStarSnapshot st = ref stars[i];
            if (st.TornadoCueStrength <= 0.02f)
                continue;

            float cue = Math.Clamp(st.TornadoCueStrength * opacity, 0f, 1f);
            float yCanvas = Vector2.Transform(new Vector2(st.HeadWorld.X, st.TornadoPassWorldY) - Main.screenPosition, view).Y + pad.Y;
            if (yCanvas < -40f || yCanvas > canvasSize.Y + 40f)
                continue;

            float pulse = 0.82f + 0.18f * MathF.Sin(time * 16f + st.Seed);

            float lineLen = canvasSize.X * MathHelper.Lerp(0.36f, 0.78f, cue);
            Vector2 rightEdge = new(canvasSize.X - 18f, yCanvas);
            sb.Draw(ribbon, rightEdge, null, Emission(crimsonCue, 0.18f * cue * pulse),
                MathHelper.Pi, ribOrig, new Vector2(lineLen / ribbon.Width, (12f * cue) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, rightEdge, null, Emission(crimsonCore, 0.42f * cue * pulse),
                MathHelper.Pi, ribOrig, new Vector2((lineLen * 0.82f) / ribbon.Width, (2.2f + 1.2f * cue) / ribbon.Height), SpriteEffects.None, 0f);

            Vector2 markerPos = new(canvasSize.X - 42f, yCanvas);
            float starSz = MathHelper.Lerp(22f, 42f, cue) * pulse;
            sb.Draw(bloom, markerPos, null, Emission(crimsonCue, 0.44f * cue),
                0f, bloomOrig, (starSz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, markerPos, null, Emission(crimsonCue, 0.96f * cue),
                0f, diamOrig, new Vector2((starSz * 1.45f) / diamond.Width, (starSz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, markerPos, null, Emission(crimsonCore, 0.96f * cue),
                MathHelper.PiOver2, diamOrig, new Vector2((starSz * 0.95f) / diamond.Width, (starSz * 0.15f) / diamond.Height), SpriteEffects.None, 0f);

            DrawMinaRefugeChevron(sb, markerPos - new Vector2(18f + 8f * MathF.Sin(time * 12f + st.Seed), 0f), -Vector2.UnitX, 11f, 0.78f * cue);
        }
    }

    /// <summary>
    /// Крупная, бритвенно-острая 3D падающая / вихревая звезда (5 слоёв глубины, БЕЗ круга в центре!)
    /// с мягким рассеивающимся 3D-трейлом, проецируемым по реальным (X, Y, Z) точкам истории!
    /// </summary>
    private static void DrawPhase2ShootingStar3D(
        SpriteBatch sb,
        in AbyssShootingStarSnapshot st,
        ReadOnlySpan<Vector3> trailBuffer,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = st.DepthZ;
        if (z <= Phase2NearClipZ || z > 4.65f)
            return;

        float aBase = Math.Clamp(st.Alpha * opacity, 0f, 1f);
        if (aBase <= 0.015f)
            return;

        Vector2 headSc = ProjectWorldPoint3D(st.HeadWorld, z, canvasCenter, view, pad);
        if (headSc.X < -420f || headSc.X > canvasSize.X + 420f || headSc.Y < -420f || headSc.Y > canvasSize.Y + 420f)
            return;

        // Атмосферная глубина: дальние слои чуть мягче и глубже, плоскость игрока z=1.0 максимальна,
        // ультра-ближние слои у камеры (z < 0.65) слегка растворяются в боке-дымке!
        float depthFade = MathHelper.SmoothStep(0.32f, 1.0f, Math.Clamp(1.45f / Math.Max(0.85f, z), 0f, 1f));
        float nearFade = z < 0.62f
            ? MathHelper.SmoothStep(0.18f, 1.0f, Math.Clamp((z - Phase2NearClipZ) / 0.40f, 0f, 1f))
            : 1f;
        float aStar = Math.Clamp(aBase * depthFade * nearFade, 0f, 1f);
        if (aStar <= 0.015f)
            return;

        // Звёзды в боевой плоскости игрока (z ~ 1.0) горят ещё чётче и контрастнее!
        float planeProximity = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.24f, 0f, 1f);

        GetShootingStarPalette(st.ColorKind, out Color outerGlow, out Color midTrail, out Color coreCol);

        float invZ = 1f / Math.Max(0.28f, z);
        // Увеличенный масштаб звёзд + живой перспективный параллакс 1/z!
        float sz = Math.Clamp(44f * st.SizeScale * invZ, 11f, 138f);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        // 1. Мягкий рассеивающийся 3D-трейл по реальным 3D-координатам (X, Y, Z)
        int tStart = st.TrailStartIdx;
        int tCount = st.TrailCount;
        float headDirRot = st.Velocity.LengthSquared() > 0.25f ? st.Velocity.ToRotation() : 0f;

        if (tCount >= 2 && tStart >= 0 && tStart + tCount <= trailBuffer.Length)
        {
            Vector2 prevSc = headSc;
            for (int k = 1; k < tCount; k++)
            {
                Vector3 tp = trailBuffer[tStart + k];
                if (tp.Z <= Phase2NearClipZ)
                    break;

                float frac = k / (float)(tCount - 1);
                float inv = 1f - frac;
                Vector2 curSc = ProjectWorldPoint3D(new Vector2(tp.X, tp.Y), tp.Z, canvasCenter, view, pad);
                Vector2 delta = curSc - prevSc;
                float len = delta.Length();

                if (k == 1 && len > 0.5f)
                    headDirRot = (prevSc - curSc).ToRotation();

                if (len > 0.5f && len < 620f)
                {
                    float rot = delta.ToRotation();
                    float segInvZ = 1f / Math.Max(0.28f, tp.Z);
                    float localSz = Math.Clamp(44f * st.SizeScale * segInvZ, 10f, 138f);

                    float hazeFade = MathF.Pow(inv, 1.48f) * aStar;
                    float coreFade = MathF.Pow(inv, 2.05f) * aStar;
                    float hazeWidth = localSz * MathHelper.Lerp(0.88f, 1.48f, frac * 0.65f) * (0.42f + 0.58f * inv);
                    float midWidth = localSz * 0.44f * MathF.Pow(inv, 0.72f);
                    float innerWidth = localSz * 0.17f * MathF.Pow(inv, 1.05f);

                    sb.Draw(ribbon, prevSc, null, Emission(outerGlow, 0.30f * hazeFade),
                        rot, ribOrig, new Vector2((len + 6f) / ribbon.Width, hazeWidth / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(midTrail, 0.54f * coreFade),
                        rot, ribOrig, new Vector2((len + 4f) / ribbon.Width, midWidth / ribbon.Height), SpriteEffects.None, 0f);

                    if (frac < 0.74f)
                    {
                        sb.Draw(ribbon, prevSc, null, Emission(coreCol, 0.84f * coreFade),
                            rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, innerWidth / ribbon.Height), SpriteEffects.None, 0f);
                    }

                    // Мягкие облачка звёздного тумана + осыпающиеся мелкие крестовые искры вдоль хвоста
                    if ((k & 1) == 1)
                    {
                        Vector2 midPt = 0.5f * (prevSc + curSc);
                        float drift = MathF.Sin(time * 4.8f + st.Seed + k * 1.9f) * (4f + 8f * frac) * Math.Min(1.6f, segInvZ);
                        Vector2 perp = new(-MathF.Sin(rot), MathF.Cos(rot));
                        float puffD = localSz * MathHelper.Lerp(0.95f, 1.95f, frac);
                        sb.Draw(bloom, midPt + perp * drift, null, Emission(outerGlow, 0.17f * hazeFade),
                            0f, bloomOrig, puffD / bloom.Width, SpriteEffects.None, 0f);

                        if (k >= 2 && k <= tCount - 2 && localSz >= 18f)
                        {
                            float sparkSz = (8.5f + 5.5f * inv) * Math.Min(1.5f, st.SizeScale * segInvZ);
                            Vector2 spPos = midPt - perp * (drift * 1.30f);
                            float spRot = time * 2.8f + k + st.Seed;
                            sb.Draw(diamond, spPos, null, Emission(coreCol, 0.72f * hazeFade),
                                spRot, diamOrig, new Vector2(sparkSz / diamond.Width, (sparkSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                            sb.Draw(diamond, spPos, null, Emission(coreCol, 0.72f * hazeFade),
                                spRot + MathHelper.PiOver2, diamOrig, new Vector2(sparkSz / diamond.Width, (sparkSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                        }
                    }
                }
                prevSc = curSc;
            }
        }

        // 2. Крупная острая 8-лучевая звезда-голова (БЕЗ КРУГА / КОЛЬЦА В ЦЕНТРЕ!)
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 15f + st.Seed);
        float diagRot = time * 1.35f + st.Seed;
        if (st.ColorKind == 5)
        {
            // Контрастная тёмная инк-подложка под БОЕВОЙ красной звездой — читается даже поверх белой бури!
            sb.Draw(bloom, headSc, null, Surface(new Color(14, 0, 12), 0.62f * aStar),
                0f, bloomOrig, (sz * 1.55f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // Мягкое воздушное свечение вокруг (никакого жёсткого кольца!)
        sb.Draw(bloom, headSc, null, Emission(outerGlow, (0.34f + 0.14f * planeProximity) * aStar * pulse),
            0f, bloomOrig, (sz * 2.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headSc, null, Emission(midTrail, 0.44f * aStar * pulse),
            0f, bloomOrig, (sz * 0.92f) / bloom.Width, SpriteEffects.None, 0f);

        // Вторичные диагональные тонкие лучи
        sb.Draw(diamond, headSc, null, Emission(midTrail, 0.84f * aStar),
            diagRot + MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.12f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(midTrail, 0.84f * aStar),
            diagRot - MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.12f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);

        // Главный крупный крест-вспышка (длинная игла вдоль полёта + острая поперечная)
        sb.Draw(diamond, headSc, null, Emission(outerGlow, 0.96f * aStar),
            headDirRot, diamOrig, new Vector2((sz * 2.25f) / diamond.Width, (sz * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(outerGlow, 0.96f * aStar),
            headDirRot + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.58f) / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);

        // Бело-горячие лезвия внутри креста
        sb.Draw(diamond, headSc, null, Emission(coreCol, 1.0f * aStar),
            headDirRot, diamOrig, new Vector2((sz * 1.52f) / diamond.Width, (sz * 0.11f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(coreCol, 1.0f * aStar),
            headDirRot + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.08f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);

        // Точечный белый блик ровно в перекрестии
        sb.Draw(diamond, headSc, null, Emission(Color.White, 1.0f * aStar),
            0f, diamOrig, new Vector2((sz * 0.48f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // PHASE 2 DUEL CHOREOGRAPHY RENDERING (v53):
    //   1) Ballistic 3D Crimson Cross diving through depth -> Blinding WHITE flash!
    //   2) Gargantua Rift Cuts (anchored straight out of the black hole!)
    //   3) Diegetic Rhythm Break Sigils (4 rotating diamond slots around Mina!)
    // =========================================================================

    private static void DrawPhase2AmbushVanishPop(
        SpriteBatch sb,
        Vector2 vanishWorld,
        float flash01,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        float f = Math.Clamp(flash01, 0f, 1f);
        Vector2 sc = Vector2.Transform(vanishWorld - Main.screenPosition, view) + pad;
        if (sc.X < -220f || sc.X > canvasSize.X + 220f || sc.Y < -220f || sc.Y > canvasSize.Y + 220f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color crimson = new(255, 24, 62);
        float a = f * opacity;
        float collapseD = MathHelper.Lerp(26f, 128f, f);

        sb.Draw(bloom, sc, null, Surface(new Color(8, 0, 12), 0.72f * a),
            0f, bloomOrig, (collapseD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(crimson, 0.88f * a),
            (1f - f) * 2.4f, shockOrig, collapseD / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(crimson, 0.96f * a),
            0f, diamOrig, new Vector2((collapseD * 1.65f) / diamond.Width, (10f * f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(Color.White, 0.98f * a),
            MathHelper.PiOver2, diamOrig, new Vector2((collapseD * 1.05f) / diamond.Width, (6f * f) / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует летящий по 3D баллистической дуге красный крест Мины (с Z-перспективой 1/z):
    /// - В глубине (z ~ 3.2 -> 1.6): сочный, острый алый звёздный крест с лёгким шлейфом
    ///   затухающих баллистических искр-эхо вдоль 3D-параболы;
    /// - Почти на финальном слое (WhiteFlash01 -> 1.0): ослепительно вспыхивает ЧИСТО БЕЛЫМ
    ///   с бритвенным `DrawSharpCrossFlare` и сходящимся кольцом — чёткий сигнал «ДЭШ СЕЙЧАС!».
    /// </summary>
    /// <summary>
    /// Рисует баллистическую алую звезду Мины в 3D-перспективе (1/z):
    /// - Насыщенный алый цвет + чёрная инк-подложка (не выцветает поверх белых лазеров и Гаргантюа!);
    /// - Агрессивный контрастный стробоскоп при подлёте (резкие скачки размера и яркости алый <-> тёмно-багровый);
    /// - Перед финальным слоем (wf -> 1.0): ослепительная белая вспышка «ДАВАЙ ДЭШ!».
    /// </summary>
    private static void DrawPhase2BallisticZCross(
        SpriteBatch sb,
        in AbyssZAmbushSnapshot ambush,
        ReadOnlySpan<Vector3> ballisticTrail,
        Vector2 vpCenter,
        Vector2 vpSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = Math.Max(0.45f, ambush.DepthZ);
        Vector2 sc = ProjectWorldPoint3D(ambush.CrossWorld, z, vpCenter, view, pad);
        if (sc.X < -380f || sc.X > vpSize.X + 380f || sc.Y < -380f || sc.Y > vpSize.Y + 380f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float wf = Math.Clamp(ambush.WhiteFlash01, 0f, 1f);
        float sf = Math.Clamp(ambush.SpawnFlash01, 0f, 1f);
        float invZ = 1f / z;
        float approach01 = Math.Clamp((4.65f - z) / 3.65f, 0f, 1f);

        // Полная читаемая яркость уже из самой глубины!
        float depthPresence = MathHelper.SmoothStep(0.62f, 1.0f, Math.Clamp((4.95f - z) / 1.80f, 0f, 1f));
        float a = Math.Clamp(Math.Max(depthPresence, sf) * opacity, 0f, 1f);

        // СИЛЬНОЕ АЛОЕ МЕЛЬКАНИЕ (СТРОБОСКОП) ПРИ ПОДЛЁТЕ:
        // частота ускоряется с 26 до 68 рад/с, резкая контрастная волна [0..1] между тёмно-багровым и ослепительно-алым!
        float strobeFreq = MathHelper.Lerp(26f, 68f, approach01);
        float strobeRaw = MathF.Sin(time * strobeFreq);
        float strobe01 = strobeRaw >= 0f ? 1f : 0f;
        float strobeSmooth = 0.5f + 0.5f * MathF.Tanh(strobeRaw * 3.2f);
        float strobeStrength = MathHelper.Lerp(0.35f, 1.0f, approach01);

        Color darkInk = new(10, 0, 12);
        Color deepScarlet = new(215, 6, 36);
        Color blazingCrimson = new(255, 16, 52);
        Color hotScarletCore = new(255, 118, 142);

        // Во время всего полёта (и начальной вспышки!) — НАСЫЩЕННО АЛАЯ; белой становится ТОЛЬКО на финальной вспышке wf!
        Color baseCrimson = Color.Lerp(deepScarlet, blazingCrimson, strobeSmooth);
        Color mainCol = Color.Lerp(baseCrimson, Color.White, wf);
        Color glowCol = Color.Lerp(new Color(255, 12, 46), new Color(235, 248, 255), wf);
        Color coreCol = Color.Lerp(Color.Lerp(blazingCrimson, hotScarletCore, strobeSmooth), Color.White, wf);

        // 1. Контрастный алый 3D баллистический шлейф за звездой (с тёмной подложкой, чтобы был виден на белом!)
        if (ballisticTrail.Length >= 2)
        {
            Vector2 prevSc = sc;
            for (int k = 1; k < ballisticTrail.Length; k++)
            {
                Vector3 tp = ballisticTrail[k];
                if (tp.Z <= 0.25f) break;

                Vector2 curSc = ProjectWorldPoint3D(new Vector2(tp.X, tp.Y), tp.Z, vpCenter, view, pad);
                Vector2 seg = curSc - prevSc;
                float segLen = seg.Length();
                float frac = k / (float)ballisticTrail.Length;
                float invF = 1f - frac;
                float tInvZ = 1f / Math.Max(0.45f, tp.Z);

                if (segLen > 1f && segLen < 480f)
                {
                    float segRot = seg.ToRotation();
                    float wLine = Math.Clamp(15f * tInvZ * invF, 2.8f, 24f);
                    float aSeg = invF * invF * 0.72f * a;

                    // Чёрно-багровая подложка под шлейфом (режет белые лазеры!)
                    sb.Draw(ribbon, prevSc, null, Surface(darkInk, aSeg * 0.65f),
                        segRot, ribOrig, new Vector2((segLen + 4f) / ribbon.Width, (wLine * 2.8f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(mainCol, aSeg),
                        segRot, ribOrig, new Vector2((segLen + 3f) / ribbon.Width, (wLine * 2.1f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(coreCol, aSeg * 0.85f),
                        segRot, ribOrig, new Vector2((segLen + 2f) / ribbon.Width, (wLine * 0.58f) / ribbon.Height), SpriteEffects.None, 0f);
                }

                if ((k & 1) == 1)
                {
                    float echoSz = Math.Clamp(42f * tInvZ * invF, 8f, 56f);
                    float echoA = invF * invF * 0.58f * a;
                    sb.Draw(diamond, curSc, null, Emission(mainCol, echoA),
                        ambush.CrossSpinAngle, diamOrig, new Vector2(echoSz / diamond.Width, (echoSz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, curSc, null, Emission(mainCol, echoA),
                        ambush.CrossSpinAngle + MathHelper.PiOver2, diamOrig, new Vector2(echoSz / diamond.Width, (echoSz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                }

                prevSc = curSc;
            }
        }

        // 2. Главная баллистическая АЛАЯ ЗВЕЗДА с резким стробоскопом и +25% ростом при приближении!
        float strobeScale = MathHelper.Lerp(1.0f, MathHelper.Lerp(0.74f, 1.36f, strobeSmooth), strobeStrength);
        float nearGrowth = MathF.Pow(invZ, 1.32f);
        float crossLen = Math.Clamp(235f * nearGrowth * (1f + 0.58f * wf), 32f, 440f) * strobeScale;
        float crossThick = Math.Clamp(30f * nearGrowth * (1f + 0.42f * wf), 4.6f, 54f) * MathHelper.Lerp(0.84f, 1.24f, strobeSmooth);
        float rot = ambush.CrossSpinAngle;

        // ЧЁРНО-БАГРОВАЯ ИНК-ПОДЛОЖКА (Surface): физически затемняет белые лазеры под звездой,
        // поэтому алый крест остаётся предельно контрастным даже прямо на белом фоне!
        sb.Draw(bloom, sc, null, Surface(darkInk, (0.62f + 0.24f * (1f - strobeSmooth)) * a),
            0f, bloomOrig, (crossLen * 1.18f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(darkInk, 0.85f * a),
            rot, diamOrig, new Vector2((crossLen * 1.34f) / diamond.Width, (crossThick * 1.55f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(darkInk, 0.85f * a),
            rot + MathHelper.PiOver2, diamOrig, new Vector2((crossLen * 1.34f) / diamond.Width, (crossThick * 1.55f) / diamond.Height), SpriteEffects.None, 0f);

        // Мощный алый ореол стробоскопа
        sb.Draw(bloom, sc, null, Emission(glowCol, MathHelper.Lerp(0.42f, 0.96f, strobeSmooth) * a),
            0f, bloomOrig, (crossLen * 1.58f) / bloom.Width, SpriteEffects.None, 0f);

        // Вторичные диагональные алые лезвия
        sb.Draw(diamond, sc, null, Emission(mainCol, 0.82f * a),
            rot + MathHelper.PiOver4, diamOrig, new Vector2((crossLen * 0.66f) / diamond.Width, (crossThick * 0.58f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(mainCol, 0.82f * a),
            rot - MathHelper.PiOver4, diamOrig, new Vector2((crossLen * 0.66f) / diamond.Width, (crossThick * 0.58f) / diamond.Height), SpriteEffects.None, 0f);

        // Главные 4-лучевые алые лезвия
        sb.Draw(diamond, sc, null, Emission(mainCol, 1.0f * a),
            rot, diamOrig, new Vector2((crossLen * 1.28f) / diamond.Width, crossThick / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(mainCol, 1.0f * a),
            rot + MathHelper.PiOver2, diamOrig, new Vector2((crossLen * 1.28f) / diamond.Width, crossThick / diamond.Height), SpriteEffects.None, 0f);

        // Горячее мерцающее ядро
        sb.Draw(diamond, sc, null, Emission(coreCol, (0.72f + 0.28f * strobe01) * a),
            rot, diamOrig, new Vector2((crossLen * 0.82f) / diamond.Width, (crossThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(coreCol, (0.72f + 0.28f * strobe01) * a),
            rot + MathHelper.PiOver2, diamOrig, new Vector2((crossLen * 0.82f) / diamond.Width, (crossThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);

        // На пиках алого стробоскопа при подлёте (до финальной белой вспышки) — вспыхивает острое алое кольцо!
        if (wf < 0.25f && approach01 > 0.20f && strobe01 > 0.5f)
        {
            float stRing = Math.Clamp(crossLen * 0.92f, 36f, 290f);
            sb.Draw(shock, sc, null, Emission(blazingCrimson, 0.86f * approach01 * a),
                rot * 1.5f, shockOrig, stRing / shock.Width, SpriteEffects.None, 0f);
        }

        // 3a. ОГРОМНАЯ ЯРКО-КРАСНАЯ НАЧАЛЬНАЯ ВСПЫШКА СПАВНА (если z <= 1.05)
        if (sf > 0.02f)
            DrawPhase2BallisticCrimsonSpawnBurst(sb, sc, sf, rot, opacity);

        // 3b. МОМЕНТ БЕЛОЙ ВСПЫШКИ ПЕРЕД ФИНАЛЬНЫМ СЛОЕМ («ДАВАЙ ДЭШ!»)
        if (wf > 0.04f)
        {
            float ringD = MathHelper.Lerp(285f, 108f, wf) * nearGrowth;
            sb.Draw(shock, sc, null, Emission(Color.White, 0.96f * wf * opacity),
                rot * 1.6f, shockOrig, Math.Max(42f, ringD) / shock.Width, SpriteEffects.None, 0f);

            DrawSharpCrossFlare(
                screenPos: sc,
                forwardRotation: 0f,
                progress: 0.14f,
                maxLengthPx: Math.Clamp(388f * nearGrowth * (0.65f + 0.55f * wf), 96f, 550f),
                maxThicknessPx: Math.Clamp(28f * nearGrowth * wf + 5f, 6f, 38f),
                darkColor: darkInk,
                glowColor: new Color(218, 242, 255),
                coreColor: Color.White,
                opacity: wf * opacity,
                crossRatio: 0.72f
            );

            sb.Draw(bloom, sc, null, Emission(Color.White, 0.80f * wf * opacity),
                0f, bloomOrig, (crossLen * 0.96f) / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Огромная ярко-красная вспышка в месте появления баллистической звезды Мины:
    /// чёрная инк-подложка + двойное алое кольцо + гигантский красный CrossFlare (до 360 px)!
    /// </summary>
    private static void DrawPhase2BallisticCrimsonSpawnBurst(
        SpriteBatch sb,
        Vector2 sc,
        float sf,
        float rot,
        float opacity)
    {
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkInk = new(10, 0, 12);
        Color vividRed = new(255, 14, 44);
        Color hotRed = new(255, 88, 114);
        float a = Math.Clamp(sf * opacity, 0f, 1f);

        // Тёмный контрастный круг за вспышкой — пробивает даже сплошные белые лазеры!
        sb.Draw(bloom, sc, null, Surface(darkInk, 0.72f * a),
            0f, bloomOrig, (240f * sf + 70f) / bloom.Width, SpriteEffects.None, 0f);

        // Массивный ярко-красный ореол
        sb.Draw(bloom, sc, null, Emission(vividRed, 0.94f * a),
            0f, bloomOrig, (290f * sf + 85f) / bloom.Width, SpriteEffects.None, 0f);

        // Двойное расходящееся + сжимающееся алое кольцо
        float outerRingD = MathHelper.Lerp(350f, 88f, sf);
        float innerRingD = MathHelper.Lerp(110f, 250f, sf);
        sb.Draw(shock, sc, null, Emission(vividRed, 0.98f * a),
            rot * 2.2f, shockOrig, outerRingD / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(hotRed, 0.88f * a),
            -rot * 1.8f, shockOrig, innerRingD / shock.Width, SpriteEffects.None, 0f);

        // Гигантский острый ярко-красный крест-вспышка
        DrawSharpCrossFlare(
            screenPos: sc,
            forwardRotation: 0f,
            progress: 0.14f,
            maxLengthPx: 360f * (0.48f + 0.65f * sf),
            maxThicknessPx: 22f * sf + 4.5f,
            darkColor: darkInk,
            glowColor: vividRed,
            coreColor: hotRed,
            opacity: a,
            crossRatio: 0.82f
        );

        // Диагональные алые спицы вспышки
        float diagLen = 230f * (0.45f + 0.65f * sf);
        float diagTh = 14f * sf + 3f;
        sb.Draw(diamond, sc, null, Emission(vividRed, 0.92f * a),
            MathHelper.PiOver4, diamOrig, new Vector2(diagLen / diamond.Width, diagTh / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(vividRed, 0.92f * a),
            -MathHelper.PiOver4, diamOrig, new Vector2(diagLen / diamond.Width, diagTh / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Передний оверлей читаемости баллистической звезды (пока z > 1.05):
    /// гарантирует, что огромная красная вспышка спавна, стробоскоп-мелькание и финальная белая вспышка
    /// НИКОГДА не потеряются за 50 белыми лазерами коридора или ярким ореолом Гаргантюа!
    /// </summary>
    private static void DrawPhase2BallisticForegroundOverlay(
        SpriteBatch sb,
        in AbyssZAmbushSnapshot ambush,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = Math.Max(1.05f, ambush.DepthZ);
        Vector2 sc = ProjectWorldPoint3D(ambush.CrossWorld, z, canvasCenter, view, pad);
        if (sc.X < -380f || sc.X > canvasSize.X + 380f || sc.Y < -380f || sc.Y > canvasSize.Y + 380f)
            return;

        float sf = Math.Clamp(ambush.SpawnFlash01, 0f, 1f);
        float wf = Math.Clamp(ambush.WhiteFlash01, 0f, 1f);
        float rot = ambush.CrossSpinAngle;

        // 1. Огромная красная вспышка спавна — строго ПОВЕРХ всех белых лазеров!
        if (sf > 0.02f)
            DrawPhase2BallisticCrimsonSpawnBurst(sb, sc, sf, rot, opacity);

        // 2. Чёткий контрастный алый стробоскоп-крест поверх белых лучей при подлёте!
        float invZ = 1f / z;
        float approach01 = Math.Clamp((4.65f - z) / 3.65f, 0f, 1f);
        float strobeFreq = MathHelper.Lerp(26f, 68f, approach01);
        float strobeRaw = MathF.Sin(time * strobeFreq);
        float strobeSmooth = 0.5f + 0.5f * MathF.Tanh(strobeRaw * 3.2f);
        float nearGrowth = MathF.Pow(invZ, 1.32f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color darkInk = new(10, 0, 12);
        Color vividCrimson = Color.Lerp(new Color(220, 8, 38), new Color(255, 22, 58), strobeSmooth);
        Color activeCol = Color.Lerp(vividCrimson, Color.White, wf);

        float strobeScale = MathHelper.Lerp(0.76f, 1.34f, strobeSmooth);
        float len = Math.Clamp(225f * nearGrowth * (1f + 0.55f * wf), 34f, 410f) * strobeScale;
        float thick = Math.Clamp(28f * nearGrowth * (1f + 0.40f * wf), 5.0f, 48f);
        float ovAlpha = Math.Clamp((0.68f + 0.32f * approach01) * opacity, 0f, 1f);

        // Тёмная инк-подложка пробивает белые лазеры, а поверх вспыхивает алый крест!
        sb.Draw(bloom, sc, null, Surface(darkInk, 0.58f * ovAlpha),
            0f, bloomOrig, (len * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(darkInk, 0.78f * ovAlpha),
            rot, diamOrig, new Vector2((len * 1.26f) / diamond.Width, (thick * 1.35f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(darkInk, 0.78f * ovAlpha),
            rot + MathHelper.PiOver2, diamOrig, new Vector2((len * 1.26f) / diamond.Width, (thick * 1.35f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc, null, Emission(activeCol, 0.96f * ovAlpha),
            rot, diamOrig, new Vector2((len * 1.18f) / diamond.Width, (thick * 0.92f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(activeCol, 0.96f * ovAlpha),
            rot + MathHelper.PiOver2, diamOrig, new Vector2((len * 1.18f) / diamond.Width, (thick * 0.92f) / diamond.Height), SpriteEffects.None, 0f);

        if (wf < 0.25f && strobeRaw > 0.15f)
        {
            float ringD = Math.Clamp(len * 0.94f, 42f, 290f);
            sb.Draw(shock, sc, null, Emission(new Color(255, 18, 52), (0.55f + 0.40f * approach01) * ovAlpha),
                rot * 1.6f, shockOrig, ringD / shock.Width, SpriteEffects.None, 0f);
        }

        // Если уже пошла предфинальная белая вспышка (пока z ~ 1.5 -> 1.05), показываем её тоже поверх лазеров!
        if (wf > 0.04f)
        {
            DrawSharpCrossFlare(
                screenPos: sc,
                forwardRotation: 0f,
                progress: 0.14f,
                maxLengthPx: Math.Clamp(388f * nearGrowth * (0.65f + 0.55f * wf), 96f, 550f),
                maxThicknessPx: Math.Clamp(28f * nearGrowth * wf + 5f, 6f, 38f),
                darkColor: darkInk,
                glowColor: new Color(218, 242, 255),
                coreColor: Color.White,
                opacity: wf * opacity,
                crossRatio: 0.72f
            );
        }
    }


    /// <summary>
    /// Чёткий, мгновенно читаемый телеграф 2-го Cross-выпада (Stage 4) БЕЗ трейла по экрану:
    /// - На самой Мине вспыхивает сжимающийся X-крест (45°/-45°) с чёрной инк-подложкой и кольцом;
    /// - Возле игрока появляется компактный направленный шеврон, указывающий сторону захода Мины;
    /// - За ~0.22 с до рывка X-крест и шеврон резко вспыхивают ослепительно-БЕЛЫМ (сигнал «ДЭШ СЕЙЧАС!»).
    /// </summary>
    private static void DrawPhase2CrossTelegraphStar(
        SpriteBatch sb,
        in AbyssZAmbushSnapshot ambush,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float c = Math.Clamp(ambush.CrossCharge01, 0f, 1f);
        float wf = Math.Clamp(ambush.WhiteFlash01, 0f, 1f);
        float a = Math.Clamp((0.58f + 0.42f * c) * opacity, 0f, 1f);
        if (a <= 0.02f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color darkInk = new(10, 0, 12);
        Color vividCrimson = new(255, 18, 52);
        Color hotCore = new(255, 164, 182);

        float strobeRaw = MathF.Sin(time * MathHelper.Lerp(32f, 64f, c));
        float strobeSmooth = 0.5f + 0.5f * MathF.Tanh(strobeRaw * 3.0f);

        Color mainCol = Color.Lerp(Color.Lerp(new Color(220, 8, 38), vividCrimson, strobeSmooth), Color.White, wf);
        Color coreCol = Color.Lerp(hotCore, Color.White, 0.35f + 0.65f * wf);

        // 1. Сжимающийся X-крест прямо на Мине (ambush.CrossWorld = NPC.Center)
        Vector2 sc = Vector2.Transform(ambush.CrossWorld - Main.screenPosition, view) + pad;
        if (sc.X >= -340f && sc.X <= canvasSize.X + 340f && sc.Y >= -340f && sc.Y <= canvasSize.Y + 340f)
        {
            float ringD = MathHelper.Lerp(235f, 64f, MathF.Pow(c, 1.15f));
            float xLen = MathHelper.Lerp(155f, 235f, c) * (0.88f + 0.24f * strobeSmooth) * (1f + 0.38f * wf);
            float xThick = MathHelper.Lerp(18f, 28f, c) * (1f + 0.28f * wf);
            float baseTilt = MathHelper.PiOver4 + ambush.CrossSpinAngle;

            // Тёмная инк-подложка — X-крест отлично виден поверх белых лазеров и вихря!
            sb.Draw(bloom, sc, null, Surface(darkInk, 0.66f * a),
                0f, bloomOrig, (xLen * 1.05f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Surface(darkInk, 0.84f * a),
                baseTilt, diamOrig, new Vector2((xLen * 1.28f) / diamond.Width, (xThick * 1.48f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Surface(darkInk, 0.84f * a),
                baseTilt + MathHelper.PiOver2, diamOrig, new Vector2((xLen * 1.28f) / diamond.Width, (xThick * 1.48f) / diamond.Height), SpriteEffects.None, 0f);

            // Ореол + сжимающееся кольцо тайминга
            sb.Draw(bloom, sc, null, Emission(mainCol, (0.58f + 0.36f * wf) * a),
                0f, bloomOrig, (xLen * 1.38f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Emission(mainCol, 0.94f * a),
                time * 4.5f, shockOrig, ringD / shock.Width, SpriteEffects.None, 0f);

            // Острые X-лезвия креста
            sb.Draw(diamond, sc, null, Emission(mainCol, 1.0f * a),
                baseTilt, diamOrig, new Vector2((xLen * 1.20f) / diamond.Width, xThick / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(mainCol, 1.0f * a),
                baseTilt + MathHelper.PiOver2, diamOrig, new Vector2((xLen * 1.20f) / diamond.Width, xThick / diamond.Height), SpriteEffects.None, 0f);

            // Горячее ядро внутри X-креста
            sb.Draw(diamond, sc, null, Emission(coreCol, 1.0f * a),
                baseTilt, diamOrig, new Vector2((xLen * 0.78f) / diamond.Width, (xThick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(coreCol, 1.0f * a),
                baseTilt + MathHelper.PiOver2, diamOrig, new Vector2((xLen * 0.78f) / diamond.Width, (xThick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);

            // На финальной белой вспышке (wf > 0.04): резкий бритвенный белый CrossFlare прямо на Мине!
            if (wf > 0.04f)
            {
                DrawSharpCrossFlare(
                    screenPos: sc,
                    forwardRotation: MathHelper.PiOver4,
                    progress: 0.14f,
                    maxLengthPx: 340f * (0.68f + 0.45f * wf),
                    maxThicknessPx: 22f * wf + 5f,
                    darkColor: darkInk,
                    glowColor: new Color(218, 242, 255),
                    coreColor: Color.White,
                    opacity: wf * opacity,
                    crossRatio: 0.92f
                );
            }
        }

        // 2. Компактный направленный маркер-шеврон вокруг игрока (показывает сторону, откуда летит Cross, БЕЗ линии!)
        if (Main.LocalPlayer is { active: true, dead: false } lp)
        {
            Vector2 pSc = Vector2.Transform(lp.Center - Main.screenPosition, view) + pad;
            Vector2 fromPlayerToMina = (ambush.CrossWorld - lp.Center).SafeNormalize((-ambush.CrossAimAngle.ToRotationVector2()));
            float markerDist = MathHelper.Lerp(104f, 74f, c);
            Vector2 mPos = pSc + fromPlayerToMina * markerDist;
            float mRot = fromPlayerToMina.ToRotation();
            float mScale = MathHelper.Lerp(1.0f, 1.42f, wf) * (0.90f + 0.16f * strobeSmooth);

            // Инк-подложка под маркером
            sb.Draw(bloom, mPos, null, Surface(darkInk, 0.56f * a),
                0f, bloomOrig, (46f * mScale) / bloom.Width, SpriteEffects.None, 0f);
            // Маленький острый X-сигнал + стрелка направления удара внутрь к игроку
            sb.Draw(diamond, mPos, null, Emission(mainCol, 0.95f * a),
                mRot + MathHelper.PiOver4, diamOrig, new Vector2((34f * mScale) / diamond.Width, (6.5f * mScale) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mPos, null, Emission(mainCol, 0.95f * a),
                mRot - MathHelper.PiOver4, diamOrig, new Vector2((34f * mScale) / diamond.Width, (6.5f * mScale) / diamond.Height), SpriteEffects.None, 0f);
            DrawMinaRefugeChevron(sb, mPos - fromPlayerToMina * 16f, -fromPlayerToMina, 11f * mScale, (0.76f + 0.24f * wf) * a);
        }
    }

    private static void DrawPhase2RhythmSigils(
        SpriteBatch sb,
        in AbyssRhythmBreakSnapshot rhythm,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        if (rhythm.Charges <= 0 && rhythm.Stagger01 <= 0.01f && rhythm.Pulse01 <= 0.01f)
            return;

        Vector2 bossSc = Vector2.Transform(rhythm.BossWorld - Main.screenPosition, view) + pad;
        if (bossSc.X < -240f || bossSc.X > canvasSize.X + 240f || bossSc.Y < -240f || bossSc.Y > canvasSize.Y + 240f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color crimson = new(255, 28, 72);
        Color gold = new(255, 214, 118);
        Color cyan = new(96, 232, 255);

        if (rhythm.Stagger01 > 0.01f)
        {
            float st = Math.Clamp(rhythm.Stagger01, 0f, 1f);
            float breath = 0.90f + 0.10f * MathF.Sin(time * 16f);
            float rDiam = 152f * breath;
            float a = Math.Clamp(st * 1.4f * opacity, 0f, 1f);

            sb.Draw(bloom, bossSc, null, Emission(gold, 0.34f * a),
                0f, bloomOrig, (rDiam * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, bossSc, null, Emission(gold, 0.90f * a),
                time * 2.2f, shockOrig, rDiam / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, bossSc, null, Emission(cyan, 0.65f * a),
                -time * 3.4f, shockOrig, (rDiam * 0.78f) / shock.Width, SpriteEffects.None, 0f);

            for (int k = 0; k < 4; k++)
            {
                float ang = k * MathHelper.PiOver2 + MathHelper.PiOver4 + time * 1.1f;
                Vector2 shardPos = bossSc + ang.ToRotationVector2() * (rDiam * 0.60f);
                sb.Draw(diamond, shardPos, null, Emission(Color.White, 0.92f * a),
                    ang, diamOrig, new Vector2(34f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
            }
            return;
        }

        int maxC = Math.Max(1, rhythm.MaxCharges);
        float fillFrac = Math.Clamp(rhythm.Charges / (float)maxC, 0f, 1f);
        float orbitR = MathHelper.Lerp(68f, 82f, fillFrac) + 12f * rhythm.Pulse01;
        float spinSpeed = MathHelper.Lerp(1.6f, 4.4f, fillFrac);

        for (int i = 0; i < maxC; i++)
        {
            float ang = i * (MathHelper.TwoPi / maxC) + time * spinSpeed;
            Vector2 pos = bossSc + ang.ToRotationVector2() * orbitR;
            bool lit = i < rhythm.Charges;

            if (lit)
            {
                Color c = Color.Lerp(crimson, gold, (i + 1) / (float)maxC);
                float sz = 22f + 10f * fillFrac + 14f * rhythm.Pulse01;
                sb.Draw(bloom, pos, null, Emission(c, 0.48f * opacity),
                    0f, bloomOrig, (sz * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(c, 0.96f * opacity),
                    ang + MathHelper.PiOver4, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.46f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(Color.White, 0.98f * opacity),
                    ang, diamOrig, new Vector2((sz * 0.85f) / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
            }
            else
            {
                sb.Draw(diamond, pos, null, Emission(new Color(180, 140, 175), 0.22f * opacity),
                    ang + MathHelper.PiOver4, diamOrig, new Vector2(12f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        if (rhythm.Charges >= 2 && rhythm.Pulse01 > 0.02f)
        {
            float ringR = MathHelper.Lerp(112f, 165f, 1f - rhythm.Pulse01);
            sb.Draw(shock, bossSc, null, Emission(rhythm.Charges >= 3 ? gold : cyan, 0.85f * rhythm.Pulse01 * opacity),
                0f, shockOrig, ringR / shock.Width, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // NEW ATTACK RENDERING: HYPERSPEED Z-LASER CORRIDOR TUNNEL (60 FPS BATCHED!)
    // + MINA FLYING COSMIC STAR FORM DURING 3D WEB
    // =========================================================================

    /// <summary>
    /// Ультра-быстрый рендер одной пары параллельных лазеров скоростного коридора (прямоугольный туннель по Z):
    /// без переключений шейдеров внутри цикла -> стабильные 60 FPS даже при 50+ слоях (100+ лазеров) одновременно!
    /// </summary>
    private static void DrawPhase2CorridorLaserPair(
        SpriteBatch sb,
        in AbyssCorridorLayerSnapshot layer,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = layer.DepthZ;
        if (z <= 0.18f || z >= layer.SpawnDepthZ + 0.05f)
            return;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((layer.SpawnDepthZ - z) / 0.78f, 0f, 1f));
        float passOutFade = z < 0.86f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.20f) / 0.62f, 0f, 1f))
            : 1f;
        float approach = MathHelper.SmoothStep(0.24f, 1.0f, Math.Clamp(1.35f / Math.Max(0.74f, z), 0f, 1f));
        float alpha = spawnFade * passOutFade * approach * opacity;
        if (alpha <= 0.015f)
            return;

        float planeProx = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.18f, 0f, 1f);
        float planePeak = Math.Max(planeProx * planeProx, layer.PlaneFlash01);

        Vector2 dir = layer.AngleRad.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        Vector2 wLeft = layer.CenterWorld - perp * layer.HalfGapPx;
        Vector2 wRight = layer.CenterWorld + perp * layer.HalfGapPx;
        Vector2 pLeft = ProjectWorldPoint3D(wLeft, z, canvasCenter, view, pad);
        Vector2 pRight = ProjectWorldPoint3D(wRight, z, canvasCenter, view, pad);

        float invZ = 1f / Math.Max(0.24f, z);
        float coreW = Math.Clamp(22f * invZ * (1f + 0.44f * planePeak), 2.4f, 64f);
        float auraW = coreW * MathHelper.Lerp(2.45f, 3.35f, planePeak);
        float halfSpan = MathF.Sqrt(canvasSize.X * canvasSize.X + canvasSize.Y * canvasSize.Y) * 0.88f;
        float beamLen = halfSpan * 2f;
        float rot = layer.AngleRad;

        // ЧИСТО БЕЛЫЕ СКОРОСТНЫЕ ЛАЗЕРЫ КОРИДОРА!
        Color primary, secondary, hotCore;
        if (layer.ColorKind == 2)
        {
            // Ведущий слой 90°-разворота: ослепительный кристально-белый с чуть более плотным свечением
            primary = new Color(214, 232, 255);
            secondary = Color.White;
            hotCore = Color.White;
        }
        else if (layer.ColorKind == 1)
        {
            // Ведущий слой смены угла/поворота: яркий чисто-белый с серебристым ореолом
            primary = new Color(198, 220, 248);
            secondary = new Color(246, 250, 255);
            hotCore = Color.White;
        }
        else
        {
            // Основной поток скоростных чисто белых лазеров туннеля
            primary = new Color(176, 202, 236);
            secondary = new Color(236, 244, 255);
            hotCore = Color.White;
        }

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float shimmer = 0.88f + 0.12f * MathF.Sin(time * 22f + layer.Seed);
        float aDraw = Math.Clamp(alpha * shimmer, 0f, 1f);

        // Огромная плотность созвездий, глифов и скоростных звёзд СТРОГО ЗА ПРЕДЕЛАМИ центрального коридора —
        // летят с ТОЧНО ТАКОЙ ЖЕ гиперскоростью по Z и вращаются в такт с белыми лазерами!
        DrawPhase2CorridorFlankSpace(sb, in layer, dir, perp, canvasCenter, canvasSize, view, pad, alpha, time);

        for (int side = 0; side < 2; side++)
        {
            Vector2 pt = side == 0 ? pLeft : pRight;
            Vector2 start = pt - dir * halfSpan;

            sb.Draw(ribbon, start, null, Emission(primary, (0.34f + 0.36f * planePeak) * aDraw),
                rot, ribOrig, new Vector2(beamLen / ribbon.Width, auraW / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, start, null, Emission(secondary, (0.76f + 0.24f * planePeak) * aDraw),
                rot, ribOrig, new Vector2(beamLen / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, start, null, Emission(hotCore, (0.78f + 0.22f * planePeak) * aDraw),
                rot, ribOrig, new Vector2(beamLen / ribbon.Width, (coreW * (0.28f + 0.24f * planePeak)) / ribbon.Height), SpriteEffects.None, 0f);

            // Острые бегущие блики-искры при пролёте через плоскость игрока (z ~ 1.0)
            if (planePeak > 0.22f)
            {
                float flareSz = Math.Clamp(64f * invZ * planePeak, 20f, 130f);
                Vector2 fPos = pt + dir * (MathF.Sin(time * 16f + layer.Seed + side * 2.1f) * 180f);
                sb.Draw(bloom, fPos, null, Emission(primary, 0.44f * planePeak * aDraw),
                    0f, bloomOrig, (flareSz * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, fPos, null, Emission(Color.White, 0.94f * planePeak * aDraw),
                    rot + MathHelper.PiOver2, diamOrig, new Vector2((flareSz * 1.4f) / diamond.Width, (flareSz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // Тонкие боковые перемычки-ограничители на ведущем слое смены угла (создают читаемую 3D-рамку прямоугольника!)
        if (layer.ColorKind >= 1 && z <= 3.65f && z >= 0.48f)
        {
            Vector2 gapVec = pRight - pLeft;
            float gapLen = gapVec.Length();
            if (gapLen > 8f && gapLen < 2200f)
            {
                float gapRot = gapVec.ToRotation();
                float frameAlpha = aDraw * (layer.ColorKind == 2 ? 0.56f : 0.34f);
                float frameThick = Math.Clamp(3.6f * invZ, 1.4f, 8.5f);
                float rectHalfH = Math.Clamp(260f * invZ, 45f, 520f);

                for (int end = -1; end <= 1; end += 2)
                {
                    Vector2 barStart = pLeft + dir * (rectHalfH * end);
                    sb.Draw(ribbon, barStart, null, Emission(secondary, frameAlpha),
                        gapRot, ribOrig, new Vector2(gapLen / ribbon.Width, frameThick / ribbon.Height), SpriteEffects.None, 0f);
                }
            }
        }
    }


    /// <summary>
    /// Рисует гиперскоростное пространство ПО ОБЕ СТОРОНЫ от белых стен коридора:
    /// - Множество созвездий (узлы звёзд + связующие линии), вращающиеся глифы и 3D-варп звёзды-росчерки;
    /// - Движется с ТОЧНО ТАКОЙ ЖЕ скоростью по Z и поворачивается синхронно с лазерами коридора;
    /// - Математически НИКОГДА не заходит в центральную безопасную зону между лазерами (perp >= HalfGapPx + 56 px)!
    /// </summary>
    private static void DrawPhase2CorridorFlankSpace(
        SpriteBatch sb,
        in AbyssCorridorLayerSnapshot layer,
        Vector2 dir,
        Vector2 perp,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float layerAlpha,
        float time)
    {
        float z = layer.DepthZ;
        if (layerAlpha <= 0.02f || z <= 0.24f || z >= layer.SpawnDepthZ)
            return;

        float invZ = 1f / Math.Max(0.28f, z);
        float zTail = z + 0.60f;
        float depthNorm = Math.Clamp(1f - (z - 0.35f) / Math.Max(0.5f, layer.SpawnDepthZ - 0.35f), 0f, 1f);
        float minPerp = layer.HalfGapPx + 56f;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color iceCyan = new(142, 224, 255);
        Color starSilver = new(218, 234, 255);
        Color astralViolet = new(186, 162, 255);

        int sliceParity = ((int)MathF.Floor(layer.Seed * 17.3f)) & 1;
        int libCount = AbyssGlyphs.Length;
        const float margin = 240f;

        Span<Vector2> cWorld = stackalloc Vector2[4];
        Span<Vector2> cPts = stackalloc Vector2[4];
        Span<bool> cVis = stackalloc bool[4];
        Span<Vector2> ePts = stackalloc Vector2[4];

        for (int sideIdx = 0; sideIdx < 2; sideIdx++)
        {
            float sideSign = sideIdx == 0 ? -1f : 1f;
            float sBase = layer.Seed * 13.7f + sideIdx * 47.3f;

            // 1. СКОРОСТНЫЕ 3D-ЗВЁЗДЫ С МНОГОСЛОЙНЫМ Z-VECTORBLUR РОСЧЕРКОМ
            const int starStreaksPerFlank = 2;
            for (int st = 0; st < starStreaksPerFlank; st++)
            {
                float ss = sBase + st * 19.1f + 3.4f;
                float pDist = minPerp + MathHelper.Lerp(20f, 940f, Hash01(ss + 1.1f)) * Math.Max(0.9f, z * 0.52f);
                float parOff = MathHelper.Lerp(-980f, 980f, Hash01(ss + 4.7f)) * Math.Max(0.85f, z * 0.45f);
                Vector2 worldPos = layer.CenterWorld + perp * (sideSign * pDist) + dir * parOff;

                Vector2 headSc = ProjectWorldPoint3D(worldPos, z, canvasCenter, view, pad);
                if (headSc.X < -margin || headSc.X > canvasSize.X + margin || headSc.Y < -margin || headSc.Y > canvasSize.Y + margin)
                    continue;

                Vector2 tailSc = ProjectWorldPoint3D(worldPos, zTail, canvasCenter, view, pad);
                Vector2 midTailSc = ProjectWorldPoint3D(worldPos, z + 0.28f, canvasCenter, view, pad);
                Vector2 seg = headSc - tailSc;
                float segLen = seg.Length();

                float stAlpha = Math.Clamp(layerAlpha * (0.64f + 0.36f * Hash01(ss + 8.2f)), 0f, 1f);
                Color stCol = (st == 0) ? starSilver : ((sliceParity == 0) ? iceCyan : astralViolet);

                if (segLen > 1.5f && segLen < 780f)
                {
                    float segRot = seg.ToRotation();
                    float wStreak = Math.Clamp(7.0f * invZ, 1.6f, 15.5f);
                    sb.Draw(ribbon, tailSc, null, Emission(stCol, 0.26f * stAlpha),
                        segRot, ribOrig, new Vector2((segLen + 5f) / ribbon.Width, (wStreak * 3.1f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, tailSc, null, Emission(stCol, 0.48f * stAlpha),
                        segRot, ribOrig, new Vector2((segLen + 3f) / ribbon.Width, (wStreak * 1.65f) / ribbon.Height), SpriteEffects.None, 0f);
                    Vector2 nearSeg = headSc - midTailSc;
                    float nearLen = nearSeg.Length();
                    if (nearLen > 1f)
                    {
                        sb.Draw(ribbon, midTailSc, null, Emission(Color.White, 0.88f * stAlpha),
                            nearSeg.ToRotation(), ribOrig, new Vector2((nearLen + 2f) / ribbon.Width, (wStreak * 0.56f) / ribbon.Height), SpriteEffects.None, 0f);
                    }
                }

                float starSz = Math.Clamp((18f + 14f * Hash01(ss + 11.5f)) * invZ, 5f, 44f);
                sb.Draw(diamond, headSc, null, Emission(stCol, 0.92f * stAlpha),
                    layer.AngleRad, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, headSc, null, Emission(Color.White, 0.98f * stAlpha),
                    layer.AngleRad + MathHelper.PiOver2, diamOrig, new Vector2((starSz * 0.78f) / diamond.Width, (starSz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
            }

            // 2. ПЛОТНЫЕ СОЗВЕЗДИЯ НА ФЛАНГАХ + 3-СТУПЕНЧАТЫЙ ГЕОМЕТРИЧЕСКИЙ Z-VECTORBLUR!
            if (sliceParity == 0)
            {
                float cSeed = sBase + 71.9f;
                float clusterPerp = minPerp + MathHelper.Lerp(65f, 520f, Hash01(cSeed + 1.3f)) * Math.Max(0.95f, z * 0.46f);
                float clusterPar = MathHelper.Lerp(-680f, 680f, Hash01(cSeed + 2.9f)) * Math.Max(0.85f, z * 0.42f);
                float constellAlpha = Math.Clamp(layerAlpha * 0.84f, 0f, 1f);
                Color linkCol = (sideIdx == 0) ? iceCyan : starSilver;

                bool anyVis = false;
                for (int n = 0; n < 4; n++)
                {
                    float ns = cSeed + n * 13.3f;
                    float localPerp = Math.Max(minPerp + 12f, clusterPerp + MathHelper.Lerp(-120f, 260f, Hash01(ns + 5.1f)));
                    float localPar = clusterPar + (n - 1.5f) * 145f + MathHelper.Lerp(-55f, 55f, Hash01(ns + 9.4f));
                    Vector2 wp = layer.CenterWorld + perp * (sideSign * localPerp) + dir * localPar;
                    cWorld[n] = wp;
                    Vector2 sp = ProjectWorldPoint3D(wp, z, canvasCenter, view, pad);
                    cPts[n] = sp;
                    cVis[n] = sp.X >= -margin && sp.X <= canvasSize.X + margin && sp.Y >= -margin && sp.Y <= canvasSize.Y + margin;
                    if (cVis[n]) anyVis = true;
                }

                if (anyVis)
                {
                    float lineW = Math.Clamp(3.6f * invZ, 1.2f, 9.5f);

                    for (int eb = 3; eb >= 1; eb--)
                    {
                        float ez = z + 0.14f * eb;
                        float eInvZ = 1f / Math.Max(0.32f, ez);
                        float eAlpha = constellAlpha * (eb == 1 ? 0.36f : (eb == 2 ? 0.19f : 0.08f));
                        float eLineW = Math.Clamp(3.4f * eInvZ, 1.1f, 8.8f);

                        for (int n = 0; n < 4; n++)
                            ePts[n] = ProjectWorldPoint3D(cWorld[n], ez, canvasCenter, view, pad);

                        for (int n = 0; n < 3; n++)
                        {
                            if (!cVis[n] && !cVis[n + 1]) continue;
                            Vector2 ed = ePts[n + 1] - ePts[n];
                            float elen = ed.Length();
                            if (elen < 2f || elen > 920f) continue;

                            sb.Draw(ribbon, ePts[n], null, Emission(linkCol, eAlpha),
                                ed.ToRotation(), ribOrig, new Vector2(elen / ribbon.Width, (eLineW * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
                        }
                    }

                    for (int n = 0; n < 4; n++)
                    {
                        if (!cVis[n]) continue;
                        Vector2 nodeTail = ProjectWorldPoint3D(cWorld[n], z + 0.34f, canvasCenter, view, pad);
                        Vector2 nd = cPts[n] - nodeTail;
                        float nLen = nd.Length();
                        if (nLen > 2f && nLen < 520f)
                        {
                            sb.Draw(ribbon, nodeTail, null, Emission(linkCol, 0.34f * constellAlpha),
                                nd.ToRotation(), ribOrig, new Vector2((nLen + 2f) / ribbon.Width, (lineW * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
                        }
                    }

                    for (int n = 0; n < 3; n++)
                    {
                        if (!cVis[n] && !cVis[n + 1]) continue;
                        Vector2 d = cPts[n + 1] - cPts[n];
                        float len = d.Length();
                        if (len < 2f || len > 920f) continue;

                        float lRot = d.ToRotation();
                        sb.Draw(ribbon, cPts[n], null, Emission(linkCol, 0.36f * constellAlpha),
                            lRot, ribOrig, new Vector2(len / ribbon.Width, (lineW * 2.6f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, cPts[n], null, Emission(Color.White, 0.78f * constellAlpha),
                            lRot, ribOrig, new Vector2(len / ribbon.Width, lineW / ribbon.Height), SpriteEffects.None, 0f);
                    }

                    float nodeSz = Math.Clamp(22f * invZ, 5.5f, 54f);
                    for (int n = 0; n < 4; n++)
                    {
                        if (!cVis[n]) continue;
                        sb.Draw(bloom, cPts[n], null, Emission(linkCol, 0.34f * constellAlpha),
                            0f, bloomOrig, (nodeSz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
                        sb.Draw(diamond, cPts[n], null, Emission(Color.White, 0.96f * constellAlpha),
                            0f, diamOrig, new Vector2(nodeSz / diamond.Width, (nodeSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                        sb.Draw(diamond, cPts[n], null, Emission(Color.White, 0.96f * constellAlpha),
                            MathHelper.PiOver2, diamOrig, new Vector2(nodeSz / diamond.Width, (nodeSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                    }
                }
            }

            // 3. ГИПЕРСКОРОСТНЫЕ ГЛИФЫ НА ФЛАНГАХ + 3-СТУПЕНЧАТЫЙ Z-VECTORBLUR!
            if (sliceParity == 1)
            {
                const int glyphsPerFlank = 2;
                for (int gi = 0; gi < glyphsPerFlank; gi++)
                {
                    float gs = sBase + 113.5f + gi * 29.7f;
                    float gPerp = minPerp + MathHelper.Lerp(52f, 640f, Hash01(gs + 1.7f)) * Math.Max(0.95f, z * 0.48f);
                    float gPar = MathHelper.Lerp(-760f, 760f, Hash01(gs + 6.3f)) * Math.Max(0.85f, z * 0.44f);
                    Vector2 gWorld = layer.CenterWorld + perp * (sideSign * gPerp) + dir * gPar;
                    Vector2 gSc = ProjectWorldPoint3D(gWorld, z, canvasCenter, view, pad);
                    if (gSc.X < -margin || gSc.X > canvasSize.X + margin || gSc.Y < -margin || gSc.Y > canvasSize.Y + margin)
                        continue;

                    int step = (int)MathF.Floor(time * 4.2f + Hash01(gs + 3.1f) * 19f);
                    int glyphIdx = ((int)(Hash01(gs + step * 7.3f) * libCount) % libCount + libCount) % libCount;
                    float baseScale = 2.6f + 1.4f * Hash01(gs + 9.8f);
                    float gScale = Math.Clamp(baseScale * invZ, 0.7f, 9.5f);
                    float gRot = layer.AngleRad + MathF.Sin(time * 2.2f + gs) * 0.35f;
                    float cRot = MathF.Cos(gRot), sRot = MathF.Sin(gRot);
                    float strokeW = Math.Clamp(1.9f * invZ, 1.1f, 5.4f);
                    float gAlpha = Math.Clamp(layerAlpha * 0.88f, 0f, 1f);
                    Color gCol = (gi == 0) ? starSilver : ((sideIdx == 0) ? iceCyan : astralViolet);

                    for (int eb = 3; eb >= 1; eb--)
                    {
                        float ez = z + 0.13f * eb;
                        float eInvZ = 1f / Math.Max(0.32f, ez);
                        Vector2 eSc = ProjectWorldPoint3D(gWorld, ez, canvasCenter, view, pad);
                        float eScale = Math.Clamp(baseScale * eInvZ, 0.55f, 8.8f);
                        float eStrokeW = Math.Clamp(2.1f * eInvZ, 1.0f, 5.0f);
                        float eAlpha = gAlpha * (eb == 1 ? 0.34f : (eb == 2 ? 0.17f : 0.07f));
                        DrawAbyssGlyphStrokes(sb, eSc, glyphIdx, eScale, cRot, sRot, eStrokeW, gCol, eAlpha, whiteCoreAlpha: 0f);
                    }

                    sb.Draw(bloom, gSc, null, Emission(gCol, 0.24f * gAlpha),
                        0f, bloomOrig, (26f * gScale) / bloom.Width, SpriteEffects.None, 0f);
                    DrawAbyssGlyphStrokes(sb, gSc, glyphIdx, gScale, cRot, sRot, strokeW, gCol, gAlpha, whiteCoreAlpha: depthNorm > 0.30f ? 0.55f : 0f);
                }
            }
        }
    }

    /// <summary>
    /// Превращение Мины в сияющую летающую космическую звезду во время 3D-паутины:
    /// мягкий шёлковый шлейф полёта, вращающиеся 2.5D-кольца и яркое 8-лучевое звёздное ядро!
    /// </summary>
    private static void DrawPhase2MinaFlyingStar(
        SpriteBatch sb,
        in AbyssMinaStarFormSnapshot star,
        ReadOnlySpan<Vector2> trail,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float a = Math.Clamp(star.Intensity * opacity, 0f, 1f);
        if (a <= 0.02f)
            return;

        Vector2 headSc = Vector2.Transform(star.PositionWorld - Main.screenPosition, view) + pad;
        if (headSc.X < -320f || headSc.X > canvasSize.X + 320f || headSc.Y < -320f || headSc.Y > canvasSize.Y + 320f)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color crimson = new(255, 36, 86);
        Color astralGold = new(255, 214, 134);
        Color starCyan = new(132, 232, 255);

        // 1. Шёлковый рассеивающийся звёздный шлейф за летающей Миной-звездой
        int tCount = Math.Min(star.TrailCount, trail.Length);
        if (tCount >= 2)
        {
            Vector2 prevSc = headSc;
            for (int k = 1; k < tCount; k++)
            {
                float frac = k / (float)(tCount - 1);
                float inv = 1f - frac;
                Vector2 curSc = Vector2.Transform(trail[k] - Main.screenPosition, view) + pad;
                Vector2 delta = curSc - prevSc;
                float len = delta.Length();
                if (len > 0.5f && len < 420f)
                {
                    float rot = delta.ToRotation();
                    float hazeA = MathF.Pow(inv, 1.45f) * a;
                    float coreA = MathF.Pow(inv, 2.0f) * a;
                    Color trailCol = Color.Lerp(astralGold, crimson, frac);

                    sb.Draw(ribbon, prevSc, null, Emission(trailCol, 0.36f * hazeA),
                        rot, ribOrig, new Vector2((len + 5f) / ribbon.Width, (38f * (0.45f + 0.55f * inv)) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(Color.White, 0.82f * coreA),
                        rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, (12f * inv) / ribbon.Height), SpriteEffects.None, 0f);

                    if ((k & 1) == 1 && k < tCount - 1)
                    {
                        Vector2 mid = 0.5f * (prevSc + curSc);
                        float spSz = 12f * inv + 4f;
                        float spRot = time * 3.2f + k;
                        sb.Draw(diamond, mid, null, Emission(starCyan, 0.72f * hazeA),
                            spRot, diamOrig, new Vector2(spSz / diamond.Width, (spSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                        sb.Draw(diamond, mid, null, Emission(starCyan, 0.72f * hazeA),
                            spRot + MathHelper.PiOver2, diamOrig, new Vector2(spSz / diamond.Width, (spSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
                    }
                }
                prevSc = curSc;
            }
        }

        // 2. Вращающиеся 2.5D-кольца и 8-лучевое ядро Мины-звезды!
        float pulse = 0.90f + 0.10f * MathF.Sin(time * 12f);
        float sz = 78f * pulse;
        float spin = time * 1.85f;
        float velRot = star.Velocity.LengthSquared() > 1f ? star.Velocity.ToRotation() : 0f;

        sb.Draw(bloom, headSc, null, Emission(crimson, 0.44f * a),
            0f, bloomOrig, (sz * 2.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headSc, null, Emission(astralGold, 0.56f * a),
            0f, bloomOrig, (sz * 1.15f) / bloom.Width, SpriteEffects.None, 0f);

        // Пара перекрещённых 2.5D-колец вокруг звезды
        sb.Draw(shock, headSc, null, Emission(astralGold, 0.78f * a),
            spin, shockOrig, new Vector2((sz * 1.25f) / shock.Width, (sz * 0.48f) / shock.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, headSc, null, Emission(starCyan, 0.62f * a),
            -spin * 1.25f + 0.9f, shockOrig, new Vector2((sz * 1.10f) / shock.Width, (sz * 0.42f) / shock.Height), SpriteEffects.None, 0f);

        // Диагональные лучи
        sb.Draw(diamond, headSc, null, Emission(astralGold, 0.88f * a),
            spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.05f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(astralGold, 0.88f * a),
            spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.05f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);

        // Главный 4-лучевой бриллиантовый крест
        sb.Draw(diamond, headSc, null, Emission(crimson, 0.96f * a),
            velRot, diamOrig, new Vector2((sz * 1.85f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(crimson, 0.96f * a),
            velRot + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.48f) / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, headSc, null, Emission(Color.White, 1.0f * a),
            velRot, diamOrig, new Vector2((sz * 1.25f) / diamond.Width, (sz * 0.11f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headSc, null, Emission(Color.White, 1.0f * a),
            velRot + MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.96f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(bloom, headSc, null, Emission(Color.White, 0.98f * a),
            0f, bloomOrig, (sz * 0.42f) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Золотисто-белые нити-натяжители, которыми Мина в форме летающей звезды в реальном времени
    /// «плетёт» каждый новый 3D-срез паутины (и ало-белый разряд при перевороте вращения в Акте 3)!
    /// </summary>
    private static void DrawPhase2WeaveTethers(
        SpriteBatch sb,
        ReadOnlySpan<AbyssWeaveTetherSnapshot> tethers,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color goldSilk = new(255, 218, 134);
        Color flipCrimson = new(255, 42, 86);
        Color darkInk = new(14, 2, 18);

        for (int i = 0; i < tethers.Length; i++)
        {
            ref readonly AbyssWeaveTetherSnapshot t = ref tethers[i];
            float a = Math.Clamp(t.Alpha * opacity, 0f, 1f);
            if (a <= 0.02f || t.TargetZ <= Phase2NearClipZ)
                continue;

            Vector2 p0 = Vector2.Transform(t.MinaWorld - Main.screenPosition, view) + pad;
            Vector2 pTarget = ProjectWorldPoint3D(t.TargetWorld, t.TargetZ, canvasCenter, view, pad);

            float shootU = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t.Progress01 / 0.28f, 0f, 1f));
            Vector2 pEnd = Vector2.Lerp(p0, pTarget, shootU);

            Vector2 delta = pEnd - p0;
            float len = delta.Length();
            if (len < 4f || len > 3200f)
                continue;

            float rot = delta.ToRotation();
            Color outerCol = t.IsFlipBurst ? flipCrimson : goldSilk;
            float wCore = (t.IsFlipBurst ? 8.5f : 4.8f) * (0.45f + 0.55f * a);

            sb.Draw(ribbon, p0, null, Emission(outerCol, 0.42f * a),
                rot, ribOrig, new Vector2(len / ribbon.Width, (wCore * 3.0f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, p0, null, Emission(Color.White, 0.92f * a),
                rot, ribOrig, new Vector2(len / ribbon.Width, wCore / ribbon.Height), SpriteEffects.None, 0f);

            if (shootU > 0.72f)
            {
                float nodeA = a * MathHelper.SmoothStep(0f, 1f, (shootU - 0.72f) / 0.28f);
                float invZ = 1f / Math.Max(0.45f, t.TargetZ);
                float sz = Math.Clamp((t.IsFlipBurst ? 84f : 56f) * invZ, 16f, 120f);
                float spin = time * 5.2f + i * 1.3f;

                sb.Draw(bloom, pTarget, null, Emission(outerCol, 0.52f * nodeA),
                    0f, bloomOrig, (sz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pTarget, null, Emission(Color.White, 0.98f * nodeA),
                    spin, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pTarget, null, Emission(Color.White, 0.98f * nodeA),
                    spin + MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
            }

            if (t.IsFlipBurst && a > 0.30f && (i & 1) == 0)
            {
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: p0,
                    endScreenPos: pEnd,
                    seed: MathF.Floor(time * 28f) * 3.7f + i * 11.3f,
                    thicknessPx: 1.8f * a + 0.8f,
                    maxDisplacementPx: 14f * a,
                    opacity: a * 0.90f,
                    darkShadowColor: darkInk,
                    primaryGlowColor: flipCrimson,
                    coreColor: Color.White,
                    spawnBranches: false
                );
            }
        }
    }

}

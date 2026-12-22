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
        byte ColorKind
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
    private const int MaxDepthConstellStarRenderItems = 320;
    private const int MaxDepthConstellEdgeRenderItems = 680;
    private const int MaxDepthShootingStarRenderItems = 140;
    private const int DepthSortScratchCapacity =
        Phase2ConstellationLayerCount + Phase2GlyphLayerCount +
        MaxDepthLaserRenderItems + MaxDepthConstellStarRenderItems + MaxDepthConstellEdgeRenderItems +
        MaxDepthShootingStarRenderItems + 16;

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
        float tornadoIntensity = 0f)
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
            Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
            Vector2 camDelta = blackHoleAnchorWorld != Vector2.Zero ? (camCenter - blackHoleAnchorWorld) : Vector2.Zero;
            Vector2 parallaxShift = Vector2.Clamp(
                -camDelta * 0.048f + bgDriftOffset * 0.020f,
                new Vector2(-viewportWidth * 0.18f, -viewportHeight * 0.14f),
                new Vector2(viewportWidth * 0.16f, viewportHeight * 0.16f)
            );
            bhPos = new Vector2(viewportWidth * 0.85f, viewportHeight * 0.18f) + parallaxShift;
            float minDim = Math.Min(viewportWidth, viewportHeight);
            bhDiam = minDim * 1.12f * Math.Clamp(blackHoleScale, 0.25f, 1.45f);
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

        SortDepthItemsBackToFront(bgItems[..bgCount]);

        for (int i = 0; i < bgCount; i++)
        {
            ref readonly DepthRenderItem it = ref bgItems[i];
            float layerRoll = spaceRollAngle + forwardTwistPerZ * (Phase2AbyssZMax - it.Z);
            if (it.Kind == 0)
                DrawPhase2ConstellationLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, layerRoll, bgDriftOffset, bhPos, bhDiam, time);
            else
                DrawPhase2GlyphLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, layerRoll, bgDriftOffset, bhPos, bhDiam, time);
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
                intensity: blackHoleIntensity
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

        SortDepthItemsBackToFront(items[..count]);

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (vpSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            switch (it.Kind)
            {
                case 2:
                    DrawPhase2DepthLaser(sb, in lasers[it.Index], vpCenter, vpSize, view, pad, op, time);
                    break;
                case 3:
                    DrawPhase2ConstellEdge3D(sb, in constellEdges[it.Index], vpCenter, vpSize, view, pad, op, time, isBackgroundPass: true);
                    break;
                case 4:
                    DrawPhase2ConstellStar3D(sb, in constellStars[it.Index], vpCenter, vpSize, view, pad, op, spaceRollAngle, time);
                    break;
                case 6:
                    DrawPhase2ShootingStar3D(sb, in shootingStars[it.Index], shootingTrailBuffer, vpCenter, vpSize, view, pad, op, time);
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
        float tornadoIntensity = 0f)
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

        if (count == 0 && tornadoIntensity <= 0.01f)
            return;

        SortDepthItemsBackToFront(items[..count]);

        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 canvasCenter = canvasSize * 0.5f;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            float layerRoll = spaceRollAngle + forwardTwistPerZ * (Phase2AbyssZMax - it.Z);
            switch (it.Kind)
            {
                case 0:
                    DrawPhase2ConstellationLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.4f), fallBoost, layerRoll, bgDriftOffset, Vector2.Zero, 0f, time);
                    break;
                case 1:
                    DrawPhase2GlyphLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.35f), fallBoost, layerRoll, bgDriftOffset, Vector2.Zero, 0f, time);
                    break;
                case 2:
                    DrawPhase2DepthLaser(sb, in lasers[it.Index], canvasCenter, canvasSize, view, pad, op, time);
                    break;
                case 3:
                    DrawPhase2ConstellEdge3D(sb, in constellEdges[it.Index], canvasCenter, canvasSize, view, pad, op, time, isBackgroundPass: false);
                    break;
                case 4:
                    DrawPhase2ConstellStar3D(sb, in constellStars[it.Index], canvasCenter, canvasSize, view, pad, op, spaceRollAngle, time);
                    break;
                case 6:
                    DrawPhase2ShootingStar3D(sb, in shootingStars[it.Index], shootingTrailBuffer, canvasCenter, canvasSize, view, pad, op, time);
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
        float time)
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

            if (fallBoost > 0.08f)
            {
                Vector2 radial = sc - vpCenter;
                float rDist = radial.Length();
                if (rDist > 16f)
                {
                    float rAng = radial.ToRotation();
                    float streakLen = Math.Clamp((rDist * 0.21f + 24f) * fallBoost * invZ, 10f, 210f);
                    float streakThick = Math.Clamp(sz * 0.24f, 1.4f, 6.2f);
                    sb.Draw(needle, sc, null, Emission(col, 0.50f * fallBoost * a),
                        rAng + MathHelper.Pi, needleOrig, new Vector2(streakLen / needle.Width, streakThick / needle.Height), SpriteEffects.None, 0f);
                }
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
        float time)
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
        Texture2D pixel = TextureAssets.MagicPixel.Value;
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
                sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(col, 0.88f * a),
                    segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW), SpriteEffects.None, 0f);
                if (depthNorm > 0.35f)
                {
                    sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(Color.White, (0.42f + 0.36f * flipGlint) * a),
                        segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW * 0.42f), SpriteEffects.None, 0f);
                }
            }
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
        bool isBackgroundPass)
    {
        float zA = edge.DepthZA;
        float zB = edge.DepthZB;
        Vector2 wA = edge.WorldA;
        Vector2 wB = edge.WorldB;

        if (zA < Phase2NearClipZ && zB < Phase2NearClipZ)
            return;

        if (zA < Phase2NearClipZ)
        {
            float t = (Phase2NearClipZ - zA) / Math.Max(0.0001f, zB - zA);
            wA = Vector2.Lerp(wA, wB, t);
            zA = Phase2NearClipZ;
        }
        else if (zB < Phase2NearClipZ)
        {
            float t = (Phase2NearClipZ - zB) / Math.Max(0.0001f, zA - zB);
            wB = Vector2.Lerp(wB, wA, t);
            zB = Phase2NearClipZ;
        }

        if (isBackgroundPass)
        {
            if (zA < Phase2BgFgSplitZ && zB < Phase2BgFgSplitZ) return;
            if (zA < Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zA) / Math.Max(0.0001f, zB - zA);
                wA = Vector2.Lerp(wA, wB, t);
                zA = Phase2BgFgSplitZ;
            }
            else if (zB < Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zB) / Math.Max(0.0001f, zA - zB);
                wB = Vector2.Lerp(wB, wA, t);
                zB = Phase2BgFgSplitZ;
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
            }
            else if (zB > Phase2BgFgSplitZ)
            {
                float t = (Phase2BgFgSplitZ - zB) / Math.Min(-0.0001f, zA - zB);
                wB = Vector2.Lerp(wB, wA, t);
                zB = Phase2BgFgSplitZ;
            }
        }

        GetConstell3DPalette(edge.ColorKind, out Color primary, out Color secondary, out Color accent);
        Color darkInk = new(14, 2, 18);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        // Адаптивное число подсегментов по глубине наклона: плоские = 2, средние = 4, глубокие Z-тросы = 6!
        float zSpan = MathF.Abs(zB - zA);
        int subSegs = zSpan < 0.16f ? 2 : (zSpan < 0.55f ? 4 : 6);
        int collarSeg = (subSegs + 1) / 2;
        bool allowCollar = zSpan > 0.24f || (((int)edge.Seed & 1) == 0);

        Vector2 prevSc = ProjectWorldPoint3D(wA, zA, canvasCenter, view, pad);
        Vector2 endSc = ProjectWorldPoint3D(wB, zB, canvasCenter, view, pad);

        // Быстрый отсев полностью заэкрановых рёбер расширенного +900px пояса паутины (0 лишних draw calls!)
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
                        float coreW = Math.Clamp(17.5f * invZ * (1f + 0.58f * planePeak), 2.2f, 64f);
                        float auraW = coreW * MathHelper.Lerp(2.40f, 3.30f, planePeak);
                        float rot = delta.ToRotation();
                        float shimmer = 0.88f + 0.12f * MathF.Sin(time * (14f + 12f * planePeak) + edge.Seed + uMid * 5.2f);
                        float aDraw = Math.Clamp(segAlpha * shimmer, 0f, 1f);

                        float drawLen = len + 3.0f;
                        Color midCol = Color.Lerp(primary, secondary, 0.36f + 0.44f * planePeak);
                        Color hotCore = Color.Lerp(secondary, Color.White, MathHelper.SmoothStep(0.18f, 1.0f, approach + 0.45f * planePeak));

                        sb.Draw(ribbon, prevSc, null, Emission(primary, (0.36f + 0.36f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, auraW / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Emission(midCol, (0.74f + 0.26f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Emission(hotCore, (0.72f + 0.28f * planePeak) * aDraw),
                            rot, ribOrig, new Vector2(drawLen / ribbon.Width, (coreW * (0.28f + 0.24f * planePeak)) / ribbon.Height), SpriteEffects.None, 0f);

                        // Перспективное 2.5D-кольцо-муфта в центре нити (усиливает чтение 3D-наклона!)
                        if (allowCollar && s == collarSeg && zMid <= 2.55f && zMid >= 0.44f)
                        {
                            float ringDiam = coreW * 2.20f;
                            Vector2 scale25D = new((ringDiam * 0.30f) / shock.Width, ringDiam / shock.Height);
                            sb.Draw(shock, 0.5f * (prevSc + curSc), null, Emission(accent, 0.64f * aDraw),
                                rot, shockOrig, scale25D, SpriteEffects.None, 0f);
                        }
                    }
                }
            }

            prevSc = curSc;
        }

        // БЕГУЩИЕ CROSS-FLARE ВСПЫШКИ ПО ЛИНИЯМ ПРИ ПРИБЛИЖЕНИИ К ЭКРАНУ (zMin <= 2.35)!
        // Чем ближе нить к экрану, тем ярче и быстрее по ней несутся острые 4-лучевые звёздные вспышки!
        float edgeNearestZ = Math.Min(zA, zB);
        if (edgeNearestZ <= 2.35f)
        {
            int flareCount = edgeNearestZ <= 1.55f ? 2 : 1;
            float runSpeed = 1.28f + 0.36f * Math.Clamp((2.35f - edgeNearestZ) / 1.35f, 0f, 1f);

            for (int f = 0; f < flareCount; f++)
            {
                float rawU = (time * runSpeed + edge.Seed * 0.19f + f * 0.52f) % 1f;
                // На глубоких Z-тросах вспышки бегут от дальнего конца прямо на игрока;
                // на плоских линиях — пара вспышек мчится навстречу друг другу вдоль ребра!
                bool reverseDir = zSpan > 0.14f ? (zA < zB) : ((f & 1) == 1);
                float u = reverseDir ? (1f - rawU) : rawU;

                float zp = MathHelper.Lerp(zA, zB, u);
                if (zp <= Phase2NearClipZ + 0.05f || zp > 2.38f)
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

        // Треск молнии строго на активных нитях, подходящих к плоскости игрока (максимум драйва при 60 FPS!)
        if (hasBoltSpan && maxPlanePeakOnSeg > 0.18f && Vector2.DistanceSquared(boltStart, boltEnd) > 20f * 20f)
        {
            float boltOp = Math.Clamp((0.26f + 0.72f * maxPlanePeakOnSeg) * opacity, 0f, 1f);
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: boltStart,
                endScreenPos: boltEnd,
                seed: MathF.Floor(time * 24f) * 2.9f + edge.Seed * 7.3f,
                thicknessPx: 1.5f + 2.0f * maxPlanePeakOnSeg,
                maxDisplacementPx: 8f + 14f * maxPlanePeakOnSeg,
                opacity: boltOp,
                darkShadowColor: darkInk,
                primaryGlowColor: accent,
                coreColor: Color.White,
                spawnBranches: false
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

        GetConstell3DPalette(star.ColorKind, out Color primary, out Color secondary, out Color accent);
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
            case 4: // Pure Radiant White (Tornado Stars ONLY!)
                outerGlow = new Color(204, 224, 255);
                midTrail = new Color(242, 248, 255);
                coreCol = Color.White;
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

            // Полосы несутся СПРАВА НАЛЕВО, вылетая за левый край и возвращаясь справа
            float spanX = canvasSize.X + 760f;
            float headX = (canvasSize.X + 360f) - phase * spanX;
            float arcLen = MathHelper.Lerp(320f, 640f, Hash01(b * 41.3f));

            Color bandCol = (b % 2 == 0) ? new Color(235, 244, 255) : new Color(196, 216, 246);

            const int segs = 10;
            Vector2 EvalArcPt(float x)
            {
                float nx = (x / Math.Max(1f, canvasSize.X)) * 2f - 1f;
                // Полукруглый изгиб стенки смерча вокруг игрока!
                float archOffset = (nx * nx - 0.35f) * 78f * (yNorm < 0.5f ? -1f : 1f);
                float wave = MathF.Sin(x * 0.0045f + time * 4.5f + b * 1.7f) * 14f;
                return new Vector2(x, baseY + archOffset + wave);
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

        Color silverMist = new(206, 228, 255);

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

            float lineLen = canvasSize.X * MathHelper.Lerp(0.42f, 0.88f, cue);
            Vector2 rightEdge = new(canvasSize.X - 18f, yCanvas);
            sb.Draw(ribbon, rightEdge, null, Emission(silverMist, 0.14f * cue * pulse),
                MathHelper.Pi, ribOrig, new Vector2(lineLen / ribbon.Width, (12f * cue) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, rightEdge, null, Emission(Color.White, 0.36f * cue * pulse),
                MathHelper.Pi, ribOrig, new Vector2((lineLen * 0.85f) / ribbon.Width, (2.2f + 1.2f * cue) / ribbon.Height), SpriteEffects.None, 0f);

            Vector2 markerPos = new(canvasSize.X - 42f, yCanvas);
            float starSz = MathHelper.Lerp(20f, 40f, cue) * pulse;
            sb.Draw(bloom, markerPos, null, Emission(silverMist, 0.36f * cue),
                0f, bloomOrig, (starSz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, markerPos, null, Emission(Color.White, 0.92f * cue),
                0f, diamOrig, new Vector2((starSz * 1.45f) / diamond.Width, (starSz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, markerPos, null, Emission(Color.White, 0.92f * cue),
                MathHelper.PiOver2, diamOrig, new Vector2((starSz * 0.92f) / diamond.Width, (starSz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);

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
        if (z <= Phase2NearClipZ || z > 3.95f)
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
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct Phase3WebNodeSnapshot(
        Vector2 WorldAtZ1,
        float DepthZ,
        float SpawnDepthZ,
        float Seed
    );

    public readonly record struct Phase3WebEdgeSnapshot(
        Vector2 WorldA,
        float DepthZA,
        Vector2 WorldB,
        float DepthZB,
        float MaxSpawnZ,
        float Seed,
        bool IsLongitudinal
    );

    /// <summary>
    /// Боевое препятствие Акта 2 (ИСКЛЮЧИТЕЛЬНО светящиеся 3D-созвездия, БЕЗ сплошной заливки!):
    ///   Kind 0 = HorizontalWall (горизонтальная стена-созвездие)
    ///   Kind 1 = SideWall (боковая стена-созвездие)
    ///   Kind 2 = TriCutoutCircle (круговое созвездие с 3 треугольными вырезами для пролёта!)
    ///   Kind 3 = Ring45Pocket (круговое созвездие с 45°-карманом для пролёта)
    ///   Kind 4 = GridConstell (сетка-созвездие 3x3 с открытой ячейкой: AuxA = openCol, AuxB = openRow)
    ///   Kind 5 = MovingPocketWall (стена-созвездие с движущимся карманом: AuxA = pocketOffset, AuxB = pocketHalfSize, AuxInt = 0:Horiz / 1:Vert)
    ///   Kind 6 = CornerTriangle (диагональный треугольник-созвездие; AuxInt 0=TL, 1=TR, 2=BL, 3=BR — отражённый свободный угол!)
    /// </summary>
    public readonly record struct Phase3ConstellObstacleSnapshot(
        Vector2 CenterWorld,
        float HalfSizeX,
        float HalfSizeY,
        float DepthZ,
        float SpawnDepthZ,
        float Rotation,
        float AuxA,
        float AuxB,
        int AuxInt,
        float Seed,
        byte Kind,
        byte PaletteId,
        float PlaneFlash01,
        float RedHighlight01 = 1f
    );

    /// <summary>
    /// Декоративное космическое тело на флангах Акта 2 (100% НЕ дамажит, летит сбоку с Z-VectorBlur!):
    ///   Kind 0 = Раскалённая магмовая планета
    ///   Kind 1 = Ослепительная звезда-гигант
    ///   Kind 2 = Сатурн (золотистые полосы + широкие 3D-кольца со щелью Кассини!)
    ///   Kind 3 = Лазурный газовый гигант с ледяными кольцами
    ///   Kind 4 = Багрово-янтарный газовый гигант (Юпитер)
    ///   Kind 5 = Пустотная разломная сфера
    ///   Kind 6 = Релятивистский пульсар (вращающиеся двойные джеты!)
    ///   Kind 7 = Боковое декоративное созвездие с Z-VectorBlur
    ///   Kind 8 = Боковой вращающийся глиф с Z-VectorBlur
    /// </summary>
    public readonly record struct Phase3ScenicBodySnapshot(
        Vector2 CenterWorld,
        float RadiusWorld,
        float DepthZ,
        float SpawnDepthZ,
        float SpeedZ,
        float TiltRad,
        float Seed,
        byte Kind
    );

    public readonly record struct Phase3TransitionRenderState(
        byte Stage,              // 1 = Whiteout, 2 = Act1 White/InkWeb, 3 = Flicker, 4 = Act2 Black/ConstellBlocks
        float WhiteoutAlpha,
        float ZOffset,
        float ZSpeed01,
        float TotalProgress01,
        float Act1Distance01,
        bool BoostingSpace,
        float BoostHintAlpha,
        Vector2 ArenaCenterWorld,
        Vector2 PlayerWorld,
        Vector2 PlayerVelocity,
        bool PlayerHurting,
        Vector2 FleeingMinaWorld,
        float FleeingMinaZ,
        bool FleeingMinaVisible,
        AbyssZAmbushSnapshot Act2Ballistic
    );

    private static bool _checkedCosmicPlanetFx;
    private static Effect? _cosmicPlanetFx;

    private readonly struct Phase3SortItem : IComparable<Phase3SortItem>
    {
        public readonly float Z;
        public readonly byte Kind; // 0 = WebEdge, 1 = WebNode, 2 = ConstellObstacle, 3 = FleeingMina, 4 = ScenicBody
        public readonly int Index;

        public Phase3SortItem(float z, byte kind, int index)
        {
            Z = z;
            Kind = kind;
            Index = index;
        }

        public int CompareTo(Phase3SortItem other)
        {
            int c = other.Z.CompareTo(Z);
            return c != 0 ? c : Kind.CompareTo(other.Kind);
        }
    }

    private const int Phase3SortScratchCap = 1024;
    private static readonly Phase3SortItem[] _p3SortScratch = new Phase3SortItem[Phase3SortScratchCap];

    private static Effect? GetCosmicPlanetEffect()
    {
        if (!_checkedCosmicPlanetFx)
        {
            _checkedCosmicPlanetFx = true;
            const string path = "helluvia01/Content/Effects/MinaCosmicPlanet";
            if (ModContent.FileExists(path + ".fxb"))
                _cosmicPlanetFx = GetShader(path);
        }
        return _cosmicPlanetFx is { IsDisposed: false } fx ? fx : null;
    }

    private static Vector2 ProjectPhase3Point(Vector2 worldPos, float z, Vector2 canvasCenter, Matrix view, Vector2 pad)
    {
        Vector2 flat = Vector2.Transform(worldPos - Main.screenPosition, view) + pad;
        return canvasCenter + (flat - canvasCenter) / Math.Max(0.22f, z);
    }

    // =========================================================================
    // BACKGROUND PASS (z > 1.05)
    // =========================================================================
    public static void DrawPhase3TransitionBackground(
        SpriteBatch sb,
        in Phase3TransitionRenderState state,
        ReadOnlySpan<Phase3WebNodeSnapshot> webNodes,
        ReadOnlySpan<Phase3WebEdgeSnapshot> webEdges,
        ReadOnlySpan<Vector3> fleeingMinaTrail,
        ReadOnlySpan<Phase3ConstellObstacleSnapshot> obstacles,
        ReadOnlySpan<Phase3ScenicBodySnapshot> scenicBodies,
        ReadOnlySpan<Vector3> ballisticTrail,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || viewportWidth <= 0 || viewportHeight <= 0 || state.Stage == 0)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (vpSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        if (state.Stage == 1)
        {
            sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White * Math.Clamp(state.WhiteoutAlpha, 0f, 1f));
            return;
        }

        if (state.Stage == 2 || state.Stage == 3)
        {
            sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), new Color(248, 249, 252));
            DrawPhase3WhiteDepthField(sb, vpCenter, vpSize, state.ZOffset, state.BoostingSpace, time);

            int count = 0;
            int eCap = Math.Min(webEdges.Length, 640);
            for (int i = 0; i < eCap && count < Phase3SortScratchCap; i++)
            {
                if (webEdges[i].DepthZA > Phase2BgFgSplitZ || webEdges[i].DepthZB > Phase2BgFgSplitZ)
                    _p3SortScratch[count++] = new Phase3SortItem(0.5f * (webEdges[i].DepthZA + webEdges[i].DepthZB), 0, i);
            }
            int nCap = Math.Min(webNodes.Length, 320);
            for (int i = 0; i < nCap && count < Phase3SortScratchCap; i++)
            {
                if (webNodes[i].DepthZ > Phase2BgFgSplitZ)
                    _p3SortScratch[count++] = new Phase3SortItem(webNodes[i].DepthZ, 1, i);
            }
            if (state.FleeingMinaVisible && state.FleeingMinaZ > Phase2BgFgSplitZ && count < Phase3SortScratchCap)
                _p3SortScratch[count++] = new Phase3SortItem(state.FleeingMinaZ, 3, 0);

            if (count > 1)
                _p3SortScratch.AsSpan(0, count).Sort();

            for (int i = 0; i < count; i++)
            {
                ref readonly Phase3SortItem it = ref _p3SortScratch[i];
                switch (it.Kind)
                {
                    case 0:
                        DrawPhase3InkWebEdge3D(sb, in webEdges[it.Index], vpCenter, vpSize, view, pad, isBackgroundPass: true);
                        break;
                    case 1:
                        DrawPhase3InkWebNode3D(sb, in webNodes[it.Index], vpCenter, vpSize, view, pad, time);
                        break;
                    case 3:
                        DrawPhase3FleeingMinaStar(sb, state.FleeingMinaWorld, state.FleeingMinaZ, fleeingMinaTrail, vpCenter, vpSize, view, pad, time);
                        break;
                }
            }
            return;
        }

        // АКТ 2 (Фон z > 1.05): красивая космическая туманность из атаки созвездий красной сферы (DrawMinaDeepSky)!
        Vector2 playerPx = Vector2.Transform(state.PlayerWorld - Main.screenPosition, view) + pad;
        float nebulaRadius = MathF.Sqrt(viewportWidth * viewportWidth + viewportHeight * viewportHeight) * 0.72f + 220f;
        Viewport targetVp = new(0, 0, viewportWidth, viewportHeight);
        if (!DrawMinaDeepSky(sb, vpCenter, nebulaRadius, targetVp, screenSize, playerPx, stretch: 0.06f, ivory: false, opacity: 1f))
            sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), new Color(3, 3, 7));

        DrawPhase3BlackHyperspaceField(sb, vpCenter, vpSize, state.ZOffset, state.ZSpeed01, time);

        int bgCount = 0;
        int sCap = Math.Min(scenicBodies.Length, 64);
        for (int i = 0; i < sCap && bgCount < Phase3SortScratchCap; i++)
        {
            if (scenicBodies[i].DepthZ > Phase2BgFgSplitZ)
                _p3SortScratch[bgCount++] = new Phase3SortItem(scenicBodies[i].DepthZ, 4, i);
        }
        int oCap = Math.Min(obstacles.Length, 96);
        for (int i = 0; i < oCap && bgCount < Phase3SortScratchCap; i++)
        {
            if (obstacles[i].DepthZ > Phase2BgFgSplitZ)
                _p3SortScratch[bgCount++] = new Phase3SortItem(obstacles[i].DepthZ, 2, i);
        }

        if (bgCount > 1)
            _p3SortScratch.AsSpan(0, bgCount).Sort();

        for (int i = 0; i < bgCount; i++)
        {
            ref readonly Phase3SortItem it = ref _p3SortScratch[i];
            if (it.Kind == 4)
                DrawPhase3ScenicBody3D(sb, in scenicBodies[it.Index], vpCenter, vpSize, view, pad, time);
            else if (it.Kind == 2)
                DrawPhase3ConstellObstacle3D(sb, in obstacles[it.Index], state.ArenaCenterWorld, vpCenter, vpSize, view, pad, time);
        }

        if (state.Act2Ballistic.Active && state.Act2Ballistic.Stage == 2 && state.Act2Ballistic.DepthZ > Phase2BgFgSplitZ)
        {
            AbyssZAmbushSnapshot ballistic = state.Act2Ballistic;
            DrawPhase2BallisticZCross(sb, in ballistic, ballisticTrail, vpCenter, vpSize, view, pad, 1f, time);
        }
    }

    // =========================================================================
    // FOREGROUND PASS (z <= 1.05)
    // =========================================================================
    public static void DrawPhase3TransitionForeground(
        SpriteBatch sb,
        in Phase3TransitionRenderState state,
        ReadOnlySpan<Phase3WebNodeSnapshot> webNodes,
        ReadOnlySpan<Phase3WebEdgeSnapshot> webEdges,
        ReadOnlySpan<Vector3> fleeingMinaTrail,
        ReadOnlySpan<Phase3ConstellObstacleSnapshot> obstacles,
        ReadOnlySpan<Phase3ScenicBodySnapshot> scenicBodies,
        ReadOnlySpan<Vector2> playerTrail,
        ReadOnlySpan<Vector3> ballisticTrail,
        int canvasWidth,
        int canvasHeight)
    {
        if (Main.dedServ || canvasWidth <= 0 || canvasHeight <= 0 || state.Stage == 0)
            return;

        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 canvasCenter = canvasSize * 0.5f;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        if (state.Stage == 1)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.White * Math.Clamp(state.WhiteoutAlpha, 0f, 1f));
            if (state.WhiteoutAlpha < 0.99f)
                DrawPhase3PlayerGreenStar(sb, in state, playerTrail, canvasSize, view, pad, 1f - state.WhiteoutAlpha * 0.6f, time);
            return;
        }

        if (state.Stage == 2 || state.Stage == 3)
        {
            int count = 0;
            int eCap = Math.Min(webEdges.Length, 640);
            for (int i = 0; i < eCap && count < Phase3SortScratchCap; i++)
            {
                if (webEdges[i].DepthZA <= Phase2BgFgSplitZ || webEdges[i].DepthZB <= Phase2BgFgSplitZ)
                    _p3SortScratch[count++] = new Phase3SortItem(0.5f * (webEdges[i].DepthZA + webEdges[i].DepthZB), 0, i);
            }
            int nCap = Math.Min(webNodes.Length, 320);
            for (int i = 0; i < nCap && count < Phase3SortScratchCap; i++)
            {
                if (webNodes[i].DepthZ <= Phase2BgFgSplitZ)
                    _p3SortScratch[count++] = new Phase3SortItem(webNodes[i].DepthZ, 1, i);
            }
            if (state.FleeingMinaVisible && state.FleeingMinaZ <= Phase2BgFgSplitZ && count < Phase3SortScratchCap)
                _p3SortScratch[count++] = new Phase3SortItem(state.FleeingMinaZ, 3, 0);

            if (count > 1)
                _p3SortScratch.AsSpan(0, count).Sort();

            for (int i = 0; i < count; i++)
            {
                ref readonly Phase3SortItem it = ref _p3SortScratch[i];
                switch (it.Kind)
                {
                    case 0:
                        DrawPhase3InkWebEdge3D(sb, in webEdges[it.Index], canvasCenter, canvasSize, view, pad, isBackgroundPass: false);
                        break;
                    case 1:
                        DrawPhase3InkWebNode3D(sb, in webNodes[it.Index], canvasCenter, canvasSize, view, pad, time);
                        break;
                    case 3:
                        DrawPhase3FleeingMinaStar(sb, state.FleeingMinaWorld, state.FleeingMinaZ, fleeingMinaTrail, canvasCenter, canvasSize, view, pad, time);
                        break;
                }
            }

            DrawPhase3PlayerGreenStar(sb, in state, playerTrail, canvasSize, view, pad, 1f, time);
            return;
        }

        // АКТ 2 (Передний план z <= 1.05): пролетающие фланговые планеты + боевые созвездия + баллистика Мины + зелёная звёздочка!
        int fgCount = 0;
        int sCap = Math.Min(scenicBodies.Length, 64);
        for (int i = 0; i < sCap && fgCount < Phase3SortScratchCap; i++)
        {
            if (scenicBodies[i].DepthZ <= Phase2BgFgSplitZ)
                _p3SortScratch[fgCount++] = new Phase3SortItem(scenicBodies[i].DepthZ, 4, i);
        }
        int oCap = Math.Min(obstacles.Length, 96);
        for (int i = 0; i < oCap && fgCount < Phase3SortScratchCap; i++)
        {
            if (obstacles[i].DepthZ <= Phase2BgFgSplitZ)
                _p3SortScratch[fgCount++] = new Phase3SortItem(obstacles[i].DepthZ, 2, i);
        }

        if (fgCount > 1)
            _p3SortScratch.AsSpan(0, fgCount).Sort();

        for (int i = 0; i < fgCount; i++)
        {
            ref readonly Phase3SortItem it = ref _p3SortScratch[i];
            if (it.Kind == 4)
                DrawPhase3ScenicBody3D(sb, in scenicBodies[it.Index], canvasCenter, canvasSize, view, pad, time);
            else if (it.Kind == 2)
                DrawPhase3ConstellObstacle3D(sb, in obstacles[it.Index], state.ArenaCenterWorld, canvasCenter, canvasSize, view, pad, time);
        }

        if (state.Act2Ballistic.VanishFlash01 > 0.01f)
            DrawPhase2AmbushVanishPop(sb, state.Act2Ballistic.VanishWorld, state.Act2Ballistic.VanishFlash01, canvasSize, view, pad, 1f);

        if (state.Act2Ballistic.Active && state.Act2Ballistic.Stage == 2)
        {
            AbyssZAmbushSnapshot ballistic = state.Act2Ballistic;
            if (ballistic.DepthZ <= Phase2BgFgSplitZ)
                DrawPhase2BallisticZCross(sb, in ballistic, ballisticTrail, canvasCenter, canvasSize, view, pad, 1f, time);
            else
                DrawPhase2BallisticForegroundOverlay(sb, in ballistic, canvasCenter, canvasSize, view, pad, 1f, time);
        }

        DrawPhase3PlayerGreenStar(sb, in state, playerTrail, canvasSize, view, pad, 1f, time);
    }

    // =========================================================================
    // ACT 1: CRISP INK NEEDLES, TANGLED BLACK WEB v2, TRUE 3D FLEEING MINA
    // =========================================================================

    private static void DrawPhase3WhiteDepthField(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        float zOffset,
        bool boostingW,
        float time)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color inkFine = new(34, 36, 48);
        Color boostEmerald = new(16, 172, 104);

        // Острые тонкие штрихи скорости строго по периферии (без жирных размытых серых полос в центре!)
        const int lineCount = 64;
        for (int i = 0; i < lineCount; i++)
        {
            float baseZ = 0.35f + ((i * 0.6180339f + zOffset * 0.28f) % 1f) * 5.0f;
            float z = Math.Max(0.32f, 5.35f - baseZ);
            float zTail = z + (boostingW ? 0.92f : 0.42f);
            float ang = Hash01(i * 17.3f + 2.1f) * MathHelper.TwoPi;
            float rad = MathHelper.Lerp(380f, 1340f, Hash01(i * 31.7f + 5.9f));

            Vector2 off = ang.ToRotationVector2() * rad;
            Vector2 pHead = vpCenter + off / z;
            Vector2 pTail = vpCenter + off / zTail;
            if (pHead.X < -160f || pHead.X > vpSize.X + 160f || pHead.Y < -160f || pHead.Y > vpSize.Y + 160f)
                continue;

            Vector2 seg = pHead - pTail;
            float len = seg.Length();
            if (len < 2f || len > 560f) continue;

            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((5.2f - z) / 1.25f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.35f) / 0.55f, 0f, 1f));
            float a = fade * (boostingW ? 0.32f : 0.16f);
            float thick = Math.Clamp((boostingW ? 2.1f : 1.35f) / z, 0.85f, 3.6f);
            Color col = (boostingW && (i % 4 == 0)) ? boostEmerald : inkFine;

            sb.Draw(pixel, pTail, new Rectangle(0, 0, 1, 1), Surface(col, a),
                seg.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, thick), SpriteEffects.None, 0f);

            if ((i & 3) == 0 && z < 3.6f)
            {
                float sz = Math.Clamp(10f / z, 2.5f, 18f);
                sb.Draw(diamond, pHead, null, Surface(col, a * 1.1f),
                    time * 1.5f + i, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawPhase3InkWebEdge3D(
        SpriteBatch sb,
        in Phase3WebEdgeSnapshot edge,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        bool isBackgroundPass)
    {
        float zA = edge.DepthZA;
        float zB = edge.DepthZB;
        Vector2 wA = edge.WorldA;
        Vector2 wB = edge.WorldB;

        if (zA < Phase2NearClipZ && zB < Phase2NearClipZ) return;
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

        Vector2 p0 = ProjectPhase3Point(wA, zA, canvasCenter, view, pad);
        Vector2 p1 = ProjectPhase3Point(wB, zB, canvasCenter, view, pad);
        if (Math.Max(p0.X, p1.X) < -180f || Math.Min(p0.X, p1.X) > canvasSize.X + 180f ||
            Math.Max(p0.Y, p1.Y) < -180f || Math.Min(p0.Y, p1.Y) > canvasSize.Y + 180f)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float zSpan = MathF.Abs(zB - zA);
        int segs = zSpan < 0.22f ? 2 : (zSpan < 0.72f ? 4 : 6);
        Vector2 prevSc = p0;

        Color pureBlack = new(6, 6, 10);
        Color inkSlate = new(44, 46, 58);
        Color dangerCrimson = new(214, 16, 48);

        for (int s = 1; s <= segs; s++)
        {
            float u1 = s / (float)segs;
            float uMid = (s - 0.5f) / segs;
            Vector2 wCur = Vector2.Lerp(wA, wB, u1);
            float zCur = MathHelper.Lerp(zA, zB, u1);
            float zMid = MathHelper.Lerp(zA, zB, uMid);

            Vector2 curSc = ProjectPhase3Point(wCur, zCur, canvasCenter, view, pad);
            Vector2 d = curSc - prevSc;
            float len = d.Length();
            if (len > 0.5f && len < 2600f)
            {
                float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((edge.MaxSpawnZ + 0.15f - zMid) / 1.25f, 0f, 1f));
                float nearFade = zMid < 0.85f
                    ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((zMid - Phase2NearClipZ) / 0.58f, 0f, 1f))
                    : 1f;
                float depthContrast = MathHelper.SmoothStep(0.16f, 1.0f, Math.Clamp(1.65f / Math.Max(0.75f, zMid), 0f, 1f));
                float a = spawnFade * nearFade * depthContrast;
                if (a > 0.015f)
                {
                    float planeProx = Math.Clamp(1f - MathF.Abs(zMid - 1.0f) / 0.20f, 0f, 1f);
                    float planePeak = planeProx * planeProx;
                    float invZ = 1f / Math.Max(0.26f, zMid);
                    float baseW = edge.IsLongitudinal ? 3.2f : 5.8f;
                    float lineW = Math.Clamp(baseW * invZ * (1f + 0.45f * planePeak), 1.0f, 18f);
                    float rot = d.ToRotation();

                    // Идеально выровненный ало-пепельный кант (через тот же pixel — 0 сдвига и 0 зазоров на стыках!)
                    if (planePeak > 0.05f || !edge.IsLongitudinal)
                    {
                        Color haloCol = Color.Lerp(inkSlate, dangerCrimson, planePeak * 0.92f);
                        sb.Draw(pixel, prevSc, new Rectangle(0, 0, 1, 1), Surface(haloCol, (0.20f + 0.46f * planePeak) * a),
                            rot, new Vector2(0f, 0.5f), new Vector2(len + 1.5f, lineW * (1.85f + 0.85f * planePeak)), SpriteEffects.None, 0f);
                    }
                    sb.Draw(pixel, prevSc, new Rectangle(0, 0, 1, 1), Surface(pureBlack, Math.Clamp((0.78f + 0.22f * planePeak) * a, 0f, 1f)),
                        rot, new Vector2(0f, 0.5f), new Vector2(len + 1.5f, lineW), SpriteEffects.None, 0f);
                }
            }
            prevSc = curSc;
        }
    }

    private static void DrawPhase3InkWebNode3D(
        SpriteBatch sb,
        in Phase3WebNodeSnapshot node,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float time)
    {
        float z = node.DepthZ;
        if (z <= Phase2NearClipZ || z >= node.SpawnDepthZ + 0.1f) return;

        Vector2 sc = ProjectPhase3Point(node.WorldAtZ1, z, canvasCenter, view, pad);
        if (sc.X < -160f || sc.X > canvasSize.X + 160f || sc.Y < -160f || sc.Y > canvasSize.Y + 160f) return;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((node.SpawnDepthZ - z) / 0.95f, 0f, 1f));
        float nearFade = z < 0.85f ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2NearClipZ) / 0.58f, 0f, 1f)) : 1f;
        float depthContrast = MathHelper.SmoothStep(0.22f, 1.0f, Math.Clamp(1.65f / Math.Max(0.75f, z), 0f, 1f));
        float a = spawnFade * nearFade * depthContrast;
        if (a <= 0.02f) return;

        float planeProx = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.22f, 0f, 1f);
        float planePeak = planeProx * planeProx;
        float invZ = 1f / Math.Max(0.26f, z);
        float sz = Math.Clamp(30f * invZ * (1f + 0.32f * planePeak), 6f, 84f);
        float spin = time * 1.4f + node.Seed;

        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color black = new(8, 8, 12);
        Color accent = Color.Lerp(new Color(55, 56, 68), new Color(214, 18, 52), planePeak);

        if (z < 2.8f)
        {
            sb.Draw(shock, sc, null, Surface(accent, (0.30f + 0.46f * planePeak) * a),
                spin, shockOrig, (sz * 0.92f) / shock.Width, SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, sc, null, Surface(black, 0.96f * a),
            spin, diamOrig, new Vector2((sz * 1.25f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(black, 0.96f * a),
            spin + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.25f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(planePeak > 0.35f ? new Color(235, 24, 58) : Color.White, 0.92f * a),
            0f, diamOrig, new Vector2((sz * 0.26f) / diamond.Width, (sz * 0.26f) / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Убегающая Мина в форме красной звезды в ЧЕСТНОМ 3D-пространстве (X, Y, Z) с 3D-шлейфом глубины!
    /// </summary>
    private static void DrawPhase3FleeingMinaStar(
        SpriteBatch sb,
        Vector2 worldPos,
        float z,
        ReadOnlySpan<Vector3> trail3D,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float time)
    {
        float safeZ = Math.Max(0.45f, z);
        Vector2 sc = ProjectPhase3Point(worldPos, safeZ, canvasCenter, view, pad);
        if (sc.X < -280f || sc.X > canvasSize.X + 280f || sc.Y < -280f || sc.Y > canvasSize.Y + 280f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Color inkBlack = new(10, 4, 14);
        Color vividRed = new(232, 16, 48);

        // 1. Честный 3D-шлейф полёта Мины (каждая точка проецируется со своим реальным Z — сразу читается нырок в глубину!)
        if (trail3D.Length >= 2)
        {
            Vector2 prevSc = sc;
            for (int k = 1; k < trail3D.Length; k++)
            {
                Vector3 tp = trail3D[k];
                if (tp.Z <= 0.30f) break;

                Vector2 curSc = ProjectPhase3Point(new Vector2(tp.X, tp.Y), tp.Z, canvasCenter, view, pad);
                Vector2 seg = curSc - prevSc;
                float len = seg.Length();
                float inv = 1f - (k / (float)trail3D.Length);
                float tInvZ = 1f / Math.Max(0.45f, tp.Z);

                if (len > 1f && len < 480f)
                {
                    float rot = seg.ToRotation();
                    float w = Math.Clamp(22f * tInvZ * inv, 2.2f, 34f);
                    float aSeg = inv * inv * 0.78f;

                    sb.Draw(ribbon, prevSc, null, Surface(inkBlack, aSeg * 0.65f),
                        rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, (w * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Surface(vividRed, aSeg * 0.92f),
                        rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 0.75f) / ribbon.Height), SpriteEffects.None, 0f);
                }

                // Перспективные кольца глубины вдоль траектории Мины (подчёркивают движение по оси Z!)
                if (k == 3 || k == 6 || k == 9)
                {
                    float rD = Math.Clamp(64f * tInvZ * inv, 10f, 88f);
                    sb.Draw(shock, curSc, null, Surface(vividRed, inv * 0.48f),
                        time * 2.5f + k, shockOrig, rD / shock.Width, SpriteEffects.None, 0f);
                }

                prevSc = curSc;
            }
        }

        // 2. Сама звезда Мины с выраженным 1/z масштабированием
        float invZ = 1f / safeZ;
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 18f);
        float sz = Math.Clamp(142f * MathF.Pow(invZ, 1.12f), 22f, 210f) * pulse;
        float spin = time * 3.6f;

        sb.Draw(bloom, sc, null, Surface(vividRed, 0.42f),
            0f, bloomOrig, (sz * 1.95f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Surface(inkBlack, 0.88f),
            spin, shockOrig, new Vector2((sz * 1.32f) / shock.Width, (sz * 0.50f) / shock.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Surface(vividRed, 0.85f),
            -spin * 1.35f, shockOrig, new Vector2((sz * 1.08f) / shock.Width, (sz * 0.42f) / shock.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc, null, Surface(inkBlack, 1.0f),
            spin * 0.5f, diamOrig, new Vector2((sz * 1.82f) / diamond.Width, (sz * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(inkBlack, 1.0f),
            spin * 0.5f + MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.82f) / diamond.Width, (sz * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(vividRed, 0.98f),
            spin * 0.5f + MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.22f) / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(vividRed, 0.98f),
            spin * 0.5f - MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.22f) / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc, null, Surface(Color.White, 0.96f),
            0f, diamOrig, new Vector2((sz * 0.56f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(Color.White, 0.96f),
            MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.56f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // ACT 2: CLEAN BLACK HYPERSPACE + PURE CONSTELLATION OBSTACLES + SCENIC FLY-BYS
    // =========================================================================

    private static void DrawPhase3BlackHyperspaceField(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        float zOffset,
        float zSpeed01,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        // Периферийный гиперскоростной поток звёзд (центр остаётся чистым и тёмным для идеальной читаемости созвездий!)
        const int starCount = 92;
        float speedStretch = 0.26f + 0.58f * Math.Clamp(zSpeed01, 0f, 1.6f);
        for (int i = 0; i < starCount; i++)
        {
            float baseZ = ((i * 0.6180339f + zOffset * 0.34f) % 1f) * 4.9f;
            float z = Math.Max(0.28f, 5.20f - baseZ);
            float zTail = z + speedStretch;
            float ang = Hash01(i * 19.7f + 1.3f) * MathHelper.TwoPi;
            // Выталкиваем лучи подальше от центра (rad >= 340 px) — убирает «белые спички» по центру экрана!
            float rad = MathHelper.Lerp(340f, 1480f, Hash01(i * 43.1f + 7.4f));

            Vector2 off = ang.ToRotationVector2() * rad;
            Vector2 head = vpCenter + off / z;
            Vector2 tail = vpCenter + off / zTail;
            if (head.X < -160f || head.X > vpSize.X + 160f || head.Y < -160f || head.Y > vpSize.Y + 160f)
                continue;

            float distFromCenter = Vector2.Distance(head, vpCenter);
            float centerQuiet = MathHelper.SmoothStep(0.18f, 1.0f, Math.Clamp((distFromCenter - 110f) / 260f, 0f, 1f));
            float fade = centerQuiet
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((5.05f - z) / 1.15f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.28f) / 0.55f, 0f, 1f));
            if (fade <= 0.02f) continue;

            Color col = (i % 4) switch
            {
                0 => new Color(188, 218, 255),
                1 => new Color(112, 198, 255),
                2 => new Color(255, 194, 134),
                _ => new Color(178, 138, 255)
            };

            Vector2 seg = head - tail;
            float len = seg.Length();
            if (len > 1.2f && len < 620f)
            {
                float w = Math.Clamp(3.6f / z, 0.9f, 7.2f);
                sb.Draw(ribbon, tail, null, Emission(col, 0.42f * fade),
                    seg.ToRotation(), ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 2.1f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, tail, null, Emission(Color.White, 0.58f * fade),
                    seg.ToRotation(), ribOrig, new Vector2((len + 1f) / ribbon.Width, (w * 0.45f) / ribbon.Height), SpriteEffects.None, 0f);
            }

            float sz = Math.Clamp(11f / z, 2.6f, 22f);
            sb.Draw(diamond, head, null, Emission(Color.White, 0.72f * fade),
                0f, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, head, null, Emission(Color.White, 0.72f * fade),
                MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    // === ХЕЛПЕРЫ 3D-СОЗВЕЗДИЙ АКТА 2: БЕЛАЯ СЕТКА + ПРОГРЕССИВНАЯ КРАСНАЯ ПОДСВЕТКА 1–2 БЛИЖАЙШИХ ФИГУР ===

    private static float VertexDepthZ(float baseZ, float seed, int index, float amp = 0.055f)
    {
        float nearDamp = MathHelper.SmoothStep(0f, 1f, Math.Clamp((baseZ - 0.90f) / 1.45f, 0f, 1f));
        float off = (Hash01(seed * 11.7f + index * 19.3f) - 0.5f) * 2f * amp * nearDamp;
        return Math.Max(Phase2NearClipZ + 0.05f, baseZ + off);
    }

    private static void DrawConstellSegment3D(
        SpriteBatch sb,
        Vector2 wA,
        float zA,
        Vector2 wB,
        float zB,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float baseWidth,
        Color primary,
        Color edgeCol,
        Color accent,
        float alpha,
        float warnGlow,
        float seed,
        float time,
        bool isOutline,
        bool allowGlint = true,
        float windowGlow01 = 0f)
    {
        if (zA <= Phase2NearClipZ + 0.02f && zB <= Phase2NearClipZ + 0.02f)
            return;
        float safeZA = Math.Max(Phase2NearClipZ + 0.04f, zA);
        float safeZB = Math.Max(Phase2NearClipZ + 0.04f, zB);

        Vector2 p0 = ProjectPhase3Point(wA, safeZA, canvasCenter, view, pad);
        Vector2 p1 = ProjectPhase3Point(wB, safeZB, canvasCenter, view, pad);
        if (Math.Max(p0.X, p1.X) < -180f || Math.Min(p0.X, p1.X) > canvasSize.X + 180f ||
            Math.Max(p0.Y, p1.Y) < -180f || Math.Min(p0.Y, p1.Y) > canvasSize.Y + 180f)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float zSpan = MathF.Abs(safeZB - safeZA);
        int segs = zSpan > 0.05f ? 3 : 2;
        Vector2 prevSc = p0;

        float wg = Math.Clamp(windowGlow01, 0f, 1f);
        float baseAuraMul = isOutline ? 2.30f : 1.90f;
        float auraMul = MathHelper.Lerp(baseAuraMul, 3.55f, wg);
        float baseBodyA = isOutline ? (0.76f + 0.24f * warnGlow) : (0.36f + 0.24f * warnGlow);
        float bodyAlphaBase = MathHelper.Lerp(baseBodyA, 1.0f, wg);
        float baseCoreA = isOutline ? (0.68f + 0.30f * warnGlow) : (0.26f + 0.22f * warnGlow);
        float coreAlphaBase = MathHelper.Lerp(baseCoreA, 0.94f + 0.06f * warnGlow, wg);
        Color coreColor = Color.Lerp(Color.White, new Color(255, 236, 240), wg);

        for (int s = 1; s <= segs; s++)
        {
            float u1 = s / (float)segs;
            float uMid = (s - 0.5f) / segs;
            float zCur = MathHelper.Lerp(safeZA, safeZB, u1);
            float zMid = MathHelper.Lerp(safeZA, safeZB, uMid);
            Vector2 wCur = Vector2.Lerp(wA, wB, u1);
            Vector2 curSc = (s == segs) ? p1 : ProjectPhase3Point(wCur, zCur, canvasCenter, view, pad);

            Vector2 d = curSc - prevSc;
            float len = d.Length();
            if (len > 1.5f && len < 2600f)
            {
                float invZ = 1f / Math.Max(0.24f, zMid);
                float shimmer = 0.88f + 0.12f * MathF.Sin(time * 14f + seed + uMid * 5.0f);
                float maxCap = MathHelper.Lerp(isOutline ? 30f : 13f, 42f, wg);
                float coreW = Math.Clamp(baseWidth * invZ * (1f + 0.45f * warnGlow), isOutline ? 1.8f : 1.0f, maxCap);
                float rot = d.ToRotation();
                float aSeg = alpha * shimmer;

                if (wg > 0.04f)
                {
                    // Широкое неоново-красное свечение разгорается пропорционально wg (0 на дальних фигурах, 100% на ближайшей!)
                    sb.Draw(ribbon, prevSc, null, Emission(primary, Math.Clamp(0.38f * wg * (1f + 0.40f * warnGlow) * aSeg, 0f, 1f)),
                        rot, ribOrig, new Vector2((len + 6f) / ribbon.Width, (coreW * 5.6f) / ribbon.Height), SpriteEffects.None, 0f);
                }

                float primaryAuraA = MathHelper.Lerp(isOutline ? 0.34f : 0.16f, 0.84f, wg);
                sb.Draw(ribbon, prevSc, null, Emission(primary, Math.Clamp(primaryAuraA * (1f + 0.45f * warnGlow) * aSeg, 0f, 1f)),
                    rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, (coreW * auraMul) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, prevSc, null, Emission(edgeCol, bodyAlphaBase * aSeg),
                    rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, prevSc, null, Emission(coreColor, coreAlphaBase * aSeg),
                    rot, ribOrig, new Vector2((len + 1f) / ribbon.Width, (coreW * MathHelper.Lerp(0.30f, 0.40f, wg)) / ribbon.Height), SpriteEffects.None, 0f);

                if (isOutline && s == (segs + 1) / 2 && zMid <= 3.05f && zMid >= 0.45f)
                {
                    float ringD = coreW * MathHelper.Lerp(1.95f, 2.40f, wg);
                    sb.Draw(shock, 0.5f * (prevSc + curSc), null, Emission(accent, MathHelper.Lerp(0.45f, 0.78f, wg) * aSeg),
                        rot, shockOrig, new Vector2((ringD * 0.30f) / shock.Width, ringD / shock.Height), SpriteEffects.None, 0f);
                }
            }
            prevSc = curSc;
        }

        // Бегающие блики-вспышки вдоль линий
        float zMin = Math.Min(safeZA, safeZB);
        if (allowGlint && zMin <= 3.65f)
        {
            float closeFactor = MathHelper.SmoothStep(0f, 1f, Math.Clamp((3.65f - zMin) / 2.25f, 0f, 1f));
            float runSpeed = MathHelper.Lerp(isOutline ? 1.25f : 0.95f, 1.65f, wg) + 0.45f * warnGlow;
            float rawU = (time * runSpeed + seed * 0.23f) % 1f;
            float u = (((int)seed & 1) == 1) ? (1f - rawU) : rawU;
            float zp = MathHelper.Lerp(safeZA, safeZB, u);
            Vector2 wp = Vector2.Lerp(wA, wB, u);
            Vector2 gSc = ProjectPhase3Point(wp, zp, canvasCenter, view, pad);

            if (gSc.X >= -90f && gSc.X <= canvasSize.X + 90f && gSc.Y >= -90f && gSc.Y <= canvasSize.Y + 90f)
            {
                float edgeEnv = MathF.Sin(rawU * MathHelper.Pi);
                float gAlpha = Math.Clamp(closeFactor * (0.28f + 0.72f * edgeEnv) * alpha, 0f, 1f);
                if (gAlpha > 0.04f)
                {
                    float invZG = 1f / Math.Max(0.28f, zp);
                    float baseGLen = isOutline ? 40f : 26f;
                    float gLen = Math.Clamp(MathHelper.Lerp(baseGLen, 58f, wg) * invZG * (0.75f + 0.50f * warnGlow), 14f, 145f);
                    float uAhead = Math.Clamp(u + ((((int)seed & 1) == 1) ? -0.05f : 0.05f), 0f, 1f);
                    Vector2 aheadSc = ProjectPhase3Point(Vector2.Lerp(wA, wB, uAhead), MathHelper.Lerp(safeZA, safeZB, uAhead), canvasCenter, view, pad);
                    float runRot = (aheadSc - gSc).SafeNormalize(Vector2.UnitX).ToRotation();

                    if (wg > 0.25f || isOutline)
                    {
                        DrawSharpCrossFlare(
                            screenPos: gSc,
                            forwardRotation: runRot,
                            progress: 0.14f,
                            maxLengthPx: gLen,
                            maxThicknessPx: Math.Clamp(gLen * 0.13f, 2.4f, 14f),
                            darkColor: new Color(14, 2, 18),
                            glowColor: wg > 0.25f ? primary : accent,
                            coreColor: Color.White,
                            opacity: gAlpha,
                            crossRatio: 0.62f
                        );
                    }
                    else
                    {
                        sb.Draw(bloom, gSc, null, Emission(accent, 0.36f * gAlpha),
                            0f, bloomOrig, (gLen * 0.90f) / bloom.Width, SpriteEffects.None, 0f);
                        sb.Draw(diamond, gSc, null, Emission(Color.White, 0.88f * gAlpha),
                            runRot, diamOrig, new Vector2(gLen / diamond.Width, (gLen * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
                        sb.Draw(diamond, gSc, null, Emission(Color.White, 0.88f * gAlpha),
                            runRot + MathHelper.PiOver2, diamOrig, new Vector2((gLen * 0.65f) / diamond.Width, (gLen * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                    }
                }
            }
        }
    }

    private static void DrawConstellNode3D(
        SpriteBatch sb,
        Vector2 worldPos,
        float z,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float baseSize,
        Color primary,
        Color accent,
        float alpha,
        float warnGlow,
        float spin,
        float redNodeGlow01 = 0f)
    {
        float safeZ = Math.Max(Phase2NearClipZ + 0.04f, z);
        Vector2 sc = ProjectPhase3Point(worldPos, safeZ, canvasCenter, view, pad);
        if (sc.X < -140f || sc.X > canvasSize.X + 140f || sc.Y < -140f || sc.Y > canvasSize.Y + 140f)
            return;

        float invZ = 1f / Math.Max(0.24f, safeZ);
        float nodeSz = Math.Clamp(baseSize * invZ * (1f + 0.32f * warnGlow), 5.0f, 82f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        float rg = Math.Clamp(redNodeGlow01, 0f, 1f);
        if (rg > 0.04f)
        {
            sb.Draw(bloom, sc, null, Emission(primary, Math.Clamp((0.52f + 0.28f * warnGlow) * rg * alpha, 0f, 1f)),
                0f, bloomOrig, (nodeSz * 2.55f) / bloom.Width, SpriteEffects.None, 0f);
        }
        float mainBloomA = MathHelper.Lerp(0.44f + 0.34f * warnGlow, 0.76f, rg);
        sb.Draw(bloom, sc, null, Emission(primary, Math.Clamp(mainBloomA * alpha, 0f, 1f)),
            0f, bloomOrig, (nodeSz * MathHelper.Lerp(1.48f, 1.62f, rg)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(accent, 0.96f * alpha),
            spin, diamOrig, new Vector2(nodeSz / diamond.Width, (nodeSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(Color.White, 1.0f * alpha),
            spin + MathHelper.PiOver2, diamOrig, new Vector2((nodeSz * 0.84f) / diamond.Width, (nodeSz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawConstellRectMesh(
        SpriteBatch sb,
        Vector2 centerWorld,
        float halfX,
        float halfY,
        float baseZ,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        int redEdgeMask,
        float redHighlight01,
        float alpha,
        float warnGlow,
        float seed,
        float time)
    {
        if (halfX < 10f || halfY < 10f) return;

        float rHot = Math.Clamp(redHighlight01, 0f, 1f);
        Color whitePrimary = new(184, 210, 246);
        Color whiteEdge = new(240, 246, 255);
        Color whiteInner = new(206, 224, 248);
        Color whiteAccent = Color.White;

        Color winPrimary = Color.Lerp(whitePrimary, new Color(255, 18, 52), rHot);
        Color winEdge = Color.Lerp(whiteEdge, new Color(255, 58, 92), rHot);
        Color winAccent = Color.Lerp(whiteAccent, new Color(255, 134, 156), rHot);

        float spin = time * 2.1f + seed;

        int cols = halfX > 220f ? 3 : (halfX > 110f ? 2 : 1);
        int rows = halfY > 175f ? 3 : (halfY > 95f ? 2 : 1);
        int gCols = cols + 1;
        int gRows = rows + 1;

        Span<Vector2> gridW = stackalloc Vector2[16];
        Span<float> gridZ = stackalloc float[16];

        bool redTop = (redEdgeMask & 1) != 0;
        bool redBot = (redEdgeMask & 2) != 0;
        bool redLeft = (redEdgeMask & 4) != 0;
        bool redRight = (redEdgeMask & 8) != 0;

        for (int r = 0; r < gRows; r++)
        {
            float v = (r / (float)rows) * 2f - 1f;
            for (int c = 0; c < gCols; c++)
            {
                float u = (c / (float)cols) * 2f - 1f;
                int id = r * gCols + c;
                bool isBorder = (r == 0 || r == rows || c == 0 || c == cols);
                bool onRedWindow = (r == 0 && redTop) || (r == rows && redBot) || (c == 0 && redLeft) || (c == cols && redRight);

                Vector2 jitter = isBorder
                    ? Vector2.Zero
                    : new Vector2((Hash01(seed + id * 7.1f) - 0.5f) * 24f, (Hash01(seed + id * 13.7f) - 0.5f) * 20f);
                gridW[id] = centerWorld + new Vector2(u * halfX, v * halfY) + jitter;
                gridZ[id] = onRedWindow ? baseZ : VertexDepthZ(baseZ, seed, id, amp: isBorder ? 0.045f : 0.070f);
            }
        }

        // 1. Внутренние звёзды и белые перекрёстные 3D-нити сетки
        float innerAlpha = alpha * 0.78f;
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int iTL = r * gCols + c;
                int iTR = iTL + 1;
                int iBL = (r + 1) * gCols + c;
                int iBR = iBL + 1;

                Vector2 midW = 0.25f * (gridW[iTL] + gridW[iTR] + gridW[iBL] + gridW[iBR]);
                float midZ = VertexDepthZ(baseZ, seed + 41.2f, r * 4 + c, amp: 0.075f);

                DrawConstellSegment3D(sb, gridW[iTL], gridZ[iTL], midW, midZ, canvasCenter, canvasSize, view, pad,
                    4.2f, whitePrimary, whiteInner, whiteAccent, innerAlpha, warnGlow, seed + iTL * 3.1f, time, isOutline: false, allowGlint: ((r + c) & 1) == 0);
                DrawConstellSegment3D(sb, midW, midZ, gridW[iBR], gridZ[iBR], canvasCenter, canvasSize, view, pad,
                    4.2f, whitePrimary, whiteInner, whiteAccent, innerAlpha, warnGlow, seed + iBR * 4.3f, time, isOutline: false, allowGlint: false);
                DrawConstellSegment3D(sb, gridW[iTR], gridZ[iTR], midW, midZ, canvasCenter, canvasSize, view, pad,
                    3.8f, whitePrimary, whiteInner, whiteAccent, innerAlpha * 0.88f, warnGlow, seed + iTR * 5.7f, time, isOutline: false, allowGlint: false);
                if (((r + c) & 1) == 0 || (cols == 1 && rows == 1))
                {
                    DrawConstellSegment3D(sb, midW, midZ, gridW[iBL], gridZ[iBL], canvasCenter, canvasSize, view, pad,
                        3.8f, whitePrimary, whiteInner, whiteAccent, innerAlpha * 0.88f, warnGlow, seed + iBL * 6.1f, time, isOutline: false, allowGlint: true);
                }

                DrawConstellNode3D(sb, midW, midZ, canvasCenter, canvasSize, view, pad,
                    19f, whitePrimary, whiteAccent, innerAlpha, warnGlow, spin + r + c);
            }
        }

        // 2. Горизонтальные и вертикальные рёбра (красные ТОЛЬКО когда rHot > 0!)
        for (int r = 0; r < gRows; r++)
        {
            bool outerRow = (r == 0 || r == rows);
            bool isWinRow = (r == 0 && redTop) || (r == rows && redBot);
            float wg = isWinRow ? rHot : 0f;
            for (int c = 0; c < cols; c++)
            {
                int a = r * gCols + c;
                int b = a + 1;
                DrawConstellSegment3D(sb, gridW[a], gridZ[a], gridW[b], gridZ[b], canvasCenter, canvasSize, view, pad,
                    isWinRow ? MathHelper.Lerp(9.2f, 13.0f, rHot) : (outerRow ? 9.2f : 4.6f),
                    isWinRow ? winPrimary : whitePrimary,
                    isWinRow ? winEdge : (outerRow ? whiteEdge : whiteInner),
                    isWinRow ? winAccent : whiteAccent,
                    isWinRow ? MathHelper.Lerp(alpha * 0.90f, alpha, rHot) : (outerRow ? alpha * 0.90f : innerAlpha),
                    warnGlow, seed + a * 9.1f, time,
                    isOutline: outerRow, allowGlint: isWinRow || outerRow, windowGlow01: wg);
            }
        }
        for (int c = 0; c < gCols; c++)
        {
            bool outerCol = (c == 0 || c == cols);
            bool isWinCol = (c == 0 && redLeft) || (c == cols && redRight);
            float wg = isWinCol ? rHot : 0f;
            for (int r = 0; r < rows; r++)
            {
                int a = r * gCols + c;
                int b = (r + 1) * gCols + c;
                DrawConstellSegment3D(sb, gridW[a], gridZ[a], gridW[b], gridZ[b], canvasCenter, canvasSize, view, pad,
                    isWinCol ? MathHelper.Lerp(9.2f, 13.0f, rHot) : (outerCol ? 9.2f : 4.6f),
                    isWinCol ? winPrimary : whitePrimary,
                    isWinCol ? winEdge : (outerCol ? whiteEdge : whiteInner),
                    isWinCol ? winAccent : whiteAccent,
                    isWinCol ? MathHelper.Lerp(alpha * 0.90f, alpha, rHot) : (outerCol ? alpha * 0.90f : innerAlpha),
                    warnGlow, seed + a * 11.3f + 5f, time,
                    isOutline: outerCol, allowGlint: isWinCol || outerCol, windowGlow01: wg);
            }
        }

        // 3. Звёздные узлы по вершинам
        for (int r = 0; r < gRows; r++)
        {
            for (int c = 0; c < gCols; c++)
            {
                int id = r * gCols + c;
                bool isCorner = (r == 0 || r == rows) && (c == 0 || c == cols);
                bool onWin = (r == 0 && redTop) || (r == rows && redBot) || (c == 0 && redLeft) || (c == cols && redRight);
                float ng = onWin ? rHot : 0f;
                float sz = onWin
                    ? MathHelper.Lerp(isCorner ? 26f : 18f, isCorner ? 34f : 26f, rHot)
                    : (isCorner ? 26f : 17f);
                DrawConstellNode3D(sb, gridW[id], gridZ[id], canvasCenter, canvasSize, view, pad,
                    sz,
                    onWin ? winPrimary : whitePrimary,
                    onWin ? winAccent : whiteAccent,
                    onWin ? MathHelper.Lerp(alpha * 0.88f, alpha, rHot) : alpha * 0.88f,
                    warnGlow, spin + id * 0.45f, redNodeGlow01: ng);
            }
        }
    }

    private static void DrawConstellTriangleMesh(
        SpriteBatch sb,
        in Phase3ConstellObstacleSnapshot obs,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float alpha,
        float warnGlow,
        float time)
    {
        float baseZ = obs.DepthZ;
        float rHot = Math.Clamp(obs.RedHighlight01, 0f, 1f);
        int cornerId = obs.AuxInt & 3;
        float sx = (cornerId == 1 || cornerId == 3) ? -1f : 1f;
        float sy = (cornerId == 2 || cornerId == 3) ? -1f : 1f;

        float w = obs.HalfSizeX;
        float h = obs.HalfSizeY;

        Vector2 v0 = obs.CenterWorld + new Vector2(w * 1.05f * sx, h * 1.05f * sy);
        Vector2 v1 = obs.CenterWorld + new Vector2(w * 1.05f * sx, -h * 1.25f * sy);
        Vector2 v2 = obs.CenterWorld + new Vector2(-w * 1.25f * sx, h * 1.05f * sy);

        Vector2 m01 = 0.5f * (v0 + v1);
        Vector2 m02 = 0.5f * (v0 + v2);
        Vector2 m12 = 0.5f * (v1 + v2);
        Vector2 q12A = Vector2.Lerp(v1, v2, 0.25f);
        Vector2 q12B = Vector2.Lerp(v1, v2, 0.75f);

        Vector2 inC = (v0 + v1 + v2) / 3f;
        Vector2 inA = (v0 + v1 + m12) / 3f;
        Vector2 inB = (v0 + v2 + m12) / 3f;

        float z0 = VertexDepthZ(baseZ, obs.Seed, 0, 0.045f);
        float z01 = VertexDepthZ(baseZ, obs.Seed, 3, 0.050f);
        float z02 = VertexDepthZ(baseZ, obs.Seed, 4, 0.050f);
        float zInC = VertexDepthZ(baseZ, obs.Seed, 6, 0.072f);
        float zInA = VertexDepthZ(baseZ, obs.Seed, 7, 0.068f);
        float zInB = VertexDepthZ(baseZ, obs.Seed, 8, 0.068f);

        Color whitePrimary = new(184, 210, 246);
        Color whiteEdge = new(240, 246, 255);
        Color whiteInner = new(206, 224, 248);
        Color whiteAccent = Color.White;

        Color winPrimary = Color.Lerp(whitePrimary, new Color(255, 18, 52), rHot);
        Color winEdge = Color.Lerp(whiteEdge, new Color(255, 58, 92), rHot);
        Color winAccent = Color.Lerp(whiteAccent, new Color(255, 134, 156), rHot);

        float spin = time * 2.3f + obs.Seed;
        float innerA = alpha * 0.76f;

        // 1. Внутренняя БЕЛАЯ 3D-сетка треугольника
        DrawConstellSegment3D(sb, m01, z01, m02, z02, canvasCenter, canvasSize, view, pad, 4.4f, whitePrimary, whiteInner, whiteAccent, innerA, warnGlow, obs.Seed + 1f, time, isOutline: false);
        DrawConstellSegment3D(sb, m01, z01, m12, baseZ, canvasCenter, canvasSize, view, pad, 4.4f, whitePrimary, whiteInner, whiteAccent, innerA, warnGlow, obs.Seed + 2f, time, isOutline: false);
        DrawConstellSegment3D(sb, m02, z02, m12, baseZ, canvasCenter, canvasSize, view, pad, 4.4f, whitePrimary, whiteInner, whiteAccent, innerA, warnGlow, obs.Seed + 3f, time, isOutline: false);
        DrawConstellSegment3D(sb, v0, z0, m12, baseZ, canvasCenter, canvasSize, view, pad, 4.6f, whitePrimary, whiteInner, whiteAccent, innerA, warnGlow, obs.Seed + 4f, time, isOutline: false);

        DrawConstellSegment3D(sb, inC, zInC, v0, z0, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, innerA * 0.90f, warnGlow, obs.Seed + 5f, time, isOutline: false, allowGlint: false);
        DrawConstellSegment3D(sb, inC, zInC, inA, zInA, canvasCenter, canvasSize, view, pad, 4.2f, whitePrimary, whiteInner, whiteAccent, innerA * 0.92f, warnGlow, obs.Seed + 6f, time, isOutline: false);
        DrawConstellSegment3D(sb, inC, zInC, inB, zInB, canvasCenter, canvasSize, view, pad, 4.2f, whitePrimary, whiteInner, whiteAccent, innerA * 0.92f, warnGlow, obs.Seed + 7f, time, isOutline: false);
        DrawConstellSegment3D(sb, inA, zInA, q12A, baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, innerA * 0.90f, warnGlow, obs.Seed + 8f, time, isOutline: false, allowGlint: false);
        DrawConstellSegment3D(sb, inA, zInA, v1, baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, innerA * 0.90f, warnGlow, obs.Seed + 9f, time, isOutline: false, allowGlint: false);
        DrawConstellSegment3D(sb, inB, zInB, q12B, baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, innerA * 0.90f, warnGlow, obs.Seed + 10f, time, isOutline: false, allowGlint: false);
        DrawConstellSegment3D(sb, inB, zInB, v2, baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, innerA * 0.90f, warnGlow, obs.Seed + 11f, time, isOutline: false, allowGlint: false);

        DrawConstellSegment3D(sb, v0, z0, v1, baseZ, canvasCenter, canvasSize, view, pad, 9.0f, whitePrimary, whiteEdge, whiteAccent, alpha * 0.88f, warnGlow, obs.Seed + 20f, time, isOutline: true);
        DrawConstellSegment3D(sb, v0, z0, v2, baseZ, canvasCenter, canvasSize, view, pad, 9.0f, whitePrimary, whiteEdge, whiteAccent, alpha * 0.88f, warnGlow, obs.Seed + 21f, time, isOutline: true);

        // 2. Главная диагональ-гипотенуза: белая на дальних фигурах -> вспыхивает ЯРКО-КРАСНЫМ у 1–2 ближайших!
        float hypW = MathHelper.Lerp(9.6f, 13.8f, rHot);
        float hypA = MathHelper.Lerp(alpha * 0.90f, alpha, rHot);
        DrawConstellSegment3D(sb, v1, baseZ, m12, baseZ, canvasCenter, canvasSize, view, pad, hypW, winPrimary, winEdge, winAccent, hypA, warnGlow, obs.Seed + 22f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);
        DrawConstellSegment3D(sb, m12, baseZ, v2, baseZ, canvasCenter, canvasSize, view, pad, hypW, winPrimary, winEdge, winAccent, hypA, warnGlow, obs.Seed + 23f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);

        // 3. Звёздные узлы
        DrawConstellNode3D(sb, v0, z0, canvasCenter, canvasSize, view, pad, 26f, whitePrimary, whiteAccent, alpha * 0.88f, warnGlow, spin);
        DrawConstellNode3D(sb, m01, z01, canvasCenter, canvasSize, view, pad, 19f, whitePrimary, whiteAccent, innerA, warnGlow, spin + 0.9f);
        DrawConstellNode3D(sb, m02, z02, canvasCenter, canvasSize, view, pad, 19f, whitePrimary, whiteAccent, innerA, warnGlow, spin + 1.5f);
        DrawConstellNode3D(sb, inC, zInC, canvasCenter, canvasSize, view, pad, 23f, whitePrimary, whiteAccent, innerA, warnGlow, -spin * 1.2f);
        DrawConstellNode3D(sb, inA, zInA, canvasCenter, canvasSize, view, pad, 19f, whitePrimary, whiteAccent, innerA, warnGlow, spin + 2.1f);
        DrawConstellNode3D(sb, inB, zInB, canvasCenter, canvasSize, view, pad, 19f, whitePrimary, whiteAccent, innerA, warnGlow, spin + 2.7f);

        float endNodeSz = MathHelper.Lerp(26f, 36f, rHot);
        float midNodeSz = MathHelper.Lerp(24f, 34f, rHot);
        float qNodeSz = MathHelper.Lerp(18f, 24f, rHot);
        DrawConstellNode3D(sb, v1, baseZ, canvasCenter, canvasSize, view, pad, endNodeSz, winPrimary, winAccent, hypA, warnGlow, spin + 0.6f, redNodeGlow01: rHot);
        DrawConstellNode3D(sb, v2, baseZ, canvasCenter, canvasSize, view, pad, endNodeSz, winPrimary, winAccent, hypA, warnGlow, spin + 1.2f, redNodeGlow01: rHot);
        DrawConstellNode3D(sb, m12, baseZ, canvasCenter, canvasSize, view, pad, midNodeSz, winPrimary, winAccent, hypA, warnGlow, -spin, redNodeGlow01: rHot);
        DrawConstellNode3D(sb, q12A, baseZ, canvasCenter, canvasSize, view, pad, qNodeSz, winPrimary, winAccent, hypA, warnGlow, spin + 1.8f, redNodeGlow01: rHot);
        DrawConstellNode3D(sb, q12B, baseZ, canvasCenter, canvasSize, view, pad, qNodeSz, winPrimary, winAccent, hypA, warnGlow, spin + 2.4f, redNodeGlow01: rHot);
    }

    private static void DrawPhase3ConstellObstacle3D(
        SpriteBatch sb,
        in Phase3ConstellObstacleSnapshot obs,
        Vector2 arenaCenterWorld,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float time)
    {
        float z = obs.DepthZ;
        if (z <= Phase2NearClipZ || z >= obs.SpawnDepthZ + 0.12f)
            return;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((obs.SpawnDepthZ - z) / 0.95f, 0f, 1f));
        float nearFade = z < 0.84f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2NearClipZ) / 0.58f, 0f, 1f))
            : 1f;
        float depthClarity = MathHelper.SmoothStep(0.32f, 1.0f, Math.Clamp(1.65f / Math.Max(0.85f, z), 0f, 1f));
        float alpha = spawnFade * nearFade * depthClarity;
        if (alpha <= 0.02f) return;

        float planeProx = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.25f, 0f, 1f);
        float warnGlow = Math.Max(planeProx * planeProx, obs.PlaneFlash01);
        float rHot = Math.Clamp(obs.RedHighlight01, 0f, 1f);

        Color whitePrimary = new(184, 210, 246);
        Color whiteEdge = new(240, 246, 255);
        Color whiteInner = new(206, 224, 248);
        Color whiteAccent = Color.White;

        Color winPrimary = Color.Lerp(whitePrimary, new Color(255, 18, 52), rHot);
        Color winEdge = Color.Lerp(whiteEdge, new Color(255, 58, 92), rHot);
        Color winAccent = Color.Lerp(whiteAccent, new Color(255, 134, 156), rHot);

        float spin = time * 2.2f + obs.Seed;

        switch (obs.Kind)
        {
            case 0: // Горизонтальная стена-созвездие
            {
                float dy = obs.CenterWorld.Y - arenaCenterWorld.Y;
                int redMask = dy < -25f ? 2 : (dy > 25f ? 1 : (1 | 2));
                DrawConstellRectMesh(sb, obs.CenterWorld, obs.HalfSizeX, obs.HalfSizeY, z,
                    canvasCenter, canvasSize, view, pad, redMask, rHot, alpha, warnGlow, obs.Seed, time);
                break;
            }

            case 1: // Боковая стена-созвездие
            {
                float dx = obs.CenterWorld.X - arenaCenterWorld.X;
                int redMask = dx < -25f ? 8 : (dx > 25f ? 4 : (4 | 8));
                DrawConstellRectMesh(sb, obs.CenterWorld, obs.HalfSizeX, obs.HalfSizeY, z,
                    canvasCenter, canvasSize, view, pad, redMask, rHot, alpha, warnGlow, obs.Seed, time);
                break;
            }

            case 2: // КРУГОВОЕ СОЗВЕЗДИЕ С 3 ВЫРЕЗАМИ-ТРЕУГОЛЬНИКАМИ ДЛЯ ПРОЛЁТА!
            {
                float baseZ = z;
                float outerR = obs.HalfSizeX;
                float innerR = obs.HalfSizeY;
                float cutHalf = obs.AuxA;
                float midR = 0.52f * (innerR + outerR);

                Span<Vector2> apexW = stackalloc Vector2[3];
                Span<Vector2> leftOutW = stackalloc Vector2[3];
                Span<Vector2> rightOutW = stackalloc Vector2[3];
                Span<Vector2> leftMidW = stackalloc Vector2[3];
                Span<Vector2> rightMidW = stackalloc Vector2[3];

                for (int m = 0; m < 3; m++)
                {
                    float cAng = obs.Rotation + m * (MathHelper.TwoPi / 3f);
                    apexW[m] = obs.CenterWorld + cAng.ToRotationVector2() * innerR;
                    leftOutW[m] = obs.CenterWorld + (cAng - cutHalf).ToRotationVector2() * outerR;
                    rightOutW[m] = obs.CenterWorld + (cAng + cutHalf).ToRotationVector2() * outerR;
                    leftMidW[m] = 0.5f * (apexW[m] + leftOutW[m]);
                    rightMidW[m] = 0.5f * (apexW[m] + rightOutW[m]);
                }

                float whiteLobeA = alpha * MathHelper.Lerp(0.62f, 0.90f, warnGlow);

                // 1. Центральный белый треугольник-ступица
                DrawConstellNode3D(sb, obs.CenterWorld, baseZ, canvasCenter, canvasSize, view, pad, 28f, whitePrimary, whiteAccent, whiteLobeA, warnGlow, spin);
                for (int m = 0; m < 3; m++)
                {
                    int nextM = (m + 1) % 3;
                    DrawConstellSegment3D(sb, apexW[m], baseZ, apexW[nextM], baseZ, canvasCenter, canvasSize, view, pad,
                        7.8f, whitePrimary, whiteEdge, whiteAccent, whiteLobeA, warnGlow, obs.Seed + m * 3.1f, time, isOutline: true, allowGlint: false);
                    DrawConstellSegment3D(sb, obs.CenterWorld, baseZ, apexW[m], baseZ, canvasCenter, canvasSize, view, pad,
                        4.2f, whitePrimary, whiteInner, whiteAccent, whiteLobeA * 0.78f, warnGlow, obs.Seed + m * 4.3f, time, isOutline: false, allowGlint: false);
                }

                // 2. Три белых сектора-лепестка между вырезами
                const int lobeSegs = 4;
                Span<Vector2> arcOut = stackalloc Vector2[lobeSegs + 1];
                Span<Vector2> arcMid = stackalloc Vector2[lobeSegs + 1];
                Span<float> zOut = stackalloc float[lobeSegs + 1];
                Span<float> zMid = stackalloc float[lobeSegs + 1];

                for (int m = 0; m < 3; m++)
                {
                    int nextM = (m + 1) % 3;
                    float aStart = obs.Rotation + m * (MathHelper.TwoPi / 3f) + cutHalf;
                    float aEnd = obs.Rotation + nextM * (MathHelper.TwoPi / 3f) - cutHalf;
                    if (aEnd < aStart) aEnd += MathHelper.TwoPi;

                    Vector2 innerBridgeMid = 0.5f * (apexW[m] + apexW[nextM]);
                    float zBridge = VertexDepthZ(baseZ, obs.Seed + m * 17f, 99, 0.045f);

                    for (int k = 0; k <= lobeSegs; k++)
                    {
                        float u = k / (float)lobeSegs;
                        float ang = MathHelper.Lerp(aStart, aEnd, u);
                        bool isDoor = (k == 0 || k == lobeSegs);
                        arcOut[k] = k == 0 ? rightOutW[m] : (k == lobeSegs ? leftOutW[nextM] : (obs.CenterWorld + ang.ToRotationVector2() * outerR));
                        arcMid[k] = k == 0 ? rightMidW[m] : (k == lobeSegs ? leftMidW[nextM] : (obs.CenterWorld + ang.ToRotationVector2() * midR));
                        zOut[k] = isDoor ? baseZ : VertexDepthZ(baseZ, obs.Seed + m * 29f, k, 0.045f);
                        zMid[k] = isDoor ? baseZ : VertexDepthZ(baseZ, obs.Seed + m * 41f, k, 0.065f);
                    }

                    for (int k = 0; k < lobeSegs; k++)
                    {
                        DrawConstellSegment3D(sb, arcOut[k], zOut[k], arcOut[k + 1], zOut[k + 1], canvasCenter, canvasSize, view, pad,
                            9.2f, whitePrimary, whiteEdge, whiteAccent, whiteLobeA, warnGlow, obs.Seed + m * 13f + k * 2.3f, time, isOutline: true, allowGlint: k == 1);
                        DrawConstellSegment3D(sb, arcMid[k], zMid[k], arcMid[k + 1], zMid[k + 1], canvasCenter, canvasSize, view, pad,
                            4.2f, whitePrimary, whiteInner, whiteAccent, whiteLobeA * 0.80f, warnGlow, obs.Seed + m * 19f + k, time, isOutline: false, allowGlint: false);
                        DrawConstellSegment3D(sb, arcMid[k], zMid[k], arcOut[k + 1], zOut[k + 1], canvasCenter, canvasSize, view, pad,
                            3.6f, whitePrimary, whiteInner, whiteAccent, whiteLobeA * 0.65f, warnGlow, obs.Seed + m * 23f + k, time, isOutline: false, allowGlint: false);
                        if (k > 0 && k < lobeSegs)
                        {
                            DrawConstellSegment3D(sb, innerBridgeMid, zBridge, arcMid[k], zMid[k], canvasCenter, canvasSize, view, pad,
                                3.8f, whitePrimary, whiteInner, whiteAccent, whiteLobeA * 0.68f, warnGlow, obs.Seed + m * 31f + k, time, isOutline: false, allowGlint: false);
                            DrawConstellSegment3D(sb, arcMid[k], zMid[k], arcOut[k], zOut[k], canvasCenter, canvasSize, view, pad,
                                3.8f, whitePrimary, whiteInner, whiteAccent, whiteLobeA * 0.68f, warnGlow, obs.Seed + m * 37f + k, time, isOutline: false, allowGlint: false);
                        }
                    }

                    for (int k = 1; k < lobeSegs; k++)
                    {
                        DrawConstellNode3D(sb, arcOut[k], zOut[k], canvasCenter, canvasSize, view, pad, 20f, whitePrimary, whiteAccent, whiteLobeA, warnGlow, spin + m + k);
                        DrawConstellNode3D(sb, arcMid[k], zMid[k], canvasCenter, canvasSize, view, pad, 17f, whitePrimary, whiteAccent, whiteLobeA * 0.88f, warnGlow, -spin + m + k);
                    }
                }

                // 3. Три треугольных выреза для пролёта (подсвечиваются красным ТОЛЬКО у 1–2 ближайших фигур!)
                float cutW = MathHelper.Lerp(9.6f, 14.0f, rHot);
                float cutA = MathHelper.Lerp(whiteLobeA, alpha, rHot);
                float apexSz = MathHelper.Lerp(24f, 36f, rHot);
                float outSz = MathHelper.Lerp(24f, 34f, rHot);
                float midSz = MathHelper.Lerp(17f, 24f, rHot);
                for (int m = 0; m < 3; m++)
                {
                    DrawConstellSegment3D(sb, apexW[m], baseZ, leftOutW[m], baseZ, canvasCenter, canvasSize, view, pad,
                        cutW, winPrimary, winEdge, winAccent, cutA, warnGlow, obs.Seed + 100f + m * 7f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);
                    DrawConstellSegment3D(sb, apexW[m], baseZ, rightOutW[m], baseZ, canvasCenter, canvasSize, view, pad,
                        cutW, winPrimary, winEdge, winAccent, cutA, warnGlow, obs.Seed + 120f + m * 7f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);

                    DrawConstellNode3D(sb, apexW[m], baseZ, canvasCenter, canvasSize, view, pad, apexSz, winPrimary, winAccent, cutA, warnGlow, spin + m, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, leftOutW[m], baseZ, canvasCenter, canvasSize, view, pad, outSz, winPrimary, winAccent, cutA, warnGlow, -spin + m, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, rightOutW[m], baseZ, canvasCenter, canvasSize, view, pad, outSz, winPrimary, winAccent, cutA, warnGlow, -spin + m, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, leftMidW[m], baseZ, canvasCenter, canvasSize, view, pad, midSz, winPrimary, winAccent, cutA, warnGlow, spin * 1.3f + m, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, rightMidW[m], baseZ, canvasCenter, canvasSize, view, pad, midSz, winPrimary, winAccent, cutA, warnGlow, spin * 1.3f + m, redNodeGlow01: rHot);
                }
                break;
            }

            case 3: // КРУГОВОЕ СОЗВЕЗДИЕ С КАРМАНОМ 45° / КЛАССИЧЕСКАЯ СПИРАЛЬ (красные створки ТОЛЬКО на 1–2 ближайших кольцах!)
            {
                float baseZ = z;
                float outerR = obs.HalfSizeX;
                float innerR = obs.HalfSizeY;
                float gapHalf = obs.AuxA;
                float arcStart = obs.Rotation + gapHalf;
                float arcSpan = MathHelper.TwoPi - gapHalf * 2f;
                const int segs = 12;

                Span<Vector2> outW = stackalloc Vector2[segs + 1];
                Span<Vector2> midW = stackalloc Vector2[segs + 1];
                Span<Vector2> inW = stackalloc Vector2[segs + 1];
                Span<float> outZ = stackalloc float[segs + 1];
                Span<float> midZ = stackalloc float[segs + 1];
                Span<float> inZ = stackalloc float[segs + 1];
                float midR = 0.5f * (innerR + outerR);

                for (int k = 0; k <= segs; k++)
                {
                    float a = arcStart + (k / (float)segs) * arcSpan;
                    Vector2 dir = a.ToRotationVector2();
                    outW[k] = obs.CenterWorld + dir * outerR;
                    midW[k] = obs.CenterWorld + dir * midR;
                    inW[k] = obs.CenterWorld + dir * innerR;
                    bool isDoor = (k == 0 || k == segs);
                    outZ[k] = isDoor ? baseZ : VertexDepthZ(baseZ, obs.Seed, k, 0.045f);
                    midZ[k] = isDoor ? baseZ : VertexDepthZ(baseZ, obs.Seed + 23f, k, 0.065f);
                    inZ[k] = isDoor ? baseZ : VertexDepthZ(baseZ, obs.Seed + 47f, k, 0.040f);
                }

                float whiteArcAlpha = alpha * MathHelper.Lerp(0.54f, 0.88f, warnGlow);
                float doorA = MathHelper.Lerp(whiteArcAlpha, alpha, rHot);

                for (int k = 0; k < segs; k++)
                {
                    bool adjToWindow = (k == 0 || k == segs - 1);
                    float adjWg = adjToWindow ? rHot : 0f;

                    DrawConstellSegment3D(sb, outW[k], outZ[k], outW[k + 1], outZ[k + 1], canvasCenter, canvasSize, view, pad,
                        adjToWindow ? MathHelper.Lerp(9.0f, 11.8f, rHot) : 9.0f,
                        adjToWindow ? winPrimary : whitePrimary,
                        adjToWindow ? winEdge : whiteEdge,
                        adjToWindow ? winAccent : whiteAccent,
                        adjToWindow ? doorA : whiteArcAlpha, warnGlow, obs.Seed + k * 3.1f, time,
                        isOutline: true, allowGlint: adjToWindow || (k % 3) == 0, windowGlow01: adjWg);

                    DrawConstellSegment3D(sb, midW[k], midZ[k], midW[k + 1], midZ[k + 1], canvasCenter, canvasSize, view, pad,
                        4.2f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.78f, warnGlow, obs.Seed + k * 4.7f, time, isOutline: false, allowGlint: false);

                    DrawConstellSegment3D(sb, inW[k], inZ[k], inW[k + 1], inZ[k + 1], canvasCenter, canvasSize, view, pad,
                        adjToWindow ? MathHelper.Lerp(7.8f, 10.6f, rHot) : 7.8f,
                        adjToWindow ? winPrimary : whitePrimary,
                        adjToWindow ? winEdge : whiteEdge,
                        adjToWindow ? winAccent : whiteAccent,
                        adjToWindow ? doorA : whiteArcAlpha * 0.90f, warnGlow, obs.Seed + k * 5.3f, time,
                        isOutline: true, allowGlint: false, windowGlow01: adjWg);

                    DrawConstellSegment3D(sb, inW[k], inZ[k], midW[k + 1], midZ[k + 1], canvasCenter, canvasSize, view, pad,
                        3.4f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.62f, warnGlow, obs.Seed + k * 6.9f, time, isOutline: false, allowGlint: false);
                    DrawConstellSegment3D(sb, midW[k], midZ[k], outW[k + 1], outZ[k + 1], canvasCenter, canvasSize, view, pad,
                        3.4f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.62f, warnGlow, obs.Seed + k * 7.3f, time, isOutline: false, allowGlint: false);

                    if ((k & 1) == 0 && k > 0 && k < segs)
                        DrawConstellSegment3D(sb, inW[k], inZ[k], outW[k], outZ[k], canvasCenter, canvasSize, view, pad,
                            3.8f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.66f, warnGlow, obs.Seed + k * 8.1f, time, isOutline: false, allowGlint: false);
                }

                // Створки 45°-кармана: белые в глубине -> вспыхивают ЯРКО-КРАСНЫМ у 1–2 ближайших слоёв!
                float doorW = MathHelper.Lerp(9.2f, 14.2f, rHot);
                DrawConstellSegment3D(sb, inW[0], baseZ, outW[0], baseZ, canvasCenter, canvasSize, view, pad,
                    doorW, winPrimary, winEdge, winAccent, doorA, warnGlow, obs.Seed + 91f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);
                DrawConstellSegment3D(sb, inW[segs], baseZ, outW[segs], baseZ, canvasCenter, canvasSize, view, pad,
                    doorW, winPrimary, winEdge, winAccent, doorA, warnGlow, obs.Seed + 92f, time, isOutline: true, allowGlint: true, windowGlow01: rHot);

                DrawConstellNode3D(sb, obs.CenterWorld, baseZ, canvasCenter, canvasSize, view, pad, 26f, whitePrimary, whiteAccent, whiteArcAlpha, warnGlow, spin);
                DrawConstellSegment3D(sb, obs.CenterWorld, baseZ, inW[0], baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.72f, warnGlow, obs.Seed + 93f, time, isOutline: false, allowGlint: false);
                DrawConstellSegment3D(sb, obs.CenterWorld, baseZ, inW[segs], baseZ, canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.72f, warnGlow, obs.Seed + 94f, time, isOutline: false, allowGlint: false);
                DrawConstellSegment3D(sb, obs.CenterWorld, baseZ, inW[segs / 2], inZ[segs / 2], canvasCenter, canvasSize, view, pad, 4.0f, whitePrimary, whiteInner, whiteAccent, whiteArcAlpha * 0.72f, warnGlow, obs.Seed + 95f, time, isOutline: false, allowGlint: false);

                float outDoorSz = MathHelper.Lerp(24f, 38f, rHot);
                float midDoorSz = MathHelper.Lerp(19f, 30f, rHot);
                DrawConstellNode3D(sb, outW[0], baseZ, canvasCenter, canvasSize, view, pad, outDoorSz, winPrimary, winAccent, doorA, warnGlow, spin, redNodeGlow01: rHot);
                DrawConstellNode3D(sb, outW[segs], baseZ, canvasCenter, canvasSize, view, pad, outDoorSz, winPrimary, winAccent, doorA, warnGlow, spin, redNodeGlow01: rHot);
                DrawConstellNode3D(sb, midW[0], baseZ, canvasCenter, canvasSize, view, pad, midDoorSz, winPrimary, winAccent, doorA, warnGlow, -spin, redNodeGlow01: rHot);
                DrawConstellNode3D(sb, midW[segs], baseZ, canvasCenter, canvasSize, view, pad, midDoorSz, winPrimary, winAccent, doorA, warnGlow, -spin, redNodeGlow01: rHot);
                for (int k = 2; k < segs; k += 2)
                {
                    DrawConstellNode3D(sb, outW[k], outZ[k], canvasCenter, canvasSize, view, pad, 20f, whitePrimary, whiteAccent, whiteArcAlpha, warnGlow, spin + k);
                    DrawConstellNode3D(sb, midW[k], midZ[k], canvasCenter, canvasSize, view, pad, 16f, whitePrimary, whiteAccent, whiteArcAlpha * 0.85f, warnGlow, -spin + k);
                }
                break;
            }

            case 4: // СЕТКА-СОЗВЕЗДИЕ 3x3
            {
                const int cols = 3;
                const int rows = 3;
                float totalW = obs.HalfSizeX * 2f;
                float totalH = obs.HalfSizeY * 2f;
                float cellW = totalW / cols;
                float cellH = totalH / rows;
                int openIdxA = obs.AuxInt & 0xFF;
                int openIdxB = (obs.AuxInt >> 8) & 0xFF;

                bool IsOpen(int rr, int cc)
                {
                    if (rr < 0 || rr >= rows || cc < 0 || cc >= cols) return false;
                    int cid = rr * cols + cc;
                    return cid == openIdxA || cid == openIdxB;
                }

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int cellId = r * cols + c;
                        if (cellId == openIdxA || cellId == openIdxB)
                            continue;

                        int redMask = 0;
                        if (IsOpen(r - 1, c)) redMask |= 1;
                        if (IsOpen(r + 1, c)) redMask |= 2;
                        if (IsOpen(r, c - 1)) redMask |= 4;
                        if (IsOpen(r, c + 1)) redMask |= 8;

                        Vector2 cellCenter = obs.CenterWorld + new Vector2(
                            -obs.HalfSizeX + (c + 0.5f) * cellW,
                            -obs.HalfSizeY + (r + 0.5f) * cellH
                        );
                        float cellZ = redMask != 0 ? z : VertexDepthZ(z, obs.Seed + 3.1f, cellId, amp: 0.035f);
                        DrawConstellRectMesh(sb, cellCenter, cellW * 0.48f, cellH * 0.48f, cellZ,
                            canvasCenter, canvasSize, view, pad, redMask, rHot, alpha, warnGlow, obs.Seed + cellId * 3.7f, time);
                    }
                }
                break;
            }

            case 5: // СТЕНА-СОЗВЕЗДИЕ С ДВИЖУЩИМСЯ КАРМАНОМ
            {
                bool verticalGlide = obs.AuxInt == 1;
                float beaconSz = MathHelper.Lerp(24f, 36f, rHot);
                if (!verticalGlide)
                {
                    float leftEdge = -obs.HalfSizeX;
                    float rightEdge = obs.HalfSizeX;
                    float gapMin = Math.Clamp(obs.AuxA - obs.AuxB, leftEdge + 24f, rightEdge - 24f);
                    float gapMax = Math.Clamp(obs.AuxA + obs.AuxB, leftEdge + 24f, rightEdge - 24f);

                    float leftW = (gapMin - leftEdge) * 0.5f;
                    if (leftW > 14f)
                        DrawConstellRectMesh(sb, obs.CenterWorld + new Vector2(leftEdge + leftW, 0f), leftW, obs.HalfSizeY, z,
                            canvasCenter, canvasSize, view, pad, redEdgeMask: 8, rHot, alpha, warnGlow, obs.Seed + 1f, time);

                    float rightW = (rightEdge - gapMax) * 0.5f;
                    if (rightW > 14f)
                        DrawConstellRectMesh(sb, obs.CenterWorld + new Vector2(gapMax + rightW, 0f), rightW, obs.HalfSizeY, z,
                            canvasCenter, canvasSize, view, pad, redEdgeMask: 4, rHot, alpha, warnGlow, obs.Seed + 7f, time);

                    DrawConstellNode3D(sb, obs.CenterWorld + new Vector2(gapMin, 0f), z, canvasCenter, canvasSize, view, pad, beaconSz, winPrimary, winAccent, alpha, warnGlow, spin * 1.5f, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, obs.CenterWorld + new Vector2(gapMax, 0f), z, canvasCenter, canvasSize, view, pad, beaconSz, winPrimary, winAccent, alpha, warnGlow, -spin * 1.5f, redNodeGlow01: rHot);
                }
                else
                {
                    float topEdge = -obs.HalfSizeY;
                    float botEdge = obs.HalfSizeY;
                    float gapMin = Math.Clamp(obs.AuxA - obs.AuxB, topEdge + 24f, botEdge - 24f);
                    float gapMax = Math.Clamp(obs.AuxA + obs.AuxB, topEdge + 24f, botEdge - 24f);

                    float topH = (gapMin - topEdge) * 0.5f;
                    if (topH > 14f)
                        DrawConstellRectMesh(sb, obs.CenterWorld + new Vector2(0f, topEdge + topH), obs.HalfSizeX, topH, z,
                            canvasCenter, canvasSize, view, pad, redEdgeMask: 2, rHot, alpha, warnGlow, obs.Seed + 2f, time);

                    float botH = (botEdge - gapMax) * 0.5f;
                    if (botH > 14f)
                        DrawConstellRectMesh(sb, obs.CenterWorld + new Vector2(0f, gapMax + botH), obs.HalfSizeX, botH, z,
                            canvasCenter, canvasSize, view, pad, redEdgeMask: 1, rHot, alpha, warnGlow, obs.Seed + 9f, time);

                    DrawConstellNode3D(sb, obs.CenterWorld + new Vector2(0f, gapMin), z, canvasCenter, canvasSize, view, pad, beaconSz, winPrimary, winAccent, alpha, warnGlow, spin * 1.5f, redNodeGlow01: rHot);
                    DrawConstellNode3D(sb, obs.CenterWorld + new Vector2(0f, gapMax), z, canvasCenter, canvasSize, view, pad, beaconSz, winPrimary, winAccent, alpha, warnGlow, -spin * 1.5f, redNodeGlow01: rHot);
                }
                break;
            }

            case 6: // Отражаемый угловой треугольник
                DrawConstellTriangleMesh(sb, in obs, canvasCenter, canvasSize, view, pad, alpha, warnGlow, time);
                break;
        }
    }

    // =========================================================================
    // ACT 2 SCENIC FLY-BYS: PLANETS, SATURN, GAS GIANTS & PULSARS + Z-VECTORBLUR!
    // =========================================================================

    private static void GetScenicBodyStyle(
        byte kind,
        out Vector4 colDark,
        out Vector4 colMid,
        out Vector4 colHot,
        out Vector4 atmoCol,
        out Vector4 styleA,
        out float gapStr,
        out float spinSpd,
        out float sphereRadiusInQuad)
    {
        switch (kind)
        {
            case 0: // Раскалённая магмовая планета
                colDark = new Vector4(0.06f, 0.03f, 0.04f, 1f);
                colMid = new Vector4(1.00f, 0.22f, 0.05f, 1f);
                colHot = new Vector4(1.00f, 0.88f, 0.36f, 1f);
                atmoCol = new Vector4(1.00f, 0.36f, 0.10f, 1f);
                styleA = new Vector4(0f, 1f, 0f, 0f);
                gapStr = 0f; spinSpd = 0.46f; sphereRadiusInQuad = 0.60f;
                break;

            case 1: // Ослепительная звезда-гигант
                colDark = new Vector4(0.92f, 0.22f, 0.05f, 1f);
                colMid = new Vector4(1.00f, 0.68f, 0.18f, 1f);
                colHot = new Vector4(1.00f, 0.97f, 0.84f, 1f);
                atmoCol = new Vector4(1.00f, 0.64f, 0.22f, 1f);
                styleA = new Vector4(0f, 0f, 0f, 0f);
                gapStr = 0f; spinSpd = 0.52f; sphereRadiusInQuad = 0.60f;
                break;

            case 2: // САТУРН (золотисто-кремовые пояса + широкие 3D-кольца со щелью Кассини!)
                colDark = new Vector4(0.32f, 0.22f, 0.12f, 1f);
                colMid = new Vector4(0.86f, 0.70f, 0.44f, 1f);
                colHot = new Vector4(1.00f, 0.93f, 0.74f, 1f);
                atmoCol = new Vector4(1.00f, 0.82f, 0.50f, 1f);
                styleA = new Vector4(1f, 0f, 1f, 0f);
                gapStr = 1.0f; spinSpd = 0.32f; sphereRadiusInQuad = 0.39f;
                break;

            case 3: // Лазурный газовый гигант с ледяными кольцами
                colDark = new Vector4(0.07f, 0.10f, 0.30f, 1f);
                colMid = new Vector4(0.20f, 0.56f, 0.98f, 1f);
                colHot = new Vector4(0.78f, 0.95f, 1.00f, 1f);
                atmoCol = new Vector4(0.36f, 0.82f, 1.00f, 1f);
                styleA = new Vector4(1f, 0f, 0.85f, 0f);
                gapStr = 0.45f; spinSpd = 0.36f; sphereRadiusInQuad = 0.39f;
                break;

            case 4: // Багрово-янтарный газовый гигант (Юпитер)
                colDark = new Vector4(0.24f, 0.06f, 0.05f, 1f);
                colMid = new Vector4(0.84f, 0.32f, 0.14f, 1f);
                colHot = new Vector4(1.00f, 0.78f, 0.52f, 1f);
                atmoCol = new Vector4(0.96f, 0.48f, 0.22f, 1f);
                styleA = new Vector4(1f, 0f, 0f, 0f);
                gapStr = 0f; spinSpd = 0.38f; sphereRadiusInQuad = 0.60f;
                break;

            case 5: // Пустотная разломная сфера
                colDark = new Vector4(0.05f, 0.02f, 0.10f, 1f);
                colMid = new Vector4(0.78f, 0.22f, 1.00f, 1f);
                colHot = new Vector4(1.00f, 0.28f, 0.56f, 1f);
                atmoCol = new Vector4(0.84f, 0.24f, 0.94f, 1f);
                styleA = new Vector4(0f, 1f, 0f, 0f);
                gapStr = 0f; spinSpd = 0.44f; sphereRadiusInQuad = 0.60f;
                break;

            default: // Kind 6: РЕЛЯТИВИСТСКИЙ ПУЛЬСАР (двойные вращающиеся полярные джеты!)
                colDark = new Vector4(0.08f, 0.28f, 0.65f, 1f);
                colMid = new Vector4(0.38f, 0.88f, 1.00f, 1f);
                colHot = new Vector4(1.00f, 1.00f, 1.00f, 1f);
                atmoCol = new Vector4(0.46f, 0.90f, 1.00f, 1f);
                styleA = new Vector4(0f, 0f, 0f, 1f);
                gapStr = 0f; spinSpd = 1.65f; sphereRadiusInQuad = 0.24f;
                break;
        }
    }

    private static void DrawPhase3ScenicBody3D(
        SpriteBatch sb,
        in Phase3ScenicBodySnapshot body,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float time)
    {
        float z = body.DepthZ;
        if (z <= Phase2NearClipZ || z >= body.SpawnDepthZ + 0.12f)
            return;

        // Плавное длинное проявление из глубины космоса (4.2 единицы Z + квадратичный ease-in — НИКАКОГО спавна «из воздуха»!)
        float rawSpawn = Math.Clamp((body.SpawnDepthZ - z) / 4.2f, 0f, 1f);
        float smoothSpawn = rawSpawn * rawSpawn * (3f - 2f * rawSpawn);
        float spawnFade = smoothSpawn * smoothSpawn;
        float nearFade = z < 0.85f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2NearClipZ) / 0.55f, 0f, 1f))
            : 1f;
        float alpha = spawnFade * nearFade * 0.94f;

        if (body.Kind == 7)
        {
            DrawPhase3ScenicFlankConstellation(sb, in body, canvasCenter, canvasSize, view, pad, alpha, time);
            return;
        }
        if (body.Kind == 8)
        {
            DrawPhase3ScenicFlankGlyph(sb, in body, canvasCenter, canvasSize, view, pad, alpha, time);
            return;
        }

        GetScenicBodyStyle(body.Kind, out Vector4 cDark, out Vector4 cMid, out Vector4 cHot, out Vector4 cAtmo,
            out Vector4 styleA, out float gapStr, out float spinSpd, out float rInQuad);

        Vector2 sc = ProjectPhase3Point(body.CenterWorld, z, canvasCenter, view, pad);
        float invZ = 1f / Math.Max(0.24f, z);
        float radPx = body.RadiusWorld * invZ;
        float drawDiam = Math.Clamp((radPx * 2f) / rInQuad, 16f, 1780f);

        if (sc.X + drawDiam * 0.70f < -180f || sc.X - drawDiam * 0.70f > canvasSize.X + 180f ||
            sc.Y + drawDiam * 0.70f < -180f || sc.Y - drawDiam * 0.70f > canvasSize.Y + 180f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Color atmoRgb = new(cAtmo.X, cAtmo.Y, cAtmo.Z);

        // В самой дальней глубине (z > 6.5) планета рождается как далёкая мерцающая точка-звезда!
        if (rawSpawn < 0.65f)
        {
            float starEnv = MathHelper.SmoothStep(0f, 1f, Math.Clamp(rawSpawn / 0.35f, 0f, 1f)) * (1f - MathHelper.SmoothStep(0.35f, 0.65f, rawSpawn));
            float starSz = Math.Clamp(16f + 22f * rawSpawn, 10f, 36f);
            sb.Draw(bloom, sc, null, Emission(atmoRgb, 0.48f * starEnv),
                0f, bloomOrig, (starSz * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(Color.White, 0.85f * starEnv),
                0f, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(Color.White, 0.85f * starEnv),
                MathHelper.PiOver2, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        }

        if (alpha <= 0.015f)
            return;

        // 1. Усиленный плавный Z-VectorBlur шлейф короны позади летящей планеты / Сатурна / пульсара!
        float blurSpanZ = Math.Clamp(body.SpeedZ * 8.4f, 0.44f, 1.05f);
        Vector2 tailFar = ProjectPhase3Point(body.CenterWorld, z + blurSpanZ, canvasCenter, view, pad);
        Vector2 blurSeg = sc - tailFar;
        float blurLen = blurSeg.Length();
        if (blurLen > 3f && blurLen < 820f)
        {
            float bRot = blurSeg.ToRotation();
            sb.Draw(ribbon, tailFar, null, Emission(atmoRgb, 0.30f * alpha),
                bRot, ribOrig, new Vector2((blurLen + radPx * 0.55f) / ribbon.Width, (radPx * 2.05f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, Vector2.Lerp(tailFar, sc, 0.45f), null, Emission(Color.Lerp(atmoRgb, Color.White, 0.35f), 0.26f * alpha),
                bRot, ribOrig, new Vector2((blurLen * 0.55f + radPx * 0.35f) / ribbon.Width, (radPx * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Effect? fx = GetCosmicPlanetEffect();
        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uColorDark"]?.SetValue(cDark);
            fx.Parameters["uColorMid"]?.SetValue(cMid);
            fx.Parameters["uColorHot"]?.SetValue(cHot);
            fx.Parameters["uAtmoColor"]?.SetValue(cAtmo);
            fx.Parameters["uStyleA"]?.SetValue(styleA);
            fx.Parameters["uStyleB"]?.SetValue(new Vector4(body.TiltRad, body.Seed, gapStr, spinSpd));

            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx, Matrix.Identity);

            // 5 плотно посаженных Z-VectorBlur эхо-слоёв + чёткая главная планета (гладкий motion blur БЕЗ «двоения»!)
            const int blurSteps = 5;
            for (int echo = blurSteps; echo >= 0; echo--)
            {
                float frac = echo / (float)blurSteps;
                float ez = z + frac * blurSpanZ * 0.82f;
                float eInvZ = 1f / Math.Max(0.24f, ez);
                float eRad = body.RadiusWorld * eInvZ;
                int eSize = Math.Max(14, (int)MathF.Ceiling(Math.Clamp((eRad * 2f) / rInQuad, 16f, 1780f)));
                Vector2 eSc = ProjectPhase3Point(body.CenterWorld, ez, canvasCenter, view, pad);
                float eAlpha = echo == 0
                    ? alpha
                    : (alpha * MathF.Pow(1f - frac * 0.82f, 1.85f) * 0.34f);

                if (eAlpha <= 0.01f) continue;

                fx.Parameters["uOpacity"]?.SetValue(eAlpha);
                Rectangle dest = new(
                    (int)MathF.Round(eSc.X - eSize * 0.5f),
                    (int)MathF.Round(eSc.Y - eSize * 0.5f),
                    eSize,
                    eSize
                );
                sb.Draw(pixel, dest, Color.White);
            }

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            return;
        }

        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        sb.Draw(bloom, sc, null, Emission(atmoRgb, 0.55f * alpha),
            0f, bloomOrig, (radPx * 2.8f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Surface(new Color(cDark.X, cDark.Y, cDark.Z), 0.94f * alpha),
            0f, bloomOrig, (radPx * 2.0f) / bloom.Width, SpriteEffects.None, 0f);
        if (styleA.Z > 0.1f)
        {
            sb.Draw(shock, sc, null, Emission(new Color(cHot.X, cHot.Y, cHot.Z), 0.85f * alpha),
                body.TiltRad, shockOrig, new Vector2((radPx * 4.2f) / shock.Width, (radPx * 1.25f) / shock.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Декоративное обычное созвездие в боковом пролёте (Kind = 7) с усиленным 4-ступенчатым Z-VectorBlur!
    /// </summary>
    private static void DrawPhase3ScenicFlankConstellation(
        SpriteBatch sb,
        in Phase3ScenicBodySnapshot body,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float alpha,
        float time)
    {
        if (alpha <= 0.02f) return;
        float z = body.DepthZ;
        float invZ = 1f / Math.Max(0.24f, z);
        float span = body.RadiusWorld;

        Span<Vector2> wPts = stackalloc Vector2[4];
        Span<Vector2> scPts = stackalloc Vector2[4];
        Span<Vector2> ePts = stackalloc Vector2[4];
        bool anyVis = false;
        const float margin = 220f;

        for (int n = 0; n < 4; n++)
        {
            float ang = body.TiltRad + n * 1.52f + Hash01(body.Seed + n * 9.3f) * 0.85f;
            float rLocal = span * MathHelper.Lerp(0.35f, 1.0f, Hash01(body.Seed + n * 17.1f));
            wPts[n] = body.CenterWorld + ang.ToRotationVector2() * rLocal;
            scPts[n] = ProjectPhase3Point(wPts[n], z, canvasCenter, view, pad);
            if (scPts[n].X >= -margin && scPts[n].X <= canvasSize.X + margin && scPts[n].Y >= -margin && scPts[n].Y <= canvasSize.Y + margin)
                anyVis = true;
        }
        if (!anyVis) return;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color col = (((int)body.Seed & 1) == 0) ? new Color(148, 220, 255) : new Color(196, 174, 255);
        float blurSpanZ = Math.Clamp(body.SpeedZ * 8.2f, 0.42f, 0.96f);

        // 4 плотных Z-VectorBlur эха созвездия назад по глубине!
        for (int eb = 4; eb >= 1; eb--)
        {
            float frac = eb / 4f;
            float ez = z + frac * blurSpanZ;
            float eInvZ = 1f / Math.Max(0.28f, ez);
            float eAlpha = alpha * MathF.Pow(1f - frac * 0.78f, 1.65f) * 0.42f;
            float eW = Math.Clamp(4.0f * eInvZ, 1.2f, 11f);

            for (int n = 0; n < 4; n++)
                ePts[n] = ProjectPhase3Point(wPts[n], ez, canvasCenter, view, pad);

            for (int n = 0; n < 3; n++)
            {
                Vector2 ed = ePts[n + 1] - ePts[n];
                float len = ed.Length();
                if (len > 2f && len < 920f)
                {
                    sb.Draw(ribbon, ePts[n], null, Emission(col, eAlpha),
                        ed.ToRotation(), ribOrig, new Vector2(len / ribbon.Width, (eW * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
                }
            }
        }

        // Радиальные Z-росчерки от каждой звезды созвездия
        float lineW = Math.Clamp(4.2f * invZ, 1.3f, 11.5f);
        for (int n = 0; n < 4; n++)
        {
            Vector2 nTail = ProjectPhase3Point(wPts[n], z + blurSpanZ * 0.75f, canvasCenter, view, pad);
            Vector2 nd = scPts[n] - nTail;
            float nLen = nd.Length();
            if (nLen > 2f && nLen < 640f)
            {
                sb.Draw(ribbon, nTail, null, Emission(col, 0.42f * alpha),
                    nd.ToRotation(), ribOrig, new Vector2((nLen + 2f) / ribbon.Width, (lineW * 1.4f) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // Основной чёткий контур и звёздные узлы
        for (int n = 0; n < 3; n++)
        {
            Vector2 d = scPts[n + 1] - scPts[n];
            float len = d.Length();
            if (len < 2f || len > 920f) continue;
            float rot = d.ToRotation();
            sb.Draw(ribbon, scPts[n], null, Emission(col, 0.44f * alpha),
                rot, ribOrig, new Vector2(len / ribbon.Width, (lineW * 2.5f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, scPts[n], null, Emission(Color.White, 0.84f * alpha),
                rot, ribOrig, new Vector2(len / ribbon.Width, lineW / ribbon.Height), SpriteEffects.None, 0f);
        }

        float nodeSz = Math.Clamp(24f * invZ, 6f, 58f);
        for (int n = 0; n < 4; n++)
        {
            sb.Draw(bloom, scPts[n], null, Emission(col, 0.36f * alpha),
                0f, bloomOrig, (nodeSz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, scPts[n], null, Emission(Color.White, 0.96f * alpha),
                time + n, diamOrig, new Vector2(nodeSz / diamond.Width, (nodeSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, scPts[n], null, Emission(Color.White, 0.96f * alpha),
                time + n + MathHelper.PiOver2, diamOrig, new Vector2(nodeSz / diamond.Width, (nodeSz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Декоративный вращающийся глиф в боковом пролёте (Kind = 8) с усиленным 4-ступенчатым Z-VectorBlur!
    /// </summary>
    private static void DrawPhase3ScenicFlankGlyph(
        SpriteBatch sb,
        in Phase3ScenicBodySnapshot body,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float alpha,
        float time)
    {
        if (alpha <= 0.02f) return;
        float z = body.DepthZ;
        Vector2 sc = ProjectPhase3Point(body.CenterWorld, z, canvasCenter, view, pad);
        const float margin = 220f;
        if (sc.X < -margin || sc.X > canvasSize.X + margin || sc.Y < -margin || sc.Y > canvasSize.Y + margin)
            return;

        int libCount = AbyssGlyphs.Length;
        int step = (int)MathF.Floor(time * 3.8f + body.Seed * 0.7f);
        int glyphIdx = ((int)(Hash01(body.Seed + step * 5.7f) * libCount) % libCount + libCount) % libCount;

        float invZ = 1f / Math.Max(0.24f, z);
        float baseScale = body.RadiusWorld * 0.095f;
        float gScale = Math.Clamp(baseScale * invZ, 0.9f, 11.5f);
        float rot = body.TiltRad + MathF.Sin(time * 1.8f + body.Seed) * 0.35f;
        float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
        float strokeW = Math.Clamp(2.2f * invZ, 1.2f, 6.2f);
        Color gCol = (((int)body.Seed % 3) == 0) ? new Color(218, 236, 255) : new Color(148, 218, 255);

        float blurSpanZ = Math.Clamp(body.SpeedZ * 8.2f, 0.42f, 0.96f);

        // 4 мягких Z-VectorBlur эха глифа назад по глубине!
        for (int eb = 4; eb >= 1; eb--)
        {
            float frac = eb / 4f;
            float ez = z + frac * blurSpanZ;
            float eInvZ = 1f / Math.Max(0.28f, ez);
            Vector2 eSc = ProjectPhase3Point(body.CenterWorld, ez, canvasCenter, view, pad);
            float eScale = Math.Clamp(baseScale * eInvZ, 0.65f, 10.5f);
            float eStrokeW = Math.Clamp(2.4f * eInvZ, 1.1f, 5.8f);
            float eAlpha = alpha * MathF.Pow(1f - frac * 0.78f, 1.65f) * 0.40f;
            DrawAbyssGlyphStrokes(sb, eSc, glyphIdx, eScale, cRot, sRot, eStrokeW, gCol, eAlpha, whiteCoreAlpha: 0f);
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, sc, null, Emission(gCol, 0.28f * alpha),
            0f, bloom.Size() * 0.5f, (26f * gScale) / bloom.Width, SpriteEffects.None, 0f);
        DrawAbyssGlyphStrokes(sb, sc, glyphIdx, gScale, cRot, sRot, strokeW, gCol, alpha, whiteCoreAlpha: 0.60f);
    }

    // =========================================================================
    // PLAYER FORM: EMERALD-GREEN STAR + SILKY TRAIL + CLEAN PROGRESS BAR
    // =========================================================================
    private static void DrawPhase3PlayerGreenStar(
        SpriteBatch sb,
        in Phase3TransitionRenderState state,
        ReadOnlySpan<Vector2> trail,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float op = Math.Clamp(opacity, 0f, 1f);
        if (op <= 0.02f) return;

        Vector2 headSc = Vector2.Transform(state.PlayerWorld - Main.screenPosition, view) + pad;
        if (headSc.X < -240f || headSc.X > canvasSize.X + 240f || headSc.Y < -240f || headSc.Y > canvasSize.Y + 240f)
            return;

        bool onWhiteBg = state.Stage == 1 || state.Stage == 2 || state.Stage == 3;
        bool boosting = state.BoostingSpace && (state.Stage == 2 || state.Stage == 4);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color deepEmerald = new(6, 118, 62);
        Color vividEmerald = state.PlayerHurting ? new Color(255, 78, 98) : new Color(22, 238, 132);
        Color brightMint = state.PlayerHurting ? new Color(255, 210, 218) : new Color(176, 255, 214);
        Color inkOutline = new(4, 34, 18);

        if (trail.Length >= 2)
        {
            Vector2 prevSc = headSc;
            for (int k = 1; k < trail.Length; k++)
            {
                Vector2 curSc = Vector2.Transform(trail[k] - Main.screenPosition, view) + pad;
                Vector2 d = curSc - prevSc;
                float len = d.Length();
                if (len > 0.5f && len < 360f)
                {
                    float frac = k / (float)(trail.Length - 1);
                    float inv = 1f - frac;
                    float aSeg = MathF.Pow(inv, 1.55f) * op;
                    float rot = d.ToRotation();
                    float w = (boosting ? 28f : 18f) * inv;

                    if (onWhiteBg)
                    {
                        sb.Draw(ribbon, prevSc, null, Surface(deepEmerald, 0.50f * aSeg),
                            rot, ribOrig, new Vector2((len + 3f) / ribbon.Width, (w * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Surface(vividEmerald, 0.88f * aSeg),
                            rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 0.72f) / ribbon.Height), SpriteEffects.None, 0f);
                    }
                    else
                    {
                        sb.Draw(ribbon, prevSc, null, Emission(vividEmerald, 0.44f * aSeg),
                            rot, ribOrig, new Vector2((len + 4f) / ribbon.Width, (w * 1.85f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, prevSc, null, Emission(brightMint, 0.86f * aSeg),
                            rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 0.62f) / ribbon.Height), SpriteEffects.None, 0f);
                    }
                }
                prevSc = curSc;
            }
        }

        float pulse = 0.90f + 0.10f * MathF.Sin(time * (boosting ? 26f : 14f));
        float sz = (boosting ? 56f : 44f) * pulse;
        float spin = time * (boosting ? 4.2f : 2.1f);

        if (onWhiteBg)
        {
            sb.Draw(bloom, headSc, null, Surface(vividEmerald, 0.38f * op),
                0f, bloomOrig, (sz * 1.95f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Surface(inkOutline, 0.94f * op),
                0f, diamOrig, new Vector2((sz * 1.44f) / diamond.Width, (sz * 0.30f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Surface(inkOutline, 0.94f * op),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.44f) / diamond.Width, (sz * 0.30f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, headSc, null, Surface(deepEmerald, 0.96f * op),
                spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.94f) / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Surface(deepEmerald, 0.96f * op),
                spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.94f) / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, headSc, null, Surface(vividEmerald, 1.0f * op),
                0f, diamOrig, new Vector2((sz * 1.24f) / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Surface(vividEmerald, 1.0f * op),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.24f) / diamond.Width, (sz * 0.18f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, headSc, null, Surface(brightMint, 1.0f * op),
                0f, diamOrig, new Vector2((sz * 0.68f) / diamond.Width, (sz * 0.09f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Surface(brightMint, 1.0f * op),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.68f) / diamond.Width, (sz * 0.09f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(shock, headSc, null, Surface(inkOutline, 0.88f * op),
                spin, shockOrig, 22f / shock.Width, SpriteEffects.None, 0f);
            if (boosting)
            {
                float bPhase = (time * 3.8f) % 1f;
                float bRing = MathHelper.Lerp(30f, 82f, bPhase);
                sb.Draw(shock, headSc, null, Surface(vividEmerald, (1f - bPhase) * 0.88f * op),
                    -spin, shockOrig, bRing / shock.Width, SpriteEffects.None, 0f);
            }
        }
        else
        {
            sb.Draw(bloom, headSc, null, Emission(vividEmerald, 0.64f * op),
                0f, bloomOrig, (sz * 2.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Emission(vividEmerald, 0.92f * op),
                spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.96f) / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Emission(vividEmerald, 0.92f * op),
                spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.96f) / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, headSc, null, Emission(vividEmerald, 1.0f * op),
                0f, diamOrig, new Vector2((sz * 1.44f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Emission(vividEmerald, 1.0f * op),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.44f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, headSc, null, Emission(Color.White, 1.0f * op),
                0f, diamOrig, new Vector2((sz * 0.86f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc, null, Emission(Color.White, 1.0f * op),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.86f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, headSc, null, Emission(brightMint, 0.95f * op),
                0f, bloomOrig, (sz * 0.42f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, headSc, null, Emission(brightMint, 0.85f * op),
                spin, shockOrig, 22f / shock.Width, SpriteEffects.None, 0f);
            if (boosting)
            {
                // Импульсные изумрудные кольца +40% форсажа в Акте 2!
                float bPhase = (time * 4.4f) % 1f;
                float bRing = MathHelper.Lerp(28f, 84f, bPhase);
                sb.Draw(shock, headSc, null, Emission(vividEmerald, (1f - bPhase) * 0.92f * op),
                    -spin * 1.4f, shockOrig, bRing / shock.Width, SpriteEffects.None, 0f);
            }
        }

        // Чёткая диегетическая полоска прогресса под зелёной звёздочкой
        float barProgress = state.Stage == 2 ? state.Act1Distance01 : state.TotalProgress01;
        float barW = 62f;
        Vector2 barOrigin = headSc + new Vector2(-barW * 0.5f, 32f);
        Color barBg = onWhiteBg ? Surface(new Color(14, 22, 18), 0.34f * op) : Surface(new Color(18, 32, 26), 0.65f * op);
        Color barFg = onWhiteBg ? Surface(boosting ? vividEmerald : deepEmerald, 0.96f * op) : Emission(vividEmerald, 0.98f * op);
        sb.Draw(pixel, barOrigin, new Rectangle(0, 0, 1, 1), barBg, 0f, Vector2.Zero, new Vector2(barW, 4.5f), SpriteEffects.None, 0f);
        sb.Draw(pixel, barOrigin, new Rectangle(0, 0, 1, 1), barFg, 0f, Vector2.Zero, new Vector2(barW * Math.Clamp(barProgress, 0f, 1f), 4.5f), SpriteEffects.None, 0f);

        // Надпись над зелёной звёздочкой в первые секунды Акта 1 И Акта 2: «SPACEBAR MOVE FASTER»
        if (state.BoostHintAlpha > 0.02f)
        {
            float ha = Math.Clamp(state.BoostHintAlpha * op, 0f, 1f);
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const string hintText = "SPACEBAR MOVE FASTER";
            Vector2 textSize = font.MeasureString(hintText);
            float textScale = 0.94f + 0.05f * MathF.Sin(time * 9.5f);
            float bobY = MathF.Sin(time * 7.5f) * 3.5f;
            Vector2 textPos = headSc + new Vector2(0f, -48f + bobY);

            Color outline = (onWhiteBg ? new Color(6, 20, 14) : new Color(2, 8, 6)) * (0.96f * ha);
            Color fill = onWhiteBg
                ? (boosting ? new Color(18, 224, 118) : new Color(10, 152, 82)) * ha
                : (boosting ? new Color(172, 255, 212) : new Color(68, 248, 156)) * ha;
            Vector2 orig = textSize * 0.5f;

            sb.DrawString(font, hintText, textPos + new Vector2(-1.6f, 0f), outline, 0f, orig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, hintText, textPos + new Vector2(1.6f, 0f), outline, 0f, orig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, hintText, textPos + new Vector2(0f, -1.6f), outline, 0f, orig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, hintText, textPos + new Vector2(0f, 1.6f), outline, 0f, orig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, hintText, textPos, fill, 0f, orig, textScale, SpriteEffects.None, 0f);
        }
    }
}

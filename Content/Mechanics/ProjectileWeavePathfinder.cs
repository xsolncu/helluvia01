#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемый планировщик и физический страж траекторий `Arc-Weave` / безопасных блинков для helluvia01:
/// - ГАРАНТИРОВАННО не переносит игрока сквозь твёрдые тайлы, 1-тайловые стены, закрытые двери, наклонные блоки,
///   эхо-блоки (невидимые твёрдые стены), границы мира и модовые барьеры арены;
/// - Все проверки отрезков и движения выполняются микрошагами &lt;= 6px через `Collision.TileCollision` + `IsBoxBlocked`;
/// - Строит плавные лавирующие кривые обхода снарядов с валидацией каждого сегмента!
/// </summary>
public static class ProjectileWeavePathfinder
{
    private const float MicroStepPx = 6f; // Меньше половины одного 16px-тайла -> проскочить тонкую стену невозможно!
    private const float PlayableBorderMarginPx = 688f; // Стандартная игровая граница Terraria (~43 тайла от края карты)

    private static readonly string[] BarrierKeywords = new string[]
    {
        "ArenaBorder", "ArenaWall", "ArenaBarrier", "ArenaBoundary",
        "BarrierWall", "InvisibleWall", "PathBlocker", "BrimstoneArena", "WallBarrier"
    };

    private static bool IsOutsidePlayableWorld(Vector2 topLeft, int pw, int ph)
    {
        float minX = MathF.Max(Main.leftWorld + PlayableBorderMarginPx, 64f);
        float maxX = MathF.Min(Main.rightWorld - PlayableBorderMarginPx - pw, Main.maxTilesX * 16f - 64f - pw);
        float minY = MathF.Max(Main.topWorld + PlayableBorderMarginPx, 64f);
        float maxY = MathF.Min(Main.bottomWorld - PlayableBorderMarginPx - ph, Main.maxTilesY * 16f - 64f - ph);
        return topLeft.X < minX || topLeft.X > maxX || topLeft.Y < minY || topLeft.Y > maxY;
    }

    private static bool MatchesBarrierName(string? typeName)
    {
        if (string.IsNullOrEmpty(typeName))
            return false;
        for (int i = 0; i < BarrierKeywords.Length; i++)
        {
            if (typeName.IndexOf(BarrierKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Проверяет, не перекрывает ли хитбокс игрока модовый барьер/невидимую стену арены (projectile/NPC-блокиратор пути).
    /// Обычные враги, боссы и их снаряды здесь НЕ считаются стенами.
    /// </summary>
    private static bool IsBlockedByBarrierEntity(Vector2 topLeft, int pw, int ph)
    {
        Rectangle box = new((int)topLeft.X - 2, (int)topLeft.Y - 2, pw + 4, ph + 4);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.ModProjectile == null)
                continue;
            if (!box.Intersects(p.Hitbox))
                continue;
            if (MatchesBarrierName(p.ModProjectile.GetType().Name))
                return true;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.ModNPC == null || n.boss || n.CanBeChasedBy())
                continue;
            if (!box.Intersects(n.Hitbox))
                continue;
            if (MatchesBarrierName(n.ModNPC.GetType().Name))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Жёсткая проверка нахождения хитбокса игрока в твёрдых тайлах, невидимых solid-блоках (Echo), закрытых дверях,
    /// границах мира или барьерах-блокираторах пути!
    /// </summary>
    public static bool IsBoxBlocked(Vector2 topLeft, int pw, int ph)
    {
        if (IsOutsidePlayableWorld(topLeft, pw, ph))
            return true;

        if (Collision.SolidCollision(topLeft, pw, ph))
            return true;

        // Дополнительная потайловая проверка с +2px запасом: закрывает краевые 1px щели и закрытые двери/эхо-блоки!
        int x0 = Math.Clamp((int)MathF.Floor((topLeft.X - 2f) / 16f), 0, Main.maxTilesX - 1);
        int x1 = Math.Clamp((int)MathF.Floor((topLeft.X + pw + 2f) / 16f), 0, Main.maxTilesX - 1);
        int y0 = Math.Clamp((int)MathF.Floor((topLeft.Y - 2f) / 16f), 0, Main.maxTilesY - 1);
        int y1 = Math.Clamp((int)MathF.Floor((topLeft.Y + ph + 2f) / 16f), 0, Main.maxTilesY - 1);

        for (int tx = x0; tx <= x1; tx++)
        {
            for (int ty = y0; ty <= y1; ty++)
            {
                Tile tile = Framing.GetTileSafely(tx, ty);
                if (!tile.HasUnactuatedTile)
                    continue;
                int tType = tile.TileType;
                if (Main.tileSolid[tType] && !Main.tileSolidTop[tType])
                    return true;
            }
        }

        if (IsBlockedByBarrierEntity(topLeft, pw, ph))
            return true;

        return false;
    }

    /// <summary>
    /// Выполняет точный микрошаговый (&lt;=6px) физический прогон хитбокса игрока от `fromCenter` до `toCenter`
    /// через `Collision.TileCollision` + `IsBoxBlocked`.
    /// Возвращает последнюю 100%-свободную точку и флаг `hitObstacle`, если на пути встретилась ЛЮБАЯ преграда!
    /// </summary>
    public static Vector2 SweepUnobstructed(Vector2 fromCenter, Vector2 toCenter, int pw, int ph, out bool hitObstacle)
    {
        hitObstacle = false;
        Vector2 half = new Vector2(pw * 0.5f, ph * 0.5f);
        Vector2 curTL = fromCenter - half;

        Vector2 total = toCenter - fromCenter;
        float dist = total.Length();
        if (dist <= 0.5f)
        {
            if (IsBoxBlocked(curTL, pw, ph))
                hitObstacle = true;
            return fromCenter;
        }

        int steps = Math.Clamp((int)MathF.Ceiling(dist / MicroStepPx), 1, 260);
        Vector2 stepVec = total / steps;

        for (int s = 0; s < steps; s++)
        {
            // Collision.TileCollision с fallThrough=true проходит платформы, но ЖЁСТКО стопит на любых solid-тайлах, наклонах и диагональных стыках!
            Vector2 allowed = Collision.TileCollision(curTL, stepVec, pw, ph, fallThrough: true, fall2: true);
            if (Vector2.DistanceSquared(allowed, stepVec) > 0.20f)
            {
                hitObstacle = true;
                Vector2 nudged = curTL + allowed;
                if (!IsBoxBlocked(nudged, pw, ph))
                    curTL = nudged;
                return curTL + half;
            }

            Vector2 nextTL = curTL + allowed;
            if (IsBoxBlocked(nextTL, pw, ph))
            {
                hitObstacle = true;
                return curTL + half;
            }

            curTL = nextTL;
        }

        return curTL + half;
    }

    /// <summary>
    /// Проверяет, абсолютно ли чист прямой отрезок для всего хитбокса игрока (без стен, тайлов, диагональных щелей и барьеров).
    /// </summary>
    public static bool IsSegmentTileClear(Vector2 fromCenter, Vector2 toCenter, int pw, int ph)
    {
        SweepUnobstructed(fromCenter, toCenter, pw, ph, out bool hitObstacle);
        return !hitObstacle;
    }

    /// <summary>
    /// Возвращает максимально далёкую достижимую точку вдоль отрезка `fromCenter -> desiredCenter`,
    /// аккуратно останавливаясь строго ПЕРЕД первой стеной/тайлом/барьером!
    /// </summary>
    public static Vector2 TraceMaxUnobstructedCenter(Player owner, Vector2 fromCenter, Vector2 desiredCenter) =>
        SweepUnobstructed(fromCenter, desiredCenter, owner.width, owner.height, out _);

    /// <summary>
    /// Проверяет, можно ли добраться из `fromCenter` в `toCenter` БЕЗ прохода сквозь стены
    /// (либо по прямой, либо по проверенному 2-сегментному обходу угла; если есть обход — возвращает `detourWaypoint`).
    /// </summary>
    public static bool TryFindUnobstructedRoute(
        Vector2 fromCenter,
        Vector2 toCenter,
        int pw,
        int ph,
        out Vector2? detourWaypoint)
    {
        detourWaypoint = null;
        if (IsBoxBlocked(toCenter - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph))
            return false;

        if (IsSegmentTileClear(fromCenter, toCenter, pw, ph))
            return true;

        Vector2 delta = toCenter - fromCenter;
        float dist = delta.Length();
        if (dist < 16f)
            return false;

        Vector2 mid = (fromCenter + toCenter) * 0.5f;
        Vector2 perp = new Vector2(-delta.Y / dist, delta.X / dist);
        float[] offsets = new float[] { 80f, -80f, 150f, -150f, 220f, -220f };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 wp = mid + perp * offsets[i];
            if (IsSegmentTileClear(fromCenter, wp, pw, ph) && IsSegmentTileClear(wp, toCenter, pw, ph))
            {
                detourWaypoint = wp;
                return true;
            }
        }

        return false;
    }

    public static bool HasUnobstructedRoute(Player owner, Vector2 fromCenter, Vector2 toCenter) =>
        TryFindUnobstructedRoute(fromCenter, toCenter, owner.width, owner.height, out _);

    /// <summary>
    /// Безопасное физическое перемещение на шаг `delta` микрошагами &lt;= 6px (используется на каждом тике рывка):
    /// мгновенно останавливается при контакте с любой твёрдой поверхностью, стеной или барьером!
    /// </summary>
    public static bool MoveStepUnobstructed(Player owner, Vector2 delta)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 half = new Vector2(pw * 0.5f, ph * 0.5f);
        Vector2 fromCenter = owner.position + half;
        Vector2 targetCenter = fromCenter + delta;

        Vector2 landed = SweepUnobstructed(fromCenter, targetCenter, pw, ph, out bool hitObstacle);
        Vector2 landedTL = landed - half;
        if (!IsBoxBlocked(landedTL, pw, ph))
            owner.position = landedTL;

        owner.velocity = Vector2.Zero;
        owner.fallStart = (int)(owner.position.Y / 16f);
        return hitObstacle;
    }

    /// <summary>
    /// Безопасный блинк/телепорт: НИКОГДА не переносит игрока сквозь твёрдые тайлы, стены или барьеры!
    /// Если прямой путь или обход угла чист — переносит в `desiredCenter`; иначе останавливает строго ПЕРЕД стеной!
    /// </summary>
    public static bool TrySafeBlinkTo(Player owner, Vector2 desiredCenter, out Vector2 landedCenter)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 half = new Vector2(pw * 0.5f, ph * 0.5f);
        Vector2 startCenter = owner.position + half;

        if (TryFindUnobstructedRoute(startCenter, desiredCenter, pw, ph, out _))
        {
            Vector2 destTL = desiredCenter - half;
            if (!IsBoxBlocked(destTL, pw, ph))
            {
                owner.position = destTL;
                owner.velocity = Vector2.Zero;
                owner.fallStart = (int)(owner.position.Y / 16f);
                landedCenter = desiredCenter;
                return true;
            }
        }

        // Если за стеной/барьером — докатываемся только до максимально близкой ЧИСТОЙ точки перед преградой!
        Vector2 clampedCenter = SweepUnobstructed(startCenter, desiredCenter, pw, ph, out _);
        Vector2 clampedTL = clampedCenter - half;
        if (!IsBoxBlocked(clampedTL, pw, ph))
        {
            owner.position = clampedTL;
            owner.velocity = Vector2.Zero;
            owner.fallStart = (int)(owner.position.Y / 16f);
            landedCenter = clampedCenter;
            return Vector2.DistanceSquared(startCenter, clampedCenter) > 16f;
        }

        owner.velocity = Vector2.Zero;
        landedCenter = startCenter;
        return false;
    }

    private static Vector2 ComputeProjectileRepulsion(Vector2 sampleCenter, Vector2 moveDir, float checkRadius = 255f)
    {
        Vector2 perp = new Vector2(-moveDir.Y, moveDir.X);
        float rSq = checkRadius * checkRadius;
        Vector2 push = Vector2.Zero;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;

            for (int k = 0; k < 3; k++)
            {
                float lookTicks = k == 0 ? 0f : (k == 1 ? 4f : 9f);
                Vector2 pPos = p.Center + p.velocity * lookTicks;
                Vector2 away = sampleCenter - pPos;
                float dSq = away.LengthSquared();
                if (dSq >= rSq)
                    continue;

                float d = MathF.Max(10f, MathF.Sqrt(dSq));
                float w = 1f - d / checkRadius;
                w = w * w * (k == 0 ? 1.15f : (k == 1 ? 0.85f : 0.55f));

                float side = Vector2.Dot(away, perp);
                float sideSign = MathF.Abs(side) > 4f ? MathF.Sign(side) : ((i % 2 == 0) ? 1f : -1f);
                push += perp * (sideSign * w * 185f) + (away / d) * (w * 42f);
            }
        }

        return push;
    }

    /// <summary>
    /// Находит ближайшую безопасную точку для `Arc-Weave`, СТРОГО достижимую без прохода сквозь твёрдые тайлы и барьеры!
    /// Если вокруг тесная комната — находит самую дальнюю чистую точку в пределах комнаты (никогда не прыгает за стену!).
    /// </summary>
    public static Vector2 FindReachableArcWeaveDestination(
        Player owner,
        Vector2 originCenter,
        float minDist,
        float maxDist,
        Vector2? preferredDir = null,
        Vector2? avoidCenter = null,
        float minDistFromAvoid = 0f)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 bestPos = originCenter;
        float bestScore = float.MaxValue;
        bool foundAny = false;
        float minAvoidSq = minDistFromAvoid * minDistFromAvoid;

        float[] radii = new float[] { minDist + 24f, (minDist + maxDist) * 0.5f, maxDist };
        for (int rIdx = 0; rIdx < radii.Length; rIdx++)
        {
            float rad = radii[rIdx];
            for (int aIdx = 0; aIdx < 24; aIdx++)
            {
                float ang = (aIdx / 24f) * MathHelper.TwoPi;
                Vector2 cand = originCenter + ang.ToRotationVector2() * rad;
                Vector2 tl = cand - new Vector2(pw * 0.5f, ph * 0.5f);
                if (IsBoxBlocked(tl, pw, ph))
                    continue;

                if (avoidCenter.HasValue && minDistFromAvoid > 10f
                    && Vector2.DistanceSquared(cand, avoidCenter.Value) < minAvoidSq)
                    continue;

                if (!TryFindUnobstructedRoute(originCenter, cand, pw, ph, out Vector2? detour))
                    continue;

                float wallPenalty = detour.HasValue ? 48f : 0f;
                float danger = SafeCombatPositionFinder.EvaluateDangerScore(cand, pw, ph);
                float distBias = rad * 0.16f;
                float dirBias = 0f;
                if (preferredDir.HasValue && preferredDir.Value.LengthSquared() > 0.01f)
                {
                    Vector2 dn = (cand - originCenter).SafeNormalize(Vector2.UnitX);
                    dirBias = (1f - Vector2.Dot(dn, Vector2.Normalize(preferredDir.Value))) * 48f;
                }

                float score = danger + wallPenalty + distBias + dirBias;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestPos = cand;
                    foundAny = true;
                }
            }
        }

        if (foundAny)
            return bestPos;

        // Фоллбек внутри закрытого помещения: трассируем лучи по 24 направлениям строго ДО стен и берём самую безопасную достижимую точку!
        Vector2 pref = preferredDir.HasValue && preferredDir.Value.LengthSquared() > 0.01f
            ? Vector2.Normalize(preferredDir.Value)
            : new Vector2(owner.direction, -0.35f);

        float fallbackBestScore = float.MaxValue;
        Vector2 fallbackBest = originCenter;
        for (int aIdx = 0; aIdx < 24; aIdx++)
        {
            float ang = (aIdx / 24f) * MathHelper.TwoPi;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 maxClear = SweepUnobstructed(originCenter, originCenter + dir * maxDist, pw, ph, out _);
            float traveled = Vector2.Distance(originCenter, maxClear);
            if (traveled < 36f)
                continue;

            float danger = SafeCombatPositionFinder.EvaluateDangerScore(maxClear, pw, ph);
            float bossBonus = avoidCenter.HasValue ? -MathF.Min(minDistFromAvoid, Vector2.Distance(maxClear, avoidCenter.Value)) * 0.55f : 0f;
            float distBonus = -MathF.Min(minDist, traveled) * 0.35f;
            float dirPen = (1f - Vector2.Dot(dir, pref)) * 28f;
            float sc = danger + bossBonus + distBonus + dirPen;
            if (sc < fallbackBestScore)
            {
                fallbackBestScore = sc;
                fallbackBest = maxClear;
            }
        }

        return fallbackBest;
    }

    /// <summary>
    /// Строит плавную лавирующую кривую `Arc-Weave` от `startWorld` до `endWorld`,
    /// валидируя КАЖДЫЙ контрольный узел и КАЖДЫЙ сегмент через `SweepUnobstructed`!
    /// </summary>
    public static Vector2[] BuildWeavePath(
        Player owner,
        Vector2 startWorld,
        Vector2 endWorld,
        int pointCount = 12,
        float baseCurveWavePx = 68f)
    {
        pointCount = Math.Clamp(pointCount, 5, 18);
        int pw = owner.width;
        int ph = owner.height;

        // Гарантируем, что сама конечная точка достижима без прохода сквозь стены!
        Vector2? requiredDetour = null;
        if (!TryFindUnobstructedRoute(startWorld, endWorld, pw, ph, out requiredDetour))
        {
            endWorld = SweepUnobstructed(startWorld, endWorld, pw, ph, out _);
            requiredDetour = null;
        }

        Vector2[] pts = new Vector2[pointCount];
        pts[0] = startWorld;
        pts[pointCount - 1] = endWorld;

        Vector2 delta = endWorld - startWorld;
        float totalLen = delta.Length();
        if (totalLen < 24f)
        {
            for (int i = 1; i < pointCount - 1; i++)
                pts[i] = Vector2.Lerp(startWorld, endWorld, i / (float)(pointCount - 1));
            return pts;
        }

        Vector2 dir = delta / totalLen;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        float waveSign = owner.direction >= 0 ? 1f : -1f;
        float effWave = MathF.Min(baseCurveWavePx, totalLen * 0.24f);

        for (int i = 1; i < pointCount - 1; i++)
        {
            float u = i / (float)(pointCount - 1);
            float env = MathF.Sin(u * MathHelper.Pi);

            // Если прямой путь шёл вокруг угла через detour — ведём базовую кривую по квадратичной Безье через угол!
            Vector2 basePt;
            if (requiredDetour.HasValue)
            {
                float inv = 1f - u;
                basePt = (inv * inv) * startWorld + (2f * inv * u) * requiredDetour.Value + (u * u) * endWorld;
            }
            else
            {
                basePt = Vector2.Lerp(startWorld, endWorld, u);
            }

            float sWave = MathF.Sin(u * MathHelper.TwoPi) * effWave * env * waveSign;
            Vector2 repulse = ComputeProjectileRepulsion(basePt, dir, checkRadius: 255f);
            Vector2 offset = perp * sWave + repulse * env;
            if (offset.Length() > 220f)
                offset = Vector2.Normalize(offset) * 220f;

            Vector2 cand = basePt + offset;
            if (IsBoxBlocked(cand - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph)
                || !IsSegmentTileClear(pts[i - 1], cand, pw, ph))
            {
                Vector2 halfCand = basePt + offset * 0.45f;
                if (!IsBoxBlocked(halfCand - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph)
                    && IsSegmentTileClear(pts[i - 1], halfCand, pw, ph))
                {
                    cand = halfCand;
                }
                else if (!IsBoxBlocked(basePt - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph)
                    && IsSegmentTileClear(pts[i - 1], basePt, pw, ph))
                {
                    cand = basePt;
                }
                else
                {
                    cand = SweepUnobstructed(pts[i - 1], basePt, pw, ph, out _);
                }
            }

            pts[i] = cand;
        }

        // Сглаживание с жёсткой проверкой обоих соседних сегментов!
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 1; i < pointCount - 1; i++)
            {
                Vector2 sm = (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f;
                if (!IsBoxBlocked(sm - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph)
                    && IsSegmentTileClear(pts[i - 1], sm, pw, ph)
                    && IsSegmentTileClear(sm, pts[i + 1], pw, ph))
                {
                    pts[i] = sm;
                }
            }
        }

        // Финальный аудит целостности последнего сегмента
        if (!IsSegmentTileClear(pts[pointCount - 2], pts[pointCount - 1], pw, ph))
            pts[pointCount - 1] = SweepUnobstructed(pts[pointCount - 2], pts[pointCount - 1], pw, ph, out _);

        return pts;
    }

    public static Vector2 SamplePath(Vector2[] path, float t)
    {
        if (path == null || path.Length == 0)
            return Vector2.Zero;
        if (path.Length == 1)
            return path[0];

        float scaled = Math.Clamp(t, 0f, 1f) * (path.Length - 1);
        int idx = Math.Clamp((int)MathF.Floor(scaled), 0, path.Length - 2);
        float frac = scaled - idx;
        return Vector2.Lerp(path[idx], path[idx + 1], frac);
    }
}

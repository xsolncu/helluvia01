#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемый поисковик ближайших безопасных боевых точек для рывков и телепортов:
/// избегает твёрдых блоков, вражеских снарядов и контактных хитбоксов врагов/боссов.
/// </summary>
public static class SafeCombatPositionFinder
{
    /// <summary>
    /// Ищет ближайшую свободную от твёрдых блоков точку рядом с desiredCenter.
    /// </summary>
    public static Vector2 FindSafeTileCenter(Player owner, Vector2 desiredCenter, float maxSearchRadius = 216f)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 baseTL = MeleeMotionHelper.ClampToWorld(desiredCenter - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
        if (!Collision.SolidCollision(baseTL, pw, ph))
            return baseTL + new Vector2(pw * 0.5f, ph * 0.5f);

        for (float r = 24f; r <= maxSearchRadius; r += 24f)
        {
            for (int k = 0; k < 16; k++)
            {
                float a = (k / 16f) * MathHelper.TwoPi;
                Vector2 candTL = MeleeMotionHelper.ClampToWorld(desiredCenter + a.ToRotationVector2() * r - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
                if (!Collision.SolidCollision(candTL, pw, ph))
                    return candTL + new Vector2(pw * 0.5f, ph * 0.5f);
            }
        }

        return owner.MountedCenter;
    }

    /// <summary>
    /// Вычисляет «опасность» позиции (0 = идеально безопасно; чем выше, тем ближе вражеские снаряды и контактные хитбоксы).
    /// </summary>
    public static float EvaluateDangerScore(Vector2 candidateCenter, int playerWidth, int playerHeight)
    {
        float danger = 0f;
        Rectangle candBox = new((int)(candidateCenter.X - playerWidth * 0.5f), (int)(candidateCenter.Y - playerHeight * 0.5f), playerWidth, playerHeight);
        candBox.Inflate(18, 18);

        // 1. Штраф за вражеские снаряды (и их предсказанную траекторию на 6 тиков вперёд!)
        const float projCheckSq = 240f * 240f;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;

            float dSq = Vector2.DistanceSquared(candidateCenter, p.Center);
            if (dSq < projCheckSq)
            {
                float d = MathF.Sqrt(dSq);
                float t = 1f - d / 240f;
                danger += (t * t) * 420f;
                if (candBox.Intersects(p.Hitbox))
                    danger += 650f;
            }

            Vector2 futurePos = p.Center + p.velocity * 6f;
            float fSq = Vector2.DistanceSquared(candidateCenter, futurePos);
            if (fSq < 150f * 150f)
            {
                float fd = MathF.Sqrt(fSq);
                danger += (1f - fd / 150f) * 260f;
            }
        }

        // 2. Штраф за пересечение с контактными хитбоксами враждебных NPC / боссов
        const float npcCheckSq = 260f * 260f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.damage <= 0 || n.life <= 0 || n.CountsAsACritter)
                continue;

            if (candBox.Intersects(n.Hitbox))
                danger += n.boss ? 520f : 340f;
            else
            {
                Vector2 near = Vector2.Clamp(candidateCenter, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                float dSq = Vector2.DistanceSquared(candidateCenter, near);
                if (dSq < npcCheckSq)
                {
                    float d = MathF.Sqrt(dSq);
                    danger += (1f - d / 260f) * (n.boss ? 160f : 95f);
                }
            }
        }

        return danger;
    }

    /// <summary>
    /// Находит БЛИЖАЙШУЮ безопасную точку для рывка-ухода (используется в финале UPP Dive Slam!).
    /// </summary>
    public static Vector2 FindNearestSafeEscapePoint(
        Player owner,
        Vector2 originCenter,
        float minDist = 175f,
        float maxDist = 350f,
        Vector2? preferredDir = null,
        Vector2? avoidCenter = null,
        float minDistFromAvoid = 0f,
        bool requireClearPath = false)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 bestPos = originCenter;
        float bestScore = float.MaxValue;
        bool foundAny = false;
        float minAvoidSq = minDistFromAvoid * minDistFromAvoid;

        Vector2 ringCenter = (avoidCenter.HasValue && minDistFromAvoid > 10f) ? avoidCenter.Value : originCenter;
        float[] radii = (avoidCenter.HasValue && minDistFromAvoid > 10f)
            ? new float[] { minDistFromAvoid + 28f, minDistFromAvoid + 105f, minDistFromAvoid + 190f }
            : new float[] { minDist, (minDist + maxDist) * 0.5f, maxDist };

        for (int rIdx = 0; rIdx < radii.Length; rIdx++)
        {
            float rad = radii[rIdx];
            for (int aIdx = 0; aIdx < 24; aIdx++)
            {
                float ang = (aIdx / 24f) * MathHelper.TwoPi;
                Vector2 cand = ringCenter + ang.ToRotationVector2() * rad;
                Vector2 tl = MeleeMotionHelper.ClampToWorld(cand - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
                if (requireClearPath ? ProjectileWeavePathfinder.IsBoxBlocked(tl, pw, ph) : Collision.SolidCollision(tl, pw, ph))
                    continue;

                Vector2 clampedCenter = tl + new Vector2(pw * 0.5f, ph * 0.5f);
                if (avoidCenter.HasValue && minDistFromAvoid > 10f
                    && Vector2.DistanceSquared(clampedCenter, avoidCenter.Value) < minAvoidSq)
                    continue;

                // Жёсткий фильтр: кандидат за стеной/полом/потолком/барьером отбрасывается целиком!
                if (requireClearPath && !ProjectileWeavePathfinder.HasUnobstructedRoute(owner, originCenter, clampedCenter))
                    continue;

                float danger = EvaluateDangerScore(clampedCenter, pw, ph);
                float distBias = Vector2.Distance(originCenter, clampedCenter) * 0.22f;
                float dirBias = 0f;
                if (preferredDir.HasValue && preferredDir.Value.LengthSquared() > 0.01f)
                {
                    Vector2 dNorm = (clampedCenter - originCenter).SafeNormalize(Vector2.UnitX);
                    dirBias = (1f - Vector2.Dot(dNorm, Vector2.Normalize(preferredDir.Value))) * 32f;
                }

                float totalScore = danger + distBias + dirBias;
                if (totalScore < bestScore)
                {
                    bestScore = totalScore;
                    bestPos = clampedCenter;
                    foundAny = true;
                }
            }
        }

        if (foundAny)
            return bestPos;

        if (requireClearPath)
        {
            // НИКОГДА не прыгаем за стену: трассируем чистые лучи внутри текущего помещения!
            return ProjectileWeavePathfinder.FindReachableArcWeaveDestination(
                owner, originCenter, minDist, MathF.Max(maxDist, minDist + 120f), preferredDir, avoidCenter, minDistFromAvoid
            );
        }

        Vector2 fallbackDir = preferredDir.HasValue && preferredDir.Value.LengthSquared() > 0.01f
            ? Vector2.Normalize(preferredDir.Value)
            : (avoidCenter.HasValue ? (originCenter - avoidCenter.Value).SafeNormalize(new Vector2(owner.direction, -0.35f)) : new Vector2(owner.direction, -0.35f));
        float fbDist = MathF.Max(minDist, minDistFromAvoid + 36f);
        return FindSafeTileCenter(owner, ringCenter + fallbackDir * fbDist);
    }

    /// <summary>
    /// Находит БЛИЖАЙШУЮ безопасную точку вокруг цели (босса), из которой удар гарантированно достаёт до цели
    /// (используется в BLITZ для перепрыгивания в безопасную позицию в конце каждого удара!).
    /// </summary>
    public static Vector2 FindSafeStrikePointAroundTarget(
        Player owner,
        NPC target,
        float minReachPx,
        float maxReachPx,
        float minMoveFromCurrentPx = 68f)
    {
        int pw = owner.width;
        int ph = owner.height;
        Vector2 curPos = owner.MountedCenter;
        Vector2 tCenter = target.Center;

        // Автоматически расширяем минимальный радиус, чтобы не влезать внутрь габаритного хитбокса босса!
        float bodyRadius = MathF.Max(target.width, target.height) * 0.52f;
        float safeInner = MathF.Max(minReachPx, bodyRadius + 46f);
        float safeOuter = MathF.Max(safeInner + 56f, maxReachPx);

        Vector2 bestPos = curPos;
        float bestScore = float.MaxValue;
        bool foundAny = false;

        float[] rings = new float[] { safeInner, (safeInner + safeOuter) * 0.5f, safeOuter };
        for (int rIdx = 0; rIdx < rings.Length; rIdx++)
        {
            float rad = rings[rIdx];
            for (int aIdx = 0; aIdx < 16; aIdx++)
            {
                float ang = (aIdx / 16f) * MathHelper.TwoPi;
                Vector2 cand = tCenter + ang.ToRotationVector2() * rad;
                Vector2 tl = MeleeMotionHelper.ClampToWorld(cand - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
                if (Collision.SolidCollision(tl, pw, ph))
                    continue;

                Vector2 clampedCenter = tl + new Vector2(pw * 0.5f, ph * 0.5f);
                float moveDist = Vector2.Distance(curPos, clampedCenter);
                float danger = EvaluateDangerScore(clampedCenter, pw, ph);

                // Предпочитаем ближайшую безопасную точку, но слегка штрафуем стояние на одном и том же пикселе
                float stayPenalty = moveDist < minMoveFromCurrentPx ? 115f : 0f;
                float distBias = moveDist * 0.24f;
                // Небольшой бонус горизонтальным позициям на уровне босса (горизонтальные удары Blitz смотрятся сочнее!)
                float verticalBias = MathF.Abs(clampedCenter.Y - tCenter.Y) * 0.12f;

                float totalScore = danger + distBias + stayPenalty + verticalBias;
                if (totalScore < bestScore)
                {
                    bestScore = totalScore;
                    bestPos = clampedCenter;
                    foundAny = true;
                }
            }
        }

        return foundAny ? bestPos : FindSafeTileCenter(owner, tCenter + new Vector2((curPos.X >= tCenter.X ? 1 : -1) * safeInner, 0f));
    }
}

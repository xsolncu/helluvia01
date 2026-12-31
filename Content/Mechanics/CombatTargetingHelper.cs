#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемый модуль боевого таргетинга для helluvia01:
/// 1) Строгий приоритет: Босс (ближайший, если боссов несколько) -> цель с НАИБОЛЬШИМ текущим ХП!
/// 2) Детектор близкого пролёта вражеского снаряда (<= marginPx от хитбокса игрока) для Perfect-Dodge приёмов!
/// </summary>
public static class CombatTargetingHelper
{
    public static NPC? FindBossOrHighestHpTarget(Vector2 fromWorld, float maxRange = 1650f)
    {
        float maxSq = maxRange * maxRange;
        NPC? bestBoss = null;
        float bestBossSq = maxSq;
        NPC? highestHpEnemy = null;
        int highestHp = -1;
        float highestHpDistSq = maxSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, n.Center);
            if (dSq > maxSq)
                continue;

            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type];
            if (isBoss)
            {
                if (dSq < bestBossSq)
                {
                    bestBossSq = dSq;
                    bestBoss = n;
                }
            }
            else if (n.life > highestHp || (n.life == highestHp && dSq < highestHpDistSq))
            {
                highestHp = n.life;
                highestHpDistSq = dSq;
                highestHpEnemy = n;
            }
        }

        return bestBoss ?? highestHpEnemy;
    }

    /// <summary>
    /// Проверяет, находится ли хотя бы один вражеский снаряд в пределах `marginPx` от хитбокса игрока
    /// (для идеального уворота за <=30px до снаряда!).
    /// </summary>
    public static bool TryFindGrazingHostileProjectile(Player player, float marginPx, out Projectile? closestProj)
    {
        closestProj = null;
        Rectangle pBox = player.Hitbox;
        float bestDistSq = marginPx * marginPx;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;

            Rectangle hb = p.Hitbox;
            // Точное расстояние между двумя прямоугольниками (0 если уже касаются, <= marginPx если вплотную!)
            float dx = MathF.Max(0f, MathF.Max(pBox.Left - hb.Right, hb.Left - pBox.Right));
            float dy = MathF.Max(0f, MathF.Max(pBox.Top - hb.Bottom, hb.Top - pBox.Bottom));
            float dSq = dx * dx + dy * dy;

            if (dSq <= bestDistSq)
            {
                bestDistSq = dSq;
                closestProj = p;
            }
        }

        return closestProj != null;
    }
}

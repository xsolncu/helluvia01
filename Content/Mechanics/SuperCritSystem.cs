#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемая система Супер-Критов (Super Crit) для оружий helluvia01,
/// поддерживающих шанс крита выше 100% (переполнение свыше 100% = шанс 4x Супер-Крита!).
/// </summary>
public static class SuperCritSystem
{
    /// <summary>
    /// Вычисляет реальный неограниченный шанс крита оружия (база + аксессуары + доп. бонус стаков).
    /// </summary>
    public static float GetEffectiveUncappedCritChance(Player owner, Item weapon, float extraCritPercent = 0f)
    {
        if (owner == null || !owner.active)
            return MathF.Max(0f, extraCritPercent);

        float baseWeaponCrit = weapon != null && !weapon.IsAir
            ? owner.GetWeaponCrit(weapon)
            : owner.GetTotalCritChance(DamageClass.Generic);

        return MathF.Max(0f, baseWeaponCrit + extraCritPercent);
    }

    /// <summary>
    /// Вычисляет шанс Супер-Крита (0..100%) из общего неограниченного шанса крита (>100%).
    /// </summary>
    public static float GetSuperCritChancePercent(float effectiveUncappedCrit) =>
        Math.Clamp(effectiveUncappedCrit - 100f, 0f, 100f);

    /// <summary>
    /// Выполняет бросок крита и Супер-Крита (4x от базового урона = 2x крит * 2x Супер-Крит!)
    /// прямо внутри ModifyHitNPC и возвращает true, если прокнул Супер-Крит!
    /// </summary>
    public static bool TryRollSuperCrit(
        Player owner,
        Item weapon,
        float extraCritPercent,
        ref NPC.HitModifiers modifiers,
        float superCritExtraMultiplier = 2.0f)
    {
        float totalCrit = GetEffectiveUncappedCritChance(owner, weapon, extraCritPercent);
        if (totalCrit <= 0f)
            return false;

        if (totalCrit >= 100f)
        {
            // Гарантированный обычный крит (2x)
            modifiers.SetCrit();

            float superChance = totalCrit - 100f;
            if (superChance >= 100f || Main.rand.NextFloat(100f) < superChance)
            {
                // 2x обычный крит * 2.0f = ровно 4x базового урона!
                modifiers.FinalDamage *= superCritExtraMultiplier;
                return true;
            }
            return false;
        }

        // Если общий крит < 100%, но переданы дополнительные стаки сверх ванильного шанса —
        // применяем полный шанс крита напрямую, чтобы стаки работали честно до 100% тоже!
        if (extraCritPercent > 0f && Main.rand.NextFloat(100f) < totalCrit)
            modifiers.SetCrit();

        return false;
    }

    /// <summary>
    /// Выразительный визуальный и звуковой отклик прока Супер-Крита (4x)!
    /// </summary>
    public static void SpawnSuperCritVfx(
        Player owner,
        NPC target,
        Color primaryColor,
        Color coreColor,
        Color darkColor,
        string label = "✦ SUPER CRIT 4×! ✦")
    {
        if (Main.dedServ)
            return;

        Vector2 pos = target.Center;
        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f, Volume = 0.92f }, pos);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.10f, Volume = 0.78f }, pos);

        EffectDrawing.SpawnParallaxNeedleWave(pos, 26, 12f, 48f, primaryColor, coreColor, 0.89f, 8, 17, 1.48f);

        if (owner.whoAmI == Main.myPlayer)
        {
            CombatText.NewText(target.Hitbox, coreColor, label, dramatic: true);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                pos, Main.rand.NextVector2Unit(), 6.8f, 11f, 10, 1200f
            ));
        }
    }
}

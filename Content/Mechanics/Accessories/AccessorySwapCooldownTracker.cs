#nullable enable
using System;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Глобальная анти-свап защита перезарядок аксессуаров (аналог WeaponSwapCooldownTracker):
/// - Все защитные и активные КД стартуют на полном максимуме при экипировке или входе в мир;
/// - КД тикают вниз только пока аксессуар экипирован;
/// - При снятии или переодевании КД немедленно сбрасываются обратно на полный максимум.
/// </summary>
public struct AccessorySwapCooldownTracker
{
    private bool _wasEquipped;

    public bool IsCurrentlyEquipped => _wasEquipped;

    public void ResetToFullCooldown(ref int cooldown, int fullCooldown)
    {
        _wasEquipped = false;
        cooldown = Math.Max(cooldown, Math.Max(0, fullCooldown));
    }

    public void ResetToFullCooldowns(
        Span<int> skillCds,
        ReadOnlySpan<int> fullSkillCds,
        Span<int> chargeCds = default,
        int fullChargeCd = 0)
    {
        _wasEquipped = false;
        ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
    }

    public static void ApplyFullCooldowns(
        Span<int> skillCds,
        ReadOnlySpan<int> fullSkillCds,
        Span<int> chargeCds = default,
        int fullChargeCd = 0)
    {
        int len = Math.Min(skillCds.Length, fullSkillCds.Length);
        for (int i = 0; i < len; i++)
            skillCds[i] = Math.Max(skillCds[i], Math.Max(0, fullSkillCds[i]));

        if (fullChargeCd > 0)
        {
            for (int i = 0; i < chargeCds.Length; i++)
                chargeCds[i] = Math.Max(chargeCds[i], fullChargeCd);
        }
    }

    /// <summary>
    /// Упрощённый тик для аксессуаров с одним КД (вызывать в PostUpdate).
    /// Возвращает true в кадр экипировки.
    /// </summary>
    public bool Update(bool isEquipped, ref int cooldown, int fullCooldown)
    {
        int clampedFull = Math.Max(0, fullCooldown);
        if (!isEquipped)
        {
            if (_wasEquipped)
            {
                _wasEquipped = false;
                cooldown = Math.Max(cooldown, clampedFull);
            }
            return false;
        }

        if (!_wasEquipped)
        {
            _wasEquipped = true;
            cooldown = Math.Max(cooldown, clampedFull);
            return true;
        }

        if (cooldown > 0)
            cooldown--;

        return false;
    }

    /// <summary>
    /// Полный тик для аксессуаров с несколькими КД и/или зарядами (вызывать в PostUpdate).
    /// Возвращает true в кадр экипировки.
    /// </summary>
    public bool Update(
        bool isEquipped,
        Span<int> skillCds,
        ReadOnlySpan<int> fullSkillCds,
        Span<int> chargeCds = default,
        int fullChargeCd = 0)
    {
        if (!isEquipped)
        {
            if (_wasEquipped)
            {
                _wasEquipped = false;
                ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            }
            return false;
        }

        if (!_wasEquipped)
        {
            _wasEquipped = true;
            ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            return true;
        }

        for (int i = 0; i < skillCds.Length; i++)
        {
            if (skillCds[i] > 0)
                skillCds[i]--;
        }

        for (int i = 0; i < chargeCds.Length; i++)
        {
            if (chargeCds[i] > 0)
                chargeCds[i]--;
        }

        return false;
    }
}

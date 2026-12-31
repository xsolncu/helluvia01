#nullable enable
using System;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Глобальное правило перезарядки навыков оружия ближнего боя (`helluvia01` v95+):
/// - Все навыки оружия изначально стартуют на ПОЛНОМ КД при входе в мир / взятии оружия в руки;
/// - КД убывает ТОЛЬКО пока игрок держит данное оружие в руках;
/// - Если игрок свапнулся на другое оружие, при возврате обратно все КД навыков (и зарядов) возобновляются заново!
/// </summary>
public struct WeaponSwapCooldownTracker
{
    private bool _wasHolding;

    public bool IsCurrentlyHolding => _wasHolding;

    /// <summary>
    /// Сбрасывает состояние удержания (при смерти / входе в мир) и выставляет все КД на полный максимум.
    /// </summary>
    public void ResetToFullCooldowns(
        Span<int> skillCds,
        ReadOnlySpan<int> fullSkillCds,
        Span<int> chargeCds = default,
        int fullChargeCd = 0)
    {
        _wasHolding = false;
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
            skillCds[i] = Math.Max(skillCds[i], fullSkillCds[i]);

        if (fullChargeCd > 0)
        {
            for (int i = 0; i < chargeCds.Length; i++)
                chargeCds[i] = Math.Max(chargeCds[i], fullChargeCd);
        }
    }

    /// <summary>
    /// Вызывать каждый тик в `PostUpdate`!
    /// - Если `!isHolding`: помечает свап и немедленно возобновляет КД при следующем возврате на оружие;
    /// - В момент взятия в руки (`!_wasHolding && isHolding`): выставляет полные КД всем навыкам;
    /// - Пока оружие в руках (`_wasHolding && isHolding`): тикает все КД вниз на 1 тик!
    /// Возвращает `true` в кадр взятия оружия в руки (можно сбросить доп. частные таймеры).
    /// </summary>
    public bool Update(
        bool isHolding,
        Span<int> skillCds,
        ReadOnlySpan<int> fullSkillCds,
        Span<int> chargeCds = default,
        int fullChargeCd = 0)
    {
        if (!isHolding)
        {
            if (_wasHolding)
            {
                _wasHolding = false;
                ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            }
            return false;
        }

        if (!_wasHolding)
        {
            _wasHolding = true;
            ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            return true;
        }

        for (int i = 0; i < skillCds.Length; i++)
            if (skillCds[i] > 0) skillCds[i]--;

        for (int i = 0; i < chargeCds.Length; i++)
            if (chargeCds[i] > 0) chargeCds[i]--;

        return false;
    }
}

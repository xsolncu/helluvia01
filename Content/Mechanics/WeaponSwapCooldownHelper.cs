#nullable enable
using System;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Контекст текущего игрока для глобального ускорения перезарядки навыков оружия (Weapon Skill CDR).
/// Заполняется в AccessoryCombatModifiersPlayer.PostUpdateEquips() до запуска PostUpdate() оружий
/// и считывается в WeaponSwapCooldownTracker, ComboBranchCooldownController и других контроллерах КД.
/// </summary>
public static class WeaponSkillCdrContext
{
    public const float MaxCdrFraction = 0.60f;

    public static float CurrentCdrFraction { get; internal set; }

    public static float EvaluateTickRate(float cdrFraction)
    {
        float clamped = Math.Clamp(cdrFraction, 0f, MaxCdrFraction);
        return 1f / MathF.Max(1f - MaxCdrFraction, 1f - clamped);
    }

    public static int ConsumeStepTicks(ref float accumulator, float cdrFraction)
    {
        accumulator += EvaluateTickRate(cdrFraction);
        int ticks = (int)accumulator;
        if (ticks > 0)
            accumulator -= ticks;
        return Math.Max(1, ticks);
    }
}

/// <summary>
/// Глобальное правило перезарядки навыков оружия ближнего боя (`helluvia01` v95+):
/// - Все навыки оружия изначально стартуют на ПОЛНОМ КД при входе в мир / взятии оружия в руки;
/// - КД убывает ТОЛЬКО пока игрок держит данное оружие в руках;
/// - Если игрок свапнулся на другое оружие, при возврате обратно все КД навыков (и зарядов) возобновляются заново!
/// - Поддерживает Weapon Skill CDR от аксессуаров через WeaponSkillCdrContext.
/// </summary>
public struct WeaponSwapCooldownTracker
{
    private bool _wasHolding;
    private float _cdrStepAccumulator;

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
        _cdrStepAccumulator = 0f;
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
    /// - Пока оружие в руках (`_wasHolding && isHolding`): тикает все КД вниз с учётом Weapon Skill CDR!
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
                _cdrStepAccumulator = 0f;
                ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            }
            return false;
        }

        if (!_wasHolding)
        {
            _wasHolding = true;
            _cdrStepAccumulator = 0f;
            ApplyFullCooldowns(skillCds, fullSkillCds, chargeCds, fullChargeCd);
            return true;
        }

        int step = WeaponSkillCdrContext.ConsumeStepTicks(ref _cdrStepAccumulator, WeaponSkillCdrContext.CurrentCdrFraction);

        for (int i = 0; i < skillCds.Length; i++)
        {
            if (skillCds[i] > 0)
                skillCds[i] = Math.Max(0, skillCds[i] - step);
        }

        for (int i = 0; i < chargeCds.Length; i++)
        {
            if (chargeCds[i] > 0)
                chargeCds[i] = Math.Max(0, chargeCds[i] - step);
        }

        return false;
    }
}

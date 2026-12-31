#nullable enable
using System;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемый контроллер независимых перезарядок ПКМ-веток, зависящих от текущего шага комбо ЛКМ.
/// Хранит последний выполненный шаг комбо, окно активации ветки и отдельный КД для каждой из N веток
/// с автоматической поддержкой Weapon Skill CDR (WeaponSkillCdrContext).
/// </summary>
public sealed class ComboBranchCooldownController
{
    private readonly int[] _cooldowns;
    private readonly int[] _maxCooldowns;
    private float _cdrStepAccumulator;

    public int LastBranchIndex { get; private set; } = -1;
    public int BranchWindowTicksLeft { get; private set; }
    public int BranchWindowMaxTicks { get; }

    public int BranchCount => _cooldowns.Length;
    public bool HasActiveWindow => LastBranchIndex >= 0 && BranchWindowTicksLeft > 0;
    public float WindowFraction => BranchWindowMaxTicks > 0
        ? Math.Clamp(BranchWindowTicksLeft / (float)BranchWindowMaxTicks, 0f, 1f)
        : 0f;

    public ComboBranchCooldownController(int[] branchMaxCooldownTicks, int branchWindowMaxTicks = 144)
    {
        if (branchMaxCooldownTicks == null || branchMaxCooldownTicks.Length == 0)
            throw new ArgumentException("At least one branch cooldown is required.", nameof(branchMaxCooldownTicks));

        _maxCooldowns = (int[])branchMaxCooldownTicks.Clone();
        _cooldowns = new int[_maxCooldowns.Length];
        BranchWindowMaxTicks = Math.Max(20, branchWindowMaxTicks);
    }

    public int GetCooldownTicks(int branchIndex) =>
        (branchIndex >= 0 && branchIndex < _cooldowns.Length) ? _cooldowns[branchIndex] : 0;

    public int GetMaxCooldownTicks(int branchIndex) =>
        (branchIndex >= 0 && branchIndex < _maxCooldowns.Length) ? _maxCooldowns[branchIndex] : 1;

    public bool IsBranchReady(int branchIndex) =>
        branchIndex >= 0 && branchIndex < _cooldowns.Length && _cooldowns[branchIndex] <= 0;

    public void RegisterComboBranch(int branchIndex)
    {
        if (branchIndex < 0 || branchIndex >= _cooldowns.Length)
            return;
        LastBranchIndex = branchIndex;
        BranchWindowTicksLeft = BranchWindowMaxTicks;
    }

    public bool CanTriggerActiveBranch(out int branchIndex)
    {
        if (HasActiveWindow && IsBranchReady(LastBranchIndex))
        {
            branchIndex = LastBranchIndex;
            return true;
        }
        branchIndex = -1;
        return false;
    }

    public bool TryConsumeActiveBranch(out int branchIndex)
    {
        if (!CanTriggerActiveBranch(out branchIndex))
            return false;

        _cooldowns[branchIndex] = _maxCooldowns[branchIndex];
        LastBranchIndex = -1;
        BranchWindowTicksLeft = 0;
        return true;
    }

    public void Tick()
    {
        int step = WeaponSkillCdrContext.ConsumeStepTicks(ref _cdrStepAccumulator, WeaponSkillCdrContext.CurrentCdrFraction);

        for (int i = 0; i < _cooldowns.Length; i++)
        {
            if (_cooldowns[i] > 0)
                _cooldowns[i] = Math.Max(0, _cooldowns[i] - step);
        }

        if (BranchWindowTicksLeft > 0)
        {
            BranchWindowTicksLeft--;
            if (BranchWindowTicksLeft == 0)
                LastBranchIndex = -1;
        }
    }

    public void Reset()
    {
        Array.Clear(_cooldowns, 0, _cooldowns.Length);
        _cdrStepAccumulator = 0f;
        LastBranchIndex = -1;
        BranchWindowTicksLeft = 0;
    }
}

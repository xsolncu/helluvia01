#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемая система выносливости блокирования щитом для helluvia01:
/// 1) Максимальная выносливость нелинейно растёт от Брони (DEF), Снижения урона (DR) и Max HP;
/// 2) Блок снаряда: снижение урона от 70% (стоя) до 40% (на высокой скорости), расход = % Max HP * (1.0x..1.75x);
/// 3) Блок контакта: снижение урона от 80% (стоя) до 50% (на высокой скорости) с ПОНИЖЕННЫМ коэффициентом расхода стамины (0.55x);
/// 4) Выносливость НЕ восстанавливается, если в руках не это оружие;
/// 5) Пауза перед восстановлением: 3.0с после блока, либо 6.0с..12.0с при свапе в бою (чем меньше выносливости — тем дольше пауза!),
///    а скорость самого регена тем МЕДЛЕННЕЕ, чем быстрее движется игрок!
/// </summary>
public sealed class GuardStaminaPool
{
    public const int RegenDelayTicks = 3 * 60;          // 3.0с задержка после обычного блока
    public const int CombatSwapBasePauseTicks = 6 * 60; // 6.0с базовая пауза при свапе в бою
    public const int CombatSwapMaxExtraTicks = 6 * 60;  // До +6.0с дополнительно при пустой выносливости (итого 6.0с..12.0с)
    public const int GuardBreakLockoutTicks = 210;      // 3.5с Guard Break при обнулении выносливости
    public const float MaxSpeedReference = 12.0f;

    public const float StandingBlockDr = 0.70f;         // Снаряды: 70% DR стоя
    public const float MovingBlockDr = 0.40f;           // Снаряды: 40% DR на высокой скорости
    public const float StandingContactBlockDr = 0.80f;  // Контакт: до 80% DR стоя!
    public const float MovingContactBlockDr = 0.50f;    // Контакт: 50% DR на высокой скорости
    public const float ContactStaminaCostFactor = 0.55f;// Пониженный коэффициент траты стамины при блоке контакта (-45% расхода!)

    public const float StandingCostMult = 1.00f;
    public const float MovingCostMult = 1.75f;
    public const float StandingRegenPerSec = 0.22f;     // 22%/сек стоя
    public const float MovingRegenPerSec = 0.045f;      // 4.5%/сек на высокой скорости

    public float MaxStamina { get; private set; } = 100f;
    public float CurrentStamina { get; private set; } = 100f;
    public int RegenDelayTimer { get; private set; }
    public int GuardBreakTicks { get; private set; }
    public bool IsCombatSwapPaused { get; private set; }

    private bool _initialized;

    public bool IsGuardBroken => GuardBreakTicks > 0;
    public float StaminaFraction => MaxStamina > 0.01f ? Math.Clamp(CurrentStamina / MaxStamina, 0f, 1f) : 0f;

    /// <summary>
    /// Умная EHP-формула максимальной выносливости от Брони, DR и Max HP.
    /// </summary>
    public static float ComputeMaxStamina(Player player)
    {
        float def = MathF.Max(0f, player.statDefense);
        float dr = Math.Clamp(player.endurance, 0f, 0.75f);
        float hp = MathF.Max(100f, player.statLifeMax2);

        float defTerm = 1f + MathF.Pow(def / 85f, 1.25f);
        float drTerm = 1f / (1f - dr);
        float hpTerm = MathF.Pow(hp / 500f, 1.15f);

        return MathF.Max(50f, 50f * defTerm * drTerm * hpTerm);
    }

    public static float GetSpeedRatio(Player player) =>
        Math.Clamp(player.velocity.Length() / MaxSpeedReference, 0f, 1f);

    public static float GetCurrentBlockReduction(Player player) =>
        MathHelper.Lerp(StandingBlockDr, MovingBlockDr, GetSpeedRatio(player));

    public static float GetCurrentContactBlockReduction(Player player) =>
        MathHelper.Lerp(StandingContactBlockDr, MovingContactBlockDr, GetSpeedRatio(player));

    public static float GetCurrentCostMultiplier(Player player) =>
        MathHelper.Lerp(StandingCostMult, MovingCostMult, GetSpeedRatio(player));

    public static float GetCurrentRegenRatePerSec(Player player) =>
        MathHelper.Lerp(StandingRegenPerSec, MovingRegenPerSec, GetSpeedRatio(player));

    public int ComputeCombatSwapPauseTicks()
    {
        float missingFrac = 1f - StaminaFraction;
        return CombatSwapBasePauseTicks + (int)MathF.Round(CombatSwapMaxExtraTicks * missingFrac);
    }

    public void ApplyCombatSwapPause()
    {
        if (CurrentStamina >= MaxStamina - 0.5f && !IsGuardBroken)
            return;

        int pause = ComputeCombatSwapPauseTicks();
        if (pause > RegenDelayTimer)
        {
            RegenDelayTimer = pause;
            IsCombatSwapPaused = true;
        }
    }

    public float ResolveProjectileBlock(Player player, int postDefDrDamage, out bool guardBroken, out float staminaSpent) =>
        ResolveBlockInternal(
            player,
            postDefDrDamage,
            targetDr: GetCurrentBlockReduction(player),
            costFactor: 1.0f,
            out guardBroken,
            out staminaSpent
        );

    public float ResolveContactBlock(Player player, int postDefDrDamage, out bool guardBroken, out float staminaSpent) =>
        ResolveBlockInternal(
            player,
            postDefDrDamage,
            targetDr: GetCurrentContactBlockReduction(player),
            costFactor: ContactStaminaCostFactor,
            out guardBroken,
            out staminaSpent
        );

    private float ResolveBlockInternal(
        Player player,
        int postDefDrDamage,
        float targetDr,
        float costFactor,
        out bool guardBroken,
        out float staminaSpent)
    {
        guardBroken = false;
        staminaSpent = 0f;

        if (IsGuardBroken || CurrentStamina <= 0.01f)
            return 0f;

        float maxHp = MathF.Max(100f, player.statLifeMax2);
        float hitHpPct = (MathF.Max(1f, postDefDrDamage) / maxHp) * 100f;
        float cost = hitHpPct * GetCurrentCostMultiplier(player) * costFactor;

        if (RegenDelayTimer < RegenDelayTicks)
        {
            RegenDelayTimer = RegenDelayTicks;
            IsCombatSwapPaused = false;
        }

        if (CurrentStamina >= cost)
        {
            CurrentStamina -= cost;
            staminaSpent = cost;
            if (CurrentStamina <= 0.5f)
            {
                CurrentStamina = 0f;
                GuardBreakTicks = GuardBreakLockoutTicks;
                guardBroken = true;
            }
            return targetDr;
        }

        float coveredRatio = Math.Clamp(CurrentStamina / MathF.Max(0.01f, cost), 0f, 1f);
        staminaSpent = CurrentStamina;
        CurrentStamina = 0f;
        GuardBreakTicks = GuardBreakLockoutTicks;
        guardBroken = true;
        return targetDr * coveredRatio;
    }

    public void RestoreFraction(float fraction)
    {
        if (IsGuardBroken)
            return;
        CurrentStamina = MathF.Min(MaxStamina, CurrentStamina + MaxStamina * Math.Clamp(fraction, 0f, 1f));
    }

    public void Update(Player player, bool isHoldingWeapon, bool isActivelyBlocking)
    {
        float newMax = ComputeMaxStamina(player);
        if (!_initialized)
        {
            _initialized = true;
            MaxStamina = newMax;
            CurrentStamina = newMax;
        }
        else if (MathF.Abs(newMax - MaxStamina) > 0.5f)
        {
            float ratio = StaminaFraction;
            MaxStamina = newMax;
            CurrentStamina = Math.Clamp(ratio * MaxStamina, 0f, MaxStamina);
        }

        if (!isHoldingWeapon)
            return;

        if (GuardBreakTicks > 0)
        {
            GuardBreakTicks--;
            if (GuardBreakTicks == 0)
                CurrentStamina = MathF.Max(CurrentStamina, MaxStamina * 0.25f);
            return;
        }

        if (isActivelyBlocking)
            return;

        if (RegenDelayTimer > 0)
        {
            RegenDelayTimer--;
            if (RegenDelayTimer == 0)
                IsCombatSwapPaused = false;
            return;
        }

        if (CurrentStamina < MaxStamina)
        {
            float regenPerTick = (MaxStamina * GetCurrentRegenRatePerSec(player)) / 60f;
            CurrentStamina = MathF.Min(MaxStamina, CurrentStamina + regenPerTick);
        }
    }

    public void Reset(Player player)
    {
        MaxStamina = ComputeMaxStamina(player);
        CurrentStamina = MaxStamina;
        RegenDelayTimer = 0;
        GuardBreakTicks = 0;
        IsCombatSwapPaused = false;
        _initialized = true;
    }
}

#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Обрабатывает активные и декоративные (vanity) 5 флаконов пояса Witchblood (все 11 типов эликсиров).
/// Защищено от стакания двух поясов.
/// </summary>
public sealed class WitchbloodPlayer : ModPlayer
{
    public bool HasEquippedBelt { get; private set; }
    public WitchbloodRoll EquippedRoll { get; private set; }

    public bool HasVisibleBelt { get; private set; }
    public WitchbloodRoll VisibleRoll { get; private set; }

    public override void ResetEffects()
    {
        HasEquippedBelt = false;
        HasVisibleBelt = false;
    }

    public override void UpdateDead() => ResetEffects();

    public void EquipBelt(WitchbloodRoll roll, bool showVisual)
    {
        if (showVisual)
            ShowBelt(roll);

        if (HasEquippedBelt)
            return;

        HasEquippedBelt = true;
        EquippedRoll = roll;

        var combat = Player.GetModPlayer<AccessoryCombatModifiersPlayer>();

        // 0. Quicksilver Draught (+3.2% Attack Speed)
        roll.EvaluateStats(WitchbloodVialKind.QuicksilverDraught, out float atkSpdPct, out _, out _);
        if (atkSpdPct > 0f)
            Player.GetAttackSpeed(DamageClass.Generic) += atkSpdPct / 100f;

        // 1. Sanguine Ichor (+3% Damage)
        roll.EvaluateStats(WitchbloodVialKind.SanguineIchor, out float dmgPct, out _, out _);
        if (dmgPct > 0f)
            Player.GetDamage(DamageClass.Generic) += dmgPct / 100f;

        // 2. Basalt Tincture (+2% DR, +4 Defense)
        roll.EvaluateStats(WitchbloodVialKind.BasaltTincture, out float drPct, out float defFlat, out _);
        if (drPct > 0f)
            Player.endurance += drPct / 100f;
        if (defFlat > 0f)
            Player.statDefense += (int)MathF.Round(defFlat);

        // 3. Zephyr Distillate (+5.5% Move Speed & Acceleration/Friction)
        roll.EvaluateStats(WitchbloodVialKind.ZephyrDistillate, out float movePct, out _, out _);
        if (movePct > 0f)
        {
            float moveFrac = movePct / 100f;
            Player.moveSpeed += moveFrac;
            combat.MaxRunSpeedBonus += moveFrac;
            combat.MovementHandlingBonus += moveFrac;
        }

        // 4. Oculus Elixir (+5% Crit Chance)
        roll.EvaluateStats(WitchbloodVialKind.OculusElixir, out float critChancePct, out _, out _);
        if (critChancePct > 0f)
            Player.GetCritChance(DamageClass.Generic) += critChancePct;

        // 5. Venomous Vitae (+3.5% Crit Damage)
        roll.EvaluateStats(WitchbloodVialKind.VenomousVitae, out float critDmgPct, out _, out _);
        if (critDmgPct > 0f)
            combat.CritDamageBonus += critDmgPct / 100f;

        // 6. Panacea Nectar (+3.2% Potion Efficiency, -2.5% Potion CD)
        roll.EvaluateStats(WitchbloodVialKind.PanaceaNectar, out float potEffPct, out float potCdPct, out _);
        if (potEffPct > 0f)
            combat.PotionEfficiencyBonus += potEffPct / 100f;
        if (potCdPct > 0f)
            combat.PotionCooldownReduction += potCdPct / 100f;

        // 7. Aether Philter (+30 Max Mana, +6% Mana Regen, -5% Mana Regen Delay)
        roll.EvaluateStats(WitchbloodVialKind.AetherPhilter, out float manaFlat, out float manaRegenPct, out float manaDelayPct);
        if (manaFlat > 0f)
            Player.statManaMax2 += (int)MathF.Round(manaFlat);
        if (manaRegenPct > 0f)
            combat.ManaRegenMultiplierBonus += manaRegenPct / 100f;
        if (manaDelayPct > 0f)
            combat.ManaRegenDelayReduction += manaDelayPct / 100f;

        // 8. Heartblood Tonic (+2.5% Max Health, +1 HP/s Regen)
        roll.EvaluateStats(WitchbloodVialKind.HeartbloodTonic, out float maxHpPct, out float hpRegenSec, out _);
        if (maxHpPct > 0f)
            combat.MaxLifePercentBonus += maxHpPct / 100f;
        if (hpRegenSec > 0f)
            combat.LifeRegenPerSecondBonus += hpRegenSec;

        // 9. Voidreach Essence (+3% Attack Range, +4% Projectile Speed, +3.5% Projectile Size)
        roll.EvaluateStats(WitchbloodVialKind.VoidreachEssence, out float rangePct, out float projSpdPct, out float projSizePct);
        if (rangePct > 0f)
            combat.AttackRangeBonus += rangePct / 100f;
        if (projSpdPct > 0f)
            combat.ProjectileSpeedBonus += projSpdPct / 100f;
        if (projSizePct > 0f)
            combat.ProjectileSizeBonus += projSizePct / 100f;

        // 10. Chronos Extract (+2.7% Weapon Skill CDR)
        roll.EvaluateStats(WitchbloodVialKind.ChronosExtract, out float skillCdrPct, out _, out _);
        if (skillCdrPct > 0f)
            combat.WeaponSkillCdrBonus += skillCdrPct / 100f;
    }

    public void ShowBelt(WitchbloodRoll roll)
    {
        HasVisibleBelt = true;
        VisibleRoll = roll;
    }

    public string FormatCompactSummary()
    {
        if (!HasEquippedBelt)
            return "Not Equipped";

        WitchbloodVialKind dom = EquippedRoll.GetDominantVial(out int maxCnt);
        WitchbloodVialSpec spec = WitchbloodCatalog.Get(dom);
        if (maxCnt >= 2)
            return $"{maxCnt}× {spec.DisplayName} (+{WitchbloodRoll.EvaluateResonanceBonusPercent(maxCnt)}% eff)";

        return "5 Mixed Vials";
    }
}

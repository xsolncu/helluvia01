#nullable enable
using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Единый переиспользуемый слой боевых и утилити-модификаторов для аксессуаров helluvia01:
/// - CritDamageBonus (+% к крит-множителю);
/// - MaxRunSpeedBonus / MovementHandlingBonus (+% к скорости, ускорению и отзывчивости);
/// - PotionEfficiencyBonus / PotionCooldownReduction (+% к силе зелий и -% к их КД);
/// - ManaRegenMultiplierBonus (+% к регенерации маны);
/// - MaxLifePercentBonus / LifeRegenPerSecondBonus (+% к макс. HP и +HP/с);
/// - AttackRangeBonus / ProjectileSpeedBonus / ProjectileSizeBonus;
/// - WeaponSkillCdrBonus (+% CDR к навыкам и зарядам оружия, автоматически прокидывается в
///   WeaponSwapCooldownTracker, ComboBranchCooldownController и ItemChargePlayer).
/// </summary>
public sealed class AccessoryCombatModifiersPlayer : ModPlayer
{
    public float CritDamageBonus;
    public float MaxRunSpeedBonus;
    public float MovementHandlingBonus;
    public float PotionEfficiencyBonus;
    public float PotionCooldownReduction;
    public float ManaRegenMultiplierBonus;
    public float ManaRegenDelayReduction;
    public float MaxLifePercentBonus;
    public float LifeRegenPerSecondBonus;
    public float AttackRangeBonus;
    public float ProjectileSpeedBonus;
    public float ProjectileSizeBonus;
    public float WeaponSkillCdrBonus;

    private float _cachedWeaponSkillCdr;
    private float _manaRegenAccumulator;
    private float _manaDelayCdrAccumulator;

    /// <summary>Кэшированное значение Weapon Skill CDR (доступно даже в ResetEffects других ModPlayer).</summary>
    public float EffectiveWeaponSkillCdr => Math.Clamp(MathF.Max(WeaponSkillCdrBonus, _cachedWeaponSkillCdr), 0f, WeaponSkillCdrContext.MaxCdrFraction);

    public float AttackRangeMultiplier => 1f + Math.Clamp(AttackRangeBonus, 0f, 1.5f);

    public override void ResetEffects()
    {
        CritDamageBonus = 0f;
        MaxRunSpeedBonus = 0f;
        MovementHandlingBonus = 0f;
        PotionEfficiencyBonus = 0f;
        PotionCooldownReduction = 0f;
        ManaRegenMultiplierBonus = 0f;
        ManaRegenDelayReduction = 0f;
        MaxLifePercentBonus = 0f;
        LifeRegenPerSecondBonus = 0f;
        AttackRangeBonus = 0f;
        ProjectileSpeedBonus = 0f;
        ProjectileSizeBonus = 0f;
        WeaponSkillCdrBonus = 0f;
        WeaponSkillCdrContext.CurrentCdrFraction = 0f;
    }

    public override void UpdateDead()
    {
        ResetEffects();
        _cachedWeaponSkillCdr = 0f;
        _manaRegenAccumulator = 0f;
        _manaDelayCdrAccumulator = 0f;
    }

    public override void PostUpdateEquips()
    {
        _cachedWeaponSkillCdr = Math.Clamp(WeaponSkillCdrBonus, 0f, WeaponSkillCdrContext.MaxCdrFraction);
        WeaponSkillCdrContext.CurrentCdrFraction = _cachedWeaponSkillCdr;

        if (MaxLifePercentBonus > 0f && Player.statLifeMax2 > 100)
        {
            int bonusHp = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * Math.Clamp(MaxLifePercentBonus, 0f, 2.0f)));
            Player.statLifeMax2 += bonusHp;
        }

        if (PotionCooldownReduction > 0f)
        {
            float cdMult = 1f - Math.Clamp(PotionCooldownReduction, 0f, 0.60f);
            Player.potionDelayTime = Math.Max(60, (int)MathF.Round(Player.potionDelayTime * cdMult));
            Player.restorationDelayTime = Math.Max(60, (int)MathF.Round(Player.restorationDelayTime * cdMult));
        }

        // Задержка восстановления маны ускоряется точно по ManaRegenDelayReduction в PostUpdate().

        if (AttackRangeBonus > 0f)
            Player.whipRangeMultiplier += Math.Clamp(AttackRangeBonus, 0f, 1.5f);
    }

    public override void UpdateLifeRegen()
    {
        if (LifeRegenPerSecondBonus > 0f)
            Player.lifeRegen += (int)MathF.Round(LifeRegenPerSecondBonus * 2f);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (MovementHandlingBonus > 0f)
        {
            float mult = 1f + Math.Clamp(MovementHandlingBonus, 0f, 3.0f);
            Player.runAcceleration *= mult;
            Player.runSlowdown *= mult;
        }

        if (MaxRunSpeedBonus > 0f)
        {
            float speedMult = 1f + Math.Clamp(MaxRunSpeedBonus, 0f, 2.0f);
            Player.maxRunSpeed *= speedMult;
        }
    }

    public override void PostUpdate()
    {
        // Точное процентное ускорение регенерации маны (работает поверх итогового Player.manaRegen)
        if (ManaRegenMultiplierBonus > 0f && Player.manaRegen > 0 && Player.statMana < Player.statManaMax2)
        {
            _manaRegenAccumulator += Player.manaRegen * Math.Clamp(ManaRegenMultiplierBonus, 0f, 2.5f);
            int extra = (int)_manaRegenAccumulator;
            if (extra > 0)
            {
                _manaRegenAccumulator -= extra;
                Player.manaRegenCount += extra;
            }
        }
        else
        {
            _manaRegenAccumulator = 0f;
        }

        // Точное процентное снижение задержки перед восстановлением маны (-% mana regen delay)
        if (ManaRegenDelayReduction > 0f && Player.manaRegenDelay > 0)
        {
            float red = Math.Clamp(ManaRegenDelayReduction, 0f, 0.75f);
            float extraRate = (1f / (1f - red)) - 1f;
            _manaDelayCdrAccumulator += extraRate;
            int extraTicks = (int)_manaDelayCdrAccumulator;
            if (extraTicks > 0)
            {
                _manaDelayCdrAccumulator -= extraTicks;
                Player.manaRegenDelay = Math.Max(0, Player.manaRegenDelay - extraTicks);
            }
        }
        else
        {
            _manaDelayCdrAccumulator = 0f;
        }
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (PotionEfficiencyBonus <= 0f || item.IsAir || !item.potion || item.healLife <= 0 || healValue <= 0)
            return;

        int bonus = Math.Max(1, (int)MathF.Round(item.healLife * PotionEfficiencyBonus));
        healValue = (int)Math.Min(int.MaxValue, (long)healValue + bonus);
    }

    public override void GetHealMana(Item item, bool quickHeal, ref int healValue)
    {
        if (PotionEfficiencyBonus <= 0f || item.IsAir || item.healMana <= 0 || healValue <= 0)
            return;

        int bonus = Math.Max(1, (int)MathF.Round(item.healMana * PotionEfficiencyBonus));
        healValue = (int)Math.Min(int.MaxValue, (long)healValue + bonus);
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (CritDamageBonus != 0f)
            modifiers.CritDamage += CritDamageBonus;
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (CritDamageBonus != 0f)
            modifiers.CritDamage += CritDamageBonus;
    }
}

/// <summary>Применяет AttackRangeBonus к размаху обычных melee-предметов.</summary>
public sealed class AccessoryAttackScalingGlobalItem : GlobalItem
{
    public override void ModifyItemScale(Item item, Player player, ref float scale)
    {
        if (item.damage <= 0 || player == null || !player.active)
            return;

        var acc = player.GetModPlayer<AccessoryCombatModifiersPlayer>();
        if (acc.AttackRangeBonus > 0f)
            scale *= acc.AttackRangeMultiplier;
    }
}

/// <summary>Применяет ProjectileSpeedBonus и ProjectileSizeBonus к дружественным летящим снарядам.</summary>
public sealed class AccessoryAttackScalingGlobalProjectile : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!projectile.friendly || projectile.hostile || projectile.damage <= 0)
            return;

        if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active)
            return;

        if (projectile.minion || projectile.sentry || projectile.IsMinionOrSentryRelated || projectile.bobber)
            return;

        if (projectile.aiStyle is ProjAIStyleID.Hook or ProjAIStyleID.HeldProjectile or ProjAIStyleID.Spear or ProjAIStyleID.Whip)
            return;

        if (projectile.ModProjectile != null && !projectile.ModProjectile.ShouldUpdatePosition())
            return;

        var acc = owner.GetModPlayer<AccessoryCombatModifiersPlayer>();

        if (acc.ProjectileSpeedBonus > 0f && projectile.velocity.LengthSquared() > 2.25f)
            projectile.velocity *= 1f + Math.Clamp(acc.ProjectileSpeedBonus, 0f, 1.5f);

        if (acc.ProjectileSizeBonus > 0f)
        {
            float sizeMult = 1f + Math.Clamp(acc.ProjectileSizeBonus, 0f, 1.25f);
            projectile.scale *= sizeMult;
            int newW = Math.Max(2, (int)MathF.Round(projectile.width * sizeMult));
            int newH = Math.Max(2, (int)MathF.Round(projectile.height * sizeMult));
            projectile.Resize(newW, newH);
        }
    }
}

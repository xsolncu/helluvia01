#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class LonginusPlayer : ModPlayer
{
    public const int ThrowCooldownMaxTicks = 7 * 60; // 7 секунд
    private const int Stage3OverchargeMaxTicks = 150;  // 2.5 секунды до разрыва

    public int ThrowCooldownTicks;
    public bool IsThrowOnCooldown => ThrowCooldownTicks > 0;

    private int _currentChargeStage;
    private int _latchedChargeStage;
    private int _currentWeaponDamage;
    private int _latchedWeaponDamage;
    private int _stage3HoldTicks;
    private bool _destabilizationLocked;

    public int ActiveChargeStage => _latchedChargeStage > 0 ? _latchedChargeStage : _currentChargeStage;

    public override void OnEnterWorld()
    {
        ThrowCooldownTicks = 0;
        ClearChargeState();
    }

    public override void ResetEffects()
    {
        if (ThrowCooldownTicks > 0)
            ThrowCooldownTicks--;

        _latchedChargeStage = _currentChargeStage;
        _latchedWeaponDamage = _currentWeaponDamage;

        _currentChargeStage = 0;
        _currentWeaponDamage = 0;

        if (_latchedChargeStage <= 0)
        {
            _stage3HoldTicks = 0;
            _destabilizationLocked = false;
        }
        else if (_latchedChargeStage < 3)
        {
            _stage3HoldTicks = 0;
        }
    }

    public void UpdateChargingState(int stage, int weaponDamage)
    {
        if (_destabilizationLocked)
            return;

        _currentChargeStage = stage;
        _latchedChargeStage = stage;
        _currentWeaponDamage = weaponDamage;
        _latchedWeaponDamage = weaponDamage;

        if (stage >= 3)
        {
            _stage3HoldTicks++;

            // Каждые 15 тиков (4 раза в секунду) бьёт игрока электричеством (~36% макс. ХП/сек)
            if (_stage3HoldTicks % 15 == 0)
            {
                int tickBurn = Math.Max(45, (int)(Player.statLifeMax2 * 0.09f));
                if (Player.statLife <= tickBurn)
                {
                    TriggerDestabilization(isOverchargeRupture: true);
                    return;
                }

                Player.statLife -= tickBurn;
                CombatText.NewText(Player.Hitbox, new Color(255, 45, 70), tickBurn, dramatic: true);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.45f, Volume = 0.65f }, Player.Center);
                    ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, Player.Center, count: 10, minSpeed: 4f, maxSpeed: 11f);
                }
            }

            if (_stage3HoldTicks >= Stage3OverchargeMaxTicks)
                TriggerDestabilization(isOverchargeRupture: true);
        }
        else
        {
            _stage3HoldTicks = 0;
        }
    }

    public void StartThrowCooldown()
    {
        ClearChargeState();
        ThrowCooldownTicks = ThrowCooldownMaxTicks;
    }

    public void ClearChargeState()
    {
        _currentChargeStage = 0;
        _latchedChargeStage = 0;
        _currentWeaponDamage = 0;
        _latchedWeaponDamage = 0;
        _stage3HoldTicks = 0;
    }

    public override void PostUpdateEquips()
    {
        if (_latchedChargeStage == 3)
            Player.endurance += 0.50f;
    }
    public override void PostUpdate()
    {
        if (Main.dedServ || Main.myPlayer != Player.whoAmI || _latchedChargeStage <= 0)
            return;

        if (_latchedChargeStage == 2)
        {
            ScreenPostProcessSystem.RequestBlindspot(0.24f);
        }
        else if (_latchedChargeStage >= 3)
        {
            float dangerRatio = MathHelper.Clamp(_stage3HoldTicks / (float)Stage3OverchargeMaxTicks, 0f, 1f);
            ScreenPostProcessSystem.RequestBlindspot(0.38f + 0.34f * dangerRatio);
        }
    }
    public override void PostUpdateRunSpeeds()
    {
        if (_latchedChargeStage == 2)
        {
            Player.moveSpeed *= 0.55f;
            Player.maxRunSpeed *= 0.55f;
            Player.accRunSpeed *= 0.55f;
        }
        else if (_latchedChargeStage == 3)
        {
            Player.moveSpeed *= 0.25f;
            Player.maxRunSpeed *= 0.25f;
            Player.accRunSpeed *= 0.25f;
            Player.runSlowdown *= 2.2f;
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!_destabilizationLocked && ActiveChargeStage > 0)
            TriggerDestabilization(isOverchargeRupture: false);
    }

    public void TriggerDestabilization(bool isOverchargeRupture)
    {
        if (_destabilizationLocked)
            return;

        _destabilizationLocked = true;

        int stage = Math.Max(1, ActiveChargeStage);
        int baseWeaponDamage = Math.Max(120, Math.Max(_latchedWeaponDamage, _currentWeaponDamage));

        StartThrowCooldown();

        int holdoutType = ModContent.ProjectileType<LonginusSpearHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == holdoutType)
                p.Kill();
        }

        if (!Main.dedServ && Main.myPlayer == Player.whoAmI)
        {
            ScreenPostProcessSystem.TriggerImpactFrame(Player.Center, ticks: 4, withDesaturate: true);
            ScreenPostProcessSystem.TriggerFisheye(Player.Center, strength: 1.15f, radius: 1.05f, decay: 0.055f);

            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, Player.Center, count: 44, minSpeed: 8f, maxSpeed: 26f, minScale: 1.0f, maxScale: 1.6f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, Player.Center, count: 14, minSpeed: 4f, maxSpeed: 14f, minScale: 1.0f, maxScale: 1.6f);
            ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, Player.Center, count: 22, minSpeed: 5f, maxSpeed: 16f);

            if (Player.whoAmI == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Player.Center, Main.rand.NextVector2Unit(), 32f, 18f, 24, 2000f
                ));
            }
        }

        if (Player.whoAmI == Main.myPlayer)
        {
            int explosionStage = isOverchargeRupture ? 3 : Math.Max(2, stage);
            Projectile.NewProjectile(
                Player.GetSource_Misc("LonginusDestabilization"),
                Player.Center,
                Vector2.Zero,
                ModContent.ProjectileType<LonginusCataclysmExplosion>(),
                baseWeaponDamage * 2,
                8f,
                Player.whoAmI,
                ai0: explosionStage,
                ai1: 1f // Мгновенная детонация без 12-тиковой задержки имплозии
            );
        }

        int selfDamage = isOverchargeRupture
            ? Math.Max(650, (int)(Player.statLifeMax2 * 1.15f))
            : Math.Max(260, (int)(Player.statLifeMax2 * (0.42f + stage * 0.14f)));

        string reasonText = isOverchargeRupture
            ? $"{Player.name} was torn apart by Longinus' overcharge."
            : $"{Player.name} failed to contain the unstable Spear of Longinus.";

        if (isOverchargeRupture || Player.statLife <= selfDamage)
        {
            Player.KillMe(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(reasonText)),
                selfDamage,
                hitDirection: 0
            );
        }
        else
        {
            Player.statLife -= selfDamage;
            CombatText.NewText(Player.Hitbox, new Color(255, 30, 55), selfDamage, dramatic: true);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.PlayerHit, Player.Center);
        }
    }
}
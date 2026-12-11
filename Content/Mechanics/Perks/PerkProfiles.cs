#nullable enable

namespace helluvia01.Content.Mechanics.Perks
{
    /// <summary>
    /// Настраиваемые параметры Diabolical-пакта (хаос мира и раздувание областей поражения).
    /// </summary>
    public sealed record DiabolicalChaosProfile(
        float PlayerWeaponScaleMultiplier = 1.75f,
        float PlayerProjectileScaleMultiplier = 1.75f,
        float SpawnRateMultiplier = 4.0f,
        int MaxSpawnsCap = 68,
        bool DisableSpawnBoostDuringBoss = true,
        float HostileAreaScaleMultiplier = 2.0f,
        float HostileRegularProjectileScaleMultiplier = 1.45f,
        bool ExtraHostileProjectile = true,
        float ExtraProjectileSpreadRadians = 0.21f
    );
    public sealed record DiabolicalMirrorProfile(
        float FriendlyReflectionDamageMult,
        float FriendlyHomingStrength,
        float BossAndAffixBonusDamageMult,
        bool MirrorHostileProjectiles,
        float HostileMirrorDamageMult,
        float WarpStrengthPerHit,
        float HostileMirrorChance,
        float FriendlyVelocityMult);

    /// <summary>
    /// Настраиваемые параметры Angelic-пакта (предсмертный стазис и скилл-чек).
    /// </summary>
    public sealed record AngelicLastChanceProfile(
        int RestoreHealth = 100,
        int PostReviveImmuneTicks = 60,
        int CooldownTicks = 18000,
        float ZoneArcDegrees = 28f,
        float WheelDurationSeconds = 1.65f,
        float NeedleBaseSpeed = 0.068f,
        float NeedleMaxSpeed = 0.115f,
        int InputGraceTicks = 10
    );
}
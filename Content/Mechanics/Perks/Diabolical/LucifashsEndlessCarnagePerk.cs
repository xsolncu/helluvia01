#nullable enable
using System.Collections.Generic;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class LucifashsEndlessCarnagePerk : PerkDefinition
    {
        public static readonly DiabolicalChaosProfile Profile = new(
            PlayerWeaponScaleMultiplier: 2.25f,
            PlayerProjectileScaleMultiplier: 2.25f,
            SpawnRateMultiplier: 4.0f,
            MaxSpawnsCap: 68,
            DisableSpawnBoostDuringBoss: true,
            HostileAreaScaleMultiplier: 2.5f,
            HostileRegularProjectileScaleMultiplier: 1.45f,
            ExtraHostileProjectile: true,
            ExtraProjectileSpreadRadians: 0.21f
        );

        public override string DisplayName => "Lucifash's Endless Carnage";
        public override PerkRarity Rarity => PerkRarity.Diabolical;
        public override string FlavorQuote => "\"SLAUGHTER\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Increases weapon swing size and projectile area by 75%",
            "Greatly extends whip reach"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Quadruples non-boss enemy spawn rates across the world",
            "Enemy area attacks double in size and regular projectiles grow by 45%",
            "Enemies fire an additional angled projectile"
        };

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            player.GetModPlayer<PerkPlayer>().ActiveDiabolicalProfile = Profile;
            player.whipRangeMultiplier += Profile.PlayerWeaponScaleMultiplier - 1f;
        }
    }
}
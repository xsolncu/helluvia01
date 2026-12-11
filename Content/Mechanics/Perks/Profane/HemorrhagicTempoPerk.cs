#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class HemorrhagicTempoPerk : PerkDefinition
    {
        // === TUNING PARAMETERS ===
        public const float MaxTempo = 100f;
        public const float TempoGainOnHit = 6.5f;
        public const float TempoGainOnKill = 18f;
        public const float TempoDecayPerSecond = 14f;

        public const float MaxAttackSpeedBonus = 0.24f;
        public const float MaxMoveSpeedBonus = 0.33f;
        public const int MaxCritBonus = 20;

        public const float RuptureThreshold = 70f;
        public const int HitsPerRupture = 4;
        public const float RuptureDamageRatio = 0.70f;
        public const float RuptureRadiusPx = 280f;
        public const int HealPerRuptureTarget = 3;
        public const int MaxHealPerRupture = 8;

        public const float LifeDrainPerSecond = 5.5f;
        public const float MinDrainHpRatio = 0.25f;
        // =========================

        public override string DisplayName => "Hemorrhagic Tempo";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Dealing damage builds Blood Tempo (up to 100%), granting up to +24% attack speed, +28% move speed, and +20% crit",
            "Above 70% Tempo, every 4th strike triggers an Arterial Rupture (280 px burst for 70% damage)",
            "Arterial Ruptures siphon 3 HP per enemy struck (up to 9 HP per burst)"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Active Blood Tempo drains 4 HP/sec down to 15% max life—you must keep striking to survive",
            "High Tempo floods your vision with a pulsing arterial haze and heartbeat lens distortion"
        };

        public override string FlavorQuote => "\"Your veins are merely a metronome; spill enough, and the song never stops.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 38 != 0)
                return;

            ScreenPostProcessSystem.TriggerEdgeDepth(player.MountedCenter, strength: 0.22f, radius: 1.30f, decay: 0.16f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                color: new(190, 12, 36),
                peakAlpha: 0.22f,
                fadeInTicks: 2,
                fadeOutTicks: 18,
                worldCenter: player.MountedCenter
            );
        }
    }
}
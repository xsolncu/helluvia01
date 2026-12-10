#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class SavingGracePerk : PerkDefinition
    {
        public static readonly AngelicLastChanceProfile Profile = new(
            RestoreHealth: 100,
            PostReviveImmuneTicks: 60,   // 1 секунда неуязвимости
            CooldownTicks: 45,        // 5 минут (300 * 60)
            ZoneArcDegrees: 28f,
            WheelDurationSeconds: 1.65f,
            NeedleBaseSpeed: 0.068f,
            NeedleMaxSpeed: 0.115f,
            InputGraceTicks: 10
        );

        public override string DisplayName => "Saving Grace";
        public override PerkRarity Rarity => PerkRarity.Angelic;
        public override string FlavorQuote => "\"Even at the threshold of ash, grace demands a steady hand.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Lethal damage suspends you in stasis and triggers a celestial skill check",
            "Succeeding restores 100 HP and grants 1s of invulnerability (5m cooldown)"
        };

        public override bool PreKill(
            Player player,
            PerkPlayer perkPlayer,
            double damage,
            int hitDirection,
            bool pvp,
            ref bool playSound,
            ref bool genGore,
            ref PlayerDeathReason damageSource,
            int stacks)
        {
            if (stacks <= 0 || perkPlayer.LastChanceWheel.IsActive || perkPlayer.LastChanceCooldownTicks > 0)
                return true;

            player.statLife = 1;
            perkPlayer.LastChanceCooldownMaxTicks = Profile.CooldownTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.95f, Pitch = -0.35f }, player.Center);
                SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.85f, Pitch = 0.35f }, player.Center);
            }

            perkPlayer.LastChanceWheel.Start(
                zoneArcDegrees: Profile.ZoneArcDegrees,
                durationSeconds: Profile.WheelDurationSeconds,
                baseAngularSpeed: Profile.NeedleBaseSpeed,
                maxAngularSpeed: Profile.NeedleMaxSpeed,
                inputGraceTicks: Profile.InputGraceTicks,
                onComplete: success => ResolveLastChance(player, perkPlayer, success)
            );

            return false;
        }

        private static void ResolveLastChance(Player player, PerkPlayer perkPlayer, bool success)
        {
            if (success)
            {
                int heal = Math.Min(player.statLifeMax2, Profile.RestoreHealth);
                player.statLife = Math.Max(1, heal);
                player.HealEffect(heal);
                player.immune = true;
                player.immuneTime = Profile.PostReviveImmuneTicks;

                player.ClearBuff(BuffID.OnFire);
                player.ClearBuff(BuffID.OnFire3);
                player.ClearBuff(BuffID.CursedInferno);
                player.ClearBuff(BuffID.ShadowFlame);
                player.ClearBuff(BuffID.Frostburn);
                player.ClearBuff(BuffID.Frostburn2);
                player.ClearBuff(BuffID.Poisoned);
                player.ClearBuff(BuffID.Venom);
                player.ClearBuff(BuffID.Bleeding);

                perkPlayer.LastChanceCooldownTicks = Profile.CooldownTicks;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item4 with { Volume = 1.15f, Pitch = 0.2f }, player.Center);
                    SoundEngine.PlaySound(SoundID.Item25 with { Volume = 1.0f, Pitch = 0.5f }, player.Center);
                    ScreenPostProcessSystem.TriggerImpactFrame(player.MountedCenter, ticks: 4, withDesaturate: false);
                    ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.4f, radius: 0.9f, decay: 0.12f);
                }
            }
            else
            {
                perkPlayer.LastChanceCooldownTicks = Profile.CooldownTicks;
                player.immune = false;
                player.immuneTime = 0;
                player.KillMe(PlayerDeathReason.ByCustomReason($"{player.name} failed the celestial reprieve."), 9999, 0);
            }
        }
    }
}
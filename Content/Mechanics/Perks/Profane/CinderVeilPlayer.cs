#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class CinderVeilPlayer : ModPlayer
    {
        private int _empowerTicks;
        private int _ashShroudTicks;
        private int _explosionCooldown;
        private bool _wasDashing;

        private int Stacks => Player.TryGetModPlayer(out PerkPlayer pp)
            ? pp.GetStacks(nameof(CinderVeilStepPerk))
            : 0;

        private bool IsActivelyDashing => Player.dashDelay < 0 || Player.eocDash > 0;

        public override void ResetEffects()
        {
            if (_empowerTicks > 0) _empowerTicks--;
            if (_ashShroudTicks > 0) _ashShroudTicks--;
            if (_explosionCooldown > 0) _explosionCooldown--;
        }

        public override void PostUpdateEquips()
        {
            int stacks = Stacks;
            if (stacks <= 0)
            {
                _wasDashing = false;
                return;
            }

            float dashSpeedMult = stacks >= 2
                ? 1f + CinderVeilStepPerk.DashSpeedBonusRank2
                : 1f + CinderVeilStepPerk.DashSpeedBonusRank1;

            bool dashingNow = IsActivelyDashing;

            if (dashingNow && !_wasDashing)
            {
                Player.velocity.X *= dashSpeedMult;
                _empowerTicks = CinderVeilStepPerk.EmpowerDurationTicks;
                _ashShroudTicks = CinderVeilStepPerk.AshShroudDurationTicks;

                if (!Main.dedServ && Main.myPlayer == Player.whoAmI)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.65f }, Player.Center);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(
                        color: new Color(255, 95, 35),
                        peakAlpha: 0.15f,
                        fadeInTicks: 2,
                        fadeOutTicks: 14,
                        worldCenter: Player.Center
                    );
                }
            }

            if (dashingNow)
            {
                Player.endurance += CinderVeilStepPerk.DashDamageReduction;
                SpawnDashCinderAndSmoke(stacks);
            }

            if (_empowerTicks > 0)
            {
                float dmgBonus = stacks >= 2
                    ? CinderVeilStepPerk.EmpowerDamageRank2
                    : CinderVeilStepPerk.EmpowerDamageRank1;
                Player.GetDamage(DamageClass.Generic) += dmgBonus;
            }

            if (_ashShroudTicks > 0)
            {
                float defPenalty = stacks >= 2
                    ? CinderVeilStepPerk.DefensePenaltyRank2
                    : CinderVeilStepPerk.DefensePenaltyRank1;
                Player.statDefense *= (1f - defPenalty);
            }

            _wasDashing = dashingNow;
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
            => TryTriggerBrimstoneBurst(target, damageDone);

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (proj.owner == Player.whoAmI && proj.type != ModContent.ProjectileType<CinderVeilBurstProj>())
                TryTriggerBrimstoneBurst(target, damageDone);
        }

        private void TryTriggerBrimstoneBurst(NPC target, int damageDone)
        {
            int stacks = Stacks;
            if (stacks <= 0 || _empowerTicks <= 0 || _explosionCooldown > 0)
                return;

            _explosionCooldown = stacks >= 2 ? 14 : 20;
            _ashShroudTicks = Math.Max(_ashShroudTicks, 240);

            int burstDamage = Math.Max(1, (int)(damageDone * (stacks >= 2 ? 0.50f : 0.32f)));
            if (Player.whoAmI == Main.myPlayer)
            {
                Projectile.NewProjectile(
                    Player.GetSource_FromThis(),
                    target.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<CinderVeilBurstProj>(),
                    burstDamage,
                    2.5f,
                    Player.whoAmI,
                    ai0: stacks
                );
            }
        }

        private void SpawnDashCinderAndSmoke(int stacks)
        {
            if (Main.dedServ)
                return;

            for (int i = 0; i < 2; i++)
            {
                Vector2 pos = Player.Center + Main.rand.NextVector2Circular(18f, 24f);
                Vector2 vel = -Player.velocity * Main.rand.NextFloat(0.15f, 0.35f) + Main.rand.NextVector2Circular(1.5f, 1.5f);
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonStar,
                    pos,
                    vel,
                    scaleMult: Main.rand.NextFloat(0.85f, 1.35f),
                    lifetimeOverride: 22
                );
            }

            ParticleSystemStyle heavyAshSmoke = ParticlePresets.AbyssAsh with
            {
                Lifetime = 260 + stacks * 40,
                Drag = 0.96f,
                MainOpacity = 0.92f,
                CoreOpacity = 0.85f
            };

            int cloudCount = stacks >= 2 ? 4 : 2;
            for (int c = 0; c < cloudCount; c++)
            {
                Vector2 smokePos = Player.Center + Main.rand.NextVector2Circular(34f, 34f);
                Vector2 drift = Main.rand.NextVector2Circular(1.1f, 0.7f);
                ParticleSystem.Spawn(
                    heavyAshSmoke,
                    smokePos,
                    drift,
                    scaleMult: Main.rand.NextFloat(2.4f, 3.6f),
                    lifetimeOverride: Main.rand.Next(240, 310)
                );
            }
        }
    }
}
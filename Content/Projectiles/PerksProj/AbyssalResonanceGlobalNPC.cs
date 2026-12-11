#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    /// <summary>
    /// Метка Abyssal Resonance на врагах: повторное попадание волной или разрезом детонирует цель.
    /// </summary>
    public sealed class AbyssalResonanceGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private int _resonanceTicks;

        public override void ResetEffects(NPC npc)
        {
            if (_resonanceTicks > 0)
                _resonanceTicks--;
        }

        public override void PostAI(NPC npc)
        {
            if (_resonanceTicks <= 0 || Main.dedServ)
                return;

            if (_resonanceTicks % 5 == 0)
            {
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonStar,
                    npc.Center + Main.rand.NextVector2Circular(npc.width * 0.45f, npc.height * 0.45f),
                    new Vector2(0f, -1.6f),
                    scaleMult: 0.95f,
                    lifetimeOverride: 12
                );
            }
        }

        public void ApplyOrDetonate(NPC target, int incomingWaveDamage, int ownerPlayer)
        {
            if (_resonanceTicks > 0)
            {
                _resonanceTicks = 0;

                if (ownerPlayer == Main.myPlayer && target.active && !target.dontTakeDamage)
                {
                    int bonusDmg = Math.Max(1, (int)MathF.Round(incomingWaveDamage * 0.45f));
                    target.SimpleStrikeNPC(bonusDmg, 0, crit: true, noPlayerInteraction: false);
                }

                if (!Main.dedServ)
                {
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.CrimsonNeedle,
                        target.Center,
                        count: 12,
                        minSpeed: 5f,
                        maxSpeed: 14f,
                        minScale: 0.9f,
                        maxScale: 1.35f
                    );
                }
            }
            else
            {
                _resonanceTicks = 90;
            }
        }
    }
}
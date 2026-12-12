#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class EdictOfZeroFrameMercyPlayer : ModPlayer
    {
        
        private int _stackGainCooldown;
        private int _mercyStacks;

        public int MercyStacks => _mercyStacks;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(EdictOfZeroFrameMercyPerk)) > 0;

        

        public int CurrentStacks => Player.TryGetModPlayer(out PerkPlayer pp)
            ? pp.GetStacks(nameof(EdictOfZeroFrameMercyPerk))
            : 0;

       public override void ResetEffects()
        {
            if (_stackGainCooldown > 0)
                _stackGainCooldown--;

            if (!HasPerk)
            {
                _stackGainCooldown = 0;
                _mercyStacks = 0;
            }
        }

        public override void OnRespawn()
        {
            _mercyStacks = 0;
            _stackGainCooldown = 0;
        }

        public void TryGainStackFromHit(NPC target)
        {
            if (!HasPerk || _stackGainCooldown > 0)
                return;

            if (_mercyStacks >= EdictOfZeroFrameMercyPerk.MaxMercyStacks)
                return;

            _mercyStacks++;
            _stackGainCooldown = EdictOfZeroFrameMercyPerk.StackGainCooldownTicks;

            if (Player.TryGetModPlayer(out PerkPlayer pp))
                pp.IncrementHitCounter(nameof(EdictOfZeroFrameMercyPerk));

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            {
                float ratio = MathHelper.Clamp(_mercyStacks / (float)EdictOfZeroFrameMercyPerk.MaxMercyStacks, 0f, 1f);

                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    target.Center,
                    count: 4 + (int)(ratio * 6),
                    minSpeed: 3f,
                    maxSpeed: 10f,
                    minScale: 0.75f,
                    maxScale: 1.15f
                );

                if (_mercyStacks % 5 == 0)
                {
                    ScreenPostProcessSystem.RequestFocusWarp(
                        Player.MountedCenter,
                        strength: 0.35f + ratio * 0.35f,
                        powerScale: 0.14f,
                        maxRadius: 0.28f,
                        chroma: 0.35f
                    );
                }
            }
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            if (!HasPerk)
                return;

            // Обнуляем i-frames после получения урона (если не активен скилл-чек последней надежды)
            if (!Player.TryGetModPlayer(out PerkPlayer pp) || !pp.LastChanceWheel.IsActive)
            {
                Player.immune = false;
                Player.immuneTime = 0;
            }

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            {
                int stacks = CurrentStacks;
                float ratio = MathHelper.Clamp(stacks / (float)EdictOfZeroFrameMercyPerk.MaxMercyStacks, 0f, 1f);

                SoundEngine.PlaySound(SoundID.NPCHit54 with { Pitch = -0.2f, Volume = 0.75f }, Player.Center);
                CovenantVisualSystem.SpawnHurtSharpCross(
                    Player.MountedCenter,
                    maxLength: 150f + ratio * 90f,
                    thickness: 6.5f + ratio * 4f,
                    aberrationOffset: 4f + ratio * 4f,
                    durationTicks: 22
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: new Color(225, 18, 45),
                    peakAlpha: 0.22f + ratio * 0.22f,
                    fadeInTicks: 2,
                    fadeOutTicks: 18,
                    worldCenter: Player.MountedCenter
                );
            }
        }

        private static PerkDefinition? GetPerkDefinition() =>
            PerkRegistry.TryGet(nameof(EdictOfZeroFrameMercyPerk), out PerkDefinition? perk) ? perk : null;
    }
}

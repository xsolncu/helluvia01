#nullable enable
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Perks;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class CinderVeilBurstProj : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.Volcano;

        public override void SetDefaults()
        {
            Projectile.width = 110;
            Projectile.height = 110;
            Projectile.friendly = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 4;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            Projectile.hide = true;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] != 0f)
                return;

            Projectile.localAI[0] = 1f;
            int stacks = (int)Projectile.ai[0];
            if (stacks >= 2)
                Projectile.Resize(150, 150);

            if (Main.dedServ)
                return;

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.7f }, Projectile.Center);

            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonNeedle,
                Projectile.Center,
                count: 10 + stacks * 4,
                minSpeed: 5f,
                maxSpeed: 14f,
                minScale: 0.9f,
                maxScale: 1.4f
            );

            ParticleSystemStyle lingeringSoot = ParticlePresets.AbyssAsh with
            {
                Drag = 0.94f,
                MainOpacity = 0.95f
            };

            ParticleSystem.SpawnBurst(
                lingeringSoot,
                Projectile.Center,
                count: 8 + stacks * 4,
                minSpeed: 1.5f,
                maxSpeed: 4.5f,
                minScale: 2.2f,
                maxScale: 3.4f
            );
        }
    }
}
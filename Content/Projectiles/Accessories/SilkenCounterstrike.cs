#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Accessories;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Accessories;

/// <summary>Server-owned visual carrier. No normal projectile hit or player damage; one authoritative strike.</summary>
public sealed class SilkenCounterstrike : ModProjectile
{
    private bool signaled, struck;
    private SilkNpcIdentity? targetSpawn;
    internal void BindTarget(NPC target) => targetSpawn = target.GetGlobalNPC<SilkNpcIdentity>();
    private int age;
    public override string Texture => BaseAccessory.CentralAssetsPrefix + "NocturnalSilk";
    private static NocturnalSilkProfile Profile => NocturnalSilkProfile.Default;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 8; Projectile.height = 8;
        Projectile.friendly = false; Projectile.hostile = false;
        Projectile.tileCollide = false; Projectile.ignoreWater = true;
        Projectile.penetrate = -1; Projectile.timeLeft = Profile.NeedleLifetime;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        int owner = (int)Projectile.ai[0], targetIndex = (int)Projectile.ai[1];
        if ((uint)owner >= Main.maxPlayers || (uint)targetIndex >= Main.maxNPCs)
        { if (Main.netMode != NetmodeID.MultiplayerClient) Projectile.Kill(); return; }
        Player player = Main.player[owner];
        NPC target = Main.npc[targetIndex];
        if (!signaled)
        {
            signaled = true;
            if (!Main.dedServ) player.GetModPlayer<NocturnalSilkPlayer>().OnGrazeVisual(Projectile.Center);
        }
        bool authoritative = Main.netMode != NetmodeID.MultiplayerClient;
        if (!player.active || player.dead || !target.active || target.type != (int)Projectile.ai[2] || !target.CanBeChasedBy(player))
        { if (authoritative) Projectile.Kill(); return; }
        if (authoritative && (targetSpawn != target.GetGlobalNPC<SilkNpcIdentity>() ||
            player.GetModPlayer<AccessoryPlayer>().Get<NocturnalSilkProfile>() == null))
        { Projectile.Kill(); return; }
        age++;
        if (age <= Profile.NeedleDelayTicks) { Projectile.velocity = Vector2.Zero; return; }
        Vector2 delta = target.Center - Projectile.Center;
        Vector2 desired = delta.SafeNormalize(Vector2.UnitX) * Profile.NeedleSpeed;
        Projectile.velocity = Projectile.velocity == Vector2.Zero ? desired : Vector2.Lerp(Projectile.velocity, desired, 0.30f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (delta.LengthSquared() <= Profile.NeedleSpeed * Profile.NeedleSpeed || Projectile.Hitbox.Intersects(target.Hitbox))
        {
            if (!authoritative || struck) return;
            struck = true;
            if (Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height, target.position, target.width, target.height))
            {
                int direction = target.Center.X >= Projectile.Center.X ? 1 : -1;
                player.ApplyDamageToNPC(target, Projectile.damage, 0f, direction, false, DamageClass.Default, false);
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        var sb = Main.spriteBatch;
        Color silver = new(184, 214, 231), pearl = new(253, 248, 229);
        if (age <= Profile.NeedleDelayTicks)
        {
            float pulse = MathF.Sin(MathHelper.Pi * MathHelper.Clamp(age / (float)Profile.NeedleDelayTicks, 0f, 1f));
            sb.Draw(bloom, pos, null, EffectDrawing.Emission(silver, 0.32f * pulse), 0f, bloom.Size() * 0.5f, 26f / bloom.Width, SpriteEffects.None, 0f);
            for (int i = 0; i < 2; i++) sb.Draw(diamond, pos, null, EffectDrawing.Emission(pearl, 0.65f * pulse), i * MathHelper.PiOver2 + 0.3f,
                diamond.Size() * 0.5f, new Vector2(19f / diamond.Width, 2.4f / diamond.Height), SpriteEffects.None, 0f);
            return false;
        }
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            Vector2 old = Projectile.oldPos[i];
            if (old == Vector2.Zero) continue;
            float t = 1f - i / (float)Projectile.oldPos.Length;
            sb.Draw(diamond, old + Projectile.Size * 0.5f - Main.screenPosition, null,
                EffectDrawing.Emission(silver, t * t * 0.25f), Projectile.rotation, diamond.Size() * 0.5f,
                new Vector2((8f + 15f * t) / diamond.Width, (0.6f + t) / diamond.Height), SpriteEffects.None, 0f);
        }
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(silver, 0.28f), 0f, bloom.Size() * 0.5f, 20f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, EffectDrawing.Surface(pearl, 0.92f), Projectile.rotation, diamond.Size() * 0.5f,
            new Vector2(28f / diamond.Width, 3f / diamond.Height), SpriteEffects.None, 0f);
        return false;
    }
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class DiabolicalChaosGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private bool _scaledApplied;
    private float _friendlyScaleMult = 1f;
    private float _lastKnownScale = 1f;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (_scaledApplied)
            return;

        DiabolicalChaosProfile? cfg = GetActiveWorldDiabolicalProfile(projectile);
        if (cfg == null)
            return;

        _scaledApplied = true;

        if (projectile.friendly && !projectile.hostile)
        {
            // Оружие в руках игрока (взмахи мечей, копья, хлысты, йо-йо) уже масштабируется через PlayerWeaponScaleMultiplier
            if (IsHeldWeaponProjectile(projectile))
                return;

            if (Math.Abs(cfg.PlayerProjectileScaleMultiplier - 1f) > 0.01f)
            {
                _friendlyScaleMult = cfg.PlayerProjectileScaleMultiplier;
                ApplyScaleAndHitbox(projectile, _friendlyScaleMult);
                _lastKnownScale = projectile.scale;
            }
            return;
        }

        if (projectile.hostile)
        {
            bool isAreaAttack = projectile.width >= 36 || projectile.height >= 36 || projectile.velocity.LengthSquared() < 1.5f;
            float scaleMult = isAreaAttack ? cfg.HostileAreaScaleMultiplier : cfg.HostileRegularProjectileScaleMultiplier;

            if (Math.Abs(scaleMult - 1f) > 0.01f)
                ApplyScaleAndHitbox(projectile, scaleMult);

            bool isCloneSource = source is EntitySource_Misc { Context: "DiabolicalExtraProj" };
            if (cfg.ExtraHostileProjectile && !isCloneSource && projectile.velocity.LengthSquared() >= 2.25f)
            {
                float sign = Main.rand.NextBool() ? 1f : -1f;
                Vector2 rotatedVel = projectile.velocity.RotatedBy(cfg.ExtraProjectileSpreadRadians * sign);
                var cloneSource = new EntitySource_Misc("DiabolicalExtraProj");

                int idx = Projectile.NewProjectile(
                    cloneSource,
                    projectile.Center,
                    rotatedVel,
                    projectile.type,
                    projectile.damage,
                    projectile.knockBack,
                    projectile.owner,
                    projectile.ai[0],
                    projectile.ai[1],
                    projectile.ai[2]
                );

                if (idx >= 0 && idx < Main.maxProjectiles)
                {
                    var cloneGlobal = Main.projectile[idx].GetGlobalProjectile<DiabolicalChaosGlobalProjectile>();
                    cloneGlobal._scaledApplied = true;
                    if (Math.Abs(scaleMult - 1f) > 0.01f)
                        ApplyScaleAndHitbox(Main.projectile[idx], scaleMult);
                }
            }
        }
    }

    public override void PostAI(Projectile projectile)
    {
        if (_friendlyScaleMult <= 1.01f || !projectile.friendly || projectile.hostile)
            return;

        // Если ModProjectile.AI() жёстко перезаписал Projectile.scale обратно в 1.0f, возвращаем множитель
        if (Math.Abs(projectile.scale - 1f) < 0.01f && _lastKnownScale > 1.2f)
            projectile.scale *= _friendlyScaleMult;

        _lastKnownScale = projectile.scale;
    }

    public override void ModifyDamageHitbox(Projectile projectile, ref Rectangle hitbox)
    {
        if (_friendlyScaleMult <= 1.01f || !projectile.friendly || projectile.hostile)
            return;

        int targetW = Math.Max(hitbox.Width, (int)MathF.Round(hitbox.Width * _friendlyScaleMult));
        int targetH = Math.Max(hitbox.Height, (int)MathF.Round(hitbox.Height * _friendlyScaleMult));
        if (targetW > hitbox.Width || targetH > hitbox.Height)
        {
            Point c = hitbox.Center;
            hitbox = new Rectangle(c.X - targetW / 2, c.Y - targetH / 2, targetW, targetH);
        }
    }

    private static bool IsHeldWeaponProjectile(Projectile proj)
    {
        if (proj.owner >= 0 && proj.owner < Main.maxPlayers && Main.player[proj.owner].active)
        {
            if (Main.player[proj.owner].heldProj == proj.whoAmI)
                return true;
        }

        if (proj.aiStyle is ProjAIStyleID.HeldProjectile
            or ProjAIStyleID.Spear
            or ProjAIStyleID.ShortSword
            or ProjAIStyleID.Whip
            or ProjAIStyleID.Yoyo)
        {
            return true;
        }

        // Защита для кастомных прожектайлов взмаха/оружия в руках (которые не ставят player.heldProj)
        if (proj.ModProjectile != null)
        {
            string typeName = proj.ModProjectile.GetType().Name;
            if (typeName.Contains("Swing", StringComparison.OrdinalIgnoreCase)
                || typeName.Contains("Held", StringComparison.OrdinalIgnoreCase)
                || typeName.Contains("Spear", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void ApplyScaleAndHitbox(Projectile proj, float mult)
    {
        Vector2 oldCenter = proj.Center;
        proj.scale *= mult;
        int newW = Math.Max(4, (int)MathF.Round(proj.width * mult));
        int newH = Math.Max(4, (int)MathF.Round(proj.height * mult));
        proj.Resize(newW, newH);
        proj.Center = oldCenter;
    }

    private static DiabolicalChaosProfile? GetActiveWorldDiabolicalProfile(Projectile proj)
    {
        if (proj.friendly && proj.owner >= 0 && proj.owner < Main.maxPlayers && Main.player[proj.owner].active)
        {
            if (Main.player[proj.owner].TryGetModPlayer(out PerkPlayer ownerPp))
                return ownerPp.ActiveDiabolicalProfile;
            return null;
        }

        float bestDistSq = float.MaxValue;
        DiabolicalChaosProfile? best = null;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            if (p.TryGetModPlayer(out PerkPlayer cp) && cp.ActiveDiabolicalProfile is { } cfg)
            {
                float d = Vector2.DistanceSquared(p.Center, proj.Center);
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    best = cfg;
                }
            }
        }
        return best;
    }

    /// <summary>
    /// Возвращает множитель размера дружественного снаряда от активного Diabolical-пакта игрока (1f если не активен).
    /// </summary>
    public static float GetFriendlyScaleMultiplier(Projectile proj)
    {
        if (!proj.friendly || proj.hostile || IsHeldWeaponProjectile(proj))
            return 1f;

        if (proj.owner >= 0 && proj.owner < Main.maxPlayers && Main.player[proj.owner].active
            && Main.player[proj.owner].TryGetModPlayer(out PerkPlayer ownerPp)
            && ownerPp.ActiveDiabolicalProfile is { } cfg)
        {
            return Math.Max(0.1f, cfg.PlayerProjectileScaleMultiplier);
        }

        return 1f;
    }
}
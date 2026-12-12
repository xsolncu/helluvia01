#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class ZeroFrameMercyGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;
        private bool _processed;

        public const string ExtraProjContext = "helluvia01:ZeroFrameMercyExtraProj";

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (_processed)
                return;

            _processed = true;

            if (!projectile.hostile || projectile.friendly || projectile.damage <= 0)
                return;

            if (source is EntitySource_Misc { Context: ExtraProjContext })
                return;

            if (IsBeamOrExcludedProjectile(projectile))
                return;

            if (IsUltimatePhaseActive(projectile))
                return;

            if (!HasActiveMercyPlayerNear(projectile.Center))
                return;

            float speedSq = projectile.velocity.LengthSquared();
            if (speedSq < 2.25f)
                return;

            float sign = Main.rand.NextBool() ? 1f : -1f;
            Vector2 rotatedVel = projectile.velocity.RotatedBy(EdictOfZeroFrameMercyPerk.ExtraEnemyProjectileSpreadRad * sign);
            var cloneSource = new EntitySource_Misc(ExtraProjContext);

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
                Projectile clone = Main.projectile[idx];
                clone.GetGlobalProjectile<ZeroFrameMercyGlobalProjectile>()._processed = true;
                clone.scale = projectile.scale * EdictOfZeroFrameMercyPerk.ExtraEnemyProjectileScaleMult;
                int newW = Math.Max(4, (int)MathF.Round(clone.width * EdictOfZeroFrameMercyPerk.ExtraEnemyProjectileScaleMult));
                int newH = Math.Max(4, (int)MathF.Round(clone.height * EdictOfZeroFrameMercyPerk.ExtraEnemyProjectileScaleMult));
                Vector2 oldCenter = clone.Center;
                clone.Resize(newW, newH);
                clone.Center = oldCenter;
            }
        }

        private static bool HasActiveMercyPlayerNear(Vector2 worldPos)
        {
            const float maxDistSq = 2800f * 2800f;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                if (Vector2.DistanceSquared(p.Center, worldPos) > maxDistSq)
                    continue;

                if (p.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(EdictOfZeroFrameMercyPerk)) > 0)
                    return true;
            }

            return false;
        }

        private static bool IsBeamOrExcludedProjectile(Projectile proj)
        {
            if (proj.aiStyle == ProjAIStyleID.Beam)
                return true;

            string name = proj.ModProjectile?.GetType().Name ?? Lang.GetProjectileName(proj.type).Value;
            if (ContainsExcludedKeyword(name))
                return true;

            return false;
        }

        private static bool IsUltimatePhaseActive(Projectile proj)
        {
            string projName = proj.ModProjectile?.GetType().Name ?? Lang.GetProjectileName(proj.type).Value;
            if (ContainsUltimateKeyword(projName))
                return true;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || !npc.boss)
                    continue;

                if (Vector2.DistanceSquared(npc.Center, proj.Center) > 3200f * 3200f)
                    continue;

                string npcName = npc.ModNPC?.GetType().Name ?? npc.FullName ?? string.Empty;
                if (ContainsUltimateKeyword(npcName))
                    return true;
            }

            return false;
        }

        private static bool ContainsExcludedKeyword(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            return text.Contains("Beam", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Laser", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Ray", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Deathray", StringComparison.OrdinalIgnoreCase)
                || ContainsUltimateKeyword(text);
        }

        private static bool ContainsUltimateKeyword(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            return text.Contains("Ult", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Ultimate", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Final", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Apocalypse", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Supernova", StringComparison.OrdinalIgnoreCase);
        }
    }
}
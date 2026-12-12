#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed record ShatteredHorizonProfile(
        float DeadzoneRadiusPx = 320f,           // Мёртвая зона вблизи игрока
        float OptimalStartRadiusPx = 350f,       // Начало роста бонуса за дистанцию
        float OptimalMaxRadiusPx = 900f,         // Пик бонуса на дистанции 900+ px
        float MaxDistanceDamageMult = 1.35f,     // До 1.35x итогового урона на дальней дистанции
        float DeadzoneDamagePenaltyMult = 0.65f, // -35% урона по врагам ближе 320 px
        float DeadzoneIncomingDamageMult = 1.25f,// +25% входящего урона при прорыве периметра
        float ProjectileScaleBonus = 0.25f,      // +25% размера дружественных снарядов
        float ProjectileVelocityBonus = 0.20f    // +20% скорости полёта снарядов
    );

    public sealed class VesperOfShatteredHorizonPerk : PerkDefinition
    {
        public static readonly ShatteredHorizonProfile DefaultProfile = new();

        public override string DisplayName => "Vesper of the Shattered Horizon";
        public override PerkRarity Rarity => PerkRarity.Cataclysmic;

        public override string FlavorQuote =>
            "\"Hold the world at spear's length; whatever crosses the shadow is already inside your ribs.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Ranged hits beyond 350 px scale up to 1.35x final damage at 900+ px",
            "Increases friendly projectile size by +25% and projectile velocity by +20%"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Enemies within 320 px take 35% less damage from you and deal +25% more damage",
            "Enemies breaching the 320 px perimeter crush your peripheral vision into darkness"
        };

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out ShatteredHorizonPlayer shp) || shp.ClaustrophobiaRatio <= 0.01f)
                return ScreenDistortionProfile.None;

            float c = shp.ClaustrophobiaRatio;
            return new ScreenDistortionProfile(
                Desaturate: 0.26f * c,
                BlindspotIntensity: 0.56f * c,
                EdgeDepth: 0.64f * c,
                FocusWarp: 0.16f * c
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 40 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(player.MountedCenter, strength: 0.40f, powerScale: 0.20f, maxRadius: 0.32f, chroma: 0.20f);
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks > 0 && player.TryGetModPlayer(out ShatteredHorizonPlayer shp))
                shp.ActiveProfile = DefaultProfile;
        }
    }

    public sealed class ShatteredHorizonPlayer : ModPlayer
    {
        public ShatteredHorizonProfile? ActiveProfile { get; set; }
        public float ClaustrophobiaRatio { get; private set; }
        public int EnemiesInsideDeadzone { get; private set; }

        public override void ResetEffects() => ActiveProfile = null;

        public override void PostUpdate()
        {
            if (ActiveProfile is not { } cfg)
            {
                ClaustrophobiaRatio = 0f;
                EnemiesInsideDeadzone = 0;
                return;
            }

            float scanLimit = cfg.DeadzoneRadiusPx * 1.45f;
            float scanLimitSq = scanLimit * scanLimit;
            float closestDist = scanLimit;
            int insideCount = 0;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
                    continue;

                float distSq = Vector2.DistanceSquared(Player.Center, npc.Center);
                if (distSq > scanLimitSq)
                    continue;

                float dist = MathF.Sqrt(distSq);
                if (dist < closestDist)
                    closestDist = dist;

                if (dist <= cfg.DeadzoneRadiusPx)
                    insideCount++;
            }

            EnemiesInsideDeadzone = insideCount;

            float proximityFactor = 1f - Math.Clamp(closestDist / scanLimit, 0f, 1f);
            float countFactor = Math.Clamp(insideCount * 0.22f, 0f, 0.55f);
            float targetClaustrophobia = Math.Clamp(proximityFactor * 0.75f + countFactor, 0f, 1f);

            ClaustrophobiaRatio = MathHelper.Lerp(ClaustrophobiaRatio, targetClaustrophobia, 0.14f);
        }

        public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            if (ActiveProfile is { } cfg)
                velocity *= 1f + cfg.ProjectileVelocityBonus;
        }

        public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
        {
            ApplyDistanceModifiers(target, ref modifiers);
        }

        public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
        {
            ApplyDistanceModifiers(target, ref modifiers);
        }

        private void ApplyDistanceModifiers(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (ActiveProfile is not { } cfg)
                return;

            float dist = Vector2.Distance(Player.Center, target.Center);
            if (dist <= cfg.DeadzoneRadiusPx)
            {
                modifiers.FinalDamage *= cfg.DeadzoneDamagePenaltyMult;
                return;
            }

            if (dist > cfg.OptimalStartRadiusPx)
            {
                float t = Math.Clamp((dist - cfg.OptimalStartRadiusPx) / Math.Max(1f, cfg.OptimalMaxRadiusPx - cfg.OptimalStartRadiusPx), 0f, 1f);
                float mult = MathHelper.Lerp(1.0f, cfg.MaxDistanceDamageMult, t);
                modifiers.FinalDamage *= mult;
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (ActiveProfile is not { } cfg)
                return;

            if (EnemiesInsideDeadzone > 0)
                modifiers.FinalDamage *= cfg.DeadzoneIncomingDamageMult;
        }
    }

    public sealed class ShatteredHorizonGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;
        private float _scaleMult = 1f;
        private float _lastKnownScale = 1f;

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (!projectile.friendly || projectile.hostile)
                return;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return;

            Player owner = Main.player[projectile.owner];
            if (!owner.active || !owner.TryGetModPlayer(out ShatteredHorizonPlayer shp) || shp.ActiveProfile is not { } cfg)
                return;

            if (owner.heldProj == projectile.whoAmI || projectile.aiStyle is ProjAIStyleID.HeldProjectile or ProjAIStyleID.Spear or ProjAIStyleID.ShortSword or ProjAIStyleID.Whip or ProjAIStyleID.Yoyo)
                return;

            _scaleMult = 1f + cfg.ProjectileScaleBonus;
            Vector2 center = projectile.Center;
            projectile.scale *= _scaleMult;
            projectile.Resize(
                Math.Max(4, (int)MathF.Round(projectile.width * _scaleMult)),
                Math.Max(4, (int)MathF.Round(projectile.height * _scaleMult))
            );
            projectile.Center = center;
            _lastKnownScale = projectile.scale;
        }

        public override void PostAI(Projectile projectile)
        {
            if (_scaleMult <= 1.01f || !projectile.friendly || projectile.hostile)
                return;

            if (Math.Abs(projectile.scale - 1f) < 0.01f && _lastKnownScale > 1.15f)
                projectile.scale *= _scaleMult;

            _lastKnownScale = projectile.scale;
        }

        public override void ModifyDamageHitbox(Projectile projectile, ref Rectangle hitbox)
        {
            if (_scaleMult <= 1.01f || !projectile.friendly || projectile.hostile)
                return;

            int w = Math.Max(hitbox.Width, (int)MathF.Round(hitbox.Width * _scaleMult));
            int h = Math.Max(hitbox.Height, (int)MathF.Round(hitbox.Height * _scaleMult));
            if (w > hitbox.Width || h > hitbox.Height)
            {
                Point c = hitbox.Center;
                hitbox = new Rectangle(c.X - w / 2, c.Y - h / 2, w, h);
            }
        }
    }

    /// <summary>
    /// Отрисовывает тонкий рунический контур мёртвой зоны (320 px), когда враги приближаются к игроку.
    /// </summary>
    public sealed class ShatteredHorizonPerimeterLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            drawInfo.shadow == 0f
            && drawInfo.drawPlayer.TryGetModPlayer(out ShatteredHorizonPlayer shp)
            && shp.ActiveProfile != null
            && shp.ClaustrophobiaRatio > 0.08f;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            ShatteredHorizonPlayer shp = player.GetModPlayer<ShatteredHorizonPlayer>();
            if (shp.ActiveProfile is not { } cfg)
                return;

            float c = shp.ClaustrophobiaRatio;
            bool breached = shp.EnemiesInsideDeadzone > 0;
            Color ringColor = breached ? new Color(238, 28, 64) : new Color(255, 115, 56);

            Texture2D ringTex = EffectDrawing.SeraphicRuneRing;
            Vector2 screenCenter = player.MountedCenter - Main.screenPosition;
            float diameter = cfg.DeadzoneRadiusPx * 2f;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * (breached ? 11f : 5f));

            drawInfo.DrawDataCache.Add(new DrawData(
                ringTex,
                screenCenter,
                null,
                EffectDrawing.Emission(ringColor, (0.14f + 0.34f * c) * pulse),
                Main.GlobalTimeWrappedHourly * (breached ? -0.35f : 0.15f),
                ringTex.Size() * 0.5f,
                diameter / ringTex.Width,
                SpriteEffects.None,
                0
            ));
        }
        
    }
}
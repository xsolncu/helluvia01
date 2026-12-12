#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed record IronBasilicaProfile(
        float UseTimeMultiplier = 1.40f,         // Оружие бьёт на 40% медленнее
        float BaseDamageMultiplier = 1.25f,      // 1.25x мультипликативного урона самой атаки
        float ExcessSpeedToWaveRatio = 0.65f,    // 65% бонусного Attack Speed уходит в урон волны
        float ShockwaveRadiusPx = 340f,          // Радиус колокольной волны
        float ShockwaveBaseDamageRatio = 1.65f,  // 165% от урона удара по площади
        float ShieldShatterRatio = 0.50f,        // Срезает 50% щита врага
        int StaggerDurationTicks = 90,           // 1.5с тяжёлого замедления не-боссов
        int TollCooldownTicks = 18               // Кулдаун волны (защита от мультихит-спама)
    );

    public sealed class TollingOfIronBasilicaPerk : PerkDefinition
    {
        public static readonly IronBasilicaProfile DefaultProfile = new();

        public override string DisplayName => "Tolling of the Iron Basilica";
        public override PerkRarity Rarity => PerkRarity.Cataclysmic;

        public override string FlavorQuote =>
            "\"The bell does not strike often—it strikes until the vaults crack open.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "1.25x weapon damage; hits unleash a 340 px Basilica shockwave for 165% hit damage (scales with bonus attack speed)",
            "Shockwaves shatter 50% of enemy shields and stagger non-boss foes"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Forces 40% slower attack speed and distorts vision with heavy seismic tremors on every toll"
        };

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out IronBasilicaPlayer ibp) || ibp.TremorRatio <= 0.01f)
                return ScreenDistortionProfile.None;

            float t = ibp.TremorRatio;
            return new ScreenDistortionProfile(
                WorldWarp: 0.30f * t,
                FocusWarp: 0.24f * t,
                Fisheye: -0.18f * t
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 48 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: -0.42f, radius: 0.95f, decay: 0.11f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 195, 155),
                peakAlpha: 0.16f,
                fadeInTicks: 2,
                fadeOutTicks: 18,
                worldCenter: player.MountedCenter
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks > 0 && player.TryGetModPlayer(out IronBasilicaPlayer ibp))
                ibp.ActiveProfile = DefaultProfile;
        }

        public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out IronBasilicaPlayer ibp) || ibp.ActiveProfile is not { } cfg)
                return 1f;

            return cfg.UseTimeMultiplier;
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (stacks > 0 && player.TryGetModPlayer(out IronBasilicaPlayer ibp) && ibp.ActiveProfile is { } cfg)
                damage *= cfg.BaseDamageMultiplier;
        }

        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out IronBasilicaPlayer ibp) || ibp.ActiveProfile is not { } cfg)
                return;

            ibp.TryTriggerBasilicaToll(target.Center, damageDone, hit.DamageType, cfg);
        }
    }

    public sealed class IronBasilicaPlayer : ModPlayer
    {
        private struct ShockwaveRing
        {
            public Vector2 Center;
            public float MaxRadius;
            public int Age;
            public int MaxAge;
        }

        public IronBasilicaProfile? ActiveProfile { get; set; }
        private int _tollCooldown;
        private float _tremorIntensity;
        private readonly List<ShockwaveRing> _activeRings = new(8);

        public float TremorRatio => Math.Clamp(_tremorIntensity, 0f, 1f);
        public bool HasActiveRings => _activeRings.Count > 0;

        public override void ResetEffects() => ActiveProfile = null;

        public override void PostUpdate()
        {
            if (_tollCooldown > 0)
                _tollCooldown--;

            if (_tremorIntensity > 0f)
                _tremorIntensity = Math.Max(0f, _tremorIntensity - 0.045f);

            for (int i = _activeRings.Count - 1; i >= 0; i--)
            {
                ShockwaveRing ring = _activeRings[i];
                ring.Age++;
                if (ring.Age >= ring.MaxAge)
                    _activeRings.RemoveAt(i);
                else
                    _activeRings[i] = ring;
            }
        }

        public void TryTriggerBasilicaToll(Vector2 impactPos, int hitDamage, DamageClass? damageClass, IronBasilicaProfile cfg)
        {
            if (_tollCooldown > 0 || hitDamage <= 0)
                return;

            _tollCooldown = cfg.TollCooldownTicks;
            _tremorIntensity = 1.0f;

            DamageClass effectiveClass = damageClass ?? DamageClass.Generic;
            float bonusAttackSpeed = Math.Max(0f, Player.GetTotalAttackSpeed(effectiveClass) - 1f);
            float totalRatio = cfg.ShockwaveBaseDamageRatio + bonusAttackSpeed * cfg.ExcessSpeedToWaveRatio;
            int waveDamage = Math.Max(1, (int)MathF.Round(hitDamage * totalRatio));

            float radiusSq = cfg.ShockwaveRadiusPx * cfg.ShockwaveRadiusPx;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage)
                    continue;

                if (Vector2.DistanceSquared(npc.Center, impactPos) > radiusSq)
                    continue;

                if (npc.TryGetGlobalNPC(out CovenantGlobalNPC covNpc))
                    covNpc.ShatterSanctuaryShield(npc, cfg.ShieldShatterRatio);

                int dir = Math.Sign(npc.Center.X - impactPos.X);
                if (dir == 0)
                    dir = Player.direction;

                NPC.HitInfo waveHit = npc.CalculateHitInfo(waveDamage, dir, crit: false, knockBack: 7.5f, damageType: effectiveClass);
                npc.StrikeNPC(waveHit);

                if (!npc.boss && npc.knockBackResist > 0f)
                {
                    npc.AddBuff(BuffID.Slow, cfg.StaggerDurationTicks);
                    npc.velocity *= 0.35f;
                }
            }

            if (!Main.dedServ)
            {
                if (_activeRings.Count >= 8)
                    _activeRings.RemoveAt(0);

                _activeRings.Add(new ShockwaveRing
                {
                    Center = impactPos,
                    MaxRadius = cfg.ShockwaveRadiusPx,
                    Age = 0,
                    MaxAge = 24
                });

                SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.45f, Volume = 0.85f }, impactPos);
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.65f, Volume = 0.70f }, impactPos);

                if (Main.myPlayer == Player.whoAmI)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        impactPos,
                        Main.rand.NextVector2CircularEdge(1f, 1f),
                        strength: 7.5f,
                        vibrationCyclesPerSecond: 18f,
                        frames: 16,
                        distanceFalloff: 900f,
                        uniqueIdentity: "IronBasilicaToll"
                    ));

                    ScreenPostProcessSystem.RequestFocusWarp(impactPos, strength: 0.52f, powerScale: 0.16f, maxRadius: 0.42f, chroma: 0.25f);
                }

                for (int i = 0; i < 22; i++)
                {
                    float angle = MathHelper.TwoPi * i / 22f;
                    Vector2 vel = angle.ToRotationVector2() * Main.rand.NextFloat(5.5f, 11.5f);
                    Dust d = Dust.NewDustPerfect(impactPos, i % 2 == 0 ? DustID.GoldFlame : DustID.CrimsonTorch, vel, Scale: 1.45f);
                    d.noGravity = true;
                }
            }
        }

        internal void DrawRings(ref PlayerDrawSet drawInfo)
        {
            Texture2D ringTex = EffectDrawing.SeraphicRuneRing;
            Texture2D bloomTex = EffectDrawing.SoftBloomCircle;
            Vector2 ringOrigin = ringTex.Size() * 0.5f;
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;

            for (int i = 0; i < _activeRings.Count; i++)
            {
                ShockwaveRing r = _activeRings[i];
                float progress = r.Age / (float)r.MaxAge;
                float easeOut = 1f - MathF.Pow(1f - progress, 3f);
                float alpha = (1f - progress) * 0.78f;

                float currentDiameter = r.MaxRadius * 2f * easeOut;
                Vector2 screenPos = r.Center - Main.screenPosition;

                drawInfo.DrawDataCache.Add(new DrawData(
                    bloomTex,
                    screenPos,
                    null,
                    EffectDrawing.Emission(new Color(255, 92, 42), alpha * 0.35f),
                    0f,
                    bloomOrigin,
                    (currentDiameter * 0.85f) / bloomTex.Width,
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    ringTex,
                    screenPos,
                    null,
                    EffectDrawing.Emission(new Color(255, 205, 110), alpha),
                    progress * 1.4f,
                    ringOrigin,
                    currentDiameter / ringTex.Width,
                    SpriteEffects.None,
                    0
                ));
            }
        }
    }

    public sealed class IronBasilicaWaveLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            drawInfo.shadow == 0f
            && drawInfo.drawPlayer.TryGetModPlayer(out IronBasilicaPlayer ibp)
            && ibp.HasActiveRings;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            drawInfo.drawPlayer.GetModPlayer<IronBasilicaPlayer>().DrawRings(ref drawInfo);
        }
    }
}
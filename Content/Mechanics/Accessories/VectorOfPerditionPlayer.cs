#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class VectorOfPerditionPlayer : ModPlayer
{
    private const int CardinalDown = 0;
    private const int CardinalUp = 1;
    private const int CardinalRight = 2;
    private const int CardinalLeft = 3;

    private const int MaxTrailPoints = 16;
    private const int TrailFadeDuration = 14;

    private static readonly AshenVectorProfile Phase2TemporaryOmniDashProfile = new(
        Dash: new VectorDashProfile(
            DashSpeed: 19.5f,
            DashDurationTicks: 11,
            CooldownTicks: 14,
            VerticalRamCooldownTicks: 14,
            RamImmuneTicks: 0,
            BaseRamDamage: 0,
            DefenseBonus: 0,
            WingFlightRestoreFraction: 0f,
            AllowDiagonals: true,
            ExitVelocityRetention: 0.35f,
            CanRamEnemies: false,
            GrantHellImmunities: false),
        Visual: VectorVisualProfile.Ashen);

    private static readonly AshenVectorProfile FlawlessAdvanceOmniDashProfile = new(
        Dash: new VectorDashProfile(
            DashSpeed: 27.5f,
            DashDurationTicks: 11,
            CooldownTicks: 8,
            VerticalRamCooldownTicks: 8,
            RamImmuneTicks: 0,
            BaseRamDamage: 0,
            DefenseBonus: 0,
            WingFlightRestoreFraction: 0f,
            AllowDiagonals: true,
            ExitVelocityRetention: 0.42f,
            CanRamEnemies: false,
            GrantHellImmunities: false),
        Visual: new VectorVisualProfile(
            EdgeColor: new Color(46, 214, 255),
            CoreColor: new Color(242, 252, 255),
            UseHellTrail: false,
            EmberBurstCount: 8,
            ReadyPulseTicks: 10));

    private struct DashPortalFx
    {
        public Vector2 WorldPos;
        public float AimRotation;
        public bool Vertical;
        public bool FullHellVisual;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct RamImpactFx
    {
        public Vector2 WorldPos;
        public float AxisRotation;
        public bool VerticalBurst;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private int dashTimer;
    private int cooldownTimer;
    private int readyPulseTimer;
    private int readyPulseDuration;
    private int trailFadeTimer;
    private bool wasOnCooldown;
    private bool triggeredVerticalRamThisDash;
    private bool activeDashUsesHellTrail;
    private Vector2 dashDirection;

    private readonly HashSet<int> hitNpcIndices = new();
    private readonly List<Vector2> trailPoints = new(MaxTrailPoints);
    private readonly List<DashPortalFx> activePortals = new(4);
    private readonly List<RamImpactFx> activeImpacts = new(8);

    public bool IsDashing => dashTimer > 0;
    public Vector2 DashDirection => dashDirection;
    internal bool HasActiveVisuals =>
        IsDashing || trailFadeTimer > 0 || readyPulseTimer > 0 || activePortals.Count > 0 || activeImpacts.Count > 0;

    private bool HasFlawlessAdvance => Player.HasBuff<FlawlessAdvanceBuff>();

    private AxisDashAccessoryProfile? GetActiveProfile()
    {
        var acc = Player.GetModPlayer<AccessoryPlayer>();
        var equipped = (AxisDashAccessoryProfile?)acc.Get<VectorOfPerditionProfile>()
            ?? acc.Get<AshenVectorProfile>();
        if (equipped is not null)
            return equipped;

        if (HasFlawlessAdvance)
            return FlawlessAdvanceOmniDashProfile;

        return (MinaScenePass.IsPhase2RushActive || MinaScenePass.IsPhase3VoidActive)
            ? Phase2TemporaryOmniDashProfile
            : null;
    }

    private float EffectiveDashSpeed(VectorDashProfile cfg, bool flawlessAdvance)
    {
        if (!flawlessAdvance)
            return cfg.DashSpeed;
        return cfg.DashSpeed >= 27f ? cfg.DashSpeed : cfg.DashSpeed * 1.38f;
    }

    private int EffectiveCooldown(int baseCooldown, bool phase2Rush, bool phase3Void, bool flawlessAdvance, bool whiteTunnel)
    {
        if (whiteTunnel)
            return Math.Min(baseCooldown, 5);
        if (phase3Void)
            return Math.Min(baseCooldown, 10);
        if (flawlessAdvance)
            return Math.Max(7, Math.Min(10, (int)MathF.Round(baseCooldown * 0.40f)));
        return phase2Rush ? Math.Min(baseCooldown, 14) : baseCooldown;
    }

    public override void UpdateDead()
    {
        dashTimer = 0;
        cooldownTimer = 0;
        readyPulseTimer = 0;
        trailFadeTimer = 0;
        wasOnCooldown = false;
        triggeredVerticalRamThisDash = false;
        activeDashUsesHellTrail = false;
        dashDirection = Vector2.Zero;
        hitNpcIndices.Clear();
        trailPoints.Clear();
        activePortals.Clear();
        activeImpacts.Clear();
    }

    public override void PostUpdateEquips()
    {
        var profile = GetActiveProfile();
        if (profile is null) return;

        if (profile.Dash.GrantHellImmunities)
        {
            Player.noKnockback = true;
            Player.fireWalk = true;
            Player.buffImmune[BuffID.OnFire] = true;
            Player.buffImmune[BuffID.OnFire3] = true;
        }

        if (IsDashing)
        {
            Player.dashType = 0;
            Player.dashDelay = -1;
        }
    }

    public override void PreUpdateMovement()
    {
        TickTransientVisuals();

        var profile = GetActiveProfile();
        if (profile is null)
        {
            if (IsDashing) dashTimer = 0;
            return;
        }

        bool phase2Rush = MinaScenePass.IsPhase2RushActive;
        bool phase3Void = MinaScenePass.IsPhase3VoidActive;
        bool whiteTunnel = MinaScenePass.IsWhiteTunnelActive;
        bool flawless = HasFlawlessAdvance;
        var cfg = profile.Dash;
        var vis = profile.Visual;
        float speed = EffectiveDashSpeed(cfg, flawless);

        if ((phase3Void && MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? p3Boss) && p3Boss.IsPhase3PlayerPositionLocked)
            || (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? p3Desp) && p3Desp.IsPhase3DesperateLockingPlayer))
        {
            // В реакционных дуэлях 3-й фазы и Desperate физический разгон дэша отключён — ввод перехватывает UniversalDashInput!
            cooldownTimer = 0;
            dashTimer = 0;
            return;
        }

        if (whiteTunnel && cooldownTimer > 5)
            cooldownTimer = 5;
        else if (phase3Void && cooldownTimer > 10)
            cooldownTimer = 10;
        else if (flawless && cooldownTimer > 10)
            cooldownTimer = 10;
        else if (phase2Rush && cooldownTimer > 14)
            cooldownTimer = 14;

        if (cooldownTimer > 0)
        {
            cooldownTimer--;
            wasOnCooldown = true;
            if (cooldownTimer == 0 && wasOnCooldown)
            {
                wasOnCooldown = false;
                readyPulseDuration = Math.Max(8, vis.ReadyPulseTicks);
                readyPulseTimer = readyPulseDuration;
            }
        }

        if (!IsDashing && cooldownTimer <= 0 && CanStartDash())
        {
            Vector2 inputDir = ReadDashInput(cfg.AllowDiagonals || phase2Rush || phase3Void || flawless);
            if (inputDir != Vector2.Zero)
                StartDash(inputDir, cfg, vis, speed, whiteTunnel);
        }

        if (IsDashing)
        {
            dashTimer--;

            Player.gravity = 0f;
            Player.maxFallSpeed = MathF.Max(Player.maxFallSpeed, speed + 4f);
            Player.fallStart = (int)(Player.position.Y / 16f);
            Player.velocity = dashDirection * speed;

            if (dashDirection.Y < -0.1f)
                Player.controlJump = false;

            if (activeDashUsesHellTrail)
            {
                RecordTrailPoint(Player.Center);
                SpawnForwardDashParticles(cfg, vis, speed);
                Lighting.AddLight(Player.Center, vis.CoreColor.ToVector3() * 0.95f);
            }
            else
            {
                SpawnAshenBackwardTrailDust(vis);
                Lighting.AddLight(Player.Center, vis.CoreColor.ToVector3() * 0.42f);
            }

            if (cfg.CanRamEnemies)
                ProcessRamCollisions(cfg, vis);

            if (dashTimer == 0)
            {
                Player.velocity = dashDirection * (speed * cfg.ExitVelocityRetention);
                int baseCd = triggeredVerticalRamThisDash ? cfg.VerticalRamCooldownTicks : cfg.CooldownTicks;
                cooldownTimer = EffectiveCooldown(baseCd, phase2Rush, phase3Void, flawless, whiteTunnel);
                if (activeDashUsesHellTrail)
                    trailFadeTimer = TrailFadeDuration;
                hitNpcIndices.Clear();
            }
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (IsDashing && GetActiveProfile() is { Dash.CanRamEnemies: true })
            return false;

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    private void TickTransientVisuals()
    {
        if (readyPulseTimer > 0)
            readyPulseTimer--;

        if (!IsDashing && trailFadeTimer > 0)
        {
            trailFadeTimer--;
            if (trailPoints.Count > 2 && trailFadeTimer % 2 == 0)
                trailPoints.RemoveAt(0);
            if (trailFadeTimer == 0)
                trailPoints.Clear();
        }

        for (int i = activePortals.Count - 1; i >= 0; i--)
        {
            DashPortalFx p = activePortals[i];
            p.Age++;
            if (p.Age >= p.MaxAge) activePortals.RemoveAt(i);
            else activePortals[i] = p;
        }

        for (int i = activeImpacts.Count - 1; i >= 0; i--)
        {
            RamImpactFx imp = activeImpacts[i];
            imp.Age++;
            if (imp.Age >= imp.MaxAge) activeImpacts.RemoveAt(i);
            else activeImpacts[i] = imp;
        }
    }

    private void RecordTrailPoint(Vector2 worldPos)
    {
        if (trailPoints.Count >= MaxTrailPoints)
            trailPoints.RemoveAt(0);
        trailPoints.Add(worldPos);
    }

    private bool CanStartDash()
    {
        return Player.whoAmI == Main.myPlayer
            && !Player.mount.Active
            && !Player.pulley
            && !Player.frozen
            && !Player.stoned
            && !Player.webbed
            && Player.grappling[0] == -1;
    }

    private Vector2 ReadDashInput(bool allowDiagonals)
    {
        if (VectorOfPerditionKeybinds.DashKey is { JustPressed: true })
        {
            Vector2 held = Vector2.Zero;
            if (Player.controlUp) held.Y -= 1f;
            if (Player.controlDown) held.Y += 1f;
            if (Player.controlLeft) held.X -= 1f;
            if (Player.controlRight) held.X += 1f;

            if (held == Vector2.Zero)
                held.X = Player.direction;

            if (!allowDiagonals && held.X != 0f && held.Y != 0f)
                held.X = 0f;

            return Vector2.Normalize(held);
        }

        float heldX = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float heldY = (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f);

        if (Player.controlUp && Player.releaseUp && Player.doubleTapCardinalTimer[CardinalUp] < 15)
            return Vector2.Normalize(new Vector2(allowDiagonals ? heldX : 0f, -1f));
        if (Player.controlDown && Player.releaseDown && Player.doubleTapCardinalTimer[CardinalDown] < 15)
            return Vector2.Normalize(new Vector2(allowDiagonals ? heldX : 0f, 1f));
        if (Player.controlRight && Player.releaseRight && Player.doubleTapCardinalTimer[CardinalRight] < 15)
            return Vector2.Normalize(new Vector2(1f, allowDiagonals ? heldY : 0f));
        if (Player.controlLeft && Player.releaseLeft && Player.doubleTapCardinalTimer[CardinalLeft] < 15)
            return Vector2.Normalize(new Vector2(-1f, allowDiagonals ? heldY : 0f));

        return Vector2.Zero;
    }

    private void StartDash(Vector2 direction, VectorDashProfile cfg, VectorVisualProfile vis, float speed, bool whiteTunnel)
    {
        dashDirection = direction;
        dashTimer = whiteTunnel ? Math.Min(cfg.DashDurationTicks, 8) : cfg.DashDurationTicks;
        trailFadeTimer = 0;
        triggeredVerticalRamThisDash = false;
        activeDashUsesHellTrail = vis.UseHellTrail;
        hitNpcIndices.Clear();
        trailPoints.Clear();

        if (activeDashUsesHellTrail)
            RecordTrailPoint(Player.Center);

        Player.velocity = dashDirection * speed;
        Player.fallStart = (int)(Player.position.Y / 16f);

        bool isVertical = MathF.Abs(dashDirection.Y) > 0.5f;
        float aimRot = dashDirection.ToRotation();

        if (vis.UseHellTrail)
        {
            SoundEngine.PlaySound(
                isVertical
                    ? SoundID.Item74 with { Pitch = -0.25f, Volume = 0.85f }
                    : SoundID.Item71 with { Pitch = 0.15f, Volume = 0.8f },
                Player.Center);
        }
        else
        {
            SoundEngine.PlaySound(
                SoundID.Item71 with { Pitch = isVertical ? 0.05f : 0.30f, Volume = 0.55f },
                Player.Center);
        }

        if (!Main.dedServ)
        {
            activePortals.Add(new DashPortalFx
            {
                WorldPos = Player.Center - dashDirection * 8f,
                AimRotation = aimRot,
                Vertical = isVertical,
                FullHellVisual = vis.UseHellTrail,
                Seed = Main.rand.NextFloat(100f),
                Age = 0,
                MaxAge = vis.UseHellTrail ? (isVertical ? 22 : 16) : 14
            });

            if (vis.UseHellTrail)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Player.Center,
                    count: isVertical ? 14 : 8,
                    minSpeed: 8f,
                    maxSpeed: isVertical ? 22f : 16f,
                    glowColor: isVertical ? vis.CoreColor : vis.EdgeColor,
                    coreColor: new Color(255, 232, 195),
                    drag: 0.86f,
                    minLife: 16,
                    maxLife: 28,
                    lengthScale: isVertical ? 1.15f : 0.85f,
                    coneAngle: aimRot + MathHelper.Pi,
                    coneSpread: 1.05f
                );
            }
            else
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Player.Center - dashDirection * 6f,
                    count: 5,
                    minSpeed: 5f,
                    maxSpeed: 12f,
                    glowColor: vis.EdgeColor,
                    coreColor: vis.CoreColor,
                    drag: 0.84f,
                    minLife: 10,
                    maxLife: 18,
                    lengthScale: 0.58f,
                    coneAngle: aimRot + MathHelper.Pi,
                    coneSpread: 0.85f
                );

                Vector2 perp = new(-dashDirection.Y, dashDirection.X);
                for (int i = 0; i < vis.EmberBurstCount; i++)
                {
                    Vector2 vel = -dashDirection * Main.rand.NextFloat(3.5f, 8.5f)
                        + perp * Main.rand.NextFloat(-2.6f, 2.6f);
                    int dustType = HasFlawlessAdvance ? DustID.UltraBrightTorch : (i % 2 == 0 ? DustID.Torch : DustID.Smoke);
                    Dust d = Dust.NewDustPerfect(Player.Center, dustType, vel, 100, vis.CoreColor, Main.rand.NextFloat(0.9f, 1.3f));
                    d.noGravity = true;
                }
            }
        }
    }

    private void SpawnForwardDashParticles(VectorDashProfile cfg, VectorVisualProfile vis, float speed)
    {
        if (Main.dedServ) return;

        Vector2 noseWorld = Player.Center + dashDirection * 18f;
        Vector2 perp = new(-dashDirection.Y, dashDirection.X);
        float aimRot = dashDirection.ToRotation();
        bool isVertical = MathF.Abs(dashDirection.Y) > 0.5f;

        if (dashTimer % 2 == 0)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: noseWorld,
                count: isVertical ? 2 : 1,
                minSpeed: speed * 1.15f,
                maxSpeed: speed * 1.55f,
                glowColor: isVertical ? vis.CoreColor : vis.EdgeColor,
                coreColor: new Color(255, 236, 200),
                drag: 0.86f,
                minLife: 12,
                maxLife: 20,
                lengthScale: 0.72f,
                coneAngle: aimRot,
                coneSpread: 0.38f
            );
        }

        for (int i = 0; i < 2; i++)
        {
            Vector2 spawnPos = noseWorld + perp * Main.rand.NextFloat(-10f, 10f);
            Vector2 vel = dashDirection * Main.rand.NextFloat(speed * 1.05f, speed * 1.45f)
                + perp * Main.rand.NextFloat(-3.2f, 3.2f);

            int dustType = i == 0 ? DustID.Torch : DustID.CrimsonTorch;
            Color tint = i == 0 ? vis.CoreColor : vis.EdgeColor;

            Dust d = Dust.NewDustPerfect(spawnPos, dustType, vel, 80, tint, Main.rand.NextFloat(0.95f, 1.35f));
            d.noGravity = true;
            d.fadeIn = 0.6f;
        }
    }

    private void SpawnAshenBackwardTrailDust(VectorVisualProfile vis)
    {
        if (Main.dedServ || dashTimer % 2 != 0) return;

        Vector2 perp = new(-dashDirection.Y, dashDirection.X);
        Vector2 spawnPos = Player.Center - dashDirection * 8f + perp * Main.rand.NextFloat(-8f, 8f);
        Vector2 vel = -dashDirection * Main.rand.NextFloat(2.2f, 5.2f) + perp * Main.rand.NextFloat(-1.2f, 1.2f);

        int dustType = HasFlawlessAdvance ? DustID.UltraBrightTorch : DustID.Torch;
        Dust d = Dust.NewDustPerfect(spawnPos, dustType, vel, 110, vis.CoreColor, Main.rand.NextFloat(0.8f, 1.15f));
        d.noGravity = true;
    }

    private void ProcessRamCollisions(VectorDashProfile cfg, VectorVisualProfile vis)
    {
        Rectangle ramBox = Player.Hitbox;
        ramBox.Inflate(cfg.HitboxInflation, cfg.HitboxInflation);

        bool isVertical = MathF.Abs(dashDirection.Y) > 0.5f;
        int hitDir = MathF.Abs(dashDirection.X) > 0.1f ? Math.Sign(dashDirection.X) : Player.direction;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.CountsAsACritter)
                continue;

            if (hitNpcIndices.Contains(i) || !ramBox.Intersects(npc.Hitbox))
                continue;

            hitNpcIndices.Add(i);

            Player.SetImmuneTimeForAllTypes(cfg.RamImmuneTicks);

            DamageClass bestClass = GetBestDamageClass();
            int finalDamage = (int)Player.GetTotalDamage(bestClass).ApplyTo(cfg.BaseRamDamage);
            bool crit = Main.rand.NextFloat(100f) < Player.GetTotalCritChance(bestClass);

            NPC.HitInfo hit = npc.CalculateHitInfo(finalDamage, hitDir, crit, 6f, bestClass, true, Player.luck);
            npc.StrikeNPC(hit);

            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendStrikeNPC(npc, hit);

            if (isVertical)
            {
                triggeredVerticalRamThisDash = true;
                npc.AddBuff(ModContent.BuffType<ShatteredShellDebuff>(), cfg.ShatteredShellTicks);

                if (Player.wingTimeMax > 0)
                {
                    float restore = Player.wingTimeMax * cfg.WingFlightRestoreFraction;
                    Player.wingTime = MathF.Min(Player.wingTimeMax, Player.wingTime + restore);
                }

                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.35f, Volume = 0.75f }, npc.Center);
            }
            else
            {
                SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.2f, Volume = 0.7f }, npc.Center);
            }

            if (!Main.dedServ)
            {
                activeImpacts.Add(new RamImpactFx
                {
                    WorldPos = npc.Center,
                    AxisRotation = dashDirection.ToRotation(),
                    VerticalBurst = isVertical,
                    Seed = Main.rand.NextFloat(100f),
                    Age = 0,
                    MaxAge = isVertical ? 24 : 15
                });

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: npc.Center,
                    count: isVertical ? 22 : 10,
                    minSpeed: 10f,
                    maxSpeed: isVertical ? 28f : 18f,
                    glowColor: vis.EdgeColor,
                    coreColor: isVertical ? new Color(255, 236, 200) : vis.CoreColor,
                    drag: 0.85f,
                    minLife: 18,
                    maxLife: 32,
                    lengthScale: isVertical ? 1.35f : 0.9f
                );
            }
        }
    }

    private DamageClass GetBestDamageClass()
    {
        DamageClass best = DamageClass.Generic;
        float bestMult = Player.GetTotalDamage(DamageClass.Generic).ApplyTo(100f);

        for (int i = 0; i < DamageClassLoader.DamageClassCount; i++)
        {
            DamageClass dc = DamageClassLoader.GetDamageClass(i);
            if (dc == DamageClass.Default || dc == DamageClass.Generic)
                continue;

            float mult = Player.GetTotalDamage(dc).ApplyTo(100f);
            if (mult > bestMult)
            {
                bestMult = mult;
                best = dc;
            }
        }

        return best;
    }

    internal void DrawVisuals(SpriteBatch sb)
    {
        var profile = GetActiveProfile() ?? VectorOfPerditionProfile.Default;
        var vis = profile.Visual;

        Color obsidian = new(14, 2, 6);
        Color crimson = vis.EdgeColor;
        Color magma = vis.CoreColor;
        Color hotCore = new(255, 232, 195);
        float time = Main.GlobalTimeWrappedHourly;

        for (int i = 0; i < activePortals.Count; i++)
        {
            DashPortalFx p = activePortals[i];
            float t = p.Age / (float)p.MaxAge;
            float open = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.20f, 0f, 1f));
            float fade = MathF.Pow(1f - t, 1.35f);
            Vector2 screenPos = p.WorldPos - Main.screenPosition;

            if (!p.FullHellVisual)
            {
                var modestSeal = new EffectDrawing.OccultSealProfile(
                    Foreshorten: 0.40f,
                    FlashIntensity: 0.45f,
                    FlashScaleMult: 1.4f,
                    RingThickness: 1.8f,
                    PentagramThickness: 1.6f
                );

                EffectDrawing.DrawOccultPentagramSeal(
                    sb: sb,
                    screenCenter: screenPos,
                    radiusPx: MathHelper.Lerp(18f, 34f, open),
                    aimRotation: p.AimRotation,
                    spinRotation: time * 2.4f + p.Seed,
                    opacity: fade * 0.80f,
                    darkColor: obsidian,
                    crimsonColor: crimson,
                    coreColor: magma,
                    flashProgress: Math.Clamp(1f - t * 4f, 0f, 1f),
                    profile: modestSeal
                );
                continue;
            }

            if (p.Vertical)
            {
                EffectDrawing.DrawDimensionalTear(
                    worldCenter: p.WorldPos,
                    rotation: p.AimRotation + MathHelper.PiOver2,
                    lengthPx: MathHelper.Lerp(64f, 155f, open),
                    widthPx: 38f * fade,
                    openProgress: fade,
                    seed: p.Seed,
                    abyssColor: obsidian,
                    nebulaColor: crimson,
                    rimColor: magma,
                    intensity: 1.25f * fade
                );
            }

            float radius = MathHelper.Lerp(26f, p.Vertical ? 64f : 48f, open);
            float flash = Math.Clamp(1f - t * 3.5f, 0f, 1f);

            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: screenPos,
                radiusPx: radius,
                aimRotation: p.AimRotation,
                spinRotation: time * 4.5f + p.Seed,
                opacity: fade,
                darkColor: obsidian,
                primaryColor: crimson,
                coreColor: magma,
                foreshorten: 0.34f,
                flashProgress: flash,
                isFrontRing: false
            );

            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: screenPos + p.AimRotation.ToRotationVector2() * (10f * open),
                radiusPx: radius,
                aimRotation: p.AimRotation,
                spinRotation: -time * 5.2f,
                opacity: fade * 0.9f,
                darkColor: obsidian,
                primaryColor: magma,
                coreColor: hotCore,
                foreshorten: 0.34f,
                flashProgress: flash,
                isFrontRing: true
            );
        }

        if (trailPoints.Count >= 2)
        {
            float trailAlpha = IsDashing ? 1f : (trailFadeTimer / (float)TrailFadeDuration);
            bool isVertical = MathF.Abs(dashDirection.Y) > 0.5f;
            ReadOnlySpan<Vector2> span = CollectionsMarshal.AsSpan(trailPoints);

            DrawSoftDiffusedBeamGlow(sb, span, isVertical, crimson, magma, hotCore, trailAlpha, time);

            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: span,
                maxWidthPx: isVertical ? 54f : 42f,
                darkColor: new Color(46, 5, 16),
                primaryColor: crimson,
                coreColor: magma,
                scrollSpeed: 4.8f,
                turbulence: 1.15f,
                opacity: 0.58f * trailAlpha,
                taperStart: true,
                taperEnd: true,
                startWidthScale: 1.65f,
                endWidthScale: 0.14f
            );

            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: span,
                maxWidthPx: isVertical ? 26f : 20f,
                darkColor: crimson,
                primaryColor: magma,
                coreColor: hotCore,
                scrollSpeed: 7.2f,
                turbulence: 0.85f,
                opacity: 0.82f * trailAlpha,
                taperStart: true,
                taperEnd: true,
                startWidthScale: 1.55f,
                endWidthScale: 0.12f
            );

            if (trailPoints.Count >= 3)
            {
                EffectDrawing.DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: trailPoints[0] - Main.screenPosition,
                    endScreenPos: trailPoints[^1] - Main.screenPosition,
                    seed: MathF.Floor(time * 28f) * 3.7f + Player.whoAmI * 11f,
                    thicknessPx: isVertical ? 3.2f : 2.4f,
                    maxDisplacementPx: isVertical ? 22f : 15f,
                    opacity: 0.82f * trailAlpha,
                    darkShadowColor: obsidian,
                    primaryGlowColor: isVertical ? magma : crimson,
                    coreColor: hotCore,
                    spawnBranches: isVertical
                );
            }
        }

        if (IsDashing && activeDashUsesHellTrail)
        {
            Vector2 centerScreen = Player.Center - Main.screenPosition;
            float dirAngle = dashDirection.ToRotation();
            bool isVertical = MathF.Abs(dashDirection.Y) > 0.5f;

            Texture2D needle = EffectDrawing.ElongatedNeedleRay;
            Vector2 needleOrigin = new(0f, needle.Height * 0.5f);
            Vector2 nosePos = centerScreen + dashDirection * 12f;

            sb.Draw(needle, nosePos, null, EffectDrawing.Surface(obsidian, 0.85f),
                dirAngle, needleOrigin, new Vector2(58f / needle.Width, 26f / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, nosePos, null, EffectDrawing.Emission(crimson, 0.95f),
                dirAngle, needleOrigin, new Vector2(52f / needle.Width, 18f / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, nosePos, null, EffectDrawing.Emission(hotCore, 1.0f),
                dirAngle, needleOrigin, new Vector2(40f / needle.Width, 7f / needle.Height), SpriteEffects.None, 0f);

            EffectDrawing.DrawBlackCrimsonStar(
                sb: sb,
                screenCenter: centerScreen,
                rotation: dirAngle,
                mainLengthPx: isVertical ? 76f : 60f,
                crossLengthPx: isVertical ? 48f : 38f,
                thicknessPx: isVertical ? 11f : 8.5f,
                intensity: 0.95f,
                outerGlowColor: crimson,
                rimColor: magma
            );
        }

        for (int i = 0; i < activeImpacts.Count; i++)
        {
            RamImpactFx imp = activeImpacts[i];
            float t = imp.Age / (float)imp.MaxAge;
            float fade = MathF.Pow(1f - t, 1.3f);
            Vector2 screenPos = imp.WorldPos - Main.screenPosition;

            if (imp.VerticalBurst)
            {
                EffectDrawing.DrawDimensionalTear(
                    worldCenter: imp.WorldPos,
                    rotation: imp.AxisRotation,
                    lengthPx: MathHelper.Lerp(110f, 240f, MathF.Sqrt(t)),
                    widthPx: 52f * fade,
                    openProgress: fade,
                    seed: imp.Seed,
                    abyssColor: obsidian,
                    nebulaColor: crimson,
                    rimColor: magma,
                    intensity: 1.35f * fade
                );

                EffectDrawing.DrawSapphireRays(
                    sb: sb,
                    screenPos: screenPos,
                    diameterPx: MathHelper.Lerp(140f, 340f, 1f - MathF.Pow(1f - t, 2.5f)),
                    rotation: imp.AxisRotation + t * 1.4f,
                    outerColor: obsidian,
                    innerColor: crimson,
                    coreColor: magma,
                    intensity: 1.25f * fade,
                    rayDensity: 1.35f
                );

                EffectDrawing.DrawSeraphicRiftSlash(
                    screenCenter: screenPos,
                    rotation: imp.AxisRotation,
                    progress: t,
                    lengthPx: 320f,
                    thicknessPx: 68f,
                    darkColor: obsidian,
                    primaryColor: crimson,
                    secondaryColor: magma,
                    coreColor: hotCore,
                    intensity: 1.25f
                );
            }

            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            float ringDiam = MathHelper.Lerp(32f, imp.VerticalBurst ? 220f : 135f, 1f - MathF.Pow(1f - t, 2.4f));
            sb.Draw(ring, screenPos, null, EffectDrawing.Emission(imp.VerticalBurst ? magma : crimson, 0.90f * fade),
                imp.Seed + t * 2f, ring.Size() * 0.5f, ringDiam / ring.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: screenPos,
                forwardRotation: imp.AxisRotation,
                progress: t,
                maxLengthPx: imp.VerticalBurst ? 240f : 145f,
                maxThicknessPx: imp.VerticalBurst ? 24f : 15f,
                darkColor: obsidian,
                glowColor: imp.VerticalBurst ? magma : crimson,
                coreColor: hotCore,
                opacity: 1.0f,
                crossRatio: imp.VerticalBurst ? 0.58f : 0.42f
            );
        }

        if (readyPulseTimer > 0 && readyPulseDuration > 0)
        {
            float t = 1f - (readyPulseTimer / (float)readyPulseDuration);
            float ease = 1f - MathF.Pow(1f - Math.Clamp(t / 0.35f, 0f, 1f), 2.5f);
            float fade = MathF.Pow(1f - t, 1.3f);
            Vector2 center = Player.Center - Main.screenPosition;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;

            if (!vis.UseHellTrail)
            {
                sb.Draw(ring, center, null, EffectDrawing.Emission(magma, 0.48f * fade),
                    0f, ring.Size() * 0.5f, MathHelper.Lerp(22f, 52f, ease) / ring.Width, SpriteEffects.None, 0f);
                return;
            }

            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 starOrigin = star.Size() * 0.5f;

            float vLen = MathHelper.Lerp(36f, 92f, ease);
            float hLen = MathHelper.Lerp(26f, 64f, ease);
            float thick = 10f * (1f - t * 0.45f);

            sb.Draw(ring, center, null, EffectDrawing.Emission(crimson, 0.72f * fade),
                0f, ring.Size() * 0.5f, MathHelper.Lerp(32f, 74f, ease) / ring.Width, SpriteEffects.None, 0f);

            sb.Draw(star, center, null, EffectDrawing.Emission(magma, 0.95f * fade),
                MathHelper.PiOver2, starOrigin, new Vector2(vLen / star.Width, thick / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, center, null, EffectDrawing.Emission(hotCore, 0.95f * fade),
                MathHelper.PiOver2, starOrigin, new Vector2((vLen * 0.78f) / star.Width, (thick * 0.4f) / star.Height), SpriteEffects.None, 0f);

            sb.Draw(star, center, null, EffectDrawing.Emission(crimson, 0.90f * fade),
                0f, starOrigin, new Vector2(hLen / star.Width, (thick * 0.85f) / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, center, null, EffectDrawing.Emission(hotCore, 0.85f * fade),
                0f, starOrigin, new Vector2((hLen * 0.75f) / star.Width, (thick * 0.35f) / star.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawSoftDiffusedBeamGlow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> worldPoints,
        bool isVertical,
        Color crimson,
        Color magma,
        Color hotCore,
        float alpha,
        float time)
    {
        if (worldPoints.Length < 2 || alpha <= 0.01f)
            return;

        Vector2 startScreen = worldPoints[0] - Main.screenPosition;
        Vector2 endScreen = worldPoints[^1] - Main.screenPosition;
        Vector2 spanVec = endScreen - startScreen;
        float totalLen = spanVec.Length();
        if (totalLen < 2f)
            return;

        float beamRot = spanVec.ToRotation();
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;

        Vector2 baseCenter = Vector2.Lerp(startScreen, endScreen, 0.30f);
        Vector2 tipCenter = Vector2.Lerp(startScreen, endScreen, 0.68f);
        float baseWidth = isVertical ? 185f : 148f;
        float tipWidth = isVertical ? 84f : 68f;

        sb.Draw(bloom, baseCenter, null, EffectDrawing.Emission(crimson, 0.36f * alpha),
            beamRot, bloomOrigin, new Vector2((totalLen * 0.92f) / bloom.Width, baseWidth / bloom.Height),
            SpriteEffects.None, 0f);

        sb.Draw(bloom, baseCenter, null, EffectDrawing.Emission(magma, 0.30f * alpha),
            beamRot, bloomOrigin, new Vector2((totalLen * 0.78f) / bloom.Width, (baseWidth * 0.56f) / bloom.Height),
            SpriteEffects.None, 0f);

        sb.Draw(bloom, tipCenter, null, EffectDrawing.Emission(magma, 0.24f * alpha),
            beamRot, bloomOrigin, new Vector2((totalLen * 0.74f) / bloom.Width, tipWidth / bloom.Height),
            SpriteEffects.None, 0f);

        int nodeCount = Math.Clamp((int)(totalLen / 95f) + 1, 2, 4);
        Color deepCrimson = new(72, 6, 20);

        for (int i = 0; i < nodeCount; i++)
        {
            float u = (i + 0.35f) / nodeCount;
            Vector2 nodeScreen = Vector2.Lerp(startScreen, endScreen, u);
            float coneScale = MathHelper.Lerp(1.28f, 0.52f, u);
            float diam = (isVertical ? 175f : 142f) * coneScale;
            float spin = beamRot + time * (i % 2 == 0 ? 0.65f : -0.55f) + i * 1.37f;

            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: nodeScreen,
                diameterPx: diam,
                rotation: spin,
                outerColor: deepCrimson,
                innerColor: crimson,
                coreColor: magma,
                intensity: (isVertical ? 0.42f : 0.34f) * alpha * MathHelper.Lerp(1.05f, 0.65f, u),
                rayDensity: 0.90f,
                coreRadius: 0.24f
            );
        }

        float headDiam = isVertical ? 112f : 92f;
        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: endScreen,
            diameterPx: headDiam,
            rotation: beamRot - time * 1.1f,
            outerColor: deepCrimson,
            innerColor: magma,
            coreColor: hotCore,
            intensity: (isVertical ? 0.46f : 0.38f) * alpha,
            rayDensity: 1.05f,
            coreRadius: 0.18f
        );
    }
}

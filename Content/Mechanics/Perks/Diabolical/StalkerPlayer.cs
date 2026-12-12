#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class StalkerPlayer : ModPlayer
{
    public enum ArbiterState
    {
        Dormant = 0,
        Stalking = 1,
        Windup = 2,
        Swinging = 3
    }

    public bool HasStalkerPerk =>
        Player.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(StalkerPerk)) > 0;

    public int Marks { get; private set; }
    public int CombatTicks { get; private set; }
    public bool IsInCombat => CombatTicks > 0;

    public ArbiterState State { get; private set; } = ArbiterState.Dormant;
    public Vector2 ArbiterWorldPos { get; private set; }
    public Vector2 ArbiterVelocity { get; private set; }
    public float ArbiterFacing { get; private set; } = 1f;
    public float AimAngle { get; private set; }
    public float ManifestAlpha { get; private set; }
    public float HitFlash { get; private set; }
    public int StateTimer { get; private set; }
    public int SwingCooldown { get; private set; }
    public int SwingDirection { get; private set; } = 1;
    private bool _hitRegisteredThisSwing;

    /// <summary>
    /// Мировая точка хвата косы у вытянутого рукава (единая для визуала и хитбокса).
    /// </summary>
    public Vector2 ScytheGripWorldPos => ArbiterWorldPos + new Vector2(22f * ArbiterFacing, -4f);

    /// <summary>
    /// Текущий угол лезвия косы во время взмаха (совпадает с дугой DrawShadowMeleeSlash).
    /// </summary>
    public float CurrentScytheAngle
    {
        get
        {
            float p = SwingProgress;
            float ease = 1f - MathF.Pow(1f - p, 2.2f);
            const float halfArc = 1.95f;
            return (AimAngle - SwingDirection * halfArc) + SwingDirection * (halfArc * 2f * ease);
        }
    }

    public float SwingProgress
    {
        get
        {
            if (State != ArbiterState.Swinging)
                return 0f;

            int dur = Math.Max(1, StalkerPerk.DefaultProfile.SwingDurationTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    public float WindupProgress
    {
        get
        {
            if (State != ArbiterState.Windup)
                return 0f;

            int dur = Math.Max(1, StalkerPerk.DefaultProfile.WindupTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    public override void OnEnterWorld()
    {
        ResetCombatState(immediate: true);
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        ResetCombatState(immediate: true);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasStalkerPerk && !Player.dead)
            RefreshCombatTimer();
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasStalkerPerk && !target.friendly && target.lifeMax > 5)
            RefreshCombatTimer();
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasStalkerPerk && !target.friendly && target.lifeMax > 5)
            RefreshCombatTimer();
    }

    public override void PostUpdateEquips()
    {
        if (!HasStalkerPerk || Marks <= 0)
            return;

        StalkerProfile profile = StalkerPerk.DefaultProfile;
        int clampedMarks = Math.Clamp(Marks, 0, profile.LethalMarkCount - 1);

        Player.endurance += clampedMarks * profile.DamageReductionPerMark;

        float speedBonus = clampedMarks * profile.MoveSpeedPerMark;
        Player.moveSpeed += speedBonus;
        Player.runAcceleration *= 1f + speedBonus;
        Player.maxRunSpeed *= 1f + speedBonus;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        if (!HasStalkerPerk || Marks <= 0)
            return;

        StalkerProfile profile = StalkerPerk.DefaultProfile;
        int clampedMarks = Math.Clamp(Marks, 0, profile.LethalMarkCount - 1);
        damage *= 1f + clampedMarks * profile.DamagePerMark;
    }

    public override float UseTimeMultiplier(Item item)
    {
        if (!HasStalkerPerk || Marks <= 0)
            return 1f;

        StalkerProfile profile = StalkerPerk.DefaultProfile;
        int clampedMarks = Math.Clamp(Marks, 0, profile.LethalMarkCount - 1);
        return 1f / (1f + clampedMarks * profile.AttackSpeedPerMark);
    }

    public override float UseAnimationMultiplier(Item item)
    {
        if (!HasStalkerPerk || Marks <= 0)
            return 1f;

        StalkerProfile profile = StalkerPerk.DefaultProfile;
        int clampedMarks = Math.Clamp(Marks, 0, profile.LethalMarkCount - 1);
        return 1f / (1f + clampedMarks * profile.AttackSpeedPerMark);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!HasStalkerPerk)
            return;

        if (Marks == 0)
            modifiers.IncomingDamageMultiplier *= 1f + StalkerPerk.DefaultProfile.ZeroMarksIncomingDamagePenalty;
    }

    public override void PostUpdate()
    {
        if (!HasStalkerPerk || Player.dead || !Player.active)
        {
            ResetCombatState(immediate: false);
            return;
        }

        StalkerProfile profile = StalkerPerk.DefaultProfile;

        if (IsAnyBossActive())
            CombatTicks = Math.Max(CombatTicks, 90);
        else if (CombatTicks > 0)
            CombatTicks--;

        if (CombatTicks <= 0)
        {
            Marks = 0;
            State = ArbiterState.Dormant;
            StateTimer = 0;
            SwingCooldown = 0;
            _hitRegisteredThisSwing = false;
            ArbiterVelocity *= 0.88f;
            ArbiterWorldPos += ArbiterVelocity;
            ManifestAlpha = MathHelper.Lerp(ManifestAlpha, 0f, 0.08f);
            HitFlash = MathHelper.Lerp(HitFlash, 0f, 0.18f);

            if (ManifestAlpha > 0.02f)
                SubmitLocalizedEntityWarp();

            return;
        }

        if (State == ArbiterState.Dormant)
        {
            State = ArbiterState.Stalking;
            StateTimer = 0;
            SwingCooldown = 36;
            _hitRegisteredThisSwing = false;
            Vector2 spawnOffset = new(-Player.direction * profile.SpawnDistancePx, -96f);
            ArbiterWorldPos = Player.MountedCenter + spawnOffset;
            ArbiterVelocity = Vector2.Zero;
            ArbiterFacing = Player.direction;
        }

        Vector2 toPlayer = Player.MountedCenter - ArbiterWorldPos;
        float dist = toPlayer.Length();
        if (dist > profile.TeleportSnapDistancePx)
        {
            Vector2 dirFromPlayer = (-toPlayer).SafeNormalize(new Vector2(-Player.direction, -0.25f));
            ArbiterWorldPos = Player.MountedCenter + dirFromPlayer * (profile.SpawnDistancePx * 1.15f);
            ArbiterVelocity = Vector2.Zero;
            toPlayer = Player.MountedCenter - ArbiterWorldPos;
            dist = toPlayer.Length();
        }

        ManifestAlpha = MathHelper.Lerp(ManifestAlpha, 1f, 0.075f);
        HitFlash = MathHelper.Lerp(HitFlash, 0f, 0.16f);
        if (SwingCooldown > 0)
            SwingCooldown--;

        Vector2 dirToPlayer = toPlayer.SafeNormalize(Vector2.UnitX);
        if (State != ArbiterState.Swinging)
        {
            AimAngle = dirToPlayer.ToRotation();
            if (MathF.Abs(dirToPlayer.X) > 0.08f)
                ArbiterFacing = MathF.Sign(dirToPlayer.X);
        }

        StepArbiterStateMachine(profile, dirToPlayer, dist);
        SubmitLocalizedEntityWarp();
    }

    private void SubmitLocalizedEntityWarp()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || ManifestAlpha <= 0.02f)
            return;

        StalkerVisualProfile visual = StalkerPerk.DefaultVisualProfile;
        if (visual.LocalWarpRadiusPx <= 4f)
            return;

        float swingBoost = State == ArbiterState.Swinging
            ? MathF.Sin(SwingProgress * MathHelper.Pi)
            : (State == ArbiterState.Windup ? WindupProgress * 0.45f : 0f);

        Vector2 sinkWorldCenter = ArbiterWorldPos + visual.EffectiveWarpOffset;

        float screenHeight = Math.Max(360f, Main.screenHeight);
        float uvRadius = MathHelper.Clamp(visual.LocalWarpRadiusPx / screenHeight, 0.04f, 0.65f);

        float fisheyeStrength = (visual.ReverseFisheyeBase + visual.ReverseFisheyeSwingBonus * swingBoost) * ManifestAlpha;
        if (MathF.Abs(fisheyeStrength) > 0.004f)
        {
            ScreenPostProcessSystem.TriggerFisheye(
                worldCenter: sinkWorldCenter,
                strength: fisheyeStrength,
                radius: uvRadius,
                decay: 0.28f
            );
        }

        float warpStrength = visual.VortexWarpStrength * (1f + 0.35f * swingBoost) * ManifestAlpha;
        if (warpStrength > 0.005f)
        {
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: sinkWorldCenter,
                strength: warpStrength,
                powerScale: visual.VortexPowerScale,
                maxRadius: uvRadius,
                chroma: visual.VortexChromaStrength * ManifestAlpha,
                rise: 0.35f,
                fall: 0.22f
            );
        }
    }

    private void StepArbiterStateMachine(StalkerProfile profile, Vector2 dirToPlayer, float dist)
    {
        switch (State)
        {
            case ArbiterState.Stalking:
            {
                float speedT = MathHelper.Clamp((dist - 220f) / 560f, 0f, 1f);
                float desiredSpeed = dist < 210f
                    ? profile.CloseStalkSpeedPx
                    : MathHelper.Lerp(profile.BaseMoveSpeedPx, profile.MaxCatchupSpeedPx, speedT);

                float hoverY = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.55f;
                Vector2 targetVel = dirToPlayer * desiredSpeed + new Vector2(0f, hoverY);
                ArbiterVelocity = Vector2.Lerp(ArbiterVelocity, targetVel, 0.075f);
                ArbiterWorldPos += ArbiterVelocity;

                if (dist <= profile.SwingTriggerRangePx && SwingCooldown <= 0)
                {
                    State = ArbiterState.Windup;
                    StateTimer = 0;
                    _hitRegisteredThisSwing = false;
                    SwingDirection = ArbiterFacing >= 0f ? 1 : -1;
                }
                break;
            }

            case ArbiterState.Windup:
            {
                StateTimer++;
                Vector2 pullBack = -dirToPlayer * 1.25f;
                ArbiterVelocity = Vector2.Lerp(ArbiterVelocity, pullBack, 0.16f);
                ArbiterWorldPos += ArbiterVelocity;
                HitFlash = Math.Max(HitFlash, WindupProgress * 0.65f);

                if (StateTimer >= profile.WindupTicks)
                {
                    State = ArbiterState.Swinging;
                    StateTimer = 0;
                    _hitRegisteredThisSwing = false;
                    ArbiterVelocity = dirToPlayer * 6.4f;

                    if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.75f, Pitch = -0.35f }, ArbiterWorldPos);
                }
                break;
            }

            case ArbiterState.Swinging:
            {
                StateTimer++;
                ArbiterVelocity *= 0.86f;
                ArbiterWorldPos += ArbiterVelocity;

                if (!_hitRegisteredThisSwing &&
                    StateTimer >= profile.SwingActiveStartTick &&
                    StateTimer <= profile.SwingActiveEndTick)
                {
                    TryApplyStrokeMark(profile);
                }

                if (StateTimer >= profile.SwingDurationTicks)
                {
                    State = ArbiterState.Stalking;
                    StateTimer = 0;
                    _hitRegisteredThisSwing = false;
                    SwingCooldown = profile.SwingCooldownTicks;
                }
                break;
            }
        }
    }

    private void TryApplyStrokeMark(StalkerProfile profile)
    {
        // Проверяем пересечение реального лезвия косы (от рукава на ScytheLengthPx) с хитбоксом игрока
        Vector2 bladeStart = ScytheGripWorldPos;
        Vector2 bladeDir = CurrentScytheAngle.ToRotationVector2();
        Vector2 bladeEnd = bladeStart + bladeDir * profile.ScytheLengthPx;

        float collisionPoint = 0f;
        bool bladeHitsPlayer = Collision.CheckAABBvLineCollision(
            Player.Hitbox.TopLeft(),
            Player.Hitbox.Size(),
            bladeStart,
            bladeEnd,
            profile.ScytheBladeWidthPx,
            ref collisionPoint
        );

        if (!bladeHitsPlayer)
            return;

        _hitRegisteredThisSwing = true;
        Marks = Math.Min(profile.LethalMarkCount, Marks + 1);
        HitFlash = 1.0f;

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit54 with { Volume = 0.85f, Pitch = -0.25f + Marks * 0.08f }, Player.Center);

            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                Player.MountedCenter,
                AimAngle.ToRotationVector2(),
                strength: 6.5f + Marks * 1.1f,
                vibrationCyclesPerSecond: 18f,
                frames: 12
            ));

            ScreenPostProcessSystem.TriggerBlackFlash(
                Player.MountedCenter,
                angle: AimAngle,
                intensity: 0.68f + Marks * 0.05f,
                durationTicks: 11
            );

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.MountedCenter,
                count: 10 + Marks * 3,
                minSpeed: 9f,
                maxSpeed: 19f,
                glowColor: new Color(235, 22, 54),
                coreColor: new Color(255, 210, 218),
                drag: 0.87f,
                minLife: 18,
                maxLife: 28,
                lengthScale: 0.85f
            );
        }

        if (Marks >= profile.LethalMarkCount)
            ExecuteFifthStroke();
    }

    private void ExecuteFifthStroke()
    {
        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerNuclearBw(
                Player.MountedCenter,
                strength: 1.0f,
                contrast: 4.5f,
                flashBoost: 0.55f,
                invert: true,
                decay: 0.16f
            );

            EffectDrawing.SpawnWhipCrackPentagram(
                Player.MountedCenter,
                radius: 96f,
                durationTicks: 24
            );

            SoundEngine.PlaySound(SoundID.NPCDeath52 with { Volume = 1.0f, Pitch = -0.4f }, Player.Center);
        }

        Marks = 0;
        CombatTicks = 0;
        State = ArbiterState.Dormant;
        _hitRegisteredThisSwing = false;

        Player.KillMe(
            PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{Player.name} fell to the Fifth Stroke.")),
            999999.0,
            0
        );
    }

    public void RefreshCombatTimer()
    {
        CombatTicks = Math.Max(CombatTicks, StalkerPerk.DefaultProfile.CombatTimeoutTicks);
    }

    private void ResetCombatState(bool immediate)
    {
        Marks = 0;
        CombatTicks = 0;
        State = ArbiterState.Dormant;
        StateTimer = 0;
        SwingCooldown = 0;
        _hitRegisteredThisSwing = false;
        if (immediate)
        {
            ManifestAlpha = 0f;
            HitFlash = 0f;
            ArbiterVelocity = Vector2.Zero;
        }
    }

    private static bool IsAnyBossActive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && (npc.boss || npc.type == NPCID.EaterofWorldsHead))
                return true;
        }

        return false;
    }
}
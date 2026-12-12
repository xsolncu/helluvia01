#nullable enable
using System;
using System.Collections.Generic;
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

public sealed class ZenithMeridianPlayer : ModPlayer
{
    public enum MeridianState
    {
        Cooldown = 0,
        Telegraph = 1,
        Active = 2
    }

    private readonly struct DamageSample
    {
        public readonly uint Tick;
        public readonly int Damage;

        public DamageSample(uint tick, int damage)
        {
            Tick = tick;
            Damage = damage;
        }
    }

    private readonly List<DamageSample> _recentHits = new(128);
    private bool _isDealingBeamDamage;

    public bool HasZenithMeridianPerk =>
        Player.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(ZenithMeridianPerk)) > 0;

    public MeridianState State { get; private set; } = MeridianState.Cooldown;
    public int StateTimer { get; private set; }
    public int CombatTicks { get; private set; }

    public float BeamWorldX { get; private set; }
    public float BeamFocusWorldY { get; private set; }
    public float LastBeamWorldX { get; private set; }

    public float TelegraphProgress
    {
        get
        {
            if (State != MeridianState.Telegraph)
                return 0f;

            int dur = Math.Max(1, ZenithMeridianPerk.DefaultProfile.TelegraphTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    public float ActiveProgress
    {
        get
        {
            if (State != MeridianState.Active)
                return 0f;

            int dur = Math.Max(1, ZenithMeridianPerk.DefaultProfile.ActiveDurationTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    /// <summary>
    /// Плавная огибающая яркости и силы луча (быстрое раскрытие в первые 12% времени, удержание и плавное затухание).
    /// </summary>
    public float ActiveEnvelope
    {
        get
        {
            if (State != MeridianState.Active)
                return 0f;

            float t = ActiveProgress;
            float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.12f, 0f, 1f));
            float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.84f) / 0.16f, 0f, 1f));
            return fadeIn * fadeOut;
        }
    }

    public Vector2 ImpactWorldPos => new(BeamWorldX, BeamFocusWorldY);

    public override void OnEnterWorld()
    {
        ResetState();
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        ResetState();
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasZenithMeridianPerk && !Player.dead)
            RefreshCombat();
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HasZenithMeridianPerk || _isDealingBeamDamage || target.friendly || target.lifeMax <= 5)
            return;

        RefreshCombat();
        RecordWeaponDamage(damageDone);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HasZenithMeridianPerk || _isDealingBeamDamage || target.friendly || target.lifeMax <= 5)
            return;

        RefreshCombat();
        RecordWeaponDamage(damageDone);
    }

    public override void PostUpdate()
    {
        PruneOldDamageSamples();

        if (!HasZenithMeridianPerk || Player.dead || !Player.active)
        {
            ResetState();
            return;
        }

        ZenithMeridianProfile profile = ZenithMeridianPerk.DefaultProfile;

        if (IsAnyBossActive())
            CombatTicks = Math.Max(CombatTicks, 90);
        else if (CombatTicks > 0)
            CombatTicks--;

        bool inCombat = CombatTicks > 0;

        switch (State)
        {
            case MeridianState.Cooldown:
            {
                if (!inCombat)
                {
                    StateTimer = Math.Min(StateTimer, profile.CooldownTicks - 30);
                    return;
                }

                StateTimer++;
                if (StateTimer >= profile.CooldownTicks)
                {
                    StartTelegraph();
                }
                break;
            }

            case MeridianState.Telegraph:
            {
                StateTimer++;
                UpdateBeamTracking(lerpSpeed: 0.24f);

                if (StateTimer >= profile.TelegraphTicks)
                {
                    ActivateBeam();
                }
                break;
            }

            case MeridianState.Active:
            {
                StateTimer++;
                LastBeamWorldX = BeamWorldX;
                UpdateBeamTracking(lerpSpeed: profile.TrackingLerp);

                if (StateTimer % profile.HitIntervalTicks == 0)
                {
                    ApplyBeamTickEffects(profile);
                }

                if (!Main.dedServ && Player.whoAmI == Main.myPlayer &&
                    StateTimer % profile.ScorchCrackIntervalTicks == 0)
                {
                    ScreenPostProcessSystem.AddScorchCrack(ImpactWorldPos, scale: 1.05f, lifeTicks: 240);
                }

                SubmitLocalImpactWarp();

                if (StateTimer >= profile.ActiveDurationTicks)
                {
                    State = MeridianState.Cooldown;
                    StateTimer = 0;
                }
                break;
            }
        }
    }

    private void StartTelegraph()
    {
        State = MeridianState.Telegraph;
        StateTimer = 0;

        Vector2 initialTarget = Player.whoAmI == Main.myPlayer && !Main.dedServ
            ? Main.MouseWorld
            : Player.MountedCenter + new Vector2(Player.direction * 140f, 0f);

        BeamWorldX = initialTarget.X;
        BeamFocusWorldY = initialTarget.Y;
        LastBeamWorldX = BeamWorldX;

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.65f, Pitch = 0.45f }, ImpactWorldPos);
        }
    }

    private void ActivateBeam()
    {
        State = MeridianState.Active;
        StateTimer = 0;

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.90f, Pitch = -0.15f }, ImpactWorldPos);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.65f, Pitch = 0.25f }, ImpactWorldPos);

            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                ImpactWorldPos,
                Vector2.UnitY,
                strength: 7.5f,
                vibrationCyclesPerSecond: 16f,
                frames: 14
            ));

            ScreenPostProcessSystem.TriggerFisheye(
                worldCenter: ImpactWorldPos,
                strength: 0.28f,
                radius: 0.48f,
                decay: 0.16f
            );

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: ImpactWorldPos,
                count: 16,
                minSpeed: 10f,
                maxSpeed: 22f,
                glowColor: new Color(255, 130, 32),
                coreColor: new Color(255, 245, 215),
                drag: 0.86f,
                minLife: 16,
                maxLife: 26,
                lengthScale: 0.95f
            );
        }
    }

    private void UpdateBeamTracking(float lerpSpeed)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        Vector2 mouseWorld = Main.MouseWorld;
        BeamWorldX = MathHelper.Lerp(BeamWorldX, mouseWorld.X, lerpSpeed);
        BeamFocusWorldY = MathHelper.Lerp(BeamFocusWorldY, mouseWorld.Y, 0.22f);
    }

    private void ApplyBeamTickEffects(ZenithMeridianProfile profile)
    {
        float halfW = profile.BeamHalfWidthPx;
        float topY = BeamFocusWorldY - ZenithMeridianPerk.DefaultVisualProfile.PillarHeightPx;
        float bottomY = Math.Max(BeamFocusWorldY + 140f, Player.Bottom.Y + 180f);

        // 1. Урон врагам в столбе луча (считается на владельце клиента и синхронизируется в МП)
        if (Player.whoAmI == Main.myPlayer)
        {
            int tickDamage = ComputeBeamTickDamage(profile);
            if (tickDamage > 0)
            {
                _isDealingBeamDamage = true;
                try
                {
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                            continue;

                        Rectangle hb = npc.Hitbox;
                        if (hb.Right < BeamWorldX - halfW || hb.Left > BeamWorldX + halfW)
                            continue;

                        if (hb.Bottom < topY || hb.Top > bottomY)
                            continue;

                        // StrikeNPC(HitInfo) наносит точный итоговый урон без повторного вычета брони цели
                        NPC.HitInfo hitInfo = new()
                        {
                            Damage = tickDamage,
                            Knockback = 0f,
                            HitDirection = 0,
                            Crit = false,
                            DamageType = DamageClass.Default
                        };

                        npc.StrikeNPC(hitInfo);
                        if (Main.netMode != NetmodeID.SinglePlayer)
                            NetMessage.SendStrikeNPC(npc, hitInfo);
                    }
                }
                finally
                {
                    _isDealingBeamDamage = false;
                }
            }
        }

        // 2. Плата игрока: 12% Max Life в секунду при пересечении луча (без выдачи i-frames)
        Rectangle playerHb = Player.Hitbox;
        bool playerInsideBeam =
            playerHb.Right >= BeamWorldX - halfW &&
            playerHb.Left <= BeamWorldX + halfW &&
            playerHb.Bottom >= topY &&
            playerHb.Top <= bottomY;

        if (playerInsideBeam)
        {
            ApplySelfBurnTick(profile);
        }
    }

    private void ApplySelfBurnTick(ZenithMeridianProfile profile)
    {
        float ticksPerSecond = 60f / Math.Max(1, profile.HitIntervalTicks);
        int burnDamage = Math.Max(1, (int)MathF.Round((Player.statLifeMax2 * profile.PlayerSelfBurnMaxHpPerSecond) / ticksPerSecond));

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            CombatText.NewText(
                Player.Hitbox,
                new Color(255, 92, 42),
                burnDamage,
                dramatic: false,
                dot: true
            );

            SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.42f, Pitch = 0.35f }, Player.Center);

            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 95, 36),
                peakAlpha: 0.18f,
                fadeInTicks: 1,
                fadeOutTicks: 10,
                worldCenter: Player.MountedCenter
            );

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.MountedCenter,
                count: 5,
                minSpeed: 6f,
                maxSpeed: 13f,
                glowColor: new Color(255, 110, 28),
                coreColor: new Color(255, 235, 195),
                drag: 0.85f,
                minLife: 10,
                maxLife: 16,
                lengthScale: 0.65f
            );
        }

        // Списываем HP напрямую без вызова Hurt, чтобы луч не давал фреймов неуязвимости от боссов,
        // но при смертельном тике корректно запускал PreKill (совместимость со Saving Grace)
        if (Player.statLife > burnDamage)
        {
            Player.statLife -= burnDamage;
        }
        else
        {
            Player.statLife = 1;
            Player.KillMe(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{Player.name} was cleaved by their own Zenith Meridian.")),
                burnDamage * 10.0,
                0
            );
        }
    }

    private int ComputeBeamTickDamage(ZenithMeridianProfile profile)
    {
        long totalWindowDamage = 0;
        for (int i = 0; i < _recentHits.Count; i++)
            totalWindowDamage += _recentHits[i].Damage;

        float windowSeconds = Math.Max(0.25f, profile.DpsWindowTicks / 60f);
        float dps = totalWindowDamage / windowSeconds;

        float ticksPerSecond = 60f / Math.Max(1, profile.HitIntervalTicks);
        float rawTickDamage = (dps * profile.DpsMultiplierPerSecond) / ticksPerSecond;

        int weaponBase = Math.Max(20, Player.GetWeaponDamage(Player.HeldItem));
        float minTick = Math.Max(profile.MinimumBaseTickDamage, weaponBase * 0.45f);
        float maxTick = Math.Max(minTick, weaponBase * profile.MaxTickDamageWeaponMult);

        return (int)MathF.Round(Math.Clamp(rawTickDamage, minTick, maxTick));
    }

    private void RecordWeaponDamage(int damageDone)
    {
        if (damageDone <= 0)
            return;

        _recentHits.Add(new DamageSample(Main.GameUpdateCount, damageDone));
        if (_recentHits.Count > 256)
            _recentHits.RemoveAt(0);
    }

    private void PruneOldDamageSamples()
    {
        if (_recentHits.Count == 0)
            return;

        uint maxAge = (uint)ZenithMeridianPerk.DefaultProfile.DpsWindowTicks;
        uint now = Main.GameUpdateCount;

        int removeCount = 0;
        while (removeCount < _recentHits.Count && now - _recentHits[removeCount].Tick > maxAge)
            removeCount++;

        if (removeCount > 0)
            _recentHits.RemoveRange(0, removeCount);
    }

    private void SubmitLocalImpactWarp()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        float env = ActiveEnvelope;
        if (env <= 0.01f)
            return;

        ZenithMeridianVisualProfile visual = ZenithMeridianPerk.DefaultVisualProfile;
        float screenH = Math.Max(360f, Main.screenHeight);
        float uvRadius = MathHelper.Clamp(visual.ImpactWarpRadiusPx / screenH, 0.05f, 0.45f);

        ScreenPostProcessSystem.RequestFocusWarp(
            worldCenter: ImpactWorldPos,
            strength: visual.ImpactFocusWarpStrength * env,
            powerScale: 0.22f,
            maxRadius: uvRadius,
            chroma: 0.0025f * env,
            rise: 0.35f,
            fall: 0.22f
        );
    }

    public void RefreshCombat()
    {
        CombatTicks = Math.Max(CombatTicks, ZenithMeridianPerk.DefaultProfile.CombatTimeoutTicks);
    }

    private void ResetState()
    {
        State = MeridianState.Cooldown;
        StateTimer = 0;
        CombatTicks = 0;
        _recentHits.Clear();
        _isDealingBeamDamage = false;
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
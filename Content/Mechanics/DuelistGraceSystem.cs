#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public struct WindNeedleParticle
{
    public Vector2 WorldPos;
    public Vector2 Velocity;
    public float Rotation;
    public float Length;
    public float Thickness;
    public int Age;
    public int MaxAge;
}

public struct DuelistTargetState
{
    public int NpcType;
    public int CadenceStacks;
    public int CadenceTimer;
    public int VajraMarks;
    public int MarkTimer;

    public readonly bool HasAny => CadenceStacks > 0 || VajraMarks > 0;

    public void Clear()
    {
        NpcType = 0;
        CadenceStacks = 0;
        CadenceTimer = 0;
        VajraMarks = 0;
        MarkTimer = 0;
    }
}

public sealed class DuelistGracePlayer : ModPlayer, IPlayerOverheadIconSource
{
    private static ReLogic.Content.Asset<Texture2D>? _cadenceIconAsset;
    private static ReLogic.Content.Asset<Texture2D>? _vajraMarkIconAsset;
    private static Texture2D GetCadenceTexture() =>
        _cadenceIconAsset is { IsLoaded: true }
            ? _cadenceIconAsset.Value
            : Terraria.GameContent.TextureAssets.Buff[BuffID.Sharpened].Value;

    private static Texture2D GetVajraMarkTexture() =>
        _vajraMarkIconAsset is { IsLoaded: true }
            ? _vajraMarkIconAsset.Value
            : Terraria.GameContent.TextureAssets.Buff[BuffID.WeaponImbueNanites].Value;
    public readonly List<WindNeedleParticle> Needles = new(96);
    internal readonly DuelistTargetState[] TargetStates = new DuelistTargetState[Main.maxNPCs];

    internal int ActiveSwingTicks;
    internal int ActiveSwingMaxTicks;
    internal int ActiveStrokeIndex;
    internal Vector2 ActiveSwingAim = Vector2.UnitX;

    internal int XFlareTicks;
    internal int XFlareMaxTicks;
    internal Vector2 XFlareWorldPos;
    internal float XFlareRotation;

    private readonly Vector2[] _ghostPos = new Vector2[6];
    private int _ghostCount;
    private int _ghostActiveTicks;

    public bool HoldingVajraBlade =>
        Player.HeldItem?.type == ModContent.ItemType<VajraDuelistBlade>();

    public bool IsDancing =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<WaterfowlBladeDance>()] > 0;

    internal void TriggerGhostStep(int ticks) =>
        _ghostActiveTicks = Math.Max(_ghostActiveTicks, ticks);
    public override void Load()
    {
        if (Main.dedServ)
            return;

        ModContent.RequestIfExists<Texture2D>(
            "helluvia01/Content/Assets/VajraDuelistBlade/VajraCadence",
            out _cadenceIconAsset,
            ReLogic.Content.AssetRequestMode.ImmediateLoad
        );
        ModContent.RequestIfExists<Texture2D>(
            "helluvia01/Content/Assets/VajraDuelistBlade/VajraMark",
            out _vajraMarkIconAsset,
            ReLogic.Content.AssetRequestMode.ImmediateLoad
        );
    }

    public void CollectNpcIcons(NPC npc, List<OverheadIconEntry> entries)
    {
        ref readonly DuelistTargetState state = ref TargetStates[npc.whoAmI];
        if (!state.HasAny || state.NpcType != npc.type)
            return;

        if (state.CadenceStacks > 0)
        {
            entries.Add(new OverheadIconEntry(
                Texture: GetCadenceTexture(),
                Stacks: state.CadenceStacks,
                IconColor: Color.White,
                CountColor: new Color(210, 232, 255),
                Scale: 1f
            ));
        }

        if (state.VajraMarks > 0)
        {
            entries.Add(new OverheadIconEntry(
                Texture: GetVajraMarkTexture(),
                Stacks: state.VajraMarks,
                IconColor: Color.White,
                CountColor: new Color(255, 225, 165),
                Scale: 1f
            ));
        }
    }

    public void CollectPlayerIcons(Player player, List<OverheadIconEntry> entries)
    {
        if (!HoldingVajraBlade)
            return;

        int maxCadence = 0;
        int totalMarks = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly)
                continue;

            ref readonly DuelistTargetState state = ref TargetStates[i];
            if (!state.HasAny || state.NpcType != npc.type)
                continue;

            if (state.CadenceStacks > maxCadence)
                maxCadence = state.CadenceStacks;

            totalMarks += state.VajraMarks;
        }

        if (maxCadence > 0)
        {
            entries.Add(new OverheadIconEntry(
                Texture: GetCadenceTexture(),
                Stacks: maxCadence,
                IconColor: Color.White,
                CountColor: new Color(210, 232, 255),
                Scale: 1f
            ));
        }

        if (totalMarks > 0)
        {
            entries.Add(new OverheadIconEntry(
                Texture: GetVajraMarkTexture(),
                Stacks: totalMarks,
                IconColor: Color.White,
                CountColor: new Color(255, 225, 165),
                Scale: 1f
            ));
        }
    }
    

    internal void SpawnWindNeedle(Vector2 worldPos, Vector2 velocity, float lengthPx, float thicknessPx, int maxAge = 14)
    {
        if (Main.dedServ || Needles.Count >= 96)
            return;

        Needles.Add(new WindNeedleParticle
        {
            WorldPos = worldPos,
            Velocity = velocity,
            Rotation = velocity.ToRotation(),
            Length = lengthPx,
            Thickness = thicknessPx,
            Age = 0,
            MaxAge = maxAge
        });
    }

    internal void NotifyLmbStroke(int stroke, Vector2 aimDir, int useTicks, DuelistGraceProfile cfg)
    {
        ActiveStrokeIndex = stroke;
        ActiveSwingAim = aimDir;
        ActiveSwingMaxTicks = Math.Max(6, useTicks);
        ActiveSwingTicks = ActiveSwingMaxTicks;

        if (stroke == 1 && cfg.EnableXCrossFlare)
        {
            XFlareWorldPos = Player.MountedCenter + aimDir * cfg.XFlareForwardOffset;
            XFlareRotation = aimDir.ToRotation() + MathHelper.PiOver4;
            XFlareMaxTicks = Math.Max(4, cfg.XFlareDurationTicks);
            XFlareTicks = XFlareMaxTicks;
        }

        if ((stroke == 2 || stroke == 3) && cfg.SpinGhostCount > 0)
            TriggerGhostStep(useTicks);
    }

    internal WaterfowlBladeDance? GetActiveDance()
    {
        int danceType = ModContent.ProjectileType<WaterfowlBladeDance>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == danceType && p.ModProjectile is WaterfowlBladeDance d)
                return d;
        }
        return null;
    }

    // =========================================================================
    // БОЕВЫЕ СТАКИ (ЛКМ) И МЕТКИ ВАДЖРЫ (ПКМ)
    // =========================================================================

    private ref DuelistTargetState GetValidatedState(NPC npc)
    {
        ref DuelistTargetState state = ref TargetStates[npc.whoAmI];
        if (!npc.active || state.NpcType != npc.type)
        {
            state.Clear();
            if (npc.active)
                state.NpcType = npc.type;
        }
        return ref state;
    }

    public void RegisterCadenceHit(NPC target)
    {
        if (target.whoAmI < 0 || target.whoAmI >= Main.maxNPCs)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        ref DuelistTargetState state = ref GetValidatedState(target);

        state.CadenceStacks = Math.Min(cfg.MaxCadenceStacks, state.CadenceStacks + 1);
        state.CadenceTimer = cfg.CadenceDurationTicks;
    }

    public void RegisterVajraMark(NPC target)
    {
        if (target.whoAmI < 0 || target.whoAmI >= Main.maxNPCs)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        ref DuelistTargetState state = ref GetValidatedState(target);

        state.VajraMarks = Math.Min(cfg.MaxVajraMarks, state.VajraMarks + 1);
        state.MarkTimer = cfg.MarkDurationTicks;
    }

    /// <summary>
    /// Возвращает множитель урона финишера ПКМ (+2% за каждую метку) и разряжает метки на цели.
    /// </summary>
    public float ConsumeFinisherMultiplier(NPC target)
    {
        if (target.whoAmI < 0 || target.whoAmI >= Main.maxNPCs)
            return 1f;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        ref DuelistTargetState state = ref GetValidatedState(target);

        int marks = state.VajraMarks;
        state.VajraMarks = 0;
        state.MarkTimer = 0;

        return 1f + marks * cfg.MarkFinisherBonusPerTick;
    }

    public float GetTotalDamageReductionFrom(NPC attacker)
    {
        if (!HoldingVajraBlade || attacker.whoAmI < 0 || attacker.whoAmI >= Main.maxNPCs)
            return 0f;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        ref DuelistTargetState state = ref GetValidatedState(attacker);

        float dr = state.CadenceStacks * cfg.CadenceDamageReductionPerHit
                 + state.VajraMarks * cfg.MarkDamageReductionPerTick;

        return Math.Clamp(dr, 0f, cfg.MaxTotalDamageReduction);
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!HoldingVajraBlade || target.whoAmI < 0 || target.whoAmI >= Main.maxNPCs)
            return;

        // Усиление урона по цели на +5% за каждый последовательный удар ЛКМ
        if (proj.type == ModContent.ProjectileType<BladeSwing>())
        {
            DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
            ref DuelistTargetState state = ref GetValidatedState(target);

            if (state.CadenceStacks > 0)
                modifiers.FinalDamage *= 1f + state.CadenceStacks * cfg.CadenceDamageBonusPerHit;
        }
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HoldingVajraBlade || target.friendly || target.immortal)
            return;

        // ЛКМ: наращиваем дуэльный ритм на цели
        if (proj.type == ModContent.ProjectileType<BladeSwing>())
        {
            RegisterCadenceHit(target);
        }
        // ПКМ: каждый тик урона вихря накладывает метку Ваджры
        else if (proj.type == ModContent.ProjectileType<WaterfowlBladeDance>())
        {
            RegisterVajraMark(target);
        }
    }

    public override void ModifyHitByNPC(NPC npc, ref Player.HurtModifiers modifiers)
    {
        float dr = GetTotalDamageReductionFrom(npc);
        if (dr > 0f)
            modifiers.FinalDamage *= 1f - dr;
    }

    public override void ModifyHitByProjectile(Projectile proj, ref Player.HurtModifiers modifiers)
    {
        if (!HoldingVajraBlade)
            return;

        // Для вражеских снарядов применяем защиту от ближайшей отмеченной/дуэльной цели в радиусе 1000 px
        float bestDr = 0f;
        float maxDistSq = 1000f * 1000f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || !TargetStates[i].HasAny)
                continue;

            if (Vector2.DistanceSquared(Player.Center, npc.Center) <= maxDistSq)
            {
                float dr = GetTotalDamageReductionFrom(npc);
                if (dr > bestDr)
                    bestDr = dr;
            }
        }

        if (bestDr > 0f)
            modifiers.FinalDamage *= 1f - bestDr;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        // При получении урона счётчик дуэльного ритма ЛКМ полностью сбрасывается
        bool hadAnyCadence = false;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (TargetStates[i].CadenceStacks > 0)
            {
                TargetStates[i].CadenceStacks = 0;
                TargetStates[i].CadenceTimer = 0;
                hadAnyCadence = true;
            }
        }

        if (hadAnyCadence && !Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.35f, Volume = 0.55f }, Player.MountedCenter);
            for (int k = 0; k < 8; k++)
            {
                Vector2 dir = (k / 8f * MathHelper.TwoPi).ToRotationVector2();
                SpawnWindNeedle(Player.MountedCenter + dir * 14f, dir * 6.5f, 18f, 1.5f, 12);
            }
        }
    }

    // =========================================================================
    // ОБНОВЛЕНИЕ ТАЙМЕРОВ И VFX
    // =========================================================================

    public override void PostUpdate()
    {
        // Обновление таймеров стаков и меток на целях
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            ref DuelistTargetState state = ref TargetStates[i];
            if (!state.HasAny)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != state.NpcType)
            {
                state.Clear();
                continue;
            }

            if (state.CadenceTimer > 0)
            {
                state.CadenceTimer--;
                if (state.CadenceTimer == 0)
                    state.CadenceStacks = 0;
            }

            if (state.MarkTimer > 0)
            {
                state.MarkTimer--;
                if (state.MarkTimer == 0)
                    state.VajraMarks = 0;
            }
        }

        if (Main.dedServ)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;

        if (!HoldingVajraBlade || Player.dead)
        {
            ActiveSwingTicks = 0;
            XFlareTicks = 0;
            _ghostCount = 0;
            _ghostActiveTicks = 0;
        }

        if (XFlareTicks > 0)
            XFlareTicks--;

        if (ActiveSwingTicks > 0)
        {
            float progress = 1f - (ActiveSwingTicks / (float)ActiveSwingMaxTicks);
            if (progress is >= 0.16f and <= 0.78f && cfg.WindNeedlesPerTick > 0)
            {
                float sweepDir = (ActiveStrokeIndex == 1 || ActiveStrokeIndex == 3) ? -1f : 1f;
                float baseAngle = ActiveSwingAim.ToRotation() + sweepDir * Player.direction * MathHelper.Lerp(-1.8f, 1.8f, (progress - 0.16f) / 0.62f);
                Vector2 radial = baseAngle.ToRotationVector2();
                Vector2 tangent = new Vector2(-radial.Y, radial.X) * sweepDir * Player.direction;

                for (int i = 0; i < cfg.WindNeedlesPerTick; i++)
                {
                    float dist = Main.rand.NextFloat(55f, 128f);
                    Vector2 pos = Player.MountedCenter + radial * dist;
                    Vector2 vel = tangent * Main.rand.NextFloat(cfg.WindNeedleSpeed * 0.75f, cfg.WindNeedleSpeed * 1.25f) + radial * 1.4f;
                    SpawnWindNeedle(pos, vel, cfg.WindNeedleLengthPx * Main.rand.NextFloat(0.8f, 1.25f), cfg.WindNeedleThicknessPx, 13);
                }
            }
            ActiveSwingTicks--;
        }

        for (int i = Needles.Count - 1; i >= 0; i--)
        {
            WindNeedleParticle p = Needles[i];
            p.Age++;
            p.WorldPos += p.Velocity;
            p.Velocity *= 0.94f;
            if (p.Age >= p.MaxAge)
                Needles.RemoveAt(i);
            else
                Needles[i] = p;
        }

        int maxGhosts = Math.Clamp(cfg.SpinGhostCount, 0, _ghostPos.Length);
        if (_ghostActiveTicks > 0 && maxGhosts > 0)
        {
            _ghostActiveTicks--;
            for (int i = _ghostPos.Length - 1; i > 0; i--)
                _ghostPos[i] = _ghostPos[i - 1];
            _ghostPos[0] = Player.position;
            _ghostCount = Math.Min(_ghostCount + 1, maxGhosts);
        }
        else if (_ghostCount > 0)
        {
            _ghostCount--;
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (drawInfo.shadow != 0f)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        Color tint = cfg.GhostTint == default ? new Color(165, 205, 255) : cfg.GhostTint;

        WaterfowlBladeDance? dance = GetActiveDance();
        bool dancingFlurry = dance != null && dance.IsInFlurryPhase;

        if (!dancingFlurry && _ghostCount > 0)
        {
            for (int i = _ghostCount - 1; i >= 0; i--)
            {
                float progress = (i + 1) / (float)(_ghostCount + 1);
                float alpha = (1f - progress) * cfg.SpinGhostOpacity * 1.25f;
                if (alpha <= 0.01f)
                    continue;

                Main.PlayerRenderer.DrawPlayer(
                    Main.Camera,
                    Player,
                    _ghostPos[i],
                    Player.fullRotation,
                    Player.fullRotationOrigin,
                    shadow: 1f - Math.Clamp(alpha, 0f, 0.85f)
                );
            }
        }

        if (dancingFlurry && dance != null)
        {
            float blur = dance.BlurIntensity;
            if (blur > 0.15f && Player.velocity.LengthSquared() > 16f)
            {
                Vector2 smearDir = Vector2.Normalize(Player.velocity);
                const int blurSamples = 2;
                for (int i = blurSamples; i >= 1; i--)
                {
                    float t = i / (float)blurSamples;
                    Vector2 offset = -smearDir * (t * 18f * blur);
                    float alpha = (1f - t * 0.55f) * 0.25f * blur;

                    Main.PlayerRenderer.DrawPlayer(
                        Main.Camera,
                        Player,
                        Player.position + offset,
                        Player.fullRotation,
                        Player.fullRotationOrigin,
                        shadow: 1f - alpha
                    );
                }
            }

            r = Math.Max(r, tint.R / 255f * 0.55f);
            g = Math.Max(g, tint.G / 255f * 0.65f);
            b = Math.Max(b, tint.B / 255f * 0.78f);
        }
    }

    public override void UpdateDead()
    {
        Needles.Clear();
        ActiveSwingTicks = XFlareTicks = _ghostCount = _ghostActiveTicks = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
            TargetStates[i].Clear();
    }

}

/// <summary>
/// Отрисовывает аккуратный серебряный визир-метку на целях, находящихся под действием ритма ЛКМ или меток ПКМ.
/// </summary>
public sealed class DuelistMarkIndicatorNPC : GlobalNPC
{
    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active || npc.friendly)
            return;

        Player local = Main.LocalPlayer;
        if (!local.active || !local.TryGetModPlayer(out DuelistGracePlayer gp))
            return;

        ref readonly DuelistTargetState state = ref gp.TargetStates[npc.whoAmI];
        if (!state.HasAny || state.NpcType != npc.type)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        float cadenceRatio = Math.Clamp(state.CadenceStacks / (float)Math.Max(1, cfg.MaxCadenceStacks), 0f, 1f);
        float markRatio = Math.Clamp(state.VajraMarks / (float)Math.Max(1, cfg.MaxVajraMarks), 0f, 1f);
        float intensity = Math.Max(cadenceRatio, markRatio);

        Vector2 center = npc.Center - Main.screenPosition;
        float rot = Main.GlobalTimeWrappedHourly * (1.2f + intensity * 2.5f);
        float span = MathHelper.Lerp(26f, 48f, intensity);
        float thick = MathHelper.Lerp(2.2f, 4.0f, intensity);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: center,
            forwardRotation: rot,
            progress: 0.45f,
            maxLengthPx: span,
            maxThicknessPx: thick,
            darkColor: new Color(14, 18, 28),
            glowColor: state.VajraMarks > 0 ? new Color(180, 215, 255) : new Color(145, 180, 225),
            coreColor: new Color(248, 252, 255),
            opacity: 0.45f + 0.45f * intensity
        );
    }
}

public sealed class DuelistVfxLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out DuelistGracePlayer gp)
               && (gp.Needles.Count > 0 || gp.XFlareTicks > 0);
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out DuelistGracePlayer gp))
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;

        if (gp.XFlareTicks > 0)
        {
            float progress = 1f - (gp.XFlareTicks / (float)gp.XFlareMaxTicks);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: gp.XFlareWorldPos - Main.screenPosition,
                forwardRotation: gp.XFlareRotation,
                progress: progress,
                maxLengthPx: cfg.XFlareMaxLengthPx,
                maxThicknessPx: cfg.XFlareThicknessPx,
                darkColor: cfg.XFlareDarkColor,
                glowColor: cfg.XFlareGlowColor,
                coreColor: cfg.XFlareCoreColor,
                opacity: 0.96f
            );
        }

        if (gp.Needles.Count > 0)
        {
            Texture2D ray = EffectDrawing.PointedStarRay;
            Vector2 rayOrigin = ray.Size() * 0.5f;
            Color inkColor = new(18, 22, 34);
            Color silverColor = new(215, 232, 255);

            for (int i = 0; i < gp.Needles.Count; i++)
            {
                WindNeedleParticle p = gp.Needles[i];
                float t = p.Age / (float)p.MaxAge;
                float alpha = MathF.Sin(t * MathHelper.Pi);
                if (alpha <= 0.02f)
                    continue;

                Vector2 pos = p.WorldPos - Main.screenPosition;
                Vector2 scale = new(p.Length / ray.Width, p.Thickness / ray.Height);

                drawInfo.DrawDataCache.Add(new DrawData(
                    ray, pos, null,
                    EffectDrawing.Surface(inkColor, 0.50f * alpha),
                    p.Rotation, rayOrigin, scale * new Vector2(1.05f, 1.45f), SpriteEffects.None, 0
                ));
                drawInfo.DrawDataCache.Add(new DrawData(
                    ray, pos, null,
                    EffectDrawing.Emission(silverColor, 0.95f * alpha),
                    p.Rotation, rayOrigin, scale, SpriteEffects.None, 0
                ));
            }
        }
    }
}
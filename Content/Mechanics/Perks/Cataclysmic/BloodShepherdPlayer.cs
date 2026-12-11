#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class BloodShepherdPlayer : ModPlayer
{
    public struct BloodCloudZone
    {
        public Vector2 Center;
        public float Radius;
        public int AgeTicks;
        public int MaxTicks;
        public int DamagePerHit;
    }

    public BloodShepherdProfile? ActiveProfile { get; set; }

    private Vector2 _censerWorldPos;
    private Vector2 _censerVelocity;
    private bool _censerInitialized;
    private float _censerSwayPhase;
    private int _harvestTimer;
    private float _spiralSpawnAngle;
    private float _prevCenserSwingAngle;
    private float _censerAngularVelocity;

    public Vector2 CenserVelocity => _censerVelocity;
    public float CenserSwingAngle => _prevCenserSwingAngle;
    public float CenserAngularVelocity => _censerAngularVelocity;

    // Активная ритуальная цепь к миньону перед обращением

    private readonly List<BloodCloudZone> _bloodClouds = new(6);
    private int _cloudHurtCooldown;

    public const int MaxBoundMinions = 4;
    public const int TransformationDurationTicks = 300; // Ровно 5 секунд (60 FPS * 5)

    // Первые 4 саммона игрока, к которым постоянно тянутся цепи
    private readonly List<int> _boundMinions = new(MaxBoundMinions);

    // Активная ритуальная цепь к миньону перед обращением
    private int _tetherTargetProjWhoAmI = -1;
    private int _tetherTicksRemaining;

    public IReadOnlyList<int> BoundMinions => _boundMinions;
    public Vector2 CenserWorldPos => _censerWorldPos;
    public int TetherTargetProjWhoAmI => _tetherTargetProjWhoAmI;
    public float TetherProgress => _tetherTicksRemaining > 0
        ? Math.Clamp(1f - (_tetherTicksRemaining / (float)TransformationDurationTicks), 0f, 1f)
        : 0f;
    public IReadOnlyList<BloodCloudZone> BloodClouds => _bloodClouds;

    public override void ResetEffects()
    {
        ActiveProfile = null;
        if (_cloudHurtCooldown > 0)
            _cloudHurtCooldown--;
    }

    public override void PostUpdate()
    {
        UpdateBloodClouds();

        if (ActiveProfile is not { } cfg || Player.dead || !Player.active)
        {
            _censerInitialized = false;
            _boundMinions.Clear();
            _tetherTargetProjWhoAmI = -1;
            _tetherTicksRemaining = 0;
            return;
        }

        UpdateCenserPosition();
        UpdateHarvestAndTether(cfg);
    }

    private void UpdateCenserPosition()
    {
        _censerSwayPhase += 0.065f;
        float swayX = MathF.Sin(_censerSwayPhase) * 7f - Player.velocity.X * 1.4f;
        float swayY = MathF.Cos(_censerSwayPhase * 1.6f) * 3.5f - MathHelper.Clamp(Player.velocity.Y * 1.1f, -14f, 14f);

        Vector2 desiredPos = Player.Top + new Vector2(swayX, -34f + swayY);

        if (!_censerInitialized)
        {
            _censerInitialized = true;
            _censerWorldPos = desiredPos;
            _censerVelocity = Vector2.Zero;
        }
        else
        {
            Vector2 prev = _censerWorldPos;
            _censerWorldPos = Vector2.Lerp(_censerWorldPos, desiredPos, 0.24f);
            _censerVelocity = _censerWorldPos - prev;
        }

        float targetSwing = MathHelper.Clamp(-Player.velocity.X * 0.045f, -0.42f, 0.42f)
            + MathF.Sin(_censerSwayPhase * 0.85f) * 0.07f;
        _censerAngularVelocity = targetSwing - _prevCenserSwingAngle;
        _prevCenserSwingAngle = targetSwing;

        if (!Main.dedServ)
        {
            bool isHarvesting = _tetherTargetProjWhoAmI >= 0;
            // Спиральный спавн партиклов за кадильницей с разбросом по раскручивающейся спирали
            _spiralSpawnAngle += 0.52f;
            float spiralRadius = 7f + 5f * MathF.Sin(_censerSwayPhase * 1.4f);
            Vector2 radialDir = _spiralSpawnAngle.ToRotationVector2();
            Vector2 tangentDir = radialDir.RotatedBy(MathHelper.PiOver2);
            ScreenPostProcessSystem.RequestFocusWarp(
                _censerWorldPos,
                strength: isHarvesting ? 0.24f : 0.13f,
                powerScale: isHarvesting ? 0.10f : 0.06f,
                maxRadius: isHarvesting ? 0.11f : 0.075f,
                chroma: isHarvesting ? 0.18f : 0.09f
            );

            Vector2 spawnPos = _censerWorldPos + radialDir * spiralRadius;
            Vector2 spiralVel = tangentDir * Main.rand.NextFloat(1.45f, 2.4f)
                + radialDir * Main.rand.NextFloat(0.55f, 1.25f)
                + _censerVelocity * 0.25f;

            if (Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    ParticlePresets.AbyssAsh,
                    spawnPos,
                    spiralVel,
                    scaleMult: Main.rand.NextFloat(0.65f, 1.0f),
                    lifetimeOverride: Main.rand.Next(20, 30)
                );
            }

            if (Main.rand.NextBool(3))
            {
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    spawnPos,
                    spiralVel * 1.25f,
                    scaleMult: Main.rand.NextFloat(0.55f, 0.85f),
                    lifetimeOverride: Main.rand.Next(14, 20)
                );
            }
            

            // Капли крови снизу кадильницы
            if (Main.rand.NextBool(4))
            {
                Dust blood = Dust.NewDustPerfect(
                    _censerWorldPos + new Vector2(Main.rand.NextFloat(-6f, 6f), 10f),
                    DustID.Blood,
                    new Vector2(_censerVelocity.X * 0.2f + Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(1.2f, 2.8f)),
                    Alpha: 60,
                    Scale: Main.rand.NextFloat(0.95f, 1.35f)
                );
                blood.noGravity = false;
            }
        }
    }
    private void RefreshBoundMinions()
    {
        // 1. Убираем исчезнувших или чужих миньонов
        for (int i = _boundMinions.Count - 1; i >= 0; i--)
        {
            int id = _boundMinions[i];
            if (id < 0 || id >= Main.maxProjectiles)
            {
                _boundMinions.RemoveAt(i);
                continue;
            }

            Projectile p = Main.projectile[id];
            if (!p.active || p.owner != Player.whoAmI || !p.minion || p.minionSlots <= 0f)
                _boundMinions.RemoveAt(i);
        }

        // 2. Добрасываем до 4 первых активных саммонов игрока
        if (_boundMinions.Count >= MaxBoundMinions)
            return;

        for (int i = 0; i < Main.maxProjectiles && _boundMinions.Count < MaxBoundMinions; i++)
        {
            if (_boundMinions.Contains(i))
                continue;

            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || !p.minion || p.minionSlots <= 0f)
                continue;

            _boundMinions.Add(i);
        }
    }
    

    private void UpdateHarvestAndTether(BloodShepherdProfile cfg)
    {
        RefreshBoundMinions();

        // Если уже идёт 5-секундная трансформация выбранного миньона из четвёрки
        if (_tetherTargetProjWhoAmI >= 0)
        {
            Projectile? targetMinion = _tetherTargetProjWhoAmI < Main.maxProjectiles
                ? Main.projectile[_tetherTargetProjWhoAmI]
                : null;

            if (targetMinion == null
                || !targetMinion.active
                || targetMinion.owner != Player.whoAmI
                || !targetMinion.minion
                || !_boundMinions.Contains(_tetherTargetProjWhoAmI))
            {
                _tetherTargetProjWhoAmI = -1;
                _tetherTicksRemaining = 0;
                return;
            }

            // По мере приближения к 5-й секунде с цепи чаще срываются капли крови и алые искры
            float progress = TetherProgress;
            if (!Main.dedServ && Main.rand.NextBool(progress > 0.65f ? 2 : 4))
            {
                float t = Main.rand.NextFloat(0.15f, 0.90f);
                Vector2 dripPos = Vector2.Lerp(_censerWorldPos, targetMinion.Center, t)
                    + new Vector2(0f, 12f * MathF.Sin(t * MathHelper.Pi));
                Dust drip = Dust.NewDustPerfect(
                    dripPos,
                    DustID.Blood,
                    new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), Main.rand.NextFloat(1.4f, 3.0f)),
                    Alpha: 70,
                    Scale: Main.rand.NextFloat(0.85f, 1.25f)
                );
                drip.noGravity = false;
            }

            _tetherTicksRemaining--;
            if (_tetherTicksRemaining <= 0)
            {
                AscendMinionToBloodSeraph(targetMinion, cfg);
                _tetherTargetProjWhoAmI = -1;
            }
            return;
        }

        _harvestTimer++;
        if (_harvestTimer < cfg.HarvestIntervalTicks)
            return;

        Projectile? candidate = FindUnconsecratedBoundMinion();
        if (candidate != null)
        {
            _harvestTimer = 0;
            _tetherTargetProjWhoAmI = candidate.whoAmI;
            _tetherTicksRemaining = TransformationDurationTicks;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.45f, Volume = 0.6f }, _censerWorldPos);
        }
    }

    private Projectile? FindUnconsecratedBoundMinion()
    {
        Projectile? best = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < _boundMinions.Count; i++)
        {
            int id = _boundMinions[i];
            if (id < 0 || id >= Main.maxProjectiles)
                continue;

            Projectile p = Main.projectile[id];
            if (!p.active || p.owner != Player.whoAmI || !p.minion || p.minionSlots <= 0f)
                continue;

            if (p.TryGetGlobalProjectile(out BloodShepherdGlobalProjectile? gp) && gp.IsBloodSeraph)
                continue;

            float dSq = Vector2.DistanceSquared(_censerWorldPos, p.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = p;
            }
        }

        return best;
    }

    private Projectile? FindUnconsecratedMinion()
    {
        Projectile? best = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || !p.minion || p.minionSlots <= 0f)
                continue;

            if (p.TryGetGlobalProjectile(out BloodShepherdGlobalProjectile? gp) && gp.IsBloodSeraph)
                continue;

            float dSq = Vector2.DistanceSquared(_censerWorldPos, p.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = p;
            }
        }

        return best;
    }

    private void AscendMinionToBloodSeraph(Projectile minion, BloodShepherdProfile cfg)
    {
        if (!minion.TryGetGlobalProjectile(out BloodShepherdGlobalProjectile? gp))
            return;

        gp.ConsecrateAsBloodSeraph(minion, cfg);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath13 with { Pitch = -0.35f, Volume = 0.75f }, minion.Center);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, minion.Center, 14, 4f, 12f, 0.9f, 1.35f);
            ScreenPostProcessSystem.RequestFocusWarp(minion.Center, strength: 0.35f, powerScale: 0.14f, maxRadius: 0.18f, chroma: 0.28f);
        }
    }

    public void SpawnBloodCloud(Vector2 worldPos, BloodShepherdProfile cfg)
    {
        if (_bloodClouds.Count >= 6)
            _bloodClouds.RemoveAt(0);

        _bloodClouds.Add(new BloodCloudZone
        {
            Center = worldPos,
            Radius = cfg.BloodCloudRadiusPx,
            AgeTicks = 0,
            MaxTicks = cfg.BloodCloudDurationTicks,
            DamagePerHit = cfg.BloodCloudDamagePerTick
        });

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 0.8f }, worldPos);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, worldPos, 18, 5f, 15f, 1.0f, 1.45f);
        }
    }

    private void UpdateBloodClouds()
    {
        float slowFactor = ActiveProfile?.BloodCloudSlowMultiplier ?? 0.62f;
        int graceTicks = ActiveProfile?.BloodCloudGraceTicks ?? 24;
        int hitInterval = ActiveProfile?.BloodCloudHitIntervalTicks ?? 20;

        bool playerInsideAnyCloud = false;

        for (int i = _bloodClouds.Count - 1; i >= 0; i--)
        {
            BloodCloudZone cloud = _bloodClouds[i];
            cloud.AgeTicks++;

            if (cloud.AgeTicks >= cloud.MaxTicks)
            {
                _bloodClouds.RemoveAt(i);
                continue;
            }

            _bloodClouds[i] = cloud;

            if (!Main.dedServ && Main.rand.NextBool(2))
            {
                Vector2 offset = Main.rand.NextVector2Circular(cloud.Radius * 0.85f, cloud.Radius * 0.85f);
                Dust miasma = Dust.NewDustPerfect(
                    cloud.Center + offset,
                    DustID.Blood,
                    new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-1.2f, 0.4f)),
                    Alpha: 110,
                    Scale: Main.rand.NextFloat(1.1f, 1.65f)
                );
                miasma.noGravity = true;
            }

            if (Player.active && !Player.dead
                && Vector2.DistanceSquared(Player.MountedCenter, cloud.Center) <= cloud.Radius * cloud.Radius)
            {
                playerInsideAnyCloud = true;

                if (cloud.AgeTicks >= graceTicks && _cloudHurtCooldown <= 0)
                {
                    _cloudHurtCooldown = hitInterval;
                    Player.Hurt(
                        PlayerDeathReason.ByCustomReason($"{Player.name} drowned in the Blood Shepherd's miasma."),
                        cloud.DamagePerHit,
                        hitDirection: 0,
                        dodgeable: false
                    );
                }
            }
        }

        if (playerInsideAnyCloud)
        {
            Player.velocity.X *= slowFactor;
            Player.moveSpeed *= slowFactor;
            Player.maxRunSpeed *= slowFactor;
            Player.wingTimeMax = (int)(Player.wingTimeMax * slowFactor);
        }
    }
}

public sealed class BloodShepherdGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public bool IsBloodSeraph { get; private set; }
    private int _seraphRemainingTicks;
    private float _damageBonus;
    private DamageClass? _originalDamageType;
    private BloodShepherdProfile? _profile;

    public void ConsecrateAsBloodSeraph(Projectile minion, BloodShepherdProfile profile)
    {
        if (!IsBloodSeraph)
            _originalDamageType = minion.DamageType;

        IsBloodSeraph = true;
        _profile = profile;
        _seraphRemainingTicks = profile.SeraphDurationTicks;
        _damageBonus = profile.SeraphDamageBonus;
        minion.DamageType = ModContent.GetInstance<OccultDamageClass>();
    }

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // Снаряды, выпускаемые Кровавым Серафимом, наследуют оккультный тип урона и +15%
        if (source is EntitySource_Parent { Entity: Projectile parent }
            && parent.TryGetGlobalProjectile(out BloodShepherdGlobalProjectile? parentGp)
            && parentGp.IsBloodSeraph)
        {
            projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
            projectile.damage = Math.Max(1, (int)MathF.Round(projectile.damage * (1f + parentGp._damageBonus)));
        }
    }
    private const string SeraphBasePath = "helluvia01/Content/Assets/Entity/BloodSeraph/BloodSeraph_";

    public override bool PreDraw(Projectile projectile, ref Color lightColor)
    {
        if (!IsBloodSeraph || !ModContent.HasAsset(SeraphBasePath + "Core"))
            return true;

        Texture2D coreTex = ModContent.Request<Texture2D>(SeraphBasePath + "Core", AssetRequestMode.ImmediateLoad).Value;
        Texture2D pupilTex = ModContent.Request<Texture2D>(SeraphBasePath + "Pupil", AssetRequestMode.ImmediateLoad).Value;

        Texture2D upLeftTex = ModContent.Request<Texture2D>(SeraphBasePath + "WingUpperLeft", AssetRequestMode.ImmediateLoad).Value;
        Texture2D upRightTex = ModContent.Request<Texture2D>(SeraphBasePath + "WingUpperRight", AssetRequestMode.ImmediateLoad).Value;
        Texture2D lowLeftTex = ModContent.Request<Texture2D>(SeraphBasePath + "WingLowerLeft", AssetRequestMode.ImmediateLoad).Value;
        Texture2D lowRightTex = ModContent.Request<Texture2D>(SeraphBasePath + "WingLowerRight", AssetRequestMode.ImmediateLoad).Value;

        float time = Main.GlobalTimeWrappedHourly + projectile.whoAmI * 0.73f;
        float hoverY = MathF.Sin(time * 5.2f) * 2.5f;
        Vector2 center = projectile.Center - Main.screenPosition + new Vector2(0f, hoverY);
        float bodyRot = MathHelper.Clamp(projectile.velocity.X * 0.022f, -0.20f, 0.20f);
        float scale = 0.36f;

        // Предупреждающая пульсация в последние 2 секунды жизни Серафима
        bool isExpiring = _seraphRemainingTicks > 0 && _seraphRemainingTicks < 120;
        float pulse = isExpiring
            ? 0.85f + 0.35f * MathF.Sin(time * 26f)
            : 0.92f + 0.08f * MathF.Sin(time * 7.5f);

        Color voidBlack = new(8, 0, 3);
        Color deepCrimson = new(175, 12, 34);
        Color bloodCrimson = new(245, 28, 60);

        // 1. Тёмно-багровая аура и вращающийся оккультный нимб позади
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;

        Main.EntitySpriteDraw(bloom, center, null, EffectDrawing.Surface(voidBlack, 0.68f),
            0f, bloom.Size() * 0.5f, (78f * scale) / bloom.Width, SpriteEffects.None);
        Main.EntitySpriteDraw(bloom, center, null, EffectDrawing.Emission(deepCrimson, 0.42f * pulse),
            0f, bloom.Size() * 0.5f, (60f * scale * pulse) / bloom.Width, SpriteEffects.None);
        Main.EntitySpriteDraw(ring, center, null, EffectDrawing.Emission(bloodCrimson, 0.28f * pulse),
            time * 1.4f, ring.Size() * 0.5f, (54f * scale) / ring.Width, SpriteEffects.None);

        // 2. Асинхронные взмахи 4 крыльев + мягкое алое свечение по краям перьев
        float flapUpLeft = MathF.Sin(time * 9.6f) * 0.34f;
        float flapUpRight = -MathF.Sin(time * 9.2f - 0.42f) * 0.32f;
        float flapLowLeft = MathF.Sin(time * 9.6f - 0.68f) * 0.27f;
        float flapLowRight = -MathF.Sin(time * 9.2f - 1.05f) * 0.25f;

        Vector2 upLeftOrigin = new(upLeftTex.Width * 0.88f, upLeftTex.Height * 0.82f);
        Vector2 upRightOrigin = new(upRightTex.Width * 0.12f, upRightTex.Height * 0.82f);
        Vector2 lowLeftOrigin = new(lowLeftTex.Width * 0.88f, lowLeftTex.Height * 0.24f);
        Vector2 lowRightOrigin = new(lowRightTex.Width * 0.12f, lowRightTex.Height * 0.24f);

        Vector2 upLeftOffset = new Vector2(-11f, -5f).RotatedBy(bodyRot) * scale;
        Vector2 upRightOffset = new Vector2(11f, -5f).RotatedBy(bodyRot) * scale;
        Vector2 lowLeftOffset = new Vector2(-10f, 6f).RotatedBy(bodyRot) * scale;
        Vector2 lowRightOffset = new Vector2(10f, 6f).RotatedBy(bodyRot) * scale;

        Color wingGlow = EffectDrawing.Emission(bloodCrimson, 0.22f * pulse);

        DrawWingWithGlow(upLeftTex, center + upLeftOffset, bodyRot + flapUpLeft, upLeftOrigin, scale, wingGlow);
        DrawWingWithGlow(upRightTex, center + upRightOffset, bodyRot + flapUpRight, upRightOrigin, scale, wingGlow);
        DrawWingWithGlow(lowLeftTex, center + lowLeftOffset, bodyRot + flapLowLeft, lowLeftOrigin, scale, wingGlow);
        DrawWingWithGlow(lowRightTex, center + lowRightOffset, bodyRot + flapLowRight, lowRightOrigin, scale, wingGlow);

        // 3. Центральное тело с глазом + лёгкий аддитивный контур
        Main.EntitySpriteDraw(coreTex, center, null, Color.White,
            bodyRot, coreTex.Size() * 0.5f, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(coreTex, center, null, EffectDrawing.Emission(bloodCrimson, 0.25f * pulse),
            bodyRot, coreTex.Size() * 0.5f, scale * 1.03f, SpriteEffects.None);

        // 4. Внутреннее свечение склеры, живой зрачок и хищный блик
        Vector2 eyeCenter = center + new Vector2(0f, 18.5f).RotatedBy(bodyRot) * scale;
        Vector2 lookDir = projectile.velocity.SafeNormalize(Vector2.UnitY);
        NPC? target = FindNearestSeraphTarget(projectile.Center, 540f);
        if (target != null)
            lookDir = (target.Center - projectile.Center).SafeNormalize(lookDir);

        Vector2 pupilPos = eyeCenter + lookDir * (3.5f * scale);
        Vector2 pupilScale = target != null
            ? new Vector2(scale * 0.72f, scale * 1.05f)
            : new Vector2(scale, scale);

        // Мягкое тлеющее свечение внутри глазницы
        Main.EntitySpriteDraw(bloom, eyeCenter, null, EffectDrawing.Emission(bloodCrimson, 0.48f * pulse),
            0f, bloom.Size() * 0.5f, (24f * scale) / bloom.Width, SpriteEffects.None);

        // Сам зрачок
        Main.EntitySpriteDraw(pupilTex, pupilPos, null, Color.White,
            bodyRot * 0.4f, pupilTex.Size() * 0.5f, pupilScale, SpriteEffects.None);

        // Острый крестообразный блик на зрачке (усиливается при захвате врага)
        float flareStrength = target != null ? 0.85f : 0.45f;
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: pupilPos,
            forwardRotation: bodyRot * 0.4f,
            progress: 0.35f,
            maxLengthPx: (target != null ? 24f : 16f) * pulse,
            maxThicknessPx: 3.2f,
            darkColor: voidBlack,
            glowColor: bloodCrimson,
            coreColor: new Color(255, 215, 220),
            opacity: flareStrength
        );

        return false;
    }

    private static void DrawWingWithGlow(Texture2D tex, Vector2 pos, float rot, Vector2 origin, float scale, Color glowColor)
    {
        Main.EntitySpriteDraw(tex, pos, null, glowColor, rot, origin, scale * 1.04f, SpriteEffects.None);
        Main.EntitySpriteDraw(tex, pos, null, Color.White, rot, origin, scale, SpriteEffects.None);
    }

    private static NPC? FindNearestSeraphTarget(Vector2 pos, float maxRadius)
    {
        NPC? best = null;
        float bestDistSq = maxRadius * maxRadius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.CountsAsACritter)
                continue;

            float dSq = Vector2.DistanceSquared(pos, n.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = n;
            }
        }
        return best;
    }

    public override void PostAI(Projectile projectile)
    {
        if (!IsBloodSeraph)
            return;

        if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active || owner.dead || !owner.TryGetModPlayer(out BloodShepherdPlayer bsp) || bsp.ActiveProfile == null)
        {
            RevertSeraph(projectile);
            return;
        }

        if (!Main.dedServ)
        {
            float urgency = _seraphRemainingTicks < 120
                ? 1f + 0.45f * MathF.Sin(Main.GlobalTimeWrappedHourly * 26f)
                : 1f;

            Lighting.AddLight(projectile.Center, new Vector3(1.05f, 0.12f, 0.24f) * urgency);

            // Пепельно-кровавый шлейф за телом
            if (Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    ParticlePresets.AbyssAsh,
                    projectile.Center + Main.rand.NextVector2Circular(14f, 12f),
                    -projectile.velocity * 0.12f + new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-0.6f, 0.3f)),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.05f),
                    lifetimeOverride: Main.rand.Next(18, 28)
                );
            }
            _seraphRemainingTicks--;
        if (_seraphRemainingTicks <= 0)
        {
            Vector2 explosionPos = projectile.Center;
            BloodShepherdProfile cfg = _profile ?? bsp.ActiveProfile;
            RevertSeraph(projectile);
            bsp.SpawnBloodCloud(explosionPos, cfg);
        }

            // Капли крови, срывающиеся с нижних перьев крыльев
            if (Main.rand.NextBool(4))
            {
                float wingSide = Main.rand.NextBool() ? -1f : 1f;
                Vector2 wingTip = projectile.Center + new Vector2(wingSide * Main.rand.NextFloat(12f, 24f), Main.rand.NextFloat(6f, 16f));
                Dust blood = Dust.NewDustPerfect(
                    wingTip,
                    DustID.Blood,
                    new Vector2(wingSide * 0.35f, Main.rand.NextFloat(1.3f, 2.6f)),
                    Alpha: 70,
                    Scale: Main.rand.NextFloat(0.95f, 1.3f)
                );
                blood.noGravity = false;
            }

            // Перед самым взрывом (последние 1.5 сек) из глаза начинают вырываться алые иглы
            if (_seraphRemainingTicks < 90 && Main.rand.NextBool(3))
            {
                Vector2 burstVel = Main.rand.NextVector2CircularEdge(2.8f, 2.8f);
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    projectile.Center,
                    burstVel,
                    scaleMult: 0.75f,
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsBloodSeraph)
            modifiers.SourceDamage += _damageBonus;
    }

    public override Color? GetAlpha(Projectile projectile, Color lightColor)
    {
        if (!IsBloodSeraph)
            return null;

        return Color.Lerp(lightColor, new Color(255, 45, 75), 0.72f);
    }

    private void RevertSeraph(Projectile projectile)
    {
        IsBloodSeraph = false;
        _seraphRemainingTicks = 0;
        if (_originalDamageType != null)
            projectile.DamageType = _originalDamageType;
    }
}
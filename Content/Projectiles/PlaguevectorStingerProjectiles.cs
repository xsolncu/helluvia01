#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ЛКМ Plaguevector Stinger: резкий выпад кинжалом, проецирующий далеко вперёд (370px)
/// мощный технологично-ядовитый конус PlagueConeStrike.fx и накладывающий 5 стаков TOXYN (5.0с = 300 тиков -> ровно 100 макс. стаков!).
/// </summary>
public sealed class PlaguevectorConeHoldout : ModProjectile
{
    public override string Texture => PlaguevectorStinger.AssetPath;

    private const float ConeLengthPx = 370f;
    private const float ConeHalfAngleRad = 0.56f; // ~32° полуугол (64° полный конус!)
    private const int ToxynStacksPerHit = 5;
    private const int ToxynDurationTicks = 5 * 60; // 5.0с × 4 удара/с × 5 стаков = 100 макс. стаков!

    private static readonly Color DarkObsidian = new(6, 16, 11);
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color TechCyan = new(74, 248, 184);
    private static readonly Color AcidCore = new(238, 255, 208);

    private int Step => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int Duration => Math.Max(15, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _originWorld;
    private float _thrustExtend;
    private bool _afterglowEmitted;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 20;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= Duration - 3) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = Vector2.Clamp(_originWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 toTarget = closest - _originWorld;
        float dist = toTarget.Length();
        if (dist > ConeLengthPx)
            return false;
        if (dist < 42f)
            return true;

        float angDiff = MathF.Abs(MathHelper.WrapAngle(toTarget.ToRotation() - _aimAngle));
        return angDiff <= ConeHalfAngleRad + 0.08f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= Step == 1 ? 1.12f : 1.00f;
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            ToxynSystem.ApplyToxyn(
                target,
                owner,
                stacks: ToxynStacksPerHit,
                durationTicks: ToxynDurationTicks,
                weaponPotency: 1.15f,
                sourceClass: ModContent.GetInstance<DaggerDamageClass>()
            );
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 9f, 32f, PlagueGreen, AcidCore, 0.89f, 7, 14, 1.18f, coneAngle: _aimAngle, coneSpread: 1.2f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueHexSparkParticle, target.Center, 6, 3.5f, 12f, 0.72f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _afterglowEmitted || _age < 3)
            return;
        _afterglowEmitted = true;
        PlaguevectorVfxSystem.EmitConeAfterglow(_originWorld, _aimAngle, ConeLengthPx, ConeHalfAngleRad, intensity: 0.78f, opacity: 0.72f, maxAge: 10);
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.5f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PlaguevectorStingerPlayer>();

        // Мгновенный срыв ЛКМ в ПКМ-обход снарядов при нажатии ПКМ возле вражеского снаряда!
        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            if (pp.CyberAssassinateCooldown <= 0 && pp.DetectNearbyHostileProjectile(PlaguevectorStingerPlayer.ProximityProjectileTriggerPx, out _, out int shooterIdx))
            {
                Vector2 aimNow = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                pp.StartCyberAssassinateCooldown();
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    aimNow,
                    ModContent.ProjectileType<PlaguevectorCyberAssassinateHoldout>(),
                    Projectile.damage,
                    Projectile.knockBack * 1.4f,
                    Projectile.owner,
                    ai0: ItemType,
                    ai1: shooterIdx
                );
                Projectile.Kill();
                return;
            }
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Step == 1 ? 0.44f : 0.30f, Volume = 0.85f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.52f, Volume = 0.42f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 34f, 9, 12f, 34f, PlagueGreen, AcidCore, 0.89f, 6, 13, 1.15f,
                    coneAngle: _aimAngle, coneSpread: ConeHalfAngleRad * 1.7f
                );
            }
        }

        _age++;
        int dur = Duration;
        Projectile.timeLeft = Math.Max(1, dur - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float t = MathHelper.Clamp(_age / (float)dur, 0f, 1f);
        float punch = t < 0.42f ? EaseOutExpo(t / 0.42f) : (1f - MathF.Pow((t - 0.42f) / 0.58f, 1.6f));
        _thrustExtend = MathHelper.Lerp(-10f, 30f, punch);

        float tilt = (Step == 1 ? -0.14f : 0.14f) * _facing * (1f - punch);
        float armRot = (_aimAngle + tilt) - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);

        Projectile.Center = handWorld + _aimDir * _thrustExtend;
        _originWorld = owner.MountedCenter + _aimDir * 24f;

        if (_age >= dur)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)Duration, 0f, 1f);
        float env = MathF.Sin(MathF.Min(1f, t * 1.12f) * MathHelper.Pi);

        // 1. Главный высокотехнологичный ядовитый конус PlagueConeStrike.fx (370px вперёд!)
        EffectDrawing.DrawPlagueConeStrike(
            Main.spriteBatch,
            originWorld: _originWorld,
            rotation: _aimAngle,
            lengthPx: ConeLengthPx,
            coneHalfAngleRad: ConeHalfAngleRad,
            progress01: t,
            opacity: 0.96f * MathF.Max(0.15f, env),
            intensity01: Step == 1 ? 0.88f : 0.76f,
            seed: Projectile.identity * 4.7f + Step * 11.3f
        );

        // 2. Тонкая электрическая дуга вдоль оси конуса на пике выпада
        if (t < 0.65f)
        {
            float boltOp = (1f - t / 0.65f) * 0.85f;
            Vector2 p0 = _originWorld + _aimDir * 26f;
            Vector2 p1 = _originWorld + _aimDir * (ConeLengthPx * MathHelper.Lerp(0.45f, 0.96f, t));
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, p0 - Main.screenPosition, p1 - Main.screenPosition,
                seed: Projectile.identity * 9.1f + MathF.Floor(Main.GlobalTimeWrappedHourly * 26f),
                thicknessPx: 2.6f * boltOp, maxDisplacementPx: 16f, opacity: boltOp,
                darkShadowColor: DarkObsidian, primaryGlowColor: PlagueGreen, coreColor: AcidCore, spawnBranches: false
            );
        }

        // 3. Острый блик на острие выпада
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (_originWorld + _aimDir * 68f) - Main.screenPosition,
            forwardRotation: _aimAngle,
            progress: t,
            maxLengthPx: 145f,
            maxThicknessPx: 11f,
            darkColor: DarkObsidian,
            glowColor: TechCyan,
            coreColor: AcidCore,
            opacity: env * 0.92f,
            crossRatio: 0.55f
        );

        // 4. Сам спрайт Plaguevector Stinger в руке во время выпада
        Texture2D tex = EffectDrawing.Texture(PlaguevectorStinger.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(PlaguevectorStinger.GlowAssetPath).Value;
        bool flip = _facing < 0;
        const float tipAng = -0.7815f;
        Vector2 origin = new(77f, flip ? (tex.Height - 174f) : 174f);
        float drawRot = _aimAngle + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, pos, null, Color.White, drawRot, origin, 0.255f, fx);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(PlagueGreen, 2.35f), drawRot, origin, 0.255f, fx);
        return false;
    }
}

/// <summary>
/// ПКМ Plaguevector Stinger (при нажатии возле ЛЮБОГО вражеского снаряда):
/// 1) Фаза 1 (EvadeDash): Предиктивный 19-лучевой слалом-навигатор с упреждением позиций всех вражеских
///    снарядов на 4 тика вперёд (pos + vel*t) — плавно и красиво огибает плотные пулевые завесы по S-траектории!
///    Оставляет идеально гладкую 2-слойную ленту (DrawSeamlessTaperedTrailMesh), научные зелёные
///    голографические скан-сетки (PlagueSciScanGrid.fx) и настоящие полупрозрачные кибер-afterimages игрока!
/// 2) Фаза 2 (BackstabCone): На дистанции <=200px — технологичный телепорт за спину цели +
///    мощнейший 520px конус PlagueConeStrike.fx (+25 TOXYN, 5.20x Крит)!
/// 3) Фаза 3 (SafeExtraction): Безопасная экстракция минимум в 400px от цели в точку без вражеских снарядов!
/// </summary>
public sealed class PlaguevectorCyberAssassinateHoldout : ModProjectile
{
    public override string Texture => PlaguevectorStinger.AssetPath;

    private const int MaxEvadeTicks = 34;
    private const int BackstabConeTicks = 10;
    private const float SlalomSpeedPx = 26f;
    private const float TeleportTriggerDistPx = 150f;
    private const float BackstabConeLengthPx = 520f;
    private const float BackstabConeHalfAngle = 0.68f;
    private const float SafeExtractMinDistPx = 400f;
    private const int BackstabToxynStacks = 25;
    private const int TrailCap = 88;

    private static readonly Color DarkObsidian = new(6, 16, 11);
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color TechCyan = new(74, 248, 184);
    private static readonly Color AcidCore = new(238, 255, 208);

    private static readonly EffectDrawing.BurningShockwaveProfile PlagueBackstabWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = AcidCore,
            MidColor = PlagueGreen,
            TrailColor = DarkObsidian,
            StartRadiusPx = 24f,
            MaxRadiusPx = 335f,
            EdgeThicknessPx = 28f,
            TrailLengthPx = 128f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.5f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 7.4f,
            ExpandEasePower = 2.08f
        };

    private struct ThreatSnap
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Radius;
    }

    private enum Phase { EvadeDash = 0, BackstabCone = 1 }

    private readonly Vector2[] _slalomTrail = new Vector2[TrailCap];
    private int _slalomTrailCount;
    private readonly ThreatSnap[] _threats = new ThreatSnap[96];

    private int ItemType => (int)Projectile.ai[0];
    private int ForcedOrParriedNpcIdx => (int)Projectile.ai[1];
    private Phase _phase = Phase.EvadeDash;
    private int _phaseTicks;
    private int _targetNpcIdx = -1;
    private Vector2 _targetFallbackWorld;
    private Vector2 _moveDir = Vector2.UnitX;
    private Vector2 _lastGridPos;
    private Vector2 _coneOrigin;
    private float _coneAngle;
    private int _facing = 1;
    private bool _ribbonHandedOff;
    private bool _extracted;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = MaxEvadeTicks + BackstabConeTicks + 14;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_phase == Phase.BackstabCone && _phaseTicks >= 1 && _phaseTicks <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != Phase.BackstabCone)
            return false;

        Vector2 closest = Vector2.Clamp(_coneOrigin, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 toTarget = closest - _coneOrigin;
        float dist = toTarget.Length();
        if (dist > BackstabConeLengthPx)
            return false;
        if (dist < 64f)
            return true;

        float angDiff = MathF.Abs(MathHelper.WrapAngle(toTarget.ToRotation() - _coneAngle));
        return angDiff <= BackstabConeHalfAngle + 0.12f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 5.20f;
        modifiers.ArmorPenetration += 45;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            ToxynSystem.ApplyToxyn(
                target,
                owner,
                stacks: BackstabToxynStacks,
                durationTicks: 5 * 60,
                weaponPotency: 1.30f,
                sourceClass: ModContent.GetInstance<DaggerDamageClass>()
            );
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 26, 12f, 46f, PlagueGreen, AcidCore, 0.89f, 8, 18, 1.48f, coneAngle: _coneAngle, coneSpread: 1.55f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueHexSparkParticle, target.Center, 16, 4.5f, 18f, 0.88f, 1.65f);
        }
    }

    private void PushTrailPoint(Vector2 pt)
    {
        if (_slalomTrailCount > 0 && Vector2.DistanceSquared(pt, _slalomTrail[0]) < 4f)
            return;

        int keep = Math.Min(_slalomTrailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _slalomTrail[i] = _slalomTrail[i - 1];
        _slalomTrail[0] = pt;
        _slalomTrailCount = keep + 1;
    }

    private void HandOffSmoothRibbon()
    {
        if (_ribbonHandedOff || _slalomTrailCount < 3)
            return;
        _ribbonHandedOff = true;
        if (!Main.dedServ)
            PlaguevectorVfxSystem.EmitSmoothSlalomRibbon(_slalomTrail.AsSpan(0, _slalomTrailCount), widthPx: 46f, opacity: 0.94f, maxAge: 34);
    }

    public override void OnKill(int timeLeft) => HandOffSmoothRibbon();

    private NPC? AcquireTarget(Player owner)
    {
        // Приоритет 1: цель, чей снаряд мы запарировали (или цель, чей научный скан нажали ЛКМ)!
        int preferred = ForcedOrParriedNpcIdx;
        if (preferred >= 0 && preferred < Main.maxNPCs)
        {
            NPC pref = Main.npc[preferred];
            if (pref.active && !pref.friendly && !pref.dontTakeDamage && pref.life > 0
                && !ShadowStepPlayer.IsProjectileLikeNPC(pref)
                && Vector2.DistanceSquared(owner.MountedCenter, pref.Center) <= 1850f * 1850f)
            {
                return pref;
            }
        }

        // Приоритет 2: враг / босс с НАИБОЛЬШИМ здоровьем в пределах арены!
        NPC? best = null;
        long bestHpScore = -1;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;

            if (Vector2.DistanceSquared(owner.MountedCenter, n.Center) > 1650f * 1650f)
                continue;

            long hpScore = (long)n.lifeMax * 2L + n.life + (n.boss ? 500000L : 0L);
            if (hpScore > bestHpScore)
            {
                bestHpScore = hpScore;
                best = n;
            }
        }
        return best;
    }

    private Vector2 GetCurrentTargetCenter()
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[_targetNpcIdx];
            if (n.active && !n.friendly && n.life > 0)
            {
                _targetFallbackWorld = n.Center;
                return n.Center;
            }
        }
        return _targetFallbackWorld;
    }

    private int GetCurrentTargetFacing()
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[_targetNpcIdx];
            if (n.active && !n.friendly && n.life > 0)
            {
                if (MathF.Abs(n.velocity.X) > 0.65f)
                    return n.velocity.X >= 0f ? 1 : -1;
                return n.direction >= 0 ? 1 : -1;
            }
        }
        return _moveDir.X >= 0f ? 1 : -1;
    }

    /// <summary>
    /// Предиктивный 19-лучевой слалом-навигатор (упреждение на 4 тика вперёд по всем снарядам!):
    /// оценивает 19 направлений в веере -85°..+85° от цели, прогнозирует будущее положение каждого
    /// вражеского снаряда (pos + vel * step) и выбирает самый чистый, плавный S-коридор сквозь пулевую завесу!
    /// </summary>
    private Vector2 ComputePredictiveSlalomDirection(Player owner, Vector2 desiredDir)
    {
        Vector2 origin = owner.MountedCenter;
        int threatCount = 0;

        // 1. Собираем все ближайшие вражеские снаряды (Projectile + снаряды-NPC) в радиусе 520px
        const float scanRadSq = 520f * 520f;
        for (int i = 0; i < Main.maxProjectiles && threatCount < _threats.Length; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;
            if (Vector2.DistanceSquared(origin, p.Center) > scanRadSq)
                continue;

            _threats[threatCount++] = new ThreatSnap
            {
                Pos = p.Center,
                Vel = p.velocity,
                Radius = MathF.Max(p.width, p.height) * 0.5f + 10f
            };
        }

        for (int i = 0; i < Main.maxNPCs && threatCount < _threats.Length; i++)
        {
            NPC n = Main.npc[i];
            if (!ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;
            if (Vector2.DistanceSquared(origin, n.Center) > scanRadSq)
                continue;

            _threats[threatCount++] = new ThreatSnap
            {
                Pos = n.Center,
                Vel = n.velocity,
                Radius = MathF.Max(n.width, n.height) * 0.5f + 10f
            };
        }

        float baseAng = desiredDir.ToRotation();
        float bestScore = float.MinValue;
        Vector2 bestDir = desiredDir;

        // 2. 19 лучей от -85° до +85°, проверка зазора на 4 горизонтах вперёд!
        const float maxFanRad = 1.4835f; // ~85 deg
        const float safeMargin = 62f;
        int pw = owner.width;
        int ph = owner.height;

        for (int k = -9; k <= 9; k++)
        {
            float candAng = baseAng + (k / 9f) * maxFanRad;
            Vector2 candDir = candAng.ToRotationVector2();

            float minClear = 160f;
            float dangerPenalty = 0f;
            float tilePenalty = 0f;

            for (int h = 1; h <= 4; h++)
            {
                Vector2 sampleCenter = origin + candDir * (SlalomSpeedPx * h);

                if (h <= 2 && Collision.SolidCollision(sampleCenter - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph))
                    tilePenalty += h == 1 ? 520f : 260f;

                for (int ti = 0; ti < threatCount; ti++)
                {
                    ref readonly ThreatSnap th = ref _threats[ti];
                    Vector2 predPos = th.Pos + th.Vel * h;
                    float clear = Vector2.Distance(sampleCenter, predPos) - th.Radius;
                    if (clear < minClear)
                        minClear = clear;

                    if (clear < safeMargin)
                    {
                        float norm = MathF.Max(0f, clear) / safeMargin;
                        float inv = 1f - norm;
                        dangerPenalty += inv * inv * (h <= 2 ? 360f : 175f);
                    }
                }
            }

            float progressScore = Vector2.Dot(candDir, desiredDir) * 98f;
            float smoothScore = Vector2.Dot(candDir, _moveDir) * 72f;
            float gapCenterBonus = MathF.Min(minClear, 98f) * 1.18f;
            float score = progressScore + smoothScore + gapCenterBonus - dangerPenalty - tilePenalty;

            if (score > bestScore)
            {
                bestScore = score;
                bestDir = candDir;
            }
        }

        return bestDir;
    }

    private void ExecuteTeleportBehindTarget(Player owner, PlaguevectorStingerPlayer pp)
    {
        HandOffSmoothRibbon();

        Vector2 preTelePos = owner.MountedCenter;
        Vector2 targetCenter = GetCurrentTargetCenter();
        int targetFacing = GetCurrentTargetFacing();

        float backOffset = 78f;
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && Main.npc[_targetNpcIdx].active)
            backOffset = Math.Clamp(Main.npc[_targetNpcIdx].width * 0.55f + 46f, 64f, 130f);

        Vector2 behindSpot = targetCenter + new Vector2(-targetFacing * backOffset, -10f);
        if (Collision.SolidCollision(behindSpot - owner.Size * 0.5f, owner.width, owner.height))
            behindSpot = targetCenter + new Vector2(0f, -backOffset);

        MeleeMotionHelper.SafeStepMove(owner, behindSpot - owner.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        owner.velocity = Vector2.Zero;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        Vector2 strikeDir = (targetCenter - owner.MountedCenter).SafeNormalize(new Vector2(targetFacing, 0f));
        _coneAngle = strikeDir.ToRotation();
        _facing = strikeDir.X >= 0f ? 1 : -1;
        _coneOrigin = owner.MountedCenter + strikeDir * 14f;
        owner.ChangeDir(_facing);

        _phase = Phase.BackstabCone;
        _phaseTicks = 0;
        pp.GrantFullImmunity(BackstabConeTicks + 8, cyberGlow: true);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.42f, Volume = 0.94f }, preTelePos);
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.12f, Volume = 0.96f }, owner.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 1.0f }, owner.MountedCenter);

            PlaguevectorVfxSystem.EmitAfterimage(preTelePos, _facing, (owner.MountedCenter - preTelePos).ToRotation(), opacity: 0.95f, maxAge: 24, isDecoy: true, playerWhoAmI: owner.whoAmI);
            PlaguevectorVfxSystem.EmitSciScanGrid(preTelePos, widthPx: 148f, heightPx: 122f, rotation: 0f, opacity: 0.92f, maxAge: 28);
            PlaguevectorVfxSystem.EmitTeleportMatrix(preTelePos, startDiam: 82f, endDiam: 235f, mode: 0f, opacity: 0.98f, maxAge: 24);
            PlaguevectorVfxSystem.EmitCyberDashSegment(preTelePos, owner.MountedCenter, widthPx: 74f, opacity: 0.96f, maxAge: 22);
            PlaguevectorVfxSystem.EmitSciScanGrid(owner.MountedCenter, widthPx: 162f, heightPx: 136f, rotation: 0f, opacity: 0.94f, maxAge: 30);
            PlaguevectorVfxSystem.EmitTeleportMatrix(owner.MountedCenter, startDiam: 90f, endDiam: 260f, mode: 0f, opacity: 1.0f, maxAge: 26);

            EffectDrawing.SpawnParallaxNeedleWave(targetCenter, 34, 12f, 52f, PlagueGreen, AcidCore, 0.89f, 8, 19, 1.54f, coneAngle: _coneAngle, coneSpread: 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueHexSparkParticle, owner.MountedCenter, 18, 4.5f, 18f, 0.85f, 1.60f);

            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, PlagueGreen, "CYBER BACKSTAB! +25 TOXYN", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    targetCenter, strikeDir, 9.2f, 12f, 13, 1250f
                ));
            }
        }
    }

    private void ExecuteSafeExtraction(Player owner, PlaguevectorStingerPlayer pp)
    {
        if (_extracted)
            return;
        _extracted = true;

        Vector2 preExtractPos = owner.MountedCenter;
        Vector2 targetCenter = GetCurrentTargetCenter();
        Vector2 safeSpot = pp.FindSafeExtractionSpot(targetCenter, minDistFromAvoid: SafeExtractMinDistPx, maxDistFromAvoid: 680f, minProjectileClearance: 205f);

        MeleeMotionHelper.SafeStepMove(owner, safeSpot - owner.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        owner.velocity = new Vector2(0f, -2.8f);
        owner.fallStart = (int)(owner.position.Y / 16f);
        pp.GrantFullImmunity(24, cyberGlow: true);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.55f, Volume = 0.92f }, owner.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.35f, Volume = 0.72f }, owner.MountedCenter);

            PlaguevectorVfxSystem.EmitConeAfterglow(_coneOrigin, _coneAngle, BackstabConeLengthPx, BackstabConeHalfAngle, intensity: 1.0f, opacity: 0.94f, maxAge: 18);
            PlaguevectorVfxSystem.EmitAfterimage(preExtractPos, _facing, (owner.MountedCenter - preExtractPos).ToRotation(), opacity: 0.94f, maxAge: 24, isDecoy: true, playerWhoAmI: owner.whoAmI);
            PlaguevectorVfxSystem.EmitSciScanGrid(preExtractPos, widthPx: 142f, heightPx: 118f, rotation: 0f, opacity: 0.88f, maxAge: 28);
            PlaguevectorVfxSystem.EmitTeleportMatrix(preExtractPos, startDiam: 86f, endDiam: 245f, mode: 0f, opacity: 0.96f, maxAge: 24);
            PlaguevectorVfxSystem.EmitCyberDashSegment(preExtractPos, owner.MountedCenter, widthPx: 76f, opacity: 0.94f, maxAge: 24);
            PlaguevectorVfxSystem.EmitSciScanGrid(owner.MountedCenter, widthPx: 168f, heightPx: 140f, rotation: 0f, opacity: 0.95f, maxAge: 34);
            PlaguevectorVfxSystem.EmitTeleportMatrix(owner.MountedCenter, startDiam: 96f, endDiam: 275f, mode: 0f, opacity: 1.0f, maxAge: 28);

            EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 10f, 38f, TechCyan, AcidCore, 0.89f, 8, 16, 1.32f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueDigitalGlitchParticle, owner.MountedCenter, 16, 4f, 16f, 0.85f, 1.50f);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PlaguevectorStingerPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ФАЗА 1: ГЛАДКИЙ СЛАЛОМ-ОБХОД ВСЕХ СНАРЯДОВ ПО КРАСИВОЙ ТРАЕКТОРИИ ДО 200px!
        // =====================================================================
        if (_phase == Phase.EvadeDash)
        {
            pp.GrantFullImmunity(6, cyberGlow: true);

            if (_phaseTicks == 0)
            {
                NPC? t = AcquireTarget(owner);
                _targetNpcIdx = t != null ? t.whoAmI : -1;
                _targetFallbackWorld = t != null
                    ? t.Center
                    : owner.MountedCenter + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 480f;
                _moveDir = (_targetFallbackWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                _facing = _moveDir.X >= 0f ? 1 : -1;
                _lastGridPos = owner.MountedCenter;
                PushTrailPoint(owner.MountedCenter);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.25f, Volume = 0.95f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.50f, Volume = 0.90f }, owner.MountedCenter);
                    PlaguevectorVfxSystem.EmitSciScanGrid(owner.MountedCenter, widthPx: 145f, heightPx: 115f, rotation: _moveDir.ToRotation() * 0.15f, opacity: 0.92f, maxAge: 34);
                    PlaguevectorVfxSystem.EmitTeleportMatrix(owner.MountedCenter, startDiam: 70f, endDiam: 195f, mode: 0f, opacity: 0.95f, maxAge: 20);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 20, 10f, 38f, PlagueGreen, AcidCore, 0.89f, 7, 16, 1.32f);
                }
            }

            _phaseTicks++;
            Vector2 targetCenter = GetCurrentTargetCenter();
            Vector2 toTarget = targetCenter - owner.MountedCenter;
            float distToTarget = toTarget.Length();

            if (distToTarget <= TeleportTriggerDistPx || _phaseTicks >= MaxEvadeTicks)
            {
                ExecuteTeleportBehindTarget(owner, pp);
                return;
            }

            Vector2 desiredDir = toTarget / MathF.Max(1f, distToTarget);
            Vector2 slalomDir = ComputePredictiveSlalomDirection(owner, desiredDir);
            // Плавный поворот без острых углов -> текучая грациозная S-дуга!
            _moveDir = Vector2.Lerp(_moveDir, slalomDir, 0.52f).SafeNormalize(desiredDir);
            _facing = _moveDir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            float stepPx = MathF.Min(SlalomSpeedPx, MathF.Max(18f, distToTarget - TeleportTriggerDistPx + 14f));
            Vector2 prevPos = owner.MountedCenter;
            MeleeMotionHelper.SafeStepMove(owner, _moveDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            Vector2 newPos = owner.MountedCenter;
            owner.velocity = _moveDir * 10f;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            Projectile.Center = newPos;

            // Записываем промежуточную и конечную точки для сверхгладкой слалом-ленты!
            PushTrailPoint(Vector2.Lerp(prevPos, newPos, 0.5f));
            PushTrailPoint(newPos);

            if (!Main.dedServ)
            {
                // Настоящие полупрозрачные кибер-голограммы игрока каждые 2 тика!
                if (_phaseTicks % 2 == 0)
                    PlaguevectorVfxSystem.EmitAfterimage(prevPos, _facing, _moveDir.ToRotation(), opacity: 0.88f, maxAge: 20, isDecoy: false, playerWhoAmI: owner.whoAmI);

                // Научные зелёные голографические скан-сетки позади игрока каждые ~88px!
                if (Vector2.DistanceSquared(_lastGridPos, newPos) >= 88f * 88f)
                {
                    Vector2 gridCenter = Vector2.Lerp(_lastGridPos, newPos, 0.45f) + Main.rand.NextVector2Circular(14f, 14f);
                    float w = Main.rand.NextFloat(105f, 148f);
                    float h = Main.rand.NextFloat(82f, 118f);
                    float tilt = Main.rand.NextFloat(-0.22f, 0.22f);
                    PlaguevectorVfxSystem.EmitSciScanGrid(gridCenter, widthPx: w, heightPx: h, rotation: tilt, opacity: 0.86f, maxAge: 34);
                    _lastGridPos = newPos;
                }

                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.PlagueVenomNeedleParticle : EffectDrawing.PlagueDigitalGlitchParticle,
                    newPos + Main.rand.NextVector2Circular(10f, 10f),
                    -_moveDir * Main.rand.NextFloat(3.5f, 9f),
                    scaleMult: Main.rand.NextFloat(0.72f, 1.24f),
                    lifetimeOverride: 14
                );
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: МОЩНЕЙШИЙ КОНУС В СПИНУ -> ФАЗА 3: БЕЗОПАСНАЯ ЭКСТРАКЦИЯ >=400px!
        // =====================================================================
        _phaseTicks++;
        pp.GrantFullImmunity(6, cyberGlow: true);
        owner.ChangeDir(_facing);
        owner.velocity = Vector2.Zero;
        owner.gravity = 0f;

        float armRot = _coneAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + _coneAngle.ToRotationVector2() * 24f;

        if (_phaseTicks >= BackstabConeTicks)
        {
            ExecuteSafeExtraction(owner, pp);
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_phase == Phase.EvadeDash)
        {
            // Живая сверхгладкая 2-слойная лента слалома прямо за игроком (0 рваных стыков!)
            if (_slalomTrailCount >= 3)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, _slalomTrail[0], _slalomTrail.AsSpan(1, _slalomTrailCount - 1),
                    48f, DarkObsidian, PlagueGreen, TechCyan, 0.90f, 0.56f
                );
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, _slalomTrail[0], _slalomTrail.AsSpan(1, _slalomTrailCount - 1),
                    17f, PlagueGreen, AcidCore, Color.White, 0.98f, 0.72f
                );
            }
            return false;
        }

        float p = MathHelper.Clamp(_phaseTicks / (float)BackstabConeTicks, 0f, 1f);
        float fade = 1f - p * p;
        Vector2 impactPt = _coneOrigin + _coneAngle.ToRotationVector2() * 145f;

        // 1. МОЩНЕЙШИЙ бэкстаб-конус PlagueConeStrike.fx (520px!)
        EffectDrawing.DrawPlagueConeStrike(
            Main.spriteBatch,
            originWorld: _coneOrigin,
            rotation: _coneAngle,
            lengthPx: BackstabConeLengthPx,
            coneHalfAngleRad: BackstabConeHalfAngle,
            progress01: p,
            opacity: 1.0f,
            intensity01: 1.0f,
            seed: Projectile.identity * 7.3f
        );

        // 2. Ударная волна + лучи + молнии в точке бэкстаба
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, impactPt, p, in PlagueBackstabWave, opacity: 1.12f);
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            impactPt - Main.screenPosition,
            diameterPx: MathHelper.Lerp(110f, 360f, p),
            rotation: Main.GlobalTimeWrappedHourly * 4.2f,
            outerColor: DarkObsidian,
            innerColor: PlagueGreen,
            coreColor: AcidCore,
            intensity: 1.15f * fade,
            rayDensity: 1.62f,
            coreRadius: 0.16f
        );

        Vector2 boltEnd = _coneOrigin + _coneAngle.ToRotationVector2() * (BackstabConeLengthPx * 0.92f);
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, _coneOrigin - Main.screenPosition, boltEnd - Main.screenPosition,
            seed: MathF.Floor(Main.GlobalTimeWrappedHourly * 24f) * 5.3f + Projectile.identity,
            thicknessPx: 4.4f * fade, maxDisplacementPx: 26f, opacity: 0.96f * fade,
            darkShadowColor: DarkObsidian, primaryGlowColor: PlagueGreen, coreColor: AcidCore, spawnBranches: true
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: impactPt - Main.screenPosition,
            forwardRotation: _coneAngle,
            progress: p,
            maxLengthPx: 410f,
            maxThicknessPx: 26f,
            darkColor: DarkObsidian,
            glowColor: TechCyan,
            coreColor: AcidCore,
            opacity: fade,
            crossRatio: 0.62f
        );

        Texture2D tex = EffectDrawing.Texture(PlaguevectorStinger.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(PlaguevectorStinger.GlowAssetPath).Value;
        bool flip = _facing < 0;
        const float tipAng = -0.7815f;
        Vector2 origin = new(77f, flip ? (tex.Height - 174f) : 174f);
        float drawRot = _coneAngle + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, pos, null, Color.White, drawRot, origin, 0.27f, fx);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(PlagueGreen, 2.75f), drawRot, origin, 0.27f, fx);
        return false;
    }
}

/// <summary>
/// Периодический авиаудар Plaguebringer Goliath (КД 20 секунд):
/// пролетает над целью с нашим чётким 256×256 спрайтом Goliath + _Glow (без сломанной нарезки листов!)
/// и выпускает 3 самонаводящиеся ядовитые ракеты (каждая по 10 стаков TOXYN!).
/// </summary>
public sealed class PlaguebringerAirstrikeDrone : ModProjectile
{
    public override string Texture => PlaguevectorStinger.DroneAssetPath;

    private const int TotalFlightTicks = 64;
    private const int TrailCap = 24;

    private static readonly Color DarkObsidian = new(6, 18, 12);
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color TechCyan = new(68, 248, 182);
    private static readonly Color AcidCore = new(238, 255, 208);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private int FlyDir => Projectile.ai[1] >= 0f ? 1 : -1;

    private int _age;
    private int _rocketsFired;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 112;
        Projectile.height = 84;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalFlightTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (_age == 0)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.58f, Volume = 0.65f }, Projectile.Center);
                PlaguevectorVfxSystem.EmitTeleportMatrix(Projectile.Center, startDiam: 115f, endDiam: 290f, mode: 0f, opacity: 0.96f, maxAge: 24);
                PlaguevectorVfxSystem.EmitSciScanGrid(Projectile.Center, widthPx: 170f, heightPx: 140f, rotation: 0f, opacity: 0.85f, maxAge: 28);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalFlightTicks - _age + 2);

        float t = MathHelper.Clamp(_age / (float)TotalFlightTicks, 0f, 1f);
        Vector2 step = new(FlyDir * 15.5f, MathF.Sin(t * MathHelper.Pi * 2f) * 2.4f);
        Projectile.Center += step;

        // Плавная непрерывная лента реактивного шлейфа позади Голиафа
        Vector2 exhaustPos = Projectile.Center + new Vector2(-FlyDir * 58f, 14f);
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = exhaustPos;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 2 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.PlagueHexSparkParticle,
                exhaustPos + Main.rand.NextVector2Circular(12f, 10f),
                new Vector2(-FlyDir * Main.rand.NextFloat(4f, 9f), Main.rand.NextFloat(-1.5f, 1.5f)),
                scaleMult: 0.85f,
                lifetimeOverride: 16
            );
        }

        // 4 ядовитые ракеты (на тиках 14, 23, 32, 41), каждая вешает ровно 10 стаков TOXYN!
        if (Projectile.owner == Main.myPlayer && (_age == 14 || _age == 23 || _age == 32 || _age == 41) && _rocketsFired < 4)
        {
            _rocketsFired++;
            Vector2 launchPos = Projectile.Center + new Vector2(FlyDir * 18f, 24f);
            Vector2 aim = new Vector2(FlyDir * 0.75f, 0.66f);
            if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
                aim = (Main.npc[TargetNpcIdx].Center - launchPos).SafeNormalize(aim);

            float spread = (_rocketsFired - 2.5f) * 0.16f;
            Vector2 initVel = aim.RotatedBy(spread) * 14.5f;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                launchPos,
                initVel,
                ModContent.ProjectileType<PlaguebringerToxicRocket>(),
                (int)MathF.Round(Projectile.damage * 1.45f),
                5.5f,
                Projectile.owner,
                ai0: TargetNpcIdx
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item11 with { Pitch = -0.25f, Volume = 0.88f }, launchPos);
                EffectDrawing.SpawnParallaxNeedleWave(launchPos, 10, 8f, 26f, PlagueGreen, AcidCore, 0.89f, 6, 12, 1.05f, coneAngle: initVel.ToRotation(), coneSpread: 0.9f);
            }
        }

        if (_age >= TotalFlightTicks)
        {
            if (!Main.dedServ)
                PlaguevectorVfxSystem.EmitTeleportMatrix(Projectile.Center, startDiam: 100f, endDiam: 270f, mode: 0f, opacity: 0.92f, maxAge: 22);
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float t = MathHelper.Clamp(_age / (float)TotalFlightTicks, 0f, 1f);
        float alpha = MathF.Min(1f, _age / 7f) * MathF.Min(1f, (TotalFlightTicks - _age) / 8f);
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        // 1. Гладкий непрерывный реактивный шлейф позади брюшка Голиафа
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                32f * alpha, DarkObsidian, PlagueGreen, TechCyan, 0.82f * alpha, 0.62f
            );
        }

        // 2. Чёткий 256×256 спрайт Plaguebringer Goliath + неоновая _Glow маска (всегда цельный, без сломанных кадров!)
        Texture2D droneTex = EffectDrawing.Texture(PlaguevectorStinger.DroneAssetPath).Value;
        Texture2D droneGlow = EffectDrawing.Texture(PlaguevectorStinger.DroneGlowPath).Value;
        SpriteEffects dFx = FlyDir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 dOrig = droneTex.Size() * 0.5f;
        float wingBuzz = MathF.Sin(_age * 0.85f) * 0.045f;
        float scale = 0.82f;
        float glowPulse = 1.65f + 0.45f * MathF.Sin(_age * 0.65f);

        Main.EntitySpriteDraw(droneTex, screenPos, null, Color.White * alpha, FlyDir * 0.11f + wingBuzz, dOrig, scale, dFx);
        Main.EntitySpriteDraw(droneGlow, screenPos, null, EffectDrawing.Emission(PlagueGreen, glowPulse * alpha), FlyDir * 0.11f + wingBuzz, dOrig, scale, dFx);
        return false;
    }
}

/// <summary>
/// Самонаводящаяся ядовитая ракета Plaguebringer Goliath с гладким шлейфом:
/// при попадании взрывается PlagueTeleportMatrix.fx (195px AoE) и вешает ровно 10 стаков TOXYN!
/// </summary>
public sealed class PlaguebringerToxicRocket : ModProjectile
{
    public override string Texture => PlaguevectorStinger.RocketAssetPath;

    private const int RocketToxynStacks = 10;
    private const float BlastRadiusPx = 195f;
    private const int TrailCap = 18;

    private static readonly Color DarkObsidian = new(6, 18, 12);
    private static readonly Color PlagueGreen = new(118, 255, 50);
    private static readonly Color AcidCore = new(238, 255, 208);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int PreferredNpcIdx => (int)Projectile.ai[0];
    private bool _exploded;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
    }

    private NPC? FindHomingTarget()
    {
        if (PreferredNpcIdx >= 0 && PreferredNpcIdx < Main.maxNPCs)
        {
            NPC pref = Main.npc[PreferredNpcIdx];
            if (pref.active && !pref.friendly && !pref.dontTakeDamage && pref.life > 0)
                return pref;
        }

        NPC? best = null;
        float bestSq = 1200f * 1200f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    public override void AI()
    {
        NPC? target = FindHomingTarget();
        if (target != null)
        {
            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX)) * 23.5f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
        }

        if (Projectile.velocity.LengthSquared() > 0.1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        Vector2 tailPos = Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 18f;
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = tailPos;
        _trailCount = keep + 1;

        if (!Main.dedServ && Main.GameUpdateCount % 2 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.PlagueHexSparkParticle,
                tailPos,
                -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                scaleMult: 0.65f,
                lifetimeOverride: 13
            );
        }
    }

    private void DetonatePayload(NPC? directTarget)
    {
        if (_exploded)
            return;
        _exploded = true;

        Player owner = Main.player[Projectile.owner];
        if (owner.active && Projectile.owner == Main.myPlayer)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                    continue;
                if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                    continue;

                bool inBlast = n == directTarget || Vector2.DistanceSquared(n.Center, Projectile.Center) <= BlastRadiusPx * BlastRadiusPx;
                if (!inBlast)
                    continue;

                ToxynSystem.ApplyToxyn(
                    n,
                    owner,
                    stacks: RocketToxynStacks,
                    durationTicks: 5 * 60,
                    weaponPotency: 1.20f,
                    sourceClass: ModContent.GetInstance<DaggerDamageClass>()
                );

                if (n != directTarget)
                    n.SimpleStrikeNPC(Math.Max(1, (int)(Projectile.damage * 0.72f)), Projectile.velocity.X >= 0f ? 1 : -1, crit: false, knockBack: 3.5f, damageType: ModContent.GetInstance<DaggerDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.18f, Volume = 0.85f }, Projectile.Center);
            PlaguevectorVfxSystem.EmitTeleportMatrix(Projectile.Center, startDiam: 75f, endDiam: BlastRadiusPx * 1.45f, mode: 2f, opacity: 0.98f, maxAge: 24);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 18, 9f, 34f, PlagueGreen, AcidCore, 0.89f, 7, 16, 1.25f);
            ParticleSystem.SpawnBurst(EffectDrawing.PlagueHexSparkParticle, Projectile.Center, 14, 4f, 15f, 0.80f, 1.45f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => DetonatePayload(target);
    public override void OnKill(int timeLeft) => DetonatePayload(null);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                22f, DarkObsidian, PlagueGreen, AcidCore, 0.90f, 0.65f
            );
        }

        Texture2D tex = EffectDrawing.Texture(PlaguevectorStinger.RocketAssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(PlaguevectorStinger.RocketGlowPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 pos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, pos, null, Color.White, Projectile.rotation, orig, 0.92f, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(PlagueGreen, 2.25f), Projectile.rotation, orig, 0.92f, SpriteEffects.None);
        return false;
    }
}

#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ХОМИНГ-СНАРЯД-ТРЕЙЛ С ИДЕАЛЬНО ВЫРОВНЕННЫМ РУБИНОВЫМ КРЕСТОМ В ЦЕНТРЕ (`HelluviaCrimsonRiftWave` v100_2):
/// - Убран кривой полумесяц — сам снаряд является агрессивным летящим чёрно-алым трейлом с густым дымом;
/// - Чёткий выровненный крест (`DrawSharpCrossFlare`) сидит СТРОГО В ЦЕНТРЕ трейла по оси полёта;
/// - Вылетает на КАЖДОМ ударе ЛКМ, имеет цепкий универсальный homing (боссы, мобы, манекен) и передаёт 20% урона всем на экране!
/// </summary>
public sealed class HelluviaCrimsonRiftWave : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 8;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private const int TrailCap = 16;
    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 118, 124);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;
    private float _initialAngle;
    private bool IsEmpowered => Projectile.ai[0] >= 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 3;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 140;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsEmpowered ? 0.95f : 0.68f;
        modifiers.ArmorPenetration += 100;
        if (IsEmpowered)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: IsEmpowered ? 2 : 1, durationTicks: 7 * 60, weaponPotency: 1.25f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, Projectile.velocity, IsEmpowered ? 0.95f : 0.72f, hit.Crit);
    }

    /// <summary>
    /// Ищет цель СТРОГО внутри переднего конуса доводки (`±maxConeRad` от текущего вектора полёта) —
    /// никакого 100% 360°-хоминга, только мягкая контролируемая угловая доводка!
    /// </summary>
    private static NPC? FindConeGuidedTarget(Vector2 fromWorld, float curAngle, float maxRangePx, float maxConeRad)
    {
        NPC? best = null;
        float bestScore = float.MaxValue;
        float maxRangeSq = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;

            Vector2 toTarget = n.Center - fromWorld;
            float dSq = toTarget.LengthSquared();
            if (dSq > maxRangeSq || dSq < 16f)
                continue;

            float angDiff = MathF.Abs(MathHelper.WrapAngle(toTarget.ToRotation() - curAngle));
            if (angDiff > maxConeRad)
                continue;

            // Приоритет целям ближе к оси прицела
            float score = MathF.Sqrt(dSq) * (1f + angDiff * 1.4f);
            if (score < bestScore)
            {
                bestScore = score;
                best = n;
            }
        }
        return best;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Main.rand.NextFloat(0f, 100f);
            _initialAngle = Projectile.velocity.ToRotation();
        }
        _age++;

        // Угловая доводка (НЕ 100% хоминг): конус захвата ±48°, скорость доворота <= 2.1°/апдейт,
        // максимальное суммарное отклонение от начального курса строго ±52°!
        if (_age >= 4)
        {
            float curAng = Projectile.velocity.ToRotation();
            const float coneLimitRad = 0.84f;      // ~48° передний конус захвата
            const float maxTurnStepRad = 0.036f;   // ~2.1° макс. доворот за шаг
            const float maxTotalBendRad = 0.91f;   // ~52° макс. суммарное отклонение от линии броска

            NPC? tgt = FindConeGuidedTarget(Projectile.Center, curAng, 1650f, coneLimitRad);
            if (tgt != null)
            {
                float wantAng = (tgt.Center - Projectile.Center).ToRotation();
                float diff = MathHelper.WrapAngle(wantAng - curAng);
                float steppedAng = curAng + Math.Clamp(diff, -maxTurnStepRad, maxTurnStepRad);
                float bendFromInit = MathHelper.WrapAngle(steppedAng - _initialAngle);
                float clampedAng = _initialAngle + Math.Clamp(bendFromInit, -maxTotalBendRad, maxTotalBendRad);

                float spd = MathHelper.Lerp(19f, IsEmpowered ? 26f : 23.5f, Math.Clamp((_age - 4) / 22f, 0f, 1f));
                Projectile.velocity = clampedAng.ToRotationVector2() * spd;
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();

        // Запись плавного хвоста трейла
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.08f, 0.14f));
            if (_age % 4 == 0)
            {
                Vector2 back = -Projectile.velocity.SafeNormalize(Vector2.UnitX);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                    Projectile.Center + back * 8f, 1, 2.5f, 7.5f, 38f, 96f, 0.89f, 18,
                    coneAngle: back.ToRotation(), coneSpread: 0.45f
                );
            }
            if (_age % 5 == 0)
            {
                Vector2 back = -Projectile.velocity.SafeNormalize(Vector2.UnitX);
                ParticleSystem.Spawn(
                    _age % 10 == 0 ? EffectDrawing.HelluviaScarletNeedle : EffectDrawing.HelluviaVoidNeedle,
                    Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                    back * Main.rand.NextFloat(5f, 12f), Main.rand.NextFloat(0.75f, 1.18f), 13
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        float fade = Math.Clamp(_age / 4f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float wMult = IsEmpowered ? 1.28f : 1.0f;

        // 1. Сам снаряд-трейл: плотная обсидианово-чёрная внешняя оболочка + чисто-алый сердечник!
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                38f * wMult * fade, VoidBlack, VoidBlack, DeepCrimson, 0.94f * fade, 0.72f
,
                transformMatrix: transformMatrix
            );
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                20f * wMult * fade, DeepCrimson, PureScarlet, RubyFlash, 0.96f * fade, 0.80f
,
                transformMatrix: transformMatrix
            );
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                7.5f * wMult * fade, PureScarlet, RubyFlash, RubyGlint, 0.98f * fade, 0.90f
,
                transformMatrix: transformMatrix
            );
        }

        // 2. Идеально выровненный готический рубиновый КРЕСТ строго в центре трейла (по оси полёта!)
        Vector2 crossCenter = _trailCount >= 3
            ? Vector2.Lerp(_trail[0], _trail[Math.Min(3, _trailCount - 1)], 0.35f)
            : Projectile.Center;
        Vector2 cScr = crossCenter - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        sb.Draw(bloom, cScr, null, EffectDrawing.Surface(VoidBlack, 0.78f * fade), 0f, bloom.Size() * 0.5f, (66f * wMult) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, cScr, null, EffectDrawing.Emission(PureScarlet, 0.62f * fade), 0f, bloom.Size() * 0.5f, (42f * wMult) / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(
            cScr, Projectile.rotation, 0.14f,
            (138f * wMult) * fade, (10.5f * wMult) * fade,
            VoidBlack, PureScarlet, RubyGlint, 0.98f * fade, crossRatio: 0.72f
        );
        return;
    }
}

/// <summary>
/// ЛКМ — **6-шаговое Флагманское Соборное Комбо (`HelluviaFlagshipComboHoldout` v100_2)**:
/// 0. Heavy Crimson Rend (+1 хоминг-трейл);
/// 1. Rising Abyssal Upcut (+1 хоминг-трейл + чёрный дымный shockwave назад);
/// 2. 360° Sovereign Reap (+1 хоминг-трейл + 3D-гироскоп);
/// 3. **Cathedral Guillotine Slam** *(4-й удар, поменян местами с 5-м!)*: тяжёлый вертикальный удар сверху + столб молнии + 2 дымных shockwave + 2 хоминг-трейла;
/// 4. **Dual-Guard Cross-Cleave** *(5-й удар!)*: одновременный 3D X-крест двумя плоскостями (2 хита) + 2 хоминг-трейла;
/// 5. **Final Edict: Sovereign Eclipse** *(6-й удар)*: гигантский двухплоскостной 360° финишер + 3 усиленных хоминг-трейла + `BLACK+RED` `MaskedBw`!
/// </summary>
public sealed class HelluviaFlagshipComboHoldout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 12;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    // 4-й удар = Guillotine Slam; 5-й удар (предпоследний) = Sovereign Eclipse 360°; 6-й (ФИНИШЕР) = Dual-Guard Cross-Cleave!
    private bool IsGuillotine => ComboStep == 3;
    private bool IsEclipse360 => ComboStep == 4;
    private bool IsFinaleCross => ComboStep == 5;
    private bool IsFinale => IsFinaleCross;
    private bool IsDoublePlane => IsEclipse360 || IsFinaleCross;
    private bool IsSpin360 => ComboStep == 2 || IsEclipse360;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;

    private float _angleA;
    private float _angleB;
    private int _dirA = 1;
    private int _dirB = -1;
    private float _scaleYA = 0.44f;
    private float _scaleYB = 0.44f;
    private float _planeRotA;
    private float _planeRotB;
    private float _arcLenA = 3.85f;
    private float _arcLenB = 3.65f;

    private bool _didMidTrigger;
    private bool _didSecondTick;
    private bool _emittedDissolve;

    private float ReachPx => ComboStep switch
    {
        0 => 465f,
        1 => 480f,
        2 => 515f,
        3 => 535f, // 4-й: Cathedral Guillotine Slam
        4 => 545f, // 5-й (предпоследний): Sovereign Eclipse 360°
        _ => 610f  // 6-й (Финишер): Final Edict: Dual-Guard Cross-Cleave!
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

    public override void SetDefaults()
    {
        Projectile.width = 84;
        Projectile.height = 84;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 30;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.92f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 piv = owner.MountedCenter + _aimDir * (IsSpin360 ? 18f : 52f);
        if (IsSpin360)
        {
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= ReachPx * ReachPx;
        }

        if (IsGuillotine)
        {
            Vector2 end = owner.MountedCenter + _aimDir * (ReachPx * 1.05f);
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), owner.MountedCenter - _aimDir * 40f, end, 255f, ref c);
        }

        Vector2 nearPiv = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = nearPiv - piv;
        Vector2 local = d.RotatedBy(-_planeRotA);
        float ry = ReachPx * MathF.Max(0.56f, _scaleYA + 0.22f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.18f,
            1 => 1.26f,
            2 => 1.48f,
            3 => 2.15f, // 4-й удар: Cathedral Guillotine Slam
            4 => 1.48f, // 5-й удар: Sovereign Eclipse 360° (2 хита => 2.96x!)
            _ => 2.35f  // 6-й удар (Финишер): Final Edict: Dual-Guard Cross-Cleave (2 крита => 4.70x!)
        };
        modifiers.ArmorPenetration += IsFinale ? 120 : 95;
        if (IsGuillotine || IsFinale)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(IsFinale ? 16 : 10);
            int pf = IsFinale ? 4 : (IsGuillotine ? 3 : 2);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 7 * 60, weaponPotency: 1.40f, sourceClass: DamageClass.Melee);
            // 20% от урона основной цели всем остальным врагам на экране!
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(_aimDir), IsFinale ? 1.32f : (IsGuillotine ? 1.15f : 0.86f), hit.Crit);
    }

    private void SpawnHomingTrailProjectiles(Player owner, int count, bool empowered, float fanRad = 0.24f)
    {
        if (Projectile.owner != Main.myPlayer || count <= 0)
            return;

        int pType = ModContent.ProjectileType<HelluviaCrimsonRiftWave>();
        float spd = empowered ? 22f : 19.5f;
        for (int i = 0; i < count; i++)
        {
            float off = count == 1 ? 0f : MathHelper.Lerp(-fanRad, fanRad, i / (float)(count - 1));
            Vector2 dir = _aimDir.RotatedBy(off);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter + dir * 42f,
                dir * spd,
                pType,
                Projectile.damage,
                Projectile.knockBack * 0.7f,
                Projectile.owner,
                ai0: empowered ? 1f : 0f
            );
        }
    }

    private void EmitFastDissolveTrails(Player owner)
    {
        if (_emittedDissolve || Main.dedServ)
            return;
        _emittedDissolve = true;
        Vector2 piv = owner.MountedCenter + _aimDir * (IsSpin360 ? 18f : 44f);
        HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, ReachPx, _angleA, _dirA, _arcLenA, _planeRotA, _scaleYA, 0.94f, maxAge: IsFinale ? 18 : 14);
        if (IsDoublePlane)
            HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, ReachPx * 0.94f, _angleB, _dirB, _arcLenB, _planeRotB, _scaleYB, 0.90f, maxAge: IsFinale ? 19 : 15);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            EmitFastDissolveTrails(owner);
    }

    private static Vector2 EvalEllipsePoint(float worldAngle, float radius, float scaleY, float planeRot)
    {
        float localAng = worldAngle - planeRot;
        Vector2 local = new(MathF.Cos(localAng) * radius, MathF.Sin(localAng) * radius * scaleY);
        return local.RotatedBy(planeRot);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => -0.06f, 1 => 0.04f, 2 => -0.14f, 3 => -0.26f, 4 => 0.08f, _ => -0.34f };
                EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: pitch, volume: IsFinale ? 1.0f : 0.92f, isHeavy: IsGuillotine || IsFinale);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                    owner.MountedCenter + _aimDir * 30f,
                    IsFinale ? 14 : (IsGuillotine ? 10 : 6),
                    9f, IsFinale ? 28f : 21f, 62f, IsFinale ? 210f : 155f, 0.86f, 26,
                    coneAngle: _aimAngle, coneSpread: IsSpin360 ? MathHelper.Pi : 1.05f
                );
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(
                    owner.MountedCenter + _aimDir * 24f,
                    IsFinale ? 30 : (IsGuillotine ? 22 : 14),
                    14f, IsFinale ? 72f : 52f,
                    IsFinale ? 1.48f : 1.24f,
                    coneAngle: _aimAngle, coneSpread: IsSpin360 ? MathHelper.TwoPi : 1.15f
                );
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = t < 0.22f
            ? (t / 0.22f) * (t / 0.22f) * 0.16f
            : 0.16f + (1f - MathF.Pow(1f - (t - 0.22f) / 0.78f, 2.75f)) * 0.84f;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;

        switch (ComboStep)
        {
            case 0:
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.25f, 2.05f, ease) * _facing;
                _scaleYA = 0.44f; _planeRotA = _aimAngle + 0.46f * _facing; _arcLenA = 3.85f;
                break;

            case 1:
                _dirA = -_facing;
                _angleA = _aimAngle + MathHelper.Lerp(2.30f, -2.10f, ease) * _facing;
                _scaleYA = 0.48f; _planeRotA = _aimAngle - 0.54f * _facing; _arcLenA = 3.95f;
                break;

            case 2:
                _dirA = _facing;
                _angleA = _aimAngle + (-2.45f + MathHelper.TwoPi * 1.06f * ease) * _facing;
                _scaleYA = 0.36f; _planeRotA = _aimAngle + 0.10f * _facing; _arcLenA = 5.65f;
                break;

            case 3:
                // 4-й удар (поменян с 5-м!): Cathedral Guillotine Slam — сокрушительный удар сверху вниз!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.40f, 1.45f, ease) * _facing;
                _scaleYA = 0.88f; _planeRotA = _aimAngle; _arcLenA = 3.80f;
                break;

            case 4:
                // 5-й удар (предпоследний): Sovereign Eclipse — двухплоскостной 360° 3D-вихрь!
                _dirA = _facing;
                _angleA = _aimAngle + (-2.50f + MathHelper.TwoPi * 1.14f * ease) * _facing;
                _scaleYA = 0.38f; _planeRotA = _aimAngle + 0.24f * _facing; _arcLenA = 5.90f;

                _dirB = -_facing;
                _angleB = _aimAngle + (2.50f - MathHelper.TwoPi * 1.14f * ease) * _facing;
                _scaleYB = 0.64f; _planeRotB = _aimAngle - 0.50f * _facing; _arcLenB = 5.75f;
                break;

            default:
                // 6-й удар (ФИНИШЕР!): Final Edict: Dual-Guard Cross-Cleave — колоссальный X-крест двумя 3D-плоскостями!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.25f, 2.35f, ease) * _facing;
                _scaleYA = 0.46f; _planeRotA = _aimAngle + 0.72f * _facing; _arcLenA = 4.25f;

                _dirB = -_facing;
                _angleB = _aimAngle + MathHelper.Lerp(2.25f, -2.35f, ease) * _facing;
                _scaleYB = 0.46f; _planeRotB = _aimAngle - 0.72f * _facing; _arcLenB = 4.25f;
                break;
        }

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _angleA - MathHelper.PiOver2 + 0.22f * _facing);

        if (IsDoublePlane && !_didSecondTick && t >= 0.48f)
        {
            _didSecondTick = true;
            Projectile.ResetLocalNPCHitImmunity();
        }

        // Выпуск хоминг-снарядов-трейлов на КАЖДОМ ударе + уникальные спецэффекты шага!
        if (!_didMidTrigger && t >= 0.36f)
        {
            _didMidTrigger = true;

            if (ComboStep <= 2)
            {
                SpawnHomingTrailProjectiles(owner, count: 1, empowered: ComboStep == 2);
                if (ComboStep == 1)
                    HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -_aimDir, 13.5f, 24f, 155f, maxAge: 18);
            }
            else if (IsGuillotine)
            {
                SpawnHomingTrailProjectiles(owner, count: 2, empowered: true, fanRad: 0.20f);
                Vector2 slamSpot = owner.MountedCenter + _aimDir * (ReachPx * 0.68f);
                HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(slamSpot + new Vector2(0f, 36f), 145f, 640f, 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(slamSpot, _aimDir, 15f, 32f, 210f, maxAge: 20);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -_aimDir, 14f, 28f, 175f, maxAge: 19);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(slamSpot, 14, 12f, 28f, 78f, 220f, 0.86f, 30);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(slamSpot, Vector2.UnitY, 9.5f, 12f, 11, 2000f));
            }
            else if (IsEclipse360)
            {
                SpawnHomingTrailProjectiles(owner, count: 2, empowered: false, fanRad: 0.26f);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, _aimDir, 14f, 28f, 175f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -_aimDir, 14f, 28f, 175f, maxAge: 18);
            }
            else if (IsFinaleCross)
            {
                // ФИНИШЕР X-крест: 3 усиленных снаряда-трейла + перекрёстный HorizonRift + BLACK+RED вспышка + Fisheye!
                SpawnHomingTrailProjectiles(owner, count: 3, empowered: true, fanRad: 0.28f);
                Vector2 crossMid = owner.MountedCenter + _aimDir * 115f;
                HelluviaFlagshipFxSystem.EmitHorizonRift(crossMid, 720f, 185f, _aimAngle + 0.72f * _facing, maxAge: 20);
                HelluviaFlagshipFxSystem.EmitHorizonRift(crossMid, 720f, 185f, _aimAngle - 0.72f * _facing, maxAge: 20);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(crossMid, _aimDir, 17f, 38f, 250f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -_aimDir, 16f, 34f, 225f, maxAge: 20);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, crossMid, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(crossMid, _aimDir, 12.0f, 12f, 12, 2200f));
                }
            }
        }

        if (t >= 0.82f)
            EmitFastDissolveTrails(owner);

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 piv = owner.MountedCenter + _aimDir * (IsSpin360 ? 18f : 44f);
            Vector2 rimPt = piv + EvalEllipsePoint(_angleA, ReachPx * 0.88f, _scaleYA, _planeRotA);
            Vector2 tang = (_angleA + _dirA * MathHelper.PiOver2).ToRotationVector2();
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(rimPt, 2, 5f, 14f, 48f, 125f, 0.87f, 20, coneAngle: tang.ToRotation(), coneSpread: 0.65f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 5, 11f, 36f, 1.15f, coneAngle: tang.ToRotation(), coneSpread: 0.72f);
            ParticleSystem.Spawn(EffectDrawing.HelluviaRubyEmber, rimPt, tang * Main.rand.NextFloat(5f, 14f), Main.rand.NextFloat(0.75f, 1.35f), 16);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ || _age == 0)
            return;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Min(1f, t * 6.0f) * (1f - Math.Clamp((t - 0.74f) / 0.26f, 0f, 1f));
        if (env <= 0.02f)
            return;

        Vector2 piv = owner.MountedCenter + _aimDir * (IsSpin360 ? 18f : 44f);

        if (IsSpin360)
        {
            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, ReachPx * 0.84f, (ReachPx * 0.84f) * 0.34f, _planeRotA * 0.35f, EffectDrawing.Surface(VoidBlack, 0.76f * env));
            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, ReachPx * 0.76f, (ReachPx * 0.76f) * 0.34f, _planeRotA * 0.35f, EffectDrawing.Emission(PureScarlet, 0.34f * env));
        }

        EffectDrawing.DrawHelluviaFlagshipSlash3D(
            sb, piv, ReachPx, _angleA, _dirA, _arcLenA,
            _planeRotA, _scaleYA, env * 0.98f, IsFinale || IsGuillotine ? 1.0f : 0.82f,
            Projectile.identity * 4.7f + ComboStep * 8.3f
,
            transformMatrix: transformMatrix
        );

        if (IsDoublePlane)
        {
            EffectDrawing.DrawHelluviaFlagshipSlash3D(
                sb, piv, ReachPx * 0.94f, _angleB, _dirB, _arcLenB,
                _planeRotB, _scaleYB, env * 0.94f, 1.0f,
                Projectile.identity * 9.3f + ComboStep * 4.1f
,
                transformMatrix: transformMatrix
            );
        }

        Vector2 handPos = owner.MountedCenter + EvalEllipsePoint(_angleA, 20f, _scaleYA, _planeRotA);
        Vector2 tipVec = EvalEllipsePoint(_angleA, ReachPx, _scaleYA, _planeRotA);
        float visualBladeAngle = tipVec.LengthSquared() > 4f ? tipVec.ToRotation() : _angleA;
        bool flipSword = _dirA < 0;
        float swordScale = IsFinale ? 0.64f : (IsGuillotine ? 0.62f : 0.58f);

        EffectDrawing.DrawHelluviaSwordInWorld(
            sb, handPos, visualBladeAngle, swordScale, flipSword,
            Color.White, glowBoost: IsFinale ? 1.65f : 1.35f, shadowAlpha: 0.92f
        );
        return;
    }
}

/// <summary>
/// НАВЫК 1 — **Sovereign Guillotine Pursuit (`HelluviaFlagshipSkill1Holdout` · КД 10с · 75 MP · v100_2)**:
/// - **Режим 0 (`ai[0] == 0`):** Выпад в **ПОЛНОЙ НЕУЯЗВИМОСТИ** по направлению курсора со сверхгустым ало-чёрным трейлом,
///   дымом, чёрными 3D shockwave и `parallaxNeedle`. Если задевает врага -> открывает повторное нажатие (`2.5с`)!
/// - **Режим 1 (`ai[0] == 1`, Повторное нажатие):**
///   1) Мгновенный **телепорт СПЕРЕДИ И НАД боссом/врагом** (полная неуязвимость на всю связку!);
///   2) Драматичная пауза **`0.30с` (`18` тиков)** с занесённым над головой двуручником, втягивающимися чёрно-алыми иглами и кольцами;
///   3) **Сокрушительный удар сверху-вниз (`12` тиков)** — персонаж **сам движется вниз вместе с ударом**, обрушивая
///      гигантский `640px` 3D-разрез, столб чёрно-алой молнии, тройные дымные чёрные shockwave, `BLACK+RED` `MaskedBw` + `PixelSort` + `Fisheye`;
///   4) Через **`0.20с` (`12` тиков)** после удара персонаж **резко оборачивается в густой дым** (огромная сфера плотного
///      чёрно-алого дыма взрывается во все стороны на его месте!), а сам игрок **безопасно телепортируется ровно на `>= 600px` от цели**!
/// </summary>
public sealed class HelluviaFlagshipSkill1Holdout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 14;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private const int PhaseLunge = 0;
    private const int PhaseOverheadPause = 1; // 0.30с (18 тиков) пауза спереди и НАД целью
    private const int PhasePlungeStrike = 2;    // 9 тиков сокрушительного удара вниз (игрок движется вниз!)
    private const int PhasePostDelay = 3;       // 0.20с (12 тиков) -> взрыв густого дыма -> безопасный телепорт 600px!
    private const int PhaseSafeAngledSlash = 4; // 11 тиков: финальный рубящий удар под углом после телепорта в безопасную зону!

    private const int LungeTicks = 9;
    private const int OverheadPauseTicks = 18;
    private const int PlungeStrikeTicks = 9;
    private const int PostStrikeDelayTicks = 12;
    private const int SafeAngledSlashTicks = 11;
    private const float MaxLungeDistPx = 1120f; // Намного дальше (680 -> 1120px)!
    private const float OverheadSlamRadiusPx = 640f;
    private const int LungeTrailCap = 18;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 118, 124);

    private bool IsRecastMode => Projectile.ai[0] >= 0.5f;

    private readonly Vector2[] _lungeTrail = new Vector2[LungeTrailCap];
    private int _lungeTrailCount;

    private int _phase;
    private int _phaseAge;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _dir = Vector2.UnitX;

    // Данные цели и вертикального падения в Режиме 1
    private int _targetNpcIdx = -1;
    private Vector2 _targetRefPos;
    private Vector2 _plungeStartWorld;
    private Vector2 _plungeEndWorld;
    private float _slamAngle;
    private float _safeSlashAimAng;
    private float _safeSlashPlaneRot;
    private float _safeSlashCurAng;
    private bool _armedRecast;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 80;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == PhaseLunge)
            return null;
        if (_phase == PhasePlungeStrike && _phaseAge >= 1 && _phaseAge <= PlungeStrikeTicks - 1)
            return null;
        if (_phase == PhaseSafeAngledSlash && _phaseAge >= 1 && _phaseAge <= SafeAngledSlashTicks - 1)
            return null;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseLunge)
        {
            Vector2 start = owner.MountedCenter - _dir * 60f;
            Vector2 end = owner.MountedCenter + _dir * 210f;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 145f, ref c);
        }
        if (_phase == PhasePlungeStrike)
        {
            Vector2 piv = owner.MountedCenter + new Vector2(_facing * 45f, 30f);
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= OverheadSlamRadiusPx * OverheadSlamRadiusPx;
        }
        if (_phase == PhaseSafeAngledSlash)
        {
            Vector2 piv = owner.MountedCenter + _safeSlashAimAng.ToRotationVector2() * 48f;
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= 500f * 500f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == PhasePlungeStrike)
        {
            modifiers.SourceDamage *= 7.80f;
            modifiers.ArmorPenetration += 140;
            modifiers.SetCrit();
            return;
        }
        if (_phase == PhaseSafeAngledSlash)
        {
            modifiers.SourceDamage *= 3.85f;
            modifiers.ArmorPenetration += 120;
            modifiers.SetCrit();
            return;
        }

        modifiers.SourceDamage *= 4.40f;
        modifiers.ArmorPenetration += 110;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        int itemType = ModContent.ItemType<HelluviaSovereignBlade>();
        MeleeHitEffects.OnHit(Projectile, target, hit, itemType);

        if (owner.active)
        {
            var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();
            bp.TriggerHitFlash(16);
            int pf = _phase == PhasePlungeStrike ? 12 : 4;
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
            // 20% урона всем остальным целям на экране!
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);

            // Если это первый выпад -> открываем окно повторного нажатия!
            if (_phase == PhaseLunge && !_armedRecast)
            {
                _armedRecast = true;
                bp.ArmSkill1Recast(target);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    CombatText.NewText(target.Hitbox, RubyFlash, "✦ MARKED — RECAST FOR GUILLOTINE! ✦", dramatic: true);
            }
        }

        if (!Main.dedServ)
        {
            Vector2 hitDir = _phase == PhasePlungeStrike ? Vector2.UnitY : _dir;
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, hitDir, _phase == PhasePlungeStrike ? 1.40f : 1.18f, isCrit: true);
        }
    }

    private NPC? ResolveMarkedTarget(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[_targetNpcIdx];
            if (n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy))
            {
                _targetRefPos = n.Center;
                return n;
            }
        }
        NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2600f);
        if (boss != null)
        {
            _targetNpcIdx = boss.whoAmI;
            _targetRefPos = boss.Center;
            return boss;
        }
        return null;
    }

    private static Vector2 FindOverheadInFrontSpot(Player owner, NPC? tgt, Vector2 refCenter, int frontSide)
    {
        float halfW = tgt != null ? (tgt.width * 0.45f) : 28f;
        float topY = tgt != null ? tgt.Top.Y : (refCenter.Y - 32f);
        float targetX = tgt != null ? tgt.Center.X : refCenter.X;

        // СПЕРЕДИ и НАД целью (пробуем от 185px выше цели до 90px выше, если потолок низкий!)
        float[] heights = new float[] { 185f, 145f, 105f, 65f };
        float[] xOffsets = new float[] { frontSide * (halfW + 76f), -frontSide * (halfW + 76f), frontSide * 44f, 0f };

        for (int h = 0; h < heights.Length; h++)
        {
            for (int x = 0; x < xOffsets.Length; x++)
            {
                Vector2 cand = new(targetX + xOffsets[x], topY - heights[h]);
                if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                    return cand;
            }
        }
        return new Vector2(targetX + frontSide * 64f, topY - 80f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        // ИНИЦИАЛИЗАЦИЯ НА 0-М ТИКЕ
        if (_phaseAge == 0 && _lungeTrailCount == 0 && _phase == 0)
        {
            if (IsRecastMode)
            {
                // РЕЖИМ 1: МГНОВЕННЫЙ ТЕЛЕПОРТ СПЕРЕДИ И НАД БОССОМ/ВРАГОМ!
                _phase = PhaseOverheadPause;
                _targetNpcIdx = (int)Projectile.ai[1];
                NPC? tgt = ResolveMarkedTarget(owner);
                if (tgt == null)
                    _targetRefPos = Main.MouseWorld;

                // Определяем "спереди" от цели (сторона, куда смотрит враг или откуда подлетел игрок)
                int frontSide = tgt != null && tgt.direction != 0
                    ? tgt.direction
                    : (owner.MountedCenter.X <= _targetRefPos.X ? -1 : 1);
                _facing = -frontSide; // Игрок смотрит лицом прямо НА босса сверху!

                Vector2 preWarp = owner.MountedCenter;
                Vector2 overheadSpot = FindOverheadInFrontSpot(owner, tgt, _targetRefPos, frontSide);
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, overheadSpot, out Vector2 landed);
                owner.velocity = Vector2.Zero;
                owner.ChangeDir(_facing);

                // Полная неуязвимость на всю связку казни (0.3с пауза + 12т удар + 0.2с дым + посадка)!
                bp.GrantInvulnerability(OverheadPauseTicks + PlungeStrikeTicks + PostStrikeDelayTicks + 14);

                HelluviaFlagshipFxSystem.EmitShadowCorridor(preWarp, landed, widthPx: 42f, maxAge: 24);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(preWarp, 14, 10f, 24f, 70f, 185f, 0.87f, 28);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 16, 10f, 26f, 74f, 195f, 0.87f, 28);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, Vector2.UnitY, 9f, 26f, 165f, maxAge: 18);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.24f, Volume = 0.98f }, landed);
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.18f, Volume = 0.92f }, landed);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(preWarp, 20, 6f, 22f);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(landed, 26, 7f, 26f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(preWarp, 24, 14f, 56f, 1.32f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 40, 18f, 72f, 1.46f);
                }
            }
            else
            {
                // РЕЖИМ 0: ВЫПАД В ПОЛНОЙ НЕУЯЗВИМОСТИ СО СВЕРХГУСТЫМ ТРЕЙЛОМ!
                _phase = PhaseLunge;
                _startWorld = owner.MountedCenter;
                Vector2 target = new(Projectile.ai[1], Projectile.ai[2]);
                Vector2 diff = target - _startWorld;
                float dist = Math.Clamp(diff.Length(), 340f, MaxLungeDistPx);
                _dir = diff.SafeNormalize(Vector2.UnitX * owner.direction);
                _facing = _dir.X >= 0f ? 1 : -1;

                Vector2 wantEnd = _startWorld + _dir * dist;
                _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, wantEnd)
                    ? wantEnd
                    : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, wantEnd);

                bp.GrantInvulnerability(LungeTicks + 6);

                Vector2 back = -_dir;
                HelluviaFlagshipFxSystem.EmitShadowCorridor(_startWorld, _endWorld, widthPx: 46f, maxAge: 26);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(_startWorld, back, 15.5f, 30f, 195f, maxAge: 20);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(_startWorld + _dir * 16f, back, 19.0f, 36f, 235f, maxAge: 22, delayTicks: 2);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_startWorld, 16, 13f, 30f, 76f, 205f, 0.86f, 30, coneAngle: back.ToRotation(), coneSpread: 0.72f);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(_startWorld, pitchShift: -0.18f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(_startWorld, 28, 7f, 28f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_startWorld, 46, 18f, 82f, 1.54f, coneAngle: back.ToRotation(), coneSpread: 0.88f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_startWorld, _dir, 8.5f, 12f, 9, 1800f));
                }
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        owner.armorEffectDrawShadow = true;

        if (_phase == PhaseLunge)
        {
            bp.GrantInvulnerability(4);
            float u = MathHelper.Clamp(_phaseAge / (float)LungeTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.35f);
            Vector2 want = Vector2.Lerp(_startWorld, _endWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = _dir * 11f;
            owner.ChangeDir(_facing);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _dir.ToRotation() - MathHelper.PiOver2);

            // Запись сверхгустого живого трейла за игроком!
            int keep = Math.Min(_lungeTrailCount, LungeTrailCap - 1);
            for (int i = keep; i > 0; i--)
                _lungeTrail[i] = _lungeTrail[i - 1];
            _lungeTrail[0] = owner.MountedCenter;
            _lungeTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                Vector2 back = -_dir;
                // Густейший чёрно-алый дым + чёрные/алые иглы на каждом тике выпада!
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                    owner.MountedCenter + back * 14f, 3, 9f, 22f, 70f, 178f, 0.86f, 26,
                    coneAngle: back.ToRotation(), coneSpread: 0.65f
                );
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter + back * 14f, 6, 6f, 20f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(
                    owner.MountedCenter + back * 12f, 10, 16f, 60f, 1.36f,
                    coneAngle: back.ToRotation(), coneSpread: 0.74f
                );
                if (_phaseAge % 5 == 0)
                    HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, back, 13f, 24f, 145f, maxAge: 16);
            }

            if (_phaseAge >= LungeTicks)
            {
                Vector2 endPos = owner.MountedCenter;
                HelluviaFlagshipFxSystem.EmitDissolveSlash(endPos, 390f, _dir.ToRotation() + 0.8f, _facing, 2.8f, _dir.ToRotation(), 0.36f, 0.94f, maxAge: 14);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(endPos, 12, 10f, 26f, 68f, 175f, 0.87f, 24);
                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnHelluviaFlagshipBurst(endPos, 20, 6f, 24f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(endPos, 30, 15f, 62f, 1.38f);
                }
                Projectile.Kill();
            }
        }
        else if (_phase == PhaseOverheadPause)
        {
            // ФАЗА 2A: Пауза ровно 0.30с (18 тиков) спереди и НАД целью с высоко занесённым мечом!
            bp.GrantInvulnerability(6);
            NPC? tgt = ResolveMarkedTarget(owner);
            if (tgt != null)
                _facing = tgt.Center.X >= owner.MountedCenter.X ? 1 : -1;
            owner.velocity *= 0.55f;
            owner.ChangeDir(_facing);

            float p01 = Math.Clamp(_phaseAge / (float)OverheadPauseTicks, 0f, 1f);
            float raiseAngle = _facing >= 0
                ? MathHelper.Lerp(-1.85f, -2.35f, p01)
                : MathHelper.Lerp(-1.29f, -0.79f, p01);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, raiseAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, raiseAngle - MathHelper.PiOver2);

            if (!Main.dedServ)
            {
                if (_phaseAge % 2 == 1)
                {
                    EffectDrawing.SpawnInwardHelluviaNeedles(owner.MountedCenter + new Vector2(0f, -24f), 8, 75f, 205f, 1.28f);
                    ParticleSystem.Spawn(EffectDrawing.HelluviaRubyEmber, owner.MountedCenter + Main.rand.NextVector2Circular(36f, 36f), new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-4.5f, -1.5f)), Main.rand.NextFloat(0.75f, 1.35f), 18);
                    ParticleSystem.Spawn(EffectDrawing.HelluviaObsidianShard, owner.MountedCenter + Main.rand.NextVector2Circular(42f, 42f), Main.rand.NextVector2Circular(3.5f, 3.5f), Main.rand.NextFloat(0.80f, 1.40f), 20);
                }
                if (_phaseAge % 4 == 1)
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 4, 3f, 10f, 58f, 145f, 0.90f, 22);
            }

            if (_phaseAge >= OverheadPauseTicks)
            {
                // СТАРТ СОКРУШИТЕЛЬНОГО УДАРА СВЕРХУ-ВНИЗ!
                _phase = PhasePlungeStrike;
                _phaseAge = 0;
                _plungeStartWorld = owner.MountedCenter;
                float dropY = tgt != null ? Math.Clamp((tgt.Bottom.Y - _plungeStartWorld.Y) + 38f, 160f, 340f) : 260f;
                Vector2 rawPlungeEnd = _plungeStartWorld + new Vector2(_facing * 42f, dropY);
                _plungeEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _plungeStartWorld, rawPlungeEnd)
                    ? rawPlungeEnd
                    : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _plungeStartWorld, rawPlungeEnd);

                _slamAngle = _facing >= 0 ? -2.35f : -0.79f;
                Projectile.ResetLocalNPCHitImmunity();

                // Мощнейший соборный катаклизм: столб молнии + тройные чёрные shockwave + BLACK+RED MaskedBw + PixelSort + Fisheye!
                Vector2 impactGround = _plungeEndWorld + new Vector2(_facing * 48f, 32f);
                HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: impactGround);
                HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(impactGround, widthPx: 215f, heightPx: 820f, maxAge: 28);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(impactGround, Vector2.UnitX, 18f, 40f, 280f, maxAge: 24);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(impactGround, -Vector2.UnitX, 18f, 40f, 280f, maxAge: 24);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(impactGround, -Vector2.UnitY, 16f, 36f, 255f, maxAge: 22, delayTicks: 2);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(impactGround, 22, 14f, 34f, 88f, 245f, 0.86f, 34);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(impactGround, pitchShift: -0.36f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(impactGround, 38, 8f, 34f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(impactGround, 64, 22f, 96f, 1.68f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, RubyFlash, "✦ SOVEREIGN GUILLOTINE! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, impactGround, -0.36f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(impactGround, Vector2.UnitY, 14.5f, 12f, 14, 2600f));
                    }
                }
            }
        }
        else if (_phase == PhasePlungeStrike)
        {
            // ФАЗА 2B: Персонаж САМ ДВИЖЕТСЯ ВНИЗ вместе с сокрушительным ударом сверху-вниз!
            bp.GrantInvulnerability(6);
            float u = MathHelper.Clamp(_phaseAge / (float)PlungeStrikeTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.8f);

            Vector2 want = Vector2.Lerp(_plungeStartWorld, _plungeEndWorld, ease);
            Vector2 step = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, step);
            owner.velocity = step;
            owner.ChangeDir(_facing);

            _slamAngle = _facing >= 0
                ? MathHelper.Lerp(-2.35f, 1.45f, ease)
                : MathHelper.Lerp(-0.79f, 1.69f, ease);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _slamAngle - MathHelper.PiOver2);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 7, 6f, 22f);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 3, 10f, 24f, 66f, 175f, 0.86f, 24);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 12, 16f, 60f, 1.38f, coneAngle: -MathHelper.PiOver2, coneSpread: 1.10f);
            }

            if (_phaseAge >= PlungeStrikeTicks)
            {
                Vector2 piv = owner.MountedCenter + new Vector2(_facing * 32f, -18f);
                HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, OverheadSlamRadiusPx, _slamAngle, _facing, 4.10f, _facing >= 0 ? 0f : MathHelper.Pi, 0.90f, 0.98f, maxAge: 20);
                _phase = PhasePostDelay;
                _phaseAge = 0;
                owner.velocity = Vector2.Zero;
            }
        }
        else if (_phase == PhasePostDelay)
        {
            // ФАЗА 2C: 0.20с (12 тиков) выдержка -> РЕЗКИЙ ВЗРЫВ ГУСТОГО ДЫМА ВО ВСЕ СТОРОНЫ -> БЕЗОПАСНЫЙ ТЕЛЕПОРТ 600px!
            bp.GrantInvulnerability(6);
            owner.velocity *= 0.65f;
            owner.ChangeDir(_facing);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _slamAngle - MathHelper.PiOver2);

            if (_phaseAge >= PostStrikeDelayTicks)
            {
                Vector2 vanishPos = owner.MountedCenter;
                NPC? tgt = ResolveMarkedTarget(owner);
                Vector2 threatCenter = tgt != null ? tgt.Center : _targetRefPos;
                Vector2 away = (vanishPos - threatCenter).SafeNormalize(new Vector2(-_facing, -0.45f));

                // Безопасная точка на расстоянии ровно >= 600px от цели!
                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner,
                    vanishPos,
                    minDist: 600f,
                    maxDist: 920f,
                    preferredDir: away,
                    avoidCenter: threatCenter,
                    minDistFromAvoid: 600f,
                    requireClearPath: false
                );
                if (Vector2.Distance(safeSpot, threatCenter) < 600f)
                {
                    Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 625f;
                    if (!Collision.SolidCollision(pushed - owner.Size * 0.5f, owner.width, owner.height))
                        safeSpot = pushed;
                }

                // 1. В месте игрока РЕЗКО появляется густой дым и ВЗРЫВНО расходится во все стороны!
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(vanishPos, 28, 16f, 38f, 92f, 255f, 0.86f, 36);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(vanishPos, Vector2.UnitX, 16f, 34f, 240f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(vanishPos, -Vector2.UnitX, 16f, 34f, 240f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(vanishPos, -Vector2.UnitY, 15f, 34f, 225f, maxAge: 22);
                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnHelluviaFlagshipBurst(vanishPos, 36, 9f, 34f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(vanishPos, 58, 20f, 88f, 1.56f);
                }

                // 2. Безопасный телепорт на >= 600px от цели -> сразу переходим в финальный удар под углом!
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landed);
                bp.GrantInvulnerability(SafeAngledSlashTicks + 6);
                Projectile.ResetLocalNPCHitImmunity();

                Vector2 backToThreat = (threatCenter - landed).SafeNormalize(new Vector2(-away.X, 0f));
                _facing = backToThreat.X >= 0f ? 1 : -1;
                owner.ChangeDir(_facing);
                _safeSlashAimAng = backToThreat.ToRotation();
                _safeSlashPlaneRot = _safeSlashAimAng + 0.56f * _facing;
                _safeSlashCurAng = _safeSlashAimAng - 2.15f * _facing;

                _phase = PhaseSafeAngledSlash;
                _phaseAge = 0;

                Vector2 slashPiv = landed + backToThreat * 56f;
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 16, 10f, 24f, 72f, 185f, 0.87f, 26);
                HelluviaFlagshipFxSystem.EmitHorizonRift(slashPiv, 640f, 160f, _safeSlashPlaneRot, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, -backToThreat, 14f, 26f, 165f, maxAge: 18);

                // Выпускаем 2 усиленных снаряда-трейла в сторону цели с этого финального удара!
                if (Projectile.owner == Main.myPlayer)
                {
                    int wType = ModContent.ProjectileType<HelluviaCrimsonRiftWave>();
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector2 shotDir = backToThreat.RotatedBy(k * 0.14f);
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            landed + shotDir * 42f,
                            shotDir * 24f,
                            wType,
                            Projectile.damage,
                            Projectile.knockBack * 0.8f,
                            Projectile.owner,
                            ai0: 1f
                        );
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.22f, Volume = 0.98f }, landed);
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(landed, pitchShift: -0.14f, volume: 0.96f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(landed, 26, 7f, 26f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 42, 18f, 74f, 1.48f, coneAngle: _safeSlashAimAng, coneSpread: 0.95f);
                }
            }
        }
        else
        {
            // ФАЗА 2D: Финальный рубящий удар под углом после телепорта в безопасную зону!
            owner.velocity *= 0.72f;
            owner.ChangeDir(_facing);
            float u = MathHelper.Clamp(_phaseAge / (float)SafeAngledSlashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.5f);
            _safeSlashCurAng = _safeSlashAimAng + MathHelper.Lerp(-2.15f, 2.15f, ease) * _facing;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _safeSlashCurAng - MathHelper.PiOver2);
            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                Vector2 rimPt = owner.MountedCenter + _safeSlashCurAng.ToRotationVector2() * 240f;
                EffectDrawing.SpawnHelluviaFlagshipBurst(rimPt, 6, 5f, 16f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 8, 14f, 48f, 1.24f, coneAngle: _safeSlashCurAng + _facing * MathHelper.PiOver2, coneSpread: 0.72f);
            }

            if (_phaseAge >= SafeAngledSlashTicks)
            {
                Vector2 piv = owner.MountedCenter + _safeSlashAimAng.ToRotationVector2() * 48f;
                HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, 500f, _safeSlashCurAng, _facing, 4.05f, _safeSlashPlaneRot, 0.44f, 0.96f, maxAge: 15);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseLunge)
        {
            // Очень густой обсидианово-алый трейл за игроком во время выпада!
            if (_lungeTrailCount >= 3)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _lungeTrail[0], _lungeTrail.AsSpan(1, _lungeTrailCount - 1), 84f, VoidBlack, VoidBlack, DeepCrimson, 0.96f, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _lungeTrail[0], _lungeTrail.AsSpan(1, _lungeTrailCount - 1), 42f, DeepCrimson, PureScarlet, RubyFlash, 0.96f, 0.82f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _lungeTrail[0], _lungeTrail.AsSpan(1, _lungeTrailCount - 1), 14f, PureScarlet, RubyFlash, RubyGlint, 0.98f, 0.90f, transformMatrix: transformMatrix);
            }
            Vector2 pScr = owner.MountedCenter - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(pScr, _dir.ToRotation(), 0.14f, 220f, 14f, VoidBlack, PureScarlet, RubyGlint, 0.95f, 0.45f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + _dir * 10f, _dir.ToRotation(), 0.62f, _facing < 0, Color.White, 1.65f, 0.94f);
            return;
        }

        if (_phase == PhaseOverheadPause)
        {
            float p01 = Math.Clamp(_phaseAge / (float)OverheadPauseTicks, 0f, 1f);
            float raiseAngle = _facing >= 0
                ? MathHelper.Lerp(-1.85f, -2.35f, p01)
                : MathHelper.Lerp(-1.29f, -0.79f, p01);
            Vector2 handPos = owner.MountedCenter + new Vector2(-4f * _facing, -14f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, handPos, raiseAngle, 0.64f + p01 * 0.08f, _facing < 0, Color.White, 1.75f + p01 * 0.8f, 0.95f);

            Vector2 rubyPos = handPos + raiseAngle.ToRotationVector2() * 34f;
            EffectDrawing.DrawSharpCrossFlare(rubyPos - Main.screenPosition, time * 2.5f, 0.16f, 145f + p01 * 185f, 9f + p01 * 8f, VoidBlack, PureScarlet, RubyGlint, 0.95f, 0.82f);
            return;
        }

        if (_phase == PhasePlungeStrike)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)PlungeStrikeTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            Vector2 piv = owner.MountedCenter + new Vector2(_facing * 32f, -18f);

            EffectDrawing.DrawHelluviaFlagshipSlash3D(
                sb, piv, OverheadSlamRadiusPx, _slamAngle, _facing, 4.20f,
                _facing >= 0 ? 0f : MathHelper.Pi, 0.90f, env * 0.99f, 1.0f, Projectile.identity * 6.1f
,
                transformMatrix: transformMatrix
            );
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 12f, 4f), _slamAngle, 0.68f, _facing < 0, Color.White, 2.0f, 0.96f);
            return;
        }

        if (_phase == PhasePostDelay)
        {
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 12f, 6f), _slamAngle, 0.64f, _facing < 0, Color.White, 1.55f, 0.94f);
            return;
        }

        // PhaseSafeAngledSlash: эффектный финальный удар под углом в безопасной зоне!
        {
            float u = MathHelper.Clamp(_phaseAge / (float)SafeAngledSlashTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            Vector2 piv = owner.MountedCenter + _safeSlashAimAng.ToRotationVector2() * 48f;
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, 500f, _safeSlashCurAng, _facing, 4.10f, _safeSlashPlaneRot, 0.44f, env * 0.98f, 1.0f, Projectile.identity * 7.9f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + _safeSlashCurAng.ToRotationVector2() * 20f, _safeSlashCurAng, 0.62f, _facing < 0, Color.White, 1.75f, 0.94f);
        }
        return;
    }
}


/// <summary>
/// НАВЫК 2 — **Sovereign Eclipse Judgement (`HelluviaFlagshipSkill2Holdout` · КД 14с · 95 MP · v100_3)**:
/// 1) **Полностью горизонтальный 360° разрез огромного радиуса (`740px`, `scaleY = 0.24f`, `planeRot = 0f`)**
///    вокруг персонажа + монументальный горизонтальный пространственный разрыв (`HelluviaFlagshipHorizonRift.fx`, `1480×320px`)!
/// 2) **Телепорт спереди-сверху по диагонали к боссу/врагу** (как на эскизе: зелёный круг сверху-слева/спереди от алого овала цели)
///    с толстым чёрно-алым коридором и взрывом дыма;
/// 3) **Двойной нисходящий удар под углом** (`2` стремительных крита под крутым углом сверху-вниз по боссу + наклонный `HorizonRift` + `BLACK+RED` `MaskedBw` + `PixelSort`!);
/// 4) **Продолжая разворот (`180°`), второй такой же двойной нисходящий удар с разворота** обратно сквозь босса
///    (`2` ещё более сокрушительных крита + перекрёстный `HorizonRift` + столб чёрно-алой молнии + `Fisheye`!);
/// 5) **Выдержка `0.30с` (`18` тиков) в полной неуязвимости** после второго удара;
/// 6) **Анти-снарядный `weave`-уход (`ProjectileWeavePathfinder`) в безопасное место минимум на `700px` от босса**!
/// </summary>
public sealed class HelluviaFlagshipSkill2Holdout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 14;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private const int PhaseWideHorizSpin = 0;      // 14 тиков: полностью горизонтальный 360° огромного радиуса!
    private const int PhaseDoubleDownSlash = 1;    // 13 тиков: ТП сверху-сбоку к боссу -> 1-й двойной нисходящий удар под углом!
    private const int PhaseTurnaroundSlash = 2;    // 13 тиков: продолжение разворота -> 2-й двойной нисходящий удар с разворота!
    private const int PhasePostInvulnDelay = 3;    // 18 тиков (0.30с): полная неуязвимость!
    private const int PhaseSafeWeave700 = 4;       // 10 тиков: weave-уход в безопасную точку >=700px от босса!
    private const int PhaseLandingSpin360 = 5;     // 11 тиков: финальный 360° прокрут сразу после блинка!

    private const int WideSpinTicks = 14;
    private const int DownSlashTicks = 13;
    private const int TurnSlashTicks = 13;
    private const int PostInvulnTicks = 18;
    private const int SafeWeaveTicks = 10;
    private const int LandingSpinTicks = 11;

    private const float WideSpinRadiusPx = 740f;
    private const float DownSlashRadiusPx = 620f;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 118, 124);

    private int ItemType => (int)Projectile.ai[0];

    private int _phase = PhaseWideHorizSpin;
    private int _phaseAge;
    private int _facing = 1;
    private int _targetNpcIdx = -1;
    private Vector2 _targetRefPos;

    private float _spinAngle;
    private float _slashAngA;
    private float _slashAngB;
    private float _slashPlaneRotA;
    private float _slashPlaneRotB;
    private Vector2 _slashStartWorld;
    private Vector2 _slashEndWorld;
    private bool _didSecondPhaseHit;
    private int _impactFreezeTicks;

    private Vector2 _weaveStartWorld;
    private Vector2 _weaveEndWorld;
    private Vector2[]? _weavePath;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;

    public override void SetDefaults()
    {
        Projectile.width = 110;
        Projectile.height = 110;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = WideSpinTicks + DownSlashTicks + TurnSlashTicks + PostInvulnTicks + SafeWeaveTicks + 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() =>
        (_phase == PhaseWideHorizSpin || _phase == PhaseDoubleDownSlash || _phase == PhaseTurnaroundSlash || _phase == PhaseLandingSpin360) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseWideHorizSpin)
        {
            Vector2 piv = owner.MountedCenter;
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = near - piv;
            float ry = WideSpinRadiusPx * 0.40f; // Широкий горизонтальный диск!
            return (d.X * d.X) / (WideSpinRadiusPx * WideSpinRadiusPx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }
        if (_phase == PhaseDoubleDownSlash || _phase == PhaseTurnaroundSlash)
        {
            Vector2 piv = Vector2.Lerp(owner.MountedCenter, _targetRefPos, 0.35f);
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= DownSlashRadiusPx * DownSlashRadiusPx;
        }
        if (_phase == PhaseLandingSpin360)
        {
            Vector2 piv = owner.MountedCenter;
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= 560f * 560f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase switch
        {
            PhaseWideHorizSpin => 3.20f,
            PhaseDoubleDownSlash => 3.65f, // 2 удара => 7.30x!
            _ => 4.25f                     // 2 удара с разворота => 8.50x!
        };
        modifiers.ArmorPenetration += 150;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(16);
            int pf = _phase == PhaseTurnaroundSlash ? 6 : 4;
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
        {
            Vector2 dir = _phase == PhaseWideHorizSpin ? Vector2.UnitX * _facing : new Vector2(_facing * 0.72f, 0.70f);
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, dir, _phase == PhaseTurnaroundSlash ? 1.40f : 1.22f, isCrit: true);
        }
    }

    private static bool IsValidTarget(NPC n) =>
        n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
        && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy);

    private NPC? ResolveBossOrEnemy(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && IsValidTarget(Main.npc[_targetNpcIdx]))
        {
            _targetRefPos = Main.npc[_targetNpcIdx].Center;
            return Main.npc[_targetNpcIdx];
        }

        NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 3200f);
        if (boss != null && IsValidTarget(boss))
        {
            _targetNpcIdx = boss.whoAmI;
            _targetRefPos = boss.Center;
            return boss;
        }

        NPC? closest = null;
        float bestSq = 2400f * 2400f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!IsValidTarget(n)) continue;
            float dSq = Vector2.DistanceSquared(owner.MountedCenter, n.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                closest = n;
            }
        }
        if (closest != null)
        {
            _targetNpcIdx = closest.whoAmI;
            _targetRefPos = closest.Center;
            return closest;
        }
        return null;
    }

    /// <summary>
    /// Находит диагональную позицию СВЕРХУ-СБОКУ от босса (точно как на вложении 2: зелёный круг сверху-слева от алого овала)!
    /// </summary>
    private static Vector2 FindDiagonalUpperBossSpot(Player owner, NPC? tgt, Vector2 refPos, int sideSign)
    {
        float halfW = tgt != null ? Math.Clamp(tgt.width * 0.50f, 24f, 160f) : 44f;
        float halfH = tgt != null ? Math.Clamp(tgt.height * 0.50f, 32f, 180f) : 56f;

        float[] hMults = new float[] { 1.0f, 0.72f, 0.45f, 0.15f };
        int[] sides = new int[] { sideSign, -sideSign };
        for (int s = 0; s < sides.Length; s++)
        {
            for (int h = 0; h < hMults.Length; h++)
            {
                Vector2 cand = refPos + new Vector2(sides[s] * (halfW + 115f), -(halfH + 128f * hMults[h]));
                if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                    return cand;
            }
        }
        return refPos + new Vector2(sideSign * 96f, -96f);
    }

    private void BeginDoubleDownSlash(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _phase = PhaseDoubleDownSlash;
        _phaseAge = 0;
        _didSecondPhaseHit = false;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveBossOrEnemy(owner);
        if (tgt == null)
            _targetRefPos = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (owner.MountedCenter + Vector2.UnitX * owner.direction * 340f);

        // Выбираем верхне-боковую сторону (как на эскизе: сверху-слева, если игрок слева или по умолчанию слева!)
        int sideSign = owner.MountedCenter.X <= _targetRefPos.X ? -1 : 1;
        Vector2 preWarp = owner.MountedCenter;
        Vector2 upperDiagSpot = FindDiagonalUpperBossSpot(owner, tgt, _targetRefPos, sideSign);

        ProjectileWeavePathfinder.TrySafeBlinkTo(owner, upperDiagSpot, out Vector2 landed);
        _slashStartWorld = landed;
        _facing = _targetRefPos.X >= landed.X ? 1 : -1;
        owner.ChangeDir(_facing);

        // Траектория проноса диагонально вниз-сквозь босса на противоположную сторону для плавного разворота!
        Vector2 crossThrough = _targetRefPos + new Vector2(_facing * 150f, 75f);
        _slashEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, landed, crossThrough)
            ? crossThrough
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, landed, crossThrough);

        float downDiagAng = (_targetRefPos - landed).SafeNormalize(new Vector2(_facing * 0.72f, 0.70f)).ToRotation();
        _slashPlaneRotA = downDiagAng + 0.14f * _facing;
        _slashPlaneRotB = downDiagAng - 0.18f * _facing;

        // Мощнейшие эффекты телепорта и 1-го двойного нисходящего удара!
        HelluviaFlagshipFxSystem.EmitShadowCorridor(preWarp, landed, widthPx: 48f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_targetRefPos, 980f, 225f, downDiagAng, maxAge: 22);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, new Vector2(-_facing, -0.7f), 16f, 34f, 220f, maxAge: 20);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(preWarp, 14, 12f, 28f, 76f, 195f, 0.86f, 26);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 16, 12f, 28f, 76f, 195f, 0.86f, 26);
        // Короткий 2-тиковый Impact Frame + фликер на +6 тиков дольше (10 тиков: 4t ON · 2t OFF · 4t ON)!
        _impactFreezeTicks = 2;
        HelluviaFlagshipScenePass.TriggerImpactFrame(ticks: 2);
        HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: _targetRefPos, onTicksOverride: 4, offTicksOverride: 2);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.22f, Volume = 0.98f }, landed);
            EffectDrawing.PlayHelluviaFlagshipSlashSound(landed, pitchShift: -0.22f, volume: 1.0f, isHeavy: true);
            EffectDrawing.SpawnHelluviaFlagshipBurst(preWarp, 20, 7f, 24f);
            EffectDrawing.SpawnHelluviaFlagshipBurst(landed, 26, 8f, 28f);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_targetRefPos, 32, 9f, 32f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 24, 16f, 64f, 1.40f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_targetRefPos, 54, 20f, 90f, 1.62f, coneAngle: downDiagAng, coneSpread: 0.98f);
            if (Projectile.owner == Main.myPlayer)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_targetRefPos, downDiagAng.ToRotationVector2(), 11.5f, 12f, 11, 2400f));
        }
    }

    private void BeginTurnaroundDoubleSlash(Player owner)
    {
        _phase = PhaseTurnaroundSlash;
        _phaseAge = 0;
        _didSecondPhaseHit = false;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveBossOrEnemy(owner);
        // Разворот на 180° с противоположной верхней-боковой точки обратно сквозь босса!
        _facing = -_facing;
        owner.ChangeDir(_facing);

        Vector2 prevPos = owner.MountedCenter;
        Vector2 turnStart = FindDiagonalUpperBossSpot(owner, tgt, _targetRefPos, -_facing);
        if (Vector2.Distance(prevPos, turnStart) < 420f)
            ProjectileWeavePathfinder.TrySafeBlinkTo(owner, turnStart, out _);

        _slashStartWorld = owner.MountedCenter;
        Vector2 rawEnd = _targetRefPos + new Vector2(_facing * 155f, 85f);
        _slashEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _slashStartWorld, rawEnd)
            ? rawEnd
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _slashStartWorld, rawEnd);

        float downDiagAng = (_targetRefPos - _slashStartWorld).SafeNormalize(new Vector2(_facing * 0.72f, 0.70f)).ToRotation();
        _slashPlaneRotA = downDiagAng - 0.14f * _facing;
        _slashPlaneRotB = downDiagAng + 0.18f * _facing;

        // Колоссальный 2-й двойной удар с разворота: перекрёстный HorizonRift + столб молнии + Fisheye + двойные чёрные shockwave!
        HelluviaFlagshipFxSystem.EmitHorizonRift(_targetRefPos, 1120f, 255f, downDiagAng, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(_targetRefPos + new Vector2(0f, 65f), widthPx: 210f, heightPx: 820f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_targetRefPos, Vector2.UnitX, 18f, 40f, 280f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_targetRefPos, -Vector2.UnitX, 18f, 40f, 280f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_targetRefPos, 24, 15f, 36f, 88f, 248f, 0.86f, 34);
        // Короткий 2-тиковый Impact Frame + фликер на +6 тиков дольше (18 тиков: 3 импульса 4t ON · 3t OFF)!
        _impactFreezeTicks = 2;
        HelluviaFlagshipScenePass.TriggerImpactFrame(ticks: 2);
        HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 3, withPixelSort: true, focusWorld: _targetRefPos, onTicksOverride: 4, offTicksOverride: 3);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(_targetRefPos, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_targetRefPos, 42, 10f, 36f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_targetRefPos, 68, 22f, 98f, 1.72f);
            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, RubyFlash, "✦ SOVEREIGN ECLIPSE JUDGEMENT! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(owner, _targetRefPos, -0.38f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_targetRefPos, downDiagAng.ToRotationVector2(), 14.5f, 12f, 14, 2800f));
            }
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

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        if (_phase == PhaseWideHorizSpin && _phaseAge == 0)
        {
            _facing = Projectile.velocity.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);
            ResolveBossOrEnemy(owner);

            // Полная неуязвимость на всю связку Навыка 2 (включая 0.30с после 2-го удара и weave-уход)!
            bp.GrantInvulnerability(WideSpinTicks + DownSlashTicks + TurnSlashTicks + PostInvulnTicks + SafeWeaveTicks + 16);

            // ГИГАНТСКИЙ ПОЛНОСТЬЮ ГОРИЗОНТАЛЬНЫЙ 360° РАЗРЕЗ + РАЗРЫВ ГОРИЗОНТА!
            HelluviaFlagshipFxSystem.EmitHorizonRift(owner.MountedCenter, WideSpinRadiusPx * 2.05f, 320f, 0f, maxAge: 26);
            HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, Vector2.UnitX, 18f, 42f, 285f, maxAge: 22);
            HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -Vector2.UnitX, 18f, 42f, 285f, maxAge: 22);
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 22, 16f, 36f, 84f, 235f, 0.86f, 30);

            if (!Main.dedServ)
            {
                EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: -0.30f, volume: 1.0f, isHeavy: true);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 36, 9f, 32f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 60, 22f, 94f, 1.64f);
                if (Projectile.owner == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitX * _facing, 11.0f, 12f, 11, 2400f));
                }
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        owner.armorEffectDrawShadow = true;
        bp.GrantInvulnerability(6);

        if (_phase == PhaseWideHorizSpin)
        {
            owner.velocity *= 0.72f;
            float u = MathHelper.Clamp(_phaseAge / (float)WideSpinTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.4f);
            _spinAngle = (-MathHelper.Pi + MathHelper.TwoPi * 1.15f * ease) * _facing;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAngle - MathHelper.PiOver2);

            if (!Main.dedServ)
            {
                Vector2 rimPt = owner.MountedCenter + new Vector2(MathF.Cos(_spinAngle) * (WideSpinRadiusPx * 0.85f), MathF.Sin(_spinAngle) * (WideSpinRadiusPx * 0.24f));
                EffectDrawing.SpawnHelluviaFlagshipBurst(rimPt, 6, 6f, 18f);
                if (_phaseAge % 2 == 0)
                {
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(rimPt, 2, 8f, 18f, 56f, 145f, 0.87f, 20);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 10, 15f, 54f, 1.32f);
                }
            }

            if (_phaseAge >= WideSpinTicks)
            {
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, WideSpinRadiusPx, _spinAngle, _facing, 6.10f, 0f, 0.24f, 0.98f, maxAge: 18);
                BeginDoubleDownSlash(owner, bp);
            }
        }
        else if (_phase == PhaseDoubleDownSlash || _phase == PhaseTurnaroundSlash)
        {
            // Короткий 2-тиковый хитстоп под Impact Frame, чтобы диагональный удар реально ощущался!
            if (_impactFreezeTicks > 0)
            {
                _impactFreezeTicks--;
                _phaseAge = Math.Max(1, _phaseAge - 1);
                owner.velocity = Vector2.Zero;
                Projectile.Center = owner.MountedCenter;
                return;
            }

            int dur = _phase == PhaseDoubleDownSlash ? DownSlashTicks : TurnSlashTicks;
            float u = MathHelper.Clamp(_phaseAge / (float)dur, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.6f);

            // Плавный стремительный пронос диагонально вниз сквозь босса!
            Vector2 want = Vector2.Lerp(_slashStartWorld, _slashEndWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = (want - owner.MountedCenter);

            _slashAngA = _slashPlaneRotA + MathHelper.Lerp(-2.25f, 2.15f, ease) * _facing;
            _slashAngB = _slashPlaneRotB + MathHelper.Lerp(-2.05f, 2.35f, Math.Clamp((u - 0.16f) / 0.84f, 0f, 1f)) * _facing;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _slashAngA - MathHelper.PiOver2);

            // Второй хит двойного нисходящего удара!
            if (!_didSecondPhaseHit && u >= 0.44f)
            {
                _didSecondPhaseHit = true;
                Projectile.ResetLocalNPCHitImmunity();
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: 0.08f, volume: 0.94f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 18, 7f, 24f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 28, 18f, 74f, 1.48f);
                }
            }

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 3, 10f, 24f, 64f, 165f, 0.86f, 22);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 8, 6f, 20f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 12, 16f, 56f, 1.34f);
            }

            if (_phaseAge >= dur)
            {
                Vector2 piv = Vector2.Lerp(owner.MountedCenter, _targetRefPos, 0.35f);
                HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, DownSlashRadiusPx, _slashAngA, _facing, 4.10f, _slashPlaneRotA, 0.56f, 0.96f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDissolveSlash(piv, DownSlashRadiusPx * 0.92f, _slashAngB, _facing, 3.95f, _slashPlaneRotB, 0.46f, 0.92f, maxAge: 19);

                if (_phase == PhaseDoubleDownSlash)
                {
                    BeginTurnaroundDoubleSlash(owner);
                }
                else
                {
                    // Переход в 0.30с (18 тиков) неуязвимой выдержки перед weave-уходом >=700px!
                    _phase = PhasePostInvulnDelay;
                    _phaseAge = 0;
                    owner.velocity *= 0.25f;
                }
            }
        }
        else if (_phase == PhasePostInvulnDelay)
        {
            // Ровно 0.30с (18 тиков) неуязвимости после 2-го двойного удара с разворота!
            owner.velocity *= 0.72f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _slashAngB - MathHelper.PiOver2);

            if (!Main.dedServ && _phaseAge % 3 == 1)
            {
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 4, 6f, 16f, 58f, 148f, 0.88f, 22);
                EffectDrawing.SpawnInwardHelluviaNeedles(owner.MountedCenter, 5, 65f, 165f, 1.18f);
                ParticleSystem.Spawn(EffectDrawing.HelluviaRubyEmber, owner.MountedCenter + Main.rand.NextVector2Circular(28f, 28f), new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-4f, -1f)), Main.rand.NextFloat(0.75f, 1.3f), 18);
            }

            if (_phaseAge >= PostInvulnTicks)
            {
                // СТАРТ WEAVE-УХОДА В БЕЗОПАСНОЕ МЕСТО МИНИМУМ 700px ОТ БОССА!
                _phase = PhaseSafeWeave700;
                _phaseAge = 0;
                _weaveStartWorld = owner.MountedCenter;
                NPC? tgt = ResolveBossOrEnemy(owner);
                Vector2 threatCenter = tgt != null ? tgt.Center : _targetRefPos;
                Vector2 away = (_weaveStartWorld - threatCenter).SafeNormalize(new Vector2(-_facing, -0.45f));

                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner,
                    _weaveStartWorld,
                    minDist: 700f,
                    maxDist: 1140f,
                    preferredDir: away,
                    avoidCenter: threatCenter,
                    minDistFromAvoid: 700f,
                    requireClearPath: true
                );
                if (Vector2.Distance(safeSpot, threatCenter) < 700f)
                {
                    Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 760f;
                    safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _weaveStartWorld, pushed)
                        ? pushed
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _weaveStartWorld, pushed);
                }

                _weaveEndWorld = safeSpot;
                _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _weaveStartWorld, _weaveEndWorld, 14, 78f);

                HelluviaFlagshipFxSystem.EmitShadowCorridor(_weaveStartWorld, _weaveEndWorld, widthPx: 38f, maxAge: 26);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_weaveStartWorld, 20, 14f, 34f, 82f, 225f, 0.86f, 30);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.28f, Volume = 0.98f }, _weaveStartWorld);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(_weaveStartWorld, 26, 8f, 28f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_weaveStartWorld, 46, 18f, 76f, 1.50f);
                }
            }
        }
        else if (_phase == PhaseSafeWeave700)
        {
            // Быстрый anti-projectile weave-перелёт в безопасную точку >= 700px от босса!
            float u = Math.Clamp(_phaseAge / (float)SafeWeaveTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.2f);
            Vector2 want = u >= 0.99f ? _weaveEndWorld : ProjectileWeavePathfinder.SamplePath(_weavePath!, ease);
            Vector2 delta = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity *= 0.60f;

            if (!Main.dedServ)
            {
                Vector2 back = delta.LengthSquared() > 2f ? -Vector2.Normalize(delta) : new Vector2(-_facing, 0f);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 5, 5f, 18f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 8, 15f, 52f, 1.30f, coneAngle: back.ToRotation(), coneSpread: 0.65f);
                if (_phaseAge % 2 == 0)
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 3, 10f, 22f, 64f, 160f, 0.86f, 24, coneAngle: back.ToRotation(), coneSpread: 0.6f);
            }

            if (_phaseAge >= SafeWeaveTicks)
            {
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _weaveEndWorld, out Vector2 landed);
                bp.GrantInvulnerability(LandingSpinTicks + 6);
                Projectile.ResetLocalNPCHitImmunity();

                // Сразу после блинка — резкий 360° прокрут!
                _phase = PhaseLandingSpin360;
                _phaseAge = 0;
                _spinAngle = -MathHelper.Pi * _facing;

                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, Vector2.UnitX, 15f, 30f, 215f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, -Vector2.UnitX, 15f, 30f, 215f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 18, 12f, 28f, 76f, 195f, 0.87f, 26);
                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 toBoss = (_targetRefPos - landed).SafeNormalize(Vector2.UnitX * _facing);
                    int wType = ModContent.ProjectileType<HelluviaCrimsonRiftWave>();
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector2 sd = toBoss.RotatedBy(k * 0.16f);
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), landed + sd * 44f, sd * 24f, wType, Projectile.damage, Projectile.knockBack * 0.8f, Projectile.owner, ai0: 1f);
                    }
                }
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(landed, pitchShift: -0.18f, volume: 0.98f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(landed, 30, 8f, 30f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 48, 18f, 78f, 1.52f);
                }
            }
        }
        else
        {
            // ФАЗА 5: Завершающий 360° прокрут после блинка!
            owner.velocity *= 0.72f;
            float u = MathHelper.Clamp(_phaseAge / (float)LandingSpinTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.35f);
            _spinAngle = (-MathHelper.Pi + MathHelper.TwoPi * 1.12f * ease) * _facing;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAngle - MathHelper.PiOver2);
            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                Vector2 rimPt = owner.MountedCenter + new Vector2(MathF.Cos(_spinAngle) * 460f, MathF.Sin(_spinAngle) * 165f);
                EffectDrawing.SpawnHelluviaFlagshipBurst(rimPt, 6, 6f, 18f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 9, 15f, 52f, 1.32f);
            }

            if (_phaseAge >= LandingSpinTicks)
            {
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, 560f, _spinAngle, _facing, 6.00f, 0.12f * _facing, 0.36f, 0.96f, maxAge: 16);
                bp.ArmSkill2Recast(_targetRefPos != Vector2.Zero ? _targetRefPos : owner.MountedCenter);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];

        if (_phase == PhaseWideHorizSpin)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)WideSpinTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 6f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            Vector2 piv = owner.MountedCenter;

            // Полностью горизонтальный 360° 3D-разрез огромного радиуса (`scaleY = 0.24f`, `planeRot = 0f`)!
            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, WideSpinRadiusPx * 0.86f, (WideSpinRadiusPx * 0.86f) * 0.30f, 0f, VoidBlack * (0.80f * env));
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, WideSpinRadiusPx, _spinAngle, _facing, 6.15f, 0f, 0.24f, env * 0.99f, 1.0f, Projectile.identity * 4.1f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, WideSpinRadiusPx * 0.82f, _spinAngle + MathHelper.Pi, -_facing, 5.65f, 0f, 0.28f, env * 0.88f, 0.95f, Projectile.identity * 8.3f, transformMatrix: transformMatrix);

            Vector2 handP = piv + new Vector2(MathF.Cos(_spinAngle) * 26f, MathF.Sin(_spinAngle) * 7f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, handP, _spinAngle, 0.66f, _facing < 0, Color.White, 1.85f, 0.95f);
            return;
        }

        if (_phase == PhaseDoubleDownSlash || _phase == PhaseTurnaroundSlash)
        {
            int dur = _phase == PhaseDoubleDownSlash ? DownSlashTicks : TurnSlashTicks;
            float u = MathHelper.Clamp(_phaseAge / (float)dur, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            Vector2 piv = Vector2.Lerp(owner.MountedCenter, _targetRefPos, 0.35f);

            // Двойной нисходящий 3D-разрез под углом!
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, DownSlashRadiusPx, _slashAngA, _facing, 4.15f, _slashPlaneRotA, 0.56f, env * 0.99f, 1.0f, Projectile.identity * 5.7f + _phase * 9.1f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, DownSlashRadiusPx * 0.92f, _slashAngB, _facing, 3.95f, _slashPlaneRotB, 0.46f, env * 0.94f, 1.0f, Projectile.identity * 11.3f + _phase * 4.3f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 12f, 0f), _slashAngA, 0.68f, _facing < 0, Color.White, 2.0f, 0.96f);
            return;
        }

        if (_phase == PhasePostInvulnDelay)
        {
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 10f, 4f), _slashAngB, 0.64f, _facing < 0, Color.White, 1.65f, 0.94f);
            return;
        }

        if (_phase == PhaseLandingSpin360)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)LandingSpinTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 6.5f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            Vector2 piv = owner.MountedCenter;

            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, 470f, (470f) * 0.30f, 0.12f * _facing, VoidBlack * (0.76f * env));
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, 560f, _spinAngle, _facing, 6.05f, 0.12f * _facing, 0.36f, env * 0.98f, 1.0f, Projectile.identity * 12.7f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, 475f, _spinAngle + MathHelper.Pi, -_facing, 5.45f, -0.14f * _facing, 0.42f, env * 0.88f, 0.92f, Projectile.identity * 15.3f, transformMatrix: transformMatrix);

            Vector2 handP = piv + new Vector2(MathF.Cos(_spinAngle) * 24f, MathF.Sin(_spinAngle) * 10f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, handP, _spinAngle, 0.64f, _facing < 0, Color.White, 1.85f, 0.95f);
        }
        return;
    }
}


/// <summary>
/// НАВЫК 3 — **Abyssal Depth-Sever (`HelluviaFlagshipSkill3Holdout` · КД 5с · 125 MP · v100_7)**:
/// 1) **Сразу после активации:** чистый `BLACK+RED` фликер на **16 тиков** + мощный выброс `parallaxNeedle`, телепорт над целью и
///    вертикальный удар вниз с органичным двухцветным V-пламенем и контр-дымом (`HelluviaFlagshipPlungePressure.fx`);
/// 2) **Пересечение босса и спавн в глубине Z:** выброс теней, `74` `parallaxNeedle` и короткая вспышка `BLACK+RED` (**3 тика**)
///    в момент спавна в глубине Z + полёт по огромной дуге-крюку (56 тиков, туман + `CrossFlare` + постоянные выбросы `parallaxNeedle`);
/// 3) **Перед самым ударом и в момент колющего выпада:** чистый `BLACK+RED` фликер без смены цветов (**16 тиков**, +10т!) + мощный колющий выпад с V-выбросом `parallaxNeedle` и V-шейдером насквозь;
/// 4) **2 горизонтальных 360° удара (`690px` / `740px`) с движением НАЗАД сквозь босса** + двойная вспышка `BLACK+RED -> RED+BLACK`;
/// 5) **Вместо телепорта — 360° вращающийся уход ударами (`PhaseSpinning360Retreat`, `22` тика):**
///    персонаж плавно уходит по безопасному `weave`-пути минимум на `700px` от босса, непрерывно крутясь `360°` ударами
///    с **на 50% меньшим радиусом (`360px`)** и шквалом `parallaxNeedle`!
/// </summary>
public sealed class HelluviaFlagshipSkill3Holdout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 14;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private const int PhasePlungePoise = 0;            // 6 тиков: телепорт над боссом + BLACK+RED 8 тиков!
    private const int PhaseVerticalPlunge = 1;         // До 15 тиков: мощный вертикальный удар вниз сквозь босса
    private const int PhaseDepthParabola = 2;          // 56 тиков: спавн в Z (BLACK+RED 3т) -> дуга-крюк -> BLACK+RED за 4т до удара!
    private const int PhasePiercingThrust = 3;         // 12 тиков: RED+BLACK (инверсия!) + колющий выпад с V-выбросом насквозь!
    private const int PhaseTwinHoriz360BackThrough = 4;// 24 тика (2×12т): 2 горизонтальных 360° удара + движение НАЗАД сквозь босса!
    private const int PhaseSpinning360Retreat = 5;     // 22 тика: вместо телепорта — 360° крутящийся уход ударами (радиус -50% = 360px) в >=700px!

    private const int PoiseTicks = 6;
    private const int MaxPlungeTicks = 15;
    private const int DepthParabolaTicks = 56;
    private const int PiercingThrustTicks = 12;
    private const int SingleSpinTicks = 12;
    private const int TwinHoriz360Ticks = SingleSpinTicks * 2;
    private const int SpinningRetreatTicks = 22;
    private const float RetreatSpinRadiusPx = 360f;    // Ровно на 50% меньше основных 360° ударов (720px -> 360px)!
    private const int DepthTrailCap = 42;
    private const int ThrustTrailCap = 16;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 118, 124);

    private int ItemType => (int)Projectile.ai[0];

    private int _phase = PhasePlungePoise;
    private int _phaseAge;
    private int _facing = 1;
    private int _targetNpcIdx = -1;
    private Vector2 _targetRefPos;
    private bool _crossedBoss;
    private bool _triggeredPreThrustFlash;

    // 4-точечная кубическая кривая Безье (огромная дуга-крюк в глубине Z позади босса!)
    private int _hookSide = 1;
    private Vector2 _paraP0;
    private Vector2 _paraP1;
    private Vector2 _paraP2;
    private Vector2 _paraP3;
    private Vector2 _depthCurWorld;
    private float _depthScale = 0.14f;
    private float _depthVelAngle;
    private readonly Vector2[] _depthTrail = new Vector2[DepthTrailCap];
    private readonly float[] _depthTrailScales = new float[DepthTrailCap];
    private int _depthTrailCount;

    // Колющий выпад насквозь
    private Vector2 _thrustStartWorld;
    private Vector2 _thrustEndWorld;
    private Vector2 _thrustDir = -Vector2.UnitX;
    private readonly Vector2[] _thrustTrail = new Vector2[ThrustTrailCap];
    private int _thrustTrailCount;

    // 2 горизонтальных 360° удара с движением НАЗАД сквозь босса
    private Vector2 _backStartWorld;
    private Vector2 _backEndWorld;
    private float _spinAngle;
    private int _spinDir = 1;
    private bool _startedSecondSpin;

    // Вращающийся 360° уход ударами в безопасную точку (>=700px, радиус -50%!)
    private Vector2 _retreatStartWorld;
    private Vector2 _retreatEndWorld;
    private Vector2[]? _retreatWeavePath;
    private float _retreatSpinAngle;

    public bool IsInDepthParabola => _phase == PhaseDepthParabola;
    public bool IsInRetreatSpin => _phase == PhaseSpinning360Retreat;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4000;

    public override void SetDefaults()
    {
        Projectile.width = 110;
        Projectile.height = 110;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = PoiseTicks + MaxPlungeTicks + DepthParabolaTicks + PiercingThrustTicks + TwinHoriz360Ticks + SpinningRetreatTicks + 30;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() =>
        (_phase == PhaseVerticalPlunge || _phase == PhasePiercingThrust || _phase == PhaseTwinHoriz360BackThrough || _phase == PhaseSpinning360Retreat) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseVerticalPlunge)
        {
            Vector2 start = owner.MountedCenter + new Vector2(0f, -40f);
            Vector2 end = owner.MountedCenter + new Vector2(0f, 250f);
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 220f, ref c);
        }
        if (_phase == PhasePiercingThrust)
        {
            Vector2 start = owner.MountedCenter - _thrustDir * 90f;
            Vector2 end = owner.MountedCenter + _thrustDir * 310f;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 230f, ref c);
        }
        if (_phase == PhaseTwinHoriz360BackThrough)
        {
            Vector2 piv = owner.MountedCenter;
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = near - piv;
            float rx = 700f;
            float ry = 700f * 0.42f;
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }
        if (_phase == PhaseSpinning360Retreat)
        {
            Vector2 piv = owner.MountedCenter;
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = near - piv;
            float rx = RetreatSpinRadiusPx;
            float ry = RetreatSpinRadiusPx * 0.46f;
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase switch
        {
            PhaseVerticalPlunge => 7.40f,
            PhasePiercingThrust => 8.80f,
            PhaseTwinHoriz360BackThrough => 5.60f,
            _ => 3.10f // Компактные 360° удары при крутящемся уходе в безопасное место!
        };
        modifiers.ArmorPenetration += 160;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(18);
            int pf = _phase == PhasePiercingThrust ? 10 : (_phase == PhaseSpinning360Retreat ? 3 : 6);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.55f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
        {
            Vector2 dir = _phase == PhasePiercingThrust ? _thrustDir : (_phase == PhaseVerticalPlunge ? Vector2.UnitY : new Vector2(_spinDir, 0f));
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, dir, _phase == PhaseSpinning360Retreat ? 1.05f : 1.40f, isCrit: true);
        }
    }

    private static bool IsValidTarget(NPC n) =>
        n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
        && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy);

    private NPC? ResolveVisibleTarget(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && IsValidTarget(Main.npc[_targetNpcIdx]))
        {
            _targetRefPos = Main.npc[_targetNpcIdx].Center;
            return Main.npc[_targetNpcIdx];
        }

        Rectangle visRect = new(
            (int)Main.screenPosition.X - 300,
            (int)Main.screenPosition.Y - 300,
            Main.screenWidth + 600,
            Main.screenHeight + 600
        );

        NPC? bestBoss = null;
        float bestBossSq = float.MaxValue;
        NPC? bestEnemy = null;
        float bestEnemySq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!IsValidTarget(n) || !visRect.Intersects(n.Hitbox))
                continue;

            float dSq = Vector2.DistanceSquared(owner.MountedCenter, n.Center);
            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || n.realLife >= 0;
            if (isBoss)
            {
                if (dSq < bestBossSq) { bestBossSq = dSq; bestBoss = n; }
            }
            else
            {
                if (dSq < bestEnemySq) { bestEnemySq = dSq; bestEnemy = n; }
            }
        }

        NPC? chosen = bestBoss ?? bestEnemy ?? CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1600f);
        if (chosen != null && IsValidTarget(chosen))
        {
            _targetNpcIdx = chosen.whoAmI;
            _targetRefPos = chosen.Center;
            return chosen;
        }
        return null;
    }

    private static Vector2 FindAboveTargetSpot(Player owner, NPC? tgt, Vector2 refPos)
    {
        float cx = tgt != null ? tgt.Center.X : refPos.X;
        float topY = tgt != null ? tgt.Top.Y : (refPos.Y - 32f);
        float[] heights = new float[] { 290f, 240f, 185f, 130f, 85f };
        for (int i = 0; i < heights.Length; i++)
        {
            Vector2 cand = new(cx, topY - heights[i]);
            if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                return cand;
        }
        return new Vector2(cx, topY - 96f);
    }

    private static Vector2 EvalCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
    }

    private void TriggerBossCrossVanishAndStartParabola(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _crossedBoss = true;
        _triggeredPreThrustFlash = false;
        _phase = PhaseDepthParabola;
        _phaseAge = 0;

        NPC? tgt = ResolveVisibleTarget(owner);
        Vector2 blastPos = tgt != null ? tgt.Center : owner.MountedCenter;
        _targetRefPos = blastPos;

        // В момент спавна игрока в глубине Z — ультра-короткий 2-импульсный фликер BLACK+RED (1t ON / 1t OFF)!
        HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: blastPos);
        HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(blastPos + new Vector2(0f, 70f), widthPx: 235f, heightPx: 880f, maxAge: 30);
        HelluviaFlagshipFxSystem.EmitHorizonRift(blastPos, 1180f, 245f, 0f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(blastPos, Vector2.UnitX, 18f, 40f, 290f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(blastPos, -Vector2.UnitX, 18f, 40f, 290f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(blastPos, -Vector2.UnitY, 17f, 38f, 260f, maxAge: 22, delayTicks: 2);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(blastPos, 28, 15f, 38f, 92f, 255f, 0.86f, 36);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(blastPos, pitchShift: -0.36f, volume: 1.0f, isHeavy: true);
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.34f, Volume = 0.96f }, blastPos);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(blastPos, 74, 22f, 105f, 1.74f);
            if (Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, blastPos, -0.38f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(blastPos, Vector2.UnitY, 15.0f, 12f, 14, 2800f));
            }
        }

        bp.HidePlayerInDepth(DepthParabolaTicks + 3);
        bp.GrantInvulnerability(DepthParabolaTicks + PiercingThrustTicks + TwinHoriz360Ticks + SpinningRetreatTicks + 18);

        _hookSide = _facing >= 0 ? 1 : -1;
        _paraP0 = blastPos + new Vector2(-_hookSide * 540f, -160f);
        _paraP1 = blastPos + new Vector2( _hookSide * 120f, -780f);
        _paraP2 = blastPos + new Vector2( _hookSide * 840f, -180f);
        _paraP3 = blastPos + new Vector2( _hookSide * 300f, -28f);

        _depthCurWorld = _paraP0;
        _depthScale = 0.14f;
        _depthTrailCount = 0;
        owner.velocity = Vector2.Zero;

        // Дополнительный выброс parallaxNeedle прямо в точке спавна в Z!
        if (!Main.dedServ)
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_paraP0, 26, 12f, 48f, 1.15f);
    }

    private void BeginPiercingThrust(Player owner, HelluviaSovereignBladePlayer bp, Vector2 liveCenter)
    {
        bp.RevealPlayerFromDepth();
        _phase = PhasePiercingThrust;
        _phaseAge = 0;
        _thrustTrailCount = 0;
        Projectile.ResetLocalNPCHitImmunity();

        Vector2 entrySpot = _paraP3;
        if (Collision.SolidCollision(entrySpot - owner.Size * 0.5f, owner.width, owner.height))
            entrySpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(owner, liveCenter, 140f, 340f, new Vector2(_hookSide, -0.15f), liveCenter, 90f, false);
        ProjectileWeavePathfinder.TrySafeBlinkTo(owner, entrySpot, out Vector2 landedEntry);

        _thrustStartWorld = landedEntry;
        _thrustDir = (liveCenter - landedEntry).SafeNormalize(new Vector2(-_hookSide, 0f));
        _facing = _thrustDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        Vector2 rawFarSide = liveCenter + _thrustDir * 360f;
        _thrustEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _thrustStartWorld, rawFarSide)
            ? rawFarSide
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _thrustStartWorld, rawFarSide);

        float tAng = _thrustDir.ToRotation();
        Vector2 back = -_thrustDir;

        // В МОМЕНТ УДАРА — продолжение резкого драйвового BLACK+RED строба (2 равных импульса 2t ON / 3t OFF)!
        HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: liveCenter);
        HelluviaFlagshipFxSystem.EmitHorizonRift(liveCenter, 1540f, 290f, tAng, maxAge: 28);
        HelluviaFlagshipFxSystem.EmitShadowCorridor(_thrustStartWorld, _thrustEndWorld, widthPx: 58f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_thrustStartWorld, back, 18f, 38f, 265f, maxAge: 22);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(liveCenter, back, 21f, 44f, 315f, maxAge: 24, delayTicks: 2);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(liveCenter, _thrustDir, 19f, 42f, 290f, maxAge: 24);

        // Огромный V-выброс parallaxNeedle и дыма назад + пробивной конус вперёд!
        for (int s = -1; s <= 1; s += 2)
        {
            float vWingAng = back.ToRotation() + s * 0.56f;
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(liveCenter, 10, 16f, 38f, 84f, 230f, 0.85f, 32, coneAngle: vWingAng, coneSpread: 0.28f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(liveCenter, 38, 22f, 102f, 1.72f, coneAngle: vWingAng, coneSpread: 0.28f);
        }
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_thrustStartWorld, 34, 18f, 82f, 1.54f, coneAngle: tAng, coneSpread: 0.65f);
            EffectDrawing.PlayHelluviaFlagshipSlashSound(liveCenter, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);
            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, RubyFlash, "✦ ABYSSAL DEPTH-PIERCE! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(owner, liveCenter, -0.40f, 0.90f, 0.15f, owner.HeldItem, 0.98f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(liveCenter, _thrustDir, 15.5f, 12f, 14, 3000f));
            }
        }
    }

    private void BeginTwinHoriz360BackThrough(Player owner)
    {
        _phase = PhaseTwinHoriz360BackThrough;
        _phaseAge = 0;
        _startedSecondSpin = false;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveVisibleTarget(owner);
        Vector2 liveCenter = tgt != null ? tgt.Center : _targetRefPos;
        _backStartWorld = owner.MountedCenter;
        Vector2 backDir = (liveCenter - _backStartWorld).SafeNormalize(-_thrustDir);
        _facing = backDir.X >= 0f ? 1 : -1;
        _spinDir = _facing;
        owner.ChangeDir(_facing);

        Vector2 rawBackGoal = liveCenter + backDir * 300f;
        _backEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _backStartWorld, rawBackGoal)
            ? rawBackGoal
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _backStartWorld, rawBackGoal);

        _spinAngle = -MathHelper.Pi * _spinDir;

        HelluviaFlagshipFxSystem.EmitHorizonRift(owner.MountedCenter, 1380f, 275f, 0f, maxAge: 22);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, Vector2.UnitX, 17f, 36f, 255f, maxAge: 20);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -Vector2.UnitX, 17f, 36f, 255f, maxAge: 20);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 18, 14f, 32f, 78f, 215f, 0.86f, 28);
        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: -0.24f, volume: 1.0f, isHeavy: true);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 52, 20f, 88f, 1.58f);
        }
    }

    private void BeginSpinning360Retreat(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _phase = PhaseSpinning360Retreat;
        _phaseAge = 0;
        Projectile.ResetLocalNPCHitImmunity();

        Vector2 fromPos = owner.MountedCenter;
        NPC? tgt = ResolveVisibleTarget(owner);
        Vector2 threatCenter = tgt != null ? tgt.Center : _targetRefPos;
        Vector2 away = (fromPos - threatCenter).SafeNormalize(new Vector2(_hookSide, -0.35f));

        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            owner,
            fromPos,
            minDist: 700f,
            maxDist: 1080f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 700f,
            requireClearPath: true
        );
        if (Vector2.Distance(safeSpot, threatCenter) < 700f)
        {
            Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 735f;
            safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, fromPos, pushed)
                ? pushed
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, fromPos, pushed);
        }

        _retreatStartWorld = fromPos;
        _retreatEndWorld = safeSpot;
        _retreatWeavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _retreatStartWorld, _retreatEndWorld, 16, 74f);
        _retreatSpinAngle = _spinAngle;
        _spinDir = -_spinDir;
        bp.GrantInvulnerability(SpinningRetreatTicks + 10);
        bp.ArmSkill3Recast();

        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(fromPos, 18, 12f, 28f, 70f, 185f, 0.86f, 26);
        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(fromPos, pitchShift: 0.06f, volume: 0.94f, isHeavy: false);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(fromPos, 38, 16f, 72f, 1.44f);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().RevealPlayerFromDepth();
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        if (_phase == PhasePlungePoise && _phaseAge == 0)
        {
            _facing = owner.direction >= 0 ? 1 : -1;
            NPC? tgt = ResolveVisibleTarget(owner);
            if (tgt == null)
                _targetRefPos = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (owner.MountedCenter + new Vector2(_facing * 260f, 0f));

            Vector2 preWarp = owner.MountedCenter;
            Vector2 aboveSpot = FindAboveTargetSpot(owner, tgt, _targetRefPos);
            ProjectileWeavePathfinder.TrySafeBlinkTo(owner, aboveSpot, out Vector2 landed);
            owner.velocity = Vector2.Zero;
            bp.GrantInvulnerability(PoiseTicks + MaxPlungeTicks + DepthParabolaTicks + PiercingThrustTicks + TwinHoriz360Ticks + SpinningRetreatTicks + 24);

            // СРАЗУ ПОСЛЕ АКТИВАЦИИ: резкий драйвовый 3-тактный BLACK+RED строб (2t ON · 3t OFF · 2t ON · 3t OFF · 2t ON)!
            HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 3, withPixelSort: true, focusWorld: landed);
            HelluviaFlagshipFxSystem.EmitShadowCorridor(preWarp, landed, widthPx: 44f, maxAge: 22);
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(preWarp, 14, 10f, 24f, 68f, 175f, 0.87f, 26);
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 16, 10f, 26f, 74f, 185f, 0.87f, 26);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.22f, Volume = 0.98f }, landed);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(preWarp, 34, 16f, 68f, 1.44f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 44, 18f, 78f, 1.52f);
                EffectDrawing.SpawnInwardHelluviaNeedles(landed + new Vector2(0f, 44f), 18, 80f, 215f, 1.36f);
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 12;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        bp.GrantInvulnerability(8);

        if (_phase == PhasePlungePoise)
        {
            owner.velocity *= 0.50f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, 0f);

            if (!Main.dedServ && _phaseAge % 2 == 1)
                EffectDrawing.SpawnInwardHelluviaNeedles(owner.MountedCenter + new Vector2(0f, 60f), 8, 75f, 190f, 1.28f);

            if (_phaseAge >= PoiseTicks)
            {
                _phase = PhaseVerticalPlunge;
                _phaseAge = 0;
                Projectile.ResetLocalNPCHitImmunity();
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -Vector2.UnitY, 14f, 30f, 185f, maxAge: 18);
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: -0.24f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 36, 18f, 78f, 1.48f, coneAngle: MathHelper.PiOver2, coneSpread: 1.05f);
                }
            }
        }
        else if (_phase == PhaseVerticalPlunge)
        {
            NPC? tgt = ResolveVisibleTarget(owner);
            float goalX = tgt != null ? tgt.Center.X : _targetRefPos.X;
            float goalY = tgt != null ? (tgt.Center.Y + 26f) : (_targetRefPos.Y + 26f);

            float dx = Math.Clamp((goalX - owner.MountedCenter.X) * 0.28f, -14f, 14f);
            Vector2 plungeStep = new(dx, 33.5f);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, plungeStep);
            owner.velocity = plungeStep;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, 0f);

            if (!Main.dedServ)
            {
                Vector2 tipPos = owner.MountedCenter + new Vector2(0f, 145f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float flareAng = -MathHelper.PiOver2 + s * 0.56f;
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(tipPos, 2, 13f, 28f, 64f, 165f, 0.85f, 22, coneAngle: flareAng, coneSpread: 0.28f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(tipPos, 8, 18f, 68f, 1.44f, coneAngle: flareAng, coneSpread: 0.30f);
                }
            }

            bool crossed = owner.MountedCenter.Y >= goalY || _phaseAge >= MaxPlungeTicks;
            if (crossed && !_crossedBoss)
                TriggerBossCrossVanishAndStartParabola(owner, bp);
        }
        else if (_phase == PhaseDepthParabola)
        {
            bp.HidePlayerInDepth(4);
            NPC? tgt = ResolveVisibleTarget(owner);
            Vector2 liveCenter = tgt != null ? tgt.Center : _targetRefPos;
            Vector2 shift = liveCenter - _targetRefPos;
            _paraP0 += shift;
            _paraP1 += shift;
            _paraP2 += shift;
            _paraP3 += shift;
            _targetRefPos = liveCenter;

            float u = MathHelper.Clamp(_phaseAge / (float)DepthParabolaTicks, 0f, 1f);
            float ease = u * u * (2.10f - 1.10f * u);
            float c = Math.Clamp(ease, 0f, 1f);

            Vector2 prevPos = _depthCurWorld;
            _depthCurWorld = EvalCubicBezier(_paraP0, _paraP1, _paraP2, _paraP3, c);
            _depthScale = MathHelper.Lerp(0.14f, 1.00f, 0.22f * c + 0.78f * c * c);
            Vector2 velVec = _depthCurWorld - prevPos;
            if (velVec.LengthSquared() > 1f)
                _depthVelAngle = velVec.ToRotation();

            int keep = Math.Min(_depthTrailCount, DepthTrailCap - 1);
            for (int i = keep; i > 0; i--)
            {
                _depthTrail[i] = _depthTrail[i - 1];
                _depthTrailScales[i] = _depthTrailScales[i - 1];
            }
            _depthTrail[0] = _depthCurWorld;
            _depthTrailScales[0] = _depthScale;
            _depthTrailCount = keep + 1;

            // Постоянные выбросы тумана и parallaxNeedle по всей дуге Z-параболы!
            if (!Main.dedServ)
            {
                Vector2 backFlow = -_depthVelAngle.ToRotationVector2();
                if (_phaseAge % 3 == 0)
                {
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                        _depthCurWorld + backFlow * (16f * _depthScale), 1,
                        3f * _depthScale, 10f * _depthScale,
                        48f * _depthScale, 138f * _depthScale, 0.89f, 24,
                        coneAngle: backFlow.ToRotation(), coneSpread: 0.55f
                    );
                }
                if (_phaseAge % 2 == 0)
                {
                    int nCnt = 5 + (int)MathF.Round(5f * _depthScale);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(
                        _depthCurWorld, nCnt,
                        12f * (0.45f + 0.55f * _depthScale), 46f * (0.45f + 0.55f * _depthScale),
                        0.95f + 0.45f * _depthScale,
                        coneAngle: backFlow.ToRotation(), coneSpread: 0.65f
                    );
                }
            }

            // ПЕРЕД САМИМ УДАРОМ (ровно за 5 тиков: 2t ON + 3t OFF -> точно в кадр удара следующий импульс!)
            if (!_triggeredPreThrustFlash && _phaseAge >= DepthParabolaTicks - 5)
            {
                _triggeredPreThrustFlash = true;
                HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: _depthCurWorld);
                if (!Main.dedServ)
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_depthCurWorld, 28, 16f, 68f, 1.44f);
            }

            owner.velocity = Vector2.Zero;
            Vector2 camFollow = Vector2.Lerp(liveCenter, _paraP3, c);
            if (!Collision.SolidCollision(camFollow - owner.Size * 0.5f, owner.width, owner.height))
                owner.Center = camFollow;

            if (_phaseAge >= DepthParabolaTicks)
                BeginPiercingThrust(owner, bp, liveCenter);
        }
        else if (_phase == PhasePiercingThrust)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)PiercingThrustTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.75f);
            Vector2 want = Vector2.Lerp(_thrustStartWorld, _thrustEndWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = _thrustDir * 18f;
            owner.ChangeDir(_facing);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _thrustDir.ToRotation() - MathHelper.PiOver2);

            int keep = Math.Min(_thrustTrailCount, ThrustTrailCap - 1);
            for (int i = keep; i > 0; i--)
                _thrustTrail[i] = _thrustTrail[i - 1];
            _thrustTrail[0] = owner.MountedCenter;
            _thrustTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                Vector2 tipPos = owner.MountedCenter + _thrustDir * 165f;
                Vector2 back = -_thrustDir;
                for (int s = -1; s <= 1; s += 2)
                {
                    float wingAng = back.ToRotation() + s * 0.54f;
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(tipPos, 2, 14f, 30f, 66f, 175f, 0.85f, 22, coneAngle: wingAng, coneSpread: 0.25f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(tipPos, 9, 20f, 78f, 1.50f, coneAngle: wingAng, coneSpread: 0.26f);
                }
            }

            if (_phaseAge >= PiercingThrustTicks)
                BeginTwinHoriz360BackThrough(owner);
        }
        else if (_phase == PhaseTwinHoriz360BackThrough)
        {
            float totalU = MathHelper.Clamp(_phaseAge / (float)TwinHoriz360Ticks, 0f, 1f);
            float moveEase = 1f - MathF.Pow(1f - totalU, 2.0f);
            Vector2 want = Vector2.Lerp(_backStartWorld, _backEndWorld, moveEase);
            Vector2 delta = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = delta;

            if (!_startedSecondSpin && _phaseAge > SingleSpinTicks)
            {
                _startedSecondSpin = true;
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, 690f, _spinAngle, _spinDir, 6.05f, 0f, 0.24f, 0.96f, maxAge: 16);

                _spinDir = -_spinDir;
                Projectile.ResetLocalNPCHitImmunity();
                // 1 резкий BLACK+RED на последнем ударе (второй сокрушительный 360°)!
                HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: owner.MountedCenter);
                HelluviaFlagshipFxSystem.EmitHorizonRift(owner.MountedCenter, 1520f, 305f, 0f, maxAge: 24);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, Vector2.UnitX, 19f, 40f, 285f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, -Vector2.UnitX, 19f, 40f, 285f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 22, 15f, 36f, 84f, 235f, 0.86f, 30);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 62, 22f, 96f, 1.66f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.34f, 0.90f, 0.14f, owner.HeldItem, 0.94f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, new Vector2(_spinDir, 0f), 13.5f, 12f, 12, 2600f));
                    }
                }
            }

            int localAge = _startedSecondSpin ? (_phaseAge - SingleSpinTicks) : _phaseAge;
            float spinU = MathHelper.Clamp(localAge / (float)SingleSpinTicks, 0f, 1f);
            float spinEase = 1f - MathF.Pow(1f - spinU, 2.3f);
            _spinAngle = (-MathHelper.Pi + MathHelper.TwoPi * 1.15f * spinEase) * _spinDir;
            owner.ChangeDir(_spinDir);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAngle - MathHelper.PiOver2);

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                float rad = _startedSecondSpin ? 740f : 690f;
                Vector2 rimPt = owner.MountedCenter + new Vector2(MathF.Cos(_spinAngle) * (rad * 0.84f), MathF.Sin(_spinAngle) * (rad * 0.24f));
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(rimPt, 2, 8f, 18f, 58f, 150f, 0.87f, 20);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 10, 16f, 58f, 1.38f);
            }

            if (_phaseAge >= TwinHoriz360Ticks)
            {
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, 740f, _spinAngle, _spinDir, 6.10f, 0f, 0.24f, 0.98f, maxAge: 18);
                BeginSpinning360Retreat(owner, bp);
            }
        }
        else
        {
            // ФАЗА 5 (ВМЕСТО ТЕЛЕПОРТА): персонаж двигается по weave-пути в безопасное место (>=700px),
            // непрерывно крутясь на 360° ударами с радиусом на 50% меньше (360px)!
            float u = MathHelper.Clamp(_phaseAge / (float)SpinningRetreatTicks, 0f, 1f);
            float moveEase = 1f - MathF.Pow(1f - u, 1.85f);
            Vector2 want = u >= 0.99f ? _retreatEndWorld : ProjectileWeavePathfinder.SamplePath(_retreatWeavePath!, moveEase);
            Vector2 delta = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = delta * 0.65f;

            // 3 быстрых полных 360° прокрута за время ухода!
            _retreatSpinAngle = (-MathHelper.Pi + MathHelper.TwoPi * 3.0f * u) * _spinDir;
            owner.ChangeDir(delta.X >= 0f ? 1 : -1);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _retreatSpinAngle - MathHelper.PiOver2);

            // Обновляем локальный кд удара каждые 7 тиков (1 удар за каждый 360° прокрут!) + dissolve-след!
            if (_phaseAge == 7 || _phaseAge == 14)
            {
                Projectile.ResetLocalNPCHitImmunity();
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, RetreatSpinRadiusPx, _retreatSpinAngle, _spinDir, 5.85f, 0f, 0.28f, 0.94f, maxAge: 13);
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: 0.14f, volume: 0.86f, isHeavy: false);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 22, 16f, 64f, 1.36f);
                }
            }

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                Vector2 back = delta.LengthSquared() > 2f ? -Vector2.Normalize(delta) : new Vector2(-_facing, 0f);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 3, 9f, 20f, 52f, 132f, 0.86f, 20, coneAngle: back.ToRotation(), coneSpread: 0.65f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 10, 15f, 54f, 1.32f, coneAngle: back.ToRotation(), coneSpread: 0.85f);
            }

            if (_phaseAge >= SpinningRetreatTicks)
            {
                Vector2 landed = owner.MountedCenter;
                bp.GrantInvulnerability(10);
                HelluviaFlagshipFxSystem.EmitDissolveSlash(landed, RetreatSpinRadiusPx, _retreatSpinAngle, _spinDir, 5.90f, 0f, 0.28f, 0.94f, maxAge: 14);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, Vector2.UnitX, 13f, 24f, 165f, maxAge: 16);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, -Vector2.UnitX, 13f, 24f, 165f, maxAge: 16);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 14, 10f, 22f, 64f, 160f, 0.87f, 24);
                if (!Main.dedServ)
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 36, 16f, 68f, 1.44f);
                bp.ArmSkill3Recast();
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public void DrawDepthParabolaBehindBoss(SpriteBatch sb)
    {
        if (Main.dedServ || _phase != PhaseDepthParabola)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float u = MathHelper.Clamp(_phaseAge / (float)DepthParabolaTicks, 0f, 1f);
        float zSc = _depthScale;

        if (_depthTrailCount >= 3)
        {
            float baseW = MathHelper.Lerp(12f, 84f, zSc);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _depthTrail[0], _depthTrail.AsSpan(1, _depthTrailCount - 1), baseW, VoidBlack, VoidBlack, DeepCrimson, 0.94f, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _depthTrail[0], _depthTrail.AsSpan(1, _depthTrailCount - 1), baseW * 0.46f, DeepCrimson, PureScarlet, RubyFlash, 0.95f, 0.80f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _depthTrail[0], _depthTrail.AsSpan(1, _depthTrailCount - 1), baseW * 0.16f, PureScarlet, RubyFlash, RubyGlint, 0.97f, 0.90f);
        }

        Vector2 flow = _depthVelAngle.ToRotationVector2();
        float smSz = MathHelper.Lerp(48f, 205f, zSc);
        EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _depthCurWorld - flow * (20f * zSc), smSz * 1.55f, smSz * 1.02f, _depthVelAngle, 0.18f, 0.88f + 0.10f * u, Projectile.identity * 4.7f, flow);
        EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _depthCurWorld - flow * (54f * zSc), smSz * 1.30f, smSz * 0.86f, _depthVelAngle + 0.35f, 0.32f, 0.80f, Projectile.identity * 11.3f, flow);
        if (_depthTrailCount >= 8)
        {
            int midIdx = Math.Min(10, _depthTrailCount - 1);
            float midSc = _depthTrailScales[midIdx];
            float midSz = MathHelper.Lerp(40f, 165f, midSc);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _depthTrail[midIdx], midSz * 1.45f, midSz * 0.92f, _depthVelAngle - 0.25f, 0.42f, 0.72f, Projectile.identity * 19.1f, flow);
        }

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 scr = _depthCurWorld - Main.screenPosition;
        Color depthBody = Color.Lerp(new Color(14, 2, 6), new Color(34, 6, 12), zSc);
        sb.Draw(bloom, scr, null, EffectDrawing.Surface(depthBody, 0.94f), _depthVelAngle + MathHelper.PiOver2, bloom.Size() * 0.5f, new Vector2(28f * zSc, 50f * zSc) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, scr + new Vector2(0f, -12f * zSc), null, EffectDrawing.Emission(RubyFlash, 0.90f * (0.45f + 0.55f * zSc)), 0f, bloom.Size() * 0.5f, (18f * zSc) / bloom.Width, SpriteEffects.None, 0f);

        Color swordTint = Color.Lerp(new Color(38, 8, 16), Color.White, Math.Clamp((zSc - 0.14f) / 0.86f, 0f, 1f));
        EffectDrawing.DrawHelluviaSwordInWorld(
            sb, _depthCurWorld, _depthVelAngle,
            scale: 0.64f * zSc,
            flipHorizontal: _hookSide > 0,
            lightColor: swordTint,
            glowBoost: 0.80f + 1.25f * zSc,
            shadowAlpha: 0.92f
        );

        float flarePulse = 0.90f + 0.16f * MathF.Sin(time * 14f);
        float flareLen = MathHelper.Lerp(95f, 340f, zSc) * flarePulse;
        float flareThick = MathHelper.Lerp(5.5f, 16.5f, zSc);
        EffectDrawing.DrawSharpCrossFlare(scr, _depthVelAngle, 0.14f, flareLen, flareThick, VoidBlack, PureScarlet, RubyGlint, 0.92f + 0.08f * u, 0.56f);
        EffectDrawing.DrawSharpCrossFlare(scr, _depthVelAngle + MathHelper.PiOver4, 0.18f, flareLen * 0.56f, flareThick * 0.68f, VoidBlack, RubyFlash, RubyGlint, 0.78f * (0.55f + 0.45f * u), 0.84f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];

        if (_phase == PhasePlungePoise || _phase == PhaseVerticalPlunge)
        {
            float inten = _phase == PhasePlungePoise
                ? MathHelper.Lerp(0.25f, 0.62f, _phaseAge / (float)PoiseTicks)
                : MathHelper.Lerp(0.65f, 1.00f, Math.Clamp(_phaseAge / 10f, 0f, 1f));

            float pW = MathHelper.Lerp(280f, 445f, inten);
            float pH = MathHelper.Lerp(325f, 440f, inten);
            Vector2 shroudCenter = owner.MountedCenter + new Vector2(0f, pH * 0.34f);
            EffectDrawing.DrawHelluviaFlagshipPlungePressure(sb, shroudCenter, pW, pH, inten, 0.96f, Projectile.identity * 6.3f, rotation: 0f, transformMatrix: transformMatrix);

            EffectDrawing.DrawHelluviaSwordInWorld(
                sb, owner.MountedCenter + new Vector2(0f, 12f),
                bladeWorldAngle: MathHelper.PiOver2,
                scale: 0.68f,
                flipHorizontal: _facing < 0,
                lightColor: Color.White,
                glowBoost: 1.80f + inten * 0.45f,
                shadowAlpha: 0.96f
            );
            return;
        }

        if (_phase == PhasePiercingThrust)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)PiercingThrustTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
            float tAng = _thrustDir.ToRotation();

            if (_thrustTrailCount >= 3)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _thrustTrail[0], _thrustTrail.AsSpan(1, _thrustTrailCount - 1), 94f * env, VoidBlack, VoidBlack, DeepCrimson, 0.96f * env, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _thrustTrail[0], _thrustTrail.AsSpan(1, _thrustTrailCount - 1), 46f * env, DeepCrimson, PureScarlet, RubyFlash, 0.96f * env, 0.82f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _thrustTrail[0], _thrustTrail.AsSpan(1, _thrustTrailCount - 1), 16f * env, PureScarlet, RubyFlash, RubyGlint, 0.98f * env, 0.90f, transformMatrix: transformMatrix);
            }

            float pW = 465f;
            float pH = 510f;
            Vector2 shroudCenter = owner.MountedCenter + _thrustDir * (pH * 0.34f);
            EffectDrawing.DrawHelluviaFlagshipPlungePressure(sb, shroudCenter, pW, pH, 1.0f, 0.98f * env, Projectile.identity * 9.7f, rotation: tAng - MathHelper.PiOver2, transformMatrix: transformMatrix);

            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + _thrustDir * 14f, tAng, 0.70f, _facing < 0, Color.White, 2.10f, 0.96f);
            Vector2 tipScr = (owner.MountedCenter + _thrustDir * (14f + 297f * 0.70f)) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(tipScr, tAng, 0.14f, 340f * env, 18f * env, VoidBlack, PureScarlet, RubyGlint, 0.98f * env, 0.48f);
            return;
        }

        if (_phase == PhaseTwinHoriz360BackThrough)
        {
            int localAge = _startedSecondSpin ? (_phaseAge - SingleSpinTicks) : _phaseAge;
            float spinU = MathHelper.Clamp(localAge / (float)SingleSpinTicks, 0f, 1f);
            float env = MathF.Min(1f, spinU * 6.5f) * (1f - Math.Clamp((spinU - 0.74f) / 0.26f, 0f, 1f));
            float rad = _startedSecondSpin ? 740f : 690f;
            Vector2 piv = owner.MountedCenter;

            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, rad * 0.84f, (rad * 0.84f) * 0.30f, 0f, VoidBlack * (0.80f * env));
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, rad, _spinAngle, _spinDir, 6.12f, 0f, 0.24f, env * 0.99f, 1.0f, Projectile.identity * (_startedSecondSpin ? 13.7f : 6.1f), transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, rad * 0.82f, _spinAngle + MathHelper.Pi, -_spinDir, 5.55f, 0f, 0.28f, env * 0.88f, 0.94f, Projectile.identity * (_startedSecondSpin ? 17.3f : 10.9f), transformMatrix: transformMatrix);

            Vector2 handP = piv + new Vector2(MathF.Cos(_spinAngle) * 26f, MathF.Sin(_spinAngle) * 7f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, handP, _spinAngle, 0.66f, _spinDir < 0, Color.White, 1.90f, 0.95f);
            return;
        }

        if (_phase == PhaseSpinning360Retreat)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)SpinningRetreatTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.80f) / 0.20f, 0f, 1f));
            Vector2 piv = owner.MountedCenter;

            // Компактные 360° удары с радиусом на 50% меньше (360px) при движении в безопасную зону!
            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, RetreatSpinRadiusPx * 0.84f, (RetreatSpinRadiusPx * 0.84f) * 0.30f, 0f, VoidBlack * (0.76f * env));
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, RetreatSpinRadiusPx, _retreatSpinAngle, _spinDir, 5.95f, 0f, 0.28f, env * 0.98f, 0.96f, Projectile.identity * 21.3f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, RetreatSpinRadiusPx * 0.82f, _retreatSpinAngle + MathHelper.Pi, -_spinDir, 5.35f, 0.10f * _spinDir, 0.34f, env * 0.86f, 0.90f, Projectile.identity * 27.9f, transformMatrix: transformMatrix);

            Vector2 handP = piv + new Vector2(MathF.Cos(_retreatSpinAngle) * 20f, MathF.Sin(_retreatSpinAngle) * 6f);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, handP, _retreatSpinAngle, 0.56f, _spinDir < 0, Color.White, 1.75f, 0.94f);
        }
        return;
    }
}


/// <summary>
/// НАВЫК 4 — **Shadow Assault (`HelluviaFlagshipSkill4Holdout` · КД 5с · 135 MP · v100_12)**:
/// - **Фиксация камеры на цели** на всё время навыка (`bp.LockCameraOnAssaultTarget`) с плавным возвратом после завершения!
/// - **Анти-застревание (`FindClearShadowSpot` + теневой проход):** персонаж больше не цепляется за 1-тайловые выступы,
///   полы и рельеф — вся хореография всегда проходит от начала до конца без сбоев!
/// 1) **Mist Shift окутывание (`PhaseMistEnvelop`, `10`т):** плотный туман и тени сгущаются в игрока + `BLACK+RED` фликер + `parallaxNeedle`;
/// 2) **Уход теней в ближайшую границу экрана (`PhasePullToNearestEdge`, `8`т):** резкий влёт в край экрана со всплеском теней и игл;
/// 3) **Колющий вылет из противоположной стороны экрана прямо в босса (`PhaseOppositeEdgePierce`, `13`т):**
///    вылет из противоположного края экрана сквозь цель с разбросом густой тени, V-шейдером и ливнем `parallaxNeedle`;
/// 4) **8 сверхбыстрых ударов по кругу вокруг босса (`PhaseEightCircleBlitz`, `32`т = `8×4`т):**
///    телепорты по кругу (нижние точки автоматически поднимаются над полом, никогда не застревают!) + 3D-трейлы и dissolve;
/// 5) **Большой 360° 3D-разрез вокруг босса (`PhaseGrand3DRift`, `14`т):**
///    игрок растворяется в тенях, вокруг босса проходит огромный 3D-разрез (формирует верхнюю горизонтальную перекладину Креста);
/// 6) **Вырыв тенями из нижней части экрана ровно под целью и прошивка наверх (`PhaseUpwardCrossPierce`, `11`т):**
///    игрок в тенях вырывается строго из нижнего края экрана под боссом и пролетает цель насквозь вверх,
///    вырезая высокий **готический Крест (`†`)** (горизонтальная перекладина в верхней трети, длинный вертикальный луч снизу доверху!);
/// 7) **Через `0.50с` (`30` тиков) Крест вспыхивает + `s_rays` + 1.00с чисто-белый фон с красными и чёрными звёздами ->
///    резкое исчезновение под `BLACK + RED` (`PhaseCrossIgnitionAndWhiteStarfield`, `30 + 60`т)**!
/// </summary>
public sealed class HelluviaFlagshipSkill4Holdout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public int FlagshipDrawOrder => 16;
    public HelluviaSceneEffectLayer SceneLayer => _phase == PhaseCrossIgnitionAndWhiteStarfield ? HelluviaSceneEffectLayer.FinaleOverlay : HelluviaSceneEffectLayer.ActiveProjectiles;
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    private const int PhaseMistEnvelop = 0;                    // 10 тиков: окутывание тенями как Mist Shift
    private const int PhasePullToNearestEdge = 1;              // 8 тиков: резкий уход теней в ближайшую границу экрана
    private const int PhaseOppositeEdgePierce = 2;             // 13 тиков: вылет колющим рывком из противоположного края экрана в босса!
    private const int PhaseEightCircleBlitz = 3;               // 32 тика (8 × 4 тика): 8 очень быстрых ударов по кругу вокруг босса!
    private const int PhaseGrand3DRift = 4;                    // 14 тиков: большой 360° 3D-разрез вокруг босса + сгущение теней снизу экрана!
    private const int PhaseUpwardCrossPierce = 5;              // 11 тиков: вырыв тенями из нижней части экрана прямо под целью -> прошивка наверх в Крест!
    private const int PhaseCrossIgnitionAndWhiteStarfield = 6; // 90 тиков (30т = 0.50с до вспышки -> 60т = 1.00с белый звёздный фон -> резкий обрыв под BLACK+RED!)

    private const int MistEnvelopTicks = 10;
    private const int PullToEdgeTicks = 8;
    private const int EdgePierceTicks = 13;
    private const int SingleBlitzTicks = 4;
    private const int TotalBlitzStrikes = 8;
    private const int EightBlitzTotalTicks = SingleBlitzTicks * TotalBlitzStrikes;
    private const int GrandRiftTicks = 14;
    private const int UpwardPierceTicks = 11;
    private const int CrossPreIgniteTicks = 15;                // В 2× короче: ровно 0.25 сек плавающего тумана и замедленных игл до вспышки!
    private const int WhiteStarfieldDurationTicks = 38;        // 0.63 сек белого звёздного фона с ДВУМЯ продлёнными 6-тиковыми BW-вспышками!
    private const int CrossFinaleTotalTicks = CrossPreIgniteTicks + WhiteStarfieldDurationTicks;
    private const int PierceTrailCap = 20;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 118, 124);

    private int ItemType => (int)Projectile.ai[0];

    private int _phase = PhaseMistEnvelop;
    private int _phaseAge;
    private int _facing = 1;
    private int _targetNpcIdx = -1;
    private Vector2 _targetRefPos;

    // Фаза 1: уход в ближайшую границу экрана
    private int _exitSide = -1;
    private Vector2 _pullStartWorld;
    private Vector2 _exitEdgeWorld;
    private Vector2 _pullCurWorld;

    // Фаза 2: вылет из противоположной границы прямо в босса
    private Vector2 _pierceStartWorld;
    private Vector2 _pierceEndWorld;
    private Vector2 _pierceDir = -Vector2.UnitX;
    private readonly Vector2[] _pierceTrail = new Vector2[PierceTrailCap];
    private int _pierceTrailCount;

    // Фаза 3: 8 быстрых телепортационных ударов по кругу вокруг босса
    private int _blitzIdx = -1;
    private float _blitzAimAng;
    private float _blitzPlaneRot;
    private float _blitzCurAng;
    private int _blitzSwingDir = 1;

    // Фазы 4-6: 360° 3D-разрез -> вырыв из нижней части экрана под боссом -> высокий готический Крест (`†`) -> 0.50с -> s_rays + 1.00с белый звёздный фон!
    private Vector2 _crossCenterWorld;  // Центр босса (через него проходит длинный вертикальный луч Креста)
    private Vector2 _crossHubWorld;     // Пересечение Креста (верхняя треть: _crossCenterWorld.Y - 185f, точно как на зелёном эскизе!)
    private Vector2 _upwardStartWorld;  // Самый низ экрана ровно под целью!
    private Vector2 _upwardEndWorld;    // Высоко над целью в чистом воздухе!
    private Vector2 _upwardVisualPos;   // Плавная визуальная позиция вырыва тенями (не стопорится о блоки пола!)
    private bool _crossIgnited;
    private float _grandRiftAngle;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4600;

    public override void SetDefaults()
    {
        Projectile.width = 110;
        Projectile.height = 110;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = MistEnvelopTicks + PullToEdgeTicks + EdgePierceTicks + EightBlitzTotalTicks + GrandRiftTicks + UpwardPierceTicks + CrossFinaleTotalTicks + 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == PhaseOppositeEdgePierce)
            return null;
        if (_phase == PhaseEightCircleBlitz)
            return null;
        if (_phase == PhaseGrand3DRift && _phaseAge <= 10)
            return null;
        if (_phase == PhaseUpwardCrossPierce)
            return null;
        if (_phase == PhaseCrossIgnitionAndWhiteStarfield && _phaseAge >= CrossPreIgniteTicks && _phaseAge <= CrossPreIgniteTicks + 8)
            return null;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseOppositeEdgePierce)
        {
            Vector2 start = owner.MountedCenter - _pierceDir * 110f;
            Vector2 end = owner.MountedCenter + _pierceDir * 340f;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 250f, ref c);
        }
        if (_phase == PhaseEightCircleBlitz)
        {
            Vector2 piv = Vector2.Lerp(owner.MountedCenter, _targetRefPos, 0.45f);
            Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, piv) <= 475f * 475f;
        }
        if (_phase == PhaseGrand3DRift)
        {
            Vector2 near = Vector2.Clamp(_crossCenterWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, _crossCenterWorld) <= 860f * 860f;
        }
        if (_phase == PhaseUpwardCrossPierce)
        {
            Vector2 start = _upwardStartWorld + new Vector2(0f, 60f);
            Vector2 end = _upwardEndWorld + new Vector2(0f, -120f);
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 275f, ref c);
        }
        if (_phase == PhaseCrossIgnitionAndWhiteStarfield)
        {
            Vector2 near = Vector2.Clamp(_crossCenterWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, _crossCenterWorld) <= 760f * 760f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase switch
        {
            PhaseOppositeEdgePierce => 8.40f,
            PhaseEightCircleBlitz => 2.35f,
            PhaseGrand3DRift => 6.40f,
            PhaseUpwardCrossPierce => 8.80f,
            _ => 11.40f
        };
        modifiers.ArmorPenetration += 180;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(18);
            int pf = _phase == PhaseCrossIgnitionAndWhiteStarfield ? 12 : (_phase == PhaseUpwardCrossPierce ? 10 : (_phase == PhaseOppositeEdgePierce ? 8 : 2));
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.60f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
        {
            Vector2 dir = _phase == PhaseUpwardCrossPierce ? -Vector2.UnitY : (_phase == PhaseOppositeEdgePierce ? _pierceDir : _blitzAimAng.ToRotationVector2());
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, dir, _phase == PhaseEightCircleBlitz ? 1.05f : 1.40f, isCrit: true);
        }
    }

    public override void OnKill(int timeLeft)
    {
        HelluviaFlagshipFxSystem.DeactivateWhiteStarfield();
        HelluviaFlagshipFxSystem.SetTrajectoryTimeDilation(false);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().RevealPlayerFromDepth();
    }

    private static bool IsValidTarget(NPC n) =>
        n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
        && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy);

    private NPC? ResolveTarget(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && IsValidTarget(Main.npc[_targetNpcIdx]))
        {
            _targetRefPos = Main.npc[_targetNpcIdx].Center;
            return Main.npc[_targetNpcIdx];
        }

        Rectangle visRect = new(
            (int)Main.screenPosition.X - 420,
            (int)Main.screenPosition.Y - 420,
            Main.screenWidth + 840,
            Main.screenHeight + 840
        );

        NPC? bestBoss = null;
        float bestBossSq = float.MaxValue;
        NPC? bestEnemy = null;
        float bestEnemySq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!IsValidTarget(n) || !visRect.Intersects(n.Hitbox))
                continue;

            float dSq = Vector2.DistanceSquared(owner.MountedCenter, n.Center);
            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || n.realLife >= 0;
            if (isBoss)
            {
                if (dSq < bestBossSq) { bestBossSq = dSq; bestBoss = n; }
            }
            else
            {
                if (dSq < bestEnemySq) { bestEnemySq = dSq; bestEnemy = n; }
            }
        }

        NPC? chosen = bestBoss ?? bestEnemy ?? CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2600f);
        if (chosen != null && IsValidTarget(chosen))
        {
            _targetNpcIdx = chosen.whoAmI;
            _targetRefPos = chosen.Center;
            return chosen;
        }
        return null;
    }

    /// <summary>
    /// Гарантированно находит чистую не-твёрдую позицию (поднимаясь вверх из тайлов пола по 16px —
    /// устраняет застревания о 1-тайловые выступы, уклоны и землю!).
    /// </summary>
    private static Vector2 FindClearShadowSpot(Player owner, Vector2 desired, float maxLiftPx = 320f)
    {
        float minX = 64f;
        float maxX = MathF.Max(128f, Main.maxTilesX * 16f - 64f);
        float minY = 64f;
        float maxY = MathF.Max(128f, Main.maxTilesY * 16f - 64f);
        desired.X = Math.Clamp(desired.X, minX, maxX);
        desired.Y = Math.Clamp(desired.Y, minY, maxY);

        if (!Collision.SolidCollision(desired - owner.Size * 0.5f, owner.width, owner.height))
            return desired;

        // 1. Плавно поднимаемся вверх над полом/выступами
        for (float lift = 16f; lift <= maxLiftPx; lift += 16f)
        {
            Vector2 cand = new(desired.X, Math.Clamp(desired.Y - lift, minY, maxY));
            if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                return cand;
        }

        // 2. Пробуем небольшой сдвиг влево/вправо + вверх
        for (float dx = 32f; dx <= 160f; dx += 32f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                for (float lift = 0f; lift <= 160f; lift += 32f)
                {
                    Vector2 cand = new(Math.Clamp(desired.X + s * dx, minX, maxX), Math.Clamp(desired.Y - lift, minY, maxY));
                    if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                        return cand;
                }
            }
        }

        return owner.MountedCenter;
    }

    /// <summary>
    /// Плавно ведёт игрока к `want` во время неуязвимых теневых рывков, автоматически перешагивая 1-тайловые выступы,
    /// чтобы персонаж НИКОГДА не застревал и не ломал хореографию!
    /// </summary>
    private static void ShadowGlideTo(Player owner, Vector2 want)
    {
        Vector2 safeWant = FindClearShadowSpot(owner, want, maxLiftPx: 140f);
        Vector2 delta = safeWant - owner.MountedCenter;
        ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);

        // Если зацепились за 1-тайловый порог или склон — плавно переступаем тенью в чистую точку!
        if (Vector2.DistanceSquared(owner.MountedCenter, safeWant) > 22f * 22f)
            ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeWant, out _);
    }

    private void BeginPullToNearestEdge(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _phase = PhasePullToNearestEdge;
        _phaseAge = 0;

        _pullStartWorld = owner.MountedCenter;
        float camCenterX = _targetRefPos.X;
        _exitSide = _pullStartWorld.X <= camCenterX ? -1 : 1;
        EffectDrawing.GetVisibleWorldHalfExtents(out float visHalfW, out _);
        float edgeX = camCenterX + _exitSide * (visHalfW + 24f);
        _exitEdgeWorld = new Vector2(edgeX, _pullStartWorld.Y);
        _pullCurWorld = _pullStartWorld;

        bp.HidePlayerInDepth(PullToEdgeTicks + 2);
        Vector2 edgeDir = new(_exitSide, 0f);
        HelluviaFlagshipFxSystem.EmitShadowCorridor(_pullStartWorld, _exitEdgeWorld, widthPx: 54f, maxAge: 20);
        HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(_exitEdgeWorld, -edgeDir, count: 18);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_pullStartWorld, 16, 16f, 36f, 76f, 195f, 0.86f, 24, coneAngle: edgeDir.ToRotation(), coneSpread: 0.45f);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.34f, Volume = 0.98f }, _pullStartWorld);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_pullStartWorld, 36, 18f, 80f, 1.50f, coneAngle: edgeDir.ToRotation(), coneSpread: 0.42f);
        }
    }

    private void BeginOppositeEdgePierce(Player owner, HelluviaSovereignBladePlayer bp)
    {
        bp.RevealPlayerFromDepth();
        _phase = PhaseOppositeEdgePierce;
        _phaseAge = 0;
        _pierceTrailCount = 0;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveTarget(owner);
        Vector2 bossPos = tgt != null ? tgt.Center : _targetRefPos;
        _targetRefPos = bossPos;

        // Вылетаем строго с ПРОТИВОПОЛОЖНОГО края зафиксированного экрана, гарантированно выше тайлов пола!
        int enterSide = -_exitSide;
        EffectDrawing.GetVisibleWorldHalfExtents(out float visHalfW, out _);
        float rawEnterX = bossPos.X + enterSide * Math.Clamp(visHalfW * 0.96f, 340f, 1600f);
        Vector2 enterSpot = FindClearShadowSpot(owner, new Vector2(rawEnterX, bossPos.Y - 18f), maxLiftPx: 320f);

        ProjectileWeavePathfinder.TrySafeBlinkTo(owner, enterSpot, out Vector2 landedEnter);
        _pierceStartWorld = landedEnter;
        _pierceDir = (bossPos - landedEnter).SafeNormalize(new Vector2(-enterSide, 0f));
        _facing = _pierceDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        // Конечная точка пронзания гарантированно чистая от блоков (никогда не обрывается об уступ!)
        _pierceEndWorld = FindClearShadowSpot(owner, bossPos + _pierceDir * 240f, maxLiftPx: 220f);

        HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: bossPos);
        HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(_pierceStartWorld, _pierceDir, count: 24);
        HelluviaFlagshipFxSystem.EmitShadowCorridor(_pierceStartWorld, _pierceEndWorld, widthPx: 58f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitHorizonRift(bossPos, 1560f, 285f, _pierceDir.ToRotation(), maxAge: 24);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(_pierceStartWorld, pitchShift: -0.32f, volume: 1.0f, isHeavy: true);
            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, RubyFlash, "✦ SHADOW ASSAULT! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(owner, bossPos, -0.36f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(bossPos, _pierceDir, 14.0f, 12f, 12, 2800f));
            }
        }
    }

    private void ExecuteNextCircleBlitzStrike(Player owner, int idx)
    {
        _blitzIdx = idx;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveTarget(owner);
        Vector2 bossPos = tgt != null ? tgt.Center : _targetRefPos;
        _targetRefPos = bossPos;

        Vector2 prevPos = owner.MountedCenter;
        float baseAng = (_pierceDir.ToRotation() + MathHelper.Pi) + idx * (MathHelper.TwoPi / TotalBlitzStrikes);
        float ringRad = tgt != null ? Math.Clamp(MathF.Max(tgt.width, tgt.height) * 0.65f + 165f, 195f, 295f) : 215f;
        Vector2 offset = baseAng.ToRotationVector2() * ringRad;
        Vector2 rawSpot = bossPos + offset;

        // Если нижняя дуга попадает под твёрдый пол — плавно поднимаем её над полом (ZERO застреваний!)
        Vector2 candSpot = FindClearShadowSpot(owner, rawSpot, maxLiftPx: 260f);
        if (Vector2.DistanceSquared(candSpot, bossPos) < 95f * 95f)
            candSpot = FindClearShadowSpot(owner, bossPos + new Vector2(offset.X, -MathF.Abs(offset.Y) - 64f), maxLiftPx: 260f);

        ProjectileWeavePathfinder.TrySafeBlinkTo(owner, candSpot, out Vector2 landed);
        Vector2 toBoss = (bossPos - landed).SafeNormalize(Vector2.UnitX);
        _facing = toBoss.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        _blitzSwingDir = (idx % 2 == 0) ? 1 : -1;
        _blitzAimAng = toBoss.ToRotation();
        _blitzPlaneRot = _blitzAimAng + _blitzSwingDir * (0.48f + (idx % 3) * 0.14f);
        _blitzCurAng = _blitzAimAng - 2.10f * _blitzSwingDir;

        Vector2 slashPiv = Vector2.Lerp(landed, bossPos, 0.45f);
        HelluviaFlagshipFxSystem.EmitShadowCorridor(prevPos, landed, widthPx: 26f, maxAge: 16);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 8, 8f, 20f, 58f, 148f, 0.86f, 20);
        HelluviaFlagshipFxSystem.EmitDissolveSlash(slashPiv, 455f, _blitzAimAng + 1.85f * _blitzSwingDir, _blitzSwingDir, 4.15f, _blitzPlaneRot, 0.40f, 0.96f, maxAge: 15);
        if (idx % 2 == 0)
            HelluviaFlagshipFxSystem.EmitHorizonRift(bossPos, 760f, 165f, _blitzPlaneRot, maxAge: 16);

        if (idx == 0 || idx == 7)
            HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: bossPos);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(landed, pitchShift: -0.18f + idx * 0.05f, volume: 0.90f, isHeavy: idx == 7);
            EffectDrawing.SpawnHelluviaFlagshipBurst(bossPos, 14, 7f, 26f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 18, 16f, 64f, 1.38f, coneAngle: _blitzAimAng, coneSpread: 0.85f);
            if (Projectile.owner == Main.myPlayer && idx % 2 == 1)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(bossPos, toBoss, 7.5f, 12f, 7, 2200f));
        }
    }

    private void BeginGrand3DRift(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _phase = PhaseGrand3DRift;
        _phaseAge = 0;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveTarget(owner);
        _crossCenterWorld = tgt != null ? tgt.Center : _targetRefPos;
        // Верхняя перекладина готического Креста (`†`) — в верхней трети (строго по зелёному эскизу!)
        _crossHubWorld = new Vector2(_crossCenterWorld.X, _crossCenterWorld.Y - 185f);
        _grandRiftAngle = -MathHelper.Pi;

        Vector2 vanishPos = owner.MountedCenter;
        // Точка вырыва тенями — САМЫЙ НИЗ ЭКРАНА ровно под целью!
        EffectDrawing.GetVisibleWorldHalfExtents(out _, out float visHalfH);
        float screenBottomY = _crossCenterWorld.Y + visHalfH * 0.96f;
        _upwardStartWorld = new Vector2(_crossCenterWorld.X, screenBottomY);

        // Игрок уходит в тени; внизу экрана ровно под целью резко сгущаются тени для вырыва вверх!
        bp.HidePlayerInDepth(GrandRiftTicks + 2);
        bp.GrantInvulnerability(GrandRiftTicks + UpwardPierceTicks + CrossFinaleTotalTicks + 24);

        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(vanishPos, 20, 14f, 34f, 78f, 210f, 0.86f, 26);
        HelluviaFlagshipFxSystem.EmitCondensingDenseSmokeIntoPoint(_upwardStartWorld, count: 24, ringRadiusPx: 225f, durationTicks: GrandRiftTicks);

        // ПОЛНОЦЕННЫЙ огромный многоплоскостной 360° 3D-разрез вокруг босса + 3× HorizonRift!
        HelluviaFlagshipFxSystem.EmitHorizonRift(_crossCenterWorld, 1680f, 345f, 0f, maxAge: 28);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_crossCenterWorld, 1340f, 260f, 0.58f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_crossCenterWorld, 1340f, 260f, -0.58f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(_crossCenterWorld + new Vector2(0f, 80f), widthPx: 225f, heightPx: 860f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_crossCenterWorld, Vector2.UnitX, 20f, 44f, 330f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_crossCenterWorld, -Vector2.UnitX, 20f, 44f, 330f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_crossCenterWorld, 26, 16f, 40f, 92f, 255f, 0.86f, 34);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(_crossCenterWorld, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.28f, Volume = 0.98f }, _upwardStartWorld);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_crossCenterWorld, 36, 10f, 34f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossCenterWorld, 48, 20f, 92f, 1.60f);
        }
    }

    private void BeginUpwardCrossPierce(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _phase = PhaseUpwardCrossPierce;
        _phaseAge = 0;
        _pierceTrailCount = 0;
        Projectile.ResetLocalNPCHitImmunity();

        NPC? tgt = ResolveTarget(owner);
        if (tgt != null)
            _crossCenterWorld = tgt.Center;
        _crossHubWorld = new Vector2(_crossCenterWorld.X, _crossCenterWorld.Y - 185f);

        // Вырыв СТРОГО из нижней части экрана ровно под целью (адаптировано под любой зум!) -> пролёт цели насквозь высоко наверх!
        EffectDrawing.GetVisibleWorldHalfExtents(out _, out float visHalfH);
        float screenBottomY = _crossCenterWorld.Y + visHalfH * 0.96f;
        _upwardStartWorld = new Vector2(_crossCenterWorld.X, screenBottomY);
        _upwardEndWorld = FindClearShadowSpot(owner, new Vector2(_crossCenterWorld.X, _crossCenterWorld.Y - 390f), maxLiftPx: 200f);
        _upwardVisualPos = _upwardStartWorld;

        // Включаем slow-motion для плавающего тумана и замедленных parallaxNeedle вдоль траектории взлёта!
        HelluviaFlagshipFxSystem.SetTrajectoryTimeDilation(true);
        HelluviaFlagshipFxSystem.EmitShadowCorridor(_upwardStartWorld, _upwardEndWorld, widthPx: 62f, maxAge: 30);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_crossCenterWorld, 1620f, 260f, MathHelper.PiOver2, maxAge: 38);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_upwardStartWorld, -Vector2.UnitY, 22f, 44f, 310f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_crossCenterWorld, -Vector2.UnitY, 22f, 46f, 330f, maxAge: 24, delayTicks: 2);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_upwardStartWorld, 26, 16f, 42f, 92f, 245f, 0.86f, 32, coneAngle: -MathHelper.PiOver2, coneSpread: 0.65f);
        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_crossCenterWorld, 24, 16f, 38f, 88f, 245f, 0.86f, 32);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(_crossCenterWorld, pitchShift: -0.36f, volume: 1.0f, isHeavy: true);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_upwardStartWorld, 34, 10f, 34f);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_crossCenterWorld, 38, 10f, 36f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_upwardStartWorld, 32, 18f, 82f, 1.50f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.62f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossCenterWorld, 44, 18f, 86f, 1.56f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.72f);
            if (Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, _crossCenterWorld, -0.34f, 0.90f, 0.14f, owner.HeldItem, 0.95f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_crossCenterWorld, -Vector2.UnitY, 14.5f, 12f, 12, 3000f));
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            HelluviaFlagshipFxSystem.DeactivateWhiteStarfield();
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().RevealPlayerFromDepth();
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        if (_phase == PhaseMistEnvelop && _phaseAge == 0)
        {
            _facing = owner.direction >= 0 ? 1 : -1;
            NPC? tgt = ResolveTarget(owner);
            if (tgt == null)
                _targetRefPos = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (owner.MountedCenter + new Vector2(_facing * 320f, 0f));

            bp.LockCameraOnAssaultTarget(_targetRefPos, 10);
            bp.GrantInvulnerability(MistEnvelopTicks + PullToEdgeTicks + EdgePierceTicks + EightBlitzTotalTicks + GrandRiftTicks + UpwardPierceTicks + CrossFinaleTotalTicks + 24);

            HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: owner.MountedCenter);
            HelluviaFlagshipFxSystem.EmitCondensingDenseSmokeIntoPoint(owner.MountedCenter, count: 22, ringRadiusPx: 215f, durationTicks: MistEnvelopTicks);
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 10, 4f, 12f, 78f, 175f, 0.89f, MistEnvelopTicks + 6);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.30f, Volume = 0.96f }, owner.MountedCenter);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 24, 6f, 24f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 32, 14f, 58f, 1.38f);
            }
        }

        // ФИКСАЦИЯ КАМЕРЫ НА ЦЕЛИ В КАЖДОМ ТИКЕ ASSAULT!
        NPC? liveTgt = ResolveTarget(owner);
        Vector2 camFocus = _phase >= PhaseGrand3DRift
            ? _crossCenterWorld + new Vector2(0f, -55f)
            : (liveTgt != null ? liveTgt.Center : _targetRefPos);
        bp.LockCameraOnAssaultTarget(camFocus, 6);

        _phaseAge++;
        Projectile.timeLeft = 16;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        owner.armorEffectDrawShadow = true;
        bp.GrantInvulnerability(10);

        if (_phase == PhaseMistEnvelop)
        {
            owner.velocity *= 0.55f;
            if (!Main.dedServ && _phaseAge % 2 == 1)
                EffectDrawing.SpawnInwardHelluviaNeedles(owner.MountedCenter, 6, 70f, 185f, 1.24f);

            if (_phaseAge >= MistEnvelopTicks)
                BeginPullToNearestEdge(owner, bp);
        }
        else if (_phase == PhasePullToNearestEdge)
        {
            bp.HidePlayerInDepth(3);
            owner.velocity = Vector2.Zero;
            float u = MathHelper.Clamp(_phaseAge / (float)PullToEdgeTicks, 0f, 1f);
            float ease = u * u * (1.8f - 0.8f * u);
            _pullCurWorld = Vector2.Lerp(_pullStartWorld, _exitEdgeWorld, Math.Clamp(ease, 0f, 1f));

            if (!Main.dedServ)
            {
                Vector2 edgeDir = new(_exitSide, 0f);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_pullCurWorld, 4, 14f, 34f, 76f, 185f, 0.86f, 22, coneAngle: edgeDir.ToRotation(), coneSpread: 0.42f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_pullCurWorld, 10, 18f, 68f, 1.40f, coneAngle: edgeDir.ToRotation(), coneSpread: 0.40f);
            }

            if (_phaseAge >= PullToEdgeTicks)
                BeginOppositeEdgePierce(owner, bp);
        }
        else if (_phase == PhaseOppositeEdgePierce)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)EdgePierceTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.7f);
            Vector2 want = Vector2.Lerp(_pierceStartWorld, _pierceEndWorld, ease);
            ShadowGlideTo(owner, want);
            owner.velocity = _pierceDir * 22f;
            owner.ChangeDir(_facing);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _pierceDir.ToRotation() - MathHelper.PiOver2);

            int keep = Math.Min(_pierceTrailCount, PierceTrailCap - 1);
            for (int i = keep; i > 0; i--)
                _pierceTrail[i] = _pierceTrail[i - 1];
            _pierceTrail[0] = owner.MountedCenter;
            _pierceTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                Vector2 back = -_pierceDir;
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter + back * 18f, 4, 14f, 34f, 78f, 205f, 0.85f, 24, coneAngle: back.ToRotation(), coneSpread: 0.58f);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 8, 7f, 26f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 12, 18f, 74f, 1.48f, coneAngle: back.ToRotation(), coneSpread: 0.62f);
            }

            if (_phaseAge >= EdgePierceTicks)
            {
                _phase = PhaseEightCircleBlitz;
                _phaseAge = 0;
                _blitzIdx = -1;
                ExecuteNextCircleBlitzStrike(owner, 0);
            }
        }
        else if (_phase == PhaseEightCircleBlitz)
        {
            owner.velocity *= 0.45f;
            int targetStrikeIdx = Math.Min(TotalBlitzStrikes - 1, (_phaseAge - 1) / SingleBlitzTicks);
            if (targetStrikeIdx > _blitzIdx)
                ExecuteNextCircleBlitzStrike(owner, targetStrikeIdx);

            int localTick = (_phaseAge - 1) % SingleBlitzTicks;
            float stU = MathHelper.Clamp((localTick + 1f) / SingleBlitzTicks, 0f, 1f);
            _blitzCurAng = _blitzAimAng + MathHelper.Lerp(-2.10f, 2.15f, stU) * _blitzSwingDir;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _blitzCurAng - MathHelper.PiOver2);

            if (_phaseAge >= EightBlitzTotalTicks)
                BeginGrand3DRift(owner, bp);
        }
        else if (_phase == PhaseGrand3DRift)
        {
            bp.HidePlayerInDepth(3);
            owner.velocity = Vector2.Zero;
            float u = MathHelper.Clamp(_phaseAge / (float)GrandRiftTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.3f);
            _grandRiftAngle = (-MathHelper.Pi + MathHelper.TwoPi * 1.15f * ease) * _facing;

            if (_phaseAge >= GrandRiftTicks)
            {
                HelluviaFlagshipFxSystem.EmitDissolveSlash(_crossCenterWorld, 860f, _grandRiftAngle, _facing, 6.15f, 0.16f * _facing, 0.34f, 0.98f, maxAge: 20);
                HelluviaFlagshipFxSystem.EmitDissolveSlash(_crossCenterWorld, 780f, -_grandRiftAngle, -_facing, 5.85f, -0.46f * _facing, 0.44f, 0.92f, maxAge: 20);
                BeginUpwardCrossPierce(owner, bp);
            }
        }
        else if (_phase == PhaseUpwardCrossPierce)
        {
            // ВЫРЫВ ТЕНЯМИ ИЗ НИЖНЕЙ ЧАСТИ ЭКРАНА РОВНО ПОД ЦЕЛЬЮ -> ПРОШИВКА НАВЕРХ НАСКВОЗЬ В ВЫСОКИЙ ГОТИЧЕСКИЙ КРЕСТ (`†`)!
            float u = MathHelper.Clamp(_phaseAge / (float)UpwardPierceTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.65f);
            _upwardVisualPos = Vector2.Lerp(_upwardStartWorld, _upwardEndWorld, ease);

            // Пока теневой вырыв идёт сквозь толщу земли снизу экрана — реальный персонаж скрыт в тенях;
            // как только вырыв выходит в чистый воздух -> персонаж проявляется и бесшовно взмывает наверх!
            bool visualInSolid = Collision.SolidCollision(_upwardVisualPos - owner.Size * 0.5f, owner.width, owner.height);
            if (visualInSolid && u < 0.85f)
            {
                bp.HidePlayerInDepth(2);
                owner.velocity = Vector2.Zero;
            }
            else
            {
                bp.RevealPlayerFromDepth();
                ShadowGlideTo(owner, _upwardVisualPos);
                owner.velocity = new Vector2(0f, -22f);
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, -MathHelper.Pi);
            }

            int keep = Math.Min(_pierceTrailCount, PierceTrailCap - 1);
            for (int i = keep; i > 0; i--)
                _pierceTrail[i] = _pierceTrail[i - 1];
            _pierceTrail[0] = _upwardVisualPos;
            _pierceTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float downWingAng = MathHelper.PiOver2 + s * 0.56f;
                    // Оставляем плавающий туман по всей траектории взлёта + замедляющиеся parallaxNeedle!
                    HelluviaFlagshipFxSystem.EmitTrajectoryFloatingSmoke(_upwardVisualPos, downWingAng.ToRotationVector2(), count: 2, startSizePx: 74f, endSizePx: 175f);
                    HelluviaFlagshipFxSystem.EmitTimeDilatedParallaxNeedles(_upwardVisualPos, count: 6, minSpeed: 18f, maxSpeed: 38f, coneAngle: downWingAng, coneSpread: 0.34f);
                }
            }

            if (_phaseAge >= UpwardPierceTicks)
            {
                bp.RevealPlayerFromDepth();
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _upwardEndWorld, out _);
                owner.velocity = Vector2.Zero;

                _phase = PhaseCrossIgnitionAndWhiteStarfield;
                _phaseAge = 0;
                _crossIgnited = false;
            }
        }
        else
        {
            // ФАЗА 6: 0.25с (15т) плавающего тумана и замедленных игл (БЕЗ голого креста!) ->
            // ВСПЫШКА: Готический Крест + s_rays + Белый Звёздный Фон (32т) с ДВУМЯ чёрными BW-вспышками ->
            // резкое ускорение и исчезновение всего тумана/игл + мягкий BLACK+RED + безопасный телепорт >= 700px!
            owner.velocity *= 0.65f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.52f) * _facing);

            if (!_crossIgnited)
            {
                // Первые 0.25с (15 тиков): плавающий туман и замедленные иглы вдоль траектории взлёта!
                if (!Main.dedServ && _phaseAge % 3 == 1)
                    EffectDrawing.SpawnInwardHelluviaNeedles(_crossHubWorld, 6, 95f, 240f, 1.28f);

                if (_phaseAge >= CrossPreIgniteTicks)
                {
                    // Крест появляется ТОЛЬКО в момент вспышки вместе с белым звёздным фоном и s_rays!
                    _crossIgnited = true;
                    Projectile.ResetLocalNPCHitImmunity();
                    HelluviaFlagshipFxSystem.ActivateWhiteStarfield(durationTicks: WhiteStarfieldDurationTicks);

                    // МОЩНЫЙ РЕЗКИЙ ВЫБРОС ТЕНЕЙ ИЗ-ПОД КРЕСТА С РЕЗКИМ ЗАМЕДЛЕНИЕМ (без мыльных овалов и без заливки середины!)
                    HelluviaFlagshipFxSystem.EmitCrossShadowEruption(_crossHubWorld, _crossCenterWorld);
                    HelluviaFlagshipFxSystem.EmitTimeDilatedParallaxNeedles(_crossHubWorld, count: 44, minSpeed: 28f, maxSpeed: 64f, coneAngle: 0f, coneSpread: MathHelper.Pi);

                    if (!Main.dedServ)
                    {
                        EffectDrawing.PlayHelluviaFlagshipSlashSound(_crossHubWorld, pitchShift: -0.40f, volume: 1.0f, isHeavy: true);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.22f, Volume = 0.94f }, _crossHubWorld);
                        EffectDrawing.SpawnHelluviaFlagshipBurst(_crossHubWorld, 52, 10f, 42f);
                        EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossHubWorld, 54, 20f, 94f, 1.62f);
                        if (Projectile.owner == Main.myPlayer)
                        {
                            CombatText.NewText(owner.Hitbox, RubyFlash, "✦ SHADOW ECLIPSE ✦", dramatic: true);
                            WeaponScreenEffectSystem.TriggerFisheye(owner, _crossHubWorld, -0.42f, 0.90f, 0.16f, owner.HeldItem, 0.96f);
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_crossHubWorld, Vector2.UnitY, 16.0f, 12f, 15, 3600f));
                        }
                    }
                }
            }
            else
            {
                int igAge = _phaseAge - CrossPreIgniteTicks;

                // ДВЕ РЕЗКИЕ BW-ВСПЫШКИ ПОСЛЕ ПОЯВЛЕНИЯ БЕЛОГО ФОНА (делают белый фон ЧИСТО-ЧЁРНЫМ ДВАЖДЫ!)
                if (igAge == 5 || igAge == 19)
                {
                    HelluviaFlagshipScenePass.TriggerBwBlackFlash(durationTicks: 6);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 0.92f }, _crossHubWorld);
                        EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossHubWorld, 22, 18f, 76f, 1.46f);
                    }
                }
                else if (!Main.dedServ && igAge % 5 == 0)
                {
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossHubWorld, 10, 16f, 68f, 1.36f);
                }
            }

            // ПОСЛЕ БЕЛОГО ФОНА -> ВСЁ ЗАМЕДЛЕННОЕ РЕЗКО УСКОРЯЕТСЯ И ИСЧЕЗАЕТ + МЯГКИЙ BLACK+RED + ТЕЛЕПОРТ >= 700px!
            if (_phaseAge >= CrossFinaleTotalTicks)
            {
                HelluviaFlagshipFxSystem.DeactivateWhiteStarfield();
                HelluviaFlagshipFxSystem.ReleaseTimeDilationBurst();
                HelluviaFlagshipFxSystem.TriggerBlackRedStrobe(pulseCount: 3, withPixelSort: true, focusWorld: _crossCenterWorld);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_crossHubWorld, 28, 16f, 42f, 92f, 260f, 0.86f, 32);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(_crossHubWorld, Vector2.UnitX, 20f, 44f, 320f, maxAge: 22);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(_crossHubWorld, -Vector2.UnitX, 20f, 44f, 320f, maxAge: 22);

                // Безопасный телепорт минимум на 700px от босса/цели!
                Vector2 fromPos = owner.MountedCenter;
                NPC? finalTgt = ResolveTarget(owner);
                Vector2 threatCenter = finalTgt != null ? finalTgt.Center : _crossCenterWorld;
                Vector2 away = (fromPos - threatCenter).SafeNormalize(new Vector2(-_facing, -0.45f));
                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner,
                    fromPos,
                    minDist: 700f,
                    maxDist: 1080f,
                    preferredDir: away,
                    avoidCenter: threatCenter,
                    minDistFromAvoid: 700f,
                    requireClearPath: false
                );
                if (Vector2.Distance(safeSpot, threatCenter) < 700f)
                    safeSpot = FindClearShadowSpot(owner, threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 745f, maxLiftPx: 280f);

                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(fromPos, 20, 12f, 30f, 76f, 195f, 0.86f, 26);
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landed);
                bp.GrantInvulnerability(20);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 18, 12f, 28f, 78f, 200f, 0.87f, 28);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, Vector2.UnitX, 15f, 30f, 210f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(landed, -Vector2.UnitX, 15f, 30f, 210f, maxAge: 18);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.98f }, landed);
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(_crossHubWorld, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(_crossHubWorld, 42, 9f, 36f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_crossHubWorld, 48, 20f, 88f, 1.58f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 22, 14f, 54f, 1.34f);
                }
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseMistEnvelop)
        {
            float p01 = Math.Clamp(_phaseAge / (float)MistEnvelopTicks, 0f, 1f);
            float sz = MathHelper.Lerp(95f, 195f, p01);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, owner.MountedCenter, sz * 1.18f, sz, time * 1.8f, 0.16f, 0.98f, 14.3f, new Vector2(0f, -1f), transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, owner.MountedCenter, sz * 0.94f, sz * 1.14f, -time * 2.2f, 0.22f, 0.95f, 29.7f, new Vector2(0f, 1f), transformMatrix: transformMatrix);
            return;
        }

        if (_phase == PhasePullToNearestEdge)
        {
            Vector2 dir = new(_exitSide, 0f);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _pullCurWorld, 240f, 128f, dir.ToRotation(), 0.18f, 0.98f, 17.5f, dir, transformMatrix: transformMatrix);
            EffectDrawing.DrawSharpCrossFlare(_pullCurWorld - Main.screenPosition, dir.ToRotation(), 0.16f, 220f, 12f, VoidBlack, PureScarlet, RubyGlint, 0.92f, 0.40f);
            return;
        }

        if (_phase == PhaseOppositeEdgePierce)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)EdgePierceTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.74f) / 0.26f, 0f, 1f));
            float pAng = _pierceDir.ToRotation();

            if (_pierceTrailCount >= 3)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 102f * env, VoidBlack, VoidBlack, DeepCrimson, 0.98f * env, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 50f * env, DeepCrimson, PureScarlet, RubyFlash, 0.98f * env, 0.82f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 18f * env, PureScarlet, RubyFlash, RubyGlint, 0.98f * env, 0.90f, transformMatrix: transformMatrix);
            }

            float pW = 470f;
            float pH = 520f;
            Vector2 shroudCenter = owner.MountedCenter + _pierceDir * (pH * 0.34f);
            EffectDrawing.DrawHelluviaFlagshipPlungePressure(sb, shroudCenter, pW, pH, 1.0f, 0.98f * env, Projectile.identity * 11.1f, rotation: pAng - MathHelper.PiOver2, transformMatrix: transformMatrix);

            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + _pierceDir * 14f, pAng, 0.70f, _facing < 0, Color.White, 2.10f, 0.96f);
            Vector2 tipScr = (owner.MountedCenter + _pierceDir * (14f + 297f * 0.70f)) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(tipScr, pAng, 0.14f, 360f * env, 18f * env, VoidBlack, PureScarlet, RubyGlint, 0.98f * env, 0.48f);
            return;
        }

        if (_phase == PhaseEightCircleBlitz)
        {
            int localTick = (_phaseAge - 1) % SingleBlitzTicks;
            float stU = MathHelper.Clamp((localTick + 1f) / SingleBlitzTicks, 0f, 1f);
            float env = MathF.Min(1f, stU * 4.5f) * (1f - Math.Clamp((stU - 0.65f) / 0.35f, 0f, 1f));
            Vector2 piv = Vector2.Lerp(owner.MountedCenter, _targetRefPos, 0.45f);

            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, owner.MountedCenter, 132f, 118f, time * 2.2f, 0.18f, 0.88f, _blitzIdx * 9.3f, new Vector2(0f, -1f), transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, 465f, _blitzCurAng, _blitzSwingDir, 4.15f, _blitzPlaneRot, 0.40f, env * 0.99f, 1.0f, Projectile.identity * 4.7f + _blitzIdx * 7.3f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + _blitzCurAng.ToRotationVector2() * 18f, _blitzCurAng, 0.64f, _blitzSwingDir < 0, Color.White, 1.95f, 0.95f);
            return;
        }

        if (_phase == PhaseGrand3DRift)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)GrandRiftTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.76f) / 0.24f, 0f, 1f));

            // ПОЛНОЦЕННЫЙ многоплоскостной 360° 3D-разрез вокруг босса!
            EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, _crossCenterWorld, 720f, (720f) * 0.30f, 0.16f * _facing, VoidBlack * (0.84f * env));
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, _crossCenterWorld, 860f, _grandRiftAngle, _facing, 6.18f, 0.16f * _facing, 0.34f, env * 0.99f, 1.0f, Projectile.identity * 5.9f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, _crossCenterWorld, 780f, -_grandRiftAngle + MathHelper.PiOver2, -_facing, 5.90f, -0.46f * _facing, 0.44f, env * 0.94f, 1.0f, Projectile.identity * 12.1f, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, _crossCenterWorld, 710f, _grandRiftAngle + MathHelper.Pi, _facing, 5.60f, 0.56f * _facing, 0.48f, env * 0.90f, 0.96f, Projectile.identity * 18.7f, transformMatrix: transformMatrix);
            EffectDrawing.DrawSharpCrossFlare(_crossCenterWorld - Main.screenPosition, 0.16f * _facing, u * 0.42f, 680f * env, 26f * env, VoidBlack, PureScarlet, RubyGlint, 0.96f * env, 0.62f);

            // Сгущающийся тёмный вихрь у нижнего края экрана ровно под целью!
            float sz = MathHelper.Lerp(195f, 96f, u);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _upwardStartWorld, sz * 1.3f, sz, time * 2.4f, 0.18f, 0.94f, 31.7f, new Vector2(0f, -1f), transformMatrix: transformMatrix);
            return;
        }

        if (_phase == PhaseUpwardCrossPierce)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)UpwardPierceTicks, 0f, 1f);
            float env = MathF.Min(1f, u * 7f) * (1f - Math.Clamp((u - 0.76f) / 0.24f, 0f, 1f));



            if (_pierceTrailCount >= 3)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 108f * env, VoidBlack, VoidBlack, DeepCrimson, 0.98f * env, 0.72f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 54f * env, DeepCrimson, PureScarlet, RubyFlash, 0.98f * env, 0.82f, transformMatrix: transformMatrix);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _pierceTrail[0], _pierceTrail.AsSpan(1, _pierceTrailCount - 1), 18f * env, PureScarlet, RubyFlash, RubyGlint, 0.98f * env, 0.90f, transformMatrix: transformMatrix);
            }

            // Повёрнутый ВВЕРХ V-шейдер пламени и контр-дыма, вырывающийся из нижней части экрана!
            float pW = 470f;
            float pH = 520f;
            Vector2 shroudCenter = _upwardVisualPos + new Vector2(0f, -pH * 0.34f);
            EffectDrawing.DrawHelluviaFlagshipPlungePressure(sb, shroudCenter, pW, pH, 1.0f, 0.98f * env, Projectile.identity * 14.7f, rotation: MathHelper.Pi, transformMatrix: transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _upwardVisualPos, 170f, 145f, -MathHelper.PiOver2, 0.18f, 0.96f, 21.7f, -Vector2.UnitY, transformMatrix: transformMatrix);

            EffectDrawing.DrawHelluviaSwordInWorld(sb, _upwardVisualPos + new Vector2(0f, -14f), -MathHelper.PiOver2, 0.70f, _facing < 0, Color.White, 2.15f, 0.96f);
            Vector2 tipScr = (_upwardVisualPos + new Vector2(0f, -14f - 297f * 0.70f)) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(tipScr, -MathHelper.PiOver2, 0.14f, 360f * env, 18f * env, VoidBlack, PureScarlet, RubyGlint, 0.98f * env, 0.48f);
            return;
        }

        // PhaseCrossIgnitionAndWhiteStarfield:
        // - До вспышки (`!_crossIgnited`): КРЕСТ НЕ РИСУЕТСЯ! Только плавающий туман по траектории взлёта и нарастающая точка напряжения!
        // - В момент вспышки (`_crossIgnited`): Крест, s_rays и Белый Звёздный Фон появляются одновременно!
        {
            Vector2 hubScr = _crossHubWorld - Main.screenPosition;

            if (!_crossIgnited)
            {
                float pre01 = Math.Clamp(_phaseAge / (float)CrossPreIgniteTicks, 0f, 1f);
                // Только лёгкий вертикальный след взлёта и растущая точка напряжения в узле (БЕЗ голого креста!)
                EffectDrawing.DrawSharpCrossFlare(hubScr, 0f, 0.16f, 90f + pre01 * 180f, 4f + pre01 * 6f, VoidBlack, PureScarlet, RubyGlint, 0.72f * pre01, 0.88f);
            }
            else
            {
                float igU = Math.Clamp((_phaseAge - CrossPreIgniteTicks) / (float)WhiteStarfieldDurationTicks, 0f, 1f);
                float pulse = 0.95f + 0.09f * MathF.Sin(time * 22f);
                Vector2 epiScr = Vector2.Lerp(_crossCenterWorld, _crossHubWorld, 0.45f) - Main.screenPosition;

                // Крест убран: чистый мощный взрыв двух встречных слоёв s_rays + тёмный обсидиановый эпицентр
                // поверх резких теней из-под эпицентра и белого звёздного неба с двумя BW-вспышками!
                EffectDrawing.DrawSapphireRays(sb, epiScr, 740f * pulse, time * 2.8f, VoidBlack, PureScarlet, RubyGlint, 0.98f, 1.82f, 0.22f);
                EffectDrawing.DrawSapphireRays(sb, epiScr, 510f * (1.05f - igU * 0.12f), -time * 4.2f + 1.4f, VoidBlack, RubyFlash, Color.White, 0.92f, 1.66f, 0.18f);
                EffectDrawing.DrawSharpCrossFlare(epiScr, 0f, 0.12f, 520f * pulse, 18f * pulse, VoidBlack, PureScarlet, RubyGlint, 0.94f, 0.72f);
            }

            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 6f, -6f), _facing >= 0 ? -2.02f : -1.12f, 0.62f, _facing < 0, Color.White, 1.85f, 0.95f);
        }
        return;
    }
}


/// <summary>
/// НАВЫК 5 — **Dimension Sever (`HelluviaFlagshipSkill5Holdout` · КД 8с · 150 MP · v100_19)**:
/// - **БЕЗ обратного фишая** — чистая кинематографичная оптика (фиксация камеры на цели + зум + мягкий пульсирующий `ScreenFlicker` + ускоряющийся `BLACK+RED` строб)!
/// 1) **Уход за край экрана (`PhaseEdgeMistVanish`, `14`т):** эффект `Mist Shift` из `Shadow Assault` -> уход в край экрана -> белый пространственный фон;
/// 2) **Настоящие движущиеся порезы от края экрана до края экрана + Z-глубина (`PhaseAcceleratingCutWeb`, `60`т):**
///    - Каждый порез (`14` передних + `12` на Z-глубине) **не просто спавнится статичным лазером**, а **физически прорезает весь экран**
///      от точной точки влёта на границе экрана до точной противоположной границы (ускоряясь от `6` тиков до `3` тиков на проход!);
///    - В точке вылета на краю экрана срабатывает мощный **эффект края экрана из `Assault`** (`EmitEdgeShadowRiftBurst`: чёрно-алый 3D shockwave + стена теней + `parallaxNeedle`);
///    - По мере движения пореза через весь экран его **ведёт густой дым (`HelluviaFlagshipDenseSmoke.fx`) и разлёт `parallaxNeedle`** + дымный порез-шейдер **`HelluviaFlagshipDimensionCut.fx`** (чёрная трещина + алая рваная кромка + вылетающая и рассеивающаяся дымка!);
///    - В точке, куда порез врезается/заканчивается на противоположном краю экрана, срабатывает **ответный взрыв края экрана (`EmitEdgeShadowRiftBurst`)**!
/// 3) **Появление меча в центре + резкий зум-ин (`1.38×`) + вспышка меча + отдаление до `90%` (`PhaseSwordNexusAndZoom`, `26`т)**;
/// 4) **Взрыв всех порезов с выбросом теней + исчезновение меча + мощнейший центральный взрыв (`PhaseShatterDetonation`, `28`т)** + безопасный телепорт `>= 700px`!
/// </summary>
public sealed class HelluviaFlagshipSkill5Holdout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    public int FlagshipDrawOrder => 18;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.FinaleOverlay;

    private struct DimensionCutEntry
    {
        public bool Active;
        public bool IsZDepth;
        public Vector2 EntryEdgeWorld;
        public Vector2 ExitEdgeWorld;
        public Vector2 Dir;
        public float Angle;
        public float BandHeightPx;
        public float DepthScale;
        public float Seed;
        public int TravelTicks;
        public int TravelAge;
        public float PrevProgress;
        public float Progress;
        public bool HitExitEdge;
        public bool Shattered;
    }

    private const int PhaseEdgeMistVanish = 0;       // 14 тиков: Mist Shift + уход в ближайший край экрана
    private const int PhaseAcceleratingCutWeb = 1;   // 60 тиков: ускоряющиеся движущиеся дымные порезы от края до края (все сходятся в боссе!)
    private const int PhaseSwordNexusAndZoom = 2;    // 26 тиков: меч в центре -> зум-ин 1.38× -> вспышка меча -> отъезд до 90% (0.90×)!
    private const int PhaseShatterDetonation = 3;    // 28 тиков: исчезновение меча + взрыв всех порезов с тенями + мощнейший взрыв в центре!

    private const int MistTicks = 8;
    private const int EdgeVanishTicks = 14;
    private const int CutWebTicks = 60;
    private const int SwordFlashTick = 12;
    private const int SwordNexusTotalTicks = 26;
    private const int ShatterTotalTicks = 28;
    private const int MaxCuts = 32;

    // 14 передних порезов по ускоряющемуся графику (последний долетает к тику 59)
    private static readonly int[] ForegroundCutSchedule = new int[]
    {
        1, 8, 15, 21, 27, 32, 37, 41, 45, 48, 50, 52, 54, 56
    };

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color DeepCrimson = new(56, 2, 10);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 138, 144);

    private int ItemType => (int)Projectile.ai[0];

    private readonly DimensionCutEntry[] _cuts = new DimensionCutEntry[MaxCuts];
    private int _cutCount;

    private int _phase = PhaseEdgeMistVanish;
    private int _phaseAge;
    private int _globalAge;
    private int _facing = 1;
    private int _targetNpcIdx = -1;
    private Vector2 _nexusWorld;

    private int _exitSide = -1;
    private Vector2 _pullStartWorld;
    private Vector2 _exitEdgeWorld;
    private Vector2 _pullCurWorld;
    private bool _startedEdgePull;

    private int _nextFgCutIdx;
    private bool _didSwordFlash;
    private bool _didShatter;
    private bool _didSafeReturn;

    public bool HasZDepthSlashes
    {
        get
        {
            for (int i = 0; i < _cutCount; i++)
                if (_cuts[i].Active && _cuts[i].IsZDepth)
                    return true;
            return false;
        }
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 5200;

    public override void SetDefaults()
    {
        Projectile.width = 120;
        Projectile.height = 120;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = EdgeVanishTicks + CutWebTicks + SwordNexusTotalTicks + ShatterTotalTicks + 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == PhaseAcceleratingCutWeb)
            return null;
        if (_phase == PhaseShatterDetonation && _phaseAge <= 10)
            return null;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float rad = _phase == PhaseShatterDetonation ? 1350f : 1120f;
        Vector2 near = Vector2.Clamp(_nexusWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _nexusWorld) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == PhaseShatterDetonation)
        {
            modifiers.SourceDamage *= 14.50f;
            modifiers.ArmorPenetration += 200;
            modifiers.SetCrit();
            return;
        }

        modifiers.SourceDamage *= 2.15f;
        modifiers.ArmorPenetration += 170;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(18);
            int pf = _phase == PhaseShatterDetonation ? 14 : 2;
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.65f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
        {
            Vector2 dir = Main.rand.NextVector2Unit();
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, dir, _phase == PhaseShatterDetonation ? 1.40f : 0.92f, isCrit: true);
        }
    }

    public override void OnKill(int timeLeft)
    {
        HelluviaFlagshipFxSystem.DeactivateDimensionDarkSky();
        HelluviaFlagshipScenePass.ClearWhiteFlash();
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().RevealPlayerFromDepth();
    }

    private static bool IsValidTarget(NPC n) =>
        n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
        && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy);

    private NPC? ResolveTarget(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && IsValidTarget(Main.npc[_targetNpcIdx]))
        {
            _nexusWorld = Main.npc[_targetNpcIdx].Center;
            return Main.npc[_targetNpcIdx];
        }

        Rectangle visRect = new(
            (int)Main.screenPosition.X - 420,
            (int)Main.screenPosition.Y - 420,
            Main.screenWidth + 840,
            Main.screenHeight + 840
        );

        NPC? bestBoss = null;
        float bestBossSq = float.MaxValue;
        NPC? bestEnemy = null;
        float bestEnemySq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!IsValidTarget(n) || !visRect.Intersects(n.Hitbox))
                continue;

            float dSq = Vector2.DistanceSquared(owner.MountedCenter, n.Center);
            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || n.realLife >= 0;
            if (isBoss)
            {
                if (dSq < bestBossSq) { bestBossSq = dSq; bestBoss = n; }
            }
            else
            {
                if (dSq < bestEnemySq) { bestEnemySq = dSq; bestEnemy = n; }
            }
        }

        NPC? chosen = bestBoss ?? bestEnemy ?? CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2600f);
        if (chosen != null && IsValidTarget(chosen))
        {
            _targetNpcIdx = chosen.whoAmI;
            _nexusWorld = chosen.Center;
            return chosen;
        }
        return null;
    }

    /// <summary>
    /// Вычисляет точные точки пересечения прямой `(passPt + t * dir)` с границами видимого экрана
    /// (с небольшим запасом под отдаление до 90%!), чтобы порез вылетал ровно из края экрана и врезался ровно в противоположный край!
    /// </summary>
    private void ComputeScreenBorderIntersections(Vector2 passPt, Vector2 dir, out Vector2 entryEdge, out Vector2 exitEdge)
    {
        // Адаптировано под ЛЮБОЙ зум (включая пользовательский зум и отдаление до 90% в финале!)
        EffectDrawing.GetVisibleWorldHalfExtents(out float halfW, out float halfH, marginScale: 0.98f);
        float minX = _nexusWorld.X - halfW;
        float maxX = _nexusWorld.X + halfW;
        float minY = _nexusWorld.Y - halfH;
        float maxY = _nexusWorld.Y + halfH;

        float tMin = -1e6f;
        float tMax = 1e6f;

        if (MathF.Abs(dir.X) > 0.0001f)
        {
            float tx1 = (minX - passPt.X) / dir.X;
            float tx2 = (maxX - passPt.X) / dir.X;
            tMin = MathF.Max(tMin, MathF.Min(tx1, tx2));
            tMax = MathF.Min(tMax, MathF.Max(tx1, tx2));
        }

        if (MathF.Abs(dir.Y) > 0.0001f)
        {
            float ty1 = (minY - passPt.Y) / dir.Y;
            float ty2 = (maxY - passPt.Y) / dir.Y;
            tMin = MathF.Max(tMin, MathF.Min(ty1, ty2));
            tMax = MathF.Min(tMax, MathF.Max(ty1, ty2));
        }

        if (tMax <= tMin)
        {
            float fallback = MathF.Sqrt(halfW * halfW + halfH * halfH);
            entryEdge = passPt - dir * fallback;
            exitEdge = passPt + dir * fallback;
            return;
        }

        entryEdge = passPt + dir * tMin;
        exitEdge = passPt + dir * tMax;
    }

    private void SpawnTravellingScreenCut(int cutOrdinal, bool isZDepth)
    {
        if (_cutCount >= MaxCuts)
            return;

        // Равномерные хищные диагонали, сходящиеся строго через босса/цель!
        float baseAngle = (cutOrdinal * 2.399963f + (isZDepth ? 0.68f : 0.22f)) % MathHelper.TwoPi;
        float angle = baseAngle + Main.rand.NextFloat(-0.14f, 0.14f);
        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float maxOff = isZDepth ? 150f : (cutOrdinal < 5 ? 16f : 38f);
        Vector2 passPt = _nexusWorld + perp * Main.rand.NextFloat(-maxOff, maxOff);

        ComputeScreenBorderIntersections(passPt, dir, out Vector2 entryEdge, out Vector2 exitEdge);

        // Скорость разрезания ускоряется к финалу: с 6 тиков до 3 тиков от края до края!
        int travelTicks = isZDepth
            ? Math.Max(4, 7 - cutOrdinal / 4)
            : Math.Max(3, 6 - cutOrdinal / 4);

        float depthSc = isZDepth ? Main.rand.NextFloat(0.38f, 0.72f) : 1.0f;
        float bandH = isZDepth ? Main.rand.NextFloat(54f, 88f) : Main.rand.NextFloat(98f, 142f);

        _cuts[_cutCount++] = new DimensionCutEntry
        {
            Active = true,
            IsZDepth = isZDepth,
            EntryEdgeWorld = entryEdge,
            ExitEdgeWorld = exitEdge,
            Dir = dir,
            Angle = angle,
            BandHeightPx = bandH,
            DepthScale = depthSc,
            Seed = Main.rand.NextFloat(0f, 100f),
            TravelTicks = travelTicks,
            TravelAge = 0,
            PrevProgress = 0f,
            Progress = 0f,
            HitExitEdge = false,
            Shattered = false
        };

        // ЭФФЕКТ НА КРАЮ ЭКРАНА ОТКУДА ВЫЛЕТАЕТ ПОРЕЗ (точно как на краю экрана в Assault!)
        if (!isZDepth && !Main.dedServ)
        {
            HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(entryEdge, dir, count: 14, scale: 0.78f);
            float pitch = Math.Clamp(-0.24f + cutOrdinal * 0.042f, -0.32f, 0.42f);
            EffectDrawing.PlayHelluviaFlagshipSlashSound(passPt, pitchShift: pitch, volume: 0.88f, isHeavy: cutOrdinal % 3 == 0);
        }
    }

    private void UpdateTravellingCuts()
    {
        for (int i = 0; i < _cutCount; i++)
        {
            if (!_cuts[i].Active || _cuts[i].Progress >= 1f)
                continue;

            _cuts[i].PrevProgress = _cuts[i].Progress;
            _cuts[i].TravelAge++;
            float u = Math.Clamp(_cuts[i].TravelAge / (float)Math.Max(1, _cuts[i].TravelTicks), 0f, 1f);
            // Резкий взрывной срез (как в клипе 01..02с): быстрый разгон и пронос через весь экран!
            float ease = 1f - MathF.Pow(1f - u, 1.85f);
            _cuts[i].Progress = ease;

            // По мере движения переднего пореза от края до края его ВЕДЁТ густой дым и выброс parallaxNeedle!
            if (!_cuts[i].IsZDepth && !Main.dedServ)
            {
                Vector2 prevPos = Vector2.Lerp(_cuts[i].EntryEdgeWorld, _cuts[i].ExitEdgeWorld, _cuts[i].PrevProgress);
                Vector2 curPos = Vector2.Lerp(_cuts[i].EntryEdgeWorld, _cuts[i].ExitEdgeWorld, _cuts[i].Progress);
                Vector2 midPos = (prevPos + curPos) * 0.5f;
                Vector2 backDir = -_cuts[i].Dir;
                float backAng = backDir.ToRotation();

                // Густая вылетающая и рассеивающаяся дымка прямо за движущимся остриём пореза!
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(curPos, 3, 12f, 30f, 70f, 185f, 0.86f, 22, coneAngle: backAng, coneSpread: 0.62f);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(midPos, 2, 10f, 24f, 64f, 165f, 0.86f, 20, coneAngle: backAng, coneSpread: 0.72f);

                // Шквал parallaxNeedle, вылетающий из-под режущей кромки по мере прохода через экран!
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(curPos, 8, 16f, 62f, 1.38f, coneAngle: backAng, coneSpread: 0.68f);
                EffectDrawing.SpawnHelluviaFlagshipBurst(midPos, 4, 6f, 18f);
            }

            // ЭФФЕКТ ТАМ, ГДЕ ПОРЕЗ ВРЕЗАЕТСЯ / ЗАКАНЧИВАЕТСЯ НА ПРОТИВОПОЛОЖНОМ КРАЮ ЭКРАНА!
            if (_cuts[i].Progress >= 0.995f && !_cuts[i].HitExitEdge)
            {
                _cuts[i].Progress = 1f;
                _cuts[i].HitExitEdge = true;

                if (!_cuts[i].IsZDepth && !Main.dedServ)
                {
                    HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(_cuts[i].ExitEdgeWorld, -_cuts[i].Dir, count: 12, scale: 0.72f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_cuts[i].ExitEdgeWorld, _cuts[i].Dir, 5.5f, 12f, 5, 2800f));
                }
            }
        }
    }

    private void TriggerAllCutsShatterAndCentralBlast(Player owner, HelluviaSovereignBladePlayer bp)
    {
        _didShatter = true;
        Projectile.ResetLocalNPCHitImmunity();

        for (int i = 0; i < _cutCount; i++)
        {
            if (!_cuts[i].Active) continue;
            _cuts[i].Progress = 1f;
            _cuts[i].Shattered = true;

            if (!Main.dedServ)
            {
                Vector2 dir = _cuts[i].Dir;
                Vector2 perp = new(-dir.Y, dir.X);
                int shadowPts = _cuts[i].IsZDepth ? 1 : 3;
                for (int k = 0; k < shadowPts; k++)
                {
                    float frac = shadowPts == 1 ? 0.5f : MathHelper.Lerp(0.18f, 0.82f, k / (float)(shadowPts - 1));
                    Vector2 pt = Vector2.Lerp(_cuts[i].EntryEdgeWorld, _cuts[i].ExitEdgeWorld, frac);
                    int side = ((i + k) % 2 == 0) ? 1 : -1;
                    float outAng = (perp * side).ToRotation();
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(pt, _cuts[i].IsZDepth ? 2 : 3, 14f, 34f, 74f, 205f, 0.86f, 26, coneAngle: outAng, coneSpread: 0.48f);
                }
            }
        }

        // МОЩНЕЙШИЙ ЦЕНТРАЛЬНЫЙ ВЗРЫВ (БЕЗ обратного фишая!) + БЫСТРЫЙ BLACK+RED СТРОБ + ОТДАЛЕНИЕ КАМЕРЫ ДО 90%!
        HelluviaFlagshipScenePass.RequestCameraZoom(0.90f, lerpSpeed: 0.34f, holdTicks: 14);
        HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 3, withPixelSort: true, focusWorld: _nexusWorld, onTicksOverride: 3, offTicksOverride: 2);

        HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_nexusWorld, 34, 18f, 46f, 96f, 285f, 0.86f, 34);
        HelluviaFlagshipFxSystem.EmitCrimsonAbyssPillar(_nexusWorld + new Vector2(0f, 120f), widthPx: 265f, heightPx: 1080f, maxAge: 28);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_nexusWorld, 1880f, 340f, 0f, maxAge: 28);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_nexusWorld, 1680f, 290f, 0.62f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitHorizonRift(_nexusWorld, 1680f, 290f, -0.62f, maxAge: 26);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_nexusWorld, Vector2.UnitX, 24f, 52f, 390f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_nexusWorld, -Vector2.UnitX, 24f, 52f, 390f, maxAge: 24);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_nexusWorld, -Vector2.UnitY, 22f, 48f, 350f, maxAge: 24, delayTicks: 1);
        HelluviaFlagshipFxSystem.EmitDarkShockwave(_nexusWorld, Vector2.UnitY, 22f, 48f, 350f, maxAge: 24, delayTicks: 1);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHelluviaFlagshipSlashSound(_nexusWorld, pitchShift: -0.42f, volume: 1.0f, isHeavy: true);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.24f, Volume = 1.0f }, _nexusWorld);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, _nexusWorld);
            EffectDrawing.SpawnHelluviaFlagshipBurst(_nexusWorld, 56, 12f, 44f);
            EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_nexusWorld, 54, 22f, 108f, 1.72f);

            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, RubyFlash, "✦ DIMENSION SEVER! ✦", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_nexusWorld, Main.rand.NextVector2Unit(), 18.0f, 12f, 16, 3800f));
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            HelluviaFlagshipFxSystem.DeactivateDimensionDarkSky();
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().RevealPlayerFromDepth();
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        if (_globalAge == 0)
        {
            _facing = owner.direction >= 0 ? 1 : -1;
            NPC? tgt = ResolveTarget(owner);
            if (tgt == null)
                _nexusWorld = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (owner.MountedCenter + new Vector2(_facing * 320f, 0f));

            bp.LockCameraOnAssaultTarget(_nexusWorld, 12);
            bp.GrantInvulnerability(EdgeVanishTicks + CutWebTicks + SwordNexusTotalTicks + ShatterTotalTicks + 28);

            HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: owner.MountedCenter);
            HelluviaFlagshipFxSystem.EmitCondensingDenseSmokeIntoPoint(owner.MountedCenter, count: 22, ringRadiusPx: 215f, durationTicks: MistTicks);
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 10, 4f, 12f, 76f, 170f, 0.89f, MistTicks + 6);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.32f, Volume = 0.96f }, owner.MountedCenter);
                EffectDrawing.SpawnHelluviaFlagshipBurst(owner.MountedCenter, 22, 6f, 22f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 28, 14f, 56f, 1.38f);
            }
        }

        _globalAge++;
        _phaseAge++;
        Projectile.timeLeft = 18;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        bp.GrantInvulnerability(10);

        if (_phase < PhaseShatterDetonation || _phaseAge < 18)
        {
            if (_phase <= PhaseAcceleratingCutWeb)
                ResolveTarget(owner);
            bp.LockCameraOnAssaultTarget(_nexusWorld, 6);
        }

        // Обновляем движение всех активных режущих порезов (дым + parallaxNeedle + взрыв на выходном краю экрана!)
        UpdateTravellingCuts();

        // Мягкий пульсирующий оптический flicker всю сцену (ОБРАТНЫЙ ФИШАЙ ПОЛНОСТЬЮ УБРАН!)
        if (!Main.dedServ && Projectile.owner == Main.myPlayer)
        {
            float sceneProgress = Math.Clamp(_globalAge / (float)(EdgeVanishTicks + CutWebTicks + SwordNexusTotalTicks + ShatterTotalTicks), 0f, 1f);
            float flickerInt = MathHelper.Lerp(0.30f, 0.48f, sceneProgress);
            float flickerHz = MathHelper.Lerp(8.5f, 14.0f, sceneProgress);
            ScreenPostProcessSystem.RequestScreenFlicker(
                intensity: flickerInt,
                frequencyHz: flickerHz,
                exposureBoost: 0.14f,
                vignetteBias: 0.28f,
                tint: new Color(255, 224, 232)
            );
        }

        if (_phase == PhaseEdgeMistVanish)
        {
            if (_phaseAge <= MistTicks)
            {
                owner.velocity *= 0.55f;
                if (!Main.dedServ && _phaseAge % 2 == 1)
                    EffectDrawing.SpawnInwardHelluviaNeedles(owner.MountedCenter, 6, 70f, 185f, 1.24f);
            }
            else
            {
                if (!_startedEdgePull)
                {
                    _startedEdgePull = true;
                    _pullStartWorld = owner.MountedCenter;
                    _exitSide = _pullStartWorld.X <= _nexusWorld.X ? -1 : 1;
                    EffectDrawing.GetVisibleWorldHalfExtents(out float visHalfW, out _);
                    float edgeX = _nexusWorld.X + _exitSide * (visHalfW + 24f);
                    _exitEdgeWorld = new Vector2(edgeX, _pullStartWorld.Y);
                    _pullCurWorld = _pullStartWorld;

                    bp.HidePlayerInDepth(CutWebTicks + SwordNexusTotalTicks + ShatterTotalTicks + 12);
                    Vector2 edgeDir = new(_exitSide, 0f);
                    HelluviaFlagshipFxSystem.EmitShadowCorridor(_pullStartWorld, _exitEdgeWorld, widthPx: 54f, maxAge: 20);
                    HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(_exitEdgeWorld, -edgeDir, count: 16);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.34f, Volume = 0.98f }, _pullStartWorld);
                }

                bp.HidePlayerInDepth(4);
                owner.velocity = Vector2.Zero;
                float u = Math.Clamp((_phaseAge - MistTicks) / (float)(EdgeVanishTicks - MistTicks), 0f, 1f);
                _pullCurWorld = Vector2.Lerp(_pullStartWorld, _exitEdgeWorld, u * u * (1.8f - 0.8f * u));
                if (!Main.dedServ)
                {
                    Vector2 edgeDir = new(_exitSide, 0f);
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(_pullCurWorld, 3, 14f, 32f, 72f, 175f, 0.86f, 20, coneAngle: edgeDir.ToRotation(), coneSpread: 0.42f);
                }
            }

            if (_phaseAge >= EdgeVanishTicks)
            {
                _phase = PhaseAcceleratingCutWeb;
                _phaseAge = 0;
                _nextFgCutIdx = 0;
                HelluviaFlagshipFxSystem.ActivateDimensionDarkSky(durationTicks: CutWebTicks + SwordNexusTotalTicks + 22, opacity: 0.80f);
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: _nexusWorld, onTicksOverride: 3, offTicksOverride: 3);
            }
        }
        else if (_phase == PhaseAcceleratingCutWeb)
        {
            bp.HidePlayerInDepth(4);
            owner.velocity = Vector2.Zero;

            while (_nextFgCutIdx < ForegroundCutSchedule.Length && _phaseAge >= ForegroundCutSchedule[_nextFgCutIdx])
            {
                SpawnTravellingScreenCut(_nextFgCutIdx, isZDepth: false);
                // Параллельно запускаем порезы на Z-глубине позади босса!
                if (_nextFgCutIdx < 12)
                    SpawnTravellingScreenCut(_nextFgCutIdx + 31, isZDepth: true);
                _nextFgCutIdx++;
            }

            if (_phaseAge % 7 == 1)
                Projectile.ResetLocalNPCHitImmunity();

            // Периодические BLACK + RED стробы, ускоряющиеся ближе к финалу!
            if (_phaseAge == 18)
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: false, focusWorld: _nexusWorld, onTicksOverride: 3, offTicksOverride: 3);
            else if (_phaseAge == 36)
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: _nexusWorld, onTicksOverride: 3, offTicksOverride: 3);
            else if (_phaseAge == 50)
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: _nexusWorld, onTicksOverride: 2, offTicksOverride: 2);

            if (_phaseAge >= CutWebTicks)
            {
                _phase = PhaseSwordNexusAndZoom;
                _phaseAge = 0;
                _didSwordFlash = false;
                HelluviaFlagshipScenePass.RequestCameraZoom(1.38f, lerpSpeed: 0.36f, holdTicks: SwordFlashTick + 2);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.22f, Volume = 0.96f }, _nexusWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.12f, Volume = 0.96f }, _nexusWorld);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(_nexusWorld, 24, 8f, 28f);
                    EffectDrawing.SpawnInwardHelluviaNeedles(_nexusWorld, 18, 110f, 290f, 1.42f);
                }
            }
        }
        else if (_phase == PhaseSwordNexusAndZoom)
        {
            bp.HidePlayerInDepth(4);
            owner.velocity = Vector2.Zero;

            if (_phaseAge < SwordFlashTick)
            {
                HelluviaFlagshipScenePass.RequestCameraZoom(1.38f, lerpSpeed: 0.36f, holdTicks: 4);
                if (!Main.dedServ && _phaseAge % 2 == 1)
                    EffectDrawing.SpawnInwardHelluviaNeedles(_nexusWorld, 6, 95f, 240f, 1.28f);
            }
            else if (!_didSwordFlash)
            {
                _didSwordFlash = true;
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: _nexusWorld, onTicksOverride: 2, offTicksOverride: 2);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.18f, Volume = 1.0f }, _nexusWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.98f }, _nexusWorld);
                    EffectDrawing.SpawnHelluviaFlagshipBurst(_nexusWorld, 24, 8f, 26f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_nexusWorld, 26, 18f, 76f, 1.48f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_nexusWorld, Vector2.UnitY, 9.5f, 12f, 8, 2600f));
                }
            }
            else
            {
                HelluviaFlagshipScenePass.RequestCameraZoom(0.90f, lerpSpeed: 0.30f, holdTicks: 6);

                // ПЕРЕД САМИМ ВЗРЫВОМ: мощные частые БЕЛЫЕ вспышки + сгущающиеся ослепительные s_rays!
                if (_phaseAge == 16 || _phaseAge == 20 || _phaseAge == 23 || _phaseAge == 25)
                {
                    float wfPeak = _phaseAge >= 23 ? 0.92f : 0.72f;
                    HelluviaFlagshipScenePass.TriggerWhiteFlashPulse(ticks: 2, peakOpacity: wfPeak);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = Math.Clamp(-0.10f + (_phaseAge - 16) * 0.06f, -0.2f, 0.55f), Volume = 0.92f }, _nexusWorld);
                        EffectDrawing.SpawnHelluviaFlagshipNeedleWave(_nexusWorld, 16, 18f, 76f, 1.48f);
                    }
                }
            }

            if (_phaseAge >= SwordNexusTotalTicks)
            {
                _phase = PhaseShatterDetonation;
                _phaseAge = 0;
                _didShatter = false;
                _didSafeReturn = false;
                TriggerAllCutsShatterAndCentralBlast(owner, bp);
            }
        }
        else
        {
            if (_phaseAge <= 14)
                HelluviaFlagshipScenePass.RequestCameraZoom(0.90f, lerpSpeed: 0.26f, holdTicks: 3);

            if (!_didSafeReturn)
            {
                bp.HidePlayerInDepth(3);
                owner.velocity = Vector2.Zero;

                if (_phaseAge >= 16)
                {
                    _didSafeReturn = true;
                    HelluviaFlagshipFxSystem.DeactivateDimensionDarkSky();
                    bp.RevealPlayerFromDepth();

                    Vector2 away = new(-_exitSide, -0.35f);
                    Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                        owner,
                        _nexusWorld,
                        minDist: 700f,
                        maxDist: 1080f,
                        preferredDir: away,
                        avoidCenter: _nexusWorld,
                        minDistFromAvoid: 700f,
                        requireClearPath: false
                    );
                    ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landed);
                    bp.GrantInvulnerability(20);
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(landed, 16, 10f, 24f, 74f, 185f, 0.87f, 24);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.96f }, landed);
                        EffectDrawing.SpawnHelluviaFlagshipNeedleWave(landed, 20, 14f, 52f, 1.32f);
                    }
                }
            }
            else
            {
                owner.velocity *= 0.78f;
            }

            if (_phaseAge >= ShatterTotalTicks)
            {
                HelluviaFlagshipFxSystem.DeactivateDimensionDarkSky();
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public void DrawZDepthSlashesBehindBoss(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        float shatter01 = _phase == PhaseShatterDetonation ? Math.Clamp(_phaseAge / (float)ShatterTotalTicks, 0f, 1f) : 0f;
        float flashBoost = (_phase == PhaseSwordNexusAndZoom && _didSwordFlash) ? 0.85f : 0f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < _cutCount; i++)
        {
            ref readonly DimensionCutEntry c = ref _cuts[i];
            if (!c.Active || !c.IsZDepth || c.Progress <= 0.01f) continue;

            Vector2 zExtStart = c.EntryEdgeWorld - c.Dir * 180f;
            Vector2 zExtEnd = c.ExitEdgeWorld + c.Dir * 180f;
            EffectDrawing.DrawDimensionCutLine(
                sb, zExtStart, zExtEnd,
                bandHeightPx: c.BandHeightPx,
                progress01: c.Progress,
                opacity: 0.78f,
                depthScale01: c.DepthScale,
                shatter01: shatter01,
                flashBoost01: flashBoost,
                seed: c.Seed,
                transformMatrix: view
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseEdgeMistVanish)
        {
            if (!_startedEdgePull)
            {
                float p01 = Math.Clamp(_phaseAge / (float)MistTicks, 0f, 1f);
                float sz = MathHelper.Lerp(95f, 195f, p01);
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, owner.MountedCenter, sz * 1.18f, sz, time * 1.8f, 0.16f, 0.98f, 14.3f, new Vector2(0f, -1f), transformMatrix: transformMatrix);
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, owner.MountedCenter, sz * 0.94f, sz * 1.14f, -time * 2.2f, 0.22f, 0.95f, 29.7f, new Vector2(0f, 1f), transformMatrix: transformMatrix);
            }
            else
            {
                Vector2 dir = new(_exitSide, 0f);
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _pullCurWorld, 240f, 128f, dir.ToRotation(), 0.18f, 0.98f, 17.5f, dir, transformMatrix: transformMatrix);
                EffectDrawing.DrawSharpCrossFlare(_pullCurWorld - Main.screenPosition, dir.ToRotation(), 0.16f, 220f, 12f, VoidBlack, PureScarlet, RubyGlint, 0.92f, 0.40f);
            }
            return;
        }

        // 1. Все передние дымные пространственные порезы (`HelluviaFlagshipDimensionCut.fx`) + режущая голова в движении!
        float shatter01 = _phase == PhaseShatterDetonation ? Math.Clamp(_phaseAge / (float)ShatterTotalTicks, 0f, 1f) : 0f;
        float flashBoost = (_phase == PhaseSwordNexusAndZoom && _didSwordFlash)
            ? MathF.Pow(1f - Math.Clamp((_phaseAge - SwordFlashTick) / 10f, 0f, 1f), 1.4f)
            : 0f;

        for (int i = 0; i < _cutCount; i++)
        {
            ref readonly DimensionCutEntry c = ref _cuts[i];
            if (!c.Active || c.IsZDepth || c.Progress <= 0.01f) continue;

            float headBoost = c.Progress < 0.99f ? 0.55f : 0f;
            Vector2 fgExtStart = c.EntryEdgeWorld - c.Dir * 180f;
            Vector2 fgExtEnd = c.ExitEdgeWorld + c.Dir * 180f;
            EffectDrawing.DrawDimensionCutLine(
                sb, fgExtStart, fgExtEnd,
                bandHeightPx: c.BandHeightPx,
                progress01: c.Progress,
                opacity: 0.98f,
                depthScale01: 1.0f,
                shatter01: shatter01,
                flashBoost01: Math.Clamp(flashBoost + headBoost, 0f, 1.0f),
                seed: c.Seed,
                transformMatrix: transformMatrix
            );

            // Пока порез летит от края до края — на самом его острие бушует густое облако дыма и режущая вспышка!
            if (c.Progress < 0.995f)
            {
                Vector2 headPos = Vector2.Lerp(c.EntryEdgeWorld, c.ExitEdgeWorld, c.Progress);
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, headPos - c.Dir * 36f, 220f, 118f, c.Angle, 0.16f, 0.96f, c.Seed + 5.1f, -c.Dir, transformMatrix: transformMatrix);
                EffectDrawing.DrawSharpCrossFlare(headPos - Main.screenPosition, c.Angle, 0.12f, 340f, 16f, VoidBlack, PureScarlet, RubyGlint, 0.98f, 0.32f);
            }
        }

        // 2. Фаза 2: Меч появляется в центре с БОЛЬШОЙ АЛОЙ CrossFlare -> вспышка -> перед взрывом мощное белое мигание + s_rays!
        if (_phase == PhaseSwordNexusAndZoom)
        {
            float appear01 = Math.Clamp(_phaseAge / 5f, 0f, 1f);
            float manifestFlare = MathF.Pow(1f - Math.Clamp(_phaseAge / 11f, 0f, 1f), 1.25f);
            float preDetBuild = _phaseAge >= 14 ? Math.Clamp((_phaseAge - 14f) / 11f, 0f, 1f) : 0f;
            Vector2 nexusScr = _nexusWorld - Main.screenPosition;
            float swordScale = MathHelper.Lerp(0.42f, 0.76f, appear01) + flashBoost * 0.14f;

            EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, _nexusWorld, 210f * appear01, 210f * appear01, time * 2.2f, 0.20f, 0.86f * appear01, 7.9f, new Vector2(0f, -1f), transformMatrix: transformMatrix);

            // 1) Большая алая CrossFlare сразу в момент появления меча в центре!
            if (manifestFlare > 0.04f)
            {
                float cLen = MathHelper.Lerp(420f, 1180f, MathF.Sin(Math.Clamp(_phaseAge / 10f, 0f, 1f) * MathHelper.Pi * 0.75f));
                EffectDrawing.DrawSharpCrossFlare(nexusScr, 0f, 0.12f, cLen, 28f * manifestFlare + 6f, VoidBlack, PureScarlet, RubyFlash, 0.98f * manifestFlare, 0.82f);
                EffectDrawing.DrawSharpCrossFlare(nexusScr, MathHelper.PiOver4, 0.14f, cLen * 0.56f, 16f * manifestFlare + 4f, VoidBlack, RubyFlash, RubyGlint, 0.84f * manifestFlare, 0.88f);
            }

            // 2) Вспышка меча + мощно нарастающие белые/алые s_rays перед самим взрывом!
            if (_didSwordFlash)
            {
                float raySurge = MathF.Max(flashBoost, preDetBuild * 1.15f);
                float rayRad = 520f + 460f * preDetBuild;
                EffectDrawing.DrawSapphireRays(sb, nexusScr, rayRad, time * (4.2f + preDetBuild * 5.0f), VoidBlack, PureScarlet, Color.White, 0.98f * MathF.Max(0.55f, raySurge), 1.82f, 0.22f);
                EffectDrawing.DrawSapphireRays(sb, nexusScr, rayRad * 0.74f, -time * (5.8f + preDetBuild * 6.5f) + 1.1f, PureScarlet, Color.White, Color.White, 0.95f * MathF.Max(0.40f, preDetBuild), 1.70f, 0.26f);
                EffectDrawing.DrawSharpCrossFlare(nexusScr, 0f, 0.12f, 960f * MathF.Max(0.45f, raySurge), 30f * MathF.Max(0.45f, raySurge), VoidBlack, PureScarlet, Color.White, 0.98f, 0.82f);
            }

            Vector2 hiltPos = _nexusWorld + new Vector2(0f, -145f * swordScale);
            EffectDrawing.DrawHelluviaSwordInWorld(
                sb, hiltPos,
                bladeWorldAngle: MathHelper.PiOver2,
                scale: swordScale,
                flipHorizontal: false,
                lightColor: Color.Lerp(Color.White, RubyGlint, MathF.Max(flashBoost, preDetBuild) * 0.55f),
                glowBoost: 1.95f + MathF.Max(flashBoost, preDetBuild) * 2.40f,
                shadowAlpha: 0.96f
            );
            return;
        }

        // 3. Фаза 3: Меч исчез — в центре бушует колоссальный взрыв (s_rays + CrossFlare + обсидиановый вихрь)!
        if (_phase == PhaseShatterDetonation)
        {
            float u = Math.Clamp(_phaseAge / (float)ShatterTotalTicks, 0f, 1f);
            float env = MathF.Pow(1f - u, 1.55f);
            if (env > 0.02f)
            {
                Vector2 nexusScr = _nexusWorld - Main.screenPosition;
                float expand = 0.52f + 0.64f * (1f - MathF.Pow(1f - u, 2.4f));

                EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, _nexusWorld, 620f * expand, 620f * expand, time * 5.2f, EffectDrawing.Surface(VoidBlack, 0.82f * env));
                EffectDrawing.DrawSapphireRays(sb, nexusScr, 920f * expand, time * 3.2f, VoidBlack, PureScarlet, RubyGlint, 0.98f * env, 1.86f, 0.24f);
                EffectDrawing.DrawSapphireRays(sb, nexusScr, 640f * expand, -time * 4.6f + 1.2f, VoidBlack, RubyFlash, Color.White, 0.94f * env, 1.68f, 0.18f);
                EffectDrawing.DrawSharpCrossFlare(nexusScr, 0f, u * 0.45f, 1180f * expand, 34f * env, VoidBlack, PureScarlet, Color.White, 0.98f * env, 0.86f);
            }
        }
    }
}


/// <summary>
/// ПОВТОРНОЕ НАЖАТИЕ НАВЫКА 2 — **Eclipse Lattice (`HelluviaFlagshipSkill2RecastHoldout` · v100_20)**:
/// 1) **Волна 1 (`PhaseVerticalCuts`, `26`т):** `9` равномерных вертикальных дымных порезов по всей ширине экрана
///    (строго как на схеме — чередуя сверху-вниз и снизу-вверх!) через `HelluviaFlagshipDimensionCut.fx`,
///    с выбросом густого тумана и `shockwave` по верхнему и нижнему краям экрана (`EmitEdgeShadowRiftBurst`),
///    густым дымом и `parallaxNeedle` по мере движения каждого пореза!
/// 2) **Волна 2 (`PhaseHorizontalCuts`, `22`т):** `6` равномерных горизонтальных дымных порезов по всей высоте экрана
///    (чередуя слева-направо и справа-налево!), с выбросом тумана по левому и правому краям экрана!
/// 3) **Волна 3 (`PhaseLatticeShatter`, `20`т):** одновременный взрыв всей решётки из `15` порезов в густые тени
///    + резкий `BLACK + RED` строб + `20%` экранный резонанс!
/// </summary>
public sealed class HelluviaFlagshipSkill2RecastHoldout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    public int FlagshipDrawOrder => 17;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.FinaleOverlay;

    private struct LatticeCutEntry
    {
        public bool Active;
        public bool IsHorizontal;
        public Vector2 EntryWorld;
        public Vector2 ExitWorld;
        public Vector2 Dir;
        public float Angle;
        public float BandHeightPx;
        public float Seed;
        public int TravelTicks;
        public int TravelAge;
        public float PrevProgress;
        public float Progress;
        public bool HitExitEdge;
    }

    private const int PhaseVerticalCuts = 0;
    private const int PhaseHorizontalCuts = 1;
    private const int PhaseLatticeShatter = 2;

    private const int VerticalCutCount = 9;
    private const int HorizontalCutCount = 6;
    private const int TotalCutCap = VerticalCutCount + HorizontalCutCount;
    private const int VerticalPhaseTicks = 26;
    private const int HorizontalPhaseTicks = 22;
    private const int ShatterPhaseTicks = 20;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 138, 144);

    private int ItemType => (int)Projectile.ai[0];

    private readonly LatticeCutEntry[] _cuts = new LatticeCutEntry[TotalCutCap];
    private int _cutCount;
    private int _phase = PhaseVerticalCuts;
    private int _phaseAge;
    private int _spawnedVertical;
    private int _spawnedHorizontal;
    private int _facing = 1;
    private Vector2 _screenOriginSnapshot;
    private float _screenW;
    private float _screenH;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 5200;

    public override void SetDefaults()
    {
        Projectile.width = 120;
        Projectile.height = 120;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = VerticalPhaseTicks + HorizontalPhaseTicks + ShatterPhaseTicks + 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == PhaseVerticalCuts && (_phaseAge == 4 || _phaseAge == 14))
            return null;
        if (_phase == PhaseHorizontalCuts && (_phaseAge == 4 || _phaseAge == 13))
            return null;
        if (_phase == PhaseLatticeShatter && _phaseAge <= 8)
            return null;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle latticeRect = new(
            (int)_screenOriginSnapshot.X - 60,
            (int)_screenOriginSnapshot.Y - 60,
            (int)_screenW + 120,
            (int)_screenH + 120
        );
        return latticeRect.Intersects(targetHitbox);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase switch
        {
            PhaseVerticalCuts => 3.45f,
            PhaseHorizontalCuts => 3.85f,
            _ => 7.60f
        };
        modifiers.ArmorPenetration += 165;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(14);
            int pf = _phase == PhaseLatticeShatter ? 8 : 3;
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: pf, durationTicks: 8 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
        {
            Vector2 dir = _phase == PhaseHorizontalCuts ? Vector2.UnitX : Vector2.UnitY;
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, dir, _phase == PhaseLatticeShatter ? 1.35f : 0.96f, isCrit: true);
        }
    }

    private void SpawnVerticalCut(int idx)
    {
        if (_cutCount >= TotalCutCap)
            return;

        // 9 равномерных вертикальных разрезов по РЕАЛЬНОМУ видимому экрану (адаптировано под любой зум!)
        float fracX = (idx + 0.5f) / VerticalCutCount;
        float x = _screenOriginSnapshot.X + fracX * _screenW;
        bool topToBottom = (idx % 2 == 0);
        Vector2 entry = new(x, topToBottom ? (_screenOriginSnapshot.Y + 14f) : (_screenOriginSnapshot.Y + _screenH - 14f));
        Vector2 exit = new(x, topToBottom ? (_screenOriginSnapshot.Y + _screenH - 14f) : (_screenOriginSnapshot.Y + 14f));
        Vector2 dir = topToBottom ? Vector2.UnitY : -Vector2.UnitY;

        _cuts[_cutCount++] = new LatticeCutEntry
        {
            Active = true,
            IsHorizontal = false,
            EntryWorld = entry,
            ExitWorld = exit,
            Dir = dir,
            Angle = dir.ToRotation(),
            BandHeightPx = Main.rand.NextFloat(94f, 126f),
            Seed = Main.rand.NextFloat(0f, 100f),
            TravelTicks = 5,
            TravelAge = 0,
            PrevProgress = 0f,
            Progress = 0f,
            HitExitEdge = false
        };

        if (!Main.dedServ)
        {
            HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(entry, dir, count: 10, scale: 0.78f);
            EffectDrawing.PlayHelluviaFlagshipSlashSound((entry + exit) * 0.5f, pitchShift: -0.22f + idx * 0.045f, volume: 0.84f, isHeavy: idx == 0 || idx == VerticalCutCount - 1);
        }
    }

    private void SpawnHorizontalCut(int idx)
    {
        if (_cutCount >= TotalCutCap)
            return;

        // 6 равномерных горизонтальных разрезов по РЕАЛЬНОЙ видимой высоте экрана (адаптировано под любой зум!)
        float fracY = (idx + 0.5f) / HorizontalCutCount;
        float y = _screenOriginSnapshot.Y + fracY * _screenH;
        bool leftToRight = (idx % 2 == 0);
        Vector2 entry = new(leftToRight ? (_screenOriginSnapshot.X + 14f) : (_screenOriginSnapshot.X + _screenW - 14f), y);
        Vector2 exit = new(leftToRight ? (_screenOriginSnapshot.X + _screenW - 14f) : (_screenOriginSnapshot.X + 14f), y);
        Vector2 dir = leftToRight ? Vector2.UnitX : -Vector2.UnitX;

        _cuts[_cutCount++] = new LatticeCutEntry
        {
            Active = true,
            IsHorizontal = true,
            EntryWorld = entry,
            ExitWorld = exit,
            Dir = dir,
            Angle = dir.ToRotation(),
            BandHeightPx = Main.rand.NextFloat(102f, 134f),
            Seed = Main.rand.NextFloat(0f, 100f),
            TravelTicks = 5,
            TravelAge = 0,
            PrevProgress = 0f,
            Progress = 0f,
            HitExitEdge = false
        };

        if (!Main.dedServ)
        {
            HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(entry, dir, count: 10, scale: 0.78f);
            EffectDrawing.PlayHelluviaFlagshipSlashSound((entry + exit) * 0.5f, pitchShift: -0.14f + idx * 0.055f, volume: 0.88f, isHeavy: idx == 0 || idx == HorizontalCutCount - 1);
        }
    }

    private void UpdateTravellingLatticeCuts()
    {
        for (int i = 0; i < _cutCount; i++)
        {
            if (!_cuts[i].Active || _cuts[i].Progress >= 1f)
                continue;

            _cuts[i].PrevProgress = _cuts[i].Progress;
            _cuts[i].TravelAge++;
            float u = Math.Clamp(_cuts[i].TravelAge / (float)Math.Max(1, _cuts[i].TravelTicks), 0f, 1f);
            _cuts[i].Progress = 1f - MathF.Pow(1f - u, 1.85f);

            if (!Main.dedServ)
            {
                Vector2 curPos = Vector2.Lerp(_cuts[i].EntryWorld, _cuts[i].ExitWorld, _cuts[i].Progress);
                Vector2 back = -_cuts[i].Dir;
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(curPos, 2, 10f, 24f, 62f, 155f, 0.86f, 18, coneAngle: back.ToRotation(), coneSpread: 0.65f);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(curPos, 5, 14f, 52f, 1.30f, coneAngle: back.ToRotation(), coneSpread: 0.68f);
            }

            if (_cuts[i].Progress >= 0.995f && !_cuts[i].HitExitEdge)
            {
                _cuts[i].Progress = 1f;
                _cuts[i].HitExitEdge = true;
                if (!Main.dedServ)
                    HelluviaFlagshipFxSystem.EmitEdgeShadowRiftBurst(_cuts[i].ExitWorld, -_cuts[i].Dir, count: 10, scale: 0.76f);
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<HelluviaSovereignBladePlayer>();

        if (_phase == PhaseVerticalCuts && _phaseAge == 0)
        {
            _facing = owner.direction >= 0 ? 1 : -1;
            EffectDrawing.GetVisibleWorldBounds(out _screenOriginSnapshot, out _screenW, out _screenH, marginScale: 1.0f);
            _screenW = MathF.Max(640f, _screenW);
            _screenH = MathF.Max(480f, _screenH);

            bp.GrantInvulnerability(24);
            HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: owner.MountedCenter);
            if (!Main.dedServ)
            {
                if (Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, RubyFlash, "✦ ECLIPSE LATTICE! ✦", dramatic: true);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 1.0f }, owner.MountedCenter);
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 14;

        // Во время первых 16 тиков игрок эффектно держит занесённый клинок, затем может свободно маневрировать!
        if (_phase == PhaseVerticalCuts && _phaseAge <= 16)
        {
            owner.heldProj = Projectile.whoAmI;
            owner.itemTime = 2;
            owner.itemAnimation = 2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-2.15f) * _facing - MathHelper.PiOver2);
        }

        UpdateTravellingLatticeCuts();

        if (_phase == PhaseVerticalCuts)
        {
            // Спавним 9 вертикальных порезов веером (каждые 2 тика!)
            if (_spawnedVertical < VerticalCutCount && _phaseAge >= 1 + _spawnedVertical * 2)
            {
                SpawnVerticalCut(_spawnedVertical);
                _spawnedVertical++;
            }

            if (_phaseAge == 4 || _phaseAge == 14)
                Projectile.ResetLocalNPCHitImmunity();

            if (_phaseAge >= VerticalPhaseTicks)
            {
                _phase = PhaseHorizontalCuts;
                _phaseAge = 0;
                _spawnedHorizontal = 0;
                Projectile.ResetLocalNPCHitImmunity();
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: _screenOriginSnapshot + new Vector2(_screenW * 0.5f, _screenH * 0.5f));
            }
        }
        else if (_phase == PhaseHorizontalCuts)
        {
            // Спавним 6 горизонтальных порезов веером (каждые 2 тика!)
            if (_spawnedHorizontal < HorizontalCutCount && _phaseAge >= 1 + _spawnedHorizontal * 2)
            {
                SpawnHorizontalCut(_spawnedHorizontal);
                _spawnedHorizontal++;
            }

            if (_phaseAge == 4 || _phaseAge == 13)
                Projectile.ResetLocalNPCHitImmunity();

            if (_phaseAge >= HorizontalPhaseTicks)
            {
                _phase = PhaseLatticeShatter;
                _phaseAge = 0;
                Projectile.ResetLocalNPCHitImmunity();

                Vector2 midScr = _screenOriginSnapshot + new Vector2(_screenW * 0.5f, _screenH * 0.5f);
                HelluviaFlagshipScenePass.TriggerImpactFrame(ticks: 2);
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 2, withPixelSort: true, focusWorld: midScr);

                for (int i = 0; i < _cutCount; i++)
                {
                    if (!_cuts[i].Active) continue;
                    _cuts[i].Progress = 1f;
                    if (!Main.dedServ)
                    {
                        Vector2 perp = new(-_cuts[i].Dir.Y, _cuts[i].Dir.X);
                        for (int k = 0; k < 2; k++)
                        {
                            Vector2 pt = Vector2.Lerp(_cuts[i].EntryWorld, _cuts[i].ExitWorld, k == 0 ? 0.30f : 0.70f);
                            int side = ((i + k) % 2 == 0) ? 1 : -1;
                            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(pt, 2, 12f, 28f, 66f, 185f, 0.86f, 22, coneAngle: (perp * side).ToRotation(), coneSpread: 0.52f);
                        }
                    }
                }

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHelluviaFlagshipSlashSound(midScr, pitchShift: -0.38f, volume: 1.0f, isHeavy: true);
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.22f, Volume = 0.94f }, midScr);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(midScr, 42, 20f, 94f, 1.60f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(midScr, Vector2.UnitY, 13.5f, 12f, 12, 3400f));
                }
            }
        }
        else
        {
            if (_phaseAge >= ShatterPhaseTicks)
                Projectile.Kill();
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float shatter01 = _phase == PhaseLatticeShatter ? Math.Clamp(_phaseAge / (float)ShatterPhaseTicks, 0f, 1f) : 0f;

        for (int i = 0; i < _cutCount; i++)
        {
            ref readonly LatticeCutEntry c = ref _cuts[i];
            if (!c.Active || c.Progress <= 0.01f) continue;

            float headBoost = c.Progress < 0.99f ? 0.55f : (_phase == PhaseLatticeShatter ? 0.70f : 0.15f);
            EffectDrawing.DrawDimensionCutLine(
                sb, c.EntryWorld - c.Dir * 90f, c.ExitWorld + c.Dir * 90f,
                bandHeightPx: c.BandHeightPx,
                progress01: c.Progress,
                opacity: 0.98f,
                depthScale01: 1.0f,
                shatter01: shatter01,
                flashBoost01: headBoost,
                seed: c.Seed,
                transformMatrix: transformMatrix
            );

            if (c.Progress < 0.995f)
            {
                Vector2 headPos = Vector2.Lerp(c.EntryWorld, c.ExitWorld, c.Progress);
                EffectDrawing.DrawHelluviaFlagshipDenseSmoke(sb, headPos - c.Dir * 32f, 195f, 108f, c.Angle, 0.16f, 0.94f, c.Seed + 4.3f, -c.Dir, transformMatrix: transformMatrix);
                EffectDrawing.DrawSharpCrossFlare(headPos - Main.screenPosition, c.Angle, 0.12f, 300f, 14f, VoidBlack, PureScarlet, RubyGlint, 0.96f, 0.34f);
            }
        }

        if (_phase == PhaseVerticalCuts && _phaseAge <= 16)
        {
            EffectDrawing.DrawHelluviaSwordInWorld(sb, owner.MountedCenter + new Vector2(_facing * 6f, -12f), _facing >= 0 ? -2.15f : -0.99f, 0.64f, _facing < 0, Color.White, 1.95f, 0.95f);
        }
    }
}

/// <summary>
/// ПОВТОРНОЕ НАЖАТИЕ НАВЫКА 3 — **Abyssal Alchemy Beam (`HelluviaFlagshipSkill3BeamHoldout` · макс. 2.0с · v100_21)**:
/// - **Свободное управление на WASD (полёт на `W`, спуск на `S`, манёвры `A`/`D`)** на всём протяжении каста;
/// - **Широкий, мощный, детализированный чёрно-багровый лазер (`2400×440px`)** с мощным багровым свечением по бокам,
///   **огромной усиленной `CrossFlare` в начале** (у алхимических кругов), и **бегущими чёрными 2.5D кругами** чуть дальше вдоль луча!
/// - Длится максимум **`2.00с` (`120` тиков)**; в любой момент отменяется **Пробелом (`Keys.Space`)**, **ЛКМ** или **любым скиллом**;
/// - **При окончании / отмене:** мгновенно освобождает игрока и через `HelluviaFlagshipFxSystem.EmitBeamCollapseThread`
///   **резко схлопывается в тонкую нить**, которая затем **постепенно обрывается и уменьшается до полного исчезновения**
///   вместе с остаточными маленькими пучками и полосками!
/// </summary>
public sealed class HelluviaFlagshipSkill3BeamHoldout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    public int FlagshipDrawOrder => 16;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;

    private const int StartupChargeTicks = 11;
    private const int BeamFireDurationTicks = 120; // Максимум 2.00 секунды (120 тиков)!
    private const float BeamLengthPx = 2400f;
    private const float BeamFullWidthPx = 440f;    // Шире и мощнее (278 -> 440px)!

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 168, 174);

    private int ItemType => (int)Projectile.ai[0];

    private int _age;
    private int _fireAge;
    private bool _didCutoff;
    private float _beamAngle;
    private int _facing = 1;
    private bool _spaceWasDownOnSpawn;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 5400;

    public override void SetDefaults()
    {
        Projectile.width = 120;
        Projectile.height = 120;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.timeLeft = StartupChargeTicks + BeamFireDurationTicks + 16;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() =>
        (!_didCutoff && _age >= StartupChargeTicks) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _beamAngle.ToRotationVector2();
        Vector2 origin = owner.MountedCenter + dir * 72f;
        Vector2 end = origin + dir * BeamLengthPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), origin, end, 265f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.10f;
        modifiers.ArmorPenetration += 180;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(8);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 1, durationTicks: 8 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, _beamAngle.ToRotationVector2(), 0.85f, isCrit: true);
    }

    /// <summary>
    /// Мгновенно завершает холд-аут (без задержки для отмены через Пробел/ЛКМ/Скилл!) и передаёт луч
    /// в `HelluviaFlagshipFxSystem.EmitBeamCollapseThread`, где он резко схлопывается в тонкую нить,
    /// которая постепенно обрывается и уменьшается до полного исчезновения + остаточные пучки!
    /// </summary>
    public void RequestImmediateCutoff()
    {
        if (_didCutoff)
            return;
        _didCutoff = true;

        Player owner = Main.player[Projectile.owner];
        if (owner.active && !Main.dedServ && _age >= StartupChargeTicks)
        {
            Vector2 dir = _beamAngle.ToRotationVector2();
            Vector2 muzzle = owner.MountedCenter + dir * 82f;
            HelluviaFlagshipFxSystem.EmitBeamCollapseThread(muzzle, _beamAngle, BeamLengthPx, BeamFullWidthPx);
            HelluviaFlagshipFxSystem.EmitAbyssBeamResidualAftermath(muzzle, _beamAngle, BeamLengthPx, BeamFullWidthPx);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.28f, Volume = 0.86f }, muzzle);
        }

        Projectile.Kill();
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            RequestImmediateCutoff();
            return;
        }

        if (_age == 0)
        {
            _beamAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_beamAngle) >= 0f ? 1 : -1;
            _spaceWasDownOnSpawn = Main.keyState.IsKeyDown(Keys.Space);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.28f, Volume = 0.98f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.20f, Volume = 0.92f }, owner.MountedCenter);
                if (Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, RubyGlint, "✦ ABYSSAL ALCHEMY BEAM! ✦", dramatic: true);
            }
        }

        _age++;
        Projectile.timeLeft = 10;

        // ПРОВЕРКА ОТМЕНЫ ЛАЗЕРА: ТОЛЬКО Пробел (`Keys.Space` — не конфликтует с полётом на W!) или ЛКМ!
        if (Projectile.owner == Main.myPlayer)
        {
            bool spaceDown = Main.keyState.IsKeyDown(Keys.Space);
            if (!spaceDown)
                _spaceWasDownOnSpawn = false;
            bool spaceCancel = spaceDown && !_spaceWasDownOnSpawn;
            bool lmbCancel = _age >= 8 && Main.mouseLeft && !owner.mouseInterface && !Main.playerInventory && !Main.inFancyUI;
            if (spaceCancel || lmbCancel)
            {
                RequestImmediateCutoff();
                return;
            }
        }

        // СВОБОДНОЕ УПРАВЛЕНИЕ НА WASD (ПОЛЁТ НА W, СПУСК НА S, МАНЁВРЫ A/D!)
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        float moveX = (owner.controlRight ? 1f : 0f) - (owner.controlLeft ? 1f : 0f);
        float moveY = (owner.controlDown ? 1f : 0f) - (owner.controlUp ? 1f : 0f);
        if (moveX != 0f || moveY != 0f)
        {
            Vector2 moveDir = new Vector2(moveX, moveY).SafeNormalize(Vector2.Zero);
            Vector2 wantVel = moveDir * 12.2f;
            owner.velocity = Vector2.Lerp(owner.velocity, wantVel, 0.24f);
        }
        else
        {
            owner.velocity *= 0.86f;
        }

        // Плавная доводка угла луча за курсором
        if (Projectile.owner == Main.myPlayer)
        {
            float wantAng = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_beamAngle.ToRotationVector2()).ToRotation();
            float diff = MathHelper.WrapAngle(wantAng - _beamAngle);
            float maxTurn = _age < StartupChargeTicks ? 0.16f : 0.068f;
            _beamAngle = MathHelper.WrapAngle(_beamAngle + Math.Clamp(diff, -maxTurn, maxTurn));
        }

        _facing = MathF.Cos(_beamAngle) >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _beamAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _beamAngle - MathHelper.PiOver2 + 0.16f * _facing);

        Vector2 dir = _beamAngle.ToRotationVector2();
        Vector2 muzzle = owner.MountedCenter + dir * 82f;

        if (_age < StartupChargeTicks)
        {
            if (!Main.dedServ && _age % 2 == 1)
                EffectDrawing.SpawnInwardHelluviaNeedles(muzzle + dir * 32f, 6, 95f, 225f, 1.32f);
        }
        else
        {
            if (_fireAge == 0)
            {
                HelluviaFlagshipScenePass.TriggerBlackRedStrobe(pulseCount: 1, withPixelSort: true, focusWorld: muzzle);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(muzzle + dir * 165f, dir, speed: 54f, startRad: 92f, endRad: 340f, maxAge: 24, drag: 0.978f);
                HelluviaFlagshipFxSystem.EmitDarkShockwave(muzzle, -dir, speed: 18f, startRad: 44f, endRad: 245f, maxAge: 18);
                HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(muzzle, 20, 14f, 38f, 88f, 240f, 0.86f, 28, coneAngle: (-dir).ToRotation(), coneSpread: 0.96f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.26f, Volume = 1.0f }, muzzle);
                    SoundEngine.PlaySound(SoundID.DD2_EtherianPortalDryadTouch with { Pitch = -0.45f, Volume = 0.95f }, muzzle);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(muzzle, 34, 18f, 84f, 1.54f, coneAngle: _beamAngle, coneSpread: 0.55f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(muzzle, -dir, 12.0f, 12f, 12, 2400f));
                }
            }

            _fireAge++;

            if (!Main.dedServ)
            {
                // Мощное освещение мира вдоль всего луча (подсвечивает окружение по бокам лазера!)
                for (int k = 0; k < 8; k++)
                {
                    Vector2 lPt = muzzle + dir * (k * 220f);
                    Lighting.AddLight(lPt, new Vector3(1.65f, 0.14f, 0.24f));
                }

                if (_fireAge % 28 == 0)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.32f, Volume = 0.68f }, muzzle);

                if (_fireAge % 4 == 0)
                {
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(muzzle + dir * 24f, 2, 11f, 28f, 68f, 175f, 0.86f, 20, coneAngle: (-dir).ToRotation(), coneSpread: 0.90f);
                    EffectDrawing.SpawnHelluviaFlagshipNeedleWave(muzzle + dir * 60f, 4, 24f, 78f, 1.34f, coneAngle: _beamAngle, coneSpread: 0.24f);
                }

                // БЕГУЩИЕ ЧЁРНЫЕ КРУГИ ЧУТКА ДАЛЬШЕ ВДОЛЬ ЛАЗЕРА (стартуют за алхимическими кругами на +260px и летят вдоль всего луча!)
                if (_fireAge % 5 == 0)
                {
                    HelluviaFlagshipFxSystem.EmitDarkShockwave(
                        muzzle + dir * 260f, dir,
                        speed: 56f, startRad: 86f, endRad: 325f,
                        maxAge: 26, delayTicks: 0, drag: 0.980f
                    );
                }

                if (Projectile.owner == Main.myPlayer && _fireAge % 6 == 0)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(muzzle, Main.rand.NextVector2Unit(), 3.2f, 10f, 4, 1800f));
            }

            if (_fireAge >= BeamFireDurationTicks)
                RequestImmediateCutoff();
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 dir = _beamAngle.ToRotationVector2();
        float charge01 = Math.Clamp(_age / (float)StartupChargeTicks, 0f, 1f);

        // 1. Персонаж выдвигает меч прямо вперёд
        float extendPx = MathHelper.Lerp(8f, 26f, charge01);
        Vector2 handPos = owner.MountedCenter + dir * extendPx;
        EffectDrawing.DrawHelluviaSwordInWorld(
            sb, handPos, _beamAngle,
            scale: 0.66f,
            flipHorizontal: _facing < 0,
            lightColor: Color.White,
            glowBoost: 2.0f + charge01 * 1.15f,
            shadowAlpha: 0.96f
        );

        // 2. ТРИ ВСТРЕЧНО-ВРАЩАЮЩИХСЯ 2.5D АЛХИМИЧЕСКИХ КРУГА вдоль меча
        float cExpand = 1f - MathF.Pow(1f - charge01, 2.4f);
        if (cExpand > 0.04f)
        {
            float pulse = 0.96f + 0.05f * MathF.Sin(time * 18f);
            Vector2 c1 = owner.MountedCenter + dir * 56f;
            Vector2 c2 = owner.MountedCenter + dir * 138f;
            Vector2 c3 = owner.MountedCenter + dir * 224f;

            EffectDrawing.DrawHelluviaFlagshipAlchemyCircle(sb, c1, 82f * cExpand * pulse, 230f * cExpand * pulse, _beamAngle, +1f, 0.96f, 2.1f, transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipAlchemyCircle(sb, c2, 114f * cExpand * pulse, 335f * cExpand * pulse, _beamAngle, -1f, 0.98f, 7.7f, transformMatrix);
            EffectDrawing.DrawHelluviaFlagshipAlchemyCircle(sb, c3, 68f * cExpand * pulse, 195f * cExpand * pulse, _beamAngle, +1f, 0.94f, 14.3f, transformMatrix);
        }

        // 3. ОГРОМНЫЙ ШИРОКИЙ ЧЁРНО-БАГРОВЫЙ ЛАЗЕР + МОЩНОЕ БОКОВОЕ СВЕЧЕНИЕ + ГИГАНТСКАЯ CROSSFLARE В НАЧАЛЕ!
        Vector2 beamOrigin = owner.MountedCenter + dir * 82f;
        if (_age >= StartupChargeTicks)
        {
            float igniteRamp = Math.Clamp(_fireAge / 4f, 0.30f, 1f);
            EffectDrawing.DrawHelluviaFlagshipAbyssBeam(
                sb, beamOrigin, _beamAngle,
                lengthPx: BeamLengthPx,
                widthPx: BeamFullWidthPx,
                widthScale01: igniteRamp,
                opacity: 0.99f,
                seed: Projectile.identity * 5.3f,
                transformMatrix: transformMatrix
            );

            // Усиленная, увеличенная гигантская CrossFlare прямо в начале лазера (точно по зелёной линии у алхимических кругов!)
            Vector2 flareScr = (beamOrigin + dir * 14f) - Main.screenPosition;
            float fPulse = 0.92f + 0.14f * MathF.Sin(time * 26f);
            float fLen = 860f * igniteRamp * fPulse;
            EffectDrawing.DrawSharpCrossFlare(flareScr, _beamAngle + MathHelper.PiOver2, 0.10f, fLen, 34f * igniteRamp, VoidBlack, PureScarlet, Color.White, 0.99f, 0.56f);
            EffectDrawing.DrawSharpCrossFlare(flareScr, _beamAngle + MathHelper.PiOver4, 0.12f, fLen * 0.58f, 18f * igniteRamp, VoidBlack, RubyFlash, RubyGlint, 0.92f, 0.88f);
        }
        else
        {
            Vector2 muzScr = (beamOrigin + dir * 14f) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(muzScr, _beamAngle + MathHelper.PiOver2, 0.14f, 180f + charge01 * 420f, 8f + charge01 * 18f, VoidBlack, PureScarlet, RubyGlint, 0.94f * charge01, 0.72f);
        }
    }
}

/// <summary>
/// ФИРМЕННЫЙ ДЭШ-ПРОКРУТ ФЛАГМАНСКОГО КЛИНКА (`HelluviaFlagshipDashSpinHoldout` · v100_21):
/// При дэше с `Helluvia Sovereign Blade` персонаж делает стремительный рывок, оставляя за собой
/// **густой ало-чёрный дым** (`HelluviaFlagshipDenseSmoke`) и выполняя резкую **прокрут-атаку на 360°** (`435px`)!
/// </summary>
public sealed class HelluviaFlagshipDashSpinHoldout : ModProjectile, IHelluviaFlagshipDeferredVisual
{
    public override string Texture => HelluviaSovereignBlade.AssetPath;

    public int FlagshipDrawOrder => 13;
    public HelluviaSceneEffectLayer SceneLayer => HelluviaSceneEffectLayer.ActiveProjectiles;

    private const int DashSpinDurationTicks = 14;
    private const float DashSpinRadiusPx = 435f;

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);

    private int DashDir => Projectile.ai[0] >= 0f ? 1 : -1;
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private float _spinAngle;
    private Vector2 _dashVec = Vector2.UnitX;
    private bool _emittedDissolve;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;

    public override void SetDefaults()
    {
        Projectile.width = 92;
        Projectile.height = 92;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DashSpinDurationTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_age >= 1 && _age <= DashSpinDurationTicks - 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 piv = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - piv;
        float ry = DashSpinRadiusPx * 0.44f;
        return (d.X * d.X) / (DashSpinRadiusPx * DashSpinRadiusPx) + (d.Y * d.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.75f;
        modifiers.ArmorPenetration += 110;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<HelluviaSovereignBladePlayer>().TriggerHitFlash(10);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 2, durationTicks: 7 * 60, weaponPotency: 1.35f, sourceClass: DamageClass.Melee);
            HelluviaFlagshipFxSystem.ApplyScreenWide20PercentEcho(owner, target, damageDone);
        }
        if (!Main.dedServ)
            HelluviaFlagshipFxSystem.EmitHitImpact(target.Center, new Vector2(DashDir, 0f), 0.96f, hit.Crit);
    }

    public override void OnKill(int timeLeft)
    {
        if (!_emittedDissolve && !Main.dedServ)
        {
            _emittedDissolve = true;
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
                HelluviaFlagshipFxSystem.EmitDissolveSlash(owner.MountedCenter, DashSpinRadiusPx, _spinAngle, DashDir, 5.95f, 0.14f * DashDir, 0.34f, 0.95f, maxAge: 14);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _dashVec = Projectile.velocity.SafeNormalize(new Vector2(DashDir, 0f));
            Vector2 back = -_dashVec;
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(owner.MountedCenter, 14, 10f, 26f, 72f, 185f, 0.87f, 28, coneAngle: back.ToRotation(), coneSpread: 0.82f);
            HelluviaFlagshipFxSystem.EmitDarkShockwave(owner.MountedCenter, back, speed: 15f, startRad: 26f, endRad: 165f, maxAge: 16);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayHelluviaFlagshipSlashSound(owner.MountedCenter, pitchShift: 0.04f, volume: 0.94f, isHeavy: false);
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(owner.MountedCenter, 22, 16f, 62f, 1.32f, coneAngle: back.ToRotation(), coneSpread: 0.88f);
            }
        }

        _age++;
        float u = MathHelper.Clamp(_age / (float)DashSpinDurationTicks, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - u, 2.35f);

        owner.ChangeDir(DashDir);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.armorEffectDrawShadow = true;

        // Полный 360° прокрут вокруг игрока на рывке!
        _spinAngle = (-MathHelper.Pi + MathHelper.TwoPi * 1.12f * ease) * DashDir;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _spinAngle - MathHelper.PiOver2 + 0.22f * DashDir);

        // Густой непрерывный шлейф чёрно-алого дыма строго против вектора рывка (включая вертикальный/диагональный VectorOfPerdition)!
        if (!Main.dedServ)
        {
            Vector2 back = -_dashVec;
            HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                owner.MountedCenter + back * 14f, 3,
                5f, 15f, 62f, 155f, 0.88f, 26,
                coneAngle: back.ToRotation(), coneSpread: 0.72f
            );
            if (_age % 2 == 0)
            {
                Vector2 rimPt = owner.MountedCenter + new Vector2(MathF.Cos(_spinAngle) * (DashSpinRadiusPx * 0.82f), MathF.Sin(_spinAngle) * (DashSpinRadiusPx * 0.32f));
                EffectDrawing.SpawnHelluviaFlagshipNeedleWave(rimPt, 5, 13f, 44f, 1.20f, coneAngle: back.ToRotation(), coneSpread: 0.85f);
            }
        }

        if (_age >= DashSpinDurationTicks)
            Projectile.Kill();

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;
        if (HelluviaFlagshipScenePass.ShouldDeferProjectile(this))
            return false;
        DrawVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawFlagshipScenePass(SpriteBatch sb, Matrix targetTransform) =>
        DrawVisual(sb, targetTransform);

    private void DrawVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        if (Main.dedServ || _age == 0)
            return;

        Player owner = Main.player[Projectile.owner];
        float u = MathHelper.Clamp(_age / (float)DashSpinDurationTicks, 0f, 1f);
        float env = MathF.Min(1f, u * 6.5f) * (1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f));
        if (env <= 0.02f)
            return;

        Vector2 piv = owner.MountedCenter;
        EffectDrawing.DrawHelluvia25DRingOrSwirl(sb, EffectDrawing.SoftVortexSwirl, piv, DashSpinRadiusPx * 0.82f, DashSpinRadiusPx * 0.28f, 0.14f * DashDir, EffectDrawing.Surface(VoidBlack, 0.76f * env));
        EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, DashSpinRadiusPx, _spinAngle, DashDir, 6.00f, 0.14f * DashDir, 0.34f, env * 0.98f, 0.96f, Projectile.identity * 8.1f, transformMatrix: transformMatrix);
        EffectDrawing.DrawHelluviaFlagshipSlash3D(sb, piv, DashSpinRadiusPx * 0.80f, _spinAngle + MathHelper.Pi, -DashDir, 5.25f, -0.14f * DashDir, 0.38f, env * 0.84f, 0.90f, Projectile.identity * 14.3f, transformMatrix: transformMatrix);

        Vector2 handP = piv + new Vector2(MathF.Cos(_spinAngle) * 22f, MathF.Sin(_spinAngle) * 8f);
        EffectDrawing.DrawHelluviaSwordInWorld(sb, handP, _spinAngle, 0.60f, DashDir < 0, Color.White, 1.80f, 0.94f);
    }
}

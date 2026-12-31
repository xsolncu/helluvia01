#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ЛКМ — **6-шаговый 3D-танец Парных Кос в стиле Mycelium Crescent ×2 (`CalamityScytheDualSpinHoldout` v95_2)**:
/// - Шаг 0: Горизонтальный 2.5D-срез + Вертикальный сверху-вниз одновременно;
/// - Шаг 1: Одновременный диагональный крест X (+42° и -42°);
/// - Шаг 2: Обратный горизонтальный 2.5D + Восходящий вертикальный апперкот;
/// - Шаг 3: Контр-вращающиеся 3D-гироскопы 360° (+33° и -33°);
/// - Шаг 4: Двойной вертикально-диагональный вихрь 360° спереди и сзади;
/// - Шаг 5 (Финишер): 360° ТРЁХПЛОСКОСТНАЯ KILL-AURA МЯСОРЕЗКА (3 пересекающиеся 3D-плоскости, 2 хита)!
/// - Дальность ровно в 2× больше Mycelium Crescent (`365px` на шагах 0–4, `425px` на шаге 5);
/// - Обе косы рисуются ПОВЕРХ шлейфа по своим 3D-орбитам — больше никогда не исчезают во время атаки!
/// </summary>
public sealed class CalamityScytheDualSpinHoldout : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);
    private bool IsFinale => ComboStep == 5;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;

    // Одновременные углы и 3D-плоскости двух кос (как у MyceliumCrescentDanceHoldout!)
    private float _angleA;
    private float _angleB;
    private int _dirA = 1;
    private int _dirB = -1;
    private float _scaleYA = 0.36f;
    private float _scaleYB = 0.94f;
    private float _planeRotA;
    private float _planeRotB;
    private float _arcLenA = 3.65f;
    private float _arcLenB = 3.45f;
    private bool _emittedDissolve;

    // Ровно ~2× от радиуса Mycelium Crescent (178px / 207px -> 365px / 425px!)
    private float AuraRadiusPx => IsFinale ? 490f : 420f; // +15% радиуса!

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 6;
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.92f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 auraCenter = owner.MountedCenter + _aimDir * (IsFinale ? 14f : 42f);
        float radius = AuraRadiusPx;
        Vector2 nearest = Vector2.Clamp(auraCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, auraCenter) <= radius * radius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            5 => 1.05f, // 2 быстрых хита в 360° финишере => 2.10x суммарно!
            3 or 4 => 1.24f,
            _ => 1.12f
        };
        modifiers.ArmorPenetration += 86;
        if (IsFinale)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<CalamityTwinScythesPlayer>().TriggerHitFlash(10);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: IsFinale ? 2 : 1, durationTicks: 6 * 60, weaponPotency: 1.18f, sourceClass: DamageClass.Melee);
        }
        if (!Main.dedServ)
            CalamityScythesFxSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(_aimDir), IsFinale ? 1.05f : 0.78f, hit.Crit);
    }

    private void EmitFastDissolveTrails(Player owner)
    {
        if (_emittedDissolve || Main.dedServ)
            return;
        _emittedDissolve = true;
        Vector2 pivot = owner.MountedCenter;
        CalamityScythesFxSystem.EmitDissolveSlash(pivot, AuraRadiusPx, _angleA, _dirA, _arcLenA, _planeRotA, _scaleYA, 0.90f, maxAge: 12);
        CalamityScythesFxSystem.EmitDissolveSlash(pivot, AuraRadiusPx * 0.94f, _angleB, _dirB, _arcLenB, _planeRotB, _scaleYB, 0.86f, maxAge: 13);
        if (IsFinale)
            CalamityScythesFxSystem.EmitDissolveSlash(pivot, AuraRadiusPx * 0.90f, _angleA + MathHelper.PiOver2, _facing, 4.6f, _aimAngle - 0.72f, 0.44f, 0.86f, maxAge: 14);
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
            Projectile.localNPCHitCooldown = IsFinale ? 6 : -1;

            if (!Main.dedServ)
            {
                float pitch = -0.14f + ComboStep * 0.06f;
                EffectDrawing.PlayCalamityScytheSlashSound(owner.MountedCenter, pitchShift: pitch, volume: 0.88f, isHeavy: IsFinale);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter, IsFinale ? 6 : 3, 9f, 20f, 52f, 134f, 0.86f, 20);
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter, IsFinale ? 22 : 12, 14f, IsFinale ? 62f : 46f, IsFinale ? 1.38f : 1.18f, coneAngle: _aimAngle, coneSpread: IsFinale ? MathHelper.TwoPi : 1.35f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;

        // ТОЧНАЯ 6-ШАГОВАЯ 3D-ХОРЕОГРАФИЯ MYCELIUM CRESCENT (6 разных пересекающихся 3D-осей!)
        switch (ComboStep)
        {
            case 0:
                // Горизонтальный 2.5D-срез + Вертикальный сверху-вниз одновременно!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.25f, 2.15f, ease) * _facing;
                _scaleYA = 0.36f; _planeRotA = _aimAngle; _arcLenA = 3.60f;

                _dirB = _facing;
                _angleB = _aimAngle + MathHelper.Lerp(-2.05f, 1.85f, ease) * _facing;
                _scaleYB = 0.94f; _planeRotB = 0f; _arcLenB = 3.40f;
                break;

            case 1:
                // Одновременный диагональный крест X (+42° и -42°)!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.15f, 2.25f, ease) * _facing;
                _scaleYA = 0.44f; _planeRotA = _aimAngle + 0.74f * _facing; _arcLenA = 3.65f;

                _dirB = -_facing;
                _angleB = _aimAngle + MathHelper.Lerp(2.15f, -2.25f, ease) * _facing;
                _scaleYB = 0.44f; _planeRotB = _aimAngle - 0.74f * _facing; _arcLenB = 3.65f;
                break;

            case 2:
                // Обратный горизонтальный 2.5D + восходящий вертикальный апперкот!
                _dirA = -_facing;
                _angleA = _aimAngle + MathHelper.Lerp(2.35f, -2.15f, ease) * _facing;
                _scaleYA = 0.36f; _planeRotA = _aimAngle; _arcLenA = 3.65f;

                _dirB = -_facing;
                _angleB = _aimAngle + MathHelper.Lerp(1.95f, -2.15f, ease) * _facing;
                _scaleYB = 0.90f; _planeRotB = 0f; _arcLenB = 3.45f;
                break;

            case 3:
                // Контр-вращающиеся 3D-гироскопы 360° (+33° и -33° наклонные орбиты)!
                _dirA = _facing;
                _angleA = _aimAngle + (-2.5f + MathHelper.TwoPi * ease) * _facing;
                _scaleYA = 0.40f; _planeRotA = _aimAngle + 0.58f; _arcLenA = 5.20f;

                _dirB = -_facing;
                _angleB = _aimAngle + (2.5f - MathHelper.TwoPi * ease) * _facing;
                _scaleYB = 0.40f; _planeRotB = _aimAngle - 0.58f; _arcLenB = 5.20f;
                break;

            case 4:
                // Двойной вертикально-диагональный вихрь 360° спереди и сзади!
                _dirA = _facing;
                _angleA = _aimAngle + (-2.2f + MathHelper.TwoPi * ease) * _facing;
                _scaleYA = 0.80f; _planeRotA = 0.42f; _arcLenA = 5.35f;

                _dirB = _facing;
                _angleB = _aimAngle + MathHelper.Pi + (-2.2f + MathHelper.TwoPi * ease) * _facing;
                _scaleYB = 0.40f; _planeRotB = -0.42f; _arcLenB = 5.35f;
                break;

            default:
                // Шаг 5 (Финишер): 360° ТРЁХПЛОСКОСТНАЯ KILL-AURA МЯСОРЕЗКА!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.TwoPi * 1.45f * t * _facing;
                _scaleYA = 0.36f; _planeRotA = _aimAngle; _arcLenA = 5.95f;

                _dirB = -_facing;
                _angleB = _aimAngle - MathHelper.TwoPi * 1.45f * t * _facing;
                _scaleYB = 0.86f; _planeRotB = 0.65f * _facing; _arcLenB = 5.95f;

                if (_age == DurationTicks / 2 && !Main.dedServ)
                    EffectDrawing.PlayCalamityScytheSlashSound(owner.MountedCenter, pitchShift: 0.24f, volume: 0.94f, isHeavy: true);
                break;
        }

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _angleB - MathHelper.PiOver2);

        if (t >= 0.84f)
            EmitFastDissolveTrails(owner);

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 ptA = owner.MountedCenter + EvalEllipsePoint(_angleA, AuraRadiusPx * 0.88f, _scaleYA, _planeRotA);
            Vector2 ptB = owner.MountedCenter + EvalEllipsePoint(_angleB, AuraRadiusPx * 0.84f, _scaleYB, _planeRotB);
            EffectDrawing.SpawnCalamityBlackNeedleWave(ptA, 4, 10f, 34f, 1.12f, coneAngle: _angleA + _dirA * MathHelper.PiOver2, coneSpread: 0.70f);
            ParticleSystem.Spawn(EffectDrawing.CalamityBloodEmber, ptB, Main.rand.NextVector2Circular(4f, 4f), Main.rand.NextFloat(0.65f, 1.25f), 15);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        if (env <= 0.02f)
            return false;

        Vector2 pivot = owner.MountedCenter;
        float trailR = AuraRadiusPx;
        bool isSpin = ComboStep >= 3;

        // 1. В 360°-шагах добавляем 3D-гироскоп тёмно-багрового вихря вокруг игрока (как в Mycelium Crescent!)
        if (isSpin)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftVortexSwirl, pivot,
                radiusPx: trailR * 0.85f, spinZ: _angleA,
                pitchX: 1.18f, yawY: 0.20f, rollAfterZ: _planeRotA * 0.35f,
                tint: AbyssBlack * (0.68f * env), additive: false
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftVortexSwirl, pivot,
                radiusPx: trailR * 0.78f, spinZ: -_angleB,
                pitchX: 1.18f, yawY: -0.20f, rollAfterZ: _planeRotB * 0.35f,
                tint: CrimsonRed * (0.34f * env), additive: true
            );
        }

        // 2. ПЛОСКОСТЬ A: Глубокий 3D-шлейф первой косы (чёрное начало -> 3D звёзды + чёрно-красные молнии -> красно-оранжевый край!)
        EffectDrawing.DrawCalamityScytheSlash3D(
            sb, pivot, trailR, _angleA, _dirA, _arcLenA,
            _planeRotA, _scaleYA, env * 0.96f, IsFinale ? 1.0f : 0.76f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        // 3. ПЛОСКОСТЬ B: Одновременный перекрещивающийся 3D-шлейф второй косы!
        EffectDrawing.DrawCalamityScytheSlash3D(
            sb, pivot, trailR * 0.94f, _angleB, _dirB, _arcLenB,
            _planeRotB, _scaleYB, env * 0.90f, IsFinale ? 1.0f : 0.72f, Projectile.identity * 9.1f + ComboStep * 3.7f
        );

        // 4. Финишер шаг 5: третья диагональная дуга для истинной 3D-сферы лезвий!
        if (IsFinale)
        {
            EffectDrawing.DrawCalamityScytheSlash3D(
                sb, pivot, trailR * 0.90f, _angleA + MathHelper.PiOver2, _facing, 5.20f,
                _aimAngle - 0.72f, 0.44f, env * 0.92f, 1.0f, Projectile.identity * 13.7f
            );
        }

        // 5. ОБЕ ОДНОРУЧНЫЕ КОСЫ РИСУЮТСЯ ПОВЕРХ ШЛЕЙФА ПО СВОИМ 3D-ОРБИТАМ (больше никогда не исчезают!)
        Vector2 handA = pivot + EvalEllipsePoint(_angleA, 28f, _scaleYA, _planeRotA);
        Vector2 handB = pivot + EvalEllipsePoint(_angleB, 28f, _scaleYB, _planeRotB);
        EffectDrawing.DrawCalamityScytheInWorld(sb, isRightScythe: true, handA, _angleA + MathHelper.PiOver2, 0.42f, _dirA < 0, Color.White, 1.35f, 0.85f);
        EffectDrawing.DrawCalamityScytheInWorld(sb, isRightScythe: false, handB, _angleB + MathHelper.PiOver2, 0.42f, _dirB > 0, Color.White, 1.35f, 0.85f);
        return false;
    }
}

/// <summary>
/// НАВЫК 1 — **Crimson Shadow-Dash (`CalamityScytheShadowDashHoldout` · КД 4с · v95_2)**:
/// - Рывок в бордово-чёрной теневой форме к курсору, разбрасывая рваную 3D тень (чёрный+красный+оранжевый) назад;
/// - В конце — яркая красная `CrossFlare` + два одновременных поперечных удара двумя видимыми косами!
/// </summary>
public sealed class CalamityScytheShadowDashHoldout : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private const int DashTicks = 11;
    private const int CrossSlashTicks = 11;
    private const int TotalTicks = DashTicks + CrossSlashTicks;
    private const float MaxDashDistPx = 620f;
    private const float CrossSlashRadiusPx = 506f; // +15% радиуса!

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int ItemType => (int)Projectile.ai[2];

    private int _age;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _dashDir = Vector2.UnitX;
    private bool _didCrossSlash;
    private float _slashAngA, _slashAngB;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= DashTicks && _age <= TotalTicks - 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < DashTicks)
            return false;
        Player owner = Main.player[Projectile.owner];
        Vector2 focal = owner.MountedCenter + _dashDir * 120f;
        Vector2 near = Vector2.Clamp(focal, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, focal) <= (CrossSlashRadiusPx * 0.85f) * (CrossSlashRadiusPx * 0.85f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.85f;
        modifiers.ArmorPenetration += 96;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<CalamityTwinScythesPlayer>().TriggerHitFlash(12);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 4, durationTicks: 7 * 60, weaponPotency: 1.35f, sourceClass: DamageClass.Melee);
        }
        if (!Main.dedServ)
            CalamityScythesFxSystem.EmitHitImpact(target.Center, _dashDir, 1.18f, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<CalamityTwinScythesPlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
            Vector2 diff = target - _startWorld;
            float dist = Math.Clamp(diff.Length(), 160f, MaxDashDistPx);
            _dashDir = diff.SafeNormalize(Vector2.UnitX * owner.direction);
            Vector2 wantEnd = _startWorld + _dashDir * dist;
            _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, wantEnd)
                ? wantEnd
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, wantEnd);

            CalamityScythesFxSystem.EmitShadowCorridor(_startWorld, _endWorld, widthPx: 26f, maxAge: 20);
            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(_startWorld, 10, 14f, 28f, 66f, 165f, 0.85f, 26, coneAngle: (-_dashDir).ToRotation(), coneSpread: 0.65f);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.14f, Volume = 0.94f }, _startWorld);
                EffectDrawing.SpawnCalamityBlackNeedleWave(_startWorld, 20, 14f, 52f, 1.32f, coneAngle: (-_dashDir).ToRotation(), coneSpread: 0.80f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (_age < DashTicks)
        {
            // Летящий 3D теневой конус (ZERO порталов!) + разброс партиклов, дыма и чёрно-оранжевых игл НАЗАД!
            sp.KeepShadowForm(4, _dashDir);
            float u = MathHelper.Clamp(_age / (float)DashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.2f);
            Vector2 want = Vector2.Lerp(_startWorld, _endWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = _dashDir * 12f;
            owner.ChangeDir(_dashDir.X >= 0f ? 1 : -1);

            if (!Main.dedServ)
            {
                Vector2 back = -_dashDir;
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(
                    owner.MountedCenter + back * 18f, 3, 15f, 30f, 64f, 160f, 0.84f, 24,
                    coneAngle: back.ToRotation(), coneSpread: 0.56f
                );
                EffectDrawing.SpawnCalamityBlackNeedleWave(
                    owner.MountedCenter + back * 14f, 6, 14f, 48f, 1.24f,
                    coneAngle: back.ToRotation(), coneSpread: 0.65f
                );
                EffectDrawing.SpawnCalamityScytheBurst(owner.MountedCenter + back * 16f, 4, 6f, 16f);
            }
        }
        else
        {
            if (!_didCrossSlash)
            {
                _didCrossSlash = true;
                if (Projectile.owner == Main.myPlayer)
                    _dashDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_dashDir);
                owner.ChangeDir(_dashDir.X >= 0f ? 1 : -1);
                owner.velocity = _dashDir * 5.5f;
                Projectile.ResetLocalNPCHitImmunity();

                float aimA = _dashDir.ToRotation();
                _slashAngA = aimA;
                _slashAngB = aimA;
                Vector2 piv = owner.MountedCenter + _dashDir * 72f;

                CalamityScythesFxSystem.EmitDissolveSlash(piv, CrossSlashRadiusPx, aimA + 1.4f, 1, 3.8f, aimA + 0.65f, 0.44f, 0.94f, maxAge: 15);
                CalamityScythesFxSystem.EmitDissolveSlash(piv, CrossSlashRadiusPx, aimA - 1.4f, -1, 3.8f, aimA - 0.65f, 0.44f, 0.94f, maxAge: 15);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(piv, 12, 10f, 25f, 68f, 178f, 0.86f, 26);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayCalamityScytheSlashSound(piv, pitchShift: -0.20f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnCalamityBlackNeedleWave(piv, 26, 16f, 64f, 1.44f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, piv, -0.26f, 0.88f, 0.13f, owner.HeldItem, 0.88f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(piv, _dashDir, 9.0f, 12f, 10, 1800f));
                    }
                }
            }

            owner.velocity *= 0.80f;
            float st = MathHelper.Clamp((_age - DashTicks) / (float)CrossSlashTicks, 0f, 1f);
            float curAimAng = _dashDir.ToRotation();
            _slashAngA = curAimAng - 1.75f + 3.50f * st;
            _slashAngB = curAimAng + 1.75f - 3.50f * st;
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age < DashTicks)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float st = MathHelper.Clamp((_age - DashTicks) / (float)CrossSlashTicks, 0f, 1f);
        float env = 1f - st;
        float aimA = _dashDir.ToRotation();
        Vector2 piv = owner.MountedCenter + _dashDir * 72f;
        Vector2 pivScr = piv - Main.screenPosition;

        EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, CrossSlashRadiusPx, _slashAngA, 1, 3.6f, aimA + 0.65f, 0.44f, env * 0.96f, 1.0f, Projectile.identity * 4.1f);
        EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, CrossSlashRadiusPx, _slashAngB, -1, 3.6f, aimA - 0.65f, 0.44f, env * 0.96f, 1.0f, Projectile.identity * 8.7f);
        EffectDrawing.DrawSharpCrossFlare(pivScr, aimA, st * 0.5f, 380f * env, 20f * env, AbyssBlack, CrimsonRed, EmberOrange, 0.96f * env, 0.78f);

        // Обе косы чётко видны в руках при поперечном ударе!
        EffectDrawing.DrawCalamityScytheInWorld(sb, true, owner.MountedCenter + _slashAngA.ToRotationVector2() * 24f, _slashAngA + MathHelper.PiOver2, 0.43f, false, Color.White, 1.45f, 0.85f);
        EffectDrawing.DrawCalamityScytheInWorld(sb, false, owner.MountedCenter + _slashAngB.ToRotationVector2() * 24f, _slashAngB + MathHelper.PiOver2, 0.43f, true, Color.White, 1.45f, 0.85f);
        return false;
    }
}

/// <summary>
/// НАВЫК 3 — **Calamity Severance Flurry (`CalamityScytheFlurryHoldout` · КД 21с · удержание до 8.0с · v95_2)**:
/// - Стартует с 2 быстрых вспышек BLACK+RED -> RED+BLACK с резким Pixel-Sort;
/// - Шквальные диагональные удары с кучей рваного чёрно-красно-оранжевого дыма, движением к курсору и авто-ударом в ближайшую цель!
/// </summary>
public sealed class CalamityScytheFlurryHoldout : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private const int MinHoldTicks = 18;
    private const int MaxHoldTicks = 8 * 60;
    private const float FlurrySlashReachPx = 495f; // +15% радиуса!
    private const float AutoTargetRangePx = 680f;

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int ItemType => (int)Projectile.ai[0];

    private int _age;
    private int _slashCount;
    private Vector2 _strikeDir = Vector2.UnitX;
    private float _lastSlashAngle;
    private float _lastTilt;
    private int _lastSwingDir = 1;
    private int _flashTicks;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 5;
        Projectile.timeLeft = MaxHoldTicks + 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter;
        Vector2 end = start + _strikeDir * FlurrySlashReachPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 240f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.38f;
        modifiers.ArmorPenetration += 92;
        if (_slashCount % 3 == 0)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<CalamityTwinScythesPlayer>().TriggerHitFlash(8);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.15f, sourceClass: DamageClass.Melee);
        }
        if (!Main.dedServ)
            CalamityScythesFxSystem.EmitHitImpact(target.Center, _strikeDir, 0.85f, hit.Crit);
    }

    private static NPC? FindClosestTarget(Vector2 center, float rangePx)
    {
        NPC? best = null;
        float bestSq = rangePx * rangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;
            float dSq = Vector2.DistanceSquared(center, n.Center);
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
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<CalamityTwinScythesPlayer>();
        _age++;
        if (_flashTicks > 0) _flashTicks--;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        // Плавное отзывчивое движение к курсору (без двойного шага и рывков — чистый velocity lerp!)
        Vector2 toCursor = Projectile.owner == Main.myPlayer
            ? (Main.MouseWorld - owner.MountedCenter)
            : (_strikeDir * 240f);
        float cursorDist = toCursor.Length();
        Vector2 cursorDir = cursorDist > 12f ? (toCursor / cursorDist) : _strikeDir;
        float desiredSpeed = cursorDist > 24f ? Math.Clamp((cursorDist - 18f) * 0.085f, 3.0f, 14.2f) : 0f;
        Vector2 desiredVel = cursorDir * desiredSpeed;
        owner.velocity = Vector2.Lerp(owner.velocity, desiredVel, 0.22f);

        NPC? autoTarget = FindClosestTarget(owner.MountedCenter, AutoTargetRangePx);
        _strikeDir = autoTarget != null
            ? (autoTarget.Center - owner.MountedCenter).SafeNormalize(cursorDir)
            : cursorDir;
        owner.ChangeDir(_strikeDir.X >= 0f ? 1 : -1);

        // Шквальные парные диагональные удары каждые 4 тика + куча рваного чёрно-красно-оранжевого дыма и игл!
        if (_age % 4 == 1)
        {
            _slashCount++;
            _flashTicks = 4;
            _lastSwingDir = (_slashCount % 2 == 0) ? 1 : -1;
            _lastSlashAngle = _strikeDir.ToRotation();
            _lastTilt = _lastSlashAngle + (_lastSwingDir * Main.rand.NextFloat(0.42f, 0.86f));

            Vector2 piv = owner.MountedCenter + _strikeDir * 82f;
            float rad = FlurrySlashReachPx * Main.rand.NextFloat(0.90f, 1.08f);
            CalamityScythesFxSystem.EmitDissolveSlash(piv, rad, _lastSlashAngle + _lastSwingDir * 1.65f, _lastSwingDir, 3.85f, _lastTilt, 0.42f, 0.94f, maxAge: 11);
            // Встречный вспомогательный диагональный срез второй косой на каждом 2-м тике!
            if (_slashCount % 2 == 0)
                CalamityScythesFxSystem.EmitDissolveSlash(piv, rad * 0.92f, _lastSlashAngle - _lastSwingDir * 1.55f, -_lastSwingDir, 3.55f, _lastSlashAngle - (_lastSwingDir * 0.62f), 0.44f, 0.86f, maxAge: 11);

            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(piv, 8, 14f, 32f, 68f, 195f, 0.86f, 26);

            if (!Main.dedServ)
            {
                EffectDrawing.PlayCalamityScytheSlashSound(piv, pitchShift: Main.rand.NextFloat(-0.18f, 0.24f), volume: 0.78f, isHeavy: _slashCount % 4 == 0);
                EffectDrawing.SpawnCalamityBlackNeedleWave(piv, 18, 16f, 62f, 1.36f, coneAngle: _lastSlashAngle, coneSpread: 1.05f);
            }
        }

        Projectile.Center = owner.MountedCenter;

        bool stillHolding = _age < MinHoldTicks || (_age < MaxHoldTicks && sp.IsChannelInputHeld(CalamityTwinScythesPlayer.SkillSeveranceFlurry));
        if (!stillHolding)
        {
            Vector2 finPiv = owner.MountedCenter + _strikeDir * 85f;
            float a = _strikeDir.ToRotation();
            CalamityScythesFxSystem.EmitDissolveSlash(finPiv, FlurrySlashReachPx * 1.15f, a + 1.6f, 1, 4.2f, a + 0.65f, 0.46f, 0.94f, maxAge: 15);
            CalamityScythesFxSystem.EmitDissolveSlash(finPiv, FlurrySlashReachPx * 1.15f, a - 1.6f, -1, 4.2f, a - 0.65f, 0.46f, 0.94f, maxAge: 15);
            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(finPiv, 16, 15f, 34f, 78f, 215f, 0.87f, 28);
            EffectDrawing.SpawnCalamityBlackNeedleWave(finPiv, 34, 18f, 74f, 1.50f);
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float f = Math.Clamp(_flashTicks / 5f, 0f, 1f);
        Vector2 piv = owner.MountedCenter + _strikeDir * 78f;
        if (f > 0.05f)
        {
            EffectDrawing.DrawCalamityScytheSlash3D(
                sb, piv, FlurrySlashReachPx, _lastSlashAngle + _lastSwingDir * (1.7f - f * 2.4f),
                _lastSwingDir, 3.6f, _lastTilt, 0.42f, 0.94f * f, 1.0f, _slashCount * 7.3f
            );
            EffectDrawing.DrawSharpCrossFlare(piv - Main.screenPosition, _lastTilt, 1f - f, 235f * f, 14f * f, AbyssBlack, CrimsonRed, EmberOrange, 0.90f * f, 0.52f);
        }

        // Обе косы чётко мелькают в руках по диагонали во время шквала!
        float sRot = _lastSlashAngle + MathF.Sin(_age * 1.35f) * 1.55f;
        EffectDrawing.DrawCalamityScytheInWorld(sb, true, owner.MountedCenter + _strikeDir * 22f + new Vector2(0f, -10f), sRot + MathHelper.PiOver2, 0.42f, false, Color.White, 1.45f, 0.85f);
        EffectDrawing.DrawCalamityScytheInWorld(sb, false, owner.MountedCenter + _strikeDir * 18f + new Vector2(0f, 10f), -sRot + MathHelper.PiOver2, 0.42f, true, Color.White, 1.45f, 0.85f);

        float rem01 = 1f - Math.Clamp(_age / (float)MaxHoldTicks, 0f, 1f);
        EffectDrawing.DrawMeleeChargeBar(sb, owner.Top + new Vector2(0f, -24f), rem01, widthPx: 74f, darkColor: AbyssBlack, fillColor: CrimsonRed, coreColor: EmberOrange);
        return false;
    }
}

/// <summary>
/// НАВЫК 4 — **Phantom Fang Lunge (`CalamityScythePhantomLungeHoldout` · 3 заряда × 20с КД · 2с между юзами · v95_2)**:
/// </summary>
public sealed class CalamityScythePhantomLungeHoldout : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private const int PhaseDash = 0;
    private const int PhaseHover = 1;
    private const int PhaseLunge = 2;

    private const int DashTicks = 11;
    private const int HoverTicks = 18;
    private const int LungeTicks = 11;

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int ItemType => (int)Projectile.ai[2];

    private int _phase = PhaseDash;
    private int _phaseAge;
    private Vector2 _startWorld;
    private Vector2 _dashEndWorld;
    private Vector2 _lungeStartWorld;
    private Vector2 _lungeEndWorld;
    private Vector2 _dir = Vector2.UnitX;
    private int _hitNpcIdx = -1;
    private Vector2 _hitNpcPos;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 76;
        Projectile.height = 76;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DashTicks + HoverTicks + LungeTicks + 12;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_phase == PhaseLunge) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != PhaseLunge)
            return false;
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter - _dir * 60f;
        Vector2 end = owner.MountedCenter + _dir * 420f;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 220f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 5.20f;
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        _hitNpcIdx = target.whoAmI;
        _hitNpcPos = target.Center;
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<CalamityTwinScythesPlayer>().TriggerHitFlash(12);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 5, durationTicks: 7 * 60, weaponPotency: 1.40f, sourceClass: DamageClass.Melee);
        }
        if (!Main.dedServ)
            CalamityScythesFxSystem.EmitHitImpact(target.Center, _dir, 1.28f, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<CalamityTwinScythesPlayer>();

        if (_phase == PhaseDash && _phaseAge == 0)
        {
            _startWorld = owner.MountedCenter;
            Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
            Vector2 diff = target - _startWorld;
            float dist = Math.Clamp(diff.Length(), 160f, 520f);
            _dir = diff.SafeNormalize(Vector2.UnitX * owner.direction);
            Vector2 rawEnd = _startWorld + _dir * dist;
            _dashEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, rawEnd)
                ? rawEnd
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, rawEnd);

            sp.GrantInvulnerability(DashTicks);
            CalamityScythesFxSystem.EmitShadowCorridor(_startWorld, _dashEndWorld, widthPx: 22f, maxAge: 18);
            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(_startWorld, 10, 12f, 24f, 62f, 155f, 0.86f, 24);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.06f, Volume = 0.94f }, _startWorld);
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (_phase == PhaseDash)
        {
            sp.KeepShadowForm(4, _dir);
            float u = MathHelper.Clamp(_phaseAge / (float)DashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.2f);
            Vector2 want = Vector2.Lerp(_startWorld, _dashEndWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = _dir * 10f;
            owner.ChangeDir(_dir.X >= 0f ? 1 : -1);

            if (!Main.dedServ)
            {
                Vector2 back = -_dir;
                if (_phaseAge % 2 == 0)
                    CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter + back * 16f, 3, 12f, 24f, 56f, 138f, 0.85f, 22, coneAngle: back.ToRotation(), coneSpread: 0.6f);
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter + back * 12f, 5, 14f, 46f, 1.22f, coneAngle: back.ToRotation(), coneSpread: 0.65f);
            }

            if (_phaseAge >= DashTicks)
            {
                _phase = PhaseHover;
                _phaseAge = 0;
                owner.velocity = Vector2.Zero;
            }
        }
        else if (_phase == PhaseHover)
        {
            owner.velocity *= 0.65f;
            if (Projectile.owner == Main.myPlayer)
                _dir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_dir);
            owner.ChangeDir(_dir.X >= 0f ? 1 : -1);

            // ПЕРЕД САМИМ УДАРОМ от персонажа идут плотные дымные ЧЁРНЫЕ shockwave НАЗАД!
            if (!Main.dedServ && (_phaseAge == 5 || _phaseAge == 11 || _phaseAge == 17))
            {
                Vector2 back = -_dir;
                float mult = _phaseAge == 17 ? 1.25f : (_phaseAge == 11 ? 1.08f : 0.90f);
                CalamityScythesFxSystem.EmitDarkSmokeShockwave(owner.MountedCenter, back, 14.5f * mult, 28f * mult, 165f * mult, maxAge: 20);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter, 5, 12f, 24f, 64f, 155f, 0.86f, 22, coneAngle: back.ToRotation(), coneSpread: 0.72f);
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter, 12, 15f, 52f, 1.28f, coneAngle: back.ToRotation(), coneSpread: 0.80f);
            }

            if (_phaseAge >= HoverTicks)
            {
                _phase = PhaseLunge;
                _phaseAge = 0;
                _lungeStartWorld = owner.MountedCenter;
                Vector2 rawEnd = _lungeStartWorld + _dir * 420f;
                _lungeEndWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _lungeStartWorld, rawEnd)
                    ? rawEnd
                    : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _lungeStartWorld, rawEnd);

                sp.GrantInvulnerability(LungeTicks);
                Projectile.ResetLocalNPCHitImmunity();

                float a = _dir.ToRotation();
                Vector2 mid = (_lungeStartWorld + _lungeEndWorld) * 0.5f;
                CalamityScythesFxSystem.EmitShadowCorridor(_lungeStartWorld, _lungeEndWorld, widthPx: 30f, maxAge: 20);
                CalamityScythesFxSystem.EmitDarkSmokeShockwave(_lungeStartWorld, -_dir, 17.5f, 34f, 195f, maxAge: 22);
                CalamityScythesFxSystem.EmitDissolveSlash(mid, 506f, a + 1.5f, 1, 4.1f, a + 0.42f, 0.42f, 0.94f, maxAge: 15);
                CalamityScythesFxSystem.EmitDissolveSlash(mid, 506f, a - 1.5f, -1, 4.1f, a - 0.42f, 0.42f, 0.94f, maxAge: 15);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(_lungeStartWorld, 12, 14f, 28f, 68f, 185f, 0.86f, 26);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayCalamityScytheSlashSound(_lungeStartWorld, pitchShift: -0.26f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnCalamityBlackNeedleWave(_lungeStartWorld, 28, 18f, 70f, 1.48f, coneAngle: a, coneSpread: 0.65f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, mid, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(mid, _dir, 11.0f, 12f, 12, 2000f));
                    }
                }
            }
        }
        else
        {
            sp.KeepShadowForm(3, _dir);
            if (!Main.dedServ && _phaseAge % 2 == 0)
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter - _dir * 16f, 6, 14f, 48f, 1.28f, coneAngle: (-_dir).ToRotation(), coneSpread: 0.60f);
            float u = MathHelper.Clamp(_phaseAge / (float)LungeTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.5f);
            Vector2 want = Vector2.Lerp(_lungeStartWorld, _lungeEndWorld, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity = _dir * 10f;

            if (_phaseAge >= LungeTicks)
            {
                sp.ArmPostLungeSafetyNet(27, _hitNpcIdx >= 0 ? _hitNpcPos : owner.MountedCenter, _hitNpcIdx);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter, 10, 10f, 24f, 64f, 160f, 0.86f, 24);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float aimA = _dir.ToRotation();

        if (_phase == PhaseHover)
        {
            float h01 = Math.Clamp(_phaseAge / (float)HoverTicks, 0f, 1f);
            EffectDrawing.DrawSharpCrossFlare((owner.MountedCenter + _dir * 26f) - Main.screenPosition, aimA, 0.18f, 110f + h01 * 135f, 8f + h01 * 5f, AbyssBlack, CrimsonRed, EmberOrange, 0.86f, 0.48f);
            EffectDrawing.DrawCalamityScytheInWorld(sb, true, owner.MountedCenter - _dir * 12f + new Vector2(0f, -12f), aimA - 0.7f, 0.41f, false, Color.White, 1.45f, 0.85f);
            EffectDrawing.DrawCalamityScytheInWorld(sb, false, owner.MountedCenter - _dir * 12f + new Vector2(0f, 12f), aimA + 0.7f, 0.41f, true, Color.White, 1.45f, 0.85f);
        }
        else if (_phase == PhaseLunge)
        {
            float u = Math.Clamp(_phaseAge / (float)LungeTicks, 0f, 1f);
            float env = 1f - u;
            Vector2 piv = owner.MountedCenter + _dir * 45f;
            EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, 506f, aimA - 1.5f + 3.0f * u, 1, 3.8f, aimA + 0.42f, 0.42f, env * 0.96f, 1.0f, Projectile.identity * 3.1f);
            EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, 506f, aimA + 1.5f - 3.0f * u, -1, 3.8f, aimA - 0.42f, 0.42f, env * 0.96f, 1.0f, Projectile.identity * 7.7f);
            EffectDrawing.DrawCalamityScytheInWorld(sb, true, owner.MountedCenter + _dir * 26f, aimA + MathHelper.PiOver2, 0.44f, false, Color.White, 1.55f, 0.88f);
            EffectDrawing.DrawCalamityScytheInWorld(sb, false, owner.MountedCenter + _dir * 20f, aimA + MathHelper.PiOver2, 0.44f, true, Color.White, 1.55f, 0.88f);
        }
        return false;
    }
}

/// <summary>
/// НАВЫК 5 (Якорь) — **Тень-Двойник (`CalamityScytheShadowClone` · v95_2)**:
/// </summary>
public sealed class CalamityScytheShadowClone : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private const int MaxLifeTicks = 18 * 60;
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int _age;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 56;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = MaxLifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }
        if (_age == 0) _seed = Main.rand.NextFloat(0f, 100f);
        _age++;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.14f, 0.14f));
            if (_age % 6 == 0)
            {
                ParticleSystem.Spawn(
                    _age % 12 == 0 ? EffectDrawing.CalamityVoidSmokeOrb : EffectDrawing.CalamityBloodEmber,
                    Projectile.Center + Main.rand.NextVector2Circular(18f, 26f),
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.2f, -1.0f)),
                    Main.rand.NextFloat(0.55f, 1.05f), 18
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float vis = Math.Clamp(_age / 8f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float bob = MathF.Sin(time * 4.2f + _seed) * 4f;
        Vector2 pos = Projectile.Center + new Vector2(0f, bob);

        int dir = Projectile.ai[0] < 0f ? -1 : 1;
        Vector2 scr = pos - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Color abyssBlack = new(4, 1, 3);
        Color hotEye = new(255, 118, 26);

        // 1. Просто ГУСТАЯ ТЕНЬ (ZERO порталов!) — плотное чёрное тело + 3 слоя рваного чёрно-оранжевого дыма!
        sb.Draw(bloom, scr + new Vector2(0f, 2f), null, EffectDrawing.Surface(abyssBlack, 0.92f * vis), 0f, bloom.Size() * 0.5f, new Vector2(72f, 108f) / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, pos + new Vector2(0f, 4f), 118f, 146f, 0f, 0.16f, 0.98f * vis, _seed, new Vector2(0f, -1f));
        EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, pos + new Vector2(0f, 14f), 126f, 110f, time * 0.55f, 0.22f, 0.92f * vis, _seed + 7.3f, new Vector2(-dir * 0.3f, -1f));
        EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, pos + new Vector2(0f, -10f), 88f, 96f, -time * 0.65f, 0.18f, 0.90f * vis, _seed + 15.9f, new Vector2(0f, -1f));

        // 2. Две одноручные косы двойника в новой боевой стойке!
        EffectDrawing.DrawCalamityScytheInWorld(sb, isRightScythe: false, pos + new Vector2(-4f * dir, 3f), -1.74f * dir, 0.37f, dir > 0, new Color(46, 26, 32) * vis, 1.35f * vis, 0.90f * vis);
        EffectDrawing.DrawCalamityScytheInWorld(sb, isRightScythe: true, pos + new Vector2(4f * dir, 3f), 1.62f * dir, 0.37f, dir < 0, new Color(56, 30, 36) * vis, 1.35f * vis, 0.90f * vis);

        // 3. Два хищных светящихся багрово-оранжевых глаза внутри тени!
        float eyePulse = 0.88f + 0.16f * MathF.Sin(time * 7.5f + _seed);
        Vector2 eyeL = scr + new Vector2(dir * 2f - 5f, -15f);
        Vector2 eyeR = scr + new Vector2(dir * 2f + 5f, -15f);
        sb.Draw(bloom, eyeL, null, EffectDrawing.Emission(CrimsonRed, 0.90f * eyePulse * vis), 0f, bloom.Size() * 0.5f, 16f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, eyeR, null, EffectDrawing.Emission(CrimsonRed, 0.90f * eyePulse * vis), 0f, bloom.Size() * 0.5f, 16f / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(eyeL, -0.18f, 0.16f, 22f * eyePulse, 3.6f, abyssBlack, CrimsonRed, hotEye, 0.96f * vis, 0.28f);
        EffectDrawing.DrawSharpCrossFlare(eyeR,  0.18f, 0.16f, 22f * eyePulse, 3.6f, abyssBlack, CrimsonRed, hotEye, 0.96f * vis, 0.28f);
        return false;
    }
}

/// <summary>
/// НАВЫК 5 (Возврат) — **Shadow Twin Recall (`CalamityScytheRecallHoldout` · КД 9с · v95_2)**:
/// </summary>
public sealed class CalamityScytheRecallHoldout : ModProjectile
{
    public override string Texture => CalamityTwinScythes.AssetPath;

    private const int CrissCrossTicks = 8;
    private const int WeaveReturnTicks = 16;
    private const int TotalTicks = CrissCrossTicks + WeaveReturnTicks;

    private static readonly Color AbyssBlack = new(6, 1, 3);
    private static readonly Color CrimsonRed = new(218, 18, 26);
    private static readonly Color EmberOrange = new(255, 96, 18);

    private int ItemType => (int)Projectile.ai[2];

    private int _age;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _startWorld;
    private Vector2 _cloneDestWorld;
    private Vector2[]? _weavePath;
    private bool _didWeaveStart;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;

    public override void SetDefaults()
    {
        Projectile.width = 76;
        Projectile.height = 76;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks + 6;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age <= CrissCrossTicks) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age > CrissCrossTicks)
            return false;
        Player owner = Main.player[Projectile.owner];
        Vector2 focal = owner.MountedCenter + _aimDir * 130f;
        Vector2 near = Vector2.Clamp(focal, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, focal) <= 440f * 440f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 5.65f;
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<CalamityTwinScythesPlayer>().TriggerHitFlash(12);
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 6, durationTicks: 7 * 60, weaponPotency: 1.45f, sourceClass: DamageClass.Melee);
        }
        if (!Main.dedServ)
            CalamityScythesFxSystem.EmitHitImpact(target.Center, _aimDir, 1.32f, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<CalamityTwinScythesPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _startWorld = owner.MountedCenter;
            _cloneDestWorld = new Vector2(Projectile.ai[0], Projectile.ai[1]);

            float aimA = _aimDir.ToRotation();
            Vector2 piv = _startWorld + _aimDir * 105f;
            CalamityScythesFxSystem.EmitDissolveSlash(piv, 565f, aimA + 1.6f, 1, 4.2f, aimA + 0.72f, 0.44f, 0.94f, maxAge: 16);
            CalamityScythesFxSystem.EmitDissolveSlash(piv, 565f, aimA - 1.6f, -1, 4.2f, aimA - 0.72f, 0.44f, 0.94f, maxAge: 16);
            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(piv, 16, 13f, 30f, 74f, 198f, 0.86f, 28);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayCalamityScytheSlashSound(piv, pitchShift: -0.26f, volume: 1.0f, isHeavy: true);
                EffectDrawing.SpawnCalamityBlackNeedleWave(piv, 32, 18f, 72f, 1.50f);
                if (Projectile.owner == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, piv, -0.32f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(piv, _aimDir, 11.5f, 12f, 12, 2200f));
                }
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (_age <= CrissCrossTicks)
        {
            owner.velocity *= 0.75f;
            owner.ChangeDir(_aimDir.X >= 0f ? 1 : -1);
        }
        else
        {
            if (!_didWeaveStart)
            {
                _didWeaveStart = true;
                _startWorld = owner.MountedCenter;
                _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _cloneDestWorld, 14, 78f);
                CalamityScythesFxSystem.EmitShadowCorridor(_startWorld, _cloneDestWorld, widthPx: 26f, maxAge: 24);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.20f, Volume = 0.96f }, _startWorld);
            }

            float u = MathHelper.Clamp((_age - CrissCrossTicks) / (float)WeaveReturnTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.0f);
            Vector2 want = u >= 0.99f ? _cloneDestWorld : ProjectileWeavePathfinder.SamplePath(_weavePath!, ease);
            Vector2 delta = want - owner.MountedCenter;
            Vector2 moveDir = delta.LengthSquared() > 2f ? Vector2.Normalize(delta) : (_cloneDestWorld - owner.MountedCenter).SafeNormalize(_aimDir);
            sp.KeepShadowForm(4, moveDir);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = delta;
            if (delta.LengthSquared() > 2f)
                owner.ChangeDir(delta.X >= 0f ? 1 : -1);

            if (!Main.dedServ)
            {
                Vector2 back = -moveDir;
                if (_age % 2 == 0)
                    CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter + back * 16f, 3, 12f, 24f, 60f, 150f, 0.85f, 22, coneAngle: back.ToRotation(), coneSpread: 0.6f);
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter + back * 12f, 5, 14f, 46f, 1.24f, coneAngle: back.ToRotation(), coneSpread: 0.65f);
            }

            if (_age >= TotalTicks)
            {
                if (!Collision.SolidCollision(_cloneDestWorld - owner.Size * 0.5f, owner.width, owner.height))
                    ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _cloneDestWorld, out _);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(owner.MountedCenter, 14, 11f, 26f, 70f, 182f, 0.86f, 26);
                EffectDrawing.SpawnCalamityBlackNeedleWave(owner.MountedCenter, 24, 16f, 58f, 1.38f);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age > CrissCrossTicks)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float t = MathHelper.Clamp(_age / (float)CrissCrossTicks, 0f, 1f);
        float env = 1f - t * 0.65f;
        float aimA = _aimDir.ToRotation();
        Vector2 piv = owner.MountedCenter + _aimDir * 105f;
        Vector2 pivScr = piv - Main.screenPosition;

        float aA = aimA - 1.7f + 3.4f * t;
        float aB = aimA + 1.7f - 3.4f * t;
        EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, 565f, aA, 1, 4.0f, aimA + 0.72f, 0.44f, env, 1.0f, Projectile.identity * 4.5f);
        EffectDrawing.DrawCalamityScytheSlash3D(sb, piv, 565f, aB, -1, 4.0f, aimA - 0.72f, 0.44f, env, 1.0f, Projectile.identity * 9.3f);
        EffectDrawing.DrawSharpCrossFlare(pivScr, aimA, t * 0.45f, 400f * env, 22f * env, AbyssBlack, CrimsonRed, EmberOrange, 0.94f * env, 0.82f);

        EffectDrawing.DrawCalamityScytheInWorld(sb, true, owner.MountedCenter + aA.ToRotationVector2() * 24f, aA + MathHelper.PiOver2, 0.44f, false, Color.White, 1.55f, 0.88f);
        EffectDrawing.DrawCalamityScytheInWorld(sb, false, owner.MountedCenter + aB.ToRotationVector2() * 24f, aB + MathHelper.PiOver2, 0.44f, true, Color.White, 1.55f, 0.88f);
        return false;
    }
}

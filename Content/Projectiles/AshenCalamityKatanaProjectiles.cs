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
/// Мощный пепельно-алый катаклизменный взрыв, прокатывающийся волной вдоль шлейфов Ashen Calamity Katana!
/// ai[0] = задержка перед детонацией (тики), ai[1] = масштаб взрыва (0.85..1.65), ai[2] > 0.5f = вертикальный алый разлом!
/// </summary>
public sealed class AshenTrailExplosion : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int BlastDurationTicks = 20;

    private static readonly Color AshDark = new(4, 1, 3);
    private static readonly Color DeepCrimson = new(238, 16, 30);
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

    private static readonly EffectDrawing.BurningShockwaveProfile AshenBlastWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = EmberCore,
            MidColor = BurntOrange,
            TrailColor = AshDark,
            StartRadiusPx = 16f,
            MaxRadiusPx = 188f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 92f,
            EdgeJaggednessPx = 18f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 6.4f,
            ExpandEasePower = 2.15f
        };

    private int DelayTicks => Math.Max(0, (int)Projectile.ai[0]);
    private float BlastScale => Math.Clamp(Projectile.ai[1] <= 0.01f ? 1.0f : Projectile.ai[1], 0.80f, 1.75f);
    private bool HasCrimsonPillar => Projectile.ai[2] > 0.5f;

    private int _age;
    private int _blastAge;
    private bool _detonated;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 44;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_detonated && _blastAge <= 6) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_detonated)
            return false;

        float r = 128f * BlastScale;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 18;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: 1, durationTicks: 7 * 60, weaponPotency: 1.45f, sourceClass: DamageClass.Melee
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AshenCalamityKatana>());
    }

    public override void AI()
    {
        _age++;
        if (!_detonated)
        {
            if (_age >= DelayTicks)
            {
                _detonated = true;
                _blastAge = 0;
                Projectile.timeLeft = BlastDurationTicks;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = Main.rand.NextFloat(-0.22f, 0.05f), Volume = 0.56f }, Projectile.Center);
                    if (HasCrimsonPillar)
                        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 0.52f }, Projectile.Center);

                    EffectDrawing.SpawnParallaxNeedleWave(
                        Projectile.Center, (int)(16 * BlastScale), 10f, 38f * BlastScale,
                        BurntOrange, EmberCore, 0.89f, 8, 16, 1.24f * BlastScale
                    );
                    ParticleSystem.SpawnBurst(EffectDrawing.AshenFlameNeedleParticle, Projectile.Center, (int)(8 * BlastScale), 5f, 18f, 0.80f, 1.48f);
                    ParticleSystem.SpawnBurst(EffectDrawing.AshenCinderFlakeParticle, Projectile.Center, (int)(10 * BlastScale), 3.5f, 13f, 0.78f, 1.50f);
                    ParticleSystem.SpawnBurst(EffectDrawing.AshenEmberSparkParticle, Projectile.Center, (int)(9 * BlastScale), 4.5f, 16f, 0.72f, 1.42f);
                }
            }
            return;
        }

        _blastAge++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.42f, 0.44f, 0.16f) * (1f - _blastAge / (float)BlastDurationTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float time = Main.GlobalTimeWrappedHourly;

        if (!_detonated)
        {
            float prep = MathHelper.Clamp(_age / (float)Math.Max(1, DelayTicks), 0f, 1f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: Projectile.Center - Main.screenPosition,
                forwardRotation: 0.78f + prep * 0.5f,
                progress: 0.22f,
                maxLengthPx: 76f * BlastScale * prep,
                maxThicknessPx: 8.5f,
                darkColor: AshDark,
                glowColor: DeepCrimson,
                coreColor: EmberCore,
                opacity: 0.88f * prep,
                crossRatio: 0.90f
            );
            return false;
        }

        float p = MathHelper.Clamp(_blastAge / (float)BlastDurationTicks, 0f, 1f);
        float fade = 1f - p * p;

        // 1. Внутренняя тёмно-ало-оранжевая корона лучей из эпицентра взрыва!
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            Projectile.Center - Main.screenPosition,
            diameterPx: MathHelper.Lerp(68f, 225f, p) * BlastScale,
            rotation: time * 3.2f + Projectile.identity,
            outerColor: AshDark,
            innerColor: DeepCrimson,
            coreColor: EmberCore,
            intensity: 0.95f * fade,
            rayDensity: 1.48f,
            coreRadius: 0.16f
        );

        // 2. Разрывающаяся ударная волна первородного пламени
        var scaledWave = AshenBlastWave with { MaxRadiusPx = 186f * BlastScale };
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in scaledWave, opacity: 1.14f);

        // 3. Для усиленных взрывов ПКМ / 360° — стремительный вертикальный огненно-чёрный разлом!
        if (HasCrimsonPillar)
        {
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: Projectile.Center,
                rotation: MathHelper.PiOver2,
                lengthPx: 270f * BlastScale,
                widthPx: 64f * BlastScale * fade,
                opacity: 0.88f * fade,
                seed: Projectile.identity * 5.7f,
                darkColor: AshDark,
                midColor: DeepCrimson,
                coreColor: BurntOrange,
                flowSpeed: 14.5f,
                turbulence: 1.42f,
                heat: 0.90f
            );
        }

        // 4. Яркое перекрестие взрыва
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: Projectile.identity * 0.7f,
            progress: p,
            maxLengthPx: 245f * BlastScale,
            maxThicknessPx: 20f * BlastScale,
            darkColor: AshDark,
            glowColor: BurntOrange,
            coreColor: EmberCore,
            opacity: fade,
            crossRatio: 0.88f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Ashen Calamity Katana — сверхдрайвовая 4-шаговая серия алой плазмы и чёрных молний:
/// 0: Стремительный низкий наклонно-горизонтальный разрез (-14°, 415px) + микро-шаг вперёд + 3 взрыва + молнии;
/// 1: Обратный восходящий наклонно-горизонтальный разрез (+16°, 435px) + микро-шаг + 4 взрыва + дуговой CrossFlare;
/// 2: Двойной хлёсткий X-перехлёст (-13° -> +13°, 455px) + вспышка SapphireRays + 4 взрыва + чёрно-оранжевые молнии;
/// 3: Кольцевой 360° финишер Катаклизма (515px) + 3D-печать CelestialOccult + двойной плазменный вихрь + 8 взрывов!
/// </summary>
public sealed class AshenKatanaComboHoldout : ModProjectile
{
    public override string Texture => AshenCalamityKatana.AssetPath;

    private static readonly Color AshDark = new(4, 1, 3);
    private static readonly Color DeepCrimson = new(238, 16, 30);
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

    private int ComboStep => (int)Projectile.ai[0]; // 0..3
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startAngle;
    private float _bladeAngle;
    private float _visualAngle;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.42f;
    private bool _explosionsSpawned;
    private bool _rmbCdrApplied;
    private bool _secondBeatTriggered;
    private float _firstBeatEndAngle;

    private const float KatanaScale = 0.46f;

    private float CurrentReachPx => ComboStep switch
    {
        0 => 415f,
        1 => 435f,
        2 => 455f,
        _ => 515f
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 20;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.06f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float r = CurrentReachPx;
        Vector2 pivot = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;

        if (ComboStep == 3)
            return d.LengthSquared() <= r * r;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = r * MathF.Max(0.48f, _scaleY + 0.12f);
        return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.08f,
            1 => 1.15f,
            2 => 0.84f, // 2 хита -> 1.68x!
            _ => 1.38f
        };
        modifiers.ArmorPenetration += 18;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: ComboStep == 3 ? 2 : 1, durationTicks: 7 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee
        );

        // За ЛКМ снижаем КД ПКМа на 0.3 сек (18 тиков)!
        if (!_rmbCdrApplied && owner.active && owner.HeldItem.type == ItemType
            && ModContent.GetModItem(ItemType) is AshenCalamityKatana katana && katana.Profile.Charges is { } charges)
        {
            _rmbCdrApplied = true;
            ReduceChargeCooldownOnHitLayer.AdvanceChargePool(owner, owner.HeldItem, charges, AshenCalamityKatanaPlayer.LmbRmbCooldownReduceTicks);
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 10f, 36f, BurntOrange, EmberCore, 0.89f, 7, 15, 1.24f);
            ParticleSystem.SpawnBurst(EffectDrawing.AshenEmberSparkParticle, target.Center, 8, 4f, 15f, 0.75f, 1.38f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        float arc = ComboStep == 3 ? 5.85f : 4.20f;
        AshenTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, CurrentReachPx, _bladeAngle,
            _swingDir * 0.16f, _swingDir, arc, _planeRot, _scaleY,
            0.88f, 1.0f, Projectile.identity * 4.7f + ComboStep * 5.3f, maxAge: 15
        );
    }

    private void SpawnExplosionsAlongTrail(Player owner, int count, float startOffRad, float endOffRad, float planeRot, float sy, float radius, float dmgMult, float blastScale, bool pillar = false)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        int expType = ModContent.ProjectileType<AshenTrailExplosion>();
        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));

        for (int i = 0; i < count; i++)
        {
            float frac = count <= 1 ? 0.5f : i / (float)(count - 1);
            float ang = _aimAngle + MathHelper.Lerp(startOffRad, endOffRad, frac) * _facing;
            float la = ang - planeRot;
            Vector2 pt = owner.MountedCenter + new Vector2(MathF.Cos(la) * (radius * 0.86f), MathF.Sin(la) * (radius * 0.86f) * sy).RotatedBy(planeRot);

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                pt,
                Vector2.Zero,
                expType,
                dmg,
                3.8f,
                Projectile.owner,
                ai0: 2 + i * 2,
                ai1: blastScale,
                ai2: (pillar && i % 2 == 0) ? 1f : 0f
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        owner.GetModPlayer<AshenCalamityKatanaPlayer>().NotifyActiveAttack(12);

        if (_age == 0)
        {
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing; _planeRot = _aimAngle - 0.24f * _facing; _scaleY = 0.40f;
                    _startAngle = _aimAngle - 2.35f * _facing;
                    break;
                case 1:
                    _swingDir = -_facing; _planeRot = _aimAngle + 0.28f * _facing; _scaleY = 0.42f;
                    _startAngle = _aimAngle + 2.35f * _facing;
                    break;
                case 2:
                    _swingDir = _facing; _planeRot = _aimAngle - 0.22f * _facing; _scaleY = 0.46f;
                    _startAngle = _aimAngle - 2.15f * _facing;
                    break;
                default:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.24f * _facing; _scaleY = 0.46f;
                    _startAngle = _aimAngle - 0.90f * _facing;
                    break;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.08f + ComboStep * 0.08f, Volume = 0.96f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f + ComboStep * 0.08f, Volume = ComboStep == 3 ? 0.78f : 0.44f }, owner.MountedCenter);

                // Мощный направленный выброс игл-искр сразу на старте взмаха!
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + aim * 72f,
                    count: ComboStep == 3 ? 28 : 14,
                    minSpeed: 12f,
                    maxSpeed: ComboStep == 3 ? 46f : 36f,
                    glowColor: BurntOrange,
                    coreColor: EmberCore,
                    drag: 0.89f,
                    minLife: 7,
                    maxLife: 16,
                    lengthScale: ComboStep == 3 ? 1.48f : 1.22f,
                    coneAngle: ComboStep == 3 ? null : _aimAngle,
                    coneSpread: ComboStep == 3 ? MathHelper.TwoPi : 1.35f
                );

                if (Projectile.owner == Main.myPlayer)
                {
                    float punchStr = ComboStep switch { 0 => 2.6f, 1 => 3.0f, 2 => 3.6f, _ => 5.8f };
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, aim, punchStr, 10f, ComboStep == 3 ? 10 : 7, 900f
                    ));
                }
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (ComboStep == 2)
        {
            int half = DurationTicks / 2;
            if (_age <= half)
            {
                float st = MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f);
                _swingDir = _facing;
                _planeRot = _aimAngle - 0.22f * _facing;
                _bladeAngle = _aimAngle + MathHelper.Lerp(-2.15f, 2.15f, EaseOutExpo(st)) * _facing;
                _firstBeatEndAngle = _bladeAngle;
            }
            else
            {
                if (!_secondBeatTriggered)
                {
                    _secondBeatTriggered = true;
                    Projectile.ResetLocalNPCHitImmunity();
                    if (!Main.dedServ)
                    {
                        AshenTrailAfterglowSystem.Emit(
                            Projectile.owner, owner.MountedCenter, CurrentReachPx, _firstBeatEndAngle,
                            _facing * 0.16f, _facing, 4.10f, _aimAngle - 0.22f * _facing, _scaleY,
                            0.88f, 1.0f, Projectile.identity * 4.3f, maxAge: 14
                        );
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.34f, Volume = 0.96f }, owner.MountedCenter);
                        EffectDrawing.SpawnParallaxNeedleWave(
                            owner.MountedCenter + _aimAngle.ToRotationVector2() * 96f, 18, 12f, 40f,
                            DeepCrimson, EmberCore, 0.89f, 7, 15, 1.32f, coneAngle: _aimAngle, coneSpread: 1.35f
                        );
                        if (Projectile.owner == Main.myPlayer)
                        {
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                                owner.MountedCenter, _aimAngle.ToRotationVector2(), 4.0f, 10f, 8, 900f
                            ));
                        }
                    }
                    SpawnExplosionsAlongTrail(owner, 3, 1.15f, -1.15f, _aimAngle + 0.22f * _facing, _scaleY, CurrentReachPx, 0.56f, 1.02f);
                }

                float st = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                _swingDir = -_facing;
                _planeRot = _aimAngle + 0.22f * _facing;
                _bladeAngle = _aimAngle + MathHelper.Lerp(2.15f, -2.15f, EaseOutExpo(st)) * _facing;
            }
        }
        else
        {
            float span = ComboStep == 3 ? MathHelper.TwoPi * 1.12f : 4.65f;
            _bladeAngle = _startAngle + _swingDir * span * EaseOutExpo(t);
        }

        if (!_explosionsSpawned && _age == 3)
        {
            _explosionsSpawned = true;
            if (ComboStep == 0)
                SpawnExplosionsAlongTrail(owner, 3, -1.15f, 1.15f, _planeRot, _scaleY, CurrentReachPx, 0.58f, 1.02f);
            else if (ComboStep == 1)
                SpawnExplosionsAlongTrail(owner, 4, 1.25f, -1.25f, _planeRot, _scaleY, CurrentReachPx, 0.56f, 1.04f);
            else if (ComboStep == 2)
                SpawnExplosionsAlongTrail(owner, 2, -1.05f, 1.05f, _planeRot, _scaleY, CurrentReachPx, 0.56f, 0.98f);
            else
                SpawnExplosionsAlongTrail(owner, 8, -0.4f, 5.6f, _planeRot, _scaleY, CurrentReachPx, 0.62f, 1.18f, pillar: true);
        }

        float curLocalAng = _bladeAngle - _planeRot;
        _visualAngle = MathF.Atan2(MathF.Sin(curLocalAng) * _scaleY, MathF.Cos(curLocalAng)) + _planeRot;
        float frontArmRot = _visualAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.16f * _facing);

        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot);
        Projectile.Center = handWorld;
        Projectile.rotation = _visualAngle;

        bool flipDraw = _swingDir < 0;
        float drawRot = _visualAngle + (flipDraw ? -0.7774f : 0.7774f);
        float envNow = MathF.Sin(t * MathHelper.Pi);
        owner.GetModPlayer<AshenCalamityKatanaPlayer>().ReportActiveAttackPose(handWorld, drawRot, KatanaScale, flipDraw, 2.15f, 0.95f * envNow);

        if (!Main.dedServ)
        {
            float la = _bladeAngle - _planeRot;
            Vector2 tip = owner.MountedCenter + new Vector2(MathF.Cos(la) * (CurrentReachPx * 0.92f), MathF.Sin(la) * (CurrentReachPx * 0.92f) * _scaleY).RotatedBy(_planeRot);
            int pCount = ComboStep == 3 ? 4 : 3;
            for (int k = 0; k < pCount; k++)
            {
                ParticleSystemStyle st = (k % 3) switch
                {
                    0 => EffectDrawing.AshenFlameNeedleParticle,
                    1 => EffectDrawing.AshenEmberSparkParticle,
                    _ => EffectDrawing.AshenCinderFlakeParticle
                };
                ParticleSystem.Spawn(
                    st,
                    tip + Main.rand.NextVector2Circular(22f, 22f),
                    (_visualAngle + MathHelper.PiOver2 * _swingDir).ToRotationVector2() * Main.rand.NextFloat(5f, 14f) + Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.82f, 1.52f),
                    lifetimeOverride: 17
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        float reach = CurrentReachPx;
        float arcLen = ComboStep == 3 ? 5.95f : 4.35f;
        Vector2 pivot = owner.MountedCenter;

        // 1. На 360°-финишере Катаклизма: вращающаяся 3D-печать под персонажем!
        if (ComboStep == 3)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                pivot,
                radiusPx: reach * 0.56f,
                spinZ: _bladeAngle * 0.75f,
                pitchX: 1.16f,
                yawY: 0.18f,
                rollAfterZ: _planeRot,
                tint: BurntOrange * (0.68f * env),
                additive: true
            );
        }

        // 2. Двухслойный плазменный шлейф AshenCalamitySlash.fx (основной + горячий внутренний контр-поток)!
        EffectDrawing.DrawAshenCalamitySweep(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: reach,
            currentAngle: _bladeAngle,
            swingDirection: _swingDir,
            arcLengthRadians: arcLen,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * 0.96f,
            heat01: ComboStep >= 2 ? 1.0f : 0.88f,
            seed: Projectile.identity * 4.3f + ComboStep * 7.1f,
            ashDark: AshDark,
            deepCrimson: DeepCrimson,
            burntOrange: BurntOrange,
            emberCore: EmberCore
        );

        EffectDrawing.DrawAshenCalamitySweep(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: reach * 0.80f,
            currentAngle: _bladeAngle - _swingDir * 0.28f,
            swingDirection: _swingDir,
            arcLengthRadians: arcLen * 0.78f,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * 0.56f,
            heat01: 1.0f,
            seed: Projectile.identity * 11.3f + ComboStep * 3.7f,
            ashDark: AshDark,
            deepCrimson: BurntOrange,
            burntOrange: EmberCore,
            emberCore: Color.White
        );

        // 3. Чёрно-оранжевые молнии, пробивающие вдоль режущей дуги шлейфа!
        float laHead = _bladeAngle - _planeRot;
        float laTail = (_bladeAngle - _swingDir * 1.65f) - _planeRot;
        Vector2 arcHead = pivot + new Vector2(MathF.Cos(laHead) * (reach * 0.92f), MathF.Sin(laHead) * (reach * 0.92f) * _scaleY).RotatedBy(_planeRot);
        Vector2 arcMid  = pivot + new Vector2(MathF.Cos((laHead + laTail) * 0.5f) * (reach * 0.90f), MathF.Sin((laHead + laTail) * 0.5f) * (reach * 0.90f) * _scaleY).RotatedBy(_planeRot);
        Vector2 arcTail = pivot + new Vector2(MathF.Cos(laTail) * (reach * 0.86f), MathF.Sin(laTail) * (reach * 0.86f) * _scaleY).RotatedBy(_planeRot);

        float boltSeed = MathF.Floor(time * 24f) * 6.3f + Projectile.identity;
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, arcTail - Main.screenPosition, arcMid - Main.screenPosition,
            seed: boltSeed, thicknessPx: 3.4f * env, maxDisplacementPx: 22f, opacity: 0.90f * env,
            darkShadowColor: AshDark, primaryGlowColor: BurntOrange, coreColor: AshDark, spawnBranches: ComboStep >= 2
        );
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, arcMid - Main.screenPosition, arcHead - Main.screenPosition,
            seed: boltSeed + 29f, thicknessPx: 3.2f * env, maxDisplacementPx: 18f, opacity: 0.92f * env,
            darkShadowColor: AshDark, primaryGlowColor: DeepCrimson, coreColor: EmberCore, spawnBranches: false
        );

        // 4. Яркие вспышки-перекрестия (и SapphireRays на 3-м X-кресте и 4-м 360°!)
        Vector2 focusWorld = pivot + _aimAngle.ToRotationVector2() * (reach * 0.56f);
        if (ComboStep >= 2)
        {
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                (ComboStep == 3 ? pivot : focusWorld) - Main.screenPosition,
                diameterPx: MathHelper.Lerp(110f, ComboStep == 3 ? 340f : 230f, t),
                rotation: time * 3.0f,
                outerColor: AshDark,
                innerColor: DeepCrimson,
                coreColor: EmberCore,
                intensity: (ComboStep == 3 ? 1.05f : 0.82f) * env,
                rayDensity: 1.48f,
                coreRadius: 0.16f
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: arcHead - Main.screenPosition,
            forwardRotation: _visualAngle,
            progress: 0.18f,
            maxLengthPx: (ComboStep == 3 ? 255f : 185f) * env,
            maxThicknessPx: ComboStep == 3 ? 18f : 13f,
            darkColor: AshDark,
            glowColor: BurntOrange,
            coreColor: EmberCore,
            opacity: 0.95f * env,
            crossRatio: 0.78f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Ashen Calamity Katana (4 заряда • КД 8с • окно цепочки 2.0с):
/// 1) Удержание ПКМ: телеграф к курсору с бегущими чёрно-оранжевыми молниями и печатью точки выхода;
/// 2) Отпускание ПКМ: молниеносный анти-клип рывок (двойной шлейф + дуги молний + поток ParallaxNeedleWave назад,
///    неуязвимость к контакту + -45% урона от прожектайлов) -> КОЛОССАЛЬНЫЙ выпад-разрез (515–595px):
///    Stage 0 = Горизонтальный | Stage 1 = С другой стороны Диагональный | Stage 2 = Обратный Горизонтальный | Stage 3 = Вертикальная Гильотина!
/// </summary>
public sealed class AshenKatanaDashHoldout : ModProjectile
{
    public override string Texture => AshenCalamityKatana.AssetPath;

    private const int MaxAimTicks = 120;
    private const int DashTicks = 8;
    private const int SlashTicks = 17;
    private const float MaxDashDistPx = 580f;
    private const int TrailCap = 16;

    private static readonly Color AshDark = new(4, 1, 3);
    private static readonly Color DeepCrimson = new(238, 16, 30);
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

    private static readonly EffectDrawing.MinaBossPalette AshenPortalPalette = new(
        ObsidianVoid: AshDark,
        DeepViolet: new Color(72, 12, 18),
        ArcaneViolet: DeepCrimson,
        AmuletRuby: BurntOrange,
        AmuletGold: EmberCore,
        EyeAmber: BurntOrange,
        HotCore: EmberCore
    );

    private enum Phase { TelegraphAim = 0, Dash = 1, MassiveSlash = 2 }

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int Stage => (int)Projectile.ai[0]; // 0=Horiz, 1=Opposite Diag, 2=Horiz, 3=Vertical!
    private int ItemType => (int)Projectile.ai[1];
    private int EscalationIndex => Math.Max(0, (int)Projectile.ai[2]); // 0 -> +300%, 1 -> +600%, 2 -> +900%...

    private Phase _phase = Phase.TelegraphAim;
    private int _phaseTicks;
    private int _facing = 1;
    private Vector2 _dashStartWorld;
    private Vector2 _telegraphDestWorld;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private float _startSlashAngle;
    private float _bladeAngle;
    private float _visualAngle;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.42f;
    private bool _slashExplosionsDone;

    private float MassiveReachPx => Stage switch
    {
        0 => 515f,
        1 => 530f,
        2 => 545f,
        _ => 595f
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 180;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == Phase.Dash)
            return null;
        if (_phase == Phase.MassiveSlash)
            return (_phaseTicks >= 2 && _phaseTicks <= 13) ? null : false;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == Phase.Dash)
        {
            Vector2 nearD = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearD, owner.MountedCenter) <= 86f * 86f;
        }

        if (_phase == Phase.MassiveSlash)
        {
            float r = MassiveReachPx;
            Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = near - owner.MountedCenter;
            if (Stage == 3)
                return d.LengthSquared() <= r * r;

            Vector2 local = d.RotatedBy(-_planeRot);
            float ry = r * MathF.Max(0.50f, _scaleY + 0.16f);
            return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // ПКМ наносит ещё доп. +300% урона (+3.0f) + 300% за каждый последующий ПКМ в течение 1.5 сек!
        float escalationBonus = 3.0f * (1 + EscalationIndex);
        if (_phase == Phase.Dash)
        {
            modifiers.SourceDamage *= 1.55f + escalationBonus * 0.50f;
        }
        else
        {
            float baseMult = Stage switch
            {
                0 => 2.55f,
                1 => 2.85f,
                2 => 3.10f,
                _ => 3.85f
            };
            modifiers.SourceDamage *= baseMult + escalationBonus;
            modifiers.SetCrit();
        }
        modifiers.ArmorPenetration += 26;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: Stage == 3 ? 3 : 2, durationTicks: 8 * 60, weaponPotency: 1.72f, sourceClass: DamageClass.Melee
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 20, 11f, 42f, BurntOrange, EmberCore, 0.89f, 8, 17, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.AshenEmberSparkParticle, target.Center, 10, 4.5f, 16f, 0.80f, 1.45f);
        }
    }

    private static Vector2 PreviewSafeTelegraphEnd(Player owner, Vector2 cursorWorld)
    {
        Vector2 delta = cursorWorld - owner.MountedCenter;
        float dist = MathF.Min(delta.Length(), MaxDashDistPx);
        if (dist < 48f)
            delta = new Vector2(owner.direction, 0f) * 160f;
        else
            delta = Vector2.Normalize(delta) * dist;

        Vector2 cur = owner.position;
        int steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 6f));
        Vector2 step = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector2 res = Collision.TileCollision(cur, step, owner.width, owner.height, fallThrough: true, fall2: true, gravDir: (int)owner.gravDir);
            Vector2 cand = MeleeMotionHelper.ClampToWorld(cur + res, owner.width, owner.height);
            if (MeleeMotionHelper.HasFullSolidTileOverlap(cand, owner.width, owner.height))
                break;
            cur = cand;
            if ((res - step).LengthSquared() > 0.25f)
                break;
        }
        return cur + owner.Size * 0.5f;
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var kp = owner.GetModPlayer<AshenCalamityKatanaPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ФАЗА 1: ТЕЛЕГРАФ ПО КУРСОРУ
        // =====================================================================
        if (_phase == Phase.TelegraphAim)
        {
            kp.NotifyTelegraphAiming(2);
            _phaseTicks++;
            Vector2 cursor = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (owner.MountedCenter + _dashDir * 320f);
            _telegraphDestWorld = PreviewSafeTelegraphEnd(owner, cursor);
            Vector2 toDest = _telegraphDestWorld - owner.MountedCenter;
            _dashDir = toDest.SafeNormalize(new Vector2(owner.direction, 0f));
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;

            owner.ChangeDir(_facing);
            owner.velocity.X *= 0.90f;
            Projectile.Center = owner.MountedCenter;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.48f) * _facing);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (-0.36f) * _facing);

            bool holdingRmb = Projectile.owner == Main.myPlayer
                ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
                : false;

            if ((!holdingRmb && _phaseTicks >= 4) || _phaseTicks >= MaxAimTicks)
            {
                _phase = Phase.Dash;
                _phaseTicks = 0;
                _dashStartWorld = owner.MountedCenter;
                _dashTrailCount = 0;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.22f + Stage * 0.10f, Volume = 1.0f }, _dashStartWorld);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.72f }, _dashStartWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        _dashStartWorld, 28, 12f, 44f, BurntOrange, EmberCore,
                        0.89f, 8, 17, 1.42f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.05f
                    );
                }
            }
            return;
        }

        // Неуязвимость к контактному урону + -45% от прожектайлов на всём дэше и разрезе!
        kp.NotifyActiveAttack(10);
        kp.KeepDashProtection(4);

        // =====================================================================
        // ФАЗА 2: СВЕРХЗВУКОВОЙ ПЕПЕЛЬНО-ПЛАЗМЕННЫЙ РЫВОК!
        // =====================================================================
        if (_phase == Phase.Dash)
        {
            _phaseTicks++;
            Vector2 toGoal = _telegraphDestWorld - owner.MountedCenter;
            float dist = toGoal.Length();
            float stepPx = MathF.Max(52f, dist / Math.Max(1, DashTicks - _phaseTicks + 1));
            Vector2 move = toGoal.SafeNormalize(_dashDir) * MathF.Min(dist, stepPx);
            var res = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _dashDir.X * 8.5f, res.HitWallY ? 0f : _dashDir.Y * 8.5f);
            owner.ChangeDir(_facing);

            float dashArmRot = (_dashAngle + 2.55f * _facing) - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dashArmRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, dashArmRot - 0.14f * _facing);
            Vector2 dashHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, dashArmRot);
            Projectile.Center = dashHand;

            bool dashFlip = _facing < 0;
            float dashBladeAng = _dashAngle + 2.55f * _facing;
            kp.ReportActiveAttackPose(dashHand, dashBladeAng + (dashFlip ? -0.7774f : 0.7774f), 0.48f, dashFlip, 2.35f, 1.05f);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter, 4, 12f, 34f, BurntOrange, EmberCore,
                    0.89f, 6, 13, 1.24f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 0.45f
                );
                for (int k = 0; k < 3; k++)
                {
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.AshenFlameNeedleParticle : (k == 1 ? EffectDrawing.AshenEmberSparkParticle : EffectDrawing.AshenCinderFlakeParticle),
                        owner.MountedCenter + Main.rand.NextVector2Circular(20f, 20f),
                        -_dashDir * Main.rand.NextFloat(8f, 20f),
                        scaleMult: Main.rand.NextFloat(0.90f, 1.55f),
                        lifetimeOverride: 16
                    );
                }
            }

            if (dist <= 32f || _phaseTicks >= DashTicks || res.ActualDelta.LengthSquared() < 2f)
            {
                _phase = Phase.MassiveSlash;
                _phaseTicks = 0;
                Projectile.ResetLocalNPCHitImmunity();

                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 aimNow = Main.MouseWorld - owner.MountedCenter;
                    if (aimNow.LengthSquared() > 64f)
                    {
                        _dashDir = Vector2.Normalize(aimNow);
                        _dashAngle = _dashDir.ToRotation();
                        _facing = _dashDir.X >= 0f ? 1 : -1;
                    }
                }

                switch (Stage)
                {
                    case 0: // Горизонтальный
                        _swingDir = _facing;
                        _planeRot = _dashAngle;
                        _scaleY = 0.40f;
                        _startSlashAngle = _dashAngle - 2.40f * _facing;
                        break;
                    case 1: // С другой стороны Диагональный
                        _swingDir = -_facing;
                        _planeRot = _dashAngle - 0.62f * _facing;
                        _scaleY = 0.58f;
                        _startSlashAngle = _dashAngle + 2.40f * _facing;
                        break;
                    case 2: // Обратный Горизонтальный
                        _swingDir = -_facing;
                        _planeRot = _dashAngle;
                        _scaleY = 0.42f;
                        _startSlashAngle = _dashAngle + 2.50f * _facing;
                        break;
                    default: // Вертикальная гильотина Катаклизма!
                        _swingDir = _facing;
                        _planeRot = 0f;
                        _scaleY = 1.0f;
                        _startSlashAngle = (_facing > 0 ? 0f : MathHelper.Pi) - 2.45f * _facing;
                        break;
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.36f + Stage * 0.08f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.22f, Volume = 0.96f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = Stage == 3 ? 0.92f : 0.65f }, owner.MountedCenter);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        if (EscalationIndex > 0)
                        {
                            int pct = 300 * (1 + EscalationIndex);
                            CombatText.NewText(owner.Hitbox, EmberCore, $"CALAMITY +{pct}%!", dramatic: true);
                        }
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, _dashDir, Stage == 3 ? 9.6f : 6.8f, 11f, 13, 1200f
                        ));
                    }
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 3: КОЛОССАЛЬНЫЙ ВЫПАД-РАЗРЕЗ КАТАНОЙ!
        // =====================================================================
        _phaseTicks++;
        float st = MathHelper.Clamp(_phaseTicks / (float)SlashTicks, 0f, 1f);
        float span = Stage == 3 ? 4.95f : 4.85f;
        _bladeAngle = _startSlashAngle + _swingDir * span * EaseOutExpo(st);

        owner.ChangeDir(_facing);
        owner.velocity *= 0.84f;
        float curLocalAng = _bladeAngle - _planeRot;
        _visualAngle = MathF.Atan2(MathF.Sin(curLocalAng) * _scaleY, MathF.Cos(curLocalAng)) + _planeRot;
        float frontArmRot = _visualAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.16f * _facing);

        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot);
        Projectile.Center = handWorld;
        Projectile.rotation = _visualAngle;

        bool flipDashDraw = _swingDir < 0;
        float dashDrawRot = _visualAngle + (flipDashDraw ? -0.7774f : 0.7774f);
        float dashFade = 1f - st * st;
        kp.ReportActiveAttackPose(handWorld, dashDrawRot, 0.50f, flipDashDraw, 2.40f, 1.10f * dashFade);

        if (!_slashExplosionsDone && _phaseTicks == 2)
        {
            _slashExplosionsDone = true;
            if (Projectile.owner == Main.myPlayer)
            {
                int expType = ModContent.ProjectileType<AshenTrailExplosion>();
                int expDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (Stage == 3 ? 1.25f : 0.95f)));
                int expCount = Stage == 3 ? 7 : 5;
                float r = MassiveReachPx;

                for (int i = 0; i < expCount; i++)
                {
                    float frac = i / (float)Math.Max(1, expCount - 1);
                    float ang = _startSlashAngle + _swingDir * MathHelper.Lerp(0.55f, 4.30f, frac);
                    float la = ang - _planeRot;
                    Vector2 pt = owner.MountedCenter + new Vector2(MathF.Cos(la) * (r * 0.84f), MathF.Sin(la) * (r * 0.84f) * _scaleY).RotatedBy(_planeRot);

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        pt,
                        Vector2.Zero,
                        expType,
                        expDmg,
                        4.8f,
                        Projectile.owner,
                        ai0: 1 + i * 2,
                        ai1: Stage == 3 ? 1.50f : 1.22f,
                        ai2: (Stage == 3 || i % 2 == 1) ? 1f : 0f
                    );
                }
            }

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _dashDir * 135f, Stage == 3 ? 42 : 28, 13f, 54f,
                    BurntOrange, EmberCore, 0.89f, 9, 20, Stage == 3 ? 1.65f : 1.42f,
                    coneAngle: _dashAngle, coneSpread: 1.65f
                );
            }
        }

        if (_phaseTicks >= SlashTicks)
        {
            kp.RefreshRmbEscalationWindow();
            if (!Main.dedServ)
            {
                AshenTrailAfterglowSystem.Emit(
                    Projectile.owner, owner.MountedCenter, MassiveReachPx, _bladeAngle,
                    _swingDir * 0.16f, _swingDir, 4.75f, _planeRot, _scaleY,
                    0.92f, 1.0f, Projectile.identity * 6.3f, maxAge: 16
                );
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        // 1. ТЕЛЕГРАФ ПРИ УДЕРЖАНИИ ПКМ + БЕГУЩАЯ МОЛНИЯ!
        if (_phase == Phase.TelegraphAim)
        {
            Vector2 start = owner.MountedCenter;
            Vector2 end = _telegraphDestWorld;
            Vector2 delta = end - start;
            float len = delta.Length();
            if (len > 16f)
            {
                float rot = delta.ToRotation();
                Texture2D rib = EffectDrawing.SoftBeamRibbon;
                Vector2 ribOrig = new(0f, rib.Height * 0.5f);
                float pulse = 0.72f + 0.28f * MathF.Sin(time * 13f);

                Main.spriteBatch.Draw(rib, start - Main.screenPosition, null, EffectDrawing.Surface(AshDark, 0.78f),
                    rot, ribOrig, new Vector2(len / rib.Width, 12f / rib.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(rib, start - Main.screenPosition, null, EffectDrawing.Emission(DeepCrimson, 0.86f * pulse),
                    rot, ribOrig, new Vector2(len / rib.Width, 5.8f / rib.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(rib, start - Main.screenPosition, null, EffectDrawing.Emission(BurntOrange, 0.94f * pulse),
                    rot, ribOrig, new Vector2(len / rib.Width, 2.2f / rib.Height), SpriteEffects.None, 0f);

                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch, start - Main.screenPosition, end - Main.screenPosition,
                    seed: MathF.Floor(time * 22f) * 5.7f + Projectile.identity,
                    thicknessPx: 2.2f, maxDisplacementPx: 14f, opacity: 0.78f * pulse,
                    darkShadowColor: AshDark, primaryGlowColor: BurntOrange, coreColor: AshDark, spawnBranches: false
                );

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                    end,
                    radiusPx: 42f + 8f * pulse,
                    spinZ: time * 4.5f,
                    pitchX: 0f,
                    yawY: 0f,
                    rollAfterZ: 0f,
                    tint: BurntOrange * (0.90f * pulse),
                    additive: true
                );
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: end - Main.screenPosition,
                    forwardRotation: Stage == 3 ? MathHelper.PiOver2 : (Stage == 1 ? rot - 0.62f * _facing : rot),
                    progress: 0.20f,
                    maxLengthPx: 138f,
                    maxThicknessPx: 11f,
                    darkColor: AshDark,
                    glowColor: BurntOrange,
                    coreColor: EmberCore,
                    opacity: 0.94f * pulse,
                    crossRatio: 0.40f
                );
            }
            return false;
        }

        // 2. Портал старта + двойной горящий трейл рывка + дуга чёрно-алых молний!
        if (_phase == Phase.Dash && _phaseTicks <= 14)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch, _dashStartWorld, _dashAngle, _phaseTicks / 14f,
                Projectile.identity * 4.3f, isSuddenStrike: Stage >= 1, palette: AshenPortalPalette
            );
        }

        if (_dashTrailCount >= 2)
        {
            float tf = _phase == Phase.Dash ? 1f : 1f - (_phaseTicks / (float)SlashTicks);
            if (tf > 0.02f)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, _dashTrail[0], _dashTrail.AsSpan(0, _dashTrailCount),
                    64f * tf, AshDark, DeepCrimson, BurntOrange, 0.94f * tf, 0.74f
                );
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, _dashTrail[0], _dashTrail.AsSpan(0, _dashTrailCount),
                    24f * tf, DeepCrimson, BurntOrange, EmberCore, 0.88f * tf, 0.35f
                );
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch, _dashStartWorld - Main.screenPosition, _dashTrail[0] - Main.screenPosition,
                    seed: MathF.Floor(time * 24f) * 6.3f + Projectile.identity,
                    thicknessPx: 3.6f * tf, maxDisplacementPx: 22f, opacity: 0.90f * tf,
                    darkShadowColor: AshDark, primaryGlowColor: BurntOrange, coreColor: AshDark, spawnBranches: true
                );
            }
        }

        if (_phase == Phase.Dash)
            return false;

        // 3. КОЛОССАЛЬНЫЙ ДВУХСЛОЙНЫЙ ШЛЕЙФ РАЗРЕЗА + ПЕЧАТЬ + SAPPHIRERAYS + МОЛНИИ + CROSSFLARE!
        float st = MathHelper.Clamp(_phaseTicks / (float)SlashTicks, 0f, 1f);
        float fade = 1f - st * st;
        float r = MassiveReachPx;
        Vector2 pivot = owner.MountedCenter;

        if (Stage == 3)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
                pivot,
                radiusPx: r * 0.50f,
                spinZ: time * 4.5f,
                pitchX: 0f,
                yawY: 1.05f,
                rollAfterZ: _dashAngle,
                tint: DeepCrimson * (0.72f * fade),
                additive: true
            );
        }

        EffectDrawing.DrawAshenCalamitySweep(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: r,
            currentAngle: _bladeAngle,
            swingDirection: _swingDir,
            arcLengthRadians: 4.85f,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: fade * 0.98f,
            heat01: 1.0f,
            seed: Projectile.identity * 5.9f + Stage * 7.3f,
            ashDark: AshDark,
            deepCrimson: DeepCrimson,
            burntOrange: BurntOrange,
            emberCore: EmberCore
        );

        EffectDrawing.DrawAshenCalamitySweep(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: r * 0.82f,
            currentAngle: _bladeAngle - _swingDir * 0.25f,
            swingDirection: _swingDir,
            arcLengthRadians: 3.95f,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: fade * 0.60f,
            heat01: 1.0f,
            seed: Projectile.identity * 13.7f + Stage * 3.1f,
            ashDark: AshDark,
            deepCrimson: BurntOrange,
            burntOrange: EmberCore,
            emberCore: Color.White
        );

        // Дуги чёрно-оранжевых молний вдоль гигантского разреза!
        float laA = _bladeAngle - _planeRot;
        float laB = (_bladeAngle - _swingDir * 2.15f) - _planeRot;
        Vector2 ptA = pivot + new Vector2(MathF.Cos(laA) * (r * 0.92f), MathF.Sin(laA) * (r * 0.92f) * _scaleY).RotatedBy(_planeRot);
        Vector2 ptB = pivot + new Vector2(MathF.Cos(laB) * (r * 0.88f), MathF.Sin(laB) * (r * 0.88f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, ptB - Main.screenPosition, ptA - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 6.9f + Projectile.identity,
            thicknessPx: 4.4f * fade, maxDisplacementPx: 26f, opacity: 0.94f * fade,
            darkShadowColor: AshDark, primaryGlowColor: BurntOrange, coreColor: AshDark, spawnBranches: true
        );

        Vector2 focusWorld = pivot + _dashDir * (r * 0.56f);
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            focusWorld - Main.screenPosition,
            diameterPx: MathHelper.Lerp(Stage == 3 ? 165f : 115f, Stage == 3 ? 465f : 310f, st),
            rotation: time * 3.2f,
            outerColor: AshDark,
            innerColor: DeepCrimson,
            coreColor: EmberCore,
            intensity: (Stage == 3 ? 1.22f : 0.95f) * fade,
            rayDensity: 1.55f,
            coreRadius: 0.16f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: focusWorld - Main.screenPosition,
            forwardRotation: Stage == 3 ? MathHelper.PiOver2 : _planeRot,
            progress: st,
            maxLengthPx: Stage == 3 ? 490f : 375f,
            maxThicknessPx: Stage == 3 ? 32f : 24f,
            darkColor: AshDark,
            glowColor: BurntOrange,
            coreColor: EmberCore,
            opacity: fade,
            crossRatio: Stage == 3 ? 0.76f : 0.52f
        );

        return false;
    }
}

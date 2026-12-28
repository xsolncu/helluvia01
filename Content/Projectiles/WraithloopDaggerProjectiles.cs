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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Отложенная детонация через 1.5 сек после попадания Wraithloop Dagger:
/// - ai[0] == 0: средний взрыв (135px, 1.35x урона);
/// - ai[0] == 1 (BACKSTAB!): огромный взрыв (255px, 3.80x гарантированный КРИТ + SapphireRays)!
/// </summary>
public sealed class WraithloopDetonation : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int BlastTicks = 18;

    private static readonly Color AbyssVoid = new(14, 4, 22);
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    private static readonly EffectDrawing.BurningShockwaveProfile NormalWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = CoreWhite,
            MidColor = VioletArc,
            TrailColor = AbyssVoid,
            StartRadiusPx = 14f,
            MaxRadiusPx = 145f,
            EdgeThicknessPx = 18f,
            TrailLengthPx = 68f,
            EdgeJaggednessPx = 14f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.68f,
            FlowSpeed = 5.8f,
            ExpandEasePower = 2.20f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile BackstabWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = CoreWhite,
            MidColor = CrimsonNeon,
            TrailColor = AbyssVoid,
            StartRadiusPx = 22f,
            MaxRadiusPx = 290f,
            EdgeThicknessPx = 28f,
            TrailLengthPx = 128f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 6.6f,
            ExpandEasePower = 2.10f
        };

    private bool IsBackstab => Projectile.ai[0] > 0.5f;
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = BlastTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _age <= 5 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = IsBackstab ? 255f : 135f;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsBackstab ? 3.80f : 1.35f;
        modifiers.ArmorPenetration += IsBackstab ? 36 : 16;
        if (IsBackstab)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<WraithloopDagger>());
    }

    public override void AI()
    {
        if (_age == 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = IsBackstab ? -0.25f : 0.25f, Volume = IsBackstab ? 1.0f : 0.65f }, Projectile.Center);
            if (IsBackstab)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.85f }, Projectile.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, IsBackstab ? 30 : 14, 10f, IsBackstab ? 46f : 28f,
                IsBackstab ? CrimsonNeon : VioletArc, CoreWhite, 0.89f, 8, 17, IsBackstab ? 1.48f : 1.08f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.WraithBackstabOrbParticle, Projectile.Center, IsBackstab ? 18 : 8, 4f, 16f, 0.78f, 1.50f);
            ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, Projectile.Center, IsBackstab ? 16 : 8, 4.5f, 18f, 0.72f, 1.42f);

            if (IsBackstab && Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(new Rectangle((int)Projectile.Center.X - 24, (int)Projectile.Center.Y - 24, 48, 48), CrimsonNeon, "BACKSTAB BLAST!", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Projectile.Center, Vector2.UnitY, 6.8f, 10f, 11, 1000f
                ));
            }
        }

        _age++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, (IsBackstab ? new Vector3(1.30f, 0.22f, 0.65f) : new Vector3(0.82f, 0.22f, 1.10f)) * (1f - _age / (float)BlastTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float p = MathHelper.Clamp(_age / (float)BlastTicks, 0f, 1f);
        float fade = 1f - p * p;

        if (IsBackstab)
        {
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in BackstabWave, opacity: 1.18f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                Projectile.Center - Main.screenPosition,
                diameterPx: MathHelper.Lerp(110f, 360f, p),
                rotation: Main.GlobalTimeWrappedHourly * 3.4f,
                outerColor: AbyssVoid,
                innerColor: CrimsonNeon,
                coreColor: CoreWhite,
                intensity: 1.12f * fade,
                rayDensity: 1.55f,
                coreRadius: 0.16f
            );
        }
        else
        {
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in NormalWave, opacity: 1.02f);
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: Projectile.identity * 0.7f,
            progress: p,
            maxLengthPx: IsBackstab ? 330f : 175f,
            maxThicknessPx: IsBackstab ? 24f : 14f,
            darkColor: AbyssVoid,
            glowColor: IsBackstab ? CrimsonNeon : VioletArc,
            coreColor: CoreWhite,
            opacity: fade,
            crossRatio: 0.90f
        );

        return false;
    }
}

/// <summary>
/// Зрелищный пронзающий выброс ало-фиолетовых спектральных пик и молний из спины врага
/// при успешном BACKSTAB с рывка ЛКМ Wraithloop Dagger:
/// наносит ровно 65% урона сзади стоящим целям (исключая саму пронзённую цель)!
/// ai[0] = whoAmI основной цели (исключается), ai[1] = угол направления выброса (рад).
/// </summary>
public sealed class WraithloopBackstabEruption : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DurationTicks = 20;
    private const float ConeLengthPx = 390f;

    private static readonly Color AbyssVoid = new(14, 4, 22);
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    private static readonly EffectDrawing.BurningShockwaveProfile ExitWoundWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = CoreWhite,
            MidColor = CrimsonNeon,
            TrailColor = VioletArc,
            StartRadiusPx = 12f,
            MaxRadiusPx = 165f,
            EdgeThicknessPx = 18f,
            TrailLengthPx = 72f,
            EdgeJaggednessPx = 16f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 6.4f,
            ExpandEasePower = 2.15f
        };

    private int ExcludedNpcId => (int)Projectile.ai[0];
    private float EruptAngle => Projectile.ai[1];
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _age <= 6 ? null : false;
    public override bool? CanHitNPC(NPC target) => target.whoAmI == ExcludedNpcId ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = EruptAngle.ToRotationVector2();
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 toTarget = near - Projectile.Center;
        float distSq = toTarget.LengthSquared();

        // Ближний сплеш в радиусе 85px вокруг точки выброса
        if (distSq <= 85f * 85f)
            return true;

        // Пронзающий веерный конус на 390px сзади пронзённой цели (±42°)!
        if (distSq > ConeLengthPx * ConeLengthPx)
            return false;

        Vector2 toCenter = (targetHitbox.Center.ToVector2() - Projectile.Center).SafeNormalize(dir);
        return Vector2.Dot(toCenter, dir) >= 0.72f; // ~±44°
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Projectile.damage уже равен 65% фактического урона бэкстаба; отключаем повторный крит, чтобы сзади шло ровно ~65%!
        modifiers.DisableCrit();
        modifiers.ArmorPenetration += 28;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<WraithloopDagger>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 32f, VioletArc, CrimsonNeon, 0.89f, 7, 14, 1.18f, coneAngle: EruptAngle, coneSpread: 0.90f);
            ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, target.Center, 7, 4f, 14f, 0.70f, 1.32f);
        }
    }

    public override void AI()
    {
        if (_age == 0 && !Main.dedServ)
        {
            Vector2 dir = EruptAngle.ToRotationVector2();
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.35f, Volume = 0.86f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 34, 14f, 56f, CrimsonNeon, CoreWhite,
                0.89f, 8, 18, 1.56f, coneAngle: EruptAngle, coneSpread: 1.18f
            );
            for (int i = 0; i < 16; i++)
            {
                float spread = Main.rand.NextFloat(-0.62f, 0.62f);
                Vector2 v = (EruptAngle + spread).ToRotationVector2() * Main.rand.NextFloat(10f, 24f);
                ParticleSystem.Spawn(
                    i % 2 == 0 ? EffectDrawing.WraithBackstabOrbParticle : EffectDrawing.WraithVioletShardParticle,
                    Projectile.Center + dir * 16f, v, Main.rand.NextFloat(0.80f, 1.55f), 17
                );
            }
        }

        _age++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center + EruptAngle.ToRotationVector2() * 90f, new Vector3(1.32f, 0.24f, 0.85f) * (1f - _age / (float)DurationTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float p = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float fade = 1f - p * p;
        float grow = 1f - MathF.Pow(1f - MathF.Min(1f, p * 2.8f), 2.5f);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Взрывная выходная волна на спине врага + корона SapphireRays
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in ExitWoundWave, opacity: 1.08f);
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            Projectile.Center - Main.screenPosition,
            diameterPx: MathHelper.Lerp(90f, 275f, p),
            rotation: time * 3.4f,
            outerColor: AbyssVoid,
            innerColor: CrimsonNeon,
            coreColor: CoreWhite,
            intensity: 1.05f * fade,
            rayDensity: 1.52f,
            coreRadius: 0.16f
        );

        // 2. Три расходящихся плазменных копья-разлома (DrawLiquidElementArc), вырывающиеся из спины врага!
        float[] offsets = { 0f, -0.34f, 0.34f };
        float[] lengths = { ConeLengthPx, ConeLengthPx * 0.84f, ConeLengthPx * 0.84f };
        float[] widths  = { 76f, 52f, 52f };

        for (int i = 0; i < 3; i++)
        {
            float ang = EruptAngle + offsets[i];
            float len = lengths[i] * grow;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 mid = Projectile.Center + dir * (len * 0.50f);

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: mid,
                rotation: ang,
                lengthPx: len,
                widthPx: widths[i] * fade,
                opacity: 0.94f * fade,
                seed: Projectile.identity * 5.1f + i * 7.3f,
                darkColor: AbyssVoid,
                midColor: i == 0 ? CrimsonNeon : VioletArc,
                coreColor: CoreWhite,
                flowSpeed: 16.5f,
                turbulence: 1.38f,
                heat: 0.92f
            );

            // Молния-разряд вдоль каждого луча выброса!
            Vector2 tip = Projectile.Center + dir * len;
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                Projectile.Center - Main.screenPosition,
                tip - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 6.3f + i * 17.7f + Projectile.identity,
                thicknessPx: (i == 0 ? 3.8f : 2.6f) * fade,
                maxDisplacementPx: 20f,
                opacity: 0.90f * fade,
                darkShadowColor: AbyssVoid,
                primaryGlowColor: i == 0 ? CrimsonNeon : VioletArc,
                coreColor: CoreWhite,
                spawnBranches: i == 0
            );
        }

        // 3. Острый пронзающий блик-крест в точке выхода
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: EruptAngle,
            progress: p,
            maxLengthPx: 360f,
            maxThicknessPx: 24f,
            darkColor: AbyssVoid,
            glowColor: CrimsonNeon,
            coreColor: CoreWhite,
            opacity: fade,
            crossRatio: 0.52f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Wraithloop Dagger — летящий кинжал по каплевидной бумеранг-петле:
/// - Полностью исправленный плавный трейл (ShouldUpdatePosition() => false + запись строго ПОСЛЕ шага движения!);
/// - Модель уменьшена на 50% (Scale = 0.18f);
/// - При попадании НЕ в спину во время обычного броска мгновенно прерывает петлю и возвращается к игроку!
/// - Повторный ЛКМ вручную возвращает кинжал со слабой доводкой до врагов;
/// - Попадание вешает 1.5с детонацию (средний взрыв или огромный крит-взрыв при бэкстабе!).
/// </summary>
public sealed class WraithloopDaggerProjectile : ModProjectile
{
    public override string Texture => WraithloopDagger.AssetPath;

    private const int LoopTotalTicks = 48;
    private const int TrailCap = 18;

    private static readonly Color AbyssVoid = new(14, 4, 22);
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private float ThrowAngle => Projectile.ai[0];
    private float LoopLengthPx => Math.Clamp(Projectile.ai[1], 280f, 640f);

    private int _age;
    private bool _recalling;
    private bool _homingRecall;
    private int _recallTicks;
    private Vector2 _anchorStart;
    private Vector2 _forwardAxis;
    private Vector2 _perpAxis;
    private float _loopHalfWidth;

    public bool IsRecalling => _recalling;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 180;
    }

    // КРИТИЧЕСКИЙ ФИКС ТРЕЙЛА: сами управляем позицией в AI(), чтобы Terraria НЕ сдвигала Projectile.Center второй раз на +velocity!
    public override bool ShouldUpdatePosition() => false;

    public void TriggerManualRecall()
    {
        if (_recalling)
            return;

        _recalling = true;
        _homingRecall = true;
        _recallTicks = 0;
        Projectile.ResetLocalNPCHitImmunity();

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.65f, Volume = 0.85f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 12, 8f, 24f, VioletArc, CrimsonNeon, 0.89f, 6, 13, 1.05f);
        }
    }

    private void TriggerNonBackstabInterruptReturn()
    {
        if (_recalling)
            return;

        // Попадание НЕ в спину во время обычного броска -> мгновенно прерываем петлю и возвращаемся к игроку!
        _recalling = true;
        _homingRecall = false;
        _recallTicks = 0;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.68f }, Projectile.Center);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        bool backstab = target.TryGetGlobalNPC(out WraithloopNPCState st)
            && st.EvaluateIsBackstab(target, Projectile.Center - Projectile.velocity * 1.5f, Projectile.velocity.SafeNormalize(_forwardAxis));

        modifiers.SourceDamage *= backstab ? 1.55f : 0.95f;
        modifiers.ArmorPenetration += backstab ? 26 : 14;
        if (backstab)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<WraithloopDagger>());

        bool backstab = false;
        if (target.TryGetGlobalNPC(out WraithloopNPCState st))
        {
            backstab = st.EvaluateIsBackstab(target, Projectile.Center - Projectile.velocity * 1.5f, Projectile.velocity.SafeNormalize(_forwardAxis));
            st.PlantDelayedDetonation(Projectile.owner, Projectile.damage, backstab);

            if (backstab && !Main.dedServ && Projectile.owner == Main.myPlayer)
                CombatText.NewText(target.Hitbox, CrimsonNeon, "BACKSTAB MARK!", dramatic: false);
        }

        // Если во время обычного броска попадание НЕ в спину — кинжал сразу прерывает движение и возвращается к игроку!
        if (!_recalling && !backstab)
            TriggerNonBackstabInterruptReturn();

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 11, 8f, 26f, CrimsonNeon, VioletArc, 0.89f, 6, 13, 1.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, target.Center, 5, 3.5f, 11f, 0.60f, 1.15f);
        }
    }

    private Vector2 EvalTeardropLoop(Vector2 origin, float u)
    {
        float s = MathF.Sin(MathHelper.Pi * u);
        float along = LoopLengthPx * MathF.Pow(MathF.Max(0f, s), 0.78f);
        float side = -_loopHalfWidth * MathF.Sin(MathHelper.TwoPi * u);
        return origin + _forwardAxis * along + _perpAxis * side;
    }

    private void PushTrailPoint(Vector2 pt)
    {
        if (_trailCount > 0 && Vector2.DistanceSquared(pt, _trail[0]) < 2.25f)
            return;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pt;
        _trailCount = keep + 1;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _anchorStart = owner.MountedCenter;
            _forwardAxis = ThrowAngle.ToRotationVector2();
            Vector2 perp = new(-_forwardAxis.Y, _forwardAxis.X);
            if (perp.Y > 0f)
                perp = -perp;
            _perpAxis = -perp;
            _loopHalfWidth = LoopLengthPx * 0.30f;
            Projectile.Center = _anchorStart;
            PushTrailPoint(_anchorStart);
        }

        _age++;
        Projectile.timeLeft = 90;
        Projectile.rotation += _recalling ? 0.62f : 0.48f;

        if (_recalling)
        {
            _recallTicks++;
            Vector2 toOwner = owner.MountedCenter - Projectile.Center;
            float distOwner = toOwner.Length();
            if (distOwner <= 36f || _recallTicks >= 110)
            {
                Projectile.Kill();
                return;
            }

            Vector2 dirToOwner = toOwner / distOwner;
            Vector2 targetDir = dirToOwner;

            // Слабая доводка до врагов работает при ручном возврате (повторный ЛКМ)!
            if (_homingRecall && distOwner > 90f)
            {
                NPC? best = null;
                float bestDistSq = 280f * 280f;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || !n.CanBeChasedBy(Projectile))
                        continue;
                    float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
                    if (dSq < bestDistSq)
                    {
                        Vector2 toNpc = (n.Center - Projectile.Center).SafeNormalize(dirToOwner);
                        if (Vector2.Dot(toNpc, dirToOwner) > -0.15f)
                        {
                            bestDistSq = dSq;
                            best = n;
                        }
                    }
                }

                if (best != null)
                {
                    Vector2 toNpc = (best.Center - Projectile.Center).SafeNormalize(dirToOwner);
                    targetDir = Vector2.Lerp(dirToOwner, toNpc, 0.26f).SafeNormalize(dirToOwner);
                }
            }

            float spd = Math.Clamp(22f + _recallTicks * 0.50f, 22f, 36f);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, targetDir * spd, 0.28f);
            Projectile.Center += Projectile.velocity;
        }
        else
        {
            float u = MathHelper.Clamp(_age / (float)LoopTotalTicks, 0f, 1f);
            Vector2 blendedOrigin = Vector2.Lerp(_anchorStart, owner.MountedCenter, u * u);
            Vector2 nextPos = EvalTeardropLoop(blendedOrigin, u);
            Projectile.velocity = nextPos - Projectile.Center;
            Projectile.Center = nextPos;

            if (_age >= LoopTotalTicks)
            {
                Projectile.Kill();
                return;
            }
        }

        // Записываем точку трейла СТРОГО ПОСЛЕ обновления Projectile.Center -> идеально гладкая кривая без зигзагов!
        PushTrailPoint(Projectile.Center);

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.05f, 0.22f, 0.72f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    _age % 4 == 0 ? EffectDrawing.WraithCrimsonNeedleParticle : EffectDrawing.WraithVioletShardParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                    -Projectile.velocity * 0.18f,
                    scaleMult: Main.rand.NextFloat(0.50f, 0.90f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = EffectDrawing.Texture(WraithloopDagger.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(WraithloopDagger.GlowAssetPath).Value;

        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                _homingRecall ? 20f : 15f, AbyssVoid, _homingRecall ? VioletArc : CrimsonNeon, CoreWhite, 0.92f, 0.62f
            );
        }

        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 orig = tex.Size() * 0.5f;
        const float sc = 0.18f; // Уменьшено на 50% (0.36f -> 0.18f)!

        Main.EntitySpriteDraw(tex, pos, null, Color.White, Projectile.rotation, orig, sc, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(CrimsonNeon, 2.15f), Projectile.rotation, orig, sc, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(VioletArc, 1.35f), Projectile.rotation, orig, sc, SpriteEffects.None);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: pos,
            forwardRotation: Projectile.rotation,
            progress: 0.22f,
            maxLengthPx: _homingRecall ? 68f : 48f,
            maxThicknessPx: 6f,
            darkColor: AbyssVoid,
            glowColor: _homingRecall ? VioletArc : CrimsonNeon,
            coreColor: CoreWhite,
            opacity: 0.85f,
            crossRatio: 0.85f
        );

        return false;
    }
}

/// <summary>
/// Усиленный ЛКМ после ПКМ-телепорта на кинжал Wraithloop Dagger — «Стремительный Выпад-Бэкстаб»:
/// - Во время рывка ЛКМ игрок НЕ получает урона от контакта;
/// - При успешном BACKSTAB:
///   * огромный крит-урон;
///   * из спины врага вырывается WraithloopBackstabEruption, наносящий 65% урона сзади стоящим целям;
///   * игрок получает ЕЩЁ ОДИН усиленный рывок (+1 LUNGE!);
///   * отбрасывание с бэкфлипом даёт полную неуязвимость на короткое время (0.40 сек)!
/// </summary>
public sealed class WraithloopLungeHoldout : ModProjectile
{
    public override string Texture => WraithloopDagger.AssetPath;

    private const int DashTicks = 8;
    private const int ReboundTicks = 18;
    private const float DashDistPx = 365f;
    private const int TrailCap = 14;

    private static readonly Color AbyssVoid = new(14, 4, 22);
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _reboundAge;
    private bool _rebounding;
    private int _facing = 1;
    private Vector2 _lungeDir = Vector2.UnitX;
    private float _lungeAngle;
    private Vector2 _backstabWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DashTicks + ReboundTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (!_rebounding && _age <= DashTicks + 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - _lungeDir * 16f,
            owner.MountedCenter + _lungeDir * 130f,
            68f,
            ref contact
        );
    }

    private bool CheckBackstabOnTarget(NPC target)
    {
        Player owner = Main.player[Projectile.owner];
        return target.TryGetGlobalNPC(out WraithloopNPCState st)
            && st.EvaluateIsBackstab(target, owner.MountedCenter - _lungeDir * 48f, _lungeDir);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        bool backstab = CheckBackstabOnTarget(target);
        modifiers.SourceDamage *= backstab ? 4.80f : 1.75f;
        modifiers.ArmorPenetration += backstab ? 35 : 16;
        if (backstab)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        bool backstab = CheckBackstabOnTarget(target);
        if (backstab && !_rebounding)
        {
            _rebounding = true;
            _reboundAge = 0;
            _backstabWorld = target.Center;

            var wp = owner.GetModPlayer<WraithloopDaggerPlayer>();

            // 1. Полная неуязвимость на время отбрасывания с бэкфлипом (0.40 сек)!
            wp.GrantFullImmunity(ReboundTicks + 6);

            // 2. Успешный BACKSTAB с рывка ЛКМ даёт ЕЩЁ ОДИН усиленный рывок!
            wp.GrantEmpoweredLunge();

            // 3. Зрелищный выброс из спины врага, наносящий 65% урона сзади стоящим целям!
            if (Projectile.owner == Main.myPlayer)
            {
                int behindDmg = Math.Max(1, (int)MathF.Round(damageDone * 0.65f));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<WraithloopBackstabEruption>(),
                    behindDmg,
                    4.5f,
                    Projectile.owner,
                    ai0: target.whoAmI,
                    ai1: _lungeAngle
                );
            }

            // 4. Резкий акробатический отскок назад с бэкфлипом!
            Vector2 recoil = -_lungeDir * 13.5f;
            recoil.Y = MathF.Min(recoil.Y, -7.8f);
            owner.velocity = recoil;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.62f, Volume = 1.0f }, target.Center);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.12f, Volume = 0.85f }, target.Center);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 28, 12f, 46f, CrimsonNeon, CoreWhite, 0.89f, 9, 19, 1.48f);
                ParticleSystem.SpawnBurst(EffectDrawing.WraithBackstabOrbParticle, target.Center, 18, 4.5f, 17f, 0.85f, 1.65f);
                ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, target.Center, 16, 5f, 19f, 0.80f, 1.55f);

                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(target.Hitbox, CrimsonNeon, "BACKSTAB! +1 LUNGE", dramatic: true);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        target.Center, _lungeDir, 7.6f, 10f, 12, 1050f
                    ));
                }
            }
        }
        else if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 30f, VioletArc, CoreWhite, 0.89f, 7, 15, 1.15f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        var wp = owner.GetModPlayer<WraithloopDaggerPlayer>();

        // Во время всего рывка игрок не получает контактного урона!
        wp.GrantNoContact(6);

        if (_age == 0)
        {
            _lungeDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _lungeAngle = _lungeDir.ToRotation();
            _facing = _lungeDir.X >= 0f ? 1 : -1;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.42f, Volume = 0.96f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 18, 11f, 38f, CrimsonNeon, VioletArc, 0.89f, 7, 15, 1.28f, coneAngle: _lungeAngle + MathHelper.Pi, coneSpread: 0.85f);
            }
        }

        _age++;
        Projectile.timeLeft = 10;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_rebounding)
        {
            if (_age <= DashTicks)
            {
                float stepPx = DashDistPx / DashTicks;
                var res = MeleeMotionHelper.SafeStepMove(owner, _lungeDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = new Vector2(res.HitWallX ? 0f : _lungeDir.X * 7.5f, res.HitWallY ? 0f : _lungeDir.Y * 7.5f);
                owner.gravity = 0f;
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                {
                    ParticleSystem.Spawn(
                        _age % 2 == 0 ? EffectDrawing.WraithCrimsonNeedleParticle : EffectDrawing.WraithVioletShardParticle,
                        owner.MountedCenter + Main.rand.NextVector2Circular(14f, 14f),
                        -_lungeDir * Main.rand.NextFloat(6f, 15f),
                        scaleMult: Main.rand.NextFloat(0.80f, 1.38f),
                        lifetimeOverride: 14
                    );
                }
            }
            else
            {
                owner.velocity *= 0.80f;
                if (_age >= DashTicks + 4)
                    Projectile.Kill();
            }

            float armRot = _lungeAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + _lungeDir * 8f;
            Projectile.rotation = _lungeAngle;
        }
        else
        {
            // Во время отбрасывания с бэкфлипом — полная неуязвимость!
            wp.GrantFullImmunity(4);

            _reboundAge++;
            float rt = MathHelper.Clamp(_reboundAge / (float)ReboundTicks, 0f, 1f);
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = -_facing * MathHelper.TwoPi * 1.5f * rt;
            owner.fallStart = (int)(owner.position.Y / 16f);
            Projectile.Center = owner.MountedCenter;

            if (_reboundAge >= ReboundTicks)
            {
                owner.fullRotation = 0f;
                Projectile.Kill();
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = owner.MountedCenter;
        _trailCount = keep + 1;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = EffectDrawing.Texture(WraithloopDagger.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(WraithloopDagger.GlowAssetPath).Value;

        if (_trailCount >= 3)
        {
            float fade = _rebounding ? 1f - (_reboundAge / (float)ReboundTicks) : 1f;
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                36f * fade, AbyssVoid, CrimsonNeon, VioletArc, 0.92f * fade, 0.64f
            );
        }

        if (!_rebounding)
        {
            bool flip = _facing < 0;
            const float tipAngle = -0.7911f;
            Vector2 origin = new(75f, flip ? (tex.Height - 181f) : 181f);
            float drawRot = _lungeAngle + (flip ? tipAngle : -tipAngle);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            const float sc = 0.20f; // Уменьшено на 50% (0.40f -> 0.20f)!

            Main.EntitySpriteDraw(tex, pos, null, Color.White, drawRot, origin, sc, fx);
            Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(CrimsonNeon, 2.35f), drawRot, origin, sc, fx);
        }
        else
        {
            float rt = MathHelper.Clamp(_reboundAge / (float)ReboundTicks, 0f, 1f);
            float fade = 1f - rt * rt;
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _backstabWorld - Main.screenPosition,
                forwardRotation: _lungeAngle,
                progress: rt,
                maxLengthPx: 320f,
                maxThicknessPx: 24f,
                darkColor: AbyssVoid,
                glowColor: CrimsonNeon,
                coreColor: CoreWhite,
                opacity: fade,
                crossRatio: 0.92f
            );
        }

        return false;
    }
}

/// <summary>
/// ПКМ Wraithloop Dagger в радиусе 50px от врага с меткой — «Параболическая Сальто-Казнь Сверху Вниз»:
/// 1) Фаза 1 (12 тиков): резкий дэш-сальто по высокой параболе прямо к врагу в полной неуязвимости;
/// 2) Фаза 2 (9 тиков): сокрушительный вертикальный удар сверху вниз (с немедленной детонацией метки!);
/// 3) Фаза 3 (16 тиков): стремительный акробатический отскок-сальто назад в короткой полной неуязвимости!
/// ai[0] = ItemType, ai[1] = targetNPC whoAmI.
/// </summary>
public sealed class WraithloopMarkExecuteHoldout : ModProjectile
{
    public override string Texture => WraithloopDagger.AssetPath;

    private const int LeapTicks = 12;
    private const int SlamTicks = 9;
    private const int ReboundTicks = 16;
    private const float SlamRadiusPx = 275f;
    private const int TrailCap = 18;

    private static readonly Color AbyssVoid = new(14, 4, 22);
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    private static readonly EffectDrawing.BurningShockwaveProfile ExecuteImpactWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = CoreWhite,
            MidColor = CrimsonNeon,
            TrailColor = AbyssVoid,
            StartRadiusPx = 18f,
            MaxRadiusPx = 285f,
            EdgeThicknessPx = 26f,
            TrailLengthPx = 118f,
            EdgeJaggednessPx = 20f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 6.5f,
            ExpandEasePower = 2.12f
        };

    private enum Phase { ParabolicLeap = 0, OverheadSlam = 1, BackflipRebound = 2 }

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int ItemType => (int)Projectile.ai[0];
    private int TargetNpcIdx => (int)Projectile.ai[1];

    private Phase _phase = Phase.ParabolicLeap;
    private int _phaseTicks;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _ctrlWorld;
    private Vector2 _goalWorld;
    private Vector2 _impactWorld;
    private float _bladeAngle;
    private bool _markWasBackstab;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1350;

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
        Projectile.timeLeft = LeapTicks + SlamTicks + ReboundTicks + 10;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_phase == Phase.OverheadSlam && _phaseTicks >= 2 && _phaseTicks <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != Phase.OverheadSlam)
            return false;

        Vector2 near = Vector2.Clamp(_impactWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _impactWorld) <= SlamRadiusPx * SlamRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        bool hadBackstab = _markWasBackstab || (target.TryGetGlobalNPC(out WraithloopNPCState st) && st.IsBackstabDetonation);
        modifiers.SourceDamage *= hadBackstab ? 5.40f : 4.60f;
        modifiers.ArmorPenetration += 38;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        // Мгновенно подрываем метку прямо от удара сверху вниз!
        if (target.TryGetGlobalNPC(out WraithloopNPCState st) && st.HasActiveMarkFor(Projectile.owner))
            st.ConsumeAndDetonateNow(target, Projectile.owner);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 22, 11f, 42f, CrimsonNeon, CoreWhite, 0.89f, 8, 17, 1.42f);
            ParticleSystem.SpawnBurst(EffectDrawing.WraithBackstabOrbParticle, target.Center, 14, 4.5f, 16f, 0.82f, 1.55f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
    }

    private Vector2 GetLiveTargetTopPos(Vector2 fallback)
    {
        if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[TargetNpcIdx];
            if (n.active && !n.friendly && n.life > 0)
                return new Vector2(n.Center.X - _facing * MathF.Min(36f, n.width * 0.35f), n.Top.Y - 26f);
        }
        return fallback;
    }

    private Vector2 EvalParabola(float u)
    {
        float inv = 1f - u;
        return inv * inv * _startWorld + 2f * inv * u * _ctrlWorld + u * u * _goalWorld;
    }

    private void PushTrail(Vector2 pt)
    {
        if (_trailCount > 0 && Vector2.DistanceSquared(pt, _trail[0]) < 2.25f)
            return;
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pt;
        _trailCount = keep + 1;
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.0f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        var wp = owner.GetModPlayer<WraithloopDaggerPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.fallStart = (int)(owner.position.Y / 16f);

        // =====================================================================
        // ФАЗА 1: РЕЗКИЙ ДЭШ-САЛЬТО ПО ПАРАБОЛЕ К ВРАГУ В ПОЛНОЙ НЕУЯЗВИМОСТИ!
        // =====================================================================
        if (_phase == Phase.ParabolicLeap)
        {
            wp.GrantFullImmunity(6);

            if (_phaseTicks == 0)
            {
                _startWorld = owner.MountedCenter;
                Vector2 targetCenter = _startWorld + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 48f;
                if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
                {
                    NPC n = Main.npc[TargetNpcIdx];
                    targetCenter = n.Center;
                    if (n.TryGetGlobalNPC(out WraithloopNPCState st))
                        _markWasBackstab = st.IsBackstabDetonation;
                }

                _facing = targetCenter.X >= _startWorld.X ? 1 : -1;
                _goalWorld = GetLiveTargetTopPos(targetCenter + new Vector2(0f, -38f));

                float apexLift = 132f;
                _ctrlWorld = new Vector2(
                    MathHelper.Lerp(_startWorld.X, _goalWorld.X, 0.44f) - _facing * 26f,
                    MathF.Min(_startWorld.Y, _goalWorld.Y) - apexLift
                );

                PushTrail(_startWorld);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.58f, Volume = 0.94f }, _startWorld);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.25f, Volume = 0.72f }, _startWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 18, 10f, 34f, VioletArc, CrimsonNeon, 0.89f, 7, 15, 1.24f);
                }
            }

            _phaseTicks++;
            owner.ChangeDir(_facing);

            // Мягко подтягиваем точку приземления, если враг движется во время нашего параболического прыжка!
            _goalWorld = Vector2.Lerp(_goalWorld, GetLiveTargetTopPos(_goalWorld), 0.35f);
            float u = MathHelper.Clamp(_phaseTicks / (float)LeapTicks, 0f, 1f);
            float easeU = 1f - MathF.Pow(1f - u, 1.85f);
            Vector2 desired = EvalParabola(easeU);

            var res = MeleeMotionHelper.SafeStepMove(owner, desired - owner.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = Vector2.Zero;
            owner.gravity = 0f;

            // Красивое резкое переднее сальто вдоль параболы!
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = _facing * MathHelper.TwoPi * easeU;
            Projectile.Center = owner.MountedCenter;
            PushTrail(owner.MountedCenter);

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.WraithCrimsonNeedleParticle : EffectDrawing.WraithVioletShardParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(12f, 12f),
                    Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.30f),
                    lifetimeOverride: 15
                );
            }

            if (_phaseTicks >= LeapTicks)
            {
                _phase = Phase.OverheadSlam;
                _phaseTicks = 0;
                owner.fullRotation = 0f;
                _impactWorld = owner.MountedCenter + new Vector2(_facing * 54f, 36f);
                if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
                    _impactWorld = Main.npc[TargetNpcIdx].Center;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 1.0f }, _impactWorld);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.08f, Volume = 0.92f }, _impactWorld);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.15f, Volume = 0.85f }, _impactWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_impactWorld, 34, 12f, 52f, CrimsonNeon, CoreWhite, 0.89f, 9, 19, 1.56f);
                    ParticleSystem.SpawnBurst(EffectDrawing.WraithBackstabOrbParticle, _impactWorld, 20, 5f, 18f, 0.85f, 1.65f);
                    ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, _impactWorld, 18, 5f, 20f, 0.80f, 1.55f);

                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, CrimsonNeon, "WRAITH EXECUTE!", dramatic: true);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            _impactWorld, Vector2.UnitY, 8.8f, 11f, 13, 1200f
                        ));
                    }
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: МОЩНЫЙ КРАСИВЫЙ УДАР СВЕРХУ ВНИЗ!
        // =====================================================================
        if (_phase == Phase.OverheadSlam)
        {
            _phaseTicks++;
            wp.GrantFullImmunity(6);
            owner.ChangeDir(_facing);
            owner.velocity *= 0.70f;
            owner.gravity = 0f;
            owner.fullRotation = 0f;

            float st = MathHelper.Clamp(_phaseTicks / (float)SlamTicks, 0f, 1f);
            float ease = EaseOutExpo(st);
            float fwd = _facing > 0 ? 0f : MathHelper.Pi;
            // Резкий гильотинный размах ровно СВЕРХУ (-2.35) ВНИЗ (+1.75)!
            _bladeAngle = fwd + MathHelper.Lerp(-2.35f, 1.75f, ease) * _facing;

            float armRot = _bladeAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
            PushTrail(owner.MountedCenter);

            if (_phaseTicks >= SlamTicks)
            {
                _phase = Phase.BackflipRebound;
                _phaseTicks = 0;

                // Откидываемся назад-вверх в красивом сальто с короткой полной неуязвимостью!
                wp.GrantFullImmunity(ReboundTicks + 4);
                owner.velocity = new Vector2(-_facing * 12.8f, -8.2f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.62f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 16, 9f, 32f, VioletArc, CoreWhite, 0.89f, 7, 15, 1.20f);
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 3: ОТСКОК В САЛЬТО НАЗАД В КОРОТКОЙ ПОЛНОЙ НЕУЯЗВИМОСТИ!
        // =====================================================================
        _phaseTicks++;
        wp.GrantFullImmunity(4);
        owner.ChangeDir(_facing);
        float rt = MathHelper.Clamp(_phaseTicks / (float)ReboundTicks, 0f, 1f);
        owner.fullRotationOrigin = owner.Size * 0.5f;
        owner.fullRotation = -_facing * MathHelper.TwoPi * rt;
        Projectile.Center = owner.MountedCenter;
        PushTrail(owner.MountedCenter);

        if (_phaseTicks >= ReboundTicks)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(WraithloopDagger.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(WraithloopDagger.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Гладкий ало-фиолетовый шлейф параболы и сальто-отскока
        if (_trailCount >= 3)
        {
            float trailFade = _phase == Phase.BackflipRebound ? 1f - (_phaseTicks / (float)ReboundTicks) : 1f;
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                42f * trailFade, AbyssVoid, CrimsonNeon, VioletArc, 0.94f * trailFade, 0.62f
            );
        }

        if (_phase == Phase.ParabolicLeap)
            return false;

        // 2. Мощнейший вертикальный удар сверху вниз (дуга + вертикальный разлом + ударная волна + SapphireRays + молния!)
        float fxProgress = _phase == Phase.OverheadSlam
            ? MathHelper.Clamp(_phaseTicks / (float)(SlamTicks + 6), 0f, 1f)
            : MathHelper.Clamp((SlamTicks + _phaseTicks) / (float)(SlamTicks + 10), 0f, 1f);

        if (fxProgress < 1f)
        {
            float fade = 1f - fxProgress * fxProgress;

            // Вертикальный серп разреза сверху вниз!
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch,
                owner.MountedCenter,
                265f,
                _bladeAngle,
                _facing,
                4.10f,
                0f,
                1.0f,
                0.96f * fade,
                0.85f,
                Projectile.identity * 6.1f,
                AbyssVoid,
                CrimsonNeon,
                CoreWhite
            );

            // Вертикальный рассекающий столб-разлом сквозь точку удара!
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: _impactWorld,
                rotation: MathHelper.PiOver2,
                lengthPx: 390f,
                widthPx: 88f * fade,
                opacity: 0.94f * fade,
                seed: Projectile.identity * 9.3f,
                darkColor: AbyssVoid,
                midColor: CrimsonNeon,
                coreColor: CoreWhite,
                flowSpeed: 15.5f,
                turbulence: 1.40f,
                heat: 0.90f
            );

            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _impactWorld, fxProgress, in ExecuteImpactWave, opacity: 1.15f);

            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                _impactWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(120f, 385f, fxProgress),
                rotation: time * 3.4f,
                outerColor: AbyssVoid,
                innerColor: CrimsonNeon,
                coreColor: CoreWhite,
                intensity: 1.15f * fade,
                rayDensity: 1.56f,
                coreRadius: 0.16f
            );

            Vector2 boltTop = _impactWorld + new Vector2(0f, -190f);
            Vector2 boltBot = _impactWorld + new Vector2(0f, 165f);
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, boltTop - Main.screenPosition, boltBot - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 6.7f + Projectile.identity,
                thicknessPx: 4.0f * fade, maxDisplacementPx: 22f, opacity: 0.92f * fade,
                darkShadowColor: AbyssVoid, primaryGlowColor: VioletArc, coreColor: CoreWhite, spawnBranches: true
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _impactWorld - Main.screenPosition,
                forwardRotation: MathHelper.PiOver2,
                progress: fxProgress,
                maxLengthPx: 420f,
                maxThicknessPx: 28f,
                darkColor: AbyssVoid,
                glowColor: CrimsonNeon,
                coreColor: CoreWhite,
                opacity: fade,
                crossRatio: 0.64f
            );
        }

        // Сам кинжал в руке во время удара сверху вниз
        if (_phase == Phase.OverheadSlam)
        {
            bool flip = _facing < 0;
            const float tipAngle = -0.7911f;
            Vector2 origin = new(75f, flip ? (tex.Height - 181f) : 181f);
            float drawRot = _bladeAngle + (flip ? tipAngle : -tipAngle);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 pos = Projectile.Center - Main.screenPosition;

            Main.EntitySpriteDraw(tex, pos, null, Color.White, drawRot, origin, 0.22f, fx);
            Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(CrimsonNeon, 2.45f), drawRot, origin, 0.22f, fx);
            Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(VioletArc, 1.50f), drawRot, origin, 0.22f, fx);
        }

        return false;
    }
}

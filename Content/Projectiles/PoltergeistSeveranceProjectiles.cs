#nullable enable
using System;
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
/// Самонаводящийся призрачный дух (`Lost Soul`), вырываемый из врагов при финишерах и навыках Poltergeist Severance.
/// ai[0] = phase01 (0=Cyan Ectoplasm, 1=Crimson Bloodrage).
/// </summary>
public sealed class PoltergeistHomingSoul : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color AbyssDark = new(6, 10, 18);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);
    private static readonly Color GhostWhite = new(242, 252, 255);

    private float Phase01 => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.timeLeft = 180;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 55;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<PoltergeistSeverance>());
        if (!Main.dedServ)
            PoltergeistAfterglowSystem.EmitHitImpact(target.Center, Projectile.velocity, 0.58f, Phase01, hit.Crit);
    }

    public override void AI()
    {
        _age++;

        if (_age >= 10)
        {
            NPC? tgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 1600f);
            if (tgt != null)
            {
                Vector2 want = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 20f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.085f);
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 3 == 0)
        {
            ParticleSystem.Spawn(
                Phase01 > 0.5f ? EffectDrawing.PoltergeistCrimsonEmberParticle : EffectDrawing.PoltergeistCyanEmberParticle,
                Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                -Projectile.velocity * 0.15f, 0.65f, 14
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Color pri = Color.Lerp(SpectralCyan, BloodCrimson, Phase01);
        if (_trailCount >= 3)
            EffectDrawing.DrawSeamlessTaperedTrailMesh(Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1), 18f, AbyssDark, pri, GhostWhite, 0.88f, 0.72f);

        EffectDrawing.DrawSapphireRays(Main.spriteBatch, Projectile.Center - Main.screenPosition, 42f, Main.GlobalTimeWrappedHourly * 6f + Projectile.identity, AbyssDark, pri, GhostWhite, 0.82f, 1.48f, 0.18f);
        return false;
    }
}

/// <summary>
/// Навык 1 (`Phantom Twin`, 5с · v89_2 Active Ghost Slash!):
/// - Привязан к точке курсора (`_anchorWorld`) и может смещаться до `50px` к цели;
/// - Атакует в ближайшую цель (приоритет босс), наносит `50%` урона, имеет радиус на `40%` меньше (`0.60×`)
///   и ПРОКАЕТ ВСЕ ЭФФЕКТЫ (MeleeHitEffects, Заряды Душ, 3 самонаводящихся духа + мана на финишере);
/// - Рисует ПОЛНОЦЕННЫЙ активный круговой шлейф `DrawPoltergeistFlameSlash` (как у оригинала, обоими концами +180°
///   и искрами на остриях!), но с призрачной полупрозрачностью (~64% видимости), и плавно передаёт его в распад в конце замаха!
/// - Можно **1 раз передвинуть** (`RelocateTo`) к курсору БЕЗ продления времени; повторное нажатие после переноса — подрыв (+35 HP)!
/// </summary>
public sealed class PoltergeistPhantomTwin : ModProjectile
{
    public override string Texture => PoltergeistSeverance.AssetPath;

    private const int MaxLifeTicks = 5 * 60;
    private const float MaxAnchorDriftPx = 50f;
    private const float GhostSlashVisibility = 0.64f; // Как у оригинала, но чуть менее видимый (призрачный)!

    private static readonly Color AbyssDark = new(6, 10, 18);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 34, 72);
    private static readonly Color BloodFlare = new(255, 86, 56);
    private static readonly Color GhostWhite = new(242, 252, 255);

    private Vector2 _anchorWorld;
    private bool _anchorInited;
    private bool _relocatedOnce;
    private int _age;
    private float _phase01;
    private float _spinRot;

    // Активная фаза зеркального замаха (1-в-1 хореография с игроком!)
    private int _mirrorAge;
    private int _mirrorDuration;
    private int _mirrorStep;
    private float _mirrorReach = 240f;
    private float _mirrorAimAng;
    private float _mirrorStartAng;
    private float _mirrorTotalSpan;
    private float _mirrorBladeAng;
    private float _mirrorSweptRad;
    private int _mirrorSwingDir = 1;
    private float _mirrorPlaneRot;
    private float _mirrorPlaneRot2;
    private float _mirrorScaleY = 0.54f;
    private float _mirrorScaleY2 = 0.54f;
    private float _mirrorSeed;
    private bool _mirrorSecondTickReset;
    private bool _soulsProccedThisSwing;
    private bool _detonated;

    public bool CanRelocate => !_relocatedOnce;
    private bool IsSwinging => _mirrorDuration > 0 && _mirrorAge < _mirrorDuration;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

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
        Projectile.timeLeft = MaxLifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    private static float SmoothCircularEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float sInOut = t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2.2f) * 0.5f;
        float snapOut = 1f - MathF.Pow(1f - t, 3.0f);
        return MathHelper.Lerp(sInOut, snapOut, 0.44f);
    }

    public override bool? CanDamage()
    {
        if (!IsSwinging)
            return false;
        float t = _mirrorAge / (float)_mirrorDuration;
        return (t >= 0.08f && t <= 0.94f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsSwinging)
            return false;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= _mirrorReach * _mirrorReach;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Точно 50% урона от соответствующего шага комбо игрока!
        float stepMult = _mirrorStep switch
        {
            0 => 1.02f,
            1 => 1.12f,
            2 => 0.78f,
            _ => _mirrorSecondTickReset ? 1.85f : 0.95f
        };
        modifiers.SourceDamage *= 0.50f * stepMult;
        modifiers.ArmorPenetration += _mirrorStep == 3 ? 64 : 42;
        if (_mirrorStep == 3 && _mirrorSecondTickReset)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<PoltergeistSeverance>());
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();
            pp.AddSoulCharges(1);
            pp.TriggerBladeHitFlash(0.65f);

            if (_mirrorStep == 3 && _mirrorSecondTickReset && !_soulsProccedThisSwing && Projectile.owner == Main.myPlayer)
            {
                _soulsProccedThisSwing = true;
                int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.55f));
                for (int s = 0; s < 3; s++)
                {
                    float a = _mirrorAimAng + (s - 1) * 0.85f + MathHelper.Pi;
                    float sPhase = _phase01 >= 0.95f ? 1f : (s % 2 == 0 ? 0f : 1f);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, a.ToRotationVector2() * 14f, ModContent.ProjectileType<PoltergeistHomingSoul>(), soulDmg, 4f, Projectile.owner, ai0: sPhase);
                }
                int manaGain = Math.Min(10, Math.Max(0, owner.statManaMax2 - owner.statMana));
                if (manaGain > 0)
                {
                    owner.statMana += manaGain;
                    owner.ManaEffect(manaGain);
                }
            }
        }

        if (!Main.dedServ)
            PoltergeistAfterglowSystem.EmitHitImpact(target.Center, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX), 0.72f, _phase01, hit.Crit || (_mirrorStep == 3 && _mirrorSecondTickReset));
    }

    private void HandoffMirrorSlashToDissolve()
    {
        if (Main.dedServ || _mirrorAge < 3 || _mirrorSweptRad < 0.25f)
            return;

        bool isDualPlane = _mirrorStep >= 2;
        float maxArc = isDualPlane ? 5.85f : 4.65f;
        float handoffArc = Math.Clamp(_mirrorSweptRad * 0.94f, 0.50f, maxArc);
        float secPhase = _phase01 >= 0.95f ? 1.0f : (1.0f - _phase01);

        PoltergeistAfterglowSystem.EmitSlash(
            Projectile.Center, _mirrorReach, _mirrorBladeAng, _mirrorSwingDir,
            handoffArc, _mirrorPlaneRot, _mirrorScaleY, _phase01,
            opacity: 0.86f * GhostSlashVisibility, maxAge: 28, seedOverride: _mirrorSeed
        );
        PoltergeistAfterglowSystem.EmitSlash(
            Projectile.Center, _mirrorReach * 0.92f, _mirrorBladeAng + MathHelper.Pi, _mirrorSwingDir,
            Math.Clamp(handoffArc * 0.85f, 0.50f, maxArc),
            isDualPlane ? _mirrorPlaneRot2 : _mirrorPlaneRot,
            isDualPlane ? _mirrorScaleY2 : _mirrorScaleY,
            secPhase, opacity: 0.82f * GhostSlashVisibility, maxAge: 28, seedOverride: _mirrorSeed + 7.1f
        );
    }

    public void RelocateTo(Vector2 newAnchorWorld)
    {
        if (_relocatedOnce)
            return;
        _relocatedOnce = true;

        Vector2 oldPos = Projectile.Center;
        _anchorWorld = newAnchorWorld;
        Projectile.Center = newAnchorWorld;

        PoltergeistAfterglowSystem.EmitSoulChain(oldPos, newAnchorWorld, _phase01, 24);
        PoltergeistAfterglowSystem.EmitSpectralWave(oldPos, (newAnchorWorld - oldPos).SafeNormalize(Vector2.UnitX), -2.5f, 16f, 110f, _phase01, 16);
        PoltergeistAfterglowSystem.EmitSpectralWave(newAnchorWorld, (newAnchorWorld - oldPos).SafeNormalize(Vector2.UnitX), 2.5f, 20f, 145f, _phase01, 20);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.92f }, newAnchorWorld);
            EffectDrawing.SpawnPoltergeistBurst(newAnchorWorld, _phase01, 18, 4.5f, 16f);
            CombatText.NewText(Projectile.Hitbox, _phase01 >= 0.95f ? BloodCrimson : SpectralCyan, "✦ TWIN RELOCATED ✦", dramatic: false);
        }
    }

    public void TriggerMirrorSlash(int comboStep, float playerReachPx, float phase01, int durationTicks)
    {
        // Если прошлый удар ещё не успел передать шлейф в распад — передаём его чисто
        if (IsSwinging)
            HandoffMirrorSlashToDissolve();

        _phase01 = phase01;
        _mirrorStep = comboStep;
        _mirrorDuration = Math.Max(8, durationTicks);
        _mirrorAge = 0;
        _mirrorSweptRad = 0f;
        _mirrorSecondTickReset = false;
        _soulsProccedThisSwing = false;
        _mirrorSeed = Main.rand.NextFloat(0f, 100f);

        // Радиус поражения на 40% меньше (0.60x от радиуса игрока!)
        _mirrorReach = playerReachPx * 0.60f;

        // Атакует строго в ближайшую цель с приоритетом БОССА!
        NPC? tgt = FindNearestBossPriorityTarget(Projectile.Center, 1600f);
        _mirrorAimAng = tgt != null ? (tgt.Center - Projectile.Center).ToRotation() : _spinRot;
        int f = MathF.Cos(_mirrorAimAng) >= 0f ? 1 : -1;

        // Повторяет точную 4-шаговую геометрию оригинальной глефы!
        switch (comboStep)
        {
            case 0:
                _mirrorSwingDir = f;
                _mirrorPlaneRot = _mirrorAimAng + 0.26f * f;
                _mirrorScaleY = 0.56f;
                _mirrorStartAng = _mirrorAimAng - 2.25f * f;
                _mirrorTotalSpan = 4.71f;
                break;
            case 1:
                _mirrorSwingDir = -f;
                _mirrorPlaneRot = _mirrorAimAng - 0.28f * f;
                _mirrorScaleY = 0.60f;
                _mirrorStartAng = _mirrorAimAng + 2.35f * f;
                _mirrorTotalSpan = 5.24f;
                break;
            case 2:
                _mirrorSwingDir = f;
                _mirrorPlaneRot = _mirrorAimAng + 0.48f * f;
                _mirrorPlaneRot2 = _mirrorAimAng - 0.48f * f;
                _mirrorScaleY = 0.54f;
                _mirrorScaleY2 = 0.54f;
                _mirrorStartAng = _mirrorAimAng - 2.45f * f;
                _mirrorTotalSpan = MathHelper.TwoPi * 0.98f;
                break;
            default:
                _mirrorSwingDir = f;
                _mirrorPlaneRot = _mirrorAimAng + 0.14f * f;
                _mirrorPlaneRot2 = _mirrorAimAng - 0.44f * f;
                _mirrorScaleY = 0.50f;
                _mirrorScaleY2 = 0.72f;
                _mirrorStartAng = _mirrorAimAng - 2.55f * f;
                _mirrorTotalSpan = MathHelper.TwoPi * 1.50f;
                break;
        }
        _mirrorBladeAng = _mirrorStartAng;
        Projectile.ResetLocalNPCHitImmunity();

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.30f, Volume = 0.64f }, Projectile.Center);
    }

    private static NPC? FindNearestBossPriorityTarget(Vector2 fromWorld, float maxRange)
    {
        float maxSq = maxRange * maxRange;
        NPC? bestBoss = null;
        float bestBossSq = maxSq;
        NPC? bestEnemy = null;
        float bestEnemySq = maxSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, n.Center);
            if (dSq > maxSq)
                continue;

            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type];
            if (isBoss)
            {
                if (dSq < bestBossSq) { bestBossSq = dSq; bestBoss = n; }
            }
            else if (dSq < bestEnemySq)
            {
                bestEnemySq = dSq; bestEnemy = n;
            }
        }
        return bestBoss ?? bestEnemy;
    }

    public void DetonateNow()
    {
        if (_detonated)
            return;
        _detonated = true;

        Player owner = Main.player[Projectile.owner];
        int charges = owner.active ? owner.GetModPlayer<PoltergeistSeverancePlayer>().ConsumeAllSoulCharges() : 0;
        float mult = 3.60f + charges * 0.25f;
        int boomDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * mult));
        Vector2 c = Projectile.Center;

        const float boomRadSq = 480f * 480f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            Vector2 near = Vector2.Clamp(c, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, c) <= boomRadSq)
            {
                n.SimpleStrikeNPC(boomDmg, n.Center.X >= c.X ? 1 : -1, crit: true, knockBack: 8f, damageType: DamageClass.Melee);
                PoltergeistAfterglowSystem.EmitHitImpact(n.Center, (n.Center - c).SafeNormalize(Vector2.UnitX), 1.15f, _phase01, isCrit: true);
            }
        }

        if (owner.active && !owner.dead)
        {
            int heal = Math.Min(35, Math.Max(0, owner.statLifeMax2 - owner.statLife));
            if (heal > 0)
            {
                owner.statLife += heal;
                owner.HealEffect(heal);
            }
        }

        if (Projectile.owner == Main.myPlayer)
        {
            int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.35f));
            for (int s = 0; s < 4; s++)
            {
                float a = (s / 4f) * MathHelper.TwoPi + 0.4f;
                float sPhase = _phase01 >= 0.95f ? 1f : (s % 2 == 0 ? 0f : 1f);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), c, a.ToRotationVector2() * 14f, ModContent.ProjectileType<PoltergeistHomingSoul>(), soulDmg, 4f, Projectile.owner, ai0: sPhase);
            }
        }

        PoltergeistAfterglowSystem.EmitSlash(c, 480f, 0.2f, 1, 5.95f, 0.1f, 0.46f, _phase01, 0.94f, 34);
        PoltergeistAfterglowSystem.EmitSpectralWave(c, Vector2.UnitY, 0f, 26f, 280f, _phase01, 24);
        PoltergeistAfterglowSystem.EmitSpectralWave(c, Vector2.UnitX, 0f, 20f, 220f, _phase01 >= 0.95f ? 1f : (1f - _phase01), 22);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.0f }, c);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.15f, Volume = 0.92f }, c);
            EffectDrawing.SpawnPoltergeistBurst(c, _phase01, 34, 6f, 25f);
            if (Projectile.owner == Main.myPlayer)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(c, Vector2.UnitY, 10.5f, 12f, 12, 1800f));
        }

        Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (IsSwinging)
            HandoffMirrorSlashToDissolve();
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();
        _phase01 = pp.Phase01;

        if (!_anchorInited)
        {
            _anchorInited = true;
            _anchorWorld = Projectile.Center;
        }

        _age++;

        if (IsSwinging)
        {
            _mirrorAge++;
            float t = MathHelper.Clamp(_mirrorAge / (float)_mirrorDuration, 0f, 1f);
            if (!_mirrorSecondTickReset && ((_mirrorStep == 2 && t >= 0.42f) || (_mirrorStep == 3 && t >= 0.48f)))
            {
                _mirrorSecondTickReset = true;
                Projectile.ResetLocalNPCHitImmunity();
            }

            float ease = SmoothCircularEase(t);
            _mirrorSweptRad = _mirrorTotalSpan * ease;
            _mirrorBladeAng = _mirrorStartAng + _mirrorSwingDir * _mirrorSweptRad;

            float visAng = MathF.Atan2(MathF.Sin(_mirrorBladeAng - _mirrorPlaneRot) * _mirrorScaleY, MathF.Cos(_mirrorBladeAng - _mirrorPlaneRot)) + _mirrorPlaneRot;
            _spinRot = PoltergeistSeverance.ComputeGlaiveDrawRot(visAng, flipVertically: false);

            if (_mirrorAge >= _mirrorDuration)
            {
                HandoffMirrorSlashToDissolve();
                _mirrorDuration = 0;
            }
        }
        else
        {
            _spinRot += 0.08f;
        }

        // Фантом привязан к `_anchorWorld` и может смещаться строго до 50px вокруг этой точки в сторону цели!
        NPC? tgt = FindNearestBossPriorityTarget(_anchorWorld, 1600f);
        Vector2 desiredOffset;
        if (tgt != null)
        {
            Vector2 toTgt = tgt.Center - _anchorWorld;
            float dist = toTgt.Length();
            desiredOffset = dist > 4f ? (toTgt / dist) * MathF.Min(MaxAnchorDriftPx, dist * 0.42f) : Vector2.Zero;
            desiredOffset += new Vector2(0f, MathF.Sin(_age * 0.10f) * 10f);
        }
        else
        {
            desiredOffset = new Vector2(MathF.Cos(_age * 0.06f) * 24f, MathF.Sin(_age * 0.09f) * 18f);
        }

        if (desiredOffset.Length() > MaxAnchorDriftPx)
            desiredOffset = Vector2.Normalize(desiredOffset) * MaxAnchorDriftPx;

        Vector2 wantPos = _anchorWorld + desiredOffset;
        Projectile.Center = Vector2.Lerp(Projectile.Center, wantPos, 0.18f);

        Vector2 curOff = Projectile.Center - _anchorWorld;
        if (curOff.LengthSquared() > MaxAnchorDriftPx * MaxAnchorDriftPx)
            Projectile.Center = _anchorWorld + Vector2.Normalize(curOff) * MaxAnchorDriftPx;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, _phase01 >= 0.95f ? new Vector3(1.0f, 0.20f, 0.32f) : new Vector3(0.24f, 0.90f, 1.0f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    _phase01 >= 0.95f ? EffectDrawing.PoltergeistCrimsonEmberParticle : EffectDrawing.PoltergeistCyanEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(22f, 22f),
                    new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-3.5f, -0.8f)),
                    0.78f, 18
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float fade = Math.Clamp(_age / 10f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        bool pureRed = _phase01 >= 0.95f;
        Color pri = pureRed ? BloodCrimson : SpectralCyan;
        Color sec = pureRed ? BloodFlare : BloodCrimson;

        // 1. Деликатное 50px кольцо-якорь + призрачное тело и глефа фантома
        EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _anchorWorld, MaxAnchorDriftPx, time * 2.4f, 0f, 0.52f, 0f, pri * (0.45f * fade), additive: true);
        EffectDrawing.DrawPoltergeistWraithAura(sb, Projectile.Center, 132f, time * 2.2f, _phase01, 0.85f, 0.78f * fade, Projectile.identity * 4.1f);
        EffectDrawing.DrawSapphireRays(sb, Projectile.Center - Main.screenPosition, 108f * fade, time * 4.2f, AbyssDark, pri, GhostWhite, 0.62f * fade, 1.50f, 0.16f);

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PoltergeistSeverance>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PoltergeistSeverance.GlowAssetPath).Value;
        Vector2 orig = PoltergeistSeverance.CenterGrip;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        sb.Draw(tex, scr, null, pri * (0.54f * fade), _spinRot, orig, 0.52f, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(pri, 2.20f * fade), _spinRot, orig, 0.52f, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(sec, 0.95f * fade), _spinRot, orig, 0.52f, SpriteEffects.None, 0f);

        // 2. ПОЛНОЦЕННЫЙ АКТИВНЫЙ ШЛЕЙФ ФАНТОМА (как у оригинала, но с призрачной видимостью GhostSlashVisibility = 0.64!)
        if (IsSwinging && _mirrorAge > 0)
        {
            float t = MathHelper.Clamp(_mirrorAge / (float)_mirrorDuration, 0f, 1f);
            float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);
            float sweptVis = Math.Clamp((_mirrorSweptRad - 0.14f) / 0.45f, 0f, 1f);

            if (sweptVis > 0.02f)
            {
                bool isDualPlane = _mirrorStep >= 2;
                float maxArc = isDualPlane ? 5.85f : 4.65f;
                float dynArc = Math.Clamp(_mirrorSweptRad * 0.94f, 0.30f, maxArc);
                float secPhase = pureRed ? 1.0f : (1.0f - _phase01);
                float opBase = env * sweptVis * fade * GhostSlashVisibility;

                // Главный конец глефы фантома
                EffectDrawing.DrawPoltergeistFlameSlash(
                    sb, Projectile.Center, _mirrorReach, _mirrorBladeAng, _mirrorSwingDir,
                    dynArc, _mirrorPlaneRot, _mirrorScaleY, opBase * 0.96f, _phase01,
                    _mirrorStep == 3 ? 1.0f : 0.86f, _mirrorSeed
                );

                // Противоположный конец (+180°) глефы фантома
                EffectDrawing.DrawPoltergeistFlameSlash(
                    sb, Projectile.Center, _mirrorReach * 0.92f, _mirrorBladeAng + MathHelper.Pi, _mirrorSwingDir,
                    Math.Clamp(dynArc * 0.85f, 0.30f, maxArc),
                    isDualPlane ? _mirrorPlaneRot2 : _mirrorPlaneRot,
                    isDualPlane ? _mirrorScaleY2 : _mirrorScaleY,
                    opBase * 0.92f, secPhase, 0.92f, _mirrorSeed + 7.1f
                );

                // Чёткие призрачные искры на обоих остриях дуги фантома
                float la = _mirrorBladeAng - _mirrorPlaneRot;
                Vector2 tipA = Projectile.Center + new Vector2(MathF.Cos(la) * (_mirrorReach * 0.93f), MathF.Sin(la) * (_mirrorReach * 0.93f) * _mirrorScaleY).RotatedBy(_mirrorPlaneRot);
                Vector2 tipB = Projectile.Center - new Vector2(MathF.Cos(la) * (_mirrorReach * 0.88f), MathF.Sin(la) * (_mirrorReach * 0.88f) * _mirrorScaleY).RotatedBy(_mirrorPlaneRot);
                EffectDrawing.DrawSharpCrossFlare(tipA - Main.screenPosition, _mirrorBladeAng, 0.18f, (_mirrorStep == 3 ? 210f : 145f) * env * sweptVis, 11f, AbyssDark, pri, GhostWhite, 0.85f * opBase, 0.58f);
                EffectDrawing.DrawSharpCrossFlare(tipB - Main.screenPosition, _mirrorBladeAng + MathHelper.Pi, 0.18f, (_mirrorStep == 3 ? 185f : 125f) * env * sweptVis, 10f, AbyssDark, sec, GhostWhite, 0.80f * opBase, 0.54f);
            }
        }

        return false;
    }
}

/// <summary>
/// ЛКМ Poltergeist Severance — плавная 4-шаговая круговая хореография двусторонней глефы (БЕЗ выпадов и рывков!):
/// Оба конца глефы одновременно режут пространство встречными цианово-алыми дугами эктоплазменного огня:
/// 0: Twin-End Orbital Sweep (270°, 430px / 515px в Ectoplasm);
/// 1: Reverse Phantom Flourish (300°, 455px / 545px в Ectoplasm);
/// 2: Double-Bladed Figure-8 (360° двухплоскостная вертушка, 2 тика урона, 480px);
/// 3: Polterghast 540° Soul-Sever (540° вихрь жнеца, 2 тика + крит + 3 самонаводящихся духа + 20 маны!).
/// </summary>
public sealed class PoltergeistComboHoldout : ModProjectile
{
    public override string Texture => PoltergeistSeverance.AssetPath;

    private static readonly Color AbyssDark = new(6, 10, 18);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);
    private static readonly Color GhostWhite = new(242, 252, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..3
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private bool IsFigure8 => ComboStep == 2;
    private bool IsFinale540 => ComboStep == 3;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _totalSpan;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _planeRot2;
    private float _scaleY = 0.54f;
    private float _scaleY2 = 0.54f;
    private float _phase01;
    private bool _isBloodrage;
    private bool _secondTickReset;
    private bool _soulsSpawned;
    private float _prevExitAng;
    private bool _hasPrevBlend;
    private float _lastVisAng;

    private float ReachPx
    {
        get
        {
            float baseR = ComboStep switch
            {
                0 => 425f,
                1 => 450f,
                2 => 475f,
                _ => 535f
            };
            // В красной фазе Bloodrage дальность поражения на 10% меньше базы; в Ectoplasm +18%!
            return _isBloodrage ? (baseR * 0.90f) : (baseR * 1.18f);
        }
    }

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsFinale540 ? 14f : (ReachPx * 0.12f));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1850;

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
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.94f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsFigure8 || IsFinale540)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.54f, _scaleY + 0.16f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = ComboStep switch
        {
            0 => 1.02f,
            1 => 1.12f,
            2 => 0.78f, // 2 тика Figure-8 -> 1.56x
            _ => _secondTickReset ? 1.85f : 0.95f // 540° Soul-Sever: 2 тика -> 2.80x!
        };
        // +15% урон в Bloodrage уже применён к Player.GetDamage(Melee) в PostUpdateEquips!
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += IsFinale540 ? 64 : 42;
        if (IsFinale540 && _secondTickReset)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = ComboStep switch { 0 => 0.56f, 1 => 0.64f, 2 => 0.74f, _ => _secondTickReset ? 1.04f : 0.78f };

        if (owner.active)
        {
            var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();
            pp.TriggerBladeHitFlash(pwr);
            pp.AddSoulCharges(1);

            if (IsFinale540 && _secondTickReset && !_soulsSpawned && Projectile.owner == Main.myPlayer)
            {
                _soulsSpawned = true;
                int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.10f));
                for (int s = 0; s < 3; s++)
                {
                    float a = _aimAngle + (s - 1) * 0.85f + MathHelper.Pi;
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, a.ToRotationVector2() * 14f, ModContent.ProjectileType<PoltergeistHomingSoul>(), soulDmg, 4f, Projectile.owner, ai0: _isBloodrage ? 1f : (s % 2 == 0 ? 0f : 1f));
                }
                int manaGain = Math.Min(20, Math.Max(0, owner.statManaMax2 - owner.statMana));
                if (manaGain > 0)
                {
                    owner.statMana += manaGain;
                    owner.ManaEffect(manaGain);
                }
            }
        }

        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            PoltergeistAfterglowSystem.EmitHitImpact(target.Center, hitDir, pwr, _phase01, hit.Crit || (IsFinale540 && _secondTickReset));
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PoltergeistSeverancePlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active)
            return;

        Vector2 piv = GetPivot(owner);
        float maxArc = ComboStep >= 2 ? 5.85f : 4.65f;
        float handoffArc = Math.Clamp(_sweptRad * 0.94f, 0.50f, maxArc);

        // Главный конец глефы + противоположный (180°) конец глефы оставляют парный распадающийся шлейф!
        PoltergeistAfterglowSystem.EmitSlash(piv, ReachPx, _bladeAng, _swingDir, handoffArc, _planeRot, _scaleY, _phase01, 0.88f, 32, Projectile.identity * 4.3f + ComboStep * 7.1f);
        PoltergeistAfterglowSystem.EmitSlash(piv, ReachPx * 0.92f, _bladeAng + MathHelper.Pi, _swingDir, Math.Clamp(handoffArc * 0.85f, 0.50f, maxArc), IsFigure8 || IsFinale540 ? _planeRot2 : _planeRot, IsFigure8 || IsFinale540 ? _scaleY2 : _scaleY, _isBloodrage ? 1.0f : (1f - _phase01), 0.84f, 32, Projectile.identity * 11.3f + ComboStep * 3.1f);
    }

    private static float SmoothCircularEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float sInOut = t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2.2f) * 0.5f;
        float snapOut = 1f - MathF.Pow(1f - t, 3.0f);
        return MathHelper.Lerp(sInOut, snapOut, 0.44f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();

        if (_age == 0)
        {
            _isBloodrage = pp.IsBloodragePhase;
            _phase01 = pp.Phase01;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (pp.LastComboExitTicks > 0)
            {
                _hasPrevBlend = true;
                _prevExitAng = pp.LastComboExitAngle;
            }

            switch (ComboStep)
            {
                case 0: // 270° круговой орбитальный срез обоими концами глефы
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.26f * _facing;
                    _scaleY = 0.56f;
                    _startAng = _aimAngle - 2.25f * _facing;
                    _totalSpan = 4.71f;
                    break;
                case 1: // 300° плавный обратный восходящий круговой перехват
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.28f * _facing;
                    _scaleY = 0.60f;
                    _startAng = _aimAngle + 2.35f * _facing;
                    _totalSpan = 5.24f;
                    break;
                case 2: // 360° Double-Bladed Figure-8 (двухплоскостная вертушка!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.48f * _facing;
                    _planeRot2 = _aimAngle - 0.48f * _facing;
                    _scaleY = 0.54f;
                    _scaleY2 = 0.54f;
                    _startAng = _aimAngle - 2.45f * _facing;
                    _totalSpan = MathHelper.TwoPi * 0.98f;
                    break;
                default: // 540° Polterghast Soul-Sever (полутораоборотный двухплоскостной вихрь!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.14f * _facing;
                    _planeRot2 = _aimAngle - 0.44f * _facing;
                    _scaleY = 0.50f;
                    _scaleY2 = 0.72f;
                    _startAng = _aimAngle - 2.55f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.50f;
                    break;
            }

            if (ComboStep >= 2)
                pp.ReportBladeRaysBoost(IsFinale540 ? 1.05f : 0.76f, DurationTicks);

            // Уведомляем активного Призрачного Двойника, чтобы он синхронно отзеркалил удар!
            pp.NotifyTwinMirrorSwing(ComboStep, ReachPx, _phase01, DurationTicks);

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.10f, 1 => 0.18f, 2 => 0.26f, _ => -0.14f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.94f }, owner.MountedCenter);
                Color waveCol = _isBloodrage ? BloodCrimson : SpectralCyan;
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 24f, IsFinale540 ? 18 : 10, 11f, 38f, waveCol, GhostWhite, 0.88f, 6, 15, 1.18f, coneAngle: _aimAngle, coneSpread: 1.35f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_secondTickReset && ((IsFigure8 && t >= 0.42f) || (IsFinale540 && t >= 0.48f)))
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();
            if (IsFinale540 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f, Volume = 0.98f }, owner.MountedCenter);
        }

        float ease = SmoothCircularEase(t);
        _sweptRad = _totalSpan * ease;
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float rawVis = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float visAng = rawVis;
        if (_hasPrevBlend && _age <= 3)
        {
            float b01 = _age / 3f;
            float diff = MathHelper.WrapAngle(rawVis - _prevExitAng);
            visAng = _prevExitAng + diff * (b01 * b01 * (3f - 2f * b01));
        }
        _lastVisAng = visAng;

        float arm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.18f * _swingDir);

        bool flip = _facing < 0;
        float sc = IsFinale540 ? 0.62f : (ComboStep >= 2 ? 0.59f : 0.57f);
        pp.ReportActivePose(arm, visAng, flip, scale: sc, extendPx: MathF.Sin(t * MathHelper.Pi) * 8f);

        if (_age % 2 == 0)
        {
            pp.GetCurrentGlaivePose(out Vector2 hW, out float dR, out bool fl, out float dS);
            pp.RecordGlaiveAfterimage(hW, dR, fl, dS, ComboStep >= 2 ? 11 : 8);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);

        float sweptVis = Math.Clamp((_sweptRad - 0.14f) / 0.45f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float maxArc = ComboStep >= 2 ? 5.85f : 4.65f;
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.30f, maxArc);

        // 1. Основное лезвие (текущая фаза: Циан или Алый!)
        EffectDrawing.DrawPoltergeistFlameSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f, _phase01,
            IsFinale540 ? 1.0f : 0.85f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        // 2. Противоположное лезвие двусторонней глефы (+180°, контрастного цвета!)
        float secPlane = (IsFigure8 || IsFinale540) ? _planeRot2 : _planeRot;
        float secSy = (IsFigure8 || IsFinale540) ? _scaleY2 : _scaleY;
        EffectDrawing.DrawPoltergeistFlameSlash(
            Main.spriteBatch, pivot, ReachPx * 0.92f, _bladeAng + MathHelper.Pi, _swingDir,
            Math.Clamp(dynArc * 0.85f, 0.30f, maxArc), secPlane, secSy,
            env * sweptVis * 0.92f, _isBloodrage ? 1.0f : (1f - _phase01), 0.92f, Projectile.identity * 11.3f + ComboStep * 3.1f
        );

        // 3. Острые спектральные искры на обоих остриях глефы!
        float la = _bladeAng - _planeRot;
        Vector2 tipA = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        Vector2 tipB = pivot - new Vector2(MathF.Cos(la) * (ReachPx * 0.88f), MathF.Sin(la) * (ReachPx * 0.88f) * _scaleY).RotatedBy(_planeRot);
        Color pri = _isBloodrage ? BloodCrimson : SpectralCyan;
        Color sec = _isBloodrage ? new Color(255, 86, 56) : BloodCrimson;
        EffectDrawing.DrawSharpCrossFlare(tipA - Main.screenPosition, _bladeAng, 0.18f, (IsFinale540 ? 275f : 185f) * env * sweptVis, 14f, AbyssDark, pri, GhostWhite, 0.92f * env * sweptVis, 0.62f);
        EffectDrawing.DrawSharpCrossFlare(tipB - Main.screenPosition, _bladeAng + MathHelper.Pi, 0.18f, (IsFinale540 ? 245f : 160f) * env * sweptVis, 12f, AbyssDark, sec, GhostWhite, 0.88f * env * sweptVis, 0.58f);

        return false;
    }
}

/// <summary>
/// Исполняет зрелищные, насыщенные деталями боевые навыки Poltergeist Severance (v89_1 High-Octane Polish!):
/// - ModeSpectralChainReap (0):
///   * Взрывной старт с 2.5D shockwave назад + шквал parallaxNeedle;
///   * 16t `Arc-Weave` вращающийся рывок на 600px с оставляемыми на пути дугами лезвий и LIVE призрачными цепями
///     ко всем врагам в радиусе 420px вдоль траектории;
///   * Мгновенный стоп + 10t кульминация **CHAIN SNAP**: все опутанные враги синхронно взрываются столбами духовного
///     пламени (вторичный крит `1.85×` + `EmitSoulChainSnapBurst`), а со стопа вылетают 6 духов и двойной X-разрез!
/// - ModeWraithCyclone (1):
///   * `Arc-Weave` врыв к боссу -> 1.15с призрачного шторма: 3 разнонаклонных 3D-шлейфа до 560px + 2 орбитальные
///     призрачные глефы + гироскопические 2.5D кольца + пульсирующие `s_rays` + втягивающий вихрь частиц и залпы духов!
///   * Финал **SOUL SHATTER**: 2-слойный `BurningShockwave` (560px) + тройной крест шлейфов + 540px `CrossFlare` + `Fisheye`
///     -> безопасный анти-клип телепорт >=550px (+0.25с неуязвимости)!
/// </summary>
public sealed class PoltergeistSkillHoldout : ModProjectile
{
    public override string Texture => PoltergeistSeverance.AssetPath;

    public const int ModeSpectralChainReap = 0;
    public const int ModeWraithCyclone = 1;

    private const int ChainDashTicks = 16;
    private const int ChainSnapTick = 22;
    private const int ChainTotalTicks = 27;

    private const int CycloneApproachTicks = 12;
    private const int CycloneSpinTicks = 69;

    private static readonly Color AbyssDark = new(6, 10, 18);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 34, 72);
    private static readonly Color BloodFlare = new(255, 86, 56);
    private static readonly Color GhostWhite = new(242, 252, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile EctoplasmNovaWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = GhostWhite,
            MidColor = SpectralCyan,
            TrailColor = AbyssDark,
            StartRadiusPx = 32f,
            MaxRadiusPx = 560f,
            EdgeThicknessPx = 34f,
            TrailLengthPx = 165f,
            EdgeJaggednessPx = 24f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 7.4f,
            ExpandEasePower = 2.02f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile BloodrageNovaWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = new Color(255, 224, 228),
            MidColor = BloodCrimson,
            TrailColor = new Color(18, 3, 8),
            StartRadiusPx = 32f,
            MaxRadiusPx = 560f,
            EdgeThicknessPx = 34f,
            TrailLengthPx = 165f,
            EdgeJaggednessPx = 26f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 7.8f,
            ExpandEasePower = 2.00f
        };

    private int Mode => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _totalTicks = 27;
    private int _facing = 1;
    private float _phase01;
    private bool _pureBlood;
    private int _soulBonusCharges;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _dashMoveDir = Vector2.UnitX;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _bossCenter;
    private int _bossNpcIdx = -1;
    private Vector2[]? _weavePath;
    private float _spinAngle;
    private bool _didReturnWarp;
    private bool _didChainSnap;
    private bool _didCycloneBurst;
    private int _cycloneBurstAge = 99;
    private Vector2 _cycloneBurstPos;

    // Список врагов, опутанных цепями во время Chain-Reap (для взрывного Chain Snap!)
    private const int ChainedCap = 10;
    private readonly int[] _chainedNpcs = new int[ChainedCap];
    private int _chainedCount;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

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
        Projectile.timeLeft = 120;
    }

    public override bool ShouldUpdatePosition() => false;

    private static float EaseInDash(float t) => MathF.Pow(Math.Clamp(t, 0f, 1f), 1.92f);

    private void TryRegisterChainedNpc(int npcIdx, Vector2 fromWorld)
    {
        for (int i = 0; i < _chainedCount; i++)
            if (_chainedNpcs[i] == npcIdx)
                return;
        if (_chainedCount >= ChainedCap)
            return;

        _chainedNpcs[_chainedCount++] = npcIdx;
        if (!Main.dedServ && npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
            PoltergeistAfterglowSystem.EmitSoulChain(fromWorld, Main.npc[npcIdx].Center, _phase01, 28);
    }

    public override bool? CanDamage()
    {
        if (Mode == ModeSpectralChainReap)
            return (_age >= 1 && _age <= ChainDashTicks) ? null : false;
        return (_age >= CycloneApproachTicks && _age <= CycloneApproachTicks + CycloneSpinTicks) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float reachScale = _pureBlood ? 0.90f : 1.0f; // Красная форма: -10% дальность поражения!
        if (Mode == ModeSpectralChainReap)
        {
            float c = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _startWorld, owner.MountedCenter, 210f * reachScale, ref c))
                return true;
            Vector2 nearC = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            float rC = 300f * reachScale;
            return Vector2.DistanceSquared(nearC, owner.MountedCenter) <= rC * rC;
        }

        Vector2 nearV = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        float rV = 560f * reachScale;
        return Vector2.DistanceSquared(nearV, owner.MountedCenter) <= rV * rV;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Mode == ModeSpectralChainReap)
        {
            modifiers.SourceDamage *= 3.45f;
            modifiers.ArmorPenetration += 70;
            modifiers.SetCrit();
            return;
        }

        float chargeBoost = 1f + _soulBonusCharges * 0.06f;
        modifiers.SourceDamage *= 1.44f * chargeBoost;
        modifiers.ArmorPenetration += 78;
        if (_age >= CycloneApproachTicks + CycloneSpinTicks - 10)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();
            pp.TriggerBladeHitFlash(0.98f);
            if (Mode == ModeSpectralChainReap)
            {
                pp.AddSoulCharges(2);
                TryRegisterChainedNpc(target.whoAmI, owner.MountedCenter);
            }
        }

        if (!Main.dedServ)
            PoltergeistAfterglowSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(_dashMoveDir), 0.98f, _phase01, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PoltergeistSeverancePlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashMoveDir = _aimDir;
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _phase01 = pp.Phase01;
            _pureBlood = pp.IsBloodragePhase;

            NPC? prioBoss = CombatTargetingHelper.FindBossOrHighestHpTarget(_startWorld, 2000f);

            if (Mode == ModeSpectralChainReap)
            {
                _totalTicks = ChainTotalTicks;
                Vector2 rawEnd = _startWorld + _aimDir * 600f;
                _endWorld = ProjectileWeavePathfinder.IsSegmentTileClear(_startWorld, rawEnd, owner.width, owner.height)
                    ? rawEnd
                    : ProjectileWeavePathfinder.FindReachableArcWeaveDestination(owner, _startWorld, minDist: 480f, maxDist: 620f, preferredDir: _aimDir);
                _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                _dashMoveDir = _aimDir;
                _facing = _aimDir.X >= 0f ? 1 : -1;
                _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 82f);

                pp.KeepCombatProtection(fullImmuneTicks: ChainDashTicks + 12, contactImmuneTicks: ChainDashTicks + 12);
                pp.ReportBladeRaysBoost(1.10f, ChainTotalTicks);

                // Взрывной кинетический старт: двойной 2.5D shockwave НАЗАД + шквал parallaxNeedle + искры!
                PoltergeistAfterglowSystem.EmitSpectralWave(_startWorld - _aimDir * 10f, _aimDir, -4.6f, 24f, 185f, _phase01, 22);
                PoltergeistAfterglowSystem.EmitSpectralWave(_startWorld - _aimDir * 28f, _aimDir, -6.5f, 16f, 125f, _pureBlood ? 1f : (1f - _phase01), 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.98f }, _startWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.94f }, _startWorld);
                    Color pCol = _pureBlood ? BloodCrimson : SpectralCyan;
                    EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 24, 14f, 56f, pCol, GhostWhite, 0.87f, 8, 19, 1.44f, coneAngle: (-_aimDir).ToRotation(), coneSpread: 1.35f);
                    EffectDrawing.SpawnPoltergeistBurst(_startWorld, _phase01, 22, 6f, 20f);
                }
            }
            else
            {
                _totalTicks = CycloneApproachTicks + CycloneSpinTicks + 18; // +18t для завершения BurningShockwave!
                _soulBonusCharges = pp.ConsumeAllSoulCharges();
                if (prioBoss != null)
                {
                    _bossNpcIdx = prioBoss.whoAmI;
                    _bossCenter = prioBoss.Center;
                }
                else
                {
                    _bossCenter = _startWorld + _aimDir * 360f;
                }

                _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, _bossCenter)
                    ? _bossCenter
                    : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, _bossCenter);
                _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                _dashMoveDir = _aimDir;
                _facing = _aimDir.X >= 0f ? 1 : -1;
                _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 10, 68f);

                pp.KeepCombatProtection(fullImmuneTicks: CycloneApproachTicks + CycloneSpinTicks + 15, contactImmuneTicks: CycloneApproachTicks + CycloneSpinTicks + 15);
                pp.ReportBladeRaysBoost(1.18f, CycloneApproachTicks + CycloneSpinTicks);

                PoltergeistAfterglowSystem.EmitSpectralWave(_startWorld - _aimDir * 10f, _aimDir, -4.6f, 26f, 190f, _phase01, 22);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 1.0f }, _startWorld);
                    Color pCol = _pureBlood ? BloodCrimson : SpectralCyan;
                    EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 24, 14f, 54f, pCol, GhostWhite, 0.87f, 8, 18, 1.42f, coneAngle: (-_aimDir).ToRotation(), coneSpread: 1.40f);
                    if (Projectile.owner == Main.myPlayer)
                        CombatText.NewText(owner.Hitbox, pCol, "✦ WRAITH CYCLONE ✦", dramatic: true);
                }
            }

            Projectile.timeLeft = _totalTicks + 6;
        }

        _age++;
        _cycloneBurstAge++;
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        pp.KeepWraithAfterimages(8);

        float secPhase = _pureBlood ? 1.0f : (1.0f - _phase01);
        Color priCol = _pureBlood ? BloodCrimson : SpectralCyan;
        Color secCol = _pureBlood ? BloodFlare : BloodCrimson;

        // =========================================================================
        // НАВЫК 2: HIGH-OCTANE SPECTRAL CHAIN-REAP + CHAIN SNAP CLIMAX!
        // =========================================================================
        if (Mode == ModeSpectralChainReap)
        {
            if (_age <= ChainDashTicks)
            {
                bool isEnd = _age == ChainDashTicks;
                float u = isEnd ? 1f : EaseInDash(MathHelper.Clamp(_age / (float)ChainDashTicks, 0f, 1f));
                Vector2 want = isEnd ? _endWorld : ProjectileWeavePathfinder.SamplePath(_weavePath!, u);
                Vector2 delta = want - owner.MountedCenter;
                if (delta.LengthSquared() > 1f)
                    _dashMoveDir = Vector2.Normalize(delta);

                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
                pp.KeepWraithDashForm(_dashMoveDir, 3);
                _spinAngle += _facing * 0.62f;

                // Автоматически выстреливаем призрачные цепи во всех врагов в радиусе 420px по пути рывка!
                const float tetherRadSq = 420f * 420f;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                        continue;
                    if (Vector2.DistanceSquared(owner.MountedCenter, n.Center) <= tetherRadSq)
                        TryRegisterChainedNpc(i, owner.MountedCenter);
                }

                // Драйвовые детали в полёте: оставляемые дуги лезвий каждые 4t + веер parallaxNeedle назад + 2.5D shockwaves!
                if (!isEnd && !Main.dedServ)
                {
                    if (_age % 2 == 0)
                        EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 10, 13f, 50f, _age % 4 == 0 ? priCol : secCol, GhostWhite, 0.87f, 6, 16, 1.34f, coneAngle: (-_dashMoveDir).ToRotation(), coneSpread: 1.55f);
                    if (_age % 3 == 0)
                        PoltergeistAfterglowSystem.EmitSpectralWave(owner.MountedCenter, _dashMoveDir, -2.0f, 18f, 112f, _age % 6 == 0 ? secPhase : _phase01, 16);
                    if (_age % 4 == 0)
                        PoltergeistAfterglowSystem.EmitSlash(owner.MountedCenter, 310f, _spinAngle, _facing, 3.8f, _dashMoveDir.ToRotation() + 0.35f * _facing, 0.44f, _age % 8 == 0 ? secPhase : _phase01, 0.88f, 24);
                }

                if (isEnd)
                {
                    // Мощный тормозной стоп с двойным 2.5D shockwave вперёд + парный X-шлейф + 6 духов!
                    PoltergeistAfterglowSystem.EmitSpectralWave(owner.MountedCenter + _dashMoveDir * 14f, _dashMoveDir, 4.4f, 28f, 225f, _phase01, 24);
                    PoltergeistAfterglowSystem.EmitSpectralWave(owner.MountedCenter + _dashMoveDir * 32f, _dashMoveDir, 6.4f, 18f, 155f, secPhase, 20);
                    PoltergeistAfterglowSystem.EmitSlash(owner.MountedCenter, 445f, _spinAngle, _facing, 4.85f, _dashMoveDir.ToRotation() + 0.25f * _facing, 0.46f, _phase01, 0.94f, 34);
                    PoltergeistAfterglowSystem.EmitSlash(owner.MountedCenter, 425f, _spinAngle + MathHelper.Pi, -_facing, 4.75f, _dashMoveDir.ToRotation() - 0.25f * _facing, 0.46f, secPhase, 0.92f, 34);

                    if (Projectile.owner == Main.myPlayer)
                    {
                        int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.25f));
                        for (int s = 0; s < 6; s++)
                        {
                            float a = (s / 6f) * MathHelper.TwoPi + 0.25f;
                            Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, a.ToRotationVector2() * 15f, ModContent.ProjectileType<PoltergeistHomingSoul>(), soulDmg, 4f, Projectile.owner, ai0: s % 2 == 0 ? _phase01 : secPhase);
                        }
                    }
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f, Volume = 1.0f }, owner.MountedCenter);
                        EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 26, 15f, 62f, priCol, GhostWhite, 0.87f, 8, 19, 1.48f, coneAngle: _dashMoveDir.ToRotation(), coneSpread: 1.20f);
                        EffectDrawing.SpawnPoltergeistBurst(owner.MountedCenter, _phase01, 28, 6f, 24f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, _dashMoveDir, 7.5f, 12f, 9, 1500f));
                    }
                }
            }
            else
            {
                owner.velocity = Vector2.Zero;
                // ВЗРЫВНАЯ ЖАТВА ЦЕПЕЙ (`Chain Snap`) на 22-м тике — все опутанные враги синхронно детонируют!
                if (!_didChainSnap && _age >= ChainSnapTick)
                {
                    _didChainSnap = true;
                    int snapDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.85f));
                    bool anySnapped = false;
                    for (int i = 0; i < _chainedCount; i++)
                    {
                        int nIdx = _chainedNpcs[i];
                        if (nIdx < 0 || nIdx >= Main.maxNPCs) continue;
                        NPC n = Main.npc[nIdx];
                        if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0) continue;

                        anySnapped = true;
                        n.SimpleStrikeNPC(snapDmg, n.Center.X >= owner.MountedCenter.X ? 1 : -1, crit: true, knockBack: 6f, damageType: DamageClass.Melee);
                        PoltergeistAfterglowSystem.EmitSoulChainSnapBurst(n.Center, owner.MountedCenter, _phase01);
                    }
                    if (anySnapped && !Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.22f, Volume = 1.0f }, owner.MountedCenter);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 9.2f, 12f, 10, 1750f));
                    }
                }
            }
        }
        // =========================================================================
        // НАВЫК 4: HIGH-OCTANE WRAITH CYCLONE (3D VORTEX + ORBITING GLAIVES + SOUL SHATTER!)
        // =========================================================================
        else
        {
            if (_bossNpcIdx >= 0 && _bossNpcIdx < Main.maxNPCs && Main.npc[_bossNpcIdx].active)
                _bossCenter = Main.npc[_bossNpcIdx].Center;

            if (_age <= CycloneApproachTicks)
            {
                bool isArr = _age == CycloneApproachTicks;
                float u = isArr ? 1f : EaseInDash(MathHelper.Clamp(_age / (float)CycloneApproachTicks, 0f, 1f));
                Vector2 want = isArr ? _endWorld : ProjectileWeavePathfinder.SamplePath(_weavePath!, u);
                Vector2 delta = want - owner.MountedCenter;
                if (delta.LengthSquared() > 1f)
                    _dashMoveDir = Vector2.Normalize(delta);
                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
                pp.KeepWraithDashForm(_dashMoveDir, 3);
                if (!isArr && _age % 2 == 0 && !Main.dedServ)
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 9, 13f, 48f, priCol, GhostWhite, 0.87f, 6, 15, 1.32f, coneAngle: (-_dashMoveDir).ToRotation(), coneSpread: 1.50f);
            }
            else if (_age <= CycloneApproachTicks + CycloneSpinTicks)
            {
                int spinTick = _age - CycloneApproachTicks;
                _spinAngle += _facing * 0.56f;

                Vector2 followDelta = (_bossCenter - owner.MountedCenter) * 0.14f;
                if (followDelta.Length() > 18f)
                    followDelta = Vector2.Normalize(followDelta) * 18f;
                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, followDelta);

                // Непрерывный закручивающийся призрачный шторм частиц и игл вокруг циклона!
                if (!Main.dedServ && spinTick % 2 == 0)
                {
                    float aIn = _spinAngle * 1.4f + Main.rand.NextFloat(0f, MathHelper.TwoPi);
                    Vector2 rimPt = owner.MountedCenter + aIn.ToRotationVector2() * Main.rand.NextFloat(160f, 360f);
                    Vector2 tangent = new Vector2(-MathF.Sin(aIn), MathF.Cos(aIn)) * (_facing * 14f) + (owner.MountedCenter - rimPt) * 0.06f;
                    ParticleSystem.Spawn(
                        (spinTick % 4 == 0) ? EffectDrawing.PoltergeistCrimsonEmberParticle : (_pureBlood ? EffectDrawing.PoltergeistSoulNeedleParticle : EffectDrawing.PoltergeistCyanEmberParticle),
                        rimPt, tangent, Main.rand.NextFloat(0.95f, 1.65f), 18
                    );

                    if (spinTick % 4 == 0)
                        EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 8, 12f, 48f, spinTick % 8 == 0 ? priCol : secCol, GhostWhite, 0.87f, 6, 15, 1.30f);
                }

                // Каждые 8 тиков — мощный импульс вихря: сброс урона + гироскопические кольца + цепи к боссу + залпы духов!
                if (spinTick % 8 == 1)
                {
                    Projectile.ResetLocalNPCHitImmunity();
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f + (spinTick / 69f) * 0.44f, Volume = 0.90f }, owner.MountedCenter);

                    PoltergeistAfterglowSystem.EmitSpectralWave(owner.MountedCenter, Vector2.UnitY, 0f, 40f, 290f, (spinTick / 8) % 2 == 0 ? _phase01 : secPhase, 18);
                    PoltergeistAfterglowSystem.EmitSpectralWave(owner.MountedCenter, Vector2.UnitX, 0f, 30f, 240f, (spinTick / 8) % 2 == 0 ? secPhase : _phase01, 16);

                    if (Vector2.DistanceSquared(owner.MountedCenter, _bossCenter) < 520f * 520f)
                        PoltergeistAfterglowSystem.EmitSoulChain(owner.MountedCenter, _bossCenter + Main.rand.NextVector2Circular(40f, 40f), (spinTick / 8) % 2 == 0 ? _phase01 : secPhase, 16);

                    if (Projectile.owner == Main.myPlayer && spinTick % 12 == 1)
                    {
                        int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.20f));
                        for (int k = 0; k < 2; k++)
                        {
                            float sA = _spinAngle + k * MathHelper.Pi + Main.rand.NextFloat(-0.35f, 0.35f);
                            Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, sA.ToRotationVector2() * 17f, ModContent.ProjectileType<PoltergeistHomingSoul>(), soulDmg, 4f, Projectile.owner, ai0: k == 0 ? _phase01 : secPhase);
                        }
                    }
                }

                // ФИНАЛЬНЫЙ ВЗРЫВ SOUL SHATTER!
                if (spinTick == CycloneSpinTicks && !_didCycloneBurst)
                {
                    _didCycloneBurst = true;
                    _cycloneBurstAge = 0;
                    _cycloneBurstPos = owner.MountedCenter;

                    PoltergeistAfterglowSystem.EmitSlash(_cycloneBurstPos, 560f, _spinAngle, _facing, 5.95f, 0.14f, 0.44f, _phase01, 0.96f, 38);
                    PoltergeistAfterglowSystem.EmitSlash(_cycloneBurstPos, 540f, _spinAngle + MathHelper.Pi, -_facing, 5.95f, -0.36f, 0.54f, secPhase, 0.94f, 38);
                    PoltergeistAfterglowSystem.EmitSlash(_cycloneBurstPos, 510f, _spinAngle + MathHelper.PiOver2, _facing, 5.95f, 0.62f, 0.62f, _phase01, 0.90f, 36);
                    PoltergeistAfterglowSystem.EmitSpectralWave(_cycloneBurstPos, Vector2.UnitY, 0f, 40f, 360f, _phase01, 26);
                    PoltergeistAfterglowSystem.EmitSpectralWave(_cycloneBurstPos, Vector2.UnitX, 0f, 34f, 310f, secPhase, 24);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.24f, Volume = 1.0f }, _cycloneBurstPos);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.18f, Volume = 0.95f }, _cycloneBurstPos);
                        EffectDrawing.SpawnPoltergeistBurst(_cycloneBurstPos, _phase01, 44, 7f, 28f);
                        EffectDrawing.SpawnParallaxNeedleWave(_cycloneBurstPos, 36, 16f, 68f, priCol, GhostWhite, 0.87f, 9, 22, 1.56f);
                        if (Projectile.owner == Main.myPlayer)
                        {
                            WeaponScreenEffectSystem.TriggerFisheye(owner, _cycloneBurstPos, -0.38f, 0.88f, 0.16f, owner.HeldItem, 0.96f);
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_cycloneBurstPos, Vector2.UnitY, 13.0f, 12f, 14, 2000f));
                        }
                    }
                }
            }
            else if (!_didReturnWarp)
            {
                _didReturnWarp = true;
                Vector2 fromB = owner.MountedCenter;
                Vector2 away = (_startWorld - fromB).SafeNormalize(new Vector2(-_facing, -0.35f));
                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner, fromB, minDist: 550f, maxDist: 740f, preferredDir: away, avoidCenter: _bossCenter, minDistFromAvoid: 550f, requireClearPath: true
                );
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landedSafe);
                pp.KeepCombatProtection(fullImmuneTicks: 15, contactImmuneTicks: 15);
                PoltergeistAfterglowSystem.EmitSoulChain(fromB, landedSafe, _phase01, 26);
                PoltergeistAfterglowSystem.EmitSpectralWave(landedSafe, away, 3.0f, 22f, 185f, secPhase, 22);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.34f, Volume = 0.96f }, landedSafe);
                    EffectDrawing.SpawnPoltergeistBurst(landedSafe, _phase01, 18, 5f, 18f);
                }
            }
            else
            {
                owner.velocity = Vector2.Zero;
            }
        }

        // Обновляем позу глефы (пока не ушли в финальное догорание BurningShockwave после телепорта!)
        if (!_didReturnWarp)
        {
            float visAng = _spinAngle;
            float arm = visAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
            pp.ReportActivePose(arm, visAng, _facing < 0, scale: 0.62f);
        }
        Projectile.Center = owner.MountedCenter;

        if (_age >= _totalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float secPhase = _pureBlood ? 1.0f : (1.0f - _phase01);
        Color priCol = _pureBlood ? BloodCrimson : SpectralCyan;
        Color secCol = _pureBlood ? BloodFlare : BloodCrimson;

        // Взрывной BurningShockwave финала Wraith Cyclone!
        if (_didCycloneBurst && _cycloneBurstAge <= 18)
        {
            float ep = MathHelper.Clamp(_cycloneBurstAge / 18f, 0f, 1f);
            float ef = 1f - ep * ep;
            if (_pureBlood)
                EffectDrawing.DrawBurningShockwave(sb, _cycloneBurstPos, ep, in BloodrageNovaWave, opacity: 1.18f);
            else
                EffectDrawing.DrawBurningShockwave(sb, _cycloneBurstPos, ep, in EctoplasmNovaWave, opacity: 1.18f);

            Vector2 bScr = _cycloneBurstPos - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, bScr, MathHelper.Lerp(180f, 560f, ep), time * 5.8f, AbyssDark, priCol, GhostWhite, 1.18f * ef, 1.72f, 0.18f);
            EffectDrawing.DrawSharpCrossFlare(bScr, _spinAngle * 0.25f, ep, 540f, 24f, AbyssDark, secCol, GhostWhite, 0.98f * ef, 0.72f);
        }

        if (Mode == ModeWraithCyclone && _age > CycloneApproachTicks && _age <= CycloneApproachTicks + CycloneSpinTicks)
        {
            float st = MathHelper.Clamp((_age - CycloneApproachTicks) / (float)CycloneSpinTicks, 0f, 1f);
            float rad = MathHelper.Lerp(370f, 560f, MathF.Sin(st * MathHelper.Pi * 0.5f)) * (_pureBlood ? 0.90f : 1.0f);
            Vector2 c = owner.MountedCenter;

            // 1. ТРИ разнонаклонные 3D-плоскости вращающихся шлейфов!
            EffectDrawing.DrawPoltergeistFlameSlash(sb, c, rad, _spinAngle, _facing, 5.55f, 0.16f, 0.46f, 0.94f, _phase01, 1.0f, Projectile.identity * 4.3f);
            EffectDrawing.DrawPoltergeistFlameSlash(sb, c, rad * 0.92f, _spinAngle + MathHelper.Pi, -_facing, 5.35f, -0.38f, 0.54f, 0.92f, secPhase, 1.0f, Projectile.identity * 11.7f);
            EffectDrawing.DrawPoltergeistFlameSlash(sb, c, rad * 0.80f, -_spinAngle * 1.25f, _facing, 4.95f, 0.62f, 0.62f, 0.86f, _phase01, 0.95f, Projectile.identity * 19.3f);

            // 2. Вихревое ядро тумана + двойные пульсирующие s_rays в центре циклона!
            EffectDrawing.DrawPoltergeistWraithAura(sb, c, rad * 0.76f, _spinAngle * 0.6f, _phase01, 1.0f, 0.76f, Projectile.identity * 7.3f);
            Vector2 cScr = c - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, cScr, rad * 0.62f, time * 7.2f, AbyssDark, priCol, GhostWhite, 0.86f, 1.62f, 0.18f);
            EffectDrawing.DrawSapphireRays(sb, cScr, rad * 0.46f, -time * 8.4f, AbyssDark, secCol, GhostWhite, 0.76f, 1.50f, 0.16f);

            // 3. Две орбитальные призрачные копии-глефы, кружащиеся по ободу циклона!
            Texture2D tex = TextureAssets.Item[ItemType].Value;
            Texture2D glTex = EffectDrawing.Texture(PoltergeistSeverance.GlowAssetPath).Value;
            Vector2 gOrig = PoltergeistSeverance.CenterGrip;
            for (int k = 0; k < 2; k++)
            {
                float orbA = _spinAngle * 1.35f + k * MathHelper.Pi;
                Vector2 orbWorld = c + new Vector2(MathF.Cos(orbA) * (rad * 0.46f), MathF.Sin(orbA) * (rad * 0.28f));
                Vector2 orbScr = orbWorld - Main.screenPosition;
                float orbRot = orbA + time * 14f;
                Color oCol = k == 0 ? priCol : secCol;
                sb.Draw(tex, orbScr, null, oCol * 0.56f, orbRot, gOrig, 0.54f, SpriteEffects.None, 0f);
                sb.Draw(glTex, orbScr, null, EffectDrawing.Emission(oCol, 2.20f), orbRot, gOrig, 0.54f, SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}

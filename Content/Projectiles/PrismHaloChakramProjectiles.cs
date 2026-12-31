#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Стоящий на арене компактный экзо-чакрам (Навык 1 · до 3 шт., -15% радиус):
/// поддерживает плавную перестановку (`RepositionTo`) когда все заряды в КД!
/// </summary>
public sealed class ExoDeployedChakram : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int DeployedLifeTicks = 8 * 60;  // 8 сек длительность призмы!
    private const int RepositionExtendTicks = 81;  // +1.35 сек продления при перестановке!
    private const int MaxExtendedLifeTicks = 12 * 60;
    private const int FlightTrailCap = 16;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color RgbRed = new(255, 62, 118);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private readonly Vector2[] _flightTrail = new Vector2[FlightTrailCap];
    private int _flightTrailCount;

    private Vector2 _targetPos;
    private bool _inited;
    private bool _isLocked;
    private int _age;
    private int _stopGlitchTicks;
    private float _spinRot;
    private float _seed;

    public bool IsLockedInPlace => _isLocked;
    public ulong LastOrderTick { get; private set; }
    public Vector2 TargetAnchorPos => _inited ? _targetPos : Projectile.Center;
    public float BackdropGlitch01 => Math.Clamp(_stopGlitchTicks / 15f, 0f, 1f);
    public float BackdropFade01 => Math.Clamp(_age / 6f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 44;  // -15% радиуса поражения (было 52)
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = DeployedLifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _isLocked ? 0.85f : 1.25f;
        modifiers.ArmorPenetration += 72;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<PrismHaloChakram>());
        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX), 0.64f, hit.Crit);
    }

    /// <summary>
    /// Переставляет этот чакрам в новую точку курсора (если все заряды в КД — двигается самый давний!).
    /// </summary>
    public void RepositionTo(Vector2 newTargetWorld)
    {
        ExoChakramAfterglowSystem.EmitSciGridBurst(Projectile.Center, 58f, 155f, alertGold01: 0.45f, maxAge: 16);
        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, 130f, _spinRot, 12);

        _targetPos = newTargetWorld;
        _isLocked = false;
        _stopGlitchTicks = 10;
        _flightTrailCount = 0;
        LastOrderTick = Main.GameUpdateCount; // Циклим порядок, чтобы следующим двигался другой чакрам!
        Projectile.timeLeft = Math.Min(MaxExtendedLifeTicks, Projectile.timeLeft + RepositionExtendTicks); // +1.35 сек при перестановке!
        Projectile.ResetLocalNPCHitImmunity();
    }

    public void TriggerPrismGlitchFlash(int ticks = 14, float burstDiam = 155f)
    {
        _stopGlitchTicks = Math.Max(_stopGlitchTicks, ticks);
        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, burstDiam, _spinRot, ticks);
        ExoChakramAfterglowSystem.EmitSciGridBurst(Projectile.Center, 72f, burstDiam * 1.25f, alertGold01: 0.7f, maxAge: 18);
        if (!Main.dedServ)
            EffectDrawing.SpawnExoBurst(Projectile.Center, 12, 5.5f, 18f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!_inited)
        {
            _inited = true;
            _targetPos = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            _seed = Main.rand.NextFloat(0f, 100f);
            LastOrderTick = Main.GameUpdateCount;
            Projectile.timeLeft = DeployedLifeTicks;
        }

        _age++;
        if (_stopGlitchTicks > 0)
            _stopGlitchTicks--;

        if (!_isLocked)
        {
            Vector2 toTarget = _targetPos - Projectile.Center;
            float dist = toTarget.Length();
            float speed = 42.5f; // -15% скорость прожектайла!
            _spinRot += 0.58f;

            if (dist <= speed)
            {
                Projectile.Center = _targetPos;
                Projectile.velocity = Vector2.Zero;
                _isLocked = true;
                _stopGlitchTicks = 15;

                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, 145f, _spinRot, maxAge: 14);
                ExoChakramAfterglowSystem.EmitSciGridBurst(Projectile.Center, 62f, 185f, alertGold01: 0.35f, maxAge: 20);
                ExoChakramAfterglowSystem.EmitTechWave(Projectile.Center, Vector2.UnitY, 0f, 14f, 118f, isGold: true, maxAge: 16);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.44f, Volume = 0.88f }, Projectile.Center);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.82f }, Projectile.Center);
                    EffectDrawing.SpawnExoBurst(Projectile.Center, 16, 5f, 18f);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 11f, 40f, SciGreen, PrismWhite, 0.87f, 6, 14, 1.22f);
                }
            }
            else
            {
                Vector2 dir = toTarget / dist;
                Projectile.velocity = dir * speed;
                Projectile.Center += Projectile.velocity;

                int keep = Math.Min(_flightTrailCount, FlightTrailCap - 1);
                for (int i = keep; i > 0; i--)
                    _flightTrail[i] = _flightTrail[i - 1];
                _flightTrail[0] = Projectile.Center;
                _flightTrailCount = keep + 1;

                if (!Main.dedServ && _age % 2 == 0)
                {
                    Vector2 perp = new Vector2(-dir.Y, dir.X);
                    ParticleSystem.Spawn(
                        _age % 4 == 0 ? EffectDrawing.ExoEmeraldShardParticle : EffectDrawing.ExoCyanDataParticle,
                        Projectile.Center + perp * Main.rand.NextFloat(-12f, 12f),
                        -dir * Main.rand.NextFloat(5f, 10f), Main.rand.NextFloat(0.55f, 1.0f), 13
                    );
                }
            }
        }
        else
        {
            _spinRot += 0.40f;
            if (_flightTrailCount > 0)
                _flightTrailCount = Math.Max(0, _flightTrailCount - 2);

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.24f, 0.96f, 0.78f));
                if (_age % 2 == 0)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float rimAng = _spinRot + k * MathHelper.Pi + Main.rand.NextFloat(-0.2f, 0.2f);
                        Vector2 rimPos = Projectile.Center + rimAng.ToRotationVector2() * 22f;
                        Vector2 tangentVel = (rimAng + MathHelper.PiOver2).ToRotationVector2() * Main.rand.NextFloat(6.5f, 11.5f);
                        ParticleSystemStyle st = (k == 0)
                            ? (_age % 4 == 0 ? EffectDrawing.ExoGoldSparkParticle : EffectDrawing.ExoCyanDataParticle)
                            : EffectDrawing.ExoEmeraldShardParticle;
                        ParticleSystem.Spawn(st, rimPos, tangentVel, Main.rand.NextFloat(0.48f, 0.92f), Main.rand.Next(11, 18));
                    }

                    // Частые голографические цифры 0-1 разной глубины Z и размера вокруг стоящей призмы!
                    bool zoneRed = ExoPrismGeometry.GetCachedLocalZoneAlertRed();
                    ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 48f, isRedAlert: zoneRed);
                    if (_age % 4 == 0)
                        ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 60f, isRedAlert: zoneRed);
                }
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && _inited)
        {
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, 120f, _spinRot, 11);
            EffectDrawing.SpawnExoBurst(Projectile.Center, 10, 4f, 14f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_inited)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float lifeFade = Math.Clamp(_age / 6f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float glitch01 = Math.Clamp(_stopGlitchTicks / 15f, 0f, 1f);

        if (_flightTrailCount >= 3)
        {
            EffectDrawing.DrawExoChakramBinaryTrail(sb, _flightTrail[0], _flightTrail[_flightTrailCount - 1], 32f, 0.92f, _seed);
        }

        float hovered01 = (Projectile.owner == Main.myPlayer && Vector2.DistanceSquared(Main.MouseWorld, Projectile.Center) <= 120f * 120f) ? 1.0f : 0f;

        if (_isLocked)
            EffectDrawing.DrawExoChakramSciGrid(sb, Projectile.Center, 104f * (1f + hovered01 * 0.16f), 104f * (1f + hovered01 * 0.16f), time * 0.65f + _seed, hovered01 * 0.85f, glitch01 * 0.7f, 0.74f * lifeFade, _seed);

        float fieldDiam = (_isLocked ? 88f : 72f) * (1f + glitch01 * 0.24f + hovered01 * 0.14f);
        EffectDrawing.DrawExoChakramTechField(sb, Projectile.Center, fieldDiam, _spinRot * 0.45f, glitch01, hovered01, 0.92f * lifeFade, _seed);

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PrismHaloChakram>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        float sc = (_isLocked ? 0.22f : 0.20f) * (1f + hovered01 * 0.08f);

        if (glitch01 > 0.04f)
        {
            float shiftPx = 7.5f * glitch01;
            sb.Draw(glTex, scr + new Vector2(shiftPx, -shiftPx * 0.35f), null, EffectDrawing.Emission(RgbRed, 1.30f * glitch01), _spinRot, orig, sc * 1.04f, SpriteEffects.None, 0f);
            sb.Draw(glTex, scr + new Vector2(-shiftPx, shiftPx * 0.35f), null, EffectDrawing.Emission(ExoCyan, 1.30f * glitch01), _spinRot, orig, sc * 1.04f, SpriteEffects.None, 0f);
        }

        sb.Draw(tex, scr, null, Color.White * lifeFade, _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(hovered01 > 0.5f ? ExoGold : ExoCyan, (1.80f + glitch01 * 1.10f) * lifeFade), _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(SciGreen, (0.78f + hovered01 * 0.50f) * lifeFade), _spinRot, orig, sc, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(sb, scr, (44f + glitch01 * 38f + hovered01 * 22f) * lifeFade, time * 5.2f + _seed, TechDark, hovered01 > 0.5f ? ExoGold : SciGreen, PrismWhite, (0.62f + glitch01 * 0.42f) * lifeFade, 1.54f, 0.16f);
        return false;
    }
}

/// <summary>
/// Чакрам, выстреленный в ближайшую цель при нажатии рывка на стоящий чакрам (`ExoDashLaunchedChakram`)!
/// Летит со сверхбыстрым хомингом и зелёно-клетчатым `010101101` трейлом, взрываясь радарным разрезом на цели.
/// ai[0] = initialTargetIdx (-1 если нет), ai[1] = itemType.
/// </summary>
public sealed class ExoDashLaunchedChakram : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int TrailCap = 18;
    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _spinRot;
    private float _seed;
    private int _age;
    private bool _hitDone;
    private int _postHitTicks;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 120;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.15f;
        modifiers.ArmorPenetration += 96;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!_hitDone)
        {
            _hitDone = true;
            _postHitTicks = 10;
            ExoChakramAfterglowSystem.EmitSlash(target.Center, 320f, _spinRot, 1, 5.2f, Projectile.velocity.ToRotation(), 0.42f, 0.94f, 16);
            ExoChakramAfterglowSystem.EmitSciGridBurst(target.Center, 75f, 220f, alertGold01: 0.75f, maxAge: 18);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.94f }, target.Center);
                ExoChakramAfterglowSystem.EmitHitImpact(target.Center, Projectile.velocity, 1.05f, isCrit: true);
            }
        }
    }

    public override void AI()
    {
        if (_age == 0) _seed = Main.rand.NextFloat(0f, 100f);
        _age++;
        _spinRot += 0.62f;

        if (_hitDone)
        {
            _postHitTicks--;
            if (_postHitTicks <= 0) { Projectile.Kill(); return; }
        }
        else
        {
            NPC? tgt = (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active && Main.npc[TargetNpcIdx].CanBeChasedBy())
                ? Main.npc[TargetNpcIdx]
                : (ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, Projectile.Center, out _)
                    ?? ExoPrismGeometry.FindNearestEnemy(Projectile.Center, 2200f));

            if (tgt != null)
            {
                Vector2 want = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 34.0f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.26f).SafeNormalize(want) * 34.0f;
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 4 == 0)
            ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 38f, isRedAlert: false);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        if (_trailCount >= 4)
        {
            int s1 = _trailCount / 3;
            int s2 = (_trailCount * 2) / 3;
            float phase = 0f;
            Vector2 p0 = _trail[0], p1 = _trail[s1], p2 = _trail[s2], p3 = _trail[_trailCount - 1];
            float l0 = Vector2.Distance(p0, p1), l1 = Vector2.Distance(p1, p2);
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p0, p1, 42f, 0.96f, _seed, phaseU: phase, taperStart: 0.92f, taperEnd: 0.72f, fadeStart: 1.0f, fadeEnd: 0.78f);
            phase += l0 / 15f;
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p1, p2, 42f, 0.96f, _seed, phaseU: phase, taperStart: 0.72f, taperEnd: 0.50f, fadeStart: 0.78f, fadeEnd: 0.48f);
            phase += l1 / 15f;
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p2, p3, 42f, 0.96f, _seed, phaseU: phase, taperStart: 0.50f, taperEnd: 0.28f, fadeStart: 0.48f, fadeEnd: 0.14f);
        }

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PrismHaloChakram>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        sb.Draw(tex, scr, null, Color.White, _spinRot, orig, 0.23f, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(SciGreen, 2.0f), _spinRot, orig, 0.23f, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(scr, Projectile.velocity.ToRotation(), 0.16f, 125f, 10f, TechDark, ExoCyan, PrismWhite, 0.95f, 0.35f);
        return false;
    }
}

/// <summary>
/// Бросок Сверх-Быстрого Чакрама при 3/3 стоящих чакрамах (`ExoSuperFastChakram` v92_4):
/// - **Идеальный безлаговый трейл при рикошете**: хранит точные вершины отскоков (`_polyPts[]`) и рисует
///   каждое прямое плечо строго от призмы до призмы с непрерывной фазой `uPhaseU` (ZERO срезки углов и ZERO лагов!);
/// - Скорость снижена на `-15%` (`29 -> 30.6..37.4`), урон рикошета `-50%`, радиус `-15%`;
/// - После рикошета через призмы наводится **ТОЛЬКО на цели ВНУТРИ области между чакрамами**!
/// </summary>
public sealed class ExoSuperFastChakram : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int MaxPolyPts = 12;
    private const float MaxTrailLenPx = 560f;
    private const float RedirectCatchRadius = 86f;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int ItemType => (int)Projectile.ai[0];

    // Точные вершины ломаной траектории: [0] = точка старта, [1..k] = точные координаты призм-рикошетов!
    private readonly Vector2[] _polyPts = new Vector2[MaxPolyPts];
    private int _polyCount;
    private float _totalTraveledPx;
    private Vector2 _lastRecordedDir = Vector2.UnitX;

    private readonly int[] _visitedChakrams = new int[] { -1, -1, -1 };
    private int _redirectBounces;
    private int _targetChakramProj = -1;
    private bool _seekingZoneTarget;
    private bool _hitTargetPostChain;
    private int _postHitTicks;
    private float _spinRot;
    private float _seed;
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 49;
        Projectile.height = 49;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
        Projectile.timeLeft = 120;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = _redirectBounces switch { 0 => 1.20f, 1 => 1.38f, 2 => 2.25f, _ => 3.40f };
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += 100;
        if (_redirectBounces >= 1)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismHaloChakramPlayer>().TriggerBladeHitFlash(_redirectBounces >= 2 ? 1.12f : 0.82f);

        if (!Main.dedServ)
        {
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, Projectile.velocity, _redirectBounces >= 2 ? 1.15f : 0.85f, isCrit: true);
            if (_redirectBounces >= 2)
                ExoChakramAfterglowSystem.EmitSlash(target.Center, 290f, _spinRot, 1, 5.2f, Projectile.velocity.ToRotation(), 0.40f, 0.94f, 14);
        }

        if (_seekingZoneTarget && !_hitTargetPostChain)
        {
            _hitTargetPostChain = true;
            _postHitTicks = 10;
            if (!Main.dedServ && Projectile.owner == Main.myPlayer && _redirectBounces >= 2)
            {
                CombatText.NewText(target.Hitbox, SciGreen, $"✦ BINARY RICOCHET ×{_redirectBounces}! ✦", dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(target.Center, Projectile.velocity.SafeNormalize(Vector2.UnitX), 8.5f, 12f, 10, 1800f));
            }
        }
    }

    private void PushPolyVertex(Vector2 pt)
    {
        if (_polyCount > 0 && Vector2.DistanceSquared(_polyPts[_polyCount - 1], pt) < 16f)
            return;
        if (_polyCount < MaxPolyPts)
        {
            _polyPts[_polyCount++] = pt;
        }
        else
        {
            for (int i = 0; i < MaxPolyPts - 1; i++)
                _polyPts[i] = _polyPts[i + 1];
            _polyPts[MaxPolyPts - 1] = pt;
        }
    }

    private bool HasVisited(int projIdx)
    {
        for (int i = 0; i < 3; i++)
            if (_visitedChakrams[i] == projIdx) return true;
        return false;
    }

    private int FindNearestUnvisitedChakram(Vector2 fromPos)
    {
        int depType = ModContent.ProjectileType<ExoDeployedChakram>();
        int bestIdx = -1;
        float bestSq = float.MaxValue;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Projectile.owner || p.type != depType) continue;
            if (HasVisited(i)) continue;
            float dSq = Vector2.DistanceSquared(fromPos, p.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    private void TriggerBounceAtChakram(int projIdx)
    {
        Projectile cpProj = Main.projectile[projIdx];
        if (_redirectBounces < 3)
            _visitedChakrams[_redirectBounces] = projIdx;
        _redirectBounces++;

        Vector2 prevPos = Projectile.Center;
        Projectile.Center = cpProj.Center;
        _totalTraveledPx += Vector2.Distance(prevPos, Projectile.Center);
        PushPolyVertex(cpProj.Center); // Точный угол рикошета -> ZERO срезки и ZERO лагов!

        Projectile.ResetLocalNPCHitImmunity();
        Projectile.timeLeft = Math.Max(Projectile.timeLeft, 95);

        if (cpProj.ModProjectile is ExoDeployedChakram dep)
            dep.TriggerPrismGlitchFlash(15, 175f);

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f + _redirectBounces * 0.10f, Volume = 0.92f }, cpProj.Center);

        int nextIdx = FindNearestUnvisitedChakram(cpProj.Center);
        if (nextIdx >= 0)
        {
            _targetChakramProj = nextIdx;
            Vector2 dir = (Main.projectile[nextIdx].Center - cpProj.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * (30.6f + _redirectBounces * 3.4f); // -15% скорость!
            _lastRecordedDir = dir;
        }
        else
        {
            _targetChakramProj = -1;
            _seekingZoneTarget = true;
            NPC? insideTgt = ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, cpProj.Center, out _);
            if (insideTgt != null)
            {
                Vector2 dirB = (insideTgt.Center - cpProj.Center).SafeNormalize(Vector2.UnitX);
                Projectile.velocity = dirB * 37.4f; // -15% скорость!
                _lastRecordedDir = dirB;
            }
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Main.rand.NextFloat(0f, 100f);
            _polyCount = 0;
            PushPolyVertex(Projectile.Center);
            _lastRecordedDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        }

        _age++;
        _spinRot += 0.62f;
        _totalTraveledPx += Projectile.velocity.Length();

        if (_hitTargetPostChain)
        {
            _postHitTicks--;
            if (_postHitTicks <= 0) { Projectile.Kill(); return; }
        }
        else if (_targetChakramProj >= 0)
        {
            Projectile nextP = Main.projectile[_targetChakramProj];
            if (!nextP.active || nextP.type != ModContent.ProjectileType<ExoDeployedChakram>())
            {
                _targetChakramProj = -1;
                _seekingZoneTarget = true;
            }
            else
            {
                float d = Vector2.Distance(Projectile.Center, nextP.Center);
                float spd = Projectile.velocity.Length();
                if (d <= MathF.Max(RedirectCatchRadius * 0.72f, spd * 1.15f))
                    TriggerBounceAtChakram(_targetChakramProj);
                else
                    Projectile.velocity = (nextP.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * MathF.Max(30.6f, spd);
            }
        }
        else if (_seekingZoneTarget)
        {
            NPC? insideTgt = ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, Projectile.Center, out _);
            if (insideTgt != null)
            {
                Vector2 want = (insideTgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 37.4f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.24f).SafeNormalize(want) * 37.4f;
                Vector2 curD = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                // Если траектория докрутилась при хоминге на заметный угол -> ставим промежуточную вершину для плавного изгиба!
                if (Vector2.Dot(curD, _lastRecordedDir) < 0.965f && (_polyCount == 0 || Vector2.DistanceSquared(_polyPts[_polyCount - 1], Projectile.Center) >= 26f * 26f))
                {
                    PushPolyVertex(Projectile.Center);
                    _lastRecordedDir = curD;
                }
            }
        }
        else
        {
            int depType = ModContent.ProjectileType<ExoDeployedChakram>();
            float catchSq = RedirectCatchRadius * RedirectCatchRadius;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != Projectile.owner || p.type != depType) continue;
                if (HasVisited(i)) continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) <= catchSq)
                {
                    TriggerBounceAtChakram(i);
                    break;
                }
            }
        }

        if (!Main.dedServ && _age % 3 == 0)
        {
            ParticleSystem.Spawn(
                _age % 6 == 0 ? EffectDrawing.ExoCyanDataParticle : EffectDrawing.ExoEmeraldShardParticle,
                Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                -Projectile.velocity * 0.14f, Main.rand.NextFloat(0.55f, 1.05f), 13
            );
            if (_age % 6 == 0)
                ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 36f, isRedAlert: false);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        Color mainCol = _redirectBounces switch { 0 => SciGreen, 1 => ExoCyan, _ => ExoGold };

        // БЕЗЛАГОВЫЙ МНОГОСЕГМЕНТНЫЙ БИНАРНЫЙ ТРЕЙЛ СТРОГО ПО ПРЯМЫМ ПЛЕЧАМ ОТСКОКОВ (ZERO срезки углов!)
        if (_polyCount >= 1)
        {
            float trailW = 42f + _redirectBounces * 8f;
            float cellStepPx = MathF.Max(13f, trailW * 0.34f);
            float distBudget = MaxTrailLenPx;
            float walked = 0f;
            Vector2 segHead = Projectile.Center;

            for (int idx = _polyCount - 1; idx >= 0 && distBudget > 8f; idx--)
            {
                Vector2 vertex = _polyPts[idx];
                float segLen = Vector2.Distance(segHead, vertex);
                if (segLen < 6f)
                {
                    segHead = vertex;
                    continue;
                }

                float drawLen = MathF.Min(segLen, distBudget);
                Vector2 segTail = drawLen < segLen
                    ? Vector2.Lerp(segHead, vertex, drawLen / segLen)
                    : vertex;

                float uStart = walked / MaxTrailLenPx;
                float uEnd = (walked + drawLen) / MaxTrailLenPx;
                float taperS = MathHelper.Lerp(0.92f, 0.28f, uStart);
                float taperE = MathHelper.Lerp(0.92f, 0.28f, uEnd);
                float fadeS = MathHelper.Lerp(1.0f, 0.14f, uStart);
                float fadeE = MathHelper.Lerp(1.0f, 0.14f, uEnd);
                // Мировая фаза: фиксирует цифры 010101101 на месте без дерганий при росте/сокращении плеча!
                float phaseU = (-_totalTraveledPx + walked) / cellStepPx;

                EffectDrawing.DrawExoChakramBinaryTrail(
                    sb, segHead, segTail, trailW, 0.96f, _seed + idx * 1.7f,
                    phaseU: phaseU, taperStart: taperS, taperEnd: taperE, fadeStart: fadeS, fadeEnd: fadeE
                );

                // Чёткая оптическая вспышка-стык на вершине отскока (где встречаются 2 плеча!)
                if (idx > 0 && drawLen >= segLen - 1f && fadeE > 0.25f)
                {
                    EffectDrawing.DrawSharpCrossFlare(vertex - Main.screenPosition, time * 4f + idx, 0.18f, 92f * fadeE, 8.5f * fadeE, TechDark, SciGreen, PrismWhite, 0.88f * fadeE, 0.60f);
                }

                walked += drawLen;
                distBudget -= drawLen;
                segHead = vertex;
            }
        }

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PrismHaloChakram>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        float sc = 0.22f + _redirectBounces * 0.025f;

        sb.Draw(tex, scr, null, Color.White, _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(mainCol, 2.0f), _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(PrismWhite, 0.95f), _spinRot, orig, sc, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(scr, Projectile.velocity.ToRotation(), 0.16f, 125f + _redirectBounces * 28f, 10f, TechDark, mainCol, PrismWhite, 0.95f, 0.35f);
        return false;
    }
}

/// <summary>
/// РЕВОРК НАВЫКА 2 — **Exo-Recall: XS-01 Artemis & XS-03 Apollo (`ExoTwinCombatDrone` v92_10)**:
/// - **Кинематографичное появление:** портал открывается с локальным искажением (`Fisheye`) -> дрон мгновенно вырывается
///   на 100% масштабе и непрозрачности со «звёздочкой», обратным выбросом `parallaxNeedle` и техно-волной;
/// - **Бой (`9.6с`):** кружатся в **2.5× быстрее** (`0.122` рад/тик!), плавно **тормозят во время телеграфа и лазера** (`0.015` рад/тик),
///   стреляют лазерами каждые `1.5с` и **снова раскручиваются** после каждого залпа!
/// - **Кинематографичный уход:** открывается выходной портал с дисторшеном -> дрон **разворачивается, сначала медленно трогается/сжимается**,
///   затем **резко влетает в портал на 100% непрозрачности** (без мягкого угасания!), мгновенно исчезая со **«звёздочкой»**,
///   кучей `parallaxNeedle` в обратную сторону от полёта и схлопыванием портала!
/// </summary>
public sealed class ExoTwinCombatDrone : ModProjectile
{
    public override string Texture => PrismHaloChakram.ApolloAssetPath;

    private const int EntryOpenTicks = 7;      // Портал раскрывается с дисторшеном до вылета дрона
    private const int EntryFlyTicks = 20;      // Резкий вылет на орбиту
    private const int ArriveTotalTicks = EntryOpenTicks + EntryFlyTicks; // 27
    private const int CombatTicks = 576;       // Ровно 9.6 сек боевого режима!
    private const int DepartTurnTicks = 15;    // Разворот + медленный старт/набор тяги
    private const int DepartSprintTicks = 10;  // Резкий гипер-рывок прямо в портал на 100% opacity!
    private const int DepartCloseTicks = 9;    // Быстрое схлопывание портала после влёта дрона
    private const int DepartTotalTicks = DepartTurnTicks + DepartSprintTicks + DepartCloseTicks; // 34
    private const int TotalTicks = ArriveTotalTicks + CombatTicks + DepartTotalTicks;

    private const int FireIntervalTicks = 90;  // Залп каждые 1.5 сек
    private const int TelegraphTicks = 16;
    private const int LaserDurationTicks = 24;
    private const float LaserLenPx = 980f;
    private const float LaserWidthPx = 68f;
    private const float OrbitRadiusPx = 348f; // +100px орбита от босса!

    // 2.5x быстрее орбитального вращения + замедление на лазере и обратная раскрутка!
    private const float FastOrbitSpeed = 0.122f;
    private const float TelegraphOrbitSpeed = 0.036f;
    private const float LaserOrbitSpeed = 0.015f;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ArtemisAmber = new(255, 146, 44);
    private static readonly Color PrismWhite = new(228, 255, 238);

    public bool IsArtemis => Projectile.ai[0] >= 0.5f;
    private int InitialTargetIdx => (int)Projectile.ai[1];
    private int ItemType => (int)Projectile.ai[2];

    private const int GhostCap = 6;
    private readonly Vector2[] _ghostPos = new Vector2[GhostCap];
    private readonly float[] _ghostAng = new float[GhostCap];
    private int _ghostCount;

    private int _age;
    private int _combatAge;
    private float _orbitAng;
    private float _orbitSpeed = FastOrbitSpeed;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _focusWorld;
    private Vector2 _entryPortalWorld;
    private Vector2 _exitPortalWorld;
    private Vector2 _departStartWorld;
    private Vector2 _sprintStartWorld;
    private bool _didErupt;
    private bool _exitPortalSpawned;
    private bool _droneVanishedInPortal;
    private int _laserTicksLeft;
    private int _telegraphTicksLeft;
    private float _seed;

    public Vector2 ActivePortalWorld => _exitPortalSpawned ? _exitPortalWorld : _entryPortalWorld;
    public float PortalBackdropVis01
    {
        get
        {
            if (_age < EntryOpenTicks + 14)
                return Math.Clamp(_age / 5f, 0f, 1f) * Math.Clamp((EntryOpenTicks + 14 - _age) / 10f, 0f, 1f);
            if (_exitPortalSpawned)
            {
                int depAge = _age - (ArriveTotalTicks + CombatTicks);
                int impactTick = DepartTurnTicks + DepartSprintTicks;
                if (depAge < impactTick)
                    return Math.Clamp(depAge / 6f, 0f, 1f);
                return Math.Clamp((DepartTotalTicks - depAge) / (float)DepartCloseTicks, 0f, 1f);
            }
            return 0f;
        }
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 58;
        Projectile.height = 58;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 7;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _laserTicksLeft > 0 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_laserTicksLeft <= 0)
            return false;
        Vector2 start = Projectile.Center + _aimDir * 28f;
        Vector2 end = start + _aimDir * LaserLenPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, LaserWidthPx * 0.78f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.65f;
        modifiers.ArmorPenetration += 100;
        if (_laserTicksLeft % 10 < 5)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, _aimDir, 0.86f, hit.Crit);
    }

    private NPC? ResolveBossTarget(Player owner)
    {
        if (InitialTargetIdx >= 0 && InitialTargetIdx < Main.maxNPCs)
        {
            NPC init = Main.npc[InitialTargetIdx];
            if (init.active && !init.friendly && !init.dontTakeDamage && init.life > 0 && init.CanBeChasedBy())
                return init;
        }
        return ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, owner.MountedCenter, out _)
            ?? CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2600f)
            ?? ExoPrismGeometry.FindNearestEnemy(owner.MountedCenter, 2200f);
    }

    private void RecordGhost()
    {
        int keep = Math.Min(_ghostCount, GhostCap - 1);
        for (int i = keep; i > 0; i--)
        {
            _ghostPos[i] = _ghostPos[i - 1];
            _ghostAng[i] = _ghostAng[i - 1];
        }
        _ghostPos[0] = Projectile.Center;
        _ghostAng[0] = _aimAngle;
        _ghostCount = keep + 1;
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
            _seed = Main.rand.NextFloat(0f, 100f);
            _entryPortalWorld = Projectile.Center;
            _orbitAng = IsArtemis ? 0f : MathHelper.Pi;
            _orbitSpeed = FastOrbitSpeed;
            NPC? initNpc = ResolveBossTarget(owner);
            _focusWorld = initNpc != null ? initNpc.Center : owner.MountedCenter + new Vector2(0f, -120f);
            Projectile.timeLeft = TotalTicks;

            // Открываем входной портал с небольшим локальным дисторшеном в области!
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(_entryPortalWorld, 210f, 0f, 15);
            ExoChakramAfterglowSystem.EmitSciGridBurst(_entryPortalWorld, 90f, 250f, alertGold01: IsArtemis ? 0.75f : 0.25f, maxAge: 18);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = IsArtemis ? 0.14f : 0.30f, Volume = 0.92f }, _entryPortalWorld);
                if (Projectile.owner == Main.myPlayer)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, _entryPortalWorld, -0.18f, 0.85f, 0.11f, owner.HeldItem, 0.72f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        if (_laserTicksLeft > 0) _laserTicksLeft--;
        if (_telegraphTicksLeft > 0) _telegraphTicksLeft--;

        NPC? target = ResolveBossTarget(owner);
        if (target != null)
            _focusWorld = Vector2.Lerp(_focusWorld, target.Center, 0.26f);
        else
            _focusWorld = Vector2.Lerp(_focusWorld, owner.MountedCenter + new Vector2(0f, -80f), 0.12f);

        // Динамическая скорость орбиты: 2.5× быстрее обычной, торможение на телеграфе/лазере и раскрутка обратно!
        float wantOrbitSpd = _laserTicksLeft > 0
            ? LaserOrbitSpeed
            : (_telegraphTicksLeft > 0 ? TelegraphOrbitSpeed : FastOrbitSpeed);
        float accelRate = _laserTicksLeft > 0 ? 0.24f : (_telegraphTicksLeft > 0 ? 0.18f : 0.08f);
        _orbitSpeed = MathHelper.Lerp(_orbitSpeed, wantOrbitSpd, accelRate);
        _orbitAng = MathHelper.WrapAngle(_orbitAng + _orbitSpeed);

        Vector2 orbitDesired = _focusWorld + new Vector2(MathF.Cos(_orbitAng) * OrbitRadiusPx, MathF.Sin(_orbitAng) * (OrbitRadiusPx * 0.82f));

        if (_age < EntryOpenTicks)
        {
            // Портал заряжается и открывается перед вырыванием дрона
            Projectile.Center = _entryPortalWorld;
            _aimDir = (orbitDesired - _entryPortalWorld).SafeNormalize(Vector2.UnitX);
            _aimAngle = _aimDir.ToRotation();
        }
        else if (_age <= ArriveTotalTicks)
        {
            // Момент резкого вылета из портала (100% scale & opacity, БЕЗ мягкого fade-in!)
            if (!_didErupt)
            {
                _didErupt = true;
                Vector2 burstDir = (orbitDesired - _entryPortalWorld).SafeNormalize(Vector2.UnitX);
                _aimDir = burstDir;
                _aimAngle = burstDir.ToRotation();
                ExoChakramAfterglowSystem.EmitCinematicPortalStar(_entryPortalWorld, burstDir, isAmber: IsArtemis, scale: 1.08f, isEntry: true);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = IsArtemis ? 0.06f : 0.26f, Volume = 0.92f }, _entryPortalWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.36f, Volume = 0.86f }, _entryPortalWorld);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _entryPortalWorld, -0.20f, 0.85f, 0.11f, owner.HeldItem, 0.76f);
                }
            }

            float u = Math.Clamp((_age - EntryOpenTicks) / (float)EntryFlyTicks, 0f, 1f);
            float easeOut = 1f - MathF.Pow(1f - u, 3.0f);
            Projectile.Center = Vector2.Lerp(_entryPortalWorld, orbitDesired, easeOut);
            _aimDir = (_focusWorld - Projectile.Center).SafeNormalize(Vector2.UnitX);
            _aimAngle = _aimDir.ToRotation();
            RecordGhost();
        }
        else if (_age <= ArriveTotalTicks + CombatTicks)
        {
            // Боевая фаза (9.6 сек): быстрая 2.5× орбита вокруг босса, замедление на лазере и обратная раскрутка!
            _combatAge++;
            Projectile.Center = Vector2.Lerp(Projectile.Center, orbitDesired, 0.45f);

            Vector2 toBoss = (_focusWorld - Projectile.Center).SafeNormalize(_aimDir);
            _aimDir = Vector2.Lerp(_aimDir, toBoss, _laserTicksLeft > 0 ? 0.32f : 0.50f).SafeNormalize(toBoss);
            _aimAngle = _aimDir.ToRotation();

            if (_orbitSpeed > 0.075f && _age % 2 == 0)
                RecordGhost();
            else if (_orbitSpeed <= 0.075f && _ghostCount > 0)
                _ghostCount = Math.Max(0, _ghostCount - 1);

            int cycleTick = _combatAge % FireIntervalTicks;
            if (cycleTick == FireIntervalTicks - TelegraphTicks)
            {
                _telegraphTicksLeft = TelegraphTicks;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = IsArtemis ? 0.14f : 0.34f, Volume = 0.65f }, Projectile.Center);
            }
            else if (cycleTick == 0)
            {
                _laserTicksLeft = LaserDurationTicks;
                Projectile.ResetLocalNPCHitImmunity();
                Vector2 lensPos = Projectile.Center + _aimDir * 28f;
                ExoChakramAfterglowSystem.EmitTechWave(lensPos, _aimDir, 4.5f, 18f, 128f, isGold: IsArtemis, maxAge: 16);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = IsArtemis ? -0.10f : 0.18f, Volume = 0.88f }, lensPos);
            }
        }
        else
        {
            // КИНЕМАТОГРАФИЧНЫЙ УХОД: разворот + медленный старт -> резкий рывок на 100% opacity -> мощный влёт со звёздочкой и parallaxNeedle назад!
            int depAge = _age - (ArriveTotalTicks + CombatTicks);

            if (!_exitPortalSpawned)
            {
                _exitPortalSpawned = true;
                _laserTicksLeft = 0;
                _telegraphTicksLeft = 0;
                _departStartWorld = Projectile.Center;
                Vector2 outDir = (Projectile.Center - _focusWorld).SafeNormalize(new Vector2(IsArtemis ? 1f : -1f, -0.5f));
                _exitPortalWorld = Projectile.Center + outDir * 390f;

                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(_exitPortalWorld, 200f, 0f, 15);
                ExoChakramAfterglowSystem.EmitSciGridBurst(_exitPortalWorld, 88f, 245f, alertGold01: IsArtemis ? 0.75f : 0.25f, maxAge: 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.22f, Volume = 0.88f }, _exitPortalWorld);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _exitPortalWorld, -0.16f, 0.85f, 0.10f, owner.HeldItem, 0.68f);
                }
            }

            if (depAge <= DepartTurnTicks)
            {
                // Фаза 1 ухода: чёткий разворот лицом к порталу + медленное стартовое движение (с лёгкой оттяжкой и набором тяги!)
                float t01 = Math.Clamp(depAge / (float)DepartTurnTicks, 0f, 1f);
                Vector2 toExitDir = (_exitPortalWorld - _departStartWorld).SafeNormalize(Vector2.UnitX);
                float targetAng = toExitDir.ToRotation();
                float diff = MathHelper.WrapAngle(targetAng - _aimAngle);
                _aimAngle = MathHelper.WrapAngle(_aimAngle + diff * MathHelper.Lerp(0.18f, 0.42f, t01));
                _aimDir = _aimAngle.ToRotationVector2();

                // Сначала микро-оттяжка назад, затем медленный плавный разгон вперёд
                float creepOffset = t01 < 0.35f
                    ? -22f * MathF.Sin((t01 / 0.35f) * MathHelper.Pi * 0.5f)
                    : MathHelper.Lerp(-22f, 46f, (t01 - 0.35f) / 0.65f);
                Projectile.Center = _departStartWorld + toExitDir * creepOffset;
                _sprintStartWorld = Projectile.Center;

                if (!Main.dedServ && depAge % 3 == 0)
                {
                    Color nCol = IsArtemis ? ArtemisAmber : SciGreen;
                    EffectDrawing.SpawnParallaxNeedleWave(
                        Projectile.Center - _aimDir * 24f, 4,
                        10f, 24f, nCol, PrismWhite, 0.86f, 5, 11, 1.05f,
                        coneAngle: (-_aimDir).ToRotation(), coneSpread: 0.45f
                    );
                }
            }
            else if (depAge < DepartTurnTicks + DepartSprintTicks)
            {
                // Фаза 2 ухода: РЕЗКИЙ ГИПЕР-РЫВОК прямо в портал (кубический ease-in, 100% opacity!)
                float s01 = Math.Clamp((depAge - DepartTurnTicks) / (float)DepartSprintTicks, 0f, 1f);
                float snapEase = s01 * s01 * s01;
                Vector2 toExitDir = (_exitPortalWorld - _sprintStartWorld).SafeNormalize(Vector2.UnitX);
                _aimDir = toExitDir;
                _aimAngle = toExitDir.ToRotation();
                Projectile.Center = Vector2.Lerp(_sprintStartWorld, _exitPortalWorld, snapEase);
                RecordGhost();

                if (!Main.dedServ)
                {
                    Color nCol = IsArtemis ? ArtemisAmber : SciGreen;
                    EffectDrawing.SpawnParallaxNeedleWave(
                        Projectile.Center - toExitDir * 20f, 6,
                        16f, 44f, nCol, PrismWhite, 0.86f, 5, 12, 1.25f,
                        coneAngle: (-toExitDir).ToRotation(), coneSpread: 0.42f
                    );
                }
            }
            else if (!_droneVanishedInPortal)
            {
                // МОЩНЫЙ ВЛЁТ В ПОРТАЛ: мгновенное исчезновение внутри + «звёздочка» + куча parallaxNeedle назад + дисторшен!
                _droneVanishedInPortal = true;
                _ghostCount = 0;
                Vector2 slamDir = (_exitPortalWorld - _sprintStartWorld).SafeNormalize(_aimDir);
                Projectile.Center = _exitPortalWorld;

                ExoChakramAfterglowSystem.EmitCinematicPortalStar(_exitPortalWorld, slamDir, isAmber: IsArtemis, scale: 1.25f, isEntry: false);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = IsArtemis ? -0.06f : 0.14f, Volume = 0.96f }, _exitPortalWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.42f, Volume = 0.92f }, _exitPortalWorld);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _exitPortalWorld, -0.22f, 0.85f, 0.12f, owner.HeldItem, 0.82f);
                }
            }
        }

        if (!Main.dedServ && _didErupt && !_droneVanishedInPortal)
        {
            Lighting.AddLight(Projectile.Center, IsArtemis ? new Vector3(1.0f, 0.48f, 0.14f) : new Vector3(0.22f, 1.0f, 0.56f));
            if (_age % 2 == 0)
            {
                Vector2 rearDir = -_aimDir;
                Vector2 perp = new Vector2(-rearDir.Y, rearDir.X);
                ParticleSystem.Spawn(
                    IsArtemis ? EffectDrawing.ExoGoldSparkParticle : EffectDrawing.ExoEmeraldShardParticle,
                    Projectile.Center + rearDir * 24f + perp * Main.rand.NextFloat(-10f, 10f),
                    rearDir * Main.rand.NextFloat(5.5f, 11.5f), Main.rand.NextFloat(0.55f, 1.0f), 12
                );
            }
            if (_age % 6 == 0)
                ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 46f, isRedAlert: IsArtemis);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float pVis = PortalBackdropVis01;

        // 1. Входной / выходной голографический портал!
        if (pVis > 0.01f)
        {
            float pDiam = 215f * (0.45f + 0.55f * pVis);
            EffectDrawing.DrawExoChakramHoloPortal(sb, ActivePortalWorld, pDiam, time * (IsArtemis ? -2.4f : 2.4f), pVis, 0.68f, 0.98f * pVis, _seed);
        }

        // Пока дрон ещё внутри входного портала или уже влетел в выходной — НЕ рисуем (ноль мягкого opacity-fade!)
        if (!_didErupt || _droneVanishedInPortal)
            return false;

        Color accent = IsArtemis ? ArtemisAmber : SciGreen;
        float laserRed01 = IsArtemis ? 0.92f : 0f;
        Vector2 lensWorld = Projectile.Center + _aimDir * 26f;

        // 2. Короткий прицельный телеграф за 0.27с до залпа
        if (_telegraphTicksLeft > 0)
        {
            float t01 = 1f - (_telegraphTicksLeft / (float)TelegraphTicks);
            Texture2D pix = TextureAssets.MagicPixel.Value;
            sb.Draw(pix, lensWorld - Main.screenPosition, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(accent, 0.68f * t01), _aimAngle, new Vector2(0f, 0.5f), new Vector2(LaserLenPx * t01, 2.6f), SpriteEffects.None, 0f);
            EffectDrawing.DrawSapphireRays(sb, lensWorld - Main.screenPosition, 86f * t01, time * 8f, TechDark, accent, PrismWhite, 0.90f * t01, 1.56f, 0.16f);
        }

        // 3. МОЩНЫЙ ТЕХНОЛОГИЧНЫЙ ЛАЗЕР КАЖДЫЕ 1.5 СЕК
        if (_laserTicksLeft > 0)
        {
            float lAge = LaserDurationTicks - _laserTicksLeft;
            float lEnv = Math.Clamp(lAge / 3f, 0f, 1f) * Math.Clamp(_laserTicksLeft / 5f, 0f, 1f);
            float w = LaserWidthPx * (0.48f + 0.52f * lEnv);

            EffectDrawing.DrawExoChakramLaserBeam(sb, lensWorld, _aimDir, LaserLenPx, w, 0.45f + 0.55f * lEnv, 0.98f * lEnv, _seed + _combatAge * 0.1f, alertRed01: laserRed01);
            EffectDrawing.DrawUltraHDLightning(
                sb, lensWorld - Main.screenPosition, (lensWorld + _aimDir * LaserLenPx) - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 6.5f + _seed, thicknessPx: 2.2f * lEnv, maxDisplacementPx: 18f * lEnv,
                opacity: 0.88f * lEnv, darkShadowColor: TechDark, primaryGlowColor: accent, coreColor: PrismWhite, spawnBranches: false
            );
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, lensWorld + _aimDir * 18f, 44f * lEnv, time * 14f, 0f, 1.22f, _aimAngle, accent * (0.94f * lEnv), additive: true);
            EffectDrawing.DrawSapphireRays(sb, lensWorld - Main.screenPosition, 118f * lEnv, time * 9.5f, TechDark, accent, PrismWhite, 0.96f * lEnv, 1.62f, 0.18f);
            EffectDrawing.DrawSharpCrossFlare(lensWorld - Main.screenPosition, _aimAngle, 0.16f, 210f * lEnv, 12f * lEnv, TechDark, accent, PrismWhite, 0.94f * lEnv, 0.42f);
        }

        // 4. Скоростные техно-призраки (при 2.5× орбите и гипер-рывке в портал!)
        for (int g = _ghostCount - 1; g >= 1; g--)
        {
            float gf = (1f - g / (float)GhostCap) * 0.34f;
            ExoCrossModSprites.DrawExoTwinSprite(sb, _ghostPos[g], _ghostAng[g], targetVisualPx: 88f, isArtemis: IsArtemis, opacity: gf, glowBoost01: 0.55f, tintAccent: accent);
        }

        // 5. Сам спрайт XS-01 Artemis / XS-03 Apollo — строго 100% scale & 100% opacity до самого влёта в портал!
        float glowBoost = _laserTicksLeft > 0 ? 1.0f : (_telegraphTicksLeft > 0 ? 0.65f : (_exitPortalSpawned ? 0.85f : 0.25f));
        ExoCrossModSprites.DrawExoTwinSprite(sb, Projectile.Center, _aimAngle, targetVisualPx: 92f, isArtemis: IsArtemis, opacity: 1.0f, glowBoost01: glowBoost, tintAccent: accent);
        return false;
    }
}

/// <summary>
/// Чакрам Навыка 4 (`Prism Array`) с кубическим ease-in, хомингом (при >=2 стоящих призмах — строго ВНУТРИ области между ними!)
/// и зелёно-клетчатым бинарным трейлом!
/// </summary>
public sealed class ExoArrayHomingChakram : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int TrailCap = 20;
    private const int AccelTicks = 30;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color HoloWhite = new(232, 255, 242);

    private int ScaleTier => Math.Clamp((int)Projectile.ai[0], 0, 6);
    private int ItemType => (int)Projectile.ai[1];
    private float TargetScale => Math.Clamp(0.21f + ScaleTier * 0.055f, 0.21f, 0.48f);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private Vector2 _lagGhostPos;
    private float _lagGhostRot;
    private Vector2 _dir = Vector2.UnitX;
    private float _spinRot;
    private float _seed;
    private int _age;
    private bool _impacted;
    private int _postHitTicks;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 58;  // -15% от 68
        Projectile.height = 58;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 180;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.45f + ScaleTier * 0.55f;
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!_impacted)
        {
            _impacted = true;
            _postHitTicks = 9;
            float rad = (250f + ScaleTier * 48f) * 0.85f;
            ExoChakramAfterglowSystem.EmitSlash(target.Center, rad, _spinRot, 1, 5.45f, _dir.ToRotation(), 0.44f, 0.94f, 14);
            ExoChakramAfterglowSystem.EmitSciGridBurst(target.Center, 72f, 210f + ScaleTier * 28f, alertGold01: ScaleTier >= 3 ? 0.8f : 0.2f, maxAge: 18);
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(target.Center, 165f + ScaleTier * 26f, _spinRot, 14);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.26f - ScaleTier * 0.06f, Volume = 0.94f }, target.Center);
                ExoChakramAfterglowSystem.EmitHitImpact(target.Center, _dir, 0.95f + ScaleTier * 0.08f, isCrit: true);
            }
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            _lagGhostPos = Projectile.Center;
            _seed = Main.rand.NextFloat(0f, 100f);
        }

        _age++;
        _spinRot += 0.48f;

        if (_age % 5 == 0)
        {
            _lagGhostPos = Projectile.Center;
            _lagGhostRot = _spinRot;
        }

        if (_impacted)
        {
            Projectile.Center += _dir * 26f;
            _postHitTicks--;
            if (_postHitTicks <= 0) { Projectile.Kill(); return; }
        }
        else
        {
            float u = Math.Clamp(_age / (float)AccelTicks, 0f, 1f);
            float easeIn = u * u * u;
            float speed = MathHelper.Lerp(3.2f, 31.0f, easeIn); // -15% скорость прожектайла!

            // Пункт 8: если на арене развёрнута область чакрамов (>=2 призм) — наводится ТОЛЬКО на цели внутри области!
            // Если призм <2 (область не построена) — стандартный хоминг в босса/ближайшую цель!
            NPC? insideTarget = ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, Projectile.Center, out int pCnt);
            NPC? target = pCnt >= 2
                ? insideTarget
                : CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 2600f);

            if (target != null)
            {
                Vector2 toTgt = (target.Center - Projectile.Center).SafeNormalize(_dir);
                float turnRate = MathHelper.Lerp(0.10f, 0.34f, u);
                _dir = Vector2.Lerp(_dir, toTgt, turnRate).SafeNormalize(toTgt);

                float dist = Vector2.Distance(Projectile.Center, target.Center);
                if (dist <= speed)
                    Projectile.Center = target.Center;
                else
                    Projectile.Center += _dir * speed;
            }
            else
            {
                Projectile.Center += _dir * speed;
            }
        }

        Projectile.velocity = _dir;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 3 == 0)
        {
            ParticleSystem.Spawn(
                _age % 6 == 0 ? EffectDrawing.ExoCyanDataParticle : EffectDrawing.ExoEmeraldShardParticle,
                Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                -_dir * Main.rand.NextFloat(4f, 9f), Main.rand.NextFloat(0.55f, 1.05f), 14
            );
            ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 42f, isRedAlert: false);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float sc = TargetScale;

        if (_trailCount >= 4)
        {
            float w = 34f + ScaleTier * 7f;
            int s1 = _trailCount / 3;
            int s2 = (_trailCount * 2) / 3;
            Vector2 p0 = _trail[0], p1 = _trail[s1], p2 = _trail[s2], p3 = _trail[_trailCount - 1];
            float ph = 0f;
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p0, p1, w, 0.94f, _seed, phaseU: ph, taperStart: 0.92f, taperEnd: 0.72f, fadeStart: 1.0f, fadeEnd: 0.78f);
            ph += Vector2.Distance(p0, p1) / 15f;
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p1, p2, w, 0.94f, _seed, phaseU: ph, taperStart: 0.72f, taperEnd: 0.50f, fadeStart: 0.78f, fadeEnd: 0.48f);
            ph += Vector2.Distance(p1, p2) / 15f;
            EffectDrawing.DrawExoChakramBinaryTrail(sb, p2, p3, w, 0.94f, _seed, phaseU: ph, taperStart: 0.50f, taperEnd: 0.28f, fadeStart: 0.48f, fadeEnd: 0.14f);
        }

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PrismHaloChakram>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;

        Vector2 lagScr = _lagGhostPos - Main.screenPosition;
        sb.Draw(glTex, lagScr + new Vector2(4f, 0f), null, EffectDrawing.Emission(SciGreen, 0.85f), _lagGhostRot, orig, sc * 1.06f, SpriteEffects.None, 0f);

        EffectDrawing.DrawExoChakramTechField(sb, Projectile.Center, 240f * sc, _spinRot * 0.4f, 0.25f, 0.3f, 0.86f, _seed);
        sb.Draw(tex, scr, null, Color.White, _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(ScaleTier >= 4 ? ExoGold : SciGreen, 1.95f), _spinRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(ExoCyan, 0.90f), _spinRot, orig, sc, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// КУДА БОЛЕЕ ЭФФЕКТНЫЙ НАВЫК 4 — **Prism Array (`ExoPrismArrayHoldout` v92_3)**:
/// - Двухслойный голографический командный ореол Дрэйдона за спиной (`ExoChakramSciGrid` + внешний `ExoChakramTechField`);
/// - Лазерные линии-связи от вытянутой руки игрока к КАЖДОМУ заряжающемуся зелёному голопорталу;
/// - Вертикальные голографические столбы данных и двойные мини-кольца ускорителей на вылете каждого чакрама;
/// - Удержание -> всё больше чакрамов (до 14 шт.); удержание >3.5с -> Emergency Tech-Warp (>=700px от босса при уроне)!
/// </summary>
public sealed class ExoPrismArrayHoldout : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int LaunchStartTick = 18;
    private const int MaxHoldTicks = 300;
    private const int MaxChakramsTotal = 14;
    private const int VisiblePortalSlots = 5;

    private struct PortalSlot
    {
        public bool Active;
        public float BackDist;
        public float SideOff;
        public float LiftY;
        public int ScaleTier;
        public int Age;
        public int LaunchAtAge;
        public bool Launched;
        public Vector2 LagPos;
        public float LagRot;
    }

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color HoloWhite = new(232, 255, 242);

    private int ItemType => (int)Projectile.ai[0];

    private int _age;
    private int _releasedCountdown = -1;
    private int _spawnedCount;
    private int _nextSpawnTick = 0;
    private bool _armedEmergencyWarp;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _spinRot;
    private readonly PortalSlot[] _portals = new PortalSlot[VisiblePortalSlots];
    private int _portalCur;

    public Vector2 BackdropCenterWorld =>
        (Main.player[Projectile.owner].active ? Main.player[Projectile.owner].MountedCenter : Projectile.Center) - _aimDir * 36f + new Vector2(0f, -18f);
    public float BackdropVis01 =>
        Math.Clamp(_age / 10f, 0f, 1f) * (_releasedCountdown >= 0 ? Math.Clamp(_releasedCountdown / 16f, 0f, 1f) : 1f);
    public float BackdropTremor01 => _armedEmergencyWarp ? 0.56f : 0.32f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = MaxHoldTicks + 30;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private Vector2 ComputePortalWorld(Player owner, in PortalSlot s)
    {
        Vector2 back = -_aimDir;
        Vector2 perp = new Vector2(-_aimDir.Y, _aimDir.X);
        return owner.MountedCenter + back * s.BackDist + perp * s.SideOff + new Vector2(0f, s.LiftY);
    }

    private void OpenNewPortalSlot(Player owner, int idx)
    {
        int tier = Math.Min(6, idx / 2);
        float backDist = 66f + (idx % 3) * 48f + (idx >= 3 ? 24f : 0f);
        float sideOff = (idx % 2 == 0 ? -1f : 1f) * (50f + (idx % 4) * 26f);
        float liftY = -22f - (idx % 3) * 34f - (idx >= 3 ? 18f : 0f);

        ref PortalSlot s = ref _portals[_portalCur];
        _portalCur = (_portalCur + 1) % VisiblePortalSlots;

        s = new PortalSlot
        {
            Active = true,
            BackDist = backDist,
            SideOff = sideOff,
            LiftY = liftY,
            ScaleTier = tier,
            Age = 0,
            LaunchAtAge = idx < 3 ? (LaunchStartTick - idx * 2) : 14,
            Launched = false
        };
        Vector2 pW = ComputePortalWorld(owner, in s);
        s.LagPos = pW;
        s.LagRot = _spinRot;
        _spawnedCount++;

        ExoChakramAfterglowSystem.EmitSciGridBurst(pW, 44f, 130f + tier * 18f, alertGold01: _armedEmergencyWarp ? 0.9f : 0.15f, maxAge: 14);
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.22f + tier * 0.06f, Volume = 0.72f }, pW);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<PrismHaloChakramPlayer>();
        cp.KeepPrismArrayChannel(3);

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _nextSpawnTick = 0;

            ExoChakramAfterglowSystem.EmitSciGridBurst(owner.MountedCenter, 100f, 360f, alertGold01: 0.20f, maxAge: 24);
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(owner.MountedCenter, 220f, _aimAngle, 14);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.96f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.12f, Volume = 0.92f }, owner.MountedCenter);
                if (Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, SciGreen, "✦ PRISM ARRAY — HOLD FOR MASSIVE BARRAGE! ✦", dramatic: true);
            }
        }

        _age++;
        _spinRot += 0.42f;
        Projectile.Center = owner.MountedCenter;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        if (owner.wingTimeMax > 0) owner.wingTime = owner.wingTimeMax;
        if (owner.rocketTimeMax > 0) owner.rocketTime = owner.rocketTimeMax;

        Vector2 moveInput = Vector2.Zero;
        if (owner.controlLeft) moveInput.X -= 1f;
        if (owner.controlRight) moveInput.X += 1f;
        if (owner.controlUp || owner.controlJump) moveInput.Y -= 1f;
        if (owner.controlDown) moveInput.Y += 1f;

        const float slowHoverSpeed = 4.6f;
        if (moveInput.LengthSquared() > 0.01f)
            owner.velocity = Vector2.Lerp(owner.velocity, Vector2.Normalize(moveInput) * slowHoverSpeed, 0.28f);
        else
            owner.velocity *= 0.80f;

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 liveAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
            _aimDir = Vector2.Lerp(_aimDir, liveAim, 0.22f).SafeNormalize(liveAim);
            _aimAngle = _aimDir.ToRotation();
        }
        owner.ChangeDir(_aimDir.X >= 0f ? 1 : -1);
        float arm = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);

        bool stillHolding = _age < 28 || (_age < MaxHoldTicks && cp.IsChannelInputHeld(PrismHaloChakramPlayer.SkillPrismArray));
        if (!stillHolding && _releasedCountdown < 0)
            _releasedCountdown = 16;

        if (!_armedEmergencyWarp && _age >= PrismHaloChakramPlayer.EmergencyWarpArmHoldTicks)
        {
            _armedEmergencyWarp = true;
            cp.ArmEmergencyWarpProtocol();
        }

        if (_releasedCountdown < 0 && _spawnedCount < MaxChakramsTotal && _age >= _nextSpawnTick)
        {
            OpenNewPortalSlot(owner, _spawnedCount);
            _nextSpawnTick = _spawnedCount < 3 ? (_age + 4) : (_age + 16);
        }

        // Поток восходящих голографических данных вокруг командного ореола игрока!
        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 sp = owner.MountedCenter + Main.rand.NextVector2Circular(76f, 44f) + new Vector2(0f, 18f);
            ParticleSystem.Spawn(
                _armedEmergencyWarp ? EffectDrawing.ExoGoldSparkParticle : (_age % 4 == 0 ? EffectDrawing.ExoCyanDataParticle : EffectDrawing.ExoEmeraldShardParticle),
                sp, new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-6.5f, -2.5f)),
                Main.rand.NextFloat(0.65f, 1.25f), 18
            );
        }

        for (int k = 0; k < VisiblePortalSlots; k++)
        {
            ref PortalSlot s = ref _portals[k];
            if (!s.Active) continue;
            s.Age++;
            Vector2 pPos = ComputePortalWorld(owner, in s);

            if (s.Age % 3 == 0)
            {
                s.LagPos = pPos + Main.rand.NextVector2Circular(5.0f, 3.5f);
                s.LagRot = _spinRot - 0.55f;
            }

            if (!s.Launched && s.Age >= s.LaunchAtAge)
            {
                s.Launched = true;
                NPC? insideTgt = ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, pPos, out int pCnt);
                NPC? target = pCnt >= 2 ? insideTgt : CombatTargetingHelper.FindBossOrHighestHpTarget(pPos, 2600f);
                Vector2 outDir = target != null ? (target.Center - pPos).SafeNormalize(_aimDir) : _aimDir;
                Vector2 launchDir = outDir.RotatedBy(((k % 3) - 1) * 0.22f);

                // Эффектный вылет через 2 мини-кольца + глитч + техно-волна на выходе из зелёного портала!
                ExoChakramAfterglowSystem.EmitHyperMuzzleRings(pPos, launchDir, maxAge: 14);
                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(pPos, 150f + s.ScaleTier * 22f, launchDir.ToRotation(), 13);
                ExoChakramAfterglowSystem.EmitTechWave(pPos, launchDir, 4.5f, 18f, 130f + s.ScaleTier * 20f, isGold: _armedEmergencyWarp, maxAge: 16);

                if (Projectile.owner == Main.myPlayer)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        pPos,
                        launchDir * 4.2f,
                        ModContent.ProjectileType<ExoArrayHomingChakram>(),
                        Projectile.damage,
                        Projectile.knockBack,
                        Projectile.owner,
                        ai0: s.ScaleTier,
                        ai1: ItemType
                    );
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.36f - s.ScaleTier * 0.05f, Volume = 0.96f }, pPos);
                    EffectDrawing.SpawnExoBurst(pPos, 16, 5.5f, 20f);
                    EffectDrawing.SpawnParallaxNeedleWave(pPos, 14, 12f, 44f, _armedEmergencyWarp ? ExoGold : SciGreen, HoloWhite, 0.87f, 6, 15, 1.32f, coneAngle: launchDir.ToRotation(), coneSpread: 0.9f);
                }
            }

            if (s.Launched && s.Age >= s.LaunchAtAge + 14)
                s.Active = false;
        }

        if (_releasedCountdown >= 0)
        {
            _releasedCountdown--;
            if (_releasedCountdown <= 0)
                Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float openMain = Math.Clamp(_age / 10f, 0f, 1f);
        float closeMain = _releasedCountdown >= 0 ? Math.Clamp(_releasedCountdown / 16f, 0f, 1f) : 1f;
        float mainVis = openMain * closeMain;
        float warpProg = Math.Clamp(_age / (float)PrismHaloChakramPlayer.EmergencyWarpArmHoldTicks, 0f, 1f);
        float alert01 = _armedEmergencyWarp ? 1.0f : warpProg * 0.55f;

        // 1. МОЩНЫЙ ДВУХСЛОЙНЫЙ ГОЛОГРАФИЧЕСКИЙ КОМАНДНЫЙ ОРЕОЛ ЗА СПИНОЙ + ПЛАТФОРМА ПОД НОГАМИ!
        Vector2 matrixPos = owner.MountedCenter - _aimDir * 54f + new Vector2(0f, -26f);
        EffectDrawing.DrawExoChakramSciGrid(sb, matrixPos, 355f * mainVis, 355f * mainVis, time * 0.95f, alert01, 0.65f, 0.92f * mainVis, Projectile.identity * 3.1f);
        EffectDrawing.DrawExoChakramTechField(sb, matrixPos, 435f * mainVis, -time * 1.45f, alert01 * 0.55f, alert01, 0.68f * mainVis, Projectile.identity * 7.7f);
        EffectDrawing.DrawExoChakramSciGrid(sb, owner.Bottom + new Vector2(0f, 4f), 148f * mainVis, 46f * mainVis, 0f, alert01, 0.45f, 0.94f * mainVis, Projectile.identity * 5.3f);

        // Ладонный голографический командный фокус на вытянутой руке!
        Vector2 handFocus = owner.MountedCenter + _aimDir * 28f;
        EffectDrawing.DrawSapphireRays(sb, handFocus - Main.screenPosition, 88f * mainVis, time * 7.5f, TechDark, _armedEmergencyWarp ? ExoGold : SciGreen, HoloWhite, 0.88f * mainVis, 1.56f, 0.16f);

        // Полоса 3.5с Emergency Tech-Warp над персонажем
        EffectDrawing.DrawMeleeChargeBar(
            sb, owner.Bottom + new Vector2(0f, -68f), warpProg, widthPx: 102f,
            darkColor: TechDark,
            fillColor: _armedEmergencyWarp ? ExoGold : SciGreen,
            coreColor: HoloWhite
        );

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PrismHaloChakram>()].Value;
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 orig = tex.Size() * 0.5f;

        for (int k = 0; k < VisiblePortalSlots; k++)
        {
            ref readonly PortalSlot s = ref _portals[k];
            if (!s.Active) continue;

            Vector2 pWorld = ComputePortalWorld(owner, in s);
            float open01 = Math.Clamp(s.Age / 7f, 0f, 1f);
            float close01 = s.Launched ? (1f - Math.Clamp((s.Age - s.LaunchAtAge) / 14f, 0f, 1f)) : 1f;
            float pVis = open01 * close01;
            if (pVis <= 0.01f) continue;

            // 2. Плавный заострённый голографический кондуит от руки к порталу (ZERO резких прямоугольников!)
            Vector2 tDelta = pWorld - handFocus;
            float tLen = tDelta.Length();
            if (tLen > 16f)
            {
                Vector2 tMid = (handFocus + pWorld) * 0.5f;
                Color linkCol = _armedEmergencyWarp ? ExoGold : SciGreen;
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tMid, new Vector2[] { Vector2.Lerp(tMid, handFocus, 0.5f), handFocus }, 6.5f * pVis, TechDark, linkCol, HoloWhite, 0.80f * pVis, 0.72f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tMid, new Vector2[] { Vector2.Lerp(tMid, pWorld, 0.5f), pWorld }, 6.5f * pVis, TechDark, linkCol, HoloWhite, 0.80f * pVis, 0.72f);
            }

            // 3. Мягкий вертикальный голографический блик (SoftBloom + SharpCrossFlare, ZERO прямоугольных полос!) + сам зелёный портал!
            float pDiam = 114f + s.ScaleTier * 28f;
            Vector2 pScr = pWorld - Main.screenPosition;
            sb.Draw(bloom, pScr, null, EffectDrawing.Emission(SciGreen, 0.34f * pVis), 0f, bloom.Size() * 0.5f, new Vector2(pDiam * 0.55f, pDiam * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(pScr, MathHelper.PiOver2, 0.20f, pDiam * 1.15f * pVis, 7.5f * pVis, TechDark, SciGreen, HoloWhite, 0.72f * pVis, 0.22f);
            EffectDrawing.DrawExoChakramHoloPortal(sb, pWorld, pDiam * (0.45f + 0.55f * open01), _spinRot * 0.3f, pVis, s.Launched ? 0.95f : 0.72f, 0.98f * pVis, k * 7.3f + Projectile.identity);

            if (!s.Launched)
            {
                float growEase = 1f - MathF.Pow(1f - open01, 2.5f);
                float sc = Math.Clamp(0.21f + s.ScaleTier * 0.055f, 0.21f, 0.48f) * growEase;
                Vector2 scr = pWorld - Main.screenPosition;
                Vector2 lagScr = s.LagPos - Main.screenPosition;

                sb.Draw(glTex, lagScr + new Vector2(5f, 0f), null, EffectDrawing.Emission(SciGreen, 0.92f * open01), s.LagRot, orig, sc * 1.08f, SpriteEffects.None, 0f);
                sb.Draw(glTex, lagScr + new Vector2(-4f, 1f), null, EffectDrawing.Emission(ExoCyan, 0.65f * open01), s.LagRot, orig, sc * 1.04f, SpriteEffects.None, 0f);

                sb.Draw(tex, scr, null, Color.Lerp(SciGreen, Color.White, 0.65f) * open01, _spinRot, orig, sc, SpriteEffects.None, 0f);
                sb.Draw(glTex, scr, null, EffectDrawing.Emission(_armedEmergencyWarp ? ExoGold : SciGreen, 1.90f * open01), _spinRot, orig, sc, SpriteEffects.None, 0f);
                sb.Draw(glTex, scr, null, EffectDrawing.Emission(HoloWhite, 0.80f * open01), _spinRot, orig, sc, SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}

/// <summary>
/// УЛУЧШЕННЫЙ НАВЫК 3 — **Holo-Levitation Superlaser (`ExoHoloLaserHoldout` v92_3)**:
/// - Шире на `+40%` (`BeamWidthPx = 180f`!), КД `+6с` (`20с`);
/// - Скорость WASD-левитации `+30%` (`14.8 px/tick`) + **выброс ионных частиц от стороны движения**!
/// - **Взаимодействие с чакрамами:** если направить луч через стоящие чакрамы, лазер **автоматически рикошетит**
///   по цепочке чакрамов и перенаправляется прямо в ближайшую цель (внутри области призм при 2–3 чакрамах)!
/// - Объёмный 3D-лазер (`ExoChakramLaserBeam.fx`) + скользящие 3D-кольца энергии + лёгкое искажение пространства под лучом!
/// </summary>
public sealed class ExoHoloLaserHoldout : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const int ChargeTicks = 36;        // 0.60с зарядки
    private const int MaxBeamTicks = 300;      // До 5.0с удержания
    private const float BeamLengthPx = 1520f;
    private const float BeamWidthPx = 180f;    // +40% шире (было 128f!)
    private const float PrismAperturePx = 98f;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int ItemType => (int)Projectile.ai[0];

    private int _age;
    private int _beamAge;
    private int _fadeOutTicks = -1;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _lastMoveDir = Vector2.Zero;
    private float _aimAngle;

    // Вершины цепочки луча: [0]=дуло -> [1..k]=чакрамы-зеркала -> [last]=цель/конец луча!
    private const int MaxNodes = 6;
    private readonly Vector2[] _nodes = new Vector2[MaxNodes];
    private int _nodeCount;
    private int _prismRedirects;

    private bool IsFiring => _age >= ChargeTicks && _fadeOutTicks < 0;

    public bool IsLaserFiring => IsFiring;
    public Vector2 BackdropCenterWorld =>
        Main.player[Projectile.owner].active ? Main.player[Projectile.owner].MountedCenter : Projectile.Center;
    public float BackdropRotation => 0f;
    public float BackdropVis01 => _fadeOutTicks >= 0
        ? Math.Clamp(_fadeOutTicks / 10f, 0f, 1f)
        : Math.Clamp(_age / 10f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 7;
        Projectile.timeLeft = ChargeTicks + MaxBeamTicks + 20;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => IsFiring ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsFiring || _nodeCount < 2)
            return false;
        for (int s = 0; s < _nodeCount - 1; s++)
        {
            float c = 0f;
            float w = BeamWidthPx * (s == 0 ? 0.72f : 0.80f);
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _nodes[s], _nodes[s + 1], w, ref c))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float bounceBonus = 1f + _prismRedirects * 0.28f;
        modifiers.SourceDamage *= 1.38f * bounceBonus;
        modifiers.ArmorPenetration += 100;
        if (_prismRedirects >= 1 || _beamAge % 14 < 7)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, _aimDir, 0.90f, hit.Crit);
    }

    private static float DistPointToSegmentSq(Vector2 pt, Vector2 a, Vector2 b, out float projT)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 1e-4f) { projT = 0f; return Vector2.DistanceSquared(pt, a); }
        projT = Math.Clamp(Vector2.Dot(pt - a, ab) / lenSq, 0f, 1f);
        return Vector2.DistanceSquared(pt, a + ab * projT);
    }

    private void ComputeLaserRedirectChain(Player owner, bool triggerFlash)
    {
        Vector2 muzzle = owner.MountedCenter + _aimDir * 44f;
        Vector2 straightEnd = muzzle + _aimDir * BeamLengthPx;

        _nodeCount = 0;
        _nodes[_nodeCount++] = muzzle;
        _prismRedirects = 0;

        Span<Vector2> prisms = stackalloc Vector2[3];
        Span<int> pIds = stackalloc int[3];
        int pCnt = ExoPrismGeometry.CollectDeployedPositions(Projectile.owner, prisms, pIds);
        if (pCnt == 0)
        {
            _nodes[_nodeCount++] = straightEnd;
            return;
        }

        // Проверяем, направлен ли основной луч через какой-либо стоящий чакрам!
        int firstSlot = -1;
        float bestRayT = float.MaxValue;
        float apSq = PrismAperturePx * PrismAperturePx;
        for (int k = 0; k < pCnt; k++)
        {
            float dSq = DistPointToSegmentSq(prisms[k], muzzle, straightEnd, out float pt);
            if (dSq <= apSq && pt > 0.01f && pt < bestRayT)
            {
                bestRayT = pt;
                firstSlot = k;
            }
        }

        if (firstSlot < 0)
        {
            _nodes[_nodeCount++] = straightEnd;
            return;
        }

        // Лазер попал в чакрам -> рикошетим через стоящие чакрамы и автоматически наводим на ближайшую цель!
        Span<bool> visited = stackalloc bool[3];
        int cur = firstSlot;
        while (cur >= 0 && _nodeCount < MaxNodes - 1)
        {
            visited[cur] = true;
            _nodes[_nodeCount++] = prisms[cur];
            _prismRedirects++;

            if (triggerFlash && Main.projectile[pIds[cur]].ModProjectile is ExoDeployedChakram dep)
                dep.TriggerPrismGlitchFlash(12, 160f);

            int next = -1;
            float bestNextSq = float.MaxValue;
            for (int k = 0; k < pCnt; k++)
            {
                if (visited[k]) continue;
                float dSq = Vector2.DistanceSquared(prisms[cur], prisms[k]);
                if (dSq < bestNextSq)
                {
                    bestNextSq = dSq;
                    next = k;
                }
            }
            cur = next;
        }

        // Автоматический рикошет из последнего чакрама в ближайшую цель (внутри области призм при 2-3 чакрамах, или ближайшую при 1 чакраме)!
        Vector2 lastPos = _nodes[_nodeCount - 1];
        NPC? tgt = pCnt >= 2
            ? ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, lastPos, out _)
            : ExoPrismGeometry.FindNearestEnemy(lastPos, 1750f);

        if (tgt != null)
        {
            Vector2 dToTgt = (tgt.Center - lastPos).SafeNormalize(_aimDir);
            _nodes[_nodeCount++] = tgt.Center + dToTgt * 145f;
        }
        else
        {
            _nodes[_nodeCount++] = lastPos + _aimDir * 720f;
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

        var cp = owner.GetModPlayer<PrismHaloChakramPlayer>();
        cp.KeepHoloLaserChannel(3);

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            ExoChakramAfterglowSystem.EmitSciGridBurst(owner.MountedCenter, 80f, 250f, alertGold01: 0.25f, maxAge: 20);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.94f }, owner.MountedCenter);
                if (Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, ExoCyan, "✦ CHARGING HOLO-SUPERLASER (0.6s • HOLD!) ✦", dramatic: true);
            }
        }

        _age++;
        Projectile.Center = owner.MountedCenter;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // 1. ТЕХНОЛОГИЧЕСКАЯ ЛЕВИТАЦИЯ: скорость +30% (14.8 px/tick) + идеальный WASD + бесконечный полёт!
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        if (owner.wingTimeMax > 0) owner.wingTime = owner.wingTimeMax;
        if (owner.rocketTimeMax > 0) owner.rocketTime = owner.rocketTimeMax;

        Vector2 moveInput = Vector2.Zero;
        if (owner.controlLeft) moveInput.X -= 1f;
        if (owner.controlRight) moveInput.X += 1f;
        if (owner.controlUp || owner.controlJump) moveInput.Y -= 1f;
        if (owner.controlDown) moveInput.Y += 1f;

        const float crispLevSpeed = 14.8f; // +30% скорости во время каста (было 11.4f!)
        if (moveInput.LengthSquared() > 0.01f)
        {
            _lastMoveDir = Vector2.Normalize(moveInput);
            owner.velocity = Vector2.Lerp(owner.velocity, _lastMoveDir * crispLevSpeed, 0.50f);

            // ВЫБРОС ПАРТИКЛОВ ОТ СТОРОНЫ ДВИЖЕНИЯ (реактивные ионные струи противоположно moveInput!)
            if (!Main.dedServ)
            {
                Vector2 exhaustDir = -_lastMoveDir;
                Vector2 perpM = new Vector2(-exhaustDir.Y, exhaustDir.X);
                for (int j = 0; j < 2; j++)
                {
                    Vector2 spawnPos = owner.MountedCenter + exhaustDir * 14f + perpM * Main.rand.NextFloat(-14f, 14f);
                    Vector2 jetVel = exhaustDir * Main.rand.NextFloat(8.5f, 16.5f) + perpM * Main.rand.NextFloat(-2.2f, 2.2f);
                    ParticleSystemStyle st = (j == 0)
                        ? (_age % 2 == 0 ? EffectDrawing.ExoPrismNeedleParticle : EffectDrawing.ExoCyanDataParticle)
                        : EffectDrawing.ExoEmeraldShardParticle;
                    ParticleSystem.Spawn(st, spawnPos, jetVel, Main.rand.NextFloat(0.68f, 1.25f), Main.rand.Next(10, 17));
                }
            }
        }
        else
        {
            _lastMoveDir = Vector2.Zero;
            owner.velocity *= 0.62f;
        }

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 liveAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
            float turnSpd = IsFiring ? 0.14f : 0.28f;
            _aimDir = Vector2.Lerp(_aimDir, liveAim, turnSpd).SafeNormalize(liveAim);
            _aimAngle = _aimDir.ToRotation();
        }
        owner.ChangeDir(_aimDir.X >= 0f ? 1 : -1);
        float arm = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.18f * owner.direction);

        if (_age == ChargeTicks)
        {
            Vector2 muzzle = owner.MountedCenter + _aimDir * 52f;
            ComputeLaserRedirectChain(owner, triggerFlash: true);
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(muzzle, 260f, _aimAngle, 16);
            ExoChakramAfterglowSystem.EmitSciGridBurst(muzzle, 95f, 340f, alertGold01: 0.65f, maxAge: 22);
            ExoChakramAfterglowSystem.EmitTechWave(muzzle, _aimDir, 6.4f, 36f, 290f, isGold: true, maxAge: 20);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.16f, Volume = 1.0f }, muzzle);
                if (Projectile.owner == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.32f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(muzzle, _aimDir, 11.0f, 12f, 12, 2000f));
                }
            }
        }

        if (_age >= ChargeTicks)
        {
            ComputeLaserRedirectChain(owner, triggerFlash: _beamAge % 14 == 1);

            if (_fadeOutTicks < 0)
            {
                _beamAge++;
                bool held = _beamAge < 12 || (_beamAge < MaxBeamTicks && cp.IsChannelInputHeld(PrismHaloChakramPlayer.SkillHoloLaser));
                if (!held)
                    _fadeOutTicks = 10;

                if (!Main.dedServ)
                {
                    Vector2 muzzle = owner.MountedCenter + _aimDir * 52f;
                    Lighting.AddLight(muzzle, new Vector3(0.32f, 1.0f, 0.88f));
                    if (_beamAge % 12 == 0)
                    {
                        SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.36f, Volume = 0.68f }, muzzle);
                        ExoChakramAfterglowSystem.EmitTechWave(muzzle + _aimDir * 24f, _aimDir, 8.2f, 28f, 185f, isGold: _beamAge % 24 == 0, maxAge: 14);
                    }
                    // Несильное искажение пространства вдоль луча (периодический мягкий Fisheye-импульс!)
                    if (_beamAge % 16 == 8 && Projectile.owner == Main.myPlayer && _nodeCount >= 2)
                    {
                        Vector2 warpSpot = Vector2.Lerp(_nodes[0], _nodes[1], 0.32f);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, warpSpot, -0.14f, 0.84f, 0.12f, owner.HeldItem, 0.65f);
                    }
                    if (_beamAge % 2 == 0 && _nodeCount >= 2)
                    {
                        Vector2 segA = _nodes[0];
                        Vector2 segB = _nodes[1];
                        Vector2 sDir = (segB - segA).SafeNormalize(_aimDir);
                        Vector2 perp = new Vector2(-sDir.Y, sDir.X);
                        Vector2 sp = Vector2.Lerp(segA, segB, Main.rand.NextFloat(0.05f, 0.90f)) + perp * Main.rand.NextFloat(-56f, 56f);
                        ParticleSystem.Spawn(
                            _beamAge % 4 == 0 ? EffectDrawing.ExoGoldSparkParticle : EffectDrawing.ExoPrismNeedleParticle,
                            sp, sDir * Main.rand.NextFloat(16f, 28f) + perp * Main.rand.NextFloat(-5f, 5f),
                            Main.rand.NextFloat(0.75f, 1.40f), 14
                        );
                    }
                }
            }
            else
            {
                _fadeOutTicks--;
                if (_fadeOutTicks <= 0)
                    Projectile.Kill();
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Голографическая антиграв-платформа + направленная реактивная вспышка от стороны движения!
        float platFade = _fadeOutTicks >= 0 ? Math.Clamp(_fadeOutTicks / 10f, 0f, 1f) : Math.Clamp(_age / 8f, 0f, 1f);
        EffectDrawing.DrawExoChakramSciGrid(sb, owner.Bottom + new Vector2(0f, 4f), 140f, 44f, 0f, IsFiring ? 0.45f : 0.0f, 0.35f, 0.92f * platFade, Projectile.identity * 2.1f);
        if (_lastMoveDir.LengthSquared() > 0.1f)
        {
            Vector2 jetPos = owner.MountedCenter - _lastMoveDir * 24f;
            EffectDrawing.DrawSharpCrossFlare(jetPos - Main.screenPosition, (-_lastMoveDir).ToRotation(), 0.18f, 92f * platFade, 9f, TechDark, ExoCyan, PrismWhite, 0.88f * platFade, 0.32f);
        }

        Vector2 muzzle = owner.MountedCenter + _aimDir * 44f;

        if (_age < ChargeTicks)
        {
            float c01 = Math.Clamp(_age / (float)ChargeTicks, 0f, 1f);
            float ease = c01 * c01;

            EffectDrawing.DrawExoChakramSciGrid(sb, muzzle, MathHelper.Lerp(240f, 128f, ease), MathHelper.Lerp(240f, 128f, ease), _aimAngle + time * 4f, c01 * 0.8f, 0.55f, 0.90f * c01, Projectile.identity * 4.3f);

            Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
            for (int k = 0; k < 3; k++)
            {
                float dist = MathHelper.Lerp(170f - k * 36f, 24f + k * 30f, ease);
                float rad = MathHelper.Lerp(96f, 42f + k * 20f, ease);
                Vector2 rPos = owner.MountedCenter + _aimDir * dist;
                EffectDrawing.Draw3DGyroscopeQuad(sb, glTex, rPos, rad, time * (k % 2 == 0 ? 12f : -12f), 0f, 1.18f, _aimAngle, (k == 2 ? ExoGold : (k == 1 ? SciGreen : ExoCyan)) * (0.90f * c01), additive: true);
            }

            Texture2D pix = TextureAssets.MagicPixel.Value;
            sb.Draw(pix, muzzle - Main.screenPosition, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(SciGreen, 0.55f * c01), _aimAngle, new Vector2(0f, 0.5f), new Vector2(BeamLengthPx * c01, 2.4f), SpriteEffects.None, 0f);
            EffectDrawing.DrawSapphireRays(sb, muzzle - Main.screenPosition, 145f * c01, time * 7.5f, TechDark, ExoCyan, PrismWhite, 0.95f * c01, 1.60f, 0.17f);
            return false;
        }

        // 2. ОБЪЁМНЫЙ (+40% ШИРЕ!) ТЕХНОЛОГИЧНЫЙ ЛАЗЕР + ВСЕ ЕГО РИКОШЕТЫ ЧЕРЕЗ ЧАКРАМЫ!
        float beamEnv = _fadeOutTicks >= 0
            ? Math.Clamp(_fadeOutTicks / 10f, 0f, 1f)
            : Math.Clamp(_beamAge / 5f, 0f, 1f);

        for (int s = 0; s < _nodeCount - 1; s++)
        {
            Vector2 a = _nodes[s];
            Vector2 b = _nodes[s + 1];
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 20f) continue;
            Vector2 dir = delta / len;
            float rot = dir.ToRotation();
            float segW = BeamWidthPx * (s == 0 ? 1.0f : (1.06f + s * 0.08f)) * (0.45f + 0.55f * beamEnv);

            // Основной объёмный луч с искажением + вторичный мягкий ореол объёма!
            float segRed = s >= 1 ? 0.92f : 0f;
            EffectDrawing.DrawExoChakramLaserBeam(sb, a, dir, len, segW, 0.35f + 0.65f * beamEnv, 0.98f * beamEnv, Projectile.identity * 5.7f + s * 3.1f, alertRed01: segRed);

            // Скользящие 3D объёмные кольца энергии вдоль луча!
            int ringCnt = Math.Clamp((int)(len / 280f), 1, 4);
            for (int rIdx = 0; rIdx < ringCnt; rIdx++)
            {
                float ru = (time * 2.4f + rIdx / (float)ringCnt + s * 0.25f) % 1f;
                Vector2 rPos = Vector2.Lerp(a, b, ru);
                float rFade = MathF.Sin(ru * MathHelper.Pi) * beamEnv;
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, rPos, segW * 0.62f, time * 14f + rIdx, 0f, 1.24f, rot, (s >= 1 ? ExoGold : ExoCyan) * (0.82f * rFade), additive: true);
            }

            EffectDrawing.DrawUltraHDLightning(
                sb, a - Main.screenPosition, b - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 7.1f + s * 11.3f, thicknessPx: 3.4f * beamEnv, maxDisplacementPx: 30f * beamEnv,
                opacity: 0.88f * beamEnv, darkShadowColor: TechDark, primaryGlowColor: s >= 1 ? ExoGold : SciGreen, coreColor: PrismWhite, spawnBranches: true
            );

            if (s < _nodeCount - 2 || _prismRedirects > 0)
            {
                Vector2 bScr = b - Main.screenPosition;
                EffectDrawing.DrawSapphireRays(sb, bScr, 175f * beamEnv, time * 8.4f + s, TechDark, ExoGold, PrismWhite, 0.95f * beamEnv, 1.64f, 0.18f);
                EffectDrawing.DrawSharpCrossFlare(bScr, rot, 0.16f, 290f * beamEnv, 18f * beamEnv, TechDark, ExoGold, PrismWhite, 0.95f * beamEnv, 0.48f);
            }
        }

        // 3 вращающихся 3D-линзы чакрама в основании лазера!
        Texture2D glTexF = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        for (int k = 0; k < 3; k++)
        {
            Vector2 lPos = owner.MountedCenter + _aimDir * (30f + k * 36f);
            float rad = (58f + k * 28f) * beamEnv;
            EffectDrawing.Draw3DGyroscopeQuad(sb, glTexF, lPos, rad, time * (k % 2 == 0 ? 15f : -15f), 0f, 1.18f, _aimAngle, (k == 2 ? ExoGold : (k == 1 ? SciGreen : ExoCyan)) * (0.96f * beamEnv), additive: true);
        }

        Vector2 muzScr = muzzle - Main.screenPosition;
        EffectDrawing.DrawSapphireRays(sb, muzScr, 220f * beamEnv, time * 8.2f, TechDark, ExoCyan, PrismWhite, 0.96f * beamEnv, 1.66f, 0.18f);
        EffectDrawing.DrawSharpCrossFlare(muzScr, _aimAngle, 0.16f, 390f * beamEnv, 22f * beamEnv, TechDark, ExoGold, PrismWhite, 0.96f * beamEnv, 0.45f);
        return false;
    }
}

/// <summary>
/// ЛКМ Prism-Halo Chakram (<3 чакрамов) — 4-шаговое комбо с Тактическим Радар-Шлейфом (`ExoChakramSlash.fx`):
/// - Радиус поражения `-15%` (`365 / 386 / 408 / 463px`);
/// - **УБРАН остаточный шлейф-сетка** (в `OnKill` больше нет залипающей сетки!).
/// </summary>
public sealed class ExoChakramComboHoldout : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private bool IsWhirlwind => ComboStep == 2;
    private bool IsFinale360 => ComboStep == 3;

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
    private float _scaleY = 0.46f;
    private float _scaleY2 = 0.46f;
    private bool _secondTickReset;
    private float _prevExitAng;
    private bool _hasPrevBlend;
    private float _lastVisAng;

    // -15% радиус поражения чакрама (было 430 / 455 / 480 / 545 -> 365 / 386 / 408 / 463)!
    private float ReachPx => ComboStep switch { 0 => 365f, 1 => 386f, 2 => 408f, _ => 463f };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsFinale360 ? 14f : (ReachPx * 0.14f));

    private Vector2 ComputeFlyingChakramPos(Player owner)
    {
        Vector2 pivot = GetPivot(owner);
        float la = _bladeAng - _planeRot;
        float orbitR = ReachPx * 0.74f;
        return pivot + new Vector2(MathF.Cos(la) * orbitR, MathF.Sin(la) * orbitR * _scaleY).RotatedBy(_planeRot);
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

    public override void SetDefaults()
    {
        Projectile.width = 54;
        Projectile.height = 54;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 36;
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
        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsWhirlwind || IsFinale360)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.48f, _scaleY + 0.16f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.05f,
            1 => 1.15f,
            2 => 0.80f,
            _ => _secondTickReset ? 1.80f : 0.96f
        };
        modifiers.ArmorPenetration += IsFinale360 ? 78 : 56;
        if (IsFinale360 && _secondTickReset)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = ComboStep switch { 0 => 0.58f, 1 => 0.66f, 2 => 0.78f, _ => _secondTickReset ? 1.08f : 0.80f };
        if (owner.active)
            owner.GetModPlayer<PrismHaloChakramPlayer>().TriggerBladeHitFlash(pwr);

        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(_aimDir), pwr, hit.Crit || (IsFinale360 && _secondTickReset));
    }

    public override void OnKill(int timeLeft)
    {
        // Пункт 1: БЕЗ остаточного шлейфа-сетки! Записываем только плавный угол выхода для следующего шага комбо.
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismHaloChakramPlayer>().RecordComboExitAngle(_lastVisAng);
    }

    private static float SmoothCircularEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float sInOut = t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2.2f) * 0.5f;
        float snapOut = 1f - MathF.Pow(1f - t, 3.0f);
        return MathHelper.Lerp(sInOut, snapOut, 0.48f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<PrismHaloChakramPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (cp.LastComboExitTicks > 0)
            {
                _hasPrevBlend = true;
                _prevExitAng = cp.LastComboExitAngle;
            }

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.16f * _facing;
                    _scaleY = 0.42f;
                    _startAng = _aimAngle - 2.15f * _facing;
                    _totalSpan = 4.45f;
                    break;
                case 1:
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.34f * _facing;
                    _scaleY = 0.48f;
                    _startAng = _aimAngle + 2.25f * _facing;
                    _totalSpan = 4.65f;
                    break;
                case 2:
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.44f * _facing;
                    _planeRot2 = _aimAngle - 0.44f * _facing;
                    _scaleY = 0.50f;
                    _scaleY2 = 0.50f;
                    _startAng = _aimAngle - 2.45f * _facing;
                    _totalSpan = MathHelper.TwoPi * 0.96f;
                    break;
                default:
                    _swingDir = -_facing;
                    _planeRot = _aimAngle + 0.12f * _facing;
                    _planeRot2 = _aimAngle - 0.36f * _facing;
                    _scaleY = 0.48f;
                    _scaleY2 = 0.66f;
                    _startAng = _aimAngle + 2.55f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.15f;
                    ExoChakramAfterglowSystem.EmitSciGridBurst(owner.MountedCenter, 72f, 220f, alertGold01: 0.35f, maxAge: 18);
                    break;
            }

            if (ComboStep >= 2)
                cp.ReportBladeRaysBoost(IsFinale360 ? 1.12f : 0.85f, DurationTicks);

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.22f, 1 => 0.30f, 2 => 0.38f, _ => -0.10f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.92f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 24f, IsFinale360 ? 18 : 10, 12f, 38f, SciGreen, PrismWhite, 0.88f, 6, 15, 1.20f, coneAngle: _aimAngle, coneSpread: 1.4f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_secondTickReset && ((IsWhirlwind && t >= 0.44f) || (IsFinale360 && t >= 0.48f)))
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();
            if (IsFinale360 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.96f }, owner.MountedCenter);
        }

        float ease = SmoothCircularEase(t);
        _sweptRad = _totalSpan * ease;
        _bladeAng = _startAng + _swingDir * _sweptRad;

        Vector2 flyPos = ComputeFlyingChakramPos(owner);
        float toFlyAng = (flyPos - owner.MountedCenter).ToRotation();
        float visAng = toFlyAng;
        if (_hasPrevBlend && _age <= 2)
        {
            float b01 = _age / 2f;
            float diff = MathHelper.WrapAngle(toFlyAng - _prevExitAng);
            visAng = _prevExitAng + diff * (b01 * b01 * (3f - 2f * b01));
        }
        _lastVisAng = visAng;

        float arm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm);
        float sc = IsFinale360 ? 0.23f : (IsWhirlwind ? 0.22f : 0.21f);
        bool behind = MathF.Sin(_bladeAng - _planeRot) < -0.35f;
        cp.ReportFlyingChakramPose(flyPos, _bladeAng * 2.2f, scale: sc, behindPlayer: behind);

        if (_age % 2 == 0)
            cp.RecordChakramAfterimage(flyPos, _bladeAng * 2.2f, sc, ComboStep >= 2 ? 10 : 7);

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        // Плавный чистый fade-out к концу удара, раз остаточный шлейф убран!
        float env = MathF.Min(1f, t * 5.0f) * (1f - Math.Clamp((t - 0.72f) / 0.28f, 0f, 1f));

        float sweptVis = Math.Clamp((_sweptRad - 0.12f) / 0.36f, 0f, 1f);
        if (sweptVis <= 0.02f || env <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float maxArc = IsFinale360 ? 5.95f : 4.75f;
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.35f, maxArc);

        EffectDrawing.DrawExoChakramSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.98f,
            IsFinale360 ? 1.0f : 0.88f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        if (IsWhirlwind || IsFinale360)
        {
            EffectDrawing.DrawExoChakramSlash(
                Main.spriteBatch, pivot, ReachPx * 0.90f, _bladeAng + MathHelper.Pi, _swingDir,
                Math.Clamp(dynArc * 0.86f, 0.35f, maxArc), _planeRot2, _scaleY2,
                env * sweptVis * 0.88f, 0.95f, Projectile.identity * 11.7f
            );
        }

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsFinale360 ? 235f : 175f) * env * sweptVis, IsFinale360 ? 14f : 10f,
            TechDark, IsFinale360 ? ExoGold : SciGreen, PrismWhite, 0.94f * env * sweptVis, 0.62f
        );

        return false;
    }
}

/// <summary>
/// Технологичный телепорт к стоящему чакраму (Навык 1 на чакрам · КД 8с · v92_3!):
/// - Прибытие на чакрам -> **игрок ровно `0.25 сек` (`15` тиков) НЕУЯЗВИМ** (с живым радар-прицелом в курсор!);
/// - Ровно через **`0.25 сек`** после блинка происходит мощнейший разворотный удар (`560px`, -15% радиуса) СТРОГО в сторону курсора!
/// </summary>
public sealed class ExoChakramWarpCleaveHoldout : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    public const int ModeWarpCleave = 0;

    private const int BlinkTick = 3;
    private const int WindupTicksAfterBlink = 15; // Ровно 0.25 сек неуязвимости и прицеливания!
    private const int StrikeStartTick = BlinkTick + WindupTicksAfterBlink; // 18
    private const int TotalTicks = StrikeStartTick + 14; // 32
    private const float CleaveRadiusPx = 560f; // -15% от 660px!

    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int ItemType => (int)Projectile.ai[1];
    private int TargetChakramProjIdx => (int)Projectile.ai[2];

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private bool _didWarp;
    private bool _didStrike;
    private float _cleaveSwept;
    private float _cleaveAng;

    public float BackdropVis01 => (_age >= BlinkTick && _age < StrikeStartTick)
        ? Math.Clamp((_age - BlinkTick) / 4f, 0f, 1f)
        : (_age >= StrikeStartTick ? (1f - Math.Clamp((_age - StrikeStartTick) / 14f, 0f, 1f)) : 0f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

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
        Projectile.timeLeft = TotalTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= StrikeStartTick && _age <= TotalTicks - 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < StrikeStartTick)
            return false;
        Player owner = Main.player[Projectile.owner];
        Vector2 piv = owner.MountedCenter + _aimDir * 64f;
        Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, piv) <= CleaveRadiusPx * CleaveRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 5.20f;
        modifiers.ArmorPenetration += 96;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismHaloChakramPlayer>().TriggerBladeHitFlash(1.18f);
        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, _aimDir, 1.18f, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<PrismHaloChakramPlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;

            Vector2 dest = _startWorld;
            if (TargetChakramProjIdx >= 0 && TargetChakramProjIdx < Main.maxProjectiles && Main.projectile[TargetChakramProjIdx].active)
                dest = Main.projectile[TargetChakramProjIdx].Center;
            _endWorld = dest;
            cp.KeepCombatProtection(fullImmuneTicks: BlinkTick + WindupTicksAfterBlink, contactImmuneTicks: BlinkTick + WindupTicksAfterBlink);
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(_startWorld, 165f, _aimAngle, 14);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.40f, Volume = 0.96f }, _startWorld);
            Projectile.timeLeft = TotalTicks + 4;
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        cp.KeepTechAfterimages(8);

        if (_age < BlinkTick)
        {
            cp.KeepWarpDashForm(_aimDir, 3);
            owner.velocity = Vector2.Zero;
        }
        else if (_age == BlinkTick && !_didWarp)
        {
            _didWarp = true;
            ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _endWorld, out Vector2 landed);
            ExoChakramAfterglowSystem.EmitWarpCorridor(_startWorld, landed, widthPx: 18f, isEmergencyGold: false, maxAge: 22);

            // Ровно 0.25с (15 тиков) полной неуязвимости после блинка!
            cp.KeepCombatProtection(fullImmuneTicks: WindupTicksAfterBlink, contactImmuneTicks: WindupTicksAfterBlink);

            if (TargetChakramProjIdx >= 0 && TargetChakramProjIdx < Main.maxProjectiles
                && Main.projectile[TargetChakramProjIdx].active
                && Main.projectile[TargetChakramProjIdx].ModProjectile is ExoDeployedChakram dep)
            {
                dep.TriggerPrismGlitchFlash(16, 200f);
                // Блинк на призму УНИЧТОЖАЕТ призму — она исчезает!
                Main.projectile[TargetChakramProjIdx].Kill();
            }
        }
        else if (_age < StrikeStartTick)
        {
            // 0.25с окно неуязвимости и живого радар-наведения в сторону курсора перед взрывным ударом!
            owner.velocity *= 0.78f;
            if (Projectile.owner == Main.myPlayer)
            {
                _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
                _aimAngle = _aimDir.ToRotation();
                _facing = _aimDir.X >= 0f ? 1 : -1;
            }
            owner.ChangeDir(_facing);

            float w01 = (_age - BlinkTick) / (float)WindupTicksAfterBlink;
            float orbitA = _aimAngle + w01 * MathHelper.TwoPi * 1.4f * _facing;
            Vector2 chargePos = owner.MountedCenter + orbitA.ToRotationVector2() * MathHelper.Lerp(62f, 26f, w01);
            float armW = _aimAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armW);
            cp.ReportFlyingChakramPose(chargePos, orbitA * 3.0f, scale: 0.24f, behindPlayer: false);
        }
        else
        {
            // Ровно через 0.25с после блинка -> мощный разворотный удар СТРОГО в сторону курсора!
            if (!_didStrike)
            {
                _didStrike = true;
                if (Projectile.owner == Main.myPlayer)
                {
                    _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                }
                owner.ChangeDir(_facing);
                Projectile.ResetLocalNPCHitImmunity();

                Vector2 landed = owner.MountedCenter;
                ExoChakramAfterglowSystem.EmitTechWave(landed, _aimDir, 4.5f, 28f, 270f, isGold: true, maxAge: 20);
                ExoChakramAfterglowSystem.EmitSciGridBurst(landed + _aimDir * 64f, 90f, 340f, alertGold01: 0.75f, maxAge: 20);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.14f, Volume = 1.0f }, landed);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f, Volume = 1.0f }, landed);
                    EffectDrawing.SpawnParallaxNeedleWave(landed, 28, 15f, 62f, ExoGold, PrismWhite, 0.87f, 8, 20, 1.48f, coneAngle: _aimAngle, coneSpread: 1.45f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, ExoGold, "✦ PRISM WARP-CLEAVE! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, landed, -0.32f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(landed, _aimDir, 10.5f, 12f, 11, 1900f));
                    }
                }
            }

            owner.velocity *= 0.82f;
            float ct = MathHelper.Clamp((_age - StrikeStartTick) / (float)(TotalTicks - StrikeStartTick), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - ct, 2.8f);
            _cleaveSwept = MathHelper.TwoPi * 1.08f * ease;
            _cleaveAng = (_aimAngle - 2.45f * _facing) + _facing * _cleaveSwept;

            Vector2 piv = owner.MountedCenter + _aimDir * 64f;
            float planeR = _aimAngle + 0.14f * _facing;
            float la = _cleaveAng - planeR;
            Vector2 flyC = piv + new Vector2(MathF.Cos(la) * 395f, MathF.Sin(la) * 395f * 0.48f).RotatedBy(planeR);

            float armC = (flyC - owner.MountedCenter).ToRotation() - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armC);
            cp.ReportFlyingChakramPose(flyC, _cleaveAng * 2.6f, scale: 0.25f, behindPlayer: false);

            if (_age == TotalTicks && !Main.dedServ)
            {
                ExoChakramAfterglowSystem.EmitSlash(piv, 552f, _cleaveAng, _facing, 5.90f, planeR, 0.48f, 0.90f, 14);
            }
        }

        Projectile.Center = owner.MountedCenter;
        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age < BlinkTick)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;

        // Во время 0.25с неуязвимого окна прицеливания рисуем сжимающуюся радар-матрицу и лазер наведения в курсор!
        if (_age < StrikeStartTick)
        {
            float w01 = Math.Clamp((_age - BlinkTick) / (float)WindupTicksAfterBlink, 0f, 1f);
            float diam = MathHelper.Lerp(230f, 118f, w01 * w01);
            EffectDrawing.DrawExoChakramSciGrid(sb, owner.MountedCenter, diam, diam, _aimAngle + w01 * 2.2f, w01, 0.55f, 0.94f, Projectile.identity * 5.1f);
            Texture2D pix = TextureAssets.MagicPixel.Value;
            sb.Draw(pix, owner.MountedCenter - Main.screenPosition, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(ExoGold, 0.65f * w01), _aimAngle, new Vector2(0f, 0.5f), new Vector2(CleaveRadiusPx * w01, 2.8f), SpriteEffects.None, 0f);
            return false;
        }

        if (_cleaveSwept < 0.15f)
            return false;

        float ct = MathHelper.Clamp((_age - StrikeStartTick) / (float)(TotalTicks - StrikeStartTick), 0f, 1f);
        float env = MathF.Min(1f, ct * 5f) * MathHelper.Lerp(1.0f, 0.88f, ct);
        Vector2 piv = owner.MountedCenter + _aimDir * 64f;
        float dynArc = Math.Clamp(_cleaveSwept * 0.96f, 0.45f, 5.95f);

        EffectDrawing.DrawExoChakramSlash(sb, piv, 552f, _cleaveAng, _facing, dynArc, _aimAngle + 0.14f * _facing, 0.48f, 0.98f * env, 1.0f, Projectile.identity * 4.3f);
        EffectDrawing.DrawExoChakramSlash(sb, piv, 510f, _cleaveAng + MathHelper.Pi, -_facing, Math.Clamp(dynArc * 0.88f, 0.45f, 5.6f), _aimAngle - 0.24f * _facing, 0.56f, 0.90f * env, 0.95f, Projectile.identity * 11.7f);
        return false;
    }
}


/// <summary>
/// ПАССИВКА №1 — **Sat-Link Orbital Strike (`ExoOrbitalStrikeDirector`)**:
/// Активируется автоматически после >8.0с использования чакрама!
/// - В небе (`640px` над целью) открывается горизонтальный 2.5D/3D портал Дрэйдона (`ExoChakramOrbitalPortal.fx`)
///   с 3 спускающимися 3D-кольцами коллиматора и мягкой зелёной сеткой позади (`PostDrawTiles`);
/// - `0.55с` (`33` тика) тактического наведения с радар-сеткой `ExoChakramSciGrid.fx` на цели;
/// - **3 последовательных нарастающих вертикальных орбитальных лазера** (`150px -> 225px -> 330px`) вниз
///   через объёмный `ExoChakramLaserBeam.fx` + внутреннюю `DrawUltraHDLightning` + горизонтальные 3D shockwave-кольца
///   и дождь двоичных цифр `0/1` (в красной зоне призм переходит в алый овердрайв с `+20%` урона!).
/// ai[0] = targetNpcIdx (-1 если по точке), ai[1] = isRedOverdrive (1 = да), ai[2] = itemType.
/// </summary>
public sealed class ExoOrbitalStrikeDirector : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private const float SkyHeightPx = 640f;
    private const float BeamDropPx = 1080f;
    private const int LockOnTicks = 33;        // 0.55с телеграф и раскрытие портала
    private const int Wave1Start = 33;         // Волна 1: 33..57 (150px)
    private const int Wave1End = 57;
    private const int Wave2Start = 65;         // Волна 2: 65..91 (225px)
    private const int Wave2End = 91;
    private const int Wave3Start = 99;         // Волна 3: 99..133 (330px!)
    private const int Wave3End = 133;
    private const int TotalTicks = 152;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color AlertRed = new(255, 30, 58);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private bool RedOverdrive => Projectile.ai[1] >= 0.5f;
    private int ItemType => (int)Projectile.ai[2];

    private int _age;
    private Vector2 _focusWorld;
    private float _seed;

    public bool IsRedOverdrive => RedOverdrive;
    public Vector2 ImpactFocusWorld => _focusWorld;
    public Vector2 SkyPortalWorld => _focusWorld + new Vector2(0f, -SkyHeightPx);
    public float BackdropVis01 => Math.Clamp(_age / 14f, 0f, 1f) * Math.Clamp((TotalTicks - _age) / 18f, 0f, 1f);

    public int ActiveWaveIndex
    {
        get
        {
            if (_age >= Wave1Start && _age <= Wave1End) return 1;
            if (_age >= Wave2Start && _age <= Wave2End) return 2;
            if (_age >= Wave3Start && _age <= Wave3End) return 3;
            return 0;
        }
    }

    public bool IsBeamActive => ActiveWaveIndex > 0;

    private float CurrentBeamWidthPx => ActiveWaveIndex switch
    {
        1 => 150f,
        2 => 225f,
        3 => 330f,
        _ => 0f
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;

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
        Projectile.localNPCHitCooldown = 8;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => IsBeamActive ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsBeamActive)
            return false;
        Vector2 top = SkyPortalWorld;
        Vector2 bot = top + new Vector2(0f, BeamDropPx);
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), top, bot, CurrentBeamWidthPx * 0.78f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float baseMult = ActiveWaveIndex switch { 1 => 2.35f, 2 => 3.15f, _ => 4.40f };
        if (RedOverdrive)
            baseMult *= 1.20f;
        modifiers.SourceDamage *= baseMult;
        modifiers.ArmorPenetration += 100;
        if (ActiveWaveIndex >= 2)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            ExoChakramAfterglowSystem.EmitHitImpact(target.Center, Vector2.UnitY, 0.90f + ActiveWaveIndex * 0.12f, hit.Crit);
    }

    private void OnWaveFireStart(Player owner, int wave)
    {
        Projectile.ResetLocalNPCHitImmunity();
        float diam = 210f + wave * 90f;
        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(SkyPortalWorld, diam, MathHelper.PiOver2, 16);
        ExoChakramAfterglowSystem.EmitSciGridBurst(_focusWorld, 90f, diam * 1.15f, alertGold01: wave == 3 ? 0.85f : 0.25f, maxAge: 22);
        ExoChakramAfterglowSystem.EmitTechWave(_focusWorld, Vector2.UnitY, 0f, 34f, 180f + wave * 85f, isGold: wave == 3, maxAge: 22);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.08f - wave * 0.14f, Volume = 1.0f }, _focusWorld);
            EffectDrawing.SpawnExoBurst(_focusWorld, 18 + wave * 6, 6f, 20f + wave * 5f);
            EffectDrawing.SpawnParallaxNeedleWave(_focusWorld, 16 + wave * 6, 14f, 52f + wave * 12f, RedOverdrive ? AlertRed : SciGreen, PrismWhite, 0.87f, 8, 18, 1.35f + wave * 0.15f);

            if (Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, _focusWorld, -0.22f - wave * 0.08f, 0.88f, 0.14f, owner.HeldItem, 0.84f + wave * 0.05f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_focusWorld, Vector2.UnitY, 7.5f + wave * 2.5f, 12f, 11 + wave * 2, 2400f));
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

        if (_age == 0)
        {
            _focusWorld = Projectile.Center;
            _seed = Main.rand.NextFloat(0f, 100f);
            Projectile.timeLeft = TotalTicks;
            ExoChakramAfterglowSystem.EmitSciGridBurst(SkyPortalWorld, 120f, 410f, alertGold01: RedOverdrive ? 0.9f : 0.25f, maxAge: 24);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.15f, Volume = 0.94f }, SkyPortalWorld);
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);

        // Сопровождаем захваченную цель (или другую цель строго внутри области 3 призм!)
        NPC? tgt = (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active && Main.npc[TargetNpcIdx].CanBeChasedBy())
            ? Main.npc[TargetNpcIdx]
            : ExoPrismGeometry.FindTargetInsidePrismZone(Projectile.owner, _focusWorld, out _);

        if (tgt != null)
        {
            float trackRate = IsBeamActive ? 0.075f : 0.18f;
            _focusWorld = Vector2.Lerp(_focusWorld, tgt.Center, trackRate);
        }

        Projectile.Center = _focusWorld;

        if (_age == Wave1Start) OnWaveFireStart(owner, 1);
        else if (_age == Wave2Start) OnWaveFireStart(owner, 2);
        else if (_age == Wave3Start) OnWaveFireStart(owner, 3);

        if (!Main.dedServ)
        {
            Lighting.AddLight(SkyPortalWorld, RedOverdrive ? new Vector3(1.0f, 0.22f, 0.30f) : new Vector3(0.24f, 1.0f, 0.62f));
            Lighting.AddLight(_focusWorld, RedOverdrive ? new Vector3(1.0f, 0.22f, 0.30f) : new Vector3(0.24f, 1.0f, 0.62f));

            // Вертикальный дождь двоичных цифр 0/1 из орбитального портала!
            if (_age % 2 == 0)
            {
                float dropY = Main.rand.NextFloat(0f, SkyHeightPx);
                Vector2 digPos = SkyPortalWorld + new Vector2(Main.rand.NextFloat(-110f, 110f), dropY);
                ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(digPos, radiusPx: 28f, isRedAlert: RedOverdrive);
            }

            if (IsBeamActive && _age % 2 == 0)
            {
                float wHalf = CurrentBeamWidthPx * 0.42f;
                Vector2 sp = SkyPortalWorld + new Vector2(Main.rand.NextFloat(-wHalf, wHalf), Main.rand.NextFloat(20f, BeamDropPx * 0.85f));
                ParticleSystem.Spawn(
                    _age % 4 == 0 ? EffectDrawing.ExoGoldSparkParticle : EffectDrawing.ExoPrismNeedleParticle,
                    sp, new Vector2(Main.rand.NextFloat(-3.5f, 3.5f), Main.rand.NextFloat(16f, 28f)),
                    Main.rand.NextFloat(0.75f, 1.38f), 14
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float open01 = Math.Clamp(_age / 16f, 0f, 1f);
        float close01 = Math.Clamp((TotalTicks - _age) / 18f, 0f, 1f);
        float portalVis = open01 * close01;
        float red01 = RedOverdrive ? 1.0f : 0f;
        int wave = ActiveWaveIndex;
        float fireSurge = wave > 0 ? (0.45f + wave * 0.18f) : 0f;

        Color mainCol = RedOverdrive ? AlertRed : SciGreen;
        Color secCol = RedOverdrive ? new Color(255, 112, 76) : ExoCyan;
        Vector2 skyPos = SkyPortalWorld;

        // 1. ГОРИЗОНТАЛЬНЫЙ 2.5D/3D ОРБИТАЛЬНЫЙ ПОРТАЛ ДРЭЙДОНА В НЕБЕ (`ExoChakramOrbitalPortal.fx`)!
        float pW = (420f + wave * 64f) * (0.45f + 0.55f * portalVis);
        float pH = (128f + wave * 20f) * (0.45f + 0.55f * portalVis);
        EffectDrawing.DrawExoChakramOrbitalPortal(sb, skyPos, pW, pH, portalVis, fireSurge, red01, 0.98f * portalVis, _seed);

        // 3 спускающихся 3D-кольца коллиматора под порталом (направлены строго вниз!)
        Texture2D glTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        for (int k = 0; k < 3; k++)
        {
            float yOff = 44f + k * 48f;
            float rRad = (108f - k * 18f + wave * 22f) * portalVis;
            Color cRing = k == 2 ? (RedOverdrive ? AlertRed : ExoGold) : (k == 1 ? mainCol : secCol);
            EffectDrawing.Draw3DGyroscopeQuad(sb, glTex, skyPos + new Vector2(0f, yOff), rRad, time * (k % 2 == 0 ? 11f : -13f) + k, 0f, 1.24f, MathHelper.PiOver2, cRing * (0.90f * portalVis), additive: true);
        }

        // 2. Тактическая радар-сетка захвата на плоскости цели!
        float lockDiam = (180f + wave * 55f) * portalVis;
        EffectDrawing.DrawExoChakramSciGrid(sb, _focusWorld, lockDiam, lockDiam * 0.44f, 0f, alertGold01: wave == 3 ? 0.6f : 0f, lag01: 0.40f, opacity: 0.88f * portalVis, seed: _seed + 3.1f, alertRed01: red01);

        // Тонкий луч лазерного целеуказания между выстрелами
        if (!IsBeamActive && _age < Wave3End)
        {
            float chargePulse = 0.45f + 0.45f * MathF.Sin(time * 22f);
            EffectDrawing.DrawExoChakramLaserBeam(sb, skyPos, Vector2.UnitY, BeamDropPx, 18f * portalVis, 0.65f, 0.52f * chargePulse * portalVis, _seed, alertRed01: red01);
        }

        // 3. ОГРОМНЫЙ НАРАСТАЮЩИЙ ВЕРТИКАЛЬНЫЙ ОРБИТАЛЬНЫЙ ЛАЗЕР (`150 -> 225 -> 330px`)!
        if (IsBeamActive)
        {
            int wStart = wave == 1 ? Wave1Start : (wave == 2 ? Wave2Start : Wave3Start);
            int wEnd = wave == 1 ? Wave1End : (wave == 2 ? Wave2End : Wave3End);
            float wIn = Math.Clamp((_age - wStart) / 4f, 0f, 1f);
            float wOut = Math.Clamp((wEnd - _age) / 5f, 0f, 1f);
            float beamEnv = wIn * wOut;
            float beamW = CurrentBeamWidthPx * (0.50f + 0.50f * beamEnv);

            EffectDrawing.DrawExoChakramLaserBeam(sb, skyPos, Vector2.UnitY, BeamDropPx, beamW, 0.45f + 0.55f * beamEnv, 0.98f * beamEnv, _seed + wave * 4.3f, alertRed01: red01);

            // Двойная вертикальная молния внутри гигантского орбитального столба
            EffectDrawing.DrawUltraHDLightning(
                sb, skyPos - Main.screenPosition, (skyPos + new Vector2(0f, BeamDropPx)) - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 6.9f + wave * 11f,
                thicknessPx: (2.8f + wave * 0.9f) * beamEnv, maxDisplacementPx: (24f + wave * 10f) * beamEnv,
                opacity: 0.92f * beamEnv, darkShadowColor: TechDark, primaryGlowColor: mainCol, coreColor: PrismWhite, spawnBranches: true
            );

            // Скользящие вниз 3D-кольца энергии вдоль вертикального столба!
            for (int rIdx = 0; rIdx < 4; rIdx++)
            {
                float ru = (time * 2.8f + rIdx * 0.25f) % 1f;
                Vector2 rPos = skyPos + new Vector2(0f, ru * BeamDropPx);
                float rFade = MathF.Sin(ru * MathHelper.Pi) * beamEnv;
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, rPos, beamW * 0.68f, time * 14f + rIdx, 0f, 1.24f, MathHelper.PiOver2, mainCol * (0.86f * rFade), additive: true);
            }

            // Мощная вспышка `s_rays` в фокусе портала и в точке удара по цели!
            EffectDrawing.DrawSapphireRays(sb, skyPos - Main.screenPosition, (165f + wave * 45f) * beamEnv, time * 8.5f, TechDark, mainCol, PrismWhite, 0.96f * beamEnv, 1.64f, 0.18f);
            EffectDrawing.DrawSapphireRays(sb, _focusWorld - Main.screenPosition, (195f + wave * 55f) * beamEnv, -time * 9.0f, TechDark, secCol, PrismWhite, 0.96f * beamEnv, 1.66f, 0.18f);
            EffectDrawing.DrawSharpCrossFlare(_focusWorld - Main.screenPosition, 0f, 0.16f, (310f + wave * 75f) * beamEnv, (16f + wave * 3f) * beamEnv, TechDark, mainCol, PrismWhite, 0.96f * beamEnv, 0.42f);
        }

        return false;
    }
}

/// <summary>
/// НАВЫК 5 — **Holo-Anchor (`ExoHoloAnchorBeacon`)**:
/// - Ставит голографический маяк-силуэт игрока на `8.0с` (`480` тиков);
/// - Автоматически возвращает игрока ровно через `8.0с` (или мгновенно при повторном нажатии / при смертельном уроне БЕЗ хила);
/// - В реальном времени сканирует радиус `60px` на наличие вражеских снарядов (при угрозе кольцо предупреждающе краснеет,
///   и при возврате игрок автоматически переносится в ближайшую безопасную точку с `0.2с` неуязвимости!).
/// ai[0] = facingDir, ai[1] = itemType.
/// </summary>
public sealed class ExoHoloAnchorBeacon : ModProjectile
{
    public override string Texture => PrismHaloChakram.AssetPath;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color AlertRed = new(255, 34, 62);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private int Facing => Projectile.ai[0] >= 0f ? 1 : -1;

    private int _age;
    private bool _consumed;
    private bool _hasNearbyThreat;
    private Vector2 _lagOffset;
    private float _seed;

    public bool HasNearbyThreat => _hasNearbyThreat;
    public float BackdropVis01 => Math.Clamp(_age / 8f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);

    public void MarkConsumed() => _consumed = true;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 48;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = PrismHaloChakramPlayer.HoloAnchorDurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            _consumed = true;
            Projectile.Kill();
            return;
        }

        if (_age == 0)
            _seed = Main.rand.NextFloat(0f, 100f);

        _age++;
        _hasNearbyThreat = PrismHaloChakramPlayer.HasHostileProjectileWithin(Projectile.Center, PrismHaloChakramPlayer.HoloAnchorDangerRadiusPx);

        if (_age % 4 == 0)
            _lagOffset = Main.rand.NextVector2Circular(3.2f, 2.0f);

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, _hasNearbyThreat ? new Vector3(0.95f, 0.22f, 0.30f) : new Vector3(0.22f, 0.96f, 0.62f));
            if (_age % 4 == 0)
                ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(Projectile.Center, radiusPx: 42f, isRedAlert: _hasNearbyThreat);
        }

        // Ровно на последнем тике 8.0с -> АВТОМАТИЧЕСКИЙ ВОЗВРАТ игрока в голограмму!
        if (!_consumed && Projectile.timeLeft <= 2 && Projectile.owner == Main.myPlayer)
        {
            owner.GetModPlayer<PrismHaloChakramPlayer>().TryExecuteHoloAnchorReturn(isLethalSave: false);
        }
    }

    private static void DrawHoloSilhouette(SpriteBatch sb, Vector2 centerScr, int dir, Color mainCol, Color coreCol, float alpha, float bobY)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;

        // Голографический силуэт персонажа (голова + визор + торс + руки + ноги — из мягких вытянутых эллипсов, ZERO резких прямоугольников!)
        Vector2 head = centerScr + new Vector2(0f, -15f + bobY);
        Vector2 torso = centerScr + new Vector2(0f, 0f + bobY);
        Vector2 lLeg = centerScr + new Vector2(-4.5f, 14f + bobY);
        Vector2 rLeg = centerScr + new Vector2(4.5f, 14f + bobY);
        Vector2 arm = centerScr + new Vector2(7f * dir, -2f + bobY);

        Color gC = EffectDrawing.Emission(mainCol, 0.68f * alpha);
        Color cC = EffectDrawing.Emission(coreCol, 0.88f * alpha);

        sb.Draw(bloom, torso, null, gC, 0f, bOrig, new Vector2(22f, 34f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, head, null, gC, 0f, bOrig, new Vector2(18f, 18f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, lLeg, null, gC, 0f, bOrig, new Vector2(9f, 20f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, rLeg, null, gC, 0f, bOrig, new Vector2(9f, 20f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, arm, null, gC, 0f, bOrig, new Vector2(14f, 9f) / bloom.Width, SpriteEffects.None, 0f);

        // Яркое голографическое ядро и визор
        sb.Draw(bloom, torso, null, cC, 0f, bOrig, new Vector2(9f, 16f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, head + new Vector2(3.5f * dir, -1f), null, cC, 0f, bOrig, new Vector2(8f, 4.5f) / bloom.Width, SpriteEffects.None, 0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float vis = BackdropVis01;
        float remain01 = Math.Clamp(Projectile.timeLeft / (float)PrismHaloChakramPlayer.HoloAnchorDurationTicks, 0f, 1f);
        float red01 = _hasNearbyThreat ? 1.0f : 0f;
        float bob = MathF.Sin(time * 4.5f) * 2.5f;

        Color mainCol = _hasNearbyThreat ? AlertRed : SciGreen;
        Color secCol = _hasNearbyThreat ? new Color(255, 118, 80) : ExoCyan;
        Vector2 scr = Projectile.Center - Main.screenPosition;

        // 1. Голографическая платформа-проектор у ног маяка (`ExoChakramSciGrid.fx`) + 60px кольцо сенсора угроз
        EffectDrawing.DrawExoChakramSciGrid(sb, Projectile.Center + new Vector2(0f, 22f), 110f, 34f, 0f, alertGold01: 0f, lag01: 0.45f, opacity: 0.90f * vis, seed: _seed, alertRed01: red01);
        EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, Projectile.Center, 60f, time * 5.2f, 0f, 0.42f, 0f, mainCol * (0.45f * vis), additive: true);

        // 2. Лагающий голографический силуэт игрока + основной силуэт + поднимающееся 2.5D кольцо сканирования!
        DrawHoloSilhouette(sb, scr + _lagOffset, Facing, secCol, mainCol, 0.52f * vis, bob);
        DrawHoloSilhouette(sb, scr, Facing, mainCol, PrismWhite, 0.92f * vis, bob);

        float scanY = MathHelper.Lerp(20f, -22f, (time * 1.15f) % 1f);
        EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, Projectile.Center + new Vector2(0f, scanY), 28f, time * 9f, 0f, 0.34f, 0f, PrismWhite * (0.85f * vis), additive: true);

        // 3. Полоса и текст обратного отсчёта 8.0с прямо над голограммой!
        EffectDrawing.DrawMeleeChargeBar(sb, Projectile.Center + new Vector2(0f, -34f), remain01, widthPx: 54f, darkColor: TechDark, fillColor: mainCol, coreColor: PrismWhite);
        string lbl = _hasNearbyThreat ? $"SHIFT {Projectile.timeLeft / 60f:0.0}s" : $"ANCHOR {Projectile.timeLeft / 60f:0.0}s";
        var font = FontAssets.MouseText.Value;
        Vector2 tOrig = font.MeasureString(lbl) * 0.5f;
        Vector2 tPos = scr + new Vector2(0f, -45f);
        sb.DrawString(font, lbl, tPos + new Vector2(1.1f, 1.1f), Color.Black * vis, 0f, tOrig, 0.48f, SpriteEffects.None, 0f);
        sb.DrawString(font, lbl, tPos, mainCol * vis, 0f, tOrig, 0.48f, SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// ПАССИВКА №2 — **Мини-дрон XS-03 Apollo (`ExoMiniApolloDrone` v92_10)**:
/// - **Кинематографичный прилёт (500px):** в 500px открывается крупный портал (`240px`) с локальным дисторшеном ->
///   Apollo мгновенно вырывается на 100% opacity со «звёздочкой» и обратным выбросом `parallaxNeedle`, и подлетает к игроку;
/// - **Лечение (`10.0с`, до `220 HP`):** летает за игроком с 2.5D/3D медицинским сканом (`ExoChakramApolloScan.fx`);
/// - **Кинематографичный уход (500px):** открывается выходной портал с дисторшеном -> Apollo **разворачивается, сначала медленно
///   трогается/оттягивается**, затем **резко влетает в портал на 100% opacity** и мгновенно исчезает со **«звёздочкой»**,
///   кучей `parallaxNeedle` в обратную сторону от полёта и схлопыванием портала!
/// </summary>
public sealed class ExoMiniApolloDrone : ModProjectile
{
    public override string Texture => PrismHaloChakram.ApolloAssetPath;

    private const int PhaseEntryOpen = 0;
    private const int PhaseArriveFly = 1;
    private const int PhaseHeal = 2;
    private const int PhaseDepartTurn = 3;
    private const int PhaseDepartSprint = 4;
    private const int PhaseDepartClose = 5;

    private const int EntryOpenTicks = 7;      // Раскрытие портала с дисторшеном
    private const int ArriveFlyTicks = 24;     // Быстрый подлёт из 500px
    private const int HealDurationTicks = 600; // 10.0 сек лечения
    private const int DepartTurnTicks = 15;    // Разворот + медленный старт
    private const int DepartSprintTicks = 11;  // Резкий гипер-рывок в 500px портал на 100% opacity!
    private const int DepartCloseTicks = 9;    // Быстрое схлопывание портала после влёта
    private const int HealIntervalTicks = 30;  // 20 × 11 HP = 220 HP
    private const int HealPerPulse = 11;
    private const int MaxTotalHeal = 220;

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private const int GhostCap = 6;
    private readonly Vector2[] _ghostPos = new Vector2[GhostCap];
    private readonly float[] _ghostAng = new float[GhostCap];
    private int _ghostCount;

    private int _phase = PhaseEntryOpen;
    private int _phaseAge;
    private int _totalHealed;
    private int _healPulseFlashTicks;
    private Vector2 _entryPortalWorld;
    private Vector2 _exitPortalWorld;
    private Vector2 _departStartWorld;
    private Vector2 _sprintStartWorld;
    private float _aimAngle;
    private float _seed;

    public Vector2 ActivePortalWorld => (_phase >= PhaseDepartTurn) ? _exitPortalWorld : _entryPortalWorld;
    public float PortalBackdropVis01
    {
        get
        {
            if (_phase == PhaseEntryOpen)
                return Math.Clamp(_phaseAge / 5f, 0f, 1f);
            if (_phase == PhaseArriveFly && _phaseAge < 14)
                return Math.Clamp((14 - _phaseAge) / 14f, 0f, 1f);
            if (_phase == PhaseDepartTurn)
                return Math.Clamp(_phaseAge / 6f, 0f, 1f);
            if (_phase == PhaseDepartSprint)
                return 1f;
            if (_phase == PhaseDepartClose)
                return Math.Clamp((DepartCloseTicks - _phaseAge) / (float)DepartCloseTicks, 0f, 1f);
            return 0f;
        }
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = EntryOpenTicks + ArriveFlyTicks + HealDurationTicks + DepartTurnTicks + DepartSprintTicks + DepartCloseTicks + 30;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private void RecordGhost()
    {
        int keep = Math.Min(_ghostCount, GhostCap - 1);
        for (int i = keep; i > 0; i--)
        {
            _ghostPos[i] = _ghostPos[i - 1];
            _ghostAng[i] = _ghostAng[i - 1];
        }
        _ghostPos[0] = Projectile.Center;
        _ghostAng[0] = _aimAngle;
        _ghostCount = keep + 1;
    }

    private void BeginDeparture(Player owner)
    {
        _phase = PhaseDepartTurn;
        _phaseAge = 0;
        _departStartWorld = Projectile.Center;
        Vector2 dirOut = Vector2.Normalize(new Vector2(0.84f * owner.direction, -0.54f));
        _exitPortalWorld = owner.MountedCenter + dirOut * 500f;
        Projectile.timeLeft = DepartTurnTicks + DepartSprintTicks + DepartCloseTicks + 6;

        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(_exitPortalWorld, 230f, 0f, 16);
        ExoChakramAfterglowSystem.EmitSciGridBurst(_exitPortalWorld, 110f, 300f, alertGold01: 0.25f, maxAge: 22);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.90f }, _exitPortalWorld);
            if (Projectile.owner == Main.myPlayer)
                WeaponScreenEffectSystem.TriggerFisheye(owner, _exitPortalWorld, -0.16f, 0.85f, 0.11f, owner.HeldItem, 0.70f);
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

        if (_phase == PhaseEntryOpen && _phaseAge == 0)
        {
            _seed = Main.rand.NextFloat(0f, 100f);
            _entryPortalWorld = Projectile.Center;
            if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                WeaponScreenEffectSystem.TriggerFisheye(owner, _entryPortalWorld, -0.18f, 0.85f, 0.11f, owner.HeldItem, 0.74f);
        }

        _phaseAge++;
        if (_healPulseFlashTicks > 0)
            _healPulseFlashTicks--;

        float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f + _seed) * 7f;
        Vector2 escortPos = owner.MountedCenter + new Vector2(-68f * owner.direction, -58f + bob);

        if (_phase == PhaseEntryOpen)
        {
            Projectile.Center = _entryPortalWorld;
            _aimAngle = (escortPos - _entryPortalWorld).SafeNormalize(Vector2.UnitX).ToRotation();

            if (_phaseAge >= EntryOpenTicks)
            {
                _phase = PhaseArriveFly;
                _phaseAge = 0;
                Vector2 burstDir = (escortPos - _entryPortalWorld).SafeNormalize(Vector2.UnitX);
                _aimAngle = burstDir.ToRotation();
                ExoChakramAfterglowSystem.EmitCinematicPortalStar(_entryPortalWorld, burstDir, isAmber: false, scale: 1.12f, isEntry: true);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.92f }, _entryPortalWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.40f, Volume = 0.88f }, _entryPortalWorld);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _entryPortalWorld, -0.20f, 0.85f, 0.11f, owner.HeldItem, 0.78f);
                }
            }
        }
        else if (_phase == PhaseArriveFly)
        {
            float u = Math.Clamp(_phaseAge / (float)ArriveFlyTicks, 0f, 1f);
            float easeOut = 1f - MathF.Pow(1f - u, 3.0f);
            Vector2 nextPos = Vector2.Lerp(_entryPortalWorld, escortPos, easeOut);
            Vector2 moveDelta = nextPos - Projectile.Center;
            Projectile.Center = nextPos;
            _aimAngle = (moveDelta.LengthSquared() > 2f ? moveDelta : (owner.MountedCenter - Projectile.Center)).ToRotation();
            RecordGhost();

            if (_phaseAge >= ArriveFlyTicks)
            {
                _phase = PhaseHeal;
                _phaseAge = 0;
                _ghostCount = 0;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.42f, Volume = 0.72f }, Projectile.Center);
            }
        }
        else if (_phase == PhaseHeal)
        {
            float distSq = Vector2.DistanceSquared(Projectile.Center, escortPos);
            if (distSq > 620f * 620f)
            {
                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, 120f, _aimAngle, 10);
                Projectile.Center = escortPos;
                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Projectile.Center, 130f, _aimAngle, 11);
            }
            else
            {
                Projectile.Center = Vector2.Lerp(Projectile.Center, escortPos, 0.16f);
            }

            Vector2 toPlayer = (owner.MountedCenter - Projectile.Center).SafeNormalize(Vector2.UnitX);
            _aimAngle = toPlayer.ToRotation();

            if (_phaseAge % HealIntervalTicks == 0 && _totalHealed < MaxTotalHeal)
            {
                int remainingCap = MaxTotalHeal - _totalHealed;
                int missingHp = Math.Max(0, owner.statLifeMax2 - owner.statLife);
                int healNow = Math.Min(HealPerPulse, Math.Min(remainingCap, missingHp));

                if (healNow > 0 && Projectile.owner == Main.myPlayer)
                {
                    owner.Heal(healNow);
                    _totalHealed += healNow;
                    _healPulseFlashTicks = 12;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.56f, Volume = 0.42f }, owner.MountedCenter);
                        EffectDrawing.SpawnExoBurst(owner.MountedCenter, 8, 3f, 9f);
                    }
                }
                else if (healNow == 0)
                {
                    _healPulseFlashTicks = 6;
                }
            }

            if (!Main.dedServ && _phaseAge % 5 == 0)
                ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(owner.MountedCenter, radiusPx: 36f, isRedAlert: false);

            if (_phaseAge >= HealDurationTicks || _totalHealed >= MaxTotalHeal)
                BeginDeparture(owner);
        }
        else if (_phase == PhaseDepartTurn)
        {
            // Разворот к 500px порталу + медленная оттяжка и набор тяги!
            float t01 = Math.Clamp(_phaseAge / (float)DepartTurnTicks, 0f, 1f);
            Vector2 toExitDir = (_exitPortalWorld - _departStartWorld).SafeNormalize(Vector2.UnitX);
            float diff = MathHelper.WrapAngle(toExitDir.ToRotation() - _aimAngle);
            _aimAngle = MathHelper.WrapAngle(_aimAngle + diff * MathHelper.Lerp(0.18f, 0.44f, t01));

            float creepOffset = t01 < 0.35f
                ? -24f * MathF.Sin((t01 / 0.35f) * MathHelper.Pi * 0.5f)
                : MathHelper.Lerp(-24f, 52f, (t01 - 0.35f) / 0.65f);
            Projectile.Center = _departStartWorld + toExitDir * creepOffset;
            _sprintStartWorld = Projectile.Center;

            if (!Main.dedServ && _phaseAge % 3 == 0)
            {
                Vector2 rear = -_aimAngle.ToRotationVector2();
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center + rear * 18f, 4,
                    10f, 26f, SciGreen, PrismWhite, 0.86f, 5, 11, 1.05f,
                    coneAngle: rear.ToRotation(), coneSpread: 0.45f
                );
            }

            if (_phaseAge >= DepartTurnTicks)
            {
                _phase = PhaseDepartSprint;
                _phaseAge = 0;
            }
        }
        else if (_phase == PhaseDepartSprint)
        {
            // РЕЗКИЙ ГИПЕР-РЫВОК прямо в портал на 100% opacity!
            float s01 = Math.Clamp(_phaseAge / (float)DepartSprintTicks, 0f, 1f);
            float snapEase = s01 * s01 * s01;
            Vector2 toExitDir = (_exitPortalWorld - _sprintStartWorld).SafeNormalize(Vector2.UnitX);
            _aimAngle = toExitDir.ToRotation();
            Projectile.Center = Vector2.Lerp(_sprintStartWorld, _exitPortalWorld, snapEase);
            RecordGhost();

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center - toExitDir * 18f, 6,
                    18f, 46f, SciGreen, PrismWhite, 0.86f, 5, 12, 1.25f,
                    coneAngle: (-toExitDir).ToRotation(), coneSpread: 0.42f
                );
            }

            if (_phaseAge >= DepartSprintTicks)
            {
                // МОЩНЫЙ ВЛЁТ В ПОРТАЛ: мгновенное исчезновение + «звёздочка» + куча parallaxNeedle назад + дисторшен!
                _phase = PhaseDepartClose;
                _phaseAge = 0;
                _ghostCount = 0;
                Projectile.Center = _exitPortalWorld;

                ExoChakramAfterglowSystem.EmitCinematicPortalStar(_exitPortalWorld, toExitDir, isAmber: false, scale: 1.28f, isEntry: false);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.16f, Volume = 0.96f }, _exitPortalWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.44f, Volume = 0.92f }, _exitPortalWorld);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _exitPortalWorld, -0.22f, 0.85f, 0.12f, owner.HeldItem, 0.82f);
                }
            }
        }
        else
        {
            // Быстрое схлопывание портала после влёта дрона
            Projectile.Center = _exitPortalWorld;
            if (_phaseAge >= DepartCloseTicks)
            {
                Projectile.Kill();
                return;
            }
        }

        if (!Main.dedServ && _phase >= PhaseArriveFly && _phase <= PhaseDepartSprint)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.24f, 0.96f, 0.62f));
            int jetCount = _phase == PhaseHeal ? 1 : 2;
            if (_phaseAge % 2 == 0)
            {
                Vector2 rearDir = -_aimAngle.ToRotationVector2();
                Vector2 perp = new Vector2(-rearDir.Y, rearDir.X);
                for (int j = 0; j < jetCount; j++)
                {
                    Vector2 ventPos = Projectile.Center + rearDir * 20f + perp * Main.rand.NextFloat(-7f, 7f);
                    float spd = _phase == PhaseHeal ? Main.rand.NextFloat(3.5f, 7.5f) : Main.rand.NextFloat(8.5f, 16.5f);
                    ParticleSystem.Spawn(
                        (j == 0 && _phase != PhaseHeal) ? EffectDrawing.ExoPrismNeedleParticle : EffectDrawing.ExoEmeraldShardParticle,
                        ventPos, rearDir * spd, Main.rand.NextFloat(0.50f, 0.98f), 13
                    );
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // 1. КРУПНЫЙ (240px!) ГОЛОГРАФИЧЕСКИЙ ПОРТАЛ ПОЯВЛЕНИЯ / ИСЧЕЗНОВЕНИЯ В 500px!
        float pVis = PortalBackdropVis01;
        if (pVis > 0.01f)
        {
            Vector2 pWorld = ActivePortalWorld;
            float pDiam = 240f * (0.45f + 0.55f * pVis);
            EffectDrawing.DrawExoChakramHoloPortal(sb, pWorld, pDiam, time * 2.4f, pVis, 0.68f, 0.98f * pVis, _seed);
            EffectDrawing.DrawExoChakramSciGrid(sb, pWorld, pDiam * 0.92f, pDiam * 0.92f, -time * 1.1f, alertGold01: 0f, lag01: 0.45f, opacity: 0.62f * pVis, seed: _seed + 4.1f);
        }

        // Пока дрон в портале до вылета или уже влетел в выходной портал — НЕ рисуем (ноль мягкого fade!)
        if (_phase == PhaseEntryOpen || _phase == PhaseDepartClose)
            return false;

        float pulse01 = Math.Clamp(_healPulseFlashTicks / 12f, 0f, 1f);
        Vector2 forward = _aimAngle.ToRotationVector2();
        Vector2 eyeWorld = Projectile.Center + forward * 18f;

        // 2. В фазе лечения — объёмный 2.5D/3D медицинский конус сканирования и 3D-кольца на игроке!
        if (_phase == PhaseHeal)
        {
            float scanIn = Math.Clamp(_phaseAge / 10f, 0f, 1f);
            Vector2 toPlayer = (owner.MountedCenter - Projectile.Center).SafeNormalize(Vector2.UnitX);
            EffectDrawing.DrawExoChakramApolloScan(sb, eyeWorld, owner.MountedCenter + toPlayer * 14f, 84f, pulse01, 0.90f * scanIn, _seed);

            float sweepPhase = MathF.Sin(time * 4.2f + _seed);
            Vector2 ringPos1 = owner.MountedCenter + new Vector2(0f, sweepPhase * 22f);
            Vector2 ringPos2 = owner.MountedCenter + new Vector2(0f, -sweepPhase * 18f);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, ringPos1, 30f + pulse01 * 8f, time * 8f, 0f, 0.34f, 0f, SciGreen * (0.92f * scanIn), additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, ringPos2, 24f + pulse01 * 6f, -time * 10f, 0f, 0.34f, 0f, ExoCyan * (0.76f * scanIn), additive: true);
            EffectDrawing.DrawExoChakramSciGrid(sb, owner.Bottom + new Vector2(0f, 4f), 82f, 26f, 0f, alertGold01: 0f, lag01: 0.30f, opacity: (0.58f + pulse01 * 0.30f) * scanIn, seed: _seed + 2.3f);
        }

        // 3. Скоростные техно-призраки во время 500px прилёта и резкого рывка в портал!
        for (int g = _ghostCount - 1; g >= 1; g--)
        {
            float gf = (1f - g / (float)GhostCap) * 0.38f;
            ExoCrossModSprites.DrawExoTwinSprite(sb, _ghostPos[g], _ghostAng[g], targetVisualPx: 60f, isArtemis: false, opacity: gf, glowBoost01: 0.60f, tintAccent: SciGreen);
        }

        // 4. Сам спрайт уменьшенного XS-03 Apollo — 100% scale & 100% opacity до самого влёта в портал!
        ExoCrossModSprites.DrawExoTwinSprite(sb, Projectile.Center, _aimAngle, targetVisualPx: 62f, isArtemis: false, opacity: 1.0f, glowBoost01: _phase >= PhaseDepartTurn ? 0.85f : pulse01, tintAccent: SciGreen);
        EffectDrawing.DrawSapphireRays(sb, eyeWorld - Main.screenPosition, 36f + pulse01 * 18f, time * 7.5f, TechDark, SciGreen, PrismWhite, 0.72f + pulse01 * 0.28f, 1.52f, 0.16f);
        return false;
    }
}

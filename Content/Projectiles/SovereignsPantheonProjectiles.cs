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
/// Стихийные снаряды Sovereign's Pantheon (комбо, 5-стаковые баффы, 20 свапов и Ультимативные Свапы):
/// ai[0] = вид (0..9), ai[1] = PantheonWeaponForm (0..4), ai[2] = доп. параметр.
/// </summary>
public sealed class PantheonElementalShard : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public const int KindHomingStarShard = 0;       // Самонаводящиеся звёзды / осколки / фантомные клинки
    public const int KindVortexStormLance = 1;      // Пробивающее длинное вихревое копьё-луч
    public const int KindGiantLunarCrescent = 2;    // Огромный летящий полуэкранный серп
    public const int KindLuminiteBounceDisc = 3;    // Рикошетный вращающийся люминитовый диск
    public const int KindSolarEruptionPillar = 4;   // Вырывающийся солнечный столб
    public const int KindNebulaCrescentWave = 5;    // Быстрый полумесяц туманности
    public const int KindFallingStarScythe = 6;     // Падающий звёздный серп на врага
    public const int KindNebulaMirrorClone = 7;     // Зеркальный фантомный X-срез
    public const int KindHomingMoonCrescent = 8;    // Самонаводящийся полумесяц Косы (5/5 стак!)
    public const int KindStraightMoonCrescent = 9;  // Прямой вылетающий полумесяц Косы (1..4 стак!)
    public const int KindHomingSpinScythe = 10;     // Самонаводящаяся вращающаяся коса (Tempest Rail-Pierce!)
    public const int KindTempestFireRailBolt = 11;  // Огненно-вихревой снаряд рельсотрона (вокруг него крутится огонь!)

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private int _bouncesLeft = 3;

    // Для закручивающихся вокруг врагов падающих кос (Celestial Judgment) и спирали огня (Tempest Rail-Pierce)
    private bool _orbitLocked;
    private int _orbitTargetIdx = -1;
    private float _orbitAngle;
    private float _orbitRadius = 128f;
    private Vector2 _orbitCenter;
    private int _orbitDir = 1;
    private float _helixPhase;

    private int Kind => (int)Projectile.ai[0];
    private PantheonWeaponForm Form => (PantheonWeaponForm)Math.Clamp((int)Projectile.ai[1], 0, 4);
    private float ExtraParam => Projectile.ai[2];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.timeLeft = 105;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Kind == KindSolarEruptionPillar)
        {
            Vector2 p0 = Projectile.Center + new Vector2(0f, 180f);
            Vector2 p1 = Projectile.Center + new Vector2(0f, -240f);
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 84f, ref c);
        }

        float rad = Kind switch
        {
            KindGiantLunarCrescent => 195f,
            KindNebulaMirrorClone => 135f,
            KindTempestFireRailBolt => 95f,
            KindFallingStarScythe => 112f,
            KindHomingSpinScythe => 84f,
            KindNebulaCrescentWave => 84f,
            KindHomingMoonCrescent => 60f,
            KindStraightMoonCrescent => 52f,
            KindLuminiteBounceDisc => 54f,
            KindVortexStormLance => 46f,
            _ => 26f
        };
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SovereignsPantheonPlayer>().ApplyMasteryHitModifiers(ref modifiers);

        modifiers.ArmorPenetration += Kind == KindTempestFireRailBolt ? 60 : 24;
        if (Kind == KindTempestFireRailBolt)
            modifiers.Defense *= 0.35f; // Игнор 65% брони на самом рельсовом снаряде!
        if (Kind is KindGiantLunarCrescent or KindFallingStarScythe or KindSolarEruptionPillar or KindTempestFireRailBolt or KindHomingSpinScythe)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SovereignsPantheon>());
        if (Kind == KindHomingStarShard || Kind == KindHomingMoonCrescent)
            Projectile.Kill();
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Kind == KindLuminiteBounceDisc && _bouncesLeft > 0)
        {
            _bouncesLeft--;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f) Projectile.velocity.X = -oldVelocity.X;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f) Projectile.velocity.Y = -oldVelocity.Y;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item10 with { Pitch = 0.25f, Volume = 0.62f }, Projectile.Center);
            return false;
        }
        return true;
    }

    private NPC? FindNearestTarget(float maxRange = 1200f)
    {
        NPC? best = null;
        float bestSq = maxRange * maxRange;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || !n.CanBeChasedBy(Projectile)) continue;
            float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
            if (dSq < bestSq) { bestSq = dSq; best = n; }
        }
        return best;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            if (Kind == KindLuminiteBounceDisc)
            {
                Projectile.tileCollide = true;
                Projectile.timeLeft = 78;
            }
            else if (Kind == KindSolarEruptionPillar || Kind == KindNebulaMirrorClone)
            {
                Projectile.timeLeft = 24;
            }
            else if (Kind == KindGiantLunarCrescent)
            {
                Projectile.timeLeft = 48;
            }
            else if (Kind == KindVortexStormLance || Kind == KindNebulaCrescentWave)
            {
                Projectile.timeLeft = 36;
            }
            else if (Kind == KindFallingStarScythe)
            {
                Projectile.timeLeft = 82;
                Projectile.localNPCHitCooldown = 9;
                int rawTarget = (int)ExtraParam; // 0 = автопоиск, >=1 = target.whoAmI + 1
                _orbitTargetIdx = rawTarget > 0 ? rawTarget - 1 : -1;
                _orbitDir = (Projectile.identity % 2 == 0) ? 1 : -1;
                _orbitAngle = (Projectile.identity * 1.047f) % MathHelper.TwoPi;
                _orbitRadius = 132f;
                _orbitCenter = Projectile.Center + new Vector2(0f, 320f);
            }
            else if (Kind == KindHomingSpinScythe)
            {
                Projectile.penetrate = 3;
                Projectile.localNPCHitCooldown = 12;
                Projectile.timeLeft = 92;
            }
            else if (Kind == KindTempestFireRailBolt)
            {
                Projectile.extraUpdates = 2;
                Projectile.penetrate = -1;
                Projectile.localNPCHitCooldown = -1;
                Projectile.timeLeft = 52;
            }
            else if (Kind == KindHomingMoonCrescent)
            {
                Projectile.timeLeft = 92;
            }
            else if (Kind == KindStraightMoonCrescent)
            {
                Projectile.penetrate = 3;
                Projectile.timeLeft = 44;
            }
            else
            {
                Projectile.timeLeft = 96;
            }
        }

        _age++;

        if (Kind == KindHomingStarShard || Kind == KindHomingMoonCrescent)
        {
            int delay = Kind == KindHomingMoonCrescent ? 6 : 8;
            if (_age >= delay)
            {
                NPC? t = FindNearestTarget(1200f);
                if (t != null)
                {
                    float spd = Kind == KindHomingMoonCrescent ? 22.5f : 24.5f;
                    Vector2 want = (t.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * spd;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, Kind == KindHomingMoonCrescent ? 0.115f : 0.13f);
                }
            }
            else
            {
                Projectile.velocity *= 0.94f;
            }
        }
        else if (Kind == KindFallingStarScythe)
        {
            // Падающие косы пикируют сверху, а затем ЗАКРУЧИВАЮТСЯ вокруг врага по сужающейся спирали!
            NPC? tgt = (_orbitTargetIdx >= 0 && _orbitTargetIdx < Main.maxNPCs
                && Main.npc[_orbitTargetIdx].active && Main.npc[_orbitTargetIdx].CanBeChasedBy(Projectile))
                ? Main.npc[_orbitTargetIdx]
                : FindNearestTarget(950f);

            if (tgt != null)
            {
                _orbitTargetIdx = tgt.whoAmI;
                _orbitCenter = Vector2.Lerp(_orbitCenter, tgt.Center, _orbitLocked ? 0.42f : 0.65f);
            }

            if (!_orbitLocked)
            {
                Vector2 entryPoint = _orbitCenter + _orbitAngle.ToRotationVector2() * _orbitRadius;
                Vector2 toEntry = entryPoint - Projectile.Center;
                float dist = toEntry.Length();
                if (dist <= 65f || _age >= 15)
                {
                    _orbitLocked = true;
                    _orbitAngle = (Projectile.Center - _orbitCenter).ToRotation();
                    _orbitRadius = Math.Clamp(Vector2.Distance(Projectile.Center, _orbitCenter), 78f, 150f);
                }
                else
                {
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toEntry / dist) * 28f, 0.24f);
                }
            }
            else
            {
                _orbitAngle += _orbitDir * 0.21f;
                _orbitRadius = MathHelper.Lerp(_orbitRadius, 74f, 0.045f);
                Vector2 desiredPos = _orbitCenter + _orbitAngle.ToRotationVector2() * _orbitRadius;
                Projectile.velocity = (desiredPos - Projectile.Center) * 0.48f;
            }

            Projectile.rotation += 0.44f * _orbitDir;

            // Небольшие искры-проблески солнечного огня с кромки закручивающейся косы!
            if (!Main.dedServ && _age % 5 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.PantheonSolarSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(26f, 26f),
                    Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.55f, 0.95f),
                    lifetimeOverride: 13
                );
            }
        }
        else if (Kind == KindHomingSpinScythe)
        {
            if (_age >= 7)
            {
                NPC? t = FindNearestTarget(1350f);
                if (t != null)
                {
                    Vector2 want = (t.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 25.5f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.125f);
                }
            }
            else
            {
                Projectile.velocity *= 0.95f;
            }
            Projectile.rotation += 0.46f;
        }
        else if (Kind == KindTempestFireRailBolt)
        {
            _helixPhase += 0.48f;
            if (!Main.dedServ)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 perp = new(-dir.Y, dir.X);
                float offA = MathF.Sin(_helixPhase) * 34f;
                float offB = MathF.Sin(_helixPhase + MathHelper.Pi) * 34f;
                // Вокруг самого прожектайла выстрела закручиваются 2 спирали огня!
                ParticleSystem.Spawn(
                    EffectDrawing.PantheonSolarSparkParticle,
                    Projectile.Center + perp * offA,
                    perp * (MathF.Cos(_helixPhase) * 4.2f) - dir * 2.5f,
                    scaleMult: Main.rand.NextFloat(0.85f, 1.45f),
                    lifetimeOverride: 15
                );
                if (_age % 2 == 0)
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.PantheonSolarSparkParticle,
                        Projectile.Center + perp * offB,
                        perp * (MathF.Cos(_helixPhase + MathHelper.Pi) * 4.2f) - dir * 2.5f,
                        scaleMult: Main.rand.NextFloat(0.80f, 1.35f),
                        lifetimeOverride: 15
                    );
                }
            }
        }
        else if (Kind == KindLuminiteBounceDisc)
        {
            Projectile.rotation += 0.42f;
        }
        else if (Kind is KindGiantLunarCrescent or KindNebulaCrescentWave or KindStraightMoonCrescent)
        {
            Projectile.velocity *= 0.985f;
        }

        if (Kind is not (KindFallingStarScythe or KindLuminiteBounceDisc or KindHomingSpinScythe) && Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (Kind != KindSolarEruptionPillar && Kind != KindNebulaMirrorClone)
        {
            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;
        }

        if (!Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
            Lighting.AddLight(Projectile.Center, prof.LightRgb * 0.62f);
            if (_age % 5 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.GetPantheonParticleStyle(Form),
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    -Projectile.velocity * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.60f, 1.05f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
        float fade = Math.Clamp(_age / 4f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);

        if (_trailCount >= 3 && Kind is not (KindGiantLunarCrescent or KindHomingMoonCrescent or KindStraightMoonCrescent))
        {
            float tw = Kind == KindVortexStormLance ? 22f : (Kind == KindLuminiteBounceDisc ? 26f : 13f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                tw * fade, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.78f * fade, 0.65f
            );
        }

        if (Kind == KindHomingMoonCrescent || Kind == KindStraightMoonCrescent)
        {
            bool homing = Kind == KindHomingMoonCrescent;
            float dirAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            int sDir = ExtraParam >= 0f ? 1 : -1;
            float rad = homing ? 80f : 64f;
            EffectDrawing.DrawCelestialArsenalTrail(
                Main.spriteBatch, Form, Projectile.Center - dirAng.ToRotationVector2() * (rad * 0.44f),
                rad, dirAng + sDir * 1.15f, sDir, 2.50f, dirAng, 0.72f, (homing ? 0.90f : 0.76f) * fade, homing ? 1.0f : 0.80f, Projectile.identity * 4.7f
            );
            if (homing)
                EffectDrawing.DrawSharpCrossFlare(Projectile.Center - Main.screenPosition, dirAng, 0.20f, 78f * fade, 7.5f, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.80f * fade, 0.50f);
            return false;
        }

        if (Kind == KindGiantLunarCrescent)
        {
            float dirAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            int sDir = ExtraParam >= 0f ? 1 : -1;
            EffectDrawing.DrawCelestialArsenalTrail(
                Main.spriteBatch, Form, Projectile.Center - dirAng.ToRotationVector2() * 90f,
                205f, dirAng + sDir * 1.15f, sDir, 2.55f, dirAng, 0.62f, 0.86f * fade, 1.0f, Projectile.identity * 4.3f
            );
            EffectDrawing.DrawSharpCrossFlare(Projectile.Center - Main.screenPosition, dirAng, 0.22f, 210f * fade, 14f, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.82f * fade, 0.58f);
            return false;
        }

        if (Kind == KindNebulaCrescentWave)
        {
            float dirAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            EffectDrawing.DrawCelestialArsenalTrail(
                Main.spriteBatch, Form, Projectile.Center - dirAng.ToRotationVector2() * 44f,
                104f, dirAng + 1.05f, 1, 2.35f, dirAng, 0.72f, 0.84f * fade, 0.95f, Projectile.identity * 5.1f
            );
            return false;
        }

        if (Kind == KindSolarEruptionPillar)
        {
            float p = MathHelper.Clamp(_age / 24f, 0f, 1f);
            float pf = 1f - p * p;
            EffectDrawing.DrawCelestialArsenalCone(
                Main.spriteBatch, Form, Projectile.Center + new Vector2(0f, 175f),
                -MathHelper.PiOver2, 420f, 0.24f, p, 0.84f * pf, Projectile.identity * 6.7f
            );
            return false;
        }

        if (Kind == KindNebulaMirrorClone)
        {
            float p = MathHelper.Clamp(_age / 24f, 0f, 1f);
            float env = MathF.Sin(p * MathHelper.Pi);
            float baseA = ExtraParam;
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, Form, Projectile.Center, 155f, baseA + MathHelper.Lerp(-1.8f, 1.8f, p), 1, 3.2f, baseA + 0.65f, 0.52f, env * 0.82f, 1.0f, Projectile.identity * 3.9f);
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, Form, Projectile.Center, 155f, baseA + MathHelper.Lerp(1.8f, -1.8f, p), -1, 3.2f, baseA - 0.65f, 0.52f, env * 0.82f, 1.0f, Projectile.identity * 8.3f);
            return false;
        }

        if (Kind == KindFallingStarScythe)
        {
            Texture2D tex = EffectDrawing.Texture(prof.TexturePath).Value;
            Texture2D glow = EffectDrawing.Texture(prof.GlowPath).Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            // Закручивающаяся звёздная коса + небольшие мерцающие проблески солнечного огня!
            float fireGlint = MathF.Pow(0.5f + 0.5f * MathF.Sin(time * 17f + Projectile.identity * 3.7f), 3.0f);
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, Form, Projectile.Center, 112f, Projectile.rotation, _orbitDir, 4.4f, 0f, 0.92f, 0.72f * fade, 0.92f, Projectile.identity * 4.1f);
            if (fireGlint > 0.14f)
            {
                ref readonly PantheonFormProfile solarProf = ref PantheonArsenalCatalog.Get(PantheonWeaponForm.SolarGreatsword);
                EffectDrawing.DrawCelestialArsenalTrail(
                    Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, Projectile.Center, 92f,
                    Projectile.rotation + 0.45f, _orbitDir, 2.4f, 0f, 0.92f, 0.42f * fireGlint * fade, 0.95f, Projectile.identity * 9.3f
                );
                EffectDrawing.DrawSharpCrossFlare(
                    pos + Projectile.rotation.ToRotationVector2() * 34f, Projectile.rotation, 0.22f,
                    72f * fireGlint * fade, 7f, solarProf.DarkColor, solarProf.BrightColor, solarProf.CoreColor, 0.65f * fireGlint * fade, 0.52f
                );
            }

            Main.EntitySpriteDraw(tex, pos, null, Color.White * fade, Projectile.rotation, tex.Size() * 0.5f, 0.54f, SpriteEffects.None);
            Main.EntitySpriteDraw(glow, pos, null, EffectDrawing.Emission(prof.BrightColor, 2.10f * fade), Projectile.rotation, glow.Size() * 0.5f, 0.54f, SpriteEffects.None);
            if (fireGlint > 0.25f)
                Main.EntitySpriteDraw(glow, pos, null, EffectDrawing.Emission(new Color(255, 148, 26), 1.10f * fireGlint * fade), Projectile.rotation, glow.Size() * 0.5f, 0.54f, SpriteEffects.None);
            return false;
        }

        if (Kind == KindHomingSpinScythe)
        {
            Texture2D tex = EffectDrawing.Texture(prof.TexturePath).Value;
            Texture2D glow = EffectDrawing.Texture(prof.GlowPath).Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, Form, Projectile.Center, 84f, Projectile.rotation, 1, 4.3f, 0f, 0.92f, 0.76f * fade, 0.95f, Projectile.identity * 5.7f);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * fade, Projectile.rotation, tex.Size() * 0.5f, 0.46f, SpriteEffects.None);
            Main.EntitySpriteDraw(glow, pos, null, EffectDrawing.Emission(prof.BrightColor, 2.15f * fade), Projectile.rotation, glow.Size() * 0.5f, 0.46f, SpriteEffects.None);
            return false;
        }

        if (Kind == KindTempestFireRailBolt)
        {
            // ОГНЕННО-ВИХРЕВОЙ РЕЛЬСОВЫЙ СНАРЯД: вокруг цианового рельс-копья крутится двойная спираль солнечного огня!
            ref readonly PantheonFormProfile solarProf = ref PantheonArsenalCatalog.Get(PantheonWeaponForm.SolarGreatsword);
            float dirAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            Vector2 dir = dirAng.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 spPos = Projectile.Center - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            // 1. Вращающиеся 3D-кольца солнечного огня вокруг прожектайла!
            for (int rIdx = 0; rIdx < 3; rIdx++)
            {
                Vector2 ringCenter = Projectile.Center - dir * (rIdx * 52f);
                float ringRad = 72f - rIdx * 10f;
                int sDir = rIdx % 2 == 0 ? 1 : -1;
                EffectDrawing.DrawCelestialArsenalTrail(
                    Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, ringCenter, ringRad,
                    _helixPhase * 1.4f * sDir + rIdx * 2.1f, sDir, 5.6f, dirAng + MathHelper.PiOver2, 0.34f,
                    0.88f * fade, 1.0f, Projectile.identity * 4.3f + rIdx * 7.1f
                );
            }

            // 2. Двойная спираль пламени, обвивающая хвост снаряда!
            if (_trailCount >= 4)
            {
                Texture2D rib = EffectDrawing.SoftBeamRibbon;
                Vector2 ribOrig = new(0f, rib.Height * 0.5f);
                for (int h = 0; h < 2; h++)
                {
                    float phaseOff = h * MathHelper.Pi;
                    for (int s = 0; s < _trailCount - 1; s++)
                    {
                        float f0 = 1f - s / (float)_trailCount;
                        float f1 = 1f - (s + 1) / (float)_trailCount;
                        Vector2 p0 = _trail[s] + perp * (MathF.Sin(_helixPhase - s * 0.72f + phaseOff) * 38f * f0);
                        Vector2 p1 = _trail[s + 1] + perp * (MathF.Sin(_helixPhase - (s + 1) * 0.72f + phaseOff) * 38f * f1);
                        Vector2 seg = p1 - p0;
                        float segLen = seg.Length();
                        if (segLen < 1f) continue;
                        Main.spriteBatch.Draw(rib, p0 - Main.screenPosition, null, EffectDrawing.Emission(solarProf.BrightColor, 0.85f * f0 * fade),
                            seg.ToRotation(), ribOrig, new Vector2(segLen / rib.Width, (13f * f0) / rib.Height), SpriteEffects.None, 0f);
                        Main.spriteBatch.Draw(rib, p0 - Main.screenPosition, null, EffectDrawing.Emission(solarProf.CoreColor, 0.92f * f0 * fade),
                            seg.ToRotation(), ribOrig, new Vector2(segLen / rib.Width, (5f * f0) / rib.Height), SpriteEffects.None, 0f);
                    }
                }
            }

            // 3. Остриё вихревого гипер-копья в центре огненной спирали!
            Texture2D diamondR = EffectDrawing.SoftSharpDiamond;
            Main.spriteBatch.Draw(diamondR, spPos, null, EffectDrawing.Surface(prof.DarkColor, 0.92f * fade), dirAng, diamondR.Size() * 0.5f, new Vector2(210f / diamondR.Width, 34f / diamondR.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(diamondR, spPos, null, EffectDrawing.Emission(prof.BrightColor, 1.35f * fade), dirAng, diamondR.Size() * 0.5f, new Vector2(195f / diamondR.Width, 24f / diamondR.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(diamondR, spPos, null, EffectDrawing.Emission(prof.CoreColor, 1.25f * fade), dirAng, diamondR.Size() * 0.5f, new Vector2(150f / diamondR.Width, 11f / diamondR.Height), SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(spPos, dirAng, 0.22f, 180f * fade, 14f, solarProf.DarkColor, solarProf.BrightColor, solarProf.CoreColor, 0.88f * fade, 0.55f);
            return false;
        }

        if (Kind == KindLuminiteBounceDisc)
        {
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, Form, Projectile.Center, 66f, Projectile.rotation, 1, 5.8f, 0f, 0.92f, 0.84f * fade, 1.0f, Projectile.identity * 3.7f);
            return false;
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 sp = Projectile.Center - Main.screenPosition;
        float len = Kind == KindVortexStormLance ? 160f : 56f;
        float wid = Kind == KindVortexStormLance ? 19f : 11f;
        Main.spriteBatch.Draw(diamond, sp, null, EffectDrawing.Surface(prof.DarkColor, 0.85f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, wid / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, sp, null, EffectDrawing.Emission(prof.BrightColor, 1.18f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2((len * 0.94f) / diamond.Width, (wid * 0.70f) / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, sp, null, EffectDrawing.Emission(prof.CoreColor, 1.08f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2((len * 0.72f) / diamond.Width, (wid * 0.34f) / diamond.Height), SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// ЛКМ Sovereign's Pantheon — 5 уникальных 3-шаговых комбо + 5 особых АНИМАЦИЙ ШАГА 2 при соблюдении маршрута!
/// - Молот в Crushing Tempo: быстрый горизонтальный 360° вихрь вместо медленных вертикальных ударов!
/// - Мечи в Solar Tornado: пылающие 360° двойные спирали!
/// - Копьё в World-Breaker Quake: быстрые широкие штормовые зачистки-буры!
/// - Двуручник в Celestial Judgment: ускоренные дуги с вылетом звёздно-солнечных волн!
/// - Коса в Tempest Rail-Pierce: стремительные X-срезы с вихревой молнией!
/// ai[0] = step (0..2), ai[1] = packed(Form | Route<<4), ai[2] = durationTicks.
/// </summary>
public sealed class PantheonComboHoldout : ModProjectile
{
    public override string Texture => SovereignsPantheon.AssetPath;

    private int ComboStep => (int)Projectile.ai[0];
    private int PackedFormRoute => (int)Projectile.ai[1];
    private PantheonWeaponForm Form => (PantheonWeaponForm)Math.Clamp(PackedFormRoute & 0xF, 0, 4);
    private PantheonComboRoute ActiveRoute => (PantheonComboRoute)Math.Clamp((PackedFormRoute >> 4) & 0xF, 0, 5);
    private int DurationTicks => Math.Max(6, (int)Projectile.ai[2]);

    // Флаги особых маршрутных анимаций Шага 2!
    private bool IsHammerTempo360 => Form == PantheonWeaponForm.LuminiteHammer && ActiveRoute == PantheonComboRoute.CrushingTempo;
    private bool IsNebulaSolarSpiral => Form == PantheonWeaponForm.NebulaDualSwords && ActiveRoute == PantheonComboRoute.SolarTornado;
    private bool IsSpearDrillSweep => Form == PantheonWeaponForm.VortexSpear && ActiveRoute == PantheonComboRoute.WorldBreakerQuake;
    private bool IsSolarAstralWave => Form == PantheonWeaponForm.SolarGreatsword && ActiveRoute == PantheonComboRoute.CelestialJudgment;
    private bool IsScytheCrossLock => Form == PantheonWeaponForm.StardustScythe && ActiveRoute == PantheonComboRoute.TempestRailPierce;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _offhandAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.44f;
    private float _reachMult = 1f;
    private bool _isThrust;
    private bool _specialFired;
    private bool _slamShockActive;
    private int _slamShockAge;
    private Vector2 _slamImpactWorld;

    private bool Is360Swing => ComboStep == 2 || IsHammerTempo360 || IsNebulaSolarSpiral;

    private float BaseReachPx => (Form, ComboStep) switch
    {
        (PantheonWeaponForm.SolarGreatsword, 0) => 260f,
        (PantheonWeaponForm.SolarGreatsword, 1) => 300f,
        (PantheonWeaponForm.SolarGreatsword, _) => 390f,

        (PantheonWeaponForm.VortexSpear, 0) => 310f,
        (PantheonWeaponForm.VortexSpear, 1) => 330f,
        (PantheonWeaponForm.VortexSpear, _) => 270f,

        (PantheonWeaponForm.NebulaDualSwords, 0) => 128f,
        (PantheonWeaponForm.NebulaDualSwords, 1) => 143f,
        (PantheonWeaponForm.NebulaDualSwords, _) => 158f,

        (PantheonWeaponForm.StardustScythe, 0) => 215f,
        (PantheonWeaponForm.StardustScythe, 1) => 235f,
        (PantheonWeaponForm.StardustScythe, _) => 260f,

        (PantheonWeaponForm.LuminiteHammer, 0) => 320f,
        (PantheonWeaponForm.LuminiteHammer, 1) => 390f,
        _ => 430f
    };

    private float ReachPx => BaseReachPx * _reachMult * (IsHammerTempo360 ? 1.12f : (IsNebulaSolarSpiral ? 1.25f : 1.0f));

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (Is360Swing ? (ReachPx * 0.05f) : (ReachPx * 0.14f));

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
        Projectile.timeLeft = 65;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        if (!IsSolarAstralWave && Form == PantheonWeaponForm.SolarGreatsword && ComboStep == 1)
            return (t >= 0.28f && t <= 0.88f) ? null : false;
        if (!IsHammerTempo360 && Form == PantheonWeaponForm.LuminiteHammer && ComboStep == 1)
            return (t >= 0.28f && t <= 0.88f) ? null : false;
        return (t >= 0.08f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_isThrust)
        {
            float width = (ComboStep == 1 ? 112f : 78f) * MathF.Min(1.45f, _reachMult);
            Vector2 p0 = owner.MountedCenter - _aimDir * 14f;
            Vector2 p1 = owner.MountedCenter + _aimDir * ReachPx;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, width, ref c);
        }

        if (_slamShockActive)
        {
            float slamR = 320f * _reachMult;
            Vector2 ns = Vector2.Clamp(_slamImpactWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            if (Vector2.DistanceSquared(ns, _slamImpactWorld) <= slamR * slamR)
                return true;
        }

        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (Is360Swing)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.14f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SovereignsPantheonPlayer>().ApplyMasteryHitModifiers(ref modifiers);

        float mult = Form switch
        {
            PantheonWeaponForm.SolarGreatsword => ComboStep switch { 0 => 1.45f, 1 => 1.68f, _ => 2.15f },
            PantheonWeaponForm.VortexSpear => IsSpearDrillSweep ? 1.32f : (ComboStep switch { 0 => 1.15f, 1 => 0.56f, _ => 1.45f }),
            PantheonWeaponForm.NebulaDualSwords => IsNebulaSolarSpiral ? 0.58f : (ComboStep switch { 0 => 0.48f, 1 => 0.42f, _ => 0.62f }),
            PantheonWeaponForm.StardustScythe => IsScytheCrossLock ? 0.84f : (ComboStep switch { 0 => 1.10f, 1 => 1.24f, _ => 1.45f }),
            _ => IsHammerTempo360 ? 1.55f : (ComboStep switch { 0 => 1.75f, 1 => 2.35f, _ => 2.10f })
        };
        modifiers.SourceDamage *= mult * PantheonArsenalCatalog.GlobalDamageBalanceScale;
        modifiers.ArmorPenetration += 28;

        if ((Form == PantheonWeaponForm.SolarGreatsword && ComboStep == 2)
            || (!IsHammerTempo360 && Form == PantheonWeaponForm.LuminiteHammer && ComboStep == 1))
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
            pp.RegisterMasteryHit(Form, target, Projectile.damage);

            if ((Form == PantheonWeaponForm.LuminiteHammer && (ComboStep == 1 || IsHammerTempo360))
                && target.TryGetGlobalNPC(out PantheonLuminiteSunderGlobalNPC sunder))
                sunder.ApplySunder(0.20f, 6 * 60);
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SovereignsPantheon>());
        if (!Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 10f, 32f, prof.BrightColor, prof.CoreColor, 0.89f, 6, 13, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.GetPantheonParticleStyle(Form), target.Center, 5, 4f, 12f, 0.70f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3 || _isThrust)
            return;
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        PantheonAfterglowSystem.EmitSlash(
            Form, GetPivot(owner), ReachPx, _bladeAng, _swingDir,
            Math.Clamp(_sweptRad * 0.92f, 0.55f, Is360Swing ? 5.65f : 3.30f),
            _planeRot, _scaleY, opacity: 0.54f, intensity: 0.90f, maxAge: 13
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        int itemType = ModContent.ItemType<SovereignsPantheon>();
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != itemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();

        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction),
                ModContent.ProjectileType<PantheonWheelSelectorHoldout>(),
                Projectile.damage,
                Projectile.knockBack,
                Projectile.owner,
                ai0: itemType
            );
            Projectile.Kill();
            return;
        }

        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _reachMult = pp.ReachMultiplier;
            Projectile.timeLeft = DurationTicks;

            pp.RegisterComboStrike();
            pp.TriggerScytheCrescentsOnSwing(Projectile.GetSource_FromThis(), _aimDir, Projectile.damage, isScytheItself: Form == PantheonWeaponForm.StardustScythe);

            if (Form == PantheonWeaponForm.NebulaDualSwords)
            {
                Projectile.localNPCHitCooldown = Math.Max(2, DurationTicks / (ComboStep == 1 || IsNebulaSolarSpiral ? 3 : 2));
                if (ComboStep == 0 || IsNebulaSolarSpiral)
                    MeleeMotionHelper.SafeStepMove(owner, _aimDir * 28f, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                if (ComboStep == 2 || IsNebulaSolarSpiral)
                    pp.KeepSwapProtection(contactImmuneTicks: DurationTicks);
            }
            else if (Form == PantheonWeaponForm.VortexSpear && ComboStep == 1 && !IsSpearDrillSweep)
            {
                Projectile.localNPCHitCooldown = Math.Max(4, DurationTicks / 3);
            }
            else if (IsScytheCrossLock)
            {
                Projectile.localNPCHitCooldown = Math.Max(4, DurationTicks / 2); // 2 быстрых Х-хита!
            }

            // Особые маршрутные анимации Шага 2 полностью меняют геометрию ударов!
            _isThrust = (Form == PantheonWeaponForm.VortexSpear && ComboStep <= 1 && !IsSpearDrillSweep);

            if (IsHammerTempo360)
            {
                // CRUSHING TEMPO [2/3] — БЫСТРЫЙ ГОРИЗОНТАЛЬНЫЙ 360° ВИХРЬ МОЛОТА!
                _swingDir = (ComboStep % 2 == 0) ? _facing : -_facing;
                _planeRot = _aimAngle + (ComboStep % 2 == 0 ? 0.08f : -0.08f) * _facing;
                _scaleY = 0.34f; // Плоский скоростной горизонтальный 360°!
                _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.22f);
            }
            else if (IsNebulaSolarSpiral)
            {
                // SOLAR TORNADO [2/3] — ПЫЛАЮЩАЯ 360° СПИРАЛЬ ПАРНЫХ МЕЧЕЙ!
                _swingDir = (ComboStep % 2 == 0) ? _facing : -_facing;
                _planeRot = _aimAngle + (ComboStep % 2 == 0 ? 0.32f : -0.32f) * _facing;
                _scaleY = 0.46f;
                _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.22f);
            }
            else if (IsSpearDrillSweep)
            {
                // WORLD-BREAKER QUAKE [2/3] — ШИРОКИЕ ШТОРМОВЫЕ ГОРИЗОНТАЛЬНЫЕ ЗАЧИСТКИ КОПЬЁМ!
                _swingDir = (ComboStep % 2 == 0) ? _facing : -_facing;
                _planeRot = _aimAngle;
                _scaleY = 0.38f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.95f * _swingDir);
            }
            else if (IsSolarAstralWave)
            {
                // CELESTIAL JUDGMENT [2/3] — БЫСТРЫЕ ДИАГОНАЛЬНЫЕ АСТРАЛЬНЫЕ РАЗРУБЫ ДВУРУЧНИКА!
                _swingDir = (ComboStep % 2 == 0) ? _facing : -_facing;
                _planeRot = _aimAngle + (ComboStep % 2 == 0 ? 0.56f : -0.56f) * _facing;
                _scaleY = 0.50f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.78f * _swingDir);
            }
            else if (IsScytheCrossLock)
            {
                // TEMPEST RAIL-PIERCE [2/3] — СТРЕМИТЕЛЬНЫЕ X-ПЕРЕХЛЁСТЫ КОСОЙ!
                _swingDir = (ComboStep % 2 == 0) ? _facing : -_facing;
                _planeRot = _aimAngle + 0.60f * _facing;
                _scaleY = 0.48f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.75f * _swingDir);
            }
            else if (Form == PantheonWeaponForm.SolarGreatsword)
            {
                _swingDir = _facing;
                _planeRot = ComboStep == 0 ? (_aimAngle - 0.08f * _facing) : (ComboStep == 1 ? _aimAngle : (_aimAngle + 0.10f * _facing));
                _scaleY = ComboStep == 1 ? 0.96f : (ComboStep == 2 ? 0.48f : 0.38f);
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.85f * _swingDir);
            }
            else if (Form == PantheonWeaponForm.VortexSpear)
            {
                _swingDir = _facing;
                _planeRot = _aimAngle;
                _scaleY = 0.42f;
                _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f);
            }
            else if (Form == PantheonWeaponForm.NebulaDualSwords)
            {
                _swingDir = ComboStep % 2 == 0 ? _facing : -_facing;
                _planeRot = _aimAngle + (ComboStep == 0 ? 0.46f : (ComboStep == 1 ? 0.0f : -0.36f)) * _facing;
                _scaleY = 0.46f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.72f * _swingDir);
            }
            else if (Form == PantheonWeaponForm.StardustScythe)
            {
                _swingDir = ComboStep == 1 ? -_facing : _facing;
                _planeRot = ComboStep == 0 ? (_aimAngle + 0.50f * _facing) : (ComboStep == 1 ? _aimAngle : (_aimAngle - 0.24f * _facing));
                _scaleY = ComboStep == 1 ? 0.96f : 0.46f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.82f * _swingDir);
            }
            else
            {
                _swingDir = ComboStep == 0 ? -_facing : _facing;
                _planeRot = ComboStep == 2 ? (_aimAngle + 0.12f * _facing) : _aimAngle;
                _scaleY = ComboStep == 2 ? 0.44f : 0.96f;
                _startAng = Is360Swing ? (_aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f)) : (_aimAngle - 1.92f * _swingDir);
            }

            if (!Main.dedServ)
            {
                float pitch = IsHammerTempo360 ? 0.14f : (Form switch
                {
                    PantheonWeaponForm.SolarGreatsword => IsSolarAstralWave ? -0.10f : -0.38f,
                    PantheonWeaponForm.VortexSpear => 0.22f,
                    PantheonWeaponForm.NebulaDualSwords => 0.44f,
                    PantheonWeaponForm.StardustScythe => IsScytheCrossLock ? 0.18f : -0.06f,
                    _ => -0.46f
                });
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch + ComboStep * 0.06f, Volume = 0.90f }, owner.MountedCenter);
            }
        }

        _age++;
        if (_slamShockActive)
            _slamShockAge++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_specialFired && t >= 0.36f)
        {
            _specialFired = true;
            int shardT = ModContent.ProjectileType<PantheonElementalShard>();
            float gScale = PantheonArsenalCatalog.GlobalDamageBalanceScale;

            // Особые снаряды Шага 2 комбо-маршрутов!
            if (IsSolarAstralWave && Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter + _aimDir * 30f, _aimDir * 23f,
                    shardT, Math.Max(1, (int)(Projectile.damage * 0.72f * gScale)), 4f, Projectile.owner,
                    ai0: PantheonElementalShard.KindNebulaCrescentWave, ai1: (int)PantheonWeaponForm.SolarGreatsword);
            }
            else if (IsSpearDrillSweep && Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, _aimDir * 29f,
                    shardT, Math.Max(1, (int)(Projectile.damage * 0.68f * gScale)), 4f, Projectile.owner,
                    ai0: PantheonElementalShard.KindVortexStormLance, ai1: (int)PantheonWeaponForm.VortexSpear);
            }
            else if (IsHammerTempo360 && Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, _aimDir * 19f,
                    shardT, Math.Max(1, (int)(Projectile.damage * 0.62f * gScale)), 5f, Projectile.owner,
                    ai0: PantheonElementalShard.KindLuminiteBounceDisc, ai1: (int)PantheonWeaponForm.LuminiteHammer);
            }
            else if (IsNebulaSolarSpiral && Projectile.owner == Main.myPlayer)
            {
                for (int k = -1; k <= 1; k += 2)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, _aimDir.RotatedBy(k * 0.35f) * 20f,
                        shardT, Math.Max(1, (int)(Projectile.damage * 0.34f * gScale)), 2f, Projectile.owner,
                        ai0: PantheonElementalShard.KindHomingStarShard, ai1: (int)PantheonWeaponForm.SolarGreatsword);
            }
            else if (Form == PantheonWeaponForm.SolarGreatsword && ComboStep == 1 && Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter + _aimDir * (140f * _reachMult), Vector2.Zero,
                    shardT, Math.Max(1, (int)(Projectile.damage * 1.05f * gScale)), 6f, Projectile.owner,
                    ai0: PantheonElementalShard.KindSolarEruptionPillar, ai1: (int)Form);
            }
            else if (Form == PantheonWeaponForm.SolarGreatsword && ComboStep == 2 && Projectile.owner == Main.myPlayer)
            {
                for (int k = 0; k < 6; k++)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, ((k / 6f) * MathHelper.TwoPi).ToRotationVector2() * 17f,
                        shardT, Math.Max(1, (int)(Projectile.damage * 0.50f * gScale)), 4f, Projectile.owner,
                        ai0: PantheonElementalShard.KindHomingStarShard, ai1: (int)Form);
            }
            else if (Form == PantheonWeaponForm.VortexSpear && ComboStep == 2 && Projectile.owner == Main.myPlayer)
            {
                for (int k = -1; k <= 1; k += 2)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, _aimDir.RotatedBy(k * 0.14f) * 28f,
                        shardT, Math.Max(1, (int)(Projectile.damage * 0.80f * gScale)), 4f, Projectile.owner,
                        ai0: PantheonElementalShard.KindVortexStormLance, ai1: (int)Form);
            }
            else if (Form == PantheonWeaponForm.LuminiteHammer && ComboStep == 1 && !IsHammerTempo360)
            {
                _slamShockActive = true;
                _slamShockAge = 0;
                _slamImpactWorld = owner.MountedCenter + _aimDir * (145f * _reachMult);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.38f, Volume = 0.90f }, _slamImpactWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_slamImpactWorld, 22, 11f, 42f, prof.BrightColor, prof.CoreColor, 0.89f, 8, 17, 1.38f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_slamImpactWorld, Vector2.UnitY, 6.5f, 11f, 11, 1200f));
                }
            }
            else if (Form == PantheonWeaponForm.LuminiteHammer && ComboStep == 2 && !IsHammerTempo360 && Projectile.owner == Main.myPlayer)
            {
                for (int k = 0; k < 3; k++)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, _aimDir.RotatedBy(MathHelper.Lerp(-0.55f, 0.55f, k / 2f)) * 18f,
                        shardT, Math.Max(1, (int)(Projectile.damage * 0.72f * gScale)), 5f, Projectile.owner,
                        ai0: PantheonElementalShard.KindLuminiteBounceDisc, ai1: (int)Form);
            }
        }

        if (_isThrust)
        {
            float punch = t < 0.40f ? EaseOutExpo(t / 0.40f) : (1f - (t - 0.40f) / 0.60f);
            float armRot = _aimAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + _aimDir * MathHelper.Lerp(-12f, 34f, punch);
            Projectile.Center = owner.MountedCenter;
            bool flipT = _facing < 0;
            pp.ReportSinglePose(hand, _aimAngle + (flipT ? prof.TipAngle : -prof.TipAngle), flipT, prof.Scale, 2.35f);
            return;
        }

        float span = Is360Swing ? MathHelper.TwoPi * 0.96f : 3.65f;
        float ease = ((!IsSolarAstralWave && Form == PantheonWeaponForm.SolarGreatsword && ComboStep == 1)
            || (!IsHammerTempo360 && Form == PantheonWeaponForm.LuminiteHammer && ComboStep == 1))
            ? (t < 0.30f ? (t / 0.30f) * 0.08f : 0.08f + 0.92f * EaseOutExpo((t - 0.30f) / 0.70f))
            : EaseOutExpo(t);

        _sweptRad = span * ease;
        _bladeAng = _startAng + _swingDir * _sweptRad;
        _offhandAng = _aimAngle - (_bladeAng - _aimAngle);

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float fArm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);

        if (prof.IsDualWield)
        {
            float visOff = MathF.Atan2(MathF.Sin(_offhandAng - _planeRot) * _scaleY, MathF.Cos(_offhandAng - _planeRot)) + _planeRot;
            float bArm = visOff - MathHelper.PiOver2;
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArm);
            Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
            Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
            bool flipF = _swingDir < 0;
            bool flipB = _swingDir > 0;
            pp.ReportDualPose(
                fHand, visAng + (flipF ? prof.TipAngle : -prof.TipAngle), flipF,
                bHand, visOff + (flipB ? prof.TipAngle : -prof.TipAngle), flipB,
                prof.Scale, 2.35f
            );
        }
        else
        {
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArm - 0.16f * _facing);
            Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
            bool flip = _swingDir < 0;
            pp.ReportSinglePose(fHand, visAng + (flip ? prof.TipAngle : -prof.TipAngle), flip, prof.Scale, ActiveRoute != PantheonComboRoute.None ? 2.55f : 2.20f);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        if (_isThrust)
        {
            Vector2 orig = owner.MountedCenter + _aimDir * 16f;
            if (ComboStep == 1)
            {
                for (int k = -1; k <= 1; k++)
                {
                    float angK = _aimAngle + k * 0.16f;
                    EffectDrawing.DrawCelestialArsenalCone(
                        Main.spriteBatch, Form, orig, angK, ReachPx * (k == 0 ? 1.0f : 0.88f), 0.16f, t, 0.78f * MathF.Max(0.20f, env), Projectile.identity * 4.7f + k * 5.3f
                    );
                }
            }
            else
            {
                EffectDrawing.DrawCelestialArsenalCone(
                    Main.spriteBatch, Form, orig, _aimAngle, ReachPx, 0.20f, t, 0.84f * MathF.Max(0.20f, env), Projectile.identity * 4.7f
                );
            }
            return false;
        }

        if (_slamShockActive)
        {
            float sp = MathHelper.Clamp(_slamShockAge / 18f, 0f, 1f);
            EffectDrawing.BurningShockwaveProfile slamWave = EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
            {
                CoreColor = prof.CoreColor,
                MidColor = prof.BrightColor,
                TrailColor = prof.DarkColor,
                StartRadiusPx = 22f,
                MaxRadiusPx = 315f * _reachMult,
                EdgeThicknessPx = 24f,
                TrailLengthPx = 105f,
                EdgeJaggednessPx = 18f,
                NoiseFrequency = 8.6f,
                TrailTurbulence = 0.70f,
                FlowSpeed = 6.2f,
                ExpandEasePower = 2.08f
            };
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _slamImpactWorld, sp, in slamWave, opacity: 0.82f);
        }

        float sweptVis = Math.Clamp((_sweptRad - 0.18f) / 0.55f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.28f, Is360Swing ? 5.65f : 3.45f);

        EffectDrawing.DrawCelestialArsenalTrail(
            Main.spriteBatch, Form, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.82f, 0.92f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        // Вторая встречная дуга: для парных мечей Nebula, для X-косы в Tempest Rail-Pierce, и огненный дубль в Solar Tornado / Crushing Tempo!
        if (prof.IsDualWield || IsScytheCrossLock || IsHammerTempo360)
        {
            PantheonWeaponForm echoColorForm = IsNebulaSolarSpiral ? PantheonWeaponForm.SolarGreatsword
                : (IsHammerTempo360 ? PantheonWeaponForm.NebulaDualSwords
                : (IsScytheCrossLock ? PantheonWeaponForm.VortexSpear : Form));
            EffectDrawing.DrawCelestialArsenalTrail(
                Main.spriteBatch, echoColorForm, pivot, ReachPx * (IsHammerTempo360 ? 0.84f : 0.92f),
                _offhandAng, -_swingDir, dynArc * 0.84f, _aimAngle - (_planeRot - _aimAngle), _scaleY,
                env * sweptVis * 0.64f, 0.96f, Projectile.identity * 11.7f
            );
        }

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.20f,
            maxLengthPx: (Is360Swing ? 190f : 130f) * env * sweptVis,
            maxThicknessPx: Is360Swing ? 12f : 9f,
            darkColor: prof.DarkColor,
            glowColor: prof.BrightColor,
            coreColor: prof.CoreColor,
            opacity: 0.80f * env * sweptVis,
            crossRatio: 0.60f
        );

        return false;
    }
}

public sealed class PantheonWheelSelectorHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _lastQuadrant = -1;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    private static int ComputeQuadrant(Vector2 delta)
    {
        if (delta.LengthSquared() < 18f * 18f)
            return -1;
        if (MathF.Abs(delta.Y) >= MathF.Abs(delta.X))
            return delta.Y < 0f ? 0 : 2;
        return delta.X >= 0f ? 1 : 3;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.timeLeft = 6;
        Projectile.Center = owner.MountedCenter;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
        int hovered = Projectile.owner == Main.myPlayer
            ? ComputeQuadrant(Main.MouseWorld - owner.MountedCenter)
            : -1;

        if (hovered != _lastQuadrant && hovered >= 0 && !Main.dedServ && Projectile.owner == Main.myPlayer)
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.25f + hovered * 0.12f, Volume = 0.45f }, owner.MountedCenter);
        _lastQuadrant = hovered;

        pp.UpdateWheelSelection(hovered);

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : false;

        if (!holdingRmb && _age >= 2)
        {
            if (Projectile.owner == Main.myPlayer && hovered >= 0
                && pp.TryExecuteSwapToQuadrant(hovered, out _, out PantheonWeaponForm toForm, out PantheonSwapMove move, out PantheonComboRoute completedRoute, out int totalStacks))
            {
                Vector2 aim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                if (completedRoute != PantheonComboRoute.None)
                {
                    // Завершена одна из 5 сигнатурных Комбо-Последовательностей -> выделенный кинематографический Финишер!
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter,
                        aim,
                        ModContent.ProjectileType<PantheonComboFinisherHoldout>(),
                        Projectile.damage,
                        Projectile.knockBack * 1.65f,
                        Projectile.owner,
                        ai0: (int)completedRoute,
                        ai1: (int)toForm,
                        ai2: totalStacks
                    );
                }
                else
                {
                    // Обычный свап-удар из 20 переходов
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter,
                        aim,
                        ModContent.ProjectileType<PantheonSwapAttackHoldout>(),
                        Projectile.damage,
                        Projectile.knockBack * 1.45f,
                        Projectile.owner,
                        ai0: (int)move,
                        ai1: (int)toForm,
                        ai2: totalStacks
                    );
                }
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

/// <summary>
/// Исполняет 20 стандартных свап-ударов Sovereign's Pantheon (масштабируются от стаков Молота и общего настака).
/// ai[0] = PantheonSwapMove (0..19), ai[1] = NewForm (0..4), ai[2] = totalStacks.
/// </summary>
public sealed class PantheonSwapAttackHoldout : ModProjectile
{
    public override string Texture => SovereignsPantheon.AssetPath;

    private PantheonSwapMove Move => (PantheonSwapMove)Math.Clamp((int)Projectile.ai[0], 0, 19);
    private PantheonWeaponForm NewForm => (PantheonWeaponForm)Math.Clamp((int)Projectile.ai[1], 0, 4);
    private int TotalStacksAtCast => Math.Clamp((int)Projectile.ai[2], 0, 25);

    private int _age;
    private int _totalTicks = 24;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _originWorld;
    private Vector2 _startWorld;
    private float _spinAngle;
    private float _hitRadius = 380f;
    private float _reachMult = 1f;
    private bool _triggeredMain;
    private int _burstStage;

    private bool IsConeMove => Move is PantheonSwapMove.SpearToGreatsword_SolarBreachCone
        or PantheonSwapMove.ScytheToSpear_CycloneTridentFan
        or PantheonSwapMove.HammerToSpear_HyperionRailThrust;

    private bool IsKillAura3D => Move is PantheonSwapMove.DualsToSpear_Vortex3DKillAura
        or PantheonSwapMove.DualsToScythe_AstralSpiralTempest;

    private bool IsWhirlwind => Move is PantheonSwapMove.DualsToGreatsword_SolarWhirlwind
        or PantheonSwapMove.GreatswordToScythe_ConstellationReap
        or PantheonSwapMove.SpearToHammer_OrbitalSeismograph;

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
        Projectile.timeLeft = 65;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsWhirlwind || Move == PantheonSwapMove.SpearToDuals_NebulaStarFlurry || Move == PantheonSwapMove.DualsToHammer_PrismaticTripleBreak)
            return (_age >= 2 && _age <= _totalTicks - 2) ? null : false;
        if (Move == PantheonSwapMove.SpearToGreatsword_SolarBreachCone)
            return (_age >= 6 && _age <= _totalTicks - 3) ? null : false;
        return (_age >= 2 && _age <= _totalTicks - 3) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsConeMove)
        {
            float halfAng = Move == PantheonSwapMove.HammerToSpear_HyperionRailThrust ? 0.22f
                : (Move == PantheonSwapMove.ScytheToSpear_CycloneTridentFan ? 0.56f : 0.64f);
            Vector2 nearC = Vector2.Clamp(_originWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 toT = nearC - _originWorld;
            float dist = toT.Length();
            if (dist > _hitRadius) return false;
            if (dist < 72f) return true;
            return MathF.Abs(MathHelper.WrapAngle(toT.ToRotation() - _aimAngle)) <= halfAng + 0.10f;
        }

        Vector2 center = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, center) <= _hitRadius * _hitRadius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SovereignsPantheonPlayer>().ApplyMasteryHitModifiers(ref modifiers);

        float mult = Move switch
        {
            PantheonSwapMove.SpearToGreatsword_SolarBreachCone => 3.55f,
            PantheonSwapMove.DualsToGreatsword_SolarWhirlwind => 0.78f,
            PantheonSwapMove.DualsToSpear_Vortex3DKillAura => 1.48f,
            PantheonSwapMove.SpearToDuals_NebulaStarFlurry => 0.52f,
            PantheonSwapMove.DualsToHammer_PrismaticTripleBreak => 1.55f,
            PantheonSwapMove.HammerToGreatsword_SupernovaShatter => 3.40f,
            PantheonSwapMove.GreatswordToHammer_MeteorCrash => 3.40f,
            PantheonSwapMove.HammerToSpear_HyperionRailThrust => 3.50f,
            PantheonSwapMove.ScytheToGreatsword_HeliosGuillotine => 3.25f,
            PantheonSwapMove.ScytheToHammer_GravityCollapse => 3.30f,
            _ => 2.35f
        };
        float stackBonus = 1f + Math.Clamp(TotalStacksAtCast * 0.02f, 0f, 0.36f);
        modifiers.SourceDamage *= mult * stackBonus * PantheonArsenalCatalog.GlobalDamageBalanceScale;
        modifiers.ArmorPenetration += 36;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SovereignsPantheonPlayer>().RegisterMasteryHit(NewForm, target, Projectile.damage);

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SovereignsPantheon>());
        if (!Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(NewForm);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 11f, 36f, prof.BrightColor, prof.CoreColor, 0.89f, 7, 15, 1.25f);
        }
    }

    private void SpawnAuxiliary(int kind, Vector2 pos, Vector2 vel, float dmgMult, float extra = 0f, PantheonWeaponForm? formOverride = null)
    {
        if (Projectile.owner != Main.myPlayer)
            return;
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            pos, vel,
            ModContent.ProjectileType<PantheonElementalShard>(),
            Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult * PantheonArsenalCatalog.GlobalDamageBalanceScale)),
            5.0f,
            Projectile.owner,
            ai0: kind,
            ai1: (int)(formOverride ?? NewForm),
            ai2: extra
        );
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        int itemType = ModContent.ItemType<SovereignsPantheon>();
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != itemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(NewForm);

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _startWorld = owner.MountedCenter;
            _originWorld = owner.MountedCenter;
            _reachMult = pp.ReachMultiplier;

            pp.TriggerScytheCrescentsOnSwing(Projectile.GetSource_FromThis(), _aimDir, Projectile.damage, isScytheItself: NewForm == PantheonWeaponForm.StardustScythe);

            switch (Move)
            {
                case PantheonSwapMove.SpearToGreatsword_SolarBreachCone:
                    _totalTicks = 24; _hitRadius = 450f * _reachMult;
                    pp.KeepSwapProtection(contactImmuneTicks: 24, projDrTicks: 24, projDrRatio: 0.50f);
                    break;
                case PantheonSwapMove.DualsToGreatsword_SolarWhirlwind:
                    _totalTicks = 42; _hitRadius = MathF.Min(760f, 440f * _reachMult);
                    Projectile.localNPCHitCooldown = pp.Mastery.NebulaStacks >= 4 ? 4 : 5;
                    pp.KeepSwapProtection(contactImmuneTicks: 20);
                    break;
                case PantheonSwapMove.DualsToSpear_Vortex3DKillAura:
                    _totalTicks = 28; _hitRadius = MathF.Min(760f, 440f * _reachMult);
                    Projectile.localNPCHitCooldown = 8;
                    pp.KeepSwapProtection(contactImmuneTicks: 16);
                    break;
                case PantheonSwapMove.GreatswordToSpear_TempestPiercer:
                    _totalTicks = 20; _hitRadius = 290f * _reachMult;
                    pp.KeepSwapProtection(contactImmuneTicks: 20, projDrTicks: 18, projDrRatio: 0.40f);
                    break;
                case PantheonSwapMove.ScytheToSpear_CycloneTridentFan:
                    _totalTicks = 22; _hitRadius = 520f * _reachMult;
                    break;
                case PantheonSwapMove.HammerToSpear_HyperionRailThrust:
                    _totalTicks = 22; _hitRadius = MathF.Min(1050f, 680f * _reachMult);
                    owner.velocity = -_aimDir * 11f;
                    break;
                case PantheonSwapMove.GreatswordToDuals_PhantomBlinkCross:
                    _totalTicks = 20; _hitRadius = 280f * _reachMult;
                    pp.KeepSwapProtection(contactImmuneTicks: 20);
                    break;
                case PantheonSwapMove.SpearToDuals_NebulaStarFlurry:
                    _totalTicks = 28; _hitRadius = 300f * _reachMult;
                    Projectile.localNPCHitCooldown = 4;
                    break;
                case PantheonSwapMove.ScytheToDuals_TwinAstralMirrors:
                    _totalTicks = 22; _hitRadius = 295f * _reachMult;
                    break;
                case PantheonSwapMove.HammerToDuals_KineticNovaBurst:
                    _totalTicks = 20; _hitRadius = 320f * _reachMult;
                    break;
                case PantheonSwapMove.ScytheToGreatsword_HeliosGuillotine:
                    _totalTicks = 24; _hitRadius = 380f * _reachMult;
                    owner.velocity = new Vector2(_facing * 5.5f, -9.5f);
                    pp.KeepSwapProtection(contactImmuneTicks: 18);
                    break;
                case PantheonSwapMove.HammerToGreatsword_SupernovaShatter:
                    _totalTicks = 26; _hitRadius = 420f * _reachMult;
                    break;
                case PantheonSwapMove.GreatswordToScythe_ConstellationReap:
                    _totalTicks = 28; _hitRadius = 365f * _reachMult;
                    Projectile.localNPCHitCooldown = 10;
                    break;
                case PantheonSwapMove.SpearToScythe_LunarHalfMoon:
                    _totalTicks = 20; _hitRadius = 310f * _reachMult;
                    break;
                case PantheonSwapMove.DualsToScythe_AstralSpiralTempest:
                    _totalTicks = 26; _hitRadius = 390f * _reachMult;
                    Projectile.localNPCHitCooldown = 7;
                    break;
                case PantheonSwapMove.HammerToScythe_CelestialVerdict:
                    _totalTicks = 24; _hitRadius = 370f * _reachMult;
                    break;
                case PantheonSwapMove.GreatswordToHammer_MeteorCrash:
                    _totalTicks = 24; _hitRadius = 460f * _reachMult;
                    pp.KeepSwapProtection(contactImmuneTicks: 22, projDrTicks: 20, projDrRatio: 0.40f);
                    break;
                case PantheonSwapMove.SpearToHammer_OrbitalSeismograph:
                    _totalTicks = 30; _hitRadius = 450f * _reachMult;
                    Projectile.localNPCHitCooldown = 9;
                    break;
                case PantheonSwapMove.DualsToHammer_PrismaticTripleBreak:
                    _totalTicks = 27; _hitRadius = 420f * _reachMult;
                    Projectile.localNPCHitCooldown = 8;
                    break;
                default:
                    _totalTicks = 26; _hitRadius = 520f * _reachMult;
                    break;
            }

            Projectile.timeLeft = _totalTicks + 2;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.15f, Volume = 0.88f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.92f }, owner.MountedCenter);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);
        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (Move == PantheonSwapMove.SpearToGreatsword_SolarBreachCone && _age <= 7)
        {
            pp.KeepSwapProtection(contactImmuneTicks: 10, projDrTicks: 10, projDrRatio: 0.50f);
            MeleeMotionHelper.SafeStepMove(owner, _aimDir * (300f / 7f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = _aimDir * 7f; owner.gravity = 0f; owner.fallStart = (int)(owner.position.Y / 16f);
            _originWorld = owner.MountedCenter + _aimDir * 16f;
        }
        else if (Move == PantheonSwapMove.GreatswordToSpear_TempestPiercer && _age <= 8)
        {
            pp.KeepSwapProtection(contactImmuneTicks: 10, projDrTicks: 10, projDrRatio: 0.40f);
            MeleeMotionHelper.SafeStepMove(owner, _aimDir * (340f / 8f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = _aimDir * 8f; owner.gravity = 0f; owner.fallStart = (int)(owner.position.Y / 16f);
        }
        else if (Move == PantheonSwapMove.GreatswordToDuals_PhantomBlinkCross && _age <= 6)
        {
            pp.KeepSwapProtection(contactImmuneTicks: 10);
            MeleeMotionHelper.SafeStepMove(owner, _aimDir * (250f / 6f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = _aimDir * 7f; owner.gravity = 0f; owner.fallStart = (int)(owner.position.Y / 16f);
        }
        else if (Move == PantheonSwapMove.GreatswordToHammer_MeteorCrash && _age <= 7)
        {
            pp.KeepSwapProtection(contactImmuneTicks: 10, projDrTicks: 10, projDrRatio: 0.40f);
            MeleeMotionHelper.SafeStepMove(owner, _aimDir * (260f / 7f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = _aimDir * 6f; owner.gravity = 0f; owner.fallStart = (int)(owner.position.Y / 16f);
        }
        else
        {
            _originWorld = owner.MountedCenter + _aimDir * 16f;
        }

        if (!_triggeredMain && ((Move == PantheonSwapMove.SpearToGreatsword_SolarBreachCone && _age == 7) || (Move != PantheonSwapMove.SpearToGreatsword_SolarBreachCone && _age == 4)))
        {
            _triggeredMain = true;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.18f, Volume = 0.86f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 24, 13f, 46f, prof.BrightColor, prof.CoreColor, 0.89f, 8, 17, 1.42f);
            }

            switch (Move)
            {
                case PantheonSwapMove.SpearToGreatsword_SolarBreachCone:
                    if (!Main.dedServ) PantheonAfterglowSystem.EmitCone(NewForm, _originWorld, _aimAngle, _hitRadius, 0.62f, 0.62f, 15);
                    break;
                case PantheonSwapMove.ScytheToGreatsword_HeliosGuillotine:
                    for (int k = 1; k <= 4; k++) SpawnAuxiliary(PantheonElementalShard.KindSolarEruptionPillar, owner.MountedCenter + _aimDir * (k * 105f), Vector2.Zero, 1.0f);
                    break;
                case PantheonSwapMove.HammerToGreatsword_SupernovaShatter:
                    for (int k = 0; k < 10; k++) SpawnAuxiliary(PantheonElementalShard.KindHomingStarShard, owner.MountedCenter, ((k / 10f) * MathHelper.TwoPi).ToRotationVector2() * 17f, 0.55f);
                    break;
                case PantheonSwapMove.GreatswordToSpear_TempestPiercer:
                    for (int k = -1; k <= 1; k++) SpawnAuxiliary(PantheonElementalShard.KindVortexStormLance, owner.MountedCenter, _aimDir.RotatedBy(k * 0.16f) * 28f, 1.05f);
                    break;
                case PantheonSwapMove.ScytheToSpear_CycloneTridentFan:
                    for (int k = -1; k <= 1; k++) SpawnAuxiliary(PantheonElementalShard.KindVortexStormLance, owner.MountedCenter, _aimDir.RotatedBy(k * 0.34f) * 30f, 1.05f);
                    break;
                case PantheonSwapMove.SpearToDuals_NebulaStarFlurry:
                    for (int k = 0; k < 8; k++) SpawnAuxiliary(PantheonElementalShard.KindHomingStarShard, owner.MountedCenter, (_aimAngle + MathHelper.Lerp(-1.1f, 1.1f, k / 7f)).ToRotationVector2() * 19f, 0.40f);
                    break;
                case PantheonSwapMove.ScytheToDuals_TwinAstralMirrors:
                    Vector2 focusM = owner.MountedCenter + _aimDir * 175f;
                    Vector2 perpM = new(-_aimDir.Y, _aimDir.X);
                    SpawnAuxiliary(PantheonElementalShard.KindNebulaMirrorClone, focusM + perpM * 90f, Vector2.Zero, 1.20f, _aimAngle);
                    SpawnAuxiliary(PantheonElementalShard.KindNebulaMirrorClone, focusM - perpM * 90f, Vector2.Zero, 1.20f, _aimAngle);
                    break;
                case PantheonSwapMove.HammerToDuals_KineticNovaBurst:
                    for (int k = 0; k < 5; k++) SpawnAuxiliary(PantheonElementalShard.KindNebulaCrescentWave, owner.MountedCenter, _aimDir.RotatedBy(MathHelper.Lerp(-0.48f, 0.48f, k / 4f)) * 22f, 0.85f);
                    break;
                case PantheonSwapMove.GreatswordToScythe_ConstellationReap:
                {
                    int kKind = pp.Mastery.ScytheHomingUnlocked ? PantheonElementalShard.KindHomingMoonCrescent : PantheonElementalShard.KindStraightMoonCrescent;
                    for (int k = 0; k < 8; k++) SpawnAuxiliary(kKind, owner.MountedCenter, ((k / 8f) * MathHelper.TwoPi).ToRotationVector2() * 17f, 0.50f, k % 2 == 0 ? 1f : -1f);
                    break;
                }
                case PantheonSwapMove.SpearToScythe_LunarHalfMoon:
                    SpawnAuxiliary(PantheonElementalShard.KindGiantLunarCrescent, owner.MountedCenter + _aimDir * 45f, _aimDir * 24f, 2.05f, _facing);
                    break;
                case PantheonSwapMove.DualsToScythe_AstralSpiralTempest:
                {
                    int kKind = pp.Mastery.ScytheHomingUnlocked ? PantheonElementalShard.KindHomingMoonCrescent : PantheonElementalShard.KindStraightMoonCrescent;
                    for (int k = 0; k < 10; k++) SpawnAuxiliary(kKind, owner.MountedCenter, ((k / 10f) * MathHelper.TwoPi).ToRotationVector2() * 18f, 0.45f, k % 2 == 0 ? 1f : -1f);
                    break;
                }
                case PantheonSwapMove.HammerToScythe_CelestialVerdict:
                    for (int k = 0; k < 4; k++) SpawnAuxiliary(PantheonElementalShard.KindFallingStarScythe, owner.MountedCenter + _aimDir * (110f + k * 95f) + new Vector2(0f, -320f), new Vector2(0f, 16f), 1.45f);
                    break;
                case PantheonSwapMove.SpearToHammer_OrbitalSeismograph:
                    for (int k = 0; k < 8; k++) SpawnAuxiliary(PantheonElementalShard.KindLuminiteBounceDisc, owner.MountedCenter, ((k / 8f) * MathHelper.TwoPi).ToRotationVector2() * 17f, 0.84f);
                    break;
            }
        }

        if (Move == PantheonSwapMove.DualsToHammer_PrismaticTripleBreak && (_age == 9 || _age == 18))
        {
            _burstStage++;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f + _burstStage * 0.12f, Volume = 0.85f }, owner.MountedCenter + _aimDir * 120f);
        }

        float spinRate = Move == PantheonSwapMove.DualsToGreatsword_SolarWhirlwind ? 5.2f : (IsKillAura3D ? 2.4f : 1.35f);
        _spinAngle = _aimAngle + _facing * MathHelper.TwoPi * spinRate * t;
        float poseAng = IsConeMove ? _aimAngle : _spinAngle;
        float armRot = poseAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        bool flip = _facing < 0;
        if (prof.IsDualWield)
        {
            float offA = _aimAngle - (poseAng - _aimAngle);
            Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, offA - MathHelper.PiOver2);
            pp.ReportDualPose(hand, poseAng + (flip ? prof.TipAngle : -prof.TipAngle), flip, bHand, offA + (!flip ? prof.TipAngle : -prof.TipAngle), !flip, prof.Scale * 1.08f, 2.60f);
        }
        else
        {
            pp.ReportSinglePose(hand, poseAng + (flip ? prof.TipAngle : -prof.TipAngle), flip, prof.Scale * 1.08f, 2.60f);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(NewForm);
        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float fade = 1f - t * t;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = owner.MountedCenter;

        if (IsConeMove)
        {
            float halfAng = Move == PantheonSwapMove.HammerToSpear_HyperionRailThrust ? 0.18f
                : (Move == PantheonSwapMove.ScytheToSpear_CycloneTridentFan ? 0.56f : 0.62f);

            if (Move == PantheonSwapMove.SpearToGreatsword_SolarBreachCone && _age < 7)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, center, new Vector2[] { Vector2.Lerp(_startWorld, center, 0.5f), _startWorld },
                    58f, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.80f, 0.65f
                );
                return false;
            }

            float ct = Move == PantheonSwapMove.SpearToGreatsword_SolarBreachCone
                ? MathHelper.Clamp((_age - 6) / (float)Math.Max(1, _totalTicks - 6), 0f, 1f)
                : t;
            float cEnv = MathF.Sin(MathF.Min(1f, ct * 1.08f) * MathHelper.Pi);
            EffectDrawing.DrawCelestialArsenalCone(Main.spriteBatch, NewForm, _originWorld, _aimAngle, _hitRadius, halfAng, ct, 0.84f * MathF.Max(0.22f, cEnv), Projectile.identity * 5.3f);
            return false;
        }

        if (IsKillAura3D)
        {
            float rMain = _hitRadius * MathHelper.Lerp(0.58f, 1.0f, 1f - MathF.Pow(1f - t, 2.6f));
            float[] rots = new float[] { 0.0f, 0.64f, -0.64f, 1.18f, -1.18f };
            float[] sys  = new float[] { 0.34f, 0.44f, 0.44f, 0.60f, 0.92f };
            float[] rMul = new float[] { 1.00f, 0.94f, 0.88f, 0.82f, 0.76f };

            for (int i = 0; i < 5; i++)
            {
                int dir = (i % 2 == 0) ? _facing : -_facing;
                EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, NewForm, center, rMain * rMul[i], _spinAngle * (i % 2 == 0 ? 1.0f : -1.15f) + i * 1.25f, dir, 5.95f, rots[i] + time * 0.55f * dir, sys[i], env * (i == 0 ? 0.78f : 0.64f), 0.95f, Projectile.identity * 4.1f + i * 11.7f);
            }
            return false;
        }

        if (IsWhirlwind)
        {
            float opW = MathF.Max(0.32f, env);
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, NewForm, center, _hitRadius, _spinAngle, _facing, 6.0f, 0.14f * _facing, 0.42f, opW * 0.80f, 1.0f, Projectile.identity * 3.7f);
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, NewForm, center, _hitRadius * 0.82f, -_spinAngle * 1.2f, -_facing, 5.75f, -0.30f * _facing, 0.48f, opW * 0.68f, 1.0f, Projectile.identity * 9.3f);
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation), center, _hitRadius * 0.58f, time * 6.5f * _facing, 1.12f, 0f, 0f, prof.BrightColor * (0.54f * opW), additive: true);
            return false;
        }

        EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, NewForm, center, _hitRadius, _spinAngle, _facing, 5.60f, _aimAngle + 0.48f * _facing, 0.54f, env * 0.78f, 0.96f, Projectile.identity * 4.9f);
        EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, NewForm, center, _hitRadius * 0.86f, -_spinAngle, -_facing, 5.10f, _aimAngle - 0.48f * _facing, 0.54f, env * 0.66f, 0.96f, Projectile.identity * 12.1f);
        EffectDrawing.DrawSharpCrossFlare(center - Main.screenPosition, _aimAngle, t, _hitRadius * 0.95f, 18f, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.78f * fade, 0.70f);
        return false;
    }
}

/// <summary>
/// Выделенный кинематографический снаряд для 5 СИГНАТУРНЫХ КОМБО-ФИНИШЕРОВ Sovereign's Pantheon
/// (каждый отвечает за свою тактическую роль и продлевает 5/5 бафф своего оружия до 10 секунд!):
/// 1) SOLAR TORNADO (Spear -> Duals -> Greatsword): Сокрушительный ДПС, ДЕЛЯЩИЙСЯ МЕЖДУ ВРАГАМИ (невероятный урон против 1 босса!) + 5 восходящих 3D-колец!
/// 2) CRUSHING TEMPO (Scythe -> Hammer -> Duals): Полная неуязвимость + цепочка рывков и экранных X-срезов по ВСЕМ врагам на экране + безопасный выход к курсору!
/// 3) WORLD-BREAKER QUAKE (Duals -> Spear -> Hammer): Колоссальный AoE-шоквейв почти на 2 экрана (~1650px) + 12 лучей + 12 дисков + -25% DEF!
/// 4) CELESTIAL JUDGMENT (Hammer -> Greatsword -> Scythe): Созвездие над героем + 18 самонаводящихся полумесяцев + 6 падающих кос + +40 HP и вампиризм!
/// 5) TEMPEST RAIL-PIERCE (Greatsword -> Scythe -> Spear): Почти 2-экранный (~1700px) бронебойный рельс-луч (игнор 65% DEF) + 3D Storm Rings + 5 копий + отскок!
/// ai[0] = PantheonComboRoute (1..5), ai[1] = FinisherForm (0..4), ai[2] = totalStacksAtCast.
/// </summary>
public sealed class PantheonComboFinisherHoldout : ModProjectile
{
    public override string Texture => SovereignsPantheon.AssetPath;

    private const int TempoMaxBlinks = 7;
    private const int RailChargeTicks = 36; // Ровно 0.60 секунды задержки перед выстрелом Tempest Rail-Pierce!

    private PantheonComboRoute Route => (PantheonComboRoute)Math.Clamp((int)Projectile.ai[0], 1, 5);
    private PantheonWeaponForm Form => (PantheonWeaponForm)Math.Clamp((int)Projectile.ai[1], 0, 4);
    private int TotalStacksAtCast => Math.Clamp((int)Projectile.ai[2], 0, 25);

    private int _age;
    private int _totalTicks = 40;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _spinAngle;
    private float _reachMult = 1f;
    private float _finisherRadius = 700f;
    private bool _mainFired;
    private Vector2 _impactOrigin;

    // Для Solar Tornado Split-DPS: актуальное число врагов внутри радиуса торнадо
    private int _tornadoEnemyCount = 1;

    // Для Crushing Tempo: список экранных блиц-точек и полоса рывков
    private readonly int[] _tempoNpcQueue = new int[TempoMaxBlinks];
    private int _tempoQueueCount;
    private int _tempoStrikeIndex;
    private int _tempoStepTimer;
    private Vector2 _tempoPrevPos;
    private Vector2 _tempoCurPos;
    private readonly Vector2[] _tempoSlashCenters = new Vector2[TempoMaxBlinks];
    private readonly float[] _tempoSlashAngles = new float[TempoMaxBlinks];
    private readonly int[] _tempoSlashAges = new int[TempoMaxBlinks];
    private int _tempoSlashCount;
    private bool _tempoEscaped;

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
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 80;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        return Route switch
        {
            PantheonComboRoute.SolarTornado => (_age >= 2 && _age <= _totalTicks - 3) ? null : false,
            PantheonComboRoute.CrushingTempo => false, // Урон Crushing Tempo наносится напрямую при каждом экранном блиц-ударе + X-срезе!
            PantheonComboRoute.WorldBreakerQuake => (_mainFired && _age >= 8 && _age <= 16) ? null : false,
            PantheonComboRoute.CelestialJudgment => (_age >= 4 && _age <= 14) ? null : false,
            PantheonComboRoute.TempestRailPierce => (_mainFired && _age >= RailChargeTicks && _age <= RailChargeTicks + 9) ? null : false,
            _ => false
        };
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (Route == PantheonComboRoute.TempestRailPierce)
        {
            Vector2 p0 = _impactOrigin - _aimDir * 30f;
            Vector2 p1 = _impactOrigin + _aimDir * 1720f;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 210f, ref c);
        }

        Vector2 center = Route == PantheonComboRoute.WorldBreakerQuake ? _impactOrigin : owner.MountedCenter;
        Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, center) <= _finisherRadius * _finisherRadius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SovereignsPantheonPlayer>().ApplyMasteryHitModifiers(ref modifiers);

        float stackBoost = 1f + Math.Clamp(TotalStacksAtCast * 0.025f, 0f, 0.45f);
        float mult;

        switch (Route)
        {
            case PantheonComboRoute.SolarTornado:
            {
                // СОКРУШИТЕЛЬНЫЙ ДПС, ДЕЛЯЩИЙСЯ МЕЖДУ ВРАГАМИ (невероятный урон против 1 цели!)
                float splitFactor = MathF.Max(0.25f, 1.0f / MathF.Max(1, _tornadoEnemyCount));
                mult = 2.05f * splitFactor;
                modifiers.ArmorPenetration += 55;
                break;
            }
            case PantheonComboRoute.WorldBreakerQuake:
                // Почти 2-экранная AoE-зачистка (+350% урона -> 4.90f * 4.5f = 22.05f!)
                mult = 22.05f;
                modifiers.ArmorPenetration += 50;
                break;
            case PantheonComboRoute.CelestialJudgment:
                // Финальное комбо с косой (-150% от v64 -> 300% от базы: 3.20f * 3.0f = 9.60f!)
                mult = 9.60f;
                modifiers.ArmorPenetration += 45;
                break;
            case PantheonComboRoute.TempestRailPierce:
                // 0.6с заряженный рельс-выстрел: +500% урона финального выстрела (5.65f * 6.0f = 33.90f) + игнор 65% брони!
                mult = 33.90f;
                modifiers.Defense *= 0.35f;
                modifiers.ArmorPenetration += 60;
                break;
            default:
                mult = 3.0f;
                break;
        }

        modifiers.SourceDamage *= mult * stackBoost * PantheonArsenalCatalog.GlobalDamageBalanceScale;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
            pp.RegisterMasteryHit(Form, target, Projectile.damage);
            if (Route == PantheonComboRoute.WorldBreakerQuake && target.TryGetGlobalNPC(out PantheonLuminiteSunderGlobalNPC sunder))
                sunder.ApplySunder(0.25f, 10 * 60);
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SovereignsPantheon>());
        if (!Main.dedServ)
        {
            ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 11f, 38f, prof.BrightColor, prof.CoreColor, 0.89f, 7, 15, 1.30f);
        }
    }

    private void SpawnAux(int kind, Vector2 pos, Vector2 vel, float dmgMult, float extra = 0f, PantheonWeaponForm? formOvr = null)
    {
        if (Projectile.owner != Main.myPlayer)
            return;
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            pos, vel,
            ModContent.ProjectileType<PantheonElementalShard>(),
            Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult * PantheonArsenalCatalog.GlobalDamageBalanceScale)),
            5.5f,
            Projectile.owner,
            ai0: kind,
            ai1: (int)(formOvr ?? Form),
            ai2: extra
        );
    }

    private int CountEnemiesInTornado(Vector2 center, float radius)
    {
        float rSq = radius * radius;
        int cnt = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
                && Vector2.DistanceSquared(center, n.Center) <= rSq)
                cnt++;
        }
        return Math.Max(1, cnt);
    }

    private void BuildCrushingTempoQueue(Player owner)
    {
        _tempoQueueCount = 0;
        const float screenRadSq = 1280f * 1280f;
        int primaryBoss = -1;

        for (int i = 0; i < Main.maxNPCs && _tempoQueueCount < TempoMaxBlinks; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || !n.CanBeChasedBy(Projectile) || Vector2.DistanceSquared(owner.MountedCenter, n.Center) > screenRadSq)
                continue;
            if (n.boss && primaryBoss < 0)
                primaryBoss = i;
            _tempoNpcQueue[_tempoQueueCount++] = i;
        }

        // Если на экране всего 1 босс или мало целей — добиваем очередь до 6 молниеносных перекрёстных прорубаний по ним!
        if (_tempoQueueCount > 0 && _tempoQueueCount < 6)
        {
            int seedCount = _tempoQueueCount;
            while (_tempoQueueCount < 6)
            {
                int pick = primaryBoss >= 0 && (_tempoQueueCount % 2 == 0) ? primaryBoss : _tempoNpcQueue[_tempoQueueCount % seedCount];
                _tempoNpcQueue[_tempoQueueCount++] = pick;
            }
        }
    }

    private void ExecuteCrushingTempoStrike(Player owner, int npcIdx)
    {
        var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(PantheonWeaponForm.NebulaDualSwords);
        _tempoPrevPos = owner.MountedCenter;

        Vector2 strikeTarget = owner.MountedCenter + _aimDir * 240f;
        NPC? hitNpc = null;
        if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active && Main.npc[npcIdx].CanBeChasedBy(Projectile))
        {
            hitNpc = Main.npc[npcIdx];
            strikeTarget = hitNpc.Center;
        }

        // Смещаем игрока по диагонали сквозь цель (анти-клип SafeStepMove!)
        float crossAng = (_tempoStrikeIndex * 1.15f) + 0.45f;
        Vector2 arrive = strikeTarget + crossAng.ToRotationVector2() * 58f;
        MeleeMotionHelper.SafeStepMove(owner, arrive - owner.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        owner.velocity = Vector2.Zero;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        _tempoCurPos = owner.MountedCenter;

        // Наносим мощный крит-удар и всем врагам рядом с точкой прорубания!
        if (Projectile.owner == Main.myPlayer)
        {
            float stackBoost = 1f + Math.Clamp(TotalStacksAtCast * 0.025f, 0f, 0.45f);
            int blitzDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.85f * stackBoost * PantheonArsenalCatalog.GlobalDamageBalanceScale));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || !n.CanBeChasedBy(Projectile) || Vector2.DistanceSquared(strikeTarget, n.Center) > 195f * 195f)
                    continue;
                n.SimpleStrikeNPC(blitzDmg, owner.direction, crit: true, knockBack: 4f, damageType: DamageClass.Melee);
                pp.RegisterMasteryHit(PantheonWeaponForm.NebulaDualSwords, n, Projectile.damage);
            }
        }

        if (_tempoSlashCount < TempoMaxBlinks)
        {
            _tempoSlashCenters[_tempoSlashCount] = strikeTarget;
            _tempoSlashAngles[_tempoSlashCount] = crossAng;
            _tempoSlashAges[_tempoSlashCount] = 0;
            _tempoSlashCount++;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f + _tempoStrikeIndex * 0.08f, Volume = 0.94f }, strikeTarget);
            PantheonAfterglowSystem.EmitSlash(PantheonWeaponForm.NebulaDualSwords, strikeTarget, 230f, crossAng + 1.2f, 1, 3.8f, crossAng, 0.48f, 0.72f, 1.0f, 16);
            PantheonAfterglowSystem.EmitSlash(PantheonWeaponForm.NebulaDualSwords, strikeTarget, 230f, crossAng - 1.2f, -1, 3.8f, crossAng - 1.2f, 0.48f, 0.72f, 1.0f, 16);
            EffectDrawing.SpawnParallaxNeedleWave(strikeTarget, 18, 12f, 44f, prof.BrightColor, prof.CoreColor, 0.89f, 7, 15, 1.38f);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        int itemType = ModContent.ItemType<SovereignsPantheon>();
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != itemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<SovereignsPantheonPlayer>();
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _reachMult = pp.ReachMultiplier;
            _impactOrigin = owner.MountedCenter;

            switch (Route)
            {
                case PantheonComboRoute.SolarTornado:
                    _totalTicks = 56;
                    _finisherRadius = MathF.Min(860f, 520f * _reachMult);
                    Projectile.localNPCHitCooldown = 3; // Молниеносные тики Огненного Торнадо!
                    pp.KeepSwapProtection(contactImmuneTicks: 36, projDrTicks: 50, projDrRatio: 0.35f);
                    break;
                case PantheonComboRoute.CrushingTempo:
                    _totalTicks = 64;
                    _finisherRadius = 260f;
                    BuildCrushingTempoQueue(owner);
                    _tempoPrevPos = owner.MountedCenter;
                    _tempoCurPos = owner.MountedCenter;
                    pp.KeepSwapProtection(contactImmuneTicks: 76, fullImmuneTicks: 76); // ПОЛНАЯ НЕУЯЗВИМОСТЬ на всё комбо + выход!
                    break;
                case PantheonComboRoute.WorldBreakerQuake:
                    _totalTicks = 34;
                    _finisherRadius = 1650f; // ПОЧТИ ДВА ЭКРАНА AoE-ЗАЧИСТКИ!
                    owner.velocity = new Vector2(_facing * 3.5f, -7.5f);
                    pp.KeepSwapProtection(contactImmuneTicks: 24, projDrTicks: 24, projDrRatio: 0.50f);
                    break;
                case PantheonComboRoute.CelestialJudgment:
                    _totalTicks = 32;
                    _finisherRadius = 560f;
                    // Мгновенный отхил +40 HP при срабатывании Celestial Judgment!
                    owner.statLife = Math.Min(owner.statLifeMax2, owner.statLife + 40);
                    owner.HealEffect(40, broadcast: true);
                    pp.KeepSwapProtection(contactImmuneTicks: 20);
                    break;
                case PantheonComboRoute.TempestRailPierce:
                    _totalTicks = RailChargeTicks + 24; // 36t (0.6с заряд) + 24t выстрел!
                    _finisherRadius = 1720f;
                    pp.KeepSwapProtection(contactImmuneTicks: RailChargeTicks + 18, projDrTicks: RailChargeTicks + 18, projDrRatio: 0.45f);
                    break;
            }

            Projectile.timeLeft = _totalTicks + 2;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.10f, Volume = 1.0f }, owner.MountedCenter);
                if (Projectile.owner == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.34f, 0.86f, 0.15f, owner.HeldItem, 0.94f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, _aimDir, 9.5f, 12f, 15, 1800f));
                }
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);
        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // 1. SOLAR TORNADO — Сплит-ДПС по врагам в радиусе + столбы + полумесяцы!
        // =====================================================================
        if (Route == PantheonComboRoute.SolarTornado)
        {
            _tornadoEnemyCount = CountEnemiesInTornado(owner.MountedCenter, _finisherRadius);
            if (!_mainFired && _age == 4)
            {
                _mainFired = true;
                for (int k = 0; k < 4; k++)
                {
                    float a = (k / 4f) * MathHelper.TwoPi + 0.35f;
                    SpawnAux(PantheonElementalShard.KindSolarEruptionPillar, owner.MountedCenter + a.ToRotationVector2() * (_finisherRadius * 0.50f), Vector2.Zero, 1.25f, 0f, PantheonWeaponForm.SolarGreatsword);
                }
                for (int k = 0; k < 14; k++)
                    SpawnAux(PantheonElementalShard.KindHomingStarShard, owner.MountedCenter, ((k / 14f) * MathHelper.TwoPi).ToRotationVector2() * 19f, 0.55f, 0f, PantheonWeaponForm.SolarGreatsword);
            }
            if (pp.Mastery.StardustStacks > 0 && _age % 8 == 0)
            {
                int kKind = pp.Mastery.ScytheHomingUnlocked ? PantheonElementalShard.KindHomingMoonCrescent : PantheonElementalShard.KindStraightMoonCrescent;
                SpawnAux(kKind, owner.MountedCenter, _spinAngle.ToRotationVector2() * 19f, 0.36f, _facing, PantheonWeaponForm.StardustScythe);
            }
            if (_age % 6 == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f + t * 0.45f, Volume = 0.85f }, owner.MountedCenter);
        }
        // =====================================================================
        // 2. CRUSHING TEMPO — Полная неуязвимость + экранный блиц всех врагов + выход к курсору!
        // =====================================================================
        else if (Route == PantheonComboRoute.CrushingTempo)
        {
            pp.KeepSwapProtection(contactImmuneTicks: 14, fullImmuneTicks: 14);
            for (int i = 0; i < _tempoSlashCount; i++)
                _tempoSlashAges[i]++;

            if (_tempoStrikeIndex < _tempoQueueCount)
            {
                _tempoStepTimer++;
                if (_tempoStepTimer >= 6)
                {
                    _tempoStepTimer = 0;
                    ExecuteCrushingTempoStrike(owner, _tempoNpcQueue[_tempoStrikeIndex]);
                    _tempoStrikeIndex++;
                }
            }
            else if (!_tempoEscaped)
            {
                _tempoEscaped = true;
                // Безопасный выход из тупика — неуязвимый рывок к курсору (до 340px)!
                Vector2 escapeDir = Projectile.owner == Main.myPlayer
                    ? (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir)
                    : _aimDir;
                float escapeDist = Projectile.owner == Main.myPlayer
                    ? MathF.Min(340f, Vector2.Distance(Main.MouseWorld, owner.MountedCenter))
                    : 260f;
                MeleeMotionHelper.SafeStepMove(owner, escapeDir * MathF.Max(140f, escapeDist), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = escapeDir * 6.5f;
                owner.fallStart = (int)(owner.position.Y / 16f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.45f, Volume = 0.90f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 24, 12f, 44f, prof.BrightColor, prof.CoreColor, 0.89f, 7, 16, 1.40f);
                }
            }
            else if (_age >= _tempoQueueCount * 6 + 14)
            {
                Projectile.Kill();
                return;
            }
        }
        // =====================================================================
        // 3. WORLD-BREAKER QUAKE — Почти 2-экранный (~1650px!) AoE-шоквейв + 12 дисков!
        // =====================================================================
        else if (Route == PantheonComboRoute.WorldBreakerQuake)
        {
            if (!_mainFired && _age == 8)
            {
                _mainFired = true;
                _impactOrigin = owner.MountedCenter + new Vector2(_facing * 40f, 18f);
                owner.velocity = new Vector2(0f, -4.5f);
                for (int k = 0; k < 12; k++)
                    SpawnAux(PantheonElementalShard.KindLuminiteBounceDisc, _impactOrigin, ((k / 12f) * MathHelper.TwoPi).ToRotationVector2() * 21f, 4.28f, 0f, PantheonWeaponForm.LuminiteHammer);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, _impactOrigin);
                    SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.25f, Volume = 1.0f }, _impactOrigin);
                    EffectDrawing.SpawnParallaxNeedleWave(_impactOrigin, 54, 15f, 68f, prof.BrightColor, prof.CoreColor, 0.89f, 10, 24, 1.75f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_impactOrigin, Vector2.UnitY, 13.5f, 12f, 18, 2200f));
                }
            }
        }
        // =====================================================================
        // 4. CELESTIAL JUDGMENT — 18 самонаводящихся полумесяцев + 6 падающих кос!
        // =====================================================================
        else if (Route == PantheonComboRoute.CelestialJudgment)
        {
            if (!_mainFired && _age == 5)
            {
                _mainFired = true;
                for (int k = 0; k < 18; k++)
                    SpawnAux(PantheonElementalShard.KindHomingMoonCrescent, owner.MountedCenter, ((k / 18f) * MathHelper.TwoPi).ToRotationVector2() * 19f, 1.56f, k % 2 == 0 ? 1f : -1f, PantheonWeaponForm.StardustScythe);

                // Собираем живых врагов в радиусе 1200px и распределяем ВСЕ 6 падающих кос вокруг них (чтобы закручивались по орбитам с проблесками огня!)
                int[] validTargets = new int[6];
                int validCount = 0;
                for (int i = 0; i < Main.maxNPCs && validCount < 6; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || !n.CanBeChasedBy(Projectile) || Vector2.DistanceSquared(owner.MountedCenter, n.Center) > 1200f * 1200f) continue;
                    validTargets[validCount++] = i;
                }

                for (int k = 0; k < 6; k++)
                {
                    float angOff = (k / 6f) * MathHelper.TwoPi;
                    if (validCount > 0)
                    {
                        int tIdx = validTargets[k % validCount];
                        NPC targetNpc = Main.npc[tIdx];
                        Vector2 dropPos = targetNpc.Center + new Vector2(MathF.Cos(angOff) * 140f, -330f - (k % 3) * 45f);
                        SpawnAux(PantheonElementalShard.KindFallingStarScythe, dropPos, new Vector2(0f, 20f), 3.75f, tIdx + 1, PantheonWeaponForm.StardustScythe);
                    }
                    else
                    {
                        float spread = MathHelper.Lerp(-380f, 380f, k / 5f);
                        SpawnAux(PantheonElementalShard.KindFallingStarScythe, owner.MountedCenter + new Vector2(spread, -350f), new Vector2(0f, 20f), 3.75f, 0f, PantheonWeaponForm.StardustScythe);
                    }
                }
            }
        }
        // =====================================================================
        // 5. TEMPEST RAIL-PIERCE — 0.6с задержка заряда -> +500% огненно-вихревой рельс-выстрел + 6 наводящихся кос!
        // =====================================================================
        else if (Route == PantheonComboRoute.TempestRailPierce)
        {
            if (!_mainFired)
            {
                // Во время 0.6с (36 тиков) заряда копьё плавно доводится за курсором и стягивает энергию ветра + огня!
                if (Projectile.owner == Main.myPlayer)
                {
                    _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                }
                _impactOrigin = owner.MountedCenter + _aimDir * 24f;
                owner.velocity *= 0.92f;

                if (!Main.dedServ)
                {
                    if (_age == 1)
                        SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.30f, Volume = 0.85f }, _impactOrigin);
                    else if (_age == 20)
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.88f }, _impactOrigin);

                    if (_age % 2 == 0)
                    {
                        Vector2 tipW = owner.MountedCenter + _aimDir * 52f;
                        Vector2 off = Main.rand.NextVector2CircularEdge(96f, 96f);
                        ParticleSystem.Spawn(
                            _age % 4 == 0 ? EffectDrawing.PantheonSolarSparkParticle : EffectDrawing.PantheonVortexNeedleParticle,
                            tipW + off, -off * 0.14f, scaleMult: Main.rand.NextFloat(0.75f, 1.30f), lifetimeOverride: 13
                        );
                    }
                }

                if (_age >= RailChargeTicks)
                {
                    _mainFired = true;
                    _impactOrigin = owner.MountedCenter + _aimDir * 20f;
                    owner.velocity = -_aimDir * 15f;
                    owner.fallStart = (int)(owner.position.Y / 16f);

                    // 1. Сам огненно-вихревой прожектайл выстрела (вокруг него крутится двойная спираль огня!)
                    SpawnAux(PantheonElementalShard.KindTempestFireRailBolt, _impactOrigin, _aimDir * 46f, 3.20f, 0f, PantheonWeaponForm.VortexSpear);

                    // 2. Выброс 6 самонаводящихся вращающихся кос (Stardust)!
                    for (int k = 0; k < 6; k++)
                    {
                        float spread = MathHelper.Lerp(-0.92f, 0.92f, k / 5f);
                        Vector2 scVel = (_aimAngle + spread).ToRotationVector2() * Main.rand.NextFloat(16f, 22f);
                        SpawnAux(PantheonElementalShard.KindHomingSpinScythe, _impactOrigin, scVel, 0.90f, 0f, PantheonWeaponForm.StardustScythe);
                    }

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.05f, Volume = 1.0f }, _impactOrigin);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.96f }, _impactOrigin);
                        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.95f }, _impactOrigin);
                        PantheonAfterglowSystem.EmitCone(PantheonWeaponForm.VortexSpear, _impactOrigin, _aimAngle, 1720f, 0.16f, 0.80f, 20);
                        EffectDrawing.SpawnParallaxNeedleWave(_impactOrigin, 38, 14f, 60f, new Color(255, 148, 26), new Color(226, 254, 255), 0.89f, 9, 20, 1.62f, coneAngle: _aimAngle, coneSpread: 1.0f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_impactOrigin, -_aimDir, 12.5f, 12f, 16, 2000f));
                    }
                }
            }
        }

        _spinAngle = _aimAngle + _facing * MathHelper.TwoPi * (Route == PantheonComboRoute.SolarTornado ? 6.4f : 2.4f) * t;
        float poseAng = Route == PantheonComboRoute.TempestRailPierce ? _aimAngle : _spinAngle;
        float armRot = poseAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        bool flip = _facing < 0;
        if (prof.IsDualWield)
        {
            float offA = _aimAngle - (poseAng - _aimAngle);
            Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, offA - MathHelper.PiOver2);
            pp.ReportDualPose(hand, poseAng + (flip ? prof.TipAngle : -prof.TipAngle), flip, bHand, offA + (!flip ? prof.TipAngle : -prof.TipAngle), !flip, prof.Scale * 1.12f, 2.95f);
        }
        else
        {
            pp.ReportSinglePose(hand, poseAng + (flip ? prof.TipAngle : -prof.TipAngle), flip, prof.Scale * 1.12f, 2.95f);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(Form);
        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float fade = 1f - t * t;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = owner.MountedCenter;

        // 1. SOLAR TORNADO — 5 восходящих 3D-колец пламени + солнечная печать!
        if (Route == PantheonComboRoute.SolarTornado)
        {
            float opW = MathF.Max(0.34f, env);
            for (int rIdx = 0; rIdx < 5; rIdx++)
            {
                float frac = rIdx / 4f;
                float ringY = MathHelper.Lerp(34f, -175f, frac);
                float ringRad = _finisherRadius * MathHelper.Lerp(1.00f, 0.64f, frac * 0.78f);
                int dir = (rIdx % 2 == 0) ? _facing : -_facing;
                float tilt = (rIdx % 2 == 0 ? 0.14f : -0.24f) * _facing;
                float sy = MathHelper.Lerp(0.36f, 0.46f, frac);

                EffectDrawing.DrawCelestialArsenalTrail(
                    Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, center + new Vector2(0f, ringY),
                    ringRad, _spinAngle * (1.0f + rIdx * 0.24f) * dir + rIdx * 1.3f, dir,
                    6.05f, tilt, sy, opW * MathHelper.Lerp(0.84f, 0.60f, frac), 1.0f, Projectile.identity * 3.7f + rIdx * 8.1f
                );
            }
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                center + new Vector2(0f, 24f), _finisherRadius * 0.72f, time * 7.8f * _facing, 1.12f, 0f, 0f, prof.BrightColor * (0.64f * opW), additive: true
            );
            return false;
        }

        // 2. CRUSHING TEMPO — Экранные X-срезы и молниеносные линии телепорта между врагами!
        if (Route == PantheonComboRoute.CrushingTempo)
        {
            if (Vector2.DistanceSquared(_tempoPrevPos, _tempoCurPos) > 16f)
            {
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch, _tempoPrevPos - Main.screenPosition, _tempoCurPos - Main.screenPosition,
                    seed: MathF.Floor(time * 28f) * 4.7f + Projectile.identity,
                    thicknessPx: 3.2f, maxDisplacementPx: 22f, opacity: 0.90f,
                    darkShadowColor: prof.DarkColor, primaryGlowColor: prof.BrightColor, coreColor: prof.CoreColor, spawnBranches: false
                );
            }
            for (int i = 0; i < _tempoSlashCount; i++)
            {
                float sp = MathHelper.Clamp(_tempoSlashAges[i] / 20f, 0f, 1f);
                if (sp >= 1f) continue;
                float sf = 1f - sp * sp;
                EffectDrawing.DrawSharpCrossFlare(
                    _tempoSlashCenters[i] - Main.screenPosition, _tempoSlashAngles[i], sp,
                    maxLengthPx: 420f, maxThicknessPx: 22f,
                    darkColor: prof.DarkColor, glowColor: prof.BrightColor, coreColor: prof.CoreColor,
                    opacity: 0.90f * sf, crossRatio: 0.92f
                );
            }
            return false;
        }

        // 3. WORLD-BREAKER QUAKE — ПОЧТИ 2-ЭКРАННЫЙ (1650px!) ТРОЙНОЙ ШОКВЕЙВ + 12 РАДИАЛЬНЫХ ЛУЧЕЙ!
        if (Route == PantheonComboRoute.WorldBreakerQuake)
        {
            if (!_mainFired)
            {
                EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult), center, MathHelper.Lerp(140f, 45f, _age / 8f), time * 6f, 0.7f, 0f, 0f, prof.BrightColor * 0.75f, additive: true);
                return false;
            }
            float qp = MathHelper.Clamp((_age - 8) / (float)Math.Max(1, _totalTicks - 8), 0f, 1f);
            float qf = 1f - qp * qp;
            for (int w = 0; w < 3; w++)
            {
                float wp = MathHelper.Clamp(qp * 1.18f - w * 0.14f, 0f, 1f);
                if (wp <= 0.01f) continue;
                EffectDrawing.BurningShockwaveProfile quakeWave = EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
                {
                    CoreColor = prof.CoreColor,
                    MidColor = prof.BrightColor,
                    TrailColor = prof.DarkColor,
                    StartRadiusPx = 32f,
                    MaxRadiusPx = 1650f * (1.0f - w * 0.16f),
                    EdgeThicknessPx = 36f - w * 6f,
                    TrailLengthPx = 165f - w * 24f,
                    EdgeJaggednessPx = 28f,
                    NoiseFrequency = 9.0f,
                    TrailTurbulence = 0.74f,
                    FlowSpeed = 6.8f,
                    ExpandEasePower = 2.02f
                };
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _impactOrigin, wp, in quakeWave, opacity: 0.85f - w * 0.16f);
            }
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, _impactOrigin - Main.screenPosition, MathHelper.Lerp(260f, 1550f, qp), time * 2.4f, prof.DarkColor, prof.BrightColor, prof.CoreColor, 0.92f * qf, 1.72f, 0.14f);
            return false;
        }

        // 4. CELESTIAL JUDGMENT — Звёздная 3D-печать + круговая жатва
        if (Route == PantheonComboRoute.CelestialJudgment)
        {
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, PantheonWeaponForm.StardustScythe, center, _finisherRadius, _spinAngle, _facing, 5.95f, 0.18f * _facing, 0.48f, env * 0.82f, 1.0f, Projectile.identity * 4.3f);
            EffectDrawing.DrawCelestialArsenalTrail(Main.spriteBatch, PantheonWeaponForm.StardustScythe, center, _finisherRadius * 0.80f, -_spinAngle * 1.2f, -_facing, 5.75f, -0.45f * _facing, 0.56f, env * 0.70f, 1.0f, Projectile.identity * 9.7f);
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram), center, _finisherRadius * 0.62f, time * 4.2f, 0.85f, 0.30f, 0f, prof.BrightColor * (0.72f * fade), additive: true);
            return false;
        }

        // 5. TEMPEST RAIL-PIERCE — 0.6с заряд (телеграф + сходящиеся огненно-вихревые кольца) -> выстрел со спиралью огня!
        ref readonly PantheonFormProfile solarP = ref PantheonArsenalCatalog.Get(PantheonWeaponForm.SolarGreatsword);
        if (!_mainFired)
        {
            float c01 = MathHelper.Clamp(_age / (float)RailChargeTicks, 0f, 1f);
            Vector2 tipW = center + _aimDir * 44f;

            // Тонкая прицельная линия телеграфа на время 0.6с задержки
            Texture2D rib = EffectDrawing.SoftBeamRibbon;
            Main.spriteBatch.Draw(rib, tipW - Main.screenPosition, null, EffectDrawing.Emission(prof.BrightColor, 0.35f + 0.45f * c01),
                _aimAngle, new Vector2(0f, rib.Height * 0.5f), new Vector2(1250f / rib.Width, MathHelper.Lerp(8f, 2.2f, c01) / rib.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(rib, tipW - Main.screenPosition, null, EffectDrawing.Emission(solarP.BrightColor, 0.25f + 0.55f * c01),
                _aimAngle, new Vector2(0f, rib.Height * 0.5f), new Vector2(1250f / rib.Width, MathHelper.Lerp(3f, 1.2f, c01) / rib.Height), SpriteEffects.None, 0f);

            // Сходящиеся 3D-кольца ветра и солнечного огня к острию копья!
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation), tipW, MathHelper.Lerp(135f, 36f, c01), time * 9f, 0f, 1.15f, _aimAngle, prof.BrightColor * (0.65f + 0.35f * c01), additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.SoftShockwaveRing, tipW + _aimDir * 24f, MathHelper.Lerp(110f, 28f, c01), -time * 11f, 0f, 1.18f, _aimAngle, solarP.BrightColor * (0.55f + 0.42f * c01), additive: true);
            EffectDrawing.DrawSharpCrossFlare(tipW - Main.screenPosition, _aimAngle, 0.22f, MathHelper.Lerp(70f, 220f, c01), MathHelper.Lerp(6f, 18f, c01), solarP.DarkColor, solarP.BrightColor, prof.CoreColor, 0.50f + 0.48f * c01, 0.55f);
            return false;
        }

        float rp = MathHelper.Clamp((_age - RailChargeTicks) / (float)Math.Max(1, _totalTicks - RailChargeTicks), 0f, 1f);
        float rf = 1f - rp * rp;
        Vector2 perpR = new(-_aimDir.Y, _aimDir.X);

        // Главный 1720px вихревой рельс-луч + огненный внутренний поток!
        EffectDrawing.DrawCelestialArsenalCone(Main.spriteBatch, PantheonWeaponForm.VortexSpear, _impactOrigin, _aimAngle, 1720f, 0.16f, rp, 0.92f * MathF.Max(0.20f, rf), Projectile.identity * 5.7f);
        EffectDrawing.DrawCelestialArsenalCone(Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, _impactOrigin, _aimAngle, 1620f, 0.12f, rp, 0.72f * MathF.Max(0.16f, rf), Projectile.identity * 11.3f);

        // 5 вращающихся 3D-колец солнечного огня, нанизанных вдоль выстрела!
        for (int rIdx = 0; rIdx < 5; rIdx++)
        {
            Vector2 ringPos = _impactOrigin + _aimDir * (110f + rIdx * 240f + rp * 220f);
            int sDir = rIdx % 2 == 0 ? 1 : -1;
            EffectDrawing.DrawCelestialArsenalTrail(
                Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, ringPos, MathHelper.Lerp(78f, 145f, rp),
                time * 14f * sDir + rIdx * 1.3f, sDir, 5.7f, _aimAngle + MathHelper.PiOver2, 0.34f, 0.82f * rf, 1.0f, Projectile.identity * 4.9f + rIdx * 6.3f
            );
        }

        // Вихревая и огненная молнии по всей длине рельс-выстрела!
        EffectDrawing.DrawUltraHDLightning(Main.spriteBatch, _impactOrigin - Main.screenPosition, (_impactOrigin + _aimDir * 1650f) - Main.screenPosition, seed: MathF.Floor(time * 28f) * 6.1f + Projectile.identity, thicknessPx: 4.4f * rf, maxDisplacementPx: 26f, opacity: 0.94f * rf, darkShadowColor: prof.DarkColor, primaryGlowColor: prof.BrightColor, coreColor: prof.CoreColor, spawnBranches: true);
        EffectDrawing.DrawUltraHDLightning(Main.spriteBatch, (_impactOrigin + perpR * 18f) - Main.screenPosition, (_impactOrigin + _aimDir * 1620f - perpR * 18f) - Main.screenPosition, seed: MathF.Floor(time * 26f) * 9.3f + Projectile.identity, thicknessPx: 3.4f * rf, maxDisplacementPx: 32f, opacity: 0.88f * rf, darkShadowColor: solarP.DarkColor, primaryGlowColor: solarP.BrightColor, coreColor: solarP.CoreColor, spawnBranches: false);
        return false;
    }
}

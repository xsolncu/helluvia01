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
/// Задержанный Теневой Клон-Эхо Signus (спавнится от 4-го финишера ЛКМ и Shadow Blink-Cut):
/// Через 0.25с (15 тиков) дублирует разрез одати с призрачным активным шлейфом `SignusEclipseSlash` (65% урона + 25 маны)!
/// ai[0] = radiusPx, ai[1] = swingDir (+1/-1), ai[2] = restoreManaFlag (1 = +25 маны при попадании).
/// </summary>
public sealed class SignusShadowEchoSlash : ModProjectile
{
    public override string Texture => EclipseOfTheEnvoy.AssetPath;

    private const int DelayTicks = 15; // 0.25 сек задержки
    private const int SlashTicks = 12;

    private static readonly Color ObsidianVoid = new(8, 3, 16);
    private static readonly Color SignusCrimson = new(255, 34, 108);
    private static readonly Color SignusMagenta = new(255, 46, 188);
    private static readonly Color RoseCore = new(255, 232, 246);

    private float RadiusPx => Math.Clamp(Projectile.ai[0], 260f, 620f);
    private int SwingDir => Projectile.ai[1] >= 0f ? 1 : -1;
    private bool RestoreManaOnHit => Projectile.ai[2] > 0.5f;

    private int _age;
    private float _aimAng;
    private float _bladeAng;
    private float _sweptRad;
    private float _seed;
    private bool _manaRestored;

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
        Projectile.timeLeft = DelayTicks + SlashTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_age > DelayTicks && _age <= DelayTicks + SlashTicks) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age <= DelayTicks)
            return false;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= RadiusPx * RadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.65f;
        modifiers.ArmorPenetration += 62;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<EclipseOfTheEnvoy>());
        Player owner = Main.player[Projectile.owner];
        if (RestoreManaOnHit && !_manaRestored && owner.active && !owner.dead)
        {
            _manaRestored = true;
            int gain = Math.Min(25, Math.Max(0, owner.statManaMax2 - owner.statMana));
            if (gain > 0)
            {
                owner.statMana += gain;
                owner.ManaEffect(gain);
            }
        }
        if (!Main.dedServ)
            SignusAfterglowSystem.EmitHitImpact(target.Center, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX), 0.84f, isCrit: true);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && _sweptRad > 0.3f)
        {
            SignusAfterglowSystem.EmitSlash(
                Projectile.Center, RadiusPx, _bladeAng, SwingDir,
                Math.Clamp(_sweptRad * 0.94f, 0.50f, 5.6f), _aimAng, 0.44f,
                opacity: 0.66f, maxAge: 26, seedOverride: _seed
            );
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _aimAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            _bladeAng = _aimAng - 2.35f * SwingDir;
            _seed = Main.rand.NextFloat(0f, 100f);
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, (DelayTicks + SlashTicks) - _age + 1);

        if (_age == DelayTicks + 1)
        {
            Projectile.ResetLocalNPCHitImmunity();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.30f, Volume = 0.82f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 12f, 44f, SignusMagenta, RoseCore, 0.88f, 6, 16, 1.24f, coneAngle: _aimAng, coneSpread: 1.4f);
            }
        }

        if (_age > DelayTicks)
        {
            float t = MathHelper.Clamp((_age - DelayTicks) / (float)SlashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.8f);
            _sweptRad = 4.95f * ease;
            _bladeAng = (_aimAng - 2.35f * SwingDir) + SwingDir * _sweptRad;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // Силуэт теневого клона Signus с клинком
        float ghostA = _age <= DelayTicks
            ? MathHelper.Lerp(0.35f, 0.88f, _age / (float)DelayTicks)
            : MathHelper.Lerp(0.85f, 0.0f, (_age - DelayTicks) / (float)SlashTicks);

        EffectDrawing.DrawSignusShadowVeil(sb, Projectile.Center, 124f, time * 2.5f + _seed, 0.40f, 0.72f * ghostA, _seed);

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<EclipseOfTheEnvoy>()].Value;
        Texture2D glTex = EffectDrawing.Texture(EclipseOfTheEnvoy.GlowAssetPath).Value;
        float drawRot = EclipseOfTheEnvoy.ComputeOdachiDrawRot(_bladeAng, SwingDir < 0);
        Vector2 orig = new(EclipseOfTheEnvoy.OdachiGrip.X, SwingDir < 0 ? (tex.Height - EclipseOfTheEnvoy.OdachiGrip.Y) : EclipseOfTheEnvoy.OdachiGrip.Y);
        SpriteEffects fx = SwingDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        sb.Draw(tex, scr, null, new Color(22, 6, 38) * (0.48f * ghostA), drawRot, orig, 0.45f, fx, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(new Color(176, 68, 255), 1.35f * ghostA), drawRot, orig, 0.45f, fx, 0f);

        if (_age > DelayTicks && _sweptRad > 0.16f)
        {
            float t = MathHelper.Clamp((_age - DelayTicks) / (float)SlashTicks, 0f, 1f);
            float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.85f, t);
            EffectDrawing.DrawSignusEclipseSlash(
                sb, Projectile.Center, RadiusPx, _bladeAng, SwingDir,
                Math.Clamp(_sweptRad * 0.94f, 0.30f, 5.4f), _aimAng, 0.44f,
                env * 0.68f, 0.95f, 1.0f, _seed
            );
        }

        return false;
    }
}

/// <summary>
/// Навык 2 (`Signus Phantom Barrage` в базовом режиме): одна из 3 теневых копий Signus со **100% хомингом**!
/// Вылетает из эффекта игрока, стремительно доворачивает прямо в босса / ближайшего врага (никогда не промахивается!),
/// прорезает цель насквозь с активным шлейфом `SignusEclipseSlash` и теневым швом!
/// ai[0] = delayTicks (0, 6, 12), ai[1] = targetNpcIdx (-1 если нет).
/// </summary>
public sealed class SignusAssassinClone : ModProjectile
{
    public override string Texture => EclipseOfTheEnvoy.AssetPath;

    private const int MaxChaseTicks = 42;
    private const int TrailCap = 14;

    private static readonly Color ObsidianVoid = new(6, 2, 14);
    private static readonly Color SignusCrimson = new(214, 26, 82);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color RoseCore = new(246, 224, 255);

    private int DelayTicks => Math.Max(0, (int)Projectile.ai[0]);
    private int TargetNpcIdx => (int)Projectile.ai[1];

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private int _postHitTicks;
    private bool _launched;
    private bool _didSlashImpact;
    private Vector2 _dir = Vector2.UnitX;
    private float _aimAng;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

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
        Projectile.timeLeft = 72;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => _launched ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_launched)
            return false;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 135f * 135f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 70;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<EclipseOfTheEnvoy>());
        if (!_didSlashImpact)
        {
            _didSlashImpact = true;
            _postHitTicks = 7; // Короткий пролёт насквозь с огромным теневым разрезом!
            int sDir = _dir.X >= 0f ? 1 : -1;
            SignusAfterglowSystem.EmitShadowSeam(target.Center - _dir * 160f, target.Center + _dir * 260f, widthPx: 12f, maxAge: 24);
            SignusAfterglowSystem.EmitSlash(target.Center, 390f, _aimAng + sDir * 1.4f, sDir, 4.35f, _aimAng, 0.36f, 0.86f, 28, _seed);
            SignusAfterglowSystem.EmitUmbralWave(target.Center, _dir, 3.6f, 18f, 155f, isAmethyst: true, maxAge: 18);
        }
        if (!Main.dedServ)
            SignusAfterglowSystem.EmitHitImpact(target.Center, _dir, 0.96f, isCrit: true);
    }

    private NPC? ResolveLiveTarget()
    {
        if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[TargetNpcIdx];
            if (n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && n.CanBeChasedBy())
                return n;
        }
        return CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 2200f);
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            _aimAng = _dir.ToRotation();
            _seed = Main.rand.NextFloat(0f, 100f);
            Projectile.timeLeft = DelayTicks + MaxChaseTicks + 10;
        }

        _age++;

        if (!_launched && _age > DelayTicks)
        {
            _launched = true;
            SignusAfterglowSystem.EmitUmbralWave(Projectile.Center, _dir, -3.2f, 16f, 118f, isAmethyst: true, maxAge: 16);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.28f, Volume = 0.82f }, Projectile.Center);
        }

        if (_launched)
        {
            int flyAge = _age - DelayTicks;

            if (_didSlashImpact)
            {
                // Пролетаем красиво сквозь врага после удара и растворяемся
                Projectile.Center += _dir * 34f;
                _postHitTicks--;
                if (_postHitTicks <= 0)
                {
                    if (!Main.dedServ)
                        EffectDrawing.SpawnSignusBurst(Projectile.Center, 12, 4.5f, 16f);
                    Projectile.Kill();
                    return;
                }
            }
            else
            {
                // 100% ГАРАНТИРОВАННЫЙ ХОМИНГ прямо в цель (с быстрым и плавным доворотом!)
                NPC? tgt = ResolveLiveTarget();
                if (tgt != null)
                {
                    Vector2 toTgt = (tgt.Center - Projectile.Center).SafeNormalize(_dir);
                    float turnRate = flyAge < 6 ? 0.22f : 0.42f; // Первые 6t красивая дуга вылета, затем жёсткий 100% захват!
                    _dir = Vector2.Lerp(_dir, toTgt, turnRate).SafeNormalize(toTgt);
                    _aimAng = _dir.ToRotation();

                    float speed = MathHelper.Lerp(26f, 44f, Math.Clamp(flyAge / 10f, 0f, 1f));
                    float distToTgt = Vector2.Distance(Projectile.Center, tgt.Center);
                    if (distToTgt < speed)
                        Projectile.Center = tgt.Center; // Гарантированно не проскакиваем мимо цели!
                    else
                        Projectile.Center += _dir * speed;
                }
                else
                {
                    Projectile.Center += _dir * 34f;
                }

                if (flyAge >= MaxChaseTicks)
                {
                    Projectile.Kill();
                    return;
                }
            }

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (flyAge % 2 == 0 && !Main.dedServ)
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 6, 10f, 38f, PurpleBolt, RoseCore, 0.87f, 6, 14, 1.18f, coneAngle: (-_dir).ToRotation(), coneSpread: 1.4f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        if (!_launched)
        {
            float charge01 = Math.Clamp(_age / MathF.Max(1f, DelayTicks), 0f, 1f);
            EffectDrawing.DrawSignusShadowVeil(sb, Projectile.Center, MathHelper.Lerp(54f, 118f, charge01), time * 3.5f + _seed, 0.65f, 0.82f * charge01, _seed);
            return false;
        }

        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 46f, ObsidianVoid, PurpleBolt, SignusCrimson, 0.88f, 0.62f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 15f, PurpleBolt, RoseCore, RoseCore, 0.96f, 0.86f);
        }

        EffectDrawing.DrawSignusShadowVeil(sb, Projectile.Center, 120f, _aimAng + time * 4f, 0.72f, 0.88f, _seed);
        EffectDrawing.DrawSharpCrossFlare(Projectile.Center - Main.screenPosition, _aimAng, 0.16f, 185f, 12f, ObsidianVoid, PurpleBolt, RoseCore, 0.92f, 0.30f);
        return false;
    }
}

/// <summary>
/// ЛКМ Eclipse of the Envoy — 5-шаговое теневое флоу-комбо одати (v90_4 — ZERO нежелательных толчков игрока!):
/// 0: Obsidian Draw — стремительный восходящий выхват снизу вверх (445px);
/// 1: Umbral Corkscrew — обратный наклонный 290° перехват сверху вниз (485px);
/// 2: Umbral Scissor-Snap — резкий удар на месте: два встречных серпа-ножниц тени с фиолетовой молнией
///    схлопываются в фокусной точке на линии прицела (565px, 2 тика, 2-й крит + разлом X-шва, 0 сдвига игрока!);
/// 3: Crimson Cross-Reversal — мгновенный парный X-перехват (515px, 2 тика);
/// 4: Eclipse Horizon (Finisher) — 4t иай-натяжение -> широкий 400° наклонный разрез (575px, 2 тика + крит + теневой клон через 0.25с и +25 маны!).
/// </summary>
public sealed class EclipseOdachiComboHoldout : ModProjectile
{
    public override string Texture => EclipseOfTheEnvoy.AssetPath;

    private static readonly Color ObsidianVoid = new(6, 2, 14);
    private static readonly Color DarkViolet = new(82, 18, 148);
    private static readonly Color SignusCrimson = new(214, 26, 82);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color RoseCore = new(246, 224, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..4
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private bool IsScissorSnap => ComboStep == 2;
    private bool IsDualCross => ComboStep == 3;
    private bool IsFinale => ComboStep == 4;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _startAng2;
    private float _totalSpan;
    private float _bladeAng;
    private float _bladeAng2;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _planeRot2;
    private float _scaleY = 0.44f;
    private float _scaleY2 = 0.44f;
    private bool _secondTickReset;
    private bool _echoSpawned;
    private float _prevExitAng;
    private bool _hasPrevBlend;
    private float _lastVisAng;

    private float ReachPx => ComboStep switch
    {
        0 => 445f,
        1 => 485f,
        2 => 565f, // Umbral Scissor-Snap: длинные схлопывающиеся теневые ножницы без сдвига игрока!
        3 => 515f,
        _ => 575f
    };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsScissorSnap ? 145f : (IsFinale ? 18f : (ReachPx * 0.14f)));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1950;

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
        if (IsFinale && _age <= 4)
            return false;
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.92f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsScissorSnap)
        {
            // Проверяем и линию захвата теневых ножниц до 565px, и фокусную зону схлопывания!
            float c = 0f;
            Vector2 p0 = owner.MountedCenter - _aimDir * 16f;
            Vector2 p1 = owner.MountedCenter + _aimDir * ReachPx;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 155f, ref c))
                return true;
            Vector2 focus = owner.MountedCenter + _aimDir * 285f;
            Vector2 nearF = Vector2.Clamp(focus, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearF, focus) <= 280f * 280f;
        }

        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsDualCross || IsFinale)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.16f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.00f,
            1 => 1.12f,
            2 => _secondTickReset ? 0.92f : 0.72f, // Umbral Scissor-Snap: 2 быстрых тика (1.64x, 2-й гарантированный крит!)
            3 => 0.80f,
            _ => _secondTickReset ? 1.85f : 0.98f
        };
        modifiers.ArmorPenetration += IsScissorSnap ? 74 : (IsFinale ? 66 : 44);
        if ((IsScissorSnap && _secondTickReset) || (IsFinale && _secondTickReset))
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = ComboStep switch
        {
            0 => 0.56f,
            1 => 0.64f,
            2 => _secondTickReset ? 0.96f : 0.72f,
            3 => 0.76f,
            _ => _secondTickReset ? 1.08f : 0.80f
        };
        if (owner.active)
            owner.GetModPlayer<EclipseOfTheEnvoyPlayer>().TriggerBladeHitFlash(pwr);

        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            SignusAfterglowSystem.EmitHitImpact(target.Center, hitDir, pwr, hit.Crit || (IsScissorSnap && _secondTickReset) || (IsFinale && _secondTickReset));
            if (IsScissorSnap && _secondTickReset)
            {
                Vector2 perp = new Vector2(-_aimDir.Y, _aimDir.X);
                SignusAfterglowSystem.EmitShadowSeam(target.Center - (_aimDir + perp * 0.55f) * 95f, target.Center + (_aimDir + perp * 0.55f) * 145f, widthPx: 7.5f, maxAge: 20);
                SignusAfterglowSystem.EmitShadowSeam(target.Center - (_aimDir - perp * 0.55f) * 95f, target.Center + (_aimDir - perp * 0.55f) * 145f, widthPx: 7.5f, maxAge: 20);
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<EclipseOfTheEnvoyPlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active)
            return;

        Vector2 piv = GetPivot(owner);
        float maxArc = IsFinale ? 5.95f : (IsScissorSnap ? 3.85f : 4.75f);
        float handoffArc = Math.Clamp(_sweptRad * 0.94f, 0.50f, maxArc);
        float baseRad = IsScissorSnap ? (ReachPx * 0.74f) : ReachPx;

        SignusAfterglowSystem.EmitSlash(
            piv, baseRad, _bladeAng, _swingDir, handoffArc, _planeRot, _scaleY,
            opacity: 0.90f, maxAge: 30, seedOverride: Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        if (IsScissorSnap || IsDualCross)
        {
            SignusAfterglowSystem.EmitSlash(
                piv, baseRad * 0.94f, _bladeAng2, -_swingDir, Math.Clamp(handoffArc * 0.94f, 0.50f, maxArc),
                _planeRot2, _scaleY2, opacity: 0.86f, maxAge: 28, seedOverride: Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }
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

        var ep = owner.GetModPlayer<EclipseOfTheEnvoyPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (ep.LastComboExitTicks > 0)
            {
                _hasPrevBlend = true;
                _prevExitAng = ep.LastComboExitAngle;
            }

            switch (ComboStep)
            {
                case 0: // 1. Obsidian Draw — быстрый восходящий выхват снизу вверх!
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.34f * _facing;
                    _scaleY = 0.42f;
                    _startAng = _aimAngle + 2.05f * _facing;
                    _totalSpan = 4.25f;
                    break;
                case 1: // 2. Umbral Corkscrew — широкий 290° обратный перехват сверху вниз!
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.38f * _facing;
                    _scaleY = 0.52f;
                    _startAng = _aimAngle - 2.35f * _facing;
                    _totalSpan = 5.06f;
                    break;
                case 2: // 3. Umbral Scissor-Snap — вынесенные вперёд схлопывающиеся теневые ножницы (0 толчка игрока!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.24f * _facing;
                    _planeRot2 = _aimAngle - 0.24f * _facing;
                    _scaleY = 0.30f;
                    _scaleY2 = 0.30f;
                    _startAng = _aimAngle - 1.65f * _facing;
                    _startAng2 = _aimAngle + 1.65f * _facing;
                    _totalSpan = 3.55f;
                    break;
                case 3: // 4. Crimson Cross-Reversal — парный встречный X-разрез!
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.50f * _facing;
                    _planeRot2 = _aimAngle - 0.50f * _facing;
                    _scaleY = 0.44f;
                    _scaleY2 = 0.44f;
                    _startAng = _aimAngle - 2.15f * _facing;
                    _startAng2 = _aimAngle + 2.15f * _facing;
                    _totalSpan = 4.45f;
                    break;
                default: // 5. Eclipse Horizon Finisher — 4t иай-натяжение -> широкий 400° наклонный разрез!
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.14f * _facing;
                    _scaleY = 0.46f;
                    _startAng = _aimAngle - 2.65f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.12f;
                    break;
            }

            if (ComboStep >= 2)
                ep.ReportBladeRaysBoost(IsFinale ? 1.12f : 0.90f, DurationTicks);

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.22f, 1 => 0.14f, 2 => 0.38f, 3 => 0.28f, _ => -0.18f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.94f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 24f, IsScissorSnap ? 16 : (IsFinale ? 20 : 10), 12f, IsScissorSnap ? 48f : 40f, IsScissorSnap ? PurpleBolt : SignusCrimson, RoseCore, 0.88f, 6, 15, 1.24f, coneAngle: _aimAngle, coneSpread: IsScissorSnap ? 0.85f : 1.35f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Момент схлопывания ножниц (Step 2) / второго тика Cross и Finale!
        if (!_secondTickReset && ((IsScissorSnap && t >= 0.46f) || (IsDualCross && t >= 0.42f) || (IsFinale && t >= 0.54f)))
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();

            if (IsScissorSnap)
            {
                Vector2 focus = owner.MountedCenter + _aimDir * 310f;
                Vector2 perp = new Vector2(-_aimDir.Y, _aimDir.X);
                SignusAfterglowSystem.EmitShadowSeam(focus - (_aimDir * 0.7f + perp * 0.65f) * 145f, focus + (_aimDir * 0.7f + perp * 0.65f) * 195f, widthPx: 10.5f, maxAge: 22);
                SignusAfterglowSystem.EmitShadowSeam(focus - (_aimDir * 0.7f - perp * 0.65f) * 145f, focus + (_aimDir * 0.7f - perp * 0.65f) * 195f, widthPx: 10.5f, maxAge: 22);
                SignusAfterglowSystem.EmitUmbralWave(focus, _aimDir, 4.2f, 20f, 155f, isAmethyst: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.96f }, focus);
                    EffectDrawing.SpawnParallaxNeedleWave(focus, 18, 13f, 52f, PurpleBolt, RoseCore, 0.87f, 7, 17, 1.36f, coneAngle: _aimAngle, coneSpread: 1.05f);
                }
            }
            else if (IsFinale && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f, Volume = 0.98f }, owner.MountedCenter);
            }
        }

        if (IsFinale && !_echoSpawned && t >= 0.66f && Projectile.owner == Main.myPlayer)
        {
            _echoSpawned = true;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                GetPivot(owner),
                _aimDir,
                ModContent.ProjectileType<SignusShadowEchoSlash>(),
                Projectile.damage,
                Projectile.knockBack,
                Projectile.owner,
                ai0: ReachPx * 0.96f,
                ai1: -_swingDir,
                ai2: 1f
            );
        }

        float visAng;
        float extPx;
        if (IsFinale && _age <= 4)
        {
            float pullT = _age / 4f;
            visAng = _startAng - _swingDir * (0.28f * pullT);
            _bladeAng = visAng;
            _sweptRad = 0f;
            _lastVisAng = visAng;
            extPx = -6f * pullT;
        }
        else
        {
            float activeT = IsFinale ? MathHelper.Clamp((_age - 4) / (float)Math.Max(1, DurationTicks - 4), 0f, 1f) : t;
            float ease = SmoothCircularEase(activeT);
            _sweptRad = _totalSpan * ease;
            _bladeAng = _startAng + _swingDir * _sweptRad;
            _bladeAng2 = _startAng2 - _swingDir * _sweptRad;

            float rawVis = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
            visAng = rawVis;
            if (_hasPrevBlend && _age <= 3)
            {
                float b01 = _age / 3f;
                float diff = MathHelper.WrapAngle(rawVis - _prevExitAng);
                visAng = _prevExitAng + diff * (b01 * b01 * (3f - 2f * b01));
            }
            _lastVisAng = visAng;
            extPx = MathF.Sin(activeT * MathHelper.Pi) * (IsScissorSnap ? 14f : 10f);
        }

        float arm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        bool flip = _facing < 0;
        float sc = IsFinale ? 0.50f : (ComboStep >= 2 ? 0.47f : 0.45f);
        ep.ReportActivePose(arm, visAng, flip, scale: sc, extendPx: extPx);

        if (_age % 2 == 0)
        {
            ep.GetCurrentOdachiPose(out Vector2 hW, out float dR, out bool fl, out float dS);
            ep.RecordOdachiAfterimage(hW, dR, fl, dS, ComboStep >= 2 ? 11 : 8);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        if (IsFinale && _age <= 4)
        {
            Vector2 starScr = owner.GetModPlayer<EclipseOfTheEnvoyPlayer>().GetStarCoreWorld() - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(starScr, _aimAngle, 0.18f, 165f * (_age / 4f), 11f, ObsidianVoid, PurpleBolt, RoseCore, 0.95f, 0.55f);
            return false;
        }

        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);
        float sweptVis = Math.Clamp((_sweptRad - 0.14f) / 0.45f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float maxArc = IsFinale ? 5.95f : (IsScissorSnap ? 3.85f : 4.75f);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.30f, maxArc);
        float drawRad = IsScissorSnap ? (ReachPx * 0.74f) : ReachPx;

        EffectDrawing.DrawSignusEclipseSlash(
            sb, pivot, drawRad, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f,
            IsFinale ? 1.0f : 0.88f, 0.0f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        if (IsScissorSnap || IsDualCross)
        {
            EffectDrawing.DrawSignusEclipseSlash(
                sb, pivot, drawRad * 0.94f, _bladeAng2, -_swingDir,
                Math.Clamp(dynArc * 0.94f, 0.30f, maxArc), _planeRot2, _scaleY2,
                env * sweptVis * 0.92f, 0.96f, IsScissorSnap ? 0.45f : 0.25f, Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (drawRad * 0.93f), MathF.Sin(la) * (drawRad * 0.93f) * _scaleY).RotatedBy(_planeRot);

        if (IsScissorSnap)
        {
            // Фиолетовая молния дугой перескакивает между ОБОИМИ лезвиями схлопывающихся ножниц!
            float la2 = _bladeAng2 - _planeRot2;
            Vector2 tip2 = pivot + new Vector2(MathF.Cos(la2) * (drawRad * 0.88f), MathF.Sin(la2) * (drawRad * 0.88f) * _scaleY2).RotatedBy(_planeRot2);
            EffectDrawing.DrawUltraHDLightning(
                sb, tip - Main.screenPosition, tip2 - Main.screenPosition,
                seed: MathF.Floor(time * 28f) * 6.1f + Projectile.identity,
                thicknessPx: 2.8f * env * sweptVis, maxDisplacementPx: 20f,
                opacity: 0.92f * env * sweptVis, darkShadowColor: ObsidianVoid,
                primaryGlowColor: PurpleBolt, coreColor: RoseCore, spawnBranches: true
            );
            EffectDrawing.DrawSharpCrossFlare(tip2 - Main.screenPosition, _bladeAng2, 0.18f, 175f * env * sweptVis, 11f, ObsidianVoid, SignusCrimson, RoseCore, 0.88f * env * sweptVis, 0.50f);
        }
        else
        {
            float laBack = (_bladeAng - _swingDir * MathF.Min(0.55f, _sweptRad * 0.4f)) - _planeRot;
            Vector2 rimBack = pivot + new Vector2(MathF.Cos(laBack) * (drawRad * 0.92f), MathF.Sin(laBack) * (drawRad * 0.92f) * _scaleY).RotatedBy(_planeRot);
            EffectDrawing.DrawUltraHDLightning(
                sb, rimBack - Main.screenPosition, tip - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.3f + Projectile.identity,
                thicknessPx: 2.2f * env * sweptVis, maxDisplacementPx: 14f,
                opacity: 0.86f * env * sweptVis, darkShadowColor: ObsidianVoid,
                primaryGlowColor: PurpleBolt, coreColor: RoseCore, spawnBranches: false
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsFinale ? 265f : 195f) * env * sweptVis, IsFinale ? 15f : 12f,
            ObsidianVoid, PurpleBolt, RoseCore, 0.92f * env * sweptVis, 0.58f
        );

        return false;
    }
}

/// <summary>
/// Исполняет рывок-разрез `Shadow Blink-Cut` (Навык 1 Eclipse of the Envoy · v90_3):
/// - Если `ai[2] >= 0` (нажат возле фонаря в Domain или Eclipse+Domain):
///   * Делает рывок ПРЯМО В ФОНАРЬ, **РАЗБИВАЯ ЕГО** взрывом 460px + обновлением баффа!
///   * Игрок **ПОЛНОСТЬЮ НЕУЯЗВИМ** во время всего полёта (КД 12с)!
/// - Если `ai[2] < 0` (нажат НЕ в фонарь):
///   * Обычный анти-клип рывок-разрез + эхо-клон (КД 7с), игрок **УЯЗВИМ** во время полёта!
/// </summary>
public sealed class EclipseSkillHoldout : ModProjectile
{
    public override string Texture => EclipseOfTheEnvoy.AssetPath;

    public const int ModeShadowBlinkCut = 0;

    private static readonly Color ObsidianVoid = new(6, 2, 14);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color RoseCore = new(246, 224, 255);

    private int ItemType => (int)Projectile.ai[1];
    private int TargetLanternIdx => (int)Projectile.ai[2];
    private bool IsLanternShatterDash => TargetLanternIdx >= 0;

    private int _age;
    private const int TotalTicks = 15;
    private const int DashEndTick = 12;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _dashMoveDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2[]? _weavePath;
    private bool _shattered;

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
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    private static float EaseInDash(float t) => MathF.Pow(Math.Clamp(t, 0f, 1f), 1.92f);

    public override bool? CanDamage() => (_age >= 1 && _age <= 13) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float c = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _startWorld, owner.MountedCenter + _dashMoveDir * 80f, IsLanternShatterDash ? 210f : 175f, ref c))
            return true;
        float rad = IsLanternShatterDash ? 440f : 320f;
        Vector2 nearB = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearB, owner.MountedCenter) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsLanternShatterDash ? 4.45f : 3.85f;
        modifiers.ArmorPenetration += 84;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<EclipseOfTheEnvoyPlayer>().TriggerBladeHitFlash(1.15f);

        if (!Main.dedServ)
            SignusAfterglowSystem.EmitShadowSeverBlowout(_startWorld, target.Center, _dashMoveDir.SafeNormalize(_aimDir), 1.15f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var ep = owner.GetModPlayer<EclipseOfTheEnvoyPlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);

            Vector2 rawEnd;
            if (IsLanternShatterDash && SignusNocturneDomainSystem.TryFindLanternNear(Main.MouseWorld, out _, out Vector2 lanPos, maxCursorDistPx: 320f))
            {
                rawEnd = lanPos;
            }
            else if (IsLanternShatterDash)
            {
                rawEnd = _startWorld + _aimDir * 420f;
            }
            else
            {
                NPC? closeTgt = CombatTargetingHelper.FindBossOrHighestHpTarget(_startWorld, 620f);
                rawEnd = closeTgt != null
                    ? (closeTgt.Center + (closeTgt.Center - _startWorld).SafeNormalize(_aimDir) * 145f)
                    : (_startWorld + _aimDir * 520f);
            }

            _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, rawEnd)
                ? rawEnd
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, rawEnd);
            _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
            _dashMoveDir = _aimDir;
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 10, 56f);

            // НЕУЯЗВИМОСТЬ выдаётся СТРОГО ТОЛЬКО при рывке в фонарь (в противном случае игрок уязвим!)
            if (IsLanternShatterDash)
                ep.KeepCombatProtection(fullImmuneTicks: DashEndTick + 4, contactImmuneTicks: DashEndTick + 4);

            SignusAfterglowSystem.EmitUmbralWave(_startWorld, _aimDir, -4.2f, 22f, 165f, isAmethyst: IsLanternShatterDash, maxAge: 20);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.98f }, _startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 22, 14f, 54f, PurpleBolt, RoseCore, 0.87f, 7, 18, 1.40f, coneAngle: (-_aimDir).ToRotation(), coneSpread: 1.35f);
            }
            Projectile.timeLeft = TotalTicks + 4;
        }

        _age++;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        ep.KeepShadowAfterimages(8);

        if (_age <= DashEndTick)
        {
            if (IsLanternShatterDash)
                ep.KeepCombatProtection(fullImmuneTicks: 3, contactImmuneTicks: 3);

            bool isEnd = _age == DashEndTick;
            float u = isEnd ? 1f : EaseInDash(MathHelper.Clamp(_age / (float)DashEndTick, 0f, 1f));
            Vector2 want = isEnd ? _endWorld : ProjectileWeavePathfinder.SamplePath(_weavePath!, u);
            Vector2 delta = want - owner.MountedCenter;
            if (delta.LengthSquared() > 1f)
                _dashMoveDir = Vector2.Normalize(delta);

            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            ep.KeepShadowDashForm(_dashMoveDir, 3);

            if (!isEnd && _age % 2 == 0 && !Main.dedServ)
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 9, 12f, 46f, PurpleBolt, RoseCore, 0.87f, 6, 15, 1.30f, coneAngle: (-_dashMoveDir).ToRotation(), coneSpread: 1.5f);

            if (isEnd)
            {
                Vector2 mid = (_startWorld + owner.MountedCenter) * 0.5f;
                SignusAfterglowSystem.EmitShadowSeam(_startWorld, owner.MountedCenter, IsLanternShatterDash ? 18f : 14f, 26);

                if (IsLanternShatterDash && !_shattered)
                {
                    _shattered = true;
                    Vector2 shatterPos = SignusNocturneDomainSystem.ShatterArenaLantern(TargetLanternIdx);
                    ep.RefreshLanternBuffFromShatter();
                    Projectile.ResetLocalNPCHitImmunity();

                    SignusAfterglowSystem.EmitSlash(shatterPos, 490f, _aimAngle + _facing * 1.4f, _facing, 5.25f, _aimAngle + 0.20f * _facing, 0.42f, 0.98f, 34);
                    SignusAfterglowSystem.EmitSlash(shatterPos, 465f, _aimAngle - _facing * 1.4f, -_facing, 5.05f, _aimAngle - 0.20f * _facing, 0.44f, 0.94f, 34);
                    if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, new Color(238, 214, 255), "✦ LANTERN SHATTERED! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, shatterPos, -0.32f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(shatterPos, _dashMoveDir, 9.5f, 12f, 11, 1750f));
                    }
                }
                else
                {
                    SignusAfterglowSystem.EmitSlash(mid, 450f, _aimAngle + _facing * 1.4f, _facing, 4.35f, _aimAngle, 0.36f, 0.96f, 32);
                    SignusAfterglowSystem.EmitUmbralWave(owner.MountedCenter, _dashMoveDir, 3.8f, 22f, 180f, isAmethyst: false, maxAge: 20);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.22f, Volume = 0.94f }, owner.MountedCenter);
                }

                if (Projectile.owner == Main.myPlayer)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(), mid, _dashMoveDir,
                        ModContent.ProjectileType<SignusShadowEchoSlash>(),
                        Projectile.damage, Projectile.knockBack, Projectile.owner,
                        ai0: 450f, ai1: -_facing, ai2: 0f
                    );
                }
            }
        }
        else
        {
            owner.velocity = Vector2.Zero;
        }

        Vector2 curDir = _dashMoveDir.SafeNormalize(_aimDir);
        float cAng = curDir.ToRotation();
        _facing = curDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);
        float arm = cAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        ep.ReportActivePose(arm, cAng, _facing < 0, scale: 0.48f);
        Projectile.Center = owner.MountedCenter;

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

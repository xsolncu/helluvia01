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
/// Интерактивное облако Штормового Тумана (`StormMistCloud.fx`), появляющееся в случайном БЕЗОПАСНОМ месте экрана,
/// если Astral Voltbreaker в руках >10с: внутри периодически сверкает и подсвечивает туман белая молния!
/// ЛКМ по облаку запускает неуязвимый молниевый рывок сквозь всех врагов на пути!
/// </summary>
public sealed class StormMistCloudProjectile : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color AbyssNavy = new(4, 7, 26);
    private static readonly Color ElectricCyan = new(62, 186, 255);
    private static readonly Color WhiteBolt = new(226, 244, 255);

    private int _age;
    private int _nextFlashTick = 26;
    private float _flashStrength;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1150;

    public override void SetDefaults()
    {
        Projectile.width = 110;
        Projectile.height = 110;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 11 * 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.HeldItem.type != ModContent.ItemType<AstralVoltbreaker>())
        {
            Projectile.Kill();
            return;
        }

        _age++;
        _flashStrength *= 0.86f;

        // Периодические резкие проскоки белой молнии внутри тумана с подсвечиванием облака!
        if (_age == 1 && !Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 12, 8f, 28f, ElectricCyan, WhiteBolt, 0.89f, 7, 15, 1.10f);
            StormAfterglowSystem.EmitDashShockwave(Projectile.Center, Vector2.UnitY, driftSpeed: 0f, startRad: 18f, endRad: 96f, isHeavy: false, maxAge: 16);
        }

        if (_age >= _nextFlashTick)
        {
            _flashStrength = 1.0f;
            _nextFlashTick = _age + Main.rand.Next(30, 62);
            if (!Main.dedServ)
            {
                EffectDrawing.SpawnStormBurst(Projectile.Center, 8, 3.5f, 11.5f);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 7, 8f, 26f, ElectricCyan, WhiteBolt, 0.88f, 6, 14, 1.06f);
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.35f, 0.78f, 1.15f) * (0.45f + 0.75f * _flashStrength));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        bool hovered = Projectile.owner == Main.myPlayer
            && Vector2.DistanceSquared(Main.MouseWorld, Projectile.Center) <= 152f * 152f;

        float fade = Math.Clamp(_age / 14f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
        float diam = hovered ? 198f : 172f;

        EffectDrawing.DrawStormMistCloud(
            Main.spriteBatch,
            Projectile.Center,
            diam,
            rotation: Main.GlobalTimeWrappedHourly * 0.35f + Projectile.identity,
            flash01: Math.Clamp(_flashStrength + (hovered ? 0.35f : 0f), 0f, 1f),
            hover01: hovered ? 1.0f : 0.0f,
            opacity: 0.94f * fade,
            seed: Projectile.identity * 5.7f
        );

        // Внутренняя белая молния, проносящаяся по туману при вспышке!
        if (_flashStrength > 0.20f)
        {
            float ang = Projectile.identity * 1.9f + MathF.Floor(Main.GlobalTimeWrappedHourly * 6f);
            Vector2 d = ang.ToRotationVector2() * 68f;
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                (Projectile.Center - d) - Main.screenPosition,
                (Projectile.Center + d) - Main.screenPosition,
                seed: MathF.Floor(Main.GlobalTimeWrappedHourly * 22f) * 6.1f + Projectile.identity,
                thicknessPx: 2.6f * _flashStrength, maxDisplacementPx: 18f, opacity: 0.92f * _flashStrength * fade,
                darkShadowColor: AbyssNavy, primaryGlowColor: ElectricCyan, coreColor: WhiteBolt, spawnBranches: true
            );
        }

        if (hovered)
        {
            bool enemyNear = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 200f) != null;
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string tag = enemyNear ? "⚡ [LMB VOLT PIERCE!] ⚡" : "[LMB STORM DASH]";
            Vector2 orig = font.MeasureString(tag) * 0.5f;
            Vector2 pos = Projectile.Center + new Vector2(0f, -72f) - Main.screenPosition;
            Main.spriteBatch.DrawString(font, tag, pos + new Vector2(1.2f, 1.2f), Color.Black * fade, 0f, orig, 0.58f, SpriteEffects.None, 0f);
            Main.spriteBatch.DrawString(font, tag, pos, (enemyNear ? ElectricCyan : WhiteBolt) * fade, 0f, orig, 0.58f, SpriteEffects.None, 0f);
        }

        return false;
    }
}

/// <summary>
/// Skill 4 (`Astral Anchor`, КД 20с, 200 маны):
/// быстрый бросок кинжала со средним хомингом (приоритет босс / наибольшее ХП).
/// При попадании втыкается во врага — нажатие ЛКМ телепортирует игрока в кинжал с электровзрывом + Arc-Weave >=500px!
/// ai[0] = 0 (полёт) / 1 (воткнут во врага), ai[1] = targetNpcIndex.
/// </summary>
public sealed class AstralThrownAnchorDagger : ModProjectile
{
    public override string Texture => AstralVoltbreaker.AssetPath;

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private Vector2 _embedOffset;

    private static readonly Color AbyssNavy = new(4, 7, 26);
    private static readonly Color ElectricCyan = new(62, 186, 255);
    private static readonly Color WhiteBolt = new(226, 244, 255);

    private bool IsEmbedded => Projectile.ai[0] > 0.5f;
    private int EmbeddedNpcIdx => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true; // Брошенный кинжал не пролетает сквозь стены, чтобы не втыкаться за блоками!
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1; // Быстрый полёт (~40 px/tick)!
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 30;
        Projectile.timeLeft = 180;
    }

    public override bool? CanDamage() => !IsEmbedded ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.45f;
        modifiers.ArmorPenetration += 44;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AstralVoltbreaker>());
        if (!IsEmbedded)
        {
            Projectile.ai[0] = 1f;
            Projectile.ai[1] = target.whoAmI;
            _embedOffset = (Projectile.Center - target.Center) * 0.45f;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.extraUpdates = 0;
            Projectile.timeLeft = 240; // 4с висит во враге, ожидая ЛКМ!

            Player owner = Main.player[Projectile.owner];
            if (owner.active)
                owner.GetModPlayer<AstralVoltbreakerPlayer>().RegisterEmbeddedAnchor(Projectile.whoAmI);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.30f, Volume = 0.94f }, target.Center);
                StormAfterglowSystem.EmitStormHitImpact(target.Center, Projectile.velocity, 0.78f, hit.Crit);
            }
        }
    }

    public override void AI()
    {
        _age++;

        if (IsEmbedded)
        {
            if (EmbeddedNpcIdx >= 0 && EmbeddedNpcIdx < Main.maxNPCs && Main.npc[EmbeddedNpcIdx].active && Main.npc[EmbeddedNpcIdx].life > 0)
            {
                Projectile.Center = Main.npc[EmbeddedNpcIdx].Center + _embedOffset;
            }
            else
            {
                Projectile.Kill();
                return;
            }
        }
        else
        {
            // Средний хоминг (уверенно доворачивает, но без 180°-телепортного поворота) с приоритетом босса!
            if (_age >= 6 && _age <= 130)
            {
                NPC? tgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 1650f);
                if (tgt != null)
                {
                    float spd = MathF.Max(19f, Projectile.velocity.Length());
                    float curA = Projectile.velocity.ToRotation();
                    float wantA = (tgt.Center - Projectile.Center).ToRotation();
                    float diff = MathHelper.WrapAngle(wantA - curA);
                    float nextA = curA + Math.Clamp(diff, -0.055f, 0.055f);
                    Projectile.velocity = nextA.ToRotationVector2() * MathHelper.Lerp(spd, 22f, 0.06f);
                }
            }

            if (Projectile.velocity.LengthSquared() > 0.25f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.35f, 0.80f, 1.15f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.VoltbreakerSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(16f, 16f),
                    Main.rand.NextVector2Circular(3.2f, 3.2f), 0.78f, 14
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (!IsEmbedded && _trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                22f, AbyssNavy, ElectricCyan, WhiteBolt, 0.82f, 0.65f
            );
        }

        if (IsEmbedded)
        {
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
            EffectDrawing.DrawStormMistCloud(Main.spriteBatch, Projectile.Center, 138f * pulse, Main.GlobalTimeWrappedHourly * 2f, flash01: 0.90f, hover01: 1.0f, opacity: 0.88f, seed: Projectile.identity * 4.7f);
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const string tag = "⚡ [LMB TELEPORT BLAST] ⚡";
            Vector2 orig = font.MeasureString(tag) * 0.5f;
            Vector2 pos = Projectile.Center + new Vector2(0f, -56f) - Main.screenPosition;
            Main.spriteBatch.DrawString(font, tag, pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.58f, SpriteEffects.None, 0f);
            Main.spriteBatch.DrawString(font, tag, pos, WhiteBolt, 0f, orig, 0.58f, SpriteEffects.None, 0f);
        }

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<AstralVoltbreaker>()].Value;
        Texture2D glTex = EffectDrawing.Texture(AstralVoltbreaker.GlowAssetPath).Value;
        Vector2 origD = tex.Size() * 0.5f;
        float drawRot = AstralVoltbreaker.ComputeDaggerDrawRot(Projectile.rotation, false);
        Main.spriteBatch.Draw(tex, Projectile.Center - Main.screenPosition, null, Color.White, drawRot, origD, 0.23f, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(glTex, Projectile.Center - Main.screenPosition, null, EffectDrawing.Emission(ElectricCyan, 2.6f), drawRot, origD, 0.23f, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// ЛКМ Astral Voltbreaker — быстрая 4-шаговая комбинация кинжала с молниевыми выпадами:
/// 0: Молниевый выпад-прокол вперёд (шаг 48px + режущий диагональный срез, 315px);
/// 1: Обратный восходящий грозовой разрез (345px);
/// 2: Тройной молниевый выпад-шторм (3 сверхбыстрых укола молнией, 3 тика урона!, 380px);
/// 3: Круговой грозовой финишер с выбросом белой молнии (435px)!
/// </summary>
public sealed class AstralVoltbreakerComboHoldout : ModProjectile
{
    public override string Texture => AstralVoltbreaker.AssetPath;

    private static readonly Color AbyssNavy = new(4, 7, 26);
    private static readonly Color ElectricCyan = new(62, 186, 255);
    private static readonly Color StormViolet = new(108, 42, 236);
    private static readonly Color WhiteBolt = new(226, 244, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..3
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private bool IsTripleFlurry => ComboStep == 2;
    private bool IsSpinFinale => ComboStep == 3;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.44f;
    private int _flurryBeat = -1;
    private float _flurryLungeAng;
    private float _prevExitVisAng;
    private bool _hasPrevExitBlend;
    private float _lastVisAng;

    private float ReachPx => ComboStep switch
    {
        0 => 320f,
        1 => 350f,
        2 => 385f,
        _ => 440f
    };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsSpinFinale ? 18f : (ReachPx * 0.16f));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 32;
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
        if (IsTripleFlurry)
        {
            Vector2 p0 = owner.MountedCenter - _aimDir * 14f;
            Vector2 p1 = owner.MountedCenter + _aimDir * ReachPx;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 118f, ref c);
        }

        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsSpinFinale)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.15f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.00f,
            1 => 1.12f,
            2 => 0.56f, // 3 быстрых молниевых укола -> ~1.68x суммарно!
            _ => 1.72f
        };
        modifiers.ArmorPenetration += IsSpinFinale ? 48 : 34;
        if (IsSpinFinale)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = ComboStep switch { 0 => 0.48f, 1 => 0.60f, 2 => 0.56f, _ => 0.92f };
        if (owner.active)
            owner.GetModPlayer<AstralVoltbreakerPlayer>().TriggerBladeHitFlash(pwr);
        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            if (IsTripleFlurry)
                StormAfterglowSystem.EmitThroughPierceBlowout(owner.MountedCenter, target.Center, _flurryLungeAng.ToRotationVector2(), power01: 0.72f);
            else
                StormAfterglowSystem.EmitStormHitImpact(target.Center, hitDir, pwr, hit.Crit || IsSpinFinale);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<AstralVoltbreakerPlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active || IsTripleFlurry)
            return;

        Vector2 piv = GetPivot(owner);
        float handoffArc = Math.Clamp(_sweptRad * 0.94f, 0.50f, IsSpinFinale ? 5.75f : 3.95f);
        StormAfterglowSystem.EmitSlash(
            piv, ReachPx, _bladeAng, _swingDir, handoffArc, _planeRot, _scaleY,
            opacity: 0.88f, surge: IsSpinFinale ? 1.0f : 0.88f, maxAge: 32,
            seedOverride: Projectile.identity * 4.3f + ComboStep * 7.1f
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var vp = owner.GetModPlayer<AstralVoltbreakerPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.34f * _facing; _scaleY = 0.44f;
                    _startAng = _aimAngle - 1.85f * _facing;
                    break;
                case 1:
                    _swingDir = -_facing; _planeRot = _aimAngle - 0.36f * _facing; _scaleY = 0.48f;
                    _startAng = _aimAngle + 1.90f * _facing;
                    break;
                case 2:
                    _swingDir = _facing; _planeRot = _aimAngle; _scaleY = 0.34f;
                    _startAng = _aimAngle;
                    break;
                default:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.14f * _facing; _scaleY = 0.56f;
                    _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f);
                    break;
            }

            if (vp.LastComboExitTicks > 0)
            {
                _hasPrevExitBlend = true;
                _prevExitVisAng = vp.LastComboExitAngle;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.22f, 1 => 0.30f, 2 => 0.42f, _ => -0.05f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.90f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 24f, IsSpinFinale ? 18 : 10, 11f, 38f, ElectricCyan, WhiteBolt, 0.88f, 6, 15, IsSpinFinale ? 1.32f : 1.12f, coneAngle: _aimAngle, coneSpread: 1.35f);
                EffectDrawing.SpawnStormBurst(owner.MountedCenter + _aimDir * 22f, IsSpinFinale ? 12 : 6, 4.5f, 15f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (IsTripleFlurry)
        {
            int beat = Math.Clamp((_age * 3) / DurationTicks, 0, 2);
            float beatT = ((_age * 3f) / DurationTicks) - beat;
            if (beat != _flurryBeat)
            {
                _flurryBeat = beat;
                _flurryLungeAng = _aimAngle + (beat - 1) * 0.20f;
                Projectile.ResetLocalNPCHitImmunity();
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.34f + beat * 0.09f, Volume = 0.88f }, owner.MountedCenter);
                    Vector2 lDir = _flurryLungeAng.ToRotationVector2();
                    StormAfterglowSystem.EmitLightningSeam(owner.MountedCenter + lDir * 16f, owner.MountedCenter + lDir * (ReachPx * 0.98f), 4.2f, 18);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + lDir * 24f, 10, 12f, 44f, ElectricCyan, WhiteBolt, 0.87f, 6, 14, 1.18f, coneAngle: _flurryLungeAng, coneSpread: 0.72f);
                    StormAfterglowSystem.EmitDashShockwave(owner.MountedCenter + lDir * 24f, lDir, driftSpeed: 2.0f, startRad: 12f, endRad: 66f, isHeavy: false, maxAge: 12);
                }
            }

            float stab = MathF.Sin(Math.Clamp(beatT, 0f, 1f) * MathHelper.Pi);
            float fArm = _flurryLungeAng - MathHelper.PiOver2;
            _lastVisAng = _flurryLungeAng;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
            bool flipF = _facing < 0;
            float extF = stab * 14f;
            vp.ReportActivePose(fArm, _flurryLungeAng, flipF, scale: 0.23f, glow: 2.85f, handExtendPx: extF);
            vp.ReportBladeMistStrength(0.92f);
            if (_age % 2 == 0)
            {
                vp.GetCurrentDaggerPose(out Vector2 hF, out float rF, out bool flF, out float scF);
                vp.RecordDaggerAfterimage(hF, rF, flF, scF, 9);
            }
            Projectile.Center = owner.MountedCenter;
            return;
        }

        float span = IsSpinFinale ? MathHelper.TwoPi * 0.97f : 3.85f;
        _sweptRad = span * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float rawVisAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float visAng = rawVisAng;
        if (_hasPrevExitBlend && _age <= 3)
        {
            float b01 = _age / 3f;
            float diff = MathHelper.WrapAngle(rawVisAng - _prevExitVisAng);
            visAng = _prevExitVisAng + diff * (b01 * b01 * (3f - 2f * b01));
        }
        _lastVisAng = visAng;

        float arm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.16f * _facing);
        bool flip = _facing < 0;
        float sc = IsSpinFinale ? 0.25f : 0.23f;
        vp.ReportActivePose(arm, visAng, flip, scale: sc, glow: IsSpinFinale ? 3.20f : 2.45f, handExtendPx: MathF.Sin(t * MathHelper.Pi) * 5f);
        vp.ReportBladeMistStrength(IsSpinFinale ? 1.05f : 0.82f);
        if (_age % 2 == 0)
        {
            vp.GetCurrentDaggerPose(out Vector2 hS, out float rS, out bool flS, out float scS);
            vp.RecordDaggerAfterimage(hS, rS, flS, scS, 9);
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

        if (IsTripleFlurry)
        {
            Vector2 lDir = _flurryLungeAng.ToRotationVector2();
            Vector2 start = owner.MountedCenter + lDir * 14f;
            Vector2 tipPt = start + lDir * (ReachPx * 0.94f);
            EffectDrawing.DrawSharpCrossFlare(tipPt - Main.screenPosition, _flurryLungeAng, 0.22f, 210f * env, 13f, AbyssNavy, ElectricCyan, WhiteBolt, 0.92f * env, 0.50f);
            return false;
        }

        float sweptVis = Math.Clamp((_sweptRad - 0.14f) / 0.45f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.30f, IsSpinFinale ? 5.75f : 3.95f);

        EffectDrawing.DrawStormLightningSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f,
            IsSpinFinale ? 1.0f : 0.88f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsSpinFinale ? 265f : 180f) * env * sweptVis, IsSpinFinale ? 16f : 11f,
            AbyssNavy, ComboStep % 2 == 1 ? StormViolet : ElectricCyan, WhiteBolt, 0.92f * env * sweptVis, 0.62f
        );
        return false;
    }
}

/// <summary>
/// Исполняет ВСЕ спец-рывки и навыки Astral Voltbreaker (v86 Through-Pierce Blowout & Order Fix!):
/// - ВСЕ минимальные дистанции отлёта от босса увеличены на +100px:
///   Volt Pierce / Mist Volt Pierce >= 500px, Astral Anchor >= 600px, Overcharge RMB >= 440px!
/// - СНАЧАЛА пронзание насквозь с мощными эффектами у игрока и сочнейшим `EmitThroughPierceBlowout` позади врага
///   (с чёткой фазой импакта 9–11 тиков, чтобы удар и разлёт молний были видны ДО отлёта!), и УЖЕ ПОТОМ безопасный телепорт!
/// - Новый режим `ModeMistVoltPierce`: при ЛКМ на Штормовой Туман с врагом в радиусе 200px делает пронзание на подобии Volt Pierce!
/// </summary>
public sealed class AstralVoltbreakerSkillHoldout : ModProjectile
{
    public override string Texture => AstralVoltbreaker.AssetPath;

    public const int ModeMistDash = 0;
    public const int ModeSkill1ArcWeave = 1;
    public const int ModeSkill2VoltPierce = 2;
    public const int ModeSkill3OvervoltDash = 3;
    public const int ModeSkill4AnchorDetonate = 4;
    public const int ModeMistVoltPierce = 5;
    public const int ModeOverchargeLmbCrossDash = 10;
    public const int ModeOverchargeRmbBlitz = 11;
    public const int ModeOverchargeShiftPierce = 12;

    private static readonly Color AbyssNavy = new(4, 7, 28);
    private static readonly Color ElectricCyan = new(62, 186, 255);
    private static readonly Color StormViolet = new(108, 42, 236);
    private static readonly Color WhiteBlue = new(176, 230, 255);
    private static readonly Color WhiteBolt = new(244, 251, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile AnchorElectroWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = WhiteBolt,
            MidColor = ElectricCyan,
            TrailColor = AbyssNavy,
            StartRadiusPx = 28f,
            MaxRadiusPx = 480f,
            EdgeThicknessPx = 34f,
            TrailLengthPx = 160f,
            EdgeJaggednessPx = 24f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.76f,
            FlowSpeed = 7.6f,
            ExpandEasePower = 2.00f
        };

    private int Mode => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int ExtraParam => (int)Projectile.ai[2];

    private bool IsPierceAndWarpMode => Mode is ModeSkill2VoltPierce or ModeMistVoltPierce or ModeOverchargeRmbBlitz;
    private int PierceStrikeEndTick => Mode == ModeOverchargeRmbBlitz ? 12 : 16;
    private int PierceWarpTick => Mode == ModeOverchargeRmbBlitz ? 21 : 27; // +9..11 тиков удержания импакта ДО телепорта!

    private int _age;
    private int _totalTicks = 20;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _dashMoveDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _bossCenter;
    private Vector2[]? _weavePath;
    private bool _exploded;
    private int _explodeAge = 99;
    private bool _didReturnWarp;
    private bool _didStopBurst;
    private bool _didPierceBlowout;
    private bool _enemyInStrikeRange;
    private float _slashAng;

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
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    private static float EaseInDash(float t) => MathF.Pow(Math.Clamp(t, 0f, 1f), 1.95f);

    private static bool HasEnemyWithinReach(Vector2 center, float reachPx)
    {
        float rSq = reachPx * reachPx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy())
                continue;
            Vector2 near = Vector2.Clamp(center, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, center) <= rSq)
                return true;
        }
        return false;
    }

    public override bool? CanDamage()
    {
        if (Mode == ModeSkill1ArcWeave)
            return false;

        // Для Volt Pierce / Mist Volt Pierce / Overcharge RMB Blitz урон наносится СТРОГО в момент пронзания (ДО телепорта!)
        if (IsPierceAndWarpMode)
            return (_age >= PierceStrikeEndTick - 4 && _age <= PierceStrikeEndTick + 2) ? null : false;

        return Mode switch
        {
            ModeMistDash => (_age >= 1 && _age <= _totalTicks) ? null : false,
            ModeSkill3OvervoltDash => (_age >= 1 && _age <= _totalTicks) ? null : false,
            ModeSkill4AnchorDetonate => (_age >= 1 && _age <= 12) ? null : false,
            ModeOverchargeLmbCrossDash => (_age >= 1 && _age <= Math.Max(6, _totalTicks - 2)) ? null : false,
            ModeOverchargeShiftPierce => (_age >= 1 && _age <= _totalTicks) ? null : false,
            _ => false
        };
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (Mode == ModeSkill4AnchorDetonate)
        {
            Vector2 nearB = Vector2.Clamp(_bossCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearB, _bossCenter) <= 460f * 460f;
        }

        if (Mode == ModeOverchargeLmbCrossDash)
        {
            Vector2 nearX = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearX, owner.MountedCenter) <= 520f * 520f;
        }

        if (IsPierceAndWarpMode)
        {
            // Проверяем саму линию пронзания сквозь цель + компактную зону в точке пробоя
            float cLine = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _bossCenter - _aimDir * 140f, _endWorld + _aimDir * 60f, 130f, ref cLine))
                return true;
            Vector2 nearP = Vector2.Clamp(_bossCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearP, _bossCenter) <= 190f * 190f;
        }

        if (Mode is ModeMistDash or ModeSkill3OvervoltDash or ModeOverchargeShiftPierce)
        {
            float c = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _startWorld, owner.MountedCenter, 138f, ref c))
                return true;
        }

        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        float rad = Mode == ModeOverchargeShiftPierce ? 360f : 240f;
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = Mode switch
        {
            ModeMistDash => 2.35f,
            ModeSkill2VoltPierce => 3.15f,
            ModeMistVoltPierce => 2.95f,
            ModeSkill3OvervoltDash => 2.45f,
            ModeSkill4AnchorDetonate => 4.35f,
            ModeOverchargeLmbCrossDash => 1.95f,
            ModeOverchargeRmbBlitz => 3.45f,
            ModeOverchargeShiftPierce => 2.95f,
            _ => 1.50f
        };
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += 56;
        if (Mode != ModeMistDash)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = Mode switch
        {
            ModeSkill4AnchorDetonate => 1.12f,
            ModeOverchargeRmbBlitz => 1.14f,
            ModeSkill2VoltPierce => 1.12f,
            ModeMistVoltPierce => 1.08f,
            ModeOverchargeShiftPierce => 1.10f,
            ModeOverchargeLmbCrossDash => 0.98f,
            ModeSkill3OvervoltDash => 0.94f,
            _ => 0.88f
        };
        if (owner.active)
            owner.GetModPlayer<AstralVoltbreakerPlayer>().TriggerBladeHitFlash(pwr);

        if (!Main.dedServ)
        {
            Vector2 pierceDir = _dashMoveDir.SafeNormalize((target.Center - _startWorld).SafeNormalize(_aimDir));
            // НА ВСЕХ ЭЛЕКТРИЧЕСКИХ ВЫПАДАХ И ПРОНЗАНИЯХ: сочнейший сквозной разлёт молний и партиклов позади врага!
            if (IsPierceAndWarpMode || Mode is ModeOverchargeShiftPierce or ModeSkill3OvervoltDash or ModeMistDash)
            {
                _didPierceBlowout = true;
                StormAfterglowSystem.EmitThroughPierceBlowout(_startWorld, target.Center, pierceDir, power01: pwr);
            }
            else
            {
                StormAfterglowSystem.EmitStormHitImpact(target.Center, pierceDir, pwr, hit.Crit || pwr >= 0.85f);
            }
        }
    }

    private void StepAlongWeave(Player owner, float linearT, bool isFinalStep)
    {
        if (_weavePath == null)
            return;

        float u = isFinalStep ? 1f : EaseInDash(linearT);
        Vector2 want = isFinalStep ? _endWorld : ProjectileWeavePathfinder.SamplePath(_weavePath, u);
        Vector2 delta = want - owner.MountedCenter;
        if (delta.LengthSquared() > 1f)
            _dashMoveDir = Vector2.Normalize(delta);

        ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);

        if (!isFinalStep && delta.LengthSquared() > 25f)
        {
            bool spawnWave = _age % 3 == 0;
            bool spawnBolts = _age % 2 == 0;
            StormAfterglowSystem.EmitDashMidPulse(owner.MountedCenter, _dashMoveDir, spawnWave, spawnBolts);
        }
    }

    private void TriggerHardStopArrival(Player owner, Vector2 stopDir, float burstPower = 1.0f, float slashReachIfEnemy = 0f)
    {
        owner.velocity = Vector2.Zero;
        owner.fallStart = (int)(owner.position.Y / 16f);
        if (_didStopBurst)
            return;
        _didStopBurst = true;

        Vector2 dir = stopDir.SafeNormalize(_aimDir);
        StormAfterglowSystem.EmitDashStopBurst(owner.MountedCenter, dir, burstPower);

        if (slashReachIfEnemy > 20f && HasEnemyWithinReach(owner.MountedCenter, slashReachIfEnemy) && !Main.dedServ)
        {
            float ang = dir.ToRotation();
            StormAfterglowSystem.EmitSlash(owner.MountedCenter, slashReachIfEnemy, ang + _facing * 1.35f, _facing, 3.95f, ang, 0.44f, 0.92f, 1.0f, 32);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.98f }, owner.MountedCenter);
        }

        if (!Main.dedServ && Projectile.owner == Main.myPlayer)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, dir, 5.8f * burstPower, 12f, 8, 1400f));
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var vp = owner.GetModPlayer<AstralVoltbreakerPlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashMoveDir = _aimDir;
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;

            NPC? prioBoss = CombatTargetingHelper.FindBossOrHighestHpTarget(_startWorld, 2000f);

            switch (Mode)
            {
                case ModeMistDash:
                    _totalTicks = 13;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, Projectile.Center)
                        ? Projectile.Center
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, Projectile.Center);
                    _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                    _dashMoveDir = _aimDir;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 68f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 4, contactImmuneTicks: _totalTicks + 4);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 0.92f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.98f }, _startWorld);
                    break;

                case ModeSkill1ArcWeave:
                    _totalTicks = 17;
                    _endWorld = ProjectileWeavePathfinder.FindReachableArcWeaveDestination(
                        owner, _startWorld, minDist: 600f, maxDist: 780f, preferredDir: _aimDir
                    );
                    _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                    _dashMoveDir = _aimDir;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 14, 92f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 6, contactImmuneTicks: _totalTicks + 6);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 1.0f);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.36f, Volume = 0.96f }, _startWorld);
                        if (Projectile.owner == Main.myPlayer)
                            CombatText.NewText(owner.Hitbox, ElectricCyan, "⚡ ARC-WEAVE ⚡", dramatic: false);
                    }
                    break;

                case ModeSkill2VoltPierce:
                case ModeMistVoltPierce:
                    // 16t пронзание НАСКВОЗЬ врага -> 11t фаза сочного импакта и разлёта молний -> телепорт >=500px от босса!
                    _totalTicks = 31;
                    NPC? pierceTgt = (Mode == ModeMistVoltPierce && ExtraParam >= 0 && ExtraParam < Main.maxNPCs && Main.npc[ExtraParam].active)
                        ? Main.npc[ExtraParam]
                        : prioBoss;
                    _bossCenter = pierceTgt != null ? pierceTgt.Center : (_startWorld + _aimDir * 440f);
                    Vector2 pierceAxis = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    // Пролетаем НАСКВОЗЬ врага (+78px за центр), но строго НЕ заходя в твёрдые тайлы/стены!
                    Vector2 wantPierceEnd = _bossCenter + pierceAxis * 78f;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, wantPierceEnd)
                        ? wantPierceEnd
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, wantPierceEnd);
                    _aimDir = pierceAxis;
                    _dashMoveDir = pierceAxis;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 14, 92f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 6, contactImmuneTicks: _totalTicks + 6);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 1.08f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.16f, Volume = 1.0f }, _startWorld);
                    break;

                case ModeSkill3OvervoltDash:
                    _totalTicks = 14;
                    Vector2 raw600 = _startWorld + _aimDir * 600f;
                    _endWorld = ProjectileWeavePathfinder.IsSegmentTileClear(_startWorld, raw600, owner.width, owner.height)
                        ? raw600
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, raw600);
                    _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                    _dashMoveDir = _aimDir;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 74f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 2, contactImmuneTicks: _totalTicks + 2);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 1.0f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.98f }, _startWorld);
                    break;

                case ModeSkill4AnchorDetonate:
                    // Отлёт от места взрыва босса увеличен на +100px: 500px -> 600px!
                    _totalTicks = 28;
                    _bossCenter = Projectile.Center;
                    int npcIdx = ExtraParam;
                    if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
                        _bossCenter = Main.npc[npcIdx].Center;

                    // Безопасный блинк к якорю: НИКОГДА не проходит сквозь стены/тайлы/барьеры!
                    ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _bossCenter, out Vector2 tpSpot);
                    _bossCenter = tpSpot;
                    StormAfterglowSystem.EmitLightningSeam(_startWorld, tpSpot, 5.4f, 30);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, (tpSpot - _startWorld).SafeNormalize(_aimDir), 0.90f);
                    _exploded = true;
                    _explodeAge = 0;

                    Vector2 awayDir = (tpSpot - _startWorld).SafeNormalize(new Vector2(-_facing, -0.35f));
                    _endWorld = ProjectileWeavePathfinder.FindReachableArcWeaveDestination(
                        owner, tpSpot, minDist: 600f, maxDist: 780f, preferredDir: -awayDir, avoidCenter: _bossCenter, minDistFromAvoid: 600f
                    );
                    _dashMoveDir = (_endWorld - tpSpot).SafeNormalize(-awayDir);
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, tpSpot, _endWorld, 14, 98f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 6, contactImmuneTicks: _totalTicks + 6);

                    StormAfterglowSystem.EmitDashStopBurst(tpSpot, (tpSpot - _startWorld).SafeNormalize(_aimDir), 1.15f);
                    if (HasEnemyWithinReach(tpSpot, 460f))
                        StormAfterglowSystem.EmitSlash(tpSpot, 440f, 0.2f, 1, 5.95f, 0.15f, 0.45f, 0.92f, 1.0f, 36);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.22f, Volume = 1.0f }, tpSpot);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.20f, Volume = 1.0f }, tpSpot);
                        if (Projectile.owner == Main.myPlayer)
                        {
                            CombatText.NewText(owner.Hitbox, WhiteBolt, "⚡ ASTRAL DETONATION! ⚡", dramatic: true);
                            WeaponScreenEffectSystem.TriggerFisheye(owner, tpSpot, -0.38f, 0.88f, 0.16f, owner.HeldItem, 0.96f);
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(tpSpot, Vector2.UnitY, 12.5f, 12f, 14, 1800f));
                        }
                    }
                    break;

                case ModeOverchargeLmbCrossDash:
                    _totalTicks = Math.Clamp(ExtraParam, 10, 22);
                    int invulnTicks = Math.Max(7, (int)MathF.Round(_totalTicks * 0.70f));
                    _endWorld = ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, _startWorld + _aimDir * 300f);
                    _aimDir = (_endWorld - _startWorld).SafeNormalize(_aimDir);
                    _dashMoveDir = _aimDir;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 10, 58f);
                    vp.KeepCombatProtection(fullImmuneTicks: invulnTicks, contactImmuneTicks: _totalTicks);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 0.95f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.96f }, _startWorld);
                    break;

                case ModeOverchargeRmbBlitz:
                    // 12t пронзание насквозь -> 9t импакт-пауза с разлётом молний -> телепорт >=440px от босса!
                    _totalTicks = 25;
                    _bossCenter = prioBoss != null ? prioBoss.Center : (_startWorld + _aimDir * 420f);
                    Vector2 blitzAxis = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    Vector2 wantBlitzEnd = _bossCenter + blitzAxis * 82f;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, wantBlitzEnd)
                        ? wantBlitzEnd
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, wantBlitzEnd);
                    _aimDir = blitzAxis;
                    _dashMoveDir = blitzAxis;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 76f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 6, contactImmuneTicks: _totalTicks + 6);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 1.08f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.10f, Volume = 1.0f }, _startWorld);
                    break;

                default: // ModeOverchargeShiftPierce
                    _totalTicks = 17;
                    _bossCenter = prioBoss != null ? prioBoss.Center : (_startWorld + _aimDir * 460f);
                    Vector2 dirToB = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    Vector2 wantShiftEnd = _bossCenter + dirToB * 105f;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, wantShiftEnd)
                        ? wantShiftEnd
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, wantShiftEnd);
                    _aimDir = dirToB;
                    _dashMoveDir = dirToB;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 68f);
                    vp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 4, contactImmuneTicks: _totalTicks + 4);
                    StormAfterglowSystem.EmitDashLaunchBurst(_startWorld, _aimDir, 1.05f);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.32f, Volume = 0.98f }, _startWorld);
                    break;
            }
            Projectile.timeLeft = _totalTicks + 4;
        }

        _age++;
        _explodeAge++;
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        vp.KeepStormAfterimages(8);

        if (Mode == ModeSkill4AnchorDetonate)
        {
            if (_age == 9)
                StormAfterglowSystem.EmitDashLaunchBurst(owner.MountedCenter, _dashMoveDir, 0.92f);

            if (_age > 8)
            {
                bool isEnd = _age >= _totalTicks;
                float u = MathHelper.Clamp((_age - 8) / (float)(_totalTicks - 8), 0f, 1f);
                StepAlongWeave(owner, u, isEnd);
                if (isEnd)
                    TriggerHardStopArrival(owner, _dashMoveDir, 0.96f, slashReachIfEnemy: 0f);
            }
            else
            {
                owner.velocity = Vector2.Zero;
            }
        }
        else if (IsPierceAndWarpMode)
        {
            // АКТ 1 (1..PierceStrikeEndTick): Стремительный Arc-Weave выпад НАСКВОЗЬ врага!
            if (_age <= PierceStrikeEndTick)
            {
                bool isStrikeFinal = _age == PierceStrikeEndTick;
                StepAlongWeave(owner, MathHelper.Clamp(_age / (float)PierceStrikeEndTick, 0f, 1f), isStrikeFinal);
                if (isStrikeFinal)
                {
                    // Мощнейшие эффекты У ИГРОКА в точке выхода пронзания + гарантированный сквозной выброс У ВРАГА!
                    float reach = Mode == ModeOverchargeRmbBlitz ? 430f : 390f;
                    TriggerHardStopArrival(owner, _dashMoveDir, 1.15f, slashReachIfEnemy: reach);

                    if (!_didPierceBlowout)
                    {
                        _didPierceBlowout = true;
                        StormAfterglowSystem.EmitThroughPierceBlowout(_startWorld, _bossCenter, _dashMoveDir, power01: Mode == ModeOverchargeRmbBlitz ? 1.16f : 1.12f);
                    }

                    if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _bossCenter, -0.30f, 0.86f, 0.14f, owner.HeldItem, 0.92f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_bossCenter, _dashMoveDir, 9.2f, 12f, 11, 1650f));
                    }
                }
            }
            // АКТ 2 (PierceStrikeEndTick+1 .. PierceWarpTick-1): Игрок держит позицию выхода, пока бушует пронзающий выброс молний!
            else if (_age < PierceWarpTick)
            {
                owner.velocity = Vector2.Zero;
                if (_age % 3 == 0 && !Main.dedServ)
                    StormAfterglowSystem.EmitDashScatterBolts(owner.MountedCenter, _dashMoveDir, count: 2, minLen: 95f, maxLen: 210f);
            }
            // АКТ 3 (PierceWarpTick): И ТОЛЬКО ПОСЛЕ ПОЛНОГО ПРОНЗАНИЯ — безопасный телепорт >=500px (или >=440px в Overcharge)!
            else if (!_didReturnWarp)
            {
                _didReturnWarp = true;
                Vector2 fromB = owner.MountedCenter;
                float safeMin = Mode == ModeOverchargeRmbBlitz ? 440f : 500f;
                Vector2 away = (_startWorld - fromB).SafeNormalize(new Vector2(-_facing, -0.35f));
                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner, fromB, minDist: safeMin, maxDist: safeMin + 180f, preferredDir: away, avoidCenter: _bossCenter, minDistFromAvoid: safeMin, requireClearPath: true
                );
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landedSpot);
                Vector2 warpDir = (landedSpot - fromB).SafeNormalize(away);
                StormAfterglowSystem.EmitDashLaunchBurst(fromB, warpDir, 0.82f);
                StormAfterglowSystem.EmitLightningSeam(fromB, landedSpot, 3.8f, 20);
                StormAfterglowSystem.EmitDashStopBurst(landedSpot, warpDir, 0.88f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.94f }, landedSpot);
            }
            else
            {
                owner.velocity = Vector2.Zero;
            }
        }
        else if (Mode == ModeOverchargeLmbCrossDash)
        {
            int dashEnd = Math.Max(5, (int)MathF.Round(_totalTicks * 0.68f));
            if (_age <= dashEnd)
            {
                bool isEnd = _age == dashEnd;
                StepAlongWeave(owner, MathHelper.Clamp(_age / (float)dashEnd, 0f, 1f), isEnd);
                if (_age == dashEnd / 2)
                    Projectile.ResetLocalNPCHitImmunity();
                if (isEnd)
                {
                    TriggerHardStopArrival(owner, _dashMoveDir, 1.05f, slashReachIfEnemy: 0f);
                    if (HasEnemyWithinReach(owner.MountedCenter, 540f) && !Main.dedServ)
                    {
                        StormAfterglowSystem.EmitSlash(owner.MountedCenter, 520f, _aimAngle + _facing * 1.4f, _facing, 4.1f, _aimAngle + 0.58f * _facing, 0.44f, 0.90f, 1.0f, 32);
                        StormAfterglowSystem.EmitSlash(owner.MountedCenter, 505f, _aimAngle - _facing * 1.4f, -_facing, 4.1f, _aimAngle - 0.58f * _facing, 0.44f, 0.88f, 1.0f, 32);
                    }
                }
            }
            else
            {
                owner.velocity = Vector2.Zero;
            }
        }
        else
        {
            bool isEnd = _age >= _totalTicks;
            StepAlongWeave(owner, MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f), isEnd);

            if (isEnd)
            {
                if (Mode == ModeSkill3OvervoltDash)
                    vp.ArmPostDashDamageSave(AstralVoltbreakerPlayer.PostDashSaveWindowTicks);

                float slashReach = Mode == ModeSkill1ArcWeave ? 0f : 360f;
                TriggerHardStopArrival(owner, _dashMoveDir, 1.0f, slashReachIfEnemy: slashReach);
                if (Mode == ModeOverchargeShiftPierce && !_didPierceBlowout && HasEnemyWithinReach(_bossCenter, 220f))
                {
                    _didPierceBlowout = true;
                    StormAfterglowSystem.EmitThroughPierceBlowout(_startWorld, _bossCenter, _dashMoveDir, power01: 1.08f);
                }
            }
        }

        float activeCheckRad = Mode switch
        {
            ModeSkill1ArcWeave => 0f,
            ModeOverchargeLmbCrossDash => 540f,
            ModeOverchargeRmbBlitz => 420f,
            ModeSkill2VoltPierce or ModeMistVoltPierce => 360f,
            ModeOverchargeShiftPierce => 380f,
            _ => 320f
        };
        _enemyInStrikeRange = activeCheckRad > 10f && HasEnemyWithinReach(owner.MountedCenter, activeCheckRad);

        Vector2 curDir = _dashMoveDir.SafeNormalize(_aimDir);
        _slashAng = curDir.ToRotation();
        _facing = curDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        // Форму иглы-молнии держим во время самого рывка (до фазы импакт-стойки и телепорта!)
        bool inInvulnDash = IsPierceAndWarpMode
            ? (_age <= PierceStrikeEndTick)
            : (Mode != ModeOverchargeLmbCrossDash || _age <= Math.Max(6, (int)MathF.Round(_totalTicks * 0.70f)));
        if (inInvulnDash && !_didReturnWarp)
            vp.KeepLightningForm(curDir, ticks: 3);

        float dArm = _slashAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dArm);
        bool flip = _facing < 0;
        vp.ReportActivePose(dArm, _slashAng, flip, scale: 0.24f, glow: 3.15f);
        vp.ReportBladeMistStrength(1.10f);
        if (!inInvulnDash && _age % 2 == 0)
        {
            vp.GetCurrentDaggerPose(out Vector2 hD, out float rD, out bool flD, out float scD);
            vp.RecordDaggerAfterimage(hD, rD, flD, scD, 10);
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
        Vector2 center = owner.MountedCenter;
        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);
        float time = Main.GlobalTimeWrappedHourly;

        if (_exploded && _explodeAge <= 20)
        {
            float ep = MathHelper.Clamp(_explodeAge / 20f, 0f, 1f);
            float ef = 1f - ep * ep;
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _bossCenter, ep, in AnchorElectroWave, opacity: 1.18f);
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, _bossCenter - Main.screenPosition, MathHelper.Lerp(175f, 580f, ep), time * 5.0f, AbyssNavy, ElectricCyan, WhiteBolt, 1.22f * ef, 1.72f, 0.17f);
            EffectDrawing.DrawSharpCrossFlare(_bossCenter - Main.screenPosition, 0f, ep, 600f, 26f, AbyssNavy, StormViolet, WhiteBolt, 0.98f * ef, 0.74f);
        }

        // Шлейфы ударов во время рывка рисуются ТОЛЬКО если в радиусе досягаемости реально есть враг!
        if (!_enemyInStrikeRange || _didReturnWarp)
            return false;

        if (Mode == ModeOverchargeLmbCrossDash)
        {
            float sweep = MathHelper.Lerp(-1.8f, 1.9f, t);
            EffectDrawing.DrawStormLightningSlash(Main.spriteBatch, center, 520f, _aimAngle + sweep * _facing, _facing, 4.15f, _aimAngle + 0.58f * _facing, 0.44f, env * 0.96f, 1.0f, Projectile.identity * 4.3f);
            EffectDrawing.DrawStormLightningSlash(Main.spriteBatch, center, 505f, _aimAngle - sweep * _facing, -_facing, 4.15f, _aimAngle - 0.58f * _facing, 0.44f, env * 0.94f, 1.0f, Projectile.identity * 11.7f);
            return false;
        }

        if (Mode == ModeOverchargeShiftPierce)
        {
            EffectDrawing.DrawSharpCrossFlare((center + _aimDir * 120f) - Main.screenPosition, _aimAngle, t * 0.4f, 380f * env, 20f, AbyssNavy, ElectricCyan, WhiteBolt, 0.96f * env, 0.42f);
            return false;
        }

        if (Mode != ModeSkill1ArcWeave && !(IsPierceAndWarpMode && _age > PierceStrikeEndTick))
        {
            EffectDrawing.DrawStormLightningSlash(Main.spriteBatch, center, 340f, _slashAng + _facing * 1.1f, _facing, 3.85f, _slashAng, 0.42f, env * 0.92f, 1.0f, Projectile.identity * 5.7f);
        }
        return false;
    }
}

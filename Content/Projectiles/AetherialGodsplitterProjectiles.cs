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
/// Космилитовый лазерный луч Aetherial Godsplitter (v88_6):
/// - ai[2] = 0f / 1f: ЛАЗЕРЫ ОТ УДАРОВ МЕЧЕЙ (`Reality Sever` / `Rift-Walk`) — идеально остроконечные
///   двухцветные (Маджента / Циан) сужающиеся к концам лучи (`DrawSeamlessTaperedTrailMesh`) и на телеграфе, и при взрыве!
/// - ai[2] = 10f: Портальный циановый луч-снайпер (остроконечный, с молниями).
/// - ai[2] = 20f / 22f: Полноэкранная DSP-сетка DoG (20 со звуком, 22 тихий) — мощный 4-слойный столб + молнии!
/// </summary>
public sealed class GodsplitterLaserBeam : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DetonateTicks = 15;

    private static readonly Color VoidIndigo = new(6, 2, 22);
    private static readonly Color DeepViolet = new(118, 22, 232);
    private static readonly Color DogMagenta = new(255, 38, 224);
    private static readonly Color DogCyan = new(38, 242, 255);
    private static readonly Color HotCore = new(254, 248, 255);

    private int TelegraphTicks => Math.Max(8, (int)Projectile.ai[0]);
    private float HalfLenPx => Math.Clamp(Projectile.ai[1], 180f, 1500f);
    private bool IsDspGridBeam => Projectile.ai[2] >= 19.5f;
    private bool IsPortalCyanBeam => Projectile.ai[2] >= 9.5f && Projectile.ai[2] < 19.5f;
    private bool IsSwordCrossBeam => Projectile.ai[2] < 5.0f;
    private bool MuteDetonateSound => Projectile.ai[2] >= 21.5f;
    private float SwordColorBias => IsSwordCrossBeam ? Math.Clamp(Projectile.ai[2], 0f, 1f) : (IsPortalCyanBeam ? 1.0f : 0.0f);

    private int _age;
    private bool _detonated;
    private Vector2 _dir = Vector2.UnitX;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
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

    public override bool? CanDamage() => (_detonated && _age <= TelegraphTicks + 5) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 p0 = Projectile.Center - _dir * HalfLenPx;
        Vector2 p1 = Projectile.Center + _dir * HalfLenPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, IsDspGridBeam ? 52f : 48f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 85;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AetherialGodsplitter>());
        if (!Main.dedServ)
            GodsplitterAfterglowSystem.EmitGodsplitterHitImpact(target.Center, _dir, power01: 0.96f, colorBias01: SwordColorBias, isCrit: true);
    }

    private static bool TryClipToScreen(Vector2 a, Vector2 b, out Vector2 visA, out Vector2 visB)
    {
        float minX = Main.screenPosition.X - 120f;
        float maxX = Main.screenPosition.X + Main.screenWidth + 120f;
        float minY = Main.screenPosition.Y - 120f;
        float maxY = Main.screenPosition.Y + Main.screenHeight + 120f;

        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float t0 = 0f;
        float t1 = 1f;

        float[] p = new float[] { -dx, dx, -dy, dy };
        float[] q = new float[] { a.X - minX, maxX - a.X, a.Y - minY, maxY - a.Y };
        for (int i = 0; i < 4; i++)
        {
            if (MathF.Abs(p[i]) < 1e-5f)
            {
                if (q[i] < 0f) { visA = a; visB = b; return false; }
            }
            else
            {
                float r = q[i] / p[i];
                if (p[i] < 0f)
                {
                    if (r > t1) { visA = a; visB = b; return false; }
                    if (r > t0) t0 = r;
                }
                else
                {
                    if (r < t0) { visA = a; visB = b; return false; }
                    if (r < t1) t1 = r;
                }
            }
        }

        visA = a + new Vector2(dx, dy) * t0;
        visB = a + new Vector2(dx, dy) * t1;
        return Vector2.DistanceSquared(visA, visB) > 256f;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.timeLeft = TelegraphTicks + DetonateTicks + 2;
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, (TelegraphTicks + DetonateTicks) - _age + 1);

        if (!_detonated && _age >= TelegraphTicks)
        {
            _detonated = true;
            Projectile.ResetLocalNPCHitImmunity();

            if (!Main.dedServ)
            {
                Vector2 startW = Projectile.Center - _dir * HalfLenPx;
                Vector2 endW = Projectile.Center + _dir * HalfLenPx;
                Color pCol = Color.Lerp(DogMagenta, DogCyan, SwordColorBias);

                if (TryClipToScreen(startW, endW, out Vector2 visA, out Vector2 visB))
                {
                    Vector2 perp = new Vector2(-_dir.Y, _dir.X);
                    int sparkCount = IsDspGridBeam ? 4 : 6;
                    for (int k = 0; k < sparkCount; k++)
                    {
                        Vector2 pt = Vector2.Lerp(visA, visB, Main.rand.NextFloat(0.08f, 0.92f));
                        float side = Main.rand.NextBool() ? 1f : -1f;
                        Vector2 vel = perp * (side * Main.rand.NextFloat(4.5f, 13.5f)) + _dir * Main.rand.NextFloat(-4f, 4f);
                        ParticleSystemStyle st = SwordColorBias > 0.5f
                            ? EffectDrawing.GodsplitterCyanShardParticle
                            : (k % 2 == 0 ? EffectDrawing.GodsplitterMagentaShardParticle : EffectDrawing.GodsplitterRiftNeedleParticle);
                        ParticleSystem.Spawn(st, pt, vel, Main.rand.NextFloat(0.75f, 1.38f), Main.rand.Next(12, 20));
                    }
                }

                if (!MuteDetonateSound)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = SwordColorBias > 0.5f ? 0.38f : 0.10f, Volume = 0.92f }, Projectile.Center);
                    if (IsDspGridBeam)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.72f }, Projectile.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 12f, 46f, pCol, HotCore, 0.88f, 6, 16, 1.28f, coneAngle: _dir.ToRotation(), coneSpread: 0.72f);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 12f, 46f, pCol, HotCore, 0.88f, 6, 16, 1.28f, coneAngle: (-_dir).ToRotation(), coneSpread: 0.72f);
                    if (Projectile.owner == Main.myPlayer && IsDspGridBeam)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(Projectile.Center, _dir, 5.2f, 12f, 6, 2200f));
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        Vector2 startWorld = Projectile.Center - _dir * HalfLenPx;
        Vector2 endWorld = Projectile.Center + _dir * HalfLenPx;
        float rot = _dir.ToRotation();
        Vector2 perp = new Vector2(-_dir.Y, _dir.X);
        float time = Main.GlobalTimeWrappedHourly;

        Color primary = Color.Lerp(DogMagenta, DogCyan, SwordColorBias);
        Color secondary = Color.Lerp(DogCyan, DogMagenta, SwordColorBias);
        Color outerAura = SwordColorBias > 0.5f ? new Color(18, 128, 240) : DeepViolet;

        // Строим 2 идеально сужающиеся к острым концам половины от центра (ZERO тупых прямоугольных краёв!)
        Vector2[] halfA = new Vector2[7];
        Vector2[] halfB = new Vector2[7];
        for (int i = 0; i < 7; i++)
        {
            float u = i / 6f;
            halfA[i] = Vector2.Lerp(Projectile.Center, startWorld, u);
            halfB[i] = Vector2.Lerp(Projectile.Center, endWorld, u);
        }

        if (!_detonated)
        {
            float tp = Math.Clamp(_age / (float)TelegraphTicks, 0f, 1f);
            float ramp = Math.Clamp(_age / 4f, 0f, 1f);
            float pulse = 0.74f + 0.26f * MathF.Sin(time * 30f + Projectile.identity * 0.4f);
            float alpha = MathHelper.Lerp(0.42f, 0.98f, tp) * ramp * pulse;

            if (!IsDspGridBeam)
            {
                // ШИКАРНЫЙ ОСТРОКОНЕЧНЫЙ ТЕЛЕГРАФ ДЛЯ ЛАЗЕРОВ ОТ УДАРОВ МЕЧЕЙ И ПОРТАЛЬНОГО СНАЙПЕРА (как в v88_1!)
                float thick = MathHelper.Lerp(5.5f, 14.5f, tp);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), thick, VoidIndigo, primary, HotCore, alpha, 0.68f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), thick, VoidIndigo, primary, HotCore, alpha, 0.68f);
                EffectDrawing.DrawSharpCrossFlare(Projectile.Center - Main.screenPosition, rot, 0.25f, 90f * tp, 7.0f, VoidIndigo, primary, HotCore, 0.82f * alpha, 0.36f);
                return false;
            }

            // Полноэкранный телеграф DSP-сетки (линии тянутся на 2840px за край экрана, с фокусирующимися направляющими!)
            Texture2D pix = TextureAssets.MagicPixel.Value;
            Rectangle pRect = new(0, 0, 1, 1);
            Vector2 startScr = startWorld - Main.screenPosition;
            float len = HalfLenPx * 2f;

            float hazeW = MathHelper.Lerp(24f, 9f, tp);
            sb.Draw(pix, startScr, pRect, EffectDrawing.Emission(DogCyan, alpha * 0.20f), rot, new Vector2(0f, 0.5f), new Vector2(len, hazeW), SpriteEffects.None, 0f);

            float pinch = (1f - tp) * (1f - tp) * 15f;
            if (pinch > 1.2f)
            {
                Color guideCol = EffectDrawing.Emission(DogMagenta, alpha * 0.45f);
                sb.Draw(pix, startScr + perp * pinch, pRect, guideCol, rot, new Vector2(0f, 0.5f), new Vector2(len, 1.5f), SpriteEffects.None, 0f);
                sb.Draw(pix, startScr - perp * pinch, pRect, guideCol, rot, new Vector2(0f, 0.5f), new Vector2(len, 1.5f), SpriteEffects.None, 0f);
            }

            float outerT = MathHelper.Lerp(3.6f, 7.8f, tp);
            float innerT = MathHelper.Lerp(1.4f, 3.2f, tp);
            sb.Draw(pix, startScr, pRect, EffectDrawing.Emission(DogCyan, alpha * 0.82f), rot, new Vector2(0f, 0.5f), new Vector2(len, outerT), SpriteEffects.None, 0f);
            sb.Draw(pix, startScr, pRect, EffectDrawing.Emission(HotCore, alpha * 0.96f), rot, new Vector2(0f, 0.5f), new Vector2(len, innerT), SpriteEffects.None, 0f);
            return false;
        }

        // =========================================================================
        // МОЩНАЯ ОСТРОКОНЕЧНАЯ 4-СЛОЙНАЯ ДЕТОНАЦИЯ (БЕЗ ПРЯМОУГОЛЬНЫХ ОБРУБКОВ!)
        // =========================================================================
        float dp = Math.Clamp((_age - TelegraphTicks) / (float)DetonateTicks, 0f, 1f);
        float fade = MathF.Pow(1f - dp, 1.28f);
        float flashPeak = Math.Clamp(1f - dp * 3.2f, 0f, 1f);
        float flicker = 0.90f + 0.14f * MathF.Sin(time * 52f + Projectile.identity * 2.1f);

        float baseOuter = IsDspGridBeam ? 64f : (IsPortalCyanBeam ? 44f : 56f);
        float outerW = MathHelper.Lerp(baseOuter * (1f + flashPeak * 0.34f), 10f, dp) * flicker;
        float midW = MathHelper.Lerp((IsDspGridBeam ? 34f : 28f) * (1f + flashPeak * 0.24f), 5f, dp);
        float coreW = MathHelper.Lerp((IsDspGridBeam ? 16f : 13f) * (1f + flashPeak * 0.18f), 2.4f, dp);

        // 1. Тёмная космическая тень (остроконечная!)
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), outerW * 1.30f, VoidIndigo, VoidIndigo, outerAura, 0.72f * fade, 0.46f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), outerW * 1.30f, VoidIndigo, VoidIndigo, outerAura, 0.72f * fade, 0.46f);

        // 2. Широкий ионизированный ореол
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), outerW, VoidIndigo, outerAura, primary, 0.90f * fade, 0.56f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), outerW, VoidIndigo, outerAura, primary, 0.90f * fade, 0.56f);

        // 3. Хроматический глитч-сдвиг ТОЛЬКО для полноэкранных DSP-лучей (на коротких лучах меча не создаём прямоугольников!)
        if (IsDspGridBeam && flashPeak > 0.05f)
        {
            Texture2D pix = TextureAssets.MagicPixel.Value;
            Rectangle pRect = new(0, 0, 1, 1);
            Vector2 chShift = perp * (5.5f * flashPeak);
            Vector2 startScr = startWorld - Main.screenPosition;
            float len = HalfLenPx * 2f;
            sb.Draw(pix, startScr + chShift, pRect, EffectDrawing.Emission(secondary, 0.62f * flashPeak), rot, new Vector2(0f, 0.5f), new Vector2(len, midW * 0.40f), SpriteEffects.None, 0f);
            sb.Draw(pix, startScr - chShift, pRect, EffectDrawing.Emission(primary, 0.62f * flashPeak), rot, new Vector2(0f, 0.5f), new Vector2(len, midW * 0.40f), SpriteEffects.None, 0f);
        }

        // 4. Насыщенная плазменная жила + белое жало
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), midW, outerAura, primary, HotCore, 0.98f * fade, 0.76f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), midW, outerAura, primary, HotCore, 0.98f * fade, 0.76f);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), coreW, primary, HotCore, HotCore, 1.0f * fade, 0.90f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), coreW, primary, HotCore, HotCore, 1.0f * fade, 0.90f);

        // 5. Трещащие дуги космической энергии вдоль видимой части луча
        if ((!IsDspGridBeam || Projectile.identity % 2 == 0) && dp < 0.76f && TryClipToScreen(startWorld, endWorld, out Vector2 visA, out Vector2 visB))
        {
            Vector2 visMid = (visA + visB) * 0.5f;
            float snap = MathF.Floor(time * 28f) * 6.3f + Projectile.identity * 4.7f;
            EffectDrawing.DrawUltraHDLightning(
                sb, visA - Main.screenPosition, visMid - Main.screenPosition,
                seed: snap, thicknessPx: 2.8f * fade, maxDisplacementPx: 20f * fade + 5f,
                opacity: 0.88f * fade, darkShadowColor: VoidIndigo,
                primaryGlowColor: secondary, coreColor: HotCore, spawnBranches: false
            );
            EffectDrawing.DrawUltraHDLightning(
                sb, visMid - Main.screenPosition, visB - Main.screenPosition,
                seed: snap + 17.3f, thicknessPx: 2.8f * fade, maxDisplacementPx: 20f * fade + 5f,
                opacity: 0.88f * fade, darkShadowColor: VoidIndigo,
                primaryGlowColor: primary, coreColor: HotCore, spawnBranches: false
            );
        }

        // 6. Центральная вспышка s_rays + CrossFlare
        if (!MuteDetonateSound || !IsDspGridBeam)
        {
            Vector2 cScr = Projectile.Center - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, cScr, MathHelper.Lerp(130f, 235f, dp), time * 6.0f + Projectile.identity, VoidIndigo, primary, HotCore, 0.92f * fade, 1.58f, 0.16f);
            EffectDrawing.DrawSharpCrossFlare(cScr, rot, dp, 300f * fade, 19f * fade, VoidIndigo, primary, HotCore, 0.96f * fade, 0.52f);
        }

        return false;
    }
}

/// <summary>
/// ЛКМ Aetherial Godsplitter — 4-шаговое парное космилитовое комбо:
/// 0: Правый Маджентовый диагональный срез (390px / 565px в Whip);
/// 1: Левый Циановый плавный обратный восходящий срез (410px / 595px в Whip);
/// 2: Twin Criss-Cross X-Rend — оба клинка бьют одновременно навстречу друг другу (430px / 620px в Whip, 2 тика!);
/// 3: Cosmilite Dual-360° Finisher — полный двухцветный 360°-вихрь (480px / 680px в Whip, 2 тика + крит + Лазерный Крест DoG!).
/// </summary>
public sealed class GodsplitterComboHoldout : ModProjectile
{
    public override string Texture => AetherialGodsplitter.MainAssetPath;

    private static readonly Color VoidIndigo = new(6, 4, 24);
    private static readonly Color DogMagenta = new(255, 38, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color HotCore = new(250, 244, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..3
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private bool IsLeftCyanStep => ComboStep == 1;
    private bool IsTwinCross => ComboStep == 2;
    private bool IsDual360Finale => ComboStep == 3;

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
    private float _scaleY = 0.48f;
    private float _scaleY2 = 0.48f;
    private bool _isWhip;
    private bool _secondTickReset;
    private float _prevExitAng;
    private bool _hasPrevBlend;
    private float _lastVisAng;

    private float ReachPx
    {
        get
        {
            float baseR = ComboStep switch
            {
                0 => 390f,
                1 => 410f,
                2 => 430f,
                _ => 485f
            };
            return _isWhip ? (baseR * 1.44f) : baseR; // +45% дальности в Twin Segment Whip!
        }
    }

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsDual360Finale ? 18f : (ReachPx * 0.14f));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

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
        if (IsTwinCross || IsDual360Finale)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.50f, _scaleY + 0.16f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float baseMult = ComboStep switch
        {
            0 => 1.35f,
            1 => 1.48f,
            2 => 1.08f, // 2 одновременных тика X-Rend -> 2.16x
            _ => _secondTickReset ? 2.25f : 1.35f // 360° Finisher: 2 тика -> 3.60x!
        };
        if (_isWhip)
            baseMult *= 1.35f;
        modifiers.SourceDamage *= baseMult;
        modifiers.ArmorPenetration += IsDual360Finale ? 82 : 62;
        if (IsDual360Finale && _secondTickReset)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = ComboStep switch { 0 => 0.56f, 1 => 0.62f, 2 => 0.74f, _ => _secondTickReset ? 1.02f : 0.76f };
        float bias = ComboStep switch { 0 => 0.0f, 1 => 1.0f, _ => _secondTickReset ? 1.0f : 0.0f };

        if (owner.active)
        {
            var gp = owner.GetModPlayer<AetherialGodsplitterPlayer>();
            gp.TriggerBladeHitFlash(pwr);
            gp.RegisterLmbHitForRealitySever(target, Projectile.damage, forceTrigger: IsDual360Finale && _secondTickReset);
        }

        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            GodsplitterAfterglowSystem.EmitGodsplitterHitImpact(target.Center, hitDir, pwr, bias, hit.Crit || (IsDual360Finale && _secondTickReset));
            if (_isWhip)
                GodsplitterAfterglowSystem.EmitRiftSeam(target.Center - hitDir * 40f, target.Center + hitDir * 125f, widthPx: 5.5f, colorBias01: bias, maxAge: 16);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<AetherialGodsplitterPlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active)
            return;

        Vector2 piv = GetPivot(owner);
        float maxArc = IsDual360Finale ? 5.85f : 4.25f;
        float handoffArc = Math.Clamp(_sweptRad * 0.94f, 0.50f, maxArc);
        float primaryBias = IsLeftCyanStep ? 1.0f : 0.0f;

        GodsplitterAfterglowSystem.EmitSlash(
            piv, ReachPx, _bladeAng, _swingDir, handoffArc, _planeRot, _scaleY,
            colorBias01: primaryBias, opacity: 0.88f, maxAge: 30,
            seedOverride: Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        if (IsTwinCross || IsDual360Finale)
        {
            GodsplitterAfterglowSystem.EmitSlash(
                piv, ReachPx * 0.94f, _bladeAng2, -_swingDir,
                Math.Clamp(handoffArc * 0.94f, 0.50f, maxArc), _planeRot2, _scaleY2,
                colorBias01: 1.0f, opacity: 0.86f, maxAge: 32,
                seedOverride: Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }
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

        var gp = owner.GetModPlayer<AetherialGodsplitterPlayer>();

        if (_age == 0)
        {
            _isWhip = gp.IsOverdriveActive;
            if (IsTwinCross || IsDual360Finale || _isWhip)
                gp.ReportBladeRaysBoost(IsDual360Finale ? 1.05f : 0.76f, DurationTicks);
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (gp.LastComboExitTicks > 0)
            {
                _hasPrevBlend = true;
                _prevExitAng = gp.LastComboExitAngle;
            }

            switch (ComboStep)
            {
                case 0: // Правый Маджентовый быстрый диагональный разрез
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.34f * _facing;
                    _scaleY = 0.46f;
                    _startAng = _aimAngle - 2.05f * _facing;
                    _totalSpan = 4.25f;
                    break;
                case 1: // Левый Циановый обратный восходящий разрез
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.36f * _facing;
                    _scaleY = 0.50f;
                    _startAng = _aimAngle + 2.15f * _facing;
                    _totalSpan = 4.45f;
                    break;
                case 2: // Twin Criss-Cross X-Rend (Маджента + Циан одновременно крест-накрест!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.52f * _facing;
                    _planeRot2 = _aimAngle - 0.52f * _facing;
                    _scaleY = 0.52f;
                    _scaleY2 = 0.52f;
                    _startAng = _aimAngle - 2.15f * _facing;
                    _startAng2 = _aimAngle + 2.15f * _facing;
                    _totalSpan = 4.35f;
                    break;
                default: // Cosmilite Dual-360° Finisher (двухплоскостное 360° вращение двумя клинками!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.16f * _facing;
                    _planeRot2 = _aimAngle - 0.42f * _facing;
                    _scaleY = 0.48f;
                    _scaleY2 = 0.68f;
                    _startAng = _aimAngle - 2.55f * _facing;
                    _startAng2 = _aimAngle + 2.55f * _facing;
                    _totalSpan = MathHelper.TwoPi * 0.98f;
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.18f, 1 => 0.28f, 2 => 0.34f, _ => -0.10f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.94f }, owner.MountedCenter);
                if (IsTwinCross || IsDual360Finale)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch + 0.18f, Volume = 0.86f }, owner.MountedCenter);
                Color waveCol = IsLeftCyanStep ? DogCyan : DogMagenta;
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 24f, IsDual360Finale ? 18 : 10, 11f, 38f, waveCol, HotCore, 0.88f, 6, 15, 1.18f, coneAngle: _aimAngle, coneSpread: 1.35f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_secondTickReset && ((IsTwinCross && t >= 0.42f) || (IsDual360Finale && t >= 0.48f)))
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();
        }

        float ease = SmoothCircularEase(t);
        _sweptRad = _totalSpan * ease;
        _bladeAng = _startAng + _swingDir * _sweptRad;
        _bladeAng2 = _startAng2 - _swingDir * _sweptRad;

        float rawVis = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float visAng = rawVis;
        if (_hasPrevBlend && _age <= 3)
        {
            float b01 = _age / 3f;
            float diff = MathHelper.WrapAngle(rawVis - _prevExitAng);
            visAng = _prevExitAng + diff * (b01 * b01 * (3f - 2f * b01));
        }
        _lastVisAng = visAng;

        float visAng2 = (IsTwinCross || IsDual360Finale)
            ? (MathF.Atan2(MathF.Sin(_bladeAng2 - _planeRot2) * _scaleY2, MathF.Cos(_bladeAng2 - _planeRot2)) + _planeRot2)
            : (visAng + (_facing > 0 ? -2.25f : 2.25f));

        // Позиционируем ОБЕ руки: на Шаге 0 бьёт правая (Маджента), на Шаге 1 бьёт левая (Циан), на 2 и 3 — ОБЕ одновременно!
        float frontAng, backAng;
        float frontExt = 0f, backExt = 0f;
        float peakExt = MathF.Sin(t * MathHelper.Pi) * (_isWhip ? 14f : 8f);

        if (IsLeftCyanStep)
        {
            backAng = visAng;
            frontAng = _aimAngle + (_facing > 0 ? 1.85f : -1.85f);
            backExt = peakExt;
        }
        else if (IsTwinCross || IsDual360Finale)
        {
            frontAng = visAng;
            backAng = visAng2;
            frontExt = peakExt;
            backExt = peakExt;
        }
        else
        {
            frontAng = visAng;
            backAng = _aimAngle + (_facing > 0 ? -2.15f : 2.15f);
            frontExt = peakExt;
        }

        float fArm = frontAng - MathHelper.PiOver2;
        float bArm = backAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);

        bool flip = _facing < 0;
        float sc = IsDual360Finale ? 0.44f : 0.42f;
        gp.ReportDualPose(fArm, frontAng, flip, bArm, backAng, flip, scale: sc, mainExtendPx: frontExt, offExtendPx: backExt);

        if (_age % 2 == 0)
        {
            gp.GetCurrentDualPoses(out Vector2 mH, out float mR, out bool mF, out Vector2 oH, out float oR, out bool oF, out float dSc);
            if (!IsLeftCyanStep)
                gp.RecordDualAfterimage(isOffhand: false, mH, mR, mF, dSc, 9);
            if (IsLeftCyanStep || IsTwinCross || IsDual360Finale)
                gp.RecordDualAfterimage(isOffhand: true, oH, oR, oF, dSc, 9);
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
        float maxArc = IsDual360Finale ? 5.85f : 4.25f;
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.30f, maxArc);
        float primaryBias = IsLeftCyanStep ? 1.0f : 0.0f;
        float whip01 = _isWhip ? 1.0f : 0.0f;

        // Основной глитч-шлейф (Маджента на шагах 0/2/3, Циан на шаге 1)
        EffectDrawing.DrawGodsplitterRiftSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f,
            primaryBias, whip01, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        // Вторая встречная Циановая дуга на Twin Criss-Cross и Dual-360° Finisher!
        if (IsTwinCross || IsDual360Finale)
        {
            EffectDrawing.DrawGodsplitterRiftSlash(
                Main.spriteBatch, pivot, ReachPx * 0.94f, _bladeAng2, -_swingDir,
                Math.Clamp(dynArc * 0.94f, 0.30f, maxArc), _planeRot2, _scaleY2,
                env * sweptVis * 0.94f, 1.0f, whip01, Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }

        // Острая искра на ведущем острие дуги
        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsDual360Finale ? 280f : 195f) * env * sweptVis, IsDual360Finale ? 17f : 12f,
            VoidIndigo, IsLeftCyanStep ? DogCyan : DogMagenta, HotCore, 0.92f * env * sweptVis, 0.64f
        );

        return false;
    }
}

/// <summary>
/// Исполняет боевые навыки Aetherial Godsplitter (все телепорты и рывки СТРОГО анти-клип сквозь стены!):
/// - ModeRiftWalk (0): разрубает портал DoG -> неуязвимый вход -> выходит ЗА СПИНОЙ босса с парным X-разломом и 4 лазерами ->
///   удержание импакта (9t) -> безопасный отлёт >=500px через TrySafeBlinkTo!
/// - ModeLaserGridCast (1): широкий парный X-срез, натягивающий 6-лучевую Космилитовую Лазерную Решётку DoG вокруг босса/курсора!
/// - ModeGodsplitterSever (2): неуязвимый Arc-Weave пробой сквозь врага двумя клинками (в форме Живого Разлома, обгибая снаряды!) ->
///   удержание импакта (10t) с двухцветным сквозным выбросом `EmitDimensionalSeverBlowout` -> безопасный отлёт >=520px!
/// </summary>
public sealed class GodsplitterSkillHoldout : ModProjectile
{
    public override string Texture => AetherialGodsplitter.MainAssetPath;

    public const int ModeRiftWalk = 0;
    public const int ModeLaserGridCast = 1;
    public const int ModeGodsplitterSever = 2;

    // Фазы переработанного Dimensional Rift-Walk
    private const int RiftPhaseEnter = 0;
    private const int RiftPhaseHover = 1;
    private const int RiftPhaseCleaveDash = 2;
    private const int RiftHoverMaxTicks = 90;       // 1.50 сек зависания с закинутыми назад клинками
    private const int RiftCleaveDashTicks = 13;     // Стремительный рассекающий рывок по курсору
    private const float RiftCleaveDashLength = 560f;

    private static readonly Color VoidIndigo = new(6, 4, 24);
    private static readonly Color DogMagenta = new(255, 38, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color HotCore = new(250, 244, 255);

    private int Mode => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _totalTicks = 30;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _dashMoveDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _bossCenter;
    private Vector2[]? _weavePath;
    private bool _didStrike;
    private bool _didReturnWarp;
    private bool _enemyInReach;
    private float _sweepAng;

    // Состояние фаз Rift-Walk
    private int _riftPhase;
    private int _riftPhaseAge;
    private bool _lmbMustReleaseFirst;
    private Vector2 _riftDashStart;
    private Vector2 _riftDashEnd;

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

    private static float EaseInDash(float t) => MathF.Pow(Math.Clamp(t, 0f, 1f), 1.92f);

    private static bool HasEnemyWithinReach(Vector2 center, float reachPx)
    {
        float rSq = reachPx * reachPx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            Vector2 near = Vector2.Clamp(center, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, center) <= rSq)
                return true;
        }
        return false;
    }

    public override bool? CanDamage() => Mode switch
    {
        ModeRiftWalk => (_riftPhase == RiftPhaseCleaveDash && _riftPhaseAge >= 1 && _riftPhaseAge <= RiftCleaveDashTicks) ? null : false,
        ModeLaserGridCast => (_age >= 3 && _age <= 14) ? null : false,
        ModeGodsplitterSever => (_age >= 9 && _age <= 19) ? null : false,
        _ => false
    };

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (Mode == ModeRiftWalk)
        {
            if (_riftPhase != RiftPhaseCleaveDash)
                return false;
            float cR = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _riftDashStart, owner.MountedCenter + _dashMoveDir * 90f, 185f, ref cR))
                return true;
            Vector2 nearR = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearR, owner.MountedCenter) <= 340f * 340f;
        }

        if (Mode == ModeGodsplitterSever)
        {
            float c = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _endWorld, _bossCenter - _aimDir * 180f, 195f, ref c))
                return true;
            Vector2 nearS = Vector2.Clamp(_bossCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearS, _bossCenter) <= 560f * 560f;
        }

        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= 440f * 440f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= Mode switch
        {
            ModeRiftWalk => 8.60f,        // Мощнейший рассекающий рывок после зависания!
            ModeLaserGridCast => 3.80f,
            _ => 7.20f                    // Godsplitter Sever
        };
        modifiers.ArmorPenetration += 96;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<AetherialGodsplitterPlayer>().TriggerBladeHitFlash(1.15f);

        if (!Main.dedServ)
        {
            Vector2 hitDir = _dashMoveDir.SafeNormalize((target.Center - _startWorld).SafeNormalize(_aimDir));
            if (Mode == ModeGodsplitterSever || Mode == ModeRiftWalk)
                GodsplitterAfterglowSystem.EmitDimensionalSeverBlowout(Mode == ModeRiftWalk ? _riftDashStart : _startWorld, target.Center, hitDir, 1.20f);
            else
                GodsplitterAfterglowSystem.EmitGodsplitterHitImpact(target.Center, hitDir, 1.05f, 0.5f, isCrit: true);
        }

        // На рассекающем рывке Rift-Walk дополнительно оставляем на пробитом враге острый Лазерный Крест DoG!
        if (Mode == ModeRiftWalk && Projectile.owner == Main.myPlayer)
            SpawnLaserGridAround(target.Center, beamCount: 2, telegraphTicks: 15, halfLen: 420f, dmgMult: 2.50f);
    }

    private void SpawnLaserGridAround(Vector2 centerWorld, int beamCount, int telegraphTicks, float halfLen, float dmgMult)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));
        float baseA = Main.rand.NextFloat(0f, MathHelper.Pi / Math.Max(1, beamCount));
        for (int k = 0; k < beamCount; k++)
        {
            float ang = baseA + (k / (float)beamCount) * MathHelper.Pi;
            Vector2 perp = new Vector2(-MathF.Sin(ang), MathF.Cos(ang));
            float off = beamCount <= 2 ? 0f : (k % 3 - 1) * 46f;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                centerWorld + perp * off,
                ang.ToRotationVector2(),
                ModContent.ProjectileType<GodsplitterLaserBeam>(),
                dmg,
                4.5f,
                Projectile.owner,
                ai0: telegraphTicks,
                ai1: halfLen,
                ai2: k % 2 == 0 ? 0f : 1f
            );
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

        var gp = owner.GetModPlayer<AetherialGodsplitterPlayer>();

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
                case ModeRiftWalk:
                    // Переработанный Dimensional Rift-Walk:
                    // Фаза 0 (1..8t): вход в портал ->
                    // Фаза 1 (до 90t = 1.5с): телепорт и ЗАВИСАНИЕ в воздухе с закинутыми назад клинками (ждёт ЛКМ по курсору!) ->
                    // Фаза 2 (13t): мощный рассекающий рывок по курсору -> портал в конце дальности -> безопасный телепорт >=650px от босса (+0.25с неуязвимости)!
                    _totalTicks = 130;
                    _riftPhase = RiftPhaseEnter;
                    _riftPhaseAge = 0;
                    _bossCenter = prioBoss != null ? prioBoss.Center : (_startWorld + _aimDir * 380f);
                    Vector2 toBoss = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    Vector2 behindBoss = _bossCenter + toBoss * 130f;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, behindBoss)
                        ? behindBoss
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, behindBoss);
                    _aimDir = toBoss;
                    _dashMoveDir = toBoss;
                    _aimAngle = toBoss.ToRotation();
                    _facing = toBoss.X >= 0f ? 1 : -1;
                    gp.KeepCombatProtection(fullImmuneTicks: 18, contactImmuneTicks: 18);
                    GodsplitterAfterglowSystem.EmitPortal(_startWorld + toBoss * 44f, 185f, _aimAngle, maxAge: 34);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(_startWorld, toBoss, -3.5f, 18f, 135f, isCyan: false, maxAge: 18);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.96f }, _startWorld);
                    break;

                case ModeLaserGridCast:
                    _totalTicks = 18;
                    _bossCenter = prioBoss != null ? prioBoss.Center : Main.MouseWorld;
                    _aimDir = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    gp.KeepCombatProtection(contactImmuneTicks: _totalTicks + 4);
                    SpawnLaserGridAround(_bossCenter, beamCount: 6, telegraphTicks: 24, halfLen: 540f, dmgMult: 2.20f);
                    GodsplitterAfterglowSystem.EmitPortal(_bossCenter, 195f, _aimAngle, maxAge: 38);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(_startWorld, _aimDir, 2.4f, 22f, 150f, isCyan: true, maxAge: 20);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.14f, Volume = 0.98f }, _startWorld);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.90f }, _bossCenter);
                    }
                    break;

                default: // ModeGodsplitterSever
                    _totalTicks = 29;
                    int tgtIdx = (int)Projectile.ai[2];
                    _bossCenter = (tgtIdx >= 0 && tgtIdx < Main.maxNPCs && Main.npc[tgtIdx].active)
                        ? Main.npc[tgtIdx].Center
                        : Projectile.Center;
                    Vector2 toTarget = (_bossCenter - _startWorld).SafeNormalize(_aimDir);
                    Vector2 rawPortalBehind = _bossCenter + toTarget * 155f;
                    _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, rawPortalBehind)
                        ? rawPortalBehind
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, rawPortalBehind);
                    _aimDir = toTarget;
                    _dashMoveDir = -toTarget;
                    _aimAngle = (-toTarget).ToRotation();
                    _facing = _dashMoveDir.X >= 0f ? 1 : -1;

                    gp.KeepCombatProtection(fullImmuneTicks: _totalTicks + 15, contactImmuneTicks: _totalTicks + 15);
                    gp.ReportBladeRaysBoost(1.15f, 22);

                    GodsplitterAfterglowSystem.EmitPortal(_startWorld, 175f, toTarget.ToRotation(), maxAge: 34);
                    GodsplitterAfterglowSystem.EmitPortal(_endWorld, 310f, (-toTarget).ToRotation(), maxAge: 54);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(_endWorld, -toTarget, 2.2f, 24f, 175f, isCyan: false, maxAge: 24);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.06f, Volume = 1.0f }, _endWorld);
                    break;
            }
            Projectile.timeLeft = _totalTicks + 10;
        }

        _age++;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        gp.KeepRiftAfterimages(8);

        // =========================================================================
        // РЕЖИМ 1: ПЕРЕРАБОТАННЫЙ DIMENSIONAL RIFT-WALK
        // =========================================================================
        if (Mode == ModeRiftWalk)
        {
            Projectile.timeLeft = 20;
            _riftPhaseAge++;

            if (_riftPhase == RiftPhaseEnter)
            {
                gp.KeepCombatProtection(fullImmuneTicks: 6, contactImmuneTicks: 6);
                gp.KeepRiftDashForm(_aimDir, 3);
                owner.velocity = Vector2.Zero;

                if (_riftPhaseAge >= 8)
                {
                    // Первый телепорт за спину босса -> переход в зависание на 1.5 сек!
                    ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _endWorld, out Vector2 landed);
                    GodsplitterAfterglowSystem.EmitPortal(landed, 205f, _aimAngle + MathHelper.Pi, maxAge: 40);
                    GodsplitterAfterglowSystem.EmitRiftSeam(_startWorld, landed, 9f, 0.5f, 24);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(landed, -_aimDir, 2.0f, 18f, 130f, isCyan: true, maxAge: 18);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.32f, Volume = 0.94f }, landed);
                        EffectDrawing.SpawnGodsplitterBurst(landed, 16, 4.5f, 16f);
                    }

                    _riftPhase = RiftPhaseHover;
                    _riftPhaseAge = 0;
                    _lmbMustReleaseFirst = Projectile.owner == Main.myPlayer && Main.mouseLeft;
                }

                Projectile.Center = owner.MountedCenter;
                return;
            }

            if (_riftPhase == RiftPhaseHover)
            {
                // Персонаж ВИСИТ в воздухе, ЗАКИНУВ ОБА КЛИНКА НАЗАД, готовясь к рассекающему рывку по курсору в течение 1.5 сек!
                owner.velocity = Vector2.Zero;
                gp.KeepCombatProtection(fullImmuneTicks: 4, contactImmuneTicks: 4);
                gp.ReportBladeRaysBoost(1.05f, 4);

                Vector2 cursorDir = Projectile.owner == Main.myPlayer
                    ? (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir)
                    : _aimDir;
                _aimDir = cursorDir;
                _aimAngle = cursorDir.ToRotation();
                _facing = cursorDir.X >= 0f ? 1 : -1;
                owner.ChangeDir(_facing);

                // Красивая заряженная стойка: ОБА клинка закинуты далеко назад за спину (как перед яростным рывком!)
                float backBase = _facing > 0 ? MathHelper.Pi : 0f;
                float pulse = MathF.Sin(_riftPhaseAge * 0.22f) * 0.05f;
                float mainBackAng = backBase + (_facing > 0 ? -0.44f : 0.44f) + pulse;
                float offBackAng = backBase + (_facing > 0 ? 0.34f : -0.34f) - pulse;
                float fArmH = mainBackAng - MathHelper.PiOver2;
                float bArmH = offBackAng - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArmH);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArmH);
                gp.ReportDualPose(fArmH, mainBackAng, _facing < 0, bArmH, offBackAng, _facing < 0, scale: 0.44f);

                // Живые космилитовые искры и подзарядка клинков в воздухе
                if (!Main.dedServ && _riftPhaseAge % 3 == 0)
                {
                    Vector2 backJet = (-cursorDir).RotatedBy(Main.rand.NextFloat(-0.6f, 0.6f)) * Main.rand.NextFloat(3.5f, 8.5f);
                    ParticleSystem.Spawn(
                        _riftPhaseAge % 6 == 0 ? EffectDrawing.GodsplitterCyanShardParticle : EffectDrawing.GodsplitterMagentaShardParticle,
                        owner.MountedCenter + Main.rand.NextVector2Circular(22f, 22f), backJet, Main.rand.NextFloat(0.68f, 1.24f), 16
                    );
                }

                // Проверяем нажатие ЛКМ (если игрок держал ЛКМ до телепорта — ждём отпускания или 6 тиков, чтобы срабатывало чётко!)
                bool canTriggerDash = false;
                if (Projectile.owner == Main.myPlayer && !Main.mapFullscreen && !owner.mouseInterface)
                {
                    if (!Main.mouseLeft)
                        _lmbMustReleaseFirst = false;
                    else if (!_lmbMustReleaseFirst || _riftPhaseAge >= 8)
                        canTriggerDash = true;
                }

                if (canTriggerDash)
                {
                    // ЗАПУСКАЕМ МОЩНЫЙ РАССЕКАЮЩИЙ РЫВОК ПО НАПРАВЛЕНИЮ КУРСОРА!
                    _riftPhase = RiftPhaseCleaveDash;
                    _riftPhaseAge = 0;
                    _riftDashStart = owner.MountedCenter;
                    _dashMoveDir = cursorDir;
                    _aimDir = cursorDir;
                    _aimAngle = cursorDir.ToRotation();
                    _facing = cursorDir.X >= 0f ? 1 : -1;

                    Vector2 rawEnd = _riftDashStart + cursorDir * RiftCleaveDashLength;
                    _riftDashEnd = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _riftDashStart, rawEnd)
                        ? rawEnd
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _riftDashStart, rawEnd);
                    _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _riftDashStart, _riftDashEnd, 12, 48f);

                    Projectile.ResetLocalNPCHitImmunity();
                    gp.KeepCombatProtection(fullImmuneTicks: RiftCleaveDashTicks + 8, contactImmuneTicks: RiftCleaveDashTicks + 8);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(_riftDashStart, cursorDir, -4.2f, 24f, 175f, isCyan: false, maxAge: 22);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f, Volume = 1.0f }, _riftDashStart);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.14f, Volume = 0.96f }, _riftDashStart);
                        EffectDrawing.SpawnParallaxNeedleWave(_riftDashStart, 24, 14f, 56f, DogMagenta, HotCore, 0.87f, 8, 19, 1.44f, coneAngle: (-cursorDir).ToRotation(), coneSpread: 1.35f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_riftDashStart, cursorDir, 8.5f, 12f, 10, 1600f));
                    }
                    Projectile.Center = owner.MountedCenter;
                    return;
                }

                // Если 1.5 сек вышли и ЛКМ не нажали -> мягко выходим из зависания с короткой защитой
                if (_riftPhaseAge >= RiftHoverMaxTicks)
                {
                    gp.KeepCombatProtection(fullImmuneTicks: 15, contactImmuneTicks: 15);
                    Projectile.Kill();
                    return;
                }

                Projectile.Center = owner.MountedCenter;
                return;
            }

            // ФАЗА 2: МОЩНЫЙ РАССЕКАЮЩИЙ РЫВОК -> ПОРТАЛ В КОНЦЕ ДАЛЬНОСТИ -> ТЕЛЕПОРТ >=650px ОТ БОССА (+0.25с НЕУЯЗВИМОСТИ)!
            bool isDashEnd = _riftPhaseAge >= RiftCleaveDashTicks;
            float uRift = isDashEnd ? 1f : EaseInDash(MathHelper.Clamp(_riftPhaseAge / (float)RiftCleaveDashTicks, 0f, 1f));
            Vector2 wantRift = isDashEnd ? _riftDashEnd : ProjectileWeavePathfinder.SamplePath(_weavePath!, uRift);
            Vector2 deltaRift = wantRift - owner.MountedCenter;
            if (deltaRift.LengthSquared() > 1f)
                _dashMoveDir = Vector2.Normalize(deltaRift);

            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, deltaRift);
            gp.KeepRiftDashForm(_dashMoveDir, 3);
            gp.KeepCombatProtection(fullImmuneTicks: 6, contactImmuneTicks: 6);

            if (!isDashEnd && _riftPhaseAge % 2 == 0 && !Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 9, 12f, 48f, _riftPhaseAge % 4 == 0 ? DogCyan : DogMagenta, HotCore, 0.87f, 6, 15, 1.32f, coneAngle: (-_dashMoveDir).ToRotation(), coneSpread: 1.55f);
                if (_riftPhaseAge % 4 == 0)
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(owner.MountedCenter, _dashMoveDir, -2.0f, 18f, 108f, isCyan: _riftPhaseAge % 8 == 0, maxAge: 16);
            }

            if (isDashEnd)
            {
                Vector2 dashEndPos = owner.MountedCenter;

                // 1. Огромный финальный парный разрез по траектории + ПОРТАЛ В КОНЦЕ ДАЛЬНОСТИ РЫВКА!
                GodsplitterAfterglowSystem.EmitRiftSeam(_riftDashStart, dashEndPos, 16f, 0.5f, 28);
                GodsplitterAfterglowSystem.EmitSlash(Vector2.Lerp(_riftDashStart, dashEndPos, 0.55f), 460f, _aimAngle + _facing * 1.45f, _facing, 4.35f, _aimAngle + 0.18f * _facing, 0.36f, 0.0f, 0.96f, 34);
                GodsplitterAfterglowSystem.EmitSlash(Vector2.Lerp(_riftDashStart, dashEndPos, 0.55f), 445f, _aimAngle - _facing * 1.45f, -_facing, 4.35f, _aimAngle - 0.18f * _facing, 0.36f, 1.0f, 0.94f, 34);
                GodsplitterAfterglowSystem.EmitPortal(dashEndPos, 255f, _aimAngle, maxAge: 42);
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(dashEndPos, _dashMoveDir, 3.8f, 24f, 185f, isCyan: false, maxAge: 22);

                // 2. Обновляем актуальную позицию босса и телепортируем игрока в безопасное место МИНИМУМ В 650px ОТ БОССА!
                NPC? liveBoss = CombatTargetingHelper.FindBossOrHighestHpTarget(dashEndPos, 2400f);
                Vector2 bossAnchor = liveBoss != null ? liveBoss.Center : _bossCenter;
                Vector2 awayFromBoss = (dashEndPos - bossAnchor).SafeNormalize(_dashMoveDir);

                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner, dashEndPos,
                    minDist: 650f, maxDist: 860f,
                    preferredDir: awayFromBoss,
                    avoidCenter: bossAnchor, minDistFromAvoid: 650f,
                    requireClearPath: true
                );
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landedSafe);

                // 3. Даём ровно 0.25 сек (15 тиков) полной неуязвимости ПОСЛЕ телепорта + портал выхода!
                gp.KeepCombatProtection(fullImmuneTicks: 15, contactImmuneTicks: 15);
                GodsplitterAfterglowSystem.EmitPortal(landedSafe, 210f, awayFromBoss.ToRotation(), maxAge: 34);
                GodsplitterAfterglowSystem.EmitRiftSeam(dashEndPos, landedSafe, 8.5f, 1.0f, 22);
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(landedSafe, awayFromBoss, 2.5f, 20f, 155f, isCyan: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.96f }, landedSafe);
                    EffectDrawing.SpawnGodsplitterBurst(landedSafe, 18, 5f, 18f);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, dashEndPos, -0.30f, 0.86f, 0.14f, owner.HeldItem, 0.90f);
                }

                Projectile.Kill();
                return;
            }

            Projectile.Center = owner.MountedCenter;
            return;
        }

        // =========================================================================
        // РЕЖИМЫ 2 И 3: LASER GRID CAST / GODSPLITTER SEVER
        // =========================================================================
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);

        if (Mode == ModeLaserGridCast)
        {
            owner.velocity *= 0.78f;
            float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
            _sweepAng = MathHelper.Lerp(-2.1f, 2.2f, 1f - MathF.Pow(1f - t, 2.8f));
            if (_age == _totalTicks && !Main.dedServ)
            {
                GodsplitterAfterglowSystem.EmitSlash(owner.MountedCenter, 440f, _aimAngle + _sweepAng * _facing, _facing, 4.15f, _aimAngle + 0.52f * _facing, 0.46f, 0.0f, 0.90f, 32);
                GodsplitterAfterglowSystem.EmitSlash(owner.MountedCenter, 425f, _aimAngle - _sweepAng * _facing, -_facing, 4.15f, _aimAngle - 0.52f * _facing, 0.46f, 1.0f, 0.88f, 32);
            }
        }
        else
        {
            if (_age < 9)
            {
                gp.KeepRiftDashForm(_aimDir, 3);
                owner.velocity = Vector2.Zero;
            }
            else if (_age == 9 && !_didStrike)
            {
                _didStrike = true;
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _endWorld, out Vector2 portalExit);
                _endWorld = portalExit;
                _dashMoveDir = (_startWorld - portalExit).SafeNormalize(-_aimDir);
                _aimAngle = _dashMoveDir.ToRotation();
                _facing = _dashMoveDir.X >= 0f ? 1 : -1;

                float startDanger = SafeCombatPositionFinder.EvaluateDangerScore(_startWorld, owner.width, owner.height);
                Vector2 returnDest = (startDanger < 110f && ProjectileWeavePathfinder.HasUnobstructedRoute(owner, portalExit, _startWorld))
                    ? _startWorld
                    : SafeCombatPositionFinder.FindNearestSafeEscapePoint(owner, _startWorld, minDist: 90f, maxDist: 280f, preferredDir: _dashMoveDir, avoidCenter: _bossCenter, minDistFromAvoid: 340f, requireClearPath: true);

                _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, portalExit, returnDest, 12, 62f);

                GodsplitterAfterglowSystem.EmitSlash(_bossCenter, 560f, _aimAngle + _facing * 1.45f, _facing, 4.55f, _aimAngle + 0.16f * _facing, 0.36f, 0.0f, 0.98f, 36);
                GodsplitterAfterglowSystem.EmitSlash(_bossCenter, 540f, _aimAngle - _facing * 1.45f, -_facing, 4.55f, _aimAngle - 0.16f * _facing, 0.36f, 1.0f, 0.96f, 36);
                GodsplitterAfterglowSystem.EmitDimensionalSeverBlowout(portalExit, _bossCenter, _dashMoveDir, 1.25f);
                GodsplitterAfterglowSystem.SpawnDspLaserGrid(Projectile.GetSource_FromThis(), Projectile.owner, _bossCenter, (int)MathF.Round(Projectile.damage * 3.30f), telegraphTicks: 19, shape: GodsplitterAfterglowSystem.GridShapeOrthogonalSquare, spacingPx: 200f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f, Volume = 1.0f }, _bossCenter);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, DogMagenta, "✦ GODSPLITTER SEVER — DSP GRID! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _bossCenter, -0.38f, 0.88f, 0.16f, owner.HeldItem, 0.96f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_bossCenter, _dashMoveDir, 12.0f, 12f, 14, 1900f));
                    }
                }
            }
            else if (_age <= 20 && _weavePath != null)
            {
                bool isEnd = _age == 20;
                float u = isEnd ? 1f : EaseInDash(MathHelper.Clamp((_age - 9) / 11f, 0f, 1f));
                Vector2 want = ProjectileWeavePathfinder.SamplePath(_weavePath, u);
                Vector2 delta = want - owner.MountedCenter;
                if (delta.LengthSquared() > 1f)
                    _dashMoveDir = Vector2.Normalize(delta);

                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
                gp.KeepRiftDashForm(_dashMoveDir, 3);

                if (!isEnd && _age % 2 == 0 && !Main.dedServ)
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 8, 12f, 44f, _age % 4 == 0 ? DogCyan : DogMagenta, HotCore, 0.87f, 6, 15, 1.30f, coneAngle: (-_dashMoveDir).ToRotation(), coneSpread: 1.5f);

                if (isEnd && !_didReturnWarp)
                {
                    _didReturnWarp = true;
                    if (Projectile.owner == Main.myPlayer)
                        GodsplitterAfterglowSystem.SpawnDspLaserGrid(Projectile.GetSource_FromThis(), Projectile.owner, _bossCenter, (int)MathF.Round(Projectile.damage * 3.30f), telegraphTicks: 19, shape: GodsplitterAfterglowSystem.GridShapeOrthogonalSquareShifted, spacingPx: 200f);
                    gp.KeepCombatProtection(fullImmuneTicks: 15, contactImmuneTicks: 15);
                    GodsplitterAfterglowSystem.EmitPortal(owner.MountedCenter, 175f, _dashMoveDir.ToRotation(), maxAge: 28);
                    GodsplitterAfterglowSystem.EmitDimensionalShockwave(owner.MountedCenter, _dashMoveDir, 3.0f, 20f, 155f, isCyan: true, maxAge: 20);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.34f, Volume = 0.94f }, owner.MountedCenter);
                }
            }
            else
            {
                owner.velocity = Vector2.Zero;
            }
        }

        _enemyInReach = HasEnemyWithinReach(owner.MountedCenter, 460f);

        Vector2 curDir = _dashMoveDir.SafeNormalize(_aimDir);
        float cAng = curDir.ToRotation();
        _facing = curDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        float mainA = Mode == ModeLaserGridCast ? (_aimAngle + _sweepAng * _facing) : cAng;
        float offA = Mode == ModeLaserGridCast ? (_aimAngle - _sweepAng * _facing) : (cAng + (_facing > 0 ? -0.55f : 0.55f));
        float fArm = mainA - MathHelper.PiOver2;
        float bArm = offA - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);
        gp.ReportDualPose(fArm, mainA, _facing < 0, bArm, offA, _facing < 0, scale: 0.43f);
        Projectile.Center = owner.MountedCenter;

        if (_age >= _totalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        // Визуал зависания и рассекающего рывка Dimensional Rift-Walk!
        if (Mode == ModeRiftWalk)
        {
            if (_riftPhase == RiftPhaseHover)
            {
                float rem01 = Math.Clamp(1f - _riftPhaseAge / (float)RiftHoverMaxTicks, 0f, 1f);
                Vector2 pCenter = owner.MountedCenter;

                // Тонкая прицельная направляющая к курсору (показывает линию рассекающего рывка!)
                Vector2 guideEnd = pCenter + _aimDir * 320f;
                Vector2[] gPts = new Vector2[5];
                for (int k = 0; k < 5; k++)
                    gPts[k] = Vector2.Lerp(pCenter + _aimDir * 24f, guideEnd, k / 4f);
                float gPulse = 0.55f + 0.35f * MathF.Sin(time * 22f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(Main.spriteBatch, gPts[0], gPts.AsSpan(1, 4), 10f, VoidIndigo, DogCyan, HotCore, 0.72f * gPulse, 0.65f);

                // Под персонажем — сжигаемая полоска 1.5с готовности рывка!
                EffectDrawing.DrawMeleeChargeBar(
                    Main.spriteBatch, owner.Bottom + new Vector2(0f, 44f), rem01, widthPx: 92f,
                    darkColor: VoidIndigo,
                    fillColor: Color.Lerp(DogMagenta, DogCyan, 0.5f + 0.5f * MathF.Sin(time * 16f)),
                    coreColor: HotCore
                );
                return false;
            }

            if (_riftPhase == RiftPhaseCleaveDash)
            {
                float st = MathHelper.Clamp(_riftPhaseAge / (float)RiftCleaveDashTicks, 0f, 1f);
                float envR = MathF.Min(1f, st * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, st);
                float sweep = MathHelper.Lerp(-1.85f, 2.05f, st);
                EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, owner.MountedCenter, 420f, _aimAngle + sweep * _facing, _facing, 4.25f, _aimAngle + 0.20f * _facing, 0.36f, envR * 0.96f, 0.0f, 1.0f, Projectile.identity * 4.3f);
                EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, owner.MountedCenter, 405f, _aimAngle - sweep * _facing, -_facing, 4.25f, _aimAngle - 0.20f * _facing, 0.36f, envR * 0.94f, 1.0f, 1.0f, Projectile.identity * 9.7f);
                return false;
            }
            return false;
        }

        float t = MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f);
        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);

        if (Mode == ModeLaserGridCast)
        {
            EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, owner.MountedCenter, 440f, _aimAngle + _sweepAng * _facing, _facing, 4.15f, _aimAngle + 0.52f * _facing, 0.46f, env * 0.94f, 0.0f, 1.0f, Projectile.identity * 4.3f);
            EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, owner.MountedCenter, 425f, _aimAngle - _sweepAng * _facing, -_facing, 4.15f, _aimAngle - 0.52f * _facing, 0.46f, env * 0.92f, 1.0f, 1.0f, Projectile.identity * 11.7f);
            return false;
        }

        if (Mode == ModeGodsplitterSever && _age >= 9 && _age <= 20)
        {
            float st = MathHelper.Clamp((_age - 9) / 11f, 0f, 1f);
            float sweep = MathHelper.Lerp(-2.0f, 2.2f, st);
            EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, _bossCenter, 560f, _aimAngle + sweep * _facing, _facing, 4.45f, _aimAngle + 0.14f * _facing, 0.36f, env * 0.96f, 0.0f, 1.0f, Projectile.identity * 6.3f);
            EffectDrawing.DrawGodsplitterRiftSlash(Main.spriteBatch, _bossCenter, 540f, _aimAngle - sweep * _facing, -_facing, 4.45f, _aimAngle - 0.14f * _facing, 0.36f, env * 0.94f, 1.0f, 1.0f, Projectile.identity * 12.1f);
        }

        return false;
    }
}

/// <summary>
/// DSP Assault — Devourer of Gods (Навык 2 Aetherial Godsplitter · 10с · КД 50с · v88_6):
/// - Увеличенный босс-масштаб DoG (`wormScale = 1.34f`) и увеличенные ещё на +25% порталы (`370px * 1.20`)!
/// - Огромный направленный шквал партиклов и `parallaxNeedle` при вылете DoG из 1-го портала (по направлению выхода)
///   и во 2-м портале (по направлению входа) + 0.40с (`24` тика) нарастающие `s_rays` и glow-свечение во 2-м портале при входе DoG!
/// - Две последовательные квадратные решётки (ускоренный цикл `96t`), без `SoundID.Roar` и со значительно поднятым уроном!
/// </summary>
public sealed class GodsplitterDevourerSerpent : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int MaxCycles = 6;            // 6 полноценных циклов (~10.4с) — завершается СТРОГО после последнего рывка червя!
    private const int MaxSafetyTicks = 760;
    private const int CycleLengthTicks = 96;
    private const int SegmentCount = 24;
    private const float PortalHalfSpan = 600f;
    private const float StraightDashSpeed = 98f;
    private const float WormScale = 1.34f;       // Значительно увеличенный размер DoG!
    private const int ExitPortalSurgeMaxTicks = 24; // Ровно 0.40 сек нарастающих rays/glow при входе DoG во 2-й портал!

    private static readonly Color VoidIndigo = new(8, 4, 28);
    private static readonly Color DogMagenta = new(245, 42, 232);
    private static readonly Color DogCyan = new(38, 242, 255);
    private static readonly Color HotCore = new(252, 246, 255);

    private readonly Vector2[] _segPos = new Vector2[SegmentCount];
    private readonly float[] _segAlpha = new float[SegmentCount];

    private bool _inited;
    private int _age;
    private int _cycleCount;
    private bool _cycleActive;
    private int _chompSoundCd;

    private int _calHeadId = -1;
    private int _calBodyId = -1;
    private int _calTailId = -1;
    private bool HasCalamityDoG => _calHeadId > 0 && _calBodyId > 0 && _calTailId > 0;
    private float _segSpacing = 60f;

    private Vector2 _cycleCenter;
    private Vector2 _portalEntry;
    private Vector2 _portalExit;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAng;
    private float _dashTotalDist = PortalHalfSpan * 2f;
    private float _headTravelDist = -9999f;
    private bool _isDashingNow;

    // 0.40с (24 тика) эффект нарастающих rays + glow на 2-м портале при входе DoG!
    private int _exitSurgeAge = 99;
    private bool _exitSurgeStarted;

    private int _fbSlashAge = 99;
    private const int FbSlashMaxAge = 32;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3800;

    public override void SetDefaults()
    {
        Projectile.width = 112;
        Projectile.height = 112;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = MaxSafetyTicks;
    }

    public override bool? CanDamage()
    {
        if (HasCalamityDoG)
            return _isDashingNow ? null : false;
        return (_fbSlashAge >= 1 && _fbSlashAge <= 14) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_inited)
            return false;

        if (!HasCalamityDoG)
        {
            if (_fbSlashAge > 14)
                return false;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _portalEntry, _portalExit, 152f, ref c);
        }

        if (!_isDashingNow)
            return false;

        for (int i = 0; i < SegmentCount; i++)
        {
            if (_segAlpha[i] <= 0.10f)
                continue;
            float rad = i == 0 ? 106f : 78f;
            Vector2 near = Vector2.Clamp(_segPos[i], targetHitbox.TopLeft(), targetHitbox.BottomRight());
            if (Vector2.DistanceSquared(near, _segPos[i]) <= rad * rad)
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= HasCalamityDoG ? 17.0f : 21.0f; // 2× суммарный урон DSP Devourer после -35% базы клинков!
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AetherialGodsplitter>());
        if (!Main.dedServ)
            GodsplitterAfterglowSystem.EmitGodsplitterHitImpact(target.Center, _dashDir, power01: 1.22f, colorBias01: (_cycleCount % 2 == 0) ? 0f : 1f, isCrit: true);
    }

    private void ResolveCalamityTextures()
    {
        _calHeadId = MeleeCrossMod.CalamityNpc("DevourerofGodsHead");
        _calBodyId = MeleeCrossMod.CalamityNpc("DevourerofGodsBody");
        _calTailId = MeleeCrossMod.CalamityNpc("DevourerofGodsTail");

        if (HasCalamityDoG && !Main.dedServ)
        {
            Main.instance.LoadNPC(_calHeadId);
            Main.instance.LoadNPC(_calBodyId);
            Main.instance.LoadNPC(_calTailId);

            Texture2D bodyTex = TextureAssets.Npc[_calBodyId].Value;
            if (bodyTex != null)
            {
                int frames = Math.Max(1, Main.npcFrameCount[_calBodyId]);
                float frameH = bodyTex.Height / (float)frames;
                _segSpacing = Math.Clamp(frameH * 0.64f * WormScale, 44f, 92f);
            }
        }
    }

    private static void SpawnDirectionalPortalJet(Vector2 portalWorld, Vector2 jetDir, int count, float minSpeed, float maxSpeed, float coneHalfRad = 0.64f)
    {
        if (Main.dedServ || count <= 0)
            return;

        float baseAng = jetDir.SafeNormalize(Vector2.UnitX).ToRotation();
        Vector2 perp = new Vector2(-jetDir.Y, jetDir.X);
        for (int k = 0; k < count; k++)
        {
            float ang = baseAng + Main.rand.NextFloat(-coneHalfRad, coneHalfRad);
            Vector2 vDir = ang.ToRotationVector2();
            float spd = Main.rand.NextFloat(minSpeed, maxSpeed);
            Vector2 pos = portalWorld + perp * Main.rand.NextFloat(-48f, 48f) + jetDir * Main.rand.NextFloat(-12f, 22f);
            ParticleSystemStyle st = (k % 4) switch
            {
                0 => EffectDrawing.GodsplitterMagentaShardParticle,
                1 => EffectDrawing.GodsplitterCyanShardParticle,
                2 => EffectDrawing.GodsplitterRiftNeedleParticle,
                _ => EffectDrawing.GodsplitterVoidOrbParticle
            };
            ParticleSystem.Spawn(st, pos, vDir * spd, Main.rand.NextFloat(0.88f, 1.75f), Main.rand.Next(16, 28));
        }
    }

    private void EatHostileProjectilesNear(Vector2 center, float radius)
    {
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0 || p.whoAmI == Projectile.whoAmI)
                continue;

            Vector2 near = Vector2.Clamp(center, p.Hitbox.TopLeft(), p.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, center) <= rSq)
            {
                Vector2 eatPos = p.Center;
                p.active = false;
                p.Kill();

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnGodsplitterBurst(eatPos, 7, 4f, 13f);
                    EffectDrawing.SpawnParallaxNeedleWave(eatPos, 6, 8f, 26f, DogCyan, HotCore, 0.88f, 6, 14, 1.08f);
                    if (_chompSoundCd <= 0)
                    {
                        _chompSoundCd = 7;
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.50f }, eatPos);
                    }
                }
            }
        }
    }

    private void BeginCyclePortalsAndSquareGrid(Vector2 targetCenter)
    {
        _cycleCount++;
        _cycleCenter = targetCenter;

        float baseAng = (_cycleCount % 4) switch
        {
            1 => -0.58f,
            2 => 0.58f + MathHelper.Pi,
            3 => 0.42f,
            _ => -0.42f + MathHelper.Pi
        };
        float ang = baseAng + Main.rand.NextFloat(-0.22f, 0.22f);
        _dashDir = ang.ToRotationVector2();
        _dashAng = ang;
        _portalEntry = targetCenter - _dashDir * PortalHalfSpan;
        _portalExit = targetCenter + _dashDir * PortalHalfSpan;
        _dashTotalDist = PortalHalfSpan * 2f;
        _isDashingNow = false;
        _headTravelDist = -9999f;
        _exitSurgeStarted = false;
        _exitSurgeAge = 99;

        // 1. Парные порталы по обе стороны от цели — увеличены ещё на +25% (295 -> 370px)!
        GodsplitterAfterglowSystem.EmitPortal(_portalEntry, 370f, _dashAng, maxAge: 58);
        GodsplitterAfterglowSystem.EmitPortal(_portalExit, 370f, _dashAng + MathHelper.Pi, maxAge: 68);

        // 2. Циановый прицельный луч + 1-я квадратная решётка (усиленный урон!)
        if (Projectile.owner == Main.myPlayer)
        {
            GodsplitterAfterglowSystem.SpawnPortalTrackingBeam(
                Projectile.GetSource_FromThis(), Projectile.owner, _portalEntry, targetCenter,
                (int)MathF.Round(Projectile.damage * 7.70f), telegraphTicks: 10
            );
            GodsplitterAfterglowSystem.SpawnDspLaserGrid(
                Projectile.GetSource_FromThis(), Projectile.owner, _cycleCenter,
                (int)MathF.Round(Projectile.damage * 9.10f), telegraphTicks: 19,
                shape: GodsplitterAfterglowSystem.GridShapeOrthogonalSquare, spacingPx: 200f
            );
        }
    }

    private void LaunchStraightLineDoG()
    {
        Projectile.ResetLocalNPCHitImmunity();

        // ОГРОМНЫЙ НАПРАВЛЕННЫЙ ВЫБРОС ПАРТИКЛОВ И ИГЛ ИЗ 1-ГО ПОРТАЛА ПО НАПРАВЛЕНИЮ ВЫХОДА!
        SpawnDirectionalPortalJet(_portalEntry, _dashDir, count: 40, minSpeed: 12f, maxSpeed: 34f, coneHalfRad: 0.68f);
        GodsplitterAfterglowSystem.EmitDimensionalShockwave(_portalEntry, _dashDir, driftSpeed: 5.5f, startRad: 32f, endRad: 245f, isCyan: false, maxAge: 24);
        GodsplitterAfterglowSystem.EmitDimensionalShockwave(_portalEntry + _dashDir * 24f, _dashDir, driftSpeed: 8.0f, startRad: 22f, endRad: 175f, isCyan: true, maxAge: 20);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(_portalEntry, 32, 16f, 66f, DogMagenta, HotCore, 0.87f, 8, 20, 1.54f, coneAngle: _dashAng, coneSpread: 1.18f);
            EffectDrawing.SpawnParallaxNeedleWave(_portalEntry, 24, 14f, 58f, DogCyan, HotCore, 0.87f, 8, 19, 1.44f, coneAngle: _dashAng, coneSpread: 1.28f);
        }

        if (!HasCalamityDoG)
        {
            _fbSlashAge = 0;
            _exitSurgeStarted = true;
            _exitSurgeAge = 0;
            Projectile.Center = _cycleCenter;
            GodsplitterAfterglowSystem.EmitRiftSeam(_portalEntry, _portalExit, widthPx: 28f, colorBias01: (_cycleCount % 2 == 0) ? 0f : 1f, maxAge: 32);
            GodsplitterAfterglowSystem.EmitDimensionalSeverBlowout(_portalEntry, _cycleCenter, _dashDir, power01: 1.32f);
            GodsplitterAfterglowSystem.EmitSlash(_cycleCenter, 580f, _dashAng + 1.35f, 1, 4.35f, _dashAng, 0.30f, (_cycleCount % 2 == 0) ? 0f : 1f, 0.98f, 34);
            SpawnDirectionalPortalJet(_portalExit, _dashDir, count: 36, minSpeed: 12f, maxSpeed: 32f, coneHalfRad: 0.65f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 1.0f }, _cycleCenter);
            return;
        }

        _isDashingNow = true;
        _headTravelDist = 0f;
        Projectile.Center = _portalEntry;
        Projectile.velocity = _dashDir * StraightDashSpeed;
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f, Volume = 0.96f }, _portalEntry);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        NPC? tgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 2600f)
                   ?? CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2600f);
        Vector2 liveCenter = tgt != null ? tgt.Center : owner.MountedCenter;

        if (!_inited)
        {
            _inited = true;
            ResolveCalamityTextures();
            Projectile.timeLeft = MaxSafetyTicks;
        }

        _age++;
        _fbSlashAge++;
        if (_chompSoundCd > 0) _chompSoundCd--;

        // Тикаем 0.40с (24 тика) эффект нарастающих rays/glow и потока партиклов во 2-м портале при входе DoG!
        if (_exitSurgeStarted && _exitSurgeAge < ExitPortalSurgeMaxTicks)
        {
            _exitSurgeAge++;
            float sp = _exitSurgeAge / (float)ExitPortalSurgeMaxTicks;

            // Непрерывный мощный поток партиклов ПО НАПРАВЛЕНИЮ ВХОДА сквозь 2-й портал!
            SpawnDirectionalPortalJet(_portalExit, _dashDir, count: 6, minSpeed: 11f, maxSpeed: 30f, coneHalfRad: 0.66f);
            if (_exitSurgeAge % 2 == 0 && !Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    _portalExit, 12, 14f, 58f,
                    (_exitSurgeAge % 4 == 0) ? DogCyan : DogMagenta, HotCore,
                    0.87f, 7, 18, 1.38f + sp * 0.35f, coneAngle: _dashAng, coneSpread: 1.18f
                );
            }

            if (_exitSurgeAge == 1 || _exitSurgeAge == 11)
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(_portalExit, _dashDir, driftSpeed: 4.5f, startRad: 28f, endRad: 215f, isCyan: _exitSurgeAge == 11, maxAge: 20);

            // Финальный пик поглощения в конце 0.40с!
            if (_exitSurgeAge == ExitPortalSurgeMaxTicks)
            {
                SpawnDirectionalPortalJet(_portalExit, _dashDir, count: 28, minSpeed: 14f, maxSpeed: 34f, coneHalfRad: 0.78f);
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(_portalExit, _dashDir, driftSpeed: 6.0f, startRad: 34f, endRad: 265f, isCyan: false, maxAge: 22);
                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(_portalExit, 24, 15f, 64f, DogCyan, HotCore, 0.87f, 8, 20, 1.54f, coneAngle: _dashAng, coneSpread: 1.30f);
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.82f }, _portalExit);
                }
            }
        }

        int cycleTick = (_age - 1) % CycleLengthTicks; // 0..95

        // Стартуем ровно MaxCycles (6) полноценных циклов — никаких фантомных рывков после последнего!
        if (cycleTick == 0)
        {
            if (_cycleCount < MaxCycles)
            {
                _cycleActive = true;
                BeginCyclePortalsAndSquareGrid(liveCenter);
            }
            else
            {
                _cycleActive = false;
            }
        }

        if (_cycleActive && cycleTick == 9)
            LaunchStraightLineDoG();

        if (_cycleActive && cycleTick == 13 && Projectile.owner == Main.myPlayer)
        {
            GodsplitterAfterglowSystem.SpawnDspLaserGrid(
                Projectile.GetSource_FromThis(), Projectile.owner, _cycleCenter,
                (int)MathF.Round(Projectile.damage * 9.10f), telegraphTicks: 19,
                shape: GodsplitterAfterglowSystem.GridShapeOrthogonalSquareShifted, spacingPx: 200f
            );
        }

        // Удерживаем жизнь прожектайла, пока ВСЕ 6 циклов, последний рывок червя и 0.40с вспышка 2-го портала не завершатся до конца!
        bool finalBusy = _cycleCount < MaxCycles
            || _isDashingNow
            || (_exitSurgeStarted && _exitSurgeAge < ExitPortalSurgeMaxTicks)
            || (!HasCalamityDoG && _fbSlashAge <= FbSlashMaxAge);

        if (finalBusy && _age < MaxSafetyTicks)
            Projectile.timeLeft = 20;
        else if (!finalBusy)
            Projectile.Kill();

        if (!HasCalamityDoG)
        {
            if (_fbSlashAge <= 16)
            {
                for (int s = 0; s <= 7; s++)
                    EatHostileProjectilesNear(Vector2.Lerp(_portalEntry, _portalExit, s / 7f), 115f);
            }
            return;
        }

        if (_isDashingNow)
        {
            _headTravelDist += StraightDashSpeed;
            Projectile.Center = _portalEntry + _dashDir * Math.Clamp(_headTravelDist, 0f, _dashTotalDist);

            bool anyVisible = false;
            for (int i = 0; i < SegmentCount; i++)
            {
                float dSeg = _headTravelDist - i * _segSpacing;
                _segPos[i] = _portalEntry + _dashDir * dSeg;

                if (dSeg < -18f || dSeg > _dashTotalDist + 18f)
                {
                    _segAlpha[i] = 0f;
                }
                else
                {
                    float inFade = Math.Clamp((dSeg + 18f) / 68f, 0f, 1f);
                    float outFade = Math.Clamp(((_dashTotalDist + 18f) - dSeg) / 68f, 0f, 1f);
                    _segAlpha[i] = MathF.Min(inFade, outFade);
                    if (_segAlpha[i] > 0.02f)
                        anyVisible = true;
                }
            }

            // Пока тело DoG продолжает выходить из 1-го портала -> бьёт непрерывный направленный поток партиклов по направлению выхода!
            float bodyLen = (SegmentCount - 1) * _segSpacing;
            if (_headTravelDist > 0f && _headTravelDist < bodyLen)
            {
                SpawnDirectionalPortalJet(_portalEntry, _dashDir, count: 6, minSpeed: 10f, maxSpeed: 28f, coneHalfRad: 0.62f);
                if (_age % 2 == 0 && !Main.dedServ)
                    EffectDrawing.SpawnParallaxNeedleWave(_portalEntry, 10, 14f, 54f, (_age % 4 == 0) ? DogCyan : DogMagenta, HotCore, 0.87f, 7, 17, 1.36f, coneAngle: _dashAng, coneSpread: 1.15f);
            }

            // Пока голова летит между порталами -> жвалы пожирают снаряды (увеличенный радиус под крупного DoG!)
            if (_headTravelDist >= 0f && _headTravelDist <= _dashTotalDist)
            {
                Vector2 jawPos = _segPos[0] + _dashDir * 36f;
                EatHostileProjectilesNear(jawPos, 148f);
                EatHostileProjectilesNear(jawPos - _dashDir * 48f, 132f);

                if (!Main.dedServ)
                {
                    Lighting.AddLight(_segPos[0], new Vector3(1.0f, 0.28f, 0.92f));
                    for (int k = 0; k < 3; k++)
                    {
                        ParticleSystem.Spawn(
                            k % 2 == 0 ? EffectDrawing.GodsplitterMagentaShardParticle : EffectDrawing.GodsplitterCyanShardParticle,
                            _segPos[0] + Main.rand.NextVector2Circular(34f, 34f),
                            -_dashDir * Main.rand.NextFloat(5f, 14f) + Main.rand.NextVector2Circular(4f, 4f),
                            Main.rand.NextFloat(0.85f, 1.55f), 18
                        );
                    }
                }
            }

            // Момент входа DoG во 2-й портал -> запускаем 0.40с (24 тика) нарастающие rays + glow + направленный выброс партиклов!
            if (!_exitSurgeStarted && _headTravelDist >= _dashTotalDist - 60f)
            {
                _exitSurgeStarted = true;
                _exitSurgeAge = 0;
            }

            if (!anyVisible && _headTravelDist > _dashTotalDist + bodyLen + 40f)
                _isDashingNow = false;
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && _inited)
            EffectDrawing.SpawnGodsplitterBurst(_cycleCenter, 20, 5f, 18f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_inited)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // 0. Нарастающие `rays` и сияющий `glow` во 2-м портале (0.40с / 24 тика) пока DoG входит в него!
        if (_exitSurgeStarted && _exitSurgeAge <= ExitPortalSurgeMaxTicks)
        {
            float sp = Math.Clamp(_exitSurgeAge / (float)ExitPortalSurgeMaxTicks, 0f, 1f);
            // Плавно нарастает 0 -> 1 до ~0.82, затем ярчайший пик и быстрый чистый спад в последние 4 тика!
            float ramp = sp < 0.82f ? MathF.Pow(sp / 0.82f, 1.25f) : (1f - (sp - 0.82f) / 0.18f);
            float intensity = Math.Clamp(0.28f + 0.88f * ramp, 0f, 1.16f);
            Vector2 exitScr = _portalExit - Main.screenPosition;

            // Мягкий нарастающий glow-ореол
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float bloomScale = MathHelper.Lerp(0.85f, 2.35f, sp);
            sb.Draw(bloom, exitScr, null, EffectDrawing.Emission(DogMagenta, 0.72f * intensity), 0f, bloom.Size() * 0.5f, bloomScale, SpriteEffects.None, 0f);
            sb.Draw(bloom, exitScr, null, EffectDrawing.Emission(DogCyan, 0.55f * intensity), 0f, bloom.Size() * 0.5f, bloomScale * 0.72f, SpriteEffects.None, 0f);

            // Нарастающие двойные встречные s_rays (Маджента + Циан) прямо в сердце 2-го портала!
            float rayRad = MathHelper.Lerp(140f, 435f, MathF.Pow(sp, 0.85f));
            EffectDrawing.DrawSapphireRays(sb, exitScr, rayRad, time * 7.8f + Projectile.identity, VoidIndigo, DogMagenta, HotCore, 1.08f * intensity, 1.72f, 0.20f);
            EffectDrawing.DrawSapphireRays(sb, exitScr, rayRad * 0.76f, -time * 9.2f - Projectile.identity, VoidIndigo, DogCyan, HotCore, 0.96f * intensity, 1.58f, 0.18f);

            // Резкая пронзительная вспышка CrossFlare вдоль оси входа!
            EffectDrawing.DrawSharpCrossFlare(exitScr, _dashAng, 0.18f, MathHelper.Lerp(180f, 480f, sp), MathHelper.Lerp(10f, 24f, sp), VoidIndigo, DogCyan, HotCore, 0.96f * intensity, 0.48f);
        }

        if (!HasCalamityDoG)
        {
            if (_fbSlashAge <= FbSlashMaxAge)
            {
                float p = Math.Clamp(_fbSlashAge / (float)FbSlashMaxAge, 0f, 1f);
                float fade = MathF.Pow(1f - p, 1.35f);
                Vector2 mid = (_portalEntry + _portalExit) * 0.5f;
                Vector2[] halfA = new Vector2[7];
                Vector2[] halfB = new Vector2[7];
                for (int i = 0; i < 7; i++)
                {
                    float u = i / 6f;
                    halfA[i] = Vector2.Lerp(mid, _portalEntry, u);
                    halfB[i] = Vector2.Lerp(mid, _portalExit, u);
                }
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), 86f * fade, VoidIndigo, DogMagenta, HotCore, 0.94f * fade, 0.65f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), 86f * fade, VoidIndigo, DogMagenta, HotCore, 0.94f * fade, 0.65f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 6), 30f * fade, DogCyan, HotCore, HotCore, 0.98f * fade, 0.85f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 6), 30f * fade, DogCyan, HotCore, HotCore, 0.98f * fade, 0.85f);
            }
            return false;
        }

        if (!_isDashingNow)
            return false;

        Texture2D? headTex = TextureAssets.Npc[_calHeadId].Value;
        Texture2D? bodyTex = TextureAssets.Npc[_calBodyId].Value;
        Texture2D? tailTex = TextureAssets.Npc[_calTailId].Value;
        if (headTex == null || bodyTex == null || tailTex == null)
            return false;

        int headFrames = Math.Max(1, Main.npcFrameCount[_calHeadId]);
        int bodyFrames = Math.Max(1, Main.npcFrameCount[_calBodyId]);
        int tailFrames = Math.Max(1, Main.npcFrameCount[_calTailId]);
        Rectangle headRect = new(0, 0, headTex.Width, headTex.Height / headFrames);
        Rectangle bodyRect = new(0, 0, bodyTex.Width, bodyTex.Height / bodyFrames);
        Rectangle tailRect = new(0, 0, tailTex.Width, tailTex.Height / tailFrames);
        Vector2 headOrig = new(headRect.Width * 0.5f, headRect.Height * 0.5f);
        Vector2 bodyOrig = new(bodyRect.Width * 0.5f, bodyRect.Height * 0.5f);
        Vector2 tailOrig = new(tailRect.Width * 0.5f, tailRect.Height * 0.5f);

        float drawRot = _dashAng + MathHelper.PiOver2;

        // 1. Скоростной мощный космический трейл под увеличенного DoG
        Vector2 visStart = _portalEntry + _dashDir * Math.Clamp(_headTravelDist, 0f, _dashTotalDist);
        Vector2 visEnd = _portalEntry + _dashDir * Math.Clamp(_headTravelDist - (SegmentCount - 1) * _segSpacing, 0f, _dashTotalDist);
        if (Vector2.DistanceSquared(visStart, visEnd) > 36f)
        {
            Vector2[] tPts = new Vector2[6];
            for (int k = 0; k < 6; k++)
                tPts[k] = Vector2.Lerp(visStart, visEnd, k / 5f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tPts[0], tPts.AsSpan(1, 5), 112f, VoidIndigo, DogMagenta, DogCyan, 0.62f, 0.56f);
        }

        // 2. Сегменты увеличенного настоящего Calamity DoG (`WormScale = 1.34f`)
        for (int i = SegmentCount - 1; i >= 0; i--)
        {
            float a = _segAlpha[i];
            if (a <= 0.02f)
                continue;

            Texture2D tex = i == 0 ? headTex : (i == SegmentCount - 1 ? tailTex : bodyTex);
            Rectangle rect = i == 0 ? headRect : (i == SegmentCount - 1 ? tailRect : bodyRect);
            Vector2 orig = i == 0 ? headOrig : (i == SegmentCount - 1 ? tailOrig : bodyOrig);
            Vector2 scr = _segPos[i] - Main.screenPosition;

            Color auraTint = (i % 2 == 0) ? DogMagenta : DogCyan;
            sb.Draw(tex, scr, rect, EffectDrawing.Emission(auraTint, 0.46f * a), drawRot, orig, WormScale * 1.08f, SpriteEffects.None, 0f);
            sb.Draw(tex, scr, rect, Color.White * (0.98f * a), drawRot, orig, WormScale, SpriteEffects.None, 0f);
        }

        // 3. Ослепительный пронзающий блик на жвалах крупного DoG
        if (_segAlpha[0] > 0.15f)
        {
            Vector2 mouthScr = (_segPos[0] + _dashDir * 38f) - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, mouthScr, 165f * _segAlpha[0], time * 7.2f, VoidIndigo, DogCyan, HotCore, 0.78f * _segAlpha[0], 1.58f, 0.16f);
            EffectDrawing.DrawSharpCrossFlare(mouthScr, _dashAng, 0.18f, 310f * _segAlpha[0], 18f, VoidIndigo, DogMagenta, HotCore, 0.92f * _segAlpha[0], 0.25f);
        }

        return false;
    }
}

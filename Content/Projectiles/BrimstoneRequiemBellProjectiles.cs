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
/// Самонаводящийся серный уголь, срывающийся с кадила при обратном взмахе комбо (Шаг 2).
/// </summary>
public sealed class BrimstoneCinderOrb : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private const int TrailCap = 12;
    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 26;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 150;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.72f * (1f + BrimstoneResonanceGlobalNPC.GetStacks(target) * 0.06f);
        modifiers.ArmorPenetration += 68;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        BrimstoneResonanceGlobalNPC.ApplyResonance(target, 1);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.0f, sourceClass: DamageClass.Melee);
        if (!Main.dedServ)
            BrimstoneRequiemAfterglowSystem.EmitHitImpact(target.Center, Projectile.velocity, 0.62f, hit.Crit);
    }

    private static NPC? FindClosestHomingTarget(Vector2 fromWorld, float maxRangePx)
    {
        NPC? best = null;
        float bestDistSq = maxRangePx * maxRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, n.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = n;
            }
        }
        return best;
    }

    public override void AI()
    {
        _age++;
        if (_age >= 4)
        {
            NPC? tgt = FindClosestHomingTarget(Projectile.Center, 2200f)
                ?? CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 2400f);
            if (tgt != null)
            {
                float homingSpeed = MathHelper.Lerp(18f, 26f, Math.Clamp((_age - 4) / 24f, 0f, 1f));
                Vector2 desiredDir = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Vector2 curDir = Projectile.velocity.SafeNormalize(desiredDir);
                float turnRate = MathHelper.Lerp(0.16f, 0.30f, Math.Clamp((_age - 4) / 30f, 0f, 1f));
                Vector2 newDir = Vector2.Lerp(curDir, desiredDir, turnRate).SafeNormalize(desiredDir);
                Projectile.velocity = newDir * homingSpeed;
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 3 == 0)
            ParticleSystem.Spawn(EffectDrawing.BrimstoneFlameEmberParticle, Projectile.Center, -Projectile.velocity * 0.12f, 0.72f, 12);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 18f, CharBlack, BrimRed, EmberOrange, 0.88f, 0.62f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 7.5f, EmberOrange, CoreWhite, CoreWhite, 0.96f, 0.85f);
        }

        Vector2 scr = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(BrimRed, 0.90f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(CoreWhite, 0.95f), 0f, bloom.Size() * 0.5f, 14f / bloom.Width, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// ЛКМ — **3-шаговое Инерционное Маятниковое Комбо-Кадило (`BrimstoneBellComboHoldout` v93_3)**:
/// - Цепь уменьшена на **-30%** (`linkScale: 0.64f`) в тёплом багрово-железном тоне корпуса колокола!
/// </summary>
public sealed class BrimstoneBellComboHoldout : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(12, (int)Projectile.ai[2]);
    private bool IsSlamFinale => ComboStep == 2;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _totalSpan;
    private float _bellAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.48f;
    private bool _didTollOnHit;
    private bool _didSecondTick;
    private bool _didFinaleSlam;

    private float ReachPx => ComboStep switch { 0 => 395f, 1 => 425f, _ => 475f };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsSlamFinale ? 18f : 44f);

    private Vector2 ComputeBellWorldPos(Player owner)
    {
        Vector2 pivot = GetPivot(owner);
        float la = _bellAng - _planeRot;
        float t = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float whipExtend = MathHelper.Lerp(0.62f, 0.90f, MathF.Sin(t * MathHelper.Pi));
        float r = ReachPx * whipExtend;
        return pivot + new Vector2(MathF.Cos(la) * r, MathF.Sin(la) * r * _scaleY).RotatedBy(_planeRot);
    }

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
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.12f && t <= 0.90f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsSlamFinale)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.18f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float stepMult = ComboStep switch { 0 => 1.15f, 1 => 1.25f, _ => _didSecondTick ? 1.85f : 1.05f };
        float resMult = 1f + BrimstoneResonanceGlobalNPC.GetStacks(target) * 0.06f;
        modifiers.SourceDamage *= stepMult * resMult;
        modifiers.ArmorPenetration += IsSlamFinale ? 88 : 64;
        if (IsSlamFinale && _didSecondTick)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        BrimstoneResonanceGlobalNPC.ApplyResonance(target, IsSlamFinale ? 2 : 1);

        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<BrimstoneRequiemBellPlayer>().TriggerBellHitFlash(12f);

        if (!_didTollOnHit && owner.active)
        {
            _didTollOnHit = true;
            float tollRad = ComboStep switch { 0 => 240f, 1 => 280f, _ => 340f };
            int tollDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.55f));
            BrimstoneRequiemAfterglowSystem.TriggerResonantTollPulse(
                owner, target.Center, tollRad, tollDmg, Projectile.knockBack * 0.8f,
                isOverdrive: IsSlamFinale, allowChainAnchor: true
            );
            EffectDrawing.PlayCathedralBellTollSound(target.Center, pitchShift: ComboStep * 0.08f, volume: 0.88f, isHeavy: IsSlamFinale);
        }

        if (!Main.dedServ)
            BrimstoneRequiemAfterglowSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(_aimDir), IsSlamFinale ? 1.05f : 0.72f, hit.Crit);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<BrimstoneRequiemBellPlayer>().RecordComboExitAngle(_bellAng);
    }

    private static float HeavyPendulumEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t < 0.42f
            ? (t / 0.42f) * (t / 0.42f) * 0.28f
            : 0.28f + (1f - MathF.Pow(1f - (t - 0.42f) / 0.58f, 2.7f)) * 0.72f;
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
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.18f * _facing;
                    _scaleY = 0.44f;
                    _startAng = _aimAngle - 2.25f * _facing;
                    _totalSpan = 4.55f;
                    break;
                case 1:
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.28f * _facing;
                    _scaleY = 0.48f;
                    _startAng = _aimAngle + 2.30f * _facing;
                    _totalSpan = 4.70f;
                    if (Projectile.owner == Main.myPlayer)
                    {
                        for (int k = -1; k <= 1; k++)
                        {
                            Vector2 cDir = _aimDir.RotatedBy(k * 0.26f);
                            Projectile.NewProjectile(
                                Projectile.GetSource_FromThis(),
                                owner.MountedCenter + cDir * 36f,
                                cDir * 19f,
                                ModContent.ProjectileType<BrimstoneCinderOrb>(),
                                Projectile.damage,
                                Projectile.knockBack * 0.5f,
                                Projectile.owner
                            );
                        }
                    }
                    break;
                default:
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.12f * _facing;
                    _scaleY = 0.52f;
                    _startAng = _aimAngle - 2.50f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.08f;
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => -0.26f, 1 => -0.18f, _ => -0.38f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.94f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float ease = HeavyPendulumEase(t);
        _sweptRad = _totalSpan * ease;
        _bellAng = _startAng + _swingDir * _sweptRad;

        Vector2 bellPos = ComputeBellWorldPos(owner);
        float toBellAng = (bellPos - owner.MountedCenter).ToRotation();
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, toBellAng - MathHelper.PiOver2);

        if (Projectile.owner == Main.myPlayer && t >= 0.16f && t <= 0.90f)
        {
            int ancType = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile ap = Main.projectile[i];
                if (ap.active && ap.owner == Projectile.owner && ap.type == ancType
                    && Vector2.DistanceSquared(ap.Center, bellPos) <= 125f * 125f
                    && ap.ModProjectile is BrimstoneTollingAnchorBell bell)
                {
                    bell.TriggerChainToll(owner);
                }
            }
        }

        if (IsSlamFinale && !_didSecondTick && t >= 0.46f)
        {
            _didSecondTick = true;
            Projectile.ResetLocalNPCHitImmunity();
        }

        if (IsSlamFinale && !_didFinaleSlam && t >= 0.68f)
        {
            _didFinaleSlam = true;
            Vector2 slamSpot = owner.MountedCenter + _aimDir * (ReachPx * 0.72f);
            int slamDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.45f));
            BrimstoneRequiemAfterglowSystem.TriggerResonantTollPulse(
                owner, slamSpot, 410f, slamDmg, Projectile.knockBack * 1.4f,
                isOverdrive: true, allowChainAnchor: true, applyCrit: true
            );
            BrimstoneRequiemAfterglowSystem.EmitBrimstonePillar(slamSpot + new Vector2(0f, 36f), 118f, 520f, 24);
            EffectDrawing.PlayCathedralBellTollSound(slamSpot, pitchShift: -0.22f, volume: 1.0f, isHeavy: true);
            if (!Main.dedServ && Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, slamSpot, -0.26f, 0.88f, 0.14f, owner.HeldItem, 0.88f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(slamSpot, Vector2.UnitY, 9.5f, 12f, 10, 1800f));
            }
        }

        if (!Main.dedServ && _age % 2 == 0)
        {
            Lighting.AddLight(bellPos, new Vector3(1.0f, 0.22f, 0.24f));
            ParticleSystem.Spawn(
                _age % 4 == 0 ? EffectDrawing.BrimstoneAshParticle : EffectDrawing.BrimstoneFlameEmberParticle,
                bellPos + Main.rand.NextVector2Circular(16f, 16f),
                Main.rand.NextVector2Circular(3.5f, 3.5f), Main.rand.NextFloat(0.65f, 1.25f), 16
            );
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
        float env = MathF.Min(1f, t * 5.0f) * (1f - Math.Clamp((t - 0.74f) / 0.26f, 0f, 1f));
        float sweptVis = Math.Clamp((_sweptRad - 0.12f) / 0.36f, 0f, 1f);

        Vector2 pivot = GetPivot(owner);
        if (sweptVis > 0.02f && env > 0.02f)
        {
            float maxArc = IsSlamFinale ? 5.95f : 4.75f;
            float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.35f, maxArc);
            EffectDrawing.DrawBrimstoneRequiemSlash(
                sb, pivot, ReachPx, _bellAng, _swingDir,
                dynArc, _planeRot, _scaleY, env * sweptVis * 0.98f,
                IsSlamFinale ? 1.0f : 0.82f, Projectile.identity * 4.3f + ComboStep * 7.1f
            );
        }

        Vector2 bellPos = ComputeBellWorldPos(owner);
        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, (bellPos - owner.MountedCenter).ToRotation() - MathHelper.PiOver2);
        Vector2 toBell = bellPos - handWorld;
        Vector2 perp = new Vector2(-toBell.Y, toBell.X).SafeNormalize(Vector2.UnitY);
        Vector2 whipSag = perp * (-_swingDir * MathF.Min(42f, toBell.Length() * 0.14f) * (1f - t * 0.4f));

        EffectDrawing.DrawBrimstoneSpikedChain(sb, handWorld, bellPos, whipSag, linkScale: 0.64f, opacity: 1.0f);

        Texture2D handleTex = EffectDrawing.Texture(BrimstoneRequiemBell.HandleAssetPath).Value;
        float hRot = toBell.ToRotation() + MathHelper.PiOver4;
        sb.Draw(handleTex, handWorld - Main.screenPosition, null, Color.White, hRot, handleTex.Size() * 0.5f, 0.38f, SpriteEffects.None, 0f);

        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Vector2 hOrig = headTex.Size() * 0.5f;
        Vector2 bScr = bellPos - Main.screenPosition;
        float bellDrawRot = toBell.ToRotation() - MathHelper.PiOver2;
        float bScale = IsSlamFinale ? 0.44f : 0.38f;

        sb.Draw(headTex, bScr, null, Color.White, bellDrawRot, hOrig, bScale, SpriteEffects.None, 0f);
        sb.Draw(headGlow, bScr, null, EffectDrawing.Emission(BrimRed, 2.0f), bellDrawRot, hOrig, bScale, SpriteEffects.None, 0f);
        sb.Draw(headGlow, bScr, null, EffectDrawing.Emission(EmberOrange, 0.95f), bellDrawRot, hOrig, bScale, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(bScr, toBell.ToRotation(), 0.18f, (IsSlamFinale ? 210f : 155f) * env, IsSlamFinale ? 13f : 10f, CharBlack, BrimRed, CoreWhite, 0.92f * env, 0.52f);
        return false;
    }
}

/// <summary>
/// УЛУЧШЕННЫЙ НАВЫК 1 — **Tolling Bell (`BrimstoneTollingAnchorBell` v93_3)**:
/// - До 3 шт., КД 18с, 0с между бросками, длительность 9с, мин. дистанция **350px**;
/// - Яркое красное фонарное свечение + заметный 340px шейдер под фонарём + живой разлом с густым туманом **ПОВЕРХ цепи**;
/// - При ударе (или `Bell Warp` телепорте на фонарь): заметный 2D красный `400px` shockwave + Primordial Flame + цепная активация
///   всех задетых фонарей + лучи сверху по всем врагам + мощная визуальная отдача и дым!
/// </summary>
public sealed class BrimstoneTollingAnchorBell : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private const int LifeTicks = 9 * 60;
    private const float ShockwaveRadiusPx = 500f; // +100px shockwave!
    private const int ChainInternalCdTicks = 44;

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color HotCrimson = new(255, 78, 52);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private Vector2 _targetPos;
    private bool _inited;
    private bool _anchored;
    private int _age;
    private int _chainCdTicks;
    private int _pendingChainDelay = -1;
    private int _tollFlashTicks;
    private float _swayAngle;
    private float _swayVel;
    private Vector2 _recoilOffset;
    private float _seed;

    public Vector2 TargetAnchorPos => _inited ? _targetPos : Projectile.Center;
    public float ShroudVis01 => _anchored ? Math.Clamp(_age / 10f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f) : 0f;
    public float TollPulse01 => Math.Clamp(_tollFlashTicks / 26f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;

    public override void SetDefaults()
    {
        Projectile.width = 78;
        Projectile.height = 78;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
        Projectile.timeLeft = LifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => !_anchored ? null : false;

    public void QueueChainActivation(int delayTicks = 6)
    {
        if (!_anchored || _chainCdTicks > 0)
            return;
        if (delayTicks <= 0)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
                TriggerChainToll(owner);
            return;
        }
        if (_pendingChainDelay < 0 || delayTicks < _pendingChainDelay)
            _pendingChainDelay = delayTicks;
    }

    public void TriggerChainToll(Player owner, bool bypassCd = false)
    {
        if (!bypassCd && (!_anchored || _chainCdTicks > 0))
            return;

        _chainCdTicks = ChainInternalCdTicks;
        _pendingChainDelay = -1;
        _tollFlashTicks = 28;
        _swayVel = (_swayAngle >= 0f ? -1f : 1f) * Main.rand.NextFloat(0.26f, 0.36f);
        _recoilOffset = Main.rand.NextVector2CircularEdge(10f, 8f);

        // 1. Заметный 2D красный прозрачный 400px shockwave + Primordial Flame + активация всех задетых фонарей!
        int waveDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.15f));
        BrimstoneRequiemAfterglowSystem.TriggerResonantTollPulse(
            owner, Projectile.Center, ShockwaveRadiusPx, waveDmg, Projectile.knockBack * 1.4f,
            isOverdrive: true, allowChainAnchor: true, ignoreAnchorProjIdx: Projectile.whoAmI,
            applyCrit: true, isTransparent: true, pfStacksOnHit: 5
        );
        BrimstoneRequiemAfterglowSystem.EmitTollWave(Projectile.Center, ShockwaveRadiusPx * 0.65f, isOverdrive: true, maxAge: 20, isTransparent: true);

        // 2. Мощный луч сверху по ВСЕМ врагам (+4 стака Primordial Flame)!
        int beamDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.90f));
        BrimstoneRequiemAfterglowSystem.StrikeAllEnemiesWithOverheadBeam(
            owner, Projectile.Center, minRadiusPx: 1350f,
            beamDamage: beamDmg, knockback: Projectile.knockBack,
            pfStacks: 4, beamWidthPx: 130f, beamHeightPx: 580f, guaranteedCrit: false
        );

        // 3. Мощная визуальная реакция фонаря: густой красный дым + parallaxNeedle + Fisheye!
        BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(Projectile.Center, reachPx: 320f, wispCount: 12, maxAge: 58);
        EffectDrawing.PlayCathedralBellTollSound(Projectile.Center, pitchShift: Main.rand.NextFloat(-0.16f, 0.06f), volume: 1.0f, isHeavy: true);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 42, 18f, 74f, HotCrimson, CoreWhite, 0.86f, 10, 24, 1.56f);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 24, 24f, 86f, EmberOrange, CoreWhite, 0.88f, 8, 20, 1.44f);
            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(Projectile.Hitbox, EmberOrange, "✦ TOLLING BELL RESONANCE! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.24f, 0.88f, 0.13f, owner.HeldItem, 0.86f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(Projectile.Center, Vector2.UnitY, 8.0f, 12f, 10, 1800f));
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

        if (!_inited)
        {
            _inited = true;
            _targetPos = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            _seed = Main.rand.NextFloat(0f, 100f);
            Projectile.timeLeft = LifeTicks;
        }

        _age++;
        if (_chainCdTicks > 0) _chainCdTicks--;
        if (_tollFlashTicks > 0)
        {
            _tollFlashTicks--;
            // Вторичные импульсы выброса parallaxNeedle во время вибрации резонанса колокола!
            if (!Main.dedServ && _anchored && (_tollFlashTicks == 24 || _tollFlashTicks == 20))
            {
                int cnt = _tollFlashTicks == 24 ? 18 : 12;
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, cnt, 16f, 64f, _tollFlashTicks == 24 ? BrimRed : EmberOrange, CoreWhite, 0.86f, 8, 20, 1.42f);
            }
        }
        _recoilOffset *= 0.82f;

        if (!_anchored)
        {
            Vector2 toTarget = _targetPos - Projectile.Center;
            float dist = toTarget.Length();
            const float speed = 44f;
            if (dist <= speed)
            {
                Projectile.Center = _targetPos;
                Projectile.velocity = Vector2.Zero;
                _anchored = true;
                _swayVel = 0.20f;
                _tollFlashTicks = 20;
                BrimstoneRequiemAfterglowSystem.EmitTollWave(Projectile.Center, 220f, isOverdrive: false, maxAge: 18, isTransparent: true);
                BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(Projectile.Center, reachPx: 220f, wispCount: 8, maxAge: 48);
                if (!Main.dedServ)
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 16, 14f, 52f, BrimRed, CoreWhite, 0.86f, 8, 18, 1.32f);
                EffectDrawing.PlayCathedralBellTollSound(Projectile.Center, pitchShift: 0.08f, volume: 0.90f, isHeavy: false);
            }
            else
            {
                Projectile.velocity = (toTarget / dist) * speed;
                Projectile.Center += Projectile.velocity;
                _swayAngle = Projectile.velocity.ToRotation() - MathHelper.PiOver2;
            }
        }
        else
        {
            float torque = -0.044f * MathF.Sin(_swayAngle);
            _swayVel = (_swayVel + torque) * 0.962f;
            _swayAngle = Math.Clamp(_swayAngle + _swayVel, -0.82f, 0.82f);

            if (_pendingChainDelay >= 0)
            {
                _pendingChainDelay--;
                if (_pendingChainDelay < 0)
                    TriggerChainToll(owner);
            }

            if (!Main.dedServ)
            {
                // Яркое фонарное багрово-красное освещение вокруг Tolling Bell!
                Lighting.AddLight(Projectile.Center, new Vector3(1.85f, 0.34f, 0.30f));
                if (_age % 3 == 0)
                {
                    ParticleSystem.Spawn(
                        _age % 6 == 0 ? EffectDrawing.BrimstoneAshParticle : EffectDrawing.BrimstoneFlameEmberParticle,
                        Projectile.Center + Main.rand.NextVector2Circular(26f, 26f),
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.4f, -0.9f)),
                        Main.rand.NextFloat(0.58f, 1.20f), 18
                    );
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_inited)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float lifeFade = Math.Clamp(_age / 6f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float flash = TollPulse01;
        float breath = 0.92f + 0.12f * MathF.Sin(time * 4.4f + _seed);
        Vector2 drawCenter = Projectile.Center + _recoilOffset;
        Vector2 scr = drawCenter - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        bool hovered = Projectile.owner == Main.myPlayer && Vector2.DistanceSquared(Main.MouseWorld, Projectile.Center) <= 115f * 115f;

        // 1. Деликатное фонарное свечение на самом корпусе Tolling Bell (не перебивает чёрный водоворот сзади!)
        float glowBoost = (hovered ? 0.28f : 0f) + flash * 0.75f;
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(BrimRed, (0.34f + glowBoost * 0.42f) * breath * lifeFade), 0f, bloom.Size() * 0.5f, (142f + flash * 88f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(EmberOrange, (0.24f + glowBoost * 0.38f) * breath * lifeFade), 0f, bloom.Size() * 0.5f, (88f + flash * 56f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. СНАЧАЛА ЦЕПЬ, затем ПОВЕРХ ЦЕПИ — живой дымный разлом-подвес (полностью скрывает крепление цепи!)
        if (_anchored)
        {
            Vector2 topAnchor = Projectile.Center + new Vector2(0f, -98f);
            Vector2 bellRing = drawCenter + new Vector2(0f, -26f).RotatedBy(_swayAngle);
            EffectDrawing.DrawBrimstoneSpikedChain(sb, topAnchor, bellRing, Vector2.Zero, linkScale: 0.70f, opacity: lifeFade, fullBright: true);
            EffectDrawing.DrawBellChainRiftAnchor(sb, topAnchor, bellRing, scale: 0.58f, flash01: flash, opacity: lifeFade, seed: _seed);
        }

        // 3. Сам фонарь-колокол + мощное свечение решётки и ядра!
        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Vector2 orig = headTex.Size() * 0.5f;
        float sc = 0.50f * (1f + flash * 0.16f + (hovered ? 0.06f : 0f));

        sb.Draw(headTex, scr, null, Color.White * lifeFade, _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(BrimRed, (2.35f + flash * 1.75f) * lifeFade), _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(EmberOrange, (1.15f + flash * 1.35f) * lifeFade), _swayAngle, orig, sc, SpriteEffects.None, 0f);

        Vector2 coreScr = scr + new Vector2(0f, 5f).RotatedBy(_swayAngle);
        sb.Draw(bloom, coreScr, null, EffectDrawing.Emission(CoreWhite, (0.64f + flash * 0.95f) * breath * lifeFade), 0f, bloom.Size() * 0.5f, (52f + flash * 46f) / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawSapphireRays(sb, coreScr, (78f + flash * 135f) * lifeFade, time * 5.8f + _seed, CharBlack, hovered ? EmberOrange : HotCrimson, CoreWhite, (0.72f + flash * 0.58f) * lifeFade, 1.60f, 0.18f);
        if (flash > 0.04f)
            EffectDrawing.DrawSharpCrossFlare(coreScr, _swayAngle, 1f - flash, 320f * flash, 16f * flash, CharBlack, HotCrimson, CoreWhite, 0.98f * flash, 0.76f);

        float rem01 = Math.Clamp(Projectile.timeLeft / (float)LifeTicks, 0f, 1f);
        EffectDrawing.DrawMeleeChargeBar(sb, Projectile.Center + new Vector2(0f, 46f), rem01, widthPx: 46f, darkColor: CharBlack, fillColor: hovered ? CoreWhite : (flash > 0.2f ? EmberOrange : BrimRed), coreColor: CoreWhite);
        return false;
    }
}

/// <summary>
/// РЕВОРК НАВЫКА 2 — **Censer Whip-Vortex (`BrimstoneCenserVortexHoldout` v93_5)**:
/// - **Удерживаемый навык:** пока игрок держит кнопку/мышь (до 10с), вихрь безостановочно раскручивается и растёт;
/// - **Скейлинг за 5.0с (`300` тиков):**
///   * Радиус атаки растёт с `210px` вплоть до **80% всего экрана** (`~768px` радиус на 1080p);
///   * Скорость вращения и частота ударов ускоряются на **+50%** (`spin 0.24 -> 0.63`, `localNPCHitCooldown 9 -> 6`);
///   * Скорость бега и отзывчивость управления (movement) скейлятся от **`-50%`** на старте до **`+50%`** через 5.0с;
/// - **После 5.0с (`Overdrive`):**
///   * Сами удары вихря начинают накладывать стаки **`Primordial Flame`** (`2` стака за удар);
///   * **При отпускании кнопки после 5.0с** по ВСЕМ врагам бьёт **усиленный столб в 3× больше обычного** (`354×1560px`!),
///     нанося сокрушительный крит и накладывая **60 стаков `Primordial Flame`**!
/// - **Мощнейший визуал:** 3–4 слоя `BrimstoneRequiemSlash`, чёрно-красный `BrimstoneRequiemShroud` в `PostDrawTiles`,
///   шлейф из 6 призраков колокола, 2-й призрачный колокол на 180°, багровые молнии вдоль цепи и обода,
///   клубы красного сигаретного дыма и шквал тангенциальных `parallaxNeedle`!
/// </summary>
public sealed class BrimstoneCenserVortexHoldout : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private const int MinHoldTicks = 18;
    private const int OverdriveChargeTicks = 5 * 60; // Ровно 5.0 сек до полного разгона!
    private const int MaxHoldTicks = 10 * 60;        // До 10.0 сек удержания (можно держать после 5с ради PF-ударов!)
    private const int GhostCap = 6;

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color HotCrimson = new(255, 78, 52);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private int ItemType => (int)Projectile.ai[0];

    private readonly Vector2[] _ghostPos = new Vector2[GhostCap];
    private readonly float[] _ghostRot = new float[GhostCap];
    private int _ghostCount;

    private int _age;
    private float _spinAng;
    private float _curRadius = 210f;
    private bool _reachedOverdrive;
    private int _overdriveFlashTicks;
    private float _seed;

    public float BackdropRadiusPx => _curRadius;
    public float BackdropCharge01 => Math.Clamp(_age / (float)OverdriveChargeTicks, 0f, 1f);
    public float BackdropVis01 => Math.Clamp(_age / 10f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;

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
        Projectile.localNPCHitCooldown = 9;
        Projectile.timeLeft = MaxHoldTicks + 20;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= _curRadius * _curRadius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float chg = BackdropCharge01;
        float resMult = 1f + BrimstoneResonanceGlobalNPC.GetStacks(target) * 0.06f;
        float chgDmgMult = MathHelper.Lerp(0.85f, 1.55f, chg) * (_reachedOverdrive ? 1.25f : 1f);
        modifiers.SourceDamage *= chgDmgMult * resMult;
        modifiers.ArmorPenetration += 84;
        if (_reachedOverdrive && _age % 12 < 6)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        BrimstoneResonanceGlobalNPC.ApplyResonance(target, 1);

        Player owner = Main.player[Projectile.owner];
        // После 5-й секунды сами атаки Vortex начинают накладывать стаки Primordial Flame!
        if (_reachedOverdrive && owner.active)
        {
            PrimordialFlameSystem.ApplyPrimordialFlame(
                target, owner,
                stacks: 2,
                durationTicks: 7 * 60,
                weaponPotency: 1.35f,
                sourceClass: DamageClass.Melee
            );
        }

        if (!Main.dedServ)
            BrimstoneRequiemAfterglowSystem.EmitHitImpact(target.Center, (target.Center - owner.MountedCenter).SafeNormalize(Vector2.UnitX), _reachedOverdrive ? 1.02f : 0.78f, hit.Crit);
    }

    private void TriggerReleaseFinisher(Player owner)
    {
        float chg = BackdropCharge01;

        if (_reachedOverdrive)
        {
            // ПОСЛЕ 5.0с ПРИ ОТПУСКАНИИ -> ПО ВСЕМ ВРАГАМ УСИЛЕННЫЙ СТОЛБ В 3× БОЛЬШЕ ОБЫЧНОГО (354×1560px!) + 60 СТАКОВ PF!
            int cataclysmDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 6.40f));
            BrimstoneRequiemAfterglowSystem.StrikeAllEnemiesWithOverheadBeam(
                owner, owner.MountedCenter, minRadiusPx: 1900f,
                beamDamage: cataclysmDmg, knockback: Projectile.knockBack * 2.0f,
                pfStacks: 60, beamWidthPx: 354f, beamHeightPx: 1560f, guaranteedCrit: true
            );

            int waveDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 3.80f));
            BrimstoneRequiemAfterglowSystem.TriggerResonantTollPulse(
                owner, owner.MountedCenter, MathF.Max(680f, _curRadius * 1.10f), waveDmg, Projectile.knockBack * 1.8f,
                isOverdrive: true, allowChainAnchor: true, applyCrit: true, pfStacksOnHit: 10
            );
            BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(owner.MountedCenter, reachPx: 620f, wispCount: 24, maxAge: 84);
            EffectDrawing.PlayCathedralBellTollSound(owner.MountedCenter, pitchShift: -0.34f, volume: 1.0f, isHeavy: true);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 60, 22f, 88f, HotCrimson, CoreWhite, 0.86f, 10, 24, 1.72f);
                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, EmberOrange, "✦ VORTEX CATACLYSM — 3× PILLAR (60× PF)! ✦", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.38f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 14.5f, 12f, 15, 3000f));
                }
            }
        }
        else
        {
            // Обычное завершение до 5.0с (пропорциональная волна Набата)
            float endRad = MathHelper.Lerp(340f, 560f, chg);
            int finDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * MathHelper.Lerp(1.65f, 2.85f, chg)));
            BrimstoneRequiemAfterglowSystem.TriggerResonantTollPulse(
                owner, owner.MountedCenter, endRad, finDmg, Projectile.knockBack * 1.4f,
                isOverdrive: chg >= 0.65f, allowChainAnchor: true, applyCrit: chg >= 0.5f
            );
            BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(owner.MountedCenter, reachPx: 300f + chg * 180f, wispCount: 12, maxAge: 56);
            EffectDrawing.PlayCathedralBellTollSound(owner.MountedCenter, pitchShift: -0.22f, volume: 0.96f, isHeavy: true);
            if (!Main.dedServ && Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.24f, 0.88f, 0.13f, owner.HeldItem, 0.86f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 8.5f, 12f, 10, 1800f));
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

        if (_age == 0)
        {
            _seed = Main.rand.NextFloat(0f, 100f);
            BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(owner.MountedCenter, reachPx: 220f, wispCount: 8, maxAge: 46);
            if (!Main.dedServ)
                EffectDrawing.PlayCathedralBellTollSound(owner.MountedCenter, pitchShift: -0.14f, volume: 0.85f, isHeavy: false);
        }

        _age++;
        if (_overdriveFlashTicks > 0) _overdriveFlashTicks--;

        float chg = BackdropCharge01;
        var bp = owner.GetModPlayer<BrimstoneRequiemBellPlayer>();

        // Переход на 5.0с (300 тиков) -> OVERDRIVE!
        if (!_reachedOverdrive && _age >= OverdriveChargeTicks)
        {
            _reachedOverdrive = true;
            _overdriveFlashTicks = 32;
            BrimstoneRequiemAfterglowSystem.EmitTollWave(owner.MountedCenter, _curRadius * 1.05f, isOverdrive: true, maxAge: 26, isTransparent: true);
            BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(owner.MountedCenter, reachPx: 480f, wispCount: 16, maxAge: 68);
            EffectDrawing.PlayCathedralBellTollSound(owner.MountedCenter, pitchShift: -0.28f, volume: 1.0f, isHeavy: true);
            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 40, 18f, 72f, EmberOrange, CoreWhite, 0.86f, 9, 20, 1.54f);
                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, EmberOrange, "✦ VORTEX OVERDRIVE! (PF ON HIT • RELEASE FOR 3× PILLAR!) ✦", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.28f, 0.88f, 0.14f, owner.HeldItem, 0.90f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 9.5f, 12f, 11, 2200f));
                }
            }
        }

        bp.ReportVortexChannel(chg, _reachedOverdrive, ticks: 3);

        // Радиус растёт до 80% всего экрана за 5.0 сек (диаметр = 80% ширины/высоты экрана -> радиус = 40%!)
        float zoom = MathF.Max(0.55f, Main.GameViewMatrix.Zoom.X);
        float maxScreenRadius = Math.Clamp((MathF.Max(Main.screenWidth, Main.screenHeight) / zoom) * 0.40f, 640f, 920f);
        _curRadius = MathHelper.Lerp(210f, maxScreenRadius, 1f - MathF.Pow(1f - chg, 1.45f));

        // Скорость вращения и частота ударов растут до +50% быстрее прежней атаки (0.24 -> 0.63; hitCooldown 9 -> 6)!
        float spinStep = MathHelper.Lerp(0.24f, 0.63f, chg);
        _spinAng = MathHelper.WrapAngle(_spinAng + spinStep * owner.direction);
        Projectile.localNPCHitCooldown = Math.Clamp((int)MathF.Round(MathHelper.Lerp(9f, 6f, chg)), 6, 9);

        Projectile.Center = owner.MountedCenter;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAng - MathHelper.PiOver2);

        // Записываем шлейф-призраки летящего колокола
        Vector2 bellPos = owner.MountedCenter + new Vector2(MathF.Cos(_spinAng) * (_curRadius * 0.88f), MathF.Sin(_spinAng) * (_curRadius * 0.88f) * 0.62f);
        float bellRot = (bellPos - owner.MountedCenter).ToRotation() - MathHelper.PiOver2;
        int keep = Math.Min(_ghostCount, GhostCap - 1);
        for (int i = keep; i > 0; i--)
        {
            _ghostPos[i] = _ghostPos[i - 1];
            _ghostRot[i] = _ghostRot[i - 1];
        }
        _ghostPos[0] = bellPos;
        _ghostRot[0] = bellRot;
        _ghostCount = keep + 1;

        // Сжигание снарядов + активация всех задетых Tolling Bell
        if (Projectile.owner == Main.myPlayer && _age % 3 == 0)
        {
            float clearSq = (_curRadius * 0.96f) * (_curRadius * 0.96f);
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile ep = Main.projectile[i];
                if (!ep.active || !ep.hostile || ep.damage <= 0 || ep.width > 56 || ep.height > 56)
                    continue;
                if (Vector2.DistanceSquared(ep.Center, owner.MountedCenter) <= clearSq)
                {
                    if (!Main.dedServ)
                        EffectDrawing.SpawnBrimstoneBurst(ep.Center, 4, 2f, 8f);
                    ep.Kill();
                }
            }

            int ancType = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile ap = Main.projectile[i];
                if (ap.active && ap.owner == Projectile.owner && ap.type == ancType
                    && Vector2.DistanceSquared(ap.Center, owner.MountedCenter) <= _curRadius * _curRadius
                    && ap.ModProjectile is BrimstoneTollingAnchorBell bell)
                {
                    bell.TriggerChainToll(owner);
                }
            }
        }

        // Мощный вихревой визуал во время раскрутки: волны, сигаретный дым и тангенциальные иглы parallaxNeedle!
        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(1.1f + chg * 0.8f, 0.22f, 0.24f));
            Lighting.AddLight(bellPos, new Vector3(1.3f + chg * 0.7f, 0.28f, 0.26f));

            int wavePeriod = Math.Max(14, (int)MathF.Round(MathHelper.Lerp(26f, 15f, chg)));
            if (_age % wavePeriod == 1)
            {
                BrimstoneRequiemAfterglowSystem.EmitTollWave(owner.MountedCenter, _curRadius * 0.96f, isOverdrive: _reachedOverdrive, maxAge: 20, isTransparent: true);
                EffectDrawing.PlayCathedralBellTollSound(owner.MountedCenter, pitchShift: MathHelper.Lerp(-0.08f, -0.26f, chg), volume: 0.78f + chg * 0.18f, isHeavy: _reachedOverdrive);
            }

            if (_age % 18 == 9)
                BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(bellPos, reachPx: 180f + chg * 200f, wispCount: 5 + (int)(chg * 6f), maxAge: 44);

            // Тангенциальный шквал искр и игл срывающихся с бешеного колокола!
            Vector2 tang = new Vector2(-MathF.Sin(_spinAng), MathF.Cos(_spinAng) * 0.62f).SafeNormalize(Vector2.UnitX) * owner.direction;
            int pCount = _reachedOverdrive ? 3 : 2;
            for (int k = 0; k < pCount; k++)
            {
                Vector2 sp = bellPos + Main.rand.NextVector2Circular(24f, 24f);
                ParticleSystemStyle st = _reachedOverdrive
                    ? (k == 0 ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.BrimstoneAcousticNeedleParticle)
                    : (k == 0 ? EffectDrawing.BrimstoneFlameEmberParticle : EffectDrawing.BrimstoneAshParticle);
                ParticleSystem.Spawn(st, sp, tang * Main.rand.NextFloat(10f, 22f + chg * 12f), Main.rand.NextFloat(0.75f, 1.45f + chg * 0.35f), 16);
            }

            if (_age % (_reachedOverdrive ? 4 : 7) == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    bellPos, _reachedOverdrive ? 8 : 5,
                    14f + chg * 12f, 36f + chg * 30f,
                    _reachedOverdrive ? EmberOrange : BrimRed, CoreWhite,
                    0.87f, 6, 15, 1.15f + chg * 0.45f,
                    coneAngle: tang.ToRotation(), coneSpread: 0.52f
                );
            }
        }

        // Проверяем удержание кнопки (минимум 18 тиков, максимум 10 сек)
        bool stillHolding = _age < MinHoldTicks || (_age < MaxHoldTicks && bp.IsChannelInputHeld(BrimstoneRequiemBellPlayer.SkillCenserVortex));
        if (!stillHolding)
        {
            TriggerReleaseFinisher(owner);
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
        float chg = BackdropCharge01;
        float env = Math.Clamp(_age / 8f, 0f, 1f);
        float ovFlash = Math.Clamp(_overdriveFlashTicks / 32f, 0f, 1f);

        // 1. МОЩНЕЙШИЙ МНОГОСЛОЙНЫЙ ВИХРЬ (3–4 слоя BrimstoneRequiemSlash с разгоном яркости!)
        EffectDrawing.DrawBrimstoneRequiemSlash(sb, owner.MountedCenter, _curRadius, _spinAng, owner.direction, 5.85f, 0.06f, 0.62f, (0.94f + chg * 0.06f) * env, 0.72f + chg * 0.28f, Projectile.identity * 3.1f);
        EffectDrawing.DrawBrimstoneRequiemSlash(sb, owner.MountedCenter, _curRadius * 0.86f, _spinAng + MathHelper.Pi, owner.direction, 5.45f, -0.14f, 0.68f, (0.82f + chg * 0.14f) * env, 0.80f + chg * 0.20f, Projectile.identity * 7.7f);
        EffectDrawing.DrawBrimstoneRequiemSlash(sb, owner.MountedCenter, _curRadius * 0.66f, -_spinAng * 1.15f, -owner.direction, 5.10f, 0.22f, 0.56f, (0.58f + chg * 0.34f) * env, 0.85f, Projectile.identity * 13.3f);

        if (_reachedOverdrive)
        {
            EffectDrawing.DrawBrimstoneRequiemSlash(sb, owner.MountedCenter, _curRadius * 1.04f, _spinAng + MathHelper.PiOver2, owner.direction, 6.05f, 0.0f, 0.64f, (0.72f + ovFlash * 0.28f) * env, 1.0f, Projectile.identity * 19.7f);
        }

        // 2. Туго натянутая багрово-железная цепь + потрескивающая алая молния вдоль цепи!
        Vector2 bellPos = owner.MountedCenter + new Vector2(MathF.Cos(_spinAng) * (_curRadius * 0.88f), MathF.Sin(_spinAng) * (_curRadius * 0.88f) * 0.62f);
        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, _spinAng - MathHelper.PiOver2);
        EffectDrawing.DrawBrimstoneSpikedChain(sb, handWorld, bellPos, Vector2.Zero, linkScale: 0.72f + chg * 0.18f, opacity: env, fullBright: true);

        EffectDrawing.DrawUltraHDLightning(
            sb, handWorld - Main.screenPosition, bellPos - Main.screenPosition,
            seed: MathF.Floor(time * 32f) * 7.3f + _seed,
            thicknessPx: (1.8f + chg * 2.2f) * env,
            maxDisplacementPx: (14f + chg * 18f) * env,
            opacity: (0.58f + chg * 0.38f) * env,
            darkShadowColor: CharBlack,
            primaryGlowColor: _reachedOverdrive ? EmberOrange : BrimRed,
            coreColor: CoreWhite,
            spawnBranches: chg > 0.45f
        );

        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 hOrig = headTex.Size() * 0.5f;
        float bScale = 0.44f + chg * 0.22f;

        // 3. Шлейф из 6 пылающих призраков колокола по орбите!
        for (int g = _ghostCount - 1; g >= 1; g--)
        {
            float gf = (1f - g / (float)GhostCap) * (0.42f + chg * 0.25f) * env;
            Vector2 gScr = _ghostPos[g] - Main.screenPosition;
            sb.Draw(headGlow, gScr, null, EffectDrawing.Emission(_reachedOverdrive ? EmberOrange : BrimRed, gf * 1.4f), _ghostRot[g], hOrig, bScale * 0.96f, SpriteEffects.None, 0f);
        }

        // 4. ВТОРОЙ ПРИЗРАЧНЫЙ КОЛОКОЛ-ЭХО НА 180° (появляется при заряде >40% для ещё более эпичного вихря!)
        if (chg > 0.40f)
        {
            float echoVis = Math.Clamp((chg - 0.40f) / 0.35f, 0f, 1f) * env;
            float echoAng = _spinAng + MathHelper.Pi;
            Vector2 echoPos = owner.MountedCenter + new Vector2(MathF.Cos(echoAng) * (_curRadius * 0.88f), MathF.Sin(echoAng) * (_curRadius * 0.88f) * 0.62f);
            Vector2 echoScr = echoPos - Main.screenPosition;
            float echoRot = (echoPos - owner.MountedCenter).ToRotation() - MathHelper.PiOver2;
            sb.Draw(headTex, echoScr, null, Color.Lerp(BrimRed, Color.White, 0.45f) * (0.68f * echoVis), echoRot, hOrig, bScale * 0.92f, SpriteEffects.None, 0f);
            sb.Draw(headGlow, echoScr, null, EffectDrawing.Emission(EmberOrange, 1.85f * echoVis), echoRot, hOrig, bScale * 0.92f, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(echoScr, echoAng + MathHelper.PiOver2, 0.16f, (190f + chg * 140f) * echoVis, 12f, CharBlack, HotCrimson, CoreWhite, 0.90f * echoVis, 0.56f);
        }

        // 5. Основной колокол + мощное ядро, лучи и огромный CrossFlare!
        Vector2 bScr = bellPos - Main.screenPosition;
        float bRot = (bellPos - owner.MountedCenter).ToRotation() - MathHelper.PiOver2;
        sb.Draw(bloom, bScr, null, EffectDrawing.Emission(_reachedOverdrive ? EmberOrange : BrimRed, (0.62f + chg * 0.52f) * env), 0f, bloom.Size() * 0.5f, (150f + chg * 120f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(headTex, bScr, null, Color.White * env, bRot, hOrig, bScale, SpriteEffects.None, 0f);
        sb.Draw(headGlow, bScr, null, EffectDrawing.Emission(BrimRed, (2.3f + chg * 1.4f) * env), bRot, hOrig, bScale, SpriteEffects.None, 0f);
        sb.Draw(headGlow, bScr, null, EffectDrawing.Emission(EmberOrange, (1.1f + chg * 1.2f) * env), bRot, hOrig, bScale, SpriteEffects.None, 0f);
        EffectDrawing.DrawSapphireRays(sb, bScr, (95f + chg * 145f) * env, time * 8.5f + _seed, CharBlack, _reachedOverdrive ? EmberOrange : HotCrimson, CoreWhite, (0.78f + chg * 0.42f) * env, 1.66f, 0.19f);
        EffectDrawing.DrawSharpCrossFlare(bScr, _spinAng + MathHelper.PiOver2, 0.16f, (210f + chg * 240f) * env, (12f + chg * 9f) * env, CharBlack, _reachedOverdrive ? EmberOrange : BrimRed, CoreWhite, 0.96f * env, 0.62f);
        return false;
    }
}

/// <summary>
/// УСИЛЕННЫЙ НАВЫК 3 — **Bell of Doom (`BrimstoneBellOfDoom` v93_3)**:
/// - Огромный `880px` шейдер `BrimstoneRequiemShroud` за колоколом + широкоэкранное рассеянное красное освещение + глушение звуков + плавное возвращение тьмы за 1.5с;
/// - Цепь рисуется ПОД дымным живым разломом-подвесом (густой красный туман поверх стыка цепи);
/// - Накопление стаков `Primordial Flame` усилено на **+20%** (3..10 стаков с удара + тики каждые 20 тиков в ауре);
/// - На каждый удар: мощнейший 2D shockwave (×8 ЛКМ), густой красный сигаретный дым (~500px), шквал `needleParallax`,
///   ослепительный glow центра и лучи сверху (+25% больше ЛКМ: `156×680px`) по всем врагам в экране + 300px!
/// </summary>
public sealed class BrimstoneBellOfDoom : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private const int DurationTicks = 9 * 60;
    private const int FirstStrikeTick = 30;
    private const int StrikeIntervalTicks = 90;
    private const float ShockwaveRadiusPx = 1080f; // +100px shockwave!
    private const float AuraBurnRadiusPx = 960f;
    private const float MeteorFxRadiusPx = 1080f;

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color HotCrimson = new(255, 78, 52);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private int _age;
    private int _flashTicks;
    private int _strikeCount;
    private float _swayAngle;
    private float _swayVel;
    private float _verticalRecoil;
    private Vector2 _shakeOffset;
    private float _seed;

    public float DomainDarkness01 => Math.Clamp(_age / 18f, 0f, 1f) * Math.Clamp((DurationTicks - _age) / 28f, 0f, 1f);
    public float ShroudVis01 => DomainDarkness01;
    public float TollPulse01 => Math.Clamp(_flashTicks / 30f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3400;

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private void ExecuteBellStrike(Player owner)
    {
        _strikeCount++;
        _flashTicks = 32;

        float dirSign = (_strikeCount % 2 == 1 ? 1f : -1f);
        float variedKick = (_strikeCount % 3 == 0) ? 0.14f : Main.rand.NextFloat(0.20f, 0.30f);
        _swayVel = dirSign * variedKick;
        _verticalRecoil = (_strikeCount % 3 == 0) ? 20f : 12f;
        _shakeOffset = Main.rand.NextVector2CircularEdge(11f, 9f);

        Vector2 bellPos = Projectile.Center;
        BrimstoneBellOfDoomDomainSystem.NotifyBellShockwave();

        // 1. Мощные 2D красные shockwave + густой сигаретный красный дым (~500px) + шквал needleParallax!
        BrimstoneRequiemAfterglowSystem.EmitTollWave(bellPos, ShockwaveRadiusPx, isOverdrive: true, maxAge: 32);
        BrimstoneRequiemAfterglowSystem.EmitTollWave(bellPos, ShockwaveRadiusPx * 0.66f, isOverdrive: true, maxAge: 24, isTransparent: true);
        BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(bellPos, reachPx: 520f, wispCount: 20, maxAge: 80);
        EffectDrawing.SpawnBrimstoneBurst(bellPos, 32, 7.0f, 28f);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(bellPos, 48, 20f, 78f, BrimRed, CoreWhite, 0.86f, 9, 23, 1.62f);
            EffectDrawing.SpawnParallaxNeedleWave(bellPos, 24, 26f, 90f, EmberOrange, CoreWhite, 0.88f, 7, 18, 1.48f);
            EffectDrawing.PlayCathedralBellTollSound(bellPos, pitchShift: -0.26f + (_strikeCount % 3) * 0.04f, volume: 1.0f, isHeavy: true);

            if (Projectile.owner == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, bellPos, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(bellPos, Vector2.UnitY, 11.5f, 12f, 13, 2800f));
            }
        }

        // 2. Урон shockwave (×8 ЛКМ) + усиленные (+20%) стаки Primordial Flame + ЛУЧ (+25% больше ЛКМ: 156×680px) по всем врагам в экране + 300px!
        if (Projectile.owner == Main.myPlayer)
        {
            int shockDmg = Math.Max(1, Projectile.damage * 8);
            int beamDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.35f));
            float rSq = ShockwaveRadiusPx * ShockwaveRadiusPx;
            Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
            float screenHalfDiag = MathF.Sqrt(Main.screenWidth * Main.screenWidth + Main.screenHeight * Main.screenHeight) * 0.5f;
            float beamRangeSq = (screenHalfDiag + 300f) * (screenHalfDiag + 300f);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                    continue;
                if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                    continue;

                Vector2 closest = Vector2.Clamp(bellPos, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                float distSq = Vector2.DistanceSquared(closest, bellPos);
                bool inShock = distSq <= rSq;
                bool inScreenBeam = Vector2.DistanceSquared(n.Center, camCenter) <= beamRangeSq || distSq <= beamRangeSq;
                if (!inShock && !inScreenBeam)
                    continue;

                float dist = MathF.Sqrt(distSq);
                float prox01 = 1f - Math.Clamp(dist / ShockwaveRadiusPx, 0f, 1f);

                // +20% мощнее накопление стаков Primordial Flame от Bell of Doom!
                int pfStacks = inShock ? (3 + (int)MathF.Round(prox01 * 7f)) : 4;
                PrimordialFlameSystem.ApplyPrimordialFlame(
                    n, owner,
                    stacks: pfStacks,
                    durationTicks: 8 * 60,
                    weaponPotency: 1.50f + prox01 * 0.78f,
                    sourceClass: DamageClass.Melee
                );
                BrimstoneResonanceGlobalNPC.ApplyResonance(n, 1);

                bool crit = Main.rand.Next(100) < owner.GetTotalCritChance(DamageClass.Melee) + 15;
                int hitDir = n.Center.X >= bellPos.X ? 1 : -1;

                if (inShock)
                {
                    owner.ApplyDamageToNPC(n, shockDmg, Projectile.knockBack * 1.6f, hitDir, crit: crit, DamageClass.Melee);
                    if (!Main.dedServ)
                        BrimstoneRequiemAfterglowSystem.EmitHitImpact(n.Center, (n.Center - bellPos).SafeNormalize(Vector2.UnitX), 0.96f + prox01 * 0.26f, crit);
                }

                if (inScreenBeam)
                {
                    owner.ApplyDamageToNPC(n, beamDmg, Projectile.knockBack, hitDir, crit: crit, DamageClass.Melee);
                    BrimstoneRequiemAfterglowSystem.EmitBrimstonePillar(n.Bottom + new Vector2(0f, 36f), 156f, 680f, 26);
                }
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
            _seed = Main.rand.NextFloat(0f, 100f);
            _swayVel = -0.10f;
        }

        _age++;
        if (_flashTicks > 0) _flashTicks--;
        Projectile.timeLeft = Math.Max(1, DurationTicks - _age + 1);

        float torque = -0.042f * MathF.Sin(_swayAngle);
        _swayVel = (_swayVel + torque) * 0.945f;
        _swayAngle = Math.Clamp(_swayAngle + _swayVel, -0.62f, 0.62f);
        _verticalRecoil *= 0.84f;
        _shakeOffset *= 0.78f;
        if (_flashTicks > 20)
            _shakeOffset += Main.rand.NextVector2Circular(5.0f, 5.0f);

        float distToPlayer = Vector2.Distance(owner.MountedCenter, Projectile.Center);
        float playerProx01 = 1f - Math.Clamp((distToPlayer - 140f) / 960f, 0f, 1f);
        float regenPerSec = MathHelper.Lerp(10f, 15f, playerProx01);
        owner.GetModPlayer<BrimstoneRequiemBellPlayer>().GrantBellOfDoomBuff(ticks: 8, regenPerSec: regenPerSec);

        if (_age >= FirstStrikeTick && (_age - FirstStrikeTick) % StrikeIntervalTicks == 0)
            ExecuteBellStrike(owner);

        // +20% чаще и мощнее накопление PF в ауре близости (каждые 20 тиков вместо 24!)
        bool applyAuraTick = (Projectile.owner == Main.myPlayer) && (_age % 20 == 10);
        Vector2 bellPos = Projectile.Center;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;

            Vector2 closest = Vector2.Clamp(bellPos, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            float distSq = Vector2.DistanceSquared(closest, bellPos);
            if (distSq > MeteorFxRadiusPx * MeteorFxRadiusPx)
                continue;

            float dist = MathF.Sqrt(distSq);
            float prox01 = 1f - Math.Clamp(dist / MeteorFxRadiusPx, 0f, 1f);

            if (applyAuraTick && dist <= AuraBurnRadiusPx)
            {
                int burnStacks = prox01 >= 0.68f ? 4 : (prox01 >= 0.34f ? 2 : 1);
                PrimordialFlameSystem.ApplyPrimordialFlame(
                    n, owner,
                    stacks: burnStacks,
                    durationTicks: 7 * 60,
                    weaponPotency: 1.26f + prox01 * 0.66f,
                    sourceClass: DamageClass.Melee
                );
            }

            if (!Main.dedServ)
            {
                Vector2 awayFromBell = (n.Center - bellPos).SafeNormalize(Vector2.UnitY);
                Vector2 backDir = n.velocity.LengthSquared() > 1.5f
                    ? Vector2.Normalize((-Vector2.Normalize(n.velocity) * 0.72f) + (awayFromBell * 0.28f))
                    : awayFromBell;

                int spawnInterval = prox01 >= 0.65f ? 1 : (prox01 >= 0.32f ? 2 : 4);
                if (_age % spawnInterval == 0)
                {
                    int burstCount = prox01 >= 0.72f ? 3 : (prox01 >= 0.38f ? 2 : 1);
                    float spreadRad = MathHelper.Lerp(0.55f, 0.24f, prox01);
                    for (int k = 0; k < burstCount; k++)
                    {
                        Vector2 spawnPt = n.position + new Vector2(Main.rand.NextFloat(n.width), Main.rand.NextFloat(n.height));
                        Vector2 jetDir = backDir.RotatedBy(Main.rand.NextFloat(-spreadRad, spreadRad));
                        float spd = MathHelper.Lerp(6.5f, 22.0f, prox01) * Main.rand.NextFloat(0.75f, 1.25f);
                        ParticleSystemStyle st = (k == 0 && prox01 >= 0.45f)
                            ? EffectDrawing.BrimstoneAcousticNeedleParticle
                            : (Main.rand.NextBool(2) ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.PrimordialEmberSparkParticle);
                        ParticleSystem.Spawn(
                            st, spawnPt, jetDir * spd,
                            scaleMult: MathHelper.Lerp(0.68f, 1.58f, prox01) * Main.rand.NextFloat(0.85f, 1.20f),
                            lifetimeOverride: (int)MathHelper.Lerp(12f, 22f, prox01)
                        );
                    }
                }

                if (prox01 >= 0.38f && _age % (prox01 >= 0.72f ? 4 : 8) == 0)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(
                        n.Center,
                        prox01 >= 0.72f ? 6 : 3,
                        12f + prox01 * 12f,
                        28f + prox01 * 30f,
                        HotCrimson,
                        CoreWhite,
                        0.87f,
                        6,
                        15,
                        0.95f + prox01 * 0.55f,
                        coneAngle: backDir.ToRotation(),
                        coneSpread: 0.42f
                    );
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.85f, 0.28f, 0.28f));
            if (_age % 2 == 0)
            {
                Vector2 skyAnchor = Projectile.Center + new Vector2(0f, -245f);
                ParticleSystem.Spawn(
                    _age % 4 == 0 ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.BrimstoneFlameEmberParticle,
                    skyAnchor + Main.rand.NextVector2Circular(95f, 22f),
                    new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(2.4f, 6.2f)),
                    Main.rand.NextFloat(0.72f, 1.42f), 24
                );
            }
        }
    }

    public void DrawBellOnTopOfDarkness(SpriteBatch sb)
    {
        if (Main.dedServ || _age == 0)
            return;

        float vis = DomainDarkness01;
        float flash = TollPulse01;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 bellWorld = Projectile.Center + _shakeOffset + new Vector2(0f, _verticalRecoil);
        Vector2 scr = bellWorld - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        // 1. БОЛЬШОЙ ШЕЙДЕР ПОД DOOM BELL (`880px + flash`) ПОВЕРХ ТЕМНОТЫ + широкий ореол!
        float shroudDiam = (880f + flash * 190f) * (0.55f + 0.45f * vis);
        EffectDrawing.DrawBrimstoneRequiemShroud(sb, bellWorld, shroudDiam, shroudDiam, -time * 0.42f, 0.35f + flash * 0.65f, 0.54f * vis, _seed + 3.1f);

        // Ещё -20% glow-освещения Bell of Doom!
        float haloDiam = (365f + flash * 155f) * vis;
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(BrimRed, (0.115f + flash * 0.115f) * vis), 0f, bloom.Size() * 0.5f, haloDiam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, scr, null, EffectDrawing.Emission(EmberOrange, (0.070f + flash * 0.096f) * vis), 0f, bloom.Size() * 0.5f, (haloDiam * 0.48f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. СНАЧАЛА ЦЕПЬ, затем ПОВЕРХ ЦЕПИ — компактный живой дымный разлом-подвес!
        Vector2 skyAnchor = Projectile.Center + new Vector2(0f, -245f);
        Vector2 bellTop = bellWorld + new Vector2(0f, -84f).RotatedBy(_swayAngle);
        EffectDrawing.DrawBrimstoneSpikedChain(sb, skyAnchor, bellTop, Vector2.Zero, linkScale: 1.48f, opacity: vis, fullBright: true);
        EffectDrawing.DrawBellChainRiftAnchor(sb, skyAnchor, bellTop, scale: 1.18f, flash01: flash, opacity: vis, seed: _seed);

        // 3. Гигантский Соборный Колокол + _Head_Glow (ещё -20% свечения!)
        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Vector2 orig = headTex.Size() * 0.5f;
        float sc = 1.42f * (0.72f + 0.28f * vis) * (1f + flash * 0.15f);

        sb.Draw(headTex, scr, null, Color.Lerp(BrimRed, Color.White, 0.78f + flash * 0.20f) * vis, _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(BrimRed, (1.76f + flash * 1.44f) * vis), _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(EmberOrange, (0.93f + flash * 1.12f) * vis), _swayAngle, orig, sc, SpriteEffects.None, 0f);
        if (flash > 0.05f)
            sb.Draw(headGlow, scr, null, EffectDrawing.Emission(CoreWhite, 1.25f * flash * vis), _swayAngle, orig, sc * (1f + flash * 0.07f), SpriteEffects.None, 0f);

        // 4. Центральный glow внутри решётки (ещё -20%) + взрывные лучи и CrossFlare!
        Vector2 coreScr = scr + new Vector2(0f, 16f * sc).RotatedBy(_swayAngle);
        sb.Draw(bloom, coreScr, null, EffectDrawing.Emission(BrimRed, (0.67f + flash * 0.61f) * vis), 0f, bloom.Size() * 0.5f, (162f + flash * 124f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, coreScr, null, EffectDrawing.Emission(EmberOrange, (0.59f + flash * 0.64f) * vis), 0f, bloom.Size() * 0.5f, (96f + flash * 82f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, coreScr, null, EffectDrawing.Emission(CoreWhite, (0.51f + flash * 0.86f) * vis), 0f, bloom.Size() * 0.5f, (52f + flash * 62f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(sb, coreScr, (195f + flash * 290f) * vis, time * 5.8f + _seed, CharBlack, BrimRed, CoreWhite, (0.84f + flash * 0.68f) * vis, 1.68f, 0.21f);
        if (flash > 0.04f)
        {
            EffectDrawing.DrawSapphireRays(sb, coreScr, 360f * flash * vis, -time * 9.8f + _seed, CharBlack, EmberOrange, CoreWhite, 0.98f * flash * vis, 1.78f, 0.22f);
            EffectDrawing.DrawSharpCrossFlare(coreScr, _swayAngle, 1f - flash, 560f * flash, 26f * flash, CharBlack, HotCrimson, CoreWhite, 0.98f * flash, 0.86f);
            EffectDrawing.DrawSharpCrossFlare(coreScr, _swayAngle + MathHelper.PiOver4, 1f - flash, 340f * flash, 16f * flash, CharBlack, EmberOrange, CoreWhite, 0.88f * flash, 0.92f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!BrimstoneBellOfDoomDomainSystem.IsDarknessActive)
            DrawBellOnTopOfDarkness(Main.spriteBatch);
        return false;
    }
}

/// <summary>
/// НАВЫК 4 — **Requiem Parry Counter Bell (`BrimstoneParryCounterBell` v93_3)**:
/// </summary>
public sealed class BrimstoneParryCounterBell : ModProjectile
{
    public override string Texture => BrimstoneRequiemBell.HeadAssetPath;

    private const int StrikeTick = 8;
    private const int TotalTicks = 64;

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color HotCrimson = new(255, 78, 52);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private int _age;
    private int _flashTicks;
    private float _swayAngle;
    private float _swayVel;
    private float _seed;

    public float ShroudVis01 => Math.Clamp(_age / 6f, 0f, 1f) * Math.Clamp((TotalTicks - _age) / 16f, 0f, 1f);
    public float TollPulse01 => Math.Clamp(_flashTicks / 24f, 0f, 1f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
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

        if (_age == 0)
        {
            _seed = Main.rand.NextFloat(0f, 100f);
            _flashTicks = 18;
            _swayVel = 0.24f;
        }

        _age++;
        if (_flashTicks > 0) _flashTicks--;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);

        float torque = -0.048f * MathF.Sin(_swayAngle);
        _swayVel = (_swayVel + torque) * 0.94f;
        _swayAngle = Math.Clamp(_swayAngle + _swayVel, -0.72f, 0.72f);

        if (_age == StrikeTick)
        {
            _flashTicks = 28;
            _swayVel = -0.32f;

            BrimstoneRequiemAfterglowSystem.EmitTollWave(Projectile.Center, 380f, isOverdrive: true, maxAge: 24, isTransparent: true);
            BrimstoneRequiemAfterglowSystem.EmitCigaretteSmokeBurst(Projectile.Center, reachPx: 360f, wispCount: 14, maxAge: 62);

            int counterBeamDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 4.20f));
            BrimstoneRequiemAfterglowSystem.StrikeAllEnemiesWithOverheadBeam(
                owner, Projectile.Center, minRadiusPx: 1500f,
                beamDamage: counterBeamDmg, knockback: Projectile.knockBack * 1.5f,
                pfStacks: 25, beamWidthPx: 156f, beamHeightPx: 680f, guaranteedCrit: true
            );

            EffectDrawing.PlayCathedralBellTollSound(Projectile.Center, pitchShift: -0.22f, volume: 1.0f, isHeavy: true);
            if (!Main.dedServ)
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 34, 16f, 66f, HotCrimson, CoreWhite, 0.86f, 8, 20, 1.50f);
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.45f, 0.26f, 0.26f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float vis = ShroudVis01;
        float flash = TollPulse01;
        float time = Main.GlobalTimeWrappedHourly;

        // СНАЧАЛА ЦЕПЬ, затем ПОВЕРХ ЦЕПИ — дымный живой разлом!
        Vector2 topAnchor = Projectile.Center + new Vector2(0f, -88f);
        Vector2 bellRing = Projectile.Center + new Vector2(0f, -24f).RotatedBy(_swayAngle);
        EffectDrawing.DrawBrimstoneSpikedChain(sb, topAnchor, bellRing, Vector2.Zero, linkScale: 0.68f, opacity: vis, fullBright: true);
        EffectDrawing.DrawBellChainRiftAnchor(sb, topAnchor, bellRing, scale: 0.60f, flash01: flash, opacity: vis, seed: _seed);

        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 orig = headTex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        float sc = 0.46f * (0.76f + 0.24f * vis) * (1f + flash * 0.16f);

        sb.Draw(bloom, scr, null, EffectDrawing.Emission(BrimRed, (0.65f + flash * 0.70f) * vis), 0f, bloom.Size() * 0.5f, (190f + flash * 85f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(headTex, scr, null, Color.White * vis, _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(BrimRed, (2.3f + flash * 1.7f) * vis), _swayAngle, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(headGlow, scr, null, EffectDrawing.Emission(EmberOrange, (1.2f + flash * 1.3f) * vis), _swayAngle, orig, sc, SpriteEffects.None, 0f);

        Vector2 coreScr = scr + new Vector2(0f, 5f).RotatedBy(_swayAngle);
        sb.Draw(bloom, coreScr, null, EffectDrawing.Emission(CoreWhite, (0.60f + flash * 0.95f) * vis), 0f, bloom.Size() * 0.5f, (48f + flash * 46f) / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawSapphireRays(sb, coreScr, (96f + flash * 145f) * vis, time * 7.2f + _seed, CharBlack, HotCrimson, CoreWhite, (0.76f + flash * 0.48f) * vis, 1.62f, 0.18f);
        if (flash > 0.05f)
            EffectDrawing.DrawSharpCrossFlare(coreScr, _swayAngle, 1f - flash, 330f * flash, 17f * flash, CharBlack, HotCrimson, CoreWhite, 0.96f * flash, 0.78f);
        return false;
    }
}

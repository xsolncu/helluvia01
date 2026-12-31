#nullable enable
using System;
using helluvia01.Content.DamageClasses;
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
/// Чёрная дыра от ПКМ №1 (КД 10с): летит быстро с АБСОЛЮТНЫМ хомингом (приоритет босс / наибольшее ХП).
/// При касании цели фиксируется на ней на 3.5с и разрешает повторное нажатие ПКМ (пока не начат ЛКМ)!
/// </summary>
public sealed class CeaselessHomingBlackHole : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color AbyssBlack = new(4, 1, 8);
    private static readonly Color UltraViolet = new(178, 32, 255);
    private static readonly Color HotMagenta = new(255, 62, 232);
    private static readonly Color EventWhite = new(248, 230, 255);

    private int _age;
    private bool _latched;
    private int _latchedNpc = -1;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 76;
        Projectile.height = 76;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1; // Быстрый, точный полёт (~36 px/tick)!
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 26;
        Projectile.timeLeft = 280;
    }

    public override bool? CanDamage() => !_latched ? null : (_age % 22 == 0 ? null : false);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float rad = _latched ? 86f : 64f;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _latched ? 0.35f : 1.15f;
        modifiers.ArmorPenetration += 38;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<CeaselessMaw>());
        if (!_latched)
        {
            _latched = true;
            _latchedNpc = target.whoAmI;
            Projectile.velocity = Vector2.Zero;
            Projectile.extraUpdates = 0;
            Projectile.timeLeft = 210; // 3.5 секунды держится на цели для повторного ПКМ!

            Player owner = Main.player[Projectile.owner];
            if (owner.active)
                owner.GetModPlayer<CeaselessMawPlayer>().ArmBlackHoleFollowup(Projectile.whoAmI, target.whoAmI, 210);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.94f }, target.Center);
                Vector2 impDir = Projectile.velocity.SafeNormalize((target.Center - Main.player[Projectile.owner].MountedCenter).SafeNormalize(Vector2.UnitX));
                CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, impDir, sizePx: 320f, maxAge: 52);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 24, 11f, 46f, HotMagenta, EventWhite, 0.89f, 7, 16, 1.44f);
                EffectDrawing.SpawnCeaselessNebulaBurst(target.Center, 14, 4.5f, 18f);
            }
        }
    }

    public override void AI()
    {
        _age++;

        if (_latched)
        {
            if (_latchedNpc >= 0 && _latchedNpc < Main.maxNPCs && Main.npc[_latchedNpc].active && Main.npc[_latchedNpc].life > 0)
            {
                Projectile.Center = Vector2.Lerp(Projectile.Center, Main.npc[_latchedNpc].Center, 0.65f);
            }
            else
            {
                Projectile.Kill();
                return;
            }
        }
        else
        {
            // АБСОЛЮТНЫЙ хоминг в босса / цель с наибольшим текущим ХП!
            NPC? tgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 2200f);
            if (tgt != null)
            {
                Vector2 toT = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, toT * 20.5f, 0.28f); // *2 из-за extraUpdates=1 -> ~41 px/tick!
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.86f, 0.20f, 1.15f));
            if (_age % 3 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(72f, 72f);
                ParticleSystem.Spawn(
                    _age % 6 == 0 ? EffectDrawing.CeaselessVoidShardParticle : EffectDrawing.CeaselessGravityOrbParticle,
                    Projectile.Center + off, (-off).RotatedBy(0.65f) * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.65f, 1.18f), lifetimeOverride: 13
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = Math.Clamp(_age / 5f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 14f, 0f, 1f);
        float diam = _latched ? (158f + 16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f)) : 122f;

        EffectDrawing.DrawCeaselessSingularityHole(
            Main.spriteBatch, Projectile.Center, diam,
            tiltAngle: -0.32f + MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.14f,
            pulse01: _latched ? 1.0f : 0.45f,
            opacity: 0.98f * fade,
            seed: Projectile.identity * 4.3f
        );

        if (_latched)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.SoftShockwaveRing, Projectile.Center,
                diam * 0.56f, Main.GlobalTimeWrappedHourly * 5.2f, 0f, 0f, 0f,
                HotMagenta * (0.85f * fade), additive: true
            );
        }
        return false;
    }
}

/// <summary>
/// Одна из 4 Аренных Чёрных Дыр (ПКМ №4, КД 30с):
/// медленно дрейфует в своём секторе, но НИКОГДА не отстаёт от игрока при полёте по арене!
/// При наведении курсора подсвечивается — нажатие ЛКМ совершает гравитационный рывок прямо к ней!
/// ai[0] = sectorIndex (0..3).
/// </summary>
public sealed class CeaselessArenaBlackHole : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color HotMagenta = new(255, 62, 232);
    private static readonly Color EventWhite = new(248, 230, 255);

    private int SectorIndex => Math.Clamp((int)Projectile.ai[0], 0, 3);
    private bool IsOrbitingTarget => Projectile.ai[1] > 0.5f;
    private int OrbitNpcIdx => (int)Projectile.ai[2];
    private int _age;

    /// <summary>
    /// Спавнит ровно 2 Чёрные Дыры по орбите вокруг поражённой GRAV цели (нажатие ЛКМ на любую запускает мощный рывок + возврат >=400px от босса!).
    /// </summary>
    public static void SpawnTwoOrbitingHoles(Terraria.DataStructures.IEntitySource source, Player owner, NPC target, int damage, float knockback)
    {
        if (owner.whoAmI != Main.myPlayer || target == null || !target.active)
            return;

        int holeType = ModContent.ProjectileType<CeaselessArenaBlackHole>();
        // Обновляем орбитальные дыры именно этой цели, чтобы не плодить десятки на одном боссе
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner.whoAmI && p.type == holeType && p.ai[1] > 0.5f && (int)p.ai[2] == target.whoAmI)
                p.Kill();
        }

        float orbitR = MathF.Max(118f, MathF.Max(target.width, target.height) * 0.62f + 68f);
        for (int k = 0; k < 2; k++)
        {
            float ang = k * MathHelper.Pi + Main.rand.NextFloat(-0.25f, 0.25f);
            Vector2 pos = target.Center + ang.ToRotationVector2() * orbitR;
            Projectile.NewProjectile(source, pos, Vector2.Zero, holeType, damage, knockback, owner.whoAmI, ai0: k, ai1: 1f, ai2: target.whoAmI);
        }
    }

    public static void SpawnFourArenaHoles(Terraria.DataStructures.IEntitySource source, Player owner, int damage, float knockback)
    {
        int holeType = ModContent.ProjectileType<CeaselessArenaBlackHole>();
        // Заменяем старый набор, чтобы на арене всегда было ровно 4 чистые дыры
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner.whoAmI && p.type == holeType)
                p.Kill();
        }

        float[] baseAngles = new float[] { -0.78f, 0.78f, 2.36f, -2.36f };
        for (int k = 0; k < 4; k++)
        {
            Vector2 pos = owner.MountedCenter + baseAngles[k].ToRotationVector2() * 490f;
            Projectile.NewProjectile(source, pos, Vector2.Zero, holeType, damage, knockback, owner.whoAmI, ai0: k);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.20f, Volume = 0.96f }, owner.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 28, 12f, 52f, new Color(178, 32, 255), EventWhite, 0.89f, 8, 18, 1.48f);
            if (owner.whoAmI == Main.myPlayer)
                CombatText.NewText(owner.Hitbox, HotMagenta, "✦ 4 ARENA SINGULARITIES (LMB TO DASH!) ✦", dramatic: true);
        }
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1250;

    public override void SetDefaults()
    {
        Projectile.width = 92;
        Projectile.height = 92;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 24;
        Projectile.timeLeft = 14 * 60; // 14 секунд живут на арене (или пока не потрачены на ЛКМ-рывки!)
    }

    public override bool? CanDamage() => (_age % 24 == 0) ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.35f;
        modifiers.ArmorPenetration += 30;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        if (IsOrbitingTarget)
        {
            if (OrbitNpcIdx < 0 || OrbitNpcIdx >= Main.maxNPCs || !Main.npc[OrbitNpcIdx].active || Main.npc[OrbitNpcIdx].life <= 0)
            {
                Projectile.Kill();
                return;
            }
            NPC tgt = Main.npc[OrbitNpcIdx];
            float orbitR = MathF.Max(118f, MathF.Max(tgt.width, tgt.height) * 0.62f + 68f);
            float orbAng = SectorIndex * MathHelper.Pi + _age * 0.048f;
            Vector2 wantPos = tgt.Center + orbAng.ToRotationVector2() * orbitR;
            Projectile.velocity = (wantPos - Projectile.Center) * 0.42f;
        }
        else
        {
            // Медленное орбитальное смещение по разным секторам арены + плавная доводка, чтобы дыры НИКОГДА не отставали!
            float baseAng = (-0.78f + SectorIndex * MathHelper.PiOver2) + _age * 0.0085f;
            float orbitRad = 475f + 85f * MathF.Sin(_age * 0.028f + SectorIndex * 1.57f);
            Vector2 anchorTarget = owner.MountedCenter + baseAng.ToRotationVector2() * orbitRad;

            Vector2 toAnchor = anchorTarget - Projectile.Center;
            float distAnchor = toAnchor.Length();
            float distPlayer = Vector2.Distance(owner.MountedCenter, Projectile.Center);

            float lerpFactor = distPlayer > 650f ? 0.14f : 0.028f;
            Vector2 desiredVel = distAnchor > 6f ? (toAnchor * lerpFactor) : Vector2.Zero;
            float maxSpd = distPlayer > 650f ? 32f : 4.5f;
            if (desiredVel.Length() > maxSpd)
                desiredVel = Vector2.Normalize(desiredVel) * maxSpd;

            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVel, 0.20f);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.75f, 0.18f, 1.05f));
            if (_age % 6 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(64f, 64f);
                ParticleSystem.Spawn(EffectDrawing.CeaselessGravityOrbParticle, Projectile.Center + off, (-off).RotatedBy(0.6f) * 0.12f, 0.72f, 14);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        bool hovered = Projectile.owner == Main.myPlayer
            && Main.LocalPlayer.HeldItem.type == ModContent.ItemType<CeaselessMaw>()
            && Vector2.DistanceSquared(Main.MouseWorld, Projectile.Center) <= 148f * 148f;

        float fade = Math.Clamp(_age / 10f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float diam = hovered ? 168f : 136f;

        EffectDrawing.DrawCeaselessSingularityHole(
            Main.spriteBatch, Projectile.Center, diam,
            tiltAngle: -0.30f + SectorIndex * 0.35f,
            pulse01: hovered ? 1.0f : 0.35f,
            opacity: 0.95f * fade,
            seed: Projectile.identity * 5.1f
        );

        if (hovered)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.SoftShockwaveRing, Projectile.Center,
                92f, Main.GlobalTimeWrappedHourly * 6f, 0f, 0f, 0f,
                EventWhite * (0.90f * fade), additive: true
            );
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const string tag = "[LMB DASH]";
            Vector2 orig = font.MeasureString(tag) * 0.5f;
            Vector2 pos = Projectile.Center + new Vector2(0f, -64f) - Main.screenPosition;
            Main.spriteBatch.DrawString(font, tag, pos + new Vector2(1.2f, 1.2f), Color.Black * fade, 0f, orig, 0.58f, SpriteEffects.None, 0f);
            Main.spriteBatch.DrawString(font, tag, pos, EventWhite * fade, 0f, orig, 0.58f, SpriteEffects.None, 0f);
        }
        return false;
    }
}

/// <summary>
/// ЛКМ-рывок в Аренную или Орбитальную Чёрную Дыру (от ARENA или GRAV):
/// мощный гравитационный рывок с шлейфом и afterimage -> мощный разрез в босса с выбросом партиклов с лезвия ->
/// для орбитальных дыр GRAV автоматически возвращает игрока в безопасную точку минимум в 400px от босса!
/// ai[0] = holeX, ai[1] = holeY, ai[2] = packed(itemType | isGravOrbit<<16).
/// </summary>
public sealed class CeaselessArenaHoleDashHoldout : ModProjectile
{
    public override string Texture => CeaselessMaw.AssetPath;

    private const int DashTicks = 7;
    private const int SlashTicks = 13;
    private const int ReturnTicks = 8;
    private const float SlashReachPx = 475f;
    private const int TrailCap = 18;

    private static readonly Color AbyssBlack = new(4, 6, 26);
    private static readonly Color BurgundyGlow = new(194, 18, 76);
    private static readonly Color HotMagenta = new(248, 46, 212);
    private static readonly Color EventWhite = new(255, 244, 255);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private Vector2 HoleDest => new(Projectile.ai[0], Projectile.ai[1]);
    private int PackedMeta => (int)Projectile.ai[2];
    private int ItemType => PackedMeta & 0xFFFF;
    private bool IsGravOrbitHole => (PackedMeta & (1 << 16)) != 0;
    private int TotalTicks => IsGravOrbitHole ? (DashTicks + SlashTicks + ReturnTicks) : (DashTicks + SlashTicks);

    private int _age;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _safeDestWorld;
    private Vector2 _safeReturnWorld;
    private Vector2 _slashDir = Vector2.UnitX;
    private float _slashAimAng;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private bool _slashStarted;
    private bool _returnStarted;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1700;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 34;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_slashStarted && !_returnStarted) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter + _slashDir * 52f;
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, pivot) <= SlashReachPx * SlashReachPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 2.55f;
        modifiers.ArmorPenetration += 50;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<CeaselessMawPlayer>().TriggerBladeHitFlash(0.88f);
        if (!Main.dedServ)
        {
            CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, _slashDir, sizePx: 380f, maxAge: 58);
            CeaselessVoidAfterglowSystem.EmitHitImpact(target.Center, _slashDir, power01: 0.88f, isCrit: hit.Crit);
        }
    }

    private void PushTrail(Vector2 pt)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pt;
        _trailCount = keep + 1;
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<CeaselessMawPlayer>();
        cp.KeepCombatProtection(contactImmuneTicks: 8);
        cp.KeepVoidAfterimages(10);

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _safeDestWorld = SafeCombatPositionFinder.FindSafeTileCenter(owner, HoleDest);
            _facing = _safeDestWorld.X >= _startWorld.X ? 1 : -1;
            CeaselessVoidAfterglowSystem.EmitSpatialSeam(_startWorld, _safeDestWorld, 28f, 30);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.30f, Volume = 0.96f }, _startWorld);
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        // Фаза 1: Стремительный рывок к Чёрной Дыре с шлейфом и afterimage!
        if (_age <= DashTicks)
        {
            int rem = Math.Max(1, DashTicks - _age + 1);
            Vector2 step = (_safeDestWorld - owner.MountedCenter) / rem;
            MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = step;
            owner.ChangeDir(_facing);
            PushTrail(owner.MountedCenter);

            float dashAng = step.SafeNormalize(Vector2.UnitX * _facing).ToRotation();
            float dArm = dashAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dArm);
            Vector2 dHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, dArm);
            bool dFlip = _facing < 0;
            float dRot = dashAng + (dFlip ? -0.8238f : 0.8238f);
            cp.ReportActivePose(dHand, dRot, dFlip, 0.58f, 2.85f);
            cp.RecordScytheAfterimage(dHand, dRot, dFlip, 0.58f, 14);
            Projectile.Center = owner.MountedCenter;
            return;
        }

        // Фаза 2: Мощный разрез в сторону босса + мощный выброс партиклов прямо с лезвия!
        if (_age <= DashTicks + SlashTicks)
        {
            if (!_slashStarted)
            {
                _slashStarted = true;
                owner.velocity *= 0.25f;
                NPC? prio = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1750f);
                _slashDir = prio != null
                    ? (prio.Center - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f))
                    : (_safeDestWorld - _startWorld).SafeNormalize(new Vector2(_facing, 0f));
                _slashAimAng = _slashDir.ToRotation();
                _facing = _slashDir.X >= 0f ? 1 : -1;
                _swingDir = _facing;
                _startAng = _slashAimAng - 2.05f * _swingDir;
                Projectile.ResetLocalNPCHitImmunity();

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item104 with { Pitch = 0.15f, Volume = 0.90f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 30, 13f, 56f, HotMagenta, EventWhite, 0.89f, 8, 18, 1.52f, coneAngle: _slashAimAng, coneSpread: 1.4f);
                    EffectDrawing.SpawnCeaselessNebulaBurst(owner.MountedCenter, 18, 5.5f, 22f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, _slashDir, 7.8f, 11f, 10, 1400f));
                }
            }

            owner.ChangeDir(_facing);
            int sAge = _age - DashTicks;
            float t = MathHelper.Clamp(sAge / (float)SlashTicks, 0f, 1f);
            _sweptRad = 4.15f * EaseOutExpo(t);
            _bladeAng = _startAng + _swingDir * _sweptRad;

            float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _slashAimAng) * 0.44f, MathF.Cos(_bladeAng - _slashAimAng)) + _slashAimAng;
            float arm = visAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.14f * _facing);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm);
            bool flip = _swingDir < 0;
            float rot = visAng + (flip ? -0.8238f : 0.8238f);
            cp.ReportActivePose(hand, rot, flip, 0.61f, 3.25f);
            cp.ReportBladeMistStrength(0.95f);
            if (sAge % 2 == 0)
                cp.RecordScytheAfterimage(hand, rot, flip, 0.61f, 14);

            // Мощный выброс космических партиклов прямо с кромки лезвия косы!
            if (!Main.dedServ)
            {
                Vector2 bladeTip = hand + visAng.ToRotationVector2() * 115f;
                Vector2 tanVel = (visAng + _swingDir * MathHelper.PiOver2).ToRotationVector2();
                for (int k = 0; k < 4; k++)
                {
                    ParticleSystemStyle pst = (k % 4) switch
                    {
                        0 => EffectDrawing.CeaselessCrimsonNebulaParticle,
                        1 => EffectDrawing.CeaselessVoidShardParticle,
                        2 => EffectDrawing.CeaselessRoyalBlueStarParticle,
                        _ => EffectDrawing.CeaselessRiftNeedleParticle
                    };
                    ParticleSystem.Spawn(
                        pst,
                        bladeTip + Main.rand.NextVector2Circular(24f, 24f),
                        tanVel * Main.rand.NextFloat(8f, 21f) + _slashDir * Main.rand.NextFloat(4f, 12f),
                        scaleMult: Main.rand.NextFloat(0.85f, 1.58f), lifetimeOverride: Main.rand.Next(16, 26)
                    );
                }
            }

            Projectile.Center = owner.MountedCenter;

            if (sAge >= SlashTicks)
            {
                if (!Main.dedServ)
                    CeaselessVoidAfterglowSystem.EmitSlash(owner.MountedCenter + _slashDir * 52f, SlashReachPx, _bladeAng, _swingDir, 3.95f, _slashAimAng, 0.44f, 0.90f, 1.0f, 34);

                if (!IsGravOrbitHole)
                {
                    Projectile.Kill();
                    return;
                }
            }
            return;
        }

        // Фаза 3 (для орбитальных дыр GRAV): безопасный возврат минимум в 400px от босса!
        if (!_returnStarted)
        {
            _returnStarted = true;
            NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1900f);
            Vector2 avoidPt = boss != null ? boss.Center : (owner.MountedCenter + _slashDir * 120f);
            Vector2 awayDir = (owner.MountedCenter - avoidPt).SafeNormalize(-_slashDir);
            _safeReturnWorld = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                owner, owner.MountedCenter, minDist: 220f, maxDist: 440f,
                preferredDir: awayDir, avoidCenter: avoidPt, minDistFromAvoid: 400f
            );
            CeaselessVoidAfterglowSystem.EmitSpatialSeam(owner.MountedCenter, _safeReturnWorld, 26f, 28);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.92f }, _safeReturnWorld);
        }

        int retRem = Math.Max(1, TotalTicks - _age + 1);
        Vector2 rStep = (_safeReturnWorld - owner.MountedCenter) / retRem;
        MeleeMotionHelper.SafeStepMove(owner, rStep, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        owner.velocity = _age >= TotalTicks ? (rStep * 0.35f) : rStep;
        PushTrail(owner.MountedCenter);
        Projectile.Center = owner.MountedCenter;
        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                44f, AbyssBlack, BurgundyGlow, HotMagenta, 0.86f, 0.65f
            );
        }

        if (!_slashStarted || _returnStarted)
            return false;

        Player owner = Main.player[Projectile.owner];
        int sAge = _age - DashTicks;
        float t = MathHelper.Clamp(sAge / (float)SlashTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 pivot = owner.MountedCenter + _slashDir * 52f;

        EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, pivot, SlashReachPx, _bladeAng, _swingDir, Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.10f), _slashAimAng, 0.44f, env * 0.98f, 1.0f, Projectile.identity * 4.7f);
        EffectDrawing.DrawSharpCrossFlare((pivot + _slashDir * (SlashReachPx * 0.72f)) - Main.screenPosition, _slashAimAng, t, 310f, 18f, AbyssBlack, HotMagenta, EventWhite, 0.94f * env, 0.65f);
        return false;
    }
}

/// <summary>
/// Автоматический вертикальный удар косой при любом дэше игрока с Ceaseless Maw в руках!
/// ai[0] = dashDirection (+1 / -1), ai[1] = itemType.
/// </summary>
public sealed class CeaselessDashVerticalSlash : ModProjectile
{
    public override string Texture => CeaselessMaw.AssetPath;

    private const int DurationTicks = 13;
    private const float ReachPx = 360f;

    private static readonly Color AbyssBlack = new(4, 6, 26);
    private static readonly Color HotMagenta = new(248, 46, 212);
    private static readonly Color EventWhite = new(255, 244, 255);

    private int DashDir => Projectile.ai[0] >= 0f ? 1 : -1;
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DurationTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= DurationTicks - 2) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter + new Vector2(DashDir * 34f, 0f);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        return d.LengthSquared() <= ReachPx * ReachPx && d.X * DashDir >= -110f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.15f;
        modifiers.ArmorPenetration += 34;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<CeaselessMawPlayer>().TriggerBladeHitFlash(0.62f);
        if (!Main.dedServ)
        {
            CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, new Vector2(DashDir, 0f), sizePx: 260f, maxAge: 42);
            CeaselessVoidAfterglowSystem.EmitHitImpact(target.Center, new Vector2(DashDir, 0f), power01: 0.60f, isCrit: hit.Crit);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (!Main.dedServ && owner.active && _age >= 3)
        {
            CeaselessVoidAfterglowSystem.EmitSlash(
                owner.MountedCenter + new Vector2(DashDir * 34f, 0f), ReachPx, _bladeAng, _swingDir,
                3.75f, 0f, 0.94f, opacity: 0.86f, rift: 0.94f, maxAge: 32
            );
        }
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

        var cp = owner.GetModPlayer<CeaselessMawPlayer>();
        if (_age == 0)
        {
            _swingDir = DashDir;
            float fwd = DashDir > 0 ? 0f : MathHelper.Pi;
            _startAng = fwd - 1.95f * DashDir;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.14f, Volume = 0.90f }, owner.MountedCenter);
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, DurationTicks - _age + 1);
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        _sweptRad = 3.90f * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float arm = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm);
        bool flip = _swingDir < 0;
        float rot = _bladeAng + (flip ? -0.8238f : 0.8238f);
        cp.ReportActivePose(hand, rot, flip, 0.56f, 2.75f);
        cp.ReportBladeMistStrength(0.78f);
        if (_age % 2 == 0)
            cp.RecordScytheAfterimage(hand, rot, flip, 0.56f, 12);
        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 pivot = owner.MountedCenter + new Vector2(DashDir * 34f, 0f);
        EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir, Math.Clamp(_sweptRad * 0.94f, 0.30f, 3.85f), 0f, 0.94f, env * 0.94f, 0.95f, Projectile.identity * 4.3f);
        Vector2 tip = pivot + _bladeAng.ToRotationVector2() * (ReachPx * 0.92f);
        EffectDrawing.DrawSharpCrossFlare(tip - Main.screenPosition, _bladeAng, 0.20f, 190f * env, 11f, AbyssBlack, HotMagenta, EventWhite, 0.88f * env, 0.62f);
        return false;
    }
}

/// <summary>
/// Сокрушительная Контр-Атака по боссу после срабатывания 15-секундной Ауры Уклонения (ПКМ №5)!
/// ai[0] = safeOriginX, ai[1] = safeOriginY, ai[2] = targetNpcIdx.
/// </summary>
public sealed class CeaselessVoidCounterStrike : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TotalTicks = 28;
    private const float BlastRadiusPx = 440f;

    private static readonly Color AbyssBlack = new(4, 1, 8);
    private static readonly Color UltraViolet = new(178, 32, 255);
    private static readonly Color HotMagenta = new(255, 62, 232);
    private static readonly Color EventWhite = new(248, 230, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile CounterBlastWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = EventWhite,
            MidColor = HotMagenta,
            TrailColor = AbyssBlack,
            StartRadiusPx = 28f,
            MaxRadiusPx = 440f,
            EdgeThicknessPx = 34f,
            TrailLengthPx = 158f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.74f,
            FlowSpeed = 7.0f,
            ExpandEasePower = 2.02f
        };

    private Vector2 SafeOrigin => new(Projectile.ai[0], Projectile.ai[1]);
    private int TargetIdx => (int)Projectile.ai[2];
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= 8) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(near, Projectile.Center) <= BlastRadiusPx * BlastRadiusPx)
            return true;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), SafeOrigin, Projectile.Center, 130f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 5.80f; // Сокрушительная пространственная контр-атака!
        modifiers.ArmorPenetration += 60;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<CeaselessMaw>());
        if (!Main.dedServ)
        {
            Vector2 ejDir = (target.Center - SafeOrigin).SafeNormalize(Vector2.UnitX);
            CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, ejDir, sizePx: 460f, maxAge: 62);
            CeaselessVoidAfterglowSystem.EmitHitImpact(target.Center, ejDir, power01: 1.05f, isCrit: true);
        }
    }

    public override void AI()
    {
        if (TargetIdx >= 0 && TargetIdx < Main.maxNPCs && Main.npc[TargetIdx].active && _age <= 6)
            Projectile.Center = Main.npc[TargetIdx].Center;

        if (_age == 0)
        {
            CeaselessVoidAfterglowSystem.EmitSpatialSeam(SafeOrigin, Projectile.Center, 36f, 34);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 1.0f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 46, 14f, 64f, UltraViolet, EventWhite, 0.89f, 10, 22, 1.68f);
                ParticleSystem.SpawnBurst(EffectDrawing.CeaselessVoidShardParticle, Projectile.Center, 26, 6f, 24f, 0.90f, 1.72f);
            }
        }
        _age++;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float fade = 1f - t * t;
        float time = Main.GlobalTimeWrappedHourly;

        EffectDrawing.DrawCeaselessSingularityHole(Main.spriteBatch, Projectile.Center, MathHelper.Lerp(260f, 90f, t), -0.32f, 1.0f, 0.98f * fade, Projectile.identity * 4.3f);
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, t, in CounterBlastWave, opacity: 1.15f);
        EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, Projectile.Center, BlastRadiusPx * 0.95f, time * 8f, 1, 5.4f, 0.58f, 0.52f, 0.92f * fade, 1.0f, Projectile.identity * 6.7f);
        EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, Projectile.Center, BlastRadiusPx * 0.95f, -time * 8f, -1, 5.4f, -0.58f, 0.52f, 0.92f * fade, 1.0f, Projectile.identity * 12.1f);
        EffectDrawing.DrawSapphireRays(Main.spriteBatch, Projectile.Center - Main.screenPosition, MathHelper.Lerp(160f, 520f, t), time * 4.0f, AbyssBlack, HotMagenta, EventWhite, 1.15f * fade, 1.65f, 0.16f);
        return false;
    }
}

/// <summary>
/// ЛКМ Ceaseless Maw — переработанное 5-шаговое плавное круговое вращение косы (ZERO выпадов и рывков!):
/// каждый удар мягко перетекает в следующий, сохраняя инерцию вращения, с увеличенной дальностью (+70..85px):
/// 0: Orbital Sweep (255° круговой наклонный разруб сверху-вниз, 415px);
/// 1: Reverse Vortex Cut (285° плавный обратный восходящий круговой разруб, 445px);
/// 2: Twin-Orbit Criss-Cross (360° полный круговой вихрь + встречная орбитальная дуга, 465px, 2 тика урона!);
/// 3: Celestial Wheel (420° скоростное наклонное колесо вращения, 490px);
/// 4: Event Horizon 540° Reap (540° полутораоборотная двухплоскостная круговая казнь, 565px, 2 тика + крит + выброс космоса!).
/// </summary>
public sealed class CeaselessMawComboHoldout : ModProjectile
{
    public override string Texture => CeaselessMaw.AssetPath;

    private static readonly Color AbyssBlack = new(4, 6, 26);
    private static readonly Color HotMagenta = new(248, 46, 212);
    private static readonly Color StarCyan = new(148, 232, 255);
    private static readonly Color EventWhite = new(255, 246, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..4
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private bool IsTwinOrbit => ComboStep == 2;
    private bool IsWheel420 => ComboStep == 3;
    private bool IsFinale540 => ComboStep == 4;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _totalSpan;
    private float _bladeAng;
    private float _bladeAng2;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _planeRot2;
    private float _scaleY = 0.56f;
    private float _scaleY2 = 0.56f;
    private float _prevExitVisAng;
    private bool _hasPrevExitBlend;
    private bool _secondTickReset;
    private float _lastVisAng;

    // Увеличенный радиус атаки (чуть дальше прежнего на всех 5 шагах!)
    private float ReachPx => ComboStep switch
    {
        0 => 415f,
        1 => 445f,
        2 => 465f,
        3 => 490f,
        _ => 565f
    };

    private Vector2 GetPivot(Player owner)
    {
        // Для широких круговых вращений центр чуть вынесен к цели, чтобы дальность вперёд ощущалась щедро,
        // а на 360°/420°/540° вихрях сбалансирован вокруг героя!
        float forwardOffset = ComboStep switch
        {
            0 => ReachPx * 0.17f,
            1 => ReachPx * 0.17f,
            2 => ReachPx * 0.12f,
            3 => ReachPx * 0.14f,
            _ => ReachPx * 0.11f
        };
        return owner.MountedCenter + _aimDir * forwardOffset;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1750;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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

        if (IsTwinOrbit || IsWheel420 || IsFinale540)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.56f, _scaleY + 0.16f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.02f,
            1 => 1.12f,
            2 => 0.74f, // Twin-Orbit 360° бьёт 2 раза -> 1.48x суммарно
            3 => 1.35f,
            _ => _secondTickReset ? 1.85f : 0.95f // 540° Reap: первый виток 0.95x + финальный крит-срез 1.85x!
        };
        modifiers.ArmorPenetration += IsFinale540 ? 54 : 36;
        if (IsFinale540 && _secondTickReset)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float hitPwr = ComboStep switch
        {
            0 => 0.50f,
            1 => 0.62f,
            2 => 0.70f,
            3 => 0.78f,
            _ => _secondTickReset ? 1.02f : 0.72f
        };
        if (owner.active)
            owner.GetModPlayer<CeaselessMawPlayer>().TriggerBladeHitFlash(hitPwr);
        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            CeaselessVoidAfterglowSystem.EmitHitImpact(target.Center, hitDir, power01: hitPwr, isCrit: hit.Crit || (IsFinale540 && _secondTickReset));
            if (IsFinale540 && _secondTickReset)
                CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, hitDir, sizePx: 365f, maxAge: 52);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<CeaselessMawPlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active)
            return;

        Vector2 piv = GetPivot(owner);
        float maxArc = ComboStep >= 2 ? 5.85f : 4.65f;
        float handoffArc = Math.Clamp(_sweptRad * 0.94f, 0.55f, maxArc);

        CeaselessVoidAfterglowSystem.EmitSlash(
            piv, ReachPx, _bladeAng, _swingDir,
            handoffArc,
            _planeRot, _scaleY, opacity: 0.88f, rift: IsFinale540 ? 1.0f : 0.90f, maxAge: 34,
            seedOverride: Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        if (IsTwinOrbit || IsFinale540)
        {
            CeaselessVoidAfterglowSystem.EmitSlash(
                piv, ReachPx * (IsFinale540 ? 0.91f : 0.95f), _bladeAng2, -_swingDir,
                Math.Clamp(handoffArc * 0.92f, 0.55f, 5.75f),
                _planeRot2, _scaleY2, opacity: 0.86f, rift: 0.96f, maxAge: 36,
                seedOverride: Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }
    }

    /// <summary>
    /// Плавная S-кривая инерции косы: мягкий вход из предыдущего вращения -> стремительный режущий пик -> шелковистый довод!
    /// </summary>
    private static float SmoothCircularEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float sInOut = t < 0.5f
            ? 2.0f * t * t
            : 1.0f - MathF.Pow(-2.0f * t + 2.0f, 2.2f) * 0.5f;
        float snapOut = 1.0f - MathF.Pow(1.0f - t, 3.0f);
        return MathHelper.Lerp(sInOut, snapOut, 0.42f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<CeaselessMawPlayer>();

        // Мгновенный срыв в активную ветку ПКМ прямо из любого удара ЛКМ!
        if (_age >= 3 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            if (cp.Branches.TryConsumeActiveBranch(out int branchIdx))
            {
                owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
                Vector2 rmbAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                if (branchIdx == CeaselessMawPlayer.BranchEvasionAura)
                {
                    cp.ActivateEvasionAura();
                }
                else if (branchIdx == CeaselessMawPlayer.BranchArenaHoles)
                {
                    CeaselessArenaBlackHole.SpawnFourArenaHoles(Projectile.GetSource_FromThis(), owner, Projectile.damage, Projectile.knockBack);
                }
                else
                {
                    int mode = branchIdx;
                    if (branchIdx == CeaselessMawPlayer.BranchGravityDash
                        && CombatTargetingHelper.TryFindGrazingHostileProjectile(owner, 30f, out _))
                        mode = CeaselessMawRmbHoldout.ModeBranch1ZDepthParabola;

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter,
                        rmbAim,
                        ModContent.ProjectileType<CeaselessMawRmbHoldout>(),
                        Projectile.damage,
                        Projectile.knockBack * 1.35f,
                        Projectile.owner,
                        ai0: mode,
                        ai1: ItemType
                    );
                }
                Projectile.Kill();
                return;
            }
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            cp.RegisterLmbStepForBranch(ComboStep);

            if (cp.LastComboExitTicks > 0)
            {
                _hasPrevExitBlend = true;
                _prevExitVisAng = cp.LastComboExitAngle;
            }

            // Чистая, плавно перетекающая 5-шаговая круговая хореография (БЕЗ выпадов, прыжков и стопов!):
            // Каждый шаг подхватывает положение косы в конце предыдущего шага!
            switch (ComboStep)
            {
                case 0: // 255° плавный наклонный круговой срез сверху-вниз (+facing)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.28f * _facing;
                    _scaleY = 0.56f;
                    _startAng = _aimAngle - 2.15f * _facing;
                    _totalSpan = 4.45f; // ~255° -> завершается внизу-сзади, готовый к обратному витку!
                    break;
                case 1: // 285° плавный обратный круговой восходящий срез (-facing)
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.30f * _facing;
                    _scaleY = 0.60f;
                    _startAng = _aimAngle + 2.30f * _facing;
                    _totalSpan = 4.97f; // ~285° -> завершается над головой, перетекая в 360°!
                    break;
                case 2: // 360° Twin-Orbit Criss-Cross (две пересекающиеся 3D-орбиты вращения!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.52f * _facing;
                    _planeRot2 = _aimAngle - 0.52f * _facing;
                    _scaleY = 0.54f;
                    _scaleY2 = 0.54f;
                    _startAng = _aimAngle - 2.45f * _facing;
                    _totalSpan = MathHelper.TwoPi * 0.97f; // ~350°
                    break;
                case 3: // 420° Celestial Wheel (скоростное наклонное круговое колесо без всякого выпада!)
                    _swingDir = -_facing;
                    _planeRot = _aimAngle - 0.18f * _facing;
                    _scaleY = 0.80f;
                    _startAng = _aimAngle + 2.35f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.16f; // ~418°
                    break;
                default: // 540° Event Horizon Reap (1.5 оборота непрерывной двухплоскостной круговой казни!)
                    _swingDir = _facing;
                    _planeRot = _aimAngle + 0.14f * _facing;
                    _planeRot2 = _aimAngle - 0.44f * _facing;
                    _scaleY = 0.48f;
                    _scaleY2 = 0.72f;
                    _startAng = _aimAngle - 2.55f * _facing;
                    _totalSpan = MathHelper.TwoPi * 1.50f; // Ровно 540° плавного ускоряющегося вращения!
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.08f, 1 => 0.16f, 2 => 0.24f, 3 => -0.06f, _ => -0.24f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.95f }, owner.MountedCenter);
                if (IsTwinOrbit)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.36f, Volume = 0.84f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Второй тик урона на Twin-Orbit (Шаг 3) и финальный крит-виток на 540° Reap (Шаг 5)!
        if (!_secondTickReset && ((IsTwinOrbit && t >= 0.42f) || (IsFinale540 && t >= 0.50f)))
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();
            if (IsFinale540 && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.34f, Volume = 1.0f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.08f, Volume = 0.92f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 60f, 28, 13f, 54f, HotMagenta, EventWhite, 0.89f, 8, 18, 1.52f);
                if (Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, _aimDir, 7.2f, 11f, 10, 1400f));
            }
        }

        float ease = SmoothCircularEase(t);
        _sweptRad = _totalSpan * ease;
        _bladeAng = _startAng + _swingDir * _sweptRad;
        _bladeAng2 = (_aimAngle + 2.45f * _facing) - _swingDir * (_sweptRad * (IsFinale540 ? 0.92f : 1.0f));

        // Проецируем орбитальный угол в 2.5D-плоскость взмаха для естественного перспективного вращения косы в руке
        float rawVisAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float visAng = rawVisAng;
        if (_hasPrevExitBlend && _age <= 3)
        {
            float blend01 = _age / 3f;
            float diff = MathHelper.WrapAngle(rawVisAng - _prevExitVisAng);
            visAng = _prevExitVisAng + diff * (blend01 * blend01 * (3f - 2f * blend01));
        }
        _lastVisAng = visAng;

        float fArm = visAng - MathHelper.PiOver2;
        float bArm = fArm - 0.22f * _swingDir;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);

        // Лёгкий вынос кисти по орбите на пике реза -> ощущение длинной двухметровой косы на полном круге!
        float peakExtend = MathF.Sin(t * MathHelper.Pi) * 10f;
        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm) + visAng.ToRotationVector2() * peakExtend;
        bool flip = _swingDir < 0;
        float drawRot = visAng + (flip ? -CeaselessMaw.ScytheTipAngle : CeaselessMaw.ScytheTipAngle);
        float sc = IsFinale540 ? 0.61f : (ComboStep >= 2 ? 0.58f : 0.56f);
        float glow = IsFinale540 ? 3.15f : (2.35f + ComboStep * 0.16f);

        cp.ReportActivePose(hand, drawRot, flip, sc, glow);
        cp.ReportBladeMistStrength(IsFinale540 ? 1.05f : (0.76f + ComboStep * 0.06f));

        // Плавные afterimage вращающейся косы (особенно на 360° / 420° / 540°!)
        int aiStep = ComboStep >= 2 ? 2 : 3;
        if (_age % aiStep == 0)
            cp.RecordScytheAfterimage(hand, drawRot, flip, sc, maxAge: ComboStep >= 2 ? 11 : 8);

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        // Мягкое появление и бесшовный выход на 0.88f для плавной передачи в CeaselessVoidSlashDissolve.fx!
        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);

        float sweptVis = Math.Clamp((_sweptRad - 0.14f) / 0.45f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float maxArc = ComboStep >= 2 ? 5.85f : 4.65f;
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.30f, maxArc);

        // Основной круговой космический Nebula-шлейф
        EffectDrawing.DrawCeaselessVoidSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f,
            IsFinale540 ? 1.0f : (0.86f + ComboStep * 0.03f),
            Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        // Вторая пересекающаяся 3D-орбита на Twin-Orbit (Шаг 3) и Event Horizon 540° (Шаг 5)!
        if (IsTwinOrbit || IsFinale540)
        {
            float secOp = IsFinale540 ? (0.88f * MathF.Min(1f, t * 2.4f)) : 0.94f;
            EffectDrawing.DrawCeaselessVoidSlash(
                Main.spriteBatch, pivot, ReachPx * (IsFinale540 ? 0.91f : 0.95f), _bladeAng2, -_swingDir,
                Math.Clamp(dynArc * 0.92f, 0.30f, 5.75f), _planeRot2, _scaleY2,
                env * sweptVis * secOp, 0.96f,
                Projectile.identity * 11.7f + ComboStep * 3.1f
            );
        }

        // Острая космическая искра-резак на ведущем острие дуги!
        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsFinale540 ? 295f : (185f + ComboStep * 18f)) * env * sweptVis,
            IsFinale540 ? 18f : 12f,
            AbyssBlack, ComboStep % 2 == 1 ? StarCyan : HotMagenta, EventWhite,
            0.92f * env * sweptVis, 0.64f
        );

        return false;
    }
}

/// <summary>
/// Исполняет боевые ПКМ-ветки Ceaseless Maw (v78 Rework!):
/// - Mode 0 (Branch 0): резкий удар снизу-вверх + выпуск абсолютно-хоминговой Чёрной Дыры;
/// - Mode 10 (Branch 0 Follow-up): 0.7с полной неуязвимости — телепорт в Чёрную Дыру со взрывом + 360° на пол-экрана -> безопасный телепорт;
/// - Mode 1 (Branch 1 GRAV REWORK): мощный выпад с ВЕРТИКАЛЬНЫМ ударом в ~30% экрана (585px), выбросами туманности по всей кромке шлейфа
///   и вперёд, следом разреза + долгими созвездиями afterimage, и спавном 2 ОРБИТАЛЬНЫХ Чёрных Дыр вокруг каждой задетой цели!
/// - Mode 11 (Branch 1 Perfect Graze <=30px): 1.0с полной неуязвимости — Z-глубина -> парабола -> сокрушительный удар (+2 орб. дыры!) -> >=400px безопасный выход;
/// - Mode 2 (Branch 2 RIFT REWORK): БЕЗ 5 чёрных дыр! Горизонтальный -> Вертикальный вокруг босса ДВАЖДЫ (contact immune + 50% proj DR) ->
///   телепорт В БОССА (полная неуязвимость!) с раскрутом косы на 50% экрана в 3D-шлейфе Kill Aura + взрыв UNIVERSE COLLAPSE ->
///   телепорт в ближайшую безопасную точку минимум в 500px от босса (камера залочена на цели, 108t ~1.80с)!
/// </summary>
public sealed class CeaselessMawRmbHoldout : ModProjectile
{
    public override string Texture => CeaselessMaw.AssetPath;

    public const int ModeBranch0Launch = 0;
    public const int ModeBranch1GravityDash = 1;
    public const int ModeBranch2FiveHoles = 2;
    public const int ModeBranch0Followup = 10;
    public const int ModeBranch1ZDepthParabola = 11;

    private const int Branch0LaunchTicks = 16;
    private const int Branch0FollowupTotalTicks = 42;
    private const int Branch1GravTotalTicks = 24;       // 6t выпад + 18t гигантский вертикальный разрез 30% экрана!
    private const float GravVerticalReachPx = 585f;     // ~30% экрана вертикальный удар!
    private const int Branch1ZDepthTotalTicks = 60;

    // RIFT (Mode 2) — быстрее и плотнее (~1.80с вместо 2.30с!)
    private const int RiftStrikeDur = 14;               // 4 удара вокруг босса: H -> V -> H -> V (1..56t)
    private const int RiftFourStrikesEnd = 56;
    private const int RiftCollapseTick = 86;            // Взрыв UNIVERSE COLLAPSE!
    private const int RiftExitTeleportTick = 100;       // Телепорт в безопасную точку >=500px от босса!
    private const int RiftTotalTicks = 108;
    private const float RiftKillAuraRadiusPx = 510f;    // ~50% экрана (1020px диаметр!) 3D Kill Aura!
    private const int TrailCap = 22;

    private static readonly Color AbyssBlack = new(4, 6, 26);
    private static readonly Color BurgundyGlow = new(194, 18, 76);
    private static readonly Color UltraViolet = new(118, 18, 224);
    private static readonly Color HotMagenta = new(248, 46, 212);
    private static readonly Color EventWhite = new(255, 244, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile SingularityDetonateWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = EventWhite,
            MidColor = HotMagenta,
            TrailColor = AbyssBlack,
            StartRadiusPx = 28f,
            MaxRadiusPx = 560f,
            EdgeThicknessPx = 36f,
            TrailLengthPx = 168f,
            EdgeJaggednessPx = 24f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.74f,
            FlowSpeed = 7.2f,
            ExpandEasePower = 2.02f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile UniverseCollapseWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = EventWhite,
            MidColor = BurgundyGlow,
            TrailColor = AbyssBlack,
            StartRadiusPx = 36f,
            MaxRadiusPx = 660f,
            EdgeThicknessPx = 42f,
            TrailLengthPx = 195f,
            EdgeJaggednessPx = 26f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.76f,
            FlowSpeed = 7.4f,
            ExpandEasePower = 1.98f
        };

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int Mode => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;

    private Vector2 _originCenter;
    private Vector2 _targetAnchorWorld;
    private Vector2 _safeExitWorld;
    private Vector2 _parabolaStartWorld;
    private Vector2 _parabolaPeakWorld;
    private bool _didImpact;
    private int _impactAge = 99;
    private float _zScaleVisual = 1f;

    // RIFT state
    private int _riftTargetIdx = -1;
    private int _riftStrikeIdx = -1;
    private bool _riftCurIsVertical;
    private bool _riftCollapsed;
    private int _riftCollapseAge = 99;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 140;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Mode switch
    {
        ModeBranch0Launch => (_age >= 2 && _age <= Branch0LaunchTicks - 2) ? null : false,
        ModeBranch0Followup => (_age >= 1 && _age <= 34) ? null : false,
        ModeBranch1GravityDash => (_age >= 6 && _age <= Branch1GravTotalTicks - 2) ? null : false,
        ModeBranch1ZDepthParabola => (_didImpact && _impactAge >= 0 && _impactAge <= 8) ? null : false,
        ModeBranch2FiveHoles => (_age >= 2 && _age <= RiftExitTeleportTick - 2) ? null : false,
        _ => false
    };

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (Mode == ModeBranch1GravityDash)
        {
            Vector2 piv = owner.MountedCenter + new Vector2(_facing * 56f, 0f);
            Vector2 nearG = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 dG = nearG - piv;
            return dG.LengthSquared() <= GravVerticalReachPx * GravVerticalReachPx && dG.X * _facing >= -165f;
        }

        Vector2 center = Mode == ModeBranch1ZDepthParabola && _didImpact
            ? _targetAnchorWorld
            : (Mode == ModeBranch2FiveHoles && _age > RiftFourStrikesEnd ? _targetAnchorWorld : owner.MountedCenter);
        float rad = Mode switch
        {
            ModeBranch0Launch => 360f,
            ModeBranch0Followup => 560f,
            ModeBranch1ZDepthParabola => 580f,
            ModeBranch2FiveHoles => _age > RiftFourStrikesEnd ? (_riftCollapsed ? 640f : RiftKillAuraRadiusPx) : 455f,
            _ => 340f
        };
        Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, center) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = Mode switch
        {
            ModeBranch0Launch => 1.25f,
            ModeBranch0Followup => 1.45f,
            ModeBranch1GravityDash => 2.75f,
            ModeBranch1ZDepthParabola => 4.85f,
            ModeBranch2FiveHoles => _riftCollapsed ? 4.80f : (_age > RiftFourStrikesEnd ? 1.15f : 1.75f),
            _ => 1.5f
        };
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += 52;
        if (Mode is ModeBranch0Followup or ModeBranch1GravityDash or ModeBranch1ZDepthParabola
            || (Mode == ModeBranch2FiveHoles && (_riftCollapsed || _age <= RiftFourStrikesEnd)))
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        // GRAV (и Z-парабола): по КАЖДОЙ задетой цели спавним 2 орбитальные Чёрные Дыры!
        if ((Mode == ModeBranch1GravityDash || Mode == ModeBranch1ZDepthParabola) && owner.active && !target.CountsAsACritter)
            CeaselessArenaBlackHole.SpawnTwoOrbitingHoles(Projectile.GetSource_FromThis(), owner, target, Projectile.damage, Projectile.knockBack);

        if (!Main.dedServ)
        {
            Vector2 hitDir = Mode switch
            {
                ModeBranch1ZDepthParabola => (_targetAnchorWorld - _parabolaStartWorld).SafeNormalize(Vector2.UnitY),
                ModeBranch1GravityDash => new Vector2(_facing, 0f),
                _ => (target.Center - owner.MountedCenter).SafeNormalize(_aimDir)
            };
            float ejSize = Mode switch
            {
                ModeBranch1ZDepthParabola => 490f,
                ModeBranch0Followup => 420f,
                ModeBranch1GravityDash => 410f,
                ModeBranch2FiveHoles => _riftCollapsed ? 500f : 365f,
                _ => 335f
            };
            float rmbPwr = Mode switch
            {
                ModeBranch1ZDepthParabola => 1.05f,
                ModeBranch0Followup => 0.92f,
                ModeBranch1GravityDash => 0.95f,
                ModeBranch2FiveHoles => _riftCollapsed ? 1.08f : (_age > RiftFourStrikesEnd ? 0.72f : 0.82f),
                _ => 0.68f
            };
            if (owner.active)
                owner.GetModPlayer<CeaselessMawPlayer>().TriggerBladeHitFlash(rmbPwr);
            CeaselessVoidAfterglowSystem.EmitCosmicEjection(target.Center, hitDir, sizePx: ejSize, maxAge: 56);
            CeaselessVoidAfterglowSystem.EmitHitImpact(target.Center, hitDir, power01: rmbPwr, isCrit: hit.Crit || rmbPwr >= 0.85f);
        }
    }

    private void PushTrail(Vector2 pt)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pt;
        _trailCount = keep + 1;
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var cp = owner.GetModPlayer<CeaselessMawPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _originCenter = owner.MountedCenter;
            _trailCount = 0;

            switch (Mode)
            {
                case ModeBranch0Launch:
                    Projectile.timeLeft = Branch0LaunchTicks + 2;
                    break;
                case ModeBranch0Followup:
                    Projectile.timeLeft = Branch0FollowupTotalTicks + 2;
                    Projectile.localNPCHitCooldown = 8;
                    cp.KeepCombatProtection(contactImmuneTicks: Branch0FollowupTotalTicks + 4, fullImmuneTicks: Branch0FollowupTotalTicks + 4);
                    break;
                case ModeBranch1GravityDash:
                    Projectile.timeLeft = Branch1GravTotalTicks + 2;
                    cp.KeepCombatProtection(contactImmuneTicks: Branch1GravTotalTicks + 6);
                    break;
                case ModeBranch1ZDepthParabola:
                    Projectile.timeLeft = Branch1ZDepthTotalTicks + 2;
                    cp.KeepCombatProtection(contactImmuneTicks: Branch1ZDepthTotalTicks + 4, fullImmuneTicks: Branch1ZDepthTotalTicks + 4);
                    break;
                default: // ModeBranch2FiveHoles (RIFT REWORK!)
                    Projectile.timeLeft = RiftTotalTicks + 4;
                    Projectile.localNPCHitCooldown = -1;
                    cp.KeepCombatProtection(contactImmuneTicks: RiftFourStrikesEnd + 4, projDrTicks: RiftFourStrikesEnd + 4, projDrRatio: 0.50f);
                    break;
            }
        }

        _age++;
        _impactAge++;
        _riftCollapseAge++;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // MODE 0 (Branch 0): Резкий удар снизу-вверх + выпуск абсолютно-хоминговой Чёрной Дыры!
        // =====================================================================
        if (Mode == ModeBranch0Launch)
        {
            Projectile.timeLeft = Math.Max(1, Branch0LaunchTicks - _age + 1);
            owner.ChangeDir(_facing);

            if (_age == 3)
            {
                if (Projectile.owner == Main.myPlayer)
                {
                    NPC? prio = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2200f);
                    Vector2 launchDir = prio != null
                        ? (prio.Center - owner.MountedCenter).SafeNormalize(_aimDir)
                        : _aimDir;

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter + launchDir * 36f,
                        launchDir * 19.5f,
                        ModContent.ProjectileType<CeaselessHomingBlackHole>(),
                        Projectile.damage,
                        4.5f,
                        Projectile.owner
                    );
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.96f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.15f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + new Vector2(_facing * 32f, 0f), 18, 11f, 42f, UltraViolet, EventWhite, 0.89f, 7, 15, 1.32f);
                }
            }

            float t = MathHelper.Clamp(_age / (float)Branch0LaunchTicks, 0f, 1f);
            float fwd = _facing > 0 ? 0f : MathHelper.Pi;
            _swingDir = -_facing;
            _sweptRad = 3.95f * EaseOutExpo(t);
            _bladeAng = (fwd + 1.95f * _facing) + _swingDir * _sweptRad;

            float arm = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.14f * _facing);
            bool flip = _swingDir < 0;
            cp.ReportActivePose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm), _bladeAng + (flip ? -0.8238f : 0.8238f), flip, 0.58f, 2.85f);
            Projectile.Center = owner.MountedCenter;
            if (_age >= Branch0LaunchTicks)
            {
                if (!Main.dedServ)
                    CeaselessVoidAfterglowSystem.EmitSlash(owner.MountedCenter + new Vector2(_facing * 32f, 0f), 360f, _bladeAng, _swingDir, 3.85f, 0f, 0.94f, 0.88f, 1.0f, 34);
                Projectile.Kill();
            }
            return;
        }

        // =====================================================================
        // MODE 10 (Branch 0 Follow-up): 0.70с неуязвимость — телепорт в ЧД со взрывом + 360° на пол-экрана!
        // =====================================================================
        if (Mode == ModeBranch0Followup)
        {
            Projectile.timeLeft = Math.Max(1, Branch0FollowupTotalTicks - _age + 1);
            cp.KeepCombatProtection(contactImmuneTicks: 8, fullImmuneTicks: 8);
            cp.KeepVoidAfterimages(8);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (_age == 1)
            {
                Vector2 safeHole = SafeCombatPositionFinder.FindSafeTileCenter(owner, Projectile.Center);
                _targetAnchorWorld = safeHole;
                CeaselessVoidAfterglowSystem.EmitSpatialSeam(_originCenter, safeHole, 32f, 32);
                owner.position = MeleeMotionHelper.ClampToWorld(safeHole - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                _impactAge = 0;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 1.0f }, safeHole);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = 1.0f }, safeHole);
                    EffectDrawing.SpawnParallaxNeedleWave(safeHole, 48, 15f, 68f, HotMagenta, EventWhite, 0.89f, 10, 22, 1.72f);
                    EffectDrawing.SpawnCeaselessNebulaBurst(safeHole, 28, 6f, 26f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, safeHole, -0.36f, 0.88f, 0.16f, owner.HeldItem, 0.96f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(safeHole, Vector2.UnitY, 10.5f, 12f, 14, 1800f));
                    }
                }
            }

            if (_age <= 34)
            {
                owner.velocity *= 0.65f;
                float sp = _age / 34f;
                _bladeAng = _facing * MathHelper.TwoPi * 3.0f * EaseOutExpo(sp);
                cp.ReportSomersault(_bladeAng);
                if (_age % 10 == 0 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f + sp * 0.35f, Volume = 0.96f }, owner.MountedCenter);
                if (_age == 34 && !Main.dedServ)
                    CeaselessVoidAfterglowSystem.EmitSlash(owner.MountedCenter, 560f, _bladeAng, _facing, 5.95f, 0.14f * _facing, 0.50f, 0.90f, 1.0f, 38);
            }
            else if (_age == 35)
            {
                Vector2 fromPos = owner.MountedCenter;
                _safeExitWorld = SafeCombatPositionFinder.FindNearestSafeEscapePoint(owner, fromPos, 210f, 360f);
                owner.position = MeleeMotionHelper.ClampToWorld(_safeExitWorld - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = (_safeExitWorld - fromPos).SafeNormalize(Vector2.UnitX) * 4.5f;
                owner.fullRotation = 0f;
                CeaselessVoidAfterglowSystem.EmitSpatialSeam(fromPos, _safeExitWorld, 24f, 26);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.32f, Volume = 0.92f }, _safeExitWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_safeExitWorld, 20, 11f, 44f, UltraViolet, EventWhite, 0.89f, 7, 15, 1.38f);
                }
            }

            owner.ChangeDir(_facing);
            float arm = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.14f * _facing);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm);
            bool flip = _facing < 0;
            float rot = _bladeAng + (flip ? -0.8238f : 0.8238f);
            cp.ReportActivePose(hand, rot, flip, 0.62f, 3.25f);
            if (_age % 2 == 0)
                cp.RecordScytheAfterimage(hand, rot, flip, 0.62f, 12);
            Projectile.Center = owner.MountedCenter;

            if (_age >= Branch0FollowupTotalTicks)
                Projectile.Kill();
            return;
        }

        // =====================================================================
        // MODE 1 (Branch 1 — GRAV REWORK!):
        // Мощный выпад вперёд + вертикальный удар в ~30% экрана (585px) + выбросы туманности по всей кромке шлейфа и вперёд +
        // долгие созвездия afterimage позади + спавн 2 орбитальных Чёрных Дыр на каждой задетой цели!
        // =====================================================================
        if (Mode == ModeBranch1GravityDash)
        {
            Projectile.timeLeft = Math.Max(1, Branch1GravTotalTicks - _age + 1);
            cp.KeepCombatProtection(contactImmuneTicks: 8);
            cp.KeepVoidAfterimages(10);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (_age == 1)
            {
                NPC? prio = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1550f);
                Vector2 lungeDir = prio != null
                    ? (prio.Center - owner.MountedCenter).SafeNormalize(_aimDir)
                    : _aimDir;
                _aimDir = lungeDir;
                _aimAngle = lungeDir.ToRotation();
                _facing = lungeDir.X >= 0f ? 1 : -1;

                float lungeDist = prio != null ? Math.Clamp(Vector2.Distance(owner.MountedCenter, prio.Center) - 125f, 115f, 240f) : 175f;
                _targetAnchorWorld = SafeCombatPositionFinder.FindSafeTileCenter(owner, owner.MountedCenter + lungeDir * lungeDist);

                // За персонажем сразу остаётся пространственный след туманности и долгие созвездия-афтеримейджи!
                CeaselessVoidAfterglowSystem.EmitSpatialSeam(_originCenter, _targetAnchorWorld, 30f, 36);
                for (int k = 0; k < 3; k++)
                    CeaselessVoidAfterglowSystem.EmitLingeringConstellationAfterimage(Vector2.Lerp(_originCenter, _targetAnchorWorld, (k + 0.5f) / 3f) + Main.rand.NextVector2Circular(36f, 36f), scalePx: 34f + k * 8f, maxAge: 155);

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.18f, Volume = 0.94f }, owner.MountedCenter);
            }

            if (_age <= 6)
            {
                int rem = Math.Max(1, 6 - _age + 1);
                Vector2 step = (_targetAnchorWorld - owner.MountedCenter) / rem;
                MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = step;
                PushTrail(owner.MountedCenter);

                float prepA = (_facing > 0 ? 0f : MathHelper.Pi) - 2.10f * _facing;
                float pArm = prepA - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, pArm);
                Vector2 pHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, pArm);
                bool pFlip = _facing < 0;
                float pRot = prepA + (pFlip ? -0.8238f : 0.8238f);
                cp.ReportActivePose(pHand, pRot, pFlip, 0.60f, 2.95f);
                if (_age % 2 == 0)
                    cp.RecordScytheAfterimage(pHand, pRot, pFlip, 0.60f, 15);
                owner.ChangeDir(_facing);
                Projectile.Center = owner.MountedCenter;
                return;
            }

            // Мощный вертикальный удар в ~30% экрана (585px) + раскидывание туманности по всей кромке шлейфа и вперёд!
            int sAge = _age - 6;
            if (sAge == 1)
            {
                owner.velocity = new Vector2(_facing * 5.0f, 0f);
                Projectile.ResetLocalNPCHitImmunity();
                Vector2 piv = owner.MountedCenter + new Vector2(_facing * 56f, 0f);
                Vector2 fwdDir = new(_facing, 0f);

                // Мощный выброс туманности вперёд + раскидывание тумана вдоль всей кромки вертикального шлейфа!
                CeaselessVoidAfterglowSystem.EmitCosmicEjection(piv + fwdDir * 85f, fwdDir, sizePx: 455f, maxAge: 64);
                float[] rimAngles = new float[] { -1.35f, -0.55f, 0.45f, 1.30f };
                for (int r = 0; r < rimAngles.Length; r++)
                {
                    float wAng = (_facing > 0 ? rimAngles[r] : (MathHelper.Pi - rimAngles[r]));
                    Vector2 rimDir = wAng.ToRotationVector2();
                    Vector2 rimPt = piv + rimDir * (GravVerticalReachPx * 0.72f);
                    CeaselessVoidAfterglowSystem.EmitCosmicEjection(rimPt, rimDir, sizePx: 270f, maxAge: 54);
                    CeaselessVoidAfterglowSystem.EmitLingeringConstellationAfterimage(rimPt, scalePx: 38f, maxAge: 160);
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.34f, Volume = 1.0f }, piv);
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.05f, Volume = 0.96f }, piv);
                    EffectDrawing.SpawnParallaxNeedleWave(piv, 36, 14f, 60f, HotMagenta, EventWhite, 0.89f, 9, 20, 1.58f, coneAngle: fwdDir.ToRotation(), coneSpread: 1.55f);
                    EffectDrawing.SpawnCeaselessNebulaBurst(piv + fwdDir * 95f, 24, 6f, 24f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(piv, fwdDir, 9.2f, 12f, 12, 1600f));
                }
            }

            float st = MathHelper.Clamp(sAge / (float)(Branch1GravTotalTicks - 6), 0f, 1f);
            float fwdA = _facing > 0 ? 0f : MathHelper.Pi;
            _swingDir = _facing;
            _sweptRad = 4.25f * EaseOutExpo(st);
            _bladeAng = (fwdA - 2.10f * _facing) + _swingDir * _sweptRad;

            owner.ChangeDir(_facing);
            float gArm = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, gArm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, gArm - 0.14f * _facing);
            Vector2 gHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, gArm);
            bool gFlip = _swingDir < 0;
            float gRot = _bladeAng + (gFlip ? -0.8238f : 0.8238f);
            cp.ReportActivePose(gHand, gRot, gFlip, 0.62f, 3.25f);
            cp.ReportBladeMistStrength(1.05f);
            if (sAge % 2 == 0)
                cp.RecordScytheAfterimage(gHand, gRot, gFlip, 0.62f, 16);
            Projectile.Center = owner.MountedCenter;

            if (_age >= Branch1GravTotalTicks)
            {
                if (!Main.dedServ)
                {
                    // Оставляем текущий вертикальный разрез, который разлетится в бесформенный туман!
                    CeaselessVoidAfterglowSystem.EmitSlash(owner.MountedCenter + new Vector2(_facing * 56f, 0f), GravVerticalReachPx, _bladeAng, _swingDir, 4.10f, 0f, 0.96f, 0.92f, 1.0f, 38);
                }
                Projectile.Kill();
            }
            return;
        }

        // =====================================================================
        // MODE 11 (Branch 1 PERFECT GRAZE <=30px): 1.00с неуязвимость — Z-глубина -> парабола -> удар -> >=400px выход!
        // =====================================================================
        if (Mode == ModeBranch1ZDepthParabola)
        {
            Projectile.timeLeft = Math.Max(1, Branch1ZDepthTotalTicks - _age + 1);
            cp.KeepCombatProtection(contactImmuneTicks: 10, fullImmuneTicks: 10);
            cp.KeepVoidAfterimages(8);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (_age == 1)
            {
                NPC? prio = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1950f);
                _targetAnchorWorld = prio != null ? prio.Center : (owner.MountedCenter + _aimDir * 420f);
                _parabolaStartWorld = owner.MountedCenter + new Vector2(-_facing * 180f, -290f);
                _parabolaPeakWorld = Vector2.Lerp(_parabolaStartWorld, _targetAnchorWorld, 0.45f) + new Vector2(0f, -310f);
                _facing = _targetAnchorWorld.X >= _parabolaStartWorld.X ? 1 : -1;

                CeaselessVoidAfterglowSystem.EmitSpatialSeam(_originCenter, _parabolaStartWorld, 28f, 30);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.25f, Volume = 0.96f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 32, 13f, 56f, UltraViolet, EventWhite, 0.89f, 9, 18, 1.56f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, EventWhite, "✦ Z-DEPTH SINGULARITY PARABOLA! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.40f, 0.90f, 0.16f, owner.HeldItem, 1.0f);
                    }
                }
            }

            if (_age <= 42)
            {
                NPC? liveTgt = CombatTargetingHelper.FindBossOrHighestHpTarget(_targetAnchorWorld, 900f);
                if (liveTgt != null)
                    _targetAnchorWorld = Vector2.Lerp(_targetAnchorWorld, liveTgt.Center, 0.25f);

                float u = MathHelper.Clamp(_age / 42f, 0f, 1f);
                float uEase = u * u * (3f - 2f * u);
                float inv = 1f - uEase;
                Vector2 paraPos = (inv * inv) * _parabolaStartWorld + (2f * inv * uEase) * _parabolaPeakWorld + (uEase * uEase) * _targetAnchorWorld;
                owner.position = MeleeMotionHelper.ClampToWorld(paraPos - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                PushTrail(owner.MountedCenter);

                _zScaleVisual = MathHelper.Lerp(0.28f, 1.42f, MathF.Pow(u, 1.55f));
                cp.ReportZDepthAlpha(MathHelper.Lerp(0.24f, 1.0f, MathF.Pow(u, 0.85f)), 4);

                _bladeAng = _facing * MathHelper.TwoPi * 4.0f * u;
                cp.ReportSomersault(_bladeAng);

                if (_age == 42)
                {
                    _didImpact = true;
                    _impactAge = 0;
                    _zScaleVisual = 1.0f;
                    owner.fullRotation = 0f;
                    Projectile.ResetLocalNPCHitImmunity();

                    CeaselessVoidAfterglowSystem.EmitSlash(_targetAnchorWorld, 560f, _facing * 0.4f, _facing, 5.95f, 0.25f, 0.44f, 0.94f, 1.0f, 38);
                    CeaselessVoidAfterglowSystem.EmitSlash(_targetAnchorWorld, 500f, -_facing * 0.4f, -_facing, 5.65f, -0.55f, 0.52f, 0.88f, 1.0f, 38);

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.0f }, _targetAnchorWorld);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.40f, Volume = 1.0f }, _targetAnchorWorld);
                        EffectDrawing.SpawnParallaxNeedleWave(_targetAnchorWorld, 56, 15f, 72f, HotMagenta, EventWhite, 0.89f, 10, 24, 1.78f);
                        EffectDrawing.SpawnCeaselessNebulaBurst(_targetAnchorWorld, 34, 6f, 28f);
                        if (Projectile.owner == Main.myPlayer)
                        {
                            WeaponScreenEffectSystem.TriggerFisheye(owner, _targetAnchorWorld, -0.42f, 0.92f, 0.16f, owner.HeldItem, 1.0f);
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_targetAnchorWorld, Vector2.UnitY, 13.5f, 12f, 16, 2000f));
                        }
                    }
                }
            }
            else if (_age == 48)
            {
                Vector2 fromPos = owner.MountedCenter;
                _safeExitWorld = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner, fromPos, 240f, 440f, avoidCenter: _targetAnchorWorld, minDistFromAvoid: 400f
                );
                owner.position = MeleeMotionHelper.ClampToWorld(_safeExitWorld - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = (_safeExitWorld - fromPos).SafeNormalize(Vector2.UnitX) * 4.0f;
                CeaselessVoidAfterglowSystem.EmitSpatialSeam(fromPos, _safeExitWorld, 28f, 28);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 0.94f }, _safeExitWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_safeExitWorld, 22, 11f, 44f, UltraViolet, EventWhite, 0.89f, 7, 15, 1.38f);
                }
            }

            owner.ChangeDir(_facing);
            float zArm = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, zArm);
            Vector2 zHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, zArm);
            bool zFlip = _facing < 0;
            float zRot = _bladeAng + (zFlip ? -0.8238f : 0.8238f);
            cp.ReportActivePose(zHand, zRot, zFlip, 0.56f * Math.Clamp(_zScaleVisual, 0.35f, 1.35f), 3.15f);
            Projectile.Center = owner.MountedCenter;

            if (_age >= Branch1ZDepthTotalTicks)
                Projectile.Kill();
            return;
        }

        // =====================================================================
        // MODE 2 (Branch 2 — RIFT REWORK!, КД 40с, 108t ~1.80с):
        // 1) Первые 4 удара (1..56t): Горизонтальный -> Вертикальный -> Горизонтальный -> Вертикальный вокруг босса!
        //    Защита: БЕЗ контактного урона + снаряды наносят на 50% меньше урона!
        // 2) Финал (57..100t): ПОЛНАЯ НЕУЯЗВИМОСТЬ! Телепорт прямо В БОССА + 50% экрана 3D Kill Aura + взрыв UNIVERSE COLLAPSE!
        // 3) Выход (101..108t): телепорт в ближайшую безопасную точку минимум в 500px от босса!
        // Камера плавно залочена на цели и мягко возвращается к игроку!
        // =====================================================================
        Projectile.timeLeft = Math.Max(1, RiftTotalTicks - _age + 1);
        cp.KeepVoidAfterimages(8);
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (_age == 1)
        {
            NPC? prio = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 1850f);
            _riftTargetIdx = prio != null ? prio.whoAmI : -1;
            _targetAnchorWorld = prio != null ? prio.Center : (owner.MountedCenter + _aimDir * 300f);
        }

        if (_riftTargetIdx >= 0 && _riftTargetIdx < Main.maxNPCs && Main.npc[_riftTargetIdx].active && Main.npc[_riftTargetIdx].life > 0)
            _targetAnchorWorld = Vector2.Lerp(_targetAnchorWorld, Main.npc[_riftTargetIdx].Center, 0.42f);

        if (_age < RiftExitTeleportTick)
            owner.GetModPlayer<CombatCameraLockPlayer>().RequestFocus(_targetAnchorWorld, holdTicks: 4);

        // ФАЗА 1 (1..56t): Горизонтальный -> Вертикальный -> Горизонтальный -> Вертикальный вокруг босса!
        // Contact immune + 50% projectile DR (НЕ полная неуязвимость!)
        if (_age <= RiftFourStrikesEnd)
        {
            cp.KeepCombatProtection(contactImmuneTicks: 8, projDrTicks: 8, projDrRatio: 0.50f);

            int sIdx = Math.Clamp((_age - 1) / RiftStrikeDur, 0, 3);
            int localAge = (_age - 1) % RiftStrikeDur;
            bool isVert = (sIdx % 2 == 1); // 0: Horiz, 1: Vert, 2: Horiz, 3: Vert!
            _riftCurIsVertical = isVert;

            if (sIdx != _riftStrikeIdx)
            {
                _riftStrikeIdx = sIdx;
                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = -1;

                Vector2 prevPos = owner.MountedCenter;
                // Позиционируем вокруг босса с разных сторон (слева -> снизу-справа -> справа -> сверху-слева!)
                Vector2 offset = sIdx switch
                {
                    0 => new Vector2(-185f, 0f),
                    1 => new Vector2(155f, 95f),
                    2 => new Vector2(185f, 0f),
                    _ => new Vector2(-155f, -85f)
                };
                Vector2 dest = SafeCombatPositionFinder.FindSafeTileCenter(owner, _targetAnchorWorld + offset);
                owner.position = MeleeMotionHelper.ClampToWorld(dest - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                _facing = _targetAnchorWorld.X >= dest.X ? 1 : -1;
                _aimDir = (_targetAnchorWorld - dest).SafeNormalize(new Vector2(_facing, 0f));
                _aimAngle = _aimDir.ToRotation();
                _swingDir = isVert ? -_facing : _facing;

                CeaselessVoidAfterglowSystem.EmitSpatialSeam(prevPos, dest, 28f, 28);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = isVert ? -0.26f : 0.08f, Volume = 0.98f }, dest);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.25f + sIdx * 0.05f, Volume = 0.85f }, dest);
                    EffectDrawing.SpawnParallaxNeedleWave(dest, 20, 12f, 46f, HotMagenta, EventWhite, 0.89f, 7, 16, 1.42f);
                }
            }

            float lt = MathHelper.Clamp(localAge / (float)(RiftStrikeDur - 1), 0f, 1f);
            float baseFwd = _facing > 0 ? 0f : MathHelper.Pi;
            _sweptRad = 4.15f * EaseOutExpo(lt);
            _bladeAng = (isVert ? (baseFwd + 2.05f * _facing) : (baseFwd - 2.05f * _facing)) + _swingDir * _sweptRad;

            if (localAge == RiftStrikeDur - 1 && !Main.dedServ)
            {
                CeaselessVoidAfterglowSystem.EmitSlash(
                    owner.MountedCenter + _aimDir * 42f, 465f, _bladeAng, _swingDir, 4.00f,
                    0f, isVert ? 0.96f : 0.30f, opacity: 0.90f, rift: 1.0f, maxAge: 34
                );
            }
        }
        // ФАЗА 2 (57..100t): ПОЛНАЯ НЕУЯЗВИМОСТЬ — телепорт В БОССА + 50% экрана 3D Kill Aura + UNIVERSE COLLAPSE!
        else if (_age < RiftExitTeleportTick)
        {
            cp.KeepCombatProtection(contactImmuneTicks: 10, fullImmuneTicks: 10);

            if (_age == RiftFourStrikesEnd + 1)
            {
                Vector2 prevPos = owner.MountedCenter;
                Vector2 intoBoss = SafeCombatPositionFinder.FindSafeTileCenter(owner, _targetAnchorWorld);
                owner.position = MeleeMotionHelper.ClampToWorld(intoBoss - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = 5; // Частые тики 3D Kill Aura!

                CeaselessVoidAfterglowSystem.EmitSpatialSeam(prevPos, intoBoss, 36f, 34);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 1.0f }, intoBoss);
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.35f, Volume = 1.0f }, intoBoss);
                    EffectDrawing.SpawnParallaxNeedleWave(intoBoss, 36, 14f, 62f, UltraViolet, EventWhite, 0.89f, 9, 20, 1.62f);
                }
            }

            // Держимся точно в сердце босса во время 50%-экранного 3D-раскрута Kill Aura!
            owner.position = MeleeMotionHelper.ClampToWorld(_targetAnchorWorld - owner.Size * 0.5f, owner.width, owner.height);
            owner.velocity = Vector2.Zero;

            int kaAge = _age - RiftFourStrikesEnd;
            _bladeAng = _facing * MathHelper.TwoPi * (kaAge * 0.24f);
            cp.ReportSomersault(_bladeAng);

            if (kaAge % 6 == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.20f + (kaAge / 44f) * 0.45f, Volume = 0.96f }, _targetAnchorWorld);

            // ВЗРЫВ UNIVERSE COLLAPSE!
            if (!_riftCollapsed && _age >= RiftCollapseTick)
            {
                _riftCollapsed = true;
                _riftCollapseAge = 0;
                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = -1; // Мощный финальный удар коллапса!

                // 6 радиальных выбросов космоса во все стороны + 3D-шлейфы, разлетающиеся в туман!
                for (int k = 0; k < 6; k++)
                {
                    float a = (k / 6f) * MathHelper.TwoPi + 0.25f;
                    CeaselessVoidAfterglowSystem.EmitCosmicEjection(_targetAnchorWorld, a.ToRotationVector2(), sizePx: 440f, maxAge: 62);
                }
                CeaselessVoidAfterglowSystem.EmitSlash(_targetAnchorWorld, RiftKillAuraRadiusPx, _bladeAng, _facing, 5.95f, 0.18f, 0.42f, 0.94f, 1.0f, 40);
                CeaselessVoidAfterglowSystem.EmitSlash(_targetAnchorWorld, RiftKillAuraRadiusPx * 0.90f, -_bladeAng, -_facing, 5.75f, -0.62f, 0.68f, 0.88f, 1.0f, 40);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.28f, Volume = 1.0f }, _targetAnchorWorld);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, _targetAnchorWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_targetAnchorWorld, 64, 16f, 76f, HotMagenta, EventWhite, 0.89f, 10, 24, 1.84f);
                    EffectDrawing.SpawnCeaselessNebulaBurst(_targetAnchorWorld, 40, 6f, 30f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, EventWhite, "✦ UNIVERSE COLLAPSE! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _targetAnchorWorld, -0.48f, 0.94f, 0.18f, owner.HeldItem, 1.0f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_targetAnchorWorld, Vector2.UnitY, 15.0f, 12f, 18, 2200f));
                    }
                }
            }
        }
        // ФАЗА 3 (100..108t): Телепорт в ближайшую безопасную точку МИНИМУМ В 500px ОТ БОССА (полная неуязвимость на выход)!
        else
        {
            cp.KeepCombatProtection(contactImmuneTicks: 10, fullImmuneTicks: 10);
            if (_age == RiftExitTeleportTick)
            {
                Vector2 fromBoss = owner.MountedCenter;
                Vector2 awayDir = (fromBoss - _originCenter).LengthSquared() > 16f
                    ? Vector2.Normalize(_originCenter - fromBoss)
                    : new Vector2(-_facing, -0.35f);
                _safeExitWorld = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner, fromBoss, minDist: 500f, maxDist: 680f,
                    preferredDir: awayDir, avoidCenter: _targetAnchorWorld, minDistFromAvoid: 500f
                );

                owner.position = MeleeMotionHelper.ClampToWorld(_safeExitWorld - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = (_safeExitWorld - fromBoss).SafeNormalize(awayDir) * 3.5f;
                owner.fullRotation = 0f;

                CeaselessVoidAfterglowSystem.EmitSpatialSeam(fromBoss, _safeExitWorld, 30f, 30);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 0.96f }, _safeExitWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_safeExitWorld, 24, 12f, 48f, UltraViolet, EventWhite, 0.89f, 8, 16, 1.42f);
                }
            }

            if (_age >= RiftTotalTicks)
            {
                Projectile.Kill();
                return;
            }
        }

        owner.ChangeDir(_facing);
        float rArm = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, rArm);
        Vector2 rHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, rArm);
        bool rFlip = _facing < 0;
        float rRot = _bladeAng + (rFlip ? -0.8238f : 0.8238f);
        cp.ReportActivePose(rHand, rRot, rFlip, 0.60f, 3.15f);
        cp.ReportBladeMistStrength(0.98f);
        if (_age % 2 == 0)
            cp.RecordScytheAfterimage(rHand, rRot, rFlip, 0.60f, 12);
        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 center = owner.MountedCenter;
        float time = Main.GlobalTimeWrappedHourly;

        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                Mode == ModeBranch1ZDepthParabola ? MathHelper.Lerp(18f, 68f, Math.Clamp(_zScaleVisual / 1.4f, 0f, 1f)) : 46f,
                AbyssBlack, BurgundyGlow, HotMagenta, 0.86f, 0.65f
            );
        }

        if (Mode == ModeBranch0Launch)
        {
            float t = MathHelper.Clamp(_age / (float)Branch0LaunchTicks, 0f, 1f);
            float env = MathF.Sin(t * MathHelper.Pi);
            EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, center + new Vector2(_facing * 32f, 0f), 360f, _bladeAng, _swingDir, Math.Clamp(_sweptRad * 0.94f, 0.35f, 3.85f), 0f, 0.94f, env * 0.95f, 1.0f, Projectile.identity * 4.7f);
            return false;
        }

        if (Mode == ModeBranch0Followup)
        {
            float ip = MathHelper.Clamp(_impactAge / 26f, 0f, 1f);
            if (ip < 1f)
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _targetAnchorWorld, ip, in SingularityDetonateWave, opacity: 1.12f);

            if (_age <= 34)
            {
                float env = MathF.Sin(MathHelper.Clamp(_age / 34f, 0f, 1f) * MathHelper.Pi);
                EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, center, 560f, _bladeAng, _facing, 5.95f, 0.14f * _facing, 0.50f, MathF.Max(0.42f, env) * 0.96f, 1.0f, Projectile.identity * 5.3f);
                EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, center, 480f, -_bladeAng * 1.15f, -_facing, 5.65f, -0.45f * _facing, 0.68f, MathF.Max(0.34f, env) * 0.80f, 1.0f, Projectile.identity * 11.7f);
                EffectDrawing.DrawCeaselessSingularityHole(Main.spriteBatch, _targetAnchorWorld, MathHelper.Lerp(235f, 70f, _age / 34f), -0.30f, 1.0f, 0.92f, Projectile.identity * 3.1f);
            }
            return false;
        }

        if (Mode == ModeBranch1GravityDash)
        {
            if (_age > 6)
            {
                float st = MathHelper.Clamp((_age - 6) / (float)(Branch1GravTotalTicks - 6), 0f, 1f);
                float env = MathF.Sin(st * MathHelper.Pi);
                Vector2 piv = center + new Vector2(_facing * 56f, 0f);
                EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, piv, GravVerticalReachPx, _bladeAng, _swingDir, Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.15f), 0f, 0.96f, env * 0.98f, 1.0f, Projectile.identity * 6.3f);
                Vector2 tip = piv + _bladeAng.ToRotationVector2() * (GravVerticalReachPx * 0.93f);
                EffectDrawing.DrawSharpCrossFlare(tip - Main.screenPosition, _bladeAng, 0.18f, 290f * env, 17f, AbyssBlack, HotMagenta, EventWhite, 0.94f * env, 0.64f);
            }
            return false;
        }

        if (Mode == ModeBranch1ZDepthParabola)
        {
            if (!_didImpact)
            {
                EffectDrawing.DrawCeaselessSingularityHole(Main.spriteBatch, _parabolaStartWorld, 165f, -0.32f, 0.85f, 0.78f * (1f - _age / 45f), Projectile.identity * 3.3f);
                EffectDrawing.DrawCeaselessVoidSlash(Main.spriteBatch, center, 240f * _zScaleVisual, _bladeAng, _facing, 5.6f, 0.2f, 0.82f, 0.90f, 1.0f, Projectile.identity * 7.1f);
                EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.SoftShockwaveRing, center, 110f * _zScaleVisual, time * 8f, 0f, 0f, 0f, HotMagenta * 0.82f, additive: true);
                return false;
            }

            float zp = MathHelper.Clamp(_impactAge / 18f, 0f, 1f);
            float zf = 1f - zp * zp;
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _targetAnchorWorld, zp, in UniverseCollapseWave, opacity: 1.15f);
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, _targetAnchorWorld - Main.screenPosition, MathHelper.Lerp(180f, 620f, zp), time * 4.4f, AbyssBlack, HotMagenta, EventWhite, 1.18f * zf, 1.68f, 0.16f);
            EffectDrawing.DrawSharpCrossFlare(_targetAnchorWorld - Main.screenPosition, 0f, zp, 640f, 28f, AbyssBlack, UltraViolet, EventWhite, 0.96f * zf, 0.74f);
            return false;
        }

        // MODE 2 (RIFT REWORK!):
        // Фаза 1: мощные поочерёдные горизонтальный -> вертикальный разрезы вокруг босса
        if (_age <= RiftFourStrikesEnd)
        {
            int localAge = (_age - 1) % RiftStrikeDur;
            float lt = MathHelper.Clamp(localAge / (float)(RiftStrikeDur - 1), 0f, 1f);
            float env = MathF.Sin(lt * MathHelper.Pi);
            Vector2 piv = center + _aimDir * 42f;
            float sy = _riftCurIsVertical ? 0.96f : 0.30f;

            EffectDrawing.DrawCeaselessVoidSlash(
                Main.spriteBatch, piv, 465f, _bladeAng, _swingDir,
                Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.05f), 0f, sy, env * 0.98f, 1.0f, Projectile.identity * 4.9f + _riftStrikeIdx * 7.3f
            );
            Vector2 tip = piv + new Vector2(MathF.Cos(_bladeAng) * 430f, MathF.Sin(_bladeAng) * 430f * sy);
            EffectDrawing.DrawSharpCrossFlare(tip - Main.screenPosition, _bladeAng, 0.18f, 250f * env, 15f, AbyssBlack, HotMagenta, EventWhite, 0.92f * env, 0.62f);
            return false;
        }

        // Фаза 2: 50% ЭКРАНА 3D KILL AURA (5 наклонных 3D-колец туманности!) + ВЗРЫВ UNIVERSE COLLAPSE!
        if (_age < RiftExitTeleportTick)
        {
            float ka01 = MathHelper.Clamp((_age - RiftFourStrikesEnd) / (float)(RiftExitTeleportTick - RiftFourStrikesEnd), 0f, 1f);
            float rMain = RiftKillAuraRadiusPx * MathHelper.Lerp(0.55f, 1.02f, 1f - MathF.Pow(1f - MathF.Min(1f, ka01 * 1.4f), 2.4f));

            // 5 разнесённых по углам 3D-плоскостей Kill Aura (пол-экрана = ~1020px диаметр!)
            float[] rots = new float[] { 0.0f, 0.58f, -0.58f, 1.15f, -1.15f };
            float[] sys  = new float[] { 0.32f, 0.46f, 0.46f, 0.68f, 0.94f };
            float[] rMul = new float[] { 1.00f, 0.95f, 0.90f, 0.85f, 0.80f };
            for (int i = 0; i < 5; i++)
            {
                int dir = (i % 2 == 0) ? _facing : -_facing;
                EffectDrawing.DrawCeaselessVoidSlash(
                    Main.spriteBatch, _targetAnchorWorld, rMain * rMul[i],
                    _bladeAng * (i % 2 == 0 ? 1.0f : -1.18f) + i * 1.25f, dir,
                    5.95f, rots[i] + time * 0.65f * dir, sys[i], 0.88f, 1.0f, Projectile.identity * 4.1f + i * 11.7f
                );
            }

            // Растущая, а затем коллапсирующая Чёрная Дыра в сердце 3D Kill Aura!
            float holeDiam = !_riftCollapsed
                ? MathHelper.Lerp(85f, 290f, MathHelper.Clamp((_age - RiftFourStrikesEnd) / (float)(RiftCollapseTick - RiftFourStrikesEnd), 0f, 1f))
                : MathHelper.Lerp(320f, 36f, MathHelper.Clamp(_riftCollapseAge / 14f, 0f, 1f));
            EffectDrawing.DrawCeaselessSingularityHole(Main.spriteBatch, _targetAnchorWorld, holeDiam, -0.28f + time * 0.4f, 1.0f, 0.98f, Projectile.identity * 7.7f);
        }

        if (_riftCollapsed && _riftCollapseAge <= 22)
        {
            float cp01 = MathHelper.Clamp(_riftCollapseAge / 22f, 0f, 1f);
            float cf = 1f - cp01 * cp01;
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _targetAnchorWorld, cp01, in UniverseCollapseWave, opacity: 1.20f);
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, _targetAnchorWorld - Main.screenPosition, MathHelper.Lerp(210f, 720f, cp01), time * 4.6f, AbyssBlack, HotMagenta, EventWhite, 1.22f * cf, 1.70f, 0.16f);
            EffectDrawing.DrawSharpCrossFlare(_targetAnchorWorld - Main.screenPosition, 0f, cp01, 740f, 30f, AbyssBlack, BurgundyGlow, EventWhite, 0.98f * cf, 0.74f);
        }

        return false;
    }
}

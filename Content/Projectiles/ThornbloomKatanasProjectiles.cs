#nullable enable
using System;
using helluvia01.Content.Buffs;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Острый лепесток-шип Thornbloom Katanas (ai[0] > 0.5f => самонаводящийся из взорвавшегося бутона!).
/// </summary>
public sealed class ThornbloomPetalDart : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color JungleDark = new(12, 26, 12);
    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    private bool IsHoming => Projectile.ai[0] > 0.5f;
    private bool IsPink => Projectile.ai[1] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 520;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
        Projectile.timeLeft = 68;
    }

    public override void AI()
    {
        _age++;

        if (IsHoming && _age >= 8 && Projectile.velocity.LengthSquared() > 1f)
        {
            NPC? best = null;
            float bestSq = 480f * 480f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || !n.CanBeChasedBy(Projectile))
                    continue;
                float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = n;
                }
            }
            if (best != null)
            {
                float spd = Projectile.velocity.Length();
                Vector2 want = (best.Center - Projectile.Center).SafeNormalize(Projectile.velocity / spd);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity / spd, want, 0.065f).SafeNormalize(want) * spd;
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.2f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && Projectile.timeLeft % 5 == 0)
        {
            ParticleSystem.Spawn(
                IsPink ? EffectDrawing.ThornbloomPetalFlakeParticle : EffectDrawing.ThornbloomVenomNeedleParticle,
                Projectile.Center,
                -Projectile.velocity * 0.16f + Main.rand.NextVector2Circular(1.5f, 1.5f),
                scaleMult: 0.62f,
                lifetimeOverride: 11
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.55f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 5 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<ThornbloomKatanas>());
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(IsPink ? EffectDrawing.ThornbloomPetalFlakeParticle : EffectDrawing.ThornbloomSporeOrbParticle, Projectile.Center, 4, 2f, 8f, 0.55f, 0.95f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        Color mainCol = IsPink ? PlanteraMagenta : ToxicLime;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, Projectile.Center, _trail.AsSpan(0, _trailCount),
                12f, JungleDark, mainCol, PetalCore, 0.88f * fade, 0.58f
            );
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Surface(JungleDark, 0.94f * fade),
            Projectile.rotation, dOrig, new Vector2(34f / diamond.Width, 10.5f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(mainCol, 0.96f * fade),
            Projectile.rotation, dOrig, new Vector2(28f / diamond.Width, 7.2f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(PetalCore, 0.95f * fade),
            Projectile.rotation, dOrig, new Vector2(20f / diamond.Width, 3.0f / diamond.Height), SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// Бутон Плантеры, высаживаемый по траектории ПКМ-рывка Thornbloom Katanas:
/// распускается через 0.6с (или мгновенно при касании ЛКМ-удара), детонируя TOXYN (+60%) и выпуская 6 самонаводящихся шипов!
/// </summary>
public sealed class ThornbloomBudTrap : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int FuseTicks = 36; // 0.6 секунды
    private const int BloomTicks = 16;

    private static readonly Color JungleDark = new(12, 26, 12);
    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    private static readonly EffectDrawing.BurningShockwaveProfile BudBloomWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = PetalCore,
            MidColor = PlanteraMagenta,
            TrailColor = JungleDark,
            StartRadiusPx = 14f,
            MaxRadiusPx = 168f,
            EdgeThicknessPx = 18f,
            TrailLengthPx = 76f,
            EdgeJaggednessPx = 15f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.68f,
            FlowSpeed = 5.6f,
            ExpandEasePower = 2.20f
        };

    private int _age;
    private int _bloomAge;
    private bool _bloomed;

    public bool HasBloomed => _bloomed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = FuseTicks + BloomTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_bloomed && _bloomAge <= 5) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_bloomed)
            return false;

        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 138f * 138f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        bool hasToxyn = target.HasBuff(ModContent.BuffType<ToxynDebuff>());
        modifiers.SourceDamage *= hasToxyn ? 1.60f : 1.00f; // +60% детонация по TOXYN!
        modifiers.ArmorPenetration += 18;
        if (hasToxyn)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 2, durationTicks: 7 * 60, weaponPotency: 1.70f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 6 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<ThornbloomKatanas>());
    }

    public void TriggerImmediateBloom()
    {
        if (_bloomed)
            return;

        _bloomed = true;
        _bloomAge = 0;
        Projectile.timeLeft = BloomTicks;

        if (Projectile.owner == Main.myPlayer)
        {
            int dartType = ModContent.ProjectileType<ThornbloomPetalDart>();
            int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.34f)); // -40% урона игл
            for (int i = 0; i < 6; i++)
            {
                float ang = (MathHelper.TwoPi * i / 6f) + Main.rand.NextFloat(-0.18f, 0.18f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    ang.ToRotationVector2() * 14.5f,
                    dartType,
                    dmg,
                    2.0f,
                    Projectile.owner,
                    ai0: 1f, // Homing!
                    ai1: (i % 2 == 0) ? 1f : 0f
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.45f, Volume = 0.56f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 16, 9f, 34f, PlanteraMagenta, ToxicLime, 0.89f, 7, 15, 1.24f);
            ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomPetalFlakeParticle, Projectile.Center, 10, 4f, 14f, 0.72f, 1.35f);
            ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomSporeOrbParticle, Projectile.Center, 8, 3.5f, 12f, 0.68f, 1.25f);
        }
    }

    public override void AI()
    {
        _age++;
        if (!_bloomed)
        {
            if (_age >= FuseTicks)
                TriggerImmediateBloom();
            return;
        }

        _bloomAge++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 1.15f, 0.65f) * (1f - _bloomAge / (float)BloomTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float time = Main.GlobalTimeWrappedHourly;
        if (!_bloomed)
        {
            float charge = MathHelper.Clamp(_age / (float)FuseTicks, 0f, 1f);
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                Projectile.Center,
                radiusPx: MathHelper.Lerp(18f, 44f, charge),
                spinZ: time * 4.2f,
                pitchX: 0f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: Color.Lerp(ToxicLime, PlanteraMagenta, charge) * (0.72f + 0.25f * charge),
                additive: true
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: Projectile.Center - Main.screenPosition,
                forwardRotation: time * 2.5f,
                progress: 0.22f,
                maxLengthPx: MathHelper.Lerp(32f, 88f, charge),
                maxThicknessPx: 8.5f,
                darkColor: JungleDark,
                glowColor: PlanteraMagenta,
                coreColor: PetalCore,
                opacity: 0.90f,
                crossRatio: 0.92f
            );
            return false;
        }

        float p = MathHelper.Clamp(_bloomAge / (float)BloomTicks, 0f, 1f);
        float fade = 1f - p * p;

        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in BudBloomWave, opacity: 1.08f);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: Projectile.identity * 0.6f,
            progress: p,
            maxLengthPx: 200f,
            maxThicknessPx: 16f,
            darkColor: JungleDark,
            glowColor: ToxicLime,
            coreColor: PetalCore,
            opacity: fade,
            crossRatio: 0.92f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Thornbloom Katanas — 5-шаговый шквал коротких парных катан:
/// 0: правая лаймовая диагональ; 1: левая розовая диагональ; 2: двойной X-перехлёст;
/// 3: 360° парный вихрь; 4: двойной крест-финишер!
/// Передаёт живые позы обеих коротких катан в ThornbloomFrontHandLayer + ThornbloomBackHandLayer!
/// </summary>
public sealed class ThornbloomComboHoldout : ModProjectile
{
    public override string Texture => ThornbloomKatanas.AssetPath;

    private static readonly Color JungleDark = new(10, 24, 12);
    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    private int ComboStep => (int)Projectile.ai[0]; // 0..4
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _angA;
    private float _angB;
    private float _planeA;
    private float _planeB;
    private float _syA = 0.56f;
    private float _syB = 0.56f;
    private bool _dartsFired;

    private bool UsesBothBlades => ComboStep >= 2;
    private float ReachPx => ComboStep == 3 ? 315f : (ComboStep == 4 ? 295f : 255f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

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
        Projectile.timeLeft = 18;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (ComboStep == 3)
        {
            Vector2 near360 = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near360, owner.MountedCenter) <= ReachPx * ReachPx;
        }

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 center = owner.MountedCenter + dir * (ReachPx * 0.42f);
        float rad = ReachPx * 0.72f;
        Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, center) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 or 1 => 0.96f,
            2 => 0.76f, // 2 хита -> 1.52x!
            3 => 0.80f, // 360° 2 хита -> 1.60x!
            _ => 0.92f  // Финишер 2 хита -> 1.84x!
        };
        modifiers.ArmorPenetration += 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.55f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 5 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 26f, ComboStep == 1 ? PlanteraMagenta : ToxicLime, PetalCore, 0.89f, 6, 13, 1.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomPetalFlakeParticle, target.Center, 5, 3f, 11f, 0.62f, 1.15f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        float arc = ComboStep == 3 ? 5.20f : 3.65f;
        ThornbloomTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, ReachPx, _angA,
            _facing * 0.14f, _facing, arc, _planeA, _syA,
            0.72f, ComboStep == 1 ? 0.90f : 0.12f, Projectile.identity * 4.3f, maxAge: 10
        );
        if (UsesBothBlades)
        {
            ThornbloomTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter, ReachPx * 0.94f, _angB,
                -_facing * 0.14f, -_facing, arc, _planeB, _syB,
                0.68f, 0.90f, Projectile.identity * 8.9f, maxAge: 10
            );
        }
    }

    private void TriggerNearbyBuds(Player owner)
    {
        int budType = ModContent.ProjectileType<ThornbloomBudTrap>();
        float rSq = (ReachPx + 64f) * (ReachPx + 64f);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Projectile.owner && p.type == budType
                && p.ModProjectile is ThornbloomBudTrap bud && !bud.HasBloomed
                && Vector2.DistanceSquared(owner.MountedCenter, p.Center) <= rSq)
            {
                bud.TriggerImmediateBloom();
            }
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * x);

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
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;
            Projectile.localNPCHitCooldown = UsesBothBlades ? Math.Max(5, DurationTicks / 2) : -1;

            _planeA = ComboStep == 3 ? 0f : (_aimAngle + 0.56f * _facing);
            _planeB = ComboStep == 3 ? (_aimAngle + 0.25f * _facing) : (_aimAngle - 0.56f * _facing);
            _syA = ComboStep == 3 ? 0.42f : 0.62f;
            _syB = ComboStep == 3 ? 0.52f : 0.62f;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.34f + ComboStep * 0.08f, Volume = 0.80f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = EaseOutExpo(t);

        if (ComboStep == 3)
        {
            _angA = _aimAngle + (-1.0f + MathHelper.TwoPi * 1.08f * ease) * _facing;
            _angB = _aimAngle + (1.0f - MathHelper.TwoPi * 1.08f * ease) * _facing;
        }
        else if (ComboStep == 0)
        {
            _angA = _aimAngle + MathHelper.Lerp(-1.95f, 1.95f, ease) * _facing;
            _angB = _aimAngle + (2.35f) * _facing;
        }
        else if (ComboStep == 1)
        {
            _angA = _aimAngle + (-2.35f) * _facing;
            _angB = _aimAngle + MathHelper.Lerp(1.95f, -1.95f, ease) * _facing;
        }
        else
        {
            _angA = _aimAngle + MathHelper.Lerp(-2.05f, 2.05f, ease) * _facing;
            _angB = _aimAngle + MathHelper.Lerp(2.05f, -2.05f, ease) * _facing;
        }

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float visA = MathF.Atan2(MathF.Sin(_angA - _planeA) * _syA, MathF.Cos(_angA - _planeA)) + _planeA;
        float visB = MathF.Atan2(MathF.Sin(_angB - _planeB) * _syB, MathF.Cos(_angB - _planeB)) + _planeB;
        float fArm = visA - MathHelper.PiOver2;
        float bArm = visB - MathHelper.PiOver2;

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArm);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
        Projectile.Center = fHand;

        bool flipA = _facing < 0;
        bool flipB = _facing > 0;
        const float tipAng = -0.7689f;
        owner.GetModPlayer<ThornbloomKatanasPlayer>().ReportDualPose(
            fHand, visA + (flipA ? tipAng : -tipAng), flipA,
            bHand, visB + (flipB ? tipAng : -tipAng), flipB,
            scale: 0.36f, glow: 1.85f
        );

        // В середине удара: метаем веер лепестков-шипов + мгновенно взрываем задетые бутоны Плантеры!
        if (!_dartsFired && _age == 3)
        {
            _dartsFired = true;
            TriggerNearbyBuds(owner);

            if (Projectile.owner == Main.myPlayer)
            {
                int dartType = ModContent.ProjectileType<ThornbloomPetalDart>();
                int count = ComboStep switch { 0 or 1 => 3, 2 => 4, 3 => 5, _ => 6 };
                int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.28f)); // -40% урона игл
                float totalSpread = ComboStep == 3 ? 1.10f : 0.52f;

                for (int i = 0; i < count; i++)
                {
                    float frac = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
                    float ang = _aimAngle + frac * totalSpread;
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter + ang.ToRotationVector2() * 34f,
                        ang.ToRotationVector2() * 14.5f,
                        dartType,
                        dmg,
                        1.8f,
                        Projectile.owner,
                        ai0: 0f,
                        ai1: (ComboStep == 1 || (UsesBothBlades && i % 2 == 1)) ? 1f : 0f
                    );
                }
            }
        }

        if (!Main.dedServ)
        {
            Vector2 pt = owner.MountedCenter + visA.ToRotationVector2() * (ReachPx * 0.85f);
            ParticleSystem.Spawn(
                _age % 2 == 0 ? EffectDrawing.ThornbloomPetalFlakeParticle : EffectDrawing.ThornbloomVenomNeedleParticle,
                pt + Main.rand.NextVector2Circular(14f, 14f),
                Main.rand.NextVector2Circular(5f, 5f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                lifetimeOverride: 15
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float arc = ComboStep == 3 ? 5.45f : 3.85f;
        Vector2 pivot = owner.MountedCenter;

        if (ComboStep == 0 || UsesBothBlades)
        {
            EffectDrawing.DrawThornbloomPetalSweep(
                Main.spriteBatch, pivot, ReachPx, _angA, _facing, arc,
                _planeA, _syA, env * 0.90f, petalBias01: 0.10f, Projectile.identity * 4.3f,
                JungleDark, ToxicLime, PlanteraMagenta, PetalCore
            );
        }

        if (ComboStep == 1 || UsesBothBlades)
        {
            EffectDrawing.DrawThornbloomPetalSweep(
                Main.spriteBatch, pivot, ReachPx * 0.96f, _angB, -_facing, arc,
                _planeB, _syB, env * 0.88f, petalBias01: 0.92f, Projectile.identity * 8.9f,
                JungleDark, ToxicLime, PlanteraMagenta, PetalCore
            );
        }

        if (ComboStep == 2 || ComboStep == 4)
        {
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: (pivot + _aimAngle.ToRotationVector2() * (ReachPx * 0.56f)) - Main.screenPosition,
                forwardRotation: _aimAngle + 0.56f,
                progress: t,
                maxLengthPx: ComboStep == 4 ? 265f : 210f,
                maxThicknessPx: 16f,
                darkColor: JungleDark,
                glowColor: PlanteraMagenta,
                coreColor: PetalCore,
                opacity: env,
                crossRatio: 0.94f
            );
        }

        return false;
    }
}

/// <summary>
/// ПКМ Thornbloom Katanas (удержание -> отпускание, 3 заряда, КД 6с ускоряется от стаков TOXYN):
/// 1) Фаза взлёта (Hold RMB): быстрый анти-клип взлёт по дуге на высокую точку над курсором
///    (или прямо к курсору, если он выше середины экрана); полная неуязвимость к contactDamage!
/// 2) При отпускании ПКМ: быстрый мощный выпад к курсору двумя короткими катанами,
///    разводя клинки в разные стороны (широкий двусторонний расходящийся срез!) и накладывая 20 стаков TOXYN!
/// </summary>
public sealed class ThornbloomDashHoldout : ModProjectile
{
    public override string Texture => ThornbloomKatanas.AssetPath;

    private const int AscendTicks = 11;       // Стремительный быстрый взлёт!
    private const int MaxApexHangTicks = 32;  // Краткое зависание на вершине, если ПКМ всё ещё зажат
    private const int LungeTicks = 7;         // Молниеносный выпад при отпускании ПКМ
    private const int PartSlashTicks = 10;    // Мощный развод двух мечей в разные стороны!
    private const float LungeDistPx = 330f;
    private const int TrailCap = 18;

    private static readonly Color JungleDark = new(10, 24, 12);
    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    private enum Phase { Ascend = 0, ApexHang = 1, ReleaseLunge = 2 }

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int ItemType => (int)Projectile.ai[0];
    private Vector2 AscendGoalWorld => new(Projectile.ai[1], Projectile.ai[2]);

    private Phase _phase = Phase.Ascend;
    private int _phaseTicks;
    private int _totalAge;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _ctrlWorld;
    private Vector2 _goalWorld;
    private Vector2 _lungeDir = Vector2.UnitX;
    private float _lungeAngle;
    private float _partAngleA;
    private float _partAngleB;
    private bool _budsPopped;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;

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
        Projectile.timeLeft = 90;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        // Урон наносит мощный выпад и развод двух мечей при отпускании ПКМ!
        return (_phase == Phase.ReleaseLunge && _phaseTicks <= LungeTicks + 6) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != Phase.ReleaseLunge)
            return false;

        Player owner = Main.player[Projectile.owner];
        // Во время рывка — узкая стремительная зона, при разводе мечей в разные стороны — огромный охват 295px!
        float r = _phaseTicks > LungeTicks ? 295f : 92f;
        Vector2 center = _phaseTicks > LungeTicks ? owner.MountedCenter + _lungeDir * 36f : owner.MountedCenter + _lungeDir * 24f;
        Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, center) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 2.65f;
        modifiers.ArmorPenetration += 22;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        // Мощный выпад двумя мечами с разводом в разные стороны накладывает ровно 20 стаков TOXYN!
        ToxynSystem.ApplyToxyn(
            target, owner,
            stacks: 20,
            durationTicks: 7 * 60,
            weaponPotency: 1.55f,
            sourceClass: DamageClass.Melee
        );
        target.AddBuff(BuffID.Venom, 6 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 22, 11f, 40f, ToxicLime, PlanteraMagenta, 0.89f, 8, 17, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomPetalFlakeParticle, target.Center, 12, 4.5f, 16f, 0.78f, 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomSporeOrbParticle, target.Center, 10, 4f, 14f, 0.75f, 1.35f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
    }

    private Vector2 EvalAscendCurve(float u)
    {
        float inv = 1f - u;
        return inv * inv * _startWorld + 2f * inv * u * _ctrlWorld + u * u * _goalWorld;
    }

    private void BeginReleaseLunge(Player owner)
    {
        _phase = Phase.ReleaseLunge;
        _phaseTicks = 0;
        _budsPopped = false;
        owner.fullRotation = 0f;
        Projectile.ResetLocalNPCHitImmunity();

        if (Projectile.owner == Main.myPlayer)
        {
            _lungeDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0.25f));
            _lungeAngle = _lungeDir.ToRotation();
            _facing = _lungeDir.X >= 0f ? 1 : -1;
        }
        else
        {
            _lungeDir = new Vector2(_facing, 0.35f).SafeNormalize(Vector2.UnitX);
            _lungeAngle = _lungeDir.ToRotation();
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.18f, Volume = 1.0f }, owner.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.38f, Volume = 0.62f }, owner.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(
                owner.MountedCenter, 22, 12f, 42f, ToxicLime, PlanteraMagenta,
                0.89f, 8, 16, 1.35f, coneAngle: _lungeAngle + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        var tp = owner.GetModPlayer<ThornbloomKatanasPlayer>();
        tp.KeepDashProtection(4); // Полная неуязвимость к contactDamage на всём взлёте и выпаде!

        if (_totalAge == 0)
        {
            _startWorld = owner.MountedCenter;
            _goalWorld = AscendGoalWorld;
            if (_goalWorld.LengthSquared() < 100f)
                _goalWorld = _startWorld + new Vector2(owner.direction * 260f, -240f);

            Vector2 toGoal = _goalWorld - _startWorld;
            _facing = toGoal.X >= 0f ? 1 : -1;

            // Крутой выпуклый взлёт вверх и вперёд (как зелёная дуга на схеме!)
            float lift = Math.Clamp(60f + MathF.Abs(toGoal.X) * 0.20f, 60f, 145f);
            _ctrlWorld = new Vector2(
                MathHelper.Lerp(_startWorld.X, _goalWorld.X, 0.30f),
                MathF.Min(_startWorld.Y, _goalWorld.Y) - lift
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.56f, Volume = 0.90f }, _startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 16, 10f, 34f, ToxicLime, PetalCore, 0.89f, 7, 15, 1.20f, coneAngle: MathHelper.PiOver2, coneSpread: 1.2f);
            }
        }

        _totalAge++;
        _phaseTicks++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.fallStart = (int)(owner.position.Y / 16f);

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : false;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = owner.MountedCenter;
        _trailCount = keep + 1;

        // =====================================================================
        // ФАЗА 1: БЫСТРЫЙ ВЗЛЁТ НА ВЫСОКУЮ ТОЧКУ НАД КУРСОРОМ (ИЛИ К КУРСОРУ)
        // =====================================================================
        if (_phase == Phase.Ascend)
        {
            float u = MathHelper.Clamp(_phaseTicks / (float)AscendTicks, 0f, 1f);
            float easeU = 1f - MathF.Pow(1f - u, 1.85f);
            Vector2 desired = EvalAscendCurve(easeU);
            Vector2 delta = desired - owner.MountedCenter;

            var res = MeleeMotionHelper.SafeStepMove(owner, delta, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            Vector2 tangent = (2f * (1f - easeU) * (_ctrlWorld - _startWorld) + 2f * easeU * (_goalWorld - _ctrlWorld)).SafeNormalize(-Vector2.UnitY);
            owner.velocity = new Vector2(res.HitWallX ? 0f : tangent.X * 7.5f, res.HitWallY ? 0f : tangent.Y * 7.5f);
            owner.gravity = 0f;
            owner.ChangeDir(_facing);

            // Скрещиваем обе катаны у груди на взлёте (готовимся к разводу в разные стороны!)
            float readyA = (_facing > 0 ? -0.95f : MathHelper.Pi + 0.95f);
            float readyB = (_facing > 0 ? 0.95f : MathHelper.Pi - 0.95f);
            float fArm = readyA - MathHelper.PiOver2;
            float bArm = readyB - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);

            Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
            Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, bArm);
            bool flipA = _facing < 0;
            bool flipB = _facing > 0;
            const float tipAng = -0.7689f;
            tp.ReportDualPose(
                fHand, readyA + (flipA ? tipAng : -tipAng), flipA,
                bHand, readyB + (flipB ? tipAng : -tipAng), flipB,
                scale: 0.36f, glow: 1.95f
            );

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.ThornbloomPetalFlakeParticle : EffectDrawing.ThornbloomVenomNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(16f, 16f),
                    -tangent * Main.rand.NextFloat(5f, 12f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.32f),
                    lifetimeOverride: 15
                );
            }

            // Если отпустили ПКМ (после минимума 4 тиков) -> сразу переходим в выпад!
            if (!holdingRmb && _phaseTicks >= 4)
            {
                BeginReleaseLunge(owner);
                return;
            }

            if (_phaseTicks >= AscendTicks)
            {
                if (!holdingRmb)
                    BeginReleaseLunge(owner);
                else
                {
                    _phase = Phase.ApexHang;
                    _phaseTicks = 0;
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: КРАТКОЕ ЗАВИСАНИЕ НА ВЫСОКОЙ ТОЧКЕ ДО ОТПУСКАНИЯ ПКМ
        // =====================================================================
        if (_phase == Phase.ApexHang)
        {
            owner.velocity *= 0.72f;
            owner.gravity = 0f;

            Vector2 toCursor = Projectile.owner == Main.myPlayer
                ? (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0.3f))
                : new Vector2(_facing, 0.3f);
            _facing = toCursor.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            float aimA = toCursor.ToRotation();
            float crossA = aimA - 0.55f * _facing;
            float crossB = aimA + 0.55f * _facing;
            float fArm = crossA - MathHelper.PiOver2;
            float bArm = crossB - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);

            Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
            Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, bArm);
            bool flipA = _facing < 0;
            bool flipB = _facing > 0;
            const float tipAng = -0.7689f;
            tp.ReportDualPose(
                fHand, crossA + (flipA ? tipAng : -tipAng), flipA,
                bHand, crossB + (flipB ? tipAng : -tipAng), flipB,
                scale: 0.38f, glow: 2.25f
            );

            if (!Main.dedServ && _phaseTicks % 3 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.ThornbloomPetalFlakeParticle,
                    owner.MountedCenter + Main.rand.NextVector2CircularEdge(26f, 26f),
                    Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: 0.90f,
                    lifetimeOverride: 13
                );
            }

            if (!holdingRmb || _phaseTicks >= MaxApexHangTicks)
                BeginReleaseLunge(owner);

            return;
        }

        // =====================================================================
        // ФАЗА 3: БЫСТРЫЙ МОЩНЫЙ ВЫПАД + РАЗВОД ДВУХ МЕЧЕЙ В РАЗНЫЕ СТОРОНЫ (+20 TOXYN!)
        // =====================================================================
        owner.ChangeDir(_facing);

        if (_phaseTicks <= LungeTicks)
        {
            float stepPx = LungeDistPx / LungeTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _lungeDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _lungeDir.X * 7.5f, res.HitWallY ? 0f : _lungeDir.Y * 7.5f);
            owner.gravity = 0f;

            // В начале выпада клинки плотно сведены вперёд и начинают резко расходиться в стороны!
            float lt = _phaseTicks / (float)LungeTicks;
            _partAngleA = _lungeAngle + MathHelper.Lerp(-0.22f, -0.85f, lt) * _facing;
            _partAngleB = _lungeAngle + MathHelper.Lerp(0.22f, 0.85f, lt) * _facing;

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter, 4, 11f, 32f, ToxicLime, PlanteraMagenta,
                    0.89f, 6, 12, 1.20f, coneAngle: _lungeAngle + MathHelper.Pi, coneSpread: 0.45f
                );
            }
        }
        else
        {
            owner.velocity *= 0.80f;
            float st = MathHelper.Clamp((_phaseTicks - LungeTicks) / (float)PartSlashTicks, 0f, 1f);
            float ease = EaseOutExpo(st);

            // Мощный развод ДВУХ МЕЧЕЙ В РАЗНЫЕ СТОРОНЫ (от центра наверх-назад и вниз-назад в противоположные дуги)!
            _partAngleA = _lungeAngle + MathHelper.Lerp(-0.65f, -2.85f, ease) * _facing;
            _partAngleB = _lungeAngle + MathHelper.Lerp(0.65f, 2.85f, ease) * _facing;

            if (!_budsPopped && _phaseTicks == LungeTicks + 1)
            {
                _budsPopped = true;

                // Мгновенно детонируем любые ближайшие бутоны
                int budType = ModContent.ProjectileType<ThornbloomBudTrap>();
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (p.active && p.owner == Projectile.owner && p.type == budType
                        && p.ModProjectile is ThornbloomBudTrap bud && !bud.HasBloomed
                        && Vector2.DistanceSquared(owner.MountedCenter, p.Center) <= 360f * 360f)
                    {
                        bud.TriggerImmediateBloom();
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.10f, Volume = 1.0f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter + _lungeDir * 64f, 28, 12f, 46f, ToxicLime, PlanteraMagenta,
                        0.89f, 8, 18, 1.48f
                    );
                    ParticleSystem.SpawnBurst(EffectDrawing.ThornbloomPetalFlakeParticle, owner.MountedCenter + _lungeDir * 48f, 18, 5f, 18f, 0.85f, 1.55f);
                }
            }
        }

        float fArmL = _partAngleA - MathHelper.PiOver2;
        float bArmL = _partAngleB - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArmL);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArmL);

        Vector2 fHandL = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArmL);
        Vector2 bHandL = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArmL);
        Projectile.Center = owner.MountedCenter;

        bool flipL1 = _facing > 0;
        bool flipL2 = _facing < 0;
        const float tipAngle = -0.7689f;
        tp.ReportDualPose(
            fHandL, _partAngleA + (flipL1 ? tipAngle : -tipAngle), flipL1,
            bHandL, _partAngleB + (flipL2 ? tipAngle : -tipAngle), flipL2,
            scale: 0.40f, glow: 2.35f
        );

        if (_phaseTicks >= LungeTicks + PartSlashTicks)
        {
            if (!Main.dedServ)
            {
                ThornbloomTrailAfterglowSystem.Emit(
                    Projectile.owner, owner.MountedCenter, 295f, _partAngleA,
                    -_facing * 0.14f, -_facing, 2.75f, _lungeAngle, 0.85f,
                    0.82f, 0.08f, Projectile.identity * 4.3f, maxAge: 12
                );
                ThornbloomTrailAfterglowSystem.Emit(
                    Projectile.owner, owner.MountedCenter, 295f, _partAngleB,
                    _facing * 0.14f, _facing, 2.75f, _lungeAngle, 0.85f,
                    0.82f, 0.94f, Projectile.identity * 8.9f, maxAge: 12
                );
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _totalAge == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        // 1. След стремительного взлёта / выпада
        if (_trailCount >= 2)
        {
            float trailFade = _phase == Phase.ReleaseLunge && _phaseTicks > LungeTicks
                ? 1f - ((_phaseTicks - LungeTicks) / (float)PartSlashTicks)
                : 1f;
            if (trailFade > 0.02f)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch, _trail[0], _trail.AsSpan(0, _trailCount),
                    (_phase == Phase.ReleaseLunge ? 48f : 34f) * trailFade,
                    JungleDark, ToxicLime, PlanteraMagenta, 0.90f * trailFade, 0.56f
                );
            }
        }

        // 2. В фазе зависания на вершине: прицельный лепестковый ореол вокруг игрока!
        if (_phase == Phase.ApexHang)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                owner.MountedCenter,
                radiusPx: 46f,
                spinZ: time * 5.0f,
                pitchX: 0f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: PlanteraMagenta * 0.78f,
                additive: true
            );
            return false;
        }

        if (_phase != Phase.ReleaseLunge)
            return false;

        // 3. МОЩНЫЙ РАЗВОД ДВУХ МЕЧЕЙ В РАЗНЫЕ СТОРОНЫ (две расходящиеся дуги + вспышка + SapphireRays!)
        float totalLunge = LungeTicks + PartSlashTicks;
        float t = MathHelper.Clamp(_phaseTicks / totalLunge, 0f, 1f);
        float fade = _phaseTicks <= LungeTicks ? 1f : 1f - MathF.Pow((_phaseTicks - LungeTicks) / (float)PartSlashTicks, 1.6f);

        if (_phaseTicks >= LungeTicks - 2)
        {
            float st = MathHelper.Clamp((_phaseTicks - (LungeTicks - 2)) / (float)(PartSlashTicks + 2), 0f, 1f);
            float sweepSpan = MathHelper.Lerp(0.85f, 2.85f, EaseOutExpo(st));

            // Правый клинок — хлорофитово-лаймовая дуга в одну сторону!
            EffectDrawing.DrawThornbloomPetalSweep(
                Main.spriteBatch, owner.MountedCenter, 305f, _partAngleA, -_facing, sweepSpan,
                _lungeAngle, 0.88f, fade * 0.96f, petalBias01: 0.06f, Projectile.identity * 4.3f,
                JungleDark, ToxicLime, PlanteraMagenta, PetalCore
            );

            // Левый клинок — ярко-розовая дуга Плантеры в противоположную сторону!
            EffectDrawing.DrawThornbloomPetalSweep(
                Main.spriteBatch, owner.MountedCenter, 305f, _partAngleB, _facing, sweepSpan,
                _lungeAngle, 0.88f, fade * 0.96f, petalBias01: 0.94f, Projectile.identity * 8.9f,
                JungleDark, ToxicLime, PlanteraMagenta, PetalCore
            );

            Vector2 blastCenter = owner.MountedCenter + _lungeDir * 58f;
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                blastCenter - Main.screenPosition,
                diameterPx: MathHelper.Lerp(110f, 320f, st),
                rotation: time * 3.2f,
                outerColor: JungleDark,
                innerColor: PlanteraMagenta,
                coreColor: PetalCore,
                intensity: 1.05f * fade,
                rayDensity: 1.48f,
                coreRadius: 0.16f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: blastCenter - Main.screenPosition,
                forwardRotation: _lungeAngle + MathHelper.PiOver2,
                progress: st,
                maxLengthPx: 345f,
                maxThicknessPx: 24f,
                darkColor: JungleDark,
                glowColor: ToxicLime,
                coreColor: PetalCore,
                opacity: fade,
                crossRatio: 0.88f
            );
        }

        return false;
    }
}

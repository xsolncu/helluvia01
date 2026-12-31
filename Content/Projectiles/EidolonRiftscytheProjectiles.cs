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
/// Удар косы из-под врага (спавнится при КАЖДОМ ударе 6-шаговой комбинации ЛКМ):
/// под врагом открывается астральный портал AstralRiftPortal.fx, из него снизу вверх вырывается коса,
/// рассекая цель и накладывая +1 стак EidolonMarkGlobalNPC (до 30)!
/// ai[0] = targetNPC whoAmI, ai[1] = facing (+1 / -1).
/// </summary>
public sealed class EidolonUnderScytheStrike : ModProjectile
{
    public override string Texture => EidolonRiftscythe.AssetPath;

    private const int OpenTicks = 5;
    private const int SlashTicks = 10;
    private const int CloseTicks = 7;
    private const int TotalTicks = OpenTicks + SlashTicks + CloseTicks;

    private static readonly Color VoidMid = new(10, 7, 24);
    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private int DirSign => Projectile.ai[1] >= 0f ? 1 : -1;

    private int _age;
    private float _bladeAngle;
    private Vector2 _portalWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= OpenTicks && _age <= OpenTicks + SlashTicks - 2) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 hitCenter = _portalWorld + new Vector2(0f, -64f);
        Vector2 near = Vector2.Clamp(hitCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, hitCenter) <= 135f * 135f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.55f;
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // Накладываем +1 стак астральной метки (до 30) прямо при ударе косы снизу!
        if (target.TryGetGlobalNPC(out EidolonMarkGlobalNPC mark))
            mark.AddMark(Projectile.owner, 1);

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<EidolonRiftscythe>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 8, 8f, 26f, CyanConstell, StarlightWhite, 0.89f, 6, 12, 1.05f, coneAngle: -MathHelper.PiOver2, coneSpread: 1.2f);
            ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 5, 3f, 11f, 0.72f, 1.22f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
            _portalWorld = Projectile.Center;

        // Во время короткого открытия портала (5 тиков) мягко привязываемся прямо под ногами движущейся цели!
        if (_age < OpenTicks && TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[TargetNpcIdx];
            if (n.active && !n.friendly && n.life > 0)
                _portalWorld = Vector2.Lerp(_portalWorld, new Vector2(n.Center.X, n.Bottom.Y + 12f), 0.75f);
        }

        _age++;
        Projectile.Center = _portalWorld;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);

        if (_age == OpenTicks && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.65f }, _portalWorld);

        float st = MathHelper.Clamp((_age - OpenTicks) / (float)SlashTicks, 0f, 1f);
        float ease = st >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * st);
        // Восходящий серповидный удар снизу вверх из портала!
        _bladeAngle = -MathHelper.PiOver2 + MathHelper.Lerp(-1.85f, 1.85f, ease) * DirSign;

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float open01 = _age < OpenTicks
            ? (_age / (float)OpenTicks)
            : (_age <= OpenTicks + SlashTicks ? 1f : 1f - (_age - OpenTicks - SlashTicks) / (float)CloseTicks);
        open01 = Math.Clamp(open01, 0f, 1f);

        // 1. Горизонтальный астральный портал прямо под врагом (AstralRiftPortal.fx)!
        EffectDrawing.DrawAstralRiftPortal(
            Main.spriteBatch, _portalWorld,
            widthPx: 142f * open01, heightPx: 46f * open01,
            rotation: 0f, open01: open01, opacity: 0.94f * open01, intensity01: 0.90f, seed: Projectile.identity * 4.3f
        );

        // 2. Вырывающийся снизу вверх разрез косы + призрачный спрайт Eidolon Riftscythe!
        if (_age >= OpenTicks && _age <= OpenTicks + SlashTicks)
        {
            float st = MathHelper.Clamp((_age - OpenTicks) / (float)SlashTicks, 0f, 1f);
            float env = MathF.Sin(st * MathHelper.Pi);
            Vector2 pivot = _portalWorld + new Vector2(0f, -24f);

            EffectDrawing.DrawAstralScytheSlash(
                Main.spriteBatch, pivot, 148f, _bladeAngle, DirSign,
                3.65f, 0f, 0.92f, env * 0.92f, 0.92f, Projectile.identity * 6.7f
            );

            Texture2D tex = EffectDrawing.Texture(EidolonRiftscythe.AssetPath).Value;
            Texture2D glow = EffectDrawing.Texture(EidolonRiftscythe.GlowAssetPath).Value;
            bool flip = DirSign < 0;
            const float tipAng = -0.8529f;
            Vector2 orig = new(69f, flip ? (tex.Height - 177f) : 177f);
            float rot = _bladeAngle + (flip ? tipAng : -tipAng);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 scrPos = pivot - Main.screenPosition;

            Main.EntitySpriteDraw(tex, scrPos, null, Color.Lerp(AstralViolet, StarlightWhite, 0.35f) * (0.85f * env), rot, orig, 0.50f, fx);
            Main.EntitySpriteDraw(glow, scrPos, null, EffectDrawing.Emission(CyanConstell, 2.25f * env), rot, orig, 0.50f, fx);
        }

        return false;
    }
}

/// <summary>
/// Один из 8 пространственных порталов казни вокруг цели на 30 метках:
/// открывается на орбите вокруг врага -> из портала вылезает огромная коса и кромсает цель астральным разрезом!
/// ai[0] = targetNPC whoAmI, ai[1] = угол на орбите (рад), ai[2] = задержка открытия (тики).
/// </summary>
public sealed class EidolonPortalScythe : ModProjectile
{
    public override string Texture => EidolonRiftscythe.AssetPath;

    private const int OpenTicks = 8;
    private const int SlashTicks = 11;
    private const int CloseTicks = 8;
    private const float OrbitDistPx = 152f;

    private static readonly Color VoidMid = new(10, 7, 24);
    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private float OrbitAngle => Projectile.ai[1];
    private int DelayTicks => Math.Max(0, (int)Projectile.ai[2]);

    private int _age;
    private int _activeAge;
    private int _swingDir = 1;
    private float _aimToTarget;
    private float _bladeAngle;
    private Vector2 _portalWorld;
    private Vector2 _targetLastCenter;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 65;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_activeAge >= OpenTicks && _activeAge <= OpenTicks + SlashTicks - 2) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(_targetLastCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _targetLastCenter) <= 175f * 175f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.45f;
        modifiers.ArmorPenetration += 38;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<EidolonRiftscythe>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 10f, 34f, CyanConstell, StarlightWhite, 0.89f, 6, 13, 1.22f, coneAngle: _aimToTarget, coneSpread: 0.9f);
            ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 6, 4f, 14f, 0.80f, 1.38f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _targetLastCenter = Projectile.Center;
            _portalWorld = _targetLastCenter + OrbitAngle.ToRotationVector2() * OrbitDistPx;
            _swingDir = (Projectile.identity % 2 == 0) ? 1 : -1;
        }

        if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs)
        {
            NPC n = Main.npc[TargetNpcIdx];
            if (n.active && !n.friendly && n.life > 0)
            {
                _targetLastCenter = n.Center;
                if (_activeAge < OpenTicks)
                    _portalWorld = _targetLastCenter + OrbitAngle.ToRotationVector2() * OrbitDistPx;
            }
        }

        _age++;
        Projectile.Center = _portalWorld;
        _aimToTarget = (_targetLastCenter - _portalWorld).SafeNormalize(Vector2.UnitX).ToRotation();

        if (_age <= DelayTicks)
        {
            Projectile.timeLeft = OpenTicks + SlashTicks + CloseTicks + 4;
            return;
        }

        _activeAge++;
        int totalActive = OpenTicks + SlashTicks + CloseTicks;
        Projectile.timeLeft = Math.Max(1, totalActive - _activeAge + 1);

        if (_activeAge == 1 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.25f, Volume = 0.52f }, _portalWorld);

        if (_activeAge == OpenTicks && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.10f + Main.rand.NextFloat(-0.12f, 0.14f), Volume = 0.82f }, _portalWorld);

        float st = MathHelper.Clamp((_activeAge - OpenTicks) / (float)SlashTicks, 0f, 1f);
        float ease = st >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * st);
        _bladeAngle = _aimToTarget + MathHelper.Lerp(-1.95f, 1.95f, ease) * _swingDir;

        if (_activeAge >= totalActive)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _activeAge <= 0)
            return false;

        float open01 = _activeAge < OpenTicks
            ? (_activeAge / (float)OpenTicks)
            : (_activeAge <= OpenTicks + SlashTicks ? 1f : 1f - (_activeAge - OpenTicks - SlashTicks) / (float)CloseTicks);
        open01 = Math.Clamp(open01, 0f, 1f);

        // 1. Вертикальный/наклонный астральный портал-разлом (AstralRiftPortal.fx), обращённый к врагу!
        EffectDrawing.DrawAstralRiftPortal(
            Main.spriteBatch, _portalWorld,
            widthPx: 62f * open01, heightPx: 148f * open01,
            rotation: _aimToTarget, open01: open01, opacity: 0.96f * open01, intensity01: 1.0f, seed: Projectile.identity * 5.7f
        );

        // 2. Вылезающая из портала гигантская коса + серп астрального разреза!
        if (_activeAge >= OpenTicks && _activeAge <= OpenTicks + SlashTicks)
        {
            float st = MathHelper.Clamp((_activeAge - OpenTicks) / (float)SlashTicks, 0f, 1f);
            float env = MathF.Sin(st * MathHelper.Pi);
            float lungeOut = MathF.Sin(st * MathHelper.Pi) * 62f;
            Vector2 scythePivot = _portalWorld + _aimToTarget.ToRotationVector2() * lungeOut;

            EffectDrawing.DrawAstralScytheSlash(
                Main.spriteBatch, scythePivot, 215f, _bladeAngle, _swingDir,
                3.95f, _aimToTarget, 0.65f, env * 0.96f, 1.0f, Projectile.identity * 7.3f
            );

            Texture2D tex = EffectDrawing.Texture(EidolonRiftscythe.AssetPath).Value;
            Texture2D glow = EffectDrawing.Texture(EidolonRiftscythe.GlowAssetPath).Value;
            bool flip = _swingDir < 0;
            const float tipAng = -0.8529f;
            Vector2 orig = new(69f, flip ? (tex.Height - 177f) : 177f);
            float rot = _bladeAngle + (flip ? tipAng : -tipAng);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 scrPos = scythePivot - Main.screenPosition;

            Main.EntitySpriteDraw(tex, scrPos, null, Color.White * env, rot, orig, 0.62f, fx);
            Main.EntitySpriteDraw(glow, scrPos, null, EffectDrawing.Emission(CyanConstell, 2.45f * env), rot, orig, 0.62f, fx);

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _targetLastCenter - Main.screenPosition,
                forwardRotation: _aimToTarget,
                progress: st,
                maxLengthPx: 220f,
                maxThicknessPx: 14f,
                darkColor: VoidMid,
                glowColor: AstralViolet,
                coreColor: StarlightWhite,
                opacity: env * 0.85f,
                crossRatio: 0.58f
            );
        }

        return false;
    }
}

/// <summary>
/// ЛКМ Eidolon Riftscythe — 6-шаговая разнотемповая комбинация:
/// 0: Быстрый низкий горизонтальный подрез (0.72x)
/// 1: Резкий обратный восходящий срез (0.78x)
/// 2: Стремительный двойной диагональный X-перехлёст (0.96x, 2 хита!)
/// 3: Тяжёлая замедленная вертикальная гильотина сверху вниз (1.38x)
/// 4: Молниеносный диагональный 360°-вихрь (0.82x)
/// 5: Монументальный финальный 360°-разлом косой (1.44x)
/// Каждый хит спавнит под врагом EidolonUnderScytheStrike, накладывающий +1 стак метки!
/// </summary>
public sealed class EidolonScytheComboHoldout : ModProjectile
{
    public override string Texture => EidolonRiftscythe.AssetPath;

    private static readonly Color VoidMid = new(10, 7, 24);
    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.42f;
    private bool _secondCrossTriggered;
    private float _firstCrossEndAngle;

    private Vector2 GetSlashPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (ReachPx * 0.14f);

    private bool IsDoubleCross => ComboStep == 2;
    private bool Is360Step => ComboStep >= 4;

    private float ReachPx => ComboStep switch
    {
        0 => 290f,
        1 => 305f,
        2 => 315f,
        3 => 345f,
        4 => 355f,
        _ => 395f
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1150;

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
        Projectile.timeLeft = 26;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = GetSlashPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (Is360Step)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.14f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 0.94f,
            1 => 1.02f,
            2 => 0.78f, // 2 быстрых хита X-перехлёста -> 1.56x + 2 под-удара косы!
            3 => 1.42f, // Тяжёлая гильотина
            4 => 1.16f, // Молниеносный 360°
            _ => 1.55f  // Финальный 360°-разлом
        };
        modifiers.ArmorPenetration += 28;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // Каждый удар комбо спавнит удар косы прямо ПОД врагом, накладывающий +1 стак метки!
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                new Vector2(target.Center.X, target.Bottom.Y + 12f),
                Vector2.Zero,
                ModContent.ProjectileType<EidolonUnderScytheStrike>(),
                Projectile.damage,
                3.5f,
                Projectile.owner,
                ai0: target.whoAmI,
                ai1: _swingDir
            );
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 9f, 34f, AstralViolet, CyanConstell, 0.89f, 7, 14, 1.20f);
            ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 6, 3.5f, 13f, 0.78f, 1.35f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        float finalArc = Math.Clamp(_sweptRad * 0.92f, 0.55f, Is360Step ? 5.55f : 3.30f);
        EidolonAfterglowSystem.EmitSlash(
            GetSlashPivot(owner), ReachPx, _bladeAng, _swingDir,
            finalArc, _planeRot, _scaleY,
            opacity: 0.84f, intensity: ComboStep >= 3 ? 0.96f : 0.82f, maxAge: 14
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

        var ep = owner.GetModPlayer<EidolonRiftPlayer>();

        // Мгновенный срыв комбо в телеграф ПКМ (или разовый апперкот на КД ПКМ)!
        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface && (ep.CanUseRiftDash || ep.CanUseUppercut))
        {
            owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Vector2 aimNow = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            if (!ep.CanUseRiftDash && ep.TryConsumeUppercutCharge())
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    aimNow,
                    ModContent.ProjectileType<EidolonUppercutHoldout>(),
                    Projectile.damage,
                    Projectile.knockBack * 1.5f,
                    Projectile.owner,
                    ai0: ItemType
                );
            }
            else
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    aimNow,
                    ModContent.ProjectileType<EidolonRiftDashHoldout>(),
                    Projectile.damage,
                    Projectile.knockBack * 1.4f,
                    Projectile.owner,
                    ai0: ItemType
                );
            }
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
                case 0: // Быстрый низкий горизонтальный подрез (строго впереди к цели!)
                    _swingDir = _facing; _planeRot = _aimAngle - 0.14f * _facing; _scaleY = 0.36f;
                    _startAng = _aimAngle - 1.72f * _facing;
                    break;
                case 1: // Резкий обратный восходящий разрез (строго впереди!)
                    _swingDir = -_facing; _planeRot = _aimAngle + 0.24f * _facing; _scaleY = 0.44f;
                    _startAng = _aimAngle + 1.72f * _facing;
                    break;
                case 2: // Стремительный двойной диагональный X-перехлёст
                    _swingDir = _facing; _planeRot = _aimAngle + 0.60f * _facing; _scaleY = 0.48f;
                    _startAng = _aimAngle - 1.70f * _facing;
                    break;
                case 3: // Тяжёлая замедленная вертикальная гильотина сверху вниз
                    _swingDir = _facing; _planeRot = _aimAngle; _scaleY = 0.96f;
                    _startAng = _aimAngle - 1.85f * _facing;
                    break;
                case 4: // Молниеносный диагональный 360°-вихрь
                    _swingDir = -_facing; _planeRot = _aimAngle - 0.54f * _facing; _scaleY = 0.50f;
                    _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f);
                    break;
                default: // Монументальный финальный широкий 360°-разлом
                    _swingDir = _facing; _planeRot = _aimAngle + 0.14f * _facing; _scaleY = 0.42f;
                    _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f);
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.18f, 1 => 0.24f, 2 => 0.12f, 3 => -0.34f, 4 => 0.28f, _ => -0.38f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.94f }, owner.MountedCenter);
                if (ComboStep == 3 || ComboStep == 5)
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.15f, Volume = 0.52f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (IsDoubleCross)
        {
            int half = DurationTicks / 2;
            if (_age <= half)
            {
                float st = MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f);
                float easeC = EaseOutExpo(st);
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.60f * _facing;
                _bladeAng = _aimAngle + MathHelper.Lerp(-1.70f, 1.70f, easeC) * _facing;
                _sweptRad = 3.40f * easeC;
                _firstCrossEndAngle = _bladeAng;
            }
            else
            {
                if (!_secondCrossTriggered)
                {
                    _secondCrossTriggered = true;
                    Projectile.ResetLocalNPCHitImmunity();
                    if (!Main.dedServ)
                    {
                        EidolonAfterglowSystem.EmitSlash(GetSlashPivot(owner), ReachPx, _firstCrossEndAngle, _facing, 3.20f, _aimAngle + 0.60f * _facing, _scaleY, 0.84f, 0.92f, 14);
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.30f, Volume = 0.94f }, owner.MountedCenter);
                    }
                }
                float st = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                float easeC = EaseOutExpo(st);
                _swingDir = -_facing;
                _planeRot = _aimAngle - 0.60f * _facing;
                _bladeAng = _aimAngle + MathHelper.Lerp(1.70f, -1.70f, easeC) * _facing;
                _sweptRad = 3.40f * easeC;
            }
        }
        else if (ComboStep == 3)
        {
            // Тяжёлая гильотина: выраженный замах (0..0.32), затем сокрушительный удар вниз строго впереди!
            float heavyEase = t < 0.32f
                ? (t / 0.32f) * 0.06f
                : 0.06f + 0.94f * EaseOutExpo((t - 0.32f) / 0.68f);
            _sweptRad = 3.65f * heavyEase;
            _bladeAng = _startAng + _swingDir * _sweptRad;
        }
        else
        {
            float span = Is360Step ? MathHelper.TwoPi * 0.96f : 3.44f;
            _sweptRad = span * EaseOutExpo(t);
            _bladeAng = _startAng + _swingDir * _sweptRad;
        }

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float armRot = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;
        bool flip = _swingDir < 0;
        ep.ReportActivePose(hand, visAng + (flip ? -0.8529f : 0.8529f), flip, scale: 0.62f, glow: 2.05f + (ComboStep / 5f) * 0.55f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float r = ReachPx;
        Vector2 pivot = GetSlashPivot(owner);

        // Динамическая длина дуги строго по реально пройденному углу (ZERO шлейфа за спиной на замахе!)
        float sweptVis = Math.Clamp((_sweptRad - 0.18f) / 0.55f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;
        float dynArcLen = Math.Clamp(_sweptRad * 0.94f, 0.28f, Is360Step ? 5.65f : 3.35f);

        if (ComboStep == 5)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                pivot,
                radiusPx: r * 0.58f,
                spinZ: _bladeAng * 0.70f,
                pitchX: 1.15f,
                yawY: 0.16f,
                rollAfterZ: _planeRot,
                tint: CyanConstell * (0.68f * env * sweptVis),
                additive: true
            );
        }

        EffectDrawing.DrawAstralScytheSlash(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: r,
            currentAngle: _bladeAng,
            swingDirection: _swingDir,
            arcLengthRadians: dynArcLen,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * sweptVis * 0.96f,
            intensity01: ComboStep >= 3 ? 0.98f : 0.84f,
            seed: Projectile.identity * 5.1f + ComboStep * 8.3f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (r * 0.93f), MathF.Sin(la) * (r * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.20f,
            maxLengthPx: (Is360Step ? 235f : 165f) * env,
            maxThicknessPx: Is360Step ? 15f : 11f,
            darkColor: VoidMid,
            glowColor: CyanConstell,
            coreColor: StarlightWhite,
            opacity: 0.92f * env * sweptVis,
            crossRatio: 0.64f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Eidolon Riftscythe (Вариант А · КД 12 сек):
/// 1) В момент нажатия ПКМ фиксируется точка 1-го рывка (где был курсор, макс. 500px от игрока).
/// 2) Пока удерживаешь ПКМ и ведёшь курсор — из этой точки строится живой телеграф 2-го рывка.
/// 3) При отпускании запускается КД 12с:
///    - Рывок 1 (контакт-иммун) в выбранную область (до 500px);
///    - Рывок 2 по телеграфу;
///    - При столкновении во 2-м рывке с врагом, у которого 30 меток: ПОЛНАЯ НЕУЯЗВИМОСТЬ, сокрушительный удар-казнь,
///      вокруг врага открываются 8 порталов с вылезающими косами (EidolonPortalScythe), а сам игрок делает
///      быстрый безопасный рывок в свободную зону минимум в 400px от ударенного врага!
/// </summary>
public sealed class EidolonRiftDashHoldout : ModProjectile
{
    public override string Texture => EidolonRiftscythe.AssetPath;

    private const int MaxAimTicks = 150;
    private const float MaxDash1DistPx = 500f;
    private const float MaxDash2DistPx = 540f;
    private const int Dash1Ticks = 7;
    private const int Dash2Ticks = 9;
    private const int RetreatTicks = 7;
    private const int TrailCap = 24;

    private static readonly Color VoidMid = new(10, 7, 24);
    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color CultistGold = new(242, 204, 108);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile ExecuteShockwave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = StarlightWhite,
            MidColor = CyanConstell,
            TrailColor = VoidMid,
            StartRadiusPx = 26f,
            MaxRadiusPx = 365f,
            EdgeThicknessPx = 30f,
            TrailLengthPx = 148f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.76f,
            FlowSpeed = 6.6f,
            ExpandEasePower = 2.08f
        };

    private enum Phase { TelegraphAim = 0, Dash1 = 1, Dash2 = 2, SafeRetreat = 3 }

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int ItemType => (int)Projectile.ai[0];
    private Phase _phase = Phase.TelegraphAim;
    private int _phaseTicks;
    private int _facing = 1;

    private Vector2 _anchorWorld;      // Зафиксированная точка 1-го рывка (макс 500px от игрока)
    private Vector2 _dash2DestWorld;   // Конечная точка телеграфа 2-го рывка
    private Vector2 _dash2Dir = Vector2.UnitX;
    private Vector2 _retreatDestWorld; // Безопасная зона >=400px от ударенного врага
    private Vector2 _executeCenter;
    private bool _executed30Mark;
    private bool _cooldownStarted;
    private int _execFlashAge;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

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
        Projectile.timeLeft = 220;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_phase == Phase.Dash1 || _phase == Phase.Dash2) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != Phase.Dash1 && _phase != Phase.Dash2)
            return false;

        Player owner = Main.player[Projectile.owner];
        float rad = _phase == Phase.Dash2 ? 105f : 76f;
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == Phase.Dash2 && target.TryGetGlobalNPC(out EidolonMarkGlobalNPC mk) && mk.IsReadyForExecution(Projectile.owner))
        {
            modifiers.SourceDamage *= 6.40f; // Мощнейший удар-казнь по 30 меткам!
            modifiers.ArmorPenetration += 50;
            modifiers.SetCrit();
        }
        else if (_phase == Phase.Dash2)
        {
            modifiers.SourceDamage *= 2.35f;
            modifiers.ArmorPenetration += 32;
        }
        else
        {
            modifiers.SourceDamage *= 1.15f;
            modifiers.ArmorPenetration += 22;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        // Столкновение во 2-м рывке с врагом, на котором 30 меток -> ПОЛНАЯ НЕУЯЗВИМОСТЬ + 8 ПОРТАЛОВ С КОСАМИ + ОТХОД >=400px!
        if (_phase == Phase.Dash2 && !_executed30Mark && owner.active
            && target.TryGetGlobalNPC(out EidolonMarkGlobalNPC mk) && mk.IsReadyForExecution(Projectile.owner))
        {
            _executed30Mark = true;
            _execFlashAge = 0;
            _executeCenter = target.Center;
            mk.ConsumeAllMarks();

            var ep = owner.GetModPlayer<EidolonRiftPlayer>();
            ep.GrantFullImmunity(42); // Полная неуязвимость на удар и весь отход >=400px!

            // Вокруг врага открываются 8 пространственных порталов, из которых вылазят косы и бьют!
            if (Projectile.owner == Main.myPlayer)
            {
                int portalScytheType = ModContent.ProjectileType<EidolonPortalScythe>();
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i / 8f) * MathHelper.TwoPi + Main.rand.NextFloat(-0.08f, 0.08f);
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        target.Center,
                        Vector2.Zero,
                        portalScytheType,
                        Projectile.damage,
                        5.5f,
                        Projectile.owner,
                        ai0: target.whoAmI,
                        ai1: ang,
                        ai2: i * 3 // Эффектный быстрый каскад 8 порталов по кругу!
                    );
                }
            }

            // Выбираем безопасную свободную зону минимум в 400px от ударенного врага и переходим в рывок-отход!
            _retreatDestWorld = ep.FindSafeRetreatSpot(target.Center, minDistFromEnemy: 400f, maxDistFromEnemy: 660f);
            _phase = Phase.SafeRetreat;
            _phaseTicks = 0;
            _trailCount = 0;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.15f, Volume = 1.0f }, target.Center);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, target.Center);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.85f }, target.Center);

                EidolonAfterglowSystem.EmitSlash(target.Center, 340f, _dash2Dir.ToRotation(), _facing, 5.95f, _dash2Dir.ToRotation() * 0.35f, 0.55f, 0.96f, 1.0f, 22);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 42, 13f, 56f, CyanConstell, StarlightWhite, 0.89f, 9, 20, 1.62f);
                ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 26, 6f, 22f, 0.90f, 1.75f);

                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, CultistGold, "✦ EIDOLON RIFT EXECUTION! ✦", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, -0.36f, 0.82f, 0.16f, owner.HeldItem, 0.95f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        target.Center, _dash2Dir, 9.8f, 12f, 14, 1500f
                    ));
                }
            }
            return;
        }

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 10f, 38f, AstralViolet, CyanConstell, 0.89f, 7, 15, 1.28f);
            ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 8, 4f, 14f, 0.80f, 1.40f);
        }
    }

    private static Vector2 PreviewSafePoint(Player owner, Vector2 startCenter, Vector2 desiredCenter, float maxDist)
    {
        Vector2 delta = desiredCenter - startCenter;
        float dist = delta.Length();
        if (dist > maxDist)
            delta = (delta / dist) * maxDist;

        Vector2 cur = startCenter - owner.Size * 0.5f;
        int steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 6f));
        Vector2 step = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector2 res = Collision.TileCollision(cur, step, owner.width, owner.height, fallThrough: true, fall2: true, gravDir: (int)owner.gravDir);
            Vector2 cand = MeleeMotionHelper.ClampToWorld(cur + res, owner.width, owner.height);
            if (MeleeMotionHelper.HasFullSolidTileOverlap(cand, owner.width, owner.height))
                break;
            cur = cand;
            if ((res - step).LengthSquared() > 0.25f)
                break;
        }
        return cur + owner.Size * 0.5f;
    }

    private void PushTrail(Vector2 pt)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pt;
        _trailCount = keep + 1;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var ep = owner.GetModPlayer<EidolonRiftPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        if (_executed30Mark)
            _execFlashAge++;

        // =====================================================================
        // ФАЗА 1 (ВАРИАНТ А): ФИКСАЦИЯ ТОЧКИ 1-ГО РЫВКА (<=500px) + ВЕКТОР 2-ГО РЫВКА КУРСОРОМ!
        // =====================================================================
        if (_phase == Phase.TelegraphAim)
        {
            if (_phaseTicks == 0)
            {
                Vector2 initialCursor = Projectile.owner == Main.myPlayer
                    ? Main.MouseWorld
                    : (owner.MountedCenter + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 320f);
                _anchorWorld = PreviewSafePoint(owner, owner.MountedCenter, initialCursor, MaxDash1DistPx);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.45f, Volume = 0.65f }, _anchorWorld);
            }

            _phaseTicks++;
            // Если игрок движется во время прицеливания — не даём якорю улететь дальше 500px от игрока
            if (Vector2.DistanceSquared(owner.MountedCenter, _anchorWorld) > MaxDash1DistPx * MaxDash1DistPx)
                _anchorWorld = PreviewSafePoint(owner, owner.MountedCenter, _anchorWorld, MaxDash1DistPx);

            Vector2 cursorNow = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (_anchorWorld + Vector2.UnitX * 320f);
            Vector2 fromAnchor = cursorNow - _anchorWorld;
            if (fromAnchor.LengthSquared() < 42f * 42f)
            {
                // Если курсор ещё не сдвинут от точки 1 — продолжаем вектор игрок -> точка 1!
                Vector2 fallbackDir = (_anchorWorld - owner.MountedCenter).SafeNormalize(new Vector2(owner.direction, 0f));
                _dash2DestWorld = PreviewSafePoint(owner, _anchorWorld, _anchorWorld + fallbackDir * 360f, MaxDash2DistPx);
            }
            else
            {
                _dash2DestWorld = PreviewSafePoint(owner, _anchorWorld, cursorNow, MaxDash2DistPx);
            }

            _dash2Dir = (_dash2DestWorld - _anchorWorld).SafeNormalize(new Vector2(owner.direction, 0f));
            _facing = (_anchorWorld.X >= owner.MountedCenter.X) ? 1 : -1;
            owner.ChangeDir(_facing);
            owner.velocity.X *= 0.90f;
            Projectile.Center = owner.MountedCenter;

            float armRot = (-0.65f) * _facing;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot * 0.7f);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
            bool flip = _facing < 0;
            float aimAng = (_facing > 0 ? -2.05f : -1.09f);
            ep.ReportActivePose(hand, aimAng + (flip ? -0.8529f : 0.8529f), flip, scale: 0.62f, glow: 2.35f);

            bool holdingRmb = Projectile.owner == Main.myPlayer
                ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
                : false;

            if ((!holdingRmb && _phaseTicks >= 4) || _phaseTicks >= MaxAimTicks)
            {
                if (!_cooldownStarted)
                {
                    _cooldownStarted = true;
                    ep.StartRiftDashCooldown(); // 12 секунд КД ПКМ!
                }

                _phase = Phase.Dash1;
                _phaseTicks = 0;
                _trailCount = 0;
                PushTrail(owner.MountedCenter);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.96f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 18, 10f, 36f, AstralViolet, CyanConstell, 0.89f, 7, 15, 1.28f);
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: РЫВОК 1 (КОНТАКТ-ИММУН) В ВЫБРАННУЮ ОБЛАСТЬ (<=500px)!
        // =====================================================================
        if (_phase == Phase.Dash1)
        {
            ep.KeepContactImmune(5);
            _phaseTicks++;

            Vector2 toAnchor = _anchorWorld - owner.MountedCenter;
            float dist = toAnchor.Length();
            float stepPx = MathF.Max(42f, dist / Math.Max(1, Dash1Ticks - _phaseTicks + 1));
            Vector2 dir = toAnchor.SafeNormalize(new Vector2(_facing, 0f));
            var res = MeleeMotionHelper.SafeStepMove(owner, dir * MathF.Min(dist, stepPx), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = dir * 8f;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            _facing = dir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);
            Projectile.Center = owner.MountedCenter;
            PushTrail(owner.MountedCenter);

            float dAng = dir.ToRotation() + 2.45f * _facing;
            float armRot = dAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
            bool flip = _facing < 0;
            ep.ReportActivePose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot), dAng + (flip ? -0.8529f : 0.8529f), flip, scale: 0.64f, glow: 2.55f);

            if (dist <= 26f || _phaseTicks >= Dash1Ticks || res.ActualDelta.LengthSquared() < 2f)
            {
                _phase = Phase.Dash2;
                _phaseTicks = 0;
                Projectile.ResetLocalNPCHitImmunity();

                // Пересчитываем направление 2-го рывка от фактической точки прибытия к концу телеграфа
                _dash2Dir = (_dash2DestWorld - owner.MountedCenter).SafeNormalize(_dash2Dir);
                _facing = _dash2Dir.X >= 0f ? 1 : -1;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.20f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 0.88f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 11f, 42f, CyanConstell, StarlightWhite, 0.89f, 7, 16, 1.38f);
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 3: РЫВОК 2 ПО ТЕЛЕГРАФУ (ПОЛНАЯ НЕУЯЗВИМОСТЬ ПРИ ПОПАДАНИИ ПО 30 МЕТКАМ!)
        // =====================================================================
        if (_phase == Phase.Dash2)
        {
            ep.KeepContactImmune(5);
            // Если на пути прямо перед нами враг с 30 метками — превентивно включаем полную неуязвимость!
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (n.active && !n.friendly && n.life > 0
                    && Vector2.DistanceSquared(owner.MountedCenter, n.Center) <= 210f * 210f
                    && n.TryGetGlobalNPC(out EidolonMarkGlobalNPC mk) && mk.IsReadyForExecution(Projectile.owner))
                {
                    ep.GrantFullImmunity(14);
                    break;
                }
            }

            _phaseTicks++;
            Vector2 toEnd = _dash2DestWorld - owner.MountedCenter;
            float dist = toEnd.Length();
            float stepPx = MathF.Max(48f, dist / Math.Max(1, Dash2Ticks - _phaseTicks + 1));
            Vector2 dir = toEnd.SafeNormalize(_dash2Dir);
            var res = MeleeMotionHelper.SafeStepMove(owner, dir * MathF.Min(dist, stepPx), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = dir * 10f;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            _facing = dir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);
            Projectile.Center = owner.MountedCenter;
            PushTrail(owner.MountedCenter);

            float dAng = dir.ToRotation();
            float armRot = dAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
            bool flip = _facing < 0;
            ep.ReportActivePose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot), dAng + (flip ? -0.8529f : 0.8529f), flip, scale: 0.66f, glow: 2.85f);

            if (!Main.dedServ && _phaseTicks % 2 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.EidolonRiftNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(16f, 16f),
                    -dir * Main.rand.NextFloat(6f, 14f),
                    scaleMult: Main.rand.NextFloat(0.85f, 1.45f),
                    lifetimeOverride: 15
                );
            }

            if (dist <= 28f || _phaseTicks >= Dash2Ticks || res.ActualDelta.LengthSquared() < 2f)
            {
                if (!Main.dedServ)
                    EidolonAfterglowSystem.EmitSlash(owner.MountedCenter, 260f, dAng, _facing, 4.40f, dAng, 0.44f, 0.90f, 0.94f, 16);
                owner.velocity *= 0.45f;
                Projectile.Kill();
            }
            return;
        }

        // =====================================================================
        // ФАЗА 4: БЕЗОПАСНЫЙ РЫВОК-ОТХОД В СВОБОДНУЮ ЗОНУ >=400px ПОСЛЕ КАЗНИ 30 МЕТОК!
        // =====================================================================
        ep.GrantFullImmunity(12);
        _phaseTicks++;
        Vector2 toSafe = _retreatDestWorld - owner.MountedCenter;
        float distSafe = toSafe.Length();
        float stepSafe = MathF.Max(56f, distSafe / Math.Max(1, RetreatTicks - _phaseTicks + 1));
        Vector2 dirSafe = toSafe.SafeNormalize(new Vector2(-_facing, -0.35f));

        MeleeMotionHelper.SafeStepMove(owner, dirSafe * MathF.Min(distSafe, stepSafe), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        owner.velocity = dirSafe * 4.5f;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        owner.ChangeDir(_executeCenter.X >= owner.MountedCenter.X ? 1 : -1);
        Projectile.Center = owner.MountedCenter;
        PushTrail(owner.MountedCenter);

        if (distSafe <= 26f || _phaseTicks >= RetreatTicks)
        {
            owner.velocity = new Vector2(0f, -2.5f);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.55f, Volume = 0.78f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 18, 9f, 32f, CyanConstell, StarlightWhite, 0.89f, 7, 15, 1.25f);
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        // 1. ДВУХСТУПЕНЧАТЫЙ ТЕЛЕГРАФ ВАРИАНТА А (Игрок -> Точка 1 <=500px -> Линия 2-го рывка!)
        if (_phase == Phase.TelegraphAim)
        {
            Texture2D rib = EffectDrawing.SoftBeamRibbon;
            Vector2 ribOrig = new(0f, rib.Height * 0.5f);
            float pulse = 0.74f + 0.26f * MathF.Sin(time * 12f);

            // Линия 1: Игрок -> Зафиксированная точка 1-го рывка
            Vector2 d1 = _anchorWorld - owner.MountedCenter;
            float l1 = d1.Length();
            if (l1 > 16f)
            {
                float r1 = d1.ToRotation();
                Main.spriteBatch.Draw(rib, owner.MountedCenter - Main.screenPosition, null, EffectDrawing.Surface(VoidMid, 0.72f),
                    r1, ribOrig, new Vector2(l1 / rib.Width, 9f / rib.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(rib, owner.MountedCenter - Main.screenPosition, null, EffectDrawing.Emission(AstralViolet, 0.85f * pulse),
                    r1, ribOrig, new Vector2(l1 / rib.Width, 3.6f / rib.Height), SpriteEffects.None, 0f);
            }

            // Портал точки 1-го рывка (AstralRiftPortal.fx)
            EffectDrawing.DrawAstralRiftPortal(
                Main.spriteBatch, _anchorWorld, 88f + 10f * pulse, 88f + 10f * pulse,
                time * 1.4f, open01: 1f, opacity: 0.90f, intensity01: 0.85f, seed: Projectile.identity * 3.1f
            );

            // Линия 2 (главный телеграф 2-го рывка!): Точка 1 -> Курсор!
            Vector2 d2 = _dash2DestWorld - _anchorWorld;
            float l2 = d2.Length();
            if (l2 > 16f)
            {
                float r2 = d2.ToRotation();
                Main.spriteBatch.Draw(rib, _anchorWorld - Main.screenPosition, null, EffectDrawing.Surface(VoidMid, 0.80f),
                    r2, ribOrig, new Vector2(l2 / rib.Width, 14f / rib.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(rib, _anchorWorld - Main.screenPosition, null, EffectDrawing.Emission(CyanConstell, 0.92f * pulse),
                    r2, ribOrig, new Vector2(l2 / rib.Width, 6.2f / rib.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(rib, _anchorWorld - Main.screenPosition, null, EffectDrawing.Emission(StarlightWhite, 0.95f * pulse),
                    r2, ribOrig, new Vector2(l2 / rib.Width, 2.2f / rib.Height), SpriteEffects.None, 0f);

                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch, _anchorWorld - Main.screenPosition, _dash2DestWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 20f) * 5.3f + Projectile.identity,
                    thicknessPx: 2.4f, maxDisplacementPx: 14f, opacity: 0.82f * pulse,
                    darkShadowColor: VoidMid, primaryGlowColor: CyanConstell, coreColor: StarlightWhite, spawnBranches: false
                );

                // Портал и звезда в точке завершения 2-го рывка!
                EffectDrawing.DrawAstralRiftPortal(
                    Main.spriteBatch, _dash2DestWorld, 108f + 12f * pulse, 108f + 12f * pulse,
                    -time * 1.8f, open01: 1f, opacity: 0.95f, intensity01: 1.0f, seed: Projectile.identity * 7.7f
                );
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: _dash2DestWorld - Main.screenPosition,
                    forwardRotation: r2,
                    progress: 0.20f,
                    maxLengthPx: 145f,
                    maxThicknessPx: 11f,
                    darkColor: VoidMid,
                    glowColor: CultistGold,
                    coreColor: StarlightWhite,
                    opacity: 0.92f * pulse,
                    crossRatio: 0.55f
                );
            }

            return false;
        }

        // 2. Гладкий 2-слойный астральный шлейф во время всех 3 рывков (Dash1 / Dash2 / SafeRetreat)!
        if (_trailCount >= 3)
        {
            float w = _phase == Phase.Dash2 ? 62f : (_phase == Phase.SafeRetreat ? 48f : 44f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                w, VoidMid, AstralViolet, CyanConstell, 0.94f, 0.62f
            );
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                w * 0.34f, CyanConstell, StarlightWhite, Color.White, 0.96f, 0.72f
            );
        }

        // 3. Вспышка казни 30 меток (ударная волна + SapphireRays в точке казни во время безопасного отхода!)
        if (_executed30Mark && _execFlashAge <= 16)
        {
            float ep = MathHelper.Clamp(_execFlashAge / 16f, 0f, 1f);
            float efade = 1f - ep * ep;
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _executeCenter, ep, in ExecuteShockwave, opacity: 1.15f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch, _executeCenter - Main.screenPosition,
                diameterPx: MathHelper.Lerp(140f, 440f, ep),
                rotation: time * 3.6f,
                outerColor: VoidMid, innerColor: AstralViolet, coreColor: StarlightWhite,
                intensity: 1.15f * efade, rayDensity: 1.62f, coreRadius: 0.16f
            );
        }

        return false;
    }
}

/// <summary>
/// Разовый ПКМ-апперкот Eidolon Riftscythe (доступен ТОЛЬКО 1 раз во время 12с КД обычного ПКМ):
/// - Мощный размашистый апперкот снизу вверх с большим радиусом поражения (445px) и лёгким подбросом игрока вверх;
/// - При попадании спавнит на враге 4 пространственных портала с вылезающими косами (EidolonPortalScythe) и +2 метки!
/// </summary>
public sealed class EidolonUppercutHoldout : ModProjectile
{
    public override string Texture => EidolonRiftscythe.AssetPath;

    private const int TotalTicks = 19;
    private const float UppercutRadiusPx = 445f;

    private static readonly Color VoidMid = new(10, 7, 24);
    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color CultistGold = new(242, 204, 108);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = -1;
    private int _portalTargetsTriggered;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1350;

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
        Projectile.timeLeft = TotalTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= TotalTicks - 3) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter + new Vector2(_facing * 52f, -14f);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, pivot) <= UppercutRadiusPx * UppercutRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.25f;
        modifiers.ArmorPenetration += 40;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (target.TryGetGlobalNPC(out EidolonMarkGlobalNPC mk))
            mk.AddMark(Projectile.owner, 2);

        // При попадании спавнит пространственные косы из порталов прямо на враге (до 2 целей = макс 8 порталов)!
        if (Projectile.owner == Main.myPlayer && _portalTargetsTriggered < 2)
        {
            _portalTargetsTriggered++;
            int portalScytheType = ModContent.ProjectileType<EidolonPortalScythe>();
            float baseAng = Main.rand.NextFloat(MathHelper.TwoPi);
            for (int i = 0; i < 4; i++)
            {
                float ang = baseAng + (i / 4f) * MathHelper.TwoPi + Main.rand.NextFloat(-0.12f, 0.12f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center,
                    Vector2.Zero,
                    portalScytheType,
                    Projectile.damage,
                    5.0f,
                    Projectile.owner,
                    ai0: target.whoAmI,
                    ai1: ang,
                    ai2: i * 3
                );
            }
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 22, 11f, 44f, CyanConstell, StarlightWhite, 0.89f, 8, 17, 1.42f);
            ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, target.Center, 12, 4.5f, 16f, 0.85f, 1.55f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 4)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        Vector2 pivot = owner.MountedCenter + new Vector2(_facing * 52f, -14f);
        EidolonAfterglowSystem.EmitSlash(
            pivot, UppercutRadiusPx, _bladeAng, _swingDir,
            Math.Clamp(_sweptRad * 0.94f, 0.6f, 4.35f), 0f, 0.94f,
            opacity: 0.90f, intensity: 1.0f, maxAge: 18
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

        var ep = owner.GetModPlayer<EidolonRiftPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            // Восходящий апперкот: при взгляде вправо (+1) рубит снизу-вверх против часовой (-1),
            // при взгляде влево (-1) рубит снизу-вверх по часовой (+1)!
            _swingDir = -_facing;
            float fwd = _facing > 0 ? 0f : MathHelper.Pi;
            _startAng = fwd + 1.85f * _facing; // Старт снизу впереди!

            // Небольшой резкий подброс игрока вверх-вперёд с контакт-иммуном!
            ep.KeepContactImmune(14);
            owner.velocity = new Vector2(_facing * 6.5f, -10.2f);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f, Volume = 1.0f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.15f, Volume = 0.72f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + new Vector2(_facing * 40f, 12f), 26, 12f, 48f,
                    AstralViolet, CyanConstell, 0.89f, 8, 18, 1.48f,
                    coneAngle: -MathHelper.PiOver2 + _facing * 0.45f, coneSpread: 1.45f
                );
                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, CultistGold, "RIFT UPPERCUT!", dramatic: true);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, -Vector2.UnitY, 6.8f, 11f, 11, 1200f
                    ));
                }
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        if (_age <= 10)
            ep.KeepContactImmune(4);

        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        _sweptRad = 4.25f * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float armRot = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;
        bool flip = _swingDir < 0;
        ep.ReportActivePose(hand, _bladeAng + (flip ? -0.8529f : 0.8529f), flip, scale: 0.68f, glow: 2.95f);

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 pivot = owner.MountedCenter + new Vector2(_facing * 52f, -14f);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.30f);

        // 1. Основной мощный восходящий полумесяц AstralScytheSlash.fx (445px!)
        EffectDrawing.DrawAstralScytheSlash(
            Main.spriteBatch, pivot, UppercutRadiusPx, _bladeAng, _swingDir,
            dynArc, 0f, 0.94f, env * 0.98f, 1.0f, Projectile.identity * 6.1f
        );
        // Внутреннее звёздно-золотое ребро апперкота
        EffectDrawing.DrawAstralScytheSlash(
            Main.spriteBatch, pivot, UppercutRadiusPx * 0.84f, _bladeAng - _swingDir * 0.16f, _swingDir,
            dynArc * 0.82f, 0f, 0.94f, env * 0.72f, 1.0f, Projectile.identity * 13.3f
        );

        // 2. Астральная молния и вспышка на ведущей дуге апперкота
        Vector2 tip = pivot + _bladeAng.ToRotationVector2() * (UppercutRadiusPx * 0.92f);
        Vector2 mid = pivot + (_bladeAng - _swingDir * 1.1f).ToRotationVector2() * (UppercutRadiusPx * 0.88f);
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, mid - Main.screenPosition, tip - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 5.7f + Projectile.identity,
            thicknessPx: 3.4f * env, maxDisplacementPx: 22f, opacity: 0.92f * env,
            darkShadowColor: VoidMid, primaryGlowColor: CyanConstell, coreColor: StarlightWhite, spawnBranches: true
        );

        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch, (pivot + new Vector2(_facing * 95f, -75f)) - Main.screenPosition,
            diameterPx: MathHelper.Lerp(130f, 360f, t),
            rotation: time * 3.4f,
            outerColor: VoidMid, innerColor: AstralViolet, coreColor: StarlightWhite,
            intensity: 1.05f * env, rayDensity: 1.56f, coreRadius: 0.16f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.18f,
            maxLengthPx: 320f * env,
            maxThicknessPx: 20f,
            darkColor: VoidMid,
            glowColor: CultistGold,
            coreColor: StarlightWhite,
            opacity: 0.95f * env,
            crossRatio: 0.65f
        );

        return false;
    }
}

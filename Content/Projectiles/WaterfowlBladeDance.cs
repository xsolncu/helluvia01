#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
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

public sealed class WaterfowlBladeDance : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/VajraDuelistBlade/VajraDuelistBlade";

    private int BladeItemType => (int)Projectile.ai[0];
    private MeleeWeaponProfile? Profile => MeleeWeaponProfile.For(BladeItemType);

    private enum DancePhase
    {
        Flurry = 0,
        VacuumPull = 1,
        FinisherRelease = 2
    }

    private struct PhantomSlashArc
    {
        public Vector2 LocalOffset;
        public float StartAngle;
        public float SweepAngle;
        public int Direction;
        public float Length;
        public float Tilt;
        public float ArcSpan;
        public int Age;
        public int MaxAge;
        public bool IsOffhand;
        public float EllipseRotation;
        
    }

    private readonly List<PhantomSlashArc> _slashArcs = new(44);
    private DancePhase _phase = DancePhase.Flurry;
    private int _danceTicks;
    private int _phaseTicks;
    private int _stepIndex;
    private bool _finisherDamageDealt;
    private Vector2 _smoothAim = Vector2.UnitX;
    // Поля для синхронизации мечей с реальными ударами
    private float _mainBladeAngle;
    private float _offBladeAngle;
    private float _mainBladeScaleTilt = 1f;
    private float _offBladeScaleTilt = 1f;
    private int _bladeSnapFlashTicks;
    // Добавь эти поля в класс WaterfowlBladeDance:
    private float _targetMainBladeAngle;
    private float _targetOffBladeAngle;
    private float _smoothMainBladeAngle;
    private float _smoothOffBladeAngle;
    private float _blurIntensity;
    internal bool IsInFlurryPhase => _phase == DancePhase.Flurry;
    internal Vector2 SmoothAim => _smoothAim;
    internal float BlurIntensity => _blurIntensity;
    internal int DanceTicks => _danceTicks;
    internal float MainBladeAngle => _smoothMainBladeAngle;
    internal float OffBladeAngle => _smoothOffBladeAngle;
    

    // Резервный профиль на случай, если в Profile.SwingTrail не задан
    private static readonly EffectDrawing.SwingTrailProfile FallbackSteelTrail = new(
        OuterColor: new Color(18, 22, 32),
        MidColor: new Color(145, 175, 215),
        CoreColor: new Color(242, 248, 255),
        InnerRadiusRatio: 0.42f,
        OuterRadiusRatio: 1.14f,
        ArcLengthRadians: 2.85f,
        Opacity: 0.90f
    );

    public override void SetDefaults()
    {
        Projectile.width = 290;
        Projectile.height = 290;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.timeLeft = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        var gracePlayer = owner.GetModPlayer<DuelistGracePlayer>();

        Projectile.timeLeft = 4;
        Projectile.localNPCHitCooldown = Math.Max(2, cfg.DanceHitCooldown);
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.heldProj = Projectile.whoAmI;

        float bladeLen = (Profile?.Length ?? 261f) * (Profile?.Scale ?? 0.47f) * cfg.DanceRadiusScale;

        // =====================================================================
        // ФАЗА 1: БЕСКОНЕЧНЫЙ ТАНЕЦ ПАРНЫХ КЛИНКОВ (пока зажата ПКМ)
        // =====================================================================
        if (_phase == DancePhase.Flurry)
        {
            bool holdingRight = Main.myPlayer == Projectile.owner
                ? (Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
                : owner.channel;

            if (!holdingRight && _danceTicks > 6)
            {
                if (cfg.EnableVacuumFinisher && _danceTicks >= cfg.MinDanceTicksForFinisher)
                {
                    _phase = DancePhase.VacuumPull;
                    _phaseTicks = 0;
                    _slashArcs.Clear();
                    owner.velocity *= 0.25f;

                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.55f, Volume = 0.75f }, owner.MountedCenter);
                    return;
                }

                owner.fullRotation = 0f;
                Projectile.Kill();
                return;
            }

            if (Main.myPlayer == Projectile.owner)
            {
                Vector2 toCursor = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                _smoothAim = Vector2.Lerp(_smoothAim, toCursor, 0.24f).SafeNormalize(toCursor);
            }

            int aimDir = _smoothAim.X >= 0f ? 1 : -1;
            owner.ChangeDir(aimDir);

            // Чередуем резкий выпад к курсору (6 тиков) и короткую разгрузку (4 тика)
            int cycle = _danceTicks % 10;
            float targetBodyRot;

            if (cycle < 6)
            {
                float dashT = cycle / 5f;
                float dashSpeed = MathHelper.Lerp(17.5f, 7.0f, dashT);
                owner.velocity = Vector2.Lerp(owner.velocity, _smoothAim * dashSpeed, 0.55f);
                targetBodyRot = 0.34f * aimDir; // Чёткий боевой наклон вперёд (~20°) без переворота
                _blurIntensity = MathHelper.Lerp(_blurIntensity, 1f, 0.45f);
            }
            else
            {
                owner.velocity *= 0.82f;
                targetBodyRot = 0.08f * aimDir;
                _blurIntensity = MathHelper.Lerp(_blurIntensity, 0.1f, 0.30f);
            }

            owner.fallStart = (int)(owner.position.Y / 16f);
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = MathHelper.Lerp(owner.fullRotation, targetBodyRot, 0.35f);

            if (owner.legFrame.Height > 0)
                owner.legFrame.Y = owner.legFrame.Height * 5;

            Projectile.Center = owner.MountedCenter + _smoothAim * (bladeLen * 0.22f);
            Projectile.rotation = _smoothAim.ToRotation();

            int interval = Math.Max(1, cfg.DanceSlashInterval);
            if (_danceTicks % interval == 0)
            {
                SpawnNextDanceSlash(owner, bladeLen, gracePlayer, cfg);

                if (_stepIndex % 2 == 0)
                    SpawnNextDanceSlash(owner, bladeLen * 0.96f, gracePlayer, cfg);

                if (!Main.dedServ && _danceTicks % 4 == 0)
                {
                    SoundEngine.PlaySound(
                        SoundID.Item71 with { Pitch = Main.rand.NextFloat(0.25f, 0.58f), Volume = 0.46f },
                        Projectile.Center
                    );
                }
            }

            // Плавная дуэльная восьмёрка двух клинков в противофазе вокруг направления курсора
            float wave = _danceTicks * 0.34f * aimDir;
            float baseRot = _smoothAim.ToRotation();
            _smoothMainBladeAngle = MathHelper.WrapAngle(baseRot + MathF.Sin(wave) * 1.35f);
            _smoothOffBladeAngle = MathHelper.WrapAngle(baseRot - MathF.Sin(wave) * 1.35f + MathF.Cos(wave) * 0.45f);
            _mainBladeScaleTilt = 0.88f + 0.12f * MathF.Cos(wave);
            _offBladeScaleTilt = 0.88f - 0.12f * MathF.Cos(wave);

            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _smoothMainBladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _smoothOffBladeAngle - MathHelper.PiOver2);

            _danceTicks++;
        }
        // =====================================================================
        // ФАЗА 2: ВАКУУМНОЕ СТЯГИВАНИЕ ПЕРЕД ФИНИШЕРОМ
        // =====================================================================
        else if (_phase == DancePhase.VacuumPull)
        {
            _phaseTicks++;
            owner.velocity *= 0.80f;
            owner.fullRotation = MathHelper.Lerp(owner.fullRotation, 0f, 0.35f);
            Projectile.friendly = false;

            if (!Main.dedServ)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector2 dir = Main.rand.NextVector2Unit();
                    Vector2 spawnPos = owner.MountedCenter + dir * Main.rand.NextFloat(110f, 185f);
                    gracePlayer.SpawnWindNeedle(
                        spawnPos,
                        -dir * 16f,
                        cfg.WindNeedleLengthPx * 1.4f,
                        cfg.WindNeedleThicknessPx * 1.1f,
                        cfg.VacuumPullTicks
                    );
                }
            }

            float crossAngle = _smoothAim.ToRotation();
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, crossAngle - MathHelper.PiOver2 - 0.55f * owner.direction);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, crossAngle - MathHelper.PiOver2 + 0.55f * owner.direction);

            if (_phaseTicks >= Math.Max(4, cfg.VacuumPullTicks))
            {
                _phase = DancePhase.FinisherRelease;
                _phaseTicks = 0;
                gracePlayer.TriggerGhostStep(cfg.FinisherSlashTicks);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.95f }, owner.MountedCenter);
                    if (cfg.FinisherShake > 0f && Projectile.owner == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, _smoothAim, cfg.FinisherShake, 8f, 10, 650f
                        ));
                    }
                }
            }
        }
        // =====================================================================
        // ФАЗА 3: ФИНАЛЬНЫЙ ПЕРЕКРЁСТНЫЙ РОСПУСК ОБОИМИ КЛИНКАМИ
        // =====================================================================
        else if (_phase == DancePhase.FinisherRelease)
        {
            _phaseTicks++;
            int maxFinisher = Math.Max(8, cfg.FinisherSlashTicks);

            owner.fullRotation = 0f;
            Projectile.Center = owner.MountedCenter + _smoothAim * 28f;

            if (!_finisherDamageDealt && _phaseTicks == 2 && Projectile.owner == Main.myPlayer)
            {
                _finisherDamageDealt = true;
                int baseFinDamage = (int)MathF.Round(Projectile.damage * cfg.FinisherDamageMultiplier);
                float rSq = cfg.FinisherRadius * cfg.FinisherRadius;

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal)
                        continue;

                    if (Vector2.DistanceSquared(owner.MountedCenter, npc.Center) <= rSq)
                    {
                        // Считываем все накопленные метки Ваджры (+2% за штуку) и разряжаем их
                        float markMult = gracePlayer.ConsumeFinisherMultiplier(npc);
                        int finalDamage = (int)MathF.Round(baseFinDamage * markMult);
                        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;

                        npc.SimpleStrikeNPC(
                            finalDamage,
                            hitDir,
                            crit: Main.rand.NextBool(4),
                            knockBack: Projectile.knockBack * 1.9f,
                            damageType: DamageClass.Melee
                        );

                        if (!Main.dedServ && markMult > 1.01f)
                        {
                            for (int s = 0; s < 6; s++)
                            {
                                Vector2 sparkVel = Main.rand.NextVector2CircularEdge(9.5f, 9.5f);
                                gracePlayer.SpawnWindNeedle(npc.Center, sparkVel, cfg.WindNeedleLengthPx * 1.35f, cfg.WindNeedleThicknessPx * 1.15f, 14);
                            }
                        }
                    }
                }
            }

            if (!Main.dedServ && _phaseTicks <= 5)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector2 dir = Main.rand.NextVector2Unit();
                    gracePlayer.SpawnWindNeedle(
                        owner.MountedCenter + dir * 28f,
                        dir * Main.rand.NextFloat(11f, 18f),
                        cfg.WindNeedleLengthPx * 1.6f,
                        cfg.WindNeedleThicknessPx * 1.2f,
                        15
                    );
                }
            }

            if (_phaseTicks >= maxFinisher)
            {
                Projectile.Kill();
                return;
            }
        }

        // Обновление активных дуг
        for (int i = _slashArcs.Count - 1; i >= 0; i--)
        {
            PhantomSlashArc arc = _slashArcs[i];
            arc.Age++;
            if (arc.Age >= arc.MaxAge)
                _slashArcs.RemoveAt(i);
            else
                _slashArcs[i] = arc;
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.75f, 0.88f, 1.05f));
    }

    private void SpawnNextDanceSlash(Player owner, float bladeLen, DuelistGracePlayer gracePlayer, DuelistGraceProfile cfg)
    {
        bool isOffhand = (_stepIndex % 2) == 1;
        int pattern = _stepIndex % 8;
        _stepIndex++;

        float baseAim = _smoothAim.ToRotation();
        float startAngle;
        float sweepAngle;
        int dir;
        float tilt;
        float ellipseRot = 0f;
        float arcSpan;
        float lengthMult = Main.rand.NextFloat(1.02f, 1.16f);
        Vector2 offset = Vector2.Zero;

        switch (pattern)
        {
            case 0: // Правая вертикальная дуга сверху-вниз (вытянута по вертикали)
                startAngle = -1.35f;
                sweepAngle = 2.70f;
                dir = 1;
                tilt = 0.72f;
                ellipseRot = 1.28f; // Поворот эллипса в вертикальную плоскость справа
                arcSpan = 2.75f;
                break;

            case 1: // Левая вертикальная дуга снизу-вверх (вытянута по вертикали)
                startAngle = MathHelper.Pi - 1.35f;
                sweepAngle = 2.70f;
                dir = 1;
                tilt = 0.72f;
                ellipseRot = -1.28f; // Поворот эллипса в вертикальную плоскость слева
                arcSpan = 2.75f;
                break;

            case 2: // Широкий горизонтальный вихрь по часовой
                startAngle = baseAim - 1.65f * owner.direction;
                sweepAngle = 3.25f;
                dir = owner.direction;
                tilt = 0.74f;
                arcSpan = 3.95f;
                break;

            case 3: // Правая встречная вертикальная дуга снизу-вверх (образует вертикальный X справа)
                startAngle = 1.35f;
                sweepAngle = 2.70f;
                dir = -1;
                tilt = 0.72f;
                ellipseRot = -1.28f;
                arcSpan = 2.75f;
                break;

            case 4: // Левая встречная вертикальная дуга сверху-вниз (образует вертикальный X слева)
                startAngle = MathHelper.Pi + 1.35f;
                sweepAngle = 2.70f;
                dir = -1;
                tilt = 0.72f;
                ellipseRot = 1.28f;
                arcSpan = 2.75f;
                break;

            case 5: // Обратный широкий горизонтальный вихрь второй рукой
                startAngle = baseAim + 1.65f * owner.direction;
                sweepAngle = 3.25f;
                dir = -owner.direction;
                tilt = 0.72f;
                arcSpan = 3.95f;
                break;

            case 6: // Косой диагональный разрез сверху-вниз
                startAngle = baseAim - 1.25f * owner.direction;
                sweepAngle = 2.50f;
                dir = owner.direction;
                tilt = 0.48f;
                ellipseRot = 0.45f * owner.direction;
                arcSpan = 2.95f;
                offset = _smoothAim * (cfg.DanceForwardOffset * 0.45f);
                break;

            default: // Встречный диагональный разрез снизу-вверх
                startAngle = baseAim + 1.25f * owner.direction;
                sweepAngle = 2.50f;
                dir = -owner.direction;
                tilt = 0.48f;
                ellipseRot = -0.45f * owner.direction;
                arcSpan = 2.95f;
                offset = _smoothAim * (cfg.DanceForwardOffset * 0.45f);
                break;
        }

        _slashArcs.Add(new PhantomSlashArc
        {
            LocalOffset = offset,
            StartAngle = startAngle,
            SweepAngle = sweepAngle,
            Direction = dir,
            Length = bladeLen * lengthMult,
            Tilt = tilt,
            EllipseRotation = ellipseRot,
            ArcSpan = arcSpan,
            Age = 0,
            MaxAge = 10,
            IsOffhand = isOffhand
        });

        if (!Main.dedServ)
        {
            float midAngle = startAngle + dir * (sweepAngle * 0.5f);
            Vector2 needleDir = midAngle.ToRotationVector2();
            Vector2 tangent = new Vector2(-needleDir.Y, needleDir.X) * dir;
            gracePlayer.SpawnWindNeedle(
                owner.MountedCenter + offset + needleDir * (bladeLen * 0.90f),
                tangent * (cfg.WindNeedleSpeed * 1.15f),
                cfg.WindNeedleLengthPx * 1.15f,
                cfg.WindNeedleThicknessPx,
                11
            );
        }
        float activeBladeRot = startAngle + dir * (sweepAngle * 0.65f);
        float perspectiveCompress = 1f - (tilt * 0.24f);

        if (isOffhand)
        {
            // Вторая рука всегда работает на противоходе (+ Pi)
            _offBladeScaleTilt = perspectiveCompress;
        }
        else
        {
            _mainBladeScaleTilt = perspectiveCompress;
        }
        _bladeSnapFlashTicks = 3;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, BladeItemType);

        if (!Main.dedServ)
        {
            Player owner = Main.player[Projectile.owner];
            var gracePlayer = owner.GetModPlayer<DuelistGracePlayer>();
            DuelistGraceProfile cfg = VajraDuelistBlade.Grace;

            Vector2 hitPoint = Vector2.Clamp(Projectile.Center, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
            for (int i = 0; i < 3; i++)
            {
                Vector2 sparkVel = Main.rand.NextVector2CircularEdge(7.0f, 7.0f);
                gracePlayer.SpawnWindNeedle(hitPoint, sparkVel, cfg.WindNeedleLengthPx * 0.85f, cfg.WindNeedleThicknessPx, 10);
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
            Main.player[Projectile.owner].fullRotation = 0f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        Main.instance.LoadItem(BladeItemType);
        Texture2D bladeTex = TextureAssets.Item[BladeItemType].Value;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        Vector2 grip = Profile?.Grip ?? new Vector2(64, 192);
        float tipAngle = Profile?.TipAngle ?? -MathHelper.PiOver4;
        float scale = Profile?.Scale ?? 0.47f;
        float bladeLen = (Profile?.Length ?? 261f) * scale * cfg.DanceRadiusScale;

        // Берём точно такой же SwingTrailProfile, как у ЛКМ
        EffectDrawing.SwingTrailProfile lmbTrailProfile = Profile?.SwingTrail ?? FallbackSteelTrail;

        // 1. Отрисовка всех дуг танца через EffectDrawing.DrawSwingTrail (как у ЛКМ) + белый кончик меча
        for (int i = 0; i < _slashArcs.Count; i++)
        {
            PhantomSlashArc arc = _slashArcs[i];
            float t = arc.Age / (float)arc.MaxAge;
            float easedT = 1f - MathF.Pow(1f - t, 1.75f);
            float fade = MathF.Sin(MathHelper.Clamp(t * 1.15f, 0f, 1f) * MathHelper.Pi) * (1f - t * 0.35f);
            if (fade <= 0.01f)
                continue;

            float currentAngle = arc.StartAngle + arc.Direction * (easedT * arc.SweepAngle);
            float currentSpan = arc.ArcSpan * (0.42f + 0.58f * MathF.Min(1f, t * 2.4f));
            Vector2 pivot = owner.MountedCenter + arc.LocalOffset;

            // Основной шлейф через EffectDrawing.DrawSwingTrail — идентично ЛКМ
            EffectDrawing.SwingTrailProfile activeTrail = lmbTrailProfile with
            {
                ArcLengthRadians = currentSpan,
                Opacity = lmbTrailProfile.Opacity * (arc.IsOffhand ? 0.72f : 0.85f)
            };

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: pivot,
                currentAngle: currentAngle,
                swingDirection: arc.Direction,
                bladeLength: arc.Length,
                perspectiveTilt: arc.Tilt,
                profile: activeTrail,
                fadeMultiplier: fade,
                ellipseRotation: arc.EllipseRotation
            );

            DrawOpaqueTipStreak(
                pivotWorldPos: pivot,
                leadingAngle: currentAngle,
                swingDirection: arc.Direction,
                tipRadius: arc.Length * 1.01f,
                streakArcRadians: currentSpan * cfg.TipStreakArcRatio,
                perspectiveTilt: arc.Tilt,
                widthPx: cfg.TipStreakWidthPx * (arc.IsOffhand ? 0.85f : 1.0f),
                opacity: fade * cfg.TipStreakOpacity,
                ellipseRotation: arc.EllipseRotation
            );
        }

        // 2. Отрисовка двух клинков в обеих руках по фазам танца
        if (_phase == DancePhase.Flurry)
        {
            Vector2 mainHandOffset = _smoothMainBladeAngle.ToRotationVector2() * 7f;
            Vector2 offHandOffset = _smoothOffBladeAngle.ToRotationVector2() * 7f;

            DrawBladeInHand(
                bladeTex, owner.MountedCenter + mainHandOffset,
                _smoothMainBladeAngle, grip, tipAngle,
                scale * _mainBladeScaleTilt,
                owner.direction < 0, isOffhand: false
            );
            DrawBladeInHand(
                bladeTex, owner.MountedCenter + offHandOffset,
                _smoothOffBladeAngle, grip, tipAngle,
                scale * 0.96f * _offBladeScaleTilt,
                owner.direction > 0, isOffhand: true
            );

            float innerSwirlRot = _danceTicks * 0.42f * owner.direction;
            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: innerSwirlRot,
                swingDirection: owner.direction,
                bladeLength: 42f,
                perspectiveTilt: 0.62f,
                profile: lmbTrailProfile with
                {
                    InnerRadiusRatio = 0.55f,
                    OuterRadiusRatio = 1.0f,
                    ArcLengthRadians = 3.8f,
                    Opacity = 0.42f
                },
                fadeMultiplier: 0.85f
            );
        }
        else if (_phase == DancePhase.VacuumPull)
        {
            float pullT = Math.Clamp(_phaseTicks / (float)Math.Max(1, cfg.VacuumPullTicks), 0f, 1f);
            float aimRot = _smoothAim.ToRotation();
            float spread = MathHelper.Lerp(1.25f, 0.45f, pullT);

            DrawBladeInHand(bladeTex, owner.MountedCenter + new Vector2(4f * owner.direction, -3f), aimRot - spread * owner.direction, grip, tipAngle, scale, owner.direction < 0, isOffhand: false);
            DrawBladeInHand(bladeTex, owner.MountedCenter + new Vector2(-4f * owner.direction, 3f), aimRot + spread * owner.direction, grip, tipAngle, scale * 0.96f, owner.direction > 0, isOffhand: true);
        }
        else if (_phase == DancePhase.FinisherRelease)
        {
            int maxFinisher = Math.Max(8, cfg.FinisherSlashTicks);
            float t = Math.Clamp(_phaseTicks / (float)maxFinisher, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.35f);
            float fade = MathF.Sin(t * MathHelper.Pi);
            float aimRot = _smoothAim.ToRotation();

            Vector2 finPivot = owner.MountedCenter + _smoothAim * 26f;

            float lead1 = aimRot + MathHelper.Lerp(-1.45f, 1.55f, ease) * owner.direction;
            float lead2 = aimRot + MathHelper.Lerp(1.45f, -1.55f, ease) * owner.direction;
            float finArcSpan = 2.95f * (0.45f + 0.55f * MathF.Min(1f, t * 2.4f));

            if (fade > 0.02f)
            {
                EffectDrawing.DrawSwingTrail(
                    finPivot, lead1, owner.direction,
                    cfg.FinisherRadius * 0.95f, 0.58f,
                    lmbTrailProfile with { ArcLengthRadians = finArcSpan },
                    fade
                );
                EffectDrawing.DrawSwingTrail(
                    finPivot, lead2, -owner.direction,
                    cfg.FinisherRadius * 0.86f, 0.44f,
                    lmbTrailProfile with { ArcLengthRadians = finArcSpan * 0.95f, Opacity = lmbTrailProfile.Opacity * 0.88f },
                    fade
                );

                DrawOpaqueTipStreak(
                    finPivot, lead1, owner.direction,
                    cfg.FinisherRadius * 0.96f, finArcSpan * 0.45f, 0.58f,
                    cfg.TipStreakWidthPx * 1.25f, fade * cfg.TipStreakOpacity
                );
                DrawOpaqueTipStreak(
                    finPivot, lead2, -owner.direction,
                    cfg.FinisherRadius * 0.87f, finArcSpan * 0.45f, 0.44f,
                    cfg.TipStreakWidthPx * 1.15f, fade * cfg.TipStreakOpacity * 0.92f
                );
            }

            Vector2 finCenter = (owner.MountedCenter + _smoothAim * 48f) - Main.screenPosition;

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: finCenter,
                forwardRotation: aimRot + MathHelper.PiOver4,
                progress: t,
                maxLengthPx: cfg.FinisherRadius * 2.65f,
                maxThicknessPx: 28f,
                darkColor: cfg.XFlareDarkColor,
                glowColor: cfg.XFlareGlowColor,
                coreColor: cfg.XFlareCoreColor,
                opacity: 1.0f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: finCenter,
                forwardRotation: aimRot,
                progress: t,
                maxLengthPx: cfg.FinisherRadius * 1.95f,
                maxThicknessPx: 18f,
                darkColor: cfg.XFlareDarkColor,
                glowColor: cfg.XFlareGlowColor,
                coreColor: cfg.XFlareCoreColor,
                opacity: 0.88f
            );

            DrawBladeInHand(bladeTex, owner.MountedCenter, lead1, grip, tipAngle, scale * 1.08f, owner.direction < 0, isOffhand: false);
            DrawBladeInHand(bladeTex, owner.MountedCenter, lead2, grip, tipAngle, scale * 1.04f, owner.direction > 0, isOffhand: true);
        }

        return false;
    }

    private static void DrawOpaqueTipStreak(
        Vector2 pivotWorldPos,
        float leadingAngle,
        int swingDirection,
        float tipRadius,
        float streakArcRadians,
        float perspectiveTilt,
        float widthPx,
        float opacity,
        float ellipseRotation = 0f)
    {
        if (opacity <= 0.02f || streakArcRadians <= 0.03f)
            return;

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribbonOrigin = ribbon.Size() * 0.5f;
        float tiltScaleY = 1f - Math.Clamp(perspectiveTilt, 0f, 0.85f) * 0.65f;
        float cosRot = ellipseRotation != 0f ? MathF.Cos(ellipseRotation) : 1f;
        float sinRot = ellipseRotation != 0f ? MathF.Sin(ellipseRotation) : 0f;
        Vector2 screenPivot = pivotWorldPos - Main.screenPosition;

        Vector2 PointOnArc(float ang)
        {
            float localAng = ang - ellipseRotation;
            Vector2 local = new(MathF.Cos(localAng), MathF.Sin(localAng) * tiltScaleY);
            Vector2 rotated = ellipseRotation != 0f
                ? new Vector2(local.X * cosRot - local.Y * sinRot, local.X * sinRot + local.Y * cosRot)
                : local;
            return screenPivot + rotated * tipRadius;
        }

        const int steps = 12;
        Vector2 prevPoint = PointOnArc(leadingAngle);
        Color darkEdge = new(16, 20, 32);

        for (int s = 1; s <= steps; s++)
        {
            float u = s / (float)steps;
            float angle = leadingAngle - swingDirection * (streakArcRadians * u);
            Vector2 currPoint = PointOnArc(angle);

            Vector2 delta = currPoint - prevPoint;
            float len = delta.Length();
            if (len > 0.1f)
            {
                float taper = MathF.Pow(1f - u, 1.25f);
                float segAlpha = Math.Clamp(opacity * taper, 0f, 1f);
                float segWidth = widthPx * taper;
                Vector2 mid = (prevPoint + currPoint) * 0.5f;
                float rot = delta.ToRotation();
                Vector2 scale = new((len * 1.12f) / ribbon.Width, segWidth / ribbon.Height);

                Main.EntitySpriteDraw(
                    ribbon, mid, null,
                    EffectDrawing.Surface(darkEdge, segAlpha * 0.65f),
                    rot, ribbonOrigin, scale * new Vector2(1.0f, 1.55f), SpriteEffects.None, 0f
                );

                Main.EntitySpriteDraw(
                    ribbon, mid, null,
                    EffectDrawing.Surface(Color.White, segAlpha),
                    rot, ribbonOrigin, scale, SpriteEffects.None, 0f
                );
            }

            prevPoint = currPoint;
        }
    }

    private static void DrawBladeInHand(
        Texture2D tex,
        Vector2 worldHandPos,
        float rotation,
        Vector2 grip,
        float tipAngle,
        float scale,
        bool flipVertical,
        bool isOffhand)
    {
        Vector2 origin = grip;
        if (flipVertical)
            origin.Y = tex.Height - origin.Y;

        float finalRot = rotation + (flipVertical ? -tipAngle : tipAngle);
        SpriteEffects fx = flipVertical ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = worldHandPos - Main.screenPosition;

        Color afterColor = isOffhand ? new Color(90, 125, 175) : new Color(150, 180, 220);
        Main.EntitySpriteDraw(
            tex, screenPos, null,
            EffectDrawing.Emission(afterColor, 0.14f),
            finalRot - 0.12f, origin, scale * 1.02f, fx, 0f
        );

        Color lightTint = Lighting.GetColor((worldHandPos / 16f).ToPoint());
        Color bladeTint = isOffhand
            ? Color.Lerp(lightTint, new Color(195, 220, 255), 0.55f)
            : Color.Lerp(lightTint, Color.White, 0.35f);

        Main.EntitySpriteDraw(
            tex, screenPos, null,
            bladeTint,
            finalRot, origin, scale, fx, 0f
        );
    }
    private static void DrawPlayerSpeedBlur(Player owner, Vector2 moveDir, float intensity)
    {
        if (intensity <= 0.05f)
            return;

        Vector2 smearDir = owner.velocity.LengthSquared() > 1f
            ? Vector2.Normalize(owner.velocity)
            : moveDir;

        // 5 плотных полупрозрачных слоёв вдоль вектора скорости создают эффект смазанного силуэта
        const int blurSamples = 5;
        for (int i = blurSamples; i >= 1; i--)
        {
            float t = i / (float)blurSamples;
            Vector2 offset = -smearDir * (t * 22f * intensity);
            float alpha = (1f - t * 0.75f) * 0.32f * intensity;

            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                owner,
                owner.position + offset,
                owner.fullRotation,
                owner.fullRotationOrigin,
                shadow: 1f - alpha
            );
        }

        // Тонкие серебряные линии скорости поверх смазанного силуэта
        Texture2D ray = EffectDrawing.PointedStarRay;
        Vector2 origin = ray.Size() * 0.5f;
        float rot = smearDir.ToRotation();
        Vector2 centerScreen = owner.MountedCenter - Main.screenPosition;

        for (int s = -1; s <= 1; s++)
        {
            Vector2 perp = new Vector2(-smearDir.Y, smearDir.X) * (s * 11f);
            Vector2 scale = new((54f * intensity) / ray.Width, 1.5f / ray.Height);
            Main.EntitySpriteDraw(
                ray, centerScreen + perp, null,
                EffectDrawing.Emission(new Color(205, 230, 255), 0.55f * intensity),
                rot, origin, scale, SpriteEffects.None, 0f
            );
        }
    }

    private static void DrawMirrorDuelistClones(
        Player owner,
        Texture2D bladeTex,
        Vector2 grip,
        float tipAngle,
        float scale,
        Vector2 aimDir,
        float mainBladeAngle,
        float offBladeAngle,
        float bladeLen,
        int danceTicks)
    {
        // Два фантома по бокам/на противоположной стороне вихря, атакующие навстречу игроку
        float orbitAngle = danceTicks * 0.09f * owner.direction;
        float mirrorDist = MathHelper.Clamp(bladeLen * 0.62f, 52f, 92f);

        int origDir = owner.direction;
        float origRot = owner.fullRotation;

        for (int c = 0; c < 2; c++)
        {
            // Фантом 0 — строго напротив игрока за центром вихря; Фантом 1 — на фланговой орбите
            Vector2 mirrorOffset = c == 0
                ? aimDir * (mirrorDist * 1.15f) + new Vector2(-aimDir.Y, aimDir.X) * (MathF.Sin(orbitAngle) * 26f)
                : aimDir.RotatedBy(MathHelper.PiOver2 * (c == 1 ? 1 : -1) + MathF.Cos(orbitAngle) * 0.45f) * (mirrorDist * 0.85f);

            Vector2 cloneWorldPos = owner.position + mirrorOffset;
            Vector2 cloneCenter = owner.MountedCenter + mirrorOffset;

            // Фантом смотрит и бьёт в противоположную сторону (навстречу игроку)
            owner.direction = -origDir;
            owner.fullRotation = -origRot * 0.75f;

            float cloneShadow = c == 0 ? 0.52f : 0.66f; // 0 = непрозрачный, 1 = невидимый
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                owner,
                cloneWorldPos,
                owner.fullRotation,
                owner.fullRotationOrigin,
                shadow: cloneShadow
            );

            // Отзеркаленные углы клинков фантома, бьющие навстречу
            float mirrorMainRot = MathHelper.WrapAngle(mainBladeAngle + MathHelper.Pi + (c == 0 ? 0.25f : -0.35f));
            float mirrorOffRot = MathHelper.WrapAngle(offBladeAngle + MathHelper.Pi - (c == 0 ? 0.25f : -0.35f));

            DrawPhantomBlade(bladeTex, cloneCenter + mirrorMainRot.ToRotationVector2() * 6f, mirrorMainRot, grip, tipAngle, scale * 0.96f, owner.direction < 0, c == 0 ? 0.55f : 0.38f);
            DrawPhantomBlade(bladeTex, cloneCenter + mirrorOffRot.ToRotationVector2() * 6f, mirrorOffRot, grip, tipAngle, scale * 0.92f, owner.direction > 0, c == 0 ? 0.45f : 0.30f);
        }

        // Обязательно восстанавливаем состояние реального игрока
        owner.direction = origDir;
        owner.fullRotation = origRot;
    }

    private static void DrawPhantomBlade(
        Texture2D tex,
        Vector2 worldHandPos,
        float rotation,
        Vector2 grip,
        float tipAngle,
        float scale,
        bool flipVertical,
        float opacity)
    {
        Vector2 origin = grip;
        if (flipVertical)
            origin.Y = tex.Height - origin.Y;

        float finalRot = rotation + (flipVertical ? -tipAngle : tipAngle);
        SpriteEffects fx = flipVertical ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = worldHandPos - Main.screenPosition;

        Main.EntitySpriteDraw(
            tex, screenPos, null,
            EffectDrawing.Emission(new Color(165, 205, 255), opacity),
            finalRot, origin, scale, fx, 0f
        );
    }
}
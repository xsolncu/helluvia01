#nullable enable
using System;
using System.Collections.Generic;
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
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Projectiles;

public sealed class LonginusSpearHoldout : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;
    private static readonly SoundStyle Stage3AwakenSound = new("helluvia01/Content/Assets/LonginusCrimsonSpear/Stage3AwakenSound")
    {
        Volume = 1.0f,
        PitchVariance = 0.06f
    };

    private int _stageFlashTicks;

    private const int ThrustDurationTicks = 18;
    private const int SlashDurationTicks = 23;
    private const float ThrustReachPx = 360f;
    private const float SlashArcRadians = 2.55f;
    private const int DelayedLightningTicks = 14;
    private const float LmbLightningDamageMult = 0.85f;

    private const int Stage2ThresholdTicks = 42;
    private const int Stage3ThresholdTicks = 105;
    private const float ThrowSpeedStage1 = 28f;
    private const float ThrowSpeedStage2 = 36f;
    private const float ThrowSpeedStage3 = 44f;
    private const float ThrowCursorOffsetPx = 26f;

    private bool IsChargeThrowMode => Projectile.ai[0] > 0.5f;
    private int ComboStep => (int)Projectile.ai[2]; // 0 = 1-й разрез, 1 = 2-й встречный разрез, 2 = 3-й выпад со взрывом
    private bool IsSecondCrossHit => !IsChargeThrowMode && ComboStep == 1;
    private bool IsThirdThrustHit => !IsChargeThrowMode && ComboStep == 2;
    private bool IsSlashStroke => !IsChargeThrowMode && !IsThirdThrustHit;

    private float _aimAngle;
    private float _spearAngle;
    private float _thrustOffset;
    private int _age;
    private int _duration;

    private Vector2 _lockedCursorPos;
    private bool _cursorLightningSpawned;

    private int _chargeTicks;
    private int _currentStage = 1;
    private int _lastAnnouncedStage;
    private bool _orbitalSpearsSpawned;

    private readonly Vector2[] _trailPositions = new Vector2[12];
    private readonly float[] _trailAngles = new float[12];
    private int _trailCount;
    private int _hitstopTimer;
    private Vector2 _handWorldPos;
    private bool _peakFlareTriggered;
    private readonly List<Vector2[]> _shaftArcs = new(4);
    private readonly List<Vector2[]> _radialDischargeArcs = new(12);
    private readonly List<Vector2[]> _blackSpiralArcs = new(2);
    private readonly List<Vector2[]> _tetherArcs = new(6);
    private readonly List<Vector2[]> _unstableBackArcs = new(8);

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
    }

    public override bool? CanDamage() => IsChargeThrowMode ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (IsChargeThrowMode)
            return false;

        Vector2 dir = _spearAngle.ToRotationVector2();
        Vector2 start = Projectile.Center - dir * 65f;
        Vector2 end = Projectile.Center + dir * 115f;
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            IsSlashStroke ? 52f : 36f,
            ref contact
        );
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || player.noItems || player.CCed)
        {
            player.GetModPlayer<LonginusPlayer>().ClearChargeState();
            CleanupUnlaunchedOrbitalSpears(player);
            Projectile.Kill();
            return;
        }

        if (_hitstopTimer > 0)
        {
            _hitstopTimer--;
            player.heldProj = Projectile.whoAmI;
            player.itemTime = 2;
            player.itemAnimation = 2;
            return;
        }

        if (_age == 0)
        {
            Projectile.scale = MeleeWeaponProfile.For((int)Projectile.ai[1])?.Scale ?? 0.46f;
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();

            if (!IsChargeThrowMode)
            {
                _duration = IsSlashStroke ? SlashDurationTicks : ThrustDurationTicks;
                Projectile.timeLeft = _duration;
                if (player.whoAmI == Main.myPlayer)
                    _lockedCursorPos = Main.MouseWorld;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(
                        (IsSlashStroke ? SoundID.Item71 : SoundID.Item1) with { Pitch = IsThirdThrustHit ? 0.15f : -0.15f },
                        player.MountedCenter
                    );
                }
            }
            else
            {
                Projectile.timeLeft = 2;
            }
        }

        _age++;

        if (IsChargeThrowMode)
            UpdateChargeThrowMode(player);
        else
            UpdateLmbComboMode(player);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsChargeThrowMode || _hitstopTimer > 0)
            return;

        var heavy = MeleeWeaponProfile.For((int)Projectile.ai[1])?.HeavySwing;
        if (heavy == null || heavy.HitstopTicks <= 0)
            return;

        _hitstopTimer = heavy.HitstopTicks;

        if (!Main.dedServ && Projectile.owner == Main.myPlayer && heavy.HitstopShake > 0f)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                target.Center,
                _spearAngle.ToRotationVector2(),
                heavy.HitstopShake,
                14f,
                heavy.HitstopTicks + 4,
                900f
            ));
        }
    }

    public static Vector2 GetOffscreenSkyOrigin(float targetX, float horizontalSpread = 130f)
    {
        float zoomY = Math.Max(0.1f, Main.GameViewMatrix.Zoom.Y);
        float halfScreenHeight = (Main.screenHeight * 0.5f) / zoomY;
        float topOfScreenWorldY = Main.Camera.Center.Y - halfScreenHeight;

        return new Vector2(
            targetX + Main.rand.NextFloat(-horizontalSpread, horizontalSpread),
            topOfScreenWorldY - 200f
        );
    }

    public static Vector2 FindTileImpactPoint(Vector2 skyOrigin, Vector2 passThroughPoint, float maxExtraTravel = 1500f)
    {
        Vector2 dir = (passThroughPoint - skyOrigin).SafeNormalize(Vector2.UnitY);
        float distToTarget = Vector2.Distance(skyOrigin, passThroughPoint);

        float startDist = Math.Max(0f, distToTarget - 48f);
        float maxDist = distToTarget + maxExtraTravel;

        for (float d = startDist; d <= maxDist; d += 8f)
        {
            Vector2 samplePos = skyOrigin + dir * d;
            int tileX = (int)(samplePos.X / 16f);
            int tileY = (int)(samplePos.Y / 16f);

            if (!WorldGen.InWorld(tileX, tileY, 10))
                break;

            Tile tile = Main.tile[tileX, tileY];
            if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
            {
                for (float back = 0f; back < 8f; back += 2f)
                {
                    Vector2 finePos = samplePos - dir * back;
                    int fx = (int)(finePos.X / 16f);
                    int fy = (int)(finePos.Y / 16f);
                    if (!WorldGen.InWorld(fx, fy, 10))
                        break;

                    Tile fineTile = Main.tile[fx, fy];
                    if (!fineTile.HasUnactuatedTile || (!Main.tileSolid[fineTile.TileType] && !Main.tileSolidTop[fineTile.TileType]))
                        return finePos;
                }
                return samplePos;
            }
        }

        return skyOrigin + dir * maxDist;
    }

    private void UpdateLmbComboMode(Player player)
    {
        float progress = Math.Clamp(_age / (float)_duration, 0f, 1f);

        if (!_cursorLightningSpawned && _age >= DelayedLightningTicks)
        {
            _cursorLightningSpawned = true;
            SpawnDelayedCursorLightning(player);
        }

        float thrustCurve = MathF.Sin(MathF.Pow(progress, 0.65f) * MathHelper.Pi);

        if (IsThirdThrustHit)
        {
            // 3-й удар комбо: прямой сверхзвуковой пронзающий выпад вперёд
            _spearAngle = _aimAngle;
            _thrustOffset = 40f + thrustCurve * (ThrustReachPx * 0.92f);

            if (_age == 1 && Projectile.owner == Main.myPlayer)
                player.velocity += _aimAngle.ToRotationVector2() * 6.5f;
        }
        else
        {
            // 1-й удар режет сверху вниз, 2-й — снизу вверх навстречу, образуя крест
            float ease = MathHelper.SmoothStep(0f, 1f, progress);
            float halfArc = SlashArcRadians * (IsSecondCrossHit ? 0.58f : 0.52f);
            float startSweep = IsSecondCrossHit ? halfArc : -halfArc;
            float endSweep = IsSecondCrossHit ? -halfArc : halfArc;
            float diagonalTilt = (IsSecondCrossHit ? -0.14f : 0.14f) * player.direction;

            float sweep = MathHelper.Lerp(startSweep, endSweep, ease) * player.direction;
            _spearAngle = _aimAngle + diagonalTilt + sweep;
            _thrustOffset = 32f + thrustCurve * (ThrustReachPx * (IsSecondCrossHit ? 0.74f : 0.68f));
        }

        player.heldProj = Projectile.whoAmI;
        player.itemTime = 2;
        player.itemAnimation = 2;
        player.direction = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

        Vector2 shoulderCenter = player.RotatedRelativePoint(player.MountedCenter);
        float armAngle = (_spearAngle + _aimAngle) * 0.5f;
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armAngle - MathHelper.PiOver2);

        _handWorldPos = shoulderCenter + armAngle.ToRotationVector2() * 14f;

        Projectile.rotation = _spearAngle;
        Projectile.Center = shoulderCenter + _spearAngle.ToRotationVector2() * _thrustOffset;

        // История позиций для фантомного шлейфа
        for (int i = _trailPositions.Length - 1; i > 0; i--)
        {
            _trailPositions[i] = _trailPositions[i - 1];
            _trailAngles[i] = _trailAngles[i - 1];
        }
        _trailPositions[0] = Projectile.Center;
        _trailAngles[0] = _spearAngle;
        if (_trailCount < _trailPositions.Length)
            _trailCount++;

        // Звуковой и искровой всплеск в пиковой точке удара
        if (!_peakFlareTriggered && progress >= 0.42f)
        {
            _peakFlareTriggered = true;

            Vector2 spearDir = _spearAngle.ToRotationVector2();
            Vector2 tipPos = Projectile.Center + spearDir * 115f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(
                    SoundID.Item122 with { Pitch = IsThirdThrustHit ? 0.55f : (IsSecondCrossHit ? 0.48f : 0.30f), Volume = 0.55f },
                    Projectile.Center
                );

                int needleCount = IsThirdThrustHit ? 22 : (IsSecondCrossHit ? 16 : 12);
                int starCount = IsThirdThrustHit ? 8 : (IsSecondCrossHit ? 6 : 4);

                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, tipPos, count: needleCount, minSpeed: 4.5f, maxSpeed: 10.5f);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, tipPos, count: starCount, minSpeed: 2.0f, maxSpeed: 6.0f);
            }

            // На 3-м ударе спавним на кончике копья взрыв 1-й фазы ПКМ
            if (IsThirdThrustHit && Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    tipPos,
                    Vector2.Zero,
                    ModContent.ProjectileType<LonginusCataclysmExplosion>(),
                    Projectile.damage,
                    Projectile.knockBack,
                    Projectile.owner,
                    ai0: 1f
                );
            }
        }

        if (!Main.dedServ)
        {
            RebuildTetherLightningArcs(_handWorldPos);

            Vector2 dir = _spearAngle.ToRotationVector2();
            for (int i = 0; i < 2; i++)
            {
                Vector2 sparkPos = Projectile.Center + dir * Main.rand.NextFloat(-60f, 115f) + Main.rand.NextVector2Circular(10f, 10f);
                Vector2 sparkVel = -dir * Main.rand.NextFloat(2.5f, 6.5f) + Main.rand.NextVector2Circular(1.5f, 1.5f);
                ParticleSystem.Spawn(ParticlePresets.CrimsonNeedle, sparkPos, sparkVel, scaleMult: Main.rand.NextFloat(0.75f, 1.15f), lifetimeOverride: 16);
            }

            Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.16f, 0.25f));
        }
    }

    private void RebuildTetherLightningArcs(Vector2 handWorldPos)
    {
        _tetherArcs.Clear();
        _blackSpiralArcs.Clear();
        _unstableBackArcs.Clear();

        Vector2 spearDir = _spearAngle.ToRotationVector2();
        Vector2 spearPerp = new(-spearDir.Y, spearDir.X);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Основные багровые нити от ладони к древку
        float[] anchorOffsets = { -48f, -5f, 38f };
        for (int a = 0; a < anchorOffsets.Length; a++)
        {
            Vector2 targetPt = Projectile.Center + spearDir * anchorOffsets[a];
            Vector2 span = targetPt - handWorldPos;
            float dist = span.Length();
            if (dist < 10f)
                continue;

            Vector2 dir = span / dist;
            Vector2 perp = new(-dir.Y, dir.X);

            const int nodes = 15;
            Vector2[] pts = new Vector2[nodes];
            pts[0] = handWorldPos;
            pts[nodes - 1] = targetPt;

            float jitterAmp = Math.Clamp(dist / 240f, 0.45f, 1.35f) * (a == 1 ? 14f : 10f);
            float prevOffset = 0f;

            for (int n = 1; n < nodes - 1; n++)
            {
                float t = n / (float)(nodes - 1);
                float envelope = MathF.Sin(t * MathHelper.Pi);
                float raw = Main.rand.NextFloat(-jitterAmp, jitterAmp) * envelope;
                prevOffset = MathHelper.Lerp(prevOffset, raw, 0.78f);
                pts[n] = Vector2.Lerp(handWorldPos, targetPt, t) + perp * prevOffset;
            }

            _tetherArcs.Add(pts);
        }

        // 2. Электрическая спираль, обвивающая само древко копья
        const int wrapNodes = 11;
        Vector2[] wrapPts = new Vector2[wrapNodes];
        float wrapPhase = time * 32f;
        for (int n = 0; n < wrapNodes; n++)
        {
            float t = n / (float)(wrapNodes - 1);
            float along = MathHelper.Lerp(-75f, 95f, t);
            float wave = MathF.Sin(t * MathHelper.TwoPi * 2.2f + wrapPhase) * 11f * MathF.Sin(t * MathHelper.Pi);
            wrapPts[n] = Projectile.Center + spearDir * along + spearPerp * wave;
        }
        _tetherArcs.Add(wrapPts);

        // 3. Чёрная спиральная молния, обвивающая основной пучок от ладони до копья
        Vector2 mainEnd = Projectile.Center - spearDir * 18f;
        Vector2 mainSpan = mainEnd - handWorldPos;
        float mainDist = mainSpan.Length();
        if (mainDist > 24f)
        {
            Vector2 mainDir = mainSpan / mainDist;
            Vector2 mainPerp = new(-mainDir.Y, mainDir.X);

            const int spiralNodes = 26;
            Vector2[] spiralPts = new Vector2[spiralNodes];
            float turns = Math.Clamp(mainDist / 68f, 2.2f, 5.2f);
            float spiralPhase = -time * 28f;

            for (int n = 0; n < spiralNodes; n++)
            {
                float t = n / (float)(spiralNodes - 1);
                float envelope = MathF.Sin(t * MathHelper.Pi);
                float angle = t * MathHelper.TwoPi * turns + spiralPhase;
                float jag = Main.rand.NextFloat(-3.5f, 3.5f) * envelope;
                float radius = (18f * envelope + jag) * MathF.Sin(angle);

                spiralPts[n] = Vector2.Lerp(handWorldPos, mainEnd, t) + mainPerp * radius;
            }

            _blackSpiralArcs.Add(spiralPts);
        }

        // 4. Нестабильные срывающиеся молнии, улетающие и искрящиеся за спину персонажа
        Vector2 backDir = -_aimAngle.ToRotationVector2();
        Vector2 backPerp = new(-backDir.Y, backDir.X);
        const int backTendrils = 6;

        for (int b = 0; b < backTendrils; b++)
        {
            float spread = MathHelper.Lerp(-1.15f, 1.15f, b / (float)(backTendrils - 1))
                + Main.rand.NextFloat(-0.18f, 0.18f);
            Vector2 tendrilDir = backDir.RotatedBy(spread);
            Vector2 tendrilPerp = new(-tendrilDir.Y, tendrilDir.X);
            float length = Main.rand.NextFloat(75f, 155f);

            const int nodes = 8;
            Vector2[] pts = new Vector2[nodes];
            pts[0] = handWorldPos + Main.rand.NextVector2Circular(4f, 4f);

            float curlSign = spread >= 0f ? 1f : -1f;
            for (int n = 1; n < nodes; n++)
            {
                float t = n / (float)(nodes - 1);
                float arch = MathF.Pow(t, 1.5f) * 26f * curlSign;
                float jitter = Main.rand.NextFloat(-11f, 11f) * t;
                pts[n] = pts[0] + tendrilDir * (length * t) + tendrilPerp * (arch + jitter) + backPerp * (arch * 0.35f);
            }

            _unstableBackArcs.Add(pts);

            if (Main.rand.NextBool(2))
            {
                Vector2 tip = pts[nodes - 1];
                Vector2 sparkVel = tendrilDir * Main.rand.NextFloat(3.0f, 7.5f) + Main.rand.NextVector2Circular(2f, 2f);
                ParticleSystem.Spawn(ParticlePresets.CrimsonNeedle, tip, sparkVel, scaleMult: Main.rand.NextFloat(0.7f, 1.05f), lifetimeOverride: 15);
            }
        }
    }

    private void SpawnDelayedCursorLightning(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        Vector2 skyOrigin = GetOffscreenSkyOrigin(_lockedCursorPos.X, 120f);
        Vector2 tileImpact = FindTileImpactPoint(skyOrigin, _lockedCursorPos);

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            skyOrigin,
            (tileImpact - skyOrigin).SafeNormalize(Vector2.UnitY),
            ModContent.ProjectileType<CrimsonDarkLightning>(),
            (int)(Projectile.damage * LmbLightningDamageMult),
            Projectile.knockBack * 0.5f,
            player.whoAmI,
            ai0: tileImpact.X,
            ai1: tileImpact.Y,
            ai2: 1.05f
        );
    }

    private void UpdateChargeThrowMode(Player player)
    {
        bool stillHolding = player.whoAmI == Main.myPlayer
            ? Main.mouseRight
            : player.channel;

        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 toMouse = Main.MouseWorld - player.MountedCenter;
            if (toMouse.LengthSquared() > 4f)
                _aimAngle = MathHelper.WrapAngle(_aimAngle.AngleLerp(toMouse.ToRotation(), 0.25f));
        }

        if (stillHolding)
        {
            Projectile.timeLeft = 2;
            player.heldProj = Projectile.whoAmI;
            player.itemTime = 2;
            player.itemAnimation = 2;

            _chargeTicks++;
            _currentStage = _chargeTicks >= Stage3ThresholdTicks ? 3
                : (_chargeTicks >= Stage2ThresholdTicks ? 2 : 1);

            // Передаём текущую фазу в LonginusPlayer (замедление, резист, урон от 3-й фазы и срыв при получении урона)
            player.GetModPlayer<LonginusPlayer>().UpdateChargingState(_currentStage, Projectile.damage);

            // Если перегрузка 3-й фазы убила/разорвала игрока в UpdateChargingState — выходим
            if (!Projectile.active)
                return;

            player.direction = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

            float windupPull = Math.Clamp(_chargeTicks / (float)Stage3ThresholdTicks, 0f, 1f);
            float cockedAngle = _aimAngle - player.direction * MathHelper.Lerp(0.45f, 0.78f, windupPull);
            _spearAngle = _aimAngle;
            Vector2 handCenter = player.RotatedRelativePoint(player.MountedCenter);
            _thrustOffset = -MathHelper.Lerp(10f, 26f, windupPull);

            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, cockedAngle - MathHelper.PiOver2);
            Projectile.rotation = _spearAngle;
            Projectile.Center = handCenter + _spearAngle.ToRotationVector2() * _thrustOffset;

            HandleChargeStageEffects(player);
        }
        else
        {
            ReleaseThrownSpear(player);
            Projectile.Kill();
        }
    }

    private void HandleChargeStageEffects(Player player)
    {
        if (_currentStage != _lastAnnouncedStage)
        {
            _lastAnnouncedStage = _currentStage;
            if (_currentStage >= 2)
                _stageFlashTicks = 22;

            if (!Main.dedServ)
            {
                if (_currentStage == 1)
                {
                    SoundEngine.PlaySound(SoundID.Item45 with { Pitch = -0.2f, Volume = 0.75f }, Projectile.Center);
                }
                else if (_currentStage == 2)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.1f, Volume = 0.9f }, Projectile.Center);
                    if (player.whoAmI == Main.myPlayer)
                    {
                        Vector2 skyStart = GetOffscreenSkyOrigin(Projectile.Center.X, 95f);
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            skyStart,
                            (Projectile.Center - skyStart).SafeNormalize(Vector2.UnitY),
                            ModContent.ProjectileType<CrimsonDarkLightning>(),
                            0,
                            0f,
                            player.whoAmI,
                            ai0: Projectile.Center.X,
                            ai1: Projectile.Center.Y,
                            ai2: 1.3f
                        );
                    }
                }
                else if (_currentStage == 3)
                {
                    SoundEngine.PlaySound(Stage3AwakenSound, Projectile.Center);
                    ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: 1.05f, radius: 1.05f, decay: 0.055f);
                    if (player.whoAmI == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            player.Center, Vector2.UnitY, 9f, 9f, 18, 750f
                        ));
                    }
                }
            }
        }

        if (_stageFlashTicks > 0)
            _stageFlashTicks--;

        if (_currentStage == 3)
        {
            ScreenPostProcessSystem.RequestDesaturate(1.0f, rise: 0.16f, fall: 0.05f);
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 1.0f,
                powerScale: 0.15f,
                maxRadius: 0.34f,
                chroma: 0f,
                rise: 0.25f,
                fall: 0.14f
            );

            if (!_orbitalSpearsSpawned && player.whoAmI == Main.myPlayer)
            {
                _orbitalSpearsSpawned = true;
                int orbitalType = ModContent.ProjectileType<LonginusPhantomSpear>();
                for (int i = 0; i < LonginusPhantomSpear.TotalOrbitalSpears; i++)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        player.MountedCenter,
                        Vector2.Zero,
                        orbitalType,
                        (int)(Projectile.damage * 1.4f),
                        Projectile.knockBack,
                        player.whoAmI,
                        ai0: i,
                        ai1: 0f
                    );
                }
            }
        }

        if (Main.dedServ)
            return;

        Vector2 spearDir = _spearAngle.ToRotationVector2();

        int flameParticles = _currentStage == 3 ? 6 : (_chargeTicks % 2 == 0 ? 1 : 0);
        for (int i = 0; i < flameParticles; i++)
        {
            float along = Main.rand.NextFloat(-125f, 135f);
            Vector2 pos = Projectile.Center + spearDir * along + Main.rand.NextVector2Circular(12f, 12f);
            Vector2 vel = spearDir * Main.rand.NextFloat(-2.5f, 3.5f)
                + new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-4.2f, -1.4f));

            if (_currentStage == 3 && i % 2 == 0)
                ParticleSystem.Spawn(ParticlePresets.AbyssAsh, pos, vel, scaleMult: Main.rand.NextFloat(1.0f, 1.45f));
            else
                ParticleSystem.Spawn(ParticlePresets.CrimsonNeedle, pos, vel, scaleMult: _currentStage == 3 ? 1.15f : 0.85f);
        }

        if (_currentStage >= 2 && _chargeTicks % 2 == 0)
            RebuildShaftLightningArcs();

        if (_currentStage == 3)
        {
            if (_chargeTicks % 2 == 0)
                RebuildRadialDischargeArcs();

            for (int i = 0; i < 4; i++)
            {
                Vector2 leakVel = Main.rand.NextVector2CircularEdge(8.5f, 8.5f);
                Vector2 leakPos = Projectile.Center + spearDir * Main.rand.NextFloat(-90f, 110f) + Main.rand.NextVector2Circular(18f, 18f);

                if (i == 0)
                    ParticleSystem.Spawn(ParticlePresets.CrimsonStar, leakPos, leakVel * 0.55f, scaleMult: Main.rand.NextFloat(0.9f, 1.3f));
                else
                    ParticleSystem.Spawn(ParticlePresets.CrimsonNeedle, leakPos, leakVel, scaleMult: Main.rand.NextFloat(0.9f, 1.3f));
            }

            if (_chargeTicks % 6 == 0 && player.whoAmI == Main.myPlayer)
            {
                float burstAngle = Main.rand.NextFloat(MathHelper.TwoPi);
                float burstLen = Main.rand.NextFloat(130f, 260f);
                Vector2 burstOrigin = Projectile.Center + spearDir * Main.rand.NextFloat(-75f, 95f);
                Vector2 burstEnd = burstOrigin + burstAngle.ToRotationVector2() * burstLen;

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    burstOrigin,
                    burstAngle.ToRotationVector2(),
                    ModContent.ProjectileType<CrimsonDarkLightning>(),
                    (int)(Projectile.damage * 0.55f),
                    1.0f,
                    player.whoAmI,
                    ai0: burstEnd.X,
                    ai1: burstEnd.Y,
                    ai2: 0.55f
                );
            }

            if (_chargeTicks % 4 == 0 && player.whoAmI == Main.myPlayer)
            {
                float zoomX = Math.Max(0.1f, Main.GameViewMatrix.Zoom.X);
                float halfScreenW = (Main.screenWidth * 0.5f) / zoomX;
                float randomX = Main.Camera.Center.X + Main.rand.NextFloat(-halfScreenW, halfScreenW);
                Vector2 passPoint = new(randomX, player.Center.Y + Main.rand.NextFloat(-120f, 180f));

                Vector2 skyFrom = GetOffscreenSkyOrigin(randomX, 170f);
                Vector2 groundImpact = FindTileImpactPoint(skyFrom, passPoint);

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    skyFrom,
                    (groundImpact - skyFrom).SafeNormalize(Vector2.UnitY),
                    ModContent.ProjectileType<CrimsonDarkLightning>(),
                    (int)(Projectile.damage * 0.75f),
                    1.5f,
                    player.whoAmI,
                    ai0: groundImpact.X,
                    ai1: groundImpact.Y,
                    ai2: 1.25f
                );
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.4f, 0.14f, 0.24f) * (0.6f + 0.45f * _currentStage));
    }

    private void RebuildShaftLightningArcs()
    {
        _shaftArcs.Clear();
        int arcCount = _currentStage == 3 ? 4 : 2;
        Vector2 dir = _spearAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        for (int a = 0; a < arcCount; a++)
        {
            const int nodes = 7;
            Vector2[] pts = new Vector2[nodes];
            for (int n = 0; n < nodes; n++)
            {
                float t = MathHelper.Lerp(-115f, 125f, n / (float)(nodes - 1));
                float jitter = (n == 0 || n == nodes - 1)
                    ? 0f
                    : Main.rand.NextFloat(-16f, 16f) * (_currentStage == 3 ? 1.55f : 1.0f);
                pts[n] = Projectile.Center + dir * t + perp * jitter;
            }
            _shaftArcs.Add(pts);
        }
    }

    private void RebuildRadialDischargeArcs()
    {
        _radialDischargeArcs.Clear();
        Vector2 spearDir = _spearAngle.ToRotationVector2();
        const int boltCount = 9;

        for (int b = 0; b < boltCount; b++)
        {
            Vector2 start = Projectile.Center + spearDir * Main.rand.NextFloat(-95f, 115f);
            float outAngle = (MathHelper.TwoPi * b / boltCount) + Main.rand.NextFloat(-0.35f, 0.35f);
            Vector2 outDir = outAngle.ToRotationVector2();
            Vector2 outPerp = new(-outDir.Y, outDir.X);
            float reach = Main.rand.NextFloat(55f, 155f);

            const int nodes = 5;
            Vector2[] pts = new Vector2[nodes];
            pts[0] = start;
            for (int n = 1; n < nodes; n++)
            {
                float t = n / (float)(nodes - 1);
                float jag = Main.rand.NextFloat(-18f, 18f) * t;
                pts[n] = start + outDir * (reach * t) + outPerp * jag;
            }
            _radialDischargeArcs.Add(pts);
        }
    }

    private void ReleaseThrownSpear(Player player)
    {
        // Запускаем 7-секундный КД на бросок и очищаем состояние зарядки
        player.GetModPlayer<LonginusPlayer>().StartThrowCooldown();

        if (player.whoAmI != Main.myPlayer)
            return;

        Vector2 targetWithOffset = Main.MouseWorld + Main.rand.NextVector2Circular(ThrowCursorOffsetPx, ThrowCursorOffsetPx);
        Vector2 launchDir = (targetWithOffset - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        float speed = _currentStage switch
        {
            3 => ThrowSpeedStage3,
            2 => ThrowSpeedStage2,
            _ => ThrowSpeedStage1
        };

        int orbitalType = ModContent.ProjectileType<LonginusPhantomSpear>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.type == orbitalType && p.ModProjectile is LonginusPhantomSpear orbital)
            {
                orbital.LaunchAt(targetWithOffset, speed * Main.rand.NextFloat(0.92f, 1.08f));
            }
        }

        player.velocity -= launchDir * (_currentStage * 2.5f);
        if (_currentStage >= 2 && !Main.dedServ)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                player.Center, launchDir, _currentStage == 3 ? 11f : 5f, 8f, 14, 750f
            ));
        }

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            player.MountedCenter + launchDir * 24f,
            launchDir * speed,
            ModContent.ProjectileType<LonginusThrownSpear>(),
            Projectile.damage,
            Projectile.knockBack * (1f + 0.5f * _currentStage),
            player.whoAmI,
            ai0: _currentStage,
            ai1: Projectile.scale
        );
    }

    private static void CleanupUnlaunchedOrbitalSpears(Player player)
    {
        int orbitalType = ModContent.ProjectileType<LonginusPhantomSpear>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.type == orbitalType && p.ai[1] < 0.5f)
                p.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Projectile[Type].Value;
        var profile = MeleeWeaponProfile.For((int)Projectile.ai[1]);

        Vector2 rawOrigin = profile?.Grip ?? (tex.Size() * 0.5f);
        float tipAngle = profile?.TipAngle ?? -MathHelper.PiOver4;
        bool faceLeft = MathF.Cos(_spearAngle) < 0f;
        SpriteEffects effects = faceLeft ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 origin = faceLeft
            ? new Vector2(rawOrigin.X, tex.Height - rawOrigin.Y)
            : rawOrigin;
        float drawRot = faceLeft
            ? _spearAngle + tipAngle
            : _spearAngle - tipAngle;

        float time = Main.GlobalTimeWrappedHourly;

        Color abyssDark = new(30, 3, 8);
        Color bloodCrimson = new(210, 16, 38);
        Color hotCore = new(255, 165, 175);

        Vector2 shake = (IsChargeThrowMode && _currentStage >= 2)
            ? Main.rand.NextVector2Circular(_currentStage == 3 ? 3.8f : 1.4f, _currentStage == 3 ? 3.8f : 1.4f)
            : Vector2.Zero;

        Vector2 drawPos = Projectile.Center - Main.screenPosition + shake;
        Vector2 scale2D = IsSlashStroke
            ? new Vector2(Projectile.scale * 1.15f, Projectile.scale * 0.68f)
            : new Vector2(Projectile.scale, Projectile.scale);

        if (IsChargeThrowMode && _currentStage >= 2)
        {
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;

            float pulse1 = (time * 2.4f) % 1f;
            float pulse2 = (time * 2.4f + 0.5f) % 1f;
            Texture2D demonicSeal = EffectDrawing.DemonicRuneRing;
            Vector2 sealOrigin = demonicSeal.Size() * 0.5f;

            float transitionBurst = _stageFlashTicks > 0 ? (_stageFlashTicks / 22f) : 0f;
            float baseSealDiam = _currentStage == 3 ? 255f : 168f;
            float sealDiam = baseSealDiam + transitionBurst * 115f;
            float sealRot = time * (_currentStage == 3 ? 1.55f : 0.85f);

            Main.EntitySpriteDraw(
                demonicSeal, drawPos, null,
                EffectDrawing.Surface(abyssDark, 0.85f),
                sealRot, sealOrigin, (sealDiam * 1.04f) / demonicSeal.Width,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                demonicSeal, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, (_currentStage == 3 ? 0.92f : 0.68f) + transitionBurst * 0.25f),
                sealRot, sealOrigin, sealDiam / demonicSeal.Width,
                SpriteEffects.None, 0f
            );

            if (_currentStage == 3)
            {
                float innerDiam = 152f - transitionBurst * 35f;
                Main.EntitySpriteDraw(
                    demonicSeal, drawPos, null,
                    EffectDrawing.Emission(hotCore, 0.72f + transitionBurst * 0.28f),
                    -sealRot * 1.45f, sealOrigin, innerDiam / demonicSeal.Width,
                    SpriteEffects.None, 0f
                );
            }

            Main.EntitySpriteDraw(
                bloom, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, 0.55f),
                0f, bloom.Size() * 0.5f, 260f / bloom.Width,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                ring, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, (1f - pulse1) * 0.85f),
                time * 4f, ring.Size() * 0.5f, MathHelper.Lerp(60f, 270f, pulse1) / ring.Width,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                ring, drawPos, null,
                EffectDrawing.Emission(hotCore, (1f - pulse2) * 0.65f),
                -time * 3f, ring.Size() * 0.5f, MathHelper.Lerp(50f, 230f, pulse2) / ring.Width,
                SpriteEffects.None, 0f
            );
        }

        if (IsChargeThrowMode && _currentStage >= 2)
        {
            float pulse = 1f + MathF.Sin(time * 26f) * 0.07f;
            float silhouetteScale = (_currentStage == 3 ? 1.38f : 1.16f) * pulse;

            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Surface(abyssDark, _currentStage == 3 ? 0.92f : 0.65f),
                drawRot, origin, scale2D * (silhouetteScale * 1.07f), effects, 0f
            );

            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, _currentStage == 3 ? 1.0f : 0.72f),
                drawRot, origin, scale2D * silhouetteScale, effects, 0f
            );
        }

        // Фантомный шлейф и воздушный конус для дистанционных ЛКМ-атак
        if (!IsChargeThrowMode)
        {
            float progress = Math.Clamp(_age / (float)_duration, 0f, 1f);
            float thrustPulse = MathF.Sin(progress * MathHelper.Pi);
            Player owner = Main.player[Projectile.owner];
            Vector2 shoulderCenter = owner.RotatedRelativePoint(owner.MountedCenter);

            if (IsThirdThrustHit)
            {
                // 3-й удар: направленный пронзающий конус/вспышка вдоль оси выпада
                Vector2 tipScreen = Projectile.Center + _spearAngle.ToRotationVector2() * 115f - Main.screenPosition;
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: tipScreen,
                    forwardRotation: _spearAngle + MathHelper.PiOver2,
                    progress: progress,
                    maxLengthPx: 320f,
                    maxThicknessPx: 30f,
                    darkColor: abyssDark,
                    glowColor: bloodCrimson,
                    coreColor: hotCore,
                    opacity: 0.96f,
                    crossRatio: 0.35f
                );
            }
            else
            {
                int swingDir = (IsSecondCrossHit ? -1 : 1) * owner.direction;

                var baseTrail = profile?.SwingTrail ?? new EffectDrawing.SwingTrailProfile(
                    OuterColor: new Color(32, 3, 8),
                    MidColor: new Color(210, 18, 42),
                    CoreColor: new Color(255, 195, 205),
                    InnerRadiusRatio: 0.42f,
                    OuterRadiusRatio: 1.06f,
                    ArcLengthRadians: 2.35f,
                    Opacity: 1.0f
                );

                var slashTrail = IsSecondCrossHit
                    ? baseTrail with
                    {
                        CoreColor = Color.Lerp(baseTrail.CoreColor, Color.White, 0.45f),
                        ArcLengthRadians = baseTrail.ArcLengthRadians * 1.08f,
                        OuterRadiusRatio = baseTrail.OuterRadiusRatio + 0.03f
                    }
                    : baseTrail;

                EffectDrawing.DrawSwingTrail(
                    pivotWorldPos: shoulderCenter,
                    currentAngle: _spearAngle,
                    swingDirection: swingDir,
                    bladeLength: _thrustOffset + 115f,
                    perspectiveTilt: 0.24f,
                    profile: slashTrail,
                    fadeMultiplier: thrustPulse
                );

                if (progress >= 0.25f)
                {
                    float slashT = Math.Clamp((progress - 0.25f) / 0.75f, 0f, 1f);
                    float crossAngle = _aimAngle + (IsSecondCrossHit ? -0.78f : 0.78f) * owner.direction;
                    Vector2 strikeZone = shoulderCenter + _aimAngle.ToRotationVector2() * (_thrustOffset + 75f) - Main.screenPosition;

                    EffectDrawing.DrawSharpCrossFlare(
                        screenPos: strikeZone,
                        forwardRotation: crossAngle + MathHelper.PiOver2,
                        progress: slashT,
                        maxLengthPx: IsSecondCrossHit ? 270f : 230f,
                        maxThicknessPx: IsSecondCrossHit ? 26f : 20f,
                        darkColor: abyssDark,
                        glowColor: bloodCrimson,
                        coreColor: hotCore,
                        opacity: 0.92f,
                        crossRatio: IsSecondCrossHit ? 0.85f : 0.0f
                    );
                }
            }

            // Фантомные копии копья из HeavySwing
            var heavy = profile?.HeavySwing;
            int maxGhosts = Math.Min(_trailCount - 1, heavy?.AfterimageCount ?? 5);
            Color ghostColor = heavy?.AfterimageColor ?? bloodCrimson;
            float ghostOpacity = heavy?.AfterimageOpacity ?? 0.34f;

            for (int i = maxGhosts; i >= 1; i--)
            {
                float trailT = 1f - (i / (float)(maxGhosts + 1));
                Vector2 ghostPos = _trailPositions[i] - Main.screenPosition;
                bool ghostLeft = MathF.Cos(_trailAngles[i]) < 0f;
                SpriteEffects ghostFx = ghostLeft ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Vector2 ghostOrigin = ghostLeft ? new Vector2(rawOrigin.X, tex.Height - rawOrigin.Y) : rawOrigin;
                float ghostRot = ghostLeft ? _trailAngles[i] + tipAngle : _trailAngles[i] - tipAngle;

                Main.EntitySpriteDraw(
                    tex, ghostPos, null,
                    EffectDrawing.Emission(ghostColor, ghostOpacity * trailT * thrustPulse),
                    ghostRot, ghostOrigin, scale2D * (0.94f + 0.06f * trailT), ghostFx, 0f
                );
            }
        }

        if (IsChargeThrowMode || IsSlashStroke)
        {
            float flameAlpha = IsChargeThrowMode ? (0.5f + 0.18f * _currentStage) : 0.5f;
            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, flameAlpha),
                drawRot, origin, scale2D * 1.06f, effects, 0f
            );
        }

        Main.EntitySpriteDraw(
            tex, drawPos, null,
            lightColor,
            drawRot, origin, scale2D, effects, 0f
        );

        if (IsChargeThrowMode && _currentStage == 3)
        {
            float fireFlicker = 0.75f + 0.25f * MathF.Sin(time * 34f);
            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Emission(bloodCrimson, 0.95f * fireFlicker),
                drawRot, origin, scale2D * 1.03f, effects, 0f
            );
            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Emission(hotCore, 0.75f * fireFlicker),
                drawRot, origin, scale2D * 0.97f, effects, 0f
            );
        }

        Texture2D beam = EffectDrawing.SoftSharpDiamond;
        Vector2 beamOrigin = beam.Size() * 0.5f;

        if (!IsChargeThrowMode && _tetherArcs.Count > 0)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 handScreen = _handWorldPos - Main.screenPosition;
            float handPulse = 0.88f + 0.14f * MathF.Sin(time * 28f);
            float starRot = time * 4.5f;

            Vector2 crimsonStarScale = new((92f * handPulse) / star.Width, (24f * handPulse) / star.Height);
            Vector2 coreStarScale = new((76f * handPulse) / star.Width, (13f * handPulse) / star.Height);

            Main.EntitySpriteDraw(
                bloom, handScreen, null,
                EffectDrawing.Emission(bloodCrimson, 0.82f),
                0f, bloom.Size() * 0.5f, (84f * handPulse) / bloom.Width,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                star, handScreen, null,
                EffectDrawing.Emission(bloodCrimson, 0.95f),
                starRot, star.Size() * 0.5f, crimsonStarScale,
                SpriteEffects.None, 0f
            );
            Main.EntitySpriteDraw(
                star, handScreen, null,
                EffectDrawing.Emission(bloodCrimson, 0.95f),
                starRot + MathHelper.PiOver2, star.Size() * 0.5f, crimsonStarScale,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                star, handScreen, null,
                EffectDrawing.Emission(hotCore, 1.0f),
                starRot, star.Size() * 0.5f, coreStarScale,
                SpriteEffects.None, 0f
            );
            Main.EntitySpriteDraw(
                star, handScreen, null,
                EffectDrawing.Emission(hotCore, 1.0f),
                starRot + MathHelper.PiOver2, star.Size() * 0.5f, coreStarScale,
                SpriteEffects.None, 0f
            );

            DrawArcList(beam, beamOrigin, _unstableBackArcs, 5.2f, abyssDark, bloodCrimson, hotCore);
            DrawArcList(beam, beamOrigin, _tetherArcs, IsSlashStroke ? 8.5f : 6.8f, abyssDark, bloodCrimson, hotCore);
            DrawBlackArcList(beam, beamOrigin, _blackSpiralArcs, IsSlashStroke ? 9.5f : 8.0f, new Color(6, 0, 2), bloodCrimson);
        }

        if (IsChargeThrowMode && _currentStage >= 2)
        {
            DrawArcList(beam, beamOrigin, _shaftArcs, _currentStage == 3 ? 12f : 7f, abyssDark, bloodCrimson, hotCore);

            if (_currentStage == 3)
                DrawArcList(beam, beamOrigin, _radialDischargeArcs, 8.5f, abyssDark, bloodCrimson, hotCore);
        }

        return false;
    }

    private static void DrawArcList(
        Texture2D beam,
        Vector2 beamOrigin,
        List<Vector2[]> arcs,
        float baseThickness,
        Color darkColor,
        Color mainColor,
        Color coreColor)
    {
        for (int a = 0; a < arcs.Count; a++)
        {
            Vector2[] pts = arcs[a];
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p1 = pts[i] - Main.screenPosition;
                Vector2 p2 = pts[i + 1] - Main.screenPosition;
                Vector2 diff = p2 - p1;
                float len = diff.Length();
                if (len < 1f) continue;

                float segRot = diff.ToRotation();
                Vector2 mid = (p1 + p2) * 0.5f;
                float taper = 1f - (i / (float)pts.Length) * 0.45f;
                float thick = baseThickness * taper;

                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Surface(darkColor, 0.88f),
                    segRot, beamOrigin, new Vector2(len * 1.25f / beam.Width, (thick * 1.45f) / beam.Height),
                    SpriteEffects.None, 0f
                );
                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Emission(mainColor, 0.95f),
                    segRot, beamOrigin, new Vector2(len * 1.2f / beam.Width, thick / beam.Height),
                    SpriteEffects.None, 0f
                );
                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Emission(coreColor, 0.95f),
                    segRot, beamOrigin, new Vector2(len * 1.1f / beam.Width, (thick * 0.36f) / beam.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
    }

    private static void DrawBlackArcList(
        Texture2D beam,
        Vector2 beamOrigin,
        List<Vector2[]> arcs,
        float baseThickness,
        Color pitchBlack,
        Color rimCrimson)
    {
        for (int a = 0; a < arcs.Count; a++)
        {
            Vector2[] pts = arcs[a];
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p1 = pts[i] - Main.screenPosition;
                Vector2 p2 = pts[i + 1] - Main.screenPosition;
                Vector2 diff = p2 - p1;
                float len = diff.Length();
                if (len < 1f) continue;

                float segRot = diff.ToRotation();
                Vector2 mid = (p1 + p2) * 0.5f;
                float edgeFade = MathF.Sin((i + 0.5f) / (pts.Length - 1) * MathHelper.Pi);
                float thick = baseThickness * (0.45f + 0.55f * edgeFade);

                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Emission(rimCrimson, 0.92f),
                    segRot, beamOrigin, new Vector2(len * 1.25f / beam.Width, (thick * 1.55f) / beam.Height),
                    SpriteEffects.None, 0f
                );

                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Surface(pitchBlack, 0.98f),
                    segRot, beamOrigin, new Vector2(len * 1.2f / beam.Width, thick / beam.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
    }
}
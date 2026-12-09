#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Effects;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BlasphemousCyclone : ModProjectile
{
    public override string Texture => BlasphemousBlade.AssetPath;

    private struct CycloneNeedle
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Rotation;
        public float Length;
        public float Thickness;
        public bool IsBrightCrimson;
        public int Age;
        public int MaxAge;
    }

    private struct BloodDroplet
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Size;
        public float Stretch;
        public int Age;
        public int MaxAge;
    }

    private struct CycloneOrbitGore
    {
        public int GoreType;
        public float Angle;
        public float HeightFrac;
        public float RadiusRatio;
        public float AngularSpeed;
        public float RiseSpeed;
        public float Rotation;
        public float SpinSpeed;
        public float BaseScale;
        public int Age;
        public int MaxAge;
    }

    private struct CycloneFlare
    {
        public float Angle;
        public float HeightFrac;
        public float RadiusRatio;
        public float Rotation;
        public float MaxLength;
        public float MaxThickness;
        public int Age;
        public int MaxAge;
    }

    private struct CycloneBolt
    {
        public float StartAngle;
        public float StartHeightFrac;
        public float EndAngle;
        public float EndHeightFrac;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly int[] OrbitGorePool =
    {
        3, 4, 5,                            // Зомби: голова, рука, нога
        42, 43, 44,                         // Скелет: ребра/кости и череп
        137, 138, 139,                      // Стена плоти: куски плоти и глаз
        GoreID.BloodZombieHead, 1008, 1009  // Кровавый зомби: голова и конечности
    };

    private static Effect? CycloneShader =>
        EffectDrawing.GetShader("helluvia01/Content/Effects/CrimsonCyclone");

    private static Texture2D? _bloodMistTex;

    private readonly List<CycloneNeedle> _needles = new(220);
    private readonly List<BloodDroplet> _bloodDrops = new(140);
    private readonly List<CycloneOrbitGore> _orbitGores = new(32);
    private readonly List<CycloneFlare> _flares = new(16);
    private readonly List<CycloneBolt> _bolts = new(12);

    private int _spinTicks;
    private int _empowerTicks;
    private bool _finisherTriggered;
    private float _spinAngle;
    private float _morphProgress;

    private bool IsEmpowered => _empowerTicks > 0;
    private float CurrentRadius => IsEmpowered ? 235f : 185f;
    private const float BaseHorizontalSpeed = 10.5f;
    private const float EmpoweredHorizontalSpeed = 13.0f;
    private const float HorizontalAcceleration = 0.28f;
    private const float CycloneFallGravity = 1.35f;
    private const float MaxCycloneFallSpeed = 24f;

    /// <summary>
    /// Генерирует контрастную турбулентную текстуру кровавого вихря/брызг для многослойного смерча.
    /// </summary>
    private static Texture2D GetBloodMistTexture()
    {
        if (_bloodMistTex != null && !_bloodMistTex.IsDisposed)
            return _bloodMistTex;

        const int size = 128;
        _bloodMistTex = new Texture2D(Main.instance.GraphicsDevice, size, size);
        Color[] data = new Color[size * size];
        float half = (size - 1) * 0.5f;

        static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / (float)int.MaxValue;
        }

        static float ValueNoise(float x, float y)
        {
            int ix = (int)MathF.Floor(x);
            int iy = (int)MathF.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float a = Hash(ix, iy);
            float b = Hash(ix + 1, iy);
            float c = Hash(ix, iy + 1);
            float d = Hash(ix + 1, iy + 1);
            return MathHelper.Lerp(MathHelper.Lerp(a, b, fx), MathHelper.Lerp(c, d, fx), fy);
        }

        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r >= 1f)
                {
                    data[y * size + x] = Color.Transparent;
                    continue;
                }

                float n1 = ValueNoise(dx * 3.2f + 11.3f, dy * 3.2f + 7.1f);
                float n2 = ValueNoise(dx * 6.8f + 23.7f, dy * 6.8f + 19.4f);
                float n3 = ValueNoise(dx * 13.5f + 5.2f, dy * 13.5f + 31.8f);
                float ridge = 1f - MathF.Abs(n2 * 2f - 1f);
                float fbm = n1 * 0.44f + ridge * 0.40f + n3 * 0.16f;

                float distortedR = r + (fbm - 0.50f) * 0.44f;
                if (distortedR >= 1f)
                {
                    data[y * size + x] = Color.Transparent;
                    continue;
                }

                float body = 1f - MathHelper.SmoothStep(0.32f, 0.98f, distortedR);
                float alpha = Math.Clamp(body * (0.64f + 0.66f * fbm), 0f, 1f);
                byte aByte = (byte)(alpha * 255f);
                data[y * size + x] = new Color(aByte, aByte, aByte, aByte);
            }
        }

        _bloodMistTex.SetData(data);
        return _bloodMistTex;
    }

    public override void Unload()
    {
        if (_bloodMistTex != null)
        {
            Texture2D tex = _bloodMistTex;
            _bloodMistTex = null;
            Main.QueueMainThreadAction(() =>
            {
                if (!tex.IsDisposed)
                    tex.Dispose();
            });
        }
    }

    public override void SetDefaults()
    {
        Projectile.width = 360;
        Projectile.height = 360;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.hide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 5;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        overPlayers.Add(index);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 center = Projectile.Center;
        Vector2 closest = new(
            Math.Clamp(center.X, targetHitbox.Left, targetHitbox.Right),
            Math.Clamp(center.Y, targetHitbox.Top, targetHitbox.Bottom)
        );
        float r = CurrentRadius;
        return Vector2.DistanceSquared(center, closest) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsEmpowered)
            modifiers.FinalDamage *= 1.45f;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.HeldItem?.type != ModContent.ItemType<BlasphemousBlade>())
        {
            Projectile.Kill();
            return;
        }

        BlasphemousPlayer bp = owner.GetModPlayer<BlasphemousPlayer>();

        // 1. Блокируем прыжок, крылья и крюки — доступно только быстрое движение влево/вправо и ускоренное падение
        owner.controlJump = false;
        owner.releaseJump = false;
        owner.controlUp = false;
        owner.controlHook = false;
        owner.jump = 0;
        owner.wingTime = 0;
        owner.rocketTime = 0;
        owner.RemoveAllGrapplingHooks();

        if (owner.mount.Active)
            owner.mount.Dismount(owner);

        if (owner.velocity.Y < 0f)
            owner.velocity.Y = 0f;

        owner.maxFallSpeed = Math.Max(owner.maxFallSpeed, MaxCycloneFallSpeed);
        owner.velocity.Y = Math.Min(owner.velocity.Y + CycloneFallGravity, MaxCycloneFallSpeed);

        float moveInput = 0f;
        if (owner.controlLeft) moveInput -= 1f;
        if (owner.controlRight) moveInput += 1f;

        float maxHorizSpeed = IsEmpowered ? EmpoweredHorizontalSpeed : BaseHorizontalSpeed;
        if (moveInput != 0f)
        {
            owner.velocity.X = MathHelper.Lerp(owner.velocity.X, moveInput * maxHorizSpeed, HorizontalAcceleration);
            owner.ChangeDir(moveInput > 0f ? 1 : -1);

            // Автоподъём на 1 блок без прыжка
            owner.stepSpeed = Math.Max(owner.stepSpeed, 2f);
            Collision.StepUp(ref owner.position, ref owner.velocity, owner.width, owner.height, ref owner.stepSpeed, ref owner.gfxOffY);
        }
        else
        {
            owner.velocity.X *= 0.82f;
            if (MathF.Abs(owner.velocity.X) < 0.1f)
                owner.velocity.X = 0f;
        }

        // 2. Поглощаем стаки Blasphemy
        if (_empowerTicks > 0)
            _empowerTicks--;

        if (_empowerTicks == 0 && bp.TryConsumeBlasphemyStack())
            _empowerTicks = 22;

        // 3. Проверка удержания ПКМ
        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? (Main.mouseRight && !Main.playerInventory && !owner.CCed && !owner.noItems)
            : (Projectile.ai[0] == 0f);

        if (holdingRmb)
        {
            Projectile.timeLeft = 10;
            _spinTicks++;
            _morphProgress = Math.Min(1f, _morphProgress + 0.22f);
        }
        else if (!_finisherTriggered)
        {
            _finisherTriggered = true;
            Projectile.ai[0] = 1f;
            Projectile.netUpdate = true;
            Projectile.timeLeft = 8;
            TriggerReleaseSlash(owner);
        }
        else
        {
            _morphProgress = Math.Max(0f, _morphProgress - 0.18f);
        }

        Projectile.Center = owner.MountedCenter;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float spinSpeed = IsEmpowered ? 0.62f : 0.48f;
        _spinAngle += spinSpeed * owner.direction;

        if (_spinTicks % 9 == 1 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = IsEmpowered ? -0.15f : -0.32f, Volume = 0.72f }, Projectile.Center);
        }

        if (!Main.dedServ)
        {
            float lightBoost = (IsEmpowered ? 1.35f : 1.0f) * _morphProgress;
            Lighting.AddLight(owner.Bottom + new Vector2(0f, -8f), 1.15f * lightBoost, 0.12f * lightBoost, 0.16f * lightBoost);
            Lighting.AddLight(owner.Center + new Vector2(0f, -40f), 0.92f * lightBoost, 0.08f * lightBoost, 0.14f * lightBoost);

            if (_morphProgress > 0.2f)
            {
                float heatPulse = 0.26f + 0.09f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
                SolarisHeatSystem.UpdateArcDistortion(
                    worldCenter: owner.Bottom + new Vector2(0f, -54f),
                    rotation: _spinAngle,
                    radiusPixels: CurrentRadius * 0.72f * _morphProgress,
                    bandOffsetPixels: 34f,
                    intensity: (IsEmpowered ? heatPulse + 0.12f : heatPulse) * _morphProgress
                );
            }

            UpdateVfxParticles(owner);
        }
    }

    private void UpdateVfxParticles(Player owner)
    {
        float r = CurrentRadius * _morphProgress;
        float height = IsEmpowered ? 188f : 158f;

        // 1. Вращающиеся остатки тел и кишки (Gore) в 2.5D-перспективе вокруг ствола циклона
        if (_morphProgress > 0.2f && _orbitGores.Count < (IsEmpowered ? 46 : 34))
        {
            int spawnGores = IsEmpowered ? 2 : 1;
            for (int g = 0; g < spawnGores; g++)
            {
                int goreId = OrbitGorePool[Main.rand.Next(OrbitGorePool.Length)];
                Main.instance.LoadGore(goreId);

                _orbitGores.Add(new CycloneOrbitGore
                {
                    GoreType = goreId,
                    Angle = Main.rand.NextFloat(MathHelper.TwoPi),
                    HeightFrac = Main.rand.NextFloat(0.04f, 0.35f),
                    RadiusRatio = Main.rand.NextFloat(0.68f, 1.16f),
                    AngularSpeed = Main.rand.NextFloat(0.24f, 0.38f),
                    RiseSpeed = Main.rand.NextFloat(0.018f, 0.032f),
                    Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
                    SpinSpeed = Main.rand.NextFloat(-0.26f, 0.26f),
                    BaseScale = Main.rand.NextFloat(0.62f, 0.88f),
                    Age = 0,
                    MaxAge = Main.rand.Next(28, 44)
                });
            }
        }

        for (int i = _orbitGores.Count - 1; i >= 0; i--)
        {
            CycloneOrbitGore g = _orbitGores[i];
            g.Age++;
            g.Angle += g.AngularSpeed * owner.direction;
            g.HeightFrac += g.RiseSpeed;
            g.Rotation += g.SpinSpeed;
            if (g.Age >= g.MaxAge || g.HeightFrac > 1.08f)
                _orbitGores.RemoveAt(i);
            else
                _orbitGores[i] = g;
        }

        // 2. Разлёт крови в разные стороны из вихря и его основания
        if (_morphProgress > 0.15f && _bloodDrops.Count < 135)
        {
            int dropBatch = IsEmpowered ? 9 : 6;
            for (int i = 0; i < dropBatch; i++)
            {
                float hFrac = Main.rand.NextFloat(0.02f, 0.92f);
                float coneR = MathHelper.Lerp(r * 0.32f, r * 0.98f, hFrac);
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                const float flatTilt = 0.20f;

                Vector2 localOffset = new(
                    MathF.Cos(angle) * coneR,
                    MathF.Sin(angle) * coneR * flatTilt - hFrac * height
                );

                // Радиально-тангенциальный выброс крови наружу и слегка вверх
                Vector2 radialOut = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.35f).SafeNormalize(Vector2.UnitX);
                Vector2 tangent = new(-MathF.Sin(angle) * owner.direction, MathF.Cos(angle) * flatTilt * owner.direction);
                Vector2 flingVel = radialOut * Main.rand.NextFloat(4.5f, 11.5f)
                                   + tangent * Main.rand.NextFloat(3.5f, 8.5f)
                                   + new Vector2(0f, -Main.rand.NextFloat(1.5f, 4.8f));

                _bloodDrops.Add(new BloodDroplet
                {
                    WorldPos = owner.Bottom + localOffset,
                    Velocity = flingVel + owner.velocity * 0.35f,
                    Size = Main.rand.NextFloat(4.5f, 9.5f) * (IsEmpowered ? 1.15f : 1f),
                    Stretch = Main.rand.NextFloat(1.8f, 3.2f),
                    Age = 0,
                    MaxAge = Main.rand.Next(16, 28)
                });
            }

            // Ванильные брызги крови DustID.Blood в стороны
            for (int d = 0; d < 3; d++)
            {
                float side = Main.rand.NextBool() ? 1f : -1f;
                Vector2 spawnPos = owner.Bottom + new Vector2(Main.rand.NextFloat(-r * 0.7f, r * 0.7f), -Main.rand.NextFloat(4f, height * 0.85f));
                Vector2 dVel = new(side * Main.rand.NextFloat(4.5f, 12.0f), -Main.rand.NextFloat(1.5f, 5.5f));
                Dust bloodDust = Dust.NewDustPerfect(spawnPos, DustID.Blood, dVel, 0, default, Main.rand.NextFloat(1.25f, 1.95f));
                bloodDust.noGravity = false;
            }
        }

        for (int i = _bloodDrops.Count - 1; i >= 0; i--)
        {
            BloodDroplet b = _bloodDrops[i];
            b.Age++;
            b.WorldPos += b.Velocity;
            b.Velocity.X *= 0.95f;
            b.Velocity.Y += 0.34f; // Кровь летит по баллистической дуге вниз
            if (b.Age >= b.MaxAge)
                _bloodDrops.RemoveAt(i);
            else
                _bloodDrops[i] = b;
        }

        // 3. Периодические звёздообразные кроваво-алые вспышки вокруг оси торнадо
        if (_morphProgress > 0.35f && _flares.Count < 14 && Main.rand.NextBool(IsEmpowered ? 3 : 4))
        {
            _flares.Add(new CycloneFlare
            {
                Angle = Main.rand.NextFloat(MathHelper.TwoPi),
                HeightFrac = Main.rand.NextFloat(0.12f, 0.88f),
                RadiusRatio = Main.rand.NextFloat(0.28f, 0.92f),
                Rotation = Main.rand.NextFloat(-0.35f, 0.35f),
                MaxLength = Main.rand.NextFloat(38f, 68f) * (IsEmpowered ? 1.22f : 1f),
                MaxThickness = Main.rand.NextFloat(7.5f, 12.5f),
                Age = 0,
                MaxAge = Main.rand.Next(10, 15)
            });
        }

        for (int i = _flares.Count - 1; i >= 0; i--)
        {
            CycloneFlare f = _flares[i];
            f.Age++;
            f.Angle += 0.14f * owner.direction;
            f.HeightFrac += 0.008f;
            if (f.Age >= f.MaxAge)
                _flares.RemoveAt(i);
            else
                _flares[i] = f;
        }

        // 4. Багрово-чёрные дуговые молнии вокруг ствола торнадо
        if (_morphProgress > 0.35f && _bolts.Count < 10 && Main.rand.NextBool(IsEmpowered ? 4 : 6))
        {
            float startH = Main.rand.NextFloat(0.08f, 0.65f);
            float endH = Math.Clamp(startH + Main.rand.NextFloat(0.22f, 0.42f), 0.15f, 0.98f);
            float startAng = Main.rand.NextFloat(MathHelper.TwoPi);
            float endAng = startAng + Main.rand.NextFloat(0.9f, 1.8f) * owner.direction;

            _bolts.Add(new CycloneBolt
            {
                StartAngle = startAng,
                StartHeightFrac = startH,
                EndAngle = endAng,
                EndHeightFrac = endH,
                Seed = Main.rand.NextFloat(1f, 99f),
                Age = 0,
                MaxAge = Main.rand.Next(7, 11)
            });
        }

        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            CycloneBolt b = _bolts[i];
            b.Age++;
            b.StartAngle += 0.18f * owner.direction;
            b.EndAngle += 0.18f * owner.direction;
            if (b.Age >= b.MaxAge)
                _bolts.RemoveAt(i);
            else
                _bolts[i] = b;
        }

        // 5. Острые режущие иглы в кровавой палитре
        if (_morphProgress > 0.2f && _needles.Count < 210)
        {
            int spawnCount = IsEmpowered ? 11 : 8;
            for (int i = 0; i < spawnCount; i++)
            {
                int zone = i % 3;
                float hFrac;
                float baseR;
                Vector2 tangent;

                if (zone == 0)
                {
                    float side = Main.rand.NextBool() ? 1f : -1f;
                    baseR = r * Main.rand.NextFloat(0.18f, 0.85f);
                    tangent = new Vector2(side * Main.rand.NextFloat(8.5f, 15.0f), -Main.rand.NextFloat(0.6f, 2.6f));

                    _needles.Add(new CycloneNeedle
                    {
                        WorldPos = owner.Bottom + new Vector2(side * baseR * 0.42f, -Main.rand.NextFloat(2f, 16f)),
                        Velocity = tangent + owner.velocity * 0.3f,
                        Rotation = tangent.ToRotation(),
                        Length = Main.rand.NextFloat(24f, 40f) * (IsEmpowered ? 1.2f : 1f),
                        Thickness = Main.rand.NextFloat(1.6f, 2.5f),
                        IsBrightCrimson = Main.rand.NextBool(2),
                        Age = 0,
                        MaxAge = Main.rand.Next(10, 15)
                    });
                    continue;
                }

                bool innerStream = zone == 1;
                hFrac = Main.rand.NextFloat(0.08f, 0.98f);
                baseR = innerStream
                    ? MathHelper.Lerp(r * 0.24f, r * 0.78f, hFrac)
                    : MathHelper.Lerp(r * 0.46f, r * 1.12f, hFrac);

                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                const float flatTilt = 0.20f;

                Vector2 localPos = new(
                    MathF.Cos(angle) * baseR,
                    MathF.Sin(angle) * baseR * flatTilt - hFrac * height
                );
                tangent = new Vector2(-MathF.Sin(angle) * owner.direction, MathF.Cos(angle) * flatTilt * owner.direction);
                float speed = innerStream ? Main.rand.NextFloat(10.5f, 16.5f) : Main.rand.NextFloat(8.5f, 14.0f);
                tangent = tangent.SafeNormalize(Vector2.UnitX) * speed + new Vector2(0f, -Main.rand.NextFloat(0.9f, 2.5f));

                _needles.Add(new CycloneNeedle
                {
                    WorldPos = owner.Bottom + localPos,
                    Velocity = tangent + owner.velocity * 0.35f,
                    Rotation = tangent.ToRotation(),
                    Length = innerStream ? Main.rand.NextFloat(20f, 34f) : Main.rand.NextFloat(26f, 44f),
                    Thickness = Main.rand.NextFloat(1.5f, 2.5f),
                    IsBrightCrimson = innerStream || Main.rand.NextBool(3),
                    Age = 0,
                    MaxAge = Main.rand.Next(11, 16)
                });
            }
        }

        for (int i = _needles.Count - 1; i >= 0; i--)
        {
            CycloneNeedle n = _needles[i];
            n.Age++;
            n.WorldPos += n.Velocity;
            n.Velocity *= 0.92f;
            if (n.Age >= n.MaxAge)
                _needles.RemoveAt(i);
            else
                _needles[i] = n;
        }
    }

    private void TriggerReleaseSlash(Player owner)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.3f, Volume = 0.75f }, Projectile.Center);
            Main.instance.CameraModifiers.Add(
                new Terraria.Graphics.CameraModifiers.PunchCameraModifier(Projectile.Center, Vector2.UnitY, 5.5f, 6f, 10)
            );
        }

        if (Projectile.owner != Main.myPlayer)
            return;

        float r = CurrentRadius * 1.2f;
        float rSq = r * r;
        int finDamage = (int)MathF.Round(Projectile.damage * (IsEmpowered ? 2.4f : 1.75f));

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal)
                continue;

            if (Vector2.DistanceSquared(Projectile.Center, npc.Center) <= rSq)
            {
                int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
                bool isCrit = Main.rand.Next(100) < owner.GetTotalCritChance(DamageClass.Melee);
                NPC.HitInfo hitInfo = npc.CalculateHitInfo(
                    finDamage,
                    hitDir,
                    crit: isCrit,
                    knockBack: Projectile.knockBack * 1.8f,
                    damageType: DamageClass.Melee,
                    damageVariation: true,
                    luck: owner.luck
                );
                npc.StrikeNPC(hitInfo);
                if (Main.netMode != NetmodeID.SinglePlayer)
                    NetMessage.SendStrikeNPC(npc, hitInfo);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        float r = CurrentRadius * _morphProgress;
        if (r <= 2f)
            return false;

        Vector2 feetWorld = owner.Bottom + new Vector2(0f, -3f);
        Vector2 feetScreen = feetWorld - Main.screenPosition;
        float leanX = owner.velocity.X * 1.35f;
        float tornadoHeight = (IsEmpowered ? 188f : 158f) * _morphProgress;
        float climbTime = Main.GlobalTimeWrappedHourly * (IsEmpowered ? 2.15f : 1.70f);
        float slowTiltClimbTime = Main.GlobalTimeWrappedHourly * (IsEmpowered ? 1.05f : 0.82f);

        Texture2D bloodMistTex = GetBloodMistTexture();
        Vector2 bloodMistOrigin = bloodMistTex.Size() * 0.5f;

        // Глубокая кровавая палитра для хулахупов (без оранжево-жёлтого огня)
        EffectDrawing.SwingTrailProfile hoopTrail = new(
            OuterColor: new Color(18, 2, 6),
            MidColor: IsEmpowered ? new Color(165, 10, 28) : new Color(135, 8, 22),
            CoreColor: IsEmpowered ? new Color(255, 95, 115) : new Color(225, 38, 56),
            InnerRadiusRatio: 0.62f,
            OuterRadiusRatio: 1.04f,
            ArcLengthRadians: 3.5f,
            Opacity: (IsEmpowered ? 0.96f : 0.88f) * _morphProgress
        );

        // 0. КРОВАВОЕ ОСНОВАНИЕ ПОД ЦИКЛОНОМ (бурлящий водоворот крови на земле)
        DrawGroundBloodPool(feetWorld, feetScreen, r, bloodMistTex, bloodMistOrigin, hoopTrail, owner.direction);

        const int hoopCount = 9;
        const int tiltedHoopCount = 3;

        // 1. ЗАДНИЕ ПОЛУКОЛЬЦА ХУЛАХУПОВ (обычные + редкие медленные наклонные под углом)
        for (int i = 0; i < hoopCount; i++)
        {
            float u = (i / (float)hoopCount + climbTime) % 1f;
            float env = MathF.Sin(u * MathHelper.Pi);
            if (env <= 0.04f)
                continue;

            float hoopR = MathHelper.Lerp(r * 0.36f, r * 1.10f, MathF.Pow(u, 0.80f));
            float hoopY = -u * tornadoHeight - 4f;
            float hoopX = leanX * u;
            float flatTiltY = MathHelper.Lerp(0.15f, 0.21f, u);
            float backAngle = -MathHelper.PiOver2 + MathF.Sin(_spinAngle * 0.9f + i * 1.5f) * 0.78f * owner.direction;

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: feetWorld + new Vector2(hoopX, hoopY),
                currentAngle: backAngle,
                swingDirection: owner.direction,
                bladeLength: hoopR,
                perspectiveTilt: 0.85f,
                profile: hoopTrail with
                {
                    InnerRadiusRatio = 0.68f,
                    ArcLengthRadians = 3.2f,
                    Opacity = hoopTrail.Opacity * 0.58f * env
                },
                fadeMultiplier: 1f,
                ellipseRotation: 0.03f * owner.direction,
                customTiltScaleY: flatTiltY
            );
        }

        for (int i = 0; i < tiltedHoopCount; i++)
        {
            float u = (i / (float)tiltedHoopCount + slowTiltClimbTime) % 1f;
            float env = MathF.Sin(u * MathHelper.Pi);
            if (env <= 0.04f)
                continue;

            float slantSign = (i % 2 == 0) ? 1f : -1f;
            float slantAngle = slantSign * MathHelper.Lerp(0.26f, 0.19f, u);
            float hoopR = MathHelper.Lerp(r * 0.44f, r * 1.18f, MathF.Pow(u, 0.78f));
            float hoopY = -u * (tornadoHeight * 0.92f) - 10f;
            float hoopX = leanX * u;

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: feetWorld + new Vector2(hoopX, hoopY),
                currentAngle: -MathHelper.PiOver2 + slantAngle,
                swingDirection: owner.direction,
                bladeLength: hoopR,
                perspectiveTilt: 0.85f,
                profile: hoopTrail with
                {
                    InnerRadiusRatio = 0.72f,
                    ArcLengthRadians = 3.3f,
                    Opacity = hoopTrail.Opacity * 0.64f * env
                },
                fadeMultiplier: 1f,
                ellipseRotation: slantAngle,
                customTiltScaleY: 0.18f
            );
        }

        // 1.5. ЗАДНЯЯ ПОЛУСФЕРА ОСТАТКОВ ТЕЛ (Gore), вращающихся за спиной смерча в 2.5D
        DrawOrbitingGores(feetScreen, r, tornadoHeight, leanX, drawFrontHalf: false);

        // 2. ЗАДНИЙ ТЁМНО-ВЕНОЗНЫЙ СТВОЛ YHARON (закрывает силуэт персонажа)
        const int totalPuffs = 120;
        float puffTime = Main.GlobalTimeWrappedHourly * (IsEmpowered ? 2.5f : 2.0f);

        for (int i = 0; i < totalPuffs; i++)
        {
            float seed = i * 0.6180339f;
            float u = (seed + puffTime * (0.82f + (i % 7) * 0.05f)) % 1f;
            float theta = (i * 2.39996f) + _spinAngle * (1.20f - u * 0.25f);
            float cos = MathF.Cos(theta);
            if (cos >= 0f)
                continue;

            float sin = MathF.Sin(theta);
            float coneR = MathHelper.Lerp(24f, r * 0.68f, MathF.Pow(u, 0.78f));
            float lifeFade = MathF.Sin(u * MathHelper.Pi) * _morphProgress;

            Vector2 pos = feetScreen + new Vector2(
                sin * coneR + leanX * u,
                -u * tornadoHeight + cos * coneR * 0.18f - 6f
            );

            float ribbonW = MathHelper.Lerp(62f, 128f, u) * (IsEmpowered ? 1.12f : 1f);
            float ribbonH = ribbonW * 0.44f;
            float rot = MathF.Sin(theta) * 0.16f;
            Color darkVenousBlood = Color.Lerp(new Color(20, 2, 7), new Color(105, 8, 22), u);

            Main.EntitySpriteDraw(
                bloodMistTex,
                pos,
                null,
                EffectDrawing.Surface(darkVenousBlood, 0.94f * lifeFade),
                rot,
                bloodMistOrigin,
                new Vector2(ribbonW / bloodMistTex.Width, ribbonH / bloodMistTex.Height),
                SpriteEffects.None,
                0
            );
        }

        // 3. ЦЕНТРАЛЬНЫЙ ШЕЙДЕРНЫЙ СТЕРЖЕНЬ (ускоренное вращение, кроваво-рубиновая палитра)
        Effect? shader = CycloneShader;
        if (shader != null && TextureAssets.MagicPixel.IsLoaded)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                shader,
                Main.GameViewMatrix.TransformationMatrix
            );

            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly * (IsEmpowered ? 2.55f : 2.15f));
            shader.Parameters["uSpinDirection"]?.SetValue((float)owner.direction);
            shader.Parameters["uEmpower"]?.SetValue(IsEmpowered ? 1f : 0f);
            shader.Parameters["uOpacity"]?.SetValue(_morphProgress * 0.90f);
            shader.Parameters["uDarkColor"]?.SetValue(new Vector3(0.06f, 0.005f, 0.02f));
            shader.Parameters["uBloodColor"]?.SetValue(IsEmpowered ? new Vector3(0.76f, 0.04f, 0.12f) : new Vector3(0.62f, 0.03f, 0.10f));
            shader.Parameters["uHotColor"]?.SetValue(IsEmpowered ? new Vector3(1.0f, 0.36f, 0.44f) : new Vector3(0.92f, 0.16f, 0.24f));
            shader.CurrentTechnique.Passes[0].Apply();

            int coreW = (int)(r * 1.06f);
            int coreH = (int)(tornadoHeight * 1.15f);
            Vector2 coreCenter = feetScreen + new Vector2(leanX * 0.5f, -tornadoHeight * 0.50f);
            Rectangle dest = new(
                (int)(coreCenter.X - coreW * 0.5f),
                (int)(coreCenter.Y - coreH * 0.5f),
                coreW,
                coreH
            );

            Main.spriteBatch.Draw(pixel, dest, null, Color.White);

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        // 4. ПЕРЕДНИЙ КРОВАВО-АЛЫЙ ПОТОК ЛЕНТ YHARON
        for (int i = 0; i < totalPuffs; i++)
        {
            float seed = i * 0.6180339f;
            float u = (seed + puffTime * (0.82f + (i % 7) * 0.05f)) % 1f;
            float theta = (i * 2.39996f) + _spinAngle * (1.20f - u * 0.25f);
            float cos = MathF.Cos(theta);
            if (cos < 0f)
                continue;

            float sin = MathF.Sin(theta);
            float coneR = MathHelper.Lerp(26f, r * 0.72f, MathF.Pow(u, 0.78f));
            float lifeFade = MathF.Sin(u * MathHelper.Pi) * _morphProgress;

            Vector2 pos = feetScreen + new Vector2(
                sin * coneR + leanX * u,
                -u * tornadoHeight + cos * coneR * 0.20f - 6f
            );

            // В центре ствола — яркий артериально-алый гребень, по краям — густой рубин
            float centerHeat = (1f - MathF.Abs(sin)) * (0.50f + 0.50f * cos);
            Color bloodCol = Color.Lerp(
                IsEmpowered ? new Color(175, 12, 32) : new Color(145, 8, 26),
                IsEmpowered ? new Color(255, 85, 105) : new Color(230, 32, 52),
                Math.Clamp(centerHeat * 1.25f, 0f, 1f)
            );

            float ribbonW = MathHelper.Lerp(58f, 124f, u) * MathHelper.Lerp(0.88f, 1.22f, cos) * (IsEmpowered ? 1.12f : 1f);
            float ribbonH = ribbonW * 0.42f;
            float rot = -MathF.Sin(theta) * 0.16f;

            Main.EntitySpriteDraw(
                bloodMistTex,
                pos + new Vector2(0f, 5f),
                null,
                EffectDrawing.Surface(new Color(18, 2, 6), 0.78f * lifeFade),
                rot,
                bloodMistOrigin,
                new Vector2((ribbonW * 1.06f) / bloodMistTex.Width, (ribbonH * 1.15f) / bloodMistTex.Height),
                SpriteEffects.None,
                0
            );
            Main.EntitySpriteDraw(
                bloodMistTex,
                pos,
                null,
                EffectDrawing.Emission(bloodCol, (0.76f + 0.24f * cos) * lifeFade),
                rot,
                bloodMistOrigin,
                new Vector2(ribbonW / bloodMistTex.Width, ribbonH / bloodMistTex.Height),
                SpriteEffects.None,
                0
            );
        }

        // 4.5. ПЕРЕДНЯЯ ПОЛУСФЕРА ОСТАТКОВ ТЕЛ (Gore), летящих перед смерчем в 2.5D
        DrawOrbitingGores(feetScreen, r, tornadoHeight, leanX, drawFrontHalf: true);

        // 5. ПЕРЕДНИЕ ХУЛАХУПЫ SWINGTRAIL (обычные + медленные наклонные под углом)
        for (int i = 0; i < hoopCount; i++)
        {
            float u = (i / (float)hoopCount + climbTime) % 1f;
            float env = MathF.Sin(u * MathHelper.Pi);
            if (env <= 0.04f)
                continue;

            float hoopR = MathHelper.Lerp(r * 0.38f, r * 1.12f, MathF.Pow(u, 0.80f));
            float hoopY = -u * tornadoHeight - 4f;
            float hoopX = leanX * u;
            float flatTiltY = MathHelper.Lerp(0.15f, 0.21f, u);
            float frontAngle = MathHelper.PiOver2 + MathF.Sin(_spinAngle * 0.9f + i * 1.5f) * 0.85f * owner.direction;

            EffectDrawing.SwingTrailProfile frontHoopProfile = hoopTrail with
            {
                InnerRadiusRatio = MathHelper.Lerp(0.56f, 0.74f, u),
                ArcLengthRadians = MathHelper.Lerp(3.4f, 4.0f, u),
                Opacity = hoopTrail.Opacity * (0.80f + 0.20f * env) * env
            };

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: feetWorld + new Vector2(hoopX, hoopY),
                currentAngle: frontAngle,
                swingDirection: owner.direction,
                bladeLength: hoopR,
                perspectiveTilt: 0.85f,
                profile: frontHoopProfile,
                fadeMultiplier: 1f,
                ellipseRotation: 0.03f * owner.direction,
                customTiltScaleY: flatTiltY
            );
        }

        for (int i = 0; i < tiltedHoopCount; i++)
        {
            float u = (i / (float)tiltedHoopCount + slowTiltClimbTime) % 1f;
            float env = MathF.Sin(u * MathHelper.Pi);
            if (env <= 0.04f)
                continue;

            float slantSign = (i % 2 == 0) ? 1f : -1f;
            float slantAngle = slantSign * MathHelper.Lerp(0.26f, 0.19f, u);
            float hoopR = MathHelper.Lerp(r * 0.46f, r * 1.20f, MathF.Pow(u, 0.78f));
            float hoopY = -u * (tornadoHeight * 0.92f) - 10f;
            float hoopX = leanX * u;

            EffectDrawing.SwingTrailProfile tiltedProfile = hoopTrail with
            {
                InnerRadiusRatio = MathHelper.Lerp(0.64f, 0.78f, u),
                ArcLengthRadians = 3.75f,
                Opacity = hoopTrail.Opacity * 0.92f * env
            };

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: feetWorld + new Vector2(hoopX, hoopY),
                currentAngle: MathHelper.PiOver2 + slantAngle,
                swingDirection: owner.direction,
                bladeLength: hoopR,
                perspectiveTilt: 0.85f,
                profile: tiltedProfile,
                fadeMultiplier: 1f,
                ellipseRotation: slantAngle,
                customTiltScaleY: 0.18f
            );
        }

        // 6. Кроваво-багровые молнии вокруг ствола торнадо
        if (_bolts.Count > 0)
        {
            for (int i = 0; i < _bolts.Count; i++)
            {
                CycloneBolt b = _bolts[i];
                float p = b.Age / (float)b.MaxAge;

                float r1 = MathHelper.Lerp(r * 0.34f, r * 0.82f, b.StartHeightFrac);
                float r2 = MathHelper.Lerp(r * 0.34f, r * 0.82f, b.EndHeightFrac);

                Vector2 p1 = feetWorld + new Vector2(
                    MathF.Cos(b.StartAngle) * r1 + leanX * b.StartHeightFrac,
                    MathF.Sin(b.StartAngle) * r1 * 0.22f - b.StartHeightFrac * tornadoHeight
                );
                Vector2 p2 = feetWorld + new Vector2(
                    MathF.Cos(b.EndAngle) * r2 + leanX * b.EndHeightFrac,
                    MathF.Sin(b.EndAngle) * r2 * 0.22f - b.EndHeightFrac * tornadoHeight
                );

                EffectDrawing.DrawCrimsonLightning(
                    startWorldPos: p1,
                    endWorldPos: p2,
                    progress: p,
                    seed: b.Seed,
                    intensity: IsEmpowered ? 0.52f : 0.40f,
                    blackMode: false,
                    tint: IsEmpowered ? new Color(255, 85, 105) : new Color(220, 28, 48)
                );
            }
        }

        // 7. Звёздообразные кроваво-алые вспышки по оси вокруг торнадо
        if (_flares.Count > 0)
        {
            Color darkInk = new(22, 2, 7);
            Color flareGlow = IsEmpowered ? new Color(235, 24, 48) : new Color(195, 14, 34);
            Color flareCore = IsEmpowered ? new Color(255, 165, 175) : new Color(255, 95, 110);

            for (int i = 0; i < _flares.Count; i++)
            {
                CycloneFlare f = _flares[i];
                float p = f.Age / (float)f.MaxAge;
                float coneR = MathHelper.Lerp(r * 0.28f, r * 0.88f, f.HeightFrac) * f.RadiusRatio;

                Vector2 pos = feetScreen + new Vector2(
                    MathF.Cos(f.Angle) * coneR + leanX * f.HeightFrac,
                    MathF.Sin(f.Angle) * coneR * 0.22f - f.HeightFrac * tornadoHeight - 8f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: pos,
                    forwardRotation: f.Rotation,
                    progress: p,
                    maxLengthPx: f.MaxLength,
                    maxThicknessPx: f.MaxThickness,
                    darkColor: darkInk,
                    glowColor: flareGlow,
                    coreColor: flareCore,
                    opacity: 0.95f * _morphProgress,
                    crossRatio: 0.45f
                );
            }
        }

        // 8. Разлетающиеся во все стороны кровавые брызги и капли
        if (_bloodDrops.Count > 0)
        {
            Texture2D shard = EffectDrawing.SoftDiamondShard;
            Vector2 shardOrigin = shard.Size() * 0.5f;
            Color darkBloodOutline = new(24, 2, 7);
            Color arterialCrimson = IsEmpowered ? new Color(245, 28, 48) : new Color(205, 16, 36);
            Color brightHighlight = new(255, 95, 110);

            for (int i = 0; i < _bloodDrops.Count; i++)
            {
                BloodDroplet b = _bloodDrops[i];
                float t = b.Age / (float)b.MaxAge;
                float alpha = MathF.Sin(t * MathHelper.Pi) * _morphProgress;
                if (alpha <= 0.02f)
                    continue;

                Vector2 pos = b.WorldPos - Main.screenPosition;
                float rot = b.Velocity.ToRotation();
                float sz = b.Size * (1f - t * 0.3f);
                Vector2 scale = new((sz * b.Stretch) / shard.Width, sz / shard.Height);

                Main.EntitySpriteDraw(shard, pos, null, EffectDrawing.Surface(darkBloodOutline, 0.82f * alpha), rot, shardOrigin, scale * 1.22f, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(shard, pos, null, EffectDrawing.Surface(arterialCrimson, 0.95f * alpha), rot, shardOrigin, scale, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(shard, pos, null, EffectDrawing.Emission(brightHighlight, 0.55f * alpha), rot, shardOrigin, scale * 0.58f, SpriteEffects.None, 0);
            }
        }

        // 9. Мелкие острые кровавые росчерки
        if (_needles.Count > 0)
        {
            Texture2D ray = EffectDrawing.PointedStarRay;
            Vector2 rayOrigin = ray.Size() * 0.5f;
            Color inkColor = new(22, 2, 7);

            for (int i = 0; i < _needles.Count; i++)
            {
                CycloneNeedle n = _needles[i];
                float t = n.Age / (float)n.MaxAge;
                float alpha = MathF.Sin(t * MathHelper.Pi);
                if (alpha <= 0.02f)
                    continue;

                Vector2 pos = n.WorldPos - Main.screenPosition;
                Vector2 scale = new(n.Length / ray.Width, n.Thickness / ray.Height);
                Color needleColor = n.IsBrightCrimson
                    ? (IsEmpowered ? new Color(255, 130, 145) : new Color(245, 65, 82))
                    : (IsEmpowered ? new Color(210, 18, 38) : new Color(175, 12, 28));

                Main.EntitySpriteDraw(
                    ray, pos, null,
                    EffectDrawing.Surface(inkColor, 0.65f * alpha),
                    n.Rotation, rayOrigin, scale * new Vector2(1.06f, 1.50f), SpriteEffects.None, 0
                );
                Main.EntitySpriteDraw(
                    ray, pos, null,
                    EffectDrawing.Emission(needleColor, 0.95f * alpha),
                    n.Rotation, rayOrigin, scale, SpriteEffects.None, 0
                );
            }
        }

        return false;
    }

    /// <summary>
    /// Отрисовывает вращающиеся в 2.5D-перспективе остатки тел вокруг ствола циклона.
    /// </summary>
    private void DrawOrbitingGores(Vector2 feetScreen, float r, float tornadoHeight, float leanX, bool drawFrontHalf)
    {
        if (_orbitGores.Count == 0)
            return;

        const float flatTiltY = 0.21f;

        for (int i = 0; i < _orbitGores.Count; i++)
        {
            CycloneOrbitGore g = _orbitGores[i];
            float sin = MathF.Sin(g.Angle);
            bool isFront = sin >= 0f;
            if (isFront != drawFrontHalf)
                continue;

            var goreAsset = TextureAssets.Gore[g.GoreType];
            if (!goreAsset.IsLoaded)
                continue;

            float t = g.Age / (float)g.MaxAge;
            float alpha = MathF.Sin(t * MathHelper.Pi) * _morphProgress;
            if (alpha <= 0.03f)
                continue;

            float cos = MathF.Cos(g.Angle);
            float coneR = MathHelper.Lerp(r * 0.42f, r * 1.12f, MathF.Pow(g.HeightFrac, 0.80f)) * g.RadiusRatio;

            Vector2 pos = feetScreen + new Vector2(
                cos * coneR + leanX * g.HeightFrac,
                sin * coneR * flatTiltY - g.HeightFrac * tornadoHeight - 8f
            );

            // 2.5D-перспектива: передние куски крупнее и ярче, задние меньше и в багровой тени
            float depthScale = MathHelper.Lerp(0.72f, 1.22f, sin * 0.5f + 0.5f);
            Color tint = isFront
                ? Color.Lerp(new Color(220, 140, 145), new Color(255, 210, 210), sin)
                : new Color(115, 35, 45);

            Texture2D tex = goreAsset.Value;
            Main.EntitySpriteDraw(
                tex,
                pos,
                null,
                EffectDrawing.Surface(tint, alpha),
                g.Rotation,
                tex.Size() * 0.5f,
                g.BaseScale * depthScale * _morphProgress,
                SpriteEffects.None,
                0
            );
        }
    }

    /// <summary>
    /// Заполняет пространство под основанием циклона бурлящим кровавым водоворотом.
    /// </summary>
    private void DrawGroundBloodPool(
        Vector2 feetWorld,
        Vector2 feetScreen,
        float r,
        Texture2D bloodMistTex,
        Vector2 bloodMistOrigin,
        EffectDrawing.SwingTrailProfile hoopTrail,
        int dir)
    {
        float time = Main.GlobalTimeWrappedHourly * (IsEmpowered ? 2.6f : 2.1f);

        // 1. Тёмно-венозная подложка у самой поверхности земли
        Main.EntitySpriteDraw(
            bloodMistTex,
            feetScreen + new Vector2(0f, -4f),
            null,
            EffectDrawing.Surface(new Color(20, 2, 6), 0.82f * _morphProgress),
            0f,
            bloodMistOrigin,
            new Vector2((r * 1.45f) / bloodMistTex.Width, (r * 0.36f) / bloodMistTex.Height),
            SpriteEffects.None,
            0
        );

        // 2. Две приземлённые вихревые дуги крови у основания
        for (int ring = 0; ring < 2; ring++)
        {
            float ringR = r * (ring == 0 ? 0.56f : 0.82f);
            float phase = _spinAngle * (1.35f - ring * 0.25f) + ring * MathHelper.Pi;
            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: feetWorld + new Vector2(0f, -3f),
                currentAngle: phase,
                swingDirection: dir,
                bladeLength: ringR,
                perspectiveTilt: 0.88f,
                profile: hoopTrail with
                {
                    InnerRadiusRatio = 0.24f,
                    ArcLengthRadians = 4.6f,
                    Opacity = hoopTrail.Opacity * (ring == 0 ? 0.92f : 0.72f)
                },
                fadeMultiplier: 1f,
                ellipseRotation: 0f,
                customTiltScaleY: 0.14f
            );
        }

        // 3. Объёмные всплески крови, заполняющие пространство под циклоном и втягивающиеся в воронку
        const int bloodWaves = 36;
        for (int i = 0; i < bloodWaves; i++)
        {
            float seed = i * 0.6180339f;
            float cycle = (seed + time * (0.85f + (i % 5) * 0.08f)) % 1f;
            float normX = ((i * 0.381966f) % 1f) * 2f - 1f;
            float bell = 1f - normX * normX * 0.65f;

            float xPos = normX * r * 0.74f * MathHelper.Lerp(1.0f, 0.58f, cycle);
            float yPos = -MathF.Pow(cycle, 1.15f) * (34f * bell + 10f) - 2f;
            float fade = MathF.Sin(cycle * MathHelper.Pi) * _morphProgress;

            float size = MathHelper.Lerp(44f, 68f, bell) * (1f - cycle * 0.28f) * (IsEmpowered ? 1.14f : 1f);
            float scaleX = (size * 1.15f) / bloodMistTex.Width;
            float scaleY = (size * 0.82f) / bloodMistTex.Height;
            float tilt = -normX * 0.28f + MathF.Sin(time * 2.2f + i) * 0.12f;

            float heat = bell * (1f - cycle * 0.45f);
            Color poolCol = Color.Lerp(
                IsEmpowered ? new Color(165, 10, 26) : new Color(135, 6, 20),
                IsEmpowered ? new Color(255, 75, 95) : new Color(220, 28, 48),
                Math.Clamp(heat * 1.2f, 0f, 1f)
            );

            Vector2 pos = feetScreen + new Vector2(xPos, yPos);

            Main.EntitySpriteDraw(
                bloodMistTex,
                pos + new Vector2(0f, 4f),
                null,
                EffectDrawing.Surface(new Color(18, 2, 6), 0.64f * fade),
                tilt,
                bloodMistOrigin,
                new Vector2(scaleX * 1.05f, scaleY * 1.05f),
                SpriteEffects.None,
                0
            );
            Main.EntitySpriteDraw(
                bloodMistTex,
                pos,
                null,
                EffectDrawing.Emission(poolCol, 0.78f * fade),
                tilt,
                bloodMistOrigin,
                new Vector2(scaleX, scaleY),
                SpriteEffects.None,
                0
            );
        }
    }
}
#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class VeinsplitterPlayer : ModPlayer
{
    private const int TetherDurationMax = 210; // 3.5 секунды
    private const float MaxTetherDistancePx = 760f;
    private const int BloodCostPerSever = 12;

    private int _tetheredNpc = -1;
    private int _tetherTicks;

    // Параметры рывка Blood-Rush
    private int _dashTicks;
    private int _dashCooldown;
    private int _dashBaseDamage;
    private bool _dashHitDealt;
    private Vector2 _dashVelocity;

    // Визуальный разлом, остающийся висеть после разрыва жилы
    private Vector2 _riftWorldPos;
    private float _riftRotation;
    private int _riftTicks;
    private float _riftSeed;
    // Кулдаун взрыва пентаграммы при щелчке хлыста (120 тиков = 2 секунды)
    public int WhipCrackExplosionCooldown { get; private set; }

   

    public bool TryConsumeCrackExplosionCooldown(int cooldownTicks = 120)
    {
        if (WhipCrackExplosionCooldown > 0)
            return false;

        WhipCrackExplosionCooldown = cooldownTicks;
        return true;
    }

    private readonly EffectDrawing.AfterimageBuffer _dashAfterimages = new(10);

    public bool HasActiveTether => _tetheredNpc >= 0 && _tetherTicks > 0;
    public bool CanTriggerBloodRush => HasActiveTether && _dashTicks <= 0 && _dashCooldown <= 0;

    public void AttachTether(NPC target)
    {
        if (!target.active || target.friendly || target.dontTakeDamage)
            return;

        _tetheredNpc = target.whoAmI;
        _tetherTicks = TetherDurationMax;
    }

    public void TriggerBloodRush(int baseWeaponDamage)
    {
        if (!CanTriggerBloodRush)
            return;

        NPC target = Main.npc[_tetheredNpc];
        if (!target.active)
        {
            ClearTether();
            return;
        }

        // Оккультная плата кровью (без летального исхода от самого каста)
        if (Player.statLife > BloodCostPerSever + 1)
        {
            Player.statLife -= BloodCostPerSever;
            CombatText.NewText(Player.Hitbox, new Color(220, 20, 45), $"-{BloodCostPerSever}", dramatic: false);
        }

        Vector2 toTarget = (target.Center - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        _dashVelocity = toTarget * 28f;
        _dashTicks = 14;
        _dashCooldown = 45;
        _dashBaseDamage = baseWeaponDamage;
        _dashHitDealt = false;
        _dashAfterimages.Clear();

        Player.velocity = _dashVelocity;
        Player.immune = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 24);
        Player.direction = toTarget.X >= 0f ? 1 : -1;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.3f, Volume = 0.9f }, Player.Center);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, Player.MountedCenter, 14, 4f, 12f, 0.9f, 1.35f);
        }
    }

    public override void ResetEffects()
    {
        if (_dashCooldown > 0)
            _dashCooldown--;

        if (_riftTicks > 0)
            _riftTicks--;
    }

    public override void PreUpdateMovement()
    {
        if (_dashTicks > 0)
        {
            Player.velocity = _dashVelocity;
            Player.gravity = 0f;
            Player.maxFallSpeed = 35f;
        }
    }

     public override void PostUpdate()
    {
        if (WhipCrackExplosionCooldown > 0)
            WhipCrackExplosionCooldown--;
    }

    private void UpdateTether()
    {
        if (_tetheredNpc < 0)
            return;

        NPC npc = Main.npc[_tetheredNpc];
        if (!npc.active || npc.dontTakeDamage || Player.dead || !Player.active
            || Vector2.DistanceSquared(Player.MountedCenter, npc.Center) > MaxTetherDistancePx * MaxTetherDistancePx)
        {
            ClearTether();
            return;
        }

        _tetherTicks--;
        if (_tetherTicks <= 0)
        {
            ClearTether();
            return;
        }

        // Периодический тик кровотечения по привязи раз в 0.5 секунды
        if (_tetherTicks % 30 == 0 && Player.whoAmI == Main.myPlayer)
        {
            int dot = Math.Max(1, (int)(Player.GetTotalDamage<OccultDamageClass>().ApplyTo(32f)));
            Player.ApplyDamageToNPC(npc, dot, 0f, Player.direction, crit: false, ModContent.GetInstance<OccultDamageClass>());
        }

        if (!Main.dedServ && Main.rand.NextBool(3))
        {
            float t = Main.rand.NextFloat(0.15f, 0.85f);
            Vector2 pos = Vector2.Lerp(Player.MountedCenter, npc.Center, t);
            ParticleSystem.Spawn(
                ParticlePresets.AbyssAsh,
                pos,
                (Player.MountedCenter - npc.Center).SafeNormalize(Vector2.Zero) * 2.4f + Main.rand.NextVector2Circular(0.6f, 0.6f),
                scaleMult: 0.7f,
                lifetimeOverride: 18
            );
        }
    }

    private void UpdateBloodRushDash()
    {
        if (_dashTicks <= 0)
            return;

        _dashTicks--;
        Player.immune = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 12);

        if (!Main.dedServ)
        {
            float dashRot = _dashVelocity.ToRotation();
            _dashAfterimages.Record(
                worldPos: Player.MountedCenter,
                rotation: dashRot,
                scale: new Vector2(1.15f, 1.0f),
                effects: Player.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None,
                minIntervalSeconds: 0.016f
            );

            ParticleSystem.Spawn(
                ParticlePresets.CrimsonNeedle,
                Player.MountedCenter + Main.rand.NextVector2Circular(10f, 10f),
                -_dashVelocity * 0.25f,
                scaleMult: 0.9f,
                lifetimeOverride: 14
            );
        }

        // Проверяем пересечение с привязанным врагом во время рывка
        if (!_dashHitDealt && _tetheredNpc >= 0 && Main.npc[_tetheredNpc].active)
        {
            NPC target = Main.npc[_tetheredNpc];
            Rectangle dashBox = Utils.CenteredRectangle(Player.MountedCenter, new Vector2(68f, 68f));
            if (dashBox.Intersects(target.Hitbox))
            {
                _dashHitDealt = true;
                ExecuteSeverRupture(target);
            }
        }

        if (_dashTicks == 0)
        {
            // Плавное торможение после пролёта сквозь врага
            Player.velocity *= 0.42f;
        }
    }

    private void ExecuteSeverRupture(NPC target)
    {
        if (Player.whoAmI == Main.myPlayer)
        {
            int severDamage = Math.Max(1, (int)(Player.GetTotalDamage<OccultDamageClass>().ApplyTo(_dashBaseDamage * 2.35f)));
            Player.ApplyDamageToNPC(
                target,
                severDamage,
                knockback: 8f,
                direction: Player.direction,
                crit: true,
                damageType: ModContent.GetInstance<OccultDamageClass>()
            );
        }

        // Открываем пространственный разлом прямо в точке разрыва артерии
        _riftWorldPos = target.Center;
        _riftRotation = _dashVelocity.ToRotation();
        _riftTicks = 55;
        _riftSeed = Main.rand.NextFloat(1f, 50f);

        ClearTether();

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath13 with { Pitch = -0.25f, Volume = 0.95f }, target.Center);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, target.Center, 22, 6f, 16f, 1.0f, 1.5f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, target.Center, 8, 3f, 9f, 0.9f, 1.3f);
            ScreenPostProcessSystem.RequestFocusWarp(target.Center, strength: 0.42f, powerScale: 0.16f, maxRadius: 0.22f, chroma: 0.34f);
        }
    }

    private void ClearTether()
    {
        _tetheredNpc = -1;
        _tetherTicks = 0;
    }

    public void DrawWorldEffects(SpriteBatch sb)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Color voidBlack = new(10, 1, 4);
        Color crimson = new(235, 22, 52);
        Color core = new(255, 200, 210);

        // 1. Пространственный разлом AbyssWindow.fx после Blood-Rush разрыва
        if (_riftTicks > 0)
        {
            float life = 1f - (_riftTicks / 55f);
            float open = life < 0.2f
                ? MathHelper.SmoothStep(0f, 1f, life / 0.2f)
                : MathF.Pow(1f - (life - 0.2f) / 0.8f, 1.25f);

            EffectDrawing.DrawDimensionalTear(
                worldCenter: _riftWorldPos,
                rotation: _riftRotation,
                lengthPx: 190f,
                widthPx: 68f,
                openProgress: open,
                seed: _riftSeed,
                abyssColor: new Color(8, 0, 14),
                nebulaColor: new Color(180, 14, 42),
                rimColor: crimson,
                intensity: 1.15f
            );
        }

        // 2. Каскад остаточных фантомов игрока во время рывка (AfterimageBuffer)
        Texture2D dashBlade = EffectDrawing.SoftSharpDiamond;
        _dashAfterimages.Draw(
            sb: sb,
            texture: dashBlade,
            origin: dashBlade.Size() * 0.5f,
            darkColor: voidBlack,
            primaryColor: crimson,
            coreColor: Color.White,
            maxAgeSeconds: 0.26f,
            opacity: 0.92f,
            chromaSpreadPx: 5.5f
        );

        // 3. Активная артериальная привязь между игроком и врагом
        if (HasActiveTether && Main.npc[_tetheredNpc].active)
        {
            NPC target = Main.npc[_tetheredNpc];
            float pulse = EffectDrawing.EvaluateHeartbeatPulse(time, 1.85f);
            float expireFade = Math.Clamp(_tetherTicks / 25f, 0f, 1f);

            Span<Vector2> veinPoints = stackalloc Vector2[16];
            Vector2 start = Player.MountedCenter;
            Vector2 end = target.Center;
            float dist = Vector2.Distance(start, end);
            float sag = Math.Clamp(dist * 0.14f, 8f, 36f);

            for (int i = 0; i < veinPoints.Length; i++)
            {
                float t = i / (float)(veinPoints.Length - 1);
                veinPoints[i] = EffectDrawing.EvaluateVoidTetherPoint(start, end, t, time * 1.4f, sag);
            }

            // Живая артериальная лента (ScrollRibbon.fx)
            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: veinPoints,
                maxWidthPx: (12f + 4.5f * pulse) * expireFade,
                darkColor: voidBlack,
                primaryColor: crimson,
                coreColor: core,
                scrollSpeed: 2.6f,
                turbulence: 0.75f,
                opacity: 0.92f * expireFade,
                taperStart: true,
                taperEnd: true
            );

            // Оккультные глифы вокруг привязанной цели
            EffectDrawing.DrawOrbitingHellGlyphs(
                sb: sb,
                centerScreen: target.Center - Main.screenPosition,
                radiusPx: Math.Max(28f, target.width * 0.65f),
                time: time * 1.6f,
                opacity: 0.85f * expireFade,
                darkColor: voidBlack,
                crimsonColor: crimson
            );
        }
    }
}

public sealed class VeinsplitterVisualSystem : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead && p.TryGetModPlayer(out VeinsplitterPlayer vp))
                vp.DrawWorldEffects(sb);
        }

        sb.End();
    }
}
#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? SanguineSlash25DShader =>
        GetShader("helluvia01/Content/Effects/SanguineSlash25D");

    public static Effect? SanguineBloodCanopyShader =>
        GetShader("helluvia01/Content/Effects/SanguineBloodCanopy");

    public static Effect? SanguineBloodShieldShader =>
        GetShader("helluvia01/Content/Effects/SanguineBloodShield");

    public static Effect? SanguineBloodCocoonShader =>
        GetShader("helluvia01/Content/Effects/SanguineBloodCocoon");

    public static Effect? SanguineBloodConeShader =>
        GetShader("helluvia01/Content/Effects/SanguineBloodCone");

    public static readonly ParticleSystemStyle SanguineMonolithShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 0, 2),
        MainColor = new Color(68, 4, 10),
        CoreColor = new Color(156, 12, 18),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle SanguineMonolithOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(6, 0, 2),
        MainColor = new Color(122, 6, 12),
        CoreColor = new Color(216, 46, 52),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle SanguineMonolithNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(5, 0, 2),
        MainColor = new Color(132, 6, 14),
        CoreColor = new Color(224, 52, 58),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 7.0f
    };

    /// <summary>
    /// Рисует вязкий кровавый 2.5D/3D-шлейф SanguineSlash25D.fx (со сгустками и влажными бликами, без дрейфа)!
    /// </summary>
    public static void DrawSanguineSlash25D(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float heat01,
        float seed,
        float detailScale = 1.15f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color clotBlack = new(5, 0, 2);
        Color venousDark = new(38, 2, 6);
        Color arterialRed = new(132, 6, 12);
        Color wetSpec = new(222, 46, 52);

        Effect? fx = SanguineSlash25DShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.55f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(detailScale, 0.9f, 2.2f));
            fx.Parameters["uHeat"]?.SetValue(Math.Clamp(heat01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uClotBlack"]?.SetValue(clotBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterialRed"]?.SetValue(arterialRed.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.85f, heat01, seed,
            clotBlack, arterialRed, wetSpec, transformMatrix
        );
    }

    /// <summary>
    /// Рисует мощный изогнутый живой Кровавый Щит перед игроком (SanguineBloodShield.fx)!
    /// </summary>
    public static void DrawSanguineBloodShield(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float fill01,
        float impact01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        Color clotBlack = new(5, 0, 2);
        Color venousDark = new(38, 2, 6);
        Color arterialRed = new(134, 6, 12);
        Color wetSpec = new(224, 48, 54);

        Effect? fx = SanguineBloodShieldShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uFill"]?.SetValue(Math.Clamp(fill01, 0f, 1f));
            fx.Parameters["uImpact"]?.SetValue(Math.Clamp(impact01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uClotBlack"]?.SetValue(clotBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterialRed"]?.SetValue(arterialRed.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawSanguineSlash25D(sb, worldCenter, heightPx * 0.5f, rotation, 1, 2.2f, rotation, 0.9f, opacity, 0.95f, seed, 1.1f, transformMatrix);
    }

    /// <summary>
    /// Рисует живой Кровавый Кокон и сферу взрыва при смертельном спасении (SanguineBloodCocoon.fx)!
    /// </summary>
    public static void DrawSanguineBloodCocoon(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float progress01,
        float burst01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color clotBlack = new(5, 0, 2);
        Color venousDark = new(38, 2, 6);
        Color arterialRed = new(132, 6, 12);
        Color wetSpec = new(220, 44, 50);

        Effect? fx = SanguineBloodCocoonShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uBurst"]?.SetValue(Math.Clamp(burst01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uClotBlack"]?.SetValue(clotBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterialRed"]?.SetValue(arterialRed.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(arterialRed, opacity * 0.80f),
            rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует гигантский полноэкранный кровавый конус выпада (SanguineBloodCone.fx, 60-80% шаг комбо)!
    /// </summary>
    public static void DrawSanguineBloodCone(
        SpriteBatch sb,
        Vector2 originWorld,
        float rotation,
        float lengthPx,
        float coneHalfAngleRad,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 24f)
            return;

        Color clotBlack = new(5, 0, 2);
        Color venousDark = new(38, 2, 6);
        Color arterialRed = new(134, 6, 12);
        Color wetSpec = new(224, 48, 54);

        float widthPx = lengthPx * 1.06f;
        float heightPx = lengthPx * MathF.Max(0.80f, MathF.Sin(Math.Clamp(coneHalfAngleRad, 0.24f, 1.15f)) * 2.15f);
        Vector2 centerWorld = originWorld + rotation.ToRotationVector2() * (lengthPx * 0.48f);

        Effect? fx = SanguineBloodConeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uConeHalfAngle"]?.SetValue(Math.Clamp(coneHalfAngleRad, 0.22f, 1.15f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uClotBlack"]?.SetValue(clotBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterialRed"]?.SetValue(arterialRed.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawLiquidElementArc(sb, centerWorld, rotation, lengthPx, heightPx * 0.42f, opacity, seed, clotBlack, arterialRed, wetSpec, 14f, 1.2f, 0.85f, transformMatrix);
    }
}

/// <summary>
/// Затухающие после-шлейфы Sanguine Monolith — строго зафиксированы на месте разреза (ZERO смещения/дрейфа)!
/// </summary>
public sealed class SanguineMonolithAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public float RadiusPx;
        public float Angle;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float Heat;
        public float DetailScale;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int SlashCap = 36;
    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static int _slashCur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.86f,
        float heat = 0.85f,
        float detailScale = 1.15f,
        int maxAge = 16)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _slashes[_slashCur] = new SlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Heat = Math.Clamp(heat, 0f, 1f),
            DetailScale = detailScale,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public override void OnWorldUnload() => Array.Clear(_slashes, 0, _slashes.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++)
            if (_slashes[i].Active) any = true;
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.30f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawSanguineSlash25D(
                sb, s.PivotWorld, s.RadiusPx,
                s.Angle, s.SwingDir, s.ArcLength, s.EllipseRot, s.ScaleY,
                op, s.Heat * (1f - 0.35f * p), s.Seed, s.DetailScale
            );
        }

        sb.End();
    }
}

/// <summary>
/// Экранная система крови Sanguine Monolith:
/// 1) Сгустки и капли крови от ударов и убийств взлетают вверх к верхнему краю экрана;
/// 2) Верхняя часть экрана заполняется живой колышущейся кровью (SanguineBloodFluid.fx Mode 0)
///    с тёмными сгустками, влажными бликами и свисающими каплями;
/// 3) При смертельном уроне (>50% крови) вся висящая сверху кровь втягивается прямо в игрока на 1 сек,
///    а затем с взрывом разлетается во все стороны!
/// </summary>
public sealed class SanguineBloodOverheadSystem : ModSystem
{
    private enum DropKind : byte
    {
        RisingToCeiling = 0,
        FallingTeardrop = 1,
        CreepingStreak = 2,
        PullingToPlayer = 3,
        ExplodingOut = 4
    }

    private struct ScreenBloodDrop
    {
        public bool Active;
        public DropKind Kind;
        public Vector2 ScreenPos;
        public Vector2 OriginPos;
        public Vector2 Vel;
        public float SizePx;
        public int HangTicks;
        public bool IsDarkClot;
        public int Age;
        public int MaxAge;
    }

    private const int DropCap = 280;
    private static readonly ScreenBloodDrop[] _drops = new ScreenBloodDrop[DropCap];
    private static int _dropCur;
    private static float _visualFill01;
    private static float _canopySplashPulse;

    public static void EmitRisingBlood(Vector2 worldOrigin, int count, bool heavyClots = false)
    {
        if (Main.dedServ || count <= 0)
            return;

        Vector2 screenPt = Vector2.Transform(worldOrigin - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        for (int i = 0; i < count; i++)
        {
            float spreadX = Main.rand.NextFloat(-7.5f, 7.5f);
            float upY = Main.rand.NextFloat(-16.5f, -9.5f);
            _drops[_dropCur] = new ScreenBloodDrop
            {
                Active = true,
                Kind = DropKind.RisingToCeiling,
                ScreenPos = screenPt + Main.rand.NextVector2Circular(18f, 18f),
                OriginPos = screenPt,
                Vel = new Vector2(spreadX, upY),
                SizePx = heavyClots ? Main.rand.NextFloat(10f, 22f) : Main.rand.NextFloat(7f, 16f),
                HangTicks = 0,
                IsDarkClot = Main.rand.NextBool(2),
                Age = 0,
                MaxAge = 75
            };
            _dropCur = (_dropCur + 1) % DropCap;
        }
    }

    public static void TriggerOverheadPullToPlayer(Vector2 playerScreenPos, int streamCount = 64)
    {
        if (Main.dedServ)
            return;

        _canopySplashPulse = 1.0f;
        for (int i = 0; i < streamCount; i++)
        {
            float sx = Main.rand.NextFloat(0f, Main.screenWidth);
            float sy = Main.rand.NextFloat(4f, MathF.Max(26f, Main.screenHeight * 0.14f * MathF.Max(0.35f, _visualFill01)));
            Vector2 start = new(sx, sy);
            Vector2 dir = (playerScreenPos - start).SafeNormalize(Vector2.UnitY);

            _drops[_dropCur] = new ScreenBloodDrop
            {
                Active = true,
                Kind = DropKind.PullingToPlayer,
                ScreenPos = start,
                OriginPos = start,
                Vel = dir * Main.rand.NextFloat(10f, 18f) + Main.rand.NextVector2Circular(3.5f, 3.5f),
                SizePx = Main.rand.NextFloat(12f, 26f),
                HangTicks = 0,
                IsDarkClot = i % 2 == 0,
                Age = 0,
                MaxAge = 58
            };
            _dropCur = (_dropCur + 1) % DropCap;
        }
    }

    public static void TriggerCocoonBloodExplosion(Vector2 playerScreenPos)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 76; i++)
        {
            float ang = (i / 76f) * MathHelper.TwoPi + Main.rand.NextFloat(-0.08f, 0.08f);
            float spd = Main.rand.NextFloat(14f, 34f);
            _drops[_dropCur] = new ScreenBloodDrop
            {
                Active = true,
                Kind = DropKind.ExplodingOut,
                ScreenPos = playerScreenPos + Main.rand.NextVector2Circular(14f, 14f),
                OriginPos = playerScreenPos,
                Vel = ang.ToRotationVector2() * spd,
                SizePx = Main.rand.NextFloat(11f, 25f),
                HangTicks = 0,
                IsDarkClot = i % 2 == 0,
                Age = 0,
                MaxAge = 46
            };
            _dropCur = (_dropCur + 1) % DropCap;
        }
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_drops, 0, _drops.Length);
        _visualFill01 = 0f;
        _canopySplashPulse = 0f;
    }

    private static void SpawnCeilingFallingDrop(bool heavy)
    {
        float sx = Main.rand.NextFloat(16f, Main.screenWidth - 16f);
        float sy = Main.rand.NextFloat(8f, MathF.Max(18f, Main.screenHeight * 0.11f * _visualFill01));
        _drops[_dropCur] = new ScreenBloodDrop
        {
            Active = true,
            Kind = DropKind.FallingTeardrop,
            ScreenPos = new Vector2(sx, sy),
            OriginPos = new Vector2(sx, sy),
            Vel = new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), heavy ? Main.rand.NextFloat(0.6f, 1.4f) : Main.rand.NextFloat(1.8f, 3.6f)),
            SizePx = heavy ? Main.rand.NextFloat(9.5f, 16.5f) : Main.rand.NextFloat(5.5f, 10.5f),
            HangTicks = heavy ? Main.rand.Next(10, 26) : Main.rand.Next(2, 9),
            IsDarkClot = Main.rand.NextBool(3),
            Age = 0,
            MaxAge = heavy ? Main.rand.Next(58, 92) : Main.rand.Next(40, 68)
        };
        _dropCur = (_dropCur + 1) % DropCap;
    }

    private static void SpawnCeilingCreepingStreak()
    {
        float sx = Main.rand.NextFloat(24f, Main.screenWidth - 24f);
        float sy = Main.rand.NextFloat(6f, MathF.Max(16f, Main.screenHeight * 0.08f * _visualFill01));
        _drops[_dropCur] = new ScreenBloodDrop
        {
            Active = true,
            Kind = DropKind.CreepingStreak,
            ScreenPos = new Vector2(sx, sy),
            OriginPos = new Vector2(sx, MathF.Max(0f, sy - 10f)),
            Vel = new Vector2(Main.rand.NextFloat(-0.08f, 0.08f), Main.rand.NextFloat(0.95f, 2.45f)),
            SizePx = Main.rand.NextFloat(5.5f, 10.5f),
            HangTicks = 0,
            IsDarkClot = Main.rand.NextBool(3),
            Age = 0,
            MaxAge = Main.rand.Next(85, 145)
        };
        _dropCur = (_dropCur + 1) % DropCap;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        Player lp = Main.LocalPlayer;
        bool holding = lp != null && lp.active && !lp.dead && lp.HeldItem.type == ModContent.ItemType<SanguineMonolith>();
        float targetFill = 0f;
        bool cocoonPulling = false;
        Vector2 playerScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);

        if (lp != null && lp.active)
        {
            var sp = lp.GetModPlayer<SanguineMonolithPlayer>();
            cocoonPulling = sp.IsInBloodCocoon;
            targetFill = (holding && !cocoonPulling) ? (sp.BloodPercent / 100f) : 0f;
            playerScreen = Vector2.Transform(lp.MountedCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);

            // Насыщенный, живой поток капель и медленных стеканий с верхнего края экрана!
            if (holding && !cocoonPulling && _visualFill01 > 0.05f)
            {
                int dropInterval = Math.Max(2, (int)MathHelper.Lerp(10f, 2f, _visualFill01));
                if (Main.GameUpdateCount % (uint)dropInterval == 0)
                {
                    SpawnCeilingFallingDrop(heavy: Main.rand.NextBool(3));
                    if (_visualFill01 > 0.55f && Main.rand.NextBool(2))
                        SpawnCeilingFallingDrop(heavy: false);
                }

                int streakInterval = Math.Max(8, (int)MathHelper.Lerp(32f, 9f, _visualFill01));
                if (Main.GameUpdateCount % (uint)streakInterval == 0)
                    SpawnCeilingCreepingStreak();
            }
        }

        _visualFill01 = MathHelper.Lerp(_visualFill01, targetFill, cocoonPulling ? 0.14f : 0.08f);
        if (_visualFill01 < 0.002f && targetFill <= 0f)
            _visualFill01 = 0f;
        if (_canopySplashPulse > 0f)
            _canopySplashPulse = MathF.Max(0f, _canopySplashPulse - 0.06f);

        for (int i = 0; i < DropCap; i++)
        {
            if (!_drops[i].Active) continue;
            _drops[i].Age++;

            switch (_drops[i].Kind)
            {
                case DropKind.PullingToPlayer:
                {
                    Vector2 toP = playerScreen - _drops[i].ScreenPos;
                    float d = toP.Length();
                    if (d < 22f)
                    {
                        _drops[i].Active = false;
                        continue;
                    }
                    _drops[i].Vel = Vector2.Lerp(_drops[i].Vel, (toP / d) * 24f, 0.18f);
                    _drops[i].ScreenPos += _drops[i].Vel;
                    break;
                }
                case DropKind.ExplodingOut:
                {
                    _drops[i].ScreenPos += _drops[i].Vel;
                    _drops[i].Vel = new Vector2(_drops[i].Vel.X * 0.96f, _drops[i].Vel.Y * 0.96f + 0.30f);
                    break;
                }
                case DropKind.FallingTeardrop:
                {
                    // Сначала капля слегка набухает и натягивается, затем отрывается и ускоряется вниз!
                    if (_drops[i].Age < _drops[i].HangTicks)
                    {
                        _drops[i].ScreenPos.Y += 0.25f;
                    }
                    else
                    {
                        _drops[i].Vel.Y = MathF.Min(15.5f, _drops[i].Vel.Y + 0.34f);
                        _drops[i].ScreenPos += _drops[i].Vel;
                    }
                    break;
                }
                case DropKind.CreepingStreak:
                {
                    // Медленное вязкое стекание тонкой струйкой с микро-изгибом!
                    float sway = MathF.Sin(_drops[i].Age * 0.14f + _drops[i].OriginPos.X * 0.05f) * 0.22f;
                    _drops[i].ScreenPos += new Vector2(_drops[i].Vel.X + sway, _drops[i].Vel.Y);
                    _drops[i].Vel.Y *= 0.992f;
                    break;
                }
                default:
                {
                    // Взлёт сгустков и капель крови вверх к верхнему краю экрана!
                    _drops[i].Vel = new Vector2(_drops[i].Vel.X * 0.95f, _drops[i].Vel.Y - 0.52f);
                    _drops[i].ScreenPos += _drops[i].Vel;
                    if (_drops[i].ScreenPos.Y <= Main.screenHeight * 0.045f * MathF.Max(0.25f, _visualFill01))
                    {
                        _canopySplashPulse = MathF.Min(1f, _canopySplashPulse + 0.14f);
                        _drops[i].Active = false;
                        continue;
                    }
                    break;
                }
            }

            if (_drops[i].Age >= _drops[i].MaxAge || _drops[i].ScreenPos.Y > Main.screenHeight + 40f)
                _drops[i].Active = false;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Sanguine Overhead Blood Canopy",
            delegate
            {
                DrawOverheadBlood(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawOverheadBlood(SpriteBatch sb)
    {
        bool anyDrop = false;
        for (int i = 0; i < DropCap && !anyDrop; i++)
            if (_drops[i].Active) anyDrop = true;

        if (_visualFill01 <= 0.004f && !anyDrop)
            return;

        // 1. Зловещая тёмная живая кровь со стеканиями вдоль верхнего края экрана (SanguineBloodCanopy.fx)!
        if (_visualFill01 > 0.004f)
        {
            Effect? fx = EffectDrawing.SanguineBloodCanopyShader;
            // Базовый потолок занимает лишь ~2–5%, а редкие длинные стекания красиво тянутся до ~15% экрана!
            int canopyH = Math.Max(78, (int)(Main.screenHeight * 0.165f));
            Rectangle topRect = new(0, 0, Main.screenWidth, canopyH);

            if (fx != null)
            {
                Color clotBlack = new(5, 0, 2);
                Color venousDark = new(38, 2, 6);
                Color arterialRed = new(126, 5, 11);
                Color wetSpec = new(218, 42, 48);

                fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
                fx.Parameters["uOpacity"]?.SetValue(0.96f);
                fx.Parameters["uFill"]?.SetValue(_visualFill01);
                fx.Parameters["uImpact"]?.SetValue(_canopySplashPulse);
                fx.Parameters["uAspect"]?.SetValue(Main.screenWidth / (float)canopyH);
                fx.Parameters["uSeed"]?.SetValue(3.7f);
                fx.Parameters["uClotBlack"]?.SetValue(clotBlack.ToVector3());
                fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
                fx.Parameters["uArterialRed"]?.SetValue(arterialRed.ToVector3());
                fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

                sb.End();
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, Matrix.Identity);
                sb.Draw(TextureAssets.MagicPixel.Value, topRect, Color.White);
                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            }
        }

        // 2. Зловещие тёмно-багровые падающие капли, вязкие стекания и взлетающие сгустки!
        if (anyDrop)
        {
            Texture2D orb = EffectDrawing.SoftBloomCircle;
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Color pitchClot = new(14, 1, 4);
            Color darkBlood = new(106, 5, 11);
            Color wetGlint = new(226, 56, 62);

            for (int i = 0; i < DropCap; i++)
            {
                ref readonly ScreenBloodDrop d = ref _drops[i];
                if (!d.Active) continue;
                float fade = Math.Clamp((d.MaxAge - d.Age) / 14f, 0f, 1f);
                Color body = d.IsDarkClot ? pitchClot : darkBlood;

                if (d.Kind == DropKind.CreepingStreak)
                {
                    // Длинная тонкая струйка стекающей крови от потолка до набухшей капли на конце!
                    Vector2 delta = d.ScreenPos - d.OriginPos;
                    float len = delta.Length();
                    if (len > 4f)
                    {
                        float rotS = delta.ToRotation();
                        Vector2 mid = Vector2.Lerp(d.OriginPos, d.ScreenPos, 0.5f);
                        sb.Draw(ribbon, mid, null, EffectDrawing.Surface(pitchClot, 0.88f * fade), rotS, ribbon.Size() * 0.5f, new Vector2(len / ribbon.Width, (d.SizePx * 0.65f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, mid, null, EffectDrawing.Surface(darkBlood, 0.82f * fade), rotS, ribbon.Size() * 0.5f, new Vector2(len / ribbon.Width, (d.SizePx * 0.36f) / ribbon.Height), SpriteEffects.None, 0f);
                    }

                    // Набухшая тёмная капля на острие стекания с рубиновым влажным бликом
                    sb.Draw(orb, d.ScreenPos, null, EffectDrawing.Surface(pitchClot, 0.96f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 1.45f) / orb.Width, SpriteEffects.None, 0f);
                    sb.Draw(orb, d.ScreenPos, null, EffectDrawing.Surface(darkBlood, 0.94f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 1.12f) / orb.Width, SpriteEffects.None, 0f);
                    sb.Draw(orb, d.ScreenPos + new Vector2(-1.5f, -1.5f), null, EffectDrawing.Emission(wetGlint, 0.68f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 0.45f) / orb.Width, SpriteEffects.None, 0f);
                    continue;
                }

                if (d.Kind == DropKind.FallingTeardrop)
                {
                    bool hanging = d.Age < d.HangTicks;
                    float rotD = MathHelper.PiOver2;
                    float stretchD = hanging ? 1.35f : Math.Clamp(1.5f + d.Vel.Y * 0.22f, 1.5f, 4.4f);

                    // Тонкий тянущийся хвост позади оторвавшейся капли
                    if (!hanging)
                    {
                        sb.Draw(diamond, d.ScreenPos - new Vector2(0f, d.SizePx * stretchD * 0.32f), null, EffectDrawing.Surface(pitchClot, 0.82f * fade), rotD, diamond.Size() * 0.5f, new Vector2((d.SizePx * stretchD) / diamond.Width, (d.SizePx * 0.65f) / diamond.Height), SpriteEffects.None, 0f);
                    }
                    // Сама тёмная округлая капля крови с чёрной окантовкой и алым бликом
                    sb.Draw(orb, d.ScreenPos, null, EffectDrawing.Surface(pitchClot, 0.96f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 1.38f) / orb.Width, SpriteEffects.None, 0f);
                    sb.Draw(orb, d.ScreenPos, null, EffectDrawing.Surface(body, 0.95f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 1.05f) / orb.Width, SpriteEffects.None, 0f);
                    sb.Draw(orb, d.ScreenPos + new Vector2(-1.4f, -1.4f), null, EffectDrawing.Emission(wetGlint, 0.65f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 0.40f) / orb.Width, SpriteEffects.None, 0f);
                    continue;
                }

                // Взлетающие / стягивающиеся / разлетающиеся сгустки крови
                float rot = d.Vel.LengthSquared() > 0.25f ? d.Vel.ToRotation() : MathHelper.PiOver2;
                float stretch = Math.Clamp(1.0f + d.Vel.Length() * 0.08f, 1.0f, 3.2f);
                sb.Draw(diamond, d.ScreenPos, null, EffectDrawing.Surface(pitchClot, 0.96f * fade), rot, diamond.Size() * 0.5f, new Vector2((d.SizePx * stretch * 1.18f) / diamond.Width, (d.SizePx * 1.18f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, d.ScreenPos, null, EffectDrawing.Surface(body, 0.94f * fade), rot, diamond.Size() * 0.5f, new Vector2((d.SizePx * stretch) / diamond.Width, d.SizePx / diamond.Height), SpriteEffects.None, 0f);
                if (!d.IsDarkClot)
                    sb.Draw(orb, d.ScreenPos - new Vector2(1.5f, 1.5f), null, EffectDrawing.Emission(wetGlint, 0.58f * fade), 0f, orb.Size() * 0.5f, (d.SizePx * 0.42f) / orb.Width, SpriteEffects.None, 0f);
            }
        }
    }
}

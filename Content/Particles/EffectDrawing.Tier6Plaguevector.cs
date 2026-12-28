#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? PlagueConeStrikeShader =>
        GetShader("helluvia01/Content/Effects/PlagueConeStrike");

    public static Effect? PlagueCyberDashShader =>
        GetShader("helluvia01/Content/Effects/PlagueCyberDash");

    public static Effect? PlagueTeleportMatrixShader =>
        GetShader("helluvia01/Content/Effects/PlagueTeleportMatrix");

    public static Effect? PlagueSciScanGridShader =>
        GetShader("helluvia01/Content/Effects/PlagueSciScanGrid");

    public static readonly ParticleSystemStyle PlagueHexSparkParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 18, 12),
        MainColor = new Color(115, 255, 52),
        CoreColor = new Color(230, 255, 198),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle PlagueVenomNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 22, 14),
        MainColor = new Color(122, 255, 56),
        CoreColor = new Color(238, 255, 210),
        Lifetime = 15,
        Drag = 0.89f,
        StretchBySpeed = 6.8f
    };

    public static readonly ParticleSystemStyle PlagueDigitalGlitchParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 28, 22),
        MainColor = new Color(64, 245, 168),
        CoreColor = new Color(210, 255, 232),
        AlignToVelocity = true,
        BloomHalo = false,
        Lifetime = 18,
        Drag = 0.91f
    };

    /// <summary>
    /// Рисует мощный технологично-ядовитый конус удара PlagueConeStrike.fx (ЛКМ и ПКМ-бэкстаб)!
    /// </summary>
    public static void DrawPlagueConeStrike(
        SpriteBatch sb,
        Vector2 originWorld,
        float rotation,
        float lengthPx,
        float coneHalfAngleRad,
        float progress01,
        float opacity,
        float intensity01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 20f)
            return;

        Color darkObs = new(6, 14, 10);
        Color plagueGrn = new(118, 255, 48);
        Color acidCore = new(235, 255, 196);
        Color techCyan = new(68, 248, 182);

        float widthPx = lengthPx * 1.06f;
        float heightPx = lengthPx * MathF.Max(0.75f, MathF.Sin(Math.Clamp(coneHalfAngleRad, 0.22f, 1.15f)) * 2.15f);
        Vector2 centerWorld = originWorld + rotation.ToRotationVector2() * (lengthPx * 0.48f);

        Effect? fx = PlagueConeStrikeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uConeHalfAngle"]?.SetValue(Math.Clamp(coneHalfAngleRad, 0.20f, 1.15f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkObsidian"]?.SetValue(darkObs.ToVector3());
            fx.Parameters["uPlagueGreen"]?.SetValue(plagueGrn.ToVector3());
            fx.Parameters["uAcidCore"]?.SetValue(acidCore.ToVector3());
            fx.Parameters["uTechCyan"]?.SetValue(techCyan.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawLiquidElementArc(sb, centerWorld, rotation, lengthPx, heightPx * 0.42f, opacity, seed, darkObs, plagueGrn, acidCore, 14f, 1.2f, 0.85f, transformMatrix);
    }

    /// <summary>
    /// Рисует кибер-ядовитый скоростной тоннель с шевронами (PlagueCyberDash.fx) для прямых телепорт-импульсов!
    /// </summary>
    public static void DrawPlagueCyberDash(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float widthPx,
        float opacity,
        float age01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = endWorld - startWorld;
        float len = delta.Length();
        if (len < 12f)
            return;

        float rot = delta.ToRotation();
        Vector2 mid = Vector2.Lerp(startWorld, endWorld, 0.5f);

        Color darkObs = new(6, 16, 12);
        Color plagueGrn = new(118, 255, 50);
        Color acidCore = new(235, 255, 204);

        Effect? fx = PlagueCyberDashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uAge01"]?.SetValue(Math.Clamp(age01, 0f, 1f));
            fx.Parameters["uLengthPx"]?.SetValue(len);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkObsidian"]?.SetValue(darkObs.ToVector3());
            fx.Parameters["uPlagueGreen"]?.SetValue(plagueGrn.ToVector3());
            fx.Parameters["uAcidCore"]?.SetValue(acidCore.ToVector3());

            DrawShaderQuad(sb, fx, mid, rot, len * 1.06f, widthPx, transformMatrix);
            return;
        }

        DrawLiquidElementArc(sb, mid, rot, len, widthPx * 0.65f, opacity, seed, darkObs, plagueGrn, acidCore, 14f, 1.15f, 0.7f, transformMatrix);
    }

    /// <summary>
    /// Рисует тактическую гекс-матрицу телепорта, фазового спасения или детонации ракеты (PlagueTeleportMatrix.fx)!
    /// </summary>
    public static void DrawPlagueTeleportMatrix(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float progress01,
        float opacity,
        float mode,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 10f)
            return;

        Color darkObs = new(6, 16, 11);
        Color plagueGrn = new(118, 255, 50);
        Color acidCore = new(238, 255, 208);
        Color hazardYel = new(232, 224, 58);

        Effect? fx = PlagueTeleportMatrixShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uMode"]?.SetValue(mode);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkObsidian"]?.SetValue(darkObs.ToVector3());
            fx.Parameters["uPlagueGreen"]?.SetValue(plagueGrn.ToVector3());
            fx.Parameters["uAcidCore"]?.SetValue(acidCore.ToVector3());
            fx.Parameters["uHazardYellow"]?.SetValue(hazardYel.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, 0f, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(plagueGrn, opacity * 0.85f),
            0f, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует научную зелёную голографическую скан-сетку позади игрока (PlagueSciScanGrid.fx)!
    /// </summary>
    public static void DrawPlagueSciScanGrid(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f)
            return;

        Color darkObs = new(4, 14, 9);
        Color plagueGrn = new(102, 255, 58);
        Color techCyan = new(64, 245, 178);
        Color acidCore = new(232, 255, 206);

        Effect? fx = PlagueSciScanGridShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkObsidian"]?.SetValue(darkObs.ToVector3());
            fx.Parameters["uPlagueGreen"]?.SetValue(plagueGrn.ToVector3());
            fx.Parameters["uTechCyan"]?.SetValue(techCyan.ToVector3());
            fx.Parameters["uAcidCore"]?.SetValue(acidCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawPlagueTeleportMatrix(sb, worldCenter, MathF.Max(widthPx, heightPx), progress01, opacity * 0.75f, 0f, seed, transformMatrix);
    }
}

/// <summary>
/// Единая система технологично-ядовитых после-эффектов для Plaguevector Stinger:
/// - Идеально гладкие непрерывные слалом-ленты (2-слойный DrawSeamlessTaperedTrailMesh);
/// - Научные зелёные голографические скан-сетки (PlagueSciScanGrid.fx) позади игрока;
/// - Настоящие полупрозрачные кибер-голографические afterimages игрока через Main.PlayerRenderer.DrawPlayer!
/// </summary>
public sealed class PlaguevectorVfxSystem : ModSystem
{
    private struct AfterimageEntry
    {
        public bool Active;
        public int PlayerWhoAmI;
        public Vector2 WorldCenter;
        public int Facing;
        public float StartOpacity;
        public bool IsDecoy;
        public int Age;
        public int MaxAge;
    }

    private sealed class RibbonEntry
    {
        public bool Active;
        public readonly Vector2[] Points = new Vector2[96];
        public int Count;
        public float WidthPx;
        public float StartOpacity;
        public int Age;
        public int MaxAge;
    }

    private struct ScanGridEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float WidthPx;
        public float HeightPx;
        public float Rotation;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct DashSegEntry
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float WidthPx;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct PortalEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float StartDiam;
        public float EndDiam;
        public float Mode;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct ConeEntry
    {
        public bool Active;
        public Vector2 OriginWorld;
        public float Rotation;
        public float LengthPx;
        public float HalfAngle;
        public float Intensity;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int AfterimageCap = 36;
    private const int RibbonCap = 8;
    private const int ScanGridCap = 32;
    private const int DashCap = 24;
    private const int PortalCap = 24;
    private const int ConeCap = 18;

    private static readonly AfterimageEntry[] _afterimages = new AfterimageEntry[AfterimageCap];
    private static readonly RibbonEntry[] _ribbons = CreateRibbonPool();
    private static readonly ScanGridEntry[] _scanGrids = new ScanGridEntry[ScanGridCap];
    private static readonly DashSegEntry[] _dashes = new DashSegEntry[DashCap];
    private static readonly PortalEntry[] _portals = new PortalEntry[PortalCap];
    private static readonly ConeEntry[] _cones = new ConeEntry[ConeCap];
    private static int _aiCur, _ribCur, _gridCur, _dashCur, _portCur, _coneCur;

    private static readonly Color DarkObsidian = new(6, 18, 12);
    private static readonly Color PlagueGreen = new(112, 255, 52);
    private static readonly Color TechCyan = new(68, 248, 182);
    private static readonly Color AcidCore = new(236, 255, 208);

    private static RibbonEntry[] CreateRibbonPool()
    {
        var arr = new RibbonEntry[RibbonCap];
        for (int i = 0; i < RibbonCap; i++)
            arr[i] = new RibbonEntry();
        return arr;
    }

    public static void EmitAfterimage(Vector2 worldCenter, int facing, float velAngle, float opacity = 0.85f, int maxAge = 20, bool isDecoy = false, int playerWhoAmI = -1)
    {
        if (Main.dedServ)
            return;

        int ownerIdx = playerWhoAmI >= 0 ? playerWhoAmI : Main.myPlayer;
        _afterimages[_aiCur] = new AfterimageEntry
        {
            Active = true,
            PlayerWhoAmI = ownerIdx,
            WorldCenter = worldCenter,
            Facing = facing >= 0 ? 1 : -1,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            IsDecoy = isDecoy,
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _aiCur = (_aiCur + 1) % AfterimageCap;
    }

    /// <summary>
    /// Сохраняет целую гладкую слалом-кривую в пул затухающих непрерывных лент!
    /// </summary>
    public static void EmitSmoothSlalomRibbon(ReadOnlySpan<Vector2> headFirstPoints, float widthPx = 46f, float opacity = 0.94f, int maxAge = 32)
    {
        if (Main.dedServ || headFirstPoints.Length < 3)
            return;

        RibbonEntry slot = _ribbons[_ribCur];
        slot.Active = true;
        int n = Math.Min(headFirstPoints.Length, slot.Points.Length);
        for (int i = 0; i < n; i++)
            slot.Points[i] = headFirstPoints[i];
        slot.Count = n;
        slot.WidthPx = widthPx;
        slot.StartOpacity = Math.Clamp(opacity, 0f, 1f);
        slot.Age = 0;
        slot.MaxAge = Math.Max(10, maxAge);
        _ribCur = (_ribCur + 1) % RibbonCap;
    }

    /// <summary>
    /// Спавнит научную зелёную голографическую скан-сетку позади игрока (PlagueSciScanGrid.fx)!
    /// </summary>
    public static void EmitSciScanGrid(Vector2 centerWorld, float widthPx = 118f, float heightPx = 92f, float rotation = 0f, float opacity = 0.88f, int maxAge = 32)
    {
        if (Main.dedServ)
            return;

        _scanGrids[_gridCur] = new ScanGridEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            WidthPx = widthPx,
            HeightPx = heightPx,
            Rotation = rotation,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _gridCur = (_gridCur + 1) % ScanGridCap;
    }

    public static void EmitCyberDashSegment(Vector2 startWorld, Vector2 endWorld, float widthPx = 72f, float opacity = 0.94f, int maxAge = 24)
    {
        if (Main.dedServ || Vector2.DistanceSquared(startWorld, endWorld) < 100f)
            return;

        _dashes[_dashCur] = new DashSegEntry
        {
            Active = true,
            StartWorld = startWorld,
            EndWorld = endWorld,
            WidthPx = widthPx,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _dashCur = (_dashCur + 1) % DashCap;
    }

    public static void EmitTeleportMatrix(Vector2 centerWorld, float startDiam = 95f, float endDiam = 250f, float mode = 0f, float opacity = 0.98f, int maxAge = 26)
    {
        if (Main.dedServ)
            return;

        _portals[_portCur] = new PortalEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            StartDiam = startDiam,
            EndDiam = endDiam,
            Mode = mode,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _portCur = (_portCur + 1) % PortalCap;
    }

    public static void EmitConeAfterglow(Vector2 originWorld, float rotation, float lengthPx, float halfAngle, float intensity = 0.9f, float opacity = 0.92f, int maxAge = 16)
    {
        if (Main.dedServ)
            return;

        _cones[_coneCur] = new ConeEntry
        {
            Active = true,
            OriginWorld = originWorld,
            Rotation = rotation,
            LengthPx = lengthPx,
            HalfAngle = halfAngle,
            Intensity = Math.Clamp(intensity, 0f, 1f),
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _coneCur = (_coneCur + 1) % ConeCap;
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_afterimages, 0, _afterimages.Length);
        for (int i = 0; i < RibbonCap; i++) _ribbons[i].Active = false;
        Array.Clear(_scanGrids, 0, _scanGrids.Length);
        Array.Clear(_dashes, 0, _dashes.Length);
        Array.Clear(_portals, 0, _portals.Length);
        Array.Clear(_cones, 0, _cones.Length);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!_afterimages[i].Active) continue;
            _afterimages[i].Age++;
            if (_afterimages[i].Age >= _afterimages[i].MaxAge)
                _afterimages[i].Active = false;
        }
        for (int i = 0; i < RibbonCap; i++)
        {
            if (!_ribbons[i].Active) continue;
            _ribbons[i].Age++;
            if (_ribbons[i].Age >= _ribbons[i].MaxAge)
                _ribbons[i].Active = false;
        }
        for (int i = 0; i < ScanGridCap; i++)
        {
            if (!_scanGrids[i].Active) continue;
            _scanGrids[i].Age++;
            if (_scanGrids[i].Age >= _scanGrids[i].MaxAge)
                _scanGrids[i].Active = false;
        }
        for (int i = 0; i < DashCap; i++)
        {
            if (!_dashes[i].Active) continue;
            _dashes[i].Age++;
            if (_dashes[i].Age >= _dashes[i].MaxAge)
                _dashes[i].Active = false;
        }
        for (int i = 0; i < PortalCap; i++)
        {
            if (!_portals[i].Active) continue;
            _portals[i].Age++;
            if (_portals[i].Age >= _portals[i].MaxAge)
                _portals[i].Active = false;
        }
        for (int i = 0; i < ConeCap; i++)
        {
            if (!_cones[i].Active) continue;
            _cones[i].Age++;
            if (_cones[i].Age >= _cones[i].MaxAge)
                _cones[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool anyShader = false;
        bool anyAfterimages = false;
        for (int i = 0; i < AfterimageCap && !anyAfterimages; i++) if (_afterimages[i].Active) anyAfterimages = true;
        for (int i = 0; i < RibbonCap && !anyShader; i++) if (_ribbons[i].Active) anyShader = true;
        for (int i = 0; i < ScanGridCap && !anyShader; i++) if (_scanGrids[i].Active) anyShader = true;
        for (int i = 0; i < DashCap && !anyShader; i++) if (_dashes[i].Active) anyShader = true;
        for (int i = 0; i < PortalCap && !anyShader; i++) if (_portals[i].Active) anyShader = true;
        for (int i = 0; i < ConeCap && !anyShader; i++) if (_cones[i].Active) anyShader = true;

        if (!anyShader && !anyAfterimages)
            return;

        SpriteBatch sb = Main.spriteBatch;

        // =====================================================================
        // ПРОХОД 1 (ПОЗАДИ ПЕРСОНАЖА): Научные зелёные скан-сетки + гладкие ленты слалома!
        // =====================================================================
        if (anyShader)
        {
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );

            // 1. Научные зелёные голографические скан-сетки (PlagueSciScanGrid.fx)
            for (int i = 0; i < ScanGridCap; i++)
            {
                ref readonly ScanGridEntry g = ref _scanGrids[i];
                if (!g.Active) continue;
                float p = Math.Clamp(g.Age / (float)g.MaxAge, 0f, 1f);
                float grow = 0.86f + 0.24f * (1f - MathF.Pow(1f - p, 2f));
                EffectDrawing.DrawPlagueSciScanGrid(
                    sb, g.CenterWorld, g.WidthPx * grow, g.HeightPx * grow,
                    g.Rotation, p, g.StartOpacity, g.Seed
                );
            }

            // 2. Идеально гладкие непрерывные ленты слалом-траектории (2-слойный DrawSeamlessTaperedTrailMesh!)
            for (int i = 0; i < RibbonCap; i++)
            {
                RibbonEntry r = _ribbons[i];
                if (!r.Active || r.Count < 3) continue;
                float p = Math.Clamp(r.Age / (float)r.MaxAge, 0f, 1f);
                float fade = r.StartOpacity * MathF.Pow(1f - p, 1.25f);
                if (fade <= 0.01f) continue;

                // Внешняя тёмно-изумрудная плазменная оболочка
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    sb, r.Points[0], r.Points.AsSpan(1, r.Count - 1),
                    r.WidthPx * (1f - 0.25f * p), DarkObsidian, PlagueGreen, TechCyan, 0.88f * fade, 0.56f
                );
                // Внутренняя яркая кислотно-белая нить траектории
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    sb, r.Points[0], r.Points.AsSpan(1, r.Count - 1),
                    r.WidthPx * 0.34f * (1f - 0.30f * p), PlagueGreen, AcidCore, Color.White, 0.96f * fade, 0.72f
                );
            }

            // 3. Кибер-лучи прямых телепортов (за спину, экстракция >=400px, спасение от смерти)
            for (int i = 0; i < DashCap; i++)
            {
                ref readonly DashSegEntry d = ref _dashes[i];
                if (!d.Active) continue;
                float p = Math.Clamp(d.Age / (float)d.MaxAge, 0f, 1f);
                float op = d.StartOpacity * MathF.Pow(1f - p, 1.18f);
                if (op <= 0.01f) continue;

                EffectDrawing.DrawPlagueCyberDash(sb, d.StartWorld, d.EndWorld, d.WidthPx * (1f - 0.20f * p), op, p, d.Seed);
            }

            sb.End();
        }

        // =====================================================================
        // ПРОХОД 2 (ВНЕ SpriteBatch): Настоящие голографические afterimages игрока!
        // =====================================================================
        if (anyAfterimages)
        {
            for (int i = 0; i < AfterimageCap; i++)
            {
                ref readonly AfterimageEntry a = ref _afterimages[i];
                if (!a.Active) continue;
                if (a.PlayerWhoAmI < 0 || a.PlayerWhoAmI >= Main.maxPlayers) continue;
                Player p = Main.player[a.PlayerWhoAmI];
                if (!p.active || p.dead) continue;

                float prog = Math.Clamp(a.Age / (float)a.MaxAge, 0f, 1f);
                // В Terraria shadow = 0 -> непрозрачный, shadow = 1 -> невидимый!
                float shadowVal = MathHelper.Lerp(a.IsDecoy ? 0.28f : 0.42f, 0.97f, MathF.Pow(prog, 1.15f));
                Vector2 topLeft = a.WorldCenter - p.Size * 0.5f;

                var pp = p.GetModPlayer<PlaguevectorStingerPlayer>();
                int savedDir = p.direction;
                try
                {
                    pp.IsRenderingHoloAfterimage = true;
                    p.direction = a.Facing;
                    Main.PlayerRenderer.DrawPlayer(Main.Camera, p, topLeft, 0f, p.fullRotationOrigin, shadow: shadowVal);
                }
                finally
                {
                    p.direction = savedDir;
                    pp.IsRenderingHoloAfterimage = false;
                }
            }
        }

        // =====================================================================
        // ПРОХОД 3 (ПОВЕРХ AFTERIMAGES): Гекс-порталы телепортов и остаточные конусы!
        // =====================================================================
        if (anyShader)
        {
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );

            for (int i = 0; i < PortalCap; i++)
            {
                ref readonly PortalEntry pt = ref _portals[i];
                if (!pt.Active) continue;
                float p = Math.Clamp(pt.Age / (float)pt.MaxAge, 0f, 1f);
                float diam = MathHelper.Lerp(pt.StartDiam, pt.EndDiam, 1f - MathF.Pow(1f - p, 1.8f));
                EffectDrawing.DrawPlagueTeleportMatrix(sb, pt.CenterWorld, diam, p, pt.StartOpacity, pt.Mode, pt.Seed);
            }

            for (int i = 0; i < ConeCap; i++)
            {
                ref readonly ConeEntry c = ref _cones[i];
                if (!c.Active) continue;
                float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
                float op = c.StartOpacity * MathF.Pow(1f - p, 1.25f);
                if (op <= 0.01f) continue;

                EffectDrawing.DrawPlagueConeStrike(
                    sb, c.OriginWorld, c.Rotation, c.LengthPx * (1f + 0.08f * p),
                    c.HalfAngle, 0.35f + 0.65f * p, op, c.Intensity, c.Seed
                );
            }

            sb.End();
        }
    }
}

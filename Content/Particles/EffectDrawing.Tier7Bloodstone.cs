#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? BloodstoneVortexPortalShader =>
        GetShader("helluvia01/Content/Effects/BloodstoneVortexPortal");

    public static Effect? BloodstonePentagramShader =>
        GetShader("helluvia01/Content/Effects/BloodstonePentagram");

    public static Effect? BloodstoneScytheSlashShader =>
        GetShader("helluvia01/Content/Effects/BloodstoneScytheSlash");

    public static Effect? WeaponGlowRaysShader =>
        GetShader("helluvia01/Content/Effects/WeaponGlowRays");

    /// <summary>
    /// Переиспользуемый рендер мощных объёмных лучей (в стиле s_rays) прямо из _Glow.png маски любого оружия!
    /// Автоматически расширяет квад вокруг геометрического центра текстуры (padScale), чтобы лучи били далеко
    /// за пределы спрайта без обрезания по границам и с идеальным пиксельным совпадением (включая FlipVertically).
    /// </summary>
    public static void DrawWeaponGlowRays(
        SpriteBatch sb,
        Texture2D glowTex,
        Vector2 handWorldPos,
        float drawRotation,
        Vector2 gripOrigin,
        float weaponScale,
        SpriteEffects spriteEffects,
        Vector2 rayOriginNormalized,
        float charge01,
        Color outerColor,
        Color innerColor,
        Color coreColor,
        float padScale = 2.45f,
        float rayLength = 0.62f,
        float rayDensity = 14f,
        float intensity = 1.25f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f || glowTex == null)
            return;

        float c = Math.Clamp(charge01, 0f, 1f);
        Vector2 texCenter = glowTex.Size() * 0.5f;
        // Геометрический центр спрайта в мировых координатах (инвариантен относительно FlipVertically!)
        Vector2 quadCenterWorld = handWorldPos + (texCenter - gripOrigin).RotatedBy(drawRotation) * weaponScale;
        Vector2 screenCenter = quadCenterWorld - Main.screenPosition;

        Effect? fx = WeaponGlowRaysShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(c);
            fx.Parameters["uPadScale"]?.SetValue(Math.Clamp(padScale, 1.0f, 3.6f));
            fx.Parameters["uRayLength"]?.SetValue(MathHelper.Lerp(0.24f, rayLength, c));
            fx.Parameters["uRayDensity"]?.SetValue(rayDensity);
            fx.Parameters["uIntensity"]?.SetValue(MathHelper.Lerp(0.55f, intensity, c));
            fx.Parameters["uRayOrigin"]?.SetValue(rayOriginNormalized);
            fx.Parameters["uOuterColor"]?.SetValue(outerColor.ToVector3());
            fx.Parameters["uInnerColor"]?.SetValue(innerColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, fx, view);
            sb.Draw(glowTex, screenCenter, null, Color.White, drawRotation, texCenter, weaponScale * padScale, spriteEffects, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, view);
            return;
        }

        // Фоллбек до компиляции .fxb: обычные s_rays прямо из точки ядра на оружии
        Vector2 coreLocal = new Vector2(
            rayOriginNormalized.X * glowTex.Width,
            (spriteEffects & SpriteEffects.FlipVertically) != 0
                ? (1f - rayOriginNormalized.Y) * glowTex.Height
                : rayOriginNormalized.Y * glowTex.Height
        );
        Vector2 coreWorld = handWorldPos + (coreLocal - gripOrigin).RotatedBy(drawRotation) * weaponScale;
        DrawSapphireRays(
            sb, coreWorld - Main.screenPosition,
            diameterPx: MathHelper.Lerp(110f, 290f, c),
            rotation: Main.GlobalTimeWrappedHourly * 2.8f,
            outerColor: outerColor, innerColor: innerColor, coreColor: coreColor,
            intensity: 1.15f * c, rayDensity: 1.55f, coreRadius: 0.16f
        );
    }


    public static readonly ParticleSystemStyle BloodstoneMawShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 1, 3),
        MainColor = new Color(148, 12, 22),
        CoreColor = new Color(242, 62, 68),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle BloodstoneArterialOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(12, 1, 4),
        MainColor = new Color(196, 16, 28),
        CoreColor = new Color(255, 134, 140),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle BloodstoneSplatterDropParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 1, 3),
        MainColor = new Color(172, 12, 22),
        CoreColor = new Color(224, 42, 48),
        Lifetime = 19,
        Drag = 0.92f,
        StretchBySpeed = 5.4f
    };

    public static readonly ParticleSystemStyle BloodstoneSuperCritNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 1, 3),
        MainColor = new Color(224, 22, 36),
        CoreColor = new Color(255, 214, 178),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 7.4f
    };

    /// <summary>
    /// Рисует воздушный кровавый шлейф BloodstoneScytheSlash.fx с меньшей плотностью и деликатным алым трейлом по кромке!
    /// </summary>
    public static void DrawBloodstoneScytheSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float seed,
        float detailScale = 1.25f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color clotDark = new(10, 1, 3);
        Color venousDark = new(56, 3, 9);
        Color deepCrimson = new(154, 10, 18);
        Color scarletEdge = new(216, 32, 38);

        Effect? fx = BloodstoneScytheSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.25f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(detailScale, 0.9f, 2.2f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uClotDark"]?.SetValue(clotDark.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uScarletEdge"]?.SetValue(scarletEdge.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawSanguineSlash25D(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.62f, 0.75f, seed, detailScale, transformMatrix);
    }

    /// <summary>
    /// Рисует спиральный кровавый портал-завихрение с рукавами (BloodstoneVortexPortal.fx):
    /// flowDir = +1 (всасывает внутрь), -1 (выплёвывает наружу в обратном вращении)!
    /// </summary>
    public static void DrawBloodstoneVortexPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float open01,
        float flowDir,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color voidBlack = new(8, 1, 3);
        Color venousDark = new(54, 3, 9);
        Color arterial = new(196, 14, 26);
        Color wetSpec = new(244, 92, 98);

        Effect? fx = BloodstoneVortexPortalShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uOpen01"]?.SetValue(Math.Clamp(open01, 0f, 1f));
            fx.Parameters["uFlowDir"]?.SetValue(flowDir >= 0f ? 1f : -1f);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterial"]?.SetValue(arterial.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, 0f, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(arterial, opacity * 0.85f),
            0f, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует впечатанную пылающую оккультную кровавую пентаграмму (BloodstonePentagram.fx)!
    /// </summary>
    public static void DrawBloodstonePentagram(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float burn01,
        float rotation,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color voidBlack = new(8, 1, 3);
        Color venousDark = new(52, 3, 9);
        Color arterial = new(202, 16, 28);
        Color wetSpec = new(248, 108, 114);

        Effect? fx = BloodstonePentagramShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uBurn01"]?.SetValue(Math.Clamp(burn01, 0f, 1f));
            fx.Parameters["uRotation"]?.SetValue(rotation);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uVenousDark"]?.SetValue(venousDark.ToVector3());
            fx.Parameters["uArterial"]?.SetValue(arterial.ToVector3());
            fx.Parameters["uWetSpec"]?.SetValue(wetSpec.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, 0f, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Draw3DGyroscopeQuad(
            sb, GetMagicSeal(MagicSealStyle.SeraphicPentagram), worldCenter,
            diameterPx * 0.5f, rotation, 0f, 0f, 0f, arterial * opacity, additive: true
        );
    }
}

/// <summary>
/// Затухающие статические шлейфы Bloodstone Anathema (на базе воздушного BloodstoneScytheSlash.fx)!
/// </summary>
public sealed class BloodstoneSlashAfterglowSystem : ModSystem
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
        public float DetailScale;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Cap = 24;
    private static readonly SlashEntry[] _entries = new SlashEntry[Cap];
    private static int _cur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.80f,
        float detailScale = 1.25f,
        int maxAge = 15)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _entries[_cur] = new SlashEntry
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
            DetailScale = detailScale,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _cur = (_cur + 1) % Cap;
    }

    public override void OnWorldUnload() => Array.Clear(_entries, 0, _entries.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Cap; i++)
        {
            if (!_entries[i].Active) continue;
            _entries[i].Age++;
            if (_entries[i].Age >= _entries[i].MaxAge)
                _entries[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < Cap && !any; i++)
            if (_entries[i].Active) any = true;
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

        for (int i = 0; i < Cap; i++)
        {
            ref readonly SlashEntry s = ref _entries[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.35f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawBloodstoneScytheSlash(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.Seed, s.DetailScale
            );
        }

        sb.End();
    }
}

/// <summary>
/// Хранит впечатанные позади игрока кровавые пентаграммы Bloodstone Anathema!
/// </summary>
public sealed class BloodstonePentagramAfterglowSystem : ModSystem
{
    private struct ImprintEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float DiameterPx;
        public float Rotation;
        public float SpinSpeed;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Cap = 12;
    private static readonly ImprintEntry[] _imprints = new ImprintEntry[Cap];
    private static int _cur;

    public static void ImprintPentagram(Vector2 worldCenter, float diameterPx = 225f, int maxAge = 185)
    {
        if (Main.dedServ)
            return;

        _imprints[_cur] = new ImprintEntry
        {
            Active = true,
            CenterWorld = worldCenter,
            DiameterPx = diameterPx,
            Rotation = Main.rand.NextFloat(-0.18f, 0.18f),
            SpinSpeed = Main.rand.NextBool(2) ? 0.004f : -0.004f,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(45, maxAge)
        };
        _cur = (_cur + 1) % Cap;
    }

    public override void OnWorldUnload() => Array.Clear(_imprints, 0, _imprints.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Cap; i++)
        {
            if (!_imprints[i].Active) continue;
            _imprints[i].Age++;
            _imprints[i].Rotation += _imprints[i].SpinSpeed;

            if (_imprints[i].Age % 12 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.BloodstoneArterialOrbParticle,
                    _imprints[i].CenterWorld + Main.rand.NextVector2Circular(_imprints[i].DiameterPx * 0.36f, _imprints[i].DiameterPx * 0.36f),
                    new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.4f, 1.8f)),
                    scaleMult: Main.rand.NextFloat(0.55f, 0.95f),
                    lifetimeOverride: 16
                );
            }

            if (_imprints[i].Age >= _imprints[i].MaxAge)
                _imprints[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < Cap && !any; i++)
            if (_imprints[i].Active) any = true;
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

        for (int i = 0; i < Cap; i++)
        {
            ref readonly ImprintEntry e = ref _imprints[i];
            if (!e.Active) continue;
            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float stampIn = Math.Clamp(e.Age / 6f, 0f, 1f);
            float burn01 = Math.Clamp((p - 0.45f) / 0.55f, 0f, 1f);
            float op = stampIn * (1f - MathF.Pow(burn01, 1.4f)) * 0.92f;
            float diam = e.DiameterPx * MathHelper.Lerp(1.22f, 1.0f, stampIn);

            EffectDrawing.DrawBloodstonePentagram(sb, e.CenterWorld, diam, burn01, e.Rotation, op, e.Seed);
        }

        sb.End();
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

/// <summary>
/// Уникальный стакающийся резонансный дебафф `Brimstone Resonance` от Bell of the Brimstone Requiem (до 5 стаков):
/// - Каждый удар колокола и каждая волна Набата накладывают стак `Brimstone Resonance` (6с);
/// - Наносит жгучий серный DoT и увеличивает получаемый от колокола урон на +6% за стак (до +30%).
/// </summary>
public sealed class BrimstoneResonanceGlobalNPC : GlobalNPC
{
    public const int MaxResonanceStacks = 5;
    public const int ResonanceDurationTicks = 6 * 60;

    public override bool InstancePerEntity => true;

    public int ResonanceStacks { get; private set; }
    public int ResonanceTicksLeft { get; private set; }

    public float BellDamageBonusMult => 1f + ResonanceStacks * 0.06f;

    public static void ApplyResonance(NPC npc, int addStacks = 1)
    {
        if (npc == null || !npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
            return;
        if (!npc.TryGetGlobalNPC(out BrimstoneResonanceGlobalNPC g))
            return;

        g.ResonanceStacks = Math.Clamp(g.ResonanceStacks + Math.Max(1, addStacks), 1, MaxResonanceStacks);
        g.ResonanceTicksLeft = ResonanceDurationTicks;
    }

    public static int GetStacks(NPC npc)
    {
        if (npc == null || !npc.active || !npc.TryGetGlobalNPC(out BrimstoneResonanceGlobalNPC g))
            return 0;
        return g.ResonanceTicksLeft > 0 ? g.ResonanceStacks : 0;
    }

    public override void ResetEffects(NPC npc)
    {
        if (ResonanceTicksLeft > 0)
        {
            ResonanceTicksLeft--;
            if (ResonanceTicksLeft == 0)
                ResonanceStacks = 0;
        }
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (ResonanceTicksLeft <= 0 || ResonanceStacks <= 0)
            return;

        if (npc.lifeRegen > 0)
            npc.lifeRegen = 0;

        int dps = ResonanceStacks * 180;
        npc.lifeRegen -= dps * 2;
        if (damage < dps / 4)
            damage = Math.Max(12, dps / 4);
    }

    public override void PostAI(NPC npc)
    {
        if (Main.dedServ || ResonanceTicksLeft <= 0 || ResonanceStacks <= 0)
            return;

        if (Main.GameUpdateCount % Math.Max(2, 7 - ResonanceStacks) == 0)
        {
            Vector2 pos = npc.Center + Main.rand.NextVector2Circular(npc.width * 0.48f, npc.height * 0.48f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(3) ? EffectDrawing.BrimstoneAshParticle : EffectDrawing.BrimstoneFlameEmberParticle,
                pos, new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-3.8f, -1.2f)),
                Main.rand.NextFloat(0.55f, 1.15f), 18
            );
        }
    }
}

public static partial class EffectDrawing
{
    public static Effect? BrimstoneRequiemSlashShader =>
        GetShader("helluvia01/Content/Effects/BrimstoneRequiemSlash");

    public static Effect? BrimstoneRequiemTollWaveShader =>
        GetShader("helluvia01/Content/Effects/BrimstoneRequiemTollWave");

    public static Effect? BrimstoneRequiemShroudShader =>
        GetShader("helluvia01/Content/Effects/BrimstoneRequiemShroud");

    public static Effect? BrimstoneBellOfDoomDomainShader =>
        GetShader("helluvia01/Content/Effects/BrimstoneBellOfDoomDomain");

    public static Effect? BrimstoneCigaretteSmokeShader =>
        GetShader("helluvia01/Content/Effects/BrimstoneCigaretteSmoke");

    public static readonly ParticleSystemStyle BrimstoneFlameEmberParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(26, 4, 10),
        MainColor = new Color(255, 40, 48),
        CoreColor = new Color(255, 232, 198),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle BrimstoneAshParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(18, 6, 12),
        MainColor = new Color(210, 32, 46),
        CoreColor = new Color(255, 160, 74),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 26,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle BrimstoneAcousticNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(28, 4, 10),
        MainColor = new Color(255, 52, 56),
        CoreColor = new Color(255, 236, 206),
        Lifetime = 16,
        Drag = 0.89f,
        StretchBySpeed = 8.4f
    };

    public static void PlayCathedralBellTollSound(Vector2 worldPos, float pitchShift = 0f, float volume = 1.0f, bool isHeavy = false)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item35 with { Pitch = Math.Clamp(-0.62f + pitchShift, -0.95f, 0.25f), Volume = volume * 0.98f }, worldPos);
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = Math.Clamp(-0.34f + pitchShift * 0.6f, -0.8f, 0.3f), Volume = volume * (isHeavy ? 0.98f : 0.68f) }, worldPos);
        if (isHeavy)
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = Math.Clamp(-0.26f + pitchShift * 0.5f, -0.8f, 0.2f), Volume = volume * 0.92f }, worldPos);
    }

    public static void DrawBrimstoneRequiemSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float surge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color charBlack = new(14, 4, 8);
        Color darkCrimson = new(126, 10, 22);
        Color brimRed = new(255, 36, 46);
        Color emberOrange = new(255, 138, 42);
        Color coreWhite = new(255, 236, 206);

        float finalOp = Math.Clamp(opacity * 0.88f, 0f, 1f);

        Effect? fx = BrimstoneRequiemSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uCharBlack"]?.SetValue(charBlack.ToVector3());
            fx.Parameters["uDarkCrimson"]?.SetValue(darkCrimson.ToVector3());
            fx.Parameters["uBrimstoneRed"]?.SetValue(brimRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());
            fx.Parameters["uCoreWhite"]?.SetValue(coreWhite.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, charBlack, brimRed, coreWhite, transformMatrix);
    }

    public static void DrawBrimstoneRequiemTollWave(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float progress01,
        float overdrive01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 16f)
            return;

        Color charBlack = new(14, 4, 8);
        Color darkCrimson = new(126, 10, 22);
        Color brimRed = new(255, 36, 46);
        Color emberOrange = new(255, 138, 42);
        Color coreWhite = new(255, 236, 206);

        Effect? fx = BrimstoneRequiemTollWaveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uOverdrive01"]?.SetValue(Math.Clamp(overdrive01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uCharBlack"]?.SetValue(charBlack.ToVector3());
            fx.Parameters["uDarkCrimson"]?.SetValue(darkCrimson.ToVector3());
            fx.Parameters["uBrimstoneRed"]?.SetValue(brimRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());
            fx.Parameters["uCoreWhite"]?.SetValue(coreWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D ring = SoftShockwaveRing;
        sb.Draw(ring, worldCenter - Main.screenPosition, null, Emission(brimRed, opacity * (1f - progress01)), rotation, ring.Size() * 0.5f, diameterPx / ring.Width, SpriteEffects.None, 0f);
    }

    public static void DrawBrimstoneRequiemShroud(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float pulse01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        Color charBlack = new(14, 4, 8);
        Color darkCrimson = new(138, 12, 24);
        Color brimRed = new(255, 36, 46);
        Color emberOrange = new(255, 138, 42);
        Color coreWhite = new(255, 236, 206);

        Effect? fx = BrimstoneRequiemShroudShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uPulse01"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uCharBlack"]?.SetValue(charBlack.ToVector3());
            fx.Parameters["uDarkCrimson"]?.SetValue(darkCrimson.ToVector3());
            fx.Parameters["uBrimstoneRed"]?.SetValue(brimRed.ToVector3());
            fx.Parameters["uEmberOrange"]?.SetValue(emberOrange.ToVector3());
            fx.Parameters["uCoreWhite"]?.SetValue(coreWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(brimRed, opacity * 0.45f), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawBrimstoneCigaretteSmoke(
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
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        Color smokeDark = new(46, 4, 10);
        Color smokeCrimson = new(214, 20, 34);
        Color smokeHot = new(255, 68, 56);

        Effect? fx = BrimstoneCigaretteSmokeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uSmokeDark"]?.SetValue(smokeDark.ToVector3());
            fx.Parameters["uSmokeCrimson"]?.SetValue(smokeCrimson.ToVector3());
            fx.Parameters["uSmokeHot"]?.SetValue(smokeHot.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        float f = (1f - progress01) * opacity * 0.42f;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(smokeCrimson, f), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует живой, НЕ статичный верхний багровый разлом-подвес **ПОВЕРХ цепи**:
    /// - Дышащие и покачивающиеся оккультные кольца и CrossFlare;
    /// - Густой, малопрозрачный закручивающийся красный туман (`BrimstoneCigaretteSmoke.fx` × 2 + `BrimstoneRequiemShroud.fx`)
    ///   поверх самого разлома и верхнего участка цепи, полностью скрывая место крепления цепи!
    /// </summary>
    public static void DrawBellChainRiftAnchor(
        SpriteBatch sb,
        Vector2 anchorWorld,
        Vector2 chainTargetWorld,
        float scale,
        float flash01,
        float opacity,
        float seed)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float breath = 1.0f + 0.09f * MathF.Sin(time * 4.6f + seed) + 0.05f * MathF.Sin(time * 9.2f + seed * 1.7f);
        float oscRot = MathF.Sin(time * 2.2f + seed) * 0.22f + MathF.Sin(time * 5.4f + seed * 2.1f) * 0.07f;
        float dynScale = scale * 0.74f * breath;

        Vector2 scr = anchorWorld - Main.screenPosition;
        Vector2 upperChainMid = Vector2.Lerp(anchorWorld, chainTargetWorld, 0.22f);
        Color charBlack = new(14, 4, 8);
        Color brimRed = new(255, 36, 46);
        Color hotCrimson = new(255, 78, 52);
        Color emberOrange = new(255, 138, 42);
        Color coreWhite = new(255, 236, 206);

        // 1. Вращающийся 2.5D оккультный витраж-разлом + живые пульсирующие 3D-кольца (меньше статики!)
        float shroudW = (245f + flash01 * 90f) * dynScale;
        float shroudH = (92f + flash01 * 34f) * dynScale;
        DrawBrimstoneRequiemShroud(sb, anchorWorld, shroudW, shroudH, oscRot * 0.55f, 0.55f + flash01 * 0.45f, 0.64f * opacity, seed + 1.9f);

        float r1 = (94f + flash01 * 42f) * dynScale;
        float r2 = (62f + flash01 * 28f) * dynScale;
        Draw3DGyroscopeQuad(sb, SoftShockwaveRing, anchorWorld, r1, time * 5.8f + seed, MathF.Sin(time * 3.1f + seed) * 0.16f, 0.36f, oscRot * 0.4f, brimRed * (0.94f * opacity), additive: true);
        Draw3DGyroscopeQuad(sb, SoftShockwaveRing, anchorWorld, r2, -time * 8.4f - seed, MathF.Cos(time * 3.7f + seed) * 0.18f, 0.36f, -oscRot * 0.4f, emberOrange * (0.88f * opacity), additive: true);

        // 2. Бегущая багровая молния, стекающая из разлома вниз по верхнему участку цепи!
        Vector2 boltEnd = Vector2.Lerp(anchorWorld, chainTargetWorld, 0.72f);
        if (Vector2.DistanceSquared(anchorWorld, boltEnd) > 24f * 24f)
        {
            DrawUltraHDLightning(
                sb, scr, boltEnd - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + seed,
                thicknessPx: (2.0f + flash01 * 1.6f) * scale,
                maxDisplacementPx: (16f + flash01 * 12f) * scale,
                opacity: (0.64f + flash01 * 0.36f) * opacity,
                darkShadowColor: charBlack,
                primaryGlowColor: brimRed,
                coreColor: coreWhite,
                spawnBranches: true
            );
        }

        // 3. ГУСТОЙ КРАСНЫЙ ТУМАН ПОВЕРХ КРЕПЛЕНИЯ И ВЕРХНЕЙ ЦЕПИ (полностью скрывает стык звеньев цепи!)
        float fogW = (240f + flash01 * 80f) * dynScale;
        float fogH = (165f + flash01 * 55f) * dynScale;
        DrawBrimstoneCigaretteSmoke(sb, anchorWorld + new Vector2(0f, 8f * scale), fogW, fogH, time * 0.55f + seed, progress01: 0.24f, opacity: 0.98f * opacity, seed: seed + 11.3f);
        DrawBrimstoneCigaretteSmoke(sb, upperChainMid, fogW * 0.86f, fogH * 0.82f, -time * 0.72f + seed * 1.7f, progress01: 0.28f, opacity: 0.94f * opacity, seed: seed + 29.7f);

        // 4. Яркое багровое ядро + покачивающийся живой CrossFlare + s_rays ПОВЕРХ тумана!
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, scr, null, Emission(brimRed, (0.72f + flash01 * 0.48f) * opacity), 0f, bloom.Size() * 0.5f, new Vector2(210f, 110f) * dynScale / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, scr, null, Emission(coreWhite, (0.48f + flash01 * 0.65f) * opacity), 0f, bloom.Size() * 0.5f, (62f + flash01 * 40f) * dynScale / bloom.Width, SpriteEffects.None, 0f);

        float mainFlareLen = (340f + flash01 * 185f) * dynScale;
        float mainFlareThick = (13f + flash01 * 9f) * dynScale;
        DrawSharpCrossFlare(scr, oscRot, 0.14f, mainFlareLen, mainFlareThick, charBlack, brimRed, coreWhite, (0.94f + flash01 * 0.14f) * opacity, 0.38f + flash01 * 0.26f);
        DrawSharpCrossFlare(scr, MathHelper.PiOver4 - oscRot * 1.3f, 0.18f, mainFlareLen * 0.50f, mainFlareThick * 0.68f, charBlack, emberOrange, coreWhite, (0.80f + flash01 * 0.22f) * opacity, 0.86f);
        DrawSapphireRays(sb, scr, (128f + flash01 * 96f) * dynScale, time * 6.4f + seed, charBlack, hotCrimson, coreWhite, (0.78f + flash01 * 0.34f) * opacity, 1.62f, 0.19f);
    }

    /// <summary>
    /// Рисует живую кованую готическую цепь из 2 чередующихся багрово-железных звеньев (`Flat 40×28` + `Edge 32×18`,
    /// тон 1-в-1 с корпусом колокола, ZERO красной обводки внутри!) в 2 прохода вдоль кривой Безье!
    /// </summary>
    public static void DrawBrimstoneSpikedChain(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        Vector2 sagWorld,
        float linkScale = 0.85f,
        float glowIntensity = 0f,
        float opacity = 1.0f,
        bool fullBright = false)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 midCtrl = (startWorld + endWorld) * 0.5f + sagWorld;
        float approxLen = Vector2.Distance(startWorld, midCtrl) + Vector2.Distance(midCtrl, endWorld);
        if (approxLen < 8f)
            return;

        Texture2D flatTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.BrimstoneRequiemBell.ChainAssetPath).Value;
        Texture2D edgeTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.BrimstoneRequiemBell.ChainEdgeAssetPath).Value;

        Vector2 flatOrig = flatTex.Size() * 0.5f;
        Vector2 edgeOrig = edgeTex.Size() * 0.5f;

        float drawSc = linkScale * 0.86f;
        float stepPx = MathF.Max(8.5f, 17.2f * drawSc);
        int links = Math.Clamp((int)MathF.Ceiling(approxLen / stepPx), 2, 56);

        Span<Vector2> pts = stackalloc Vector2[links + 1];
        for (int i = 0; i <= links; i++)
        {
            float t = i / (float)links;
            float inv = 1f - t;
            pts[i] = inv * inv * startWorld + 2f * inv * t * midCtrl + t * t * endWorld;
        }

        for (int pass = 0; pass < 2; pass++)
        {
            bool drawEdge = (pass == 1);
            Texture2D tex = drawEdge ? edgeTex : flatTex;
            Vector2 orig = drawEdge ? edgeOrig : flatOrig;

            for (int i = 1; i <= links; i++)
            {
                bool isEdge = (i & 1) == 0;
                if (isEdge != drawEdge)
                    continue;

                Vector2 midPt = (pts[i - 1] + pts[i]) * 0.5f;
                float rot = (pts[i] - pts[i - 1]).ToRotation();
                Vector2 scr = midPt - Main.screenPosition;
                Color baseCol = fullBright
                    ? new Color(242, 224, 226) * opacity
                    : Color.Lerp(Lighting.GetColor((int)(midPt.X / 16f), (int)(midPt.Y / 16f)), Color.White, 0.36f) * opacity;

                sb.Draw(tex, scr, null, baseCol, rot, orig, drawSc, SpriteEffects.None, 0f);
            }
        }
    }

    public static void SpawnBrimstoneBurst(Vector2 centerWorld, int count = 14, float minSpeed = 4.5f, float maxSpeed = 19f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 3) switch
            {
                0 => BrimstoneFlameEmberParticle,
                1 => BrimstoneAshParticle,
                _ => BrimstoneAcousticNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.72f, 1.42f), Main.rand.Next(14, 24));
        }
    }
}

/// <summary>
/// Управляет всеми 2D акустическими волнами Набата, клубами красного сигаретного дыма (`BrimstoneCigaretteSmoke.fx`),
/// вертикальными серными лучами, коридорами телепорта, вспышками и заметными шейдерами под фонарями в `PostDrawTiles`!
/// </summary>
public sealed class BrimstoneRequiemAfterglowSystem : ModSystem
{
    private struct TollWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float MaxDiamPx;
        public float Rotation;
        public bool IsOverdrive;
        public bool IsTransparent;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SmokeWispEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float StartSizePx;
        public float EndSizePx;
        public float Rotation;
        public float Spin;
        public float Opacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct BrimstonePillarEntry
    {
        public bool Active;
        public Vector2 BaseWorld;
        public float WidthPx;
        public float HeightPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct WarpCorridorEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct HitImpactEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float HitAngle;
        public float Power01;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color DarkCrimson = new(126, 10, 22);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    private const int WaveCap = 44;
    private const int SmokeCap = 108;
    private const int PillarCap = 48;
    private const int CorridorCap = 12;
    private const int HitCap = 56;

    private static readonly TollWaveEntry[] _waves = new TollWaveEntry[WaveCap];
    private static readonly SmokeWispEntry[] _smokes = new SmokeWispEntry[SmokeCap];
    private static readonly BrimstonePillarEntry[] _pillars = new BrimstonePillarEntry[PillarCap];
    private static readonly WarpCorridorEntry[] _corridors = new WarpCorridorEntry[CorridorCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _waveCur, _smokeCur, _pillarCur, _corridorCur, _hitCur;

    public static void EmitTollWave(Vector2 worldCenter, float radiusPx, bool isOverdrive = false, int maxAge = 24, bool isTransparent = false)
    {
        if (Main.dedServ)
            return;

        _waves[_waveCur] = new TollWaveEntry
        {
            Active = true,
            PosWorld = worldCenter,
            MaxDiamPx = MathF.Max(80f, radiusPx * 2.25f),
            Rotation = Main.rand.NextFloat(0f, MathHelper.TwoPi),
            IsOverdrive = isOverdrive,
            IsTransparent = isTransparent,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitCigaretteSmokeBurst(Vector2 centerWorld, float reachPx = 500f, int wispCount = 18, int maxAge = 76)
    {
        if (Main.dedServ)
            return;

        _smokes[_smokeCur] = new SmokeWispEntry
        {
            Active = true,
            PosWorld = centerWorld,
            Vel = Vector2.Zero,
            StartSizePx = reachPx * 0.48f,
            EndSizePx = reachPx * 1.55f,
            Rotation = Main.rand.NextFloat(0f, MathHelper.TwoPi),
            Spin = Main.rand.NextFloat(-0.020f, 0.020f),
            Opacity = 0.86f,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(34, (int)(maxAge * 0.88f))
        };
        _smokeCur = (_smokeCur + 1) % SmokeCap;

        float baseSpeed = Math.Clamp(reachPx * 0.038f, 6.5f, 23f);
        for (int i = 0; i < wispCount; i++)
        {
            float baseAng = (i / (float)Math.Max(1, wispCount)) * MathHelper.TwoPi + Main.rand.NextFloat(-0.24f, 0.24f);
            Vector2 dir = baseAng.ToRotationVector2();
            float spd = baseSpeed * Main.rand.NextFloat(0.62f, 1.32f);
            float szBase = reachPx * Main.rand.NextFloat(0.28f, 0.44f);

            _smokes[_smokeCur] = new SmokeWispEntry
            {
                Active = true,
                PosWorld = centerWorld + dir * Main.rand.NextFloat(16f, 44f),
                Vel = dir * spd + new Vector2(0f, Main.rand.NextFloat(-1.4f, 0.4f)),
                StartSizePx = szBase * 0.62f,
                EndSizePx = szBase * Main.rand.NextFloat(1.50f, 2.05f),
                Rotation = baseAng + Main.rand.NextFloat(-0.8f, 0.8f),
                Spin = Main.rand.NextFloat(-0.034f, 0.034f),
                Opacity = Main.rand.NextFloat(0.76f, 0.96f),
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Math.Max(32, (int)(maxAge * Main.rand.NextFloat(0.78f, 1.15f)))
            };
            _smokeCur = (_smokeCur + 1) % SmokeCap;
        }
    }

    public static void EmitCrimsonWarpCorridor(Vector2 fromWorld, Vector2 toWorld, float widthPx = 28f, int maxAge = 28)
    {
        if (Main.dedServ)
            return;

        _corridors[_corridorCur] = new WarpCorridorEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(14, maxAge)
        };
        _corridorCur = (_corridorCur + 1) % CorridorCap;

        EmitTollWave(fromWorld, 220f, isOverdrive: true, maxAge: 20, isTransparent: true);
        EmitTollWave(toWorld, 260f, isOverdrive: true, maxAge: 22, isTransparent: true);
        EmitCigaretteSmokeBurst(fromWorld, reachPx: 280f, wispCount: 10, maxAge: 56);
        EmitCigaretteSmokeBurst(toWorld, reachPx: 300f, wispCount: 12, maxAge: 60);
    }

    public static int StrikeAllEnemiesWithOverheadBeam(
        Player owner,
        Vector2 originWorld,
        float minRadiusPx,
        int beamDamage,
        float knockback,
        int pfStacks,
        float beamWidthPx,
        float beamHeightPx,
        bool guaranteedCrit = false)
    {
        if (owner.whoAmI != Main.myPlayer)
            return 0;

        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float screenHalfDiag = MathF.Sqrt(Main.screenWidth * Main.screenWidth + Main.screenHeight * Main.screenHeight) * 0.5f;
        float effRadius = MathF.Max(minRadiusPx, screenHalfDiag + 300f);
        float effRSq = effRadius * effRadius;

        int hits = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;

            bool inCamRange = Vector2.DistanceSquared(n.Center, camCenter) <= effRSq;
            bool inOrigRange = Vector2.DistanceSquared(n.Center, originWorld) <= effRSq;
            if (!inCamRange && !inOrigRange)
                continue;

            if (pfStacks > 0)
            {
                PrimordialFlameSystem.ApplyPrimordialFlame(
                    n, owner,
                    stacks: pfStacks,
                    durationTicks: 7 * 60,
                    weaponPotency: 1.40f,
                    sourceClass: DamageClass.Melee
                );
            }
            BrimstoneResonanceGlobalNPC.ApplyResonance(n, 1);

            bool crit = guaranteedCrit || Main.rand.Next(100) < owner.GetTotalCritChance(DamageClass.Melee) + 14;
            int hitDir = n.Center.X >= originWorld.X ? 1 : -1;
            owner.ApplyDamageToNPC(n, Math.Max(1, beamDamage), knockback, hitDir, crit: crit, DamageClass.Melee);

            EmitBrimstonePillar(n.Bottom + new Vector2(0f, 34f), beamWidthPx, beamHeightPx, 25);
            EmitHitImpact(n.Center, Vector2.UnitY, 0.98f, crit);
            hits++;
        }

        return hits;
    }

    public static int TriggerResonantTollPulse(
        Player owner,
        Vector2 centerWorld,
        float radiusPx,
        int damage,
        float knockback,
        bool isOverdrive = false,
        bool allowChainAnchor = false,
        int ignoreAnchorProjIdx = -1,
        bool applyCrit = false,
        bool isTransparent = false,
        int pfStacksOnHit = 0)
    {
        EmitTollWave(centerWorld, radiusPx, isOverdrive, isOverdrive ? 28 : 22, isTransparent);
        EffectDrawing.SpawnBrimstoneBurst(centerWorld, isOverdrive ? 26 : 16, 5f, isOverdrive ? 25f : 17f);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                centerWorld, isOverdrive ? 36 : 22,
                isOverdrive ? 16f : 14f, isOverdrive ? 68f : 48f,
                isOverdrive ? BrimRed : BrimRed, CoreWhite,
                0.86f, 10, 24, isOverdrive ? 1.58f : 1.32f
            );
            if (isOverdrive)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    centerWorld, 18,
                    22f, 82f,
                    EmberOrange, CoreWhite,
                    0.88f, 8, 20, 1.44f
                );
            }
        }

        float rSq = radiusPx * radiusPx;
        int hitCount = 0;

        if (owner.whoAmI == Main.myPlayer)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                    continue;
                if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                    continue;

                Vector2 near = Vector2.Clamp(centerWorld, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(near, centerWorld) > rSq)
                    continue;

                if (pfStacksOnHit > 0)
                {
                    PrimordialFlameSystem.ApplyPrimordialFlame(
                        n, owner,
                        stacks: pfStacksOnHit,
                        durationTicks: 7 * 60,
                        weaponPotency: 1.30f,
                        sourceClass: DamageClass.Melee
                    );
                }

                BrimstoneResonanceGlobalNPC.ApplyResonance(n, isOverdrive ? 2 : 1);
                float resMult = 1f + BrimstoneResonanceGlobalNPC.GetStacks(n) * 0.06f;
                int finalDmg = Math.Max(1, (int)MathF.Round(damage * resMult));
                bool crit = applyCrit || isOverdrive || Main.rand.Next(100) < owner.GetTotalCritChance(DamageClass.Melee);
                int hitDir = n.Center.X >= centerWorld.X ? 1 : -1;

                owner.ApplyDamageToNPC(n, finalDmg, knockback, hitDir, crit: crit, DamageClass.Melee);
                EmitHitImpact(n.Center, (n.Center - centerWorld).SafeNormalize(Vector2.UnitX), isOverdrive ? 1.08f : 0.76f, crit);
                hitCount++;
            }

            float projClearSq = (radiusPx * 0.78f) * (radiusPx * 0.78f);
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile ep = Main.projectile[i];
                if (!ep.active || !ep.hostile || ep.damage <= 0)
                    continue;
                if (ep.width > 56 || ep.height > 56)
                    continue;
                if (Vector2.DistanceSquared(ep.Center, centerWorld) <= projClearSq)
                {
                    if (!Main.dedServ)
                        EffectDrawing.SpawnBrimstoneBurst(ep.Center, 4, 2f, 7f);
                    ep.Kill();
                }
            }

            if (allowChainAnchor)
            {
                int ancType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.BrimstoneTollingAnchorBell>();
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    if (i == ignoreAnchorProjIdx) continue;
                    Projectile ap = Main.projectile[i];
                    if (ap.active && ap.owner == owner.whoAmI && ap.type == ancType
                        && Vector2.DistanceSquared(ap.Center, centerWorld) <= rSq
                        && ap.ModProjectile is global::helluvia01.Content.Projectiles.BrimstoneTollingAnchorBell bell)
                    {
                        if (!Main.dedServ)
                        {
                            float linkAng = (ap.Center - centerWorld).ToRotation();
                            EffectDrawing.SpawnParallaxNeedleWave(
                                centerWorld, 14, 18f, 64f, BrimRed, CoreWhite,
                                0.87f, 9, 20, 1.42f, coneAngle: linkAng, coneSpread: 0.42f
                            );
                        }
                        bell.QueueChainActivation(delayTicks: ignoreAnchorProjIdx >= 0 ? 6 : 0);
                    }
                }
            }
        }

        return hitCount;
    }

    public static void EmitBrimstonePillar(Vector2 baseWorld, float widthPx = 118f, float heightPx = 520f, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _pillars[_pillarCur] = new BrimstonePillarEntry
        {
            Active = true,
            BaseWorld = baseWorld,
            WidthPx = widthPx,
            HeightPx = heightPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _pillarCur = (_pillarCur + 1) % PillarCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.16f : 0f), 0.42f, 1.25f);
        float dirAng = hitDir.SafeNormalize(Main.rand.NextVector2Unit()).ToRotation();

        _hits[_hitCur] = new HitImpactEntry
        {
            Active = true,
            PosWorld = hitWorld + Main.rand.NextVector2Circular(7f, 7f),
            HitAngle = dirAng,
            Power01 = pwr,
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(12f, 22f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(5f, 16f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnBrimstoneBurst(hitWorld, burstCnt, 4.5f, 14f + pwr * 10f);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_smokes, 0, _smokes.Length);
        Array.Clear(_pillars, 0, _pillars.Length);
        Array.Clear(_corridors, 0, _corridors.Length);
        Array.Clear(_hits, 0, _hits.Length);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < WaveCap; i++)
        {
            if (!_waves[i].Active) continue;
            _waves[i].Age++;
            if (_waves[i].Age >= _waves[i].MaxAge) _waves[i].Active = false;
        }

        for (int i = 0; i < SmokeCap; i++)
        {
            if (!_smokes[i].Active) continue;
            _smokes[i].Age++;
            _smokes[i].PosWorld += _smokes[i].Vel;
            _smokes[i].Vel *= 0.945f;
            _smokes[i].Vel.Y -= 0.032f;
            _smokes[i].Rotation += _smokes[i].Spin;
            if (_smokes[i].Age >= _smokes[i].MaxAge) _smokes[i].Active = false;
        }

        for (int i = 0; i < PillarCap; i++)
        {
            if (!_pillars[i].Active) continue;
            _pillars[i].Age++;
            if (_pillars[i].Age >= _pillars[i].MaxAge) _pillars[i].Active = false;
        }

        for (int i = 0; i < CorridorCap; i++)
        {
            if (!_corridors[i].Active) continue;
            _corridors[i].Age++;
            if (_corridors[i].Age >= _corridors[i].MaxAge) _corridors[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge) _hits[i].Active = false;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Brimstone Requiem Toll Waves & Impact Overlay",
            delegate
            {
                DrawBrimstoneOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawBrimstoneOverlay(SpriteBatch sb)
    {
        bool anyWave = false;
        for (int i = 0; i < WaveCap && !anyWave; i++) if (_waves[i].Active) anyWave = true;
        bool anySmoke = false;
        for (int i = 0; i < SmokeCap && !anySmoke; i++) if (_smokes[i].Active) anySmoke = true;
        bool anyPillar = false;
        for (int i = 0; i < PillarCap && !anyPillar; i++) if (_pillars[i].Active) anyPillar = true;
        bool anyCorr = false;
        for (int i = 0; i < CorridorCap && !anyCorr; i++) if (_corridors[i].Active) anyCorr = true;
        bool anyHit = false;
        for (int i = 0; i < HitCap && !anyHit; i++) if (_hits[i].Active) anyHit = true;

        bool anyResonantNpc = false;
        for (int i = 0; i < Main.maxNPCs && !anyResonantNpc; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && !n.friendly && n.life > 0 && BrimstoneResonanceGlobalNPC.GetStacks(n) > 0)
                anyResonantNpc = true;
        }

        Player lp = Main.LocalPlayer;
        bool parryStanceActive = lp != null && lp.active && !lp.dead
            && lp.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.BrimstoneRequiemBellPlayer>().IsParryWindowActive;

        if (!anyWave && !anySmoke && !anyPillar && !anyCorr && !anyHit && !anyResonantNpc && !parryStanceActive)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // 0. Клубы густого рассеивающегося красного сигаретного дыма (`BrimstoneCigaretteSmoke.fx`)!
        if (anySmoke)
        {
            for (int i = 0; i < SmokeCap; i++)
            {
                ref readonly SmokeWispEntry sm = ref _smokes[i];
                if (!sm.Active) continue;
                float p = Math.Clamp(sm.Age / (float)sm.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 1.85f);
                float sz = MathHelper.Lerp(sm.StartSizePx, sm.EndSizePx, ease);
                EffectDrawing.DrawBrimstoneCigaretteSmoke(sb, sm.PosWorld, sz, sz * 0.90f, sm.Rotation, p, sm.Opacity, sm.Seed);
            }
        }

        // 1. Чёткие обычные 2D красные акустические shockwave-волны Набата (ZERO 2.5D наклона!)
        if (anyWave)
        {
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Vector2 rOrig = ring.Size() * 0.5f;
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly TollWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                if (w.IsTransparent)
                {
                    float ease = 1f - MathF.Pow(1f - p, 2.15f);
                    float fade = MathF.Pow(1f - p, 1.25f);
                    // Более заметный красный прозрачный 2D shockwave (БЕЗ 2.5D Draw3DGyroscopeQuad!)
                    EffectDrawing.DrawBrimstoneRequiemTollWave(sb, w.PosWorld, w.MaxDiamPx, w.Rotation + p * 0.45f, p, 0.72f, 0.80f, w.Seed);
                    Vector2 scr = w.PosWorld - Main.screenPosition;
                    float diam = w.MaxDiamPx * 0.94f * ease;
                    sb.Draw(ring, scr, null, EffectDrawing.Emission(BrimRed, 0.78f * fade), w.Rotation + p * 0.6f, rOrig, diam / ring.Width, SpriteEffects.None, 0f);
                    sb.Draw(ring, scr, null, EffectDrawing.Emission(CoreWhite, 0.46f * fade), -w.Rotation - p * 0.4f, rOrig, (diam * 0.88f) / ring.Width, SpriteEffects.None, 0f);
                }
                else
                {
                    EffectDrawing.DrawBrimstoneRequiemTollWave(sb, w.PosWorld, w.MaxDiamPx, w.Rotation + p * 0.35f, p, w.IsOverdrive ? 1.0f : 0f, 0.98f, w.Seed);
                }
            }
        }

        // 2. Вертикальные серные лучи сверху
        if (anyPillar)
        {
            Vector2[] upPts = new Vector2[6];
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Vector2 rOrig = ring.Size() * 0.5f;
            for (int i = 0; i < PillarCap; i++)
            {
                ref readonly BrimstonePillarEntry pl = ref _pillars[i];
                if (!pl.Active) continue;
                float p = Math.Clamp(pl.Age / (float)pl.MaxAge, 0f, 1f);
                float env = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.32f);
                Vector2 top = pl.BaseWorld + new Vector2(0f, -pl.HeightPx);
                for (int k = 0; k < 6; k++)
                    upPts[k] = Vector2.Lerp(pl.BaseWorld, top, k / 5f);

                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, upPts[0], upPts.AsSpan(1, 5), pl.WidthPx * env, CharBlack, DarkCrimson, BrimRed, 0.92f * env, 0.56f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, upPts[0], upPts.AsSpan(1, 5), pl.WidthPx * 0.46f * env, BrimRed, EmberOrange, CoreWhite, 0.98f * env, 0.82f);
                EffectDrawing.DrawUltraHDLightning(
                    sb, pl.BaseWorld - Main.screenPosition, top - Main.screenPosition,
                    seed: MathF.Floor(time * 28f) * 6.3f + pl.Seed, thicknessPx: 3.0f * env, maxDisplacementPx: 24f * env,
                    opacity: 0.94f * env, darkShadowColor: CharBlack, primaryGlowColor: BrimRed, coreColor: CoreWhite, spawnBranches: true
                );

                Vector2 baseScr = (pl.BaseWorld + new Vector2(0f, -20f)) - Main.screenPosition;
                float ringDiam = pl.WidthPx * 1.55f * (0.6f + 0.55f * p);
                sb.Draw(ring, baseScr, null, EffectDrawing.Emission(BrimRed, 0.84f * env), time * 6f, rOrig, ringDiam / ring.Width, SpriteEffects.None, 0f);
                EffectDrawing.DrawSharpCrossFlare(baseScr, 0f, p * 0.4f, pl.WidthPx * 2.25f * env, 13f * env, CharBlack, BrimRed, CoreWhite, 0.96f * env, 0.38f);
            }
        }

        // 3. Багровый коридор телепорта (Requiem Parry / Bell Warp)
        if (anyCorr)
        {
            Vector2[] halfA = new Vector2[5];
            Vector2[] halfB = new Vector2[5];
            for (int i = 0; i < CorridorCap; i++)
            {
                ref readonly WarpCorridorEntry c = ref _corridors[i];
                if (!c.Active) continue;
                float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
                float fade = 1f - p * p;
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f;
                    halfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                    halfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
                }
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 1.2f * fade, CharBlack, DarkCrimson, BrimRed, 0.88f * fade, 0.62f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 1.2f * fade, CharBlack, DarkCrimson, BrimRed, 0.88f * fade, 0.62f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 0.48f * fade, BrimRed, EmberOrange, CoreWhite, 0.96f * fade, 0.84f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 0.48f * fade, BrimRed, EmberOrange, CoreWhite, 0.96f * fade, 0.84f);
                EffectDrawing.DrawUltraHDLightning(
                    sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 30f) * 6.7f + c.Seed, thicknessPx: 2.6f * fade, maxDisplacementPx: 22f * fade,
                    opacity: 0.94f * fade, darkShadowColor: CharBlack, primaryGlowColor: BrimRed, coreColor: CoreWhite, spawnBranches: true
                );
            }
        }

        // 4. Визуал 0.20с окна парирования Requiem Parry
        if (parryStanceActive && lp != null)
        {
            var bp = lp.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.BrimstoneRequiemBellPlayer>();
            float p01 = bp.ParryWindow01;
            Vector2 pWorld = lp.MountedCenter;
            Vector2 pScr = pWorld - Main.screenPosition;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            EffectDrawing.DrawBrimstoneRequiemShroud(sb, pWorld, 185f * (0.75f + 0.25f * p01), 185f * (0.75f + 0.25f * p01), time * 5.2f, 1.0f, 0.96f, 17.3f);
            sb.Draw(ring, pScr, null, EffectDrawing.Emission(CoreWhite, 0.90f), time * 8f, ring.Size() * 0.5f, 134f / ring.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(pScr, time * 4f, 0.14f, 210f, 13f, CharBlack, BrimRed, CoreWhite, 0.96f, 0.72f);
        }

        // 5. Обычные 2D алые резонансные кольца на врагах с `Brimstone Resonance` (НЕ 2.5D!)
        if (anyResonantNpc)
        {
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Vector2 rOrig = ring.Size() * 0.5f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.life <= 0) continue;
                int st = BrimstoneResonanceGlobalNPC.GetStacks(n);
                if (st <= 0) continue;
                float diam = Math.Clamp(MathF.Max(n.width, n.height) * 1.18f, 54f, 220f);
                float op = 0.42f + st * 0.11f;
                Vector2 nScr = n.Center - Main.screenPosition;
                sb.Draw(ring, nScr, null, EffectDrawing.Emission(BrimRed, op), time * (2.5f + st * 1.1f), rOrig, diam / ring.Width, SpriteEffects.None, 0f);
                if (st >= 3)
                    sb.Draw(ring, nScr, null, EffectDrawing.Emission(EmberOrange, op * 0.72f), -time * (3.0f + st), rOrig, (diam * 1.16f) / ring.Width, SpriteEffects.None, 0f);
            }
        }

        // 6. Ударные вспышки `s_rays`
        if (anyHit)
        {
            for (int i = 0; i < HitCap; i++)
            {
                ref readonly HitImpactEntry h = ref _hits[i];
                if (!h.Active) continue;
                float p = Math.Clamp(h.Age / (float)h.MaxAge, 0f, 1f);
                float easeOut = 1f - MathF.Pow(1f - p, 2.4f);
                float fade = MathF.Pow(1f - p, 1.38f);
                float pwr = h.Power01;
                Vector2 scr = h.PosWorld - Main.screenPosition;
                Color pri = h.IsCrit ? EmberOrange : BrimRed;

                float outerRad = MathHelper.Lerp(88f, 300f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.0f + pwr * 2.0f),
                    CharBlack, pri, CoreWhite, (0.84f + 0.38f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.80f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.22f, Math.Clamp(pwr, 0f, 1f))
                );
                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(105f, 315f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(8.5f, 17f, Math.Clamp(pwr, 0f, 1f)),
                    CharBlack, pri, CoreWhite,
                    opacity: (0.88f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.78f : 0.52f
                );
            }
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int ancType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.BrimstoneTollingAnchorBell>();
        int doomType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.BrimstoneBellOfDoom>();
        int parryType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.BrimstoneParryCounterBell>();

        bool any = false;
        for (int i = 0; i < Main.maxProjectiles && !any; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == ancType || p.type == doomType || p.type == parryType))
                any = true;
        }
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active) continue;

            if (p.type == doomType && p.ModProjectile is global::helluvia01.Content.Projectiles.BrimstoneBellOfDoom doom)
            {
                float vis = doom.ShroudVis01;
                if (vis <= 0.01f) continue;
                float diam = (880f + doom.TollPulse01 * 180f) * (0.48f + 0.52f * vis);
                EffectDrawing.DrawBrimstoneRequiemShroud(sb, p.Center, diam, diam, -time * 0.45f, doom.TollPulse01, 0.56f * vis, p.identity * 6.1f);
            }
            else if (p.type == ancType && p.ModProjectile is global::helluvia01.Content.Projectiles.BrimstoneTollingAnchorBell anc)
            {
                float vis = anc.ShroudVis01;
                if (vis <= 0.01f) continue;
                // Намного заметнее и крупнее шейдер под фонарями Tolling Bell!
                float diam = (340f + anc.TollPulse01 * 115f) * (0.55f + 0.45f * vis);
                EffectDrawing.DrawBrimstoneRequiemShroud(sb, p.Center, diam, diam, time * 0.65f, 0.35f + anc.TollPulse01 * 0.65f, 0.68f * vis, p.identity * 5.7f);
            }
            else if (p.type == parryType && p.ModProjectile is global::helluvia01.Content.Projectiles.BrimstoneParryCounterBell pb)
            {
                float vis = pb.ShroudVis01;
                if (vis <= 0.01f) continue;
                float diam = 320f * (0.50f + 0.50f * vis);
                EffectDrawing.DrawBrimstoneRequiemShroud(sb, p.Center, diam, diam, -time * 1.1f, pb.TollPulse01, 0.66f * vis, p.identity * 8.3f);
            }
        }

        sb.End();
    }
}

/// <summary>
/// Полноэкранная система темноты, рассеянного красного освещения и глушения звука для `Bell of Doom` (`v93_3`):
/// - Окутывает края мира чернотой, а сам колокол мягко и широко освещает почти весь экран рассеянным красным светом
///   (`BrimstoneBellOfDoomDomain.fx` + гарантированный аддитивный диффузный слой);
/// - Сильно заглушает все звуки, музыку и эмбиент, пока стоит `Bell of Doom` (с полным безопасным восстановлением громкости!);
/// - После исчезновения колокола чёрный экран и звук **плавно возвращаются в норму за ~1.5 сек** (без резкого обрыва!).
/// </summary>
public sealed class BrimstoneBellOfDoomDomainSystem : ModSystem
{
    private static readonly Color DeepCrimson = new(168, 12, 22);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color HotCrimson = new(255, 78, 52);
    private static readonly Color CoreWhite = new(255, 224, 206);

    private static float _darkFadeLinear;
    private static float _visualDark01;
    private static float _shockFlash01;
    private static int _shockWaveAge = 999;
    private const int ShockWaveLightDuration = 38;

    private static Vector2 _activeBellWorld;
    private static int _activeBellProjIdx = -1;

    // Безопасное глушение звуков/музыки/эмбиента во время Bell of Doom!
    private static bool _audioMuffled;
    private static float _savedMusicVol = 1f;
    private static float _savedAmbientVol = 1f;
    private static float _savedSoundVol = 1f;
    private static float _lastAppliedMusicVol;
    private static float _lastAppliedAmbientVol;
    private static float _lastAppliedSoundVol;

    public static bool IsDarknessActive => _visualDark01 > 0.006f;

    public static void NotifyBellShockwave()
    {
        _shockFlash01 = 1.0f;
        _shockWaveAge = 0;
    }

    private static void RestoreAudioIfMuffled()
    {
        if (!_audioMuffled)
            return;
        _audioMuffled = false;
        Main.musicVolume = Math.Clamp(_savedMusicVol, 0f, 1f);
        Main.ambientVolume = Math.Clamp(_savedAmbientVol, 0f, 1f);
        Main.soundVolume = Math.Clamp(_savedSoundVol, 0f, 1f);
    }

    private static void UpdateAudioMuffle(float muffle01)
    {
        if (Main.dedServ)
            return;

        if (muffle01 <= 0.005f)
        {
            RestoreAudioIfMuffled();
            return;
        }

        if (!_audioMuffled)
        {
            _audioMuffled = true;
            _savedMusicVol = Main.musicVolume;
            _savedAmbientVol = Main.ambientVolume;
            _savedSoundVol = Main.soundVolume;
        }
        else
        {
            // Если игрок вручную сдвинул ползунок громкости в настройках во время скилла — уважаем его новую базу!
            float mFacPrev = MathHelper.Lerp(1f, 0.14f, Math.Clamp(_visualDark01, 0f, 1f));
            float aFacPrev = MathHelper.Lerp(1f, 0.12f, Math.Clamp(_visualDark01, 0f, 1f));
            float sFacPrev = MathHelper.Lerp(1f, 0.24f, Math.Clamp(_visualDark01, 0f, 1f));
            if (MathF.Abs(Main.musicVolume - _lastAppliedMusicVol) > 0.025f && mFacPrev > 0.05f)
                _savedMusicVol = Math.Clamp(Main.musicVolume / mFacPrev, 0f, 1f);
            if (MathF.Abs(Main.ambientVolume - _lastAppliedAmbientVol) > 0.025f && aFacPrev > 0.05f)
                _savedAmbientVol = Math.Clamp(Main.ambientVolume / aFacPrev, 0f, 1f);
            if (MathF.Abs(Main.soundVolume - _lastAppliedSoundVol) > 0.025f && sFacPrev > 0.05f)
                _savedSoundVol = Math.Clamp(Main.soundVolume / sFacPrev, 0f, 1f);
        }

        float mFac = MathHelper.Lerp(1f, 0.14f, muffle01);
        float aFac = MathHelper.Lerp(1f, 0.12f, muffle01);
        float sFac = MathHelper.Lerp(1f, 0.24f, muffle01);

        _lastAppliedMusicVol = _savedMusicVol * mFac;
        _lastAppliedAmbientVol = _savedAmbientVol * aFac;
        _lastAppliedSoundVol = _savedSoundVol * sFac;

        Main.musicVolume = _lastAppliedMusicVol;
        Main.ambientVolume = _lastAppliedAmbientVol;
        Main.soundVolume = _lastAppliedSoundVol;
    }

    public override void OnWorldUnload()
    {
        RestoreAudioIfMuffled();
        _darkFadeLinear = 0f;
        _visualDark01 = 0f;
        _shockFlash01 = 0f;
        _shockWaveAge = 999;
        _activeBellProjIdx = -1;
    }

    public override void Unload() => RestoreAudioIfMuffled();

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        int doomType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.BrimstoneBellOfDoom>();
        int foundIdx = -1;
        Vector2 bestPos = _activeBellWorld;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != doomType)
                continue;
            foundIdx = i;
            bestPos = p.Center;
            break;
        }

        _activeBellProjIdx = foundIdx;
        if (foundIdx >= 0)
        {
            _activeBellWorld = bestPos;
            // Плавный вход за ~0.32 сек (19 тиков)
            _darkFadeLinear = Math.Clamp(_darkFadeLinear + 0.055f, 0f, 1f);
        }
        else
        {
            // ПЛАВНЫЙ постепенный выход обратно в нормальный мир за ~1.5 сек (90 тиков)!
            _darkFadeLinear = Math.Clamp(_darkFadeLinear - (1f / 90f), 0f, 1f);
        }

        // Smoothstep-кривая делает начало и конец затухания максимально мягкими и кинематографичными
        float t = _darkFadeLinear;
        _visualDark01 = t * t * (3f - 2f * t);

        UpdateAudioMuffle(_visualDark01);

        if (_shockFlash01 > 0f)
            _shockFlash01 = MathF.Max(0f, _shockFlash01 - 0.040f);
        if (_shockWaveAge < ShockWaveLightDuration)
            _shockWaveAge++;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("helluvia01: Brimstone Requiem Toll Waves & Impact Overlay", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Bell of Doom Blackout & Crimson Highlights",
            delegate
            {
                DrawBellOfDoomDomainLayer(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawBellOfDoomDomainLayer(SpriteBatch sb)
    {
        if (_visualDark01 <= 0.004f)
            return;

        float dark = _visualDark01;
        float time = Main.GlobalTimeWrappedHourly;
        float sw = MathF.Max(1f, Main.screenWidth);
        float sh = MathF.Max(1f, Main.screenHeight);
        Matrix gameMat = Main.GameViewMatrix.TransformationMatrix;

        Vector2 bellView = Vector2.Transform(_activeBellWorld - Main.screenPosition, gameMat);
        Vector2 bellUv = new(bellView.X / sw, bellView.Y / sh);
        float bellRadUv = (760f * Main.GameViewMatrix.Zoom.Y) / sh;

        Vector2 playerUv = new(0.5f, 0.5f);
        float playerRadUv = 0.16f;
        Player lp = Main.LocalPlayer;
        if (lp != null && lp.active && !lp.dead)
        {
            Vector2 pView = Vector2.Transform(lp.MountedCenter - Main.screenPosition, gameMat);
            playerUv = new Vector2(pView.X / sw, pView.Y / sh);
            playerRadUv = (195f * Main.GameViewMatrix.Zoom.Y) / sh;
        }

        float shockProg = _shockWaveAge < ShockWaveLightDuration
            ? Math.Clamp(_shockWaveAge / (float)ShockWaveLightDuration, 0f, 1f)
            : 0f;

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle srcRect = new(0, 0, pix.Width, pix.Height);
        Effect? fx = EffectDrawing.BrimstoneBellOfDoomDomainShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uDarkness01"]?.SetValue(dark);
            fx.Parameters["uAspect"]?.SetValue(sw / sh);
            fx.Parameters["uShockProgress01"]?.SetValue(shockProg);
            fx.Parameters["uShockFlash01"]?.SetValue(_shockFlash01);
            fx.Parameters["uBellUv"]?.SetValue(bellUv);
            fx.Parameters["uBellRad"]?.SetValue(bellRadUv);
            fx.Parameters["uPlayerUv"]?.SetValue(playerUv);
            fx.Parameters["uPlayerRad"]?.SetValue(playerRadUv);

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(pix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), srcRect, Color.White);
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
        }
        else
        {
            sb.Draw(pix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), srcRect, new Color(8, 1, 3) * (0.90f * dark));
        }

        // 1.5. Гарантированный широкоэкранный мягкий рассеянный красный свет от колокола (плавно сходит на нет к чёрным краям!)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;
        float wideBreath = 1f + 0.06f * MathF.Sin(time * 3.8f) + 0.24f * _shockFlash01;
        float wideDiam = MathF.Max(sw, sh) * 1.48f * wideBreath;
        float midDiam = MathF.Max(sw, sh) * 0.86f * wideBreath;

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        sb.Draw(bloom, bellView, null, DeepCrimson * ((0.105f + _shockFlash01 * 0.060f) * dark), 0f, bOrig, wideDiam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, bellView, null, BrimRed * ((0.054f + _shockFlash01 * 0.054f) * dark), 0f, bOrig, midDiam / bloom.Width, SpriteEffects.None, 0f);
        if (shockProg > 0.01f && shockProg < 0.99f)
        {
            float sInv = 1f - shockProg;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            float sDiam = MathF.Max(sw, sh) * 1.65f * (1f - sInv * sInv);
            sb.Draw(ring, bellView, null, BrimRed * (0.48f * sInv * sInv * dark), 0f, ring.Size() * 0.5f, sDiam / ring.Width, SpriteEffects.None, 0f);
        }

        // 2. Поверх темноты: сам гигантский Bell of Doom (+ его большой шейдер) + красная подсветка ВСЕХ врагов и снарядов!
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        if (_activeBellProjIdx >= 0 && _activeBellProjIdx < Main.maxProjectiles)
        {
            Projectile bp = Main.projectile[_activeBellProjIdx];
            if (bp.active && bp.ModProjectile is global::helluvia01.Content.Projectiles.BrimstoneBellOfDoom doom)
                doom.DrawBellOnTopOfDarkness(sb);
        }

        DrawCrimsonEntityHighlights(sb, dark, time);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }

    private static void DrawCrimsonEntityHighlights(SpriteBatch sb, float strength, float time)
    {
        Vector2[] dirs8 = new Vector2[]
        {
            new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f),
            new(0.75f, 0.75f), new(-0.75f, 0.75f), new(0.75f, -0.75f), new(-0.75f, -0.75f)
        };
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Rectangle screenBounds = new((int)Main.screenPosition.X - 280, (int)Main.screenPosition.Y - 280, Main.screenWidth + 560, Main.screenHeight + 560);
        float pulse = 0.90f + 0.14f * MathF.Sin(time * 7.2f);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.life <= 0 || n.CountsAsACritter || n.Opacity <= 0.05f)
                continue;
            if (!screenBounds.Intersects(n.Hitbox))
                continue;

            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || n.realLife >= 0;
            Texture2D? tex = TextureAssets.Npc[n.type].Value;
            Vector2 scrPos = n.Center + new Vector2(0f, n.gfxOffY) - Main.screenPosition;

            if (tex != null && tex.Width > 0 && tex.Height > 0)
            {
                Rectangle frame = n.frame;
                if (frame.Width <= 0 || frame.Height <= 0)
                    frame = new Rectangle(0, 0, tex.Width, tex.Height / Math.Max(1, Main.npcFrameCount[n.type]));
                Vector2 orig = frame.Size() * 0.5f;
                SpriteEffects fx = n.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                float thick = isBoss ? 3.6f : 2.6f;
                Color rimCol = EffectDrawing.Emission(isBoss ? HotCrimson : BrimRed, (isBoss ? 0.98f : 0.85f) * strength * pulse * n.Opacity);

                for (int d = 0; d < 8; d++)
                    sb.Draw(tex, scrPos + dirs8[d] * thick, frame, rimCol, n.rotation, orig, n.scale, fx, 0f);

                Color bodyTint = Color.Lerp(BrimRed, CoreWhite, isBoss ? 0.34f : 0.22f) * ((isBoss ? 0.60f : 0.44f) * strength * n.Opacity);
                sb.Draw(tex, scrPos, frame, bodyTint, n.rotation, orig, n.scale, fx, 0f);
            }
            else if (isBoss)
            {
                float bDiam = MathF.Max(n.width, n.height) * 1.30f;
                sb.Draw(ring, scrPos, null, EffectDrawing.Emission(BrimRed, 0.86f * strength), time * 2.4f, ring.Size() * 0.5f, bDiam / ring.Width, SpriteEffects.None, 0f);
            }
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile pr = Main.projectile[i];
            if (!pr.active || !pr.hostile || pr.damage <= 0 || pr.Opacity <= 0.05f)
                continue;
            if (!screenBounds.Intersects(pr.Hitbox))
                continue;

            Vector2 scrPos = pr.Center - Main.screenPosition;
            Texture2D? tex = TextureAssets.Projectile[pr.type].Value;

            if (tex != null && tex.Width > 0 && tex.Height > 0)
            {
                int frames = Math.Max(1, Main.projFrames[pr.type]);
                int fh = Math.Max(1, tex.Height / frames);
                Rectangle frame = new(0, Math.Clamp(pr.frame, 0, frames - 1) * fh, tex.Width, fh);
                Vector2 orig = frame.Size() * 0.5f;
                SpriteEffects fx = pr.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                Color pRim = EffectDrawing.Emission(BrimRed, 0.96f * strength * pr.Opacity);
                for (int d = 0; d < 4; d++)
                    sb.Draw(tex, scrPos + dirs8[d] * 2.6f, frame, pRim, pr.rotation, orig, pr.scale, fx, 0f);

                sb.Draw(tex, scrPos, frame, Color.Lerp(HotCrimson, CoreWhite, 0.50f) * (0.76f * strength * pr.Opacity), pr.rotation, orig, pr.scale, fx, 0f);
            }

            float orbScale = Math.Clamp(MathF.Max(pr.width, pr.height) / 52f, 0.20f, 0.78f);
            sb.Draw(bloom, scrPos, null, EffectDrawing.Emission(BrimRed, 0.50f * strength * pr.Opacity), 0f, bloom.Size() * 0.5f, orbScale, SpriteEffects.None, 0f);
        }
    }
}

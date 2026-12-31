#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using ReLogic.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? SignusEclipseSlashShader =>
        GetShader("helluvia01/Content/Effects/SignusEclipseSlash");

    public static Effect? SignusEclipseSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/SignusEclipseSlashDissolve");

    public static Effect? SignusShadowVeilShader =>
        GetShader("helluvia01/Content/Effects/SignusShadowVeil");

    public static Effect? SignusNocturneDomainShader =>
        GetShader("helluvia01/Content/Effects/SignusNocturneDomain");

    public static readonly ParticleSystemStyle SignusCrimsonEmberParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 2, 16),
        MainColor = new Color(196, 18, 62),
        CoreColor = new Color(255, 188, 214),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle SignusAmethystShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 2, 14),
        MainColor = new Color(156, 54, 245),
        CoreColor = new Color(238, 206, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle SignusShadowOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 1, 10),
        MainColor = new Color(92, 18, 158),
        CoreColor = new Color(224, 178, 255),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle SignusIaiNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 2, 14),
        MainColor = new Color(188, 76, 255),
        CoreColor = new Color(246, 224, 255),
        Lifetime = 18,
        Drag = 0.89f,
        StretchBySpeed = 8.4f
    };

    /// <summary>
    /// Рисует обновлённый шлейф Eclipse of the Envoy (v90_1):
    /// тенево-багровое и тёмно-фиолетовое тело, чёрный теневой хвост, тёмно-фиолетовая кромка и побег фиолетовых молний!
    /// </summary>
    public static void DrawSignusEclipseSlash(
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
        float shadowEcho01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color pitchBlack = new(3, 1, 7);
        Color shadowBase = new(24, 4, 22);
        Color darkViolet = new(74, 14, 132);
        Color shadowCrimson = new(156, 12, 46);
        Color crimsonVein = new(224, 26, 78);
        Color purpleBolt = new(186, 86, 255);
        Color boltCore = new(242, 212, 255);

        float finalOp = Math.Clamp(opacity * 0.86f, 0f, 1f);

        Effect? fx = SignusEclipseSlashShader;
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
            fx.Parameters["uShadowEcho"]?.SetValue(Math.Clamp(shadowEcho01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uPitchBlack"]?.SetValue(pitchBlack.ToVector3());
            fx.Parameters["uShadowBase"]?.SetValue(shadowBase.ToVector3());
            fx.Parameters["uDarkViolet"]?.SetValue(darkViolet.ToVector3());
            fx.Parameters["uShadowCrimson"]?.SetValue(shadowCrimson.ToVector3());
            fx.Parameters["uCrimsonVein"]?.SetValue(crimsonVein.ToVector3());
            fx.Parameters["uPurpleBolt"]?.SetValue(purpleBolt.ToVector3());
            fx.Parameters["uBoltCore"]?.SetValue(boltCore.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, pitchBlack, shadowCrimson, purpleBolt, transformMatrix);
    }

    public static void DrawSignusEclipseSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color pitchBlack = new(3, 1, 7);
        Color shadowBase = new(24, 4, 22);
        Color darkViolet = new(74, 14, 132);
        Color shadowCrimson = new(156, 12, 46);
        Color purpleBolt = new(186, 86, 255);

        float finalOp = Math.Clamp(opacity * 0.86f, 0f, 1f);

        Effect? fx = SignusEclipseSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uPitchBlack"]?.SetValue(pitchBlack.ToVector3());
            fx.Parameters["uShadowBase"]?.SetValue(shadowBase.ToVector3());
            fx.Parameters["uDarkViolet"]?.SetValue(darkViolet.ToVector3());
            fx.Parameters["uShadowCrimson"]?.SetValue(shadowCrimson.ToVector3());
            fx.Parameters["uPurpleBolt"]?.SetValue(purpleBolt.ToVector3());

            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawSignusEclipseSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), 0f, 0f, seed, transformMatrix);
    }

    public static void DrawSignusShadowVeil(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float coreGlow01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color obsidianVoid = new(6, 2, 14);
        Color amethystDark = new(94, 24, 168);
        Color signusCrimson = new(196, 24, 78);
        Color signusMagenta = new(178, 72, 248);
        Color roseCore = new(244, 224, 255);

        Effect? fx = SignusShadowVeilShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCoreGlow"]?.SetValue(Math.Clamp(coreGlow01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uObsidianVoid"]?.SetValue(obsidianVoid.ToVector3());
            fx.Parameters["uAmethystDark"]?.SetValue(amethystDark.ToVector3());
            fx.Parameters["uSignusCrimson"]?.SetValue(signusCrimson.ToVector3());
            fx.Parameters["uSignusMagenta"]?.SetValue(signusMagenta.ToVector3());
            fx.Parameters["uRoseCore"]?.SetValue(roseCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(signusMagenta, opacity * 0.68f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawSignusBladeAuraAndRays(SpriteBatch sb, Player owner)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var ep = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoyPlayer>();
        if (ep.IsShadowDashForm)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float hitFlash = ep.BladeHitFlash01;
        float raysBoost = ep.BladeRaysBoost01;
        float domainBoost = (ep.IsNocturneDomainActive || ep.IsVioletSolsticeActive) ? (0.50f + ep.NocturneLightBuff01 * 0.50f) : ((ep.IsNocturneCasting || ep.IsEclipseGazeActive) ? 0.78f : 0f);
        float breath = 0.88f + 0.12f * MathF.Sin(time * 3.5f + owner.whoAmI);

        Color obsidianVoid = new(6, 2, 14);
        Color signusCrimson = new(210, 24, 78);
        Color softViolet = new(176, 86, 255);
        Color roseCore = new(246, 224, 255);

        ep.GetCurrentOdachiPose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 starWorld = ep.GetStarCoreWorld();
        Vector2 bladeMid = ep.GetBladeMidWorld();

        float mistSize = (46f + (ep.HasActivePose ? 22f : 0f) + domainBoost * 24f + hitFlash * 26f) * breath;
        DrawSignusShadowVeil(sb, bladeMid, mistSize, drawRot + time * 1.6f, 0.22f + hitFlash * 0.35f, 0.44f + (ep.HasActivePose ? 0.20f : 0f), owner.whoAmI * 4.3f);

        float starRad = (34f + (ep.HasActivePose ? 16f : 0f) + domainBoost * 26f + raysBoost * 24f + hitFlash * 38f) * breath;
        float starOp = Math.Clamp((0.38f + (ep.HasActivePose ? 0.16f : 0f) + domainBoost * 0.30f + raysBoost * 0.26f + hitFlash * 0.42f) * breath, 0f, 0.96f);
        DrawSapphireRays(sb, starWorld - Main.screenPosition, starRad, time * 3.8f + owner.whoAmI, obsidianVoid, (ep.IsNocturneDomainActive || ep.IsEclipseGazeActive || ep.IsVioletSolsticeActive) ? softViolet : signusCrimson, roseCore, starOp, 1.50f, 0.16f);

        float rayCharge = Math.Clamp(0.18f * breath + (ep.HasActivePose ? 0.16f : 0f) + domainBoost * 0.45f + raysBoost * 0.60f + hitFlash * 0.52f, 0f, 1f);
        if (rayCharge > 0.10f)
        {
            Texture2D glTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoy.GlowAssetPath).Value;
            Vector2 grip = global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoy.OdachiGrip;
            Vector2 orig = new Vector2(grip.X, flip ? (glTex.Height - grip.Y) : grip.Y);

            DrawWeaponGlowRays(
                sb, glTex, handWorld, drawRot, orig, scale,
                flip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoy.StarCoreUv,
                rayCharge,
                obsidianVoid, (ep.IsNocturneDomainActive || ep.IsEclipseGazeActive || ep.IsVioletSolsticeActive) ? softViolet : signusCrimson, roseCore,
                padScale: 2.30f,
                rayLength: MathHelper.Lerp(0.22f, 0.56f, Math.Clamp(domainBoost * 0.55f + raysBoost * 0.70f + hitFlash * 0.50f, 0f, 1f)),
                rayDensity: 12f,
                intensity: 0.52f + domainBoost * 0.55f + raysBoost * 0.68f + hitFlash * 0.48f
            );
        }
    }

    public static void SpawnSignusBurst(Vector2 centerWorld, int count = 14, float minSpeed = 5f, float maxSpeed = 20f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => SignusCrimsonEmberParticle,
                1 => SignusAmethystShardParticle,
                2 => SignusShadowOrbParticle,
                _ => SignusIaiNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.75f, 1.48f), Main.rand.Next(15, 25));
        }
    }
}

/// <summary>
/// Глобальная метка Фонаря Signus на врагах (от Phantom Barrage во время Eclipse / Eclipse+Domain · длится 12с):
/// - Над врагом (кроме сегментов червей!) парит освещающий готический фонарь Signus;
/// - +20% шанс крита, +20% сила крита, +1% урона за каждый удар (до 40 стаков пока активен фонарь);
/// - Если вызвано в Eclipse + Domain: каждый боевой фонарь арены, чей конус света достаёт до босса,
///   усиливает ВСЕ эффекты метки на +25% (`mult = 1.0 + 0.25 * hittingCones`)!
/// </summary>
public sealed class SignusLanternMarkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public int MarkTicksLeft { get; private set; }
    public int MarkStacks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;
    public int HittingArenaCones { get; private set; }

    public const int MaxMarkStacks = 40;
    public bool IsMarked => MarkTicksLeft > 0;
    public float DebuffPowerMult => 1f + 0.25f * HittingArenaCones;

    public static bool IsWormBodyOrTail(NPC npc)
    {
        if (npc.realLife >= 0 && npc.realLife != npc.whoAmI)
            return true;
        if (npc.ModNPC != null)
        {
            string tn = npc.ModNPC.GetType().Name;
            if (tn.EndsWith("Body", StringComparison.OrdinalIgnoreCase)
                || tn.EndsWith("Tail", StringComparison.OrdinalIgnoreCase)
                || tn.EndsWith("Body2", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public void ApplyMark(int durationTicks, int ownerWhoAmI)
    {
        MarkTicksLeft = Math.Max(MarkTicksLeft, durationTicks);
        OwnerWhoAmI = ownerWhoAmI;
    }

    public void SetHittingArenaCones(int count) => HittingArenaCones = Math.Max(0, count);

    public override void ResetEffects(NPC npc)
    {
        HittingArenaCones = 0;
        if (MarkTicksLeft > 0)
        {
            MarkTicksLeft--;
            if (MarkTicksLeft == 0)
            {
                MarkStacks = 0;
                OwnerWhoAmI = -1;
            }
        }
    }

    private void ApplyMarkModifiers(ref NPC.HitModifiers modifiers)
    {
        if (!IsMarked)
            return;

        float mult = DebuffPowerMult;
        // +20% шанс крита * mult (пер-таргетный доп. крит-ролл!)
        float bonusCritChance = 0.20f * mult;
        if (Main.rand.NextFloat() < bonusCritChance)
            modifiers.SetCrit();

        // +20% сила крита * mult
        modifiers.CritDamage += 0.20f * mult;

        // +1% урона за стак (до 40 стаков) * mult
        if (MarkStacks > 0)
            modifiers.FinalDamage *= 1f + (MarkStacks * 0.01f) * mult;
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        if (IsMarked)
            ApplyMarkModifiers(ref modifiers);
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (IsMarked && projectile.friendly)
            ApplyMarkModifiers(ref modifiers);
    }

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        if (IsMarked)
            MarkStacks = Math.Min(MaxMarkStacks, MarkStacks + 1);
    }

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (IsMarked && projectile.friendly)
            MarkStacks = Math.Min(MaxMarkStacks, MarkStacks + 1);
    }
}

/// <summary>
/// Управляет атмосферой и визуалом `Nocturne of the Envoy`, `Eclipse Gaze` и комбо `Eclipse + Domain` (v90_3!):
/// - В чистом `Eclipse Gaze`: существа и снаряды подсвечиваются фиолетовым контуром ТОЛЬКО если попали в конус взгляда
///   (или под фонарь-метку), а после выхода из луча подсветка держится ровно 1.0с (60 тиков)!
/// - В `Eclipse + Domain`: никаких кружащихся душ! Вместо них — резкое появление всех Z-depth фонарей с короткой вспышкой
///   и вертикальным **PixelSort** (как в шейдере, так и на самих спрайтах фонарей!), затем плавное исчезновение во тьму
///   и плавное возвращение через `Z + Opacity`! Во время `Eclipse + Domain` возвращается **вечная подсветка** всех врагов и пуль!
/// - Поддержка `Shadow Blink-Cut` в фонарь (`TryFindLanternNear` / `ShatterArenaLantern`);
/// - Поддержка `Phantom Barrage` в `Eclipse + Domain`: все боевые фонари светят фиолетовым конусом в босса (+25% силы дебаффа за каждый фонарь)!
/// </summary>
public sealed class SignusNocturneDomainSystem : ModSystem
{
    public const string LanternAssetPath = "helluvia01/Content/Assets/EclipseOfTheEnvoy/SignusNocturneLantern";
    public const string LanternGlowPath = "helluvia01/Content/Assets/EclipseOfTheEnvoy/SignusNocturneLantern_Glow";

    private struct ArenaLantern
    {
        public bool Active;
        public Vector2 BaseWorld;
        public float DepthZ;
        public float LightRadius;
        public float Phase;
        public float SpawnAnim;
        public int FlashTicks;       // Короткая вспышка + вертикальный PixelSort при резком появлении!
        public int ShatterRespawnTicks; // Если разбит Shadow Blink-Cut -> временно гаснет, затем плавно возвращается!
    }

    private struct BgLantern
    {
        public Vector2 OffsetFromAnchor;
        public float TargetDepthZ;   // Базовая глубина Z (0.18..0.62)
        public float CurrentDepthZ;  // Текущая глубина Z (для плавного Z + Opacity появления в Eclipse+Domain!)
        public float Opacity;
        public float Scale;
        public float Phase;
        public int State;            // 0 = Flash/Visible, 1 = FadingOut, 2 = HiddenDark, 3 = EmergingZ
        public int StateTimer;
        public int StateDuration;
        public int FlashTicks;
        public bool IsForeground;
    }

    private struct BgSoulStreak
    {
        public bool Active;
        public Vector2 PosScreenNorm;
        public Vector2 VelScreenNorm;
        public float DepthZ;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int ArenaLanternCount = 9;
    private const int BgLanternCount = 24;
    private const int FgLanternCount = 5;
    private const int SoulStreakCap = 18;
    private const float MinArenaSeparationPx = 420f;
    private const float BossSpotlightRangePx = 820f;
    private const int GazeRevealLingerTicks = 60; // Ровно 1.0 сек подсветки после выхода из луча Eclipse!

    private static readonly ArenaLantern[] _arenaLanterns = new ArenaLantern[ArenaLanternCount];
    private static readonly BgLantern[] _bgLanterns = new BgLantern[BgLanternCount + FgLanternCount];
    private static readonly BgSoulStreak[] _bgSouls = new BgSoulStreak[SoulStreakCap];

    // Персональные таймеры 1.0с подсветки для NPC и снарядов в Eclipse Gaze!
    private static readonly int[] _npcRevealTicks = new int[Main.maxNPCs];
    private static readonly int[] _projRevealTicks = new int[Main.maxProjectiles];

    private static Vector2 _domainAnchorCam;
    private static bool _seeded;
    private static float _visualDomain01;
    private static float _visualGaze01;
    private static float _visualSolstice01;
    private static float _pixelSortFlash01;
    private static Vector2 _smoothedGazeDir = Vector2.UnitX;
    private static int _soulSpawnTimer;

    private static readonly Color AbyssVoid = new(6, 2, 16);
    private static readonly Color SoftViolet = new(186, 118, 255);
    private static readonly Color DeepViolet = new(118, 48, 212);
    private static readonly Color OutlineViolet = new(198, 92, 255);
    private static readonly Color TenderLavender = new(238, 214, 255);

    public static float VisualDomain01 => _visualDomain01;
    public static float VisualGaze01 => _visualGaze01;
    public static float VisualSolstice01 => _visualSolstice01;
    public static bool IsAnyDarknessVisible => _visualDomain01 > 0.005f || _visualGaze01 > 0.005f || _visualSolstice01 > 0.005f;

    public static void TriggerPixelSortBurst(float strength = 1.0f) =>
        _pixelSortFlash01 = MathF.Max(_pixelSortFlash01, Math.Clamp(strength, 0.25f, 1.0f));

    /// <summary>
    /// Засеивает 9 боевых фонарей (`>=420px`) + 24 Z-depth фонаря (`>=230px`) + 5 боке.
    /// Если `abruptFlashWithPixelSort == true` (Eclipse + Domain!), все фонари РЕЗКО вспыхивают с коротким PixelSort!
    /// </summary>
    public static void SeedDomainAround(Vector2 centerWorld, bool abruptFlashWithPixelSort = false)
    {
        _seeded = true;
        _domainAnchorCam = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);

        Vector2[] baseSlots = new Vector2[]
        {
            new(165f, -30f),
            new(-340f, -150f),
            new(540f, -240f),
            new(-160f, 290f),
            new(360f, 280f),
            new(-660f, 180f),
            new(680f, 160f),
            new(100f, -390f),
            new(-540f, -400f)
        };

        float minSq = MinArenaSeparationPx * MinArenaSeparationPx;
        for (int i = 0; i < ArenaLanternCount; i++)
        {
            Vector2 chosen = centerWorld + baseSlots[i];
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector2 jitter = attempt == 0 ? Vector2.Zero : Main.rand.NextVector2Circular(85f, 70f);
                Vector2 cand = centerWorld + baseSlots[i] + jitter;
                bool ok = true;
                for (int j = 0; j < i; j++)
                {
                    if (Vector2.DistanceSquared(cand, _arenaLanterns[j].BaseWorld) < minSq)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) { chosen = cand; break; }
            }

            _arenaLanterns[i] = new ArenaLantern
            {
                Active = true,
                BaseWorld = chosen,
                DepthZ = Main.rand.NextFloat(0.90f, 1.10f),
                LightRadius = Main.rand.NextFloat(245f, 275f),
                Phase = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                SpawnAnim = abruptFlashWithPixelSort ? 1.0f : 0f,
                FlashTicks = abruptFlashWithPixelSort ? 16 : 0,
                ShatterRespawnTicks = 0
            };
        }

        const float minBgSq = 230f * 230f;
        for (int i = 0; i < BgLanternCount; i++)
        {
            float z = MathHelper.Lerp(0.18f, 0.62f, (i / (float)BgLanternCount) * 0.78f + Main.rand.NextFloat(0f, 0.22f));
            Vector2 chosenOff = new(Main.rand.NextFloat(-1150f, 1150f), Main.rand.NextFloat(-640f, 640f));
            for (int attempt = 0; attempt < 28; attempt++)
            {
                Vector2 cand = new(Main.rand.NextFloat(-1150f, 1150f), Main.rand.NextFloat(-640f, 640f));
                bool clash = false;
                for (int j = 0; j < i; j++)
                {
                    if (Vector2.DistanceSquared(cand, _bgLanterns[j].OffsetFromAnchor) < minBgSq)
                    {
                        clash = true;
                        break;
                    }
                }
                if (!clash) { chosenOff = cand; break; }
            }

            _bgLanterns[i] = new BgLantern
            {
                OffsetFromAnchor = chosenOff,
                TargetDepthZ = z,
                CurrentDepthZ = z,
                Opacity = abruptFlashWithPixelSort ? 1.0f : 1.0f,
                Scale = MathHelper.Lerp(0.30f, 0.78f, (z - 0.18f) / 0.44f),
                Phase = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                State = 0,
                StateTimer = 0,
                StateDuration = Main.rand.Next(40, 95),
                FlashTicks = abruptFlashWithPixelSort ? Main.rand.Next(12, 19) : 0,
                IsForeground = false
            };
        }

        for (int i = 0; i < FgLanternCount; i++)
        {
            float z = Main.rand.NextFloat(1.24f, 1.46f);
            float sector = ((i + 0.5f) / FgLanternCount) * 2000f - 1000f;
            _bgLanterns[BgLanternCount + i] = new BgLantern
            {
                OffsetFromAnchor = new Vector2(sector + Main.rand.NextFloat(-110f, 110f), Main.rand.NextFloat(-560f, 560f)),
                TargetDepthZ = z,
                CurrentDepthZ = z,
                Opacity = 1.0f,
                Scale = MathHelper.Lerp(1.15f, 1.50f, (z - 1.24f) / 0.22f),
                Phase = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                State = 0,
                StateTimer = 0,
                StateDuration = 90,
                FlashTicks = abruptFlashWithPixelSort ? 14 : 0,
                IsForeground = true
            };
        }

        Array.Clear(_bgSouls, 0, _bgSouls.Length);
        if (abruptFlashWithPixelSort)
            TriggerPixelSortBurst(1.0f);
    }

    private static Vector2 GetArenaLanternWorldPos(in ArenaLantern lan, float time)
    {
        float bobY = MathF.Sin(time * 1.80f + lan.Phase) * 12f;
        float bobX = MathF.Cos(time * 1.15f + lan.Phase * 1.3f) * 7f;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 parallaxShift = (lan.BaseWorld - camCenter) * (lan.DepthZ - 1.0f) * 0.14f;
        return lan.BaseWorld + parallaxShift + new Vector2(bobX, bobY);
    }

    /// <summary>
    /// Ищет активный неразбитый боевой фонарь рядом с курсором (радиус 235px) для неуязвимого Shadow Blink-Cut!
    /// </summary>
    public static bool TryFindLanternNear(Vector2 cursorWorld, out int lanternIdx, out Vector2 lanternWorld, float maxCursorDistPx = 235f)
    {
        lanternIdx = -1;
        lanternWorld = Vector2.Zero;
        if (!_seeded)
            return false;

        float time = Main.GlobalTimeWrappedHourly;
        float bestSq = maxCursorDistPx * maxCursorDistPx;

        for (int i = 0; i < ArenaLanternCount; i++)
        {
            ref readonly ArenaLantern lan = ref _arenaLanterns[i];
            if (!lan.Active || lan.ShatterRespawnTicks > 0 || lan.SpawnAnim < 0.25f)
                continue;
            Vector2 wPos = GetArenaLanternWorldPos(in lan, time);
            float dSq = Vector2.DistanceSquared(cursorWorld, wPos);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                lanternIdx = i;
                lanternWorld = wPos;
            }
        }

        return lanternIdx >= 0;
    }

    /// <summary>
    /// Разбивает боевой фонарь при ударе Shadow Blink-Cut: взрыв фиолетовых осколков, короткий PixelSort и перерождение через 3.5с!
    /// </summary>
    public static Vector2 ShatterArenaLantern(int lanternIdx)
    {
        if (!_seeded || lanternIdx < 0 || lanternIdx >= ArenaLanternCount)
            return Main.LocalPlayer.MountedCenter;

        ref ArenaLantern lan = ref _arenaLanterns[lanternIdx];
        Vector2 pos = GetArenaLanternWorldPos(in lan, Main.GlobalTimeWrappedHourly);
        lan.ShatterRespawnTicks = 210; // 3.5с до плавного возрождения
        lan.SpawnAnim = 0f;
        TriggerPixelSortBurst(0.75f);

        SignusAfterglowSystem.EmitUmbralWave(pos, Vector2.UnitY, 0f, 24f, 265f, isAmethyst: true, maxAge: 24);
        SignusAfterglowSystem.EmitUmbralWave(pos, Vector2.UnitX, 0f, 18f, 195f, isAmethyst: false, maxAge: 20);
        SignusAfterglowSystem.EmitHitImpact(pos, Vector2.UnitY, 1.18f, isCrit: true);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.22f, Volume = 1.0f }, pos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.14f, Volume = 0.96f }, pos);
            EffectDrawing.SpawnSignusBurst(pos, 32, 6.5f, 24f);
            EffectDrawing.SpawnParallaxNeedleWave(pos, 26, 14f, 58f, SoftViolet, TenderLavender, 0.87f, 8, 20, 1.48f);
        }
        return pos;
    }

    public static float EvaluatePlayerLanternLight(Vector2 playerCenter, out Vector2 nearestWorld, out float nearestDist)
    {
        nearestWorld = playerCenter;
        nearestDist = 9999f;
        if (!_seeded)
            return 0f;

        float time = Main.GlobalTimeWrappedHourly;
        float bestFactor = 0f;

        for (int i = 0; i < ArenaLanternCount; i++)
        {
            ref readonly ArenaLantern lan = ref _arenaLanterns[i];
            if (!lan.Active || lan.ShatterRespawnTicks > 0 || lan.SpawnAnim <= 0.10f) continue;
            Vector2 pos = GetArenaLanternWorldPos(in lan, time);
            float d = Vector2.Distance(playerCenter, pos);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearestWorld = pos;
            }

            float f = 1f - Math.Clamp((d - 120f) / MathF.Max(40f, lan.LightRadius - 120f), 0f, 1f);
            f = f * f * (3f - 2f * f) * lan.SpawnAnim;
            if (f > bestFactor)
                bestFactor = f;
        }

        return bestFactor;
    }

    public override void OnWorldUnload()
    {
        _seeded = false;
        _visualDomain01 = 0f;
        _visualGaze01 = 0f;
        _visualSolstice01 = 0f;
        _pixelSortFlash01 = 0f;
        Array.Clear(_arenaLanterns, 0, _arenaLanterns.Length);
        Array.Clear(_bgSouls, 0, _bgSouls.Length);
        Array.Clear(_npcRevealTicks, 0, _npcRevealTicks.Length);
        Array.Clear(_projRevealTicks, 0, _projRevealTicks.Length);
    }

    private static bool IsWorldPointInGazeCone(Vector2 playerCenter, Vector2 gazeDir, Vector2 pt, float coneLenPx)
    {
        Vector2 d = pt - playerCenter;
        float distSq = d.LengthSquared();
        // Ближний ореол игрока (195px) также подсвечивает попавших вплотную!
        if (distSq <= 195f * 195f)
            return true;
        if (distSq > coneLenPx * coneLenPx)
            return false;
        float dist = MathF.Sqrt(distSq);
        float cosA = Vector2.Dot(d / dist, gazeDir);
        return cosA >= 0.77f; // Соответствует визуальному фиолетовому конусу uGazeCone.z = 0.76f!
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_pixelSortFlash01 > 0f)
            _pixelSortFlash01 = MathF.Max(0f, _pixelSortFlash01 - 0.068f); // Короткий хлёсткий PixelSort (~15 тиков)

        // Тикаем таймеры 1.0с (60t) остаточной подсветки Eclipse Gaze
        for (int i = 0; i < Main.maxNPCs; i++)
            if (_npcRevealTicks[i] > 0) _npcRevealTicks[i]--;
        for (int i = 0; i < Main.maxProjectiles; i++)
            if (_projRevealTicks[i] > 0) _projRevealTicks[i]--;

        Player p = Main.LocalPlayer;
        float tgtDom = 0f;
        float tgtGaze = 0f;
        float tgtSol = 0f;
        bool anyActive = false;
        bool isSolsticeNow = false;
        bool isLanternSpotlightMode = false;

        if (p != null && p.active && !p.dead)
        {
            var ep = p.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoyPlayer>();
            tgtDom = ep.NocturneLanternVisualTarget01;
            tgtGaze = ep.IsEclipseGazeActive ? 1.0f : 0f;
            tgtSol = ep.VioletSolsticeVisualTarget01;
            isSolsticeNow = ep.IsVioletSolsticeAnyActive;
            isLanternSpotlightMode = ep.IsBarrageSpotlightConesActive;
            anyActive = ep.IsNocturneAnyActive || ep.IsEclipseGazeActive || ep.IsVioletSolsticeAnyActive;

            Vector2 rawAim = (Main.MouseWorld - p.MountedCenter).SafeNormalize(Vector2.UnitX * p.direction);
            _smoothedGazeDir = Vector2.Lerp(_smoothedGazeDir, rawAim, 0.24f).SafeNormalize(rawAim);
        }

        _visualDomain01 = MathHelper.Lerp(_visualDomain01, tgtDom, tgtDom > _visualDomain01 ? 0.055f : 0.06f);
        _visualGaze01 = MathHelper.Lerp(_visualGaze01, tgtGaze, tgtGaze > _visualGaze01 ? 0.08f : 0.07f);
        _visualSolstice01 = MathHelper.Lerp(_visualSolstice01, tgtSol, tgtSol > _visualSolstice01 ? 0.08f : 0.06f);

        if (_visualDomain01 < 0.004f) _visualDomain01 = 0f;
        if (_visualGaze01 < 0.004f) _visualGaze01 = 0f;
        if (_visualSolstice01 < 0.004f) _visualSolstice01 = 0f;

        if (!IsAnyDarknessVisible && !anyActive)
        {
            _seeded = false;
            return;
        }

        if (p == null || !p.active)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        // 1. Обновляем 1.0с таймеры подсветки для NPC и снарядов в Eclipse Gaze (и помеченных фонарём сверху!)
        float zoomY = MathF.Max(0.4f, Main.GameViewMatrix.Zoom.Y);
        float coneWorldLen = (0.94f * Main.screenHeight) / zoomY;

        if (_visualGaze01 > 0.04f)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.life <= 0 || n.CountsAsACritter)
                    continue;
                bool overheadLit = n.TryGetGlobalNPC<SignusLanternMarkGlobalNPC>(out var mNpc) && mNpc.IsMarked;
                if (overheadLit || IsWorldPointInGazeCone(p.MountedCenter, _smoothedGazeDir, n.Center, coneWorldLen))
                    _npcRevealTicks[i] = GazeRevealLingerTicks;
            }

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile pr = Main.projectile[i];
                if (!pr.active || !pr.hostile || pr.damage <= 0)
                    continue;
                if (IsWorldPointInGazeCone(p.MountedCenter, _smoothedGazeDir, pr.Center, coneWorldLen))
                    _projRevealTicks[i] = GazeRevealLingerTicks;
            }
        }

        // 2. Обновление 9 боевых фонарей (активны и в Nocturne Domain, и в Eclipse + Domain!)
        float lanAlpha = MathF.Max(_visualDomain01, _visualSolstice01);
        if (_seeded && lanAlpha > 0.01f)
        {
            float minSq = MinArenaSeparationPx * MinArenaSeparationPx;
            for (int i = 0; i < ArenaLanternCount; i++)
            {
                ref ArenaLantern lan = ref _arenaLanterns[i];
                if (!lan.Active) continue;
                if (lan.FlashTicks > 0) lan.FlashTicks--;

                if (lan.ShatterRespawnTicks > 0)
                {
                    lan.ShatterRespawnTicks--;
                    if (lan.ShatterRespawnTicks == 0)
                        lan.SpawnAnim = 0.05f;
                    continue;
                }

                lan.SpawnAnim = MathF.Min(1f, lan.SpawnAnim + 0.042f);

                if (Vector2.DistanceSquared(p.MountedCenter, lan.BaseWorld) > 960f * 960f)
                {
                    Vector2 moveHint = p.velocity.LengthSquared() > 4f ? Vector2.Normalize(p.velocity) : new Vector2(p.direction, 0f);
                    for (int attempt = 0; attempt < 24; attempt++)
                    {
                        Vector2 cand = p.MountedCenter + moveHint * Main.rand.NextFloat(440f, 780f) + Main.rand.NextVector2Circular(420f, 380f);
                        bool clash = false;
                        for (int j = 0; j < ArenaLanternCount; j++)
                        {
                            if (j == i || !_arenaLanterns[j].Active) continue;
                            if (Vector2.DistanceSquared(cand, _arenaLanterns[j].BaseWorld) < minSq)
                            {
                                clash = true;
                                break;
                            }
                        }
                        if (!clash)
                        {
                            lan.BaseWorld = cand;
                            lan.SpawnAnim = 0.06f;
                            break;
                        }
                    }
                }

                Vector2 wPos = GetArenaLanternWorldPos(in lan, time);
                Lighting.AddLight(wPos, new Vector3(0.84f, 0.52f, 1.28f) * (lanAlpha * lan.SpawnAnim));

                if (Main.GameUpdateCount % 10 == i % 10)
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.SignusAmethystShardParticle,
                        wPos + Main.rand.NextVector2Circular(22f, 22f),
                        new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-2.1f, -0.5f)),
                        Main.rand.NextFloat(0.42f, 0.80f), Main.rand.Next(20, 32)
                    );
                }
            }

            // 2.1. Если активен Phantom Barrage в Eclipse+Domain -> считаем, сколько фонарей светят конусом в босса (+25% силы дебаффа за каждый!)
            if (isLanternSpotlightMode)
            {
                NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(p.MountedCenter, 2200f);
                if (boss != null && boss.TryGetGlobalNPC<SignusLanternMarkGlobalNPC>(out var mark) && mark.IsMarked)
                {
                    int hits = 0;
                    for (int i = 0; i < ArenaLanternCount; i++)
                    {
                        ref readonly ArenaLantern lan = ref _arenaLanterns[i];
                        if (!lan.Active || lan.ShatterRespawnTicks > 0 || lan.SpawnAnim < 0.35f) continue;
                        Vector2 wPos = GetArenaLanternWorldPos(in lan, time);
                        if (Vector2.DistanceSquared(wPos, boss.Center) <= BossSpotlightRangePx * BossSpotlightRangePx)
                            hits++;
                    }
                    mark.SetHittingArenaCones(hits);
                }
            }
        }

        // 3. В `Eclipse + Domain`: цикл глубоких Z-depth фонарей — резкий Flash+PixelSort -> плавно во тьму -> плавно через Z + Opacity обратно!
        if (_seeded && isSolsticeNow)
        {
            for (int i = 0; i < BgLanternCount; i++)
            {
                ref BgLantern bl = ref _bgLanterns[i];
                if (bl.FlashTicks > 0) bl.FlashTicks--;
                bl.StateTimer++;

                if (bl.State == 0) // Visible / post-flash hold
                {
                    bl.Opacity = MathHelper.Lerp(bl.Opacity, 1f, 0.14f);
                    bl.CurrentDepthZ = MathHelper.Lerp(bl.CurrentDepthZ, bl.TargetDepthZ, 0.08f);
                    if (bl.StateTimer >= bl.StateDuration)
                    {
                        bl.State = 1; // -> Smooth fade into darkness
                        bl.StateTimer = 0;
                        bl.StateDuration = Main.rand.Next(65, 105);
                    }
                }
                else if (bl.State == 1) // Smooth fade into darkness + drifting deeper in Z!
                {
                    float u = Math.Clamp(bl.StateTimer / (float)Math.Max(1, bl.StateDuration), 0f, 1f);
                    float smooth = u * u * (3f - 2f * u);
                    bl.Opacity = 1f - smooth;
                    bl.CurrentDepthZ = MathHelper.Lerp(bl.TargetDepthZ, MathF.Max(0.10f, bl.TargetDepthZ * 0.58f), smooth);
                    if (bl.StateTimer >= bl.StateDuration)
                    {
                        bl.State = 2; // -> Hidden in darkness
                        bl.StateTimer = 0;
                        bl.StateDuration = Main.rand.Next(24, 52);
                        bl.Opacity = 0f;
                    }
                }
                else if (bl.State == 2) // Hidden dark pause -> gently reposition cleanly
                {
                    bl.Opacity = 0f;
                    if (bl.StateTimer >= bl.StateDuration)
                    {
                        bl.OffsetFromAnchor = new Vector2(Main.rand.NextFloat(-1150f, 1150f), Main.rand.NextFloat(-640f, 640f));
                        bl.TargetDepthZ = Main.rand.NextFloat(0.20f, 0.64f);
                        bl.CurrentDepthZ = MathF.Max(0.10f, bl.TargetDepthZ * 0.52f);
                        bl.State = 3; // -> Smooth Z + Opacity re-emergence!
                        bl.StateTimer = 0;
                        bl.StateDuration = Main.rand.Next(68, 102);
                    }
                }
                else // State 3: Smooth re-emergence via Z + Opacity!
                {
                    float u = Math.Clamp(bl.StateTimer / (float)Math.Max(1, bl.StateDuration), 0f, 1f);
                    float smooth = u * u * (3f - 2f * u);
                    bl.Opacity = smooth;
                    bl.CurrentDepthZ = MathHelper.Lerp(MathF.Max(0.10f, bl.TargetDepthZ * 0.52f), bl.TargetDepthZ, smooth);
                    if (bl.StateTimer >= bl.StateDuration)
                    {
                        bl.State = 0;
                        bl.StateTimer = 0;
                        bl.StateDuration = Main.rand.Next(45, 90);
                    }
                }
            }
        }
        else if (_seeded)
        {
            for (int i = 0; i < BgLanternCount; i++)
            {
                _bgLanterns[i].Opacity = MathHelper.Lerp(_bgLanterns[i].Opacity, 1f, 0.08f);
                _bgLanterns[i].CurrentDepthZ = MathHelper.Lerp(_bgLanterns[i].CurrentDepthZ, _bgLanterns[i].TargetDepthZ, 0.08f);
            }
        }

        // 4. Свет от игрока и конуса взгляда в Eclipse Gaze
        if (_visualGaze01 > 0.05f)
        {
            Lighting.AddLight(p.MountedCenter, new Vector3(0.74f, 0.36f, 1.15f) * _visualGaze01);
            Lighting.AddLight(p.MountedCenter + _smoothedGazeDir * 190f, new Vector3(0.58f, 0.28f, 0.96f) * _visualGaze01);
        }

        // 5. Быстрые фиолетовые души в фоне — ТОЛЬКО в чистом Nocturne Domain (НЕ в Eclipse + Domain!)
        if (_visualDomain01 > 0.22f && !isSolsticeNow && _visualSolstice01 < 0.05f)
        {
            _soulSpawnTimer--;
            if (_soulSpawnTimer <= 0)
            {
                _soulSpawnTimer = Main.rand.Next(6, 14);
                for (int i = 0; i < SoulStreakCap; i++)
                {
                    if (_bgSouls[i].Active) continue;
                    bool fromLeft = Main.rand.NextBool();
                    float z = Main.rand.NextFloat(0.18f, 0.66f);
                    float speedX = (fromLeft ? 1f : -1f) * Main.rand.NextFloat(0.018f, 0.042f) * (0.55f + z * 0.9f);
                    float speedY = Main.rand.NextFloat(-0.012f, 0.008f);
                    _bgSouls[i] = new BgSoulStreak
                    {
                        Active = true,
                        PosScreenNorm = new Vector2(fromLeft ? -0.06f : 1.06f, Main.rand.NextFloat(0.06f, 0.92f)),
                        VelScreenNorm = new Vector2(speedX, speedY),
                        DepthZ = z,
                        Age = 0,
                        MaxAge = Main.rand.Next(36, 72),
                        Seed = Main.rand.NextFloat(0f, 100f)
                    };
                    break;
                }
            }
        }

        for (int i = 0; i < SoulStreakCap; i++)
        {
            if (!_bgSouls[i].Active) continue;
            _bgSouls[i].Age++;
            _bgSouls[i].PosScreenNorm += _bgSouls[i].VelScreenNorm;
            _bgSouls[i].PosScreenNorm.Y += MathF.Sin(_bgSouls[i].Age * 0.16f + _bgSouls[i].Seed) * 0.0022f;
            if (_bgSouls[i].Age >= _bgSouls[i].MaxAge || _bgSouls[i].PosScreenNorm.X < -0.18f || _bgSouls[i].PosScreenNorm.X > 1.18f)
                _bgSouls[i].Active = false;
        }
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        float dark = MathF.Max(_visualDomain01, MathF.Max(_visualGaze01, _visualSolstice01));
        if (dark <= 0.004f)
            return;

        backgroundColor = Color.Lerp(backgroundColor, new Color(4, 1, 10), dark * 0.96f);
        tileColor = Color.Lerp(tileColor, new Color(28, 12, 48), dark * 0.78f);
    }

    public override void ModifyLightingBrightness(ref float scale)
    {
        float dark = MathF.Max(_visualDomain01, MathF.Max(_visualGaze01, _visualSolstice01));
        if (dark <= 0.004f)
            return;
        scale = MathHelper.Lerp(scale, _visualGaze01 > 0.3f ? 0.48f : 0.60f, dark);
    }

    /// <summary>
    /// Рисует готический спрайт фонаря Signus (`SignusNocturneLantern` + `_Glow`),
    /// а во время короткого `flashTicks > 0` добавляет вспышку и вертикальный спрайтовый **PixelSort**!
    /// </summary>
    private static void DrawSpriteSignusLantern(SpriteBatch sb, Vector2 scrPos, float scale, float alpha, float time, float phase, bool isDistant, int flashTicks = 0)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D lanTex = EffectDrawing.Texture(LanternAssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(LanternGlowPath).Value;
        Vector2 orig = lanTex.Size() * 0.5f;

        float pulse = 0.90f + 0.12f * MathF.Sin(time * 2.8f + phase);
        float sprScale = (isDistant ? 0.34f : 0.48f) * scale;
        float swayRot = MathF.Sin(time * 1.45f + phase) * 0.06f;

        // 1. Нежный, мягкий фиолетовый ореол
        sb.Draw(bloom, scrPos, null, EffectDrawing.Emission(DeepViolet, (isDistant ? 0.36f : 0.52f) * alpha * pulse), 0f, bloom.Size() * 0.5f, (1.42f * scale) * pulse, SpriteEffects.None, 0f);
        sb.Draw(bloom, scrPos, null, EffectDrawing.Emission(SoftViolet, (isDistant ? 0.45f : 0.66f) * alpha * pulse), 0f, bloom.Size() * 0.5f, (0.68f * scale) * pulse, SpriteEffects.None, 0f);

        // 2. Если фонарь только что резко проявился (`flashTicks > 0`) -> рисуем вертикальные PixelSort-столбцы прямо из текстуры фонаря + вспышку!
        if (flashTicks > 0)
        {
            float f01 = Math.Clamp(flashTicks / 16f, 0f, 1f);
            int cols = 10;
            int colW = Math.Max(2, lanTex.Width / cols);
            for (int c = 0; c < cols; c++)
            {
                float h = MathF.Sin(c * 17.3f + phase * 9.1f + MathF.Floor(time * 24f));
                float yShift = h * 46f * f01 * scale;
                float stretchY = 1f + MathF.Abs(h) * 1.45f * f01;
                Rectangle srcSlice = new(c * colW, 0, colW, lanTex.Height);
                Vector2 slicePos = scrPos + new Vector2(((c + 0.5f) * colW - orig.X) * sprScale, yShift);
                sb.Draw(glowTex, slicePos, srcSlice, EffectDrawing.Emission(SoftViolet, 1.35f * f01 * alpha), 0f, new Vector2(colW * 0.5f, orig.Y), new Vector2(sprScale, sprScale * stretchY), SpriteEffects.None, 0f);
            }
            EffectDrawing.DrawSharpCrossFlare(scrPos, MathHelper.PiOver2, 0.16f, 155f * scale * f01, 10f * scale, AbyssVoid, SoftViolet, TenderLavender, 0.94f * f01 * alpha, 0.35f);
        }

        // 3. Сам кованый готический спрайт + светящаяся маска `_Glow.png`
        Color bodyTint = isDistant
            ? Color.Lerp(new Color(40, 22, 68), Color.White, 0.45f) * (alpha * 0.82f)
            : Color.White * alpha;
        sb.Draw(lanTex, scrPos, null, bodyTint, swayRot, orig, sprScale, SpriteEffects.None, 0f);
        sb.Draw(glowTex, scrPos, null, EffectDrawing.Emission(SoftViolet, (isDistant ? 1.15f : 1.75f) * alpha * pulse), swayRot, orig, sprScale, SpriteEffects.None, 0f);
        sb.Draw(glowTex, scrPos, null, EffectDrawing.Emission(TenderLavender, (isDistant ? 0.55f : 0.95f) * alpha * pulse), swayRot, orig, sprScale, SpriteEffects.None, 0f);

        if (!isDistant)
            EffectDrawing.DrawSharpCrossFlare(scrPos, 0f, 0.25f, 58f * scale * pulse, 5.0f * scale, AbyssVoid, SoftViolet, TenderLavender, 0.52f * alpha, 0.72f);
    }

    /// <summary>
    /// Рисует мягкий направленный фиолетовый конус-свет (`фонарь-конус-свет`) от фонаря прямо на цель!
    /// </summary>
    private static void DrawLanternSpotlightCone(SpriteBatch sb, Vector2 fromWorld, Vector2 toWorld, float opacity, float widthAtTarget)
    {
        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        if (len < 16f || opacity <= 0.01f)
            return;

        Vector2 dir = delta / len;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        float rot = dir.ToRotation();
        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle pRect = new(0, 0, 1, 1);

        // 8 последовательных расширяющихся трапециевидных секций конуса света от фонаря к цели!
        const int segs = 8;
        for (int s = 0; s < segs; s++)
        {
            float u0 = s / (float)segs;
            float u1 = (s + 1) / (float)segs;
            float uMid = (u0 + u1) * 0.5f;
            Vector2 pStart = Vector2.Lerp(fromWorld, toWorld, u0) - Main.screenPosition;
            float segLen = (len / segs) + 2f;
            float w = MathHelper.Lerp(14f, widthAtTarget, uMid);
            float segFade = MathF.Sin(Math.Clamp(uMid, 0.08f, 0.92f) * MathHelper.Pi) * 0.72f + 0.28f;

            sb.Draw(pix, pStart, pRect, EffectDrawing.Emission(DeepViolet, 0.22f * opacity * segFade), rot, new Vector2(0f, 0.5f), new Vector2(segLen, w), SpriteEffects.None, 0f);
            sb.Draw(pix, pStart, pRect, EffectDrawing.Emission(SoftViolet, 0.28f * opacity * segFade), rot, new Vector2(0f, 0.5f), new Vector2(segLen, w * 0.52f), SpriteEffects.None, 0f);
            sb.Draw(pix, pStart, pRect, EffectDrawing.Emission(TenderLavender, 0.22f * opacity * segFade), rot, new Vector2(0f, 0.5f), new Vector2(segLen, w * 0.18f), SpriteEffects.None, 0f);
        }

        // Лёгкий светящийся блик-пятно в точке попадания света на врага/босса
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, toWorld - Main.screenPosition, null, EffectDrawing.Emission(SoftViolet, 0.36f * opacity), 0f, bloom.Size() * 0.5f, (widthAtTarget * 1.1f) / bloom.Width, SpriteEffects.None, 0f);
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || !IsAnyDarknessVisible)
            return;

        float dom = _visualDomain01;
        float sol = _visualSolstice01;
        float lanLayer = MathF.Max(dom, sol);
        float dark = MathF.Max(lanLayer, _visualGaze01);
        float time = Main.GlobalTimeWrappedHourly;
        SpriteBatch sb = Main.spriteBatch;
        float sw = MathF.Max(1f, Main.screenWidth);
        float sh = MathF.Max(1f, Main.screenHeight);
        Vector2 scrHalf = new(sw * 0.5f, sh * 0.5f);
        Vector2 camCenter = Main.screenPosition + scrHalf;
        Vector2 camDelta = camCenter - _domainAnchorCam;

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle pRect = new(0, 0, 1, 1);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        // 1. ГЛУБОКИЙ ФОН (Z-depth фонари Signus + фиолетовые души ТОЛЬКО в обычном Nocturne Domain!)
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );

        sb.Draw(pix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), pRect, new Color(4, 1, 10) * (0.52f * dark));

        if (lanLayer > 0.01f && _seeded)
        {
            float wrapW = MathF.Max(sw + 320f, 2200f);
            float wrapH = MathF.Max(sh + 280f, 1320f);
            for (int i = 0; i < BgLanternCount; i++)
            {
                ref readonly BgLantern bl = ref _bgLanterns[i];
                if (bl.Opacity <= 0.01f) continue;

                float curZ = bl.CurrentDepthZ;
                float sx = bl.OffsetFromAnchor.X - camDelta.X * curZ;
                float sy = bl.OffsetFromAnchor.Y - camDelta.Y * curZ + MathF.Sin(time * 1.3f + bl.Phase) * (10f * curZ);
                sx = ((sx + wrapW * 0.5f) % wrapW + wrapW) % wrapW - wrapW * 0.5f;
                sy = ((sy + wrapH * 0.5f) % wrapH + wrapH) % wrapH - wrapH * 0.5f;

                Vector2 scrPos = scrHalf + new Vector2(sx, sy);
                float zScale = MathHelper.Lerp(0.24f, 0.84f, Math.Clamp((curZ - 0.12f) / 0.52f, 0f, 1f));
                float depthAlpha = MathHelper.Lerp(0.28f, 0.82f, Math.Clamp((curZ - 0.12f) / 0.52f, 0f, 1f)) * bl.Opacity * lanLayer;
                DrawSpriteSignusLantern(sb, scrPos, zScale, depthAlpha, time, bl.Phase, isDistant: true, flashTicks: bl.FlashTicks);
            }
        }

        // Быстрые фиолетовые души (только в обычном Nocturne Domain; в Eclipse+Domain их нет!)
        if (dom > 0.01f && sol < 0.1f)
        {
            for (int i = 0; i < SoulStreakCap; i++)
            {
                ref readonly BgSoulStreak s = ref _bgSouls[i];
                if (!s.Active) continue;
                float p = s.Age / (float)s.MaxAge;
                float fade = MathF.Sin(p * MathHelper.Pi) * dom * MathHelper.Lerp(0.38f, 0.88f, s.DepthZ);
                if (fade <= 0.01f) continue;

                Vector2 headScr = new(s.PosScreenNorm.X * sw, s.PosScreenNorm.Y * sh);
                Vector2 velScr = new(s.VelScreenNorm.X * sw, s.VelScreenNorm.Y * sh);
                float len = MathF.Max(36f, velScr.Length() * (4.2f + s.DepthZ * 3.0f));
                float rot = velScr.ToRotation();
                float thick = MathHelper.Lerp(4.0f, 11.5f, s.DepthZ);

                Vector2 tailStart = headScr - Vector2.Normalize(velScr) * len;
                for (int seg = 0; seg < 4; seg++)
                {
                    float u0 = seg / 4f;
                    float u1 = (seg + 1) / 4f;
                    Vector2 segPos = Vector2.Lerp(tailStart, headScr, u0);
                    float segLen = len * 0.27f;
                    float segW = thick * u1;
                    sb.Draw(pix, segPos, pRect, EffectDrawing.Emission(DeepViolet, 0.65f * u1 * fade), rot, new Vector2(0f, 0.5f), new Vector2(segLen, segW * 1.45f), SpriteEffects.None, 0f);
                    sb.Draw(pix, segPos, pRect, EffectDrawing.Emission(SoftViolet, 0.88f * u1 * fade), rot, new Vector2(0f, 0.5f), new Vector2(segLen, segW * 0.68f), SpriteEffects.None, 0f);
                }
                sb.Draw(bloom, headScr, null, EffectDrawing.Emission(TenderLavender, 0.90f * fade), 0f, bloom.Size() * 0.5f, (0.28f + 0.34f * s.DepthZ), SpriteEffects.None, 0f);
            }
        }

        sb.End();

        // 2. МИРОВОЙ СЛОЙ: 9 БОЕВЫХ ГОТИЧЕСКИХ ФОНАРЕЙ SIGNUS + КОНУСЫ СВЕТА В БОССА (Phantom Barrage в Eclipse+Domain)!
        if (lanLayer > 0.01f && _seeded)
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

            Player lp = Main.LocalPlayer;
            bool spotlightMode = false;
            bool canShatterHighlight = false;
            if (lp != null && lp.active && !lp.dead && lp.HeldItem.type == ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoy>())
            {
                var ep = lp.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoyPlayer>();
                spotlightMode = ep.IsBarrageSpotlightConesActive;
                canShatterHighlight = ep.GetSkillCooldown(global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoyPlayer.SkillShadowBlinkCut) <= 0;
            }

            NPC? bossTarget = spotlightMode && lp != null
                ? global::helluvia01.Content.Mechanics.CombatTargetingHelper.FindBossOrHighestHpTarget(lp.MountedCenter, 2200f)
                : null;

            int hoveredLantern = -1;
            if (canShatterHighlight)
                TryFindLanternNear(Main.MouseWorld, out hoveredLantern, out _);

            for (int i = 0; i < ArenaLanternCount; i++)
            {
                ref readonly ArenaLantern lan = ref _arenaLanterns[i];
                if (!lan.Active || lan.ShatterRespawnTicks > 0) continue;
                float a = lanLayer * lan.SpawnAnim;
                if (a <= 0.01f) continue;

                Vector2 wPos = GetArenaLanternWorldPos(in lan, time);
                Vector2 scrPos = wPos - Main.screenPosition;
                float zScale = MathHelper.Lerp(0.90f, 1.12f, (lan.DepthZ - 0.90f) / 0.20f);

                // Если активен Phantom Barrage в Eclipse+Domain -> КАЖДЫЙ фонарь в радиусе 820px светит фиолетовым конусом прямо в босса!
                if (bossTarget != null && Vector2.DistanceSquared(wPos, bossTarget.Center) <= BossSpotlightRangePx * BossSpotlightRangePx)
                    DrawLanternSpotlightCone(sb, wPos, bossTarget.Center, a * 0.95f, MathF.Max(82f, MathF.Max(bossTarget.width, bossTarget.height) * 0.72f));

                EffectDrawing.DrawSignusShadowVeil(sb, wPos, 118f * zScale, time * 1.4f + lan.Phase, 0.78f, 0.48f * a, lan.Phase);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, wPos, lan.LightRadius * 0.52f, time * 1.4f + lan.Phase, 0f, 0.42f, 0f, (i == hoveredLantern ? TenderLavender : SoftViolet) * ((i == hoveredLantern ? 0.52f : 0.24f) * a), additive: true);
                DrawSpriteSignusLantern(sb, scrPos, zScale, a, time, lan.Phase, isDistant: false, flashTicks: lan.FlashTicks);
            }

            sb.End();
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
            "helluvia01: Nocturne / Eclipse Gaze Darkness, Outlines & Overhead Lanterns",
            delegate
            {
                DrawNocturneAndGazeScreenLayer(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    /// <summary>
    /// Рисует фиолетовую контурную подсветку врагов и снарядов ПОВЕРХ темноты + освещающие фонари сверху врагов (Phantom Barrage)!
    /// - В чистом `Eclipse Gaze`: подсвечивает ТОЛЬКО тех, кто попал в луч (или под фонарь-метку), + 1.0с после выхода!
    /// - В `Nocturne Domain` и в комбо `Eclipse + Domain`: вечная подсветка в любой ситуации!
    /// </summary>
    private static void DrawDarknessEntityOutlinesAndMarks(SpriteBatch sb, float outlineStrength, bool eternalHighlightAll, float time)
    {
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

        Vector2[] dirs8 = new Vector2[]
        {
            new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f),
            new(0.75f, 0.75f), new(-0.75f, 0.75f), new(0.75f, -0.75f), new(-0.75f, -0.75f)
        };
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Rectangle screenBounds = new((int)Main.screenPosition.X - 260, (int)Main.screenPosition.Y - 260, Main.screenWidth + 520, Main.screenHeight + 520);
        float pulse = 0.88f + 0.14f * MathF.Sin(time * 6.5f);

        // 1. ВРАГИ И БОССЫ (учитываем 1.0с таймер в чистом Eclipse, либо вечную подсветку в Domain / Eclipse+Domain!)
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.life <= 0 || n.CountsAsACritter || n.Opacity <= 0.05f)
                continue;
            if (!screenBounds.Intersects(n.Hitbox))
                continue;

            bool isMarked = n.TryGetGlobalNPC<SignusLanternMarkGlobalNPC>(out var mark) && mark.IsMarked;
            float revealVis = eternalHighlightAll ? 1.0f : (isMarked ? 1.0f : Math.Clamp(_npcRevealTicks[i] / 15f, 0f, 1f));
            float effOutline = outlineStrength * revealVis;

            if (effOutline > 0.02f)
            {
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

                    float thick = isBoss ? 3.2f : 2.4f;
                    Color rimCol = EffectDrawing.Emission(isBoss ? OutlineViolet : SoftViolet, (isBoss ? 0.90f : 0.74f) * effOutline * pulse * n.Opacity);

                    for (int d = 0; d < 8; d++)
                        sb.Draw(tex, scrPos + dirs8[d] * thick, frame, rimCol, n.rotation, orig, n.scale, fx, 0f);

                    Color bodyTint = Color.Lerp(new Color(148, 86, 224), Color.White, isBoss ? 0.42f : 0.24f) * ((isBoss ? 0.56f : 0.38f) * effOutline * n.Opacity);
                    sb.Draw(tex, scrPos, frame, bodyTint, n.rotation, orig, n.scale, fx, 0f);
                }
                else if (isBoss)
                {
                    float bRad = MathF.Max(n.width, n.height) * 0.65f;
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, n.Center, bRad, time * 2f, 0f, 1.0f, 0f, OutlineViolet * (0.78f * effOutline), additive: true);
                }
            }

            // 1.1. ОСВЕЩАЮЩИЙ ГОТИЧЕСКИЙ ФОНАРЬ СВЕРХУ КАЖДОГО ПОМЕЧЕННОГО ВРАГА (от Phantom Barrage в Eclipse / Eclipse+Domain)!
            if (isMarked && !SignusLanternMarkGlobalNPC.IsWormBodyOrTail(n))
            {
                Vector2 lanWorld = n.Top + new Vector2(0f, -68f + MathF.Sin(time * 3.2f + i) * 6f);
                Lighting.AddLight(lanWorld, new Vector3(0.95f, 0.55f, 1.35f));

                // Мягкий фиолетовый конус света вниз на врага + сам готический фонарь!
                DrawLanternSpotlightCone(sb, lanWorld, n.Center, 0.92f, MathF.Max(74f, n.width * 1.15f));
                DrawSpriteSignusLantern(sb, lanWorld - Main.screenPosition, 0.72f, 0.96f, time, i * 1.7f, isDistant: false);

                // Компактный счётчик стаков (+1% за удар до 40) и множитель фонарей-конусов над фонарём!
                string tag = mark.HittingArenaCones > 0
                    ? $"×{mark.MarkStacks} (+{25 * mark.HittingArenaCones}%)"
                    : (mark.MarkStacks > 0 ? $"×{mark.MarkStacks}" : "MARK");
                var font = FontAssets.MouseText.Value;
                Vector2 tOrig = font.MeasureString(tag) * 0.5f;
                Vector2 tPos = (lanWorld + new Vector2(0f, -34f)) - Main.screenPosition;
                sb.DrawString(font, tag, tPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, tOrig, 0.56f, SpriteEffects.None, 0f);
                sb.DrawString(font, tag, tPos, TenderLavender, 0f, tOrig, 0.56f, SpriteEffects.None, 0f);
            }
        }

        // 2. ВРАЖЕСКИЕ СНАРЯДЫ (в чистом Eclipse — только попавшие в луч + 1.0с после выхода!)
        if (outlineStrength > 0.02f)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile pr = Main.projectile[i];
                if (!pr.active || !pr.hostile || pr.damage <= 0 || pr.Opacity <= 0.05f)
                    continue;
                if (!screenBounds.Intersects(pr.Hitbox))
                    continue;

                float pReveal = eternalHighlightAll ? 1.0f : Math.Clamp(_projRevealTicks[i] / 15f, 0f, 1f);
                float pEff = outlineStrength * pReveal;
                if (pEff <= 0.02f)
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

                    Color pRim = EffectDrawing.Emission(OutlineViolet, 0.94f * pEff * pr.Opacity);
                    for (int d = 0; d < 4; d++)
                        sb.Draw(tex, scrPos + dirs8[d] * 2.4f, frame, pRim, pr.rotation, orig, pr.scale, fx, 0f);

                    sb.Draw(tex, scrPos, frame, Color.Lerp(TenderLavender, Color.White, 0.55f) * (0.68f * pEff * pr.Opacity), pr.rotation, orig, pr.scale, fx, 0f);
                }

                float orbScale = Math.Clamp(MathF.Max(pr.width, pr.height) / 56f, 0.18f, 0.72f);
                sb.Draw(bloom, scrPos, null, EffectDrawing.Emission(OutlineViolet, 0.42f * pEff * pr.Opacity), 0f, bloom.Size() * 0.5f, orbScale, SpriteEffects.None, 0f);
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

    private static void DrawNocturneAndGazeScreenLayer(SpriteBatch sb)
    {
        // Проверяем, есть ли активные пометки-фонари над врагами даже если темнота спала
        bool anyMarked = false;
        for (int i = 0; i < Main.maxNPCs && !anyMarked; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && !n.friendly && n.life > 0 && n.TryGetGlobalNPC<SignusLanternMarkGlobalNPC>(out var m) && m.IsMarked)
                anyMarked = true;
        }

        if (!IsAnyDarknessVisible && !anyMarked)
            return;

        float dom = _visualDomain01;
        float gaze = _visualGaze01;
        float sol = _visualSolstice01;
        float lanLayer = MathF.Max(dom, sol);
        float time = Main.GlobalTimeWrappedHourly;
        float sw = MathF.Max(1f, Main.screenWidth);
        float sh = MathF.Max(1f, Main.screenHeight);
        Vector2 camCenter = Main.screenPosition + new Vector2(sw * 0.5f, sh * 0.5f);
        Matrix gameMat = Main.GameViewMatrix.TransformationMatrix;

        if (IsAnyDarknessVisible)
        {
            Vector4[] lanParams = new Vector4[8];
            if (lanLayer > 0.01f && _seeded)
            {
                int[] order = new int[ArenaLanternCount];
                float[] dists = new float[ArenaLanternCount];
                for (int i = 0; i < ArenaLanternCount; i++)
                {
                    order[i] = i;
                    if (!_arenaLanterns[i].Active || _arenaLanterns[i].ShatterRespawnTicks > 0) { dists[i] = float.MaxValue; continue; }
                    Vector2 wPos = GetArenaLanternWorldPos(in _arenaLanterns[i], time);
                    dists[i] = Vector2.DistanceSquared(wPos, camCenter);
                }
                Array.Sort(dists, order);

                int filled = 0;
                for (int k = 0; k < ArenaLanternCount && filled < 8; k++)
                {
                    ref readonly ArenaLantern lan = ref _arenaLanterns[order[k]];
                    if (!lan.Active || lan.ShatterRespawnTicks > 0 || lan.SpawnAnim <= 0.01f) continue;

                    Vector2 wPos = GetArenaLanternWorldPos(in lan, time);
                    Vector2 viewPos = Vector2.Transform(wPos - Main.screenPosition, gameMat);
                    Vector2 uv = new(viewPos.X / sw, viewPos.Y / sh);
                    float radUv = (lan.LightRadius * 1.18f * Main.GameViewMatrix.Zoom.Y) / sh;
                    lanParams[filled++] = new Vector4(uv.X, uv.Y, radUv, lan.SpawnAnim);
                }
            }

            Vector4 playerHalo = Vector4.Zero;
            Vector4 gazeCone = Vector4.Zero;
            Player lp = Main.LocalPlayer;
            if (lp != null && lp.active && !lp.dead)
            {
                Vector2 pView = Vector2.Transform(lp.MountedCenter - Main.screenPosition, gameMat);
                float haloPx = MathHelper.Lerp(135f, 225f, gaze);
                playerHalo = new Vector4(pView.X / sw, pView.Y / sh, (haloPx * Main.GameViewMatrix.Zoom.Y) / sh, MathHelper.Lerp(0.72f, 1.0f, gaze));

                if (gaze > 0.01f)
                {
                    Vector2 dir = _smoothedGazeDir.SafeNormalize(Vector2.UnitX);
                    gazeCone = new Vector4(dir.X, dir.Y, 0.76f, 0.94f);
                }
            }

            Texture2D pix = TextureAssets.MagicPixel.Value;
            Effect? fx = EffectDrawing.SignusNocturneDomainShader;
            if (fx != null)
            {
                fx.Parameters["uTime"]?.SetValue(time);
                fx.Parameters["uDomain01"]?.SetValue(dom);
                fx.Parameters["uGaze01"]?.SetValue(gaze);
                fx.Parameters["uSolstice01"]?.SetValue(sol);
                fx.Parameters["uPixelSort01"]?.SetValue(_pixelSortFlash01);
                fx.Parameters["uAspect"]?.SetValue(sw / sh);
                fx.Parameters["uLantern0"]?.SetValue(lanParams[0]);
                fx.Parameters["uLantern1"]?.SetValue(lanParams[1]);
                fx.Parameters["uLantern2"]?.SetValue(lanParams[2]);
                fx.Parameters["uLantern3"]?.SetValue(lanParams[3]);
                fx.Parameters["uLantern4"]?.SetValue(lanParams[4]);
                fx.Parameters["uLantern5"]?.SetValue(lanParams[5]);
                fx.Parameters["uLantern6"]?.SetValue(lanParams[6]);
                fx.Parameters["uLantern7"]?.SetValue(lanParams[7]);
                fx.Parameters["uPlayerHalo"]?.SetValue(playerHalo);
                fx.Parameters["uGazeCone"]?.SetValue(gazeCone);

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
                sb.Draw(pix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.White);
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
                float d = MathF.Max(lanLayer, gaze);
                sb.Draw(pix, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Color(8, 2, 16) * (0.68f * d));
            }

            // Мягкие вращающиеся s_rays Фиолетового Солнца слева сверху в Eclipse + Domain
            if (sol > 0.02f)
            {
                Vector2 sunScr = new(sw * 0.105f, sh * 0.135f);
                EffectDrawing.DrawSapphireRays(sb, sunScr, 295f * sol, time * 0.45f, AbyssVoid, SoftViolet, TenderLavender, 0.72f * sol, 1.38f, 0.22f);
                EffectDrawing.DrawSapphireRays(sb, sunScr, 210f * sol, -time * 0.35f, AbyssVoid, DeepViolet, TenderLavender, 0.56f * sol, 1.28f, 0.18f);
            }
        }

        // Вечная подсветка работает в обычном Nocturne Domain И в Eclipse + Domain; в чистом Eclipse — только по лучу (+1с)!
        bool eternalHighlight = dom > 0.15f || sol > 0.15f;
        float outlineStrength = Math.Clamp(MathF.Max(dom * 0.85f, MathF.Max(gaze * 1.0f, sol * 1.0f)), 0f, 1f);
        DrawDarknessEntityOutlinesAndMarks(sb, outlineStrength, eternalHighlight, time);

        // 5 мягких переднеплановых боке-фонарей
        if (lanLayer > 0.01f && _seeded)
        {
            Vector2 camDelta = camCenter - _domainAnchorCam;
            Vector2 scrHalf = new(sw * 0.5f, sh * 0.5f);
            float wrapW = MathF.Max(sw + 420f, 2200f);
            float wrapH = MathF.Max(sh + 360f, 1320f);
            Texture2D bloom = EffectDrawing.SoftBloomCircle;

            for (int i = 0; i < FgLanternCount; i++)
            {
                ref readonly BgLantern fl = ref _bgLanterns[BgLanternCount + i];
                float sx = fl.OffsetFromAnchor.X - camDelta.X * fl.CurrentDepthZ;
                float sy = fl.OffsetFromAnchor.Y - camDelta.Y * fl.CurrentDepthZ + MathF.Sin(time * 1.1f + fl.Phase) * 16f;
                sx = ((sx + wrapW * 0.5f) % wrapW + wrapW) % wrapW - wrapW * 0.5f;
                sy = ((sy + wrapH * 0.5f) % wrapH + wrapH) % wrapH - wrapH * 0.5f;
                Vector2 fgPos = scrHalf + new Vector2(sx, sy);

                float pulse = 0.88f + 0.12f * MathF.Sin(time * 2.2f + fl.Phase);
                sb.Draw(bloom, fgPos, null, EffectDrawing.Emission(SoftViolet, 0.22f * lanLayer * pulse), 0f, bloom.Size() * 0.5f, fl.Scale * 0.90f, SpriteEffects.None, 0f);
                sb.Draw(bloom, fgPos, null, EffectDrawing.Emission(TenderLavender, 0.14f * lanLayer * pulse), 0f, bloom.Size() * 0.5f, fl.Scale * 0.34f, SpriteEffects.None, 0f);
            }
        }
    }
}

/// <summary>
/// Управляет шлейфами, теневыми швами, 2.5D волнами, формой тени и ударными s_rays для Eclipse of the Envoy.
/// </summary>
public sealed class SignusAfterglowSystem : ModSystem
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
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct ShadowSeamEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct UmbralWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public bool IsAmethyst;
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

    private struct ShadowTrailNode
    {
        public Vector2 PosWorld;
        public int Age;
    }

    private static readonly Color ObsidianVoid = new(6, 2, 14);
    private static readonly Color AmethystDark = new(96, 20, 174);
    private static readonly Color SignusCrimson = new(210, 24, 78);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color RoseCore = new(246, 224, 255);

    private const int SlashCap = 52;
    private const int SeamCap = 48;
    private const int WaveCap = 44;
    private const int HitCap = 48;
    private const int FormTrailCap = 42;
    private const int FormTrailMaxAge = 22;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly ShadowSeamEntry[] _seams = new ShadowSeamEntry[SeamCap];
    private static readonly UmbralWaveEntry[] _waves = new UmbralWaveEntry[WaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _slashCur, _seamCur, _waveCur, _hitCur;

    private static readonly ShadowTrailNode[] _formTrail = new ShadowTrailNode[FormTrailCap];
    private static int _formTrailCount;
    private static Vector2 _formHeadWorld;
    private static Vector2 _formHeadDir = Vector2.UnitX;
    private static int _formHeadActiveTicks;

    public static void RecordShadowFormNode(Vector2 worldPos, Vector2 moveDir)
    {
        if (Main.dedServ)
            return;

        _formHeadWorld = worldPos;
        if (moveDir.LengthSquared() > 0.04f)
            _formHeadDir = Vector2.Normalize(moveDir);
        _formHeadActiveTicks = 3;

        int keep = Math.Min(_formTrailCount, FormTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _formTrail[i] = _formTrail[i - 1];
        _formTrail[0] = new ShadowTrailNode { PosWorld = worldPos, Age = 0 };
        _formTrailCount = keep + 1;
    }

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.90f,
        int maxAge = 30,
        float? seedOverride = null)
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
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitShadowSeam(Vector2 fromWorld, Vector2 toWorld, float widthPx = 12f, int maxAge = 26)
    {
        if (Main.dedServ)
            return;

        _seams[_seamCur] = new ShadowSeamEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _seamCur = (_seamCur + 1) % SeamCap;

        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        int cnt = Math.Clamp((int)(len / 34f), 6, 20);
        Vector2 dir = len > 4f ? (delta / len) : Vector2.UnitX;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        for (int i = 0; i < cnt; i++)
        {
            Vector2 pt = Vector2.Lerp(fromWorld, toWorld, Main.rand.NextFloat(0.05f, 0.95f)) + perp * Main.rand.NextFloat(-16f, 16f);
            Vector2 vel = perp * Main.rand.NextFloat(-6.5f, 6.5f) + dir * Main.rand.NextFloat(-2f, 5f);
            ParticleSystemStyle st = (i % 3) switch
            {
                0 => EffectDrawing.SignusCrimsonEmberParticle,
                1 => EffectDrawing.SignusAmethystShardParticle,
                _ => EffectDrawing.SignusIaiNeedleParticle
            };
            ParticleSystem.Spawn(st, pt, vel, Main.rand.NextFloat(0.74f, 1.46f), Main.rand.Next(14, 24));
        }
    }

    public static void EmitUmbralWave(
        Vector2 worldPos,
        Vector2 axisDir,
        float driftSpeed = 0f,
        float startRad = 22f,
        float endRad = 155f,
        bool isAmethyst = false,
        int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new UmbralWaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            IsAmethyst = isAmethyst,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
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
            MaxAge = (int)MathF.Round(MathHelper.Lerp(13f, 23f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(7f, 20f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnSignusBurst(hitWorld, burstCnt, 5f, 14f + pwr * 12f);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(MathHelper.Lerp(9f, 24f, Math.Clamp(pwr, 0f, 1f))),
            11f, 36f + pwr * 24f, isCrit ? SignusCrimson : PurpleBolt, RoseCore, 0.88f, 7, 16, 1.18f + pwr * 0.44f
        );
    }

    public static void EmitShadowSeverBlowout(Vector2 entryPos, Vector2 targetCenter, Vector2 severDir, float power01 = 1.12f)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01, 0.65f, 1.32f);
        Vector2 dir = severDir.SafeNormalize((targetCenter - entryPos).SafeNormalize(Vector2.UnitX));
        float dirAng = dir.ToRotation();
        Vector2 exitOrigin = targetCenter + dir * 18f;

        EmitShadowSeam(targetCenter - dir * 140f, targetCenter + dir * (440f * pwr), widthPx: 15f * pwr, maxAge: 28);
        for (int k = 0; k < 5; k++)
        {
            float frac = (k / 4f) * 2f - 1f;
            float ang = dirAng + frac * 0.62f + Main.rand.NextFloat(-0.08f, 0.08f);
            EmitShadowSeam(exitOrigin, exitOrigin + ang.ToRotationVector2() * (Main.rand.NextFloat(210f, 410f) * pwr), widthPx: 7.5f * pwr, maxAge: Main.rand.Next(18, 26));
        }

        EmitUmbralWave(exitOrigin + dir * 12f, dir, 3.0f, 26f, 195f * pwr, isAmethyst: false, maxAge: 24);
        EmitUmbralWave(exitOrigin + dir * 48f, dir, 5.4f, 18f, 145f * pwr, isAmethyst: true, maxAge: 20);

        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 28, 15f, 64f * pwr, SignusCrimson, RoseCore, 0.87f, 8, 21, 1.52f * pwr, coneAngle: dirAng, coneSpread: 1.25f);
        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 18, 13f, 52f * pwr, PurpleBolt, RoseCore, 0.87f, 8, 19, 1.38f * pwr, coneAngle: dirAng, coneSpread: 1.40f);
        EffectDrawing.SpawnSignusBurst(exitOrigin, 24, 7f, 25f);

        EmitHitImpact(targetCenter, dir, power01: 1.20f, isCrit: true);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.14f, Volume = 1.0f }, targetCenter);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_seams, 0, _seams.Length);
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_hits, 0, _hits.Length);
        _formTrailCount = 0;
        _formHeadActiveTicks = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_formHeadActiveTicks > 0)
            _formHeadActiveTicks--;

        int alive = 0;
        for (int i = 0; i < _formTrailCount; i++)
        {
            _formTrail[i].Age++;
            if (_formTrail[i].Age < FormTrailMaxAge)
                _formTrail[alive++] = _formTrail[i];
        }
        _formTrailCount = alive;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age <= 14 && _slashes[i].Age % 3 == 0)
            {
                ref readonly SlashEntry s = ref _slashes[i];
                float a = s.Angle - s.SwingDir * Main.rand.NextFloat(0.06f, s.ArcLength * 0.78f);
                float la = a - s.EllipseRot;
                float rad = s.RadiusPx * Main.rand.NextFloat(0.56f, 0.96f);
                Vector2 pt = s.PivotWorld + new Vector2(MathF.Cos(la) * rad, MathF.Sin(la) * rad * s.ScaleY).RotatedBy(s.EllipseRot);
                ParticleSystem.Spawn(
                    i % 2 == 0 ? EffectDrawing.SignusCrimsonEmberParticle : EffectDrawing.SignusAmethystShardParticle,
                    pt, new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-4.8f, -1.0f)),
                    Main.rand.NextFloat(0.68f, 1.32f), Main.rand.Next(14, 24)
                );
            }
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < SeamCap; i++)
        {
            if (!_seams[i].Active) continue;
            _seams[i].Age++;
            if (_seams[i].Age >= _seams[i].MaxAge)
                _seams[i].Active = false;
        }

        for (int i = 0; i < WaveCap; i++)
        {
            if (!_waves[i].Active) continue;
            _waves[i].Age++;
            _waves[i].PosWorld += _waves[i].DriftVel;
            _waves[i].DriftVel *= 0.91f;
            if (_waves[i].Age >= _waves[i].MaxAge)
                _waves[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge)
                _hits[i].Active = false;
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
            "helluvia01: Eclipse of the Envoy Impacts, Shadow Form & Blade Aura",
            delegate
            {
                DrawSignusOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawShadowFormAndTrail(SpriteBatch sb, float time)
    {
        if (_formTrailCount >= 3)
        {
            Vector2[] pts = new Vector2[_formTrailCount];
            for (int i = 0; i < _formTrailCount; i++)
                pts[i] = _formTrail[i].PosWorld;

            float newestFade = 1f - Math.Clamp(_formTrail[0].Age / (float)FormTrailMaxAge, 0f, 1f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 66f * newestFade, ObsidianVoid, AmethystDark, SignusCrimson, 0.88f * newestFade, 0.56f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 30f * newestFade, ObsidianVoid, PurpleBolt, SignusCrimson, 0.94f * newestFade, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 11f * newestFade, PurpleBolt, RoseCore, RoseCore, 0.96f * newestFade, 0.86f);
        }

        if (_formHeadActiveTicks > 0)
        {
            Vector2 dir = _formHeadDir.SafeNormalize(Vector2.UnitX);
            float ang = dir.ToRotation();
            float pulse = 0.92f + 0.12f * MathF.Sin(time * 28f);

            EffectDrawing.DrawSignusShadowVeil(sb, _formHeadWorld, 146f * pulse, ang + time * 4f, 0.60f, 0.90f, 11.7f);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld + dir * 10f, 48f * pulse, time * 13f, 0f, 1.24f, ang, SignusCrimson * 0.92f, additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld - dir * 20f, 66f * pulse, -time * 11f, 0f, 1.24f, ang, PurpleBolt * 0.86f, additive: true);

            Vector2 coreScr = _formHeadWorld - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, coreScr, 138f * pulse, time * 7.6f, ObsidianVoid, PurpleBolt, RoseCore, 1.02f, 1.64f, 0.20f);
            EffectDrawing.DrawSharpCrossFlare((_formHeadWorld + dir * 68f) - Main.screenPosition, ang, 0.16f, 255f * pulse, 18f, ObsidianVoid, SignusCrimson, RoseCore, 0.98f, 0.22f);
        }
    }

    private static void DrawSignusOverlay(SpriteBatch sb)
    {
        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.EclipseOfTheEnvoy>();

        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++) if (_hits[i].Active) anyHits = true;
        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++) if (_waves[i].Active) anyWaves = true;
        bool anyForm = _formTrailCount >= 2 || _formHeadActiveTicks > 0;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == itemType)
                anyHolder = true;
        }

        if (!anyHits && !anyWaves && !anyForm && !anyHolder)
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

        if (anyWaves)
        {
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly UmbralWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.5f);
                float fade = MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color pri = w.IsAmethyst ? PurpleBolt : SignusCrimson;
                Color sec = w.IsAmethyst ? SignusCrimson : PurpleBolt;

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 9.5f + w.Seed, 0f, 1.24f, w.AxisAngle, pri * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle, RoseCore * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 6.8f, 0f, 1.24f, w.AxisAngle, sec * (0.64f * fade), additive: true);
            }
        }

        if (anyForm)
            DrawShadowFormAndTrail(sb, time);

        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != itemType)
                    continue;
                EffectDrawing.DrawSignusBladeAuraAndRays(sb, pl);
            }
        }

        if (anyHits)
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

                EffectDrawing.DrawSignusShadowVeil(
                    sb, h.PosWorld,
                    MathHelper.Lerp(74f, 175f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.60f, 1.28f, easeOut),
                    h.HitAngle + p * 1.4f, 0.50f, 0.78f * fade, h.Seed
                );

                float outerRad = MathHelper.Lerp(98f, 340f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.0f + pwr * 2.2f),
                    ObsidianVoid, SignusCrimson, RoseCore,
                    (0.84f + 0.42f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.82f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );

                if (pwr >= 0.54f)
                {
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad * 0.72f, -h.Seed * 1.4f - time * 5.2f,
                        ObsidianVoid, PurpleBolt, RoseCore,
                        (0.74f + 0.40f * (pwr - 0.35f)) * fade, 1.56f, 0.16f
                    );
                }

                float ringRad = MathHelper.Lerp(38f, 134f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.16f, easeOut);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad, time * 7.2f + h.Seed, 0f, 1.06f, h.HitAngle, SignusCrimson * (0.90f * fade), additive: true);
                if (h.IsCrit || pwr >= 0.78f)
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad * 0.78f, -time * 8.4f, 0.90f, 0.36f, h.HitAngle + MathHelper.PiOver2, PurpleBolt * (0.86f * fade), additive: true);

                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(115f, 350f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(8.5f, 19f, Math.Clamp(pwr, 0f, 1f)),
                    ObsidianVoid, SignusCrimson, RoseCore,
                    opacity: (0.88f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.78f : 0.56f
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

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < SeamCap && !any; i++) if (_seams[i].Active) any = true;
        if (!any)
            return;

        float time = Main.GlobalTimeWrappedHourly;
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
            float diss = MathF.Pow(p, 0.88f);
            float op = s.StartOpacity * (1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f));
            if (op <= 0.01f) continue;

            EffectDrawing.DrawSignusEclipseSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, diss, s.Seed
            );
        }

        Vector2[] seamHalfA = new Vector2[5];
        Vector2[] seamHalfB = new Vector2[5];
        for (int i = 0; i < SeamCap; i++)
        {
            ref readonly ShadowSeamEntry c = ref _seams[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float fade = 1f - p * p;

            Vector2 delta = c.ToWorld - c.FromWorld;
            float len = delta.Length();
            if (len < 12f) continue;

            Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
            for (int k = 0; k < 5; k++)
            {
                float u = k / 4f;
                seamHalfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                seamHalfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
            }

            float w = MathF.Max(5f, c.WidthPx * 1.65f * fade);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfA[0], seamHalfA.AsSpan(1, 4), w, ObsidianVoid, SignusCrimson, PurpleBolt, 0.94f * fade, 0.70f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfB[0], seamHalfB.AsSpan(1, 4), w, ObsidianVoid, SignusCrimson, PurpleBolt, 0.94f * fade, 0.70f);

            EffectDrawing.DrawUltraHDLightning(
                sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + c.Seed,
                thicknessPx: MathF.Max(1.6f, c.WidthPx * 0.34f * fade),
                maxDisplacementPx: 18f,
                opacity: 0.92f * fade,
                darkShadowColor: ObsidianVoid,
                primaryGlowColor: PurpleBolt,
                coreColor: RoseCore,
                spawnBranches: c.WidthPx >= 10f
            );
        }

        sb.End();
    }
}

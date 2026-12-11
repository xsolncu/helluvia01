#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class BloodShepherdVisualSystem : ModSystem
{
    public const string CenserSpritePath = "helluvia01/Content/Assets/PerkEffects/BloodShepherdCenser";
    public const string ChainLinkSpritePath = "helluvia01/Content/Assets/PerkEffects/BloodyChainLink";
    public const string SeraphSpritePath = "helluvia01/Content/Assets/PerkEffects/BloodShepherdSeraph";

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int barsIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Entity Health Bars"));
        if (barsIndex == -1)
            barsIndex = layers.Count;

        layers.Insert(barsIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Covenant of the Blood Shepherd",
            delegate
            {
                Player player = Main.LocalPlayer;
                if (player is { active: true, dead: false } && player.TryGetModPlayer(out BloodShepherdPlayer bsp))
                    DrawBloodShepherdEffects(Main.spriteBatch, player, bsp);

                return true;
            },
            InterfaceScaleType.Game
        ));
    }

  private static void DrawBloodShepherdEffects(SpriteBatch sb, Player player, BloodShepherdPlayer bsp)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float time = Main.GlobalTimeWrappedHourly;

        Color voidBlack = new(8, 0, 3);
        Color deepCrimson = new(165, 10, 30);
        Color bloodCrimson = new(245, 28, 60);

        // 1. Кровавые облака (Плата после взрыва Серафимов) на базе SumiInkBleed.fx
        var clouds = bsp.BloodClouds;
        for (int i = 0; i < clouds.Count; i++)
        {
            var cloud = clouds[i];
            float life = cloud.AgeTicks / (float)cloud.MaxTicks;
            float spread = MathHelper.SmoothStep(0.15f, 1.0f, Math.Clamp(cloud.AgeTicks / 24f, 0f, 1f));
            float fade = Math.Clamp((1f - life) / 0.22f, 0f, 1f) * Math.Clamp(cloud.AgeTicks / 10f, 0f, 1f);

            if (EffectDrawing.GetShader("helluvia01/Content/Effects/SumiInkBleed") != null)
            {
                EffectDrawing.DrawBloodMiasmaZone(
                    sb: sb,
                    worldCenter: cloud.Center,
                    radiusPx: cloud.Radius,
                    seed: 13.7f + i * 7.3f,
                    spreadProgress: spread,
                    fadeAlpha: fade * 0.92f
                );
            }
            else
            {
                float alpha = MathF.Sin(Math.Clamp(life, 0f, 1f) * MathHelper.Pi);
                Vector2 centerScreen = cloud.Center - Main.screenPosition;
                float pulse = 0.94f + 0.06f * MathF.Sin(time * 6f + i * 1.7f);
                float diameter = cloud.Radius * 2f * pulse;

                sb.Draw(bloom, centerScreen, null, EffectDrawing.Surface(voidBlack, 0.62f * alpha),
                    0f, bloom.Size() * 0.5f, diameter / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, centerScreen, null, EffectDrawing.Emission(deepCrimson, 0.36f * alpha),
                    0f, bloom.Size() * 0.5f, (diameter * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(ring, centerScreen, null, EffectDrawing.Emission(bloodCrimson, 0.45f * alpha),
                    time * 0.8f, ring.Size() * 0.5f, diameter / ring.Width, SpriteEffects.None, 0f);
            }
        }

        if (bsp.ActiveProfile == null)
            return;

        Vector2 censerScreen = bsp.CenserWorldPos - Main.screenPosition;
        Vector2 chainStartScreen = censerScreen + new Vector2(0f, 10f);

        int targetId = bsp.TetherTargetProjWhoAmI;
        float rawProgress = bsp.TetherProgress;
        bool isHarvesting = targetId >= 0 && rawProgress > 0f;
        // Плавная кривая разгона за 5 секунд трансформации
        float smoothCharge = isHarvesting ? MathHelper.SmoothStep(0f, 1f, rawProgress) : 0f;

        // 2. Постоянные цепи ко всем 4 привязанным саммонам игрока
        var boundMinions = bsp.BoundMinions;
        bool hasLinkTex = ModContent.HasAsset(ChainLinkSpritePath);
        Texture2D? linkTex = hasLinkTex
            ? ModContent.Request<Texture2D>(ChainLinkSpritePath, AssetRequestMode.ImmediateLoad).Value
            : null;

        for (int i = 0; i < boundMinions.Count; i++)
        {
            int projId = boundMinions[i];
            if (projId < 0 || projId >= Main.maxProjectiles)
                continue;

            Projectile minion = Main.projectile[projId];
            if (!minion.active || minion.owner != player.whoAmI || !minion.minion)
                continue;

            Vector2 minionScreen = minion.Center - Main.screenPosition;
            bool alreadySeraph = minion.TryGetGlobalProjectile(out BloodShepherdGlobalProjectile? mgp) && mgp.IsBloodSeraph;
            bool isTransformingThis = isHarvesting && !alreadySeraph && minion.whoAmI == targetId;

            float sag = Math.Clamp(Vector2.Distance(chainStartScreen, minionScreen) * (isTransformingThis ? 0.20f : 0.26f), 14f, 40f);
            float chainScale = isTransformingThis ? (0.25f + 0.03f * smoothCharge) : 0.20f;
            float chainOpacity = isTransformingThis ? 0.98f : 0.68f;
            Color chainTint = isTransformingThis ? Color.White : new Color(175, 160, 165);
            Color chainGlow = isTransformingThis
                ? Color.Lerp(deepCrimson, bloodCrimson, smoothCharge)
                : new Color(135, 10, 26);

            if (linkTex != null)
            {
                EffectDrawing.DrawChainTether(
                    sb: sb,
                    linkTex: linkTex,
                    startScreen: chainStartScreen,
                    endScreen: minionScreen,
                    time: time + i * 0.9f,
                    sagPx: sag,
                    scale: chainScale,
                    overlapRatio: 0.28f,
                    tintColor: chainTint,
                    crimsonGlowColor: chainGlow,
                    opacity: chainOpacity
                );
            }
            else
            {
                EffectDrawing.DrawVoidSlackTether(
                    sb: sb,
                    startScreen: chainStartScreen,
                    endScreen: minionScreen,
                    time: time + i * 0.9f,
                    opacity: chainOpacity,
                    darkColor: voidBlack,
                    crimsonColor: chainGlow,
                    sagPx: sag
                );
            }

            // Эффекты ритуала рисуются ТОЛЬКО на одном конкретном миньоне, который сейчас обращается
            if (isTransformingThis)
            {
                // На второй половине 5-секундного ритуала по цепи бьёт багровая молния
                if (rawProgress > 0.45f)
                {
                    float boltAlpha = MathHelper.SmoothStep(0f, 0.85f, (rawProgress - 0.45f) / 0.55f);
                    EffectDrawing.DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: chainStartScreen,
                        endScreenPos: minionScreen,
                        seed: MathF.Floor(time * 18f) * 3.1f,
                        thicknessPx: 2.6f,
                        maxDisplacementPx: 14f,
                        opacity: boltAlpha,
                        darkShadowColor: voidBlack,
                        primaryGlowColor: bloodCrimson,
                        coreColor: new Color(255, 200, 210),
                        spawnBranches: false,
                        sagPx: sag,
                        tetherTime: time + i * 0.9f
                    );
                }

                // Единственная звезда строго в центре целевого миньона, плавно разгорающаяся за 5 секунд
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: minionScreen,
                    forwardRotation: time * (1.8f + 2.4f * smoothCharge),
                    progress: 0.16f,
                    maxLengthPx: 58f * smoothCharge,
                    maxThicknessPx: 9.5f * smoothCharge,
                    darkColor: voidBlack,
                    glowColor: bloodCrimson,
                    coreColor: Color.White,
                    opacity: 0.95f * smoothCharge
                );
            }
        }

        // 3. Ультимативная отрисовка кадильницы над головой игрока
        // Частота сердцебиения и сила пульсации плавно нарастают в течение 5 секунд трансформации
        float beatFreq = MathHelper.Lerp(1.35f, 3.15f, smoothCharge);
        float heartbeat = EffectDrawing.EvaluateHeartbeatPulse(time, beatFreq);
        float pulseBoost = MathHelper.Lerp(1.0f, 1.55f, smoothCharge);
        float censerPulse = (0.88f + 0.34f * heartbeat) * pulseBoost;

        // 3.1. Вихрь всасывания плавно увеличивается и ускоряется за 5 секунд
        float vortexDiam = MathHelper.Lerp(72f, 108f, smoothCharge);
        float vortexIntensity = MathHelper.Lerp(0.36f, 0.66f, smoothCharge);
        float vortexSpeed = MathHelper.Lerp(1.25f, 2.75f, smoothCharge);

        EffectDrawing.DrawAccretionVortex(
            worldCenter: bsp.CenserWorldPos + new Vector2(0f, 3f),
            diameterPx: vortexDiam,
            intensity: vortexIntensity,
            suctionSpeed: vortexSpeed,
            darkColor: new Color(6, 0, 2),
            primaryColor: new Color(185, 14, 38),
            coreColor: new Color(245, 95, 115)
        );

        EffectDrawing.DrawVortexSuctionArms(
            sb: sb,
            centerScreen: censerScreen + new Vector2(0f, 3f),
            time: time * MathHelper.Lerp(1.0f, 2.15f, smoothCharge),
            armCount: isHarvesting ? 5 : 4,
            outerRadiusPx: MathHelper.Lerp(31f, 45f, smoothCharge),
            innerRadiusPx: 5f,
            twistRadians: MathHelper.Lerp(2.1f, 2.85f, smoothCharge),
            maxThicknessPx: MathHelper.Lerp(3.4f, 5.2f, smoothCharge),
            darkColor: voidBlack,
            glowColor: deepCrimson,
            coreColor: bloodCrimson,
            opacity: MathHelper.Lerp(0.28f, 0.48f, smoothCharge)
        );

        if (ModContent.HasAsset(CenserSpritePath))
        {
            Texture2D censerTex = ModContent.Request<Texture2D>(CenserSpritePath, AssetRequestMode.ImmediateLoad).Value;
            Vector2 hangOrigin = new(censerTex.Width * 0.5f, censerTex.Height * 0.22f);
            float swingAngle = bsp.CenserSwingAngle;
            float censerScale = censerTex.Height > 64 ? 50f / censerTex.Height : 1f;
            Vector2 pivotScreen = censerScreen + new Vector2(0f, -10f);

            // 3.2. Шейдерный Motion Blur + пульсирующее селективное свечение крови внутри чаши (CrimsonPulseBlur.fx)
            EffectDrawing.DrawCrimsonPulseSprite(
                texture: censerTex,
                screenPos: pivotScreen,
                origin: hangOrigin,
                rotation: swingAngle,
                scale: censerScale,
                worldVelocity: bsp.CenserVelocity * 4.5f,
                pulse: heartbeat * pulseBoost,
                opacity: 1f
            );

            // 3.3. Контурный блум с привязкой к резервуару крови (GlowPresets.BloodCenser)
            EffectDrawing.DrawProceduralGlow(
                glowTex: censerTex,
                screenPos: pivotScreen,
                origin: hangOrigin,
                rotation: swingAngle,
                baseScale: new Vector2(censerScale),
                style: EffectDrawing.GlowPresets.BloodCenser,
                opacity: Math.Min(1.25f, (0.50f + 0.34f * heartbeat) * pulseBoost),
                worldPosForLight: bsp.CenserWorldPos
            );

            // Пульсирующая звезда-вспышка прямо внутри решётки с кровью
            Vector2 coreLocalOffset = new Vector2(0f, censerTex.Height * 0.36f * censerScale).RotatedBy(swingAngle);
            Vector2 coreScreen = pivotScreen + coreLocalOffset;
            Texture2D starRay = EffectDrawing.PointedStarRay;

            sb.Draw(bloom, coreScreen, null, EffectDrawing.Emission(bloodCrimson, 0.68f * censerPulse),
                0f, bloom.Size() * 0.5f, (26f * censerPulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(starRay, coreScreen, null, EffectDrawing.Emission(bloodCrimson, 0.68f * heartbeat * pulseBoost),
                swingAngle, starRay.Size() * 0.5f,
                new Vector2((28f * censerPulse) / starRay.Width, (4.8f * censerPulse) / starRay.Height),
                SpriteEffects.None, 0f);

            // 3.4. Развёрнутая звезда на самом верхнем кончике цепи кадильницы (вертикальный луч строго по цепи)
            Vector2 chainTopLocalOffset = new Vector2(0f, -censerTex.Height * 0.22f * censerScale).RotatedBy(swingAngle);
            Vector2 chainTopScreen = pivotScreen + chainTopLocalOffset;
            float sparkleTwinkle = (0.82f + 0.26f * MathF.Sin(time * 9.5f)) * MathHelper.Lerp(1f, 1.32f, smoothCharge);

            // Дополнительное мягкое ядро в сердцевине звезды, куда входит кончик цепи
            sb.Draw(bloom, chainTopScreen, null, EffectDrawing.Emission(bloodCrimson, 0.65f),
                0f, bloom.Size() * 0.5f, (22f * sparkleTwinkle) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, chainTopScreen, null, EffectDrawing.Emission(Color.White, 0.72f),
                0f, bloom.Size() * 0.5f, (10f * sparkleTwinkle) / bloom.Width, SpriteEffects.None, 0f);

            // +MathHelper.PiOver2 разворачивает длинный луч вертикально вдоль оси цепи
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: chainTopScreen,
                forwardRotation: swingAngle + MathHelper.PiOver2,
                progress: 0.14f,
                maxLengthPx: 66f * sparkleTwinkle,
                maxThicknessPx: 7.4f * sparkleTwinkle,
                darkColor: voidBlack,
                glowColor: bloodCrimson,
                coreColor: Color.White,
                opacity: 1.0f,
                crossRatio: 0.72f
            );
        }
        // 3.5. Оккультное кольцо с 12 демоническими глифами и 4 орбитальных знака ПОВЕРХ свечения кадильницы
            if (smoothCharge > 0.02f)
            {
                float runeAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp(rawProgress * 2.2f, 0f, 1f));
                Texture2D demonicRing = EffectDrawing.DemonicRuneRing;
                float ringDiam = MathHelper.Lerp(78f, 118f, smoothCharge);
                float ringScale = ringDiam / demonicRing.Width;
                float ringRot = time * MathHelper.Lerp(0.7f, 1.8f, smoothCharge);

                // Тёмная подложка рунического кольца, чтобы глифы читались на любом фоне
                sb.Draw(
                    demonicRing,
                    censerScreen,
                    null,
                    EffectDrawing.Surface(voidBlack, 0.78f * runeAlpha),
                    ringRot,
                    demonicRing.Size() * 0.5f,
                    ringScale * 1.03f,
                    SpriteEffects.None,
                    0f
                );

                // Багровое свечение самого кольца с рунами
                sb.Draw(
                    demonicRing,
                    censerScreen,
                    null,
                    EffectDrawing.Emission(bloodCrimson, 0.85f * runeAlpha),
                    ringRot,
                    demonicRing.Size() * 0.5f,
                    ringScale,
                    SpriteEffects.None,
                    0f
                );

                // 4 парящих адских глифа по внешней орбите (снаружи вихря, поверх всех слоёв)
                EffectDrawing.DrawOrbitingHellGlyphs(
                    sb: sb,
                    centerScreen: censerScreen,
                    radiusPx: MathHelper.Lerp(44f, 62f, smoothCharge),
                    time: time * MathHelper.Lerp(1.2f, 2.2f, smoothCharge),
                    opacity: runeAlpha,
                    darkColor: voidBlack,
                    crimsonColor: new Color(255, 55, 80)
                );
            }
    }
}
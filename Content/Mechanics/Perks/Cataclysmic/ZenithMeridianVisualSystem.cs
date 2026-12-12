#nullable enable
using System;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Graphics;

public sealed class ZenithMeridianVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 32;

    public bool IsActive
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            Player lp = Main.LocalPlayer;
            if (lp == null || !lp.active || lp.dead)
                return false;

            ZenithMeridianPlayer zp = lp.GetModPlayer<ZenithMeridianPlayer>();
            return zp.HasZenithMeridianPerk && zp.State != ZenithMeridianPlayer.MeridianState.Cooldown;
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    /// <summary>
    /// Если постобработка экрана неактивна (например, во время телеграфа), рисуем луч в штатном слое мира.
    /// </summary>
    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawMeridianScene(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// Когда активен экранный шейдер (фаза Active), рисуем яркий цветной столб поверх обесцвеченного мира.
    /// </summary>
    public void DrawColoredOverWorld(
        SpriteBatch sb,
        Matrix targetTransform,
        Matrix screenOffset,
        int canvasWidth,
        int canvasHeight)
    {
        if (!IsActive)
            return;

        DrawMeridianScene(sb, targetTransform);
    }

    private static void DrawMeridianScene(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        ZenithMeridianPlayer zp = lp.GetModPlayer<ZenithMeridianPlayer>();
        if (!zp.HasZenithMeridianPerk || zp.State == ZenithMeridianPlayer.MeridianState.Cooldown)
            return;

        ZenithMeridianVisualProfile visual = ZenithMeridianPerk.DefaultVisualProfile;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 impactWorld = zp.ImpactWorldPos;
        Vector2 zenithWorld = impactWorld + new Vector2(0f, -visual.PillarHeightPx);
        Vector2 impactScreen = impactWorld - Main.screenPosition;
        Vector2 zenithScreen = zenithWorld - Main.screenPosition;

        Color darkEmber = new(24, 3, 6);
        Color solarAmber = new(255, 118, 22);
        Color goldenCorona = new(255, 205, 68);
        Color blindingCore = new(255, 250, 232);

        // Фаза 1: Телеграф — прицельная нить с неба и сжимающийся фокус в точке курсора
        if (zp.State == ZenithMeridianPlayer.MeridianState.Telegraph)
        {
            float t = zp.TelegraphProgress;
            float alpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.25f, 0f, 1f));

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                transform
            );

            // Тонкий прицельный меридиан от зенита к курсору
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            float lineWidth = MathHelper.Lerp(2.5f, 9f, t * t);
            Vector2 midScreen = (impactScreen + zenithScreen) * 0.5f;
            sb.Draw(
                ribbon,
                midScreen,
                null,
                EffectDrawing.Emission(solarAmber, 0.52f * alpha),
                MathHelper.PiOver2,
                ribbon.Size() * 0.5f,
                new Vector2(visual.PillarHeightPx / ribbon.Width, lineWidth / ribbon.Height),
                SpriteEffects.None,
                0f
            );

            // Сжимающаяся прицельная звезда в точке курсора (RadialRays)
            float focusDiam = MathHelper.Lerp(150f, 54f, t);
            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: impactScreen,
                diameterPx: focusDiam,
                rotation: time * 2.8f,
                outerColor: darkEmber,
                innerColor: solarAmber,
                coreColor: goldenCorona,
                intensity: (0.45f + 0.55f * t) * alpha,
                rayDensity: 1.15f,
                coreRadius: 0.14f
            );

            sb.End();
            return;
        }

        // Фаза 2: Активный жгучий столб (VolumetricRays + RadialRays + разрыв в зените)
        float env = zp.ActiveEnvelope;
        if (env <= 0.01f)
            return;

        float widthPulse = 0.94f + 0.08f * MathF.Sin(time * 42f);
        float beamVelocityTilt = MathHelper.Clamp((zp.BeamWorldX - zp.LastBeamWorldX) * 0.0045f, -0.07f, 0.07f);

        // Открываем SpriteBatch перед шейдерными хелперами EffectDrawing, т.к. они вызывают sb.End()
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            transform
        );

        // 2а. Портальный разрыв в небе над курсором (AbyssWindow.fxb)
        EffectDrawing.DrawDimensionalTear(
            worldCenter: zenithWorld + new Vector2(0f, 40f),
            rotation: 0f,
            lengthPx: visual.PillarBaseWidthPx * 2.8f * env,
            widthPx: 54f * env,
            openProgress: env,
            seed: 4.1f,
            abyssColor: new Color(18, 2, 6),
            nebulaColor: new Color(210, 48, 18),
            rimColor: goldenCorona,
            intensity: 1.15f * env
        );

        // 2б. Объёмный световой столб от курсора в зенит (VolumetricRays.fxb)
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: impactWorld + new Vector2(0f, 18f),
            heightPx: visual.PillarHeightPx,
            baseWidthPx: visual.PillarBaseWidthPx * widthPulse * env,
            directionAngle: -MathHelper.PiOver2 + beamVelocityTilt,
            spreadAngle: visual.PillarSpreadAngle,
            rayDensity: visual.PillarRayDensity,
            darkColor: darkEmber,
            primaryColor: solarAmber,
            coreColor: blindingCore,
            intensity: 1.35f * env
        );

        // Закрываем батч, оставленный открытым внутри DrawGodRayPillar, чтобы следующий Begin применил transform
        sb.End();

        // 2в. Поверх столба: ослепляющее ядро, RadialRays в зените и точке удара, печать и молнии
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            transform
        );
    }
}
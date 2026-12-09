#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics;

public sealed class DeadeyeOverlaySystem : ModSystem

{
    private static Texture2D? smoothSlashTex;
    private static Texture2D? radialGlowTex;
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Entity Health Bars"));
        if (index == -1)
            index = 0;

        layers.Insert(index, new LegacyGameInterfaceLayer(
            "helluvia01: Deadeye World & Marks",
            delegate
            {
                DrawWorldAndMarks(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.Game
        ));

        int uiIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
        if (uiIndex == -1)
            uiIndex = layers.Count;

        layers.Insert(uiIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Deadeye Vignette & Flash",
            delegate
            {
                DrawScreenEffects(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private static void DrawScreenEffects(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || !player.TryGetModPlayer(out DeadeyePlayer modPlayer))
            return;

        DeadeyeProfile? cfg = (player.HeldItem?.ModItem as CustomFireGun)?.Deadeye;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int w = Main.screenWidth;
        int h = Main.screenHeight;

        // 1. Виньетка во время фокусировки
        if (modPlayer.FocusProgress > 0.01f)
        {
            float maxAlpha = cfg?.VignetteMaxAlpha ?? 0.45f;
            float alpha = modPlayer.FocusProgress * maxAlpha;
            Color edgeColor = new Color(35, 14, 4) * alpha;
            Color goldRim = new Color(255, 185, 65) * (alpha * 0.35f);

            const int bands = 14;
            const float maxDepth = 150f;
            for (int i = 0; i < bands; i++)
            {
                float t = 1f - i / (float)bands;
                float bandAlpha = t * t;
                int step = (int)(maxDepth / bands);
                int offset = i * step;
                Color c = Color.Lerp(edgeColor, goldRim, 0.25f) * bandAlpha;

                sb.Draw(pixel, new Rectangle(0, offset, w, step), c);
                sb.Draw(pixel, new Rectangle(0, h - offset - step, w, step), c);
                sb.Draw(pixel, new Rectangle(offset, 0, step, h), c * 0.7f);
                sb.Draw(pixel, new Rectangle(w - offset - step, 0, step, h), c * 0.7f);
            }
        }

        // 2. Золотой импульс при достижении 100/100 меток
        if (modPlayer.MaxChargeFlashProgress > 0.01f)
        {
            float a = modPlayer.MaxChargeFlashProgress * (cfg?.MaxChargePulseAlpha ?? 0.48f);
            sb.Draw(pixel, new Rectangle(0, 0, w, h), new Color(255, 225, 130) * a);
        }

        // 3. Impact Frame при отпускании ПКМ
        if (modPlayer.ImpactFrameProgress > 0.01f)
        {
            float a = modPlayer.ImpactFrameProgress * (cfg?.ImpactFlashAlpha ?? 0.65f);
            sb.Draw(pixel, new Rectangle(0, 0, w, h), new Color(255, 248, 220) * a);
        }

        // 4. Резкая вспышка в момент срабатывания Hit-Stop (зачистка всех помеченных мобов)
        if (modPlayer.HitStopProgress > 0.65f)
        {
            float flash = (modPlayer.HitStopProgress - 0.65f) / 0.35f;
            sb.Draw(pixel, new Rectangle(0, 0, w, h), new Color(255, 245, 210) * (0.48f * flash));
        }

        // 5. Ультимативная заливка экрана и центральный баннер ALL OF THEM при попадании в Skill Check
        if (modPlayer.OverchargeBannerAlpha > 0.01f)
            DrawOverchargeScreenBanner(sb, pixel, w, h, modPlayer, cfg, Main.GlobalTimeWrappedHourly);
    }

    private static void DrawSharpLethalCross(SpriteBatch sb, Texture2D pixel, Vector2 center,
        float baseLength, float progress, float time)
    {
        float inv = 1f - progress;
        float slamScale = 1f + inv * inv * inv * 0.85f;
        float twistAngle = MathHelper.PiOver4 + inv * inv * 0.28f;
        float pulse = 1f + 0.04f * MathF.Sin(time * 12f);
        float len = baseLength * slamScale * pulse;

        Color outerCrimson = new Color(255, 35, 55) * (0.85f * progress);
        Color innerGold = new Color(255, 225, 130) * (0.95f * progress);
        Color coreWhite = Color.White * (0.8f * progress);

        if (progress < 0.55f)
        {
            float echoAlpha = (1f - progress / 0.55f) * 0.75f;
            float echoLen = baseLength * (1f + progress * 1.1f);
            DrawTaperedX(sb, pixel, center, echoLen, 7.5f * echoAlpha, twistAngle, new Color(255, 210, 110) * echoAlpha);
        }

        DrawTaperedX(sb, pixel, center, len * 1.06f, 5.4f, twistAngle, outerCrimson);
        DrawTaperedX(sb, pixel, center, len, 3.0f, twistAngle, innerGold);
        DrawTaperedX(sb, pixel, center, len * 0.78f, 1.3f, twistAngle, coreWhite);
    }

    private static void DrawTaperedX(SpriteBatch sb, Texture2D pixel, Vector2 center,
        float armLength, float maxThickness, float baseAngle, Color color)
    {
        ReadOnlySpan<float> stops = [0f, 0.42f, 0.70f, 0.88f, 1.0f];
        ReadOnlySpan<float> widths = [1.0f, 0.72f, 0.40f, 0.14f];

        for (int arm = 0; arm < 4; arm++)
        {
            Vector2 dir = (baseAngle + arm * MathHelper.PiOver2).ToRotationVector2();
            for (int seg = 0; seg < 4; seg++)
            {
                Vector2 p1 = center + dir * (armLength * stops[seg]);
                Vector2 p2 = center + dir * (armLength * stops[seg + 1]);
                float thick = Math.Max(0.7f, maxThickness * widths[seg]);
                DrawLine(sb, pixel, p1, p2, thick, color);
            }
        }
    }

    private static void DrawWorldAndMarks(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || !player.TryGetModPlayer(out DeadeyePlayer modPlayer))
            return;

        CustomFireGun? gun = player.HeldItem?.ModItem as CustomFireGun;
        WeaponFireProfile? fp = gun?.FireProfile;
        DeadeyeProfile? cfg = gun?.Deadeye;

        modPlayer.DrawWorldCosmetics(sb, fp);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GlobalTimeWrappedHourly;

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullCounterClockwise, null,
            Main.GameViewMatrix.TransformationMatrix);

        DrawAdditiveVfx(sb, pixel, player, modPlayer, cfg, time);

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullCounterClockwise, null,
            Main.GameViewMatrix.TransformationMatrix);


        if ((cfg?.EnableMaxChargeBanner ?? true) && modPlayer.MaxChargeBannerAlpha > 0.01f)
            DrawMaxChargeBanner(sb, player, modPlayer, cfg, time);

            if (modPlayer.DamageCounterAlpha > 0.01f && modPlayer.TotalDamageDealt > 0)
            DrawTotalDamageCounter(sb, player, modPlayer);

        if (cfg != null && modPlayer.ShouldShowChargeGauge)
            DrawDeadeyeChargeGauge(sb, pixel, player, modPlayer, cfg, time);

        if (!modPlayer.IsBusy)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        int weaponDamage = player.HeldItem != null ? player.GetWeaponDamage(player.HeldItem) : 1;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            int marks = modPlayer.GetVisualMarks(i);
            if (marks <= 0)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active)
                continue;

            int estDamage = Math.Max(1, weaponDamage - npc.defense / 2);
            bool isLethal = marks * estDamage >= npc.life;
            bool isCurrent = modPlayer.IsAiming && modPlayer.CurrentTargetIndex == i;

            Color frameColor = isLethal
                ? Color.Lerp(new Color(255, 45, 55), new Color(255, 225, 100), 0.5f + 0.5f * MathF.Sin(time * 12f))
                : isCurrent
                    ? new Color(255, 235, 130)
                    : new Color(255, 185, 65);

            Vector2 lockOffset = modPlayer.GetReticleOffset(i);
            Vector2 center = npc.Center - Main.screenPosition + lockOffset;
            float baseRadius = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 0.55f, 18f, 54f);
            float popExpand = modPlayer.GetMarkPop(i) * 14f;
            float pulse = 1f + 0.06f * MathF.Sin(time * 8f + i);
            float radius = baseRadius * pulse + popExpand;

            DrawReticleCorners(sb, pixel, center, radius, frameColor, isCurrent || isLethal ? 2.5f : 2f);

            string label = isLethal ? "DEAD" : $"×{marks}";
            float textScale = (isLethal ? 0.94f : 0.85f) + modPlayer.GetMarkPop(i) * 0.25f;
            Vector2 textSize = font.MeasureString(label) * textScale;
            Vector2 labelPos = new(
                npc.Center.X - Main.screenPosition.X + lockOffset.X - textSize.X * 0.5f,
                npc.Top.Y - Main.screenPosition.Y + lockOffset.Y - textSize.Y - 8f);

            Utils.DrawBorderStringFourWay(sb, font, label, labelPos.X, labelPos.Y,
                frameColor, new Color(25, 10, 5), Vector2.Zero, textScale);
        }

        if (modPlayer.IsAiming && modPlayer.TotalMarks > 0)
        {
            int maxMarks = cfg?.MaxTotalMarks ?? 100;
            bool isFull = modPlayer.TotalMarks >= maxMarks;
            string counter = isFull ? $"{modPlayer.TotalMarks}/{maxMarks} MAX" : $"{modPlayer.TotalMarks}/{maxMarks}";
            Color counterCol = isFull
                ? Color.Lerp(new Color(255, 240, 160), new Color(255, 110, 60), 0.5f + 0.5f * MathF.Sin(time * 14f))
                : new Color(255, 220, 115);

            Vector2 size = font.MeasureString(counter) * 0.88f;
            Vector2 pos = player.Bottom - Main.screenPosition + new Vector2(-size.X * 0.5f, 12f);
            Utils.DrawBorderStringFourWay(sb, font, counter, pos.X, pos.Y,
                counterCol, new Color(30, 12, 5), Vector2.Zero, 0.88f);
        }
    }

    private static void DrawAdditiveVfx(SpriteBatch sb, Texture2D pixel, Player player,
        DeadeyePlayer modPlayer, DeadeyeProfile? cfg, float time)
    {
        Vector2 playerScreenCenter = player.MountedCenter - Main.screenPosition;

        if ((cfg?.EnableTacticalRing ?? true) && modPlayer.FocusProgress > 0.02f)
        {
            float maxMarks = Math.Max(1, cfg?.MaxTotalMarks ?? 100);
            float chargeRatio = MathHelper.Clamp(modPlayer.TotalMarks / maxMarks, 0f, 1f);
            float baseR = cfg?.TacticalRingRadius ?? 64f;
            float ringR = MathHelper.Lerp(baseR * 1.35f, baseR * 0.85f, chargeRatio) * modPlayer.FocusProgress;
            Color ringCol = Color.Lerp(new Color(255, 185, 65), new Color(255, 95, 55), chargeRatio) * (0.65f * modPlayer.FocusProgress);

            DrawRing(sb, pixel, playerScreenCenter, ringR, 2f, ringCol);
            DrawRing(sb, pixel, playerScreenCenter, ringR * 0.72f, 1.2f, ringCol * 0.55f);

            for (int t = 0; t < 12; t++)
            {
                float ang = modPlayer.TacticalRingAngle + MathHelper.TwoPi * t / 12f;
                Vector2 dir = ang.ToRotationVector2();
                Vector2 p1 = playerScreenCenter + dir * (ringR - 6f);
                Vector2 p2 = playerScreenCenter + dir * (ringR + 6f);
                DrawLine(sb, pixel, p1, p2, 2f, ringCol);
            }

            if ((cfg?.EnableSkillCheck ?? true) && modPlayer.IsAiming)
            {
                if (modPlayer.SkillCheckReady && modPlayer.SkillCheckZoneAppearProgress > 0.01f)
                {
                    float zoneHalfArc = MathHelper.ToRadians((cfg?.SkillCheckZoneArcDegrees ?? 28f) * 0.5f);
                    float appear = modPlayer.SkillCheckZoneAppearProgress;
                    Color zoneCol = modPlayer.SkillCheckNeedleInZone
                        ? new Color(130, 245, 255)
                        : new Color(255, 235, 135) * appear;

                    const int arcSegs = 10;
                    for (int s = 0; s < arcSegs; s++)
                    {
                        float t1 = MathHelper.Lerp(-zoneHalfArc, zoneHalfArc, s / (float)arcSegs);
                        float t2 = MathHelper.Lerp(-zoneHalfArc, zoneHalfArc, (s + 1) / (float)arcSegs);
                        float a1 = modPlayer.SkillCheckZoneAngle + t1;
                        float a2 = modPlayer.SkillCheckZoneAngle + t2;

                        DrawLine(sb, pixel, playerScreenCenter + a1.ToRotationVector2() * (ringR - 4f),
                            playerScreenCenter + a2.ToRotationVector2() * (ringR - 4f), 4.5f, zoneCol * 0.85f);
                        DrawLine(sb, pixel, playerScreenCenter + a1.ToRotationVector2() * (ringR + 4f),
                            playerScreenCenter + a2.ToRotationVector2() * (ringR + 4f), 4.5f, zoneCol * 0.85f);
                    }
                }

                Vector2 needleDir = modPlayer.SkillCheckNeedleAngle.ToRotationVector2();
                Vector2 needleTangent = new(-needleDir.Y, needleDir.X);
                Vector2 needlePos = playerScreenCenter + needleDir * ringR;
                Color needleCol = modPlayer.SkillCheckNeedleInZone ? new Color(150, 255, 255) : Color.White;

                DrawLine(sb, pixel, needlePos - needleDir * 9f, needlePos + needleDir * 9f, 3.6f, needleCol);
                DrawLine(sb, pixel, needlePos - needleTangent * 5f, needlePos + needleTangent * 5f, 2.6f, new Color(255, 215, 95));
            }
        }
        if (modPlayer.IsGambling)
        {
            float ringR = (cfg?.TacticalRingRadius ?? 64f) * 0.92f;
            float remain = 1f - modPlayer.GambleRotationProgress;
            Color baseCol = Color.Lerp(new Color(255, 55, 65), new Color(255, 200, 75), remain) * 0.85f;

            DrawRing(sb, pixel, playerScreenCenter, ringR, 2.4f, baseCol);
            DrawRing(sb, pixel, playerScreenCenter, ringR * remain, 1.2f, new Color(255, 70, 80) * 0.45f);

            float zoneHalfArc = MathHelper.ToRadians((cfg?.GambleSkillCheckZoneDegrees ?? 24f) * 0.5f);
            Color zoneCol = modPlayer.GambleNeedleInZone
                ? new Color(135, 255, 255)
                : new Color(255, 235, 130);

            const int arcSegs = 10;
            for (int s = 0; s < arcSegs; s++)
            {
                float t1 = MathHelper.Lerp(-zoneHalfArc, zoneHalfArc, s / (float)arcSegs);
                float t2 = MathHelper.Lerp(-zoneHalfArc, zoneHalfArc, (s + 1) / (float)arcSegs);
                float a1 = modPlayer.GambleZoneAngle + t1;
                float a2 = modPlayer.GambleZoneAngle + t2;

                DrawLine(sb, pixel, playerScreenCenter + a1.ToRotationVector2() * (ringR - 5f),
                    playerScreenCenter + a2.ToRotationVector2() * (ringR - 5f), 5f, zoneCol * 0.95f);
                DrawLine(sb, pixel, playerScreenCenter + a1.ToRotationVector2() * (ringR + 5f),
                    playerScreenCenter + a2.ToRotationVector2() * (ringR + 5f), 5f, zoneCol * 0.95f);
            }

            Vector2 needleDir = modPlayer.GambleNeedleAngle.ToRotationVector2();
            Vector2 needlePos = playerScreenCenter + needleDir * ringR;
            Color needleCol = modPlayer.GambleNeedleInZone ? new Color(150, 255, 255) : Color.White;
            DrawLine(sb, pixel, needlePos - needleDir * 11f, needlePos + needleDir * 11f, 4f, needleCol);
        }
        if (modPlayer.IsAiming)
        {
            if (cfg?.EnableFateThreads ?? true)
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    int marks = modPlayer.GetVisualMarks(i);
                    if (marks <= 0 || !Main.npc[i].active)
                        continue;

                    bool isPrimary = i == modPlayer.CurrentTargetIndex;
                    Vector2 targetPos = Main.npc[i].Center - Main.screenPosition + modPlayer.GetReticleOffset(i);
                    float threadAlpha = isPrimary ? 0.65f : MathHelper.Clamp(0.14f + marks * 0.03f, 0.14f, 0.42f);
                    float thickness = isPrimary ? 2.4f : 1.1f;
                    Color threadCol = isPrimary ? new Color(255, 225, 110) : new Color(255, 150, 50);

                    DrawLine(sb, pixel, playerScreenCenter, targetPos, thickness, threadCol * threadAlpha);
                }
            }
            else if (modPlayer.CurrentTargetIndex >= 0 && modPlayer.CurrentTargetIndex < Main.maxNPCs && Main.npc[modPlayer.CurrentTargetIndex].active)
            {
                Vector2 end = Main.npc[modPlayer.CurrentTargetIndex].Center - Main.screenPosition;
                DrawLine(sb, pixel, playerScreenCenter, end, 2.2f, new Color(255, 210, 90) * (0.45f + 0.2f * MathF.Sin(time * 16f)));
            }
        }

        if (modPlayer.ReleaseShockwaveProgress > 0f && modPlayer.ReleaseShockwaveProgress < 1f)
        {
            float p = modPlayer.ReleaseShockwaveProgress;
            float ringRadius = MathHelper.Lerp(16f, 165f, 1f - MathF.Pow(1f - p, 2.5f));
            float ringAlpha = (1f - p) * 0.9f;
            DrawRing(sb, pixel, playerScreenCenter, ringRadius, 3.5f * (1f - p) + 1f, new Color(255, 215, 100) * ringAlpha);
        }

      if (modPlayer.ReadyArcProgress > 0f && modPlayer.ReadyArcProgress < 1f &&
            player.HeldItem?.ModItem is CustomFireGun { FireProfile: { } fp })
        {
            float p = modPlayer.ReadyArcProgress;
            int dir = player.direction;

            // Берём точный угол и позицию из RecoilPlayer (если он активен), либо из стойки покоя
            Vector2 gripWorld;
            float worldAngle;

            if (player.TryGetModPlayer(out RecoilPlayer recoil) && recoil.HasCustomDraw)
            {
                recoil.GetPose(isBackHand: false, out gripWorld, out worldAngle, out _);
            }
            else if (modPlayer.IsGunSpinning || modPlayer.IsTaunting)
            {
                gripWorld = player.RotatedRelativePoint(player.MountedCenter);
                worldAngle = player.itemRotation + (dir < 0 ? MathHelper.Pi : 0f);
            }
            else
            {
                gripWorld = player.RotatedRelativePoint(player.MountedCenter);
                float localAngle = fp.IdleHoldAngle - 0.12f;
                worldAngle = dir < 0 ? MathHelper.Pi - localAngle : localAngle;
            }

            Vector2 forward = worldAngle.ToRotationVector2();
            Vector2 perp = new(-forward.Y, forward.X);

            // Небольшой сдвиг от рукояти к оси ствола (ровно на высоту золотой вставки)
            Vector2 barrelRoot = gripWorld + perp * (-5f * dir * player.gravDir) - Main.screenPosition;

            float scale = player.GetAdjustedItemScale(player.HeldItem);
            float barrelLength = Math.Max(52f, (fp.MuzzleOffset.X > 10f ? fp.MuzzleOffset.X : 48f) * scale);

            // Мягкая золотая вспышка-ореол ровно по центру стволов
            Texture2D arcGlowTex = GetRadialGlowTexture();
            float haloAlpha = MathF.Sin(p * MathHelper.Pi) * 0.55f;
            Vector2 midBarrel = barrelRoot + forward * (barrelLength * 0.52f);
            sb.Draw(arcGlowTex, midBarrel, null, new Color(255, 195, 55) * haloAlpha,
                0f, arcGlowTex.Size() * 0.5f, 0.55f, SpriteEffects.None, 0f);

            // 3 чётких разряда поперёк обоих стволов
            for (int bolt = 0; bolt < 3; bolt++)
            {
                float boltStart = bolt * 0.18f;
                float boltLocalT = (p - boltStart) / (1f - boltStart);
                if (boltLocalT <= 0f || boltLocalT >= 1f)
                    continue;

                float alpha = MathF.Sin(boltLocalT * MathHelper.Pi);
                uint state = modPlayer.ReadyArcSeed + (uint)(bolt * 1301 + (int)(boltLocalT * 12f) * 47);

                const int segments = 6;
                Vector2 prev = Vector2.Zero;

                for (int s = 0; s <= segments; s++)
                {
                    float tSeg = s / (float)segments;
                    state = state * 1664525u + 1013904223u;
                    float jitterAlong = (s == 0 || s == segments) ? 0f : (((state & 0xFF) / 255f) - 0.5f) * 14f;
                    state = state * 1664525u + 1013904223u;
                    float jitterCross = (s == 0 || s == segments) ? 0f : (((state & 0xFF) / 255f) - 0.5f) * 9f;

                    float alongFrac = MathHelper.Lerp(0.16f, 0.96f, bolt * 0.22f + tSeg * 0.56f);
                    float crossSpan = MathHelper.Lerp(-13f, 13f, tSeg) * (bolt % 2 == 0 ? 1f : -1f);
                    Vector2 next = barrelRoot
                        + forward * (barrelLength * alongFrac + jitterAlong)
                        + perp * (crossSpan + jitterCross);

                    if (s > 0)
                    {
                        DrawLine(sb, pixel, prev, next, 6.5f * alpha, new Color(255, 145, 25) * (0.45f * alpha));
                        DrawLine(sb, pixel, prev, next, 3.6f * alpha, new Color(255, 210, 75) * (0.95f * alpha));
                        DrawLine(sb, pixel, prev, next, 1.6f * alpha, Color.White * alpha);
                    }

                    prev = next;
                }
            }
        }

        foreach (var beam in modPlayer.ActiveBeams)
        {
            float alpha = 1f - beam.Life / (float)beam.MaxLife;
            DrawLine(sb, pixel, beam.Start - Main.screenPosition, beam.End - Main.screenPosition,
                2.6f * alpha, beam.Color * (alpha * 0.85f));
            DrawLine(sb, pixel, beam.Start - Main.screenPosition, beam.End - Main.screenPosition,
                1.1f * alpha, Color.White * (alpha * 0.9f));
        }

        foreach (var flare in modPlayer.ActiveFlares)
        {
            float alpha = 1f - flare.Life / (float)flare.MaxLife;
            Vector2 pos = flare.Position - Main.screenPosition;
            float len = 28f * flare.Scale * (0.5f + alpha * 0.6f);
            float thick = 3.2f * alpha;

            for (int arm = 0; arm < 2; arm++)
            {
                float rot = flare.Rotation + arm * MathHelper.PiOver2;
                Vector2 dir = rot.ToRotationVector2();
                DrawLine(sb, pixel, pos - dir * len, pos + dir * len, thick, new Color(255, 175, 55) * alpha);
                DrawLine(sb, pixel, pos - dir * (len * 0.55f), pos + dir * (len * 0.55f), thick * 0.5f, Color.White * alpha);
            }
        }

        foreach (var sh in modPlayer.ActiveShatters)
        {
            float p = sh.Life / (float)sh.MaxLife;
            float alpha = 1f - p;
            Vector2 center = sh.Center - Main.screenPosition;
            float r = sh.BaseRadius + p * 36f;
            Color shatterCol = Color.Lerp(new Color(255, 225, 110), new Color(255, 45, 55), p) * alpha;

            DrawReticleCorners(sb, pixel, center, r, shatterCol, 2.6f * alpha + 0.5f);

            Vector2 slashDir = sh.SlashAngle.ToRotationVector2();
            float slashLen = (sh.BaseRadius + 24f) * (1.2f - p * 0.3f);
            DrawLine(sb, pixel, center - slashDir * slashLen, center + slashDir * slashLen,
                4.5f * alpha, new Color(255, 55, 65) * alpha);
            DrawLine(sb, pixel, center - slashDir * (slashLen * 0.7f), center + slashDir * (slashLen * 0.7f),
                1.8f * alpha, Color.White * alpha);
        }
        Texture2D spawnGlowTex = GetRadialGlowTexture();
        Vector2 spawnGlowOrigin = new(spawnGlowTex.Width * 0.5f, spawnGlowTex.Height * 0.5f);

        foreach (var ring in modPlayer.ActiveSpawnRings)
        {
            float p = ring.Life / (float)ring.MaxLife;
            // Быстрый старт и плавное торможение в конце (ease-out)
            float ease = 1f - MathF.Pow(1f - p, 2.6f);
            float alpha = 1f - p;
            Vector2 center = ring.Center - Main.screenPosition;

            // 1. Мягкая золотисто-белая вспышка в центре появления (гаснет быстрее кольца)
            float flashAlpha = MathF.Pow(alpha, 1.8f);
            if (flashAlpha > 0.02f)
            {
                float glowScale = MathHelper.Lerp(0.85f, 0.25f, ease);
                sb.Draw(spawnGlowTex, center, null, new Color(255, 205, 80) * (0.75f * flashAlpha),
                    0f, spawnGlowOrigin, glowScale, SpriteEffects.None, 0f);
                sb.Draw(spawnGlowTex, center, null, Color.White * (0.85f * flashAlpha),
                    0f, spawnGlowOrigin, glowScale * 0.45f, SpriteEffects.None, 0f);
            }

            // 2. Основное внешнее золотое кольцо
            float outerR = MathHelper.Lerp(ring.StartRadius, ring.EndRadius, ease);
            float outerThick = 2.6f * alpha + 0.5f;
            Color outerCol = Color.Lerp(Color.White, new Color(255, 195, 65), ease) * (0.9f * alpha);
            DrawRing(sb, pixel, center, outerR, outerThick, outerCol);

            // 3. Тонкое внутреннее эхо-кольцо для глубины
            float innerR = outerR * 0.68f;
            DrawRing(sb, pixel, center, innerR, 1.1f * alpha, new Color(255, 130, 45) * (0.55f * alpha));
        }
        

        if ((cfg?.EnableLethalCross ?? true) && modPlayer.IsBusy)
        {
            float scaleMult = cfg?.LethalCrossScale ?? 1.0f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                float crossProg = modPlayer.GetLethalCrossProgress(i);
                if (crossProg <= 0.001f || modPlayer.GetVisualMarks(i) <= 0 || !Main.npc[i].active)
                    continue;

                NPC npc = Main.npc[i];
                Vector2 center = npc.Center - Main.screenPosition + modPlayer.GetReticleOffset(i);
                float baseSize = MathHelper.Clamp(Math.Min(npc.width, npc.height) * 0.65f, 22f, 64f) * scaleMult;

                DrawSharpLethalCross(sb, pixel, center, baseSize, crossProg, time + i * 0.7f);
            }
            
        }
        if (modPlayer.DamageCounterAlpha > 0.01f && modPlayer.TotalDamageDealt > 0)
            DrawDamageCounterGlow(sb, pixel, player, modPlayer, time);

        

        if (cfg != null && (modPlayer.ShouldShowChargeGauge || modPlayer.ReadyShockwaveProgress > 0f))
            DrawDeadeyeChargeGaugeGlow(sb, pixel, player, modPlayer, cfg, time);
        
    }

    private static void DrawDeadeyeChargeGaugeGlow(SpriteBatch sb, Texture2D pixel, Player player,
        DeadeyePlayer modPlayer, DeadeyeProfile cfg, float time)
    {
        float maxCharge = Math.Max(1f, cfg.MaxDeadeyeCharge);
        float ratio = MathHelper.Clamp(modPlayer.DeadeyeCharge / maxCharge, 0f, 1f);
        bool ready = ratio >= 1f;
        float killPulse = modPlayer.KillChargePulse;

        if (!modPlayer.ShouldShowChargeGauge)
            return;

        float visibility = modPlayer.ChargeGaugeAlpha;
        Vector2 center = player.Bottom - Main.screenPosition + new Vector2(0f, 18f);
        const float barW = 76f;

        if (visibility > 0.02f)
        {
            Texture2D slashTex = GetSmoothSlashTexture();
            Texture2D glowTex = GetRadialGlowTexture();
            Vector2 slashOrigin = new(slashTex.Width * 0.5f, slashTex.Height * 0.5f);
            Vector2 glowOrigin = new(glowTex.Width * 0.5f, glowTex.Height * 0.5f);

            Color glowCol = ready
                ? Color.Lerp(new Color(255, 205, 70), new Color(255, 95, 45), 0.35f + 0.35f * MathF.Sin(time * 14f))
                : Color.Lerp(new Color(255, 175, 55), new Color(255, 75, 55), killPulse * 0.75f);

            // 1. Световая линза под шкалой (резко расширяется при убийстве)
            float pulse = (ready ? (1f + 0.12f * MathF.Sin(time * 16f)) : 1f) + killPulse * 0.35f;
            sb.Draw(slashTex, center, null, glowCol * ((0.45f + killPulse * 0.45f) * visibility), 0f, slashOrigin,
                new Vector2(0.95f * pulse, (0.55f + killPulse * 0.45f) * pulse), SpriteEffects.None, 0f);

            // 2. Яркая вспышка на кончике заполнения шкалы
            if (ratio > 0.01f)
            {
                Vector2 tipPos = new(center.X - barW * 0.5f + barW * ratio, center.Y);
                float tipScale = (0.36f + modPlayer.ChargeBarFlash * 0.25f + killPulse * 0.35f) * visibility;

                sb.Draw(glowTex, tipPos, null, glowCol * (0.9f * visibility), 0f, glowOrigin, tipScale, SpriteEffects.None, 0f);
                sb.Draw(glowTex, tipPos, null, Color.White * (0.95f * visibility), 0f, glowOrigin, tipScale * 0.48f, SpriteEffects.None, 0f);

                if (modPlayer.IsTaunting || modPlayer.ChargeBarFlash > 0.12f || ready)
                {
                    float flareLen = 7f + modPlayer.ChargeBarFlash * 6f + killPulse * 7f;
                    DrawLine(sb, pixel, tipPos - new Vector2(flareLen, 0f), tipPos + new Vector2(flareLen, 0f), 1.8f, Color.White * visibility);
                    DrawLine(sb, pixel, tipPos - new Vector2(0f, flareLen * 0.85f), tipPos + new Vector2(0f, flareLen * 0.85f), 1.8f, glowCol * visibility);
                }
            }
        }

        // 3. Ударная волна в момент достижения 100%
        if (modPlayer.ReadyShockwaveProgress > 0f && modPlayer.ReadyShockwaveProgress < 1f)
        {
            float p = modPlayer.ReadyShockwaveProgress;
            float ease = 1f - MathF.Pow(1f - p, 2.5f);
            float radius = MathHelper.Lerp(10f, 58f, ease);
            float ringAlpha = (1f - p) * 0.9f;
            DrawRing(sb, pixel, center, radius, 2.6f * (1f - p) + 0.8f, new Color(255, 225, 115) * ringAlpha);
        }
    }
    private static void DrawDamageCounterGlow(SpriteBatch sb, Texture2D pixel, Player player,
        DeadeyePlayer modPlayer, float time)
    {
        float alpha = modPlayer.DamageCounterAlpha;
        float pop = modPlayer.DamageCounterPop;
        float hitStop = modPlayer.HitStopProgress;
        float heat = Math.Clamp(modPlayer.TotalDamageDealt / 35000f, 0f, 1f);

        float lift = pop * 9f + hitStop * 6f;
        Vector2 center = player.Top - Main.screenPosition + new Vector2(0f, -44f - lift);

        Color coreCol = modPlayer.IsOvercharged
            ? new Color(90, 235, 255)
            : Color.Lerp(new Color(255, 190, 60), new Color(255, 55, 45), heat);

        Texture2D slashTex = GetSmoothSlashTexture();
        Vector2 slashOrigin = new(slashTex.Width * 0.5f, slashTex.Height * 0.5f);

        float widthScale = (1.35f + heat * 0.85f + pop * 0.5f + hitStop * 0.7f) * alpha;
        float heightScale = (0.85f + pop * 0.45f + hitStop * 0.55f) * alpha;

        // 1. Внешний мягкий ореол
        sb.Draw(slashTex, center, null, coreCol * (0.48f * alpha), 0f, slashOrigin,
            new Vector2(widthScale * 1.2f, heightScale * 1.35f), SpriteEffects.None, 0f);

        // 2. Яркая острая сердцевина блика
        sb.Draw(slashTex, center, null, Color.Lerp(coreCol, Color.White, 0.65f) * (0.55f * alpha), 0f, slashOrigin,
            new Vector2(widthScale * 0.85f, heightScale * 0.45f), SpriteEffects.None, 0f);

        // 3. Ударное кольцо в момент финального HitStop
        if (hitStop > 0.01f)
        {
            float inv = 1f - hitStop;
            float ringR = 26f + inv * 74f;
            DrawRing(sb, pixel, center, ringR, 2.8f * hitStop,
                Color.Lerp(coreCol, Color.White, 0.5f) * (hitStop * 0.75f));
        }
    }

    private static void DrawDeadeyeChargeGauge(SpriteBatch sb, Texture2D pixel, Player player,
        DeadeyePlayer modPlayer, DeadeyeProfile cfg, float time)
    {
        if (!modPlayer.ShouldShowChargeGauge)
            return;

        float maxCharge = Math.Max(1f, cfg.MaxDeadeyeCharge);
        float ratio = MathHelper.Clamp(modPlayer.DeadeyeCharge / maxCharge, 0f, 1f);
        bool ready = ratio >= 1f;
        float killPulse = modPlayer.KillChargePulse;
        float visibility = modPlayer.ChargeGaugeAlpha;

        Vector2 center = player.Bottom - Main.screenPosition + new Vector2(0f, 18f);
        const int barW = 76;
        const int barH = 6;
        int left = (int)(center.X - barW * 0.5f);
        int top = (int)(center.Y - barH * 0.5f);

        Color goldFrame = ready
            ? Color.Lerp(new Color(255, 225, 110), Color.White, 0.35f + 0.35f * MathF.Sin(time * 18f))
            : new Color(235, 185, 75);
        Color darkObsidian = new Color(12, 8, 12);

        // 1. Внешняя тёмная обводка и золотая рамка со скошенными краями
        sb.Draw(pixel, new Rectangle(left - 2, top - 2, barW + 4, barH + 4), darkObsidian * (0.92f * visibility));
        sb.Draw(pixel, new Rectangle(left - 1, top - 1, barW + 2, 1), goldFrame * (0.9f * visibility));
        sb.Draw(pixel, new Rectangle(left - 1, top + barH, barW + 2, 1), goldFrame * (0.9f * visibility));

        // Ромбовидные золотые наконечники по бокам шкалы
        sb.Draw(pixel, new Vector2(left - 3f, center.Y), new Rectangle(0, 0, 1, 1),
            goldFrame * visibility, MathHelper.PiOver4, new Vector2(0.5f), new Vector2(5.5f), SpriteEffects.None, 0f);
        sb.Draw(pixel, new Vector2(left + barW + 3f, center.Y), new Rectangle(0, 0, 1, 1),
            goldFrame * visibility, MathHelper.PiOver4, new Vector2(0.5f), new Vector2(5.5f), SpriteEffects.None, 0f);

        // 2. Внутренняя подложка шкалы
        sb.Draw(pixel, new Rectangle(left, top, barW, barH), new Color(24, 14, 16) * (0.85f * visibility));

        // 3. Градиентное заполнение шкалы
        int fillW = (int)(barW * ratio);
        if (fillW > 0)
        {
            Color fillBase = ready
                ? Color.Lerp(new Color(255, 210, 75), new Color(255, 85, 45), 0.3f + 0.3f * MathF.Sin(time * 16f))
                : Color.Lerp(new Color(255, 175, 50), new Color(255, 245, 190), killPulse * 0.7f);

            sb.Draw(pixel, new Rectangle(left, top, fillW, barH), fillBase * visibility);
            sb.Draw(pixel, new Rectangle(left, top, fillW, 2), Color.Lerp(fillBase, Color.White, 0.55f) * visibility);

            int tipW = Math.Min(4, fillW);
            sb.Draw(pixel, new Rectangle(left + fillW - tipW, top, tipW, barH), Color.White * visibility);
        }

        // 4. Деления 6 камер револьверного барабана
        for (int c = 1; c < 6; c++)
        {
            int tickX = left + (barW * c) / 6;
            bool chamberFilled = ratio >= c / 6f;
            Color tickCol = chamberFilled
                ? new Color(45, 20, 10) * (0.85f * visibility)
                : new Color(110, 85, 45) * (0.55f * visibility);
            sb.Draw(pixel, new Rectangle(tickX, top, 1, barH), tickCol);
        }

        // 5. Текст статуса под шкалой
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (modPlayer.IsDeadeyeLockedOut)
        {
            float secsLeft = modPlayer.DeadeyeLockoutTicks / 60f;
            string jamText = $"JAMMED {secsLeft:0.0}s";
            float scale = 0.72f;
            Vector2 size = font.MeasureString(jamText) * scale;
            Color jamCol = Color.Lerp(new Color(255, 65, 75), new Color(170, 40, 50), 0.5f + 0.5f * MathF.Sin(time * 14f));
            Utils.DrawBorderStringFourWay(sb, font, jamText,
                center.X - size.X * 0.5f, top + barH + 4f,
                jamCol * visibility, darkObsidian * visibility, Vector2.Zero, scale);
        }
        else if (ready || modPlayer.DeadeyeReadyBannerAlpha > 0.01f)
        {
            float labelAlpha = (ready ? 1f : modPlayer.DeadeyeReadyBannerAlpha) * visibility;
            string readyText = "DEADEYE READY";
            float pulseScale = 0.76f + (ready ? 0.04f * MathF.Sin(time * 16f) : 0f);
            Vector2 size = font.MeasureString(readyText) * pulseScale;
            Vector2 textPos = new(center.X - size.X * 0.5f, top + barH + 5f);

            float shift = 1.4f + modPlayer.DeadeyeReadyBannerAlpha * 2.5f;
            Utils.DrawBorderStringFourWay(sb, font, readyText, textPos.X - shift, textPos.Y,
                new Color(255, 220, 80) * (0.65f * labelAlpha), Color.Transparent, Vector2.Zero, pulseScale);
            Utils.DrawBorderStringFourWay(sb, font, readyText, textPos.X + shift, textPos.Y,
                new Color(255, 45, 65) * (0.65f * labelAlpha), Color.Transparent, Vector2.Zero, pulseScale);

            Color mainTextCol = Color.Lerp(new Color(255, 235, 130), Color.White, 0.35f + 0.35f * MathF.Sin(time * 18f));
            Utils.DrawBorderStringFourWay(sb, font, readyText, textPos.X, textPos.Y,
                mainTextCol * labelAlpha, darkObsidian * labelAlpha, Vector2.Zero, pulseScale);
        }
        else if (modPlayer.IsGambleOnCooldown)
        {
            float secsLeft = modPlayer.GambleCooldownTicks / 60f;
            string cdText = $"{secsLeft:0.0}s";
            float scale = 0.72f;
            Vector2 size = font.MeasureString(cdText) * scale;
            Color orangeCol = new(255, 145, 35);
            Utils.DrawBorderStringFourWay(sb, font, cdText,
                center.X - size.X * 0.5f, top + barH + 4f,
                orangeCol * visibility, darkObsidian * visibility, Vector2.Zero, scale);
        }
        else
        {
            string pct = $"{(int)MathF.Ceiling(ratio * 100f)}%";
            float scale = 0.72f + killPulse * 0.14f;
            Vector2 size = font.MeasureString(pct) * scale;
            Color pctCol = Color.Lerp(new Color(255, 210, 105), Color.White, killPulse * 0.65f);
            Utils.DrawBorderStringFourWay(sb, font, pct,
                center.X - size.X * 0.5f, top + barH + 4f,
                pctCol * visibility, darkObsidian * visibility, Vector2.Zero, scale);
        }
    }
    private static void DrawTaperedSlash(SpriteBatch sb, Texture2D pixel, Vector2 center,
        float halfLength, float maxThickness, Color color)
    {
        const int segments = 18;
        for (int i = 0; i < segments; i++)
        {
            float t1 = i / (float)segments;
            float t2 = (i + 1) / (float)segments;
            float tMid = (t1 + t2) * 0.5f;

            // Профиль линзы: 0 на краях -> 1 в центре
            float profile = MathF.Sin(tMid * MathHelper.Pi);
            float taper = profile * profile;
            float thick = maxThickness * taper;
            if (thick < 0.4f)
                continue;

            float x1 = MathHelper.Lerp(-halfLength, halfLength, t1);
            float x2 = MathHelper.Lerp(-halfLength, halfLength, t2);
            DrawLine(sb, pixel, center + new Vector2(x1, 0f), center + new Vector2(x2, 0f),
                thick, color * (0.35f + 0.65f * profile));
        }
    }

    private static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 start, Vector2 end, float thickness, Color color)
    {
        Vector2 diff = end - start;
        float len = diff.Length();
        if (len < 0.5f)
            return;

        sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), color,
            diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, thickness),
            SpriteEffects.None, 0f);
    }

    private static void DrawMaxChargeBanner(SpriteBatch sb, Player player,
        DeadeyePlayer modPlayer, DeadeyeProfile? cfg, float time)
    {
        DynamicSpriteFont bannerFont = FontAssets.DeathText.Value;
        string text = cfg?.MaxChargeBannerText ?? "KILL THEM ALL";
        float baseScale = cfg?.MaxChargeBannerScale ?? 0.56f;
        float jitterAmp = cfg?.MaxChargeBannerJitter ?? 2.8f;
        float alpha = modPlayer.MaxChargeBannerAlpha;

        float popScale = baseScale * (1f + modPlayer.MaxChargeFlashProgress * 0.28f);
        Vector2 textSize = bannerFont.MeasureString(text) * popScale;

        Vector2 jitter = new(
            Main.rand.NextFloat(-jitterAmp, jitterAmp),
            Main.rand.NextFloat(-jitterAmp * 0.85f, jitterAmp * 0.85f));

        Vector2 basePos = player.Bottom - Main.screenPosition + new Vector2(-textSize.X * 0.5f, 34f) + jitter;

        Vector2 ghostShift = new(jitterAmp * 1.15f + MathF.Sin(time * 45f) * 1.5f, -jitter.Y * 0.6f);
        Utils.DrawBorderStringFourWay(sb, bannerFont, text,
            basePos.X - ghostShift.X, basePos.Y + ghostShift.Y,
            new Color(255, 210, 70) * (0.55f * alpha), Color.Transparent, Vector2.Zero, popScale);

        Utils.DrawBorderStringFourWay(sb, bannerFont, text,
            basePos.X + ghostShift.X, basePos.Y - ghostShift.Y,
            new Color(255, 30, 50) * (0.55f * alpha), Color.Transparent, Vector2.Zero, popScale);

        Color mainCol = cfg?.MaxChargeBannerColor
            ?? Color.Lerp(new Color(255, 45, 55), new Color(255, 235, 150), 0.35f + 0.35f * MathF.Sin(time * 24f));

        Utils.DrawBorderStringFourWay(sb, bannerFont, text,
            basePos.X, basePos.Y,
            mainCol * alpha, new Color(20, 4, 6) * alpha, Vector2.Zero, popScale);
    }

    private static void DrawOverchargeScreenBanner(SpriteBatch sb, Texture2D pixel, int screenW, int screenH,
        DeadeyePlayer modPlayer, DeadeyeProfile? cfg, float time)
    {
        float alpha = modPlayer.OverchargeBannerAlpha;
        float pop = modPlayer.OverchargeBannerPop;

        Color fullWash = Color.Lerp(new Color(8, 12, 24), new Color(35, 10, 18), 0.5f + 0.5f * MathF.Sin(time * 10f));
        sb.Draw(pixel, new Rectangle(0, 0, screenW, screenH), fullWash * (0.58f * alpha));

        const int bands = 12;
        const float maxDepth = 220f;
        for (int i = 0; i < bands; i++)
        {
            float t = 1f - i / (float)bands;
            float bandAlpha = t * t * (0.65f * alpha);
            int step = (int)(maxDepth / bands);
            int offset = i * step;
            Color edgeCol = new Color(15, 45, 70) * bandAlpha;

            sb.Draw(pixel, new Rectangle(0, offset, screenW, step), edgeCol);
            sb.Draw(pixel, new Rectangle(0, screenH - offset - step, screenW, step), edgeCol);
            sb.Draw(pixel, new Rectangle(offset, 0, step, screenH), edgeCol * 0.8f);
            sb.Draw(pixel, new Rectangle(screenW - offset - step, 0, step, screenH), edgeCol * 0.8f);
        }

        DynamicSpriteFont bannerFont = FontAssets.DeathText.Value;
        string text = cfg?.OverchargeBannerText ?? "ALL OF THEM";

        float slam = pop * pop * pop;
        float scale = 1.35f + slam * 0.80f;

        Vector2 size = bannerFont.MeasureString(text) * scale;
        Vector2 jitter = Main.rand.NextVector2Circular(3.5f, 3.5f) * (0.35f + pop * 0.65f) * alpha;
        Vector2 center = new(screenW * 0.5f, screenH * 0.44f);
        Vector2 pos = new Vector2(center.X - size.X * 0.5f, center.Y - size.Y * 0.39f) + jitter;

        int barHeight = (int)(size.Y * 0.84f);
        int barY = (int)(center.Y - barHeight * 0.5f);
        sb.Draw(pixel, new Rectangle(0, barY, screenW, barHeight), new Color(6, 10, 18) * (0.72f * alpha));
        sb.Draw(pixel, new Rectangle(0, barY, screenW, 3), new Color(110, 240, 255) * (0.9f * alpha));
        sb.Draw(pixel, new Rectangle(0, barY + barHeight - 3, screenW, 3), new Color(255, 205, 85) * (0.9f * alpha));

        float chromaShift = 6.5f + slam * 10f;
        Utils.DrawBorderStringFourWay(sb, bannerFont, text, pos.X - chromaShift, pos.Y + 2.5f,
            new Color(70, 235, 255) * (0.75f * alpha), Color.Transparent, Vector2.Zero, scale);
        Utils.DrawBorderStringFourWay(sb, bannerFont, text, pos.X + chromaShift, pos.Y - 2.5f,
            new Color(255, 50, 75) * (0.75f * alpha), Color.Transparent, Vector2.Zero, scale);

        Color mainCol = Color.Lerp(Color.White, new Color(255, 235, 145), 0.45f + 0.45f * MathF.Sin(time * 26f));
        Utils.DrawBorderStringFourWay(sb, bannerFont, text, pos.X, pos.Y,
            mainCol * alpha, new Color(10, 14, 24) * alpha, Vector2.Zero, scale);
    }

    private static void DrawTotalDamageCounter(SpriteBatch sb, Player player, DeadeyePlayer modPlayer)
    {
        float alpha = modPlayer.DamageCounterAlpha;
        float pop = modPlayer.DamageCounterPop;
        float hitStop = modPlayer.HitStopProgress;
        float heat = Math.Clamp(modPlayer.TotalDamageDealt / 35000f, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        string numText = modPlayer.TotalDamageDealt.ToString("N0").Replace(',', ' ');
        DynamicSpriteFont bigFont = FontAssets.DeathText.Value;
        DynamicSpriteFont subFont = FontAssets.MouseText.Value;

        float baseScale = MathHelper.Lerp(0.56f, 0.78f, heat);
        float hitStopSlam = hitStop > 0f ? MathF.Sin(hitStop * MathHelper.PiOver2) * 0.24f : 0f;
        float scale = baseScale + pop * 0.20f + hitStopSlam;

        Vector2 rawSize = bigFont.MeasureString(numText);
        Vector2 origin = new(rawSize.X * 0.5f, rawSize.Y * 0.42f);

        float lift = pop * 9f + hitStop * 6f;
        Vector2 center = player.Top - Main.screenPosition + new Vector2(0f, -44f - lift);

        float shakeAmp = pop * 2.6f + hitStop * 3.5f;
        if (shakeAmp > 0.15f)
            center += Main.rand.NextVector2Circular(shakeAmp, shakeAmp * 0.75f);

        Color accentCol = modPlayer.IsOvercharged
            ? new Color(110, 240, 255)
            : Color.Lerp(new Color(255, 200, 75), new Color(255, 70, 55), heat);

        // 1. Верхний тактический заголовок без фоновой коробки
        string headerText = modPlayer.IsOvercharged
            ? "DEATH SENTENCE"
            : (heat >= 0.75f ? "OVERKILL" : "TOTAL DAMAGE");
        float headerScale = 0.74f + hitStop * 0.1f;
        Vector2 headerSize = subFont.MeasureString(headerText) * headerScale;
        float topEdgeY = center.Y - rawSize.Y * scale * 0.34f;
        Vector2 headerPos = new(center.X - headerSize.X * 0.5f, topEdgeY - headerSize.Y - 2f);

        Utils.DrawBorderStringFourWay(sb, subFont, headerText, headerPos.X, headerPos.Y,
            accentCol * alpha, new Color(12, 8, 10) * alpha, Vector2.Zero, headerScale);

        // 2. Глубокая 3D-тень под крупной цифрой
        Utils.DrawBorderStringFourWay(sb, bigFont, numText, center.X + 3f, center.Y + 4f,
            new Color(10, 4, 6) * (0.85f * alpha), Color.Transparent, origin, scale);

        // 3. Хроматическая аберрация при попадании и в HitStop
        float chromaShift = 2.0f + pop * 6.5f + hitStop * 7.5f;
        Color leftGhost = modPlayer.IsOvercharged
            ? new Color(60, 235, 255) * (0.72f * alpha)
            : new Color(255, 215, 70) * (0.72f * alpha);
        Color rightGhost = new Color(255, 35, 65) * (0.72f * alpha);

        Utils.DrawBorderStringFourWay(sb, bigFont, numText, center.X - chromaShift, center.Y + 1.5f,
            leftGhost, Color.Transparent, origin, scale);
        Utils.DrawBorderStringFourWay(sb, bigFont, numText, center.X + chromaShift, center.Y - 1.5f,
            rightGhost, Color.Transparent, origin, scale);

        // 4. Основная цифра с плотной тёмной обводкой
        Color mainColor = modPlayer.IsOvercharged
            ? Color.Lerp(new Color(145, 245, 255), Color.White, 0.35f + pop * 0.45f)
            : Color.Lerp(new Color(255, 220, 95), new Color(255, 85, 45), heat);

        if (heat > 0.6f || hitStop > 0f)
            mainColor = Color.Lerp(mainColor, Color.White, 0.25f + 0.25f * MathF.Sin(time * 28f));

        mainColor = Color.Lerp(mainColor, Color.White, pop * 0.5f) * alpha;
        Color borderColor = new Color(16, 8, 10) * (0.96f * alpha);

        Utils.DrawBorderStringFourWay(sb, bigFont, numText, center.X, center.Y,
            mainColor, borderColor, origin, scale);
    }

    public override void Unload()
    {
        Texture2D? slashToDispose = smoothSlashTex;
        Texture2D? glowToDispose = radialGlowTex;
        smoothSlashTex = null;
        radialGlowTex = null;

        if (Main.dedServ)
            return;

        if (slashToDispose is { IsDisposed: false } || glowToDispose is { IsDisposed: false })
        {
            Main.QueueMainThreadAction(() =>
            {
                if (slashToDispose is { IsDisposed: false })
                    slashToDispose.Dispose();

                if (glowToDispose is { IsDisposed: false })
                    glowToDispose.Dispose();
            });
        }
    }

    private static Texture2D GetSmoothSlashTexture()
    {
        if (smoothSlashTex is { IsDisposed: false })
            return smoothSlashTex;

        const int w = 128;
        const int h = 32;
        smoothSlashTex = new Texture2D(Main.graphics.GraphicsDevice, w, h);
        Color[] data = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = (y - (h - 1) * 0.5f) / ((h - 1) * 0.5f); // -1..1
            for (int x = 0; x < w; x++)
            {
                float u = (x - (w - 1) * 0.5f) / ((w - 1) * 0.5f); // -1..1
                float absU = MathF.Abs(u);

                // Сужение толщины к краям + плавное гауссово размытие по вертикали
                float taper = Math.Max(0.06f, 1f - u * u);
                float vy = MathF.Abs(v) / taper;
                float verticalGlow = MathF.Exp(-vy * vy * 3.0f);
                float horizontalFade = MathF.Pow(Math.Max(0f, 1f - absU), 1.6f);

                float a = verticalGlow * horizontalFade;
                data[y * w + x] = Color.White * a;
            }
        }

        smoothSlashTex.SetData(data);
        return smoothSlashTex;
    }

    private static Texture2D GetRadialGlowTexture()
    {
        if (radialGlowTex is { IsDisposed: false })
            return radialGlowTex;

        const int size = 64;
        radialGlowTex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
        Color[] data = new Color[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float a = r >= 1f ? 0f : MathF.Pow(1f - r, 2.2f);
                data[y * size + x] = Color.White * a;
            }
        }

        radialGlowTex.SetData(data);
        return radialGlowTex;
    }

    private static void DrawReticleCorners(SpriteBatch sb, Texture2D pixel, Vector2 center, float r, Color color, float thick)
    {
        const float arm = 8f;

        sb.Draw(pixel, center + new Vector2(-r, -r), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(arm, thick), SpriteEffects.None, 0f);
        sb.Draw(pixel, center + new Vector2(-r, -r), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(thick, arm), SpriteEffects.None, 0f);

        sb.Draw(pixel, center + new Vector2(r - arm, -r), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(arm, thick), SpriteEffects.None, 0f);
        sb.Draw(pixel, center + new Vector2(r - thick, -r), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(thick, arm), SpriteEffects.None, 0f);

        sb.Draw(pixel, center + new Vector2(-r, r - thick), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(arm, thick), SpriteEffects.None, 0f);
        sb.Draw(pixel, center + new Vector2(-r, r - arm), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(thick, arm), SpriteEffects.None, 0f);

        sb.Draw(pixel, center + new Vector2(r - arm, r - thick), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(arm, thick), SpriteEffects.None, 0f);
        sb.Draw(pixel, center + new Vector2(r - thick, r - arm), new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(thick, arm), SpriteEffects.None, 0f);
    }

    private static void DrawRing(SpriteBatch sb, Texture2D pixel, Vector2 center, float radius, float thickness, Color color)
    {
        const int segments = 40;
        for (int i = 0; i < segments; i++)
        {
            float a1 = MathHelper.TwoPi * i / segments;
            float a2 = MathHelper.TwoPi * (i + 1) / segments;
            DrawLine(sb, pixel, center + a1.ToRotationVector2() * radius, center + a2.ToRotationVector2() * radius, thickness, color);
        }
    }
}

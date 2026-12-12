#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class EdictOfZeroFrameMercyVisualSystem : PlayerDrawLayer
    {
    private const string LatinCrossTexturePath = "helluvia01/Content/Assets/PerkEffects/ZeroFrameMercyCross";

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ProjectileOverArm);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            if (!player.active || player.dead || drawInfo.shadow != 0f)
                return false;

            return player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer)
                && mercyPlayer.HasPerk;
        }

    protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            if (Main.dedServ)
                return;

            Player player = drawInfo.drawPlayer;
            if (!player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer) || !mercyPlayer.HasPerk)
                return;

            int stacks = mercyPlayer.MercyStacks;
            if (stacks <= 0)
                return;

            int maxStacks = Math.Max(1, EdictOfZeroFrameMercyPerk.MaxMercyStacks);
            float ratio = MathHelper.Clamp(stacks / (float)maxStacks, 0f, 1f);
            bool isMaxStacks = stacks >= maxStacks;

            Vector2 gfxOffset = drawInfo.Position - player.position;
            Vector2 worldCenter = player.MountedCenter + gfxOffset;
            Vector2 screenCenter = worldCenter - Main.screenPosition;

            float time = Main.GlobalTimeWrappedHourly;
            float baseRadius = 48f + ratio * 16f;
            float pulse = 0.92f + 0.08f * MathF.Sin(time * (7f + ratio * 10f));

            Color abyssBack = new(10, 1, 4);
            Color crimsonGlow = isMaxStacks ? new Color(245, 28, 60) : new Color(225, 18, 45);
            Color hotCore = isMaxStacks ? Color.White : new Color(255, 195, 205);

            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D starRay = EffectDrawing.PointedStarRay;

            Vector2 diamondOrigin = diamond.Size() * 0.5f;
            Vector2 ribbonOrigin = ribbon.Size() * 0.5f;

            // 1. Внешние лучи S_Rays от контура круга (внутренняя часть вырезана через innerHoleRatio = 0.44f)
            Texture2D ringRays = EffectDrawing.SapphireRingRayBurst;
            Vector2 ringRaysOrigin = ringRays.Size() * 0.5f;
            float outerRaysDiameter = ((baseRadius * 2f) / 0.44f) * (1.0f + 0.03f * MathF.Sin(time * 8f));
            float ringRaysAlpha = MathHelper.Clamp((0.65f + 0.35f * ratio) * pulse, 0f, 1f);

            // Широкий багровый веер лучей наружу
            drawInfo.DrawDataCache.Add(new DrawData(
                ringRays,
                screenCenter,
                null,
                EffectDrawing.Emission(new Color(235, 24, 58), ringRaysAlpha),
                time * 0.22f,
                ringRaysOrigin,
                outerRaysDiameter / ringRays.Width,
                SpriteEffects.None,
                0
            ));

            // Второй встречный слой для плотности и глубины лучей
            drawInfo.DrawDataCache.Add(new DrawData(
                ringRays,
                screenCenter,
                null,
                EffectDrawing.Emission(crimsonGlow, ringRaysAlpha * 0.85f),
                -time * 0.16f + 0.4f,
                ringRaysOrigin,
                (outerRaysDiameter * 0.94f) / ringRays.Width,
                SpriteEffects.None,
                0
            ));

            // Яркое бело-розовое основание лучей прямо у кромки кольца
            drawInfo.DrawDataCache.Add(new DrawData(
                ringRays,
                screenCenter,
                null,
                EffectDrawing.Emission(hotCore, ringRaysAlpha * 0.72f),
                time * 0.12f,
                ringRaysOrigin,
                (outerRaysDiameter * 0.82f) / ringRays.Width,
                SpriteEffects.None,
                0
            ));

            // 2. Пульсирующая дуга прогресса стаков вокруг игрока
            float arcSweep = MathHelper.TwoPi * Math.Max(0.08f, ratio);
            float arcStartAngle = time * (1.25f + ratio * 1.8f);
            int arcSegments = Math.Clamp((int)(ratio * 36f) + 6, 6, 40);
            float bandThickness = MathHelper.Lerp(4.2f, 9.5f, ratio) * pulse;

            for (int i = 0; i < arcSegments; i++)
            {
                float t0 = i / (float)arcSegments;
                float t1 = (i + 1) / (float)arcSegments;
                float a0 = arcStartAngle + arcSweep * t0;
                float a1 = arcStartAngle + arcSweep * t1;

                Vector2 p0 = screenCenter + a0.ToRotationVector2() * baseRadius;
                Vector2 p1 = screenCenter + a1.ToRotationVector2() * baseRadius;
                Vector2 mid = (p0 + p1) * 0.5f;
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.25f)
                    continue;

                float segRot = diff.ToRotation();
                float tipFade = MathHelper.Clamp(MathF.Min(t1, 1f - t0) / 0.12f, 0.35f, 1f);

                drawInfo.DrawDataCache.Add(new DrawData(
                    diamond,
                    mid,
                    null,
                    EffectDrawing.Surface(abyssBack, 0.88f * tipFade),
                    segRot,
                    diamondOrigin,
                    new Vector2((segLen * 1.45f) / diamond.Width, (bandThickness * 1.85f) / diamond.Height),
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    ribbon,
                    mid,
                    null,
                    EffectDrawing.Emission(crimsonGlow, (0.75f + 0.25f * ratio) * pulse * tipFade),
                    segRot,
                    ribbonOrigin,
                    new Vector2((segLen * 1.35f) / ribbon.Width, bandThickness / ribbon.Height),
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    diamond,
                    mid,
                    null,
                    EffectDrawing.Emission(hotCore, (0.55f + 0.45f * ratio) * tipFade),
                    segRot,
                    diamondOrigin,
                    new Vector2((segLen * 1.15f) / diamond.Width, (bandThickness * 0.40f) / diamond.Height),
                    SpriteEffects.None,
                    0
                ));
            }

            // 3. Чёткие неразмытые шипы вдоль кольца
            DrawSharpRingSpikes(
                ref drawInfo,
                diamond,
                screenCenter,
                baseRadius + 7f,
                stacks,
                maxStacks,
                time,
                abyssBack,
                crimsonGlow,
                hotCore
            );

            // 4. Оккультные руны внутри круга с vectorMotion и нижним слоем glow
            DrawProgressiveInnerSymbols(
                ref drawInfo,
                diamond,
                screenCenter,
                baseRadius * 0.60f,
                stacks,
                maxStacks,
                time,
                abyssBack,
                crimsonGlow,
                hotCore
            );

            // 5. Латинские кресты через одно деление (крест - деление - крест) с S_Rays из-под них
            DrawProgressiveLatinCrosses(
                ref drawInfo,
                diamond,
                starRay,
                bloom,
                screenCenter,
                baseRadius + 24f,
                stacks,
                maxStacks,
                time,
                pulse,
                abyssBack,
                crimsonGlow,
                hotCore
            );

            // 6а. Первая стрелка-крест — следит по кругу за ближайшим врагом или боссом
            if (TryFindEnemyTargetAngle(worldCenter, out float enemyAngle))
            {
                Vector2 enemyPointerPos = screenCenter + enemyAngle.ToRotationVector2() * baseRadius;
                DrawDirectionalCrossFlare(
                    ref drawInfo,
                    starRay,
                    bloom,
                    enemyPointerPos,
                    enemyAngle,
                    mainLength: (isMaxStacks ? 98f : 74f) * pulse,
                    mainThickness: (isMaxStacks ? 15f : 11.5f) * pulse,
                    sideLengthRatio: 0.56f,
                    sideThicknessRatio: 0.62f,
                    abyssBack: abyssBack,
                    crimsonGlow: crimsonGlow,
                    hotCore: hotCore,
                    opacity: 0.82f + 0.18f * ratio
                );
            }

            // 6б. Вторая яркая игла-крест — бегает по кругу за курсором игрока
            if (Main.myPlayer == player.whoAmI)
            {
                Vector2 toCursor = Main.MouseWorld - worldCenter;
                float cursorAngle = toCursor.LengthSquared() > 4f
                    ? toCursor.ToRotation()
                    : (player.direction >= 0 ? 0f : MathHelper.Pi);

                Vector2 cursorPointerPos = screenCenter + cursorAngle.ToRotationVector2() * baseRadius;
                DrawDirectionalCrossFlare(
                    ref drawInfo,
                    starRay,
                    bloom,
                    cursorPointerPos,
                    cursorAngle,
                    mainLength: (isMaxStacks ? 88f : 68f) * pulse,
                    mainThickness: (isMaxStacks ? 13f : 10f) * pulse,
                    sideLengthRatio: 0.52f,
                    sideThicknessRatio: 0.58f,
                    abyssBack: abyssBack,
                    crimsonGlow: new Color(255, 55, 85),
                    hotCore: Color.White,
                    opacity: 0.92f + 0.08f * ratio
                );
            }
        }

        private static void DrawAbyssCenterPulse(
            ref PlayerDrawSet drawInfo,
            Texture2D bloom,
            Vector2 screenCenter,
            float baseRadius,
            float ratio,
            float time)
        {
            // Периодический цикл ~2.5 сек: быстрое расширение из центра почти на весь круг и затухание
            const float periodSeconds = 2.5f;
            float phase = (time % periodSeconds) / periodSeconds;
            if (phase > 0.55f)
                return;

            float t = phase / 0.55f;
            float expand = MathF.Sin(t * MathHelper.PiOver2);
            float envelope = MathF.Sin(t * MathHelper.Pi);

            float flashDiameter = baseRadius * 1.92f * MathHelper.Lerp(0.35f, 1.0f, expand);
            float alpha = (0.48f + 0.34f * ratio) * envelope;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;

            // Глубокий чёрный glow-импульс бездны почти во весь круг
            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                screenCenter,
                null,
                EffectDrawing.Surface(new Color(4, 0, 2), alpha),
                0f,
                bloomOrigin,
                flashDiameter / bloom.Width,
                SpriteEffects.None,
                0
            ));

            // Второе плотное ядро в центре для выраженного контраста
            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                screenCenter,
                null,
                EffectDrawing.Surface(new Color(12, 1, 5), alpha * 0.85f),
                0f,
                bloomOrigin,
                (flashDiameter * 0.68f) / bloom.Width,
                SpriteEffects.None,
                0
            ));
        }

       private static void DrawProgressiveLatinCrosses(
            ref PlayerDrawSet drawInfo,
            Texture2D diamond,
            Texture2D starRay,
            Texture2D bloom,
            Vector2 screenCenter,
            float crossRadius,
            int stacks,
            int maxStacks,
            float time,
            float pulse,
            Color abyssBack,
            Color crimsonGlow,
            Color hotCore)
        {
            const int totalDivisions = 12;
            const int maxCrosses = totalDivisions / 2;

            int unlockedCrosses = Math.Clamp((int)MathF.Ceiling((stacks / (float)maxStacks) * maxCrosses), 0, maxCrosses);
            if (unlockedCrosses <= 0)
                return;

            bool hasSprite = ModContent.HasAsset(LatinCrossTexturePath);
            Texture2D? crossTex = hasSprite
                ? ModContent.Request<Texture2D>(LatinCrossTexturePath, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value
                : null;

            Texture2D rayBurst = EffectDrawing.SapphireRayBurst;
            Vector2 rayOrigin = rayBurst.Size() * 0.5f;
            float baseRot = -time * 0.85f;

            for (int i = 0; i < unlockedCrosses; i++)
            {
                float sectorStartStack = (i / (float)maxCrosses) * maxStacks;
                float appearT = MathHelper.Clamp((stacks - sectorStartStack) / 2f, 0.45f, 1f);

                int divisionIndex = i * 2;
                float angle = baseRot + MathHelper.TwoPi * (divisionIndex + 0.5f) / totalDivisions;
                float outwardRot = angle + MathHelper.PiOver2;
                Vector2 outwardDir = angle.ToRotationVector2();
                Vector2 pos = screenCenter + outwardDir * crossRadius;

                float glowPulse = 0.55f + 0.45f * MathF.Sin(time * 8.5f + i * 1.05f);
                float raysDiameter = (56f + 16f * glowPulse) * pulse;

                // 1. S_Rays лучи строго ИЗ-ПОД центра креста (три слоя для глубины и раскалённого центра)
                drawInfo.DrawDataCache.Add(new DrawData(
                    rayBurst,
                    pos,
                    null,
                    EffectDrawing.Emission(new Color(225, 18, 45), 0.72f * glowPulse * appearT),
                    outwardRot + time * 0.25f,
                    rayOrigin,
                    raysDiameter / rayBurst.Width,
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    rayBurst,
                    pos,
                    null,
                    EffectDrawing.Emission(new Color(255, 75, 105), 0.58f * glowPulse * appearT),
                    outwardRot - time * 0.18f,
                    rayOrigin,
                    (raysDiameter * 0.72f) / rayBurst.Width,
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    rayBurst,
                    pos,
                    null,
                    EffectDrawing.Emission(new Color(255, 205, 215), 0.75f * glowPulse * appearT),
                    outwardRot,
                    rayOrigin,
                    (raysDiameter * 0.40f) / rayBurst.Width,
                    SpriteEffects.None,
                    0
                ));

                if (crossTex != null)
                {
                    float targetHeightPx = (30f + 8f * appearT) * pulse;
                    float scale = targetHeightPx / crossTex.Height;
                    Vector2 crossOrigin = crossTex.Size() * 0.5f;

                    // 2. Тёмная обсидиановая окантовка по силуэту креста, чтобы он чётко читался поверх лучей S_Rays
                    drawInfo.DrawDataCache.Add(new DrawData(
                        crossTex,
                        pos,
                        null,
                        EffectDrawing.Surface(abyssBack, 0.92f * appearT),
                        outwardRot,
                        crossOrigin,
                        scale * 1.12f,
                        SpriteEffects.None,
                        0
                    ));

                    // 3. Сам латинский крест поверх лучей S_Rays
                    drawInfo.DrawDataCache.Add(new DrawData(
                        crossTex,
                        pos,
                        null,
                        Color.White * appearT,
                        outwardRot,
                        crossOrigin,
                        scale,
                        SpriteEffects.None,
                        0
                    ));
                }
                else
                {
                    float vLen = (28f + 6f * appearT) * pulse;
                    float hLen = vLen * 0.62f;
                    Vector2 hCenter = pos + outwardDir * (vLen * 0.14f);
                    Vector2 dOrigin = diamond.Size() * 0.5f;

                    drawInfo.DrawDataCache.Add(new DrawData(diamond, pos, null, EffectDrawing.Surface(abyssBack, 0.96f * appearT), angle, dOrigin, new Vector2(vLen * 1.15f / diamond.Width, 5.8f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, hCenter, null, EffectDrawing.Surface(abyssBack, 0.96f * appearT), outwardRot, dOrigin, new Vector2(hLen * 1.15f / diamond.Width, 5.4f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, pos, null, EffectDrawing.Emission(crimsonGlow, 0.90f * appearT), angle, dOrigin, new Vector2(vLen / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, hCenter, null, EffectDrawing.Emission(crimsonGlow, 0.90f * appearT), outwardRot, dOrigin, new Vector2(hLen / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(starRay, hCenter, null, EffectDrawing.Emission(hotCore, appearT), angle, starRay.Size() * 0.5f, new Vector2(14f / starRay.Width, 3f / starRay.Height), SpriteEffects.None, 0));
                }
            }
        }

        private static void DrawProgressiveInnerSymbols(
            ref PlayerDrawSet drawInfo,
            Texture2D diamond,
            Vector2 screenCenter,
            float innerRadius,
            int stacks,
            int maxStacks,
            float time,
            Color abyssBack,
            Color crimsonGlow,
            Color hotCore)
        {
            const int maxSymbols = 6;
            int unlockedSymbols = Math.Clamp((int)MathF.Ceiling((stacks / (float)maxStacks) * maxSymbols), 0, maxSymbols);
            if (unlockedSymbols <= 0)
                return;

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            float slowSpin = time * 0.35f;

            for (int i = 0; i < unlockedSymbols; i++)
            {
                float sectorStartStack = (i / (float)maxSymbols) * maxStacks;
                float appearT = MathHelper.Clamp((stacks - sectorStartStack) / 2f, 0.35f, 1f);
                float angle = slowSpin + MathHelper.TwoPi * i / maxSymbols;

                Vector2 radialDir = angle.ToRotationVector2();
                Vector2 tangentDir = new(-radialDir.Y, radialDir.X);

                // Живой vectorMotion: плавное радиально-тангенциальное дрейфование каждой руны
                Vector2 vectorMotion =
                    radialDir * (MathF.Sin(time * 3.2f + i * 1.7f) * 4.5f) +
                    tangentDir * (MathF.Cos(time * 2.5f + i * 2.3f) * 3.8f);

                Vector2 symCenter = screenCenter + radialDir * innerRadius + vectorMotion;
                float swayRot = MathF.Sin(time * 2.7f + i * 1.4f) * 0.14f;
                float symRot = angle + MathHelper.PiOver2 + swayRot;
                float glowPulse = 0.60f + 0.40f * MathF.Sin(time * 7.8f + i * 1.3f);

                Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(i);
                if (glyphTex != null)
                {
                    float targetSizePx = (18f + 5f * appearT) * (0.94f + 0.06f * glowPulse);
                    float scale = targetSizePx / Math.Max(glyphTex.Width, glyphTex.Height);
                    Vector2 glyphOrigin = glyphTex.Size() * 0.5f;

                    // 1. Тёмная подложка под руной
                    drawInfo.DrawDataCache.Add(new DrawData(
                        bloom,
                        symCenter,
                        null,
                        EffectDrawing.Surface(abyssBack, 0.68f * appearT),
                        0f,
                        bloomOrigin,
                        (targetSizePx * 1.40f) / bloom.Width,
                        SpriteEffects.None,
                        0
                    ));

                    // 2. Аддитивный glow строго ПОД руной (не перекрывает сам спрайт)
                    drawInfo.DrawDataCache.Add(new DrawData(
                        glyphTex,
                        symCenter,
                        null,
                        EffectDrawing.Emission(crimsonGlow, 0.85f * glowPulse * appearT),
                        symRot,
                        glyphOrigin,
                        scale * (1.20f + 0.06f * glowPulse),
                        SpriteEffects.None,
                        0
                    ));

                    // 3. Чёткая руна поверх glow
                    drawInfo.DrawDataCache.Add(new DrawData(
                        glyphTex,
                        symCenter,
                        null,
                        Color.White * appearT,
                        symRot,
                        glyphOrigin,
                        scale,
                        SpriteEffects.None,
                        0
                    ));
                }
                else
                {
                    Vector2 origin = diamond.Size() * 0.5f;
                    float strokeLen = 11f * appearT;
                    float rotA = symRot + MathHelper.PiOver4;
                    float rotB = symRot - MathHelper.PiOver4;

                    drawInfo.DrawDataCache.Add(new DrawData(diamond, symCenter, null, EffectDrawing.Emission(crimsonGlow, 0.85f * glowPulse * appearT), rotA, origin, new Vector2(strokeLen * 1.25f / diamond.Width, 3.4f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, symCenter, null, EffectDrawing.Emission(crimsonGlow, 0.85f * glowPulse * appearT), rotB, origin, new Vector2(strokeLen * 1.25f / diamond.Width, 3.4f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, symCenter, null, EffectDrawing.Surface(abyssBack, 0.90f * appearT), rotA, origin, new Vector2(strokeLen / diamond.Width, 2.0f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, symCenter, null, EffectDrawing.Emission(hotCore, 0.80f * appearT), rotB, origin, new Vector2((strokeLen * 0.85f) / diamond.Width, 1.5f / diamond.Height), SpriteEffects.None, 0));
                }
            }
        }

        private static bool TryFindEnemyTargetAngle(Vector2 originWorld, out float angle)
        {
            const float maxRangeSq = 1600f * 1600f;
            NPC? best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
                    continue;

                float dSq = Vector2.DistanceSquared(originWorld, npc.Center);
                if (dSq > maxRangeSq)
                    continue;

                float score = npc.boss ? dSq * 0.1f : dSq;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = npc;
                }
            }

            if (best != null)
            {
                Vector2 toTarget = best.Center - originWorld;
                if (toTarget.LengthSquared() > 1f)
                {
                    angle = toTarget.ToRotation();
                    return true;
                }
            }

            angle = 0f;
            return false;
        }
        private static void DrawProgressiveLatinCrosses(
            ref PlayerDrawSet drawInfo,
            Texture2D diamond,
            Texture2D starRay,
            Vector2 screenCenter,
            float crossRadius,
            int stacks,
            int maxStacks,
            float pulse,
            Color abyssBack,
            Color crimsonGlow,
            Color hotCore)
        {
            // Появляются по 1 кресту каждые 4 стака (максимум 5 крестов на 20 стаках)
            const int maxCrosses = 5;
            int unlockedCrosses = Math.Clamp((stacks + 3) / 4, 0, maxCrosses);
            if (unlockedCrosses <= 0)
                return;

            bool hasSprite = ModContent.HasAsset(LatinCrossTexturePath);
            Texture2D? crossTex = hasSprite
                ? ModContent.Request<Texture2D>(LatinCrossTexturePath, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value
                : null;

            // Позиции вокруг верхних и боковых дуг круга
            float[] slotAngles =
            {
                -MathHelper.PiOver2,                // Верх (1-й стак)
                -MathHelper.PiOver2 - 0.62f,        // Верх-лево (5-й стак)
                -MathHelper.PiOver2 + 0.62f,        // Верх-право (9-й стак)
                MathHelper.Pi - 0.35f,              // Лево (13-й стак)
                0.35f                               // Право (17-й стак)
            };

            for (int i = 0; i < unlockedCrosses; i++)
            {
                int unlockThreshold = i * 4 + 1;
                float appearT = MathHelper.Clamp((stacks - unlockThreshold + 1) / 3f, 0.35f, 1f);
                float angle = slotAngles[i];
                Vector2 pos = screenCenter + angle.ToRotationVector2() * crossRadius;

                if (crossTex != null)
                {
                    float targetHeightPx = (30f + 8f * appearT) * pulse;
                    float scale = targetHeightPx / crossTex.Height;

                    drawInfo.DrawDataCache.Add(new DrawData(
                        crossTex,
                        pos,
                        null,
                        Color.White * appearT,
                        0f,
                        crossTex.Size() * 0.5f,
                        scale,
                        SpriteEffects.None,
                        0
                    ));
                }
                else
                {
                    // Процедурный острый латинский крест, если PNG ещё не добавлен в папку
                    float vLen = (28f + 6f * appearT) * pulse;
                    float hLen = vLen * 0.62f;
                    Vector2 hCenter = pos + new Vector2(0f, -vLen * 0.14f);
                    Vector2 dOrigin = diamond.Size() * 0.5f;

                    drawInfo.DrawDataCache.Add(new DrawData(diamond, pos, null, EffectDrawing.Surface(abyssBack, 0.95f * appearT), MathHelper.PiOver2, dOrigin, new Vector2(vLen * 1.18f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, hCenter, null, EffectDrawing.Surface(abyssBack, 0.95f * appearT), 0f, dOrigin, new Vector2(hLen * 1.18f / diamond.Width, 6.0f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, pos, null, EffectDrawing.Emission(crimsonGlow, 0.95f * appearT), MathHelper.PiOver2, dOrigin, new Vector2(vLen / diamond.Width, 4.0f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(diamond, hCenter, null, EffectDrawing.Emission(crimsonGlow, 0.95f * appearT), 0f, dOrigin, new Vector2(hLen / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0));
                    drawInfo.DrawDataCache.Add(new DrawData(starRay, hCenter, null, EffectDrawing.Emission(hotCore, appearT), 0f, starRay.Size() * 0.5f, new Vector2(14f / starRay.Width, 3f / starRay.Height), SpriteEffects.None, 0));
                }
            }
        }

        private static float FindAimTargetAngle(Player player, Vector2 originWorld)
        {
            const float maxRangeSq = 1600f * 1600f;
            NPC? best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
                    continue;

                float dSq = Vector2.DistanceSquared(originWorld, npc.Center);
                if (dSq > maxRangeSq)
                    continue;

                float score = npc.boss ? dSq * 0.1f : dSq;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = npc;
                }
            }

            if (best != null)
            {
                Vector2 toTarget = best.Center - originWorld;
                if (toTarget.LengthSquared() > 1f)
                    return toTarget.ToRotation();
            }

            if (Main.myPlayer == player.whoAmI)
            {
                Vector2 toMouse = Main.MouseWorld - originWorld;
                if (toMouse.LengthSquared() > 4f)
                    return toMouse.ToRotation();
            }

            return player.direction >= 0 ? 0f : MathHelper.Pi;
        }

        private static void DrawDirectionalCrossFlare(
            ref PlayerDrawSet drawInfo,
            Texture2D starRay,
            Texture2D bloom,
            Vector2 screenPos,
            float aimAngle,
            float mainLength,
            float mainThickness,
            float sideLengthRatio,
            float sideThicknessRatio,
            Color abyssBack,
            Color crimsonGlow,
            Color hotCore,
            float opacity)
        {
            Vector2 starOrigin = starRay.Size() * 0.5f;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;

            float sideLength = mainLength * sideLengthRatio;
            float sideThickness = mainThickness * sideThicknessRatio;

            // Лёгкое свечение в центре креста
            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                screenPos,
                null,
                EffectDrawing.Emission(crimsonGlow, 0.42f * opacity),
                0f,
                bloomOrigin,
                (mainLength * 0.85f) / bloom.Width,
                SpriteEffects.None,
                0
            ));

            // Тёмная подложка под главным и боковым лучами
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Surface(abyssBack, 0.85f * opacity),
                aimAngle,
                starOrigin,
                new Vector2((mainLength * 1.15f) / starRay.Width, (mainThickness * 1.65f) / starRay.Height),
                SpriteEffects.None,
                0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Surface(abyssBack, 0.75f * opacity),
                aimAngle + MathHelper.PiOver2,
                starOrigin,
                new Vector2((sideLength * 1.15f) / starRay.Width, (sideThickness * 1.65f) / starRay.Height),
                SpriteEffects.None,
                0
            ));

            // Главный луч (смотрит на цель) — багровая оболочка и яркое ядро
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Emission(crimsonGlow, 0.95f * opacity),
                aimAngle,
                starOrigin,
                new Vector2(mainLength / starRay.Width, mainThickness / starRay.Height),
                SpriteEffects.None,
                0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Emission(hotCore, opacity),
                aimAngle,
                starOrigin,
                new Vector2((mainLength * 0.82f) / starRay.Width, (mainThickness * 0.42f) / starRay.Height),
                SpriteEffects.None,
                0
            ));

            // Боковые лучи (короче и тоньше главных)
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Emission(crimsonGlow, 0.80f * opacity),
                aimAngle + MathHelper.PiOver2,
                starOrigin,
                new Vector2(sideLength / starRay.Width, sideThickness / starRay.Height),
                SpriteEffects.None,
                0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                starRay,
                screenPos,
                null,
                EffectDrawing.Emission(hotCore, 0.85f * opacity),
                aimAngle + MathHelper.PiOver2,
                starOrigin,
                new Vector2((sideLength * 0.78f) / starRay.Width, (sideThickness * 0.38f) / starRay.Height),
                SpriteEffects.None,
                0
            ));
        }
        private static void DrawSharpRingSpikes(
            ref PlayerDrawSet drawInfo,
            Texture2D diamond,
            Vector2 screenCenter,
            float spikeRadius,
            int stacks,
            int maxStacks,
            float time,
            Color abyssBack,
            Color crimsonGlow,
            Color hotCore)
        {
            int spikeCount = Math.Clamp((int)MathF.Ceiling((stacks / (float)maxStacks) * 12f), 1, 12);
            Vector2 origin = diamond.Size() * 0.5f;
            float baseRot = -time * 0.85f;

            for (int i = 0; i < spikeCount; i++)
            {
                float angle = baseRot + MathHelper.TwoPi * i / spikeCount;
                Vector2 pos = screenCenter + angle.ToRotationVector2() * spikeRadius;

                // Чёткий тёмный контур шипа (Surface без размытия)
                drawInfo.DrawDataCache.Add(new DrawData(
                    diamond,
                    pos,
                    null,
                    EffectDrawing.Surface(abyssBack, 0.96f),
                    angle,
                    origin,
                    new Vector2(20f / diamond.Width, 6.2f / diamond.Height),
                    SpriteEffects.None,
                    0
                ));

                // Острое багровое лезвие шипа
                drawInfo.DrawDataCache.Add(new DrawData(
                    diamond,
                    pos,
                    null,
                    EffectDrawing.Surface(crimsonGlow, 0.95f),
                    angle,
                    origin,
                    new Vector2(16.5f / diamond.Width, 3.8f / diamond.Height),
                    SpriteEffects.None,
                    0
                ));

                // Тонкая яркая грань в центре
                drawInfo.DrawDataCache.Add(new DrawData(
                    diamond,
                    pos,
                    null,
                    EffectDrawing.Emission(hotCore, 0.85f),
                    angle,
                    origin,
                    new Vector2(12f / diamond.Width, 1.6f / diamond.Height),
                    SpriteEffects.None,
                    0
                ));
            }
        }
        
    }
    public sealed class EdictOfZeroFrameMercyBackLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => PlayerDrawLayers.BeforeFirstVanillaLayer;

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            if (!player.active || player.dead || drawInfo.shadow != 0f)
                return false;

            return player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer)
                && mercyPlayer.HasPerk
                && mercyPlayer.MercyStacks > 0;
        }

       protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            if (Main.dedServ)
                return;

            Player player = drawInfo.drawPlayer;
            if (!player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer))
                return;

            int stacks = mercyPlayer.MercyStacks;
            if (stacks <= 0)
                return;

            int maxStacks = Math.Max(1, EdictOfZeroFrameMercyPerk.MaxMercyStacks);
            float ratio = MathHelper.Clamp(stacks / (float)maxStacks, 0f, 1f);
            float baseRadius = 48f + ratio * 16f;

            Vector2 gfxOffset = drawInfo.Position - player.position;
            Vector2 screenCenter = player.MountedCenter + gfxOffset - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D rayBurst = EffectDrawing.SapphireRayBurst;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;

            // 1. Постоянная глубокая чёрная заливка на весь внутренний круг (под игроком и под рунами)
            float innerDiameter = baseRadius * 2.65f;
            float baseVoidAlpha = 0.72f + 0.24f * ratio;

            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                screenCenter,
                null,
                EffectDrawing.Surface(new Color(4, 0, 2), baseVoidAlpha),
                0f,
                bloomOrigin,
                innerDiameter / bloom.Width,
                SpriteEffects.None,
                0
            ));

            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                screenCenter,
                null,
                EffectDrawing.Surface(new Color(2, 0, 1), baseVoidAlpha * 0.90f),
                0f,
                bloomOrigin,
                (innerDiameter * 0.82f) / bloom.Width,
                SpriteEffects.None,
                0
            ));

            // 2. Периодическая усиленная чёрная вспышка бездны, заполняющая круг и выходящая за контур
            const float periodSeconds = 2.2f;
            float phase = (time % periodSeconds) / periodSeconds;
            if (phase <= 0.65f)
            {
                float t = phase / 0.65f;
                float expand = MathF.Sin(t * MathHelper.PiOver2);
                float envelope = MathF.Sin(t * MathHelper.Pi);

                float flashDiameter = baseRadius * MathHelper.Lerp(1.65f, 2.55f, expand);
                float flashAlpha = (0.55f + 0.35f * ratio) * envelope;

                drawInfo.DrawDataCache.Add(new DrawData(
                    bloom,
                    screenCenter,
                    null,
                    EffectDrawing.Surface(new Color(3, 0, 1), flashAlpha),
                    0f,
                    bloomOrigin,
                    flashDiameter / bloom.Width,
                    SpriteEffects.None,
                    0
                ));

                drawInfo.DrawDataCache.Add(new DrawData(
                    rayBurst,
                    screenCenter,
                    null,
                    EffectDrawing.Surface(new Color(8, 0, 3), flashAlpha * 0.85f),
                    time * 0.4f,
                    rayBurst.Size() * 0.5f,
                    (flashDiameter * 1.12f) / rayBurst.Width,
                    SpriteEffects.None,
                    0
                ));
            }
        }
    }
    
}

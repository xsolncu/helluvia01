#nullable enable
using System;
using helluvia01.Content.Configs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public struct OmenRuneParticle
{
    public Vector2 Offset;
    public Vector2 Velocity;
    public int Variant;
    public int Age;
    public int MaxAge;
    public float Scale;
    public float Rotation;
    public bool GoldTint;
}

public sealed class SacredOmenCrownLayer : PlayerDrawLayer
{
    private const string CrownTexturePath = "helluvia01/Content/Items/Accessories/SacredOmenCrown";
    private static Asset<Texture2D>? _crownTexture;

    // --- Удобные параметры настройки венца и вспышки креста ---
    private const float CrownSpriteWidthPx = 36f;   // Ширина венца над головой
    private const float CrownVerticalOffset = -20f; // Высота венца над макушкой
    private const float CrossCenterOffsetY = 3f;    // Смещение креста в центр кольца венца
    private const float CrossMaxLengthPx = 64f;     // Максимальный размах лучей креста на пике вспышки

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        if (!ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out ChallengePlayer cp) && cp.ActiveProfile != null;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        float time = Main.GlobalTimeWrappedHourly;

        _crownTexture ??= ModContent.Request<Texture2D>(CrownTexturePath, AssetRequestMode.ImmediateLoad);
        if (!_crownTexture.IsLoaded)
            return;

        Texture2D crownTex = _crownTexture.Value;
        Vector2 origin = crownTex.Size() * 0.5f;

        float crownScale = CrownSpriteWidthPx / Math.Max(1, crownTex.Width);

        float bob = MathF.Sin(time * 3.2f) * 1.8f;
        float verticalOffset = (CrownVerticalOffset + bob) * player.gravDir;

        Vector2 headAnchor = drawInfo.Position
            + new Vector2(player.width * 0.5f, player.gravDir > 0 ? 0f : player.height)
            + new Vector2(0f, verticalOffset)
            - Main.screenPosition;
        headAnchor = headAnchor.Floor();

        float tilt = Math.Clamp(player.velocity.X * 0.025f, -0.24f, 0.24f) * player.gravDir;
        float pulse = 0.84f + 0.16f * MathF.Sin(time * 4.0f);

        Vector2 vel = player.velocity;
        float speed = vel.Length();
        Vector2 motionDir = speed > 0.35f
            ? vel / speed
            : new Vector2(0f, -player.gravDir);

        float streakPixels = MathHelper.Lerp(5f, 24f, Math.Clamp(speed / 11f, 0f, 1f)) * pulse;

        Color goldGlow = new(245, 202, 115);
        Color crimsonGlow = new(220, 24, 48);
        SpriteEffects fx = player.gravDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        // 1. Многослойный Vector Motion шлейф
        const int taps = 10;
        for (int i = taps - 1; i >= 0; i--)
        {
            float t = i / (float)(taps - 1);
            Vector2 offset = -motionDir * (streakPixels * t);
            float weight = MathF.Exp(-t * 2.3f) * (1f - t * 0.5f);
            Color tint = Color.Lerp(goldGlow, crimsonGlow, MathF.Pow(t, 0.75f));

            drawInfo.DrawDataCache.Add(new DrawData(
                crownTex,
                headAnchor + offset,
                null,
                EffectDrawing.Emission(tint, 0.36f * weight * pulse),
                tilt,
                origin,
                crownScale * MathHelper.Lerp(1.06f, 0.92f, t),
                fx,
                0
            ));
        }

        // 2. Сам венец
        Color crownTint = Color.Lerp(Lighting.GetColor((player.Center / 16f).ToPoint()), Color.White, 0.70f);
        drawInfo.DrawDataCache.Add(new DrawData(
            crownTex,
            headAnchor,
            null,
            crownTint,
            tilt,
            origin,
            crownScale,
            fx,
            0
        ));

        // 3. Пульсирующий золотой контур поверх венца
        drawInfo.DrawDataCache.Add(new DrawData(
            crownTex,
            headAnchor,
            null,
            EffectDrawing.Emission(goldGlow, 0.30f * pulse),
            tilt,
            origin,
            crownScale * 1.04f,
            fx,
            0
        ));

        // 4. Периодически вспыхивающий острый крест в центре кольца венца (как на иконке SacredOmen)
        float glintWave = MathF.Max(0f, MathF.Sin(time * 2.4f));
        float glint = MathF.Pow(glintWave, 6f);
        float flareStrength = 0.25f + 0.75f * glint;

        Vector2 crossCenter = headAnchor + new Vector2(0f, CrossCenterOffsetY * player.gravDir).RotatedBy(tilt);

        // Мягкий ореол под крестом на пике вспышки
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        drawInfo.DrawDataCache.Add(new DrawData(
            bloom,
            crossCenter,
            null,
            EffectDrawing.Emission(crimsonGlow, 0.38f * flareStrength),
            0f,
            bloom.Size() * 0.5f,
            (CrossMaxLengthPx * 0.85f * (0.65f + 0.35f * glint)) / bloom.Width,
            SpriteEffects.None,
            0
        ));

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        float horizLen = CrossMaxLengthPx * (0.55f + 0.45f * glint);
        float horizThick = 4.6f + 2.4f * glint;
        float vertLen = CrossMaxLengthPx * 0.82f * (0.55f + 0.45f * glint);
        float vertThick = 4.0f + 2.0f * glint;

        Color darkInk = new(18, 2, 6);
        Color flareColor = Color.Lerp(crimsonGlow, goldGlow, 0.35f + 0.65f * glint);
        Color coreColor = new(255, 245, 235);

        AppendSharpRay(ref drawInfo, diamond, diamondOrigin, crossCenter, tilt, horizLen, horizThick, darkInk, flareColor, coreColor, flareStrength);
        AppendSharpRay(ref drawInfo, diamond, diamondOrigin, crossCenter, tilt + MathHelper.PiOver2, vertLen, vertThick, darkInk, flareColor, coreColor, flareStrength * 0.92f);
    }

    private static void AppendSharpRay(
        ref PlayerDrawSet drawInfo,
        Texture2D diamond,
        Vector2 origin,
        Vector2 pos,
        float rotation,
        float lengthPx,
        float thicknessPx,
        Color darkColor,
        Color glowColor,
        Color coreColor,
        float opacity)
    {
        Vector2 rayScale = new(lengthPx / diamond.Width, thicknessPx / diamond.Height);

        drawInfo.DrawDataCache.Add(new DrawData(
            diamond, pos, null,
            EffectDrawing.Surface(darkColor, 0.55f * opacity),
            rotation, origin, rayScale * new Vector2(1.04f, 1.40f), SpriteEffects.None, 0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            diamond, pos, null,
            EffectDrawing.Emission(glowColor, 0.92f * opacity),
            rotation, origin, rayScale * new Vector2(1.02f, 1.20f), SpriteEffects.None, 0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            diamond, pos, null,
            EffectDrawing.Emission(coreColor, 1.0f * opacity),
            rotation, origin, rayScale * new Vector2(0.92f, 0.45f), SpriteEffects.None, 0
        ));
    }
}

public sealed class SacredOmenRuneLayer : PlayerDrawLayer
{
    private const int RuneSize = 22;
    private const int VariantCount = 6;
    private static Texture2D? _runeAtlas;

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.LastVanillaLayer);

    public override void Unload() => UnloadAtlas();

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        if (!ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out ChallengePlayer cp)
               && cp.ActiveProfile != null
               && cp.ActiveRunes.Count > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (!player.TryGetModPlayer(out ChallengePlayer cp))
            return;

        Texture2D atlas = GetRuneAtlas();
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 runeOrigin = new(RuneSize * 0.5f, RuneSize * 0.5f);

        Vector2 playerCenter = drawInfo.Position + new Vector2(player.width * 0.5f, player.height * 0.5f) - Main.screenPosition;

        Color darkInk = new(14, 1, 4);
        Color crimsonGlow = new(220, 26, 50);
        Color paleGold = new(245, 202, 115);

        for (int i = 0; i < cp.ActiveRunes.Count; i++)
        {
            OmenRuneParticle rune = cp.ActiveRunes[i];
            float progress = rune.Age / (float)Math.Max(1, rune.MaxAge);

            float fadeIn = Math.Clamp(progress / 0.22f, 0f, 1f);
            float fadeOut = Math.Clamp((1f - progress) / 0.35f, 0f, 1f);
            float alpha = fadeIn * fadeOut;
            if (alpha <= 0.01f)
                continue;

            float scale = rune.Scale * MathHelper.Lerp(0.82f, 1.05f, fadeIn);
            Vector2 drawPos = (playerCenter + rune.Offset).Floor();
            Rectangle sourceRect = new(rune.Variant * RuneSize, 0, RuneSize, RuneSize);

            Color primary = rune.GoldTint ? paleGold : crimsonGlow;
            Color secondary = rune.GoldTint ? crimsonGlow : paleGold;

            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                drawPos,
                null,
                EffectDrawing.Emission(secondary, 0.22f * alpha),
                0f,
                bloomOrigin,
                (26f * scale) / bloom.Width,
                SpriteEffects.None,
                0
            ));

            drawInfo.DrawDataCache.Add(new DrawData(
                atlas,
                drawPos,
                sourceRect,
                EffectDrawing.Surface(darkInk, 0.58f * alpha),
                rune.Rotation,
                runeOrigin,
                scale * 1.08f,
                SpriteEffects.None,
                0
            ));

            drawInfo.DrawDataCache.Add(new DrawData(
                atlas,
                drawPos,
                sourceRect,
                EffectDrawing.Emission(primary, 0.88f * alpha),
                rune.Rotation,
                runeOrigin,
                scale,
                SpriteEffects.None,
                0
            ));
        }
    }

    internal static void UnloadAtlas()
    {
        if (_runeAtlas != null)
        {
            Texture2D tex = _runeAtlas;
            _runeAtlas = null;
            Main.QueueMainThreadAction(() =>
            {
                if (!tex.IsDisposed)
                    tex.Dispose();
            });
        }
    }

    private static Texture2D GetRuneAtlas()
    {
        if (_runeAtlas != null && !_runeAtlas.IsDisposed)
            return _runeAtlas;

        const int width = RuneSize * VariantCount;
        const int height = RuneSize;
        Color[] data = new Color[width * height];

        for (int v = 0; v < VariantCount; v++)
        {
            Vector2 c = new(v * RuneSize + RuneSize * 0.5f, height * 0.5f);
            DrawRuneGlyph(data, width, height, c, v);
        }

        _runeAtlas = new Texture2D(Main.instance.GraphicsDevice, width, height);
        _runeAtlas.SetData(data);
        return _runeAtlas;
    }

    private static void DrawRuneGlyph(Color[] data, int w, int h, Vector2 c, int variant)
    {
        switch (variant)
        {
            case 0:
                Stroke(data, w, h, c + new Vector2(0, -11), c + new Vector2(0, 11), 1.4f);
                Stroke(data, w, h, c + new Vector2(-7, -3), c + new Vector2(7, -3), 1.4f);
                Stroke(data, w, h, c + new Vector2(0, -7), c + new Vector2(4, -3), 1.1f);
                Stroke(data, w, h, c + new Vector2(4, -3), c + new Vector2(0, 1), 1.1f);
                Stroke(data, w, h, c + new Vector2(0, 1), c + new Vector2(-4, -3), 1.1f);
                Stroke(data, w, h, c + new Vector2(-4, -3), c + new Vector2(0, -7), 1.1f);
                break;

            case 1:
                Stroke(data, w, h, c + new Vector2(0, -10), c + new Vector2(0, 2), 1.4f);
                Stroke(data, w, h, c + new Vector2(0, 2), c + new Vector2(-6, 11), 1.4f);
                Stroke(data, w, h, c + new Vector2(0, 2), c + new Vector2(6, 11), 1.4f);
                Stroke(data, w, h, c + new Vector2(-7, -4), c + new Vector2(7, -4), 1.3f);
                break;

            case 2:
                Stroke(data, w, h, c + new Vector2(0, -11), c + new Vector2(0, 11), 1.4f);
                Stroke(data, w, h, c + new Vector2(-7, 4), c + new Vector2(7, 4), 1.4f);
                Stroke(data, w, h, c + new Vector2(-4, -8), c + new Vector2(0, -11), 1.2f);
                Stroke(data, w, h, c + new Vector2(4, -8), c + new Vector2(0, -11), 1.2f);
                break;

            case 3:
                Stroke(data, w, h, c + new Vector2(0, -10), c + new Vector2(7, 0), 1.3f);
                Stroke(data, w, h, c + new Vector2(7, 0), c + new Vector2(0, 10), 1.3f);
                Stroke(data, w, h, c + new Vector2(0, 10), c + new Vector2(-7, 0), 1.3f);
                Stroke(data, w, h, c + new Vector2(-7, 0), c + new Vector2(0, -10), 1.3f);
                Stroke(data, w, h, c + new Vector2(0, -12), c + new Vector2(0, 12), 1.2f);
                break;

            case 4:
                Stroke(data, w, h, c + new Vector2(0, -10), c + new Vector2(-7, -2), 1.3f);
                Stroke(data, w, h, c + new Vector2(0, -10), c + new Vector2(7, -2), 1.3f);
                Stroke(data, w, h, c + new Vector2(-7, -2), c + new Vector2(7, 10), 1.3f);
                Stroke(data, w, h, c + new Vector2(7, -2), c + new Vector2(-7, 10), 1.3f);
                break;

            default:
                Stroke(data, w, h, c + new Vector2(0, -11), c + new Vector2(0, 11), 1.4f);
                Stroke(data, w, h, c + new Vector2(-11, 0), c + new Vector2(11, 0), 1.4f);
                Stroke(data, w, h, c + new Vector2(-4, -4), c + new Vector2(4, 4), 1.1f);
                Stroke(data, w, h, c + new Vector2(4, -4), c + new Vector2(-4, 4), 1.1f);
                break;
        }
    }

    private static void Stroke(Color[] data, int w, int h, Vector2 a, Vector2 b, float radius)
    {
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)(dist * 2.5f));
        int rad = (int)MathF.Ceiling(radius);
        float rSq = radius * radius;

        for (int s = 0; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
            int cx = (int)MathF.Round(p.X);
            int cy = (int)MathF.Round(p.Y);

            for (int dy = -rad; dy <= rad; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= h) continue;

                for (int dx = -rad; dx <= rad; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= w) continue;

                    float dSq = dx * dx + dy * dy;
                    if (dSq <= rSq)
                    {
                        float alpha = 1f - (dSq / rSq) * 0.45f;
                        byte aByte = (byte)Math.Clamp((int)(alpha * 255f), 0, 255);
                        int idx = py * w + px;
                        if (aByte > data[idx].A)
                            data[idx] = new Color((byte)255, (byte)255, (byte)255, aByte);
                    }

                }
            }
        }
    }
}
public sealed class SacredOmenWingsLayer : PlayerDrawLayer
{
    private const string WingTexturePath = "helluvia01/Content/Items/Accessories/SacredOmenWing";
    private static Asset<Texture2D>? _wingTexture;

    // --- Удобные параметры настройки крыльев ---
    private const float WingSpriteHeightPx = 35f;     // Размер (высота) крыльев в пикселях
    private const float WingDistanceFromPlayer = 31f; // Расстояние от центра персонажа по горизонтали
    private const float WingVerticalOffset = -22f;     // Смещение по высоте (- вверх, + вниз)

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        if (!ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out ChallengePlayer cp) && cp.ActiveProfile != null;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        float time = Main.GlobalTimeWrappedHourly;

        _wingTexture ??= ModContent.Request<Texture2D>(WingTexturePath, AssetRequestMode.ImmediateLoad);
        if (!_wingTexture.IsLoaded)
            return;

        Texture2D wingTex = _wingTexture.Value;
        Vector2 origin = wingTex.Size() * 0.5f;

        float wingScale = WingSpriteHeightPx / Math.Max(1, wingTex.Height);

        Vector2 auraCenter = drawInfo.Position
            + new Vector2(player.width * 0.5f, player.height * 0.5f + WingVerticalOffset * player.gravDir)
            - Main.screenPosition;
        auraCenter = auraCenter.Floor();

        float pulse = 0.85f + 0.15f * MathF.Sin(time * 4.0f);

        // Независимое парение в воздухе
        float hoverY = MathF.Sin(time * 2.6f + 0.8f) * 2.6f * player.gravDir;
        float radialBreath = MathF.Sin(time * 2.2f) * 2.2f;
        float swayAngle = MathF.Sin(time * 2.4f) * 0.06f;

        // Лёгкое отставание по инерции при резком движении
        Vector2 inertiaLag = -player.velocity * 0.45f;
        if (inertiaLag.LengthSquared() > 36f)
            inertiaLag = Vector2.Normalize(inertiaLag) * 6f;

        Vector2 vel = player.velocity;
        float speed = vel.Length();
        Vector2 motionDir = speed > 0.35f ? vel / speed : new Vector2(0f, -player.gravDir);
        float streakPixels = MathHelper.Lerp(4f, 20f, Math.Clamp(speed / 11f, 0f, 1f)) * pulse;

        Color goldGlow = new(245, 202, 115);
        Color crimsonGlow = new(220, 24, 48);
        Color baseTint = Color.Lerp(Lighting.GetColor((player.Center / 16f).ToPoint()), Color.White, 0.70f);

        float horizontalRadius = WingDistanceFromPlayer + radialBreath;

        for (int side = -1; side <= 1; side += 2)
        {
            bool isLeft = side < 0;

            Vector2 anchor = auraCenter
                + inertiaLag
                + new Vector2(side * horizontalRadius, hoverY);

            float rotation = side * swayAngle * player.gravDir;

            SpriteEffects fx = isLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (player.gravDir < 0)
                fx |= SpriteEffects.FlipVertically;

            // 1. Световой шлейф скорости (Vector Motion)
            const int taps = 7;
            for (int i = taps - 1; i >= 0; i--)
            {
                float t = i / (float)(taps - 1);
                Vector2 offset = -motionDir * (streakPixels * t);
                float weight = MathF.Exp(-t * 2.3f) * (1f - t * 0.5f);
                Color tint = Color.Lerp(goldGlow, crimsonGlow, MathF.Pow(t, 0.75f));

                drawInfo.DrawDataCache.Add(new DrawData(
                    wingTex,
                    anchor + offset,
                    null,
                    EffectDrawing.Emission(tint, 0.32f * weight * pulse),
                    rotation,
                    origin,
                    wingScale * MathHelper.Lerp(1.06f, 0.92f, t),
                    fx,
                    0
                ));
            }

            // 2. Парящая шипастая дуга
            drawInfo.DrawDataCache.Add(new DrawData(
                wingTex,
                anchor,
                null,
                baseTint,
                rotation,
                origin,
                wingScale,
                fx,
                0
            ));

            // 3. Пульсирующий багрово-золотой контур
            drawInfo.DrawDataCache.Add(new DrawData(
                wingTex,
                anchor,
                null,
                EffectDrawing.Emission(crimsonGlow, 0.46f * pulse),
                rotation,
                origin,
                wingScale * 1.23f,
                fx,
                0
            ));
        }
    }
}
public sealed class SacredOmenEyeTrailLayer : PlayerDrawLayer
{
    // --- Настройки звёздочки и красного шлейфа ---
    private const float TrailMaxWidthPx = 6.0f; // Ширина красной ленты у самого глаза
    private const float StarSpanPx = 27f;       // Размах лучей звёздочки (почти на весь глаз)

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        if (!ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out ChallengePlayer cp) && cp.ActiveProfile != null;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (!player.TryGetModPlayer(out ChallengePlayer cp))
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float speed = player.velocity.Length();
        float speedFactor = Math.Clamp(speed / 9f, 0f, 1f);
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 6f);

        int frameIndex = player.bodyFrame.Height > 0 ? player.bodyFrame.Y / player.bodyFrame.Height : 0;
        float headBobY = frameIndex >= 0 && frameIndex < Main.OffsetsPlayerHeadgear.Length
            ? Main.OffsetsPlayerHeadgear[frameIndex].Y
            : 0f;

        Vector2 eyeScreenPos = drawInfo.Position + new Vector2(
            player.width * 0.5f + 2f * player.direction,
            player.gravDir > 0 ? (10f + headBobY) : (player.height - (10f + headBobY))
        ) - Main.screenPosition;
        Vector2 liveEyeWorldPos = eyeScreenPos + Main.screenPosition;

        Color darkOutline = new(24, 2, 6);
        Color deepCrimson = new(215, 16, 38);
        Color brightCrimson = new(255, 58, 78);

        // 1. Сплошной красный ленточный трейл
        int count = cp.EyeTrailWorldPoints.Count;
        if (count >= 2)
        {
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Vector2 ribbonOrigin = ribbon.Size() * 0.5f;

            Vector2 GetTrailWorldPoint(int index) =>
                index <= 0 ? liveEyeWorldPos : cp.EyeTrailWorldPoints[Math.Min(index, count - 1)];

            const int subSteps = 4;
            int totalSamples = (count - 1) * subSteps;
            Vector2 prevScreen = eyeScreenPos;

            for (int s = 1; s <= totalSamples; s++)
            {
                float globalT = s / (float)totalSamples; // 0 (у глаза) .. 1 (кончик хвоста)
                int segIdx = Math.Min((s - 1) / subSteps, count - 2);
                float localT = (s - segIdx * subSteps) / (float)subSteps;

                Vector2 p0 = GetTrailWorldPoint(segIdx - 1);
                Vector2 p1 = GetTrailWorldPoint(segIdx);
                Vector2 p2 = GetTrailWorldPoint(segIdx + 1);
                Vector2 p3 = GetTrailWorldPoint(segIdx + 2);

                Vector2 currScreen = Vector2.CatmullRom(p0, p1, p2, p3, localT) - Main.screenPosition;
                Vector2 delta = currScreen - prevScreen;
                float len = delta.Length();

                if (len > 0.12f)
                {
                    float taper = MathF.Pow(1f - globalT, 1.15f);
                    float alpha = taper * (0.70f + 0.30f * speedFactor);
                    float width = TrailMaxWidthPx * (0.80f + 0.20f * speedFactor) * taper;

                    Vector2 mid = (prevScreen + currScreen) * 0.5f;
                    float angle = delta.ToRotation();
                    Vector2 scale = new((len * 1.06f) / ribbon.Width, width / ribbon.Height);

                    // Тёмная подложка
                    drawInfo.DrawDataCache.Add(new DrawData(
                        ribbon, mid, null,
                        EffectDrawing.Surface(darkOutline, 0.45f * alpha),
                        angle, ribbonOrigin, scale * new Vector2(1.0f, 1.45f), SpriteEffects.None, 0
                    ));

                    // Основная насыщенно-красная лента
                    drawInfo.DrawDataCache.Add(new DrawData(
                        ribbon, mid, null,
                        EffectDrawing.Emission(deepCrimson, 0.95f * alpha),
                        angle, ribbonOrigin, scale, SpriteEffects.None, 0
                    ));

                    // Ярко-алое ядро внутри ленты
                    drawInfo.DrawDataCache.Add(new DrawData(
                        ribbon, mid, null,
                        EffectDrawing.Emission(brightCrimson, 0.85f * alpha * (1f - globalT * 0.45f)),
                        angle, ribbonOrigin, scale * new Vector2(1.0f, 0.42f), SpriteEffects.None, 0
                    ));
                }

                prevScreen = currScreen;
            }
        }

        // 2. Крупная четырёхлучевая звёздочка на весь глаз
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Vector2 starOrigin = starRay.Size() * 0.5f;

        float span = StarSpanPx * (0.90f + 0.25f * speedFactor) * pulse;
        float thick = 3.2f + 1.0f * speedFactor;

        Vector2 horizScale = new(span / starRay.Width, thick / starRay.Height);
        Vector2 vertScale = new((span * 0.88f) / starRay.Width, (thick * 0.92f) / starRay.Height);

        drawInfo.DrawDataCache.Add(new DrawData(
            starRay, eyeScreenPos, null,
            EffectDrawing.Emission(deepCrimson, 0.95f * pulse),
            0f, starOrigin, horizScale * 1.18f, SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            starRay, eyeScreenPos, null,
            EffectDrawing.Emission(deepCrimson, 0.95f * pulse),
            MathHelper.PiOver2, starOrigin, vertScale * 1.18f, SpriteEffects.None, 0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            starRay, eyeScreenPos, null,
            EffectDrawing.Emission(Color.White, 0.98f),
            0f, starOrigin, horizScale * new Vector2(0.78f, 0.45f), SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            starRay, eyeScreenPos, null,
            EffectDrawing.Emission(Color.White, 0.98f),
            MathHelper.PiOver2, starOrigin, vertScale * new Vector2(0.78f, 0.45f), SpriteEffects.None, 0
        ));
    }
}
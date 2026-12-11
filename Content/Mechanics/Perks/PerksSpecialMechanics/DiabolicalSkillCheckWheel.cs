#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public enum SkillCheckOutcome : byte
    {
        Pending = 0,
        Success = 1,
        Perfect = 2,
        Failed = 3
    }

    public sealed class DiabolicalSkillCheckWheel
    {
        public bool IsActive { get; private set; }
        public int NormalWaveDamage { get; private set; }
        public int PerfectWaveDamage { get; private set; }
        public float PendingKnockBack { get; private set; }

        private const string FrameTexturePath = "helluvia01/Content/Assets/PerkUI/DiabolicalWheelFrame";

        private float _cursorAngle;
        private float _angularSpeed;
        private float _zoneCenterAngle;
        private float _zoneHalfWidth;
        private float _perfectHalfWidth;
        private float _speedFactor = 1f;
        private int _elapsedTicks;
        private int _maxTicks;
        private bool _waitInputRelease;
        private bool _wasMouseDown;

        public void Start(int normalWaveDamage, int perfectWaveDamage, float knockBack, int effectiveUseTime, float speedMultiplier = 1f)
        {
            IsActive = true;
            NormalWaveDamage = normalWaveDamage;
            PerfectWaveDamage = perfectWaveDamage;
            PendingKnockBack = knockBack;
            _elapsedTicks = 0;

            bool isMirrorEchoCheck = speedMultiplier > 1.05f;

            // Чем выше скорость атаки оружия (ниже effectiveUseTime), тем быстрее крутится стрелка
            float rawRatio = 24f / Math.Max(4f, effectiveUseTime);
            float weaponSpeedScale = MathHelper.Clamp(MathF.Pow(rawRatio, 0.65f), 0.72f, 2.25f);

            _speedFactor = weaponSpeedScale * speedMultiplier;
            _maxTicks = Math.Max(28, (int)MathF.Round(75f / _speedFactor));

            float dir = Main.rand.NextBool() ? 1f : -1f;
            _angularSpeed = (MathHelper.TwoPi / _maxTicks) * dir;

            _cursorAngle = Main.rand.NextFloat(MathHelper.TwoPi);
            float minLead = _speedFactor > 1.4f ? 2.4f : 2.0f;
            float leadOffset = dir * Main.rand.NextFloat(minLead, 4.1f);
            _zoneCenterAngle = MathHelper.WrapAngle(_cursorAngle + leadOffset);

            _zoneHalfWidth = isMirrorEchoCheck ? 0.92f : 0.62f;
            _perfectHalfWidth = isMirrorEchoCheck ? 0.21f : 0.16f; // ~18.5° идеальное ядро по центру

            bool mouseNow = Main.mouseLeft;
            _waitInputRelease = mouseNow;
            _wasMouseDown = mouseNow;
        }

        public void Cancel()
        {
            IsActive = false;
            NormalWaveDamage = 0;
            PerfectWaveDamage = 0;
        }

        public SkillCheckOutcome Update()
        {
            if (!IsActive)
                return SkillCheckOutcome.Pending;

            _elapsedTicks++;
            _cursorAngle = MathHelper.WrapAngle(_cursorAngle + _angularSpeed);

            bool mouseDown = Main.mouseLeft;

            if (_waitInputRelease)
            {
                if (!mouseDown)
                    _waitInputRelease = false;

                _wasMouseDown = mouseDown;
                return SkillCheckOutcome.Pending;
            }

            // Активация строго по новому нажатию ЛКМ (Пробел не используется)
            bool justPressed = mouseDown && !_wasMouseDown;
            _wasMouseDown = mouseDown;

            if (justPressed)
            {
                float diff = MathF.Abs(MathHelper.WrapAngle(_cursorAngle - _zoneCenterAngle));
                IsActive = false;

                if (diff <= _perfectHalfWidth)
                    return SkillCheckOutcome.Perfect;

                return diff <= _zoneHalfWidth ? SkillCheckOutcome.Success : SkillCheckOutcome.Failed;
            }

            if (_elapsedTicks >= _maxTicks)
            {
                IsActive = false;
                return SkillCheckOutcome.Failed;
            }

            return SkillCheckOutcome.Pending;
        }

        public void Draw(SpriteBatch sb, Vector2 center)
        {
            if (!IsActive || Main.dedServ)
                return;

            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D starRay = EffectDrawing.PointedStarRay;
            Vector2 diamondOrigin = diamond.Size() * 0.5f;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            Vector2 starOrigin = starRay.Size() * 0.5f;

            const float radius = 108f;
            float fadeIn = MathHelper.Clamp(_elapsedTicks / 6f, 0f, 1f);
            float time = Main.GlobalTimeWrappedHourly;
            float pulse = 0.92f + 0.08f * MathF.Sin(time * 18f);

            float angleDiff = MathF.Abs(MathHelper.WrapAngle(_cursorAngle - _zoneCenterAngle));
            bool inSweetSpot = angleDiff <= _zoneHalfWidth;
            bool inPerfectSpot = angleDiff <= _perfectHalfWidth;

            Color pitchBlack = new(6, 0, 2);
            Color crimsonGlow = inSweetSpot ? new Color(255, 75, 105) : new Color(235, 22, 54);
            Color hotCore = inSweetSpot ? Color.White : new Color(255, 185, 205);

            // 1. Внешняя декоративная PNG-окантовка (строго ПЕРЕД DrawSharpCrossFlare)
            if (ModContent.HasAsset(FrameTexturePath))
            {
                Texture2D frameTex = ModContent.Request<Texture2D>(FrameTexturePath, AssetRequestMode.ImmediateLoad).Value;
                float frameScale = (radius * 2.55f) / frameTex.Width;
                sb.Draw(
                    frameTex,
                    center,
                    null,
                    Color.White * (0.94f * fadeIn),
                    time * 0.22f,
                    frameTex.Size() * 0.5f,
                    frameScale,
                    SpriteEffects.None,
                    0f
                );
            }
            else
            {
                const int ringSegments = 48;
                for (int i = 0; i < ringSegments; i++)
                {
                    float a0 = MathHelper.TwoPi * i / ringSegments;
                    float a1 = MathHelper.TwoPi * (i + 1) / ringSegments;
                    Vector2 p0 = center + a0.ToRotationVector2() * radius;
                    Vector2 p1 = center + a1.ToRotationVector2() * radius;
                    Vector2 mid = (p0 + p1) * 0.5f;
                    float segLen = Vector2.Distance(p0, p1) * 1.28f;
                    float rot = (p1 - p0).ToRotation();

                    sb.Draw(
                        diamond, mid, null,
                        EffectDrawing.Surface(pitchBlack, 0.85f * fadeIn),
                        rot, diamondOrigin,
                        new Vector2(segLen / diamond.Width, 18f / diamond.Height),
                        SpriteEffects.None, 0f
                    );
                }
            }

            // 2. Чёткая оккультная крест-звезда в центре на игроке (progress 0.16..0.26 = максимальная резкость лучей)
            float centerBloomSize = inPerfectSpot ? 210f : (inSweetSpot ? 175f : 85f);
            sb.Draw(
                bloom, center, null,
                EffectDrawing.Emission(crimsonGlow, (inSweetSpot ? 0.52f : 0.26f) * fadeIn),
                0f, bloomOrigin,
                centerBloomSize / bloom.Width,
                SpriteEffects.None, 0f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: center,
                forwardRotation: time * (inSweetSpot ? 1.15f : 0.65f),
                progress: inPerfectSpot ? 0.16f : (inSweetSpot ? 0.20f : 0.28f),
                maxLengthPx: inPerfectSpot ? 440f : (inSweetSpot ? 360f : 150f),
                maxThicknessPx: inPerfectSpot ? 34f : (inSweetSpot ? 28f : 13f),
                darkColor: pitchBlack,
                glowColor: crimsonGlow,
                coreColor: hotCore,
                opacity: (inSweetSpot ? 1.0f : 0.88f) * fadeIn,
                crossRatio: 0.92f
            );

            // 3. Сплошная багровая дуга основной зоны успеха
            const int arcSamples = 72;
            float startA = _zoneCenterAngle - _zoneHalfWidth;
            float endA = _zoneCenterAngle + _zoneHalfWidth;
            float bandWidthPx = inSweetSpot ? 32f : 28f;

            for (int i = 0; i <= arcSamples; i++)
            {
                float t = i / (float)arcSamples;
                float a = MathHelper.Lerp(startA, endA, t);
                Vector2 pos = center + a.ToRotationVector2() * radius;
                float edgeFade = MathHelper.Clamp(MathF.Min(t, 1f - t) / 0.07f, 0.25f, 1f);

                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Emission(crimsonGlow, 0.34f * fadeIn * pulse * edgeFade),
                    0f, bloomOrigin,
                    (bandWidthPx * 1.28f) / bloom.Width,
                    SpriteEffects.None, 0f
                );

                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Emission(new Color(255, 145, 165), (inSweetSpot ? 0.34f : 0.22f) * fadeIn * edgeFade),
                    0f, bloomOrigin,
                    (bandWidthPx * 0.52f) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }

            // 3b. Чёткое, неразмытое ядро Perfect Beat в середине дуги
            const int perfectSegs = 16;
            float perfStart = _zoneCenterAngle - _perfectHalfWidth;
            float perfEnd = _zoneCenterAngle + _perfectHalfWidth;
            float coreThick = inPerfectSpot ? 11f : 7.5f;

            for (int i = 0; i < perfectSegs; i++)
            {
                float a0 = MathHelper.Lerp(perfStart, perfEnd, i / (float)perfectSegs);
                float a1 = MathHelper.Lerp(perfStart, perfEnd, (i + 1) / (float)perfectSegs);
                Vector2 p0 = center + a0.ToRotationVector2() * radius;
                Vector2 p1 = center + a1.ToRotationVector2() * radius;
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.2f)
                    continue;

                float rot = diff.ToRotation();
                Vector2 mid = (p0 + p1) * 0.5f;

                // Тёмная подложка под идеальным сектором, чтобы белый цвет не сливался с красным фоном
                sb.Draw(
                    diamond, mid, null,
                    EffectDrawing.Surface(pitchBlack, 0.88f * fadeIn),
                    rot, diamondOrigin,
                    new Vector2((segLen * 1.45f) / diamond.Width, (coreThick * 2.1f) / diamond.Height),
                    SpriteEffects.None, 0f
                );

                // Острая белоснежная полоса Perfect Beat
                sb.Draw(
                    diamond, mid, null,
                    EffectDrawing.Emission(Color.White, (inPerfectSpot ? 1.0f : 0.90f) * fadeIn),
                    rot, diamondOrigin,
                    new Vector2((segLen * 1.40f) / diamond.Width, coreThick / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            // Чёткие радиальные ворота по краям Perfect Beat (показывают точные границы идеального окна)
            for (int side = -1; side <= 1; side += 2)
            {
                float pEdgeA = _zoneCenterAngle + side * _perfectHalfWidth;
                Vector2 pEdgePos = center + pEdgeA.ToRotationVector2() * radius;

                sb.Draw(
                    diamond, pEdgePos, null,
                    EffectDrawing.Surface(pitchBlack, 0.96f * fadeIn),
                    pEdgeA, diamondOrigin,
                    new Vector2(34f / diamond.Width, 7.5f / diamond.Height),
                    SpriteEffects.None, 0f
                );

                sb.Draw(
                    diamond, pEdgePos, null,
                    EffectDrawing.Emission(Color.White, fadeIn),
                    pEdgeA, diamondOrigin,
                    new Vector2(30f / diamond.Width, 3.2f / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            // Звёздный прицел ровно в геометрическом центре дуги
            Vector2 exactCenterPos = center + _zoneCenterAngle.ToRotationVector2() * radius;
            float centerStarScale = inPerfectSpot ? 1.35f : 1.0f;
            sb.Draw(
                starRay, exactCenterPos, null,
                EffectDrawing.Emission(Color.White, fadeIn),
                _zoneCenterAngle, starOrigin,
                new Vector2((42f * centerStarScale) / starRay.Width, (8f * centerStarScale) / starRay.Height),
                SpriteEffects.None, 0f
            );
            sb.Draw(
                starRay, exactCenterPos, null,
                EffectDrawing.Emission(Color.White, fadeIn),
                _zoneCenterAngle + MathHelper.PiOver2, starOrigin,
                new Vector2((28f * centerStarScale) / starRay.Width, (7f * centerStarScale) / starRay.Height),
                SpriteEffects.None, 0f
            );

            // Радиальные бортики по внешним краям всей зоны успеха
            for (int side = -1; side <= 1; side += 2)
            {
                float edgeA = _zoneCenterAngle + side * _zoneHalfWidth;
                Vector2 edgePos = center + edgeA.ToRotationVector2() * radius;

                sb.Draw(
                    diamond, edgePos, null,
                    EffectDrawing.Surface(pitchBlack, 0.94f * fadeIn),
                    edgeA, diamondOrigin,
                    new Vector2(38f / diamond.Width, 9f / diamond.Height),
                    SpriteEffects.None, 0f
                );

                sb.Draw(
                    diamond, edgePos, null,
                    EffectDrawing.Emission(hotCore, fadeIn),
                    edgeA, diamondOrigin,
                    new Vector2(34f / diamond.Width, 4.2f / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            // 4. Шлейф за вращающейся стрелкой
            int trailCount = Math.Clamp((int)(6 * _speedFactor), 5, 12);
            for (int tr = 1; tr <= trailCount; tr++)
            {
                float trailA = _cursorAngle - _angularSpeed * tr * 1.15f;
                Vector2 trailPos = center + trailA.ToRotationVector2() * radius;
                float trAlpha = (1f - tr / (float)(trailCount + 1)) * 0.55f * fadeIn;
                sb.Draw(
                    bloom, trailPos, null,
                    EffectDrawing.Emission(inPerfectSpot ? Color.White : crimsonGlow, trAlpha),
                    0f, bloomOrigin, (24f - tr * 1.4f) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }

            // 5. Крупный клинок-указатель
            Vector2 needleDir = _cursorAngle.ToRotationVector2();
            Vector2 needlePos = center + needleDir * radius;

            sb.Draw(
                bloom, needlePos, null,
                EffectDrawing.Emission(inPerfectSpot ? Color.White : crimsonGlow, fadeIn),
                0f, bloomOrigin, (inPerfectSpot ? 54f : (inSweetSpot ? 46f : 38f)) / bloom.Width,
                SpriteEffects.None, 0f
            );

            sb.Draw(
                diamond, needlePos, null,
                EffectDrawing.Emission(Color.White, fadeIn),
                _cursorAngle, diamondOrigin,
                new Vector2(46f / diamond.Width, 8f / diamond.Height),
                SpriteEffects.None, 0f
            );
        }
    }
}
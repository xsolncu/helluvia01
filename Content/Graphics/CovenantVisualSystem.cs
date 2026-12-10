#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Graphics;

public sealed class CovenantVisualSystem : ModSystem
{
    private struct WorldInkPool
    {
        public bool Active;
        public Vector2 WorldPos;
        public float MaxRadiusWorld;
        public float CurrentRadiusWorld;
        public float Seed;
        public int Age;
        public int MaxAge;
        public Vector2 SmoothedPlayerDrag;
    }

    public static bool TryGetActiveInkPool(out Vector2 center, out float radius)
    {
        center = _inkPool.WorldPos;
        radius = _inkPool.CurrentRadiusWorld;
        return _inkPool.Active;
    }

    public static Vector2 ActiveInkPlayerDrag => _inkPool.SmoothedPlayerDrag;

    private static WorldInkPool _inkPool;
    public static bool HasActiveInkPool => _inkPool.Active;

    private struct GlassFracture
    {
        public Vector2 ScreenPos;
        public float Scale;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct TargetStigmaFlare
    {
        public Vector2 WorldPos;
        public int TargetNpcIndex;
        public Vector2 LocalOffset;
        public float Scale;
        public float Intensity;
        public float Rotation;
        public int Age;
        public int MaxAge;
    }

    private struct HurtSharpCross
    {
        public Vector2 WorldPos;
        public float MaxLength;
        public float Thickness;
        public float AberrationOffset;
        public float Rotation;
        public int Age;
        public int MaxAge;
    }

    private struct AshenVeilRequest
    {
        public bool Active;
        public float AimAngle;
        public float VeilIntensity;
        public float PlumeSizeScale;
        public int RibbonCount;
        public float SwirlSpeed;
    }

    private struct SanctuaryRingRequest
    {
        public bool Active;
        public Vector2 WorldCenter;
        public float WorldRadius;
        public float Intensity;
        public float RotationSpeed;
        public int NodeCount;
    }

    private static readonly List<GlassFracture> _fractures = new(16);
    private static readonly List<TargetStigmaFlare> _stigmas = new(24);
    private static readonly List<HurtSharpCross> _hurtCrosses = new(8);

    private static AshenVeilRequest _ashReq;
    private static float _ashAlpha;

    private static SanctuaryRingRequest _ringReq;
    private static float _ringAlpha;
    private static float _ringAngle;

    public override void OnWorldUnload()
    {
        _inkPool = default;
        _fractures.Clear();
        _stigmas.Clear();
        _hurtCrosses.Clear();
        _ashReq = default;
        _ashAlpha = 0f;
        _ringReq = default;
        _ringAlpha = 0f;
    }

    /// <summary>Создаёт единую чернильную зону в мировых координатах (заменяет предыдущую).</summary>
    public static void SpawnWorldInkPool(Vector2 worldPos, float maxRadiusWorld, int durationTicks)
    {
        if (Main.dedServ)
            return;

        _inkPool = new WorldInkPool
        {
            Active = true,
            WorldPos = worldPos,
            MaxRadiusWorld = Math.Max(40f, maxRadiusWorld),
            CurrentRadiusWorld = maxRadiusWorld * 0.18f,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(60, durationTicks)
        };
    }

    /// <summary>Проверяет, находится ли мировая точка внутри активной зоны чернил.</summary>
    public static bool IsInsideInkPool(Vector2 worldPos)
    {
        if (!_inkPool.Active || _inkPool.CurrentRadiusWorld <= 4f)
            return false;

        return Vector2.DistanceSquared(_inkPool.WorldPos, worldPos) <= _inkPool.CurrentRadiusWorld * _inkPool.CurrentRadiusWorld;
    }

    public static void SpawnGlassFracture(Vector2 worldPos, float scale = 1f, int durationTicks = 190)
    {
        if (Main.dedServ)
            return;

        if (_fractures.Count >= 16)
            _fractures.RemoveAt(0);

        Vector2 screenPos = Vector2.Transform(worldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        _fractures.Add(new GlassFracture
        {
            ScreenPos = screenPos,
            Scale = scale,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(30, durationTicks)
        });

        ScreenPostProcessSystem.RequestFocusWarp(
            worldCenter: worldPos,
            strength: 0.55f * scale,
            powerScale: 0.24f,
            maxRadius: 0.36f,
            rise: 0.65f,
            fall: 0.06f
        );
    }

    /// <summary>Создаёт крупную, долго затухающую вспышку прямо на враге, перекрывающую его силуэт.</summary>
    public static void SpawnTargetStigma(
        NPC? target,
        Vector2 worldPos,
        float scale = 1.65f,
        float intensity = 1.05f,
        int durationTicks = 150,
        int maxFlares = 14)
    {
        if (Main.dedServ)
            return;

        while (_stigmas.Count >= Math.Max(1, maxFlares))
            _stigmas.RemoveAt(0);

        int npcIdx = target != null && target.active ? target.whoAmI : -1;
        Vector2 offset = npcIdx >= 0 ? (worldPos - target!.Center) : Vector2.Zero;

        _stigmas.Add(new TargetStigmaFlare
        {
            WorldPos = worldPos,
            TargetNpcIndex = npcIdx,
            LocalOffset = offset,
            Scale = scale,
            Intensity = Math.Clamp(intensity, 0.1f, 1.6f),
            Rotation = Main.rand.NextFloat(-0.35f, 0.35f),
            Age = 0,
            MaxAge = Math.Max(20, durationTicks)
        });
    }

    /// <summary>Создаёт резкий крест SharpCross с хроматическим расслоением поверх игрока при получении урона.</summary>
    public static void SpawnHurtSharpCross(
        Vector2 worldPos,
        float maxLength = 190f,
        float thickness = 8.5f,
        float aberrationOffset = 5.5f,
        int durationTicks = 32)
    {
        if (Main.dedServ)
            return;

        if (_hurtCrosses.Count >= 8)
            _hurtCrosses.RemoveAt(0);

        _hurtCrosses.Add(new HurtSharpCross
        {
            WorldPos = worldPos,
            MaxLength = maxLength,
            Thickness = thickness,
            AberrationOffset = aberrationOffset,
            Rotation = Main.rand.NextFloat(-0.12f, 0.12f),
            Age = 0,
            MaxAge = Math.Max(10, durationTicks)
        });
    }

    public static void RequestAshenVeil(
        float aimAngle,
        float intensity,
        float plumeSizeScale,
        int ribbonCount,
        float swirlSpeed)
    {
        _ashReq = new AshenVeilRequest
        {
            Active = true,
            AimAngle = aimAngle,
            VeilIntensity = Math.Clamp(intensity, 0f, 1.2f),
            PlumeSizeScale = Math.Max(0.2f, plumeSizeScale),
            RibbonCount = Math.Clamp(ribbonCount, 2, 32),
            SwirlSpeed = swirlSpeed
        };
    }

    /// <summary>Отрисовывает границу ауры затмения вокруг персонажа в мировых координатах.</summary>
    public static void RequestSanctuaryRing(
        Vector2 worldCenter,
        float worldRadius,
        float intensity,
        float rotationSpeed,
        int nodeCount)
    {
        _ringReq = new SanctuaryRingRequest
        {
            Active = true,
            WorldCenter = worldCenter,
            WorldRadius = Math.Max(60f, worldRadius),
            Intensity = Math.Clamp(intensity, 0f, 1.2f),
            RotationSpeed = rotationSpeed,
            NodeCount = Math.Clamp(nodeCount, 4, 24)
        };
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        if (_inkPool.Active)
        {
            _inkPool.Age++;
            if (_inkPool.Age >= _inkPool.MaxAge)
            {
                _inkPool = default;
            }
            else
            {
                float life = _inkPool.Age / (float)_inkPool.MaxAge;
                float spreadT = MathHelper.Clamp(life / 0.18f, 0f, 1f);
                float spread = 1f - MathF.Pow(1f - spreadT, 3.2f);
                _inkPool.CurrentRadiusWorld = _inkPool.MaxRadiusWorld * (0.18f + 0.82f * spread);

                // Вязкое увлечение чернил за игроком
                Vector2 targetDrag = Vector2.Zero;
                Player lp = Main.LocalPlayer;
                if (lp != null && lp.active && !lp.dead)
                {
                    float dist = Vector2.Distance(lp.MountedCenter, _inkPool.WorldPos);
                    float maxInteractDist = _inkPool.CurrentRadiusWorld * 1.15f;
                    if (dist < maxInteractDist)
                    {
                        float proximity = 1f - (dist / Math.Max(1f, maxInteractDist));
                        // Ограничиваем максимальный сдвиг, чтобы при телепорте/рывкаx текстура не рвалась
                        Vector2 clampedVel = Vector2.Clamp(lp.velocity, new Vector2(-14f), new Vector2(14f));
                        targetDrag = (clampedVel / 14f) * 0.42f * proximity;
                    }
                }

                float lerpRate = targetDrag.LengthSquared() > _inkPool.SmoothedPlayerDrag.LengthSquared() ? 0.18f : 0.06f;
                _inkPool.SmoothedPlayerDrag = Vector2.Lerp(_inkPool.SmoothedPlayerDrag, targetDrag, lerpRate);
                
            }
        }

        for (int i = _fractures.Count - 1; i >= 0; i--)
        {
            GlassFracture f = _fractures[i];
            f.Age++;
            if (f.Age >= f.MaxAge) _fractures.RemoveAt(i);
            else _fractures[i] = f;
        }

        for (int i = _stigmas.Count - 1; i >= 0; i--)
        {
            TargetStigmaFlare st = _stigmas[i];
            st.Age++;
            if (st.TargetNpcIndex >= 0 && st.TargetNpcIndex < Main.maxNPCs)
            {
                NPC npc = Main.npc[st.TargetNpcIndex];
                if (npc.active)
                    st.WorldPos = npc.Center + st.LocalOffset;
            }

            if (st.Age >= st.MaxAge) _stigmas.RemoveAt(i);
            else _stigmas[i] = st;
        }

        for (int i = _hurtCrosses.Count - 1; i >= 0; i--)
        {
            HurtSharpCross cr = _hurtCrosses[i];
            cr.Age++;
            if (cr.Age >= cr.MaxAge) _hurtCrosses.RemoveAt(i);
            else _hurtCrosses[i] = cr;
        }

        float targetAsh = _ashReq.Active ? _ashReq.VeilIntensity : 0f;
        _ashAlpha = MathHelper.Lerp(_ashAlpha, targetAsh, targetAsh > _ashAlpha ? 0.10f : 0.06f);
        _ashReq.Active = false;

        float targetRing = _ringReq.Active ? _ringReq.Intensity : 0f;
        _ringAlpha = MathHelper.Lerp(_ringAlpha, targetRing, targetRing > _ringAlpha ? 0.12f : 0.08f);
        if (_ringAlpha > 0.005f)
            _ringAngle += _ringReq.RotationSpeed != 0f ? _ringReq.RotationSpeed : 0.012f;
        _ringReq.Active = false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int healthBarsIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (healthBarsIndex == -1)
            healthBarsIndex = 0;

        layers.Insert(healthBarsIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Artistic Covenant Visuals",
            delegate
            {
                DrawAllEffects(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private static void DrawAllEffects(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        if (_ringAlpha > 0.01f)
            DrawSanctuaryRing(sb);

        if (_inkPool.Active)
            DrawInkBlots(sb);

        if (_fractures.Count > 0)
            DrawGlassFractures(sb);

        if (_ashAlpha > 0.01f)
            DrawAshenVeil(sb);

        if (_stigmas.Count > 0)
            DrawTargetStigmas(sb);

        if (_hurtCrosses.Count > 0)
            DrawHurtSharpCrosses(sb);
            
        if (Main.LocalPlayer.TryGetModPlayer(out PerkPlayer pp) && pp.LastChanceWheel.IsActive)
        {
            Vector2 worldOffset = Main.LocalPlayer.MountedCenter - Main.screenPosition;
            Vector2 uiScreenCenter = Vector2.Transform(worldOffset, Main.GameViewMatrix.ZoomMatrix) / Main.UIScale;

            EffectDrawing.DrawAngelicSkillCheck(
                sb,
                uiScreenCenter,
                pp.LastChanceWheel.Progress,
                pp.LastChanceWheel.NeedleAngle,
                pp.LastChanceWheel.ZoneAngle,
                pp.LastChanceWheel.ZoneArcDegrees,
                pp.LastChanceWheel.NeedleInZone
            );
        }
    }

    private static void DrawTargetStigmas(SpriteBatch sb)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;

        Color crimsonHalo = new(245, 55, 42);
        Color solarAmber = new(255, 195, 55);
        Color blindingWhite = new(255, 252, 225);

        float invUiScale = 1f / Main.UIScale;

        for (int i = 0; i < _stigmas.Count; i++)
        {
            TargetStigmaFlare st = _stigmas[i];
            float life = st.Age / (float)st.MaxAge;

            float flashIn = MathHelper.Clamp(life / 0.08f, 0f, 1f);
            float fadeOut = MathF.Pow(1f - life, 1.15f);
            float alpha = flashIn * fadeOut * st.Intensity;

            Vector2 screenPos = Vector2.Transform(st.WorldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) * invUiScale;
            float baseDiam = (185f + life * 45f) * st.Scale * invUiScale;

            // 1. Компактный центральный ореол строго на цели
            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(crimsonHalo, 0.28f * alpha),
                0f, bloom.Size() * 0.5f, (baseDiam * 0.78f) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(solarAmber, 0.42f * alpha),
                0f, bloom.Size() * 0.5f, (baseDiam * 0.48f) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(blindingWhite, 0.55f * alpha),
                0f, bloom.Size() * 0.5f, (baseDiam * 0.22f) / bloom.Width, SpriteEffects.None, 0f);

            // 2. Резкие крестовые и диагональные лучи вспышки в той же точке screenPos
            float rayLen = baseDiam * (1.85f - life * 0.45f);
            float rayThick = 16f * st.Scale * invUiScale * (1f - life * 0.4f);

            sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(solarAmber, 0.92f * alpha),
                st.Rotation, diamond.Size() * 0.5f, new Vector2(rayLen / diamond.Width, rayThick / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(blindingWhite, 0.96f * alpha),
                st.Rotation, diamond.Size() * 0.5f, new Vector2((rayLen * 0.72f) / diamond.Width, (rayThick * 0.36f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(solarAmber, 0.85f * alpha),
                st.Rotation + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((rayLen * 0.78f) / diamond.Width, (rayThick * 0.85f) / diamond.Height), SpriteEffects.None, 0f);

            sb.Draw(star, screenPos, null, EffectDrawing.Emission(blindingWhite, 0.88f * alpha),
                st.Rotation + MathHelper.PiOver4, star.Size() * 0.5f, new Vector2((rayLen * 0.65f) / star.Width, (rayThick * 0.55f) / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, screenPos, null, EffectDrawing.Emission(blindingWhite, 0.88f * alpha),
                st.Rotation - MathHelper.PiOver4, star.Size() * 0.5f, new Vector2((rayLen * 0.65f) / star.Width, (rayThick * 0.55f) / star.Height), SpriteEffects.None, 0f);
        }
    }
    private static void DrawSanctuaryRing(SpriteBatch sb)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        Vector2 liveWorldCenter = Main.LocalPlayer != null && Main.LocalPlayer.active
            ? Main.LocalPlayer.MountedCenter
            : _ringReq.WorldCenter;

        Vector2 screenCenter = Vector2.Transform(liveWorldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        float zoom = Main.GameViewMatrix.Zoom.X / Main.UIScale;
        float radiusPx = _ringReq.WorldRadius * zoom;
        float diamPx = radiusPx * 2f;

        Color crimson = new(195, 14, 38);  // Глубокий бордово-алый
        Color scarlet = new(255, 42, 68);  // Яркий алый отблеск (вместо жёлтого золота)

        // Внутренняя мягкая подсветка поля
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Emission(crimson, 0.14f * _ringAlpha),
            0f, bloom.Size() * 0.5f, diamPx / bloom.Width, SpriteEffects.None, 0f);

        // Новая демоническая печать + внутренняя терновая гексаграмма
        EffectDrawing.DrawDemonicHexSeal(
            sb: sb,
            screenCenter: screenCenter,
            radiusPx: radiusPx,
            rotation: _ringAngle,
            intensity: _ringAlpha,
            primaryColor: crimson,
            accentColor: scarlet
        );

        // Узловые чёрные ромбовидные звёзды с багровым glow по периметру обода
        int nodes = Math.Max(4, _ringReq.NodeCount);
        float mainLength = radiusPx * 0.36f;
        float crossLength = radiusPx * 0.24f; // Выраженное поперечное крыло вдоль обода
        float thickness = 15.5f;

        for (int i = 0; i < nodes; i++)
        {
            float a = _ringAngle * 1.15f + MathHelper.TwoPi * i / nodes;
            Vector2 dir = a.ToRotationVector2();
            Vector2 starCenter = screenCenter + dir * (radiusPx * 0.96f);

            EffectDrawing.DrawBlackCrimsonStar(
                sb: sb,
                screenCenter: starCenter,
                rotation: a,
                mainLengthPx: mainLength,
                crossLengthPx: crossLength,
                thicknessPx: thickness,
                intensity: _ringAlpha,
                outerGlowColor: crimson,
                rimColor: scarlet
            );
        }
    }
    // private static void DrawSanctuaryRing(SpriteBatch sb)
    // {
    //     Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
    //     Texture2D bloom = EffectDrawing.SoftBloomCircle;
    //     Texture2D diamond = EffectDrawing.SoftSharpDiamond;

    //     Vector2 liveWorldCenter = Main.LocalPlayer != null && Main.LocalPlayer.active
    //         ? Main.LocalPlayer.MountedCenter
    //         : _ringReq.WorldCenter;

    //     Vector2 screenCenter = Vector2.Transform(liveWorldCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
    //     float zoom = Main.GameViewMatrix.Zoom.X / Main.UIScale;
    //     float radiusPx = _ringReq.WorldRadius * zoom;
    //     float diamPx = radiusPx * 2f;

    //     Color darkInk = new(12, 2, 5);
    //     Color crimson = new(225, 22, 46);
    //     Color gold = new(255, 200, 75);

    //     // Внутренняя мягкая подсветка поля
    //     sb.Draw(bloom, screenCenter, null, EffectDrawing.Emission(crimson, 0.14f * _ringAlpha),
    //         0f, bloom.Size() * 0.5f, diamPx / bloom.Width, SpriteEffects.None, 0f);

    //     // Руническое кольцо по периметру радиуса действия
    //     sb.Draw(runeRing, screenCenter, null, EffectDrawing.Surface(darkInk, 0.72f * _ringAlpha),
    //         _ringAngle, runeRing.Size() * 0.5f, (diamPx * 1.03f) / runeRing.Width, SpriteEffects.None, 0f);
    //     sb.Draw(runeRing, screenCenter, null, EffectDrawing.Emission(crimson, 0.68f * _ringAlpha),
    //         _ringAngle, runeRing.Size() * 0.5f, diamPx / runeRing.Width, SpriteEffects.None, 0f);

    //     // Узловые маяки по окружности, чётко читаемые в бою
    //     int nodes = Math.Max(4, _ringReq.NodeCount);
    //     for (int i = 0; i < nodes; i++)
    //     {
    //         float a = _ringAngle * 1.25f + MathHelper.TwoPi * i / nodes;
    //         Vector2 nodePos = screenCenter + a.ToRotationVector2() * radiusPx;
    //         float tangent = a + MathHelper.PiOver2;

    //         sb.Draw(diamond, nodePos, null, EffectDrawing.Emission(crimson, 0.88f * _ringAlpha),
    //             tangent, diamond.Size() * 0.5f, new Vector2(46f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
    //         sb.Draw(diamond, nodePos, null, EffectDrawing.Emission(gold, 0.82f * _ringAlpha),
    //             a, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 3.5f / diamond.Height), SpriteEffects.None, 0f);
    //     }
    // }

    private static void DrawHurtSharpCrosses(SpriteBatch sb)
    {
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        Color darkInk = new(14, 2, 6);
        Color redChannel = new(255, 28, 52);
        Color cyanChannel = new(65, 235, 255);
        Color coreWhite = new(255, 248, 235);

        for (int i = 0; i < _hurtCrosses.Count; i++)
        {
            HurtSharpCross cr = _hurtCrosses[i];
            float life = cr.Age / (float)cr.MaxAge;
            float env = MathF.Sin(MathHelper.Clamp(life / 0.15f, 0f, 1f) * MathHelper.PiOver2) * MathF.Pow(1f - life, 1.35f);

            float invUiScale = 1f / Main.UIScale;
            Vector2 center = Vector2.Transform(cr.WorldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) * invUiScale;
            float hLen = cr.MaxLength * invUiScale * (0.72f + 0.35f * (1f - life));
            float vLen = hLen * 1.25f;
            float thick = cr.Thickness * invUiScale * (1f - life * 0.35f);

            // Хроматическое смещение красного и цианового слоёв креста
            Vector2 aberrShift = new Vector2(cr.AberrationOffset * invUiScale * (1f - life * 0.5f), 0f).RotatedBy(cr.Rotation);

            sb.Draw(bloom, center, null, EffectDrawing.Emission(redChannel, 0.45f * env),
                0f, bloom.Size() * 0.5f, (hLen * 0.85f) / bloom.Width, SpriteEffects.None, 0f);

            // Циановый сдвиг
            DrawCrossPair(sb, diamond, diamondOrigin, center - aberrShift, cr.Rotation, hLen, vLen, thick * 1.05f, EffectDrawing.Emission(cyanChannel, 0.78f * env));
            // Красный сдвиг
            DrawCrossPair(sb, diamond, diamondOrigin, center + aberrShift, cr.Rotation, hLen, vLen, thick * 1.05f, EffectDrawing.Emission(redChannel, 0.85f * env));
            // Тёмная подложка + ослепительное белое ядро
            DrawCrossPair(sb, diamond, diamondOrigin, center, cr.Rotation, hLen * 1.08f, vLen * 1.08f, thick * 1.35f, EffectDrawing.Surface(darkInk, 0.85f * env));
            DrawCrossPair(sb, diamond, diamondOrigin, center, cr.Rotation, hLen * 0.82f, vLen * 0.82f, thick * 0.42f, EffectDrawing.Emission(coreWhite, 0.96f * env));
        }
    }

    private static void DrawCrossPair(
        SpriteBatch sb,
        Texture2D diamond,
        Vector2 origin,
        Vector2 center,
        float rot,
        float hLen,
        float vLen,
        float thick,
        Color color)
    {
        sb.Draw(diamond, center, null, color, rot, origin,
            new Vector2(hLen / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, color, rot + MathHelper.PiOver2, origin,
            new Vector2(vLen / diamond.Width, (thick * 0.92f) / diamond.Height), SpriteEffects.None, 0f);
    }

    // Методы DrawAshenVeil, DrawInkBlots, DrawGlassFractures и Hash01 остаются без изменений из предыдущего шага
    private static void DrawAshenVeil(SpriteBatch sb)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float time = Main.GlobalTimeWrappedHourly * Math.Max(0.2f, _ashReq.SwirlSpeed);
        float halfDiag = new Vector2(Main.screenWidth, Main.screenHeight).Length() * 0.48f;

        Color ashDark = new(10, 6, 8);
        Color emberGlow = new(215, 42, 24);
        Color emberCore = new(255, 165, 70);

        int count = Math.Max(4, _ashReq.RibbonCount);
        float sizeScale = _ashReq.PlumeSizeScale;

        for (int i = 0; i < count; i++)
        {
            float baseAngle = MathHelper.TwoPi * i / count + MathF.Sin(time * 0.7f + i) * 0.18f;
            float angleDiff = MathF.Abs(MathHelper.WrapAngle(baseAngle - _ashReq.AimAngle));
            float corridorMask = MathHelper.SmoothStep(0.12f, 1.0f, MathHelper.Clamp((angleDiff - 0.35f) / 1.35f, 0f, 1f));

            float radialDist = halfDiag * MathHelper.Lerp(0.92f, 0.56f, corridorMask);
            Vector2 plumePos = screenCenter + baseAngle.ToRotationVector2() * radialDist;

            float plumeDiam = (260f + 140f * corridorMask) * sizeScale;
            float alpha = _ashAlpha * (0.28f + 0.68f * corridorMask);

            sb.Draw(bloom, plumePos, null, EffectDrawing.Surface(ashDark, alpha),
                0f, bloomOrigin, plumeDiam / bloom.Width, SpriteEffects.None, 0f);

            float tangent = baseAngle + MathHelper.PiOver2 + MathF.Sin(time * 1.4f + i * 1.7f) * 0.25f;
            float ribbonLen = (110f + 65f * Hash01(i * 4.7f)) * sizeScale;
            float ribbonThick = (5f + 4f * corridorMask) * sizeScale;

            sb.Draw(diamond, plumePos, null, EffectDrawing.Emission(emberGlow, alpha * 0.65f),
                tangent, diamondOrigin, new Vector2(ribbonLen / diamond.Width, ribbonThick / diamond.Height), SpriteEffects.None, 0f);

            if (i % 2 == 0)
            {
                sb.Draw(diamond, plumePos, null, EffectDrawing.Emission(emberCore, alpha * 0.55f),
                    tangent, diamondOrigin, new Vector2((ribbonLen * 0.55f) / diamond.Width, (ribbonThick * 0.35f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }
    private static void DrawInkBlots(SpriteBatch sb)
    {
        if (!_inkPool.Active)
            return;

        WorldInkPool b = _inkPool;
        float life = b.Age / (float)b.MaxAge;
        float spreadT = MathHelper.Clamp(life / 0.18f, 0f, 1f);
        float spread = 1f - MathF.Pow(1f - spreadT, 3.2f);
        float fade = life < 0.72f ? 1f : MathF.Pow(1f - (life - 0.72f) / 0.28f, 1.5f);

        float invUiScale = 1f / Main.UIScale;
        Vector2 screenPos = Vector2.Transform(b.WorldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) * invUiScale;
        float zoom = Main.GameViewMatrix.Zoom.X * invUiScale;
        float radius = b.CurrentRadiusWorld * zoom;

        EffectDrawing.DrawSumiInkBlot(
            sb: sb,
            screenCenter: screenPos,
            radiusPx: radius,
            seed: b.Seed,
            spreadProgress: spread,
            fadeAlpha: fade
        );
    }

    private static void DrawGlassFractures(SpriteBatch sb)
    {
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        Color darkCrack = new(14, 2, 6);
        Color crimsonEdge = new(225, 22, 48);
        Color hotCore = new(255, 215, 220);

        for (int i = 0; i < _fractures.Count; i++)
        {
            GlassFracture f = _fractures[i];
            float life = f.Age / (float)f.MaxAge;
            float fade = life < 0.2f ? 1f : MathF.Pow(1f - (life - 0.2f) / 0.8f, 1.3f);

            sb.Draw(bloom, f.ScreenPos, null, EffectDrawing.Emission(crimsonEdge, 0.35f * fade),
                0f, bloom.Size() * 0.5f, (95f * f.Scale) / bloom.Width, SpriteEffects.None, 0f);

            const int rays = 7;
            for (int r = 0; r < rays; r++)
            {
                float baseAngle = (MathHelper.TwoPi * r / rays) + (Hash01(f.Seed + r * 4.3f) - 0.5f) * 0.45f;
                float totalLen = (65f + Hash01(f.Seed + r * 8.9f) * 85f) * f.Scale;
                Vector2 cur = f.ScreenPos;

                const int segs = 3;
                for (int s = 0; s < segs; s++)
                {
                    float segLen = totalLen / segs;
                    float kink = (Hash01(f.Seed + r * 13.1f + s * 2.9f) - 0.5f) * 0.55f;
                    float segAngle = baseAngle + kink;
                    Vector2 next = cur + segAngle.ToRotationVector2() * segLen;
                    Vector2 mid = (cur + next) * 0.5f;
                    float thick = (3.4f - s * 0.8f) * f.Scale;

                    sb.Draw(diamond, mid, null, EffectDrawing.Surface(darkCrack, 0.90f * fade),
                        segAngle, diamondOrigin, new Vector2((segLen * 1.18f) / diamond.Width, (thick * 1.6f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, mid, null, EffectDrawing.Emission(crimsonEdge, 0.92f * fade),
                        segAngle, diamondOrigin, new Vector2((segLen * 1.12f) / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
                    if (s == 0)
                    {
                        sb.Draw(diamond, mid, null, EffectDrawing.Emission(hotCore, 0.88f * fade),
                            segAngle, diamondOrigin, new Vector2(segLen / diamond.Width, (thick * 0.35f) / diamond.Height), SpriteEffects.None, 0f);
                    }

                    cur = next;
                }
            }
        }
    }

    private static float Hash01(float n)
    {
        float x = MathF.Sin(n * 127.1f) * 43758.5453f;
        return x - MathF.Floor(x);
    }
}
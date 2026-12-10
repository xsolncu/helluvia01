#nullable enable
using System;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Graphics
{
    public sealed class LonginusCinematicSystem : ModSystem, ICinematicScenePass
    {
        private struct CrimsonStar
        {
            public Vector2 NormalizedPos;
            public float Scale;
            public float Phase;
            public float Speed;
            public float Parallax;
        }

        private static readonly CrimsonStar[] Stars = new CrimsonStar[140];
        private static bool _starsInitialized;

        public int Priority => 100;

        public bool IsActive =>
            ScreenPostProcessSystem.DesaturateIntensity > 0.01f ||
            ScreenPostProcessSystem.WorldWarpIntensity > 0.01f ||
            ScreenPostProcessSystem.FocusWarpIntensity > 0.01f ||
            ScreenPostProcessSystem.FisheyeIntensity > 0.005f;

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

        public override void ModifyLightingBrightness(ref float scale)
        {
            float eclipse = ScreenPostProcessSystem.DesaturateIntensity;
            if (eclipse > 0.01f)
                scale *= MathHelper.Lerp(1f, 0.48f, eclipse);
        }

        public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
        {
            float eclipse = ScreenPostProcessSystem.DesaturateIntensity;
            if (eclipse > 0.01f)
            {
                Color graveyardTileTint = new(115, 110, 118);
                tileColor = Color.Lerp(tileColor, graveyardTileTint, eclipse * 0.75f);
                backgroundColor = Color.Lerp(backgroundColor, Color.Black, eclipse);
            }
        }

        public void DrawBackgroundLayer(SpriteBatch sb)
        {
            float eclipse = ScreenPostProcessSystem.DesaturateIntensity;
            if (eclipse <= 0.01f)
                return;

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float blackAlpha = Math.Clamp(eclipse * 1.15f, 0f, 1f);
            sb.Draw(
                pixel,
                new Rectangle(0, 0, Main.screenWidth + 4, Main.screenHeight + 4),
                Color.Black * blackAlpha
            );
        }

        public void DrawColoredOverWorld(
            SpriteBatch sb,
            Matrix targetTransform,
            Matrix screenOffset,
            int canvasWidth,
            int canvasHeight)
        {
            float eclipse = ScreenPostProcessSystem.DesaturateIntensity;
            if (eclipse <= 0.03f)
                return;

            DrawColoredCrimsonStars(sb, screenOffset, eclipse);
            DrawColoredLonginusProjectiles(sb, targetTransform);

            int impactTicks = ScreenPostProcessSystem.ImpactFrameTicks;
            if (impactTicks > 0)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Rectangle fullScreen = new(0, 0, canvasWidth, canvasHeight);
                Color invertTint = impactTicks >= 3 ? Color.White : new Color(255, 75, 95);

                sb.Begin(SpriteSortMode.Immediate, ScreenPostProcessSystem.InvertScreenBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                sb.Draw(pixel, fullScreen, invertTint);
                sb.End();

                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, null, targetTransform);

                Texture2D bloom = EffectDrawing.SoftBloomCircle;
                Vector2 epiScreen = ScreenPostProcessSystem.ImpactEpicenter - Main.screenPosition;
                sb.Draw(
                    bloom, epiScreen, null,
                    EffectDrawing.Surface(new Color(10, 0, 3), 0.96f),
                    0f, bloom.Size() * 0.5f, 340f / bloom.Width,
                    SpriteEffects.None, 0f
                );

                sb.End();
            }
        }

        private static void EnsureStarsInitialized()
        {
            if (_starsInitialized)
                return;

            _starsInitialized = true;
            for (int i = 0; i < Stars.Length; i++)
            {
                Stars[i] = new CrimsonStar
                {
                    NormalizedPos = new Vector2(Hash01(i * 13.7f + 1.1f), Hash01(i * 29.3f + 4.7f)),
                    Scale = 0.45f + Hash01(i * 7.1f + 9.2f) * 1.15f,
                    Phase = Hash01(i * 19.9f + 3.3f) * MathHelper.TwoPi,
                    Speed = 2.5f + Hash01(i * 41.3f + 8.8f) * 5.5f,
                    Parallax = 0.02f + Hash01(i * 53.7f + 2.4f) * 0.06f
                };
            }
        }

        private static void DrawColoredCrimsonStars(SpriteBatch sb, Matrix transform, float eclipseIntensity)
        {
            float starMasterAlpha = MathF.Pow(eclipseIntensity, 1.3f);
            if (starMasterAlpha <= 0.02f)
                return;

            EnsureStarsInitialized();

            Texture2D flare = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float time = Main.GlobalTimeWrappedHourly;
            Vector2 camPos = Main.screenPosition;

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, transform);

            for (int i = 0; i < Stars.Length; i++)
            {
                ref readonly CrimsonStar star = ref Stars[i];

                float sx = ((star.NormalizedPos.X * Main.screenWidth - camPos.X * star.Parallax) % Main.screenWidth + Main.screenWidth) % Main.screenWidth;
                float sy = ((star.NormalizedPos.Y * Main.screenHeight - camPos.Y * star.Parallax) % Main.screenHeight + Main.screenHeight) % Main.screenHeight;

                Vector2 worldPos = Main.screenPosition + new Vector2(sx, sy);
                int tileX = (int)(worldPos.X / 16f);
                int tileY = (int)(worldPos.Y / 16f);
                if (WorldGen.InWorld(tileX, tileY, 5))
                {
                    Tile t = Main.tile[tileX, tileY];
                    if ((t.HasUnactuatedTile && Main.tileSolid[t.TileType]) || t.WallType > 0)
                        continue;
                }

                Vector2 pos = new(sx, sy);
                float twinkle = 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(time * star.Speed + star.Phase));
                float alpha = starMasterAlpha * twinkle;
                float size = 15f * star.Scale * (0.75f + 0.35f * twinkle);

                Color crimsonStar = i % 4 == 0
                    ? new Color(255, 95, 115)
                    : new Color(215, 18, 42);

                sb.Draw(bloom, pos, null, EffectDrawing.Emission(crimsonStar, 0.5f * alpha),
                    0f, bloom.Size() * 0.5f, (size * 1.7f) / bloom.Width, SpriteEffects.None, 0f);

                sb.Draw(flare, pos, null, EffectDrawing.Emission(crimsonStar, 0.95f * alpha),
                    0f, flare.Size() * 0.5f, new Vector2(size / flare.Width, (size * 0.22f) / flare.Height), SpriteEffects.None, 0f);
                sb.Draw(flare, pos, null, EffectDrawing.Emission(crimsonStar, 0.95f * alpha),
                    MathHelper.PiOver2, flare.Size() * 0.5f, new Vector2(size / flare.Width, (size * 0.22f) / flare.Height), SpriteEffects.None, 0f);

                if (star.Scale > 1.05f)
                {
                    sb.Draw(bloom, pos, null, EffectDrawing.Emission(new Color(255, 215, 225), 0.9f * alpha),
                        0f, bloom.Size() * 0.5f, (size * 0.3f) / bloom.Width, SpriteEffects.None, 0f);
                }
            }

            sb.End();
        }

        private static void DrawColoredLonginusProjectiles(SpriteBatch sb, Matrix transform)
        {
            int holdoutType = ModContent.ProjectileType<LonginusSpearHoldout>();
            int thrownType = ModContent.ProjectileType<LonginusThrownSpear>();
            int phantomType = ModContent.ProjectileType<LonginusPhantomSpear>();
            int lightningType = ModContent.ProjectileType<CrimsonDarkLightning>();
            int riftType = ModContent.ProjectileType<LonginusSpatialRift>();
            int explosionType = ModContent.ProjectileType<LonginusCataclysmExplosion>();

            bool anyActive = false;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && (p.type == holdoutType || p.type == thrownType || p.type == phantomType ||
                                 p.type == lightningType || p.type == riftType || p.type == explosionType))
                {
                    anyActive = true;
                    break;
                }
            }

            if (!anyActive)
                return;

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, transform);

            Color fullWhite = Color.White;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active)
                    continue;

                if (p.type == holdoutType || p.type == thrownType || p.type == phantomType ||
                    p.type == lightningType || p.type == riftType || p.type == explosionType)
                {
                    p.ModProjectile?.PreDraw(ref fullWhite);
                }
            }

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            for (int i = 0; i < Main.maxDustToDraw; i++)
            {
                Dust d = Main.dust[i];
                if (!d.active)
                    continue;

                if (d.type == DustID.CrimsonTorch || d.type == DustID.LifeDrain || d.type == DustID.RedTorch)
                {
                    Vector2 pos = d.position - Main.screenPosition;
                    float size = 18f * d.scale;
                    Color c = d.type == DustID.LifeDrain ? new Color(255, 110, 130) : new Color(220, 18, 42);
                    sb.Draw(bloom, pos, null, EffectDrawing.Emission(c, 0.85f),
                        0f, bloom.Size() * 0.5f, size / bloom.Width, SpriteEffects.None, 0f);
                }
            }

            sb.End();
        }

        private static float Hash01(float n)
        {
            float x = MathF.Sin(n * 127.1f) * 43758.5453f;
            return x - MathF.Floor(x);
        }
    }

    public sealed class LonginusEclipseSceneEffect : ModSceneEffect
    {
        public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

        public override bool IsSceneEffectActive(Player player) =>
            ScreenPostProcessSystem.DesaturateIntensity > 0.05f;

        public override void SpecialVisuals(Player player, bool isActive)
        {
            if (!isActive || Main.dedServ)
                return;

            Main.ColorOfTheSkies = Color.Black;
        }
    }
}
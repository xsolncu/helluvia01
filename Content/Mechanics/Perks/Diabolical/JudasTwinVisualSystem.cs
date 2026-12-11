#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class JudasTwinVisualSystem : ModSystem
    {
        
        private const string TwinSpritePath = "helluvia01/Content/Assets/PerkEffects/JudasShadowTwin";

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int barsIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Entity Health Bars"));
            if (barsIndex == -1)
                barsIndex = layers.Count;

            layers.Insert(barsIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Schism of the Judas Twin",
                delegate
                {
                    Player player = Main.LocalPlayer;
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out JudasTwinPlayer jp)
                        && jp.HasPerk)
                    {
                        DrawJudasTwinAndSoulLink(Main.spriteBatch, player, jp);
                    }
                    return true;
                },
                InterfaceScaleType.Game
            ));
        }

        private static void DrawJudasTwinAndSoulLink(SpriteBatch sb, Player player, JudasTwinPlayer jp)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;

            Vector2 playerWorld = player.MountedCenter;
            Vector2 twinWorld = jp.TwinWorldPos;
            Vector2 playerScreen = playerWorld - Main.screenPosition;
            Vector2 twinScreen = twinWorld - Main.screenPosition;

            float veil = jp.VeilProgress;
            float manifest = 1f - veil;
            float time = Main.GlobalTimeWrappedHourly;

            Color voidBlack = new(5, 0, 2);
            Color deepCrimson = new(165, 10, 32);
            Color bloodCrimson = new(245, 24, 58);

            // =================================================================
            // 1. СВОБОДНАЯ НИТЬ ДУШИ + ULTRAHD МОЛНИИ + CROSSFLARE ПО ДУГЕ
            // =================================================================
            Vector2 deltaScreen = twinScreen - playerScreen;
            float dist = deltaScreen.Length();
            if (dist > 8f)
            {
                float linkAlpha = MathHelper.Lerp(0.20f, 1f, manifest);
                float sagAmount = Math.Clamp(dist * 0.28f, 18f, 44f);

                // 1а. Провисающая живая нить тьмы
                EffectDrawing.DrawVoidSlackTether(
                    sb: sb,
                    startScreen: playerScreen,
                    endScreen: twinScreen,
                    time: time,
                    opacity: linkAlpha,
                    darkColor: voidBlack,
                    crimsonColor: deepCrimson,
                    sagPx: sagAmount
                );

                // 1б. Высокочёткие (UltraHD) фрактальные молнии
                if (manifest > 0.12f)
                {
                    EffectDrawing.DrawUltraHDLightningCluster(
                        sb: sb,
                        startScreenPos: playerScreen,
                        endScreenPos: twinScreen,
                        time: time,
                        opacity: manifest,
                        darkColor: voidBlack,
                        crimsonColor: bloodCrimson,
                        coreColor: Color.White,
                        sagPx: sagAmount
                    );
                }

                // 1в. CrossFlare бежит туда-сюда строго вдоль провисающей кривой нити
                float pingPong = 0.5f - 0.5f * MathF.Cos(time * 4.2f);
                Vector2 soulFlarePos = EffectDrawing.EvaluateVoidTetherPoint(
                    playerScreen, twinScreen, pingPong, time, sagAmount
                );

                // Вычисляем касательную к дуге, чтобы крест поворачивался по изгибу нити
                float tNext = Math.Min(1f, pingPong + 0.03f);
                float tPrev = Math.Max(0f, pingPong - 0.03f);
                Vector2 tangent = EffectDrawing.EvaluateVoidTetherPoint(playerScreen, twinScreen, tNext, time, sagAmount)
                    - EffectDrawing.EvaluateVoidTetherPoint(playerScreen, twinScreen, tPrev, time, sagAmount);
                float tangentAngle = tangent.LengthSquared() > 0.001f ? tangent.ToRotation() : deltaScreen.ToRotation();

                float poleBoost = 1f + 0.35f * MathF.Pow(MathF.Cos(time * 4.2f), 2f);
                float flareScale = MathHelper.Lerp(0.45f, 1f, manifest) * poleBoost;

                sb.Draw(
                    bloom, soulFlarePos, null,
                    EffectDrawing.Surface(voidBlack, 0.75f * linkAlpha),
                    0f, bloom.Size() * 0.5f, (36f * flareScale) / bloom.Width,
                    SpriteEffects.None, 0f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: soulFlarePos,
                    forwardRotation: tangentAngle,
                    progress: 0.18f + 0.06f * MathF.Sin(time * 18f),
                    maxLengthPx: 54f * flareScale,
                    maxThicknessPx: 11f * flareScale,
                    darkColor: voidBlack,
                    glowColor: bloodCrimson,
                    coreColor: Color.White,
                    opacity: 0.95f * linkAlpha,
                    crossRatio: 0.68f
                );
            }

            // =================================================================
            // 2. МЕТКА НА ОРБИТЕ, КОГДА ТЕНЬ СПРЯТАНА ПО ХОТКЕЮ
            // =================================================================
            if (manifest <= 0.04f)
            {
                float remainRatio = jp.VeilRemainingRatio;
                float remainScale = MathHelper.Lerp(0.35f, 1f, remainRatio);
                // В последнюю секунду (remainRatio < 0.25) кольцо начинает тревожно пульсировать
                float warningPulse = remainRatio < 0.25f
                    ? 0.75f + 0.35f * MathF.Sin(time * 28f)
                    : 0.85f + 0.15f * MathF.Sin(time * 10f);

                float shadowPulse = warningPulse * remainScale;
                Color astralRingColor = remainRatio < 0.25f
                    ? Color.Lerp(deepCrimson, bloodCrimson, 0.5f + 0.5f * MathF.Sin(time * 28f))
                    : deepCrimson;

                sb.Draw(
                    bloom, twinScreen, null,
                    EffectDrawing.Surface(voidBlack, 0.72f),
                    0f, bloom.Size() * 0.5f, (54f * shadowPulse) / bloom.Width,
                    SpriteEffects.None, 0f
                );
                sb.Draw(
                    ring, twinScreen, null,
                    EffectDrawing.Emission(astralRingColor, 0.58f),
                    0f, ring.Size() * 0.5f, (48f * shadowPulse) / ring.Width,
                    SpriteEffects.None, 0f
                );
                return;
            }

            // =================================================================
            // 3. САМ ТЕНЕВОЙ ДЕМОН-ДВОЙНИК (PNG + ШЕЙДЕР + ИЗЛУЧЕНИЕ ТЬМЫ)
            // =================================================================
            float hoverY = MathF.Sin(time * 4.5f) * 5f;
            float tiltRot = MathHelper.Clamp(jp.TwinVelocity.X * 0.018f, -0.22f, 0.22f);
            SpriteEffects flip = Main.MouseWorld.X < twinWorld.X ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            float cdRatio = jp.VeilCooldownRatio; // 1 = только вышел из тени, 0 = готово
            Color ringTint = Color.Lerp(deepCrimson, new Color(75, 65, 72), cdRatio);
            float ringAlpha = MathHelper.Lerp(0.42f, 0.16f, cdRatio) * manifest;

            // Тёмное кольцо-индикатор опасного хитбокса на орбите
            float ringPulse = 0.95f + 0.05f * MathF.Sin(time * 10f);
            sb.Draw(
                ring, twinScreen, null,
                EffectDrawing.Surface(voidBlack, 0.58f * manifest),
                0f, ring.Size() * 0.5f, (56f * ringPulse) / ring.Width,
                SpriteEffects.None, 0f
            );
            sb.Draw(
                ring, twinScreen, null,
                EffectDrawing.Emission(ringTint, ringAlpha),
                0f, ring.Size() * 0.5f, (52f * ringPulse) / ring.Width,
                SpriteEffects.None, 0f
            );

            if (ModContent.HasAsset(TwinSpritePath))
            {
                Texture2D twinTex = ModContent.Request<Texture2D>(TwinSpritePath, AssetRequestMode.ImmediateLoad).Value;
                float targetHeightPx = 104f * SchismOfTheJudasTwinPerk.TwinVisualScale; // ~64 px в игре
                float spriteScale = targetHeightPx / twinTex.Height;

                EffectDrawing.DrawAbyssalShadowAvatar(
                    sb: sb,
                    avatarTex: twinTex,
                    screenCenter: twinScreen + new Vector2(0f, hoverY),
                    scale: spriteScale,
                    rotation: tiltRot,
                    veilProgress: veil,
                    opacity: 0.96f,
                    darkColor: voidBlack,
                    rimColor: bloodCrimson,
                    hitFlash: 0f,
                    effects: flip
                );
                Vector2 spriteCenterScreen = twinScreen + new Vector2(0f, hoverY);

                // Парящие вокруг тени небольшие адские глифы
                EffectDrawing.DrawOrbitingHellGlyphs(
                    sb: sb,
                    centerScreen: spriteCenterScreen,
                    radiusPx: 42f,
                    time: time,
                    opacity: 0.85f * manifest,
                    darkColor: voidBlack,
                    crimsonColor: bloodCrimson
                );

                // Сатанинские круги призыва в точках запуска снарядов тени
                var seals = jp.ActiveLaunchSeals;
                for (int i = 0; i < seals.Count; i++)
                {
                    var seal = seals[i];
                    float life = seal.AgeTicks / (float)seal.MaxTicks;
                    float easeOut = 1f - MathF.Pow(1f - life, 3f);
                    float fade = MathF.Sin(Math.Clamp(life, 0f, 1f) * MathHelper.Pi);
                    float flash = MathHelper.Clamp(1f - seal.AgeTicks / 6f, 0f, 1f);

                    EffectDrawing.DrawOccultPentagramSeal(
                    sb: sb,
                    screenCenter: seal.WorldPos - Main.screenPosition,
                    radiusPx: MathHelper.Lerp(14f, 34f, easeOut),
                    aimRotation: seal.AimRotation,
                    spinRotation: time * 3.5f * seal.SpinDirection + i,
                    opacity: fade * 0.95f,
                    darkColor: voidBlack,
                    crimsonColor: bloodCrimson,
                    coreColor: Color.White,
                    flashProgress: flash,
                    profile: OccultSealProfile.JudasShot
                );
                }
                Vector2 spriteCenterWorld = twinWorld + new Vector2(0f, hoverY);

                var slashes = jp.ActiveMeleeSlashes;
                for (int i = 0; i < slashes.Count; i++)
                {
                    var slash = slashes[i];
                    float progress = slash.AgeTicks / (float)slash.MaxTicks;

                    Texture2D? weaponTex = null;
                    if (slash.ItemType > 0 && slash.ItemType < Terraria.GameContent.TextureAssets.Item.Length)
                    {
                        Main.instance.LoadItem(slash.ItemType);
                        weaponTex = Terraria.GameContent.TextureAssets.Item[slash.ItemType].Value;
                    }

                    EffectDrawing.DrawShadowMeleeSlash(
                        sb: sb,
                        weaponTex: weaponTex,
                        itemType: slash.ItemType,
                        stroke: slash.Stroke,
                        handedness: slash.Handedness,
                        twinWorldPos: spriteCenterWorld,
                        aimRotation: slash.AimRotation,
                        swingProgress: progress,
                        swingDirection: slash.SwingDirection,
                        reachPx: slash.ReachPx,
                        darkColor: voidBlack,
                        crimsonColor: bloodCrimson
                    );
                }
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile proj = Main.projectile[i];
                    if (!proj.active || proj.owner != player.whoAmI)
                        continue;

                    if (!proj.TryGetGlobalProjectile(out JudasTwinGlobalProjectile? twinProj)
                        || !twinProj.IsJudasTwinProjectile
                        || !JudasTwinGlobalProjectile.IsTetheredWeapon(proj))
                    {
                        continue;
                    }

                    Vector2 projScreen = proj.Center - Main.screenPosition;
                    float tetherDist = Vector2.Distance(spriteCenterScreen, projScreen);
                    if (tetherDist > 6f)
                    {
                        float sag = proj.aiStyle == Terraria.ID.ProjAIStyleID.Flail
                            ? Math.Clamp(tetherDist * 0.14f, 4f, 18f)
                            : 3f;

                        EffectDrawing.DrawVoidSlackTether(
                            sb: sb,
                            startScreen: spriteCenterScreen,
                            endScreen: projScreen,
                            time: time,
                            opacity: 0.90f * manifest,
                            darkColor: voidBlack,
                            crimsonColor: bloodCrimson,
                            sagPx: sag
                        );
                    }
                }
            }
            else
            {
                // Резервный силуэт до добавления PNG
                EffectDrawing.DrawBlackCrimsonStar(
                    sb: sb,
                    screenCenter: twinScreen + new Vector2(0f, hoverY),
                    rotation: -time * 2.4f,
                    mainLengthPx: 54f * manifest,
                    crossLengthPx: 36f * manifest,
                    thicknessPx: 14f * manifest,
                    intensity: 0.98f * manifest,
                    outerGlowColor: deepCrimson,
                    rimColor: bloodCrimson
                );
            }
        }
    }
}
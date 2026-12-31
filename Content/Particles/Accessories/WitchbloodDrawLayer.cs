#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

/// <summary>
/// Деликатный слой отрисовки Witchblood на игроке (только DrawDataCache, без смены SpriteBatch):
/// - 5 миниатюрных алхимических искр-капель в точных цветах выроленных на поясе флаконов;
/// - При резонансе 3×–5× одинаковых флаконов подключается полый контурный ореол доминирующего эликсира.
/// </summary>
public sealed class WitchbloodDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.LastVanillaLayer);

    public override bool GetDefaultVisibility(PlayerDrawSet info) =>
        !Main.dedServ
        && !info.headOnlyRender
        && info.shadow == 0f
        && !info.drawPlayer.dead
        && !info.drawPlayer.invis
        && info.drawPlayer.GetModPlayer<WitchbloodPlayer>().HasVisibleBelt;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        var wp = p.GetModPlayer<WitchbloodPlayer>();
        if (!wp.HasVisibleBelt)
            return;

        WitchbloodRoll roll = wp.VisibleRoll;
        float t = Main.GlobalTimeWrappedHourly;

        Vector2 bodyCenter = p.MountedCenter + info.Position - p.position - Main.screenPosition;
        Vector2 waistCenter = bodyCenter + new Vector2(0f, 5f * p.gravDir);

        // 1. Полый контурный резонанс при 3×, 4× или 5× дубликатах (не перекрывает спрайт игрока)
        WitchbloodVialKind dominant = roll.GetDominantVial(out int maxCount);
        if (maxCount >= 3)
        {
            WitchbloodVialSpec domSpec = WitchbloodCatalog.Get(dominant);
            var pal = new EffectDrawing.AccessoryPalette(
                ObsidianShadow: new Color(10, 4, 14),
                PrimaryColor: domSpec.GlowColor,
                CoreSpark: Color.Lerp(domSpec.GlowColor, Color.White, 0.72f));

            float auraOpacity = maxCount switch
            {
                >= 5 => 0.56f,
                4 => 0.40f,
                _ => 0.26f
            };

            EffectDrawing.AppendAccessoryHollowAura(
                ref info,
                bodyCenter,
                radiusX: 22f,
                radiusY: 30f,
                palette: pal,
                opacity: auraOpacity,
                pulseSpeed: 3.0f + maxCount * 0.45f);
        }

        // 2. Пять компактных орбитальных капель-огоньков в цветах 5 флаконов пояса
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 bOrig = bloom.Size() * 0.5f;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Color shadowInk = new(10, 4, 14);

        const float orbitRx = 20f;
        const float orbitRy = 6.5f;

        for (int i = 0; i < WitchbloodRoll.SlotCount; i++)
        {
            WitchbloodVialKind kind = roll.GetSlot(i);
            Color vialCol = WitchbloodCatalog.Get(kind).GlowColor;
            Color coreCol = Color.Lerp(vialCol, Color.White, 0.75f);

            float phase = t * 1.85f + i * (MathHelper.TwoPi / WitchbloodRoll.SlotCount);
            float cos = MathF.Cos(phase);
            float sin = MathF.Sin(phase);

            // Лёгкая 2.5D перспектива по глубине орбиты (передние ярче, задние приглушены)
            float depth01 = 0.5f + 0.5f * sin;
            float bob = MathF.Sin(t * 3.6f + i * 1.3f) * 1.8f;
            Vector2 pos = waistCenter + new Vector2(cos * orbitRx, (sin * orbitRy + bob) * p.gravDir);

            float alpha = MathHelper.Lerp(0.32f, 0.88f, depth01);
            float sz = MathHelper.Lerp(0.75f, 1.12f, depth01);

            // Обсидиановая подложка -> цвет флакона -> горячий сердечник
            info.DrawDataCache.Add(new DrawData(
                bloom, pos, null, EffectDrawing.Surface(shadowInk, 0.55f * alpha),
                0f, bOrig, (11f * sz) / bloom.Width, SpriteEffects.None, 0));

            info.DrawDataCache.Add(new DrawData(
                bloom, pos, null, EffectDrawing.Emission(vialCol, 0.42f * alpha),
                0f, bOrig, (14f * sz) / bloom.Width, SpriteEffects.None, 0));

            info.DrawDataCache.Add(new DrawData(
                diamond, pos, null, EffectDrawing.Emission(vialCol, 0.90f * alpha),
                MathHelper.PiOver2, dOrig, new Vector2((6.5f * sz) / diamond.Width, (3.2f * sz) / diamond.Height), SpriteEffects.None, 0));

            info.DrawDataCache.Add(new DrawData(
                diamond, pos, null, EffectDrawing.Emission(coreCol, 0.96f * alpha),
                MathHelper.PiOver2, dOrig, new Vector2((3.8f * sz) / diamond.Width, (1.6f * sz) / diamond.Height), SpriteEffects.None, 0));
        }
    }
}

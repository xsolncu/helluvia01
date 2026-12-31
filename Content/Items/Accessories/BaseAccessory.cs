#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

/// <summary>
/// Базовый контракт обычных аксессуаров (намеренно не связан с IChallengeAccessory).
/// Все спрайты и _Glow-маски по умолчанию загружаются из Content/Assets/Items/Accessories/.
/// </summary>
public abstract class BaseAccessory : ModItem, ICustomTooltipItem
{
    public const string CentralAssetsPrefix = "helluvia01/Content/Assets/Items/Accessories/";

    private static readonly Dictionary<string, Asset<Texture2D>?> GlowTextureCache = new(StringComparer.Ordinal);

    public abstract AccessoryProfile Profile { get; }
    public new abstract TooltipProfile? Tooltip { get; }

    /// <summary>Если true — спрайт, Equip-листы и _Glow-маска загружаются из Content/Assets/Items/Accessories/.</summary>
    protected virtual bool UseCentralAssetsFolder => true;

    /// <summary>Опциональная подпапка внутри Content/Assets/Items/Accessories/ (например, "Wardrobe/").</summary>
    protected virtual string CentralAssetsSubfolder => string.Empty;

    public override string Texture => UseCentralAssetsFolder
        ? CentralAssetsPrefix + CentralAssetsSubfolder + Name
        : base.Texture;

    public virtual string GlowTexturePath => Texture + "_Glow";

    protected virtual Color GlowColor => Color.White;
    protected virtual float GlowPulseSpeed => 3.2f;
    protected virtual float GlowMinBrightness => 0.86f;

    /// <summary>Опциональный мягкий ореол в слоте инвентаря через EffectDrawing.SoftBloomCircle.</summary>
    protected virtual Color? InventoryBloomColor => null;
    protected virtual float InventoryBloomIntensity => 0.14f;
    protected virtual float InventoryBloomSizePx => 36f;

    public override void Unload() => GlowTextureCache.Clear();

    public override void SetDefaults() => Item.accessory = true;

    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<AccessoryPlayer>().Equip(Profile, !hideVisual);

    public override void UpdateVanity(Player player) =>
        player.GetModPlayer<AccessoryPlayer>().Show(Profile);

    protected Texture2D? GetGlowTexture()
    {
        if (Main.dedServ)
            return null;

        string path = GlowTexturePath;
        if (!GlowTextureCache.TryGetValue(path, out Asset<Texture2D>? cached))
        {
            cached = ModContent.HasAsset(path)
                ? ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad)
                : null;
            GlowTextureCache[path] = cached;
        }

        return cached is { IsLoaded: true, Value.IsDisposed: false } ? cached.Value : null;
    }

    protected float ComputeGlowPulse()
    {
        float minB = Math.Clamp(GlowMinBrightness, 0f, 1f);
        if (GlowPulseSpeed <= 0f || minB >= 0.999f)
            return 1f;

        float wave = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * GlowPulseSpeed);
        return MathHelper.Lerp(minB, 1f, wave);
    }

    public override void PostDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        if (InventoryBloomColor is { } bloomCol)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float bloomPulse = ComputeGlowPulse();
            spriteBatch.Draw(
                bloom,
                position,
                null,
                EffectDrawing.Emission(bloomCol, InventoryBloomIntensity * bloomPulse),
                0f,
                bloom.Size() * 0.5f,
                InventoryBloomSizePx * scale / bloom.Width,
                SpriteEffects.None,
                0f);
        }

        Texture2D? glowTex = GetGlowTexture();
        if (glowTex == null)
            return;

        float pulse = ComputeGlowPulse();
        spriteBatch.Draw(
            glowTex,
            position,
            frame,
            GlowColor * pulse,
            0f,
            origin,
            scale,
            SpriteEffects.None,
            0f);
    }

    public override void PostDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        float rotation,
        float scale,
        int whoAmI)
    {
        Texture2D? glowTex = GetGlowTexture();
        if (glowTex == null)
            return;

        Rectangle frame = Main.itemAnimations[Type]?.GetFrame(glowTex) ?? glowTex.Frame();
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 drawPos = Item.Bottom - Main.screenPosition - new Vector2(0f, origin.Y);
        float pulse = ComputeGlowPulse();

        spriteBatch.Draw(
            glowTex,
            drawPos,
            frame,
            GlowColor * pulse,
            rotation,
            origin,
            scale,
            SpriteEffects.None,
            0f);
    }
}

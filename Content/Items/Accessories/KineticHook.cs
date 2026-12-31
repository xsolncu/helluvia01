#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

public sealed class KineticHook : BaseAccessory
{
    // Удали это переопределение, когда добавишь Content/Assets/Items/Accessories/KineticHook.png (BaseAccessory подхватит его автоматически).
    public override string Texture => "Terraria/Images/Item_" + ItemID.DualHook;

    public override AccessoryProfile Profile => KogHookProfile.Default;

    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(72, 198, 255),
        DarkColor: new Color(10, 18, 34),
        HighlightColor: new Color(240, 252, 255),
        AuraColor: new Color(36, 132, 224),
        OutlineColor: new Color(8, 12, 22),
        WaveSpeed: 2.6f,
        BobAmplitude: 0.35f,
        EmberCount: 5,
        DividerWidth: 375f,
        ShowRuneWatermark: false,
        ShowCornerFlares: true);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32;
        Item.height = 32;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 10);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        var cfg = KogHookProfile.Default.Physics;
        tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip", StringComparison.Ordinal));

        string keyHint = KogHookKeybinds.GetBoundKeyText();

        tooltips.Add(new TooltipLine(Mod, "KogHookAbility", ""));
        tooltips.Add(new TooltipLine(Mod, "KogHookInput",
            $"Hold [c/FFE299:{keyHint}] to fire and pull toward solid surfaces; release to detach instantly with zero cooldown."));
        tooltips.Add(new TooltipLine(Mod, "KogHookMomentum",
            "Preserves airborne overspeed and bends your trajectory around corners without clamping momentum."));
        tooltips.Add(new TooltipLine(Mod, "KogHookControl",
            "Steer with [c/FFE299:A / D] mid-hook to carve wide arcs or accelerate at peak pull."));
        tooltips.Add(new TooltipLine(Mod, "KogHookSpecs",
            cfg.EndlessHook
                ? $"Reach: {cfg.HookLengthPx / 16f:0.0} tiles  |  Hold: Endless"
                : $"Reach: {cfg.HookLengthPx / 16f:0.0} tiles  |  Max hold: {cfg.HookDurationTicks / 60f:0.00}s")
        {
            OverrideColor = new Color(168, 214, 236)
        });
        tooltips.Add(new TooltipLine(Mod, "KogHookLore",
            "«Never stop swinging—the moment you touch the ground, gravity remembers your name.»")
        {
            OverrideColor = new Color(142, 168, 194)
        });
    }

    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var vis = KogHookProfile.Default.Visual;
        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f);
        var bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(
            bloom, position, null,
            EffectDrawing.Emission(vis.ChainColor, vis.BloomIntensity * pulse),
            0f, bloom.Size() * 0.5f,
            36f * scale / bloom.Width,
            SpriteEffects.None, 0);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.DualHook, 1)
            .AddIngredient(ItemID.SoulofFlight, 12)
            .AddIngredient(ItemID.Cog, 20)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
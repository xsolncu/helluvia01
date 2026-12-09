#nullable enable
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class CustomTooltipGlobalItem : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation)
        => entity.ModItem is ICustomTooltipItem;

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (item.ModItem is ICustomTooltipItem { Tooltip: { } cfg })
            CustomTooltipRenderer.BuildTooltips(Mod, tooltips, cfg);
    }

    public override bool PreDrawTooltip(Item item, ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        if (item.ModItem is ICustomTooltipItem { Tooltip: { } cfg })
            return CustomTooltipRenderer.PreDrawTooltip(Mod, item, lines, cfg, ref x, ref y);

        return true;
    }
}

public sealed class CustomTooltipFrameSystem : ModSystem
{
    public override void PostDrawInterface(SpriteBatch spriteBatch)
        => CustomTooltipRenderer.ResetFrameFlag();
}
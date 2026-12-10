#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class DiabolicalChaosGlobalItem : GlobalItem
{
    public override void ModifyItemScale(Item item, Player player, ref float scale)
    {
        if (player.TryGetModPlayer(out PerkPlayer pp) && pp.ActiveDiabolicalProfile is { } cfg)
            scale *= cfg.PlayerWeaponScaleMultiplier;
    }
}
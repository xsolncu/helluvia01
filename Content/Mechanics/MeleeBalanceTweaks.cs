#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Балансировочный слой для Gelatinous Twinfangs: снижает урон оружия (и ЛКМ, и ПКМ) на 25%.
/// </summary>
public sealed class GelatinousTwinfangsBalanceItem : GlobalItem
{
    private static int _twinfangsType = -1;

    public override void SetStaticDefaults()
    {
        if (Mod.TryFind<ModItem>("GelatinousTwinfangs", out ModItem? item))
            _twinfangsType = item.Type;
    }

    public override void Unload() => _twinfangsType = -1;

    public override void SetDefaults(Item entity)
    {
        if (_twinfangsType <= 0 && Mod != null && Mod.TryFind<ModItem>("GelatinousTwinfangs", out ModItem? item))
            _twinfangsType = item.Type;

        if (_twinfangsType > 0 && entity.type == _twinfangsType && entity.damage > 1)
            entity.damage = Math.Max(1, (int)MathF.Round(entity.damage * 0.75f));
    }
}

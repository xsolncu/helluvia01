#nullable enable
using Terraria.ID;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories.Wardrobe;

/// <summary>Uses the project's BaseAccessory/AccessoryPlayer registry, plus native equip slots.</summary>
public abstract class BaseWardrobeAccessory<TProfile> : BaseAccessory, IHasEquipmentMaterial
    where TProfile : WardrobeAccessoryProfile
{
    protected override string CentralAssetsSubfolder => "Wardrobe/";
    public abstract TProfile WardrobeProfile { get; }
    public sealed override AccessoryProfile Profile => WardrobeProfile;
    public sealed override TooltipProfile? Tooltip => WardrobeProfile.Tooltip;
    EquipmentMaterialProfile? IHasEquipmentMaterial.Material => WardrobeProfile.Material;
    string IHasEquipmentMaterial.EquipTextureSuffix => WardrobeProfile.EquipTextureSuffix;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = WardrobeProfile.ItemSize.X;
        Item.height = WardrobeProfile.ItemSize.Y;
        Item.rare = WardrobeProfile.Rarity;
        Item.value = WardrobeProfile.Value;
        Item.vanity = WardrobeProfile.Vanity;
    }
    public override void AddRecipes()
    {
        if (WardrobeProfile.Silk > 0) CreateRecipe().AddIngredient(ItemID.Silk, WardrobeProfile.Silk).AddTile(TileID.Loom).Register();
    }
}

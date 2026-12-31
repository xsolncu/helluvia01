#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

/// <summary>
/// Blightglass Phial — Pre-Boss сундучный аксессуар, увеличивающий урон TOXYN на +10%.
/// Спрайт и _Glow-маска автоматически загружаются из Content/Assets/Items/Accessories/.
/// </summary>
public sealed class BlightglassPhial : BaseAccessory
{
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomCore = new(235, 255, 194);

    public override AccessoryProfile Profile => BlightglassPhialProfile.Default;

    protected override Color? InventoryBloomColor => AcidLime;
    protected override float InventoryBloomIntensity => 0.14f;
    protected override float InventoryBloomSizePx => 36f;
    protected override float GlowPulseSpeed => 3.8f;
    protected override float GlowMinBrightness => 0.82f;

    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: AcidLime,
        DarkColor: new Color(16, 26, 12),
        HighlightColor: VenomCore,
        AuraColor: new Color(76, 196, 36),
        OutlineColor: new Color(8, 14, 6),
        WaveSpeed: 2.6f,
        BobAmplitude: 0.30f,
        EmberCount: 4,
        ShowDivider: true,
        DividerWidth: 360f,
        ShowRuneWatermark: false,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Pre-Boss • Accessory", AcidLime),
            TooltipEntry.Bullet("[c/94F82A:+10%] [c/C8FF70:TOXYN] damage."),
            TooltipEntry.Bullet("Stacks additively with other [c/C8FF70:TOXYN] relics."),
            TooltipEntry.Quote("«A single drop of distilled bog-bile turns a shallow scratch into rot.»")
        });

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 34;
        Item.height = 36;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(gold: 1, silver: 25);
    }
}

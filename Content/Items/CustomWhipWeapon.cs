#nullable enable
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Items;

public abstract class CustomWhipWeapon : CustomWeapon<WhipWeaponProfile>
{
    protected abstract int WhipProjectileType { get; }
    protected override DamageClass DefaultDamageType => DamageClass.SummonMeleeSpeed;

    public override void SetDefaults()
    {
        base.SetDefaults();

        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = WhipProjectileType;
        Item.shootSpeed = Profile?.ShootSpeed ?? 16f;
    }

    public override bool MeleePrefix() => true;
}
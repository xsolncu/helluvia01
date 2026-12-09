#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items;

public abstract class CustomMeleeWeapon : ModItem, ICustomTooltipItem
{
    public abstract MeleeWeaponProfile Profile { get; }
    protected virtual int SwingType => ModContent.ProjectileType<BladeSwing>();
    public override string Texture => Profile.Texture ?? base.Texture;

    TooltipProfile? ICustomTooltipItem.Tooltip => Profile?.Tooltip;


    public override void SetStaticDefaults() =>
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = Profile.Alternate != null;

    public override void SetDefaults()
    {
        Item.DamageType = DamageClass.Melee;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = SwingType;
        Point size = Profile.ItemSize ?? new Point(40, 40);
        Item.width = size.X;
        Item.height = size.Y;
        Item.rare = Profile.Rarity ?? ItemRarityID.White;
        Item.value = Profile.Value ?? 0;
        Item.damage = Profile.Damage ?? 1;
        Item.crit = Profile.Crit ?? 0;
        Item.knockBack = Profile.Knockback ?? 0f;
        Item.useTime = Item.useAnimation = System.Math.Max(1, Profile.UseTicks ?? 24);
        Item.autoReuse = Profile.AutoReuse ?? false;
        Item.shootSpeed = 1f;
    }

    public override bool AltFunctionUse(Player player) => Profile.Alternate != null;
    public override bool MeleePrefix() => true;
    public override bool CanUseItem(Player player) =>
        player.ownedProjectileCounts[Item.shoot] == 0 && player.GetModPlayer<MeleeComboPlayer>().Ready;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            int ticks = System.Math.Max(1, player.itemAnimationMax);
            int stroke = player.GetModPlayer<MeleeComboPlayer>().Begin(player.altFunctionUse == 2, ticks, Profile);
            Vector2 aim = velocity.SafeNormalize(new Vector2(player.direction, 0f));
            Projectile.NewProjectile(source, player.MountedCenter, aim * player.GetAdjustedItemScale(Item), type, damage, knockback,
                player.whoAmI, stroke, ticks, Type);
        }
        return false;
    }
}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Items;

public abstract class CustomMeleeWeapon : CustomWeapon<MeleeWeaponProfile>
{
    protected virtual int SwingType => ModContent.ProjectileType<BladeSwing>();
    protected override DamageClass DefaultDamageType => DamageClass.Melee;

    public override void SetStaticDefaults() =>
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = Profile.Alternate != null;

    public override void SetDefaults()
    {
        base.SetDefaults();

        // MeleeSwingProjectile сам умножает на Profile.Scale — Item.scale должен оставаться 1f
        Item.scale = 1f;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = SwingType;
        Item.shootSpeed = 1f;

        if (Profile.UseSound == null && Profile.SwingSound is { } swingSound)
            Item.UseSound = swingSound;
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
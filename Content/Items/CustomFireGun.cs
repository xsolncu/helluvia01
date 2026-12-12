#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Items
{
    public abstract class CustomFireGun : CustomWeapon<WeaponFireProfile>, ICustomFireWeapon
    {
        public abstract WeaponFireProfile FireProfile { get; }
        public override WeaponFireProfile Profile => FireProfile;
        public virtual DeadeyeProfile? Deadeye => null;

        protected override DamageClass DefaultDamageType => DamageClass.Ranged;

        public override void SetDefaults()
        {
            base.SetDefaults();

            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.shootSpeed = 12f;

            if (FireProfile != null)
            {
                Item.scale = FireProfile.Scale;
                Item.autoReuse = FireProfile.AutoReuse;
                Item.useAmmo = FireProfile.AmmoType;
                if (FireProfile.ProjectileType > 0)
                    Item.shoot = FireProfile.ProjectileType;
            }
        }
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();

            if (FireProfile != null)
            {
                Item.scale = FireProfile.Scale;
                Item.autoReuse = FireProfile.AutoReuse;
                Item.useAmmo = FireProfile.AmmoType;
                if (FireProfile.ProjectileType > 0)
                    Item.shoot = FireProfile.ProjectileType;
            }
        }

        public override Vector2? HoldoutOffset()
        {
            if (FireProfile?.GripOffset is not Vector2 grip)
                return Vector2.Zero;

            float halfHeight = TextureAssets.Item[Type].IsLoaded
                ? TextureAssets.Item[Type].Value.Height * 0.5f
                : Item.height * 0.5f;

            return new Vector2(
                -grip.X * FireProfile.Scale,
                (halfHeight - grip.Y) * FireProfile.Scale
            );
        }

        public override bool AltFunctionUse(Player player) => Deadeye != null;

        public override bool CanUseItem(Player player)
        {
            if (Deadeye != null && player.GetModPlayer<DeadeyePlayer>().IsBusy)
                return false;

            if (player.altFunctionUse == 2)
                return false;

            if (!FireProfile.AutoReuse && player.whoAmI == Main.myPlayer && !PlayerInput.Triggers.JustPressed.MouseLeft)
                return false;

            if (!FireProfile.CooldownTicks.HasValue)
                return true;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return player.whoAmI != Main.myPlayer || !player.GetModPlayer<ShotPlayer>().Waiting;

            return ShotSession.Remaining(player) == 0;
        }

        public override bool CanConsumeAmmo(Item ammo, Player player) =>
            Main.rand.Next(100) >= FireProfile.AmmoSaveChance;

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
            Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.whoAmI != Main.myPlayer || !ShotSession.TryNormalize(velocity, out Vector2 direction))
                return false;

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                ShotSession.TryFire(player, direction, damage, knockback);
            }
            else
            {
                ShotPlayer state = player.GetModPlayer<ShotPlayer>();
                if (FireProfile.CooldownTicks.HasValue && state.Waiting)
                    return false;

                if (FireProfile.CooldownTicks.HasValue)
                    state.Waiting = true;

                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                ShotPackets.Request(++state.RequestNumber, direction);
            }

            return false;
        }
    }
}
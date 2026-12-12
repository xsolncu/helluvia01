#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items;

public abstract class CustomWeapon<TProfile> : ModItem, ICustomTooltipItem, IHasWeaponProfile
    where TProfile : ModWeaponProfile
{
    public abstract TProfile Profile { get; }

    ModWeaponProfile? IHasWeaponProfile.WeaponProfile => Profile;
    TooltipProfile? ICustomTooltipItem.Tooltip => Profile?.Tooltip;

    protected virtual DamageClass DefaultDamageType => DamageClass.Generic;

    public override string Texture => Profile?.Texture ?? base.Texture;

    public override void SetDefaults()
    {
        Item.DamageType = Profile?.DamageType ?? DefaultDamageType;

        Point size = Profile?.ItemSize ?? new Point(40, 40);
        Item.width = size.X;
        Item.height = size.Y;
        Item.rare = Profile?.Rarity ?? ItemRarityID.White;
        Item.value = Profile?.Value ?? 0;
        Item.damage = Profile?.Damage ?? 1;
        Item.crit = Profile?.Crit ?? 0;
        Item.knockBack = Profile?.Knockback ?? 0f;
        Item.scale = Profile?.Scale ?? 1f;

        Item.useTime = Item.useAnimation = Math.Max(1, Profile?.UseTicks ?? 24);
        Item.autoReuse = Profile?.AutoReuse ?? false;

        if (Profile?.UseSound is { } sound)
            Item.UseSound = sound;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        Texture2D tex = TextureAssets.Item[Type].Value;
        float worldScale = Profile?.Scale ?? scale;

        spriteBatch.Draw(
            tex,
            Item.Center - Main.screenPosition,
            null,
            Item.GetAlpha(lightColor),
            rotation,
            tex.Size() * 0.5f,
            worldScale,
            SpriteEffects.None,
            0f
        );

        return false;
    }
}
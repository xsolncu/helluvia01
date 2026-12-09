using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using ParticleStyle = helluvia01.Content.Mechanics.ParticleStyle;

namespace helluvia01.Content.Items;

public sealed class Absolute : CustomMeleeWeapon
{
    protected override int SwingType => ModContent.ProjectileType<AbsoluteSwing>();
    public override MeleeWeaponProfile Profile { get; } = new()
    {
    Texture = AbsoluteArt.Root + "Sword/Item",
    ItemSize = new(46, 66),
    Damage = 195,
    Crit = 9,
    Knockback = 6,
    UseTicks = 36,
    AutoReuse = true,
    Value = Terraria.Item.sellPrice(gold: 25),
    Rarity = ItemRarityID.Red,
    Length = 105,
    Scale = 1.05f,
    ComboWindowTicks = 52,
    Combo = new MeleeStroke[]
    {
        new(Ready: -1.15f, Drawn: -1.75f, Follow: 1.30f, Rest: 1.05f, WindupEnd: .26f, CutEnd: .64f),
        new(Ready: 1.05f, Drawn: 1.48f, Follow: -1.42f, Rest: -1.15f, WindupEnd: .28f, CutEnd: .62f, ActionTime: .48f),
        new(Ready: -1.15f, Drawn: -2.05f, Follow: 1.55f, Rest: .85f, WindupEnd: .32f, CutEnd: .70f, ActionTime: .48f,
            ParticleCount: 6)
    },
    Alternate = new(ContactDamage: false),
    Arcs = new BladeArc[]
    {
    // Внешний сиреневый глоу-ореол по краям
    new(AbsoluteArt.Root + "Slash/Exclusive/Outer", new(0.46f, 0.17f), new(0.38f, 0.92f),
        Depth: 0.38f, Lag: .045f, Radius: 1.02f, Opacity: .62f, Tint: AbsoluteArt.Lilac,
        Normalized: true, Emission: true),

    // Средний слой с полупрозрачными краями и глазами
    new(AbsoluteArt.Root + "Slash/Exclusive/Middle", new(0.48f, 0.18f), new(0.40f, 0.91f),
        Depth: 0.37f, Lag: .022f, Radius: 0.97f, Opacity: .75f, Tint: new Color(236, 220, 255),
        Normalized: true, Emission: true),

    // Основной разрез от середины/основания клинка до самого кончика
    new(AbsoluteArt.Root + "Slash/Exclusive/Core", new(0.50f, 0.19f), new(0.42f, 0.90f),
        Depth: 0.36f, Lag: 0f, Radius: 0.92f, Opacity: .95f, Tint: Color.White,
        Normalized: true, Emission: false)
    },
    TipTrail = new TrailSettings
    {
        TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
        MaxLength = 175f,
        RadiusAt = static (t, _) => (2f + 15f * MathF.Sin(t * MathHelper.Pi)) * (1 - t),
        ColorAt = static (t, _) => Color.Lerp(AbsoluteArt.Ivory, new Color(153, 126, 217, 0), t)
    },
    Particles = new ParticleStyle(
        Texture: AbsoluteArt.Root + "Particles/Star",
        Tint: AbsoluteArt.Ivory,
        Scale: 0.75f,
        Lifetime: 22f,
        SwingCount: 24,
        SmallPetal: AbsoluteArt.Root + "Particles/FeatherA",
        LargePetal: AbsoluteArt.Root + "Particles/FeatherB",
        Spark: AbsoluteArt.Root + "Particles/ShardA"
    ),
    SwingSound = SoundID.Item1,
    BladeLight = new(.65f, .46f, .67f),
    SheenColor = AbsoluteArt.Ivory,
    ChargeTexture = AbsoluteArt.Root + "Particles/Star"
    };

    public override bool CanUseItem(Player player) => base.CanUseItem(player) &&
        player.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteAfterstroke>()] == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteThrone>()] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse != 2)
            return base.Shoot(player, source, position, velocity, type, damage, knockback);
        if (player.whoAmI == Main.myPlayer)
        {
            player.GetModPlayer<MeleeComboPlayer>().Begin(true, Math.Max(1, player.itemAnimationMax), Profile);
            Vector2 delta = Main.MouseWorld - player.Center;
            Vector2 target = player.Center + delta.SafeNormalize(Vector2.UnitX * player.direction) * Math.Min(delta.Length(), 520f);
            target.X = Math.Clamp(target.X, 32, Main.maxTilesX * 16 - 32);
            target.Y = Math.Clamp(target.Y, 32, Main.maxTilesY * 16 - 32);
            // Keep the crown near the chosen target even when casting over an abyss.
            float groundY = (Main.maxTilesY - 1) * 16;
            for (int tileY = (int)(target.Y / 16); tileY < Main.maxTilesY - 1; tileY++)
            {
                if (!WorldGen.SolidTile((int)(target.X / 16), tileY)) continue;
                groundY = tileY * 16;
                if (groundY - target.Y < 192) target.Y = groundY;
                break;
            }
            Projectile.NewProjectile(source, target, Vector2.Zero, ModContent.ProjectileType<AbsoluteThrone>(),
                damage, knockback, player.whoAmI, groundY);
        }
        return false;
    }

    public override void HoldItem(Player player)
    {
        if (!player.ItemAnimationActive && !player.dead)
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, -1.08f * player.direction * player.gravDir);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Meowmere)
        .AddIngredient(ItemID.FragmentNebula, 18).AddIngredient(ItemID.LunarBar, 12)
        .AddTile(TileID.LunarCraftingStation).Register();
}

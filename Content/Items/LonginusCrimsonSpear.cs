#nullable enable
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class LonginusCrimsonSpear : CustomMeleeWeapon
{
    
    public const string AssetPath = "helluvia01/Content/Assets/LonginusCrimsonSpear/LonginusCrimsonSpear";
    private int _comboStep; // 0 = разрез вниз-вправо, 1 = разрез вверх-вправо, 2 = пронзающий выпад со взрывом

    
    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        IdleStance = new(
            BladeAngle: -0.62f,
            HandOffset: new Vector2(4f, 4f),
            TwoHanded: true,
            BreathAmplitude: 0.03f
        ),
        Tooltip = new(
    PrimaryColor: new Color(225, 22, 48),
    DarkColor: new Color(48, 3, 10),
    HighlightColor: new Color(255, 175, 190),
    AuraColor: new Color(190, 12, 32),
    OutlineColor: new Color(18, 1, 4),
    WaveSpeed: 6.6f,
    BobAmplitude: 1.35f,
    EmberCount: 18,
    ShowDivider: true,
    DividerWidth: 420f,
    ShowTitleLightning: true,
    Entries: new TooltipEntry[]
    {
        TooltipEntry.Ability("LMB — Crimson Cleave", new Color(230, 25, 56)),
        TooltipEntry.Text("Performs a 3-hit combo: two cross slashes that summon black lightning\nfrom the sky, followed by a piercing thrust that detonates at the tip."),

        TooltipEntry.Ability(p =>
        {
            var lp = p.GetModPlayer<LonginusPlayer>();
            string cd = lp.IsThrowOnCooldown
                ? $"[c/FF4B5C:(Cooldown: {lp.ThrowCooldownTicks / 60f:0.0}s)]"
                : "[c/FF9AA8:(Ready to throw)]";
            return $"RMB — Spear of Longinus {cd}";
        }, new Color(230, 25, 56)),

        TooltipEntry.Bullet("[c/FF8C9E:Stage I:] swift throw that tears a local spatial rift."),
        TooltipEntry.Bullet("[c/FF5268:Stage II:] amplified cataclysm, movement speed [c/FF334B:-45%]."),
        TooltipEntry.Bullet("[c/FF1E3C:Stage III (Eclipse):] summons 6 phantom spears and triggers Universe Collapse.\nDamage reduction [c/78FF96:+50%], movement speed [c/FF334B:-75%]."),

        TooltipEntry.Ability("Instability & Overcharge", new Color(255, 42, 68)),
        TooltipEntry.Text("Taking any damage while charging destabilizes the spear, detonating it in your hands.\nHolding Stage III electrocutes the wielder and ruptures them after [c/FF2A44:2.5s]."),

        TooltipEntry.Quote(
            "«The tip that pierced the very fabric of creation knows no boundary",
            "between executioner and victim.»"
        )
    }
),
        HeavySwing = new(
        AfterimageCount: 12,
        AfterimageStep: 0.028f,
        AfterimageColor: new Color(85, 6, 16),
        AfterimageOpacity: 0.55f,
        WindupGlow: true,
        WindupColor: new Color(220, 18, 42),
        HitstopTicks: 3,
        HitstopShake: 5.8f
        ),

        Texture = AssetPath,
        ItemSize = new Point(512, 512),
        Damage = 185,
        Crit = 16,
        Knockback = 5.5f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 24),

        // Точная точка хвата на спрайте 512x512 (в пикселях текстуры) и угол диагонали острия (-45°)
        Grip = new(195, 317),
        TipAngle = -MathHelper.PiOver4,
        Length = 340f,
        Scale = 0.36f,

        // Задаём 3 шага комбо для MeleeComboPlayer (чтобы ComboCount == 3)
        Combo = new MeleeStroke[]
        {
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f),
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f)
        },
        ComboWindowTicks = 30,

        LaunchEffect = new MeleeStroke.LaunchEffectProfile(
            FlashColor: new Color(195, 16, 36),
            FlashDarkColor: new Color(45, 4, 10),
            FlashCoreColor: new Color(255, 130, 145)
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.channel = true;
        Item.shoot = ModContent.ProjectileType<LonginusSpearHoldout>();
        Item.shootSpeed = 12f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[Item.shoot] > 0)
            return false;

        if (player.altFunctionUse == 2 && player.GetModPlayer<LonginusPlayer>().IsThrowOnCooldown)
            return false;

        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        bool isRightClick = player.altFunctionUse == 2;
        int currentCombo = _comboStep;

        if (!isRightClick)
            _comboStep = (_comboStep + 1) % 3;

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            velocity.SafeNormalize(Vector2.UnitX),
            type,
            damage,
            knockback,
            player.whoAmI,
            ai0: isRightClick ? 1f : 0f,
            ai1: Item.type,
            ai2: isRightClick ? 0f : currentCombo
        );

        return false;
    }


    // public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y) =>
    //     Profile.Tooltip is not TooltipProfile tooltipCfg ||
    //     CustomTooltipRenderer.PreDrawTooltip(this, lines, tooltipCfg, ref x, ref y);


   
}
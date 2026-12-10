#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class BloodOathRelic : ModItem, ICustomTooltipItem
{
    // Замени на "helluvia01/Content/Assets/Items/BloodOathRelic", когда добавишь свой PNG
    public override string Texture => "Terraria/Images/Item_" + ItemID.BloodMoonStarter;

    private static readonly TooltipProfile RelicTooltip = new(
        PrimaryColor: new Color(225, 24, 48),
        DarkColor: new Color(65, 5, 14),
        HighlightColor: new Color(255, 165, 180),
        AuraColor: new Color(220, 18, 42),
        OutlineColor: new Color(18, 2, 5),
        WaveSpeed: 4.5f,
        BobAmplitude: 0.75f,
        EmberCount: 12,
        UseCustomCard: true,
        ShowDivider: true,
        DividerWidth: 420f,
        ShowRuneWatermark: true,
        WatermarkSpinSpeed: 0.22f,
        ShowCornerFlares: true,
        AbilityCardHighlight: true,
        ShowTitleLightning: true,
        Entries: new TooltipEntry[]
        {
            new(
                TooltipEntryKind.AbilityHeader,
                _ => "BLOOD COVENANT RITUAL",
                new Color(255, 210, 90)
            ),
            new(
                TooltipEntryKind.Bullet,
                _ => "Presents 3 random Blood Covenants to bind to your soul",
                new Color(245, 235, 215)
            ),
            new(
                TooltipEntryKind.Bullet,
                _ => "Each Covenant grants immense power at the cost of a permanent Toll",
                new Color(235, 145, 155)
            ),
            new(
                TooltipEntryKind.Body,
                player =>
                {
                    PerkPlayer pp = player.GetModPlayer<PerkPlayer>();
                    int activeRanks = 0;
                    foreach (int stacks in pp.ActiveStacks.Values)
                        activeRanks += stacks;

                    int totalMaxRanks = 0;
                    foreach (PerkDefinition perk in PerkRegistry.All)
                        totalMaxRanks += perk.MaxStacks;

                    return $"Bound Covenant Ranks: {activeRanks} / {totalMaxRanks}";
                },
                new Color(185, 175, 180)
            ),
            new(
                TooltipEntryKind.Quote,
                _ => "\"Power demands a witness; your own eyes are the first offering.\"",
                new Color(165, 150, 160)
            )
        }
    );

    TooltipProfile? ICustomTooltipItem.Tooltip => RelicTooltip;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 3;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useAnimation = 24;
        Item.useTime = 24;
        Item.useTurn = true;
        Item.maxStack = 9999;
        Item.consumable = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override void HoldItem(Player player)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        // Лёгкая пульсация затмения и виньетки, когда реликвия в руках
        ScreenDistortionProfile holdDistortion = new(
            Desaturate: 0.14f,
            BlindspotIntensity: 0.16f
        );
        holdDistortion.SubmitTo(player.MountedCenter);
    }

    public override bool CanUseItem(Player player)
    {
        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();
        if (perkPlayer.HasPendingSelection)
            return false;

        foreach (PerkDefinition perk in PerkRegistry.All)
        {
            if (perkPlayer.GetStacks(perk.Name) < perk.MaxStacks)
                return true;
        }

        return false;
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();
        if (!perkPlayer.OpenSelection(3))
            return false;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 0.9f }, player.Center);
            ScreenPostProcessSystem.TriggerImpactFrame(player.MountedCenter, ticks: 3, withDesaturate: true);
            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.65f, radius: 1.0f, decay: 0.08f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, player.MountedCenter, 18, 4f, 12f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, player.MountedCenter, 26, 6f, 16f);
        }

        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.CrimtaneBar, 8)
            .AddIngredient(ItemID.SoulofNight, 5)
            .AddTile(TileID.DemonAltar)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.DemoniteBar, 8)
            .AddIngredient(ItemID.SoulofNight, 5)
            .AddTile(TileID.DemonAltar)
            .Register();
    }
}
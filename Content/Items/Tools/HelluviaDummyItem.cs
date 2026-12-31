#nullable enable
using System;
using helluvia01.Content.Mechanics.CombatDummy;
using helluvia01.Content.NPCs;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Tools;

/// <summary>
/// Helluvia Dummy — призываемый боевой манекен телеметрии:
/// - ЛКМ: поставить/перенести (Shift+ЛКМ до 5 штук);
/// - ПКМ в руке ИЛИ ПКМ прямо по предмету в инвентаре: сломать все манекены в любой точке мира (без расхода предмета).
/// </summary>
public sealed class HelluviaDummyItem : ModItem, ICustomTooltipItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Tools/HelluviaDummyItem";
    public const string GlowPath = AssetPath + "_Glow";

    private static Asset<Texture2D>? _glowTex;

    public override string Texture => AssetPath;

    public TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(235, 42, 74),
        DarkColor: new Color(26, 8, 16),
        HighlightColor: new Color(255, 228, 186),
        AuraColor: new Color(186, 22, 48),
        OutlineColor: new Color(12, 4, 8),
        WaveSpeed: 2.8f,
        BobAmplitude: 0.30f,
        EmberCount: 5,
        ShowDivider: true,
        DividerWidth: 410f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Pre-Boss • Combat Telemetry Tool", new Color(245, 72, 98)),
            TooltipEntry.Bullet("[c/FFD89B:LMB:] Place or relocate the Helluvia Dummy ([c/FFD89B:Shift + LMB] to place up to 5)."),
            TooltipEntry.Bullet("[c/FFD89B:RMB (in hand or inventory):] Dismiss all dummies anywhere in the world."),
            TooltipEntry.Bullet("[c/FFD89B:Shift + RMB on dummy:] Toggle invulnerable Dormant standby mode."),
            TooltipEntry.Bullet("Supports [c/94F82A:TOXYN], [c/FF7A24:Primordial Flame], boss [c/FFD89B:DEF / DR], [c/FFA840:SIM] boosts, and [c/FF5A78:ATK] projectile tests."),
            TooltipEntry.Quote("«Measure steel against obsidian before measuring it against gods.»")
        });

    public override void Unload() => _glowTex = null;

    public override void SetDefaults()
    {
        Item.width = 34;
        Item.height = 36;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 16;
        Item.useAnimation = 16;
        Item.noMelee = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(silver: 50);
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool CanRightClick() => true;
    public override bool ConsumeItem(Player player) => false;

    public override void RightClick(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        Main.mouseRightRelease = false;
        DismissAllDummies(player);
    }

    public static int DismissAllDummies(Player player)
    {
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        int removed = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType && n.ModNPC is HelluviaDummyNPC hd)
            {
                hd.DespawnWithVfx();
                removed++;
            }
        }

        if (removed > 0)
        {
            CombatTelemetryBus.ResetLiveOnly();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 0.68f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 136, 152), $"Dummies Dismissed ({removed})", dramatic: false);
            }
        }
        else if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f, Volume = 0.55f }, player.Center);
        }

        return removed;
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();

        if (player.altFunctionUse == 2)
        {
            DismissAllDummies(player);
            return true;
        }

        if (HelluviaDummySettings.IsAnyBossAlive())
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.30f, Volume = 0.65f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 92, 112), "Unavailable during boss fight", dramatic: false);
            }
            return true;
        }

        Vector2 spawnCenter = FindSafeSpawnPoint(Main.MouseWorld, 40, 58);
        KeyboardState ks = Keyboard.GetState();
        bool addExtra = ks.IsKeyDown(Keys.LeftShift) || ks.IsKeyDown(Keys.RightShift);

        int existingIndex = -1;
        int activeCount = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType)
            {
                if (existingIndex < 0)
                    existingIndex = i;
                activeCount++;
            }
        }

        if ((!addExtra || activeCount >= HelluviaDummySettings.MaxActiveDummies) && existingIndex >= 0)
        {
            NPC existing = Main.npc[existingIndex];
            existing.Center = spawnCenter;
            existing.velocity = Vector2.Zero;
            if (existing.ModNPC is HelluviaDummyNPC hd && hd.IsDormant)
                hd.SetDormant(false, withFeedback: false);
            existing.netUpdate = true;
            EmitSpawnVfx(spawnCenter);
            return true;
        }

        int idx = NPC.NewNPC(
            player.GetSource_ItemUse(Item),
            (int)spawnCenter.X,
            (int)(spawnCenter.Y + 29f),
            dummyType);

        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC spawned = Main.npc[idx];
            spawned.defDefense = HelluviaDummySettings.Defense;
            spawned.defense = HelluviaDummySettings.Defense;
            spawned.netUpdate = true;
            EmitSpawnVfx(spawned.Center);
        }

        return true;
    }

    private static Vector2 FindSafeSpawnPoint(Vector2 targetWorld, int w, int h)
    {
        float minX = 48f;
        float maxX = Main.maxTilesX * 16f - 48f;
        float minY = 48f;
        float maxY = Main.maxTilesY * 16f - 48f;
        Vector2 clamped = new(Math.Clamp(targetWorld.X, minX, maxX), Math.Clamp(targetWorld.Y, minY, maxY));

        Vector2 tl = clamped - new Vector2(w * 0.5f, h * 0.5f);
        if (!Collision.SolidCollision(tl, w, h))
            return clamped;

        for (float r = 16f; r <= 192f; r += 16f)
        {
            for (int k = 0; k < 12; k++)
            {
                float ang = (k / 12f) * MathHelper.TwoPi - MathHelper.PiOver2;
                Vector2 cand = new(
                    Math.Clamp(clamped.X + MathF.Cos(ang) * r, minX, maxX),
                    Math.Clamp(clamped.Y + MathF.Sin(ang) * r, minY, maxY));
                if (!Collision.SolidCollision(cand - new Vector2(w * 0.5f, h * 0.5f), w, h))
                    return cand;
            }
        }

        return Main.LocalPlayer.Center;
    }

    private static void EmitSpawnVfx(Vector2 centerWorld)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.25f, Volume = 0.72f }, centerWorld);
        EffectDrawing.SpawnAccessoryProcBurst(
            centerWorld,
            EffectDrawing.AccessoryPalette.HelluviaCrimson,
            totalNeedles: 16,
            minSpeed: 7f,
            maxSpeed: 24f,
            lengthScale: 1.0f);
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        _glowTex ??= ModContent.HasAsset(GlowPath)
            ? ModContent.Request<Texture2D>(GlowPath, AssetRequestMode.ImmediateLoad)
            : null;

        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom, position, null,
            EffectDrawing.Emission(new Color(235, 34, 62), 0.16f * pulse),
            0f, bloom.Size() * 0.5f, 36f * scale / bloom.Width, SpriteEffects.None, 0f);

        if (_glowTex is { IsLoaded: true, Value.IsDisposed: false } glow)
            spriteBatch.Draw(glow.Value, position, frame, Color.White * pulse, 0f, origin, scale, SpriteEffects.None, 0f);
    }

    public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
    {
        _glowTex ??= ModContent.HasAsset(GlowPath)
            ? ModContent.Request<Texture2D>(GlowPath, AssetRequestMode.ImmediateLoad)
            : null;

        if (_glowTex is { IsLoaded: true, Value.IsDisposed: false } glow)
        {
            Rectangle frame = glow.Value.Frame();
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 drawPos = Item.Bottom - Main.screenPosition - new Vector2(0f, origin.Y);
            float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f);
            spriteBatch.Draw(glow.Value, drawPos, frame, Color.White * pulse, rotation, origin, scale, SpriteEffects.None, 0f);
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.Wood, 10)
            .AddRecipeGroup(RecipeGroupID.IronBar, 5)
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

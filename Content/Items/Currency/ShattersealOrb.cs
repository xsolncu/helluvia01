#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Forging;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Currency;

/// <summary>
/// Shatterseal Orb — редкая хардмодная сфера ковки:
/// - Применяется с курсора ПКМ по любому IFracturableItem (например, Witchblood);
/// - Навсегда запечатывает (SEALED) 1 случайный модификатор, который сохраняется при всех последующих рероллах;
/// - 100% защита от миссклика: нельзя применить на предмет в Избранном (Favorited) или уже запечатанный предмет.
/// </summary>
public sealed class ShattersealOrb : ModItem, ICraftingCurrencyOrb, ICustomTooltipItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Currency/ShattersealOrb";
    public const string GlowAssetPath = AssetPath + "_Glow";

    private static readonly Color MoltenGold = new(255, 184, 62);
    private static readonly Color AmberCore = new(255, 242, 188);
    private static readonly Color ObsidianDark = new(24, 14, 10);

    private static Asset<Texture2D>? _glowTex;

    public override string Texture => AssetPath;

    public TooltipProfile Tooltip { get; } = new(
        PrimaryColor: MoltenGold,
        DarkColor: ObsidianDark,
        HighlightColor: AmberCore,
        AuraColor: new Color(235, 118, 28),
        OutlineColor: new Color(12, 6, 4),
        WaveSpeed: 3.2f,
        BobAmplitude: 0.35f,
        EmberCount: 6,
        ShowDivider: true,
        DividerWidth: 425f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Hardmode • Forging Currency", MoltenGold),
            TooltipEntry.Bullet("Pick up and [c/FFE082:Right-Click] a sealable relic in your inventory to permanently [c/FFB84D:Seal] 1 random modifier."),
            TooltipEntry.Bullet("[c/FFB84D:SEALED] modifiers survive all future reforges. Maximum [c/FFE082:1] seal per item."),
            TooltipEntry.Bullet("[c/A8D8FF:Misclick Guard:] Favorited items cannot be sealed."),
            TooltipEntry.Text(
                $"[c/FFB84D:Drop Chance (Hardmode):] [c/FFE082:1 / {ShattersealLootGlobalNPC.NormalEnemyDropDenominator:N0}] enemies (0.28%) · [c/FFE082:1 / {ShattersealLootGlobalNPC.BossDropDenominator}] HM bosses & bags",
                new Color(214, 194, 168)),
            TooltipEntry.Quote("«Strike the seal once, and fate freezes inside the fault line.»")
        });

    public override void Unload() => _glowTex = null;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 10;
    }

    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 48;
        Item.maxStack = 9999;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(platinum: 1);
    }

    public string? GetHoverHintForTarget(Item targetItem)
    {
        if (targetItem.ModItem is not IFracturableItem sealable)
            return null;

        if (targetItem.favorited)
            return "[c/FF6B7A:Shatterseal Orb:] Unfavorite this item to seal.";

        if (!sealable.CanBeFractured(out string reason))
            return $"[c/A8A8B8:Shatterseal Orb:] {reason}.";

        return "[c/FFB84D:Shatterseal Orb:] Right-Click to seal 1 random modifier!";
    }

    public bool TryUseOnTargetItem(Player player, Item orbItem, Item targetItem, out bool consumeOrb)
    {
        consumeOrb = false;

        if (targetItem.ModItem is not IFracturableItem sealable)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.30f, Volume = 0.65f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(188, 178, 198), "Cannot be sealed", dramatic: false);
            }
            return true;
        }

        if (targetItem.favorited)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.35f, Volume = 0.72f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 214, 118), "Unfavorite to seal", dramatic: false);
            }
            return true;
        }

        if (!sealable.CanBeFractured(out string failReason))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.70f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(242, 86, 102), failReason, dramatic: false);
            }
            return true;
        }

        if (!sealable.TryApplyFracture(player, Main.rand, out FractureResult result))
            return true;

        consumeOrb = true;
        EmitSealVfx(player, result);
        return true;
    }

    private static void EmitSealVfx(Player player, FractureResult result)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.22f, Volume = 0.88f }, player.Center);
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.28f, Volume = 0.78f }, player.Center);
        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.32f, Volume = 0.75f }, player.Center);

        var palette = new EffectDrawing.AccessoryPalette(
            ObsidianShadow: new Color(16, 8, 4),
            PrimaryColor: MoltenGold,
            CoreSpark: AmberCore);

        EffectDrawing.SpawnAccessoryProcBurst(
            player.MountedCenter,
            palette,
            totalNeedles: 22,
            minSpeed: 8f,
            maxSpeed: 30f,
            lengthScale: 1.20f);

        CombatText.NewText(player.Hitbox, MoltenGold, $"SEALED: {result.ModLabel}!", dramatic: true);
    }

    public override void PostUpdate()
    {
        if (!Main.dedServ)
            Lighting.AddLight(Item.Center, new Vector3(0.92f, 0.56f, 0.14f) * 0.85f);
    }

    public override void PostDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        _glowTex ??= ModContent.HasAsset(GlowAssetPath)
            ? ModContent.Request<Texture2D>(GlowAssetPath, AssetRequestMode.ImmediateLoad)
            : null;

        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(MoltenGold, 0.18f * pulse),
            0f,
            bloom.Size() * 0.5f,
            40f * scale / bloom.Width,
            SpriteEffects.None,
            0f);

        if (_glowTex is { IsLoaded: true, Value.IsDisposed: false } glow)
        {
            spriteBatch.Draw(
                glow.Value,
                position,
                frame,
                Color.White * pulse,
                0f,
                origin,
                scale,
                SpriteEffects.None,
                0f);
        }
    }

    public override void PostDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        float rotation,
        float scale,
        int whoAmI)
    {
        _glowTex ??= ModContent.HasAsset(GlowAssetPath)
            ? ModContent.Request<Texture2D>(GlowAssetPath, AssetRequestMode.ImmediateLoad)
            : null;

        if (_glowTex is { IsLoaded: true, Value.IsDisposed: false } glow)
        {
            Rectangle frame = glow.Value.Frame();
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 drawPos = Item.Bottom - Main.screenPosition - new Vector2(0f, origin.Y);
            float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f);

            spriteBatch.Draw(
                glow.Value,
                drawPos,
                frame,
                Color.White * pulse,
                rotation,
                origin,
                scale,
                SpriteEffects.None,
                0f);
        }
    }
}

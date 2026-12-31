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
/// Alkahest Orb — ультра-редкая хардмодная сфера точечной перековки:
/// - Применяется с курсора ПКМ по любому ISelectiveRerollableItem (Witchblood и будущие реликвии);
/// - Открывает компактное окно выбора, позволяя перековать строго ОДИН выбранный незапечатанный модификатор;
/// - Гарантированно роллит другой модификатор (нельзя потратить сферу впустую на тот же самый стат);
/// - 100% защита от миссклика: нельзя применить на предмет в Избранном (Favorited) или на SEALED слот;
/// - Дроп в Хардмоде: 1 / 5,000 с обычных врагов, 1 / 100 с боссов/мешков; завозится к Мине по 1 шт раз в 2ч за 500 Platinum.
/// </summary>
public sealed class AlkahestOrb : ModItem, IInteractiveCurrencyOrb, ICustomTooltipItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Currency/AlkahestOrb";
    public const string GlowAssetPath = AssetPath + "_Glow";

    private static readonly Color AlkahestEmerald = new(72, 242, 168);
    private static readonly Color JadeAura = new(32, 174, 122);
    private static readonly Color MintCore = new(226, 255, 242);
    private static readonly Color ObsidianDark = new(8, 20, 16);

    private static Asset<Texture2D>? _glowTex;

    public override string Texture => AssetPath;

    public TooltipProfile Tooltip { get; } = new(
        PrimaryColor: AlkahestEmerald,
        DarkColor: ObsidianDark,
        HighlightColor: MintCore,
        AuraColor: JadeAura,
        OutlineColor: new Color(6, 12, 10),
        WaveSpeed: 3.3f,
        BobAmplitude: 0.35f,
        EmberCount: 6,
        ShowDivider: true,
        DividerWidth: 440f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Hardmode • Precision Forging Currency", AlkahestEmerald),
            TooltipEntry.Bullet("Pick up and [c/98FFD0:Right-Click] a compatible relic to choose [c/56F29A:1 unlocked modifier] and reforge strictly that slot."),
            TooltipEntry.Bullet("Guaranteed to roll a [c/FFE082:different] modifier. [c/FFB84D:SEALED] modifiers cannot be altered."),
            TooltipEntry.Bullet("[c/A8D8FF:Misclick Guard:] Favorited items cannot be reforged."),
            TooltipEntry.Text(
                $"[c/56F29A:Drop Chance (Hardmode):] [c/FFE082:1 / {AlkahestLootGlobalNPC.NormalEnemyDropDenominator:N0}] enemies (0.02%) · [c/FFE082:1 / {AlkahestLootGlobalNPC.BossDropDenominator}] HM bosses & bags (1%)",
                new Color(190, 224, 210)),
            TooltipEntry.Text(
                $"[c/C88CFF:Mina's Shop:] Restocks [c/FFE082:{MinaAzothStockSystem.AlkahestMaxStock}] orb every [c/FFE082:2h] of real gameplay ([c/E6ECFF:500 Platinum]).",
                new Color(206, 192, 228)),
            TooltipEntry.Quote("«Not all of fate must burn—only the single flaw that spoils the vessel.»")
        });

    public override void Unload() => _glowTex = null;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 15;
    }

    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 48;
        Item.maxStack = 9999;
        Item.rare = ItemRarityID.Lime;
        Item.value = Item.sellPrice(platinum: 2, gold: 50);
    }

    public string? GetHoverHintForTarget(Item targetItem)
    {
        if (targetItem.ModItem is not ISelectiveRerollableItem selective)
            return null;

        if (targetItem.favorited)
            return "[c/FF6B7A:Alkahest Orb:] Unfavorite this item to selectively reforge.";

        if (!selective.CanOpenSelectiveReroll(out string reason))
            return $"[c/A8A8B8:Alkahest Orb:] {reason}.";

        return "[c/56F29A:Alkahest Orb:] Right-Click to choose 1 modifier to reforge!";
    }

    public bool TryOpenOnSlot(Player player, Item orbItem, Item[] inv, int context, int slot)
    {
        Item targetItem = inv[slot];

        if (targetItem.ModItem is not ISelectiveRerollableItem selective)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.30f, Volume = 0.65f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(188, 178, 198), "Cannot selectively reforge", dramatic: false);
            }
            return true;
        }

        if (targetItem.favorited)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.35f, Volume = 0.72f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 214, 118), "Unfavorite to reforge", dramatic: false);
            }
            return true;
        }

        if (!selective.CanOpenSelectiveReroll(out string failReason))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.70f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(242, 86, 102), failReason, dramatic: false);
            }
            return true;
        }

        SelectiveForgeUISystem.Open(inv, context, slot, targetItem, Type);
        return true;
    }

    public bool TryUseOnTargetItem(Player player, Item orbItem, Item targetItem, out bool consumeOrb)
    {
        consumeOrb = false;
        return true;
    }

    public static void EmitSelectiveRerollVfx(Player player, RerollResult result)
    {
        if (Main.dedServ)
            return;

        Color primary = result.AccentColor == default ? AlkahestEmerald : result.AccentColor;
        var palette = new EffectDrawing.AccessoryPalette(
            ObsidianShadow: new Color(6, 16, 12),
            PrimaryColor: primary,
            CoreSpark: Color.Lerp(primary, Color.White, 0.74f));

        float chimePitch1 = result.IsJackpot ? 0.34f : 0.14f;
        float chimePitch2 = result.IsJackpot ? 0.42f : 0.18f;
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = chimePitch1, Volume = 0.78f }, player.Center);
        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = chimePitch2, Volume = 0.72f }, player.Center);

        int needles = result.TierIntensity >= 3 ? 28 : result.IsJackpot ? 22 : 14;
        float maxSpeed = result.IsJackpot ? 32f : 22f;
        float lenScale = result.IsJackpot ? 1.24f : 0.96f;

        EffectDrawing.SpawnAccessoryProcBurst(
            player.MountedCenter,
            palette,
            totalNeedles: needles,
            minSpeed: 7f,
            maxSpeed: maxSpeed,
            lengthScale: lenScale);

        if (result.TierIntensity >= 3)
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.85f }, player.Center);

        CombatText.NewText(player.Hitbox, primary, result.Headline, dramatic: result.IsJackpot);
    }

    public override void PostUpdate()
    {
        if (!Main.dedServ)
            Lighting.AddLight(Item.Center, new Vector3(0.24f, 0.92f, 0.62f) * 0.85f);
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

        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.9f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(AlkahestEmerald, 0.18f * pulse),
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
            float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.9f);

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

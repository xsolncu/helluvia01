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
/// Azoth Orb — хардмодная алхимическая сфера полной перековки для всех IRerollableItem:
/// - Применяется с курсора ПКМ по любому IRerollableItem (Witchblood и будущие реликвии);
/// - Сохраняет модификатор, запечатанный (SEALED) сферой Shatterseal Orb;
/// - 100% защита от миссклика: нельзя применить на предмет в Избранном (Favorited);
/// - Выпадает в Хардмоде (1/550 с мобов, 1/5 с боссов/мешков) и завозится к Мине по 5 шт раз в 2ч реального геймплея по 100 Platinum.
/// </summary>
public sealed class AzothOrb : ModItem, ICraftingCurrencyOrb, ICustomTooltipItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Currency/AzothOrb";
    public const string GlowAssetPath = AssetPath + "_Glow";

    private static readonly Color AzothCyan = new(88, 236, 255);
    private static readonly Color ArcaneViolet = new(186, 86, 255);
    private static readonly Color MercuryCore = new(236, 252, 255);
    private static readonly Color ObsidianDark = new(14, 10, 26);

    private static Asset<Texture2D>? _glowTex;

    public override string Texture => AssetPath;

    public TooltipProfile Tooltip { get; } = new(
        PrimaryColor: AzothCyan,
        DarkColor: ObsidianDark,
        HighlightColor: MercuryCore,
        AuraColor: ArcaneViolet,
        OutlineColor: new Color(8, 6, 16),
        WaveSpeed: 3.4f,
        BobAmplitude: 0.35f,
        EmberCount: 6,
        ShowDivider: true,
        DividerWidth: 430f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Hardmode • Forging Currency", AzothCyan),
            TooltipEntry.Bullet("Pick up and [c/98F2FF:Right-Click] a rerollable relic in your inventory to [c/66E8FF:Reforge] all unlocked modifiers."),
            TooltipEntry.Bullet("Preserves any [c/FFB84D:SEALED] modifier locked by a Shatterseal Orb."),
            TooltipEntry.Bullet("[c/A8D8FF:Misclick Guard:] Favorited items cannot be reforged."),
            TooltipEntry.Text(
                $"[c/66E8FF:Drop Chance (Hardmode):] [c/FFE082:1 / {AzothLootGlobalNPC.NormalEnemyDropDenominator:N0}] enemies (~0.18%) · [c/FFE082:1 / {AzothLootGlobalNPC.BossDropDenominator}] HM bosses & bags",
                new Color(196, 214, 232)),
            TooltipEntry.Text(
                $"[c/C88CFF:Mina's Shop:] Restocks [c/FFE082:{MinaAzothStockSystem.MaxStock}] orbs every [c/FFE082:2h] of real gameplay ([c/E6ECFF:100 Platinum] each).",
                new Color(206, 192, 228)),
            TooltipEntry.Quote("«Dissolve what fate wrote; let the mercury settle into a kinder shape.»")
        });

    public override void Unload() => _glowTex = null;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
    }

    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 48;
        Item.maxStack = 9999;
        Item.rare = ItemRarityID.Cyan;
        Item.value = Item.sellPrice(gold: 50);
    }

    public string? GetHoverHintForTarget(Item targetItem)
    {
        if (targetItem.ModItem is not IRerollableItem rerollable)
            return null;

        if (targetItem.favorited)
            return "[c/FF6B7A:Azoth Orb:] Unfavorite this item to reforge.";

        if (!rerollable.CanBeRerolled(out string reason))
            return $"[c/A8A8B8:Azoth Orb:] {reason}.";

        string action = rerollable.GetRerollActionDescription() ?? "reforge modifiers";
        return $"[c/66E8FF:Azoth Orb:] Right-Click to {action}!";
    }

    public bool TryUseOnTargetItem(Player player, Item orbItem, Item targetItem, out bool consumeOrb)
    {
        consumeOrb = false;

        if (targetItem.ModItem is not IRerollableItem rerollable)
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.30f, Volume = 0.65f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(188, 178, 198), "Cannot be reforged", dramatic: false);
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

        if (!rerollable.CanBeRerolled(out string failReason))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.70f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(242, 86, 102), failReason, dramatic: false);
            }
            return true;
        }

        if (!rerollable.TryApplyReroll(player, Main.rand, out RerollResult result))
            return true;

        consumeOrb = true;
        EmitRerollVfx(player, result);
        return true;
    }

    private static void EmitRerollVfx(Player player, RerollResult result)
    {
        if (Main.dedServ)
            return;

        Color primary = result.AccentColor == default ? AzothCyan : result.AccentColor;
        var palette = new EffectDrawing.AccessoryPalette(
            ObsidianShadow: new Color(10, 6, 18),
            PrimaryColor: primary,
            CoreSpark: Color.Lerp(primary, Color.White, 0.72f));

        SoundEngine.PlaySound(SoundID.Item3 with { Pitch = 0.12f, Volume = 0.75f }, player.Center);
        float chimePitch = result.IsJackpot ? 0.36f : 0.10f;
        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = chimePitch, Volume = 0.78f }, player.Center);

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
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.85f }, player.Center);

        CombatText.NewText(player.Hitbox, primary, result.Headline, dramatic: result.IsJackpot);
    }

    public override void PostUpdate()
    {
        if (!Main.dedServ)
            Lighting.AddLight(Item.Center, new Vector3(0.32f, 0.78f, 0.96f) * 0.85f);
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

        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.0f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(AzothCyan, 0.18f * pulse),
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
            float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.0f);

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

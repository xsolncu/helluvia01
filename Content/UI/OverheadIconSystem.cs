#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Configs;
using helluvia01.Content.Mechanics.Affixes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.UI;

public readonly record struct OverheadIconEntry(
    Texture2D Texture,
    int Stacks = 0,
    Color? IconColor = null,
    Color? CountColor = null,
    float Scale = 1f,
    Rectangle? SourceRect = null
);
public interface INpcOverheadIconSource
{
    void CollectNpcIcons(NPC npc, List<OverheadIconEntry> entries);
}

public interface IPlayerOverheadIconSource
{
    void CollectPlayerIcons(Player player, List<OverheadIconEntry> entries);
}

public static class OverheadIconRenderer
{
    /// <summary>
    /// Рисует горизонтальный ряд иконок с числом стаков под каждой иконкой,
    /// используя единые параметры масштаба и фона из AffixClientConfig.
    /// </summary>
    public static float DrawRow(
        SpriteBatch spriteBatch,
        Vector2 bottomCenterScreenPos,
        IReadOnlyList<OverheadIconEntry> entries,
        float iconScale,
        float textScale,
        bool drawBackground,
        int spacing = 3)
    {
        if (entries.Count == 0 || !FontAssets.MouseText.IsLoaded)
            return bottomCenterScreenPos.Y;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float totalWidth = 0f;
        float maxIconHeight = 0f;
        float maxTextHeight = 0f;

        for (int i = 0; i < entries.Count; i++)
        {
            OverheadIconEntry e = entries[i];
            Rectangle src = e.SourceRect ?? e.Texture.Bounds;
            float s = e.Scale * iconScale;
            float iconW = src.Width * s;
            float iconH = src.Height * s;

            float textW = 0f;
            if (e.Stacks > 0)
            {
                Vector2 tSize = font.MeasureString(e.Stacks.ToString()) * textScale;
                textW = tSize.X;
                if (tSize.Y > maxTextHeight)
                    maxTextHeight = tSize.Y;
            }

            float slotW = Math.Max(iconW, textW);
            totalWidth += slotW + (i > 0 ? spacing : 0);
            if (iconH > maxIconHeight)
                maxIconHeight = iconH;
        }

        float textReserve = maxTextHeight > 0f ? (maxTextHeight - 4f) : 0f;
        float iconTopY = bottomCenterScreenPos.Y - textReserve - maxIconHeight;
        float startX = bottomCenterScreenPos.X - totalWidth * 0.5f;

        if (drawBackground && TextureAssets.MagicPixel.IsLoaded)
        {
            Rectangle bgRect = new(
                (int)(startX - 2),
                (int)(iconTopY - 2),
                (int)(totalWidth + 4),
                (int)(maxIconHeight + textReserve + 4)
            );
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bgRect, Color.Black * 0.55f);
        }

        float curX = startX;
        for (int i = 0; i < entries.Count; i++)
        {
            OverheadIconEntry e = entries[i];
            Rectangle src = e.SourceRect ?? e.Texture.Bounds;
            float s = e.Scale * iconScale;
            float iconW = src.Width * s;
            float iconH = src.Height * s;

            string? stackText = e.Stacks > 0 ? e.Stacks.ToString() : null;
            Vector2 tSize = stackText != null ? font.MeasureString(stackText) * textScale : Vector2.Zero;
            float slotW = Math.Max(iconW, tSize.X);

            Vector2 iconPos = new(
                curX + (slotW - iconW) * 0.5f,
                iconTopY + (maxIconHeight - iconH) * 0.5f
            );
            spriteBatch.Draw(
                e.Texture,
                iconPos,
                src,
                e.IconColor ?? Color.White,
                0f,
                Vector2.Zero,
                s,
                SpriteEffects.None,
                0f
            );

            if (stackText != null)
            {
                Vector2 textPos = new(
                    curX + (slotW - tSize.X) * 0.5f,
                    iconTopY + maxIconHeight - 4f
                );

                Utils.DrawBorderStringFourWay(
                    spriteBatch,
                    font,
                    stackText,
                    textPos.X,
                    textPos.Y,
                    e.CountColor ?? Color.White,
                    Color.Black,
                    Vector2.Zero,
                    textScale
                );
            }

            curX += slotW + spacing;
        }

        return iconTopY - 4f;
    }
}

public sealed class OverheadIconSystem : ModSystem
{
    public delegate void NpcIconCollector(NPC npc, List<OverheadIconEntry> entries);
    public delegate void PlayerIconCollector(Player player, List<OverheadIconEntry> entries);

    private static readonly List<NpcIconCollector> _npcProviders = new();
    private static readonly List<PlayerIconCollector> _playerProviders = new();
    private static readonly List<OverheadIconEntry> _sharedBuffer = new(8);

    public static void RegisterNpcProvider(NpcIconCollector provider)
    {
        if (!_npcProviders.Contains(provider))
            _npcProviders.Add(provider);
    }

    public static void RegisterPlayerProvider(PlayerIconCollector provider)
    {
        if (!_playerProviders.Contains(provider))
            _playerProviders.Add(provider);
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawPlayers_AfterProjectiles += DrawPlayerOverheadIcons;
    }

    public override void Unload()
    {
        _npcProviders.Clear();
        _playerProviders.Clear();
        _sharedBuffer.Clear();
    }

    internal static void DrawForNpc(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos)
    {
        if (npc.alpha >= 250)
            return;

        var cfg = AffixClientConfig.Instance;
        if (cfg.DisplayMode == AffixDisplayMode.Disabled)
            return;

        _sharedBuffer.Clear();

        Player local = Main.LocalPlayer;
        if (local.active)
        {
            var modPlayers = local.ModPlayers;
            for (int i = 0; i < modPlayers.Length; i++)
            {
                if (modPlayers[i] is INpcOverheadIconSource source)
                    source.CollectNpcIcons(npc, _sharedBuffer);
            }
        }

        for (int i = 0; i < _npcProviders.Count; i++)
            _npcProviders[i](npc, _sharedBuffer);

        if (_sharedBuffer.Count == 0)
            return;

        float offsetY = cfg.VerticalOffset;

        // Если на враге есть активные аффиксы из AffixSystem — поднимаем стаки выше плашки аффиксов
        if (npc.TryGetGlobalNPC(out AffixSystem affixSystem) && affixSystem.ActiveAffixes.Count > 0)
        {
            float maxAffixH = 0f;
            for (int i = 0; i < affixSystem.ActiveAffixes.Count; i++)
            {
                var asset = affixSystem.ActiveAffixes[i]?.IconAsset;
                if (asset is { IsLoaded: true })
                    maxAffixH = Math.Max(maxAffixH, asset.Value.Height * cfg.IconScale);
            }

            if (maxAffixH > 0f)
                offsetY += maxAffixH + 6f;
        }

        Vector2 anchorScreen = new Vector2(npc.Center.X, npc.Top.Y + npc.gfxOffY - offsetY) - screenPos;
        OverheadIconRenderer.DrawRow(
            spriteBatch,
            anchorScreen,
            _sharedBuffer,
            iconScale: cfg.IconScale,
            textScale: cfg.TextScale,
            drawBackground: cfg.DrawIconBackground
        );
    }

    private static void DrawPlayerOverheadIcons(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
    {
        orig(self);

        if (Main.dedServ)
            return;

        var cfg = AffixClientConfig.Instance;
        if (cfg.DisplayMode == AffixDisplayMode.Disabled)
            return;

        bool batchStarted = false;

        for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
        {
            Player player = Main.player[pIdx];
            if (!player.active || player.dead || player.invis)
                continue;

            _sharedBuffer.Clear();

            var modPlayers = player.ModPlayers;
            for (int i = 0; i < modPlayers.Length; i++)
            {
                if (modPlayers[i] is IPlayerOverheadIconSource source)
                    source.CollectPlayerIcons(player, _sharedBuffer);
            }

            for (int i = 0; i < _playerProviders.Count; i++)
                _playerProviders[i](player, _sharedBuffer);

            if (_sharedBuffer.Count == 0)
                continue;

            if (!batchStarted)
            {
                Main.spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
                batchStarted = true;
            }

            Vector2 anchorScreen = new Vector2(player.Center.X, player.Top.Y + player.gfxOffY - cfg.VerticalOffset) - Main.screenPosition;
            OverheadIconRenderer.DrawRow(
                Main.spriteBatch,
                anchorScreen,
                _sharedBuffer,
                iconScale: cfg.IconScale,
                textScale: cfg.TextScale,
                drawBackground: cfg.DrawIconBackground
            );
        }

        if (batchStarted)
            Main.spriteBatch.End();
    }
}

public sealed class OverheadIconGlobalNPC : GlobalNPC
{
    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !npc.active || npc.friendly)
            return;

        OverheadIconSystem.DrawForNpc(npc, spriteBatch, screenPos);
    }
}

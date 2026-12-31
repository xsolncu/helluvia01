#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles.Accessories;

/// <summary>
/// Контракт для ModPlayer-ов аксессуаров, которым нужен мировой проход рендера поверх игрока.
/// Избавляет от дублирования On_Main.DrawPlayers_AfterProjectiles в каждом новом аксессуаре.
/// </summary>
public interface IAccessoryWorldVisual
{
    bool HasActiveAccessoryWorldVisuals { get; }
    void DrawAccessoryWorldVisuals(SpriteBatch sb);
}

[Autoload(Side = ModSide.Client)]
public sealed class AccessoryWorldVisualSystem : ModSystem
{
    private static readonly List<IAccessoryWorldVisual> ScratchDrawList = new(8);

    public override void Load()
    {
        On_Main.DrawPlayers_AfterProjectiles += DrawAccessoryVisualsAfterPlayers;
    }

    public override void Unload()
    {
        On_Main.DrawPlayers_AfterProjectiles -= DrawAccessoryVisualsAfterPlayers;
        ScratchDrawList.Clear();
    }

    private static void DrawAccessoryVisualsAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
    {
        orig(self);

        ScratchDrawList.Clear();
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            ReadOnlySpan<ModPlayer> modPlayers = p.ModPlayers;
            for (int m = 0; m < modPlayers.Length; m++)
            {
                if (modPlayers[m] is IAccessoryWorldVisual { HasActiveAccessoryWorldVisuals: true } visual)
                    ScratchDrawList.Add(visual);
            }
        }

        if (ScratchDrawList.Count == 0)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);

        for (int i = 0; i < ScratchDrawList.Count; i++)
            ScratchDrawList[i].DrawAccessoryWorldVisuals(sb);

        sb.End();
        ScratchDrawList.Clear();
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ReLogic.Graphics;
using Terraria;

namespace helluvia01.Content.UI;

public interface ICustomTooltipItem
{
    TooltipProfile? Tooltip { get; }
}

public enum TooltipEntryKind
{
    AbilityHeader,
    Body,
    Bullet,
    Quote
}

public sealed record TooltipEntry(
    TooltipEntryKind Kind,
    Func<Player, string> TextProvider,
    Color? Color = null
)
{
    public static TooltipEntry Ability(string title, Color? color = null) =>
        new(TooltipEntryKind.AbilityHeader, _ => title, color);

    public static TooltipEntry Ability(Func<Player, string> titleProvider, Color? color = null) =>
        new(TooltipEntryKind.AbilityHeader, titleProvider, color);

    public static TooltipEntry Text(string text, Color? color = null) =>
        new(TooltipEntryKind.Body, _ => text, color);

    public static TooltipEntry Text(Func<Player, string> textProvider, Color? color = null) =>
        new(TooltipEntryKind.Body, textProvider, color);

    public static TooltipEntry Bullet(string text, Color? color = null) =>
        new(TooltipEntryKind.Bullet, _ => text, color);

    public static TooltipEntry Quote(params string[] lines) =>
        new(TooltipEntryKind.Quote, _ => string.Join("\n", lines));
}

public sealed record TooltipProfile(
    Color PrimaryColor,
    Color DarkColor,
    Color HighlightColor,
    Color? AuraColor = null,
    Color? OutlineColor = null,
    float WaveSpeed = 4.2f,
    float BobAmplitude = 1.0f,
    int EmberCount = 12,
    bool ShowDivider = true,
    float DividerWidth = 340f,
    string? AbilityMarker = "◈",
    bool UseCustomCard = true,
    Color? CardBackground = null,
    bool ShowRuneWatermark = true,
    float WatermarkSpinSpeed = 0.28f,
    bool ShowCornerFlares = true,
    bool AbilityCardHighlight = true,
    string? QuoteMarker = "«",
    bool ShowTitleLightning = false,
    Color? LightningCoreColor = null,
    IReadOnlyList<TooltipEntry>? Entries = null,
    // Новые поля для ультимативных Diabolical-карточек:
    bool IsDiabolicalCard = false,
    DynamicSpriteFont? CustomTitleFont = null
);
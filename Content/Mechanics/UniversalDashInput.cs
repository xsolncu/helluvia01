#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.GameInput;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Универсальный, 100% управляемый (managed C#, без Win32 / P/Invoke) и независимый от надетых аксессуаров
/// сканер всех биндов дэша игрока:
/// - Проверяет `VectorOfPerditionKeybinds.DashKey`;
/// - Автоматически кэширует и сканирует ВСЕ модовые бинды с "Dash" в имени из `PlayerInput.Triggers.JustPressed.KeyStatus`
///   (Calamity Dash Override, Fargo's Souls Special Dash и любые другие моды — 0 аллокаций за тик!);
/// - Ловит все 4 кардинальных двойных тапа (W/A/S/D), даже если на игроке не надет ни один аксессуар на дэш.
/// </summary>
public static class UniversalDashInput
{
    private const int CardinalDown = 0;
    private const int CardinalUp = 1;
    private const int CardinalRight = 2;
    private const int CardinalLeft = 3;

    private static string[] _cachedDashBindKeys = Array.Empty<string>();
    private static int _lastKnownKeyStatusCount = -1;

    private static void EnsureDashBindCache()
    {
        Dictionary<string, bool>? keyStatus = PlayerInput.Triggers?.JustPressed?.KeyStatus;
        if (keyStatus is null)
            return;

        if (keyStatus.Count == _lastKnownKeyStatusCount)
            return;

        _lastKnownKeyStatusCount = keyStatus.Count;
        var found = new List<string>(8);

        foreach (string key in keyStatus.Keys)
        {
            if (string.IsNullOrEmpty(key))
                continue;

            // Пропускаем случайные неигровые имена вроде Dashboard, ловим все Dash-бинды всех модов!
            if (key.Contains("dash", StringComparison.OrdinalIgnoreCase)
                && !key.Contains("dashboard", StringComparison.OrdinalIgnoreCase))
            {
                found.Add(key);
            }
        }

        _cachedDashBindKeys = found.ToArray();
    }

    /// <summary>
    /// Возвращает `true`, если на текущем тике нажата ЛЮБАЯ кнопка дэша (VectorOfPerdition, Calamity, Fargo's и др.).
    /// Безопасно вызывать в `ProcessTriggers` и `PreUpdateMovement` без проверки аксессуаров.
    /// </summary>
    public static bool JustPressedAnyDashKeybind()
    {
        if (Main.dedServ)
            return false;

        if (VectorOfPerditionKeybinds.DashKey is { JustPressed: true })
            return true;

        EnsureDashBindCache();
        Dictionary<string, bool>? justPressed = PlayerInput.Triggers?.JustPressed?.KeyStatus;
        if (justPressed is null)
            return false;

        string[] keys = _cachedDashBindKeys;
        for (int i = 0; i < keys.Length; i++)
        {
            if (justPressed.TryGetValue(keys[i], out bool pressed) && pressed)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Возвращает `true`, если игрок выполнил двойной тап по любому из 4 направлений (W/A/S/D),
    /// независимо от наличия щитов или аксессуаров на дэш.
    /// </summary>
    public static bool JustDoubleTappedAnyDirection(Player player)
    {
        if (player is null || !player.active || player.dead)
            return false;

        return (player.controlUp && player.releaseUp && player.doubleTapCardinalTimer[CardinalUp] < 15)
            || (player.controlDown && player.releaseDown && player.doubleTapCardinalTimer[CardinalDown] < 15)
            || (player.controlRight && player.releaseRight && player.doubleTapCardinalTimer[CardinalRight] < 15)
            || (player.controlLeft && player.releaseLeft && player.doubleTapCardinalTimer[CardinalLeft] < 15);
    }

    /// <summary>
    /// Единая проверка: любой бинд дэша ИЛИ любой двойной тап в текущем тике.
    /// </summary>
    public static bool JustTriggeredAnyDashInput(Player player)
    {
        return JustPressedAnyDashKeybind() || JustDoubleTappedAnyDirection(player);
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрирует 5 настраиваемых биндов в настройках управления tModLoader (Mod Controls) —
/// по одному прямому бинду на каждую из 5 форм Sovereign's Pantheon!
/// </summary>
public sealed class PantheonKeybindsSystem : ModSystem
{
    public static ModKeybind? SwapSolarKey { get; private set; }
    public static ModKeybind? SwapVortexKey { get; private set; }
    public static ModKeybind? SwapNebulaKey { get; private set; }
    public static ModKeybind? SwapStardustKey { get; private set; }
    public static ModKeybind? SwapLuminiteKey { get; private set; }

    public override void Load()
    {
        SwapSolarKey = KeybindLoader.RegisterKeybind(Mod, "Pantheon: Swap to Solar Greatsword", "None");
        SwapVortexKey = KeybindLoader.RegisterKeybind(Mod, "Pantheon: Swap to Vortex War-Spear", "None");
        SwapNebulaKey = KeybindLoader.RegisterKeybind(Mod, "Pantheon: Swap to Nebula Dual Swords", "None");
        SwapStardustKey = KeybindLoader.RegisterKeybind(Mod, "Pantheon: Swap to Stardust War-Scythe", "None");
        SwapLuminiteKey = KeybindLoader.RegisterKeybind(Mod, "Pantheon: Swap to Luminite Greatmaul", "None");
    }

    public override void Unload()
    {
        SwapSolarKey = null;
        SwapVortexKey = null;
        SwapNebulaKey = null;
        SwapStardustKey = null;
        SwapLuminiteKey = null;
    }

    public static ModKeybind? GetKeybind(PantheonWeaponForm form) => form switch
    {
        PantheonWeaponForm.SolarGreatsword => SwapSolarKey,
        PantheonWeaponForm.VortexSpear => SwapVortexKey,
        PantheonWeaponForm.NebulaDualSwords => SwapNebulaKey,
        PantheonWeaponForm.StardustScythe => SwapStardustKey,
        PantheonWeaponForm.LuminiteHammer => SwapLuminiteKey,
        _ => null
    };

    public static string GetShortKeyLabel(PantheonWeaponForm form)
    {
        ModKeybind? kb = GetKeybind(form);
        if (kb == null)
            return string.Empty;

        List<string> keys = kb.GetAssignedKeys();
        if (keys == null || keys.Count == 0)
            return string.Empty;

        string raw = keys[0];
        if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw, "None", StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        if (raw.Length == 2 && raw[0] == 'D' && char.IsDigit(raw[1]))
            return raw[1].ToString();

        return raw switch
        {
            "Mouse3" => "M3",
            "Mouse4" => "M4",
            "Mouse5" => "M5",
            "LeftShift" => "LShift",
            "RightShift" => "RShift",
            "LeftControl" => "LCtrl",
            "LeftAlt" => "LAlt",
            _ => raw.Length > 6 ? raw[..6] : raw
        };
    }
}

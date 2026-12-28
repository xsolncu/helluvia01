#nullable enable
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Общие хоткеи для механик melee-оружий мода helluvia01 (переназначаются в Settings -> Controls -> Keybindings).
/// </summary>
public sealed class MeleeKeybinds : ModSystem
{
    /// <summary>Отдельная кнопка парирования для оружий с механикой Parry (по умолчанию R).</summary>
    public static ModKeybind? ParryKey { get; private set; }

    public override void Load()
    {
        ParryKey = KeybindLoader.RegisterKeybind(Mod, "MeleeWeaponParry", "R");
    }

    public override void Unload()
    {
        ParryKey = null;
    }
}

#nullable enable
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class ChallengeKeybindSystem : ModSystem
{
    public static ModKeybind? ToggleSpelunkerKey { get; private set; }
    public static ModKeybind? ToggleHunterKey { get; private set; }

    public override void Load()
    {
        ToggleSpelunkerKey = KeybindLoader.RegisterKeybind(Mod, "ToggleSpelunkerVision", "None");
        ToggleHunterKey = KeybindLoader.RegisterKeybind(Mod, "ToggleHunterVision", "None");
    }

    public override void Unload()
    {
        ToggleSpelunkerKey = null;
        ToggleHunterKey = null;
    }
}
#nullable enable
using Microsoft.Xna.Framework.Input;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class JudasTwinKeybindSystem : ModSystem
    {
        public static ModKeybind? VeilTwinKeybind { get; private set; }

        public override void Load()
        {
            VeilTwinKeybind = KeybindLoader.RegisterKeybind(Mod, "VeilJudasTwin", Keys.LeftAlt);
        }

        public override void Unload()
        {
            VeilTwinKeybind = null;
        }
    }
}
#nullable enable
using System.ComponentModel;
using helluvia01.Content.Mechanics;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace helluvia01.Content.Configs;

public sealed class ChallengeConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Range(0f, 50f)]
    [Increment(5f)]
    [DefaultValue(50f)]
    [Slider]
    public float SacredOmenRunSpeedBonusPercent { get; set; } = 50f;

    [DefaultValue(true)]
    public bool EnableSpelunkerVision { get; set; } = true;

    [DefaultValue(true)]
    public bool EnableHunterVision { get; set; } = true;
    
    [DefaultValue(true)]
    public bool EnableSacredOmenAura { get; set; } = true;

    public override void OnChanged()
    {
        if (Main.gameMenu || Main.LocalPlayer is not { active: true } player)
            return;

        if (player.TryGetModPlayer(out ChallengePlayer cp))
        {
            cp.SpelunkerEnabled = EnableSpelunkerVision;
            cp.HunterEnabled = EnableHunterVision;
        }
    }
}
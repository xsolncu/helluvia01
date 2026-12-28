#nullable enable
using helluvia01.Content.Mechanics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Buffs;

/// <summary>
/// TOXYN — сквозной био-токсичный дебафф с бесконечными независимыми стаками
/// (каждый стак живёт свой индивидуальный таймер и не продлевает предыдущие).
/// </summary>
public sealed class ToxynDebuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = false;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        // Все независимые стаки, их индивидуальные таймеры, DoT и срез защиты обрабатываются в ToxynGlobalNPC.
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<ToxynPlayer>().HasToxyn = true;
        player.lifeRegenTime = 0;
        if (player.lifeRegen > 0)
            player.lifeRegen = 0;
        player.lifeRegen -= 16;
    }
}

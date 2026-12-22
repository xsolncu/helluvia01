using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryRuntime : ModSystem
{
    private int _timer;
    public override void OnWorldLoad()=>_timer=_sealHint=0;
    public override void OnWorldUnload()=>_timer=_sealHint=0;

    public override void PostUpdateWorld()
    {
        if(!SanctuaryAccess.Active||Main.netMode!=NetmodeID.SinglePlayer)return;
        Player player=Main.LocalPlayer;
        if(player is not {active:true}||player.dead)return;
        UpdateSeal(player);
        if(++_timer<30)return;
        _timer=0;
        Ensure<SanctuaryGatekeeper>();Ensure<SanctuaryArchivist>();Ensure<SanctuaryQuartermaster>();
        Ensure<SanctuaryCustodian>();Ensure<SanctuaryPrelate>();Ensure<SanctuaryInstructor>();Ensure<SanctuaryAcolyte>();Ensure<SanctuaryHospitaler>();Ensure<SanctuaryWatchCaptain>();
        Ensure<SanctuaryScribe>();Ensure<SanctuarySentinel>();Ensure<SanctuarySteward>();
    }

    private int _sealHint;
    private void UpdateSeal(Player player)
    {
        Point p=player.Center.ToTileCoordinates();
        // Keep gates open while someone is within their threshold, so a change
        // in alignment never entombs them inside the upper sanctuary.
        bool inside=p.X>=413&&p.X<525&&player.position.Y<182*16f;
        bool eligible=SanctuaryAccess.Preview || player.GetModPlayer<RighteousnessPlayer>().Phase>=AlignmentPhase.Exalted;
        SanctuaryWorldBuilder.SetUpperGates(eligible||inside);
        if(_sealHint>0)_sealHint--;
        if(!inside && !eligible && player.controlUp && p.Y<=187 && _sealHint==0)
        {
            Main.NewText("Высшее святилище закрыто. Нужен ранг «Вознесённый» (Exalted).",Color.LightGoldenrodYellow);
            _sealHint=240;
        }
    }

    private static void Ensure<T>() where T:SanctuaryResident
    {
        int type=ModContent.NPCType<T>();
        if(NPC.AnyNPCs(type))return;
        Point home=ModContent.GetInstance<T>().Home;
        NPC.NewNPC(new EntitySource_Misc("AzureSanctuary"),home.X*16+8,home.Y*16,type);
    }
}

public sealed class SanctuarySpawnGuard : GlobalNPC
{
    public override void EditSpawnRate(Player player,ref int spawnRate,ref int maxSpawns)
    {
        if(!SanctuaryAccess.Active)return;
        spawnRate=int.MaxValue/4;maxSpawns=0;
    }
    public override void EditSpawnPool(System.Collections.Generic.IDictionary<int,float> pool,NPCSpawnInfo spawnInfo)
    {
        if(SanctuaryAccess.Active)pool.Clear();
    }
}

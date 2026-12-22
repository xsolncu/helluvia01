using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

public abstract class SanctuaryResident : ModNPC
{
    protected abstract int Station {get;}
    internal Point Home=>SanctuaryLayout.Stations[Station];
    protected abstract string Sprite {get;}
    public override string Texture=>SanctuaryMaterialArt.AssetRoot+Sprite;
    public override void SetStaticDefaults(){Main.npcFrameCount[Type]=1;}
    public override void SetDefaults()
    {
        NPC.scale=1f;NPC.width=24;NPC.height=46;NPC.friendly=true;NPC.townNPC=false;NPC.aiStyle=-1;
        NPC.damage=0;NPC.defense=80;NPC.lifeMax=500;NPC.knockBackResist=0;
        NPC.noGravity=true;NPC.noTileCollide=true;NPC.dontTakeDamage=true;
    }
    public override bool CanChat()=>SanctuaryAccess.Active;
    public override bool CheckActive()=>false;
    public override void AI()
    {
        if(!SanctuaryAccess.Active){NPC.active=false;return;}
        Point p=Home;
        NPC.Bottom=new Vector2(p.X*16+8,p.Y*16);
        NPC.velocity=Vector2.Zero;
        NPC.direction=NPC.spriteDirection=Main.LocalPlayer.Center.X<NPC.Center.X?-1:1;
    }
    protected static RighteousnessPlayer Alignment=>Main.LocalPlayer.GetModPlayer<RighteousnessPlayer>();
    protected static void Say(string text)=>Main.npcChatText=text;
}

public sealed class SanctuaryGatekeeper : SanctuaryResident
{
    protected override int Station=>0;
    protected override string Sprite=>"Gatekeeper";
    public override string GetChat()=>Alignment.IsCorrupted?
        "The passage was earned, not absolution. You may walk our halls. The upper sanctum is still forbidden.":
        "Welcome to the Azure Sanctuary. Hold UP in a light column to rise. Hold DOWN to descend. The western halls preserve knowledge; the eastern halls house the Order.";
    public override void SetChatButtons(ref string button,ref string button2){button="Return to the world";button2="Directions";}
    public override void OnChatButtonClicked(bool firstButton,ref string shopName)
    {
        if(firstButton)SanctuaryAccess.Exit();
        else Say("The lower western corridor leads to purification. The eastern corridor leads to the training chamber. Ride the central beam up to the altar.");
    }
}
public sealed class SanctuaryArchivist : SanctuaryResident
{
    protected override int Station=>1;
    protected override string Sprite=>"Archivist";
    public override string GetChat()=>"Every covenant leaves a trace. We keep the records, not the verdicts.";
    public override void SetChatButtons(ref string button,ref string button2){button="Read my record";button2="";}
    public override void OnChatButtonClicked(bool firstButton,ref string shopName)
    {
        var rp=Alignment;
        Say($"Alignment: {rp.Phase} ({rp.Value:0.0}). Drift: {rp.LastDriftPerInterval:+0.00;-0.00;0.00} / 5 s. Offerings: {rp.TotalSanctuaryOfferings}.");
    }
}
public sealed class SanctuaryQuartermaster : SanctuaryResident
{
    protected override int Station=>2;
    protected override string Sprite=>"Quartermaster";
    public override string GetChat()=>"The armory serves the Order. Even a guest may purchase ordinary supplies.";
    public override void SetChatButtons(ref string button,ref string button2){button="Supplies";button2="";}
    public override void AddShops()
    {
        new NPCShop(Type,"Supplies").Add(ItemID.HealingPotion).Add(ItemID.ManaPotion)
            .Add(ItemID.RecallPotion).Add(ItemID.Torch).Register();
    }
    public override void OnChatButtonClicked(bool firstButton,ref string shopName){if(firstButton)shopName="Supplies";}
}
public sealed class SanctuaryCustodian : SanctuaryResident
{
    protected override int Station=>3;
    protected override string Sprite=>"Custodian";
    public override string GetChat()=>"Bring a consecratable relic. The ritual accepts only objects recognized as Sanctuary Offerings.";
    public override void SetChatButtons(ref string button,ref string button2){button="Offer held item";button2="";}
    public override void OnChatButtonClicked(bool firstButton,ref string shopName)
    {
        if(!firstButton)return;
        Item item=Main.LocalPlayer.HeldItem;
        if(item.ModItem is not ISanctuaryOfferingItem){Say("This object is not a Sanctuary Offering.");return;}
        string name=item.Name;
        if(Alignment.TrySubmitSanctuaryOffering(item))Say($"Accepted: {name}. Your alignment is now {Alignment.Value:0.0}.");
    }
}
public sealed class SanctuaryPrelate : SanctuaryResident
{
    protected override int Station=>4;
    protected override string Sprite=>"Prelate";
    public override string GetChat()=>"Here the light is unbound. The Exalted enter not as visitors, but as witnesses.";
}
public sealed class SanctuaryInstructor : SanctuaryResident
{
    protected override int Station=>5;
    protected override string Sprite=>"Instructor";
    public override string GetChat()=>"This is the eastern proving ground. The formal trials have not yet been consecrated.";
}
public sealed class SanctuaryAcolyte : SanctuaryResident
{
    protected override int Station=>6;
    protected override string Sprite=>"Acolyte";
    public override string GetChat()=>"The central altar binds this sanctuary together. The upper wings are reached by either marble stairway.";
    public override void SetChatButtons(ref string button,ref string button2){button="Offer held item";button2="";}
    public override void OnChatButtonClicked(bool firstButton,ref string shopName)
    {
        if(!firstButton)return;
        Item item=Main.LocalPlayer.HeldItem;
        if(item.ModItem is not ISanctuaryOfferingItem){Say("The altar recognizes no offering in your hand.");return;}
        string name=item.Name;
        if(Alignment.TrySubmitSanctuaryOffering(item))Say($"Accepted: {name}. Your alignment is now {Alignment.Value:0.0}.");
    }
}

public sealed class SanctuaryHospitaler : SanctuaryResident
{
    protected override int Station=>7;
    protected override string Sprite=>"Hospitaler";
    public override string GetChat()=>"The western wing is where the Order rests. Even the most vigilant must sleep.";
}
public sealed class SanctuaryWatchCaptain : SanctuaryResident
{
    protected override int Station=>8;
    protected override string Sprite=>"WatchCaptain";
    public override string GetChat()=>"The eastern wing houses the watch. Our armor is maintained below, and our trials are held beneath the armory.";
}

public sealed class SanctuaryScribe : SanctuaryResident
{
    protected override int Station=>9;
    protected override string Sprite=>"Scribe";
    public override string GetChat()=>"The records are kept beneath the western living quarters.";
}
public sealed class SanctuarySentinel : SanctuaryResident
{
    protected override int Station=>10;
    protected override string Sprite=>"Sentinel";
    public override string GetChat()=>"The barracks lie to the east. Take the eastern descent for the armory.";
}
public sealed class SanctuarySteward : SanctuaryResident
{
    protected override int Station=>11;
    protected override string Sprite=>"Steward";
    public override string GetChat()=>"Follow the lower corridor west to the cleansing fonts.";
}

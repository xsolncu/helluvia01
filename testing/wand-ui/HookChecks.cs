using System;
using System.IO;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria.UI;
using helluvia01.Content.Mechanics.TinkerWands.UI;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Items.Wands;
using helluvia01.Content.Mechanics.TinkerWands.Data;

class HookChecks
{
    class Sealable : CrackedMinesWand { public override int ChassisType => ItemID.CopperBar; }
    const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    // Attach the same two references the loader sets when constructing an item instance.
    // Vanilla IDs let headless hook tests avoid starting mod content discovery.
    internal static T Attach<T>(T value, int id) where T : ModItem
    {
        var item = new Item { type = id, stack = 1 };
        typeof(Item).GetProperty("ModItem", Instance).SetValue(item, value);
        for (var t = typeof(ModItem); t != null; t = t.BaseType)
            foreach (var f in t.GetFields(Instance | BindingFlags.DeclaredOnly))
                if (f.FieldType == typeof(Item)) f.SetValue(value, item);
        Check(ReferenceEquals(value.Item, item), "loader entity not attached");
        return value;
    }
    static void Main(string[] args)
    {
        typeof(Terraria.Program).GetField("SavePath", BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, args[0]);
        Terraria.Main.dedServ = true;
        typeof(TagSerializer).GetMethod("Register", Instance).Invoke(new BoolTagSerializer(), null);
        if (args.Length >= 2 && args[1] == "--gameplay")
        {
            GameplayChecks.Run(args.Length > 2 ? args[2] : null);
            return;
        }
        if (args.Length >= 2 && args[1] == "--extended")
        {
            ExtendedChecks.Run(args.Length > 2 ? args[2] : null);
            return;
        }
        var wand = Attach(new CrackedMinesWand(), ItemID.WandofSparking);
        var player = new Player { active = true };
        player.inventory[2] = wand.Item;
        var card = Attach(new NoitaSpellItem(SpellId.SparkBolt), ItemID.Gel);
        wand.EnsureInitialized();
        wand.SpellSlots[0] = card.Item;
        wand.RebuildEngine();
        Check(wand.Engine.TryCast(out _), "fixture cast failed");
        float mana = wand.Engine.CurrentMana;
        int cooldown = wand.Engine.CooldownTicks;
        Check(mana < wand.BaseStats.ManaMax && cooldown > 0, "fixture did not drain resources");
        wand.RebuildEngine();
        Check(wand.Engine.CurrentMana == mana && wand.Engine.CooldownTicks == cooldown, "edit refilled resources");
        var clone = (NoitaWandBase)wand.Clone(new Item());
        Check(clone.Engine.CurrentMana == mana && clone.Engine.CooldownTicks == cooldown, "clone refilled resources");
        Check(!ReferenceEquals(wand.Engine, clone.Engine) && !ReferenceEquals(wand.SpellSlots[0], clone.SpellSlots[0]), "clone aliases mutable state");

        // Empty (but spent) wand: no registry needed to round-trip air through real ItemIO.
        wand.SpellSlots[0] = new Item(); wand.RebuildEngine();
        var copy = Attach(new CrackedMinesWand(), ItemID.WandofSparking);
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true)) wand.NetSend(writer);
        bytes.Position = 0;
        using (var reader = new BinaryReader(bytes)) copy.NetReceive(reader);
        Check(copy.Engine.CurrentMana == mana && copy.Engine.CooldownTicks == cooldown, "network refilled resources");
        var tag = new TagCompound(); wand.SaveData(tag); copy.LoadData(tag);
        Check(copy.Engine.CurrentMana == mana && copy.Engine.CooldownTicks == cooldown, "save refilled resources");
        copy.LoadData(new TagCompound());
        Check(copy.Engine.CurrentMana == copy.BaseStats.ManaMax && copy.Engine.CooldownTicks == 0, "old save was penalized");
        var owns = typeof(NoitaWandBase).GetMethod("IsOwnedBy");
        Check((bool)owns.Invoke(wand, new object[]{player}), "owned wand rejected");
        player.inventory[2] = copy.Item;
        Check(!(bool)owns.Invoke(wand, new object[]{player}), "stale same-type wand accepted");
        player.dead = true;
        Check(!(bool)owns.Invoke(copy, new object[]{player}), "dead player could edit");
        player.dead = false;
        player.whoAmI = Terraria.Main.myPlayer = 0;
        Terraria.Main.player[0] = player;
        Terraria.Main.playerInventory = true;
        Terraria.Main.showItemText = false;
        Terraria.Main.guideItem = new Item();
        Terraria.Main.availableRecipe = new int[1];
        Terraria.Main.availableRecipeY = new float[1];
        Recipe.maxRecipes = 0;

        var loaded = Attach(new Sealable(), ItemID.WandofSparking);
        var empty = Attach(new Sealable(), ItemID.WandofSparking);
        loaded.EnsureInitialized(); empty.EnsureInitialized();
        player.inventory[2] = loaded.Item; player.inventory[3] = empty.Item;
        loaded.SpellSlots[0] = new Item(ItemID.Gel, 3);
        Check(!loaded.TrySealChassis(player) && loaded.SpellSlots[0].stack == 3, "loaded wand sealed despite empty duplicate");
        empty.Item.favorited = true;
        Check(!empty.TrySealChassis(player), "favorited chassis sealed");
        empty.Item.favorited = false;
        Check(empty.TrySealChassis(player) && player.inventory[3].type == ItemID.CopperBar, "empty chassis did not replace the inspected slot");
        Check(ReferenceEquals(loaded.Item, player.inventory[2]) && loaded.SpellSlots[0].stack == 3, "sealing selected another wand");
        var state = new WandTinkerState();
        typeof(WandTinkerState).GetProperty("ActiveWand", Instance).SetValue(state, loaded);
        var click = new WandSpellSlotElement(state, 0);
        Terraria.Main.keyState = new KeyboardState(Keys.RightShift);
        for (int i=0;i<58;i++) if (i != 2) player.inventory[i] = new Item(ItemID.StoneBlock, 9999);
        click.LeftClick(null);
        Check(loaded.SpellSlots[0].stack == 3, "full inventory ejection lost cards");
        player.inventory[0] = new Item();
        click.LeftClick(null);
        Check(loaded.SpellSlots[0].IsAir && player.inventory[0].type == ItemID.Gel && player.inventory[0].stack == 3, "shift-eject did not move exact stack into inventory");
        typeof(WandTinkerUISystem).GetField("_state", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, state);
        typeof(WandTinkerState).GetField("_closeButtonRect", Instance).SetValue(state, new Rectangle(500,10,24,22));
        state.LeftClick(new UIMouseEvent(state, new Vector2(507, 15)));
        Check(state.ActiveWand == null, "X did not unbind the active wand");
        Console.WriteLine("PASS: close button unbinds the active wand");
        Console.WriteLine("PASS: mixed chassis selection, favorite guard, full inventory ejection and transfer");
        Console.WriteLine("PASS: edit, independent clone, net/save resource round-trip, legacy defaults, stale/dead ownership");
    }
}

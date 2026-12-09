#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Configs;
using helluvia01.Content.Items.Accessories;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent.ItemDropRules;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics;

public sealed class ChallengePlayer : ModPlayer
{
    public Guid CharacterId { get; private set; } = Guid.Empty;
    public bool ReceivedStartingOmen { get; private set; }
    public ChallengeAccessoryProfile? ActiveProfile { get; set; }
    public bool HasBoundOmen { get; private set; }
    public int BoundSlot { get; private set; } = -1;
    public bool BoundIsModded { get; private set; }

    public bool SpelunkerEnabled { get; set; } = true;
    public bool HunterEnabled { get; set; } = true;
    public const int MaxEyeTrailPoints = 18;
    public readonly List<Vector2> EyeTrailWorldPoints = new(MaxEyeTrailPoints);
    public readonly List<OmenRuneParticle> ActiveRunes = new(8);
    private int _runeSpawnCooldown;
    public bool IsSlotLockedByOmen(int slot, bool modded) =>
        HasBoundOmen && BoundSlot == slot && BoundIsModded == modded;

    public override void Initialize()
    {
        if (CharacterId == Guid.Empty)
            CharacterId = Guid.NewGuid();
    }

    public override void SaveData(TagCompound tag)
    {
        tag["CharacterId"] = CharacterId.ToByteArray();
        tag["ReceivedStartingOmen"] = ReceivedStartingOmen;
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.TryGet("CharacterId", out byte[] bytes) && bytes.Length == 16)
            CharacterId = new Guid(bytes);
        else
            CharacterId = Guid.NewGuid();

        ReceivedStartingOmen = tag.GetBool("ReceivedStartingOmen");
    }

    public override IEnumerable<Item> AddStartingItems(bool mediumCoreDeath)
    {
        if (mediumCoreDeath || ReceivedStartingOmen)
            return [];

        if (CharacterId == Guid.Empty)
            CharacterId = Guid.NewGuid();

        var item = new Item();
        item.SetDefaults(ModContent.ItemType<SacredOmen>());
        if (item.ModItem is SacredOmen omen)
            omen.OwnerId = CharacterId;

        ReceivedStartingOmen = true;
        return [item];
    }

    public override void ResetEffects()
    {
        ActiveProfile = null;
        EnforceBoundOmenSlot();
    }

    public override void PostUpdate()
    {
        if (Main.dedServ)
            return;

        // 1. Обновление рун
        for (int i = ActiveRunes.Count - 1; i >= 0; i--)
        {
            OmenRuneParticle rune = ActiveRunes[i];
            rune.Age++;
            rune.Offset += rune.Velocity;

            if (rune.Age >= rune.MaxAge)
                ActiveRunes.RemoveAt(i);
            else
                ActiveRunes[i] = rune;
        }

        bool auraEnabled = ActiveProfile != null
            && !Player.dead
            && ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura;

        if (auraEnabled)
        {
            if (_runeSpawnCooldown > 0)
            {
                _runeSpawnCooldown--;
            }
            else
            {
                _runeSpawnCooldown = Main.rand.Next(60, 115);
                float side = Main.rand.NextBool() ? 1f : -1f;
                ActiveRunes.Add(new OmenRuneParticle
                {
                    Offset = new Vector2(side * Main.rand.NextFloat(16f, 30f), Main.rand.NextFloat(-28f, 14f)),
                    Velocity = new Vector2(side * 0.06f, -0.24f * Player.gravDir),
                    Variant = Main.rand.Next(6),
                    Age = 0,
                    MaxAge = 60,
                    Scale = Main.rand.NextFloat(0.75f, 0.95f),
                    Rotation = Main.rand.NextFloat(-0.14f, 0.14f),
                    GoldTint = Main.rand.NextBool()
                });
            }
        }

        // 2. Ежетиковое обновление истории глаза (без блокировки таймером рун)
        if (!auraEnabled || Player.invis)
        {
            EyeTrailWorldPoints.Clear();
            return;
        }

        Vector2 currentEye = GetWorldEyePosition();

        if (EyeTrailWorldPoints.Count > 0 && Vector2.DistanceSquared(EyeTrailWorldPoints[0], currentEye) > 160f * 160f)
            EyeTrailWorldPoints.Clear();

        bool isMoving = Player.velocity.LengthSquared() > 0.08f
            || (EyeTrailWorldPoints.Count > 0 && Vector2.DistanceSquared(EyeTrailWorldPoints[0], currentEye) > 0.25f);

        if (isMoving)
        {
            EyeTrailWorldPoints.Insert(0, currentEye);
            if (EyeTrailWorldPoints.Count > MaxEyeTrailPoints)
                EyeTrailWorldPoints.RemoveAt(EyeTrailWorldPoints.Count - 1);
        }
        else if (EyeTrailWorldPoints.Count > 0)
        {
            EyeTrailWorldPoints.RemoveAt(EyeTrailWorldPoints.Count - 1);
            if (EyeTrailWorldPoints.Count > 0)
                EyeTrailWorldPoints[0] = currentEye;
        }
    }

    private void PurgeUnequippedOmen()
    {
        int omenType = ModContent.ItemType<SacredOmen>();

        void ClearContainer(Item[] container)
        {
            for (int i = 0; i < container.Length; i++)
            {
                if (!container[i].IsAir && container[i].type == omenType)
                {
                    container[i].TurnToAir();
                    SpawnBurnFeedback();
                }
            }
        }

        ClearContainer(Player.inventory);
        ClearContainer(Player.bank.item);
        ClearContainer(Player.bank2.item);
        ClearContainer(Player.bank3.item);
        ClearContainer(Player.bank4.item);

        if (!Player.trashItem.IsAir && Player.trashItem.type == omenType)
        {
            Player.trashItem.TurnToAir();
            SpawnBurnFeedback();
        }

        if (!Main.mouseItem.IsAir && Main.mouseItem.type == omenType)
        {
            Main.mouseItem.TurnToAir();
            SpawnBurnFeedback();
        }
    }

    private void SpawnBurnFeedback()
    {
        CombatText.NewText(Player.Hitbox, new Color(235, 195, 110), "The Sacred Omen turned to ash...", dramatic: true);
        for (int i = 0; i < 20; i++)
        {
            Dust d = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.CrimsonTorch, Scale: 1.5f);
            d.noGravity = true;
            d.velocity *= 2.2f;
        }
    }

    public override void PostUpdateEquips()
    {
        if (ActiveProfile is not { } cfg)
            return;

        // 1. Жёсткие ограничения (поверх всех аксессуаров, брони и баффов)
        Player.statLifeMax2 = cfg.FixedMaxLife;
        if (Player.statLife > cfg.FixedMaxLife)
            Player.statLife = cfg.FixedMaxLife;

        if (cfg.ForceZeroDefense)
            Player.statDefense *= 0;

        if (cfg.ForceZeroEndurance)
            Player.endurance = 0f;

        if (cfg.DisableDodgesAndSecondChance)
        {
            Player.blackBelt = false;
            Player.brainOfConfusionItem = null;
            Player.shadowDodge = false;
            Player.hasPaladinShield = false;
        }

        // 2. Боевые бонусы
        Player.GetDamage(DamageClass.Generic) += cfg.DamageBonus;
        Player.GetAttackSpeed(DamageClass.Generic) += cfg.AttackSpeedBonus;
        Player.GetCritChance(DamageClass.Generic) += cfg.CritBonus;

        // 3. Копание (+200% без поломки анимации) и стройка
        Player.pickSpeed *= cfg.MiningSpeedMultiplier;
        Player.tileSpeed += cfg.BuildSpeedBonus;
        Player.wallSpeed += cfg.BuildSpeedBonus;
        Player.blockRange += cfg.ExtraTileReach;
        Player.tileRangeX += cfg.ExtraTileReach;
        Player.tileRangeY += cfg.ExtraTileReach;

        // 4. Мобильность и выживание в среде
        if (cfg.FullAquaticMobility)
        {
            Player.ignoreWater = true;
            Player.accFlipper = true;
            Player.gills = true;
        }

        if (cfg.FireAndHeatImmunity)
        {
            Player.fireWalk = true;
            Player.lavaImmune = true;
            Player.buffImmune[BuffID.OnFire] = true;
            Player.buffImmune[BuffID.OnFire3] = true;
            Player.buffImmune[BuffID.Burning] = true;
        }

        if (cfg.NoFallDamage)
            Player.noFallDmg = true;

        // 5. Анти-рутина (подсветка, магнит лута и защита от контроля)
        if (cfg.AntiRoutineSenses)
        {
            Player.findTreasure = SpelunkerEnabled;
            Player.detectCreature = HunterEnabled;
            Player.dangerSense = true;

            Vector3 light = (cfg.AuraColor ?? new Color(235, 195, 110)).ToVector3() * 0.75f;
            Lighting.AddLight(Player.Center, light);
        }

        if (cfg.LootMagnetism)
        {
            Player.treasureMagnet = true;
            Player.goldRing = true;
        }

        if (cfg.CrowdControlImmunity)
        {
            Player.noKnockback = true;
            Player.buffImmune[BuffID.Chilled] = true;
            Player.buffImmune[BuffID.Frozen] = true;
            Player.buffImmune[BuffID.Slow] = true;
            Player.buffImmune[BuffID.Webbed] = true;
            Player.buffImmune[BuffID.Stoned] = true;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (ActiveProfile is not { } cfg)
            return;

        float speedMult = 1f + ModContent.GetInstance<ChallengeConfig>().SacredOmenRunSpeedBonusPercent / 100f;
        Player.maxRunSpeed *= speedMult;
        Player.accRunSpeed *= speedMult;

        if (cfg.SnappyMovementControl)
        {
            Player.runAcceleration *= 6.5f;
            Player.runSlowdown *= 14f;

            if (Player.controlLeft == Player.controlRight && Player.dashDelay >= 0)
                Player.velocity.X *= 0.55f;
        }
    }


    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (ActiveProfile is { DisableDodgesAndSecondChance: true })
            return false;

        return base.FreeDodge(info);
    }
    public void BindOmenToCurrentSlot(Item equippedItem)
    {
        if (HasBoundOmen)
            return;

        // 1. Ванильные боевые слоты аксессуаров (индексы 3..9 в Player.armor)
        for (int i = 3; i <= 9; i++)
        {
            if (ReferenceEquals(Player.armor[i], equippedItem))
            {
                HasBoundOmen = true;
                BoundSlot = i;
                BoundIsModded = false;
                return;
            }
        }

        // 2. Модовые слоты аксессуаров
        foreach (ModAccessorySlot slot in ModContent.GetContent<ModAccessorySlot>())
        {
            if (ReferenceEquals(slot.FunctionalItem, equippedItem))
            {
                HasBoundOmen = true;
                BoundSlot = slot.Type;
                BoundIsModded = true;
                return;
            }
        }
    }
    private void EnforceBoundOmenSlot()
    {
        if (!HasBoundOmen || BoundSlot < 0)
            return;

        int omenType = ModContent.ItemType<SacredOmen>();

        if (!BoundIsModded && BoundSlot is >= 3 and <= 9)
        {
            ref Item targetSlot = ref Player.armor[BoundSlot];
            if (targetSlot.type != omenType)
            {
                if (!targetSlot.IsAir)
                    Player.QuickSpawnItem(Player.GetSource_Misc("SacredOmenLock"), targetSlot, targetSlot.stack);

                RemoveStrayOmenCopies(omenType);

                var restored = new Item();
                restored.SetDefaults(omenType);
                if (restored.ModItem is SacredOmen omen)
                    omen.OwnerId = CharacterId;

                targetSlot = restored;
            }
        }
        else if (BoundIsModded)
        {
            foreach (ModAccessorySlot slot in ModContent.GetContent<ModAccessorySlot>())
            {
                if (slot.Type != BoundSlot)
                    continue;

                ModAccessorySlot playerSlot = LoaderManager.Get<AccessorySlotLoader>().Get(BoundSlot, Player);
                if (playerSlot.FunctionalItem.type != omenType)
                {
                    if (!playerSlot.FunctionalItem.IsAir)
                        Player.QuickSpawnItem(Player.GetSource_Misc("SacredOmenLock"), playerSlot.FunctionalItem, playerSlot.FunctionalItem.stack);

                    RemoveStrayOmenCopies(omenType);

                    var restored = new Item();
                    restored.SetDefaults(omenType);
                    if (restored.ModItem is SacredOmen omen)
                        omen.OwnerId = CharacterId;

                    playerSlot.FunctionalItem = restored;
                }
                break;
            }
        }
    }    private void RemoveStrayOmenCopies(int omenType)
    {
        if (Player.whoAmI == Main.myPlayer && !Main.mouseItem.IsAir && Main.mouseItem.type == omenType)
            Main.mouseItem.TurnToAir();

        if (!Player.trashItem.IsAir && Player.trashItem.type == omenType)
            Player.trashItem.TurnToAir();

        for (int i = 0; i < Player.inventory.Length; i++)
        {
            if (!Player.inventory[i].IsAir && Player.inventory[i].type == omenType)
                Player.inventory[i].TurnToAir();
        }
    }
    public override void OnEnterWorld()
    {
        var cfg = ModContent.GetInstance<ChallengeConfig>();
        SpelunkerEnabled = cfg.EnableSpelunkerVision;
        HunterEnabled = cfg.EnableHunterVision;
        ActiveRunes.Clear();
        _runeSpawnCooldown = 45;
        EyeTrailWorldPoints.Clear();
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (ActiveProfile is not { AntiRoutineSenses: true })
            return;

        var cfg = ModContent.GetInstance<ChallengeConfig>();

        if (ChallengeKeybindSystem.ToggleSpelunkerKey is { JustPressed: true })
        {
            SpelunkerEnabled = !SpelunkerEnabled;
            cfg.EnableSpelunkerVision = SpelunkerEnabled;
            NotifyVisionToggle("Spelunker Vision", SpelunkerEnabled, new Color(255, 225, 110));
        }

        if (ChallengeKeybindSystem.ToggleHunterKey is { JustPressed: true })
        {
            HunterEnabled = !HunterEnabled;
            cfg.EnableHunterVision = HunterEnabled;
            NotifyVisionToggle("Hunter Vision", HunterEnabled, new Color(255, 95, 110));
        }
    }

    private void NotifyVisionToggle(string label, bool enabled, Color activeColor)
    {
        SoundEngine.PlaySound(SoundID.MenuTick, Player.Center);
        string state = enabled ? "ON" : "OFF";
        Color color = enabled ? activeColor : new Color(150, 150, 150);
        CombatText.NewText(Player.Hitbox, color, $"{label}: {state}", dramatic: false);
    }
    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (ActiveProfile == null || drawInfo.shadow != 0f || Main.gamePaused)
            return;

        if (!ModContent.GetInstance<ChallengeConfig>().EnableSacredOmenAura)
            return;

        if (Main.rand.NextBool(6))
        {
            int dustType = Main.rand.NextBool(3) ? DustID.GoldFlame : DustID.CrimsonTorch;
            Vector2 spawnPos = Player.Bottom + new Vector2(Main.rand.NextFloat(-14f, 14f), Main.rand.NextFloat(-6f, 0f));
            Dust dust = Dust.NewDustPerfect(
                spawnPos,
                dustType,
                new Vector2(Player.velocity.X * 0.15f, Main.rand.NextFloat(-1.4f, -0.5f)),
                Alpha: 90,
                Scale: Main.rand.NextFloat(0.75f, 1.1f)
            );
            dust.noGravity = true;
            dust.fadeIn = 0.8f;
            drawInfo.DustCache.Add(dust.dustIndex);
        }
    }
    

    public Vector2 GetWorldEyePosition()
    {
        int frameIndex = Player.bodyFrame.Height > 0
            ? Player.bodyFrame.Y / Player.bodyFrame.Height
            : 0;

        float headBobY = frameIndex >= 0 && frameIndex < Main.OffsetsPlayerHeadgear.Length
            ? Main.OffsetsPlayerHeadgear[frameIndex].Y
            : 0f;

        float eyeX = Player.position.X + Player.width * 0.5f + 2f * Player.direction;
        float eyeY = Player.gravDir > 0
            ? Player.position.Y + Player.gfxOffY + 10f + headBobY
            : Player.position.Y + Player.height + Player.gfxOffY - (10f + headBobY);

        return new Vector2(eyeX, eyeY);
    }

public sealed class ChallengeBossSystem : ModSystem
{
    public static bool AnyBossDowned { get; private set; }

    public override void ClearWorld() => AnyBossDowned = false;

    public override void SaveWorldData(TagCompound tag)
    {
        tag["AnyBossDowned"] = AnyBossDowned;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        AnyBossDowned = tag.GetBool("AnyBossDowned") || CheckVanillaBossesDowned();
    }

    public override void PostUpdateWorld()
    {
        if (!AnyBossDowned && CheckVanillaBossesDowned())
            AnyBossDowned = true;
    }
    

    public static void MarkBossDefeated() => AnyBossDowned = true;

    private static bool CheckVanillaBossesDowned() =>
        NPC.downedSlimeKing ||
        NPC.downedBoss1 ||
        NPC.downedBoss2 ||
        NPC.downedBoss3 ||
        NPC.downedQueenBee ||
        NPC.downedDeerclops ||
        Main.hardMode ||
        NPC.downedQueenSlime ||
        NPC.downedMechBossAny ||
        NPC.downedPlantBoss ||
        NPC.downedGolemBoss ||
        NPC.downedFishron ||
        NPC.downedEmpressOfLight ||
        NPC.downedAncientCultist ||
        NPC.downedMoonlord;
    }

    public sealed class ChallengeLootGlobalNPC : GlobalNPC
    {
        internal static bool IsBonusDropRoll;

        public override void OnKill(NPC npc)
        {
            if (npc.boss)
                ChallengeBossSystem.MarkBossDefeated();

            if (npc.friendly || npc.CountsAsACritter || npc.SpawnedFromStatue)
                return;

            ChallengeAccessoryProfile? activeCfg = FindRelevantChallengeProfile(npc);
            if (activeCfg == null)
                return;

            if (activeCfg.MoneyMultiplier > 1f)
                npc.value *= activeCfg.MoneyMultiplier;

            // 2. Множитель ресурсов (300% = 1 базовый ролл + 2 дополнительных ролла)
            if (activeCfg.ExtraResourceRolls > 0 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                Player killer = npc.lastInteraction != 255 && Main.player[npc.lastInteraction].active
                    ? Main.player[npc.lastInteraction]
                    : Main.player[Player.FindClosest(npc.position, npc.width, npc.height)];

                var info = new DropAttemptInfo
                {
                    npc = npc,
                    player = killer,
                    IsExpertMode = Main.expertMode,
                    IsMasterMode = Main.masterMode,
                    IsInSimulation = false,
                    rng = Main.rand
                };

                IsBonusDropRoll = true;
                try
                {
                    for (int r = 0; r < activeCfg.ExtraResourceRolls; r++)
                        Main.ItemDropSolver.TryDropping(info);
                }
                finally
                {
                    IsBonusDropRoll = false;
                }
            }
        }

        private static ChallengeAccessoryProfile? FindRelevantChallengeProfile(NPC npc)
        {
            if (npc.lastInteraction != 255)
            {
                Player p = Main.player[npc.lastInteraction];
                if (p.active && p.GetModPlayer<ChallengePlayer>().ActiveProfile is { } cfg)
                    return cfg;
            }

            int closest = Player.FindClosest(npc.position, npc.width, npc.height);
            if (closest >= 0 && closest < Main.maxPlayers && Main.player[closest].active)
                return Main.player[closest].GetModPlayer<ChallengePlayer>().ActiveProfile;

            return null;
        }
    }

    public sealed class ChallengeBonusLootFilterGlobalItem : GlobalItem
    {
        public override void OnSpawn(Item item, IEntitySource source)
        {
            if (!ChallengeLootGlobalNPC.IsBonusDropRoll)
                return;

            if (ItemID.Sets.BossBag[item.type])
                item.TurnToAir();
        }
    }
    public sealed class ChallengeSlotLockGlobalItem : GlobalItem
    {
        public override bool CanEquipAccessory(Item item, Player player, int slot, bool modded)
        {
            if (item.type != ModContent.ItemType<SacredOmen>() &&
                player.GetModPlayer<ChallengePlayer>().IsSlotLockedByOmen(slot, modded))
            {
                return false;
            }

            return true;
        }
    }
}
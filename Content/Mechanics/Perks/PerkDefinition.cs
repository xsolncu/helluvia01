#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Graphics;
using helluvia01.Content.UI;
using ReLogic.Graphics;

namespace helluvia01.Content.Mechanics.Perks
{

    
    public enum PerkRarity : byte
    {
        Profane = 0,
        Ascendant = 1,
        Cataclysmic = 2,
        Angelic = 3,
        Diabolical = 4
    }

    public abstract class PerkDefinition : ILoadable
    {
        public static (Color primary, Color dark, Color highlight) GetRarityColors(PerkRarity rarity) => rarity switch
        {
            PerkRarity.Profane => (new Color(198, 42, 64), new Color(52, 8, 16), new Color(245, 145, 160)),
            PerkRarity.Ascendant => (new Color(255, 200, 68), new Color(96, 38, 8), new Color(255, 245, 188)),
            PerkRarity.Cataclysmic => (new Color(255, 72, 38), new Color(74, 12, 10), new Color(255, 195, 155)),
            PerkRarity.Angelic => (new Color(115, 226, 255), new Color(12, 32, 68), new Color(242, 248, 255)),
            PerkRarity.Diabolical => (new Color(238, 18, 64), new Color(24, 2, 8), new Color(255, 125, 155)),
            _ => (new Color(198, 42, 64), new Color(52, 8, 16), new Color(245, 145, 160))
        };
        public string Name { get; private set; } = string.Empty;
        public Mod Mod { get; private set; } = null!;
        public string FullName => $"{Mod?.Name ?? "helluvia01"}/{Name}";

        // Декларативные метаданные для UI-карточек и тултипов (на английском языке)
        public virtual string DisplayName => Name;
        public virtual PerkRarity Rarity => PerkRarity.Profane;
        public virtual string FlavorQuote => string.Empty;
        public virtual IReadOnlyList<string> BoonLines => Array.Empty<string>();
        public virtual IReadOnlyList<string> TollLines => Array.Empty<string>();
        public virtual float ModifyUseTimeMultiplier(Player player, Item item, int stacks) => 1f;

        public virtual int MaxStacks => 1;
        public virtual string? IconTexture => null;
        public virtual string? OverheadBuffTexture => null;
        public virtual ScreenDistortionProfile PassiveDistortion => ScreenDistortionProfile.None;

        public virtual void CollectPlayerOverheadIcons(Player player, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries) { }
        public virtual void CollectNpcOverheadIcons(NPC npc, Player localPlayer, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries) { }

        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual bool IsUnlocked(Player player) => true;
        public virtual bool IsCompatibleWith(PerkDefinition other) => true;

        public void Load(Mod mod)
        {
            Mod = mod;
            Name = GetType().Name;
            PerkRegistry.Register(this);
            OnLoad();
        }

        public virtual void Unload() => PerkRegistry.Unregister(this);
        protected virtual void OnLoad() { }

        /// Позволяет перку усиливать визуальную плату в зависимости от стаков или состояния игрока.
        public virtual ScreenDistortionProfile GetDistortion(Player player, int stacks) =>
            stacks > 0 ? PassiveDistortion : ScreenDistortionProfile.None;

        /// Демонстрирует фирменный художественный эффект перка при наведении на его карточку.
        public virtual void PreviewVisual(Player player, int nextRank) { }

        /// Формирует профиль для CustomTooltipRenderer без дублирования логики в UI.
        public virtual TooltipProfile BuildTooltipProfile(int currentStacks, float cardInnerWidth = 274f)
        {
            (Color primary, Color dark, Color highlight) = GetRarityColors(Rarity);

            var entries = new List<TooltipEntry>(BoonLines.Count + TollLines.Count + 4);

            if (MaxStacks > 1)
            {
                int nextRank = Math.Min(currentStacks + 1, MaxStacks);
                entries.Add(new TooltipEntry(
                    TooltipEntryKind.Body,
                    _ => $"Covenant Rank: {nextRank} / {MaxStacks}",
                    new Color(185, 175, 180)
                ));
            }

            if (BoonLines.Count > 0)
            {
                Color boonHeaderCol = Rarity == PerkRarity.Angelic
                    ? new Color(150, 240, 255)
                    : new Color(255, 210, 90);

                entries.Add(new TooltipEntry(
                    TooltipEntryKind.AbilityHeader,
                    _ => Rarity == PerkRarity.Angelic ? "GRACE" : "BOON",
                    boonHeaderCol
                ));

                for (int i = 0; i < BoonLines.Count; i++)
                {
                    string line = BoonLines[i];
                    entries.Add(new TooltipEntry(
                        TooltipEntryKind.Bullet,
                        _ => line,
                        new Color(245, 235, 215)
                    ));
                }
            }

            if (TollLines.Count > 0)
            {
                entries.Add(new TooltipEntry(
                    TooltipEntryKind.AbilityHeader,
                    _ => Rarity == PerkRarity.Diabolical ? "CALAMITY TOLL" : "BLOOD TOLL",
                    new Color(235, 50, 75)
                ));

                for (int i = 0; i < TollLines.Count; i++)
                {
                    string line = TollLines[i];
                    entries.Add(new TooltipEntry(
                        TooltipEntryKind.Bullet,
                        _ => line,
                        new Color(235, 145, 155)
                    ));
                }
            }
            PerkPlayer? localPerkPlayer = (!Main.dedServ && Main.LocalPlayer is { active: true } lp && lp.TryGetModPlayer(out PerkPlayer pp))
                ? pp
                : null;

            if (localPerkPlayer != null)
            {
                IReadOnlyList<HereticCovenantDefinition> covenants = HereticCovenantRegistry.All;
                for (int c = 0; c < covenants.Count; c++)
                {
                    HereticCovenantDefinition cov = covenants[c];
                    IReadOnlyList<string> reqs = cov.RequiredPerkNames;

                    bool containsSelf = false;
                    bool hasPartner = false;
                    for (int r = 0; r < reqs.Count; r++)
                    {
                        if (reqs[r] == Name)
                            containsSelf = true;
                        else if (localPerkPlayer.GetStacks(reqs[r]) > 0)
                            hasPartner = true;
                    }

                    if (!containsSelf)
                        continue;

                    bool awakened = localPerkPlayer.HasHereticCovenant(cov.Name);
                    if (!awakened && !hasPartner)
                        continue;

                    Color hereticHeaderCol = new(255, 148, 56);
                    string headerLabel = awakened
                        ? $"HERETIC COVENANT: {cov.DisplayName.ToUpperInvariant()}"
                        : $"HERETIC SYNERGY: {cov.DisplayName.ToUpperInvariant()}";

                    entries.Add(new TooltipEntry(
                        TooltipEntryKind.AbilityHeader,
                        _ => headerLabel,
                        hereticHeaderCol
                    ));

                    if (!string.IsNullOrWhiteSpace(cov.Summary))
                    {
                        string summaryText = cov.Summary;
                        entries.Add(new TooltipEntry(
                            TooltipEntryKind.Bullet,
                            _ => summaryText,
                            new Color(255, 224, 175)
                        ));
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(FlavorQuote))
            {
                string quote = FlavorQuote;
                entries.Add(new TooltipEntry(
                    TooltipEntryKind.Quote,
                    _ => quote,
                    new Color(165, 150, 160)
                ));
            }

            float spinSpeed = Rarity switch
            {
                PerkRarity.Diabolical => 0.55f,
                PerkRarity.Cataclysmic => 0.35f,
                PerkRarity.Angelic => 0.24f,
                _ => 0.18f
            };

            int emberCount = Rarity switch
            {
                PerkRarity.Diabolical => 20,
                PerkRarity.Cataclysmic => 14,
                PerkRarity.Angelic => 12,
                PerkRarity.Ascendant => 10,
                _ => 6
            };

            ReLogic.Graphics.DynamicSpriteFont? gothicFont = Rarity == PerkRarity.Diabolical
                ? CustomFontLoader.GetDiabolicalFont()
                : null;

            return new TooltipProfile(
                PrimaryColor: primary,
                DarkColor: dark,
                HighlightColor: highlight,
                UseCustomCard: true,
                ShowDivider: true,
                DividerWidth: cardInnerWidth,
                ShowRuneWatermark: true,
                WatermarkSpinSpeed: spinSpeed,
                ShowCornerFlares: true,
                AbilityCardHighlight: true,
                EmberCount: emberCount,
                ShowTitleLightning: Rarity is PerkRarity.Cataclysmic or PerkRarity.Diabolical,
                Entries: entries,
                IsDiabolicalCard: Rarity == PerkRarity.Diabolical,
                CustomTitleFont: gothicFont
            );
        }

        public virtual void UpdatePassive(Player player, int stacks) { }
        public virtual void PostUpdateEquips(Player player, int stacks) { }
        public virtual void PostUpdate(Player player, int stacks) { }
        public virtual void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks) { }
        public virtual void ModifyIncomingDamage(Player player, ref Player.HurtModifiers modifiers, int stacks) { }
        public virtual void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks) { }
        public virtual void OnHurt(Player player, Player.HurtInfo info, int stacks) { }
        public virtual void ModifyHealLife(Player player, Item item, bool quickHeal, ref int healValue, int stacks) { }
        public virtual bool PreKill(Player player, PerkPlayer perkPlayer, double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource, int stacks) => true;
    }

    public static class PerkRegistry
    {
        private static readonly Dictionary<string, PerkDefinition> _byName = new();
        private static readonly List<PerkDefinition> _all = new();

        public static IReadOnlyList<PerkDefinition> All => _all;

        internal static void Register(PerkDefinition perk)
        {
            if (_byName.ContainsKey(perk.Name))
                return;

            _byName[perk.Name] = perk;
            _all.Add(perk);
        }

        internal static void Unregister(PerkDefinition perk)
        {
            if (_byName.Remove(perk.Name))
                _all.Remove(perk);
        }

        public static bool TryGet(string name, out PerkDefinition? perk) => _byName.TryGetValue(name, out perk);

        public static List<PerkDefinition> RollChoices(PerkPlayer player, int count = 3)
        {
            var candidates = new List<PerkDefinition>(_all.Count);
            for (int i = 0; i < _all.Count; i++)
            {
                PerkDefinition p = _all[i];
                if (!p.IsUnlocked(player.Player)) continue;
                if (player.GetStacks(p.Name) < p.MaxStacks)
                    candidates.Add(p);
            }

            var result = new List<PerkDefinition>(count);
            while (candidates.Count > 0 && result.Count < count)
            {
                int idx = Main.rand.Next(candidates.Count);
                PerkDefinition picked = candidates[idx];
                candidates.RemoveAt(idx);

                bool compatible = true;
                for (int j = 0; j < result.Count; j++)
                {
                    if (!result[j].IsCompatibleWith(picked) || !picked.IsCompatibleWith(result[j]))
                    {
                        compatible = false;
                        break;
                    }
                }

                if (compatible)
                    result.Add(picked);
            }

            return result;
        }
    }

    public sealed class PerkPlayer : ModPlayer, IPlayerOverheadIconSource, INpcOverheadIconSource
    {
        private readonly Dictionary<string, int> _stacks = new();
        private readonly Dictionary<string, int> _hitCounters = new();
        private readonly List<PerkDefinition> _pendingChoices = new(3);
        private readonly HashSet<string> _activeHereticCovenants = new();
        private readonly HashSet<string> _announcedHereticCovenants = new();

        public bool HasHereticCovenant<T>() where T : HereticCovenantDefinition =>
            _activeHereticCovenants.Contains(typeof(T).Name);

        public bool HasHereticCovenant(string name) =>
            _activeHereticCovenants.Contains(name);

        public int BloodShieldHp { get; set; }
        public int BloodShieldCooldown { get; set; }

        // Состояние для Diabolical и Angelic механик
        public DiabolicalChaosProfile? ActiveDiabolicalProfile { get; set; }
        public DiabolicalMirrorProfile? ActiveMirrorProfile { get; set; }
        public readonly SkillCheckWheel LastChanceWheel = new();
        public int LastChanceCooldownTicks { get; set; }
        public int LastChanceCooldownMaxTicks { get; set; } = 18000;
        public override void PostUpdateEquips()
        {
            foreach (var pair in _stacks)
            {
                if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.PostUpdateEquips(Player, pair.Value);
            }
            foreach (string covName in _activeHereticCovenants)
        {
            if (HereticCovenantRegistry.TryGet(covName, out var cov) && cov != null)
                cov.PostUpdateEquips(Player, this);
        }
        }


        public int IncrementHitCounter(string perkName)
        {
            int next = _hitCounters.TryGetValue(perkName, out int cur) ? cur + 1 : 1;
            _hitCounters[perkName] = next;
            return next;
        }

        public IReadOnlyDictionary<string, int> ActiveStacks => _stacks;
        public IReadOnlyList<PerkDefinition> PendingChoices => _pendingChoices;
        public bool HasPendingSelection => _pendingChoices.Count > 0;

        public int GetStacks(string perkName) =>
            _stacks.TryGetValue(perkName, out int count) ? count : 0;

        public void CollectPlayerIcons(Player player, List<OverheadIconEntry> entries)
        {
            foreach (var pair in _stacks)
            {
                if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.CollectPlayerOverheadIcons(player, this, pair.Value, entries);
            }
        }

        public void CollectNpcIcons(NPC npc, List<OverheadIconEntry> entries)
        {
            foreach (var pair in _stacks)
            {
                if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.CollectNpcOverheadIcons(npc, Player, this, pair.Value, entries);
            }
        }

        public bool TryGrantPerk(PerkDefinition? perk)
        {
            if (perk == null || !perk.IsUnlocked(Player))
                return false;

            int current = GetStacks(perk.Name);
            if (current >= perk.MaxStacks)
                return false;

            _stacks[perk.Name] = current + 1;
            return true;
        }

        public bool TryRemovePerk(PerkDefinition? perk)
        {
            if (perk == null)
                return false;

            int current = GetStacks(perk.Name);
            if (current <= 0)
                return false;

            if (current == 1)
            {
                _stacks.Remove(perk.Name);
                _hitCounters.Remove(perk.Name);
            }
            else
            {
                _stacks[perk.Name] = current - 1;
            }

            return true;
        }

        public bool OpenSelection(int count = 3)
        {
            if (_pendingChoices.Count > 0)
                return true;

            List<PerkDefinition> rolled = PerkRegistry.RollChoices(this, count);
            if (rolled.Count == 0)
                return false;

            _pendingChoices.AddRange(rolled);
            return true;
        }

        public bool ConfirmChoice(int index)
        {
            if (index < 0 || index >= _pendingChoices.Count)
                return false;

            PerkDefinition chosen = _pendingChoices[index];
            bool granted = TryGrantPerk(chosen);
            _pendingChoices.Clear();

            if (granted && !Main.dedServ && Main.myPlayer == Player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: 0.45f, radius: 0.85f, decay: 0.14f);
            }

            return granted;
        }

        public void ClearPerks()
        {
            _stacks.Clear();
            _hitCounters.Clear();
            _pendingChoices.Clear();
            BloodShieldHp = 0;
            BloodShieldCooldown = 0;
            ActiveDiabolicalProfile = null;
            ActiveMirrorProfile = null;
            LastChanceWheel.Cancel();
            _activeHereticCovenants.Clear();
            _announcedHereticCovenants.Clear();
            LastChanceCooldownTicks = 0;
        }

        public override void ResetEffects()
        {
            ActiveDiabolicalProfile = null;
            ActiveMirrorProfile = null;

            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.UpdatePassive(Player, pair.Value);
            }
            _activeHereticCovenants.Clear();
        var allCovenants = HereticCovenantRegistry.All;
        for (int i = 0; i < allCovenants.Count; i++)
        {
            HereticCovenantDefinition cov = allCovenants[i];
            if (!cov.IsSatisfied(this))
                continue;

            _activeHereticCovenants.Add(cov.Name);
            if (_announcedHereticCovenants.Add(cov.Name))
                cov.OnAwakened(Player, this);

            cov.UpdatePassive(Player, this);
        }
        }

        public override void PostUpdate()
        {
            if (LastChanceCooldownTicks > 0)
                LastChanceCooldownTicks--;

            if (LastChanceWheel.IsActive)
            {
                Player.velocity = Vector2.Zero;
                Player.gravity = 0f;
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.immune = true;
                Player.immuneTime = 2;
                Player.delayUseItem = true;
                LastChanceWheel.Update(Player);
            }

            ScreenDistortionProfile totalDistortion = ScreenDistortionProfile.None;

            foreach (var pair in _stacks)
            {
                if (!PerkRegistry.TryGet(pair.Key, out var perk) || perk == null)
                    continue;

                perk.PostUpdate(Player, pair.Value);

                if (pair.Value > 0)
                {
                    ScreenDistortionProfile d = perk.GetDistortion(Player, pair.Value);
                    totalDistortion = ScreenDistortionProfile.Max(in totalDistortion, in d);
                }
            }
            foreach (string covName in _activeHereticCovenants)
             {
            if (!HereticCovenantRegistry.TryGet(covName, out var cov) || cov == null)
                continue;

            cov.PostUpdate(Player, this);
            ScreenDistortionProfile cd = cov.GetDistortion(Player, this);
            totalDistortion = ScreenDistortionProfile.Max(in totalDistortion, in cd);
             }
            
            if (!Main.dedServ && Main.myPlayer == Player.whoAmI && !totalDistortion.IsEmpty)
            {
                totalDistortion.SubmitTo(Player.MountedCenter);
            }
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource)
        {
            if (LastChanceWheel.IsActive)
            {
                Player.statLife = 1;
                return false;
            }

            foreach (var pair in _stacks)
            {
                if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                {
                    if (!perk.PreKill(Player, this, damage, hitDirection, pvp, ref playSound, ref genGore, ref damageSource, pair.Value))
                        return false;
                }
            }

            return true;
        }

        public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.ModifyWeaponDamage(Player, item, ref damage, pair.Value);
            }
            foreach (string covName in _activeHereticCovenants)
            {
                if (HereticCovenantRegistry.TryGet(covName, out var cov) && cov != null)
                    cov.ModifyWeaponDamage(Player, this, item, ref damage);
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.ModifyIncomingDamage(Player, ref modifiers, pair.Value);
            }
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.OnHurt(Player, info, pair.Value);
            }
        }

        public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.ModifyHealLife(Player, item, quickHeal, ref healValue, pair.Value);
            }
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.OnHitEnemy(Player, target, in hit, damageDone, pair.Value);
            }
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            foreach (var pair in _stacks)
            {
                if (PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                    perk.OnHitEnemy(Player, target, in hit, damageDone, pair.Value);
            }
        }

        public override void SaveData(TagCompound tag)
        {
            var names = new List<string>(_stacks.Count);
            var counts = new List<int>(_stacks.Count);

            foreach (var pair in _stacks)
            {
                if (pair.Value > 0)
                {
                    names.Add(pair.Key);
                    counts.Add(pair.Value);
                }
            }

            tag["PerkNames"] = names;
            tag["PerkStacks"] = counts;
        }

        public override void LoadData(TagCompound tag)
        {
            _stacks.Clear();
            _pendingChoices.Clear();
            _hitCounters.Clear();
            BloodShieldHp = 0;
            BloodShieldCooldown = 0;
            
            ActiveDiabolicalProfile = null;
            ActiveMirrorProfile = null;

            LastChanceWheel.Cancel();
            LastChanceCooldownTicks = 0;

            if (!tag.ContainsKey("PerkNames") || !tag.ContainsKey("PerkStacks"))
                return;

            IList<string> names = tag.GetList<string>("PerkNames");
            IList<int> counts = tag.GetList<int>("PerkStacks");
            int len = Math.Min(names.Count, counts.Count);

            for (int i = 0; i < len; i++)
            {
                if (counts[i] > 0)
                    _stacks[names[i]] = counts[i];
            }
            _activeHereticCovenants.Clear();
            _announcedHereticCovenants.Clear();
            var loadedCovenants = HereticCovenantRegistry.All;
            for (int i = 0; i < loadedCovenants.Count; i++)
            {
                if (loadedCovenants[i].IsSatisfied(this))
                {
                    _activeHereticCovenants.Add(loadedCovenants[i].Name);
                    _announcedHereticCovenants.Add(loadedCovenants[i].Name);
                }
            }
        }
    }
}
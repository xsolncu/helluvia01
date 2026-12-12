#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public abstract class HereticCovenantDefinition : ILoadable
    {
        public virtual string FlavorQuote => string.Empty;
        public string Name { get; private set; } = string.Empty;
        public Mod Mod { get; private set; } = null!;

        public virtual string DisplayName => Name;
        public virtual string Summary => string.Empty;
        public abstract IReadOnlyList<string> RequiredPerkNames { get; }

        public void Load(Mod mod)
        {
            Mod = mod;
            Name = GetType().Name;
            HereticCovenantRegistry.Register(this);
            OnLoad();
        }

        public virtual void Unload() => HereticCovenantRegistry.Unregister(this);
        protected virtual void OnLoad() { }

        public virtual bool IsSatisfied(PerkPlayer perkPlayer)
        {
            var req = RequiredPerkNames;
            if (req.Count == 0)
                return false;

            for (int i = 0; i < req.Count; i++)
            {
                if (perkPlayer.GetStacks(req[i]) <= 0)
                    return false;
            }
            return true;
        }

        public virtual ScreenDistortionProfile GetDistortion(Player player, PerkPlayer perkPlayer) =>
            ScreenDistortionProfile.None;

        public virtual void OnAwakened(Player player, PerkPlayer perkPlayer) { }
        public virtual void UpdatePassive(Player player, PerkPlayer perkPlayer) { }
        public virtual void PostUpdateEquips(Player player, PerkPlayer perkPlayer) { }
        public virtual void PostUpdate(Player player, PerkPlayer perkPlayer) { }
        public virtual void ModifyWeaponDamage(Player player, PerkPlayer perkPlayer, Item item, ref StatModifier damage) { }
        public virtual float ModifyUseTimeMultiplier(Player player, PerkPlayer perkPlayer, Item item) => 1f;
    }

    public static class HereticCovenantRegistry
    {
        private static readonly Dictionary<string, HereticCovenantDefinition> _byName = new();
        private static readonly List<HereticCovenantDefinition> _all = new();

        public static IReadOnlyList<HereticCovenantDefinition> All => _all;

        internal static void Register(HereticCovenantDefinition covenant)
        {
            if (_byName.ContainsKey(covenant.Name))
                return;

            _byName[covenant.Name] = covenant;
            _all.Add(covenant);
        }

        internal static void Unregister(HereticCovenantDefinition covenant)
        {
            if (_byName.Remove(covenant.Name))
                _all.Remove(covenant);
        }

        public static bool TryGet(string name, out HereticCovenantDefinition? covenant) =>
            _byName.TryGetValue(name, out covenant);
    }

    public sealed class BlindingRaptureCovenant : HereticCovenantDefinition
    {
        public const float RaptureChargeThreshold = 0.75f; // Порог включения Экстаза фокуса
        public const float RaptureDamageMultiplier = 1.20f;  // +20% итогового урона сверху
        public const int RaptureArmorPen = 20;               // +20 пробивания брони
        public const float RaptureCritBonus = 10f;           // +10% шанса крита

        private static readonly string[] Required =
        {
            nameof(CataractOfGracePerk),
            nameof(TunnelOfZealotryPerk)
        };

        public override string DisplayName => "Blinding Rapture";

        public override string Summary =>
            "Close-range Zealotry builds 50% faster; above 75% Zealotry near an enemy, grants 1.20x damage, +20 armor penetration, and softens turnaround penalties.";

        public override IReadOnlyList<string> RequiredPerkNames => Required;

        public static bool IsRaptureOverdriveActive(Player player)
        {
            if (!player.TryGetModPlayer(out PerkPlayer pp) || !pp.HasHereticCovenant<BlindingRaptureCovenant>())
                return false;

            bool hasCloseEnemy = player.TryGetModPlayer(out CataractOfGracePlayer cat) && cat.IsInnerRangeActive;
            bool highZeal = player.TryGetModPlayer(out TunnelOfZealotryPlayer zeal) && zeal.ChargeRatio >= RaptureChargeThreshold;
            return hasCloseEnemy && highZeal;
        }

        public override void OnAwakened(Player player, PerkPlayer perkPlayer)
        {
            if (Main.dedServ)
                return;

            if (Main.myPlayer == player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.65f, radius: 0.95f, decay: 0.10f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(255, 195, 75),
                    peakAlpha: 0.28f,
                    fadeInTicks: 3,
                    fadeOutTicks: 22,
                    worldCenter: player.MountedCenter
                );
                CombatText.NewText(player.Hitbox, new Color(255, 215, 95), "HERETIC COVENANT: BLINDING RAPTURE", dramatic: true);
            }

            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.15f, Volume = 0.85f }, player.Center);
        }

        public override ScreenDistortionProfile GetDistortion(Player player, PerkPlayer perkPlayer)
        {
            if (!IsRaptureOverdriveActive(player))
                return ScreenDistortionProfile.None;

            return new ScreenDistortionProfile(
                FocusWarp: 0.18f,
                EdgeDepth: 0.15f
            );
        }

        public override void UpdatePassive(Player player, PerkPlayer perkPlayer)
        {
            if (!IsRaptureOverdriveActive(player))
                return;

            player.GetArmorPenetration(DamageClass.Generic) += RaptureArmorPen;
            player.GetCritChance(DamageClass.Generic) += RaptureCritBonus;
        }

        public override void ModifyWeaponDamage(Player player, PerkPlayer perkPlayer, Item item, ref StatModifier damage)
        {
            if (IsRaptureOverdriveActive(player))
                damage *= RaptureDamageMultiplier;
        }
    }
}
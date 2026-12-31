#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Mechanics.Forging;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

/// <summary>
/// Witchblood — ультра-редкий пояс ведьмы (5 алхимических флаконов из 11):
/// - Каждый дубликат усиливает итоговый эффект этого флакона на +20% (до +80% при 5×);
/// - Полная перековка — Azoth Orb, точечная перековка 1 выбранного слота — Alkahest Orb;
/// - Запечатывание 1 случайного слота (SEALED) — Shatterseal Orb;
/// - Добавление в Избранное защищает пояс от любых сфер ковки.
/// </summary>
public sealed class Witchblood : BaseAccessory, IFracturableItem, IRerollableItem, ISelectiveRerollableItem
{
    private WitchbloodRoll _roll;
    private sbyte _sealedSlot = -1;
    private bool _initialized;
    private TooltipProfile? _cachedTooltip;

    public bool IsFractured => _sealedSlot >= 0 && _sealedSlot < WitchbloodRoll.SlotCount;
    public int SealedSlot => IsFractured ? _sealedSlot : -1;

    public string SelectiveHeaderTitle => "WITCHBLOOD · SELECT 1 VIAL TO REFORGE";

    public override AccessoryProfile Profile => WitchbloodProfile.Default;

    public WitchbloodRoll CurrentRoll
    {
        get
        {
            EnsureInitialized();
            return _roll;
        }
    }

    public override TooltipProfile? Tooltip
    {
        get
        {
            EnsureInitialized();
            return _cachedTooltip ??= BuildTooltipProfile();
        }
    }

    protected override Color? InventoryBloomColor
    {
        get
        {
            EnsureInitialized();
            WitchbloodVialKind dom = _roll.GetDominantVial(out _);
            return WitchbloodCatalog.Get(dom).GlowColor;
        }
    }

    protected override float InventoryBloomIntensity => 0.16f;
    protected override float InventoryBloomSizePx => 44f;
    protected override float GlowPulseSpeed => 3.6f;
    protected override float GlowMinBrightness => 0.84f;

    public void EnsureInitialized()
    {
        if (_initialized)
            return;

        _initialized = true;
        _roll = WitchbloodRoll.CreateRandom(Main.rand);
        _cachedTooltip = null;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 56;
        Item.height = 38;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(platinum: 2, gold: 50);
        EnsureInitialized();
    }

    public override ModItem Clone(Item newEntity)
    {
        EnsureInitialized();
        var clone = (Witchblood)base.Clone(newEntity);
        clone._initialized = true;
        clone._roll = _roll;
        clone._sealedSlot = _sealedSlot;
        clone._cachedTooltip = null;
        return clone;
    }

    public override void SaveData(TagCompound tag)
    {
        EnsureInitialized();
        tag["WitchbloodVialsV1"] = _roll.ToBytes();
        if (IsFractured)
            tag["WitchbloodSealedSlotV1"] = (int)_sealedSlot;
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.TryGet("WitchbloodVialsV1", out byte[] bytes) && bytes is { Length: >= WitchbloodRoll.SlotCount })
        {
            _roll = WitchbloodRoll.FromBytes(bytes);

            int loadedSlot = -1;
            if (tag.TryGet("WitchbloodSealedSlotV1", out int sSlot))
                loadedSlot = sSlot;
            else if (tag.TryGet("WitchbloodFracturedSlotV1", out int legacySlot))
                loadedSlot = legacySlot;

            _sealedSlot = loadedSlot >= 0 && loadedSlot < WitchbloodRoll.SlotCount
                ? (sbyte)loadedSlot
                : (sbyte)-1;

            _initialized = true;
            _cachedTooltip = null;
        }
        else
        {
            _sealedSlot = -1;
            _initialized = false;
            EnsureInitialized();
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        EnsureInitialized();
        byte[] data = _roll.ToBytes();
        writer.Write((byte)data.Length);
        writer.Write(data);
        writer.Write(_sealedSlot);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int len = reader.ReadByte();
        byte[] data = reader.ReadBytes(len);
        sbyte sSlot = reader.ReadSByte();
        _roll = WitchbloodRoll.FromBytes(data);
        _sealedSlot = sSlot >= 0 && sSlot < WitchbloodRoll.SlotCount ? sSlot : (sbyte)-1;
        _initialized = true;
        _cachedTooltip = null;
    }

    public bool CanBeFractured(out string failReason)
    {
        EnsureInitialized();
        if (IsFractured)
        {
            failReason = "Already sealed";
            return false;
        }
        failReason = string.Empty;
        return true;
    }

    public bool TryApplyFracture(Player player, UnifiedRandom rand, out FractureResult result)
    {
        EnsureInitialized();
        if (IsFractured)
        {
            result = default;
            return false;
        }

        int slot = rand.Next(WitchbloodRoll.SlotCount);
        _sealedSlot = (sbyte)slot;
        _cachedTooltip = null;
        Item.NetStateChanged();

        WitchbloodVialSpec spec = WitchbloodCatalog.Get(_roll.GetSlot(slot));
        result = new FractureResult(spec.DisplayName, spec.GlowColor, spec.HexColor);
        return true;
    }

    public bool TryClearFracture(Player player, out string clearedLabel)
    {
        EnsureInitialized();
        if (!IsFractured)
        {
            clearedLabel = string.Empty;
            return false;
        }

        WitchbloodVialSpec spec = WitchbloodCatalog.Get(_roll.GetSlot(_sealedSlot));
        clearedLabel = spec.DisplayName;
        _sealedSlot = -1;
        _cachedTooltip = null;
        Item.NetStateChanged();
        return true;
    }

    public bool CanBeRerolled(out string failReason)
    {
        EnsureInitialized();
        failReason = string.Empty;
        return true;
    }

    public string GetRerollActionDescription() =>
        IsFractured ? "reroll 4 unsealed vials" : "reroll all 5 vials";

    public bool TryApplyReroll(Player player, UnifiedRandom rand, out RerollResult result)
    {
        EnsureInitialized();
        _roll = IsFractured
            ? WitchbloodRoll.CreateDistinctRandomPreservingSlot(_roll, _sealedSlot, rand)
            : WitchbloodRoll.CreateDistinctRandom(_roll, rand);
        _cachedTooltip = null;
        Item.NetStateChanged();

        WitchbloodVialKind dom = _roll.GetDominantVial(out int maxCount);
        WitchbloodVialSpec spec = WitchbloodCatalog.Get(dom);

        if (maxCount >= 5)
            result = new RerollResult($"5× {spec.DisplayName}!", spec.GlowColor, IsJackpot: true, TierIntensity: 3);
        else if (maxCount == 4)
            result = new RerollResult($"4× {spec.DisplayName}!", spec.GlowColor, IsJackpot: true, TierIntensity: 2);
        else
            result = new RerollResult("Vials Reforged", spec.GlowColor, IsJackpot: false, TierIntensity: 1);

        return true;
    }

    public bool CanOpenSelectiveReroll(out string failReason)
    {
        EnsureInitialized();
        failReason = string.Empty;
        return true;
    }

    public void FillSelectiveSlots(List<SelectiveSlotInfo> destination)
    {
        EnsureInitialized();
        for (int i = 0; i < WitchbloodRoll.SlotCount; i++)
        {
            WitchbloodVialKind kind = _roll.GetSlot(i);
            WitchbloodVialSpec spec = WitchbloodCatalog.Get(kind);
            bool locked = i == _sealedSlot;
            string detail = WitchbloodCatalog.FormatSingleVialSummary(kind);
            destination.Add(new SelectiveSlotInfo(
                SlotIndex: i,
                Label: spec.DisplayName,
                Detail: detail,
                AccentColor: spec.GlowColor,
                HexColor: spec.HexColor,
                IsLocked: locked,
                LockReason: locked ? "Locked (SEALED)" : null));
        }
    }

    public string GetSelectiveFooterSummary()
    {
        EnsureInitialized();
        WitchbloodVialKind dom = _roll.GetDominantVial(out int maxCount);
        WitchbloodVialSpec spec = WitchbloodCatalog.Get(dom);
        int resPct = WitchbloodRoll.EvaluateResonanceBonusPercent(maxCount);
        if (resPct > 0)
            return $"Top Resonance: {maxCount}× {spec.DisplayName} (+{resPct}% eff)";
        return "Resonance: 5 distinct vials (no duplicates yet)";
    }

    public bool TryRerollSingleSlot(int slotIndex, Player player, UnifiedRandom rand, out RerollResult result, out string? failReason)
    {
        EnsureInitialized();
        result = default;
        failReason = null;

        if (slotIndex < 0 || slotIndex >= WitchbloodRoll.SlotCount)
        {
            failReason = "Invalid slot";
            return false;
        }

        if (slotIndex == _sealedSlot)
        {
            failReason = "Slot is SEALED";
            return false;
        }

        _roll = WitchbloodRoll.CreateDistinctSingleSlot(_roll, slotIndex, rand);
        _cachedTooltip = null;
        Item.NetStateChanged();

        WitchbloodVialSpec rolledSpec = WitchbloodCatalog.Get(_roll.GetSlot(slotIndex));
        WitchbloodVialKind dom = _roll.GetDominantVial(out int maxCount);
        WitchbloodVialSpec domSpec = WitchbloodCatalog.Get(dom);

        if (maxCount >= 5)
            result = new RerollResult($"5× {domSpec.DisplayName}!", domSpec.GlowColor, IsJackpot: true, TierIntensity: 3);
        else if (maxCount == 4 && _roll.GetSlot(slotIndex) == dom)
            result = new RerollResult($"4× {domSpec.DisplayName}!", domSpec.GlowColor, IsJackpot: true, TierIntensity: 2);
        else
            result = new RerollResult($"#{slotIndex + 1} → {rolledSpec.DisplayName}", rolledSpec.GlowColor, IsJackpot: false, TierIntensity: 1);

        return true;
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        base.UpdateAccessory(player, hideVisual);
        EnsureInitialized();
        player.GetModPlayer<WitchbloodPlayer>().EquipBelt(_roll, !hideVisual);
    }

    public override void UpdateVanity(Player player)
    {
        base.UpdateVanity(player);
        EnsureInitialized();
        player.GetModPlayer<WitchbloodPlayer>().ShowBelt(_roll);
    }

    private TooltipProfile BuildTooltipProfile()
    {
        WitchbloodVialKind dom = _roll.GetDominantVial(out int maxCount);
        WitchbloodVialSpec domSpec = WitchbloodCatalog.Get(dom);

        WitchbloodVialKind? sealedKind = IsFractured ? _roll.GetSlot(_sealedSlot) : null;

        var pipsBuilder = new StringBuilder(96);
        for (int i = 0; i < WitchbloodRoll.SlotCount; i++)
        {
            if (i > 0)
                pipsBuilder.Append(' ');
            WitchbloodVialSpec sp = WitchbloodCatalog.Get(_roll.GetSlot(i));
            if (i == _sealedSlot)
                pipsBuilder.Append("[c/FFB84D:❖]");
            else
                pipsBuilder.Append($"[c/{sp.HexColor}:◆]");
        }
        string pipsLine = pipsBuilder.ToString();

        string headerText = IsFractured
            ? "Post-Mech 1 • Accessory • Sealed Belt"
            : "Post-Mech 1 • Accessory • Alchemical Belt";
        Color headerCol = IsFractured ? new Color(255, 184, 77) : new Color(242, 68, 96);

        var entries = new List<TooltipEntry>(15)
        {
            TooltipEntry.Ability(headerText, headerCol),
            TooltipEntry.Text($"Active Vials:  {pipsLine}")
        };

        var grouped = new List<(WitchbloodVialSpec Spec, int Count, float V1, float V2, float V3, bool HasSeal)>(WitchbloodCatalog.VialTypeCount);
        for (int i = 0; i < WitchbloodCatalog.VialTypeCount; i++)
        {
            WitchbloodVialKind kind = (WitchbloodVialKind)i;
            int cnt = _roll.CountOf(kind);
            if (cnt > 0)
            {
                _roll.EvaluateStats(kind, out float v1, out float v2, out float v3);
                grouped.Add((WitchbloodCatalog.Get(kind), cnt, v1, v2, v3, sealedKind == kind));
            }
        }
        grouped.Sort((a, b) =>
        {
            int cmp = b.Count.CompareTo(a.Count);
            if (cmp != 0) return cmp;
            int sCmp = b.HasSeal.CompareTo(a.HasSeal);
            return sCmp != 0 ? sCmp : ((int)a.Spec.Kind).CompareTo((int)b.Spec.Kind);
        });

        for (int i = 0; i < grouped.Count; i++)
        {
            var g = grouped[i];
            int resPct = WitchbloodRoll.EvaluateResonanceBonusPercent(g.Count);
            string resTag = resPct > 0 ? $" [c/FFE082:(+{resPct}% eff)]" : string.Empty;
            string sealTag = g.HasSeal ? " [c/FFB84D:❖ SEALED]" : string.Empty;
            string summary = WitchbloodCatalog.FormatScaledSummary(g.Spec.Kind, g.V1, g.V2, g.V3);
            entries.Add(TooltipEntry.Bullet(
                $"[c/{g.Spec.HexColor}:{g.Count}× {g.Spec.DisplayName}:] {summary}{resTag}{sealTag}"));
        }

        if (sealedKind is { } sk)
        {
            WitchbloodVialSpec sSpec = WitchbloodCatalog.Get(sk);
            entries.Add(TooltipEntry.Text(
                $"[c/FFB84D:❖ Sealed Vial:] [c/{sSpec.HexColor}:{sSpec.DisplayName}] stays locked across all reforges.",
                new Color(245, 214, 152)));
        }

        entries.Add(TooltipEntry.Text(
            "Holds 5 active vials. Each duplicate increases that vial's total effect by [c/FFE082:+20%].",
            new Color(204, 194, 214)));

        entries.Add(TooltipEntry.Text(
            Item.favorited
                ? "[c/FFE082:Locked (Favorited):] Unfavorite to reforge or seal."
                : "[c/66E8FF:Reforge:] [c/98F2FF:Azoth Orb] (all unsealed) · [c/56F29A:Alkahest Orb] (1 chosen slot). Favorite to lock.",
            new Color(204, 224, 238)));

        entries.Add(TooltipEntry.Text(
            $"[c/FF6B8A:Drop Chance (Post-Mech 1):] [c/FFE082:1 / {WitchbloodLootGlobalNPC.NormalEnemyDropDenominator:N0}] enemies (0.01%) · [c/FFE082:1 / {WitchbloodLootGlobalNPC.BossDropDenominator}] HM bosses & bags",
            new Color(192, 176, 204)));

        entries.Add(TooltipEntry.Quote("«Five stolen elixirs, bound in blackened leather—one heartbeat away from apotheosis.»"));

        bool jackpot = maxCount >= 4;
        return new TooltipProfile(
            PrimaryColor: jackpot ? domSpec.GlowColor : new Color(236, 46, 78),
            DarkColor: new Color(24, 8, 18),
            HighlightColor: new Color(255, 232, 204),
            AuraColor: domSpec.GlowColor,
            OutlineColor: new Color(12, 4, 10),
            WaveSpeed: jackpot ? 4.2f : 2.8f,
            BobAmplitude: jackpot ? 0.55f : 0.30f,
            EmberCount: jackpot ? 12 : 6,
            ShowDivider: true,
            DividerWidth: 455f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            ShowTitleLightning: maxCount >= 5,
            LightningCoreColor: domSpec.GlowColor,
            Entries: entries);
    }
}

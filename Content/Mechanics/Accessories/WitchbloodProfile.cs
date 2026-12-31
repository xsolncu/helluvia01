#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Accessories;

public enum WitchbloodVialKind : byte
{
    QuicksilverDraught = 0,
    SanguineIchor = 1,
    BasaltTincture = 2,
    ZephyrDistillate = 3,
    OculusElixir = 4,
    VenomousVitae = 5,
    PanaceaNectar = 6,
    AetherPhilter = 7,
    HeartbloodTonic = 8,
    VoidreachEssence = 9,
    ChronosExtract = 10
}

public readonly record struct WitchbloodVialSpec(
    WitchbloodVialKind Kind,
    string DisplayName,
    float BaseValue1,
    float BaseValue2,
    float BaseValue3,
    Color GlowColor,
    string HexColor);

public static class WitchbloodCatalog
{
    public const int VialTypeCount = 11;

    public static readonly WitchbloodVialSpec[] Specs =
    {
        new(WitchbloodVialKind.QuicksilverDraught, "Quicksilver Draught",  3.2f, 0f,   0f,   new Color(86, 232, 255),  "56E8FF"),
        new(WitchbloodVialKind.SanguineIchor,      "Sanguine Ichor",       3.0f, 0f,   0f,   new Color(242, 52, 82),   "F23452"),
        new(WitchbloodVialKind.BasaltTincture,     "Basalt Tincture",      2.0f, 4.0f, 0f,   new Color(162, 188, 212), "A2BCD4"),
        new(WitchbloodVialKind.ZephyrDistillate,   "Zephyr Distillate",    5.5f, 0f,   0f,   new Color(86, 242, 154),  "56F29A"),
        new(WitchbloodVialKind.OculusElixir,       "Oculus Elixir",        5.0f, 0f,   0f,   new Color(255, 216, 102), "FFD866"),
        new(WitchbloodVialKind.VenomousVitae,      "Venomous Vitae",       3.5f, 0f,   0f,   new Color(200, 104, 255), "C868FF"),
        new(WitchbloodVialKind.PanaceaNectar,      "Panacea Nectar",       3.2f, 2.5f, 0f,   new Color(255, 138, 212), "FF8AD4"),
        new(WitchbloodVialKind.AetherPhilter,      "Aether Philter",      30.0f, 6.0f, 5.0f, new Color(76, 168, 255),  "4CA8FF"),
        new(WitchbloodVialKind.HeartbloodTonic,    "Heartblood Tonic",     2.5f, 1.0f, 0f,   new Color(255, 84, 112),  "FF5470"),
        new(WitchbloodVialKind.VoidreachEssence,   "Voidreach Essence",    3.0f, 4.0f, 3.5f, new Color(56, 232, 200),  "38E8C8"),
        new(WitchbloodVialKind.ChronosExtract,     "Chronos Extract",      2.7f, 0f,   0f,   new Color(255, 184, 77),  "FFB84D")
    };

    public static WitchbloodVialSpec Get(WitchbloodVialKind kind)
    {
        int idx = (int)kind;
        return (uint)idx < (uint)Specs.Length ? Specs[idx] : Specs[0];
    }

    public static WitchbloodVialKind ClampKind(byte raw) =>
        raw < VialTypeCount ? (WitchbloodVialKind)raw : WitchbloodVialKind.SanguineIchor;

    private static string Fmt(float val) =>
        MathF.Abs(val - MathF.Round(val)) < 0.04f ? $"{MathF.Round(val):0}" : $"{val:0.0}";

    public static string FormatScaledSummary(WitchbloodVialKind kind, float v1, float v2, float v3) => kind switch
    {
        WitchbloodVialKind.QuicksilverDraught => $"+{Fmt(v1)}% attack speed",
        WitchbloodVialKind.SanguineIchor      => $"+{Fmt(v1)}% damage",
        WitchbloodVialKind.BasaltTincture     => $"+{Fmt(v1)}% DR, +{(int)MathF.Round(v2)} defense",
        WitchbloodVialKind.ZephyrDistillate   => $"+{Fmt(v1)}% move speed & handling",
        WitchbloodVialKind.OculusElixir       => $"+{Fmt(v1)}% crit chance",
        WitchbloodVialKind.VenomousVitae      => $"+{Fmt(v1)}% crit damage",
        WitchbloodVialKind.PanaceaNectar      => $"+{Fmt(v1)}% potion eff, -{Fmt(v2)}% potion CD",
        WitchbloodVialKind.AetherPhilter      => $"+{(int)MathF.Round(v1)} mana, +{Fmt(v2)}% mana regen, -{Fmt(v3)}% regen delay",
        WitchbloodVialKind.HeartbloodTonic    => $"+{Fmt(v1)}% max life, +{Fmt(v2)} HP/s",
        WitchbloodVialKind.VoidreachEssence   => $"+{Fmt(v1)}% range, +{Fmt(v2)}% proj. spd, +{Fmt(v3)}% size",
        WitchbloodVialKind.ChronosExtract     => $"+{Fmt(v1)}% weapon skill CDR",
        _                                     => $"+{Fmt(v1)}%"
    };

    public static string FormatSingleVialSummary(WitchbloodVialKind kind)
    {
        WitchbloodVialSpec s = Get(kind);
        return FormatScaledSummary(kind, s.BaseValue1, s.BaseValue2, s.BaseValue3);
    }
}

/// <summary>
/// Неизменяемый снимок 5 алхимических флаконов на конкретном экземпляре пояса Witchblood.
/// Формула дубликатов (Increased Effect): base * count * (1 + 0.20 * (count - 1)).
/// </summary>
public readonly struct WitchbloodRoll : IEquatable<WitchbloodRoll>
{
    public const int SlotCount = 5;

    public readonly WitchbloodVialKind Slot0;
    public readonly WitchbloodVialKind Slot1;
    public readonly WitchbloodVialKind Slot2;
    public readonly WitchbloodVialKind Slot3;
    public readonly WitchbloodVialKind Slot4;

    public WitchbloodRoll(
        WitchbloodVialKind s0,
        WitchbloodVialKind s1,
        WitchbloodVialKind s2,
        WitchbloodVialKind s3,
        WitchbloodVialKind s4)
    {
        Slot0 = s0;
        Slot1 = s1;
        Slot2 = s2;
        Slot3 = s3;
        Slot4 = s4;
    }

    public WitchbloodVialKind GetSlot(int index) => index switch
    {
        0 => Slot0,
        1 => Slot1,
        2 => Slot2,
        3 => Slot3,
        _ => Slot4
    };

    public WitchbloodRoll WithSlot(int index, WitchbloodVialKind newKind) => new(
        index == 0 ? newKind : Slot0,
        index == 1 ? newKind : Slot1,
        index == 2 ? newKind : Slot2,
        index == 3 ? newKind : Slot3,
        index == 4 ? newKind : Slot4);

    public int CountOf(WitchbloodVialKind kind)
    {
        int count = 0;
        if (Slot0 == kind) count++;
        if (Slot1 == kind) count++;
        if (Slot2 == kind) count++;
        if (Slot3 == kind) count++;
        if (Slot4 == kind) count++;
        return count;
    }

    public float EvaluateScaleFactor(WitchbloodVialKind kind)
    {
        int count = CountOf(kind);
        if (count <= 0)
            return 0f;

        float resonanceMult = 1f + WitchbloodProfile.DuplicateEffectBonusPerExtra * (count - 1);
        return count * resonanceMult;
    }

    public void EvaluateStats(WitchbloodVialKind kind, out float v1, out float v2, out float v3)
    {
        float factor = EvaluateScaleFactor(kind);
        if (factor <= 0f)
        {
            v1 = v2 = v3 = 0f;
            return;
        }

        WitchbloodVialSpec spec = WitchbloodCatalog.Get(kind);
        v1 = spec.BaseValue1 * factor;
        v2 = spec.BaseValue2 * factor;
        v3 = spec.BaseValue3 * factor;
    }

    public static int EvaluateResonanceBonusPercent(int count) =>
        count > 1 ? (int)MathF.Round(WitchbloodProfile.DuplicateEffectBonusPerExtra * 100f * (count - 1)) : 0;

    public WitchbloodVialKind GetDominantVial(out int maxCount)
    {
        WitchbloodVialKind best = Slot0;
        maxCount = 0;
        for (int i = 0; i < WitchbloodCatalog.VialTypeCount; i++)
        {
            WitchbloodVialKind k = (WitchbloodVialKind)i;
            int c = CountOf(k);
            if (c > maxCount)
            {
                maxCount = c;
                best = k;
            }
        }
        return best;
    }

    public byte[] ToBytes() => new[]
    {
        (byte)Slot0, (byte)Slot1, (byte)Slot2, (byte)Slot3, (byte)Slot4
    };

    public static WitchbloodRoll FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < SlotCount)
            return DefaultFallback;

        return new WitchbloodRoll(
            WitchbloodCatalog.ClampKind(bytes[0]),
            WitchbloodCatalog.ClampKind(bytes[1]),
            WitchbloodCatalog.ClampKind(bytes[2]),
            WitchbloodCatalog.ClampKind(bytes[3]),
            WitchbloodCatalog.ClampKind(bytes[4]));
    }

    public static WitchbloodRoll DefaultFallback => new(
        WitchbloodVialKind.QuicksilverDraught,
        WitchbloodVialKind.SanguineIchor,
        WitchbloodVialKind.BasaltTincture,
        WitchbloodVialKind.ZephyrDistillate,
        WitchbloodVialKind.OculusElixir);

    public static WitchbloodRoll CreateRandom(UnifiedRandom rand) => new(
        (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
        (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
        (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
        (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
        (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount));

    public static WitchbloodRoll CreateDistinctRandom(WitchbloodRoll previous, UnifiedRandom rand)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            WitchbloodRoll rolled = CreateRandom(rand);
            if (!rolled.HasSameCountsAs(previous))
                return rolled;
        }
        return CreateRandom(rand);
    }

    /// <summary>Перекручивает 4 свободных слота, не трогая запечатанный (lockedSlot).</summary>
    public static WitchbloodRoll CreateDistinctRandomPreservingSlot(WitchbloodRoll previous, int lockedSlot, UnifiedRandom rand)
    {
        if (lockedSlot < 0 || lockedSlot >= SlotCount)
            return CreateDistinctRandom(previous, rand);

        WitchbloodVialKind lockedKind = previous.GetSlot(lockedSlot);
        WitchbloodRoll RollPreserving() => new(
            lockedSlot == 0 ? lockedKind : (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
            lockedSlot == 1 ? lockedKind : (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
            lockedSlot == 2 ? lockedKind : (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
            lockedSlot == 3 ? lockedKind : (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount),
            lockedSlot == 4 ? lockedKind : (WitchbloodVialKind)rand.Next(WitchbloodCatalog.VialTypeCount));

        for (int attempt = 0; attempt < 8; attempt++)
        {
            WitchbloodRoll rolled = RollPreserving();
            if (!rolled.HasSameCountsAs(previous))
                return rolled;
        }

        return RollPreserving();
    }

    /// <summary>Точечно перековывает строго ОДИН слот, гарантируя выпадение другого флакона.</summary>
    public static WitchbloodRoll CreateDistinctSingleSlot(WitchbloodRoll previous, int targetSlot, UnifiedRandom rand)
    {
        if (targetSlot < 0 || targetSlot >= SlotCount)
            return previous;

        int oldIdx = (int)previous.GetSlot(targetSlot);
        int pick = rand.Next(WitchbloodCatalog.VialTypeCount - 1);
        if (pick >= oldIdx)
            pick++;

        return previous.WithSlot(targetSlot, (WitchbloodVialKind)pick);
    }

    public bool HasSameCountsAs(WitchbloodRoll other)
    {
        for (int i = 0; i < WitchbloodCatalog.VialTypeCount; i++)
        {
            WitchbloodVialKind k = (WitchbloodVialKind)i;
            if (CountOf(k) != other.CountOf(k))
                return false;
        }
        return true;
    }

    public bool Equals(WitchbloodRoll other) =>
        Slot0 == other.Slot0 && Slot1 == other.Slot1 && Slot2 == other.Slot2 && Slot3 == other.Slot3 && Slot4 == other.Slot4;

    public override bool Equals(object? obj) => obj is WitchbloodRoll other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Slot0, Slot1, Slot2, Slot3, Slot4);
}

public sealed record WitchbloodProfile : AccessoryProfile
{
    public const int SlotCount = WitchbloodRoll.SlotCount;
    public const float DuplicateEffectBonusPerExtra = 0.20f;
    public static int RerollCostCopper => Item.buyPrice(platinum: 5);

    public static readonly WitchbloodProfile Default = new();
}

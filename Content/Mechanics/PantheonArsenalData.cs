#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// 5 переключаемых небесных форм оружия Sovereign's Pantheon (Post-Moon Lord, Melee).
/// </summary>
public enum PantheonWeaponForm : byte
{
    SolarGreatsword = 0,
    VortexSpear = 1,
    NebulaDualSwords = 2,
    StardustScythe = 3,
    LuminiteHammer = 4
}

/// <summary>
/// 20 базовых свап-ударов (для каждой упорядоченной пары Откуда -> Куда).
/// </summary>
public enum PantheonSwapMove : byte
{
    // -> Solar Greatsword
    SpearToGreatsword_SolarBreachCone = 0,
    DualsToGreatsword_SolarWhirlwind = 1,
    ScytheToGreatsword_HeliosGuillotine = 2,
    HammerToGreatsword_SupernovaShatter = 3,

    // -> Vortex Spear
    DualsToSpear_Vortex3DKillAura = 4,
    GreatswordToSpear_TempestPiercer = 5,
    ScytheToSpear_CycloneTridentFan = 6,
    HammerToSpear_HyperionRailThrust = 7,

    // -> Nebula Dual Swords
    GreatswordToDuals_PhantomBlinkCross = 8,
    SpearToDuals_NebulaStarFlurry = 9,
    ScytheToDuals_TwinAstralMirrors = 10,
    HammerToDuals_KineticNovaBurst = 11,

    // -> Stardust Scythe
    GreatswordToScythe_ConstellationReap = 12,
    SpearToScythe_LunarHalfMoon = 13,
    DualsToScythe_AstralSpiralTempest = 14,
    HammerToScythe_CelestialVerdict = 15,

    // -> Luminite Hammer
    GreatswordToHammer_MeteorCrash = 16,
    SpearToHammer_OrbitalSeismograph = 17,
    DualsToHammer_PrismaticTripleBreak = 18,
    ScytheToHammer_GravityCollapse = 19
}

/// <summary>
/// 5 сигнатурных 3-шаговых Комбо-Маршрутов (Step1 -> Step2 -> Finisher):
/// - На Шаге 2 оружие меняет свои ЛКМ-анимации под стиль комбо (напр. Молот получает быстрый 360° горизонтальный вихрь в Crushing Tempo!);
/// - На Шаге 3 (финальный свап) срабатывает уникальный Финишер и продлевает 5/5 бафф финального оружия до 10 секунд!
/// </summary>
public enum PantheonComboRoute : byte
{
    None = 0,

    /// <summary>1. Копьё -> Два меча -> Двуручник: Огненное Торнадо (огромный соло-ДПС, делится между врагами; продлевает Solar +50% DMG на 10с!)</summary>
    SolarTornado = 1,

    /// <summary>2. Коса -> Молот -> Два меча: CRUSHING TEMPO (неуязвимый полёт и блиц всех врагов на экране + выход из тупика; продлевает Nebula на 10с!)</summary>
    CrushingTempo = 2,

    /// <summary>3. Два меча -> Копьё -> Молот: WORLD-BREAKER QUAKE (AoE-шоквейв почти на два экрана ~1650px; продлевает Luminite +75% Reach на 10с!)</summary>
    WorldBreakerQuake = 3,

    /// <summary>4. Молот -> Двуручник -> Коса: CELESTIAL JUDGMENT (шквал 18 самонаводящихся полумесяцев + 6 падающих кос + отхил; продлевает Stardust Homing на 10с!)</summary>
    CelestialJudgment = 4,

    /// <summary>5. Двуручник -> Коса -> Копьё: TEMPEST RAIL-PIERCE (бронебойный рельс-луч ~1700px, игнор 65% DEF + отскок; продлевает Vortex на 10с!)</summary>
    TempestRailPierce = 5
}

public readonly record struct PantheonComboRouteSpec(
    PantheonComboRoute Route,
    string Name,
    string RoleSummary,
    string Step2AnimName,
    PantheonWeaponForm Step1,
    PantheonWeaponForm Step2,
    PantheonWeaponForm FinisherForm,
    float Step2SpeedFactor, // < 1.0f = ускоряет ЛКМ-анимацию на шаге 2!
    Color AccentColor
);

/// <summary>
/// Выделенный каталог 5 Комбо-Маршрутов:
/// у каждого маршрута уникальная пара (Step1 -> Step2), уникальное оружие на Step2 (все 5 получают особые комбо-анимации!)
/// и уникальное оружие на Finisher (все 5 получают продление своего 5/5 баффа на 10 секунд!).
/// </summary>
public static class PantheonComboRouteCatalog
{
    public static readonly PantheonComboRouteSpec[] Routes = new PantheonComboRouteSpec[]
    {
        new(
            PantheonComboRoute.SolarTornado,
            "SOLAR TORNADO",
            "Split-DPS Single-Target Boss Melter (+10s Solar +50% DMG)",
            "Blazing Spiral-X Flurry",
            PantheonWeaponForm.VortexSpear,
            PantheonWeaponForm.NebulaDualSwords,
            PantheonWeaponForm.SolarGreatsword,
            Step2SpeedFactor: 0.88f,
            AccentColor: new Color(255, 162, 38)
        ),
        new(
            PantheonComboRoute.CrushingTempo,
            "CRUSHING TEMPO",
            "Invulnerable Escape & Screen-Wide Blitz (+10s Nebula +35% Crit/+50% AS)",
            "Fast Horizontal 360° Tempo Spin",
            PantheonWeaponForm.StardustScythe,
            PantheonWeaponForm.LuminiteHammer,
            PantheonWeaponForm.NebulaDualSwords,
            Step2SpeedFactor: 0.58f, // Молот на шаге 2 крутит быстрый горизонтальный 360° (-42% тиков)!
            AccentColor: new Color(242, 86, 255)
        ),
        new(
            PantheonComboRoute.WorldBreakerQuake,
            "WORLD-BREAKER QUAKE",
            "2-Screen Cataclysmic AoE Clear (+10s Hammer +75% Reach)",
            "Tempest Ground-Drill Sweeps",
            PantheonWeaponForm.NebulaDualSwords,
            PantheonWeaponForm.VortexSpear,
            PantheonWeaponForm.LuminiteHammer,
            Step2SpeedFactor: 0.80f,
            AccentColor: new Color(78, 255, 184)
        ),
        new(
            PantheonComboRoute.CelestialJudgment,
            "CELESTIAL JUDGMENT",
            "Homing Star-Moon Barrage & Sustain (+10s Scythe Homing Crescents)",
            "Accelerated Astral-Wave Cleaves",
            PantheonWeaponForm.LuminiteHammer,
            PantheonWeaponForm.SolarGreatsword,
            PantheonWeaponForm.StardustScythe,
            Step2SpeedFactor: 0.72f,
            AccentColor: new Color(102, 212, 255)
        ),
        new(
            PantheonComboRoute.TempestRailPierce,
            "TEMPEST RAIL-PIERCE",
            "0.6s Charged +500% Fire-Wrapped Railgun & Homing Scythes (+10s Spear)",
            "High-Velocity Cross-Lock Scythes",
            PantheonWeaponForm.SolarGreatsword,
            PantheonWeaponForm.StardustScythe,
            PantheonWeaponForm.VortexSpear,
            Step2SpeedFactor: 0.78f,
            AccentColor: new Color(56, 238, 255)
        )
    };

    public static bool TryGetSpec(PantheonComboRoute route, out PantheonComboRouteSpec spec)
    {
        int idx = (int)route - 1;
        if (idx >= 0 && idx < Routes.Length)
        {
            spec = Routes[idx];
            return true;
        }
        spec = default;
        return false;
    }

    /// <summary>
    /// Определяет, находится ли игрок прямо сейчас на Шаге 2 одного из 5 Комбо-Маршрутов (LockedPrevious -> Active)!
    /// </summary>
    public static PantheonComboRoute ResolvePendingRoute(PantheonWeaponForm? previousForm, PantheonWeaponForm activeForm)
    {
        if (!previousForm.HasValue)
            return PantheonComboRoute.None;

        for (int i = 0; i < Routes.Length; i++)
        {
            if (Routes[i].Step1 == previousForm.Value && Routes[i].Step2 == activeForm)
                return Routes[i].Route;
        }
        return PantheonComboRoute.None;
    }

    /// <summary>
    /// Проверяет, завершает ли свап (previousForm -> activeForm -> nextForm) один из 5 Комбо-Маршрутов!
    /// </summary>
    public static PantheonComboRoute ResolveCompletedRoute(PantheonWeaponForm? previousForm, PantheonWeaponForm activeForm, PantheonWeaponForm nextForm)
    {
        if (!previousForm.HasValue)
            return PantheonComboRoute.None;

        for (int i = 0; i < Routes.Length; i++)
        {
            if (Routes[i].Step1 == previousForm.Value
                && Routes[i].Step2 == activeForm
                && Routes[i].FinisherForm == nextForm)
                return Routes[i].Route;
        }
        return PantheonComboRoute.None;
    }
}

/// <summary>
/// Выделенный класс трекера 5-стакового настака мастерства всех 5 оружий (4.0с, обновляется на ударах и свапах;
/// при завершении сигнатурного Комбо-Финишера продлевает 5/5 бафф финального оружия до 10.0 секунд!).
/// </summary>
public sealed class PantheonMasteryTracker
{
    public const int MaxStacksPerWeapon = 5;
    public const int BaseBuffDurationTicks = 4 * 60;      // 4.0 секунды базовое окно баффов от ударов (НЕ обновляется свапом!)
    public const int FinisherExtendTicks = 10 * 60;       // 10.0 секунд продление 5/5 баффа ТОЛЬКО при завершении Комбо-Финишера!
    public const int PerWeaponHitLockoutTicks = 4;

    private readonly int[] _stacks = new int[5];
    private readonly int[] _timers = new int[5];
    private readonly int[] _hitLockout = new int[5];

    public int GetStacks(PantheonWeaponForm form) => _stacks[(int)form];
    public int GetTicksLeft(PantheonWeaponForm form) => _timers[(int)form];
    public bool IsPrimed(PantheonWeaponForm form) => _stacks[(int)form] >= MaxStacksPerWeapon && _timers[(int)form] > 0;
    public bool IsExtended10s(PantheonWeaponForm form) => _timers[(int)form] > BaseBuffDurationTicks;

    public int SolarStacks => _stacks[(int)PantheonWeaponForm.SolarGreatsword];
    public int VortexStacks => _stacks[(int)PantheonWeaponForm.VortexSpear];
    public int NebulaStacks => _stacks[(int)PantheonWeaponForm.NebulaDualSwords];
    public int StardustStacks => _stacks[(int)PantheonWeaponForm.StardustScythe];
    public int LuminiteStacks => _stacks[(int)PantheonWeaponForm.LuminiteHammer];

    public float SolarDamageBonus => SolarStacks * 0.10f;              // +10% урона / стак (до +50%)
    public float HammerReachMultiplier => 1f + LuminiteStacks * 0.15f; // +15% радиуса / стак (до +75%)
    public float SpearArmorIgnoreFraction => VortexStacks * 0.04f;     // +4% пробивания брони / стак (до 20%)
    public float SpearCritDamageBonus => VortexStacks * 0.05f;         // +5% крит. урона / стак (до +25%)
    public float NebulaCritChanceBonus => NebulaStacks * 7f;           // +7% крит. шанса / стак (до +35%)
    public float NebulaAttackSpeedBonus => NebulaStacks * 0.10f;       // +10% скорости атаки / стак (до +50%)
    public bool ScytheHomingUnlocked => StardustStacks >= MaxStacksPerWeapon;

    public int TotalStacks
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < 5; i++)
                if (_timers[i] > 0) sum += _stacks[i];
            return sum;
        }
    }

    public int ActiveWeaponBuffCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < 5; i++)
                if (_stacks[i] > 0 && _timers[i] > 0) c++;
            return c;
        }
    }

    public bool RegisterWeaponHit(PantheonWeaponForm form, out bool justReachedMax)
    {
        int idx = (int)form;
        justReachedMax = false;
        if (_hitLockout[idx] > 0)
        {
            if (_stacks[idx] > 0)
                _timers[idx] = Math.Max(_timers[idx], BaseBuffDurationTicks);
            return false;
        }

        _hitLockout[idx] = PerWeaponHitLockoutTicks;
        if (_stacks[idx] < MaxStacksPerWeapon)
        {
            _stacks[idx]++;
            if (_stacks[idx] == MaxStacksPerWeapon)
                justReachedMax = true;
        }
        _timers[idx] = Math.Max(_timers[idx], BaseBuffDurationTicks);
        return true;
    }

    /// <summary>
    /// Награда за успешное завершение 3-шаговой Комбо-Последовательности:
    /// мгновенно заряжает бафф финального оружия до 5/5 и продлевает его до ПОЛНЫХ 10 СЕКУНД!
    /// </summary>
    public void ExtendFormMasteryTo10Seconds(PantheonWeaponForm form)
    {
        int idx = (int)form;
        _stacks[idx] = MaxStacksPerWeapon;
        _timers[idx] = Math.Max(_timers[idx], FinisherExtendTicks);
    }

    public void Tick()
    {
        for (int i = 0; i < 5; i++)
        {
            if (_hitLockout[i] > 0)
                _hitLockout[i]--;

            if (_timers[i] > 0)
            {
                _timers[i]--;
                if (_timers[i] == 0)
                    _stacks[i] = 0;
            }
        }
    }

    public void Reset()
    {
        Array.Clear(_stacks, 0, _stacks.Length);
        Array.Clear(_timers, 0, _timers.Length);
        Array.Clear(_hitLockout, 0, _hitLockout.Length);
    }
}

public readonly record struct PantheonFormProfile(
    PantheonWeaponForm Form,
    string DisplayName,
    string ShortTag,
    string StackLabel,
    string TexturePath,
    string GlowPath,
    Vector2 Grip,
    float TipAngle,
    float Scale,
    int BaseUseTicks,
    bool IsDualWield,
    Color DarkColor,
    Color MidColor,
    Color BrightColor,
    Color CoreColor,
    Vector4 DetailWeights,
    Vector3 LightRgb
);

public static class PantheonArsenalCatalog
{
    public const string AssetFolder = "helluvia01/Content/Assets/SovereignsPantheon/";
    public const float GlobalDamageBalanceScale = 0.35f; // -50% общего урона оружия (0.70f -> 0.35f)

    public static readonly PantheonFormProfile[] Forms = new PantheonFormProfile[]
    {
        new(
            PantheonWeaponForm.SolarGreatsword,
            "Solar Greatsword", "SOLAR", "DMG",
            AssetFolder + "PantheonSolarGreatsword",
            AssetFolder + "PantheonSolarGreatsword_Glow",
            Grip: new Vector2(59f, 197f), TipAngle: -0.7872f, Scale: 0.64f, BaseUseTicks: 49, IsDualWield: false,
            DarkColor: new Color(26, 7, 3), MidColor: new Color(196, 42, 10),
            BrightColor: new Color(255, 148, 26), CoreColor: new Color(255, 244, 196),
            DetailWeights: new Vector4(1.0f, 0.0f, 0.18f, 0.0f),
            LightRgb: new Vector3(1.12f, 0.56f, 0.14f)
        ),
        new(
            PantheonWeaponForm.VortexSpear,
            "Vortex War-Spear", "VORTEX", "PEN",
            AssetFolder + "PantheonVortexSpear",
            AssetFolder + "PantheonVortexSpear_Glow",
            Grip: new Vector2(78f, 177f), TipAngle: -0.7854f, Scale: 0.60f, BaseUseTicks: 25, IsDualWield: false,
            DarkColor: new Color(4, 16, 22), MidColor: new Color(10, 124, 148),
            BrightColor: new Color(46, 232, 248), CoreColor: new Color(226, 254, 255),
            DetailWeights: new Vector4(0.10f, 1.0f, 0.0f, 0.18f),
            LightRgb: new Vector3(0.18f, 0.96f, 1.08f)
        ),
        new(
            PantheonWeaponForm.NebulaDualSwords,
            "Nebula Dual Swords", "NEBULA", "SPD",
            AssetFolder + "PantheonNebulaBlade",
            AssetFolder + "PantheonNebulaBlade_Glow",
            Grip: new Vector2(63f, 194f), TipAngle: -0.7997f, Scale: 0.42f, BaseUseTicks: 12, IsDualWield: true,
            DarkColor: new Color(18, 5, 28), MidColor: new Color(124, 22, 188),
            BrightColor: new Color(236, 74, 255), CoreColor: new Color(254, 226, 255),
            DetailWeights: new Vector4(0.20f, 0.30f, 1.0f, 0.0f),
            LightRgb: new Vector3(0.95f, 0.28f, 1.12f)
        ),
        new(
            PantheonWeaponForm.StardustScythe,
            "Stardust War-Scythe", "STARDUST", "CRESC",
            AssetFolder + "PantheonStardustScythe",
            AssetFolder + "PantheonStardustScythe_Glow",
            Grip: new Vector2(68f, 190f), TipAngle: -0.8449f, Scale: 0.62f, BaseUseTicks: 28, IsDualWield: false,
            DarkColor: new Color(6, 12, 32), MidColor: new Color(24, 84, 214),
            BrightColor: new Color(92, 206, 255), CoreColor: new Color(236, 248, 255),
            DetailWeights: new Vector4(0.0f, 0.20f, 1.0f, 0.42f),
            LightRgb: new Vector3(0.32f, 0.72f, 1.18f)
        ),
        new(
            PantheonWeaponForm.LuminiteHammer,
            "Luminite Greatmaul", "LUMINITE", "RCH",
            AssetFolder + "PantheonLuminiteHammer",
            AssetFolder + "PantheonLuminiteHammer_Glow",
            Grip: new Vector2(69f, 186f), TipAngle: -0.7912f, Scale: 0.64f, BaseUseTicks: 54, IsDualWield: false,
            DarkColor: new Color(4, 20, 16), MidColor: new Color(14, 136, 92),
            BrightColor: new Color(72, 250, 178), CoreColor: new Color(234, 255, 244),
            DetailWeights: new Vector4(0.0f, 0.20f, 0.20f, 1.0f),
            LightRgb: new Vector3(0.26f, 1.10f, 0.72f)
        )
    };

    public static ref readonly PantheonFormProfile Get(PantheonWeaponForm form) => ref Forms[(int)form % Forms.Length];

    public static PantheonSwapMove ResolveSwapMove(PantheonWeaponForm from, PantheonWeaponForm to) => (from, to) switch
    {
        (PantheonWeaponForm.VortexSpear, PantheonWeaponForm.SolarGreatsword) => PantheonSwapMove.SpearToGreatsword_SolarBreachCone,
        (PantheonWeaponForm.NebulaDualSwords, PantheonWeaponForm.SolarGreatsword) => PantheonSwapMove.DualsToGreatsword_SolarWhirlwind,
        (PantheonWeaponForm.StardustScythe, PantheonWeaponForm.SolarGreatsword) => PantheonSwapMove.ScytheToGreatsword_HeliosGuillotine,
        (PantheonWeaponForm.LuminiteHammer, PantheonWeaponForm.SolarGreatsword) => PantheonSwapMove.HammerToGreatsword_SupernovaShatter,

        (PantheonWeaponForm.NebulaDualSwords, PantheonWeaponForm.VortexSpear) => PantheonSwapMove.DualsToSpear_Vortex3DKillAura,
        (PantheonWeaponForm.SolarGreatsword, PantheonWeaponForm.VortexSpear) => PantheonSwapMove.GreatswordToSpear_TempestPiercer,
        (PantheonWeaponForm.StardustScythe, PantheonWeaponForm.VortexSpear) => PantheonSwapMove.ScytheToSpear_CycloneTridentFan,
        (PantheonWeaponForm.LuminiteHammer, PantheonWeaponForm.VortexSpear) => PantheonSwapMove.HammerToSpear_HyperionRailThrust,

        (PantheonWeaponForm.SolarGreatsword, PantheonWeaponForm.NebulaDualSwords) => PantheonSwapMove.GreatswordToDuals_PhantomBlinkCross,
        (PantheonWeaponForm.VortexSpear, PantheonWeaponForm.NebulaDualSwords) => PantheonSwapMove.SpearToDuals_NebulaStarFlurry,
        (PantheonWeaponForm.StardustScythe, PantheonWeaponForm.NebulaDualSwords) => PantheonSwapMove.ScytheToDuals_TwinAstralMirrors,
        (PantheonWeaponForm.LuminiteHammer, PantheonWeaponForm.NebulaDualSwords) => PantheonSwapMove.HammerToDuals_KineticNovaBurst,

        (PantheonWeaponForm.SolarGreatsword, PantheonWeaponForm.StardustScythe) => PantheonSwapMove.GreatswordToScythe_ConstellationReap,
        (PantheonWeaponForm.VortexSpear, PantheonWeaponForm.StardustScythe) => PantheonSwapMove.SpearToScythe_LunarHalfMoon,
        (PantheonWeaponForm.NebulaDualSwords, PantheonWeaponForm.StardustScythe) => PantheonSwapMove.DualsToScythe_AstralSpiralTempest,
        (PantheonWeaponForm.LuminiteHammer, PantheonWeaponForm.StardustScythe) => PantheonSwapMove.HammerToScythe_CelestialVerdict,

        (PantheonWeaponForm.SolarGreatsword, PantheonWeaponForm.LuminiteHammer) => PantheonSwapMove.GreatswordToHammer_MeteorCrash,
        (PantheonWeaponForm.VortexSpear, PantheonWeaponForm.LuminiteHammer) => PantheonSwapMove.SpearToHammer_OrbitalSeismograph,
        (PantheonWeaponForm.NebulaDualSwords, PantheonWeaponForm.LuminiteHammer) => PantheonSwapMove.DualsToHammer_PrismaticTripleBreak,
        _ => PantheonSwapMove.ScytheToHammer_GravityCollapse
    };

    public static string GetSwapMoveName(PantheonSwapMove move) => move switch
    {
        PantheonSwapMove.SpearToGreatsword_SolarBreachCone => "SOLAR BREACH LUNGE",
        PantheonSwapMove.DualsToGreatsword_SolarWhirlwind => "SOLAR TORNADO",
        PantheonSwapMove.ScytheToGreatsword_HeliosGuillotine => "HELIOS GUILLOTINE",
        PantheonSwapMove.HammerToGreatsword_SupernovaShatter => "SUPERNOVA SHATTER",

        PantheonSwapMove.DualsToSpear_Vortex3DKillAura => "VORTEX 3D KILL AURA",
        PantheonSwapMove.GreatswordToSpear_TempestPiercer => "TEMPEST PIERCER",
        PantheonSwapMove.ScytheToSpear_CycloneTridentFan => "CYCLONE TRIDENT FAN",
        PantheonSwapMove.HammerToSpear_HyperionRailThrust => "HYPERION RAIL-THRUST",

        PantheonSwapMove.GreatswordToDuals_PhantomBlinkCross => "PHANTOM BLINK CROSS",
        PantheonSwapMove.SpearToDuals_NebulaStarFlurry => "NEBULA STAR-FLURRY",
        PantheonSwapMove.ScytheToDuals_TwinAstralMirrors => "TWIN ASTRAL MIRRORS",
        PantheonSwapMove.HammerToDuals_KineticNovaBurst => "KINETIC NOVA BURST",

        PantheonSwapMove.GreatswordToScythe_ConstellationReap => "CONSTELLATION REAP",
        PantheonSwapMove.SpearToScythe_LunarHalfMoon => "LUNAR HALF-MOON",
        PantheonSwapMove.DualsToScythe_AstralSpiralTempest => "ASTRAL SPIRAL TEMPEST",
        PantheonSwapMove.HammerToScythe_CelestialVerdict => "CELESTIAL VERDICT",

        PantheonSwapMove.GreatswordToHammer_MeteorCrash => "METEOR CRASH",
        PantheonSwapMove.SpearToHammer_OrbitalSeismograph => "ORBITAL SEISMOGRAPH",
        PantheonSwapMove.DualsToHammer_PrismaticTripleBreak => "PRISMATIC TRIPLE-BREAK",
        _ => "GRAVITY COLLAPSE"
    };
}

#nullable enable
using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using helluvia01.Content.Mechanics.CombatDummy;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace helluvia01.Content.Configs;

public sealed class HelluviaDummyClientConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    public static HelluviaDummyClientConfig Instance => ModContent.GetInstance<HelluviaDummyClientConfig>();

    [DefaultValue(false)]
    public bool AutoResetOnWeaponSwap { get; set; }

    [DefaultValue(true)]
    public bool StripAttackSpeedInNoMod { get; set; } = true;

    [Range(5, 30)]
    [Increment(5)]
    [DefaultValue(10)]
    [Slider]
    public int DefaultRecordSeconds { get; set; } = 10;

    public override void OnChanged()
    {
        HelluviaDummySettings.AutoResetOnWeaponSwap = AutoResetOnWeaponSwap;
        HelluviaDummySettings.StripAttackSpeedInNoMod = StripAttackSpeedInNoMod;
        CombatTelemetryBus.RecordDurationSeconds = Math.Clamp(DefaultRecordSeconds, 5, 60);
    }
}

public sealed class HelluviaDummyLayoutData
{
    public int PanelX { get; set; } = -1;
    public int PanelY { get; set; } = -1;
    public int PanelW { get; set; } = 432;
    public int PanelH { get; set; } = 456;
    public float BadgeX { get; set; } = -1f;
    public float BadgeY { get; set; } = -1f;
    public bool Pinned { get; set; }
    public bool ShowConfigSection { get; set; } = true;
    public int ActiveConfigTab { get; set; }
    public int ActiveMeterMode { get; set; }
    public int Defense { get; set; }
    public int DamageReductionPercent { get; set; }
    public int ActivePresetIndex { get; set; }
    public bool AutoResetOnWeaponSwap { get; set; }
    public bool StripAttackSpeedInNoMod { get; set; } = true;
    public bool PerTargetDpsMode { get; set; }
    public int RecordDurationSeconds { get; set; } = 10;
    public int AttackDamage { get; set; } = 100;
    public int AttackIntervalTicks { get; set; } = 90;
    public int AttackProjectileSpeed { get; set; } = 14;
}

public static class HelluviaDummyLayoutStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private static string GetFilePath() =>
        Path.Combine(Main.SavePath, "ModConfigs", "helluvia01_DummyLayout.json");

    public static HelluviaDummyLayoutData? TryLoad()
    {
        try
        {
            string path = GetFilePath();
            if (!File.Exists(path))
                return null;
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<HelluviaDummyLayoutData>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    public static void Save(HelluviaDummyLayoutData data)
    {
        if (Main.dedServ)
            return;

        try
        {
            string path = GetFilePath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string json = JsonSerializer.Serialize(data, JsonOpts);
            File.WriteAllText(path, json);
        }
        catch
        {
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Покадровый реестр экипированных и видимых аксессуаров. Изменяемая логика живёт в профильных ModPlayer.</summary>
public sealed class AccessoryPlayer : ModPlayer
{
    private readonly Dictionary<Type, AccessoryProfile> gameplay = new();
    private readonly HashSet<Type> previousGameplay = new();
    private readonly Dictionary<Type, AccessoryProfile> visible = new();

    public IEnumerable<AccessoryProfile> EquippedProfiles => gameplay.Values;
    public IEnumerable<AccessoryProfile> VisibleProfiles => visible.Values;

    public override void ResetEffects()
    {
        previousGameplay.Clear();
        foreach (Type key in gameplay.Keys)
            previousGameplay.Add(key);

        gameplay.Clear();
        visible.Clear();
    }

    public override void UpdateDead()
    {
        previousGameplay.Clear();
        gameplay.Clear();
        visible.Clear();
    }

    public void Equip(AccessoryProfile profile, bool show)
    {
        gameplay[profile.GetType()] = profile;
        if (show)
            Show(profile);
    }

    public void Show(AccessoryProfile profile) => visible[profile.GetType()] = profile;

    public T? Get<T>() where T : AccessoryProfile =>
        gameplay.TryGetValue(typeof(T), out AccessoryProfile? p) ? (T)p : null;

    public T? GetVisual<T>() where T : AccessoryProfile =>
        visible.TryGetValue(typeof(T), out AccessoryProfile? p) ? (T)p : null;

    public bool Has<T>() where T : AccessoryProfile => gameplay.ContainsKey(typeof(T));
    public bool HasVisual<T>() where T : AccessoryProfile => visible.ContainsKey(typeof(T));
    public bool WasEquipped<T>() where T : AccessoryProfile => previousGameplay.Contains(typeof(T));
    public bool JustEquipped<T>() where T : AccessoryProfile => Has<T>() && !WasEquipped<T>();
    public bool JustUnequipped<T>() where T : AccessoryProfile => !Has<T>() && WasEquipped<T>();
}

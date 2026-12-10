using System;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class MeleeComboPlayer : ModPlayer
{
    private int nextStroke, activeSlot = -1, itemType;
    private int recovery, comboWindow;

    // Состояние пробуждения и буфер для призрачных копий игрока
    private int awakenHits;
    private int awakenDecayTimer;
    private readonly Vector2[] shadowPositions = new Vector2[8];
    private int shadowCount;

    internal bool Ready => recovery == 0;

    private int spinCooldown;
    private int spinCooldownMax;

    internal bool IsSpinning =>
    Player.ownedProjectileCounts[ModContent.ProjectileType<Projectiles.CrimsonAvengerSpin>()] > 0;

    internal int AwakenHits => awakenHits;
    internal bool IsSpinOnCooldown => spinCooldown > 0;
    internal float SpinCooldownRatio => spinCooldownMax > 0
        ? Math.Clamp(spinCooldown / (float)spinCooldownMax, 0f, 1f)
        : 0f;

    internal bool CanStartSpin => spinCooldown == 0 && Ready;
    internal void SetSpinCooldown(int ticks)
    {
        if (ticks > spinCooldown)
        {   
            spinCooldown = ticks;
            spinCooldownMax = ticks;
        }
    }

// Возвращает true, если у топора ещё есть заряд пробуждения для подпитки вихря
    internal bool DrainAwakeningForSpin()
    {
        if (awakenHits <= 0)
            return false;

        awakenHits--;
        awakenDecayTimer = MeleeWeaponProfile.For(Player.HeldItem.type)?.Awakening?.DecayDelayTicks ?? 240;
        return true;
    }

    // 0..1 — степень пробуждения (1.0 = полностью пробуждён)
    internal float AwakeningCharge
    {
        get
        {
            var cfg = MeleeWeaponProfile.For(Player.HeldItem.type)?.Awakening;
            if (cfg == null || cfg.HitsRequired <= 0) return 0f;
            return Math.Clamp(awakenHits / (float)cfg.HitsRequired, 0f, 1f);
        }
    }

    internal bool IsAwakened => AwakeningCharge >= 1f;

    internal void RegisterAwakeningHit(int bladeType)
    {
        // Во время вихря на ПКМ новые стаки пробуждения не накапливаются
    // if (Player.ownedProjectileCounts[ModContent.ProjectileType<Projectiles.CrimsonAvengerSpin>()] > 0)
    //     return;
    if (IsSpinOnCooldown || IsSpinning)
            return;
    
    var cfg = MeleeWeaponProfile.For(bladeType)?.Awakening;
    if (cfg == null || Player.HeldItem.type != bladeType) return;
        bool wasAwakened = IsAwakened;
        awakenHits = Math.Min(cfg.HitsRequired, awakenHits + 1);
        awakenDecayTimer = cfg.DecayDelayTicks;

        // Момент достижения пика: звуковой и визуальный всплеск вокруг игрока
        if (!wasAwakened && IsAwakened && !Main.dedServ)
        {
            if (cfg.AwakenSound is { } sound)
                SoundEngine.PlaySound(sound, Player.Center);

            for (int i = 0; i < 22; i++)
            {
                Vector2 vel = Main.rand.NextVector2CircularEdge(4.5f, 4.5f);
                Dust d = Dust.NewDustPerfect(Player.Center, DustID.CrimsonTorch, vel, Alpha: 60, Scale: 1.5f);
                d.noGravity = true;
            }
        }
    }

    internal int Begin(bool alternate, int duration, MeleeWeaponProfile profile)
    {
        if (Player.selectedItem != activeSlot || Player.HeldItem.type != itemType)
        {
            nextStroke = 0;
            awakenHits = 0;
        }
        int stroke = alternate ? profile.ComboCount : nextStroke;
        nextStroke = alternate ? 0 : (stroke + 1) % profile.ComboCount;
        activeSlot = Player.selectedItem;
        itemType = Player.HeldItem.type;
        recovery = duration;
        comboWindow = duration + (profile.ComboWindowTicks ?? 24);
        return stroke;
    }

    public override void PostUpdate()
    {
        if (spinCooldown > 0)
        {
            spinCooldown--;
            if (spinCooldown == 0)
                spinCooldownMax = 0;
        }
        if (recovery > 0) recovery--;
        if (comboWindow > 0) comboWindow--;
        if (comboWindow == 0 || activeSlot != Player.selectedItem || itemType != Player.HeldItem.type)
            nextStroke = 0;

        // Сброс заряда при смене оружия
        if (Player.HeldItem.type != itemType)
            awakenHits = 0;

        // Плавное угасание заряда, если игрок не наносит удары
        if (awakenHits > 0 && !IsSpinOnCooldown)
        {
            if (awakenDecayTimer > 0)
                awakenDecayTimer--;
            else if (Main.GameUpdateCount % 25 == 0)
                awakenHits--;
        }

        var heldProfile = MeleeWeaponProfile.For(Player.HeldItem.type);
        if (!Main.dedServ && Main.myPlayer == Player.whoAmI && heldProfile != null)
        {
            ScreenDistortionProfile activeDistortion = heldProfile.HeldDistortion;
            if (IsAwakened && heldProfile.Awakening is { AwakenedDistortion.IsEmpty: false } awakenDist)
            {
                ScreenDistortionProfile awakenProfile = awakenDist.AwakenedDistortion;
                activeDistortion = ScreenDistortionProfile.Max(in activeDistortion, in awakenProfile);
            }

            if (!activeDistortion.IsEmpty)
                activeDistortion.SubmitTo(Player.MountedCenter);
        }

        // Обновление буфера позиций для трейла игрока
        var cfg = heldProfile?.Awakening;
        int maxShadows = (IsAwakened && cfg != null) ? Math.Clamp(cfg.PlayerAfterimageCount, 0, shadowPositions.Length) : 0;

        if (maxShadows > 0 && Player.velocity.LengthSquared() > 1.2f)
        {
            for (int i = shadowPositions.Length - 1; i > 0; i--)
                shadowPositions[i] = shadowPositions[i - 1];
            shadowPositions[0] = Player.position;
            shadowCount = Math.Min(shadowCount + 1, maxShadows);
        }
        else if (shadowCount > 0)
        {
            shadowCount--;
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        // Рисуем призрачные копии только для основного прохода отрисовки (shadow == 0f), чтобы избежать рекурсии!
        if (drawInfo.shadow != 0f || shadowCount <= 0)
            return;

        var cfg = MeleeWeaponProfile.For(Player.HeldItem.type)?.Awakening;
        if (cfg == null)
            return;

        Color tint = cfg.PlayerAfterimageColor ?? new Color(165, 16, 36);

        for (int i = shadowCount - 1; i >= 0; i--)
        {
            float progress = (i + 1) / (float)(shadowCount + 1);
            float shadowAlpha = (1f - progress) * cfg.PlayerAfterimageOpacity;
            Color shadowColor = Color.Lerp(Color.Black, tint, 0.75f) * shadowAlpha;

            // Встроенный рендерер Terraria рисует точную копию игрока со всей экипировкой в нужной точке
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                Player,
                shadowPositions[i],
                Player.fullRotation,
                Player.fullRotationOrigin,
                shadow: 1f - shadowAlpha // В Terraria shadow = 0 (непрозрачный), 1 (невидимый)
            );
        }
    }

    public override void UpdateDead()
    {
        recovery = comboWindow = nextStroke = awakenHits = shadowCount = 0;
        spinCooldown = 0;
        spinCooldownMax = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}
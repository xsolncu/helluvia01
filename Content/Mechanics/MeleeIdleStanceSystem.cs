#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using static helluvia01.Content.Mechanics.MeleeStroke;

namespace helluvia01.Content.Mechanics;

public sealed class MeleeIdleStancePlayer : ModPlayer
{
    private int _flourishTicks;
    private int _flourishMaxTicks;
    private int _trackedItemType;

    public bool IsInIdleStance
    {
        get
        {
            if (Player.dead || Player.invis || Player.itemAnimation > 0 || Player.heldProj >= 0)
                return false;

            var profile = MeleeWeaponProfile.For(Player.HeldItem.type);
            return profile?.IdleStance != null;
        }
    }

    public float FlourishProgress =>
        (_flourishTicks > 0 && _flourishMaxTicks > 0)
            ? 1f - (_flourishTicks / (float)_flourishMaxTicks)
            : 0f;

    public bool IsFlourishing => _flourishTicks > 0;

    public void TriggerFlourish(int durationTicks)
    {
        if (durationTicks <= 0)
            return;

        _flourishMaxTicks = durationTicks;
        _flourishTicks = durationTicks;
    }

    internal void GetArmPose(
        IdleStanceProfile stance,
        out Player.CompositeArmStretchAmount frontStretch,
        out float frontArmRot,
        out Player.CompositeArmStretchAmount backStretch,
        out float backArmRot)
    {
        bool flip = Player.direction < 0;
        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * stance.BreathSpeed) * stance.BreathAmplitude;

        // Мировой угол клинка (от рукояти к острию)
        float worldBladeAngle = (flip ? (MathHelper.Pi - stance.BladeAngle) : stance.BladeAngle) + breath * Player.direction;

        // Рука направляется по направлению к рукояти (вдоль оси оружия / чуть к центру тела),
        // чтобы кулак естественным образом ложился на рукоять, как на разметке
        float handleAxisAngle = worldBladeAngle + MathHelper.Pi;
        Vector2 handleDir = handleAxisAngle.ToRotationVector2();

        // Смешиваем ось рукояти и направление вперёд/вниз, чтобы рука не выламывалась за спину
        Vector2 armDir = Vector2.Normalize(new Vector2(
            handleDir.X * 0.72f + Player.direction * 0.28f,
            handleDir.Y * 0.72f + 0.18f * Player.gravDir
        ));

        frontStretch = Player.CompositeArmStretchAmount.Full;
        frontArmRot = armDir.ToRotation() - MathHelper.PiOver2 + stance.ArmAngleOffset * Player.direction;

        backStretch = Player.CompositeArmStretchAmount.ThreeQuarters;
        backArmRot = frontArmRot - 0.22f * Player.direction;
    }

    public override void PostUpdate()
    {
        if (Player.HeldItem.type != _trackedItemType)
        {
            _trackedItemType = Player.HeldItem.type;
            _flourishTicks = 0;
        }

        if (_flourishTicks > 0)
            _flourishTicks--;

        if (!IsInIdleStance)
            return;

        var profile = MeleeWeaponProfile.For(Player.HeldItem.type)!;
        IdleStanceProfile stance = profile.IdleStance!;

        Player.HeldItem.noUseGraphic = true;

        GetArmPose(stance, out var frontStretch, out float frontArmRot, out var backStretch, out float backArmRot);
        Player.SetCompositeArmFront(true, frontStretch, frontArmRot);

        if (stance.TwoHanded)
            Player.SetCompositeArmBack(true, backStretch, backArmRot);
    }

    public override void UpdateDead() => _flourishTicks = 0;
}

public sealed class MeleeIdleStanceLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out MeleeIdleStancePlayer sp) && sp.IsInIdleStance;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        int itemType = player.HeldItem.type;
        var profile = MeleeWeaponProfile.For(itemType);
        if (profile?.IdleStance is not { } stance)
            return;

        var sp = player.GetModPlayer<MeleeIdleStancePlayer>();

        Main.instance.LoadItem(itemType);
        Texture2D bladeTex = TextureAssets.Item[itemType].Value;

        bool flip = player.direction < 0;
        Vector2 origin = profile.Grip ?? new Vector2(0f, bladeTex.Height);
        if (flip)
            origin.Y = bladeTex.Height - origin.Y;

        float tipAngle = profile.TipAngle ?? -MathHelper.PiOver4;
        float scale = profile.Scale ?? 1f;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * stance.BreathSpeed) * stance.BreathAmplitude;
        float flourishAngle = 0f;
        if (sp.IsFlourishing)
        {
            float ease = 1f - MathF.Pow(1f - sp.FlourishProgress, 2.5f);
            flourishAngle = ease * MathHelper.TwoPi * stance.FlourishSpins * player.direction;
        }

        float baseAngle = flip ? (MathHelper.Pi - stance.BladeAngle) : stance.BladeAngle;
        float worldBladeRot = baseAngle + breath * player.direction + flourishAngle;
        float finalRot = worldBladeRot + (flip ? -tipAngle : tipAngle);

        // 1. Берём точную мировую координату ладони передней руки из Terraria!
        sp.GetArmPose(stance, out var frontStretch, out float frontArmRot, out _, out _);
        Vector2 realHandWorldPos = player.GetFrontHandPosition(frontStretch, frontArmRot);

        // 2. Сдвигаем точку хвата на середину рукояти (чуть назад от гарды вдоль лезвия) + тонкий тюнинг HandOffset из профиля
        Vector2 bladeDir = worldBladeRot.ToRotationVector2();
        Vector2 gripOffsetAlongHandle = -bladeDir * 6f;
        Vector2 profileFineOffset = new(stance.HandOffset.X * player.direction, stance.HandOffset.Y * player.gravDir);

        Vector2 drawPos = (realHandWorldPos + gripOffsetAlongHandle + profileFineOffset - Main.screenPosition).Floor();

        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color lightTint = Lighting.GetColor((player.Center / 16f).ToPoint());

        drawInfo.DrawDataCache.Add(new DrawData(
            bladeTex,
            drawPos,
            null,
            lightTint,
            finalRot,
            origin,
            scale,
            fx,
            0
        ));

        if (stance.ShowGlowInIdle && profile.BladeGlowTexture is string glowPath)
        {
            Texture2D glowTex = EffectDrawing.Texture(glowPath).Value;
            Color glowColor = profile.BladeGlowStyle?.PrimaryColor ?? profile.SheenColor ?? Color.White;
            float glowPulse = (0.75f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f)) * stance.IdleGlowIntensity;

            drawInfo.DrawDataCache.Add(new DrawData(
                glowTex,
                drawPos,
                null,
                EffectDrawing.Emission(glowColor, glowPulse),
                finalRot,
                origin,
                scale,
                fx,
                0
            ));
        }
    }
}
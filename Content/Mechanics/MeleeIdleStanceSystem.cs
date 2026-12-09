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

        // Отключаем ванильную отрисовку предмета за спиной/в руке, чтобы рисовать точную геометрию
        Player.HeldItem.noUseGraphic = true;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * stance.BreathSpeed) * stance.BreathAmplitude;
        float worldAngle = stance.BladeAngle + breath;
        float frontArmRot = (worldAngle - MathHelper.PiOver2 + stance.ArmAngleOffset) * Player.direction;

        Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);

        if (stance.TwoHanded)
        {
            float backArmRot = (worldAngle - MathHelper.PiOver2 - 0.28f) * Player.direction;
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot);
        }
    }

    public override void UpdateDead() => _flourishTicks = 0;
}

public sealed class MeleeIdleStanceLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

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
        float finalRot = baseAngle + breath * player.direction + flourishAngle + (flip ? -tipAngle : tipAngle);

        Vector2 handPos = drawInfo.Position
            + new Vector2(
                player.width * 0.5f + stance.HandOffset.X * player.direction,
                player.height * 0.52f + stance.HandOffset.Y * player.gravDir)
            - Main.screenPosition;
        handPos = handPos.Floor();

        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color lightTint = Lighting.GetColor((player.Center / 16f).ToPoint());

        drawInfo.DrawDataCache.Add(new DrawData(
            bladeTex,
            handPos,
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
                handPos,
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
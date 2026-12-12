#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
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

            var profile = ModWeaponProfile.For(Player.HeldItem.type);
            return profile?.IdleStance != null;
        }
    }

    public bool IsPrayerLevitating =>
        IsInIdleStance && ModWeaponProfile.For(Player.HeldItem.type)?.IdleStance?.PrayerLevitation == true;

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

        // Поза молитвенного вознесения: обе руки широко разведены в противоположные стороны
        if (stance.PrayerLevitation)
        {
            float spreadWave = MathF.Sin(Main.GlobalTimeWrappedHourly * stance.BreathSpeed) * 0.06f;
            float windSweep = MathHelper.Clamp(Player.velocity.X * 0.02f, -0.12f, 0.12f);

            frontStretch = Player.CompositeArmStretchAmount.Full;
            backStretch = Player.CompositeArmStretchAmount.Full;

            frontArmRot = (-1.86f - spreadWave) * Player.direction + windSweep;
            backArmRot = (1.82f + spreadWave) * Player.direction + windSweep;
            return;
        }

        if (stance.ArmAngle is float fixedArm)
        {
            frontStretch = Player.CompositeArmStretchAmount.Full;
            frontArmRot = (fixedArm + breath * 0.5f) * Player.direction;
            backStretch = Player.CompositeArmStretchAmount.ThreeQuarters;
            backArmRot = frontArmRot - 0.15f * Player.direction;
            return;
        }

        float worldBladeAngle = (flip ? (MathHelper.Pi - stance.BladeAngle) : stance.BladeAngle) + breath * Player.direction;
        float handleAxisAngle = worldBladeAngle + MathHelper.Pi;
        Vector2 handleDir = handleAxisAngle.ToRotationVector2();

        Vector2 armDir = Vector2.Normalize(new Vector2(
            handleDir.X * 0.72f + Player.direction * 0.28f,
            handleDir.Y * 0.72f + 0.18f * Player.gravDir
        ));

        frontStretch = Player.CompositeArmStretchAmount.Full;
        frontArmRot = armDir.ToRotation() - MathHelper.PiOver2 + stance.ArmAngleOffset * Player.direction;

        backStretch = Player.CompositeArmStretchAmount.ThreeQuarters;
        backArmRot = frontArmRot - 0.22f * Player.direction;
    }

    internal void ApplyIdleArmPose(IdleStanceProfile stance)
    {
        GetArmPose(stance, out var frontStretch, out float frontArmRot, out var backStretch, out float backArmRot);
        Player.SetCompositeArmFront(true, frontStretch, frontArmRot);

        if (stance.TwoHanded || stance.PrayerLevitation)
            Player.SetCompositeArmBack(true, backStretch, backArmRot);
    }

    public override void PreUpdateMovement()
    {
        if (!IsPrayerLevitating)
            return;

        IdleStanceProfile stance = ModWeaponProfile.For(Player.HeldItem.type)!.IdleStance!;

        Player.gravity = 0f;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.wingTime = Player.wingTimeMax;

        float inputX = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float inputY = (Player.controlDown ? 1f : 0f) - ((Player.controlUp || Player.controlJump) ? 1f : 0f);

        Vector2 wishDir = new(inputX, inputY);
        if (wishDir.LengthSquared() > 1f)
            wishDir.Normalize();

        float hoverBob = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.42f;
        Vector2 targetVel = wishDir * stance.HoverMaxSpeed + new Vector2(0f, hoverBob);

        if (Player.velocity.Y == 0f && inputY >= 0f)
            targetVel.Y = -0.85f;

        Player.velocity = Vector2.Lerp(Player.velocity, targetVel, stance.HoverAcceleration);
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
        {
            Player.headRotation = 0f;
            Player.legRotation = 0f;
            Player.fullRotation = 0f;
            return;
        }

        var profile = ModWeaponProfile.For(Player.HeldItem.type)!;
        IdleStanceProfile stance = profile.IdleStance!;

        Player.HeldItem.noUseGraphic = true;
        ApplyIdleArmPose(stance);

        if (stance.PrayerLevitation)
        {
            Player.legFrameCounter = 0.0;
            Player.bodyFrameCounter = 0.0;

            float prayerNod = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.04f;
            Player.headRotation = (-0.65f + prayerNod) * Player.direction;

            // Опускаем стопы вниз и добавляем лёгкое отставание ног по инерции полёта
            float legWindLag = MathHelper.Clamp(-Player.velocity.X * 0.032f, -0.20f, 0.20f);
            Player.legRotation = 0.26f * Player.direction + legWindLag;

            Player.fullRotationOrigin = Player.Size * 0.5f;
            Player.fullRotation = MathHelper.Clamp(Player.velocity.X * 0.025f, -0.18f, 0.18f);

            // Тёплое золотое освещение вокруг парящего персонажа
            Lighting.AddLight(Player.Center, 1.05f, 0.84f, 0.30f);

            // Восходящий поток золотых искр вокруг персонажа
            if (!Main.dedServ)
            {
                if (Main.rand.NextBool(3))
                {
                    Vector2 sparkPos = Player.Center + new Vector2(Main.rand.NextFloat(-22f, 22f), Main.rand.NextFloat(8f, 26f));
                    Dust d = Dust.NewDustPerfect(sparkPos, DustID.GoldFlame, new Vector2(-Player.velocity.X * 0.12f, -1.35f), Alpha: 75, Scale: 1.0f);
                    d.noGravity = true;
                }

                if (Main.rand.NextBool(6))
                {
                    Vector2 motePos = Player.Center + Main.rand.NextVector2Circular(30f, 36f);
                    Dust m = Dust.NewDustPerfect(motePos, DustID.UltraBrightTorch, new Vector2(0f, -0.7f), Alpha: 110, Scale: 0.72f);
                    m.noGravity = true;
                }
            }
        }
        else
        {
            Player.headRotation = 0f;
            Player.legRotation = 0f;
            Player.fullRotation = 0f;
        }
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (!IsPrayerLevitating)
            return;

        Player.legFrame.Y = 0;

        // Опускаем ноги чуть ниже и отводим бедро назад, чтобы наклонные стопы смотрелись естественно
        drawInfo.legsOffset += new Vector2(-1.5f * Player.direction, 2.5f);

        drawInfo.frontShoulderOffset += new Vector2(1.5f * Player.direction, -1f);
        drawInfo.backShoulderOffset += new Vector2(-4.5f * Player.direction, -1f);

        float prayerNod = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.04f;
        Player.headRotation = (-0.65f + prayerNod) * Player.direction;
    }
    

    public override void UpdateDead()
    {
        _flourishTicks = 0;
        Player.headRotation = 0f;
        Player.legRotation = 0f;
        Player.fullRotation = 0f;
    }
}

public sealed class MeleeIdleStanceGlobalItem : GlobalItem
{
    public override void HoldItemFrame(Item item, Player player)
    {
        if (!player.TryGetModPlayer(out MeleeIdleStancePlayer sp) || !sp.IsInIdleStance)
            return;

        if (ModWeaponProfile.For(item.type)?.IdleStance is not { } stance)
            return;

        sp.ApplyIdleArmPose(stance);
    }
}

public sealed class MeleeIdleStanceLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player player = drawInfo.drawPlayer;
        if (!player.TryGetModPlayer(out MeleeIdleStancePlayer sp) || !sp.IsInIdleStance)
            return false;

        return ModWeaponProfile.For(player.HeldItem.type) is not MeleeWeaponProfile { HolyCrossLight: not null };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        int itemType = player.HeldItem.type;
        var profile = ModWeaponProfile.For(itemType);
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

        sp.GetArmPose(stance, out var frontStretch, out float frontArmRot, out _, out _);
        Vector2 visualOffset = drawInfo.Position - player.position;
        Vector2 realHandWorldPos = player.GetFrontHandPosition(frontStretch, frontArmRot) + visualOffset;

        Vector2 bladeDir = worldBladeRot.ToRotationVector2();
        Vector2 gripOffsetAlongHandle = stance.ArmAngle.HasValue ? Vector2.Zero : (-bladeDir * 6f);
        Vector2 profileFineOffset = new(stance.HandOffset.X * player.direction, stance.HandOffset.Y * player.gravDir);

        Vector2 drawPos = realHandWorldPos + gripOffsetAlongHandle + profileFineOffset - Main.screenPosition;

        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color lightTint = Lighting.GetColor((player.Center / 16f).ToPoint());

        drawInfo.DrawDataCache.Add(new DrawData(
            bladeTex, drawPos, null, lightTint, finalRot, origin, scale, fx, 0
        ));

        if (stance.ShowGlowInIdle && profile.BladeGlowTexture is string glowPath)
        {
            Texture2D glowTex = EffectDrawing.Texture(glowPath).Value;
            Color glowColor = profile.BladeGlowStyle?.PrimaryColor ?? profile.SheenColor ?? Color.White;
            float glowPulse = (0.75f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f)) * stance.IdleGlowIntensity;

            drawInfo.DrawDataCache.Add(new DrawData(
                glowTex, drawPos, null, EffectDrawing.Emission(glowColor, glowPulse), finalRot, origin, scale, fx, 0
            ));
        }
    }
}

/// <summary>
/// Отрисовывает световой крест ПЕРЕД парящим персонажем, когда включена молитвенная левитация (PrayerLevitation).
/// </summary>
public sealed class HolyCrossPrayerBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player player = drawInfo.drawPlayer;
        if (!player.TryGetModPlayer(out MeleeIdleStancePlayer sp) || !sp.IsPrayerLevitating)
            return false;

        return ModWeaponProfile.For(player.HeldItem.type) is MeleeWeaponProfile { HolyCrossLight: not null };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (ModWeaponProfile.For(player.HeldItem.type) is not MeleeWeaponProfile { IdleStance: { } stance, HolyCrossLight: { } holyCross })
            return;

        var sp = player.GetModPlayer<MeleeIdleStancePlayer>();
        float time = Main.GlobalTimeWrappedHourly;

        // Минимальное смещение — основной тремор задаётся внутри AppendHolyCrossLightToDrawCache
        float hoverWaveX = MathF.Sin(time * 48f) * 0.45f;
        float hoverWaveY = MathF.Cos(time * 56f) * 0.55f;
        float tiltSway = MathF.Sin(time * 42f) * 0.008f - player.velocity.X * 0.008f;

        float flourishAngle = 0f;
        if (sp.IsFlourishing)
        {
            float ease = 1f - MathF.Pow(1f - sp.FlourishProgress, 2.5f);
            flourishAngle = ease * MathHelper.TwoPi * stance.FlourishSpins * player.direction;
        }

        // По умолчанию: 88px перед персонажем и -80px по Y, чтобы перекладина была чуть выше головы, а клинок уходил вниз
        Vector2 offset = stance.PrayerCrossOffset ?? new Vector2(88f, -80f);
        float crossAngle = stance.PrayerCrossAngle + tiltSway + flourishAngle;

        

        Vector2 crossAnchorScreen = player.MountedCenter
            + new Vector2(offset.X * player.direction + hoverWaveX, offset.Y + hoverWaveY)
            - Main.screenPosition;

        Vector2 forward = crossAngle.ToRotationVector2();
        Vector2 crossHubScreen = crossAnchorScreen + forward * (holyCross.PommelLength * 0.58f);
        Vector2 playerCenterScreen = drawInfo.Position + player.Size * 0.5f - Main.screenPosition;

        float intensity = stance.IdleGlowIntensity > 0f ? stance.IdleGlowIntensity : 0.95f;

        EffectDrawing.AppendPrayerAscensionAuraToDrawCache(
            drawInfo.DrawDataCache,
            playerCenterScreen,
            crossHubScreen,
            player.direction,
            holyCross.OuterColor ?? new Color(255, 175, 34),
            holyCross.InnerColor ?? new Color(255, 228, 98),
            holyCross.CoreColor ?? new Color(255, 250, 215),
            intensity * 0.85f
        );

        EffectDrawing.AppendHolyCrossLightToDrawCache(
            drawInfo.DrawDataCache,
            crossAnchorScreen,
            crossAngle,
            in holyCross,
            intensity
        );
    }
}

/// <summary>
/// Отрисовывает световой крест в передней руке, если включена обычная стойка без PrayerLevitation.
/// </summary>
public sealed class HolyCrossIdleLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player player = drawInfo.drawPlayer;
        if (!player.TryGetModPlayer(out MeleeIdleStancePlayer sp) || !sp.IsInIdleStance || sp.IsPrayerLevitating)
            return false;

        return ModWeaponProfile.For(player.HeldItem.type) is MeleeWeaponProfile { HolyCrossLight: not null };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (ModWeaponProfile.For(player.HeldItem.type) is not MeleeWeaponProfile { IdleStance: { } stance, HolyCrossLight: { } holyCross })
            return;

        var sp = player.GetModPlayer<MeleeIdleStancePlayer>();
        bool flip = player.direction < 0;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * stance.BreathSpeed) * stance.BreathAmplitude;
        float flourishAngle = 0f;
        if (sp.IsFlourishing)
        {
            float ease = 1f - MathF.Pow(1f - sp.FlourishProgress, 2.5f);
            flourishAngle = ease * MathHelper.TwoPi * stance.FlourishSpins * player.direction;
        }

        float baseAngle = flip ? (MathHelper.Pi - stance.BladeAngle) : stance.BladeAngle;
        float worldBladeRot = baseAngle + breath * player.direction + flourishAngle;

        sp.GetArmPose(stance, out var frontStretch, out float frontArmRot, out _, out _);
        Vector2 visualOffset = drawInfo.Position - player.position;
        Vector2 realHandWorldPos = player.GetFrontHandPosition(frontStretch, frontArmRot) + visualOffset;

        Vector2 bladeDir = worldBladeRot.ToRotationVector2();
        Vector2 gripOffsetAlongHandle = stance.ArmAngle.HasValue ? Vector2.Zero : (-bladeDir * 6f);
        Vector2 profileFineOffset = new(stance.HandOffset.X * player.direction, stance.HandOffset.Y * player.gravDir);

        Vector2 drawPos = realHandWorldPos + gripOffsetAlongHandle + profileFineOffset - Main.screenPosition;

        float intensity = stance.IdleGlowIntensity > 0f ? stance.IdleGlowIntensity : 0.88f;
        EffectDrawing.AppendHolyCrossLightToDrawCache(
            drawInfo.DrawDataCache,
            drawPos,
            worldBladeRot,
            in holyCross,
            intensity
        );
    }
}

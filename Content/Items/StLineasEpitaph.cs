#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class StLineasEpitaph : CustomMeleeWeapon
{
    public static readonly string PlaceholderTexture = "Terraria/Images/Item_" + ItemID.Arkhalis;

    private static readonly Color AmberGold = new(255, 175, 34);
    private static readonly Color SeraphicGold = new(255, 228, 98);
    private static readonly Color PureLight = new(255, 250, 215);
    private static readonly Color VigilBronze = new(46, 18, 4);

    private static readonly EffectDrawing.SwingTrailProfile LightSwingTrail = new(
        OuterColor: VigilBronze,
        MidColor: AmberGold,
        CoreColor: PureLight,
        InnerRadiusRatio: 0.16f,
        OuterRadiusRatio: 1.06f,
        ArcLengthRadians: 2.35f,
        Opacity: 0.90f
    );

    private static readonly EffectDrawing.SwingTrailProfile FinisherCrossTrail = LightSwingTrail with
    {
        MidColor = SeraphicGold,
        OuterRadiusRatio = 1.12f,
        ArcLengthRadians = 2.85f,
        Opacity = 0.96f
    };

    public override string Texture => PlaceholderTexture;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = PlaceholderTexture,
        ItemSize = new Point(48, 48),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 20),
        Damage = 152,
        Crit = 14,
        Knockback = 5.2f,
        UseTicks = 23,
        AutoReuse = true,
        Scale = 0.85f,
        DamageType = DamageClass.MeleeNoSpeed,
        SwingSound = SoundID.Item71 with { Pitch = 0.28f, PitchVariance = 0.08f, Volume = 0.85f },

        Length = 228f,
        HitBox = 30f,
        BladeLight = new Vector3(1.0f, 0.84f, 0.35f),
        SheenColor = SeraphicGold,

        IdleStance = new(
            BladeAngle: -MathHelper.PiOver2,
            BreathAmplitude: 0.045f,
            BreathSpeed: 2.4f,
            PostComboFlourishTicks: 22,
            FlourishSpins: 1.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 0.95f,
            PrayerLevitation: true,
            HoverMaxSpeed: 6.4f,
            HoverAcceleration: 0.34f
        ),

        

        HolyCrossLight = new EffectDrawing.HolyCrossLightProfile(
            BladeLength: 228f,
            GuardHalfLength: 74f,
            PommelLength: 52f,
            BladeThickness: 30f,
            GuardThickness: 22f,
            PommelThickness: 20f,
            HubRaysDiameter: 96f,
            TaperPower: 0.70f,
            Instability: 0.75f,
            PulseSpeed: 8.8f,
            OuterColor: AmberGold,
            InnerColor: SeraphicGold,
            CoreColor: PureLight,
            ContrastAuraColor: VigilBronze
        ),

        SwingTrail = LightSwingTrail,

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 110f,
            RadiusAt = static (t, _) => (1.6f + 8.5f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 224, 110, 215), new Color(46, 18, 4, 0), t)
        },

        SwingDust = new(
            PrimaryDustType: DustID.UltraBrightTorch,
            SecondaryDustType: DustID.GoldFlame,
            CountPerTick: 2,
            Scale: 1.05f,
            MinBladeRatio: 0.35f,
            MaxBladeRatio: 1.02f,
            TangentialSpeed: 3.4f,
            PrimaryNoGravity: true,
            SecondaryNoGravity: true
        ),

        HeavySwing = new(
            AfterimageCount: 0,
            HitstopTicks: 3,
            HitstopShake: 2.4f,
            HitFisheyeStrength: 0.28f
        ),

        ComboWindowTicks = 28,
        Combo = new MeleeStroke[]
        {
            // 1. Нисходящий траурный разрез
            new(
                Ready: 1.95f, Drawn: 2.25f, Follow: -1.15f, Rest: -0.85f,
                WindupEnd: 0.20f, CutEnd: 0.72f, ActionTime: 0.24f,
                ReachExtend: 10f
            ),
            // 2. Восходящий обратный росчерк
            new(
                Ready: -1.35f, Drawn: -1.65f, Follow: 1.45f, Rest: 1.05f,
                WindupEnd: 0.18f, CutEnd: 0.70f, ActionTime: 0.22f,
                PerspectiveTilt: 0.22f,
                ReachExtend: 18f
            ),
            // 3. Тяжёлое распятие с полным оборотом
            new(
                Ready: 2.15f, Drawn: 2.55f, Follow: -1.48f, Rest: -1.10f,
                WindupEnd: 0.26f, CutEnd: 0.78f, ActionTime: 0.30f,
                Curve: SwingCurve.HeavyAxe,
                ReachExtend: 34f,
                FullSpinTurns: 1.0f,
                SwingTrail: FinisherCrossTrail
            )
        },

        // ПКМ: дальний колющий выпад световым крестом
        Alternate = new(
            Ready: -0.25f, Drawn: -0.45f, Follow: 0.12f, Rest: 0.05f,
            WindupEnd: 0.24f, CutEnd: 0.74f, ActionTime: 0.26f,
            Curve: SwingCurve.HeavyAxe,
            ReachExtend: 56f
        ),

        Hit = pos =>
        {
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.55f }, pos);
        },

        Critical = pos =>
        {
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    SeraphicGold,
                    peakAlpha: 0.22f,
                    fadeInTicks: 2,
                    fadeOutTicks: 14,
                    worldCenter: pos
                );
            }
        },

        Tooltip = new(
            PrimaryColor: SeraphicGold,
            DarkColor: VigilBronze,
            HighlightColor: PureLight,
            AuraColor: AmberGold,
            OutlineColor: new Color(28, 10, 2),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.7f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 410f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Funerary Radiance", SeraphicGold),
                TooltipEntry.Text("Wields an unstable Latin cross of pure seraphic light with four tapered spires.\nConsecutive strikes destabilize the relic, extending its reach and manifesting angelic glyphs."),

                TooltipEntry.Ability("RMB — Spire Lunge", AmberGold),
                TooltipEntry.Text("Thrusts the luminous cross forward in a piercing lunge, releasing crackling arcs along the blade."),

                TooltipEntry.Quote(
                    "«Carved in light where no stone could endure her name.»"
                )
            }
        )
    };

    private int _lmbStrokeTracker;
    private int _lastAttackTime;

    public override void HoldItem(Player player)
    {
        base.HoldItem(player);
        if (Profile.IdleStance != null)
            Item.noUseGraphic = true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            _lmbStrokeTracker = 0;
            return base.Shoot(player, source, position, velocity, type, damage, knockback);
        }

        int useTicks = Profile.UseTicks ?? 23;
        int windowTicks = Profile.ComboWindowTicks ?? 28;
        if ((int)Main.GameUpdateCount - _lastAttackTime > useTicks + windowTicks)
            _lmbStrokeTracker = 0;

        int stroke = _lmbStrokeTracker;
        _lmbStrokeTracker = (_lmbStrokeTracker + 1) % Profile.ComboCount;
        _lastAttackTime = (int)Main.GameUpdateCount;

        if (stroke == Profile.ComboCount - 1 && Profile.IdleStance is { PostComboFlourishTicks: > 0 } stance)
            player.GetModPlayer<MeleeIdleStancePlayer>().TriggerFlourish(useTicks + stance.PostComboFlourishTicks);

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        if (Profile.HolyCrossLight is not { } holyCross)
            return true;

        var worldProfile = holyCross with
        {
            BladeLength = 54f,
            GuardHalfLength = 18f,
            PommelLength = 12f,
            BladeThickness = 10f,
            GuardThickness = 7f,
            PommelThickness = 6f,
            HubRaysDiameter = 30f,
            Instability = 0.52f
        };

        spriteBatch.End();
        EffectDrawing.DrawHolyCrossLightSword(
            spriteBatch,
            Item.Center - Main.screenPosition,
            -MathHelper.PiOver2 + MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.08f,
            in worldProfile,
            intensity: 1f
        );
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

        return false;
    }
}
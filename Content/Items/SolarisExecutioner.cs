#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Graphics;


namespace helluvia01.Content.Items;

public sealed class SolarisExecutioner : CustomMeleeWeapon
{
    private const string Art = "helluvia01/Content/Assets/SolarisExecutioner/";
    private const string SakuraArt = "helluvia01/Content/Assets/Sakura/";

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        IdleStance = new(
            BladeAngle: -2.25f,
            HandOffset: new Vector2(3f, -2f),
            TwoHanded: false,
            BreathAmplitude: 0.035f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 0.55f
        ),
        Tooltip = new(
            PrimaryColor: new Color(255, 200, 75),    // Расплавленное золото
            DarkColor: new Color(95, 35, 10),         // Обугленная бронза в тени волны
            HighlightColor: new Color(255, 245, 190), // Ослепительный солнечный блик
            AuraColor: new Color(255, 155, 35),       // Янтарная аура
            OutlineColor: new Color(20, 8, 4),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.7f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 480f,
            AbilityMarker: "✦"
        ),

        Charges = new(
            MaxCharges: 3,
            RechargeTicks: 15 * 60,
            UseCooldownTicks: 4 * 60,
            ReadyLabel: "Солнечный рывок",
            ReadyColor: new Color(255, 205, 70)
        ),

        Texture = Art + "SolarisExecutioner",
        BladeGlowTexture = Art + "SolarisExecutionerGlow",
    
        ItemSize = new(232, 173),
        Rarity = ItemRarityID.Red,
        Value = Terraria.Item.sellPrice(gold: 22),
        Damage = 195,
        Crit = 12,
        Knockback = 6.5f,
        UseTicks = 24,
        AutoReuse = true,

        // Точная геометрия под 232x173 с сохранением детализации через Scale = 0.54f
        Grip = new(42, 126),
        TipAngle = -0.71f,
        Length = 195f,
        Scale = 0.54f,
        HeldDistortion = new ScreenDistortionProfile(
            Desaturate: 0.16f,
            BlindspotIntensity: 0.20f
        ),

        // Arcs = new BladeArc[]
        // {
        //     new(
        //         Texture: SakuraArt + "SlashBack",
        //         Top: new(48, 7), Bottom: new(57, 107), Depth: 122,
        //         Lag: 0.05f, Radius: 1.34f, Opacity: 0.55f,
        //         Tint: new Color(45, 16, 6), Emission: false
        //     ),
        //     new(
        //         Texture: SakuraArt + "SlashMid",
        //         Top: new(26, 4), Bottom: new(36, 107), Depth: 120,
        //         Lag: 0.025f, Radius: 1.18f, Opacity: 0.82f,
        //         Tint: new Color(255, 155, 30), Emission: true
        //     ),
        //     new(
        //         Texture: SakuraArt + "SlashMain",
        //         Top: new(93, 3), Bottom: new(8, 108), Depth: 137,
        //         Lag: 0f, Radius: 1.03f, Opacity: 0.96f,
        //         Tint: new Color(255, 235, 150, 230), Emission: true
        //     )
        // },

       SwingTrail = new EffectDrawing.SwingTrailProfile(
            OuterColor: new Color(42, 14, 4),
            MidColor: new Color(255, 160, 28),
            CoreColor: new Color(255, 250, 205),
            InnerRadiusRatio: 0.25f,
            OuterRadiusRatio: 1.21f,
            ArcLengthRadians: 5.95f, // 135° — не оборачивается вокруг игрока с другой стороны
            Opacity: 5.0f            // Значения > 1.0 убивают плавное затухание краёв в шейдере
        ),

        Awakening = new(
            HitsRequired: 6,
            DecayDelayTicks: 240,
            BladeDarkColor: new Color(35, 14, 4),
            BladeGlowColor: new Color(255, 195, 55),
            BladeGlowIntensity: 4.8f,
            AwakenSound: SoundID.Item74 with { Pitch = 0.15f, Volume = 0.8f },
            PlayerAfterimageCount: 8,
            PlayerAfterimageColor: new Color(255, 180, 45),
            PlayerAfterimageOpacity: 0.45f
        ),

        SwingDust = new(
            PrimaryDustType: DustID.GoldFlame,
            SecondaryDustType: DustID.SolarFlare,
            CountPerTick: 3,
            Scale: 1.2f,
            TangentialSpeed: 4.8f
        ),

        SwingSound = SoundID.Item71 with { Pitch = 0.12f, PitchVariance = 0.15f, Volume = 0.65f },

        LaunchEffect = new(
            FlashTexture: null,
            FlashOpacity: 0f,
            FlashScale: 1.0f,
            FlashDuration: 12,
            PunchStrength: 3.5f,
            PunchFrames: 22,
            TipSparkOpacity: 0.92f,
            TipSparkScale: 2.4f,
            FlashDarkColor: new Color(38, 15, 4),
            FlashColor: new Color(255, 175, 40),
            FlashCoreColor: new Color(255, 250, 205),
            DustType: DustID.GoldFlame,
            DustCount: 18,
            DustSpeed: 7.2f,
            DustScale: 1.4f
        ),

        Particles = new(
            Texture: Art + "SolarisStar",
            SmallPetal: Art + "SolarisStar",
            LargePetal: Art + "SolarisStarGlow",
            Tint: new Color(255, 210, 80),
            Scale: 0.65f,
            SwingCount: 5,
            AuraCount: 24,
            AuraRadius: 145f,
            LaunchCount: 6,
            DefeatCount: 6,
            CriticalBurst: 10,
            HitSparks: 10,
            CriticalSparks: 6
        ),

        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: new Color(255, 205, 70),
            SecondaryColor: new Color(255, 110, 18),
            Intensity: 1.55f,          // Вместо 12.45f — уберёт серый выступ за кончик клинка
            Spread: 0.25f,             // Небольшой мягкий контур без «тени» над остриём
            BloomOpacity: 0.42f,       // Чёткий видимый ореол вокруг лезвия
            HaloRadiusMult: 1.35f,     // Теперь честно регулирует диаметр круга вокруг меча
            CenterBias: 0.0f,          // 0.0 = центр круга ровно посередине всего клинка, а не у гарды
            PulseSpeed: 8.5f,
            PulseAmplitude: 0.16f,
            WorldLight: new Vector3(1.1f, 0.75f, 0.2f),
            TightContour: true         // Обязательно true, чтобы контур не растягивался от рукояти
        ),

        SpecialGlowStyle = new EffectDrawing.GlowStyleProfile(
            ShaderKey: "helluvia01:SolarRiftShader",
            PrimaryColor: new Color(255, 200, 56),
            SecondaryColor: new Color(255, 92, 10),
            Intensity: 6.25f,
            Spread: 0.85f,
            BloomOpacity: 0.45f,
            HaloRadiusMult: 1.40f,
            WorldLight: new Vector3(1.4f, 0.85f, 0.25f)
        ),

        Aura = BladeParticles.Aura,
        Hit = p => BladeParticles.Hit(p, false),
        Critical = p => BladeParticles.Hit(p, true),
        Defeat = BladeParticles.Cyclone,
        CriticalInterval = 5,
        BroadcastHits = true,

        // 4-ударное режущее комбо с широкими горизонтальными взмахами
        Combo = new MeleeStroke[]
        {
            new(
                Ready: -1.45f, Drawn: -2.45f, Follow: 2.35f, Rest: 1.55f,
                WindupEnd: 0.16f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.64f
            ),
            new(
                Ready: 1.55f, Drawn: 2.50f, Follow: -2.40f, Rest: -1.45f,
                WindupEnd: 0.15f, CutEnd: 0.72f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.64f
            ),
            new(
                Ready: 1.35f, Drawn: 2.25f, Follow: -2.15f, Rest: -1.25f,
                WindupEnd: 0.18f, CutEnd: 0.74f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.35f
            ),
            new(
                Ready: -1.50f, Drawn: -2.40f, Follow: 2.45f, Rest: 1.35f,
                WindupEnd: 0.26f, CutEnd: 0.78f, ActionTime: 0.50f,
                Curve: SwingCurve.Standard,
                PerspectiveTilt: 0.58f,
                FullSpinTurns: 1.0f,
                SwingTrail: new EffectDrawing.SwingTrailProfile(
                    OuterColor: new Color(42, 14, 4),
                    MidColor: new Color(255, 160, 28),
                    CoreColor: new Color(255, 250, 205),
                    InnerRadiusRatio: 0.22f,
                    OuterRadiusRatio: 1.06f,
                    ArcLengthRadians: 3.60f,
                    Opacity: 1.0f
                )
            )
        },

        HeavySwing = new(
            AfterimageCount: 7,
            AfterimageStep: 0.026f,
            AfterimageColor: new Color(110, 45, 10),
            AfterimageOpacity: 0.50f,
            WindupGlow: true,
            WindupColor: new Color(255, 190, 50),
            HitstopTicks: 5,
            HitstopShake: 4.2f
        ),

        Alternate = new(ContactDamage: false),

        Crescent = new(
            Speed: 8f,
            ForwardAcceleration: 1.05f,
            Lifetime: 50,
            DamageMultiplier: 1.25f,
            Penetrate: -1,
            HitCooldown: -1,
            Hitbox: new(NoseOffset: 26f, TailOffset: -74f, HalfWidth: 205f, Thickness: 54f, ScaleWithArc: false),
            TileCollision: true,
            BloomOnHit: false,
            BloomOnTile: true,
            BloomDamage: 0.55f,

            Texture: Art + "SolarisCrescent",
            GlowTexture: Art + "SolarisCrescentGlow",
            Opacity: 0.96f,
            Tint: Color.White,
            GlowTint: new Color(255, 205, 70),
            GlowIntensity: 2.35f,
            GlowScale: 1.2f,

            LaunchSound: SoundID.Item71 with { Pitch = 0.28f },
            Light: new(1.0f, 0.75f, 0.25f),

            ArcScale: 5.4f,
            StartScale: 0.35f,
            ExpandTicks: 14,
            FadeInTicks: 7,
            FadeOutTicks: 12,

            TrailStartColor: new Color(255, 195, 55, 220),
            TrailEndColor: new Color(35, 12, 4, 160),
            EdgeTrailTexture: "helluvia01/Content/Particles/ShotgunTrailGradient",
            EdgeTrailColor: new Color(255, 185, 45),
            EdgeTrailOffset: new(-22f, 20f),
            EdgeTrailWidth: 13f,
            EdgeTrailLength: 22,

            EdgeSparkTexture: null,
            EdgeSparkColor: new Color(255, 165, 30),
            EdgeSparkCoreColor: new Color(255, 245, 200),
            EdgeSparkFadeInTicks: 16f,
            EdgeSparkScale: 0.22f,

            DeathFlash: new(
                Texture: Art + "SolarisStarGlow",
                Scale: 2.2f,
                Opacity: 0.92f,
                Duration: 18,
                DarkColor: new Color(38, 15, 4),
                Color: new Color(255, 185, 45),
                CoreColor: new Color(255, 250, 210),
                RotationSpeed: 0.03f,
                InheritProjectileAngle: true
            ),

            FlightDust: new(
                DustType: DustID.GoldFlame,
                CountPerTick: 12,
                Scale: 1.15f,
                VelocityInherit: -0.22f,
                SpreadSpeed: 5.2f,
                NoGravity: true
            ),

            ImpactSlash: new(
                Texture: Art + "SolarRiftSlash",
                Length: 175f,
                Width: 52f,
                Duration: 20,
                AngleJitter: 0.55f,
                DarkColor: new Color(35, 12, 4),
                Color: new Color(255, 185, 45),
                CoreColor: new Color(255, 248, 205)
            ),

            GlowStyle: new EffectDrawing.GlowStyleProfile(
                PrimaryColor: new Color(255, 195, 55),
                SecondaryColor: new Color(255, 95, 12),
                Intensity: 1.55f,
                Spread: 1.45f,
                BloomOpacity: 0f,          // Выключаем круглый блум — теперь свечение идёт строго по дуге!
                CoreWhiteness: 0.72f,
                CoreOpacity: 1.0f,
                PulseSpeed: 16f,
                PulseAmplitude: 0.12f,
                WorldLight: new Vector3(1.2f, 0.8f, 0.22f)
            ),

            HeatDistortion: new(
                Intensity: 2.2f,
                ForwardOffset: 9f,
                Thickness: 14f
            ),

            Bloom: new(
                Radius: 75,
                Lifetime: 26,
                Texture: Art + "SolarisStarGlow",
                Spark: Art + "SolarisStarGlow",
                Sound: SoundID.Item14 with { Pitch = 0.25f, Volume = 0.85f },
                Light: new(1.25f, 0.85f, 0.25f),
                Tint: Color.White,
                GlowTint: new Color(255, 195, 55),
                Scale: 1.05f,
                ImplosionTicks: 6,
                FlashTexture: Art + "SolarisLaunch",
                RiftTexture: Art + "SolarRiftSlash",
                DarkColor: new Color(38, 15, 4),
                RayCount: 10,
                ShockwaveScale: 1.15f
            )

        ),
        

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 140f,
            RadiusAt = static (t, _) => (2f + 12f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 215, 95, 220), new Color(160, 65, 10, 0), t)
        },

        BladeLight = new(0.95f, 0.68f, 0.20f),
        SheenColor = new Color(255, 235, 150),
        ChargeTexture = Art + "SolarisStarGlow"
    };

    public override bool CanUseItem(Player player)
    {
        if (!base.CanUseItem(player))
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<SolarRiftDash>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges
            && !player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges))
            return false;

        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                if (Profile.Charges is { } charges
                    && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                    return false;

                var combo = player.GetModPlayer<MeleeComboPlayer>();
                bool empowered = combo.IsAwakened;
                if (empowered)
                {
                    while (combo.DrainAwakeningForSpin()) { }
                }

                Vector2 dashDir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(source, player.MountedCenter, dashDir,
                    ModContent.ProjectileType<SolarRiftDash>(),
                    damage, knockback, player.whoAmI,
                    ai0: empowered ? 1f : 0f,
                    ai1: Type);
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }
}
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Terraria.Audio;
using System.Collections.Generic;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Items;

public sealed class CrimsonAvenger : CustomMeleeWeapon
{

    private const string Art = "helluvia01/Content/Assets/CrimsonAvenger/";

    

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Tooltip = new(
            PrimaryColor: new Color(215, 20, 44),    // Насыщенный кроваво-красный перелив
            DarkColor: new Color(115, 8, 22),       // Глубокий черно-бордовый оттенок в тени волны
            HighlightColor: new Color(255, 115, 135), // Яркий алый блик по буквам и ромбу разделителя
            AuraColor: new Color(220, 18, 42),      // Пульсирующее багровое свечение позади названия
            OutlineColor: new Color(22, 2, 6),      // Тёмная обводка букв для контраста
            WaveSpeed: 4.8f,
            BobAmplitude: 0.8f,
            EmberCount: 12,                          // 6 парящих алых искр над названием
            ShowDivider: true,                      // Градиентная линия с ромбом сразу после цитаты
            DividerWidth: 520f,                     // Ширина разделителя под длинные строки описания
            AbilityMarker: "❖"                      // Мягкая подсветка строк способностей
        ),

        Texture = Art + "CrimsonAvenger",
        ItemSize = new(140, 104), // Подставь размер PNG самого топора
        Rarity = ItemRarityID.Red,
        Value = Terraria.Item.sellPrice(gold: 20),
        Damage = 180,
        Crit = 8,
        Knockback = 7.5f,
        UseTicks = 32,
        AutoReuse = true,

        // Подгони Grip (пиксель рукояти на PNG) и Length (длина от рукояти до лезвия) под свой спрайт
        // Навершие в левом верхнем углу (24, 22), лезвие в правом нижнем -> положительный TipAngle
        Grip = new(40, 70),
        TipAngle = 0.58f,
        Length = 114f,
        Scale = 1.1f,
        BladeGlowTexture = Art + "CrimsonAvengerGlow",
        BladeGlowStyle = EffectDrawing.GlowPresets.CrimsonBlade,
        HeldDistortion = new ScreenDistortionProfile(
            Desaturate: 0.16f,
            BlindspotIntensity: 0.20f
        ),
        // Arcs = new BladeArc[]
        // {
        //     // Широкий тёмно-бордовый фоновый шлейф с небольшим отставанием
        //     new(
        //         Texture: "helluvia01/Content/Assets/Sakura/SlashBack",
        //         Top: new(48, 7), Bottom: new(57, 107), Depth: 122,
        //         Lag: 0.055f, Radius: 1.38f, Opacity: 0.55f,
        //         Tint: new Color(95, 10, 22), Emission: false
        //     ),
        //     // Средний насыщенный багровый слой
        //     new(
        //         Texture: "helluvia01/Content/Assets/Sakura/SlashMid",
        //         Top: new(26, 4), Bottom: new(36, 107), Depth: 120,
        //         Lag: 0.028f, Radius: 1.20f, Opacity: 0.78f,
        //         Tint: new Color(210, 22, 42), Emission: true
        //     ),
        //     // Передняя острая ало-белая режущая кромка прямо по контуру лезвия
        //     new(
        //         Texture: "helluvia01/Content/Assets/Sakura/SlashMain",
        //         Top: new(93, 3), Bottom: new(8, 108), Depth: 137,
        //         Lag: 0f, Radius: 1.04f, Opacity: 0.95f,
        //         Tint: new Color(210, 22, 52, 220), Emission: true
        //     )
        // },
        SwingTrail = new EffectDrawing.SwingTrailProfile(
            OuterColor: new Color(32, 3, 8),         // Глубокий черно-бордовый внешний край
            MidColor: new Color(220, 18, 42),        // Насыщенный кроваво-алый поток
            CoreColor: new Color(255, 205, 215),     // Раскалённая бело-розовая режущая кромка
            InnerRadiusRatio: 0.36f,                 // Подогнано под широкий обух и лезвие топора
            OuterRadiusRatio: 1.05f,
            ArcLengthRadians: 2.95f,                 // Широкая тяжёлая дуга под кривую HeavyAxe
            Opacity: 8.5f
        ),

        Awakening = new(
            HitsRequired: 8,
            DecayDelayTicks: 240,
            BladeDarkColor: new Color(40, 2, 8),
            BladeGlowColor: new Color(225, 18, 42),
            BladeGlowIntensity: 7.85f,
            AwakenSound: SoundID.Item74 with { Pitch = -0.35f, Volume = 0.75f },
            PlayerAfterimageCount: 15,
            PlayerAfterimageColor: new Color(180, 15, 35),
            PlayerAfterimageOpacity: 0.48f,
            AwakenedDistortion: new ScreenDistortionProfile(
                Desaturate: 0.44f,
                FocusWarp: 0.24f,
                BlindspotIntensity: 0.36f
            )
        ),

        SwingDust = new(
            PrimaryDustType: DustID.CrimsonTorch,
            SecondaryDustType: DustID.SomethingRed,
            CountPerTick: 3,
            Scale: 1.3f,
            TangentialSpeed: 4.2f
        ),
        SwingSound = new SoundStyle(Art + "CrimsonSwing")
        {
            Volume = 0.45f,          // Громкость (0.0f .. 1.0f+)
            Pitch = -0.1f,          // Базовая высота тона (отрицательная делает звук тяжелее и ниже)
            PitchVariance = 0.18f,  // Случайный разброс тона при каждом взмахе, чтобы звук не приедался
            MaxInstances = 4        // Сколько копий звука могут играть одновременно (важно для быстрого вихря ПКМ)
        },

        LaunchEffect = new(
            FlashOpacity: 0.17f,
            TipSparkOpacity: 0.95f,
            PunchStrength: 3.4f,
            PunchFrames: 26,
            FlashScale: 4.25f,
            TipSparkScale: 3.4f,                     // Возвращает прошлую искру на кончике самого топора
            FlashTexture: null,      // Своя текстура креста (или null, чтобы взять ChargeTexture)
            FlashDuration: 18,
            FlashDarkColor: new Color(35, 3, 8),
            FlashColor: new Color(195, 14, 34),
            FlashCoreColor: new Color(255, 145, 160),
            DustType: DustID.CrimsonTorch,
            DustCount: 16,
            DustSpeed: 6.5f,
            DustScale: 1.45f
        ),
       

        Particles = new(
            Texture: Art + "CrimsonStar",
            SmallPetal: Art + "Star",
            LargePetal: Art + "CrimsonStar8",
            Tint: new Color(235, 30, 50),
            Scale: 1.15f,
            SwingCount: 6,        // Плотность искр вдоль дуги при взмахе
            AuraCount: 38,
            AuraRadius: 160f,
            LaunchCount: 5,       // Выброс частиц в момент запуска BladeCrescent
            DefeatCount: 5,
            CriticalBurst: 14,
            HitSparks: 14,
            CriticalSparks: 7
        ),
  
        Aura = BladeParticles.Aura,
        Hit = p => BladeParticles.Hit(p, false),
        Critical = p => BladeParticles.Hit(p, true),
        Defeat = BladeParticles.Cyclone,
        CriticalInterval = 6,
        BroadcastHits = true,

        // На каждом ударе задан ActionTime — в этот момент вылетает прожектайл из Crescent
       Combo = new MeleeStroke[]
        {
            // 1. Тяжёлый диагональный удар сверху вниз
            new(
                Ready: -1.15f, Drawn: -2.05f, Follow: 1.35f, Rest: 1.05f,
                WindupEnd: .30f, CutEnd: .72f, ActionTime: .50f,
                Curve: SwingCurve.HeavyAxe
            ),

            // 2. Горизонтальный разворотный вихрь наотмашь в 2.5D-перспективе
            new(
                Ready: 1.25f, Drawn: 2.35f, Follow: -2.15f, Rest: -1.35f,
                WindupEnd: .26f, CutEnd: .72f, ActionTime: .48f,
                Curve: SwingCurve.HeavyAxe,
                PerspectiveTilt: 0.52f
            ),

            // 3. Финишер: полный 360°-прокрут за спиной и вертикальный разруб
            new(
                Ready: -1.35f, Drawn: -2.25f, Follow: 1.65f, Rest: .95f,
                WindupEnd: .38f, CutEnd: .76f, ActionTime: .56f,
                Curve: SwingCurve.HeavyAxe,
                FullSpinTurns: 1.0f,
                SwingTrail: new EffectDrawing.SwingTrailProfile(
                    OuterColor: new Color(32, 3, 8),
                    MidColor: new Color(235, 22, 48),
                    CoreColor: new Color(255, 220, 225),
                    InnerRadiusRatio: 0.30f,
                    OuterRadiusRatio: 1.38f,
                    ArcLengthRadians: 7.10f,
                    Opacity: 12.0f
                )
            )
        },
        HeavySwing = new(
        AfterimageCount: 9,
        AfterimageStep: 0.028f,
        AfterimageColor: new Color(85, 6, 16),
        AfterimageOpacity: 0.55f,
        WindupGlow: true,
        WindupColor: new Color(220, 18, 42),
        HitstopTicks: 9,
        HitstopShake: 5.8f,
        SwingDistortion: new ScreenDistortionProfile(
                Desaturate: 0.36f,
                FocusWarp: 0.32f,
                BlindspotIntensity: 0.28f
            ),
            ImpactFrameTicks: 0,
            HitFisheyeStrength: 0.36f
        ),

        // Включает поддержку ПКМ в CustomMeleeWeapon
        Alternate = new(ContactDamage: false),

        // Настройка прожектайла как у Terra Blade (подставь путь к своей текстуре в Texture)
       Crescent = new(
        
        Speed: 1f,                    // Стартовая скорость (медленный вылет)
        ForwardAcceleration: 0.78f,   // Плавный разгон вперёд
        Lifetime: 53,                 // Пролетает ~1350 px (~75–80% широкого экрана)
        DamageMultiplier: 0.9f,
        Penetrate: -1,      // -1 = пролетает сквозь всех мобов (или укажи конкретное число, например 5)
        HitCooldown: -1,    // -1 = бьёт каждого моба 1 раз за полёт (или например 15 тиков для повторного урона)
        
        Hitbox: new(
        NoseOffset: 24f,
        TailOffset: -75f,
        HalfWidth: 195f,
        Thickness: 56f,
        ScaleWithArc: false // Размеры заданы напрямую в пикселях (учитывается только анимация появления/сжатия)
        ),
        
        TileCollision: true,
        BloomOnHit: false,
        BloomOnTile: true,
        BloomDamage: 0.6f,

        DeathFlash: new(
            Texture: Art + "CrimsonStar",                 // Или Art + "CrimsonCross" — любая текстура из папки оружия
            Scale: 2.85f,                          // Регулирует итоговый размер вспышки
            Opacity: 0.92f,                        // Регулирует прозрачность
            Duration: 21,                          // Скорость раскрытия и затухания
            DarkColor: new Color(35, 3, 8),        // Тёмный контрастный контур
            Color: new Color(205, 16, 38),         // Насыщенный кроваво-красный цвет
            CoreColor: new Color(255, 190, 200),   // Светлая сердцевина
            RotationSpeed: 0.02f,                  // Лёгкое вращение при затухании (0f — неподвижно)
            InheritProjectileAngle: true
        ),
        Bloom: new(
            Radius: 65,
            Lifetime: 26,
            Texture: Art + "CrimsonStar",
            Spark: Art + "CrimsonStar8",
            Sound: SoundID.Item14 with { Pitch = -0.25f, Volume = 0.85f },
            Light: new(0.95f, 0.15f, 0.22f),
            Tint: Color.White,
            GlowTint: new Color(235, 25, 50),
            Scale: 0.65f,
            SpikeCount: 5,
            SpikeTexture: Art + "CrimsonSpike",
            SpikeGlowTexture: Art + "CrimsonSpikeGlow",
            SpikeScale: 0.85f,
            SpikeSpread: 2.95f,
            SpikesOutward: true
        ),

        FlightDust: new(
            DustType: DustID.CrimsonTorch, // Яркие алые светящиеся частицы
            CountPerTick: 15,           // Достаточно плотно для двух линий V, но не забивает пул пыли
            Scale: 1.15f,               // Чуть компактнее, чтобы читались отдельные потоки
            VelocityInherit: -0.23f,    // Лёгкий срыв назад относительно полёта клинка
            ReverseFlow: true,          // Вектор обтекания направлен назад и в стороны от дуги
            SpreadSpeed: 5.8f,          // Сильный разлёт по бокам — формирует широкий угол V
            NoGravity: true      
                   // Симметричные верхний и нижний «усы» без провисания вниз
        ),
        ImpactSlash: new(
            Texture: Art + "ImpactSlash",
            Length: 195f,
            Width: 48f,
            Duration: 26,
            AngleJitter: 0.45f,
            DarkColor: new Color(26, 2, 7),
            Color: new Color(210, 18, 40),
            CoreColor: new Color(255, 180, 190)
        ),

        Texture: Art + "CrimsonSlash",
        Opacity: 0.8f,

        GlowTexture: Art + "CrimsonSlashGlow", // <-- Имя твоей новой светлой текстуры
        Tint: Color.White,
        GlowTint: new Color(255, 65, 90),      // Цвет свечения ярких областей (можно сделать теплее/светлее, например (255, 110, 125))
        GlowIntensity: 2.9f,
        GlowScale: 1.0f,
        
        GlowStyle: new EffectDrawing.GlowStyleProfile(
            PrimaryColor: new Color(255, 45, 75),
            SecondaryColor: new Color(150, 8, 24),
            Intensity: 3.85f,
            Spread: 1.35f,
            BloomOpacity: 0.3f,          // Убирает круглый красный туман, оставляя свечение строго по дуге
            CoreWhiteness: 0.68f,      // Яркая бело-розовая сердцевина по маске CrimsonSlashGlow
            CoreOpacity: 2.0f,
            PulseSpeed: 154f,
            PulseAmplitude: 0.42f,
            WorldLight: new Vector3(0.95f, 0.16f, 0.24f)
        ),

        Ribbon: null,
        LaunchSound: SoundID.Item71,
        Light: new(0.85f, 0.14f, 0.20f),
        ArcScale: 7.5f,
        StartScale: 0.22f,            // Появляется маленьким
        ExpandTicks: 25,              // Быстро раскрывается за 10 тиков
        FadeInTicks: 12,               // Плавно набирает непрозрачность при спавне
        FadeOutTicks: 12,              // Быстро сжимается и гаснет в конце пути
        TrailStartColor: new Color(210, 25, 45, 210), // Начало шлейфа — насыщенный красный
        TrailEndColor: new Color(15, 4, 8, 180),      // Хвост шлейфа — тёмно-чёрный
        EndParticle: Art + "CrimsonParticle",    // Спавнит звезду при исчезновении
        EndParticleCount: 30,
        EndParticleLifetime: 22f,

        EdgeTrailTexture: "helluvia01/Content/Particles/ShotgunTrailGradient",
        EdgeTrailColor: new Color(32, 3, 8),
        EdgeTrailOffset: new(-23f, 20.5f),
        EdgeTrailWidth: 15f,
        EdgeTrailLength: 25,

        EdgeSparkTexture: Art + "CrimsonStar",
        EdgeSparkColor: new Color(190, 12, 32),      // Насыщенный тёмно-красный ореол лучей
        EdgeSparkCoreColor: new Color(255, 165, 175), // Яркая сердцевина звёзд
        EdgeSparkFadeInTicks: 23f,             // Начинает разгораться со второй половины полёта
        EdgeSparkScale: 0.23f,                      
        EdgeSparkCrownCount: 3,
        EdgeSparkCrownSpread: 0.90f,
        EdgeSparkSideScaleRatio: 0.96f,
        EdgeSparkPulseAmplitude: 0.20f,
        EdgeSparkPulseSpeed: 0.95f,
        VibrationStrength: 0.85f,

        Shockwave: new(
        Color: new Color(255, 65, 85),     // Тонкий алый фронт сжатия перед лезвием
        ForwardOffset: 6f,                // Насколько далеко перед остриём летит волна
        Scale: new Vector2(1.82f, 1.10f),  // Узкая по длине (0.52) и чуть шире по размаху (1.10)
        Opacity: 0.12f,
        Emission: true
        )
    ),

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 150f,
            RadiusAt = static (t, _) => (2f + 14f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 90, 100, 220), new Color(140, 15, 30, 0), t)
        },

        BladeLight = new(0.75f, 0.12f, 0.18f),
        SheenColor = new Color(255, 110, 120),
        ChargeTexture = Art + "CrimsonStar"
    };

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
    }

    public override bool CanUseItem(Player player)
    {
        if (!base.CanUseItem(player) || player.ownedProjectileCounts[ModContent.ProjectileType<CrimsonAvengerSpin>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && !player.GetModPlayer<MeleeComboPlayer>().CanStartSpin)
            return false;

        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        // На ПКМ запускаем круговое вращение топора
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                float startAngle = velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();
                Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
                    ModContent.ProjectileType<CrimsonAvengerSpin>(),
                    (int)(damage * 0.75f), knockback * 0.6f, player.whoAmI,
                    ai0: startAngle, ai1: Type);
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    // Двуручный хват в покое, когда топор просто выбран в руках
}
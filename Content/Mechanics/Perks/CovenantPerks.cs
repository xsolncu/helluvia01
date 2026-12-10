#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

/// <summary>
/// SUMI-E INK BLEED (Profane, до 3 рангов)
/// В зоне видимости игрока периодически падает ОДНА большая капля туши, привязанная к миру.
/// Внутри туши игрок получает +20% скорости атаки, +15% урона и +3 HP/сек регена,
/// а враги внутри получают +15% урона и 3% HP/сек регенерации (кроме боссов).
/// </summary>
public sealed class InkBleedCovenantPerk : PerkDefinition
{
    private const string TexInkPool = "helluvia01/Content/Assets/PerkUI/InkPoolBuff";

    // === TUNING PARAMETERS (быстрая настройка) ===
    private const int MaxRankCount = 3;

    // Параметры мировой чернильной лужи
    private const float BasePoolRadiusWorld = 185f;      // Базовый радиус лужи в мире (~11.5 блоков)
    private const float ExtraRadiusPerRank = 45f;        // +45 px (~2.8 блока) к радиусу за ранг
    private const int PoolDurationTicks = 420;           // Длительность существования лужи (7 секунд)
    private const int RespawnDelayTicks = 90;            // Пауза после высыхания перед новой каплей (1.5 сек)

    // Баффы ИГРОКА внутри зоны чернил
    public const float PlayerAttackSpeedBonus = 0.20f;   // +20% скорости атаки
    public const float PlayerDamageBonus = 0.15f;        // +15% ко всему урону
    public const int PlayerLifeRegenPerSec = 3;          // +3 HP/сек регенерации (в Terraria lifeRegen = HP/s * 2)

    // Усиление ВРАГОВ внутри зоны чернил
    public const float EnemyDamageBonus = 0.15f;         // +15% урона врагов (без скорости атаки, чтобы не ломать боссов)
    public const float NonBossRegenPercentPerSec = 0.03f;// 3% макс. HP/сек регенерации обычным мобам (не боссам)
    // ==============================================

    private int _respawnTimer;

    public override string DisplayName => "Sumi-e Ink Bleed";
    public override PerkRarity Rarity => PerkRarity.Profane;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        "Drops a world-anchored pool of abyssal ink within your sight",
        $"Standing in the ink grants +{(int)(PlayerAttackSpeedBonus * 100)}% attack speed, +{(int)(PlayerDamageBonus * 100)}% damage, and +{PlayerLifeRegenPerSec} HP/s regen",
        "Higher ranks expand the ink pool radius"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        "Thick ink obscures projectiles and ground hazards inside the pool",
        $"Enemies in the ink gain +{(int)(EnemyDamageBonus * 100)}% damage; non-boss foes regenerate {(int)(NonBossRegenPercentPerSec * 100)}% max HP/s"
    };

    public override string FlavorQuote => "\"Step into the wet brushstroke—its ink feeds both the painter and the beast.\"";

    public static bool IsPlayerInInk(Player player)
    {
        if (player.GetModPlayer<PerkPlayer>().GetStacks(nameof(InkBleedCovenantPerk)) <= 0)
            return false;

        return CovenantVisualSystem.IsInsideInkPool(player.MountedCenter);
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        if (!CovenantVisualSystem.HasActiveInkPool)
        {
            Vector2 previewPos = player.MountedCenter + new Vector2(player.direction * 140f, 0f);
            CovenantVisualSystem.SpawnWorldInkPool(
                worldPos: previewPos,
                maxRadiusWorld: BasePoolRadiusWorld + ExtraRadiusPerRank * (nextRank - 1),
                durationTicks: 240
            );
        }
    }

    public override void UpdatePassive(Player player, int stacks)
    {
        if (!CovenantVisualSystem.IsInsideInkPool(player.MountedCenter))
            return;

        player.GetAttackSpeed(DamageClass.Generic) += PlayerAttackSpeedBonus;
        player.GetDamage(DamageClass.Generic) += PlayerDamageBonus;
        player.lifeRegen += PlayerLifeRegenPerSec * 2; // В Terraria 2 единицы lifeRegen = 1 HP/сек
    }

    public override void PostUpdate(Player player, int stacks)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        if (CovenantVisualSystem.HasActiveInkPool)
        {
            _respawnTimer = RespawnDelayTicks;

            if (CovenantVisualSystem.TryGetActiveInkPool(out Vector2 poolCenter, out float poolRadius))
            {
                // 1. Падающие вниз капли туши с нижней кромки лужи
                if (Main.rand.NextBool(3))
                {
                    float bottomAngle = Main.rand.NextFloat(MathHelper.Pi * 0.16f, MathHelper.Pi * 0.84f);
                    float edgeDist = poolRadius * Main.rand.NextFloat(0.72f, 0.96f);
                    Vector2 dripPos = poolCenter + bottomAngle.ToRotationVector2() * edgeDist;
                    Vector2 dripVel = new(Main.rand.NextFloat(-0.22f, 0.22f), Main.rand.NextFloat(1.6f, 3.6f));

                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? ParticlePresets.CrimsonNeedle : ParticlePresets.AbyssAsh,
                        dripPos,
                        dripVel,
                        scaleMult: Main.rand.NextFloat(0.65f, 0.95f),
                        lifetimeOverride: Main.rand.Next(22, 36)
                    );
                }

                // 2. Брызги туши из-под ног игрока при движении внутри лужи
                if (player.velocity.LengthSquared() > 2.5f && Main.rand.NextBool(3) &&
                    Vector2.DistanceSquared(player.MountedCenter, poolCenter) <= poolRadius * poolRadius)
                {
                    Vector2 splashVel = new(
                        -player.velocity.X * 0.25f + Main.rand.NextFloat(-1.8f, 1.8f),
                        Main.rand.NextFloat(-3.2f, -1.2f)
                    );
                    ParticleSystem.Spawn(ParticlePresets.CrimsonStar, player.Bottom, splashVel, scaleMult: 0.65f, lifetimeOverride: 16);
                }
            }

            return;
        }

        if (_respawnTimer > 0)
        {
            _respawnTimer--;
            return;
        }

        // Выбираем случайную точку строго в зоне видимости экрана игрока с отступом от краёв
        float zoom = Math.Max(0.5f, Main.GameViewMatrix.Zoom.X);
        float halfVisW = (Main.screenWidth * 0.5f) / zoom;
        float halfVisH = (Main.screenHeight * 0.5f) / zoom;

        float marginX = Math.Min(160f, halfVisW * 0.35f);
        float marginY = Math.Min(140f, halfVisH * 0.35f);

        Vector2 spawnWorldPos = player.MountedCenter + new Vector2(
            Main.rand.NextFloat(-halfVisW + marginX, halfVisW - marginX),
            Main.rand.NextFloat(-halfVisH + marginY, halfVisH - marginY)
        );

        CovenantVisualSystem.SpawnWorldInkPool(
            worldPos: spawnWorldPos,
            maxRadiusWorld: BasePoolRadiusWorld + ExtraRadiusPerRank * (stacks - 1),
            durationTicks: PoolDurationTicks
        );
        _respawnTimer = RespawnDelayTicks;
    }
    public override void CollectPlayerOverheadIcons(Player player, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries)
        {
            if (!CovenantVisualSystem.IsInsideInkPool(player.MountedCenter) || !ModContent.HasAsset(TexInkPool))
                return;

            entries.Add(new OverheadIconEntry(
                Texture: ModContent.Request<Texture2D>(TexInkPool).Value,
                Stacks: stacks,
                CountColor: new Color(245, 185, 195)
            ));
        }

        public override void CollectNpcOverheadIcons(NPC npc, Player localPlayer, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries)
        {
            if (!CovenantVisualSystem.IsInsideInkPool(npc.Center) || !ModContent.HasAsset(TexInkPool))
                return;

            entries.Add(new OverheadIconEntry(ModContent.Request<Texture2D>(TexInkPool).Value));
        }
}
/// <summary>
/// RADIANT STIGMA (Ascendant, до 2 рангов)
/// При критическом ударе на враге резко вспыхивает и быстро угасает солнечная стигма.
/// </summary>
public sealed class RadiantStigmaPerk : PerkDefinition
{
    // === TUNING PARAMETERS (быстрая настройка) ===
    private const int MaxRankCount = 2;

    // Бонусы
    private const float AttackSpeedPerRank = 0.22f;      // +22% скорости атаки за ранг
    private const int CritChancePerRank = 12;            // +12% шанса крита за ранг
    private const float CritBonusDamagePerRank = 0.22f;  // +22% доп. урона при крите за ранг

    // Параметры вспышки на враге
    private const float BaseStigmaScale = 1.45f;         // Размер вспышки на 1-м ранге
    private const float ExtraScalePerRank = 0.35f;       // Прирост размера на 2-м ранге
    private const float StigmaIntensity = 0.95f;         // Яркость вспышки
    private const int StigmaDurationTicks = 46;          // Длительность затухания (~0.75 сек)
    private const int MaxActiveStigmas = 18;             // Максимум одновременных вспышек
    private const int StigmaSpawnCooldownTicks = 6;      // Минимальный интервал между вспышками
    // ==============================================

    private int _lastStigmaTick;

    public override string DisplayName => "Radiant Stigma";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        $"+{(int)(AttackSpeedPerRank * 100)}% melee attack speed and +{CritChancePerRank}% critical strike chance per rank",
        $"Critical strikes detonate a solar stigma for +{(int)(CritBonusDamagePerRank * 100)}% bonus damage per rank"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        $"Critical hits ignite bright solar flares directly on the enemy ({StigmaDurationTicks / 60f:0.00}s)",
        "Overlapping flares obscure the boss's silhouette and attack telegraphs"
    };

    public override string FlavorQuote => "\"You can no longer read the blade that answers you—only the light you carved into its flesh.\"";

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        if (Main.GameUpdateCount % 32 == 0)
        {
            Vector2 dummyPos = player.MountedCenter + new Vector2(player.direction * 140f, -20f) + Main.rand.NextVector2Circular(45f, 45f);
            CovenantVisualSystem.SpawnTargetStigma(
                target: null,
                worldPos: dummyPos,
                scale: BaseStigmaScale + ExtraScalePerRank * (nextRank - 1),
                intensity: StigmaIntensity,
                durationTicks: StigmaDurationTicks,
                maxFlares: MaxActiveStigmas
            );
        }
    }

    public override void UpdatePassive(Player player, int stacks)
    {
        player.GetAttackSpeed(DamageClass.Melee) += AttackSpeedPerRank * stacks;
        player.GetCritChance(DamageClass.Melee) += CritChancePerRank * stacks;
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        if (!hit.Crit)
            return;

        if (Main.myPlayer == player.whoAmI)
        {
            int bonusDmg = Math.Max(1, (int)(damageDone * CritBonusDamagePerRank * stacks));
            player.ApplyDamageToNPC(target, bonusDmg, 0f, player.direction, crit: false);
        }

        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(ParticlePresets.SolarSpark, target.Center, 10 + stacks * 3, 4f, 12f);

            if (Main.myPlayer == player.whoAmI && (int)Main.GameUpdateCount - _lastStigmaTick >= StigmaSpawnCooldownTicks)
            {
                _lastStigmaTick = (int)Main.GameUpdateCount;
                CovenantVisualSystem.SpawnTargetStigma(
                    target: target,
                    worldPos: target.Center + Main.rand.NextVector2Circular(24f, 24f),
                    scale: BaseStigmaScale + ExtraScalePerRank * (stacks - 1),
                    intensity: StigmaIntensity,
                    durationTicks: StigmaDurationTicks,
                    maxFlares: MaxActiveStigmas
                );
            }
        }
    }
}
/// 1. ASHEN TUNNEL VISION (Profane, до 3 рангов)
/// Вокруг периферии экрана и за спиной игрока клубятся ленты пепла и углей,
/// оставляя чистый коридор взгляда в сторону курсора.
/// </summary>
public sealed class AshenTunnelVisionPerk : PerkDefinition
{
    // === TUNING PARAMETERS (быстрая настройка) ===
    private const int MaxRankCount = 3;

    // Бонусы
    private const float MeleeDamagePerRank = 0.24f;      // +24% ближнего урона за ранг
    private const int CritChancePerRank = 10;            // +10% шанса крита за ранг
    private const int HellfireDurationTicks = 210;       // Длительность поджога при крите (в тиках)

    // Штрафы
    private const float MoveSpeedLossPerRank = 0.12f;    // -12% скорости бега за ранг
    private const float DefenseLossPerRank = 0.08f;      // -8% защиты за ранг

    // Параметры визуального эффекта (пепельная завеса)
    private const int BaseRibbonCount = 8;               // Базовое кол-во пепельных шлейфов
    private const int ExtraRibbonsPerRank = 4;           // +4 шлейфа за каждый ранг
    private const float BasePlumeScale = 0.85f;          // Базовый размер клубов пепла
    private const float ExtraPlumeScalePerRank = 0.22f;  // Увеличение размера клубов за ранг
    private const float BaseVeilIntensity = 0.62f;       // Базовая плотность завесы (0..1)
    private const float ExtraIntensityPerRank = 0.14f;   // Прирост плотности за ранг
    private const float AshSwirlSpeed = 1.15f;           // Скорость завихрения пепла
    // ==============================================

    public override string DisplayName => "Ashen Tunnel Vision";
    public override PerkRarity Rarity => PerkRarity.Profane;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        $"+{(int)(MeleeDamagePerRank * 100)}% melee damage and +{CritChancePerRank}% critical strike chance per rank",
        "Critical strikes ignite foes in Hellfire"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        "Swirling ash plumes and ember ribbons shroud your flanks and rear",
        "Higher ranks thicken the ash veil and narrow your clear sightline",
        $"-{(int)(MoveSpeedLossPerRank * 100)}% movement speed and -{(int)(DefenseLossPerRank * 100)}% defense per rank"
    };

    public override string FlavorQuote => "\"Keep your eyes on the throat before you; let the cinders swallow the rest.\"";

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        float aimAngle = (Main.MouseWorld - player.MountedCenter).ToRotation();
        CovenantVisualSystem.RequestAshenVeil(
            aimAngle: aimAngle,
            intensity: BaseVeilIntensity + ExtraIntensityPerRank * nextRank,
            plumeSizeScale: BasePlumeScale + ExtraPlumeScalePerRank * (nextRank - 1),
            ribbonCount: BaseRibbonCount + ExtraRibbonsPerRank * (nextRank - 1),
            swirlSpeed: AshSwirlSpeed
        );
    }

    public override void UpdatePassive(Player player, int stacks)
    {
        player.GetDamage(DamageClass.Melee) += MeleeDamagePerRank * stacks;
        player.GetCritChance(DamageClass.Melee) += CritChancePerRank * stacks;

        float moveMult = Math.Max(0.45f, 1f - MoveSpeedLossPerRank * stacks);
        player.moveSpeed *= moveMult;
        player.maxRunSpeed *= moveMult;
        player.statDefense *= Math.Max(0.50f, 1f - DefenseLossPerRank * stacks);
    }

    public override void PostUpdate(Player player, int stacks)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        float aimAngle = (Main.MouseWorld - player.MountedCenter).ToRotation();
        CovenantVisualSystem.RequestAshenVeil(
            aimAngle: aimAngle,
            intensity: BaseVeilIntensity + ExtraIntensityPerRank * stacks,
            plumeSizeScale: BasePlumeScale + ExtraPlumeScalePerRank * (stacks - 1),
            ribbonCount: BaseRibbonCount + ExtraRibbonsPerRank * (stacks - 1),
            swirlSpeed: AshSwirlSpeed
        );
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        if (!hit.Crit)
            return;

        target.AddBuff(BuffID.OnFire3, HellfireDurationTicks * stacks);
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, target.Center, 8 + stacks * 2, 3f, 8f);
    }
}

/// <summary>
/// 4. SINGULARITY HEARTBEAT (Ascendant, до 2 рангов)
/// Вокруг игрока летает по орбите чёрная дыра с warp-эффектом.
/// На 2-м ранге warp усиливается, появляется вторая противоположная дыра,
/// и они взаимодействуют друг с другом, искажая орбиты и ведя себя менее предсказуемо.
/// </summary>
public sealed class SingularityHeartbeatPerk : PerkDefinition
{
    // === TUNING PARAMETERS (быстрая настройка) ===
    private const int MaxRankCount = 2;

    // Бонусы
    private const float AllDamagePerRank = 0.16f;        // +16% ко всему урону за ранг
    private const int CritChancePerRank = 8;             // +8% шанса крита за ранг

    // Штрафы
    private const float DefenseLossPerRank = 0.08f;      // -8% защиты за ранг
    // ==============================================

    public override string DisplayName => "Singularity Heartbeat";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        "Summons an orbiting singularity with a spatial warp that shreds and pulls foes",
        $"+{(int)(AllDamagePerRank * 100)}% all damage and +{CritChancePerRank}% critical strike chance per rank",
        "Rank II intensifies the warp and spawns a second opposing singularity"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        "Touching an event horizon deals moderate piercing damage to you",
        "At Rank II, both singularities gravitationally perturb each other into erratic orbits",
        $"-{(int)(DefenseLossPerRank * 100)}% defense per rank"
    };

    public override string FlavorQuote => "\"Two hearts in one chest never beat in time.\"";

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        float angle = Main.GameUpdateCount * 0.06f;
        Vector2 pos1 = player.MountedCenter + angle.ToRotationVector2() * 128f;
        ScreenPostProcessSystem.RequestFocusWarp(
            worldCenter: pos1,
            strength: nextRank >= 2 ? 0.95f : 0.65f,
            powerScale: 0.28f,
            maxRadius: 0.30f,
            rise: 0.55f,
            fall: 0.16f
        );
    }

    public override void UpdatePassive(Player player, int stacks)
    {
        player.GetDamage(DamageClass.Generic) += AllDamagePerRank * stacks;
        player.GetCritChance(DamageClass.Generic) += CritChancePerRank * stacks;
        player.statDefense *= Math.Max(0.50f, 1f - DefenseLossPerRank * stacks);
    }

    public override void PostUpdate(Player player, int stacks)
    {
        if (Main.myPlayer != player.whoAmI || player.dead || !player.active)
            return;

        int projType = ModContent.ProjectileType<EventHorizonOrbiter>();
        if (player.ownedProjectileCounts[projType] >= stacks)
            return;

        bool[] slotTaken = new bool[stacks];
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.type == projType)
            {
                int slot = (int)p.ai[0];
                if (slot >= 0 && slot < stacks)
                    slotTaken[slot] = true;
            }
        }

        for (int s = 0; s < stacks; s++)
        {
            if (!slotTaken[s])
            {
                Projectile.NewProjectile(
                    player.GetSource_Misc("helluvia01:SingularityHeartbeat"),
                    player.MountedCenter,
                    Vector2.Zero,
                    projType,
                    155,
                    4f,
                    player.whoAmI,
                    ai0: s
                );
            }
        }
    }
}

public sealed class EventHorizonOrbiter : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    // === TUNING PARAMETERS (быстрая настройка планетарных орбит и воронки) ===
    private const float InnerOrbitRadius = 185f;         // Радиус внутренней орбиты (1-я чёрная дыра, ~11.5 блоков)
    private const float OuterOrbitRadius = 315f;         // Радиус внешней орбиты (2-я чёрная дыра, ~19.7 блоков)
    private const float InnerOrbitSpeed = 0.026f;        // Угловая скорость внутренней дыры
    private const float OuterOrbitSpeed = -0.016f;       // Угловая скорость внешней дыры (медленнее и в противоход)
    private const float AnchorInertiaLerp = 0.14f;       // Инерция центра орбиты: при резком рывке можно задеть дыру
    private const float MaxAnchorLagDistance = 95f;      // Максимальное отставание центра орбиты от игрока

    private const float EventHorizonRadius = 26f;        // Радиус смертельного ядра, задевающего игрока
    private const float VortexOuterDiameter = 215f;      // Внешний диаметр втягивающегося водоворота (в пикселях)
    private const float VortexSwirlSpeed = 3.4f;         // Скорость закручивания водоворота
    private const int VortexInwardWaves = 4;             // Количество сходящихся к центру вихревых волн

    private const int EnemyBaseDamage = 175;             // Базовый урон по врагам
    private const int EnemyHitCooldownTicks = 12;        // Частота ударов по одному врагу

    private const float SelfDamageMaxHpRatio = 0.065f;   // Урон игроку при столкновении (~6.5% от макс. ХП)
    private const int SelfDamageMin = 18;
    private const int SelfDamageMax = 75;

    private const float Rank1WarpStrength = 0.68f;
    private const float Rank2WarpStrength = 1.05f;
    // =========================================================================

    private Vector2 _laggedAnchor;
    private Vector2 _frameStepDelta;
    private float _orbitalAngle;
    private float _radialPerturbation;
    private float _angularPerturbation;
    private bool _initialized;

    private int OrbitSlot => (int)Projectile.ai[0];

    public override void SetDefaults()
    {
        Projectile.width = 92;
        Projectile.height = 92;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = EnemyHitCooldownTicks;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        int stacks = owner.GetModPlayer<PerkPlayer>().GetStacks(nameof(SingularityHeartbeatPerk));
        if (stacks <= 0 || OrbitSlot >= stacks)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;

        if (!_initialized)
        {
            _initialized = true;
            _laggedAnchor = owner.MountedCenter;
            _orbitalAngle = OrbitSlot * MathHelper.Pi;
        }

        // Центр солнечной системы следует за игроком с ограниченной инерцией
        _laggedAnchor = Vector2.Lerp(_laggedAnchor, owner.MountedCenter, AnchorInertiaLerp);
        Vector2 anchorOffset = _laggedAnchor - owner.MountedCenter;
        if (anchorOffset.LengthSquared() > MaxAnchorLagDistance * MaxAnchorLagDistance)
            _laggedAnchor = owner.MountedCenter + anchorOffset.SafeNormalize(Vector2.Zero) * MaxAnchorLagDistance;

        float baseRadius = OrbitSlot == 0 ? InnerOrbitRadius : OuterOrbitRadius;
        float baseSpeed = OrbitSlot == 0 ? InnerOrbitSpeed : OuterOrbitSpeed;

        // Взаимодействие двух планет-сингулярностей на 2-м ранге
        if (stacks >= 2)
        {
            EventHorizonOrbiter? partner = FindPartnerSingularity(owner.whoAmI);
            if (partner != null)
            {
                float dist = Math.Max(64f, Vector2.Distance(partner.Projectile.Center, Projectile.Center));
                float influence = MathHelper.Clamp(340f / dist, 0f, 1.8f);

                float targetRadial = MathF.Sin(Main.GameUpdateCount * 0.03f + OrbitSlot * 2.4f) * 38f * influence;
                float targetAngular = MathF.Cos(Main.GameUpdateCount * 0.025f - OrbitSlot * 1.9f) * 0.011f * influence;

                _radialPerturbation = MathHelper.Lerp(_radialPerturbation, targetRadial, 0.08f);
                _angularPerturbation = MathHelper.Lerp(_angularPerturbation, targetAngular, 0.08f);
            }
        }
        else
        {
            _radialPerturbation = MathHelper.Lerp(_radialPerturbation, 0f, 0.08f);
            _angularPerturbation = MathHelper.Lerp(_angularPerturbation, 0f, 0.08f);
        }

        _orbitalAngle += baseSpeed + _angularPerturbation;
        float currentRadius = Math.Max(70f, baseRadius + _radialPerturbation);

        Vector2 targetPos = _laggedAnchor + _orbitalAngle.ToRotationVector2() * currentRadius;
        _frameStepDelta = targetPos - Projectile.Center;

        // ВАЖНО: velocity оставляем Vector2.Zero, чтобы Terraria не сдвигала снаряд повторно после AI()
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = targetPos;
        Projectile.rotation += OrbitSlot == 0 ? 0.09f : -0.07f;

        Projectile.damage = (int)owner.GetTotalDamage(DamageClass.Generic).ApplyTo(EnemyBaseDamage * (1f + 0.25f * (stacks - 1)));

        PullNearbyEnemies(stacks);
        CheckSelfDamage(owner, stacks);

        if (!Main.dedServ)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                float warpStr = stacks >= 2 ? Rank2WarpStrength : Rank1WarpStrength;
                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: Projectile.Center,
                    strength: warpStr,
                    powerScale: stacks >= 2 ? 0.30f : 0.25f,
                    maxRadius: stacks >= 2 ? 0.36f : 0.28f,
                    rise: 0.50f,
                    fall: 0.16f
                );
            }

            if (Main.rand.NextBool(2))
            {
                float spawnRadius = VortexOuterDiameter * 0.36f;
                Vector2 spawnOffset = Main.rand.NextVector2CircularEdge(spawnRadius, spawnRadius);
                Vector2 inwardVel = (-spawnOffset).SafeNormalize(Vector2.Zero).RotatedBy(0.65f) * Main.rand.NextFloat(2.8f, 5.2f);
                ParticleSystem.Spawn(ParticlePresets.AbyssAsh, Projectile.Center + spawnOffset, inwardVel, scaleMult: 0.8f, lifetimeOverride: 15);
            }
        }
    }

    private EventHorizonOrbiter? FindPartnerSingularity(int ownerIndex)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == ownerIndex && p.whoAmI != Projectile.whoAmI && p.ModProjectile is EventHorizonOrbiter other)
                return other;
        }
        return null;
    }

    private void PullNearbyEnemies(int stacks)
    {
        float pullRadius = 240f + (stacks - 1) * 50f;
        float pullRadiusSq = pullRadius * pullRadius;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.boss || npc.knockBackResist <= 0f)
                continue;

            Vector2 toHole = Projectile.Center - npc.Center;
            float distSq = toHole.LengthSquared();
            if (distSq > 16f && distSq < pullRadiusSq)
            {
                float pullStrength = (1f - MathF.Sqrt(distSq) / pullRadius) * 0.82f * npc.knockBackResist;
                npc.velocity += toHole.SafeNormalize(Vector2.Zero) * pullStrength;
            }
        }
    }

    private void CheckSelfDamage(Player owner, int stacks)
    {
        if (owner.immune || owner.creativeGodMode)
            return;

        if (Vector2.Distance(Projectile.Center, owner.MountedCenter) > EventHorizonRadius)
            return;

        int rawSelfDamage = (int)(owner.statLifeMax2 * (SelfDamageMaxHpRatio + 0.015f * (stacks - 1)));
        int selfDamage = Math.Clamp(rawSelfDamage, SelfDamageMin, SelfDamageMax);
        int hitDir = owner.MountedCenter.X >= Projectile.Center.X ? 1 : -1;

        PlayerDeathReason reason = PlayerDeathReason.ByCustomReason(
            NetworkText.FromLiteral($"{owner.name} flew straight into an Event Horizon.")
        );

        owner.Hurt(reason, selfDamage, hitDir, pvp: false, quiet: false, cooldownCounter: ImmunityCooldownID.General, dodgeable: true);
        owner.velocity = (owner.MountedCenter - Projectile.Center).SafeNormalize(new Vector2(hitDir, -0.4f)) * 7.5f;

        if (!Main.dedServ && Projectile.owner == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.45f, Volume = 0.8f }, Projectile.Center);
            ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: 0.65f, radius: 0.85f, decay: 0.09f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, Projectile.Center, 12, 4f, 10f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D vortex = EffectDrawing.SoftVortexSwirl;

        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 vortexOrigin = vortex.Size() * 0.5f;
        float time = Main.GlobalTimeWrappedHourly;
        float spinDir = OrbitSlot == 0 ? 1f : -1f;
        float baseSpin = time * VortexSwirlSpeed * spinDir + OrbitSlot * 1.8f;
        float pulse = 0.93f + 0.07f * MathF.Sin(time * 8f + OrbitSlot * 2f);

        Color deepCrimson = new(185, 14, 38);
        Color brightCrimson = new(245, 42, 62);
        Color amberGold = new(255, 185, 65);
        Color voidBlack = new(2, 0, 2);

        // 1. Внешнее гравитационное свечение
        Main.EntitySpriteDraw(
            bloom, pos, null,
            EffectDrawing.Emission(deepCrimson, 0.34f * pulse),
            0f, bloom.Size() * 0.5f, (VortexOuterDiameter * 1.15f * pulse) / bloom.Width,
            SpriteEffects.None, 0f
        );

        // 2. Внешний широкий слой водоворота SoftVortexSwirl
        Main.EntitySpriteDraw(
            vortex, pos, null,
            EffectDrawing.Emission(deepCrimson, 0.72f),
            baseSpin * 0.65f, vortexOrigin,
            (VortexOuterDiameter * pulse) / vortex.Width,
            SpriteEffects.None, 0f
        );

        // 3. Пульсирующие волны водоворота, непрерывно сходящиеся от края к горизонту событий
        for (int w = 0; w < VortexInwardWaves; w++)
        {
            float phase = (time * 0.85f + w / (float)VortexInwardWaves) % 1f; // 0 на краю -> 1 в центре
            float collapse = 1f - MathF.Pow(phase, 0.82f);
            float waveDiam = MathHelper.Lerp(EventHorizonRadius * 1.8f, VortexOuterDiameter * 0.92f, collapse);
            float waveAlpha = MathF.Sin(phase * MathHelper.Pi) * 0.88f;
            float waveRot = baseSpin * (1.0f + phase * 0.85f) + w * 2.09f;

            Color waveColor = Color.Lerp(brightCrimson, amberGold, MathF.Pow(phase, 1.3f));

            Main.EntitySpriteDraw(
                vortex, pos, null,
                EffectDrawing.Emission(waveColor, waveAlpha),
                waveRot, vortexOrigin,
                waveDiam / vortex.Width,
                SpriteEffects.None, 0f
            );
        }

        // 4. Фотонное кольцо вокруг горизонта событий
        float horizonDiam = EventHorizonRadius * 2f;
        Main.EntitySpriteDraw(
            bloom, pos, null,
            EffectDrawing.Emission(amberGold, 0.94f),
            0f, bloom.Size() * 0.5f, (horizonDiam * 1.28f) / bloom.Width,
            SpriteEffects.None, 0f
        );

        // 5. Абсолютно чёрное ядро горизонта событий
        Main.EntitySpriteDraw(
            bloom, pos, null,
            EffectDrawing.Surface(voidBlack, 1.0f),
            0f, bloom.Size() * 0.5f, horizonDiam / bloom.Width,
            SpriteEffects.None, 0f
        );

        return false;
    }
}



/// <summary>
/// 3. SEISMIC SUNDERER (Ascendant, до 2 рангов)
/// Каждый 4-й удар разрывает землю, а получение урона вызывает сильный fisheye,
/// пространственный варп вокруг игрока и резкий крест SharpCross с аберрацией.
/// </summary>
public sealed class SeismicSundererPerk : PerkDefinition
{
    // === TUNING PARAMETERS (быстрая настройка) ===
    private const int MaxRankCount = 2;

    // Бонусы
    private const int StrikesPerFissure = 4;             // Разлом каждый N-й удар
    private const float BaseCleaveMult = 1.25f;          // Базовый урон разлома (125% + 40% за ранг)
    private const float ExtraCleavePerRank = 0.40f;
    private const float CleaveRadiusPx = 175f;           // Радиус урона разлома
    private const float KnockbackPerRank = 0.18f;        // +18% отбрасывания за ранг

    // Штрафы и параметры искажения при получении урона
    private const float HurtFisheyeStrength = 1.15f;     // Сильный fisheye при ударе по игроку
    private const float HurtWarpStrength = 0.95f;        // Сила варпа пространства вокруг игрока
    private const float SharpCrossLength = 210f;         // Длина лучей креста SharpCross (в пикселях)
    private const float SharpCrossThickness = 9.0f;      // Толщина лучей креста
    private const float SharpCrossAberration = 6.5f;     // Сила хроматической аберрации креста
    private const int SharpCrossDurationTicks = 36;      // Длительность креста (в тиках)
    // ==============================================

    public override string DisplayName => "Seismic Sunderer";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        $"Every {StrikesPerFissure}th strike tears open a burning fissure dealing {(int)((BaseCleaveMult + ExtraCleavePerRank) * 100)}% AoE damage",
        $"+{(int)(KnockbackPerRank * 100)}% knockback per rank"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        "Taking damage triggers a heavy fisheye distortion, spatial warp, and chromatic SharpCross over you",
        "Natural life regeneration is halved"
    };

    public override string FlavorQuote => "\"The crust remembers every blow until it splits.\"";

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        if (Main.GameUpdateCount % 55 == 0)
        {
            CovenantVisualSystem.SpawnHurtSharpCross(
                worldPos: player.MountedCenter,
                maxLength: SharpCrossLength,
                thickness: SharpCrossThickness,
                aberrationOffset: SharpCrossAberration,
                durationTicks: SharpCrossDurationTicks
            );
            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.55f, radius: 0.95f, decay: 0.08f);
        }
    }

    public override void UpdatePassive(Player player, int stacks)
    {
        player.GetKnockback(DamageClass.Melee) += KnockbackPerRank * stacks;
        if (player.lifeRegen > 0)
            player.lifeRegen /= 2;
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        int counter = player.GetModPlayer<PerkPlayer>().IncrementHitCounter(Name);
        if (counter % StrikesPerFissure != 0)
            return;

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.AddScorchCrack(target.Bottom, scale: 1.05f + 0.25f * stacks, lifeTicks: 220);
            if (Main.myPlayer == player.whoAmI)
                ScreenPostProcessSystem.TriggerFisheye(target.Center, strength: 0.35f, radius: 0.85f, decay: 0.11f);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.3f, Volume = 0.7f }, target.Center);
        }

        if (Main.myPlayer == player.whoAmI)
        {
            int cleave = (int)(damageDone * (BaseCleaveMult + ExtraCleavePerRank * stacks));
            float radiusSq = CleaveRadiusPx * CleaveRadiusPx;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active && !npc.friendly && npc.whoAmI != target.whoAmI &&
                    Vector2.DistanceSquared(npc.Center, target.Center) <= radiusSq)
                {
                    player.ApplyDamageToNPC(npc, cleave, 4f, player.direction, crit: false);
                }
            }
        }
    }

    public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
    {
        if (!Main.dedServ && Main.myPlayer == player.whoAmI)
        {
            // Сильный fisheye + варп вокруг игрока + хроматический крест SharpCross в центре
            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: HurtFisheyeStrength, radius: 1.0f, decay: 0.06f);
            ScreenPostProcessSystem.RequestWorldSpaceWarp(
                worldCenter: player.MountedCenter,
                strength: HurtWarpStrength,
                powerScale: 0.30f,
                maxRadius: 0.75f,
                rise: 0.65f,
                fall: 0.07f
            );
            CovenantVisualSystem.SpawnHurtSharpCross(
                worldPos: player.MountedCenter,
                maxLength: SharpCrossLength,
                thickness: SharpCrossThickness,
                aberrationOffset: SharpCrossAberration,
                durationTicks: SharpCrossDurationTicks
            );
        }
    }
}

/// <summary>
/// ECLIPSE MARTYR (Cataclysmic, 1 ранг)
/// Вокруг персонажа создаётся рунический круг затмения: все сущности внутри (и игрок, и враги)
/// получают усиление урона и критов, боссы регенерируют 0.2% ХП/сек, а все не-боссы и сам игрок
/// получают кровавый щит на 25% от макс. ХП с перезарядкой 12 секунд.
/// </summary>
public sealed class EclipseMartyrPerk : PerkDefinition
{
    private const string TexSanctuary = "helluvia01/Content/Assets/PerkUI/EclipseSanctuaryBuff";
    private const string TexShield = "helluvia01/Content/Assets/PerkUI/BloodShieldBuff";

    // === TUNING PARAMETERS (быстрая настройка круга затмения) ===
    private const int MaxRankCount = 1;

    // Параметры круга
    public const float SanctuaryRadiusPx = 390f;            // Радиус круга вокруг игрока (~21 блок)
    private const float RingRotationSpeed = 0.014f;         // Скорость вращения рунического кольца
    private const float RingVisualIntensity = 0.88f;        // Яркость отрисовки кольца
    private const int RingNodeCount = 10;                   // Количество маяков на кольце

    // Усиление ИГРОКА внутри круга
    public const float SanctuaryDamageBonus = 0.38f;        // +38% урона по целям внутри круга
    public const int SanctuaryCritChanceBonus = 20;         // +20% шанса крита
    public const float SanctuaryCritDamageBonus = 0.35f;    // +35% силы крита

    // Усиление ВРАГОВ и БОССОВ внутри круга
    public const float SanctuaryEnemyDamageBonus = 0.28f;   // +28% урона врагов внутри круга
    public const int SanctuaryEnemyArmorPen = 24;           // Враги игнорируют 24 единицы защиты
    public const float BossRegenPercentPerSec = 0.003f;     // Регенерация боссов в круге: 0.2% макс. ХП/сек
    public const float NonBossRegenPercentPerSec = 0.06f;  // Регенерация обычных мобов в круге: 4% макс. ХП/сек

    // Параметры щита (для игрока и всех врагов, кроме боссов)
    public const float SanctuaryShieldRatio = 0.25f;        // Объём щита: 25% от максимального ХП
    public const int SanctuaryShieldCooldownTicks = 720;    // Перезарядка щита: 12 секунд (720 тиков)

    private const float MaxLifeCapRatio = 0.75f;            // Максимум ХП игрока ограничен 75%
    // ==============================================================

    public override string DisplayName => "Eclipse Martyr";
    public override PerkRarity Rarity => PerkRarity.Cataclysmic;
    public override int MaxStacks => MaxRankCount;

    public override IReadOnlyList<string> BoonLines => new[]
    {
        $"Projects a {SanctuaryRadiusPx / 16f:0}-tile Eclipse Sanctuary around you",
        $"Inside the ring: +{(int)(SanctuaryDamageBonus * 100)}% damage, +{SanctuaryCritChanceBonus}% crit chance, and +{(int)(SanctuaryCritDamageBonus * 100)}% crit damage",
        $"Grants a {(int)(SanctuaryShieldRatio * 100)}% max HP blood shield ({SanctuaryShieldCooldownTicks / 60}s cooldown)"
    };

    public override IReadOnlyList<string> TollLines => new[]
    {
        $"Enemies in the ring also gain +{(int)(SanctuaryEnemyDamageBonus * 100)}% damage, +{SanctuaryEnemyArmorPen} armor pen, and lethal crits",
        $"Bosses regenerate {BossRegenPercentPerSec * 100f:0.0}% max HP/s inside the ring; non-boss foes gain the {(int)(SanctuaryShieldRatio * 100)}% HP shield",
        $"Maximum life is capped at {(int)(MaxLifeCapRatio * 100)}%"
    };

    public override string FlavorQuote => "\"Step into the circle and sharpen both blades—yours and theirs.\"";

    public static bool IsInsideSanctuary(Player player, Vector2 worldPos)
    {
        if (player.GetModPlayer<PerkPlayer>().GetStacks(nameof(EclipseMartyrPerk)) <= 0)
            return false;

        return Vector2.DistanceSquared(player.MountedCenter, worldPos) <= SanctuaryRadiusPx * SanctuaryRadiusPx;
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI)
            return;

        CovenantVisualSystem.RequestSanctuaryRing(
            worldCenter: player.MountedCenter,
            worldRadius: SanctuaryRadiusPx,
            intensity: RingVisualIntensity,
            rotationSpeed: RingRotationSpeed,
            nodeCount: RingNodeCount
        );
    }

    public override void CollectPlayerOverheadIcons(Player player, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries)
        {
            if (ModContent.HasAsset(TexSanctuary))
                entries.Add(new OverheadIconEntry(ModContent.Request<Texture2D>(TexSanctuary).Value));

            if (perkPlayer.BloodShieldHp > 0 && ModContent.HasAsset(TexShield))
            {
                entries.Add(new OverheadIconEntry(
                    Texture: ModContent.Request<Texture2D>(TexShield).Value,
                    Stacks: perkPlayer.BloodShieldHp,
                    CountColor: new Color(255, 225, 145)
                ));
            }
        }

        public override void CollectNpcOverheadIcons(NPC npc, Player localPlayer, PerkPlayer perkPlayer, int stacks, List<OverheadIconEntry> entries)
        {
            if (!IsInsideSanctuary(localPlayer, npc.Center))
                return;

            if (ModContent.HasAsset(TexSanctuary))
                entries.Add(new OverheadIconEntry(ModContent.Request<Texture2D>(TexSanctuary).Value));

            if (npc.TryGetGlobalNPC(out CovenantGlobalNPC covNpc) && covNpc.SanctuaryShieldHp > 0 && ModContent.HasAsset(TexShield))
            {
                entries.Add(new OverheadIconEntry(
                    Texture: ModContent.Request<Texture2D>(TexShield).Value,
                    Stacks: covNpc.SanctuaryShieldHp,
                    CountColor: new Color(255, 195, 155)
                ));
            }
        }

    public override void UpdatePassive(Player player, int stacks)
    {
        int cap = Math.Max(100, (int)(player.statLifeMax2 * MaxLifeCapRatio));
        player.statLifeMax2 = cap;
        if (player.statLife > cap)
            player.statLife = cap;

        player.GetCritChance(DamageClass.Generic) += SanctuaryCritChanceBonus;
    }

    public override void PostUpdate(Player player, int stacks)
    {
        PerkPlayer pp = player.GetModPlayer<PerkPlayer>();

        if (player.dead || !player.active)
        {
            pp.BloodShieldHp = 0;
            pp.BloodShieldCooldown = 0;
            return;
        }

        if (pp.BloodShieldHp <= 0)
        {
            if (pp.BloodShieldCooldown > 0)
            {
                pp.BloodShieldCooldown--;
            }
            else
            {
                pp.BloodShieldHp = Math.Max(1, (int)(player.statLifeMax2 * SanctuaryShieldRatio));
                pp.BloodShieldCooldown = SanctuaryShieldCooldownTicks;

                if (!Main.dedServ && Main.myPlayer == player.whoAmI)
                {
                    CombatText.NewText(player.Hitbox, new Color(255, 195, 85), $"Blood Shield +{pp.BloodShieldHp}");
                    ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, player.MountedCenter, 10, 3f, 8f);
                }
            }
        }

        if (!Main.dedServ && Main.myPlayer == player.whoAmI)
        {
            CovenantVisualSystem.RequestSanctuaryRing(
                worldCenter: player.MountedCenter,
                worldRadius: SanctuaryRadiusPx,
                intensity: RingVisualIntensity,
                rotationSpeed: RingRotationSpeed,
                nodeCount: RingNodeCount
            );
        }
    }

    public override void ModifyIncomingDamage(Player player, ref Player.HurtModifiers modifiers, int stacks)
    {
        // Крит врага срабатывает только если источник урона находится внутри круга затмения
        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? source) &&
            IsInsideSanctuary(player, source.Center) &&
            Main.rand.Next(100) < SanctuaryCritChanceBonus)
        {
            modifiers.FinalDamage *= 1f + SanctuaryCritDamageBonus;
        }

        PerkPlayer pp = player.GetModPlayer<PerkPlayer>();
        if (pp.BloodShieldHp > 0)
        {
            modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
            {
                if (pp.BloodShieldHp <= 0 || info.Damage <= 0)
                    return;

                int absorbed = Math.Min(pp.BloodShieldHp, info.Damage);
                pp.BloodShieldHp -= absorbed;
                info.Damage = Math.Max(1, info.Damage - absorbed);

                if (!Main.dedServ && Main.myPlayer == player.whoAmI)
                {
                    CombatText.NewText(player.Hitbox, new Color(255, 130, 145), $"-{absorbed} Shield");
                    if (pp.BloodShieldHp <= 0)
                        SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.2f, Volume = 0.7f }, player.Center);
                }
            };
        }
    }
}
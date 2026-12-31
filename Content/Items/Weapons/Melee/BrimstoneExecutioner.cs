#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Поддерживает постоянное чёрно-оранжевое первородное горение огромного меча Brimstone Executioner в руках игрока!
/// </summary>
public sealed class BrimstoneExecutionerFlamePlayer : ModPlayer
{
    public override void PostUpdate()
    {
        if (Main.dedServ || !Player.active || Player.dead || Player.invis)
            return;

        if (Player.HeldItem.type != ModContent.ItemType<BrimstoneExecutioner>())
            return;

        if (Player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneExecutionerHoldout>()] > 0)
            return;

        // В покое меч лежит на плече за спиной и постоянно тлеет чёрно-оранжевым пламенем
        float shoulderAngle = Player.direction > 0 ? -2.35f : -0.79f;
        Vector2 dir = shoulderAngle.ToRotationVector2();
        Vector2 bladeMid = Player.MountedCenter + dir * 92f;
        Lighting.AddLight(bladeMid, new Vector3(1.05f, 0.34f, 0.10f));

        if (Main.GameUpdateCount % 3 == 0)
        {
            Vector2 flamePt = Player.MountedCenter + dir * Main.rand.NextFloat(36f, 178f) + Main.rand.NextVector2Circular(12f, 12f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.PrimordialEmberSparkParticle,
                flamePt,
                new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-3.4f, -1.0f)),
                scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                lifetimeOverride: 16
            );
        }
    }
}

/// <summary>
/// Отрисовывает живое чёрно-оранжевое пламя поверх огромного клинка Brimstone Executioner прямо в стойке покоя!
/// </summary>
public sealed class BrimstoneExecutionerIdleFlameLayer : ModSystem
{
    private static readonly Color PitchBlack = new(6, 2, 4);
    private static readonly Color BurgundyFlame = new(176, 18, 28);
    private static readonly Color MoltenOrange = new(255, 134, 24);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int itemType = ModContent.ItemType<BrimstoneExecutioner>();
        int holdoutType = ModContent.ProjectileType<BrimstoneExecutionerHoldout>();
        bool batchOpen = false;
        SpriteBatch sb = Main.spriteBatch;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.invis || p.HeldItem.type != itemType)
                continue;
            if (p.ownedProjectileCounts[holdoutType] > 0)
                continue;

            if (!batchOpen)
            {
                batchOpen = true;
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    Main.Rasterizer,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
            }

            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 1.8f) * 0.025f;
            float shoulderAngle = (p.direction > 0 ? -2.35f : -0.79f) + breath * p.direction;
            Vector2 dir = shoulderAngle.ToRotationVector2();
            Vector2 bladeCenter = p.MountedCenter + dir * 102f;

            // По дефолту меч пылает чёрно-оранжевым первородным огнём!
            EffectDrawing.DrawLiquidElementArc(
                sb,
                worldCenter: bladeCenter,
                rotation: shoulderAngle,
                lengthPx: 175f,
                widthPx: 44f,
                opacity: 0.78f,
                seed: i * 11.7f + 3.1f,
                darkColor: PitchBlack,
                midColor: BurgundyFlame,
                coreColor: MoltenOrange,
                flowSpeed: 8.2f,
                turbulence: 1.35f,
                heat: 0.58f
            );
        }

        if (batchOpen)
            sb.End();
    }
}

/// <summary>
/// Brimstone Executioner — Tier 4 (Post-Brimstone Elemental) огромный оккультный greatsword 3-го уровня коррапта
/// (AlignmentPhase.Apostate, OccultDamageClass, PrimordialFlame).
/// </summary>
public sealed class BrimstoneExecutioner : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/BrimstoneExecutioner/BrimstoneExecutioner";
    public const string GlowAssetPath = "helluvia01/Content/Assets/BrimstoneExecutioner/BrimstoneExecutioner_Glow";

    private static readonly Color PitchBlack = new(8, 2, 4);
    private static readonly Color DarkBurgundy = new(184, 18, 32);
    private static readonly Color MoltenOrange = new(255, 134, 24);
    private static readonly Color FurnaceGold = new(255, 240, 188);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<BrimstoneExecutionerHoldout>();

    // 3-й уровень коррапта: Apostate (-94 .. -70)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was reduced to cinders by the Primordial Flame of the Brimstone Executioner.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 32, 12f, 44f, MoltenOrange, PitchBlack, 0.90f, 10, 22, 1.52f);
        ParticleSystem.SpawnBurst(EffectDrawing.PrimordialAshFlameParticle, pos, 20, 4f, 15f, 0.90f, 1.70f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: MoltenOrange,
            SecondaryColor: DarkBurgundy,
            Intensity: 3.30f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.75f,
            PulseSpeed: 6.8f,
            PulseAmplitude: 0.25f,
            WorldLight: new Vector3(1.12f, 0.36f, 0.10f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.LightPurple,
        Value = Item.sellPrice(gold: 10, silver: 40),
        // Огромный оккультный greatsword Early HM (Post-Brimstone Elemental): 112 урона, 14% крит, быстрые кресты!
        Damage = 112,
        Crit = 14,
        Knockback = 8.8f,
        UseTicks = 15,
        AutoReuse = true,

        // Точная геометрия огромного greatsword 256x256
        Grip = new Vector2(60f, 197f),
        TipAngle = -0.7944f,
        Length = 237f,
        Scale = 0.82f, // По-настоящему огромный двуручник!
        HitBox = 50f,

        BladeLight = new Vector3(1.12f, 0.36f, 0.10f),
        SheenColor = MoltenOrange,
        SwingSound = SoundID.Item71 with { Pitch = -0.28f, PitchVariance = 0.12f, Volume = 0.92f },

        IdleStance = new(
            BladeAngle: -0.82f,
            HandOffset: new Vector2(2f, -4f),
            ArmAngle: -0.78f,
            TwoHanded: true,
            BreathAmplitude: 0.025f,
            BreathSpeed: 1.8f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.85f
        ),

        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 11 * 60, // 11 сек КД на полноэкранный ПКМ-катаклизм
            UseCooldownTicks: 24,
            ReadyLabel: "Primordial Cataclysm",
            ReadyColor: MoltenOrange
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: MoltenOrange,
            DarkColor: new Color(22, 4, 6),
            HighlightColor: FurnaceGold,
            AuraColor: DarkBurgundy,
            OutlineColor: new Color(8, 2, 3),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.74f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 505f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Brimstone Elemental • Occult • Tier 3 Corruption", DarkBurgundy),

                TooltipEntry.Ability("LMB — Brimstone Cross Flurry", MoltenOrange),
                TooltipEntry.Text("Fast cross-cleaves firing twin burning crescents and stacking [c/FF8618:Primordial Flame]."),

                TooltipEntry.Ability("RMB (1.5s Charge • 11s CD) — Primordial Cataclysm", FurnaceGold),
                TooltipEntry.Text("After [c/FFF0BC:1.5s], unleashes a terrain-piercing, screen-wide crescent dealing rapid hits and heavy [c/FF8618:Primordial Flame]."),

                TooltipEntry.Quote(
                    "«Black ash hides the blade; molten orange announces the verdict.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Item.channel = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneExecutionerHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<BrimstoneExecutionerHoldout>(),
                damage,
                knockback * 1.5f,
                player.whoAmI,
                ai0: -1f, // -1f = ПКМ 1.5с заряд -> полноэкранный прожектайл!
                ai1: Type
            );
            return false;
        }

        // Быстрые крестообразные удары ЛКМ (0: \, 1: /, 2: двойной X-разруб!)
        int duration = Math.Max(10, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: duration,
            comboWindowTicks: 34
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<BrimstoneExecutionerHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 16)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.Obsidian, 20);

        int calBrim = MeleeCrossMod.CalamityItem("UnholyCore", "EssenceofHavoc");
        int thorMat = MeleeCrossMod.ThoriumItem("MagmaCore", "InfernoEssence");
        int crossMat = calBrim > 0 ? calBrim : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.AdamantiteBar, 10);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет состоянием Awakening для Prism Odachi (10 ударов -> 12 сек):
/// - +25% скорости бега, +10% скорости атаки, +10% урона;
/// - Во время ПКМ-рывка в Awakening: игнорирует contactDamage + -55% урона от прожектайлов;
/// - Во время Awakening: КД между ПКМ-рывками = 0с, перезарядка заряда ускорена вдвое (12с -> 6с)!
/// </summary>
public sealed class PrismOdachiPlayer : ModPlayer
{
    public const int HitsToAwaken = 10;
    public const int AwakeningDurationTicks = 12 * 60; // 12 секунд
    public const float AwakenedProjectileReduction = 0.55f; // -55% урона от прожектайлов в рывке Awakening!

    public int HitStacks { get; private set; }
    public int AwakeningTicksLeft { get; private set; }
    private int _awakenedDashProtectionTicks;

    public bool IsAwakened => AwakeningTicksLeft > 0;
    public float AwakeningRatio => AwakeningTicksLeft > 0 ? Math.Clamp(AwakeningTicksLeft / (float)AwakeningDurationTicks, 0f, 1f) : 0f;

    public void RegisterOdachiHit()
    {
        if (IsAwakened)
            return;

        HitStacks++;
        if (HitStacks >= HitsToAwaken)
        {
            HitStacks = 0;
            AwakeningTicksLeft = AwakeningDurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.95f }, Player.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.35f, Volume = 0.78f }, Player.MountedCenter);
                Color prism = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly);
                EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 24, 10f, 38f, prism, Color.White, 0.89f, 9, 18, 1.38f);
                ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, Player.MountedCenter, 16, 4f, 15f, 0.75f, 1.45f);
                ParticleSystem.SpawnBurst(EffectDrawing.PrismRoseFlakeParticle, Player.MountedCenter, 12, 3.5f, 13f, 0.70f, 1.35f);
                if (Player.whoAmI == Main.myPlayer)
                    CombatText.NewText(Player.Hitbox, Color.White, "PRISM AWAKENING!", dramatic: true);
            }
        }
    }

    public void KeepAwakenedDashProtection(int ticks = 4)
    {
        if (ticks > _awakenedDashProtectionTicks)
            _awakenedDashProtectionTicks = ticks;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        // В Awakening рывок полностью игнорирует contactDamage!
        if (_awakenedDashProtectionTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_awakenedDashProtectionTicks <= 0)
            return;

        // В Awakening во время рывка входящий урон от прожектайлов снижен на 55%!
        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing) && causing is Projectile hostileProj && hostileProj.hostile)
            modifiers.FinalDamage *= (1f - AwakenedProjectileReduction);
    }

    public override void ResetEffects()
    {
        if (_awakenedDashProtectionTicks > 0)
            _awakenedDashProtectionTicks--;

        if (AwakeningTicksLeft > 0)
            AwakeningTicksLeft--;
    }

    public override void PostUpdateEquips()
    {
        if (!IsAwakened)
            return;

        // +10% скорости атаки во время Awakening!
        if (Player.HeldItem.type == ModContent.ItemType<PrismOdachi>())
            Player.GetAttackSpeed(DamageClass.Melee) += 0.10f;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsAwakened)
            return;

        // +25% скорости бега во время Awakening!
        Player.moveSpeed += 0.25f;
        Player.maxRunSpeed *= 1.18f;
        Player.runAcceleration *= 1.25f;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        // +10% урона во время Awakening!
        if (IsAwakened && item.type == ModContent.ItemType<PrismOdachi>())
            damage *= 1.10f;
    }

    public override void PostUpdate()
    {
        int odachiType = ModContent.ItemType<PrismOdachi>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == odachiType;

        // Во время Awakening: КД между рывками = 0с, а перезарядка каждого заряда ПКМ = ровно 5 секунд (720 -> 300 тиков: +1.4 доп. тика/кадр -> 2.4x скорость)!
        if (IsAwakened && holding && ModContent.GetModItem(odachiType) is PrismOdachi modItem && modItem.Profile.Charges is { } cfg)
        {
            ChargePoolState state = Player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(Player.HeldItem, cfg);
            state.CooldownTimer = 0;
            if (state.Charges < cfg.MaxCharges)
            {
                int extraTicks = (Main.GameUpdateCount % 5 < 2) ? 2 : 1;
                ReduceChargeCooldownOnHitLayer.AdvanceChargePool(Player, Player.HeldItem, cfg, extraTicks);
            }
        }

        // Лёгкое мерцание и блёстки вокруг лезвия в покое
        if (!Main.dedServ && holding && !Player.invis)
        {
            Lighting.AddLight(Player.MountedCenter, EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly * 0.5f).ToVector3() * (IsAwakened ? 1.05f : 0.65f));
            int sparkInterval = IsAwakened ? 4 : 9;
            if (Main.GameUpdateCount % sparkInterval == 0)
            {
                float shoulderAng = Player.direction > 0 ? -2.35f : -0.79f;
                Vector2 pt = Player.MountedCenter + shoulderAng.ToRotationVector2() * Main.rand.NextFloat(38f, 165f) + Main.rand.NextVector2Circular(10f, 10f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.PrismSparkleStarParticle : EffectDrawing.PrismRoseFlakeParticle,
                    pt,
                    new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-2.4f, -0.5f)),
                    scaleMult: Main.rand.NextFloat(0.45f, 0.90f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void UpdateDead()
    {
        HitStacks = 0;
        AwakeningTicksLeft = 0;
        _awakenedDashProtectionTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Периодически прогоняет чистый белый CrossFlare-блик вдоль лезвия Prism Odachi в покое
/// и рисует аккуратный индикатор Awakening (стаки 0..10 или 12с полоска) над игроком!
/// </summary>
public sealed class PrismOdachiVisualOverlay : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int odachiType = ModContent.ItemType<PrismOdachi>();
        int holdoutType = ModContent.ProjectileType<PrismOdachiComboHoldout>();
        int dashType = ModContent.ProjectileType<PrismOdachiDashHoldout>();
        float time = Main.GlobalTimeWrappedHourly;

        SpriteBatch sb = Main.spriteBatch;
        bool open = false;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.invis || p.HeldItem.type != odachiType)
                continue;

            var pp = p.GetModPlayer<PrismOdachiPlayer>();
            bool inIdle = p.ownedProjectileCounts[holdoutType] == 0 && p.ownedProjectileCounts[dashType] == 0;

            if (!open)
            {
                open = true;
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

            // 1. В Awakening: меч светится переливающимся призматическим свечением s_rays (DrawSapphireRays)!
            if (inIdle)
            {
                float breath = MathF.Sin(time * 2.0f) * 0.025f;
                float bladeAng = (p.direction > 0 ? -2.35f : -0.79f) + breath * p.direction;
                Vector2 bladeDir = bladeAng.ToRotationVector2();

                if (pp.IsAwakened)
                {
                    Color rayOuter = EffectDrawing.SamplePrismColor(time * 0.75f);
                    Color rayInner = EffectDrawing.SamplePrismColor(time * 0.75f + 0.35f);
                    float pulse = 0.88f + 0.12f * MathF.Sin(time * 7.5f);

                    // s_rays на цубе (кристалле гарды) и на середине лезвия!
                    EffectDrawing.DrawSapphireRays(
                        sb,
                        (p.MountedCenter + bladeDir * 36f) - Main.screenPosition,
                        diameterPx: 118f * pulse,
                        rotation: time * 1.9f,
                        outerColor: rayOuter,
                        innerColor: rayInner,
                        coreColor: Color.White,
                        intensity: 0.78f,
                        rayDensity: 1.35f,
                        coreRadius: 0.14f
                    );
                    EffectDrawing.DrawSapphireRays(
                        sb,
                        (p.MountedCenter + bladeDir * 112f) - Main.screenPosition,
                        diameterPx: 142f * pulse,
                        rotation: -time * 1.4f,
                        outerColor: rayInner,
                        innerColor: rayOuter,
                        coreColor: Color.White,
                        intensity: 0.68f,
                        rayDensity: 1.25f,
                        coreRadius: 0.12f
                    );
                }

                // Периодический белый CrossFlare, бегущий вдоль лезвия одати в покое
                float cycle = (time * (pp.IsAwakened ? 1.45f : 0.85f) + i * 0.37f) % 1.0f;
                if (cycle < 0.55f)
                {
                    float run01 = cycle / 0.55f;
                    float env = MathF.Sin(run01 * MathHelper.Pi);
                    Vector2 glintWorld = p.MountedCenter + bladeDir * MathHelper.Lerp(32f, 168f, run01);
                    Color tint = EffectDrawing.SamplePrismColor(time * 0.8f + run01);

                    EffectDrawing.DrawSharpCrossFlare(
                        screenPos: glintWorld - Main.screenPosition,
                        forwardRotation: bladeAng + MathHelper.PiOver4,
                        progress: 0.18f,
                        maxLengthPx: (pp.IsAwakened ? 82f : 56f) * env,
                        maxThicknessPx: pp.IsAwakened ? 9.5f : 7.0f,
                        darkColor: new Color(18, 12, 48),
                        glowColor: tint,
                        coreColor: Color.White,
                        opacity: env,
                        crossRatio: 0.92f
                    );
                }
            }

            // 2. Индикатор стаков Awakening (0..10) или активной полоски 12с для локального игрока
            if (p.whoAmI == Main.myPlayer && (pp.IsAwakened || pp.HitStacks > 0))
            {
                Vector2 topScreen = p.Top + new Vector2(0f, -26f) - Main.screenPosition;
                Color prism = EffectDrawing.SamplePrismColor(time * 1.1f);
                string label = pp.IsAwakened ? "✦ AWAKENED ✦" : $"✦ {pp.HitStacks}/{PrismOdachiPlayer.HitsToAwaken}";
                DynamicSpriteFont font = FontAssets.MouseText.Value;
                Vector2 sz = font.MeasureString(label);
                Vector2 orig = sz * 0.5f;
                float sc = pp.IsAwakened ? 0.84f : 0.76f;

                sb.DrawString(font, label, topScreen + new Vector2(-1.5f, 0f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, label, topScreen + new Vector2(1.5f, 0f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, label, topScreen + new Vector2(0f, -1.5f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, label, topScreen + new Vector2(0f, 1.5f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, label, topScreen, pp.IsAwakened ? Color.Lerp(prism, Color.White, 0.45f) : prism, 0f, orig, sc, SpriteEffects.None, 0f);

                float fill = pp.IsAwakened ? pp.AwakeningRatio : (pp.HitStacks / (float)PrismOdachiPlayer.HitsToAwaken);
                Texture2D rib = EffectDrawing.SoftBeamRibbon;
                Vector2 ribOrig = new(0f, rib.Height * 0.5f);
                const float barW = 54f;
                Vector2 left = topScreen + new Vector2(-barW * 0.5f, 12f);
                sb.Draw(rib, left - new Vector2(1f, 0f), null, EffectDrawing.Surface(new Color(16, 10, 42), 0.86f), 0f, ribOrig, new Vector2((barW + 2f) / rib.Width, 5.0f / rib.Height), SpriteEffects.None, 0f);
                sb.Draw(rib, left, null, EffectDrawing.Emission(prism, 0.96f), 0f, ribOrig, new Vector2((barW * fill) / rib.Width, 3.0f / rib.Height), SpriteEffects.None, 0f);
                sb.Draw(rib, left, null, EffectDrawing.Emission(Color.White, 0.82f), 0f, ribOrig, new Vector2((barW * fill) / rib.Width, 1.4f / rib.Height), SpriteEffects.None, 0f);
            }
        }

        if (open)
            sb.End();
    }
}

/// <summary>
/// Prism Odachi — Tier 4 (#19, Post-Queen Slime / Hallow) изящная двуручная призматическая катана.
/// </summary>
public sealed class PrismOdachi : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/PrismOdachi/PrismOdachi";
    public const string GlowAssetPath = "helluvia01/Content/Assets/PrismOdachi/PrismOdachi_Glow";

    private static readonly Color PrismCyan = new(102, 232, 255);
    private static readonly Color PrismRose = new(255, 118, 224);
    private static readonly Color PrismWhite = new(252, 250, 255);

    protected override int SwingType => ModContent.ProjectileType<PrismOdachiComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: PrismCyan,
            SecondaryColor: PrismRose,
            Intensity: 1.05f,
            Spread: 0.28f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.18f,
            CoreOpacity: 0.48f,
            PulseSpeed: 6.8f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.75f, 0.88f, 1.15f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 9, silver: 20),
        Damage = 84,
        Crit = 16,
        Knockback = 5.4f,
        UseTicks = 16,
        AutoReuse = true,

        // Точная геометрия изящного длинного одати 256x256
        Grip = new Vector2(62f, 198f),
        TipAngle = -0.7648f,
        Length = 268f,
        Scale = 0.68f,
        HitBox = 30f,

        BladeLight = new Vector3(0.75f, 0.88f, 1.15f),
        SheenColor = PrismWhite,
        SwingSound = SoundID.Item71 with { Pitch = 0.34f, PitchVariance = 0.14f, Volume = 0.82f },

        IdleStance = new(
            BladeAngle: -0.82f,
            HandOffset: new Vector2(2f, -3f),
            ArmAngle: -0.78f,
            TwoHanded: true,
            BreathAmplitude: 0.025f,
            BreathSpeed: 2.0f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 0.48f
        ),

        // 3 заряда, 3с КД между зарядами, 12с КД каждого заряда (в Awakening: 0с между рывками и 6с перезарядка!)
        Charges = new ItemChargesProfile(
            MaxCharges: 3,
            RechargeTicks: 12 * 60,
            UseCooldownTicks: 3 * 60,
            ReadyLabel: "Prismatic Dash",
            ReadyColor: PrismCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: PrismCyan,
            DarkColor: new Color(18, 12, 46),
            HighlightColor: PrismWhite,
            AuraColor: PrismRose,
            OutlineColor: new Color(10, 6, 24),
            WaveSpeed: 5.8f,
            BobAmplitude: 0.72f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 505f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Queen Slime / Early Hardmode • Melee", PrismWhite),

                TooltipEntry.Ability("Passive — Prism Awakening (10 Hits • 12s)", PrismWhite),
                TooltipEntry.Text("Every 10 hits grant [c/66E8FF:+25% move speed], [c/FF76E0:+10% attack speed], and [c/FFEEA8:+10% damage]."),

                TooltipEntry.Ability("LMB — Prismatic Crescents", PrismCyan),
                TooltipEntry.Text("Fires piercing crescents. [c/FF76E0:Awakened:] Crescents ricochet at 2× speed into the nearest enemy."),

                TooltipEntry.Ability("RMB (3 Charges • 12s CD) — Space-Slicing Dash", PrismRose),
                TooltipEntry.Text("Dashes toward cursor for [c/FFFFFF:300% damage]. [c/FF76E0:Awakened:] Contact immunity, [c/FFEEA8:55% proj DR], 5s recharge, and [c/FFEEA8:+50% dash damage]."),

                TooltipEntry.Quote(
                    "«Refract the light ten times, and even empty air becomes a mirror to strike from.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PrismOdachiDashHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
        {
            if (player.GetModPlayer<PrismOdachiPlayer>().IsAwakened)
                player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(Item, charges).CooldownTimer = 0;

            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);
        }

        if (player.ownedProjectileCounts[ModContent.ProjectileType<PrismOdachiComboHoldout>()] > 0)
            return false;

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
        var odachiPlayer = player.GetModPlayer<PrismOdachiPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges)
            {
                if (odachiPlayer.IsAwakened)
                    player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(Item, charges).CooldownTimer = 0;

                if (!player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                    return false;

                if (odachiPlayer.IsAwakened)
                    player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(Item, charges).CooldownTimer = 0;
            }

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<PrismOdachiDashHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type,
                ai1: odachiPlayer.IsAwakened ? 1f : 0f
            );
            return false;
        }

        int duration = Math.Max(9, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: duration,
            comboWindowTicks: 38
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<PrismOdachiComboHoldout>(),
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
            .AddIngredient(ItemID.CrystalShard, 20)
            .AddIngredient(ItemID.SoulofLight, 12)
            .AddIngredient(ItemID.PixieDust, 16);

        int calMat = MeleeCrossMod.CalamityItem("EssenceofSunlight", "PearlShard");
        int thorMat = MeleeCrossMod.ThoriumItem("aLightShard", "HallowedCharm");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.UnicornHorn, 4);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

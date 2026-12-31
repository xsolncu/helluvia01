#nullable enable
using System;
using System.Collections.Generic;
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
/// Управляет баффом «Starfall Overcharge» (10 сек, БЕЗ КАПА стаков!) и -70% урона от снарядов во время ПКМ-рывка:
/// Каждый задетый во время рывка вражеский прожектайл даёт на 10 сек:
///   +10% урона алебарды | +20% радиуса атаки | +5% скорости атаки | +15% скорости бега | +12 брони!
/// </summary>
public sealed class StarfallHalberdPlayer : ModPlayer
{
    public const int BuffDurationTicks = 10 * 60; // 10 секунд
    public const float DashProjectileDamageReduction = 0.70f; // -70% урона от прожектайлов в рывке!

    private readonly HashSet<int> _absorbedProjIdentities = new();
    private int _dashActiveTicks;

    public int BuffStacks { get; private set; }
    public int BuffTicksLeft { get; private set; }
    public bool IsBuffActive => BuffStacks > 0 && BuffTicksLeft > 0;
    public float BuffRatio => BuffTicksLeft > 0 ? Math.Clamp(BuffTicksLeft / (float)BuffDurationTicks, 0f, 1f) : 0f;
    public bool IsDashing => _dashActiveTicks > 0;

    public float DamageMultiplier => 1f + 0.10f * BuffStacks;
    public float RadiusMultiplier => 1f + 0.20f * BuffStacks;
    public float AttackSpeedBonus => 0.05f * BuffStacks;
    public float MoveSpeedBonus => 0.15f * BuffStacks;
    public int DefenseBonus => 12 * BuffStacks;

    public void BeginStarfallDash()
    {
        _absorbedProjIdentities.Clear();
        _dashActiveTicks = 3;
    }

    public void KeepStarfallDashActive()
    {
        _dashActiveTicks = 3;
        ScanTouchingHostileProjectiles();
    }

    public void EndStarfallDash()
    {
        _dashActiveTicks = 0;
    }

    private void RegisterProjectileTouch(Projectile hostileProj)
    {
        int key = (hostileProj.identity << 12) ^ hostileProj.whoAmI;
        if (!_absorbedProjIdentities.Add(key))
            return;

        // БЕЗ КАПА! Каждый задетый прожектайл даёт полноценный стак на 10 сек!
        BuffStacks++;
        BuffTicksLeft = BuffDurationTicks;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = Math.Clamp(0.15f + BuffStacks * 0.06f, 0.15f, 0.85f), Volume = 0.70f }, hostileProj.Center);
            EffectDrawing.SpawnParallaxNeedleWave(hostileProj.Center, 12, 8f, 26f, new Color(64, 212, 255), new Color(255, 240, 178), 0.89f, 7, 14, 1.10f);
            ParticleSystem.SpawnBurst(EffectDrawing.StarfallAstralStarParticle, hostileProj.Center, 7, 3f, 11f, 0.65f, 1.25f);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(255, 236, 152), $"STARFALL ×{BuffStacks}!", dramatic: BuffStacks % 5 == 0);
        }
    }

    private void ScanTouchingHostileProjectiles()
    {
        Rectangle catchBox = Player.Hitbox;
        catchBox.Inflate(28, 28); // Учитываем габарит вращающейся алебарды вокруг корпуса

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;

            if (catchBox.Intersects(p.Hitbox))
                RegisterProjectileTouch(p);
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_dashActiveTicks <= 0)
            return;

        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing) && causing is Projectile hostileProj && hostileProj.hostile)
        {
            // Получаем на 70% меньше урона от всех прожектайлов, задетых по пути рывка!
            modifiers.FinalDamage *= (1f - DashProjectileDamageReduction);
            RegisterProjectileTouch(hostileProj);
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        // Пролетаем сквозь врагов как дэш (контактный урон не сбивает рывок; прожектайлы бьют на -70% и дают стаки!)
        if (_dashActiveTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ResetEffects()
    {
        if (_dashActiveTicks > 0)
            _dashActiveTicks--;

        if (BuffTicksLeft > 0)
        {
            BuffTicksLeft--;
            if (BuffTicksLeft == 0)
                BuffStacks = 0;
        }
    }

    public override void PostUpdateEquips()
    {
        if (!IsBuffActive)
            return;

        // +12 брони и +5% скорости атаки за каждый стак!
        Player.statDefense += DefenseBonus;
        if (Player.HeldItem.type == ModContent.ItemType<StarfallHalberd>())
            Player.GetAttackSpeed(DamageClass.Melee) += AttackSpeedBonus;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsBuffActive)
            return;

        // +15% скорости бега за каждый стак!
        float bonus = MoveSpeedBonus;
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus * 0.55f;
        Player.runAcceleration *= 1f + bonus * 0.65f;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        if (IsBuffActive && item.type == ModContent.ItemType<StarfallHalberd>())
            damage *= DamageMultiplier;
    }

    public override void UpdateDead()
    {
        _dashActiveTicks = 0;
        BuffStacks = 0;
        BuffTicksLeft = 0;
        _absorbedProjIdentities.Clear();
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Индикатор активных стаков Starfall Overcharge и 10-секундной полоски над игроком.
/// </summary>
public sealed class StarfallHalberdBuffOverlay : ModSystem
{
    private static readonly Color AstralDark = new(14, 12, 38);
    private static readonly Color StarCyan = new(64, 212, 255);
    private static readonly Color StarGold = new(255, 232, 138);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead)
            return;

        var sp = p.GetModPlayer<StarfallHalberdPlayer>();
        if (!sp.IsBuffActive)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        Vector2 topScreen = p.Top + new Vector2(0f, -26f) - Main.screenPosition;
        string label = $"★×{sp.BuffStacks}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(label);
        Vector2 origin = size * 0.5f;
        Color col = Color.Lerp(StarCyan, StarGold, 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f));

        sb.DrawString(font, label, topScreen + new Vector2(-1.5f, 0f), Color.Black, 0f, origin, 0.85f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(1.5f, 0f), Color.Black, 0f, origin, 0.85f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(0f, -1.5f), Color.Black, 0f, origin, 0.85f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(0f, 1.5f), Color.Black, 0f, origin, 0.85f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen, col, 0f, origin, 0.85f, SpriteEffects.None, 0f);

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        const float barW = 48f;
        Vector2 left = topScreen + new Vector2(-barW * 0.5f, 12f);
        sb.Draw(ribbon, left - new Vector2(1f, 0f), null, EffectDrawing.Surface(AstralDark, 0.86f), 0f, ribOrig, new Vector2((barW + 2f) / ribbon.Width, 5.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, left, null, EffectDrawing.Emission(StarCyan, 0.96f), 0f, ribOrig, new Vector2((barW * sp.BuffRatio) / ribbon.Width, 3.0f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, left, null, EffectDrawing.Emission(StarGold, 0.72f), 0f, ribOrig, new Vector2((barW * sp.BuffRatio) / ribbon.Width, 1.4f / ribbon.Height), SpriteEffects.None, 0f);

        sb.End();
    }
}

/// <summary>
/// Starfall Halberd — финальное 5-е оружие Тира 3 (Post-Star Scouter / Pre-WoF, DamageClass.Melee).
/// Двусторонняя звёздная алебарда:
/// ЛКМ: вращает алебарду вокруг себя с ДВУМЯ одновременными шлейфами в разных плоскостях, атакуя намного дальше спрайта!
/// ПКМ (КД 40с, бафф 10с): мощный рывок почти на весь экран (~920px) сквозь всех врагов, оставляя шквал разнонаправленных шлейфов;
///      -70% урона от задетых по пути прожектайлов; КАЖДЫЙ задетый прожектайл (БЕЗ КАПА!) усиливает алебарду на 10с:
///      +10% урона, +20% радиуса, +5% скорости атаки, +15% скорости бега, +12 брони!
/// </summary>
public sealed class StarfallHalberd : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/StarfallHalberd/StarfallHalberd";
    public const string GlowAssetPath = "helluvia01/Content/Assets/StarfallHalberd/StarfallHalberd_Glow";

    private static readonly Color AstralDark = new(14, 12, 38);
    private static readonly Color StarCyan = new(64, 212, 255);
    private static readonly Color CosmicViolet = new(168, 84, 255);
    private static readonly Color StarGold = new(255, 238, 168);

    protected override int SwingType => ModContent.ProjectileType<StarfallHalberdSpinHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: StarCyan,
            SecondaryColor: CosmicViolet,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.65f,
            PulseSpeed: 7.0f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.32f, 0.78f, 1.18f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 5, silver: 20),
        // Баланс Tier 3 (Pre-WoF): 56 урона, 14% крит, UseTicks=16 => ~360-420 DPS голый (взлетает после ПКМ!)
        Damage = 56,
        Crit = 14,
        Knockback = 5.8f,
        UseTicks = 16,
        AutoReuse = true,

        // Точный центр двусторонней алебарды 256x256
        Grip = new Vector2(128f, 128f),
        TipAngle = -0.6767f,
        Length = 171f,
        Scale = 0.56f,
        HitBox = 34f,

        BladeLight = new Vector3(0.32f, 0.78f, 1.18f),
        SheenColor = StarGold,
        SwingSound = SoundID.Item71 with { Pitch = 0.08f, PitchVariance = 0.14f, Volume = 0.84f },

        IdleStance = new(
            BladeAngle: 1.88f,
            HandOffset: new Vector2(-2f, 2f),
            TwoHanded: true,
            BreathAmplitude: 0.03f,
            BreathSpeed: 2.3f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 1.65f
        ),

        // КД ПКМ = ровно 40 секунд!
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 40 * 60,
            UseCooldownTicks: 24,
            ReadyLabel: "Starfall Comet Dash",
            ReadyColor: StarCyan
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: StarCyan,
            DarkColor: new Color(14, 12, 42),
            HighlightColor: StarGold,
            AuraColor: CosmicViolet,
            OutlineColor: new Color(8, 6, 22),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.74f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Pre-Wall of Flesh / Post-Star Scouter • Melee", StarCyan),

                TooltipEntry.Ability("LMB — Astral Revolution", StarCyan),
                TooltipEntry.Text("Wide double-ended spinning halberd combo."),

                TooltipEntry.Ability("RMB (40s CD • 10s Buff) — Starfall Dash", StarGold),
                TooltipEntry.Text("Screen-wide dash taking [c/FFEEA8:70% less projectile damage]. Each projectile grazed grants uncapped 10s stacks:\n[c/FFEEA8:+10% Dmg], [c/40D4FF:+20% Reach], [c/A854FF:+5% AS], [c/FFFFFF:+15% MS], and [c/FFEEA8:+12 Defense]."),

                TooltipEntry.Quote(
                    "«Dive straight into the bullet storm—the stars grow brighter for every bolt you steal.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<StarfallHalberdSpinHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<StarfallHalberdDashHoldout>()] > 0)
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
                ModContent.ProjectileType<StarfallHalberdDashHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(9, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: duration,
            comboWindowTicks: 36
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<StarfallHalberdSpinHoldout>(),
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
            .AddIngredient(ItemID.MeteoriteBar, 14)
            .AddIngredient(ItemID.FallenStar, 10)
            .AddIngredient(ItemID.HellstoneBar, 8);

        int thorScouter = MeleeCrossMod.ThoriumItem("StrangePlating", "aDarksteelAlloy");
        int calAero = MeleeCrossMod.CalamityItem("AerialiteBar", "PurifiedGel");
        int crossMat = thorScouter > 0 ? thorScouter : calAero;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.SunplateBlock, 15);

        r.AddTile(TileID.Anvils).Register();
    }
}

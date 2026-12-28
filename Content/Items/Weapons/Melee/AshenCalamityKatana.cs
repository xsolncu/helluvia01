#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет стойкой покоя, 4-ступенчатой цепочкой ПКМ (окно 2.0 сек) и боевой защитой во время ПКМ-рывков
/// Ashen Calamity Katana (неуязвимость к контактному урону + -45% урона от прожектайлов)!
/// </summary>
public sealed class AshenCalamityKatanaPlayer : ModPlayer
{
    public const int RmbChainWindowTicks = 2 * 60;          // 2.0 сек окно визуальной 4-шаговой серии ПКМ
    public const int RmbEscalationWindowTicks = 90;         // Ровно 1.5 сек окно эскалации (+300% за каждый след. ПКМ!)
    public const int LmbRmbCooldownReduceTicks = 18;        // 0.3 сек снижения КД ПКМ за ЛКМ!
    public const float DashProjectileDamageReduction = 0.45f;

    public int NextRmbStage { get; private set; } // 0=Horiz, 1=Opposite Diagonal, 2=Horiz, 3=Vertical!
    public int RmbEscalationStreak { get; private set; }
    private int _rmbWindowTimer;
    private int _rmbEscalationTimer;
    private int _dashProtectionTicks;
    private int _recentlyAttackingTicks;
    private int _telegraphAimTicks;

    // Живая поза клинка во время атак ЛКМ/ПКМ — рисуется в PlayerDrawLayer СТРОГО ПЕРЕД ArmOverItem!
    private int _activePoseTicks;
    public Vector2 ActiveSwordWorld { get; private set; }
    public float ActiveSwordRot { get; private set; }
    public float ActiveSwordScale { get; private set; } = 0.45f;
    public bool ActiveSwordFlip { get; private set; }
    public float ActiveSwordGlowIntensity { get; private set; } = 1.85f;
    public float ActiveSwordCoreIntensity { get; private set; }

    public bool IsDashProtected => _dashProtectionTicks > 0;
    public bool IsRecentlyAttacking => _recentlyAttackingTicks > 0;
    public bool IsTelegraphAiming => _telegraphAimTicks > 0;
    public bool HasActiveAttackPose => _activePoseTicks > 0;

    public void ReportActiveAttackPose(Vector2 handWorld, float drawRot, float scale, bool flipVertically, float glowIntensity, float coreIntensity)
    {
        _activePoseTicks = 2;
        ActiveSwordWorld = handWorld;
        ActiveSwordRot = drawRot;
        ActiveSwordScale = scale;
        ActiveSwordFlip = flipVertically;
        ActiveSwordGlowIntensity = glowIntensity;
        ActiveSwordCoreIntensity = coreIntensity;
    }

    public void NotifyActiveAttack(int holdTicks = 10)
    {
        _recentlyAttackingTicks = Math.Max(_recentlyAttackingTicks, holdTicks);
    }

    public void NotifyTelegraphAiming(int holdTicks = 2)
    {
        _telegraphAimTicks = Math.Max(_telegraphAimTicks, holdTicks);
    }

    public void KeepDashProtection(int ticks = 4)
    {
        _dashProtectionTicks = Math.Max(_dashProtectionTicks, ticks);
    }

    public int ConsumeRmbStage(out int escalationIndex)
    {
        int stage = NextRmbStage;
        NextRmbStage = (stage + 1) % 4;
        _rmbWindowTimer = RmbChainWindowTicks;

        if (_rmbEscalationTimer > 0)
        {
            escalationIndex = RmbEscalationStreak;
            RmbEscalationStreak = Math.Min(6, RmbEscalationStreak + 1);
        }
        else
        {
            escalationIndex = 0;
            RmbEscalationStreak = 1;
        }
        // Запас на длительность самого рывка + чистые 1.5 сек после удара
        _rmbEscalationTimer = RmbEscalationWindowTicks + 35;
        return stage;
    }

    public void RefreshRmbEscalationWindow()
    {
        if (RmbEscalationStreak > 0)
            _rmbEscalationTimer = RmbEscalationWindowTicks;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_dashProtectionTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_dashProtectionTicks <= 0)
            return;

        if (modifiers.DamageSource.TryGetCausingEntity(out Entity? causing) && causing is Projectile hostileProj && hostileProj.hostile)
            modifiers.FinalDamage *= (1f - DashProjectileDamageReduction);
    }

    public override void ResetEffects()
    {
        if (_dashProtectionTicks > 0)
            _dashProtectionTicks--;

        if (_telegraphAimTicks > 0)
            _telegraphAimTicks--;

        if (_activePoseTicks > 0)
            _activePoseTicks--;

        if (_rmbWindowTimer > 0)
        {
            _rmbWindowTimer--;
            if (_rmbWindowTimer == 0)
                NextRmbStage = 0;
        }

        if (_rmbEscalationTimer > 0)
        {
            _rmbEscalationTimer--;
            if (_rmbEscalationTimer == 0)
                RmbEscalationStreak = 0;
        }
    }

    public override void PostUpdate()
    {
        int katanaType = ModContent.ItemType<AshenCalamityKatana>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == katanaType;
        bool inAttackProj = Player.ownedProjectileCounts[ModContent.ProjectileType<AshenKatanaComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<AshenKatanaDashHoldout>()] > 0;

        if (inAttackProj && !IsTelegraphAiming)
            _recentlyAttackingTicks = 8;
        else if (_recentlyAttackingTicks > 0)
            _recentlyAttackingTicks--;

        // Сохраняем текущую стойку покоя у пояса (руки держат катану, вокруг тлеет пепел и угли)!
        if (holding && !inAttackProj && !IsRecentlyAttacking)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.42f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (-0.36f - breath) * Player.direction);

            if (!Main.dedServ && Main.GameUpdateCount % 8 == 0)
            {
                Vector2 ashPos = Player.MountedCenter + new Vector2(-Player.direction * Main.rand.NextFloat(8f, 34f), Main.rand.NextFloat(-6f, 14f));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.AshenCinderFlakeParticle : EffectDrawing.AshenEmberSparkParticle,
                    ashPos,
                    new Vector2(-Player.direction * Main.rand.NextFloat(0.4f, 1.4f), Main.rand.NextFloat(-2.2f, -0.5f)),
                    scaleMult: Main.rand.NextFloat(0.48f, 0.90f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override void UpdateDead()
    {
        NextRmbStage = 0;
        RmbEscalationStreak = 0;
        _rmbWindowTimer = 0;
        _rmbEscalationTimer = 0;
        _dashProtectionTicks = 0;
        _recentlyAttackingTicks = 0;
        _telegraphAimTicks = 0;
        _activePoseTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Единый PlayerDrawLayer для Ashen Calamity Katana (BeforeParent(ArmOverItem)):
/// рисует спрайт катаны И в покое, И во время всех атак ЛКМ/ПКМ строго ПЕРЕД слоем передней руки ArmOverItem,
/// гарантируя, что ладонь персонажа всегда лежит ПОВЕРХ рукояти!
/// </summary>
public sealed class AshenKatanaDrawLayer : PlayerDrawLayer
{
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<AshenCalamityKatana>())
            return false;

        return true;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var kp = p.GetModPlayer<AshenCalamityKatanaPlayer>();
        int itemType = ModContent.ItemType<AshenCalamityKatana>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(AshenCalamityKatana.GlowAssetPath).Value;

        if (kp.HasActiveAttackPose)
        {
            bool flipA = kp.ActiveSwordFlip;
            Vector2 origA = new(53f, flipA ? (tex.Height - 205f) : 205f);
            SpriteEffects fxA = flipA ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = kp.ActiveSwordWorld - Main.screenPosition;

            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, Color.White, kp.ActiveSwordRot, origA, kp.ActiveSwordScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(BurntOrange, kp.ActiveSwordGlowIntensity), kp.ActiveSwordRot, origA, kp.ActiveSwordScale, fxA, 0));
            if (kp.ActiveSwordCoreIntensity > 0.01f)
                drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(EmberCore, kp.ActiveSwordCoreIntensity), kp.ActiveSwordRot, origA, kp.ActiveSwordScale, fxA, 0));
            return;
        }

        // Стойка покоя / прицеливание телеграфа у пояса — рукоять строго в ладони ПОД ArmOverItem!
        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.02f;
        bool flip = p.direction < 0;
        float frontArmRot = (0.42f + breath) * p.direction;
        float stanceAngle = (p.direction > 0 ? MathHelper.Pi - 0.36f : 0.36f) + breath * p.direction;
        const float tipAngle = -0.7774f;
        Vector2 origin = new(53f, flip ? (tex.Height - 205f) : 205f);
        float drawRot = stanceAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 handWorld = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot);
        Vector2 screenPos = handWorld - Main.screenPosition;
        const float scale = 0.42f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, screenPos, null, drawInfo.colorArmorBody, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, screenPos, null, EffectDrawing.Emission(BurntOrange, 1.55f), drawRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Ashen Calamity Katana — Tier 5 #2 (Post-Calamitas Clone, DamageClass.Melee, PrimordialFlame).
/// Размашистые пепельно-алые взмахи плазмы со взрывами по шлейфу + 4-зарядный ПКМ-телеграф рывок!
/// </summary>
public sealed class AshenCalamityKatana : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/AshenCalamityKatana/AshenCalamityKatana";
    public const string GlowAssetPath = "helluvia01/Content/Assets/AshenCalamityKatana/AshenCalamityKatana_Glow";

    private static readonly Color DeepCrimson = new(178, 20, 32);
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

    protected override int SwingType => ModContent.ProjectileType<AshenKatanaComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BurntOrange,
            SecondaryColor: DeepCrimson,
            Intensity: 2.85f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.52f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.08f, 0.34f, 0.14f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 13, silver: 80),
        Damage = 222,
        Crit = 16,
        Knockback = 7.0f,
        UseTicks = 26,
        AutoReuse = true,

        Grip = new Vector2(53f, 205f),
        TipAngle = -0.7774f,
        Length = 278f,
        Scale = 0.45f,
        HitBox = 36f,

        BladeLight = new Vector3(1.08f, 0.34f, 0.14f),
        SheenColor = BurntOrange,
        SwingSound = SoundID.Item71 with { Pitch = 0.18f, PitchVariance = 0.14f, Volume = 0.88f },

        IdleStance = null, // Рисуется через AshenKatanaIdleLayer (обнажённый клинок в низкой стойке у пояса)!

        Charges = new ItemChargesProfile(
            MaxCharges: 4,
            RechargeTicks: 5 * 60,
            UseCooldownTicks: 10,
            ReadyLabel: "Ashen Iai Dash",
            ReadyColor: BurntOrange
        ),

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BurntOrange,
            DarkColor: new Color(22, 10, 12),
            HighlightColor: EmberCore,
            AuraColor: DeepCrimson,
            OutlineColor: new Color(10, 4, 6),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.72f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 510f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — 4-Step Ashen Plasma Slashes & Detonating Trails (Primordial Flame)", BurntOrange),
                TooltipEntry.Text("Heavy angled-horizontal crimson plasma slashes (~415–515px) igniting [c/FF721A:ashen-crimson explosions]\nand stacking [c/FFF0C0:Primordial Flame]. Each LMB hit reduces RMB cooldown by [c/FF721A:0.3s]."),

                TooltipEntry.Ability("RMB (4 Charges • 5s CD • 2s Chain) — Telegraphed Calamity Dash Cleave", DeepCrimson),
                TooltipEntry.Text("Hold RMB to aim a [c/FFF0C0:dash telegraph]; release to dash & unleash a colossal cleave dealing\n[c/FF721A:+300% bonus dmg], escalating [c/FFF0C0:+300% per follow-up RMB within 1.5s]."),
                TooltipEntry.Bullet("[c/FFF0C0:Dash Defense:] Immune to [c/FF721A:contact damage] and takes [c/FFF0C0:45% less projectile damage] during dashes."),

                TooltipEntry.Quote(
                    "«Held low in smoldering ash—raised only to leave a line of craters across the horizon.»"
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
        Item.channel = false;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AshenKatanaDashHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && Profile.Charges is { } charges)
            return player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges);

        if (player.ownedProjectileCounts[ModContent.ProjectileType<AshenKatanaComboHoldout>()] > 0)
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
        var katanaPlayer = player.GetModPlayer<AshenCalamityKatanaPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;

            comboPlayer.ResetCombo();
            int rmbStage = katanaPlayer.ConsumeRmbStage(out int escalationIndex);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AshenKatanaDashHoldout>(),
                damage,
                knockback * 1.5f,
                player.whoAmI,
                ai0: rmbStage,
                ai1: Type,
                ai2: escalationIndex
            );
            return false;
        }

        int duration = Math.Max(10, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 4,
            durationTicks: duration,
            comboWindowTicks: 64
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<AshenKatanaComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: step == 2 ? duration + 3 : duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.HellstoneBar, 12)
            .AddIngredient(ItemID.Obsidian, 20);

        int calAshes = MeleeCrossMod.CalamityItem("AshesofCalamity", "UnholyCore");
        int thorMat = MeleeCrossMod.ThoriumItem("InfernoEssence", "CursedCloth");
        int crossMat = calAshes > 0 ? calAshes : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.SoulofNight, 10);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

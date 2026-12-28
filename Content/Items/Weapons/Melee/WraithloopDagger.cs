#nullable enable
using System;
using helluvia01.Content.DamageClasses;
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
/// Хранит на каждом враге:
/// 1) Снимок направления взгляда (SnapshotFacing на 0.60 сек после телепорта ПКМ),
///    чтобы враги/боссы, мгновенно поворачивающиеся к игроку, всё равно получали честный бэкстаб!
/// 2) Отложенную детонацию (1.5 сек = 90 тиков) от попадания кинжала Wraithloop Dagger (обычную или усиленную Backstab!).
/// </summary>
public sealed class WraithloopNPCState : GlobalNPC
{
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    public override bool InstancePerEntity => true;

    public int SnapshotFacing { get; private set; }
    public int SnapshotTicks { get; private set; }

    public int DetonationTicks { get; private set; }
    public int DetonationDamage { get; private set; }
    public bool IsBackstabDetonation { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;

    public void CaptureFacingSnapshot(NPC npc, int durationTicks = 36)
    {
        int facing = MathF.Abs(npc.velocity.X) > 0.6f
            ? (npc.velocity.X >= 0f ? 1 : -1)
            : (npc.direction >= 0 ? 1 : -1);
        SnapshotFacing = facing;
        SnapshotTicks = Math.Max(SnapshotTicks, durationTicks);
    }

    /// <summary>
    /// Проверяет, попал ли удар в спину врага (учитывая и текущий взгляд, и снимок взгляда до телепорта ПКМ!).
    /// </summary>
    public bool EvaluateIsBackstab(NPC npc, Vector2 attackerWorld, Vector2 attackDir)
    {
        int liveFacing = MathF.Abs(npc.velocity.X) > 0.7f
            ? (npc.velocity.X >= 0f ? 1 : -1)
            : (npc.direction >= 0 ? 1 : -1);

        if (IsAttackFromBehind(npc.Center, attackerWorld, attackDir, liveFacing))
            return true;

        if (SnapshotTicks > 0 && SnapshotFacing != 0 && IsAttackFromBehind(npc.Center, attackerWorld, attackDir, SnapshotFacing))
            return true;

        return false;
    }

    private static bool IsAttackFromBehind(Vector2 npcCenter, Vector2 attackerWorld, Vector2 attackDir, int facingDir)
    {
        // Спина врага — сторона, противоположная его направлению взгляда (facingDir).
        // Удар в спину, если атакующий находится позади цели (deltaX * facingDir < 0)
        // ИЛИ удар догоняет врага сзади (attackDir.X * facingDir > 0.25)!
        float dx = attackerWorld.X - npcCenter.X;
        bool behindByPos = dx * facingDir < 10f;
        bool chasingFromBack = attackDir.X * facingDir > 0.25f;
        return behindByPos || chasingFromBack;
    }

    public bool HasActiveMarkFor(int ownerWhoAmI) => DetonationTicks > 0 && OwnerWhoAmI == ownerWhoAmI;

    public void PlantDelayedDetonation(int ownerWhoAmI, int baseWeaponDamage, bool isBackstab)
    {
        OwnerWhoAmI = ownerWhoAmI;
        // Обычная метка = 1.5с (90 тиков); Backstab-метка держится на 1.5с дольше = 3.0с (180 тиков)!
        int dur = isBackstab ? 180 : 90;
        DetonationTicks = Math.Max(DetonationTicks, dur);
        DetonationDamage = Math.Max(DetonationDamage, baseWeaponDamage);
        IsBackstabDetonation = IsBackstabDetonation || isBackstab;
    }

    /// <summary>
    /// Мгновенно подрывает и снимает метку при выполнении казни сверху вниз (ПКМ в радиусе 50px)!
    /// </summary>
    public bool ConsumeAndDetonateNow(NPC npc, int ownerWhoAmI)
    {
        if (DetonationTicks <= 0 || OwnerWhoAmI != ownerWhoAmI)
            return false;

        int dmg = DetonationDamage;
        bool backstab = IsBackstabDetonation;

        DetonationTicks = 0;
        DetonationDamage = 0;
        IsBackstabDetonation = false;
        OwnerWhoAmI = -1;

        if (ownerWhoAmI == Main.myPlayer && ownerWhoAmI >= 0 && ownerWhoAmI < Main.maxPlayers && Main.player[ownerWhoAmI].active)
        {
            Projectile.NewProjectile(
                Main.player[ownerWhoAmI].GetSource_FromThis(),
                npc.Center,
                Vector2.Zero,
                ModContent.ProjectileType<WraithloopDetonation>(),
                Math.Max(1, dmg),
                backstab ? 7.0f : 3.5f,
                ownerWhoAmI,
                ai0: backstab ? 1f : 0f
            );
        }

        return backstab;
    }

    public override void PostAI(NPC npc)
    {
        if (SnapshotTicks > 0)
            SnapshotTicks--;

        if (DetonationTicks <= 0)
            return;

        DetonationTicks--;
        if (!Main.dedServ && DetonationTicks % (IsBackstabDetonation ? 3 : 6) == 0)
        {
            ParticleSystem.Spawn(
                IsBackstabDetonation ? EffectDrawing.WraithBackstabOrbParticle : EffectDrawing.WraithVioletShardParticle,
                npc.Center + Main.rand.NextVector2Circular(npc.width * 0.45f, npc.height * 0.45f),
                new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.0f, -0.8f)),
                scaleMult: IsBackstabDetonation ? 0.95f : 0.65f,
                lifetimeOverride: 14
            );
        }

        if (DetonationTicks == 0)
        {
            int dmg = DetonationDamage;
            bool backstab = IsBackstabDetonation;
            int ownerIdx = OwnerWhoAmI;

            DetonationDamage = 0;
            IsBackstabDetonation = false;
            OwnerWhoAmI = -1;

            if (ownerIdx == Main.myPlayer && ownerIdx >= 0 && ownerIdx < Main.maxPlayers && Main.player[ownerIdx].active)
            {
                Projectile.NewProjectile(
                    Main.player[ownerIdx].GetSource_FromThis(),
                    npc.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<WraithloopDetonation>(),
                    Math.Max(1, dmg),
                    backstab ? 7.0f : 3.5f,
                    ownerIdx,
                    ai0: backstab ? 1f : 0f
                );
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || DetonationTicks <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        bool inExecuteRange = Main.LocalPlayer != null && Main.LocalPlayer.active
            && Main.LocalPlayer.HeldItem.type == ModContent.ItemType<WraithloopDagger>()
            && WraithloopDaggerPlayer.RectEdgeDistance(Main.LocalPlayer.Hitbox, npc.Hitbox) <= WraithloopDaggerPlayer.MarkExecuteRangePx;

        string label = inExecuteRange
            ? (IsBackstabDetonation ? "✦ BACKSTAB [RMB] ✦" : "◈ EXECUTE [RMB]")
            : (IsBackstabDetonation ? "✦ BACKSTAB ✦" : "◈ RUPTURE");
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 pos = npc.Top - screenPos + new Vector2(0f, -26f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
        Color col = IsBackstabDetonation ? Color.Lerp(CrimsonNeon, CoreWhite, pulse) : Color.Lerp(VioletArc, CrimsonNeon, pulse);
        float sc = IsBackstabDetonation ? 0.88f : 0.74f;

        Color outline = new(14, 4, 22, 235);
        spriteBatch.DrawString(font, label, pos + new Vector2(-1.5f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(1.5f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, -1.5f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, 1.5f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos, col, 0f, orig, sc, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Управляет усиленным ЛКМ-рывком после ПКМ-телепорта на кинжал Wraithloop Dagger и защитой на отскоке!
/// </summary>
public sealed class WraithloopDaggerPlayer : ModPlayer
{
    public const int EmpoweredLungeWindowTicks = 3 * 60 + 30; // 3.5 сек на выполнение усиленного ЛКМ-рывка
    public const float MarkExecuteRangePx = 50f;              // Радиус 50px от врага с меткой для ПКМ-сальто казни!

    public int EmpoweredLungeTicks { get; private set; }
    private int _noContactTicks;
    private int _fullImmuneTicks;
    private int _recallClickLock;

    public bool HasEmpoweredLunge => EmpoweredLungeTicks > 0;
    public bool CanTriggerRecallNow => _recallClickLock <= 0;
    public bool IsFullyImmune => _fullImmuneTicks > 0;

    public void GrantEmpoweredLunge() => EmpoweredLungeTicks = EmpoweredLungeWindowTicks;
    public void ConsumeEmpoweredLunge() => EmpoweredLungeTicks = 0;
    public void GrantNoContact(int ticks = 16) => _noContactTicks = Math.Max(_noContactTicks, ticks);
    public void GrantFullImmunity(int ticks = 24)
    {
        _fullImmuneTicks = Math.Max(_fullImmuneTicks, ticks);
        _noContactTicks = Math.Max(_noContactTicks, ticks);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }
    public void LockRecallBrief(int ticks = 9) => _recallClickLock = Math.Max(_recallClickLock, ticks);

    public static float RectEdgeDistance(Rectangle a, Rectangle b)
    {
        float dx = MathF.Max(0f, MathF.Max(a.Left - b.Right, b.Left - a.Right));
        float dy = MathF.Max(0f, MathF.Max(a.Top - b.Bottom, b.Top - a.Bottom));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public Projectile? FindActiveLoopDagger()
    {
        int type = ModContent.ProjectileType<WraithloopDaggerProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                return p;
        }
        return null;
    }

    /// <summary>
    /// Ищет ближайшего активного врага с меткой Wraithloop в радиусе 50px от хитбокса игрока!
    /// </summary>
    public NPC? FindMarkedEnemyWithinRange(float maxEdgeDistPx = MarkExecuteRangePx)
    {
        NPC? best = null;
        float bestDist = maxEdgeDistPx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                continue;
            if (!n.TryGetGlobalNPC(out WraithloopNPCState st) || !st.HasActiveMarkFor(Player.whoAmI))
                continue;

            float d = RectEdgeDistance(Player.Hitbox, n.Hitbox);
            if (d <= bestDist)
            {
                bestDist = d;
                best = n;
            }
        }
        return best;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_noContactTicks > 0 || _fullImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void ResetEffects()
    {
        if (EmpoweredLungeTicks > 0) EmpoweredLungeTicks--;
        if (_noContactTicks > 0) _noContactTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_recallClickLock > 0) _recallClickLock--;
    }

    public override void PostUpdate()
    {
        int daggerType = ModContent.ItemType<WraithloopDagger>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == daggerType;
        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<WraithloopDaggerProjectile>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<WraithloopLungeHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<WraithloopMarkExecuteHoldout>()] > 0;

        // Обратный хват кинжала в покое (рука у пояса, лезвие смотрит назад-слегка-вниз!)
        if (holding && !busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.28f + breath) * Player.direction);
        }

        if (!Main.dedServ && HasEmpoweredLunge && holding && Main.GameUpdateCount % 4 == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.WraithCrimsonNeedleParticle : EffectDrawing.WraithVioletShardParticle,
                Player.MountedCenter + Main.rand.NextVector2Circular(16f, 16f),
                new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-3.2f, -0.8f)),
                scaleMult: 0.78f,
                lifetimeOverride: 13
            );
        }
    }

    public override void UpdateDead()
    {
        EmpoweredLungeTicks = 0;
        _noContactTicks = 0;
        _fullImmuneTicks = 0;
        _recallClickLock = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует Wraithloop Dagger в покое обратным хватом (лезвие направлено назад-слегка-вниз вдоль руки,
/// строго в слое Between(Torso, ArmOverItem), чтобы ладонь персонажа лежала ПОВЕРХ рукояти)!
/// </summary>
public sealed class WraithloopDaggerIdleLayer : PlayerDrawLayer
{
    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<WraithloopDagger>())
            return false;

        bool busy = p.ownedProjectileCounts[ModContent.ProjectileType<WraithloopDaggerProjectile>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<WraithloopLungeHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<WraithloopMarkExecuteHoldout>()] > 0;

        return !busy;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        int itemType = ModContent.ItemType<WraithloopDagger>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(WraithloopDagger.GlowAssetPath).Value;

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.6f) * 0.025f;
        bool flip = p.direction < 0;
        float frontArmRot = (-0.28f + breath) * p.direction;

        // Обратный хват (точно по зелёной схеме: лезвие направлено назад-слегка-вниз на Pi - 0.24 рад)!
        float stanceAngle = (p.direction > 0 ? MathHelper.Pi - 0.24f : 0.24f) + breath * p.direction;
        const float tipAngle = -0.7911f;
        Vector2 origin = new(75f, flip ? (tex.Height - 181f) : 181f);
        float drawRot = stanceAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 handWorld = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot);
        Vector2 screenPos = handWorld - Main.screenPosition;
        const float scale = 0.18f;

        var wp = p.GetModPlayer<WraithloopDaggerPlayer>();
        drawInfo.DrawDataCache.Add(new DrawData(tex, screenPos, null, drawInfo.colorArmorBody, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, screenPos, null, EffectDrawing.Emission(CrimsonNeon, wp.HasEmpoweredLunge ? 2.15f : 1.45f), drawRot, origin, scale, fx, 0));
        if (wp.HasEmpoweredLunge)
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, screenPos, null, EffectDrawing.Emission(VioletArc, 1.35f), drawRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// Wraithloop Dagger — Post-Mechs метательный ассасинский кинжал (DaggerDamageClass).
/// </summary>
public sealed class WraithloopDagger : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/WraithloopDagger/WraithloopDagger";
    public const string GlowAssetPath = "helluvia01/Content/Assets/WraithloopDagger/WraithloopDagger_Glow";

    private static readonly Color CrimsonNeon = new(242, 34, 78);
    private static readonly Color VioletArc = new(188, 62, 255);
    private static readonly Color CoreWhite = new(255, 224, 244);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<DaggerDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<WraithloopDaggerProjectile>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: CrimsonNeon,
            SecondaryColor: VioletArc,
            Intensity: 2.85f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.52f,
            CoreOpacity: 1.55f,
            PulseSpeed: 7.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.05f, 0.22f, 0.68f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 13, silver: 40),
        Damage = 81,
        Crit = 22,
        Knockback = 4.2f,
        UseTicks = 13,
        AutoReuse = true,

        // Точная геометрия 256x256 WraithloopDagger
        Grip = new Vector2(75f, 181f),
        TipAngle = -0.7911f,
        Length = 246f,
        Scale = 0.18f,
        HitBox = 28f,

        BladeLight = new Vector3(1.05f, 0.22f, 0.68f),
        SheenColor = CrimsonNeon,
        SwingSound = SoundID.Item71 with { Pitch = 0.48f, Volume = 0.78f },

        IdleStance = null, // Рисуется в WraithloopDaggerIdleLayer обратным хватом!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: CrimsonNeon,
            DarkColor: new Color(16, 6, 26),
            HighlightColor: CoreWhite,
            AuraColor: VioletArc,
            OutlineColor: new Color(8, 3, 14),
            WaveSpeed: 6.0f,
            BobAmplitude: 0.70f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 515f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("LMB — Teardrop Boomerang Throw, Homing Recall & 1.5s Backstab Detonation", CrimsonNeon),
                TooltipEntry.Text("Throws a spinning dagger along a boomerang loop (non-backstab hits snap back immediately; [c/FFE0F4:2nd LMB] recalls with light homing).\nNormal mark detonates in [c/F2224E:1.5s]; [c/FFE0F4:Backstab mark] lingers for [c/BC3EFF:3.0s] with a massive Crit blast!"),

                TooltipEntry.Ability("RMB — Mark Somersault Execute (<=50px) / Blink to Dagger -> Backstab Lunge", VioletArc),
                TooltipEntry.Text("Within [c/FFE0F4:50px] of a marked foe: invulnerable parabolic somersault leap -> crushing [c/F2224E:overhead downward cleave] -> invulnerable backflip!\nOtherwise blinks to the flying dagger for a contact-immune [c/F2224E:LMB backstab lunge] (+1 lunge, 65% back eruption & backflip)."),

                TooltipEntry.Quote(
                    "«Throw past their shoulder, blink into the blind spot—never wait for them to turn around.»"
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
        Item.DamageType = ModContent.GetInstance<DaggerDamageClass>();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<WraithloopLungeHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<WraithloopMarkExecuteHoldout>()] > 0)
            return false;

        var wp = player.GetModPlayer<WraithloopDaggerPlayer>();
        Projectile? activeDagger = wp.FindActiveLoopDagger();

        // ПКМ работает в радиусе 50px от помеченного врага (сальто-казнь сверху вниз) ИЛИ когда кинжал в полёте (блинк)!
        if (player.altFunctionUse == 2)
            return wp.FindMarkedEnemyWithinRange() != null || activeDagger != null;

        // ЛКМ при летящем кинжале разрешён, чтобы вручную вернуть его (с кратким анти-даблкликом)
        if (activeDagger != null)
            return wp.CanTriggerRecallNow && activeDagger.ModProjectile is WraithloopDaggerProjectile dp && !dp.IsRecalling;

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

        var wp = player.GetModPlayer<WraithloopDaggerPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        Projectile? activeDagger = wp.FindActiveLoopDagger();

        // =====================================================================
        // ПКМ: ТЕЛЕПОРТ НА КИНЖАЛ + СНИМОК ВЗГЛЯДА ВРАГОВ + УСИЛЕННЫЙ ЛКМ-РЫВОК!
        // =====================================================================
        if (player.altFunctionUse == 2)
        {
            // Приоритет 1: В радиусе 50px есть враг с меткой -> резкий параболический сальто-дэш + удар сверху вниз + сальто-отскок!
            NPC? markedEnemy = wp.FindMarkedEnemyWithinRange();
            if (markedEnemy != null)
            {
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    (markedEnemy.Center - player.MountedCenter).SafeNormalize(aim),
                    ModContent.ProjectileType<WraithloopMarkExecuteHoldout>(),
                    damage,
                    knockback * 1.5f,
                    player.whoAmI,
                    ai0: Type,
                    ai1: markedEnemy.whoAmI
                );
                return false;
            }

            if (activeDagger == null)
                return false;

            // Запоминаем направление взгляда всех врагов вокруг на 0.60 сек, чтобы мгновенный разворот босса не ломал бэкстаб!
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.life <= 0)
                    continue;
                if (Vector2.DistanceSquared(n.Center, activeDagger.Center) <= 950f * 950f
                    && n.TryGetGlobalNPC(out WraithloopNPCState st))
                {
                    st.CaptureFacingSnapshot(n, durationTicks: 36);
                }
            }

            Vector2 startWorld = player.MountedCenter;
            Vector2 delta = activeDagger.Center - startWorld;
            MeleeMotionHelper.SafeStepMove(player, delta, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            player.velocity *= 0.25f;
            player.fallStart = (int)(player.position.Y / 16f);
            wp.GrantNoContact(18);
            wp.GrantEmpoweredLunge();
            activeDagger.Kill();

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 0.88f }, player.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(startWorld, 16, 9f, 32f, VioletArc, CrimsonNeon, 0.89f, 7, 15, 1.22f);
                EffectDrawing.SpawnParallaxNeedleWave(player.MountedCenter, 20, 10f, 36f, CrimsonNeon, CoreWhite, 0.89f, 8, 16, 1.30f);
                ParticleSystem.SpawnBurst(EffectDrawing.WraithVioletShardParticle, player.MountedCenter, 12, 4f, 15f, 0.72f, 1.35f);
            }
            return false;
        }

        // =====================================================================
        // ЛКМ (после ПКМ-телепорта): МОЩНЫЙ РЫВОК КИНЖАЛОМ ВПЕРЁД (С БЭКСТАБОМ И ОТСКОКОМ!)
        // =====================================================================
        if (wp.HasEmpoweredLunge && activeDagger == null)
        {
            wp.ConsumeEmpoweredLunge();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<WraithloopLungeHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // =====================================================================
        // ПОВТОРНЫЙ ЛКМ (кинжал в полёте): МГНОВЕННЫЙ ВОЗВРАТ СО СЛАБОЙ ДОВОДКОЙ!
        // =====================================================================
        if (activeDagger != null && activeDagger.ModProjectile is WraithloopDaggerProjectile dp)
        {
            dp.TriggerManualRecall();
            return false;
        }

        // =====================================================================
        // ОБЫЧНЫЙ ЛКМ: БРОСОК ПО КАПЛЕВИДНОЙ ПЕТЛЕ (СО СХЕМЫ!)
        // =====================================================================
        wp.LockRecallBrief(9);
        float loopLen = Math.Clamp(Vector2.Distance(player.MountedCenter, Main.MouseWorld), 280f, 640f);
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<WraithloopDaggerProjectile>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: aim.ToRotation(),
            ai1: loopLen
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofSight, 10)
            .AddIngredient(ItemID.SoulofFright, 6);

        int calMat = MeleeCrossMod.CalamityItem("AshesofCalamity", "UnholyCore");
        int thorMat = MeleeCrossMod.ThoriumItem("CursedCloth", "SoulEssence");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.DarkShard, 2);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

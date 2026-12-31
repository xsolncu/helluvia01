#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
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
/// Управляет эффектом красивой материализации косы Ossuary Scythe в руке игрока после взрыва 6-го удара комбо
/// и скрытием idle-косы пока она летит на хоминге!
/// </summary>
public sealed class OssuaryScythePlayer : ModPlayer
{
    public const int MaterializeDurationTicks = 22;

    public int MaterializeTicks { get; private set; }
    public float Materialize01 => MaterializeTicks > 0
        ? 1f - Math.Clamp(MaterializeTicks / (float)MaterializeDurationTicks, 0f, 1f)
        : 1f;

    public void TriggerHandMaterialize()
    {
        MaterializeTicks = MaterializeDurationTicks;
    }

    public override void PostUpdate()
    {
        if (MaterializeTicks > 0)
            MaterializeTicks--;
    }

    public override void UpdateDead() => MaterializeTicks = 0;
    public override void OnEnterWorld() => MaterializeTicks = 0;
}

/// <summary>
/// Отрисовывает косу в покое на плече/в руках и скрывает её, пока она в полёте на 6-м шаге комбо;
/// в момент возврата рисует эффектную материализацию тёмным пламенем прямо в руке!
/// </summary>
public sealed class OssuaryScytheIdleDrawLayer : PlayerDrawLayer
{
    private static readonly Color AbyssInk = new(8, 2, 12);
    private static readonly Color HellCrimson = new(226, 22, 74);
    private static readonly Color BonePale = new(255, 232, 220);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis)
            return false;

        if (p.HeldItem.type != ModContent.ItemType<OssuaryScythe>())
            return false;

        // Скрыта пока коса в руках атакует, готовит казнь или летит в броске 6-го удара!
        if (p.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheComboHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheThrownFinisher>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheExecutionHoldout>()] > 0)
            return false;

        return true;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var op = p.GetModPlayer<OssuaryScythePlayer>();
        int itemType = ModContent.ItemType<OssuaryScythe>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(OssuaryScythe.GlowAssetPath).Value;

        float mat = op.Materialize01;
        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.03f;
        const float baseScale = 0.54f;
        float curScale = baseScale * MathHelper.Lerp(0.55f, 1.0f, MathHelper.SmoothStep(0f, 1f, mat));

        bool flip = p.direction < 0;
        Vector2 origin = new(56f, flip ? (tex.Height - 173f) : 173f);
        const float tipAngle = -0.876f;
        float idleAngle = (p.direction > 0 ? -0.68f : MathHelper.Pi + 0.68f) + breath * p.direction;
        float drawRot = idleAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 handWorld = p.MountedCenter + new Vector2(p.direction * 4f, 2f);
        Vector2 screenPos = handWorld - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, screenPos, null, drawInfo.colorArmorBody * mat, drawRot, origin, curScale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, screenPos, null, EffectDrawing.Emission(HellCrimson, 1.65f * (2f - mat)), drawRot, origin, curScale, fx, 0));

        // Эффект материализации в руке (кольцо + перекрестие тёмного огня!)
        if (op.MaterializeTicks > 0)
        {
            float flash = 1f - mat;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Texture2D star = EffectDrawing.PointedStarRay;

            drawInfo.DrawDataCache.Add(new DrawData(
                ring, screenPos, null, EffectDrawing.Surface(AbyssInk, 0.80f * flash),
                0f, ring.Size() * 0.5f, (MathHelper.Lerp(95f, 18f, mat)) / ring.Width, SpriteEffects.None, 0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                ring, screenPos, null, EffectDrawing.Emission(HellCrimson, 0.95f * flash),
                mat * 3.5f, ring.Size() * 0.5f, (MathHelper.Lerp(82f, 24f, mat)) / ring.Width, SpriteEffects.None, 0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                star, screenPos, null, EffectDrawing.Emission(BonePale, 0.95f * flash),
                idleAngle, star.Size() * 0.5f, new Vector2((110f * flash) / star.Width, 6f / star.Height), SpriteEffects.None, 0
            ));
        }
    }
}

/// <summary>
/// Ossuary Scythe — Tier 3 (Dungeon Gold Chest) костяная боевая коса 1-го уровня коррапта (AlignmentPhase.Tainted, DamageClass.Melee).
/// ЛКМ (6-шаговое комбо):
///   1-2: 2 медленных тяжёлых горизонтальных удара;
///   3-4: 2 очень быстрых удара под углом, образующих светящийся крест;
///   5:   средний двойной вертикальный прокрут на 360°;
///   6:   с разворота кидает косу с идеальным хомингом -> 5 быстрых ударов по врагу -> взрыв адским тёмным огнём -> материализация в руке!
/// ПКМ («Казнь»):
///   Подготовка 3.25 сек -> резкий рывок в сторону курсора с заранее просчитанным детектом первого врага на пути:
///   до +800% доп. урона (9.0x) при <25% HP цели; при убийстве рывок перенаправляется на следующую цель!
/// </summary>
public sealed class OssuaryScythe : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/OssuaryScythe/OssuaryScythe";
    public const string GlowAssetPath = "helluvia01/Content/Assets/OssuaryScythe/OssuaryScythe_Glow";

    private static readonly Color AbyssInk = new(10, 3, 14);
    private static readonly Color HellCrimson = new(226, 22, 74);
    private static readonly Color CursedMagenta = new(196, 36, 148);
    private static readonly Color BonePale = new(255, 232, 220);

    protected override int SwingType => ModContent.ProjectileType<OssuaryScytheComboHoldout>();

    // 1-й уровень коррапта: Tainted (можно свободно носить и использовать — начисляет очки коррапта!)
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: HellCrimson,
            SecondaryColor: CursedMagenta,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.65f,
            PulseSpeed: 6.8f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.92f, 0.14f, 0.36f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 60),
        Damage = 52,
        Crit = 12,
        Knockback = 6.2f,
        UseTicks = 22,
        AutoReuse = true,

        // Точная геометрия 256x256 OssuaryScythe
        Grip = new Vector2(56f, 173f),
        TipAngle = -0.876f,
        Length = 215f,
        Scale = 0.54f,
        HitBox = 34f,

        BladeLight = new Vector3(0.92f, 0.14f, 0.36f),
        SheenColor = HellCrimson,
        SwingSound = SoundID.Item71 with { Pitch = -0.24f, PitchVariance = 0.12f, Volume = 0.85f },

        // Idle рисуется через OssuaryScytheIdleDrawLayer (скрывает при полёте косы и рисует материализацию в руке!)
        IdleStance = null,
        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: HellCrimson,
            DarkColor: new Color(24, 6, 18),
            HighlightColor: BonePale,
            AuraColor: CursedMagenta,
            OutlineColor: new Color(8, 2, 10),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.74f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 495f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Skeletron (Dungeon) • Melee • Tier 1 Corruption", BonePale),

                TooltipEntry.Ability("LMB — 6-Step Reaper Combo", HellCrimson),
                TooltipEntry.Text("6-step scythe combo ending in a homing spinning throw that strikes 5 times and detonates."),

                TooltipEntry.Ability("RMB (3.25s Charge) — Execution Chain Dash", CursedMagenta),
                TooltipEntry.Text("Dashes toward cursor for up to [c/FF4A78:+800% bonus damage] below 25% HP; kills chain to the next target."),

                TooltipEntry.Quote(
                    "«Locked inside the Dungeon's iron ribs—it only knows the weight of the last breath.»"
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
        Item.channel = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheComboHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheThrownFinisher>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<OssuaryScytheExecutionHoldout>()] > 0)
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
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<OssuaryScytheExecutionHoldout>(),
                damage,
                knockback * 1.6f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // 6-шаговое комбо с индивидуальной скоростью каждого этапа!
        int nextIdx = comboPlayer.NextStroke % 6;
        int stepDur = nextIdx switch
        {
            0 or 1 => 26, // 2 медленных горизонтальных удара
            2 or 3 => 10, // 2 очень быстрых удара под углом (крест)
            4 => 24,      // Средний двойной вертикальный прокрут на 360°
            _ => 18       // Разворот и бросок хоминг-косы!
        };

        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: stepDur,
            comboWindowTicks: 44
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<OssuaryScytheComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: stepDur
        );
        return false;
    }

    public override void AddRecipes()
    {
        // Фоллбек-крафт после Данжа (основной способ получения — золотые сундуки Данжа и Golden Lock Box)
        CreateRecipe()
            .AddIngredient(ItemID.Bone, 45)
            .AddIngredient(ItemID.GoldenKey, 1)
            .AddIngredient(ItemID.Obsidian, 12)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

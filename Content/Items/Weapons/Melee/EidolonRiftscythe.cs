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
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Астральные метки Eidolon Riftscythe на врагах (накладываются ударами косы из-под врага до 30 стаков!):
/// при 30 метках столкновение с целью во 2-м рывке ПКМ даёт полную неуязвимость, мощнейшую казнь
/// с порталами и косами вокруг врага и безопасный отход >=400px!
/// </summary>
public sealed class EidolonMarkGlobalNPC : GlobalNPC
{
    public const int ExecutionMarkThreshold = 30;
    public const int MarkDurationTicks = 16 * 60;

    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color CultistGold = new(244, 206, 110);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    public override bool InstancePerEntity => true;

    public int Marks { get; private set; }
    public int RemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;

    public bool IsReadyForExecution(int ownerWhoAmI) =>
        Marks >= ExecutionMarkThreshold && RemainingTicks > 0 && OwnerWhoAmI == ownerWhoAmI;

    public void AddMark(int ownerWhoAmI, int amount = 1)
    {
        OwnerWhoAmI = ownerWhoAmI;
        Marks = Math.Clamp(Marks + Math.Max(1, amount), 1, ExecutionMarkThreshold);
        RemainingTicks = MarkDurationTicks;
    }

    public int ConsumeAllMarks()
    {
        int m = Marks;
        Marks = 0;
        RemainingTicks = 0;
        return m;
    }

    public override void PostAI(NPC npc)
    {
        if (Marks <= 0 || RemainingTicks <= 0)
        {
            Marks = 0;
            RemainingTicks = 0;
            return;
        }

        RemainingTicks--;
        if (RemainingTicks <= 0)
        {
            Marks = 0;
            return;
        }

        if (!Main.dedServ)
        {
            int interval = Marks >= ExecutionMarkThreshold ? 3 : 8;
            if (Main.GameUpdateCount % interval == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.EidolonAstralShardParticle : EffectDrawing.EidolonStarlightOrbParticle,
                    npc.Center + Main.rand.NextVector2Circular(npc.width * 0.45f, npc.height * 0.45f),
                    new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.8f, -0.8f)),
                    scaleMult: Marks >= ExecutionMarkThreshold ? 1.05f : 0.72f,
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Marks <= 0 || RemainingTicks <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        bool ready = Marks >= ExecutionMarkThreshold;
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (ready ? 13f : 7f));

        if (ready)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                npc.Center,
                radiusPx: Math.Clamp(MathF.Max(npc.width, npc.height) * 0.75f, 44f, 96f) + pulse * 6f,
                spinZ: Main.GlobalTimeWrappedHourly * 3.4f,
                pitchX: 0.35f,
                yawY: 0.25f,
                rollAfterZ: 0f,
                tint: Color.Lerp(CyanConstell, CultistGold, pulse) * 0.65f,
                additive: true
            );
        }

        string label = ready ? "✦ EIDOLON ×30 [RMB EXEC] ✦" : $"EIDOLON ×{Marks}/30";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 pos = npc.Top - screenPos + new Vector2(0f, -26f);
        Color col = ready
            ? Color.Lerp(CultistGold, StarlightWhite, pulse)
            : Color.Lerp(AstralViolet, CyanConstell, Marks / (float)ExecutionMarkThreshold);
        float sc = ready ? 0.86f : 0.72f;

        Color outline = new(8, 5, 22, 235);
        spriteBatch.DrawString(font, label, pos + new Vector2(-1.4f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(1.4f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, -1.4f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, 1.4f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos, col, 0f, orig, sc, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Управляет 12-секундным КД ПКМ-рывка Eidolon Riftscythe, контакт-иммуном на 1-м рывке,
/// полной неуязвимостью при казни 30 меток, поиском безопасной точки >=400px и позами косы!
/// </summary>
public sealed class EidolonRiftPlayer : ModPlayer
{
    public const int RiftDashCooldownTicks = 12 * 60; // Ровно 12 секунд КД ПКМ!

    public int RiftDashCooldown { get; private set; }
    public bool UppercutReadyDuringCd { get; private set; }
    private int _contactImmuneTicks;
    private int _fullImmuneTicks;
    private int _astralPhaseVisualTicks;

    // Живая поза косы для слоя Between(Torso, ArmOverItem)
    private int _activePoseTicks;
    public Vector2 ScytheHandWorld { get; private set; }
    public float ScytheRot { get; private set; }
    public bool ScytheFlip { get; private set; }
    public float ScytheScale { get; private set; } = 0.62f;
    public float ScytheGlow { get; private set; } = 1.85f;

    public bool CanUseRiftDash => RiftDashCooldown <= 0;
    public bool CanUseUppercut => RiftDashCooldown > 0 && UppercutReadyDuringCd;
    public bool HasActivePose => _activePoseTicks > 0;

    public void StartRiftDashCooldown()
    {
        RiftDashCooldown = RiftDashCooldownTicks;
        UppercutReadyDuringCd = true; // Разблокирует РОВНО 1 апперкот на время этого КД ПКМ!
    }

    public bool TryConsumeUppercutCharge()
    {
        if (!CanUseUppercut)
            return false;
        UppercutReadyDuringCd = false;
        return true;
    }
    public void KeepContactImmune(int ticks = 4) => _contactImmuneTicks = Math.Max(_contactImmuneTicks, ticks);

    public void GrantFullImmunity(int ticks = 36)
    {
        _fullImmuneTicks = Math.Max(_fullImmuneTicks, ticks);
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, ticks);
        _astralPhaseVisualTicks = Math.Max(_astralPhaseVisualTicks, ticks);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.62f, float glow = 1.95f)
    {
        _activePoseTicks = 2;
        ScytheHandWorld = handWorld;
        ScytheRot = drawRot;
        ScytheFlip = flipVertically;
        ScytheScale = scale;
        ScytheGlow = glow;
    }

    /// <summary>
    /// Ищет ближайшую свободную от блоков и вражеских снарядов безопасную зону минимум в 400px от ударенного врага!
    /// </summary>
    public Vector2 FindSafeRetreatSpot(Vector2 enemyCenter, float minDistFromEnemy = 400f, float maxDistFromEnemy = 660f)
    {
        Vector2 bestCenter = Player.MountedCenter + (Player.MountedCenter - enemyCenter).SafeNormalize(new Vector2(-Player.direction, -0.35f)) * (minDistFromEnemy + 20f);
        float bestScore = float.MinValue;
        float[] radii = new float[]
        {
            minDistFromEnemy + 16f,
            MathHelper.Lerp(minDistFromEnemy + 16f, maxDistFromEnemy, 0.38f),
            MathHelper.Lerp(minDistFromEnemy + 16f, maxDistFromEnemy, 0.72f),
            maxDistFromEnemy
        };

        int pw = Player.width;
        int ph = Player.height;

        for (int ri = 0; ri < radii.Length; ri++)
        {
            float r = radii[ri];
            const int samples = 24;
            for (int si = 0; si < samples; si++)
            {
                float ang = (si / (float)samples) * MathHelper.TwoPi;
                Vector2 candCenter = enemyCenter + ang.ToRotationVector2() * r;
                Vector2 candTopLeft = candCenter - new Vector2(pw * 0.5f, ph * 0.5f);

                if (candTopLeft.X < 640f || candTopLeft.X > Main.maxTilesX * 16f - 640f
                    || candTopLeft.Y < 640f || candTopLeft.Y > Main.maxTilesY * 16f - 640f)
                    continue;
                if (Collision.SolidCollision(candTopLeft, pw, ph))
                    continue;

                float minThreatDist = 900f;
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (!p.active || !p.hostile || p.damage <= 0)
                        continue;
                    float d = Vector2.Distance(candCenter, p.Center);
                    if (d < minThreatDist) minThreatDist = d;
                    float dFut = Vector2.Distance(candCenter, p.Center + p.velocity * 6f);
                    if (dFut < minThreatDist) minThreatDist = dFut;
                }
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || n.friendly || n.damage <= 0)
                        continue;
                    float d = Vector2.Distance(candCenter, n.Center);
                    if (ShadowStepPlayer.IsProjectileLikeNPC(n))
                    {
                        if (d < minThreatDist) minThreatDist = d;
                    }
                    else if (d < 140f)
                    {
                        minThreatDist = MathF.Min(minThreatDist, d * 0.6f);
                    }
                }

                float distFromPlayer = Vector2.Distance(Player.MountedCenter, candCenter);
                float safeBonus = minThreatDist >= 200f ? 460f : 0f;
                float heightPref = candCenter.Y <= enemyCenter.Y + 30f ? 40f : -15f;
                float score = safeBonus + MathF.Min(minThreatDist, 420f) * 1.45f - distFromPlayer * 0.22f - ri * 25f + heightPref;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCenter = candCenter;
                }
            }
        }

        return bestCenter;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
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

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (_astralPhaseVisualTicks > 0)
        {
            r = r * 0.45f + 0.25f;
            g = g * 0.55f + 0.22f;
            b = MathF.Min(1f, b * 1.25f + 0.45f);
            fullBright = true;
        }
    }

    public override void ResetEffects()
    {
        if (RiftDashCooldown > 0)
        {
            RiftDashCooldown--;
            if (RiftDashCooldown == 0)
                UppercutReadyDuringCd = false;
        }
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_astralPhaseVisualTicks > 0) _astralPhaseVisualTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<EidolonRiftscythe>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
            return;

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<EidolonScytheComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<EidolonRiftDashHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<EidolonUppercutHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.78f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.58f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        RiftDashCooldown = 0;
        UppercutReadyDuringCd = false;
        _contactImmuneTicks = 0;
        _fullImmuneTicks = 0;
        _astralPhaseVisualTicks = 0;
        _activePoseTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует косу Eidolon Riftscythe строго в слое Between(Torso, ArmOverItem), чтобы ладонь лежала поверх древка!
/// </summary>
public sealed class EidolonRiftscytheDrawLayer : PlayerDrawLayer
{
    private static readonly Color AstralViolet = new(156, 98, 255);
    private static readonly Color CyanConstell = new(96, 228, 255);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<EidolonRiftscythe>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var ep = p.GetModPlayer<EidolonRiftPlayer>();
        int itemType = ModContent.ItemType<EidolonRiftscythe>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(EidolonRiftscythe.GlowAssetPath).Value;

        if (ep.HasActivePose)
        {
            Vector2 origA = new(69f, ep.ScytheFlip ? (tex.Height - 177f) : 177f);
            SpriteEffects fxA = ep.ScytheFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = ep.ScytheHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, ep.ScytheRot, origA, ep.ScytheScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(AstralViolet, ep.ScytheGlow), ep.ScytheRot, origA, ep.ScytheScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.1f) * 0.025f;
        bool flip = p.direction < 0;
        float armRot = (-0.78f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.22f : -0.92f) + breath * p.direction;
        const float tipAng = -0.8529f;
        Vector2 orig = new(69f, flip ? (tex.Height - 177f) : 177f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.60f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(AstralViolet, 1.55f), rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(CyanConstell, 0.80f), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// HUD-индикатор 12-секундного КД ПКМ-рывка Eidolon Riftscythe под локальным игроком!
/// </summary>
public sealed class EidolonRiftHudOverlay : ModSystem
{
    private static readonly Color VoidMid = new(12, 8, 28);
    private static readonly Color AstralViolet = new(142, 82, 245);
    private static readonly Color CyanConstell = new(96, 228, 255);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<EidolonRiftscythe>())
            return;

        var ep = p.GetModPlayer<EidolonRiftPlayer>();
        if (ep.RiftDashCooldown <= 0)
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

        float cdFrac = 1f - Math.Clamp(ep.RiftDashCooldown / (float)EidolonRiftPlayer.RiftDashCooldownTicks, 0f, 1f);
        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, 18f), cdFrac,
            widthPx: 72f, darkColor: VoidMid, fillColor: AstralViolet, coreColor: CyanConstell
        );

        string txt = ep.CanUseUppercut
            ? $"RIFT CD {ep.RiftDashCooldown / 60f:0.0}s • [RMB: UPPERCUT]"
            : $"RIFT DASH CD {ep.RiftDashCooldown / 60f:0.0}s";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(txt) * 0.5f;
        Vector2 pos = p.Bottom + new Vector2(0f, 32f) - Main.screenPosition;
        sb.DrawString(font, txt, pos + new Vector2(1.3f, 1.3f), Color.Black, 0f, orig, 0.62f, SpriteEffects.None, 0f);
        sb.DrawString(font, txt, pos, ep.CanUseUppercut ? new Color(244, 212, 118) : CyanConstell, 0f, orig, 0.62f, SpriteEffects.None, 0f);

        sb.End();
    }
}

/// <summary>
/// Eidolon Riftscythe — Тир 6 #5 (Post-Lunatic Cultist, OccultDamageClass, Corrupt Lvl 3 Apostate).
/// Замыкающее оружие Тира 6: 6-шаговая разнотемповая комбинация с ударами косы из-под врага +
/// 2-ступенчатый телеграфируемый рывок ПКМ (Вариант А, КД 12с) с портальной казнью на 30 метках и отходом >=400px!
/// </summary>
public sealed class EidolonRiftscythe : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/EidolonRiftscythe/EidolonRiftscythe";
    public const string GlowAssetPath = "helluvia01/Content/Assets/EidolonRiftscythe/EidolonRiftscythe_Glow";

    private static readonly Color AstralViolet = new(148, 86, 248);
    private static readonly Color CyanConstell = new(96, 228, 255);
    private static readonly Color CultistGold = new(242, 204, 108);
    private static readonly Color StarlightWhite = new(246, 240, 255);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<EidolonScytheComboHoldout>();

    // Tier 3 Corruption: Apostate (-94..-70)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was severed across dimensions by Eidolon Riftscythe.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 32, 12f, 46f, AstralViolet, CyanConstell, 0.89f, 10, 22, 1.52f);
        ParticleSystem.SpawnBurst(EffectDrawing.EidolonAstralShardParticle, pos, 22, 5f, 18f, 0.90f, 1.70f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.86f, 0.15f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: AstralViolet,
            SecondaryColor: CyanConstell,
            Intensity: 2.70f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.50f,
            PulseSpeed: 5.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.55f, 0.48f, 1.12f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Cyan,
        Value = Item.sellPrice(gold: 21, silver: 50),
        Damage = 215,
        Crit = 18,
        Knockback = 7.5f,
        UseTicks = 16,
        AutoReuse = true,

        // Точная геометрия 256x256 EidolonRiftscythe (Вариант 1)
        Grip = new Vector2(69f, 177f),
        TipAngle = -0.8529f,
        Length = 209f,
        Scale = 0.62f,
        HitBox = 44f,

        BladeLight = new Vector3(0.55f, 0.48f, 1.12f),
        SheenColor = CyanConstell,
        SwingSound = SoundID.Item71 with { Pitch = -0.18f, PitchVariance = 0.12f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: AstralViolet,
            DarkColor: new Color(10, 7, 24),
            HighlightColor: StarlightWhite,
            AuraColor: CyanConstell,
            OutlineColor: new Color(6, 4, 16),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.68f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 560f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Astral Rift War-Scythe — Occult • Tier 3 Corruption (Apostate)", CultistGold),

                TooltipEntry.Ability("LMB — 6-Step Variable-Tempo Combo & Under-Rift Scythe Strikes", AstralViolet),
                TooltipEntry.Text("Cycles 6 slashes of shifting tempo (fast sweeps, X-cross, heavy guillotine, lightning 360° & grand 360°).\nEvery hit opens an [c/60E4FF:astral rift beneath the enemy] slicing upward and stacking [c/F2CC6C:Eidolon Marks (up to 30)]."),

                TooltipEntry.Ability("RMB (Hold & Aim • 12s CD) — Two-Stage Vector Rift Dash & 30-Mark Portal Execution", CyanConstell),
                TooltipEntry.Text("Press [c/F6F0FF:RMB] to anchor Dash 1 (up to [c/F2CC6C:500px]), drag cursor to aim Dash 2's telegraph, then release:\ncontact-immune dash to anchor -> second dash along telegraph. Hitting a [c/F2CC6C:30-Mark] foe grants [c/60E4FF:full invulnerability],\nunleashes [c/9456F8:8 surrounding portal scythes], and retreats to a safe spot [c/60E4FF:>=400px] away!"),
                TooltipEntry.Bullet("[c/F2CC6C:Cooldown Uppercut (1x per RMB CD):] While Rift Dash is on cooldown, press [c/F6F0FF:RMB once] to unleash a wide rising\nuppercut with a slight upward hop that spawns [c/60E4FF:portal scythes] on hit!"),

                TooltipEntry.Quote(
                    "«Measure the heavens, fold the distance, and let the stars reap from below.»"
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
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<EidolonRiftDashHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<EidolonUppercutHoldout>()] > 0)
            return false;

        var ep = player.GetModPlayer<EidolonRiftPlayer>();
        if (player.altFunctionUse == 2)
            return ep.CanUseRiftDash || ep.CanUseUppercut;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<EidolonScytheComboHoldout>()] > 0)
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
        var ep = player.GetModPlayer<EidolonRiftPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (!ep.CanUseRiftDash && !ep.CanUseUppercut)
                return false;

            int comboType = ModContent.ProjectileType<EidolonScytheComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboType)
                    p.Kill();
            }

            comboPlayer.ResetCombo();

            // 1. Пока обычный ПКМ на КД -> разовый мощный апперкот с подбросом и спавном кос на враге!
            if (!ep.CanUseRiftDash && ep.TryConsumeUppercutCharge())
            {
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<EidolonUppercutHoldout>(),
                    damage,
                    knockback * 1.5f,
                    player.whoAmI,
                    ai0: Type
                );
                return false;
            }

            // 2. Обычный ПКМ готов -> 2-ступенчатый рывок с телеграфом (после него откроется 1 апперкот на время КД)!
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<EidolonRiftDashHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int baseDur = Math.Max(11, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 6, // 6 ударов с разной скоростью!
            durationTicks: baseDur,
            comboWindowTicks: 58
        );

        // Индивидуальная скорость (разный темп) для каждого из 6 шагов!
        float speedFactor = step switch
        {
            0 => 0.72f, // Быстрый низкий подрез (~11t)
            1 => 0.78f, // Резкий обратный восходящий (~12t)
            2 => 0.96f, // Хлёсткий двойной X-перехлёст (~15t)
            3 => 1.38f, // Тяжёлая замедленная гильотина (~22t)
            4 => 0.82f, // Молниеносный диагональный 360° (~13t)
            _ => 1.44f  // Монументальный финальный 360° (~23t)
        };
        int stepDur = Math.Max(9, (int)MathF.Round(baseDur * speedFactor));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<EidolonScytheComboHoldout>(),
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
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.FragmentNebula, 10)
            .AddIngredient(ItemID.FragmentVortex, 6)
            .AddIngredient(ItemID.Ectoplasm, 14);

        int calMat = MeleeCrossMod.CalamityItem("MeldConstruct", "AstralBar");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "ShootingStarFragment");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.FragmentStardust, 6);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

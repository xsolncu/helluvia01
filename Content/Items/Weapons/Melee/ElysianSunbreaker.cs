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
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет 4 независимыми ПКМ-ветками (5с / 12с / 16с / 30с) через переиспользуемый ComboBranchCooldownController,
/// защитой приёмов (contact immune, 40% DR от снарядов, полная неуязвимость 1.6с) и сальто-позами Elysian Sunbreaker!
/// </summary>
public sealed class ElysianSunbreakerPlayer : ModPlayer
{
    public const int BranchCrescentFlight = 0; // После 1-го или 2-го удара: КД 5с
    public const int BranchTwinUppercuts = 1;  // После 3-го удара (верт. снизу-вверх): КД 12с
    public const int BranchEightHoriz = 2;     // После 4-го удара (рывок + горизонталь): КД 16с
    public const int BranchUltimateSpin = 3;   // После 5-го удара (3 сальто-прокрута): КД 30с

    public readonly ComboBranchCooldownController Branches = new(
        new int[] { 5 * 60, 12 * 60, 16 * 60, 25 * 60 }, // SPIN КД -5с (30с -> 25с)!
        branchWindowMaxTicks: 144 // 2.4 сек оптимальное окно для нажатия ПКМ-ветки после удара ЛКМ!
    );

    private int _contactImmuneTicks;
    private int _fullImmuneTicks;
    private int _projDrTicks;
    private float _projDrRatio;
    private int _somersaultRotTicks;
    private float _somersaultAngle;

    public struct AxeAfterimageEntry
    {
        public bool Active;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 10;
    public readonly AxeAfterimageEntry[] AxeAfterimages = new AxeAfterimageEntry[AfterimageCap];
    private int _afterimageCur;
    private int _playerShadowAfterimageTicks;

    public void KeepBlitzAfterimages(int ticks = 6) =>
        _playerShadowAfterimageTicks = Math.Max(_playerShadowAfterimageTicks, ticks);

    public void RecordAxeAfterimage(Vector2 handWorld, float drawRot, bool flipVertically, float scale, int maxAge = 12)
    {
        AxeAfterimages[_afterimageCur] = new AxeAfterimageEntry
        {
            Active = true,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flipVertically,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    // Живая поза топора для слоя Between(Torso, ArmOverItem)
    private int _activePoseTicks;
    public Vector2 AxeHandWorld { get; private set; }
    public float AxeRot { get; private set; }
    public bool AxeFlip { get; private set; }
    public float AxeScale { get; private set; } = 0.50f;
    public float AxeGlow { get; private set; } = 1.90f;

    public bool HasActivePose => _activePoseTicks > 0;
    public bool CanExtendUppercutDive { get; private set; }
    private int _uppercutDivePromptTicks;

    // Воспламенение топора (загорается на 3-м вертикальном ударе ЛКМ!)
    public int IgnitedTicks { get; private set; }
    public bool IsAxeIgnited => IgnitedTicks > 0;
    public float IgnitionAlpha => Math.Clamp(IgnitedTicks / 42f, 0f, 1f);

    public void IgniteAxe(int durationTicks = 6 * 60) =>
        IgnitedTicks = Math.Max(IgnitedTicks, durationTicks);

    public void NotifyUppercutDiveAvailable(int ticks = 3) { CanExtendUppercutDive = true; _uppercutDivePromptTicks = Math.Max(_uppercutDivePromptTicks, ticks); }

    public static int MapComboStepToBranch(int comboStep) => comboStep switch
    {
        0 or 1 => BranchCrescentFlight,
        2 => BranchTwinUppercuts,
        3 => BranchEightHoriz,
        _ => BranchUltimateSpin
    };

    public void RegisterLmbStepForBranch(int comboStep) =>
        Branches.RegisterComboBranch(MapComboStepToBranch(comboStep));

    public void KeepCombatProtection(int contactImmuneTicks, int projDrTicks = 0, float projDrRatio = 0.40f, int fullImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (projDrTicks > 0)
        {
            _projDrTicks = Math.Max(_projDrTicks, projDrTicks);
            _projDrRatio = MathF.Max(_projDrRatio, projDrRatio);
        }
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
    }

    public void ReportSomersaultRotation(float fullRotRad)
    {
        _somersaultRotTicks = 2;
        _somersaultAngle = fullRotRad;
    }

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.50f, float glow = 2.15f)
    {
        _activePoseTicks = 2;
        AxeHandWorld = handWorld;
        AxeRot = drawRot;
        AxeFlip = flipVertically;
        AxeScale = scale;
        AxeGlow = glow;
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

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_projDrTicks <= 0 || _projDrRatio <= 0f)
            return;

        bool isProj = modifiers.DamageSource.SourceProjectileType > 0
            || (modifiers.DamageSource.SourceProjectileLocalIndex >= 0 && modifiers.DamageSource.SourceProjectileLocalIndex < Main.maxProjectiles)
            || (modifiers.DamageSource.TryGetCausingEntity(out Entity? c) && (c is Projectile || (c is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn))));

        if (isProj)
            modifiers.FinalDamage *= (1f - Math.Clamp(_projDrRatio, 0f, 0.75f));
    }

    public override void ResetEffects()
    {
        Branches.Tick();

        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_projDrTicks > 0)
        {
            _projDrTicks--;
            if (_projDrTicks == 0) _projDrRatio = 0f;
        }
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (IgnitedTicks > 0) IgnitedTicks--;
        if (_playerShadowAfterimageTicks > 0) _playerShadowAfterimageTicks--;
        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!AxeAfterimages[i].Active) continue;
            AxeAfterimages[i].Age++;
            if (AxeAfterimages[i].Age >= AxeAfterimages[i].MaxAge)
                AxeAfterimages[i].Active = false;
        }
        if (_uppercutDivePromptTicks > 0) { _uppercutDivePromptTicks--; if (_uppercutDivePromptTicks == 0) CanExtendUppercutDive = false; }

        if (_playerShadowAfterimageTicks > 0)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        if (_somersaultRotTicks > 0)
        {
            _somersaultRotTicks--;
            if (_somersaultRotTicks == 0)
                Player.fullRotation = 0f;
        }
    }

    public override void PostUpdate()
    {
        if (_playerShadowAfterimageTicks > 0)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        if (_somersaultRotTicks > 0)
        {
            Player.fullRotationOrigin = Player.Size * 0.5f;
            Player.fullRotation = _somersaultAngle;
        }

        int itemType = ModContent.ItemType<ElysianSunbreaker>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
            return;

        // Пока топор горит (после 3-го вертикального удара) — выбрасываем живое солнечное пламя прямо с лезвия!
        if (IsAxeIgnited && !Main.dedServ)
        {
            Vector2 axeHeadWorld;
            if (HasActivePose)
            {
                float dirAng = AxeRot + (AxeFlip ? 0.8380f : -0.8380f);
                axeHeadWorld = AxeHandWorld + dirAng.ToRotationVector2() * (148f * AxeScale);
            }
            else
            {
                float breathI = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.022f;
                float armI = (-0.76f + breathI) * Player.direction;
                float bladeI = (Player.direction > 0 ? -2.22f : -0.92f) + breathI * Player.direction;
                Vector2 handI = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armI);
                axeHeadWorld = handI + bladeI.ToRotationVector2() * (148f * 0.49f);
            }

            Lighting.AddLight(axeHeadWorld, new Vector3(1.25f, 0.62f, 0.14f) * IgnitionAlpha);
            if (Main.GameUpdateCount % 2 == 0)
            {
                for (int f = 0; f < 2; f++)
                {
                    ParticleSystemStyle fst = (f == 0)
                        ? EffectDrawing.ElysianSolarFirePlumeParticle
                        : EffectDrawing.ElysianEmberFlakeParticle;
                    ParticleSystem.Spawn(
                        fst,
                        axeHeadWorld + Main.rand.NextVector2Circular(18f, 18f),
                        new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-4.6f, -1.6f)) + Player.velocity * 0.25f,
                        scaleMult: Main.rand.NextFloat(0.75f, 1.38f) * (0.65f + 0.35f * IgnitionAlpha),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<ElysianSunbreakerComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ElysianSunbreakerRmbHoldout>()] > 0;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.022f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.76f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.56f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        Branches.Reset();
        _contactImmuneTicks = 0;
        _fullImmuneTicks = 0;
        _projDrTicks = 0;
        _projDrRatio = 0f;
        _somersaultRotTicks = 0;
        _activePoseTicks = 0;
        _playerShadowAfterimageTicks = 0;
        Array.Clear(AxeAfterimages, 0, AxeAfterimages.Length);
        _uppercutDivePromptTicks = 0;
        CanExtendUppercutDive = false;
        IgnitedTicks = 0;
        Player.fullRotation = 0f;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует большой двуручный топор Elysian Sunbreaker строго в слое Between(Torso, ArmOverItem)!
/// </summary>
public sealed class ElysianSunbreakerDrawLayer : PlayerDrawLayer
{
    private static readonly Color AmberGold = new(255, 198, 56);
    private static readonly Color ElysianMint = new(142, 250, 132);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ElysianSunbreaker>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var ep = p.GetModPlayer<ElysianSunbreakerPlayer>();
        int itemType = ModContent.ItemType<ElysianSunbreaker>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(ElysianSunbreaker.GlowAssetPath).Value;

        // Рисуем пылающие солнечные afterimage топора позади игрока во время Blitz и Spin!
        for (int i = 0; i < ElysianSunbreakerPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref ep.AxeAfterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new(68f, ai.Flip ? (tex.Height - 176f) : 176f);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            Color solarGhost = new Color(255, 118, 16) * (0.62f * f2);
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, solarGhost, ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(new Color(255, 198, 42), 1.45f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        float ignPulse = ep.IsAxeIgnited ? (ep.IgnitionAlpha * (0.85f + 0.20f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f))) : 0f;

        if (ep.HasActivePose)
        {
            Vector2 origA = new(68f, ep.AxeFlip ? (tex.Height - 176f) : 176f);
            SpriteEffects fxA = ep.AxeFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = ep.AxeHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, ep.AxeRot, origA, ep.AxeScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(AmberGold, ep.AxeGlow + ignPulse * 1.15f), ep.AxeRot, origA, ep.AxeScale, fxA, 0));
            if (ignPulse > 0.05f)
            {
                drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(new Color(255, 86, 12), 1.65f * ignPulse), ep.AxeRot, origA, ep.AxeScale * 1.05f, fxA, 0));
                drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(new Color(255, 250, 212), 1.05f * ignPulse), ep.AxeRot, origA, ep.AxeScale, fxA, 0));
            }
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.022f;
        bool flip = p.direction < 0;
        float armRot = (-0.76f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.22f : -0.92f) + breath * p.direction;
        const float tipAng = -0.8380f;
        Vector2 orig = new(68f, flip ? (tex.Height - 176f) : 176f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.49f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(AmberGold, 1.50f + ignPulse * 1.25f), rot, orig, scale, fx, 0));
        if (ignPulse > 0.05f)
        {
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(new Color(255, 86, 12), 1.65f * ignPulse), rot, orig, scale * 1.05f, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(new Color(255, 250, 212), 1.00f * ignPulse), rot, orig, scale, fx, 0));
        }
        else
        {
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(ElysianMint, 0.55f), rot, orig, scale, fx, 0));
        }
    }
}

/// <summary>
/// Чистый HUD поверх оружия/игрока (ModifyInterfaceLayers):
/// отображает 4 независимых КД ПКМ-веток (`[1-2: 5s] [3: 12s] [4: 16s] [5: 30s]`) и подсвечивает активную ветку комбо!
/// </summary>
public sealed class ElysianSunbreakerHudOverlay : ModSystem
{
    private static readonly string[] BranchNames = new string[] { "1-2:CRESC", "3:UPP", "4:BLITZ", "5:SPIN" };
    private static readonly Color BasaltDark = new(22, 11, 8);
    private static readonly Color AmberGold = new(255, 206, 62);
    private static readonly Color ElysianMint = new(142, 250, 132);
    private static readonly Color HolyCore = new(255, 250, 224);
    private static readonly Color MutedGray = new(148, 138, 128);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Elysian Sunbreaker Branch HUD",
            delegate
            {
                DrawBranchHud(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawBranchHud(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<ElysianSunbreaker>())
            return;

        var ep = p.GetModPlayer<ElysianSunbreakerPlayer>();
        bool anyCd = false;
        for (int i = 0; i < 4 && !anyCd; i++)
            if (ep.Branches.GetCooldownTicks(i) > 0) anyCd = true;

        if (!ep.Branches.HasActiveWindow && !anyCd && !ep.CanExtendUppercutDive)
            return;

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float nextY = 20f;

        if (ep.CanExtendUppercutDive)
        {
            string diveTxt = "✦ PRESS RMB -> 360° DIVE SLAM! ✦";
            Vector2 dOrig = font.MeasureString(diveTxt) * 0.5f;
            Vector2 dPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, diveTxt, dPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, dOrig, 0.62f, SpriteEffects.None, 0f);
            sb.DrawString(font, diveTxt, dPos, HolyCore, 0f, dOrig, 0.62f, SpriteEffects.None, 0f);
            nextY += 15f;
        }
        else if (ep.Branches.HasActiveWindow)
        {
            int activeIdx = ep.Branches.LastBranchIndex;
            bool ready = ep.Branches.IsBranchReady(activeIdx);
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), ep.Branches.WindowFraction,
                widthPx: 88f, darkColor: BasaltDark,
                fillColor: ready ? ElysianMint : MutedGray,
                coreColor: HolyCore
            );
            nextY += 14f;
        }

        const float gap = 8f;
        const float sc = 0.54f;
        string[] labels = new string[4];
        float totalW = 0f;
        for (int i = 0; i < 4; i++)
        {
            int cd = ep.Branches.GetCooldownTicks(i);
            bool active = ep.Branches.HasActiveWindow && ep.Branches.LastBranchIndex == i;
            labels[i] = cd > 0
                ? $"{BranchNames[i]} {cd / 60f:0.0}s"
                : (active ? $"[RMB {BranchNames[i]}]" : $"{BranchNames[i]} RDY");
            totalW += font.MeasureString(labels[i]).X * sc + gap;
        }

        float curX = (p.Bottom.X - Main.screenPosition.X) - (totalW - gap) * 0.5f;
        float cy = p.Bottom.Y + nextY - Main.screenPosition.Y;

        for (int i = 0; i < 4; i++)
        {
            int cd = ep.Branches.GetCooldownTicks(i);
            bool active = ep.Branches.HasActiveWindow && ep.Branches.LastBranchIndex == i;
            Color col = cd > 0
                ? (active ? new Color(235, 118, 92) : MutedGray)
                : (active ? ElysianMint : AmberGold * 0.78f);

            Vector2 sz = font.MeasureString(labels[i]) * sc;
            Vector2 pos = new(curX, cy - sz.Y * 0.5f);
            sb.DrawString(font, labels[i], pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
            sb.DrawString(font, labels[i], pos, col, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
            curX += sz.X + gap;
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }
}

/// <summary>
/// Elysian Sunbreaker — Тир 7 #5 (ЗАКРЫВАЕТ ТИР 7 5/5! Post-Providence, DamageClass.Melee, PrimordialFlame).
/// Большой двуручный топор Провиденс с 5-шаговым комбо ЛКМ и 4 уникальными ПКМ-ветками (свои КД: 5с / 12с / 16с / 30с)!
/// </summary>
public sealed class ElysianSunbreaker : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/ElysianSunbreaker/ElysianSunbreaker";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ElysianSunbreaker/ElysianSunbreaker_Glow";

    private static readonly Color AmberFlame = new(242, 124, 22);
    private static readonly Color ElysianMint = new(142, 250, 132);
    private static readonly Color HolyCore = new(255, 250, 224);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<ElysianSunbreakerComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: AmberFlame,
            SecondaryColor: ElysianMint,
            Intensity: 2.70f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.48f,
            CoreOpacity: 1.48f,
            PulseSpeed: 5.6f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.08f, 0.78f, 0.28f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 34),
        Damage = 265, // Умеренный, сбалансированный Post-Providence урон без раздувания!
        Crit = 16,
        Knockback = 8.6f,
        UseTicks = 18,
        AutoReuse = true,

        // Точная геометрия 256x256 (Вариант 2)
        Grip = new Vector2(68f, 176f),
        TipAngle = -0.8380f,
        Length = 236f,
        Scale = 0.50f,
        HitBox = 44f,

        BladeLight = new Vector3(1.08f, 0.78f, 0.28f),
        SheenColor = ElysianMint,
        SwingSound = SoundID.Item71 with { Pitch = -0.26f, PitchVariance = 0.12f, Volume = 0.94f },

        IdleStance = null, // Рисуется в ElysianSunbreakerDrawLayer в слое Between(Torso, ArmOverItem)!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: AmberFlame,
            DarkColor: new Color(22, 11, 8),
            HighlightColor: HolyCore,
            AuraColor: ElysianMint,
            OutlineColor: new Color(10, 5, 4),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.68f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 585f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Providence Executioner Greataxe — Melee • Primordial Flame", ElysianMint),

                TooltipEntry.Ability("LMB — 5-Step Greataxe Combo", AmberFlame),
                TooltipEntry.Text("2 rapid heavy diagonal cleaves -> rising vertical cleave ([c/FF860A:ignites the greataxe!]) -> short dash & horizontal cleave ->\ntriple vertical [c/FFFAD8:360° somersault] spins. Every strike inflicts [c/F27C16:Primordial Flame]."),

                TooltipEntry.Ability("RMB — 4 Combo-Branch Techniques (Independent Cooldowns!)", HolyCore),
                TooltipEntry.Bullet("[c/8EFA84:After Hit 1 or 2 (5s CD):] Contact-immune somersault flight firing [c/FFFAD8:4 simultaneous solar Crescents], pulsing 360° blasts & ending in a [c/FFFAD8:severing dash to cursor]."),
                TooltipEntry.Bullet("[c/8EFA84:After Hit 3 (12s CD):] Teleports beneath & in front of boss -> [c/FFFAD8:2 uppercuts] (contact immune + 40% proj DR); press [c/8EFA84:RMB again] for [c/FFFAD8:360° Dive Slam -> safe-spot severing dash]!"),
                TooltipEntry.Bullet("[c/8EFA84:After Hit 4 (16s CD):] Auto-aims boss (contact immune + [c/FFFAD8:70% proj DR]), warping to the [c/FFFAD8:nearest safe strike point] after each of 8 flaming cleaves!"),
                TooltipEntry.Bullet("[c/8EFA84:After Hit 5 (25s CD):] High-speed invulnerable somersault spin-dash (+20% size) -> corner warp -> return spin -> [c/FFFAD8:final execution cut to cursor]!"),

                TooltipEntry.Quote(
                    "«Carved from the shattered core of the Profaned Goddess—every swing opens a different path of execution.»"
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
        Item.DamageType = DamageClass.Melee;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ElysianSunbreakerRmbHoldout>()] > 0)
            return false;

        var ep = player.GetModPlayer<ElysianSunbreakerPlayer>();
        if (player.altFunctionUse == 2)
            return ep.Branches.CanTriggerActiveBranch(out _);

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ElysianSunbreakerComboHoldout>()] > 0)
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
        var ep = player.GetModPlayer<ElysianSunbreakerPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (!ep.Branches.TryConsumeActiveBranch(out int branchIdx))
                return false;

            int comboT = ModContent.ProjectileType<ElysianSunbreakerComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboT)
                    p.Kill();
            }

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<ElysianSunbreakerRmbHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: branchIdx,
                ai1: Type
            );
            return false;
        }

        // 5-шаговое комбо ЛКМ: 2 быстрых диагонали -> верт. снизу-вверх -> рывок+горизонталь -> 3 сальто 360°!
        int baseDur = Math.Max(12, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: baseDur,
            comboWindowTicks: 64
        );

        float tempo = step switch
        {
            0 => 0.72f, // Быстрый мощный диагональный удар 1 (~13t)
            1 => 0.72f, // Быстрый мощный диагональный удар 2 (~13t)
            2 => 1.00f, // Вертикальный удар снизу-вверх (~18t)
            3 => 0.90f, // Небольшой рывок + строго горизонтальный удар (~16t)
            _ => 1.90f  // Три вертикальных прокрута на 360° в сальто (~34t)
        };
        int dur = Math.Max(10, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ElysianSunbreakerComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: dur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 16)
            .AddIngredient(ItemID.FragmentSolar, 10)
            .AddIngredient(ItemID.Ectoplasm, 14);

        int calGeode = MeleeCrossMod.CalamityItem("DivineGeode", "UnholyEssence");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "SolarPebble");
        int crossMat = calGeode > 0 ? calGeode : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.FragmentVortex, 8);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

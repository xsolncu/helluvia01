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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Метки Души на врагах (стакаются от 1 до 10 от ударов косы Phylactery Greatscythe).
/// </summary>
public sealed class PhylacteryMarkGlobalNPC : GlobalNPC
{
    public const int MaxMarks = 10;
    public const int MarkDurationTicks = 12 * 60;

    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    public override bool InstancePerEntity => true;

    public int Marks { get; private set; }
    public int RemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;

    public void AddMark(int ownerWhoAmI, int amount = 1)
    {
        OwnerWhoAmI = ownerWhoAmI;
        Marks = Math.Clamp(Marks + Math.Max(1, amount), 1, MaxMarks);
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
            int interval = Marks >= 10 ? 3 : 7;
            if (Main.GameUpdateCount % interval == 0)
            {
                Vector2 pt = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.PhylacterySoulFlameParticle : EffectDrawing.PhylacterySoulShardParticle,
                    pt,
                    new Vector2(Main.rand.NextFloat(-1.0f, 1.0f), Main.rand.NextFloat(-3.2f, -1.0f)),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Marks <= 0 || RemainingTicks <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        string label = Marks >= MaxMarks ? "✦ SOUL×10 ✦" : $"SOUL×{Marks}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 sz = font.MeasureString(label);
        Vector2 orig = sz * 0.5f;
        Vector2 pos = npc.Top - screenPos + new Vector2(0f, -26f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
        Color col = Marks >= MaxMarks ? Color.Lerp(SoulCyan, SoulWhite, pulse) : Color.Lerp(SoulViolet, SoulCyan, 0.5f + 0.5f * pulse);
        float sc = Marks >= MaxMarks ? 0.88f : 0.78f;

        Color outline = new(8, 6, 22, 235);
        spriteBatch.DrawString(font, label, pos + new Vector2(-1.5f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(1.5f, 0f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, -1.5f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos + new Vector2(0f, 1.5f), outline, 0f, orig, sc, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos, col, 0f, orig, sc, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Управляет:
/// 1) Физическим качающимся светильником-филактерией (WeaponPendulumChain) на косе;
/// 2) Баффом 10 меток (+25% скорости атаки и +25% скорости бега на 10 сек) и окном воскрешения (60 сек);
/// 3) Воскрешением при смертельном уроне с 30% HP и переходом в форму 2 Душевных Серпов
///    (возврат к косе при смерти, окончании текущего босса или через 3 минуты!);
/// 4) Неуязвимостью на ПКМ (<6 меток) и no-contact-damage при рывке 2 Серпов!
/// </summary>
public sealed class PhylacteryPlayer : ModPlayer
{
    public const int TenMarkBuffDurationTicks = 10 * 60;      // 10 сек баффа +25% AS / +25% MS
    public const int RevivalPrimeWindowTicks = 60 * 60;       // 1 минута окно для воскрешения после ПКМ на 10 меток!
    public const int DualSicklesMaxDurationTicks = 3 * 60 * 60; // 3 минуты макс длительность 2 Серпов

    public readonly WeaponPendulumChain LanternChain = new(nodeCount: 4, segmentLengthPx: 8.5f, gravity: 0.72f, damping: 0.89f);

    public int TenMarkBuffTicks { get; private set; }
    public int RevivalPrimeTicks { get; private set; }
    public int DualSicklesTicksLeft { get; private set; }
    private int _trackedBossIndex = -1;
    private int _fullInvulnTicks;
    private int _noContactTicks;
    private int _sickleThrowCadence;
    private int _activeAttackAnchorTicks;
    private Vector2 _lastReportedAnchor;
    private Vector2 _lastReportedImpulse;

    public bool HasTenMarkBuff => TenMarkBuffTicks > 0;
    public bool IsRevivalPrimed => RevivalPrimeTicks > 0 && !IsDualSicklesActive;
    public bool IsDualSicklesActive => DualSicklesTicksLeft > 0;
    public bool CanThrowSickleNow => _sickleThrowCadence <= 0;

    public void StartSickleThrowCadence(int ticks = 10) => _sickleThrowCadence = Math.Max(_sickleThrowCadence, ticks);
    public void GrantFullInvuln(int ticks) => _fullInvulnTicks = Math.Max(_fullInvulnTicks, ticks);
    public void GrantNoContact(int ticks) => _noContactTicks = Math.Max(_noContactTicks, ticks);

    public void TriggerTenMarkReward()
    {
        TenMarkBuffTicks = TenMarkBuffDurationTicks;
        RevivalPrimeTicks = RevivalPrimeWindowTicks;
    }

    public void ReportLiveCollarAnchor(Vector2 collarAnchorWorld, Vector2 swingImpulse)
    {
        _activeAttackAnchorTicks = 2;
        _lastReportedAnchor = collarAnchorWorld;
        _lastReportedImpulse = swingImpulse;
    }

    private static int FindCurrentActiveBoss()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.boss && n.life > 0)
                return i;
        }
        return -1;
    }

    public int CountActiveThrownSickles()
    {
        int type = ModContent.ProjectileType<PhylacteryThrownSickle>();
        int c = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                c++;
        }
        return c;
    }

    public int CountLodgedSickles(out int primaryNpcIdx)
    {
        int type = ModContent.ProjectileType<PhylacteryThrownSickle>();
        int c = 0;
        primaryNpcIdx = -1;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type
                && p.ModProjectile is PhylacteryThrownSickle s && s.IsLodged)
            {
                c++;
                if (primaryNpcIdx < 0)
                    primaryNpcIdx = s.LodgedNpcIndex;
            }
        }
        return c;
    }

    public void KillAllThrownSickles()
    {
        int type = ModContent.ProjectileType<PhylacteryThrownSickle>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                p.Kill();
        }
    }

    public void ReturnToScytheForm(bool announce = true)
    {
        if (!IsDualSicklesActive)
            return;

        DualSicklesTicksLeft = 0;
        _trackedBossIndex = -1;
        KillAllThrownSickles();

        if (announce && !Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f, Volume = 0.85f }, Player.MountedCenter);
            CombatText.NewText(Player.Hitbox, new Color(56, 238, 224), "PHYLACTERY RESTORED", dramatic: true);
        }
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
    {
        // Если игрок умирает с косой в руках и за последнюю минуту делал ПКМ на 10 меток -> ВОСКРЕШЕНИЕ с 30% HP и 2 СЕРПА!
        int scytheType = ModContent.ItemType<PhylacteryGreatscythe>();
        if (Player.HeldItem.type == scytheType && IsRevivalPrimed)
        {
            RevivalPrimeTicks = 0;
            DualSicklesTicksLeft = DualSicklesMaxDurationTicks;
            _trackedBossIndex = FindCurrentActiveBoss();

            int healHp = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * 0.30f));
            Player.statLife = healHp;
            Player.immune = true;
            Player.immuneTime = Math.Max(Player.immuneTime, 90);
            GrantFullInvuln(60);

            playSound = false;
            genDust = false;

            if (!Main.dedServ)
            {
                Vector2 burstPos = LanternChain.TipWorld != Vector2.Zero ? LanternChain.TipWorld : Player.MountedCenter;
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.18f, Volume = 1.0f }, burstPos);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.92f }, burstPos);

                EffectDrawing.SpawnParallaxNeedleWave(burstPos, 36, 12f, 48f, new Color(56, 238, 224), new Color(176, 98, 255), 0.89f, 11, 22, 1.58f);
                ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulFlameParticle, burstPos, 28, 4.5f, 18f, 0.90f, 1.75f);
                ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulShardParticle, burstPos, 24, 5.5f, 20f, 0.85f, 1.65f);

                if (Player.whoAmI == Main.myPlayer)
                {
                    CombatText.NewText(Player.Hitbox, new Color(188, 118, 255), "SOUL PHYLACTERY SHATTERED!", dramatic: true);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        Player.MountedCenter, Vector2.UnitY, 9.0f, 11f, 14, 1200f
                    ));
                }
            }

            return false; // Отменяем смерть!
        }

        return base.PreKill(damage, hitDirection, pvp, ref playSound, ref genDust, ref damageSource);
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullInvulnTicks > 0 || _noContactTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj) => _fullInvulnTicks > 0 ? false : base.CanBeHitByProjectile(proj);
    public override bool FreeDodge(Player.HurtInfo info) => _fullInvulnTicks > 0 ? true : base.FreeDodge(info);

    public override void ResetEffects()
    {
        if (TenMarkBuffTicks > 0) TenMarkBuffTicks--;
        if (RevivalPrimeTicks > 0) RevivalPrimeTicks--;
        if (_fullInvulnTicks > 0) _fullInvulnTicks--;
        if (_noContactTicks > 0) _noContactTicks--;
        if (_sickleThrowCadence > 0) _sickleThrowCadence--;
        if (_activeAttackAnchorTicks > 0) _activeAttackAnchorTicks--;
    }

    public override void PostUpdateEquips()
    {
        if (HasTenMarkBuff && Player.HeldItem.type == ModContent.ItemType<PhylacteryGreatscythe>())
            Player.GetAttackSpeed(ModContent.GetInstance<OccultDamageClass>()) += 0.25f;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (HasTenMarkBuff)
        {
            Player.moveSpeed += 0.25f;
            Player.maxRunSpeed *= 1.18f;
            Player.runAcceleration *= 1.25f;
        }
    }

    public override void PostUpdate()
    {
        if (_fullInvulnTicks > 0)
        {
            Player.immune = true;
            Player.immuneTime = Math.Max(Player.immuneTime, 3);
        }

        // Таймер формы 2 Серпов: возвращаем косу по истечении 3 мин ИЛИ по окончании текущего босса!
        if (DualSicklesTicksLeft > 0)
        {
            DualSicklesTicksLeft--;
            bool bossEnded = false;
            if (_trackedBossIndex >= 0 && _trackedBossIndex < Main.maxNPCs)
            {
                NPC tracked = Main.npc[_trackedBossIndex];
                if (!tracked.active || !tracked.boss || tracked.life <= 0)
                    bossEnded = FindCurrentActiveBoss() < 0;
            }

            if (DualSicklesTicksLeft <= 0 || bossEnded)
                ReturnToScytheForm(announce: true);
        }

        // Позиционируем обе руки персонажа прямо на рукояти косы / серпов в покое (чтобы не стоял со спущенными руками!)
        int scytheType = ModContent.ItemType<PhylacteryGreatscythe>();
        bool holdingScythe = Player.active && !Player.dead && Player.HeldItem.type == scytheType;
        bool inAnyAttack = Player.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheHarvestHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySicklesKillAuraHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySickleRipHoldout>()] > 0;

        if (holdingScythe && !inAnyAttack)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.03f;
            if (!IsDualSicklesActive)
            {
                // Уверенный двуручный хват древка огромной косы (обе ладони держат обмотку рукояти!)
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.78f + breath) * Player.direction);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, (-1.18f + breath) * Player.direction);
            }
            else
            {
                // Парный хват двух серпов душ
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.52f + breath) * Player.direction);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.68f - breath) * Player.direction);
            }
        }

        // Симуляция физического светильника-филактерии на косе!
        if (!Main.dedServ && holdingScythe && !IsDualSicklesActive)
        {
            Vector2 anchor;
            Vector2 impulse;

            if (_activeAttackAnchorTicks > 0)
            {
                anchor = _lastReportedAnchor;
                impulse = _lastReportedImpulse;
            }
            else
            {
                float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.03f;
                float idleAngle = (Player.direction > 0 ? -0.78f : MathHelper.Pi + 0.78f) + breath * Player.direction;
                bool flip = Player.direction < 0;
                Vector2 handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (-0.78f + breath) * Player.direction);

                anchor = WeaponPendulumChain.ComputeWorldAnchorOnWeapon(
                    weaponPivotWorld: handWorld,
                    localAnchorFromGripPx: PhylacteryGreatscythe.CollarRingOffsetFromGrip,
                    bladeAngleInPlane: idleAngle,
                    tipAngle: PhylacteryGreatscythe.ScytheShaftAngle,
                    flipVertically: flip,
                    weaponScale: PhylacteryGreatscythe.ScytheVisualScale
                );
                impulse = -Player.velocity * 0.14f;
            }

            LanternChain.Update(anchor, impulse);

            // Лёгкий свет и душевные искорки прямо из физического качающегося фонаря
            Lighting.AddLight(LanternChain.TipWorld, new Vector3(0.24f, 0.92f, 0.95f) * (IsRevivalPrimed ? 1.25f : 0.72f));
            int sparkRate = IsRevivalPrimed ? 4 : 9;
            if (Main.GameUpdateCount % sparkRate == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.PhylacterySoulFlameParticle : EffectDrawing.PhylacterySoulShardParticle,
                    LanternChain.TipWorld + new Vector2(0f, 10f) + Main.rand.NextVector2Circular(5f, 5f),
                    new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.4f, -0.6f)),
                    scaleMult: IsRevivalPrimed ? 0.82f : 0.56f,
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void UpdateDead()
    {
        TenMarkBuffTicks = 0;
        RevivalPrimeTicks = 0;
        DualSicklesTicksLeft = 0;
        _trackedBossIndex = -1;
        _fullInvulnTicks = 0;
        _noContactTicks = 0;
        _sickleThrowCadence = 0;
        _activeAttackAnchorTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Отрисовка Phylactery Greatscythe в покое (коса + живой физический качающийся фонарь на цепи)
/// либо формы 2 Душевных Серпов в руках игрока!
/// </summary>
public sealed class PhylacteryIdleDrawLayer : PlayerDrawLayer
{
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color ChainIronDark = new(18, 20, 30);
    private static readonly Color ChainIronAccent = new(82, 128, 148);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<PhylacteryGreatscythe>())
            return false;

        if (p.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheComboHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheHarvestHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySicklesKillAuraHoldout>()] > 0
            || p.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySickleRipHoldout>()] > 0)
            return false;

        return true;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<PhylacteryPlayer>();
        float time = Main.GlobalTimeWrappedHourly;

        if (!pp.IsDualSicklesActive)
        {
            // ФОРМА КОСЫ + ФИЗИЧЕСКИЙ КАЧАЮЩИЙСЯ ФОНАРЬ!
            Texture2D tex = TextureAssets.Item[ModContent.ItemType<PhylacteryGreatscythe>()].Value;
            Texture2D glowTex = EffectDrawing.Texture(PhylacteryGreatscythe.GlowAssetPath).Value;
            Texture2D lanternTex = EffectDrawing.Texture(PhylacteryGreatscythe.LanternAssetPath).Value;
            Texture2D lanternGlow = EffectDrawing.Texture(PhylacteryGreatscythe.LanternGlowAssetPath).Value;

            float breath = MathF.Sin(time * 2.0f) * 0.03f;
            float idleAngle = (p.direction > 0 ? -0.78f : MathHelper.Pi + 0.78f) + breath * p.direction;
            bool flip = p.direction < 0;
            Vector2 origin = new(PhylacteryGreatscythe.ScytheGrip.X, flip ? (tex.Height - PhylacteryGreatscythe.ScytheGrip.Y) : PhylacteryGreatscythe.ScytheGrip.Y);
            float drawRot = idleAngle + (flip ? PhylacteryGreatscythe.ScytheShaftAngle : -PhylacteryGreatscythe.ScytheShaftAngle);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

            Vector2 handWorld = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (-0.78f + breath) * p.direction);
            Vector2 screenPos = handWorld - Main.screenPosition;

            drawInfo.DrawDataCache.Add(new DrawData(tex, screenPos, null, drawInfo.colorArmorBody, drawRot, origin, PhylacteryGreatscythe.ScytheVisualScale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, screenPos, null, EffectDrawing.Emission(SoulCyan, pp.IsRevivalPrimed ? 2.15f : 1.55f), drawRot, origin, PhylacteryGreatscythe.ScytheVisualScale, fx, 0));

            // Рисуем физический качающийся фонарь на цепи прямо в DrawDataCache поверх косы? Через PostDrawTiles ещё чище,
            // но для бесшовной синхронизации с кадром добавим прямо в DrawDataCache!
            Vector2 tipDir = (pp.LanternChain.TipWorld - pp.LanternChain.AnchorWorld).SafeNormalize(Vector2.UnitY);
            float ltRot = tipDir.ToRotation() - MathHelper.PiOver2;
            Vector2 ltScreen = pp.LanternChain.TipWorld - Main.screenPosition;
            Vector2 ltPivot = PhylacteryGreatscythe.LanternTopPivot;

            // Цепь от кольца косы до фонаря
            Vector2 a = pp.LanternChain.AnchorWorld;
            Vector2 b = pp.LanternChain.TipWorld;
            Vector2 seg = b - a;
            float len = seg.Length();
            if (len > 1f)
            {
                Texture2D rib = EffectDrawing.SoftBeamRibbon;
                Vector2 ribOrig = new(0f, rib.Height * 0.5f);
                float cRot = seg.ToRotation();
                drawInfo.DrawDataCache.Add(new DrawData(rib, a - Main.screenPosition, null, EffectDrawing.Surface(ChainIronDark, 0.95f), cRot, ribOrig, new Vector2((len + 2f) / rib.Width, 5.2f / rib.Height), SpriteEffects.None, 0));
                drawInfo.DrawDataCache.Add(new DrawData(rib, a - Main.screenPosition, null, EffectDrawing.Surface(ChainIronAccent, 0.85f), cRot, ribOrig, new Vector2(len / rib.Width, 2.6f / rib.Height), SpriteEffects.None, 0));
            }

            drawInfo.DrawDataCache.Add(new DrawData(lanternTex, ltScreen, null, drawInfo.colorArmorBody, ltRot, ltPivot, PhylacteryGreatscythe.LanternVisualScale, SpriteEffects.None, 0));
            drawInfo.DrawDataCache.Add(new DrawData(lanternGlow, ltScreen, null, EffectDrawing.Emission(SoulCyan, pp.IsRevivalPrimed ? 2.35f : 1.55f), ltRot, ltPivot, PhylacteryGreatscythe.LanternVisualScale, SpriteEffects.None, 0));
            if (pp.IsRevivalPrimed)
                drawInfo.DrawDataCache.Add(new DrawData(lanternGlow, ltScreen, null, EffectDrawing.Emission(SoulViolet, 1.15f), ltRot, ltPivot, PhylacteryGreatscythe.LanternVisualScale, SpriteEffects.None, 0));
            return;
        }

        // ФОРМА 2 ДУШЕВНЫХ СЕРПОВ В ПОКОЕ!
        int thrown = pp.CountActiveThrownSickles();
        int inHand = Math.Clamp(2 - thrown, 0, 2);
        if (inHand <= 0)
            return;

        Texture2D sickleTex = EffectDrawing.Texture(PhylacteryGreatscythe.SickleAssetPath).Value;
        Texture2D sickleGlow = EffectDrawing.Texture(PhylacteryGreatscythe.SickleGlowAssetPath).Value;
        float sBreath = MathF.Sin(time * 2.8f) * 0.04f;
        bool sFlip = p.direction < 0;
        Vector2 sOrig = new(PhylacteryGreatscythe.SickleGrip.X, sFlip ? (sickleTex.Height - PhylacteryGreatscythe.SickleGrip.Y) : PhylacteryGreatscythe.SickleGrip.Y);
        SpriteEffects sFx = sFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float frontAng = (p.direction > 0 ? 0.65f : MathHelper.Pi - 0.65f) + sBreath * p.direction;
        Vector2 frontPos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (-0.52f + sBreath) * p.direction) - Main.screenPosition;
        float frontRot = frontAng + (sFlip ? PhylacteryGreatscythe.SickleAxisAngle : -PhylacteryGreatscythe.SickleAxisAngle);
        drawInfo.DrawDataCache.Add(new DrawData(sickleTex, frontPos, null, drawInfo.colorArmorBody, frontRot, sOrig, PhylacteryGreatscythe.SickleVisualScale, sFx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(sickleGlow, frontPos, null, EffectDrawing.Emission(SoulCyan, 1.70f), frontRot, sOrig, PhylacteryGreatscythe.SickleVisualScale, sFx, 0));

        if (inHand >= 2)
        {
            float backAng = (p.direction > 0 ? -2.35f : -0.79f) - sBreath * p.direction;
            Vector2 backPos = p.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, (0.68f - sBreath) * p.direction) - Main.screenPosition;
            float backRot = backAng + (sFlip ? PhylacteryGreatscythe.SickleAxisAngle : -PhylacteryGreatscythe.SickleAxisAngle);
            drawInfo.DrawDataCache.Add(new DrawData(sickleTex, backPos, null, drawInfo.colorArmorBody * 0.94f, backRot, sOrig, PhylacteryGreatscythe.SickleVisualScale, sFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(sickleGlow, backPos, null, EffectDrawing.Emission(SoulViolet, 1.60f), backRot, sOrig, PhylacteryGreatscythe.SickleVisualScale, sFx, 0));
        }
    }
}

/// <summary>
/// Индикатор состояния филактерии (готовность воскрешения / бафф 10 меток / таймер формы 2 Серпов) над игроком.
/// </summary>
public sealed class PhylacteryStatusOverlay : ModSystem
{
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color AbyssDark = new(10, 10, 26);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<PhylacteryGreatscythe>())
            return;

        var pp = p.GetModPlayer<PhylacteryPlayer>();
        if (!pp.IsDualSicklesActive && !pp.IsRevivalPrimed && !pp.HasTenMarkBuff)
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

        Vector2 topScreen = p.Top + new Vector2(0f, -28f) - Main.screenPosition;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f);

        string label;
        Color col;
        float fill;
        if (pp.IsDualSicklesActive)
        {
            int sec = Math.Max(1, pp.DualSicklesTicksLeft / 60);
            label = $"✦ SOUL SICKLES ({sec}s) ✦";
            col = Color.Lerp(SoulViolet, SoulCyan, pulse);
            fill = pp.DualSicklesTicksLeft / (float)PhylacteryPlayer.DualSicklesMaxDurationTicks;
        }
        else if (pp.HasTenMarkBuff)
        {
            label = "✦ PHYLACTERY SURGE ✦";
            col = Color.Lerp(SoulCyan, Color.White, pulse * 0.5f);
            fill = pp.TenMarkBuffTicks / (float)PhylacteryPlayer.TenMarkBuffDurationTicks;
        }
        else
        {
            int sec = Math.Max(1, pp.RevivalPrimeTicks / 60);
            label = $"◈ PHYLACTERY ARMED ({sec}s)";
            col = Color.Lerp(SoulCyan, SoulViolet, pulse);
            fill = pp.RevivalPrimeTicks / (float)PhylacteryPlayer.RevivalPrimeWindowTicks;
        }

        Vector2 sz = font.MeasureString(label);
        Vector2 orig = sz * 0.5f;
        const float sc = 0.78f;

        sb.DrawString(font, label, topScreen + new Vector2(-1.5f, 0f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(1.5f, 0f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(0f, -1.5f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen + new Vector2(0f, 1.5f), Color.Black, 0f, orig, sc, SpriteEffects.None, 0f);
        sb.DrawString(font, label, topScreen, col, 0f, orig, sc, SpriteEffects.None, 0f);

        Texture2D rib = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, rib.Height * 0.5f);
        const float barW = 58f;
        Vector2 left = topScreen + new Vector2(-barW * 0.5f, 12f);
        sb.Draw(rib, left - new Vector2(1f, 0f), null, EffectDrawing.Surface(AbyssDark, 0.88f), 0f, ribOrig, new Vector2((barW + 2f) / rib.Width, 5.0f / rib.Height), SpriteEffects.None, 0f);
        sb.Draw(rib, left, null, EffectDrawing.Emission(col, 0.96f), 0f, ribOrig, new Vector2((barW * Math.Clamp(fill, 0f, 1f)) / rib.Width, 2.8f / rib.Height), SpriteEffects.None, 0f);

        sb.End();
    }
}

/// <summary>
/// Phylactery Greatscythe — Tier 5 #1 (Post-Mechs / Lich, OccultDamageClass, Tier 3 Corruption Apostate).
/// Огромная двуручная коса с живым физическим светильником-филактерией и механикой воскрешения в 2 Душевных Серпа!
/// </summary>
public sealed class PhylacteryGreatscythe : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacteryGreatscythe";
    public const string GlowAssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacteryGreatscythe_Glow";
    public const string LanternAssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacteryLantern";
    public const string LanternGlowAssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacteryLantern_Glow";
    public const string SickleAssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacterySoulSickle";
    public const string SickleGlowAssetPath = "helluvia01/Content/Assets/PhylacteryGreatscythe/PhylacterySoulSickle_Glow";

    // Точная откалиброванная геометрия всех 3 спрайтов
    public static readonly Vector2 ScytheGrip = new(79f, 162f);
    public const float ScytheShaftAngle = -0.9025f;
    public const float ScytheVisualScale = 0.72f;
    public static readonly Vector2 CollarRingOffsetFromGrip = new(80.5f, -94.7f);

    public static readonly Vector2 LanternTopPivot = new(63.5f, 9.0f);
    public const float LanternVisualScale = 0.44f;

    public static readonly Vector2 SickleGrip = new(71f, 168f);
    public const float SickleAxisAngle = -0.8761f;
    public const float SickleVisualScale = 0.34f;

    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<PhylacteryScytheComboHoldout>();

    // Tier 3 Corruption: Apostate!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name}'s soul was sealed inside the Phylactery Greatscythe.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 32, 12f, 44f, SoulCyan, SoulViolet, 0.90f, 10, 22, 1.52f);
        ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulFlameParticle, pos, 22, 4f, 16f, 0.90f, 1.70f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SoulCyan,
            SecondaryColor: SoulViolet,
            Intensity: 3.15f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.56f,
            CoreOpacity: 1.68f,
            PulseSpeed: 6.6f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(0.28f, 0.96f, 0.98f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 13, silver: 50),
        Damage = 132,
        Crit = 15,
        Knockback = 7.4f,
        UseTicks = 15,
        AutoReuse = true,

        Grip = ScytheGrip,
        TipAngle = ScytheShaftAngle,
        Length = 220f,
        Scale = ScytheVisualScale,
        HitBox = 44f,

        BladeLight = new Vector3(0.28f, 0.96f, 0.98f),
        SheenColor = SoulCyan,
        SwingSound = SoundID.Item71 with { Pitch = -0.18f, PitchVariance = 0.14f, Volume = 0.90f },

        IdleStance = null, // Рисуется через PhylacteryIdleDrawLayer вместе с физическим фонарём / 2 Серпами!
        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SoulCyan,
            DarkColor: new Color(12, 10, 28),
            HighlightColor: SoulWhite,
            AuraColor: SoulViolet,
            OutlineColor: new Color(6, 5, 16),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.74f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 515f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Mechanical Bosses • Occult • Tier 3 Corruption", SoulViolet),

                TooltipEntry.Ability("LMB — Soul-Mark Harvest", SoulCyan),
                TooltipEntry.Text("5-step scythe combo stacking [c/38EEE0:Soul Marks] up to [c/EBFFFC:10]."),

                TooltipEntry.Ability("RMB — Mark Execution Dash", SoulWhite),
                TooltipEntry.Text("Dashes through every marked enemy on screen ([c/B062FF:+25% dmg per Mark]). <6 Marks: invulnerable dash. At 10 Marks: [c/EBFFFC:+25% AS/MS (10s)]."),

                TooltipEntry.Ability("Passive — Phylactery Revival", SoulViolet),
                TooltipEntry.Text("Fatal damage within [c/EBFFFC:60s] of a 10-Mark RMB revives you at [c/38EEE0:30% HP] in Dual Soul-Sickle form (RMB throws 2 sickles; LMB rips with contact immunity)."),

                TooltipEntry.Quote(
                    "«Even if the reaper falls, the lantern breaks—and two chained sickles collect the debt.»"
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

    private static bool HasAnyMarkedEnemyOnScreen(Player player)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.TryGetGlobalNPC(out PhylacteryMarkGlobalNPC m) || m.Marks <= 0)
                continue;
            if (DaggerPlayer.IsWithinPlayerScreen(player, npc.Center, extraMarginPx: 64f))
                return true;
        }
        return false;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheHarvestHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySickleRipHoldout>()] > 0)
            return false;

        var pp = player.GetModPlayer<PhylacteryPlayer>();
        bool isRmb = player.altFunctionUse == 2;

        if (pp.IsDualSicklesActive)
        {
            if (isRmb)
                return pp.CanThrowSickleNow && pp.CountActiveThrownSickles() < 2;

            // Если воткнуты 2 серпа -> разрешаем мгновенный ЛКМ-рывок вырывания!
            if (pp.CountLodgedSickles(out _) >= 2)
                return true;

            if (pp.CountActiveThrownSickles() >= 2)
                return false;

            return player.ownedProjectileCounts[ModContent.ProjectileType<PhylacterySicklesKillAuraHoldout>()] == 0;
        }

        if (isRmb)
            return HasAnyMarkedEnemyOnScreen(player);

        return player.ownedProjectileCounts[ModContent.ProjectileType<PhylacteryScytheComboHoldout>()] == 0;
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

        var pp = player.GetModPlayer<PhylacteryPlayer>();
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        // =====================================================================
        // РЕЖИМ 2 ДУШЕВНЫХ СЕРПОВ (ПОСЛЕ ВОСКРЕШЕНИЯ!)
        // =====================================================================
        if (pp.IsDualSicklesActive)
        {
            if (player.altFunctionUse == 2)
            {
                int active = pp.CountActiveThrownSickles();
                if (active >= 2)
                    return false;

                pp.StartSickleThrowCadence(10);
                comboPlayer.ResetCombo();
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter + aim * 18f,
                    aim * 28f,
                    ModContent.ProjectileType<PhylacteryThrownSickle>(),
                    (int)MathF.Round(damage * 1.15f),
                    knockback * 0.9f,
                    player.whoAmI,
                    ai0: Type,
                    ai1: active
                );
                return false;
            }

            // ЛКМ при 2 воткнутых серпах -> молниеносный рывок без контактного урона + вырывание 2 серпов + сальто назад!
            if (pp.CountLodgedSickles(out int targetNpc) >= 2 && targetNpc >= 0)
            {
                comboPlayer.ResetCombo();
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<PhylacterySickleRipHoldout>(),
                    damage,
                    knockback * 1.5f,
                    player.whoAmI,
                    ai0: Type,
                    ai1: targetNpc
                );
                return false;
            }

            // ЛКМ 2 Серпов -> мощная, читаемая и эффектная 3D kill aura с большим радиусом!
            int auraDur = Math.Max(15, (int)MathF.Round(player.itemAnimationMax * 1.15f));
            int auraStep = comboPlayer.AdvanceCustomCombo(Type, comboCount: 3, durationTicks: auraDur, comboWindowTicks: 34);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<PhylacterySicklesKillAuraHoldout>(),
                damage,
                knockback * 0.85f,
                player.whoAmI,
                ai0: auraStep,
                ai1: Type,
                ai2: auraDur
            );
            return false;
        }

        // =====================================================================
        // РЕЖИМ ОГРОМНОЙ ДВУРУЧНОЙ КОСЫ
        // =====================================================================
        if (player.altFunctionUse == 2)
        {
            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<PhylacteryScytheHarvestHoldout>(),
                damage,
                knockback * 1.5f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        // 5-шаговое комбо:
        // 0: 2 быстрых диагональных (1-й крест)
        // 1: 2 быстрых диагональных (2-й крест -> итого 4 быстрых диагональных = двойной крест!)
        // 2: Горизонтальный 360° (повышенный радиус)
        // 3: Быстрый диагональный 360° (повышенный радиус)
        // 4: Быстрый вертикальный 360° (повышенный радиус)
        int nextIdx = comboPlayer.NextStroke % 5;
        int stepDur = nextIdx switch
        {
            0 or 1 => 18, // Сочные стремительные двойные диагональные кресты с после-шлейфом!
            2 => 16,      // Горизонтальный 360°
            3 => 14,      // Быстрый диагональный 360°
            _ => 14       // Быстрый вертикальный 360°
        };

        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: stepDur,
            comboWindowTicks: 42
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<PhylacteryScytheComboHoldout>(),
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
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.SoulofFright, 8)
            .AddIngredient(ItemID.SoulofNight, 10);

        int thorLich = MeleeCrossMod.ThoriumItem("CursedCloth", "SoulEssence");
        int calMat = MeleeCrossMod.CalamityItem("AshesofCalamity", "EssenceofEleum");
        int crossMat = thorLich > 0 ? thorLich : calMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.DarkShard, 2);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

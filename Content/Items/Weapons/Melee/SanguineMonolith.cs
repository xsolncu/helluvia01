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
/// Дебафф снижения брони на 15% на 12 секунд (от 60-80% конусообразного выпада Sanguine Monolith)!
/// </summary>
public sealed class SanguineArmorShredGlobalNPC : GlobalNPC
{
    private static readonly Color BloodCrimson = new(226, 26, 46);
    private static readonly Color WetSpec = new(255, 194, 204);

    public override bool InstancePerEntity => true;

    public int ShredTicksLeft { get; private set; }

    public void ApplyArmorShred(int durationTicks = 12 * 60)
    {
        ShredTicksLeft = Math.Max(ShredTicksLeft, durationTicks);
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (ShredTicksLeft > 0)
            modifiers.Defense *= 0.85f; // Снижение брони цели на 15%!
    }

    public override void PostAI(NPC npc)
    {
        if (ShredTicksLeft <= 0)
            return;

        ShredTicksLeft--;
        if (!Main.dedServ && ShredTicksLeft % 8 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.SanguineMonolithShardParticle,
                npc.Center + Main.rand.NextVector2Circular(npc.width * 0.45f, npc.height * 0.45f),
                new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(0.8f, 2.4f)),
                scaleMult: 0.72f,
                lifetimeOverride: 15
            );
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || ShredTicksLeft <= 0)
            return;

        string label = $"-15% DEF ({ShredTicksLeft / 60f:0.0}s)";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 pos = npc.Top - screenPos + new Vector2(0f, -20f);

        spriteBatch.DrawString(font, label, pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.62f, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos, Color.Lerp(BloodCrimson, WetSpec, 0.35f), 0f, orig, 0.62f, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Главный менеджер реворкнутого Sanguine Monolith:
/// - Запас крови 0%..100% (удар даёт 2..6.5% в зависимости от недостающего HP, убийство +5%);
/// - Баффы за каждые 20% крови (+10% урона, +5% скорости атаки, +10% бега, +2.5 HP/с, +2.5% DR);
/// - Динамический размер комбо 3 -> 4 -> 5 -> 6 -> 7 ударов каждые 20% крови;
/// - Кровавый щит ПКМ: блокирует снаряды, тратя 1% крови за каждый 1% HP потенциального урона;
/// - Смертельное спасение (>50% крови, КД 120с): 1с кокон из всей висящей крови -> взрыв + 1% HP за каждый 1% крови!
/// </summary>
public sealed class SanguineMonolithPlayer : ModPlayer
{
    public const int LethalReviveCooldownTicks = 120 * 60; // Ровно 120 секунд КД спасения!
    public const float LethalReviveThresholdPct = 50f;     // Работает при запасе крови > 50%!
    public const float BloodShieldCostPerHpPct = 1.5f;     // Щит тратит 1.5% крови за каждый 1% урона по HP!

    public float BloodPercent { get; private set; }
    public int LethalReviveCooldown { get; private set; }

    private int _bloodShieldActiveTicks;
    private int _shieldImpactPulseTicks;
    private int _shieldPostBlockImmuneTicks;
    private int _pendingPartialRefundHp;
    private int _cocoonImmuneTicks;
    private int _cocoonActiveTicks;
    private uint _lastHostileProjTick;

    // Живая поза двуручного меча для слоя Between(Torso, ArmOverItem)
    private int _activePoseTicks;
    public Vector2 SwordHandWorld { get; private set; }
    public float SwordRot { get; private set; }
    public bool SwordFlip { get; private set; }
    public float SwordScale { get; private set; } = 0.60f;
    public float SwordGlow { get; private set; } = 1.75f;

    /// <summary>Количество полных 20%-ступеней крови (0..5).</summary>
    public int BloodBuffTier => Math.Clamp((int)MathF.Floor(BloodPercent / 20f), 0, 5);

    /// <summary>Количество ударов в комбо: 3 (0-20%), 4 (20-40%), 5 (40-60%), 6 (60-80%), 7 (80-100%)!</summary>
    public int UnlockedComboSteps => 3 + Math.Clamp((int)MathF.Floor(BloodPercent / 20f), 0, 4);

    public bool IsBloodShieldActive => _bloodShieldActiveTicks > 0 && BloodPercent > 0.1f;
    public float ShieldImpactPulse01 => Math.Clamp(_shieldImpactPulseTicks / 14f, 0f, 1f);
    public bool IsInBloodCocoon => _cocoonActiveTicks > 0;
    public bool HasActivePose => _activePoseTicks > 0;

    public void KeepBloodShield(int ticks = 3) => _bloodShieldActiveTicks = Math.Max(_bloodShieldActiveTicks, ticks);
    public void KeepCocoonState(int ticks = 4)
    {
        _cocoonActiveTicks = Math.Max(_cocoonActiveTicks, ticks);
        _cocoonImmuneTicks = Math.Max(_cocoonImmuneTicks, ticks + 4);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks + 4));
    }

    public void GrantPostCocoonImmunity(int ticks = 45)
    {
        _cocoonImmuneTicks = Math.Max(_cocoonImmuneTicks, ticks);
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void DrainAllBlood() => BloodPercent = 0f;

    public void ReportActivePose(Vector2 handWorld, float drawRot, bool flipVertically, float scale = 0.60f, float glow = 1.90f)
    {
        _activePoseTicks = 2;
        SwordHandWorld = handWorld;
        SwordRot = drawRot;
        SwordFlip = flipVertically;
        SwordScale = scale;
        SwordGlow = glow;
    }

    /// <summary>
    /// Начисляет кровь за удар: ~2.0% при полном HP и ощутимо больше при низком HP (до ~6.5% при <10% HP)!
    /// </summary>
    public void RegisterBloodFromHit(NPC target, Vector2 hitWorld, float gainMultiplier = 1.0f)
    {
        if (IsInBloodCocoon)
            return;

        float hpFrac = Math.Clamp(Player.statLife / (float)Math.Max(1, Player.statLifeMax2), 0f, 1f);
        float missingFrac = 1f - hpFrac;
        // База 1.5% крови за удар (при 100% HP -> 1.5%; 50% HP -> 3.2%; <10% HP -> ~4.8%)!
        float gain = (1.5f + missingFrac * 3.45f) * gainMultiplier;
        BloodPercent = Math.Clamp(BloodPercent + gain, 0f, 100f);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            SanguineBloodOverheadSystem.EmitRisingBlood(hitWorld, gainMultiplier >= 0.9f ? 4 : 2, heavyClots: missingFrac > 0.45f);

        // Убийство врага дополнительно даёт +5% крови и густой фонтан сгустков вверх экрана!
        if (target.life <= 0)
        {
            BloodPercent = Math.Clamp(BloodPercent + 5.0f, 0f, 100f);
            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
                SanguineBloodOverheadSystem.EmitRisingBlood(target.Center, 10, heavyClots: true);
        }
    }

    private void SpawnBloodShieldImpactVfx(float spentPct, bool shattered)
    {
        _shieldImpactPulseTicks = 14;
        if (Main.dedServ)
            return;

        Vector2 fxPos = Player.MountedCenter + new Vector2(Player.direction * 30f, 0f);
        SoundEngine.PlaySound((shattered ? SoundID.Shatter : SoundID.NPCHit13) with { Pitch = shattered ? -0.25f : 0.15f, Volume = 0.92f }, fxPos);
        EffectDrawing.SpawnParallaxNeedleWave(fxPos, shattered ? 24 : 14, 9f, shattered ? 38f : 28f, new Color(214, 16, 26), new Color(255, 190, 198), 0.89f, 7, 15, 1.25f);
        ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, fxPos, shattered ? 18 : 10, 4f, 14f, 0.80f, 1.45f);
        ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithShardParticle, fxPos, shattered ? 14 : 7, 3.5f, 13f, 0.78f, 1.38f);

        if (Player.whoAmI == Main.myPlayer)
        {
            string txt = shattered ? "BLOOD SHIELD SHATTERED!" : $"BLOCKED (-{spentPct:0.0}% BLOOD)";
            CombatText.NewText(Player.Hitbox, shattered ? new Color(255, 72, 62) : new Color(255, 148, 162), txt, dramatic: shattered);
        }
    }

    private bool IsProjectileDamageSource(PlayerDeathReason source)
    {
        if (source.SourceProjectileType > 0)
            return true;
        if (source.SourceProjectileLocalIndex >= 0 && source.SourceProjectileLocalIndex < Main.maxProjectiles)
            return true;
        if (source.SourceNPCIndex >= 0 && source.SourceNPCIndex < Main.maxNPCs
            && ShadowStepPlayer.IsProjectileLikeNPC(Main.npc[source.SourceNPCIndex]))
            return true;
        if (source.TryGetCausingEntity(out Entity? causing))
        {
            if (causing is Projectile)
                return true;
            if (causing is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn))
                return true;
        }
        if (_lastHostileProjTick > 0u && Main.GameUpdateCount - _lastHostileProjTick <= 1u)
            return true;
        return false;
    }

    /// <summary>
    /// Прямая проверка вражеских снарядов (Projectile + Projectile-NPC) на столкновение с Кровавым Щитом
    /// (обеспечивает работу даже против кастомных снарядов Calamity/Infernum и в Godmode при тесте!).
    /// </summary>
    internal void PollDirectBloodShieldProjectiles()
    {
        if (!IsBloodShieldActive || _shieldPostBlockImmuneTicks > 0 || Player.whoAmI != Main.myPlayer)
            return;

        Rectangle shieldBox = Player.Hitbox;
        shieldBox.Inflate(18, 14);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (!proj.active || !proj.hostile || proj.damage <= 0)
                continue;
            if (!proj.Hitbox.Intersects(shieldBox) && !proj.Colliding(proj.Hitbox, shieldBox))
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            if (Player.creativeGodMode)
            {
                float simCost = Math.Clamp((proj.damage * 2f / Math.Max(1f, Player.statLifeMax2)) * 100f * BloodShieldCostPerHpPct, 1.5f, 100f);
                float spent = MathF.Min(BloodPercent, simCost);
                BloodPercent = MathF.Max(0f, BloodPercent - spent);
                _shieldPostBlockImmuneTicks = 14;
                SpawnBloodShieldImpactVfx(spent, shattered: BloodPercent <= 0.05f);
            }
            return;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!ShadowStepPlayer.IsProjectileLikeNPC(npc) || !npc.Hitbox.Intersects(shieldBox))
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            if (Player.creativeGodMode)
            {
                float simCost = Math.Clamp((npc.damage / (float)Math.Max(1, Player.statLifeMax2)) * 100f * BloodShieldCostPerHpPct, 1.5f, 100f);
                float spent = MathF.Min(BloodPercent, simCost);
                BloodPercent = MathF.Max(0f, BloodPercent - spent);
                _shieldPostBlockImmuneTicks = 14;
                SpawnBloodShieldImpactVfx(spent, shattered: BloodPercent <= 0.05f);
            }
            return;
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_cocoonImmuneTicks > 0)
            return false;

        if (IsBloodShieldActive && ShadowStepPlayer.IsProjectileLikeNPC(npc))
        {
            if (_shieldPostBlockImmuneTicks > 0)
                return false;
            _lastHostileProjTick = Main.GameUpdateCount;
        }
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_cocoonImmuneTicks > 0 || _shieldPostBlockImmuneTicks > 0)
            return false;

        if (IsBloodShieldActive && proj != null && proj.hostile)
            _lastHostileProjTick = Main.GameUpdateCount;

        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_cocoonImmuneTicks > 0)
            return true;

        // КРОВАВЫЙ ЩИТ ПКМ: тратит 1.5% крови за каждый 1% HP потенциального урона снаряда!
        if (IsBloodShieldActive && IsProjectileDamageSource(info.DamageSource))
        {
            float hpLossPct = (info.Damage / (float)Math.Max(1, Player.statLifeMax2)) * 100f;
            if (hpLossPct <= 0f)
                return true;

            float bloodCostPct = hpLossPct * BloodShieldCostPerHpPct;
            if (BloodPercent >= bloodCostPct)
            {
                BloodPercent = MathF.Max(0f, BloodPercent - bloodCostPct);
                _shieldPostBlockImmuneTicks = 14;
                Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, 14));
                SpawnBloodShieldImpactVfx(bloodCostPct, shattered: BloodPercent <= 0.05f);
                return true; // 100% урона снаряда поглощено за счёт крови!
            }
            else if (BloodPercent > 0.1f)
            {
                // Не хватило крови на весь удар: поглощаем пропорционально остатку (1.5% крови -> 1% HP) и разбиваем щит!
                float spent = BloodPercent;
                float absorbedHpPct = spent / BloodShieldCostPerHpPct;
                int absorbedHp = Math.Max(1, (int)MathF.Round((absorbedHpPct / 100f) * Player.statLifeMax2));
                BloodPercent = 0f;
                _bloodShieldActiveTicks = 0;
                _pendingPartialRefundHp = Math.Min(info.Damage - 1, absorbedHp);
                SpawnBloodShieldImpactVfx(spent, shattered: true);
            }
        }

        return base.FreeDodge(info);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (_pendingPartialRefundHp > 0)
        {
            int refund = _pendingPartialRefundHp;
            _pendingPartialRefundHp = 0;
            if (Player.statLife > 0)
                Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + refund);
        }
    }

    /// <summary>
    /// Смертельное спасение (КД 120с, запас крови > 50%):
    /// вся висящая сверху кровь окутывает игрока в кокон на 1 секунду (в полной неуязвимости),
    /// затем взрывается во все стороны, восстанавливая 1% Max HP за каждый 1% запаса крови!
    /// </summary>
    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
    {
        if (Player.HeldItem.type != ModContent.ItemType<SanguineMonolith>()
            || BloodPercent <= LethalReviveThresholdPct
            || LethalReviveCooldown > 0
            || IsInBloodCocoon)
            return true;

        playSound = false;
        genDust = false;

        float capturedBlood = BloodPercent;
        LethalReviveCooldown = LethalReviveCooldownTicks; // 120 секунд КД!
        Player.statLife = 1;
        KeepCocoonState(65);

        // Прерываем текущие атаки/щит
        int comboT = ModContent.ProjectileType<SanguineComboHoldout>();
        int shieldT = ModContent.ProjectileType<SanguineBloodShieldHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == comboT || p.type == shieldT))
                p.Kill();
        }

        if (Player.whoAmI == Main.myPlayer)
        {
            int dmg = Player.GetWeaponDamage(Player.HeldItem);
            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<SanguineBloodCocoonHoldout>(),
                dmg,
                10f,
                Player.whoAmI,
                ai0: capturedBlood
            );

            if (!Main.dedServ)
            {
                Vector2 pScr = Vector2.Transform(Player.MountedCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
                SanguineBloodOverheadSystem.TriggerOverheadPullToPlayer(pScr, streamCount: 54);
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.40f, Volume = 1.0f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(255, 86, 102), $"BLOOD COCOON ({capturedBlood:0}%)!", dramatic: true);
            }
        }

        return false;
    }

    public override void PostUpdateEquips()
    {
        if (Player.HeldItem.type != ModContent.ItemType<SanguineMonolith>())
            return;

        int tier = BloodBuffTier; // 0..5 ступеней (за каждые 20% крови!)
        if (tier <= 0)
            return;

        Player.GetDamage(DamageClass.Generic) += 0.10f * tier;       // +10% урона за шаг (до +50%)
        Player.GetAttackSpeed(DamageClass.Generic) += 0.05f * tier;  // +5% скорости атаки за шаг (до +25%)
        Player.moveSpeed += 0.10f * tier;                            // +10% скорости бега за шаг (до +50%)
        Player.endurance += 0.025f * tier;                           // +2.5% снижения урона за шаг (до +12.5%)
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.HeldItem.type != ModContent.ItemType<SanguineMonolith>())
            return;

        int tier = BloodBuffTier;
        if (tier > 0)
        {
            float mult = 1f + 0.10f * tier;
            Player.maxRunSpeed *= mult;
            Player.accRunSpeed *= mult;
        }
    }

    public override void UpdateLifeRegen()
    {
        if (Player.HeldItem.type != ModContent.ItemType<SanguineMonolith>())
            return;

        int tier = BloodBuffTier;
        if (tier > 0)
            Player.lifeRegen += tier * 5; // В Terraria 2 lifeRegen = 1 HP/с -> 5 = ровно +2.5 HP/сек за каждый шаг 20%!
    }

    public override void ResetEffects()
    {
        if (LethalReviveCooldown > 0) LethalReviveCooldown--;
        if (_bloodShieldActiveTicks > 0) _bloodShieldActiveTicks--;
        if (_shieldImpactPulseTicks > 0) _shieldImpactPulseTicks--;
        if (_shieldPostBlockImmuneTicks > 0) _shieldPostBlockImmuneTicks--;
        if (_cocoonImmuneTicks > 0) _cocoonImmuneTicks--;
        if (_cocoonActiveTicks > 0) _cocoonActiveTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<SanguineMonolith>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
            return;

        if (IsBloodShieldActive)
            PollDirectBloodShieldProjectiles();

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineDouble360Holdout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineCrissCrossHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineBloodConeHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineKillAura3DHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<SanguineBloodShieldHoldout>()] > 0
            || IsInBloodCocoon;

        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.02f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (-0.82f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.64f + breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        BloodPercent = 0f;
        _bloodShieldActiveTicks = 0;
        _shieldImpactPulseTicks = 0;
        _shieldPostBlockImmuneTicks = 0;
        _pendingPartialRefundHp = 0;
        _cocoonImmuneTicks = 0;
        _cocoonActiveTicks = 0;
        _activePoseTicks = 0;
        _lastHostileProjTick = 0;
    }

    public override void OnEnterWorld()
    {
        UpdateDead();
        LethalReviveCooldown = 0;
    }
}

/// <summary>
/// Рисует двуручный меч Sanguine Monolith строго в слое Between(Torso, ArmOverItem) (рука всегда поверх рукояти)!
/// </summary>
public sealed class SanguineMonolithDrawLayer : PlayerDrawLayer
{
    private static readonly Color BloodCrimson = new(226, 26, 46);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<SanguineMonolith>())
            return false;

        return !p.GetModPlayer<SanguineMonolithPlayer>().IsInBloodCocoon;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var sp = p.GetModPlayer<SanguineMonolithPlayer>();
        int itemType = ModContent.ItemType<SanguineMonolith>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SanguineMonolith.GlowAssetPath).Value;

        if (sp.HasActivePose)
        {
            Vector2 origA = new(66f, sp.SwordFlip ? (tex.Height - 189f) : 189f);
            SpriteEffects fxA = sp.SwordFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = sp.SwordHandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, drawInfo.colorArmorBody, sp.SwordRot, origA, sp.SwordScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, posA, null, EffectDrawing.Emission(BloodCrimson, sp.SwordGlow), sp.SwordRot, origA, sp.SwordScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.0f) * 0.02f;
        bool flip = p.direction < 0;
        float armRot = (-0.82f + breath) * p.direction;
        float bladeAng = (p.direction > 0 ? -2.28f : -0.86f) + breath * p.direction;
        const float tipAng = -0.7886f;
        Vector2 orig = new(66f, flip ? (tex.Height - 189f) : 189f);
        float rot = bladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) - Main.screenPosition;
        const float scale = 0.60f;
        float glowBoost = 1.50f + sp.BloodBuffTier * 0.25f;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(BloodCrimson, glowBoost), rot, orig, scale, fx, 0));
    }
}

/// <summary>
/// Полоса количества крови под игроком (0..100%, ступень баффа и КД спасения 120с)!
/// </summary>
public sealed class SanguineMonolithHudOverlay : ModSystem
{
    private static readonly Color ClotDark = new(22, 3, 7);
    private static readonly Color BloodCrimson = new(218, 20, 34);
    private static readonly Color WetSpec = new(255, 192, 202);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<SanguineMonolith>())
            return;

        var sp = p.GetModPlayer<SanguineMonolithPlayer>();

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

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float fill = Math.Clamp(sp.BloodPercent / 100f, 0f, 1f);

        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, 18f), fill,
            widthPx: 82f, darkColor: ClotDark, fillColor: BloodCrimson, coreColor: WetSpec
        );

        int tier = sp.BloodBuffTier;
        string reviveTag = sp.BloodPercent > 50f && sp.LethalReviveCooldown <= 0 ? " • REVIVE READY" : "";
        string label = $"BLOOD {sp.BloodPercent:0}% • T{tier}/5 ({sp.UnlockedComboSteps}-HIT){reviveTag}";
        Vector2 orig = font.MeasureString(label) * 0.5f;
        Vector2 txtPos = p.Bottom + new Vector2(0f, 32f) - Main.screenPosition;
        sb.DrawString(font, label, txtPos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.64f, SpriteEffects.None, 0f);
        sb.DrawString(font, label, txtPos, tier >= 4 ? WetSpec : BloodCrimson, 0f, orig, 0.64f, SpriteEffects.None, 0f);

        if (sp.LethalReviveCooldown > 0)
        {
            string cdTxt = $"BLOOD REVIVE CD {sp.LethalReviveCooldown / 60f:0}s";
            Vector2 cOrig = font.MeasureString(cdTxt) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, 46f) - Main.screenPosition;
            sb.DrawString(font, cdTxt, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdTxt, cPos, new Color(214, 140, 150), 0f, cOrig, 0.56f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Sanguine Monolith — Тир 6 #4 (Post-Golem, OccultDamageClass, Tier 4 Corruption Anathema).
/// Кровавый двуручный меч с экранным резервуаром крови, 5 ступенями баффов, 7-шаговым растущим комбо,
/// Кровавым Щитом ПКМ и смертельным Кровавым Коконом!
/// </summary>
public sealed class SanguineMonolith : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/SanguineMonolith/SanguineMonolith";
    public const string GlowAssetPath = "helluvia01/Content/Assets/SanguineMonolith/SanguineMonolith_Glow";

    private static readonly Color BloodCrimson = new(226, 22, 38);
    private static readonly Color DeepBurgundy = new(116, 12, 24);
    private static readonly Color WetSpec = new(255, 188, 198);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<SanguineComboHoldout>();

    // Tier 4 Corruption: Anathema (-100..-95)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was bled dry by Sanguine Monolith.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnParallaxNeedleWave(pos, 34, 12f, 48f, BloodCrimson, WetSpec, 0.89f, 10, 22, 1.55f);
        ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithShardParticle, pos, 22, 5f, 18f, 0.90f, 1.70f);
        ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, pos, 20, 4.5f, 16f, 0.85f, 1.60f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.48f, 0.88f, 0.15f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BloodCrimson,
            SecondaryColor: DeepBurgundy,
            Intensity: 2.75f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.46f,
            CoreOpacity: 1.50f,
            PulseSpeed: 5.2f,
            PulseAmplitude: 0.24f,
            WorldLight: new Vector3(1.05f, 0.14f, 0.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 19, silver: 20),
        Damage = 149,
        Crit = 18,
        Knockback = 8.5f,
        UseTicks = 17,
        AutoReuse = true,

        // Точная геометрия 256x256 SanguineMonolith (Вариант 2)
        Grip = new Vector2(66f, 189f),
        TipAngle = -0.7886f,
        Length = 258f,
        Scale = 0.60f,
        HitBox = 42f,

        BladeLight = new Vector3(1.05f, 0.14f, 0.22f),
        SheenColor = BloodCrimson,
        SwingSound = SoundID.Item71 with { Pitch = -0.28f, PitchVariance = 0.10f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BloodCrimson,
            DarkColor: new Color(18, 3, 7),
            HighlightColor: WetSpec,
            AuraColor: DeepBurgundy,
            OutlineColor: new Color(8, 2, 4),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.68f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 565f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Living Blood Greatsword — Occult • Tier 4 Corruption (Anathema)", DeepBurgundy),

                TooltipEntry.Ability("BLOOD RESERVOIR — Overhead Living Blood (Hits +1.5–5% by Missing HP • Kills +5%)", BloodCrimson),
                TooltipEntry.Text("Every [c/FFBCC6:20% Blood] grants [c/E21626:+10% Damage, +5% Atk Speed, +10% Move Speed, +2.5 HP/s Regen, +2.5% DR]\nand unlocks a new devastating finisher in your LMB combo!"),

                TooltipEntry.Ability("LMB — Escalating Blood Combo (3 -> 7 Steps)", WetSpec),
                TooltipEntry.Bullet("[c/FFBCC6:0–20% (Base 3):] Tight Vertical -> Horizontal -> Diagonal blood cuts."),
                TooltipEntry.Bullet("[c/FFBCC6:20–40% (+4th):] Double 360° + +20% Horizontal 360° inflicting [c/E21626:Primordial Flame]."),
                TooltipEntry.Bullet("[c/FFBCC6:40–60% (+5th):] Criss-Cross + [c/E21626:12 homing blood needles] (25% LMB dmg)."),
                TooltipEntry.Bullet("[c/FFBCC6:60–80% (+6th):] Full-screen wide [c/E21626:Blood Cone Lunge] (-15% DEF for 12s + 8 needles around target)."),
                TooltipEntry.Bullet("[c/FFBCC6:80–100% (+7th):] Full-screen [c/E21626:3D Kill Aura 360°] + 20 homing needles around player!"),

                TooltipEntry.Ability("RMB (Hold) — Blood Shield & Lethal Blood Cocoon (>50% Blood • 120s CD)", BloodCrimson),
                TooltipEntry.Text("Hold [c/FFBCC6:RMB] to raise a Blood Shield consuming [c/E21626:1.5% Blood per 1% HP] of blocked projectile damage.\nFatal damage at [c/FFBCC6:>50% Blood] wraps you in all overhead blood for 1s, then erupts restoring [c/E21626:1% Max HP per 1% Blood]!"),

                TooltipEntry.Quote(
                    "«Spill enough crimson to drown the sky, and death itself loses its grip.»"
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
        var sp = player.GetModPlayer<SanguineMonolithPlayer>();
        if (sp.IsInBloodCocoon)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<SanguineBloodShieldHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SanguineDouble360Holdout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SanguineCrissCrossHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SanguineBloodConeHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<SanguineKillAura3DHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return sp.BloodPercent > 0.1f;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<SanguineComboHoldout>()] > 0)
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
        var sp = player.GetModPlayer<SanguineMonolithPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (sp.BloodPercent <= 0.1f)
                return false;

            int comboType = ModContent.ProjectileType<SanguineComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == comboType)
                    p.Kill();
            }

            comboPlayer.ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<SanguineBloodShieldHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int duration = Math.Max(11, player.itemAnimationMax);
        int unlockedSteps = sp.UnlockedComboSteps; // 3..7 в зависимости от % крови!
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: unlockedSteps,
            durationTicks: duration,
            comboWindowTicks: 54
        );

        // Маршрутизируем каждый разблокированный финишер в его выделенный кинематографический снаряд!
        if (step == 3)
        {
            Projectile.NewProjectile(source, player.MountedCenter, aim, ModContent.ProjectileType<SanguineDouble360Holdout>(), damage, knockback * 1.15f, player.whoAmI, ai0: Type, ai1: duration);
            return false;
        }
        if (step == 4)
        {
            Projectile.NewProjectile(source, player.MountedCenter, aim, ModContent.ProjectileType<SanguineCrissCrossHoldout>(), damage, knockback * 1.15f, player.whoAmI, ai0: Type, ai1: duration);
            return false;
        }
        if (step == 5)
        {
            Projectile.NewProjectile(source, player.MountedCenter, aim, ModContent.ProjectileType<SanguineBloodConeHoldout>(), damage, knockback * 1.30f, player.whoAmI, ai0: Type, ai1: duration);
            return false;
        }
        if (step >= 6)
        {
            Projectile.NewProjectile(source, player.MountedCenter, aim, ModContent.ProjectileType<SanguineKillAura3DHoldout>(), damage, knockback * 1.45f, player.whoAmI, ai0: Type, ai1: duration);
            return false;
        }

        // Базовые 3 удара (0=Вертикальный, 1=Горизонтальный, 2=Диагональный) — компактные и чёткие!
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<SanguineComboHoldout>(),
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
            .AddIngredient(ItemID.BeetleHusk, 12)
            .AddIngredient(ItemID.LihzahrdBrick, 30)
            .AddIngredient(ItemID.SoulofNight, 14);

        int calMat = MeleeCrossMod.CalamityItem("CoreofChaos", "ScoriaBar");
        int thorMat = MeleeCrossMod.ThoriumItem("BloodCell", "CursedCloth");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.CrimsonKey, 1);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

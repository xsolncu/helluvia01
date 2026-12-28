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
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет парированием на отдельной кнопке (MeleeKeybinds.ParryKey, по умолчанию R),
/// накоплением и ручной активацией Awakening (1 стак = 5с, 3 стака = 15с по ПКМ),
/// специальным теневым дэшем Awakening (-60% КД = 12 тиков / 0.20с, с компактным Criss-Cross ударом!)
/// и парными позами кинжалов Shadow Step!
/// </summary>
public sealed class ShadowStepPlayer : ModPlayer
{
    public const int TicksPerAwakeningStack = 4 * 60;       // 1 стак = 4 секунды!
    public const int MaxAwakeningStacks = 3;                // 3 стака = 12 секунд!
    public const int MaxAwakeningTicks = MaxAwakeningStacks * TicksPerAwakeningStack;
    public const int RequiredAwakeningHits = 10;            // Минимум 10 ударов дополнительно к парированию!
    public const int HoldTicksToUnlockParry = 14 * 60;      // Парирование доступно после 14 секунд удержания кинжала!
    public const int ParryWindowTicks = 12;                 // 0.20 секунды окна парирования!
    public const int ParryFailCooldownTicks = 8 * 60;       // 8 сек КД при неудаче!
    public const int ParrySuccessCooldownTicks = 2 * 60;    // 2 сек КД при успехе!
    public const int AwakenedBlinkCooldownTicks = 2 * 60;   // 2 сек КД на теневой блинк ПКМ в Awakening!
    public const int ShadowDashCooldownTicks = 12;          // 0.20 сек КД (на 60% меньше стандартного 30-тикового дэша!)

    public int StoredAwakeningStacks { get; private set; }  // Накопленные в базе стаки парирования (0..3)
    public int StoredAwakeningHits { get; private set; }    // Нанесённые удары (нужно минимум 10 для активации Awakening!)
    public int HeldTicks { get; private set; }              // Время непрерывного удержания кинжала (до 14 сек)
    public int AwakeningTicksLeft { get; private set; }
    public int ParryWindowLeft { get; private set; }
    public int ParryCooldownTicks { get; private set; }
    public int AwakenedBlinkCooldown { get; private set; }
    public int ShadowDashCooldown { get; private set; }

    private bool _parrySucceededThisWindow;
    private int _parryPostImmuneTicks;
    private uint _lastHostileProjTick;
    private int _shadowFormTicks;
    private int _fullShadowFadeTicks;
    private int _fullImmuneTicks;
    private int _activePoseTicks;

    // Детектор двойного нажатия A/D + универсальной кнопки дэша (Calamity / Fargo / моды)
    private bool _prevControlLeft;
    private bool _prevControlRight;
    private int _leftTapTimer;
    private int _rightTapTimer;
    private bool _dashHotkeyQueued;

    public Vector2 FrontWorld { get; private set; }
    public float FrontRot { get; private set; }
    public bool FrontFlip { get; private set; }
    public Vector2 BackWorld { get; private set; }
    public float BackRot { get; private set; }
    public bool BackFlip { get; private set; }
    public float ActiveScale { get; private set; } = 0.248f;
    public float ActiveGlow { get; private set; } = 1.65f;

    public bool IsAwakened => AwakeningTicksLeft > 0;
    public bool IsParryUnlocked => HeldTicks >= HoldTicksToUnlockParry;
    public int ParryUnlockTicksRemaining => Math.Max(0, HoldTicksToUnlockParry - HeldTicks);
    public bool CanActivateAwakening => !IsAwakened && StoredAwakeningStacks > 0 && StoredAwakeningHits >= RequiredAwakeningHits;
    public int AwakeningStacks => AwakeningTicksLeft <= 0 ? 0 : Math.Clamp((int)MathF.Ceiling(AwakeningTicksLeft / (float)TicksPerAwakeningStack), 1, MaxAwakeningStacks);
    public float AwakeningRatio => Math.Clamp(AwakeningTicksLeft / (float)MaxAwakeningTicks, 0f, 1f);
    public bool IsShadowFormActive => _shadowFormTicks > 0;
    public bool IsPureInvisibleShadow => _fullShadowFadeTicks > 0;
    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsParrying => ParryWindowLeft > 0;

    /// <summary>
    /// Засчитывает удар кинжалом в счётчик 10 ударов, необходимых дополнительно к парированию для зарядки Awakening!
    /// </summary>
    public void RegisterHitForAwakening()
    {
        if (IsAwakened || StoredAwakeningHits >= RequiredAwakeningHits)
            return;

        StoredAwakeningHits++;
        if (StoredAwakeningHits == RequiredAwakeningHits && StoredAwakeningStacks > 0
            && !Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item178 with { Pitch = 0.25f, Volume = 0.72f }, Player.MountedCenter);
            CombatText.NewText(Player.Hitbox, Color.White, $"AWAKEN READY ({StoredAwakeningStacks * 4}s) [RMB]!", dramatic: true);
        }
    }

    public void BeginParryWindow()
    {
        ParryWindowLeft = ParryWindowTicks;
        _parrySucceededThisWindow = false;
    }

    public void StartAwakenedBlinkCooldown(int customTicks = AwakenedBlinkCooldownTicks)
    {
        AwakenedBlinkCooldown = Math.Max(AwakenedBlinkCooldown, customTicks);
    }

    public void KeepShadowDashForm(int shadowTicks = 6, int fullImmuneTicks = 6, bool pureShadowFade = false)
    {
        _shadowFormTicks = Math.Max(_shadowFormTicks, shadowTicks);
        _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
        if (pureShadowFade)
            _fullShadowFadeTicks = Math.Max(_fullShadowFadeTicks, shadowTicks);
    }

    public void ReportDualPose(
        Vector2 frontHandWorld, float frontRot, bool frontFlip,
        Vector2 backHandWorld, float backRot, bool backFlip,
        float scale = 0.248f, float glow = 1.65f)
    {
        _activePoseTicks = 2;
        FrontWorld = frontHandWorld;
        FrontRot = frontRot;
        FrontFlip = frontFlip;
        BackWorld = backHandWorld;
        BackRot = backRot;
        BackFlip = backFlip;
        ActiveScale = scale;
        ActiveGlow = glow;
    }

    /// <summary>
    /// Активирует форму Awakening по ПКМ в базовой стойке, если накоплен >=1 стак парирования И нанесено >=10 ударов (1=4с, 2=8с, 3=12с)!
    /// </summary>
    public bool TryActivateAwakeningFromStoredStacks()
    {
        if (!CanActivateAwakening)
            return false;

        int stacks = Math.Clamp(StoredAwakeningStacks, 1, MaxAwakeningStacks);
        StoredAwakeningStacks = 0;
        StoredAwakeningHits = 0;
        AwakeningTicksLeft = stacks * TicksPerAwakeningStack;
        // Краткая задержка 0.30с на ПКМ-блинк, чтобы активация формы случайно не спустила блинк в том же кадре
        AwakenedBlinkCooldown = 18;
        KeepShadowDashForm(shadowTicks: 16, fullImmuneTicks: 16, pureShadowFade: false);

        if (!Main.dedServ)
        {
            Vector2 pos = Player.MountedCenter;
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 0.96f }, pos);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.40f, Volume = 0.95f }, pos);
            EffectDrawing.SpawnShadowBlackNeedleWave(pos, 32, 12f, 48f, 1.48f);
            EffectDrawing.SpawnParallaxNeedleWave(pos, 14, 11f, 40f, new Color(156, 174, 198), Color.White, 0.89f, 9, 18, 1.35f);
            ParticleSystem.SpawnBurst(EffectDrawing.ShadowStepDarkFlakeParticle, pos, 22, 4.5f, 17f, 0.95f, 1.75f);
            for (int k = 0; k < 6; k++)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    pos + Main.rand.NextVector2Circular(22f, 22f),
                    Main.rand.NextVector2Circular(4.2f, 4.2f) + new Vector2(0f, -1.5f),
                    startDiam: 88f, endDiam: 205f,
                    flowDir: new Vector2(0f, -1f),
                    startOpacity: 0.96f, intensity: 1.0f, maxAge: 40
                );
            }

            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, Color.White, $"AWAKENING! {stacks * 4}s", dramatic: true);
        }

        return true;
    }

    /// <summary>
    /// Продлевает уже активный Awakening на +5 секунд (до 15с макс) — например при парировании в Awakening или Shadow Graze Blink!
    /// </summary>
    public void ExtendAwakeningDuration(Vector2 fxCenter, string popupText)
    {
        AwakeningTicksLeft = Math.Min(MaxAwakeningTicks, AwakeningTicksLeft + TicksPerAwakeningStack);
        SpawnParrySuccessVfx(fxCenter, popupText);
    }

    private void SpawnParrySuccessVfx(Vector2 fxCenter, string popupText)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item178 with { Pitch = 0.35f, Volume = 0.95f }, fxCenter);
        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.30f, Volume = 0.92f }, fxCenter);
        EffectDrawing.SpawnShadowBlackNeedleWave(fxCenter, 22, 10f, 42f, 1.36f);
        EffectDrawing.SpawnParallaxNeedleWave(fxCenter, 14, 10f, 38f, new Color(156, 174, 198), Color.White, 0.89f, 8, 16, 1.28f);
        ParticleSystem.SpawnBurst(EffectDrawing.ShadowStepDarkFlakeParticle, fxCenter, 16, 4f, 15f, 0.90f, 1.65f);
        for (int k = 0; k < 5; k++)
        {
            ShadowStepAfterglowSystem.EmitSmokePlume(
                fxCenter + Main.rand.NextVector2Circular(18f, 18f),
                Main.rand.NextVector2Circular(3.2f, 3.2f) + new Vector2(0f, -1.2f),
                startDiam: 72f, endDiam: 155f,
                flowDir: new Vector2(0f, -1f),
                startOpacity: 0.92f, intensity: 1.0f, maxAge: 34
            );
        }

        if (Player.whoAmI == Main.myPlayer)
            CombatText.NewText(Player.Hitbox, new Color(224, 236, 255), popupText, dramatic: true);
    }

    /// <summary>
    /// В Terraria часть вражеских снарядов (Water Sphere Тёмного мага, Chaos Ball гоблина,
    /// Burning Sphere беса, Vile Spit, Detonating Bubble, Ancient Light и часть снарядов модов)
    /// технически являются NPC (NPCID.Sets.ProjectileNPC / aiStyle == 9), а не Projectile!
    /// </summary>
    internal static bool IsProjectileLikeNPC(NPC? npc)
    {
        if (npc == null || !npc.active || npc.friendly || npc.damage <= 0)
            return false;

        if (NPCID.Sets.ProjectileNPC[npc.type])
            return true;

        if (npc.aiStyle == 9)
            return true;

        if (npc.type is NPCID.WaterSphere or NPCID.ChaosBall or NPCID.BurningSphere
            or NPCID.VileSpit or NPCID.DetonatingBubble or NPCID.AncientLight
            or NPCID.AncientDoom or NPCID.Spore)
            return true;

        if (!npc.boss && npc.lifeMax <= 5 && npc.noGravity && npc.noTileCollide)
            return true;

        return false;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0)
            return false;

        if (IsProjectileLikeNPC(npc))
        {
            if (_parryPostImmuneTicks > 0)
                return false;

            if (ParryWindowLeft > 0 && !_parrySucceededThisWindow)
            {
                _lastHostileProjTick = Main.GameUpdateCount;
                if (Player.creativeGodMode)
                    CompleteParrySuccess();
            }
        }

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    internal void CompleteParrySuccess()
    {
        if (_parrySucceededThisWindow)
            return;

        _parrySucceededThisWindow = true;
        ParryWindowLeft = 0;
        ParryCooldownTicks = ParrySuccessCooldownTicks; // 2 сек КД при успехе!
        _parryPostImmuneTicks = 18;

        if (IsAwakened)
        {
            int nextStacks = Math.Clamp((int)MathF.Ceiling(Math.Min(MaxAwakeningTicks, AwakeningTicksLeft + TicksPerAwakeningStack) / (float)TicksPerAwakeningStack), 1, MaxAwakeningStacks);
            ExtendAwakeningDuration(Player.MountedCenter, $"PARRY! +4s ({nextStacks}/{MaxAwakeningStacks})");
        }
        else
        {
            StoredAwakeningStacks = Math.Min(MaxAwakeningStacks, StoredAwakeningStacks + 1);
            string msg = StoredAwakeningHits >= RequiredAwakeningHits
                ? $"PARRY! {StoredAwakeningStacks}/3 ({StoredAwakeningStacks * 4}s) [RMB]"
                : $"PARRY! {StoredAwakeningStacks}/3 • HITS {StoredAwakeningHits}/{RequiredAwakeningHits}";
            SpawnParrySuccessVfx(Player.MountedCenter, msg);
        }
    }

    /// <summary>
    /// Прямая проверка пересечения вражеских прожектайлов и снарядов-NPC с хитбоксом парирования игрока.
    /// </summary>
    internal void PollDirectHostileProjectileParry()
    {
        if (ParryWindowLeft <= 0 || _parrySucceededThisWindow || Player.whoAmI != Main.myPlayer)
            return;

        Rectangle parryBox = Player.Hitbox;
        parryBox.Inflate(14, 14);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (!proj.active || !proj.hostile || proj.damage <= 0)
                continue;

            bool hits = proj.Hitbox.Intersects(parryBox) || proj.Colliding(proj.Hitbox, parryBox);
            if (!hits)
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            if (Player.creativeGodMode || Player.immune || Player.immuneTime > 0)
                CompleteParrySuccess();
            return;
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!IsProjectileLikeNPC(npc))
                continue;

            if (!npc.Hitbox.Intersects(parryBox))
                continue;

            _lastHostileProjTick = Main.GameUpdateCount;
            if (Player.creativeGodMode || Player.immune || Player.immuneTime > 0)
                CompleteParrySuccess();
            return;
        }
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0 || _parryPostImmuneTicks > 0)
            return false;

        if (proj != null && proj.hostile && ParryWindowLeft > 0 && !_parrySucceededThisWindow)
        {
            _lastHostileProjTick = Main.GameUpdateCount;
            if (Player.creativeGodMode)
                CompleteParrySuccess();
        }

        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;

        if (ParryWindowLeft > 0 && !_parrySucceededThisWindow && IsProjectileDamageSource(info.DamageSource))
            CompleteParrySuccess();

        return base.FreeDodge(info);
    }

    private bool IsProjectileDamageSource(PlayerDeathReason source)
    {
        if (source.SourceProjectileType > 0)
            return true;
        if (source.SourceProjectileLocalIndex >= 0 && source.SourceProjectileLocalIndex < Main.maxProjectiles)
            return true;
        if (source.SourceNPCIndex >= 0 && source.SourceNPCIndex < Main.maxNPCs
            && IsProjectileLikeNPC(Main.npc[source.SourceNPCIndex]))
            return true;
        if (source.TryGetCausingEntity(out Entity? causing))
        {
            if (causing is Projectile)
                return true;
            if (causing is NPC causingNpc && IsProjectileLikeNPC(causingNpc))
                return true;
        }
        if (_lastHostileProjTick > 0u && Main.GameUpdateCount - _lastHostileProjTick <= 1u)
            return true;
        return false;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (ParryWindowLeft <= 0 || _parrySucceededThisWindow)
            return;

        if (IsProjectileDamageSource(modifiers.DamageSource))
        {
            modifiers.FinalDamage *= 0.30f; // -70% урона от прожектайла!
            modifiers.DisableSound();
            CompleteParrySuccess();
        }
    }

    /// <summary>
    /// Запускает парирование с отдельной кнопки (MeleeKeybinds.ParryKey, по умолчанию R) —
    /// мгновенно срывает текущий ЛКМ-взмах и работает как в базе, так и в Awakening!
    /// </summary>
    private void TryTriggerDedicatedParry()
    {
        int itemType = ModContent.ItemType<ShadowStep>();
        if (Player.dead || Player.CCed || Player.HeldItem.type != itemType)
            return;

        if (!IsParryUnlocked || ParryCooldownTicks > 0 || ParryWindowLeft > 0)
            return;

        if (Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepParryHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepBlinkHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepAwakenedDashHoldout>()] > 0)
            return;

        // Прерываем активный ЛКМ-взмах, чтобы парирование срабатывало в тот же кадр!
        int comboType = ModContent.ProjectileType<ShadowStepComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboType)
                p.Kill();
        }

        Player.GetModPlayer<MeleeComboPlayer>().ResetCombo();
        BeginParryWindow();

        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        int dmg = Player.GetWeaponDamage(Player.HeldItem);
        float kb = Player.GetWeaponKnockback(Player.HeldItem);

        Projectile.NewProjectile(
            Player.GetSource_ItemUse(Player.HeldItem),
            Player.MountedCenter,
            aim,
            ModContent.ProjectileType<ShadowStepParryHoldout>(),
            dmg,
            kb,
            Player.whoAmI,
            ai0: itemType
        );
    }

    private void TryTriggerAwakenedShadowDash(Vector2 dashDir)
    {
        int itemType = ModContent.ItemType<ShadowStep>();
        if (!IsAwakened || Player.dead || Player.CCed || Player.HeldItem.type != itemType)
            return;

        if (ShadowDashCooldown > 0)
            return;

        if (Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepBlinkHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepAwakenedDashHoldout>()] > 0)
            return;

        // Прерываем текущий ЛКМ-взмах ради мгновенного резкого теневого дэша!
        int comboType = ModContent.ProjectileType<ShadowStepComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboType)
                p.Kill();
        }

        ShadowDashCooldown = ShadowDashCooldownTicks; // 12 тиков = 0.20с (-60% от стандартных 30 тиков!)
        Player.dashDelay = ShadowDashCooldownTicks;
        Player.dashTime = 0;

        int dmg = Player.GetWeaponDamage(Player.HeldItem);
        float kb = Player.GetWeaponKnockback(Player.HeldItem);

        Projectile.NewProjectile(
            Player.GetSource_ItemUse(Player.HeldItem),
            Player.MountedCenter,
            dashDir.SafeNormalize(Vector2.UnitX * Player.direction),
            ModContent.ProjectileType<ShadowStepAwakenedDashHoldout>(),
            dmg,
            kb,
            Player.whoAmI,
            ai0: itemType
        );
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        // 1. Отдельная кнопка парирования (MeleeKeybinds.ParryKey, по умолчанию R)!
        if (MeleeKeybinds.ParryKey is { JustPressed: true })
            TryTriggerDedicatedParry();

        // 2. Детектим нажатие любой модовой кнопки дэша (Calamity / Fargo / Universal Dash) в Awakening!
        if (IsAwakened && Player.HeldItem.type == ModContent.ItemType<ShadowStep>())
        {
            foreach (var kv in PlayerInput.Triggers.JustPressed.KeyStatus)
            {
                if (kv.Value && kv.Key.Contains("dash", StringComparison.OrdinalIgnoreCase))
                {
                    _dashHotkeyQueued = true;
                    break;
                }
            }
        }
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        int itemType = ModContent.ItemType<ShadowStep>();
        bool holdingAwakened = Player.active && !Player.dead && !Player.CCed && IsAwakened && Player.HeldItem.type == itemType;

        if (_leftTapTimer > 0) _leftTapTimer--;
        if (_rightTapTimer > 0) _rightTapTimer--;

        bool justLeft = Player.controlLeft && !_prevControlLeft;
        bool justRight = Player.controlRight && !_prevControlRight;
        _prevControlLeft = Player.controlLeft;
        _prevControlRight = Player.controlRight;

        if (!holdingAwakened)
        {
            _dashHotkeyQueued = false;
            return;
        }

        // Пока держим Shadow Step в Awakening — подавляем обычный ванильный/Calamity дэш (с 30-тиковым КД),
        // чтобы вместо него всегда срабатывал наш резкий теневой дэш с КД -60% (12 тиков)!
        if (Player.dashDelay <= 0)
            Player.dashDelay = 2;

        int doubleTapDir = 0;
        if (justLeft)
        {
            if (_leftTapTimer > 0)
            {
                doubleTapDir = -1;
                _leftTapTimer = 0;
            }
            else
            {
                _leftTapTimer = 15;
                _rightTapTimer = 0;
            }
        }
        else if (justRight)
        {
            if (_rightTapTimer > 0)
            {
                doubleTapDir = 1;
                _rightTapTimer = 0;
            }
            else
            {
                _rightTapTimer = 15;
                _leftTapTimer = 0;
            }
        }

        if (doubleTapDir != 0 || _dashHotkeyQueued)
        {
            bool hotkey = _dashHotkeyQueued;
            _dashHotkeyQueued = false;

            Vector2 dir;
            if (doubleTapDir != 0)
            {
                float dy = (Player.controlDown ? 0.35f : 0f) - (Player.controlUp ? 0.35f : 0f);
                dir = new Vector2(doubleTapDir, dy);
            }
            else if (hotkey)
            {
                float dx = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
                float dy = (Player.controlDown ? 0.45f : 0f) - (Player.controlUp ? 0.45f : 0f);
                if (dx == 0f && dy == 0f)
                {
                    Vector2 toCursor = Main.MouseWorld - Player.MountedCenter;
                    dir = new Vector2(toCursor.X >= 0f ? 1f : -1f, Math.Clamp(toCursor.Y / 260f, -0.45f, 0.45f));
                }
                else
                {
                    dir = new Vector2(dx, dy);
                }
            }
            else
            {
                dir = new Vector2(Player.direction, 0f);
            }

            TryTriggerAwakenedShadowDash(dir);
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsPureInvisibleShadow)
        {
            r *= 0.02f;
            g *= 0.02f;
            b *= 0.04f;
            a *= 0.55f;
        }
        else if (IsShadowFormActive)
        {
            r *= 0.03f;
            g *= 0.03f;
            b *= 0.05f;
        }
        else if (IsAwakened && Player.HeldItem.type == ModContent.ItemType<ShadowStep>())
        {
            r *= 0.74f;
            g *= 0.77f;
            b *= 0.84f;
        }
    }

    public override void ResetEffects()
    {
        if (_shadowFormTicks > 0) _shadowFormTicks--;
        if (_fullShadowFadeTicks > 0) _fullShadowFadeTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_parryPostImmuneTicks > 0) _parryPostImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;

        if (ParryCooldownTicks > 0) ParryCooldownTicks--;
        if (AwakenedBlinkCooldown > 0) AwakenedBlinkCooldown--;
        if (ShadowDashCooldown > 0) ShadowDashCooldown--;

        if (ParryWindowLeft > 0)
        {
            ParryWindowLeft--;
            if (ParryWindowLeft == 0 && !_parrySucceededThisWindow)
                ParryCooldownTicks = Math.Max(ParryCooldownTicks, ParryFailCooldownTicks);
        }

        if (AwakeningTicksLeft > 0)
            AwakeningTicksLeft--;
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<ShadowStep>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        bool inAttack = Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepParryHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepBlinkHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepAwakenedDashHoldout>()] > 0;

        // Считаем непрерывное удержание Shadow Step (14 секунд до разблокировки Parry!)
        if (holding)
        {
            if (HeldTicks < HoldTicksToUnlockParry)
            {
                HeldTicks++;
                if (HeldTicks == HoldTicksToUnlockParry && !Main.dedServ && Player.whoAmI == Main.myPlayer)
                {
                    SoundEngine.PlaySound(SoundID.Item178 with { Pitch = 0.45f, Volume = 0.65f }, Player.MountedCenter);
                    CombatText.NewText(Player.Hitbox, new Color(216, 232, 255), "PARRY READY [R]", dramatic: false);
                }
            }
        }
        else
        {
            HeldTicks = 0;
        }

        if (ParryWindowLeft > 0 && !_parrySucceededThisWindow)
            PollDirectHostileProjectileParry();

        if (holding && !inAttack)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.03f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.42f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.56f - breath) * Player.direction);
        }

        // В Awakening клинки постоянно источают ПЛОТНЫЕ клубы и локоны дыма (как на референсе 1)!
        if (holding && IsAwakened && !Main.dedServ)
        {
            if (Main.GameUpdateCount % 3 == 0)
            {
                Vector2 bladePosF = HasActivePose
                    ? FrontWorld + (FrontRot - 0.7441f).ToRotationVector2() * 30f
                    : Player.MountedCenter + new Vector2(Player.direction * 22f, 4f);
                Vector2 bladePosB = HasActivePose
                    ? BackWorld + (BackRot - 0.7441f).ToRotationVector2() * 30f
                    : Player.MountedCenter + new Vector2(-Player.direction * 18f, 6f);

                Vector2 chosen = Main.GameUpdateCount % 6 == 0 ? bladePosF : bladePosB;
                Vector2 smokeDrift = -Player.velocity * 0.16f + new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-2.2f, -0.8f));
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    chosen + Main.rand.NextVector2Circular(6f, 6f),
                    smokeDrift,
                    startDiam: 40f,
                    endDiam: 108f,
                    flowDir: smokeDrift.SafeNormalize(-Vector2.UnitY),
                    startOpacity: 0.86f,
                    intensity: 0.92f,
                    maxAge: 34
                );
            }

            if (Main.GameUpdateCount % 5 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.ShadowStepDarkFlakeParticle : EffectDrawing.ShadowStepVoidOrbParticle,
                    Player.MountedCenter + Main.rand.NextVector2Circular(22f, 22f),
                    new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.6f, -0.7f)),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                    lifetimeOverride: 22
                );
            }
        }
    }

    public override void UpdateDead()
    {
        StoredAwakeningStacks = 0;
        StoredAwakeningHits = 0;
        HeldTicks = 0;
        AwakeningTicksLeft = 0;
        ParryWindowLeft = 0;
        ParryCooldownTicks = 0;
        AwakenedBlinkCooldown = 0;
        ShadowDashCooldown = 0;
        _parrySucceededThisWindow = false;
        _shadowFormTicks = 0;
        _fullShadowFadeTicks = 0;
        _fullImmuneTicks = 0;
        _parryPostImmuneTicks = 0;
        _lastHostileProjTick = 0;
        _activePoseTicks = 0;
        _leftTapTimer = 0;
        _rightTapTimer = 0;
        _dashHotkeyQueued = false;
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Живая аура тьмы Дементора вокруг игрока во время Awakening и теневых рывков!
/// </summary>
public sealed class ShadowStepDementorAuraSystem : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        int itemType = ModContent.ItemType<ShadowStep>();
        bool any = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead) continue;
            var sp = p.GetModPlayer<ShadowStepPlayer>();
            if ((sp.IsAwakened && p.HeldItem.type == itemType) || sp.IsShadowFormActive)
            {
                any = true;
                break;
            }
        }
        if (!any)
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

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead) continue;
            var sp = p.GetModPlayer<ShadowStepPlayer>();
            if (!((sp.IsAwakened && p.HeldItem.type == itemType) || sp.IsShadowFormActive))
                continue;

            bool dashShadow = sp.IsShadowFormActive;
            Vector2 flow = p.velocity.LengthSquared() > 1f
                ? Vector2.Normalize(p.velocity)
                : new Vector2(0f, -1f);

            float diam = dashShadow ? 158f : 112f;
            float op = dashShadow ? 0.94f : 0.72f;
            EffectDrawing.DrawShadowStepDementorAura(
                sb,
                p.MountedCenter + new Vector2(0f, 4f),
                diameterPx: diam,
                rotation: 0f,
                opacity: op,
                disperse01: dashShadow ? 0.08f : 0.16f,
                flowDir: flow,
                intensity01: dashShadow ? 1.0f : 0.78f,
                seed: i * 11.7f + 3.1f
            );

            EffectDrawing.DrawShadowStepDementorAura(
                sb,
                p.MountedCenter - flow * (dashShadow ? 22f : 8f) + new Vector2(0f, -10f),
                diameterPx: diam * 0.88f,
                rotation: 0.8f,
                opacity: op * 0.76f,
                disperse01: 0.24f,
                flowDir: new Vector2(flow.X * 0.6f, -1f),
                intensity01: 0.88f,
                seed: i * 17.3f + 29.4f
            );
        }

        sb.End();
    }
}

/// <summary>
/// Задний (левый) парный кинжал Shadow Step — рисуется строго перед торсом!
/// </summary>
public sealed class ShadowStepBackHandLayer : PlayerDrawLayer
{
    private static readonly Color ColdSilver = new(206, 224, 248);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<ShadowStep>())
            return false;
        return !p.GetModPlayer<ShadowStepPlayer>().IsPureInvisibleShadow;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var sp = p.GetModPlayer<ShadowStepPlayer>();
        Texture2D tex = TextureAssets.Item[ModContent.ItemType<ShadowStep>()].Value;
        Texture2D glow = EffectDrawing.Texture(ShadowStep.GlowAssetPath).Value;

        if (sp.HasActivePose)
        {
            Vector2 origA = new(73f, sp.BackFlip ? (tex.Height - 187f) : 187f);
            SpriteEffects fxA = sp.BackFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = sp.BackWorld - Main.screenPosition;
            Color tintA = sp.IsShadowFormActive ? new Color(18, 22, 30) : Color.White * 0.94f;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, tintA, sp.BackRot, origA, sp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(ColdSilver, sp.ActiveGlow), sp.BackRot, origA, sp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.03f;
        bool flip = p.direction < 0;
        float backArmRot = (0.56f - breath) * p.direction;
        float backBladeAng = (p.direction > 0 ? MathHelper.Pi - 0.56f : 0.56f) - breath * p.direction;
        const float tipAng = -0.7441f;
        Vector2 orig = new(73f, flip ? (tex.Height - 187f) : 187f);
        float rot = backBladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody * 0.92f, rot, orig, 0.24f, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(ColdSilver, sp.IsAwakened ? 2.10f : 1.35f), rot, orig, 0.24f, fx, 0));
    }
}

/// <summary>
/// Передний (правый) парный кинжал Shadow Step — между Torso и ArmOverItem (рука всегда поверх рукояти)!
/// </summary>
public sealed class ShadowStepFrontHandLayer : PlayerDrawLayer
{
    private static readonly Color ColdSilver = new(216, 232, 255);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<ShadowStep>())
            return false;
        return !p.GetModPlayer<ShadowStepPlayer>().IsPureInvisibleShadow;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var sp = p.GetModPlayer<ShadowStepPlayer>();
        Texture2D tex = TextureAssets.Item[ModContent.ItemType<ShadowStep>()].Value;
        Texture2D glow = EffectDrawing.Texture(ShadowStep.GlowAssetPath).Value;

        if (sp.HasActivePose)
        {
            Vector2 origA = new(73f, sp.FrontFlip ? (tex.Height - 187f) : 187f);
            SpriteEffects fxA = sp.FrontFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posA = sp.FrontWorld - Main.screenPosition;
            Color tintA = sp.IsShadowFormActive ? new Color(18, 22, 30) : Color.White;
            drawInfo.DrawDataCache.Add(new DrawData(tex, posA, null, tintA, sp.FrontRot, origA, sp.ActiveScale, fxA, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glow, posA, null, EffectDrawing.Emission(ColdSilver, sp.ActiveGlow), sp.FrontRot, origA, sp.ActiveScale, fxA, 0));
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.03f;
        bool flip = p.direction < 0;
        float frontArmRot = (-0.42f + breath) * p.direction;
        float frontBladeAng = (p.direction > 0 ? 0.54f : MathHelper.Pi - 0.54f) + breath * p.direction;
        const float tipAng = -0.7441f;
        Vector2 orig = new(73f, flip ? (tex.Height - 187f) : 187f);
        float rot = frontBladeAng + (flip ? tipAng : -tipAng);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, rot, orig, 0.24f, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, pos, null, EffectDrawing.Emission(ColdSilver, sp.IsAwakened ? 2.15f : 1.40f), rot, orig, 0.24f, fx, 0));
    }
}

/// <summary>
/// Индикатор Shadow Step под локальным игроком:
/// - В Awakening: шкала времени Awakening (1–3 стака, до 15с) + при необходимости КД парирования;
/// - В базе: накопленные заряды парирования [RMB: AWAKEN] и/или КД парирования!
/// </summary>
public sealed class ShadowStepHudOverlay : ModSystem
{
    private static readonly Color VoidBlack = new(8, 10, 16);
    private static readonly Color AshSlate = new(142, 160, 186);
    private static readonly Color ColdWhite = new(235, 244, 255);

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<ShadowStep>())
            return;

        var sp = p.GetModPlayer<ShadowStepPlayer>();
        bool showUnlock = !sp.IsParryUnlocked;
        if (!sp.IsAwakened && sp.StoredAwakeningStacks <= 0 && sp.StoredAwakeningHits <= 0 && sp.ParryCooldownTicks <= 0 && !showUnlock)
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

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float nextLabelY = 32f;

        if (sp.IsAwakened)
        {
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, 18f), sp.AwakeningRatio,
                widthPx: 76f, darkColor: VoidBlack, fillColor: AshSlate, coreColor: ColdWhite
            );

            float sec = sp.AwakeningTicksLeft / 60f;
            string label = $"AWAKENING {sp.AwakeningStacks}/3 • {sec:0.0}s";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextLabelY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.68f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, ColdWhite, 0f, orig, 0.68f, SpriteEffects.None, 0f);
            nextLabelY += 16f;
        }
        else if (sp.StoredAwakeningStacks > 0 || sp.StoredAwakeningHits > 0)
        {
            float hitFrac = sp.StoredAwakeningHits / (float)ShadowStepPlayer.RequiredAwakeningHits;
            float stackFrac = sp.StoredAwakeningStacks / (float)ShadowStepPlayer.MaxAwakeningStacks;
            float fill = sp.CanActivateAwakening ? stackFrac : (0.5f * hitFrac + 0.5f * stackFrac);
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, 18f), fill,
                widthPx: 76f, darkColor: VoidBlack,
                fillColor: sp.CanActivateAwakening ? ColdWhite : AshSlate,
                coreColor: ColdWhite
            );

            string label = sp.CanActivateAwakening
                ? $"AWAKEN {sp.StoredAwakeningStacks}/3 ({sp.StoredAwakeningStacks * 4}s) • [RMB]"
                : $"PARRY {sp.StoredAwakeningStacks}/3 • HITS {sp.StoredAwakeningHits}/{ShadowStepPlayer.RequiredAwakeningHits}";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextLabelY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.4f, 1.4f), Color.Black, 0f, orig, 0.64f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, sp.CanActivateAwakening ? ColdWhite : AshSlate, 0f, orig, 0.64f, SpriteEffects.None, 0f);
            nextLabelY += 16f;
        }

        if (!sp.IsParryUnlocked)
        {
            if (!sp.IsAwakened && sp.StoredAwakeningStacks <= 0 && sp.StoredAwakeningHits <= 0)
            {
                float holdFrac = sp.HeldTicks / (float)ShadowStepPlayer.HoldTicksToUnlockParry;
                EffectDrawing.DrawMeleeChargeBar(
                    sb, p.Bottom + new Vector2(0f, 18f), holdFrac,
                    widthPx: 66f, darkColor: VoidBlack, fillColor: new Color(76, 88, 110), coreColor: AshSlate
                );
            }

            float remSec = sp.ParryUnlockTicksRemaining / 60f;
            string label = $"PARRY LOCK {remSec:0.0}s";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextLabelY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.58f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, new Color(156, 170, 192), 0f, orig, 0.58f, SpriteEffects.None, 0f);
            nextLabelY += 15f;
        }

        if (sp.ParryCooldownTicks > 0)
        {
            if (!sp.IsAwakened && sp.StoredAwakeningStacks <= 0 && sp.StoredAwakeningHits <= 0 && sp.IsParryUnlocked)
            {
                float cdFrac = 1f - Math.Clamp(sp.ParryCooldownTicks / (float)ShadowStepPlayer.ParryFailCooldownTicks, 0f, 1f);
                EffectDrawing.DrawMeleeChargeBar(
                    sb, p.Bottom + new Vector2(0f, 18f), cdFrac,
                    widthPx: 58f, darkColor: VoidBlack, fillColor: new Color(84, 96, 118), coreColor: AshSlate
                );
            }

            float sec = sp.ParryCooldownTicks / 60f;
            string label = $"PARRY CD {sec:0.0}s";
            Vector2 orig = font.MeasureString(label) * 0.5f;
            Vector2 txtPos = p.Bottom + new Vector2(0f, nextLabelY) - Main.screenPosition;
            sb.DrawString(font, label, txtPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, orig, 0.60f, SpriteEffects.None, 0f);
            sb.DrawString(font, label, txtPos, AshSlate, 0f, orig, 0.60f, SpriteEffects.None, 0f);
        }

        sb.End();
    }
}

/// <summary>
/// Shadow Step — Tier 6 #1 (Post-Golem, OccultDamageClass, Tier 4 Corruption Anathema, парные кинжалы тьмы).
/// </summary>
public sealed class ShadowStep : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/ShadowStep/ShadowStep";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ShadowStep/ShadowStep_Glow";

    private static readonly Color ColdSilver = new(216, 232, 255);
    private static readonly Color SlateAsh = new(136, 152, 176);
    private static readonly Color VoidShadow = new(12, 14, 22);

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<OccultDamageClass>();
    protected override int SwingType => ModContent.ProjectileType<ShadowStepComboHoldout>();

    // Tier 4 Corruption: Anathema (-100..-95)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was unmade by the creeping darkness of Shadow Step.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        for (int i = 0; i < 6; i++)
        {
            ShadowStepAfterglowSystem.EmitSmokePlume(
                pos + Main.rand.NextVector2Circular(24f, 24f),
                Main.rand.NextVector2Circular(4f, 4f),
                startDiam: 95f, endDiam: 210f, flowDir: new Vector2(0f, -1f),
                startOpacity: 0.96f, intensity: 1.0f, maxAge: 42
            );
        }
        EffectDrawing.SpawnShadowBlackNeedleWave(pos, 26, 11f, 44f, 1.48f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.48f, 0.88f, 0.15f, Item, 1.0f);
    }

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ColdSilver,
            SecondaryColor: SlateAsh,
            Intensity: 2.40f,
            Spread: 0.36f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.55f,
            CoreOpacity: 1.40f,
            PulseSpeed: 5.2f,
            PulseAmplitude: 0.20f,
            WorldLight: new Vector3(0.45f, 0.52f, 0.68f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 17, silver: 50),
        Damage = 158,
        Crit = 20,
        Knockback = 5.2f,
        UseTicks = 13,
        AutoReuse = true,

        // Точная геометрия 256x256 ShadowStep (-20% масштаб модели, хитбоксы сохранены!)
        Grip = new Vector2(73f, 187f),
        TipAngle = -0.7441f,
        Length = 247f,
        Scale = 0.248f,
        HitBox = 30f,

        BladeLight = new Vector3(0.45f, 0.52f, 0.68f),
        SheenColor = ColdSilver,
        SwingSound = SoundID.Item71 with { Pitch = 0.22f, PitchVariance = 0.14f, Volume = 0.84f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ColdSilver,
            DarkColor: VoidShadow,
            HighlightColor: Color.White,
            AuraColor: SlateAsh,
            OutlineColor: new Color(4, 5, 10),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.68f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 540f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Dual Phantom Daggers — Occult • Tier 4 Corruption (Anathema)", SlateAsh),

                TooltipEntry.Ability("LMB — 4x 2.5D Horizontal Slashes + 360° Finisher", ColdSilver),
                TooltipEntry.Text("Steps forward through 4 rapid 2.5D horizontal ink-smoke cuts, ending in a forward-converging 360° twin whirlwind."),

                TooltipEntry.Ability("Parry Key [R] (Unlocks after 14s held) — Shadow Parry (0.20s Window -> +4s)", SlateAsh),
                TooltipEntry.Text("Unlocks after holding Shadow Step for [c/FFFFFF:14s]. Reduces projectile damage by [c/FFFFFF:70%] and banks [c/D8E8FF:+1 stack (4s, max 12s)].\nAwakening also requires [c/FFFFFF:10 landed hits] before RMB activation. CD: [c/FFFFFF:2s success] / [c/8898B0:8s fail]."),

                TooltipEntry.Ability("RMB — Activate Awakening (Base) / Shadow Blink + Clones (Awakened • 2s CD)", Color.White),
                TooltipEntry.Text("Press [c/FFFFFF:RMB] with stored stacks to enter [c/D8E8FF:Awakening] on demand. While Awakened, RMB executes a slicing\nshadow blink into a vertical double cleave spawning [c/FFFFFF:Shadow Clones] that lunge [c/D8E8FF:0.4s] later."),

                TooltipEntry.Ability("AWAKENING — 100px LMB Shadow Dash & Special Criss-Cross Dash (-60% CD)", ColdSilver),
                TooltipEntry.Bullet("[c/D8E8FF:Awakened LMB:] Every slash dashes [c/FFFFFF:100px] in invulnerable black shadow form, spawns [c/FFFFFF:2 Shadow Clones] on hit, and leaves huge smoke trails."),
                TooltipEntry.Bullet("[c/D8E8FF:Awakened Dash (Double-Tap / Dash Key):] Sharp short shadow dash executing a compact [c/FFFFFF:Criss-Cross X-slash]\nwith [c/D8E8FF:60% shorter cooldown (0.20s)]!"),

                TooltipEntry.Quote(
                    "«Omnes homines mortales sunt.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepParryHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepBlinkHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepAwakenedDashHoldout>()] > 0)
            return false;

        var sp = player.GetModPlayer<ShadowStepPlayer>();

        if (player.altFunctionUse == 2)
        {
            if (sp.IsAwakened)
                return sp.AwakenedBlinkCooldown <= 0;

            // В базовой форме ПКМ активирует Awakening, если накоплен >=1 стак парирования И нанесено >=10 ударов!
            return sp.CanActivateAwakening;
        }

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepComboHoldout>()] > 0)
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
        var sp = player.GetModPlayer<ShadowStepPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            comboPlayer.ResetCombo();

            // 1. В Awakening ПКМ -> Мощный теневой блинк + двойная вертикаль + теневые клоны!
            if (sp.IsAwakened)
            {
                sp.StartAwakenedBlinkCooldown();
                Projectile.NewProjectile(
                    source,
                    player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<ShadowStepBlinkHoldout>(),
                    damage,
                    knockback * 1.4f,
                    player.whoAmI,
                    ai0: Type
                );
                return false;
            }

            // 2. В базовой форме ПКМ -> Активация формы Awakening за накопленные стаки парирования (1=5с, 3=15с)!
            sp.TryActivateAwakeningFromStoredStacks();
            return false;
        }

        int duration = Math.Max(9, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: duration,
            comboWindowTicks: 42
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ShadowStepComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: step == 4 ? duration + 3 : duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.BeetleHusk, 10)
            .AddIngredient(ItemID.Ectoplasm, 12)
            .AddIngredient(ItemID.DarkShard, 2);

        int calMat = MeleeCrossMod.CalamityItem("ScoriaBar", "CoreofChaos");
        int thorMat = MeleeCrossMod.ThoriumItem("CursedCloth", "SoulEssence");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.SoulofNight, 12);

        r.AddTile(TileID.MythrilAnvil).Register();
    }
}

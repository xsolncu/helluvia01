#nullable enable
using System;
using helluvia01.Content.Buffs;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.CombatDummy;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs;

/// <summary>
/// Защищает Helluvia Dummy от агра городских NPC (Guide, Dryad, модовые Town NPC).
/// </summary>
public sealed class HelluviaDummyTownAggroSystem : ModSystem
{
    public override void Load()
    {
        On_NPC.CanBeChasedBy += FilterTownNpcTarget;
        On_NPC.AI += GuardTownNpcAiFromDummies;
    }

    public override void Unload()
    {
        On_NPC.CanBeChasedBy -= FilterTownNpcTarget;
        On_NPC.AI -= GuardTownNpcAiFromDummies;
    }

    private static bool FilterTownNpcTarget(On_NPC.orig_CanBeChasedBy orig, NPC self, object attacker, bool ignoreDontTakeDamage)
    {
        if (self.type == ModContent.NPCType<HelluviaDummyNPC>() && attacker is NPC)
            return false;

        return orig(self, attacker, ignoreDontTakeDamage);
    }

    private static void GuardTownNpcAiFromDummies(On_NPC.orig_AI orig, NPC self)
    {
        if (!self.townNPC && !self.friendly)
        {
            orig(self);
            return;
        }

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
        {
            orig(self);
            return;
        }

        Span<int> masked = stackalloc int[16];
        int count = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType && !n.immortal)
            {
                n.immortal = true;
                if (count < masked.Length)
                    masked[count++] = i;
            }
        }

        if (count == 0)
        {
            orig(self);
            return;
        }

        try
        {
            orig(self);
        }
        finally
        {
            for (int k = 0; k < count; k++)
            {
                int idx = masked[k];
                if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && Main.npc[idx].type == dummyType)
                    Main.npc[idx].immortal = false;
            }
        }
    }
}

/// <summary>
/// Helluvia Dummy — обсидианово-рунический боевой манекен телеметрии:
/// - Полный иммунитет к отбрасыванию и игнор со стороны городских NPC;
/// - Shift + ПКМ переводит манекен в выключенный режим (Dormant / Invulnerable) и обратно;
/// - Поддерживает тренировочную стрельбу прожектайлами по игроку с настраиваемым уроном и телеграфом;
/// - Поддерживает DEF / DR% + SIM (+PEN, +CR%, +CD%, NO/ALL CRIT).
/// </summary>
public sealed class HelluviaDummyNPC : ModNPC
{
    public const string SpritePath = "helluvia01/Content/Assets/NPCs/HelluviaDummyNPC";
    public const string GlowSpritePath = SpritePath + "_Glow";
    public const float InteractRangePx = 500f;
    public const float AttackRangePx = 950f;
    private const int AttackTelegraphTicks = 14;

    private static Asset<Texture2D>? _glowTex;

    private float _hitRecoilAngle;
    private float _hitRecoilVel;
    private float _hitFlash01;
    private int _rmbCooldown;
    private int _lastLifeAfterHeal;
    private int _accountedHitDamageThisTick;
    private bool _lifeTrackerInit;
    private int _lastVanillaDebuffId;
    private int _lastVanillaDebuffDecayTicks;

    private int _attackTimer;
    private float _attackCharge01;

    public bool IsDormant => NPC.ai[0] > 0.5f;
    public int CurrentEffectiveDefense { get; private set; }
    public float CurrentEffectiveDrFraction { get; private set; }

    public override string Texture => SpritePath;

    public static void ClearAllDebuffsOnAllDummies()
    {
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType && n.ModNPC is HelluviaDummyNPC hd)
                hd.ClearAllDebuffs();
        }
    }

    public static int SetAllDummiesDormant(bool dormant, bool withFeedback = true)
    {
        if (!dormant && HelluviaDummySettings.IsAnyBossAlive())
        {
            if (withFeedback && !Main.dedServ && Main.LocalPlayer is { active: true } lp)
                CombatText.NewText(lp.Hitbox, new Color(255, 92, 112), "Unavailable during boss fight", dramatic: false);
            return 0;
        }

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return 0;

        int changed = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType && n.ModNPC is HelluviaDummyNPC hd && hd.IsDormant != dormant)
            {
                hd.SetDormant(dormant, withFeedback);
                changed++;
            }
        }
        return changed;
    }

    public static bool AreAllDummiesDormant()
    {
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return false;

        int total = 0;
        int dormant = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != dummyType)
                continue;
            total++;
            if (n.ModNPC is HelluviaDummyNPC { IsDormant: true })
                dormant++;
        }
        return total > 0 && dormant == total;
    }

    public static bool FireImmediateTestShotFromAllActive(Player target)
    {
        if (target == null || !target.active || target.dead)
            return false;

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return false;

        bool firedAny = false;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType && n.ModNPC is HelluviaDummyNPC hd && !hd.IsDormant)
            {
                hd.FireBoltAt(target);
                hd._attackTimer = 0;
                hd._attackCharge01 = 0f;
                firedAny = true;
            }
        }
        return firedAny;
    }

    public void SetDormant(bool dormant, bool withFeedback = true)
    {
        NPC.ai[0] = dormant ? 1f : 0f;
        _attackTimer = 0;
        _attackCharge01 = 0f;

        if (dormant)
        {
            ClearAllDebuffs();
            NPC.dontTakeDamage = true;
            NPC.chaseable = false;
        }
        else
        {
            NPC.dontTakeDamage = false;
            NPC.chaseable = true;
            _hitFlash01 = 0.85f;
        }

        NPC.netUpdate = true;

        if (withFeedback && !Main.dedServ)
        {
            if (dormant)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.55f, Volume = 0.62f }, NPC.Center);
                CombatText.NewText(NPC.Hitbox, new Color(165, 168, 196), "Dormant", dramatic: false);
            }
            else
            {
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.12f, Volume = 0.65f }, NPC.Center);
                CombatText.NewText(NPC.Hitbox, new Color(255, 118, 132), "Awakened", dramatic: false);
                EffectDrawing.SpawnAccessoryProcBurst(
                    NPC.Center,
                    EffectDrawing.AccessoryPalette.HelluviaCrimson,
                    totalNeedles: 10,
                    minSpeed: 6f,
                    maxSpeed: 18f,
                    lengthScale: 0.85f);
            }
        }
    }

    public void ClearAllDebuffs()
    {
        for (int b = NPC.maxBuffs - 1; b >= 0; b--)
        {
            if (NPC.buffType[b] > 0)
                NPC.DelBuff(b);
        }

        if (NPC.TryGetGlobalNPC(out ToxynGlobalNPC tox))
            tox.ConsumeAllStacks();
        if (NPC.TryGetGlobalNPC(out PrimordialFlameGlobalNPC pf))
            pf.ConsumeAllStacks();

        NPC.lifeRegen = 0;
        NPC.lifeRegenCount = 0;
        NPC.poisoned = false;
        NPC.venom = false;
        NPC.onFire = false;
        NPC.onFire2 = false;
        NPC.onFire3 = false;
        NPC.onFrostBurn = false;
        NPC.onFrostBurn2 = false;
        NPC.shadowFlame = false;
        NPC.oiled = false;
        NPC.ichor = false;
        NPC.betsysCurse = false;
        NPC.daybreak = false;
        NPC.soulDrain = false;

        _lastVanillaDebuffId = 0;
        _lastVanillaDebuffDecayTicks = 0;
        _accountedHitDamageThisTick = 0;
        NPC.life = NPC.lifeMax;
        _lastLifeAfterHeal = NPC.life;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.CantTakeLunchMoney[Type] = true;
        NPCID.Sets.TeleportationImmune[Type] = true;
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 58;
        NPC.lifeMax = 10_000_000;
        NPC.life = NPC.lifeMax;
        NPC.defense = HelluviaDummySettings.Defense;
        NPC.defDefense = HelluviaDummySettings.Defense;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = false;
        NPC.noTileCollide = false;
        NPC.friendly = false;
        NPC.dontTakeDamageFromHostiles = true;
        NPC.dontCountMe = true;
        NPC.chaseable = true;
        // Блокируем ванильный и модовый лайфстил от манекена (Vampire Knives, Spectre и т.д.)
        NPC.canGhostHeal = false;
        NPC.value = 0f;
        NPC.HitSound = SoundID.NPCHit4 with { Pitch = -0.35f, Volume = 0.65f };
    }

    public override bool CheckActive() => false;
    public override bool? CanBeHitByItem(Player player, Item item) => !IsDormant;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override bool? CanBeHitByProjectile(Projectile projectile) =>
        !IsDormant && projectile.friendly && !projectile.hostile && !projectile.npcProj && !projectile.trap ? null : false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void AI()
    {
        NPC.velocity.X = 0f;
        if (NPC.velocity.Y < 0f)
            NPC.velocity.Y = 0f;

        NPC.defDefense = HelluviaDummySettings.Defense;
        NPC.defense = HelluviaDummySettings.Defense;

        bool bossAlive = HelluviaDummySettings.IsAnyBossAlive();
        // Во время любого босс-файта манекен автоматически выключается и недоступен
        if (bossAlive && !IsDormant)
        {
            SetDormant(true, withFeedback: false);
            if (!Main.dedServ)
                CombatText.NewText(NPC.Hitbox, new Color(255, 118, 128), "Boss Fight: Offline", dramatic: false);
        }

        bool dormant = IsDormant || bossAlive;
        NPC.dontTakeDamage = dormant;
        NPC.chaseable = !dormant;

        if (dormant)
        {
            _attackTimer = 0;
            _attackCharge01 = 0f;
            _accountedHitDamageThisTick = 0;
            NPC.life = NPC.lifeMax;
            _lastLifeAfterHeal = NPC.life;
            _lifeTrackerInit = true;
            CurrentEffectiveDefense = HelluviaDummySettings.Defense;
            CurrentEffectiveDrFraction = HelluviaDummySettings.DamageReductionFraction;
        }
        else
        {
            int flatShred = 0;
            float pctShred = 0f;
            if (NPC.TryGetGlobalNPC(out ToxynGlobalNPC tox) && tox.Stacks > 0)
                flatShred += ToxynSystem.EvaluateDefenseShred(tox.Stacks, tox.BonusDefenseShred);
            if (NPC.TryGetGlobalNPC(out PrimordialFlameGlobalNPC pf) && pf.Stacks > 0)
            {
                pctShred = Math.Clamp(pf.TotalPercentShred, 0f, 0.85f);
                flatShred += pf.BonusDefenseShred;
            }

            int defAfterPct = (int)MathF.Round(HelluviaDummySettings.Defense * MathF.Max(0.15f, 1f - pctShred));
            CurrentEffectiveDefense = Math.Max(0, defAfterPct - flatShred);
            CurrentEffectiveDrFraction = Math.Clamp(HelluviaDummySettings.DamageReductionFraction * (1f - pctShred), 0f, 0.90f);

            int activeVanillaBuff = FindPrimaryVanillaDebuffId();
            if (activeVanillaBuff > 0)
            {
                _lastVanillaDebuffId = activeVanillaBuff;
                _lastVanillaDebuffDecayTicks = 90;
            }
            else if (_lastVanillaDebuffDecayTicks > 0)
            {
                _lastVanillaDebuffDecayTicks--;
                if (_lastVanillaDebuffDecayTicks == 0)
                    _lastVanillaDebuffId = 0;
            }

            if (_lifeTrackerInit && NPC.life < _lastLifeAfterHeal)
            {
                int totalLost = _lastLifeAfterHeal - NPC.life;
                int unaccounted = totalLost - _accountedHitDamageThisTick;
                if (unaccounted > 0)
                    ReportLifeRegenDotDamage(unaccounted);
            }

            _accountedHitDamageThisTick = 0;
            NPC.life = NPC.lifeMax;
            _lastLifeAfterHeal = NPC.life;
            _lifeTrackerInit = true;

            UpdateDummyAttackAi();
        }

        float springForce = -_hitRecoilAngle * 0.24f;
        _hitRecoilVel = (_hitRecoilVel + springForce) * 0.78f;
        _hitRecoilAngle = Math.Clamp(_hitRecoilAngle + _hitRecoilVel, -0.34f, 0.34f);
        if (_hitFlash01 > 0f)
            _hitFlash01 = MathF.Max(0f, _hitFlash01 - 0.08f);

        if (_rmbCooldown > 0)
            _rmbCooldown--;

        if (!Main.dedServ && _rmbCooldown <= 0 && Main.LocalPlayer is { active: true, dead: false } lp)
        {
            bool hovering = NPC.Hitbox.Contains(Main.MouseWorld.ToPoint());
            bool inRange = Vector2.DistanceSquared(lp.Center, NPC.Center) <= InteractRangePx * InteractRangePx;
            if (hovering && inRange && !lp.mouseInterface && Main.mouseRight && Main.mouseRightRelease)
            {
                if (bossAlive)
                {
                    _rmbCooldown = 20;
                    CombatText.NewText(NPC.Hitbox, new Color(255, 92, 112), "Unavailable during boss fight", dramatic: false);
                    return;
                }

                KeyboardState ks = Keyboard.GetState();
                bool shift = ks.IsKeyDown(Keys.LeftShift) || ks.IsKeyDown(Keys.RightShift);
                if (shift)
                {
                    _rmbCooldown = 14;
                    SetDormant(!IsDormant, withFeedback: true);
                    return;
                }

                if (!HelluviaDummyUISystem.IsPanelOpen)
                {
                    _rmbCooldown = 14;
                    HelluviaDummyUISystem.OpenPanelFromDummy();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.12f, Volume = 0.75f }, NPC.Center);
                }
            }
        }

        if (!Main.dedServ && !dormant)
        {
            float lightBoost = 0.65f + 0.55f * MathF.Max(_hitFlash01, _attackCharge01);
            Lighting.AddLight(NPC.Center, new Vector3(0.55f, 0.10f, 0.18f) * lightBoost);
        }
    }

    private void UpdateDummyAttackAi()
    {
        if (!HelluviaDummySettings.AttackEnabled || HelluviaDummySettings.IsAnyBossAlive())
        {
            _attackTimer = 0;
            _attackCharge01 = MathF.Max(0f, _attackCharge01 - 0.12f);
            return;
        }

        Player? target = FindNearestTargetPlayer(AttackRangePx);
        if (target == null)
        {
            _attackTimer = 0;
            _attackCharge01 = MathF.Max(0f, _attackCharge01 - 0.12f);
            return;
        }

        int interval = Math.Max(HelluviaDummySettings.MinAttackIntervalTicks, HelluviaDummySettings.AttackIntervalTicks);
        _attackTimer++;

        int telegraphWindow = Math.Min(AttackTelegraphTicks, Math.Max(4, interval / 2));
        int ticksLeft = interval - _attackTimer;
        if (ticksLeft <= telegraphWindow && ticksLeft > 0)
            _attackCharge01 = Math.Clamp(1f - ticksLeft / (float)telegraphWindow, 0f, 1f);
        else
            _attackCharge01 = MathF.Max(0f, _attackCharge01 - 0.15f);

        if (_attackTimer >= interval)
        {
            _attackTimer = 0;
            _attackCharge01 = 0f;
            FireBoltAt(target);
        }
    }

    private Player? FindNearestTargetPlayer(float maxRangePx)
    {
        Player? best = null;
        float bestSq = maxRangePx * maxRangePx;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.ghost)
                continue;
            float dSq = Vector2.DistanceSquared(NPC.Center, p.MountedCenter);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = p;
            }
        }
        return best;
    }

    public void FireBoltAt(Player target)
    {
        Vector2 origin = NPC.Center + new Vector2(0f, -2f);
        Vector2 dir = (target.MountedCenter - origin).SafeNormalize(new Vector2(target.Center.X >= origin.X ? 1f : -1f, 0f));
        float speed = Math.Clamp(HelluviaDummySettings.AttackProjectileSpeed, HelluviaDummySettings.MinAttackSpeed, HelluviaDummySettings.MaxAttackSpeed);

        // Компенсируем ванильный множитель урона враждебных снарядов (Classic x2 / Expert x4 / Master x6),
        // чтобы накрученные в UI "100 DMG" соответствовали ~100 базового входящего урона до брони/DR игрока.
        float diffMult = Main.masterMode ? 6f : (Main.expertMode ? 4f : 2f);
        int rawProjDamage = Math.Max(1, (int)MathF.Round(HelluviaDummySettings.AttackDamage / diffMult));

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                origin + dir * 14f,
                dir * speed,
                ModContent.ProjectileType<HelluviaDummyBolt>(),
                rawProjDamage,
                1.5f,
                Main.myPlayer,
                ai0: HelluviaDummySettings.AttackDamage);
        }

        _hitFlash01 = MathF.Max(_hitFlash01, 0.85f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.62f }, origin);
            EffectDrawing.SpawnParallaxNeedleWave(
                origin + dir * 12f,
                count: 6,
                minSpeed: 5f,
                maxSpeed: 15f,
                glowColor: new Color(238, 24, 56),
                coreColor: new Color(255, 232, 198),
                drag: 0.89f,
                minLife: 6,
                maxLife: 12,
                lengthScale: 0.80f,
                coneAngle: dir.ToRotation(),
                coneSpread: 0.65f);
        }
    }

    private int FindPrimaryVanillaDebuffId()
    {
        int toxType = ModContent.BuffType<ToxynDebuff>();
        int pfType = ModContent.BuffType<PrimordialFlameDebuff>();
        for (int b = 0; b < NPC.maxBuffs; b++)
        {
            int bt = NPC.buffType[b];
            if (bt > 0 && NPC.buffTime[b] > 0 && Main.debuff[bt] && bt != toxType && bt != pfType)
                return bt;
        }
        return 0;
    }

    private static float GetKnownDotWeight(int buffId) => buffId switch
    {
        BuffID.Poisoned => 2f,
        BuffID.OnFire => 4f,
        BuffID.Frostburn => 8f,
        BuffID.OnFire3 => 15f,
        BuffID.ShadowFlame => 15f,
        BuffID.CursedInferno => 24f,
        BuffID.Frostburn2 => 25f,
        BuffID.Venom => 30f,
        BuffID.Daybreak => 100f,
        _ => 6f
    };

    private static Color GetBuffColor(int buffId) => buffId switch
    {
        BuffID.Venom or BuffID.Poisoned => new Color(132, 232, 86),
        BuffID.CursedInferno => new Color(158, 255, 64),
        BuffID.Frostburn or BuffID.Frostburn2 => new Color(86, 206, 255),
        BuffID.ShadowFlame => new Color(188, 76, 255),
        _ => new Color(255, 138, 56)
    };

    private static bool IsNonDotUtilityDebuff(int buffId) =>
        buffId is BuffID.Ichor or BuffID.BetsysCurse or BuffID.Oiled or BuffID.Confused or BuffID.Slow or BuffID.Midas;

    private void ReportLifeRegenDotDamage(int lostHp)
    {
        if (lostHp <= 0)
            return;

        int toxType = ModContent.BuffType<ToxynDebuff>();
        int pfType = ModContent.BuffType<PrimordialFlameDebuff>();

        Span<int> activeBuffs = stackalloc int[12];
        Span<float> weights = stackalloc float[12];
        int count = 0;
        float totalWeight = 0f;

        int brimStacks = BrimstoneResonanceGlobalNPC.GetStacks(NPC);
        float brimWeight = brimStacks > 0 ? brimStacks * 180f : 0f;
        totalWeight += brimWeight;

        for (int b = 0; b < NPC.maxBuffs && count < activeBuffs.Length; b++)
        {
            int bt = NPC.buffType[b];
            if (bt <= 0 || NPC.buffTime[b] <= 0 || !Main.debuff[bt] || bt == toxType || bt == pfType)
                continue;
            if (IsNonDotUtilityDebuff(bt))
                continue;

            float w = GetKnownDotWeight(bt);
            activeBuffs[count] = bt;
            weights[count] = w;
            totalWeight += w;
            count++;
        }

        if (count == 0 && brimWeight <= 0f)
        {
            int fallbackBuff = _lastVanillaDebuffId > 0 ? _lastVanillaDebuffId : BuffID.OnFire;
            string bName = _lastVanillaDebuffId > 0 ? Lang.GetBuffName(fallbackBuff) : "Debuff DoT";
            if (string.IsNullOrWhiteSpace(bName))
                bName = "Debuff DoT";
            CombatTelemetryBus.RecordDamage(
                CombatTelemetryBus.MakeVanillaDebuffKey(fallbackBuff, bName, GetBuffColor(fallbackBuff)),
                lostHp,
                lostHp,
                isCrit: false);
            return;
        }

        if (brimWeight > 0f)
        {
            double share = lostHp * (brimWeight / totalWeight);
            CombatTelemetryBus.RecordDamage(CombatTelemetryBus.MakeBrimstoneResonanceKey(), share, share, isCrit: false);
        }

        for (int i = 0; i < count; i++)
        {
            int bt = activeBuffs[i];
            double share = lostHp * (weights[i] / totalWeight);
            string bName = Lang.GetBuffName(bt);
            if (string.IsNullOrWhiteSpace(bName))
                bName = "Debuff DoT";
            CombatTelemetryBus.RecordDamage(
                CombatTelemetryBus.MakeVanillaDebuffKey(bt, bName, GetBuffColor(bt)),
                share,
                share,
                isCrit: false);
        }
    }

    private static void ApplySimCritModifiers(float baseCritPercent, ref NPC.HitModifiers modifiers)
    {
        if (HelluviaDummySettings.CritForceMode == DummyCritForceMode.NeverCrit)
        {
            modifiers.DisableCrit();
            return;
        }

        if (HelluviaDummySettings.CritForceMode == DummyCritForceMode.AlwaysCrit)
        {
            modifiers.SetCrit();
            return;
        }

        int bonusPct = HelluviaDummySettings.BonusCritChancePercent;
        if (bonusPct == 0)
            return;

        float p = Math.Clamp(baseCritPercent / 100f, 0f, 1f);
        float delta = bonusPct / 100f;
        float target = Math.Clamp(p + delta, 0f, 1f);

        if (target >= 0.9999f)
        {
            modifiers.SetCrit();
            return;
        }
        if (target <= 0.0001f)
        {
            modifiers.DisableCrit();
            return;
        }

        if (delta > 0f && p < 0.9999f)
        {
            float q = (target - p) / (1f - p);
            if (Main.rand.NextFloat() < q)
                modifiers.SetCrit();
        }
        else if (delta < 0f && p > 0.0001f)
        {
            float q = (p - target) / p;
            if (Main.rand.NextFloat() < q)
                modifiers.DisableCrit();
        }
    }

    /// <summary>
    /// Применяет симуляцию +DMG% (0..90%) СТРОГО по HelluviaDummyNPC, не вешая бафф на самого игрока.
    /// Эквивалентно аддитивному аксессуару на +X% урона: (M + X) / M.
    /// </summary>
    private static void ApplySimDamageBonus(Player? attacker, DamageClass dmgClass, ref NPC.HitModifiers modifiers)
    {
        int bonusPct = HelluviaDummySettings.BonusDamagePercent;
        if (bonusPct <= 0 || HelluviaDummySettings.IsAnyBossAlive())
            return;

        float curMult = attacker != null && attacker.active
            ? CombatTelemetryBus.EvaluatePlayerDamageMult(attacker, dmgClass)
            : 1f;
        float addFrac = bonusPct / 100f;
        modifiers.SourceDamage *= (curMult + addFrac) / MathF.Max(0.25f, curMult);
    }

    public override void ModifyHitByItem(Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        ApplySimDamageBonus(player, item.DamageType, ref modifiers);
        float baseCrit = player.GetWeaponCrit(item);
        ApplySimCritModifiers(baseCrit, ref modifiers);
    }

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        Player? owner = projectile.owner >= 0 && projectile.owner < Main.maxPlayers ? Main.player[projectile.owner] : null;
        ApplySimDamageBonus(owner, projectile.DamageType ?? DamageClass.Generic, ref modifiers);
        float baseCrit = projectile.CritChance;
        ApplySimCritModifiers(baseCrit, ref modifiers);
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.DisableKnockback();

        if (HelluviaDummySettings.BonusArmorPen > 0)
            modifiers.ArmorPenetration += HelluviaDummySettings.BonusArmorPen;

        if (HelluviaDummySettings.BonusCritDamagePercent != 0)
            modifiers.CritDamage += HelluviaDummySettings.BonusCritDamagePercent / 100f;

        float dr = CurrentEffectiveDrFraction;
        if (dr > 0.001f)
            modifiers.FinalDamage *= (1f - dr);
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        if (player != null && player.active && player.TryGetModPlayer(out HelluviaDummySimPlayer sim))
            sim.NotifyHitDummy();
        OnAnyHitVisual(hit.HitDirection, hit.Crit);
        CombatTelemetryBus.RecordDirectDummyHit(NPC, player, item, null, hit, damageDone);
        _accountedHitDamageThisTick += Math.Max(0, damageDone);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        Player? owner = projectile.owner >= 0 && projectile.owner < Main.maxPlayers ? Main.player[projectile.owner] : null;
        if (owner != null && owner.active && owner.TryGetModPlayer(out HelluviaDummySimPlayer sim))
            sim.NotifyHitDummy();
        OnAnyHitVisual(hit.HitDirection, hit.Crit);
        CombatTelemetryBus.RecordDirectDummyHit(NPC, owner, null, projectile, hit, damageDone);
        _accountedHitDamageThisTick += Math.Max(0, damageDone);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (hit.Damage > 0 && CombatTelemetryBus.HasActiveScope)
        {
            OnAnyHitVisual(hit.HitDirection, hit.Crit);
            CombatTelemetryBus.RecordScopedDummyHit(hit, hit.Damage);
            _accountedHitDamageThisTick += hit.Damage;
        }
    }

    private void OnAnyHitVisual(int hitDirection, bool crit)
    {
        float dir = hitDirection != 0 ? hitDirection : (Main.rand.NextBool() ? 1f : -1f);
        _hitRecoilVel += dir * (crit ? 0.14f : 0.075f);
        _hitFlash01 = MathF.Max(_hitFlash01, crit ? 1.0f : 0.55f);

        if (!Main.dedServ && crit)
        {
            EffectDrawing.SpawnAccessoryProcBurst(
                NPC.Center,
                EffectDrawing.AccessoryPalette.HelluviaCrimson,
                totalNeedles: 8,
                minSpeed: 5f,
                maxSpeed: 16f,
                lengthScale: 0.78f);
        }
    }

    public void DespawnWithVfx()
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.30f, Volume = 0.72f }, NPC.Center);
            EffectDrawing.SpawnAccessoryProcBurst(
                NPC.Center,
                EffectDrawing.AccessoryPalette.HelluviaCrimson,
                totalNeedles: 16,
                minSpeed: 7f,
                maxSpeed: 22f,
                lengthScale: 1.05f);
        }

        NPC.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D baseTex = TextureAssets.Npc[Type].Value;
        _glowTex ??= ModContent.HasAsset(GlowSpritePath)
            ? ModContent.Request<Texture2D>(GlowSpritePath, AssetRequestMode.ImmediateLoad)
            : null;

        bool dormant = IsDormant;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.80f + 0.20f * MathF.Sin(time * 3.6f);

        Vector2 baseWorld = new(NPC.Center.X, NPC.Bottom.Y - 2f);
        EffectDrawing.DrawAccessoryFloorSigil(
            spriteBatch,
            baseWorld,
            diameterPx: dormant ? 54f : (66f + 10f * _hitFlash01),
            foreshortenY: 0.30f,
            rotation: dormant ? 0f : (time * 0.65f),
            style: MagicSealStyle.CelestialOccult,
            palette: EffectDrawing.AccessoryPalette.HelluviaCrimson,
            opacity: dormant ? 0.16f : (0.58f + 0.32f * _hitFlash01));

        Vector2 pivot = new(baseTex.Width * 0.5f, baseTex.Height - 3f);
        Vector2 drawPos = new Vector2(NPC.Center.X, NPC.Bottom.Y) - screenPos;
        Color bodyTint = dormant
            ? Color.Lerp(drawColor, new Color(42, 40, 56), 0.55f) * 0.82f
            : Color.Lerp(drawColor, new Color(255, 196, 204), _hitFlash01 * 0.40f);

        spriteBatch.Draw(
            baseTex,
            drawPos,
            null,
            bodyTint,
            _hitRecoilAngle,
            pivot,
            1f,
            SpriteEffects.None,
            0f);

        if (!dormant && _glowTex is { IsLoaded: true, Value.IsDisposed: false } glow)
        {
            float chargeBoost = MathF.Max(_hitFlash01, _attackCharge01);
            Color glowTint = Color.Lerp(Color.White, new Color(255, 224, 168), chargeBoost * 0.65f) * (pulse + 0.35f * chargeBoost);
            spriteBatch.Draw(
                glow.Value,
                drawPos,
                null,
                glowTint,
                _hitRecoilAngle,
                pivot,
                1f,
                SpriteEffects.None,
                0f);
        }

        // Телеграф зарядки перед выстрелом (для удобного тайминга парирования/грейза)
        if (!dormant && _attackCharge01 > 0.04f)
        {
            Vector2 coreScreen = (NPC.Center + new Vector2(0f, -2f)) - screenPos;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Texture2D star = EffectDrawing.PointedStarRay;
            float ringDiam = MathHelper.Lerp(54f, 14f, _attackCharge01);
            spriteBatch.Draw(
                ring, coreScreen, null,
                EffectDrawing.Emission(new Color(248, 42, 72), 0.72f * _attackCharge01),
                time * 4f, ring.Size() * 0.5f, ringDiam / ring.Width, SpriteEffects.None, 0f);
            float starLen = 14f + 26f * _attackCharge01;
            spriteBatch.Draw(
                star, coreScreen, null,
                EffectDrawing.Emission(new Color(255, 234, 186), 0.90f * _attackCharge01),
                0f, star.Size() * 0.5f, new Vector2(starLen / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
            spriteBatch.Draw(
                star, coreScreen, null,
                EffectDrawing.Emission(new Color(255, 234, 186), 0.90f * _attackCharge01),
                MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(starLen / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
        }

        if (NPC.Hitbox.Contains(Main.MouseWorld.ToPoint()) && FontAssets.MouseText.IsLoaded)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 topScreen = NPC.Top - screenPos + new Vector2(0f, -14f);
            float yOff = 0f;

            if (dormant)
            {
                bool bossLocked = HelluviaDummySettings.IsAnyBossAlive();
                string d2 = bossLocked ? "Locked until boss fight ends" : "Shift+RMB: Wake Up · RMB Item: Dismiss";
                string d1 = bossLocked ? "OFFLINE (Boss Fight)" : "DORMANT (Invulnerable)";
                Vector2 s2 = font.MeasureString(d2) * 0.64f;
                Vector2 s1 = font.MeasureString(d1) * 0.72f;
                Utils.DrawBorderStringFourWay(spriteBatch, font, d2, topScreen.X - s2.X * 0.5f, topScreen.Y, new Color(186, 178, 204), Color.Black, Vector2.Zero, 0.64f);
                Utils.DrawBorderStringFourWay(spriteBatch, font, d1, topScreen.X - s1.X * 0.5f, topScreen.Y - 16f, new Color(156, 168, 212), Color.Black, Vector2.Zero, 0.72f);
            }
            else
            {
                string line1 = $"DEF {CurrentEffectiveDefense}/{HelluviaDummySettings.Defense} · DR {CurrentEffectiveDrFraction * 100f:0}%/{HelluviaDummySettings.DamageReductionPercent}%";
                string simLine = HelluviaDummySettings.FormatSimSummaryShort();
                string atkLine = HelluviaDummySettings.AttackEnabled
                    ? $"ATK: {HelluviaDummySettings.AttackDamage} DMG / {HelluviaDummySettings.AttackIntervalTicks / 60f:0.00}s"
                    : string.Empty;
                string line2 = HelluviaDummyUISystem.IsPanelOpen
                    ? "Shift+RMB: Dormant · RMB Item: Dismiss"
                    : "RMB: Telemetry · Shift+RMB: Dormant";

                Vector2 s2 = font.MeasureString(line2) * 0.64f;
                Utils.DrawBorderStringFourWay(spriteBatch, font, line2, topScreen.X - s2.X * 0.5f, topScreen.Y + yOff, new Color(205, 192, 212), Color.Black, Vector2.Zero, 0.64f);
                yOff -= 16f;

                if (!string.IsNullOrEmpty(atkLine))
                {
                    Vector2 sAtk = font.MeasureString(atkLine) * 0.66f;
                    Utils.DrawBorderStringFourWay(spriteBatch, font, atkLine, topScreen.X - sAtk.X * 0.5f, topScreen.Y + yOff, new Color(255, 86, 108), Color.Black, Vector2.Zero, 0.66f);
                    yOff -= 16f;
                }

                if (!string.IsNullOrEmpty(simLine))
                {
                    string simFull = "SIM: " + simLine;
                    Vector2 sSim = font.MeasureString(simFull) * 0.66f;
                    Utils.DrawBorderStringFourWay(spriteBatch, font, simFull, topScreen.X - sSim.X * 0.5f, topScreen.Y + yOff, new Color(255, 168, 68), Color.Black, Vector2.Zero, 0.66f);
                    yOff -= 16f;
                }

                Vector2 s1 = font.MeasureString(line1) * 0.72f;
                Utils.DrawBorderStringFourWay(spriteBatch, font, line1, topScreen.X - s1.X * 0.5f, topScreen.Y + yOff, new Color(255, 220, 148), Color.Black, Vector2.Zero, 0.72f);
            }
        }

        return false;
    }
}

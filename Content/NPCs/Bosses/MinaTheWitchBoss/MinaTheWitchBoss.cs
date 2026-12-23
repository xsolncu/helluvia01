#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

[AutoloadBossHead]
public sealed partial class MinaTheWitchBoss : ModNPC
{
    public override string Texture => "helluvia01/Content/Assets/NPCs/Bosses/MinaTheWitchBoss";
    public override string BossHeadTexture => "helluvia01/Content/Assets/NPCs/Bosses/MinaTheWitchBoss_Head_Boss";

    public enum BossPhaseState : byte
    {
        IntroRitual = 0,
        Phase1_HexWaltz = 1,
        Phase2Transition_MeditationHell = 2,
        Phase2_UnboundArcana = 3,
        Phase25_AxiomSchism = 4,
        Desperate_SampoCollapse = 5,
        Desperate_TrueAxiomApotheosis = 6,
        DeathSupernova = 7,
        Phase3Transition_CosmicDescent = 8,
        Phase3_StarlightCollapse = 9,
        Phase3Desperate_FinalAxiom = 10
    }

    public enum MinaAnimState : byte
    {
        Hover = 0,
        SnapDash = 1,
        PalmStrike = 2,
        Meditation = 3
    }

    private readonly record struct MinaAnimClip(int[] Frames, int TicksPerFrame, bool Loop = false, bool HoldLast = false);

    private static readonly MinaAnimClip HoverClip = new([0, 1, 2, 3], TicksPerFrame: 7, Loop: true);
    private static readonly MinaAnimClip SnapDashClip = new([4, 5, 6, 7], TicksPerFrame: 3, Loop: false, HoldLast: true);
    private static readonly MinaAnimClip PalmStrikeClip = new([8, 9, 10, 11], TicksPerFrame: 4, Loop: false, HoldLast: true);
    private static readonly MinaAnimClip MeditationClip = new([12, 13, 14, 15], TicksPerFrame: 8, Loop: false, HoldLast: true);

    private static readonly MinaBalanceProfile Balance = MinaBalanceProfile.Default;
    private static readonly MinaVisualProfile Visuals = MinaVisualProfile.Default;

    private readonly EffectDrawing.AfterimageBuffer _afterimages = new(capacity: 10);

    private MinaOrbScaleProfile _orbProfile = MinaOrbScaleProfile.FromOrbCount(0);
    private MinaCovenantState _covenantState = new();
    private MinaCueGate _cueGate;

    private BossPhaseState _state = BossPhaseState.IntroRitual;
    private MinaAnimState _animState = MinaAnimState.Hover;
    private int _animStep;
    private int _animCounter;
    private int _currentFrameIndex;

    private int _stateTimer;
    private int _attackCycleIndex;
    private const int WardDuration = 600;
    private int _wardProtection;
    private int _wardRebuildTimer;
    private float _sanctumRotation;
    private float _amuletPower;
    private float _palmAuraIntensity;
    private float _spriteBlurIntensity;
    private Vector2 _meditationAnchor;

    private bool _initialized;
    private bool _phase2Triggered;
    private bool _phase3Triggered;
    private bool _phase25Triggered;
    private bool _desperateTriggered;
    private bool _apotheosisTriggered;
    private bool _readyToDie;

    private const int DeathSupernovaDuration = 56;

    private Asset<Texture2D>? _glowTexture;
    private bool _glowChecked;

    private SpriteEffects CurrentSpriteEffects =>
        NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

    public MinaOrbScaleProfile OrbProfile => _orbProfile;
    public BossPhaseState CurrentState => _state;

    public bool IsVioletEclipseSkyActive =>
        _state is BossPhaseState.Phase2Transition_MeditationHell
        or BossPhaseState.Phase25_AxiomSchism
        or BossPhaseState.Desperate_SampoCollapse
        or BossPhaseState.Desperate_TrueAxiomApotheosis;

    public bool IsSceneColoredPassActive =>
        IsPhase2AbyssActive
        || IsPhase3TransitionActive
        || _state is BossPhaseState.Phase2Transition_MeditationHell
        or BossPhaseState.Phase25_AxiomSchism
        or BossPhaseState.Phase3_StarlightCollapse
        or BossPhaseState.Phase3Desperate_FinalAxiom
        or BossPhaseState.Desperate_SampoCollapse
        or BossPhaseState.Desperate_TrueAxiomApotheosis
        || _miniMeditationActive;

    private bool IsInvulnerablePhase =>
        (_state == BossPhaseState.Phase2Transition_MeditationHell && !IsPhase2Staggered)
        || IsPhase3VoidInvulnerable
        || _state is BossPhaseState.IntroRitual
        or BossPhaseState.Phase3Transition_CosmicDescent
        or BossPhaseState.Phase25_AxiomSchism
        or BossPhaseState.Desperate_SampoCollapse
        or BossPhaseState.Desperate_TrueAxiomApotheosis
        or BossPhaseState.Phase3Desperate_FinalAxiom
        or BossPhaseState.DeathSupernova;

    private bool IsInMeditationVisual =>
        _state is BossPhaseState.IntroRitual
        or BossPhaseState.Phase25_AxiomSchism
        or BossPhaseState.Desperate_TrueAxiomApotheosis
        || _miniMeditationActive;

    internal bool IsPalmLaunchFlash =>
        (_isSuddenStrikeActive && _strikeTicks <= 4) ||
        (_counterTarget >= 0 && _counterTick is >= 0 and <= 4);

    public bool TryGetCameraFocusLock(out Vector2 center, out bool clampPlayerOnScreen, out float followLerp)
    {
        if (IsPhase3TransitionActive)
        {
            center = _p3ArenaCenter;
            clampPlayerOnScreen = false;
            followLerp = 1f;
            return true;
        }

        if (IsPhase3VoidReady)
        {
            center = _p3VoidArenaCenter;
            clampPlayerOnScreen = false;
            followLerp = 1f;
            return true;
        }

        if (IsPhase3DesperateReady)
        {
            center = _despArenaCenter;
            clampPlayerOnScreen = false;
            followLerp = 1f;
            return true;
        }

        if (IsPhase2RushActive)
        {
            center = !Main.dedServ && Main.LocalPlayer is { active: true } lp ? lp.Center : NPC.Center;
            clampPlayerOnScreen = false;
            followLerp = 1f;
            return true;
        }

        if (_state is BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            && _meditationAnchor != Vector2.Zero)
        {
            center = _meditationAnchor;
            clampPlayerOnScreen = false;
            followLerp = 1f;
            return true;
        }

        center = Vector2.Zero;
        clampPlayerOnScreen = false;
        followLerp = 1f;
        return false;
    }

    public bool TryGetDesiredZoom(out float zoom, out float rate)
    {
        if (IsPhase3TransitionActive)
        {
            zoom = _p3Stage == 4 ? 0.94f : 0.96f;
            rate = 0.10f;
            return true;
        }

        if (IsPhase3VoidActive)
        {
            zoom = Phase3VoidCameraZoom;
            rate = 0.12f;
            return true;
        }

        if (IsPhase3DesperateActive)
        {
            zoom = Phase3DesperateAct1Zoom;
            rate = 0.14f;
            return true;
        }

        if (TryGetPhase2RushZoom(out zoom, out rate))
            return true;

        if (IsPhase2FallActive)
        {
            zoom = 0.94f;
            rate = 0.08f;
            return true;
        }

        zoom = 1f;
        rate = 0.14f;
        if (_state == BossPhaseState.Phase25_AxiomSchism)
        {
            zoom = 0.86f;
            rate = 0.10f;
            return true;
        }
        if (_state is BossPhaseState.Desperate_SampoCollapse or BossPhaseState.Desperate_TrueAxiomApotheosis)
        {
            zoom = 0.80f;
            rate = 0.12f;
            return true;
        }
        return false;
    }

    public bool TryGetSubliminalAxiomText(out string text)
    {
        text = string.Empty;
        if (_state != BossPhaseState.Desperate_TrueAxiomApotheosis)
            return false;

        if (_stateTimer >= 60 && _stateTimer < 70) { text = "THE AMULET REMEMBERS"; return true; }
        if (_stateTimer >= 190 && _stateTimer < 200) { text = "XI AXIOMS AWAKE"; return true; }
        if (_stateTimer >= 330 && _stateTimer < 342) { text = "SEEK THE UNCOUNTED"; return true; }
        return false;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Visuals.UseGrid4x4 ? 1 : Visuals.GridColumns * Visuals.GridRows;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.BossBestiaryPriority.Add(Type);

        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Poisoned] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Frostburn] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 56;
        NPC.height = 82;
        NPC.damage = Balance.BaseContactDamage;
        NPC.defense = Balance.BaseDefense;
        NPC.lifeMax = Balance.BaseMaxLife;
        NPC.HitSound = SoundID.NPCHit54;
        NPC.DeathSound = SoundID.NPCDeath52;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.value = Item.buyPrice(gold: 28);
        Music = MusicID.Boss5;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[]
        {
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            new FlavorTextBestiaryInfoElement(
                "A violet-robed seeker who discarded every wand after realizing the ruby around her neck was an unfinished Axiom. She snaps across the air without warning and pierces straight through anything slow enough to blink."
            )
        });
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)_orbProfile.OrbCount);
        writer.Write((byte)_state);
        writer.Write((byte)_animState);
        writer.Write(_stateTimer);
        writer.Write(_attackCycleIndex);
        writer.Write(_sanctumRotation);
        writer.WriteVector2(_meditationAnchor);
        writer.Write(_phase2Triggered);
        writer.Write(_phase3Triggered);
        writer.Write(_phase25Triggered);
        writer.Write(_desperateTriggered);
        writer.Write(_apotheosisTriggered);
        writer.Write(_readyToDie);
        writer.Write(_wardProtection);
        writer.Write(_wardRebuildTimer);
        WriteAttackSync(writer);
        WritePhase2RushSync(writer);
        WritePhase2AbyssSync(writer);
        WritePhase3TransitionSync(writer);
        WritePhase3VoidSync(writer);
        WritePhase3DesperateSync(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int orbs = reader.ReadByte();
        if (_orbProfile.OrbCount != orbs)
            _orbProfile = MinaOrbScaleProfile.FromOrbCount(orbs);

        _state = (BossPhaseState)reader.ReadByte();
        _animState = (MinaAnimState)reader.ReadByte();
        _stateTimer = reader.ReadInt32();
        _attackCycleIndex = reader.ReadInt32();
        _sanctumRotation = reader.ReadSingle();
        _meditationAnchor = reader.ReadVector2();
        _phase2Triggered = reader.ReadBoolean();
        _phase3Triggered = reader.ReadBoolean();
        _phase25Triggered = reader.ReadBoolean();
        _desperateTriggered = reader.ReadBoolean();
        _apotheosisTriggered = reader.ReadBoolean();
        _readyToDie = reader.ReadBoolean();
        _wardProtection = reader.ReadInt32();
        _wardRebuildTimer = reader.ReadInt32();
        ReadAttackSync(reader);
        ReadPhase2RushSync(reader);
        ReadPhase2AbyssSync(reader);
        ReadPhase3TransitionSync(reader);
        ReadPhase3VoidSync(reader);
        ReadPhase3DesperateSync(reader);
    }

    public override void AI()
    {
        NPC.TargetClosest(faceTarget: false);
        Player target = Main.player[NPC.target];

        if (!_initialized)
        {
            InitializeEncounter(target);
            _initialized = true;
        }

        if (FlawlessPhase2RushAchieved && _state != BossPhaseState.DeathSupernova)
        {
            int faBuff = ModContent.BuffType<FlawlessAdvanceBuff>();
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p.active && !p.dead && p.HasBuff(faBuff))
                    p.AddBuff(faBuff, FlawlessAdvanceBuff.DurationTicks);
            }
        }

        _palmAge = Math.Min(MaxPalmGap, _palmAge + 1);
        if (_state != BossPhaseState.DeathSupernova && (!target.active || target.dead))
        {
            NPC.TargetClosest(faceTarget: false);
            target = Main.player[NPC.target];
            if (!target.active || target.dead)
            {
                if (_charge > 0 || PalmFollowupPause || _isSuddenStrikeActive)
                {
                    ResetAttackTransientState();
                    NPC.netUpdate = true;
                }
                ResetPhase3TransitionState();
                ResetPhase3VoidState();
                ResetPhase3DesperateState();
                NPC.hide = false;
                NPC.ShowNameOnHover = true;
                NPC.velocity.Y -= 0.5f;
                NPC.EncourageDespawn(20);
                return;
            }
        }

        if (!Main.dedServ)
        {
            TickWardResonance();
            TickDashFeedback();
        }

        // Обновление 8-слойной чёрной бездны 2-й фазы и глубинных Z-лазеров
        TickPhase2AbyssRuntime(target);

        int floor = GetMinimumAllowedLife();
        if (!_readyToDie && NPC.life < floor)
            NPC.life = floor;

        if (!_phase2Triggered && _state == BossPhaseState.Phase1_HexWaltz &&
            NPC.life <= (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase2HealthRatio))
        {
            EvaluateHealthTransitions(target);
        }

        if (!PalmPursuing && HoldForWhiteArena()) return;
        if (!PalmPursuing && HoldForRuby()) return;
        if (HoldWardGesture()) return;

        if (!IsMotionLockedToVelocity)
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;

        _sanctumRotation += IsInMeditationVisual ? 0.026f : 0.015f;
        bool anyLunge = _isSuddenStrikeActive || _counterTarget >= 0 || IsPhase3VoidLunging;
        bool anyFeint = _isFeintDashing || IsPhase3VoidDashing;
        _palmAuraIntensity = MathHelper.Lerp(_palmAuraIntensity, anyLunge ? 1f : 0f, anyLunge ? 0.45f : 0.16f);

        float targetBlur = anyLunge ? 1.0f : (anyFeint ? 0.72f : 0f);
        _spriteBlurIntensity = MathHelper.Lerp(_spriteBlurIntensity, targetBlur, targetBlur > _spriteBlurIntensity ? 0.55f : 0.22f);

        float desiredAmuletPower = IsInMeditationVisual ? 1f : (anyLunge ? 0.96f : (anyFeint ? 0.66f : 0.14f));
        _amuletPower = MathHelper.Lerp(_amuletPower, desiredAmuletPower, 0.16f);

        if (!Main.dedServ && _state != BossPhaseState.DeathSupernova &&
            (anyFeint || anyLunge || IsPhase2RushActive))
        {
            Texture2D tex = TextureAssets.Npc[Type].Value;
            Rectangle frameRect = GetFrameRect(tex, _currentFrameIndex);
            float scale = GetDrawScale(frameRect);
            _afterimages.Record(NPC.Center, NPC.rotation, new Vector2(scale), CurrentSpriteEffects, frameRect, minIntervalSeconds: 0.016f);
        }

        if (_wardProtection > 0) _wardProtection--;
        else if (CanSendRuby && ++_wardRebuildTimer >= _orbProfile.WardRebuildTicks)
        {
            _wardRebuildTimer = 0;
            _wardProtection = WardDuration;
            if (CountOwnedProjectiles(ModContent.ProjectileType<MinaAmuletWardOrbProjectile>()) == 0)
                SpawnAmuletWardOrbs();
        }

        if (IsInvulnerablePhase)
            NPC.dontTakeDamage = true;

        if (!PalmPursuing) EvaluateHealthTransitions(target);

        _stateTimer++;

        switch (_state)
        {
            case BossPhaseState.IntroRitual:
                RunIntroRitual(target);
                break;
            case BossPhaseState.Phase1_HexWaltz:
                RunPhase1HexWaltz(target);
                break;
            case BossPhaseState.Phase2Transition_MeditationHell:
                RunPhase2RushTransition(target);
                break;
            case BossPhaseState.Phase2_UnboundArcana:
                RunPhase2UnboundArcana(target);
                break;
            case BossPhaseState.Phase3Transition_CosmicDescent:
                RunPhase3CosmicDescent(target);
                break;
            case BossPhaseState.Phase3_StarlightCollapse:
                RunPhase3StarlightCollapse(target);
                break;
            case BossPhaseState.Phase3Desperate_FinalAxiom:
                RunPhase3Desperate(target);
                break;
            case BossPhaseState.Phase25_AxiomSchism:
                RunPhase25AxiomSchism(target);
                break;
            case BossPhaseState.Desperate_SampoCollapse:
                RunDesperateSampoCollapse(target);
                break;
            case BossPhaseState.Desperate_TrueAxiomApotheosis:
                RunDesperateTrueAxiomApotheosis(target);
                break;
            case BossPhaseState.DeathSupernova:
                RunDeathSupernova();
                break;
        }

        if (!_isFeintDashing && !_isSuddenStrikeActive && !IsPhase2Staggered && !IsPhase3VoidActive && !IsPhase3DesperateActive)
            NPC.rotation = MathHelper.Lerp(NPC.rotation, MathHelper.Clamp(NPC.velocity.X * 0.010f, -0.15f, 0.15f), 0.18f);

        Vector3 light = IsPhase2Staggered
            ? new Vector3(0.32f, 0.85f, 1.15f)
            : (IsInMeditationVisual
                ? new Vector3(1.15f, 0.25f, 1.35f)
                : (_isSuddenStrikeActive ? new Vector3(1.25f, 0.16f, 0.32f) : new Vector3(0.72f, 0.18f, 0.95f)));
        Lighting.AddLight(NPC.Center, light);
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    internal void TriggerThroughPierceEruption(Player target, Vector2 exitDir, bool confirmedDashHit = false)
    {
        Vector2 dir = exitDir.SafeNormalize(Vector2.UnitX);

        if (confirmedDashHit && !Main.dedServ && target.whoAmI == Main.myPlayer)
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, strength: 2.25f, radius: 0.84f, decay: 0.28f);

        if (Main.netMode != NetmodeID.MultiplayerClient || target.whoAmI == Main.myPlayer)
            MinaTransientVfxProjectile.SpawnThroughPierceEruption(NPC.GetSource_FromAI(),
                target.Center + dir * 32f, dir.ToRotation(), target.whoAmI, confirmedDashHit);
    }

    private void InitializeEncounter(Player target)
    {
        int maxOrbs = 0;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead)
                maxOrbs = Math.Max(maxOrbs, p.GetModPlayer<AxiomOrbPlayer>().OrbCount);
        }

        _orbProfile = MinaOrbScaleProfile.FromOrbCount(maxOrbs);
        _covenantState = EvaluatePlayerCovenants(target);

        NPC.lifeMax = (int)(Balance.BaseMaxLife * _orbProfile.HealthMultiplier);
        NPC.life = NPC.lifeMax;
        NPC.dontTakeDamage = true;

        _afterimages.Clear();
        _cueGate.ResetAll();
        _meditationAnchor = target.Center + new Vector2(0f, -250f);
        _state = BossPhaseState.IntroRitual;
        _stateTimer = 0;
        SetAnimState(MinaAnimState.Meditation, forceRestart: true);
        NPC.netUpdate = true;
    }

    private int GetMinimumAllowedLife()
    {
        if (!_phase2Triggered)
            return Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase2HealthRatio));
        if (!_phase3Triggered)
            return Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase3HealthRatio));
        if (_state == BossPhaseState.Phase3_StarlightCollapse)
            return _readyToDie ? 0 : 1;
        if (_orbProfile.UnlocksAxiomSchism && !_phase25Triggered)
            return Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase25HealthRatio));
        if (!_desperateTriggered)
            return Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.DesperateHealthRatio));
        if (!_readyToDie)
            return 1;
        return 0;
    }

    private void EvaluateHealthTransitions(Player target)
    {
        if (_state is BossPhaseState.IntroRitual
            or BossPhaseState.Phase2Transition_MeditationHell
            or BossPhaseState.Phase3Transition_CosmicDescent
            or BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.Phase3Desperate_FinalAxiom
            or BossPhaseState.DeathSupernova)
            return;

        if (!_phase2Triggered && NPC.life <= (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase2HealthRatio))
        {
            _phase2Triggered = true;
            TransitionTo(BossPhaseState.Phase2Transition_MeditationHell);
            BeginPhase2RushTransition(target);
            BroadcastLine("Eyes on me. Don't blink!", Visuals.Palette.AmuletRuby);
            return;
        }

        if (_phase2Triggered && !_phase3Triggered && NPC.life <= (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase3HealthRatio))
        {
            _phase3Triggered = true;
            TransitionTo(BossPhaseState.Phase3Transition_CosmicDescent);
            BeginPhase3Transition(target);
            BroadcastLine("Let's fall beyond the constellations...", Color.White);
            return;
        }

        if (_state == BossPhaseState.Phase3_StarlightCollapse)
        {
            if (NPC.life <= 1)
            {
                _desperateTriggered = true;
                TransitionTo(BossPhaseState.Phase3Desperate_FinalAxiom);
                BeginPhase3Desperate(target);
            }
            return;
        }

        if (_phase3Triggered && _orbProfile.UnlocksAxiomSchism && !_phase25Triggered
            && NPC.life <= (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase25HealthRatio))
        {
            _phase25Triggered = true;
            _meditationAnchor = target.Center;
            TransitionTo(BossPhaseState.Phase25_AxiomSchism);
            BroadcastLine("Six axioms carried in flesh... Let's bend the rules a little.", Visuals.Palette.AmuletGold);
            return;
        }

        if (_phase3Triggered && !_desperateTriggered
            && NPC.life <= (int)MathF.Ceiling(NPC.lifeMax * Balance.DesperateHealthRatio))
        {
            _desperateTriggered = true;
            _meditationAnchor = target.Center;
            TransitionTo(BossPhaseState.Desperate_SampoCollapse);
            BroadcastLine("No wands. No warning. Keep up if you can!", Visuals.Palette.AmuletGold);
        }
    }

    private void TransitionTo(BossPhaseState next)
    {
        bool killWards = next is BossPhaseState.Phase2_UnboundArcana
            or BossPhaseState.Phase3Transition_CosmicDescent
            or BossPhaseState.Phase3_StarlightCollapse
            or BossPhaseState.Phase3Desperate_FinalAxiom
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        if (!killWards && next == BossPhaseState.Phase2Transition_MeditationHell)
            InterruptAllWards();

        ClearTransientAttackProjectiles(includeWards: killWards);
        NPC.hide = false;
        NPC.ShowNameOnHover = true;
        _state = next;
        _stateTimer = 0;
        _attackCycleIndex = 0;
        ResetAttackTransientState();
        ResetPhase2AbyssState(enteringPhase2: next == BossPhaseState.Phase2_UnboundArcana);
        if (next != BossPhaseState.Phase3Transition_CosmicDescent)
            ResetPhase3TransitionState();
        if (next != BossPhaseState.Phase3_StarlightCollapse)
            ResetPhase3VoidState();
        if (next != BossPhaseState.Phase3Desperate_FinalAxiom)
            ResetPhase3DesperateState();

        if (CanSendRuby && CountOwnedProjectiles(ModContent.ProjectileType<MinaAmuletWardOrbProjectile>()) == 0)
            SpawnAmuletWardOrbs();

        NPC.dontTakeDamage = IsInvulnerablePhase;
        _cueGate.ResetAll();

        MinaAnimState defaultAnim = next is BossPhaseState.IntroRitual
            or BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            ? MinaAnimState.Meditation
            : (next == BossPhaseState.Phase2Transition_MeditationHell ? MinaAnimState.SnapDash : MinaAnimState.Hover);
        SetAnimState(defaultAnim, forceRestart: true);
        NPC.netUpdate = true;
    }

    private void ClearTransientAttackProjectiles(bool includeWards)
    {
        string? ns = typeof(MinaTheWitchBoss).Namespace;
        int wardType = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
        if (includeWards) { _wardProtection = 0; _starsUntil = 0; _voidSkyUntil = 0; _ivorySkyUntil = 0; }
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.ModProjectile is null || p.ModProjectile.GetType().Namespace != ns)
                continue;
            if (!includeWards && p.type == wardType)
                continue;
            p.Kill();
        }
    }

    public void SetAnimState(MinaAnimState state, bool forceRestart = false)
    {
        if (!forceRestart && _animState == state)
            return;
        _animState = state;
        _animStep = 0;
        _animCounter = 0;
    }

    public void SetAnimFrameDirect(MinaAnimState state, int localFrame0To3)
    {
        _animState = state;
        _animStep = Math.Clamp(localFrame0To3, 0, 3);
        _animCounter = 0;
        _currentFrameIndex = (int)state * 4 + _animStep;
    }

    private static MinaAnimClip GetClip(MinaAnimState state) => state switch
    {
        MinaAnimState.SnapDash => SnapDashClip,
        MinaAnimState.PalmStrike => PalmStrikeClip,
        MinaAnimState.Meditation => MeditationClip,
        _ => HoverClip
    };

    public override void FindFrame(int frameHeight)
    {
        MinaAnimClip clip = GetClip(_animState);
        if (++_animCounter >= clip.TicksPerFrame)
        {
            _animCounter = 0;
            if (_animStep + 1 < clip.Frames.Length)
                _animStep++;
            else if (clip.Loop)
                _animStep = 0;
            else if (!clip.HoldLast)
                SetAnimState(MinaAnimState.Hover);
        }

        _currentFrameIndex = clip.Frames[Math.Clamp(_animStep, 0, clip.Frames.Length - 1)];

        if (!Visuals.UseGrid4x4 && frameHeight > 0)
            NPC.frame.Y = _currentFrameIndex * frameHeight;
    }

    private Rectangle GetFrameRect(Texture2D texture, int frameIndex)
    {
        int clamped = Math.Clamp(frameIndex, 0, Visuals.GridColumns * Visuals.GridRows - 1);
        if (!Visuals.UseGrid4x4)
        {
            int fh = texture.Height / (Visuals.GridColumns * Visuals.GridRows);
            return new Rectangle(0, clamped * fh, texture.Width, fh);
        }

        int fw = texture.Width / Visuals.GridColumns;
        int fHeight = texture.Height / Visuals.GridRows;
        int col = clamped % Visuals.GridColumns;
        int row = clamped / Visuals.GridColumns;
        return new Rectangle(col * fw, row * fHeight, fw, fHeight);
    }

    private float GetDrawScale(Rectangle frameRect)
    {
        if (Visuals.AutoFitTargetHeight && frameRect.Height > 0)
            return Visuals.TargetWorldHeightPx / frameRect.Height;
        return Visuals.FixedDrawScale;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (IsInvulnerablePhase)
        {
            modifiers.FinalDamage *= 0f;
            modifiers.DisableCrit();
            return;
        }

        if (_bypassDamageCapForParry)
        {
            int minLifeParry = GetMinimumAllowedLife();
            modifiers.ModifyHitInfo += (ref NPC.HitInfo hit) =>
            {
                int allowed = Math.Max(0, NPC.life - minLifeParry);
                if (allowed <= 0) { hit.Damage = 0; hit.Crit = false; }
                else if (hit.Damage > allowed) hit.Damage = allowed;
            };
            return;
        }

        if (IsPhase2Staggered)
        {
            modifiers.FinalDamage *= Phase2StaggerDamageMultiplier;
        }
        else if (IsPhase3VoidStunned)
        {
            modifiers.FinalDamage *= 1.35f;
        }
        else if (_wardProtection > 0 && CountOwnedProjectiles(ModContent.ProjectileType<MinaAmuletWardOrbProjectile>()) > 0)
        {
            modifiers.FinalDamage *= Balance.WardDamageMultiplier;
        }

        int minLife = GetMinimumAllowedLife();
        int maxSingleHit = Math.Max(1, (int)(NPC.lifeMax * 0.05f));

        modifiers.ModifyHitInfo += (ref NPC.HitInfo hit) =>
        {
            if (hit.Damage > maxSingleHit)
                hit.Damage = maxSingleHit;

            int allowed = Math.Max(0, NPC.life - minLife);
            if (allowed <= 0)
            {
                hit.Damage = 0;
                hit.Crit = false;
            }
            else if (hit.Damage > allowed)
            {
                hit.Damage = allowed;
            }
        };
    }

    public override bool CheckDead()
    {
        if (_state == BossPhaseState.Phase3_StarlightCollapse && !_readyToDie)
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            _desperateTriggered = true;
            TransitionTo(BossPhaseState.Phase3Desperate_FinalAxiom);
            Player? t = (uint)NPC.target < Main.maxPlayers && Main.player[NPC.target].active
                ? Main.player[NPC.target]
                : (!Main.dedServ && Main.LocalPlayer is { active: true } lp ? lp : null);
            if (t != null)
                BeginPhase3Desperate(t);
            return false;
        }

        if (!_phase2Triggered || !_phase3Triggered || !_desperateTriggered)
        {
            NPC.life = Math.Max(2, GetMinimumAllowedLife());
            NPC.netUpdate = true;
            return false;
        }

        if (!_readyToDie)
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            return false;
        }

        return true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (IsHiddenInWhiteAbyss || IsMinaHiddenForPhase3Transition || IsPhase3DesperateStarFlightActive)
            return false;

        if (_state == BossPhaseState.DeathSupernova)
        {
            float power = _orbProfile.UnlocksSampoApotheosis ? 1.50f : 1.18f;
            EffectDrawing.DrawSupernovaDetonationVisuals(spriteBatch, NPC.Center, _stateTimer, DeathSupernovaDuration, 380f, power);
            EffectDrawing.DrawSupernovaCrispStar(spriteBatch, NPC.Center, _stateTimer, power);
            return false;
        }

        Texture2D tex = TextureAssets.Npc[Type].Value;
        if (!_glowChecked)
        {
            _glowChecked = true;
            string glowPath = $"{Texture}_Glow";
            if (ModContent.HasAsset(glowPath))
                _glowTexture = ModContent.Request<Texture2D>(glowPath, AssetRequestMode.ImmediateLoad);
        }

        Rectangle frameRect = GetFrameRect(tex, _currentFrameIndex);
        Vector2 origin = frameRect.Size() * 0.5f;
        float scale = GetDrawScale(frameRect);
        Vector2 drawCenter = NPC.Center - screenPos;
        var resonance = ResonantPalette();
        Texture2D? resonanceMask = _resonance[1] > 0.01f || _resonance[2] > 0.01f
            ? MinaResonanceArt.Mask(tex) : null;
        DrawDashFeedback(spriteBatch, tex, screenPos, resonance);
        DrawPhase2RushVisuals(spriteBatch, screenPos);
        float time = Main.GlobalTimeWrappedHourly;
        DrawPhase3MirageClones(spriteBatch, screenPos, tex, _glowTexture is { IsLoaded: true } ? _glowTexture.Value : null, resonance, drawColor, time);

        float introAlpha = _state == BossPhaseState.IntroRitual
            ? MathHelper.Clamp((_stateTimer - 28f) / 60f, 0f, 1f)
            : 1f;

        bool meditating = IsInMeditationVisual;
        bool desperate = _state is BossPhaseState.Desperate_SampoCollapse or BossPhaseState.Desperate_TrueAxiomApotheosis;

        if (_state == BossPhaseState.IntroRitual && _stateTimer < 115)
        {
            float open = MathF.Sin(Math.Clamp(_stateTimer / 115f, 0f, 1f) * MathHelper.Pi);
            EffectDrawing.DrawDimensionalTear(
                worldCenter: NPC.Center,
                rotation: MathHelper.PiOver2,
                lengthPx: 380f,
                widthPx: 145f,
                openProgress: open,
                seed: 5.17f,
                abyssColor: Visuals.Palette.ObsidianVoid,
                nebulaColor: Visuals.Palette.DeepViolet,
                rimColor: Visuals.Palette.ArcaneViolet,
                intensity: 1.35f
            );
        }

        if (!meditating && !IsPhase2Staggered && !_holdingWhiteArena && !IsPhase3MirageAct2ShellActive && _orbProfile.OrbCount > 0 && !_isFeintDashing && !_isSuddenStrikeActive)
            EffectDrawing.DrawMinaAxiomEchoHalo(spriteBatch, NPC.Center, _sanctumRotation, _orbProfile.OrbCount, introAlpha * 0.72f, Visuals.Palette);

        if (meditating && _state != BossPhaseState.IntroRitual)
        {
            int medAge = _miniMeditationActive ? _miniMeditationTimer : _stateTimer;
            EffectDrawing.DrawMinaMeditationHellCircle(
                spriteBatch, NPC.Center, medAge, 1f,
                _orbProfile.OrbCount, isDesperate: desperate,
                palette: Visuals.Palette
            );
        }

        MinaFrameAnchors anchors = Visuals.FrameAnchors[Math.Clamp(_currentFrameIndex, 0, Visuals.FrameAnchors.Length - 1)];
        if (_state == BossPhaseState.IntroRitual && _orbProfile.OrbCount > 0 && _stateTimer >= 55 && _stateTimer <= 135)
        {
            float t = (_stateTimer - 55f) / 80f;
            Vector2 amuletWorld = GetLocalAnchorWorld(new Vector2(anchors.AmuletX, anchors.AmuletY), frameRect, scale);
            EffectDrawing.DrawVortexSuctionArms(
                spriteBatch, amuletWorld - screenPos, time * 2.2f,
                armCount: Math.Clamp(_orbProfile.OrbCount, 3, 12),
                outerRadiusPx: MathHelper.Lerp(210f, 12f, t * t),
                innerRadiusPx: 4f,
                darkColor: Visuals.Palette.ObsidianVoid,
                glowColor: Visuals.Palette.AmuletGold,
                coreColor: Visuals.Palette.AmuletRuby,
                opacity: MathF.Sin(t * MathHelper.Pi)
            );
        }

        if (!IsPhase3MirageAct2ShellActive && _resonance[0] + _resonance[1] + _resonance[2] > 0.01f)
            DrawResonanceAura(spriteBatch, drawCenter,
                GetLocalAnchorWorld(new Vector2(anchors.AmuletX, anchors.AmuletY), frameRect, scale) - screenPos, time);

        if (introAlpha >= 0.99f && !IsPhase2Staggered && !IsPhase3MirageAct2ShellActive)
        {
            bool intenseStrike = _isSuddenStrikeActive || IsPhase3VoidLunging || (_holdingWhiteArena && NPC.velocity.LengthSquared() > 36f);
            _afterimages.Draw(
                spriteBatch, tex, origin,
                darkColor: resonance.ObsidianVoid,
                primaryColor: intenseStrike ? resonance.AmuletRuby : resonance.ArcaneViolet,
                coreColor: intenseStrike ? resonance.AmuletGold : resonance.HotCore,
                maxAgeSeconds: 0.16f,
                opacity: intenseStrike ? 0.76f : 0.48f,
                chromaSpreadPx: intenseStrike ? 5.5f : 2.8f,
                silhouette: resonanceMask, umbra: _resonance[1], prism: _resonance[2]
            );
        }

        if (_spriteBlurIntensity > 0.04f)
        {
            EffectDrawing.DrawMinaSpriteMotionBlur(
                sb: spriteBatch,
                texture: tex,
                sourceRect: frameRect,
                screenPos: drawCenter,
                velocityWorld: NPC.velocity,
                rotation: NPC.rotation,
                origin: origin,
                scale: scale,
                effects: CurrentSpriteEffects,
                blurStrength: _spriteBlurIntensity,
                isSuddenStrike: _isSuddenStrikeActive || _holdingWhiteArena,
                palette: resonance
            );
        }

        if (!IsPhase3MirageAct2ShellActive)
            DrawResonanceContour(spriteBatch, resonanceMask, drawCenter, frameRect, origin, scale);

        Color bodyTint = Color.Lerp(Color.Lerp(drawColor, new Color(142, 137, 165), 0.45f * _resonance[1]),
            Color.White, 0.35f * _resonance[2]);
        if (IsPhase2Staggered || IsPhase3VoidStunned)
            bodyTint = Color.Lerp(bodyTint, new Color(165, 236, 255), 0.38f + 0.14f * MathF.Sin(time * 14f));

        float dissolve = _state == BossPhaseState.IntroRitual ? Math.Clamp(1f - introAlpha, 0f, 1f) : 0f;
        EffectDrawing.DrawErosionDissolve(
            texture: tex,
            screenPos: drawCenter,
            sourceRect: frameRect,
            baseTint: bodyTint * introAlpha,
            rotation: NPC.rotation,
            origin: origin,
            scale: new Vector2(scale),
            dissolveProgress: dissolve,
            edgeColor: Visuals.Palette.ArcaneViolet,
            coreColor: Visuals.Palette.AmuletGold,
            noiseScale: 42f,
            effects: CurrentSpriteEffects
        );

        if (_glowTexture is { IsLoaded: true })
        {
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 8f);
            spriteBatch.Draw(_glowTexture.Value, drawCenter, frameRect,
                EffectDrawing.Emission(resonance.HotCore, pulse * introAlpha),
                NPC.rotation, origin, scale, CurrentSpriteEffects, 0f);
        }

        Vector2 eyeL = GetLocalAnchorWorld(new Vector2(anchors.EyeMidX - anchors.EyeHalfSpreadX, anchors.EyeMidY), frameRect, scale) - screenPos;
        Vector2 eyeR = GetLocalAnchorWorld(new Vector2(anchors.EyeMidX + anchors.EyeHalfSpreadX, anchors.EyeMidY), frameRect, scale) - screenPos;
        Vector2 amulet = GetLocalAnchorWorld(new Vector2(anchors.AmuletX, anchors.AmuletY), frameRect, scale) - screenPos;
        EffectDrawing.DrawMinaAmuletAndEyes(spriteBatch, eyeL, eyeR, amulet, _amuletPower, time, introAlpha, resonance);

        DrawWardGesture(spriteBatch, screenPos);

        if (_palmAuraIntensity > 0.04f)
        {
            Vector2 palmWorld = GetLocalAnchorWorld(Visuals.StrikePalmNormalized, frameRect, scale);
            EffectDrawing.DrawMinaPalmStrikeAura(spriteBatch, palmWorld, _strikeAngle, _palmAuraIntensity, Visuals.Palette);
        }

        return false;
    }

    internal void DrawDashTell(SpriteBatch spriteBatch)
    {
        DashTell tell = CurrentDashTell;
        if (tell == DashTell.None || _state == BossPhaseState.DeathSupernova) return;
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = GetFrameRect(texture, _currentFrameIndex);
        MinaFrameAnchors anchors = Visuals.FrameAnchors[Math.Clamp(_currentFrameIndex, 0, Visuals.FrameAnchors.Length - 1)];
        Vector2 at = GetLocalAnchorWorld(new Vector2(anchors.AmuletX, anchors.AmuletY), frame, GetDrawScale(frame));
        Vector2 axis = tell == DashTell.Feint ? _feintAngle.ToRotationVector2() :
            _charge > 0 ? new Vector2(NPC.spriteDirection, 0f) : _strikeDir;

        if (VoidSkyActive)
        {
            if (tell == DashTell.Feint)
                EffectDrawing.DrawMinaDashTell(spriteBatch, at - Main.screenPosition - new Vector2(0f, 8f), axis, false);
            return;
        }

        if (PalmWarningTicks > 0)
        {
            axis = _counterTarget >= 0 ? _strikeDir : new Vector2(NPC.spriteDirection, 0f);
            EffectDrawing.DrawMinaPalmWarning(spriteBatch, NPC.Center - Main.screenPosition + axis * 38f - new Vector2(0f, 17f),
                PalmWarningProgress);
        }
        else if (tell == DashTell.Palm && IsPalmLaunchFlash)
        {
            EffectDrawing.DrawMinaPalmWarning(spriteBatch,
                NPC.Center - Main.screenPosition + axis * 38f - new Vector2(0f, 17f), 1f, 0.78f);
        }
        else
            EffectDrawing.DrawMinaDashTell(spriteBatch, at - Main.screenPosition - new Vector2(0f, 8f), axis, tell == DashTell.Palm);
    }

    private Vector2 GetLocalAnchorWorld(Vector2 normalizedInFrame, Rectangle frameRect, float scale)
    {
        Vector2 local = new(
            (normalizedInFrame.X - 0.5f) * frameRect.Width * scale,
            (normalizedInFrame.Y - 0.5f) * frameRect.Height * scale
        );
        if (NPC.spriteDirection == 1)
            local.X = -local.X;
        return NPC.Center + local.RotatedBy(NPC.rotation);
    }

    private int CountOwnedProjectiles(int projType)
    {
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == projType && (int)p.ai[0] == NPC.whoAmI)
                count++;
        }
        return count;
    }

    private int ScaledTicks(int baseTicks) => Math.Max(14, (int)(baseTicks * _orbProfile.CooldownMultiplier));

    private int GetScaledProjectileDamage(float mult)
    {
        int raw = (int)(Balance.BaseProjectileDamage * mult * (1f + _orbProfile.OrbCount * 0.025f));
        return Math.Max(20, raw / 2);
    }

    public override void BossLoot(ref string name, ref int potionType) => potionType = ItemID.GreaterHealingPotion;
    public override void ModifyNPCLoot(NPCLoot npcLoot) { }
}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Orbs;
using System;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Чат-команда быстрого тестирования:
/// /minaphase <intro|p1|rush|flawless|stagger|p2|fall|constell|corridor|starfall|wash|tornado|starrain|zambush|cross|rbreak|p3trans|p3act2|p3|p3a1|p3a2|p3a3|p3a3act2|p3a3r4|p3d1|p3d2|p3d2wormhole|p25|desp|apotheosis|death|dash|feint|single|strike|pierce|ruby|stars|gather|black|cone|spin|white|prism|verdict|clear> [orbs]
/// </summary>
public sealed class MinaDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.World;
    public override string Command => "minaphase";
    public override string Usage => "/minaphase <intro|p1|rush|flawless|stagger|p2|fall|constell|corridor|starfall|wash|tornado|starrain|zambush|cross|rbreak|p3trans|p3act2|p3|p3a1|p3a2|p3a3|p3a3act2|p3a3r4|p3d1|p3d2|p3d2wormhole|p25|desp|apotheosis|death|dash|feint|single|strike|pierce|ruby|stars|gather|black|cone|spin|white|prism|verdict|clear> [orbs]";
    public override string Description => "Spawns (if needed) and tests MinaTheWitchBoss phases, Phase 2 Abyssal Freefall & 3D Rotating Constellations, dash patterns, Flawless Stagger/Buff, or Ruby/Black/White ward mechanics.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0)
        {
            caller.Reply($"Usage: {Usage}", Color.Violet);
            return;
        }

        string key = args[0].ToLowerInvariant();
        int bossType = ModContent.NPCType<MinaTheWitchBoss>();

        if (key is "clear" or "kill" or "stop")
        {
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && Main.npc[i].type == bossType)
                    Main.npc[i].active = false;

            string? ns = typeof(MinaTheWitchBoss).Namespace;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.ModProjectile?.GetType().Namespace == ns)
                    p.Kill();
            }

            caller.Reply("MinaTheWitchBoss and her projectiles cleared.", Color.LightGreen);
            return;
        }

        int? overrideOrbs = (args.Length >= 2 && int.TryParse(args[1], out int parsed)) ? parsed : null;
        if (overrideOrbs.HasValue)
            caller.Player.GetModPlayer<AxiomOrbPlayer>().SetDebugOrbCount(overrideOrbs.Value);

        MinaTheWitchBoss? boss = null;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (Main.npc[i].active && Main.npc[i].type == bossType && Main.npc[i].ModNPC is MinaTheWitchBoss existing)
            {
                boss = existing;
                break;
            }
        }

        if (boss is null)
        {
            Vector2 spawnPos = caller.Player.Center + new Vector2(440f, -180f);
            int idx = NPC.NewNPC(new EntitySource_DebugCommand(input), (int)spawnPos.X, (int)spawnPos.Y, bossType);
            if (idx < 0 || idx >= Main.maxNPCs || Main.npc[idx].ModNPC is not MinaTheWitchBoss spawned)
            {
                caller.Reply("Failed to spawn MinaTheWitchBoss.", Color.OrangeRed);
                return;
            }
            boss = spawned;
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
        }

        if (key is "fall" or "p2fall" or "abyss" or "depth")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2Fall(caller.Player, startAtConstellations: false);
            caller.Reply("Mina -> Phase 2 Attack 1: 15s Z-Depth Lasers -> 15s Corkscrew 3D Constellations!", Color.Cyan);
            return;
        }

        if (key is "constell" or "constellation" or "3d" or "web" or "corkscrew")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2Fall(caller.Player, startAtConstellations: true);
            caller.Reply("Mina -> Phase 2 3D Web (Mina Flying Star Form) -> Hyperspeed Laser Corridor!", Color.HotPink);
            return;
        }

        if (key is "corridor" or "tunnel" or "lasertunnel" or "corr")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2Corridor(caller.Player);
            caller.Reply("Mina -> Hyperspeed Z-Laser Corridor Tunnel + Pure Ballistic Mina!", Color.Crimson);
            return;
        }

        if (key is "starfall" or "tilt" or "storm" or "p2a2")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2Starfall(caller.Player, startAtTornado: false);
            caller.Reply("Mina -> Phase 2 Attack 2: 5s Left-Tilt Starfall -> 5s Right-Tilt Starfall -> 7s Semicircle Tornado!", Color.Gold);
            return;
        }

        if (key is "wash" or "washing" or "spinfall")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2StarfallSubstage(caller.Player, startAtWashingMachine: true, startAtFinaleRain: false);
            caller.Reply("Mina -> Washing Machine 360-deg Tilt -> Ascending White Vortex -> Chaotic Star Rain!", Color.Cyan);
            return;
        }

        if (key is "tornado" or "vortex" or "cyclone")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2Starfall(caller.Player, startAtTornado: true);
            caller.Reply("Mina -> Ascending White Vortex + Hyper-Aggressive Mina -> 1s Pause -> Chaotic Star Rain!", Color.Cyan);
            return;
        }

        if (key is "starrain" or "rain" or "chaosrain")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartPhase2StarfallSubstage(caller.Player, startAtWashingMachine: false, startAtFinaleRain: true);
            caller.Reply("Mina -> 1s Calm -> Chaotic Star-Rain Finale (Deep White Stars + Dense Red Damaging Stars)!", Color.Crimson);
            return;
        }

        if (key is "zambush" or "ambush" or "dive")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartZAmbush(caller.Player);
            caller.Reply("Mina -> Ballistic 3D Crimson Cross -> WHITE Flash -> Classic Dash!", Color.Crimson);
            return;
        }

        if (key is "cross" or "crosspierce" or "doubleslash" or "xslash")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugStartCrossPierce(caller.Player);
            caller.Reply("Mina -> Ballistic 3D Cross + Guaranteed BLACK+RED Instant Cross Follow-up!", Color.OrangeRed);
            return;
        }

        if (key is "rbreak" or "break" or "rhythmbreak")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana, caller.Player, overrideOrbs);
            boss.DebugTriggerRhythmBreak(caller.Player);
            caller.Reply("Mina -> RHYTHM BREAK! 3.5s Stagger (+50% DMG taken) + full abyss Z-recoil!", Color.Cyan);
            return;
        }

        if (key is "p3trans" or "p3t" or "descent" or "greenstar")
        {
            boss.DebugStartPhase3Transition(caller.Player, startAtAct2: false);
            caller.Reply("Mina -> Phase 3 Transition (1.5s Whiteout -> Act 1 Ink Web + W Turbo -> Act 2 Cosmic Approaching Blocks + Ballistic Mina)!", Color.LimeGreen);
            return;
        }

        if (key is "p3act2" or "blocks" or "planets")
        {
            boss.DebugStartPhase3Transition(caller.Player, startAtAct2: true);
            caller.Reply("Mina -> Phase 3 Transition Act 2 (Approaching Cosmic Blocks, Molten Planets, Asteroids + Ballistic Mina every 2s)!", Color.OrangeRed);
            return;
        }

        if (key is "p3a1" or "p3blitz" or "blitz")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse, caller.Player, overrideOrbs);
            boss.BeginPhase3Void(caller.Player, startAtIaijutsu: false);
            caller.Reply("Mina -> Phase 3 Attack 1 (2x Hyper Blitz, 10-Parry Trial + Flawless 4s Stun)!", Color.Crimson);
            return;
        }

        if (key is "p3a2" or "p3duel" or "p3white" or "iaijutsu")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse, caller.Player, overrideOrbs);
            boss.BeginPhase3Void(caller.Player, startAtIaijutsu: true);
            caller.Reply("Mina -> Phase 3 Attack 2 (White-Flash 190ms Reaction Duel, 4 Parries -> 3s Stun)!", Color.White);
            return;
        }

        if (key is "p3a3" or "p3clones" or "p3mirage" or "mirage" or "clones")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse, caller.Player, overrideOrbs);
            boss.BeginPhase3VoidAtMirage(caller.Player, startAtAct2Shells: false);
            caller.Reply("Mina -> Phase 3 Attack 3 Act 1 (2 Phantoms + Mina 20%+5% -> 2 Parries -> Act 2 Shell Game)!", Color.Cyan);
            return;
        }

        if (key is "p3a3act2" or "p3shells" or "p3cups" or "shells")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse, caller.Player, overrideOrbs);
            boss.BeginPhase3VoidAtMirage(caller.Player, startAtAct2Shells: true);
            caller.Reply("Mina -> Phase 3 Attack 3 Act 2 (Shell Game / 3 Indistinguishable Minas -> Left-to-Right Crimson Strikes)!", Color.Crimson);
            return;
        }

        if (key is "p3a3r4" or "p3ambush" or "p3fake")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse, caller.Player, overrideOrbs);
            boss.BeginPhase3VoidAtMirage(caller.Player, startAtAct2Shells: true, startShellWins: 3);
            caller.Reply("Mina -> Phase 3 Attack 3 Act 2 ROUND 4 (+150% Impossible Shuffle -> 550ms Mid-Shuffle Red Cross Ambush)!", Color.OrangeRed);
            return;
        }

        if (key is "p3d1" or "p3desp" or "desp" or "gods")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3Desperate_FinalAxiom, caller.Player, overrideOrbs);
            boss.BeginPhase3Desperate(caller.Player);
            caller.Reply("Mina -> Phase 3 DESPERATE Act 1 ('THE GODS ARE WATCHING' Over-HUD -> Sapphire Role Reversal, 5 Strikes)!", Color.DeepSkyBlue);
            return;
        }

        if (key is "p3d2" or "p3cosmic" or "p3stars")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3Desperate_FinalAxiom, caller.Player, overrideOrbs);
            boss.BeginPhase3DesperateAtStage2(caller.Player, startAtWormhole: false);
            caller.Reply("Mina -> Phase 3 DESPERATE Act 2 (Black Eyes Flash -> Gargantua Star Chase -> White Glitch Portal -> 3D Wormhole)!", Color.MediumPurple);
            return;
        }

        if (key is "p3d2wormhole" or "p3wormhole" or "p3eyes")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase3Desperate_FinalAxiom, caller.Player, overrideOrbs);
            boss.BeginPhase3DesperateAtStage2(caller.Player, startAtWormhole: true);
            caller.Reply("Mina -> Phase 3 DESPERATE Act 3 Part 1 (3.0s 3D Black Eyes Wormhole -> Black Glitch Portal)!", Color.White);
            return;
        }

        if (key is "flawless" or "stagger")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase2Transition_MeditationHell, caller.Player, overrideOrbs);
            boss.TriggerFlawlessStagger(caller.Player);
            caller.Reply("Mina -> 6s Flawless Stagger (60% DMG taken) + FLAWLESS ADVANCE granted!", Color.Cyan);
            return;
        }

        if (key is "ruby" or "stars" or "gather")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.DebugWard(0, key, caller.Player);
            caller.Reply(key == "gather" ? "Mina -> Ruby constellation and safe circle" : key == "stars" ? "Mina -> Ruby fracture" : "Mina -> 15 Ruby shots", Color.Crimson);
            return;
        }

        if (key is "black" or "cone" or "eclipse" or "void" or "spin" or "collapse")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.DebugWard(1, key, caller.Player);
            caller.Reply(key is "spin" or "collapse"
                ? "Mina -> Black Rotating Safe-Cone Abyss (7s spin + Mina dashes!)"
                : "Mina -> Black Directional Safe-Cone Abyss (5x 2s cones -> rotating finale!)",
                Color.MediumPurple);
            return;
        }

        if (key is "white" or "prism" or "verdict")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.DebugWard(2, key, caller.Player);
            caller.Reply(key == "verdict" ? "Mina -> Ivory tunnel" : key == "prism" ? "Mina -> Ivory compression" : "Mina -> Blind rhythm", Color.LightCyan);
            return;
        }

        if (key is "dash" or "split")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.StartSplitBaitDashChain(caller.Player, firstWaveFeints: 2, baitPauseTicks: 60, secondWaveFeints: 2, strikesAtEnd: 1);
            caller.Reply("Mina -> 2x Feint -> 1.0s Bait Pause -> 2x Feint -> Implosion -> Palm Strike!", Color.Violet);
            return;
        }

        if (key is "feint" or "bluff")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.StartFeintChain(caller.Player, feintCount: 2, strikesAtEnd: 0);
            caller.Reply("Mina -> 2x Bluff Feint Dash (NO strike at end)!", Color.Violet);
            return;
        }

        if (key is "single" or "snap")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.StartSingleRepositionSnap(caller.Player);
            caller.Reply("Mina -> Single Sharp Snap-Dash!", Color.Violet);
            return;
        }

        if (key is "strike" or "palm")
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, caller.Player, overrideOrbs);
            boss.NPC.Center = caller.Player.Center + new Vector2(470f * (caller.Player.direction >= 0 ? 1f : -1f), -90f);
            boss.LaunchSuddenPalmStrike(caller.Player);
            caller.Reply("Mina -> 400ms warning -> Palm Strike!", Color.Crimson);
            return;
        }

        if (key is "pierce" or "impact")
        {
            Vector2 dir = new(caller.Player.direction >= 0 ? 1f : -1f, -0.15f);
            boss.TriggerThroughPierceEruption(caller.Player, dir);
            caller.Reply("Mina -> Through-Pierce Crimson Flame + Lightning preview!", Color.OrangeRed);
            return;
        }

        MinaTheWitchBoss.BossPhaseState? targetState = key switch
        {
            "intro" => MinaTheWitchBoss.BossPhaseState.IntroRitual,
            "p1" or "phase1" => MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz,
            "rush" or "p2rush" or "meditate" or "hell" or "p2t" => MinaTheWitchBoss.BossPhaseState.Phase2Transition_MeditationHell,
            "p2" or "phase2" => MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana,
            "p3" or "phase3" => MinaTheWitchBoss.BossPhaseState.Phase3_StarlightCollapse,
            "p25" or "schism" => MinaTheWitchBoss.BossPhaseState.Phase25_AxiomSchism,
            "desp" or "sampo" => MinaTheWitchBoss.BossPhaseState.Desperate_SampoCollapse,
            "apotheosis" or "apo" => MinaTheWitchBoss.BossPhaseState.Desperate_TrueAxiomApotheosis,
            "death" or "nova" => MinaTheWitchBoss.BossPhaseState.DeathSupernova,
            _ => null
        };

        if (!targetState.HasValue)
        {
            caller.Reply($"Unknown phase '{args[0]}'. {Usage}", Color.OrangeRed);
            return;
        }

        boss.DebugForcePhase(targetState.Value, caller.Player, overrideOrbs);
        caller.Reply($"MinaTheWitchBoss -> {targetState.Value} (Orbs: {boss.OrbProfile.OrbCount})", Color.Violet);
    }
}

public sealed partial class MinaTheWitchBoss
{
    internal void DebugRuby(string key, Player player) => DebugWard(0, key, player);

    public void DebugForcePhase(BossPhaseState state, Player player, int? overrideOrbs = null)
    {
        if (overrideOrbs.HasValue)
        {
            _orbProfile = MinaOrbScaleProfile.FromOrbCount(overrideOrbs.Value);
            NPC.lifeMax = (int)(Balance.BaseMaxLife * _orbProfile.HealthMultiplier);
        }

        _initialized = true;
        _covenantState = EvaluatePlayerCovenants(player);
        _meditationAnchor = player.Center + new Vector2(0f, -40f);

        _phase2Triggered = state is BossPhaseState.Phase2Transition_MeditationHell
            or BossPhaseState.Phase2_UnboundArcana
            or BossPhaseState.Phase3Transition_CosmicDescent
            or BossPhaseState.Phase3_StarlightCollapse
            or BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _phase3Triggered = state is BossPhaseState.Phase3Transition_CosmicDescent
            or BossPhaseState.Phase3_StarlightCollapse
            or BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _phase25Triggered = state is BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _desperateTriggered = state is BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _apotheosisTriggered = state is BossPhaseState.Desperate_TrueAxiomApotheosis or BossPhaseState.DeathSupernova;
        _readyToDie = false;

        NPC.life = state switch
        {
            BossPhaseState.IntroRitual or BossPhaseState.Phase1_HexWaltz => NPC.lifeMax,
            BossPhaseState.Phase2Transition_MeditationHell => Math.Max(2, (int)(NPC.lifeMax * Balance.Phase2HealthRatio)),
            BossPhaseState.Phase2_UnboundArcana => Math.Max(2, (int)(NPC.lifeMax * 0.55f)),
            BossPhaseState.Phase3Transition_CosmicDescent or BossPhaseState.Phase3_StarlightCollapse => Math.Max(2, (int)(NPC.lifeMax * Balance.Phase3HealthRatio)),
            BossPhaseState.Phase25_AxiomSchism => Math.Max(2, (int)(NPC.lifeMax * Balance.Phase25HealthRatio)),
            _ => Math.Max(1, (int)(NPC.lifeMax * Balance.DesperateHealthRatio))
        };

        TransitionTo(state);
        if (state == BossPhaseState.Phase2Transition_MeditationHell)
            BeginPhase2RushTransition(player);
        else if (state == BossPhaseState.Phase3_StarlightCollapse)
            BeginPhase3Void(player);
    }
}

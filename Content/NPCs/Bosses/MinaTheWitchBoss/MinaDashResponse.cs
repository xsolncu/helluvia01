using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaDashPlayer : ModPlayer
{
    private bool _dashing;

    public override void PostUpdate()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer) return;
        bool dashStarted = DashEdge();
        if (Player.GetModPlayer<MinaArenaPlayer>().Active) return;
        int dashSector = -1;

        if (dashStarted && !Player.dead)
        {
            var vecPlayer = Player.GetModPlayer<VectorOfPerditionPlayer>();
            if (vecPlayer.IsDashing && vecPlayer.DashDirection != Vector2.Zero)
            {
                dashSector = MinaTheWitchBoss.GetSectorFromVector(vecPlayer.DashDirection);
            }
            else
            {
                int heldSector = MinaTheWitchBoss.GetSectorFromHeldWASD(Player);
                if (heldSector >= 0)
                {
                    dashSector = heldSector;
                    if (MinaScenePass.IsPhase2RushActive)
                    {
                        Vector2 dir8 = MinaTheWitchBoss.SectorUnitVector(heldSector);
                        float spd = Math.Max(18.5f, Player.velocity.Length());
                        Player.velocity = dir8 * spd;
                    }
                }
                else if (Player.velocity.LengthSquared() > 4f)
                {
                    dashSector = MinaTheWitchBoss.GetSectorFromVector(Player.velocity);
                }
            }
        }

        if (Player.GetModPlayer<MinaCommittedPalmPlayer>().ObserveDash(dashStarted, dashSector) || !dashStarted || Player.dead)
            return;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not MinaTheWitchBoss boss) continue;
            if (boss.TryHandlePhase3TransitionDash(Player)) break;
            if (boss.TryHandlePhase3VoidDash(Player)) break;
            if (boss.TryParryPhase2Dash(Player)) break;
            if (!boss.CanCounter(Player)) continue;
            if (Main.netMode == NetmodeID.SinglePlayer) boss.StartCounter(Player);
            else
            {
                var packet = Mod.GetPacket();
                packet.Write((byte)global::helluvia01.ModPacketType.MinaDash);
                packet.Write((short)npc.whoAmI);
                packet.Send();
            }
            break;
        }
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        int index = reader.ReadInt16();
        if (index < 0 || index >= Main.maxNPCs || !Main.npc[index].active ||
            Main.npc[index].ModNPC is not MinaTheWitchBoss boss) return;
        if (Main.netMode == NetmodeID.Server)
        {
            if (sender >= 0 && sender < Main.maxPlayers && boss.CanCounter(Main.player[sender]))
                boss.StartCounter(Main.player[sender]);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
            boss.ResolveCounter(Main.LocalPlayer, reader.ReadSingle().ToRotationVector2());
    }
}

public sealed partial class MinaTheWitchBoss
{
    private const int MaxPalmGap = 300, Pursuit = 6, FollowThrough = 8;
    private int _palmAge, _counterTick, _counterTarget = -1;
    private bool CounterPursuing => _counterTarget >= 0 && _counterTick <= Pursuit;
    private ulong _starsUntil;
    internal bool RubySkyRevealed { get; private set; }
    internal bool StarsOpen => Main.GameUpdateCount < _starsUntil;
    private int _rubyIndex = -1;
    internal MinaAmuletWardOrbProjectile RubyWard
    {
        get
        {
            if (_rubyIndex < 0 || _rubyIndex >= Main.maxProjectiles) return null;
            Projectile p = Main.projectile[_rubyIndex];
            return p.active && (int)p.ai[0] == NPC.whoAmI && p.ai[1] == 0f
                ? p.ModProjectile as MinaAmuletWardOrbProjectile : null;
        }
    }

    internal void OpenStars(int index)
    {
        RubySkyRevealed = true;
        _starsUntil = Main.GameUpdateCount + 2;
        _rubyIndex = index;
    }

    private bool _waitingForRuby;
    private bool HoldForRuby()
    {
        if (!AnyWardHolding || _state == BossPhaseState.DeathSupernova)
        {
            if (_waitingForRuby)
            {
                _waitingForRuby = false;
                NPC.damage = Balance.BaseContactDamage;
                _idleSnapCooldown = 32;
                NPC.netUpdate = true;
            }
            return false;
        }
        if (!_waitingForRuby)
        {
            _waitingForRuby = true;
            ResetAttackTransientState();
            ClearTransientAttackProjectiles(includeWards: false);
            SetAnimState(MinaAnimState.Hover, forceRestart: true);
            NPC.netUpdate = true;
        }
        NPC.damage = 0;
        NPC.velocity = new Vector2(0f, 0.45f * MathF.Sin(Main.GameUpdateCount * 0.08f));
        if (WhiteWard is { WhiteFieldActive: true }) NPC.velocity = Vector2.Zero;
        NPC.rotation *= 0.72f;
        _spriteBlurIntensity *= 0.78f;
        _palmAuraIntensity *= 0.78f;
        return true;
    }

    // Сферы Триады (Красная/Чёрная/Белая) работают в 1-й фазе; 2-я фаза имеет собственный чистый пайплайн!
    internal bool CanSendRuby => _state == BossPhaseState.Phase1_HexWaltz;

    internal bool CanCounter(Player player) =>
        (_state is BossPhaseState.Phase1_HexWaltz or BossPhaseState.Desperate_SampoCollapse) &&
        !IsPhase2ChannelingAttack && !IsPhase2DuelMoveBlockingCounter &&
        !_miniMeditationActive && !StarsOpen && !AnyWardHolding && _charge == 0 && !PalmFollowupPause && _counterTarget < 0 &&
        (!_isSuddenStrikeActive || _strikeTicks > PalmPursuitTicks) &&
        player.active && !player.dead && Vector2.DistanceSquared(player.Center, NPC.Center) < 4600f * 4600f;

    internal void StartCounter(Player target)
    {
        if (_isFeintDashing) ResonantNeedlePath(_feintStartPos, NPC.Center, false);
        ResetAttackTransientState();
        _counterTarget = target.whoAmI;
        _counterTick = -PalmStarLeadTicks;
        _palmOrigin = NPC.Center;
        _strikeDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        _strikeAngle = _strikeDir.ToRotation();
        NPC.velocity = Vector2.Zero;
        NPC.damage = 0;
        NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);
        NPC.netUpdate = true;
    }

    private bool TickCounter()
    {
        Player target = Main.player[_counterTarget];
        if (!target.active || target.dead)
        {
            ResetAttackTransientState();
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
            return true;
        }
        NPC.damage = 0;
        if (_counterTick < 0)
        {
            _strikeDir = (target.Center - NPC.Center).SafeNormalize(_strikeDir);
            _strikeAngle = _strikeDir.ToRotation();
            NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
            NPC.velocity = Vector2.Zero;
            SetAnimFrameDirect(MinaAnimState.PalmStrike, _counterTick <= -ChargeTicks ? 0 : 1);
            if (++_counterTick == 0)
            {
                _palmOrigin = NPC.Center;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);
                EmitSignatureDashLaunchVfx(NPC.Center, _strikeAngle, true, suppressScreenDistort: IsPhase2FallActive);
                NPC.netUpdate = true;
            }
            return true;
        }
        _counterTick++;
        if (_counterTick == 1) _palmAge = 0;
        if (_counterTick <= Pursuit)
        {
            Vector2 delta = target.Center - NPC.Center;
            _strikeDir = delta.SafeNormalize(_strikeDir);
            _strikeAngle = _strikeDir.ToRotation();
            NPC.velocity = delta / (Pursuit - _counterTick + 1);
            if (_counterTick == Pursuit)
            {
                NPC.Center = target.Center;
                NPC.velocity = _strikeDir * 48f;
                if (Main.netMode == NetmodeID.SinglePlayer)
                    ResolveCounter(target, _strikeDir);
                else if (Main.netMode == NetmodeID.Server)
                {
                    var packet = Mod.GetPacket();
                    packet.Write((byte)global::helluvia01.ModPacketType.MinaDash);
                    packet.Write((short)NPC.whoAmI);
                    packet.Write(_strikeAngle);
                    packet.Send(target.whoAmI);
                }
            }
        }
        else NPC.velocity *= 0.79f;
        NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, _counterTick <= Pursuit ? 2 : 3);
        MovingNeedles(NPC.Center, NPC.Center + NPC.velocity, true);
        MinaRupture.Trace(_palmOrigin, NPC.Center, true);
        if (_counterTick >= Pursuit + FollowThrough)
        {
            ResonantNeedlePath(_palmOrigin, NPC.Center, true);
            NPC.velocity = Vector2.Zero;
            NPC.damage = Balance.BaseContactDamage;
            _counterTarget = -1;
            _counterTick = 0;
            SetAnimState(MinaAnimState.Hover);
            NPC.netUpdate = true;
        }
        return true;
    }

    internal void ResolveCounter(Player player, Vector2 direction)
    {
        if (player.dead || !player.active || player.creativeGodMode) return;
        bool immune = player.immune;
        int remaining = player.immuneTime;
        double damage;
        try
        {
            player.immune = false;
            damage = player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), Balance.BasePalmStrikeDamage,
                direction.X >= 0 ? 1 : -1, dodgeable: false);
        }
        finally
        {
            if (immune && !player.dead)
            {
                player.immune = true;
                player.immuneTime = Math.Max(remaining, player.immuneTime);
            }
        }
        if (damage <= 0) return;
        player.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
        ScreenPostProcessSystem.MinaImpact(false);
        TriggerThroughPierceEruption(player, direction, confirmedDashHit: true);
    }

    private void MovingNeedles(Vector2 from, Vector2 to, bool palm)
    {
        if (Main.dedServ || Vector2.DistanceSquared(from, to) < 25f) return;
        Vector2 movement = to - from;
        var palette = ResonantPalette();
        int count = Math.Clamp((int)(movement.Length() / 26f), 1, 10);
        for (int i = 0; i < count; i++)
            EffectDrawing.SpawnParallaxNeedleWave(from + movement * ((i + 0.5f) / count),
                1, 8f, palm ? 24f : 16f, palm ? palette.AmuletRuby : palette.ArcaneViolet,
                palette.HotCore, drag: 0.89f, minLife: 8, maxLife: 15,
                lengthScale: 1.22f, coneAngle: movement.ToRotation(), coneSpread: 0.08f);
    }

    internal static void NeedlePath(Vector2 from, Vector2 to, bool palm, bool orb = false, EffectDrawing.MinaBossPalette? palette = null)
    {
        if (Main.dedServ) return;
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < 8f) return;
        float angle = delta.ToRotation();
        Vector2 side = new Vector2(-delta.Y, delta.X) / length;
        int count = Math.Clamp((int)(length / (orb ? 45f : 26f)), 5, orb ? 20 : 40);
        Color glow = palette != null ? (palm ? palette.AmuletRuby : palette.ArcaneViolet) :
            palm ? new Color(248, 12, 52) : Visuals.Palette.ArcaneViolet;
        Color core = orb ? new Color(255, 125, 128) :
            palm ? (palette ?? Visuals.Palette).AmuletGold : (palette ?? Visuals.Palette).HotCore;
        for (int i = 0; i < count; i++)
        {
            Vector2 position = from + delta * ((i + 0.5f) / count) + side * Main.rand.NextFloat(-7f, 7f);
            EffectDrawing.SpawnParallaxNeedleWave(position, 1, 7f, palm ? 24f : 18f,
                glow, core, drag: 0.88f, minLife: 9, maxLife: 18, lengthScale: palm ? 1.3f : 0.9f,
                coneAngle: angle, coneSpread: 0.13f);
        }
        EffectDrawing.SpawnParallaxNeedleWave(to, orb ? 14 : palm ? 36 : 23, 12f, palm ? 42f : 32f,
            glow, core, drag: 0.85f, minLife: 12, maxLife: 23, lengthScale: 1.3f,
            coneAngle: angle, coneSpread: 1.12f);
        EffectDrawing.SpawnParallaxNeedleWave(to, orb ? 4 : 9, 21f, 49f, core, Color.White,
            drag: 0.91f, minLife: 7, maxLife: 14, lengthScale: 1.55f, coneAngle: angle, coneSpread: 0.29f);
    }
}

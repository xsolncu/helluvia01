#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class MarionetteOfThePaleHandPlayer : ModPlayer
    {
        private bool _wasDetached;
        private bool _isDetached;
        private bool _wasInUi;
        private int _reattachGraceTicks;
        private float _wallCrushPressure;
        private float _stringTension;
        private float _strainHpAccumulator;
        private Vector2 _anchorWorldPos;

        public bool IsSuspendedInUi => HasPerk && _wasInUi;
        public bool IsTethered => HasPerk && !_isDetached && !_wasInUi;
        public float StringTension => _stringTension;
        public float WallCrushPressure => _wallCrushPressure;
        public Vector2 AnchorWorldPos => _anchorWorldPos;

        private bool CheckUiInteraction()
        {
            return Main.playerInventory
                || Player.chest != -1
                || Player.talkNPC != -1
                || !string.IsNullOrEmpty(Main.npcChatText)
                || Main.ingameOptionsWindow
                || Main.mapFullscreen
                || Main.editSign
                || Main.editChest;
        }

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(MarionetteOfThePaleHandPerk)) > 0;

        public override void ResetEffects()
        {
            if (_reattachGraceTicks > 0)
                _reattachGraceTicks--;

            if (!HasPerk)
            {
                _wasDetached = false;
                _isDetached = false;
                _reattachGraceTicks = 0;
                _wallCrushPressure = 0f;
                _stringTension = 0f;
                _strainHpAccumulator = 0f;
            }
        }

        private bool IsMenuOpen()
        {
            return Main.playerInventory
                || Player.chest != -1
                || Player.talkNPC != -1
                || !string.IsNullOrEmpty(Main.npcChatText)
                || Main.ingameOptionsWindow
                || Main.mapFullscreen
                || Main.editSign
                || Main.editChest;
        }

        public override void SetControls()
        {
            if (!HasPerk || Player.dead || !Player.active || Player.whoAmI != Main.myPlayer)
                return;

            // Полная блокировка ручного передвижения, прыжков, рывков и крюков при открытом меню/ESC
            if (IsMenuOpen())
            {
                Player.controlLeft = false;
                Player.controlRight = false;
                Player.controlUp = false;
                Player.controlDown = false;
                Player.controlJump = false;
                Player.controlHook = false;
                Player.controlMount = false;
                Player.dashDelay = 2;
            }
        }

        public override void PreUpdateMovement()
        {
            if (!HasPerk || Player.dead || !Player.active)
                return;

            if (Player.whoAmI != Main.myPlayer)
                return;

            // 1. При открытом меню кукла намертво замирает в воздухе: нити не рвутся, но и бегать через WASD нельзя
            if (IsMenuOpen())
            {
                _wasInUi = true;
                _isDetached = false;
                _anchorWorldPos = Player.Center;
                _wallCrushPressure = 0f;
                _stringTension = 0f;
                _strainHpAccumulator = 0f;

                Player.gravity = 0f;
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.maxFallSpeed = 0f;
                Player.velocity = Vector2.Zero;
                Player.RemoveAllGrapplingHooks();
                return;
            }

            // Если только что закрыли меню — даём безопасное окно возврата к курсору без урона за дистанцию
            if (_wasInUi)
            {
                _wasInUi = false;
                _reattachGraceTicks = Math.Max(_reattachGraceTicks, MarionetteOfThePaleHandPerk.ReattachGraceTicks);
            }

            _anchorWorldPos = Main.MouseWorld;

            bool holdingSpace = Player.controlJump;
            bool hasFlightCharge = Player.wingTime > 0.5f || Player.rocketTime > 0;

            if (holdingSpace && hasFlightCharge)
            {
                _isDetached = true;
                _wasDetached = true;
                _wallCrushPressure = Math.Max(0f, _wallCrushPressure - MarionetteOfThePaleHandPerk.WallCrushDecayRate / 60f);
                _stringTension = MathHelper.Lerp(_stringTension, 0f, 0.25f);

                float extraDrain = Math.Max(0f, MarionetteOfThePaleHandPerk.WingDrainMultiplier - 1f);
                if (Player.wingTime > 0f)
                    Player.wingTime = Math.Max(0f, Player.wingTime - extraDrain);

                return;
            }

            // Момент отпускания Пробела: персонаж с рывком присасывается обратно к курсору
            if (_wasDetached)
            {
                _wasDetached = false;
                _isDetached = false;
                _reattachGraceTicks = MarionetteOfThePaleHandPerk.ReattachGraceTicks;
                TriggerSnapReattachSlash(Player.Center, _anchorWorldPos);
            }

            _isDetached = false;

            Player.gravity = 0f;
            Player.fallStart = (int)(Player.position.Y / 16f);
            Player.maxFallSpeed = 0f;

            Vector2 toCursor = _anchorWorldPos - Player.Center;
            float dist = toCursor.Length();

            float maxSpeed = _reattachGraceTicks > 0
                ? MarionetteOfThePaleHandPerk.ReattachSnapSpeedPx
                : MarionetteOfThePaleHandPerk.PullMaxSpeedPx;

            Vector2 targetVelocity = Vector2.Zero;
            if (dist > 3f)
            {
                float speedScale = MathHelper.Clamp(dist / 28f, 0.15f, 1f);
                float desiredSpeed = Math.Min(maxSpeed * speedScale, dist * MarionetteOfThePaleHandPerk.PullResponsiveness);
                targetVelocity = (toCursor / dist) * desiredSpeed;
            }

            float accelLerp = _reattachGraceTicks > 0 ? 0.35f : MarionetteOfThePaleHandPerk.PullAccelerationLerp;
            Vector2 nextVelocity = Vector2.Lerp(Player.velocity, targetVelocity, accelLerp);

            Vector2 allowedStep = Collision.TileCollision(
                Player.position,
                nextVelocity,
                Player.width,
                Player.height,
                fallThrough: true,
                fall2: true,
                gravDir: 1
            );

            Player.velocity = allowedStep;

            // 1. Расчёт перетяжки от резкого рывка курсором
            float stretchRatio = 0f;
            if (_reattachGraceTicks <= 0 && dist > MarionetteOfThePaleHandPerk.SafeStringLengthPx)
            {
                stretchRatio = MathHelper.Clamp(
                    (dist - MarionetteOfThePaleHandPerk.SafeStringLengthPx)
                    / Math.Max(1f, MarionetteOfThePaleHandPerk.MaxStringLengthPx - MarionetteOfThePaleHandPerk.SafeStringLengthPx),
                    0f,
                    1f
                );
            }

            // 2. Расчёт вдавливания в стену
            float desiredLen = nextVelocity.Length();
            float allowedLen = allowedStep.Length();
            bool blockedByTile = desiredLen > 2.5f && allowedLen < desiredLen * 0.45f;
            bool lineBlocked = dist > MarionetteOfThePaleHandPerk.WallCrushMinCursorDistPx
                && !Collision.CanHitLine(Player.Center, 4, 4, _anchorWorldPos, 4, 4);

            if (blockedByTile || (lineBlocked && dist > MarionetteOfThePaleHandPerk.SafeStringLengthPx * 0.75f))
            {
                _wallCrushPressure = Math.Min(1f, _wallCrushPressure + MarionetteOfThePaleHandPerk.WallCrushBuildRate / 60f);
            }
            else
            {
                _wallCrushPressure = Math.Max(0f, _wallCrushPressure - MarionetteOfThePaleHandPerk.WallCrushDecayRate / 60f);
            }

            _stringTension = Math.Max(stretchRatio, _wallCrushPressure);
            ApplyStringStrainDamage(stretchRatio, _wallCrushPressure);
        }

        private void ApplyStringStrainDamage(float stretchRatio, float crushRatio)
        {
            if (_stringTension <= 0.01f)
            {
                _strainHpAccumulator = 0f;
                return;
            }

            float stretchDps = stretchRatio > 0.01f
                ? MathHelper.Lerp(MarionetteOfThePaleHandPerk.MinStretchDrainPerSec, MarionetteOfThePaleHandPerk.MaxStretchDrainPerSec, stretchRatio)
                : 0f;

            float crushDps = crushRatio > 0.05f
                ? MarionetteOfThePaleHandPerk.MaxWallCrushDrainPerSec * MathF.Pow(crushRatio, 1.25f)
                : 0f;

            float totalDps = Math.Max(stretchDps, crushDps);
            _strainHpAccumulator += totalDps / 60f;

            if (!Main.dedServ)
            {
                // Визуальные эффекты агонии: фонтаны крови из конечностей и искажение экрана
                if (Main.rand.NextFloat() < 0.25f + 0.65f * _stringTension)
                {
                    ParticleSystem.Spawn(
                        ParticlePresets.CrimsonNeedle,
                        Player.MountedCenter + Main.rand.NextVector2Circular(14f, 20f),
                        Main.rand.NextVector2Circular(6f, 6f),
                        scaleMult: MathHelper.Lerp(0.85f, 1.45f, _stringTension),
                        lifetimeOverride: 14
                    );
                }

                if (_stringTension > 0.35f)
                {
                    ScreenPostProcessSystem.TriggerEdgeDepth(
                        Player.MountedCenter,
                        strength: _stringTension * 0.48f,
                        radius: 1.22f,
                        decay: 0.22f
                    );
                    ScreenPostProcessSystem.RequestFocusWarp(
                        Player.MountedCenter,
                        strength: _stringTension * 0.65f,
                        powerScale: 0.16f,
                        maxRadius: 0.30f,
                        chroma: _stringTension * 0.45f
                    );
                }
            }

            if (_strainHpAccumulator >= 1f)
            {
                int dmg = (int)_strainHpAccumulator;
                _strainHpAccumulator -= dmg;

                if (Player.statLife > dmg)
                {
                    Player.statLife -= dmg;
                    if (Main.GameUpdateCount % 12 == 0 && !Main.dedServ)
                    {
                        CombatText.NewText(Player.Hitbox, new Color(245, 35, 65), dmg, dramatic: false);
                        SoundEngine.PlaySound(SoundID.NPCHit1 with { Pitch = 0.35f, Volume = 0.55f }, Player.Center);
                    }
                }
                else
                {
                    // Фатальный исход: нити разрывают персонажа или впечатывают в стену
                    string deathKey = crushRatio >= stretchRatio
                        ? $"{Player.name} was crushed into the stone by the Pale Hand's strings."
                        : $"{Player.name} was torn limb from limb by the Pale Hand's strings.";

                    if (!Main.dedServ)
                    {
                        ScreenPostProcessSystem.TriggerImpactFrame(Player.MountedCenter, ticks: 5, withDesaturate: true);
                        ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, Player.MountedCenter, 28, 8f, 24f, 1.1f, 1.6f);
                        SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -0.2f, Volume = 0.95f }, Player.Center);
                    }

                    Player.KillMe(
                        PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(deathKey)),
                        dmg + 10,
                        0
                    );
                }
            }
        }

        private void TriggerSnapReattachSlash(Vector2 fromWorld, Vector2 toWorld)
        {
            if (Main.dedServ)
                return;

            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.72f }, fromWorld);

            int steps = 10;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(fromWorld, toWorld, i / (float)steps);
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    p + Main.rand.NextVector2Circular(10f, 10f),
                    Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: 1.15f,
                    lifetimeOverride: 14
                );
            }

            // Наносим урон всем врагам вдоль линии рывка при отпускании Пробела
            int slashDamage = (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(MarionetteOfThePaleHandPerk.SnapSlashBaseDamage);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
                    continue;

                float collisionPoint = 0f;
                if (Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), fromWorld, toWorld, 36f, ref collisionPoint))
                {
                    npc.SimpleStrikeNPC(slashDamage, 0, crit: Main.rand.NextBool(3), noPlayerInteraction: false);
                }
            }
        }
    }

    public sealed class MarionetteStringsVisualSystem : ModSystem
    {
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int cursorIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Cursor"));
            if (cursorIndex == -1)
                cursorIndex = layers.Count;

            layers.Insert(cursorIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Marionette Pale Hand Strings",
                delegate
                {
                    Player player = Main.LocalPlayer;
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out MarionetteOfThePaleHandPlayer mp)
                        && mp.HasPerk)
                    {
                        DrawMarionetteStrings(Main.spriteBatch, player, mp);
                    }
                    return true;
                },
                InterfaceScaleType.UI
            ));
        }

        private static void DrawMarionetteStrings(SpriteBatch sb, Player player, MarionetteOfThePaleHandPlayer mp)
        {
            if (mp.IsSuspendedInUi) return;
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;

            Matrix zoomToUi = Main.GameViewMatrix.ZoomMatrix;
            Vector2 cursorUi = Vector2.Transform(mp.AnchorWorldPos - Main.screenPosition, zoomToUi) / Main.UIScale;
            Vector2 playerCenterUi = Vector2.Transform(player.MountedCenter - Main.screenPosition, zoomToUi) / Main.UIScale;

            float tension = mp.StringTension;
            bool detached = !mp.IsTethered;
            float time = Main.GlobalTimeWrappedHourly;

            // Цвет нитей меняется от бледно-серебряного с багровым отливом до раскалённого алого при натяжении
            Color stringGlow = detached
                ? new Color(110, 30, 45) * 0.35f
                : Color.Lerp(new Color(225, 195, 205), new Color(255, 25, 55), tension);
            Color stringCore = detached
                ? new Color(160, 120, 130) * 0.30f
                : Color.Lerp(new Color(255, 240, 245), Color.White, 0.5f + 0.5f * tension);

            // 1. Вертикальные нити, уходящие вверх в темноту (к невидимой Бледной Длани)
            Vector2 crossLeft = cursorUi + new Vector2(-22f, -14f);
            Vector2 crossRight = cursorUi + new Vector2(22f, -14f);
            DrawTautLine(sb, ribbon, crossLeft, crossLeft + new Vector2(-10f, -260f), 2.4f, stringGlow, stringCore, 0.45f);
            DrawTautLine(sb, ribbon, crossRight, crossRight + new Vector2(10f, -260f), 2.4f, stringGlow, stringCore, 0.45f);

            // Крестовина ваги (контроллера марионетки) в точке курсора
            DrawTautLine(sb, diamond, crossLeft, crossRight, 5.5f, new Color(180, 16, 40), Color.White, detached ? 0.35f : 0.90f);

            if (detached)
                return;

            // 2. 4 нити от крестовины курсора к голове, рукам и ногам персонажа
            Vector2[] limbAnchors =
            {
                playerCenterUi + new Vector2(0f, -16f),   // Голова
                playerCenterUi + new Vector2(-12f, -2f),   // Левая рука
                playerCenterUi + new Vector2(12f, -2f),    // Правая рука
                playerCenterUi + new Vector2(0f, 16f)      // Ноги
            };

            Vector2[] crossAnchors =
            {
                cursorUi + new Vector2(0f, -14f),
                crossLeft,
                crossRight,
                cursorUi + new Vector2(0f, -10f)
            };

            float jitterAmp = tension * 5.5f;
            float thickness = MathHelper.Lerp(2.6f, 5.2f, tension);

            for (int i = 0; i < limbAnchors.Length; i++)
            {
                Vector2 jitter = jitterAmp > 0.05f
                    ? new Vector2(MathF.Sin(time * 55f + i * 2.1f), MathF.Cos(time * 48f + i * 1.7f)) * jitterAmp
                    : Vector2.Zero;

                DrawTautLine(
                    sb,
                    ribbon,
                    crossAnchors[i],
                    limbAnchors[i] + jitter,
                    thickness,
                    stringGlow,
                    stringCore,
                    0.85f + 0.15f * tension
                );
            }

            // Вспышка напряжения на теле персонажа, если нити рвут его или вжимают в стену
            if (tension > 0.15f)
            {
                sb.Draw(
                    bloom, playerCenterUi, null,
                    EffectDrawing.Emission(new Color(240, 20, 50), tension * 0.55f),
                    0f, bloom.Size() * 0.5f,
                    (65f + 85f * tension) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }
        }

        private static void DrawTautLine(
            SpriteBatch sb,
            Texture2D tex,
            Vector2 start,
            Vector2 end,
            float thickness,
            Color glowColor,
            Color coreColor,
            float opacity)
        {
            Vector2 diff = end - start;
            float len = diff.Length();
            if (len < 1f)
                return;

            float rot = diff.ToRotation();
            Vector2 mid = (start + end) * 0.5f;
            Vector2 origin = tex.Size() * 0.5f;

            sb.Draw(
                tex, mid, null,
                EffectDrawing.Emission(glowColor, opacity),
                rot, origin,
                new Vector2(len / tex.Width, (thickness * 2.1f) / tex.Height),
                SpriteEffects.None, 0f
            );

            sb.Draw(
                tex, mid, null,
                EffectDrawing.Emission(coreColor, opacity),
                rot, origin,
                new Vector2(len / tex.Width, (thickness * 0.75f) / tex.Height),
                SpriteEffects.None, 0f
            );
        }
    }
}
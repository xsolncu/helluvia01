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
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TunnelOfZealotryPerk : PerkDefinition
    {
        public const int MaxChargeTicks = 240;             // 4.0 секунды непрерывной атаки до максимума
        public const float MaxDamageMultiplier = 1.58f;    // +58% итогового урона на максимуме
        public const float MaxAttackSpeedMultiplier = 1.30f; // +30% скорости атаки на максимуме
        public const float TurnaroundPenaltyThreshold = 0.25f;
        public const float TurnaroundBloodPriceRatio = 0.06f; // 6% текущего HP при развороте (2% при Blinding Rapture)
        public const int DirectionFlipGraceTicks = 10;     // Защита от случайного пересечения курсором центра игрока

        public override string DisplayName => "Tunnel of Zealotry";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Continuously attacking in one direction builds Zealotry over 4s, scaling up to 1.58x damage and 1.30x attack speed"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Crushes the viewport into a violent fisheye tunnel as Zealotry rises",
            "Turning around above 25% Zealotry shatters all stacks and exacts 6% of current life"
        };

        public override string FlavorQuote => "\"Look neither left nor back; doubt is paid in torn arteries.\"";

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out TunnelOfZealotryPlayer zp))
                return ScreenDistortionProfile.None;

            float ratio = zp.ChargeRatio;
            if (ratio <= 0.01f)
                return ScreenDistortionProfile.None;

            return new ScreenDistortionProfile(
                Desaturate: 0.22f * ratio,
                FocusWarp: 0.44f * ratio,
                Fisheye: 0.36f * ratio,
                BlindspotIntensity: 0.42f * ratio,
                EdgeDepth: 0.54f * ratio
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 36 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.55f, radius: 0.85f, decay: 0.12f);
        }

        public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
        {
            if (!player.TryGetModPlayer(out TunnelOfZealotryPlayer zp) || zp.ChargeRatio <= 0f)
                return 1f;

            float speedMult = 1f + (MaxAttackSpeedMultiplier - 1f) * zp.ChargeRatio * stacks;
            float rawUseMult = 1f / speedMult;

            if (item.useTime > 0)
            {
                float minSafeMult = 2f / item.useTime;
                return Math.Max(rawUseMult, Math.Min(1f, minSafeMult));
            }

            return rawUseMult;
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (!player.TryGetModPlayer(out TunnelOfZealotryPlayer zp) || zp.ChargeRatio <= 0f)
                return;

            float bonus = (MaxDamageMultiplier - 1f) * zp.ChargeRatio * stacks;
            damage *= 1f + bonus;
        }
    }

    public sealed class TunnelOfZealotryPlayer : ModPlayer
    {
        private float _chargeTicks;
        private int _lockedDirection;
        private int _oppositeDirTicks;
        private int _graceAfterStopTicks;

        public float ChargeRatio =>
            Math.Clamp(_chargeTicks / TunnelOfZealotryPerk.MaxChargeTicks, 0f, 1f);

        public int LockedDirection => _lockedDirection;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(TunnelOfZealotryPerk)) > 0;

        public override void ResetEffects()
        {
            if (!HasPerk)
            {
                _chargeTicks = 0f;
                _lockedDirection = 0;
                _oppositeDirTicks = 0;
                _graceAfterStopTicks = 0;
            }
        }

        public override void PostUpdate()
        {
            if (!HasPerk)
                return;

            bool hasHereticCovenant = Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.HasHereticCovenant<BlindingRaptureCovenant>();
            bool closeEnemy = hasHereticCovenant
                && Player.TryGetModPlayer(out CataractOfGracePlayer cat)
                && cat.IsInnerRangeActive;

            bool isAttacking = Player.itemAnimation > 0 || Player.channel;

            if (isAttacking)
            {
                if (_lockedDirection == 0 || _chargeTicks <= 1f)
                    _lockedDirection = Player.direction;

                if (Player.direction != _lockedDirection)
                {
                    _oppositeDirTicks++;
                    if (_oppositeDirTicks >= TunnelOfZealotryPerk.DirectionFlipGraceTicks)
                    {
                        TriggerTurnaroundPenalty(closeEnemy);
                        _lockedDirection = Player.direction;
                        _oppositeDirTicks = 0;
                    }
                }
                else
                {
                    _oppositeDirTicks = 0;
                    float chargeRate = closeEnemy ? 1.5f : 1.0f;
                    _chargeTicks = Math.Min(TunnelOfZealotryPerk.MaxChargeTicks, _chargeTicks + chargeRate);
                    _graceAfterStopTicks = closeEnemy ? 45 : 15;
                }
            }
            else
            {
                _oppositeDirTicks = 0;
                if (_graceAfterStopTicks > 0)
                {
                    _graceAfterStopTicks--;
                }
                else if (_chargeTicks > 0f)
                {
                    _chargeTicks = Math.Max(0f, _chargeTicks - 2.2f);
                    if (_chargeTicks <= 0f)
                        _lockedDirection = 0;
                }
            }

            if (!Main.dedServ && ChargeRatio > 0.25f && Main.rand.NextBool(3))
            {
                int dir = _lockedDirection != 0 ? _lockedDirection : Player.direction;
                Vector2 spawnPos = Player.Center + Main.rand.NextVector2Circular(22f, 28f);
                Vector2 vel = new(dir * (2.5f + 3.5f * ChargeRatio), Main.rand.NextFloat(-0.6f, 0.6f));
                Dust d = Dust.NewDustPerfect(spawnPos, DustID.CrimsonTorch, vel, Alpha: 90, Scale: 0.95f + 0.35f * ChargeRatio);
                d.noGravity = true;
            }
        }

        private void TriggerTurnaroundPenalty(bool mercifulCloseRange)
        {
            float ratio = ChargeRatio;
            if (ratio >= TunnelOfZealotryPerk.TurnaroundPenaltyThreshold)
            {
                float hpRatio = mercifulCloseRange ? 0.02f : TunnelOfZealotryPerk.TurnaroundBloodPriceRatio;
                int bloodPrice = Math.Max(1, (int)MathF.Round(Player.statLife * hpRatio));

                if (Player.statLife > 1)
                {
                    int actualLoss = Math.Min(Player.statLife - 1, bloodPrice);
                    Player.statLife -= actualLoss;

                    if (!Main.dedServ)
                    {
                        CombatText.NewText(Player.Hitbox, new Color(235, 32, 68), actualLoss, dramatic: true);
                        SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.25f, Volume = 0.75f }, Player.Center);

                        if (Main.myPlayer == Player.whoAmI)
                            ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: 0.55f, radius: 0.80f, decay: 0.16f);

                        for (int i = 0; i < 14; i++)
                        {
                            Vector2 vel = Main.rand.NextVector2Circular(5.0f, 5.0f);
                            Dust d = Dust.NewDustPerfect(Player.Center, DustID.Blood, vel, Alpha: 60, Scale: 1.25f);
                            d.noGravity = false;
                        }
                    }

                    if (Main.netMode == NetmodeID.MultiplayerClient && Main.myPlayer == Player.whoAmI)
                        NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
                }
            }

            // При Вознесении вблизи врага срезаем только половину зарядов вместо полного обнуления
            _chargeTicks = mercifulCloseRange ? (_chargeTicks * 0.5f) : 0f;
            _graceAfterStopTicks = 0;
        }
    }

    /// <summary>
    /// Отрисовывает конус взгляда Вознесения Blinding Rapture в зафиксированном направлении фанатизма.
    /// </summary>
    public sealed class BlindingRaptureSightlineLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            if (drawInfo.shadow != 0f)
                return false;

            Player player = drawInfo.drawPlayer;
            if (!player.TryGetModPlayer(out PerkPlayer pp) || !pp.HasHereticCovenant<BlindingRaptureCovenant>())
            return false;

            return player.TryGetModPlayer(out TunnelOfZealotryPlayer zp) && zp.ChargeRatio > 0.08f;
        }

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            var zp = player.GetModPlayer<TunnelOfZealotryPlayer>();
            float ratio = zp.ChargeRatio;
            bool overdrive = BlindingRaptureCovenant.IsRaptureOverdriveActive(player);

            int dir = zp.LockedDirection != 0 ? zp.LockedDirection : player.direction;
            float baseAngle = dir > 0 ? 0f : MathHelper.Pi;
            float time = Main.GlobalTimeWrappedHourly;

            Texture2D needleTex = EffectDrawing.ElongatedNeedleRay;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 needleOrigin = new(0f, needleTex.Height * 0.5f);
            Vector2 bloomOrigin = bloom.Size() * 0.5f;

            Vector2 eyeScreen = player.MountedCenter + new Vector2(4f * dir, -10f) - Main.screenPosition;
            Color outerCol = overdrive ? new Color(255, 185, 45) : new Color(220, 28, 64);
            Color coreCol = overdrive ? new Color(255, 248, 200) : new Color(255, 145, 165);

            float beamLen = (110f + 190f * ratio) * (overdrive ? 1.18f : 1.0f);
            float spread = MathHelper.Lerp(0.32f, 0.09f, ratio);
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 18f);

            drawInfo.DrawDataCache.Add(new DrawData(
                bloom, eyeScreen, null, EffectDrawing.Emission(outerCol, 0.55f * ratio),
                0f, bloomOrigin, (24f + 14f * ratio) / bloom.Width, SpriteEffects.None, 0
            ));

            for (int side = -1; side <= 1; side += 2)
            {
                float rayAngle = baseAngle + side * spread;
                drawInfo.DrawDataCache.Add(new DrawData(
                    needleTex, eyeScreen, null, EffectDrawing.Emission(outerCol, 0.42f * ratio * pulse),
                    rayAngle, needleOrigin, new Vector2(beamLen / needleTex.Width, 6.5f / needleTex.Height), SpriteEffects.None, 0
                ));
                drawInfo.DrawDataCache.Add(new DrawData(
                    needleTex, eyeScreen, null, EffectDrawing.Emission(coreCol, 0.52f * ratio * pulse),
                    rayAngle, needleOrigin, new Vector2((beamLen * 0.82f) / needleTex.Width, 2.2f / needleTex.Height), SpriteEffects.None, 0
                ));
            }
        }
    }
}
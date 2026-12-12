#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Items;

namespace helluvia01.Content.Mechanics
{
    public class RecoilPlayer : ModPlayer
    {
        private WeaponFireProfile? activeProfile;
        private Vector2 aim = Vector2.UnitX;
        private float frontKickProgress;
        private float backKickProgress;
        private bool nextShotBackHand;
        private int slot;

        // Плавный переход между боевой стойкой (1f) и позой покоя (0f)
        private float combatBlend;
        private int returnHoldTicks;
        private float lastAimLocalAngle;

        public override void PostUpdate()
        {
            if (!Player.active || Player.dead || Player.noItems || Player.CCed)
            {
                ResetState();
                return;
            }

            if (Player.HeldItem?.ModItem is not ICustomFireWeapon { FireProfile.GripOffset: not null } weapon)
            {
                ResetState();
                return;
            }

            if (activeProfile != weapon.FireProfile || slot != Player.selectedItem)
            {
                activeProfile = weapon.FireProfile;
                slot = Player.selectedItem;
                frontKickProgress = 0f;
                backKickProgress = 0f;
                combatBlend = 0f;
                returnHoldTicks = 0;
            }

            DeadeyePlayer? dp = Player.TryGetModPlayer(out DeadeyePlayer deadeye) ? deadeye : null;
            bool isDeadeyeCombat = dp != null && (dp.IsAiming || dp.IsFiring || dp.IsTaunting || dp.IsGunSpinning);
            bool isShooting = Player.ItemAnimationActive || isDeadeyeCombat;

            if (isShooting)
            {
                // Берём направление прицеливания из угла Terraria, только если не было свежего импульса Start()
                if (returnHoldTicks <= 0 || isDeadeyeCombat)
                {
                    float baseRotation = Player.itemRotation;
                    if (Player.direction == -1)
                        baseRotation += MathHelper.Pi;
                    aim = baseRotation.ToRotationVector2();
                }

                int side = aim.X == 0f ? Player.direction : (aim.X < 0f ? -1 : 1);
                float worldAim = aim.ToRotation();
                lastAimLocalAngle = side < 0 ? MathHelper.WrapAngle(MathHelper.Pi - worldAim) : MathHelper.WrapAngle(worldAim);

                combatBlend = 1f;
                returnHoldTicks = Math.Max(returnHoldTicks, 14);
                UpdateWeaponPose();
            }
            else if (combatBlend > 0.001f)
            {
                // Плавное опускание стволов обратно в положение idle
                if (returnHoldTicks > 0)
                    returnHoldTicks--;

                float returnSpeed = activeProfile.AlwaysDrawInHand ? 0.13f : 0.25f;
                combatBlend = Math.Max(0f, combatBlend - returnSpeed);
                UpdateWeaponPose();

                if (combatBlend <= 0.001f)
                {
                    combatBlend = 0f;
                    frontKickProgress = 0f;
                    backKickProgress = 0f;
                }
            }
            else
            {
                frontKickProgress = 0f;
                backKickProgress = 0f;
            }
        }

        internal void Start(Vector2 direction)
        {
            if (Player.dead || Player.HeldItem?.ModItem is not ICustomFireWeapon weapon)
            {
                frontKickProgress = 0f;
                backKickProgress = 0f;
                return;
            }

            activeProfile = weapon.FireProfile;
            slot = Player.selectedItem;
            aim = direction;

            int side = aim.X == 0f ? Player.direction : (aim.X < 0f ? -1 : 1);
            float worldAim = aim.ToRotation();
            lastAimLocalAngle = side < 0 ? MathHelper.WrapAngle(MathHelper.Pi - worldAim) : MathHelper.WrapAngle(worldAim);

            combatBlend = 1f;
            returnHoldTicks = Math.Max(16, activeProfile.RecoilReturnTicks + 6);

            if (activeProfile.DualWieldInHand)
            {
                if (nextShotBackHand)
                    backKickProgress = MathHelper.Clamp(backKickProgress + 0.72f, 0f, 1f);
                else
                    frontKickProgress = MathHelper.Clamp(frontKickProgress + 0.72f, 0f, 1f);

                nextShotBackHand = !nextShotBackHand;
            }
            else
            {
                frontKickProgress = MathHelper.Clamp(frontKickProgress + 0.65f, 0f, 1f);
            }
        }

        internal bool HasCustomDraw =>
            activeProfile?.GripOffset != null &&
            Player.active && !Player.dead && !Player.noItems && !Player.CCed &&
            Player.selectedItem == slot &&
            Player.HeldItem?.ModItem is ICustomFireWeapon weapon &&
            weapon.FireProfile == activeProfile &&
            (Player.ItemAnimationActive || combatBlend > 0.001f);

        private void UpdateWeaponPose()
        {
            if (activeProfile == null)
                return;

            float decayPerTick = 1f / Math.Max(1, activeProfile.RecoilReturnTicks);
            if (frontKickProgress > 0f)
                frontKickProgress = Math.Max(0f, frontKickProgress - decayPerTick);
            if (backKickProgress > 0f)
                backKickProgress = Math.Max(0f, backKickProgress - decayPerTick);

            int dir = Player.direction;
            GetPose(isBackHand: false, out _, out float frontAngle, out _);
            float frontArmRot = dir < 0 ? frontAngle + MathHelper.PiOver2 : frontAngle - MathHelper.PiOver2;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot);

            if (activeProfile.DualWieldInHand)
            {
                GetPose(isBackHand: true, out _, out float backAngle, out _);
                float backArmRot = dir < 0 ? backAngle + MathHelper.PiOver2 : backAngle - MathHelper.PiOver2;
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot);
            }
            else
            {
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
            }
        }

        private void ResetState()
        {
            frontKickProgress = 0f;
            backKickProgress = 0f;
            combatBlend = 0f;
            returnHoldTicks = 0;
            activeProfile = null;
        }

        public override void UpdateDead() => ResetState();

        public override void HideDrawLayers(PlayerDrawSet drawInfo)
        {
            if (HasCustomDraw)
                PlayerDrawLayers.HeldItem.Hide();
        }

        internal void GetPose(bool isBackHand, out Vector2 grip, out float angle, out bool flip)
        {
            WeaponFireProfile profile = activeProfile!;
            float rawKick = isBackHand ? backKickProgress : frontKickProgress;
            float kick = rawKick * (2f - rawKick);

            int dir = Player.direction;
            float orientation = dir * Player.gravDir;

            // Плавная S-кривая (SmoothStep) для естественного опускания рук в idle
            float smoothBlend = combatBlend * combatBlend * (3f - 2f * combatBlend);

            float targetIdleLocal = profile.IdleHoldAngle + (isBackHand ? 0.14f : -0.12f);
            float blendedLocalAngle = MathHelper.Lerp(targetIdleLocal, lastAimLocalAngle, smoothBlend);
            float baseWorldAngle = dir < 0 ? MathHelper.Pi - blendedLocalAngle : blendedLocalAngle;

            angle = baseWorldAngle - orientation * profile.RecoilKickAngle * kick;

            Vector2 baseCenter = Player.RotatedRelativePoint(Player.MountedCenter);
            Vector2 aimDir = baseWorldAngle.ToRotationVector2();

            if (isBackHand)
            {
                Vector2 combatOffset = aimDir * 5f - new Vector2(-aimDir.Y, aimDir.X) * (3.5f * orientation);
                Vector2 idleOffset = new(4f * dir, -2f * Player.gravDir);
                baseCenter += Vector2.Lerp(idleOffset, combatOffset, smoothBlend);
            }

            Vector2 idleShift = new(profile.IdleHandOffset.X * dir, profile.IdleHandOffset.Y * Player.gravDir);
            baseCenter += idleShift * (1f - smoothBlend);

            grip = baseCenter
                - aimDir * (profile.RecoilKickPixels * kick)
                - Vector2.UnitY * (Player.gravDir * profile.RecoilLiftPixels * kick);

            flip = orientation < 0f;
        }

        internal WeaponFireProfile? ActiveProfile => activeProfile;
    }

    public sealed class CustomWeaponBackDrawLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() =>
            new BeforeParent(PlayerDrawLayers.ArmOverItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            if (DeadeyePlayer.IsDrawingShadow || drawInfo.shadow != 0f || drawInfo.drawPlayer.invis)
                return false;

            RecoilPlayer recoil = drawInfo.drawPlayer.GetModPlayer<RecoilPlayer>();
            return recoil.HasCustomDraw && (recoil.ActiveProfile?.DualWieldInHand ?? false);
        }

        protected override void Draw(ref PlayerDrawSet drawInfo) =>
            CustomWeaponDrawHelper.DrawCombatGun(ref drawInfo, isBackHand: true);
    }

    public sealed class CustomWeaponDrawLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() =>
            new Between(PlayerDrawLayers.SolarShield, PlayerDrawLayers.ArmOverItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            !DeadeyePlayer.IsDrawingShadow &&
            drawInfo.shadow == 0f &&
            !drawInfo.drawPlayer.invis &&
            drawInfo.drawPlayer.GetModPlayer<RecoilPlayer>().HasCustomDraw;

        protected override void Draw(ref PlayerDrawSet drawInfo) =>
            CustomWeaponDrawHelper.DrawCombatGun(ref drawInfo, isBackHand: false);
    }

    internal static class CustomWeaponDrawHelper
    {
        public static void DrawCombatGun(ref PlayerDrawSet drawInfo, bool isBackHand)
        {
            Player player = drawInfo.drawPlayer;
            RecoilPlayer recoil = player.GetModPlayer<RecoilPlayer>();
            WeaponFireProfile? profile = recoil.ActiveProfile;
            if (profile == null)
                return;

            Vector2? gripOffset = profile.HandGripOffset ?? profile.GripOffset;
            if (!gripOffset.HasValue)
                return;

            Texture2D? gun = null;
            if (profile.HandTexture is { IsLoaded: true })
            {
                gun = profile.HandTexture.Value;
            }
            else
            {
                int itemType = player.HeldItem.type;
                Main.instance.LoadItem(itemType);
                var asset = TextureAssets.Item[itemType];
                if (asset != null && asset.IsLoaded)
                    gun = asset.Value;
            }

            if (gun == null)
                return;

            recoil.GetPose(isBackHand, out Vector2 grip, out float angle, out bool flip);

            Vector2 origin = gripOffset.Value;
            if (flip)
                origin.Y = gun.Height - origin.Y;

            Vector2 drawPosition = grip + drawInfo.Position - player.position - Main.screenPosition;
            Color light = Lighting.GetColor(grip.ToTileCoordinates());
            if (isBackHand)
                light = Color.Lerp(light, Color.Black, 0.24f);

            float finalScale = profile.Scale;
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

            drawInfo.DrawDataCache.Add(new DrawData(
                gun,
                drawPosition,
                null,
                player.HeldItem.GetAlpha(light),
                angle,
                origin,
                finalScale,
                fx,
                0
            ));

            Texture2D? glowTex = null;
            if (profile.GlowTexture is { IsLoaded: true })
            {
                glowTex = profile.GlowTexture.Value;
            }
            else if (player.HeldItem.ModItem is ModItem modItem)
            {
                string autoGlowPath = profile.HandTexture != null
                    ? modItem.Texture + "_Single_Glow"
                    : modItem.Texture + "_Glow";

                if (ModContent.RequestIfExists<Texture2D>(autoGlowPath, out Asset<Texture2D> autoGlow, AssetRequestMode.ImmediateLoad))
                    glowTex = autoGlow.Value;
            }

            if (glowTex != null)
            {
                float glowIntensity = 0.65f;
                if (player.TryGetModPlayer(out DeadeyePlayer dp))
                {
                    if (dp.IsDeadeyeLockedOut)
                        glowIntensity = 0f;
                    else if (dp.IsFiring || dp.IsAiming || dp.IsDeadeyeReady)
                        glowIntensity = 1f;
                    else
                        glowIntensity = MathHelper.Lerp(0.45f, 0.90f, dp.DeadeyeCharge / 100f);
                }

                if (glowIntensity > 0.01f)
                {
                    drawInfo.DrawDataCache.Add(new DrawData(
                        glowTex,
                        drawPosition,
                        null,
                        Color.White * glowIntensity,
                        angle,
                        origin,
                        finalScale,
                        fx,
                        0
                    ));
                }
            }
        }
    }
}
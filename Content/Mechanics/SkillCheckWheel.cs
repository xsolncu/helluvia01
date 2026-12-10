#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics
{
    public sealed class SkillCheckWheel
    {
        public bool IsActive { get; private set; }
        public float Progress { get; private set; } // 0..1
        public float NeedleAngle { get; private set; }
        public float ZoneAngle { get; private set; }
        public float ZoneArcDegrees { get; private set; } = 28f;
        public bool NeedleInZone { get; private set; }

        private float _baseSpeed;
        private float _maxSpeed;
        private float _durationStep;
        private int _inputGraceTicks;
        private bool _wasInZone;
        private Action<bool>? _onComplete;

        public void Start(
            float zoneArcDegrees = 28f,
            float durationSeconds = 1.65f,
            float baseAngularSpeed = 0.068f,
            float maxAngularSpeed = 0.115f,
            int inputGraceTicks = 10,
            Action<bool>? onComplete = null)
        {
            IsActive = true;
            Progress = 0f;
            ZoneArcDegrees = MathHelper.Clamp(zoneArcDegrees, 6f, 120f);
            _baseSpeed = baseAngularSpeed;
            _maxSpeed = maxAngularSpeed;
            _durationStep = 1f / Math.Max(15f, durationSeconds * 60f);
            _inputGraceTicks = inputGraceTicks;
            _onComplete = onComplete;

            NeedleAngle = Main.rand.NextFloat(MathHelper.TwoPi);
            ZoneAngle = MathHelper.WrapAngle(NeedleAngle + Main.rand.NextFloat(1.75f, 2.75f));
            NeedleInZone = false;
            _wasInZone = false;
        }

        public void Cancel()
        {
            IsActive = false;
            _onComplete = null;
        }

        public void Update(Player player)
        {
            if (!IsActive)
                return;

            float speed = MathHelper.Lerp(_baseSpeed, _maxSpeed, Progress);
            NeedleAngle = MathHelper.WrapAngle(NeedleAngle + speed);

            float halfArc = MathHelper.ToRadians(ZoneArcDegrees * 0.5f);
            NeedleInZone = Math.Abs(MathHelper.WrapAngle(NeedleAngle - ZoneAngle)) <= halfArc;

            if (NeedleInZone && !_wasInZone)
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.65f, Pitch = 0.85f, MaxInstances = 3 }, player.Center);

            _wasInZone = NeedleInZone;

            if (_inputGraceTicks > 0)
            {
                _inputGraceTicks--;
            }
            else
            {
                bool triggerPressed = (Main.mouseLeft && Main.mouseLeftRelease)
                                   || (Main.mouseRight && Main.mouseRightRelease)
                                   || (player.controlJump && player.releaseJump);

                if (triggerPressed)
                {
                    Complete(NeedleInZone);
                    return;
                }
            }

            Progress += _durationStep;
            if (Progress >= 1f)
                Complete(false);
        }

        private void Complete(bool success)
        {
            IsActive = false;
            var callback = _onComplete;
            _onComplete = null;
            callback?.Invoke(success);
        }
    }
}
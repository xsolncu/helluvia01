#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.CameraModifiers;

namespace helluvia01.Content.Graphics
{
    public readonly record struct PeriodicGlitchProfile(
        int PixelSortIntervalTicks,
        int PixelSortDurationTicks,
        float PixelSortPeakIntensity,
        float PixelSortPeakStreak,
        int BwJoltMinTicks,
        int BwJoltMaxTicks,
        float BwIntensity,
        float BwContrast,
        float BwFlashBoost,
        float CameraShakeStrength)
    {
        public static readonly PeriodicGlitchProfile None = default;
    }

    public sealed class PeriodicScreenGlitchController
    {
        private readonly string _shakeModifierKey;

        private int _sortCooldownTicks;
        private int _sortActiveAge = -1;
        private int _sortActiveDuration;
        private float _sortPeakIntensity;
        private float _sortPeakStreak;
        private float _sortAngle;

        private int _bwTimerTicks;

        public PeriodicScreenGlitchController(string shakeModifierKey)
        {
            _shakeModifierKey = shakeModifierKey;
        }

        public void Reset()
        {
            _sortCooldownTicks = 0;
            _sortActiveAge = -1;
            _sortActiveDuration = 0;
            _bwTimerTicks = 0;
        }

        public void Update(Vector2 focusWorldCenter, in PeriodicGlitchProfile profile)
        {
            if (Main.dedServ)
                return;

            // 1. Периодический PixelSort поверх всего на N тиков с плавным затуханием
            if (profile.PixelSortIntervalTicks > 0 && profile.PixelSortPeakIntensity > 0.004f)
            {
                if (_sortActiveAge < 0)
                {
                    if (_sortCooldownTicks <= 0)
                        _sortCooldownTicks = profile.PixelSortIntervalTicks;

                    _sortCooldownTicks--;
                    if (_sortCooldownTicks <= 0)
                    {
                        _sortActiveAge = 0;
                        _sortActiveDuration = Math.Max(4, profile.PixelSortDurationTicks);
                        _sortPeakIntensity = profile.PixelSortPeakIntensity;
                        _sortPeakStreak = profile.PixelSortPeakStreak;
                        _sortAngle = Main.rand.NextFloat(-0.48f, 0.48f);
                        _sortCooldownTicks = profile.PixelSortIntervalTicks;
                    }
                }
            }
            else if (_sortActiveAge < 0)
            {
                _sortCooldownTicks = 0;
            }

            if (_sortActiveAge >= 0)
            {
                float t = _sortActiveAge / (float)Math.Max(1, _sortActiveDuration);
                if (t >= 1f)
                {
                    _sortActiveAge = -1;
                }
                else
                {
                    // Резкий старт в 1-й тик и плавное затухание размазывания за 20 тиков
                    float envelope = MathF.Pow(1f - t, 1.55f);
                    float curIntensity = _sortPeakIntensity * envelope;
                    float curStreak = MathHelper.Lerp(_sortPeakStreak, _sortPeakStreak * 0.22f, t);

                    ScreenPostProcessSystem.TriggerPixelSort(
                        worldCenter: focusWorldCenter,
                        strength: curIntensity,
                        angle: _sortAngle + MathF.Sin(t * MathHelper.Pi) * 0.14f,
                        threshold: 0.0f, // 0.0 = захватывает и размазывает даже тёмный VolumetricBlackFog
                        streakLength: curStreak,
                        decay: 0.35f
                    );

                    _sortActiveAge++;
                }
            }

            // 2. Случайные прострелы ЧБ + CameraShake поверх всего (раз в 2-5 сек на 1 HP)
            if (profile.BwJoltMaxTicks > 0 && profile.BwIntensity > 0.004f)
            {
                int minT = Math.Max(15, profile.BwJoltMinTicks);
                int maxT = Math.Max(minT, profile.BwJoltMaxTicks);

                if (_bwTimerTicks <= 0 || _bwTimerTicks > maxT)
                    _bwTimerTicks = Main.rand.Next(minT, maxT + 1);

                _bwTimerTicks--;
                if (_bwTimerTicks <= 0)
                {
                    _bwTimerTicks = Main.rand.Next(minT, maxT + 1);

                    ScreenPostProcessSystem.TriggerNuclearBw(
                        worldCenter: focusWorldCenter,
                        strength: profile.BwIntensity,
                        contrast: profile.BwContrast,
                        flashBoost: profile.BwFlashBoost,
                        invert: false,
                        decay: 0.16f
                    );

                    if (profile.CameraShakeStrength > 0.1f)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            focusWorldCenter,
                            Main.rand.NextVector2CircularEdge(1f, 1f),
                            profile.CameraShakeStrength,
                            7.5f,
                            12,
                            1200f,
                            _shakeModifierKey
                        ));
                    }
                }
            }
            else
            {
                _bwTimerTicks = 0;
            }
        }
    }
}
#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемая система плавного лока камеры на цели во время кинематографических приёмов (например, RIFT у Ceaseless Maw)
/// с мягким входом и плавным возвращением обратно к персонажу после окончания!
/// </summary>
public sealed class CombatCameraLockPlayer : ModPlayer
{
    private Vector2 _lockedWorldCenter;
    private float _blend01;
    private int _holdTicks;

    public bool IsLocked => _holdTicks > 0 || _blend01 > 0.004f;

    /// <summary>
    /// Удерживает фокус камеры на `targetWorldCenter` (вызывать каждый тик активного приёма).
    /// </summary>
    public void RequestFocus(Vector2 targetWorldCenter, int holdTicks = 4)
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        if (_holdTicks <= 0 && _blend01 < 0.05f)
            _lockedWorldCenter = targetWorldCenter;
        else
            _lockedWorldCenter = Vector2.Lerp(_lockedWorldCenter, targetWorldCenter, 0.28f);

        _holdTicks = Math.Max(_holdTicks, holdTicks);
    }

    public override void ResetEffects()
    {
        if (_holdTicks > 0)
        {
            _holdTicks--;
            _blend01 = MathF.Min(1f, _blend01 + 0.14f); // Плавный вход ~0.12с
        }
        else if (_blend01 > 0f)
        {
            _blend01 = MathF.Max(0f, _blend01 - 0.065f); // Мягкое возвращение камеры обратно к игроку ~0.25с!
        }
    }

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer || _blend01 <= 0.002f)
            return;

        float smooth = _blend01 * _blend01 * (3f - 2f * _blend01);
        Vector2 targetScreenTopLeft = _lockedWorldCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, targetScreenTopLeft, smooth);
    }

    public override void UpdateDead()
    {
        _holdTicks = 0;
        _blend01 = 0f;
    }

    public override void OnEnterWorld() => UpdateDead();
}

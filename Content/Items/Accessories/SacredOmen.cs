#nullable enable
using System;
using System.IO;
using helluvia01.Content.Configs;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Items.Accessories;

public sealed class SacredOmen : ModItem, IChallengeAccessory, ICustomTooltipItem
{
    public override string Texture => BaseAccessory.CentralAssetsPrefix + Name;
    public Guid OwnerId { get; set; } = Guid.Empty;
    private const float UiScaleMultiplier = 1.95f;
    public ChallengeAccessoryProfile ChallengeProfile { get; } = new(
        FixedMaxLife: 100,
        ForceZeroDefense: true,
        ForceZeroEndurance: true,
        DisableDodgesAndSecondChance: true,
        SnappyMovementControl: true,
        DamageBonus: 0.15f,
        AttackSpeedBonus: 0.15f,
        CritBonus: 15,
        MoneyMultiplier: 20.0f,
        ExtraResourceRolls: 2,
        MiningSpeedMultiplier: 0.16f,
        ExtraTileReach: 5,
        FullAquaticMobility: true,
        FireAndHeatImmunity: true,
        NoFallDamage: true,
        AuraColor: new Color(235, 195, 110)
    );

    public TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(235, 195, 110),
        DarkColor: new Color(46, 10, 16),
        HighlightColor: new Color(255, 244, 214),
        AuraColor: new Color(205, 45, 65),
        OutlineColor: new Color(18, 3, 6),
        WaveSpeed: 4.8f,
        BobAmplitude: 1.05f,
        EmberCount: 16,
        ShowDivider: true,
        DividerWidth: 430f,
        ShowTitleLightning: true,
        LightningCoreColor: new Color(255, 90, 105),
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Covenant of the Chosen Vessel", new Color(255, 75, 92)),
            TooltipEntry.Bullet("Locks maximum health at [c/FF3B52:100 HP], defense at [c/FF3B52:0], and damage reduction at [c/FF3B52:0%]."),
            TooltipEntry.Bullet("Nullifies all dodge, block, and death-prevention effects."),
            TooltipEntry.Bullet("[c/FF3B52:Binds permanently] to your accessory slot once equipped."),
            TooltipEntry.Bullet("[c/A8A8A8:Turns to ash in your inventory if unequipped when the first boss falls.]"),

            TooltipEntry.Ability(_ =>
            {
                float speed = ModContent.GetInstance<ChallengeConfig>().SacredOmenRunSpeedBonusPercent;
                return $"Grace of the Untouched (Speed: +{speed:0}%)";
            }, new Color(245, 205, 120)),
            TooltipEntry.Bullet("[c/78FF96:+15%] damage, attack speed, and critical strike chance."),
            TooltipEntry.Bullet("Instant acceleration with zero inertia; grants free aquatic mobility, fire immunity, and no fall damage."),
            TooltipEntry.Bullet("[c/FFE082:2000%] coin drops and [c/FFE082:300%] enemy resource drops (excludes Boss Bags)."),
            TooltipEntry.Bullet("[c/FFE082:+200%] mining speed, rapid tile placement, and [c/FFE082:+5] tile reach."),
            TooltipEntry.Bullet("Grants treasure, trap, and enemy vision, inner light, loot magnetism, and control immunity."),
            TooltipEntry.Quote(
                "«My Idol. My Champion.",
                "Enmeshed in a sacred oath — [c/EBC36E:a sacred omen].»"
            )
        }
    );

    public override void SetDefaults()
    {
        Item.width = 112;
        Item.height = 112;
        Item.scale = 1.1f;
        Item.accessory = true;
        Item.rare = ItemRarityID.Red;
        Item.value = 0;
    }

    public override ModItem Clone(Item newEntity)
    {
        var clone = (SacredOmen)base.Clone(newEntity);
        clone.OwnerId = OwnerId;
        return clone;
    }

    public override void SaveData(TagCompound tag)
    {
        if (OwnerId != Guid.Empty)
            tag["OwnerId"] = OwnerId.ToByteArray();
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.TryGet("OwnerId", out byte[] bytes) && bytes.Length == 16)
            OwnerId = new Guid(bytes);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(OwnerId.ToByteArray());
    }

    public override void NetReceive(BinaryReader reader)
    {
        byte[] bytes = reader.ReadBytes(16);
        OwnerId = bytes.Length == 16 ? new Guid(bytes) : Guid.Empty;
    }

    public bool IsOwnedBy(Player player)
    {
        if (OwnerId == Guid.Empty)
            return true;

        return player.GetModPlayer<ChallengePlayer>().CharacterId == OwnerId;
    }

    public override bool CanEquipAccessory(Player player, int slot, bool modded)
    {
        // Запрещаем социальные (vanity) слоты
        if (!modded && slot >= 10)
            return false;

        if (!IsOwnedBy(player))
            return false;

        // Если Знамение уже привязано к другому слоту — не даём дублировать/переносить
        var cp = player.GetModPlayer<ChallengePlayer>();
        if (cp.HasBoundOmen && (cp.BoundSlot != slot || cp.BoundIsModded != modded))
            return false;

        return true;
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        if (!IsOwnedBy(player))
            return;

        var cp = player.GetModPlayer<ChallengePlayer>();
        cp.BindOmenToCurrentSlot(Item);
        cp.ActiveProfile = ChallengeProfile;
    }
    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        Texture2D texture = TextureAssets.Item[Type].Value;
        float finalScale = scale * UiScaleMultiplier;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.72f + 0.28f * MathF.Sin(time * 3.6f);

        // 1. Фоновый мягкий блум из EffectDrawing
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float iconSize = Math.Max(frame.Width, frame.Height) * finalScale;
        float outerBloomScale = (iconSize * 1.65f) / bloom.Width;
        float innerBloomScale = (iconSize * 1.05f) / bloom.Width;

        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(new Color(195, 22, 48), 0.48f * pulse),
            0f,
            bloom.Size() * 0.5f,
            outerBloomScale,
            SpriteEffects.None,
            0f
        );

        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(new Color(235, 195, 110), 0.26f * pulse),
            0f,
            bloom.Size() * 0.5f,
            innerBloomScale,
            SpriteEffects.None,
            0f
        );

        // 2. Тонкий контурный ореол по силуэту артефакта
        spriteBatch.Draw(
            texture,
            position,
            frame,
            EffectDrawing.Emission(new Color(225, 35, 60), 0.32f * pulse),
            0f,
            origin,
            finalScale * 1.06f,
            SpriteEffects.None,
            0f
        );

        // 3. Основной спрайт
        spriteBatch.Draw(
            texture,
            position,
            frame,
            drawColor,
            0f,
            origin,
            finalScale,
            SpriteEffects.None,
            0f
        );

        return false;
    }


    public override void PostDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        float finalScale = scale * UiScaleMultiplier;
        float iconSize = Math.Max(frame.Width, frame.Height) * finalScale;
        float time = Main.GlobalTimeWrappedHourly;

        // Периодическая вспышка блика на сердце (каждые ~2.6 сек) + базовое дыхание
        float glintWave = MathF.Max(0f, MathF.Sin(time * 2.4f));
        float glint = MathF.Pow(glintWave, 6f);
        float flareStrength = 0.42f + 0.58f * glint;

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        float horizLen = iconSize * (0.95f + 0.35f * glint);
        float horizThick = iconSize * (0.14f + 0.06f * glint);
        float vertLen = iconSize * (0.72f + 0.28f * glint);
        float vertThick = iconSize * (0.12f + 0.05f * glint);

        Color darkTint = new(18, 2, 6);
        Color glowTint = Color.Lerp(new Color(235, 45, 70), new Color(255, 205, 120), glint * 0.65f);
        Color coreTint = new(255, 245, 235);

        DrawUiSharpRay(spriteBatch, diamond, diamondOrigin, position, 0f, horizLen, horizThick, darkTint, glowTint, coreTint, flareStrength);
        DrawUiSharpRay(spriteBatch, diamond, diamondOrigin, position, MathHelper.PiOver2, vertLen, vertThick, darkTint, glowTint, coreTint, flareStrength * 0.9f);
    }

    private static void DrawUiSharpRay(
        SpriteBatch spriteBatch,
        Texture2D diamond,
        Vector2 origin,
        Vector2 pos,
        float rotation,
        float lengthPx,
        float thicknessPx,
        Color darkColor,
        Color glowColor,
        Color coreColor,
        float opacity)
    {
        Vector2 rayScale = new(lengthPx / diamond.Width, thicknessPx / diamond.Height);

        // Тёмный контрастный контур
        spriteBatch.Draw(
            diamond, pos, null,
            EffectDrawing.Surface(darkColor, 0.55f * opacity),
            rotation, origin, rayScale * new Vector2(1.04f, 1.40f), SpriteEffects.None, 0f);

        // Цветной энергетический ореол
        spriteBatch.Draw(
            diamond, pos, null,
            EffectDrawing.Emission(glowColor, 0.90f * opacity),
            rotation, origin, rayScale * new Vector2(1.02f, 1.20f), SpriteEffects.None, 0f);

        // Острая белая игла в центре
        spriteBatch.Draw(
            diamond, pos, null,
            EffectDrawing.Emission(coreColor, 1.0f * opacity),
            rotation, origin, rayScale * new Vector2(0.92f, 0.45f), SpriteEffects.None, 0f);
    }
    
}
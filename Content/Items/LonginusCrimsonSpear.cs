#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class LonginusCrimsonSpear : CustomMeleeWeapon
{
    
    public const string AssetPath = "helluvia01/Content/Assets/LonginusCrimsonSpear/LonginusCrimsonSpear";
    private int _comboStep; // 0 = разрез вниз-вправо, 1 = разрез вверх-вправо, 2 = пронзающий выпад со взрывом

    
    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        IdleStance = null,
        Tooltip = new(
    PrimaryColor: new Color(225, 22, 48),
    DarkColor: new Color(48, 3, 10),
    HighlightColor: new Color(255, 175, 190),
    AuraColor: new Color(190, 12, 32),
    OutlineColor: new Color(18, 1, 4),
    WaveSpeed: 6.6f,
    BobAmplitude: 1.35f,
    EmberCount: 18,
    ShowDivider: true,
    DividerWidth: 420f,
    ShowTitleLightning: true,
    Entries: new TooltipEntry[]
    {
        TooltipEntry.Ability("LMB — Crimson Cleave", new Color(230, 25, 56)),
        TooltipEntry.Text("Performs a 3-hit combo: two cross slashes that summon black lightning\nfrom the sky, followed by a piercing thrust that detonates at the tip."),

        TooltipEntry.Ability(p =>
        {
            var lp = p.GetModPlayer<LonginusPlayer>();
            string cd = lp.IsThrowOnCooldown
                ? $"[c/FF4B5C:(Cooldown: {lp.ThrowCooldownTicks / 60f:0.0}s)]"
                : "[c/FF9AA8:(Ready to throw)]";
            return $"RMB — Spear of Longinus {cd}";
        }, new Color(230, 25, 56)),

        TooltipEntry.Bullet("[c/FF8C9E:Stage I:] swift throw that tears a local spatial rift."),
        TooltipEntry.Bullet("[c/FF5268:Stage II:] amplified cataclysm, movement speed [c/FF334B:-45%]."),
        TooltipEntry.Bullet("[c/FF1E3C:Stage III (Eclipse):] summons 6 phantom spears and triggers Universe Collapse.\nDamage reduction [c/78FF96:+50%], movement speed [c/FF334B:-75%]."),

        TooltipEntry.Ability("Instability & Overcharge", new Color(255, 42, 68)),
        TooltipEntry.Text("Taking any damage while charging destabilizes the spear, detonating it in your hands.\nHolding Stage III electrocutes the wielder and ruptures them after [c/FF2A44:2.5s]."),

        TooltipEntry.Quote(
            "«The tip that pierced the very fabric of creation knows no boundary",
            "between executioner and victim.»"
        )
    }
),
        HeavySwing = new(
        AfterimageCount: 12,
        AfterimageStep: 0.028f,
        AfterimageColor: new Color(85, 6, 16),
        AfterimageOpacity: 0.55f,
        WindupGlow: true,
        WindupColor: new Color(220, 18, 42),
        HitstopTicks: 3,
        HitstopShake: 5.8f
        ),

        Texture = AssetPath,
        ItemSize = new Point(512, 512),
        Damage = 185,
        Crit = 16,
        Knockback = 5.5f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 24),

        // Точная точка хвата на спрайте 512x512 (в пикселях текстуры) и угол диагонали острия (-45°)
        Grip = new(195, 317),
        TipAngle = -MathHelper.PiOver4,
        Length = 340f,
        Scale = 0.36f,

        // Задаём 3 шага комбо для MeleeComboPlayer (чтобы ComboCount == 3)
        Combo = new MeleeStroke[]
        {
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f),
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f)
        },
        ComboWindowTicks = 30,

        LaunchEffect = new MeleeStroke.LaunchEffectProfile(
            FlashColor: new Color(195, 16, 36),
            FlashDarkColor: new Color(45, 4, 10),
            FlashCoreColor: new Color(255, 130, 145)
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.channel = true;
        Item.shoot = ModContent.ProjectileType<LonginusSpearHoldout>();
        Item.shootSpeed = 12f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[Item.shoot] > 0)
            return false;

        if (player.altFunctionUse == 2 && player.GetModPlayer<LonginusPlayer>().IsThrowOnCooldown)
            return false;

        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        bool isRightClick = player.altFunctionUse == 2;
        int currentCombo = _comboStep;

        if (!isRightClick)
            _comboStep = (_comboStep + 1) % 3;

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            velocity.SafeNormalize(Vector2.UnitX),
            type,
            damage,
            knockback,
            player.whoAmI,
            ai0: isRightClick ? 1f : 0f,
            ai1: Item.type,
            ai2: isRightClick ? 0f : currentCombo
        );

        return false;
    }
    private int _idleArcCooldown;

    public override void HoldItem(Player player)
    {
        base.HoldItem(player);

        if (Main.dedServ || player.ownedProjectileCounts[Item.shoot] > 0)
            return;

        if (player.GetModPlayer<LonginusPlayer>().IsThrowOnCooldown)
            return;

        // Вычисляем текущую 2.5D-позицию центра левитирующего копья на орбите вокруг игрока
        float time = Main.GlobalTimeWrappedHourly;
        float orbitAngle = time * 2.15f * player.direction;
        LonginusIdleOrbitLayerBase.GetOrbitPose(player, out Vector2 spearCenter, out float spearRot, out _, out _);

        // 1. Постоянное багровое искрение вдоль древка
        if (Main.rand.NextBool(2))
        {
            Vector2 dir = spearRot.ToRotationVector2();
            Vector2 sparkPos = spearCenter + dir * Main.rand.NextFloat(-75f, 85f) + Main.rand.NextVector2Circular(8f, 8f);
            Vector2 sparkVel = new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.6f, -0.8f));

            ParticleSystem.Spawn(
                ParticlePresets.CrimsonNeedle,
                sparkPos,
                sparkVel,
                scaleMult: Main.rand.NextFloat(0.65f, 1.0f),
                lifetimeOverride: 15
            );
        }

        Lighting.AddLight(spearCenter, new Vector3(0.85f, 0.08f, 0.16f));

        // 2. Периодические молнии в ближайшие тайлы (раз в 28–55 тиков)
        if (_idleArcCooldown > 0)
        {
            _idleArcCooldown--;
            return;
        }

        if (TryFindNearbySurfaceTile(spearCenter, maxRadiusTiles: 9, out Vector2 tileTargetWorld))
        {
            _idleArcCooldown = Main.rand.Next(28, 56);
            LonginusIdleOrbitLayerBase.RegisterIdleArc(spearCenter, tileTargetWorld);
        }
        else
        {
            _idleArcCooldown = 12;
        }
    }

    private static bool TryFindNearbySurfaceTile(Vector2 originWorld, int maxRadiusTiles, out Vector2 hitWorldPos)
    {
        hitWorldPos = Vector2.Zero;
        int cx = (int)(originWorld.X / 16f);
        int cy = (int)(originWorld.Y / 16f);

        for (int attempt = 0; attempt < 18; attempt++)
        {
            int tx = cx + Main.rand.Next(-maxRadiusTiles, maxRadiusTiles + 1);
            int ty = cy + Main.rand.Next(-maxRadiusTiles, maxRadiusTiles + 1);
            if (!WorldGen.InWorld(tx, ty, 5))
                continue;

            Tile t = Main.tile[tx, ty];
            if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
            {
                // Берём только открытые грани тайла, чтобы молния не била внутрь глухой породы
                Tile above = Main.tile[tx, ty - 1];
                if (!above.HasUnactuatedTile || !Main.tileSolid[above.TileType])
                {
                    hitWorldPos = new Vector2(tx * 16f + 8f, ty * 16f + 2f);
                    return true;
                }
            }
        }

        return false;
    }


    // public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y) =>
    //     Profile.Tooltip is not TooltipProfile tooltipCfg ||
    //     CustomTooltipRenderer.PreDrawTooltip(this, lines, tooltipCfg, ref x, ref y);


   
}
public abstract class LonginusIdleOrbitLayerBase : PlayerDrawLayer
{
    private struct IdleTileArc
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly List<IdleTileArc> _arcs = new(8);
    private static uint _lastArcFrame;

    protected abstract bool DrawBehindPlayer { get; }

    public override void Unload() => _arcs.Clear();

    internal static void RegisterIdleArc(Vector2 startWorld, Vector2 endWorld)
    {
        if (_arcs.Count >= 6)
            _arcs.RemoveAt(0);

        _arcs.Add(new IdleTileArc
        {
            StartWorld = startWorld,
            EndWorld = endWorld,
            Seed = Main.rand.NextFloat(1f, 99f),
            Age = 0,
            MaxAge = 9
        });

        ParticleSystem.SpawnBurst(
            ParticlePresets.CrimsonNeedle,
            endWorld,
            count: 5,
            minSpeed: 2.0f,
            maxSpeed: 5.5f,
            minScale: 0.65f,
            maxScale: 0.95f
        );
    }

    internal static void GetOrbitPose(Player p, out Vector2 worldPos, out float spearRot, out float sin, out float depthScale)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float orbitAngle = time * 2.15f * p.direction;
        sin = MathF.Sin(orbitAngle);
        float cos = MathF.Cos(orbitAngle);

        worldPos = p.MountedCenter + new Vector2(cos * 44f, sin * 14f - 18f);
        spearRot = -MathHelper.PiOver2;
        depthScale = MathHelper.Lerp(0.32f, 0.40f, sin * 0.5f + 0.5f);
    }

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || !p.active || p.dead)
            return false;

        if (p.HeldItem?.type != ModContent.ItemType<LonginusCrimsonSpear>())
            return false;

        if (p.ownedProjectileCounts[ModContent.ProjectileType<LonginusSpearHoldout>()] > 0)
            return false;

        return !p.GetModPlayer<LonginusPlayer>().IsThrowOnCooldown;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        GetOrbitPose(p, out Vector2 worldPos, out float spearRot, out float sin, out float depthScale);

        bool isBehind = sin < 0f;
        if (isBehind == DrawBehindPlayer)
        {
            Texture2D tex = TextureAssets.Item[p.HeldItem.type].Value;
            Vector2 origin = tex.Size() * 0.5f;
            Vector2 screenPos = worldPos - Main.screenPosition;
            float drawRot = spearRot + MathHelper.PiOver4;
            Color tint = isBehind ? new Color(175, 110, 120) : Color.White;

            drawInfo.DrawDataCache.Add(new DrawData(
                tex, screenPos, null,
                EffectDrawing.Emission(new Color(210, 16, 38), 0.65f),
                drawRot, origin, depthScale * 1.06f, SpriteEffects.None, 0
            ));

            drawInfo.DrawDataCache.Add(new DrawData(
                tex, screenPos, null,
                tint,
                drawRot, origin, depthScale, SpriteEffects.None, 0
            ));
        }

        // Молнии всегда рисуем поверх персонажа (в переднем слое), чтобы не дублировать их дважды за кадр
        if (!DrawBehindPlayer && _arcs.Count > 0)
        {
            if (_lastArcFrame != Main.GameUpdateCount && !Main.gamePaused)
            {
                _lastArcFrame = Main.GameUpdateCount;
                for (int i = _arcs.Count - 1; i >= 0; i--)
                {
                    IdleTileArc a = _arcs[i];
                    a.Age++;
                    if (a.Age >= a.MaxAge)
                        _arcs.RemoveAt(i);
                    else
                        _arcs[i] = a;
                }
            }

            DrawTileArcs(ref drawInfo);
        }
    }

    private static void DrawTileArcs(ref PlayerDrawSet drawInfo)
    {
        Texture2D beam = EffectDrawing.SoftSharpDiamond;
        Vector2 beamOrigin = beam.Size() * 0.5f;
        Color darkInk = new(24, 2, 6);
        Color crimson = new(220, 18, 42);
        Color core = new(255, 195, 205);

        for (int i = 0; i < _arcs.Count; i++)
        {
            IdleTileArc a = _arcs[i];
            float fade = 1f - (a.Age / (float)a.MaxAge);
            Vector2 span = a.EndWorld - a.StartWorld;
            Vector2 perp = new Vector2(-span.Y, span.X).SafeNormalize(Vector2.UnitY);

            const int nodes = 7;
            Vector2 prev = a.StartWorld;
            for (int n = 1; n <= nodes; n++)
            {
                float t = n / (float)nodes;
                Vector2 next = Vector2.Lerp(a.StartWorld, a.EndWorld, t);
                if (n < nodes)
                {
                    float hash = MathF.Sin((n * 31.7f + a.Seed + a.Age * 9.1f) * 127.1f) * 43758.5453f;
                    float jag = ((hash - MathF.Floor(hash)) - 0.5f) * 24f * MathF.Sin(t * MathHelper.Pi);
                    next += perp * jag;
                }

                Vector2 p1 = prev - Main.screenPosition;
                Vector2 p2 = next - Main.screenPosition;
                Vector2 diff = p2 - p1;
                float len = diff.Length();
                if (len > 1f)
                {
                    float rot = diff.ToRotation();
                    Vector2 mid = (p1 + p2) * 0.5f;
                    float thick = 6.5f * fade;

                    drawInfo.DrawDataCache.Add(new DrawData(
                        beam, mid, null, EffectDrawing.Surface(darkInk, 0.85f * fade),
                        rot, beamOrigin, new Vector2((len * 1.25f) / beam.Width, (thick * 1.45f) / beam.Height),
                        SpriteEffects.None, 0
                    ));
                    drawInfo.DrawDataCache.Add(new DrawData(
                        beam, mid, null, EffectDrawing.Emission(crimson, 0.95f * fade),
                        rot, beamOrigin, new Vector2((len * 1.2f) / beam.Width, thick / beam.Height),
                        SpriteEffects.None, 0
                    ));
                    drawInfo.DrawDataCache.Add(new DrawData(
                        beam, mid, null, EffectDrawing.Emission(core, 0.95f * fade),
                        rot, beamOrigin, new Vector2((len * 1.1f) / beam.Width, (thick * 0.35f) / beam.Height),
                        SpriteEffects.None, 0
                    ));
                }

                prev = next;
            }
        }
    }
}

public sealed class LonginusIdleOrbitBackLayer : LonginusIdleOrbitLayerBase
{
    protected override bool DrawBehindPlayer => true;
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Skin);
}

public sealed class LonginusIdleOrbitFrontLayer : LonginusIdleOrbitLayerBase
{
    protected override bool DrawBehindPlayer => false;
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);
}
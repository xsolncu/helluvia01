#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class TidebreakerHarpoonPlayer : ModPlayer
{
    public const int PullCooldownTicks = 2 * 60;
    private const float PullDistancePx = 200f;
    private const int PullDashTicks = 9;
    private const float DragLeashPx = 74f; // Пропорционально уменьшенной на 50% цепи и гарпуну

    public Vector2 DragWorldPos { get; private set; }
    public Vector2 DragVelocity { get; private set; }
    public float DragRotation { get; private set; }
    public bool DragInitialized { get; private set; }
    public bool IsDraggingVisible { get; private set; }

    public int PullCooldown { get; private set; }
    public bool CanPullDash => PullCooldown <= 0 && _pullDashTicksLeft <= 0;

    private int _pullDashTicksLeft;
    private int _contactImmuneGraceTicks;
    private Vector2 _pullDir;
    private Vector2 _pullStartWorld;
    private int _pullPortalAge = -1;

    public bool IsPullDashing => _pullDashTicksLeft > 0;
    public Vector2 PullStartWorld => _pullStartWorld;
    public float PullAngle => _pullDir.ToRotation();
    public int PullPortalAge => _pullPortalAge;

    public bool TryFindLodgedHarpoon(out Projectile lodgedProj, out TidebreakerThrownHarpoon harpoon)
    {
        int type = ModContent.ProjectileType<TidebreakerThrownHarpoon>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type
                && p.ModProjectile is TidebreakerThrownHarpoon th && th.IsLodged)
            {
                lodgedProj = p;
                harpoon = th;
                return true;
            }
        }

        lodgedProj = null!;
        harpoon = null!;
        return false;
    }

    public bool TryFindAnyThrownHarpoon()
    {
        return Player.ownedProjectileCounts[ModContent.ProjectileType<TidebreakerThrownHarpoon>()] > 0;
    }

    public void StartPullDashToward(Vector2 targetWorld)
    {
        Vector2 delta = targetWorld - Player.MountedCenter;
        _pullDir = delta.SafeNormalize(new Vector2(Player.direction, 0f));
        _pullDashTicksLeft = PullDashTicks;
        _contactImmuneGraceTicks = PullDashTicks + 7;
        PullCooldown = PullCooldownTicks;
        _pullStartWorld = Player.MountedCenter;
        _pullPortalAge = 0;

        Player.ChangeDir(_pullDir.X >= 0f ? 1 : -1);
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.88f }, Player.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(
                Player.MountedCenter, 18, 10f, 34f, new Color(44, 218, 245), new Color(228, 252, 255),
                0.89f, 8, 16, 1.22f, coneAngle: _pullDir.ToRotation() + MathHelper.Pi, coneSpread: 1.0f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerSeaStarParticle, Player.MountedCenter, 10, 3.2f, 12f, 0.65f, 1.30f);
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_contactImmuneGraceTicks > 0)
            return false;

        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override void PreUpdateMovement()
    {
        if (_pullDashTicksLeft <= 0)
            return;

        _pullDashTicksLeft--;
        float stepPx = PullDistancePx / PullDashTicks;
        var res = MeleeMotionHelper.SafeStepMove(Player, _pullDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
        Player.velocity = new Vector2(res.HitWallX ? 0f : _pullDir.X * 6.5f, res.HitWallY ? 0f : _pullDir.Y * 6.5f);

        if (!Main.dedServ)
        {
            ParticleSystem.Spawn(
                _pullDashTicksLeft % 2 == 0 ? EffectDrawing.TidebreakerSeaStarParticle : EffectDrawing.TidebreakerWaterNeedleParticle,
                Player.MountedCenter + Main.rand.NextVector2Circular(14f, 16f),
                -_pullDir * Main.rand.NextFloat(5f, 12f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.25f),
                lifetimeOverride: 14
            );
        }

        if (_pullDashTicksLeft == 0)
            Player.velocity *= 0.55f;
    }

    public override void PostUpdate()
    {
        if (PullCooldown > 0)
            PullCooldown--;

        if (_contactImmuneGraceTicks > 0)
            _contactImmuneGraceTicks--;

        if (_pullPortalAge >= 0)
        {
            _pullPortalAge++;
            if (_pullPortalAge >= 20)
                _pullPortalAge = -1;
        }

        bool holdingHarpoon = !Player.dead && !Player.invis
            && Player.HeldItem.type == ModContent.ItemType<TidebreakerHarpoon>();

        bool isAttackingOrThrown = Player.ownedProjectileCounts[ModContent.ProjectileType<TidebreakerChainSlashHoldout>()] > 0
            || TryFindAnyThrownHarpoon();

        IsDraggingVisible = holdingHarpoon && !isAttackingOrThrown;

        if (!IsDraggingVisible)
        {
            if (!holdingHarpoon)
                DragInitialized = false;
            return;
        }

        Vector2 anchor = Player.MountedCenter;
        if (!DragInitialized || Vector2.DistanceSquared(DragWorldPos, anchor) > 420f * 420f)
        {
            DragInitialized = true;
            DragWorldPos = Player.Bottom + new Vector2(-Player.direction * 34f, -8f);
            DragVelocity = Vector2.Zero;
            DragRotation = Player.direction > 0 ? 0.32f : MathHelper.Pi - 0.32f;
        }

        Vector2 vel = DragVelocity;
        vel.Y = MathF.Min(16f, vel.Y + 0.58f);

        Vector2 toAnchor = anchor - DragWorldPos;
        float dist = toAnchor.Length();
        if (dist > DragLeashPx)
        {
            Vector2 pullDir = toAnchor / dist;
            float stretch = dist - DragLeashPx;
            vel += pullDir * MathF.Min(stretch * 0.42f, 14f);

            if (MathF.Abs(vel.X) < 1.2f && stretch > 14f)
                vel.Y -= 2.4f;
        }

        const int bodySize = 12;
        Vector2 topLeft = DragWorldPos - new Vector2(bodySize * 0.5f, bodySize * 0.5f);
        Vector2 moved = Collision.TileCollision(topLeft, vel, bodySize, bodySize, fallThrough: false, fall2: false);
        bool onGround = MathF.Abs(moved.Y - vel.Y) > 0.05f && vel.Y > 0f;

        DragWorldPos += moved;

        Vector2 postDelta = DragWorldPos - anchor;
        if (postDelta.LengthSquared() > (DragLeashPx * 1.45f) * (DragLeashPx * 1.45f))
            DragWorldPos = anchor + postDelta.SafeNormalize(Vector2.UnitY) * (DragLeashPx * 1.45f);

        if (onGround)
        {
            vel.Y = 0f;
            vel.X = moved.X * 0.84f;
        }
        else
        {
            vel = moved * 0.96f;
        }

        DragVelocity = vel;

        Vector2 outDir = (DragWorldPos - anchor).SafeNormalize(new Vector2(-Player.direction, 0.2f));
        float targetRot = outDir.ToRotation();
        if (onGround)
        {
            float rollBounce = MathF.Sin(DragWorldPos.X * 0.14f) * Math.Clamp(MathF.Abs(vel.X) * 0.045f, 0f, 0.24f);
            targetRot = (outDir.X >= 0f ? 0.12f : MathHelper.Pi - 0.12f) + rollBounce;
        }
        DragRotation = MathHelper.WrapAngle(DragRotation + MathHelper.WrapAngle(targetRot - DragRotation) * 0.22f);

        if (!Main.dedServ && onGround && MathF.Abs(vel.X) > 3.2f && Main.GameUpdateCount % 6 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.TidebreakerWaterNeedleParticle,
                DragWorldPos + new Vector2(0f, 4f),
                new Vector2(-vel.X * 0.25f, Main.rand.NextFloat(-2.2f, -0.6f)),
                scaleMult: Main.rand.NextFloat(0.40f, 0.72f),
                lifetimeOverride: 10
            );
        }
    }

    public override void UpdateDead()
    {
        DragInitialized = false;
        IsDraggingVisible = false;
        PullCooldown = 0;
        _pullDashTicksLeft = 0;
        _contactImmuneGraceTicks = 0;
        _pullPortalAge = -1;
    }

    public override void OnEnterWorld() => UpdateDead();
}

public sealed class TidebreakerDragRenderSystem : ModSystem
{
    private static readonly EffectDrawing.MinaBossPalette AquaticDashPalette = new(
        ObsidianVoid: new Color(6, 18, 34),
        DeepViolet: new Color(12, 64, 118),
        ArcaneViolet: new Color(36, 198, 245),
        AmuletRuby: new Color(54, 232, 228),
        AmuletGold: new Color(224, 252, 255),
        EyeAmber: new Color(142, 242, 255),
        HotCore: new Color(242, 254, 255)
    );

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        bool batchOpen = false;
        int harpoonItemType = ModContent.ItemType<TidebreakerHarpoon>();

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || p.invis)
                continue;

            var tp = p.GetModPlayer<TidebreakerHarpoonPlayer>();
            bool drawDrag = tp.IsDraggingVisible && tp.DragInitialized;
            bool drawPortal = tp.PullPortalAge >= 0 && tp.PullPortalAge < 20;
            if (!drawDrag && !drawPortal)
                continue;

            if (!batchOpen)
            {
                batchOpen = true;
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    Main.Rasterizer,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
            }

            if (drawPortal)
            {
                EffectDrawing.DrawMinaDashLaunchPortal(
                    sb,
                    worldOrigin: tp.PullStartWorld,
                    dashAngle: tp.PullAngle,
                    progress: tp.PullPortalAge / 20f,
                    seed: i * 11.3f + 2.1f,
                    isSuddenStrike: false,
                    palette: AquaticDashPalette
                );
            }

            if (drawDrag)
            {
                Main.instance.LoadItem(harpoonItemType);
                Texture2D tex = TextureAssets.Item[harpoonItemType].Value;
                Texture2D glowTex = EffectDrawing.Texture(TidebreakerHarpoon.GlowAssetPath).Value;

                const float scale = 0.25f; // -50% размера гарпуна (0.50f -> 0.25f)
                const float tipAngle = -0.7727f;
                Vector2 dir = tp.DragRotation.ToRotationVector2();
                Vector2 pommelWorld = tp.DragWorldPos - dir * (68f * scale);

                Vector2 handWorld = p.MountedCenter + new Vector2(-p.direction * 6f, 4f);
                float dist = Vector2.Distance(handWorld, pommelWorld);
                float sag = Math.Clamp((74f - dist) * 0.26f, 2f, 14f);

                EffectDrawing.DrawNauticalChainTether(sb, handWorld, pommelWorld, sagPx: sag, pulse01: 0.25f, opacity: 0.96f, scale: 0.36f);

                bool flip = MathF.Cos(tp.DragRotation) < 0f;
                Vector2 origin = tex.Size() * 0.5f;
                float drawRot = tp.DragRotation + (flip ? tipAngle : -tipAngle);
                SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Color light = Lighting.GetColor(tp.DragWorldPos.ToTileCoordinates());
                Vector2 screenPos = tp.DragWorldPos - Main.screenPosition;

                sb.Draw(tex, screenPos, null, light, drawRot, origin, scale, fx, 0f);
                sb.Draw(glowTex, screenPos, null, EffectDrawing.Emission(new Color(44, 218, 245), 1.35f), drawRot, origin, scale, fx, 0f);
            }
        }

        if (batchOpen)
            sb.End();
    }
}

public sealed class TidebreakerHarpoon : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/TidebreakerHarpoon/TidebreakerHarpoon";
    public const string GlowAssetPath = "helluvia01/Content/Assets/TidebreakerHarpoon/TidebreakerHarpoon_Glow";

    private static readonly Color AbyssInk = new(8, 20, 36);
    private static readonly Color SeaAzure = new(36, 198, 245);
    private static readonly Color BiolumTurq = new(54, 232, 228);
    private static readonly Color FoamWhite = new(232, 253, 255);

    protected override int SwingType => ModContent.ProjectileType<TidebreakerChainSlashHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SeaAzure,
            SecondaryColor: BiolumTurq,
            Intensity: 3.10f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.54f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.5f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.24f, 0.82f, 1.05f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 2, silver: 40),
        Damage = 33,
        Crit = 10,
        Knockback = 6.2f,
        UseTicks = 27, // -25% скорости атаки ЛКМ (20 -> 27 тиков)
        AutoReuse = true,

        Grip = new Vector2(75f, 174f),
        TipAngle = -0.7727f,
        Length = 240f,
        Scale = 0.28f, // -50% размера гарпуна (0.56f -> 0.28f)
        HitBox = 18f,

        BladeLight = new Vector3(0.26f, 0.84f, 1.05f),
        SheenColor = BiolumTurq,
        SwingSound = SoundID.Item71 with { Pitch = -0.18f, Volume = 0.85f },

        IdleStance = null,
        // 5 сек КД стартует строго ПОСЛЕ взрыва ПКМ (вырывания гарпуна)!
        Charges = new ItemChargesProfile(
            MaxCharges: 1,
            RechargeTicks: 5 * 60,
            UseCooldownTicks: 16,
            ReadyLabel: "Tidebreaker Anchor",
            ReadyColor: BiolumTurq
        ),
        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SeaAzure,
            DarkColor: new Color(10, 28, 48),
            HighlightColor: FoamWhite,
            AuraColor: BiolumTurq,
            OutlineColor: new Color(6, 14, 24),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.8f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 485f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Desert Scourge • Melee", SeaAzure),

                TooltipEntry.Ability("LMB — Chained Harpoon Combo", SeaAzure),
                TooltipEntry.Text("5-hit chained harpoon combo."),

                TooltipEntry.Ability("RMB — Ballistic Anchor & Rip", BiolumTurq),
                TooltipEntry.Text("Lodges the harpoon inside an enemy for [c/36C6F5:+30% higher DPS] (recalls on swap).\nWhile lodged: [c/36E8E4:LMB (2s CD)] pull-dashes with contact immunity; [c/E8FDFF:RMB (5s CD)] rips free for a [c/36E8E4:300% Crit] blast."),

                TooltipEntry.Quote(
                    "«Dragged like an anchor on land; once buried in flesh, the tide decides who moves.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        var tp = player.GetModPlayer<TidebreakerHarpoonPlayer>();
        bool isRmb = player.altFunctionUse == 2;

        if (tp.TryFindLodgedHarpoon(out _, out _))
            return isRmb || tp.CanPullDash;

        if (tp.TryFindAnyThrownHarpoon())
            return false;

        if (isRmb && Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges))
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<TidebreakerChainSlashHoldout>()] > 0)
            return false;

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var tp = player.GetModPlayer<TidebreakerHarpoonPlayer>();
        bool isRmb = player.altFunctionUse == 2;

        if (tp.TryFindLodgedHarpoon(out Projectile lodgedProj, out TidebreakerThrownHarpoon harpoon))
        {
            if (isRmb)
            {
                harpoon.TriggerRipOut(player, damage, knockback);
                if (Profile.Charges is { } charges)
                    player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges);
            }
            else if (tp.CanPullDash)
            {
                tp.StartPullDashToward(lodgedProj.Center);
            }
            return false;
        }

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        if (isRmb)
        {
            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Projectile.NewProjectile(
                source,
                player.MountedCenter + aim * 20f,
                aim * 21.5f,
                ModContent.ProjectileType<TidebreakerThrownHarpoon>(),
                damage,
                knockback * 1.25f,
                player.whoAmI,
                ai0: Type
            );
            return false;
        }

        int step = player.GetModPlayer<MeleeComboPlayer>().AdvanceCustomCombo(
            Type,
            comboCount: 5,
            durationTicks: Math.Max(16, player.itemAnimationMax),
            comboWindowTicks: 48
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<TidebreakerChainSlashHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.Chain, 10)
            .AddIngredient(ItemID.Coral, 6)
            .AddIngredient(ItemID.SharkFin, 2);

        int calMat = MeleeCrossMod.CalamityItem("SeaPrism", "Navystone");
        int thorMat = MeleeCrossMod.ThoriumItem("AquaiteBar", "Coral");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.Starfish, 4);

        r.AddTile(TileID.Anvils).Register();
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public struct BloodExplosionRing
{
    public Vector2 WorldPos;
    public float MaxRadius;
    public int Age;
    public int MaxAge;
}

public sealed class BlasphemousPlayer : ModPlayer, IPlayerOverheadIconSource
{
    public const int MaxBlasphemyStacks = 15;
    public const int BlasphemyDurationTicks = 360; // 6 секунд
    public const float OverkillExplosionRatio = 0.35f;
    public const float OverkillExplosionRadius = 460f;

    private static Asset<Texture2D>? _blasphemyIconAsset;

    public int BlasphemyStacks;
    public int BlasphemyTimer;

    private int _lifestealBucket;
    private int _lifestealResetTimer;

    // Точный трекинг HP цели до удара для расчёта Overkill
    private int _trackedNpcIndex = -1;
    private int _trackedNpcLifeBeforeHit;
    private int _explosionDepth;

    internal readonly List<BloodExplosionRing> ExplosionRings = new(16);
    

    public bool HoldingBlasphemousBlade =>
        Player.HeldItem?.type == ModContent.ItemType<BlasphemousBlade>();
    public bool IsCycloning =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<BlasphemousCyclone>()] > 0;

    private static Texture2D GetBlasphemyTexture() =>
        _blasphemyIconAsset is { IsLoaded: true }
            ? _blasphemyIconAsset.Value
            : TextureAssets.Buff[BuffID.Wrath].Value;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        ModContent.RequestIfExists<Texture2D>(
            "helluvia01/Content/Assets/BlasphemousBlade/BlasphemyIcon",
            out _blasphemyIconAsset,
            AssetRequestMode.ImmediateLoad
        );
    }

    public void CollectPlayerIcons(Player player, List<OverheadIconEntry> entries)
    {
        if (!HoldingBlasphemousBlade || BlasphemyStacks <= 0)
            return;

        entries.Add(new OverheadIconEntry(
            Texture: GetBlasphemyTexture(),
            Stacks: BlasphemyStacks,
            IconColor: Color.White,
            CountColor: new Color(255, 115, 95),
            Scale: 1f
        ));
    }

    public void AddBlasphemyStack(int amount = 1)
    {
        BlasphemyStacks = Math.Min(MaxBlasphemyStacks, BlasphemyStacks + amount);
        BlasphemyTimer = BlasphemyDurationTicks;
    }

    public bool TryConsumeBlasphemyStack()
    {
        if (BlasphemyStacks <= 0)
            return false;

        BlasphemyStacks--;
        if (BlasphemyStacks == 0)
            BlasphemyTimer = 0;

        return true;
    }

    public override void PostUpdateEquips()
    {
        if (!HoldingBlasphemousBlade || BlasphemyStacks <= 0)
            return;

        // +4% скорости ближнего боя и +3% пробивания брони за каждый стак Ереси
        Player.GetAttackSpeed(DamageClass.Melee) += BlasphemyStacks * 0.04f;
        Player.GetArmorPenetration(DamageClass.Melee) += BlasphemyStacks * 3f;
    }

    public override void PostUpdate()
    {
        if (BlasphemyTimer > 0)
        {
            BlasphemyTimer--;
            if (BlasphemyTimer == 0)
                BlasphemyStacks = 0;
        }

        if (_lifestealResetTimer > 0)
        {
            _lifestealResetTimer--;
            if (_lifestealResetTimer == 0)
                _lifestealBucket = 0;
        }

        for (int i = ExplosionRings.Count - 1; i >= 0; i--)
        {
            BloodExplosionRing ring = ExplosionRings[i];
            ring.Age++;
            if (ring.Age >= ring.MaxAge)
                ExplosionRings.RemoveAt(i);
            else
                ExplosionRings[i] = ring;
        }
    }
    

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!IsCycloning)
            return;

        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
            layer.Hide();
    }

    private bool IsBlasphemousProjectile(Projectile proj)
    {
        if (!HoldingBlasphemousBlade)
            return false;

        return proj.type == ModContent.ProjectileType<BladeSwing>()
               || proj.type == ModContent.ProjectileType<BlasphemousCyclone>();
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!IsBlasphemousProjectile(proj))
            return;
        _trackedNpcIndex = target.whoAmI;
        _trackedNpcLifeBeforeHit = Math.Max(0, target.life);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!IsBlasphemousProjectile(proj) || target.friendly || target.immortal)
            return;
        if (target.life <= 0 && !target.SpawnedFromStatue)
            SpawnBloodGiblets(target, hit.Damage);

        // 1. ЛКМ даёт стаки Ереси
        if (proj.type == ModContent.ProjectileType<BladeSwing>())
            AddBlasphemyStack(1);

        // 2. Вампиризм Blood Tithe (до 28 HP в секунду)
        if (!target.SpawnedFromStatue && Player.statLife < Player.statLifeMax2)
        {
            const int maxHealPerSecond = 28;
            if (_lifestealResetTimer <= 0)
            {
                _lifestealResetTimer = 60;
                _lifestealBucket = 0;
            }

            int heal = Math.Clamp((int)MathF.Ceiling(damageDone * 0.015f), 1, 6);
            int allowed = Math.Min(heal, maxHealPerSecond - _lifestealBucket);
            if (allowed > 0)
            {
                _lifestealBucket += allowed;
                Player.Heal(allowed);
            }
        }

        // 3. Взрыв в кровавое месиво при убийстве врага (Overkill * 15%)
        int lifeBefore = (_trackedNpcIndex == target.whoAmI) ? _trackedNpcLifeBeforeHit : Math.Max(0, target.life + damageDone);
        _trackedNpcIndex = -1;

        if (target.life <= 0 && !target.SpawnedFromStatue)
        {
            int overkill = Math.Max(0, damageDone - lifeBefore);
            if (overkill > 0)
                TriggerBloodTitheExplosion(target, overkill);
        }
    }
    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (item.type == ModContent.ItemType<Items.BlasphemousBlade>() && target.life <= 0 && !target.SpawnedFromStatue)
            SpawnBloodGiblets(target, hit.Damage);
    }

    

    internal void SpawnBloodGiblets(NPC target, int finalHitDamage)
    {
        if (Main.dedServ)
            return;

        Vector2 center = target.Center;
        int[] meatGoreIds = { 3, 4, 5, 43, 44, 128, 129, 130, 131, GoreID.BloodZombieHead, 1008, 1009 };
        int count = Math.Clamp(10 + finalHitDamage / 120, 10, 22);
        IEntitySource source = Player.GetSource_OnHit(target);

        for (int i = 0; i < count; i++)
        {
            float angle = (MathHelper.TwoPi * i / count) + Main.rand.NextFloat(-0.25f, 0.25f);
            Vector2 vel = angle.ToRotationVector2() * Main.rand.NextFloat(4.5f, 13.5f);
            vel.Y -= Main.rand.NextFloat(1.5f, 5.0f);

            int goreType = meatGoreIds[Main.rand.Next(meatGoreIds.Length)];
            int idx = Gore.NewGore(source, center + Main.rand.NextVector2Circular(14f, 14f), vel, goreType, Main.rand.NextFloat(0.85f, 1.25f));
            if (idx >= 0 && idx < Main.maxGore)
                Main.gore[idx].timeLeft = 110;
        }

        for (int i = 0; i < 45; i++)
        {
            Vector2 dVel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(3.5f, 15.0f);
            dVel.Y -= Main.rand.NextFloat(0.5f, 3.0f);
            Dust d = Dust.NewDustPerfect(center + Main.rand.NextVector2Circular(14f, 14f), DustID.Blood, dVel, 0, default, Main.rand.NextFloat(1.5f, 2.5f));
            d.noGravity = i % 4 == 0;
        }
    }

    internal void TriggerBloodTitheExplosion(NPC killedTarget, int overkill)
    {
        if (_explosionDepth >= 3)
            return;

        int splashDamage = Math.Max(1, (int)MathF.Round(overkill * OverkillExplosionRatio));
        Vector2 center = killedTarget.Center;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -0.35f, Volume = 0.90f }, center);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.65f }, center);

            ExplosionRings.Add(new BloodExplosionRing
            {
                WorldPos = center,
                MaxRadius = OverkillExplosionRadius,
                Age = 0,
                MaxAge = 16
            });

            // Массовый разлёт кроваво-костяных Gore-ошмётков во все стороны
            int[] bloodGoreIds = { 3, 4, 5, 18, 19, 43, 44, 134, 135, 136, GoreID.BloodZombieHead, 1008, 1009 };
            int goreCount = Math.Clamp(12 + overkill / 250, 12, 26);
            IEntitySource goreSource = Player.GetSource_OnHit(killedTarget);

            for (int g = 0; g < goreCount; g++)
            {
                float angle = (MathHelper.TwoPi * g / goreCount) + Main.rand.NextFloat(-0.22f, 0.22f);
                Vector2 gVel = angle.ToRotationVector2() * Main.rand.NextFloat(5.0f, 14.5f);
                gVel.Y -= Main.rand.NextFloat(1.8f, 5.5f);

                int goreType = bloodGoreIds[Main.rand.Next(bloodGoreIds.Length)];
                int goreIdx = Gore.NewGore(
                    goreSource,
                    center + Main.rand.NextVector2Circular(16f, 16f),
                    gVel,
                    goreType,
                    Main.rand.NextFloat(0.85f, 1.35f)
                );
                if (goreIdx >= 0 && goreIdx < Main.maxGore)
                    Main.gore[goreIdx].timeLeft = 110;
            }

            // Множество кровяных партиклов во все стороны
            for (int i = 0; i < 68; i++)
            {
                float angle = (MathHelper.TwoPi * i / 68f) + Main.rand.NextFloat(-0.15f, 0.15f);
                Vector2 vel = angle.ToRotationVector2() * Main.rand.NextFloat(4.5f, 18.5f);
                vel.Y -= Main.rand.NextFloat(0.5f, 3.5f);

                int dustType = i % 5 == 0 ? DustID.CrimsonTorch : DustID.Blood;
                float scale = i % 3 == 0 ? Main.rand.NextFloat(2.0f, 2.8f) : Main.rand.NextFloat(1.4f, 2.1f);
                Dust d = Dust.NewDustPerfect(center + Main.rand.NextVector2Circular(18f, 18f), dustType, vel, 0, default, scale);
                d.noGravity = i % 4 == 0;
            }
        }

        if (Player.whoAmI != Main.myPlayer)
            return;

        _explosionDepth++;
        try
        {
            float rSq = OverkillExplosionRadius * OverkillExplosionRadius;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.whoAmI == killedTarget.whoAmI || npc.friendly || npc.dontTakeDamage || npc.immortal)
                    continue;

                if (Vector2.DistanceSquared(center, npc.Center) <= rSq)
                {
                    int preLife = Math.Max(0, npc.life);
                    int hitDir = npc.Center.X >= center.X ? 1 : -1;
                    bool isCrit = Main.rand.Next(100) < Player.GetTotalCritChance(DamageClass.Melee);

                    NPC.HitInfo hitInfo = npc.CalculateHitInfo(
                        splashDamage,
                        hitDir,
                        crit: isCrit,
                        knockBack: 6.5f,
                        damageType: DamageClass.Melee,
                        damageVariation: true,
                        luck: Player.luck
                    );

                    npc.StrikeNPC(hitInfo);
                    if (Main.netMode != NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hitInfo);

                    if (npc.life <= 0 && !npc.SpawnedFromStatue)
                    {
                        int chainOverkill = Math.Max(0, hitInfo.Damage - preLife);
                        if (chainOverkill > 0)
                            TriggerBloodTitheExplosion(npc, chainOverkill);
                    }
                }
            }
        }
        finally
        {
            _explosionDepth--;
        }
    }

    public override void UpdateDead()
    {
        BlasphemyStacks = 0;
        BlasphemyTimer = 0;
        _lifestealBucket = 0;
        _lifestealResetTimer = 0;
        ExplosionRings.Clear();
    }
}

public sealed class BlasphemousVfxLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.TryGetModPlayer(out BlasphemousPlayer bp)
        && bp.ExplosionRings.Count > 0;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out BlasphemousPlayer bp))
            return;

        for (int i = 0; i < bp.ExplosionRings.Count; i++)
        {
            BloodExplosionRing ring = bp.ExplosionRings[i];
            float progress = ring.Age / (float)ring.MaxAge;
            float fade = 1f - progress;

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: ring.WorldPos - Main.screenPosition,
                forwardRotation: progress * 0.8f,
                progress: progress,
                maxLengthPx: ring.MaxRadius * 1.15f,
                maxThicknessPx: 18f * fade,
                darkColor: new Color(20, 2, 7),
                glowColor: new Color(185, 14, 34),
                coreColor: new Color(255, 85, 105),
                opacity: 0.94f * fade
            );
        }
    }
}
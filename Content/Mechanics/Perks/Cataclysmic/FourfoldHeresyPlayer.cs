#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Mechanics.Perks
{
    public enum WeaponArchetype : byte
    {
        None = 0,
        Melee = 1,
        Ranged = 2,
        Magic = 3,
        Summon = 4
    }

    public sealed class FourfoldHeresyPlayer : ModPlayer
    {
        private readonly int[] _archetypeTimers = new int[5];
        private float _cachedLowestClassBonus;
        private int _cachedTotalArmorPen;

        public float LowestClassBonus => _cachedLowestClassBonus;
        public int TotalOccultArmorPen => _cachedTotalArmorPen;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(FourfoldHeresyPerk)) > 0;

        public int ActiveArchetypeCount
        {
            get
            {
                int count = 0;
                for (int i = 1; i <= 4; i++)
                {
                    if (_archetypeTimers[i] > 0)
                        count++;
                }
                return count;
            }
        }

        public bool IsArchetypeActive(WeaponArchetype archetype) =>
            archetype != WeaponArchetype.None && _archetypeTimers[(int)archetype] > 0;

        public float CurrentRotationMultiplier => ActiveArchetypeCount switch
        {
            >= 4 => FourfoldHeresyPerk.RotationMult4Classes,
            3 => FourfoldHeresyPerk.RotationMult3Classes,
            2 => FourfoldHeresyPerk.RotationMult2Classes,
            _ => 1f
        };

        public override void ResetEffects()
        {
            for (int i = 1; i <= 4; i++)
            {
                if (_archetypeTimers[i] > 0)
                    _archetypeTimers[i]--;
            }

            if (!HasPerk)
            {
                Array.Clear(_archetypeTimers);
                _cachedLowestClassBonus = 0f;
                _cachedTotalArmorPen = 0;
            }
        }

        public override void PostUpdateEquips()
        {
            if (!HasPerk)
                return;

            ref StatModifier melee = ref Player.GetDamage(DamageClass.Melee);
            ref StatModifier ranged = ref Player.GetDamage(DamageClass.Ranged);
            ref StatModifier magic = ref Player.GetDamage(DamageClass.Magic);
            ref StatModifier summon = ref Player.GetDamage(DamageClass.Summon);

            float mBonus = melee.Additive * melee.Multiplicative - 1f;
            float rBonus = ranged.Additive * ranged.Multiplicative - 1f;
            float magBonus = magic.Additive * magic.Multiplicative - 1f;
            float sBonus = summon.Additive * summon.Multiplicative - 1f;

            float sumBonus = mBonus + rBonus + magBonus + sBonus;
            float minBonus = Math.Max(0f, MathF.Min(MathF.Min(mBonus, rBonus), MathF.Min(magBonus, sBonus)));

            int builtClasses = 0;
            if (mBonus >= FourfoldHeresyPerk.MinActiveClassThreshold) builtClasses++;
            if (rBonus >= FourfoldHeresyPerk.MinActiveClassThreshold) builtClasses++;
            if (magBonus >= FourfoldHeresyPerk.MinActiveClassThreshold) builtClasses++;
            if (sBonus >= FourfoldHeresyPerk.MinActiveClassThreshold) builtClasses++;

            float pooledAdditive = sumBonus * FourfoldHeresyPerk.PoolingConversionRatio;
            float harmonyAdditive = minBonus * FourfoldHeresyPerk.LowestClassHarmonyMultiplier;
            float breadthAdditive = builtClasses * FourfoldHeresyPerk.ActiveClassFlatBonus;

            ref StatModifier occult = ref Player.GetDamage<OccultDamageClass>();
            occult += pooledAdditive + harmonyAdditive + breadthAdditive;
            occult.Flat += melee.Flat + ranged.Flat + magic.Flat + summon.Flat;

            // Обнуляем отдельные классовые бонусы, оставляя только общий OccultDamage
            melee = StatModifier.Default;
            ranged = StatModifier.Default;
            magic = StatModifier.Default;
            summon = StatModifier.Default;

            _cachedLowestClassBonus = minBonus;
            _cachedTotalArmorPen = FourfoldHeresyPerk.BaseOccultArmorPen
                + (int)MathF.Round((minBonus / 0.10f) * FourfoldHeresyPerk.ArmorPenPer10PercentLowestClass);

            Player.GetArmorPenetration<OccultDamageClass>() += _cachedTotalArmorPen;
        }

        public void RegisterArchetypeHit(WeaponArchetype archetype)
        {
            if (archetype == WeaponArchetype.None)
                return;

            _archetypeTimers[(int)archetype] = FourfoldHeresyPerk.RotationWindowTicks;
        }

        public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (!HasPerk)
                return;

            WeaponArchetype arch = item.GetGlobalItem<FourfoldHeresyGlobalItem>().OriginalArchetype;
            RegisterArchetypeHit(arch);
            ApplyOccultHitModifiers(target, ref modifiers);
        }

        public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (!HasPerk)
                return;

            WeaponArchetype arch = proj.GetGlobalProjectile<FourfoldHeresyGlobalProjectile>().OriginalArchetype;
            RegisterArchetypeHit(arch);
            ApplyOccultHitModifiers(target, ref modifiers);
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!HasPerk)
                return;

            WeaponArchetype arch = item.GetGlobalItem<FourfoldHeresyGlobalItem>().OriginalArchetype;
            target.GetGlobalNPC<FourfoldHeresyGlobalNPC>().ApplyConvergenceMark(target, arch, damageDone, Player.whoAmI);
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!HasPerk || proj.type == ModContent.ProjectileType<FourfoldDetonationProj>())
                return;

            WeaponArchetype arch = proj.GetGlobalProjectile<FourfoldHeresyGlobalProjectile>().OriginalArchetype;
            target.GetGlobalNPC<FourfoldHeresyGlobalNPC>().ApplyConvergenceMark(target, arch, damageDone, Player.whoAmI);
        }

        private void ApplyOccultHitModifiers(NPC target, ref NPC.HitModifiers modifiers)
        {
            float rotMult = CurrentRotationMultiplier;
            if (rotMult > 1f)
                modifiers.FinalDamage *= rotMult;

            // Процентное пробивание оставшейся брони сверх плоского ArmorPen
            int ignoredDefense = (int)MathF.Round(target.defense * FourfoldHeresyPerk.PercentArmorIgnore);
            if (ignoredDefense > 0)
                modifiers.Defense.Flat -= ignoredDefense;
        }

        public static WeaponArchetype ResolveArchetype(DamageClass dc)
        {
            if (dc.CountsAsClass(DamageClass.Melee)) return WeaponArchetype.Melee;
            if (dc.CountsAsClass(DamageClass.Ranged)) return WeaponArchetype.Ranged;
            if (dc.CountsAsClass(DamageClass.Magic)) return WeaponArchetype.Magic;
            if (dc.CountsAsClass(DamageClass.Summon)) return WeaponArchetype.Summon;
            return WeaponArchetype.None;
        }
    }

    public sealed class FourfoldHeresyGlobalItem : GlobalItem
    {
        public override bool InstancePerEntity => true;

        public DamageClass? OriginalDamageType;
        public WeaponArchetype OriginalArchetype;

        public override void SetDefaults(Item entity)
        {
            if (entity.damage > 0 && entity.DamageType != null)
            {
                OriginalDamageType = entity.DamageType;
                OriginalArchetype = FourfoldHeresyPlayer.ResolveArchetype(entity.DamageType);
            }
        }

        public override void UpdateInventory(Item item, Player player)
        {
            SyncItemDamageType(item, player);
        }

        public override void HoldItem(Item item, Player player)
        {
            SyncItemDamageType(item, player);
        }

        private void SyncItemDamageType(Item item, Player player)
        {
            if (item.damage <= 0 || OriginalDamageType == null)
                return;

            bool hasPerk = player.TryGetModPlayer(out FourfoldHeresyPlayer fp) && fp.HasPerk;
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();

            if (hasPerk)
            {
                if (item.DamageType != occult)
                    item.DamageType = occult;
            }
            else if (item.DamageType == occult)
            {
                item.DamageType = OriginalDamageType;
            }
        }
    }

    public sealed class FourfoldHeresyGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        public WeaponArchetype OriginalArchetype;

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (!projectile.friendly || projectile.hostile || projectile.damage <= 0)
                return;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return;

            Player owner = Main.player[projectile.owner];
            if (!owner.active)
                return;

            // Определяем исходный архетип до подмены на OccultDamageClass
            if (source is EntitySource_ItemUse itemSource && itemSource.Item != null)
            {
                OriginalArchetype = itemSource.Item.GetGlobalItem<FourfoldHeresyGlobalItem>().OriginalArchetype;
            }
            else if (source is EntitySource_Parent { Entity: Projectile parentProj })
            {
                OriginalArchetype = parentProj.GetGlobalProjectile<FourfoldHeresyGlobalProjectile>().OriginalArchetype;
            }

            if (OriginalArchetype == WeaponArchetype.None && projectile.DamageType != null)
                OriginalArchetype = FourfoldHeresyPlayer.ResolveArchetype(projectile.DamageType);

            if (owner.TryGetModPlayer(out FourfoldHeresyPlayer fp) && fp.HasPerk)
                projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        }
    }

    public sealed class FourfoldHeresyVisualSystem : ModSystem
    {
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int cursorIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Cursor"));
            if (cursorIndex == -1)
                cursorIndex = layers.Count;

            layers.Insert(cursorIndex, new LegacyGameInterfaceLayer(
                "helluvia01: Fourfold Heresy Quadrant Sigil",
                delegate
                {
                    Player player = Main.LocalPlayer;
                    if (player is { active: true, dead: false }
                        && player.TryGetModPlayer(out FourfoldHeresyPlayer fp)
                        && fp.HasPerk
                        && fp.ActiveArchetypeCount > 0)
                    {
                        DrawQuadrantSigil(Main.spriteBatch, player, fp);
                    }
                    return true;
                },
                InterfaceScaleType.UI
            ));
        }

        private static void DrawQuadrantSigil(SpriteBatch sb, Player player, FourfoldHeresyPlayer fp)
        {
            Vector2 center = Vector2.Transform(
                player.MountedCenter - Main.screenPosition,
                Main.GameViewMatrix.ZoomMatrix
            ) / Main.UIScale;

            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 dOrigin = diamond.Size() * 0.5f;
            Vector2 bOrigin = bloom.Size() * 0.5f;

            float time = Main.GlobalTimeWrappedHourly;
            int activeCount = fp.ActiveArchetypeCount;
            bool fullConvergence = activeCount >= 4;

            const float radius = 44f;
            float baseRot = time * (fullConvergence ? 1.35f : 0.55f);

            // 4 сектора вокруг персонажа: горят те архетипы, которые участвуют в текущей ротации
            for (int a = 1; a <= 4; a++)
            {
                bool lit = fp.IsArchetypeActive((WeaponArchetype)a);
                float angle = baseRot + MathHelper.PiOver2 * (a - 1);
                Vector2 pos = center + angle.ToRotationVector2() * radius;

                Color glowCol = fullConvergence
                    ? new Color(255, 55, 88)
                    : (lit ? new Color(225, 22, 52) : new Color(65, 10, 20));
                float opacity = lit ? (fullConvergence ? 0.95f : 0.72f) : 0.22f;

                if (lit)
                {
                    sb.Draw(
                        bloom, pos, null,
                        EffectDrawing.Emission(glowCol, opacity * 0.55f),
                        0f, bOrigin, (fullConvergence ? 30f : 22f) / bloom.Width,
                        SpriteEffects.None, 0f
                    );
                }

                sb.Draw(
                    diamond, pos, null,
                    EffectDrawing.Surface(new Color(8, 0, 2), opacity * 0.85f),
                    angle + MathHelper.PiOver2, dOrigin,
                    new Vector2(26f / diamond.Width, 6.5f / diamond.Height),
                    SpriteEffects.None, 0f
                );

                sb.Draw(
                    diamond, pos, null,
                    EffectDrawing.Emission(lit ? Color.White : glowCol, opacity),
                    angle + MathHelper.PiOver2, dOrigin,
                    new Vector2(22f / diamond.Width, (lit ? 3.2f : 1.8f) / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
    }
}
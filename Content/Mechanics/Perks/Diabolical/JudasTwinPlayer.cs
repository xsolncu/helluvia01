#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class JudasTwinPlayer : ModPlayer
    {
        private Vector2 _twinWorldPos;
        private Vector2 _twinVelocity;
        private float _hoverPhase;
        private float _combatVerticalOffset;
        private int _shiftDecisionTimer;
        private bool _twinInitialized;
        private bool _isVeiled;
        private float _veilProgress;
        private int _twinHitCooldown;
        private int _meleeEchoCooldown;
        private int _veilCooldown;
        private int _veilActiveTicks;

        public struct TwinLaunchSeal
        {
            public Vector2 WorldPos;
            public float AimRotation;
            public float SpinDirection;
            public int AgeTicks;
            public int MaxTicks;
        }
        public struct TwinMeleeSlash
        {
            public int ItemType;
            public int Stroke;
            public float Handedness;
            public float AimRotation;
            public int SwingDirection;
            public float ReachPx;
            public int AgeTicks;
            public int MaxTicks;
        }
        

        private readonly List<TwinMeleeSlash> _activeMeleeSlashes = new(4);
        private readonly HashSet<ModProjectile> _trackedSwingProjs = new();

        private readonly HashSet<int> _trackedSwingProjIds = new();
        public IReadOnlyList<TwinMeleeSlash> ActiveMeleeSlashes => _activeMeleeSlashes;

        private readonly List<TwinLaunchSeal> _activeLaunchSeals = new(8);
        private int _sealSpawnCooldown;

        public IReadOnlyList<TwinLaunchSeal> ActiveLaunchSeals => _activeLaunchSeals;


        public int VeilCooldown => _veilCooldown;
        public float VeilCooldownRatio => MathHelper.Clamp(
            _veilCooldown / (float)SchismOfTheJudasTwinPerk.VeilCooldownTicks, 0f, 1f
        );
        public float VeilRemainingRatio => _isVeiled
            ? MathHelper.Clamp(1f - _veilActiveTicks / (float)SchismOfTheJudasTwinPerk.MaxVeilDurationTicks, 0f, 1f)
            : 0f;

        public Vector2 TwinWorldPos => _twinWorldPos;
        public Vector2 TwinVelocity => _twinVelocity;
        public float VeilProgress => _veilProgress;
        public bool IsTwinIntangible => _veilProgress >= SchismOfTheJudasTwinPerk.VeilIntangibleThreshold;
        public bool IsTwinActiveAndManifested => HasPerk && _twinInitialized && !IsTwinIntangible;
        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(SchismOfTheJudasTwinPerk)) > 0;

        public override void ResetEffects()
        {
            if (_twinHitCooldown > 0) _twinHitCooldown--;
            if (_meleeEchoCooldown > 0) _meleeEchoCooldown--;
            if (_sealSpawnCooldown > 0) _sealSpawnCooldown--;
            for (int i = _activeMeleeSlashes.Count - 1; i >= 0; i--)
            {
                TwinMeleeSlash slash = _activeMeleeSlashes[i];
                slash.AgeTicks++;
                if (slash.AgeTicks >= slash.MaxTicks)
                    _activeMeleeSlashes.RemoveAt(i);
                else
                    _activeMeleeSlashes[i] = slash;
            }

            for (int i = _activeLaunchSeals.Count - 1; i >= 0; i--)
            {
                TwinLaunchSeal seal = _activeLaunchSeals[i];
                seal.AgeTicks++;
                if (seal.AgeTicks >= seal.MaxTicks)
                    _activeLaunchSeals.RemoveAt(i);
                else
                    _activeLaunchSeals[i] = seal;
            }

            if (_veilCooldown > 0)
            {
                _veilCooldown--;
                if (_veilCooldown == 0 && HasPerk && !Main.dedServ && Player.whoAmI == Main.myPlayer)
                {
                    SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = -0.65f, Volume = 0.45f }, _twinWorldPos);
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.CrimsonNeedle,
                        _twinWorldPos,
                        count: 6,
                        minSpeed: 2f,
                        maxSpeed: 6f,
                        minScale: 0.7f,
                        maxScale: 0.95f
                    );
                }
            }

            if (!HasPerk)
            {
                _twinInitialized = false;
                _isVeiled = false;
                _veilProgress = 0f;
                _veilCooldown = 0;
                _twinHitCooldown = 0;
            }
        }

        private void UpdateVeilHotkeyState()
        {
            bool wantVeil = JudasTwinKeybindSystem.VeilTwinKeybind?.Current ?? false;

            if (_isVeiled)
            {
                _veilActiveTicks++;
                if (!wantVeil || _veilActiveTicks >= SchismOfTheJudasTwinPerk.MaxVeilDurationTicks)
                {
                    _isVeiled = false;
                    _veilActiveTicks = 0;
                    _veilCooldown = SchismOfTheJudasTwinPerk.VeilCooldownTicks;
                    SpawnVeilTransitionBurst(_twinWorldPos, hiding: false);
                }
            }
            else if (wantVeil && _veilCooldown <= 0)
            {
                _isVeiled = true;
                _veilActiveTicks = 0;
                SpawnVeilTransitionBurst(_twinWorldPos, hiding: true);
            }

            float targetVeil = _isVeiled ? 1f : 0f;
            float delta = targetVeil - _veilProgress;
            float maxStep = SchismOfTheJudasTwinPerk.VeilTransitionSpeed;
            _veilProgress = Math.Abs(delta) <= maxStep
                ? targetVeil
                : _veilProgress + Math.Sign(delta) * maxStep;
        }
        public override void PostUpdate()
        {
            if (!HasPerk || Player.dead || !Player.active)
                return;

            if (Player.whoAmI != Main.myPlayer)
                return;

            UpdateVeilHotkeyState();
            UpdateTacticalHoverPosition();
            if (IsTwinActiveAndManifested)
            {
                bool spawnedFromSwingProj = false;

                // 1. Отслеживаем каждый новый экземпляр MeleeSwingProjectile (работает на всех шагах комбо при зажатой ЛКМ)
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (!p.active || p.owner != Player.whoAmI || p.ModProjectile is not MeleeSwingProjectile swingModProj)
                        continue;

                    if (_trackedSwingProjs.Add(swingModProj))
                    {
                        spawnedFromSwingProj = true;

                        int bladeType = (int)p.ai[2];
                        int stroke = (int)p.ai[0];
                        int duration = Math.Max(6, (int)p.ai[1]);

                        MeleeWeaponProfile? profile = MeleeWeaponProfile.For(bladeType);
                        bool isAlternate = profile?.Alternate != null && stroke == profile.ComboCount;
                        MeleeStroke? move = profile == null
                            ? null
                            : (isAlternate ? profile.Alternate : profile.Primary(stroke));

                        if (move is { ContactDamage: false })
                            continue;

                        Vector2 toCursor = Main.MouseWorld - _twinWorldPos;
                        float aimRot = toCursor.LengthSquared() > 4f
                            ? toCursor.ToRotation()
                            : (Player.direction >= 0 ? 0f : MathHelper.Pi);

                        float handedness = (MathF.Cos(aimRot) >= 0f ? 1f : -1f) * Player.gravDir;
                        float swept = move is { Follow: float follow, Drawn: float drawn } ? (follow - drawn) * handedness : 0f;
                        int swingDir = swept != 0f ? Math.Sign(swept) : (MathF.Cos(aimRot) >= 0f ? 1 : -1);

                        float itemScale = p.velocity.Length() > 0.01f ? p.velocity.Length() : 1f;
                        float edgeLength = (profile?.Length ?? 40f) * (profile?.Scale ?? 1f) * itemScale;
                        float reach = Math.Clamp(edgeLength * 1.18f, 84f, 270f);

                        if (_activeMeleeSlashes.Count >= 4)
                            _activeMeleeSlashes.RemoveAt(0);

                        _activeMeleeSlashes.Add(new TwinMeleeSlash
                        {
                            ItemType = bladeType > 0 ? bladeType : Player.HeldItem.type,
                            Stroke = stroke,
                            Handedness = handedness,
                            AimRotation = aimRot,
                            SwingDirection = swingDir,
                            ReachPx = reach,
                            AgeTicks = 0,
                            MaxTicks = duration
                        });
                    }
                }

                _trackedSwingProjs.RemoveWhere(mp => mp.Projectile is not { active: true });

                // 2. Фолбэк для ванильных мечей без MeleeSwingProjectile
                if (!spawnedFromSwingProj && Player.ItemAnimationJustStarted)
                {
                    Item held = Player.HeldItem;
                    if (held is { IsAir: false, damage: > 0 }
                        && held.DamageType.CountsAsClass(DamageClass.Melee)
                        && held.shoot == ProjectileID.None)
                    {
                        Vector2 toCursor = Main.MouseWorld - _twinWorldPos;
                        float aimRot = toCursor.LengthSquared() > 4f
                            ? toCursor.ToRotation()
                            : (Player.direction >= 0 ? 0f : MathHelper.Pi);

                        float handedness = (MathF.Cos(aimRot) >= 0f ? 1f : -1f) * Player.gravDir;
                        int dir = MathF.Cos(aimRot) >= 0f ? 1 : -1;
                        float reach = Math.Clamp(held.Size.Length() * held.scale * 1.35f, 76f, 195f);
                        int duration = Math.Clamp(Player.itemAnimationMax, 12, 26);

                        if (_activeMeleeSlashes.Count >= 4)
                            _activeMeleeSlashes.RemoveAt(0);

                        _activeMeleeSlashes.Add(new TwinMeleeSlash
                        {
                            ItemType = held.type,
                            Stroke = -1,
                            Handedness = handedness,
                            AimRotation = aimRot,
                            SwingDirection = dir,
                            ReachPx = reach,
                            AgeTicks = 0,
                            MaxTicks = duration
                        });
                    }
                }
            }

            if (!IsTwinIntangible && _twinHitCooldown <= 0)
                CheckHostileProjectilesHittingTwin();
        }

        private void UpdateTacticalHoverPosition()
        {
            _hoverPhase += 0.055f;

            // Определяем сторону взгляда (по прицелу в бою или направлению персонажа)
            int facingDir = Math.Abs(Main.MouseWorld.X - Player.MountedCenter.X) > 12f
                ? (Main.MouseWorld.X >= Player.MountedCenter.X ? 1 : -1)
                : Player.direction;

            // Ищем ближайшего босса или активного врага, чтобы выстроить фланговый угол по Y
            NPC? threat = FindCombatThreat(SchismOfTheJudasTwinPerk.CombatSenseRadiusPx);

            if (threat != null)
            {
                _shiftDecisionTimer--;
                if (_shiftDecisionTimer <= 0)
                {
                    // Перестраиваемся по вертикали каждые 1.2–2.2 сек, как The Twins:
                    // если цель выше игрока — дух уходит ниже (или меняет эшелон), создавая вилку огня
                    _shiftDecisionTimer = Main.rand.Next(75, 135);
                    float relY = threat.Center.Y - Player.MountedCenter.Y;
                    float desiredSign = Math.Abs(relY) > 48f
                        ? -Math.Sign(relY)
                        : (_combatVerticalOffset >= 0f ? -1f : 1f);

                    _combatVerticalOffset = desiredSign * SchismOfTheJudasTwinPerk.CombatVerticalShiftPx
                        * Main.rand.NextFloat(0.65f, 1.05f);
                }
            }
            else
            {
                _shiftDecisionTimer = 0;
                _combatVerticalOffset = MathHelper.Lerp(_combatVerticalOffset, 0f, 0.06f);
            }

            // Мягкое органичное покачивание по «восьмёрке» + реакция на вертикальную скорость игрока
            float swayX = MathF.Sin(_hoverPhase * 0.85f) * 9f;
            float swayY = MathF.Sin(_hoverPhase * 1.7f) * 11f;
            float velocityLagY = MathHelper.Clamp(-Player.velocity.Y * 2.2f, -28f, 28f);

            Vector2 desiredPos = Player.MountedCenter + new Vector2(
                -facingDir * SchismOfTheJudasTwinPerk.BehindBackOffsetPx + swayX,
                SchismOfTheJudasTwinPerk.BaseHoverOffsetYPx + _combatVerticalOffset + swayY + velocityLagY
            );

            if (!_twinInitialized)
            {
                _twinInitialized = true;
                _twinWorldPos = desiredPos;
                _twinVelocity = Vector2.Zero;
            }
            else
            {
                Vector2 prev = _twinWorldPos;
                _twinWorldPos = Vector2.Lerp(_twinWorldPos, desiredPos, SchismOfTheJudasTwinPerk.TwinFollowSmoothing);
                _twinVelocity = _twinWorldPos - prev;
            }

            // Дымный шлейф тьмы и пепла
            if (!Main.dedServ && !IsTwinIntangible)
            {
                if (Main.rand.NextBool(3))
                {
                    ParticleSystem.Spawn(
                        ParticlePresets.AbyssAsh,
                        _twinWorldPos + Main.rand.NextVector2Circular(12f, 16f),
                        -_twinVelocity * 0.22f + new Vector2(0f, -0.6f),
                        scaleMult: 0.78f,
                        lifetimeOverride: 14
                    );
                }

                if (Main.rand.NextBool(2))
                {
                    Dust smoke = Dust.NewDustPerfect(
                        _twinWorldPos + Main.rand.NextVector2Circular(14f, 18f),
                        DustID.Smoke,
                        -_twinVelocity * 0.28f + new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-1.1f, -0.2f)),
                        Alpha: 145,
                        newColor: new Color(10, 2, 6),
                        Scale: Main.rand.NextFloat(1.05f, 1.55f)
                    );
                    smoke.noGravity = true;
                }
            }
            if (!Main.dedServ && !IsTwinIntangible && Main.GameUpdateCount % 14 == 0)
            {
                ScreenPostProcessSystem.RequestFocusWarp(
                    _twinWorldPos,
                    strength: 0.24f,
                    powerScale: 0.11f,
                    maxRadius: 0.14f,
                    chroma: 0.22f
                );
            }
            if (!Main.dedServ)
            {
                float manifest = 1f - _veilProgress;
                float time = Main.GlobalTimeWrappedHourly;

                // 1. Зловещий багрово-рубиновый свет от самой тени (притухает при уходе в тень)
                float pulse = 0.88f + 0.12f * MathF.Sin(time * 7f);
                Vector3 twinLight = new Vector3(0.95f, 0.09f, 0.22f) * (0.25f + 0.75f * manifest) * pulse;
                Lighting.AddLight(_twinWorldPos, twinLight);

                // 2. Свет от бегущей искры (CrossFlare) и молний вдоль нити души
                if (manifest > 0.15f)
                {
                    float pingPong = 0.5f - 0.5f * MathF.Cos(time * 4.2f);
                    Vector2 sparkWorldPos = Vector2.Lerp(Player.MountedCenter, _twinWorldPos, pingPong);
                    Lighting.AddLight(sparkWorldPos, new Vector3(0.65f, 0.06f, 0.15f) * manifest);
                }

                // 3. Яркие багровые вспышки от открытых сатанинских печатей при выстрелах
                for (int i = 0; i < _activeLaunchSeals.Count; i++)
                {
                    var seal = _activeLaunchSeals[i];
                    float fade = MathF.Sin(Math.Clamp(seal.AgeTicks / (float)seal.MaxTicks, 0f, 1f) * MathHelper.Pi);
                    Lighting.AddLight(seal.WorldPos, new Vector3(1.15f, 0.12f, 0.26f) * fade);
                }

                // 4. Подсветка дуги взмаха ближнего боя у тени
                for (int i = 0; i < _activeMeleeSlashes.Count; i++)
                {
                    var slash = _activeMeleeSlashes[i];
                    float fade = MathF.Sin(Math.Clamp(slash.AgeTicks / (float)slash.MaxTicks, 0f, 1f) * MathHelper.Pi);
                    Vector2 bladeTipWorld = _twinWorldPos + slash.AimRotation.ToRotationVector2() * (slash.ReachPx * 0.65f);
                    Lighting.AddLight(bladeTipWorld, new Vector3(1.05f, 0.10f, 0.22f) * fade);
                }
            }
        }

        private NPC? FindCombatThreat(float maxRadius)
        {
            NPC? best = null;
            float bestScore = maxRadius * maxRadius;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.CountsAsACritter)
                    continue;

                float dSq = Vector2.DistanceSquared(Player.MountedCenter, n.Center);
                if (dSq > maxRadius * maxRadius)
                    continue;

                // Боссам отдаём приоритет
                float score = n.boss ? dSq * 0.15f : dSq;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = n;
                }
            }

            return best;
        }

        private void CheckHostileProjectilesHittingTwin()
        {
            Rectangle twinRect = new(
                (int)(_twinWorldPos.X - SchismOfTheJudasTwinPerk.TwinHitboxHalfWidthPx),
                (int)(_twinWorldPos.Y - SchismOfTheJudasTwinPerk.TwinHitboxHalfHeightPx),
                (int)(SchismOfTheJudasTwinPerk.TwinHitboxHalfWidthPx * 2f),
                (int)(SchismOfTheJudasTwinPerk.TwinHitboxHalfHeightPx * 2f)
            );

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile proj = Main.projectile[i];
                if (!proj.active || !proj.hostile || proj.friendly || proj.damage <= 0)
                    continue;

                if (proj.Colliding(proj.Hitbox, twinRect) != true)
                    continue;

                int transferredDamage = Math.Max(1, (int)MathF.Round(proj.damage * 2f * SchismOfTheJudasTwinPerk.TwinDamageTransferRatio));
                int hitDir = proj.velocity.X >= 0f ? 1 : -1;

                _twinHitCooldown = SchismOfTheJudasTwinPerk.TwinHitCooldownTicks;

                if (proj.penetrate == 1)
                    proj.Kill();

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.NPCHit54 with { Pitch = 0.25f, Volume = 0.85f }, _twinWorldPos);
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.CrimsonNeedle,
                        _twinWorldPos,
                        count: 16,
                        minSpeed: 6f,
                        maxSpeed: 18f,
                        minScale: 0.95f,
                        maxScale: 1.4f
                    );
                    ScreenPostProcessSystem.RequestFocusWarp(
                        _twinWorldPos,
                        strength: 0.65f,
                        powerScale: 0.18f,
                        maxRadius: 0.34f,
                        chroma: 0.45f
                    );
                    CovenantVisualSystem.SpawnHurtSharpCross(
                        _twinWorldPos,
                        maxLength: 170f,
                        thickness: 7.5f,
                        aberrationOffset: 5f,
                        durationTicks: 26
                    );
                }

                Player.Hurt(
                    PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{Player.name}'s Judas Twin was shattered by hostile fire.")),
                    transferredDamage,
                    hitDir,
                    dodgeable: true
                );
                break;
            }
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (proj.hostile || !proj.friendly)
                return;

            if (proj.TryGetGlobalProjectile(out JudasTwinGlobalProjectile? twinProj) && twinProj.IsJudasTwinProjectile)
                return;

            if (proj.ModProjectile is MeleeSwingProjectile)
            {
                int bladeType = (int)proj.ai[2];
                MeleeWeaponProfile? profile = MeleeWeaponProfile.For(bladeType);
                float edgeLength = (profile?.Length ?? 40f) * proj.scale;
                TryTriggerTwinMeleeEcho(target, hit, damageDone, edgeLength);
                return;
            }

            if (proj.DamageType.CountsAsClass(DamageClass.Melee)
                && (Player.heldProj == proj.whoAmI || proj.aiStyle == ProjAIStyleID.HeldProjectile))
            {
                float weaponReach = Math.Max(proj.width, proj.height) * proj.scale;
                TryTriggerTwinMeleeEcho(target, hit, damageDone, weaponReach);
            }
        }
        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            TryTriggerTwinMeleeEcho(target, hit, damageDone, item.Size.Length() * item.scale);
        }
        private void TryTriggerTwinMeleeEcho(NPC primaryTarget, NPC.HitInfo hit, int damageDone, float weaponReachPx)
        {
            if (!IsTwinActiveAndManifested || _meleeEchoCooldown > 0 || primaryTarget.friendly || primaryTarget.CountsAsACritter)
                return;

            _meleeEchoCooldown = Math.Max(8, Player.itemAnimationMax / 2);

            // Радиус удара тени = длина клинка + запас на позицию за спиной игрока
            float echoRadius = Math.Clamp(weaponReachPx * 1.65f + 170f, 300f, 540f);
            NPC? twinTarget = FindNearestEnemyNear(_twinWorldPos, echoRadius)
                ?? (Vector2.DistanceSquared(_twinWorldPos, primaryTarget.Center) <= echoRadius * echoRadius ? primaryTarget : null);

            if (twinTarget == null)
                return;

            int echoDmg = Math.Max(1, (int)MathF.Round(damageDone * SchismOfTheJudasTwinPerk.TwinMeleeEchoDamageRatio));
            twinTarget.SimpleStrikeNPC(echoDmg, hit.HitDirection, crit: hit.Crit, knockBack: hit.Knockback * 0.5f, damageType: DamageClass.Melee);

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, twinTarget.Center, 10, 5f, 14f, 0.9f, 1.3f);

                // Если визуальный взмах ещё не запущен (например, при авто-атаке кастомным heldProj), запускаем его в сторону цели
                if (_activeMeleeSlashes.Count == 0 && Player.HeldItem is { IsAir: false } held)
                {
                    Vector2 toTarget = twinTarget.Center - _twinWorldPos;
                    float aimRot = toTarget.LengthSquared() > 4f ? toTarget.ToRotation() : 0f;
                    int dir = MathF.Cos(aimRot) >= 0f ? 1 : -1;
                    float reach = Math.Clamp(held.Size.Length() * held.scale * 1.15f, 58f, 145f);

                    _activeMeleeSlashes.Add(new TwinMeleeSlash
                    {
                        ItemType = held.type,
                        AimRotation = aimRot,
                        SwingDirection = dir,
                        ReachPx = reach,
                        AgeTicks = 0,
                        MaxTicks = Math.Clamp(Player.itemAnimationMax, 12, 26)
                    });
                }
            }
        }
        private static NPC? FindNearestEnemyNear(Vector2 pos, float maxRadius)
        {
            NPC? best = null;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.CountsAsACritter)
                    continue;

                float dSq = Vector2.DistanceSquared(pos, n.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = n;
                }
            }
            return best;
        }

        private static void SpawnVeilTransitionBurst(Vector2 worldPos, bool hiding)
        {
            if (Main.dedServ)
                return;

            SoundEngine.PlaySound(
                (hiding ? SoundID.Item8 : SoundID.Item71) with { Pitch = hiding ? -0.35f : 0.25f, Volume = 0.65f },
                worldPos
            );

            ParticleSystem.SpawnBurst(
                ParticlePresets.AbyssAsh,
                worldPos,
                count: 14,
                minSpeed: 2.5f,
                maxSpeed: 9f,
                minScale: 0.95f,
                maxScale: 1.45f
            );

            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonNeedle,
                worldPos,
                count: 8,
                minSpeed: 4f,
                maxSpeed: 12f,
                minScale: 0.8f,
                maxScale: 1.15f
            );
        }
        public void NotifyTwinFiredShot(Vector2 muzzleWorldPos, float aimRotation)
        {
            if (Main.dedServ || _sealSpawnCooldown > 0)
                return;

            _sealSpawnCooldown = 6;

            if (_activeLaunchSeals.Count >= 8)
                _activeLaunchSeals.RemoveAt(0);

            _activeLaunchSeals.Add(new TwinLaunchSeal
            {
                WorldPos = muzzleWorldPos,
                AimRotation = aimRotation,
                SpinDirection = Main.rand.NextBool() ? 1f : -1f,
                AgeTicks = 0,
                MaxTicks = 18
                
            });
            Lighting.AddLight(muzzleWorldPos, new Vector3(1.35f, 0.16f, 0.32f));
            // Лёгкое искажение пространства в момент открытия портала выстрела
            ScreenPostProcessSystem.RequestFocusWarp(
                muzzleWorldPos,
                strength: 0.36f,
                powerScale: 0.14f,
                maxRadius: 0.15f,
                chroma: 0.30f
            );

            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonNeedle,
                muzzleWorldPos,
                count: 6,
                minSpeed: 3.5f,
                maxSpeed: 10f,
                minScale: 0.7f,
                maxScale: 1.05f
            );
        }
    }

        public sealed class JudasTwinGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        private static bool _isSpawningTwinShot;
        public bool IsJudasTwinProjectile;

        private Vector2 _savedOwnerPos;
        private int _savedHeldProj;
        private bool _shiftedAnchorThisTick;
        public const string TwinShotSourceContext = "helluvia01:JudasTwinShot";
    
        /// Возвращает true, если снаряд создан тенью Иуды или является дочерним снарядом её атаки.
        /// Безопасно вызывать в любом хуке, включая OnSpawn до завершения инициализации.
        public static bool IsFromJudasTwin(Projectile projectile, IEntitySource? source = null)
        {
            if (_isSpawningTwinShot)
                return true;

            if (projectile.TryGetGlobalProjectile(out JudasTwinGlobalProjectile? twin) && twin.IsJudasTwinProjectile)
                return true;

            if (source is EntitySource_Misc { Context: TwinShotSourceContext })
                return true;

            if (source is EntitySource_Parent { Entity: Projectile parent }
                && parent.TryGetGlobalProjectile(out JudasTwinGlobalProjectile? parentTwin)
                && parentTwin.IsJudasTwinProjectile)
            {
                return true;
            }

            return false;
        }

        public static bool IsTetheredWeapon(Projectile projectile)
        {
            return projectile.aiStyle is ProjAIStyleID.Yoyo or ProjAIStyleID.Flail
                || ProjectileID.Sets.YoyosLifeTimeMultiplier[projectile.type] > 0f;
        }
        public static bool IsYoyo(Projectile projectile)
        {
            return projectile.aiStyle == ProjAIStyleID.Yoyo
                || ProjectileID.Sets.YoyosLifeTimeMultiplier[projectile.type] > 0f;
        }

        

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            // 1. Дочерние снаряды самой тени (лепестки, пузыри, противовесы) наследуют метку и не клонируются повторно
            if (source is EntitySource_Parent { Entity: Projectile parentProj }
                && parentProj.TryGetGlobalProjectile(out JudasTwinGlobalProjectile? parentTwin)
                && parentTwin.IsJudasTwinProjectile)
            {
                IsJudasTwinProjectile = true;
                return;
            }

            if (_isSpawningTwinShot || IsJudasTwinProjectile)
                return;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers || projectile.owner != Main.myPlayer)
                return;

            Player owner = Main.player[projectile.owner];
            if (!owner.active || !owner.TryGetModPlayer(out JudasTwinPlayer jp) || !jp.IsTwinActiveAndManifested)
                return;

            if (!CanMirrorProjectile(projectile, source, owner))
                return;

            float speed = projectile.velocity.Length();
            Vector2 toCursor = Main.MouseWorld - jp.TwinWorldPos;
            Vector2 aimDir = toCursor.SafeNormalize(projectile.velocity.SafeNormalize(Vector2.UnitX));

            if (IsYoyo(projectile))
            {
                NPC? initialTarget = FindYoyoAutoAimTarget(projectile, owner, jp.TwinWorldPos);
                if (initialTarget != null)
                    aimDir = (initialTarget.Center - jp.TwinWorldPos).SafeNormalize(aimDir);
            }

            Vector2 twinVel = speed > 0.05f ? aimDir * speed : Vector2.Zero;

            // Йо-йо и цепы стартуют прямо из центра тени, остальные выстрелы — из печати перед ней
            bool isTethered = IsTetheredWeapon(projectile);
            Vector2 spawnPos = isTethered ? jp.TwinWorldPos : jp.TwinWorldPos + aimDir * 28f;

            int twinDamage = Math.Max(1, (int)MathF.Round(projectile.damage * SchismOfTheJudasTwinPerk.TwinMirrorDamageRatio));

            _isSpawningTwinShot = true;
            int prevHeldProj = owner.heldProj;
            try
            {
                int idx = Projectile.NewProjectile(
                    owner.GetSource_Misc("helluvia01:TwinShotSourceContext"),
                    spawnPos,
                    twinVel,
                    projectile.type,
                    twinDamage,
                    projectile.knockBack * 0.75f,
                    owner.whoAmI,
                    projectile.ai[0],
                    projectile.ai[1],
                    projectile.ai[2]
                );

                if (!isTethered)
                    jp.NotifyTwinFiredShot(spawnPos, aimDir.ToRotation());

                if (idx >= 0 && idx < Main.maxProjectiles)
                {
                    Projectile twinProj = Main.projectile[idx];
                    twinProj.scale = projectile.scale * 0.94f;
                    twinProj.GetGlobalProjectile<JudasTwinGlobalProjectile>().IsJudasTwinProjectile = true;
                    
                }
            }
            finally
            {
                // Не даём дублю перехватить heldProj основного оружия игрока
                owner.heldProj = prevHeldProj;
                _isSpawningTwinShot = false;
            }
        }

        private static bool CanMirrorProjectile(Projectile projectile, IEntitySource source, Player owner)
        {
            if (!projectile.friendly || projectile.hostile || projectile.damage <= 0)
                return false;

            if (projectile.npcProj || projectile.trap)
                return false;

            if (projectile.minion || projectile.sentry || projectile.ContinuouslyUpdateDamageStats)
                return false;

            if (projectile.bobber || Main.projPet[projectile.type] || ProjectileID.Sets.LightPet[projectile.type])
                return false;

            if (projectile.type == ProjectileID.FallingStar)
                return false;

            if (projectile.ModProjectile is MeleeSwingProjectile)
                return false;

            bool isTethered = IsTetheredWeapon(projectile);

            // Обычные HeldProjectile (взмахи мечей/копий) отсекаем, но йо-йо и цепы пропускаем
            if (!isTethered && (owner.heldProj == projectile.whoAmI || projectile.aiStyle == ProjAIStyleID.HeldProjectile))
                return false;

            if (projectile.aiStyle is ProjAIStyleID.Hook
                or ProjAIStyleID.Bobber
                or ProjAIStyleID.Pet
                or ProjAIStyleID.Harpoon
                or ProjAIStyleID.Explosive)
            {
                return false;
            }

            if (projectile.DamageType == DamageClass.Default)
                return false;

            if (source is EntitySource_ItemUse itemSource)
            {
                Item item = itemSource.Item;
                if (item == null || item.IsAir || item.damage <= 0 || item.accessory)
                    return false;

                if (item.pick > 0 || item.axe > 0 || item.hammer > 0 || item.createTile >= 0 || item.createWall >= 0)
                    return false;

                return true;
            }

            if (source is EntitySource_Parent { Entity: Projectile parent })
            {
                return parent.active
                    && parent.friendly
                    && !parent.hostile
                    && !parent.npcProj
                    && !parent.trap
                    && parent.owner == owner.whoAmI;
            }

            return false;
        }

        public override bool PreAI(Projectile projectile)
        {
            _shiftedAnchorThisTick = false;

            if (!IsJudasTwinProjectile || !IsTetheredWeapon(projectile))
                return true;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return true;

            Player owner = Main.player[projectile.owner];
            if (!owner.active || owner.dead || !owner.TryGetModPlayer(out JudasTwinPlayer jp) || !jp.IsTwinActiveAndManifested)
            {
                // Если дух ушёл в тень по хоткею — отзываем его йо-йо/цеп
                projectile.Kill();
                return false;
            }

            // Временно переносим центр игрока в позицию тени на время расчёта физики йо-йо/цепа
            _savedOwnerPos = owner.position;
            _savedHeldProj = owner.heldProj;
            owner.position += jp.TwinWorldPos - owner.MountedCenter;
            _shiftedAnchorThisTick = true;

            return true;
        }

        public override void PostAI(Projectile projectile)
        {
            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return;

            Player owner = Main.player[projectile.owner];

            if (_shiftedAnchorThisTick)
                {
                    if (!Main.dedServ)
                        Lighting.AddLight(projectile.Center, new Vector3(0.85f, 0.08f, 0.18f));

                    if (IsYoyo(projectile) && projectile.ai[0] >= 0f && owner.channel && owner.TryGetModPlayer(out JudasTwinPlayer jp))
                        ApplyTwinYoyoAutoAim(projectile, owner, jp.TwinWorldPos);

                    owner.position = _savedOwnerPos;
                    owner.heldProj = _savedHeldProj;
                    _shiftedAnchorThisTick = false;
                }
            else if (IsJudasTwinProjectile && !IsTetheredWeapon(projectile) && owner.heldProj == projectile.whoAmI)
            {
                projectile.Kill();
            }
        }

        private static float GetYoyoMaxReachPx(Projectile projectile, Player owner)
        {
            float baseRange = ProjectileID.Sets.YoyosMaximumRange[projectile.type];
            if (baseRange <= 0f)
                baseRange = 220f;

            if (owner.yoyoString)
                baseRange += 160f;

            return baseRange;
        }

        private static NPC? FindYoyoAutoAimTarget(Projectile projectile, Player owner, Vector2 anchorWorldPos)
        {
            float maxReach = GetYoyoMaxReachPx(projectile, owner) + 48f;
            float maxReachSq = maxReach * maxReach;

            NPC? bestTarget = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || !npc.CanBeChasedBy(projectile))
                    continue;

                // Проверяем, дотянется ли нить от духа до врага
                float distFromTwinSq = Vector2.DistanceSquared(anchorWorldPos, npc.Center);
                if (distFromTwinSq > maxReachSq)
                    continue;

                // Приоритет ближайшим к самому шару врагам + бонус боссам
                float distFromYoyo = Vector2.Distance(projectile.Center, npc.Center);
                float score = distFromYoyo * (npc.boss ? 0.65f : 1f);

                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = npc;
                }
            }

            return bestTarget;
        }

        private static void ApplyTwinYoyoAutoAim(Projectile projectile, Player owner, Vector2 anchorWorldPos)
        {
            NPC? target = FindYoyoAutoAimTarget(projectile, owner, anchorWorldPos);
            if (target == null)
                return;

            float topSpeed = ProjectileID.Sets.YoyosTopSpeed[projectile.type];
            if (topSpeed <= 0f)
                topSpeed = 14f;

            // Лёгкое упреждение по скорости цели, чтобы шар не отставал от быстрых боссов
            Vector2 aimPoint = target.Center + target.velocity * 2.5f;
            Vector2 toTarget = aimPoint - projectile.Center;
            float dist = toTarget.Length();

            if (dist > 2f)
            {
                // При подлёте вплотную снижаем скорость, чтобы шар "сидел" на хитбоксе, а не пролетал мимо
                float desiredSpeed = Math.Min(topSpeed * 1.15f, dist * 0.45f);
                Vector2 desiredVel = (toTarget / dist) * desiredSpeed;
                projectile.velocity = Vector2.Lerp(projectile.velocity, desiredVel, 0.30f);
            }
            else
            {
                projectile.velocity *= 0.65f;
            }
        }
        
    }
}
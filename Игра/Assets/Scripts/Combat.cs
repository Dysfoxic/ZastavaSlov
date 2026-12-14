using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    internal sealed partial class Battle
    {
        private const float DefaultRange = 2.45f;
        private const float ProjectileSpeed = 11f;
        public const float HarvesterRange = 2.05f;

        private IEnumerable<(Effect effect, float scale)> EffectsOf(Structure building)
        {
            foreach (var effect in Catalog.Effects(building.Origin.Reading.effects))
                yield return (effect, 1);
            foreach (var mod in building.Mods)
                if (mod != null)
                    foreach (var effect in Catalog.Effects(mod.Reading.effects))
                        yield return (effect, mod.Scale);
            foreach (var field in building.FieldWords)
                foreach (var effect in field.Effects)
                    yield return (effect, 1);
        }

        private float Stat(Structure building, string id)
        {
            return EffectsOf(building).Where(item => item.effect.id == id).Sum(item => item.effect.value * item.scale);
        }

        public float MaxHp(Structure building) => ((building.IsTower ? building.Origin.Reading.health : 100)
            + Stat(building, "health")) * (1 + bonuses.Health / 100);
        public float BonusDamage(Structure building) => Stat(building, "damage") + building.Origin.LetterDamage
            + building.Mods.Where(mod => mod != null).Sum(mod => mod.LetterDamage);
        public float Damage(Structure building) => WeaponDamage(building, building.Origin.Reading.damage);
        private float WeaponDamage(Structure building, float baseDamage) => (baseDamage + BonusDamage(building)) * (1 + bonuses.Damage / 100);
        public float AttackInterval(Structure building, float baseInterval) => baseInterval / (1 + (Stat(building, "attack_rate") + bonuses.AttackRate) / 100);
        public float AttackRange(Structure building, Effect weapon = null) =>
            (weapon?.distance ?? (building.IsTower ? DefaultRange : 0)) + Stat(building, "range") + bonuses.Range;
        public float OnHitSlow(Structure building) => EffectsOf(building).Where(item => item.effect.id == "slow_on_hit")
            .Select(item => item.effect.value * item.scale + Stat(building, "slow_strength")).DefaultIfEmpty().Max();
        public float Armor(Structure building) => Stat(building, "armor") + building.Guard.Strength + bonuses.Armor
            + NearbyAura(building, "armor_aura", null, null);

        private float NearbyAura(Structure target, string id, string radiusBonus, string amountBonus)
        {
            float strongest = 0;
            foreach (var source in Structures)
            {
                if (source == target || source.Hp <= 0)
                    continue;
                foreach (var (effect, scale) in EffectsOf(source))
                    if (effect.id == id && Vector2.Distance(source.Cell, target.Cell) <= effect.radius + (radiusBonus == null ? 0 : Stat(source, radiusBonus)))
                        strongest = Mathf.Max(strongest, effect.value * scale + (amountBonus == null ? 0 : Stat(source, amountBonus)));
            }
            return strongest;
        }

        public Deposit SourceFor(Vector2Int cell, bool gold)
        {
            Deposit nearest = null;
            float distanceLimit = HarvesterRange * HarvesterRange;
            foreach (var source in Deposits)
            {
                if (source.Gold != gold || source.Amount <= 0)
                    continue;
                float distance = (cell - source.Cell).sqrMagnitude;
                if (distance > distanceLimit || (nearest != null && distance == distanceLimit))
                    continue;
                nearest = source;
                distanceLimit = distance;
            }
            return nearest;
        }

        public void Tick(float delta)
        {
            for (int index = Fx.Count - 1; index >= 0; index--)
            {
                Fx[index].Time -= delta;
                if (Fx[index].Time <= 0)
                    Fx.RemoveAt(index);
            }
            if (Phase != Phase.Wave)
                return;
            if (Spawned == WaveSize && Enemies.All(enemy => enemy.Hp <= 0))
            {
                CompleteWave(timedOut: false);
                return;
            }
            delta = (float)Math.Min(delta, WaveTimeRemaining);
            WaveTimeRemaining = Math.Max(0, WaveTimeRemaining - delta);
            TickProjectiles(delta);
            timeToSpawn -= delta;
            if (Spawned < WaveSize && timeToSpawn <= 0)
                Spawn();
            foreach (var building in Structures.ToArray())
                if (building.Hp > 0)
                    TickStructure(building, delta);
            foreach (var enemy in Enemies)
            {
                if (enemy.Hp <= 0)
                    continue;
                TickEnemy(enemy, delta);
                if (Phase == Phase.Defeat)
                    return;
            }
            Enemies.RemoveAll(enemy => enemy.Hp <= 0);
            if (Spawned == WaveSize && Enemies.Count == 0)
                CompleteWave(timedOut: false);
            else if (WaveTimeRemaining <= 0.000001)
                CompleteWave(timedOut: true);
        }

        private void Spawn()
        {
            int entranceIndex = CurrentWave.EntranceFor(Spawned);
            Vector2Int entrance = Entrances[entranceIndex];
            Vector2 position = entrance;
            if (!CanStand(position))
            {
                Vector2 alongEdge = entrance.x == 0 || entrance.x == Width - 1 ? Vector2.up : Vector2.right;
                position = entrance + alongEdge * 0.34f;
                if (!CanStand(position))
                {
                    position = entrance - alongEdge * 0.34f;
                    if (!CanStand(position))
                    {
                        timeToSpawn = 0.08f;
                        return;
                    }
                }
            }
            int steeringSide = Spawned % 2 == 0 ? 1 : -1;
            var kind = CurrentWave.Enemies[Spawned++];
            float hp = kind == EnemyKind.Guard ? 40 + 7 * WaveIndex
                : kind == EnemyKind.Raider ? 33 + 6 * WaveIndex : 26 + 5 * WaveIndex;
            hp *= CurrentWave.Health;
            Enemies.Add(new Enemy {
                Kind = kind, Hp = hp, MaxHp = hp, Speed = kind == EnemyKind.Guard ? 1.05f : 1.48f,
                EntryIndex = entranceIndex, Position = position, SteeringSide = steeringSide,
            });
            timeToSpawn = CurrentWave.SpawnInterval;
        }

        private void TickEnemy(Enemy enemy, float delta)
        {
            Deal(enemy, enemy.Burn.Advance(delta) + enemy.Poison.Advance(delta));
            if (enemy.Hp <= 0)
                return;
            float slowedMovement = delta - enemy.Slow.Advance(delta);
            enemy.AttackTimer -= delta;
            if (enemy.RetreatTime > 0)
            {
                Retreat(enemy, enemy.Speed * 1.25f * Mathf.Min(delta, enemy.RetreatTime));
                enemy.RetreatTime -= delta;
                return;
            }
            WalkToBuilding(enemy, enemy.Speed * slowedMovement);
        }

        private void AttackBuilding(Enemy enemy, Structure target)
        {
            if (enemy.AttackTimer > 0)
                return;
            float damage = enemy.Kind == EnemyKind.Raider ? 7 + 0.6f * WaveIndex
                : enemy.Kind == EnemyKind.Guard ? 5.5f + 0.6f * WaveIndex : 3.5f + 0.45f * WaveIndex;
            enemy.AttackTimer = enemy.Kind == EnemyKind.Raider ? 0.95f : 1.15f;
            AddFx(enemy.Position, target.Cell, "raid");
            Hurt(target, enemy, damage * CurrentWave.Damage);
        }

        private void Deal(Enemy enemy, float damage)
        {
            if (enemy.Hp <= 0 || damage <= 0)
                return;
            enemy.Hp -= damage;
            if (enemy.Hp <= 0)
                Report.Defeated++;
        }

        private void Hurt(Structure building, Enemy attacker, float damage)
        {
            building.Hp -= damage * (1 - Mathf.Clamp(Armor(building) * 0.05f, 0, 0.6f));
            for (int slot = 0; slot < building.Mods.Length; slot++)
            {
                var mod = building.Mods[slot];
                if (mod == null)
                    continue;
                var effect = Catalog.effects[mod.Reading.effects[0]];
                if (ReactToDamage(building, attacker, effect, building.ModTimers[slot]))
                    building.ModTimers[slot] = effect.interval;
            }
            foreach (var action in building.FieldActions)
                if (ReactToDamage(building, attacker, action.Effect, action.Cooldown))
                    action.Cooldown = action.Effect.interval;
            if (building.Hp > 0)
                return;
            Structures.Remove(building);
            building.FieldWords.Clear();
            Report.BuildingsLost++;
            RefreshLayout();
            if (Structures.Count == 0)
            {
                Phase = Phase.Defeat;
                WaveTimeRemaining = 0;
                LastReport = Report;
            }
        }

        private bool ReactToDamage(Structure building, Enemy attacker, Effect effect, float cooldown)
        {
            if (building.Hp <= 0)
            {
                if (effect.id == "death_burst")
                    Pulse(building.Cell, effect, "blast");
                return false;
            }
            if (cooldown > 0)
                return false;
            if (effect.id == "retaliation")
                Hit(building, attacker, WeaponDamage(building, effect.value), effect.usesHitEffects);
            else if (effect.id == "panic_on_damage")
                Pulse(building.Cell, effect, "retreat");
            else
                return false;
            return true;
        }

        private Enemy FindTarget(Vector2 cell, float radius, bool requiresMoreDamage = false)
        {
            return Enemies.Where(enemy => enemy.Hp > (requiresMoreDamage ? enemy.IncomingDamage : 0)
                    && Vector2.Distance(enemy.Position, cell) <= radius)
                .OrderBy(DistanceToBuilding).ThenBy(enemy => Vector2.Distance(enemy.Position, cell)).FirstOrDefault();
        }

        private void TickStructure(Structure building, float delta)
        {
            building.Guard.Advance(delta);
            float healing = NearbyAura(building, "healing_aura", "healing_radius", "healing_rate") + Stat(building, "heal_self");
            if (healing > 0 && building.Hp < MaxHp(building))
                Heal(building, healing * delta);
            if (building.IsTower)
            {
                building.AttackTimer -= delta;
                if (building.AttackTimer <= 0)
                {
                    var target = FindTarget(building.Cell, AttackRange(building), requiresMoreDamage: true);
                    if (target != null)
                    {
                        Fire(building, target, Damage(building), true, true);
                        building.AttackTimer = AttackInterval(building, 1.25f);
                    }
                }
            }
            if (building.Harvests.Count > 0)
                Gather(building, delta, HarvestSpeed(building));
            building.PulseTimer -= delta;
            if (building.PulseTimer <= 0)
            {
                var fire = Catalog.Effects(building.Origin.Reading.effects)
                    .Where(effect => effect.id == "fire_aura").OrderByDescending(effect => effect.value).FirstOrDefault();
                if (fire != null)
                    building.PulseTimer = ActivatePeriodicEffect(building, fire);
            }
            for (int slot = 0; slot < building.Mods.Length; slot++)
            {
                var mod = building.Mods[slot];
                if (mod == null)
                    continue;
                building.ModTimers[slot] -= delta;
                if (building.ModTimers[slot] > 0)
                    continue;
                var effect = Catalog.effects[mod.Reading.effects[0]];
                building.ModTimers[slot] = ActivatePeriodicEffect(building, effect);
            }
            foreach (var action in building.FieldActions)
            {
                action.Cooldown -= delta;
                if (action.Cooldown <= 0)
                    action.Cooldown = ActivatePeriodicEffect(building, action.Effect);
            }
        }

        private float ActivatePeriodicEffect(Structure building, Effect effect)
        {
            switch (effect.id)
            {
                case "extra_cannon":
                case "extra_strike":
                    var target = FindTarget(building.Cell, AttackRange(building, effect), requiresMoreDamage: effect.id == "extra_cannon");
                    if (target == null)
                        return 0;
                    float damage = WeaponDamage(building, effect.value);
                    if (effect.id == "extra_cannon")
                        Fire(building, target, damage, effect.usesHitEffects);
                    else
                        Hit(building, target, damage, effect.usesHitEffects);
                    return AttackInterval(building, effect.interval);
                case "fire_aura":
                    Pulse(building.Cell, effect, "fire", Stat(building, "fire_radius"), Stat(building, "fire_rate"));
                    break;
                case "blast_pulse":
                    Pulse(building.Cell, effect, "blast");
                    break;
                case "fear_pulse":
                    Pulse(building.Cell, effect, "retreat");
                    break;
                case "slow_pulse":
                    Pulse(building.Cell, effect, "slow");
                    break;
                case "burn_pulse":
                    Pulse(building.Cell, effect, "burn");
                    break;
                case "heal_pulse":
                case "guard_pulse":
                    AidStructures(building.Cell, effect);
                    break;
                default:
                    return 0;
            }
            return effect.interval;
        }

        private void Fire(Structure source, Enemy target, float damage, bool hitEffects, bool primary = false)
        {
            target.IncomingDamage += damage;
            Vector2 origin = source.Cell;
            Projectiles.Add(new Projectile {
                Source = source, Target = target, Damage = damage, UsesHitEffects = hitEffects, Primary = primary,
                Position = Vector2.MoveTowards(origin, target.Position, 0.18f), Destination = target.Position,
            });
        }

        private void TickProjectiles(float delta)
        {
            int index = 0;
            while (index < Projectiles.Count)
            {
                var shot = Projectiles[index];
                if (shot.Target.Hp > 0)
                    shot.Destination = shot.Target.Position;
                shot.Position = Vector2.MoveTowards(shot.Position, shot.Destination, ProjectileSpeed * delta);
                if (shot.Position != shot.Destination)
                {
                    index++;
                    continue;
                }
                if (shot.Target.Hp > 0)
                    Hit(shot.Source, shot.Target, shot.Damage, shot.UsesHitEffects, shot.Primary);
                shot.Target.IncomingDamage = Mathf.Max(0, shot.Target.IncomingDamage - shot.Damage);
                Projectiles.RemoveAt(index);
            }
        }

        private void Hit(Structure building, Enemy target, float damage, bool hitEffects, bool primary = false)
        {
            Vector2 point = target.Position;
            AddFx(point, point, "hit");
            if (primary)
                foreach (var (effect, _) in EffectsOf(building))
                    if (effect.id == "critical" && combatRandom.NextDouble() * 100 < effect.value)
                        damage *= effect.multiplier;
            float applied = Mathf.Min(target.Hp, damage);
            Deal(target, damage);
            if (building.Hp > 0)
                Heal(building, applied * Stat(building, "lifesteal") / 100);
            if (hitEffects)
                ApplyHitEffects(building, target);
            if (!primary)
                return;
            foreach (var (effect, scale) in EffectsOf(building))
            {
                if (effect.id != "splash")
                    continue;
                float radius = effect.radius + Stat(building, "splash_radius");
                float targets = effect.targets + Stat(building, "splash_targets");
                int wholeTargets = Mathf.FloorToInt(targets);
                if (targets > wholeTargets && combatRandom.NextDouble() < targets - wholeTargets)
                    wholeTargets++;
                float splashDamage = damage * (effect.value * scale + Stat(building, "splash_strength")) / 100;
                foreach (var nearby in Enemies.Where(enemy => enemy != target && enemy.Hp > 0 && Vector2.Distance(enemy.Position, point) <= radius)
                             .OrderBy(enemy => Vector2.Distance(enemy.Position, point)).Take(wholeTargets))
                {
                    Deal(nearby, splashDamage);
                    if (hitEffects)
                        ApplyHitEffects(building, nearby);
                }
                AddFx(point, point, "blast", radius);
            }
        }

        private static void Slow(Enemy target, float value, float duration) =>
            target.Slow.Apply(Mathf.Clamp(value / 100, 0, 0.85f), duration);

        private void ApplyHitEffects(Structure building, Enemy target)
        {
            foreach (var (effect, scale) in EffectsOf(building))
            {
                switch (effect.id)
                {
                    case "slow_on_hit":
                        Slow(target, effect.value * scale + Stat(building, "slow_strength"), effect.duration + Stat(building, "slow_duration"));
                        break;
                    case "poison_on_hit":
                        float poison = effect.value * scale + Stat(building, "poison_rate");
                        target.Poison.Apply(poison, effect.duration + Stat(building, "poison_duration"));
                        break;
                    case "burn_on_hit":
                        target.Burn.Apply(effect.value * scale, effect.duration);
                        break;
                }
            }
            foreach (var field in building.FieldWords)
                if (field.Effects.Any(effect => effect.id == "slow_on_hit" || effect.id == "poison_on_hit" || effect.id == "burn_on_hit"))
                {
                    field.Triggers++;
                    Report.FieldTriggers++;
                }
        }

        private void AddFx(Vector2 from, Vector2 to, string kind, float radius = 0)
        {
            Fx.Add(new BattleFx { From = from, To = to, Kind = kind, Time = 0.27f, Radius = radius });
        }

        private bool Pulse(Vector2 point, Effect effect, string kind, float radiusBonus = 0, float extraDamage = 0,
            bool requireTarget = false)
        {
            float radius = effect.radius + radiusBonus;
            bool hit = false;
            foreach (var enemy in Enemies)
            {
                if (enemy.Hp <= 0 || Vector2.Distance(enemy.Position, point) > radius)
                    continue;
                hit = true;
                switch (kind)
                {
                    case "retreat":
                        enemy.RetreatTime = Mathf.Max(enemy.RetreatTime, effect.duration);
                        break;
                    case "slow":
                        Slow(enemy, effect.value, effect.duration);
                        break;
                    case "burn":
                        enemy.Burn.Apply(effect.value + extraDamage, effect.duration);
                        break;
                    default:
                        Deal(enemy, effect.value + extraDamage);
                        break;
                }
            }
            if (hit || !requireTarget)
                AddFx(point, point, kind, radius);
            return hit;
        }

        private void Heal(Structure building, float amount) =>
            building.Hp = Mathf.Min(MaxHp(building), building.Hp + amount * (1 + bonuses.Healing / 100));

        private bool AidStructures(Vector2 point, Effect effect)
        {
            bool applied = false;
            foreach (var building in Structures)
            {
                if (Vector2.Distance(building.Cell, point) > effect.radius)
                    continue;
                applied = true;
                if (effect.id == "heal_spell" || effect.id == "heal_pulse")
                    Heal(building, effect.value);
                else
                    building.Guard.Apply(effect.value, effect.duration);
            }
            if (applied)
                AddFx(point, point, "wood", effect.radius);
            return applied;
        }

        public bool Cast(PlayedWord spell, Vector2Int cell)
        {
            if (Phase != Phase.Wave || !ContainsCell(cell) || !Spells.Contains(spell))
                return false;
            var effect = Catalog.effects[spell.Reading.effects[0]];
            Vector2 point = cell;
            switch (effect.id)
            {
                case "heal_spell":
                case "guard_spell":
                    if (!AidStructures(point, effect))
                        return false;
                    break;
                case "strike_spell":
                    var enemy = FindTarget(cell, 0.85f);
                    if (enemy == null)
                        return false;
                    Deal(enemy, effect.value + spell.LetterDamage);
                    AddFx(point, point, "blast", 0.65f);
                    break;
                default:
                    string kind = effect.id == "retreat_spell" ? "retreat" : effect.id == "slow_spell" ? "slow"
                        : effect.id == "burn_spell" ? "burn" : "blast";
                    if (!Pulse(point, effect, kind, extraDamage: spell.LetterDamage, requireTarget: true))
                        return false;
                    break;
            }
            Spells.Remove(spell);
            return true;
        }
    }
}

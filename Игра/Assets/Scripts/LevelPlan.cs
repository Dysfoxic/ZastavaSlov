using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    internal sealed class LevelDifficulty
    {
        public static readonly LevelDifficulty[] Tiers = {
            new LevelDifficulty(1, "Разминка", 3, 5),
            new LevelDifficulty(2, "Лёгкая", 6, 8),
            new LevelDifficulty(3, "Обычная", 9, 11),
            new LevelDifficulty(4, "Выше средней", 12, 14),
            new LevelDifficulty(5, "Сложная", 15, 17),
            new LevelDifficulty(6, "Тяжёлая", 18, 20),
            new LevelDifficulty(7, "Экспертная", 21, 24),
            new LevelDifficulty(8, "Предельная", 25, int.MaxValue),
        };

        public readonly int Rank, MinPrice, MaxPrice;
        public readonly string Name;
        public string PriceRange => MaxPrice == int.MaxValue ? $"{MinPrice}+" : $"{MinPrice}–{MaxPrice}";

        private LevelDifficulty(int rank, string name, int minPrice, int maxPrice)
        {
            Rank = rank;
            Name = name;
            MinPrice = minPrice;
            MaxPrice = maxPrice;
        }

        public static LevelDifficulty ForPrice(int price) => Tiers.First(tier => price <= tier.MaxPrice);
    }

    internal sealed class LevelPlan
    {
        internal readonly struct Resource
        {
            public readonly Vector2Int Cell;
            public readonly bool Gold;
            public readonly int Amount;

            public Resource(Vector2Int cell, bool gold, int amount)
            {
                Cell = cell;
                Gold = gold;
                Amount = amount;
            }
        }

        internal sealed class Wave
        {
            public const float FirstSpawnDelay = 0.6f;
            public EnemyKind[] Enemies;
            public int EntranceCount, FirstEntrance;
            public float SpawnInterval, Health = 1, Damage = 1;
            public int EntranceFor(int index) => (index + FirstEntrance) % EntranceCount;
            public int Duration => Mathf.Max(40, Mathf.CeilToInt(FirstSpawnDelay + (Enemies.Length - 1) * SpawnInterval + 25));
        }

        public readonly string SeedWord;
        public readonly int Price;
        public readonly Vector2Int[] Entrances, Rocks;
        public readonly Resource[] Resources;
        public readonly Wave[] Waves;
        public bool IsProcedural => SeedWord.Length > 0;
        public LevelDifficulty Difficulty => LevelDifficulty.ForPrice(Price);

        private LevelPlan(string word, int price, Vector2Int[] entrances, Vector2Int[] rocks, Resource[] resources, Wave[] waves)
        {
            SeedWord = word;
            Price = price;
            Entrances = entrances;
            Rocks = rocks;
            Resources = resources;
            Waves = waves;
        }

        public static readonly LevelPlan Control = new LevelPlan("", 0, new[] {
            new Vector2Int(0, 3), new Vector2Int(13, 3), new Vector2Int(7, 7)
        }, Array.Empty<Vector2Int>(), new[] {
            new Resource(new Vector2Int(4, 1), false, 72), new Resource(new Vector2Int(3, 6), false, 72),
            new Resource(new Vector2Int(8, 7), false, 72), new Resource(new Vector2Int(7, 2), true, 72),
            new Resource(new Vector2Int(11, 6), true, 72),
        }, new[] { 7, 9, 12, 15, 18 }.Select((size, wave) => new Wave {
            Enemies = Enumerable.Range(0, size).Select(index => wave >= 2 && index % 4 == 2 ? EnemyKind.Raider
                : wave >= 1 && index % 3 == 1 ? EnemyKind.Guard : EnemyKind.Runner).ToArray(),
            EntranceCount = wave < 2 ? 1 : wave < 4 ? 2 : 3,
            SpawnInterval = 1.55f - 0.13f * wave,
        }).ToArray());

        private static readonly Vector2Int[] Directions = {
            Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down,
        };

        public static LevelPlan Generate(string word, int price)
        {
            uint hash = 2166136261;
            foreach (char letter in word)
                hash = unchecked((hash ^ letter) * 16777619);
            var random = new LevelRandom(hash);
            int waveCount = Mathf.Clamp(4 + price / 3, 4, 11);
            float pressure = price / (price + 18f);
            int entranceCount = price < 5 ? 1 : price < 11 ? 2 : 3;
            int firstSide = random.Next(4);
            var sides = new[] { firstSide, (firstSide + 2) % 4, (firstSide + (random.Next(2) == 0 ? 1 : 3)) % 4 };
            var entrances = sides.Take(entranceCount).Select(side => BorderCell(side, random)).ToArray();
            var reserved = new HashSet<Vector2Int>(entrances);
            var rocks = new List<Vector2Int>();
            var resources = new List<Resource>();
            int resourceAmount = Mathf.RoundToInt(65 - pressure * 25);
            var anchor = entrances[0] + Directions[firstSide] * 2;
            var near = AllCells().Where(cell => Vector2.Distance(cell, anchor) <= 2 && CanOccupy(cell)
                && !reserved.Contains(cell)).ToList();
            for (int index = 0; index < 2; index++)
            {
                var cell = PickConnected(near, reserved, random);
                resources.Add(new Resource(cell, index == 1, resourceAmount));
            }
            var interior = AllCells().Where(CanOccupy).ToList();
            for (int index = 0; index < 3; index++)
            {
                var cell = PickConnected(interior, reserved, random);
                resources.Add(new Resource(cell, index == 1, resourceAmount));
            }
            int rockCount = 5 + random.Next(5) + Mathf.FloorToInt(pressure * 4);
            for (int index = 0; index < rockCount; index++)
                rocks.Add(PickConnected(interior, reserved, random));

            var waves = new Wave[waveCount];
            for (int index = 0; index < waves.Length; index++)
            {
                int active = Mathf.Min(entranceCount, 1 + index / 2);
                int count = Mathf.Min(36, 6 + index * 2 + price / 5);
                int raiders = index >= 2 ? Mathf.RoundToInt(count * (0.11f + pressure * 0.21f)) : 0;
                int guards = index >= 1 ? Mathf.RoundToInt(count * (0.18f + pressure * 0.21f)) : 0;
                var enemies = Enumerable.Repeat(EnemyKind.Runner, count - raiders - guards)
                    .Concat(Enumerable.Repeat(EnemyKind.Guard, guards)).Concat(Enumerable.Repeat(EnemyKind.Raider, raiders)).ToArray();
                for (int enemy = enemies.Length - 1; enemy > 0; enemy--)
                {
                    int other = random.Next(enemy + 1);
                    (enemies[enemy], enemies[other]) = (enemies[other], enemies[enemy]);
                }
                waves[index] = new Wave {
                    Enemies = enemies, EntranceCount = active, FirstEntrance = random.Next(active),
                    SpawnInterval = Mathf.Max(0.94f, 1.86f - index * 0.077f - pressure * 0.42f),
                    Health = 0.76f + pressure * 0.9f, Damage = 0.64f + pressure * 0.92f,
                };
            }
            return new LevelPlan(word, price, entrances, rocks.ToArray(), resources.ToArray(), waves);
        }

        private static Vector2Int BorderCell(int side, LevelRandom random)
        {
            // Directions from those sides are respectively east, south, west and north.
            if (side == 0 || side == 2)
                return new Vector2Int(side == 0 ? 0 : Battle.Width - 1, 1 + random.Next(Battle.Height - 2));
            return new Vector2Int(1 + random.Next(Battle.Width - 2), side == 1 ? 0 : Battle.Height - 1);
        }

        private static bool CanOccupy(Vector2Int cell) => cell.x > 0 && cell.y > 0
            && cell.x < Battle.Width - 1 && cell.y < Battle.Height - 1;

        private static IEnumerable<Vector2Int> AllCells()
        {
            for (int y = 0; y < Battle.Height; y++)
                for (int x = 0; x < Battle.Width; x++)
                    yield return new Vector2Int(x, y);
        }

        private static Vector2Int PickConnected(List<Vector2Int> choices, HashSet<Vector2Int> occupied, LevelRandom random)
        {
            int offset = random.Next(choices.Count);
            for (int step = 0; step < choices.Count; step++)
            {
                var cell = choices[(offset + step) % choices.Count];
                if (!occupied.Add(cell))
                    continue;
                if (Connected(occupied))
                    return cell;
                occupied.Remove(cell);
            }
            throw new InvalidOperationException("На карте не осталось свободной площадки.");
        }

        private static bool Connected(HashSet<Vector2Int> occupied)
        {
            // Entries are on the border. Occupied border cells remain walkable.
            var free = AllCells().Where(cell => !CanOccupy(cell) || !occupied.Contains(cell)).ToHashSet();
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(Vector2Int.zero);
            free.Remove(Vector2Int.zero);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in Directions)
                    if (free.Remove(cell + direction))
                        queue.Enqueue(cell + direction);
            }
            return free.Count == 0;
        }

        private sealed class LevelRandom
        {
            private uint state;
            public LevelRandom(uint seed) { state = seed == 0 ? 1 : seed; }
            public int Next(int maximum)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (int)(state % (uint)maximum);
            }
        }
    }
}

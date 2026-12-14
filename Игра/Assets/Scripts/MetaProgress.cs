using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    internal enum MetaBonus { Wood, Gold, Harvest, Damage, AttackRate, Range, Health, Armor, Healing }

    internal struct RunBonuses
    {
        public int Wood, Gold;
        public float Harvest, Damage, AttackRate, Range, Health, Armor, Healing;

        public void Add(MetaSkill skill)
        {
            switch (skill.Bonus)
            {
                case MetaBonus.Wood: Wood += (int)skill.Amount; break;
                case MetaBonus.Gold: Gold += (int)skill.Amount; break;
                case MetaBonus.Harvest: Harvest += skill.Amount; break;
                case MetaBonus.Damage: Damage += skill.Amount; break;
                case MetaBonus.AttackRate: AttackRate += skill.Amount; break;
                case MetaBonus.Range: Range += skill.Amount; break;
                case MetaBonus.Health: Health += skill.Amount; break;
                case MetaBonus.Armor: Armor += skill.Amount; break;
                case MetaBonus.Healing: Healing += skill.Amount; break;
            }
        }
    }

    internal sealed class MetaSkill
    {
        public readonly string Id, Name, Parent;
        public readonly int Price;
        public readonly MetaBonus Bonus;
        public readonly float Amount;

        public MetaSkill(string id, string name, int price, MetaBonus bonus, float amount, string parent = null)
        {
            Id = id;
            Name = name;
            Price = price;
            Bonus = bonus;
            Amount = amount;
            Parent = parent;
        }
    }

    internal sealed class MetaProgress
    {
        internal static readonly MetaSkill[] Skills = {
            new MetaSkill("wood", "Запас дерева", 4, MetaBonus.Wood, 2),
            new MetaSkill("gold", "Запас золота", 6, MetaBonus.Gold, 2, "wood"),
            new MetaSkill("harvest", "Проворные руки", 8, MetaBonus.Harvest, 5, "gold"),
            new MetaSkill("damage", "Заточка", 4, MetaBonus.Damage, 3),
            new MetaSkill("attack_rate", "Темп стрельбы", 6, MetaBonus.AttackRate, 4, "damage"),
            new MetaSkill("range", "Точная наводка", 8, MetaBonus.Range, 0.15f, "attack_rate"),
            new MetaSkill("health", "Крепкий каркас", 4, MetaBonus.Health, 5),
            new MetaSkill("armor", "Лёгкая броня", 6, MetaBonus.Armor, 0.5f, "health"),
            new MetaSkill("healing", "Полевой ремонт", 8, MetaBonus.Healing, 5, "armor"),
        };

        [Serializable]
        internal sealed class Victory
        {
            public string word;
            public int points;
        }

        [Serializable]
        private sealed class Profile
        {
            public int version;
            public int points;
            public List<Victory> victories = new List<Victory>();
            public List<string> skills = new List<string>();
        }

        private readonly string path;
        private Profile profile = new Profile { version = 1 };
        private HashSet<string> won = new HashSet<string>(StringComparer.Ordinal);
        public int Points => profile.points;
        public IReadOnlyList<Victory> Victories => profile.victories;
        public string Error { get; private set; }

        public MetaProgress(string path)
        {
            this.path = path;
            Reload();
        }

        public void Reload()
        {
            try
            {
                SetProfile(ReadLatest(out _));
                Error = null;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                SetError(error);
            }
        }

        public bool HasWon(string word) => won.Contains(word);
        public bool HasSkill(string id) => profile.skills.Contains(id);
        public bool CanBuy(MetaSkill skill) => CanBuy(profile, skill);

        private static bool CanBuy(Profile state, MetaSkill skill) => state.points >= skill.Price
            && !state.skills.Contains(skill.Id) && (skill.Parent == null || state.skills.Contains(skill.Parent));

        public RunBonuses Bonuses()
        {
            var bonuses = new RunBonuses();
            foreach (var skill in Skills)
                if (HasSkill(skill.Id))
                    bonuses.Add(skill);
            return bonuses;
        }

        public bool TryBuy(MetaSkill skill) => UpdateProfile(state =>
        {
            if (!CanBuy(state, skill))
                return false;
            state.points -= skill.Price;
            state.skills.Add(skill.Id);
            return true;
        });

        public bool TryAwardVictory(Battle battle, out int reward)
        {
            reward = 0;
            if (battle.Phase != Phase.Victory || !battle.Level.IsProcedural)
                return true;
            int awarded = 0;
            bool saved = UpdateProfile(state =>
            {
                if (state.victories.Any(entry => entry.word == battle.Level.SeedWord))
                    return false;
                awarded = battle.Level.Price;
                state.victories.Add(new Victory { word = battle.Level.SeedWord, points = awarded });
                state.points += awarded;
                return true;
            });
            if (saved)
                reward = awarded;
            return saved || Error == null;
        }

        private bool UpdateProfile(Func<Profile, bool> update)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using var writeLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var latest = ReadLatest(out bool hasValidMain);
                bool changed = update(latest);
                if (changed)
                {
                    string temporary = path + ".tmp";
                    var bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(latest));
                    using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    if (File.Exists(path))
                        File.Replace(temporary, path, hasValidMain ? path + ".bak" : null);
                    else
                        File.Move(temporary, path);
                }
                SetProfile(latest);
                Error = null;
                return changed;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                SetError(error);
                return false;
            }
        }

        private Profile ReadLatest(out bool hasValidMain)
        {
            hasValidMain = false;
            string backup = path + ".bak";
            try
            {
                var current = Read(path);
                hasValidMain = true;
                return current;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                if (File.Exists(backup))
                    return Read(backup);
                if (error is FileNotFoundException || error is DirectoryNotFoundException)
                    return new Profile { version = 1 };
                throw;
            }
        }

        private static Profile Read(string file)
        {
            var data = JsonUtility.FromJson<Profile>(File.ReadAllText(file));
            if (data == null || data.version != 1 || data.points < 0 || data.victories == null || data.skills == null
                || data.victories.Any(entry => entry == null || string.IsNullOrEmpty(entry.word) || entry.points <= 0)
                || data.victories.Select(entry => entry.word).Distinct(StringComparer.Ordinal).Count() != data.victories.Count)
                throw new InvalidDataException("Некорректный файл метапрогрессии.");
            return data;
        }

        private void SetProfile(Profile latest)
        {
            profile = latest;
            won = new HashSet<string>(profile.victories.Select(entry => entry.word), StringComparer.Ordinal);
        }

        private static bool IsStorageError(Exception error) =>
            error is IOException || error is InvalidDataException || error is UnauthorizedAccessException
                || error is ArgumentException || error is NotSupportedException;

        private void SetError(Exception error)
        {
            Debug.LogWarning($"Застава слов: {error.Message}");
            Error = "Не удалось сохранить или прочитать профиль. Попробуй ещё раз.";
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace Zastava
{
    [Serializable]
    internal sealed class Effect
    {
        public string id, label, target;
        public float value, duration, interval, radius, distance, multiplier;
        public int targets;
        public bool usesHitEffects;
    }

    [Serializable]
    internal sealed class Reading
    {
        public string kind, label;
        public int definition, agreement;
        public float damage, health;
        public int[] effects, grammar;

        public bool IsTower => kind == "tower";
        public bool IsHarvester => kind == "harvester";
        public bool IsBuilding => IsTower || IsHarvester;
        public bool IsMod => kind == "adjective" || kind == "participle";
    }

    [Serializable]
    internal sealed class Word
    {
        public string word;
        public int price;
        public Reading[] readings;
        public int[] field;
    }

    [Serializable]
    internal sealed class Definition
    {
        public string lemma, text, url, source;
        public bool adapted;
    }

    [Serializable]
    internal sealed class Letter
    {
        public string letter;
        public int weight, price;
    }

    [Serializable]
    internal sealed class WordCatalog
    {
        public const int MinimumWordLength = 3;
        public Effect[] effects;
        public Definition[] definitions;
        public string[] grammar;
        public Letter[] letters;
        public string definitionLicense;
        public int lemmaCount;

        private Dictionary<string, int> byWord;
        private BinaryReader reader;
        private Dictionary<char, Letter> byLetter;
        private char[] bag;
        private string[][] seedsByDifficulty;
        public IEnumerable<Word> AllWords => byWord.Select(entry => ReadWord(entry.Key, entry.Value));
        public int FormCount => byWord.Count;

        private static readonly string[] ReadingKinds = { "tower", "harvester", "adjective", "participle", "verb_spell", "gerund_spell" };
        private static readonly string[] ReadingLabels = {
            "Башня", "Харвестер", "Прилагательное · мод", "Причастие · мод", "Глагол · заклинание", "Деепричастие · заклинание"
        };

        public static WordCatalog Load()
        {
            var asset = Resources.Load<TextAsset>("Catalog");
            var lexicon = Resources.Load<TextAsset>("Lexicon");
            if (asset == null || lexicon == null)
                throw new InvalidOperationException("Пересоберите словарь Unity командой python export_catalog.py.");
            var catalog = JsonUtility.FromJson<WordCatalog>(asset.text);
            catalog.LoadIndex(lexicon.bytes);
            Resources.UnloadAsset(lexicon);
            Resources.UnloadAsset(asset);
            catalog.byLetter = catalog.letters.ToDictionary(entry => entry.letter[0]);
            catalog.bag = catalog.letters.SelectMany(entry => Enumerable.Repeat(entry.letter[0], entry.weight)).ToArray();
            return catalog;
        }

        private void LoadIndex(byte[] bytes)
        {
            reader = new BinaryReader(new MemoryStream(bytes, false), Encoding.UTF8);
            if (reader.ReadUInt32() != 0x314C535A)
                throw new InvalidDataException("Версия файла игрового словаря не поддерживается.");
            int count = reader.ReadInt32();
            byWord = new Dictionary<string, int>(count, StringComparer.Ordinal);
            for (int index = 0; index < count; index++)
            {
                string word = reader.ReadString();
                int length = ReadNumber();
                byWord.Add(word, checked((int)reader.BaseStream.Position));
                reader.BaseStream.Position += length;
            }
        }

        private int ReadNumber()
        {
            int value = 0;
            for (int shift = 0; shift < 28; shift += 7)
            {
                int next = reader.ReadByte();
                value |= (next & 127) << shift;
                if (next < 128)
                    return value;
            }
            throw new InvalidDataException("Повреждён индекс словаря.");
        }

        private int[] ReadIndices()
        {
            int count = ReadNumber();
            if (count == 0)
                return Array.Empty<int>();
            var values = new int[count];
            for (int index = 0; index < count; index++)
                values[index] = ReadNumber();
            return values;
        }

        private Word ReadWord(string value, int offset)
        {
            reader.BaseStream.Position = offset;
            var word = new Word { word = value, price = ReadNumber(), field = ReadIndices(), readings = new Reading[ReadNumber()] };
            for (int index = 0; index < word.readings.Length; index++)
            {
                int kind = ReadNumber();
                word.readings[index] = new Reading {
                    kind = ReadingKinds[kind], label = ReadingLabels[kind], definition = ReadNumber(), agreement = ReadNumber(),
                    damage = ReadNumber(), health = ReadNumber(), effects = ReadIndices(), grammar = ReadIndices(),
                };
            }
            return word;
        }

        public Word Find(string value) => value.Length >= MinimumWordLength && byWord.TryGetValue(value, out var offset)
            ? ReadWord(value, offset) : null;

        public Word[] SeedOptions(string input)
        {
            string value = input.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
            var form = Find(value);
            if (form == null)
                return Array.Empty<Word>();
            var lemmas = form.readings.Where(reading => reading.IsBuilding)
                .Select(reading => definitions[reading.definition].lemma).Distinct(StringComparer.Ordinal).ToArray();
            return lemmas.Contains(value) ? new[] { form } : lemmas.Select(Find).Where(word => word != null).ToArray();
        }

        public Word RandomSeed(LevelDifficulty difficulty, System.Random random, string previous)
        {
            if (seedsByDifficulty == null)
            {
                var groups = LevelDifficulty.Tiers.Select(_ => new List<string>()).ToArray();
                foreach (string lemma in definitions.Select(definition => definition.lemma).Distinct(StringComparer.Ordinal))
                {
                    var word = Find(lemma);
                    if (word != null && word.readings.Any(reading => reading.IsBuilding && definitions[reading.definition].lemma == lemma))
                        groups[LevelDifficulty.ForPrice(word.price).Rank - 1].Add(lemma);
                }
                seedsByDifficulty = groups.Select(group => group.ToArray()).ToArray();
            }
            string[] seeds = seedsByDifficulty[difficulty.Rank - 1];
            if (seeds.Length == 0)
                return null;
            int previousIndex = seeds.Length > 1 ? Array.IndexOf(seeds, previous) : -1;
            int next = random.Next(seeds.Length - (previousIndex < 0 ? 0 : 1));
            if (previousIndex >= 0 && next >= previousIndex)
                next++;
            return Find(seeds[next]);
        }
        public bool IsLetter(char value) => byLetter.ContainsKey(value);
        public char[] NewBag() => (char[])bag.Clone();
        public int Price(char value) => byLetter.TryGetValue(value, out var letter) ? letter.price : 0;
        public IEnumerable<Effect> Effects(int[] indices) => indices.Select(index => effects[index]);

        private static readonly string[] Genders = { "masc", "femn", "neut" };

        private static HashSet<string> Tags(string tag)
        {
            return new HashSet<string>(tag.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        public bool Agrees(Reading mod, Reading building)
        {
            if (mod.agreement == 0)
                return false;
            foreach (int modIndex in mod.grammar)
            {
                var modifier = Tags(grammar[modIndex]);
                foreach (int nounIndex in building.grammar)
                {
                    var noun = Tags(grammar[nounIndex]);
                    bool numbersMatch = (modifier.Contains("plur") && noun.Contains("plur"))
                        || (modifier.Contains("sing") && noun.Contains("sing") && Genders.Any(gender => modifier.Contains(gender) && noun.Contains(gender)));
                    if (numbersMatch)
                        return true;
                }
            }
            return false;
        }
    }
}

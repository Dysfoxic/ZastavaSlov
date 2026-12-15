using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    internal enum Phase { Preparation, Wave, Victory, Defeat }
    internal enum EnemyKind { Runner, Guard, Raider }

    internal sealed class Tile
    {
        public readonly char Letter;
        public Tile(char letter) { Letter = letter; }
    }

    internal sealed class HandWordMatch
    {
        public readonly Word Word;
        public readonly int Start;
        public readonly Tile[] Tiles;

        public HandWordMatch(Word word, int start, Tile[] tiles)
        {
            Word = word;
            Start = start;
            Tiles = tiles;
        }

        public int Length => Tiles.Length;
        public string Key => $"{Start}:{Word.word}";
    }

    internal sealed class PlayedWord
    {
        public Word Word;
        public Reading Reading;
        public float LetterDamage;
        public float Scale = 1;
        public Tile[] ConsumedTiles = Array.Empty<Tile>();
    }

    internal sealed class Structure
    {
        public Vector2Int Cell;
        public PlayedWord Origin;
        public readonly PlayedWord[] Mods = new PlayedWord[2];
        public readonly float[] ModTimers = new float[2];
        public readonly List<FieldWord> FieldWords = new List<FieldWord>();
        public readonly List<FieldAction> FieldActions = new List<FieldAction>();
        public readonly List<HarvestCycle> Harvests = new List<HarvestCycle>();
        public int PlacedInWave;
        public float Hp, AttackTimer, PulseTimer;
        public readonly TimedStrength Guard = new TimedStrength();
        public string Name => Origin.Word.word;
        public char Letter => Name[0];
        public bool IsTower => Origin.Reading.IsTower;
    }

    internal sealed class FieldWord
    {
        public Word Word;
        public Structure[] Members;
        public Effect[] Effects;
        public int Triggers;
    }

    internal sealed class FieldAction
    {
        public FieldWord Field;
        public Effect Effect;
        public float Cooldown;
    }

    internal sealed class HarvestCycle
    {
        public FieldWord Field;
        public Effect Effect;
        public double Progress;
        public float Credit;
    }

    internal sealed class Deposit
    {
        public Vector2Int Cell;
        public bool Gold;
        public int Amount;
    }

    internal sealed class Enemy
    {
        public EnemyKind Kind;
        public Vector2 Position;
        public Vector2Int Cell => Vector2Int.FloorToInt(Position + Vector2.one * 0.5f);
        public int EntryIndex, SteeringSide = 1;
        public readonly List<Vector2Int> PreviousCells = new List<Vector2Int>();
        public float Hp, MaxHp, Speed, AttackTimer, IncomingDamage;
        public float RetreatTime;
        public readonly TimedStrength Slow = new TimedStrength();
        public readonly TimedStrength Burn = new TimedStrength();
        public readonly TimedStrength Poison = new TimedStrength();
    }

    internal sealed class BattleFx
    {
        public Vector2 From, To;
        public string Kind;
        public float Time, Radius;
    }

    internal sealed class Projectile
    {
        public Structure Source;
        public Enemy Target;
        public Vector2 Position, Destination;
        public float Damage;
        public bool UsesHitEffects, Primary;
    }

    internal sealed class WaveReport
    {
        public int Defeated, BuildingsLost, Wood, Gold, FieldTriggers;
        public int BonusWood, BonusGold;
        public bool TimedOut;
    }

    internal sealed partial class Battle
    {
        public const int Width = 14, Height = 8;
        public const float StepSeconds = 1f / 30;
        public static readonly Vector2Int TutorialBridge = new Vector2Int(2, 2);
        public static readonly Vector2Int TutorialTree = new Vector2Int(3, 2);
        public static readonly Vector2Int TutorialWatch = new Vector2Int(4, 2);
        public static readonly Vector2Int TutorialMedic = new Vector2Int(2, 1);
        public static readonly Vector2Int TutorialShield = new Vector2Int(5, 4);
        public static readonly Vector2Int TutorialBow = new Vector2Int(8, 4);
        public IReadOnlyList<Vector2Int> Entrances => Level.Entrances;
        public const int InitialHandLimit = 14;
        private static readonly string[] TutorialDraws = { "МОСТЁЛКАДОВРАЧ", "ЗОРЩИТЕЛСРНА", "СТРЯЮЩАЯ", "ВЗРЫВАЯЛУК", "БЕЖАТЬКОРА" };
        internal static readonly string[] StarterTowers = { "ДОЗОР", "ЩИТ", "МОСТ", "МЁД", "БАРЬЕР", "ДОКТОР", "МЕЧ", "ВЕТЕР", "ЛУК", "ГРОМ", "СТАЛЬ", "ЖАР" };

        public readonly WordCatalog Catalog;
        public readonly LevelPlan Level;
        public readonly bool Tutorial;
        private readonly RunBonuses bonuses;
        public readonly List<Tile> Hand = new List<Tile>();
        public readonly List<Tile> Draft = new List<Tile>();
        public readonly List<Structure> Structures = new List<Structure>();
        public readonly List<FieldWord> FieldWords = new List<FieldWord>();
        public readonly List<PlayedWord> Spells = new List<PlayedWord>();
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<BattleFx> Fx = new List<BattleFx>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public readonly List<Deposit> Deposits = new List<Deposit>();
        public readonly Dictionary<char, int> LetterUpgrades = new Dictionary<char, int>();
        private readonly System.Random lettersRandom;
        private readonly System.Random combatRandom;
        private readonly HashSet<int> tutorialDrawn = new HashSet<int>();
        private readonly char[] bag;
        private int bagPosition;
        private Tile[] handOrderBeforeDrag;
        public int HandRevision { get; private set; }

        public Phase Phase { get; private set; }
        public int WaveIndex { get; private set; }
        public int HandLimit { get; private set; } = InitialHandLimit;
        public int Wood { get; private set; }
        public int Gold { get; private set; }
        public int HarvestLevel { get; private set; }
        public int RerollCost { get; private set; }
        public int HarvestCost => 2 * (1 + HarvestLevel);
        public int HandCost => 2 + HandLimit - InitialHandLimit;
        public int UpgradeCost(char letter) => 2 + LetterBonus(letter);
        public int MoveCost(Structure building) => building.PlacedInWave == WaveIndex ? 0 : building.IsTower ? 5 : 10;
        public int LetterBonus(char letter) => LetterUpgrades.TryGetValue(letter, out int value) ? value : 0;
        public int FreeTiles => Hand.Count - Draft.Count;
        public string DraftText => new string(Draft.Select(tile => tile.Letter).ToArray());
        private string cachedDraft;
        private Word draftWord;
        public Word DraftWord
        {
            get
            {
                string text = DraftText;
                if (text != cachedDraft)
                {
                    cachedDraft = text;
                    draftWord = Catalog.Find(text);
                }
                return draftWord;
            }
        }
        public WaveReport Report { get; private set; } = new WaveReport();
        public WaveReport LastReport { get; private set; }
        public int Spawned { get; private set; }
        public LevelPlan.Wave CurrentWave => Level.Waves[WaveIndex];
        public int WaveSize => CurrentWave.Enemies.Length;
        public double WaveTimeRemaining { get; private set; }
        public int WaveDuration => CurrentWave.Duration;
        public int TotalWaves => Level.Waves.Length;
        public int ActiveEntranceCount => CurrentWave.EntranceCount;
        public bool Finished => Phase == Phase.Victory || Phase == Phase.Defeat;
        private float timeToSpawn;

        public Battle(WordCatalog catalog, bool tutorial, int seed, LevelPlan level = null, RunBonuses bonuses = default)
        {
            Catalog = catalog;
            Tutorial = tutorial;
            Level = level ?? LevelPlan.Control;
            this.bonuses = bonuses;
            Wood = 2 + bonuses.Wood;
            Gold = 2 + bonuses.Gold;
            lettersRandom = new System.Random(seed);
            combatRandom = new System.Random(tutorial ? 75031 : seed ^ 97661);
            bag = catalog.NewBag();
            Shuffle(bag);
            foreach (var resource in Level.Resources)
                Deposits.Add(new Deposit { Cell = resource.Cell, Gold = resource.Gold, Amount = resource.Amount });
            string guaranteed = tutorial ? "" : StarterTowers[lettersRandom.Next(StarterTowers.Length)];
            if (!tutorial)
            {
                char[] starting = guaranteed.Concat(Enumerable.Range(0, HandLimit - guaranteed.Length).Select(_ => Draw())).ToArray();
                Shuffle(starting);
                AddTiles(starting);
            }
            FillHand();
        }

        private void Shuffle<T>(T[] items)
        {
            for (int index = items.Length - 1; index > 0; index--)
            {
                int alternate = lettersRandom.Next(index + 1);
                (items[index], items[alternate]) = (items[alternate], items[index]);
            }
        }

        private char Draw()
        {
            if (bagPosition == bag.Length)
            {
                Shuffle(bag);
                bagPosition = 0;
            }
            return bag[bagPosition++];
        }

        private void AddTiles(IEnumerable<char> letters)
        {
            foreach (char letter in letters)
                Hand.Add(new Tile(letter));
            HandRevision++;
        }

        private void FillHand()
        {
            if (Tutorial && tutorialDrawn.Add(WaveIndex))
                AddTiles(TutorialDraws[WaveIndex].Take(HandLimit - Hand.Count));
            while (Hand.Count < HandLimit)
                Hand.Add(new Tile(Draw()));
            HandRevision++;
        }

        public bool ToggleTile(Tile tile)
        {
            if (Phase != Phase.Preparation || !Hand.Contains(tile))
                return false;
            if (!Draft.Remove(tile))
                Draft.Add(tile);
            return true;
        }

        public bool TypeLetter(char letter)
        {
            var tile = Hand.FirstOrDefault(candidate => candidate.Letter == char.ToUpperInvariant(letter) && !Draft.Contains(candidate));
            return tile != null && ToggleTile(tile);
        }

        public void UndoTile()
        {
            if (Draft.Count > 0)
                Draft.RemoveAt(Draft.Count - 1);
        }

        public bool Reroll()
        {
            if (Phase != Phase.Preparation || FreeTiles == 0 || Wood < RerollCost)
                return false;
            Wood -= RerollCost;
            RerollCost++;
            for (int index = 0; index < Hand.Count; index++)
                if (!Draft.Contains(Hand[index]))
                    Hand[index] = new Tile(Draw());
            HandRevision++;
            return true;
        }

        public bool BeginHandReorder()
        {
            if (Phase != Phase.Preparation || handOrderBeforeDrag != null)
                return false;
            handOrderBeforeDrag = Hand.ToArray();
            return true;
        }

        public bool MoveHandTile(Tile tile, int targetIndex)
        {
            if (Phase != Phase.Preparation || handOrderBeforeDrag == null || tile == null
                || targetIndex < 0 || targetIndex >= Hand.Count)
                return false;
            int currentIndex = Hand.IndexOf(tile);
            if (currentIndex < 0 || currentIndex == targetIndex)
                return false;
            Hand.RemoveAt(currentIndex);
            Hand.Insert(targetIndex, tile);
            HandRevision++;
            return true;
        }

        public bool CommitHandReorder()
        {
            if (handOrderBeforeDrag == null)
                return false;
            bool changed = !Hand.SequenceEqual(handOrderBeforeDrag);
            handOrderBeforeDrag = null;
            return changed;
        }

        public void CancelHandReorder()
        {
            if (handOrderBeforeDrag == null)
                return;
            Hand.Clear();
            Hand.AddRange(handOrderBeforeDrag);
            handOrderBeforeDrag = null;
            HandRevision++;
        }

        public bool ReorderHandTile(int fromIndex, int targetIndex)
        {
            if (fromIndex < 0 || fromIndex >= Hand.Count || targetIndex < 0 || targetIndex >= Hand.Count
                || fromIndex == targetIndex || !BeginHandReorder())
                return false;
            var tile = Hand[fromIndex];
            MoveHandTile(tile, targetIndex);
            return CommitHandReorder();
        }

        public bool UpgradeHarvest()
        {
            if (Phase != Phase.Preparation || Wood < HarvestCost)
                return false;
            Wood -= HarvestCost;
            HarvestLevel++;
            return true;
        }

        public bool UpgradeHand()
        {
            if (Phase != Phase.Preparation || Wood < HandCost)
                return false;
            const int extraTiles = 2;
            Wood -= HandCost;
            HandLimit += extraTiles;
            for (int index = 0; index < extraTiles; index++)
                Hand.Add(new Tile(Draw()));
            HandRevision++;
            return true;
        }

        public bool UpgradeLetter(char letter)
        {
            if (Phase != Phase.Preparation || !Catalog.IsLetter(letter) || Gold < UpgradeCost(letter))
                return false;
            Gold -= UpgradeCost(letter);
            LetterUpgrades[letter] = LetterBonus(letter) + 1;
            return true;
        }

        public bool ContainsCell(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        public Structure At(Vector2Int cell) => Structures.FirstOrDefault(building => building.Cell == cell);
        public Deposit DepositAt(Vector2Int cell) => Deposits.FirstOrDefault(deposit => deposit.Cell == cell);
        public bool CanPlace(Vector2Int cell) => ContainsCell(cell) && !Entrances.Contains(cell) && !Level.Rocks.Contains(cell)
            && At(cell) == null && DepositAt(cell) == null;
        public float LetterDamage(string word) => word.Sum(letter => LetterBonus(letter));
        public float AgreementScale(Reading reading, Structure target) => Catalog.Agrees(reading, target.Origin.Reading) ? 1 + reading.agreement / 100f : 1;

        private bool CanPlay(Word word, Reading reading)
        {
            return Phase == Phase.Preparation && word != null && word.word == DraftText && word.readings.Contains(reading);
        }

        private bool CanPlay(HandWordMatch match, Reading reading)
        {
            if (Phase != Phase.Preparation || match == null || match.Word == null || reading == null
                || !match.Word.readings.Contains(reading) || match.Tiles.Length != match.Word.word.Length
                || match.Start < 0 || match.Start + match.Tiles.Length > Hand.Count)
                return false;
            for (int index = 0; index < match.Tiles.Length; index++)
                if (!ReferenceEquals(Hand[match.Start + index], match.Tiles[index])
                    || match.Tiles[index].Letter != match.Word.word[index])
                    return false;
            return true;
        }

        private PlayedWord Consume(Word word, Reading reading, float scale = 1)
        {
            var consumed = Draft.ToArray();
            var played = new PlayedWord { Word = word, Reading = reading, LetterDamage = LetterDamage(word.word),
                Scale = scale, ConsumedTiles = consumed };
            foreach (var tile in Draft)
                Hand.Remove(tile);
            Draft.Clear();
            HandRevision++;
            handOrderBeforeDrag = null;
            return played;
        }

        private PlayedWord Consume(HandWordMatch match, Reading reading, float scale = 1)
        {
            var played = new PlayedWord { Word = match.Word, Reading = reading,
                LetterDamage = LetterDamage(match.Word.word), Scale = scale, ConsumedTiles = match.Tiles.ToArray() };
            foreach (var tile in match.Tiles)
                Hand.Remove(tile);
            Draft.Clear();
            HandRevision++;
            handOrderBeforeDrag = null;
            return played;
        }

        public bool Build(Word word, Reading reading, Vector2Int cell)
        {
            if (!CanPlay(word, reading) || !reading.IsBuilding || !CanPlace(cell))
                return false;
            var building = new Structure { Cell = cell, Origin = Consume(word, reading), PlacedInWave = WaveIndex };
            Structures.Add(building);
            RefreshLayout();
            building.Hp = MaxHp(building);
            return true;
        }

        public bool BuildFromHand(HandWordMatch match, Reading reading, Vector2Int cell)
        {
            if (!CanPlay(match, reading) || !reading.IsBuilding || !CanPlace(cell))
                return false;
            var building = new Structure { Cell = cell, Origin = Consume(match, reading), PlacedInWave = WaveIndex };
            Structures.Add(building);
            RefreshLayout();
            building.Hp = MaxHp(building);
            return true;
        }

        public int RequiredSlot(Reading reading, Structure building)
        {
            string group = Catalog.effects[reading.effects[0]].id;
            for (int index = 0; index < building.Mods.Length; index++)
                if (building.Mods[index] != null && Catalog.effects[building.Mods[index].Reading.effects[0]].id == group)
                    return index;
            return Array.IndexOf(building.Mods, null);
        }

        public bool Compatible(Reading reading, Structure building)
        {
            return reading.IsMod && Structures.Contains(building)
                && (building.Harvests.Count > 0 || !IsHarvestMod(reading));
        }

        public bool IsHarvestMod(Reading reading) => Catalog.effects[reading.effects[0]].id == "harvest_rate";

        public bool InstallMod(Word word, Reading reading, Structure building, int slot)
        {
            if (!CanPlay(word, reading) || !Compatible(reading, building) || slot < 0 || slot >= building.Mods.Length)
                return false;
            int required = RequiredSlot(reading, building);
            if (required >= 0 && slot != required)
                return false;
            float previous = MaxHp(building);
            building.Mods[slot] = Consume(word, reading, AgreementScale(reading, building));
            building.ModTimers[slot] = 0;
            AdjustHp(building, previous);
            return true;
        }

        public bool InstallModFromHand(HandWordMatch match, Reading reading, Structure building, int slot)
        {
            if (!CanPlay(match, reading) || !Compatible(reading, building) || slot < 0 || slot >= building.Mods.Length)
                return false;
            int required = RequiredSlot(reading, building);
            if (required >= 0 && slot != required)
                return false;
            float previous = MaxHp(building);
            building.Mods[slot] = Consume(match, reading, AgreementScale(reading, building));
            building.ModTimers[slot] = 0;
            AdjustHp(building, previous);
            return true;
        }

        public bool Move(Structure building, Vector2Int cell)
        {
            if (Phase != Phase.Preparation || !Structures.Contains(building) || !CanPlace(cell) || Gold < MoveCost(building))
                return false;
            Gold -= MoveCost(building);
            building.Cell = cell;
            RefreshLayout();
            return true;
        }

        public bool ReturnCurrentPreparationBuilding(Structure building)
        {
            if (Phase != Phase.Preparation || building == null || !Structures.Contains(building)
                || building.PlacedInWave != WaveIndex)
                return false;

            var playedWords = new List<PlayedWord> { building.Origin };
            playedWords.AddRange(building.Mods.Where(mod => mod != null));
            var returned = playedWords.SelectMany(played => played.ConsumedTiles ?? Array.Empty<Tile>()).ToArray();
            if (returned.Length == 0 || Hand.Count + returned.Length > HandLimit
                || returned.Any(tile => tile == null || Hand.Contains(tile))
                || returned.Distinct().Count() != returned.Length)
                return false;

            Structures.Remove(building);
            Hand.AddRange(returned);
            HandRevision++;
            handOrderBeforeDrag = null;
            RefreshLayout();
            return true;
        }

        public bool SaveSpell(Word word, Reading reading)
        {
            if (!CanPlay(word, reading) || reading.IsBuilding || reading.IsMod || Spells.Count >= 2)
                return false;
            Spells.Add(Consume(word, reading));
            return true;
        }

        public bool SaveSpellFromHand(HandWordMatch match, Reading reading)
        {
            if (!CanPlay(match, reading) || reading.IsBuilding || reading.IsMod || Spells.Count >= 2)
                return false;
            Spells.Add(Consume(match, reading));
            return true;
        }

        private void AdjustHp(Structure building, float previous)
        {
            float maximum = MaxHp(building);
            building.Hp = Mathf.Clamp(building.Hp + Mathf.Max(0, maximum - previous), 0, maximum);
        }

        private void RefreshLayout()
        {
            routes = null;
            var previousFields = FieldWords.ToDictionary(FieldKey);
            FieldWords.Clear();
            foreach (var building in Structures)
                building.FieldWords.Clear();
            foreach (var building in Structures)
            {
                ScanField(building, Vector2Int.right, previousFields);
                ScanField(building, Vector2Int.up, previousFields);
            }
            foreach (var building in Structures)
            {
                RefreshFieldActions(building);
                // Слово меняет предел ХП. Восстановление здоровья оставляем лечению.
                building.Hp = Mathf.Min(building.Hp, MaxHp(building));
            }
        }

        private static (string word, Vector2Int first, Vector2Int second) FieldKey(FieldWord field) =>
            (field.Word.word, field.Members[0].Cell, field.Members[1].Cell);

        private void ScanField(Structure first, Vector2Int step,
            Dictionary<(string word, Vector2Int first, Vector2Int second), FieldWord> previousFields)
        {
            if (At(first.Cell - step) != null)
                return;
            var members = new List<Structure> { first };
            for (var next = At(first.Cell + step); next != null; next = At(next.Cell + step))
                members.Add(next);
            if (members.Count < 3)
                return;
            var word = Catalog.Find(new string(members.Select(member => member.Letter).ToArray()));
            if (word == null)
                return;
            var key = (word.word, first.Cell, members[1].Cell);
            if (!previousFields.TryGetValue(key, out var field) || !field.Members.SequenceEqual(members))
                field = new FieldWord { Word = word, Members = members.ToArray(), Effects = Catalog.Effects(word.field).ToArray() };
            FieldWords.Add(field);
            foreach (var member in members)
                member.FieldWords.Add(field);
        }

        public bool StartWave()
        {
            if (Phase != Phase.Preparation || Structures.Count == 0)
                return false;
            Draft.Clear();
            Phase = Phase.Wave;
            Spawned = 0;
            WaveTimeRemaining = WaveDuration;
            timeToSpawn = LevelPlan.Wave.FirstSpawnDelay;
            Report = new WaveReport();
            return true;
        }

        private void CompleteWave(bool timedOut)
        {
            if (!timedOut && WaveTimeRemaining > 0)
                CollectRemainingHarvest(WaveTimeRemaining);
            Report.TimedOut = timedOut;
            WaveTimeRemaining = 0;
            Enemies.Clear();
            Projectiles.Clear();
            LastReport = Report;
            if (WaveIndex + 1 == TotalWaves)
            {
                Phase = Phase.Victory;
                return;
            }
            WaveIndex++;
            Phase = Phase.Preparation;
            RerollCost = Mathf.Max(0, RerollCost - 1);
            FillHand();
        }
    }
}

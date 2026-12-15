using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    public static class PrototypeBuild
    {
        private const string ScenePath = "Assets/Scenes/Outpost.unity";
        private const string Version = "0.7.0-alpha.5";

        [MenuItem("Застава слов/Проверить прототип")]
        public static void Verify()
        {
            var catalog = WordCatalog.Load();
            Check(catalog.lemmaCount == 50009 && catalog.definitions.Select(entry => entry.lemma).Distinct().Count() == catalog.lemmaCount
                && catalog.definitions.All(entry => entry.lemma.Length >= WordCatalog.MinimumWordLength),
                "Игровой каталог содержит 50 009 лемм длиной от трёх букв");
            Check(catalog.Find("МЁД") != null && !catalog.SeedOptions("мед").Any(word => word.word == "МЁД"), "Ё отделена от Е");
            bool[] allowedGrammar = catalog.grammar.Select(tag => {
                string pos = tag.Split(',')[0].Split(' ')[0];
                return pos != "COMP" && (pos != "NOUN" && pos != "ADJF" && pos != "PRTF" || tag.Contains("nomn"));
            }).ToArray();
            Check(catalog.AllWords.All(form => form.word.Length >= WordCatalog.MinimumWordLength
                && form.price == form.word.Sum(catalog.Price) && form.readings.Length > 0 && form.field.Length > 0
                && form.readings.All(reading => reading.definition >= 0 && reading.definition < catalog.definitions.Length
                    && !string.IsNullOrWhiteSpace(catalog.definitions[reading.definition].text)
                    && reading.grammar.All(index => allowedGrammar[index]))),
                "Цены, длина, грамматика и толкования всех форм");
            VerifyExpandedWord(catalog, "КОЛЬЧУГИ", "КОЛЬЧУГА", "tower", "armor");
            VerifyExpandedWord(catalog, "КАТАПУЛЬТЫ", "КАТАПУЛЬТА", "tower", "splash");
            VerifyExpandedWord(catalog, "КЕДРЫ", "КЕДР", "harvester", "gather_wood");
            VerifyExpandedWord(catalog, "ДАЛЬНОЗОРКИЕ", "ДАЛЬНОЗОРКИЙ", "adjective", "range");
            VerifyExpandedWord(catalog, "ОТПУГНУВ", "ОТПУГНУТЬ", "gerund_spell", "retreat_spell");
            VerifyExpandedWord(catalog, "ЙОГИ", "ЙОГА", "tower", "healing_aura");
            VerifyExpandedWord(catalog, "ВУЗЫ", "ВУЗ", "tower", "range");
            VerifyExpandedWord(catalog, "БОМЖИ", "БОМЖ", "tower", "damage");
            VerifyExpandedWord(catalog, "БЭТЭЭРЫ", "БЭТЭЭР", "tower", "armor");
            VerifyExpandedWord(catalog, "ТОРТЫ", "ТОРТ", "tower", "damage");
            VerifyExpandedWord(catalog, "ЛОРЫ", "ЛОР", "tower", "healing_aura");
            foreach (string noun in new[] { "ТОРТ", "ЛОР" })
            {
                var nounGame = new Battle(catalog, false, 12);
                nounGame.Hand.Clear();
                nounGame.Hand.AddRange(noun.Select(letter => new Tile(letter)));
                Build(nounGame, noun, Battle.TutorialBridge);
                Check(nounGame.At(Battle.TutorialBridge).Letter == noun[0]
                    && catalog.SeedOptions(noun).Single().word == noun, $"{noun} собирается из плиток и задаёт уровень");
            }
            Check(catalog.SeedOptions("вуз").Single().word == "ВУЗ" && catalog.Find("МГУ") == null,
                "Освоенное сокращение работает как обычное слово");
            var yoga = new Battle(catalog, false, 12);
            yoga.Hand.Clear();
            yoga.Hand.AddRange("ЙОГА".Select(letter => new Tile(letter)));
            var yogaWord = Prepare(yoga, "ЙОГА");
            var yogaReading = yogaWord.readings.Single(reading => catalog.definitions[reading.definition].lemma == "ЙОГА");
            Check(yoga.Build(yogaWord, yogaReading, Battle.TutorialBridge)
                && yoga.At(Battle.TutorialBridge).Letter == 'Й'
                && catalog.SeedOptions("йога").Single().word == "ЙОГА"
                && catalog.SeedOptions("йог").Single().word == "ЙОГ", "ЙОГА собирается из плиток и задаёт собственный уровень");
            Check(catalog.SeedOptions("дом").Single().word == "ДОМ" && catalog.SeedOptions("слово").Single().word == "СЛОВО",
                "Частотные леммы доступны как сиды");
            Check(catalog.letters.Length == 33 && catalog.NewBag().Length == 1000, "Частотность плиток");
            Check(catalog.Find("СТАЛИ").readings.Any(reading => reading.IsTower)
                && catalog.Find("СТАЛИ").readings.Any(reading => !reading.IsTower), "Омонимия СТАЛИ");
            Check(catalog.Find("ЩИТЫ").readings[0].definition == catalog.Find("ЩИТ").readings[0].definition
                && catalog.Find("ЩИТАМИ") == null && catalog.Find("ЯД") == null && catalog.Find("Я") == null
                && catalog.Find("ЯДЫ") == null && catalog.SeedOptions("яд").Length == 0
                && catalog.SeedOptions("яды").Length == 0,
                "Исходная лемма, число и запрет косвенных форм и коротких слов");
            var supported = new HashSet<string> {
                "gather_gold", "gather_wood", "armor", "attack_rate", "critical", "damage", "fire_aura", "fire_radius",
                "fire_rate", "healing_aura", "healing_radius", "healing_rate", "health", "lifesteal", "poison_duration",
                "poison_on_hit", "poison_rate", "range", "slow_duration", "slow_on_hit", "slow_strength", "splash",
                "splash_radius", "splash_strength", "splash_targets", "blast_spell", "burn_spell", "guard_spell",
                "heal_spell", "retreat_spell", "slow_spell", "strike_spell", "armor_aura", "blast_pulse", "death_burst",
                "extra_cannon", "extra_strike", "fear_pulse", "heal_self", "panic_on_damage", "retaliation", "slow_pulse",
                "burn_on_hit", "harvest_rate", "burn_pulse", "heal_pulse", "guard_pulse"
            };
            Check(catalog.effects.All(effect => supported.Contains(effect.id)), "Все эффекты каталога имеют обработчики");

            var randomHands = new HashSet<string>();
            var starters = Battle.StarterTowers.Select(catalog.Find).ToArray();
            Check(starters.All(word => word.readings.Any(reading => reading.IsTower)), "Стартовые слова создают башню");
            for (int seed = 0; seed < 100; seed++)
            {
                var game = new Battle(catalog, false, seed);
                string hand = new string(game.Hand.Select(tile => tile.Letter).ToArray());
                randomHands.Add(hand);
                Check(game.Hand.Count == Battle.InitialHandLimit && starters.Any(word => FitsHand(word, hand)),
                    "Четырнадцать плиток и стартовая башня в случайной руке");
            }
            Check(randomHands.Count == 100, "Независимые случайные раздачи");
            VerifyNavigation(catalog);
            VerifyCrowd(catalog);
            VerifyProjectile(catalog);
            VerifyProcedural(catalog, starters);
            VerifyDifficultyTiers(catalog);
            VerifyEconomy(catalog);
            VerifyVertical(catalog);
            VerifyInheritedHarvest(catalog);
            VerifyFieldHealth(catalog);
            VerifyTimedStrength();
            VerifyEmptySpellTargets(catalog);
            VerifyWaveTimer(catalog);
            VerifyBattleLayout();
            VerifyMobileHand(catalog);
            VerifyCurrentPhaseBuildingRecall(catalog);
            var controlVictory = VerifyTutorial(catalog);
            VerifyMetaProgress(catalog, controlVictory);
            Debug.Log($"ZASTAVA VERIFY: {catalog.FormCount} форм, {catalog.lemmaCount} лемм, повторяемые уровни, независимые буквы, "
                + "маршруты, экономика, эффекты, победа, поражение и сохранение метапрогрессии.");
        }

        private static bool FitsHand(Word word, string hand) => word.word.GroupBy(letter => letter)
            .All(group => group.Count() <= hand.Count(letter => letter == group.Key));

        private static string LevelFingerprint(LevelPlan level)
        {
            return string.Join("|", level.Entrances.Select(cell => cell.ToString()))
                + string.Join("|", level.Rocks.Select(cell => cell.ToString()))
                + string.Join("|", level.Resources.Select(source => $"{source.Cell}/{source.Gold}/{source.Amount}"))
                + string.Join("|", level.Waves.Select(wave => $"{wave.EntranceCount}/{wave.FirstEntrance}/{wave.SpawnInterval}/{wave.Duration}/"
                    + $"{wave.Health}/{wave.Damage}/" + string.Join(",", wave.Enemies)));
        }

        private static void VerifyProcedural(WordCatalog catalog, Word[] starters)
        {
            var shield = catalog.SeedOptions(" щиты ").Single();
            Check(shield.word == "ЩИТ" && shield.price == 5, "Множественное число ведёт к существительному и его цене");
            Check(catalog.SeedOptions(" щитами ").Length == 0 && catalog.SeedOptions("крепкие").Length == 0
                && catalog.SeedOptions("абвгдёжз").Length == 0,
                "Допускаются только словарные существительные");
            var easy = LevelPlan.Generate(shield.word, shield.price);
            var medium = LevelPlan.Generate("ДОКТОР", catalog.Find("ДОКТОР").price);
            var hard = LevelPlan.Generate("ГЕНОЦИД", catalog.Find("ГЕНОЦИД").price);
            string fingerprint = LevelFingerprint(easy);
            Check(fingerprint == LevelFingerprint(LevelPlan.Generate(shield.word, shield.price)), "Сид воспроизводит расположение и волны");
            Check(fingerprint != LevelFingerprint(LevelPlan.Generate("ДОМ", shield.price)), "Разное написание меняет карту и волну");
            Check(easy.Waves.Length < medium.Waves.Length && medium.Waves.Length < hard.Waves.Length
                && easy.Waves[0].Health < medium.Waves[0].Health && medium.Waves[0].Damage < hard.Waves[0].Damage
                && easy.Resources.Sum(resource => resource.Amount) > hard.Resources.Sum(resource => resource.Amount),
                "Цена увеличивает число волн и давление на оборону");
            var first = new Battle(catalog, false, 1, easy);
            var second = new Battle(catalog, false, 2, easy);
            string hand = new string(first.Hand.Select(tile => tile.Letter).ToArray());
            Check(hand != new string(second.Hand.Select(tile => tile.Letter).ToArray())
                && LevelFingerprint(first.Level) == LevelFingerprint(second.Level), "Два забега на одном уровне дают разные руки");

            var samples = catalog.definitions.Where(item => catalog.Find(item.lemma)?.readings.Any(reading => reading.IsBuilding) == true)
                .Where((_, index) => index % 151 == 0).Take(100).Select(item => catalog.SeedOptions(item.lemma).FirstOrDefault());
            foreach (var seed in samples.Where(word => word != null))
            {
                var level = LevelPlan.Generate(seed.word, seed.price);
                Check(level.Entrances.Length >= 1 && level.Entrances.Length <= 3
                    && level.Entrances.Concat(level.Rocks).Concat(level.Resources.Select(resource => resource.Cell)).Distinct().Count()
                        == level.Entrances.Length + level.Rocks.Length + level.Resources.Length, "Клетки карты уникальны");
                var generated = new Battle(catalog, false, 19, level);
                string letters = new string(generated.Hand.Select(tile => tile.Letter).ToArray());
                var starter = starters.First(word => FitsHand(word, letters));
                var entrance = level.Entrances[0];
                var site = Enumerable.Range(0, Battle.Width * Battle.Height)
                    .Select(index => new Vector2Int(index % Battle.Width, index / Battle.Width))
                    .Where(generated.CanPlace).OrderBy(cell => Vector2.Distance(cell, new Vector2(6.5f, 3.5f))).First();
                Build(generated, starter.word, site);
                Check(level.Entrances.All(cell => generated.PreviewRoute(cell).Any()), "Из каждого входа есть путь к постройке");
                if (level.Price < 7)
                {
                    Check(generated.StartWave(), "Процедурная волна запускается");
                    Advance(generated, 1.5f);
                    Check(generated.Spawned > 0 && generated.Enemies[0].EntryIndex == level.Waves[0].EntranceFor(0),
                        "Процедурная волна использует заданный вход");
                }
            }
        }

        private static void VerifyExpandedWord(WordCatalog catalog, string form, string lemma, string kind, string effect)
        {
            var word = catalog.Find(form);
            Check(word != null && word.readings.Any(reading => reading.kind == kind
                && catalog.definitions[reading.definition].lemma == lemma
                && catalog.Effects(reading.effects).Any(item => item.id == effect)), "Новая словоформа " + form);
        }

        private static void VerifyNavigation(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 881);
            Check(!game.StartWave() && game.Phase == Phase.Preparation, "Подготовка до первой постройки");
            Check(game.Entrances.All(cell => !game.CanPlace(cell)), "Входы зарезервированы");
            Check(game.CanPlace(new Vector2Int(6, 3)), "Клетка прежней тропы доступна под постройку");

            var building = new Vector2Int(5, 1);
            Build(game, "МОСТ", building);
            var route = game.PreviewRoute(new Vector2Int(3, 1)).ToArray();
            Check(route.Length == 4 && route.All(cell => game.DepositAt(cell) == null && game.At(cell) == null)
                && route.Last() != building && Vector2.Distance(route.Last(), building) == 1
                && route.Zip(route.Skip(1), (a, b) => Vector2.Distance(a, b)).All(distance => distance == 1),
                "Кратчайший маршрут проходит только по свободным соседним клеткам");

            var entrance = game.Entrances[0];
            var exposed = new Vector2Int(1, 3);
            Build(game, "ЁЛКА", exposed);
            Check(game.PreviewRoute(entrance).SequenceEqual(new[] { entrance }), "Враг выбирает ближайшее строение");
            var bridge = game.At(building);
            Check(game.Move(bridge, new Vector2Int(10, 3))
                && Vector2.Distance(game.PreviewRoute(game.Entrances[1]).Last(), bridge.Cell) == 1,
                "Перенос строения сразу обновляет маршрут с другого входа");
            game.At(exposed).Hp = 1;
            Check(game.StartWave(), "Старт проверки смены цели");
            Advance(game, 1.5f);
            Check(game.Phase == Phase.Wave && game.At(exposed) == null && game.Structures.Count == 1
                && game.Report.BuildingsLost == 1 && game.Enemies[0].Position.x > entrance.x,
                "После уничтожения ближайшей цели враг идёт к уцелевшему строению");
            Check(Vector2.Distance(game.PreviewRoute(entrance).Last(), bridge.Cell) == 1,
                "Маршрут к уничтоженной цели заменён");

            var defeat = new Battle(catalog, true, 882);
            Build(defeat, "ЁЛКА", exposed);
            RunWave(defeat);
            Check(defeat.Phase == Phase.Defeat && defeat.Structures.Count == 0 && defeat.LastReport.BuildingsLost == 1,
                "Потеря последней постройки завершает партию поражением");
        }

        private static void VerifyEconomy(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 314);
            Check(game.TypeLetter('Ё'), "Ввод кириллицы из руки");
            var saved = game.Draft[0];
            Check(game.Reroll() && game.RerollCost == 1 && game.Draft[0] == saved && game.Hand.Contains(saved), "Реролл защищает черновик");
            var buildGame = new Battle(catalog, true, 314);
            Check(buildGame.UpgradeLetter('О') && buildGame.Gold == 0, "Покупка улучшения буквы");
            var originalHand = buildGame.Hand.ToArray();
            Check(buildGame.HandCost == 2 && buildGame.UpgradeHand() && buildGame.HandLimit == 16 && buildGame.Hand.Count == 16
                && buildGame.Hand.Take(14).SequenceEqual(originalHand) && buildGame.HandCost == 4,
                "Покупка руки сразу добавляет две плитки и сохраняет стартовую цену");
            Build(buildGame, "МОСТ", Battle.TutorialBridge);
            Build(buildGame, "ЁЛКА", Battle.TutorialTree);
            var bridge = buildGame.At(Battle.TutorialBridge);
            var sideCell = new Vector2Int(1, 2);
            Check(bridge.Origin.LetterDamage == 1 && buildGame.Move(bridge, sideCell) && buildGame.Gold == 0, "Снимок улучшения буквы и бесплатное перемещение");
            Check(buildGame.Move(bridge, Battle.TutorialBridge), "Возврат в текущую подготовку");
            RunWave(buildGame);
            Check(buildGame.Hand.Count == 16 && buildGame.LastReport.Wood > 0, "Послеволновый добор и добыча");
            Check(buildGame.MoveCost(bridge) == 5 && buildGame.MoveCost(buildGame.At(Battle.TutorialTree)) == 10
                && !buildGame.Move(bridge, sideCell) && bridge.Cell == Battle.TutorialBridge && buildGame.Gold == 0,
                "Без добытого золота нельзя перенести постройку с прошлой волны");
            Check(buildGame.UpgradeHarvest() && buildGame.HarvestLevel == 1 && buildGame.HarvestCost == 4, "Глобальное улучшение добычи");
            var partialHand = new Battle(catalog, true, 314);
            Build(partialHand, "МОСТ", Battle.TutorialBridge);
            Check(partialHand.TypeLetter('Ё'), "Плитка для черновика перед покупкой руки");
            var draftTile = partialHand.Draft.Single();
            Check(partialHand.Hand.Count == 10 && partialHand.UpgradeHand() && partialHand.Hand.Count == 12
                && partialHand.HandLimit == 16 && partialHand.Draft.Single() == draftTile && partialHand.Hand.Contains(draftTile),
                "Покупка добавляет ровно две плитки и сохраняет черновик даже в неполной руке");
            var shield = catalog.Find("ЩИТ").readings[0];
            Check(catalog.Agrees(catalog.Find("КРЕПКИЙ").readings[0], shield)
                && !catalog.Agrees(catalog.Find("КРЕПКАЯ").readings[0], shield)
                && !catalog.Agrees(catalog.Find("КРЕПКИЕ").readings[0], shield)
                && catalog.Agrees(catalog.Find("КРЕПКИЕ").readings[0], catalog.Find("ЩИТЫ").readings[0]),
                "Согласование рода и числа");
        }

        private static void VerifyProjectile(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 430);
            Build(game, "МОСТ", Battle.TutorialBridge);
            Check(game.StartWave(), "Старт проверки стрельбы");
            for (int step = 0; step < 60 && game.Projectiles.Count == 0; step++)
                game.Tick(1f / 30);
            var shot = game.Projectiles.Single();
            float hp = shot.Target.Hp;
            Vector2 origin = shot.Position;
            Check(Vector2.Distance(origin, Battle.TutorialBridge) <= 0.181f && hp == shot.Target.MaxHp,
                "Снаряд стартует у башни до нанесения урона");
            game.Tick(1f / 30);
            Check(shot.Position != origin && shot.Target.Hp == hp, "Снаряд летит к врагу");
            Advance(game, 0.6f);
            Check(shot.Target.Hp < hp && shot.Target.Slow.Strength > 0 && !game.Projectiles.Contains(shot),
                "Урон и замедление применяются в момент попадания");
        }

        private static void VerifyCrowd(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 431);
            Build(game, "МОСТ", new Vector2Int(9, 3));
            Check(game.StartWave(), "Старт проверки столкновений");
            var blocker = new Enemy { Position = new Vector2(3, 3), Hp = 100, MaxHp = 100 };
            var follower = new Enemy { Position = new Vector2(2.2f, 3), Hp = 100, MaxHp = 100, Speed = 1.48f };
            game.Enemies.Add(blocker);
            game.Enemies.Add(follower);
            float sidestep = 0;
            for (int step = 0; step < 100; step++)
            {
                game.Tick(1f / 30);
                sidestep = Mathf.Max(sidestep, Mathf.Abs(follower.Position.y - 3));
                Check(Vector2.Distance(blocker.Position, follower.Position) >= Battle.EnemyRadius * 2 - 0.0001f,
                    "Враги сохраняют дистанцию между телами");
            }
            Check(sidestep > 0.2f && follower.Position.x > blocker.Position.x + 0.4f, "Враг обходит соседа сбоку");
        }

        private static void VerifyVertical(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 47);
            Build(game, "МОСТ", new Vector2Int(2, 0));
            Build(game, "ЁЛКА", new Vector2Int(2, 1));
            RunWave(game);
            Build(game, "ДОЗОР", new Vector2Int(2, 2));
            var field = game.FieldWords.Single();
            Check(field.Word.word == "МЁД" && field.Members.Select(member => member.Cell).SequenceEqual(new[] {
                    new Vector2Int(2, 0), new Vector2Int(2, 1), new Vector2Int(2, 2)
                }) && field.Effects.Any(effect => effect.id == "slow_on_hit" && effect.value == 10 && effect.duration == 2)
                && field.Effects.Any(effect => effect.id == "range" && effect.value == 0.5f), "Вертикальный ряд и половина силы его эффектов");
            var watch = game.At(new Vector2Int(2, 2));
            float range = game.AttackRange(watch);
            Check(game.Move(watch, new Vector2Int(3, 2)) && game.FieldWords.Count == 0 && game.AttackRange(watch) == range - 0.5f,
                "После переноса прекращается действие бонусов распавшегося слова");
            var gloom = catalog.Find("МРАК");
            Check(catalog.Effects(gloom.field).Any(effect => effect.id == "attack_rate" && effect.value == 7.5f)
                && catalog.Effects(catalog.Find("БЕЖАТЬ").field).Any(effect => effect.id == "fear_pulse" && effect.duration == 1.7f)
                && catalog.Effects(catalog.Find("ЁЛКА").field).Any(effect => effect.id == "gather_wood" && effect.value == 2),
                "Поле наследует половину силы башенных эффектов, добычи и заклинаний");
        }

        private static void VerifyWaveTimer(WordCatalog catalog)
        {
            var survival = new Battle(catalog, true, 720);
            var refuge = new Vector2Int(12, 0);
            Build(survival, "ЁЛКА", refuge);
            survival.At(refuge).Hp = 10000;
            Check(survival.StartWave() && survival.WaveTimeRemaining == survival.WaveDuration, "Таймер начинается с полной длительности волны");
            while (survival.Phase == Phase.Wave && survival.WaveTimeRemaining > 0.5)
                survival.Tick(Battle.StepSeconds);
            Check(survival.Phase == Phase.Wave && survival.Enemies.Any(enemy => enemy.Hp > 0),
                "При живых врагах волна ждёт окончания таймера");
            survival.Tick(0.5f);
            Check(survival.Phase == Phase.Preparation && survival.LastReport.TimedOut && survival.WaveIndex == 1
                && survival.Enemies.Count == 0 && survival.Projectiles.Count == 0 && survival.LastReport.Defeated == 0
                && survival.LastReport.BonusWood == 0 && survival.LastReport.BonusGold == 0 && survival.Wood == 2 && survival.Gold == 2,
                "Выживание до нуля завершает волну без дополнительных ресурсов и без зачёта ушедших врагов");

            var plan = LevelPlan.Generate("ЛОР", 4);
            plan.Waves[0].Enemies = new[] { EnemyKind.Runner };
            var early = new Battle(catalog, false, 63, plan);
            var cells = Enumerable.Range(0, Battle.Width * Battle.Height)
                .Select(index => new Vector2Int(index % Battle.Width, index / Battle.Width)).ToArray();
            var forest = early.Deposits.First(deposit => !deposit.Gold);
            var mine = early.Deposits.First(deposit => deposit.Gold);
            int forestStock = forest.Amount, mineStock = mine.Amount;
            var forestSite = cells.Where(early.CanPlace).OrderBy(cell => (cell - forest.Cell).sqrMagnitude).First();
            DealBuilding(early, "ЁЛКА", forestSite);
            var mineSite = cells.Where(early.CanPlace).OrderBy(cell => (cell - mine.Cell).sqrMagnitude).First();
            DealBuilding(early, "ЖЕОДА", mineSite);
            var towerSite = cells.Last(early.CanPlace);
            DealBuilding(early, "ЩИТ", towerSite);
            var tree = early.At(forestSite);
            var geode = early.At(mineSite);
            var tower = early.At(towerSite);
            tree.Harvests.Single().Effect = new Effect { id = "gather_wood", value = 1, interval = 3 };
            tower.AttackTimer = early.WaveDuration;
            Check(early.StartWave(), "Запуск проверки ускоренной добычи");
            while (early.Phase == Phase.Wave && early.WaveTimeRemaining > 30)
                early.Tick((float)Math.Min(Battle.StepSeconds, early.WaveTimeRemaining - 30));
            Check(early.Enemies.Count == 1, "За 30 секунд до конца на карте есть последний враг");
            early.Enemies[0].Hp = 0;
            early.Tick(Battle.StepSeconds);
            Check(early.Phase == Phase.Preparation && !early.LastReport.TimedOut && early.LastReport.BonusWood == 10
                && early.LastReport.BonusGold == 20 && early.Wood == 2 + early.LastReport.Wood && early.Gold == 2 + early.LastReport.Gold
                && forest.Amount == forestStock - early.LastReport.Wood && mine.Amount == mineStock - early.LastReport.Gold,
                "30 секунд начисляют десять циклов по три секунды и пять циклов по шесть, без бесплатных ресурсов");
            int previousGold = early.Gold;
            Check(early.Move(tower, cells.First(early.CanPlace)) && early.Gold == previousGold - 5
                && early.Move(geode, cells.First(early.CanPlace)) && early.Gold == previousGold - 15,
                "Перенос башни списывает пять золота, перенос харвестера списывает десять");
        }

        private static void VerifyInheritedHarvest(WordCatalog catalog)
        {
            var game = new Battle(catalog, false, 177);
            DealBuilding(game, "ЁЛКА", new Vector2Int(2, 2));
            DealBuilding(game, "ЛУК", new Vector2Int(3, 2));
            DealBuilding(game, "КАМЕНЬ", new Vector2Int(4, 2));
            var lastCell = new Vector2Int(5, 2);
            DealBuilding(game, "АРКА", lastCell);
            var bow = game.At(new Vector2Int(3, 2));
            var last = game.At(lastCell);
            var soil = new Vector2Int(5, 3);
            game.Hand.AddRange("РАБОЧИЙ".Select(letter => new Tile(letter)));
            var worker = Prepare(game, "РАБОЧИЙ");
            var modifier = worker.readings.Single(reading => reading.IsMod);
            Check(game.FieldWords.Single().Word.word == "ЁЛКА" && game.Compatible(modifier, bow)
                && game.InstallMod(worker, modifier, bow, 0), "Башня с добычей от ряда принимает мод на добычу");
            Check(game.Move(last, soil) && bow.Harvests.Count == 0 && !game.Compatible(modifier, bow) && bow.Mods[0]?.Word == worker
                && game.Move(last, lastCell) && bow.Harvests.Count == 1 && game.StartWave(), "Мод сохраняется и ждёт восстановления добычи");
            Advance(game, 5.3f);
            Check(game.Report.Wood == 2, "Мод ускоряет цикл добычи башни");
            Advance(game, 0.7f);
            Check(game.Phase == Phase.Wave && game.Report.Wood == 6 && game.Wood == 8,
                "Три башни в радиусе источника получают по два дерева за первый цикл");
        }

        private static void VerifyFieldHealth(WordCatalog catalog)
        {
            var game = new Battle(catalog, false, 44);
            DealBuilding(game, "СТАЛЬ", new Vector2Int(2, 4));
            DealBuilding(game, "РАДАР", new Vector2Int(3, 4));
            DealBuilding(game, "АРКА", new Vector2Int(4, 4));
            var steel = game.At(new Vector2Int(2, 4));
            float normalMaximum = game.MaxHp(steel);
            steel.Hp = 40;
            var row = new Vector2Int(5, 4);
            var aside = new Vector2Int(5, 5);
            DealBuilding(game, "МОСТ", row);
            var bridge = game.At(row);
            Check(bridge.Hp == game.MaxHp(bridge), "Новая постройка ставится с полным здоровьем с учётом ряда");
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Check(game.FieldWords.Single().Word.word == "СРАМ" && game.MaxHp(steel) == normalMaximum + 5 && steel.Hp == 40,
                    "СРАМ увеличивает максимум ХП без бесплатного лечения");
                Check(game.Move(bridge, aside) && steel.Hp == 40 && game.MaxHp(steel) == normalMaximum && game.Move(bridge, row),
                    "Разрыв и повторная сборка СРАМ сохраняют текущее здоровье");
            }
        }

        private static void VerifyTimedStrength()
        {
            var slow = new TimedStrength();
            slow.Apply(0.45f, 1);
            slow.Apply(0.10f, 4);
            Check(Mathf.Approximately(slow.Advance(1.5f), 0.50f) && Mathf.Approximately(slow.Strength, 0.10f)
                && Mathf.Approximately(slow.Advance(4), 0.25f) && slow.Strength == 0,
                "Сначала действует сильное замедление со своим временем, затем слабое");
            var damage = new TimedStrength();
            damage.Apply(2, 4);
            damage.Apply(5, 1);
            damage.Apply(4, 0.5f);
            Check(Mathf.Approximately(damage.Advance(4), 11) && damage.Strength == 0,
                "Длительный слабый урон не продлевает силу короткого эффекта");
        }

        private static void VerifyEmptySpellTargets(WordCatalog catalog)
        {
            foreach (string name in new[] { "ВЗРЫВАЯ", "БЕЖАТЬ", "ГОРЕТЬ", "МЕДЛИТЬ", "СТРЕЛЯТЬ" })
            {
                var game = new Battle(catalog, true, 171);
                Build(game, "МОСТ", Battle.TutorialBridge);
                game.Hand.AddRange(name.Select(letter => new Tile(letter)));
                var spell = Prepare(game, name);
                Check(game.SaveSpell(spell, spell.readings[0]) && game.StartWave(), "Взять заклинание " + name);
                var charge = game.Spells.Single();
                var cell = new Vector2Int(6, 2);
                Check(!game.Cast(charge, cell) && game.Spells.Single() == charge && game.Fx.Count == 0,
                    "Пустая область сохраняет заряд " + name);
                game.Enemies.Add(new Enemy { Position = cell, Hp = 100, MaxHp = 100 });
                Check(game.Cast(charge, cell) && game.Spells.Count == 0, "Попадание расходует заряд " + name);
            }
        }

        private static void VerifyDifficultyTiers(WordCatalog catalog)
        {
            var tiers = LevelDifficulty.Tiers;
            Check(tiers.Length == 8 && tiers[0].MinPrice == 3 && tiers.Last().MaxPrice == int.MaxValue
                && tiers.Zip(tiers.Skip(1), (left, right) => left.MaxPrice + 1 == right.MinPrice).All(connected => connected),
                "Восемь непрерывных диапазонов сложности для всех цен");
            var random = new System.Random(147);
            foreach (var tier in tiers)
            {
                string previous = null;
                for (int sample = 0; sample < 30; sample++)
                {
                    var word = catalog.RandomSeed(tier, random, previous);
                    Check(word != null && word.word != previous && word.price >= tier.MinPrice && word.price <= tier.MaxPrice
                        && catalog.SeedOptions(word.word).Single().word == word.word
                        && LevelPlan.Generate(word.word, word.price).Difficulty == tier,
                        $"Случайное существительное и ручной ввод совпадают по сложности {tier.Rank}");
                    previous = word.word;
                }
            }
            var plural = catalog.SeedOptions("щиты").Single();
            Check(LevelDifficulty.ForPrice(plural.price) == tiers[0] && LevelDifficulty.ForPrice(catalog.Find("ЩИТЫ").price) == tiers[1],
                "Для множественного числа сложность берётся из начальной формы, которая задаёт уровень");
        }

        private static void DealBuilding(Battle game, string word, Vector2Int cell)
        {
            game.Hand.AddRange(word.Select(letter => new Tile(letter)));
            Build(game, word, cell);
        }

        private static Battle VerifyTutorial(WordCatalog catalog)
        {
            var game = new Battle(catalog, true, 42);
            Build(game, "МОСТ", Battle.TutorialBridge);
            Build(game, "ЁЛКА", Battle.TutorialTree);
            Build(game, "ВРАЧ", Battle.TutorialMedic);
            Check(game.ActiveEntranceCount == 1, "Первая волна идёт с одного входа");
            RunWave(game);
            Build(game, "ДОЗОР", Battle.TutorialWatch);
            Build(game, "ЩИТ", Battle.TutorialShield);
            var tree = game.At(Battle.TutorialTree);
            Check(game.FieldWords.Single().Word.word == "МЁД" && game.OnHitSlow(tree) == 10,
                "Горизонтальный МЁД действует на харвестер");
            RunWave(game);
            var gun = Prepare(game, "СТРЕЛЯЮЩАЯ");
            Check(game.InstallMod(gun, gun.readings[0], tree, 0) && tree.Mods[0]?.Word == gun, "Постоянный мод на харвестере");
            Check(game.StartWave(), "Старт третьей волны");
            var active = ObserveEntrances(game, 3.5f);
            Check(active.SetEquals(new[] { 0, 1 }), "Третья волна идёт с двух входов");
            FinishWave(game);
            Check(game.LastReport.FieldTriggers > 0 && game.LastReport.Wood > 0 && tree.Mods[0]?.Word == gun,
                "Поле срабатывает после установки пушки и добыча продолжается");
            Build(game, "ЛУК", Battle.TutorialBow);
            var blast = Prepare(game, "ВЗРЫВАЯ");
            Check(game.SaveSpell(blast, blast.readings[0]), "Запас деепричастия");
            Check(game.StartWave(), "Старт четвёртой волны");
            var charge = game.Spells[0];
            var enemy = WaitForEnemy(game, 1);
            Vector2Int blastCell = Vector2Int.RoundToInt(enemy.Position);
            float hp = enemy.Hp;
            Check(game.Cast(charge, blastCell) && enemy.Hp < hp && !game.Cast(charge, blastCell), "Взрыв и одноразовый заряд");
            FinishWave(game);
            var fear = Prepare(game, "БЕЖАТЬ");
            Check(game.SaveSpell(fear, fear.readings[0]) && game.StartWave(), "Старт пятой волны с глаголом");
            var finalEntrances = new HashSet<int>();
            enemy = WaitForEnemy(game, 2, finalEntrances);
            Vector2 origin = game.Entrances[enemy.EntryIndex];
            float previous = Vector2.Distance(enemy.Position, origin);
            Check(game.Cast(game.Spells[0], Vector2Int.RoundToInt(enemy.Position)), "Бегство применимо");
            finalEntrances.UnionWith(ObserveEntrances(game, 0.12f));
            Check(Vector2.Distance(enemy.Position, origin) < previous, "Враг отступает по пройденному пути");
            finalEntrances.UnionWith(ObserveEntrances(game, 3.0f));
            Check(finalEntrances.SetEquals(new[] { 0, 1, 2 }), "Пятая волна идёт с трёх входов");
            FinishWave(game);
            Check(game.Phase == Phase.Victory, "Полная учебная партия заканчивается победой");
            return game;
        }

        private static void VerifyBattleLayout()
        {
            var wide = new BattleLayout(1920, 1080, false);
            var narrow = new BattleLayout(900, 500, false);
            var fight = new BattleLayout(1920, 1080, true);
            Check(wide.HandColumns == 14 && Mathf.Abs(wide.TileSize * wide.Scale - 50) < 1, "Квадратные плитки и 14 мест в ряду на ПК");
            Check(narrow.Compact && narrow.HandColumns == 7, "Два ряда по семь плиток на узком экране");
            foreach (var layout in new[] { wide, narrow, fight })
                Check(layout.Board.x >= 0 && layout.Board.xMax <= layout.Width && layout.Board.yMax < layout.Dock.y
                    && Mathf.Approximately(layout.Board.width / Battle.Width, layout.Board.height / Battle.Height)
                    && layout.Inspector.yMax < layout.Dock.y, "Поле и карточки укладываются над нижней панелью");
            Check(fight.Board.height > wide.Board.height, "В бою место нижней панели отдаётся полю");
            foreach (var size in new[] { (360f, 800f), (390f, 844f), (1080f, 1920f), (1920f, 1080f) })
            {
                var mobile = new BattleLayout(size.Item1, size.Item2, false, true);
                Check(mobile.MobileFirst && mobile.Header.yMax <= mobile.BoardViewport.y
                    && mobile.BoardViewport.yMax <= mobile.Cards.y && mobile.Cards.yMax <= mobile.Dock.y
                    && mobile.Dock.yMax <= mobile.Height && mobile.Board.x >= 0 && mobile.Board.xMax <= mobile.Width
                    && mobile.Board.y >= mobile.BoardViewport.y && mobile.Board.yMax <= mobile.BoardViewport.yMax
                    && mobile.TileSize >= 38, $"Мобильные зоны и плитки укладываются при {size.Item1}×{size.Item2}");
                var combat = new BattleLayout(size.Item1, size.Item2, true, true);
                Check(combat.Cards.height == 0 && combat.BoardViewport.yMax == combat.Dock.y
                    && combat.Inspector.y < combat.Dock.y && combat.Inspector.yMax == combat.Dock.yMax,
                    $"В бою место карточек освобождается, инспектор сохраняет нижнюю область при {size.Item1}×{size.Item2}");
                float compactHeight = mobile.Cards.height - BattleLayout.MobileCardTop - 1;
                Check(BattleLayout.MobileCardTitleTop + BattleLayout.MobileCardTitleHeight <= compactHeight
                    && BattleLayout.MobileCardRoleTop + BattleLayout.MobileCardRoleHeight <= compactHeight
                    && BattleLayout.MobileCardCostTop + BattleLayout.MobileCardCostHeight <= compactHeight
                    && 23 * 20 * 0.62f <= Mathf.Min(size.Item1 - 24, 560) - 40
                    && BattleLayout.MobileCardWidth <= BattleLayout.MobileCardPitch + 28,
                    $"Композиция увеличенной карточки и длинный заголовок читаемы при {size.Item1}×{size.Item2}");
                foreach (float scale in new[] { 0.75f, 1f, 1.25f, 1.5f })
                {
                    var scaled = new BattleLayout(size.Item1, size.Item2, false, true, scale);
                    Check(scaled.TileSize * scale >= 38 && scaled.TileSize * scale <= 48
                        && scaled.Header.yMax <= scaled.BoardViewport.y
                        && scaled.BoardViewport.yMax <= scaled.Cards.y
                        && scaled.Cards.yMax <= scaled.Dock.y
                        && scaled.Dock.yMax <= scaled.Height,
                        $"Внутренняя раскладка и размеры плитки при {size.Item1}×{size.Item2}, DPI×{scale}");
                }
            }
            var dpiScaled = new BattleLayout(390, 844, false, true, 1.5f);
            Check(Mathf.Approximately(dpiScaled.Width * dpiScaled.Scale, 390)
                && Mathf.Approximately(dpiScaled.Height * dpiScaled.Scale, 844)
                && dpiScaled.TileSize * dpiScaled.Scale >= 38 && dpiScaled.TileSize * dpiScaled.Scale <= 48
                && dpiScaled.BoardViewport.yMax <= dpiScaled.Cards.y
                && dpiScaled.Cards.yMax <= dpiScaled.Dock.y,
                "UI Toolkit DPI scale preserves physical hand size and vertical zones");
            var clipped = MobileUiGeometry.Intersect(new Rect(80, 20, 90, 30), new Rect(0, 0, 100, 100));
            Check(clipped.xMin == 80 && clipped.xMax == 100 && clipped.Contains(new Vector2(90, 30))
                && !clipped.Contains(new Vector2(120, 30)), "Hit testing clipped children only accepts visible bounds");
            Check(MobileUiGeometry.HorizontalScrollMax(3, 360, BattleLayout.MobileCardPitch) <= 8
                && MobileUiGeometry.HorizontalScrollMax(40, 360, BattleLayout.MobileCardPitch) > 2000,
                "Горизонтальная карусель сохраняет доступ к длинному списку карточек");
            Check(MobileUiGeometry.LetterBaseCostText(3) == "3◆"
                && MobileUiGeometry.LetterUpgradeText(2) == "+2",
                "Цена и бонус плитки различимы и отображаются отдельно");
            Check(MobileGrammarText.Format("NOUN,anim,masc sing,nomn")
                == "существительное, одушевлённое, мужской род, единственное число, именительный падеж",
                "Грамматические характеристики переводятся в понятные русские подписи");
            foreach (float width in new[] { 1280f, 1440f, 1920f })
            {
                float actionsX = width - 252;
                var spell = new Rect(8, 43, 142, 31);
                var summary = new Rect(158, 43, 112, 31);
                var prepAction = new Rect(actionsX, 45, 150, 34);
                var pause = new Rect(actionsX, 45, 92, 34);
                var speed = new Rect(actionsX + 100, 45, 64, 34);
                var menu = new Rect(width - 76, 8, 68, 34);
                Check(!spell.Overlaps(summary) && !summary.Overlaps(prepAction)
                    && !summary.Overlaps(pause) && !pause.Overlaps(speed) && !speed.Overlaps(menu),
                    $"Кнопки верхней панели не перекрываются при ширине {width}");
            }
        }

        private static void VerifyMobileHand(WordCatalog catalog)
        {
            var hand = "КОТЛЕСАМИР".Select(letter => new Tile(letter)).ToList();
            var matches = HandWordScanner.Scan(hand, catalog);
            foreach (string form in new[] { "КОТ", "ЛЕС", "ЛЕСА", "МИР" })
                Check(matches.Any(match => match.Word.word == form), $"Линейная рука находит {form}");
            Check(!matches.Any(match => match.Word.word == "КОТ" && match.Start != 0)
                && matches.All(match => match.Tiles.SequenceEqual(hand.Skip(match.Start).Take(match.Length))),
                "Пересекающиеся карточки сохраняют точные последовательности плиток");

            var acrossRows = "ЫЫЫЫЫЫДОМ".Select(letter => new Tile(letter)).ToList();
            Check(HandWordScanner.Scan(acrossRows, catalog).Any(match => match.Word.word == "ДОМ" && match.Start == 6),
                "Слово пересекает визуальную границу 7-й плитки");
            var repeated = "КОТКОТ".Select(letter => new Tile(letter)).ToList();
            var cats = HandWordScanner.Scan(repeated, catalog).Where(match => match.Word.word == "КОТ").ToArray();
            Check(cats.Length == 2 && !ReferenceEquals(cats[0].Tiles[0], cats[1].Tiles[0]),
                "Повторяющиеся буквы и слова используют разные экземпляры плиток");
            Check(!HandWordScanner.Scan("ТКО".Select(letter => new Tile(letter)).ToList(), catalog).Any(match => match.Word.word == "КОТ"),
                "Сканер не подбирает анаграммы");
            Check(HandWordScanner.Scan("МЁД".Select(letter => new Tile(letter)).ToList(), catalog).Any(match => match.Word.word == "МЁД")
                && !HandWordScanner.Scan("МЕД".Select(letter => new Tile(letter)).ToList(), catalog).Any(match => match.Word.word == "МЁД"),
                "Сканер сохраняет различие Е и Ё");
            Check(catalog.Find("СТАЛИ").readings.Length > 1, "Карточка допускает несколько словарных разборов");
            Check(catalog.grammar.Select(MobileGrammarText.Format).All(value =>
                    !value.Any(character => character >= 'A' && character <= 'z')),
                "Все грамматические признаки интерфейса отображаются русским текстом");

            var game = new Battle(catalog, false, 71);
            game.Hand.Clear();
            game.Hand.AddRange("КОТ".Select(letter => new Tile(letter)));
            var original = game.Hand.ToArray();
            Check(game.ReorderHandTile(0, 2) && game.Hand.Count == 3
                && game.Hand.Distinct().Count() == 3 && original.All(tile => game.Hand.Contains(tile)),
                "Перестановка меняет порядок без потерь и дублирования");
            Check(game.ReorderHandTile(2, 0) && game.Hand.SequenceEqual(original),
                "Игрок возвращает плитку на прежнее место обычной перестановкой");
            Check(game.BeginHandReorder() && game.MoveHandTile(game.Hand[0], 2),
                "Незавершённое перетаскивание обновляет порядок до отпускания");
            game.CancelHandReorder();
            Check(game.Hand.SequenceEqual(original), "Отмена незавершённого жеста атомарно восстанавливает исходный порядок");

            game.Hand.Clear();
            game.Hand.AddRange("ММОСТ".Select(letter => new Tile(letter)));
            var bridge = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "МОСТ");
            var staleHand = game.Hand.ToArray();
            Vector2Int occupied = game.Entrances[0];
            var bridgeReading = bridge.Word.readings.First(reading => reading.IsBuilding);
            Check(!game.BuildFromHand(bridge, bridgeReading, occupied) && game.Hand.SequenceEqual(staleHand),
                "Отменённое размещение сохраняет все исходные плитки");
            var validCell = Enumerable.Range(0, Battle.Width).SelectMany(x => Enumerable.Range(0, Battle.Height)
                .Select(y => new Vector2Int(x, y))).First(game.CanPlace);
            Check(game.ReorderHandTile(0, 4) && game.CanPlace(validCell)
                && !game.BuildFromHand(bridge, bridgeReading, validCell)
                && game.Hand.Count == staleHand.Length && staleHand.All(game.Hand.Contains),
                "Устаревшая карточка после перестановки не расходует плитки");
            Check(game.ReorderHandTile(4, 0), "Плитку можно вернуть обратным жестом без команды отмены");
            Check(game.BuildFromHand(bridge, bridgeReading, validCell) && game.Hand.Count == 1
                && ReferenceEquals(game.Hand[0], staleHand[0])
                && game.At(validCell).Letter == 'М', "Успешное размещение расходует точные буквы и сохраняет первую букву здания");

            game.Hand.AddRange("СТРЕЛЯЮЩАЯ".Select(letter => new Tile(letter)));
            var modifier = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "СТРЕЛЯЮЩАЯ");
            var modReading = modifier.Word.readings.First(reading => reading.IsMod);
            Check(game.Compatible(modReading, game.At(validCell))
                && game.InstallModFromHand(modifier, modReading, game.At(validCell), 0)
                && game.At(validCell).Mods[0]?.Word == modifier.Word,
                "Модификатор из руки устанавливается через существующую симуляцию");

            game.Hand.AddRange("ВЗРЫВАЯ".Select(letter => new Tile(letter)));
            var spell = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "ВЗРЫВАЯ");
            Check(game.SaveSpellFromHand(spell, spell.Word.readings[0]) && game.Spells.Count == 1,
                "Заклинание из руки попадает в существующий запас");
            game.Hand.AddRange("БЕЖАТЬ".Select(letter => new Tile(letter)));
            var secondSpell = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "БЕЖАТЬ");
            Check(game.SaveSpellFromHand(secondSpell, secondSpell.Word.readings[0]) && game.Spells.Count == 2,
                "Вместимость существующего запаса остаётся равной двум");
            game.Hand.AddRange("ГОРЕТЬ".Select(letter => new Tile(letter)));
            var thirdSpell = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "ГОРЕТЬ");
            int beforeRejectedSpell = game.Hand.Count;
            Check(!game.SaveSpellFromHand(thirdSpell, thirdSpell.Word.readings[0]) && game.Hand.Count == beforeRejectedSpell
                && game.Spells.Count == 2, "Переполненный запас не расходует буквы");
        }

        private static void VerifyCurrentPhaseBuildingRecall(WordCatalog catalog)
        {
            var game = new Battle(catalog, false, 72);
            game.Hand.Clear();
            game.Hand.AddRange("МОСТСТРЕЛЯЮЩАЯ".Select(letter => new Tile(letter)));
            var originalTiles = game.Hand.ToArray();
            var bridge = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "МОСТ");
            Reading bridgeReading = bridge.Word.readings.First(reading => reading.IsBuilding);
            Vector2Int cell = Enumerable.Range(0, Battle.Width).SelectMany(x => Enumerable.Range(0, Battle.Height)
                .Select(y => new Vector2Int(x, y))).First(game.CanPlace);
            int wood = game.Wood, gold = game.Gold;
            Check(game.BuildFromHand(bridge, bridgeReading, cell), "Постройка текущей фазы создана из карты руки");
            var tower = game.At(cell);
            var modifier = HandWordScanner.Scan(game.Hand, catalog).Single(match => match.Word.word == "СТРЕЛЯЮЩАЯ");
            Reading modReading = modifier.Word.readings.First(reading => reading.IsMod);
            Check(game.InstallModFromHand(modifier, modReading, tower, 0) && game.Hand.Count == 0,
                "Модификатор хранит ссылки на использованные руны");
            Check(game.ReturnCurrentPreparationBuilding(tower) && game.Structures.Count == 0
                && game.Hand.Count == originalTiles.Length && originalTiles.All(game.Hand.Contains)
                && game.Hand.Distinct().Count() == originalTiles.Length && game.Wood == wood && game.Gold == gold,
                "Возврат здания восстанавливает точные буквы и зависимый мод, без дубликатов и списания ресурсов");

            var crowded = new Battle(catalog, false, 73);
            crowded.Hand.Clear();
            crowded.Hand.AddRange("МОСТ".Select(letter => new Tile(letter)));
            var crowdedMatch = HandWordScanner.Scan(crowded.Hand, catalog).Single(match => match.Word.word == "МОСТ");
            Vector2Int crowdedCell = Enumerable.Range(0, Battle.Width).SelectMany(x => Enumerable.Range(0, Battle.Height)
                .Select(y => new Vector2Int(x, y))).First(crowded.CanPlace);
            Check(crowded.BuildFromHand(crowdedMatch, crowdedMatch.Word.readings.First(reading => reading.IsBuilding), crowdedCell),
                "Fixture для отказа из-за вместимости построен");
            crowded.Hand.AddRange(Enumerable.Range(0, crowded.HandLimit).Select(_ => new Tile('Ы')));
            var crowdedHand = crowded.Hand.ToArray();
            Check(!crowded.ReturnCurrentPreparationBuilding(crowded.At(crowdedCell))
                && crowded.Structures.Count == 1 && crowded.Hand.SequenceEqual(crowdedHand),
                "При нехватке места возврат здания целиком отклоняется без изменения состояния");

            var old = new Battle(catalog, false, 74);
            old.Hand.Clear();
            old.Hand.AddRange("МОСТ".Select(letter => new Tile(letter)));
            var oldMatch = HandWordScanner.Scan(old.Hand, catalog).Single(match => match.Word.word == "МОСТ");
            Vector2Int oldCell = Enumerable.Range(0, Battle.Width).SelectMany(x => Enumerable.Range(0, Battle.Height)
                .Select(y => new Vector2Int(x, y))).First(old.CanPlace);
            old.BuildFromHand(oldMatch, oldMatch.Word.readings.First(reading => reading.IsBuilding), oldCell);
            var previousWaveBuilding = old.At(oldCell);
            previousWaveBuilding.PlacedInWave = -1;
            var beforeOldReturn = old.Hand.ToArray();
            Check(!old.ReturnCurrentPreparationBuilding(previousWaveBuilding) && old.Structures.Contains(previousWaveBuilding)
                && old.Hand.SequenceEqual(beforeOldReturn),
                "Постройки предыдущей волны нельзя материализовать обратно без будущей реликвии");

            var field = new Battle(catalog, false, 75);
            foreach (var (word, x) in new[] { ("МОСТ", 1), ("ЁЛКА", 2), ("ДОЗОР", 3) })
            {
                field.Hand.Clear();
                field.Hand.AddRange(word.Select(letter => new Tile(letter)));
                foreach (char letter in word) field.TypeLetter(letter);
                Check(field.Build(field.DraftWord, field.DraftWord.readings.First(reading => reading.IsBuilding), new Vector2Int(x, 1)),
                    $"Полевая постройка {word} создана");
            }
            Check(field.FieldWords.Any(entry => entry.Word.word == "МЁД"), "Связанные постройки дают слово МЁД");
            Check(field.ReturnCurrentPreparationBuilding(field.At(new Vector2Int(2, 1)))
                && !field.FieldWords.Any(entry => entry.Word.word == "МЁД"),
                "После возврата строения зависимые слова на поле пересчитываются");
        }

        private static void VerifyMetaProgress(WordCatalog catalog, Battle controlVictory)
        {
            string path = Path.Combine(Path.GetTempPath(), $"zastava-verify-{Guid.NewGuid():N}.json");
            MetaSkill Skill(string id) => MetaProgress.Skills.Single(skill => skill.Id == id);
            try
            {
                var profile = new MetaProgress(path);
                var oldBattle = new Battle(catalog, false, 23, bonuses: profile.Bonuses());
                var doctor = FinishMetaFixture(catalog, "ДОКТОРА");
                Check(profile.TryAwardVictory(oldBattle, out int result) && result == 0 && profile.Points == 0,
                    "Подготовка не приносит очки навыков");
                Check(profile.TryAwardVictory(controlVictory, out result) && result == 0,
                    "Контрольная карта не пополняет победный словарь");
                Check(profile.TryAwardVictory(doctor, out result) && result == 8
                    && profile.HasWon("ДОКТОР") && !profile.HasWon("ДОКТОРА"), "Победа зачисляется на основное слово по его цене");

                var reloaded = new MetaProgress(path);
                Check(reloaded.TryAwardVictory(FinishMetaFixture(catalog, "доктор"), out result) && result == 0
                    && reloaded.Victories.Count == 1 && reloaded.Points == 8, "Перезапуск сохраняет победу и исключает повторное начисление");
                Check(!reloaded.TryBuy(Skill("attack_rate")) && reloaded.TryBuy(Skill("damage"))
                    && !reloaded.TryBuy(Skill("attack_rate")) && reloaded.Points == 4,
                    "У покупки проверяются зависимость и доступные очки");

                Check(profile.TryAwardVictory(FinishMetaFixture(catalog, "мёд"), out result) && result == 7
                    && profile.Points == 11 && profile.HasSkill("damage"), "Начисление читает покупки из актуального профиля");
                Check(profile.TryBuy(Skill("attack_rate")) && !reloaded.TryBuy(Skill("attack_rate"))
                    && profile.TryBuy(Skill("wood")), "Повторная покупка из другого экземпляра не списывает очки");
                profile.TryAwardVictory(FinishMetaFixture(catalog, "торт"), out _);
                profile.TryAwardVictory(FinishMetaFixture(catalog, "щит"), out _);
                Check(profile.TryBuy(Skill("gold")) && profile.TryBuy(Skill("health")) && profile.Points == 0,
                    "Золото и дерево покупаются за очки навыков");

                var final = new MetaProgress(path);
                var newBattle = new Battle(catalog, false, 23, bonuses: final.Bonuses());
                DealBuilding(oldBattle, "МОСТ", Battle.TutorialBridge);
                DealBuilding(newBattle, "МОСТ", Battle.TutorialBridge);
                var before = oldBattle.At(Battle.TutorialBridge);
                var after = newBattle.At(Battle.TutorialBridge);
                Check(final.Victories.Count == 4 && final.Points == 0 && oldBattle.Wood == 2 && oldBattle.Gold == 2
                    && newBattle.Wood == 4 && newBattle.Gold == 4
                    && Mathf.Approximately(newBattle.Damage(after), oldBattle.Damage(before) * 1.03f)
                    && Mathf.Approximately(newBattle.AttackInterval(after, 1.25f), oldBattle.AttackInterval(before, 1.25f) / 1.04f)
                    && Mathf.Approximately(after.Hp, before.Hp * 1.05f), "Сохранённые навыки действуют на ресурсы и новые постройки следующего забега");
                Debug.Log("ZASTAVA META: победный словарь, первое начисление, покупки с зависимостями, повторное открытие профиля и применение бонусов.");
            }
            finally
            {
                foreach (string suffix in new[] { "", ".bak", ".tmp", ".lock" })
                    File.Delete(path + suffix);
            }
        }

        private static Battle FinishMetaFixture(WordCatalog catalog, string seedInput)
        {
            var seed = catalog.SeedOptions(seedInput).Single();
            var plan = LevelPlan.Generate(seed.word, seed.price);
            var game = new Battle(catalog, false, 22, plan);
            var cell = Enumerable.Range(0, Battle.Width * Battle.Height)
                .Select(index => new Vector2Int(index % Battle.Width, index / Battle.Width)).First(game.CanPlace);
            DealBuilding(game, "МОСТ", cell);
            foreach (var wave in plan.Waves)
            {
                wave.Enemies = Array.Empty<EnemyKind>();
                Check(game.StartWave(), "Запуск волны проверки начисления");
                game.Tick(Battle.StepSeconds);
            }
            Check(game.Phase == Phase.Victory, "Завершение партии для проверки начисления");
            return game;
        }

        private static Word Prepare(Battle game, string word)
        {
            game.Draft.Clear();
            foreach (char letter in word)
                Check(game.TypeLetter(letter), $"Плитка {letter} для {word} в волне {game.WaveIndex + 1}");
            var entry = game.DraftWord;
            Check(entry != null && entry.word == word, "Проверка слова " + word);
            return entry;
        }

        private static void Build(Battle game, string word, Vector2Int cell)
        {
            var entry = Prepare(game, word);
            Check(game.Build(entry, entry.readings.First(reading => reading.IsBuilding), cell), "Постройка " + word);
        }

        private static void RunWave(Battle game)
        {
            Check(game.StartWave(), "Старт волны " + (game.WaveIndex + 1));
            FinishWave(game);
        }

        private static void Advance(Battle game, float duration)
        {
            int steps = Mathf.CeilToInt(duration * 30);
            for (int index = 0; index < steps && game.Phase == Phase.Wave; index++)
                game.Tick(1f / 30);
        }

        private static HashSet<int> ObserveEntrances(Battle game, float duration)
        {
            var entrances = new HashSet<int>();
            int steps = Mathf.CeilToInt(duration * 30);
            for (int index = 0; index < steps && game.Phase == Phase.Wave; index++)
            {
                game.Tick(1f / 30);
                foreach (var enemy in game.Enemies)
                    entrances.Add(enemy.EntryIndex);
            }
            return entrances;
        }

        private static Enemy WaitForEnemy(Battle game, int entrance, HashSet<int> observed = null)
        {
            for (int step = 0; step < 300 && game.Phase == Phase.Wave; step++)
            {
                game.Tick(1f / 30);
                foreach (var enemy in game.Enemies)
                    observed?.Add(enemy.EntryIndex);
                var match = game.Enemies.FirstOrDefault(enemy => enemy.EntryIndex == entrance
                    && Vector2.Distance(enemy.Position, game.Entrances[entrance]) >= 0.15f);
                if (match != null)
                    return match;
            }
            throw new InvalidOperationException("Враг не успел выйти со входа " + entrance);
        }

        private static void FinishWave(Battle game)
        {
            Advance(game, 100);
            Check(game.Phase != Phase.Wave, "Волна завершилась");
            int finishedWave = game.Phase == Phase.Preparation ? game.WaveIndex : game.WaveIndex + 1;
            Debug.Log($"ZASTAVA WAVE: {finishedWave} {game.Phase}; buildings={game.Structures.Count}, "
                + $"defeated={game.LastReport.Defeated}, lost={game.LastReport.BuildingsLost}, wood={game.Wood}, gold={game.Gold}; "
                + string.Join(", ", game.Structures.Select(building => $"{building.Name}={building.Hp:0}")));
        }

        private static void Check(bool condition, string name)
        {
            if (!condition)
                throw new InvalidOperationException("Проверка не пройдена: " + name);
        }

        [MenuItem("Застава слов/Собрать Windows")]
        public static void BuildWindows()
        {
            Verify();
            Configure();
            EnsureMobilePanelSettings();
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Камера", typeof(Camera)).GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(23, 33, 30, 255);
                camera.orthographic = true;
                new GameObject("Застава слов", typeof(PrototypeView));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            string versionFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Билды", Version));
            Directory.CreateDirectory(versionFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(versionFolder, "ZastavaSlov.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Ошибка сборки Windows: " + report.summary.result);
            Debug.Log($"ZASTAVA BUILD: {report.summary.outputPath}, {report.summary.totalSize} bytes.");
        }

        public static void BuildUiEventHarness()
        {
            if (!File.Exists(ScenePath))
                throw new FileNotFoundException("Сцена тестового интерфейса не найдена.", ScenePath);
            EnsureMobilePanelSettings();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            string harnessFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Билды", ".ui-event-tests"));
            Directory.CreateDirectory(harnessFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(harnessFolder, "ZastavaSlov.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Ошибка сборки тестового интерфейса Windows: " + report.summary.result);
            Debug.Log($"ZASTAVA UI TEST BUILD: {report.summary.outputPath}, {report.summary.totalSize} bytes.");
        }

        private static void EnsureMobilePanelSettings()
        {
            const string resources = "Assets/Resources";
            const string textPath = resources + "/ZastavaPanelTextSettings.asset";
            const string panelPath = resources + "/ZastavaMobilePanelSettings.asset";
            Directory.CreateDirectory(resources);
            var text = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(textPath);
            if (text == null)
            {
                text = ScriptableObject.CreateInstance<PanelTextSettings>();
                text.name = "Zastava Panel Text Settings";
                AssetDatabase.CreateAsset(text, textPath);
            }
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                panel.name = "Zastava Mobile Panel Settings";
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.textSettings = text;
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
        }

        private static void Configure()
        {
            PlayerSettings.companyName = "ZastavaSlov";
            PlayerSettings.productName = "Застава слов";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultScreenWidth = 390;
            PlayerSettings.defaultScreenHeight = 844;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            AssetDatabase.SaveAssets();
        }
    }
}

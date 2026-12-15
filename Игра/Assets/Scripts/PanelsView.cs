using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private void DrawDetails()
        {
            if (mapPanel == MapPanel.None || (mapPanel == MapPanel.Word && activeWord == null)
                || (mapPanel == MapPanel.Structure && selected == null))
                return;
            var matrix = GUI.matrix;
            var rect = layout.Inspector;
            float scale = rect.width / 425;
            GUI.matrix = matrix * LayoutMatrix(rect.x - 987 * scale, rect.y - 113 * scale, scale);
            Draw(R(987, 113, 425, 552), Panel);
            Border(R(987, 113, 425, 552), PanelLight, 2);
            switch (mapPanel)
            {
                case MapPanel.Letters: DrawLetterShop(); break;
                case MapPanel.Word: DrawWordReview(); break;
                case MapPanel.Structure: DrawStructureCard(selected); break;
                case MapPanel.Briefing: DrawBriefing(); break;
                case MapPanel.FieldWords:
                    SidebarTitle("БОНУСЫ ПОСТРОЕК", "Слова на поле", Amber);
                    if (battle.FieldWords.Count == 0)
                        Paragraph(1010, 221, 370, "Поставь постройки в ряд так, чтобы их первые буквы образовали слово.", Paper);
                    else
                        DrawFieldWords(220, 647);
                    break;
            }
            if (Button(R(1367, 126, 28, 27), "×", PanelLight, Paper, true, 18))
                mapPanel = MapPanel.None;
            GUI.matrix = matrix;
        }

        private void TogglePanel(MapPanel target)
        {
            mapPanel = mapPanel == target ? MapPanel.None : target;
            detailScroll = Vector2.zero;
            fieldScroll = Vector2.zero;
        }

        private void SidebarTitle(string tag, string title, Color highlight)
        {
            Text(R(1010, 130, 378, 20), tag, 14, highlight, true);
            Text(R(1010, 150, 378, 44), title, title.Length > 17 ? 23 : 32, Paper, true);
            Draw(R(1010, 201, 378, 1), PanelLight);
        }

        private float Paragraph(float x, float y, float width, string text, Color color, int size = 17, bool bold = false)
        {
            float height = ParagraphHeight(text, width, size, bold);
            Text(R(x, y, width, height), text, size, color, bold, TextAnchor.UpperLeft, true);
            return y + height + 5;
        }

        private float ParagraphHeight(string text, float width, int size, bool bold = false) =>
            Mathf.Max(size + 6, Style(size, bold, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(text), width));

        private float DefinitionText(Reading reading, float x, float y, float width)
        {
            var definition = catalog.definitions[reading.definition];
            y = Paragraph(x, y, width, definition.lemma + " · " + (definition.adapted ? "сокращённое толкование" : "толкование"), Muted, 13, true);
            y = Paragraph(x, y, width, definition.text, Paper, 17);
            if (Button(R(x, y, 192, 24), definition.source + "  ↗", PanelLight, Blue, true, 12))
                Application.OpenURL(definition.url);
            return y + 34;
        }

        private static string CurrentOrder(Intent action)
        {
            switch (action)
            {
                case Intent.Place: return "Выбери свободную клетку на карте.";
                case Intent.ModTarget: return "Выбери постройку для мода.";
                case Intent.ModSlot: return "Выбери слот и подтверди установку.";
                case Intent.Move: return "Выбери новую клетку на карте.";
                case Intent.Cast: return "Выбери цель на карте.";
                default: return "";
            }
        }

        private static string WordAction(Reading reading) => reading.IsBuilding ? "Разместить" : reading.IsMod ? "Выбрать цель" : "Взять заклинание";

        private void DrawWordReview()
        {
            var reading = ActiveReading;
            var word = activeWord;
            SidebarTitle("СЛОВО ИЗ РУКИ  ·  " + word.price + " ОЧК.", word.word, Amber);
            float top = 215;
            if (word.readings.Length > 1)
            {
                Text(R(1011, top, 210, 28), "Выбери значение", 16, Muted);
                if (Button(R(1245, top, 48, 30), "‹", PanelLight, Paper))
                    ChangeReading(-1);
                Text(R(1294, top, 44, 30), $"{readingIndex + 1}/{word.readings.Length}", 15, Paper, true, TextAnchor.MiddleCenter);
                if (Button(R(1340, top, 48, 30), "›", PanelLight, Paper))
                    ChangeReading(1);
                top += 39;
            }
            Text(R(1010, top, 378, 28), reading.label, 19, reading.IsBuilding ? Green : Blue, true);
            top += 34;
            float viewHeight = (intent == Intent.ModSlot ? 502 : 556) - top;
            var lines = catalog.Effects(reading.effects).Select(effect => effect.label).ToList();
            if (battle.LetterDamage(word.word) > 0)
                lines.Add("Улучшенные буквы · +" + battle.LetterDamage(word.word) + " урона");
            DrawReadingContent(reading, lines, top, viewHeight);
            if (intent == Intent.ModSlot)
            {
                var target = selected;
                float scale = battle.AgreementScale(reading, target);
                string agreement = reading.agreement == 0 ? "" : scale > 1
                    ? $" · согласование +{reading.agreement}%" : " · базовая сила";
                Text(R(1010, 511, 378, 27), target.Name + agreement, 16, Green, true);
                int required = battle.RequiredSlot(reading, target);
                for (int index = 0; index < target.Mods.Length; index++)
                {
                    string label = target.Mods[index] == null ? "Установить" : "Заменить " + target.Mods[index].Word.word;
                    if (Button(R(1010 + index * 190, 545, 182, 38), label, Amber, Ink, required == -1 || required == index, 14))
                    {
                        ApplyMod(index);
                        break;
                    }
                }
            }
            if (intent != Intent.None)
            {
                Text(R(1010, 584, 378, 24), CurrentOrder(intent), 16, Amber, true);
                if (Button(R(1010, 612, 378, 34), "Отмена", PanelLight, Paper, true, 15))
                    CancelIntent();
                return;
            }
            if (Button(R(1010, 600, 378, 47), WordAction(reading), Amber, Ink))
                ActOnWord();
        }

        private void DrawReadingContent(Reading reading, List<string> lines, float top, float height)
        {
            var definition = catalog.definitions[reading.definition];
            float contentHeight = 75 + Style(17, false, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(definition.text), 355)
                + lines.Sum(line => 8 + Mathf.Max(22, Style(16, false, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(line), 345)));
            detailScroll = GUI.BeginScrollView(R(1010, top, 378, height), detailScroll, R(0, 0, 359, Mathf.Max(height - 2, contentHeight)));
            float y = DefinitionText(reading, 0, 0, 355);
            foreach (string line in lines)
                y = Paragraph(4, y, 345, "• " + line, Muted, 16);
            GUI.EndScrollView();
        }

        private void DrawStructureCard(Structure building)
        {
            SidebarTitle(building.Origin.Reading.label.ToUpperInvariant() + "  ·  " + building.Origin.Word.price + " ОЧК.", building.Name, building.IsTower ? Amber : Green);
            float top = 215;
            Draw(R(1010, top, 378, 41), PanelLight);
            string details = $"ХП  {Number(building.Hp)} / {Number(battle.MaxHp(building))}";
            if (building.IsTower)
                details += $"     УРОН  {Number(battle.Damage(building))}";
            if (battle.Armor(building) > 0)
                details += $"     БРОНЯ  {Number(battle.Armor(building))}";
            Text(R(1020, top, 352, 41), details, 15, Paper, true);
            top += 52;
            var lines = catalog.Effects(building.Origin.Reading.effects).Select(effect => effect.label).ToList();
            lines.AddRange(building.FieldWords.Select(DescribeFieldWord));
            for (int index = 0; index < building.Mods.Length; index++)
            {
                var mod = building.Mods[index];
                string summary = mod == null ? "свободно" : mod.Word.word + " · " + string.Join(", ", catalog.Effects(mod.Reading.effects).Select(effect => effect.label))
                    + (mod.Scale > 1 ? $" · согласование +{mod.Reading.agreement}%" : "");
                if (mod != null && battle.IsHarvestMod(mod.Reading) && building.Harvests.Count == 0)
                    summary += " · сработает при появлении добычи";
                lines.Add($"Слот {index + 1} · {summary}");
            }
            foreach (bool gold in building.Harvests.Select(cycle => cycle.Effect.id == "gather_gold").Distinct())
            {
                var source = battle.SourceFor(building.Cell, gold);
                lines.Add((gold ? "Золотая жила" : "Лес") + (source == null ? " · нет источника в радиусе" : $" · доступно {source.Amount}"));
            }
            if (!building.IsTower && battle.OnHitSlow(building) > 0
                && !building.FieldActions.Any(action => action.Effect.id == "extra_cannon" || action.Effect.id == "extra_strike")
                && !building.Mods.Any(mod => mod != null &&
                    catalog.Effects(mod.Reading.effects).Any(effect => effect.id == "extra_cannon" || effect.id == "extra_strike")))
                lines.Add("Для замедления при попадании нужна атака.");
            DrawReadingContent(building.Origin.Reading, lines, top, 316);
            if (intent == Intent.Move)
            {
                Text(R(1010, 586, 378, 22), CurrentOrder(intent), 16, Amber, true);
                if (Button(R(1010, 612, 378, 34), "Отмена", PanelLight, Paper, true, 15))
                    CancelIntent();
                return;
            }
            int cost = battle.MoveCost(building);
            if (Button(R(1010, 609, 378, 37), cost == 0 ? "Переместить · бесплатно" : $"Переместить · {cost} ◆",
                    PanelLight, Paper, battle.Phase == Phase.Preparation && battle.Gold >= cost, 15))
            {
                mapPanel = MapPanel.None;
                intent = Intent.Move;
            }
        }

        private string TutorialTip()
        {
            switch (battle.WaveIndex)
            {
                case 0:
                    return "Поставь МОСТ и ЁЛКУ на клетки М и Ё. Собери ВРАЧ и поставь на клетку В. Он будет лечить соседние постройки.";
                case 1:
                    return "Поставь ДОЗОР на клетку Д. Ряд М–Ё–Д даст всем трём постройкам замедление при попадании. ЩИТ поставь на отдельной клетке Щ.";
                case 2:
                    return "Открывается вход Б. Установи СТРЕЛЯЮЩАЯ на ЁЛКУ, чтобы её пушка замедляла врагов, пока на поле есть МЁД.";
                case 3:
                    return "Поставь ЛУК на клетку Л, чтобы прикрыть восток. Собери ВЗРЫВАЯ, возьми заряд и выбери цель во время боя.";
                default:
                    return "Открывается вход В. Собери БЕЖАТЬ, чтобы отбросить группу врагов назад по пройденному пути.";
            }
        }

        private void DrawBriefing()
        {
            string mode = battle.Tutorial ? "УЧЕБНАЯ РАЗДАЧА" : battle.Level.IsProcedural
                ? $"СЛОЖНОСТЬ {battle.Level.Difficulty.Rank}/{LevelDifficulty.Tiers.Length} · {battle.Level.Difficulty.Name.ToUpperInvariant()}"
                : "СЛУЧАЙНАЯ РАЗДАЧА";
            SidebarTitle(mode, battle.Phase == Phase.Wave ? "Оборона заставы" : "Перед волной", Green);
            float y = 214;
            if (battle.Phase == Phase.Preparation)
            {
                y = Paragraph(1010, y, 372, battle.Tutorial ? TutorialTip() :
                    "Собирай слова из плиток и строй оборону. Враги идут кратчайшим путём к постройкам. Пунктир показывает их начальные маршруты.", Paper, 18);
                y += 12;
            }
            var counts = battle.CurrentWave.Enemies
                .GroupBy(kind => kind).Select(group => group.Key == EnemyKind.Runner ? $"Бегуны  {group.Count()}" :
                    group.Key == EnemyKind.Raider ? $"Налётчики  {group.Count()}" : $"Стражи  {group.Count()}");
            y = Paragraph(1010, y, 378, string.Join("    ·    ", counts), Amber, 15, true);
            if (battle.Phase == Phase.Wave)
                y = Paragraph(1010, y + 5, 378, $"На поле {battle.Enemies.Count}   ·   Осталось выйти {battle.WaveSize - battle.Spawned}", Muted, 16);
            if (battle.WaveIndex >= 2)
                y = Paragraph(1010, y + 3, 378, "Налётчики атакуют чаще и сильнее.", Muted, 16);
            if (battle.LastReport != null)
            {
                var report = battle.LastReport;
                bool accelerated = report.BonusWood > 0 || report.BonusGold > 0;
                float height = accelerated ? 111 : 89;
                Draw(R(1010, y + 10, 378, height), PanelLight);
                string outcome = report.TimedOut ? "ПРОШЛАЯ ВОЛНА · ВЫДЕРЖАЛИ ДО КОНЦА" : "ПРОШЛАЯ ВОЛНА · ВРАГИ РАЗБИТЫ";
                Text(R(1020, y + 15, 350, 21), outcome, 13, Muted, true);
                Text(R(1020, y + 39, 353, 23), $"Врагов побеждено {report.Defeated}   ·   Строений потеряно {report.BuildingsLost}", 14, Paper);
                Text(R(1020, y + 63, 354, 24), $"Дерево +{report.Wood}  ·  Золото +{report.Gold}", 14, Green);
                if (accelerated)
                    Text(R(1020, y + 87, 354, 22), $"Из них ускоренно  +{report.BonusWood} ▲  ·  +{report.BonusGold} ◆", 14, Muted);
            }
            if (intent == Intent.Cast)
            {
                Text(R(1010, 555, 378, 26), armedSpell.Word.word + " · выбери цель", 17, Amber, true);
                if (Button(R(1010, 605, 378, 41), "Отмена", PanelLight, Paper))
                    CancelIntent();
            }
            else if (battle.Phase == Phase.Preparation && battle.Structures.Count == 0)
                Text(R(1010, 595, 378, 47), "Поставь первую постройку", 17, Muted, true);
            else if (battle.Phase == Phase.Wave)
                Text(R(1010, 595, 378, 47), paused ? "Бой на паузе" : "Башни атакуют автоматически", 17, Muted, true);
        }

        private string DescribeFieldWord(FieldWord field) =>
            field.Word.word + " — " + string.Join(" · ", field.Effects.Select(effect => effect.label));

        private void DrawFieldWords(float top, float bottom)
        {
            const float textWidth = 350;
            const int size = 16;
            var words = battle.FieldWords.Select(DescribeFieldWord).Distinct().ToArray();
            float contentHeight = words.Sum(word => ParagraphHeight(word, textWidth, size) + 5);
            Text(R(1010, top, 378, 24), "СЛОВА НА ПОЛЕ  ·  50% КАЖДОЙ БУКВЕ", 14, Muted, true);
            top += 26;
            if (top >= bottom)
                return;
            fieldScroll = GUI.BeginScrollView(R(1010, top, 378, bottom - top), fieldScroll, R(0, 0, 357, contentHeight));
            float y = 0;
            foreach (string word in words)
                y = Paragraph(0, y, textWidth, word, Paper, size);
            GUI.EndScrollView();
        }

        private void LaunchWave()
        {
            mobileActionMatch = null;
            mobileModTarget = null;
            mobileHoveredCell = null;
            if (battle.StartWave())
            {
                selected = null;
                paused = false;
                mapPanel = MapPanel.None;
                ClearWord();
            }
        }

        private bool DrawTile(Rect rect, char letter, bool chosen)
        {
            Draw(rect, chosen ? PanelLight : Paper);
            if (chosen)
                Border(rect, Amber, 2);
            Text(R(rect.x + 2, rect.y, rect.width - 9, rect.height - 2), letter.ToString(), 24, chosen ? Muted : Ink, true, TextAnchor.MiddleCenter);
            Text(R(rect.x + rect.width - 16, rect.y + rect.height - 17, 12, 14), catalog.Price(letter).ToString(), 11, chosen ? Amber : Ink, true, TextAnchor.MiddleCenter);
            if (battle.LetterBonus(letter) > 0)
                Text(R(rect.x + 4, rect.y + 2, 20, 15), "+" + battle.LetterBonus(letter), 10, chosen ? Green : Ink, true);
            return HitArea(rect);
        }

        private void DrawLetterShop()
        {
            SidebarTitle("МАСТЕРСКАЯ  ·  ЗОЛОТО", "Улучшение букв", Amber);
            Paragraph(1010, 217, 378, "Каждая выбранная буква добавляет +1 к урону новых слов за каждое вхождение.", Muted, 17);
            for (int index = 0; index < catalog.letters.Length; index++)
            {
                char letter = catalog.letters[index].letter[0];
                float x = 1010 + (index % 8) * 47;
                float y = 281 + (index / 8) * 43;
                if (Button(R(x, y, 41, 37), letter.ToString(), upgradeLetter == letter ? Amber : PanelLight,
                        upgradeLetter == letter ? Ink : Paper, true, 19))
                    upgradeLetter = letter;
            }
            Text(R(1010, 503, 378, 27), $"{upgradeLetter}  ·  СЕЙЧАС +{battle.LetterBonus(upgradeLetter)} К УРОНУ", 16, Paper, true);
            if (Button(R(1010, 544, 378, 50), $"Улучшить {upgradeLetter}  ·  {battle.UpgradeCost(upgradeLetter)} золота",
                    Amber, Ink, battle.Gold >= battle.UpgradeCost(upgradeLetter), 17) && battle.UpgradeLetter(upgradeLetter))
                SetNotice("Буква «" + upgradeLetter + "» усилена для новых слов.");
            if (Button(R(1010, 609, 378, 37), "Закрыть", PanelLight, Paper))
                mapPanel = MapPanel.None;
        }

        private static void Overlay(Rect frame)
        {
            Draw(R(0, 0, ViewWidth, ViewHeight), new Color32(15, 23, 19, 215));
            Draw(frame, Panel);
            Border(frame, PanelLight, 2);
            Draw(R(frame.x, frame.y, frame.width, 4), Amber);
        }

        private void DrawMenu()
        {
            Overlay(R(359, 176, 722, 550));
            Text(R(408, 204, 620, 29), "СИГНАЛЬНАЯ СТАНЦИЯ", 15, Amber, true);
            Text(R(404, 231, 624, 73), "Застава слов", 53, Paper, true);
            Paragraph(408, 323, 599, "Введи существительное, чтобы создать карту. Защити постройки и переживи все волны.", Muted, 22);
            if (Button(R(408, 414, 624, 56), "Создать уровень", Amber, Ink, true, 21))
                seedMenu = true;
            if (Button(R(408, 495, 302, 54), "Учебная партия", PanelLight, Paper, true, 18))
                StartBattle(true);
            if (Button(R(726, 495, 306, 54), "Контрольная карта", PanelLight, Paper, true, 18))
                StartBattle(false);
            Text(R(408, 563, 302, 30), "Фиксированные плитки и подсказки", 14, Muted);
            Text(R(726, 563, 306, 30), "Пять волн и случайные плитки", 14, Muted);
            if (Button(R(408, 600, 624, 42), $"Древо навыков и победный словарь  ·  Очки {progress.Points}", PanelLight, Paper, true, 17))
                OpenMetaMenu();
            if (Button(R(845, 648, 187, 36), legacyUi ? "Новый интерфейс" : "Старый интерфейс", PanelLight, Blue, true, 13))
            {
                legacyUi = !legacyUi;
                PlayerPrefs.SetInt("ZastavaSlov.LegacyUi", legacyUi ? 1 : 0);
                PlayerPrefs.Save();
            }
            Text(R(408, 648, 418, 36), "Толкования — Викисловарь и Википедия · CC BY-SA 4.0", 12, Muted);
            if (Button(R(845, 684, 187, 30), "CC BY-SA 4.0  ↗", PanelLight, Blue, true, 12))
                Application.OpenURL(catalog.definitionLicense);
        }

        private void DrawSeedMenu()
        {
            Overlay(R(282, 116, 876, 662));
            Text(R(320, 144, 800, 61), "Слово уровня", 43, Paper, true);
            Text(R(320, 210, 800, 30), "Введи существительное или выбери сложность для случайного слова.", 19, Muted);
            Draw(R(320, 248, 800, 55), Ink);
            Border(R(320, 248, 800, 55), PanelLight, 2);
            var style = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 24 };
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused })
            {
                state.background = null;
                state.textColor = Paper;
            }
            GUI.SetNextControlName("seed-word");
            seedInput = GUI.TextField(R(334, 257, 771, 39), seedInput, 48, style);
            ReviewSeedInput();
            Text(R(320, 315, 800, 22), "СЛУЧАЙНОЕ СЛОВО ПО СЛОЖНОСТИ", 14, Muted, true);
            foreach (var tier in LevelDifficulty.Tiers)
            {
                int index = tier.Rank - 1;
                var button = R(320 + index % 4 * 202, 346 + index / 4 * 60, 194, 51);
                bool selected = seedPreview?.Difficulty == tier;
                Draw(button, selected ? Amber : PanelLight);
                Text(R(button.x, button.y + 3, button.width, 25), $"{tier.Rank}. {tier.Name}", 17,
                    selected ? Ink : Paper, true, TextAnchor.MiddleCenter);
                Text(R(button.x, button.y + 27, button.width, 19), $"{tier.PriceRange} очк.", 13,
                    selected ? Ink : Muted, false, TextAnchor.MiddleCenter);
                if (HitArea(button))
                {
                    var word = catalog.RandomSeed(tier, seedPicker, seedPreview?.SeedWord);
                    if (word != null)
                    {
                        seedInput = word.word;
                        GUI.FocusControl(null);
                        ReviewSeedInput();
                    }
                }
            }
            if (seedOptions.Length > 1 && Button(R(950, 482, 170, 31), $"Разбор {seedChoice + 1}/{seedOptions.Length}  ›",
                    PanelLight, Blue, true, 15))
            {
                seedChoice = (seedChoice + 1) % seedOptions.Length;
                RefreshSeedPreview();
            }

            if (seedPreview == null)
            {
                string hint = string.IsNullOrWhiteSpace(seedInput) ? "Подойдёт единственное или множественное число."
                    : "В словаре нет существительного для этого написания.";
                Text(R(320, 479, 800, 54), hint, 18, Muted);
            }
            else
            {
                var level = seedPreview;
                Text(R(320, 475, 605, 39), level.SeedWord, 23, Paper, true);
                Text(R(320, 521, 800, 32), $"{level.Price} очк.  ·  Сложность {level.Difficulty.Rank}/{LevelDifficulty.Tiers.Length}"
                    + $" — {level.Difficulty.Name.ToLowerInvariant()}"
                    + $"  ·  Волн {level.Waves.Length}  ·  Входов {level.Entrances.Length}", 17, Green);
            }
            if (Button(R(320, 636, 580, 55), "Начать забег", Amber, Ink, seedPreview != null, 20))
                StartBattle(false, seedPreview);
            if (Button(R(914, 636, 206, 55), "Назад", PanelLight, Paper, true, 17))
                seedMenu = false;
            if (seedPreview != null)
            {
                string reward = progress.HasWon(seedPreview.SeedWord) ? "Слово уже в победном словаре"
                    : $"Первая победа принесёт +{seedPreview.Price} очк. навыков";
                Text(R(320, 566, 800, 26), reward, 17, Amber, true);
            }
            Text(R(320, 703, 800, 32), "Карта и волны повторяются по слову. Буквы перемешиваются каждый забег.", 15, Muted);
        }

        private void ReviewSeedInput()
        {
            if (seedReviewed == seedInput)
                return;
            seedReviewed = seedInput;
            seedOptions = catalog.SeedOptions(seedInput);
            seedChoice = 0;
            RefreshSeedPreview();
        }

        private void RefreshSeedPreview()
        {
            var word = seedOptions.Length == 0 ? null : seedOptions[seedChoice];
            seedPreview = word == null ? null : LevelPlan.Generate(word.word, word.price);
        }

        private void DrawRestart()
        {
            Overlay(R(451, 303, 538, 250));
            Text(R(479, 332, 480, 47), "Вернуться в меню?", 30, Paper, true);
            Text(R(479, 386, 480, 42), "Текущая партия завершится.", 18, Muted);
            if (Button(R(479, 426, 223, 32), MobileUiAudio.Enabled ? "Звук · вкл" : "Звук · выкл", PanelLight, Paper, true, 14))
                MobileUiAudio.Toggle();
            if (Button(R(716, 426, 244, 32), MobileUiMotion.Reduced ? "Анимация · меньше" : "Анимация · обычная", PanelLight, Paper, true, 14))
                MobileUiMotion.Toggle();
            if (Button(R(479, 466, 223, 52), "Продолжить игру", PanelLight, Paper, true, 16))
                restartPrompt = false;
            if (Button(R(716, 466, 244, 52), "В меню", Amber, Ink, true, 18))
            {
                restartPrompt = false;
                menu = true;
                battle = null;
            }
        }

        private void DrawResult()
        {
            bool victory = battle.Phase == Phase.Victory;
            bool wordVictory = victory && battle.Level.IsProcedural;
            Overlay(R(404, 246, 632, 443));
            Text(R(436, 273, 556, 36), "ИТОГ ПАРТИИ", 15, victory ? Green : Red, true);
            Text(R(433, 311, 552, 68), victory ? "Застава устояла" : "Застава пала", 43, Paper, true);
            Text(R(436, 388, 540, 56), victory ? $"Волн отражено: {battle.TotalWaves}." :
                $"Последнее строение потеряно на волне {battle.WaveIndex + 1}.", 22, Muted);
            Text(R(436, 447, 540, 40), $"Дерево {battle.Wood}   ·   Золото {battle.Gold}   ·   Строения {battle.Structures.Count}", 19, Paper);
            if (victory && (battle.LastReport.BonusWood > 0 || battle.LastReport.BonusGold > 0))
                Text(R(436, 490, 540, 28), $"Ускоренная добыча последней волны  +{battle.LastReport.BonusWood} ▲  ·  +{battle.LastReport.BonusGold} ◆", 16, Green);
            if (wordVictory)
            {
                string summary = !victoryChecked ? "Сохраняем результат…" : !victorySaved ? "Победа ждёт сохранения"
                    : victoryReward > 0 ? $"{battle.Level.SeedWord} в словаре  ·  +{victoryReward} очк. навыков"
                    : $"{battle.Level.SeedWord} уже в словаре  ·  +0 очк. навыков";
                Text(R(436, 520, 548, 30), summary, 18, victorySaved ? Amber : Red, true);
                if (victoryChecked && !victorySaved && Button(R(436, 552, 548, 36), "Повторить сохранение", PanelLight, Paper, true, 16))
                    SaveVictory();
            }
            if (Button(R(436, 605, 199, 49), "Сыграть снова", Amber, Ink, true, 17))
                StartBattle(battle.Tutorial, battle.Level);
            if (Button(R(645, 605, 167, 49), "Древо навыков", PanelLight, Paper, true, 16))
                OpenMetaMenu();
            if (Button(R(822, 605, 162, 49), "В меню", PanelLight, Paper, true, 17))
            {
                menu = true;
                battle = null;
            }
        }
    }
}

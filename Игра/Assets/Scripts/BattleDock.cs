using System.Linq;
using UnityEngine;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private void DrawDock()
        {
            var dock = layout.Dock;
            Draw(dock, Panel);
            Draw(R(0, dock.y, dock.width, 1), PanelLight);
            float left = layout.Compact ? 212 : 238;
            float right = dock.width - (layout.Compact ? 314 : 386);
            Draw(R(left, dock.y + 9, 1, dock.height - 18), PanelLight);
            Draw(R(right, dock.y + 9, 1, dock.height - 18), PanelLight);
            DrawResourceControls(R(12, dock.y + 6, left - 24, dock.height - 12));
            var center = R(left + 12, dock.y + 6, right - left - 24, dock.height - 12);
            var context = R(right + 12, dock.y + 6, dock.width - right - 24, dock.height - 12);
            if (battle.Phase == Phase.Wave)
            {
                DrawSpellDock(center);
                DrawCombatContext(context);
            }
            else
            {
                DrawTileRack(center);
                DrawPreparationContext(context);
            }
        }

        private void DrawResourceControls(Rect area)
        {
            float half = (area.width - 6) / 2;
            Text(R(area.x, area.y, half, 24), $"▲ Дерево {battle.Wood}", 15, Green, true);
            Text(R(area.x + half + 6, area.y, half, 24), $"◆ Золото {battle.Gold}", 15, Amber, true);
            if (battle.Phase == Phase.Wave)
            {
                Text(R(area.x, area.y + 26, area.width, 22), $"Добыто  +{battle.Report.Wood} ▲  ·  +{battle.Report.Gold} ◆", 14, Muted);
                return;
            }
            if (Button(R(area.x, area.y + 32, half, 31), $"Добыча · {battle.HarvestCost} ▲", PanelLight, Paper,
                battle.Wood >= battle.HarvestCost, 14) && battle.UpgradeHarvest())
                SetNotice("Добыча усилена для всех харвестеров.");
            if (Button(R(area.x + half + 6, area.y + 32, half, 31), $"Рука +2 · {battle.HandCost} ▲", PanelLight, Paper,
                battle.Wood >= battle.HandCost, 14) && battle.UpgradeHand())
            {
                int lastRow = (battle.Hand.Count - 1) / layout.HandColumns;
                handScroll.y = Mathf.Max(0, lastRow - 1) * (layout.TileSize + 4);
                SetNotice("В руку добавлены две плитки.");
            }
            if (Button(R(area.x, area.y + 69, half, 31), $"Реролл · {battle.RerollCost} ▲", PanelLight, Paper,
                battle.Wood >= battle.RerollCost && battle.FreeTiles > 0, 14) && battle.Reroll())
                SetNotice("Свободные плитки заменены. Черновик сохранён.");
            bool shop = mapPanel == MapPanel.Letters;
            if (Button(R(area.x + half + 6, area.y + 69, half, 31), "Улучшить букву", shop ? Amber : PanelLight,
                shop ? Ink : Paper, true, layout.Compact ? 12 : 13))
            {
                CancelIntent();
                TogglePanel(MapPanel.Letters);
            }
        }

        private void DrawTileRack(Rect area)
        {
            int columns = layout.HandColumns;
            int size = layout.TileSize;
            int pitch = size + 4;
            int rows = Mathf.Max(2, (battle.HandLimit + columns - 1) / columns);
            int width = columns * pitch - 4;
            int height = 2 * pitch - 4;
            float x = area.center.x - width / 2f;
            Text(R(x, area.y, width - 63, 18), $"ПЛИТКИ  {battle.Hand.Count}/{battle.HandLimit}", 13, Muted, true);
            if (rows > 2)
            {
                if (Button(R(x + width - 59, area.y, 27, 18), "↑", PanelLight, Paper, handScroll.y > 0, 13))
                    handScroll.y = Mathf.Max(0, handScroll.y - pitch);
                if (Button(R(x + width - 27, area.y, 27, 18), "↓", PanelLight, Paper, handScroll.y < (rows - 2) * pitch, 13))
                    handScroll.y = Mathf.Min((rows - 2) * pitch, handScroll.y + pitch);
            }
            var viewport = R(x, area.y + 21, width + 18, height + 1);
            handScroll = GUI.BeginScrollView(viewport, handScroll, R(0, 0, width + 1, rows * pitch - 4));
            for (int index = 0; index < battle.HandLimit; index++)
            {
                var cell = R(index % columns * pitch, index / columns * pitch, size, size);
                if (index >= battle.Hand.Count)
                {
                    Border(cell, PanelLight);
                    continue;
                }
                var tile = battle.Hand[index];
                if (DrawTile(cell, tile.Letter, battle.Draft.Contains(tile)) && battle.ToggleTile(tile))
                    RefreshDraftReview();
            }
            GUI.EndScrollView();
        }

        private void DrawPreparationContext(Rect area)
        {
            if (selected != null && activeWord == null)
            {
                DrawSelectedSummary(area);
                float y = area.yMax - 38;
                if (intent == Intent.Move)
                {
                    Text(R(area.x, area.y + 54, area.width, 20), CurrentOrder(intent), 14, Amber);
                    if (Button(R(area.x, y, area.width, 33), "Отмена", PanelLight, Paper, true, 14))
                        CancelIntent();
                }
                else
                {
                    float primary = area.width - 110;
                    int cost = battle.MoveCost(selected);
                    if (Button(R(area.x, y, primary, 33), cost == 0 ? "Переместить · бесплатно" : $"Переместить · {cost} ◆",
                        PanelLight, Paper, battle.Gold >= cost, 14))
                    {
                        mapPanel = MapPanel.None;
                        intent = Intent.Move;
                    }
                    if (Button(R(area.xMax - 102, y, 102, 33), "Подробнее", PanelLight, Paper, true, 14))
                        TogglePanel(MapPanel.Structure);
                }
                return;
            }

            string draft = battle.DraftText;
            var match = battle.DraftWord;
            Text(R(area.x, area.y, area.width - 80, 29), draft.Length == 0 ? "Черновик" : draft,
                draft.Length > 15 ? 16 : 23, match != null ? Paper : Muted, true);
            if (draft.Length > 0 && Button(R(area.xMax - 76, area.y + 2, 76, 24), "Очистить", PanelLight, Paper, true, 13))
            {
                battle.Draft.Clear();
                ClearWord();
                return;
            }
            if (match == null)
            {
                string hint = draft.Length == 0 ? (battle.Tutorial ? TutorialTip() : "Выбери плитки или набери слово.")
                    : draft.Length < WordCatalog.MinimumWordLength ? "Минимум три буквы" : "Формы нет в игровом словаре";
                Paragraph(area.x, area.y + 34, area.width, hint, Muted, 14);
                return;
            }

            var reading = match.readings[readingIndex];
            Text(R(area.x, area.y + 29, area.width - 95, 22), $"{reading.label} · {match.price} очк.", 14, Green, true);
            if (match.readings.Length > 1 && intent == Intent.None)
            {
                if (Button(R(area.xMax - 93, area.y + 29, 24, 21), "‹", PanelLight, Paper, true, 15))
                    ChangeReading(-1);
                Text(R(area.xMax - 66, area.y + 29, 39, 21), $"{readingIndex + 1}/{match.readings.Length}", 13, Muted, false, TextAnchor.MiddleCenter);
                if (Button(R(area.xMax - 24, area.y + 29, 24, 21), "›", PanelLight, Paper, true, 15))
                    ChangeReading(1);
            }
            reading = match.readings[readingIndex];
            float actionsY = area.yMax - 32;
            if (intent == Intent.None)
            {
                var effects = catalog.Effects(reading.effects).Take(2).ToArray();
                for (int index = 0; index < effects.Length; index++)
                    Text(R(area.x, area.y + 49 + index * 14, area.width, 14), effects[index].label, 12, Muted);
            }
            else
            {
                string order = intent == Intent.ModSlot && battle.AgreementScale(reading, selected) > 1
                    ? $"{selected.Name} · согласование +{reading.agreement}%" : CurrentOrder(intent);
                Text(R(area.x, area.y + 50, area.width, 23), order, 13, Amber);
            }
            if (intent == Intent.ModSlot)
            {
                DrawModSlots(area, actionsY, reading);
                return;
            }
            if (intent != Intent.None)
            {
                if (Button(R(area.x, actionsY, area.width, 30), "Отмена", PanelLight, Paper, true, 14))
                    CancelIntent();
                return;
            }
            if (Button(R(area.x, actionsY, area.width - 110, 30), WordAction(reading), Amber, Ink, true, 15))
            {
                if (activeWord == null)
                    RefreshDraftReview();
                ActOnWord();
            }
            if (Button(R(area.xMax - 102, actionsY, 102, 30), "Подробнее", PanelLight, Paper, true, 14))
            {
                if (activeWord == null)
                    RefreshDraftReview();
                TogglePanel(MapPanel.Word);
            }
        }

        private void ChangeReading(int direction)
        {
            if (activeWord == null)
                RefreshDraftReview();
            int count = activeWord.readings.Length;
            readingIndex = (readingIndex + count + direction) % count;
            detailScroll = Vector2.zero;
            CancelIntent();
        }

        private void DrawModSlots(Rect area, float y, Reading reading)
        {
            float width = (area.width - 74) / 2;
            int required = battle.RequiredSlot(reading, selected);
            for (int index = 0; index < selected.Mods.Length; index++)
            {
                bool empty = selected.Mods[index] == null;
                string label = empty ? $"В слот {index + 1}" : $"Заменить слот {index + 1}";
                if (Button(R(area.x + index * (width + 4), y, width, 30), label, Amber, Ink, required == -1 || required == index, 12))
                {
                    ApplyMod(index);
                    return;
                }
            }
            if (Button(R(area.xMax - 66, y, 66, 30), "Отмена", PanelLight, Paper, true, 13))
                CancelIntent();
        }

        private void ApplyMod(int slot)
        {
            if (!battle.InstallMod(activeWord, ActiveReading, selected, slot))
                return;
            SetNotice(activeWord.word + " · мод установлен");
            ClearWord();
        }

        private void DrawSelectedSummary(Rect area)
        {
            Text(R(area.x, area.y, area.width, 25), selected.Name, selected.Name.Length > 17 ? 16 : 21, Paper, true);
            string stats = $"ХП {Number(selected.Hp)}/{Number(battle.MaxHp(selected))}";
            if (selected.IsTower)
                stats += $" · Урон {Number(battle.Damage(selected))} · Радиус {Number(battle.AttackRange(selected))} кл.";
            Text(R(area.x, area.y + 27, area.width, 21), stats, 14, Muted);
            if (selected.FieldWords.Count > 0 && area.height > 70 && intent == Intent.None)
                Text(R(area.x, area.y + 49, area.width, 23), string.Join(" · ", selected.FieldWords.Select(field => field.Word.word)), 14, Blue, true);
        }

        private void DrawSpellDock(Rect area)
        {
            if (battle.Spells.Count == 0)
            {
                Text(area, "Нет зарядов заклинаний", 15, Muted, false, TextAnchor.MiddleCenter);
                return;
            }
            float width = Mathf.Min(270, (area.width - 8) / 2);
            float x = area.center.x - (battle.Spells.Count * width + (battle.Spells.Count - 1) * 8) / 2;
            for (int index = 0; index < battle.Spells.Count; index++)
            {
                var spell = battle.Spells[index];
                if (Button(R(x + index * (width + 8), area.y + 9, width, 44), spell.Word.word, spell == armedSpell ? Amber : PanelLight,
                    spell == armedSpell ? Ink : Paper, true, 16))
                {
                    selected = null;
                    mapPanel = MapPanel.None;
                    if (armedSpell == spell)
                        CancelIntent();
                    else
                    {
                        armedSpell = spell;
                        intent = Intent.Cast;
                    }
                }
            }
        }

        private void DrawCombatContext(Rect area)
        {
            if (intent == Intent.Cast)
            {
                Text(R(area.x, area.y + 9, area.width - 81, 44), armedSpell.Word.word + " · выбери цель", 14, Amber, true);
                if (Button(R(area.xMax - 76, area.y + 13, 76, 34), "Отмена", PanelLight, Paper, true, 14))
                    CancelIntent();
            }
            else if (selected != null)
            {
                DrawSelectedSummary(R(area.x, area.y, area.width - 89, area.height));
                if (Button(R(area.xMax - 84, area.y + 13, 84, 34), "Подробнее", PanelLight, Paper, true, 13))
                    TogglePanel(MapPanel.Structure);
            }
            else
                Text(area, $"Врагов на поле {battle.Enemies.Count}  ·  Осталось выйти {battle.WaveSize - battle.Spawned}", 14, Muted);
        }
    }
}

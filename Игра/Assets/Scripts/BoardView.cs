using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private readonly Color grassA = new Color32(41, 58, 49, 255);
        private readonly Color grassB = new Color32(45, 63, 53, 255);
        private static readonly string[] EntranceLabels = { "А", "Б", "В" };

        private void DrawHeader()
        {
            Draw(R(0, 0, layout.Width, 45), Panel);
            string map = battle.Level.IsProcedural ? $"{battle.Level.SeedWord} · {battle.Level.Price} очк."
                : battle.Tutorial ? "Учебная партия" : "Контрольная карта";
            Text(R(14, 2, 220, 22), "Застава слов", 19, Amber, true);
            Text(R(14, 24, 215, 16), map, 12, Muted);
            float left = layout.Compact ? 230 : 277;
            Text(R(left, 5, 151, 35), $"Волна {battle.WaveIndex + 1} из {battle.TotalWaves}", 18, Paper, true);
            bool fighting = battle.Phase == Phase.Wave;
            int seconds = (int)Math.Ceiling(fighting ? battle.WaveTimeRemaining : battle.WaveDuration);
            Text(R(left + 152, 5, 83, 35), $"{seconds / 60:00}:{seconds % 60:00}", 22,
                fighting && seconds <= 10 ? Red : Paper, true);
            if (!layout.Compact)
                Text(R(left + 241, 5, 220, 35), $"Входы {battle.ActiveEntranceCount}  ·  Постройки {battle.Structures.Count}", 14, Muted);

            float right = layout.Width - 12;
            if (Button(R(right - 73, 6, 73, 33), "В меню", PanelLight, Paper, true, 14))
                restartPrompt = true;
            right -= 81;
            if (!fighting)
            {
                if (Button(R(right - 152, 6, 152, 33), "Начать волну", Amber, Ink, battle.Structures.Count > 0, 16))
                    LaunchWave();
                right -= 160;
            }
            else
            {
                if (Button(R(right - 48, 6, 48, 33), speed + "×", PanelLight, Paper, true, 15))
                    speed = speed == 1 ? 2 : 1;
                if (Button(R(right - 153, 6, 98, 33), paused ? "Продолжить" : "Пауза", PanelLight, Paper, true, 14))
                    paused = !paused;
                right -= 161;
            }
            if (Button(R(right - 79, 6, 79, 33), "Сводка", PanelLight, Paper, true, 14))
                TogglePanel(MapPanel.Briefing);
            if (Button(R(right - 181, 6, 94, 33), $"Слова {battle.FieldWords.Count}", PanelLight, Paper, true, 14))
                TogglePanel(MapPanel.FieldWords);
        }

        private void DrawBattlefield()
        {
            var matrix = GUI.matrix;
            var board = layout.Board;
            bool blockInput = layout.MobileFirst && mobileHud != null && mobileHud.BlocksMapInput
                || layout.MobileFirst && mobileHud != null && mobileHud.SuppressWorldInput
                || mapPanel != MapPanel.None && layout.Inspector.Contains(Event.current.mousePosition);
            float boardScale = board.width / (Battle.Width * CellSize);
            GUI.matrix = matrix * LayoutMatrix(board.x, board.y, boardScale);
            DrawBoard(blockInput);
            GUI.matrix = matrix;
            if (!layout.MobileFirst && !string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil)
            {
                float x = layout.Width / 2 - 257;
                float y = layout.Dock.y - 36;
                Draw(R(x, y, 514, 30), new Color32(24, 35, 29, 245));
                Text(R(x + 6, y, 502, 30), notice, 15, Paper, true, TextAnchor.MiddleCenter);
            }
        }

        private void DrawBoard(bool blockInput)
        {
            for (int y = 0; y < Battle.Height; y++)
                for (int x = 0; x < Battle.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var square = CellRect(cell);
                    Draw(R(square.x, square.y, CellSize - 1, CellSize - 1), ((x + y) & 1) == 0 ? grassA : grassB);
                    if ((x * 19 + y * 31) % 7 == 0)
                    {
                        Draw(R(square.x + 12, square.y + 13, 2, 8), new Color(0.42f, 0.53f, 0.39f, 0.20f));
                        Draw(R(square.x + 16, square.y + 16, 2, 5), new Color(0.42f, 0.53f, 0.39f, 0.20f));
                    }
                    for (int yMark = 0; yMark < 2; yMark++)
                        Draw(R(square.x + 25 + yMark * 13, square.y + 41 + ((x + y + yMark) % 3) * 4, 2, 2),
                            new Color(0.74f, 0.76f, 0.57f, 0.18f));
                }
            DrawSelectedRange();
            DrawEntrances();
            DrawPlacementHighlights();
            HandWordMatch previewMatch = mobileActionMatch ?? mobileDragMatch;
            if (layout.MobileFirst && mobileHoveredCell.HasValue && previewMatch != null
                && previewMatch.Word.readings.Length == 1 && previewMatch.Word.readings[0].IsBuilding
                && battle.CanPlace(mobileHoveredCell.Value))
            {
                var cell = mobileHoveredCell.Value;
                var square = CellRect(cell);
                Draw(R(square.x + 5, square.y + 5, CellSize - 10, CellSize - 10), new Color(0.65f, 0.83f, 0.50f, 0.35f));
                Border(R(square.x + 3, square.y + 3, CellSize - 6, CellSize - 6), Green, 3);
                Text(R(square.x + 6, square.y + 4, CellSize - 12, CellSize - 8), previewMatch.Word.word[0].ToString(), 30, Paper, true, TextAnchor.MiddleCenter);
            }
            if (layout.MobileFirst && mobileBuildingDrag != null && mobileHoveredCell.HasValue
                && battle.CanPlace(mobileHoveredCell.Value))
            {
                var square = CellRect(mobileHoveredCell.Value);
                Draw(R(square.x + 5, square.y + 5, CellSize - 10, CellSize - 10), new Color(0.65f, 0.83f, 0.50f, 0.24f));
                Border(R(square.x + 3, square.y + 3, CellSize - 6, CellSize - 6), Amber, 2);
                Text(R(square.x + 6, square.y + 4, CellSize - 12, CellSize - 8), mobileBuildingDrag.Letter.ToString(), 28, Paper, true, TextAnchor.MiddleCenter);
            }
            foreach (var rock in battle.Level.Rocks)
                DrawRock(rock);
            foreach (var deposit in battle.Deposits)
                DrawDeposit(deposit);
            foreach (var field in battle.FieldWords)
                DrawField(field);
            foreach (var building in battle.Structures)
                DrawBuilding(building);
            foreach (var enemy in battle.Enemies)
                if (enemy.Hp > 0)
                    DrawEnemy(enemy);
            foreach (var shot in battle.Projectiles)
                DrawProjectile(shot);
            foreach (var fx in battle.Fx)
                DrawFx(fx);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !blockInput;
            for (int y = 0; y < Battle.Height; y++)
                for (int x = 0; x < Battle.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (GUI.Button(CellRect(cell), GUIContent.none, GUIStyle.none))
                        ClickCell(cell);
                }
            GUI.enabled = enabled;
        }

        private void DrawEntrances()
        {
            for (int index = 0; index < battle.Entrances.Count; index++)
            {
                var cell = battle.Entrances[index];
                Vector2 center = ScreenPoint(cell);
                bool active = index < battle.ActiveEntranceCount;
                Color tone = active ? EntranceColor(index) : Muted;
                if (active && battle.Phase == Phase.Preparation)
                {
                    Vector2 from = center;
                    foreach (var waypoint in battle.PreviewRoute(cell).Skip(1))
                    {
                        Vector2 to = ScreenPoint(waypoint);
                        var trace = tone;
                        trace.a = 0.62f;
                        for (int marker = 1; marker <= 3; marker++)
                            Circle(Vector2.Lerp(from, to, marker / 4f), 2.4f, trace);
                        from = to;
                    }
                }
                Color fill = new Color32(49, 53, 45, 255);
                if (active)
                    fill = Color.Lerp(Ink, tone, 0.24f);
                Circle(center, 20, fill);
                Circle(center, 20, tone, true);
                Text(R(center.x - 16, center.y - 17, 32, 34), EntranceLabels[index], 17, tone, true, TextAnchor.MiddleCenter);
            }
        }

        private static Color EntranceColor(int index) => index == 0 ? Red : index == 1 ? Amber : Blue;

        private void DrawSelectedRange()
        {
            if (selected == null)
                return;
            GUI.BeginGroup(R(BoardOrigin.x, BoardOrigin.y, Battle.Width * CellSize, Battle.Height * CellSize));
            Vector2 point = ScreenPoint(selected.Cell) - BoardOrigin;
            if (selected.IsTower)
                DrawRangeCircle(point, battle.AttackRange(selected), Amber);
            foreach (var mod in selected.Mods)
                if (mod != null)
                    foreach (var effect in catalog.Effects(mod.Reading.effects))
                        if (effect.id == "extra_cannon" || effect.id == "extra_strike")
                            DrawRangeCircle(point, battle.AttackRange(selected, effect), Blue);
            foreach (var action in selected.FieldActions)
                if (action.Effect.id == "extra_cannon" || action.Effect.id == "extra_strike")
                    DrawRangeCircle(point, battle.AttackRange(selected, action.Effect), Blue);
            GUI.EndGroup();
        }

        private void DrawRangeCircle(Vector2 point, float cells, Color color)
        {
            float radius = cells * CellSize;
            var fill = color;
            fill.a = 0.075f;
            Circle(point, radius * 48 / 47, fill);
            color.a = 0.62f;
            Circle(point, radius * 48 / 44, color, true);
        }

        private void DrawRock(Vector2Int cell)
        {
            Vector2 point = ScreenPoint(cell);
            Draw(R(point.x - 19, point.y - 13, 36, 27), new Color32(68, 79, 73, 255));
            Draw(R(point.x - 10, point.y - 18, 19, 8), new Color32(88, 98, 89, 255));
            Line(point + new Vector2(-14, -4), point + new Vector2(12, -9), 2, Muted);
            Line(point + new Vector2(-6, 8), point + new Vector2(14, 4), 2, Ink);
        }

        private void DrawPlacementHighlights()
        {
            if (intent == Intent.Place || intent == Intent.Move)
            {
                var reading = intent == Intent.Place ? ActiveReading : selected.Origin.Reading;
                bool gathersWood = catalog.Effects(reading.effects).Any(effect => effect.id == "gather_wood");
                bool gathersGold = catalog.Effects(reading.effects).Any(effect => effect.id == "gather_gold");
                for (int y = 0; y < Battle.Height; y++)
                    for (int x = 0; x < Battle.Width; x++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (!battle.CanPlace(cell))
                            continue;
                        var square = CellRect(cell);
                        var tint = new Color(0.49f, 0.63f, 0.40f, 0.23f);
                        if ((gathersWood && battle.SourceFor(cell, false) != null)
                            || (gathersGold && battle.SourceFor(cell, true) != null))
                            tint = new Color(0.56f, 0.74f, 0.45f, 0.65f);
                        Border(R(square.x + 4, square.y + 4, 54, 54), tint, 2);
                    }
            }
            if (intent == Intent.Cast && armedSpell != null)
            {
                Vector2 mouse = Event.current.mousePosition;
                var cell = new Vector2Int(Mathf.FloorToInt((mouse.x - BoardOrigin.x) / CellSize), Mathf.FloorToInt((mouse.y - BoardOrigin.y) / CellSize));
                if (battle.ContainsCell(cell))
                {
                    var spell = catalog.effects[armedSpell.Reading.effects[0]];
                    Vector2 point = ScreenPoint(cell);
                    Circle(point, CellSize * Mathf.Max(0.45f, spell.radius), new Color(1f, 0.72f, 0.40f, 0.13f));
                    Border(CellRect(cell), Amber, 2);
                }
            }
            if (!battle.Tutorial || battle.Phase != Phase.Preparation)
                return;
            if (battle.WaveIndex == 0)
            {
                if (battle.At(Battle.TutorialBridge) == null)
                    TutorialMark(Battle.TutorialBridge, "М");
                if (battle.At(Battle.TutorialTree) == null)
                    TutorialMark(Battle.TutorialTree, "Ё");
                if (battle.At(Battle.TutorialMedic) == null)
                    TutorialMark(Battle.TutorialMedic, "В");
            }
            else if (battle.WaveIndex == 1)
            {
                if (battle.At(Battle.TutorialWatch) == null)
                    TutorialMark(Battle.TutorialWatch, "Д");
                if (battle.At(Battle.TutorialShield) == null)
                    TutorialMark(Battle.TutorialShield, "Щ");
            }
            else if (battle.WaveIndex == 3 && battle.At(Battle.TutorialBow) == null)
                TutorialMark(Battle.TutorialBow, "Л");
        }

        private void TutorialMark(Vector2Int cell, string letter)
        {
            var square = CellRect(cell);
            Border(R(square.x + 3, square.y + 3, 56, 56), Amber, 2);
            Text(square, letter, 29, Amber, true, TextAnchor.MiddleCenter);
        }

        private void DrawDeposit(Deposit deposit)
        {
            var center = ScreenPoint(deposit.Cell);
            var shade = deposit.Gold ? Amber : Green;
            if (deposit.Amount == 0)
                shade = Muted;
            Circle(center, 20, new Color32(32, 47, 39, 255));
            Text(R(center.x - 19, center.y - 19, 38, 31), deposit.Gold ? "◆" : "▲", 19, shade, true, TextAnchor.MiddleCenter);
            Text(R(center.x - 17, center.y + 7, 34, 16), deposit.Amount.ToString(), 12, shade, true, TextAnchor.MiddleCenter);
        }

        private void DrawField(FieldWord field)
        {
            Vector2 a = ScreenPoint(field.Members[0].Cell);
            Vector2 b = ScreenPoint(field.Members[field.Members.Length - 1].Cell);
            const float width = 8;
            Rect connection = a.x == b.x
                ? R(a.x - width / 2, a.y, width, b.y - a.y)
                : R(a.x, a.y - width / 2, b.x - a.x, width);
            Draw(connection, field.Members.Contains(selected) ? Blue : Amber);
        }

        private void DrawBuilding(Structure building)
        {
            Vector2 center = ScreenPoint(building.Cell);
            Color color = building.IsTower ? Amber : Green;
            if (building == selected || (intent == Intent.ModTarget && battle.Compatible(ActiveReading, building)))
                Border(R(center.x - 29, center.y - 29, 58, 58), building == selected ? Blue : Green, 2);
            if (building.IsTower)
            {
                Draw(R(center.x - 20, center.y - 15, 40, 35), new Color32(72, 61, 43, 255));
                Draw(R(center.x - 20, center.y - 23, 9, 10), color);
                Draw(R(center.x - 4, center.y - 23, 9, 10), color);
                Draw(R(center.x + 11, center.y - 23, 9, 10), color);
                Border(R(center.x - 20, center.y - 16, 40, 36), color, 2);
            }
            else
            {
                Circle(center, 22, new Color32(42, 71, 48, 255));
                Circle(center, 22, color, true);
            }
            Text(R(center.x - 21, center.y - 17, 42, 35), building.Letter.ToString(), 25, Paper, true, TextAnchor.MiddleCenter);
            if (building.Hp < battle.MaxHp(building) - 0.01f)
            {
                Draw(R(center.x - 17, center.y + 20, 34, 3), Ink);
                Draw(R(center.x - 17, center.y + 20, 34 * building.Hp / battle.MaxHp(building), 3), Red);
            }
            for (int index = 0; index < building.Mods.Length; index++)
                if (building.Mods[index] != null)
                    Circle(center + new Vector2(23, -18 + index * 11), 4, Blue);
        }

        private void DrawEnemy(Enemy enemy)
        {
            var center = ScreenPoint(enemy.Position);
            Color color = enemy.Kind == EnemyKind.Raider ? Red : enemy.Kind == EnemyKind.Guard ? Paper : new Color32(205, 146, 105, 255);
            if (enemy.Slow.Strength > 0)
                Circle(center, 15, Blue, true);
            if (enemy.RetreatTime > 0)
                Circle(center, 17, Amber, true);
            Circle(center, 11, Ink);
            Circle(center, enemy.Kind == EnemyKind.Guard ? 9 : 7, color);
            if (enemy.Kind == EnemyKind.Raider)
                Line(center - new Vector2(5, 5), center + new Vector2(5, 5), 2, Ink);
            Draw(R(center.x - 10, center.y + 11, 20, 3), Ink);
            Draw(R(center.x - 10, center.y + 11, 20 * enemy.Hp / enemy.MaxHp, 3), color);
        }

        private void DrawFx(BattleFx fx)
        {
            var color = fx.Kind == "wood" ? Green : fx.Kind == "slow" ? Blue : fx.Kind == "raid" ? Red : Amber;
            color.a = Mathf.Clamp01(fx.Time / 0.27f);
            Vector2 a = ScreenPoint(fx.From), b = ScreenPoint(fx.To);
            if (fx.Radius > 0)
                Circle(b, CellSize * fx.Radius, color, true);
            else if (fx.Kind == "wood" || fx.Kind == "gold")
                Circle(Vector2.Lerp(a, b, 1 - color.a), 5, color);
            else
                Circle(b, Mathf.Lerp(13, 5, color.a), color, true);
        }

        private void DrawProjectile(Projectile shot)
        {
            Vector2 center = ScreenPoint(shot.Position);
            Color glow = shot.Primary ? Amber : Blue;
            glow.a = 0.38f;
            Circle(center, 8, glow);
            Circle(center, 4.5f, shot.Primary ? Amber : Blue);
            Circle(center, 2.5f, Paper);
        }

    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private sealed partial class MobileHud
        {
            private readonly Dictionary<VisualElement, float> cardAppearances = new Dictionary<VisualElement, float>();

            private void PositionCards(BattleLayout value, float contentWidth, float contentX)
            {
                cardCountLabel.style.left = 8;
                cardCountLabel.style.top = 1;
                cardCountLabel.style.width = 82;
                cardCountLabel.style.height = 16;
                float height = Mathf.Min(BattleLayout.MobileCardHeight, Mathf.Max(0, value.Cards.height - 4));
                cardsRow.style.top = 0;
                cardsRow.style.height = value.Cards.height;
                cardsRow.style.width = Mathf.Max(contentWidth, matches.Count * BattleLayout.MobileCardPitch + 32);
                foreach (var element in cardMatches.Keys.ToArray())
                {
                    if (element == liftedCard || element == expandedCard) continue;
                    var match = cardMatches[element];
                    int index = matches.FindIndex(entry => entry.Key == match.Key);
                    if (index < 0) continue;
                    element.style.left = 8 + index * BattleLayout.MobileCardPitch;
                    element.style.top = BattleLayout.MobileCardTop;
                    element.style.width = BattleLayout.MobileCardWidth;
                    element.style.height = height;
                }
                float total = MobileUiGeometry.HorizontalScrollMax(matches.Count, contentWidth, BattleLayout.MobileCardPitch);
                cardsOffset = Mathf.Clamp(cardsOffset, 0, total);
                cardsRow.style.left = contentX - cardsOffset;
            }

            private void CreateWordCard(HandWordMatch match, bool animateAppearance)
            {
                var card = NewCard(match.Word, match.Word.readings[0], false);
                card.name = "word-card-" + match.Key;
                card.userData = match;
                cardMatches[card] = match;
                cardsRow.Add(card);
                if (animateAppearance)
                {
                    float intensity = MobileUiMotion.Intensity;
                    card.style.opacity = 1 - intensity;
                    card.style.scale = new Scale(Vector3.one * Mathf.Lerp(1, 0.88f, intensity));
                    cardAppearances[card] = Time.unscaledTime;
                }
                var role = match.Word.readings.Length > 1 ? $"{match.Word.readings.Length} знач." : CompactRole(match.Word.readings[0]);
                card.Q<Label>("card-role").text = role;
                float bonus = owner.battle.LetterDamage(match.Word.word);
                string costText = bonus > 0
                    ? $"Цена {match.Word.price} · буквы +{bonus:0.#}" : $"Цена {match.Word.price}";
                card.Q<Label>("card-cost").text = costText;
                card.Q<Label>("card-cost").style.fontSize = Mathf.Clamp(116f / Mathf.Max(1, costText.Length) / 0.58f, 7, 9);
                var title = card.Q<Label>("card-title");
                if (match.Word.word.Length > 12)
                {
                    int split = (match.Word.word.Length + 1) / 2;
                    title.text = match.Word.word.Substring(0, split) + "\n" + match.Word.word.Substring(split);
                    title.style.left = 8;
                    title.style.width = BattleLayout.MobileCardWidth - 16;
                    title.style.height = 22;
                    title.style.fontSize = Mathf.Clamp((BattleLayout.MobileCardWidth - 16) * 2f
                        / (match.Word.word.Length * 0.62f), 6, 8);
                    title.style.whiteSpace = WhiteSpace.Normal;
                    title.style.unityTextAlign = TextAnchor.MiddleCenter;
                    card.Q<Label>("card-icon").style.display = DisplayStyle.None;
                }
                else
                    title.style.fontSize = BattleLayout.MobileCardTitleFontSize(match.Word.word.Length);
            }

            private VisualElement NewCard(Word word, Reading reading, bool savedSpell)
            {
                var card = new VisualElement { pickingMode = PickingMode.Position };
                card.style.position = Position.Absolute;
                card.style.backgroundColor = (Color)new Color32(225, 219, 194, 255);
                card.style.borderTopLeftRadius = 8;
                card.style.borderTopRightRadius = 8;
                card.style.borderBottomLeftRadius = 8;
                card.style.borderBottomRightRadius = 8;
                card.style.borderTopWidth = 2;
                card.style.borderLeftWidth = 2;
                card.style.borderRightWidth = 2;
                card.style.borderBottomWidth = 3;
                card.style.borderTopColor = (Color)new Color32(252, 246, 223, 255);
                card.style.borderLeftColor = (Color)new Color32(185, 174, 143, 255);
                card.style.borderRightColor = (Color)new Color32(166, 155, 128, 255);
                card.style.borderBottomColor = (Color)new Color32(129, 116, 93, 255);
                Color accent = TypeColor(reading);
                var stripe = AddPanel(card, "card-stripe", accent);
                SetRect(stripe, new Rect(0, 0, 5, 65));
                var icon = Label(card, "card-icon", TypeIcon(reading), 15, Ink, true);
                SetRect(icon, new Rect(7, 3, 22, 21));
                var art = Label(card, "card-art", TypeIcon(reading), 40, TypeColor(reading), true);
                SetRect(art, new Rect(13, 43, BattleLayout.MobileCardWidth - 26, 43));
                var title = Label(card, "card-title", word.word, 14, Ink, true);
                title.style.unityTextAlign = TextAnchor.MiddleLeft;
                SetRect(title, new Rect(29, BattleLayout.MobileCardTitleTop,
                    BattleLayout.MobileCardWidth - 34, BattleLayout.MobileCardTitleHeight));
                var role = Label(card, "card-role", CompactRole(reading), 8, (Color)new Color32(73, 82, 71, 255), false);
                role.style.unityTextAlign = TextAnchor.MiddleLeft;
                SetRect(role, new Rect(8, BattleLayout.MobileCardRoleTop,
                    BattleLayout.MobileCardWidth - 16, BattleLayout.MobileCardRoleHeight));
                var cost = Label(card, "card-cost", $"Цена {word.price}", 9, (Color)new Color32(83, 73, 53, 255), true);
                cost.style.unityTextAlign = TextAnchor.MiddleLeft;
                SetRect(cost, new Rect(8, BattleLayout.MobileCardCostTop,
                    BattleLayout.MobileCardWidth - 16, BattleLayout.MobileCardCostHeight));

                var detail = new VisualElement { name = "card-detail", pickingMode = PickingMode.Position };
                detail.style.position = Position.Absolute;
                detail.style.left = 0;
                detail.style.right = 0;
                detail.style.top = 0;
                detail.style.bottom = 0;
                detail.style.display = DisplayStyle.None;
                detail.style.flexDirection = FlexDirection.Column;
                card.Add(detail);
                var detailTop = new VisualElement { name = "detail-top" };
                detailTop.style.height = 44;
                detailTop.style.flexShrink = 0;
                detailTop.style.flexDirection = FlexDirection.Row;
                detail.Add(detailTop);
                var pullHint = new Label("ПЕРЕТЯНИ НА ЦЕЛЬ · ТАП ЗАКРЫВАЕТ") { name = "detail-pull-hint", pickingMode = PickingMode.Ignore };
                pullHint.style.position = Position.Relative;
                pullHint.style.flexGrow = 1;
                pullHint.style.color = (Color)new Color32(106, 83, 51, 255);
                pullHint.style.fontSize = 11;
                pullHint.style.unityFontStyleAndWeight = FontStyle.Bold;
                pullHint.style.unityTextAlign = TextAnchor.MiddleCenter;
                detailTop.Add(pullHint);
                var def = Label(detail, "detail-definition", "", 14, Ink, false);
                def.style.position = Position.Relative;
                def.style.height = 84;
                def.style.whiteSpace = WhiteSpace.Normal;
                def.style.unityTextAlign = TextAnchor.UpperLeft;
                def.style.marginLeft = 14;
                def.style.marginRight = 14;
                def.style.flexShrink = 0;
                var tabs = new VisualElement { name = "reading-tabs" };
                tabs.style.position = Position.Relative;
                tabs.style.height = 38;
                tabs.style.flexDirection = FlexDirection.Row;
                detail.Add(tabs);
                var prev = AddButton(tabs, "reading-prev", "‹", () => ChangeReading(-1), PanelLight, Paper);
                prev.style.position = Position.Relative;
                prev.style.width = 42;
                prev.style.height = 34;
                var readingLabel = Label(tabs, "reading-label", reading.label, 12, Ink, true);
                readingLabel.style.position = Position.Relative;
                readingLabel.style.flexGrow = 1;
                var next = AddButton(tabs, "reading-next", "›", () => ChangeReading(1), PanelLight, Paper);
                next.style.position = Position.Relative;
                next.style.width = 42;
                next.style.height = 34;
                var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "detail-scroll" };
                scroll.style.flexGrow = 1;
                scroll.style.marginLeft = 12;
                scroll.style.marginRight = 12;
                detail.Add(scroll);
                if (savedSpell)
                {
                    var saved = Label(card, "saved-spell", "ВЗЯТ В ЗАПАС", 9, Blue, true);
                    SetRect(saved, new Rect(8, 4, 98, 14));
                }
                return card;
            }

            private static string CompactRole(Reading reading) => reading.kind == "tower" ? "Башня"
                : reading.kind == "harvester" ? "Сборщик"
                : reading.kind == "adjective" ? "Прилагательное · мод"
                : reading.kind == "participle" ? "Причастие · мод"
                : "Заклинание";

            private static string TypeIcon(Reading reading) => reading.kind == "tower" ? "⌂"
                : reading.kind == "harvester" ? "▲" : reading.kind == "adjective" ? "◆"
                : reading.kind == "participle" ? "✦" : "✧";

            private static Color TypeColor(Reading reading) => reading.kind == "tower" ? (Color)new Color32(188, 130, 73, 255)
                : reading.kind == "harvester" ? (Color)new Color32(92, 151, 99, 255)
                : reading.kind == "adjective" ? (Color)new Color32(89, 143, 177, 255)
                : reading.kind == "participle" ? (Color)new Color32(150, 103, 166, 255)
                : (Color)new Color32(204, 169, 91, 255);

            private void DrawSpellCards()
            {
                if (owner.battle == null || owner.battle.Phase != Phase.Wave)
                    return;
                handViewport.Clear();
                tileViews.Clear();
                runePositions.Clear();
                runeMotions.Clear();
                spellCards.Clear();
                renderedSpellCount = owner.battle.Spells.Count;
                float width = Mathf.Min(168, (Mathf.Min(layout.Width, 720) - 18) / 2);
                float y = 12;
                for (int index = 0; index < owner.battle.Spells.Count; index++)
                {
                    var spell = owner.battle.Spells[index];
                    var card = NewCard(spell.Word, spell.Reading, true);
                    float height = Mathf.Max(64, layout.Dock.height - 20);
                    SetRect(card, new Rect(8 + index * (width + 8), y, width, height));
                    handViewport.Add(card);
                    spellCards[card] = spell;
                }
                if (owner.battle.Spells.Count == 0)
                {
                    var empty = Label(handViewport, "no-spells", "Нет зарядов заклинаний", 14, Muted, false);
                    SetRect(empty, new Rect(8, 24, 240, 32));
                }
            }

            private void DrawExpandedDetails()
            {
                if (expandedCard == null || expandedMatch == null)
                    return;
                Reading reading = expandedMatch.Word.readings[Mathf.Clamp(readingIndex, 0, expandedMatch.Word.readings.Length - 1)];
                var title = expandedCard.Q<Label>("card-title");
                title.text = expandedMatch.Word.word;
                title.style.whiteSpace = WhiteSpace.NoWrap;
                float expandedWidth = Mathf.Min(layout.Width - 24, 560);
                float titleWidth = Mathf.Max(120, expandedWidth - 24);
                title.style.left = 12;
                title.style.width = titleWidth;
                title.style.fontSize = Mathf.Min(23f, titleWidth
                    / (Mathf.Max(1, expandedMatch.Word.word.Length) * 0.78f));
                expandedCard.Q<Label>("card-icon").style.fontSize = 25;
                expandedCard.Q<Label>("card-icon").style.display = DisplayStyle.None;
                var art = expandedCard.Q<Label>("card-art");
                art.style.fontSize = 78;
                art.style.color = TypeColor(reading);
                SetRect(art, new Rect(16, 48, expandedWidth - 32, 92));
                var detail = expandedCard.Q<VisualElement>("card-detail");
                detail.style.display = DisplayStyle.Flex;
                detail.style.paddingTop = 148;
                expandedCard.Q<Label>("detail-definition").style.display = DisplayStyle.None;
                expandedCard.Q<VisualElement>("card-stripe").style.height = 42;
                expandedCard.Q<Label>("card-role").text = reading.label;
                expandedCard.Q<Label>("card-role").style.fontSize = 13;
                float bonus = owner.battle.LetterDamage(expandedMatch.Word.word);
                expandedCard.Q<Label>("card-cost").text = bonus > 0
                    ? $"Цена {expandedMatch.Word.price} очк. · бонус плиток +{bonus:0.#}" : $"Цена {expandedMatch.Word.price} очк.";
                expandedCard.Q<Label>("card-cost").style.fontSize = 12;
                expandedCard.Q<Label>("detail-definition").text = owner.catalog.definitions[reading.definition].text;
                expandedCard.Q<Label>("reading-label").text = $"Разбор {readingIndex + 1}/{expandedMatch.Word.readings.Length} · {reading.label}";
                var scroll = expandedCard.Q<ScrollView>("detail-scroll");
                scroll.Clear();
                AddSection(scroll, "Толкование", owner.catalog.definitions[reading.definition].text);
                AddSection(scroll, "Цена и улучшения букв", string.Join(" · ", expandedMatch.Tiles.Select(tile =>
                    $"{tile.Letter}: {owner.catalog.Price(tile.Letter)}◆ +{owner.battle.LetterBonus(tile.Letter)}")));
                if (reading.damage > 0 || reading.health > 0)
                {
                    string stats = reading.damage > 0 && reading.health > 0
                        ? $"Урон {reading.damage:0.#} · здоровье {reading.health:0.#}"
                        : reading.damage > 0 ? $"Урон {reading.damage:0.#}" : $"Здоровье {reading.health:0.#}";
                    AddSection(scroll, "Характеристики", stats);
                }
                if (reading.grammar.Length > 0)
                    AddSection(scroll, "Характеристики слова", string.Join(" · ", reading.grammar
                        .Select(index => MobileGrammarText.Format(owner.catalog.grammar[index]))
                        .Where(value => !string.IsNullOrEmpty(value)).Distinct()));
                var effects = owner.catalog.Effects(reading.effects).ToArray();
                if (effects.Length > 0)
                {
                    AddSection(scroll, "Эффекты", string.Join("\n", effects.Select(DescribeEffect)));
                }
                if (expandedMatch.Word.readings.Length > 1)
                    AddSection(scroll, "Другие значения", "Переключай разборы стрелками выше. Действие выполняется только для выбранного разбора.");
                var pullHint = expandedCard.Q<Label>("detail-pull-hint");
                if (pullHint != null)
                    pullHint.text = reading.IsBuilding ? "ПЕРЕТЯНИ НА СВОБОДНУЮ КЛЕТКУ"
                        : reading.IsMod ? "ПЕРЕТЯНИ НА ПОСТРОЙКУ" : "ПОТЯНИ ВВЕРХ, ЧТОБЫ ВЗЯТЬ В ЗАПАС";
                if (expandedMatch.Word.readings.Length <= 1)
                {
                    expandedCard.Q<VisualElement>("reading-prev").style.display = DisplayStyle.None;
                    expandedCard.Q<VisualElement>("reading-next").style.display = DisplayStyle.None;
                }
            }

            private static string DescribeEffect(Effect effect)
            {
                var values = new List<string>();
                if (effect.value != 0) values.Add("сила " + effect.value.ToString("0.##"));
                if (effect.duration != 0) values.Add("время " + effect.duration.ToString("0.##"));
                if (effect.interval != 0) values.Add("интервал " + effect.interval.ToString("0.##"));
                if (effect.radius != 0) values.Add("радиус " + effect.radius.ToString("0.##"));
                if (effect.distance != 0) values.Add("дальность " + effect.distance.ToString("0.##"));
                if (effect.targets != 0) values.Add("цели " + effect.targets);
                if (effect.multiplier != 0) values.Add("множитель " + effect.multiplier.ToString("0.##"));
                return values.Count == 0 ? effect.label : effect.label + " · " + string.Join(" · ", values);
            }

            private void AddSection(VisualElement parent, string title, string body)
            {
                var heading = new Label(title) { pickingMode = PickingMode.Ignore };
                heading.style.position = Position.Relative;
                heading.style.color = (Color)new Color32(106, 83, 51, 255);
                heading.style.fontSize = 12;
                heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                heading.style.marginTop = 8;
                parent.Add(heading);
                var text = new Label(body ?? "") { pickingMode = PickingMode.Ignore };
                text.style.position = Position.Relative;
                text.style.color = Ink;
                text.style.fontSize = 14;
                text.style.whiteSpace = WhiteSpace.Normal;
                text.style.marginTop = 3;
                parent.Add(text);
            }

            private void RefreshCardCosts()
            {
                foreach (var entry in cardMatches)
                {
                    float bonus = owner.battle.LetterDamage(entry.Value.Word.word);
                    entry.Key.Q<Label>("card-cost").text = bonus > 0
                        ? $"{entry.Value.Word.price} очк. · +{bonus}" : $"{entry.Value.Word.price} очк.";
                }
            }

            private void ChangeReading(int direction)
            {
                if (expandedMatch == null) return;
                readingIndex = (readingIndex + expandedMatch.Word.readings.Length + direction) % expandedMatch.Word.readings.Length;
                DrawExpandedDetails();
            }

            public void Expand(HandWordMatch match)
            {
                var card = cardMatches.FirstOrDefault(entry => entry.Value.Key == match.Key).Key;
                if (card == null) return;
                cardAppearances.Remove(card);
                card.style.opacity = 1;
                card.style.scale = new Scale(Vector3.one);
                expandedMatch = match;
                highlightedTiles.Clear();
                highlightedTiles.UnionWith(match.Tiles);
                foreach (var tile in match.Tiles)
                    if (tileViews.TryGetValue(tile, out var view))
                        view.SetHighlighted(true);
                audio.Play(MobileUiSound.Paper);
                expandedCardIndex = matches.FindIndex(entry => entry.Key == match.Key);
                readingIndex = 0;
                expandedFrom = ToRootLocal(card.worldBound);
                expandedCard = card;
                modalIsLetterShop = false;
                card.RemoveFromHierarchy();
                overlay.style.display = DisplayStyle.Flex;
                overlay.pickingMode = PickingMode.Position;
                overlay.Add(card);
                modalRoot = card;
                card.style.position = Position.Absolute;
                SetRect(card, expandedFrom);
                var detail = card.Q<VisualElement>("card-detail");
                detail.style.display = DisplayStyle.Flex;
                DrawExpandedDetails();
                float width = Mathf.Min(layout.Width - 24, 560);
                float height = Mathf.Min(layout.Height - 36, layout.Height * 0.88f);
                animationTo = new Rect((layout.Width - width) / 2, (layout.Height - height) / 2, width, height);
                animationStart = Time.unscaledTime;
                expanding = true;
            }

            public bool ExpandFirstCardForCapture()
            {
                if (matches.Count == 0) return false;
                Expand(matches[0]);
                return expandedCard != null;
            }

        }
    }
}

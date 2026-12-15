using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private bool legacyUi;
        private MobileHud mobileHud;
        private HandWordMatch mobileActionMatch;
        private Structure mobileModTarget;
        private HandWordMatch mobileDragMatch;
        private Vector2Int? mobileHoveredCell;

        private sealed class MobileHud
        {
            private enum PointerKind { None, Button, Tile, Card, CardScroll, HandScroll, Spell }
            private sealed class FlyingTile
            {
                public VisualElement Element;
                public Vector2 From, To;
                public float Started;
            }

            private readonly PrototypeView owner;
            private readonly UIDocument document;
            private readonly PanelSettings settings;
            private readonly VisualElement root, contentRoot, header, mapRegion, cardsRegion, cardsRow, dock, handViewport;
            private readonly VisualElement inspector, overlay, expandedCardLayer, letterShop;
            private readonly VisualElement dragGhost;
            private readonly Label woodLabel, goldLabel, waveLabel, handLabel, cardCountLabel, statusLabel;
            private readonly List<VisualElement> buttons = new List<VisualElement>();
            private readonly Dictionary<VisualElement, Action> actions = new Dictionary<VisualElement, Action>();
            private readonly Dictionary<Tile, VisualElement> tileViews = new Dictionary<Tile, VisualElement>();
            private readonly Dictionary<VisualElement, HandWordMatch> cardMatches = new Dictionary<VisualElement, HandWordMatch>();
            private readonly Dictionary<VisualElement, PlayedWord> spellCards = new Dictionary<VisualElement, PlayedWord>();
            private readonly HashSet<Tile> highlightedTiles = new HashSet<Tile>();
            private readonly List<HandWordMatch> matches = new List<HandWordMatch>();
            private readonly List<FlyingTile> flyingTiles = new List<FlyingTile>();
            private BattleLayout layout;
            private Rect safe;
            private int handRevision = -1, renderedPhase = -1;
            private int renderedSpellCount = -1;
            private int visibleHandRow, readingIndex;
            private float cardsOffset;
            private PointerKind pointerKind;
            private VisualElement pressedElement, modalRoot, pressedButtonScope;
            private Tile pressedTile;
            private HandWordMatch pressedMatch;
            private PlayedWord pressedSpell;
            private Vector2 pressPoint, lastPoint;
            private bool pointerHeld, moved;
            private bool pointerCapturedByUi;
            private bool pointerEventsEnabled;
            private bool modalPointerActive, modalPointerStartedInside;
            private int lastPointerId = -1;
            private int suppressWorldClickFrame = -1;
            private VisualElement expandedCard;
            private HandWordMatch expandedMatch;
            private int expandedCardIndex;
            private Rect expandedFrom;
            private float animationStart;
            private Rect animationTo;
            private bool expanding;
            private ScrollView descriptionScroll;
            private int letterPage;
            private bool modalIsLetterShop;
            private Structure lastPendingTarget;
            private HandWordMatch lastPendingMatch;
            private Structure drawnInspectorFor;

            private static readonly Color Ink = (Color)new Color32(23, 33, 30, 255);
            private static readonly Color Panel = (Color)new Color32(31, 44, 39, 248);
            private static readonly Color PanelLight = (Color)new Color32(53, 69, 61, 255);
            private static readonly Color Paper = (Color)new Color32(239, 234, 212, 255);
            private static readonly Color Muted = (Color)new Color32(178, 190, 177, 255);
            private static readonly Color Amber = (Color)new Color32(237, 191, 110, 255);
            private static readonly Color Green = (Color)new Color32(160, 209, 146, 255);
            private static readonly Color Blue = (Color)new Color32(136, 204, 207, 255);
            private static readonly Color Red = (Color)new Color32(235, 143, 111, 255);

            public MobileHud(PrototypeView view)
            {
                owner = view;
                var uiObject = new GameObject("Mobile first UI Toolkit");
                uiObject.SetActive(false);
                uiObject.transform.SetParent(view.transform, false);
                settings = Resources.Load<PanelSettings>("ZastavaMobilePanelSettings");
                if (settings == null)
                    settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                settings.scale = 1;
                settings.sortingOrder = 1000;
                document = uiObject.AddComponent<UIDocument>();
                document.panelSettings = settings;
                document.sortingOrder = 10;
                uiObject.SetActive(true);
                root = document.rootVisualElement;
                root.focusable = true;
                root.name = "mobile-root";
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Relative;
                root.style.flexGrow = 1;
                root.style.width = Length.Percent(100);
                root.style.height = Length.Percent(100);
                root.style.backgroundColor = Color.clear;
                root.style.display = DisplayStyle.None;
                contentRoot = new VisualElement { name = "safe-area-content" };
                contentRoot.style.position = Position.Absolute;
                root.Add(contentRoot);

                header = AddPanel(contentRoot, "mobile-header", Panel);
                mapRegion = AddPanel(contentRoot, "mobile-map-hit-area", Color.clear);
                mapRegion.pickingMode = PickingMode.Ignore;
                cardsRegion = AddPanel(contentRoot, "word-card-strip", (Color)new Color32(29, 42, 36, 245));
                cardsRow = new VisualElement { name = "word-card-row", pickingMode = PickingMode.Ignore };
                cardsRow.style.position = Position.Absolute;
                cardsRow.style.top = 0;
                cardsRow.style.bottom = 0;
                cardsRegion.Add(cardsRow);
                dock = AddPanel(contentRoot, "letter-hand-dock", Panel);
                inspector = AddPanel(contentRoot, "structure-inspector", Panel);
                overlay = AddPanel(contentRoot, "mobile-modal-shade", new Color(0.03f, 0.05f, 0.04f, 0.78f));
                overlay.style.display = DisplayStyle.None;
                overlay.pickingMode = PickingMode.Ignore;
                expandedCardLayer = new VisualElement { name = "expanded-card-layer" };
                expandedCardLayer.style.position = Position.Absolute;
                overlay.Add(expandedCardLayer);
                letterShop = AddPanel(overlay, "letter-shop", Panel);
                letterShop.style.display = DisplayStyle.None;
                letterShop.pickingMode = PickingMode.Position;
                dragGhost = AddPanel(contentRoot, "drag-ghost", (Color)new Color32(238, 224, 185, 245));
                dragGhost.style.display = DisplayStyle.None;
                dragGhost.pickingMode = PickingMode.Ignore;

                woodLabel = Label(header, "wood", "▲ 0", 15, Green, true);
                goldLabel = Label(header, "gold", "◆ 0", 15, Amber, true);
                waveLabel = Label(header, "wave", "Подготовка", 15, Paper, true);
                handLabel = Label(dock, "hand-label", "БУКВЫ", 12, Muted, true);
                cardCountLabel = Label(cardsRegion, "card-count", "СЛОВА", 11, Muted, true);
                statusLabel = Label(dock, "mobile-status", "", 12, Amber, false);
                handViewport = AddPanel(dock, "hand-tiles", Color.clear);
                handViewport.pickingMode = PickingMode.Ignore;
                descriptionScroll = new ScrollView(ScrollViewMode.Vertical);
                descriptionScroll.name = "word-description-scroll";
                descriptionScroll.pickingMode = PickingMode.Position;
                BuildHeaderButtons();
                BuildDockButtons();
                RegisterPointerEvents();
            }

            private void RegisterPointerEvents()
            {
                root.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode != KeyCode.Escape || owner.battle == null || owner.menu) return;
                    owner.HandleMobileEscape();
                    owner.mobileEscapeHandledFrame = Time.frameCount;
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    lastPointerId = evt.pointerId;
                    root.Focus();
                    BeginPointer(evt.position);
                    if (pointerKind != PointerKind.None)
                        root.CapturePointer(evt.pointerId);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (pointerHeld) MovePointer(evt.position);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (evt.button != 0 || !pointerHeld) return;
                    MovePointer(evt.position);
                    EndPointer(evt.position);
                    if (root.HasPointerCapture(evt.pointerId)) root.ReleasePointer(evt.pointerId);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerCancelEvent>(evt =>
                {
                    CancelPointer();
                    if (root.HasPointerCapture(evt.pointerId)) root.ReleasePointer(evt.pointerId);
                }, TrickleDown.TrickleDown);
                pointerEventsEnabled = true;
            }

            private static VisualElement AddPanel(VisualElement parent, string name, Color color)
            {
                var element = new VisualElement { name = name };
                element.style.position = Position.Absolute;
                element.style.backgroundColor = color;
                element.style.overflow = Overflow.Hidden;
                parent.Add(element);
                return element;
            }

            private static Label Label(VisualElement parent, string name, string text, int size, Color color, bool bold)
            {
                var label = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
                label.style.position = Position.Absolute;
                label.style.color = color;
                label.style.fontSize = size;
                label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.overflow = Overflow.Hidden;
                parent.Add(label);
                return label;
            }

            private void BuildHeaderButtons()
            {
                AddButton(header, "menu-button", "Меню", () => owner.restartPrompt = true,
                    (Color)new Color32(49, 63, 56, 255), Paper);
                AddButton(header, "wave-button", "Начать волну", owner.LaunchWave,
                    Amber, Ink);
                AddButton(header, "pause-button", "Пауза", () => owner.paused = !owner.paused,
                    (Color)new Color32(49, 63, 56, 255), Paper);
                AddButton(header, "speed-button", "1×", () => owner.speed = owner.speed == 1 ? 2 : 1,
                    (Color)new Color32(49, 63, 56, 255), Paper);
                AddButton(header, "spell-reserve", "Заклинания 0/2", () => { },
                    (Color)new Color32(49, 63, 56, 255), Blue);
                AddButton(header, "summary-button", "Сводка", () => ShowSummary(),
                    (Color)new Color32(49, 63, 56, 255), Paper);
            }

            private void BuildDockButtons()
            {
                AddButton(dock, "harvest-upgrade", "Добыча", () => {
                    if (owner.battle.UpgradeHarvest()) owner.SetNotice("Добыча усилена для всех харвестеров.");
                    else owner.SetNotice("Не хватает дерева для улучшения добычи.");
                }, PanelLight, Paper);
                AddButton(dock, "hand-upgrade", "Рука +2", () => {
                    if (owner.battle.UpgradeHand()) owner.SetNotice("В руку добавлены две плитки.");
                    else owner.SetNotice("Не хватает дерева для увеличения руки.");
                }, PanelLight, Paper);
                AddButton(dock, "reroll", "Обмен", () => {
                    if (owner.battle.Reroll()) owner.SetNotice("Свободные плитки заменены.");
                    else owner.SetNotice("Нужны свободные плитки и дерево.");
                }, PanelLight, Paper);
                AddButton(dock, "letter-upgrade", "Буква +", ShowLetterShop, PanelLight, Paper);
                AddButton(dock, "undo-reorder", "↶ Отменить", () => {
                    if (owner.battle.UndoHandReorder()) owner.SetNotice("Порядок плиток восстановлен.");
                }, PanelLight, Paper);
                AddButton(dock, "hand-up", "↑", () => ScrollHand(-1), PanelLight, Paper);
                AddButton(dock, "hand-down", "↓", () => ScrollHand(1), PanelLight, Paper);
                AddButton(dock, "cancel-action", "Отмена", owner.CancelMobileAction, PanelLight, Paper);
                AddButton(dock, "inspector-close", "Закрыть", () => {
                    if (owner.mobileActionMatch != null)
                        owner.CancelMobileAction();
                    else
                    {
                        owner.selected = null;
                        owner.mapPanel = MapPanel.None;
                    }
                }, PanelLight, Paper);
                AddButton(dock, "move-building", "Переместить", () => {
                    if (owner.selected != null && owner.battle.Phase == Phase.Preparation)
                        owner.intent = Intent.Move;
                }, PanelLight, Paper);
                AddButton(dock, "field-words", "Слова на поле", () => ShowFieldWords(), PanelLight, Paper);
            }

            private void SetButton(string name, Rect rect)
            {
                var button = FindButton(name);
                button.style.position = Position.Absolute;
                button.style.left = rect.x;
                button.style.top = rect.y;
                button.style.width = rect.width;
                button.style.height = rect.height;
            }

            private VisualElement AddButton(VisualElement parent, string name, string text, Action action,
                Color background, Color foreground)
            {
                var button = new VisualElement { name = name, pickingMode = PickingMode.Position };
                button.style.position = Position.Absolute;
                button.style.backgroundColor = background;
                button.style.borderTopLeftRadius = 7;
                button.style.borderTopRightRadius = 7;
                button.style.borderBottomLeftRadius = 7;
                button.style.borderBottomRightRadius = 7;
                button.style.borderTopWidth = 1;
                button.style.borderBottomWidth = 1;
                button.style.borderLeftWidth = 1;
                button.style.borderRightWidth = 1;
                button.style.borderTopColor = new Color(1, 1, 1, 0.16f);
                button.style.borderBottomColor = new Color(0, 0, 0, 0.28f);
                button.style.borderLeftColor = new Color(1, 1, 1, 0.1f);
                button.style.borderRightColor = new Color(0, 0, 0, 0.2f);
                Label(button, name + "-label", text, 12, foreground, true).style.position = Position.Absolute;
                button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundColor = Color.Lerp(background, Paper, 0.08f));
                button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundColor = background);
                parent.Add(button);
                buttons.Add(button);
                actions[button] = action;
                return button;
            }

            public void SetLayout(BattleLayout value, Rect safeArea)
            {
                layout = value;
                safe = safeArea;
                float topInset = Screen.height - safeArea.yMax;
                SetRect(contentRoot, safeArea.x / value.Scale, topInset / value.Scale,
                    safeArea.width / value.Scale, safeArea.height / value.Scale);
                Place(header, value.Header);
                Place(mapRegion, value.BoardViewport);
                Place(cardsRegion, value.Cards);
                Place(dock, value.Dock);
                Place(inspector, value.Inspector);

                SetRect(woodLabel, 8, 8, value.Width * 0.18f, 26);
                SetRect(goldLabel, value.Width * 0.18f, 8, value.Width * 0.18f, 26);
                SetRect(waveLabel, value.Width * 0.38f, 8, value.Width * 0.27f, 26);
                SetButton("menu-button", new Rect(value.Width - 76, 8, 68, 34));
                if (value.Width < 600)
                {
                    waveLabel.style.left = 180;
                    waveLabel.style.width = Mathf.Max(92, value.Width - 264);
                    waveLabel.style.fontSize = 12;
                    SetButton("spell-reserve", new Rect(8, 43, 88, 31));
                    SetButton("summary-button", new Rect(102, 43, 76, 31));
                    SetButton("wave-button", new Rect(184, 43, value.Width - 192, 34));
                    SetButton("pause-button", new Rect(184, 43, 76, 34));
                    SetButton("speed-button", new Rect(264, 43, 42, 34));
                }
                else if (value.Width < 1280)
                {
                    waveLabel.style.left = 180;
                    waveLabel.style.width = value.Width - 264;
                    waveLabel.style.fontSize = 12;
                    SetButton("spell-reserve", new Rect(8, 43, 88, 31));
                    SetButton("summary-button", new Rect(102, 43, 76, 31));
                    SetButton("wave-button", new Rect(184, 43, value.Width - 192, 34));
                    SetButton("pause-button", new Rect(184, 43, 76, 34));
                    SetButton("speed-button", new Rect(264, 43, 42, 34));
                }
                else
                {
                    waveLabel.style.fontSize = 15;
                    float actionsX = value.Width - 252;
                    SetButton("wave-button", new Rect(actionsX, 45, 150, 34));
                    SetButton("pause-button", new Rect(actionsX, 45, 92, 34));
                    SetButton("speed-button", new Rect(actionsX + 100, 45, 64, 34));
                    SetButton("spell-reserve", new Rect(8, 43, 142, 31));
                    SetButton("summary-button", new Rect(158, 43, 112, 31));
                }

                float contentWidth = Mathf.Min(value.Width, 720);
                float contentX = (value.Width - contentWidth) / 2;
                float barTop = 6;
                handLabel.style.left = contentX + 8;
                handLabel.style.top = barTop;
                handLabel.style.width = contentWidth * 0.58f;
                handLabel.style.height = 20;
                SetButton("undo-reorder", new Rect(contentX + contentWidth * 0.66f, 4, contentWidth * 0.16f, 23));
                SetButton("hand-up", new Rect(contentX + contentWidth * 0.83f, 4, 30, 23));
                SetButton("hand-down", new Rect(contentX + contentWidth * 0.83f + 32, 4, 30, 23));
                float actionY = 29;
                float actionGap = 4;
                float actionWidth = (contentWidth - 16 - actionGap * 3) / 4;
                string[] actionNames = { "harvest-upgrade", "hand-upgrade", "reroll", "letter-upgrade" };
                for (int index = 0; index < actionNames.Length; index++)
                    SetButton(actionNames[index], new Rect(contentX + 8 + index * (actionWidth + actionGap), actionY, actionWidth, 32));
                float handTop = 65;
                float viewportHeight = Mathf.Max(0, value.Dock.height - handTop - 5);
                SetRect(handViewport, contentX, handTop, contentWidth, viewportHeight);
                statusLabel.style.left = 8;
                statusLabel.style.top = value.Dock.height - 23;
                statusLabel.style.width = contentWidth - 16;
                statusLabel.style.height = 20;
                PositionCards(value, contentWidth, contentX);
                PositionInspector(value, contentWidth, contentX);
                PositionOverlay(value);
                PositionModalControls(value);
                PositionDragGhost();
            }

            private void PositionCards(BattleLayout value, float contentWidth, float contentX)
            {
                cardCountLabel.style.left = 8;
                cardCountLabel.style.top = 1;
                cardCountLabel.style.width = 82;
                cardCountLabel.style.height = 16;
                float height = Mathf.Max(0, value.Cards.height - 4);
                cardsRow.style.top = 0;
                cardsRow.style.height = height;
                cardsRow.style.width = Mathf.Max(contentWidth, matches.Count * BattleLayout.MobileCardPitch + 32);
                foreach (var element in cardMatches.Keys.ToArray())
                {
                    var match = cardMatches[element];
                    int index = matches.FindIndex(entry => entry.Key == match.Key);
                    if (index < 0) continue;
                    element.style.left = 8 + index * BattleLayout.MobileCardPitch;
                    element.style.top = BattleLayout.MobileCardTop;
                    element.style.width = BattleLayout.MobileCardWidth;
                    element.style.height = Mathf.Max(0, height - BattleLayout.MobileCardTop - 1);
                }
                float total = MobileUiGeometry.HorizontalScrollMax(matches.Count, contentWidth, BattleLayout.MobileCardPitch);
                cardsOffset = Mathf.Clamp(cardsOffset, 0, total);
                cardsRow.style.left = contentX - cardsOffset;
            }

            private void PositionInspector(BattleLayout value, float contentWidth, float contentX)
            {
                if (owner.mobileActionMatch != null)
                {
                    inspector.style.display = DisplayStyle.Flex;
                    SetRect(inspector, new Rect(contentX, value.Cards.y, contentWidth, value.Inspector.height));
                    drawnInspectorFor = null;
                    return;
                }
                bool show = owner.selected != null && owner.mobileActionMatch == null && !owner.battle.Finished;
                inspector.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show)
                {
                    lastPendingTarget = null;
                    lastPendingMatch = null;
                    drawnInspectorFor = null;
                    inspector.Clear();
                    foreach (var name in new[] { "inspector-close", "move-building", "field-words" })
                        dock.Add(FindButton(name));
                    return;
                }
                SetRect(inspector, new Rect(contentX, value.Cards.y, contentWidth, value.Inspector.height));
                SetButton("inspector-close", new Rect(contentWidth - 86, 7, 78, 30));
                SetButton("move-building", new Rect(8, value.Inspector.height - 40, contentWidth * 0.45f, 32));
                SetButton("field-words", new Rect(contentWidth * 0.48f, value.Inspector.height - 40, contentWidth * 0.48f, 32));
                if (drawnInspectorFor == owner.selected && inspector.Q<Label>("inspector-title") != null)
                    return;
                drawnInspectorFor = owner.selected;
                inspector.Clear();
                inspector.Add(FindButton("inspector-close"));
                var nameLabel = Label(inspector, "inspector-title", owner.selected.Name, 20, Paper, true);
                SetRect(nameLabel, new Rect(12, 42, contentWidth - 24, 30));
                var summary = new Label($"ХП {Number(owner.selected.Hp)}/{Number(owner.battle.MaxHp(owner.selected))}")
                    { name = "inspector-health", pickingMode = PickingMode.Ignore };
                summary.style.position = Position.Relative;
                summary.style.color = Green;
                summary.style.fontSize = 14;
                summary.style.marginLeft = 12;
                summary.style.marginTop = 42;
                inspector.Add(summary);
                if (owner.selected.IsTower)
                {
                    var attack = new Label($"Урон {Number(owner.battle.Damage(owner.selected))} · радиус {Number(owner.battle.AttackRange(owner.selected))} кл.")
                        { pickingMode = PickingMode.Ignore };
                    attack.style.position = Position.Relative;
                    attack.style.color = Muted;
                    attack.style.fontSize = 13;
                    inspector.Add(attack);
                }
                foreach (var mod in owner.selected.Mods.Where(entry => entry != null))
                    inspector.Add(DescriptionLine($"{mod.Word.word} · {string.Join(" · ", owner.catalog.Effects(mod.Reading.effects).Select(effect => effect.label))}"));
                foreach (var field in owner.selected.FieldWords)
                    inspector.Add(DescriptionLine($"{field.Word.word} · {string.Join(" · ", field.Effects.Select(effect => effect.label))}"));
                inspector.Add(FindButton("move-building"));
                inspector.Add(FindButton("field-words"));
            }

            private VisualElement DescriptionLine(string text)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.style.position = Position.Relative;
                label.style.color = Paper;
                label.style.fontSize = 13;
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginTop = 7;
                label.style.marginLeft = 10;
                label.style.marginRight = 10;
                return label;
            }

            private VisualElement FindButton(string name) => buttons.First(element => element.name == name);

            private void PositionOverlay(BattleLayout value)
            {
                overlay.style.left = 0;
                overlay.style.top = 0;
                overlay.style.width = value.Width;
                overlay.style.height = value.Height;
                if (expandedCard != null && !modalIsLetterShop)
                    PositionExpandedCard(value);
            }

            private void PositionExpandedCard(BattleLayout value)
            {
                float width = Mathf.Min(value.Width - 24, 560);
                float height = Mathf.Min(value.Height - 36, value.Height * 0.88f);
                SetRect(expandedCard, new Rect((value.Width - width) / 2, (value.Height - height) / 2, width, height));
            }

            private void PositionModalControls(BattleLayout value)
            {
                if (letterShop.style.display == DisplayStyle.None) return;
                float width = Mathf.Min(value.Width - 24, 560);
                float height = Mathf.Min(value.Height - 48, 510);
                SetRect(letterShop, new Rect((value.Width - width) / 2, (value.Height - height) / 2, width, height));
            }

            private void PositionDragGhost()
            {
                dragGhost.style.width = owner.battle == null ? 42 : owner.layout.TileSize;
                dragGhost.style.height = dragGhost.style.width;
            }

            private static void Place(VisualElement element, Rect rect) => SetRect(element, rect);

            private static void SetRect(VisualElement element, Rect rect)
            {
                element.style.left = rect.x;
                element.style.top = rect.y;
                element.style.width = rect.width;
                element.style.height = rect.height;
            }

            private static void SetRect(VisualElement element, float x, float y, float width, float height) =>
                SetRect(element, new Rect(x, y, width, height));

            public void Show(bool visible)
            {
                bool needsCleanup = !visible
                    && (root.style.display != DisplayStyle.None || overlay.style.display != DisplayStyle.None);
                root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible)
                {
                    if (needsCleanup)
                        HideOverlay();
                    letterShop.style.display = DisplayStyle.None;
                    dragGhost.style.display = DisplayStyle.None;
                    pointerHeld = false;
                }
            }

            public bool IsExpanded => expandedCard != null;
            public bool BlocksMapInput => overlay.style.display == DisplayStyle.Flex;
            public bool SuppressWorldInput => pointerCapturedByUi || suppressWorldClickFrame == Time.frameCount;
            public bool HasModal => overlay.style.display == DisplayStyle.Flex;
            public void CloseExpanded() => HideExpanded(true);

            public void CloseModal()
            {
                if (expandedCard != null)
                    HideExpanded(true);
                else
                    HideOverlay();
            }

            public bool IsMapPoint(Vector2 panelPoint) => IsVisibleInHierarchy(mapRegion)
                && mapRegion.worldBound.Contains(panelPoint);

            public bool IsSpellReservePoint(Vector2 panelPoint)
            {
                var button = FindButton("spell-reserve");
                return IsVisibleInHierarchy(button) && button.worldBound.Contains(panelPoint);
            }

            public Vector2 PanelToRoot(Vector2 panelPoint) => contentRoot.WorldToLocal(panelPoint);

            public Vector2 ScreenToPanel(Vector2 topLeftScreenPoint)
            {
                var panel = root.panel;
                return panel == null ? topLeftScreenPoint : RuntimePanelUtils.ScreenToPanel(panel, topLeftScreenPoint);
            }

            public void ResetForBattle()
            {
                handRevision = -1;
                renderedPhase = -1;
                renderedSpellCount = -1;
                visibleHandRow = 0;
                cardsOffset = 0;
                RemoveBindingsWithin(overlay);
                expandedCard = null;
                expandedMatch = null;
                modalRoot = null;
                highlightedTiles.Clear();
                modalIsLetterShop = false;
                overlay.Clear();
                overlay.style.display = DisplayStyle.None;
                overlay.pickingMode = PickingMode.Ignore;
            }

            public void Tick(BattleLayout current, Rect safeArea)
            {
                if (owner.battle == null) return;
                if (root.panel != null && root.panel.focusController.focusedElement == null)
                    root.Focus();
                if (!Mathf.Approximately(settings.scale, current.Scale))
                    settings.scale = current.Scale;
                SetLayout(current, safeArea);
                UpdateStateLabels();
                if (handRevision != owner.battle.HandRevision || renderedPhase != (int)owner.battle.Phase)
                    RefreshWordsAndTiles();
                else if (owner.battle.Phase == Phase.Wave && renderedSpellCount != owner.battle.Spells.Count)
                    DrawSpellCards();
                TickAnimation();
                TickPointer();
            }

            private void UpdateStateLabels()
            {
                woodLabel.text = $"▲ {owner.battle.Wood}";
                goldLabel.text = $"◆ {owner.battle.Gold}";
                waveLabel.text = owner.battle.Phase == Phase.Wave
                    ? $"Волна {owner.battle.WaveIndex + 1}/{owner.battle.TotalWaves} · {(int)Math.Ceiling(owner.battle.WaveTimeRemaining)}с"
                    : $"Подготовка · {owner.battle.WaveIndex + 1}/{owner.battle.TotalWaves}";
                handLabel.text = owner.battle.Phase == Phase.Wave
                    ? $"ЗАКЛИНАНИЯ  {owner.battle.Spells.Count}/2"
                    : $"БУКВЫ  {owner.battle.Hand.Count}/{owner.battle.HandLimit}";
                bool selected = owner.selected != null && owner.mobileActionMatch == null;
                bool act = owner.mobileActionMatch != null;
                var spellButton = FindButton("spell-reserve");
                spellButton.style.display = owner.battle.Phase == Phase.Preparation ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("wave-button").style.display = owner.battle.Phase == Phase.Preparation ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("pause-button").style.display = owner.battle.Phase == Phase.Wave ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("speed-button").style.display = owner.battle.Phase == Phase.Wave ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("pause-button").Q<Label>().text = owner.paused ? "Продолжить" : "Пауза";
                FindButton("speed-button").Q<Label>().text = owner.speed + "×";
                FindButton("spell-reserve").Q<Label>().text = $"Запас {owner.battle.Spells.Count}/2";
                FindButton("undo-reorder").style.display = owner.battle.CanUndoHandReorder ? DisplayStyle.Flex : DisplayStyle.None;
                if (owner.battle.Phase != Phase.Preparation)
                {
                    FindButton("hand-up").style.display = DisplayStyle.None;
                    FindButton("hand-down").style.display = DisplayStyle.None;
                }
                bool cancelCast = owner.battle.Phase == Phase.Wave && owner.intent == Intent.Cast;
                FindButton("cancel-action").style.display = act || cancelCast ? DisplayStyle.Flex : DisplayStyle.None;
                if (cancelCast)
                {
                    float contentWidth = Mathf.Min(layout.Width, 720);
                    SetButton("cancel-action", new Rect((layout.Width - contentWidth) / 2 + contentWidth - 78, 4, 72, 23));
                    FindButton("cancel-action").Q<Label>().text = "Отмена";
                }
                foreach (var entry in spellCards)
                {
                    Color border = owner.armedSpell == entry.Value ? Amber : (Color)new Color32(185, 174, 143, 255);
                    entry.Key.style.borderTopColor = border;
                }
                dock.style.display = selected || act ? DisplayStyle.None : DisplayStyle.Flex;
                cardsRegion.style.display = owner.battle.Phase == Phase.Preparation && !selected && !act
                    ? DisplayStyle.Flex : DisplayStyle.None;
                inspector.style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
                if (act)
                {
                    inspector.style.display = DisplayStyle.Flex;
                    if (lastPendingTarget != owner.mobileModTarget || lastPendingMatch != owner.mobileActionMatch)
                        DrawPendingAction();
                }
                statusLabel.text = !string.IsNullOrEmpty(owner.notice) && Time.unscaledTime < owner.noticeUntil
                    ? owner.notice : owner.battle.Phase == Phase.Preparation ? "Перетаскивай камешки, чтобы менять порядок" : "Выбери заряд и коснись цели";
                SetButton("harvest-upgrade", new Rect((layout.Width - Mathf.Min(layout.Width, 720)) / 2 + 8, 29,
                    (Mathf.Min(layout.Width, 720) - 28) / 4, 32));
                FindButton("harvest-upgrade").Q<Label>().text = $"Добыча · {owner.battle.HarvestCost}▲";
                FindButton("hand-upgrade").Q<Label>().text = $"Рука +2 · {owner.battle.HandCost}▲";
                FindButton("reroll").Q<Label>().text = $"Обмен · {owner.battle.RerollCost}▲";
                FindButton("letter-upgrade").Q<Label>().text = "Буква +";
                bool prep = owner.battle.Phase == Phase.Preparation;
                foreach (var name in new[] { "harvest-upgrade", "hand-upgrade", "reroll", "letter-upgrade" })
                    FindButton(name).style.display = prep && !selected && !act ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("move-building").style.display = prep && selected ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("inspector-close").style.display = selected || act ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("cancel-action").style.display = act || cancelCast ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("field-words").style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
                if (selected)
                {
                    var health = inspector.Q<Label>("inspector-health");
                    if (health != null)
                        health.text = $"ХП {Number(owner.selected.Hp)}/{Number(owner.battle.MaxHp(owner.selected))}";
                }
            }

            private void DrawPendingAction()
            {
                inspector.Clear();
                inspector.Add(FindButton("inspector-close"));
                var title = new Label(owner.mobileModTarget == null ? "Выбери клетку" : "Выбери слот мода")
                    { pickingMode = PickingMode.Ignore };
                title.style.position = Position.Relative;
                title.style.color = Paper;
                title.style.fontSize = 18;
                title.style.marginTop = 16;
                title.style.marginLeft = 12;
                inspector.Add(title);
                string detail = owner.mobileActionMatch == null ? "" : $"{owner.mobileActionMatch.Word.word} · {owner.ActiveReading?.label}";
                inspector.Add(DescriptionLine(detail));
                if (owner.mobileModTarget != null)
                {
                    foreach (var old in buttons.Where(element => element.name.StartsWith("pending-mod-slot-")).ToArray())
                    {
                        actions.Remove(old);
                        buttons.Remove(old);
                    }
                    for (int slot = 0; slot < owner.mobileModTarget.Mods.Length; slot++)
                    {
                        int value = slot;
                        string name = owner.mobileModTarget.Mods[slot] == null ? $"Слот {slot + 1}" : $"Заменить · {owner.mobileModTarget.Mods[slot].Word.word}";
                        var button = AddButton(inspector, "pending-mod-slot-" + slot, name,
                            () => owner.ApplyMobileModSlot(value), PanelLight, Paper);
                        button.style.position = Position.Relative;
                        button.style.width = Length.Percent(100);
                        button.style.height = 38;
                        button.style.marginTop = 7;
                    }
                }
                var cancel = FindButton("cancel-action");
                cancel.style.position = Position.Relative;
                cancel.style.width = Length.Percent(100);
                cancel.style.height = 36;
                cancel.style.marginTop = 8;
                inspector.Add(cancel);
                lastPendingTarget = owner.mobileModTarget;
                lastPendingMatch = owner.mobileActionMatch;
            }

            private void RefreshWordsAndTiles()
            {
                if (expandedCard != null)
                    HideExpanded(false);
                matches.Clear();
                matches.AddRange(owner.battle.Phase == Phase.Preparation
                    ? HandWordScanner.Scan(owner.battle.Hand, owner.catalog)
                    : Array.Empty<HandWordMatch>());
                handRevision = owner.battle.HandRevision;
                renderedPhase = (int)owner.battle.Phase;
                cardsOffset = Mathf.Clamp(cardsOffset,
                    0, MobileUiGeometry.HorizontalScrollMax(matches.Count, Mathf.Min(layout.Width, 720), BattleLayout.MobileCardPitch));
                RenderCardsAndTiles();
            }

            private void RenderCardsAndTiles()
            {
                tileViews.Clear();
                RemoveBindingsWithin(cardsRow);
                cardMatches.Clear();
                cardsRow.Clear();
                handViewport.Clear();
                cardCountLabel.text = $"СЛОВА  {matches.Count}";
                if (owner.battle.Phase == Phase.Preparation)
                {
                    foreach (var match in matches)
                        CreateWordCard(match);
                    RenderHand();
                }
                else
                    DrawSpellCards();
                PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
            }

            private void RemoveBindingsWithin(VisualElement parent)
            {
                foreach (var button in buttons.Where(element => IsWithin(element, parent)).ToArray())
                {
                    buttons.Remove(button);
                    actions.Remove(button);
                }
            }

            private static bool IsWithin(VisualElement element, VisualElement parent)
            {
                for (var current = element; current != null; current = current.parent)
                    if (current == parent) return true;
                return false;
            }

            private void CreateWordCard(HandWordMatch match)
            {
                var card = NewCard(match.Word, match.Word.readings[0], false);
                card.name = "word-card-" + match.Key;
                card.userData = match;
                cardMatches[card] = match;
                cardsRow.Add(card);
                var role = match.Word.readings.Length > 1 ? $"{match.Word.readings.Length} знач." : CompactRole(match.Word.readings[0]);
                card.Q<Label>("card-role").text = role;
                float bonus = owner.battle.LetterDamage(match.Word.word);
                string costText = bonus > 0
                    ? $"Цена {match.Word.price} · буквы +{bonus:0.#}" : $"Цена {match.Word.price}";
                card.Q<Label>("card-cost").text = costText;
                card.Q<Label>("card-cost").style.fontSize = Mathf.Clamp(116f / Mathf.Max(1, costText.Length) / 0.58f, 7, 9);
                card.Q<Label>("card-title").style.fontSize = BattleLayout.MobileCardTitleFontSize(match.Word.word.Length);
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
                var close = AddButton(detailTop, "detail-close", "×", () => HideExpanded(true), PanelLight, Paper);
                close.style.position = Position.Relative;
                close.style.width = 38;
                close.style.height = 36;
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
                var actions = new VisualElement { name = "detail-actions" };
                actions.style.position = Position.Relative;
                actions.style.height = 48;
                actions.style.flexDirection = FlexDirection.Row;
                actions.style.flexShrink = 0;
                detail.Add(actions);
                var apply = AddButton(actions, "detail-apply", "Применить", ConfirmExpandedCard, Amber, Ink);
                apply.style.position = Position.Relative;
                apply.style.flexGrow = 1;
                apply.style.height = 40;
                var cancel = AddButton(actions, "detail-cancel", "Назад", () => HideExpanded(true), PanelLight, Paper);
                cancel.style.position = Position.Relative;
                cancel.style.width = 92;
                cancel.style.height = 40;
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

            private void RenderHand()
            {
                if (owner.battle == null)
                    return;
                if (owner.battle.Phase != Phase.Preparation)
                {
                    FindButton("hand-up").style.display = DisplayStyle.None;
                    FindButton("hand-down").style.display = DisplayStyle.None;
                    return;
                }
                tileViews.Clear();
                handViewport.Clear();
                float contentWidth = Mathf.Min(layout.Width, 720);
                float tile = Mathf.Min(layout.TileSize, Mathf.Max(36, (contentWidth - 48) / 7f - 4));
                float pitch = tile + 4;
                int rows = Mathf.Max(2, (owner.battle.Hand.Count + 6) / 7);
                visibleHandRow = Mathf.Clamp(visibleHandRow, 0, Mathf.Max(0, rows - 2));
                SetButton("hand-up", new Rect((layout.Width - contentWidth) / 2 + contentWidth * 0.83f, 4, 30, 23));
                SetButton("hand-down", new Rect((layout.Width - contentWidth) / 2 + contentWidth * 0.83f + 32, 4, 30, 23));
                FindButton("hand-up").style.display = rows > 2 && visibleHandRow > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("hand-down").style.display = rows > 2 && visibleHandRow < rows - 2 ? DisplayStyle.Flex : DisplayStyle.None;
                float gridWidth = 7 * pitch - 4;
                float startX = (contentWidth - gridWidth) / 2;
                for (int index = 0; index < owner.battle.Hand.Count; index++)
                {
                    var tileData = owner.battle.Hand[index];
                    int row = index / 7;
                    if (row < visibleHandRow || row >= visibleHandRow + 2)
                        continue;
                    float x = startX + index % 7 * pitch;
                    float y = (row - visibleHandRow) * pitch;
                    var stone = new VisualElement { name = "letter-stone-" + index, userData = tileData, pickingMode = PickingMode.Position };
                    stone.style.position = Position.Absolute;
                    stone.style.left = x;
                    stone.style.top = y;
                    stone.style.width = tile;
                    stone.style.height = tile;
                    stone.style.backgroundColor = (Color)new Color32(221, 216, 198, 255);
                    stone.style.borderTopLeftRadius = 8;
                    stone.style.borderTopRightRadius = 8;
                    stone.style.borderBottomLeftRadius = 8;
                    stone.style.borderBottomRightRadius = 8;
                    stone.style.borderTopWidth = 2;
                    stone.style.borderLeftWidth = 2;
                    stone.style.borderRightWidth = 2;
                    stone.style.borderBottomWidth = 4;
                    stone.style.borderTopColor = (Color)new Color32(250, 245, 225, 255);
                    stone.style.borderLeftColor = (Color)new Color32(187, 180, 161, 255);
                    stone.style.borderRightColor = (Color)new Color32(169, 161, 144, 255);
                    stone.style.borderBottomColor = (Color)new Color32(128, 119, 101, 255);
                    bool highlighted = highlightedTiles.Contains(tileData);
                    stone.style.borderTopColor = highlighted ? Amber : (Color)new Color32(250, 245, 225, 255);
                    stone.style.borderLeftColor = highlighted ? Amber : (Color)new Color32(187, 180, 161, 255);
                    stone.style.borderRightColor = highlighted ? Amber : (Color)new Color32(169, 161, 144, 255);
                    if (highlighted)
                        stone.style.backgroundColor = (Color)new Color32(242, 228, 185, 255);
                    var glyph = Label(stone, "letter-glyph", tileData.Letter.ToString(), Mathf.Clamp(Mathf.RoundToInt(tile * 0.5f), 18, 26), Ink, true);
                    glyph.style.position = Position.Absolute;
                    SetRect(glyph, new Rect(0, 0, tile, tile - 17));
                    var baseCost = Label(stone, "letter-base-cost",
                        MobileUiGeometry.LetterBaseCostText(owner.catalog.Price(tileData.Letter)),
                        11, (Color)new Color32(65, 57, 43, 255), true);
                    baseCost.style.unityTextAlign = TextAnchor.MiddleLeft;
                    SetRect(baseCost, new Rect(tile * 0.05f, tile - 18, tile * 0.45f, 15));
                    var upgrade = Label(stone, "letter-upgrade-bonus",
                        MobileUiGeometry.LetterUpgradeText(owner.battle.LetterBonus(tileData.Letter)), 10, Ink, true);
                    upgrade.style.backgroundColor = Amber;
                    upgrade.style.borderTopLeftRadius = 5;
                    upgrade.style.borderTopRightRadius = 5;
                    upgrade.style.borderBottomLeftRadius = 5;
                    upgrade.style.borderBottomRightRadius = 5;
                    SetRect(upgrade, new Rect(tile * 0.53f, tile - 18, tile * 0.43f, 15));
                    handViewport.Add(stone);
                    tileViews[tileData] = stone;
                }
            }

            private void DrawSpellCards()
            {
                if (owner.battle == null || owner.battle.Phase != Phase.Wave)
                    return;
                handViewport.Clear();
                tileViews.Clear();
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
                title.style.fontSize = 23;
                title.style.width = Mathf.Max(120, expandedCard.resolvedStyle.width - 150);
                expandedCard.Q<Label>("card-icon").style.fontSize = 25;
                var close = expandedCard.Q<VisualElement>("detail-close");
                close.style.position = Position.Absolute;
                close.style.right = 6;
                close.style.top = 4;
                var detail = expandedCard.Q<VisualElement>("card-detail");
                detail.style.display = DisplayStyle.Flex;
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
                var actionLabel = expandedCard.Q<Label>("detail-apply-label");
                if (actionLabel != null)
                    actionLabel.text = ActionLabel(reading);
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

            private string ActionLabel(Reading reading) => reading.IsBuilding ? "Выбрать клетку"
                : reading.IsMod ? "Выбрать постройку" : "Положить в запас";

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

            private void ShowSummary()
            {
                if (owner.mapPanel == MapPanel.Briefing)
                {
                    HideOverlay();
                    return;
                }
                owner.mapPanel = MapPanel.Briefing;
                ShowTextModal("Сводка", $"Волна {owner.battle.WaveIndex + 1}/{owner.battle.TotalWaves}\n"
                    + $"Входы {owner.battle.ActiveEntranceCount} · противники {owner.battle.WaveSize}\n"
                    + $"Постройки {owner.battle.Structures.Count} · поле {owner.battle.FieldWords.Count}\n"
                    + (owner.battle.LastReport == null ? "" : $"Прошлая волна: побеждено {owner.battle.LastReport.Defeated}, потеряно построек {owner.battle.LastReport.BuildingsLost}; дерево +{owner.battle.LastReport.Wood}, золото +{owner.battle.LastReport.Gold}."));
            }

            private void ShowFieldWords()
            {
                owner.mapPanel = MapPanel.FieldWords;
                var text = owner.battle.FieldWords.Count == 0 ? "На поле пока нет слов."
                    : string.Join("\n\n", owner.battle.FieldWords.Select(field => field.Word.word + " — "
                        + string.Join(" · ", field.Effects.Select(effect => effect.label))).Distinct());
                ShowTextModal("Слова на поле", text);
            }

            private void ShowTextModal(string title, string text)
            {
                HideExpanded(false);
                RemoveBindingsWithin(overlay);
                overlay.Clear();
                overlay.style.display = DisplayStyle.Flex;
                overlay.pickingMode = PickingMode.Position;
                modalIsLetterShop = false;
                var panel = AddPanel(overlay, "information-card", (Color)new Color32(232, 225, 201, 255));
                modalRoot = panel;
                float width = Mathf.Min(layout.Width - 24, 560);
                float height = Mathf.Min(layout.Height - 44, 440);
                SetRect(panel, new Rect((layout.Width - width) / 2, (layout.Height - height) / 2, width, height));
                var heading = Label(panel, "info-heading", title, 21, Ink, true);
                SetRect(heading, new Rect(14, 12, width - 72, 32));
                var close = AddButton(panel, "info-close", "×", HideOverlay, PanelLight, Paper);
                SetRect(close, new Rect(width - 48, 8, 38, 34));
                var body = new ScrollView(ScrollViewMode.Vertical);
                SetRect(body, new Rect(14, 54, width - 28, height - 68));
                panel.Add(body);
                var paragraph = new Label(text) { pickingMode = PickingMode.Ignore };
                paragraph.style.color = Ink;
                paragraph.style.fontSize = 15;
                paragraph.style.whiteSpace = WhiteSpace.Normal;
                body.Add(paragraph);
            }

            private void HideOverlay()
            {
                bool hadExpandedCard = expandedCard != null;
                owner.mapPanel = MapPanel.None;
                RemoveBindingsWithin(overlay);
                overlay.Clear();
                overlay.style.display = DisplayStyle.None;
                overlay.pickingMode = PickingMode.Ignore;
                expandedCard = null;
                expandedMatch = null;
                modalRoot = null;
                modalIsLetterShop = false;
                if (hadExpandedCard && owner.battle != null)
                    RenderCardsAndTiles();
            }

            private void ShowLetterShop()
            {
                if (owner.battle.Phase != Phase.Preparation) return;
                RemoveBindingsWithin(overlay);
                overlay.Clear();
                overlay.style.display = DisplayStyle.Flex;
                overlay.pickingMode = PickingMode.Position;
                modalIsLetterShop = true;
                float width = Mathf.Min(layout.Width - 20, 560);
                float height = Mathf.Min(layout.Height - 28, 520);
                var panel = AddPanel(overlay, "letter-shop-card", (Color)new Color32(232, 225, 201, 255));
                modalRoot = panel;
                SetRect(panel, new Rect((layout.Width - width) / 2, (layout.Height - height) / 2, width, height));
                var title = Label(panel, "letter-shop-title", "Улучшение букв", 20, Ink, true);
                SetRect(title, new Rect(12, 8, width - 64, 34));
                var close = AddButton(panel, "letter-shop-close", "×", HideOverlay, PanelLight, Paper);
                SetRect(close, new Rect(width - 48, 7, 38, 34));
                var grid = new VisualElement { name = "letter-grid" };
                grid.style.position = Position.Absolute;
                grid.style.left = 8;
                grid.style.top = 52;
                grid.style.right = 8;
                grid.style.bottom = 10;
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                panel.Add(grid);
                float tile = Mathf.Clamp((width - 72) / 7f, 38, 56);
                foreach (var letter in owner.catalog.letters)
                {
                    char value = letter.letter[0];
                    int nextCost = owner.battle.UpgradeCost(value);
                    int level = owner.battle.LetterBonus(value);
                    var button = AddButton(grid, "upgrade-letter-" + value,
                        $"{value}\n{nextCost}◆\n+{level}", () => {
                            if (owner.battle.UpgradeLetter(value)) owner.SetNotice($"Буква {value} усилена.");
                            else owner.SetNotice("Не хватает золота.");
                            HideOverlay();
                            RenderHand();
                            RefreshCardCosts();
                        }, PanelLight, Paper);
                    button.style.position = Position.Relative;
                    button.style.width = tile;
                    button.style.height = tile;
                    button.style.marginRight = 3;
                    button.style.marginBottom = 3;
                }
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

            private void ConfirmExpandedCard()
            {
                var match = expandedMatch;
                int revision = owner.battle.HandRevision;
                owner.ConfirmMobileCard(match, readingIndex);
                if (owner.mobileActionMatch == match || owner.battle.HandRevision != revision)
                    HideExpanded(true);
            }

            public void Expand(HandWordMatch match)
            {
                var card = cardMatches.FirstOrDefault(entry => entry.Value.Key == match.Key).Key;
                if (card == null) return;
                expandedMatch = match;
                highlightedTiles.Clear();
                highlightedTiles.UnionWith(match.Tiles);
                foreach (var tile in match.Tiles)
                    if (tileViews.TryGetValue(tile, out var view))
                        view.style.backgroundColor = (Color)new Color32(242, 228, 185, 255);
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

            public IEnumerator RunPointerEventRegression()
            {
                yield return null;
                Require(pointerEventsEnabled && root.panel != null, "runtime UI Toolkit panel and pointer handlers are active");

                SetInputTestHand("ДОЗОР");
                foreach (char letter in "ДОЗОР") owner.battle.TypeLetter(letter);
                var watch = owner.catalog.Find("ДОЗОР");
                var towerCell = FindFreeTestCell();
                Require(owner.battle.Build(watch, watch.readings.First(reading => reading.IsBuilding), towerCell),
                    "test fixture tower can be built through the shared battle model");
                var tower = owner.battle.At(towerCell);
                owner.selected = tower;
                yield return null;

                TapButton("summary-button");
                Require(HasModal && owner.selected == tower, "summary opens while the building inspector remains selected");
                yield return null;
                TapButton("inspector-close");
                Require(HasModal && owner.selected == tower, "a modal blocks the inspector close button underneath it");
                SendTap(new Vector2(2, 2));
                Require(!HasModal && owner.selected == tower, "an actual click outside the modal dismisses only the modal");
                yield return null;
                TapButton("summary-button");
                Require(HasModal, "summary can be reopened after an outside dismissal");
                SendEscape();
                Require(!HasModal && owner.selected == tower, "Escape closes the modal without activating the inspector");
                yield return null;
                TapButton("summary-button");
                yield return null;
                TapButton("info-close");
                Require(!HasModal && owner.selected == tower, "the active modal owns its close button");
                yield return null;

                owner.selected = null;
                UpdateStateLabels();
                yield return null;
                TapButton("letter-upgrade");
                Require(HasModal && modalRoot != null && modalRoot.name == "letter-shop-card", "letter shop opens as the active modal");
                SendTap(new Vector2(2, layout.Height - 2));
                Require(!HasModal, "outside click dismisses the letter shop");
                yield return null;
                TapButton("letter-upgrade");
                Require(HasModal, "letter shop can be reopened after dismissal");
                SendEscape();
                Require(!HasModal, "Escape dismisses the reopened letter shop");
                yield return null;

                SetInputTestHand("КОТЛЕСАМИРКОТЛЕСАМИРКОТЛЕСАМИР");
                yield return null;
                Require(owner.battle.Hand.Count == 30 && tileViews.Count == 14, "a 30-tile hand keeps all 14 visible slots at the original tile size");
                Require(cardMatches.Count > 8, "long hand generates a scrollable word carousel");
                float oldOffset = cardsOffset;
                var firstCard = cardMatches.Keys.First();
                SendDrag(firstCard.worldBound.center, firstCard.worldBound.center + new Vector2(-32, 2));
                Require(cardsOffset > oldOffset && !HasModal, "a horizontal pointer gesture scrolls cards without opening one");
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "card scroll releases captured pointer on pointer-up");

                TapButton("hand-down");
                Require(visibleHandRow == 1 && tileViews.Count == 14
                    && owner.battle.Hand.Skip(14).Take(7).Any(tileViews.ContainsKey), "hand scroll exposes additional tile instances");
                yield return null;
                TapButton("hand-up");
                Require(visibleHandRow == 0, "hand scroll returns to the first row");
                yield return null;
                var beforeCancel = owner.battle.Hand.ToArray();
                var firstTile = tileViews[beforeCancel[0]].worldBound.center;
                var sixthTile = tileViews[beforeCancel[6]].worldBound.center;
                SendDown(firstTile);
                Require(lastPointerId >= 0 && root.HasPointerCapture(lastPointerId),
                    $"tile gesture captures its pointer (point={firstTile}, kind={pointerKind}, id={lastPointerId})");
                SendMove(sixthTile);
                SendCancel(sixthTile);
                Require((lastPointerId < 0 || !root.HasPointerCapture(lastPointerId))
                    && owner.battle.Hand.SequenceEqual(beforeCancel), "pointer cancellation releases capture without reordering or consuming tiles");

                SendDrag(firstTile, sixthTile);
                Require(!owner.battle.Hand.SequenceEqual(beforeCancel)
                    && owner.battle.Hand.Count == beforeCancel.Length
                    && owner.battle.Hand.Distinct().Count() == beforeCancel.Length,
                    "pointer drag reorders distinct tile instances exactly once");
                yield return null;
                yield return null;
                TapButton("undo-reorder");
                Require(owner.battle.Hand.SequenceEqual(beforeCancel), "UI undo restores the exact tile sequence");

                SetInputTestHand("КОТЛЕСАМИР");
                yield return null;
                TapWordCard("КОТ");
                Require(HasModal && expandedCard != null, "pointer tap opens the card through the UI Toolkit event route");
                while (expanding) yield return null;
                yield return null;
                TapButton("detail-close");
                Require(!HasModal, "expanded card closes through its own active close button");
                yield return null;
                TapWordCard("КОТ");
                Require(HasModal, "closed card can be opened again");
                SendEscape();
                Require(!HasModal, "Escape closes the repeated card opening");
                yield return null;

                SetInputTestHand("МОСТ");
                yield return null;
                int oldStructureCount = owner.battle.Structures.Count;
                int oldTileCount = owner.battle.Hand.Count;
                var bridgeCell = FindFreeTestCell();
                DragWordCard("МОСТ", owner.CellToPanel(bridgeCell));
                Require(owner.battle.Structures.Count == oldStructureCount + 1
                    && owner.battle.Hand.Count == oldTileCount - 4 && owner.battle.At(bridgeCell)?.Name == "МОСТ",
                    "dragging a noun card onto the map builds once and consumes its exact tiles");
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "map drop releases pointer after leaving the source card");
                yield return null;

                SetInputTestHand("СТРЕЛЯЮЩАЯ");
                yield return null;
                var modMatch = FindMatch("СТРЕЛЯЮЩАЯ");
                var modCard = PositionTestCard(modMatch);
                yield return null;
                SendDrag(modCard.worldBound.center, owner.CellToPanel(towerCell));
                Require(owner.mobileModTarget == tower && owner.intent == Intent.ModSlot, "dragging a modifier onto a compatible tower opens its slot choices");
                yield return null;
                string slotName = FindButton("pending-mod-slot-0").name;
                TapButton(slotName);
                Require(tower.Mods.Any(mod => mod != null) && owner.battle.Hand.Count == 0,
                    "a pointer click applies the modifier once through the existing battle simulation");
                yield return null;

                SetInputTestHand("ВЗРЫВАЯ");
                yield return null;
                var spellMatch = FindMatch("ВЗРЫВАЯ");
                var spellCard = PositionTestCard(spellMatch);
                yield return null;
                Vector2 spellCardCenter = spellCard.worldBound.center;
                Vector2 reservePoint = FindButton("spell-reserve").worldBound.center;
                Require(!float.IsNaN(spellCardCenter.x) && !float.IsNaN(spellCardCenter.y)
                    && !float.IsInfinity(spellCardCenter.x) && !float.IsInfinity(spellCardCenter.y)
                    && !float.IsNaN(reservePoint.x) && !float.IsNaN(reservePoint.y)
                    && !float.IsInfinity(reservePoint.x) && !float.IsInfinity(reservePoint.y),
                    $"spell card and reserve have finite input bounds (card={spellCardCenter}, reserve={reservePoint})");
                SendDrag(spellCardCenter, reservePoint);
                Require(owner.battle.Spells.Count == 1 && owner.battle.Hand.Count == 0,
                    "dragging a spell card into the reserve consumes it once");
                yield return null;
                TapButton("wave-button");
                Require(owner.battle.Phase == Phase.Wave, "the pointer action starts the combat phase");
                for (int index = 0; index < 180 && owner.battle.Enemies.Count == 0 && owner.battle.Phase == Phase.Wave; index++)
                    owner.battle.Tick(Battle.StepSeconds);
                for (int layoutFrame = 0; layoutFrame < 3; layoutFrame++) yield return null;
                Require(owner.battle.Enemies.Count > 0 && spellCards.Count == 1, "combat renders the saved spell and an enemy target");
                var spellEntry = spellCards.First();
                var target = owner.battle.Enemies.First().Cell;
                Require(!float.IsNaN(spellEntry.Key.worldBound.width) && spellEntry.Key.worldBound.width > 0,
                    "combat spell card receives finite bounds from the current dock layout");
                SendDrag(spellEntry.Key.worldBound.center, owner.CellToPanel(target));
                Require(owner.battle.Spells.Count == 0, "dragging a reserved spell to a target casts it through the battle model");
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "spell cast releases pointer after leaving the source card");

                Debug.Log("ZASTAVA UI EVENTS: PASS modal ownership/outside/Escape/reopen; pointer capture/up/cancel; card tap/drag/reserve; hand reorder/undo/scroll/30 tiles; modifier; spell cast; no duplicate action.");
                Application.Quit();
            }

            private void SetInputTestHand(string letters)
            {
                if (letters.Any(letter => !owner.catalog.IsLetter(letter)))
                    throw new InvalidOperationException("UI event fixture contains an unknown letter.");
                owner.battle.Hand.Clear();
                owner.battle.Draft.Clear();
                owner.battle.Hand.AddRange(letters.Select(letter => new Tile(letter)));
                owner.activeWord = null;
                owner.mobileActionMatch = null;
                owner.mobileModTarget = null;
                owner.intent = Intent.None;
                owner.selected = null;
                visibleHandRow = 0;
                cardsOffset = 0;
                handRevision = -1;
                RefreshWordsAndTiles();
            }

            private Vector2Int FindFreeTestCell()
            {
                for (int y = 0; y < Battle.Height; y++)
                    for (int x = 0; x < Battle.Width; x++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (owner.battle.CanPlace(cell)) return cell;
                    }
                throw new InvalidOperationException("UI event fixture has no free cell.");
            }

            private HandWordMatch FindMatch(string word) => matches.FirstOrDefault(match => match.Word.word == word)
                ?? throw new InvalidOperationException("UI event fixture did not recognize " + word + ".");

            private VisualElement PositionTestCard(HandWordMatch match)
            {
                var card = cardMatches.FirstOrDefault(entry => entry.Value == match).Key;
                if (card == null) throw new InvalidOperationException("UI event fixture has no card for " + match.Word.word + ".");
                int index = matches.FindIndex(entry => entry.Key == match.Key);
                float viewport = Mathf.Min(layout.Width, 720);
                cardsOffset = Mathf.Clamp(index * BattleLayout.MobileCardPitch, 0,
                    MobileUiGeometry.HorizontalScrollMax(matches.Count, viewport, BattleLayout.MobileCardPitch));
                PositionCards(layout, viewport, (layout.Width - viewport) / 2);
                return card;
            }

            private void TapWordCard(string word)
            {
                var card = PositionTestCard(FindMatch(word));
                SendTap(card.worldBound.center);
            }

            private void DragWordCard(string word, Vector2 destination)
            {
                var card = PositionTestCard(FindMatch(word));
                SendDrag(card.worldBound.center, destination);
            }

            private void TapButton(string name)
            {
                var button = buttons.FirstOrDefault(element => element.name == name && IsVisibleInHierarchy(element));
                if (button == null) throw new InvalidOperationException("UI event regression cannot find active button " + name + ".");
                SendTap(button.worldBound.center);
            }

            private void SendTap(Vector2 point)
            {
                SendDown(point);
                Require(lastPointerId >= 0 && root.HasPointerCapture(lastPointerId),
                    $"pointer down acquires UI Toolkit capture (point={point}, kind={pointerKind}, button={pressedElement?.name}, id={lastPointerId})");
                SendUp(point);
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "pointer up releases UI Toolkit capture");
            }

            private void SendDrag(Vector2 from, Vector2 to)
            {
                SendDown(from);
                Require(lastPointerId >= 0 && root.HasPointerCapture(lastPointerId),
                    $"drag acquires UI Toolkit capture (from={from}, kind={pointerKind}, match={pressedMatch?.Word.word}, modal={modalRoot?.name}, inspector={owner.selected?.Name})");
                SendMove(to);
                SendUp(to);
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "drag releases UI Toolkit capture");
            }

            private void SendDown(Vector2 point)
            {
                using (var evt = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0, clickCount = 1 }))
                    root.SendEvent(evt);
            }

            private void SendMove(Vector2 point)
            {
                using (var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = point, button = 0 }))
                    root.SendEvent(evt);
            }

            private void SendUp(Vector2 point)
            {
                using (var evt = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = point, button = 0, clickCount = 1 }))
                    root.SendEvent(evt);
            }

            private void SendCancel(Vector2 point)
            {
                using (var source = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = point, button = 0 }))
                using (var evt = PointerCancelEvent.GetPooled(source))
                    root.SendEvent(evt);
            }

            private void SendEscape()
            {
                using (var evt = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None))
                    root.SendEvent(evt);
            }

            private static void Require(bool condition, string assertion)
            {
                if (!condition)
                    throw new InvalidOperationException("UI Toolkit event regression failed: " + assertion);
            }

            public string DescribeForCapture() =>
                $"panel={root.panel != null}, settings={settings != null}, display={root.resolvedStyle.display}, "
                + $"screen={Screen.width}x{Screen.height}, root={root.layout}/{root.worldBound}/{root.resolvedStyle.width}x{root.resolvedStyle.height}, "
                + $"panelRoot={root.panel?.visualTree.layout}/{root.panel?.visualTree.worldBound}, content={contentRoot.layout}/{contentRoot.worldBound}, header={header.worldBound}/{header.resolvedStyle.display}, "
                + $"cards={cardsRegion.worldBound}/{cardsRegion.resolvedStyle.display}, dock={dock.worldBound}/{dock.resolvedStyle.display}";

            private Rect ToRootLocal(Rect panelRect)
            {
                Vector2 topLeft = contentRoot.WorldToLocal(panelRect.position);
                Vector2 bottomRight = contentRoot.WorldToLocal(panelRect.position + panelRect.size);
                return Rect.MinMaxRect(topLeft.x, topLeft.y, bottomRight.x, bottomRight.y);
            }

            private void HideExpanded(bool animate)
            {
                if (expandedCard == null)
                {
                    if (!modalIsLetterShop)
                        overlay.style.display = DisplayStyle.None;
                    modalRoot = null;
                    return;
                }
                RemoveBindingsWithin(expandedCard);
                expandedCard.RemoveFromHierarchy();
                expandedCard = null;
                expandedMatch = null;
                highlightedTiles.Clear();
                foreach (var view in tileViews.Values)
                    view.style.backgroundColor = (Color)new Color32(221, 216, 198, 255);
                expanding = false;
                overlay.style.display = DisplayStyle.None;
                overlay.pickingMode = PickingMode.Ignore;
                overlay.Clear();
                modalRoot = null;
                RenderCardsAndTiles();
            }

            private void TickAnimation()
            {
                if (expanding && expandedCard != null)
                {
                    float amount = Mathf.Clamp01((Time.unscaledTime - animationStart) / 0.22f);
                    amount = amount * amount * (3 - 2 * amount);
                    var rect = new Rect(Mathf.Lerp(expandedFrom.x, animationTo.x, amount),
                        Mathf.Lerp(expandedFrom.y, animationTo.y, amount),
                        Mathf.Lerp(expandedFrom.width, animationTo.width, amount),
                        Mathf.Lerp(expandedFrom.height, animationTo.height, amount));
                    SetRect(expandedCard, rect);
                    if (amount >= 1) expanding = false;
                }
                foreach (var fly in flyingTiles.ToArray())
                {
                    float amount = Mathf.Clamp01((Time.unscaledTime - fly.Started) / 0.32f);
                    amount = amount * amount * (3 - 2 * amount);
                    Vector2 point = Vector2.Lerp(fly.From, fly.To, amount);
                    fly.Element.style.left = point.x - fly.Element.resolvedStyle.width / 2;
                    fly.Element.style.top = point.y - fly.Element.resolvedStyle.height / 2;
                    fly.Element.style.opacity = 1 - amount * 0.25f;
                    if (amount >= 1)
                    {
                        fly.Element.RemoveFromHierarchy();
                        flyingTiles.Remove(fly);
                    }
                }
            }

            public void AnimateWord(HandWordMatch match, Vector2Int destination)
            {
                foreach (var tile in match.Tiles)
                {
                    if (!tileViews.TryGetValue(tile, out var view)) continue;
                    Rect bounds = ToRootLocal(view.worldBound);
                    var flyer = new VisualElement { name = "flying-letter", pickingMode = PickingMode.Ignore };
                    flyer.style.position = Position.Absolute;
                    flyer.style.width = Mathf.Max(25, bounds.width);
                    flyer.style.height = Mathf.Max(25, bounds.height);
                    flyer.style.backgroundColor = (Color)new Color32(221, 216, 198, 255);
                    flyer.style.borderTopLeftRadius = 8;
                    flyer.style.borderTopRightRadius = 8;
                    flyer.style.borderBottomLeftRadius = 8;
                    flyer.style.borderBottomRightRadius = 8;
                    var glyph = Label(flyer, "fly-letter", tile.Letter.ToString(), 20, Ink, true);
                    glyph.style.position = Position.Absolute;
                    glyph.style.left = 0;
                    glyph.style.right = 0;
                    glyph.style.top = 0;
                    glyph.style.bottom = 0;
                    contentRoot.Add(flyer);
                    Vector2 from = bounds.center;
                    Vector2 cell = owner.CellToPanel(destination);
                    var startOffset = contentRoot.worldBound.position;
                    Vector2 to = cell - startOffset;
                    flyingTiles.Add(new FlyingTile { Element = flyer, From = from, To = to, Started = Time.unscaledTime });
                }
            }

            private void TickPointer()
            {
                if (pointerEventsEnabled) return;
                if (Input.touchCount > 0)
                {
                    var touch = Input.GetTouch(0);
                    var point = PanelPoint(touch.position);
                    if (touch.phase == TouchPhase.Began) BeginPointer(point);
                    else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary) MovePointer(point);
                    else if (touch.phase == TouchPhase.Ended)
                    {
                        MovePointer(point);
                        EndPointer(point);
                    }
                    else if (touch.phase == TouchPhase.Canceled)
                        CancelPointer();
                    return;
                }
                var mouse = PanelPoint(Input.mousePosition);
                if (Input.GetMouseButtonDown(0)) BeginPointer(mouse);
                if (Input.GetMouseButton(0)) MovePointer(mouse);
                if (Input.GetMouseButtonUp(0))
                {
                    MovePointer(mouse);
                    EndPointer(mouse);
                }
            }

            private Vector2 PanelPoint(Vector2 bottomLeft) => ScreenToPanel(
                new Vector2(bottomLeft.x, Screen.height - bottomLeft.y));

            private void BeginPointer(Vector2 point)
            {
                pointerHeld = true;
                pointerCapturedByUi = false;
                modalPointerActive = false;
                modalPointerStartedInside = false;
                moved = false;
                pressPoint = lastPoint = point;
                pressedElement = null;
                pressedTile = null;
                pressedMatch = null;
                pressedSpell = null;
                pointerKind = PointerKind.None;
                pressedButtonScope = null;
                if (HasModal)
                {
                    modalPointerActive = true;
                    modalPointerStartedInside = IsModalContentPoint(point);
                    pressedButtonScope = modalRoot;
                    pressedElement = FindButtonAt(point, modalRoot);
                    pointerKind = PointerKind.Button;
                    pointerCapturedByUi = true;
                    return;
                }
                if (owner.selected != null && IsPointVisibleWithin(inspector, point))
                {
                    pressedButtonScope = inspector;
                    pressedElement = FindButtonAt(point, inspector);
                    pointerKind = PointerKind.Button;
                    pointerCapturedByUi = true;
                    return;
                }
                pressedButtonScope = contentRoot;
                pressedElement = FindButtonAt(point, contentRoot);
                if (pressedElement != null)
                {
                    pointerKind = PointerKind.Button;
                    pointerCapturedByUi = true;
                    return;
                }
                foreach (var entry in cardMatches.Reverse())
                {
                    if (!IsPointVisibleWithin(entry.Key, point)) continue;
                    pressedElement = entry.Key;
                    pressedMatch = entry.Value;
                    pointerKind = PointerKind.Card;
                    pointerCapturedByUi = true;
                    return;
                }
                foreach (var entry in spellCards.Reverse())
                {
                    if (!IsPointVisibleWithin(entry.Key, point)) continue;
                    pressedElement = entry.Key;
                    pressedSpell = entry.Value;
                    pointerKind = PointerKind.Spell;
                    pointerCapturedByUi = true;
                    return;
                }
                if (IsVisibleInHierarchy(cardsRegion) && cardsRegion.worldBound.Contains(point))
                {
                    pointerKind = PointerKind.CardScroll;
                    pointerCapturedByUi = true;
                    return;
                }
                foreach (var entry in tileViews)
                {
                    if (!IsPointVisibleWithin(entry.Value, point)) continue;
                    pressedElement = entry.Value;
                    pressedTile = entry.Key;
                    pointerKind = PointerKind.Tile;
                    pointerCapturedByUi = true;
                    return;
                }
                if (IsVisibleInHierarchy(handViewport) && handViewport.worldBound.Contains(point))
                {
                    pointerKind = PointerKind.HandScroll;
                    pointerCapturedByUi = true;
                }
            }

            private VisualElement FindButtonAt(Vector2 point, VisualElement scope)
            {
                if (scope == null) return null;
                for (int index = buttons.Count - 1; index >= 0; index--)
                    if (IsWithin(buttons[index], scope) && IsPointVisibleWithin(buttons[index], point))
                        return buttons[index];
                return null;
            }

            private static Rect VisibleWorldBound(VisualElement element)
            {
                Rect bounds = element.worldBound;
                for (var parent = element.parent; parent != null; parent = parent.parent)
                {
                    if (parent.style.overflow.value != Overflow.Hidden)
                        continue;
                    bounds = MobileUiGeometry.Intersect(bounds, parent.worldBound);
                }
                return bounds;
            }

            private static bool IsPointVisibleWithin(VisualElement element, Vector2 point) =>
                IsVisibleInHierarchy(element) && VisibleWorldBound(element).Contains(point);

            private static bool IsVisibleInHierarchy(VisualElement element)
            {
                if (element == null || element.panel == null)
                    return false;
                for (var current = element; current != null; current = current.parent)
                    if (current.resolvedStyle.display == DisplayStyle.None
                        || current.resolvedStyle.visibility != Visibility.Visible)
                        return false;
                return true;
            }

            private void MovePointer(Vector2 point)
            {
                if (!pointerHeld) return;
                Vector2 delta = point - lastPoint;
                if (Vector2.Distance(pressPoint, point) > 9)
                    moved = true;
                if (pointerKind == PointerKind.Card && moved)
                {
                    if (Mathf.Abs(point.x - pressPoint.x) > Mathf.Abs(point.y - pressPoint.y) && cardsRegion.worldBound.Contains(point))
                    {
                        pointerKind = PointerKind.CardScroll;
                        owner.mobileDragMatch = null;
                        owner.mobileHoveredCell = null;
                        Highlight(null);
                    }
                    else
                    {
                        owner.mobileDragMatch = pressedMatch;
                        Highlight(pressedMatch);
                        ShowGhost(pressedMatch?.Word.word ?? "");
                        owner.UpdateMobileDropPreview(point);
                    }
                }
                if (pointerKind == PointerKind.Spell && moved)
                    ShowGhost(pressedSpell?.Word.word ?? "");
                if (pointerKind == PointerKind.Tile && moved)
                    ShowGhost(pressedTile?.Letter.ToString() ?? "");
                if (pointerKind == PointerKind.CardScroll)
                {
                    cardsOffset = Mathf.Max(0, cardsOffset - delta.x);
                    PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
                }
                if (dragGhost.style.display == DisplayStyle.Flex)
                {
                    Vector2 local = ToRootLocal(new Rect(point.x, point.y, 0, 0)).position;
                    float size = Mathf.Clamp(layout.TileSize + 2, 38, 55);
                    dragGhost.style.left = local.x - size / 2;
                    dragGhost.style.top = local.y - size / 2;
                    dragGhost.style.width = size;
                    dragGhost.style.height = size;
                    dragGhost.style.color = Ink;
                }
                lastPoint = point;
            }

            private void ShowGhost(string text)
            {
                if (dragGhost.style.display == DisplayStyle.Flex) return;
                dragGhost.Clear();
                Label(dragGhost, "drag-ghost-label", text, 18, Ink, true);
                dragGhost.style.display = DisplayStyle.Flex;
            }

            private void Highlight(HandWordMatch match)
            {
                highlightedTiles.Clear();
                if (match != null) highlightedTiles.UnionWith(match.Tiles);
                foreach (var entry in tileViews)
                    entry.Value.style.backgroundColor = highlightedTiles.Contains(entry.Key)
                        ? (Color)new Color32(242, 228, 185, 255) : (Color)new Color32(221, 216, 198, 255);
            }

            private void EndPointer(Vector2 point)
            {
                if (!pointerHeld) return;
                pointerHeld = false;
                if (pointerCapturedByUi)
                    suppressWorldClickFrame = Time.frameCount;
                dragGhost.style.display = DisplayStyle.None;
                if (modalPointerActive)
                {
                    if (!moved && !modalPointerStartedInside && !IsModalContentPoint(point))
                        CloseModal();
                    else if (pressedElement != null && FindButtonAt(point, modalRoot) == pressedElement
                        && actions.TryGetValue(pressedElement, out var modalAction))
                        modalAction?.Invoke();
                    ResetPointerState();
                    return;
                }
                if (pointerKind == PointerKind.Button && pressedElement != null)
                {
                    if (FindButtonAt(point, pressedButtonScope) == pressedElement
                        && actions.TryGetValue(pressedElement, out var action))
                        action?.Invoke();
                }
                else if (pointerKind == PointerKind.Tile && moved && pressedTile != null && handViewport.worldBound.Contains(point))
                {
                    int target = FindNearestTileIndex(point);
                    int from = owner.battle.Hand.IndexOf(pressedTile);
                    if (from >= 0 && target >= 0 && owner.battle.ReorderHandTile(from, target))
                        owner.SetNotice("Плитки переставлены. Действие можно отменить.");
                }
                else if (pointerKind == PointerKind.Card && pressedMatch != null)
                {
                    if (!moved)
                        Expand(pressedMatch);
                    else if (owner.IsPointInMap(point))
                        owner.DropMobileCard(pressedMatch, point);
                    else if (owner.IsPointInSpellReserve(point))
                        owner.DropMobileCardToReserve(pressedMatch);
                }
                else if (pointerKind == PointerKind.Spell && pressedSpell != null)
                {
                    if (moved && owner.IsPointInMap(point))
                        owner.CastMobileSpell(pressedSpell, point);
                    else if (!moved)
                        owner.ArmMobileSpell(pressedSpell);
                }
                ResetPointerState();
            }

            private bool IsModalContentPoint(Vector2 point) => modalRoot != null
                && IsPointVisibleWithin(modalRoot, point);

            private void ResetPointerState()
            {
                pointerKind = PointerKind.None;
                pointerCapturedByUi = false;
                modalPointerActive = false;
                modalPointerStartedInside = false;
                pressedButtonScope = null;
                owner.mobileDragMatch = null;
                owner.mobileHoveredCell = null;
                if (expandedMatch == null) Highlight(null);
                pressedElement = null;
                pressedTile = null;
                pressedMatch = null;
                pressedSpell = null;
            }

            private void CancelPointer()
            {
                if (!pointerHeld) return;
                pointerHeld = false;
                if (pointerCapturedByUi)
                    suppressWorldClickFrame = Time.frameCount;
                dragGhost.style.display = DisplayStyle.None;
                ResetPointerState();
            }

            private int FindNearestTileIndex(Vector2 point)
            {
                if (tileViews.Count == 0) return -1;
                Tile best = null;
                float distance = float.MaxValue;
                foreach (var entry in tileViews)
                {
                    float current = Vector2.Distance(entry.Value.worldBound.center, point);
                    if (current < distance)
                    {
                        distance = current;
                        best = entry.Key;
                    }
                }
                return best == null ? -1 : owner.battle.Hand.IndexOf(best);
            }

            private void ScrollHand(int direction)
            {
                int rows = Mathf.Max(2, (owner.battle.Hand.Count + 6) / 7);
                visibleHandRow = Mathf.Clamp(visibleHandRow + direction, 0, rows - 2);
                RenderHand();
            }

            public void ShowModSlots()
            {
                UpdateStateLabels();
            }
        }

        private void InitializeMobileUi()
        {
            mobileHud = new MobileHud(this);
        }

        private void UpdateMobileHud(Rect safe)
        {
            if (mobileHud == null || battle == null || legacyUi || menu || restartPrompt || battle.Finished)
            {
                mobileHud?.Show(false);
                return;
            }
            float uiScale = SystemInfo.deviceType == DeviceType.Handheld && Screen.dpi > 0
                ? Mathf.Clamp(Screen.dpi / 160f, 0.75f, 1.5f) : 1f;
            layout = new BattleLayout(safe.width, safe.height, battle.Phase == Phase.Wave, true, uiScale);
            mobileHud.Show(true);
            mobileHud.Tick(layout, safe);
        }

        private Vector2 CellToPanel(Vector2Int cell)
        {
            Rect safe = Screen.safeArea;
            float scale = layout.Scale;
            float step = layout.Board.width / Battle.Width;
            Vector2 screenTopLeft = new Vector2(safe.x + (layout.Board.x + (cell.x + 0.5f) * step) * scale,
                Screen.height - safe.yMax + (layout.Board.y + (cell.y + 0.5f) * step) * scale);
            return mobileHud == null ? screenTopLeft : mobileHud.ScreenToPanel(screenTopLeft);
        }

        private bool IsPointInMap(Vector2 panelPoint) => mobileHud != null && mobileHud.IsMapPoint(panelPoint);

        private bool IsPointInSpellReserve(Vector2 panelPoint) => mobileHud != null && mobileHud.IsSpellReservePoint(panelPoint);

        private bool TryGetCellAtPanelPoint(Vector2 panelPoint, out Vector2Int cell)
        {
            Vector2 local = mobileHud == null ? Vector2.zero : mobileHud.PanelToRoot(panelPoint);
            float step = layout.Board.width / Battle.Width;
            Vector2 inBoard = local - layout.Board.position;
            cell = new Vector2Int(Mathf.FloorToInt(inBoard.x / step), Mathf.FloorToInt(inBoard.y / step));
            return layout.BoardViewport.Contains(local) && layout.Board.Contains(local) && battle.ContainsCell(cell);
        }

        private void UpdateMobileDropPreview(Vector2 panelPoint)
        {
            mobileHoveredCell = mobileDragMatch != null && mobileDragMatch.Word.readings.Length == 1
                && mobileDragMatch.Word.readings[0].IsBuilding
                && TryGetCellAtPanelPoint(panelPoint, out var cell) && battle.CanPlace(cell) ? cell : (Vector2Int?)null;
        }

        private void DropMobileCard(HandWordMatch match, Vector2 panelPoint)
        {
            if (battle == null || match == null || match.Word.readings.Length != 1)
            {
                mobileHud?.Expand(match);
                return;
            }
            var reading = match.Word.readings[0];
            mobileActionMatch = match;
            activeWord = match.Word;
            readingIndex = 0;
            selected = null;
            if (reading.IsBuilding)
            {
                intent = Intent.Place;
                if (TryGetCellAtPanelPoint(panelPoint, out var cell)) ClickCell(cell);
                return;
            }
            if (reading.IsMod)
            {
                intent = Intent.ModTarget;
                if (TryGetCellAtPanelPoint(panelPoint, out var cell)) ClickCell(cell);
                return;
            }
            mobileActionMatch = null;
            intent = Intent.None;
            SetNotice("Перетащи карту в область «Запас», чтобы сохранить заклинание.");
        }

        private void DropMobileCardToReserve(HandWordMatch match)
        {
            if (match == null || match.Word.readings.Length != 1)
            {
                mobileHud?.Expand(match);
                return;
            }
            var reading = match.Word.readings[0];
            if (reading.IsBuilding || reading.IsMod)
            {
                SetNotice("В запас помещаются только заклинания.");
                return;
            }
            if (battle.SaveSpellFromHand(match, reading))
                SetNotice("Заклинание помещено в запас.");
            else
                SetNotice("Запас заклинаний заполнен.");
        }

        private void ConfirmMobileCard(HandWordMatch match, int readingIndex)
        {
            if (battle == null || match == null || readingIndex < 0 || readingIndex >= match.Word.readings.Length)
                return;
            this.readingIndex = readingIndex;
            activeWord = match.Word;
            mobileActionMatch = match;
            selected = null;
            var reading = match.Word.readings[readingIndex];
            if (reading.IsBuilding)
            {
                intent = Intent.Place;
                SetNotice("Выбери допустимую клетку на карте.");
            }
            else if (reading.IsMod)
            {
                intent = Intent.ModTarget;
                SetNotice("Выбери подходящую постройку.");
            }
            else
            {
                if (battle.SaveSpellFromHand(match, reading))
                {
                    mobileActionMatch = null;
                    activeWord = null;
                    intent = Intent.None;
                    SetNotice("Заклинание помещено в запас.");
                }
                else
                {
                    mobileActionMatch = null;
                    activeWord = null;
                    intent = Intent.None;
                    SetNotice("Запас заклинаний заполнен.");
                }
            }
        }

        private void CastMobileSpell(PlayedWord spell, Vector2 point)
        {
            if (spell == null || !TryGetCellAtPanelPoint(point, out var cell)) return;
            if (battle.Cast(spell, cell))
            {
                SetNotice("Заклинание · " + spell.Word.word);
                CancelIntent();
            }
            else
                SetNotice("На клетке нет подходящей цели.");
        }

        private void ArmMobileSpell(PlayedWord spell)
        {
            if (armedSpell == spell)
                CancelIntent();
            else
            {
                selected = null;
                armedSpell = spell;
                intent = Intent.Cast;
                SetNotice("Коснись клетки цели.");
            }
        }

        private void ApplyMobileModSlot(int slot)
        {
            if (mobileActionMatch == null || mobileModTarget == null) return;
            if (battle.InstallModFromHand(mobileActionMatch, ActiveReading, mobileModTarget, slot))
            {
                selected = mobileModTarget;
                SetNotice("Модификатор установлен.");
                mobileActionMatch = null;
                mobileModTarget = null;
                activeWord = null;
                intent = Intent.None;
            }
            else
                SetNotice("Этот слот нельзя заменить данным модификатором.");
        }

        private void CancelMobileAction()
        {
            mobileActionMatch = null;
            mobileModTarget = null;
            activeWord = null;
            intent = Intent.None;
            armedSpell = null;
            selected = null;
            mobileHoveredCell = null;
            SetNotice("Действие отменено. Плитки остались в руке.");
        }
    }

    internal static class MobileUiGeometry
    {
        public static string LetterBaseCostText(int basePrice) => basePrice + "◆";
        public static string LetterUpgradeText(int upgradeBonus) => "+" + upgradeBonus;

        public static float HorizontalScrollMax(int itemCount, float viewportWidth, float pitch) =>
            Mathf.Max(0, itemCount * pitch + 32 - viewportWidth);

        public static Rect Intersect(Rect bounds, Rect clip)
        {
            float xMin = Mathf.Max(bounds.xMin, clip.xMin);
            float yMin = Mathf.Max(bounds.yMin, clip.yMin);
            float xMax = Mathf.Min(bounds.xMax, clip.xMax);
            float yMax = Mathf.Min(bounds.yMax, clip.yMax);
            return Rect.MinMaxRect(xMin, yMin, Mathf.Max(xMin, xMax), Mathf.Max(yMin, yMax));
        }

        public static bool ContainsVisiblePoint(Rect bounds, Rect clip, Vector2 point) =>
            Intersect(bounds, clip).Contains(point);
    }

    internal static class MobileGrammarText
    {
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["NOUN"] = "существительное", ["ADJF"] = "полное прилагательное", ["ADJS"] = "краткое прилагательное",
            ["GRND"] = "деепричастие", ["VERB"] = "глагол", ["INFN"] = "неопределённая форма глагола",
            ["PRTF"] = "полное причастие", ["PRTS"] = "краткое причастие", ["Anum"] = "числительное",
            ["Apro"] = "местоименное прилагательное", ["Abbr"] = "сокращение", ["Qual"] = "качественное",
            ["Poss"] = "притяжательное", ["anim"] = "одушевлённое", ["inan"] = "неодушевлённое",
            ["masc"] = "мужской род", ["femn"] = "женский род", ["neut"] = "средний род", ["ms-f"] = "общий род",
            ["sing"] = "единственное число", ["plur"] = "множественное число", ["nomn"] = "именительный падеж",
            ["gent"] = "родительный падеж", ["datv"] = "дательный падеж", ["accs"] = "винительный падеж",
            ["ablt"] = "творительный падеж", ["loct"] = "предложный падеж", ["voct"] = "звательный падеж",
            ["perf"] = "совершенный вид", ["impf"] = "несовершенный вид", ["tran"] = "переходный глагол",
            ["intr"] = "непереходный глагол", ["actv"] = "действительный залог", ["pssv"] = "страдательный залог",
            ["pres"] = "настоящее время", ["past"] = "прошедшее время", ["futr"] = "будущее время",
            ["1per"] = "1-е лицо", ["2per"] = "2-е лицо", ["3per"] = "3-е лицо",
            ["indc"] = "изъявительное наклонение", ["impr"] = "повелительное наклонение", ["incl"] = "побудительная форма",
            ["excl"] = "восклицательная форма", ["Impe"] = "безличная форма", ["Impx"] = "безличная форма",
            ["Fimp"] = "безличная форма", ["Fixd"] = "несклоняемое", ["Pltm"] = "только множественное число",
            ["Sgtm"] = "только единственное число", ["Slng"] = "разговорное", ["Arch"] = "устаревшее",
            ["Infr"] = "просторечное", ["Hypo"] = "уменьшительное", ["Supr"] = "превосходная степень",
            ["Subx"] = "употребляется как существительное", ["Adjx"] = "употребляется как прилагательное",
            ["GNdr"] = "род не указан", ["Inmx"] = "неизменяемое", ["Litr"] = "буквальное",
            ["V-be"] = "", ["V-en"] = "", ["V-ie"] = "", ["V-sh"] = ""
        };

        public static string Format(string tags) => string.Join(", ", tags.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(tag => Labels.TryGetValue(tag, out var label) ? label : "")
            .Where(label => !string.IsNullOrEmpty(label)).Distinct());
    }
}

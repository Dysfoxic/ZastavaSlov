using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private Structure mobileBuildingDrag;

        private sealed partial class MobileHud
        {
            private enum PointerKind { None, Button, Tile, Card, CardScroll, HandScroll, Spell, ExpandedCard, ExpandedScroll, Building, ModalOutside, ModalScroll, DropZone }
            private sealed class FlyingTile
            {
                public VisualElement Element;
                public Vector2 From, To;
                public float Started;
            }
            private sealed class RuneMotion
            {
                public Vector2 From, To;
                public float Started;
            }

            private readonly PrototypeView owner;
            private readonly UIDocument document;
            private readonly PanelSettings settings;
            private readonly MobileUiAudio audio;
            private readonly string eventCaptureDirectory;
            private readonly VisualElement root, contentRoot, header, mapRegion, cardsRegion, cardsRow, dock, handViewport;
            private readonly VisualElement inspector, overlay, expandedCardLayer, letterShop;
            private readonly VisualElement dragGhost;
            private readonly Label woodLabel, goldLabel, waveLabel, handLabel, cardCountLabel, statusLabel;
            private readonly List<VisualElement> buttons = new List<VisualElement>();
            private readonly Dictionary<VisualElement, Action> actions = new Dictionary<VisualElement, Action>();
            private readonly Dictionary<Tile, RuneTileView> tileViews = new Dictionary<Tile, RuneTileView>();
            private readonly Dictionary<Tile, Vector2> runePositions = new Dictionary<Tile, Vector2>();
            private readonly Dictionary<Tile, RuneMotion> runeMotions = new Dictionary<Tile, RuneMotion>();
            private readonly Dictionary<VisualElement, HandWordMatch> cardMatches = new Dictionary<VisualElement, HandWordMatch>();
            private readonly Dictionary<VisualElement, PlayedWord> spellCards = new Dictionary<VisualElement, PlayedWord>();
            private readonly HashSet<Tile> highlightedTiles = new HashSet<Tile>();
            private readonly List<HandWordMatch> matches = new List<HandWordMatch>();
            private readonly List<FlyingTile> flyingTiles = new List<FlyingTile>();
            private VisualElement liftedCard, liftedCardParent, returningCard;
            private Rect liftedCardOrigin, returningCardFrom, returningCardTo;
            private VisualElement returningCardParent;
            private int liftedCardIndex, returningCardIndex;
            private float returningCardStarted;
            private BattleLayout layout;
            private Rect safe;
            private int handRevision = -1, renderedPhase = -1;
            private int renderedSpellCount = -1;
            private int visibleHandRow, readingIndex;
            private float cardsOffset;
            private PointerKind pointerKind;
            private VisualElement pressedElement, modalRoot, pressedButtonScope;
            private Tile pressedTile;
            private Structure pressedBuilding;
            private HandWordMatch pressedMatch;
            private PlayedWord pressedSpell;
            private Vector2 pressPoint, lastPoint;
            private Vector2 heldRunePoint;
            private int handScrollStartRow;
            private Rect expandedDragStartRect;
            private bool expandedCardDragging;
            private bool pointerHeld, moved;
            private bool pointerCapturedByUi;
            private bool pointerEventsEnabled;
            private bool modalPointerStartedInside;
            private int lastPointerId = -1;
            private int suppressWorldClickFrame = -1;
            private float lastLayoutWidth, lastLayoutHeight;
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
                var args = Environment.GetCommandLineArgs();
                int captureOption = Array.IndexOf(args, "-zastava-ui-event-capture");
                if (captureOption >= 0 && captureOption + 1 < args.Length)
                {
                    eventCaptureDirectory = Path.GetFullPath(args[captureOption + 1]);
                    Directory.CreateDirectory(eventCaptureDirectory);
                }
                var uiObject = new GameObject("Mobile first UI Toolkit");
                uiObject.SetActive(false);
                uiObject.transform.SetParent(view.transform, false);
                audio = MobileUiAudio.Attach(uiObject);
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
                    if (pointerHeld)
                    {
                        if (evt.pointerId != lastPointerId) CancelPointer();
                        return;
                    }
                    lastPointerId = evt.pointerId;
                    root.Focus();
                    BeginPointer(evt.position);
                    if (pointerKind != PointerKind.None)
                        root.CapturePointer(evt.pointerId);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (pointerHeld && evt.pointerId == lastPointerId) MovePointer(evt.position);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (evt.button != 0 || !pointerHeld || evt.pointerId != lastPointerId) return;
                    MovePointer(evt.position);
                    EndPointer(evt.position);
                    if (root.HasPointerCapture(evt.pointerId)) root.ReleasePointer(evt.pointerId);
                }, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerCancelEvent>(evt =>
                {
                    if (!pointerHeld || evt.pointerId != lastPointerId) return;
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
                var reserve = AddPanel(header, "spell-reserve", (Color)new Color32(49, 63, 56, 255));
                Label(reserve, "spell-reserve-label", "Запас 0/2 · отпусти карту", 11, Blue, true);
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
                    SetRect(FindElement("spell-reserve"), new Rect(8, 43, 88, 31));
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
                    SetRect(FindElement("spell-reserve"), new Rect(8, 43, 88, 31));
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
                    SetRect(FindElement("spell-reserve"), new Rect(8, 43, 142, 31));
                    SetButton("summary-button", new Rect(158, 43, 112, 31));
                }

                float contentWidth = Mathf.Min(value.Width, 720);
                float contentX = (value.Width - contentWidth) / 2;
                float barTop = 6;
                handLabel.style.left = contentX + 8;
                handLabel.style.top = barTop;
                handLabel.style.width = contentWidth * 0.58f;
                handLabel.style.height = 20;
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

            private void PositionInspector(BattleLayout value, float contentWidth, float contentX)
            {
                if (owner.mobileActionMatch != null)
                {
                    inspector.style.display = DisplayStyle.Flex;
                    SetRect(inspector, new Rect(contentX, value.Cards.y, contentWidth,
                        owner.battle.Phase == Phase.Preparation ? value.Cards.height : value.Inspector.height));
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
                    dock.Add(FindButton("field-words"));
                    return;
                }
                SetRect(inspector, new Rect(contentX, value.Cards.y, contentWidth,
                    owner.battle.Phase == Phase.Preparation ? value.Cards.height : value.Inspector.height));
                SetButton("field-words", new Rect(contentWidth - 142, 7, 132, 30));
                if (drawnInspectorFor == owner.selected && inspector.Q<Label>("inspector-title") != null)
                    return;
                drawnInspectorFor = owner.selected;
                inspector.Clear();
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
                string buildingGesture = owner.selected.PlacedInWave == owner.battle.WaveIndex
                    ? "Перетаскивай по карте. Верни в область рун, чтобы разобрать."
                    : $"Перетаскивай по карте · перемещение {owner.battle.MoveCost(owner.selected)}◆";
                inspector.Add(DescriptionLine(buildingGesture));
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
            private VisualElement FindElement(string name) => root.Q<VisualElement>(name);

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
                var reserve = FindElement("spell-reserve");
                return IsVisibleInHierarchy(reserve) && reserve.worldBound.Contains(panelPoint);
            }

            public bool IsUpwardSpellDrop(Vector2 panelPoint) =>
                IsVisibleInHierarchy(cardsRegion) && panelPoint.y < cardsRegion.worldBound.yMin;

            private bool IsHandPoint(Vector2 panelPoint) =>
                IsVisibleInHierarchy(handViewport) && handViewport.worldBound.Contains(panelPoint);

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
                if (pointerHeld && (!Application.isFocused
                    || (lastLayoutWidth > 0 && (!Mathf.Approximately(current.Width, lastLayoutWidth)
                        || !Mathf.Approximately(current.Height, lastLayoutHeight)))))
                    CancelPointer();
                lastLayoutWidth = current.Width;
                lastLayoutHeight = current.Height;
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
                TickRuneMotions();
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
                var spellReserve = FindElement("spell-reserve");
                spellReserve.style.display = owner.battle.Phase == Phase.Preparation ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("wave-button").style.display = owner.battle.Phase == Phase.Preparation ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("pause-button").style.display = owner.battle.Phase == Phase.Wave ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("speed-button").style.display = owner.battle.Phase == Phase.Wave ? DisplayStyle.Flex : DisplayStyle.None;
                FindButton("pause-button").Q<Label>().text = owner.paused ? "Продолжить" : "Пауза";
                FindButton("speed-button").Q<Label>().text = owner.speed + "×";
                FindElement("spell-reserve").Q<Label>("spell-reserve-label").text = $"Запас {owner.battle.Spells.Count}/2 · отпусти карту";
                foreach (var entry in spellCards)
                {
                    Color border = owner.armedSpell == entry.Value ? Amber : (Color)new Color32(185, 174, 143, 255);
                    entry.Key.style.borderTopColor = border;
                }
                bool showDock = !act && (owner.battle.Phase == Phase.Preparation || !selected);
                dock.style.display = showDock ? DisplayStyle.Flex : DisplayStyle.None;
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
                    ? owner.notice : owner.battle.Phase == Phase.Preparation ? "Переставляй камешки · свайпни вверх по карте" : "Перетащи заклинание на цель";
                SetButton("harvest-upgrade", new Rect((layout.Width - Mathf.Min(layout.Width, 720)) / 2 + 8, 29,
                    (Mathf.Min(layout.Width, 720) - 28) / 4, 32));
                FindButton("harvest-upgrade").Q<Label>().text = $"Добыча · {owner.battle.HarvestCost}▲";
                FindButton("hand-upgrade").Q<Label>().text = $"Рука +2 · {owner.battle.HandCost}▲";
                FindButton("reroll").Q<Label>().text = $"Обмен · {owner.battle.RerollCost}▲";
                FindButton("letter-upgrade").Q<Label>().text = "Буква +";
                bool prep = owner.battle.Phase == Phase.Preparation;
                foreach (var name in new[] { "harvest-upgrade", "hand-upgrade", "reroll", "letter-upgrade" })
                    FindButton(name).style.display = prep && !selected && !act ? DisplayStyle.Flex : DisplayStyle.None;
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
                float width = Mathf.Min(layout.Width, 720);
                var title = new Label(owner.mobileModTarget == null ? "Выбери клетку" : "Выбери слот мода")
                    { pickingMode = PickingMode.Ignore };
                title.style.position = Position.Absolute;
                title.style.color = Paper;
                title.style.fontSize = 16;
                title.style.left = 12;
                title.style.top = 6;
                title.style.width = width - 24;
                title.style.height = 24;
                inspector.Add(title);
                string detail = owner.mobileActionMatch == null ? "" : $"{owner.mobileActionMatch.Word.word} · {owner.ActiveReading?.label}";
                var detailLabel = DescriptionLine(detail);
                detailLabel.style.position = Position.Absolute;
                detailLabel.style.left = 10;
                detailLabel.style.top = 31;
                detailLabel.style.width = width - 20;
                detailLabel.style.height = 18;
                detailLabel.style.marginTop = 0;
                inspector.Add(detailLabel);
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
                        float slotWidth = Mathf.Max(72, (width - 28) / owner.mobileModTarget.Mods.Length);
                        button.style.position = Position.Absolute;
                        button.style.left = 10 + slot * (slotWidth + 8);
                        button.style.top = 50;
                        button.style.width = slotWidth;
                        button.style.height = 34;
                    }
                }
                var hint = DescriptionLine(owner.mobileModTarget == null
                    ? "Буквы сохраняются, пока цель недопустима. Esc отменяет действие."
                    : "Коснись слота · Esc отменяет действие");
                hint.style.position = Position.Absolute;
                hint.style.left = 10;
                hint.style.top = 86;
                hint.style.width = width - 20;
                hint.style.height = 15;
                hint.style.fontSize = 11;
                hint.style.marginTop = 0;
                inspector.Add(hint);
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
                var existingCardKeys = new HashSet<string>(cardMatches.Values.Select(match => match.Key));
                RemoveBindingsWithin(cardsRow);
                cardMatches.Clear();
                cardsRow.Clear();
                handViewport.Clear();
                cardCountLabel.text = $"СЛОВА  {matches.Count}";
                if (owner.battle.Phase == Phase.Preparation)
                {
                    foreach (var match in matches)
                        CreateWordCard(match, !existingCardKeys.Contains(match.Key));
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

            private void RenderHand()
            {
                if (owner.battle == null)
                    return;
                if (owner.battle.Phase != Phase.Preparation)
                {
                    foreach (var rune in tileViews.Values)
                        rune.Element.RemoveFromHierarchy();
                    tileViews.Clear();
                    runePositions.Clear();
                    runeMotions.Clear();
                    return;
                }
                float contentWidth = Mathf.Min(layout.Width, 720);
                float tile = Mathf.Min(layout.TileSize, Mathf.Max(36, (contentWidth - 48) / 7f - 4));
                float pitch = tile + 4;
                int rows = Mathf.Max(2, (owner.battle.Hand.Count + 6) / 7);
                visibleHandRow = Mathf.Clamp(visibleHandRow, 0, Mathf.Max(0, rows - 2));
                float gridWidth = 7 * pitch - 4;
                float startX = (contentWidth - gridWidth) / 2;
                var visible = new HashSet<Tile>();
                for (int index = 0; index < owner.battle.Hand.Count; index++)
                {
                    var tileData = owner.battle.Hand[index];
                    int row = index / 7;
                    bool held = pointerHeld && pointerKind == PointerKind.Tile && tileData == pressedTile;
                    if ((row < visibleHandRow || row >= visibleHandRow + 2) && !held)
                        continue;
                    visible.Add(tileData);
                    if (!tileViews.TryGetValue(tileData, out var rune))
                    {
                        rune = RuneTileView.Create(tileData, tile, owner.catalog.Price(tileData.Letter),
                            owner.battle.LetterBonus(tileData.Letter), highlightedTiles.Contains(tileData));
                        tileViews[tileData] = rune;
                    }
                    if (rune.Element.parent != handViewport)
                        handViewport.Add(rune.Element);
                    rune.Element.name = "letter-stone-" + index;
                    rune.SetHighlighted(highlightedTiles.Contains(tileData));
                    rune.Element.style.width = tile;
                    rune.Element.style.height = tile;
                    rune.Surface.style.width = tile;
                    rune.Surface.style.height = tile;
                    Vector2 target = new Vector2(startX + index % 7 * pitch, (row - visibleHandRow) * pitch);
                    if (held)
                    {
                        Vector2 local = handViewport.WorldToLocal(heldRunePoint);
                        runePositions[tileData] = local - Vector2.one * (tile / 2);
                        runeMotions.Remove(tileData);
                        rune.Element.style.left = runePositions[tileData].x;
                        rune.Element.style.top = runePositions[tileData].y;
                        rune.SetLifted(true, Mathf.Clamp((lastPoint.x - pressPoint.x) * 0.035f, -9, 9)
                            * MobileUiMotion.Intensity);
                    }
                    else
                    {
                        rune.SetLifted(false, 0);
                        SetRuneTarget(tileData, rune, target);
                    }
                }
                foreach (var tileData in tileViews.Keys.Where(tileData => !visible.Contains(tileData)).ToArray())
                {
                    tileViews[tileData].Element.RemoveFromHierarchy();
                    tileViews.Remove(tileData);
                    runePositions.Remove(tileData);
                    runeMotions.Remove(tileData);
                }
            }

            private void SetRuneTarget(Tile tile, RuneTileView rune, Vector2 target)
            {
                if (!runePositions.TryGetValue(tile, out var current))
                {
                    runePositions[tile] = target;
                    rune.Element.style.left = target.x;
                    rune.Element.style.top = target.y;
                    return;
                }
                if (runeMotions.TryGetValue(tile, out var existingMotion)
                    && Vector2.SqrMagnitude(existingMotion.To - target) <= 0.5f)
                    return;
                if (Vector2.SqrMagnitude(current - target) > 0.5f)
                    runeMotions[tile] = new RuneMotion { From = current, To = target, Started = Time.unscaledTime };
                else
                    runeMotions.Remove(tile);
                if (!runeMotions.ContainsKey(tile))
                {
                    runePositions[tile] = target;
                    rune.Element.style.left = target.x;
                    rune.Element.style.top = target.y;
                }
            }

            private void TickRuneMotions()
            {
                foreach (var entry in runeMotions.ToArray())
                {
                    if (!tileViews.TryGetValue(entry.Key, out var rune))
                    {
                        runeMotions.Remove(entry.Key);
                        continue;
                    }
                    float amount = Mathf.Clamp01((Time.unscaledTime - entry.Value.Started) / MobileUiMotion.Duration(0.13f));
                    float eased = 1 - Mathf.Pow(1 - amount, 3);
                    Vector2 point = Vector2.Lerp(entry.Value.From, entry.Value.To, eased);
                    runePositions[entry.Key] = point;
                    rune.Element.style.left = point.x;
                    rune.Element.style.top = point.y;
                    if (amount >= 1)
                    {
                        runePositions[entry.Key] = entry.Value.To;
                        runeMotions.Remove(entry.Key);
                    }
                }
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
                SetRect(heading, new Rect(14, 12, width - 28, 32));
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
                SetRect(title, new Rect(12, 8, width - 24, 34));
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

            public void ShowModSlots()
            {
                UpdateStateLabels();
            }

            public void PlaySound(MobileUiSound sound) => audio.Play(sound);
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
            ApplyMobileCard(match, 0, panelPoint);
        }

        private bool ApplyMobileCard(HandWordMatch match, int selectedReading, Vector2 panelPoint)
        {
            if (battle == null || match == null || selectedReading < 0 || selectedReading >= match.Word.readings.Length)
                return false;
            readingIndex = selectedReading;
            var reading = match.Word.readings[selectedReading];
            if (reading.IsBuilding)
            {
                if (!TryGetCellAtPanelPoint(panelPoint, out var cell) || !battle.CanPlace(cell)
                    || !battle.BuildFromHand(match, reading, cell))
                    return false;
                mobileHud?.AnimateWord(match, cell);
                mobileHud?.PlaySound(MobileUiSound.Materialize);
                selected = battle.At(cell);
                activeWord = null;
                mobileActionMatch = null;
                intent = Intent.None;
                SetNotice("Построено · " + selected.Name);
                return true;
            }

            if (reading.IsMod)
            {
                if (!TryGetCellAtPanelPoint(panelPoint, out var cell)) return false;
                var target = battle.At(cell);
                if (target == null || !battle.Compatible(reading, target)) return false;
                string group = catalog.effects[reading.effects[0]].id;
                int replacement = Array.FindIndex(target.Mods, mod => mod != null
                    && catalog.effects[mod.Reading.effects[0]].id == group);
                int slot = replacement;
                if (slot < 0)
                {
                    int[] empty = Enumerable.Range(0, target.Mods.Length).Where(index => target.Mods[index] == null).ToArray();
                    if (empty.Length == 1) slot = empty[0];
                }
                if (slot >= 0)
                {
                    if (!battle.InstallModFromHand(match, reading, target, slot)) return false;
                    mobileHud?.AnimateWord(match, cell);
                    mobileHud?.PlaySound(MobileUiSound.Materialize);
                    selected = target;
                    activeWord = null;
                    mobileActionMatch = null;
                    intent = Intent.None;
                    SetNotice("Модификатор установлен.");
                    return true;
                }

                mobileActionMatch = match;
                mobileModTarget = target;
                activeWord = match.Word;
                selected = target;
                intent = Intent.ModSlot;
                mobileHud?.ShowModSlots();
                SetNotice("Выбери один из свободных слотов.");
                return true;
            }

            if (mobileHud == null || (!mobileHud.IsSpellReservePoint(panelPoint) && !mobileHud.IsUpwardSpellDrop(panelPoint)))
                return false;
            if (!battle.SaveSpellFromHand(match, reading)) return false;
            mobileHud?.AnimateWordToReserve(match);
            mobileHud?.PlaySound(MobileUiSound.Paper);
            selected = null;
            activeWord = null;
            mobileActionMatch = null;
            intent = Intent.None;
            SetNotice("Заклинание помещено в запас.");
            return true;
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
            var appliedMatch = mobileActionMatch;
            var target = mobileModTarget;
            if (battle.InstallModFromHand(appliedMatch, ActiveReading, target, slot))
            {
                mobileHud?.AnimateWord(appliedMatch, target.Cell);
                mobileHud?.PlaySound(MobileUiSound.Materialize);
                selected = target;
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

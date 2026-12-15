using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    public sealed partial class PrototypeView : MonoBehaviour
    {
        private enum Intent { None, Place, ModTarget, ModSlot, Move, Cast }
        private enum MapPanel { None, Briefing, FieldWords, Word, Structure, Letters }
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        private const float ViewWidth = 1440, ViewHeight = 900, CellSize = 62;
        private static readonly Vector2 BoardOrigin = Vector2.zero;
        private static readonly Color Ink = new Color32(23, 33, 30, 255);
        private static readonly Color Panel = new Color32(31, 44, 39, 255);
        private static readonly Color PanelLight = new Color32(44, 60, 53, 255);
        private static readonly Color Paper = new Color32(239, 234, 212, 255);
        private static readonly Color Muted = new Color32(170, 189, 173, 255);
        private static readonly Color Amber = new Color32(237, 191, 110, 255);
        private static readonly Color Green = new Color32(160, 209, 146, 255);
        private static readonly Color Blue = new Color32(136, 204, 207, 255);
        private static readonly Color Red = new Color32(235, 143, 111, 255);
        private readonly Dictionary<(int size, bool bold, TextAnchor align, bool wrap), GUIStyle> styles
            = new Dictionary<(int, bool, TextAnchor, bool), GUIStyle>();
        private WordCatalog catalog;
        private MetaProgress progress;
        private Battle battle;
        private Font font;
        private Texture2D disc, ring;
        private Structure selected;
        private PlayedWord armedSpell;
        private Word activeWord;
        private int readingIndex;
        private Intent intent;
        private string notice;
        private float noticeUntil;
        private float stepClock;
        private bool menu = true, restartPrompt, paused, seedMenu;
        private MapPanel mapPanel;
        private BattleLayout layout;
        private bool metaMenu, dictionaryTab, victoryChecked, victorySaved;
        private int victoryReward;
        private Vector2 victoryScroll;
        private string seedInput = "", seedReviewed;
        private Word[] seedOptions = Array.Empty<Word>();
        private int seedChoice;
        private readonly System.Random seedPicker = new System.Random();
        private LevelPlan seedPreview;
        private char upgradeLetter = 'О';
        private Vector2 handScroll;
        private Vector2 detailScroll;
        private Vector2 fieldScroll;
        private int speed = 1;
        private int captureStage;
        private string capturePath;
        private bool captureExpandedCard;
        private bool captureKeepOpen;
        private int mobileEscapeHandledFrame = -1;

        private void Awake()
        {
            CultureInfo.CurrentCulture = Russian;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Noto Sans" }, 20);
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            disc = MakeDisc(false);
            ring = MakeDisc(true);
            catalog = WordCatalog.Load();
            var args = Environment.GetCommandLineArgs();
            legacyUi = PlayerPrefs.GetInt("ZastavaSlov.LegacyUi", 0) != 0
                || Array.IndexOf(args, "-zastava-legacy-ui") >= 0;
            InitializeMobileUi();
            int captureOption = Array.IndexOf(args, "-zastava-capture");
            if (captureOption >= 0 && captureOption + 1 < args.Length)
                capturePath = args[captureOption + 1];
            captureExpandedCard = Array.IndexOf(args, "-zastava-card") >= 0;
            captureKeepOpen = Array.IndexOf(args, "-zastava-keep-open") >= 0;
            string profilePath = capturePath == null ? Path.Combine(Application.persistentDataPath, "progress.json")
                : Path.ChangeExtension(Path.GetFullPath(capturePath), "profile.json");
            progress = new MetaProgress(profilePath);
            if (capturePath != null)
            {
                Application.runInBackground = true;
                int scenario = Array.IndexOf(args, "-zastava-seed");
                bool showRange = Array.IndexOf(args, "-zastava-range") >= 0;
                if (Array.IndexOf(args, "-zastava-meta") >= 0)
                {
                    OpenMetaMenu();
                    dictionaryTab = Array.IndexOf(args, "-zastava-dictionary") >= 0;
                }
                else if (Array.IndexOf(args, "-zastava-picker") >= 0)
                {
                    seedMenu = true;
                    if (scenario >= 0 && scenario + 1 < args.Length)
                        seedInput = args[scenario + 1];
                }
                else if (Array.IndexOf(args, "-zastava-fields") >= 0)
                    PrepareFieldCapture(showRange);
                else if (scenario >= 0 && scenario + 1 < args.Length)
                {
                    var seed = catalog.SeedOptions(args[scenario + 1]).First();
                    StartBattle(false, LevelPlan.Generate(seed.word, seed.price));
                    Debug.Log($"ZASTAVA PLAYER: seed={battle.Level.SeedWord}, waves={battle.TotalWaves}, entrances={battle.Entrances.Count}, forms={catalog.FormCount}");
                }
                else
                {
                    PrepareCapture(Array.IndexOf(args, "-zastava-shots") >= 0, showRange);
                    if (Array.IndexOf(args, "-zastava-preparation") >= 0)
                        selected = null;
                    if (captureExpandedCard)
                    {
                        battle.Hand.Clear();
                        battle.Hand.AddRange("КОТЛЕСАМИР".Select(letter => new Tile(letter)));
                        selected = null;
                    }
                    if (Array.IndexOf(args, "-zastava-modifier") >= 0)
                    {
                        battle.Hand.Clear();
                        battle.Hand.AddRange("СТРЕЛЯЮЩАЯ".Select(letter => new Tile(letter)));
                        selected = null;
                    }
                    int handOption = Array.IndexOf(args, "-zastava-hand");
                    if (handOption >= 0 && handOption + 1 < args.Length)
                    {
                        string hand = args[handOption + 1].Trim().ToUpperInvariant();
                        if (hand.Length > 30 || hand.Any(letter => !catalog.IsLetter(letter)))
                            throw new ArgumentException("-zastava-hand accepts at most 30 letters from the game catalog.");
                        battle.Hand.Clear();
                        battle.Hand.AddRange(hand.Select(letter => new Tile(letter)));
                        selected = null;
                        Debug.Log($"ZASTAVA TEST HAND: {hand}");
                    }
                }
            }
            if (Array.IndexOf(args, "-zastava-ui-event-tests") >= 0 && capturePath == null)
            {
                Application.runInBackground = true;
                StartBattle(true);
                StartCoroutine(mobileHud.RunPointerEventRegression());
            }
        }

        private void PrepareFieldCapture(bool selectTower)
        {
            var seed = catalog.Find("ЗЕБРА");
            StartBattle(false, LevelPlan.Generate(seed.word, seed.price));
            var originalHand = battle.Hand.ToArray();
            foreach (var (word, x, y) in new[] {
                ("МОСТ", 10, 2), ("РАТЬ", 10, 3), ("АРКА", 10, 4), ("КАМЕНЬ", 10, 5),
                ("СТАЛЬ", 8, 4), ("РАДАР", 9, 4), ("МЕЧ", 11, 4),
                ("МЕЧ", 1, 1), ("ЁЛКА", 2, 1), ("ДОЗОР", 3, 1),
            })
            {
                battle.Hand.Clear();
                battle.Hand.AddRange(word.Select(letter => new Tile(letter)));
                foreach (char letter in word)
                    battle.TypeLetter(letter);
                var entry = battle.DraftWord;
                if (entry == null || !battle.Build(entry, entry.readings.First(reading => reading.IsBuilding), new Vector2Int(x, y)))
                    throw new InvalidOperationException($"Снимок карты: не удалось поставить {word} в клетку ({x}, {y}).");
            }
            battle.Hand.AddRange(originalHand);
            battle.UpgradeHand();
            if (selectTower)
                selected = battle.At(new Vector2Int(10, 3));
            Debug.Log($"ZASTAVA FIELDS: {string.Join(", ", battle.FieldWords.Select(DescribeFieldWord))}; hand={battle.Hand.Count}/{battle.HandLimit}");
        }

        private void PrepareCapture(bool showShots, bool showRange)
        {
            StartBattle(true);
            if (showRange)
                battle.UpgradeHand();
            foreach (var (word, cell) in new[] {
                ("МОСТ", Battle.TutorialBridge), ("ЁЛКА", Battle.TutorialTree),
                ("ВРАЧ", Battle.TutorialMedic),
                ("ДОЗОР", Battle.TutorialWatch), ("ЩИТ", Battle.TutorialShield),
            })
            {
                if (word == "ДОЗОР")
                    AdvanceCaptureWave();
                foreach (char letter in word)
                    battle.TypeLetter(letter);
                var entry = catalog.Find(word);
                battle.Build(entry, entry.readings[0], cell);
            }
            AdvanceCaptureWave();
            if (showRange)
            {
                selected = battle.At(Battle.TutorialWatch);
                Debug.Log($"ZASTAVA RANGE: hand={battle.Hand.Count}/{battle.HandLimit}, radius={battle.AttackRange(selected)}");
                return;
            }
            selected = battle.At(Battle.TutorialTree);
            foreach (char letter in "СТРЕЛЯЮЩАЯ")
                battle.TypeLetter(letter);
            RefreshDraftReview();
            Debug.Log($"ZASTAVA PLAYER: {battle.Phase}, wave={battle.WaveIndex + 1}, fields={battle.FieldWords.Count}, draft={battle.DraftText}");
            if (showShots)
            {
                var mod = battle.DraftWord;
                battle.InstallMod(mod, mod.readings[0], battle.At(Battle.TutorialTree), 0);
                ClearWord();
                battle.StartWave();
                for (int step = 0; step < 300; step++)
                {
                    battle.Tick(1f / 30);
                    if (battle.Projectiles.Any(shot => Vector2.Distance(shot.Source.Cell, shot.Position) > 0.6f))
                        break;
                }
                paused = true;
                Debug.Log($"ZASTAVA SHOTS: {battle.Projectiles.Count} projectiles");
            }
        }

        private void AdvanceCaptureWave()
        {
            battle.StartWave();
            for (int step = 0; step < 3000 && battle.Phase == Phase.Wave; step++)
                battle.Tick(1f / 30);
        }

        private void StartBattle(bool tutorial, LevelPlan level = null)
        {
            progress.Reload();
            battle = new Battle(catalog, tutorial, Environment.TickCount ^ Guid.NewGuid().GetHashCode(), level, progress.Bonuses());
            mobileHud?.ResetForBattle();
            selected = null;
            mobileActionMatch = null;
            mobileModTarget = null;
            mobileDragMatch = null;
            mobileHoveredCell = null;
            mobileBuildingDrag = null;
            CancelIntent();
            paused = false;
            menu = false;
            seedMenu = false;
            metaMenu = false;
            victoryChecked = false;
            victorySaved = false;
            victoryReward = 0;
            restartPrompt = false;
            mapPanel = MapPanel.None;
            speed = 1;
            stepClock = 0;
            handScroll = Vector2.zero;
            detailScroll = Vector2.zero;
            fieldScroll = Vector2.zero;
            notice = "";
        }

        private void SaveVictory()
        {
            victoryChecked = true;
            victorySaved = progress.TryAwardVictory(battle, out victoryReward);
        }

        private void Update()
        {
            UpdateMobileHud(Screen.safeArea);
            if (captureExpandedCard && captureStage == 0 && mobileHud != null)
                captureExpandedCard = !mobileHud.ExpandFirstCardForCapture();
            if (!legacyUi && battle != null && !menu && Input.GetKeyDown(KeyCode.Escape)
                && mobileEscapeHandledFrame != Time.frameCount)
                HandleMobileEscape();
            if (battle != null && !menu && !restartPrompt && !paused)
            {
                stepClock += Mathf.Min(0.10f, Time.unscaledDeltaTime) * speed;
                const float step = Battle.StepSeconds;
                while (stepClock >= step)
                {
                    battle.Tick(step);
                    stepClock -= step;
                }
                if (selected != null && !battle.Structures.Contains(selected))
                {
                    selected = null;
                    if (mapPanel == MapPanel.Structure)
                        mapPanel = MapPanel.None;
                }
                if (battle.Phase != Phase.Wave && intent == Intent.Cast)
                    CancelIntent();
            }
            if (battle?.Phase == Phase.Victory && !victoryChecked)
                SaveVictory();
            if (capturePath != null)
            {
                if (captureStage == 44)
                    Debug.Log("ZASTAVA UI: " + mobileHud?.DescribeForCapture());
                if (++captureStage == 45)
                    ScreenCapture.CaptureScreenshot(capturePath);
                if (captureStage == 105 && !captureKeepOpen)
                    Application.Quit();
            }
        }

        private void HandleMobileEscape()
        {
            if (mobileHud != null && mobileHud.HasModal)
                mobileHud.CloseModal();
            else if (mobileActionMatch != null || intent != Intent.None)
                CancelMobileAction();
            else if (battle.Phase == Phase.Wave)
                paused = !paused;
            else
                selected = null;
        }

        private void OnGUI()
        {
            if (catalog == null)
                return;
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0)
                return;
            var oldMatrix = GUI.matrix;
            bool mobileChrome = battle != null && !menu && !legacyUi && !restartPrompt && !battle.Finished;
            if (!mobileChrome)
                Draw(new Rect(0, 0, Screen.width, Screen.height), Ink);
            float safeTop = Screen.height - safe.yMax;
            if (battle != null && !menu)
            {
                bool mobile = !legacyUi && !restartPrompt && !battle.Finished;
                layout = new BattleLayout(safe.width, safe.height, battle.Phase == Phase.Wave, mobile);
                GUI.matrix = LayoutMatrix(safe.x, safeTop, layout.Scale);
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && !restartPrompt && !battle.Finished;
                if (mobile)
                {
                    if (mobileHud == null || !mobileHud.HasModal)
                        DrawBattlefield();
                }
                else
                {
                    HandleKeys();
                    DrawHeader();
                    DrawBattlefield();
                    DrawDock();
                    DrawDetails();
                }
                GUI.enabled = enabled;
                if (!restartPrompt && !battle.Finished)
                {
                    GUI.matrix = oldMatrix;
                    return;
                }
                Draw(R(0, 0, layout.Width, layout.Height), new Color32(15, 23, 19, 215));
            }
            float scale = Mathf.Min(safe.width / ViewWidth, safe.height / ViewHeight);
            GUI.matrix = LayoutMatrix(safe.x + (safe.width - ViewWidth * scale) / 2,
                safeTop + (safe.height - ViewHeight * scale) / 2, scale);
            if (menu)
            {
                mobileHud?.Show(false);
                HandleKeys();
                if (metaMenu)
                    DrawMetaMenu();
                else if (seedMenu)
                    DrawSeedMenu();
                else
                    DrawMenu();
            }
            else if (restartPrompt)
                DrawRestart();
            else if (battle.Finished)
                DrawResult();
            GUI.matrix = oldMatrix;
        }

        private static Matrix4x4 LayoutMatrix(float x, float y, float scale) =>
            Matrix4x4.TRS(new Vector3(x, y), Quaternion.identity, new Vector3(scale, scale, 1));

        private static Rect R(float x, float y, float width, float height) => new Rect(x, y, width, height);
        private static string Number(float value) => value.ToString("0.#", Russian);
        private Reading ActiveReading => activeWord?.readings[readingIndex];

        private static Texture2D MakeDisc(bool outline)
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(47.5f, 47.5f));
                    float alpha = outline ? Mathf.Clamp01(1.7f - Mathf.Abs(distance - 44f)) : Mathf.Clamp01(47f - distance);
                    texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
                }
            texture.Apply();
            return texture;
        }

        private static void Draw(Rect rect, Color color, Texture texture = null)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, texture ?? Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Circle(Vector2 center, float radius, Color color, bool outline = false)
        {
            Draw(R(center.x - radius, center.y - radius, radius * 2, radius * 2), color, outline ? ring : disc);
        }

        private static void Line(Vector2 from, Vector2 to, float weight, Color color)
        {
            Vector2 offset = to - from;
            var matrix = GUI.matrix;
            var rotation = Quaternion.Euler(0, 0, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
            GUI.matrix = matrix * Matrix4x4.TRS(from, rotation, Vector3.one);
            Draw(R(0, -weight / 2, offset.magnitude, weight), color);
            GUI.matrix = matrix;
        }

        private GUIStyle Style(int size, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var key = (size, bold, align, wrap);
            if (!styles.TryGetValue(key, out var style))
            {
                style = new GUIStyle { font = font, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = align, wordWrap = wrap, richText = false, clipping = TextClipping.Clip };
                styles[key] = style;
            }
            return style;
        }

        private void Text(Rect rect, string value, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var style = Style(size, bold, align, wrap);
            style.normal.textColor = color;
            GUI.Label(rect, value ?? "", style);
        }

        private bool Button(Rect rect, string caption, Color background, Color foreground, bool available = true, int size = 17)
        {
            bool enabled = available && GUI.enabled;
            Draw(rect, enabled ? background : Color.Lerp(background, Panel, 0.6f));
            Text(rect, caption, size, enabled ? foreground : Muted, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static bool HitArea(Rect rect) => GUI.enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);

        private static Vector2 ScreenPoint(Vector2 map) => BoardOrigin + (map + Vector2.one * 0.5f) * CellSize;
        private static Rect CellRect(Vector2Int cell) => R(BoardOrigin.x + cell.x * CellSize, BoardOrigin.y + cell.y * CellSize, CellSize, CellSize);

        private static void Border(Rect rect, Color color, float weight = 1)
        {
            Draw(R(rect.x, rect.y, rect.width, weight), color);
            Draw(R(rect.x, rect.yMax - weight, rect.width, weight), color);
            Draw(R(rect.x, rect.y, weight, rect.height), color);
            Draw(R(rect.xMax - weight, rect.y, weight, rect.height), color);
        }

        private void SetNotice(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 4.5f;
        }

        private void CancelIntent()
        {
            intent = Intent.None;
            armedSpell = null;
        }

        private void ClearWord()
        {
            if (mapPanel == MapPanel.Word)
                mapPanel = MapPanel.None;
            activeWord = null;
            readingIndex = 0;
            detailScroll = Vector2.zero;
            CancelIntent();
        }

        private void HandleKeys()
        {
            var input = Event.current;
            if (input.type != EventType.KeyDown)
                return;
            if (menu && metaMenu)
            {
                if (input.keyCode == KeyCode.Escape)
                {
                    metaMenu = false;
                    input.Use();
                }
                return;
            }
            if (menu && seedMenu)
            {
                if (input.keyCode == KeyCode.Escape)
                {
                    seedMenu = false;
                    input.Use();
                }
                else if (seedPreview != null && (input.keyCode == KeyCode.Return || input.keyCode == KeyCode.KeypadEnter))
                {
                    StartBattle(false, seedPreview);
                    input.Use();
                }
                return;
            }
            if (menu || restartPrompt || battle == null || battle.Finished)
                return;
            if (input.keyCode == KeyCode.Escape)
            {
                if (mapPanel != MapPanel.None)
                    mapPanel = MapPanel.None;
                else if (intent != Intent.None)
                    CancelIntent();
                else if (activeWord != null)
                    ClearWord();
                else if (battle.Phase == Phase.Wave)
                    paused = !paused;
                else
                    selected = null;
                input.Use();
                return;
            }
            if (battle.Phase != Phase.Preparation || mapPanel == MapPanel.Letters)
                return;
            if (input.keyCode == KeyCode.Backspace)
            {
                battle.UndoTile();
                RefreshDraftReview();
                input.Use();
            }
            else if (input.keyCode == KeyCode.Return || input.keyCode == KeyCode.KeypadEnter)
            {
                if (intent == Intent.None)
                {
                    if (activeWord == null)
                        RefreshDraftReview();
                    ActOnWord();
                }
                input.Use();
            }
            else if (catalog.IsLetter(char.ToUpperInvariant(input.character)))
            {
                if (battle.TypeLetter(input.character))
                    RefreshDraftReview();
                else
                    SetNotice("Этой плитки сейчас нет в руке.");
                input.Use();
            }
        }

        private void RefreshDraftReview()
        {
            ClearWord();
            activeWord = battle.DraftWord;
            if (activeWord != null)
            {
                selected = null;
                if (mapPanel == MapPanel.Letters || mapPanel == MapPanel.Structure)
                    mapPanel = MapPanel.None;
            }
        }

        private void ActOnWord()
        {
            var reading = ActiveReading;
            if (reading == null || battle.Phase != Phase.Preparation)
                return;
            mapPanel = MapPanel.None;
            if (reading.IsBuilding)
                intent = Intent.Place;
            else if (reading.IsMod)
                intent = Intent.ModTarget;
            else if (battle.SaveSpell(activeWord, reading))
            {
                SetNotice("Заряд в запасе. Выбери его во время боя.");
                ClearWord();
            }
            else
                SetNotice("В запасе уже два заклинания.");
        }

        private void ClickCell(Vector2Int cell)
        {
            var building = battle.At(cell);
            if (mobileActionMatch != null && intent == Intent.Place)
            {
                if (!battle.CanPlace(cell))
                {
                    SetNotice("Эта клетка занята. Буквы остались в руке.");
                    return;
                }
                if (battle.BuildFromHand(mobileActionMatch, ActiveReading, cell))
                {
                    mobileHud?.AnimateWord(mobileActionMatch, cell);
                    selected = battle.At(cell);
                    mobileActionMatch = null;
                    activeWord = null;
                    intent = Intent.None;
                    mobileHoveredCell = null;
                    SetNotice("Построено · " + selected.Name);
                }
                else
                    SetNotice("Слово устарело или его разбор больше не подходит. Буквы остались в руке.");
                return;
            }
            if (mobileActionMatch != null && (intent == Intent.ModTarget || intent == Intent.ModSlot))
            {
                if (building == null || !battle.Compatible(ActiveReading, building))
                {
                    SetNotice("Выбери подходящую постройку. Буквы остались в руке.");
                    return;
                }
                selected = building;
                mobileModTarget = building;
                intent = Intent.ModSlot;
                mobileHud?.ShowModSlots();
                SetNotice("Выбери слот для модификатора.");
                return;
            }
            switch (intent)
            {
                case Intent.Place:
                    if (battle.Build(activeWord, ActiveReading, cell))
                    {
                        selected = battle.At(cell);
                        SetNotice("Построено · " + selected.Name);
                        ClearWord();
                    }
                    else
                        SetNotice("Выбери пустую клетку. Входы и источники заняты.");
                    return;
                case Intent.ModTarget:
                case Intent.ModSlot:
                    if (building != null && battle.Compatible(ActiveReading, building))
                    {
                        selected = building;
                        intent = Intent.ModSlot;
                    }
                    else
                        SetNotice("Выбери подходящую постройку.");
                    return;
                case Intent.Move:
                    if (battle.Move(selected, cell))
                    {
                        CancelIntent();
                        SetNotice("Постройка перемещена.");
                    }
                    else
                        SetNotice("Проверь, свободна ли клетка и хватает ли золота.");
                    return;
                case Intent.Cast:
                    if (battle.Cast(armedSpell, cell))
                    {
                        SetNotice("Заклинание · " + armedSpell.Word.word);
                        CancelIntent();
                    }
                    else
                        SetNotice("На клетке нет подходящей цели.");
                    return;
                default:
                    ClearWord();
                    selected = building;
                    if (building == null && mapPanel == MapPanel.Structure)
                        mapPanel = MapPanel.None;
                    detailScroll = Vector2.zero;
                    var deposit = battle.DepositAt(cell);
                    if (deposit != null)
                        SetNotice((deposit.Gold ? "Золотая жила" : "Лес") + " · осталось " + deposit.Amount);
                    return;
            }
        }
    }
}

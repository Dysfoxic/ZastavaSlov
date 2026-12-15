using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private sealed partial class MobileHud
        {
            private string pointerTestAction;
            private IEnumerator CaptureEventFrame(string name)
            {
                if (!string.IsNullOrEmpty(eventCaptureDirectory))
                {
                    string path = Path.Combine(eventCaptureDirectory, name + ".png");
                    ScreenCapture.CaptureScreenshot(path);
                    yield return new WaitForEndOfFrame();
                }
            }

            public IEnumerator RunPointerEventRegression()
            {
                var checks = RunPointerEventRegressionCore();
                while (true)
                {
                    bool hasNext = false;
                    object next = null;
                    Exception failure = null;
                    try
                    {
                        hasNext = checks.MoveNext();
                        if (hasNext) next = checks.Current;
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                    if (failure != null)
                    {
                        Debug.LogError("ZASTAVA UI EVENTS: FAIL " + failure);
                        Application.Quit(1);
                        yield break;
                    }
                    if (!hasNext) yield break;
                    yield return next;
                }
            }

            private IEnumerator RunPointerEventRegressionCore()
            {
                yield return null;
                Require(pointerEventsEnabled && root.panel != null, "runtime UI Toolkit panel and pointer handlers are active");
                yield return CaptureEventFrame("01-initial");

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
                SendTap(new Vector2(2, 2));
                Require(!HasModal && owner.selected == tower, "an actual click outside the modal dismisses only the modal");
                yield return null;
                TapButton("summary-button");
                Require(HasModal, "summary can be reopened after an outside dismissal");
                SendEscape();
                Require(!HasModal && owner.selected == tower, "Escape closes the modal without activating the inspector");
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
                yield return CaptureEventFrame("02-large-hand");
                float oldOffset = cardsOffset;
                var firstCard = cardMatches.Keys.First();
                SendDrag(firstCard.worldBound.center, firstCard.worldBound.center + new Vector2(-32, 2));
                Require(cardsOffset > oldOffset && !HasModal, "a horizontal pointer gesture scrolls cards without opening one");
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "card scroll releases captured pointer on pointer-up");

                float tilePitch = Mathf.Min(layout.TileSize, Mathf.Max(36, (Mathf.Min(layout.Width, 720) - 48) / 7f - 4)) + 4;
                var scrollStart = tileViews[owner.battle.Hand[2]].Element.worldBound.center;
                SendDrag(scrollStart, scrollStart + new Vector2(0, -tilePitch));
                Require(visibleHandRow == 1 && tileViews.Count == 14
                    && owner.battle.Hand.Skip(14).Take(7).Any(tileViews.ContainsKey), "vertical hand gesture scrolls to additional rune rows");
                var scrollBack = tileViews[owner.battle.Hand[9]].Element.worldBound.center;
                SendDrag(scrollBack, scrollBack + new Vector2(0, tilePitch));
                Require(visibleHandRow == 0, "opposite hand gesture returns to the first rune row");
                yield return new WaitForSecondsRealtime(0.2f);
                var beforeCancel = owner.battle.Hand.ToArray();
                var firstTileView = tileViews[beforeCancel[0]].Element;
                var firstTile = firstTileView.worldBound.center;
                Require(!float.IsNaN(firstTile.x) && !float.IsNaN(firstTile.y)
                    && firstTileView.worldBound.width > 0 && firstTileView.worldBound.height > 0,
                    $"first visible rune keeps finite bounds after row scrolling (tile={beforeCancel[0].Letter}, rect={firstTileView.worldBound}, style={firstTileView.style.left}/{firstTileView.style.top}, hand={handViewport.worldBound}, visibleRow={visibleHandRow})");
                var sixthTile = tileViews[beforeCancel[6]].Element.worldBound.center;
                SendDown(firstTile);
                Require(lastPointerId >= 0 && root.HasPointerCapture(lastPointerId),
                    $"tile gesture captures its pointer (point={firstTile}, kind={pointerKind}, id={lastPointerId})");
                SendMove(sixthTile);
                Require(!owner.battle.Hand.SequenceEqual(beforeCancel), "runes move apart during the held gesture before pointer-up");
                SendCancel(sixthTile);
                Require((lastPointerId < 0 || !root.HasPointerCapture(lastPointerId))
                    && owner.battle.Hand.SequenceEqual(beforeCancel), "pointer cancellation releases capture without reordering or consuming tiles");

                yield return new WaitForSecondsRealtime(0.2f);
                firstTile = tileViews[beforeCancel[0]].Element.worldBound.center;
                sixthTile = tileViews[beforeCancel[6]].Element.worldBound.center;
                SendDrag(firstTile, sixthTile);
                Require(!owner.battle.Hand.SequenceEqual(beforeCancel)
                    && owner.battle.Hand.Count == beforeCancel.Length
                    && owner.battle.Hand.Distinct().Count() == beforeCancel.Length,
                    "pointer drag reorders distinct tile instances exactly once");
                yield return new WaitForSecondsRealtime(0.2f);
                var movedRune = tileViews[beforeCancel[0]].Element.worldBound.center;
                var originalFirstSlot = tileViews[beforeCancel[1]].Element.worldBound.center;
                SendDrag(movedRune, originalFirstSlot);
                Require(owner.battle.Hand.SequenceEqual(beforeCancel), "a second direct drag returns a rune to its original position without an undo command");

                SetInputTestHand("СТАЛИ");
                yield return null;
                var newlyFoundCard = PositionTestCard(FindMatch("СТАЛИ"));
                Require(cardAppearances.ContainsKey(newlyFoundCard),
                    "a newly available word card enters the short materializing appearance transition");
                yield return new WaitForSecondsRealtime(0.2f);
                Require(!cardAppearances.ContainsKey(newlyFoundCard),
                    "word card appearance completes without holding input");
                TapWordCard("СТАЛИ");
                Require(HasModal && expandedCard != null, "pointer tap enlarges the same card through the UI Toolkit event route");
                while (expanding) yield return null;
                yield return null;
                yield return CaptureEventFrame("03-card-expanded");
                string originalReading = expandedCard.Q<Label>("reading-label").text;
                var detailScroll = expandedCard.Q<ScrollView>("detail-scroll");
                Vector2 detailStart = detailScroll.worldBound.center;
                float detailOffset = detailScroll.scrollOffset.y;
                SendDrag(detailStart, detailStart + new Vector2(0, -60));
                Require(HasModal && detailScroll.scrollOffset.y > detailOffset,
                    "a vertical gesture scrolls long card details without dismissing the card");
                TapButton("reading-next");
                Require(HasModal && expandedCard.Q<Label>("reading-label").text != originalReading,
                    "an interactive grammar control changes the reading without closing the card");
                SendTap(expandedCard.worldBound.center);
                Require(!HasModal, "a second short tap on the enlarged card closes it");
                SetInputTestHand("МОСТ");
                yield return new WaitForSecondsRealtime(0.05f);
                TapWordCard("МОСТ");
                Require(HasModal, "the card can open again after a rebuild of the hand");
                SendTap(new Vector2(2, 2));
                Require(!HasModal, "tap outside the enlarged card closes it without activating the map");
                yield return null;

                var longWord = owner.catalog.AllWords
                    .Where(word => word.word.Length >= 16 && word.word.All(owner.catalog.IsLetter))
                    .OrderByDescending(word => word.word.Length)
                    .FirstOrDefault();
                Require(longWord != null, "catalog contains a long word for card readability checks");
                SetInputTestHand(longWord.word);
                yield return null;
                var longCard = PositionTestCard(FindMatch(longWord.word));
                Require(longCard.Q<Label>("card-title").text.Contains("\n"),
                    "a long compact card wraps the full word across its title area");
                yield return CaptureEventFrame("07-long-word-compact");
                Expand(FindMatch(longWord.word));
                Require(expandedCard != null, "the long compact card expands into the same shared composition");
                while (expanding) yield return null;
                var longTitle = expandedCard.Q<Label>("card-title");
                Require(longTitle.text == longWord.word
                    && longTitle.worldBound.width > 0
                    && longWord.word.Length * longTitle.resolvedStyle.fontSize * 0.62f <= longTitle.worldBound.width + 2,
                    $"the expanded card shows its full long title without clipping (word={longWord.word}, length={longWord.word.Length}, styleFont={longTitle.style.fontSize.value}, font={longTitle.resolvedStyle.fontSize}, width={longTitle.worldBound.width}, layoutWidth={layout.Width})");
                yield return CaptureEventFrame("07-long-word-card");
                SendTap(new Vector2(2, 2));
                Require(!HasModal, "the long word card closes with the same outside gesture");

                SetInputTestHand("МОСТ");
                yield return new WaitForSecondsRealtime(0.05f);
                var bridgeMatch = FindMatch("МОСТ");
                var bridgeTiles = bridgeMatch.Tiles.ToArray();
                var bridgeCell = FindFreeTestCell();
                TapWordCard("МОСТ");
                while (expanding) yield return null;
                var expandedDetails = expandedCard.Q<ScrollView>("detail-scroll");
                Vector2 expandedCardGrab = ExpandedCardGrabPoint();
                Require(expandedCard != null && expandedDetails != null
                    && !VisibleWorldBound(expandedDetails).Contains(expandedCardGrab),
                    "enlarged card exposes a clear drag handle above its scrolling details");
                SendDrag(expandedCardGrab, owner.CellToPanel(bridgeCell));
                Require(owner.battle.At(bridgeCell)?.Name == "МОСТ"
                    && bridgeTiles.All(tile => !owner.battle.Hand.Contains(tile)),
                    $"dragging an enlarged noun card to a valid cell builds once and consumes its exact tiles (cell={bridgeCell}, target={owner.CellToPanel(bridgeCell)}, placed={owner.battle.At(bridgeCell)?.Name}, hand={owner.battle.Hand.Count}, phase={owner.battle.Phase})");
                Require(lastPointerId < 0 || !root.HasPointerCapture(lastPointerId), "map drop releases pointer after leaving the source card");
                yield return null;
                yield return CaptureEventFrame("04-building-placed");

                var builtBridge = owner.battle.At(bridgeCell);
                int woodBeforeRecall = owner.battle.Wood, goldBeforeRecall = owner.battle.Gold;
                SendDrag(owner.CellToPanel(bridgeCell), handViewport.worldBound.center);
                Require(!owner.battle.Structures.Contains(builtBridge) && owner.battle.Hand.SequenceEqual(bridgeTiles)
                    && owner.battle.Wood == woodBeforeRecall && owner.battle.Gold == goldBeforeRecall,
                    "dragging a current-phase building into the hand restores its exact runes without duplicating resources");
                yield return null;
                yield return CaptureEventFrame("05-building-recalled");
                yield return null;

                SetInputTestHand("МОСТ");
                yield return null;
                int oldStructureCount = owner.battle.Structures.Count;
                int oldTileCount = owner.battle.Hand.Count;
                var rejectedTiles = owner.battle.Hand.ToArray();
                DragWordCard("МОСТ", owner.CellToPanel(owner.battle.Entrances[0]));
                Require(owner.battle.Structures.Count == oldStructureCount && owner.battle.Hand.Count == oldTileCount
                    && rejectedTiles.All(tile => owner.battle.Hand.Contains(tile)),
                    "an invalid card target returns the card without spending runes or changing the field");
                yield return null;

                SetInputTestHand("МОСТ");
                yield return null;
                bridgeMatch = FindMatch("МОСТ");
                bridgeTiles = bridgeMatch.Tiles.ToArray();
                bridgeCell = FindFreeTestCell();
                DragWordCard("МОСТ", owner.CellToPanel(bridgeCell));
                Require(owner.battle.Structures.Count == oldStructureCount + 1
                    && owner.battle.Hand.Count == oldTileCount - 4 && bridgeTiles.All(tile => !owner.battle.Hand.Contains(tile))
                    && owner.battle.At(bridgeCell)?.Name == "МОСТ",
                    "dragging a compact noun card to a valid target materializes it once");
                yield return null;

                SetInputTestHand("МОСТ");
                yield return new WaitForSecondsRealtime(0.05f);
                var mobileTowerMatch = FindMatch("МОСТ");
                var mobileTowerTiles = mobileTowerMatch.Tiles.ToArray();
                towerCell = FindFreeTestCell();
                DragWordCard("МОСТ", owner.CellToPanel(towerCell));
                var mobileTower = owner.battle.At(towerCell);
                Require(mobileTower != null, $"second tower fixture is built from a compact card for modifier and recall gestures (cell={towerCell}, target={owner.CellToPanel(towerCell)}, structureCount={owner.battle.Structures.Count}, hand={owner.battle.Hand.Count}, phase={owner.battle.Phase}, matches={cardMatches.Count}, pointer={pointerKind})");

                SetInputTestHand("СТРЕЛЯЮЩАЯ");
                yield return null;
                var modMatch = FindMatch("СТРЕЛЯЮЩАЯ");
                var modTiles = modMatch.Tiles.ToArray();
                TapWordCard("СТРЕЛЯЮЩАЯ");
                while (expanding) yield return null;
                int modReadingIndex = Array.FindIndex(modMatch.Word.readings, reading => reading.IsMod);
                Require(modReadingIndex >= 0, "fixture word has a modifier reading");
                while (readingIndex != modReadingIndex) TapButton("reading-next");
                yield return null;
                SendDrag(ExpandedCardGrabPoint(), owner.CellToPanel(towerCell));
                Require(owner.mobileModTarget == mobileTower && owner.intent == Intent.ModSlot,
                    "dragging the selected grammar reading onto a compatible tower opens its slot choices");
                yield return null;
                yield return CaptureEventFrame("06-modifier-slots");
                string slotName = FindButton("pending-mod-slot-0").name;
                TapButton(slotName);
                Require(mobileTower.Mods.Any(mod => mod != null) && owner.battle.Hand.Count == 0
                    && modTiles.All(tile => !owner.battle.Hand.Contains(tile)),
                    $"a pointer click applies the modifier once through the existing battle simulation (mods={string.Join(",", mobileTower.Mods.Select(mod => mod?.Word.word ?? "-"))}, hand={owner.battle.Hand.Count}, exactTilesConsumed={modTiles.All(tile => !owner.battle.Hand.Contains(tile))}, pending={owner.mobileActionMatch?.Word.word ?? "none"}, target={owner.mobileModTarget?.Name ?? "none"}, intent={owner.intent}, notice={owner.notice}, slot={FindButton(slotName).worldBound})");
                yield return new WaitForSecondsRealtime(0.36f);
                yield return CaptureEventFrame("06-modifier-applied");

                var allTowerTiles = mobileTowerTiles.Concat(modTiles).ToArray();
                int resourceWood = owner.battle.Wood, resourceGold = owner.battle.Gold;
                SendDrag(owner.CellToPanel(towerCell), handViewport.worldBound.center);
                Require(!owner.battle.Structures.Contains(mobileTower) && allTowerTiles.All(owner.battle.Hand.Contains)
                    && owner.battle.Hand.Distinct().Count() == allTowerTiles.Length
                    && owner.battle.Wood == resourceWood && owner.battle.Gold == resourceGold,
                    "recalling a prepared tower also returns its dependent modifier runes exactly once");
                yield return null;

                SetInputTestHand("ВЗРЫВАЯ");
                yield return null;
                var spellMatch = FindMatch("ВЗРЫВАЯ");
                var spellCard = PositionTestCard(spellMatch);
                yield return null;
                Vector2 spellCardCenter = spellCard.worldBound.center;
                Vector2 reservePoint = FindElement("spell-reserve").worldBound.center;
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

                Debug.Log("ZASTAVA UI EVENTS: PASS modal ownership/outside/Escape; live rune reorder/cancel/reverse/scroll/30 tiles; compact and enlarged card gestures; reading selection; building recall with modifier runes; invalid targets; spell reserve/cast; no duplicate action.");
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
                var point = card.worldBound.center;
                Require(!float.IsNaN(point.x) && !float.IsNaN(point.y)
                    && !float.IsInfinity(point.x) && !float.IsInfinity(point.y),
                    $"card {word} receives finite pointer bounds (rect={card.worldBound}, layout={card.layout}, strip={cardsRegion.worldBound})");
                SendTap(point);
            }

            private Vector2 ExpandedCardGrabPoint() => new Vector2(expandedCard.worldBound.center.x,
                expandedCard.worldBound.yMin + Mathf.Min(72, expandedCard.worldBound.height * 0.18f));

            private void DragWordCard(string word, Vector2 destination)
            {
                var card = PositionTestCard(FindMatch(word));
                SendDrag(card.worldBound.center, destination);
            }

            private void TapButton(string name)
            {
                var button = buttons.FirstOrDefault(element => element.name == name && IsVisibleInHierarchy(element));
                if (button == null) throw new InvalidOperationException("UI event regression cannot find active button " + name + ".");
                pointerTestAction = name;
                SendTap(button.worldBound.center);
                pointerTestAction = null;
            }

            private void SendTap(Vector2 point)
            {
                SendDown(point);
                Require(lastPointerId >= 0 && root.HasPointerCapture(lastPointerId),
                    $"pointer down acquires UI Toolkit capture (action={pointerTestAction}, point={point}, kind={pointerKind}, button={pressedElement?.name}, inspector={inspector.worldBound}/{inspector.resolvedStyle.display}, modal={modalRoot?.name}, selected={owner.selected?.Name}, id={lastPointerId})");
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

        }
    }
}

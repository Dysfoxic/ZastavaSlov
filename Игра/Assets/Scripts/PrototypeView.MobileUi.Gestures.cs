using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private sealed partial class MobileHud
        {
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
                modalPointerStartedInside = false;
                moved = false;
                pressPoint = lastPoint = point;
                heldRunePoint = point;
                pressedElement = null;
                pressedTile = null;
                pressedBuilding = null;
                pressedMatch = null;
                pressedSpell = null;
                pointerKind = PointerKind.None;
                pressedButtonScope = null;
                if (HasModal)
                {
                    modalPointerStartedInside = IsModalContentPoint(point);
                    pressedButtonScope = modalRoot;
                    pressedElement = FindButtonAt(point, modalRoot);
                    if (pressedElement != null)
                        pointerKind = PointerKind.Button;
                    else if (!modalPointerStartedInside)
                        pointerKind = PointerKind.ModalOutside;
                    else if (expandedCard != null && IsPointVisibleWithin(expandedCard, point))
                    {
                        pressedElement = expandedCard;
                        pressedMatch = expandedMatch;
                        var detailScroll = expandedCard.Q<ScrollView>("detail-scroll");
                        pointerKind = detailScroll != null && IsPointVisibleWithin(detailScroll, point)
                            ? PointerKind.ExpandedScroll : PointerKind.ExpandedCard;
                        expandedDragStartRect = ToRootLocal(expandedCard.worldBound);
                    }
                    else
                        pointerKind = PointerKind.ModalScroll;
                    pointerCapturedByUi = true;
                    return;
                }
                if (owner.selected != null && IsPointVisibleWithin(inspector, point))
                {
                    pressedButtonScope = inspector;
                    pressedElement = FindButtonAt(point, inspector);
                    pointerKind = pressedElement == null ? PointerKind.ModalScroll : PointerKind.Button;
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
                if (IsSpellReservePoint(point))
                {
                    pointerKind = PointerKind.DropZone;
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
                    if (!IsPointVisibleWithin(entry.Value.Element, point)) continue;
                    pressedElement = entry.Value.Element;
                    pressedTile = entry.Key;
                    pointerKind = PointerKind.Tile;
                    pointerCapturedByUi = true;
                    owner.battle.BeginHandReorder();
                    entry.Value.SetLifted(true, 0);
                    audio.Play(MobileUiSound.Stone);
                    return;
                }
                if (IsVisibleInHierarchy(handViewport) && handViewport.worldBound.Contains(point))
                {
                    pointerKind = PointerKind.HandScroll;
                    pointerCapturedByUi = true;
                    handScrollStartRow = visibleHandRow;
                    return;
                }
                if (owner.battle.Phase == Phase.Preparation && owner.TryGetCellAtPanelPoint(point, out var mapCell)
                    && owner.battle.At(mapCell) is Structure structure)
                {
                    pressedBuilding = structure;
                    pressedElement = mapRegion;
                    pointerKind = PointerKind.Building;
                    pointerCapturedByUi = true;
                    audio.Play(MobileUiSound.Stone);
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
                if (pointerKind == PointerKind.Tile)
                {
                    heldRunePoint = point;
                    if (moved && pointerKind == PointerKind.Tile)
                    {
                        Vector2 motion = point - pressPoint;
                        if (Mathf.Abs(motion.y) > Mathf.Abs(motion.x) * 1.15f)
                        {
                            owner.battle.CancelHandReorder();
                            pointerKind = PointerKind.HandScroll;
                            handScrollStartRow = visibleHandRow;
                        }
                    }
                    if (pointerKind == PointerKind.Tile && moved && delta.sqrMagnitude > 0.25f)
                    {
                        int target = FindNearestTileIndex(point, pressedTile);
                        int from = owner.battle.Hand.IndexOf(pressedTile);
                        if (from >= 0 && target >= 0 && from != target
                            && owner.battle.MoveHandTile(pressedTile, target))
                        {
                            handRevision = owner.battle.HandRevision;
                            RenderHand();
                        }
                    }
                }
                if (pointerKind == PointerKind.HandScroll && moved)
                {
                    float tileSize = Mathf.Min(layout.TileSize, Mathf.Max(36, (Mathf.Min(layout.Width, 720) - 48) / 7f - 4));
                    int rows = Mathf.Max(2, (owner.battle.Hand.Count + 6) / 7);
                    visibleHandRow = Mathf.Clamp(handScrollStartRow + Mathf.RoundToInt((pressPoint.y - point.y) / (tileSize + 4)),
                        0, Mathf.Max(0, rows - 2));
                    RenderHand();
                }
                if (pointerKind == PointerKind.Card && moved)
                {
                    Vector2 motion = point - pressPoint;
                    if (Mathf.Abs(motion.x) > Mathf.Abs(motion.y) * 1.15f && cardsRegion.worldBound.Contains(point))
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
                        if (liftedCard == null) BeginCardLift();
                        FollowLiftedCard(point);
                        owner.UpdateMobileDropPreview(point);
                    }
                }
                if (pointerKind == PointerKind.ExpandedCard && moved)
                    FollowExpandedCard(point);
                if (pointerKind == PointerKind.ExpandedScroll && moved)
                {
                    var scroll = expandedCard == null ? null : expandedCard.Q<ScrollView>("detail-scroll");
                    if (scroll != null) scroll.scrollOffset += new Vector2(0, -delta.y);
                }
                if (pointerKind == PointerKind.ModalScroll && moved)
                {
                    var scroll = modalRoot == null ? null : modalRoot.Q<ScrollView>();
                    if (scroll != null) scroll.scrollOffset += new Vector2(0, -delta.y);
                }
                if (pointerKind == PointerKind.Building && moved)
                {
                    owner.mobileBuildingDrag = pressedBuilding;
                    owner.mobileHoveredCell = owner.TryGetCellAtPanelPoint(point, out var targetCell)
                        && owner.battle.CanPlace(targetCell) ? targetCell : (Vector2Int?)null;
                    ShowGhost(pressedBuilding?.Name ?? "");
                }
                if (pointerKind == PointerKind.Spell && moved)
                    ShowGhost(pressedSpell?.Word.word ?? "");
                if (pointerKind == PointerKind.CardScroll)
                {
                    cardsOffset = Mathf.Max(0, cardsOffset - delta.x);
                    PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
                }
                if (dragGhost.style.display == DisplayStyle.Flex)
                {
                    Vector2 local = contentRoot.WorldToLocal(point);
                    bool cardGhost = pointerKind == PointerKind.Card || pointerKind == PointerKind.Spell;
                    float width = cardGhost ? BattleLayout.MobileCardWidth : Mathf.Clamp(layout.TileSize + 2, 38, 55);
                    float height = cardGhost ? BattleLayout.MobileCardHeight : width;
                    dragGhost.style.left = local.x - width / 2;
                    dragGhost.style.top = local.y - height / 2;
                    dragGhost.style.width = width;
                    dragGhost.style.height = height;
                    dragGhost.style.rotate = new Rotate(new Angle(Mathf.Clamp(delta.x * 0.14f, -10, 10)
                        * MobileUiMotion.Intensity, AngleUnit.Degree));
                    dragGhost.style.color = Ink;
                }
                lastPoint = point;
            }

            private void BeginCardLift()
            {
                if (pressedElement == null || pressedElement.parent == null) return;
                liftedCard = pressedElement;
                liftedCardParent = liftedCard.parent;
                liftedCardIndex = liftedCardParent.hierarchy.IndexOf(liftedCard);
                liftedCardOrigin = ToRootLocal(liftedCard.worldBound);
                liftedCard.RemoveFromHierarchy();
                contentRoot.Add(liftedCard);
                SetRect(liftedCard, liftedCardOrigin);
                liftedCard.BringToFront();
                audio.Play(MobileUiSound.Paper);
            }

            private void FollowLiftedCard(Vector2 point)
            {
                if (liftedCard == null) return;
                Vector2 local = contentRoot.WorldToLocal(point);
                float width = BattleLayout.MobileCardWidth;
                float height = BattleLayout.MobileCardHeight;
                SetRect(liftedCard, new Rect(local.x - width / 2, local.y - height / 2, width, height));
                liftedCard.style.rotate = new Rotate(new Angle(Mathf.Clamp((point.x - pressPoint.x) * 0.035f, -8, 8)
                    * MobileUiMotion.Intensity, AngleUnit.Degree));
            }

            private void FollowExpandedCard(Vector2 point)
            {
                if (expandedCard == null) return;
                expandedCardDragging = true;
                Vector2 local = contentRoot.WorldToLocal(point);
                float progress = Mathf.Clamp01(Vector2.Distance(pressPoint, point) / 150f);
                progress = progress * progress * (3 - 2 * progress);
                Rect compact = new Rect(local.x - BattleLayout.MobileCardWidth / 2,
                    local.y - BattleLayout.MobileCardHeight / 2, BattleLayout.MobileCardWidth, BattleLayout.MobileCardHeight);
                Rect current = new Rect(Mathf.Lerp(expandedDragStartRect.x, compact.x, progress),
                    Mathf.Lerp(expandedDragStartRect.y, compact.y, progress),
                    Mathf.Lerp(expandedDragStartRect.width, compact.width, progress),
                    Mathf.Lerp(expandedDragStartRect.height, compact.height, progress));
                SetRect(expandedCard, current);
                expandedCard.style.rotate = new Rotate(new Angle(Mathf.Clamp((point.x - pressPoint.x) * 0.035f, -8, 8)
                    * MobileUiMotion.Intensity, AngleUnit.Degree));
                if (progress > 0.45f)
                    expandedCard.Q<VisualElement>("card-detail").style.display = DisplayStyle.None;
            }

            private void ReturnLiftedCard(bool animate)
            {
                if (liftedCard == null) return;
                if (!animate || liftedCardParent == null)
                {
                    liftedCard.RemoveFromHierarchy();
                    if (liftedCardParent != null)
                        liftedCardParent.hierarchy.Insert(Mathf.Clamp(liftedCardIndex, 0, liftedCardParent.childCount), liftedCard);
                    liftedCard.style.rotate = new Rotate(new Angle(0, AngleUnit.Degree));
                    liftedCard = null;
                    liftedCardParent = null;
                    PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
                    return;
                }
                returningCard = liftedCard;
                returningCardParent = liftedCardParent;
                returningCardIndex = liftedCardIndex;
                returningCardFrom = ToRootLocal(returningCard.worldBound);
                returningCardTo = liftedCardOrigin;
                returningCardStarted = Time.unscaledTime;
                liftedCard = null;
                liftedCardParent = null;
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
                    entry.Value.SetHighlighted(highlightedTiles.Contains(entry.Key));
            }

            private void EndPointer(Vector2 point)
            {
                if (!pointerHeld) return;
                pointerHeld = false;
                if (pointerCapturedByUi)
                    suppressWorldClickFrame = Time.frameCount;
                dragGhost.style.display = DisplayStyle.None;
                if (pointerKind == PointerKind.Button && pressedElement != null)
                {
                    if (FindButtonAt(point, pressedButtonScope) == pressedElement
                        && actions.TryGetValue(pressedElement, out var action))
                        action?.Invoke();
                }
                else if (pointerKind == PointerKind.ModalOutside)
                {
                    if (!moved && !IsModalContentPoint(point)) CloseModal();
                }
                else if (pointerKind == PointerKind.ExpandedCard)
                {
                    if (moved && expandedCardDragging)
                    {
                        bool applied = owner.ApplyMobileCard(expandedMatch, readingIndex, point);
                        if (!applied)
                            owner.SetNotice("Недопустимая цель. Буквы остались в руке.");
                        HideExpanded(false);
                    }
                    else
                        HideExpanded(true);
                }
                else if (pointerKind == PointerKind.ExpandedScroll)
                {
                    if (!moved) HideExpanded(true);
                }
                else if (pointerKind == PointerKind.Tile && pressedTile != null)
                {
                    bool changed = owner.battle.CommitHandReorder();
                    if (tileViews.TryGetValue(pressedTile, out var rune)) rune.SetLifted(false, 0);
                    handRevision = -1;
                    RefreshWordsAndTiles();
                    if (changed)
                    {
                        owner.SetNotice("Плитка переставлена.");
                        audio.Play(MobileUiSound.Contact);
                    }
                }
                else if (pointerKind == PointerKind.Card && pressedMatch != null)
                {
                    if (!moved)
                        Expand(pressedMatch);
                    else if (pressedMatch.Word.readings.Length > 1)
                    {
                        ReturnLiftedCard(false);
                        PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
                        Expand(pressedMatch);
                    }
                    else if (owner.ApplyMobileCard(pressedMatch, 0, point))
                    {
                        if (owner.mobileActionMatch == pressedMatch)
                            ReturnLiftedCard(false);
                        else
                        {
                            liftedCard?.RemoveFromHierarchy();
                            liftedCard = null;
                            liftedCardParent = null;
                            handRevision = -1;
                            RefreshWordsAndTiles();
                        }
                    }
                    else
                    {
                        ReturnLiftedCard(true);
                        owner.SetNotice("Недопустимая цель. Карта вернулась в руку.");
                    }
                }
                else if (pointerKind == PointerKind.Building && pressedBuilding != null)
                {
                    owner.mobileBuildingDrag = null;
                    owner.mobileHoveredCell = null;
                    if (!moved)
                        owner.selected = pressedBuilding;
                    else if (IsHandPoint(point))
                    {
                        if (owner.battle.ReturnCurrentPreparationBuilding(pressedBuilding))
                        {
                            owner.selected = null;
                            handRevision = -1;
                            owner.SetNotice("Постройка разобрана обратно в руны.");
                            audio.Play(MobileUiSound.Contact);
                        }
                        else
                            owner.SetNotice("Возврат возможен для здания этой подготовки, если в руке хватает места.");
                    }
                    else if (owner.TryGetCellAtPanelPoint(point, out var targetCell)
                        && owner.battle.Move(pressedBuilding, targetCell))
                    {
                        owner.selected = pressedBuilding;
                        owner.SetNotice("Постройка перемещена.");
                    }
                    else
                        owner.SetNotice("Клетка недоступна или не хватает золота.");
                }
                else if (pointerKind == PointerKind.Spell && pressedSpell != null)
                {
                    if (moved && owner.IsPointInMap(point))
                        owner.CastMobileSpell(pressedSpell, point);
                    else if (!moved)
                        owner.ArmMobileSpell(pressedSpell);
                }
                if (liftedCard != null)
                    ReturnLiftedCard(true);
                ResetPointerState();
            }

            private bool IsModalContentPoint(Vector2 point) => modalRoot != null
                && IsPointVisibleWithin(modalRoot, point);

            private void ResetPointerState()
            {
                pointerKind = PointerKind.None;
                pointerCapturedByUi = false;
                modalPointerStartedInside = false;
                lastPointerId = -1;
                pressedButtonScope = null;
                owner.mobileDragMatch = null;
                owner.mobileHoveredCell = null;
                owner.mobileBuildingDrag = null;
                if (expandedMatch == null) Highlight(null);
                pressedElement = null;
                pressedTile = null;
                pressedBuilding = null;
                pressedMatch = null;
                pressedSpell = null;
            }

            private void CancelPointer()
            {
                if (!pointerHeld) return;
                int cancelledPointerId = lastPointerId;
                pointerHeld = false;
                if (pointerCapturedByUi)
                    suppressWorldClickFrame = Time.frameCount;
                dragGhost.style.display = DisplayStyle.None;
                if (pointerKind == PointerKind.Tile || pointerKind == PointerKind.HandScroll)
                {
                    owner.battle.CancelHandReorder();
                    if (pressedTile != null && tileViews.TryGetValue(pressedTile, out var rune)) rune.SetLifted(false, 0);
                    handRevision = -1;
                    RefreshWordsAndTiles();
                }
                if (liftedCard != null) ReturnLiftedCard(true);
                if (pointerKind == PointerKind.ExpandedCard || pointerKind == PointerKind.ExpandedScroll)
                    HideExpanded(false);
                owner.mobileBuildingDrag = null;
                owner.mobileHoveredCell = null;
                ResetPointerState();
                if (cancelledPointerId >= 0 && root.HasPointerCapture(cancelledPointerId))
                    root.ReleasePointer(cancelledPointerId);
            }

            private int FindNearestTileIndex(Vector2 point, Tile exclude = null)
            {
                if (tileViews.Count == 0) return -1;
                Tile best = null;
                float distance = float.MaxValue;
                foreach (var entry in tileViews)
                {
                    if (entry.Key == exclude) continue;
                    float current = Vector2.Distance(entry.Value.Element.worldBound.center, point);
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

        }
    }
}

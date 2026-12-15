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
                    view.SetHighlighted(false);
                expanding = false;
                overlay.style.display = DisplayStyle.None;
                overlay.pickingMode = PickingMode.Ignore;
                overlay.Clear();
                modalRoot = null;
                RenderCardsAndTiles();
            }

            private void TickAnimation()
            {
                foreach (var appearance in cardAppearances.ToArray())
                {
                    if (appearance.Key.panel == null)
                    {
                        cardAppearances.Remove(appearance.Key);
                        continue;
                    }
                    float amount = Mathf.Clamp01((Time.unscaledTime - appearance.Value) / MobileUiMotion.Duration(0.16f));
                    float eased = amount * amount * (3 - 2 * amount);
                    float intensity = MobileUiMotion.Intensity;
                    appearance.Key.style.opacity = Mathf.Lerp(1 - intensity, 1, eased);
                    float startScale = Mathf.Lerp(1, 0.88f, intensity);
                    appearance.Key.style.scale = new Scale(Vector3.one * Mathf.Lerp(startScale, 1, eased));
                    if (amount >= 1)
                    {
                        appearance.Key.style.opacity = 1;
                        appearance.Key.style.scale = new Scale(Vector3.one);
                        cardAppearances.Remove(appearance.Key);
                    }
                }
                if (returningCard != null)
                {
                    float amount = Mathf.Clamp01((Time.unscaledTime - returningCardStarted) / MobileUiMotion.Duration(0.18f));
                    float eased = 1 - Mathf.Pow(1 - amount, 3);
                    Rect reducedMotionStart = new Rect(
                        Mathf.Lerp(returningCardTo.x, returningCardFrom.x, MobileUiMotion.Intensity),
                        Mathf.Lerp(returningCardTo.y, returningCardFrom.y, MobileUiMotion.Intensity),
                        Mathf.Lerp(returningCardTo.width, returningCardFrom.width, MobileUiMotion.Intensity),
                        Mathf.Lerp(returningCardTo.height, returningCardFrom.height, MobileUiMotion.Intensity));
                    var rect = new Rect(Mathf.Lerp(reducedMotionStart.x, returningCardTo.x, eased),
                        Mathf.Lerp(reducedMotionStart.y, returningCardTo.y, eased),
                        Mathf.Lerp(reducedMotionStart.width, returningCardTo.width, eased),
                        Mathf.Lerp(reducedMotionStart.height, returningCardTo.height, eased));
                    SetRect(returningCard, rect);
                    if (amount >= 1)
                    {
                        returningCard.RemoveFromHierarchy();
                        if (returningCardParent != null)
                            returningCardParent.hierarchy.Insert(Mathf.Clamp(returningCardIndex, 0, returningCardParent.childCount), returningCard);
                        returningCard.style.rotate = new Rotate(new Angle(0, AngleUnit.Degree));
                        returningCard = null;
                        returningCardParent = null;
                        PositionCards(layout, Mathf.Min(layout.Width, 720), (layout.Width - Mathf.Min(layout.Width, 720)) / 2);
                    }
                }
                if (expanding && expandedCard != null)
                {
                    float amount = Mathf.Clamp01((Time.unscaledTime - animationStart) / MobileUiMotion.Duration(0.22f));
                    amount = amount * amount * (3 - 2 * amount);
                    Rect reducedMotionStart = new Rect(
                        Mathf.Lerp(animationTo.x, expandedFrom.x, MobileUiMotion.Intensity),
                        Mathf.Lerp(animationTo.y, expandedFrom.y, MobileUiMotion.Intensity),
                        Mathf.Lerp(animationTo.width, expandedFrom.width, MobileUiMotion.Intensity),
                        Mathf.Lerp(animationTo.height, expandedFrom.height, MobileUiMotion.Intensity));
                    var rect = new Rect(Mathf.Lerp(reducedMotionStart.x, animationTo.x, amount),
                        Mathf.Lerp(reducedMotionStart.y, animationTo.y, amount),
                        Mathf.Lerp(reducedMotionStart.width, animationTo.width, amount),
                        Mathf.Lerp(reducedMotionStart.height, animationTo.height, amount));
                    SetRect(expandedCard, rect);
                    if (amount >= 1) expanding = false;
                }
                foreach (var fly in flyingTiles.ToArray())
                {
                    float amount = Mathf.Clamp01((Time.unscaledTime - fly.Started) / MobileUiMotion.Duration(0.32f));
                    amount = amount * amount * (3 - 2 * amount);
                    Vector2 reducedMotionStart = Vector2.Lerp(fly.To, fly.From, MobileUiMotion.Intensity);
                    Vector2 point = Vector2.Lerp(reducedMotionStart, fly.To, amount);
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
                AnimateWordToPoint(match, owner.CellToPanel(destination));
            }

            public void AnimateWordToReserve(HandWordMatch match)
            {
                AnimateWordToPoint(match, FindElement("spell-reserve").worldBound.center);
            }

            private void AnimateWordToPoint(HandWordMatch match, Vector2 targetPanelPoint)
            {
                foreach (var tile in match.Tiles)
                {
                    if (!tileViews.TryGetValue(tile, out var view)) continue;
                    Rect bounds = ToRootLocal(view.Element.worldBound);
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
                    Vector2 cell = targetPanelPoint;
                    var startOffset = contentRoot.worldBound.position;
                    Vector2 to = cell - startOffset;
                    flyingTiles.Add(new FlyingTile { Element = flyer, From = from, To = to, Started = Time.unscaledTime });
                }
            }

            private Rect ToRootLocal(Rect panelRect)
            {
                Vector2 topLeft = contentRoot.WorldToLocal(panelRect.position);
                Vector2 bottomRight = contentRoot.WorldToLocal(panelRect.position + panelRect.size);
                return Rect.MinMaxRect(topLeft.x, topLeft.y, bottomRight.x, bottomRight.y);
            }

        }
    }
}

using UnityEngine;
using UnityEngine.UIElements;

namespace Zastava
{
    internal sealed class RuneTileView
    {
        private static readonly Color Ink = new Color32(23, 33, 30, 255);
        private static readonly Color Stone = new Color32(221, 216, 198, 255);
        private static readonly Color Highlight = new Color32(242, 228, 185, 255);
        private static readonly Color Amber = new Color32(237, 191, 110, 255);

        public readonly VisualElement Element;
        public readonly VisualElement Surface;
        public readonly Tile Tile;

        private RuneTileView(Tile tile, float size, int baseCost, int upgrade, bool highlighted)
        {
            Tile = tile;
            Element = new VisualElement { name = "rune-tile", userData = tile, pickingMode = PickingMode.Position };
            Element.style.position = Position.Absolute;
            Element.style.width = size;
            Element.style.height = size;

            var shadowWide = new VisualElement { name = "rune-shadow-wide", pickingMode = PickingMode.Ignore };
            shadowWide.style.position = Position.Absolute;
            shadowWide.style.left = 3;
            shadowWide.style.top = 5;
            shadowWide.style.width = size - 1;
            shadowWide.style.height = size - 1;
            shadowWide.style.backgroundColor = new Color(0.02f, 0.025f, 0.02f, 0.10f);
            shadowWide.style.borderTopLeftRadius = 11;
            shadowWide.style.borderTopRightRadius = 11;
            shadowWide.style.borderBottomLeftRadius = 11;
            shadowWide.style.borderBottomRightRadius = 11;
            Element.Add(shadowWide);

            var shadowNear = new VisualElement { name = "rune-shadow-near", pickingMode = PickingMode.Ignore };
            shadowNear.style.position = Position.Absolute;
            shadowNear.style.left = 2;
            shadowNear.style.top = 3;
            shadowNear.style.width = size - 1;
            shadowNear.style.height = size - 1;
            shadowNear.style.backgroundColor = new Color(0.02f, 0.025f, 0.02f, 0.18f);
            shadowNear.style.borderTopLeftRadius = 10;
            shadowNear.style.borderTopRightRadius = 10;
            shadowNear.style.borderBottomLeftRadius = 10;
            shadowNear.style.borderBottomRightRadius = 10;
            Element.Add(shadowNear);

            Surface = new VisualElement { name = "rune-stone", pickingMode = PickingMode.Ignore };
            Surface.style.position = Position.Absolute;
            Surface.style.left = 0;
            Surface.style.top = 0;
            Surface.style.width = size;
            Surface.style.height = size;
            Surface.style.backgroundColor = highlighted ? Highlight : Stone;
            Surface.style.borderTopLeftRadius = 9;
            Surface.style.borderTopRightRadius = 9;
            Surface.style.borderBottomLeftRadius = 9;
            Surface.style.borderBottomRightRadius = 9;
            Surface.style.borderTopWidth = 2;
            Surface.style.borderLeftWidth = 2;
            Surface.style.borderRightWidth = 2;
            Surface.style.borderBottomWidth = 4;
            Surface.style.borderTopColor = highlighted ? Amber : (Color)new Color32(250, 245, 225, 255);
            Surface.style.borderLeftColor = highlighted ? Amber : (Color)new Color32(187, 180, 161, 255);
            Surface.style.borderRightColor = highlighted ? Amber : (Color)new Color32(169, 161, 144, 255);
            Surface.style.borderBottomColor = (Color)new Color32(128, 119, 101, 255);
            Element.Add(Surface);

            var glyph = Label("rune-glyph", tile.Letter.ToString(),
                Mathf.Clamp(Mathf.RoundToInt(size * 0.5f), 18, 26), Ink, true);
            glyph.style.position = Position.Absolute;
            SetRect(glyph, new Rect(0, 0, size, size - 17));

            var cost = Label("rune-base-cost", baseCost + "◆", 11, new Color32(65, 57, 43, 255), true);
            cost.style.unityTextAlign = TextAnchor.MiddleLeft;
            SetRect(cost, new Rect(size * 0.05f, size - 18, size * 0.45f, 15));

            var bonus = Label("rune-upgrade-bonus", "+" + upgrade, 10, Ink, true);
            bonus.style.backgroundColor = Amber;
            bonus.style.borderTopLeftRadius = 5;
            bonus.style.borderTopRightRadius = 5;
            bonus.style.borderBottomLeftRadius = 5;
            bonus.style.borderBottomRightRadius = 5;
            SetRect(bonus, new Rect(size * 0.53f, size - 18, size * 0.43f, 15));
        }

        public static RuneTileView Create(Tile tile, float size, int baseCost, int upgrade, bool highlighted) =>
            new RuneTileView(tile, size, baseCost, upgrade, highlighted);

        public void SetHighlighted(bool highlighted)
        {
            Surface.style.backgroundColor = highlighted ? Highlight : Stone;
            Surface.style.borderTopColor = highlighted ? Amber : (Color)new Color32(250, 245, 225, 255);
            Surface.style.borderLeftColor = highlighted ? Amber : (Color)new Color32(187, 180, 161, 255);
            Surface.style.borderRightColor = highlighted ? Amber : (Color)new Color32(169, 161, 144, 255);
        }

        public void SetLifted(bool lifted, float tilt)
        {
            if (lifted) Element.BringToFront();
            Surface.style.top = lifted ? -7 : 0;
            Surface.style.left = lifted ? -2 : 0;
            Surface.style.rotate = new Rotate(new Angle(lifted ? tilt : 0, AngleUnit.Degree));
        }

        private Label Label(string name, string text, int size, Color color, bool bold)
        {
            var label = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.color = color;
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.overflow = Overflow.Hidden;
            Surface.Add(label);
            return label;
        }

        private static void SetRect(VisualElement element, Rect rect)
        {
            element.style.left = rect.x;
            element.style.top = rect.y;
            element.style.width = rect.width;
            element.style.height = rect.height;
        }
    }
}

using UnityEngine;

namespace Zastava
{
    internal readonly struct BattleLayout
    {
        public readonly bool Compact;
        public readonly bool MobileFirst;
        public readonly float Scale, Width, Height;
        public readonly Rect Board, BoardViewport, Header, Cards, Dock, Inspector;
        public readonly int HandColumns, TileSize;

        public BattleLayout(float screenWidth, float screenHeight, bool fighting, bool mobileFirst = false)
        {
            MobileFirst = mobileFirst;
            Compact = screenWidth < 1040 || screenWidth / screenHeight < 1.4f;
            if (mobileFirst)
            {
                Scale = 1;
                Width = screenWidth;
                Height = screenHeight;
                Header = new Rect(0, 0, Width, Mathf.Clamp(Height * 0.10f, 68, 104));
                Dock = new Rect(0, Height - Mathf.Clamp(Height * 0.25f, 184, 276), Width,
                    Mathf.Clamp(Height * 0.25f, 184, 276));
                Cards = new Rect(0, Dock.y - Mathf.Clamp(Height * 0.10f, 72, 96), Width,
                    Mathf.Clamp(Height * 0.10f, 72, 96));
                BoardViewport = new Rect(0, Header.yMax, Width, Mathf.Max(120, Cards.y - Header.yMax));
                float cell = Mathf.Min(Mathf.Max(1, Width - 20) / Battle.Width,
                    Mathf.Max(1, BoardViewport.height - 16) / Battle.Height);
                float boardWidth = Battle.Width * cell;
                float boardHeight = Battle.Height * cell;
                Board = new Rect((Width - boardWidth) / 2,
                    BoardViewport.y + (BoardViewport.height - boardHeight) / 2, boardWidth, boardHeight);
                Inspector = new Rect(0, Cards.y, Width, Dock.yMax - Cards.y);
                HandColumns = 7;
                TileSize = Mathf.Clamp(Mathf.FloorToInt((Width - 48) / 7f) - 4, 38, 48);
                return;
            }
            Scale = Mathf.Min(screenWidth / (Compact ? 1000 : 1440), screenHeight / (Compact ? 570 : 810));
            Width = screenWidth / Scale;
            Height = screenHeight / Scale;
            HandColumns = Compact ? 7 : Battle.InitialHandLimit;
            TileSize = Compact ? 44 : 38;
            float dockHeight = fighting ? 76 : Compact ? 132 : 122;
            Dock = new Rect(0, Height - dockHeight, Width, dockHeight);
            const float top = 51;
            float fieldHeight = Dock.y - top - 7;
            float step = Mathf.Min((Width - 24) / Battle.Width, fieldHeight / Battle.Height);
            float boardWidth = Battle.Width * step, boardHeight = Battle.Height * step;
            Board = new Rect((Width - boardWidth) / 2, top + (fieldHeight - boardHeight) / 2, boardWidth, boardHeight);
            float panelScale = Mathf.Min(1, fieldHeight / 552);
            Inspector = new Rect(Width - 12 - 425 * panelScale, top, 425 * panelScale, 552 * panelScale);
            Header = new Rect(0, 0, Width, top - 4);
            Cards = Rect.zero;
            BoardViewport = Rect.zero;
        }
    }
}

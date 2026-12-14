using UnityEngine;

namespace Zastava
{
    internal readonly struct BattleLayout
    {
        public readonly bool Compact;
        public readonly float Scale, Width, Height;
        public readonly Rect Board, Dock, Inspector;
        public readonly int HandColumns, TileSize;

        public BattleLayout(float screenWidth, float screenHeight, bool fighting)
        {
            Compact = screenWidth < 1040 || screenWidth / screenHeight < 1.4f;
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
        }
    }
}

using UnityEngine;

namespace Zastava
{
    internal readonly struct BattleLayout
    {
        public const float MobileCardWidth = 82;
        public const float MobileCardHeight = 112;
        public const float MobileCardPitch = 64;
        public const float MobileCardTop = 2;
        public const float MobileCardTitleTop = 3;
        public const float MobileCardTitleHeight = 20;
        public const float MobileCardRoleTop = 24;
        public const float MobileCardRoleHeight = 13;
        public const float MobileCardCostTop = 91;
        public const float MobileCardCostHeight = 15;
        public const float MobileCardTitleWidth = MobileCardWidth - 34;
        public readonly bool Compact;
        public readonly bool MobileFirst;
        public readonly float Scale, Width, Height;
        public readonly Rect Board, BoardViewport, Header, Cards, Dock, Inspector;
        public readonly int HandColumns, TileSize;

        public static float MobileCardTitleFontSize(int length) =>
            Mathf.Clamp(MobileCardTitleWidth / Mathf.Max(1, length) / 0.62f, 8, 14);

        public BattleLayout(float screenWidth, float screenHeight, bool fighting, bool mobileFirst = false, float mobileScale = 1)
        {
            MobileFirst = mobileFirst;
            Compact = screenWidth < 1040 || screenWidth / screenHeight < 1.4f;
            if (mobileFirst)
            {
                Scale = Mathf.Max(0.5f, mobileScale);
                Width = screenWidth / Scale;
                Height = screenHeight / Scale;
                Header = new Rect(0, 0, Width, Mathf.Clamp(Height * 0.10f, 68 / Scale, 104 / Scale));
                float mobileDockHeight = Mathf.Clamp(Height * 0.25f, 184 / Scale, 276 / Scale);
                Dock = new Rect(0, Height - mobileDockHeight, Width, mobileDockHeight);
                float cardsHeight = Mathf.Clamp(Height * 0.14f, 104 / Scale, 124 / Scale);
                Cards = fighting ? new Rect(0, Dock.y, Width, 0)
                    : new Rect(0, Dock.y - cardsHeight, Width, cardsHeight);
                BoardViewport = new Rect(0, Header.yMax, Width, Mathf.Max(120 / Scale, Cards.y - Header.yMax));
                float cell = Mathf.Min(Mathf.Max(1, Width - 20) / Battle.Width,
                    Mathf.Max(1, BoardViewport.height - 16) / Battle.Height);
                float mobileBoardWidth = Battle.Width * cell;
                float mobileBoardHeight = Battle.Height * cell;
                Board = new Rect((Width - mobileBoardWidth) / 2,
                    BoardViewport.y + (BoardViewport.height - mobileBoardHeight) / 2, mobileBoardWidth, mobileBoardHeight);
                float lowerWorkspaceTop = fighting ? Dock.y - cardsHeight : Cards.y;
                Inspector = new Rect(0, lowerWorkspaceTop, Width, Dock.yMax - lowerWorkspaceTop);
                HandColumns = 7;
                TileSize = Mathf.Clamp(Mathf.FloorToInt((Width - 48 / Scale) / 7f - 4 / Scale),
                    Mathf.CeilToInt(38 / Scale), Mathf.FloorToInt(48 / Scale));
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

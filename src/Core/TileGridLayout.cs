using System;

namespace CompanionSuite.Core
{
    /// <summary>Sizes and counts for one state of the roster tile grid. Units are Gauntlet layout units (not pixels).</summary>
    public sealed class TileGridLayoutResult
    {
        public int Columns { get; set; }

        public int Rows { get; set; }

        public int TileWidth { get; set; }

        public int TileHeight { get; set; }

        /// <summary>Grid cell width: the tile plus the gap. The tile is centred in its cell.</summary>
        public int CellWidth { get; set; }

        public int CellHeight { get; set; }

        public int PortraitWidth { get; set; }

        public int PortraitHeight { get; set; }

        /// <summary>True when the rows do not fit the available height even at the best columns: the panel scrolls.</summary>
        public bool NeedsScroll { get; set; }
    }

    /// <summary>
    /// Pure sizing of the roster tile grid. The columns follow the available width; the tiles are as large as fit
    /// (up to a maximum) so a few companions get big busts and many get small ones, down to a minimum tile
    /// width; only when even that does not fit the height does the panel scroll. Engine-free.
    /// </summary>
    public static class TileGridLayout
    {
        public const int MinTileWidth = 150;
        public const int MaxTileWidth = 240;
        public const int Gap = 10;

        /// <summary>Tile width minus portrait width: the free strip each side of the portrait that holds the corner icons.</summary>
        public const int PortraitInset = 52;

        /// <summary>Tile height minus portrait height: top padding, name line, status line and bottom padding.</summary>
        public const int ChromeHeight = 58;

        // Portrait proportions of the vanilla bust (113 x 84).
        private const float PortraitAspect = 84f / 113f;

        public static TileGridLayoutResult Compute(float availableWidth, float availableHeight, int count)
        {
            return Compute(availableWidth, availableHeight, count, MinTileWidth, MaxTileWidth, Gap);
        }

        public static TileGridLayoutResult Compute(float availableWidth, float availableHeight, int count, int minTileWidth, int maxTileWidth, int gap)
        {
            int n = Math.Max(count, 1);
            int maxColumns = Math.Max(1, (int)Math.Floor(availableWidth / (minTileWidth + gap)));
            int limit = Math.Min(n, maxColumns);

            int bestColumns = 0;
            int bestWidth = 0;
            for (int c = 1; c <= limit; c++)
            {
                int width = TileWidthFor(availableWidth, c, maxTileWidth, gap);
                int rows = (n + c - 1) / c;
                bool fits = rows * (TileHeightFor(width) + gap) <= availableHeight;

                // Largest tile wins; on a tie (clamped at the maximum) more columns, so a few tiles fill one row.
                if (fits && width >= bestWidth)
                {
                    bestColumns = c;
                    bestWidth = width;
                }
            }

            bool scroll = bestColumns == 0;
            int columns = scroll ? limit : bestColumns;
            return Build(columns, n, TileWidthFor(availableWidth, columns, maxTileWidth, gap), gap, scroll);
        }

        private static int TileWidthFor(float availableWidth, int columns, int maxTileWidth, int gap)
        {
            return Math.Max(1, Math.Min(maxTileWidth, (int)Math.Floor(availableWidth / columns - gap)));
        }

        private static int PortraitWidthFor(int tileWidth)
        {
            return Math.Max(1, tileWidth - PortraitInset);
        }

        private static int PortraitHeightFor(int tileWidth)
        {
            return (int)Math.Round(PortraitWidthFor(tileWidth) * PortraitAspect);
        }

        private static int TileHeightFor(int tileWidth)
        {
            return PortraitHeightFor(tileWidth) + ChromeHeight;
        }

        private static TileGridLayoutResult Build(int columns, int count, int tileWidth, int gap, bool scroll)
        {
            int tileHeight = TileHeightFor(tileWidth);
            return new TileGridLayoutResult
            {
                Columns = columns,
                Rows = (count + columns - 1) / columns,
                TileWidth = tileWidth,
                TileHeight = tileHeight,
                CellWidth = tileWidth + gap,
                CellHeight = tileHeight + gap,
                PortraitWidth = PortraitWidthFor(tileWidth),
                PortraitHeight = PortraitHeightFor(tileWidth),
                NeedsScroll = scroll,
            };
        }
    }
}

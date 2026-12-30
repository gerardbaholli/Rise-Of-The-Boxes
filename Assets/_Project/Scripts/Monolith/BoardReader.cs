using System;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>What a ball does when it touches down in a column.</summary>
    public enum DropOutcome
    {
        /// <summary>Empty column: the ball is lost.</summary>
        Floor,
        /// <summary>Same colour as the block on top: the connected group breaks.</summary>
        Match,
        /// <summary>Different colour: the ball becomes one more block.</summary>
        Stack,
        /// <summary>Different colour on a full column: the game ends.</summary>
        Over
    }

    /// <summary>
    /// Read-only copy of the board: heights, colours, connected groups, and what a ball would do in a column.
    /// It reads the grid and never writes to it. After the first Refresh it allocates nothing.
    /// </summary>
    public sealed class BoardReader
    {
        private GridObject[] objects = Array.Empty<GridObject>();
        private Material[] colours = Array.Empty<Material>();
        private int[] heights = Array.Empty<int>();

        // Breadth first search. groupCells holds board indices in the order they were reached.
        private int[] groupCells = Array.Empty<int>();
        private int[] groupDistances = Array.Empty<int>();
        private int[] visited = Array.Empty<int>();
        private int visit;

        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <summary>Height of the tallest column, in blocks.</summary>
        public int Top { get; private set; }

        /// <summary>Number of cells found by the last CollectGroup.</summary>
        public int GroupCount { get; private set; }

        public bool IsReady => Width > 0;

        /// <summary>Copies the references of the grid. A colour is looked up only when a cell holds a new object.</summary>
        public void Refresh(GridCell[,] cells)
        {
            if (cells == null)
            {
                Resize(0, 0);
                Top = 0;
                return;
            }

            Resize(cells.GetLength(0), cells.GetLength(1));
            Top = 0;

            for (int column = 0; column < Width; column++)
            {
                int height = 0;
                bool isGrowing = true;

                for (int row = 0; row < Height; row++)
                {
                    int index = column * Height + row;
                    GridObject current = cells[column, row].gridObject;

                    if (!ReferenceEquals(current, objects[index]))
                    {
                        objects[index] = current;
                        colours[index] = current is ColoredBlob blob ? blob.GetColorMaterial() : null;
                    }

                    // Same meaning as GridSystem.GetLowerFreeGridCell: the first free cell from the bottom.
                    if (current is null)
                        isGrowing = false;
                    else if (isGrowing)
                        height++;
                }

                heights[column] = height;
                Top = Math.Max(Top, height);
            }
        }

        public int HeightOf(int column) => heights[column];

        public GridObject ObjectAt(int column, int row) => objects[column * Height + row];

        public Material ColourAt(int column, int row) => colours[column * Height + row];

        /// <summary>Column under a world position: round(atan2(z, x) / 18 degrees), as in GridSystem and in the shaders.</summary>
        public int ColumnAt(Vector3 position)
        {
            if (Width == 0)
                return 0;

            int column = Mathf.RoundToInt(Mathf.Atan2(position.z, position.x) * Mathf.Rad2Deg * Width / 360f);
            return (column % Width + Width) % Width;
        }

        /// <summary>What a ball of this colour would do in this column right now.</summary>
        public DropOutcome Predict(int column, Material ball)
        {
            int height = heights[column];

            if (height == 0)
                return DropOutcome.Floor;

            Material top = colours[column * Height + height - 1];

            // A block without a colour ignores the ball, which is lost as on the floor.
            if (top is null)
                return DropOutcome.Floor;

            if (ReferenceEquals(top, ball))
                return DropOutcome.Match;

            return height >= Height ? DropOutcome.Over : DropOutcome.Stack;
        }

        /// <summary>
        /// Finds the blocks of one colour connected to a cell, with their distance from it. The ring closes on itself:
        /// the last column touches the first. Read the result with GroupColumn, GroupRow and GroupDistance.
        /// </summary>
        public int CollectGroup(int column, int row)
        {
            GroupCount = 0;

            if (column < 0 || column >= Width || row < 0 || row >= Height)
                return 0;

            Material colour = colours[column * Height + row];

            if (colour is null)
                return 0;

            visit++;
            Reach(column, row, 0, colour);

            for (int read = 0; read < GroupCount; read++)
            {
                int c = groupCells[read] / Height;
                int r = groupCells[read] % Height;
                int next = groupDistances[read] + 1;

                Reach(c + 1 == Width ? 0 : c + 1, r, next, colour);
                Reach(c == 0 ? Width - 1 : c - 1, r, next, colour);

                if (r + 1 < Height)
                    Reach(c, r + 1, next, colour);

                if (r > 0)
                    Reach(c, r - 1, next, colour);
            }

            return GroupCount;
        }

        public int GroupColumn(int index) => groupCells[index] / Height;

        public int GroupRow(int index) => groupCells[index] % Height;

        public int GroupDistance(int index) => groupDistances[index];

        private void Reach(int column, int row, int distance, Material colour)
        {
            int index = column * Height + row;

            if (visited[index] == visit || !ReferenceEquals(colours[index], colour))
                return;

            visited[index] = visit;
            groupCells[GroupCount] = index;
            groupDistances[GroupCount] = distance;
            GroupCount++;
        }

        private void Resize(int width, int height)
        {
            if (Width == width && Height == height)
                return;

            Width = width;
            Height = height;
            GroupCount = 0;
            visit = 0;

            int size = width * height;
            objects = new GridObject[size];
            colours = new Material[size];
            heights = new int[width];
            groupCells = new int[size];
            groupDistances = new int[size];
            visited = new int[size];
        }
    }
}

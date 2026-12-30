using System;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>A block that broke: where it was and how far it was from the block that was hit.</summary>
    public struct BrokenBlock
    {
        public int Column;
        public int Row;
        public int Distance;
        public float Wait;
    }

    /// <summary>
    /// What one touch of a ball did, found by comparing the board before and after it. Plain data, reused: no allocation after warm-up.
    /// </summary>
    public sealed class ImpactRecord
    {
        private const float WaveStep = 0.03f;
        private const float WaveLength = 0.24f;

        public BrokenBlock[] Broken = Array.Empty<BrokenBlock>();

        /// <summary>Per column, when the last broken block of that column goes: the blocks above start falling after it. -1 = nothing broke there.</summary>
        public float[] LastWait = Array.Empty<float>();

        public DropOutcome Outcome { get; private set; }
        public Material Colour { get; private set; }

        /// <summary>Column where it happened.</summary>
        public int Column { get; private set; }

        /// <summary>Height of the surface that was touched, in blocks.</summary>
        public int Surface { get; private set; }

        public int BrokenCount { get; private set; }

        /// <summary>
        /// Compares the board before and after a touch. ballColumn is where the ball was: with a match the origin is the broken block nearest to it.
        /// </summary>
        public void Read(BoardReader before, BoardReader after, int ballColumn, Material ballColour, bool isGameOver)
        {
            Resize(before.Width, before.Height);

            Colour = ballColour;
            Column = ballColumn;
            Surface = before.IsReady ? before.HeightOf(ballColumn) : 0;
            Outcome = DropOutcome.Floor;
            BrokenCount = 0;

            for (int column = 0; column < LastWait.Length; column++)
                LastWait[column] = -1f;

            int stackedColumn = -1;

            for (int column = 0; column < before.Width; column++)
            {
                // Blocks only move down inside their column, so the survivors keep their order.
                int survivors = 0;

                for (int row = 0; row < before.Height; row++)
                {
                    GridObject block = before.ObjectAt(column, row);

                    if (block is null)
                        continue;

                    if (survivors < after.Height && ReferenceEquals(after.ObjectAt(column, survivors), block))
                        survivors++;
                    else
                        Broken[BrokenCount++] = new BrokenBlock { Column = column, Row = row };
                }

                if (survivors < after.Height && after.ObjectAt(column, survivors) is not null)
                {
                    stackedColumn = column;
                    Surface = survivors;
                }
            }

            if (BrokenCount > 0)
            {
                Outcome = DropOutcome.Match;
                SortByDistance(before, ballColumn);
            }
            else if (stackedColumn >= 0)
            {
                Outcome = DropOutcome.Stack;
                Column = stackedColumn;
            }
            else if (isGameOver && Surface >= before.Height && Surface > 0)
            {
                Outcome = DropOutcome.Over;
            }
        }

        /// <summary>The wave starts from the block that was hit: distance along the group, one step every 0.03 s, 0.24 s at most.</summary>
        private void SortByDistance(BoardReader before, int ballColumn)
        {
            int origin = 0;
            int bestScore = int.MaxValue;

            for (int i = 0; i < BrokenCount; i++)
            {
                int offset = Mathf.Abs(Broken[i].Column - ballColumn);
                offset = Mathf.Min(offset, before.Width - offset);

                // The nearest column first, then the highest block.
                int score = offset * (before.Height + 1) - Broken[i].Row;

                if (score < bestScore)
                {
                    bestScore = score;
                    origin = i;
                }
            }

            Column = Broken[origin].Column;
            Surface = Broken[origin].Row + 1;

            before.CollectGroup(Column, Broken[origin].Row);
            int farthest = 1;

            for (int i = 0; i < BrokenCount; i++)
            {
                for (int k = 0; k < before.GroupCount; k++)
                {
                    if (before.GroupColumn(k) == Broken[i].Column && before.GroupRow(k) == Broken[i].Row)
                    {
                        Broken[i].Distance = before.GroupDistance(k);
                        farthest = Mathf.Max(farthest, Broken[i].Distance);
                        break;
                    }
                }
            }

            float step = Mathf.Min(WaveStep, WaveLength / farthest);

            for (int i = 0; i < BrokenCount; i++)
            {
                Broken[i].Wait = Broken[i].Distance * step;
                LastWait[Broken[i].Column] = Mathf.Max(LastWait[Broken[i].Column], Broken[i].Wait);
            }
        }

        private void Resize(int width, int height)
        {
            if (Broken.Length != width * height)
                Broken = new BrokenBlock[width * height];

            if (LastWait.Length != width)
                LastWait = new float[width];
        }
    }
}

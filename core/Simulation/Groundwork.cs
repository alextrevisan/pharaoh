using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The ground of a monument, that peasants take through several stages: they clear it and pave it, and in a pyramid they
    /// also find its level with trenches full of water, and at last roof the tomb. The order of the works was measured in the original.
    /// </summary>
    internal class Groundwork(CityScene scene, MonumentPlan plan, IReadOnlyList<Building> parts)
    {
        private const byte AllCells = 15;
        private const int FarAway = 1000, CellsOfPart = 4;

        private (int X, int Y) North => (parts[0].X - plan.Handle.X, parts[0].Y - plan.Handle.Y);

        public static bool IsUnderWay(IEnumerable<Building> parts) => parts.Any(part => part.Stage > (byte)GroundStage.Finished);

        /// <summary>What the next one there will do: a part that is ready goes on to the next stage.</summary>
        private static GroundStage NextOf(Building part) =>
            (GroundStage)Math.Max((int)GroundStage.Cleared, part.ReadyCells == AllCells ? part.Stage + 1 : part.Stage);

        /// <summary>In a pyramid the tomb is still to be roofed.</summary>
        private bool IsReady => parts.All(IsReadyAt);
        private bool IsReadyAt(Building part) => NextOf(part) >= plan.GroundIsReady;

        /// <summary>The next cell to work on, in a part where there is nobody. Null if there is none.</summary>
        public (int X, int Y)? NextCell(IReadOnlySet<(int X, int Y)> taken)
        {
            if (IsReady) return taken.Count == 0 ? (parts[0].X + 1, parts[0].Y + 1) : null;
            var free = parts.Where(part => !IsReadyAt(part) && !CityScene.SquareFrom(part).Any(taken.Contains)).ToArray();
            if (free.Length == 0) return null;
            var stage = free.Min(NextOf);
            var cells = free.Where(part => NextOf(part) == stage).SelectMany(part => CityScene.SquareFrom(part)
                .Where((_, cell) => part.Stage != (byte)stage || (part.ReadyCells & 1 << cell) == 0));
            return cells.MinBy(at => Score(at, stage));
        }

        /// <summary>Cells to work on, or parts when they are paved whole, until the ground is ready.</summary>
        public int PlacesLeft => parts.Sum(part => Enumerable.Range((int)GroundStage.Cleared, plan.GroundIsReady - GroundStage.Cleared).Sum(stage =>
            stage < part.Stage ? 0
            : stage > part.Stage ? stage == (int)GroundStage.Paved ? 1 : CellsOfPart
            : part.ReadyCells == AllCells ? 0 : stage == (int)GroundStage.Paved ? 1 : CellsOfPart - System.Numerics.BitOperations.PopCount(part.ReadyCells)));

        /// <summary>How many more peasants would find something to do.</summary>
        public int PartsToWorkOn => IsReady ? 1 : parts.Count(part => !IsReadyAt(part));

        // Most works start from the middle, the trenches from a corner, and the water goes away toward it.
        private int Score((int X, int Y) at, GroundStage stage)
        {
            var from = parts[stage is GroundStage.Trenched or GroundStage.Drained or GroundStage.Filled ? plan.Pivot : 0];
            int distance = (at.X - from.X) * (at.X - from.X) + (at.Y - from.Y) * (at.Y - from.Y);
            return stage == GroundStage.Drained ? FarAway - distance : distance;
        }

        /// <summary>A peasant has finished with the cell.</summary>
        public void Work((int X, int Y) at)
        {
            if (PartAt(at) is not { } part) return;
            if (IsReady)
            {
                Finish();
                return;
            }
            var stage = NextOf(part);
            if (stage >= plan.GroundIsReady) return;
            // Pulling out a stake clears the ground of the whole part.
            if (part.Stage == (byte)GroundStage.Staked)
                foreach (var cell in CityScene.SquareFrom(part)) Show(cell, GroundStage.Cleared);
            if (part.Stage != (byte)stage) (part.Stage, part.ReadyCells) = ((byte)stage, 0);
            part.ReadyCells |= stage == GroundStage.Paved ? AllCells : (byte)(1 << Array.IndexOf(CityScene.SquareFrom(part), at));

            // The paving around it changes too.
            for (int y = part.Y - 1; y <= part.Y + MonumentPlan.PartSize; y++)
                for (int x = part.X - 1; x <= part.X + MonumentPlan.PartSize; x++) Draw((x, y));
            if (IsReady && plan.GroundIsReady != GroundStage.Tomb) Finish();
        }

        private void Finish()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                part.Stage = (byte)GroundStage.Laying;
                if (plan is Pyramid pyramid && Pyramid.IsOverTomb(i)) scene.Show(part, pyramid.TombUnder(i));
                foreach (var at in CityScene.SquareFrom(part))
                    scene.SetCell(at, scene.Map.CellAt(at.X, at.Y) with { Terrain = Terrain.Building });
            }
        }

        private Building? PartAt((int X, int Y) at)
        {
            foreach (var part in parts)
                if (at.X >= part.X && at.X < part.X + part.Size && at.Y >= part.Y && at.Y < part.Y + part.Size) return part;
            return null;
        }

        private void Draw((int X, int Y) at)
        {
            if (PartAt(at) is not { } part) return;
            // The cells that this stage has not come to yet are as the one before left them.
            bool isReady = (part.ReadyCells & 1 << Array.IndexOf(CityScene.SquareFrom(part), at)) != 0;
            Show(at, (GroundStage)(isReady ? part.Stage : part.Stage - 1));
        }

        private void Show((int X, int Y) at, GroundStage stage)
        {
            var north = North;
            if (plan.Ground(stage, at.X - north.X, at.Y - north.Y, scene.Map.RandomAt(at.X, at.Y), IsPaved) is not { } image) return;
            scene.SetCell(at, new CityCell(scene.Map.NumberOf(image), CityMap.SingleCell, Terrain.Building | Terrain.OpenSite));

            bool IsPaved(int x, int y) => PartAt((x + north.X, y + north.Y)) is { } other && other.Stage is >= (byte)GroundStage.Paved or (byte)GroundStage.Laying;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The guards of the towers. The recruiter sends one to each tower, who comes out now and then to walk over the
    /// walls that are thick enough, and shoots from there at the enemies.
    /// </summary>
    internal class Sentries(CityScene scene, Walking walking, Combat combat)
    {
        public const int Sentry = FigureType.Sentry;

        private const FigureAction Resting = (FigureAction)8, Patrolling = (FigureAction)9, Returning = (FigureAction)11, ToTower = (FigureAction)12;
        private const int StepsOfRest = 40, FarPatrol = 8, NearPatrol = 3, PatrolReach = 6, Sides = 4;

        private readonly SavedCity _city = scene.City;

        /// <summary>Sends a guard to the first tower that has none. False if no tower needs one.</summary>
        public bool Send(Building recruiter)
        {
            foreach (var each in WithoutGuard(_city).ToArray())
            {
                var tower = each;
                if (Paths.Find(scene.Map, recruiter.Road, tower.Road, onRoads: true) == null) continue;
                if (walking.Appear(Sentry, recruiter.Road, ToTower) is not { } guard) return false;
                (guard.Building, tower.Walker) = (tower.Id, guard.Id);
                if (!walking.Head(guard, tower.Road, onRoads: true)) Dismiss(guard);
                return true;
            }
            return false;
        }

        /// <summary>The towers with workers that wait for a guard.</summary>
        public static IEnumerable<Building> WithoutGuard(SavedCity city) => city.Buildings().Where(tower =>
            tower is { Type: BuildingCatalog.Tower, HasRoad: true, Workers: > 0 } && !HasGuard(city, tower));

        public static bool HasGuard(SavedCity city, Building tower) =>
            tower.Walker != 0 && city.Figure(tower.Walker) is { InUse: true, Type: Sentry } guard && guard.Building == tower.Id;

        public void Move(Figure guard)
        {
            var tower = _city.Building(guard.Building);
            if (!tower.InUse || tower.Type != BuildingCatalog.Tower || tower.Walker != guard.Id)
            {
                Dismiss(guard);
                return;
            }
            if (guard.Action == ToTower)
            {
                if (Walk(guard)) return;
                if (guard.At == tower.Road) GoInside(guard, tower);
                else Dismiss(guard);
                return;
            }

            if ((scene.Map.TerrainAt(guard.At.X, guard.At.Y) & (Terrain.Wall | Terrain.Gate)) == 0)
            {
                Dismiss(guard); // the wall fell
                return;
            }
            if (guard.IsHidden || !combat.Shoot(guard, FigureSide.Enemy)) Patrol(guard, tower);
            if (guard.InUse) Stand(guard);
        }

        private void Patrol(Figure guard, Building tower)
        {
            if (guard.Action == Resting)
            {
                if (++guard.Wait <= StepsOfRest) return;
                guard.Wait = 0;
                if (ChoosePost(tower) is { } post && Head(guard, post)) guard.Action = Patrolling;
            }
            else if (Walk(guard)) return;
            else if (guard.Action == Returning) GoInside(guard, tower);
            else if (Head(guard, (tower.X, tower.Y))) guard.Action = Returning;
            else Dismiss(guard);
        }

        private bool Walk(Figure guard)
        {
            bool isWalking = walking.Walk(guard, combat.ModelOf(guard).Pace);
            Walking.Animate(guard, Fighters.WalkOf(guard.Type, 0)!.Value);
            return isWalking;
        }

        private void GoInside(Figure guard, Building tower)
        {
            _city.FigureStore.ClearRoute(guard);
            _city.FigureStore.Move(guard, (tower.X, tower.Y));
            guard.Previous = guard.Destination = guard.At;
            guard.Fine     = (tower.X * Figure.CellLength, tower.Y * Figure.CellLength);
            guard.Progress = Figure.CellLength;
            (guard.Action, guard.Wait) = (Resting, 0);
            Stand(guard);
        }

        /// <summary>Over a wall it is seen up there, and in a tower or a gatehouse it is not.</summary>
        private void Stand(Figure guard)
        {
            if ((scene.Map.TerrainAt(guard.At.X, guard.At.Y) & Terrain.Wall) != 0) guard.StandOnWall();
            else guard.GetInside();
        }

        private void Dismiss(Figure guard)
        {
            var tower = _city.Building(guard.Building);
            if (tower.InUse && tower.Type == BuildingCatalog.Tower && tower.Walker == guard.Id) tower.Walker = 0;
            _city.FigureStore.Delete(guard);
        }

        private bool Head(Figure guard, (int X, int Y) to) => to != guard.At
            && Paths.Find(scene.Map, guard.At, to, (x, y) => Walls.IsWalkable(scene.Map, x, y)) is { } way && walking.Follow(guard, to, way);

        /// <summary>The closest wall to a point some cells away, on a side that changes every time.</summary>
        private (int X, int Y)? ChoosePost(Building tower)
        {
            var far = Look(FarPatrol);
            if (far != null)
            {
                Turn();
                return far;
            }
            for (int i = 0; i < Sides; i++)
            {
                var near = Look(NearPatrol);
                Turn();
                if (near != null) return near;
            }
            return null;

            void Turn() => tower.RoamDirection = (tower.RoamDirection + 2) & 6;

            (int X, int Y)? Look(int distance)
            {
                var side = Paths.Directions[tower.RoamDirection & 6];
                var (x, y) = scene.Map.ClosestInside(tower.X + side.X * distance, tower.Y + side.Y * distance);
                for (int reach = 1; reach <= PatrolReach; reach++)
                    for (int row = y - reach; row <= y + reach; row++)
                        for (int column = x - reach; column <= x + reach; column++)
                            if (Walls.IsWalkable(scene.Map, column, row)) return (column, row);
                return null;
            }
        }
    }
}

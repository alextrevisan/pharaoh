using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Criminals who go for the dead instead of the treasury: they plunder the monuments of the missions before, or take
    /// what was buried in those of this one. Either way the kingdom hears of it.
    /// </summary>
    internal class TombRobbers(CityScene scene, Walking walking, PyramidWorks pyramids, RoyalTombs tombs)
    {
        public const int Robber = FigureType.TombRobber;

        private const FigureAction ToTomb = (FigureAction)9;
        private const int LastStepOfPlan = 40, Speed = 2;

        // Lines of the warnings.
        private const int TombPlundered = 249, MausoleumPlundered = 250, ProvisionsStolen = 251, RobberCaught = 252;

        // What the kingdom thinks of a plunder, by difficulty. Stolen provisions are half as bad.
        private static readonly int[] Shame = [2, 4, 6, 8, 10];

        // The way into a mausoleum, from its north corner, and into a royal tomb, from its first room.
        private static readonly (int X, int Y) MausoleumDoor = (22, 4), FirstRoom = (2, 1);

        private readonly SavedCity _city = scene.City;

        /// <summary>The line of a warning about a robbery.</summary>
        public event Action<int>? Warned;

        /// <summary>There is something for them to take.</summary>
        public bool HaveWork => _city.Provisions.Buried.Any() || _city.Buildings().Any(b => b.IsInherited && IsTomb(b));

        private static bool IsTomb(Building building) => building.Type == BuildingCatalog.Mausoleum || RoyalTomb.OfType(building.Type) != null;

        public void Move(Figure robber)
        {
            switch (robber.Action)
            {
                case FigureAction.Waiting:
                    Walking.Animate(robber, Fighters.TombRobberWalk);
                    if (++robber.Wait <= LastStepOfPlan) return;
                    if (ChooseTomb(robber) is not { } tomb || !walking.Head(robber, tomb.Way, CanEnter(tomb.Whole))) break;
                    robber.Target = tomb.Whole.Id;
                    robber.Wait   = 0;
                    robber.Action = ToTomb;
                    return;
                case ToTomb:
                    for (int i = 0; i < Speed; i++)
                        if (!walking.Walk(robber))
                        {
                            Rob(_city.Building(robber.Target));
                            _city.FigureStore.Delete(robber);
                            return;
                        }
                    Walking.Animate(robber, Fighters.TombRobberWalk);
                    return;
            }
            _city.FigureStore.Delete(robber);
        }

        /// <summary>The body of one who was killed is gone. It counts only if someone fought them.</summary>
        public void Bury(Figure robber)
        {
            if (robber.Type != Robber || robber.Foe == 0) return;
            ChangeKingdom(1);
            Warned?.Invoke(RobberCaught);
        }

        // ---- Where they go.

        /// <summary>The closest one that can be reached, with the way in.</summary>
        private (Building Whole, (int X, int Y) Way)? ChooseTomb(Figure robber)
        {
            var distances = Paths.DistancesFrom(scene.Map, robber.At);
            return Tombs(robber, distances).Where(each => each.Distance > 0).OrderBy(each => each.Distance)
                .Select(each => ((Building, (int, int))?)(each.Whole, each.Way)).FirstOrDefault();
        }

        /// <summary>
        /// Those with something to take: the ones from before always, and those of this mission, ready or not, if anything was
        /// buried. The distance is zero if there is no way there.
        /// </summary>
        private IEnumerable<(Building Whole, (int X, int Y) Way, int Distance)> Tombs(Figure robber, int[,] distances)
        {
            bool hasProvisions = _city.Provisions.Buried.Any();
            if (hasProvisions)
                foreach (var (door, way) in pyramids.WaysTo(distances)) yield return (door, way, distances[way.X, way.Y]);
            foreach (var whole in _city.Buildings().Where(b => b.Level == 0 && IsTomb(b) && (hasProvisions || b.IsInherited)))
            {
                bool isRoyal = whole.Type != BuildingCatalog.Mausoleum;
                var (from, door) = isRoyal ? ((whole.X, whole.Y), FirstRoom) : (whole.Origin, MausoleumDoor);
                (int X, int Y) way = (from.Item1 + door.X, from.Item2 + door.Y);
                if (!scene.Map.Contains(way.X, way.Y)) continue;
                var ways = isRoyal ? Paths.DistancesFrom(scene.Map, robber.At, CanEnter(whole)) : distances;
                yield return (whole, way, ways[way.X, way.Y]);
            }
        }

        /// <summary>The cliff does not stop them from getting into a royal tomb, through its entrance.</summary>
        private Func<int, int, bool> CanEnter(Building whole) => (x, y) =>
            Paths.CanWalk(scene.Map, x, y) || RoyalTomb.OfType(whole.Type) != null && RoyalTombs.IsWayIn(_city, whole, x, y);

        // ---- What they do there.

        private void Rob(Building tomb)
        {
            if (!tomb.InUse || !IsTomb(tomb) && tomb.Type != BuildingCatalog.Monument) return;
            int shame = Shame[_city.Difficulty];
            if (tomb.IsInherited && IsTomb(tomb)) Warned?.Invoke(tomb.Type == BuildingCatalog.Mausoleum ? MausoleumPlundered : TombPlundered);
            else
            {
                Warned?.Invoke(ProvisionsStolen);
                StealProvisions();
                shame /= 2;
            }
            _city.CountRobbery(0);
            ChangeKingdom(-shame);
        }

        /// <summary>Takes a load of the most expensive thing. The royal tombs open again until it is replaced.</summary>
        private void StealProvisions()
        {
            var provisions = _city.Provisions;
            if (provisions.Buried.Any()) provisions.Add(provisions.Buried.MaxBy(resource => _city.Commerce.PriceOf(resource).Buyer), -1);
            if (!provisions.AreComplete) tombs.OpenAll();
        }

        private void ChangeKingdom(int change) => _city.Ratings.Kingdom = Math.Clamp(_city.Ratings.Kingdom + change, 0, 100);
    }
}

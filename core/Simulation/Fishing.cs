using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The fishing boats, one for each wharf. It goes to the closest place with fish,
    /// comes back with a load, and only leaves again when someone has taken the load away.
    /// </summary>
    internal class Fishing(CityScene scene, Walking walking, Industry industry)
    {
        public const int Boat = FigureType.FishingBoat;

        public const FigureAction Sinking = (FigureAction)4, New = (FigureAction)8, GoingToFish = (FigureAction)9, AtWork = (FigureAction)10,
            GoingToWharf = (FigureAction)11, Moored = (FigureAction)12, Returning = (FigureAction)13;
        /// <summary>The images of the work start this many sides later.</summary>
        internal const int TurnedAtWork = 6;
        private const int SailingImage = 7696, FishingImage = 7728, SinkingImage = 7800, StillImage = 7811;
        private const int Frames = 12, StepsPerImage = 3, FishingFrames = 9;
        private const int StepsToLeave = 50, StepsToFish = 200, WidestSearch = 5;

        private readonly SavedCity _city = scene.City;

        /// <summary>A day passes in the wharves.</summary>
        public void Work()
        {
            foreach (var wharf in _city.Buildings().Where(b => b.HasRoad && b.Type == BuildingCatalog.FishingWharf).ToArray()) Unload(wharf);
        }

        private void Unload(Building wharf)
        {
            if (!wharf.HasCatch || wharf.Walker != 0 || !industry.SendLoad(wharf, TempleComplexes.GivesGame(_city) ? 2 * Carts.Load : Carts.Load)) return;
            (wharf.HasCatch, wharf.Catches) = (false, 0);
        }

        private int StaffOf(Building building) => building.Workers * 100 / Math.Max(1, scene.Models[building.Type].Employees);

        /// <summary>What the boat of a wharf is doing, or null if there is none.</summary>
        public static FigureAction? DoingOf(SavedCity city, Building wharf) =>
            wharf.OrderedBoat != 0 && city.Figure(wharf.OrderedBoat) is var boat && Shipwrights.IsBoatOf(boat, wharf) ? boat.Action : null;

        public void Move(Figure boat)
        {
            boat.Frame = (byte)((boat.Frame + 1) % Frames);
            if (boat.Action != Sinking) Act(boat);
            if (boat.Action != Sinking) Draw(boat);
            else if (boat.Wait >= Fleets.StepsToSink) _city.FigureStore.Delete(boat);
            else Fleets.Sink(boat, SinkingImage);
        }

        private void Act(Figure boat)
        {
            var wharf = _city.Building(boat.Building);
            if (!IsWharf(wharf) || boat.Life <= 0)
            {
                Sink(boat);
                return;
            }
            if (boat.Action != New && wharf.Ship != boat.Id)
            {
                Moor(boat, FreeWharfFor(boat));
                return;
            }
            switch (boat.Action)
            {
                case New:
                    if (++boat.Wait >= StepsToLeave) Moor(boat, wharf);
                    break;
                case GoingToFish:
                    if (walking.Walk(boat)) return;
                    if (boat.At != boat.Destination) ComeBackHurt(boat);
                    else if (FreePlaceNear(boat) is { } place && place != boat.At) Go(boat, place, GoingToFish);
                    else (boat.Action, boat.Wait) = (AtWork, 0);
                    break;
                case AtWork:
                    if (++boat.Wait >= StepsToFish) GoHome(boat, wharf, Returning);
                    break;
                case GoingToWharf:
                    if (walking.Walk(boat)) return;
                    Arrive(boat);
                    break;
                case Returning:
                    if (walking.Walk(boat)) return;
                    Arrive(boat);
                    if (boat.Action != Moored) return;
                    wharf.HasCatch = true;
                    wharf.Catches++;
                    break;
                case Moored:
                    Prepare(boat, wharf);
                    break;
                default:
                    boat.Action = New;
                    break;
            }
        }

        private static bool IsWharf(Building building) => building is { InUse: true, Type: BuildingCatalog.FishingWharf };

        /// <summary>The fewer workers in the wharf, the longer the boat takes to leave.</summary>
        private void Prepare(Figure boat, Building wharf)
        {
            const int slowest = 102, stepsPerPoint = 5;
            int staff = StaffOf(wharf);
            if (staff <= 0 || wharf.Catches > 0 || ++boat.Wait < (slowest - staff) * stepsPerPoint) return;
            boat.Wait = 0;
            var places = _city.Scenario.FishingPlaces;
            if (places.Count > 0) Go(boat, places.MinBy(place => Distance(place, boat.At)), GoingToFish);
        }

        private static int Distance((int X, int Y) from, (int X, int Y) to) => Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));

        /// <summary>Where it is, if no other boat is there, or the closest water with nobody.</summary>
        private (int X, int Y)? FreePlaceNear(Figure boat)
        {
            if (!_city.FiguresAt(boat.At.X, boat.At.Y).Any(other => other.Type == Boat && other.Id != boat.Id && other.Action == AtWork)) return boat.At;
            for (int reach = 1; reach <= WidestSearch; reach++)
                for (int y = boat.At.Y - reach; y <= boat.At.Y + reach; y++)
                    for (int x = boat.At.X - reach; x <= boat.At.X + reach; x++)
                        if (scene.Map.CanSail(x, y) && !_city.FiguresAt(x, y).Any()) return (x, y);
            return null;
        }

        private Building? FreeWharfFor(Figure boat) =>
            _city.Buildings().Where(b => b.Type == BuildingCatalog.FishingWharf && (b.Ship == 0 || b.Ship == boat.Id)).FirstOrNull();

        private void Moor(Figure boat, Building? to)
        {
            if (to is not { } wharf)
            {
                Sink(boat);
                return;
            }
            (wharf.Ship, boat.Building) = (boat.Id, wharf.Id);
            GoHome(boat, wharf, GoingToWharf);
        }

        private void GoHome(Figure boat, Building wharf, FigureAction action)
        {
            if (Shore.BerthOf(scene.Map, wharf.X, wharf.Y, wharf.Size) is { } berth) Go(boat, berth, action);
            else Sink(boat);
        }

        private void Go(Figure boat, (int X, int Y) to, FigureAction action)
        {
            (boat.Action, boat.Wait) = (action, 0);
            if (!walking.Sail(boat, to)) _city.FigureStore.ClearRoute(boat); // finds out in the next step
        }

        private void Arrive(Figure boat)
        {
            if (boat.At == boat.Destination) (boat.Action, boat.Wait) = (Moored, 0);
            else Sink(boat);
        }

        /// <summary>There is no way to the fish.</summary>
        private static void ComeBackHurt(Figure boat)
        {
            boat.Life--;
            (boat.Action, boat.Wait) = (Moored, 0);
        }

        private static void Sink(Figure boat) => (boat.Action, boat.Wait) = (Sinking, 0);

        private static void Draw(Figure boat)
        {
            int sides = Paths.Directions.Length;
            if (boat.Action == AtWork) boat.Image = FishingImage + (boat.Facing + TurnedAtWork) % sides + sides * (boat.Wait % FishingFrames);
            else if (boat.Action is GoingToFish or GoingToWharf or Returning) boat.Image = SailingImage + boat.Facing + sides * (boat.Frame / StepsPerImage);
            else Stay(boat);
        }

        public static void Stay(Figure boat) => boat.Image = StillImage + boat.Facing;
    }
}

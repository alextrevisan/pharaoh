using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The fishing boats. A shipwright builds one for each wharf without a boat. It goes to the closest place with fish,
    /// comes back with a load, and only leaves again when someone has taken the load away.
    /// </summary>
    internal class Fishing(CityScene scene, Walking walking, Industry industry)
    {
        public const int Boat = 25;

        public const FigureAction Sinking = (FigureAction)4, New = (FigureAction)8, GoingToFish = (FigureAction)9, AtWork = (FigureAction)10,
            GoingToWharf = (FigureAction)11, Moored = (FigureAction)12, Returning = (FigureAction)13;
        private const int SailingImage = 7696, FishingImage = 7728, SinkingImage = 7800, StillImage = 7811;
        private const int Frames = 12, StepsPerImage = 3, FishingFrames = 9, SinkingFrames = 11;
        private const int StepsToLeave = 50, StepsToFish = 200, StepsToSink = 128, WidestSearch = 5;
        private const int NewLife = 50;
        /// <summary>What an order of a shipwright has besides the type of the boat, and the work that a boat takes.</summary>
        private const int ToBuild = 0x1000, OrderedType = 0xfff;
        public const int BoatProgress = 160;

        private readonly SavedCity _city = scene.City;

        /// <summary>A day passes in the wharves and shipwrights.</summary>
        public void Work()
        {
            foreach (var each in _city.Buildings().Where(b => b.HasRoad && b.Type is BuildingCatalog.FishingWharf or BuildingCatalog.Shipwright).ToArray())
            {
                if (each.Type == BuildingCatalog.FishingWharf) Unload(each);
                else Build(each);
            }
        }

        private void Unload(Building wharf)
        {
            if (!wharf.HasCatch || wharf.Walker != 0 || !industry.SendLoad(wharf, Carts.Load)) return;
            (wharf.HasCatch, wharf.Catches) = (false, 0);
        }

        private void Build(Building shipwright)
        {
            if (shipwright.Order == 0)
            {
                if (LacksBoats()) shipwright.Order = ToBuild | Boat;
                return;
            }
            if (shipwright.Order != (ToBuild | Boat)) return; // warships and their repairs, in saves of the original
            if (Waiting() is not { } wharf)
            {
                (shipwright.Order, shipwright.Progress) = (0, 0);
                return;
            }
            shipwright.Progress += StaffOf(shipwright) switch { >= 100 => 10, >= 75 => 8, >= 50 => 6, >= 25 => 4, > 0 => 2, _ => 0 };
            if (shipwright.Progress < BoatProgress) return;
            shipwright.Progress = 0;
            if (Shore.BerthOf(scene.Map, shipwright.X, shipwright.Y, shipwright.Size) is not { } berth || walking.Appear(Boat, berth, New) is not { } boat) return;
            boat.IsBoat   = true;
            boat.Building = wharf.Id;
            (boat.Life, boat.MostLife) = (NewLife, NewLife);
            Stay(boat);
            wharf.OrderedBoat = boat.Id;
            shipwright.Order  = 0;
        }

        private int StaffOf(Building building) => building.Workers * 100 / Math.Max(1, scene.Models[building.Type].Employees);

        /// <summary>There are more wharves at work than boats, counting those that are being built.</summary>
        private bool LacksBoats()
        {
            var wharves = _city.Buildings().Where(b => b.Type == BuildingCatalog.FishingWharf && b.Workers > 0).ToArray();
            int boats   = wharves.Count(HasBoat) + _city.Buildings().Count(b => b.Type == BuildingCatalog.Shipwright && b.Workers > 0 && b.Order == (ToBuild | Boat));
            return boats < wharves.Length;
        }

        private Building? Waiting() =>
            _city.Buildings().Where(b => b.Type == BuildingCatalog.FishingWharf && !HasBoat(b)).Cast<Building?>().FirstOrDefault();

        private bool HasBoat(Building wharf) => wharf.OrderedBoat != 0 && IsOf(_city.Figure(wharf.OrderedBoat), wharf);
        private static bool IsOf(Figure boat, Building wharf) => boat is { InUse: true, Type: Boat } && boat.Building == wharf.Id;

        /// <summary>What the boat of a wharf is doing, or null if there is none.</summary>
        public static FigureAction? DoingOf(SavedCity city, Building wharf) =>
            wharf.OrderedBoat != 0 && city.Figure(wharf.OrderedBoat) is var boat && IsOf(boat, wharf) ? boat.Action : null;

        public void Move(Figure boat)
        {
            boat.Frame = (byte)((boat.Frame + 1) % Frames);
            if (boat.Action != Sinking) Act(boat);
            if (boat.Action != Sinking) Draw(boat);
            else if (++boat.Wait >= StepsToSink) _city.DeleteFigure(boat);
            else boat.Image = SinkingImage + Math.Min(boat.Wait / StepsPerImage, SinkingFrames - 1);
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
            _city.Buildings().Where(b => b.Type == BuildingCatalog.FishingWharf && (b.Ship == 0 || b.Ship == boat.Id)).Cast<Building?>().FirstOrDefault();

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
            if (!walking.Sail(boat, to)) _city.ClearRoute(boat); // finds out in the next step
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
            const int turned = 6; // the images of the work start two sides later
            int sides = Paths.Directions.Length;
            if (boat.Action == AtWork) boat.Image = FishingImage + (boat.Facing + turned) % sides + sides * (boat.Wait % FishingFrames);
            else if (boat.Action is GoingToFish or GoingToWharf or Returning) boat.Image = SailingImage + boat.Facing + sides * (boat.Frame / StepsPerImage);
            else Stay(boat);
        }

        private static void Stay(Figure boat) => boat.Image = StillImage + boat.Facing;
    }
}

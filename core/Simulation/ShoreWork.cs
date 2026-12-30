using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// What moves over a building of the shore: its first image in the archive of the people at work, how far apart the next ones are,
    /// how many there are at most, and its place from the corner of the building. The image of the building says how many it shows and how slow.
    /// </summary>
    public readonly record struct ShoreWork(int First, int Step, int Most, int X, int Y)
    {
        private const int Warship = 2538, Transport = 2717, FishingBoat = 2741, BoatFrames = 12;
        private const int Moored = 2550, MooredFrames = 24, Waiting = 2753, WaitingFrames = 25, Unloading = 2853, UnloadingFrames = 20;
        private const int Lift = 36, LiftFrames = 13;

        // For each side of the water.
        private static readonly (int X, int Y)[] OnSlip = [(110, 20), (85, 20), (85, 20), (100, 10)];
        private static readonly (int X, int Y)[] AtWharf = [(75, 10), (78, 7), (62, 18), (48, 8)];
        private static readonly (int X, int Y)[] AtDock = [(132, -7), (115, 25), (60, 20), (49, -4)], WithShip = [(152, -13), (123, 16), (65, 14), (38, -12)];
        private static readonly (int X, int Y)[] OnLift = [(56, 15), (55, 13), (64, 15), (67, 21)];

        public static bool Has(int type) => type is BuildingCatalog.Shipwright or BuildingCatalog.Dock or BuildingCatalog.FishingWharf or BuildingCatalog.WaterLift;

        /// <summary>Null while nothing moves there.</summary>
        /// <param name="image">The one that is seen, which is another when the map is turned.</param>
        internal static ShoreWork? Of(SavedCity city, Building building, GameImage image)
        {
            if (building.Workers <= 0 || (Shore.Find(image)?.Side ?? Lifts.Find(image)) is not { } side) return null;
            return building.Type switch
            {
                BuildingCatalog.Shipwright   => BoatOf(city, building) is { } boat ? At(OnSlip[side], boat, 1, BoatFrames) : null,
                BuildingCatalog.FishingWharf => Fishing.DoingOf(city, building) == Fishing.Moored
                    ? OfSide(AtWharf, Moored, MooredFrames) : OfSide(AtWharf, Waiting, WaitingFrames),
                BuildingCatalog.Dock         => building.Ship != 0 && Ships.IsAt(city.Figure(building.Ship))
                    ? OfSide(WithShip, Unloading, UnloadingFrames) : OfSide(AtDock, Waiting, WaitingFrames),
                BuildingCatalog.WaterLift    => building.Lift == LiftState.Dry ? null : At(OnLift[side], Lift + side * LiftFrames, 1, LiftFrames - 1),
                _                            => null,
            };

            // The images of the four sides take turns, from the second one.
            ShoreWork OfSide((int, int)[] places, int first, int most) => At(places[side], first + (side + Shore.Sides - 1) % Shore.Sides, Shore.Sides, most);
        }

        private static ShoreWork At((int X, int Y) place, int first, int step, int most) => new(first, step, most, place.X, place.Y);

        /// <summary>The boat that is on the slip, new or in repair. Only the fishing boats need no wood.</summary>
        private static int? BoatOf(SavedCity city, Building shipwright)
        {
            if (shipwright.Order == 0) return null;
            int type = shipwright.Order & Shipwrights.Ordered;
            if (Shipwrights.IsRepairing(shipwright))
            {
                var ship = city.Figure(type);
                if (!ship.InUse || ship.Action == Fishing.Sinking) return null;
                type = ship.Type;
            }
            else if (type == Fishing.Boat) return FishingBoat;
            return shipwright.Goods <= 0 ? null : type == Navy.Transport ? Transport : Warship;
        }
    }
}

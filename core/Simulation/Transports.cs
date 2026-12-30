using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The transports of the city. They keep away from the enemies. When told to, one goes to the shore closest to a company,
    /// waits there until all its soldiers have come, and later leaves them on land somewhere else.
    /// </summary>
    internal partial class Navy
    {
        // The files number these in another way than those of a warship.
        internal const FigureAction TransportToWharf = (FigureAction)9, Evading = (FigureAction)10, TransportToRepair = (FigureAction)11,
            ToCompany = (FigureAction)12, ToLanding = (FigureAction)13;

        private const int StepsToLookAround = 75, FleeReach = 9, FleeLength = 10, BoardingReach = 10;

        private static FigureAction WayHome(Figure ship)   => ship.Type == Transport ? TransportToWharf : ToWharf;
        private static FigureAction WayToRepair(Figure ship) => ship.Type == Transport ? TransportToRepair : ToRepair;
        /// <summary>It is at a shipwright, or on the way to one.</summary>
        internal static bool IsInRepair(Figure ship) => ship.Action == InRepair || ship.Action == WayToRepair(ship);

        /// <summary>True while it moves.</summary>
        private bool ActAsTransport(Figure ship, Building wharf)
        {
            if (ship.HasTroops && _city.Company(ship.CompanyAboard).Ship != ship.Id) (ship.HasTroops, ship.CompanyAboard) = (false, 0); // disbanded
            switch (ship.Action)
            {
                case TransportToWharf:
                    if (Cruise(ship)) return true;
                    if (IsHome(ship)) Evade(ship);
                    return false;
                case Evading: return Flee(ship);
                case ToCompany:
                    if (Cruise(ship)) return true;
                    if (ship.At == ship.Destination && army.IsReadyToBoard(ship.CompanyAboard, ship.At, BoardingReach))
                    {
                        army.Board(ship.CompanyAboard, ship);
                        (ship.HasTroops, ship.Action, ship.Wait) = (true, TransportToWharf, 0);
                    }
                    return false;
                case ToLanding:
                    if (Cruise(ship)) return true;
                    if (ship.At == ship.Destination && ship.HasTroops && ship.Landing != default) Disembark(ship);
                    return false;
                default: return ActAsAny(ship, wharf);
            }
        }

        private static void Evade(Figure ship) => (ship.Action, ship.Mode, ship.Wait) = (Evading, Looking, 0);

        /// <summary>Looks around now and then, and leaves if there is an enemy close.</summary>
        private bool Flee(Figure ship)
        {
            if (ship.Mode == Chasing)
            {
                if (Cruise(ship)) return true;
                ship.Mode = Looking;
                return false;
            }
            if (++ship.Wait < StepsToLookAround) return false;
            ship.Wait = 0;
            var foe = _city.Figures().Where(other => WorthOf(other) > 0 && Combat.Distance(ship.At, other.At) <= FleeReach)
                .OrderBy(other => Combat.Distance(ship.At, other.At)).FirstOrNull();
            if (foe is not { } enemy) return false;
            int away = Math.Max(0, Array.IndexOf(Paths.Directions, (Math.Sign(ship.At.X - enemy.At.X), Math.Sign(ship.At.Y - enemy.At.Y))));
            // Straight away from it, or a little to a side if there is more room.
            var to = new[] { 0, 1, -1 }.Select(turn => RunTo(ship.At, (away + turn + Paths.Directions.Length) % Paths.Directions.Length))
                .MaxBy(at => Combat.Distance(ship.At, at));
            if (to == ship.At) return false;
            Head(ship, to);
            ship.Mode = Chasing;
            return true;
        }

        private (int X, int Y) RunTo((int X, int Y) from, int side)
        {
            var (x, y) = Paths.Directions[side];
            for (int i = 0; i < FleeLength && scene.Map.CanSail(from.X + x, from.Y + y); i++) from = (from.X + x, from.Y + y);
            return from;
        }

        // ---- Companies aboard

        /// <summary>Company and ship meet at the shore. False if one of them cannot go there.</summary>
        private bool Fetch(Figure ship, int number)
        {
            var company = _city.Company(number);
            if (company is not { IsOurs: true, IsAway: false, Ship: 0, Count: > 0 }) return false;
            var post = company.Post;
            if (WaterBy(post) is not { } water) return false;
            var shore = ShoreBetween(post, water);
            if (shore != post && !army.Send(number, shore.X, shore.Y) || !Reach(ship, water)) return false;
            (ship.Action, ship.CompanyAboard, ship.Wait) = (ToCompany, number, 0);
            return true;
        }

        /// <summary>Takes the company that is aboard to a cell on land. False if the ship cannot get close.</summary>
        public bool Land(Figure ship, (int X, int Y) to)
        {
            if (!Obeys(ship) || !ship.HasTroops || ship.Action == InRepair || !scene.Map.Contains(to.X, to.Y) || (scene.Map.TerrainAt(to.X, to.Y) & Terrain.Water) != 0
                || WaterBy(to) is not { } water || !Reach(ship, water)) return false;
            (ship.Action, ship.Landing, ship.Wait) = (ToLanding, to, 0);
            return true;
        }

        private void Disembark(Figure ship)
        {
            var to = ship.Landing;
            if (Fleets.Nearest(scene.Map, ShoreBetween(to, ship.At), (x, y) => Paths.CanWalk(scene.Map, x, y)) is not { } shore) return;
            int number = ship.CompanyAboard;
            (ship.HasTroops, ship.CompanyAboard, ship.Landing) = (false, 0, default);
            (ship.Action, ship.Wait) = (TransportToWharf, 0);
            army.Land(number, shore, to);
        }

        private (int X, int Y)? WaterBy((int X, int Y) at) => Fleets.Nearest(scene.Map, at, scene.Map.CanSail);

        /// <summary>False if there is no way by water.</summary>
        private bool Reach(Figure ship, (int X, int Y) to)
        {
            if (ship.At != to && !walking.Sail(ship, to)) return false;
            if (ship.At == to) _city.FigureStore.ClearRoute(ship);
            ship.Destination = to;
            return true;
        }

        /// <summary>On the line from a place on land to the water, the last cell with room for soldiers: a road, or land with no water beside it.</summary>
        private (int X, int Y) ShoreBetween((int X, int Y) land, (int X, int Y) water)
        {
            int length = Combat.Distance(land, water);
            var last   = land;
            for (int i = 1; i < length; i++)
            {
                var at = (X: land.X + (int)Math.Round((water.X - land.X) * i / (double)length), Y: land.Y + (int)Math.Round((water.Y - land.Y) * i / (double)length));
                if (Paths.CanWalk(scene.Map, at.X, at.Y) && HasRoom(at)) last = at;
            }
            return last;
        }

        private bool HasRoom((int X, int Y) at) =>
            (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0
            || Paths.Directions.All(side => !scene.Map.Contains(at.X + side.X, at.Y + side.Y) || (scene.Map.TerrainAt(at.X + side.X, at.Y + side.Y) & Terrain.Water) == 0);
    }
}

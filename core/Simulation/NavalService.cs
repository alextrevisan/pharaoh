using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The ships that serve the kingdom far away: warships, and transports with a company aboard.</summary>
    internal partial class Navy
    {
        internal const FigureAction Departing = (FigureAction)17, ComingBack = (FigureAction)19;

        private const int LifePerStrength = 10;

        internal static bool IsServing(Figure ship) => ship.IsForEvent || ship.Action is Departing or Abroad or ComingBack;

        private Figure[] ShipsAt(int battle) => _city.Figures().Where(ship => ship.Type == Warship && ship.Event == battle && ship.Action != Sinking).ToArray();

        /// <summary>The transports with a company that was sent to a battle.</summary>
        private Figure[] TransportsAt(int battle) =>
            _city.Figures().Where(ship => ship.Type == Transport && ship.HasTroops && ship.Action != Sinking
                && _city.Company(ship.CompanyAboard) is { IsOurs: true } company && company.Battle == battle).ToArray();

        /// <summary>The warships chosen by the player leave, with the transports of the companies that were sent. False if there are none.</summary>
        public bool Depart(int battle)
        {
            var warships = _city.Figures().Where(ship => ship.Type == Warship && ship.IsChosen && Obeys(ship)).ToArray();
            foreach (var each in warships)
            {
                var ship   = each;
                ship.Event = battle;
            }
            var leaving = warships.Concat(TransportsAt(battle)).ToArray();
            foreach (var each in leaving)
            {
                var ship = each;
                if (ship.Action == InRepair) shipwrights.Dismiss(ship);
                Stop(ship);
                (ship.Action, ship.CrewSteps, ship.CrewState) = (Departing, 0, Fresh);
                Head(ship, _city.Scenario.RiverEntry);
            }
            return leaving.Length > 0;
        }

        /// <summary>What the warships are worth in a battle far away.</summary>
        public int StrengthAt(int battle) => ShipsAt(battle).Sum(ship => ship.Life / LifePerStrength);

        /// <summary>Part of the strength, in percent, is lost far away. The blows fall on one ship until it sinks, and then on the next.</summary>
        public void Lose(int battle, int percent)
        {
            int blows = StrengthAt(battle) * LifePerStrength * percent / 100;
            foreach (var each in ShipsAt(battle))
            {
                var ship = each;
                if (percent < 100 && ship.Life >= blows)
                {
                    ship.Life -= blows;
                    break;
                }
                blows -= ship.Life;
                SinkAbroad(ship);
            }
            foreach (var transport in TransportsAt(battle).Where(ship => percent >= 100)) SinkAbroad(transport);
        }

        private void SinkAbroad(Figure ship)
        {
            if (_city.Building(ship.Building) is var wharf && Shipwrights.IsBoatOf(ship, wharf)) (wharf.OrderedBoat, wharf.Ship) = (0, 0);
            army.Drown(ship.CompanyAboard, ship);
            _city.FigureStore.Delete(ship);
        }

        /// <summary>Those that are left come back: the warships to their wharves, and the transports to leave the company close to its fort.</summary>
        public void Return(int battle)
        {
            foreach (var each in ShipsAt(battle).Concat(TransportsAt(battle)).ToArray())
            {
                var ship = each;
                (ship.IsHidden, ship.IsChosen, ship.Event, ship.Action, ship.Wait) = (false, false, -1, ComingBack, 0);
                if (ship.Type == Warship)
                {
                    if (BerthOf(_city.Building(ship.Building)) is { } berth) Head(ship, berth);
                    continue;
                }
                ship.Landing = _city.Company(ship.CompanyAboard).Home;
                if (WaterBy(ship.Landing) is { } water) Head(ship, water);
            }
        }

        /// <summary>True while it moves.</summary>
        private bool Serve(Figure ship)
        {
            switch (ship.Action)
            {
                case Departing:
                    if (Cruise(ship)) return true;
                    // Without a way out of the city it is there at once.
                    if (ship.At == ship.Destination || ship.Route == 0) (ship.Action, ship.IsHidden) = (Abroad, true);
                    return false;
                case ComingBack:
                    if (Cruise(ship)) return true;
                    if (ship.At != ship.Destination) return false;
                    if (ship.Type == Warship) (ship.Action, ship.Wait) = (New, 0);
                    else if (ship.HasTroops) Disembark(ship);
                    else ship.Action = TransportToWharf;
                    return false;
                default:
                    ship.IsHidden |= ship.Action == Abroad;
                    return false;
            }
        }

        public void Choose(Figure ship, bool isChosen)
        {
            if (ship.Type == Warship && !IsServing(ship)) ship.IsChosen = isChosen;
        }
    }
}

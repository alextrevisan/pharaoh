using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What people and animals tell about themselves in the information panel.</summary>
    internal static class PeopleReports
    {
        private const int Most = 7, Types = 64, Buildings = 28, Resources = 23, Trade = 129, UnitsOf = 20, CityNames = 195;
        private const int FirstAnimal = FigureType.Birds, LastAnimal = FigureType.Antelope;
        private static readonly int[] Beasts =
            [FigureType.Crocodile, FigureType.Hyena, FigureType.Hippopotamus, FigureType.Asp, FigureType.Lion, FigureType.Scorpion, FigureType.Frog];
        private const int Priest = FigureType.Priest;

        // Sections of names, with how many there are in each.
        private static readonly (int Section, int Count) People = (254, 128), Women = (259, 32), Entertainers = (264, 32), Healers = (272, 32), Boys = (260, 16);
        private const int FirstGodNames = 266, GodNames = 16;

        /// <summary>Whoever is in the cell or next to it, the nearest first.</summary>
        public static IReadOnlyList<PersonReport> Around(CityScene scene, int x, int y) =>
            (from dy in Enumerable.Range(-1, 3)
             from dx in Enumerable.Range(-1, 3)
             where scene.Map.Contains(x + dx, y + dy)
             orderby dx * dx + dy * dy
             from figure in scene.City.FiguresAt(x + dx, y + dy)
             where !figure.IsHidden && figure.Image > 0
             select About(scene, figure)).Take(Most).ToArray();

        private static PersonReport About(CityScene scene, Figure figure)
        {
            int role   = Celebrants.RoleOf(figure);
            var report = new PersonReport(role, figure.Fine.X / (float)Figure.CellLength, figure.Fine.Y / (float)Figure.CellLength) { God = GodOf(scene, figure) };
            var type   = new GameTextLine(Types, role);
            if (figure.Type is >= FirstAnimal and <= LastAnimal || Beasts.Contains(figure.Type)) return report with { Lines = [new ReportLine(type)] };
            if (figure.Type is Caravans.Leader or Caravans.Donkey or Ships.Ship) return AboutTrader(scene, figure, report, type);

            var lines = new List<ReportLine>();
            if (figure.Type is Carts.Man or Industry.YardMan)
            {
                lines.Add(figure.Building > 0 ? new ReportLine(new GameTextLine(Buildings, scene.City.Building(figure.Building).Type), type) : new ReportLine(type));
                if (figure is { Resource: > 0, Amount: > 0 })
                    lines.Add(new ReportLine(figure.Amount, new GameTextLine(Trade, UnitsOf), new GameTextLine(Resources, figure.Resource)) { Resource = figure.Resource });
            }
            else lines.Add(new ReportLine(type));
            return report with { Name = NameOf(scene, figure), Lines = lines, Sayings = Speech.Of(scene, figure, System.Random.Shared.Next) };
        }

        private static PersonReport AboutTrader(CityScene scene, Figure figure, PersonReport report, GameTextLine type)
        {
            var leader = figure;
            for (int i = 0; i < 4 && leader.Type == Caravans.Donkey && leader.Follows > 0; i++) leader = scene.City.Figure(leader.Follows);
            var city = scene.City.Commerce.Cities.Where(c => c.Number == leader.TradeCity).FirstOrNull();
            var (bought, sold) = scene.City.TraderLoads(leader.Trader);
            const int hasBought = 4, hasSold = 5;
            return report with
            {
                Sayings = Speech.Of(scene, figure, System.Random.Shared.Next),
                Lines = [city is { } home ? new ReportLine(type, new GameTextLine(CityNames, home.Name)) : new ReportLine(type),
                         new ReportLine(new GameTextLine(Trade, leader.Type == Ships.Ship ? DoingOf(leader) : leader.Action switch { Caravans.Trading => 10, Caravans.Leaving => 11, _ => 12 })),
                         new ReportLine(new GameTextLine(Trade, hasBought), bought * Commerce.Load), new ReportLine(new GameTextLine(Trade, hasSold), sold * Commerce.Load)],
            };
        }

        private static int DoingOf(Figure ship)
        {
            const int isWaiting = 6, isTrading = 7, isReturning = 8, isComing = 9;
            return ship.Action switch
            {
                Ships.Moored  => isTrading,
                Ships.Leaving => isReturning,
                Ships.GoingToQueue or Ships.InQueue => isWaiting,
                _             => isComing,
            };
        }

        private static int? GodOf(CityScene scene, Figure figure) =>
            Celebrants.RoleOf(figure) == Priest && figure.Building > 0 ? BuildingCatalog.GodOf(scene.City.Building(figure.Building).Type) : null;

        // Each person keeps the same name for as long as they are in the city.
        private static GameTextLine NameOf(CityScene scene, Figure figure)
        {
            if (GodOf(scene, figure) is { } god) return new GameTextLine(FirstGodNames + god, figure.Id % GodNames);
            var (section, count) = Celebrants.RoleOf(figure) switch
            {
                Food.Trader or Food.Buyer                           => Women,
                Food.Boy                                            => Boys,
                >= FigureType.Juggler and <= FigureType.SenetPlayer => Entertainers,
                >= FigureType.Dentist and <= FigureType.Embalmer    => Healers,
                _                                                   => People,
            };
            return new GameTextLine(section, figure.Id % count);
        }
    }
}

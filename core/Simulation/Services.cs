using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Those who leave their building to wander the streets and serve the houses they pass: water carriers, fire
    /// marshals, architects, constables, magistrates, tax collectors, priests, teachers and jugglers.
    /// </summary>
    internal class Services(CityScene scene, Walking walking, Fires fires)
    {
        private const int Reach = 2;
        internal const int WellReach = 2;
        public const byte Full = 96;
        public const int Priest = FigureType.Priest, Herbalist = FigureType.Herbalist;
        internal const int TeacherImage = 4275;
        // Those of each god dress their own way.
        private static readonly int[] PriestImages = [10079, 10799, 9559, 9871, 10695];

        internal static int PriestImage(int god) => PriestImages[god];
        private const int FullTaxCoverage = 50;

        /// <summary>Someone who patrols from a kind of building. The actions and images are those of the original.</summary>
        private sealed record Round(int Building, int Figure, FigureAction Roaming, int Image, int Length, Pace Pace, Action<Building> Serve)
        {
            public FigureAction Returning => Roaming + 1;
            /// <summary>What is used up each time someone leaves.</summary>
            public int Material { get; init; }
            /// <summary>And of the second thing that the building needs.</summary>
            public int OtherMaterial { get; init; }
            /// <summary>Lowers a risk of the houses, by as much as the table of buildings tells.</summary>
            public Action<Building, int, HouseModel>? Cure { get; init; }
            /// <summary>What it lowers goes down once for each cell of the house within reach.</summary>
            public bool CuresByCell { get; init; }
            /// <summary>Lowers a risk of any building, once for each of its cells within reach.</summary>
            public Action<Building, int>? Relieve { get; init; }
        }

        private static readonly Round[] Rounds =
        [
            new(BuildingCatalog.WaterSupply, FigureType.WaterCarrier, FigureAction.Roaming, 4379, 384, Pace.Water, house => { if (house.IsHouse) house.Water = Full; }),
            new(BuildingCatalog.Firehouse, Fires.Marshal, FigureAction.RoamingOnDuty, 955, 640, Pace.Patrol, _ => { }) { Relieve = (building, amount) => building.FireRisk = Math.Max(0, building.FireRisk - amount) },
            new(BuildingCatalog.Architect, FigureType.Architect, FigureAction.RoamingOnDuty, 851, 640, Pace.Patrol, _ => { }) { Relieve = (building, amount) => building.DamageRisk = Math.Max(0, building.DamageRisk - amount) },
            new(BuildingCatalog.Booth, Entertainment.Juggler, Entertainment.Performing, Entertainment.JugglerImage, 512, Pace.Healer, house => { if (house.IsHouse) house.Jugglers = Full; }),
            new(BuildingCatalog.Bandstand, Entertainment.Juggler, Entertainment.Performing, Entertainment.JugglerImage, 512, Pace.Healer, house => { if (house.IsHouse) house.Jugglers = Full; }),
            new(BuildingCatalog.Bandstand, Entertainment.Musician, Entertainment.Performing, Entertainment.MusicianImage, 512, Pace.Healer, house => { if (house.IsHouse) house.Musicians = Full; }),
            new(BuildingCatalog.Pavilion, Entertainment.Juggler, Entertainment.Performing, Entertainment.JugglerImage, 512, Pace.Pavilion, house => { if (house.IsHouse) house.Jugglers = Full; }),
            new(BuildingCatalog.Pavilion, Entertainment.Musician, Entertainment.Performing, Entertainment.MusicianImage, 512, Pace.Pavilion, house => { if (house.IsHouse) house.Musicians = Full; }),
            new(BuildingCatalog.Pavilion, Entertainment.Dancer, Entertainment.Performing, Entertainment.DancerImage, 512, Pace.Pavilion, house => { if (house.IsHouse) house.Dancers = Full; }),
            new(BuildingCatalog.Physician, FigureType.Physician, FigureAction.Roaming, 5059, 384, Pace.Healer, house => { if (house.IsHouse) house.Physician = Full; })
                { Cure = (house, amount, _) => house.DiseaseRisk -= amount },
            new(BuildingCatalog.Apothecary, Herbalist, FigureAction.Roaming, 9151, 384, Pace.Healer, house => { if (house.IsHouse) house.Apothecary = Full; })
                { Cure = (house, amount, _) => house.MalariaRisk -= amount },
            new(BuildingCatalog.TaxCollector, FigureType.TaxCollector, (FigureAction)10, 3131, 512, Pace.Patrol, house => { if (house.IsHouse) house.TaxCoverage = FullTaxCoverage; }),
            new(BuildingCatalog.Police, Crime.Constable, FigureAction.RoamingOnDuty, 1880, 640, Pace.Patrol, _ => { }) { Cure = CalmDown, CuresByCell = true },
            new(BuildingCatalog.Courthouse, FigureType.Magistrate, FigureAction.RoamingOnDuty, 10903, 640, Pace.Patrol, house => { if (house.IsHouse) house.Magistrate = Full; })
                { Cure = CalmDown, CuresByCell = true },
            new(BuildingCatalog.ScribalSchool, FigureType.Teacher, FigureAction.Roaming, TeacherImage, 384, Pace.Scholar, house => { if (house.IsHouse) house.School = Full; })
                { Material = 10 },
            new(BuildingCatalog.Library, FigureType.Librarian, FigureAction.Roaming, 10287, 384, Pace.Scholar, house => { if (house.IsHouse) house.Library = Full; }) { Material = 20 },
            new(BuildingCatalog.Dentist, FigureType.Dentist, FigureAction.Roaming, 9255, 384, Pace.Healer, house => { if (house.IsHouse) house.Dentist = Full; }),
            new(BuildingCatalog.Mortuary, FigureType.Embalmer, FigureAction.Roaming, 9975, 384, Pace.Healer, house => { if (house.IsHouse) house.Mortuary = Full; }) { Material = 20 },
            new(BuildingCatalog.SenetHouse, Entertainment.Player, Entertainment.Performing, Entertainment.PlayerImage, 512, Pace.Player, house => { if (house.IsHouse) house.Players = Full; }) { Material = 20 },
            new(BuildingCatalog.Zoo, Entertainment.Zookeeper, Entertainment.Performing, Entertainment.ZookeeperImage, 512, Pace.Player, house => { if (house.IsHouse) house.Zookeeper = Full; }) { Material = 20, OtherMaterial = 20 },
            .. new[] { BuildingCatalog.FirstTemple, BuildingCatalog.FirstComplex }.SelectMany(first => Enumerable.Range(0, BuildingCatalog.Gods).Select(god => new Round(first + god, Priest,
                FigureAction.Roaming, PriestImage(god), 384, Pace.Priest, house => { if (house.IsHouse) house.Worship(god, Full); }))),
        ];
        private static void CalmDown(Building house, int amount, HouseModel model) => house.CrimeRisk = Math.Max(model.LeastCrime, house.CrimeRisk - amount);

        private static readonly ILookup<int, Round> ByBuilding = Rounds.ToLookup(round => round.Building);
        private static readonly HashSet<int> Figures = Rounds.Select(round => round.Figure).ToHashSet();

        private readonly SavedCity _city = scene.City;

        public static bool Has(int figure) => Figures.Contains(figure);

        /// <summary>Who leaves a building of this type to wander, for how long and with which action, or null if nobody does.</summary>
        public static (int Figure, int Length, FigureAction Roaming)? RoundFrom(int type) =>
            ByBuilding[type].FirstOrDefault() is { } round ? (round.Figure, round.Length, round.Roaming) : null;

        /// <summary>Whoever it has is out, and until then it does not look for workers either. The large stages do.</summary>
        public static bool IsWaiting(Building building) => building.Type is not (BuildingCatalog.Bandstand or BuildingCatalog.Pavilion)
            && ByBuilding.Contains(building.Type) && building.Walker != 0;

        /// <summary>Someone leaves the building. A large stage has one for each of its shows, and a pavilion sends them all at once.</summary>
        public void Send(Building building)
        {
            var rounds = ByBuilding[building.Type].Where(round => building.WalkerOf(round.Figure) == 0).ToArray();
            int needed = scene.Models[building.Type].Employees;
            if (rounds.Length == 0 || needed == 0 || rounds[0].Pace.DaysFor(StaffOf(scene, building)) is not { } days) return;
            if (++building.DaysSinceWalker <= days) return;
            foreach (var round in rounds)
            {
                if (Venues.Has(building.Type) && !Entertainment.HasShow(building, round.Figure) || building.Goods < TempleComplexes.MaterialFor(_city, building.Type, round.Material)) continue;
                if (building.OtherGoods < round.OtherMaterial) continue;
                Send(building, round);
                if (building.Type != BuildingCatalog.Pavilion) return;
            }
        }

        /// <summary>How many of its workers a building has, in a hundred.</summary>
        internal static int StaffOf(CityScene scene, Building building)
        {
            int staff = building.Workers * 100 / scene.Models[building.Type].Employees;
            return building.Type == BuildingCatalog.WaterSupply && !Surroundings.IsFineSupply(scene, building) ? staff / 2 : staff;
        }

        private void Send(Building building, Round round)
        {
            building.DaysSinceWalker = 0;
            // There is nowhere to take the taxes.
            if (building.Type == BuildingCatalog.TaxCollector && !_city.Buildings().Any(b => BuildingCatalog.IsPalace(b.Type) && b.Workers > 0)) return;
            if (walking.Appear(round.Figure, building.Road, round.Roaming) is not { } figure) return;
            building.SetWalkerOf(figure.Type, figure.Id);
            building.Goods -= TempleComplexes.MaterialFor(_city, building.Type, round.Material);
            if (round.OtherMaterial > 0) building.OtherGoods -= round.OtherMaterial;
            figure.Image    = round.Image;
            walking.StartRound(figure, building, round.Length);
        }

        public void Move(Figure figure)
        {
            var building = _city.Building(figure.Building);
            if (!building.InUse || building.WalkerOf(figure.Type) != figure.Id || ByBuilding[building.Type].FirstOrDefault(each => each.Figure == figure.Type) is not { } round)
            {
                _city.FigureStore.Delete(figure);
                return;
            }
            if (figure.Type == Fires.Marshal && fires.Fight(figure)) return;
            if (round.Roaming == FigureAction.RoamingOnDuty && figure.Action is FigureAction.Waiting or FigureAction.Arriving)
            {
                // Saves of the original have them at the door: some are leaving, and others have just come back.
                var (x, y) = figure.Destination;
                if (figure.Action == FigureAction.Arriving && !building.Cells().Contains((x, y)))
                {
                    figure.Action = round.Roaming;
                    walking.StartRoaming(figure, building, round.Length);
                    return;
                }
                building.SetWalkerOf(figure.Type, 0);
                _city.FigureStore.Delete(figure);
                return;
            }
            if (figure.Action != round.Roaming && figure.Action != round.Returning) return; // something not known yet
            if (Walking.IsAtCrossing(figure)) Serve(figure.At, round, building); // on the way back too
            if (walking.Patrol(figure, building, round.Roaming)) Walking.Animate(figure, round.Image);
            else
            {
                building.SetWalkerOf(figure.Type, 0);
                _city.FigureStore.Delete(figure);
            }
        }

        private void Serve((int X, int Y) at, Round round, Building from)
        {
            int cure = scene.Models[round.Building].Cure;
            int? god = round.Figure == Priest ? BuildingCatalog.GodOf(from.Type) : null;
            bool areGuards = god is { } guard && TempleComplexes.AreGuards(_city, guard), areHealers = god is { } healer && TempleComplexes.AreHealers(_city, healer);
            foreach (var (building, cells) in scene.CellsAround(at, Reach))
            {
                if (!round.CuresByCell && building is { IsHouse: true, Population: > 0 }) from.Find(cells); // constables and magistrates do not count them
                round.Serve(building);
                if (areGuards && building.IsHouse) CalmDown(building, scene.Models[BuildingCatalog.FirstComplex + god!.Value].Cure * cells, scene.Models.House(building.Level));
                if (areHealers && building.IsHouse) End(building);
                round.Relieve?.Invoke(building, cure * cells);
                if (building.IsHouse) round.Cure?.Invoke(building, round.CuresByCell ? cure * cells : cure, scene.Models.House(building.Level));
            }
        }

        private static void End(Building house) => house.Misfortune = Misfortune.None;

        /// <summary>Every service is forgotten little by little, and only every other day in a city with a complex of Bast.</summary>
        public void Decay()
        {
            bool isKept = _city.Gods.KeepsServices && TempleComplexes.IsOf(_city, Gods.Bast);
            _city.Gods.KeepsServices = !isKept && TempleComplexes.IsOf(_city, Gods.Bast);
            foreach (var house in _city.Buildings().Where(b => b.IsHouse)) house.ForgetServices(isKept);
        }

        public void ReachWells()
        {
            var near = _city.Buildings().Where(b => b.Type == BuildingCatalog.Well)
                .SelectMany(well => scene.BuildingsAround(well.X, well.Y, well.Size, WellReach)).Select(b => b.Id).ToHashSet();
            foreach (var house in _city.Buildings().Where(b => b.IsHouse)) house.HasWell = near.Contains(house.Id);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A person or animal to draw. The position is in cells, and the image is an index in SprMain.</summary>
    public readonly record struct VisibleFigure(int Id, int Image, float X, float Y, VisibleCart? Cart = null);

    public enum Disaster { Fire, Collapse }

    /// <summary>What a figure pushes. The position is in pixels from the figure, and behind it if it is above.</summary>
    public readonly record struct VisibleCart(int Image, int X, int Y);

    /// <summary>
    /// What happens in the city as time passes. Each part has its step of the day, measured in saved games of the
    /// original.
    /// </summary>
    public class CityLife
    {
        // The step to merge houses is only known to be between 36 and 20 of the next day.
        private const int ForgetStep = 12, RoadStep = 21, HouseStep = 23, WorkStep = 25, WaterStep = 28, SendStep = 31,
            DecayStep = 35, DesirabilityStep = 37, EvolutionStep = 40, MergeStep = 43, RiskStep = 44;

        private const int MiddleOfMonth = 7;

        // For each ten workers in a year.
        private const int Wages = 30;

        private const int FirstSprite = 683; // what separates the stored number from the index in SprMain

        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly CityScene _scene;
        private readonly Immigration _immigration;
        private readonly Labor _labor;
        private readonly Services _services;
        private readonly Desirability _desirability;
        private readonly Evolution _evolution;
        private readonly Hunting _hunting;
        private readonly Food _food;
        private readonly Fires _fires;
        private readonly Mining _mining;
        private readonly Entertainment _entertainment;

        public CityLife(SavedCity city, BuildingModels models, int? seed = null)
        {
            _city  = city;
            _map   = city.Map;
            _scene = new CityScene(city, models, seed is { } fixedSeed ? new Random(fixedSeed) : new Random());
            var walking  = new Walking(_scene);
            _immigration = new Immigration(_scene, walking);
            _labor       = new Labor(_scene, walking);
            _fires       = new Fires(_scene, walking);
            _services    = new Services(_scene, walking, _fires);
            _desirability = new Desirability(_scene);
            _evolution   = new Evolution(_scene);
            _hunting     = new Hunting(_scene, walking);
            _food        = new Food(_scene, walking);
            _mining      = new Mining(_scene, walking);
            _entertainment = new Entertainment(_scene, walking);
            _mining.Delivered += () =>
            {
                if (_city.GoldMined < Permissions.GoldToWorship) return;
                Teach(Lesson.Gods);
                Teach(Lesson.Entertainment);
            };
            _fires.Ignited   += type => Tell(Disaster.Fire, Lesson.Fire, type);
            _fires.Collapsed += type => Tell(Disaster.Collapse, Lesson.Collapse, type);
            _food.Stored += stock =>
            {
                if (stock >= Permissions.FoodToDrink) Teach(Lesson.Water);
            };
        }

        /// <summary>Cells whose image or terrain changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;
        /// <summary>There are more or fewer people or money.</summary>
        public event Action? StatusChanged;
        /// <summary>One of the first missions gave a lesson, and allows new buildings.</summary>
        public event Action<Lesson>? Taught;
        /// <summary>A building was lost, of this type. The first ones come as lessons instead.</summary>
        public event Action<Disaster, int>? Struck;
        /// <summary>The goals of the mission were met. Happens once.</summary>
        public event Action? Won;
        private bool _isWon;

        /// <summary>Advances one step of the clock and everything that depends on it.</summary>
        public TimePassed Advance()
        {
            int people = _city.Population, funds = _city.Funds;
            var passed = _city.AdvanceClock();
            if (passed is TimePassed.Month or TimePassed.Year)             {
                _city.ArrivalsThisMonth = 0;
                _city.Funds -= _city.Employed * Wages / 10 / SavedCity.MonthsPerYear;
            }

            if (_city.CurrentStep == 0 && _city.CurrentDay is 0 or MiddleOfMonth) _food.Eat();

            foreach (var figure in _city.Figures())
                switch (figure.Type)
                {
                    case Hunting.Hunter: _hunting.Move(figure); break;
                    case Carts.Man when Mining.Has(_city.Building(figure.Building)): _mining.Move(figure); break;
                    case Carts.Man: _food.MoveDeliveryMan(figure); break;
                    case Food.Trader: _food.MoveTrader(figure); break;
                    case Food.Buyer: _food.MoveBuyer(figure); break;
                    case var animal when Hunting.IsAnimal(animal): _hunting.MoveAnimal(figure); break;
                    case Figure.Immigrant: _immigration.Move(figure); break;
                    case Figure.Recruiter: _labor.MoveRecruiter(figure); break;
                    case Entertainment.Juggler when Entertainment.IsGoing(figure): _entertainment.Move(figure); break;
                    case var type when Services.Has(type): _services.Move(figure); break;
                }

            switch (_city.CurrentStep)
            {
                case ForgetStep: _labor.ForgetHouses(); break;
                case RoadStep:   FindRoads(); break;
                case HouseStep:  _immigration.UpdateHouses(); break;
                case WorkStep:   _labor.ShareWorkers(); break;
                case WaterStep:  _services.ReachWells(); break;
                case SendStep:
                    _mining.Work();
                    SendWalkers();
                    break;
                case DecayStep:
                    _services.Decay();
                    _entertainment.Update();
                    break;
                case DesirabilityStep: _desirability.Update(); break;
                case EvolutionStep: _evolution.Update(); break;
                case MergeStep:
                    _immigration.MergeHouses();
                    _fires.Burn();
                    break;
                case RiskStep:   _fires.Update(); break;
            }

            if (_scene.TakeTouched() is { Length: > 0 } cells) Changed?.Invoke(cells);
            if (_city.Population != people || _city.Funds != funds) StatusChanged?.Invoke();
            if (_city.Population >= Permissions.PeopleToFeed) Teach(Lesson.Food);
            if (!_isWon && Victory.IsWon(_city))
            {
                _isWon = true;
                Won?.Invoke();
            }
            return passed;
        }

        private void Tell(Disaster disaster, Lesson lesson, int type)
        {
            if (_city.Permissions.WillGive(lesson)) Teach(lesson);
            else Struck?.Invoke(disaster, type);
        }

        private void Teach(Lesson lesson)
        {
            if (!_city.Permissions.WillGive(lesson)) return;
            _city.Permissions.Give(lesson);
            Taught?.Invoke(lesson);
        }

        public IEnumerable<VisibleFigure> VisibleFigures() =>
            from figure in _city.Figures()
            where !figure.IsHidden && figure.Image > FirstSprite
            select new VisibleFigure(figure.Id, figure.Image - FirstSprite,
                figure.Fine.X / (float)Figure.CellLength, figure.Fine.Y / (float)Figure.CellLength,
                figure.Type == Carts.Man && figure.CartImage > FirstSprite ? new VisibleCart(figure.CartImage - FirstSprite, figure.CartOffset.X, figure.CartOffset.Y) : null);

        /// <summary>What there is to know about a cell.</summary>
        public Report ReportOn(int x, int y) => Reports.About(_scene, x, y);

        /// <summary>Someone stands in the cell, or is walking into it.</summary>
        public bool IsOccupied(int x, int y) => _city.FiguresAt(x, y).Any();

        /// <summary>Creates or deletes the buildings of the cells the player changed.</summary>
        public void OnBuilt(IReadOnlyCollection<(int X, int Y)> cells)
        {
            int before = _city.Population;
            foreach (var (x, y) in cells.OrderBy(at => at.Y).ThenBy(at => at.X))
            {
                bool built = (_map.TerrainAt(x, y) & Terrain.Building) != 0;
                int id     = _city.BuildingAt(x, y);
                if (id != 0 && !built) _scene.Remove(_city.Building(id));
                if (id != 0 || !built) continue;

                if (_map.ImageAt(x, y) == Construction.Lot) _immigration.CreateLot(x, y);
                else if (_map.CellAt(x, y) is { PieceX: 0, PieceY: 0 } && BuildingCatalog.DrawnWith(_map.ImageAt(x, y)) is { } kind)
                    Create(kind, x, y);
            }
            if (_city.Population != before) StatusChanged?.Invoke();
        }

        private void Create(BuildingKind kind, int x, int y)
        {
            if (_city.NewBuilding() is not { } building) return;
            if (kind.Type == BuildingCatalog.Booth)
            {
                building.Create(kind.Type, x, y, 1, _map);
                foreach (var (column, row) in Construction.SquareOf(x, y)) _city.SetBuildingAt(column, row, building.Id);
                return;
            }
            building.Create(kind.Type, x, y, kind.Size, _map);
            for (int row = 0; row < kind.Size; row++)
                for (int column = 0; column < kind.Size; column++) _city.SetBuildingAt(x + column, y + row, building.Id);
        }

        private void FindRoads()
        {
            var distances = Paths.DistancesFrom(_map, _city.Scenario.Entry);
            foreach (var building in _city.Buildings().Where(b => b.Type == BuildingCatalog.BurningRuin || !b.IsHouse && _scene.Models[b.Type].Employees > 0))
            {
                var road = building.Type == BuildingCatalog.BurningRuin // it may be in the middle of what was a large building
                    ? Paths.RoadNear(_map, building.X, building.Y, building.Size)
                    : Paths.RoadBeside(_map, building.X, building.Y, building.Size);
                building.EntryDistance = road is { } at ? distances[at.X, at.Y] : 0;
                building.Road          = building.EntryDistance > 0 ? road!.Value : (0, 0);
            }
        }

        private void SendWalkers()
        {
            foreach (var building in _city.Buildings().Where(b => !b.IsHouse && b.HasRoad))
            {
                _labor.SendRecruiter(building);
                _services.Send(building);
                _hunting.Send(building);
                _food.Send(building);
                _entertainment.Send(building);
            }
        }
    }
}

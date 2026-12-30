using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The city as a place to build in: what it may have and where, and what comes of what the player builds and clears.</summary>
    public sealed class CitySite : ICityRules
    {
        private readonly CityScene _scene;
        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly CityRecords _records;
        private readonly Monuments _monuments;
        private readonly WorksByKind _works;
        private readonly TempleComplexes _complexes;
        private readonly HouseGrowth _growth;
        private readonly Immigration _immigration;
        private readonly Entertainment _entertainment;
        private readonly Storage _storage;
        private readonly Farming _farming;
        private readonly Ferries _ferries;
        private readonly Hunting _hunting;
        private readonly Army _army;
        private readonly Flood _flood;
        private readonly Action _statusChanged;

        /// <param name="statusChanged">Tells that there are more or fewer people or money.</param>
        internal CitySite(CityScene scene, CityRecords records, Monuments monuments, WorksByKind works, TempleComplexes complexes, HouseGrowth growth, Immigration immigration,
            Entertainment entertainment, Storage storage, Farming farming, Ferries ferries, Hunting hunting, Army army, Flood flood, Action statusChanged)
        {
            (_scene, _city, _map, _records) = (scene, scene.City, scene.Map, records);
            (_monuments, _works, _complexes, _growth, _immigration, _entertainment) = (monuments, works, complexes, growth, immigration, entertainment);
            (_storage, _farming, _ferries, _hunting, _army, _flood, _statusChanged) = (storage, farming, ferries, hunting, army, flood, statusChanged);
        }

        /// <summary>A choice of the player: new granaries and storage yards take nothing until the player says what.</summary>
        public bool StoresStartClosed { get; set; }

        /// <summary>The city may build it now. Monuments are limited to those the scenario asks for.</summary>
        public bool Allows(int type) => _city.Permissions.Allows(type) && _monuments.Allows(type) && _complexes.Allows(type);

        /// <summary>The city has a building of this type.</summary>
        public bool HasBuilding(int type) => _city.Buildings().Any(b => b.Type == type || BuildingCatalog.IsMansion(type) && BuildingCatalog.IsMansion(b.Type)
            || BuildingCatalog.IsPalace(type) && BuildingCatalog.IsPalace(b.Type) || TempleComplex.Has(type) && TempleComplex.Has(b.Type));
        bool? ICityRules.HasBuilding(int type) => HasBuilding(type); // here it is always known
        public bool HasPalaceAt(int x, int y) => _map.Contains(x, y) && _city.BuildingAt(x, y) is > 0 and var id && BuildingCatalog.IsPalace(_city.Building(id).Type);

        public bool HasAllForts => _army.HasAllForts;
        public bool HasAllDocks => _city.Buildings().Count(b => b.Type == BuildingCatalog.Dock) >= Shore.MostDocks;
        public bool HasAllWarshipWharves => _city.Buildings().Count(b => b.Type == BuildingCatalog.WarshipWharf) >= Shore.MostWarshipWharves;

        /// <summary>The god of the temple complex, or null if there is none.</summary>
        public int? GodOfComplex => _complexes.Whole is { } complex ? BuildingCatalog.GodOf(complex.Type) : null;

        /// <summary>The god whose statues the gatehouses have, from 0: the patron or, if there is none, the first that people know.</summary>
        public int Patron => Enumerable.Range(0, BuildingCatalog.Gods).OrderByDescending(god => _city.Permissions.RoleOf(god)).First();

        /// <summary>What keeps the city from building this obelisk now, or null.</summary>
        public BuildResult? WhyNoObelisk(Obelisk obelisk) => _works.Obelisks.UnderWay != null ? BuildResult.ObeliskUnderWay
            : _works.Obelisks.HasGraniteFor(obelisk) ? null : obelisk == Obelisk.Small ? BuildResult.NoGraniteForSmallObelisk : BuildResult.NoGraniteForLargeObelisk;

        /// <summary>What keeps the city from building a sun temple now, or null.</summary>
        public BuildResult? WhyNoSunTemple() => _works.SunTemples.UnderWay != null ? BuildResult.SunTempleUnderWay : _works.SunTemples.HasSandstone ? null : BuildResult.NoSandstoneForSunTemple;
        public bool HasSandstoneForMausoleum => _works.Mausoleums.HasSandstone;
        /// <summary>Lines of the section of warnings about what a building that was just placed will not get.</summary>
        public IReadOnlyList<int> WarningsAbout(int type) => new Supplies(_scene, _storage, _records.CanMake).WarningsAbout(type);
        public IReadOnlyList<int> WarningsAboutHouses() => new Supplies(_scene, _storage, _records.CanMake).WarningsAboutHouses();

        /// <summary>There is some of it in the storage yards for the monuments.</summary>
        public bool HasForMonuments(int resource) => _storage.StockFor(StoreUsers.Monuments, resource) > 0;

        /// <summary>The corner of the ferry landing in the cell, if it has none on the other bank.</summary>
        public (int X, int Y)? LoneFerryAt(int x, int y) => _ferries.AloneAt(x, y);
        /// <summary>The landings in these cells are for one another from now on.</summary>
        public void JoinFerries((int X, int Y) one, (int X, int Y) other) => _ferries.Join(one, other);

        /// <summary>Someone stands in the cell, or is walking into it.</summary>
        public bool IsOccupied(int x, int y) => _city.FiguresAt(x, y).Any();

        /// <summary>The game that rests in these cells walks out of them. The original leaves it in the way.</summary>
        public void MakeRoom(IReadOnlyCollection<(int X, int Y)> cells) => _hunting.MakeRoom(cells);
        public bool IsIndestructible(int x, int y) => _city.BuildingAt(x, y) is not 0 and var id && _city.Building(id).Type == BuildingCatalog.Pharos;

        /// <summary>All the cells of the monument that is there, with its way in and its causeway, or null.</summary>
        public IReadOnlyCollection<(int X, int Y)>? MonumentAt(int x, int y) => _monuments.CellsAt(x, y);

        /// <summary>How fertile the floodplain is there, up to 100.</summary>
        public int? FertilityAt(int x, int y) => _city.Land.FertilityAt(x, y);
        /// <summary>The image of a cell of the floodplain with nothing on it.</summary>
        public GameImage? LandAt((int X, int Y) at) => _flood.LandAt(at);

        /// <summary>Creates or deletes the buildings of the cells the player changed.</summary>
        public void OnBuilt(IReadOnlyCollection<(int X, int Y)> cells, BuildingKind? placed)
        {
            if (placed != null && _monuments.Build(placed.Type, cells)) return;
            int before = _city.Population;
            bool changesRiver = false;
            bool losesMonument = false;
            foreach (var (x, y) in cells.OrderBy(at => at.Y).ThenBy(at => at.X))
            {
                changesRiver |= (_map.TerrainAt(x, y) & Terrain.Water) != 0;
                bool built = (_map.TerrainAt(x, y) & Terrain.Building) != 0;
                int id     = _city.BuildingAt(x, y);
                if (id != 0 && !built)
                {
                    losesMonument |= _monuments.Counts(_city.Building(id));
                    Demolish(_city.Building(id));
                }
                if (id != 0 || !built) continue;

                if (_map.ImageAt(x, y) == Construction.Lot) _growth.Create(x, y);
                else if (Venues.Find(_map, x, y) is { Type: not BuildingCatalog.FestivalSquare } venue) _entertainment.Build(venue);
                else if (TempleComplex.Find(_map, x, y) is { } complex) _complexes.Build(complex);
                else if (Gatehouse.Find(_map, x, y) is { } gate) CreateGatehouse(gate);
                else if (_map.CellAt(x, y) is { PieceX: 0, PieceY: 0 } && BuildingCatalog.DrawnWith(_map.ImageAt(x, y)) is { } kind)
                    Create((BuildingCatalog.IsFarm(kind.Type) || Forts.Has(kind.Type)) && placed != null ? placed : kind, x, y);
            }
            _complexes.Look();
            if (losesMonument) _monuments.Rate();
            if (changesRiver) _ferries.Update();
            if (_city.Population != before) _statusChanged();
        }

        /// <summary>The people of a house go to look for another one.</summary>
        private void Demolish(Building building)
        {
            if (building.IsHouse) _immigration.Evict(building, building.Population);
            if (!_monuments.Remove(building)) _scene.Remove(building);
        }

        private void Create(BuildingKind kind, int x, int y)
        {
            if (Forts.Has(kind.Type))
            {
                _army.Build(kind, x, y);
                return;
            }
            if (_city.BuildingStore.New() is not { } building) return;
            if (kind.Type == BuildingCatalog.StorageYard)
            {
                building.Create(kind.Type, x, y, 1, _map);
                _city.BuildingStore.SetAt(x, y, building.Id);
                _storage.Build(building);
                GiveOrders(building);
                return;
            }
            building.Create(kind.Type, x, y, kind.Size, _map);
            if (kind.Type == BuildingCatalog.FestivalSquare)
            {
                _city.Gods.Square = (x, y);
                _entertainment.Locate(building, x, y);
            }
            if (Obelisk.OfType(kind.Type) != null) _works.Obelisks.Start(building);
            GiveOrders(building);
            if (BuildingCatalog.IsFarm(kind.Type)) _scene.Show(building, _farming.LookOf(building));
            for (int row = 0; row < kind.Size; row++)
                for (int column = 0; column < kind.Size; column++) _city.BuildingStore.SetAt(x + column, y + row, building.Id);
        }

        private void CreateGatehouse((int X, int Y, bool IsTurned) gate)
        {
            if (_city.BuildingStore.New() is not { } building) return;
            building.Create(BuildingCatalog.Gatehouse, gate.X, gate.Y, Gatehouse.TowerSize, _map);
            building.Side = gate.IsTurned ? 1 : 0;
            foreach (var at in building.Cells()) _city.BuildingStore.SetAt(at.X, at.Y, building.Id);
        }

        /// <summary>Granaries and storage yards take what the mission makes and what other cities may sell.</summary>
        private void GiveOrders(Building building)
        {
            if (building.Type == BuildingCatalog.Bazaar) _city.AddOrders(building, null);
            if (building.Type is not (BuildingCatalog.Granary or BuildingCatalog.StorageYard)) return;
            _city.AddOrders(building, Enumerable.Range(1, Commerce.Resources - 1).Where(resource => _city.Commerce.CanBuy(resource) || _records.CanMake(resource))
                .Where(resource => resource <= Building.FoodKinds == (building.Type == BuildingCatalog.Granary)).ToHashSet());
            if (StoresStartClosed) _city.OrdersOf(building)?.RefuseAll();
        }
    }
}

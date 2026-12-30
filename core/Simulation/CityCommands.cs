using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// What the player tells the city to do, apart from building. It is done at once, but only the answers and the burials tell
    /// what changes, as the time does. What the other orders change is seen with the time.
    /// </summary>
    public sealed class CityCommands
    {
        private readonly CityScene _scene;
        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly CityRecords _records;
        private readonly CitySite _site;
        private readonly Labor _labor;
        private readonly Storage _storage;
        private readonly Events _events;
        private readonly Monuments _monuments;
        private readonly WorksByKind _works;
        private readonly Army _army;
        private readonly Navy _navy;
        private readonly Action<IReadOnlyCollection<(int X, int Y)>> _changed;
        private readonly Action _statusChanged;

        /// <param name="changed">Tells the cells whose image or terrain changed.</param>
        /// <param name="statusChanged">Tells that there are more or fewer people or money.</param>
        internal CityCommands(CityScene scene, CityRecords records, CitySite site, Labor labor, Storage storage, Events events, Monuments monuments, WorksByKind works, Army army, Navy navy,
            Action<IReadOnlyCollection<(int X, int Y)>> changed, Action statusChanged)
        {
            (_scene, _city, _map, _records, _site) = (scene, scene.City, scene.Map, records, site);
            (_labor, _storage, _events, _monuments, _works, _army, _navy) = (labor, storage, events, monuments, works, army, navy);
            (_changed, _statusChanged) = (changed, statusChanged);
        }

        /// <summary>Sends what a request asks for. False if there is not enough of it.</summary>
        public bool Answer(ScenarioEvent request) => Changing(() => _events.Answer(request.Number));
        /// <summary>Answers the offer of a gift, by the number of its event. False if it no longer waits for that.</summary>
        public bool Answer(int gift, GiftAnswer answer) => Changing(() => _events.Answer(gift, answer));

        /// <summary>Tells what changes because of the player, and not of the time.</summary>
        private bool Changing(Func<bool> action)
        {
            bool isDone = action();
            _works.Pyramids.ContinueHelp();
            if (_scene.TakeTouched() is { Length: > 0 } cells) _changed(cells);
            if (isDone) _statusChanged();
            return isDone;
        }

        /// <summary>Sends loads of a burial provision from the storage yards to the tombs. False if there is nothing to send.</summary>
        public bool Bury(int resource, int loads) => Changing(() =>
        {
            loads = Math.Min(loads, _records.MostToBury(resource));
            if (loads <= 0) return false;
            _storage.TakeFromYards(StoreUsers.Tombs, resource, loads * Carts.Load);
            _city.Provisions.Add(resource, loads);
            _works.Tombs.FinishAll();
            _monuments.Rate();
            return true;
        });

        /// <summary>Chooses which sectors get workers first, from 1 to 9, or 0 for no preference.</summary>
        public void SetPriority(Sector sector, int priority)
        {
            _city.Workforce.SetPriority(sector, priority);
            _labor.ShareWorkers();
        }

        /// <summary>What builds another of what is in the cell, or null if nothing that the city may have now is there.</summary>
        public BuildTool? ToolAt(int x, int y) => Copying.ToolAt(_scene, x, y) is { } tool && (tool.Kind is not { } kind || _site.Allows(kind.Type)) ? tool : null;

        /// <summary>Whether the workplace in the cell was closed by the player. Null if there is none, or it cannot be closed.</summary>
        public bool? IsClosedAt(int x, int y) => WorkplaceAt(x, y)?.IsClosed;

        /// <summary>Sends the workers of the building away, or looks for others at once.</summary>
        public void CloseAt(int x, int y, bool isClosed)
        {
            if (WorkplaceAt(x, y) is not { } building) return;
            building.IsClosed = isClosed;
            if (isClosed) building.Workers = 0;
            _labor.ShareWorkers();
        }

        private Building? WorkplaceAt(int x, int y) => _map.Contains(x, y) && _city.BuildingAt(x, y) is > 0 and var id
            && Reports.WholeOf(_scene, _city.Building(id), x, y) is var building && _labor.PlacesOf(building) > 0 ? building : null;

        /// <summary>The special orders of the building in the cell, or null if it takes none.</summary>
        public Instructions? InstructionsAt(int x, int y)
        {
            var building = _city.Building(_city.BuildingAt(x, y));
            if (building.Type == BuildingCatalog.StorageSpace)
                building = _city.Buildings().First(b => b.Type == BuildingCatalog.StorageYard && b.Cells().Contains((x, y)));
            return Instructions.For(_city, building, _records.Goods);
        }

        /// <summary>The company that has its fort, its standard or a soldier in the cell, or null.</summary>
        public CompanyOrders? CompanyAt(int x, int y) => _army.CompanyAt(x, y) is { } company ? new CompanyOrders(_city, _army, company) : null;

        /// <summary>The ship of the city in a cell of the river, or beside it, or null.</summary>
        public ShipOrders? ShipAt(int x, int y)
        {
            if (!_map.Contains(x, y) || (_map.TerrainAt(x, y) & Terrain.Water) == 0) return null;
            return Paths.Directions.Prepend((X: 0, Y: 0)).Select(side => (X: x + side.X, Y: y + side.Y)).Where(at => _map.Contains(at.X, at.Y))
                .SelectMany(at => _city.FiguresAt(at.X, at.Y)).Where(figure => Navy.Has(figure.Type) && !figure.IsHidden && figure.Action != Navy.Sinking)
                .Select(ship => new ShipOrders(_city, _navy, _army, ship)).FirstOrDefault();
        }

        /// <summary>Sends the chosen companies and warships to the battles that wait. False if there is nobody or nowhere to go.</summary>
        public bool SendTroops() => _events.SendTroops();
    }
}

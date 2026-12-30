using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The dockers, up to three in each dock, who carry goods between the ship at the dock and the storage yards. The
    /// trade is paid for at the yard.
    /// </summary>
    internal class Docks(CityScene scene, Walking walking, Storage storage, Trade trade)
    {
        public const int Docker = FigureType.Docker, Most = 3;

        public const FigureAction Idle = (FigureAction)8;
        private const FigureAction Unloading = (FigureAction)9, Loading = (FigureAction)10, ToYard = (FigureAction)11, ToFetch = (FigureAction)12,
            Bringing = (FigureAction)13, Returning = (FigureAction)14, Storing = (FigureAction)15, Fetching = (FigureAction)16;
        private const int Image = 7280, LoadsPerTrip = 4;
        private const int StepsToUnload = 80, StepsToLoad = 20, StepsAtYard = 10;
        private const int FewWorkers = 50, ManyWorkers = 75; // percentage

        private readonly SavedCity _city = scene.City;

        /// <summary>Finds out which docks the ships can get to.</summary>
        public void FindRiver()
        {
            var docks = _city.Buildings().Where(b => b.Type == BuildingCatalog.Dock).ToArray();
            if (docks.Length == 0) return;
            var distances = _city.Scenario.HasRiver ? Paths.DistancesFrom(scene.Map, _city.Scenario.RiverEntry, scene.Map.CanSail) : null;
            foreach (var each in docks)
            {
                var dock  = each;
                dock.HasRiver = distances != null && Shore.BerthOf(scene.Map, dock.X, dock.Y, dock.Size) is { } berth && distances[berth.X, berth.Y] > 0;
            }
        }

        /// <summary>One docker more or less a day, until there are as many as the workers allow.</summary>
        public void Send(Building dock)
        {
            if (dock.Type != BuildingCatalog.Dock) return;
            int staff  = dock.Workers * 100 / Math.Max(1, scene.Models[dock.Type].Employees);
            int wanted = staff <= 0 ? 0 : staff < FewWorkers ? 1 : staff < ManyWorkers ? 2 : Most, present = 0;
            for (int i = 0; i < Most; i++)
                if (_city.Figure(dock.Docker(i)) is { InUse: true, Type: Docker } docker && docker.Building == dock.Id) present++;
                else dock.SetDocker(i, 0);

            if (present > wanted)
            {
                int last = Enumerable.Range(0, Most).Last(i => dock.Docker(i) != 0);
                _city.FigureStore.Delete(_city.Figure(dock.Docker(last)));
                dock.SetDocker(last, 0);
            }
            else if (present < wanted && walking.Appear(Docker, dock.Road, Idle) is { } added)
            {
                added.Building = dock.Id;
                dock.SetDocker(Enumerable.Range(0, Most).First(i => dock.Docker(i) == 0), added.Id);
            }
        }

        public void Move(Figure docker)
        {
            var dock = _city.Building(docker.Building);
            if (dock is not { InUse: true, Type: BuildingCatalog.Dock })
            {
                _city.FigureStore.Delete(docker);
                return;
            }
            if (dock.Ship != 0 && _city.Figure(dock.Ship) is var gone && (!gone.InUse || gone.Type != Ships.Ship || gone.Action == Ships.Leaving)) dock.Ship = 0;

            switch (docker.Action)
            {
                case Idle:
                    (docker.Image, docker.CartImage, docker.Resource) = (0, 0, 0);
                    if (!TakeFromShip(docker, dock)) FetchForShip(docker, dock);
                    break;
                case Unloading:
                    Stand(docker, hasCart: false);
                    if (!IsNext(docker, dock) || ++docker.Wait < StepsToUnload) return;
                    dock.DockerInTurn = 0;
                    docker.Wait       = 0;
                    if (!GoTo(docker, docker.Destination, ToYard)) GiveBack(docker, dock, LoadsPerTrip);
                    break;
                case Loading:
                    Stand(docker, hasCart: true);
                    if (!IsNext(docker, dock) || ++docker.Wait < StepsToLoad) return;
                    dock.DockerInTurn = 0;
                    (docker.Action, docker.Wait) = (Idle, 0);
                    break;
                case Storing:
                    Stand(docker, hasCart: true);
                    if (++docker.Wait <= StepsAtYard) return;
                    GiveBack(docker, dock, LoadsPerTrip - Store(docker, dock));
                    if (docker.InUse) FetchForShip(docker, dock);
                    break;
                case Fetching:
                    Stand(docker, hasCart: true);
                    if (++docker.Wait <= StepsAtYard) return;
                    if (Fetch(docker, dock)) GoHome(docker, dock, Bringing);
                    else
                    {
                        GoHome(docker, dock, Returning);
                        if (docker.InUse) FetchForShip(docker, dock);
                    }
                    break;
                default:
                    if (walking.Walk(docker))
                    {
                        Walking.Animate(docker, Image);
                        ShowCart(docker);
                        return;
                    }
                    docker.Wait   = 0;
                    docker.Action = docker.Action switch { ToYard => Storing, ToFetch => Fetching, Bringing => Loading, _ => Idle };
                    break;
            }
        }

        /// <summary>One docker at a time gets to the ship.</summary>
        private bool IsNext(Figure docker, Building dock)
        {
            if (dock.DockerInTurn != 0 && _city.Figure(dock.DockerInTurn) is not { InUse: true, Type: Docker, Action: Unloading or Loading }) dock.DockerInTurn = 0;
            if (dock.DockerInTurn == 0) dock.DockerInTurn = docker.Id;
            return dock.DockerInTurn == docker.Id;
        }

        private static void Stand(Figure docker, bool hasCart)
        {
            docker.Frame = 0;
            docker.Image = Image + docker.Facing;
            if (hasCart) ShowCart(docker);
            else docker.CartImage = 0;
        }

        private static void ShowCart(Figure docker) =>
            Carts.Show(docker, docker.Action is ToYard or Bringing or Storing or Loading ? Commerce.Load : 0);

        private bool GoTo(Figure docker, (int X, int Y) to, FigureAction action)
        {
            if (!walking.Head(docker, to, onRoads: true)) return false;
            docker.Action = action;
            return true;
        }

        /// <summary>Goes back to the dock, or shows up there if there is no way.</summary>
        private void GoHome(Figure docker, Building dock, FigureAction action)
        {
            docker.Wait = 0;
            if (action == Returning) docker.Resource = 0;
            if (dock.HasRoad && GoTo(docker, dock.Road, action)) return;
            _city.FigureStore.Delete(docker);
        }

        /// <summary>What could not be left in the yard goes back to the ship.</summary>
        private void GiveBack(Figure docker, Building dock, int loads)
        {
            if (ShipAt(dock) is { } ship) ship.Amount += loads;
            GoHome(docker, dock, Returning);
        }

        private Figure? ShipAt(Building dock) => dock.Ship != 0 && _city.Figure(dock.Ship) is var ship && Ships.IsAt(ship) ? ship : null;

        /// <summary>Takes something that the city of the ship sells, if there is room for it in some yard.</summary>
        private bool TakeFromShip(Figure docker, Building dock)
        {
            if (ShipAt(dock) is not { Amount: > 0 } ship || trade.HomeOf(ship) is not { } city) return false;
            if (_city.TraderLoads(ship.Trader).Sold >= Ships.Capacity) return false;
            if (Next(_city.LastDockImport, resource => trade.MaySell(city, resource) && trade.LoadsToSell(city, resource) > 0) is not { } resource) return false;
            _city.LastDockImport = resource;
            if (YardFor(docker, dock, resource) is not { } yard || Paths.Find(scene.Map, docker.At, yard.Road, onRoads: true, Crossing.Ferry) == null) return false;

            ship.Amount       -= LoadsPerTrip;
            docker.Resource    = (byte)resource;
            docker.Target      = yard.Id;
            docker.Destination = yard.Road;
            (docker.Action, docker.Wait) = (Unloading, 0);
            return true;
        }

        /// <summary>Goes for something that the city of the ship buys.</summary>
        private void FetchForShip(Figure docker, Building dock)
        {
            if (ShipAt(dock) is not { } ship || trade.HomeOf(ship) is not { } city) return;
            if (_city.TraderLoads(ship.Trader).Bought >= Ships.Capacity) return;
            if (Next(_city.LastDockExport, resource => trade.MayBuy(city, resource)) is not { } resource) return;
            _city.LastDockExport = resource;
            if (YardWith(docker, dock, resource) is not { } yard || !GoTo(docker, yard.Road, ToFetch)) return;
            docker.Resource = (byte)resource;
            docker.Target   = yard.Id;
            docker.Wait     = 0;
        }

        /// <summary>Goes around the resources, so that every one has its turn.</summary>
        private static int? Next(int last, Func<int, bool> isGood) => Enumerable.Range(1, Commerce.Resources - 1).Where(isGood)
            .OrderBy(resource => resource <= last).ThenBy(resource => resource).FirstOrNull();

        /// <summary>The closest yard where at least a whole load fits, better if it has more room.</summary>
        private Building? YardFor(Figure docker, Building dock, int resource)
        {
            const int perEmptySpace = 8, perSharedSpace = 4;
            return Best(docker, dock, yard => storage.CanStore(yard, resource) && storage.RoomFor(yard, resource) >= Commerce.Load ? storage.SpacesOf(yard)
                .Sum(space => space.Goods == 0 ? perEmptySpace : space.Stored == resource && space.Goods < Storage.Capacity ? perSharedSpace : 0) : 0);
        }

        private Building? YardWith(Figure docker, Building dock, int resource) => Best(docker, dock, yard =>
            storage.StockOf(yard, resource) < Commerce.Load ? 0 : storage.SpacesOf(yard).Count(space => space.Stored == resource && space.Goods > 0));

        private Building? Best(Figure docker, Building dock, Func<Building, int> worth) =>
            (from yard in _city.Buildings()
             where yard is { Type: BuildingCatalog.StorageYard, HasRoad: true } && storage.Lets(yard, StoreUsers.Ships)
             let gain = worth(yard)
             where gain > 0
             orderby Math.Max(Math.Abs(yard.X - docker.At.X), Math.Abs(yard.Y - docker.At.Y)) + Math.Abs(yard.EntryDistance - dock.EntryDistance) - gain
             select yard).FirstOrNull();

        /// <summary>Returns how many loads the yard took.</summary>
        private int Store(Figure docker, Building dock)
        {
            var yard = _city.Building(docker.Target);
            if (yard is not { InUse: true, Type: BuildingCatalog.StorageYard } || !storage.Lets(yard, StoreUsers.Ships) || ShipAt(dock) is not { } ship || trade.HomeOf(ship) is not { } city) return 0;
            int resource = docker.Resource;
            int carried  = LoadsPerTrip + Math.Min(0, ship.Amount); // the last trip may have less
            int loads    = Math.Min(carried, Math.Min(storage.RoomFor(yard, resource) / Commerce.Load, trade.LoadsToSell(city, resource))); // others may have come first
            for (int i = 0; i < loads; i++) trade.Sell(ship, city, yard, resource);
            return Math.Max(0, loads);
        }

        /// <summary>False if the yard has nothing to give any more.</summary>
        private bool Fetch(Figure docker, Building dock)
        {
            var yard = _city.Building(docker.Target);
            if (yard is not { InUse: true, Type: BuildingCatalog.StorageYard } || !storage.Lets(yard, StoreUsers.Ships) || ShipAt(dock) is not { } ship || trade.HomeOf(ship) is not { } city) return false;
            int resource = docker.Resource;
            int loads    = Math.Min(Math.Min(LoadsPerTrip, Ships.Capacity - _city.TraderLoads(ship.Trader).Bought),
                Math.Min(storage.StockOf(yard, resource) / Commerce.Load, trade.LoadsToBuy(city, resource)));
            for (int i = 0; i < loads; i++) trade.Buy(ship, city, yard, resource);
            ship.LoadsTaken = (byte)_city.TraderLoads(ship.Trader).Bought;
            return loads > 0;
        }
    }
}

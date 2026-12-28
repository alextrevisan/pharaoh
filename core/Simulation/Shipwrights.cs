using System;
using System.Linq;
using Pharaoh.Core.GameData;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The ships that wait for a shipwright to repair them, first come, first served.</summary>
    internal readonly struct RepairQueue(byte[] records, int id)
    {
        public const int RecordSize = 820, Count = 10;
        private const int Places = 20, CapacityAt = 4, FirstAt = 8, LastAt = 12, InUseAt = 16, FirstPlace = 20;

        public int Length   { get => Get(0); private set => Set(0, value); }
        private int Capacity => Math.Max(1, Get(CapacityAt));

        /// <summary>The last one is just before the first while it is empty.</summary>
        public void Start()
        {
            records.AsSpan(id * RecordSize, RecordSize).Clear();
            Set(CapacityAt, Places);
            Set(FirstAt, 1);
            records[id * RecordSize + InUseAt] = 1;
        }

        /// <summary>False if there is no place for another ship.</summary>
        public bool Add(int ship)
        {
            if (Length >= Capacity) return false;
            Set(LastAt, (Get(LastAt) + 1) % Capacity);
            Set(FirstPlace + Get(LastAt) * sizeof(int), ship);
            Length++;
            return true;
        }

        public int Take()
        {
            int first = Get(FirstAt);
            Set(FirstAt, (first + 1) % Capacity);
            Length--;
            return Get(FirstPlace + first * sizeof(int));
        }

        public void Remove(int ship)
        {
            for (int left = Length; left > 0; left--)
                if (Take() is var each && each != ship) Add(each);
        }

        private int Get(int at) => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + at));
        private void Set(int at, int value) => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + at), value);
    }

    /// <summary>
    /// The shipwrights build one boat for each wharf at work: first those that fish, then the transports and the warships,
    /// which take wood. Before that they repair the ships that came for it.
    /// </summary>
    internal class Shipwrights(CityScene scene, Walking walking, Combat combat)
    {
        /// <summary>The work that a boat takes, and the wood of a ship.</summary>
        public const int BoatProgress = 160, WoodPerShip = 100;
        /// <summary>What an order has besides the type of the boat, or the number of the ship.</summary>
        internal const int ToBuild = 0x1000, ToRepair = 0x2000;
        internal const int Ordered = 0xfff;
        private const int FishingBoatLife = 50;

        // In the order they are built.
        private static readonly (int Wharf, int Boat)[] Boats =
            [(BuildingCatalog.FishingWharf, Fishing.Boat), (BuildingCatalog.TransportWharf, Navy.Transport), (BuildingCatalog.WarshipWharf, Navy.Warship)];

        private readonly SavedCity _city = scene.City;

        /// <summary>The boat was made for this wharf, and is still there.</summary>
        public static bool IsBoatOf(Figure boat, Building wharf) => boat.InUse && boat.Building == wharf.Id && Boats.Contains((wharf.Type, boat.Type));

        public static bool IsRepairing(Building shipwright) => (shipwright.Order & ToRepair) != 0;
        /// <summary>It is building something that takes wood.</summary>
        public static bool IsBuildingShip(Building shipwright) => (shipwright.Order & ToBuild) != 0 && TakesWood(shipwright.Order & Ordered);
        /// <summary>There is a wharf without the ship it should have, and nobody making it.</summary>
        public bool LacksShips => Boats.Any(each => TakesWood(each.Boat) && Lacks(each.Wharf, each.Boat));
        public int WaitingFor(Building shipwright) => shipwright.RepairQueue == 0 ? 0 : QueueOf(shipwright).Length;

        private static bool TakesWood(int boat) => boat != Fishing.Boat;

        /// <summary>A day passes.</summary>
        public void Work()
        {
            foreach (var shipwright in _city.Buildings().Where(b => b.HasRoad && b.Type == BuildingCatalog.Shipwright).ToArray())
            {
                if (shipwright.Order == 0) TakeOrder(shipwright);
                else if (IsRepairing(shipwright)) Repair(shipwright);
                else if ((shipwright.Order & ToBuild) != 0) Build(shipwright);
            }
        }

        private void TakeOrder(Building shipwright)
        {
            while (WaitingFor(shipwright) > 0)
            {
                int ship = QueueOf(shipwright).Take();
                if (!IsWaitingHere(ship, shipwright)) continue; // it left, or sank
                shipwright.Order = ToRepair | ship;
                return;
            }
            var wanted = Boats.FirstOrDefault(each => (!TakesWood(each.Boat) || shipwright.Goods >= WoodPerShip) && Lacks(each.Wharf, each.Boat));
            if (wanted.Boat != 0) shipwright.Order = ToBuild | wanted.Boat;
        }

        private bool IsWaitingHere(int id, Building shipwright) =>
            id > 0 && _city.Figure(id) is { InUse: true, Action: Navy.InRepair } ship && Navy.Has(ship.Type) && ship.Target == shipwright.Id;

        private void Build(Building shipwright)
        {
            int type  = shipwright.Order & Ordered;
            var kind  = Boats.FirstOrDefault(each => each.Boat == type);
            bool stops = TakesWood(type) && shipwright.Goods < WoodPerShip && Lacks(BuildingCatalog.FishingWharf, Fishing.Boat);
            if (kind.Boat == 0 || stops || WharfWithout(kind.Wharf) is not { } wharf)
            {
                (shipwright.Order, shipwright.Progress) = (0, 0);
                return;
            }
            if (shipwright.Progress < BoatProgress) shipwright.Progress += PaceOf(shipwright);
            if (shipwright.Progress < BoatProgress || TakesWood(type) && shipwright.Goods < WoodPerShip) return;
            if (Shore.BerthOf(scene.Map, shipwright.X, shipwright.Y, shipwright.Size) is not { } berth || walking.Appear(type, berth, Fishing.New) is not { } boat) return;
            boat.IsBoat   = true;
            boat.Building = wharf.Id;
            if (TakesWood(type))
            {
                Navy.Equip(boat, combat.ModelOf(type));
                shipwright.Goods -= WoodPerShip;
            }
            else
            {
                (boat.Life, boat.MostLife) = (FishingBoatLife, FishingBoatLife);
                Fishing.Stay(boat);
            }
            wharf.OrderedBoat = boat.Id;
            (shipwright.Order, shipwright.Progress) = (0, 0);
        }

        /// <summary>Each day of work and each unit of wood make the ship a little better.</summary>
        private void Repair(Building shipwright)
        {
            int id = shipwright.Order & Ordered;
            if (!IsWaitingHere(id, shipwright))
            {
                shipwright.Order = 0;
                return;
            }
            int pace = PaceOf(shipwright);
            if (pace == 0 || shipwright.Goods == 0) return;
            var ship  = _city.Figure(id);
            ship.Life = Math.Min(ship.MostLife, ship.Life + pace);
            shipwright.Goods--;
            if (ship.Life < ship.MostLife) return;
            shipwright.Order = 0;
            (ship.Action, ship.Wait) = (Navy.New, 0);
        }

        private int PaceOf(Building shipwright) =>
            (shipwright.Workers * 100 / Math.Max(1, scene.Models[shipwright.Type].Employees)) switch { >= 100 => 10, >= 75 => 8, >= 50 => 6, >= 25 => 4, > 0 => 2, _ => 0 };

        /// <summary>There are more wharves at work than boats, counting those that are being built.</summary>
        private bool Lacks(int wharfType, int boatType)
        {
            var wharves = _city.Buildings().Where(b => b.Type == wharfType && b.Workers > 0).ToArray();
            int boats   = wharves.Count(HasBoat) + _city.Buildings().Count(b => b.Type == BuildingCatalog.Shipwright && b.Workers > 0 && b.Order == (ToBuild | boatType));
            return boats < wharves.Length;
        }

        private Building? WharfWithout(int wharfType) =>
            _city.Buildings().Where(b => b.Type == wharfType && !HasBoat(b)).Cast<Building?>().FirstOrDefault();

        private bool HasBoat(Building wharf) => wharf.OrderedBoat != 0 && IsBoatOf(_city.Figure(wharf.OrderedBoat), wharf);

        // ---- Ships that come to be repaired

        /// <summary>The shipwright at work with the fewest ships waiting and, among those, the closest one. Null if there is none.</summary>
        public Building? BestFor(Figure ship) =>
            _city.Buildings().Where(b => b.Type == BuildingCatalog.Shipwright && b.HasRoad && b.Workers > 0)
                .OrderBy(WaitingFor).ThenBy(b => (b.X - ship.At.X) * (b.X - ship.At.X) + (b.Y - ship.At.Y) * (b.Y - ship.At.Y)).Cast<Building?>().FirstOrDefault();

        /// <summary>The ship waits for its turn. False if there is no place for it.</summary>
        public bool Receive(Building shipwright, Figure ship)
        {
            if (shipwright.RepairQueue == 0)
            {
                var taken = _city.Buildings().Where(b => b.Type == BuildingCatalog.Shipwright).Select(b => (int)b.RepairQueue).ToHashSet();
                int free  = Enumerable.Range(1, RepairQueue.Count).FirstOrDefault(number => !taken.Contains(number));
                if (free == 0) return false;
                shipwright.RepairQueue = (byte)free;
                QueueOf(shipwright).Start();
            }
            return QueueOf(shipwright).Add(ship.Id);
        }

        /// <summary>The ship does not wait any longer.</summary>
        public void Dismiss(Figure ship)
        {
            if (_city.Building(ship.Target) is { InUse: true, Type: BuildingCatalog.Shipwright, RepairQueue: > 0 } shipwright) QueueOf(shipwright).Remove(ship.Id);
        }

        private RepairQueue QueueOf(Building shipwright) => _city.RepairQueue(shipwright.RepairQueue - 1);
    }
}

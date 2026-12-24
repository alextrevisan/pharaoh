using System;
using System.Collections.Generic;
using System.Linq;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.GameData
{
    /// <summary>What the player wants done with a resource. The last two let the overseer choose how much to keep.</summary>
    public enum TradeOrder { None, Import, Export, ImportAsNeeded, ExportSurplus }

    /// <summary>A city of the kingdom, or beyond, by its place in the original's list.</summary>
    public enum CityKind { Ours, PharaohTrading, Pharaoh, EgyptianTrading, Egyptian, ForeignTrading, Foreign }

    /// <summary>
    /// Trade with other cities, as the saved game keeps it. Every mission has its own cities, goods, quotas and
    /// prices, and its events change them, so nothing here is fixed.
    /// </summary>
    public sealed class Commerce
    {
        public const int Resources = 36, MostLevel = 200;
        /// <summary>Quotas and levels are counted in loads of this many pieces.</summary>
        public const int Load = 100;

        private const int CityData = 28, CityList = 50, PriceList = 53, Quotas = 114, Traded = 115, KingdomMap = 142;
        private const int OrdersAt = 29182, LevelsAt = 29254, StockpiledAt = 29792;
        private const int ObjectSize = 98, OpenAt = 27;

        private readonly SaveFile _file;

        internal Commerce(SaveFile file) => _file = file;

        public IEnumerable<TradeCity> Cities => Enumerable.Range(0, _file[CityList].Length / TradeCity.Size)
            .Select(number => new TradeCity(_file[CityList], number)).Where(city => city.InUse);

        /// <summary>The cities that trade, whether or not their route is open.</summary>
        public IEnumerable<TradeCity> Partners => Cities.Where(city => city.CanTrade);

        /// <summary>What a load costs to whoever buys it, and what the one who sells it gets.</summary>
        public (int Buyer, int Seller) PriceOf(int resource) =>
            (ReadInt32LittleEndian(_file[PriceList].AsSpan(resource * 8)), ReadInt32LittleEndian(_file[PriceList].AsSpan(resource * 8 + 4)));

        /// <summary>Loads that the city trades in a year, and how many it already did in this one.</summary>
        public int QuotaOf(TradeCity city, int resource)  => ReadUInt16LittleEndian(_file[Quotas].AsSpan(OnRoute(city, resource)));
        public int TradedWith(TradeCity city, int resource) => ReadUInt16LittleEndian(_file[Traded].AsSpan(OnRoute(city, resource)));

        internal void CountLoad(TradeCity city, int resource) =>
            WriteUInt16LittleEndian(_file[Traded].AsSpan(OnRoute(city, resource)), (ushort)(TradedWith(city, resource) + 1));

        internal void TurnYear() => Array.Clear(_file[Traded]);

        public TradeOrder OrderOf(int resource) => (TradeOrder)Get(OrdersAt + resource * 2);

        /// <summary>Loads to import up to, or to keep when exporting.</summary>
        public int LevelOf(int resource) => Get(LevelsAt + resource * 2);

        public void SetOrder(int resource, TradeOrder order) => Set(OrdersAt + resource * 2, (int)order);
        public void SetLevel(int resource, int loads) => Set(LevelsAt + resource * 2, Math.Clamp(loads, 0, MostLevel));

        /// <summary>Nobody may use or sell what is stockpiled.</summary>
        public bool IsStockpiled(int resource) => Get(StockpiledAt + resource * 4) != 0;
        public void SetStockpiled(int resource, bool value) => Set(StockpiledAt + resource * 4, value ? 1 : 0);

        public bool CanBuy(int resource)  => Partners.Any(city => city.Sells(resource));
        public bool CanSell(int resource) => Partners.Any(city => city.Buys(resource));

        /// <summary>Pays for a trade route. False if it is open already or the city does not trade.</summary>
        public bool Open(TradeCity city, SavedCity payer)
        {
            if (!city.CanTrade || city.IsOpen) return false;
            payer.Pay(city.Cost);
            city.IsOpen = true;
            // The map of the kingdom has its own mark.
            int at = city.MapObject * ObjectSize + OpenAt;
            if (at < _file[KingdomMap].Length) _file[KingdomMap][at] = 1;
            return true;
        }

        private static int OnRoute(TradeCity city, int resource) => (city.Route * Resources + resource) * 4;
        private int Get(int at) => ReadInt16LittleEndian(_file[CityData].AsSpan(at));
        private void Set(int at, int value) => WriteInt16LittleEndian(_file[CityData].AsSpan(at), (short)value);
    }

    /// <summary>One of the cities of the kingdom, read and written directly in its saved game record.</summary>
    public readonly struct TradeCity(byte[] records, int number)
    {
        internal const int Size = 106, Slots = 3;
        private const int BuysAt = 6, SellsAt = 42, CostAt = 78, DelayAt = 82, MapObjectAt = 86, SlotsAt = 90;

        private Span<byte> Record => records.AsSpan(number * Size, Size);

        public int Number    => number;
        public bool InUse    => Record[0] != 0;
        public CityKind Kind => (CityKind)Record[2];
        /// <summary>Line of the section of texts with the names of the cities.</summary>
        public int Name      => Record[3];
        public int Route     => Record[4];
        public bool IsOpen   { get => Record[5] != 0; internal set => Record[5] = value ? (byte)1 : (byte)0; }
        public bool IsBySea  => Record[88] != 0;
        public int Cost      => ReadInt16LittleEndian(Record[CostAt..]);
        public int MapObject => ReadInt16LittleEndian(Record[MapObjectAt..]);
        public bool CanTrade => Kind is CityKind.PharaohTrading or CityKind.EgyptianTrading or CityKind.ForeignTrading;

        public bool Buys(int resource)  => Record[BuysAt + resource] != 0;
        public bool Sells(int resource) => Record[SellsAt + resource] != 0;

        /// <summary>Days until it may send another caravan.</summary>
        internal int Delay { get => ReadInt16LittleEndian(Record[DelayAt..]); set => WriteInt16LittleEndian(Record[DelayAt..], (short)value); }

        internal int Trader(int slot) => ReadInt16LittleEndian(Record[(SlotsAt + slot * 2)..]);
        internal void SetTrader(int slot, int figure) => WriteInt16LittleEndian(Record[(SlotsAt + slot * 2)..], (short)figure);
    }
}

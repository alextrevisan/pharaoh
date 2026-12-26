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

        private const int CityData = 28, CityList = 50, PriceList = 53, Quotas = 114, Traded = 115, KingdomMap = 142, KingdomPaths = 143;
        // Months left of each change by the gods, in the city data.
        private const int MoreTradeAt = 37724, MuchLessTradeAt = 37726, LessTradeAt = 37728;
        internal static readonly int[] QuotaSteps = [0, 15, 25, 40];
        private const int OrdersAt = 29182, LevelsAt = 29254, StockpiledAt = 29792;
        private const int MapObjects = 200, OpenAt = 27;

        private readonly SaveFile _file;

        // The files of the missions have smaller items than the saved games, with the same start.
        private int ObjectSize => _file[KingdomMap].Length / MapObjects;

        internal Commerce(SaveFile file) => _file = file;

        public IEnumerable<TradeCity> Cities => Enumerable.Range(0, _file[CityList].Length / TradeCity.Size)
            .Select(number => new TradeCity(_file[CityList], number)).Where(city => city.InUse);

        /// <summary>The cities that trade, whether or not their route is open.</summary>
        public IEnumerable<TradeCity> Partners => Cities.Where(city => city.CanTrade);

        /// <summary>
        /// How many kinds of luxuries people can have. Those of each city are of one kind, and ours are of the first one.
        /// Only what is imported now counts.
        /// </summary>
        public int KindsOfLuxuries(bool makesOwn)
        {
            // By the name of the city.
            const string kinds = "001000020304564000300403205100010000420000034270704071400510030011";
            bool isImported = OrderOf(Luxuries) is TradeOrder.Import or TradeOrder.ImportAsNeeded;
            var found = Partners.Where(city => isImported && city.IsOpen && city.Sells(Luxuries) && QuotaOf(city, Luxuries) > 0)
                .Select(city => city.Name < kinds.Length ? kinds[city.Name] : kinds[0]).ToHashSet();
            if (makesOwn) found.Add(kinds[0]);
            return found.Count;
        }
        private const int Luxuries = 19;

        /// <summary>What a load costs to whoever buys it, and what the one who sells it gets.</summary>
        public (int Buyer, int Seller) PriceOf(int resource) =>
            (ReadInt32LittleEndian(_file[PriceList].AsSpan(resource * 8)), ReadInt32LittleEndian(_file[PriceList].AsSpan(resource * 8 + 4)));

        /// <summary>Loads that the city trades in a year, which Ra may change for some months.</summary>
        public int QuotaOf(TradeCity city, int resource)
        {
            int step = Array.IndexOf(QuotaSteps, UsualQuotaOf(city, resource));
            if (step <= 0) return UsualQuotaOf(city, resource);
            int change = (Get(MoreTradeAt) > 0 ? 1 : 0) - (Get(MuchLessTradeAt) > 0 ? 2 : 0) - (Get(LessTradeAt) > 0 ? 1 : 0);
            return QuotaSteps[Math.Clamp(step + Math.Max(change, -2), 0, QuotaSteps.Length - 1)];
        }

        /// <summary>The same, whatever the gods do.</summary>
        internal int UsualQuotaOf(TradeCity city, int resource) => ReadUInt16LittleEndian(_file[Quotas].AsSpan(OnRoute(city, resource)));

        /// <summary>Loads of it already traded in this year.</summary>
        public int TradedWith(TradeCity city, int resource) => ReadUInt16LittleEndian(_file[Traded].AsSpan(OnRoute(city, resource)));

        /// <summary>What the city earned in this year with another, at the prices of today. It is negative if it bought more than it sold.</summary>
        public int ProfitWith(TradeCity city) => Enumerable.Range(1, Resources - 1).Sum(resource =>
            TradedWith(city, resource) * (city.Sells(resource) ? -PriceOf(resource).Buyer : city.Buys(resource) ? PriceOf(resource).Seller : 0));

        /// <summary>How much of all that may be exported to a city in a year already was, or imported from it, from 0 to 1.</summary>
        public double ShareTraded(TradeCity city, bool isExport)
        {
            var goods = Enumerable.Range(1, Resources - 1).Where(resource => isExport ? city.Buys(resource) : city.Sells(resource)).ToArray();
            int most  = goods.Sum(resource => QuotaOf(city, resource));
            return most == 0 ? 0 : (double)goods.Sum(resource => TradedWith(city, resource)) / most;
        }

        internal void SetPrice(int resource, (int Buyer, int Seller) price)
        {
            WriteInt32LittleEndian(_file[PriceList].AsSpan(resource * 8), price.Buyer);
            WriteInt32LittleEndian(_file[PriceList].AsSpan(resource * 8 + 4), price.Seller);
        }

        internal void SetQuota(TradeCity city, int resource, int loads) =>
            WriteUInt16LittleEndian(_file[Quotas].AsSpan(OnRoute(city, resource)), (ushort)loads);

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

        /// <summary>Some city that trades sells it, or buys it. It may be only among those with an open route.</summary>
        public bool CanBuy(int resource, bool isOpen = false)  => Partners.Any(city => city.Sells(resource) && QuotaOf(city, resource) > 0 && (city.IsOpen || !isOpen));
        public bool CanSell(int resource, bool isOpen = false) => Partners.Any(city => city.Buys(resource) && QuotaOf(city, resource) > 0 && (city.IsOpen || !isOpen));

        // The files number the images of the cities in one of two ways, this far from each other.
        private const int FirstCityImage = 13781, LastCityImage = 13840, OtherNumbering = 539;

        private static GameImage? CityImage(int number) =>
            GameImage.FromNumber(number is >= FirstCityImage + OtherNumbering and <= LastCityImage + OtherNumbering ? number - OtherNumbering : number);

        /// <summary>What the map of the kingdom shows: cities and the names of the regions.</summary>
        public IEnumerable<MapMark> Marks
        {
            get
            {
                const int cityMark = 1, regionMark = 2;
                var map = _file[KingdomMap];
                for (int at = 0, size = ObjectSize; size > 0 && at + size <= map.Length; at += size)
                {
                    if (map[at] is not (cityMark or regionMark) || map[at + 1] == 0) continue;
                    int number = at / size;
                    var city   = map[at] == cityMark ? Cities.Where(each => each.MapObject == number).Select(each => (TradeCity?)each).FirstOrDefault() : null;
                    if (map[at] == cityMark && city == null) continue;
                    yield return new MapMark(ReadInt16LittleEndian(map.AsSpan(at + 4)), ReadInt16LittleEndian(map.AsSpan(at + 6)),
                        CityImage(ReadInt16LittleEndian(map.AsSpan(at + 12))), map[at + 19], map[at + 25], city);
                }
            }
        }

        /// <summary>The way that the caravans of the city take on the map of the kingdom.</summary>
        public IReadOnlyList<(int X, int Y)> PathOf(TradeCity city)
        {
            const int size = 324, first = 8, step = 6, countAt = 321;
            var path = _file[KingdomPaths].AsSpan(city.Route * size, size).ToArray();
            return Enumerable.Range(0, Math.Min((int)path[countAt], (countAt - first) / step))
                .Select(i => ((int)ReadUInt16LittleEndian(path.AsSpan(first + i * step)), (int)ReadUInt16LittleEndian(path.AsSpan(first + i * step + 2)))).ToArray();
        }

        /// <summary>The route goes by water.</summary>
        internal bool IsBySea(int route)
        {
            const int size = 324, kindAt = 320, sea = 2;
            return route >= 0 && (route + 1) * size <= _file[KingdomPaths].Length && _file[KingdomPaths][route * size + kindAt] == sea;
        }

        /// <summary>Months that troops take to the end of a route on the map of the kingdom.</summary>
        internal int MonthsTo(int route)
        {
            const int size = 324, lengthAt = 308, kindAt = 320, usable = 322, perMonth = 400, unknown = 12;
            if (route < 0 || (route + 1) * size > _file[KingdomPaths].Length) return unknown;
            var path = _file[KingdomPaths].AsSpan(route * size, size);
            return path[kindAt] == 0 || path[usable] == 0 ? unknown : Math.Max(1, path[0] * ReadInt32LittleEndian(path[lengthAt..]) / perMonth);
        }

        /// <summary>Pays for a trade route. False if it is open already or the city does not trade.</summary>
        public bool Open(TradeCity city, SavedCity payer)
        {
            if (!city.CanTrade || city.IsOpen) return false;
            payer.Pay(city.Cost);
            SetOpen(city, true);
            return true;
        }

        internal void SetOpen(TradeCity city, bool value)
        {
            city.IsOpen = value;
            // The map of the kingdom has its own mark.
            int at = city.MapObject * ObjectSize + OpenAt;
            if (at < _file[KingdomMap].Length) _file[KingdomMap][at] = value ? (byte)1 : (byte)0;
        }

        // What each city of the map of the kingdom sells and buys, and what it is.
        private const int MapImageAt = 12, MapKindAt = 24, MapNameAt = 25;
        internal const int MadeAt = 30, MostMade = 14, BoughtAt = 52, MostBought = 8;
        private static readonly byte[] ForeignImages =
        [
            11, 11, 14, 9, 11, 11, 9, 15, 11, 14, 11, 14, 1, 14, 16, 9, 11, 11, 9, 11, 11, 16,
            11, 9, 14, 11, 0, 5, 11, 11, 11, 4, 11, 11, 11, 11, 2, 12, 11, 11, 11, 11, 3, 14,
            11, 9, 11, 11, 11, 9, 10, 11, 11, 11, 15, 11, 9, 4, 4, 11, 11, 14, 11, 11, 4, 4,
        ];

        /// <summary>
        /// The city starts or stops trading, or goes to another side. Only while it trades does the list have its goods, which
        /// always are in the map of the kingdom.
        /// </summary>
        internal void ChangeKind(TradeCity city, CityKind kind)
        {
            city.Kind = kind;
            if (!city.CanTrade) SetOpen(city, false);
            int size = ObjectSize, at = city.MapObject * size;
            if (at < 0 || at + size > _file[KingdomMap].Length || _file[KingdomMap][at] == 0) return;
            var place = _file[KingdomMap].AsSpan(at, size);
            int image = ReadInt16LittleEndian(place[MapImageAt..]);
            int shift = image >= FirstCityImage + OtherNumbering ? OtherNumbering : 0;
            place[MapKindAt] = (byte)kind;
            WriteInt16LittleEndian(place[MapImageAt..], (short)(shift + ImageOf(kind, place[MapNameAt])));
            FillGoods(city, place);
            ForgetOrders();
        }

        /// <summary>Cities that began to trade in games saved before their goods were filled in get them.</summary>
        internal void MendGoods()
        {
            foreach (var city in Partners.ToArray())
                if (!Enumerable.Range(1, Resources - 1).Any(resource => city.Sells(resource) || city.Buys(resource))) ChangeKind(city, city.Kind);
        }

        private static void FillGoods(TradeCity city, ReadOnlySpan<byte> place)
        {
            var made = place.Slice(MadeAt, MostMade);
            var bought = place.Slice(BoughtAt, MostBought);
            for (int resource = 1; resource < Resources; resource++)
                city.SetGoods(resource, city.CanTrade && bought.Contains((byte)resource), city.CanTrade && made.Contains((byte)resource));
        }

        /// <summary>Nothing is left to import or to export with nobody to do it with.</summary>
        private void ForgetOrders()
        {
            for (int resource = 1; resource < Resources; resource++)
            {
                bool isLost = OrderOf(resource) switch
                {
                    TradeOrder.Import or TradeOrder.ImportAsNeeded => !CanBuy(resource, isOpen: true),
                    TradeOrder.Export or TradeOrder.ExportSurplus  => !CanSell(resource, isOpen: true),
                    _                                              => false,
                };
                if (isLost) SetOrder(resource, TradeOrder.None);
            }
        }

        /// <summary>The picture of a city by its kind. Foreign ones have their own, by the name of the city.</summary>
        private static int ImageOf(CityKind kind, int name)
        {
            return FirstCityImage + kind switch
            {
                CityKind.PharaohTrading  => 36,
                CityKind.Pharaoh         => 37,
                CityKind.EgyptianTrading => 6,
                CityKind.Egyptian        => 24,
                CityKind.ForeignTrading  => ForeignImages[Math.Min(name, ForeignImages.Length - 1)],
                CityKind.Foreign         => 17 + ForeignImages[Math.Min(name, ForeignImages.Length - 1)],
                _                        => 0,
            };
        }

        private static int OnRoute(TradeCity city, int resource) => (city.Route * Resources + resource) * 4;
        private int Get(int at) => ReadInt16LittleEndian(_file[CityData].AsSpan(at));
        private void Set(int at, int value) => WriteInt16LittleEndian(_file[CityData].AsSpan(at), (short)value);
    }

    /// <summary>Something on the map of the kingdom. The name is a line of the texts of cities, or of regions if it is not one.</summary>
    public readonly record struct MapMark(int X, int Y, GameImage? Image, int NameSide, int Name, TradeCity? City);

    /// <summary>One of the cities of the kingdom, read and written directly in its saved game record.</summary>
    public readonly struct TradeCity(byte[] records, int number)
    {
        internal const int Size = 106, Slots = 3;
        private const int BuysAt = 6, SellsAt = 42, CostAt = 78, DelayAt = 82, MapObjectAt = 86, SlotsAt = 90;

        private Span<byte> Record => records.AsSpan(number * Size, Size);

        public int Number    => number;
        public bool InUse    => Record[0] != 0;
        public CityKind Kind { get => (CityKind)Record[2]; internal set => Record[2] = (byte)value; }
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
        internal void SetGoods(int resource, bool buys, bool sells) =>
            (Record[BuysAt + resource], Record[SellsAt + resource]) = (buys ? (byte)1 : (byte)0, sells ? (byte)1 : (byte)0);

        /// <summary>Days until it may send another caravan.</summary>
        internal int Delay { get => ReadInt16LittleEndian(Record[DelayAt..]); set => WriteInt16LittleEndian(Record[DelayAt..], (short)value); }

        internal int Trader(int slot) => ReadInt16LittleEndian(Record[(SlotsAt + slot * 2)..]);
        internal void SetTrader(int slot, int figure) => WriteInt16LittleEndian(Record[(SlotsAt + slot * 2)..], (short)figure);

        /// <summary>A trader is gone, wherever that was.</summary>
        internal void Forget(int figure)
        {
            for (int slot = 0; slot < Slots; slot++)
                if (Trader(slot) == figure) SetTrader(slot, 0);
        }
    }
}

using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Pharaoh.Core.GameData
{
    /// <summary>What a storage yard, granary or bazaar does with a resource. A bazaar only knows the first two.</summary>
    public enum StorageOrder : byte { Accept, Refuse, Get, Empty }

    /// <summary>Those who take things from a storage yard or granary. Traders bring some too.</summary>
    [Flags]
    public enum StoreUsers
    {
        None = 0, Bazaars = 1, Caravans = 2, Ships = 4, Recruiters = 8, Workshops = 16, Monuments = 32, Stores = 64, Festivals = 128, Tombs = 256, Requests = 512,
    }

    /// <summary>The special orders of one building, for each resource it may have.</summary>
    public sealed class StorageOrders
    {
        /// <summary>The most of a resource goes from a quarter of the place to all of it.</summary>
        public const int Capacity = 3200, Quarter = Capacity / 4;

        internal const int Size = 196, Count = 200, Resources = 36;
        private const int BarredAt = 0, BuildingAt = 4, InUseAt = 8, FirstOrder = 10, FirstLimit = 52, BarredSize = 4;

        private readonly byte[] _all;
        private readonly int _number;

        internal StorageOrders(byte[] all, int number) => (_all, _number) = (all, number);

        private Span<byte> Record => _all.AsSpan(_number * Size, Size);

        internal bool InUse => Record[InUseAt] != 0;

        /// <summary>Takes the record for a new building, which accepts only these resources, or everything.</summary>
        internal void Create(int building, IReadOnlyCollection<int>? accepted)
        {
            Clear();
            BinaryPrimitives.WriteInt32LittleEndian(Record[BuildingAt..], building);
            Record[InUseAt] = 1;
            if (accepted == null) return;
            for (int resource = 0; resource < Resources; resource++)
                if (!System.Linq.Enumerable.Contains(accepted, resource)) this[resource] = StorageOrder.Refuse;
            for (int at = FirstLimit; at < Size; at += 2) BinaryPrimitives.WriteInt16LittleEndian(Record[at..], Capacity);
        }

        internal void Clear() => Record.Clear();

        public StorageOrder this[int resource]
        {
            get => (StorageOrder)Record[FirstOrder + resource];
            set => Record[FirstOrder + resource] = (byte)value;
        }

        /// <summary>Those who may not use the building. The original leaves this part of the record empty.</summary>
        public StoreUsers Barred
        {
            get => (StoreUsers)BinaryPrimitives.ReadInt32LittleEndian(Record[BarredAt..]);
            set => BinaryPrimitives.WriteInt32LittleEndian(Record[BarredAt..], (int)value);
        }

        /// <summary>The building receives no more than this.</summary>
        public int LimitOf(int resource) => Math.Clamp((int)BinaryPrimitives.ReadInt16LittleEndian(Record[(FirstLimit + resource * 2)..]), Quarter, Capacity);

        public void ChangeLimit(int resource, int quarters) =>
            BinaryPrimitives.WriteInt16LittleEndian(Record[(FirstLimit + resource * 2)..], (short)Math.Clamp(LimitOf(resource) + quarters * Quarter, Quarter, Capacity));

        /// <summary>The next order, in the sequence in which the clicks go through them.</summary>
        public void Advance(int resource, bool isBazaar) => this[resource] = this[resource] switch
        {
            StorageOrder.Accept when isBazaar => StorageOrder.Refuse,
            StorageOrder.Accept => StorageOrder.Get,
            StorageOrder.Get    => StorageOrder.Empty,
            StorageOrder.Empty  => StorageOrder.Refuse,
            _                   => StorageOrder.Accept,
        };

        /// <summary>The order and the limit of each resource and who may not come, to give them to another building.</summary>
        public byte[] Copy() => [.. Record.Slice(FirstOrder, Resources), .. Record.Slice(FirstLimit, Resources * 2), .. Record.Slice(BarredAt, BarredSize)];

        public void Paste(byte[] orders)
        {
            orders.AsSpan(0, Resources).CopyTo(Record[FirstOrder..]);
            orders.AsSpan(Resources, Resources * 2).CopyTo(Record[FirstLimit..]);
            orders.AsSpan(Resources * 3, BarredSize).CopyTo(Record[BarredAt..]);
        }

        public void RefuseAll()
        {
            for (int resource = 0; resource < Resources; resource++) this[resource] = StorageOrder.Refuse;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>One of the messages the player received, read and written directly in its saved game record.</summary>
    public readonly struct StoredMessage(byte[] records, int index)
    {
        internal const int Size = 48;
        private const int TypeAt = 0, PlaceAt = 4, YearAt = 8, NumberAt = 10, OrderAt = 12, ReadAt = 14, MonthAt = 15, TextAt = 16, TitleAt = 18, OtherTextAt = 20;
        private const int CityAt = 22, AmountAt = 24, ItemAt = 26, MonthsAt = 28, MonthsToAttackAt = 30, ReasonAt = 32, ReasonCityAt = 34, GrantedAt = 36;
        private const int ReasonAmountAt = 40, ReasonItemAt = 42;

        private Span<byte> Record => records.AsSpan(index * Size, Size);
        private short Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);

        /// <summary>The place of the message in the list of the file, which does not change until it is deleted.</summary>
        public int Index    => index;
        /// <summary>The number of its text in the file of messages, or 0 if there is no message here.</summary>
        public int Number   { get => Get(NumberAt); internal set => Set(NumberAt, value); }
        public int Year     => Get(YearAt);
        public int Month    => Record[MonthAt];
        /// <summary>The type of the building it is about, or 0.</summary>
        public int Building => ReadInt32LittleEndian(Record[TypeAt..]);
        /// <summary>The number of the event of the request it is about, when it tells of one.</summary>
        internal int Request => ReadInt32LittleEndian(Record[TypeAt..]);
        internal (int Item, int Amount) Asked => (Get(ItemAt), Get(AmountAt));
        /// <summary>The number of the army it is about, when it tells of an attack.</summary>
        internal int Invasion { get => ReadInt32LittleEndian(Record[TypeAt..]); set => WriteInt32LittleEndian(Record[TypeAt..], value); }
        /// <summary>The number in the grid of the files of the cell where it happened, or 0.</summary>
        internal int Cell { get => ReadInt32LittleEndian(Record[PlaceAt..]); set => WriteInt32LittleEndian(Record[PlaceAt..], value); }
        public bool IsRead  { get => Record[ReadAt] != 0; set => Record[ReadAt] = value ? (byte)1 : (byte)0; }
        internal int Order  => (ushort)Get(OrderAt);
        /// <summary>Whether its text is made of the phrases of the events.</summary>
        public bool HasPhrases => Get(TitleAt) >= 0;

        internal void Write(int number, int year, int month, int order, int building)
        {
            Record.Clear();
            WriteInt32LittleEndian(Record[TypeAt..], building);
            (Number, Record[MonthAt]) = (number, (byte)month);
            Set(YearAt, year);
            Set(OrderAt, order);
            foreach (int at in new[] { TitleAt, TextAt, OtherTextAt }) Set(at, -1);
        }

        internal void Write(EventNews news, EventPhrases phrases, Func<int, int> cityOf)
        {
            Set(TitleAt, phrases.NumberOf(news.Title));
            Set(TextAt, phrases.NumberOf(news.Text));
            Set(ReasonAt, phrases.NumberOf(news.Reason));
            Set(CityAt, cityOf(news.Facts.City));
            Set(AmountAt, news.Facts.Amount);
            Set(GrantedAt, news.Facts.Amount);
            Set(ItemAt, news.Facts.Item);
            Set(MonthsAt, news.Facts.Months);
            Set(MonthsToAttackAt, news.Facts.Months);
            Set(ReasonCityAt, cityOf(news.ReasonFacts.City));
            Set(ReasonAmountAt, news.ReasonFacts.Amount);
            Set(ReasonItemAt, news.ReasonFacts.Item);
        }

        internal EventNews Read(EventPhrases phrases, Func<int, int> nameOf)
        {
            int months = Get(MonthsAt) != 0 ? Get(MonthsAt) : Get(MonthsToAttackAt);
            return new EventNews(phrases.NameOf(Get(TitleAt)), phrases.NameOf(Get(TextAt)), phrases.NameOf(Get(ReasonAt)),
                new EventFacts(Get(ItemAt), Get(AmountAt), months, nameOf(Get(CityAt))),
                new EventFacts(Get(ReasonItemAt), Get(ReasonAmountAt), months, nameOf(Get(ReasonCityAt))), 0, GiftAnswer.None);
        }
    }

    /// <summary>The messages the player received, which stay in the saved game until they are deleted.</summary>
    public sealed class MessageLog(SavedCity city)
    {
        public const int Request = 130, General = 131, Gift = 132, Attack = 113, Landing = 133;
        /// <summary>There is enough to answer a request.</summary>
        public const int EnoughDeben = 309, EnoughGoods = 314;
        // Those about an army, whose place is wherever it is now.
        private static readonly int[] AboutArmies = [122, 123, Landing, 313, 320];
        private static readonly (string Title, int Number)[] Templates =
        [
            ("eg_city_saved", 262), ("battle_won", 263), ("sandstorm", 264), ("landslide", 264), ("stormy_seas", 265), ("egyptian_city_attacked", 266),
            ("wage_change_title_I", 267), ("wage_change_title_D", 268), ("bad_water", 269), ("goldmine_cavein", 270), ("earthquake", 261), ("distant_battle", 272),
            ("demand_change_title_I", 273), ("demand_change_title_D", 274), ("great_festival", 275), ("project", 276),
            ("price_change_title_I", 277), ("price_change_title_D", 278), ("famine", 330), ("eg_city_falls", 338), ("foreign_city_conquered", 339),
        ];
        private const int RecordsChunk = 77, OrderChunk = 78, CountChunk = 79;

        private byte[] Records => city.File[RecordsChunk];
        private IEnumerable<StoredMessage> Slots => Enumerable.Range(0, Records.Length / StoredMessage.Size).Select(index => new StoredMessage(Records, index));

        /// <summary>All of them, from the last one that came.</summary>
        public IReadOnlyList<StoredMessage> All => Slots.Where(each => each.Number != 0).OrderByDescending(each => each.Order).ToArray();

        public bool HasUnread => Unread > 0;
        public int Unread => Slots.Count(each => each.Number != 0 && !each.IsRead);

        /// <summary>Keeps a message with the date of today. Null when there is no room for more.</summary>
        public StoredMessage? Add(int number, int building = 0, (int X, int Y)? place = null)
        {
            var free = Slots.Where(each => each.Number == 0).Take(1).ToArray();
            if (free.Length == 0) return null;
            int order = BitConverter.ToInt32(city.File[OrderChunk]);
            free[0].Write(number, city.CurrentYear, city.CurrentMonth, order, building);
            if (place is { } at && city.Map.Contains(at.X, at.Y)) free[0].Cell = city.Map.GridCell(at.X, at.Y);
            BitConverter.TryWriteBytes(city.File[OrderChunk], order + 1);
            Count();
            return free[0];
        }

        /// <summary>The message of the file that gives the news of an event their window. The words are those of the event.</summary>
        public static int NumberOf(EventNews news)
        {
            if (news.Answers != GiftAnswer.None || news.Title.StartsWith("gift", StringComparison.Ordinal)) return Gift;
            if (news.Invasion != 0) return Landing;
            if (news.Title.Contains("_attacks_you", StringComparison.Ordinal)) return Attack;
            foreach (var (title, number) in Templates)
                if (news.Title.StartsWith(title, StringComparison.Ordinal)) return number;
            return news.Title.EndsWith("_P", StringComparison.Ordinal) || news.Title.EndsWith("_C", StringComparison.Ordinal) ? Request : General;
        }

        /// <summary>Keeps the news of an event.</summary>
        public StoredMessage? Add(EventNews news, EventPhrases phrases)
        {
            int about = city.Events.Has(news.Event) && city.Events[news.Event].IsWaiting ? news.Event : news.Invasion;
            if (Add(NumberOf(news), about, news.Place) is not { } message) return null;
            message.Write(news, phrases, name => city.Commerce.Cities.Where(each => name >= 0 && each.Name == name).Select(each => each.Number).FirstOrDefault(-1));
            return message;
        }

        /// <summary>What a message made of phrases said. The gifts can no longer be answered here.</summary>
        public EventNews NewsOf(StoredMessage message, EventPhrases phrases) =>
            message.Read(phrases, number => city.Commerce.Cities.Where(each => each.Number == number).Select(each => each.Name).FirstOrDefault(-1));

        /// <summary>Tells that there is enough to answer a request.</summary>
        public static bool TellsReady(int number) => number is EnoughDeben or EnoughGoods;

        /// <summary>The request that a message is about, while it waits for an answer. Null if it is about something else.</summary>
        public ScenarioEvent? RequestOf(StoredMessage message)
        {
            if (!city.Events.Has(message.Request) || city.Events[message.Request] is not { IsWaiting: true } request) return null;
            bool isAbout = TellsReady(message.Number)
                ? request.Item == EventItems.Deben == (message.Number == EnoughDeben)
                : message.HasPhrases && message.Asked == (request.Item, request.Amount);
            return isAbout ? request : null;
        }

        /// <summary>Where it happened. An army is found where it is now, and otherwise where it arrived. Null if it says nothing of a place.</summary>
        public (int X, int Y)? PlaceOf(StoredMessage message)
        {
            if (AboutArmies.Contains(message.Number) && message.Invasion != 0
                && city.AllCompanies().Where(each => each is { IsArmy: true, IsOurs: false } && each.Invasion == message.Invasion)
                    .Select(each => ((int X, int Y)?)each.Post).FirstOrDefault() is { } post && post != (0, 0)) return post;
            return message.Cell > 0 ? city.Map.PlaceOf(message.Cell) : null;
        }

        /// <summary>Where the troubles since the last year happened, in the order of the file. The caller knows which messages tell of trouble.</summary>
        public IReadOnlyList<(int X, int Y)> Spots(Func<StoredMessage, bool> isTrouble) =>
            Slots.Where(each => each.Number != 0 && each.Year >= city.CurrentYear - 1 && isTrouble(each)).Select(PlaceOf).OfType<(int X, int Y)>().ToArray();

        public void Delete(StoredMessage message)
        {
            message.Number = 0;
            Count();
        }

        /// <summary>Deletes those already read, except the ones to keep, such as the lessons.</summary>
        public void DeleteRead(Func<StoredMessage, bool> isKept)
        {
            foreach (var message in All.Where(each => each.IsRead && !isKept(each)).ToArray()) Delete(message);
        }

        /// <summary>Deletes those that came this many years ago or more, read or not, except the ones to keep.</summary>
        public void DeleteOld(int years, Func<StoredMessage, bool> isKept)
        {
            foreach (var message in All.Where(each => city.CurrentYear - each.Year >= years && !isKept(each)).ToArray()) Delete(message);
        }

        private void Count() => BitConverter.TryWriteBytes(city.File[CountChunk], Slots.Count(each => each.Number != 0));
    }
}

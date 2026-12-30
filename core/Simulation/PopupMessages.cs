using System;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Kinds of messages that the player may have at the top of the screen only. The numbers are those of the original.</summary>
    [Flags]
    public enum PopupKind
    {
        None = 0, Flood = 1 << 1, Population = 1 << 2, Compliance = 1 << 3, Kingdom = 1 << 4, Festivals = 1 << 5, SmallBlessings = 1 << 6,
        Prices = 1 << 7, Trade = 1 << 8, Wages = 1 << 9, Disease = 1 << 10, Malaria = 1 << 11, Employees = 1 << 12,
    }

    /// <summary>What the top of the screen says instead of opening a message.</summary>
    /// <param name="Line">In the text section of the warnings.</param>
    public readonly record struct Banner(PopupKind Kind, int Line)
    {
        public const int EnoughDeben = MessageLog.EnoughDeben, EnoughGoods = MessageLog.EnoughGoods;
        private const string KingdomRises = "rating_change_title_I";

        /// <summary>The banner for a message of the game, or null if it always opens.</summary>
        public static Banner? For(int message) => message switch
        {
            349                              => new(PopupKind.Flood, 217),
            348                              => new(PopupKind.Flood, 218),
            347                              => new(PopupKind.Flood, 219),
            342 or 346                       => new(PopupKind.Flood, 220),
            343 or 345                       => new(PopupKind.Flood, 221),
            344                              => new(PopupKind.Flood, 222),
            277                              => new(PopupKind.Prices, 223),
            278                              => new(PopupKind.Prices, 224),
            268                              => new(PopupKind.Wages, 225),
            267                              => new(PopupKind.Wages, 226),
            274                              => new(PopupKind.Trade, 227),
            273                              => new(PopupKind.Trade, 228),
            >= 100 and <= 109                => new(PopupKind.Population, 230),
            >= 321 and <= 325 or 331         => new(PopupKind.SmallBlessings, 231),
            >= 137 and <= 139                => new(PopupKind.Festivals, 232),
            EnoughGoods                      => new(PopupKind.Compliance, 233),
            326                              => new(PopupKind.Disease, 244),
            328                              => new(PopupKind.Malaria, 245),
            136                              => new(PopupKind.Employees, 269),
            _                                => null,
        };

        /// <summary>The same for the news of an event.</summary>
        public static Banner? For(EventNews news) =>
            news.Title.Equals(KingdomRises, StringComparison.OrdinalIgnoreCase) ? new(PopupKind.Kingdom, 229) : For(MessageLog.NumberOf(news));
    }
}

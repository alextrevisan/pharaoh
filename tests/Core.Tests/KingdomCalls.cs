using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

/// <summary>Requests for troops, for the tests of those who go.</summary>
internal static class KingdomCalls
{
    private const int Route = 3, ByLand = 1, BySea = 2;

    /// <summary>A request that starts next month, and has a battle some months later.</summary>
    public static ScenarioEvent Add(SavedCity city, int amount, int months, int monthsOfWay = 1, bool isBySea = false)
    {
        var path = city.File[143].AsSpan(Route * 324, 324);
        (path[0], path[320], path[322]) = (5, (byte)(isBySea ? BySea : ByLand), 1);
        BitConverter.TryWriteBytes(path[308..], monthsOfWay * 80);

        var added  = city.Events.Add(-1)!.Value;
        var record = city.File[136].AsSpan(4 + added.Number * 124, 124);
        int next   = (city.CurrentYear - city.Scenario.StartYear) * CityClock.MonthsPerYear + city.CurrentMonth + 1;
        (record[2], record[3], record[96]) = ((byte)EventKind.Request, (byte)(next % 12), (byte)RequestKind.CityUnderAttack);
        (record[97], record[98]) = (2, 1);
        foreach (var (at, value) in new[] { (4, EventItems.Troops), (12, amount), (20, next / 12), (28, Route), (36, -1), (38, -1), (44, months), (52, -1), (82, -1), (84, -1) })
            BitConverter.TryWriteBytes(record[at..], (short)value);
        return added;
    }
}

// Runs cities of the original game without Godot, so that two versions of the simulation can be compared.
//   Golden run  <pharaoh_dir> <out_dir> <months> <city>...   writes the saved game and the events of each city
//   Golden time <pharaoh_dir> <city>...                      prints the microseconds that each step of each city takes
// A city is mN, the mission N of mission1.pak, or the path of a .sav. See tests/golden.sh.
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Pharaoh.Core.State;

const int Seed = 1, CitiesAtOnce = 6, WarmupMonths = 1, TimedMonths = 2;
const int MinutesForCity = 2; // many times what the slowest takes, so only an endless loop gets there
const int StepsPerMonth = CityClock.StepsPerDay * CityClock.DaysPerMonth;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
return args switch
{
    ["run", var root, var folder, var months, .. var cities] when cities.Length > 0 => RunAll(root, folder, int.Parse(months), cities),
    ["time", var root, .. var cities] when cities.Length > 0 => TimeAll(root, cities),
    _ => Usage()
};

int Usage()
{
    Console.Error.WriteLine("usage: Golden run <pharaoh_dir> <out_dir> <months> <city>... | Golden time <pharaoh_dir> <city>...");
    return 2;
}

int RunAll(string root, string folder, int months, string[] cities)
{
    if (cities.Select(NameOf).Distinct().Count() < cities.Length)
    {
        Console.Error.WriteLine("Two cities have the same name, so one would overwrite the files of the other.");
        return 2;
    }
    Directory.CreateDirectory(folder);
    int failures = 0;
    Parallel.ForEach(cities, new ParallelOptions { MaxDegreeOfParallelism = CitiesAtOnce }, city =>
    {
        if (!Try(city, () => Run(root, folder, months, city))) Interlocked.Increment(ref failures);
    });
    return failures == 0 ? 0 : 1;
}

int TimeAll(string root, string[] cities)
{
    int failures = 0;
    foreach (string city in cities)
        if (!Try(city, () => Time(root, city))) failures++;
    return failures == 0 ? 0 : 1;
}

static bool Try(string city, Action action)
{
    // Nothing can stop a step that never ends, but the whole process.
    using var watchdog = new Timer(_ =>
    {
        Console.Error.WriteLine($"{city} failed: it ran for more than {MinutesForCity} minutes");
        Environment.Exit(1);
    }, null, TimeSpan.FromMinutes(MinutesForCity), Timeout.InfiniteTimeSpan);
    try
    {
        action();
        return true;
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"{city} failed: {e}");
        return false;
    }
}

static string NameOf(string city) => Path.GetFileNameWithoutExtension(city);

static (SavedCity City, CityLife Life) Start(string root, string name)
{
    string Find(string file) => GameInstall.Resolve(root, file) ?? throw new FileNotFoundException($"the game has no {file}");
    string Table(string file) => File.ReadAllText(Find(file), Encoding.Latin1);

    bool isMission = name.StartsWith('m') && int.TryParse(name[1..], out _);
    var city = (isMission ? SavedCity.StartMission(Find("mission1.pak"), int.Parse(name[1..])) : SavedCity.Load(name))
        ?? throw new InvalidDataException("it cannot be read");
    int difficulty = city.Difficulty;
    var life = new CityLife(city, BuildingModels.Parse(Table(BuildingModels.FileFor(difficulty))), Seed,
        EventReasons.Parse(Table("auto reason phrases.txt")), TaxTolerance.Parse(Table(TaxTolerance.FileFor(difficulty))),
        FigureModels.Parse(Table(FigureModels.FileFor(difficulty))));
    return (city, life);
}

static void Run(string root, string folder, int months, string name)
{
    var (city, life) = Start(root, name);
    var trace = new StringBuilder();
    void Note(string what) => trace.Append($"{city.CurrentYear}/{city.CurrentMonth}/{city.CurrentDay}/{city.CurrentStep} {what}\n");
    static string Facts(EventFacts facts) => $"{facts.Item},{facts.Amount},{facts.Months},{facts.City}";

    // Of a sound only the place: which file plays is picked with Random.Shared.
    life.Sounded     += sound => Note($"Sounded {sound.X},{sound.Y}");
    life.RequestReady += request => Note($"RequestReady {request.Number}");
    life.Warned      += line => Note($"Warned {line}");
    life.Announced   += message => Note($"Announced {message}");
    life.AnnouncedAt += (message, at) => Note($"AnnouncedAt {message} {at.X},{at.Y}");
    life.Told        += news => Note($"Told {news.Title} {news.Text} {news.Reason} {Facts(news.Facts)} {Facts(news.ReasonFacts)} "
        + $"{news.Event} {(int)news.Answers} {news.Invasion} {news.Place?.X},{news.Place?.Y}");
    life.Taught      += lesson => Note($"Taught {(int)lesson}");
    life.Struck      += (disaster, type, at) => Note($"Struck {(int)disaster} {type} {at.X},{at.Y}");
    life.Changed     += cells => Note($"Changed {string.Join(' ', cells.Order().Select(at => $"{at.X},{at.Y}"))}");
    life.StatusChanged += () => Note($"StatusChanged {city.Population} {city.Funds}");
    life.Won         += () => Note("Won");
    life.Lost        += () => Note("Lost");

    for (int step = 0; step < months * StepsPerMonth; step++) life.Advance();

    string output = Path.Combine(folder, NameOf(name));
    city.Save(output + ".sav");
    File.WriteAllText(output + ".trace", trace.ToString());
}

static void Time(string root, string name)
{
    var (_, life) = Start(root, name);
    for (int step = 0; step < WarmupMonths * StepsPerMonth; step++) life.Advance();
    var watch = Stopwatch.StartNew();
    for (int step = 0; step < TimedMonths * StepsPerMonth; step++) life.Advance();
    Console.WriteLine($"{NameOf(name)} {watch.Elapsed.TotalMicroseconds / (TimedMonths * StepsPerMonth):F1}");
}

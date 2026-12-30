using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class HerdsTests
{
    private const int Turn = CityClock.StepsPerDay / 2, Villager = 107;
    private static readonly FigureModels Fighters = FigureModels.Parse(
        "107,Villager,{,1,10,0,0,0,0,0,0,0,6,0,0,0,0,0,}\n102,Asp,{,7,10,5,0,0,0,0,0,7,0,0,0,0,0,}\n103,Lion,{,7,12,10,0,0,0,0,0,7,0,0,0,0,0,}\n104,Scorpion,{,7,7,4,0,0,0,0,0,6,0,0,0,0,0,}\n");
    private readonly SavedCity _city = CityLifeTests.Village().City;

    private CityLife Life() => new(_city, CityLifeTests.CityModels, seed: 1, figures: Fighters);

    private Company Herd(int type, (int X, int Y) place, int size, bool isOfBeasts = true)
    {
        var herd = _city.NewCompany(Company.FirstEnemy)!.Value;
        herd.CreateHerd(type, place, size, isOfBeasts);
        return herd;
    }

    private Figure Put(int type, (int X, int Y) at, int company = 0)
    {
        var figure = _city.FigureStore.New()!.Value;
        (figure.Type, figure.Action, figure.Source, figure.Wait, figure.Company) = (type, (FigureAction)18, at, 60, company);
        _city.FigureStore.Move(figure, at);
        figure.Fine = (at.X * Figure.CellLength + 7, at.Y * Figure.CellLength + 7);
        return figure;
    }

    private int Count(int type) => _city.Figures().Count(f => f.Type == type);

    [Theory]
    [InlineData(Beasts.Asp, 20884, 12, 21178, 6, 21178, 6)]
    [InlineData(Beasts.Lion, 21274, 11, 21498, 10, 21578, 4)]
    [InlineData(Beasts.Scorpion, 21610, 12, 21808, 6, 21808, 6)]
    public void TheBeastsOfTheLandRestStandAndStroll(int type, int walk, int walkFrames, int rest, int restFrames, int stand, int standFrames)
    {
        var beast = Put(type, (25, 25), Herd(type, (25, 25), 1).Id);
        var life  = Life();
        var seen  = new HashSet<FigureAction>();
        for (int step = 0; step < 6000; step++)
        {
            life.Advance();
            seen.Add(beast.Action);
            var (first, frames) = (int)beast.Action switch { 9 => (walk, walkFrames), 18 => (rest, restFrames), _ => (stand, standFrames) };
            Assert.InRange(beast.Image, first, first + 8 * frames - 1);
        }
        Assert.Equal([(FigureAction)9, (FigureAction)18, (FigureAction)19], seen.Order());
    }

    [Theory]
    [InlineData(Beasts.Asp)]
    [InlineData(Beasts.Lion)]
    [InlineData(Beasts.Scorpion)]
    public void TheyAttackWhoeverComesNear(int type)
    {
        var beast  = Put(type, (25, 25), Herd(type, (25, 25), 1).Id);
        var victim = Put(Villager, (28, 25));
        var life   = Life();
        for (int step = 0; step < 3000 && victim.InUse; step++) life.Advance();
        Assert.True(!victim.InUse && beast.InUse);
    }

    [Fact]
    public void DeadBeastsAreReplacedUnlessItWasTheLastOfAPack()
    {
        Put(Beasts.Asp, (25, 25), Herd(Beasts.Asp, (25, 25), 6).Id).Action = Combat.Dying;
        var lions = Herd(Beasts.Lion, (32, 32), 4);
        var lion  = Put(Beasts.Lion, (32, 32), lions.Id);
        var life  = Life();
        for (int i = 0; i < 18 * Turn; i++) life.Advance();
        Assert.True(Count(Beasts.Asp) > 0);
        Assert.Equal(2, Count(Beasts.Lion));

        foreach (var each in _city.Figures().Where(f => f.Type == Beasts.Lion).ToArray()) _city.FigureStore.Delete(each);
        for (int i = 0; i < 30 * Turn; i++) life.Advance();
        Assert.Equal(0, Count(Beasts.Lion));
    }

    /// <summary>Another animal is born every five turns, there are two in a day, and each herd has its own count.</summary>
    [Fact]
    public void EachHerdOfGameReplacesTheAnimalsItLost()
    {
        var first  = Herd(Hunting.Antelope, (28, 28), 7, isOfBeasts: false);
        var second = Herd(Hunting.Antelope, (12, 28), 7, isOfBeasts: false);
        foreach (var herd in new[] { first, second })
            for (int i = 0; i < 5; i++) Put(Hunting.Antelope, (herd.Home.X + i % 3, herd.Home.Y + i / 3), herd.Id);
        var life = Life();
        for (int i = 0; i < 4 * Turn; i++) life.Advance();
        Assert.Equal((5, 5), (Of(first), Of(second)));
        for (int i = 0; i < 2 * Turn; i++) life.Advance();
        Assert.Equal((6, 6), (Of(first), Of(second)));
        for (int i = 0; i < 20 * Turn; i++) life.Advance();
        Assert.Equal((7, 7), (Of(first), Of(second)));

        int Of(Company herd) => _city.Figures().Count(f => f.Company == herd.Id);
    }

    [Fact]
    public void BirdsFlyFromOnePlaceToAnotherOfTheirMarsh()
    {
        for (int y = 20; y < 32; y++)
            for (int x = 20; x < 32; x++) _city.Map.SetCell(x, y, _city.Map.CellAt(x, y) with { Terrain = Terrain.Marsh });
        var birds  = Put(Hunting.Birds, (25, 25), Herd(Hunting.Birds, (25, 25), 7, isOfBeasts: false).Id);
        var life   = Life();
        var places = new HashSet<(int, int)>();
        var images = new HashSet<int>();
        for (int step = 0; step < 4000; step++)
        {
            life.Advance();
            places.Add(birds.At);
            images.Add(birds.Image);
        }
        Assert.True(places.Count > 5);
        Assert.All(places, at => Assert.True(Combat.Distance(at, (25, 25)) <= 4));
        Assert.Equal(Enumerable.Range(6555, 25), images.Order());

        (birds.Action, birds.Frame) = ((FigureAction)12, 0); // shot
        life.Advance();
        Assert.Equal(6580, birds.Image);
    }

    private Company Flock(int birds)
    {
        var herd = Herd(Hunting.Birds, (28, 28), 7, isOfBeasts: false);
        for (int i = 0; i < birds; i++) Put(Hunting.Birds, (27 + i % 3, 27 + i / 3), herd.Id);
        return herd;
    }

    /// <summary>The nest waits for the hunter to take away the one that fell before it counts the days to have another.</summary>
    [Fact]
    public void AShotBirdStillHasItsPlaceInTheFlock()
    {
        Flock(7);
        var shot = _city.Figures().First(f => f.Type == Hunting.Birds);
        (shot.Action, shot.Wait) = (Hunting.Dying, 0);
        var life = Life();
        for (int i = 0; i < 12 * Turn; i++) life.Advance();
        Assert.Equal(7, Count(Hunting.Birds));

        _city.FigureStore.Delete(shot);
        for (int i = 0; i < 4 * Turn; i++) life.Advance();
        Assert.Equal(6, Count(Hunting.Birds));
        for (int i = 0; i < 2 * Turn; i++) life.Advance();
        Assert.Equal(7, Count(Hunting.Birds));
    }

    [Fact]
    public void BirdsAreBornOnDryLandTooAndFlyAtOnce()
    {
        Flock(5);
        var life  = Life();
        var known = _city.Figures().Where(f => f.Type == Hunting.Birds).Select(f => f.Id).ToHashSet();
        Figure? born = null;
        for (int i = 0; i < 6 * Turn && born == null; i++)
        {
            life.Advance();
            born = _city.Figures().Where(f => f.Type == Hunting.Birds && !known.Contains(f.Id)).Cast<Figure?>().FirstOrDefault();
        }
        Assert.NotNull(born);
        for (int i = 0; i < 12; i++) life.Advance();
        Assert.Equal((false, (FigureAction)10), (born.Value.IsHidden, born.Value.Action));
    }

    [Fact]
    public void AnAnimalIsBornEvenWhereThereAreOthers()
    {
        for (int y = 20; y < 38; y++)
            for (int x = 21; x < 38; x++)
                if ((x, y) != (28, 28)) _city.Map.SetCell(x, y, _city.Map.CellAt(x, y) with { Terrain = Terrain.Rock });
        var herd = Herd(Hunting.Antelope, (28, 28), 7, isOfBeasts: false);
        Put(Hunting.Antelope, (28, 28), herd.Id);
        var life = Life();
        for (int i = 0; i < 6 * Turn; i++) life.Advance();
        Assert.Equal(2, Count(Hunting.Antelope));
    }

    [Fact]
    public void NowAndThenTheWholeFlockTakesOffButStaysNearItsNest()
    {
        var herd  = Flock(7);
        var birds = _city.Figures().Where(f => f.Type == Hunting.Birds).ToArray();
        foreach (var each in birds)
        {
            var bird = each;
            bird.Wait = 5000;
        }
        var life = Life();
        for (int i = 0; i < 10 * Turn; i++) life.Advance();
        Assert.All(birds, bird => Assert.True(bird.Wait < 1000));
        Assert.All(birds, bird => Assert.Equal(herd.Home, bird.Source));
        Assert.All(birds, bird => Assert.InRange(Combat.Distance(bird.At, herd.Home), 0, 4));
    }

    [Fact]
    public void ALionAndItsPreyAreHeard()
    {
        Put(Beasts.Lion, (25, 25), Herd(Beasts.Lion, (25, 25), 1).Id);
        var victim = Put(Villager, (28, 25));
        var life  = Life();
        var heard = new List<CitySound>();
        life.Sounded += heard.Add;
        for (int step = 0; step < 3000 && victim.InUse; step++) life.Advance();
        Assert.Contains(heard, each => each.File.EndsWith("lion_r.wav") && Math.Abs(each.X - 28) < 4);
        Assert.Contains(heard, each => each.File.Contains("/die"));
    }

    [Fact]
    public void AHerdOfGameGoesToAnotherPlaceAndItsAnimalsWithIt()
    {
        var herd     = Herd(Hunting.Antelope, (28, 28), 7, isOfBeasts: false);
        var antelope = Put(Hunting.Antelope, (28, 28), herd.Id);
        var life     = Life();
        for (int i = 0; i < 11 * Turn; i++) life.Advance();
        Assert.NotEqual(herd.Home, herd.Place);
        Assert.Equal(herd.Place, antelope.Source);
        Assert.InRange(Combat.Distance(herd.Home, herd.Place), 5, 9);
    }

    [Theory]
    [InlineData(Hunting.Antelope)]
    [InlineData(Hunting.Ostrich)]
    public void GameMakesRoomForABuilding(int type)
    {
        var animal = Put(type, (28, 28), Herd(type, (28, 28), 7, isOfBeasts: false).Id);
        var hyena  = Put(Beasts.Hyena, (12, 12));
        var life   = Life();
        for (int i = 0; i < 30; i++) life.Advance();
        var site = Enumerable.Range(0, 9).Select(i => (X: 27 + i % 3, Y: 27 + i / 3)).ToArray();
        Assert.Contains(animal.At, site);
        life.Site.MakeRoom(site);
        life.Site.MakeRoom([hyena.At]);
        for (int i = 0; i < 60; i++) life.Advance();
        Assert.DoesNotContain(site, at => life.Site.IsOccupied(at.X, at.Y));
        Assert.InRange(Combat.Distance(animal.At, (28, 28)), 2, 2);
    }

    [Theory]
    [InlineData(Hunting.Antelope, 17185, 17609)]
    [InlineData(Hunting.Ostrich, 8729, 8505)]
    public void GameIsAlertWhenABeastComesAndRunsIfItIsClose(int type, int alert, int run)
    {
        var animal = Put(type, (28, 28));
        var life   = Life();
        for (int i = 0; i < 30; i++) life.Advance();
        Assert.False(animal.Action is Hunting.Alert or Hunting.Running);

        var hyena = Put(Beasts.Hyena, (28, 29));
        hyena.Wait = 5000;
        bool wasAlert = false, hasRun = false;
        for (int i = 0; i < 400; i++)
        {
            life.Advance();
            if (animal.Action == Hunting.Alert) Assert.InRange(animal.Image, alert, alert + 7);
            if (animal.Action == Hunting.Running) Assert.InRange(animal.Image, run, run + 95);
            wasAlert |= animal.Action == Hunting.Alert;
            hasRun   |= animal.Action == Hunting.Running;
        }
        Assert.True(wasAlert && hasRun);
        Assert.True(Combat.Distance(animal.At, hyena.At) > 1);
    }

    [Fact]
    public void ANewMapHasItsHerdsInTheMarkedPlaces()
    {
        MarkHerds(_city.File[75]);
        var city = SavedCity.From(_city.File)!;
        Herds.Create(city, new Random(1));
        Assert.Equal([(Beasts.Lion, 4), (Hunting.Antelope, 7)], city.Figures().Where(f => f.Company > 0).GroupBy(f => f.Type).Select(kind => (kind.Key, kind.Count())).OrderByDescending(kind => kind.Key));
        Assert.All(city.Figures().Where(f => f.Company > 0), f => Assert.True(f.IsHidden && Combat.Distance(f.At, f.Source) <= 4));
        var life = new CityLife(city, CityLifeTests.CityModels, seed: 1, figures: Fighters);
        for (int i = 0; i < 40; i++) life.Advance();
        Assert.All(city.Figures().Where(f => f.Company > 0), f => Assert.False(f.IsHidden));
    }

    // Lions and antelopes.
    private static void MarkHerds(byte[] scenario)
    {
        BitConverter.TryWriteBytes(scenario.AsSpan(652), (short)25);
        BitConverter.TryWriteBytes(scenario.AsSpan(660), (short)26);
        BitConverter.TryWriteBytes(scenario.AsSpan(700), (short)1);
        BitConverter.TryWriteBytes(scenario.AsSpan(1000), 32);
        BitConverter.TryWriteBytes(scenario.AsSpan(1016), 33);
        scenario[984] = 1;
    }

    [Fact]
    public void AMapOutsideTheCampaignStartsWithItsHerds()
    {
        MarkHerds(_city.File[75]);
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, MapFrom(_city.Snapshot()));
            Assert.Empty(SavedCity.StartMap(path, string.Empty)!.Figures());
            var city = StandaloneMap.Start(path, string.Empty, difficulty: 2)!;
            Assert.Equal([(Beasts.Lion, 4), (Hunting.Antelope, 7)], city.Figures().GroupBy(f => f.Type).Select(kind => (kind.Key, kind.Count())).OrderByDescending(kind => kind.Key));
            Assert.Equal(2, city.Herds.Count());
            Assert.Null(StandaloneMap.Start("/does/not/exist.map", string.Empty, difficulty: 2));
        }
        finally { File.Delete(path); }
    }

    // The header, the table of the chunks and the chunks that a saved game also has, none of them compressed.
    private static byte[] MapFrom(SaveFile save)
    {
        const int entrySize = 20, version = 160;
        byte[] header = [.. "MAPS"u8, .. BitConverter.GetBytes(version), 0, 0, 0, 0], table = new byte[300 * entrySize];
        var chunks = new SortedDictionary<int, byte[]> { [0] = header, [1] = table };
        foreach (var (map, saved) in new[] { (4, 7), (5, 8), (6, 10), (7, 13), (8, 15), (12, 43), (13, 44), (14, 75), (15, 135), (16, 136), (17, 141), (19, 143), (20, 144), (22, 53), (23, 170) })
            chunks[map] = save[saved];
        foreach (var (index, chunk) in chunks)
        {
            BitConverter.TryWriteBytes(table.AsSpan(index * entrySize + 8), chunk.Length);
            BitConverter.TryWriteBytes(table.AsSpan(index * entrySize + 12), 1);
        }
        return [.. chunks.Values.SelectMany(chunk => chunk)];
    }
}

using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>The hunters alone, with animals that only move when the test says so.</summary>
public class HuntingTests
{
    private static readonly BuildingModels Models = BuildingModels.Parse("115,Hunting Lodge,{,20,-4,1,1,4,6,25,0,0,0,}\n");
    private readonly SavedCity _city;
    private readonly Hunting _hunting;
    private readonly Building _lodge, _other;

    public HuntingTests()
    {
        (_city, var life, var construction) = CityLifeTests.Village();
        _lodge = Have(4);
        _other = Have(14);
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance(); // they find their road
        foreach (var hunter in _city.Figures().Where(f => f.Type == Hunting.Hunter).ToArray()) _city.FigureStore.Delete(hunter);
        var scene   = new CityScene(_city, Models, new Random(1));
        var walking = new Walking(scene);
        _hunting = new Hunting(scene, walking, new Herds(scene, walking));

        Building Have(int x)
        {
            Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.HuntingLodge, x, 8));
            return _city.Buildings().Single(b => b.Type == BuildingCatalog.HuntingLodge && b.X == x);
        }
    }

    private Figure Ostrich(int x, int y)
    {
        var animal = _city.FigureStore.New()!.Value;
        (animal.Type, animal.Action, animal.Source) = (Hunting.Ostrich, (FigureAction)18, (x, y));
        animal.Fine = (x * Figure.CellLength, y * Figure.CellLength);
        _city.FigureStore.Move(animal, (x, y));
        return animal;
    }

    private Figure[] Send(Building lodge, int workers)
    {
        lodge.Workers = workers;
        _hunting.Send(lodge);
        return Hunters().Where(f => f.Building == lodge.Id).ToArray();
    }

    private IEnumerable<Figure> Hunters() => _city.Figures().Where(f => f.Type == Hunting.Hunter);
    private IEnumerable<Figure> Spears()  => _city.Figures().Where(f => f.Type == Hunting.Spear);

    private void StepsUntil(Func<bool> isDone, int most = 3000)
    {
        for (int step = 0; !isDone(); step++)
        {
            Assert.True(step < most, "it never happens");
            foreach (var figure in _city.Figures())
                if (figure.Type == Hunting.Hunter) _hunting.Move(figure);
                else if (figure.Type == Hunting.Spear) _hunting.MoveSpear(figure);
        }
    }

    [Fact]
    public void AHunterBringsOneAnimalAndIsGone()
    {
        var prey   = Ostrich(6, 25);
        var hunter = Send(_lodge, 2).Single();
        Assert.True(hunter.IsHidden);

        StepsUntil(() => prey.Action == Hunting.Dying);
        Assert.InRange(Combat.Distance(hunter.At, prey.At), 1, 2);
        Assert.Equal((Hunting.Fetching, 0), (hunter.Action, Spears().Count()));
        StepsUntil(() => !hunter.InUse);

        Assert.Equal((100, 0), (_lodge.Goods, _lodge.Team));
        Assert.Empty(Hunters());
        Assert.Single(Send(_lodge, 2)); // and another leaves the next day
    }

    [Fact]
    public void ASpearMissesTheAnimalThatWentAway()
    {
        var prey   = Ostrich(6, 25);
        var hunter = Send(_lodge, 2).Single();
        StepsUntil(() => Spears().Any());
        var aim = hunter.Destination;
        _city.FigureStore.Move(prey, (aim.X + 4, aim.Y)); // while it is in the air

        StepsUntil(() => !Spears().Any());

        Assert.Equal((FigureAction)18, prey.Action);
        Assert.Equal(Hunting.Choosing, hunter.Action);
        Assert.Equal(0, _lodge.Goods);
        StepsUntil(() => prey.Action == Hunting.Dying); // he does not give up
    }

    [Fact]
    public void OnlyTheHuntersOfOneLodgeGoAfterTheSameAnimal()
    {
        var prey = Ostrich(12, 25);
        var men  = Send(_lodge, 6);
        Assert.Equal(3, men.Length);
        StepsUntil(() => men.All(man => man.Action == Hunting.Chasing));
        Assert.All(men, man => Assert.Equal(prey.Id, man.Target));
        Assert.Equal(_lodge.Id, prey.HuntedBy);

        var others = Send(_other, 6);
        StepsUntil(() => others.All(man => !man.InUse)); // there is nothing for them
        StepsUntil(() => !Hunters().Any());
        Assert.Equal((100, 0), (_lodge.Goods, _other.Goods));
    }

    [Fact]
    public void AHunterOnTheWayHomeStillLooksForAnimals()
    {
        var prey   = Ostrich(6, 30);
        var hunter = Send(_lodge, 2).Single();
        StepsUntil(() => hunter.At.Y > 20);
        _city.FigureStore.Move(prey, (0, 0));
        prey.Action = Combat.Dying; // something else killed it
        StepsUntil(() => hunter.Action == Hunting.GoingHome);

        var second = Ostrich(9, 25);
        StepsUntil(() => hunter.Action == Hunting.Chasing);
        Assert.Equal(second.Id, hunter.Target);
    }

    [Fact]
    public void ABodyThatNobodyComesForIsGoneInTheEnd()
    {
        var prey = Ostrich(6, 25);
        prey.Action = Hunting.Dying;
        for (int i = 0; i < 500; i++) _hunting.MoveAnimal(prey);
        Assert.False(prey.IsHidden);
        _hunting.MoveAnimal(prey);
        Assert.True(prey.IsHidden); // one without a herd comes back later
    }

    [Fact]
    public void AnotherLodgeMayHaveTheAnimalWhenTheFirstHasNobodyOut()
    {
        var prey = Ostrich(12, 25);
        var man  = Send(_lodge, 2).Single();
        StepsUntil(() => man.Action == Hunting.Chasing);
        _hunting.MoveAnimal(prey);
        Assert.Equal(_lodge.Id, prey.HuntedBy);

        _city.FigureStore.Delete(man); // killed by a beast
        _hunting.MoveAnimal(prey);
        Assert.Equal(0, prey.HuntedBy);
    }

    /// <summary>It is a mistake of the original: from someone to the west it runs west, but from someone to the north it does run south.</summary>
    [Theory]
    [InlineData(-1, 0, -1, 0)]
    [InlineData(0, -1, 0, 1)]
    public void AnAnimalRunsToTheMirroredCell(int x, int y, int toX, int toY)
    {
        var animal = Ostrich(30, 30);
        animal.Wait = 300; // it stays there
        var man    = Send(_lodge, 2).Single();
        man.IsHidden = false;
        _city.FigureStore.Move(man, (30 + x, 30 + y));

        for (int i = 0; i < 200 && animal.Action != Hunting.Running; i++) _hunting.MoveAnimal(animal);

        Assert.Equal(Hunting.Running, animal.Action);
        Assert.Equal((30 + toX, 30 + toY), animal.Destination);
    }

    [Fact]
    public void AnAnimalThatStrollsStopsWhenAHunterIsNear()
    {
        var animal = Ostrich(30, 30);
        var man    = Send(_lodge, 2).Single();
        man.IsHidden = false;
        _city.FigureStore.Move(man, (30, 27));
        (animal.Type, animal.Action) = (Hunting.Antelope, (FigureAction)10);
        Assert.True(new Walking(new CityScene(_city, Models, new Random(1))).Head(animal, (30, 36)));

        for (int i = 0; i < 60 && animal.Action != Hunting.Alert; i++) _hunting.MoveAnimal(animal);

        Assert.Equal(Hunting.Alert, animal.Action);
        Assert.InRange(animal.At.Y, 30, 33);
        Assert.Equal((animal.At.X * Figure.CellLength, animal.At.Y * Figure.CellLength), animal.Fine); // in the middle of a cell
    }

    /// <summary>It does not run for ever: the time it is alert goes on from one run to the next, and then it has to eat a little.</summary>
    [Fact]
    public void AnAnimalThatRunsAgainAndAgainGetsTired()
    {
        var animal = Ostrich(30, 30);
        var man    = Send(_lodge, 2).Single();
        (animal.Type, animal.Action, animal.Wait, man.IsHidden) = (Hunting.Antelope, Hunting.Alert, 21, false);
        int alert = 0, runs = 0;
        for (int step = 0; step < 2000 && animal.Action is Hunting.Alert or Hunting.Running; step++)
        {
            _city.FigureStore.Move(man, (animal.At.X, animal.At.Y - 1)); // always beside it
            if (animal.Action == Hunting.Alert) alert++;
            var before = animal.Action;
            _hunting.MoveAnimal(animal);
            if (before == Hunting.Alert && animal.Action == Hunting.Running) runs++;
            if (animal.At.Y > 34) _city.FigureStore.Move(animal, (30, 30));
        }
        Assert.InRange(alert, 21, 21 + runs);
        Assert.True(runs > 0);
    }
}

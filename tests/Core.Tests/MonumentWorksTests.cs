using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class MonumentWorksTests
{
    private const int X = 17, Y = 20;
    private const FigureAction Working = (FigureAction)10, Cutting = (FigureAction)11;

    public static TheoryData<int, string> Kinds
    {
        get
        {
            var kinds = new TheoryData<int, string>
            {
                { Obelisk.Small.Type, "obelisk" }, { Obelisk.Large.Type, "obelisk" }, { SunTemple.Type, "sun_temple" }, { AbuSimbel.Type, "abu_simbel" }, { Sphinx.Type, "sphinx" },
                { RoyalTomb.Small.Type, "smalltomb" }, { RoyalTomb.Medium.Type, "medtomb" }, { RoyalTomb.Large.Type, "largetomb" }, { RoyalTomb.Grand.Type, "grandtomb" },
            };
            foreach (var mausoleum in Mausoleum.All) kinds.Add(mausoleum.Type, "mausoleum");
            foreach (var monument in AlexandrianMonument.All) kinds.Add(monument.Type, monument.Message);
            return kinds;
        }
    }

    public static TheoryData<int> Types => new(Kinds.Select(row => (int)row[0]));
    public static TheoryData<int> TypesInParts => new(Kinds.Select(row => (int)row[0]).Where(type => Obelisk.OfType(type) == null));

    private static int NumberOf(int type) => Obelisk.OfType(type)?.Number ?? Mausoleum.OfType(type)?.Number ?? RoyalTomb.OfType(type)?.Number ?? AlexandrianMonument.OfType(type)?.Number
        ?? type switch { SunTemple.Type => SunTemple.Number, AbuSimbel.Type => AbuSimbel.Number, _ => Sphinx.Number };

    /// <summary>A city that asks for one monument, which has the pictures of no other.</summary>
    private static (SavedCity City, CityScene Scene, Monuments Monuments) CityOf(int type)
    {
        var file = Village().City.File;
        BitConverter.TryWriteBytes(file[75].AsSpan(1288), (short)NumberOf(type));
        var city  = SavedCity.From(file)!;
        var scene = new CityScene(city, CityModels, new Random(1));
        return (city, scene, Monuments.Of(scene, new Walking(scene), new Storage(scene)));
    }

    private static IMonumentWorks WorksOn(Monuments monuments, int type) => monuments.Works.Single(each => each.Has(type));

    /// <summary>Marks the ground of the monument on the map and gives its cells.</summary>
    private static HashSet<(int X, int Y)> MarkGround(SavedCity city, int type)
    {
        var cells = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(type)!), X, Y).ToHashSet();
        var mark  = AlexandrianMonument.OfType(type) is { FirstStage: > 0 } ? Terrain.OpenSite : Terrain.Building;
        foreach (var (x, y) in cells)
        {
            city.SetBuildingAt(x, y, 0);
            city.Map.SetCell(x, y, city.Map.CellAt(x, y) with { Terrain = mark });
        }
        // Nobody goes through this one, and it is no part of the ground to build on.
        if (AlexandrianMonument.OfType(type) is { OwnsDoor: true, Door: var door })
            city.Map.SetCell(X + door.X, Y + door.Y, city.Map.CellAt(X + door.X, Y + door.Y) with { Terrain = Terrain.Building | Terrain.OpenSite });
        return cells;
    }

    /// <summary>Puts the monument on the map, as when the player builds it, and gives its cells.</summary>
    private static HashSet<(int X, int Y)> Mark(SavedCity city, CityScene scene, Monuments monuments, int type)
    {
        var cells = MarkGround(city, type);
        // An obelisk is the only one that is made like any other building.
        Assert.Equal(Obelisk.OfType(type) == null, monuments.Build(type, cells));
        if (Obelisk.OfType(type) is not { } obelisk) return cells;
        var building = city.NewBuilding()!.Value;
        building.Create(type, X, Y, obelisk.Size, city.Map);
        ((Obelisks)WorksOn(monuments, type)).Start(building);
        foreach (var at in CityScene.SquareFrom(building)) city.SetBuildingAt(at.X, at.Y, building.Id);
        return cells;
    }

    [Fact]
    public void EachMonumentHasOneKindOfWorks()
    {
        var works = CityOf(Sphinx.Type).Monuments.Works;
        Assert.All(BuildingCatalog.All, kind =>
        {
            bool isMonument = kind.IsMonument || Obelisk.OfType(kind.Type) != null;
            Assert.Equal(isMonument ? 1 : 0, works.Count(each => each.Has(kind.Type)));
            Assert.Equal(MonumentPlan.OfType(kind.Type) != null, works[0].Has(kind.Type));
        });
        Assert.Equal(BuildingCatalog.All.Where(kind => works.Skip(1).Any(each => each.Has(kind.Type))).Select(kind => kind.Type).Order(), Kinds.Select(row => (int)row[0]).Order());
    }

    /// <summary>The guilds and the camps look for something to do in this order.</summary>
    [Fact]
    public void TheKindsOfWorksHaveAnOrder() =>
        Assert.Equal([typeof(PyramidWorks), typeof(Obelisks), typeof(SunTemples), typeof(Mausoleums), typeof(RoyalTombs), typeof(AbuSimbelWorks), typeof(AlexandrianWorks), typeof(Sphinxes)],
            CityOf(Sphinx.Type).Monuments.Works.Select(works => works.GetType()));

    [Theory, MemberData(nameof(TypesInParts))]
    public void NothingIsMadeOnCellsThatDoNotMatch(int type)
    {
        var (city, _, monuments) = CityOf(type);
        var cells  = MarkGround(city, type);
        // The way in of some is no part of the ground to build on.
        var ground = cells.First(at => city.Map.TerrainAt(at.X, at.Y) != (Terrain.Building | Terrain.OpenSite));
        AssertNothingIsMade(city, monuments, type, cells.Where(at => at != ground).ToArray());
    }

    [Theory, MemberData(nameof(TypesInParts))]
    public void NothingIsMadeWithoutRoomForAllTheParts(int type)
    {
        var (city, _, monuments) = CityOf(type);
        var cells = MarkGround(city, type);
        Building? last = null;
        while (city.NewBuilding() is { } building) last = building;
        last!.Value.Delete();
        AssertNothingIsMade(city, monuments, type, cells);
    }

    private static void AssertNothingIsMade(SavedCity city, Monuments monuments, int type, IReadOnlyCollection<(int X, int Y)> cells)
    {
        var before = city.File.Copy();
        Assert.True(monuments.Build(type, cells));
        for (int chunk = 0; chunk < before.Count; chunk++) Assert.True(before[chunk].AsSpan().SequenceEqual(city.File[chunk]), $"chunk {chunk} changed");
    }

    [Theory, MemberData(nameof(Types))]
    public void AMonumentIsBuiltAndRemovedWhole(int type)
    {
        var (city, scene, monuments) = CityOf(type);
        Assert.True(monuments.Allows(type));
        int before = city.Buildings().Count();
        var cells  = Mark(city, scene, monuments, type);
        Assert.False(monuments.Allows(type));

        var parts = city.Buildings().Where(b => WorksOn(monuments, type).Has(b.Type)).ToArray();
        Assert.Equal(before + parts.Length, city.Buildings().Count());
        Assert.Equal(parts[0].Id, WorksOn(monuments, type).All.Single().Id);
        Assert.All(new[] { parts[0], parts[^1] }, part => Assert.Equal(cells, monuments.CellsAt(part.X, part.Y)!.ToHashSet()));
        Assert.All(parts, part => Assert.True(monuments.Counts(part)));

        Assert.True(monuments.Remove(parts[^1]));
        Assert.Equal(before, city.Buildings().Count());
        Assert.All(cells, at => Assert.Equal(0, city.BuildingAt(at.X, at.Y)));
        Assert.Null(monuments.CellsAt(X, Y));
        Assert.True(monuments.Allows(type));
    }

    [Fact]
    public void WhatIsLeftOfADamagedMonumentCanGo()
    {
        int type = AlexandrianMonument.Caesareum.Type;
        var (city, scene, monuments) = CityOf(type);
        int before = city.Buildings().Count();
        var cells  = Mark(city, scene, monuments, type);
        var parts  = city.Buildings().Where(b => b.Type == type).ToArray();
        parts[0].Type = BuildingCatalog.Well;
        Assert.True(monuments.Remove(parts[^1]));
        Assert.Equal(before, city.Buildings().Count());
        Assert.All(cells, at => Assert.Equal(0, city.BuildingAt(at.X, at.Y)));
    }

    [Fact]
    public void OtherBuildingsAreNotMonuments()
    {
        var (city, _, monuments) = CityOf(Sphinx.Type);
        var well = city.NewBuilding()!.Value;
        well.Create(BuildingCatalog.Well, X, Y, 1, city.Map);
        city.SetBuildingAt(X, Y, well.Id);
        Assert.True(monuments.Allows(BuildingCatalog.Well));
        Assert.False(monuments.Build(BuildingCatalog.Well, [(X, Y)]));
        Assert.Null(monuments.CellsAt(X, Y));
        Assert.False(monuments.Counts(well));
        Assert.False(monuments.Remove(well));
        Assert.True(well.InUse);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void TheLastPieceOfWorkTellsWhichOneIsDone(int type, string name)
    {
        var (city, scene, monuments) = CityOf(type);
        Mark(city, scene, monuments, type);
        var works = WorksOn(monuments, type);
        var told  = new List<string>();
        works.Finished += told.Add;
        var whole = works.All.Single();
        FinishAll(city, scene, works, whole);
        Assert.Equal([name], told);
        Assert.Equal(100, works.ProgressOf(whole));
    }

    /// <summary>Does what is left of a monument without waiting for anything.</summary>
    private static void FinishAll(SavedCity city, CityScene scene, IMonumentWorks works, Building whole)
    {
        var walking = new Walking(scene);
        Building[] Parts() => city.Buildings().Where(b => b.Type == whole.Type).ToArray();
        void Work(int figure, FigureAction action, int amount = 0)
        {
            var worker = walking.Appear(figure, (1, 1), action)!.Value;
            (worker.Target, worker.Amount, worker.Wait) = (whole.Id, amount, 1);
            works.Move(worker, 0);
            city.DeleteFigure(worker);
        }
        // Work that changes nothing must fail, and not go on for ever.
        static void Until(Func<bool> isDone, Action work)
        {
            const int most = 1000;
            for (int step = 0; !isDone(); step++)
            {
                Assert.True(step < most, "the monument is never done");
                work();
            }
        }

        switch (works)
        {
            case Obelisks:
                Until(() => whole.Stage >= Obelisk.Carved, () => Work(Obelisks.WorkerFor(whole), Working));
                break;
            case Sphinxes:
                Until(() => city.SphinxStage >= Sphinx.Finished, () =>
                {
                    foreach (int task in Sphinx.TasksOf(city.SphinxStage).ToArray()) Work(Sphinx.IsForCarpenter(task) ? Monuments.Carpenter : Monuments.Stonemason, Working, task);
                });
                break;
            case AbuSimbelWorks:
                Until(() => AbuSimbelWorks.IsDone(whole), () =>
                {
                    if (AbuSimbelWorks.Needs(whole, Monuments.Carpenter)) Work(Monuments.Carpenter, Working);
                    else Work(Monuments.Stonemason, Cutting);
                });
                break;
            case AlexandrianWorks:
                foreach (var each in Parts())
                {
                    var part = each;
                    part.PartStage = (byte)Math.Max(part.PartStage, AlexandrianWorks.KindOf(whole).FirstStage);
                }
                Until(() => AlexandrianWorks.IsDone(whole), () => Work(AlexandrianWorks.Needs(whole, Monuments.Stonemason) ? Monuments.Stonemason : Monuments.Carpenter, Cutting));
                break;
            case RoyalTombs tombs:
                foreach (var each in Parts().Take(RoyalTombs.PlanOf(whole).Rooms))
                {
                    var room = each;
                    room.RoomStage = RoomStage.Ready;
                }
                tombs.FinishAll();
                break;
            case SunTemples:
                foreach (var each in Parts())
                {
                    var part = each;
                    part.PartStage = (byte)SunTemple.LastStage(SunTemple.Parts[part.Level].Kind);
                }
                whole.TempleWorks = TempleWorks.Obelisk | TempleWorks.ClearedYard | TempleWorks.Vestibule | TempleWorks.Walls | TempleWorks.Yard;
                var last = Parts().Last(part => SunTemple.Parts[part.Level].Kind == TemplePart.Foretemple);
                last.PartStage--;
                var mason = walking.Appear(Monuments.Stonemason, (1, 1), Cutting)!.Value;
                (mason.Target, mason.Wait) = (last.Id, 1);
                works.Move(mason, 0);
                break;
            case Mausoleums:
                foreach (var each in Parts())
                {
                    var part = each;
                    if (part.Level < Mausoleum.Pieces) part.Stones = Mausoleum.AllStones;
                    else part.PartStage = 2;
                }
                whole.MausoleumWorks = MausoleumWorks.LowerHalf | MausoleumWorks.Walls | MausoleumWorks.ClearedYard | MausoleumWorks.AllScaffolds;
                var floor = Parts()[Mausoleum.Pieces];
                floor.PartStage--;
                var peasant = walking.Appear(Farming.Peasant, (1, 1), Monuments.Leveling)!.Value;
                (peasant.Home, peasant.Target, peasant.Wait) = (whole.Id, floor.Id, 1);
                works.MovePeasant(peasant, () => true);
                break;
        }
    }
}
